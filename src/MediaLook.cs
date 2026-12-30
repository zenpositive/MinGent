using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;

namespace MinGent
{
    partial class EditMediaTool
    {
        const double LongSpeech = 1500, LongLook = 420;

        ToolOutcome Look(ToolContext ctx, Dictionary<string, object> a)
        {
            List<string> asked = Strings(a, "paths");
            if (asked.Count == 0 && S(a, "path") != null) asked = Strings(a, "path");
            if (asked.Count == 0) return ToolOutcome.Fail("send path to look into a recording, or clips and output to make a film");
            List<string> files = new List<string>(), photos = new List<string>(), heard = new List<string>(), online = new List<string>();
            foreach (string p in asked)
            {
                ToolOutcome fail;
                if (Material.Is(p)) { online.Add(p.Trim()); files.Add(p.Trim()); continue; }
                string err, full = AgentPaths.Resolve(p, ctx.Workspace, out err);
                if (full != null && Directory.Exists(full))
                {
                    string deny = ctx.CheckRead(full);
                    if (deny != null) { fail = ToolOutcome.Fail(deny); fail.Denied = true; return fail; }
                    List<string> all = new List<string>(Directory.GetFiles(full));
                    heard.AddRange(all.FindAll(AudioFile.IsAudio));
                    all.RemoveAll(delegate(string f) { return AudioFile.IsAudio(f) || !VideoFrames.IsVideoFile(f) && !ToolKit.IsImagePath(f); });
                    if (all.Count == 0) return ToolOutcome.Fail("there are no photos or recordings in " + full);
                    foreach (string f in all) (VideoFrames.IsVideoFile(f) ? files : photos).Add(f);
                    continue;
                }
                full = Input(ctx, p, out fail);
                if (full == null) return fail;
                (ToolKit.IsImagePath(full) ? photos : files).Add(full);
            }
            int more = 0;
            if (asked.Count < files.Count + photos.Count && online.Count == 0) { InOrder(files); more = Math.Max(0, files.Count - 16); if (more > 0) files.RemoveRange(16, more); }
            if (files.Count > 16) return ToolOutcome.Fail("at most 16 recordings at a time");
            List<double> want;
            object tv;
            a.TryGetValue("times", out tv);
            string bad = VideoFrames.ParseTimes(tv, out want);
            if (bad != null) return ToolOutcome.Fail(bad);
            double from = Math.Max(0, Time(a, "from", 0)), to = Time(a, "to", -1);
            Func<bool> stop = delegate { return ctx.Ct != null && ctx.Ct.IsCancelled; };
            Action<string> phase = delegate(string p) { ctx.Ui.Phase(p); };
            List<Bitmap> shots = new List<Bitmap>();
            List<string> names = new List<string>();
            StringBuilder sb = new StringBuilder();
            bool upright = true;
            try
            {
                for (int i = 0; i < files.Count; i++)
                {
                    if (!online.Contains(files[i])) continue;
                    string address = files[i];
                    int n = i;
                    bool done = false, tall = upright;
                    string trouble = Material.Get(ctx, address, "video", to > from ? new List<double[]> { new[] { from, to } } : new List<double[]>(), delegate(WebFile f, WebPlayer player) { done = true; return LookOnline(ctx, f, player, files.Count == 1 ? 0 : n + 1, want, from, to, sb, shots, names, ref tall); });
                    upright = tall;
                    if (stop()) return ToolOutcome.Fail("Stopped.");
                    if (trouble != null) { if (files.Count == 1) return ToolOutcome.Fail(address + ": " + trouble); sb.Append(sb.Length > 0 ? "\n" : "").Append(n + 1).Append(". ").Append(address).Append(": ").Append(trouble).Append('\n'); files[i] = null; continue; }
                    WebFile got = done ? null : Material.Known(address, "video", from, to);
                    if (got == null) { files[i] = null; continue; }
                    if (ToolKit.IsImagePath(got.File)) { photos.Add(got.File); files[i] = null; continue; }
                    files[i] = got.File;
                    if (got.Note.Length > 0) sb.Append(sb.Length > 0 ? "\n" : "").Append(got.Note).Append('\n');
                }
                List<string> kept = files.FindAll(delegate(string f) { return f != null; });
                if (kept.Count > 1 && kept.Count <= 10 && want.Count == 0) Ahead(kept, stop, phase);
                for (int i = 0; i < files.Count; i++)
                {
                    if (files[i] == null) continue;
                    string path = files[i];
                    int n = i;
                    MediaThread.Run<bool>(delegate { One(ctx, path, files.Count == 1 ? 0 : n + 1, files.Count, want, from, to, stop, phase, sb, shots, names, ref upright); return true; }, stop);
                    if (stop()) return ToolOutcome.Fail("Stopped.");
                }
                if (heard.Count > 0)
                {
                    List<string> l = new List<string>();
                    foreach (string h in heard.GetRange(0, Math.Min(12, heard.Count)))
                    {
                        string one = h;
                        double secs = 0;
                        try { secs = MediaThread.Run<double>(delegate { return MediaInfo.Probe(one).Seconds; }, stop); } catch (MediaException) { }
                        l.Add(Path.GetFileName(h) + (secs > 0 ? " (" + MediaSheet.Stamp(secs) + ")" : ""));
                    }
                    sb.Append("\nSound files beside them: ").Append(string.Join(", ", l.ToArray())).Append(heard.Count > 12 ? " and " + (heard.Count - 12) + " more" : "").Append(". One of the same moment, like from a microphone, takes the place of a camera's sound with sound on the clip.\n");
                }
                if (more > 0) sb.Append("\nThere are ").Append(more).Append(" more recordings in the folder; give their paths to look at them.\n");
                List<string> made = new List<string>();
                if (photos.Count > 0)
                {
                    phase(photos.Count == 1 ? "Looking at " + Path.GetFileName(photos[0]) : "Looking at " + photos.Count + " photos");
                    if (sb.Length > 0) sb.Append('\n');
                    made.AddRange(Photos(photos, files.Count, sb, stop));
                    if (stop()) return ToolOutcome.Fail("Stopped.");
                    if (photos.Count > 3) { ctx.Session.TheirPhotos.Clear(); ctx.Session.TheirPhotos.AddRange(photos); }
                }
                ToolOutcome o = ToolOutcome.Ok(sb.ToString().TrimEnd(), files.Count + photos.Count == 1 ? "looked at " + (online.Count == 1 ? Material.Called(online[0]) : Path.GetFileName(files.Count == 1 ? files[0] : photos[0])) : "looked at " + (files.Count > 0 ? files.Count + " recordings" : "") + (files.Count > 0 && photos.Count > 0 ? " and " : "") + (photos.Count > 0 ? photos.Count + " photos" : ""));
                o.Untrusted = online.Count > 0 || files.Exists(AgentPaths.Foreign) || photos.Exists(AgentPaths.Foreign);
                if (shots.Count > 0)
                {
                    int per = upright ? 18 : 12;
                    for (int i = 0, k = 0; i < shots.Count && k < 3; i += per, k++)
                        using (Bitmap b = Contact(shots, names, upright, i, Math.Min(per, shots.Count - i))) { string f = Temp("frames"); b.Save(f, ImageFormat.Png); made.Insert(k, f); }
                }
                if (made.Count > 0) o.Images = Show(ctx, made, 6);
                return o;
            }
            finally { foreach (Bitmap b in shots) b.Dispose(); }
        }

        static readonly Regex Dated = new Regex(@"(?<!\d)(20[0-4]\d)[-_.]?([01]\d)[-_.]?([0-3]\d)(?:[-_ T.]*(?:at )?([0-2]\d)[-_.:]?([0-5]\d)(?:[-_.:]?([0-5]\d))?)?", RegexOptions.CultureInvariant);

        static DateTime Taken(string file)
        {
            if (Regex.IsMatch(file, @"\.(jpe?g|jfif|tiff?)$", RegexOptions.IgnoreCase))
                try
                {
                    using (FileStream s = File.OpenRead(file))
                    using (Image i = Image.FromStream(s, false, false))
                        foreach (int id in new[] { 0x9003, 0x0132 })
                            if (Array.IndexOf(i.PropertyIdList, id) >= 0)
                            {
                                DateTime d;
                                if (DateTime.TryParseExact(Encoding.ASCII.GetString(i.GetPropertyItem(id).Value).Trim('\0', ' '), "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && d.Year > 1990) return d;
                            }
                }
                catch (ArgumentException) { }
                catch (IOException) { }
                catch (System.Runtime.InteropServices.ExternalException) { }
            Match m = Dated.Match(Path.GetFileNameWithoutExtension(file));
            if (m.Success)
            {
                Func<int, int> n = delegate(int g) { return m.Groups[g].Success ? int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture) : 0; };
                if (n(2) >= 1 && n(2) <= 12 && n(3) >= 1 && n(3) <= DateTime.DaysInMonth(n(1), n(2)) && n(4) < 24) return new DateTime(n(1), n(2), n(3), n(4), n(5), n(6));
            }
            return File.GetLastWriteTime(file);
        }

        static void InOrder(List<string> files)
        {
            Dictionary<string, DateTime> when = new Dictionary<string, DateTime>();
            foreach (string f in files) when[f] = Taken(f);
            files.Sort(delegate(string a, string b) { int c = when[a].CompareTo(when[b]); return c != 0 ? c : string.Compare(a, b, StringComparison.OrdinalIgnoreCase); });
        }

        static List<string> Photos(List<string> photos, int had, StringBuilder sb, Func<bool> stop)
        {
            const int cols = 5, rows = 4, cw = 300, ch = 225, gap = 8, head = 22, per = cols * rows;
            InOrder(photos);
            int left = Math.Max(0, photos.Count - per * 3);
            List<string> l = photos.GetRange(0, photos.Count - left), made = new List<string>();
            Bitmap[] small = new Bitmap[l.Count];
            string[] about = new string[l.Count];
            int next = -1;
            ThreadStart work = delegate
            {
                for (int i = Interlocked.Increment(ref next); i < l.Count && !stop(); i = Interlocked.Increment(ref next))
                    try
                    {
                        using (Workspace.Picture p = Workspace.Picture.Load(l[i]))
                        {
                            double k = Math.Min(cw / (double)p.Width, ch / (double)p.Height);
                            Bitmap b = new Bitmap(Math.Max(1, (int)(p.Width * k)), Math.Max(1, (int)(p.Height * k)), PixelFormat.Format32bppRgb);
                            using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(p.Bitmap, new Rectangle(0, 0, b.Width, b.Height)); }
                            small[i] = b;
                            about[i] = p.Width + "x" + p.Height + ", " + Taken(l[i]).ToString("d MMM yyyy H:mm", CultureInfo.InvariantCulture);
                        }
                    }
                    catch (Exception e) { about[i] = "can't be read: " + e.Message; }
            };
            List<Thread> hands = new List<Thread>();
            for (int i = 1; i < Math.Min(Math.Min(4, Environment.ProcessorCount), l.Count); i++) { Thread t = new Thread(work); t.IsBackground = true; t.Start(); hands.Add(t); }
            work();
            foreach (Thread t in hands) t.Join();
            try
            {
                if (photos.Count > 1) sb.Append(photos.Count).Append(" photos, in the order they were taken:\n");
                for (int i = 0; i < l.Count; i++) sb.Append(photos.Count > 1 || had > 0 ? (had + i + 1) + ". " : "").Append(Path.GetFileName(l[i])).Append(", ").Append(about[i]).Append('\n');
                if (left > 0) sb.Append("and ").Append(left).Append(" more, which aren't shown here; give their paths to look at them.\n");
                for (int at = 0; at < l.Count && !stop(); at += per)
                {
                    int n = Math.Min(per, l.Count - at), across = Math.Min(cols, n), down = (n + cols - 1) / cols;
                    using (Bitmap b = new Bitmap(across * (cw + gap) + gap, down * (ch + head + gap) + gap, PixelFormat.Format32bppRgb))
                    using (Graphics g = Graphics.FromImage(b))
                    using (Font font = new Font(MinGent.Captions.Family(false), 13, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush ink = new SolidBrush(Color.FromArgb(230, 232, 236)))
                    {
                        g.Clear(Color.FromArgb(24, 26, 30));
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        for (int i = 0; i < n; i++)
                        {
                            int x = gap + i % cols * (cw + gap), y = gap + i / cols * (ch + head + gap);
                            g.DrawString((had + at + i + 1) + ". " + OfficeXml.Short(Path.GetFileNameWithoutExtension(l[at + i]), 34), font, ink, x, y + 2);
                            if (small[at + i] != null) g.DrawImageUnscaled(small[at + i], x + (cw - small[at + i].Width) / 2, y + head + (ch - small[at + i].Height) / 2);
                        }
                        string f = Temp("photos");
                        b.Save(f, ImageFormat.Png);
                        made.Add(f);
                    }
                }
            }
            finally { foreach (Bitmap b in small) if (b != null) b.Dispose(); }
            return made;
        }

        static void Ahead(List<string> files, Func<bool> stop, Action<string> phase)
        {
            phase("Looking at " + files.Count + " recordings");
            int next = -1;
            ThreadStart work = delegate
            {
                for (int i = Interlocked.Increment(ref next); i < files.Count && !stop(); i = Interlocked.Increment(ref next))
                {
                    string path = files[i];
                    try { MediaThread.Run<bool>(delegate { MediaInfo m = MediaInfo.Probe(path); if (m.HasVideo && m.Seconds <= LongLook * 0.6) Shots(path, m, 0, m.Seconds, stop); return true; }, stop); }
                    catch (MediaException) { }
                }
            };
            List<Thread> hands = new List<Thread>();
            for (int i = 1; i < Math.Min(Math.Min(4, Environment.ProcessorCount), files.Count); i++) { Thread t = new Thread(work); t.IsBackground = true; t.Start(); hands.Add(t); }
            work();
            foreach (Thread t in hands) t.Join();
        }

        internal ToolOutcome Watch(ToolContext ctx, string full, Dictionary<string, object> a)
        {
            Dictionary<string, object> look = Json.O("path", full);
            foreach (string k in new[] { "from", "to" }) if ((S(a, k) ?? "").Trim().Length > 0) look[k] = S(a, k).Trim();
            object times;
            if (a.TryGetValue("times", out times) && times != null) look["times"] = times;
            try { return Look(ctx, look); }
            catch (MediaException) { return null; }
            finally { ctx.Ui.Phase(""); }
        }

        static void One(ToolContext ctx, string path, int number, int count, List<double> want, double from, double to, Func<bool> stop, Action<string> phase, StringBuilder sb, List<Bitmap> shots, List<string> names, ref bool upright)
        {
            string name = Material.NameOf(path) ?? Path.GetFileName(path);
            phase("Looking at " + name);
            MediaInfo m = MediaInfo.Probe(path);
            if (!m.HasVideo && !m.HasAudio) throw new MediaException(name + " has no picture or sound Windows can read");
            double end = to > from ? Math.Min(to, m.Seconds) : m.Seconds;
            if (m.Seconds > 0 && from >= m.Seconds) throw new MediaException(name + " is only " + Clock(m.Seconds) + " long");
            if (sb.Length > 0) sb.Append('\n');
            if (number > 0) sb.Append(number).Append(". ");
            sb.Append(name).Append(": ").Append(Clock(m.Seconds));
            if (m.HasVideo) sb.Append(", ").Append(m.ShownWidth).Append('x').Append(m.ShownHeight).Append(" at ").Append(Math.Round(m.Fps, 2).ToString(CultureInfo.InvariantCulture)).Append(" fps").Append(m.VideoCodec.Length > 0 ? ", " + m.VideoCodec : "").Append(m.Hdr > 0 ? ", HDR" : "").Append(m.Rotation != 0 ? ", turned upright by the film" : ", no rotation mark");
            sb.Append(m.HasAudio ? "" : ", no sound").Append(".\n");
            if (m.HasVideo)
            {
                if (m.ShownWidth > m.ShownHeight) upright = false;
                List<double> times = new List<double>();
                if (want.Count > 0) { foreach (double t in want) if (t <= m.Seconds + 0.01 && times.Count < 24) times.Add(Math.Min(t, Math.Max(0, m.Seconds - 0.05))); }
                else
                {
                    List<double> cuts = count > 1 ? Changes(path) : end - from <= LongLook ? Shots(path, m, from, end, stop) : null;
                    int most = count > 1 ? Math.Max(3, 36 / count) : 24;
                    if (count > 1 && cuts != null) cuts = cuts.FindAll(delegate(double c) { return c > from && c < end; });
                    if (cuts != null && cuts.Count > 0)
                    {
                        List<string> l = new List<string>();
                        foreach (double c in cuts) if (l.Count < 60) l.Add(Clock(c));
                        sb.Append("Shots change at ").Append(string.Join(", ", l.ToArray())).Append(".\n");
                        List<double> starts = new List<double> { from };
                        starts.AddRange(cuts);
                        for (int i = 0; i < starts.Count; i++) times.Add((starts[i] + (i + 1 < starts.Count ? starts[i + 1] : end)) / 2);
                        if (times.Count > most) { List<double> less = new List<double>(); for (int i = 0; i < most; i++) less.Add(times[i * (times.Count - 1) / (most - 1)]); times = less; }
                    }
                    else if (cuts != null) sb.Append("One shot without a cut.\n");
                    if (count > 1) { if (times.Count < 3) times = VideoFrames.Spread(from, end, count > 6 ? 3 : 4); }
                    else if (times.Count < 6) times = VideoFrames.Spread(from, end, end - from < 12 ? 6 : end - from < 60 ? 9 : 12);
                }
                if (count <= 12 && times.Count > 0 && !ctx.Session.Films.Contains(path.ToLowerInvariant())) sb.Append(Condition(path, m, times[times.Count / 2]));
                if (ctx.Cfg.Vision)
                    using (VideoSource v = new VideoSource(path, 0, m.Rotation))
                        foreach (double t in times)
                        {
                            if (stop()) return;
                            Bitmap f = v.At(t);
                            if (f == null) continue;
                            shots.Add(Upright(f, v.Rotation, 640));
                            names.Add((number > 0 ? number + ". " + OfficeXml.Short(name, 22) + "   " : "") + Clock(t));
                        }
            }
            if (!m.HasAudio) return;
            if (want.Count > 0) { if (Heard.Known(path) == null) sb.Append("It has sound; without times you are told what is heard.\n"); return; }
            if (m.Seconds > 600 && from < 0.05 && end > m.Seconds - 0.2 && Heard.Known(path) == null)
                sb.Append("It has sound, but listening to something this long takes a minute or more, so that wasn't done yet. If you need to know what is said, call again with from and to, up to 25 minutes at a time.\n");
            else Sounds(ctx, path, m, count, from, end, stop, phase, sb);
        }

        static readonly Dictionary<string, List<double>> changes = new Dictionary<string, List<double>>();

        static string Sign(string path) { return path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks; }

        static List<double> Changes(string path) { List<double> l; lock (changes) return changes.TryGetValue(Sign(path), out l) ? l : null; }

        static List<double> Shots(string path, MediaInfo m, double from, double end, Func<bool> stop)
        {
            bool whole = from < 0.05 && end > m.Seconds - 0.2;
            List<double> l = whole ? Changes(path) : null;
            if (l != null) return l;
            l = Cuts(path, m, from, end, stop);
            if (whole && !stop()) lock (changes) { if (changes.Count > 60) changes.Clear(); changes[Sign(path)] = l; }
            return l;
        }

        static List<double> Cuts(string path, MediaInfo m, double from, double end, Func<bool> stop)
        {
            const int size = 32;
            double step = Math.Max(1 / Math.Max(10, m.Fps), Math.Max(0.066, (end - from) / 1500));
            List<double> cuts = new List<double>(), at = new List<double>(), change = new List<double>();
            byte[] last = null;
            using (VideoSource src = new VideoSource(path, from, m.Rotation))
            using (Bitmap small = new Bitmap(size, size, PixelFormat.Format32bppRgb))
            using (Graphics g = Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                for (double t = from; t < end - 0.02; t += step)
                {
                    if (stop()) return cuts;
                    Bitmap b = src.At(t);
                    if (b == null) continue;
                    g.DrawImage(b, new Rectangle(0, 0, size, size));
                    byte[] now = new byte[size * size * 3];
                    for (int y = 0, k = 0; y < size; y++) for (int x = 0; x < size; x++) { Color c = small.GetPixel(x, y); now[k++] = c.R; now[k++] = c.G; now[k++] = c.B; }
                    double d = 0;
                    if (last != null) for (int i = 0; i < now.Length; i++) d += Math.Abs(now[i] - last[i]);
                    at.Add(t); change.Add(d / now.Length);
                    last = now;
                }
            }
            cuts = Jumps(at, change);
            return cuts;
        }

        static void Sounds(ToolContext ctx, string path, MediaInfo m, int count, double from, double end, Func<bool> stop, Action<string> phase, StringBuilder sb)
        {
            Heard h = Heard.Of(path, stop, phase);
            bool speaks = h.Speaks(from, end);
            double loud = h.Loud(from, end, speaks);
            if (loud < -65) { sb.Append("The sound is silent.\n"); return; }
            if (!speaks)
            {
                string none, heard = "Sound without speech, " + loud.ToString("0", CultureInfo.InvariantCulture) + " LUFS.";
                if (m.Seconds > 15 && m.Seconds < 900) heard += " " + Told(MusicTrack.Read(path, 0.001, ctx.Ct, out none), 0);
                sb.Append(heard.Length > 90 && DesignGuide.Said(ctx, heard) ? "The sound is the same as above." : heard).Append('\n');
                return;
            }
            double noise = h.Noise(from, end);
            sb.Append("Speech, ").Append(loud.ToString("0", CultureInfo.InvariantCulture)).Append(" LUFS").Append(noise > -90 && loud > -45 && loud - noise < 26 && !ctx.Session.Films.Contains(path.ToLowerInvariant()) ? ", with audible background noise (clean takes it out)" : "").Append(".\n");
            bool brief = count == 1 && from < 0.05 && m.Seconds > 600 && end > m.Seconds - 0.2;
            double most = count > 1 ? 240 : brief ? 180 : LongSpeech, stopAt = Math.Min(end, from + most);
            string bad = h.Listen(ctx, from, stopAt, phase);
            if (bad != null) { sb.Append("What is said could not be written down: ").Append(bad).Append('\n'); return; }
            List<string> lines = Sentences(h.Words(from, stopAt));
            if (lines.Count == 0) { sb.Append("No words could be made out.\n"); return; }
            if (lines.Count > 1 && DesignGuide.Said(ctx, string.Join("\n", lines.ToArray()))) { sb.Append("The words and their times are the same as above.\n"); return; }
            sb.Append("What is said, with the time each sentence begins and ends").Append(h.By == null ? "" : " (written down by " + h.By + ")").Append(":\n");
            int room = count > 1 ? 2500 : 16000;
            foreach (string l in lines) { if (room < 0) { sb.Append("...\n"); break; } sb.Append(l).Append('\n'); room -= l.Length; }
            if (stopAt < end - 1) sb.Append("Only up to ").Append(Clock(stopAt)).Append(brief ? ", because writing down a long recording takes minutes. If you need what is said later, call again with from and to, up to 25 minutes at a time.\n" : ". For the rest call again with from.\n");
        }

        static string Told(MusicTrack t, double shift)
        {
            if (t == null) return "";
            string shape = t.Shape(shift, Clock);
            return (t.Bpm > 0 ? "A steady beat of " + Math.Round(t.Bpm) + " a minute, the first at " + Clock(t.Start + t.Beats[0] + shift) + ". " : "") + shape;
        }

        internal static List<string> Sentences(List<SaidWord> words)
        {
            List<string> l = new List<string>(), heads = new List<string>();
            StringBuilder sb = new StringBuilder();
            double begin = 0;
            for (int i = 0; i < words.Count; i++)
            {
                if (sb.Length == 0) begin = words[i].From; else sb.Append(' ');
                sb.Append(words[i].Text);
                bool last = i == words.Count - 1;
                double rest = last ? 0 : words[i + 1].From - words[i].To;
                if (!last && !words[i].Ends && rest < 1.1 && sb.Length < 260) continue;
                string text = sb.ToString(), head = Regex.Replace(string.Join(" ", new List<string>(text.ToLowerInvariant().Split(' ')).GetRange(0, Math.Min(4, text.Split(' ').Length)).ToArray()), @"[^\p{L}\p{Nd} ]+", "");
                int before = text.Split(' ').Length < 4 ? -1 : heads.IndexOf(head);
                l.Add(Clock(begin) + " to " + Clock(words[i].To) + "  " + text + (rest > 1 ? "  (" + rest.ToString("0.0", CultureInfo.InvariantCulture) + " s pause)" : "") + (before >= 0 ? "  (begins like line " + (before + 1) + ", maybe a second take)" : ""));
                heads.Add(head);
                sb.Length = 0;
            }
            return l;
        }
    }
}
