using System;
using System.Collections.Generic;
using System.IO;

namespace MinGent
{
    static class MediaShift
    {
        static readonly Dictionary<string, double[]> known = new Dictionary<string, double[]>();
        static readonly double[] None = { 0, 0 };

        public static double Video(string path) { return Of(path)[0]; }
        public static double Audio(string path) { return Of(path)[1]; }

        static double[] Of(string path)
        {
            string key;
            try { key = Path.GetFullPath(path).ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks; }
            catch (Exception) { return None; }
            double[] s;
            lock (known) if (known.TryGetValue(key, out s)) return s;
            try { s = Find(path); }
            catch (IOException) { s = None; }
            catch (UnauthorizedAccessException) { s = None; }
            lock (known) { if (known.Count > 400) known.Clear(); known[key] = s; }
            return s;
        }

        internal static double[] Written(string path)
        {
            double[] r = { 0, 0, double.NaN };
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096))
            {
                byte[] b = new byte[32];
                if (f.Read(b, 0, 12) < 12) return null;
                string first = Name(b, 4);
                if (" ftyp moov mdat free skip wide pnot ".IndexOf(" " + first + " ", StringComparison.Ordinal) < 0) return null;
                long at = 0, moov = -1, stop = 0, size;
                string name;
                int head;
                for (int k = 0; k < 4000 && Box(f, at, f.Length, b, out name, out head, out size); k++, at += size) if (name == "moov") { moov = at + head; stop = at + size; break; }
                if (moov < 0) return null;
                double movie = 1000;
                bool v = false, a = false;
                for (at = moov; Box(f, at, stop, b, out name, out head, out size); at += size)
                {
                    if (name == "mvhd") movie = Scale(f, at + head, b);
                    if (name != "trak") continue;
                    double media = 1;
                    string kind = "";
                    long edits = -1, offsets = -1, stbl = -1, end = at + size, stblEnd = 0, n;
                    string sub;
                    int h;
                    for (long p = at + head; Box(f, p, end, b, out sub, out h, out n); p += n)
                    {
                        if (sub == "edts") { long q = p + h, m; string s; int g; if (Box(f, q, p + n, b, out s, out g, out m) && s == "elst") edits = q + g; }
                        if (sub != "mdia") continue;
                        for (long q = p + h, m; ; q += m)
                        {
                            string s;
                            int g;
                            if (!Box(f, q, p + n, b, out s, out g, out m)) break;
                            if (s == "mdhd") media = Scale(f, q + g, b);
                            if (s == "hdlr") { f.Position = q + g + 8; if (f.Read(b, 0, 4) == 4) kind = Name(b, 0); }
                            if (s != "minf") continue;
                            for (long x = q + g, y; ; x += y) { string t; int z; if (!Box(f, x, q + m, b, out t, out z, out y)) break; if (t == "stbl") { stbl = x + z; stblEnd = x + y; } }
                        }
                    }
                    bool video = kind == "vide";
                    if (!video && kind != "soun" || (video ? v : a)) continue;
                    if (video) v = true; else a = true;
                    if (stbl >= 0) for (long x = stbl, y; ; x += y) { string t; int z; if (!Box(f, x, stblEnd, b, out t, out z, out y)) break; if (t == "ctts") offsets = x + z; }
                    if (video)
                    {
                        r[2] = 0;
                        if (offsets >= 0) { f.Position = offsets; if (f.Read(b, 0, 16) == 16 && U32(b, 4) > 0) r[2] = (int)U32(b, 12) / media; }
                    }
                    if (edits < 0) continue;
                    f.Position = edits;
                    if (f.Read(b, 0, 8) < 8) continue;
                    bool wide = b[0] == 1;
                    int count = (int)Math.Min(64, U32(b, 4));
                    double empty = 0;
                    for (int k = 0; k < count; k++)
                    {
                        if (f.Read(b, 0, wide ? 20 : 12) < (wide ? 20 : 12)) break;
                        double lasts = (wide ? (double)U64(b, 0) : U32(b, 0)) / movie, starts = wide ? U64(b, 8) : (int)U32(b, 4);
                        if (starts < 0) { empty += lasts; continue; }
                        r[video ? 0 : 1] = starts / media - empty;
                        break;
                    }
                }
            }
            return r;
        }

        static double[] Find(string path)
        {
            double[] w = Written(path);
            if (w == null || Math.Abs(w[0]) < 0.001 && Math.Abs(w[1]) < 0.001) return None;
            if (Math.Abs(w[0]) >= 0.001 && !double.IsNaN(w[2]))
            {
                double had = First(path);
                if (!double.IsNaN(had) && Math.Abs(had - (w[2] - w[0])) < Math.Abs(had - w[2])) return None;
            }
            return new[] { w[0], w[1] };
        }

        static double First(string path)
        {
            MfSourceReader r;
            if (Mf.MFCreateSourceReaderFromURL(Path.GetFullPath(path), null, out r) < 0 || r == null) return double.NaN;
            try
            {
                r.SetStreamSelection(Mf.AllStreams, 0);
                r.SetStreamSelection(Mf.FirstVideo, 1);
                double least = double.NaN;
                for (int k = 0; k < 6; k++)
                {
                    int actual, flags;
                    long ts;
                    MfSample s;
                    int hr = r.ReadSample(Mf.FirstVideo, 0, out actual, out flags, out ts, out s);
                    bool any = s != null;
                    Mf.Release(s);
                    if (hr < 0 || (flags & (Mf.ReadError | Mf.EndOfStream)) != 0) break;
                    if (any && !(ts / 1e7 >= least)) least = ts / 1e7;
                }
                return least;
            }
            finally { Mf.Release(r); }
        }

        static string Name(byte[] b, int i) { return "" + (char)b[i] + (char)b[i + 1] + (char)b[i + 2] + (char)b[i + 3]; }
        static uint U32(byte[] b, int i) { return (uint)(b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]); }
        static long U64(byte[] b, int i) { return (long)((ulong)U32(b, i) << 32 | U32(b, i + 4)); }

        static double Scale(FileStream f, long at, byte[] b)
        {
            f.Position = at;
            if (f.Read(b, 0, 24) < 24) return 1000;
            return Math.Max(1, U32(b, b[0] == 1 ? 20 : 12));
        }

        static bool Box(FileStream f, long at, long stop, byte[] b, out string name, out int head, out long size)
        {
            name = ""; head = 8; size = 0;
            if (at + 8 > stop) return false;
            f.Position = at;
            if (f.Read(b, 0, 16) < 8) return false;
            name = Name(b, 4);
            size = U32(b, 0);
            if (size == 1) { size = U64(b, 8); head = 16; }
            if (size == 0) size = stop - at;
            return size >= head && at + size <= stop;
        }
    }
}
