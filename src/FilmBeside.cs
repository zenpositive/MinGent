using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    partial class EditMediaTool
    {
        static bool Flag(Dictionary<string, object> e, params string[] keys) { foreach (string k in keys) if (OfficeArgs.Bool(e, k)) return true; return false; }

        static object First(Dictionary<string, object> e, params string[] keys)
        {
            foreach (string k in keys)
            {
                object v;
                if (!e.TryGetValue(k, out v) || v == null || v is bool && !(bool)v) continue;
                string s = v as string;
                if (s == null) return v;
                if (Regex.IsMatch(s.Trim(), "^(false|no|none|off|)$", RegexOptions.IgnoreCase)) continue;
                return Regex.IsMatch(s, @"^\s*[\[{]") ? Json.TryParse(s) ?? s : s;
            }
            return null;
        }

        static double[] Spot(object v)
        {
            List<object> l = v as List<object>;
            Dictionary<string, object> d = v as Dictionary<string, object>;
            if (d != null) l = new List<object> { First(d, "left", "x") ?? 0L, First(d, "top", "y") ?? 0L, First(d, "width", "w"), First(d, "height", "h") };
            if (l == null && v is string) l = new List<object>(Array.ConvertAll(Regex.Split(((string)v).Trim(), @"[\s,;]+"), delegate(string s) { return (object)s; }));
            if (l == null || l.Count != 4) return null;
            double[] r = new double[4];
            double most = 0;
            for (int i = 0; i < 4; i++)
            {
                if (l[i] == null || !double.TryParse(Convert.ToString(l[i], CultureInfo.InvariantCulture).Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out r[i])) return null;
                most = Math.Max(most, r[i]);
            }
            if (most > 1.0001) for (int i = 0; i < 4; i++) r[i] /= 100;
            double x = Math.Max(0, r[0]), y = Math.Max(0, r[1]), w = Math.Min(1, r[0] + r[2]) - x, h = Math.Min(1, r[1] + r[3]) - y;
            return w < 0.004 || h < 0.004 ? null : new[] { x, y, w, h };
        }

        static Hidden Marked(object o, bool hide, List<string> trouble, string where)
        {
            Dictionary<string, object> d = o as Dictionary<string, object>;
            Hidden h = new Hidden();
            string word = d == null ? o as string ?? "" : Str(d, "what", "kind", "type", "who") ?? "", how = d == null ? "" : (Str(d, "how", "with", "style") ?? "").ToLowerInvariant();
            object at = d == null ? null : First(d, "box", "area", "rect", "region");
            h.Box = d == null ? Spot(o) : at != null ? Spot(at) : d.ContainsKey("width") ? Spot(d) : null;
            if (d != null)
            {
                h.At = Time(d, "at", Time(d, "time", -1)); h.From = Time(d, "from", -1); h.To = Time(d, "to", -1);
                h.Stays = Flag(d, "still", "stays", "fixed");
            }
            h.How = Regex.IsMatch(how, "pixel|mosaic") ? "pixels" : Regex.IsMatch(how, "black|bar|solid") ? "black" : "blur";
            if (h.Box != null) h.What = "box";
            else if (at == null && (o is bool || Regex.IsMatch(word, "face|people|person|every|speaker|true|yes", RegexOptions.IgnoreCase))) h.What = "faces";
            else { trouble.Add(where + (hide ? "hide" : "follow") + " takes faces, or for anything else a box around it at one moment: {at: \"0:04\", box: [left, top, width, height]} in percent of the picture. Look at the recording with path and times to measure it"); return null; }
            return h;
        }

        void Touches(ToolContext ctx, Dictionary<string, object> e, Scene s, int i, int count, List<string> trouble, string where)
        {
            MediaPlan.Clip c = s.Clip;
            Touch t = new Touch { Steady = Flag(e, "steady", "stabilize", "stabilise", "stable") };
            object v = First(e, "hide", "censor", "blur_faces");
            if (v != null)
            {
                List<object> l = v as List<object>;
                if (l == null || Spot(l) != null) l = new List<object> { v };
                foreach (object o in l) { Hidden h = Marked(o, true, trouble, where); if (h != null) t.Hides.Add(h); }
            }
            v = First(e, "follow", "track");
            if (v != null) t.Led = Marked(v is List<object> && ((List<object>)v).Count == 1 ? ((List<object>)v)[0] : v, false, trouble, where);
            Photographic(e, t, trouble, where);
            if (t.Fix != null && t.Fix.Tones.Exists(delegate(string x) { return x.StartsWith("auto", StringComparison.OrdinalIgnoreCase); }) && c.Grade != null) c.Grade.Auto = false;
            if (t.Any) c.Touch = t;
            c.Disguise = Flag(e, "disguise", "change_voice");
            c.Back = Flag(e, "backwards", "backward", "reverse", "reversed");
            c.Hold = Math.Max(0, Math.Min(60, Time(e, "hold", Time(e, "freeze", 0))));
            if (First(e, "zooms") != null)
                foreach (Dictionary<string, object> z in Objects(e, "zooms"))
                {
                    MediaPlan.Clip k = new MediaPlan.Clip();
                    if (!z.ContainsKey("zoom")) z["zoom"] = First(z, "scale", "to") ?? 1.8;
                    Camera(z, k, true);
                    double at = Time(z, "at", Time(z, "from", 0)), stays = Time(z, "seconds", Time(z, "to", at + 3) - at);
                    if (k.View == null || stays <= 0.2) { trouble.Add(where + "each of zooms is {at, seconds, zoom: 2, focus: [x, y] in percent}, at counted from the clip's start"); break; }
                    s.Zooms.Add(new[] { at, at + stays, (k.Focus ?? new[] { 0.5, 0.5 })[0], (k.Focus ?? new[] { 0.5, 0.5 })[1], Math.Max(1.05, k.View[k.View.Length - 1][0]) });
                }
            v = First(e, "key", "green_screen", "greenscreen", "chroma");
            object behind = First(e, "behind", "background_image");
            if (v != null || behind != null && !(behind is bool))
            {
                string w = v is string ? ((string)v).ToLowerInvariant() : "";
                Color col = Color.Empty;
                if (w.StartsWith("#", StringComparison.Ordinal)) try { col = ColorTranslator.FromHtml(w); } catch (Exception) { }
                Keyed k = c.Key = new Keyed { Wish = w.Contains("blue") || !col.IsEmpty && col.B > Math.Max(col.R, col.G) ? "blue" : w.Contains("green") || !col.IsEmpty && col.G > Math.Max(col.R, col.B) ? "green" : "" };
                if (w.Length > 0 && k.Wish.Length == 0 && w != "true" && w != "yes" && w != "auto") trouble.Add(where + "key is green or blue, the colour of the screen behind the person");
                Dictionary<string, object> d = behind as Dictionary<string, object>;
                string file = behind as string;
                if (file != null)
                {
                    string plain = file.Trim();
                    if (Regex.IsMatch(plain, "^(#[0-9a-f]{3,8}|white|black|gr[ae]y)$", RegexOptions.IgnoreCase)) { try { k.Solid = Color.FromArgb(255, ColorTranslator.FromHtml(plain.ToLowerInvariant())); } catch (Exception) { trouble.Add(where + plain + " is no colour"); } }
                    else d = Json.O("path", file);
                }
                if (d != null)
                {
                    string v2, i2;
                    Recorded(d, out v2, out i2);
                    MediaPlan.Clip b = k.Behind = new MediaPlan.Clip { Kind = v2 != null ? "video" : "image", Fit = "cover", Mute = true, From = Time(d, "from", 0) };
                    b.Path = v2 != null ? FileFor(ctx, v2, trouble, where, "video") : i2 != null ? Shown(ctx, i2, trouble, where) : null;
                    if (v2 == null && i2 == null) trouble.Add(where + "behind is a picture, a recording or a colour");
                }
            }
            if (First(e, "beside", "with", "pip", "picture_in_picture") != null)
                foreach (Dictionary<string, object> o in Objects(e, e.ContainsKey("beside") ? "beside" : e.ContainsKey("with") ? "with" : e.ContainsKey("pip") ? "pip" : "picture_in_picture"))
                {
                    if (!o.ContainsKey("volume")) o["mute"] = true;
                    o.Remove("scene");
                    string p = (Str(o, "place", "position", "where", "corner") ?? "").ToLowerInvariant();
                    double size = Num(o, "size", 0);
                    bool round = Regex.IsMatch(Str(o, "shape") ?? "", "circle|round", RegexOptions.IgnoreCase) || Flag(o, "round", "circle"), line = Flag(o, "sync");
                    o.Remove("shape"); o.Remove("size");
                    Scene k = ReadScene(ctx, o, i, count, trouble);
                    if (k.Clip == null && k.Image != null) k.Clip = new MediaPlan.Clip { Kind = "image", Path = k.Image, Fit = "cover", Mute = true };
                    if (k.Clip == null) { trouble.Add(where + "beside needs path, another recording that plays at the same time"); continue; }
                    bool top = Regex.IsMatch(p, "top|upper|above|over"), low = Regex.IsMatch(p, "bottom|lower|below|under"), left = p.Contains("left"), right = p.Contains("right");
                    string place = (top || low) && (left || right) || p.Contains("corner") || round || size > 0 && size < 45 && !(top || low || left || right) ? (top ? "top" : "bottom") + (left ? " left" : " right") : top ? "above" : low ? "below" : left ? "left" : right ? "right" : "";
                    if (c.Others == null) c.Others = new List<MediaPlan.Beside>();
                    c.Others.Add(new MediaPlan.Beside { Clip = k.Clip, Place = place, Size = size > 1 ? size / 100 : size, Round = round, Sync = line });
                    s.Beside.Add(k);
                }
            v = First(e, "sound", "mic", "audio");
            if (v != null)
            {
                Dictionary<string, object> d = v as Dictionary<string, object>;
                c.Mic = FileFor(ctx, d == null ? Convert.ToString(v, CultureInfo.InvariantCulture) : Str(d, "path", "file") ?? "", trouble, where + "sound: ", "sound");
                if (d != null && d.ContainsKey("volume")) c.Volume = Math.Max(0, Math.Min(4, Num(d, "volume", 1)));
                if (d != null) c.MicAt = Time(d, "from", -1);
            }
            v = First(e, "bleep", "beep");
            if (v != null) s.Bleep.AddRange(v as List<object> ?? new List<object> { v });
        }

        static Scene Lapse(ToolContext ctx, Dictionary<string, object> e, string frames, int i, List<string> trouble, string where)
        {
            string mask = "*", folder = frames.Trim();
            if (Path.GetFileName(folder).IndexOfAny(new[] { '*', '?' }) >= 0) { mask = Path.GetFileName(folder); folder = Path.GetDirectoryName(folder); if (string.IsNullOrEmpty(folder)) folder = "."; }
            string bad, full = AgentPaths.Resolve(folder, ctx.Workspace, out bad);
            Scene s = new Scene { Kind = "picture", No = i + 1, Set = true };
            s.J["kind"] = "clip";
            List<string> l = new List<string>();
            if (full == null || !Directory.Exists(full)) { trouble.Add(where + "frames is a folder of pictures for a timelapse, like photos\\*.jpg; there is none at " + frames); return s; }
            string no = ctx.CheckRead(full);
            if (no != null) { trouble.Add(where + no); return s; }
            foreach (string f in Directory.GetFiles(full, mask)) if (Array.IndexOf(PictureExts, Path.GetExtension(f).ToLowerInvariant()) >= 0) l.Add(f);
            if (l.Count < 2) { trouble.Add(where + "there are no pictures in " + frames); return s; }
            l.Sort(delegate(string a, string b) { return string.CompareOrdinal(Counted(Path.GetFileName(a)), Counted(Path.GetFileName(b))); });
            int step = Math.Max(1, (int)Num(e, "every", 1));
            if (step > 1) { List<string> few = new List<string>(); for (int k = 0; k < l.Count; k += step) few.Add(l[k]); l = few; }
            double secs = Time(e, "seconds", 0), fps = Num(e, "fps", 0);
            fps = secs > 0 ? l.Count / secs : fps > 0 ? fps : 24;
            fps = Math.Max(0.5, Math.Min(60, fps));
            string fit = (Str(e, "fit") ?? "").Trim().ToLowerInvariant(), text = Whole(Str(e, "text", "title", "headline")), line = Whole(Str(e, "line", "subtitle"));
            if (text.Length > 0) s.J["text"] = text;
            if (line.Length > 0) s.J["line"] = line;
            s.Say = Narrator.Clean(Str(e, "say", "narration", "voiceover") ?? "");
            s.Clip = new MediaPlan.Clip { Kind = "image", Path = l[0], Frames = l.ToArray(), Rate = fps, Length = l.Count / fps, Fit = fit == "contain" || fit == "blur" ? fit : "cover", Mute = true, Label = l.Count + " pictures from " + Path.GetFileName(full.TrimEnd('\\')) + ", " + fps.ToString("0.#", CultureInfo.InvariantCulture) + " a second" };
            s.Length = s.Clip.Length;
            s.Name = s.Clip.Label;
            return s;
        }

        static string Counted(string name) { return Regex.Replace(name.ToLowerInvariant(), @"\d+", delegate(Match m) { return m.Value.TrimStart('0').PadLeft(12, '0'); }); }

        static double[] CellOf(int k, int n, bool rows, bool wide, double gapX, double gapY)
        {
            int cols = n == 2 ? rows ? 1 : 2 : n == 3 ? rows ? 1 : 3 : n == 4 ? 2 : n <= 6 ? wide ? 3 : 2 : 3, lines = (n + cols - 1) / cols, x = k % cols, y = k / cols, inLine = y == lines - 1 ? n - y * cols : cols;
            double w = (1 - gapX * (cols - 1)) / cols, h = (1 - gapY * (lines - 1)) / lines, left = (1 - inLine * w - (inLine - 1) * gapX) / 2;
            return new[] { left + x * (w + gapX), y * (h + gapY), w, h };
        }

        static double Wants(MediaPlan plan, MediaPlan.Clip c) { return c.Cell == null ? plan.Width / (double)plan.Height : plan.Width * c.Cell[2] / (plan.Height * c.Cell[3]); }

        static void Seats(FilmJob job, MediaPlan.Clip c)
        {
            MediaPlan plan = job.Plan;
            double W = plan.Width, H = plan.Height, least = Math.Min(W, H);
            bool wide = W >= H * 1.05;
            List<MediaPlan.Beside> split = c.Others.FindAll(delegate(MediaPlan.Beside o) { return o.Place.IndexOf(' ') < 0; });
            if (split.Count > 0)
            {
                int n = split.Count + 1, own = 0;
                string p = split[0].Place;
                bool rows = n <= 3 && (p == "above" || p == "below" || p.Length == 0 && !wide);
                if (n == 2 && (p == "left" || p == "above")) own = 1;
                double gap = Math.Max(2, Math.Round(least * 0.004));
                c.Cell = CellOf(own, n, rows, wide, gap / W, gap / H);
                for (int k = 0, at = 0; k < n; k++)
                {
                    if (k == own) continue;
                    double[] r = CellOf(k, n, rows, wide, gap / W, gap / H);
                    split[at++].Box = new RectangleF((float)(r[0] * W), (float)(r[1] * H), (float)(r[2] * W), (float)(r[3] * H));
                }
            }
            foreach (MediaPlan.Beside o in c.Others)
            {
                if (o.Place.IndexOf(' ') < 0) continue;
                bool keyed = o.Clip.Key != null;
                double ar = o.Round ? 1 : Ratio(o.Clip), w = W * (o.Size > 0 ? Math.Max(0.08, Math.Min(0.9, o.Size)) : keyed ? wide ? 0.36 : 0.62 : o.Round ? wide ? 0.15 : 0.28 : wide ? 0.25 : 0.4), h = w / ar, tall = H * (keyed ? 0.86 : o.Size > 0 ? 0.8 : 0.42);
                if (h > tall) { h = tall; w = h * ar; }
                bool words = job.Spoken && !job.Aside || job.Captions.Count > 0;
                double side = least * (keyed ? 0.01 : 0.04), top = wide ? least * 0.04 : H * 0.06, low = keyed ? 0 : wide ? words ? H * 0.225 : least * 0.04 : words ? H * 0.37 : H * 0.12;
                o.Box = new RectangleF((float)Math.Round(o.Place.EndsWith("left", StringComparison.Ordinal) ? side : W - side - w), (float)Math.Round(o.Place.StartsWith("top", StringComparison.Ordinal) ? top : H - low - h), (float)Math.Round(w), (float)Math.Round(h));
            }
        }

        static double Ratio(MediaPlan.Clip c) { return (c.CropA == null ? 1 : c.CropA[2] / c.CropA[3]) * Whole(c); }

        static double Whole(MediaPlan.Clip c) { return c.Kind == "image" ? c.Picture.Width / (double)c.Picture.Height : c.Info.ShownWidth / (double)c.Info.ShownHeight; }

        static void Frames(MediaPlan.Clip c, double from, double length, int n, int most, Action<Bitmap> use)
        {
            using (VideoSource v = new VideoSource(c.Path, from, c.Info))
                for (int i = 0; i < n; i++)
                {
                    Bitmap f = v.At(from + length * (i + 0.5) / n);
                    if (f == null) continue;
                    using (Bitmap up = Upright(f, v.Rotation, most)) use(up);
                }
        }

        static bool Inside(FilmJob job, MediaPlan.Clip c, Hidden h, string where)
        {
            double end = c.From + c.Length * c.Speed;
            if (h.What != "box" || h.Stays || h.At < 0 || h.At > c.From - 0.6 && h.At < end + 1.2) return true;
            job.Trouble.Add(where + "the box was measured at " + MediaSheet.Stamp(h.At) + ", but this clip uses " + MediaSheet.Stamp(c.From) + " to " + MediaSheet.Stamp(end) + " of the recording. at counts from the start of the recording: look at a moment inside that part and measure the box there");
            return false;
        }

        static void Studied(FilmJob job, MediaPlan.Clip c, string where)
        {
            Touch t = c.Touch;
            if (t == null || !t.Any || c.Kind != "video") return;
            double from = Math.Max(0, c.From - 0.6 * c.Speed), length = c.Length + (c.From - from) + 1.2 * c.Speed;
            if (c.Info.Seconds > 0) length = Math.Min(length, c.Info.Seconds - from);
            string key = Mark(c, from, length) + (c.Crop == null ? "" : string.Join(",", Array.ConvertAll(c.Info.Crop ?? new double[0], Sec))) + "|" + t.Spec;
            Touch had;
            lock (studied) if (studied.TryGetValue(key, out had)) { c.Touch = had; t = had; foreach (string s in had.Told) job.Notes.Add(where + s + "."); return; }
            foreach (Hidden h in t.Hides) if (h.How != "gone") Inside(job, c, h, where);
            if (t.Led != null) Inside(job, c, t.Led, where);
            if (job.Trouble.Count > 0) return;
            if (t.Fix != null) { Mend(job, c, where); if (job.Trouble.Count > 0 || job.Stop()) return; }
            object gate = new object();
            int busy = 0, hands = Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1));
            Action finish = delegate { lock (gate) while (busy > 0) Monitor.Wait(gate); };
            try
            {
                using (VideoSource v = new VideoSource(c.Path, from, c.Info))
                    t.Study(delegate(double at, int most, bool people, out double when, out List<double[]> faces)
                    {
                        faces = null;
                        Bitmap f = v.At(at);
                        when = v.When;
                        if (f == null) return null;
                        if (people)
                        {
                            Bitmap up = Upright(f, v.Rotation, 960);
                            List<double[]> found = faces = new List<double[]>();
                            lock (gate) { while (busy >= hands) Monitor.Wait(gate); busy++; }
                            ThreadPool.QueueUserWorkItem(delegate
                            {
                                try { found.AddRange(Faces.In(up)); }
                                finally { up.Dispose(); lock (gate) { busy--; Monitor.PulseAll(gate); } }
                            });
                        }
                        return Gray.Of(f, v.Rotation, most, 3);
                    }, from, length, c.Info.Fps, job.Stop, job.Phase, finish);
            }
            finally { finish(); }
            if (job.Stop()) throw new MediaException("stopped");
            foreach (string s in t.Told) job.Notes.Add(where + s + ".");
            lock (studied) { if (studied.Count > 40) studied.Clear(); studied[key] = t; }
        }

        static readonly Dictionary<string, Touch> studied = new Dictionary<string, Touch>();

        static void Ready(FilmJob job, MediaPlan.Clip c, string where, MediaPlan.Beside on)
        {
            Studied(job, c, where);
            Keyed k = c.Key;
            if (k == null) return;
            if (!k.Ready)
            {
                List<Bitmap> l = new List<Bitmap>();
                try
                {
                    Frames(c, c.From, c.Length, 4, 640, delegate(Bitmap b) { l.Add(new Bitmap(b)); });
                    if (l.Count == 0 || !k.Measure(l)) { job.Trouble.Add(where + "there is no " + (k.Wish.Length > 0 ? k.Wish : "green or blue") + " screen in this recording, so nothing can be taken out behind the person"); return; }
                    if (on != null && on.Place.IndexOf(' ') > 0 && c.View == null && k.Behind == null) c.CropA = c.CropB = k.Extent(l);
                }
                finally { foreach (Bitmap b in l) b.Dispose(); }
            }
            MediaPlan.Clip h = k.Behind;
            if (h == null) { if (k.Solid.IsEmpty && on == null) k.Solid = Color.Black; return; }
            if (h.Kind == "image") { if (h.Picture == null) using (Workspace.Picture p = Workspace.Picture.Load(h.Path)) h.Picture = Flat(p.Bitmap); }
            else if (h.Info == null)
            {
                h.Info = MediaInfo.Probe(h.Path);
                if (!h.Info.HasVideo) throw new MediaException(where + Path.GetFileName(h.Path) + " has no picture");
                h.Length = Math.Max(0.1, h.Info.Seconds - h.From);
            }
        }

        static Bitmap Flat(Bitmap b)
        {
            Bitmap f = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(f)) { g.Clear(Color.White); g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }
            return f;
        }

        static readonly Dictionary<string, double[]> lined = new Dictionary<string, double[]>();

        static AudioTrack Ear(ToolContext ctx, string path, double from, double to, out string bad)
        {
            AudioKeep k = new AudioKeep { Seconds = AudioFocus.DetailSeconds };
            AudioInfo i = AnalyzeAudioTool.Open(ctx, path, from, to, AudioFocus.DetailSeconds, k, out bad);
            return i == null ? null : AudioTrack.Build(i.Data.Mix.Kept.ToArray(), i.Data.Mix.DecRate, i.Start, false, ctx.Ct);
        }

        static double[] Same(ToolContext ctx, MediaInfo a, double at, MediaInfo b, double near, out string bad)
        {
            bad = null;
            bool all = a.Seconds <= 300;
            int part = all ? 0 : Math.Max(0, (int)(at / 120));
            double a0 = all ? 0 : Math.Max(0, Math.Min(part * 120 - 60, a.Seconds - 240)), a1 = a0 + (all ? 330 : 240);
            string pair = a.Path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(a.Path).Ticks + "|" + b.Path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(b.Path).Ticks;
            double[] had, known;
            bool told = !double.IsNaN(near);
            lock (lined) { if (lined.TryGetValue(pair + "|" + part, out had) && (!told || Math.Abs(had[0] - near) < 1.5)) return had; lined.TryGetValue(pair, out known); }
            if (told) known = new[] { near };
            AudioTrack x = Ear(ctx, a.Path, a0, a1, out bad);
            if (x == null) return null;
            List<double[]> looks = new List<double[]>();
            if (known != null && a1 - known[0] > 5) looks.Add(new[] { Math.Max(0, a0 - known[0] - 20), a1 - known[0] + 20 });
            if (told && looks.Count == 0) return new[] { near, 0, a0 };
            for (double w = 0; w < 28800 && !told; w += 300) { looks.Add(new[] { w, w + 600 }); if (w + 600 >= b.Seconds) break; }
            AudioDetail.Match best = null;
            foreach (double[] w in looks)
            {
                string none;
                AudioTrack y = Ear(ctx, b.Path, w[0], w[1], out none);
                if (ctx.Ct != null && ctx.Ct.IsCancelled) { bad = "Stopped."; return null; }
                if (y == null) continue;
                AudioDetail.Match m = AudioDetail.Line(x, y);
                if (told && Math.Abs(m.Offset + MediaShift.Audio(b.Path) - MediaShift.Audio(a.Path) - near) > 1.5) continue;
                if (m.Quality < 7 || m.Quality < m.Next * 1.6) continue;
                if (best == null || m.Quality > best.Quality) best = m;
                if (best.Quality > best.Next * 2.2) break;
            }
            if (best == null)
            {
                if (known != null) { bad = null; return new[] { known[0], 0, a0 }; }
                bad = Path.GetFileName(b.Path) + " can't be lined up with " + Path.GetFileName(a.Path) + ": they don't hear the same moment there";
                return null;
            }
            had = new[] { best.Offset + MediaShift.Audio(b.Path) - MediaShift.Audio(a.Path), best.Quality, a0 };
            lock (lined) { if (lined.Count > 200) lined.Clear(); lined[pair + "|" + part] = lined[pair] = had; }
            return had;
        }

        static MediaPlan.Step Lined(ToolContext ctx, MediaInfo a, double from, double length, MediaInfo b, out string bad, double told = -1)
        {
            MediaPlan.Step s = new MediaPlan.Step { Begin = from };
            double near = told >= 0 ? from - told : double.NaN;
            double[] x = Same(ctx, a, from + Math.Min(60, length / 2), b, near, out bad), y;
            if (x == null) return s;
            s.Off = x[0];
            s.Begin = x[2];
            string none;
            if (length > 360 && (y = Same(ctx, a, from + length - 60, b, near, out none)) != null && y[1] > 0 && y[2] > x[2] + 120 && Math.Abs(y[0] - x[0]) < (y[2] - x[2]) * 0.002) s.Rate = (y[0] - x[0]) / (y[2] - x[2]);
            return s;
        }

        static void Together(ToolContext ctx, FilmJob job, Scene s)
        {
            MediaPlan.Clip c = s.Clip;
            if (c == null || c.Kind != "video" || job.Trouble.Count > 0) return;
            string where = "clip " + s.No + ": ";
            if (job.Still) c.Length = Math.Min(c.Length, 0.6);
            if (c.Mic != null)
            {
                string bad = null;
                MediaInfo m = MediaInfo.Probe(c.Mic);
                if (!m.HasAudio) throw new MediaException(where + Path.GetFileName(c.Mic) + " has no sound");
                job.Phase("Lining up the sound");
                if (c.Info.HasAudio) c.MicStep = Lined(ctx, c.Info, c.From, c.Length, m, out bad, c.MicAt);
                else if (c.MicAt >= 0) c.MicStep = new MediaPlan.Step { Begin = c.From, Off = c.From - c.MicAt };
                else bad = Path.GetFileName(c.Path) + " has no sound of its own to line the other up with; say with from in sound which moment of " + Path.GetFileName(c.Mic) + " belongs to where the clip begins";
                if (bad != null) { job.Trouble.Add(where + bad); return; }
                double off = c.MicStep.At(c.From);
                c.MicInfo = m;
                job.Notes.Add(where + "its sound comes from " + Path.GetFileName(c.Mic) + ", lined up by itself (" + (off >= 0 ? "it began " + off.ToString("0.00", CultureInfo.InvariantCulture) + " s after the camera" : "it began " + (-off).ToString("0.00", CultureInfo.InvariantCulture) + " s before the camera") + ").");
            }
            Bleeps(ctx, job, s, where);
            if (job.Plan.AudioOnly) return;
            foreach (Scene k in s.Beside)
            {
                MediaPlan.Clip o = k.Clip;
                MediaPlan.Beside b = c.Others.Find(delegate(MediaPlan.Beside x) { return x.Clip == o; });
                if (o.Kind == "image") { using (Workspace.Picture p = Workspace.Picture.Load(o.Path)) o.Picture = Flat(p.Bitmap); continue; }
                Reads(ctx, job, k, null);
                if (job.Trouble.Count > 0) return;
                if (b.Sync)
                {
                    string bad;
                    job.Phase("Lining up the recordings");
                    b.Step = Lined(ctx, c.Info, c.From, c.Length, o.Info, out bad);
                    if (bad != null) { job.Trouble.Add(where + bad); return; }
                    double off = b.Step.At(c.From);
                    o.From = c.From - off;
                    if (o.From < 0) { job.Trouble.Add(where + Path.GetFileName(o.Path) + " only began " + (-o.From).ToString("0.0", CultureInfo.InvariantCulture) + " s after this moment; let the clip start at " + Sec(c.From - o.From)); return; }
                    o.Speed = c.Speed;
                    job.Notes.Add(where + Path.GetFileName(o.Path) + " runs in step with it, lined up by the sound.");
                }
                double need = c.Length / c.Speed * o.Speed, left = o.Info.Seconds > 0 ? o.Info.Seconds - o.From : need;
                if (left < need - 0.4) job.Notes.Add(where + Path.GetFileName(o.Path) + " ends " + ((need - left) / o.Speed).ToString("0.0", CultureInfo.InvariantCulture) + " s earlier, so its last picture stands still until the end.");
                o.Length = Math.Min(need, left);
            }
            if (c.Others != null)
            {
                foreach (MediaPlan.Beside b in c.Others) if (b.Clip.Kind == "video") Ready(job, b.Clip, where, b);
                if (job.Trouble.Count > 0) return;
                Seats(job, c);
            }
            if (c.Cell != null) Alike(job, c);
            if (c.Others != null)
                foreach (MediaPlan.Beside b in c.Others)
                {
                    MediaPlan.Clip o = b.Clip;
                    double want = b.Box.Width / (double)b.Box.Height, ar = Ratio(o), off = Math.Max(ar / want, want / ar);
                    o.Fit = "cover";
                    if (o.CropA != null) continue;
                    if (b.Place.IndexOf(' ') > 0 && o.View == null && o.Focus == null && o.Key == null)
                    {
                        double[] h = Head(o);
                        double fits = ar > want ? 1 : ar / want, z = h == null ? 1 : Math.Min(3, (b.Round ? 0.42 : 0.32) * fits / h[3]);
                        if (z > 1.05)
                        {
                            double tall = fits / z;
                            o.View = new[] { new[] { z } };
                            o.Focus = new[] { h[0] + h[2] / 2, h[1] + h[3] * 0.4 - (b.Round ? 0.44 : 0.36) * tall + 0.46 * tall };
                        }
                    }
                    if (off < 1.03 && o.View == null) continue;
                    double[] at = o.Focus ?? (o.Kind == "video" ? Face(o, o.Length, off >= 1.2 ? want : 0) : Faces.Middle(o.Picture)) ?? new[] { 0.5, 0.5 };
                    if (o.View == null) o.View = new[] { new[] { 1.0 } };
                    Aim(o, ar, at, want);
                }
            Ready(job, c, where, null);
        }

        static double[] Head(MediaPlan.Clip c)
        {
            double[] sum = new double[4];
            int n = 0;
            Action<Bitmap> look = delegate(Bitmap b)
            {
                List<double[]> l = Faces.In(b);
                if (l.Count == 0) return;
                for (int k = 0; k < 4; k++) sum[k] += l[0][k];
                n++;
            };
            if (c.Kind == "image") { look(c.Picture); if (n == 0) return null; }
            else { Frames(c, c.From, Math.Max(0.1, c.Length), 5, 960, look); if (n < 2) return null; }
            for (int k = 0; k < 4; k++) sum[k] /= n;
            return sum;
        }

        static void Alike(FilmJob job, MediaPlan.Clip c)
        {
            List<MediaPlan.Clip> all = new List<MediaPlan.Clip> { c };
            List<double> want = new List<double> { Wants(job.Plan, c) };
            foreach (MediaPlan.Beside b in c.Others) if (b.Place.IndexOf(' ') < 0) { all.Add(b.Clip); want.Add(b.Box.Width / (double)b.Box.Height); }
            if (all.Count < 2 || all.Exists(delegate(MediaPlan.Clip k) { return k.View != null || k.Focus != null || k.Key != null || k.Touch != null && k.Touch.Led != null; })) return;
            List<double[]> heads = new List<double[]>();
            foreach (MediaPlan.Clip k in all) { double[] h = Head(k); if (h == null) return; heads.Add(h); }
            double most = 0;
            double[] tall = new double[all.Count], fits = new double[all.Count];
            for (int i = 0; i < all.Count; i++) { double ar = Ratio(all[i]); fits[i] = ar > want[i] ? 1 : ar / want[i]; tall[i] = heads[i][3] / fits[i]; most = Math.Max(most, tall[i]); }
            for (int i = 0; i < all.Count; i++) most = Math.Min(most, tall[i] * 1.9);
            most = Math.Min(0.5, most);
            for (int i = 0; i < all.Count; i++)
            {
                double z = Math.Max(1, Math.Min(1.9, most / tall[i])), h = fits[i] / z, eyes = heads[i][1] + heads[i][3] * 0.4;
                all[i].View = new[] { new[] { z } };
                all[i].Focus = new[] { heads[i][0] + heads[i][2] / 2, eyes - 0.38 * h + 0.46 * h };
                all[i].Fit = "cover";
            }
        }

        static void Bleeps(ToolContext ctx, FilmJob job, Scene s, string where)
        {
            MediaPlan.Clip c = s.Clip;
            List<object> all = new List<object>(s.Bleep);
            all.AddRange(job.Bleep);
            if (all.Count == 0 || !c.Info.HasAudio || c.Mute) return;
            List<double[]> l = new List<double[]>();
            Heard h = null;
            foreach (object o in all)
            {
                List<object> pair = o as List<object>;
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (pair != null && pair.Count == 2) d = Json.O("from", pair[0], "to", pair[1]);
                if (d != null)
                {
                    double a = Time(d, "from", Time(d, "at", -1)), b = Time(d, "to", a + 0.5);
                    if (a < 0 || b <= a) job.Trouble.Add(where + "bleep takes words, or [from, to] in the recording"); else l.Add(new[] { a, b });
                    continue;
                }
                string w = Convert.ToString(o, CultureInfo.InvariantCulture).Trim();
                if (w.Length == 0) continue;
                if (h == null)
                {
                    h = Heard.Of(c.Path, job.Stop, job.Phase);
                    string bad = h.Listen(ctx, c.From, c.From + c.Length, job.Phase);
                    if (bad != null) throw new MediaException(bad);
                }
                List<double[]> found = Heard.Spots(h.Words(c.From, c.From + c.Length), w);
                if (found.Count == 0) { if (s.Bleep.Contains(o)) job.Notes.Add(where + "\"" + w + "\" isn't heard in it, so nothing was beeped out there. Give the moment as [from, to] if you hear it."); }
                else { l.AddRange(found); job.Bleeped.Add(w); }
            }
            if (l.Count > 0) c.Bleeps = l;
        }

        static string Starred(MediaPlan.Clip c, SaidWord w)
        {
            if (c.Bleeps == null) return w.Text;
            double mid = (w.From + w.To) / 2;
            return c.Bleeps.Exists(delegate(double[] b) { return mid > b[0] && mid < b[1]; }) ? Regex.Replace(w.Text, @"[\p{L}\p{Nd}][\p{L}\p{Nd}'\u2019-]*", delegate(Match m) { return m.Value.Substring(0, 1) + "***"; }) : w.Text;
        }

        static void Ways(FilmJob job, Scene s, MediaPlan.Clip c)
        {
            if (c.Kind != "video" || job.Plan.AudioOnly) return;
            double want = Wants(job.Plan, c), ar = c.Info.ShownWidth / (double)c.Info.ShownHeight, bw = ar > want ? want / ar : 1, bh = ar > want ? 1 : ar / want;
            List<double[]> way = new List<double[]>();
            Hidden led = c.Touch == null ? null : c.Touch.Led;
            if (led != null)
            {
                double[][] l = led.Ways.Count == 0 ? null : led.Ways[0];
                if (l == null || l.Length < 2) { if (l != null) job.Notes.Add("clip " + s.No + ": there was nothing to follow."); }
                else
                {
                    double z = c.View != null && c.View[0][0] > 1.01 ? c.View[0][0] : Math.Max(bw, bh) - Math.Min(bw, bh) < 0.12 ? 1.6 : 1, w = bw / z, h = bh / z, step = 1 / 15.0, from = Math.Max(0, c.From - 1), to = c.From + c.Length + 1;
                    int n = (int)Math.Ceiling((to - from) / step) + 1;
                    double[] x = new double[n], y = new double[n];
                    double[] last = null;
                    for (int i = 0; i < n; i++)
                    {
                        double t = from + i * step;
                        double[] b = Touch.Where(l, t);
                        if (b == null && last == null) b = Touch.Where(l, l[0][0]);
                        if (b != null) last = b;
                        x[i] = last[0]; y[i] = last[1] + (led.What == "faces" ? h * 0.06 : 0);
                    }
                    Eased(x, w * 0.14, 15); Eased(y, h * 0.14, 15);
                    for (int i = 0; i < n; i++) way.Add(new[] { from + i * step, Math.Max(0, Math.Min(1 - w, x[i] - w / 2)), Math.Max(0, Math.Min(1 - h, y[i] - h / 2)), w, h });
                }
            }
            if (s.Zooms.Count > 0)
            {
                double[] at = c.Focus ?? new[] { 0.5, 0.5 }, whole = { Math.Max(0, Math.Min(1 - bw, at[0] - bw / 2)), Math.Max(0, Math.Min(1 - bh, at[1] - bh / 2)), bw, bh };
                List<double[]> zooms = new List<double[]>(s.Zooms);
                zooms.Sort(delegate(double[] a, double[] b) { return a[0].CompareTo(b[0]); });
                List<double[]> keys = new List<double[]>();
                const double Go = 0.7;
                double lasts = c.Length / c.Speed;
                for (int i = 0; i < zooms.Count; i++)
                {
                    double[] z = zooms[i];
                    double w = bw / z[4], h = bh / z[4];
                    keys.Add(new[] { z[0] < 0.06 ? -9 : z[0], Math.Max(0, Math.Min(1 - w, z[2] - w / 2)), Math.Max(0, Math.Min(1 - h, z[3] - h / 2)), w, h });
                    if ((i + 1 >= zooms.Count || zooms[i + 1][0] > z[1] + Go + 0.6) && z[1] + Go + 0.5 < lasts) keys.Add(new[] { z[1], whole[0], whole[1], bw, bh });
                }
                double[] now = whole;
                for (double t = -1; t <= lasts + 1; t += 1 / 60.0)
                {
                    double[] r = now = whole;
                    for (int i = 0; i < keys.Count && keys[i][0] <= t; i++)
                    {
                        double[] to = { keys[i][1], keys[i][2], keys[i][3], keys[i][4] };
                        double p = Math.Min(1, (t - keys[i][0]) / Go), e = p < 0.5 ? 4 * p * p * p : 1 - Math.Pow(-2 * p + 2, 3) / 2;
                        double size = now[2] * Math.Pow(to[2] / now[2], e), q = Math.Abs(to[2] - now[2]) < 1e-4 ? e : (size - now[2]) / (to[2] - now[2]);
                        r = new double[4];
                        for (int k = 0; k < 4; k++) r[k] = now[k] + (to[k] - now[k]) * q;
                        now = r;
                    }
                    way.Add(new[] { c.From + (c.Back ? lasts - t : t) * c.Speed, r[0], r[1], r[2], r[3] });
                }
                if (c.Back) way.Reverse();
            }
            if (way.Count < 2) return;
            c.Way = way.ToArray();
            c.Fit = "cover";
            if (c.View == null) c.View = new[] { new[] { 1.0 } };
            if (c.Focus == null) c.Focus = new[] { 0.5, 0.5 };
        }

        static void Eased(double[] v, double most, int wide)
        {
            int n = v.Length;
            double[] raw = (double[])v.Clone(), sums = new double[n + 1];
            for (int round = 0; round < 26; round++)
            {
                bool last = round > 23;
                int reach = last ? 4 : wide;
                for (int i = 0; i < n; i++) sums[i + 1] = sums[i] + v[i];
                for (int i = 0; i < n; i++)
                {
                    int r = Math.Min(reach, Math.Min(i, n - 1 - i));
                    double m = (sums[i + r + 1] - sums[i - r]) / (2 * r + 1);
                    v[i] = last ? m : Math.Max(raw[i] - most, Math.Min(raw[i] + most, m));
                }
            }
        }

        static void Held(MediaPlan.Clip c, List<MediaPlan.Clip> pieces)
        {
            MediaPlan.Clip last = pieces[pieces.Count - 1];
            double fps = c.Info.Fps > 0 ? c.Info.Fps : 30, stop = c.Back ? last.From : Math.Max(last.From, last.From + last.Length * last.Speed - 1.5 / fps);
            MediaPlan.Clip still = last.Part(last.From, c.Hold);
            still.From = stop; still.Speed = 1e-6; still.Back = false; still.Lag = 0;
            still.FadeOut = last.FadeOut; last.FadeOut = 0;
            if (last.View != null) still.View = new[] { (double[])last.View[last.View.Length - 1].Clone() };
            if (last.Others != null) still.Others = last.Others.ConvertAll(delegate(MediaPlan.Beside o) { MediaPlan.Beside n = o.Same(); n.Clip = o.Clip.Part(o.Clip.From + last.Length * o.Clip.Speed, 1); n.Clip.Speed = 1e-6; return n; });
            if (still.Key != null) { still.Key = still.Key.Same(); still.Key.Later += last.Length; }
            still.Mute = true;
            pieces.Add(still);
        }

        static void Bare(FilmJob job)
        {
            Dictionary<string, int> hidden = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Action<Action<MediaPlan.Clip, int>> each = delegate(Action<MediaPlan.Clip, int> look)
            {
                foreach (Scene s in job.Scenes)
                {
                    if (s.Clip != null && s.Clip.Kind == "video") look(s.Clip, s.No);
                    foreach (Scene b in s.Beside) if (b.Clip != null && b.Clip.Kind == "video") look(b.Clip, s.No);
                    foreach (Over o in s.Overs) if (o.Scene != null && o.Scene.Clip != null && o.Scene.Clip.Kind == "video") look(o.Scene.Clip, s.No);
                }
            };
            each(delegate(MediaPlan.Clip c, int no) { if (c.Touch != null && c.Touch.Hides.Exists(delegate(Hidden h) { return h.What == "faces"; }) && !hidden.ContainsKey(c.Path)) hidden[c.Path] = no; });
            List<string> open = new List<string>();
            each(delegate(MediaPlan.Clip c, int no) { if (hidden.ContainsKey(c.Path) && (c.Touch == null || c.Touch.Hides.Count == 0)) { string n = no.ToString(CultureInfo.InvariantCulture); if (!open.Contains(n)) open.Add(n); } });
            if (open.Count > 0) job.Faults.Add("faces are hidden in one part of a recording and not in another: clip " + string.Join(", ", open.ToArray()) + " shows the same recording without hide");
        }

        static void Brand(FilmJob job)
        {
            MediaPlan.Logo m = job.Plan.Mark;
            if (m == null || job.Plan.AudioOnly || m.Picture != null) return;
            double W = job.Plan.Width, H = job.Plan.Height, least = Math.Min(W, H);
            bool wide = W >= H * 1.05;
            using (Workspace.Picture p = Workspace.Picture.Load(m.Path))
            {
                Bitmap b = p.Bitmap;
                Rectangle ink = Inked(b);
                double w = W * (m.Size > 0 ? Math.Max(0.03, Math.Min(0.6, m.Size)) : wide ? 0.13 : 0.24), h = w * ink.Height / ink.Width, tall = m.Size > 0 ? H * 0.5 : H * (wide ? 0.1 : 0.07);
                if (h > tall) { h = tall; w = h * ink.Width / ink.Height; }
                int iw = Math.Max(4, (int)Math.Round(w)), ih = Math.Max(4, (int)Math.Round(h));
                m.Picture = new Bitmap(iw, ih, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(m.Picture))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    ia.SetColorMatrix(new ColorMatrix { Matrix33 = (float)m.See });
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(b, new Rectangle(0, 0, iw, ih), ink.X, ink.Y, ink.Width, ink.Height, GraphicsUnit.Pixel, ia);
                }
                double side = least * 0.045, top = wide ? least * 0.045 : H * 0.05, low = wide ? least * 0.045 : H * 0.1;
                m.At = new Point((int)Math.Round(m.Place.EndsWith("left", StringComparison.Ordinal) ? side : m.Place.EndsWith("right", StringComparison.Ordinal) ? W - side - iw : (W - iw) / 2), (int)Math.Round(m.Place.StartsWith("bottom", StringComparison.Ordinal) ? H - low - ih : m.Place.StartsWith("top", StringComparison.Ordinal) ? top : (H - ih) / 2));
            }
        }

        static Rectangle Inked(Bitmap b)
        {
            int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int[] row = new int[b.Width];
                for (int y = 0; y < b.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length);
                    for (int x = 0; x < row.Length; x++) if ((row[x] >> 24 & 255) > 12) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                }
            }
            finally { b.UnlockBits(d); }
            return x1 < x0 ? new Rectangle(0, 0, b.Width, b.Height) : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        void Mark(ToolContext ctx, Dictionary<string, object> a, FilmJob job)
        {
            object v = First(a, "bleep", "beep");
            if (v != null) job.Bleep.AddRange(v as List<object> ?? new List<object> { v });
            v = First(a, "logo", "watermark");
            if (v == null) return;
            Dictionary<string, object> d = v as Dictionary<string, object> ?? Json.O("path", v);
            string file = Str(d, "path", "file", "image", "picture"), p = (Str(d, "place", "position", "corner") ?? "top right").ToLowerInvariant();
            if (file == null) { job.Trouble.Add("logo needs path, a picture (.png with a see-through ground is best)"); return; }
            file = FileFor(ctx, file, job.Trouble, "logo: ");
            if (file == null) return;
            if (Path.GetExtension(file).Equals(".svg", StringComparison.OrdinalIgnoreCase)) { job.Trouble.Add("logo: " + Path.GetFileName(file) + " is a drawing in vectors. Save it as a .png with a see-through ground first (a small page with the logo alone, taken as a picture), then give that"); return; }
            double size = Num(d, "size", 0), see = Num(d, "opacity", Num(d, "see", 0.92));
            bool low = Regex.IsMatch(p, "bottom|low"), mid = Regex.IsMatch(p, "cent|middle") && !p.Contains("top") && !low;
            job.Plan.Mark = new MediaPlan.Logo { Path = file, Size = size > 1 ? size / 100 : size, See = Math.Max(0.05, Math.Min(1, see > 1 ? see / 100 : see)), From = Time(d, "from", 0), To = Time(d, "to", 1e9), Place = mid ? "middle" : (low ? "bottom" : "top") + (p.Contains("left") ? " left" : p.Contains("cent") || p.Contains("middle") ? " middle" : " right") };
        }
    }
}
