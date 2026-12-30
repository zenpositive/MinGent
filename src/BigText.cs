using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MinGent
{
    static class BigText
    {
        public const long From = 8L * 1024 * 1024;
        const int Step = 20000, Block = 4 * 1024 * 1024, Widest = 2000;

        public sealed class Index
        {
            public string Stamp;
            public int Enc;
            public long Size, Lines;
            public readonly List<long> Marks = new List<long>();
        }

        static readonly Dictionary<string, Index> known = new Dictionary<string, Index>(StringComparer.OrdinalIgnoreCase);

        static Encoding Of(int enc)
        {
            return enc <= 1 ? new UTF8Encoding(false, false) : enc == 2 ? Encoding.Unicode : enc == 3 ? Encoding.BigEndianUnicode : enc == 4 ? Encoding.Default : Encoding.GetEncoding(28591);
        }

        static int Bom(int enc) { return enc == 1 ? 3 : enc == 2 || enc == 3 ? 2 : 0; }

        static FileStream Open(string full) { return new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536, FileOptions.SequentialScan); }

        static int Fill(Stream s, byte[] b, int at)
        {
            int n;
            while (at < b.Length && (n = s.Read(b, at, b.Length - at)) > 0) at += n;
            return at;
        }

        static int Next(byte[] b, int from, int to, int enc)
        {
            while (from < to)
            {
                int i = Array.IndexOf(b, (byte)10, from, to - from);
                if (i < 0) return -1;
                if (enc != 2 && enc != 3) return i;
                if (enc == 2 && (i & 1) == 0 && i + 1 < to && b[i + 1] == 0) return i + 1;
                if (enc == 3 && (i & 1) == 1 && b[i - 1] == 0) return i;
                from = i + 1;
            }
            return -1;
        }

        static bool Kind(string full, long size, out int enc, out string error)
        {
            enc = 0;
            error = null;
            byte[] b = new byte[(int)Math.Min(size, 262144)], head = new byte[Math.Min(b.Length, 8192)];
            using (FileStream s = Open(full))
            {
                Fill(s, head, 0);
                if (!ToolKit.LooksBinary(head)) { s.Position = 0; Fill(s, b, 0); }
            }
            if (ToolKit.LooksBinary(head)) { error = "this is a binary file (" + ModelCatalog.Size(size) + "), not text"; return false; }
            int end = Array.LastIndexOf(b, (byte)10);
            if (end < 1024) { end = b.Length; while (end > 0 && end > b.Length - 5 && b[end - 1] >= 0x80) end--; }
            else end++;
            if (b.Length > 1 && (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF)) end = b.Length & ~1;
            byte[] c = new byte[end];
            Array.Copy(b, c, end);
            bool lossy;
            Document.Decode(c, out enc, out lossy);
            return true;
        }

        public static Index Look(string full, CancelToken ct, Action<string> say, out string error)
        {
            error = null;
            try
            {
                FileInfo fi = new FileInfo(full);
                if (!fi.Exists) { error = "file not found: " + full; return null; }
                string stamp = fi.Length + ":" + fi.LastWriteTimeUtc.Ticks;
                Index ix;
                lock (known) if (known.TryGetValue(full, out ix) && ix.Stamp == stamp) return ix;
                ix = new Index { Stamp = stamp, Size = fi.Length };
                if (!Kind(full, fi.Length, out ix.Enc, out error)) return null;
                byte[] b = new byte[Block];
                long at = 0, line = 0;
                bool open = false;
                DateTime told = DateTime.UtcNow;
                using (FileStream s = Open(full))
                {
                    ix.Marks.Add(Bom(ix.Enc));
                    int n;
                    while ((n = Fill(s, b, 0)) > 0)
                    {
                        if (ct != null && ct.IsCancelled) { error = "Stopped."; return null; }
                        int p = 0, i;
                        while ((i = Next(b, p, n, ix.Enc)) >= 0)
                        {
                            line++;
                            p = i + 1;
                            if (line % Step == 0) ix.Marks.Add(at + p);
                        }
                        open = p < n;
                        at += n;
                        if (say != null && (DateTime.UtcNow - told).TotalMilliseconds > 700) { told = DateTime.UtcNow; say("Counting the lines, " + (int)(100.0 * at / Math.Max(at, fi.Length)) + " %"); }
                    }
                }
                ix.Lines = line + (open ? 1 : 0);
                lock (known) { if (known.Count > 7) known.Clear(); known[full] = ix; }
                return ix;
            }
            catch (IOException e) { error = e.Message; }
            catch (UnauthorizedAccessException e) { error = e.Message; }
            return null;
        }

        static string Cut(string s, long all)
        {
            if (s.Length <= Widest) return s;
            return s.Substring(0, Widest) + "\u2026 (this line goes on for " + Math.Max(all - Widest, 1).ToString("N0", CultureInfo.InvariantCulture) + " more characters)";
        }

        public static string Lines(string full, Index ix, long from, int count, int most, out long last)
        {
            StringBuilder sb = new StringBuilder();
            Encoding e = Of(ix.Enc);
            int w = (from + count - 1).ToString(CultureInfo.InvariantCulture).Length, wide = ix.Enc == 2 || ix.Enc == 3 ? 2 : 1;
            last = from - 1;
            int k = (int)Math.Min((from - 1) / Step, ix.Marks.Count - 1);
            long line = (long)k * Step + 1;
            byte[] b = new byte[262144];
            MemoryStream held = new MemoryStream();
            long length = 0;
            using (FileStream s = Open(full))
            {
                s.Position = ix.Marks[k];
                int n;
                while (count > 0 && (n = Fill(s, b, 0)) > 0)
                {
                    int p = 0;
                    while (p < n && count > 0)
                    {
                        int i = Next(b, p, n, ix.Enc), end = i < 0 ? n : i + 1;
                        if (line >= from)
                        {
                            length += end - p;
                            if (held.Length < Widest * 4 + 8) held.Write(b, p, (int)Math.Min(end - p, Widest * 4 + 8 - held.Length));
                        }
                        p = end;
                        if (i < 0) break;
                        if (line >= from)
                        {
                            if (!Put(sb, e.GetString(held.ToArray()).TrimEnd('\r', '\n'), length / wide, line, w, most)) return sb.ToString();
                            last = line;
                            count--;
                        }
                        held.SetLength(0);
                        length = 0;
                        line++;
                    }
                }
                if (count > 0 && length > 0 && Put(sb, e.GetString(held.ToArray()).TrimEnd('\r', '\n'), length / wide, line, w, most)) last = line;
            }
            return sb.ToString();
        }

        static bool Put(StringBuilder sb, string text, long all, long line, int w, int most)
        {
            text = Cut(text, all);
            if (sb.Length > 0 && sb.Length + text.Length > most) return false;
            sb.Append(line.ToString(CultureInfo.InvariantCulture).PadLeft(w)).Append('\u2192').Append(text).Append('\n');
            return true;
        }

        public static string Blocks(string full, CancelToken ct, Func<string, long, long, bool> each)
        {
            int enc;
            string error;
            long size = new FileInfo(full).Length;
            if (!Kind(full, size, out enc, out error)) return error;
            Encoding e = Of(enc);
            byte[] b = new byte[Block];
            int kept = 0;
            long line = 1, done = 0;
            using (FileStream s = Open(full))
            {
                s.Position = done = Bom(enc);
                while (true)
                {
                    if (ct != null && ct.IsCancelled) return "Stopped.";
                    int n = Fill(s, b, kept), end = n;
                    if (n == 0) return null;
                    bool all = n < b.Length;
                    if (!all)
                    {
                        int i = Array.LastIndexOf(b, (byte)10, n - 1, n);
                        if (enc == 2 || enc == 3) { while (i > 0 && !(enc == 2 ? (i & 1) == 0 && i + 1 < n && b[i + 1] == 0 : (i & 1) == 1 && b[i - 1] == 0)) i = i > 1 ? Array.LastIndexOf(b, (byte)10, i - 1, i) : -1; if (i >= 0 && enc == 2) i++; }
                        end = i >= 0 ? i + 1 : n - 4 & ~1;
                        if (i < 0 && enc <= 1) while (end > 1 && (b[end] & 0xC0) == 0x80) end--;
                    }
                    string text = e.GetString(b, 0, end);
                    done += end;
                    if (!each(text, line, done)) return null;
                    foreach (char c in text) if (c == '\n') line++;
                    if (all) return null;
                    kept = n - end;
                    Buffer.BlockCopy(b, end, b, 0, kept);
                }
            }
        }
    }
}
