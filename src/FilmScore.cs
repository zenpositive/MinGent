using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace MinGent
{
    partial class EditMediaTool
    {
        void FindSounds(ToolContext ctx, FilmJob job)
        {
            double about = 0;
            foreach (Scene s in job.Scenes) about += s.Clip != null && s.Clip.Length > 0 ? s.Clip.Length : s.Voice != null ? s.Voice.Seconds + 0.7 : s.Length > 0 ? s.Length : 4;
            if (job.Music != null && job.Music.Path == null)
            {
                string none;
                job.Phase("Looking for music");
                KeptSound k = SoundSearch.Get(job.Music.Find, true, about, PageComposer.Seed(job.Name + Path.GetFileName(job.Plan.Output)), ctx.Session.FreeOnly, ctx.Ct, delegate { return May(ctx, job.Music.Find, true); }, out none);
                if (k == null) job.Trouble.Add("music: " + none);
                else { job.Music.Path = k.Path; job.Music.Credit = k.Told(ctx.Session.FreeOnly); if (k.Owed && ctx.Session.FreeOnly) job.Credits.Add(k.Credit); }
            }
            foreach (FilmSound s in job.Effects) Fetch(ctx, job, s, about);
        }

        static string May(ToolContext ctx, string what, bool music)
        {
            string it = music ? "music" : "recorded sounds";
            return WebAccess.Allow(ctx, "Look for " + it + ": " + what) ?? WebAccess.ExfilText(ctx, what, "Look for " + it + " with a very long query", "Sent to Openverse and Wikimedia Commons");
        }

        static void Fetch(ToolContext ctx, FilmJob job, FilmSound s, double about)
        {
            if (s.Path != null || s.Name != null && FilmSounds.Has(s.Name)) return;
            if (s.Name == null && FilmSounds.Has(s.Find)) { s.Name = s.Find; return; }
            string what = s.Find ?? s.Name, none;
            int turn;
            job.Used.TryGetValue(what, out turn);
            job.Used[what] = turn + 1;
            job.Phase("Looking for the sound of " + what);
            KeptSound k = SoundSearch.Get(what, false, s.Length > 0 ? s.Length : about, turn, ctx.Session.FreeOnly, ctx.Ct, delegate { return May(ctx, what, false); }, out none);
            if (k == null) { job.Trouble.Add("sound: " + none); return; }
            s.Path = k.Path;
            job.Notes.Add("Sound of \"" + what + "\": " + k.Told(ctx.Session.FreeOnly) + ".");
            if (k.Owed && ctx.Session.FreeOnly && !job.Credits.Contains(k.Credit)) job.Credits.Add(k.Credit);
        }

        static List<double[]> Speech(FilmJob job, string path, double from, double stop, double at, double speed)
        {
            List<double[]> l = new List<double[]>();
            foreach (double[] t in Heard.Of(path, job.Stop, job.Phase).Talk) if (t[1] > from && t[0] < stop) l.Add(new[] { at + (Math.Max(from, t[0]) - from) / speed, at + (Math.Min(stop, t[1]) - from) / speed });
            return l;
        }

        static void Lay(FilmJob job, string path, MediaInfo info, double at, double from, double length, double speed, double volume, bool clean, double fadeIn, double fadeOut, bool under, MediaPlan.Clip of = null)
        {
            MediaPlan plan = job.Plan;
            List<double[]> beeps = null;
            if (of != null && of.Bleeps != null)
                foreach (double[] b in of.Bleeps)
                {
                    double a = Math.Max(at, at + (b[0] - from) / speed), z = Math.Min(at + length, at + (b[1] - from) / speed);
                    if (z > a + 0.02) (beeps = beeps ?? new List<double[]>()).Add(new[] { a, z });
                }
            if (of != null && of.Mic != null)
            {
                double most = Math.Abs(of.MicStep.Rate) < 1e-7 ? length : 0.02 / Math.Abs(of.MicStep.Rate) / speed;
                if (length > most * 1.5)
                {
                    int n = (int)Math.Ceiling(length / most);
                    for (int i = 0; i < n; i++) Lay(job, path, info, at + length * i / n, from + length * i / n * speed, length / n, speed, volume, clean, i == 0 ? fadeIn : 0.01, i == n - 1 ? fadeOut : 0.01, under, of);
                    return;
                }
                from -= of.MicStep.At(from); path = of.Mic; info = of.MicInfo;
                if (from < 0) { at -= from / speed; length += from / speed; from = 0; }
            }
            if (info == null || !info.HasAudio || volume <= 0 || length <= 0.02) return;
            if (info.Seconds > 0) length = Math.Min(length, (info.Seconds - from) / speed);
            if (speed > 2.05 || speed < 0.45) return;
            bool other = of != null && of.Disguise;
            if (other && length >= 900) { job.Trouble.Add("a voice can be changed in clips of up to 15 minutes; cut this one into several"); return; }
            if (plan.Raw && Math.Abs(speed - 1) < 0.01 && !other)
            {
                plan.Tracks.Add(new MediaPlan.Track { Path = path, At = at, From = from, Length = length, Volume = volume, In = fadeIn, Out = fadeOut, Quiet = beeps });
                if (beeps != null) Beeped(plan, beeps, Heard.Of(path, job.Stop, job.Phase).Loud(from, from + length, true));
                return;
            }
            Heard h = Heard.Of(path, job.Stop, job.Phase);
            double stop = from + length * speed;
            bool speaks = h.Speaks(from, stop);
            double had = h.Loud(from, stop, speaks), noise = speaks ? h.Noise(from, stop) : -100, gain = speaks ? SoundShape.Factor(had, -16, 24) : SoundShape.Factor(had, under ? -31 : -19, under ? 4 : 12);
            if (speaks) plan.Talk.AddRange(Speech(job, path, from, stop, at, speed));
            bool wash = clean || !plan.Raw && speaks && had - noise < 26 && noise > -90;
            if (plan.Raw) gain = 1;
            if ((Math.Abs(speed - 1) > 0.01 || wash || other) && length < 900)
            {
                float[] data = AudioSource.All(path, from, length * speed + 0.05, 1900);
                if (wash)
                {
                    List<double[]> quiet = new List<double[]>();
                    double last = 0;
                    foreach (double[] t in h.Talk) if (t[1] > from && t[0] < stop) { quiet.Add(new[] { last, t[0] - from - 0.12 }); last = t[1] - from + 0.22; }
                    quiet.Add(new[] { last, stop - from });
                    data = VoiceClean.Run(data, quiet, job.Stop);
                    if (!job.Notes.Contains(Washed)) job.Notes.Add(Washed);
                }
                if (Math.Abs(speed - 1) > 0.01) data = SoundShape.Stretch(data, speed);
                if (other)
                {
                    data = SoundShape.Deeper(data, 0.79);
                    if (!job.Notes.Contains(Lower)) job.Notes.Add(Lower);
                }
                if (beeps != null) { Hushed(data, at, beeps); Beeped(plan, beeps, -16); }
                plan.Sounds.Add(new MediaPlan.Sound { Data = data, At = at, Volume = gain * volume, FadeIn = fadeIn, FadeOut = fadeOut, Own = true });
                return;
            }
            if (beeps != null) Beeped(plan, beeps, -16);
            plan.Tracks.Add(new MediaPlan.Track { Path = path, At = at, From = from, Length = length, Volume = gain * volume, In = fadeIn, Out = fadeOut, Quiet = beeps });
        }

        const string Lower = "The voice is lower now, so that listeners don't recognise it. Somebody with the right program could undo that.";

        static void Hushed(float[] data, double at, List<double[]> spans)
        {
            const int Soft = AudioSource.Rate / 200;
            foreach (double[] s in spans)
            {
                int a = (int)((s[0] - at) * AudioSource.Rate), b = (int)((s[1] - at) * AudioSource.Rate);
                for (int i = Math.Max(0, a); i < b && i * 2 + 1 < data.Length; i++)
                {
                    float g = i < a + Soft ? 1 - (i - a) / (float)Soft : i > b - Soft ? 1 - (b - i) / (float)Soft : 0;
                    data[i * 2] *= g; data[i * 2 + 1] *= g;
                }
            }
        }

        static void Beeped(MediaPlan plan, List<double[]> spans, double loud)
        {
            double level = Math.Max(0.015, Math.Min(0.25, Math.Pow(10, (Math.Max(-45, Math.Min(-10, loud)) - 4 + 0.691) / 20)));
            foreach (double[] s in spans)
            {
                int n = (int)((s[1] - s[0]) * AudioSource.Rate);
                float[] d = new float[n * 2];
                for (int i = 0; i < n; i++) d[i * 2] = d[i * 2 + 1] = (float)(level * Math.Sin(2 * Math.PI * 1000 * i / AudioSource.Rate));
                plan.Sounds.Add(new MediaPlan.Sound { Data = d, At = s[0], FadeIn = 0.006, FadeOut = 0.006 });
            }
        }

        static void Joined(FilmJob job, MediaPlan.Clip c, double at, bool under)
        {
            if (c.Others == null) return;
            foreach (MediaPlan.Beside b in c.Others)
            {
                MediaPlan.Clip o = b.Clip;
                if (o.Kind == "video" && !o.Mute && o.Speed > 0.001) Lay(job, o.Path, o.Info, at, o.From, c.Length, o.Speed, o.Volume, o.Clean, 0.02, 0.03, under);
            }
        }

        const string Washed = "Took the background noise out of the speech.";

        static void Score(ToolContext ctx, FilmJob job, List<object> asked)
        {
            MediaPlan plan = job.Plan;
            job.Phase("Mixing the sound");
            plan.Tracks.Clear(); plan.Sounds.Clear(); plan.Talk.Clear(); plan.Told.Clear();
            bool music = job.Music != null, told = false;
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i], next = i + 1 < job.Scenes.Count ? job.Scenes[i + 1] : null;
                if (s.Voice != null)
                {
                    told = true;
                    double at = s.At + s.Lead;
                    plan.Sounds.Add(new MediaPlan.Sound { Data = s.Voice.Data, At = at, Voice = true });
                    plan.Talk.Add(new[] { at, at + s.Voice.Seconds });
                    plan.Told.Add(new[] { at, at + s.Voice.Seconds });
                }
                if (s.Under != null)
                {
                    bool more = music || s.Voice != null;
                    for (int k = 0; k < s.Under.Count; k++)
                    {
                        MediaPlan.Clip u = s.Under[k];
                        Joined(job, u, s.At + u.Start, more);
                        if (u.Mute || u.Back) continue;
                        double early = Math.Min(u.Lead, u.From / u.Speed);
                        Lay(job, u.Path, u.Info, s.At + u.Start - early, u.From - early * u.Speed, u.Length + early + u.Lag, u.Speed, u.Volume, u.Clean, Math.Max(u.FadeIn, k == 0 ? early > 0 ? Math.Min(0.35, early) : 0.02 : 0.012), Math.Max(u.FadeOut, k == s.Under.Count - 1 ? u.Lag > 0 ? Math.Min(0.6, u.Lag) : 0.03 : 0.012), more, u);
                    }
                }
                MediaPlan.Clip c = s.Clip;
                if (c != null && c.Kind == "video" && !s.Quiet) Joined(job, c, s.At, music || s.Voice != null);
                if (c == null || c.Kind != "video" || c.Mute || c.Back || s.Quiet) continue;
                double lead = Math.Min(Math.Max(0, c.Lead), c.From / c.Speed), lag = Math.Max(0, c.Lag), fade = s.Cut == "fade" ? 0.5 : 0;
                if (fade > 0 && lead == 0) lead = Math.Min(fade, c.From / c.Speed);
                double after = next != null && next.Cut == "fade" ? 0.45 : 0;
                Lay(job, c.Path, c.Info, s.At - lead, c.From - lead * c.Speed, c.Length + lead + lag, c.Speed, c.Volume, c.Clean, Math.Max(c.FadeIn, Math.Max(fade, lead > 0 ? Math.Min(0.35, lead) : 0.02)), Math.Max(c.FadeOut, lag > 0 ? Math.Min(0.6, lag) : after > 0 ? after : 0.03), music || s.Voice != null || s.Joined, c);
            }
            foreach (Inset n in plan.Insets) if (!n.Mute) Lay(job, n.Path, n.Info, n.At, n.From, n.Length, n.Speed, n.Volume, false, 0.03, 0.06, music || n.Scene >= job.Scenes.Count || job.Scenes[n.Scene].Voice != null);
            List<FilmSound> all = new List<FilmSound>(job.Effects);
            foreach (object o in asked)
            {
                double at = Json.Num(o, "at");
                if (at < 0 || at >= plan.Total) continue;
                double v = Json.Num(o, "volume");
                FilmSound s = new FilmSound { Name = Json.Str(o, "name"), Find = Json.Str(o, "find"), Path = Json.Str(o, "path"), At = at, Volume = double.IsNaN(v) || v <= 0 ? 1 : Math.Min(3, v) };
                if (s.Path != null)
                {
                    Uri u;
                    int k = Json.Int(o, "scene");
                    string dir = Path.GetDirectoryName(k < job.Scenes.Count ? job.Scenes[k].Page : job.Layers[k - job.Scenes.Count].Page);
                    s.Path = Uri.TryCreate(s.Path, UriKind.Absolute, out u) && u.IsFile ? u.LocalPath : Path.Combine(dir, s.Path);
                    if (!File.Exists(s.Path)) { job.Trouble.Add("the sound " + Path.GetFileName(s.Path) + " is not on this PC"); continue; }
                }
                else if (s.Name == null && s.Find == null) continue;
                else Fetch(ctx, job, s, plan.Total);
                all.Add(s);
            }
            if (job.Trouble.Count > 0) return;
            Dictionary<string, int> turns = new Dictionary<string, int>();
            foreach (FilmSound s in all)
            {
                Scene of = s.Scene < 0 ? null : job.Scenes.Find(delegate(Scene x) { return x.No == s.Scene + 1; });
                double at = s.At + (of == null ? 0 : of.At);
                float[] data;
                double level = -22;
                if (s.Speaks)
                {
                    Heard h = Heard.Of(s.Path, job.Stop, job.Phase);
                    double whole = Math.Max(0.1, s.Length > 0 ? Math.Min(s.Length, h.Seconds - s.From) : h.Seconds - s.From), fits = Math.Min(whole, plan.Total - at), said = h.Talk.Count == 0 ? whole : Math.Min(whole, h.Talk[h.Talk.Count - 1][1] - s.From);
                    if (fits > 0.2) Lay(job, s.Path, MediaInfo.Probe(s.Path), at, s.From, fits, 1, s.Volume, false, Math.Max(0.01, s.FadeIn), Math.Max(0.05, s.FadeOut), false);
                    if (said > fits + 0.2) job.Faults.Add("the speech in " + Path.GetFileName(s.Path) + " goes on until " + Clock(at + said) + ", and the film ends at " + Clock(plan.Total) + ", so its end is missing. Make the film longer, or the speech shorter");
                    continue;
                }
                if (s.Path == null)
                {
                    int turn;
                    turns.TryGetValue(s.Name, out turn);
                    data = FilmSounds.Take(s.Name, turn, out level);
                    turns[s.Name] = turn + 1;
                }
                else data = AudioSource.All(s.Path, s.From, s.Length, Math.Min(600, plan.Total - at + 2));
                if (data == null || data.Length < 100) { job.Trouble.Add("no sound could be read from " + (s.Path == null ? s.Name : Path.GetFileName(s.Path))); continue; }
                bool longer = data.Length > AudioSource.Rate * 2 * 7;
                double hit = longer ? 0 : SoundShape.Hit(data), g = SoundShape.Factor(longer ? LoudMeter.Of(data).Lufs : LoudMeter.Of(data).Top, longer ? -32 : level, 26), room = plan.Total - at + hit;
                if (at - hit < 0) { int skip = (int)((hit - at) * AudioSource.Rate) * 2; if (skip > 0 && skip < data.Length) { float[] less = new float[data.Length - skip]; Array.Copy(data, skip, less, 0, less.Length); data = less; hit = at; } }
                if (longer && of != null && s.Length <= 0)
                {
                    int k = job.Scenes.IndexOf(of);
                    while (k + 1 < job.Scenes.Count && job.Scenes[k + 1].Joined) k++;
                    room = Math.Min(room, job.Scenes[k].At + job.Scenes[k].Length + 0.4 - at + hit);
                }
                double secs = data.Length / 2.0 / AudioSource.Rate, out2 = s.FadeOut > 0 ? s.FadeOut : secs > room ? Math.Min(0.8, room / 3) : longer ? 1 : 0;
                if (secs > room && room > 0.05) Array.Resize(ref data, (int)(room * AudioSource.Rate) * 2);
                plan.Sounds.Add(new MediaPlan.Sound { Data = data, At = Math.Max(0, at - hit), Volume = g * s.Volume, FadeIn = s.FadeIn > 0 ? s.FadeIn : longer ? 0.6 : 0, FadeOut = out2 });
            }
            if (music)
            {
                MusicTrack t = job.Music.Track;
                List<double> cuts = new List<double>();
                foreach (Scene s in job.Scenes) if (s.At > 0) cuts.Add(s.At);
                plan.MusicParts = t.Fit(plan.Total, cuts);
                bool speech = plan.Talk.Count > 0;
                plan.Music = new MediaPlan.Sound { Path = job.Music.Path, Volume = SoundShape.Factor(t.Lufs, speech ? -19 : -14, 20) * Level(job.Music.Volume) };
                job.Notes.Add("Music: " + (job.Music.Credit ?? Path.GetFileName(job.Music.Path)) + (t.Bpm > 0 ? ", " + Math.Round(t.Bpm) + " beats a minute, clips without a fixed length change on the beat" : "") + (plan.MusicParts.Count > 1 ? ", shortened on the beat so that it ends with the film" : "") + (speech ? ", quieter while somebody speaks" : "") + ".");
            }
            if (told && !music && plan.Sounds.Count < 3 && plan.Total > 15) job.Notes.Add("There is only the voice so far, no music and no recorded sounds.");
        }

        static void Hollow(FilmJob job)
        {
            if (job.Music != null || job.Plan.AudioOnly || job.Plan.Raw) return;
            double total = job.Plan.Total;
            List<double[]> heard = new List<double[]>();
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i];
                if (s.Voice != null) heard.Add(new[] { s.At + s.Lead, s.At + s.Lead + s.Voice.Seconds });
                MediaPlan.Clip c = s.Clip;
                double stop = s.At + s.Length;
                if (s.Under != null)
                {
                    if (!s.Under[0].Mute && s.Under[0].Info.HasAudio) { MediaPlan.Clip last = s.Under[s.Under.Count - 1]; heard.Add(new[] { s.At, s.At + last.Start + last.Length + last.Lag }); }
                    continue;
                }
                if (s.Quiet || c == null || c.Kind != "video" || c.Mute || c.Volume <= 0.02 || c.Info == null || !c.Info.HasAudio || c.Speed > 2.05 || c.Speed < 0.45) continue;
                if (Heard.Of(c.Path, job.Stop, job.Phase).Loud(c.From, c.From + c.Length * c.Speed, false) > -58) heard.Add(new[] { s.At - c.Lead, stop + c.Lag });
            }
            foreach (Inset n in job.Plan.Insets) if (!n.Mute && n.Info != null && n.Info.HasAudio) heard.Add(new[] { n.At, n.At + n.Length });
            foreach (FilmSound s in job.Effects)
            {
                Scene of = s.Scene < 0 ? null : job.Scenes.Find(delegate(Scene x) { return x.No == s.Scene + 1; });
                double at = s.At + (of == null ? 0 : of.At);
                Heard voice = s.Speaks ? Heard.Known(s.Path) : null;
                heard.Add(new[] { at - 0.3, voice != null ? at + (s.Length > 0 ? s.Length : voice.Seconds - s.From) : s.Path == null ? at + 1 : of != null ? of.At + of.Length : at + Math.Max(1.5, s.Length) });
            }
            if (heard.Count == 0)
            {
                if (total > 5) job.Faults.Add("the film has no sound at all: give it music, recorded sounds or a voice, unless the user wants it silent");
                return;
            }
            heard.Sort(delegate(double[] a, double[] b) { return a[0].CompareTo(b[0]); });
            List<string> holes = new List<string>();
            double pos = 0;
            foreach (double[] h in heard) { if (h[0] - pos > 2.2) holes.Add(Clock(pos) + " to " + Clock(h[0])); pos = Math.Max(pos, h[1]); }
            if (total - pos > 2.2) holes.Add(Clock(pos) + " to " + Clock(total));
            if (holes.Count > 0) job.Faults.Add("nothing is heard from " + string.Join(" and from ", holes.ToArray()) + ": let the sound of the clip before go on (lag), or lay a recorded sound (sounds) or music under it");
        }

        static double Level(double v) { return v >= 1 ? v : v < 0.04 ? v : Math.Max(0.5, Math.Sqrt(v)); }

        static void Measure(FilmJob job, List<object> all, string how)
        {
            job.Faults.Clear();
            MediaPlan plan = job.Plan;
            Dictionary<string, Line> seen = new Dictionary<string, Line>();
            double shortSide = Math.Min(plan.Width, plan.Height), W = plan.Width, H = plan.Height, fps = plan.FpsNum / (double)plan.FpsDen;
            all = all ?? new List<object>();
            Dictionary<string, double> over = new Dictionary<string, double>(), twin = new Dictionary<string, double>(), near = new Dictionary<string, double>(), ragged = new Dictionary<string, double>();
            double crowd = 0, crowded = 0;
            int most = 0;
            for (int k = 0; k < all.Count; k++)
            {
                List<object> m = all[k] as List<object>, next = k + 1 < all.Count ? all[k + 1] as List<object> : null;
                if (m == null || m.Count < 2) continue;
                double t = Convert.ToDouble(m[0], CultureInfo.InvariantCulture), stop = next == null ? plan.Total : Convert.ToDouble(next[0], CultureInfo.InvariantCulture);
                if (how != null) for (int f = (int)Math.Round(t * fps); f < how.Length && f < stop * fps; f++) if (how[f] == '4') { stop = f / fps; break; }
                double dt = Math.Max(0, stop - t);
                Clash(job, m[1] as List<object>, dt, over);
                int said = Crowd(job, m[1] as List<object>, dt, twin, near);
                if (said > 16) { crowd += dt; if (said > most) { most = said; crowded = t; } }
                Ragged(job, m[1] as List<object>, dt, ragged);
                foreach (object o in m[1] as List<object> ?? new List<object>())
                {
                    List<object> x = o as List<object>;
                    if (x == null || x.Count < 8) continue;
                    string id = Convert.ToString(x[0], CultureInfo.InvariantCulture) + ":" + Convert.ToString(x[1], CultureInfo.InvariantCulture);
                    if (Convert.ToInt32(x[0], CultureInfo.InvariantCulture) < 0) continue;
                    double[] b = new double[5];
                    for (int i = 0; i < 5; i++) b[i] = Convert.ToDouble(x[3 + i], CultureInfo.InvariantCulture);
                    Line l;
                    if (!seen.TryGetValue(id, out l)) seen[id] = l = new Line { Text = x[2] as string ?? "", Scene = Convert.ToInt32(x[0], CultureInfo.InvariantCulture), Small = b[4] };
                    l.Had += dt;
                    l.Small = Math.Max(l.Small, b[4]);
                    if ((x[2] as string ?? "").Length > l.Text.Length) l.Text = x[2] as string;
                    if (dt > 0.3 || l.Box != null && Math.Abs(l.Box[0] - b[0]) + Math.Abs(l.Box[1] - b[1]) < 3) { l.Still += dt; if (Out(b, W, H, job.Upright)) l.Off += dt; if (b[0] < -2 || b[1] < -2 || b[2] > W + 2 || b[3] > H + 2) l.Cut += dt; }
                    l.Box = b;
                }
            }
            job.Read.Clear();
            job.Read.AddRange(seen.Values);
            List<string> brief = new List<string>(), small = new List<string>(), off = new List<string>(), cut = new List<string>();
            foreach (Line l in seen.Values)
            {
                int words = Regex.Matches(l.Text, @"[\p{L}\p{Nd}][\p{L}\p{Nd}'\u2019.,-]*").Count;
                if (words == 0) continue;
                Scene s = l.Scene < job.Scenes.Count ? job.Scenes[l.Scene] : null;
                if (s != null && s.Script != null) continue;
                string who = job.No(l.Scene) + " \"" + OfficeXml.Short(l.Text, 44) + "\"";
                double need = Math.Min(12, 0.5 + 0.3 * words), had = l.Had;
                if (l.Small >= shortSide * 0.019 && words > 1 && had < need * 0.8 && (s == null || s.Voice == null)) brief.Add(who + " " + had.ToString("0.0", CultureInfo.InvariantCulture) + " s of " + need.ToString("0.0", CultureInfo.InvariantCulture));
                if (words > 1 && l.Small < shortSide * 0.029 && l.Still > 0.4) small.Add(who + " " + Math.Round(l.Small) + " px");
                if (l.Off > 0.4) off.Add(who);
                if (l.Cut > 0.4) cut.Add(who);
            }
            List<string> clash = new List<string>();
            foreach (KeyValuePair<string, double> kv in over) if (kv.Value > 0.45) clash.Add(kv.Key);
            if (clash.Count > 0) job.Faults.Add("words lie on top of each other: clip " + Some(clash) + (job.Under < 1e8 ? ". The captions reach up to y = " + Math.Round(job.Under) + " of " + job.Plan.Height + " px, so everything that is to be read ends above y = " + Math.Round(job.Under - 0.025 * job.Plan.Height) + " while they stand there" : ""));
            List<string> twins = new List<string>(), off2 = new List<string>();
            foreach (KeyValuePair<string, double> kv in twin) if (kv.Value > 1.2) twins.Add(kv.Key);
            foreach (KeyValuePair<string, double> kv in near) if (kv.Value > 1) off2.Add(kv.Key);
            if (twins.Count > 0) job.Faults.Add("the same thing stands in the picture twice at once: clip " + Some(twins) + ". One of the two goes; what stays gets the room and is bigger");
            if (off2.Count > 0) job.Faults.Add("left edges that are nearly on one line, but not quite (measured at the letters): clip " + Some(off2) + ". Put them on the same line");
            List<string> uneven = new List<string>();
            foreach (KeyValuePair<string, double> kv in ragged) if (kv.Value > 2.5) uneven.Add(kv.Key);
            if (uneven.Count > 0) job.Faults.Add("the words at the left start on different lines: clip " + Some(uneven) + ". One line for all of them");
            if (crowd > 1.5) job.Faults.Add(most + " words stand in the picture at once at " + Clock(crowded) + ". People read about six while something moves: keep what the picture doesn't say, and let the rest go or come later");
            if (cut.Count > 0) job.Faults.Add("words are cut off by the edge: clip " + Some(cut));
            if (brief.Count > 0) job.Faults.Add("on screen too briefly to read (0.5 s and 0.3 s a word): clip " + Some(brief) + ". Give the clip more time, bring the words in earlier, or use fewer");
            if (small.Count > 0) job.Faults.Add("too small for a phone, make it at least " + Math.Ceiling(shortSide * 0.037) + " px: clip " + Some(small));
            if (off.Count > 0) job.Faults.Add("the buttons and texts of TikTok, Reels and Shorts lie over these words, keep the top 11 %, the bottom 20 % and the right 11 % free: clip " + Some(off));
        }

        static readonly Regex Figure = new Regex(@"\d(?:[\d.,\u00a0\u202f']*\d| (?=\d{3}(?!\d)))*", RegexOptions.CultureInvariant);

        static string Again(string a, string b)
        {
            List<string> had = new List<string>();
            foreach (Match m in Figure.Matches(a)) { string n = Regex.Replace(m.Value, @"\D", ""); if (n.Length > 1) had.Add(n); }
            foreach (Match m in Figure.Matches(b)) if (had.Contains(Regex.Replace(m.Value, @"\D", ""))) return m.Value;
            string x = Regex.Replace(a.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", " ").Trim(), y = Regex.Replace(b.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", " ").Trim();
            string less = x.Length < y.Length ? x : y, more = x.Length < y.Length ? y : x;
            return less.Length >= 5 && Regex.IsMatch(less, @"\p{L}{3}") && (" " + more + " ").Contains(" " + less + " ") ? less : null;
        }

        static void Ragged(FilmJob job, List<object> texts, double dt, Dictionary<string, double> ragged)
        {
            if (texts == null) return;
            double W = job.Plan.Width, H = job.Plan.Height, side = Math.Min(W, H), had;
            List<List<object>> l = new List<List<object>>();
            foreach (object o in texts)
            {
                List<object> a = o as List<object>;
                if (a == null || a.Count < 11 || Px(a[0]) < 0 || Px(a[0]) >= job.Scenes.Count || !Own(job, Px(a[0])) || Convert.ToDouble(a[7], CultureInfo.InvariantCulture) < side * 0.034) continue;
                l.Add(a);
            }
            if (l.Count < 2 || l.Count > 6 || !l.Exists(delegate(List<object> a) { return Convert.ToDouble(a[7], CultureInfo.InvariantCulture) > side * 0.09; })) return;
            l.RemoveAll(delegate(List<object> a) { return l.Exists(delegate(List<object> b) { return b != a && Px(b[5]) <= Px(a[3]) + 4 && Math.Min(Px(a[6]), Px(b[6])) - Math.Max(Px(a[4]), Px(b[4])) > 0.4 * Math.Min(Px(a[6]) - Px(a[4]), Px(b[6]) - Px(b[4])); }); });
            l.RemoveAll(delegate(List<object> a) { return Px(a[3]) > W * 0.3; });
            for (int i = 0; i < l.Count; i++)
                for (int j = i + 1; j < l.Count; j++)
                {
                    double a = Convert.ToDouble(l[i][10], CultureInfo.InvariantCulture), b = Convert.ToDouble(l[j][10], CultureInfo.InvariantCulture), gap = Math.Abs(a - b);
                    if (gap < 0.013 * W || Math.Abs(Px(l[i][3]) + Px(l[i][5]) - Px(l[j][3]) - Px(l[j][5])) < 0.012 * W) continue;
                    string who = job.No(Px(l[i][0])) + " \"" + OfficeXml.Short(l[i][2] as string ?? "", 30) + "\" at " + Math.Round(a) + " px and \"" + OfficeXml.Short(l[j][2] as string ?? "", 30) + "\" at " + Math.Round(b) + " px";
                    ragged.TryGetValue(who, out had);
                    ragged[who] = had + dt;
                }
        }

        static int Crowd(FilmJob job, List<object> texts, double dt, Dictionary<string, double> twin, Dictionary<string, double> near)
        {
            int words = 0;
            if (texts == null) return 0;
            double W = job.Plan.Width, had;
            for (int i = 0; i < texts.Count; i++)
            {
                List<object> a = texts[i] as List<object>;
                if (a == null || a.Count < 11 || Px(a[0]) < 0 || Px(a[0]) < job.Scenes.Count && job.Scenes[Px(a[0])].Script != null) continue;
                string at = a[2] as string ?? "";
                words += Regex.Matches(at, @"[\p{L}\p{Nd}][\p{L}\p{Nd}'\u2019.,-]*").Count;
                for (int j = i + 1; j < texts.Count; j++)
                {
                    List<object> b = texts[j] as List<object>;
                    if (b == null || b.Count < 11 || Px(b[0]) < 0) continue;
                    string bt = b[2] as string ?? "", who = job.No(Math.Max(Px(a[0]), Px(b[0]))) + " \"" + OfficeXml.Short(at, 36) + "\" and \"" + OfficeXml.Short(bt, 36) + "\"";
                    if (Again(at, bt) != null) { twin.TryGetValue(who, out had); twin[who] = had + dt; }
                    if (Px(a[0]) != Px(b[0])) continue;
                    double ia = Convert.ToDouble(a[10], CultureInfo.InvariantCulture), ib = Convert.ToDouble(b[10], CultureInfo.InvariantCulture), gap = Math.Abs(ia - ib), room = Math.Max(Px(a[4]) - Px(b[6]), Px(b[4]) - Px(a[6]));
                    if (gap < Math.Max(3, 0.0018 * W) || gap > 0.013 * W || room > 1.1 * Math.Max(Px(a[7]), Px(b[7])) || room < -0.4 * Math.Min(Px(a[7]), Px(b[7]))) continue;
                    if (Math.Abs(Px(a[3]) + Px(a[5]) - Px(b[3]) - Px(b[5])) < 0.012 * W || Math.Abs(Px(a[5]) - Px(b[5])) < 4) continue;
                    who += " (" + Math.Round(gap) + " px)";
                    near.TryGetValue(who, out had);
                    near[who] = had + dt;
                }
            }
            return words;
        }

        static void Clash(FilmJob job, List<object> texts, double dt, Dictionary<string, double> over)
        {
            if (texts == null) return;
            for (int i = 0; i < texts.Count; i++)
                for (int j = i + 1; j < texts.Count; j++)
                {
                    List<object> a = texts[i] as List<object>, b = texts[j] as List<object>;
                    if (a == null || b == null || a.Count < 8 || b.Count < 8) continue;
                    bool said = Px(a[0]) < 0 || Px(b[0]) < 0;
                    double w = Math.Min(Px(a[5]), Px(b[5])) - Math.Max(Px(a[3]), Px(b[3])), ia = said ? 0 : 0.17 * Px(a[7]), ib = said ? 0 : 0.17 * Px(b[7]), h = Math.Min(Px(a[6]) - ia, Px(b[6]) - ib) - Math.Max(Px(a[4]) + ia, Px(b[4]) + ib) + (said ? 0.012 * job.Plan.Height : 0);
                    if (w <= 2 || h <= 2) continue;
                    double least = Math.Min((double)(Px(a[5]) - Px(a[3])) * (Px(a[6]) - Px(a[4])), (double)(Px(b[5]) - Px(b[3])) * (Px(b[6]) - Px(b[4])));
                    if (w * h < least * (said ? 0.1 : 0.2)) continue;
                    int sa = Px(a[0]), sb = Px(b[0]), top = Math.Max(sa, sb);
                    if (top >= 0 && top < job.Scenes.Count && job.Scenes[top].Script != null) continue;
                    if (sa < 0 && sb < 0) continue;
                    if (said) job.Under = Math.Min(job.Under, Px(sa < 0 ? a[4] : b[4]));
                    string key = job.No(Math.Max(sa, sb)) + " \"" + OfficeXml.Short((sa < 0 ? b[2] : a[2]) as string ?? "", 36) + "\"" + (said ? " under the captions" : " and \"" + OfficeXml.Short(b[2] as string ?? "", 36) + "\"");
                    double had;
                    over.TryGetValue(key, out had);
                    over[key] = had + dt;
                }
        }

        sealed class Line
        {
            public string Text;
            public double Small, Had, Still, Off, Cut;
            public double[] Box;
            public int Scene;
        }

        static bool Out(double[] b, double w, double h, bool upright) { return upright && h > w * 1.5 && (b[1] < h * 0.06 || b[3] > h * 0.835 || b[2] > w * 0.93 && b[3] > h * 0.42); }

        static string Some(List<string> l) { return string.Join("; ", l.GetRange(0, Math.Min(5, l.Count)).ToArray()) + (l.Count > 5 ? " and " + (l.Count - 5) + " more" : ""); }

        static void Still(FilmJob job, string how)
        {
            double fps = job.Plan.FpsNum / (double)job.Plan.FpsDen;
            int from = -1;
            List<string> l = new List<string>();
            for (int i = 0; i <= how.Length; i++)
            {
                bool still = i < how.Length && how[i] == '0';
                if (still && from < 0) from = i;
                if (still || from < 0) continue;
                double a = from / fps, b = i / fps;
                bool last = i >= how.Length - 1, told = job.Scenes.Exists(delegate(Scene s) { return s.Voice != null && s.At < b && s.At + s.Length > a; });
                if (b - a > (last ? 5 : told ? 6 : 3.5)) l.Add(Clock(a) + " to " + Clock(b));
                from = -1;
            }
            if (l.Count > 0) job.Faults.Add("nothing moves from " + string.Join(", ", l.ToArray()) + ": cut it shorter, or let something happen there");
        }
    }
}
