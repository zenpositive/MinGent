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
                return "Look into recordings, and cut, animate and mix them into a film (.mp4), a GIF, a still picture (.jpg, .png) or sound (.m4a, .mp3, .wav).\n" +
                    "path or paths, without clips: what is in recordings, photos or a whole folder of them, or in a video on the web (its address, or its web: number from web_search): frames, where the shots change, every sentence with its time, pauses, loudness, the beat of music.\n" +
                    "clips and output: the film. Clips play one after the other: {path, from, to} of a recording, a file or an address on the web (a video file or a page a video plays on; times like 1:23 or 83.5), {path, said: \"first words ... last words\"} to cut by what is said, {image: a file or an address}, {page: \"scene.html\", seconds} for a page you animate yourself. Each takes speed, turn, crop, zoom, volume, mute, fade_in, fade_out, look: \"auto\", text, say (words a voice speaks) and enter (cut, fade, dip, up, side).\n" +
                    "It can do far more: hide faces and number plates, steady, repair light and noise, take things out, follow somebody, go closer in screen recordings, lay other pictures over a voice, join two cameras, replace a green screen, bleep words, and more. guide: true says how all of that is written.\n" +
                    "A plain job (cut, join, turn, make smaller, convert, a GIF, the sound alone, subtitles) goes right away, and the rest of the recording stays as it is. For a film with a purpose look at the recordings first, then call design with kind video and a brief that says what is in them, and plan with its guide.\n" +
                    "A film with scenes or words comes back as a storyboard first. After that send only output, draft: false and what is different; single clips as {clip: 3, ...what changes}, or {clip: 3, remove: true}.";
            }
        }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> clips = P("array", "What plays, in order"), sounds = P("array", "Real recorded sounds: {name or find or path, at, clip, volume}, like {name: \"door\", at: 2} or {find: \"espresso machine\", clip: 3}"), paths = P("array", "Without clips: several recordings or photos to look at together"), times = P("array", "Without clips: moments to see as pictures"), colours = P("array", "Two or three colours as hex for the ready scenes; otherwise they come from the pictures");
                clips["items"] = Json.O("type", "object");
                sounds["items"] = Json.O("type", "object");
                paths["items"] = Json.O("type", "string");
                times["items"] = Json.O("type", "string");
                colours["items"] = Json.O("type", "string");
                return Obj("clips", clips, false,
                           "output", P("string", "The file to make (default video.mp4). .jpg or .png is the picture at from; .m4a, .mp3 or .wav the sound alone"), false,
                           "max_mb", P("number", "At most this many megabytes, for mail, Discord or WhatsApp"), false,
                           "music", P("object", "Without clips, {find: \"dark trailer drums\"}: several pieces from the web and from sound libraries, each with its beat and how it is built, to choose from. In a film {path}: one of them, a file or an address, the sound of any video too; also from, volume. Its level is set by itself, quiet under speech"), false,
                           "sounds", sounds, false,
                           "captions", P("string", "auto: what is said appears as captions. file: as an .srt file beside the film. Or the path of an .srt file"), false,
                           "logo", P("object", "In a corner through the whole film: {path, place, size in percent of the width}"), false,
                           "cut_pauses", P("boolean", "Cut long pauses out of the speech"), false,
                           "voice", P("string", "Who speaks say, in a few English words: an older woman; a young man"), false,
                           "tone", P("string", "How it is said: calm and close; quick and cheerful; dry, a little amused"), false,
                           "size", P("string", "1080p, 720p, 480p, 4k, vertical, square, 4:5 or WxH (default: like the first recording)"), false,
                           "fps", P("number", "Default: like the first recording, otherwise 30"), false,
                           "free", P("boolean", "When the user asks for material that is free to use: find and photo then bring only that"), false,
                           "fonts", P("string", "Typefaces for words on the picture and captions, like \"Archivo 800, Archivo 400 600\""), false,
                           "colours", colours, false,
                           "spelling", P("object", "For captions, words the speech recognition writes wrongly: {\"Garret\": \"Gareth\"}"), false,
                           "draft", P("boolean", "true: only the storyboard. false: film it"), false,
                           "path", P("string", "Without clips: a recording, a photo, or a folder of them, to look into"), false,
                           "paths", paths, false,
                           "times", times, false,
                           "from", P("string", "Without clips: look only from here"), false,
                           "to", P("string", "Without clips: and up to here"), false,
                           "guide", P("boolean", "Everything a clip can have, and how it is written"), false);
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
            if (B(a, "guide", false)) return "Read how films are cut";
            List<string> l = Strings(a, "paths");
            if (l.Count == 0 && !Has(a, "path") && Has(a, "music")) return "Look for music";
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
                Material.Spelled(a);
                if (!Making(a) && B(a, "guide", false) && !Has(a, "path") && !Has(a, "paths")) return ToolOutcome.Ok(FilmGuide.Ways(ctx), "");
                object tune;
                a.TryGetValue("music", out tune);
                string style = tune as string ?? (tune is Dictionary<string, object> ? Str((Dictionary<string, object>)tune, "find", "search", "style", "mood") : null);
                if (!Making(a) && !Has(a, "path") && !Has(a, "paths") && !string.IsNullOrEmpty(style) && !Material.Is(style)) return Tunes(ctx, style);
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
