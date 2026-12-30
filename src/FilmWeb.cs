using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    partial class EditMediaTool
    {
        sealed class Fetched
        {
            public string Address, Kind, Where;
            public bool Whole;
            public List<double[]> Parts = new List<double[]>();
        }

        static void Want(List<Fetched> l, string address, string kind, double from, double to, string where)
        {
            string at = address.Trim();
            Fetched f = l.Find(delegate(Fetched x) { return x.Address == at && x.Kind == kind; });
            if (f == null) l.Add(f = new Fetched { Address = at, Kind = kind, Where = where });
            if (to > from) f.Parts.Add(new[] { from, to }); else f.Whole = true;
        }

        static double Needs(Dictionary<string, object> e, double from)
        {
            double to = Time(e, "to", Time(e, "end", -1)), speed = Math.Max(1, Num(e, "speed", 1)), lasts = Time(e, "seconds", Time(e, "duration", 0));
            return to > from ? to : lasts > 0 ? from + lasts * speed + 0.4 : -1;
        }

        static void Webs(ToolContext ctx, Dictionary<string, object> e, List<Fetched> l, string where, double lasts)
        {
            string video, image, page = Str(e, "page", "html");
            Recorded(new Dictionary<string, object>(e), out video, out image);
            if (Material.Is(video)) { double from = Time(e, "from", Time(e, "start", 0)), to = Needs(e, from); Want(l, video, "video", from, to < 0 && lasts > 0 ? from + lasts : to, where); }
            foreach (string s in new[] { image, Str(e, "second", "after", "image2") }) if (Material.Is(s)) Want(l, s, "picture", 0, -1, where);
            object mic = First(e, "sound", "mic", "audio");
            string heard = mic as string ?? (mic is Dictionary<string, object> ? Str((Dictionary<string, object>)mic, "path", "file") : null);
            if (Material.Is(heard)) Want(l, heard, "sound", 0, -1, where);
            double own = Time(e, "seconds", Time(e, "duration", 0));
            if (page != null && !Material.Is(page))
            {
                string err, full = AgentPaths.Resolve(page, ctx.Workspace, out err);
                if (full != null && File.Exists(full) && Str(e, "script", "js", "code") == null)
                    foreach (Match m in Tagged.Matches(File.ReadAllText(full)))
                    {
                        string src = System.Net.WebUtility.HtmlDecode(m.Groups[3].Value);
                        if (!Material.Is(src)) continue;
                        double at = m.Groups[1].Value.Equals("video", StringComparison.OrdinalIgnoreCase) ? Said(m.Value, "data-from", 0) : 0;
                        if (m.Groups[1].Value.Equals("img", StringComparison.OrdinalIgnoreCase)) Want(l, src, "picture", 0, -1, where);
                        else Want(l, src, "video", at, own > 0 ? at + own * Math.Max(1, Said(m.Value, "data-speed", 1)) : -1, where);
                    }
            }
            foreach (string k in new[] { "over", "beside", "with", "pip", "picture_in_picture" }) if (First(e, k) != null) foreach (Dictionary<string, object> o in Objects(e, k)) Webs(ctx, o, l, where, own);
            object behind = First(e, "behind", "background_image");
            Dictionary<string, object> b = behind as Dictionary<string, object> ?? (behind is string && Material.Is((string)behind) ? Json.O("path", behind) : null);
            if (b != null) Webs(ctx, b, l, where, own);
        }

        static readonly Regex Tagged = new Regex(@"<(img|video)\b[^>]*?\ssrc\s*=\s*([""'])(https?://[^""']+)\2[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static double Said(string tag, string name, double none)
        {
            double d;
            Match m = Regex.Match(tag, name + @"\s*=\s*[""']?([\d.]+)", RegexOptions.IgnoreCase);
            return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : none;
        }

        static void FromWeb(ToolContext ctx, Dictionary<string, object> a, List<Dictionary<string, object>> clips, List<string> trouble)
        {
            List<Fetched> l = new List<Fetched>();
            for (int i = 0; i < clips.Count; i++) Webs(ctx, clips[i], l, "clip " + (i + 1), 0);
            object v;
            double all = 0;
            foreach (Dictionary<string, object> e in clips) { double from = Time(e, "from", Time(e, "start", 0)), to = Time(e, "to", Time(e, "end", -1)); all += Time(e, "hold", 0) + (to > from ? (to - from) / Math.Max(0.1, Num(e, "speed", 1)) : Time(e, "seconds", Time(e, "duration", 6))); }
            foreach (Dictionary<string, object> e in Objects(a, "sounds")) if (Material.Is(Str(e, "path", "file"))) { double from = Time(e, "from", 0); Want(l, Str(e, "path", "file"), "sound", from, Math.Max(Time(e, "to", -1), Time(e, "seconds", 0) > 0 ? from + Time(e, "seconds", 0) : -1), "sounds"); }
            if (a.TryGetValue("music", out v) && v != null)
            {
                Dictionary<string, object> m = v as Dictionary<string, object> ?? (v is string && Material.Is((string)v) ? Json.O("path", v) : null);
                if (m != null && Material.Is(Str(m, "path", "file"))) { double from = Time(m, "from", 0); Want(l, Str(m, "path", "file"), "sound", from, from + Math.Max(20, all + 8), "music"); }
            }
            Dictionary<string, object> logo = a.TryGetValue("logo", out v) ? v as Dictionary<string, object> ?? (v is string ? Json.O("path", v) : null) : null;
            if (logo != null && Material.Is(Str(logo, "path", "file", "image"))) Want(l, Str(logo, "path", "file", "image"), "picture", 0, -1, "logo");
            l.RemoveAll(delegate(Fetched f) { return f.Whole ? Material.Known(f.Address, f.Kind, 0, 0) != null : f.Parts.TrueForAll(delegate(double[] p) { return Material.Known(f.Address, f.Kind, p[0], p[1]) != null; }); });
            if (l.Count == 0) return;
            string no = Material.May(ctx, l.ConvertAll<string>(delegate(Fetched f) { return f.Address; }));
            if (no != null) { trouble.Add(no); return; }
            string[] bad = new string[l.Count];
            int next = -1;
            ThreadStart work = delegate
            {
                for (int i = Interlocked.Increment(ref next); i < l.Count && !ctx.Ct.IsCancelled; i = Interlocked.Increment(ref next))
                    try { bad[i] = Material.Get(ctx, l[i].Address, l[i].Kind, l[i].Whole ? new List<double[]>() : l[i].Parts, null, true); }
                    catch (IOException x) { bad[i] = x.Message; }
                    catch (UnauthorizedAccessException x) { bad[i] = x.Message; }
            };
            List<Thread> hands = new List<Thread>();
            for (int i = 1; i < Math.Min(Math.Max(2, Math.Min(4, Environment.ProcessorCount / 3)), l.Count); i++) { Thread t = new Thread(work); t.IsBackground = true; t.Start(); hands.Add(t); }
            work();
            foreach (Thread t in hands) t.Join();
            ctx.Ui.Phase("");
            if (ctx.Ct.IsCancelled) throw new MediaException("stopped");
            for (int i = 0; i < bad.Length; i++) if (bad[i] != null) trouble.Add(l[i].Where + ": " + l[i].Address + ": " + bad[i]);
        }

        static string FromPage(ToolContext ctx, string html)
        {
            return Tagged.Replace(html, delegate(Match m)
            {
                string src = System.Net.WebUtility.HtmlDecode(m.Groups[3].Value);
                bool pic = m.Groups[1].Value.Equals("img", StringComparison.OrdinalIgnoreCase);
                double at = pic ? 0 : Said(m.Value, "data-from", 0);
                WebFile f = Material.Known(src, pic ? "picture" : "video", at, at + 0.5) ?? Material.Known(src, pic ? "picture" : "video", 0, 0);
                if (f == null) return m.Value;
                string tag = m.Value.Replace(m.Groups[3].Value, new Uri(f.File).AbsoluteUri);
                return f.Shift <= 0 ? tag : Regex.Replace(tag, @"(data-from\s*=\s*[""']?)[\d.]+", delegate(Match x) { return x.Groups[1].Value + Math.Max(0, at - f.Shift).ToString("0.###", CultureInfo.InvariantCulture); }, RegexOptions.IgnoreCase);
            });
        }

        static List<double> Jumps(List<double> at, List<double> change)
        {
            List<double> cuts = new List<double>(), gaps = new List<double>();
            for (int i = 1; i < at.Count; i++) gaps.Add(at[i] - at[i - 1]);
            gaps.Sort();
            double times = gaps.Count > 0 && gaps[gaps.Count / 2] < 0.09 ? 2 : 1.7;
            for (int i = 1; i < change.Count; i++)
            {
                if (change[i] <= 16 || i > 1 && change[i] < change[i - 1] || i + 1 < change.Count && change[i] < change[i + 1]) continue;
                List<double> near = new List<double>();
                for (int k = Math.Max(1, i - 5); k <= Math.Min(change.Count - 1, i + 5); k++) if (k != i) near.Add(change[k]);
                near.Sort();
                double usual = near.Count == 0 ? 0 : near[near.Count / 2];
                if (change[i] > usual * times + 8 && (cuts.Count == 0 || at[i] - cuts[cuts.Count - 1] > 0.25)) cuts.Add(at[i]);
            }
            return cuts;
        }

        static readonly Semaphore eyes = new Semaphore(Math.Max(2, Math.Min(4, Environment.ProcessorCount / 4)), Math.Max(2, Math.Min(4, Environment.ProcessorCount / 4)));

        static readonly Semaphore ears = new Semaphore(3, 3);

        const double Quick = 260;
        static readonly Regex Tune = new Regex(@"\b(?:music|musiikki?a?|musik|musique|m[u\u00fa]sica|soundtrack|ost|theme|song|instrumental|remix|lyrics?|official audio|audio only|orchestral?|piano|beats?|lo-?fi|synthwave|phonk|dubstep|techno|ambient|epic score|score)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Listened(ToolContext ctx, WebFile f, WebPlayer player, double from, double end)
        {
            string file = Path.Combine(Material.Folder, "heard-" + Guid.NewGuid().ToString("N").Substring(0, 8)), slow = file + ".wav";
            try
            {
                Directory.CreateDirectory(Material.Folder);
                ctx.Ui.Phase("Listening to " + (f.Title.Length > 0 ? OfficeXml.Short(f.Title, 40) : "its sound"));
                double begins;
                string none, bad = player.Pane.Hear(from, Math.Min(end, from + 420), file, ctx.Ct, out begins);
                if (bad != null) return "";
                float[] x = MediaThread.Run<float[]>(delegate { return AudioSource.All(file, 0, 0, 180); }, delegate { return ctx.Ct.IsCancelled; });
                if (x == null || x.Length < 48000) return "";
                short[] mono = new short[x.Length / 2];
                for (int i = 0; i < mono.Length; i++) mono[i] = (short)Math.Max(-32768, Math.Min(32767, (x[i * 2] + x[i * 2 + 1]) * 16383));
                File.WriteAllBytes(slow, SpeechHttp.Wav(mono, 0, mono.Length, (int)(48000 / BrowserPane.Haste)));
                return Told(MusicTrack.Read(slow, 0.001, ctx.Ct, out none), begins);
            }
            catch (IOException) { return ""; }
            catch (MediaException) { return ""; }
            finally { try { File.Delete(file); File.Delete(slow); } catch (IOException) { } }
        }

        static string LookOnline(ToolContext ctx, WebFile f, WebPlayer player, int number, List<double> want, double from, double to, StringBuilder sb, List<Bitmap> shots, List<string> names, ref bool upright)
        {
            while (!eyes.WaitOne(300)) if (ctx.Ct.IsCancelled) return "stopped by the user";
            try { return Watched(ctx, f, player, number, want, from, to, sb, shots, names, ref upright); }
            finally { eyes.Release(); }
        }

        static string Watched(ToolContext ctx, WebFile f, WebPlayer player, int number, List<double> want, double from, double to, StringBuilder sb, List<Bitmap> shots, List<string> names, ref bool upright)
        {
            double end = to > from ? Math.Min(to, player.Seconds) : player.Seconds;
            if (from >= player.Seconds) return "it is only " + Clock(player.Seconds) + " long";
            if (player.Width > player.Height) upright = false;
            if (sb.Length > 0) sb.Append('\n');
            if (number > 0) sb.Append(number).Append(". ");
            sb.Append(f.Title.Length > 0 ? f.Title : f.Address).Append(" (").Append(f.Address).Append("): ").Append(Clock(player.Seconds)).Append(", ").Append(player.Width).Append('x').Append(player.Height).Append(".\n");
            string head = number > 0 ? number + ".   " : "", tune = want.Count == 0 && end - from > 12 && Tune.IsMatch(f.Title) ? Listened(ctx, f, player, from, end) : "";
            if (tune.Length > 0) sb.Append("Its sound: ").Append(tune).Append('\n');
            List<double> times = new List<double>();
            if (want.Count > 0) times.AddRange(want.GetRange(0, Math.Min(24, want.Count)));
            else if (tune.Length > 0) times = VideoFrames.Spread(from, end, 6);
            else if (end - from <= Quick)
            {
                ctx.Ui.Phase("Watching " + (f.Title.Length > 0 ? OfficeXml.Short(f.Title, 40) : "the video"));
                WebScan scan;
                string bad = player.Pane.Scan(from, end, end - from < 100 ? 4 : end - from < 200 ? 5 : 6, 160, ctx.Ct, out scan);
                if (bad == "stopped by the user") return bad;
                if (bad == null && scan.Pictures.Count > 0)
                {
                    List<double> cuts = Jumps(scan.Times, scan.Change), starts = new List<double> { from };
                    starts.AddRange(cuts);
                    if (cuts.Count > 0) sb.Append("Shots change at about ").Append(string.Join(", ", cuts.GetRange(0, Math.Min(90, cuts.Count)).ConvertAll<string>(Clock).ToArray())).Append(".\n");
                    else sb.Append("One shot without a cut.\n");
                    List<double> mid = new List<double>();
                    for (int i = 0; i < starts.Count; i++) mid.Add((starts[i] + (i + 1 < starts.Count ? starts[i + 1] : end)) / 2);
                    int most = 36;
                    if (mid.Count < 9) mid = VideoFrames.Spread(from, end, end - from < 12 ? 6 : 12);
                    if (mid.Count > most) { List<double> less = new List<double>(); for (int i = 0; i < most; i++) less.Add(mid[i * (mid.Count - 1) / (most - 1)]); mid = less; }
                    HashSet<int> used = new HashSet<int>();
                    foreach (double t in mid)
                    {
                        int best = -1;
                        for (int i = 0; i < scan.Pictures.Count; i++) if (best < 0 || Math.Abs(scan.Pictures[i].Key - t) < Math.Abs(scan.Pictures[best].Key - t)) best = i;
                        if (best >= 0 && used.Add(best)) { shots.Add(new Bitmap(scan.Pictures[best].Value)); names.Add(head + Clock(scan.Pictures[best].Key)); }
                    }
                }
                if (scan != null) foreach (KeyValuePair<double, Bitmap> p in scan.Pictures) p.Value.Dispose();
                if (bad != null) times = VideoFrames.Spread(from, end, 12);
            }
            else
            {
                times = VideoFrames.Spread(from, end, 24);
                sb.Append("Only moments from it are shown. Up to four minutes at a time (from, to) show every shot.\n");
            }
            foreach (double t in times)
            {
                if (ctx.Ct.IsCancelled) return "stopped by the user";
                ctx.Ui.Phase("Watching " + (f.Title.Length > 0 ? OfficeXml.Short(f.Title, 40) : "the video") + " at " + Clock(t));
                Bitmap b;
                VideoShot at;
                string bad = player.Pane.VideoFrame(Math.Min(t, Math.Max(0, player.Seconds - 0.1)), ctx.Ct, out b, out at);
                if (bad != null) { if (shots.Count == 0) return bad; break; }
                shots.Add(Upright(b, 0, 640));
                b.Dispose();
                names.Add(head + Clock(at.Time));
            }
            string id = YouTube.VideoId(f.Address);
            if (id != null)
            {
                if (WebFetchTool.Said(id) == null) { ctx.Ui.Phase("Reading what is said"); new WebFetchTool().Run(ctx, Json.O("url", f.Address)); }
                string words = WatchVideoTool.Spoken(WebFetchTool.Said(id), null, from, end);
                if (words.Length > 0) sb.Append(words.TrimStart('\n')).Append('\n');
            }
            sb.Append("It plays on its page only. As a clip it takes this address with from and to, and exactly that part is recorded").Append(BrowserPane.SmallOnly ? ", at this size: larger pictures drop on this PC" : "").Append(".\n");
            return null;
        }

        ToolOutcome Tunes(ToolContext ctx, string what)
        {
            StringBuilder sb = new StringBuilder("Music for \"").Append(what).Append("\":\n");
            string[] web = new string[3];
            List<FoundPicture> found = new List<FoundPicture>(), more = new List<FoundPicture>();
            if (!ctx.Session.FreeOnly)
            {
                ctx.Ui.Phase("Looking for music");
                string no = Net.Offline ? Net.OfflineMessage : WebAccess.Allow(ctx, "Look for music: " + what) ?? WebAccess.ExfilText(ctx, what, "Look for music with a very long query", "Sent to a search engine");
                if (no != null) return ToolOutcome.Fail(no);
                foreach (FoundPicture p in WebShow.Videos(what + (Regex.IsMatch(what, "music|song|soundtrack|theme", RegexOptions.IgnoreCase) ? "" : " music"), "", 16, ctx.Ct, ctx.Browser as BrowserPane))
                {
                    double t = Time(Json.O("t", p.Lasts), "t", 0);
                    (t >= 40 && t <= 420 && found.Count < 3 ? found : more).Add(p);
                }
                List<Thread> hands = new List<Thread>();
                for (int i = 0; i < found.Count; i++)
                {
                    int k = i;
                    Thread t = new Thread(delegate()
                    {
                        try
                        {
                            string at = found[k].Full;
                            string bad = Material.Get(ctx, at, "video", new List<double[]>(), delegate(WebFile f, WebPlayer player)
                            {
                                while (!ears.WaitOne(300)) if (ctx.Ct.IsCancelled) return "stopped";
                                try { web[k] = Listened(ctx, f, player, 0, player.Seconds); return null; }
                                finally { ears.Release(); }
                            }, true);
                            WebFile got = web[k] == null && bad == null ? Material.Known(at, "video", 0, 0) : null;
                            string none;
                            if (got != null) web[k] = Told(MusicTrack.Read(got.File, 0.001, ctx.Ct, out none), 0);
                            else if (bad != null) web[k] = "It could not be heard: " + bad + ".";
                        }
                        catch (Exception e) { web[k] = "It could not be heard: " + e.Message; }
                    });
                    t.IsBackground = true;
                    t.Start();
                    hands.Add(t);
                }
                foreach (Thread t in hands) t.Join();
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                for (int i = 0; i < found.Count; i++) sb.Append("web:").Append(Material.Found(found[i].Full, found[i].Title)).Append("  ").Append(OfficeXml.Short(found[i].Title, 90)).Append(", ").Append(found[i].Lasts).Append(". ").Append(web[i]).Append('\n');
            }
            HashSet<string> had = new HashSet<string>();
            for (int turn = 0; turn < (ctx.Session.FreeOnly ? 4 : 2); turn++)
            {
                string none;
                ctx.Ui.Phase("Looking for music");
                KeptSound k = SoundSearch.Get(what, true, 60, turn, ctx.Session.FreeOnly, ctx.Ct, delegate { return May(ctx, what, true); }, out none);
                if (k == null || !had.Add(k.Path)) continue;
                sb.Append(k.Path).Append("  ").Append(k.Told(ctx.Session.FreeOnly)).Append(", ").Append(MediaSheet.Stamp(k.Seconds)).Append(". ").Append(Told(MusicTrack.Read(k.Path, 0.001, ctx.Ct, out none), 0)).Append('\n');
            }
            if (found.Count + had.Count == 0) return ToolOutcome.Fail("No music came back for \"" + what + "\". Try other words for its style or its instruments.");
            if (more.Count > 0)
            {
                sb.Append("Not listened to yet (path with the number tells how one is built): ");
                for (int i = 0; i < Math.Min(6, more.Count); i++) sb.Append(i > 0 ? "; " : "").Append("web:").Append(Material.Found(more[i].Full, more[i].Title)).Append(' ').Append(OfficeXml.Short(more[i].Title, 60)).Append(", ").Append(more[i].Lasts);
                sb.Append(".\n");
            }
            sb.Append("In the film: music {path: \"web:12\", from: where it should begin}.");
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), found.Count + had.Count + " pieces of music");
            o.Untrusted = true;
            return o;
        }
    }
}
