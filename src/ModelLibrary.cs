using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace MinGent
{
    class GgufInfo
    {
        public string Architecture = "", Name = "", BaseName = "", SizeLabel = "", Type = "";
        public int FileType = -1, ContextLength, BlockCount, SplitCount, SplitNo;
        public string ChatTemplate;
        public double? Temp, TopP, MinP;
        public int? TopK;
        public long ParameterCount;
    }

    class GgufTensors
    {
        public long OffGpu, Lazy, InfoStart;
        public uint Align = 32;
        public int Count;
        public bool PerLayer;
        public string FirstName;
    }

    class GgufShape
    {
        public string Architecture = "";
        public int Layers, Context, HeadKv, Heads, Embed, KeyLength, ValueLength, Window, Interval, LoraRank, RopeDims, SwaPeriod = -1, KeyLengthSwa, ValueLengthSwa, SharedKv;
        public int[] HeadKvLayers, SwaLayers, RecurrentLayers;
        public long Params, Vocab;
        public int PerLayerDim;
        public bool PerLayer, Whole;

        public bool Known
        {
            get
            {
                if (Layers <= 0 || Layers > 4096) return false;
                if (LoraRank > 0) return true;
                bool heads = HeadKv > 0 || HeadKvLayers != null || Heads > 0;
                bool dims = KeyLength > 0 || (Embed > 0 && Heads > 0);
                return heads && dims;
            }
        }

        static int DefaultPeriod(string arch)
        {
            switch (arch)
            {
                case "gemma2": case "gpt-oss": return 2;
                case "gemma3": return 6;
                case "gemma3n": return 5;
                case "cohere2": case "llama4": case "exaone4": return 4;
            }
            return 1;
        }

        bool Sliding(int layer)
        {
            if (SwaLayers != null) return layer < SwaLayers.Length && SwaLayers[layer] != 0;
            int p = SwaPeriod >= 0 ? SwaPeriod : DefaultPeriod(Architecture);
            if (p == 0) return true;
            if (p == 1) return false;
            return layer % p < p - 1;
        }

        public long KvBytes(int ctx, double bytesPerElem)
        {
            if (!Known || ctx <= 0) return 0;
            int heads = Heads > 0 ? Heads : Math.Max(1, HeadKv);
            int kl = KeyLength > 0 ? KeyLength : (Embed > 0 ? Embed / heads : 0);
            int vl = ValueLength > 0 ? ValueLength : kl;
            int interval = Interval;
            if (interval <= 0 && RecurrentLayers == null && (Architecture == "qwen35" || Architecture == "qwen35moe" || Architecture == "qwen3next")) interval = 4;
            int kvLayers = SharedKv > 0 && SharedKv < Layers ? Layers - SharedKv : Layers;
            double total = 0;
            for (int l = 0; l < kvLayers; l++)
            {
                if (RecurrentLayers != null) { if (l < RecurrentLayers.Length && RecurrentLayers[l] != 0) continue; }
                else if (interval > 1 && (l + 1) % interval != 0) continue;
                bool swa = Window > 0 && Sliding(l);
                double elems;
                if (LoraRank > 0) elems = 2.0 * ((double)LoraRank + RopeDims);
                else
                {
                    int hkv = HeadKvLayers != null ? (l < HeadKvLayers.Length ? HeadKvLayers[l] : 0) : (HeadKv > 0 ? HeadKv : heads);
                    if (hkv <= 0) continue;
                    int k = swa && KeyLengthSwa > 0 ? KeyLengthSwa : kl, v = swa && ValueLengthSwa > 0 ? ValueLengthSwa : (swa && KeyLengthSwa > 0 ? KeyLengthSwa : vl);
                    elems = (double)hkv * ((double)k + v);
                }
                long tokens = swa ? Math.Min(ctx, Window) : ctx;
                total += elems * tokens;
            }
            double bytes = total * bytesPerElem;
            return bytes >= 4e18 ? 4000000000000000000L : (long)bytes;
        }
    }

    static class Gguf
    {
        const uint Magic = 0x46554747;
        const long MaxString = 64L * 1024 * 1024;
        const long MaxArray = 64L * 1024 * 1024;

        public static GgufInfo Read(string path, out string error)
        {
            error = null;
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
                using (BinaryReader br = new BinaryReader(fs, Encoding.UTF8))
                {
                    if (fs.Length < 24) { error = "too small to be a GGUF file"; return null; }
                    if (br.ReadUInt32() != Magic) { error = "not a GGUF file"; return null; }
                    uint version = br.ReadUInt32();
                    if (version < 2 || version > 3) { error = "unsupported GGUF version " + version; return null; }
                    br.ReadUInt64();
                    ulong kvCount = br.ReadUInt64();
                    if (kvCount > 100000) { error = "corrupt GGUF header"; return null; }
                    GgufInfo g = new GgufInfo();
                    Dictionary<string, object> kv = new Dictionary<string, object>();
                    for (ulong i = 0; i < kvCount; i++)
                    {
                        string key = ReadString(br, fs, 4096);
                        uint type = br.ReadUInt32();
                        bool want = key.StartsWith("general.") || key.EndsWith(".context_length") || key.EndsWith(".block_count") || key == "tokenizer.chat_template" || key.StartsWith("split.");
                        object v = ReadValue(br, fs, type, want, key == "tokenizer.chat_template" ? 4 * 1024 * 1024 : 4096);
                        if (want && v != null) kv[key] = v;
                    }
                    g.Architecture = Str(kv, "general.architecture");
                    g.Name = Str(kv, "general.name");
                    g.BaseName = Str(kv, "general.basename");
                    g.SizeLabel = Str(kv, "general.size_label");
                    g.Type = Str(kv, "general.type");
                    g.FileType = (int)Num(kv, "general.file_type", -1);
                    g.ParameterCount = (long)Num(kv, "general.parameter_count", 0);
                    g.ContextLength = (int)Num(kv, g.Architecture + ".context_length", 0);
                    g.BlockCount = (int)Num(kv, g.Architecture + ".block_count", 0);
                    g.SplitCount = (int)Num(kv, "split.count", 0);
                    g.SplitNo = (int)Num(kv, "split.no", 0);
                    g.ChatTemplate = kv.ContainsKey("tokenizer.chat_template") ? kv["tokenizer.chat_template"] as string : null;
                    if (kv.ContainsKey("general.sampling.temp")) g.Temp = Num(kv, "general.sampling.temp", 0);
                    if (kv.ContainsKey("general.sampling.top_p")) g.TopP = Num(kv, "general.sampling.top_p", 0);
                    if (kv.ContainsKey("general.sampling.min_p")) g.MinP = Num(kv, "general.sampling.min_p", 0);
                    if (kv.ContainsKey("general.sampling.top_k")) g.TopK = (int)Num(kv, "general.sampling.top_k", 0);
                    return g;
                }
            }
            catch (EndOfStreamException) { error = "the file ends early (incomplete download?)"; }
            catch (Exception ex) { error = ex.Message; }
            return null;
        }

        public static GgufTensors Tensors(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
                using (BinaryReader br = new BinaryReader(fs, Encoding.UTF8))
                    return ReadTensors(br, fs, fs.Length);
            }
            catch (Exception) { return null; }
        }

        public static GgufTensors ReadTensors(BinaryReader br, Stream s, long fileSize)
        {
            long kvEnd, nTensors;
            uint align;
            return ReadAll(br, s, fileSize, out kvEnd, out nTensors, out align);
        }

        public static GgufTensors Parse(byte[] buf, long fileSize, out long kvEnd, out long nTensors, out uint align)
        {
            kvEnd = -1;
            nTensors = 0;
            align = 32;
            try
            {
                using (MemoryStream ms = new MemoryStream(buf, false))
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                    return ReadAll(br, ms, fileSize, out kvEnd, out nTensors, out align);
            }
            catch (EndOfStreamException) { }
            catch (IOException) { }
            catch (InvalidDataException) { }
            catch (ArgumentException) { }
            return null;
        }

        static GgufTensors ReadAll(BinaryReader br, Stream s, long fileSize, out long kvEnd, out long nTensors, out uint align)
        {
            kvEnd = -1;
            nTensors = 0;
            align = 32;
            if (s.Length - s.Position < 24 || br.ReadUInt32() != Magic) return null;
            uint version = br.ReadUInt32();
            if (version < 2 || version > 3) return null;
            ulong nt = br.ReadUInt64(), nKv = br.ReadUInt64();
            if (nt > 1000000 || nKv > 100000) return null;
            nTensors = (long)nt;
            bool perLayer = false;
            for (ulong i = 0; i < nKv; i++)
            {
                string key = SkipString(br, s, 4096);
                uint type = br.ReadUInt32();
                if (key == "general.alignment" && type == 4)
                {
                    align = br.ReadUInt32();
                    continue;
                }
                if (key != null && (key.EndsWith(".embedding_length_per_layer_input", StringComparison.Ordinal) || key.IndexOf(".ple.", StringComparison.Ordinal) > 0)) perLayer = true;
                SkipValue(br, s, type, 0);
            }
            if (align == 0 || (align & (align - 1)) != 0 || align > 1 << 20) return null;
            kvEnd = s.Position;
            GgufTensors t = ReadInfos(br, s, nTensors, align, fileSize, 0, false, null);
            if (t != null)
            {
                t.PerLayer = perLayer;
                t.Align = align;
            }
            return t;
        }

        public static GgufTensors Resync(byte[] w, long wStart, long nTensors, uint align, long fileSize, string firstName)
        {
            if (w == null || string.IsNullOrEmpty(firstName)) return null;
            byte[] nb = Encoding.ASCII.GetBytes(firstName);
            for (int p = 0; p + 8 + nb.Length <= w.Length; p++)
            {
                if (BitConverter.ToUInt64(w, p) != (ulong)nb.Length) continue;
                bool same = true;
                for (int k = 0; k < nb.Length && same; k++) if (w[p + 8 + k] != nb[k]) same = false;
                if (!same) continue;
                try
                {
                    using (MemoryStream ms = new MemoryStream(w, p, w.Length - p, false))
                    using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                    {
                        GgufTensors t = ReadInfos(br, ms, nTensors, align, fileSize, wStart + p, true, firstName);
                        if (t != null)
                        {
                            t.Align = align;
                            return t;
                        }
                    }
                }
                catch (EndOfStreamException) { return null; }
                catch (IOException) { }
                catch (ArgumentException) { }
            }
            return null;
        }

        static readonly string[] HostTensors = { "per_layer_token_embd.", "position_embd.", "token_types.", "value_embd." };

        public static GgufTensors ReadInfos(BinaryReader br, Stream s, long nTensors, uint align, long fileSize, long baseOffset, bool strict, string firstName)
        {
            long start = baseOffset + s.Position;
            List<KeyValuePair<long, string>> list = new List<KeyValuePair<long, string>>((int)Math.Min(nTensors, 100000));
            long prev = -1;
            string first = null;
            for (long i = 0; i < nTensors; i++)
            {
                ulong len = br.ReadUInt64();
                if (len == 0 || len > 256) return null;
                if ((long)len > s.Length - s.Position) throw new EndOfStreamException();
                byte[] nb = br.ReadBytes((int)len);
                foreach (byte b in nb) if (b < 0x20 || b > 0x7E) return null;
                string name = Encoding.ASCII.GetString(nb);
                if (i == 0 && firstName != null && name != firstName) return null;
                if (i == 0) first = name;
                uint dims = br.ReadUInt32();
                if (dims == 0 || dims > 4) return null;
                for (uint d = 0; d < dims; d++)
                {
                    ulong n = br.ReadUInt64();
                    if (n == 0 || n > (1UL << 40)) return null;
                }
                uint type = br.ReadUInt32();
                if (type > 255) return null;
                ulong off = br.ReadUInt64();
                if (off % align != 0 || (long)off < 0 || (long)off >= fileSize) return null;
                if (strict && (i == 0 ? off != 0 : (long)off <= prev)) return null;
                prev = (long)off;
                list.Add(new KeyValuePair<long, string>((long)off, name));
            }
            long end = baseOffset + s.Position;
            long dataStart = (end + align - 1) / align * align;
            list.Sort(delegate (KeyValuePair<long, string> a, KeyValuePair<long, string> b) { return a.Key.CompareTo(b.Key); });
            if (list.Count > 0 && dataStart + list[list.Count - 1].Key > fileSize) return null;
            GgufTensors t = new GgufTensors();
            t.InfoStart = start;
            t.FirstName = first;
            t.Count = list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                string name = list[i].Value;
                long size = (i + 1 < list.Count ? list[i + 1].Key : fileSize - dataStart) - list[i].Key;
                foreach (string h in HostTensors)
                    if (name.StartsWith(h, StringComparison.Ordinal))
                    {
                        t.OffGpu += size;
                        if (h == "per_layer_token_embd." && size > (4L << 30)) t.Lazy += size;
                    }
            }
            return t;
        }

        public static string FirstTensorName(BinaryReader br, Stream s)
        {
            ulong len = br.ReadUInt64();
            if (len == 0 || len > 256 || (long)len > s.Length - s.Position) return null;
            return Encoding.ASCII.GetString(br.ReadBytes((int)len));
        }

        static string SkipString(BinaryReader br, Stream s, int keep)
        {
            ulong len = br.ReadUInt64();
            if (len > (ulong)MaxString) throw new InvalidDataException("corrupt string length");
            if ((long)len > s.Length - s.Position) throw new EndOfStreamException();
            if ((long)len <= keep) return Encoding.UTF8.GetString(br.ReadBytes((int)len));
            s.Seek((long)len, SeekOrigin.Current);
            return null;
        }

        static void SkipValue(BinaryReader br, Stream s, uint type, int depth)
        {
            if (depth > 4) throw new InvalidDataException("arrays nested too deeply");
            if (type == 8) { SkipString(br, s, 0); return; }
            if (type == 9)
            {
                uint et = br.ReadUInt32();
                ulong n = br.ReadUInt64();
                if (n > (ulong)MaxArray) throw new InvalidDataException("corrupt array length");
                int size = FixedSize(et);
                if (size > 0)
                {
                    long skip = (long)n * size;
                    if (skip > s.Length - s.Position) throw new EndOfStreamException();
                    s.Seek(skip, SeekOrigin.Current);
                    return;
                }
                for (ulong i = 0; i < n; i++) SkipValue(br, s, et, depth + 1);
                return;
            }
            int fixedSize = FixedSize(type);
            if (fixedSize == 0) throw new InvalidDataException("unknown GGUF value type " + type);
            if (fixedSize > s.Length - s.Position) throw new EndOfStreamException();
            s.Seek(fixedSize, SeekOrigin.Current);
        }

        public static GgufShape ReadShape(byte[] data)
        {
            GgufShape g = new GgufShape();
            if (data == null || data.Length < 24) return g;
            Dictionary<string, object> kv = new Dictionary<string, object>();
            string arch = null;
            bool perLayer = false;
            long vocab = 0;
            try
            {
                using (MemoryStream ms = new MemoryStream(data, false))
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                {
                    if (br.ReadUInt32() != Magic) return g;
                    uint version = br.ReadUInt32();
                    if (version < 2 || version > 3) return g;
                    br.ReadUInt64();
                    ulong count = br.ReadUInt64();
                    if (count > 100000) return g;
                    for (ulong i = 0; i < count; i++)
                    {
                        ulong klen = br.ReadUInt64();
                        if (klen > 4096 || klen > (ulong)(ms.Length - ms.Position)) break;
                        string key = Encoding.UTF8.GetString(br.ReadBytes((int)klen));
                        if (arch != null && key.StartsWith(arch + ".", StringComparison.Ordinal) && (key.EndsWith(".embedding_length_per_layer_input", StringComparison.Ordinal) || key.StartsWith(arch + ".ple.", StringComparison.Ordinal))) perLayer = true;
                        uint type = br.ReadUInt32();
                        if (arch != null && key.StartsWith("tokenizer.", StringComparison.Ordinal))
                        {
                            g.Whole = true;
                            if (type == 9) { br.ReadUInt32(); vocab = (long)Math.Min(1UL << 24, br.ReadUInt64()); break; }
                        }
                        bool want = key == "general.architecture" || key == "general.parameter_count" || (arch != null && key.StartsWith(arch + ".", StringComparison.Ordinal));
                        object v = ShapeValue(br, ms, type, want);
                        if (want && v != null) kv[key] = v;
                        if (key == "general.architecture") arch = v as string;
                    }
                }
            }
            catch (IOException) { }
            catch (InvalidDataException) { }
            catch (ArgumentException) { }
            catch (OverflowException) { }
            if (string.IsNullOrEmpty(arch)) return g;
            g.Architecture = arch;
            g.PerLayer = perLayer;
            string a = arch + ".";
            g.Params = (long)ShapeNum(kv, "general.parameter_count");
            g.Vocab = vocab;
            g.PerLayerDim = (int)ShapeNum(kv, a + "embedding_length_per_layer_input");
            g.Layers = (int)ShapeNum(kv, a + "block_count");
            g.Context = (int)ShapeNum(kv, a + "context_length");
            g.Embed = (int)ShapeNum(kv, a + "embedding_length");
            g.KeyLength = (int)ShapeNum(kv, a + "attention.key_length");
            g.ValueLength = (int)ShapeNum(kv, a + "attention.value_length");
            g.Window = (int)ShapeNum(kv, a + "attention.sliding_window");
            g.Interval = (int)ShapeNum(kv, a + "full_attention_interval");
            g.LoraRank = (int)ShapeNum(kv, a + "attention.kv_lora_rank");
            g.RopeDims = (int)ShapeNum(kv, a + "rope.dimension_count");
            g.KeyLengthSwa = (int)ShapeNum(kv, a + "attention.key_length_swa");
            g.ValueLengthSwa = (int)ShapeNum(kv, a + "attention.value_length_swa");
            g.SharedKv = (int)ShapeNum(kv, a + "attention.shared_kv_layers");
            object rec;
            if (kv.TryGetValue(a + "attention.recurrent_layers", out rec) && rec is int[]) g.RecurrentLayers = (int[])rec;
            object heads, headsKv, pattern;
            if (kv.TryGetValue(a + "attention.head_count", out heads)) g.Heads = heads is int[] ? Max((int[])heads) : (int)ShapeNum(kv, a + "attention.head_count");
            if (kv.TryGetValue(a + "attention.head_count_kv", out headsKv))
            {
                if (headsKv is int[]) g.HeadKvLayers = (int[])headsKv;
                else g.HeadKv = (int)ShapeNum(kv, a + "attention.head_count_kv");
            }
            if (kv.TryGetValue(a + "attention.sliding_window_pattern", out pattern))
            {
                if (pattern is int[]) g.SwaLayers = (int[])pattern;
                else g.SwaPeriod = (int)ShapeNum(kv, a + "attention.sliding_window_pattern");
            }
            return g;
        }

        static int Max(int[] a)
        {
            int m = 0;
            foreach (int x in a) if (x > m) m = x;
            return m;
        }

        static double ShapeNum(Dictionary<string, object> kv, string k)
        {
            object v;
            if (!kv.TryGetValue(k, out v) || !(v is double)) return 0;
            double d = (double)v;
            return double.IsNaN(d) || d < 0 || d > 1e15 ? 0 : d;
        }

        static object ShapeValue(BinaryReader br, MemoryStream ms, uint type, bool want)
        {
            if (type == 8)
            {
                ulong len = br.ReadUInt64();
                if (len > (ulong)(ms.Length - ms.Position)) throw new EndOfStreamException();
                if (want && len <= 256) return Encoding.UTF8.GetString(br.ReadBytes((int)len));
                ms.Seek((long)len, SeekOrigin.Current);
                return null;
            }
            if (type == 9)
            {
                uint et = br.ReadUInt32();
                ulong n = br.ReadUInt64();
                int size = FixedSize(et);
                if (size > 0)
                {
                    if ((double)n * size > ms.Length - ms.Position) throw new EndOfStreamException();
                    if (want && n <= 4096 && et != 6 && et != 12)
                    {
                        int[] arr = new int[(int)n];
                        for (int i = 0; i < arr.Length; i++) arr[i] = (int)Math.Max(-1, Math.Min(int.MaxValue, Scalar(br, et)));
                        return arr;
                    }
                    ms.Seek((long)n * size, SeekOrigin.Current);
                    return null;
                }
                if (et != 8 || n > (ulong)(ms.Length - ms.Position)) throw new EndOfStreamException();
                for (ulong i = 0; i < n; i++)
                {
                    ulong len = br.ReadUInt64();
                    if (len > (ulong)(ms.Length - ms.Position)) throw new EndOfStreamException();
                    ms.Seek((long)len, SeekOrigin.Current);
                }
                return null;
            }
            if (FixedSize(type) == 0) throw new InvalidDataException("unknown type");
            double d = Scalar(br, type);
            return want ? (object)d : null;
        }

        static double Scalar(BinaryReader br, uint type)
        {
            switch (type)
            {
                case 0: return br.ReadByte();
                case 1: return br.ReadSByte();
                case 2: return br.ReadUInt16();
                case 3: return br.ReadInt16();
                case 4: return br.ReadUInt32();
                case 5: return br.ReadInt32();
                case 6: return br.ReadSingle();
                case 7: return br.ReadByte() != 0 ? 1 : 0;
                case 10: return br.ReadUInt64();
                case 11: return br.ReadInt64();
                case 12: return br.ReadDouble();
            }
            throw new InvalidDataException("unknown type");
        }

        static string Str(Dictionary<string, object> kv, string k) { object v; return kv.TryGetValue(k, out v) ? v as string ?? "" : ""; }

        static double Num(Dictionary<string, object> kv, string k, double def)
        {
            object v;
            if (!kv.TryGetValue(k, out v) || v == null) return def;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return def; }
        }

        static string ReadString(BinaryReader br, FileStream fs, int keep)
        {
            ulong len = br.ReadUInt64();
            if (len > (ulong)MaxString || (long)len > fs.Length - fs.Position) throw new InvalidDataException("corrupt string length");
            if ((long)len <= keep) return Encoding.UTF8.GetString(br.ReadBytes((int)len));
            fs.Seek((long)len, SeekOrigin.Current);
            return null;
        }

        static object ReadValue(BinaryReader br, FileStream fs, uint type, bool want, int keepString)
        {
            return ReadValue(br, fs, type, want, keepString, 0);
        }

        static object ReadValue(BinaryReader br, FileStream fs, uint type, bool want, int keepString, int depth)
        {
            if (depth > 4) throw new InvalidDataException("arrays nested too deeply");
            switch (type)
            {
                case 0: return (double)br.ReadByte();
                case 1: return (double)br.ReadSByte();
                case 2: return (double)br.ReadUInt16();
                case 3: return (double)br.ReadInt16();
                case 4: return (double)br.ReadUInt32();
                case 5: return (double)br.ReadInt32();
                case 6: return (double)br.ReadSingle();
                case 7: return br.ReadByte() != 0;
                case 8: return ReadString(br, fs, want ? keepString : 0);
                case 9:
                    {
                        uint et = br.ReadUInt32();
                        ulong n = br.ReadUInt64();
                        if (n > (ulong)MaxArray) throw new InvalidDataException("corrupt array length");
                        int size = FixedSize(et);
                        if (size > 0)
                        {
                            long skip = (long)n * size;
                            if (skip > fs.Length - fs.Position) throw new InvalidDataException("corrupt array");
                            fs.Seek(skip, SeekOrigin.Current);
                            return null;
                        }
                        for (ulong i = 0; i < n; i++) ReadValue(br, fs, et, false, 0, depth + 1);
                        return null;
                    }
                case 10: return (double)br.ReadUInt64();
                case 11: return (double)br.ReadInt64();
                case 12: return br.ReadDouble();
            }
            throw new InvalidDataException("unknown GGUF value type " + type);
        }

        static int FixedSize(uint t)
        {
            switch (t)
            {
                case 0: case 1: case 7: return 1;
                case 2: case 3: return 2;
                case 4: case 5: case 6: return 4;
                case 10: case 11: case 12: return 8;
            }
            return 0;
        }

        static readonly string[] FileTypes = {
            "F32", "F16", "Q4_0", "Q4_1", "Q4_1_F16", "", "", "Q8_0", "Q5_0", "Q5_1", "Q2_K", "Q3_K_S", "Q3_K_M", "Q3_K_L",
            "Q4_K_S", "Q4_K_M", "Q5_K_S", "Q5_K_M", "Q6_K", "IQ2_XXS", "IQ2_XS", "Q2_K_S", "IQ3_XS", "IQ3_XXS", "IQ1_S",
            "IQ4_NL", "IQ3_S", "IQ3_M", "IQ2_S", "IQ2_M", "IQ4_XS", "IQ1_M", "BF16", "", "", "", "TQ1_0", "TQ2_0", "MXFP4" };

        public static readonly Regex QuantInName = new Regex(@"(?<![A-Za-z0-9])(I?Q\d(?:_[A-Z0-9]+)*|BF16|F16|F32|MXFP4|UD-[A-Z0-9_]+)(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool Helper(string path, long size)
        {
            string p = (path ?? "").Replace('\\', '/');
            string fn = p.Substring(p.LastIndexOf('/') + 1).ToLowerInvariant();
            if (fn.StartsWith("mtp-") || fn.StartsWith("mtp_") || fn.StartsWith("ggml-vocab") || fn.IndexOf("imatrix", StringComparison.Ordinal) >= 0) return true;
            foreach (string seg in p.Split('/'))
                if (seg.Equals("mtp", StringComparison.OrdinalIgnoreCase)) return true;
            return size > 0 && size < 50L * 1024 * 1024;
        }

        public static string QuantName(GgufInfo g, string fileName)
        {
            Match m = QuantInName.Match(Path.GetFileNameWithoutExtension(fileName ?? ""));
            if (m.Success) return m.Groups[1].Value.ToUpperInvariant();
            if (g != null && g.FileType >= 0 && g.FileType < FileTypes.Length && FileTypes[g.FileType].Length > 0) return FileTypes[g.FileType];
            return "";
        }
    }

    class LocalModel
    {
        public string Path = "", FileName = "", Folder = "", Publisher = "", Repo = "";
        public string DisplayName = "", Name = "", Quant = "", ParamsText = "", Architecture = "", SourceLabel = "";
        public long Bytes, TotalBytes, OffGpu, Lazy, ProjectorBytes, PartOffGpu, PartLazy;
        public int TrainContext, PartIndex, PartCount;
        public bool IsProjector, Thinking, NativeEffort, CanStopThinking, ToolTemplate, OwnDownload, Helper, Incomplete;
        public string ProjectorPath, Error;
        public List<string> EffortNames;
        public double? Temp, TopP, MinP;
        public int? TopK;
        public DateTime Modified;
    }

    static class ModelLibrary
    {
        static readonly object gate = new object();
        static List<LocalModel> cache;
        static DateTime cacheWhen;
        static readonly Dictionary<string, KeyValuePair<long, LocalModel>> parsed = new Dictionary<string, KeyValuePair<long, LocalModel>>(StringComparer.OrdinalIgnoreCase);
        static readonly Regex Part = new Regex(@"-(\d{5})-of-(\d{5})\.gguf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string DefaultRoot { get { return System.IO.Path.Combine(Program.DataDir ?? System.IO.Path.GetTempPath(), "models"); } }

        static string customRoot;
        static readonly List<string> oldRoots = new List<string>();

        public static string OwnRoot
        {
            get
            {
                string c = customRoot;
                return string.IsNullOrEmpty(c) ? DefaultRoot : c;
            }
        }

        public static bool CustomFolder { get { return !string.IsNullOrEmpty(customRoot); } }

        public static void Apply(Settings st)
        {
            EngineUpdates.Enabled = st.UpdateCheck;
            lock (gate)
            {
                customRoot = string.IsNullOrEmpty(st.ModelsFolder) ? null : st.ModelsFolder;
                oldRoots.Clear();
                foreach (string o in (st.ModelsOldFolders ?? "").Split('|'))
                    if (o.Trim().Length > 0) oldRoots.Add(o.Trim());
                cache = null;
            }
        }

        public static List<string> OwnRoots()
        {
            List<string> l = new List<string>();
            List<string> olds;
            lock (gate) olds = new List<string>(oldRoots);
            foreach (string r in new string[] { OwnRoot, DefaultRoot })
                if (!l.Exists(delegate (string x) { return string.Equals(x, r, StringComparison.OrdinalIgnoreCase); })) l.Add(r);
            foreach (string r in olds)
                if (!l.Exists(delegate (string x) { return string.Equals(x, r, StringComparison.OrdinalIgnoreCase); })) l.Add(r);
            return l;
        }

        public static string CheckFolder(string folder)
        {
            string full;
            try { full = System.IO.Path.GetFullPath(folder ?? ""); } catch { return "That is not a valid folder."; }
            if (full.TrimEnd('\\', '/').Length <= 2 || System.IO.Path.GetPathRoot(full).TrimEnd('\\', '/') == full.TrimEnd('\\', '/')) return "Pick a folder, not a whole drive.";
            string blocked = AgentPaths.WriteBlocked(full);
            if (blocked != null) return "Windows and program folders can\u2019t hold models. Pick a folder of your own.";
            string shell = ShellFolder(full);
            if (shell != null) return "Pick a folder of its own for models, for example a new folder inside " + shell + ", not " + shell + " itself.";
            foreach (KeyValuePair<string, string> other in OtherAppRoots())
                if (SameOrUnder(full, other.Key) || SameOrUnder(other.Key, full))
                    return "That folder holds " + other.Value + "'s models. Mingent finds them by itself; pick another folder for the models it downloads.";
            try
            {
                Directory.CreateDirectory(full);
                string probe = System.IO.Path.Combine(full, ".mingent-write-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
            }
            catch (Exception ex) { return "Mingent can\u2019t write to that folder (" + ex.Message + ")."; }
            return null;
        }

        static bool SameOrUnder(string path, string root)
        {
            try
            {
                string p = System.IO.Path.GetFullPath(path).TrimEnd('\\', '/'), r = System.IO.Path.GetFullPath(root).TrimEnd('\\', '/');
                return string.Equals(p, r, StringComparison.OrdinalIgnoreCase) || p.StartsWith(r + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        static string ShellFolder(string full)
        {
            Environment.SpecialFolder[] special = { Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.Desktop,
                Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos,
                Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData };
            foreach (Environment.SpecialFolder f in special)
            {
                string p = "";
                try { p = Environment.GetFolderPath(f); } catch { }
                if (p.Length == 0) continue;
                if (SameOrUnder(p, full))
                {
                    if (SameOrUnder(full, p)) return System.IO.Path.GetFileName(p.TrimEnd('\\', '/'));
                    return System.IO.Path.GetFileName(full.TrimEnd('\\', '/'));
                }
                if (f == Environment.SpecialFolder.UserProfile)
                {
                    string downloads = System.IO.Path.Combine(p, "Downloads");
                    if (SameOrUnder(downloads, full)) return SameOrUnder(full, downloads) ? "Downloads" : System.IO.Path.GetFileName(full.TrimEnd('\\', '/'));
                }
            }
            if (!string.IsNullOrEmpty(Program.DataDir) && SameOrUnder(Program.DataDir, full) && !SameOrUnder(full, Program.DataDir))
                return System.IO.Path.GetFileName(full.TrimEnd('\\', '/'));
            return null;
        }

        static List<KeyValuePair<string, string>> OtherAppRoots()
        {
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>();
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (string.IsNullOrEmpty(home)) return l;
                l.Add(new KeyValuePair<string, string>(System.IO.Path.Combine(home, ".lmstudio"), "LM Studio"));
                l.Add(new KeyValuePair<string, string>(System.IO.Path.Combine(System.IO.Path.Combine(home, ".cache"), "lm-studio"), "LM Studio"));
                l.Add(new KeyValuePair<string, string>(System.IO.Path.Combine(System.IO.Path.Combine(home, ".cache"), "huggingface"), "the Hugging Face cache"));
            }
            catch { }
            return l;
        }

        public static string LocalPathFor(string repoId, HubVariant v, List<LocalModel> have)
        {
            if (v == null || v.Files.Count == 0) return null;
            string first = System.IO.Path.GetFileName(v.Files[0].Path);
            foreach (LocalModel m in have)
                if (string.Equals(m.FileName, first, StringComparison.OrdinalIgnoreCase) && m.TotalBytes == v.TotalBytes) return m.Path;
            return null;
        }

        static readonly Dictionary<string, KeyValuePair<long, GgufShape>> shapeCache = new Dictionary<string, KeyValuePair<long, GgufShape>>(StringComparer.OrdinalIgnoreCase);

        public static GgufShape ShapeOf(string path)
        {
            long stamp = 0;
            try { FileInfo fi = new FileInfo(path); stamp = fi.Length ^ fi.LastWriteTimeUtc.Ticks; } catch { }
            lock (shapeCache)
            {
                KeyValuePair<long, GgufShape> hit;
                if (stamp != 0 && shapeCache.TryGetValue(path, out hit) && hit.Key == stamp) return hit.Value;
            }
            GgufShape found = ReadShapeOf(path);
            if (stamp != 0) lock (shapeCache) shapeCache[path] = new KeyValuePair<long, GgufShape>(stamp, found);
            return found;
        }

        static GgufShape ReadShapeOf(string path)
        {
            byte[] head;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                int n = (int)Math.Min(fs.Length, 1 << 20), got = 0, r;
                head = new byte[n];
                while (got < n && (r = fs.Read(head, got, n - got)) > 0) got += r;
                if (got < n) Array.Resize(ref head, got);
            }
            GgufShape g = Gguf.ReadShape(head);
            return g.Known ? g : null;
        }

        public static List<KeyValuePair<string, string>> Roots()
        {
            List<KeyValuePair<string, string>> roots = new List<KeyValuePair<string, string>>();
            foreach (string own in OwnRoots()) roots.Add(new KeyValuePair<string, string>(own, "Mingent"));
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string lmDefault = System.IO.Path.Combine(System.IO.Path.Combine(home, ".lmstudio"), "models");
            try
            {
                string settings = System.IO.Path.Combine(System.IO.Path.Combine(home, ".lmstudio"), "settings.json");
                if (File.Exists(settings) && new FileInfo(settings).Length < 4 * 1024 * 1024)
                {
                    object o = Json.TryParse(File.ReadAllText(settings));
                    string dl = Json.Str(o, "downloadsFolder");
                    if (!string.IsNullOrEmpty(dl) && Directory.Exists(dl)) roots.Add(new KeyValuePair<string, string>(dl, "LM Studio"));
                }
            }
            catch { }
            roots.Add(new KeyValuePair<string, string>(lmDefault, "LM Studio"));
            roots.Add(new KeyValuePair<string, string>(System.IO.Path.Combine(System.IO.Path.Combine(System.IO.Path.Combine(home, ".cache"), "lm-studio"), "models"), "LM Studio"));
            roots.Add(new KeyValuePair<string, string>(System.IO.Path.Combine(System.IO.Path.Combine(System.IO.Path.Combine(home, ".cache"), "huggingface"), "hub"), "Hugging Face cache"));
            List<KeyValuePair<string, string>> unique = new List<KeyValuePair<string, string>>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> r in roots)
            {
                string full;
                try { full = System.IO.Path.GetFullPath(r.Key).TrimEnd('\\', '/'); } catch { continue; }
                if (seen.Add(full)) unique.Add(new KeyValuePair<string, string>(full, r.Value));
            }
            return unique;
        }

        public static List<LocalModel> Latest()
        {
            lock (gate) if (cache != null) return new List<LocalModel>(cache);
            return Scan(false);
        }

        public static List<LocalModel> Scan(bool force)
        {
            lock (gate)
            {
                if (!force && cache != null && (DateTime.UtcNow - cacheWhen).TotalSeconds < 20) return new List<LocalModel>(cache);
            }
            List<LocalModel> found = new List<LocalModel>();
            HashSet<string> seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> root in Roots())
            {
                if (!Directory.Exists(root.Key)) continue;
                List<string> files = new List<string>();
                Walk(root.Key, 0, files);
                foreach (string f in files)
                {
                    string real = f;
                    try { real = System.IO.Path.GetFullPath(f); } catch { }
                    if (!seenFiles.Add(real)) continue;
                    LocalModel m = Describe(real, root.Key, root.Value);
                    if (m != null) found.Add(m);
                }
            }
            Dictionary<string, List<LocalModel>> byFolder = new Dictionary<string, List<LocalModel>>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalModel m in found)
            {
                List<LocalModel> l;
                if (!byFolder.TryGetValue(m.Folder, out l)) { l = new List<LocalModel>(); byFolder[m.Folder] = l; }
                l.Add(m);
            }
            foreach (List<LocalModel> group in byFolder.Values)
            {
                LocalModel proj = null;
                foreach (LocalModel m in group) if (m.IsProjector && (proj == null || m.FileName.IndexOf("f16", StringComparison.OrdinalIgnoreCase) >= 0)) proj = m;
                foreach (LocalModel m in group)
                {
                    if (m.IsProjector || m.Helper) continue;
                    m.ProjectorPath = proj != null ? proj.Path : null;
                    m.ProjectorBytes = proj != null ? proj.Bytes : 0;
                    if (m.Incomplete)
                    {
                        m.Incomplete = false;
                        if (m.Error != null && m.Error.StartsWith("incomplete", StringComparison.Ordinal)) m.Error = null;
                    }
                    if (m.PartCount > 1 && m.PartIndex == 1)
                    {
                        long total = 0, off = 0, lazy = 0;
                        HashSet<int> parts = new HashSet<int>();
                        foreach (LocalModel o in group)
                            if (o.PartCount == m.PartCount && Part.Replace(o.FileName, "") == Part.Replace(m.FileName, "") && parts.Add(o.PartIndex))
                            {
                                total += o.Bytes;
                                off += o.PartOffGpu;
                                lazy += o.PartLazy;
                            }
                        m.TotalBytes = total;
                        m.OffGpu = off;
                        m.Lazy = lazy;
                        if (parts.Count < m.PartCount)
                        {
                            m.Incomplete = true;
                            m.Error = "incomplete: " + parts.Count + " of " + m.PartCount + " parts";
                        }
                    }
                }
            }
            Dictionary<string, int> same = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalModel m in found)
            {
                if (m.IsProjector || m.Helper || m.PartIndex > 1) continue;
                int n;
                same.TryGetValue(m.Name, out n);
                same[m.Name] = n + 1;
            }
            foreach (LocalModel m in found)
            {
                int n;
                m.DisplayName = same.TryGetValue(m.Name, out n) && n > 1 && m.Quant.Length > 0 ? m.Name + " " + m.Quant : m.Name;
            }
            found.Sort(delegate (LocalModel a, LocalModel b) { return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase); });
            lock (gate) { cache = found; cacheWhen = DateTime.UtcNow; }
            return new List<LocalModel>(found);
        }

        static void Walk(string dir, int depth, List<string> files)
        {
            if (depth > 6 || files.Count > 4000) return;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.gguf")) files.Add(f);
                foreach (string d in Directory.GetDirectories(dir))
                {
                    string name = System.IO.Path.GetFileName(d);
                    if (name.StartsWith(".") || name == "blobs") continue;
                    try { if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0 && depth > 3) continue; } catch { continue; }
                    Walk(d, depth + 1, files);
                }
            }
            catch { }
        }

        static LocalModel Describe(string path, string root, string source)
        {
            FileInfo fi;
            long length;
            try
            {
                fi = new FileInfo(path);
                if (!fi.Exists) return null;
                length = fi.Length;
                if ((fi.Attributes & FileAttributes.ReparsePoint) != 0)
                    using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) length = s.Length;
                if (length < 1024) return null;
            }
            catch { return null; }
            long stamp = length ^ fi.LastWriteTimeUtc.Ticks;
            lock (gate)
            {
                KeyValuePair<long, LocalModel> hit;
                if (parsed.TryGetValue(path, out hit) && hit.Key == stamp) return hit.Value;
            }
            LocalModel m = new LocalModel();
            m.Path = path;
            m.FileName = fi.Name;
            m.Folder = fi.DirectoryName ?? "";
            m.Bytes = m.TotalBytes = length;
            m.Modified = fi.LastWriteTimeUtc;
            m.SourceLabel = source;
            m.OwnDownload = source == "Mingent";
            string rel = path.Length > root.Length ? path.Substring(root.Length).TrimStart('\\', '/') : fi.Name;
            string[] segs = rel.Split('\\', '/');
            if (source == "Hugging Face cache" && segs.Length > 0 && segs[0].StartsWith("models--"))
            {
                string[] pr = segs[0].Substring(8).Split(new string[] { "--" }, StringSplitOptions.None);
                if (pr.Length >= 2) { m.Publisher = pr[0]; m.Repo = pr[1]; }
            }
            else if (segs.Length >= 3) { m.Publisher = segs[0]; m.Repo = segs[1]; }
            else if (segs.Length == 2) m.Repo = segs[0];
            Match pm = Part.Match(fi.Name);
            if (pm.Success)
            {
                m.PartIndex = int.Parse(pm.Groups[1].Value, CultureInfo.InvariantCulture);
                m.PartCount = int.Parse(pm.Groups[2].Value, CultureInfo.InvariantCulture);
            }
            string err;
            GgufInfo g = m.PartIndex > 1 ? null : Gguf.Read(path, out err);
            GgufTensors tensors = Gguf.Tensors(path);
            if (tensors != null)
            {
                m.OffGpu = m.PartOffGpu = tensors.OffGpu;
                m.Lazy = m.PartLazy = tensors.Lazy;
            }
            if (m.PartIndex <= 1 && g == null) m.Error = "unreadable";
            bool proj = ModelTraits.IsProjectorName(fi.Name) || (g != null && (g.Type == "mmproj" || g.Architecture == "clip"));
            m.IsProjector = proj;
            m.Helper = !proj && (Gguf.Helper(rel, length) || (g != null && !string.IsNullOrEmpty(g.Type) && g.Type != "model"));
            if (g != null)
            {
                m.Architecture = g.Architecture;
                m.TrainContext = g.ContextLength;
                m.Quant = Gguf.QuantName(g, fi.Name);
                m.ParamsText = g.SizeLabel;
                if (string.IsNullOrEmpty(m.ParamsText) && g.ParameterCount > 0) m.ParamsText = FormatParams(g.ParameterCount);
                ModelTraits.FromTemplate(g.ChatTemplate, out m.ToolTemplate, out m.Thinking, out m.NativeEffort);
                m.CanStopThinking = ModelTraits.CanStopThinking(g.ChatTemplate);
                m.EffortNames = m.NativeEffort ? ModelTraits.EffortNames(g.ChatTemplate) : null;
                m.Temp = g.Temp; m.TopP = g.TopP; m.MinP = g.MinP; m.TopK = g.TopK;
                string nm = !string.IsNullOrEmpty(g.Name) ? g.Name : null;
                m.Name = nm ?? CleanName(fi.Name);
            }
            else m.Name = CleanName(fi.Name);
            if (string.IsNullOrEmpty(m.Quant)) m.Quant = Gguf.QuantName(null, fi.Name);
            m.DisplayName = m.Name = ModelNames.Of(m.Name, m.Quant);
            lock (gate) parsed[path] = new KeyValuePair<long, LocalModel>(stamp, m);
            return m;
        }

        static string CleanName(string file)
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(file);
            n = Part.Replace(n + ".gguf", "").Replace(".gguf", "");
            return n.Trim();
        }

        static string FormatParams(long n)
        {
            if (n >= 1000000000) return (n / 1e9).ToString(n >= 10000000000 ? "0" : "0.#", CultureInfo.InvariantCulture) + "B";
            if (n >= 1000000) return (n / 1e6).ToString("0", CultureInfo.InvariantCulture) + "M";
            return n.ToString(CultureInfo.InvariantCulture);
        }

        public static void Forget() { lock (gate) cache = null; }

        public static bool DeleteOwn(LocalModel m, out string error)
        {
            error = null;
            if (!m.OwnDownload) { error = "Only models downloaded by Mingent can be deleted here."; return false; }
            try
            {
                string full = System.IO.Path.GetFullPath(m.Path);
                string root = null;
                foreach (string own in OwnRoots())
                {
                    string r = System.IO.Path.GetFullPath(own).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
                    if (full.StartsWith(r, StringComparison.OrdinalIgnoreCase)) { root = r; break; }
                }
                if (root == null) { error = "That file is outside Mingent\u2019s model folders."; return false; }
                List<string> victims = new List<string>();
                if (m.PartCount > 1)
                {
                    foreach (string f in Directory.GetFiles(m.Folder, "*.gguf"))
                        if (Part.Replace(System.IO.Path.GetFileName(f), "") == Part.Replace(m.FileName, "")) victims.Add(f);
                }
                else victims.Add(full);
                foreach (string v in victims) if (!RecycleBin.Send(v)) File.Delete(v);
                lock (gate) cache = null;
                string proj = m.ProjectorPath != null ? System.IO.Path.GetFullPath(m.ProjectorPath) : null;
                if (proj != null && proj.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(proj))
                {
                    bool used = false;
                    foreach (string f in Directory.GetFiles(m.Folder, "*.gguf"))
                    {
                        string ff = System.IO.Path.GetFullPath(f);
                        if (string.Equals(ff, proj, StringComparison.OrdinalIgnoreCase)) continue;
                        if (System.IO.Path.GetFileName(ff).IndexOf("mmproj", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        used = true;
                    }
                    if (!used && !RecycleBin.Send(proj)) File.Delete(proj);
                }
                try
                {
                    string folder = System.IO.Path.GetFullPath(m.Folder);
                    for (int up = 0; up < 2 && folder.StartsWith(root, StringComparison.OrdinalIgnoreCase) && folder.Length > root.Length && Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0; up++)
                    {
                        Directory.Delete(folder);
                        folder = System.IO.Path.GetDirectoryName(folder);
                    }
                }
                catch { }
                lock (gate) cache = null;
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
    }

    class GpuInfo
    {
        public string Name = "", Vendor = "";
        public long VramBytes;
        public string DriverVersion = "";
        public int NvidiaDriver;

        public bool Nvidia { get { return NvidiaDriver > 0 || (Name ?? "").IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0; } }

        public bool Integrated { get { return Hardware.LooksIntegrated(Name, VramBytes); } }
    }

    static class Hardware
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        static List<GpuInfo> gpus;
        static long ram = -1;

        public static void Use(List<GpuInfo> list, long ramBytes)
        {
            if (list != null)
            {
                list = new List<GpuInfo>(list);
                list.Sort(delegate (GpuInfo a, GpuInfo b) { return b.VramBytes.CompareTo(a.VramBytes); });
            }
            gpus = list;
            ram = ramBytes;
        }

        public static long RamBytes
        {
            get
            {
                if (ram >= 0) return ram;
                long v = 0;
                try { MEMORYSTATUSEX m = new MEMORYSTATUSEX(); if (GlobalMemoryStatusEx(m)) v = (long)m.ullTotalPhys; } catch { }
                ram = v;
                return v;
            }
        }

        public static List<GpuInfo> Gpus()
        {
            if (gpus != null) return gpus;
            List<GpuInfo> list = new List<GpuInfo>();
            try
            {
                using (RegistryKey cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls != null)
                        foreach (string sub in cls.GetSubKeyNames())
                        {
                            if (sub.Length != 4) continue;
                            try
                            {
                                using (RegistryKey k = cls.OpenSubKey(sub))
                                {
                                    if (k == null) continue;
                                    string desc = k.GetValue("DriverDesc") as string;
                                    if (string.IsNullOrEmpty(desc)) continue;
                                    GpuInfo g = new GpuInfo();
                                    g.Name = desc;
                                    g.Vendor = (k.GetValue("ProviderName") as string) ?? "";
                                    g.DriverVersion = (k.GetValue("DriverVersion") as string) ?? "";
                                    object q = k.GetValue("HardwareInformation.qwMemorySize");
                                    if (q is long) g.VramBytes = (long)q;
                                    else if (q is byte[] && ((byte[])q).Length >= 8) g.VramBytes = BitConverter.ToInt64((byte[])q, 0);
                                    if (g.VramBytes <= 0)
                                    {
                                        object d = k.GetValue("HardwareInformation.MemorySize");
                                        if (d is int) g.VramBytes = (uint)(int)d;
                                        else if (d is byte[] && ((byte[])d).Length >= 4) g.VramBytes = BitConverter.ToUInt32((byte[])d, 0);
                                    }
                                    if (desc.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 || g.Vendor.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0)
                                        g.NvidiaDriver = NvidiaVersion(g.DriverVersion);
                                    if (desc.IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) >= 0 || desc.IndexOf("Remote", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                    list.Add(g);
                                }
                            }
                            catch { }
                        }
                }
            }
            catch { }
            list.Sort(delegate (GpuInfo a, GpuInfo b) { return b.VramBytes.CompareTo(a.VramBytes); });
            gpus = list;
            return list;
        }

        static int NvidiaVersion(string winVer)
        {
            string[] p = (winVer ?? "").Split('.');
            if (p.Length < 4) return 0;
            string tail = p[2] + p[3];
            if (tail.Length < 5) return 0;
            tail = tail.Substring(tail.Length - 5);
            int v;
            return int.TryParse(tail, out v) ? v : 0;
        }

        public static GpuInfo BestGpu
        {
            get
            {
                GpuInfo first = null;
                foreach (GpuInfo g in Gpus())
                {
                    if (!g.Integrated) return g;
                    if (first == null) first = g;
                }
                return first;
            }
        }

        public static bool LooksIntegrated(string name, long vramBytes)
        {
            string n = Regex.Replace(name ?? "", @"\((TM|R|C)\)|\u2122|\u00AE", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            n = Regex.Replace(n, @"\s+", " ").Trim();
            if (n.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (Regex.IsMatch(n, @"\bIntel\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return !Regex.IsMatch(n, @"\bArc (Pro )?[AB]\d{2,3}M?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (Regex.IsMatch(n, @"\b(AMD|ATI|Radeon)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return Regex.IsMatch(n, @"\bRadeon ((RX )?Vega \d+ Graphics|R[2-7] Graphics|Graphics|\d{3,4}[MS]\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return vramBytes < (2L << 30);
        }

        public static List<GpuInfo> UsedBy(string backend)
        {
            List<GpuInfo> used = new List<GpuInfo>();
            if (backend == "cpu") return used;
            bool cuda = backend != null && backend.StartsWith("cuda", StringComparison.Ordinal);
            foreach (GpuInfo g in Gpus())
                if (cuda ? g.Nvidia : !g.Integrated) used.Add(g);
            if (cuda && used.Count > 1 && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES"))) used.RemoveRange(1, used.Count - 1);
            if (!cuda && used.Count == 0 && BestGpu != null) used.Add(BestGpu);
            return used;
        }

        public static string EngineBackend()
        {
            string backend = null, why;
            try { backend = Engine.Instance.InstalledBackend; } catch { }
            return backend ?? RecommendedBackend(out why);
        }

        public static List<GpuInfo> EngineGpus() { return UsedBy(EngineBackend()); }

        public static long TotalVram(List<GpuInfo> list)
        {
            long v = 0;
            foreach (GpuInfo g in list) v += Math.Max(0, g.VramBytes);
            return v;
        }

        public static string ShortName(string name)
        {
            string n = (name ?? "").Trim();
            foreach (string pre in new string[] { "NVIDIA GeForce ", "NVIDIA ", "AMD Radeon ", "Intel(R) " })
                if (n.StartsWith(pre, StringComparison.OrdinalIgnoreCase) && n.Length > pre.Length + 2) return n.Substring(pre.Length);
            return n;
        }

        public static string Names(List<GpuInfo> list, bool shortNames)
        {
            List<string> names = new List<string>();
            List<int> counts = new List<int>();
            foreach (GpuInfo g in list)
            {
                string n = shortNames ? ShortName(g.Name) : (g.Name ?? "").Trim();
                int at = names.IndexOf(n);
                if (at >= 0) counts[at]++;
                else { names.Add(n); counts.Add(1); }
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < names.Count; i++)
            {
                if (i > 0) sb.Append(" + ");
                if (counts[i] > 1) sb.Append(counts[i]).Append("\u00D7 ");
                sb.Append(names[i]);
            }
            return sb.ToString();
        }

        static bool OldNvidia(string name)
        {
            string n = (name ?? "").ToUpperInvariant();
            return Regex.IsMatch(n, @"\b(GTX?\s?(6\d\d|7\d\d|8\d\d|9\d\d|10\d\d)|GT\s?\d{3,4}|\d{3}MX\b|\d{3}M\b|MX\s?[123]\d\d|QUADRO\s?(M|P|K|GP|GV)\d|TESLA\s?[MPKV]\d|TITAN\s?(X|XP|V|BLACK|Z)\b|P10\d-\d{3})");
        }

        public static string RecommendedBackend(out string why)
        {
            GpuInfo g = BestGpu;
            if (g == null) { why = "No graphics card found. The CPU build works on any PC."; return "cpu"; }
            if (!g.Nvidia)
            {
                List<GpuInfo> vk = UsedBy("vulkan");
                why = Names(vk, vk.Count > 1) + ": the Vulkan build uses " + (vk.Count > 1 ? "them all." : "it.");
                return "vulkan";
            }
            List<GpuInfo> nv = UsedBy("cuda13");
            string names = Names(nv, nv.Count > 1);
            long vram = TotalVram(nv);
            if (vram > 0 && vram < 3584L * 1024 * 1024)
            {
                why = names + (nv.Count > 1 ? " have only " : " has only ") + ModelCatalog.Size(vram) + " of graphics memory, so models run faster on the processor with the CPU build.";
                return "cpu";
            }
            bool old = false;
            foreach (GpuInfo x in nv) if (OldNvidia(x.Name)) old = true;
            int drv = g.NvidiaDriver;
            if (!old && drv >= 58000)
            {
                why = names + " with driver " + (drv / 100) + "." + (drv % 100).ToString("00") + ": CUDA 13 is the fastest option.";
                return "cuda13";
            }
            if (!old && drv >= 55100)
            {
                why = names + ": CUDA 12. Update the NVIDIA driver to 580 or newer for CUDA 13.";
                return "cuda12";
            }
            string reason = old ? (nv.Count > 1 ? "one of them is an older NVIDIA card" : "an older NVIDIA card")
                          : drv > 0 ? "the NVIDIA driver is older than 551" : "the NVIDIA driver version is unknown";
            why = names + ": " + reason + ", so the Vulkan build is the safe choice.";
            return "vulkan";
        }
    }

    class HubRepo
    {
        public string Id = "", Author = "";
        public long Downloads, Likes, Weights;
        public DateTime Modified, Created;
        public bool Gated, Official, Verified, GoodSize, Vision, Thinking, TemplateKnown, Tools;
        public int Least;
        public string BaseModel = "", Pipeline = "", MadeBy = "";
        public double Trend, Score;
        public List<string> Tags = new List<string>();

        static readonly Regex SizeInName = new Regex(@"(?<![A-Za-z0-9.])(\d+(?:\.\d+)?)[Bb](?:-A(\d+(?:\.\d+)?)[Bb])?(?![A-Za-z])", RegexOptions.CultureInvariant);

        public string SizeText
        {
            get
            {
                Match m = SizeInName.Match(Id.IndexOf('/') >= 0 ? Id.Substring(Id.IndexOf('/') + 1) : Id);
                if (!m.Success) return null;
                double total;
                if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out total) || total <= 0 || total > 5000) return null;
                string t = m.Groups[1].Value + "B";
                return m.Groups[2].Success ? t + ", " + m.Groups[2].Value + "B active" : t;
            }
        }

        public string License
        {
            get
            {
                foreach (string t in Tags)
                    if (t.StartsWith("license:", StringComparison.OrdinalIgnoreCase) && t.Length > 8) return t.Substring(8);
                return null;
            }
        }

        public string TrustLabel
        {
            get
            {
                if (Official) return "Official";
                if (Verified) return "Trusted publisher";
                if (Downloads < 1000) return "Few downloads";
                return "";
            }
        }

        public string Name
        {
            get
            {
                string n = Id.IndexOf('/') >= 0 ? Id.Substring(Id.IndexOf('/') + 1) : Id;
                foreach (string suf in new string[] { "-GGUF", "_GGUF", ".GGUF", "-gguf", "_gguf", "-imat", "-i1" })
                    if (n.EndsWith(suf, StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - suf.Length);
                if (n.EndsWith("-GGUF", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 5);
                n = n.Replace('_', ' ').Replace('-', ' ').Trim();
                while (n.IndexOf("  ", StringComparison.Ordinal) >= 0) n = n.Replace("  ", " ");
                return n.Length > 0 ? n : Id;
            }
        }
    }

    static class ModelNames
    {
        static readonly HashSet<string> Trims = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "it", "instruct", "qat", "imat", "bf16", "fp16", "f16", "hf", "unquantized", "ud", "text" };

        public static string Plain(string name)
        {
            List<string> l = new List<string>();
            string[] w = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < w.Length; i++)
            {
                if (i > 0 && (Trims.Contains(w[i]) || Regex.IsMatch(w[i], "^i?q\\d$", RegexOptions.IgnoreCase))) { if (i + 1 < w.Length && w[i + 1] == "0") i++; continue; }
                l.Add(Cased(w[i]));
            }
            return l.Count == 0 ? name : string.Join(" ", l.ToArray());
        }

        static readonly string[] Marks = { "GPT", "OSS", "GLM", "LFM", "VL", "MoE", "OCR", "NVIDIA", "OpenAI", "DeepSeek", "SmolLM", "MiniCPM", "MiniMax", "InternLM", "EXAONE", "OLMo", "OLMoE", "QwQ", "ERNIE", "MiMo" };

        static string Cased(string s)
        {
            if (Regex.IsMatch(s, "^\\d+(\\.\\d+)?b$|^[a-uw-z]\\d+b?$")) return s.ToUpperInvariant();
            Match m = Regex.Match(s, "^([a-z]+)(\\d.*)?$");
            if (!m.Success || m.Groups[1].Value == "v") return s;
            foreach (string k in Marks) if (string.Equals(k, m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)) return k + m.Groups[2].Value;
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        public static string Of(string raw, string quant)
        {
            string n = raw.Substring(raw.LastIndexOf('/') + 1);
            if (!string.IsNullOrEmpty(quant)) n = Regex.Replace(n, @"(?<![A-Za-z0-9])" + Regex.Escape(quant).Replace("_", "[-_. ]") + @"(?![A-Za-z0-9])", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            n = n.Replace('_', ' ').Replace('-', ' ').Trim(' ', '.', ',');
            return n.Length == 0 ? raw : Plain(n);
        }
    }

    static class ModelTraits
    {
        public static void FromTemplate(string template, out bool tools, out bool thinking, out bool nativeEffort)
        {
            string t = template ?? "";
            nativeEffort = t.IndexOf("reasoning_effort", StringComparison.Ordinal) >= 0;
            thinking = nativeEffort || t.IndexOf("<think>", StringComparison.Ordinal) >= 0 || t.IndexOf("enable_thinking", StringComparison.Ordinal) >= 0 || t.IndexOf("reasoning_content", StringComparison.Ordinal) >= 0;
            tools = t.IndexOf("tools", StringComparison.Ordinal) >= 0;
        }

        public static bool CanStopThinking(string template)
        {
            return (template ?? "").IndexOf("enable_thinking", StringComparison.Ordinal) >= 0;
        }

        static readonly string[] EffortWords = { "none", "minimal", "low", "medium", "high", "xhigh", "max" };

        public static List<string> EffortNames(string template)
        {
            string t = template ?? "";
            if (t.IndexOf("reasoning_effort", StringComparison.Ordinal) < 0) return null;
            List<string> found = new List<string>();
            foreach (string w in EffortWords)
                if (t.IndexOf("'" + w + "'", StringComparison.Ordinal) >= 0 || t.IndexOf("\"" + w + "\"", StringComparison.Ordinal) >= 0) found.Add(w);
            int levels = 0;
            foreach (string w in found) if (w != "none") levels++;
            return levels >= 2 ? found : null;
        }

        public static bool IsProjectorName(string fileName)
        {
            return (fileName ?? "").IndexOf("mmproj", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    class HubFile
    {
        public string Path = "", Sha256 = "";
        public long Size;
    }

    class HubVariant
    {
        public string Quant = "", Label = "", Extra = "";
        public bool Main = true;

        public string Name { get { return Quant.Length == 0 ? Label : Extra.Length > 0 ? Quant + ", " + Extra : Quant; } }
        public List<HubFile> Files = new List<HubFile>();
        public HubFile Projector;
        public long TotalBytes, OffGpu, Lazy;

        public HubVariant Copy() { return (HubVariant)MemberwiseClone(); }
    }

    class HubPage
    {
        public List<HubVariant> Variants = new List<HubVariant>();
        public GgufShape Shape;
        public string Error;
        public DateTime When = DateTime.UtcNow;

        public bool Same(HubPage o)
        {
            if (o == null || o.Variants.Count != Variants.Count) return false;
            for (int i = 0; i < Variants.Count; i++)
            {
                HubVariant a = Variants[i], b = o.Variants[i];
                if (a.Label != b.Label || a.TotalBytes != b.TotalBytes || a.Files.Count != b.Files.Count || (a.Projector == null ? "" : a.Projector.Sha256) != (b.Projector == null ? "" : b.Projector.Sha256)) return false;
                for (int k = 0; k < a.Files.Count; k++) if (a.Files[k].Sha256 != b.Files[k].Sha256 || a.Files[k].Path != b.Files[k].Path) return false;
            }
            return true;
        }

        static object Flat(object o)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            foreach (System.Reflection.FieldInfo f in o.GetType().GetFields())
            {
                object v = f.GetValue(o);
                int[] row = v as int[];
                if (row != null) { List<object> l = new List<object>(); foreach (int x in row) l.Add(x); d[f.Name] = l; }
                else if (v is int || v is long || v is bool || v is string) d[f.Name] = v;
            }
            return d;
        }

        static T Back<T>(object o) where T : class, new()
        {
            if (!(o is Dictionary<string, object>)) return null;
            T made = new T();
            foreach (System.Reflection.FieldInfo f in typeof(T).GetFields())
            {
                if (Json.Get(o, f.Name) == null) continue;
                if (f.FieldType == typeof(int)) f.SetValue(made, Json.Int(o, f.Name));
                else if (f.FieldType == typeof(long)) f.SetValue(made, Json.Long(o, f.Name));
                else if (f.FieldType == typeof(bool)) f.SetValue(made, Json.Bool(o, f.Name));
                else if (f.FieldType == typeof(string)) f.SetValue(made, Json.Str(o, f.Name));
                else if (f.FieldType == typeof(int[])) f.SetValue(made, (Json.List(o, f.Name) ?? new List<object>()).ConvertAll(delegate(object x) { return Json.Int(x); }).ToArray());
            }
            return made;
        }

        static string File { get { return System.IO.Path.Combine(Program.DataDir ?? System.IO.Path.GetTempPath(), "Model pages.json"); } }

        public static void Keep(Dictionary<string, HubPage> pages)
        {
            List<KeyValuePair<string, HubPage>> l = new List<KeyValuePair<string, HubPage>>(pages);
            l.Sort(delegate(KeyValuePair<string, HubPage> a, KeyValuePair<string, HubPage> b) { return b.Value.When.CompareTo(a.Value.When); });
            if (l.Count > 60) l.RemoveRange(60, l.Count - 60);
            Dictionary<string, object> all = new Dictionary<string, object>();
            foreach (KeyValuePair<string, HubPage> p in l)
            {
                List<object> vs = new List<object>();
                foreach (HubVariant v in p.Value.Variants)
                {
                    Dictionary<string, object> d = (Dictionary<string, object>)Flat(v);
                    d["Files"] = v.Files.ConvertAll<object>(delegate(HubFile f) { return Flat(f); });
                    if (v.Projector != null) d["Projector"] = Flat(v.Projector);
                    vs.Add(d);
                }
                all[p.Key] = Json.O("when", p.Value.When.Ticks.ToString(CultureInfo.InvariantCulture), "shape", p.Value.Shape == null ? null : Flat(p.Value.Shape), "sizes", vs);
            }
            try
            {
                string tmp = File + ".tmp";
                System.IO.File.WriteAllText(tmp, Json.Write(all), new UTF8Encoding(false));
                if (System.IO.File.Exists(File)) System.IO.File.Replace(tmp, File, null, true); else System.IO.File.Move(tmp, File);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Recall(Dictionary<string, HubPage> pages)
        {
            object o = null;
            try { if (System.IO.File.Exists(File)) o = Json.TryParse(System.IO.File.ReadAllText(File)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Dictionary<string, object> all = o as Dictionary<string, object>;
            if (all == null) return;
            foreach (KeyValuePair<string, object> p in all)
            {
                HubPage page = new HubPage { Shape = Back<GgufShape>(Json.Get(p.Value, "shape")) };
                long at;
                if (long.TryParse(Json.Str(p.Value, "when"), NumberStyles.Integer, CultureInfo.InvariantCulture, out at)) page.When = new DateTime(at, DateTimeKind.Utc);
                foreach (object x in Json.List(p.Value, "sizes") ?? new List<object>())
                {
                    HubVariant v = Back<HubVariant>(x);
                    if (v == null) continue;
                    foreach (object f in Json.List(x, "Files") ?? new List<object>()) { HubFile one = Back<HubFile>(f); if (one != null) v.Files.Add(one); }
                    v.Projector = Back<HubFile>(Json.Get(x, "Projector"));
                    if (v.Files.Count > 0) page.Variants.Add(v);
                }
                if (page.Variants.Count > 0 && !pages.ContainsKey(p.Key)) pages[p.Key] = page;
            }
        }
    }

    static class Hub
    {
        public const string Host = "https://huggingface.co";

        static readonly HashSet<string> TrustedPublishers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "lmstudio-community", "ggml-org", "unsloth", "bartowski", "Qwen", "google", "microsoft", "meta-llama",
            "mistralai", "ibm-granite", "nvidia", "openai", "deepseek-ai", "allenai", "HuggingFaceTB", "LiquidAI", "zai-org",
            "moonshotai", "MiniMaxAI", "tencent", "baidu", "inclusionAI", "ByteDance-Seed", "stepfun-ai", "THUDM", "CohereLabs",
            "ServiceNow-AI", "NousResearch", "arcee-ai" };

        static readonly HashSet<string> ChatPipelines = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "text-generation", "image-text-to-text", "text2text-generation", "conversational", "any-to-any", "visual-question-answering", "video-text-to-text" };

        public static string Api = Host;

        static readonly HashSet<string> Labs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Qwen", "google", "meta-llama", "mistralai", "microsoft", "openai", "deepseek-ai", "ibm-granite", "nvidia", "zai-org", "THUDM",
            "moonshotai", "MiniMaxAI", "tencent", "baidu", "inclusionAI", "ByteDance-Seed", "stepfun-ai", "allenai", "HuggingFaceTB", "LiquidAI",
            "meta-models", "thinkingmachines", "openbmb",
            "CohereLabs", "ServiceNow-AI", "arcee-ai", "NousResearch", "swiss-ai", "internlm", "OpenGVLab", "LGAI-EXAONE", "upstage", "tiiuae",
            "XiaomiMiMo", "Alibaba-NLP", "Snowflake", "ai21labs", "apple" };

        static readonly string[] Preferred = { "unsloth", "", "lmstudio-community", "ggml-org", "bartowski" };

        static string Org(string id)
        {
            int i = (id ?? "").IndexOf('/');
            return i > 0 ? id.Substring(0, i) : "";
        }

        public static List<HubRepo> Parse(List<object> arr, int max)
        {
            List<HubRepo> list = new List<HubRepo>();
            foreach (object o in arr)
            {
                HubRepo h = new HubRepo();
                h.Id = Json.Str(o, "id") ?? Json.Str(o, "modelId") ?? "";
                if (h.Id.Length == 0 || Json.Bool(o, "private")) continue;
                h.Author = Json.Str(o, "author") ?? (h.Id.IndexOf('/') > 0 ? h.Id.Substring(0, h.Id.IndexOf('/')) : "");
                h.Downloads = Json.Long(o, "downloads");
                h.Trend = Json.Num(o, "trendingScore");
                if (double.IsNaN(h.Trend)) h.Trend = 0;
                h.Likes = Json.Long(o, "likes");
                object gated = Json.Get(o, "gated");
                h.Gated = (gated is bool && (bool)gated) || (gated is string && (string)gated != "false");
                h.Pipeline = Json.Str(o, "pipeline_tag") ?? "";
                if (h.Pipeline.Length > 0 && !ChatPipelines.Contains(h.Pipeline)) continue;
                DateTime dt;
                if (DateTime.TryParse(Json.Str(o, "lastModified") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out dt)) h.Modified = dt;
                if (DateTime.TryParse(Json.Str(o, "createdAt") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out dt)) h.Created = dt;
                List<object> tags = Json.List(o, "tags");
                if (tags != null)
                    foreach (object t in tags)
                    {
                        string s = t as string;
                        if (s == null) continue;
                        h.Tags.Add(s);
                        if (s.StartsWith("base_model:") && !s.StartsWith("base_model:quantized:") && !s.StartsWith("base_model:finetune:") && !s.StartsWith("base_model:adapter:") && !s.StartsWith("base_model:merge:"))
                            h.BaseModel = s.Substring(11);
                        else if (s.StartsWith("base_model:quantized:") && h.BaseModel.Length == 0) h.BaseModel = s.Substring(21);
                    }
                List<object> files = Json.List(o, "siblings");
                if (files != null)
                    foreach (object f in files)
                    {
                        string name = System.IO.Path.GetFileName(Json.Str(f, "rfilename") ?? "");
                        if (!name.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase)) continue;
                        if (ModelTraits.IsProjectorName(name)) h.Vision = true;
                        else
                        {
                            Match q = Small.Match(name);
                            int bits = q.Success ? q.Groups[4].Value[0] - '0' : 16;
                            if (h.Least == 0 || bits < h.Least) h.Least = bits;
                        }
                    }
                h.Weights = Json.Long(o, "gguf", "total");
                string template = Json.Str(o, "gguf", "chat_template");
                if (!string.IsNullOrEmpty(template))
                {
                    bool effort;
                    ModelTraits.FromTemplate(template, out h.Tools, out h.Thinking, out effort);
                    h.TemplateKnown = true;
                }
                string baseOrg = h.BaseModel.IndexOf('/') > 0 ? h.BaseModel.Substring(0, h.BaseModel.IndexOf('/')) : "";
                h.Verified = TrustedPublishers.Contains(h.Author) && (Labs.Contains(h.Author) || Labs.Contains(baseOrg));
                h.Official = h.Verified && baseOrg.Length > 0 && string.Equals(baseOrg, h.Author, StringComparison.OrdinalIgnoreCase);
                h.MadeBy = TrustedPublishers.Contains(h.Author) && Known(baseOrg) ? baseOrg : h.Author;
                list.Add(h);
                if (list.Count >= max) break;
            }
            return list;
        }

        const string Fields = "&expand[]=trendingScore&expand[]=author&expand[]=downloads&expand[]=likes&expand[]=gated&expand[]=pipeline_tag&expand[]=lastModified&expand[]=createdAt&expand[]=tags";

        public static string ListUrl(string query, string range, string sort, int limit, bool details)
        {
            return Api + "/api/models?filter=gguf&sort=" + sort + "&direction=-1&limit=" + limit + Fields + (details ? "&expand[]=siblings&expand[]=gguf" : "") +
                   (string.IsNullOrEmpty(query) ? "" : "&search=" + Uri.EscapeDataString(query.Trim())) +
                   (string.IsNullOrEmpty(range) ? "" : "&num_parameters=" + Uri.EscapeDataString(range));
        }

        static List<object> Query(string query, string range, string sort, int limit, bool details, CancelToken ct, out string error)
        {
            error = null;
            HttpResult r = Http.Get(ListUrl(query, range, sort, limit, details), null, 20000, ct);
            List<object> arr = r.Json as List<object>;
            if ((!r.Ok || arr == null) && r.Status >= 400 && r.Status < 500 && !(ct != null && ct.IsCancelled))
            {
                string plain = Api + "/api/models?filter=gguf&sort=" + sort + "&direction=-1&limit=" + limit + "&full=true" +
                               (string.IsNullOrEmpty(query) ? "" : "&search=" + Uri.EscapeDataString(query.Trim())) +
                               (string.IsNullOrEmpty(range) ? "" : "&num_parameters=" + Uri.EscapeDataString(range));
                r = Http.Get(plain, null, 20000, ct);
                arr = r.Json as List<object>;
            }
            if (!r.Ok || arr == null) { error = r.Error ?? "Hugging Face did not answer."; return null; }
            return arr;
        }

        public static List<HubRepo> Search(string query, CancelToken ct, out string error)
        {
            List<object> arr = Query(query, null, "downloads", 60, true, ct, out error);
            return arr == null ? new List<HubRepo>() : Parse(arr, 40);
        }

        public static HashSet<string> GoodSizes(string query, CancelToken ct)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string err;
            List<object> arr = Query(query, ParamRange(), "downloads", 60, false, ct, out err);
            if (arr != null) foreach (HubRepo h in Parse(arr, 60)) ids.Add(h.Id);
            return ids;
        }

        static int Rank(HubRepo h)
        {
            if (h.Official) return 1;
            for (int i = 0; i < Preferred.Length; i++) if (Preferred[i].Length > 0 && string.Equals(Preferred[i], h.Author, StringComparison.OrdinalIgnoreCase)) return i;
            return Preferred.Length;
        }

        sealed class Family
        {
            public string Name = "", Org = "", Full = "";
            public double Trend, Lead, Score, Points;
            public DateTime Born = DateTime.MaxValue;
            public HubRepo Best;
            public bool Good;
        }

        static readonly Regex Wrapping = new Regex(@"([-_.](gguf|bf16|bf8|fp16|fp8|f16|int4|int8|nvfp4|awq|gptq|mlx|hf|qat|q\d_\w+|unquantized|quantized|it|instruct|chat))+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Altered = new Regex(@"uncensor|abliterat|heretic|obliterat|unbound|unfiltered|nsfw|derestrict|jailb", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Dictionary<string, string> labs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static bool Known(string org)
        {
            if (org.Length == 0) return false;
            if (Labs.Contains(org)) return true;
            string full;
            lock (labs) return labs.TryGetValue(org, out full) && full.Length > 0;
        }

        public static string LabName(string org) { string full; lock (labs) return labs.TryGetValue(org ?? "", out full) && full.Length > 0 ? full : null; }

        static bool Lab(string org, CancelToken ct)
        {
            if (Known(org)) return true;
            if (org.Length == 0) return false;
            lock (labs) if (labs.ContainsKey(org)) return false;
            HttpResult r = Http.Get(Api + "/api/organizations/" + Uri.EscapeDataString(org) + "/overview", null, 8000, ct);
            if (!r.Ok && r.Status != 404) return false;
            bool real = r.Ok && (Json.Bool(r.Json, "isVerified") || !string.IsNullOrEmpty(Json.Str(r.Json, "plan"))) && Json.Long(r.Json, "numFollowers") >= 2000;
            string full = real ? (Json.Str(r.Json, "fullname") ?? org).Trim() : "";
            lock (labs) labs[org] = real && full.Length == 0 ? org : full;
            return real;
        }

        static double Months(DateTime since) { return since <= DateTime.MinValue ? 0 : Math.Max(0, (DateTime.UtcNow - since).TotalDays / 30.4); }

        static readonly Regex Special = new Regex(@"(^|[-_. ])(image|ocr|embed|embedding|embeddings|rerank|reranker|guard|reward|caption|captioner|translate|tts|asr|upsampler)([-_. ]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Raw = new Regex(@"(^|[-_. ])(base|pretrain(ed)?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Bare(string id) { string n = Wrapping.Replace(id.Substring(id.IndexOf('/') + 1), ""); return n.Length > 0 ? n : id; }

        static bool Packs(HubRepo h, string maker)
        {
            return !h.Gated && !Altered.IsMatch(h.Id) && (TrustedPublishers.Contains(h.Author) || string.Equals(h.Author, maker, StringComparison.OrdinalIgnoreCase));
        }

        static readonly Regex Small = new Regex(@"(^|[-._])(ud-)?(i?q|mxfp|nvfp)([4-8])([-_.]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static int Place(HubRepo r, string maker) { return string.Equals(r.Author, maker, StringComparison.OrdinalIgnoreCase) ? 1 : Rank(r); }

        static HubRepo Better(HubRepo a, HubRepo b, string maker)
        {
            if (a == null || b == null) return a ?? b;
            int x = Place(a, maker), y = Place(b, maker);
            return y < x || (y == x && b.Downloads > a.Downloads) ? b : a;
        }

        static bool Same(HubRepo h, Family f) { return string.Equals(Bare(h.BaseModel.Length > 0 ? h.BaseModel : h.Id), f.Name, StringComparison.OrdinalIgnoreCase); }

        static List<KeyValuePair<string, double>> scores;
        static DateTime scoresUntil;

        static List<KeyValuePair<string, double>> Scores(CancelToken ct)
        {
            lock (labs) if (scores != null && DateTime.UtcNow < scoresUntil) return scores;
            HttpResult r = Http.Get(ModelCatalog.OpenRouterBase + "/models", null, 15000, ct);
            List<object> all = r.Ok ? Json.List(r.Json, "data") : null;
            Dictionary<string, double> best = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (all != null)
                foreach (object m in all)
                {
                    string id = Json.Str(m, "hugging_face_id");
                    double v = Json.Num(m, "benchmarks", "artificial_analysis", "intelligence_index"), had;
                    if (string.IsNullOrEmpty(id) || id.IndexOf('/') < 1 || double.IsNaN(v) || v <= 0) continue;
                    if (!best.TryGetValue(id, out had) || v > had) best[id] = v;
                }
            List<KeyValuePair<string, double>> l = new List<KeyValuePair<string, double>>(best);
            l.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
            if (l.Count > 0) lock (labs) { scores = l; scoresUntil = DateTime.UtcNow.AddHours(6); }
            return l;
        }

        static double Billions(HubRepo h)
        {
            double n;
            string t = h.SizeText ?? "";
            int b = t.IndexOf('B');
            return b > 0 && double.TryParse(t.Substring(0, b), NumberStyles.Float, CultureInfo.InvariantCulture, out n) ? n : h.Weights / 1e9;
        }

        static double GbPerBillion(int bits) { return bits >= 16 ? 2.05 : bits == 8 ? 1.08 : bits > 0 ? 0.62 : 0; }

        static void Complete(Family f, double most, CancelToken ct)
        {
            long budget, fitsLimit, limit;
            bool ramPool;
            Pool(out budget, out fitsLimit, out limit, out ramPool);
            double room = Usable(ramPool) * (ramPool ? 0.6 : 1.0) / 1e9;
            if (f.Points <= 0 && !Lab(f.Org, ct)) return;
            string err;
            string range = f.Points > 0 && Billions(new HubRepo { Id = f.Org + "/" + f.Name }) <= 0 ? "min:0,max:" + Math.Ceiling(most).ToString("0", CultureInfo.InvariantCulture) + "B" : null;
            List<object> arr = Query(f.Name, range, "downloads", 40, false, ct, out err);
            List<HubRepo> packs = new List<HubRepo>();
            if (f.Best != null) packs.Add(f.Best);
            if (arr != null) foreach (HubRepo h in Parse(arr, 40)) if (Same(h, f) && Packs(h, f.Org) && (f.Best == null || !string.Equals(h.Id, f.Best.Id, StringComparison.OrdinalIgnoreCase))) packs.Add(h);
            if (packs.Count == 0) return;
            packs.Sort(delegate(HubRepo a, HubRepo b) { int x = Place(a, f.Org), y = Place(b, f.Org); return x != y ? x.CompareTo(y) : b.Downloads.CompareTo(a.Downloads); });
            f.Best = packs[0];
            for (int i = 0; i < Math.Min(3, packs.Count); i++)
            {
                if (ct != null && ct.IsCancelled) return;
                HttpResult r = Http.Get(Api + "/api/models/" + packs[i].Id + "?x=1" + Fields + "&expand[]=siblings&expand[]=gguf", null, 15000, ct);
                List<HubRepo> one = r.Ok && r.Json != null ? Parse(new List<object> { r.Json }, 1) : new List<HubRepo>();
                if (one.Count == 0) continue;
                if (i == 0 || one[0].Least > 0 && one[0].Least < f.Best.Least) f.Best = one[0];
                if (f.Best.Least > 0 && f.Best.Least < 8) break;
            }
            f.Best.MadeBy = f.Org;
            f.Best.Verified = true;
            f.Best.Score = f.Points;
            double size = Billions(f.Best);
            f.Good = size <= most && (f.Points > 0 ? size > 0 : Months(f.Best.Created) <= 15) && GbPerBillion(f.Best.Least) * size < room;
        }

        static string Letters(string s) { return Regex.Replace(s ?? "", "[^A-Za-z0-9]", "").ToLowerInvariant(); }

        public static HubRepo Newer(string told, CancelToken ct, out string name)
        {
            name = null;
            List<LocalModel> have = ModelLibrary.Latest().FindAll(delegate(LocalModel m) { return !m.Helper && !m.IsProjector && !m.Incomplete; });
            if (have.Count == 0) return null;
            DateTime when;
            List<HubRepo> l = Remembered(out when);
            if (l.Count == 0 || (DateTime.UtcNow - when).TotalHours > 11)
            {
                string err;
                l = Suggested(ct, out err);
                if (l.Count > 0) Remember(l);
            }
            if (l.Count == 0 || l[0].Score <= 0) return null;
            HubRepo top = l[0];
            string id = Letters(Bare(top.BaseModel.Length > 0 ? top.BaseModel : top.Id)), plain = ModelNames.Plain(top.Name);
            if (id.Length == 0 || string.Equals(plain, told, StringComparison.OrdinalIgnoreCase)) return null;
            foreach (LocalModel m in have)
                if (string.Equals(ModelNames.Plain(m.Name), plain, StringComparison.OrdinalIgnoreCase) || Letters(Bare("/" + m.Repo)) == id || Letters(m.FileName).StartsWith(id, StringComparison.Ordinal)) return null;
            name = plain;
            return top;
        }

        static string PopularFile { get { return System.IO.Path.Combine(Program.DataDir ?? System.IO.Path.GetTempPath(), "Popular models.json"); } }

        public static List<HubRepo> Remembered(out DateTime when)
        {
            when = DateTime.MinValue;
            List<HubRepo> l = new List<HubRepo>();
            object o = null;
            try { if (File.Exists(PopularFile)) o = Json.TryParse(File.ReadAllText(PopularFile)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (o == null || Json.Str(o, "range") != ParamRange()) return l;
            long at;
            if (long.TryParse(Json.Str(o, "when"), NumberStyles.Integer, CultureInfo.InvariantCulture, out at)) when = new DateTime(at, DateTimeKind.Utc);
            if ((DateTime.UtcNow - when).TotalDays > 21) return l;
            foreach (object x in Json.List(o, "models") ?? new List<object>())
            {
                HubRepo r = new HubRepo { Id = Json.Str(x, "id") ?? "", Author = Json.Str(x, "author") ?? "", BaseModel = Json.Str(x, "base") ?? "", Pipeline = Json.Str(x, "pipeline") ?? "", MadeBy = Json.Str(x, "by") ?? "", Downloads = (long)Json.Num(x, "downloads"), Likes = (long)Json.Num(x, "likes"), Weights = (long)Json.Num(x, "weights"), Trend = Json.Num(x, "trend"), Score = Json.Num(x, "score") };
                if (r.Id.Length == 0) continue;
                long d;
                if (long.TryParse(Json.Str(x, "modified"), NumberStyles.Integer, CultureInfo.InvariantCulture, out d)) r.Modified = new DateTime(d, DateTimeKind.Utc);
                if (long.TryParse(Json.Str(x, "created"), NumberStyles.Integer, CultureInfo.InvariantCulture, out d)) r.Created = new DateTime(d, DateTimeKind.Utc);
                string marks = Json.Str(x, "marks") ?? "";
                r.Gated = marks.IndexOf('l') >= 0;
                r.Official = marks.IndexOf('o') >= 0;
                r.Verified = marks.IndexOf('v') >= 0;
                r.GoodSize = marks.IndexOf('g') >= 0;
                r.Vision = marks.IndexOf('s') >= 0;
                r.Thinking = marks.IndexOf('t') >= 0;
                r.TemplateKnown = marks.IndexOf('k') >= 0;
                r.Tools = marks.IndexOf('w') >= 0;
                foreach (object tag in Json.List(x, "tags") ?? new List<object>()) if (tag is string) r.Tags.Add((string)tag);
                l.Add(r);
            }
            return l;
        }

        public static void Remember(List<HubRepo> l)
        {
            List<object> all = new List<object>();
            foreach (HubRepo r in l)
                all.Add(Json.O("id", r.Id, "author", r.Author, "base", r.BaseModel, "pipeline", r.Pipeline, "by", r.MadeBy, "downloads", r.Downloads, "likes", r.Likes, "weights", r.Weights, "trend", r.Trend, "score", r.Score,
                    "modified", r.Modified.Ticks.ToString(CultureInfo.InvariantCulture), "created", r.Created.Ticks.ToString(CultureInfo.InvariantCulture),
                    "marks", (r.Gated ? "l" : "") + (r.Official ? "o" : "") + (r.Verified ? "v" : "") + (r.GoodSize ? "g" : "") + (r.Vision ? "s" : "") + (r.Thinking ? "t" : "") + (r.TemplateKnown ? "k" : "") + (r.Tools ? "w" : ""),
                    "tags", r.Tags.ConvertAll<object>(delegate(string x) { return x; })));
            try
            {
                string file = PopularFile, tmp = file + ".tmp";
                File.WriteAllText(tmp, Json.Write(Json.O("when", DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture), "range", ParamRange(), "models", all)), new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(tmp, file, null, true); else File.Move(tmp, file);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static List<HubRepo> Suggested(CancelToken ct, out string error)
        {
            List<HubRepo> res = new List<HubRepo>();
            List<KeyValuePair<string, double>> rated = new List<KeyValuePair<string, double>>();
            Thread side = new Thread(delegate() { try { rated = Scores(ct); } catch (Exception) { } });
            side.IsBackground = true;
            side.Start();
            List<object> arr = Query(null, ParamRange(), "trendingScore", 300, false, ct, out error);
            if (arr == null) return res;
            side.Join(12000);
            double lo, most;
            ParamRange(out lo, out most);
            most *= 1.15;
            Dictionary<string, Family> all = new Dictionary<string, Family>(StringComparer.OrdinalIgnoreCase);
            foreach (HubRepo h in Parse(arr, 300))
            {
                string id = h.BaseModel.Length > 0 ? h.BaseModel : h.Id, name = Bare(id);
                Family f;
                if (!all.TryGetValue(name, out f)) all[name] = f = new Family { Name = name };
                f.Trend += h.Trend;
                if (h.Created > DateTime.MinValue && h.Created < f.Born) f.Born = h.Created;
                if (f.Org.Length == 0 || (h.Trend > f.Lead && !Known(f.Org)) || (Known(Org(id)) && !Known(f.Org))) { f.Org = Org(id); f.Lead = h.Trend; }
                if (Packs(h, Org(id))) f.Best = Better(f.Best, h, Org(id));
            }
            List<Family> order = new List<Family>();
            foreach (Family f in all.Values)
            {
                double months = f.Born == DateTime.MaxValue ? 6 : Months(f.Born);
                if (months > 15 || Altered.IsMatch(f.Name) || Raw.IsMatch(f.Name) || Special.IsMatch(f.Name)) continue;
                f.Score = f.Trend * Math.Pow(0.5, months / 4);
                order.Add(f);
            }
            order.Sort(delegate(Family a, Family b) { return b.Score.CompareTo(a.Score); });
            if (order.Count > 36) order.RemoveRange(36, order.Count - 36);
            List<Family> top = new List<Family>();
            foreach (KeyValuePair<string, double> k in rated)
            {
                Family f = new Family { Name = Bare(k.Key), Org = Org(k.Key), Points = k.Value };
                if (top.Count >= 30 || Billions(new HubRepo { Id = k.Key }) > most || top.Exists(delegate(Family x) { return string.Equals(x.Name, f.Name, StringComparison.OrdinalIgnoreCase); })) continue;
                top.Add(f);
            }
            order.InsertRange(0, top);
            int next = 0;
            object turn = new object();
            List<Thread> workers = new List<Thread>();
            for (int w = 0; w < Math.Min(8, order.Count); w++)
            {
                Thread t = new Thread(delegate()
                {
                    while (true)
                    {
                        Family f;
                        lock (turn) { if (next >= order.Count || (ct != null && ct.IsCancelled)) return; f = order[next++]; }
                        try { Complete(f, most, ct); } catch (Exception) { }
                    }
                });
                t.IsBackground = true;
                t.Name = "Popular models";
                t.Start();
                workers.Add(t);
            }
            DateTime until = DateTime.UtcNow.AddSeconds(25);
            foreach (Thread t in workers) t.Join(Math.Max(0, (int)(until - DateTime.UtcNow).TotalMilliseconds));
            double first = 0;
            HashSet<string> shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Family f in order)
            {
                if (!f.Good || f.Best == null || res.Count >= 20) continue;
                if (f.Points > 0 && first == 0) first = f.Points;
                if (f.Points > 0 && f.Points < first / 2) continue;
                if (shown.Add(f.Name)) res.Add(f.Best);
            }
            return res;
        }

        public static void ParamRange(out double lo, out double hi)
        {
            long budget, fitsLimit, limit;
            bool ramPool;
            Pool(out budget, out fitsLimit, out limit, out ramPool);
            double gb = Usable(ramPool) / (double)(1L << 30);
            hi = ramPool ? Math.Min(14, gb * 0.75 / 0.6) : gb * 0.75 / 0.6;
            hi = Math.Max(2, Math.Ceiling(hi));
            lo = Math.Max(1, Math.Floor(hi * (ramPool ? 0.25 : 0.35)));
        }

        public static string ParamRange()
        {
            double lo, hi;
            ParamRange(out lo, out hi);
            return "min:" + lo.ToString("0", CultureInfo.InvariantCulture) + "B,max:" + hi.ToString("0", CultureInfo.InvariantCulture) + "B";
        }

        static long Usable(bool ramPool)
        {
            if (ramPool) return (Hardware.RamBytes > 0 ? Hardware.RamBytes : 8L << 30) / 2;
            long sum = 0;
            foreach (GpuInfo g in Hardware.EngineGpus())
                sum += Math.Max(0, g.VramBytes - Math.Max(1L << 30, g.VramBytes * 7 / 100));
            return sum;
        }

        static long Overhead(long weights) { return (512L << 20) + weights / 40; }

        public static double KvBytesPerElem(string kv) { return kv == "f16" ? 2.0 : kv == "q4_0" ? 0.5625 : 1.0625; }

        static readonly Dictionary<string, GgufShape> shapes = new Dictionary<string, GgufShape>(StringComparer.OrdinalIgnoreCase);

        public static GgufShape Shape(string repo, List<HubVariant> vs, CancelToken ct)
        {
            if (vs == null || vs.Count == 0) return null;
            lock (shapes) { GgufShape have; if (shapes.TryGetValue(repo, out have)) return have; }
            HubVariant probe = null;
            foreach (HubVariant v in MainOnes(vs)) if (v.Files.Count > 0 && (probe == null || v.TotalBytes < probe.TotalBytes)) probe = v;
            if (probe == null) return null;
            GgufShape g = Gguf.ReadShape(Head(repo, probe.Files[0].Path, 64 << 10, ct));
            if (!g.Known || !g.Whole) g = Gguf.ReadShape(Head(repo, probe.Files[0].Path, 1 << 20, ct));
            if (!g.Known) return null;
            lock (shapes) shapes[repo] = g;
            return g;
        }

        static byte[] Head(string repo, string path, int max, CancelToken ct)
        {
            return Head(repo, path, 0, max, ct);
        }

        static byte[] Head(string repo, string path, long from, int max, CancelToken ct)
        {
            HttpWebRequest req = null;
            Action abort = null;
            try
            {
                req = Http.Create(Api + "/" + repo + "/resolve/main/" + Downloader.EscapePath(path), "GET", 20000, null);
                req.AllowAutoRedirect = true;
                req.MaximumAutomaticRedirections = 8;
                req.AddRange(from, from + max - 1);
                HttpWebRequest captured = req;
                abort = delegate { try { captured.Abort(); } catch { } };
                if (ct != null) ct.Register(abort);
                if (ct != null && ct.IsCancelled) return null;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    Net.Redirected(req.RequestUri.ToString(), resp.ResponseUri);
                    byte[] buf = new byte[max];
                    int got = 0;
                    using (Stream st = resp.GetResponseStream())
                    {
                        int n;
                        while (got < max && (n = st.Read(buf, got, max - got)) > 0) got += n;
                        captured.Abort();
                    }
                    if (got < buf.Length) Array.Resize(ref buf, got);
                    return buf;
                }
            }
            catch (Exception) { return null; }
            finally { if (ct != null && abort != null) ct.Unregister(abort); }
        }

        static readonly Dictionary<string, GgufTensors> measured = new Dictionary<string, GgufTensors>(StringComparer.Ordinal);
        static readonly Dictionary<string, GgufTensors> layouts = new Dictionary<string, GgufTensors>(StringComparer.OrdinalIgnoreCase);

        static double Bits(string quant)
        {
            Match m = Regex.Match((quant ?? "").ToUpperInvariant(), "(?:IQ|TQ|Q|F|BF|FP)(\\d+)");
            int n;
            return m.Success && int.TryParse(m.Groups[1].Value, out n) && n >= 1 && n <= 32 ? (n >= 16 ? n : n + 0.6) : 4.6;
        }

        public static bool Guess(List<HubVariant> vs, GgufShape shape)
        {
            double cells = (double)shape.Vocab * shape.PerLayerDim * shape.Layers;
            if (cells < 1e6 || cells > 1e12) return false;
            foreach (HubVariant v in vs)
            {
                long size = (long)Math.Min(v.TotalBytes * 0.6, cells * Bits(v.Quant) / 8);
                v.OffGpu = size;
                v.Lazy = size > (4L << 30) ? size : 0;
            }
            return true;
        }

        public static bool Settled(List<HubVariant> vs, GgufShape shape, double bytesPerElem, int wantCtx)
        {
            string first = null;
            foreach (double share in new[] { 0, 0.6 })
            {
                List<HubVariant> l = vs.ConvertAll(delegate(HubVariant v) { HubVariant c = v.Copy(); c.OffGpu = (long)(v.TotalBytes * share); c.Lazy = c.OffGpu > (4L << 30) ? c.OffGpu : 0; return c; });
                int room;
                HubVariant best = Recommend(l, shape, bytesPerElem, wantCtx, out room);
                string said = best == null ? "" : best.Label;
                foreach (HubVariant v in l) said += "|" + Fit(Mem(v), shape, bytesPerElem);
                if (first == null) first = said; else if (first != said) return false;
            }
            return true;
        }

        public static void Measure(string repo, List<HubVariant> vs, CancelToken ct)
        {
            List<HubVariant> todo = new List<HubVariant>();
            foreach (HubVariant v in vs) if (v.Files.Count > 0) todo.Add(v);
            if (todo.Count == 0) return;
            todo.Sort(delegate (HubVariant a, HubVariant b) { return a.TotalBytes.CompareTo(b.TotalBytes); });
            MeasureOne(repo, todo[0], ct);
            object gate = new object();
            int next = 1;
            List<Thread> workers = new List<Thread>();
            for (int w = 0; w < Math.Min(8, todo.Count - 1); w++)
            {
                Thread t = new Thread(delegate ()
                {
                    while (true)
                    {
                        HubVariant v;
                        lock (gate)
                        {
                            if (next >= todo.Count || (ct != null && ct.IsCancelled)) return;
                            v = todo[next++];
                        }
                        try { MeasureOne(repo, v, ct); } catch { }
                    }
                });
                t.IsBackground = true;
                t.Name = "Model size check";
                t.Start();
                workers.Add(t);
            }
            DateTime until = DateTime.UtcNow.AddSeconds(90);
            foreach (Thread t in workers) t.Join(Math.Max(0, (int)(until - DateTime.UtcNow).TotalMilliseconds));
        }

        static void MeasureOne(string repo, HubVariant v, CancelToken ct)
        {
            long off = 0, lazy = 0;
            for (int i = 0; i < v.Files.Count; i++)
            {
                if (ct != null && ct.IsCancelled) return;
                GgufTensors t = RemoteTensors(repo, v.Files[i], i == 0, ct);
                if (t == null) return;
                off += t.OffGpu;
                lazy += t.Lazy;
            }
            v.OffGpu = off;
            v.Lazy = lazy;
        }

        static GgufTensors RemoteTensors(string repo, HubFile f, bool first, CancelToken ct)
        {
            string key = repo + "|" + f.Path + "|" + f.Size.ToString(CultureInfo.InvariantCulture);
            GgufTensors t;
            lock (measured) if (measured.TryGetValue(key, out t)) return t;
            if (f.Size <= 0) return null;
            long kvEnd, nTensors;
            uint align;
            byte[] head = Head(repo, f.Path, (int)Math.Min(f.Size, 256 << 10), ct);
            if (head == null) return null;
            t = Gguf.Parse(head, f.Size, out kvEnd, out nTensors, out align);
            if (t == null && kvEnd > 0 && head.Length < f.Size)
            {
                head = Head(repo, f.Path, (int)Math.Min(f.Size, Math.Min(64L << 20, kvEnd + nTensors * 320 + (64 << 10))), ct);
                if (head != null) t = Gguf.Parse(head, f.Size, out kvEnd, out nTensors, out align);
            }
            else if (t == null && kvEnd < 0 && nTensors > 0 && head.Length < f.Size)
            {
                string layoutKey = repo + "|" + (first ? "first" : "part");
                GgufTensors hint;
                lock (layouts) layouts.TryGetValue(layoutKey, out hint);
                if (hint != null)
                {
                    long from = Math.Max(0, hint.InfoStart - (1L << 20));
                    int len = (int)Math.Min(f.Size - from, Math.Min(32L << 20, (2L << 20) + nTensors * 320));
                    byte[] w = len > 0 ? Head(repo, f.Path, from, len, ct) : null;
                    t = Gguf.Resync(w, from, nTensors, hint.Align, f.Size, hint.FirstName);
                }
                foreach (int cap in new int[] { 16 << 20, 64 << 20 })
                {
                    if (t != null || (ct != null && ct.IsCancelled)) break;
                    head = Head(repo, f.Path, (int)Math.Min(f.Size, cap), ct);
                    if (head == null) break;
                    t = Gguf.Parse(head, f.Size, out kvEnd, out nTensors, out align);
                    if (head.Length >= f.Size) break;
                }
                if (t != null && t.FirstName != null) lock (layouts) layouts[layoutKey] = t;
            }
            if (t != null) lock (measured) measured[key] = t;
            return t;
        }

        public static long Mem(long total, long offGpu, long lazy, long projector)
        {
            long budget, fitsLimit, limit;
            bool ramPool;
            Pool(out budget, out fitsLimit, out limit, out ramPool);
            long m = total - (ramPool ? lazy : offGpu);
            if (m <= 0) m = total;
            return m + Math.Max(0, projector);
        }

        public static long Mem(HubVariant v) { return Mem(v.TotalBytes, v.OffGpu, v.Lazy, v.Projector != null ? v.Projector.Size : 0); }

        public static long Mem(LocalModel m) { return Mem(m.TotalBytes, m.OffGpu, m.Lazy, m.ProjectorBytes); }

        public static List<HubVariant> Variants(string repo, CancelToken ct, out string error)
        {
            error = null;
            List<HubVariant> res = new List<HubVariant>();
            if (!Regex.IsMatch(repo ?? "", @"^[A-Za-z0-9][A-Za-z0-9._\-]*/[A-Za-z0-9][A-Za-z0-9._\-]*$")) { error = "Not a valid repository name."; return res; }
            HttpResult r = Http.Get(Api + "/api/models/" + repo + "/tree/main?recursive=true", null, 20000, ct);
            List<object> arr = r.Json as List<object>;
            if (!r.Ok || arr == null) { error = r.Error ?? "Hugging Face did not answer."; return res; }
            return Group(arr);
        }

        public static List<HubVariant> Group(List<object> arr)
        {
            List<HubVariant> res = new List<HubVariant>();
            List<HubFile> ggufs = new List<HubFile>(), projs = new List<HubFile>();
            foreach (object o in arr)
            {
                if (Json.Str(o, "type") != "file") continue;
                string p = Json.Str(o, "path") ?? "";
                if (!p.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase)) continue;
                HubFile f = new HubFile();
                f.Path = p;
                f.Size = Json.Long(o, "lfs", "size");
                if (f.Size <= 0) f.Size = Json.Long(o, "size");
                f.Sha256 = (Json.Str(o, "lfs", "oid") ?? Json.Str(o, "lfs", "sha256") ?? "").ToLowerInvariant();
                if (!Regex.IsMatch(f.Sha256, "^[0-9a-f]{64}$")) f.Sha256 = "";
                string fn = System.IO.Path.GetFileName(p);
                if (ModelTraits.IsProjectorName(fn)) projs.Add(f);
                else if (!Gguf.Helper(p, f.Size)) ggufs.Add(f);
            }
            HubFile proj = null;
            foreach (HubFile f in projs) if (proj == null || f.Path.IndexOf("f16", StringComparison.OrdinalIgnoreCase) >= 0 || f.Path.IndexOf("F16", StringComparison.Ordinal) >= 0) proj = f;
            Dictionary<string, HubVariant> byKey = new Dictionary<string, HubVariant>(StringComparer.OrdinalIgnoreCase);
            Regex part = new Regex(@"-(\d{5})-of-(\d{5})\.gguf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (HubFile f in ggufs)
            {
                string key = part.Replace(f.Path, ".gguf");
                HubVariant v;
                if (!byKey.TryGetValue(key, out v))
                {
                    v = new HubVariant();
                    v.Quant = Gguf.QuantName(null, System.IO.Path.GetFileName(key));
                    v.Label = System.IO.Path.GetFileName(key);
                    v.Projector = proj;
                    byKey[key] = v;
                    res.Add(v);
                }
                v.Files.Add(f);
                v.TotalBytes += f.Size;
            }
            foreach (HubVariant v in res) v.Files.Sort(delegate (HubFile a, HubFile b) { return string.CompareOrdinal(a.Path, b.Path); });
            Families(res);
            res.Sort(delegate (HubVariant a, HubVariant b) { return a.Main != b.Main ? (a.Main ? -1 : 1) : a.TotalBytes.CompareTo(b.TotalBytes); });
            return res;
        }

        static List<string> NameWords(string label)
        {
            string stem = Gguf.QuantInName.Replace(System.IO.Path.GetFileNameWithoutExtension(label ?? ""), " ");
            List<string> words = new List<string>();
            foreach (string w in Regex.Split(stem, @"[-_.\s]+")) if (w.Length > 0) words.Add(w);
            return words;
        }

        static string Key(List<string> words)
        {
            return string.Join(" ", words.ToArray()).ToLowerInvariant();
        }

        static void Families(List<HubVariant> res)
        {
            if (res.Count < 2) return;
            if (res.Exists(delegate (HubVariant v) { return !Drafty(v.Label); })) res.RemoveAll(delegate (HubVariant v) { return Drafty(v.Label); });
            Dictionary<string, int> count = new Dictionary<string, int>();
            Dictionary<string, long> bytes = new Dictionary<string, long>();
            foreach (HubVariant v in res)
            {
                string k = Key(NameWords(v.Label));
                int c;
                count.TryGetValue(k, out c);
                count[k] = c + 1;
                long b;
                bytes.TryGetValue(k, out b);
                bytes[k] = Math.Max(b, v.TotalBytes);
            }
            string main = null;
            foreach (KeyValuePair<string, int> e in count)
            {
                if (main == null) { main = e.Key; continue; }
                int mc = count[main];
                int ew = e.Key.Split(' ').Length, mw = main.Split(' ').Length;
                if (e.Value > mc || (e.Value == mc && (ew < mw || (ew == mw && bytes[e.Key] > bytes[main])))) main = e.Key;
            }
            HashSet<string> mainWords = new HashSet<string>(main.Split(' '), StringComparer.OrdinalIgnoreCase);
            foreach (HubVariant v in res)
            {
                List<string> words = NameWords(v.Label);
                if (Key(words) == main) continue;
                v.Main = false;
                List<string> extra = new List<string>();
                foreach (string w in words) if (!mainWords.Contains(w)) extra.Add(w);
                v.Extra = extra.Count > 0 ? string.Join(" ", extra.ToArray()) : System.IO.Path.GetFileNameWithoutExtension(v.Label);
            }
        }

        static bool Drafty(string label)
        {
            foreach (string w in NameWords(label)) if (w.Equals("draft", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static List<HubVariant> MainOnes(List<HubVariant> vs)
        {
            List<HubVariant> main = vs.FindAll(delegate (HubVariant v) { return v.Main; });
            return main.Count > 0 ? main : vs;
        }

        public static int QuantClass(string quant)
        {
            string u = (quant ?? "").ToUpperInvariant();
            if (u.StartsWith("UD-")) u = u.Substring(3);
            if (u.StartsWith("F32") || u.StartsWith("BF16") || u.StartsWith("F16")) return 16;
            if (u.StartsWith("Q8")) return 8;
            if (u.StartsWith("Q6")) return 6;
            if (u.StartsWith("Q5")) return 5;
            if (u.StartsWith("Q4") || u.StartsWith("IQ4") || u.StartsWith("MXFP4") || u.StartsWith("NVFP4")) return 4;
            if (u.StartsWith("Q3") || u.StartsWith("IQ3")) return 3;
            if (u.StartsWith("Q2") || u.StartsWith("IQ2") || u.StartsWith("TQ2")) return 2;
            if (u.StartsWith("IQ1") || u.StartsWith("TQ1")) return 1;
            return 0;
        }

        static bool Plain(string quant) { return Regex.IsMatch(quant ?? "", @"^Q[45]_[01]$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }

        static HubVariant Largest(List<HubVariant> vs, int minClass, int maxClass, long max)
        {
            HubVariant best = null;
            foreach (HubVariant v in vs)
            {
                int c = QuantClass(v.Quant);
                long m = Mem(v);
                if (c < minClass || c > maxClass || v.TotalBytes <= 0 || m > max || best != null && Plain(v.Quant) && !Plain(best.Quant)) continue;
                if (best == null || m > Mem(best) || Plain(best.Quant) && !Plain(v.Quant)) best = v;
            }
            return best;
        }

        static void Pool(out long budget, out long fitsLimit, out long limit, out bool ramPool)
        {
            List<GpuInfo> used = Hardware.EngineGpus();
            long vram = Hardware.TotalVram(used);
            long ram = Hardware.RamBytes > 0 ? Hardware.RamBytes : 8L << 30;
            ramPool = used.Count == 0 || vram < (2L << 30);
            if (ramPool)
            {
                budget = Math.Max(1L << 30, ram * 40 / 100);
                fitsLimit = ram * 50 / 100;
                limit = ram * 65 / 100;
            }
            else
            {
                budget = vram * 72 / 100;
                fitsLimit = vram * 82 / 100;
                limit = vram + ram / 2;
            }
        }

        public static HubVariant Recommend(List<HubVariant> vs, GgufShape shape, double bytesPerElem, int wantCtx, out int room)
        {
            room = 0;
            if (vs == null || vs.Count == 0) return null;
            vs = MainOnes(vs);
            if (shape == null || !shape.Known) return Recommend(vs);
            long budget, fitsLimit, limit;
            bool ramPool;
            Pool(out budget, out fitsLimit, out limit, out ramPool);
            long usable = Usable(ramPool);
            int target = wantCtx > 0 ? wantCtx : 131072;
            if (shape.Context > 0) target = Math.Min(target, shape.Context);
            List<int> ctxs = new List<int>();
            ctxs.Add(target);
            if (target > 65536) ctxs.Add(65536);
            if (target > 32768) ctxs.Add(32768);
            if (target > Engine.MinAutoContext) ctxs.Add(Engine.MinAutoContext);
            int[] tiers = ramPool ? new int[] { 4, 5, 6, 8 } : new int[] { 8, 6, 5, 4 };
            foreach (int ctx in ctxs)
                foreach (int t in tiers)
                {
                    HubVariant best = null;
                    foreach (HubVariant v in vs)
                    {
                        if (QuantClass(v.Quant) != t || v.TotalBytes <= 0) continue;
                        if (best != null && Plain(v.Quant) && !Plain(best.Quant)) continue;
                        long m = Mem(v);
                        if (m + Overhead(m) + shape.KvBytes(ctx, bytesPerElem) > usable) continue;
                        if (best == null || m > Mem(best) || Plain(best.Quant) && !Plain(v.Quant)) best = v;
                    }
                    if (best != null)
                    {
                        room = Room(Mem(best), shape, usable, bytesPerElem);
                        return best;
                    }
                }
            return Recommend(vs);
        }

        public static long NeedBytes(long weights, GgufShape shape, int ctx, double bytesPerElem)
        {
            return weights + Overhead(weights) + (shape != null && shape.Known ? shape.KvBytes(ctx, bytesPerElem) : 0);
        }

        public static int RoomFor(long weights, GgufShape shape, double bytesPerElem)
        {
            long budget, fitsLimit, limit;
            bool ramPool;
            Pool(out budget, out fitsLimit, out limit, out ramPool);
            return Room(weights, shape, Usable(ramPool), bytesPerElem);
        }

        static int Room(long weights, GgufShape shape, long usable, double bytesPerElem)
        {
            long free = usable - weights - Overhead(weights);
            if (free <= 0 || shape == null || !shape.Known) return 0;
            int hi = shape.Context > 0 ? shape.Context : 1 << 20, lo = 0;
            if (shape.KvBytes(hi, bytesPerElem) <= free) return hi;
            while (hi - lo > 256)
            {
                int mid = lo + (hi - lo) / 2;
                if (shape.KvBytes(mid, bytesPerElem) <= free) lo = mid; else hi = mid;
            }
            return lo;
        }

        public static string Fit(long bytes, GgufShape shape, double bytesPerElem)
        {
            if (shape == null || !shape.Known) return Fit(bytes);
            long budget, fitsLimit, limit;
            bool ramPool;
            Pool(out budget, out fitsLimit, out limit, out ramPool);
            long need = bytes + Overhead(bytes) + shape.KvBytes(Engine.MinAutoContext, bytesPerElem);
            if (need <= Usable(ramPool)) return ramPool ? "fitsram" : "fits";
            if (need < limit) return ramPool ? "tight" : "partial";
            return "toobig";
        }

        public static HubVariant Recommend(List<HubVariant> vs)
        {
            if (vs == null || vs.Count == 0) return null;
            vs = MainOnes(vs);
            long budget, fitsLimit, limit;
            bool ramPool;
            Pool(out budget, out fitsLimit, out limit, out ramPool);
            int[] tiers = { 8, 6, 5, 4 };
            int[] share = { 50, 60, 75, 100 };
            for (int i = 0; i < tiers.Length; i++)
            {
                HubVariant v = Largest(vs, tiers[i], tiers[i], budget * share[i] / 100);
                if (v != null) return v;
            }
            HubVariant low = Largest(vs, 1, 3, budget);
            if (low != null) return low;
            HubVariant partial = Largest(vs, 1, 5, limit * 85 / 100);
            if (partial != null) return partial;
            HubVariant least = null, anyLeast = null;
            foreach (HubVariant v in vs)
            {
                if (anyLeast == null || Mem(v) < Mem(anyLeast)) anyLeast = v;
                int c = QuantClass(v.Quant);
                if (c >= 1 && c <= 8 && (least == null || Mem(v) < Mem(least))) least = v;
            }
            return least ?? anyLeast;
        }

        public static string Fit(long bytes)
        {
            long budget, fitsLimit, limit;
            bool ramPool;
            Pool(out budget, out fitsLimit, out limit, out ramPool);
            if (bytes < fitsLimit) return ramPool ? "fitsram" : "fits";
            if (bytes < limit) return ramPool ? "tight" : "partial";
            return "toobig";
        }
    }

    class Downloader
    {
        public volatile bool Cancel;
        public long Done, Total;
        public string Status = "";

        public string Download(string repo, HubVariant v, Action<Downloader> progress)
        {
            if (Net.Offline) return "Offline mode is on (Settings > Privacy), so Mingent can\u2019t download models.";
            List<HubFile> files = new List<HubFile>(v.Files);
            if (v.Projector != null) files.Add(v.Projector);
            Total = 0;
            foreach (HubFile f in files) Total += f.Size;
            string dir = FolderFor(repo);
            lock (Homes) Homes[repo ?? ""] = dir;
            Directory.CreateDirectory(dir);
            long before = 0;
            foreach (HubFile f in files)
            {
                if (Cancel) return "Cancelled.";
                string name = Safe(System.IO.Path.GetFileName(f.Path));
                string target = System.IO.Path.Combine(dir, name);
                if (File.Exists(target) && new FileInfo(target).Length == f.Size && f.Size > 0)
                {
                    Status = "Checking " + name;
                    if (progress != null) progress(this);
                    if (f.Sha256.Length == 0 || Sha256File(target, this) == f.Sha256) { before += f.Size; Done = before; continue; }
                }
                string err = DownloadFile(repo, f, target, before, progress);
                if (err != null) return err;
                before += f.Size;
                Done = before;
            }
            Status = "Done";
            if (progress != null) progress(this);
            return null;
        }

        static readonly Dictionary<string, string> Homes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static void Leave(string repo) { lock (Homes) Homes.Remove(repo ?? ""); }

        static string FolderFor(string repo)
        {
            string at;
            lock (Homes) if (Homes.TryGetValue(repo ?? "", out at)) return at;
            string[] rp = (repo ?? "").Split('/');
            return System.IO.Path.Combine(System.IO.Path.Combine(ModelLibrary.OwnRoot, Safe(rp[0])), Safe(rp.Length > 1 ? rp[1] : "model"));
        }

        public static List<string> Targets(string repo, HubVariant v)
        {
            List<string> l = new List<string>();
            if (v == null) return l;
            string dir = FolderFor(repo);
            foreach (HubFile f in v.Files) l.Add(System.IO.Path.Combine(dir, Safe(System.IO.Path.GetFileName(f.Path))));
            if (v.Projector != null) l.Add(System.IO.Path.Combine(dir, Safe(System.IO.Path.GetFileName(v.Projector.Path))));
            return l;
        }

        public static string NameOf(HubFile f) { return Safe(System.IO.Path.GetFileName(f.Path)); }

        public static bool Owns(HubVariant v, string fileName)
        {
            if (v == null) return false;
            foreach (HubFile f in v.Files) if (string.Equals(Safe(System.IO.Path.GetFileName(f.Path)), fileName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool Complete(string repo, HubVariant v)
        {
            string dir = FolderFor(repo);
            foreach (HubFile f in v.Files)
            {
                FileInfo fi = new FileInfo(System.IO.Path.Combine(dir, Safe(System.IO.Path.GetFileName(f.Path))));
                if (!fi.Exists || (f.Size > 0 && fi.Length != f.Size)) return false;
            }
            return true;
        }

        public static bool InCurrentRoot(string folder)
        {
            try { return string.Equals(System.IO.Path.GetFullPath(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(folder))).TrimEnd('\\', '/'), System.IO.Path.GetFullPath(ModelLibrary.OwnRoot).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        public static void Discard(string repo, HubVariant v)
        {
            if (v == null) return;
            string dir = FolderFor(repo);
            List<HubFile> files = new List<HubFile>(v.Files);
            if (v.Projector != null) files.Add(v.Projector);
            bool whole = true;
            foreach (HubFile f in v.Files) if (!File.Exists(System.IO.Path.Combine(dir, Safe(System.IO.Path.GetFileName(f.Path))))) whole = false;
            foreach (HubFile f in files)
            {
                string target = System.IO.Path.Combine(dir, Safe(System.IO.Path.GetFileName(f.Path)));
                try { if (File.Exists(target + ".part")) File.Delete(target + ".part"); } catch { }
                try { if (!whole && f != v.Projector && File.Exists(target)) File.Delete(target); } catch { }
            }
            try { if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir); } catch { }
            Leave(repo);
        }

        static string Safe(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s ?? "") sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '_');
            string r = sb.ToString().Trim('.');
            return r.Length == 0 ? "model" : r;
        }

        string DownloadFile(string repo, HubFile f, string target, long before, Action<Downloader> progress)
        {
            string part = target + ".part";
            string name = System.IO.Path.GetFileName(target);
            long most = 0;
            int unreachable = 0;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (Cancel) return "Cancelled.";
                long have = File.Exists(part) ? new FileInfo(part).Length : 0;
                if (have > most + 1048576) { most = have; attempt = 0; unreachable = 0; }
                if (f.Size > 0 && have > f.Size) { File.Delete(part); have = 0; }
                try
                {
                    if (!(f.Size > 0 && have == f.Size))
                    {
                        string url = Hub.Api + "/" + repo + "/resolve/main/" + EscapePath(f.Path);
                        HttpWebRequest req = Http.Create(url, "GET", 60000, null);
                        req.AllowAutoRedirect = true;
                        req.MaximumAutomaticRedirections = 8;
                        if (have > 0) req.AddRange(have);
                        bool oversize = false;
                        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                        {
                            Net.Redirected(url, resp.ResponseUri);
                            bool partial = resp.StatusCode == HttpStatusCode.PartialContent;
                            if (have > 0 && !partial) have = 0;
                            long served = partial ? RangeTotal(resp.Headers["Content-Range"]) : resp.ContentLength;
                            if (f.Size > 0 && served > 0 && served != f.Size)
                            {
                                resp.Close();
                                try { File.Delete(part); } catch { }
                                return Changed(name);
                            }
                            long cap = f.Size > 0 ? f.Size : 1L << 40;
                            using (Stream s = resp.GetResponseStream())
                            using (FileStream fs = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20))
                            {
                                byte[] buf = new byte[1 << 20];
                                int n;
                                DateTime last = DateTime.MinValue;
                                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                                {
                                    if (Cancel) return "Cancelled.";
                                    if (have + n > cap) { oversize = true; break; }
                                    fs.Write(buf, 0, n);
                                    have += n;
                                    Done = before + have;
                                    if ((DateTime.UtcNow - last).TotalMilliseconds > 250)
                                    {
                                        last = DateTime.UtcNow;
                                        Status = "Downloading " + name;
                                        if (progress != null) progress(this);
                                    }
                                }
                            }
                        }
                        if (oversize)
                        {
                            try { File.Delete(part); } catch { }
                            return Changed(name);
                        }
                    }
                    if (f.Size > 0 && have != f.Size) continue;
                    Status = "Verifying " + name;
                    if (progress != null) progress(this);
                    if (f.Sha256.Length > 0)
                    {
                        string got = Sha256File(part, this);
                        if (got == null) return "Cancelled.";
                        if (got != f.Sha256)
                        {
                            File.Delete(part);
                            return "The download of " + name + " did not match its published SHA-256 checksum, so it was deleted.";
                        }
                    }
                    if (File.Exists(target)) File.Delete(target);
                    File.Move(part, target);
                    return null;
                }
                catch (WebException wex)
                {
                    Net.Redirected(Hub.Api + "/" + repo + "/resolve/main/" + EscapePath(f.Path), wex);
                    HttpWebResponse hr = wex.Response as HttpWebResponse;
                    if (hr != null && ((int)hr.StatusCode == 401 || (int)hr.StatusCode == 403))
                        return "Hugging Face refused the download (the model may be gated and need a login on huggingface.co).";
                    if (hr != null && (int)hr.StatusCode == 416)
                    {
                        long total = RangeTotal(hr.Headers["Content-Range"]);
                        try { File.Delete(part); } catch { }
                        if (f.Size > 0 && total > 0 && total != f.Size) return Changed(name);
                        continue;
                    }
                    if (hr == null && unreachable < 120)
                    {
                        unreachable++;
                        attempt--;
                        Status = "Waiting for the connection";
                        if (progress != null) progress(this);
                        for (int i = 0; i < 60 && !Cancel; i++) System.Threading.Thread.Sleep(250);
                        continue;
                    }
                    if (attempt == 5) return "Download failed: " + wex.Message;
                    System.Threading.Thread.Sleep(1500 * (attempt + 1));
                }
                catch (IOException ex)
                {
                    int code = ex.HResult & 0xFFFF;
                    if (code == 112 || code == 39)
                    {
                        try { File.Delete(part); } catch { }
                        return "The disk ran out of space while downloading " + name + ". The unfinished file was removed to free the space again.";
                    }
                    if (attempt == 5) return "Download failed: " + ex.Message;
                    System.Threading.Thread.Sleep(1500 * (attempt + 1));
                }
            }
            return "Download failed after several attempts.";
        }

        static string Changed(string name)
        {
            return "The size of " + name + " on Hugging Face doesn\u2019t match the list Mingent loaded, so the download was stopped. The file may have been updated: open the model again to load a fresh list.";
        }

        static long RangeTotal(string contentRange)
        {
            if (string.IsNullOrEmpty(contentRange)) return -1;
            int slash = contentRange.LastIndexOf('/');
            long v;
            if (slash < 0 || !long.TryParse(contentRange.Substring(slash + 1).Trim(), out v)) return -1;
            return v;
        }

        public static string EscapePath(string p)
        {
            string[] segs = p.Split('/');
            for (int i = 0; i < segs.Length; i++) segs[i] = Uri.EscapeDataString(segs[i]);
            return string.Join("/", segs);
        }

        public static string Sha256File(string path, Downloader d)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            {
                byte[] buf = new byte[1 << 20];
                int n;
                while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                {
                    if (d != null && d.Cancel) return null;
                    sha.TransformBlock(buf, 0, n, null, 0);
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                StringBuilder sb = new StringBuilder();
                foreach (byte b in sha.Hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    class Leftover
    {
        public string RepoId = "", Folder = "", Title = "", Key = "";
        public List<string> Files = new List<string>();
        public List<string> PartNames = new List<string>();
        public long Bytes;
        public bool CanContinue;
        public volatile bool Busy;
    }

    class DownloadJob
    {
        public string RepoId = "", RepoName = "";
        public HubVariant Variant;
        public readonly Downloader D = new Downloader();
        public volatile bool Finished, Pausing, Dropping;
        public bool Paused;
        public string Error, LocalPath;
        public int Progress;
        public string Text = "Starting...";
        public bool Verified;

        public string Status { get { return Pausing ? "Pausing..." : Dropping || D.Cancel ? "Cancelling..." : Text; } }

        public string Title { get { return RepoName + (Variant != null && Variant.Quant.Length > 0 ? " " + Variant.Name : ""); } }

        public bool Is(string repoId, HubVariant v)
        {
            return v != null && Variant != null && string.Equals(RepoId, repoId, StringComparison.OrdinalIgnoreCase) && Variant.Label == v.Label;
        }
    }

    static class ModelDownloads
    {
        static readonly object gate = new object();
        static readonly List<DownloadJob> jobs = new List<DownloadJob>();
        public static event Action<DownloadJob> Changed;

        public static List<DownloadJob> All() { lock (gate) return new List<DownloadJob>(jobs); }

        public static List<DownloadJob> Active() { lock (gate) return jobs.FindAll(delegate (DownloadJob j) { return !j.Finished; }); }

        public static List<DownloadJob> Listed() { lock (gate) return jobs.FindAll(delegate (DownloadJob j) { return !j.Finished || j.Paused; }); }

        public static void Pause(DownloadJob j)
        {
            if (j == null || j.Finished || j.Dropping) return;
            j.Pausing = true;
            j.D.Cancel = true;
            Raise(j);
        }

        public static void Resume(DownloadJob j)
        {
            lock (gate)
            {
                if (j == null || !j.Paused) return;
                j.Paused = false;
                j.Pausing = false;
                j.Error = null;
                j.D.Cancel = false;
                j.Text = "Resuming...";
                j.Finished = false;
            }
            Raise(j);
            Thread t = new Thread(delegate () { Run(j); });
            t.IsBackground = true;
            t.Start();
        }

        public static void Drop(DownloadJob j)
        {
            if (j == null) return;
            if (!j.Finished)
            {
                j.Pausing = false;
                j.Dropping = true;
                j.D.Cancel = true;
                Raise(j);
                return;
            }
            if (!j.Paused) return;
            j.Paused = false;
            Downloader.Discard(j.RepoId, j.Variant);
            j.Error = j.Text = "Cancelled.";
            Raise(j);
        }

        public static DownloadJob Find(string repoId, HubVariant v)
        {
            lock (gate)
                for (int i = jobs.Count - 1; i >= 0; i--)
                    if (jobs[i].Is(repoId, v)) return jobs[i];
            return null;
        }

        public static long PendingBytes()
        {
            long n = 0;
            foreach (DownloadJob j in Listed())
            {
                long total = j.D.Total > 0 ? j.D.Total : (j.Variant != null ? j.Variant.TotalBytes : 0);
                n += Math.Max(0, total - j.D.Done);
            }
            return n;
        }

        public static void PauseAll() { foreach (DownloadJob j in Active()) Pause(j); }

        static readonly Regex PartName = new Regex(@"-(\d{5})-of-(\d{5})\.gguf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static List<Leftover> Leftovers()
        {
            List<Leftover> res = new List<Leftover>();
            HashSet<string> busy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DownloadJob j in Listed())
                foreach (string t in Downloader.Targets(j.RepoId, j.Variant))
                    try { busy.Add(System.IO.Path.GetFullPath(t)); } catch { }
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in ModelLibrary.OwnRoots())
            {
                string[] owners;
                try { if (!Directory.Exists(root)) continue; owners = Directory.GetDirectories(root); } catch { continue; }
                foreach (string od in owners)
                {
                    string[] repos;
                    try { repos = Directory.GetDirectories(od); } catch { continue; }
                    foreach (string rd in repos)
                    {
                        string dir;
                        try { dir = System.IO.Path.GetFullPath(rd); } catch { continue; }
                        if (!seen.Add(dir)) continue;
                        string[] parts;
                        try { parts = Directory.GetFiles(dir, "*.gguf.part"); } catch { continue; }
                        if (parts.Length == 0) continue;
                        Array.Sort(parts, StringComparer.OrdinalIgnoreCase);
                        Dictionary<string, Leftover> units = new Dictionary<string, Leftover>(StringComparer.OrdinalIgnoreCase);
                        List<Leftover> order = new List<Leftover>();
                        List<string> projs = new List<string>();
                        string repoId = System.IO.Path.GetFileName(od) + "/" + System.IO.Path.GetFileName(dir);
                        foreach (string p in parts)
                        {
                            string target = p.Substring(0, p.Length - 5);
                            if (busy.Contains(target)) continue;
                            string name = System.IO.Path.GetFileName(target);
                            if (ModelTraits.IsProjectorName(name)) { projs.Add(p); continue; }
                            string key = PartName.Replace(name, ".gguf");
                            Leftover u;
                            if (!units.TryGetValue(key, out u))
                            {
                                u = new Leftover();
                                u.Key = key;
                                units[key] = u;
                                order.Add(u);
                            }
                            u.Files.Add(p);
                            u.PartNames.Add(name);
                        }
                        if (order.Count == 0 && projs.Count > 0)
                        {
                            Leftover u = new Leftover();
                            u.Key = System.IO.Path.GetFileName(projs[0].Substring(0, projs[0].Length - 5));
                            u.Title = new HubRepo { Id = repoId }.Name + " image support";
                            order.Add(u);
                        }
                        if (order.Count == 0) continue;
                        foreach (string p in projs) { order[0].Files.Add(p); order[0].PartNames.Add(System.IO.Path.GetFileName(p.Substring(0, p.Length - 5))); }
                        foreach (Leftover u in order)
                        {
                            if (PartName.IsMatch(u.PartNames[0]))
                                try
                                {
                                    foreach (string f in Directory.GetFiles(dir, "*.gguf"))
                                        if (PartName.IsMatch(f) && string.Equals(PartName.Replace(System.IO.Path.GetFileName(f), ".gguf"), u.Key, StringComparison.OrdinalIgnoreCase) && !busy.Contains(f)) u.Files.Add(f);
                                }
                                catch { }
                            foreach (string f in u.Files) try { u.Bytes += new FileInfo(f).Length; } catch { }
                            u.RepoId = repoId;
                            u.Folder = dir;
                            string quant = Gguf.QuantName(null, u.Key);
                            if (u.Title.Length == 0) u.Title = new HubRepo { Id = repoId }.Name + (quant.Length > 0 ? " " + quant : "");
                            u.CanContinue = Downloader.InCurrentRoot(dir);
                            res.Add(u);
                        }
                    }
                }
            }
            return res;
        }

        public static HubVariant Match(Leftover u, List<HubVariant> vs)
        {
            foreach (HubVariant v in vs)
                foreach (string n in u.PartNames)
                    if (Downloader.Owns(v, n)) return v;
            HubVariant any = null;
            foreach (HubVariant v in vs)
            {
                if (v.Projector == null || !u.PartNames.Exists(delegate (string n) { return string.Equals(n, Downloader.NameOf(v.Projector), StringComparison.OrdinalIgnoreCase); })) continue;
                if (Downloader.Complete(u.RepoId, v)) return v;
                if (any == null) any = v;
            }
            return any;
        }

        public static void Forget(Leftover u)
        {
            foreach (string f in u.Files)
                try { if (File.Exists(f) && !RecycleBin.Send(f)) File.Delete(f); } catch { }
            try { if (Directory.Exists(u.Folder) && Directory.GetFileSystemEntries(u.Folder).Length == 0) Directory.Delete(u.Folder); } catch { }
            ModelLibrary.Forget();
        }

        static void Raise(DownloadJob j)
        {
            Action<DownloadJob> h = Changed;
            if (h == null) return;
            try { h(j); } catch { }
        }

        public static DownloadJob Start(HubRepo repo, HubVariant v)
        {
            DownloadJob job;
            lock (gate)
            {
                foreach (DownloadJob j in jobs) if (!j.Finished && j.Is(repo.Id, v)) return j;
                jobs.RemoveAll(delegate (DownloadJob j) { return j.Finished && j.Is(repo.Id, v); });
                job = new DownloadJob();
                job.RepoId = repo.Id;
                job.RepoName = repo.Name;
                job.Variant = v;
                jobs.Add(job);
                int finished = 0;
                foreach (DownloadJob j in jobs) if (j.Finished) finished++;
                while (finished > 20)
                {
                    int k = jobs.FindIndex(delegate (DownloadJob j) { return j.Finished; });
                    if (k < 0) break;
                    jobs.RemoveAt(k);
                    finished--;
                }
            }
            Raise(job);
            Thread t = new Thread(delegate () { Run(job); });
            t.IsBackground = true;
            t.Start();
            return job;
        }

        static string Eta(double seconds)
        {
            if (seconds < 60) return (int)Math.Ceiling(seconds) + " s";
            if (seconds < 3600) return (int)Math.Ceiling(seconds / 60) + " min";
            int h = (int)(seconds / 3600), m = (int)((seconds - h * 3600) / 60);
            return h + " h " + m + " min";
        }

        static void Run(DownloadJob job)
        {
            long lastBytes = -1;
            DateTime lastTime = DateTime.UtcNow, lastRaise = DateTime.MinValue;
            double rate = 0;
            string err;
            try
            {
                err = job.D.Download(job.RepoId, job.Variant, delegate (Downloader x)
                {
                    long done = x.Done, total = Math.Max(1, x.Total);
                    DateTime now = DateTime.UtcNow;
                    double dt = (now - lastTime).TotalSeconds;
                    if (lastBytes < 0 || done < lastBytes) { lastBytes = done; lastTime = now; }
                    else if (dt >= 1.0)
                    {
                        double r = (done - lastBytes) / dt;
                        rate = rate <= 0 ? r : rate * 0.7 + r * 0.3;
                        lastBytes = done;
                        lastTime = now;
                    }
                    string st = x.Status ?? "";
                    string text;
                    if (st.StartsWith("Verifying", StringComparison.Ordinal)) text = "Checking the SHA-256 checksum...";
                    else if (st.StartsWith("Checking", StringComparison.Ordinal)) text = "Checking the files already on disk...";
                    else
                    {
                        text = ModelCatalog.Size(done) + " of " + ModelCatalog.Size(total);
                        if (rate > 1024)
                        {
                            text += ", " + ModelCatalog.Size((long)rate) + "/s";
                            double left = (total - done) / rate;
                            if (left >= 1) text += ", " + Eta(left) + " left";
                        }
                    }
                    job.Progress = (int)Math.Min(1000, done * 1000 / total);
                    job.Text = text;
                    if ((now - lastRaise).TotalMilliseconds >= 250 || st != "Downloading") { lastRaise = now; Raise(job); }
                });
            }
            catch (Exception ex) { err = "The download failed: " + ex.Message; }
            if (err == "Cancelled." && job.Pausing && !job.Dropping)
            {
                job.Pausing = false;
                job.Paused = true;
                job.Text = "Paused, " + ModelCatalog.Size(job.D.Done) + " of " + ModelCatalog.Size(Math.Max(job.D.Done, job.D.Total));
                job.Finished = true;
                Raise(job);
                return;
            }
            if (err == "Cancelled." && job.Dropping)
            {
                job.Dropping = false;
                Downloader.Discard(job.RepoId, job.Variant);
            }
            if (err == null)
            {
                List<LocalModel> have;
                try { have = ModelLibrary.Scan(true); } catch { have = new List<LocalModel>(); }
                Downloader.Leave(job.RepoId);
                job.LocalPath = ModelLibrary.LocalPathFor(job.RepoId, job.Variant, have);
                bool all = true;
                foreach (HubFile f in job.Variant.Files) if (f.Sha256.Length == 0) all = false;
                job.Verified = all;
                job.Text = all ? "Downloaded and verified" : "Downloaded (no checksum to verify)";
            }
            else
            {
                job.Error = err;
                job.Text = err;
            }
            job.Progress = 1000;
            job.Finished = true;
            Raise(job);
        }
    }
}
