using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    class EditMediaTool : FileJobTool
    {
        static readonly string[] Outputs = { ".mp4", ".m4a", ".mp3", ".wav" };
        static readonly string[] PictureExts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".heif" };

        public override string Name { get { return "edit_media"; } }
        public override string Description { get { return "Edit video and sound on the user's PC with Windows' own codecs and save MP4 (H.264 video, AAC sound) or sound only (.m4a, .mp3, .wav). Join and trim clips, add pictures and title cards, captions, sound effects at given moments, background music and fades. Times look like 1:23 or 83.5 (seconds). clips play in order: {path, from, to, volume, mute, fit} for a video or sound file, {image, seconds, fit} for a picture, {text, subtitle, seconds, background, color} for a title card; fit is contain (default), cover or blur (the clip over a blurred copy of itself, good for phone videos in a wide frame). sounds: [{path, at, volume, from, to}] are mixed in at moments of the result. music: {path, volume (default 0.3), from} plays under everything and loops. captions: [{text, from, to, position: bottom/top/center, size}] or an .srt file. transition: cut (default) or fade. size: 1080p, 720p, 4k, vertical (1080x1920), square or WxH (default: the first video's). fps: default the first video's. After a video is made you see frames from it to check the result. Without clips it describes a video or sound file (path) and shows its frames at times."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> clips = P("array", "What plays, in order");
                clips["items"] = Json.O("type", "object");
                Dictionary<string, object> sounds = P("array", "Sound effects mixed in at moments of the result");
                sounds["items"] = Json.O("type", "object");
                Dictionary<string, object> music = P("object", "Background music {path, volume, from}");
                return Obj("clips", clips, false,
                           "output", P("string", "The file to make: .mp4, or .m4a/.mp3/.wav for sound only (default video.mp4)"), false,
                           "sounds", sounds, false,
                           "music", music, false,
                           "captions", P("array", "Captions [{text, from, to, position, size}] or the path of an .srt file"), false,
                           "transition", P("string", "cut or fade"), false,
                           "fade", P("number", "Fade length in seconds for transition fade (default 0.5)"), false,
                           "size", P("string", "1080p, 720p, 4k, vertical, square or WxH"), false,
                           "fps", P("number", "Frames per second"), false,
                           "path", P("string", "Without clips: a video or sound file to describe and look at"), false,
                           "times", P("array", "Without clips: moments to show frames from"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            object c;
            bool making = a != null && a.TryGetValue("clips", out c) && c != null;
            return making ? "Make " + ReadFileTool.Short(S(a, "output") ?? "video.mp4") : "Look at " + ReadFileTool.Short(S(a, "path"));
        }

        static double Time(Dictionary<string, object> e, string k, double def)
        {
            object v;
            if (e == null || !e.TryGetValue(k, out v) || v == null) return def;
            if (v is double) return (double)v;
            if (v is long) return (long)v;
            string s = Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
            if (s.Length == 0) return def;
            double t;
            if (!VideoFrames.TryTime(s, out t)) throw new MediaException("\"" + s + "\" is not a time; write 1:23 or 83.5");
            return t;
        }

        static double Num(Dictionary<string, object> e, string k, double def)
        {
            object v;
            if (e == null || !e.TryGetValue(k, out v) || v == null) return def;
            if (v is double) return (double)v;
            if (v is long) return (long)v;
            double d;
            string s = Convert.ToString(v, CultureInfo.InvariantCulture).Trim().TrimEnd('%');
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return Convert.ToString(v, CultureInfo.InvariantCulture).Trim().EndsWith("%") ? d / 100 : d;
            throw new MediaException(k + " should be a number");
        }

        static string Str(Dictionary<string, object> e, params string[] keys)
        {
            foreach (string k in keys)
            {
                object v;
                if (e != null && e.TryGetValue(k, out v) && v != null)
                {
                    string s = Convert.ToString(v, CultureInfo.InvariantCulture);
                    if (s.Trim().Length > 0) return s;
                }
            }
            return null;
        }

        static List<Dictionary<string, object>> Objects(Dictionary<string, object> a, string k)
        {
            List<Dictionary<string, object>> l = new List<Dictionary<string, object>>();
            object v;
            if (a == null || !a.TryGetValue(k, out v) || v == null) return l;
            if (v is string && ((string)v).TrimStart().StartsWith("[", StringComparison.Ordinal)) v = Json.TryParse((string)v);
            if (v is Dictionary<string, object>) v = new List<object> { v };
            List<object> arr = v as List<object>;
            if (arr == null) throw new MediaException(k + " must be a list of objects");
            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null && o is string) d = Json.TryParse((string)o) as Dictionary<string, object>;
                if (d == null) throw new MediaException(k + " must be a list of objects");
                l.Add(d);
            }
            return l;
        }

        static Color Paint(string s, Color def)
        {
            if (string.IsNullOrEmpty(s)) return def;
            try
            {
                string t = s.Trim();
                if (Regex.IsMatch(t, "^[0-9A-Fa-f]{6}$")) t = "#" + t;
                Color c = ColorTranslator.FromHtml(t);
                return Color.FromArgb(255, c);
            }
            catch (Exception) { throw new MediaException("\"" + s + "\" is not a color"); }
        }

        internal static bool Sized(string s, out int w, out int h)
        {
            w = h = 0;
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "": return false;
                case "1080p": case "fullhd": case "full hd": case "hd": w = 1920; h = 1080; return true;
                case "720p": w = 1280; h = 720; return true;
                case "4k": case "2160p": case "uhd": w = 3840; h = 2160; return true;
                case "1440p": w = 2560; h = 1440; return true;
                case "vertical": case "portrait": case "9:16": case "shorts": case "reels": w = 1080; h = 1920; return true;
                case "square": case "1:1": w = 1080; h = 1080; return true;
                case "4:5": w = 1080; h = 1350; return true;
            }
            Match m = Regex.Match(s, @"^\s*(\d{2,5})\s*[x×*]\s*(\d{2,5})\s*$");
            if (!m.Success) throw new MediaException("size should be 1080p, 720p, 4k, vertical, square or WxH");
            w = int.Parse(m.Groups[1].Value); h = int.Parse(m.Groups[2].Value);
            return true;
        }

        internal sealed class Result
        {
            public string Text = "";
            public string Sheet;
            public MediaInfo Info;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            ToolOutcome fail;
            object clipArg;
            bool making = a != null && a.TryGetValue("clips", out clipArg) && clipArg != null;
            try
            {
                if (!making) return Look(ctx, a);
                MediaPlan plan = new MediaPlan();
                string output = Output(ctx, S(a, "output"), "video.mp4", out fail);
                if (output == null) return fail;
                string ext = Path.GetExtension(output).ToLowerInvariant();
                if (Array.IndexOf(Outputs, ext) < 0) return ToolOutcome.Fail("output must be .mp4, or .m4a, .mp3 or .wav for sound only");
                plan.Output = output;
                plan.AudioOnly = ext != ".mp4";
                foreach (Dictionary<string, object> e in Objects(a, "clips"))
                {
                    MediaPlan.Clip c = new MediaPlan.Clip();
                    string p = Str(e, "path", "file", "video", "audio", "src");
                    string img = Str(e, "image", "picture", "photo");
                    if (p != null && Array.IndexOf(PictureExts, Path.GetExtension(p).ToLowerInvariant()) >= 0) { img = p; p = null; }
                    if (p != null)
                    {
                        c.Path = Input(ctx, p, out fail);
                        if (c.Path == null) return fail;
                        c.Kind = "video";
                        c.From = Time(e, "from", Time(e, "start", 0));
                        double to = Time(e, "to", Time(e, "end", -1));
                        double secs = Time(e, "seconds", Time(e, "duration", -1));
                        c.Length = to >= 0 ? to - c.From : secs;
                        if (to >= 0 && to <= c.From) throw new MediaException(Path.GetFileName(c.Path) + ": to must come after from");
                    }
                    else if (img != null)
                    {
                        c.Path = Input(ctx, img, out fail);
                        if (c.Path == null) return fail;
                        c.Kind = "image";
                        c.Length = Time(e, "seconds", Time(e, "duration", 3));
                    }
                    else
                    {
                        c.Kind = "card";
                        c.Text = Str(e, "text", "title") ?? "";
                        c.Subtitle = Str(e, "subtitle", "subtext") ?? "";
                        c.Length = Time(e, "seconds", Time(e, "duration", 3));
                        c.Back = Paint(Str(e, "background", "back"), Color.Black);
                        c.Fore = Paint(Str(e, "color", "text_color"), c.Back.GetBrightness() > 0.6f ? Color.FromArgb(20, 22, 26) : Color.White);
                    }
                    if (c.Kind != "video" && c.Length <= 0) throw new MediaException("seconds must be more than 0");
                    if (plan.AudioOnly && c.Kind != "video") throw new MediaException("a sound-only file can't hold pictures or title cards");
                    c.Volume = Num(e, "volume", 1);
                    c.Mute = OfficeArgs.Bool(e, "mute");
                    c.Fit = (Str(e, "fit") ?? "contain").Trim().ToLowerInvariant();
                    if (c.Fit != "contain" && c.Fit != "cover" && c.Fit != "blur") throw new MediaException("fit must be contain, cover or blur");
                    c.FadeIn = Time(e, "fade_in", 0);
                    c.FadeOut = Time(e, "fade_out", 0);
                    plan.Clips.Add(c);
                }
                if (plan.Clips.Count == 0) throw new MediaException("clips is empty");
                if (plan.Clips.Count > 200) throw new MediaException("at most 200 clips");
                foreach (Dictionary<string, object> e in Objects(a, "sounds"))
                {
                    string p = Str(e, "path", "file", "sound");
                    if (p == null) throw new MediaException("each sound needs a path");
                    MediaPlan.Sound s = new MediaPlan.Sound();
                    s.Path = Input(ctx, p, out fail);
                    if (s.Path == null) return fail;
                    s.At = Time(e, "at", Time(e, "time", 0));
                    s.From = Time(e, "from", 0);
                    double to = Time(e, "to", -1);
                    s.Length = to > s.From ? to - s.From : Time(e, "seconds", -1);
                    s.Volume = Num(e, "volume", 1);
                    s.FadeIn = Time(e, "fade_in", 0);
                    s.FadeOut = Time(e, "fade_out", 0);
                    plan.Sounds.Add(s);
                }
                object mv;
                if (a.TryGetValue("music", out mv) && mv != null)
                {
                    Dictionary<string, object> e = mv as Dictionary<string, object>;
                    if (e == null && mv is string) e = new Dictionary<string, object> { { "path", mv } };
                    string p = Str(e, "path", "file");
                    if (p == null) throw new MediaException("music needs a path");
                    MediaPlan.Sound m = new MediaPlan.Sound();
                    m.Path = Input(ctx, p, out fail);
                    if (m.Path == null) return fail;
                    m.Volume = Num(e, "volume", 0.3);
                    m.From = Time(e, "from", 0);
                    m.At = Time(e, "at", 0);
                    m.FadeIn = Time(e, "fade_in", 1);
                    m.FadeOut = Time(e, "fade_out", 2);
                    plan.Music = m;
                }
                object cv;
                if (a.TryGetValue("captions", out cv) && cv != null)
                {
                    string cs = cv as string;
                    if (cs != null && !cs.TrimStart().StartsWith("[", StringComparison.Ordinal))
                    {
                        string text = cs;
                        if (cs.IndexOf("-->", StringComparison.Ordinal) < 0)
                        {
                            string sp = Input(ctx, cs.Trim(), out fail);
                            if (sp == null) return fail;
                            text = File.ReadAllText(sp);
                        }
                        plan.Captions.AddRange(Captions.Srt(text));
                        if (plan.Captions.Count == 0) throw new MediaException("the captions file has no timed lines");
                    }
                    else
                        foreach (Dictionary<string, object> e in Objects(a, "captions"))
                        {
                            MediaPlan.Caption c = new MediaPlan.Caption();
                            c.Text = (Str(e, "text") ?? "").Replace("\\n", "\n").Trim();
                            if (c.Text.Length == 0) continue;
                            c.From = Time(e, "from", Time(e, "at", 0));
                            c.To = Time(e, "to", c.From + Time(e, "seconds", 3));
                            if (c.To <= c.From) throw new MediaException("a caption's to must come after its from");
                            c.Position = (Str(e, "position") ?? "bottom").Trim().ToLowerInvariant();
                            c.Size = Num(e, "size", 1);
                            plan.Captions.Add(c);
                        }
                }
                if (plan.AudioOnly && plan.Captions.Count > 0) throw new MediaException("a sound-only file can't show captions");
                string transition = (S(a, "transition") ?? "cut").Trim().ToLowerInvariant();
                if (transition != "cut" && transition != "fade" && transition != "none") throw new MediaException("transition must be cut or fade");
                double fade = transition == "fade" ? Math.Max(0.05, Math.Min(3, D(a, "fade", 0.5))) : 0;
                int sw = 0, sh = 0;
                bool sized = Sized(S(a, "size"), out sw, out sh);
                double fps = D(a, "fps", 0);
                ctx.Ui.Phase("Reading the clips");
                Func<bool> stop = delegate { return ctx.Ct != null && ctx.Ct.IsCancelled; };
                Result r = MediaThread.Run<Result>(delegate { return Make(plan, fade, sized, sw, sh, fps, stop, delegate(string ph) { ctx.Ui.Phase(ph); }, ctx.Cfg.Vision); }, stop);
                ctx.Ui.Phase("");
                ToolOutcome o = ToolOutcome.Ok("Saved " + Rel(ctx, output) + ". " + r.Text + (plan.AudioOnly || plan.Clips.Count + plan.Captions.Count < 2 ? "" : DesignGuide.Nudge(ctx, "video")), "made " + Path.GetFileName(output));
                o.Paths = new List<string> { output };
                if (r.Sheet != null) o.Images = Show(ctx, new List<string> { r.Sheet }, 1);
                return o;
            }
            catch (MediaException e)
            {
                ctx.Ui.Phase("");
                return ToolOutcome.Fail(e.Message);
            }
            catch (IOException e)
            {
                ctx.Ui.Phase("");
                return ToolOutcome.Fail(Problem(e) + ". If the output is open in a player, close it and try again.");
            }
        }

        ToolOutcome Look(ToolContext ctx, Dictionary<string, object> a)
        {
            ToolOutcome fail;
            string path = Input(ctx, S(a, "path"), out fail);
            if (path == null) return fail;
            List<double> want;
            object tv;
            a.TryGetValue("times", out tv);
            string bad = VideoFrames.ParseTimes(tv, out want);
            if (bad != null) return ToolOutcome.Fail(bad);
            Result r = MediaThread.Run<Result>(delegate
            {
                Result res = new Result();
                MediaInfo m = MediaInfo.Probe(path);
                res.Info = m;
                StringBuilder sb = new StringBuilder();
                sb.Append(Path.GetFileName(path)).Append(": ").Append(MediaSheet.Stamp(m.Seconds));
                if (m.HasVideo) sb.Append(", ").Append(m.ShownWidth).Append('x').Append(m.ShownHeight).Append(" at ").Append(Math.Round(m.Fps, 2).ToString(CultureInfo.InvariantCulture)).Append(" fps").Append(m.VideoCodec.Length > 0 ? ", " + m.VideoCodec : "").Append(m.Rotation != 0 ? ", turned " + m.Rotation + " degrees" : "");
                if (m.HasAudio) sb.Append(", sound ").Append(m.AudioCodec.Length > 0 ? m.AudioCodec + " " : "").Append(m.Rate / 1000.0).Append(" kHz ").Append(m.Channels == 1 ? "mono" : m.Channels == 2 ? "stereo" : m.Channels + " channels");
                else sb.Append(", no sound");
                sb.Append('.');
                if (m.HasVideo && ctx.Cfg.Vision)
                {
                    List<double> times = want.Count > 0 ? want : VideoFrames.Spread(0, m.Seconds, 6);
                    List<double> keep = new List<double>();
                    foreach (double t in times) if (t <= m.Seconds + 0.01 && keep.Count < 9) keep.Add(Math.Min(t, Math.Max(0, m.Seconds - 0.05)));
                    if (keep.Count < times.Count) sb.Append(" Times past the end were left out.");
                    using (Bitmap sheet = MediaSheet.Frames(path, keep, m))
                        if (sheet != null) { res.Sheet = Temp("frames"); sheet.Save(res.Sheet, System.Drawing.Imaging.ImageFormat.Png); sb.Append(" The picture shows frames at ").Append(Join(keep)).Append('.'); }
                }
                res.Text = sb.ToString();
                return res;
            }, delegate { return ctx.Ct != null && ctx.Ct.IsCancelled; });
            ToolOutcome o = ToolOutcome.Ok(r.Text, "looked at " + Path.GetFileName(path));
            if (r.Sheet != null) o.Images = Show(ctx, new List<string> { r.Sheet }, 1);
            return o;
        }

        static string Join(List<double> times)
        {
            List<string> l = new List<string>();
            List<double> s = new List<double>(times);
            s.Sort();
            foreach (double t in s) l.Add(MediaSheet.Stamp(t));
            return string.Join(", ", l.ToArray());
        }

        static string Temp(string kind)
        {
            string dir = Path.Combine(Path.GetTempPath(), "MinGent");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, kind + "-" + Guid.NewGuid().ToString("N").Substring(0, 10) + ".png");
        }

        internal static Result Make(MediaPlan plan, double fade, bool sized, int sw, int sh, double fps, Func<bool> stop, Action<string> phase, bool vision)
        {
            try
            {
                MediaInfo first = null;
                foreach (MediaPlan.Clip c in plan.Clips)
                {
                    if (c.Kind == "video")
                    {
                        c.Info = MediaInfo.Probe(c.Path);
                        string name = Path.GetFileName(c.Path);
                        if (!c.Info.HasVideo && !c.Info.HasAudio) throw new MediaException(name + " has no picture or sound Windows can read");
                        if (!c.Info.HasVideo) c.Kind = "card";
                        if (plan.AudioOnly && !c.Info.HasAudio) throw new MediaException(name + " has no sound");
                        if (c.Info.Seconds > 0 && c.From >= c.Info.Seconds) throw new MediaException(name + " is only " + MediaSheet.Stamp(c.Info.Seconds) + " long, so it can't start at " + MediaSheet.Stamp(c.From));
                        if (c.Length <= 0) c.Length = c.Info.Seconds - c.From;
                        if (c.Info.Seconds > 0 && c.From + c.Length > c.Info.Seconds + 0.05) c.Length = c.Info.Seconds - c.From;
                        if (c.Length <= 0) throw new MediaException("Windows doesn't know how long " + name + " is; give to");
                        if (c.Info.HasVideo && first == null) first = c.Info;
                        c.Label = name + (c.From > 0 || c.Info.Seconds - (c.From + c.Length) > 0.05 ? " " + MediaSheet.Stamp(c.From) + "-" + MediaSheet.Stamp(c.From + c.Length) : "");
                    }
                    else if (c.Kind == "image")
                    {
                        using (Workspace.Picture p = Workspace.Picture.Load(c.Path)) c.Picture = new Bitmap(p.Bitmap);
                        c.Label = Path.GetFileName(c.Path);
                    }
                    else c.Label = c.Text.Length > 0 ? "title card \"" + OfficeXml.Short(c.Text, 40) + "\"" : "blank card";
                }
                if (!plan.AudioOnly)
                {
                    int w = sw, h = sh;
                    if (!sized)
                    {
                        if (first != null) { w = first.ShownWidth; h = first.ShownHeight; }
                        else
                        {
                            MediaPlan.Clip img = plan.Clips.Find(delegate(MediaPlan.Clip x) { return x.Kind == "image"; });
                            if (img != null && img.Picture.Width >= 320) { w = img.Picture.Width; h = img.Picture.Height; }
                            else { w = 1920; h = 1080; }
                        }
                        double scale = Math.Min(1, Math.Min((w >= h ? 3840.0 : 2160.0) / w, (w >= h ? 2160.0 : 3840.0) / h));
                        w = (int)Math.Round(w * scale); h = (int)Math.Round(h * scale);
                    }
                    if (w < 64 || h < 64 || w > 4096 || h > 4096) throw new MediaException("the size must be between 64 and 4096 pixels on each side");
                    plan.Width = w & ~1;
                    plan.Height = h & ~1;
                    if (fps > 0)
                    {
                        if (fps > 120) throw new MediaException("fps must be 120 or less");
                        if (Math.Abs(fps - 29.97) < 0.01) { plan.FpsNum = 30000; plan.FpsDen = 1001; }
                        else if (Math.Abs(fps - 59.94) < 0.01) { plan.FpsNum = 60000; plan.FpsDen = 1001; }
                        else if (Math.Abs(fps - 23.976) < 0.01) { plan.FpsNum = 24000; plan.FpsDen = 1001; }
                        else { plan.FpsNum = (int)Math.Round(fps * 1000); plan.FpsDen = 1000; }
                    }
                    else if (first != null && first.Fps > 1)
                    {
                        if (first.Fps > 60.5) { plan.FpsNum = 60; plan.FpsDen = 1; }
                        else { plan.FpsNum = first.FpsNum; plan.FpsDen = first.FpsDen; }
                    }
                }
                if (fade > 0)
                    for (int i = 0; i < plan.Clips.Count; i++)
                    {
                        double f = Math.Min(fade, plan.Clips[i].Length / 3);
                        if (i > 0) plan.Clips[i].FadeIn = Math.Max(plan.Clips[i].FadeIn, f);
                        if (i < plan.Clips.Count - 1) plan.Clips[i].FadeOut = Math.Max(plan.Clips[i].FadeOut, f);
                    }
                plan.Layout();
                if (plan.Total > 4 * 3600) throw new MediaException("the result would be longer than 4 hours");
                foreach (MediaPlan.Sound s in plan.Sounds)
                {
                    if (s.At >= plan.Total) throw new MediaException(Path.GetFileName(s.Path) + " is placed at " + MediaSheet.Stamp(s.At) + ", after the end (" + MediaSheet.Stamp(plan.Total) + ")");
                    s.Data = AudioSource.All(s.Path, s.From, s.Length, Math.Min(600, plan.Total - s.At));
                    if (s.Data.Length == 0) throw new MediaException("no sound could be read from " + Path.GetFileName(s.Path));
                }
                if (plan.Music != null)
                {
                    MediaInfo mi = MediaInfo.Probe(plan.Music.Path);
                    if (!mi.HasAudio) throw new MediaException(Path.GetFileName(plan.Music.Path) + " has no sound");
                }
                string note = MediaRender.Render(plan, stop, phase);
                Result res = new Result();
                MediaInfo outInfo = MediaInfo.Probe(plan.Output);
                res.Info = outInfo;
                StringBuilder sb = new StringBuilder();
                long bytes = new FileInfo(plan.Output).Length;
                sb.Append(MediaSheet.Stamp(outInfo.Seconds > 0 ? outInfo.Seconds : plan.Total));
                if (!plan.AudioOnly) sb.Append(", ").Append(plan.Width).Append('x').Append(plan.Height).Append(" at ").Append(Math.Round((double)plan.FpsNum / plan.FpsDen, 3).ToString(CultureInfo.InvariantCulture)).Append(" fps");
                sb.Append(", ").Append((bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture)).Append(" MB.\n");
                sb.Append("Timeline:\n");
                foreach (MediaPlan.Clip c in plan.Clips)
                {
                    sb.Append("- ").Append(MediaSheet.Stamp(c.Start)).Append(' ').Append(c.Label).Append(" (").Append(MediaSheet.Stamp(c.Length)).Append(')');
                    if (c.Kind == "video" && c.Info != null && c.Info.HasVideo && !plan.AudioOnly && Math.Abs(c.Info.ShownWidth / (double)c.Info.ShownHeight - plan.Width / (double)plan.Height) > 0.02) sb.Append(", ").Append(c.Fit == "contain" ? "with bars" : c.Fit == "cover" ? "cropped to fill" : "over a blurred copy");
                    if (c.Mute || (c.Info != null && !c.Info.HasAudio && c.Kind == "video")) sb.Append(", no sound");
                    sb.Append('\n');
                }
                foreach (MediaPlan.Sound s in plan.Sounds) sb.Append("- sound ").Append(Path.GetFileName(s.Path)).Append(" at ").Append(MediaSheet.Stamp(s.At)).Append(" (").Append(MediaSheet.Stamp(s.Data.Length / 2.0 / AudioSource.Rate)).Append(")\n");
                if (plan.Music != null) sb.Append("- music ").Append(Path.GetFileName(plan.Music.Path)).Append(" under everything at ").Append(Math.Round(plan.Music.Volume * 100)).Append("% volume\n");
                if (plan.Captions.Count > 0) sb.Append("- ").Append(plan.Captions.Count).Append(plan.Captions.Count == 1 ? " caption\n" : " captions\n");
                if (note.Length > 0) sb.Append(note).Append('\n');
                if (!plan.AudioOnly && vision)
                {
                    List<double> times = new List<double>();
                    foreach (MediaPlan.Clip c in plan.Clips) if (times.Count < 6) times.Add(c.Start + c.Length / 2);
                    foreach (MediaPlan.Caption c in plan.Captions)
                    {
                        if (times.Count >= 9) break;
                        double t = (c.From + Math.Min(c.To, plan.Total)) / 2;
                        bool near = false;
                        foreach (double x in times) if (Math.Abs(x - t) < 0.4) near = true;
                        if (!near && t < plan.Total) times.Add(t);
                    }
                    using (Bitmap sheet = MediaSheet.Frames(plan.Output, times, outInfo))
                        if (sheet != null)
                        {
                            res.Sheet = Temp("result");
                            sheet.Save(res.Sheet, System.Drawing.Imaging.ImageFormat.Png);
                            times.Sort();
                            sb.Append("The picture shows frames of the result at ").Append(Join(times)).Append('.');
                        }
                }
                res.Text = sb.ToString().TrimEnd();
                return res;
            }
            finally { plan.Dispose(); }
        }
    }
}
