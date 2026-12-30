using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace MinGent
{
    static class WebStream
    {
        internal sealed class Piece
        {
            public string Url;
            public long From = -1, Size = -1;
            public double Start, Length;
        }

        internal sealed class Lane
        {
            public string Codecs = "";
            public Piece Init;
            public List<Piece> Pieces = new List<Piece>();
            public int Width, Height;
            public double Seconds { get { return Pieces.Count == 0 ? 0 : Pieces[Pieces.Count - 1].Start + Pieces[Pieces.Count - 1].Length; } }
            public bool Packed { get { return Init != null || Pieces.Count == 1 && !Regex.IsMatch(Pieces[0].Url, @"\.(ts|aac)(\?|$)", RegexOptions.IgnoreCase); } }
        }

        public const string Locked = "the video is protected against copying", Live = "it is a live stream, which has no beginning or end";

        static string At(string url, string rel)
        {
            Uri u;
            return Uri.TryCreate(new Uri(url), rel.Trim(), out u) ? u.AbsoluteUri : rel;
        }

        static double Num(string s)
        {
            double d;
            return double.TryParse(s ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0;
        }

        static Dictionary<string, string> Marks(string line)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(line.Substring(line.IndexOf(':') + 1), "([A-Z0-9-]+)=(\"[^\"]*\"|[^,]*)")) d[m.Groups[1].Value] = m.Groups[2].Value.Trim('"');
            return d;
        }

        static string Mark(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v : ""; }

        static bool Known(string codecs) { return codecs.Length == 0 || Regex.IsMatch(codecs, "avc[13]", RegexOptions.IgnoreCase); }

        static int Rank(int height, int most) { return height == 0 ? 1 : height <= most ? 10000 + height : 9999 - Math.Min(9000, height); }

        public static string Read(string text, string url, Func<string, string> get, int most, bool onlySound, out Lane video, out Lane sound)
        {
            video = sound = null;
            try { return text.TrimStart('\uFEFF', ' ', '\r', '\n').StartsWith("<", StringComparison.Ordinal) ? Dash(text, url, most, onlySound, out video, out sound) : Hls(text, url, get, most, onlySound, out video, out sound); }
            catch (XmlException) { return "its list of parts can't be read"; }
            catch (FormatException) { return "its list of parts can't be read"; }
        }

        static string Hls(string text, string url, Func<string, string> get, int most, bool onlySound, out Lane video, out Lane sound)
        {
            video = sound = null;
            if (text.IndexOf("#EXTM3U", StringComparison.Ordinal) < 0) return "its list of parts can't be read";
            string[] lines = text.Replace("\r", "").Split('\n');
            string best = null, group = "";
            int rank = -1, wide = 0, high = 0;
            double rate = 0;
            bool known = false;
            string codecs = "";
            for (int i = 0; i < lines.Length; i++)
            {
                if (!lines[i].StartsWith("#EXT-X-STREAM-INF", StringComparison.Ordinal)) continue;
                Dictionary<string, string> m = Marks(lines[i]);
                int k = i + 1;
                while (k < lines.Length && (lines[k].Trim().Length == 0 || lines[k].StartsWith("#", StringComparison.Ordinal))) k++;
                if (k == lines.Length) break;
                Match size = Regex.Match(Mark(m, "RESOLUTION"), @"(\d+)x(\d+)");
                int w = size.Success ? int.Parse(size.Groups[1].Value) : 0, h = size.Success ? int.Parse(size.Groups[2].Value) : 0, r = Rank(Math.Min(w, h), most);
                bool can = Known(Mark(m, "CODECS")) || !size.Success && !Regex.IsMatch(Mark(m, "CODECS"), "hvc|hev|av01|vp09|dvh", RegexOptions.IgnoreCase);
                double b = Num(Mark(m, "BANDWIDTH"));
                if (onlySound) { r = h == 0 ? 20000 : 10000 - Math.Min(9999, h); b = -b; }
                if (best != null && (known && !can || known == can && (r < rank || r == rank && b <= rate))) continue;
                best = lines[k].Trim(); rank = r; rate = b; known = can; group = Mark(m, "AUDIO"); wide = w; high = h; codecs = Mark(m, "CODECS");
            }
            if (best == null) { video = Parts(lines, url); return video.Pieces.Count == 0 ? "it has no parts" : Trouble; }
            string heard = null;
            int first = -1;
            if (group.Length > 0)
                foreach (string l in lines)
                {
                    if (!l.StartsWith("#EXT-X-MEDIA:", StringComparison.Ordinal)) continue;
                    Dictionary<string, string> m = Marks(l);
                    if (Mark(m, "TYPE") != "AUDIO" || Mark(m, "GROUP-ID") != group || Mark(m, "URI").Length == 0) continue;
                    int r = (Mark(m, "DEFAULT") == "YES" ? 2 : 0) + (Regex.IsMatch(Mark(m, "CHARACTERISTICS"), "describes") ? -4 : 0) + 1;
                    if (r > first) { first = r; heard = Mark(m, "URI"); }
                }
            string at = At(url, best), list;
            if (heard == null || !onlySound)
            {
                list = get(at);
                if (list == null) return "its list of parts could not be loaded";
                video = Parts(list.Replace("\r", "").Split('\n'), at);
                video.Width = wide; video.Height = high; video.Codecs = codecs;
                if (Trouble != null) return Trouble;
                if (video.Pieces.Count == 0) return "it has no parts";
            }
            if (heard != null)
            {
                at = At(url, heard);
                list = get(at);
                if (list == null) return "its sound could not be loaded";
                sound = Parts(list.Replace("\r", "").Split('\n'), at);
                if (Trouble != null) return Trouble;
                if (sound.Pieces.Count == 0) sound = null;
            }
            return null;
        }

        [ThreadStatic] static string Trouble;

        static Lane Parts(string[] lines, string url)
        {
            Lane l = new Lane();
            Trouble = null;
            double t = 0, len = 0;
            long size = -1, next = 0;
            string before = null;
            bool ends = false;
            foreach (string raw in lines)
            {
                string s = raw.Trim();
                if (s.StartsWith("#EXTINF:", StringComparison.Ordinal)) len = Num(Regex.Match(s, @":\s*([\d.]+)").Groups[1].Value);
                else if (s.StartsWith("#EXT-X-KEY:", StringComparison.Ordinal) || s.StartsWith("#EXT-X-SESSION-KEY:", StringComparison.Ordinal)) { string m = Mark(Marks(s), "METHOD"); if (m.Length > 0 && m != "NONE") { Trouble = Locked; return l; } }
                else if (s.StartsWith("#EXT-X-BYTERANGE:", StringComparison.Ordinal)) { Match m = Regex.Match(s, @":(\d+)(?:@(\d+))?"); size = long.Parse(m.Groups[1].Value); if (m.Groups[2].Success) next = long.Parse(m.Groups[2].Value); }
                else if (s.StartsWith("#EXT-X-MAP:", StringComparison.Ordinal) && l.Init == null)
                {
                    Dictionary<string, string> m = Marks(s);
                    Match r = Regex.Match(Mark(m, "BYTERANGE"), @"(\d+)(?:@(\d+))?");
                    l.Init = new Piece { Url = At(url, Mark(m, "URI")), Size = r.Success ? long.Parse(r.Groups[1].Value) : -1, From = r.Success ? r.Groups[2].Success ? long.Parse(r.Groups[2].Value) : 0 : -1 };
                }
                else if (s == "#EXT-X-ENDLIST" || s.StartsWith("#EXT-X-PLAYLIST-TYPE:VOD", StringComparison.Ordinal)) ends = true;
                else if (s.Length > 0 && s[0] != '#')
                {
                    string at = At(url, s);
                    if (size >= 0 && at != before && next > 0 && l.Pieces.Count > 0 && l.Pieces[l.Pieces.Count - 1].Url != at) next = 0;
                    l.Pieces.Add(new Piece { Url = at, Start = t, Length = len, From = size >= 0 ? next : -1, Size = size });
                    if (size >= 0) next += size;
                    before = at; size = -1; t += len;
                }
            }
            if (!ends && l.Pieces.Count > 0) Trouble = Live;
            return l;
        }

        static XmlElement Kid(XmlElement e, string name)
        {
            if (e != null) foreach (XmlNode n in e.ChildNodes) if (n.LocalName == name) return (XmlElement)n;
            return null;
        }

        static double Period(string s)
        {
            Match m = Regex.Match(s ?? "", @"^P(?:(\d+)D)?T?(?:(\d+)H)?(?:(\d+)M)?(?:([\d.]+)S)?$");
            return m.Success ? Num(m.Groups[1].Value) * 86400 + Num(m.Groups[2].Value) * 3600 + Num(m.Groups[3].Value) * 60 + Num(m.Groups[4].Value) : 0;
        }

        static string Dash(string text, string url, int most, bool onlySound, out Lane video, out Lane sound)
        {
            video = sound = null;
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            doc.LoadXml(text.TrimStart('\uFEFF'));
            XmlElement mpd = doc.DocumentElement, period = null;
            if (mpd.LocalName != "MPD") return "its list of parts can't be read";
            if (mpd.GetAttribute("type") == "dynamic") return Live;
            double all = Period(mpd.GetAttribute("mediaPresentationDuration")), longest = -1;
            foreach (XmlNode n in mpd.ChildNodes)
                if (n.LocalName == "Period") { double d = Period(((XmlElement)n).GetAttribute("duration")); if (d > longest) { longest = d; period = (XmlElement)n; } }
            if (period == null) return "it has no parts";
            if (longest > 0) all = longest;
            int seen = -1, heard = -1;
            foreach (XmlNode set in period.ChildNodes)
            {
                if (set.LocalName != "AdaptationSet") continue;
                foreach (XmlNode rep in set.ChildNodes)
                {
                    if (rep.LocalName != "Representation") continue;
                    XmlElement s = (XmlElement)set, r = (XmlElement)rep;
                    string kind = r.GetAttribute("mimeType") + s.GetAttribute("mimeType") + s.GetAttribute("contentType"), codecs = r.GetAttribute("codecs") + s.GetAttribute("codecs");
                    int h = (int)Num(r.GetAttribute("height").Length > 0 ? r.GetAttribute("height") : s.GetAttribute("height")), w = (int)Num(r.GetAttribute("width").Length > 0 ? r.GetAttribute("width") : s.GetAttribute("width")), rate = (int)(Num(r.GetAttribute("bandwidth")) / 1000);
                    bool pic = kind.Contains("video"), snd = !pic && kind.Contains("audio");
                    if (!pic && !snd || pic && onlySound) continue;
                    int rank = pic ? (Known(codecs) ? 100000 : 0) + Rank(Math.Min(w, h), most) : (codecs.Contains("mp4a") || codecs.Length == 0 ? 100000 : 0) + Math.Min(rate, 400);
                    if (rank <= (pic ? seen : heard)) continue;
                    if (Kid(s, "ContentProtection") != null || Kid(r, "ContentProtection") != null) return Locked;
                    Lane l = Cut(url, mpd, period, s, r, all);
                    if (l == null || l.Pieces.Count == 0) continue;
                    l.Width = w; l.Height = h; l.Codecs = codecs;
                    if (pic) { video = l; seen = rank; } else { sound = l; heard = rank; }
                }
            }
            return video == null && sound == null ? "it has no parts" : null;
        }

        static string Filled(string pattern, string id, string rate, long number, long time)
        {
            return Regex.Replace(pattern, @"\$(RepresentationID|Bandwidth|Number|Time|)(?:%0(\d+)d)?\$", delegate(Match m)
            {
                string k = m.Groups[1].Value, v = k == "RepresentationID" ? id : k == "Bandwidth" ? rate : k == "Number" ? number.ToString(CultureInfo.InvariantCulture) : k == "Time" ? time.ToString(CultureInfo.InvariantCulture) : "$";
                return m.Groups[2].Success ? v.PadLeft(int.Parse(m.Groups[2].Value), '0') : v;
            });
        }

        static Lane Cut(string url, XmlElement mpd, XmlElement period, XmlElement set, XmlElement rep, double all)
        {
            string at = url;
            foreach (XmlElement e in new[] { mpd, period, set, rep }) { XmlElement b = Kid(e, "BaseURL"); if (b != null && b.InnerText.Trim().Length > 0) at = At(at, b.InnerText); }
            Lane l = new Lane();
            XmlElement[] made = { Kid(rep, "SegmentTemplate"), Kid(set, "SegmentTemplate"), Kid(period, "SegmentTemplate") }, lists = { Kid(rep, "SegmentList"), Kid(set, "SegmentList"), Kid(period, "SegmentList") };
            Func<XmlElement[], string, string> of = delegate(XmlElement[] from, string k) { foreach (XmlElement e in from) if (e != null && e.GetAttribute(k).Length > 0) return e.GetAttribute(k); return ""; };
            string id = rep.GetAttribute("id"), rate = rep.GetAttribute("bandwidth");
            if (Array.Exists(made, delegate(XmlElement e) { return e != null; }))
            {
                double scale = Math.Max(1, Num(of(made, "timescale"))), step = Num(of(made, "duration"));
                long number = of(made, "startNumber").Length > 0 ? (long)Num(of(made, "startNumber")) : 1, zero = (long)Num(of(made, "presentationTimeOffset")), time = 0;
                string media = of(made, "media"), init = of(made, "initialization");
                if (init.Length > 0) l.Init = new Piece { Url = At(at, Filled(init, id, rate, 0, 0)) };
                XmlElement line = null;
                foreach (XmlElement e in made) line = line ?? Kid(e, "SegmentTimeline");
                if (line != null)
                    foreach (XmlNode n in line.ChildNodes)
                    {
                        if (n.LocalName != "S") continue;
                        XmlElement s = (XmlElement)n;
                        if (s.GetAttribute("t").Length > 0) time = (long)Num(s.GetAttribute("t"));
                        double d = Num(s.GetAttribute("d"));
                        int more = (int)Num(s.GetAttribute("r"));
                        if (d <= 0) return null;
                        if (more < 0) more = (int)Math.Ceiling((all * scale - time + zero) / d) - 1;
                        for (int i = 0; i <= more && l.Pieces.Count < 20000; i++, time += (long)d) l.Pieces.Add(new Piece { Url = At(at, Filled(media, id, rate, number++, time)), Start = (time - zero) / scale, Length = d / scale });
                    }
                else if (step > 0)
                    for (int i = 0, n = (int)Math.Ceiling(all * scale / step - 0.01); i < n && i < 20000; i++) l.Pieces.Add(new Piece { Url = At(at, Filled(media, id, rate, number + i, (long)(i * step))), Start = i * step / scale, Length = Math.Min(step / scale, all - i * step / scale) });
                return l;
            }
            if (Array.Exists(lists, delegate(XmlElement e) { return e != null; }))
            {
                double scale = Math.Max(1, Num(of(lists, "timescale"))), step = Num(of(lists, "duration")) / scale, t = 0;
                foreach (XmlElement e in lists)
                {
                    if (e == null || l.Pieces.Count > 0) continue;
                    XmlElement i = Kid(e, "Initialization");
                    if (i != null && l.Init == null) l.Init = Ranged(at, i.GetAttribute("sourceURL"), i.GetAttribute("range"));
                    foreach (XmlNode n in e.ChildNodes) if (n.LocalName == "SegmentURL") { Piece p = Ranged(at, ((XmlElement)n).GetAttribute("media"), ((XmlElement)n).GetAttribute("mediaRange")); p.Start = t; p.Length = step; t += step; l.Pieces.Add(p); }
                }
                return l;
            }
            if (at == url) return null;
            l.Pieces.Add(new Piece { Url = at, Length = all });
            return l;
        }

        static Piece Ranged(string at, string rel, string range)
        {
            Match m = Regex.Match(range ?? "", @"(\d+)-(\d+)");
            return new Piece { Url = string.IsNullOrEmpty(rel) ? at : At(at, rel), From = m.Success ? long.Parse(m.Groups[1].Value) : -1, Size = m.Success ? long.Parse(m.Groups[2].Value) - long.Parse(m.Groups[1].Value) + 1 : -1 };
        }

        static string Fill(Lane l, double from, double to, string file, Func<Piece, byte[]> load, Action<int, int> told, Func<bool> stop, out double begins)
        {
            List<Piece> want = to <= from ? l.Pieces : l.Pieces.FindAll(delegate(Piece p) { return p.Start + p.Length > from - 0.1 && p.Start < to + 0.3; });
            begins = want.Count == 0 ? 0 : want[0].Start;
            if (want.Count == 0) return "it has nothing at that time";
            List<Piece> all = new List<Piece>(want);
            if (l.Init != null) all.Insert(0, l.Init);
            byte[][] got = new byte[all.Count][];
            int next = -1, done = 0, wrote = 0;
            bool bad = false;
            object gate = new object();
            ThreadStart work = delegate
            {
                for (int i = Interlocked.Increment(ref next); i < all.Count && !bad && !stop(); i = Interlocked.Increment(ref next))
                {
                    lock (gate) while (i > wrote + 12 && !bad && !stop()) Monitor.Wait(gate, 200);
                    if (bad) return;
                    byte[] b = load(all[i]) ?? (stop() ? null : load(all[i]));
                    lock (gate) { if (b == null) bad = true; else { got[i] = b; done++; } Monitor.PulseAll(gate); }
                    if (told != null) told(done, all.Count);
                }
            };
            List<Thread> hands = new List<Thread>();
            for (int i = 0; i < Math.Min(5, all.Count); i++) { Thread t = new Thread(work); t.IsBackground = true; t.Start(); hands.Add(t); }
            using (FileStream o = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20))
                for (int i = 0; i < all.Count; i++)
                {
                    byte[] b = null;
                    lock (gate) { while (got[i] == null && !bad && !stop()) Monitor.Wait(gate, 200); b = got[i]; got[i] = null; wrote = i; Monitor.PulseAll(gate); }
                    if (b == null) break;
                    o.Write(b, 0, b.Length);
                }
            foreach (Thread t in hands) t.Join(3000);
            return stop() ? "stopped" : bad ? "a part of it could not be loaded" : null;
        }

        public static string Save(Lane video, Lane sound, double from, double to, string into, Func<Piece, byte[]> load, Action<int, int> told, Func<bool> stop, out string made, out string beside, out double shift)
        {
            made = beside = null;
            shift = 0;
            Lane main = video ?? sound;
            string raw = into + (main.Packed ? ".part" : ".ts"), other = into + ".sound" + (sound == null || sound.Packed ? ".part" : ".aac");
            double begins, later = 0;
            string bad = Fill(main, from, to, raw, load, told, stop, out begins);
            if (bad == null && video != null && sound != null) bad = Fill(sound, from, to, other, load, told, stop, out later);
            if (bad != null) { Remove(raw); Remove(other); return bad; }
            bool two = video != null && sound != null;
            if (main.Packed && (!two || sound.Packed))
            {
                double zero, first;
                string file = into + ".mp4";
                bad = Mp4Join.Join(two ? new List<string> { raw, other } : new List<string> { raw }, file, stop, out zero, out first);
                if (bad == null) { Remove(raw); Remove(other); made = file; shift = begins - (first - zero); return null; }
                Remove(file);
                if (bad != "whole") { Remove(raw); Remove(other); return bad == "protected" ? Locked : bad == "stopped" ? bad : "its parts can't be put together (" + bad + ")"; }
                made = file;
                File.Move(raw, file);
            }
            else { made = into + ".ts"; if (raw != made) File.Move(raw, made); }
            shift = begins;
            if (two) { beside = into + (sound.Packed ? "-sound.m4a" : "-sound.aac"); Remove(beside); File.Move(other, beside); }
            return null;
        }

        static void Remove(string f) { try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
