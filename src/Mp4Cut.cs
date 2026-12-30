using System;
using System.Collections.Generic;
using System.IO;

namespace MinGent
{
    static class Mp4Cut
    {
        sealed class Box
        {
            public string Name;
            public byte[] Data;
            public int At, Head, Size;
            public List<Box> Kids = new List<Box>();

            public Box Kid(string path)
            {
                Box b = this;
                foreach (string n in path.Split('/')) { b = b.Kids.Find(delegate(Box k) { return k.Name == n; }); if (b == null) return null; }
                return b;
            }

            public byte[] Copy() { byte[] c = new byte[Size]; Buffer.BlockCopy(Data, At, c, 0, Size); return c; }
            public int Body { get { return At + Head; } }
            public int End { get { return At + Size; } }
        }

        sealed class Track
        {
            public Box Trak;
            public bool Video;
            public long Scale, Shift;
            public int Count;
            public int[] Sizes, Lasts, Offsets2;
            public long[] Places, Starts;
            public bool[] Keys;
            public byte CttsVersion;
            public int First, Last;
            public long Begin, Length, Wait;
            public List<long> Chunks = new List<long>();
            public List<int> Counts = new List<int>();

            public long Shown(int i) { return Starts[i] + (Offsets2 == null ? 0 : Offsets2[i]) - Shift; }
        }

        const string Holders = " moov trak edts mdia minf dinf stbl ";

        static uint U32(byte[] b, int i) { return (uint)(b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]); }
        static long U64(byte[] b, int i) { return (long)((ulong)U32(b, i) << 32 | U32(b, i + 4)); }
        static void Put(byte[] b, int i, uint v) { b[i] = (byte)(v >> 24); b[i + 1] = (byte)(v >> 16); b[i + 2] = (byte)(v >> 8); b[i + 3] = (byte)v; }

        static List<Box> Parse(byte[] d, int from, int to)
        {
            List<Box> l = new List<Box>();
            for (int at = from; at + 8 <= to; )
            {
                long size = U32(d, at);
                int head = 8;
                if (size == 1) { if (at + 16 > to) break; size = U64(d, at + 8); head = 16; }
                if (size == 0) size = to - at;
                if (size < head || at + size > to) break;
                Box b = new Box { Data = d, At = at, Head = head, Size = (int)size, Name = "" + (char)d[at + 4] + (char)d[at + 5] + (char)d[at + 6] + (char)d[at + 7] };
                if (Holders.Contains(" " + b.Name + " ")) b.Kids = Parse(d, at + head, at + (int)size);
                l.Add(b);
                at += (int)size;
            }
            return l;
        }

        static Track Read(Box trak, long movieScale, long fileSize)
        {
            Box hdlr = trak.Kid("mdia/hdlr"), mdhd = trak.Kid("mdia/mdhd"), stbl = trak.Kid("mdia/minf/stbl");
            if (hdlr == null || mdhd == null || stbl == null) return null;
            byte[] d = trak.Data;
            string kind = "" + (char)d[hdlr.Body + 8] + (char)d[hdlr.Body + 9] + (char)d[hdlr.Body + 10] + (char)d[hdlr.Body + 11];
            if (kind != "vide" && kind != "soun") return null;
            Box stsd = stbl.Kid("stsd"), stts = stbl.Kid("stts"), stsc = stbl.Kid("stsc"), stsz = stbl.Kid("stsz"), stco = stbl.Kid("stco"), co64 = stbl.Kid("co64"), stss = stbl.Kid("stss"), ctts = stbl.Kid("ctts"), elst = trak.Kid("edts/elst");
            if (stsd == null || stts == null || stsc == null || stsz == null || stco == null && co64 == null || U32(d, stsd.Body + 4) != 1) throw new InvalidDataException("tables");
            Track t = new Track { Trak = trak, Video = kind == "vide", Scale = d[mdhd.Body] == 1 ? U32(d, mdhd.Body + 20) : U32(d, mdhd.Body + 12) };
            int n = t.Count = (int)U32(d, stsz.Body + 8);
            uint one = U32(d, stsz.Body + 4);
            if (n <= 0 || t.Scale <= 0 || one == 0 && stsz.Body + 12 + (long)n * 4 > stsz.End) throw new InvalidDataException("sizes");
            t.Sizes = new int[n];
            for (int i = 0; i < n; i++) t.Sizes[i] = (int)(one != 0 ? one : U32(d, stsz.Body + 12 + i * 4));
            t.Lasts = new int[n]; t.Starts = new long[n];
            long time = 0;
            int k = 0;
            for (int e = 0, m = (int)U32(d, stts.Body + 4); e < m; e++)
                for (uint c = U32(d, stts.Body + 8 + e * 8), len = U32(d, stts.Body + 12 + e * 8); c > 0 && k < n; c--, k++) { t.Starts[k] = time; t.Lasts[k] = (int)len; time += len; }
            if (k != n) throw new InvalidDataException("times");
            if (ctts != null)
            {
                t.Offsets2 = new int[n];
                t.CttsVersion = d[ctts.Body];
                k = 0;
                for (int e = 0, m = (int)U32(d, ctts.Body + 4); e < m; e++)
                    for (uint c = U32(d, ctts.Body + 8 + e * 8); c > 0 && k < n; c--, k++) t.Offsets2[k] = (int)U32(d, ctts.Body + 12 + e * 8);
            }
            if (stss != null)
            {
                t.Keys = new bool[n];
                for (int e = 0, m = (int)U32(d, stss.Body + 4); e < m; e++) { int s = (int)U32(d, stss.Body + 8 + e * 4) - 1; if (s >= 0 && s < n) t.Keys[s] = true; }
            }
            Box places = stco ?? co64;
            int chunks = (int)U32(d, places.Body + 4), runs = (int)U32(d, stsc.Body + 4), run = 0;
            t.Places = new long[n];
            k = 0;
            for (int c = 0; c < chunks && k < n; c++)
            {
                while (run + 1 < runs && U32(d, stsc.Body + 8 + (run + 1) * 12) <= c + 1) run++;
                if (U32(d, stsc.Body + 16 + run * 12) != 1) throw new InvalidDataException("kinds");
                long at = stco != null ? U32(d, stco.Body + 8 + c * 4) : U64(d, co64.Body + 8 + c * 8);
                for (uint s = U32(d, stsc.Body + 12 + run * 12); s > 0 && k < n; s--, k++) { t.Places[k] = at; at += t.Sizes[k]; if (at > fileSize) throw new InvalidDataException("cut off"); }
            }
            if (k != n) throw new InvalidDataException("chunks");
            if (elst != null)
            {
                bool wide = d[elst.Body] == 1;
                int m = (int)U32(d, elst.Body + 4), step = wide ? 20 : 12, at = elst.Body + 8;
                long before = 0;
                if (m == 2 && (wide ? U64(d, at + 8) : (int)U32(d, at + 4)) == -1) { before = (long)Math.Round((wide ? U64(d, at) : U32(d, at)) * (double)t.Scale / movieScale); at += step; m = 1; }
                if (m != 1) throw new InvalidDataException("edits");
                long media = wide ? U64(d, at + 8) : (int)U32(d, at + 4);
                if (media < 0 || U32(d, at + step - 4) != 0x10000) throw new InvalidDataException("edits");
                media -= before;
                t.Shift = media;
            }
            return t;
        }

        static byte[] Make(string name, params byte[][] parts)
        {
            int size = 8;
            foreach (byte[] p in parts) size += p.Length;
            byte[] b = new byte[size];
            Put(b, 0, (uint)size);
            for (int i = 0; i < 4; i++) b[4 + i] = (byte)name[i];
            int at = 8;
            foreach (byte[] p in parts) { Buffer.BlockCopy(p, 0, b, at, p.Length); at += p.Length; }
            return b;
        }

        static byte[] Table(byte version, List<uint> rows, int each)
        {
            byte[] b = new byte[8 + rows.Count * 4];
            b[0] = version;
            Put(b, 4, (uint)(rows.Count / each));
            for (int i = 0; i < rows.Count; i++) Put(b, 8 + i * 4, rows[i]);
            return b;
        }

        static void Run(List<uint> rows, uint value)
        {
            if (rows.Count > 0 && rows[rows.Count - 1] == value) rows[rows.Count - 2]++;
            else { rows.Add(1); rows.Add(value); }
        }

        static void Lasting(byte[] box, int head, long v, int shortAt, int longAt)
        {
            if (box[head] == 1) { Put(box, head + longAt, (uint)(v >> 32)); Put(box, head + longAt + 4, (uint)v); }
            else Put(box, head + shortAt, (uint)Math.Min(uint.MaxValue, v));
        }

        static byte[] Written(Track t, long movieScale, long shift, bool wide)
        {
            List<uint> stts = new List<uint>(), ctts = new List<uint>(), stss = new List<uint>(), stsc = new List<uint>(), stco = new List<uint>();
            long all = 0;
            byte[] stsz = new byte[12 + (t.Last - t.First + 1) * 4];
            Put(stsz, 8, (uint)(t.Last - t.First + 1));
            for (int i = t.First; i <= t.Last; i++)
            {
                Run(stts, (uint)t.Lasts[i]);
                if (t.Offsets2 != null) Run(ctts, (uint)t.Offsets2[i]);
                if (t.Keys != null && t.Keys[i]) stss.Add((uint)(i - t.First + 1));
                Put(stsz, 12 + (i - t.First) * 4, (uint)t.Sizes[i]);
                all += t.Lasts[i];
            }
            for (int c = 0; c < t.Chunks.Count; c++)
            {
                if (c == 0 || t.Counts[c] != t.Counts[c - 1]) { stsc.Add((uint)c + 1); stsc.Add((uint)t.Counts[c]); stsc.Add(1); }
                long at = t.Chunks[c] + shift;
                if (wide) stco.Add((uint)(at >> 32));
                stco.Add((uint)at);
            }
            Box trak = t.Trak, mdia = trak.Kid("mdia"), minf = trak.Kid("mdia/minf"), stbl = trak.Kid("mdia/minf/stbl");
            List<byte[]> tables = new List<byte[]> { stbl.Kid("stsd").Copy(), Make("stts", Table(0, stts, 2)) };
            if (t.Offsets2 != null) tables.Add(Make("ctts", Table(t.CttsVersion, ctts, 2)));
            if (t.Keys != null) tables.Add(Make("stss", Table(0, stss, 1)));
            tables.Add(Make("stsc", Table(0, stsc, 3)));
            tables.Add(Make("stsz", stsz));
            tables.Add(Make(wide ? "co64" : "stco", Table(0, stco, wide ? 2 : 1)));
            List<byte[]> inner = new List<byte[]>();
            foreach (Box b in minf.Kids) if (b.Name != "stbl") inner.Add(b.Copy());
            inner.Add(Make("stbl", tables.ToArray()));
            List<byte[]> media = new List<byte[]>();
            foreach (Box b in mdia.Kids)
            {
                if (b.Name == "minf") { media.Add(Make("minf", inner.ToArray())); continue; }
                byte[] c = b.Copy();
                if (b.Name == "mdhd") Lasting(c, b.Head, all, 16, 24);
                media.Add(c);
            }
            long shown = (long)Math.Round(t.Length * (double)movieScale / t.Scale);
            long wait = (long)Math.Round(t.Wait * (double)movieScale / t.Scale), rest = shown - wait;
            int more = wait > 0 ? 20 : 0;
            byte[] edit = new byte[28 + more];
            edit[0] = 1;
            Put(edit, 4, wait > 0 ? 2u : 1u);
            if (wait > 0) { Put(edit, 12, (uint)wait); Put(edit, 16, uint.MaxValue); Put(edit, 20, uint.MaxValue); Put(edit, 24, 0x10000); }
            Put(edit, 8 + more, (uint)(rest >> 32)); Put(edit, 12 + more, (uint)rest);
            Put(edit, 16 + more, (uint)(t.Begin >> 32)); Put(edit, 20 + more, (uint)t.Begin);
            Put(edit, 24 + more, 0x10000);
            byte[] head = trak.Kid("tkhd").Copy();
            Lasting(head, trak.Kid("tkhd").Head, shown, 20, 28);
            return Make("trak", head, Make("edts", Make("elst", edit)), Make("mdia", media.ToArray()));
        }

        static readonly Dictionary<string, long[]> known = new Dictionary<string, long[]>();

        public static long[] Uneven(string path)
        {
            string key;
            long[] l = null;
            try { key = Path.GetFullPath(path).ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks; }
            catch (Exception) { return null; }
            lock (known) if (known.TryGetValue(key, out l)) return l;
            try { l = Times(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (IndexOutOfRangeException) { }
            catch (ArgumentException) { }
            catch (OverflowException) { }
            lock (known) { if (known.Count > 200) known.Clear(); known[key] = l; }
            return l;
        }

        static long[] Times(string path)
        {
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                byte[] head = new byte[16];
                for (long at = 0, size; at + 8 <= f.Length; at += size)
                {
                    f.Position = at;
                    if (f.Read(head, 0, 16) < 16) return null;
                    size = U32(head, 0);
                    if (size == 1) size = U64(head, 8);
                    if (size == 0) size = f.Length - at;
                    if (size < 8 || at + size > f.Length) return null;
                    if (head[4] != 'm' || head[5] != 'o' || head[6] != 'o') continue;
                    if (head[7] != 'v' || size > 100000000) return null;
                    byte[] d = new byte[size];
                    f.Position = at;
                    for (int got = 0, n; got < d.Length; got += n) if ((n = f.Read(d, got, d.Length - got)) <= 0) return null;
                    Box moov = Parse(d, 0, d.Length)[0], mvhd = moov.Kid("mvhd");
                    if (mvhd == null || moov.Kid("mvex") != null) return null;
                    foreach (Box b in moov.Kids)
                    {
                        Track t = b.Name != "trak" ? null : Read(b, d[mvhd.Body] == 1 ? U32(d, mvhd.Body + 20) : U32(d, mvhd.Body + 12), f.Length);
                        if (t == null || !t.Video) continue;
                        long[] l = new long[t.Count];
                        for (int i = 0; i < l.Length; i++) l[i] = (long)Math.Round((t.Starts[i] + (t.Offsets2 == null ? 0 : t.Offsets2[i])) * 1e7 / t.Scale);
                        Array.Sort(l);
                        long least = long.MaxValue, most = 0;
                        for (int i = 1; i < l.Length; i++) { least = Math.Min(least, l[i] - l[i - 1]); most = Math.Max(most, l[i] - l[i - 1]); }
                        return l.Length < 3 || most - least < 20000 ? null : l;
                    }
                    return null;
                }
            }
            return null;
        }

        static bool Plain(Track t)
        {
            Box b = t.Trak.Kid("mdia/minf/stbl/stsd");
            return b.Size > b.Head + 8 + 18 && b.Data[b.Body + 24] == 0 && b.Data[b.Body + 25] == 0;
        }

        public static string Cut(string from, string to, ref double start, ref double length, double slack, bool mute, Func<bool> stop, Action<string> phase)
        {
            using (FileStream f = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
            {
                byte[] head = new byte[16], ftyp = null, moovBytes = null;
                for (long at = 0; at + 8 <= f.Length; )
                {
                    f.Position = at;
                    if (f.Read(head, 0, 16) < 8) break;
                    long size = U32(head, 0);
                    string name = "" + (char)head[4] + (char)head[5] + (char)head[6] + (char)head[7];
                    if (size == 1) size = U64(head, 8);
                    if (size == 0) size = f.Length - at;
                    if (size < 8 || at + size > f.Length) return "cut off";
                    if (name == "moof") return "fragments";
                    if (name == "ftyp" || name == "moov")
                    {
                        if (size > 300000000) return "too big";
                        byte[] b = new byte[size];
                        f.Position = at;
                        for (int got = 0, n; got < b.Length; got += n) if ((n = f.Read(b, got, b.Length - got)) <= 0) return "cut off";
                        if (name == "ftyp") ftyp = b; else moovBytes = b;
                    }
                    at += size;
                }
                if (moovBytes == null) return "no index";
                Box moov = Parse(moovBytes, 0, moovBytes.Length)[0], mvhd = moov.Kid("mvhd");
                if (mvhd == null || moov.Kid("mvex") != null) return "fragments";
                long movieScale = moovBytes[mvhd.Body] == 1 ? U32(moovBytes, mvhd.Body + 20) : U32(moovBytes, mvhd.Body + 12);
                Track video = null, sound = null;
                foreach (Box b in moov.Kids)
                {
                    if (b.Name != "trak") continue;
                    Track t = Read(b, movieScale, f.Length);
                    if (t == null) continue;
                    if (t.Video) { if (video != null) return "two pictures"; video = t; }
                    else if (!mute && sound == null) sound = t;
                    else if (!mute) return "two sounds";
                }
                if (video == null || movieScale <= 0) return "no picture";
                List<Track> all = new List<Track> { video };
                double s = video.Scale;
                long t0 = (long)Math.Round(start * s), t1 = (long)Math.Round((start + length) * s);
                int first = -1;
                for (int i = 0; i < video.Count; i++) if ((video.Keys == null || video.Keys[i]) && video.Shown(i) <= t0 + 1) first = i; else if (first >= 0 && video.Starts[i] - video.Shift > t0) break;
                if (first < 0) first = 0;
                double early = (t0 - video.Shown(first)) / s;
                if (early > slack) return "between key frames";
                if (early > 0.001) { t0 = video.Shown(first); start -= early; length += early; }
                int last = first;
                for (int i = first; i < video.Count; i++) { if (video.Shown(i) < t1 - 1) last = i; if (video.Starts[i] - video.Shift > t1 + video.Scale) break; }
                video.First = first; video.Last = last;
                long open = t0 + video.Shift - video.Starts[first];
                video.Begin = Math.Max(0, open); video.Wait = Math.Max(0, -open);
                long end = 0;
                for (int i = first; i <= last; i++) end = Math.Max(end, video.Shown(i) + video.Lasts[i]);
                video.Length = Math.Min(t1, end) - t0;
                double begins = (video.Starts[first] - video.Shift) / s;
                if (sound != null)
                {
                    long a0 = (long)Math.Floor(begins * sound.Scale) + sound.Shift, a1 = (long)Math.Ceiling((start + length) * sound.Scale) + sound.Shift, want = (long)Math.Round(start * sound.Scale) + sound.Shift;
                    int x = 0, y;
                    while (x + 1 < sound.Count && sound.Starts[x + 1] <= a0) x++;
                    y = x;
                    if (x > 0) x--;
                    while (y + 1 < sound.Count && sound.Starts[y + 1] < a1) y++;
                    if (sound.Starts[y] + sound.Lasts[y] > want)
                    {
                        sound.First = x; sound.Last = y;
                        sound.Begin = Math.Max(0, want - sound.Starts[x]); sound.Wait = Math.Max(0, sound.Starts[x] - want);
                        sound.Length = Math.Min(a1, sound.Starts[y] + sound.Lasts[y]) - want;
                        all.Add(sound);
                    }
                }
                List<long[]> plan = new List<long[]>();
                int[] next = new int[all.Count];
                for (int k = 0; k < all.Count; k++) next[k] = all[k].First;
                long room = 0;
                for (double t = 0.5; ; t += 0.5)
                {
                    bool left = false;
                    for (int k = 0; k < all.Count; k++)
                    {
                        Track q = all[k];
                        int count = 0;
                        long at = room;
                        while (next[k] <= q.Last && (q.Starts[next[k]] - q.Starts[q.First]) / (double)q.Scale < t)
                        {
                            int i = next[k]++;
                            if (plan.Count > 0 && plan[plan.Count - 1][0] + plan[plan.Count - 1][1] == q.Places[i] && plan[plan.Count - 1][1] < 1 << 24) plan[plan.Count - 1][1] += q.Sizes[i];
                            else plan.Add(new long[] { q.Places[i], q.Sizes[i] });
                            room += q.Sizes[i];
                            count++;
                        }
                        if (count > 0) { q.Chunks.Add(at); q.Counts.Add(count); }
                        if (next[k] <= q.Last) left = true;
                    }
                    if (!left) break;
                }
                bool wide = room > 4000000000;
                if (ftyp == null) ftyp = Make("ftyp", new byte[] { (byte)'i', (byte)'s', (byte)'o', (byte)'m', 0, 0, 2, 0, (byte)'i', (byte)'s', (byte)'o', (byte)'m', (byte)'m', (byte)'p', (byte)'4', (byte)'1' });
                else if (to.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) && ftyp.Length >= 12 && ftyp[8] == 'q' && (sound == null || Plain(sound))) ftyp = Make("ftyp", new byte[] { (byte)'m', (byte)'p', (byte)'4', (byte)'2', 0, 0, 0, 1, (byte)'i', (byte)'s', (byte)'o', (byte)'m', (byte)'m', (byte)'p', (byte)'4', (byte)'2' });
                byte[] index = null;
                for (int turn = 0; turn < 2; turn++)
                {
                    long shift = index == null ? 0 : ftyp.Length + index.Length + (wide ? 16 : 8);
                    List<byte[]> parts = new List<byte[]>();
                    byte[] mv = mvhd.Copy();
                    double most = 0;
                    foreach (Track q in all) most = Math.Max(most, q.Length / (double)q.Scale);
                    Lasting(mv, mvhd.Head, (long)Math.Round(most * movieScale), 16, 24);
                    parts.Add(mv);
                    foreach (Track q in all) parts.Add(Written(q, movieScale, shift, wide));
                    index = Make("moov", parts.ToArray());
                }
                using (FileStream o = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                {
                    o.Write(ftyp, 0, ftyp.Length);
                    o.Write(index, 0, index.Length);
                    byte[] m = new byte[wide ? 16 : 8];
                    Put(m, 0, wide ? 1 : (uint)(room + 8));
                    m[4] = (byte)'m'; m[5] = (byte)'d'; m[6] = (byte)'a'; m[7] = (byte)'t';
                    if (wide) { Put(m, 8, (uint)((room + 16) >> 32)); Put(m, 12, (uint)(room + 16)); }
                    o.Write(m, 0, m.Length);
                    byte[] buf = new byte[1 << 20];
                    long done = 0;
                    int told = -1;
                    foreach (long[] p in plan)
                    {
                        f.Position = p[0];
                        for (long rest = p[1]; rest > 0; )
                        {
                            int n = f.Read(buf, 0, (int)Math.Min(buf.Length, rest));
                            if (n <= 0) return "cut off";
                            o.Write(buf, 0, n);
                            rest -= n;
                            done += n;
                        }
                        if (stop()) return "stopped";
                        int pct = (int)(100 * done / Math.Max(1, room));
                        if (pct / 10 != told) { told = pct / 10; phase("Cutting (" + told * 10 + "%)"); }
                    }
                }
                return null;
            }
        }
    }
}
