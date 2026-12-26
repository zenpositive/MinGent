using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    partial class EditMediaTool : FileJobTool
    {
        static readonly string[] Outputs = { ".mp4", ".gif", ".jpg", ".jpeg", ".png", ".m4a", ".mp3", ".wav" };
        static readonly string[] PictureExts = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".heif" };

        public override string Name { get { return "edit_media"; } }
        public override string Description
        {
            get
            {
                return "Look into recordings, and cut, animate and mix them into a film (.mp4), a GIF, a still picture (.jpg, .png) or sound (.m4a, .mp3, .wav). For a film with a purpose look at the recordings first, then call design with kind video and a brief that says what is in them, and plan with its guide. A plain job (cut, join, turn, make smaller, convert, a GIF, the sound alone, subtitles on a recording) needs neither: send clips right away, and the rest of the recording stays as it is.\n" +
                    "path or paths, without clips: what is in recordings, photos or a whole folder of them. Frames, where the shots change, every sentence with its time, pauses, loudness, the beat of music.\n" +
                    "clips and output: the film. Times look like 1:23 or 83.5. Clips play one after the other, each one of:\n" +
                    "- a recording: {path, from, to}, or {path, said: \"first words ... last words\"} to cut by what is said. Also speed (0.5 slow, 2 fast), zoom (1.3, or [1, 1.2] for a slow move) with focus ([x, y] in percent; faces are found by themselves), turn (90, 180 or 270 clockwise), mirror, crop ([left, top, width, height] in percent, or bars for black bars), fit (cover fills the film's shape, blur shows all of the recording over a blurred copy of it, contain shows all of it on black), look (auto, or {light, contrast, colour, warmth} from -1 to 1), volume, mute, fade_in, fade_out, clean (takes noise out), lead and lag (seconds its sound starts before or lasts after its picture), text and line on it, name and line for who is speaking (a small name tag), page (your own see-through page on top of it), over: [{path or image, said or at, seconds}] (other pictures while it goes on speaking; sync: true for a second camera of the same moment, lined up by the sound).\n" +
                    "  It can also have hide (faces, or [{at: \"0:04\", box: [left, top, width, height]}] in percent for a number plate or a name: blurred and followed), retouch (what the image tool does to a photo, the same over the whole clip so that nothing flickers: [\"auto\", \"shadows 30\", \"denoise 45\", \"sharpen 40\", \"remove 72% 8% 12% 10%\"], or {at: \"0:04\", changes: [...]} with the moment the box was measured at. remove takes out what stands still in the scene, like a sign, a cable or a stain on the wall, also when the camera moves), steady (calms a shaky recording), follow (faces, or such a box: the picture stays with it, for an upright film), zooms ([{at, seconds, zoom, focus}]: closer to one place and back, for screen recordings; at 0 begins close, and one that lasts to the end stays close), backwards, hold (seconds its last picture stands still), key (green or blue: the screen behind the person goes; beside something in a corner the person is cut to size without crop) with behind (picture, recording or colour), sound (another recording of the same moment, like from a microphone; it is lined up by itself), bleep ([\"word\"], *** in the captions), disguise (a lower voice nobody recognises), beside ([{path, from, place}]: another recording at the same time. place left, right, above or below shares the picture, a corner like \"bottom right\" lays it small on top, with size and shape: circle. sync: true lines two cameras up by their sound).\n" +
                    "- your own scene: {page: \"scene.html\", seconds}, an HTML page you design and animate yourself, with recordings inside it if you like. Or {page: \"app.html\", script: \"tour.js\", seconds}: a page or web app that exists, used by your script.\n" +
                    "- a photograph: {photo: \"hands kneading bread dough\"} finds and chooses a free one, or {image: file}, also inside over. One picture of a recording can go through the image tool first (path recording.mp4@0:12.5): for a thumbnail, a freeze frame or a still between two clips.\n" +
                    "- a ready scene for ordinary things: {image or photo, text}, {text}, {number, text}, {items}, {values}, {image, spots}, {image, second}. {frames: folder, fps}: a folder of pictures as a timelapse.\n" +
                    "Every clip can have say (words a voice speaks; {say} alone with .mp3 or .m4a as output is a spoken text) and enter (cut, fade, dip, up, side).\n" +
                    "A film with scenes or words comes back as a storyboard first. After that send only output, draft: false and what is different; single clips as {clip: 3, ...what changes}, or {clip: 3, remove: true}.";
            }
        }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> clips = P("array", "What plays, in order"), sounds = P("array", "Recorded sounds at moments: {name or find or path, at, clip (then at counts from its start), volume}. name: " + FilmSounds.Names + ". find: plain English for any other sound, like \"espresso machine\" or \"cafe ambience\""), paths = P("array", "Without clips: several recordings or photos to look at together"), times = P("array", "Without clips: moments to see as pictures"), colours = P("array", "Two or three colours as hex for the ready scenes; otherwise they come from the pictures");
                clips["items"] = Json.O("type", "object");
                sounds["items"] = Json.O("type", "object");
                paths["items"] = Json.O("type", "string");
                times["items"] = Json.O("type", "string");
                colours["items"] = Json.O("type", "string");
                return Obj("clips", clips, false,
                           "output", P("string", "The file to make: .mp4, .gif, .jpg or .png (the picture at from), or .m4a, .mp3, .wav for sound only (default video.mp4)"), false,
                           "max_mb", P("number", "The file may have at most this many megabytes, for mail, Discord or WhatsApp. The picture gets only as small as it must"), false,
                           "music", P("object", "Music under the film: {find: \"calm piano\"} for free music, or {path}; also from, volume. Its level is set by itself, quiet under speech (volume 1 is right). Clips without a fixed length change on its beat"), false,
                           "sounds", sounds, false,
                           "captions", P("string", "auto: what is said appears as captions. file: as an .srt file beside the film. Or the path of an .srt file; for another language write one with the times of the sentences"), false,
                           "logo", P("object", "A logo in a corner through the whole film: {path, place (default top right), size in percent of the width}"), false,
                           "cut_pauses", P("boolean", "Cut long pauses out of the speech"), false,
                           "voice", P("string", "Who speaks say, in a few English words (an older woman; a young man). It is chosen within what the user picked under Settings > Voice. A clip with say can have its own"), false,
                           "tone", P("string", "How it is said, a director's word to the speaker: calm and close; quick and cheerful; dry, a little amused. A clip with say can have its own"), false,
                           "size", P("string", "1080p, 720p, 480p, 4k, vertical (1080x1920), square, 4:5 or WxH (default: like the first recording)"), false,
                           "fps", P("number", "Frames per second (default: like the first recording, otherwise 30)"), false,
                           "fonts", P("string", "Typefaces for the ready scenes and captions, like \"Archivo 800, Archivo 400 600\""), false,
                           "colours", colours, false,
                           "spelling", P("object", "For captions: words the speech recognition writes wrongly or the user spells differently, {\"center\": \"centre\", \"Garret\": \"Gareth\"}"), false,
                           "draft", P("boolean", "true: only the storyboard. false: film it"), false,
                           "path", P("string", "Without clips: a video or sound file to look into, a photo, or a folder of photos and videos"), false,
                           "paths", paths, false,
                           "times", times, false,
                           "from", P("string", "Without clips: look only from here"), false,
                           "to", P("string", "Without clips: look only up to here"), false);
            }
        }

        static bool Has(Dictionary<string, object> a, string k)
        {
            object v;
            return a != null && a.TryGetValue(k, out v) && v != null;
        }

        internal static bool OnlyFilmed(ToolContext ctx)
        {
            if (ctx.Changes == null || ctx.Session.Films.Count == 0) return false;
            bool any = false;
            foreach (string f in ctx.Changes.NetPaths())
            {
                string e = Path.GetExtension(f).ToLowerInvariant();
                if (Array.IndexOf(Outputs, e) >= 0) { any = true; continue; }
                if (!ctx.Session.FilmPages.Contains(f) && !ToolKit.IsImagePath(f) && e != ".css" && e != ".woff2" && e != ".svg" && e != ".srt" && !VideoFrames.IsVideoFile(f)) return false;
            }
            return any || ctx.Session.FilmPages.Count > 0;
        }

        static bool Making(Dictionary<string, object> a) { return Has(a, "clips") || Has(a, "output") && !Has(a, "path") && !Has(a, "paths"); }

        public override string Label(Dictionary<string, object> a)
        {
            if (Making(a)) return "Make " + ReadFileTool.Short(S(a, "output") ?? "video.mp4");
            List<string> l = Strings(a, "paths");
            return "Look at " + (l.Count > 1 ? l.Count + " recordings" : ReadFileTool.Short(l.Count == 1 ? l[0] : S(a, "path")));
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
            if (!VideoFrames.TryTime(Regex.Replace(s, @"(?<=\d)\s*s(ec(onds?)?)?$", "", RegexOptions.IgnoreCase), out t)) throw new MediaException("\"" + s + "\" is not a time; write 1:23 or 83.5");
            return t;
        }

        static double Num(Dictionary<string, object> e, string k, double def)
        {
            object v;
            if (e == null || !e.TryGetValue(k, out v) || v == null) return def;
            if (v is double) return (double)v;
            if (v is long) return (long)v;
            double d;
            string s = Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
            if (double.TryParse(s.TrimEnd('%', 'x', 'X'), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return s.EndsWith("%", StringComparison.Ordinal) ? d / 100 : d;
            throw new MediaException(k + " should be a number");
        }

        static string Str(Dictionary<string, object> e, params string[] keys)
        {
            foreach (string k in keys)
            {
                object v;
                if (e == null || !e.TryGetValue(k, out v) || v == null) continue;
                string s = Convert.ToString(v, CultureInfo.InvariantCulture);
                if (s.Trim().Length > 0) return s;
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
                l.Add(new Dictionary<string, object>(d));
            }
            return l;
        }

        internal static bool Sized(string s, out int w, out int h)
        {
            w = h = 0;
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "": return false;
                case "1080p": case "fullhd": case "full hd": case "hd": case "16:9": case "wide": case "landscape": w = 1920; h = 1080; return true;
                case "720p": w = 1280; h = 720; return true;
                case "480p": w = 854; h = 480; return true;
                case "360p": w = 640; h = 360; return true;
                case "4k": case "2160p": case "uhd": w = 3840; h = 2160; return true;
                case "1440p": w = 2560; h = 1440; return true;
                case "vertical": case "portrait": case "9:16": case "shorts": case "reels": case "tiktok": case "story": w = 1080; h = 1920; return true;
                case "square": case "1:1": w = 1080; h = 1080; return true;
                case "4:5": w = 1080; h = 1350; return true;
            }
            Match p = Regex.Match(s, @"^\s*(\d{3,4})p\s*$", RegexOptions.IgnoreCase);
            if (p.Success) { h = int.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture); w = (int)Math.Round(h * 16 / 18.0) * 2; return true; }
            Match m = Regex.Match(s, @"^\s*(\d{2,5})\s*[x\u00d7*]\s*(\d{2,5})\s*$");
            if (!m.Success) throw new MediaException("size should be 1080p, 720p, 480p, 4k, vertical, square, 4:5 or WxH");
            w = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); h = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            return true;
        }

        static Dictionary<string, object> Remembered(ToolContext ctx, Dictionary<string, object> a, string output)
        {
            string key = output.ToLowerInvariant();
            Dictionary<string, object> old, now = new Dictionary<string, object>();
            ctx.Session.FilmCalls.TryGetValue(key, out old);
            List<Dictionary<string, object>> said = Objects(a, "clips");
            bool parts = said.Count > 0 && said.TrueForAll(delegate(Dictionary<string, object> e) { object n; return e.TryGetValue("clip", out n) && (n is long || n is double || n is int || Regex.IsMatch(Convert.ToString(n, CultureInfo.InvariantCulture), @"^\s*\d+\s*$")); });
            if (old == null && (said.Count == 0 || parts) && ctx.Session.LastFilm != null) ctx.Session.FilmCalls.TryGetValue(ctx.Session.LastFilm, out old);
            if (old == null && (said.Count == 0 || parts)) throw new MediaException(said.Count == 0 ? "clips is empty" : "there is no earlier film with this output to change; send all clips");
            if (old != null) foreach (KeyValuePair<string, object> kv in old) now[kv.Key] = kv.Value;
            now.Remove("draft");
            foreach (KeyValuePair<string, object> kv in a) if (kv.Value != null && kv.Key != "clips") now[kv.Key] = kv.Value;
            if (parts)
            {
                List<Dictionary<string, object>> all = Objects(old, "clips");
                List<int> gone = new List<int>();
                foreach (Dictionary<string, object> e in said)
                {
                    int n = (int)Num(e, "clip", 0) - 1;
                    if (n < 0 || n >= all.Count) throw new MediaException("there is no clip " + (n + 1) + "; the film has " + all.Count);
                    if (OfficeArgs.Bool(e, "remove")) { gone.Add(n); continue; }
                    foreach (KeyValuePair<string, object> kv in e) if (kv.Key != "clip") { if (kv.Value == null) all[n].Remove(kv.Key); else all[n][kv.Key] = kv.Value; }
                    if (e.ContainsKey("said")) { all[n].Remove("from"); all[n].Remove("to"); }
                    else if (e.ContainsKey("from") || e.ContainsKey("to")) all[n].Remove("said");
                }
                gone.Sort();
                for (int i = gone.Count - 1; i >= 0; i--) all.RemoveAt(gone[i]);
                now["clips"] = all.ConvertAll(delegate(Dictionary<string, object> d) { return (object)d; });
            }
            else if (said.Count > 0) now["clips"] = said.ConvertAll(delegate(Dictionary<string, object> d) { return (object)d; });
            if (ctx.Session.FilmCalls.Count > 12) ctx.Session.FilmCalls.Clear();
            ctx.Session.FilmCalls[key] = now;
            ctx.Session.LastFilm = key;
            string written = Json.Write(now);
            lock (ctx.Session.FilmWritten)
            {
                if (ctx.Session.FilmWritten.Count > 12) ctx.Session.FilmWritten.Clear();
                if (written.Length < 60000) ctx.Session.FilmWritten[key] = written;
            }
            return now;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            try
            {
                if (!Making(a)) return Look(ctx, a);
                if (ctx.Cfg.WorkspaceIsDefault) { string we = ctx.EnsureWorkspace(); if (we != null) return ToolOutcome.Fail(we); }
                string err, output = AgentPaths.Resolve(S(a, "output") ?? "video.mp4", ctx.Workspace, out err);
                if (output == null) return ToolOutcome.Fail("invalid output path: " + err);
                if (Array.IndexOf(Outputs, Path.GetExtension(output).ToLowerInvariant()) < 0) return ToolOutcome.Fail("output must be .mp4 or .gif, .jpg or .png for one picture, or .m4a, .mp3 or .wav for sound only");
                a = Remembered(ctx, a, output);
                return Film(ctx, a, Objects(a, "clips"), output);
            }
            catch (MediaException e) { return ToolOutcome.Fail(e.Message); }
            catch (IOException e) { return ToolOutcome.Fail(Problem(e) + ". If the output is open in a player, close it and try again."); }
            finally { ctx.Ui.Phase(""); }
        }

        static string Temp(string kind)
        {
            string dir = Path.Combine(Path.GetTempPath(), "MinGent");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, kind + "-" + Guid.NewGuid().ToString("N").Substring(0, 10) + ".png");
        }
    }
}
