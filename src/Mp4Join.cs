using System;
using System.Collections.Generic;
using System.IO;

namespace MinGent
{
    static class Mp4Join
    {
        sealed class Box
        {
            public string Name;
            public int At, Body, End;
        }

        sealed class Track
        {
            public byte[] Moov;
            public Box Trak;
            public bool Video;
            public uint Id, Scale, Lasts, Size, Flags;
            public long Begin = -1, Clock;
            public int Source, Least;
            public List<long> Places = new List<long>();
            public List<int> Sizes = new List<int>(), Times = new List<int>(), Shifts = new List<int>(), Runs = new List<int>();
            public List<bool> Keys = new List<bool>();
            public List<double> When = new List<double>();
            public List<long> Chunks = new List<long>();
        }

        const string Holders = " moov trak mdia minf stbl mvex moof traf ";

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
                if (size == 1 && at + 16 <= to) { size = U64(d, at + 8); head = 16; }
                if (size == 0) size = to - at;
                if (size < head || at + size > to) break;
                l.Add(new Box { Name = "" + (char)d[at + 4] + (char)d[at + 5] + (char)d[at + 6] + (char)d[at + 7], At = at, Body = at + head, End = at + (int)size });
                at += (int)size;
            }
            return l;
        }

        static Box Kid(byte[] d, Box b, string path)
        {
            foreach (string n in path.Split('/')) { if (b == null) return null; b = Parse(d, b.Body, b.End).Find(delegate(Box k) { return k.Name == n; }); }
            return b;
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

        static byte[] Copy(byte[] d, Box b) { byte[] c = new byte[b.End - b.At]; Buffer.BlockCopy(d, b.At, c, 0, c.Length); return c; }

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

        static void Index(byte[] moov, int source, List<Track> tracks)
        {
            Box all = Parse(moov, 0, moov.Length)[0];
            foreach (Box trak in Parse(moov, all.Body, all.End))
            {
                if (trak.Name != "trak") continue;
                Box hdlr = Kid(moov, trak, "mdia/hdlr"), mdhd = Kid(moov, trak, "mdia/mdhd"), tkhd = Kid(moov, trak, "tkhd"), stsd = Kid(moov, trak, "mdia/minf/stbl/stsd");
                if (hdlr == null || mdhd == null || tkhd == null || stsd == null) continue;
                string kind = "" + (char)moov[hdlr.Body + 8] + (char)moov[hdlr.Body + 9] + (char)moov[hdlr.Body + 10] + (char)moov[hdlr.Body + 11];
                if (kind != "vide" && kind != "soun") continue;
                string coded = "" + (char)moov[stsd.Body + 12] + (char)moov[stsd.Body + 13] + (char)moov[stsd.Body + 14] + (char)moov[stsd.Body + 15];
                if (coded == "encv" || coded == "enca") throw new InvalidDataException("protected");
                tracks.Add(new Track
                {
                    Moov = moov, Trak = trak, Video = kind == "vide", Source = source,
                    Id = moov[tkhd.Body] == 1 ? U32(moov, tkhd.Body + 20) : U32(moov, tkhd.Body + 12), Scale = moov[mdhd.Body] == 1 ? U32(moov, mdhd.Body + 20) : U32(moov, mdhd.Body + 12)
                });
            }
            Box mvex = Kid(moov, all, "mvex");
            if (mvex != null)
                foreach (Box b in Parse(moov, mvex.Body, mvex.End))
                    if (b.Name == "trex")
                        foreach (Track t in tracks) if (t.Source == source && t.Id == U32(moov, b.Body + 4)) { t.Lasts = U32(moov, b.Body + 12); t.Size = U32(moov, b.Body + 16); t.Flags = U32(moov, b.Body + 20); }
        }

        static void Fragment(byte[] d, long at, int source, List<Track> tracks)
        {
            Box moof = Parse(d, 0, d.Length)[0];
            long after = -1;
            foreach (Box traf in Parse(d, moof.Body, moof.End))
            {
                if (traf.Name != "traf") continue;
                Track t = null;
                long origin = at, place = -1;
                uint lasts = 0, size = 0, flags = 0;
                foreach (Box b in Parse(d, traf.Body, traf.End))
                {
                    uint f = U32(d, b.Body) & 0xFFFFFF;
                    int p = b.Body + 4;
                    if (b.Name == "tfhd")
                    {
                        uint id = U32(d, p);
                        t = tracks.Find(delegate(Track x) { return x.Source == source && x.Id == id; });
                        if (t == null) break;
                        p += 4;
                        if ((f & 1) != 0) { origin = U64(d, p); p += 8; } else if ((f & 0x20000) == 0 && after >= 0) origin = after;
                        if ((f & 2) != 0) p += 4;
                        lasts = t.Lasts; size = t.Size; flags = t.Flags;
                        if ((f & 8) != 0) { lasts = U32(d, p); p += 4; }
                        if ((f & 0x10) != 0) { size = U32(d, p); p += 4; }
                        if ((f & 0x20) != 0) flags = U32(d, p);
                    }
                    else if (b.Name == "tfdt" && t != null)
                    {
                        long time = d[b.Body] == 1 ? U64(d, p) : U32(d, p);
                        if (t.Begin < 0) t.Begin = t.Clock = time;
                        else if (time > t.Clock && t.Times.Count > 0 && time - t.Clock < t.Scale * 20L) { t.Times[t.Times.Count - 1] += (int)(time - t.Clock); t.Clock = time; }
                    }
                    else if (b.Name == "senc" || b.Name == "saiz") throw new InvalidDataException("protected");
                    else if (b.Name == "trun" && t != null)
                    {
                        if (t.Begin < 0) t.Begin = t.Clock = 0;
                        int n = (int)U32(d, p);
                        p += 4;
                        if ((f & 1) != 0) { place = origin + (int)U32(d, p); p += 4; } else if (place < 0) place = origin;
                        uint first = flags;
                        bool other = (f & 4) != 0;
                        if (other) { first = U32(d, p); p += 4; }
                        t.When.Add(t.Clock / (double)t.Scale);
                        t.Runs.Add(n);
                        for (int i = 0; i < n; i++)
                        {
                            uint one = lasts, big = size, mark = i == 0 && other ? first : flags;
                            int shift = 0;
                            if ((f & 0x100) != 0) { one = U32(d, p); p += 4; }
                            if ((f & 0x200) != 0) { big = U32(d, p); p += 4; }
                            if ((f & 0x400) != 0) { mark = U32(d, p); p += 4; }
                            if ((f & 0x800) != 0) { shift = (int)U32(d, p); p += 4; }
                            t.Places.Add(place); t.Sizes.Add((int)big); t.Times.Add((int)one); t.Shifts.Add(shift); t.Keys.Add((mark & 0x10000) == 0);
                            t.Least = Math.Min(t.Least, shift);
                            place += big;
                            t.Clock += one;
                        }
                        after = place;
                    }
                }
            }
        }

        static byte[] Written(Track t, uint id, long shift, bool wide, double zero, uint movie)
        {
            byte[] d = t.Moov;
            int n = t.Sizes.Count;
            List<uint> stts = new List<uint>(), ctts = new List<uint>(), stss = new List<uint>(), stsc = new List<uint>(), stco = new List<uint>();
            long all = 0, wait = Math.Max(0, (long)Math.Round((t.Begin / (double)t.Scale - zero) * t.Scale));
            byte[] stsz = new byte[12 + n * 4];
            Put(stsz, 8, (uint)n);
            bool moved = false, every = true;
            for (int i = 0; i < n; i++)
            {
                uint lasts = (uint)(t.Times[i] + (i == 0 ? wait : 0));
                Run(stts, lasts);
                Run(ctts, (uint)(t.Shifts[i] - t.Least));
                moved |= t.Shifts[i] != t.Least;
                if (t.Keys[i]) stss.Add((uint)i + 1); else every = false;
                Put(stsz, 12 + i * 4, (uint)t.Sizes[i]);
                all += lasts;
            }
            for (int c = 0; c < t.Chunks.Count; c++)
            {
                if (c == 0 || t.Runs[c] != t.Runs[c - 1]) { stsc.Add((uint)c + 1); stsc.Add((uint)t.Runs[c]); stsc.Add(1); }
                long at = t.Chunks[c] + shift;
                if (wide) stco.Add((uint)(at >> 32));
                stco.Add((uint)at);
            }
            List<byte[]> tables = new List<byte[]> { Copy(d, Kid(d, t.Trak, "mdia/minf/stbl/stsd")), Make("stts", Table(0, stts, 2)) };
            if (moved) tables.Add(Make("ctts", Table(0, ctts, 2)));
            if (!every) tables.Add(Make("stss", Table(0, stss, 1)));
            tables.Add(Make("stsc", Table(0, stsc, 3)));
            tables.Add(Make("stsz", stsz));
            tables.Add(Make(wide ? "co64" : "stco", Table(0, stco, wide ? 2 : 1)));
            Box minf = Kid(d, t.Trak, "mdia/minf");
            List<byte[]> inner = new List<byte[]>();
            foreach (Box b in Parse(d, minf.Body, minf.End)) if (b.Name != "stbl") inner.Add(Copy(d, b));
            inner.Add(Make("stbl", tables.ToArray()));
            byte[] mdhd = new byte[24], tkhd = Copy(d, Kid(d, t.Trak, "tkhd")), edit = new byte[20];
            Put(mdhd, 12, t.Scale); Put(mdhd, 16, (uint)all); mdhd[20] = 0x55; mdhd[21] = 0xC4;
            uint shown = (uint)Math.Round(all * (double)movie / t.Scale);
            int body = 8;
            tkhd[body + 3] = 7;
            if (tkhd[body] == 1) { Put(tkhd, body + 20, id); Put(tkhd, body + 28, 0); Put(tkhd, body + 32, shown); } else { Put(tkhd, body + 12, id); Put(tkhd, body + 20, shown); }
            Put(edit, 4, 1); Put(edit, 8, shown); Put(edit, 16, 0x10000);
            if (!moved) return Make("trak", tkhd, Make("mdia", Make("mdhd", mdhd), Copy(d, Kid(d, t.Trak, "mdia/hdlr")), Make("minf", inner.ToArray())));
            Put(edit, 12, (uint)(t.Shifts[0] - t.Least));
            return Make("trak", tkhd, Make("edts", Make("elst", edit)), Make("mdia", Make("mdhd", mdhd), Copy(d, Kid(d, t.Trak, "mdia/hdlr")), Make("minf", inner.ToArray())));
        }

        public static string Join(List<string> from, string to, Func<bool> stop, out double zero, out double first)
        {
            zero = first = 0;
            List<FileStream> files = new List<FileStream>();
            try
            {
                List<Track> tracks = new List<Track>();
                for (int k = 0; k < from.Count; k++)
                {
                    FileStream f = new FileStream(from[k], FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
                    files.Add(f);
                    byte[] head = new byte[16];
                    bool pieces = false;
                    for (long at = 0; at + 8 <= f.Length; )
                    {
                        if (stop != null && stop()) return "stopped";
                        f.Position = at;
                        if (f.Read(head, 0, 16) < 8) break;
                        long size = U32(head, 0);
                        string name = "" + (char)head[4] + (char)head[5] + (char)head[6] + (char)head[7];
                        if (size == 1) size = U64(head, 8);
                        if (size == 0 || at + size > f.Length) size = f.Length - at;
                        if (size < 8) break;
                        if (name == "moov" || name == "moof")
                        {
                            if (size > 200000000) return "too big";
                            byte[] b = new byte[size];
                            f.Position = at;
                            for (int got = 0, n; got < b.Length; got += n) if ((n = f.Read(b, got, b.Length - got)) <= 0) return "cut off";
                            if (name == "moov") { if (!tracks.Exists(delegate(Track t) { return t.Source == k; })) Index(b, k, tracks); }
                            else { Fragment(b, at, k, tracks); pieces = true; }
                        }
                        at += size;
                    }
                    if (!pieces) return "whole";
                }
                for (int k = 0; k < files.Count; k++) { long end = files[k].Length; foreach (Track t in tracks) if (t.Source == k) while (t.Places.Count > 0 && t.Places[t.Places.Count - 1] + t.Sizes[t.Sizes.Count - 1] > end) Drop(t); }
                tracks.RemoveAll(delegate(Track t) { return t.Sizes.Count == 0 || t.Scale == 0; });
                Track video = tracks.Find(delegate(Track t) { return t.Video; }), sound = tracks.Find(delegate(Track t) { return !t.Video; });
                List<Track> all = new List<Track>();
                if (video != null) all.Add(video);
                if (sound != null) all.Add(sound);
                if (all.Count == 0) return "nothing in it";
                zero = double.MaxValue;
                foreach (Track t in all) zero = Math.Min(zero, t.Begin / (double)t.Scale);
                first = all[0].Begin / (double)all[0].Scale;
                List<object[]> plan = new List<object[]>();
                foreach (Track t in all) for (int r = 0, i = 0; r < t.Runs.Count; i += t.Runs[r], r++) plan.Add(new object[] { t, r, i, t.When[r] });
                plan.Sort(delegate(object[] a, object[] b) { int c = ((double)a[3]).CompareTo((double)b[3]); return c != 0 ? c : a[0] == b[0] ? ((int)a[1]).CompareTo((int)b[1]) : ((Track)b[0]).Video.CompareTo(((Track)a[0]).Video); });
                long room = 0;
                foreach (object[] p in plan)
                {
                    Track t = (Track)p[0];
                    t.Chunks.Add(room);
                    for (int i = (int)p[2], n = i + t.Runs[(int)p[1]]; i < n; i++) room += t.Sizes[i];
                }
                bool wide = room > 4000000000;
                const uint movie = 90000;
                byte[] ftyp = Make("ftyp", new byte[] { (byte)'m', (byte)'p', (byte)'4', (byte)'2', 0, 0, 0, 0, (byte)'m', (byte)'p', (byte)'4', (byte)'2', (byte)'i', (byte)'s', (byte)'o', (byte)'m' }), index = null;
                for (int turn = 0; turn < 2; turn++)
                {
                    long shift = index == null ? 0 : ftyp.Length + index.Length + (wide ? 16 : 8);
                    byte[] mvhd = new byte[100];
                    double most = 0;
                    foreach (Track t in all) most = Math.Max(most, (t.Clock - t.Begin) / (double)t.Scale + t.Begin / (double)t.Scale - zero);
                    Put(mvhd, 12, movie); Put(mvhd, 16, (uint)Math.Round(most * movie)); Put(mvhd, 20, 0x10000); mvhd[24] = 1;
                    Put(mvhd, 36, 0x10000); Put(mvhd, 52, 0x10000); Put(mvhd, 68, 0x40000000); Put(mvhd, 96, (uint)all.Count + 1);
                    List<byte[]> parts = new List<byte[]> { Make("mvhd", mvhd) };
                    for (int k = 0; k < all.Count; k++) parts.Add(Written(all[k], (uint)k + 1, shift, wide, zero, movie));
                    index = Make("moov", parts.ToArray());
                }
                using (FileStream o = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                {
                    o.Write(ftyp, 0, ftyp.Length);
                    o.Write(index, 0, index.Length);
                    byte[] m = new byte[wide ? 16 : 8], buf = new byte[1 << 20];
                    Put(m, 0, wide ? 1 : (uint)(room + 8));
                    m[4] = (byte)'m'; m[5] = (byte)'d'; m[6] = (byte)'a'; m[7] = (byte)'t';
                    if (wide) { Put(m, 8, (uint)((room + 16) >> 32)); Put(m, 12, (uint)(room + 16)); }
                    o.Write(m, 0, m.Length);
                    foreach (object[] p in plan)
                    {
                        if (stop != null && stop()) return "stopped";
                        Track t = (Track)p[0];
                        FileStream f = files[t.Source];
                        for (int i = (int)p[2], n = i + t.Runs[(int)p[1]]; i < n; i++)
                        {
                            if (f.Position != t.Places[i]) f.Position = t.Places[i];
                            for (int rest = t.Sizes[i], got; rest > 0; rest -= got) { got = f.Read(buf, 0, Math.Min(buf.Length, rest)); if (got <= 0) return "cut off"; o.Write(buf, 0, got); }
                        }
                    }
                }
                return null;
            }
            catch (InvalidDataException e) { return e.Message; }
            catch (IndexOutOfRangeException) { return "cut off"; }
            catch (ArgumentException) { return "cut off"; }
            finally { foreach (FileStream f in files) f.Dispose(); }
        }

        static void Drop(Track t)
        {
            int k = t.Sizes.Count - 1;
            t.Clock -= t.Times[k];
            t.Places.RemoveAt(k); t.Sizes.RemoveAt(k); t.Times.RemoveAt(k); t.Shifts.RemoveAt(k); t.Keys.RemoveAt(k);
            int r = t.Runs.Count - 1;
            if (--t.Runs[r] == 0) { t.Runs.RemoveAt(r); t.When.RemoveAt(r); }
        }
    }
}
