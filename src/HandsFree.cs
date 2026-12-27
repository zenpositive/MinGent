using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    interface ICapture : IDisposable
    {
        string Start();
    }

    sealed class EchoFreeMic : ICapture
    {
        [ComImport, Guid("d8ad0f58-5494-4102-97c5-ec798e59bcf4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMediaObject
        {
            [PreserveSig] int GetStreamCount(out int inputs, out int outputs);
            [PreserveSig] int GetInputStreamInfo(int stream, out int flags);
            [PreserveSig] int GetOutputStreamInfo(int stream, out int flags);
            [PreserveSig] int GetInputType(int stream, int index, IntPtr type);
            [PreserveSig] int GetOutputType(int stream, int index, IntPtr type);
            [PreserveSig] int SetInputType(int stream, IntPtr type, int flags);
            [PreserveSig] int SetOutputType(int stream, ref MediaType type, int flags);
            [PreserveSig] int GetInputCurrentType(int stream, IntPtr type);
            [PreserveSig] int GetOutputCurrentType(int stream, IntPtr type);
            [PreserveSig] int GetInputSizeInfo(int stream, out int size, out int lookahead, out int align);
            [PreserveSig] int GetOutputSizeInfo(int stream, out int size, out int align);
            [PreserveSig] int GetInputMaxLatency(int stream, out long latency);
            [PreserveSig] int SetInputMaxLatency(int stream, long latency);
            [PreserveSig] int Flush();
            [PreserveSig] int Discontinuity(int stream);
            [PreserveSig] int AllocateStreamingResources();
            [PreserveSig] int FreeStreamingResources();
            [PreserveSig] int GetInputStatus(int stream, out int flags);
            [PreserveSig] int ProcessInput(int stream, IntPtr buffer, int flags, long time, long length);
            [PreserveSig] int ProcessOutput(int flags, int count, ref OutputBuffer buffers, out int status);
            [PreserveSig] int Lock(int locked);
        }

        [ComImport, Guid("59eff8b9-938c-4a26-82f2-95cb84cdc837"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMediaBuffer
        {
            [PreserveSig] int SetLength(int length);
            [PreserveSig] int GetMaxLength(out int max);
            [PreserveSig] int GetBufferAndLength(IntPtr buffer, IntPtr length);
        }

        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetAt(int index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
            [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
            [PreserveSig] int Commit();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MediaType
        {
            public Guid Major, Sub;
            public int FixedSize, Temporal, SampleSize;
            public Guid FormatType;
            public IntPtr Unknown;
            public int FormatSize;
            public IntPtr Format;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct OutputBuffer
        {
            public IntPtr Buffer;
            public int Status;
            public long Time, Length;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey
        {
            public Guid Format;
            public int Id;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        struct PropVariant
        {
            [FieldOffset(0)] public short Type;
            [FieldOffset(8)] public int Value;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WaveFormat
        {
            public short Tag, Channels;
            public int Rate, BytesPerSecond;
            public short Align, Bits, Extra;
        }

        [ComVisible(true)]
        sealed class Buffer : IMediaBuffer
        {
            public readonly IntPtr Data;
            public readonly int Max;
            public int Length;
            public Buffer(int max) { Max = max; Data = Marshal.AllocHGlobal(max); }
            public int SetLength(int length) { if (length < 0 || length > Max) return unchecked((int)0x80070057); Length = length; return 0; }
            public int GetMaxLength(out int max) { max = Max; return 0; }
            public int GetBufferAndLength(IntPtr buffer, IntPtr length)
            {
                if (buffer != IntPtr.Zero) Marshal.WriteIntPtr(buffer, Data);
                if (length != IntPtr.Zero) Marshal.WriteInt32(length, Length);
                return 0;
            }
            public void Free() { Marshal.FreeHGlobal(Data); }
        }

        static readonly Guid Dsp = new Guid("745057c7-f353-4f2d-a7ee-58434477730e");
        static readonly Guid Keys = new Guid("6f52c567-0360-4bd2-9617-ccbf1421c939");
        static readonly Guid AudioMajor = new Guid("73647561-0000-0010-8000-00aa00389b71");
        static readonly Guid Pcm = new Guid("00000001-0000-0010-8000-00aa00389b71");
        static readonly Guid WaveFormatEx = new Guid("05589f81-c356-11ce-bf01-00aa0055595a");
        const int SystemMode = 2, SourceMode = 3;

        readonly Action<short[]> sink;
        Thread pump;
        volatile bool running;
        string failure;
        SilentOutput keepAlive;
        readonly ManualResetEvent ready = new ManualResetEvent(false);

        public EchoFreeMic(Action<short[]> sink) { this.sink = sink; }

        public static volatile bool Broken;

        public string Start()
        {
            if (Broken) return "unavailable";
            keepAlive = SilentOutput.Open();
            running = true;
            pump = new Thread(Run);
            pump.IsBackground = true;
            pump.Name = "Echo-free microphone";
            pump.SetApartmentState(ApartmentState.MTA);
            pump.Start();
            if (!ready.WaitOne(5000)) { failure = "The echo-free microphone did not start."; running = false; }
            if (failure != null) { Broken = true; running = false; if (keepAlive != null) { keepAlive.Dispose(); keepAlive = null; } return failure; }
            return null;
        }

        static void Set(IPropertyStore props, int id, short type, int value)
        {
            PropertyKey k = new PropertyKey();
            k.Format = Keys;
            k.Id = id;
            PropVariant v = new PropVariant();
            v.Type = type;
            v.Value = value;
            int hr = props.SetValue(ref k, ref v);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        }

        void Run()
        {
            object dsp = null;
            IMediaObject media = null;
            Buffer buffer = null;
            IntPtr bufferPtr = IntPtr.Zero;
            bool streaming = false;
            try
            {
                Type t = Type.GetTypeFromCLSID(Dsp);
                dsp = Activator.CreateInstance(t);
                media = (IMediaObject)dsp;
                IPropertyStore props = (IPropertyStore)dsp;
                Set(props, SystemMode, 3, 0);
                Set(props, SourceMode, 11, -1);
                WaveFormat w = new WaveFormat();
                w.Tag = 1;
                w.Channels = 1;
                w.Rate = MicCapture.Rate;
                w.Bits = 16;
                w.Align = 2;
                w.BytesPerSecond = MicCapture.Rate * 2;
                MediaType mt = new MediaType();
                mt.Major = AudioMajor;
                mt.Sub = Pcm;
                mt.FixedSize = 1;
                mt.SampleSize = 2;
                mt.FormatType = WaveFormatEx;
                mt.FormatSize = Marshal.SizeOf(typeof(WaveFormat));
                mt.Format = Marshal.AllocCoTaskMem(mt.FormatSize);
                Marshal.StructureToPtr(w, mt.Format, false);
                int hr = media.SetOutputType(0, ref mt, 0);
                Marshal.FreeCoTaskMem(mt.Format);
                if (hr < 0) Marshal.ThrowExceptionForHR(hr);
                hr = media.AllocateStreamingResources();
                if (hr < 0) Marshal.ThrowExceptionForHR(hr);
                streaming = true;
                buffer = new Buffer(MicCapture.Rate * 2);
                bufferPtr = Marshal.GetComInterfaceForObject(buffer, typeof(IMediaBuffer));
            }
            catch (Exception e)
            {
                failure = "The echo-free microphone is not available: " + e.Message;
                ready.Set();
                Release(media, dsp, buffer, bufferPtr, streaming);
                return;
            }
            ready.Set();
            try
            {
                while (running)
                {
                    bool more;
                    do
                    {
                        buffer.Length = 0;
                        OutputBuffer ob = new OutputBuffer();
                        ob.Buffer = bufferPtr;
                        int status;
                        int hr = media.ProcessOutput(0, 1, ref ob, out status);
                        if (hr < 0) { Thread.Sleep(20); break; }
                        more = (ob.Status & 0x01000000) != 0;
                        if (buffer.Length >= 2)
                        {
                            short[] s = new short[buffer.Length / 2];
                            Marshal.Copy(buffer.Data, s, 0, s.Length);
                            try { sink(s); } catch { }
                        }
                        if (hr == 1 || buffer.Length == 0) break;
                    }
                    while (more && running);
                    Thread.Sleep(10);
                }
            }
            catch { }
            Release(media, dsp, buffer, bufferPtr, streaming);
        }

        static void Release(IMediaObject media, object dsp, Buffer buffer, IntPtr bufferPtr, bool streaming)
        {
            try { if (streaming && media != null) media.FreeStreamingResources(); } catch { }
            if (bufferPtr != IntPtr.Zero) Marshal.Release(bufferPtr);
            if (dsp != null) { try { Marshal.FinalReleaseComObject(dsp); } catch { } }
            if (buffer != null) buffer.Free();
        }

        public void Dispose()
        {
            running = false;
            Thread t = pump;
            if (t != null && t != Thread.CurrentThread) { try { t.Join(2000); } catch { } }
            pump = null;
            SilentOutput k = keepAlive;
            keepAlive = null;
            if (k != null) k.Dispose();
        }
    }

    sealed class SilentOutput : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEHDR { public IntPtr lpData; public int dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public int dwFlags, dwLoops; public IntPtr lpNext, reserved; }

        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int device, ref WAVEFORMATEX fmt, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        const int Rate = 16000, Samples = 3200, Count = 3;
        static readonly int HdrSize = Marshal.SizeOf(typeof(WAVEHDR));
        static readonly int FlagsAt = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags");

        IntPtr handle;
        readonly IntPtr[] headers = new IntPtr[Count], data = new IntPtr[Count];
        Thread pump;
        volatile bool running;

        public static SilentOutput Open()
        {
            SilentOutput o = new SilentOutput();
            WAVEFORMATEX f = new WAVEFORMATEX();
            f.wFormatTag = 1;
            f.nChannels = 1;
            f.nSamplesPerSec = Rate;
            f.wBitsPerSample = 16;
            f.nBlockAlign = 2;
            f.nAvgBytesPerSec = Rate * 2;
            if (waveOutOpen(out o.handle, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) return null;
            for (int i = 0; i < Count; i++)
            {
                o.data[i] = Marshal.AllocHGlobal(Samples * 2);
                Marshal.Copy(new byte[Samples * 2], 0, o.data[i], Samples * 2);
                o.headers[i] = Marshal.AllocHGlobal(HdrSize);
                WAVEHDR h = new WAVEHDR();
                h.lpData = o.data[i];
                h.dwBufferLength = Samples * 2;
                Marshal.StructureToPtr(h, o.headers[i], false);
                waveOutPrepareHeader(o.handle, o.headers[i], HdrSize);
                waveOutWrite(o.handle, o.headers[i], HdrSize);
            }
            o.running = true;
            o.pump = new Thread(o.Pump);
            o.pump.IsBackground = true;
            o.pump.Name = "Silent output";
            o.pump.Start();
            return o;
        }

        void Pump()
        {
            while (running)
            {
                for (int i = 0; i < Count && running; i++)
                    if ((Marshal.ReadInt32(headers[i], FlagsAt) & 1) != 0)
                    {
                        Marshal.WriteInt32(headers[i], FlagsAt, Marshal.ReadInt32(headers[i], FlagsAt) & ~1);
                        waveOutWrite(handle, headers[i], HdrSize);
                    }
                Thread.Sleep(40);
            }
        }

        public void Dispose()
        {
            running = false;
            Thread t = pump;
            if (t != null && t != Thread.CurrentThread) { try { t.Join(500); } catch { } }
            if (handle != IntPtr.Zero)
            {
                waveOutReset(handle);
                for (int i = 0; i < Count; i++) if (headers[i] != IntPtr.Zero) waveOutUnprepareHeader(handle, headers[i], HdrSize);
                waveOutClose(handle);
                handle = IntPtr.Zero;
            }
            for (int i = 0; i < Count; i++)
            {
                if (headers[i] != IntPtr.Zero) { Marshal.FreeHGlobal(headers[i]); headers[i] = IntPtr.Zero; }
                if (data[i] != IntPtr.Zero) { Marshal.FreeHGlobal(data[i]); data[i] = IntPtr.Zero; }
            }
        }
    }

    static class Talk
    {
        static readonly Regex Clean = new Regex(@"[^\p{L}\p{N}' ]+", RegexOptions.CultureInvariant);
        static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.CultureInvariant);
        static readonly Dictionary<string, HashSet<string>> Hanging = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        static Talk()
        {
            foreach (string l in new[] {
                "en and but or so because then um uh erm er like the a an to of with for if that which my your our is are was were i we you it's also plus",
                "fi ja tai mutta ett\u00E4 koska kun jos eli niin vaikka sek\u00E4 sitten niinku tota se ne joka mik\u00E4 on ett\u00E4s eik\u00E4",
                "de und oder aber weil dass wenn mit f\u00FCr der die das den dem ein eine einen dann also von zu im am ich wir",
                "fr et ou mais parce que si avec pour le la les un une des du de donc alors qui je il sur dans",
                "es y o pero porque que si con para el la los las un una de del entonces en mi",
                "it e o ma perch\u00E9 che se con per il lo la gli un una di del quindi in",
                "pt e ou mas porque que se com para o a os as um uma de do da ent\u00E3o em",
                "sv och eller men att f\u00F6r med om den det en ett som s\u00E5 av till jag vi",
                "nl en of maar omdat dat als met voor de het een van dus ik we",
                "pl i lub ale bo \u017Ce je\u015Bli z dla w na wi\u0119c \u017Ceby kt\u00F3ry" })
            {
                string[] w = l.Split(' ');
                HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 1; i < w.Length; i++) set.Add(w[i]);
                Hanging[w[0]] = set;
            }
        }

        static readonly HashSet<string> Nods = new HashSet<string>((
            "yeah|yes|yep|yup|ok|okay|right|mm hmm|mm hm|mhm|uh huh|aha|ahaa|ah|oh|i see|got it|sure|cool|nice|good|great|wow|perfect|alright|all right|yeah yeah|ok ok|okay okay|yes yes|exactly|true|fine|interesting|"
            + "joo|juu|jep|jees|niin|aivan|aijaa|ai jaa|okei|selv\u00E4|hyv\u00E4|kyll\u00E4|just joo|no niin|vai niin|kiva|hienoa|joo joo|"
            + "ja|genau|ach so|achso|alles klar|gut|stimmt|klar|jaja|ja ja|richtig|verstehe|oui|ouais|d'accord|bien|tr\u00E8s bien|ah bon|je vois|exactement|voil\u00E0|super|"
            + "s\u00ED|si|vale|claro|ya|de acuerdo|muy bien|exacto|entiendo|s\u00EC|va bene|certo|esatto|capito|bene|giusto|sim|t\u00E1|t\u00E1 bom|entendi|beleza|isso|"
            + "jo|precis|okej|just det|bra|jag f\u00F6rst\u00E5r|precies|ok\u00E9|goed|klopt|tak|jasne|dobrze|rozumiem|no tak").Split('|'), StringComparer.Ordinal);

        public static bool Nod(string text) { return Nods.Contains(Plain(text)); }
        static readonly HashSet<string> StopWords = new HashSet<string>(new[] { "stop", "stop it", "stop that", "stop now", "stop working", "cancel", "cancel that", "cancel it" });
        static readonly HashSet<string> OffWords = new HashSet<string>(new[] { "stop listening", "stop voice mode", "end voice mode", "exit voice mode", "turn off voice mode", "voice mode off", "stop hands free", "turn off hands free", "hands free off", "end hands free", "exit hands free" });
        static readonly HashSet<string> NoiseWords = new HashSet<string>(new[] { "", "you", "thanks for watching", "thank you for watching", "subtitles by the amara org community", "uh", "um", "hmm", "mm", "mhm" });
        static readonly string[] Yes = { "yes", "yeah", "yep", "yup", "sure", "ok", "okay", "allow", "allow it", "go ahead", "do it", "yes please", "approve", "go for it", "yes go ahead", "yes do it" };
        static readonly string[] No = { "no", "nope", "deny", "don't", "do not", "no thanks", "no thank you", "don't do it", "don't allow" };
        static readonly string[] Always = { "always", "allow always", "always allow", "yes always" };
        static readonly HashSet<string> Picking = new HashSet<string>(("the a an option number choice answer take pick choose choosing select use using go with i i'll i'd let's want would like please that this is it to ok okay yes yeah um uh one last").Split(' '));
        static readonly string[][] Ordinals = {
            new[] { "first", "one", "1" }, new[] { "second", "two", "2" }, new[] { "third", "three", "3" }, new[] { "fourth", "four", "4" }, new[] { "fifth", "five", "5" },
            new[] { "sixth", "six", "6" }, new[] { "seventh", "seven", "7" }, new[] { "eighth", "eight", "8" }, new[] { "ninth", "nine", "9" }, new[] { "tenth", "ten", "10" } };

        public static string Plain(string text)
        {
            string t = Clean.Replace((text ?? "").ToLowerInvariant().Replace('-', ' ').Replace('\u2019', '\''), " ");
            return Spaces.Replace(t, " ").Trim();
        }

        public static bool Unfinished(string text, string lang)
        {
            string t = (text ?? "").TrimEnd();
            if (t.Length == 0) return false;
            char last = t[t.Length - 1];
            if (",;:\u2013\u2014-".IndexOf(last) >= 0) return true;
            string p = Plain(t);
            int sp = p.LastIndexOf(' ');
            string word = sp >= 0 ? p.Substring(sp + 1) : p;
            HashSet<string> set;
            return Hanging["en"].Contains(word) && (lang == "en" || !Hanging.ContainsKey(lang ?? "")) || Hanging.TryGetValue(lang ?? "", out set) && set.Contains(word);
        }

        public static bool Noise(string text) { return NoiseWords.Contains(Plain(text)); }

        public static bool Stop(string text, string lang) { string p = Plain(text); return StopWords.Contains(p) || Phrases.Heard(lang, 4, p); }

        public static bool Off(string text) { return OffWords.Contains(Plain(text)); }

        public static int Decision(string text, string lang)
        {
            string p = Plain(text);
            if (Array.IndexOf(Always, p) >= 0) return 2;
            if (Array.IndexOf(Yes, p) >= 0) return 1;
            if (Array.IndexOf(No, p) >= 0) return 0;
            if (Phrases.Heard(lang, 3, p)) return 2;
            if (Phrases.Heard(lang, 1, p)) return 1;
            if (Phrases.Heard(lang, 2, p)) return 0;
            return -1;
        }

        public static int Choice(string text, int count, string lang)
        {
            string p = Plain(text);
            string[] w = p.Split(' ');
            if (w.Length == 0 || w.Length > 5) return -1;
            if (Array.IndexOf(w, "last") >= 0 && count > 0) return count - 1;
            int n = Math.Min(count, Ordinals.Length);
            foreach (string x in w) if (!Picking.Contains(x) && Phrases.Ordinal(lang, x) < 0 && !Array.Exists(Ordinals, delegate(string[] o) { return Array.IndexOf(o, x) >= 0; })) return -1;
            for (int i = 0; i < n; i++)
                if (Array.IndexOf(w, Ordinals[i][0]) >= 0 || Array.IndexOf(w, Ordinals[i][2]) >= 0) return i;
            for (int i = 1; i < n; i++)
                if (Array.IndexOf(w, Ordinals[i][1]) >= 0) return i;
            int named = Phrases.Ordinal(lang, p);
            if (named >= 0 && named < count) return named;
            int one = Array.IndexOf(w, "one");
            if (one == 0 || (one > 0 && (w[one - 1] == "number" || w[one - 1] == "option" || w[one - 1] == "choice"))) return 0;
            return -1;
        }
    }

    static class Cues
    {
        static short[] Make(bool rising)
        {
            int rate = 24000, note = rate * 9 / 100, gap = rate * 3 / 100;
            double[] f = rising ? new[] { 660.0, 990.0 } : new[] { 880.0, 587.0 };
            short[] pcm = new short[note * 2 + gap];
            for (int n = 0; n < 2; n++)
            {
                int at = n * (note + gap);
                for (int i = 0; i < note; i++)
                {
                    double env = Math.Min(1.0, i / (rate * 0.006)) * Math.Exp(-4.0 * i / note);
                    double v = Math.Sin(2 * Math.PI * f[n] * i / rate) + 0.18 * Math.Sin(4 * Math.PI * f[n] * i / rate);
                    pcm[at + i] = (short)(v * env * 0.11 * 32767);
                }
            }
            return pcm;
        }

        static readonly short[] Up = Make(true), Down = Make(false);

        public static void Play(bool listening)
        {
            short[] pcm = listening ? Up : Down;
            ThreadPool.QueueUserWorkItem(delegate { try { using (PcmStream s = new PcmStream()) { s.Write(pcm, 24000, 1, delegate { return true; }); s.Drain(delegate { return true; }); } } catch { } });
        }
    }
}
