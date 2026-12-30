using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class MediaPlan
    {
        public sealed class Clip
        {
            public string Kind, Path, Fit = "contain", Label;
            public double From, Length, Start, Volume = 1, FadeIn, FadeOut, ShowFrom = -1, ShowTo, Speed = 1, Lead, Lag;
            public string Enter = "cut";
            public double[] CropA, CropB, Focus;
            public double[][] View;
            public Grade Grade;
            public bool Mute, Clean, Mirror, Back, Disguise;
            public string[] Frames;
            public double Rate = 24;
            public int Turn;
            public double[] Crop, Cell;
            public double[][] Way;
            public double Hold;
            public Touch Touch;
            public Keyed Key;
            public List<Beside> Others;
            public List<double[]> Bleeps;
            public string Mic;
            public MediaInfo MicInfo;
            public Step MicStep;
            public double MicAt = -1;

            public Clip Part(double from, double length)
            {
                Clip c = (Clip)MemberwiseClone();
                c.From = from;
                c.Length = length;
                c.Lead = c.Lag = c.FadeIn = c.FadeOut = c.Hold = 0;
                if (View != null) c.View = (double[][])View.Clone();
                double later = (from - From) / Speed;
                if (Others != null) c.Others = Others.ConvertAll(delegate(Beside o) { Beside n = o.Same(); n.Clip = o.Clip.Part(o.Step != null ? from - o.Step.At(from) : o.Clip.From + later * o.Clip.Speed, length / Speed * o.Clip.Speed); return n; });
                if (Key != null && Key.Behind != null && Key.Behind.Kind == "video") { c.Key = Key.Same(); c.Key.Later += later; }
                return c;
            }

            public bool Changed { get { return Touch != null && Touch.Any || Back || Key != null || Others != null || Way != null || Mic != null || Bleeps != null || Hold > 0 || Disguise; } }

            public double Source(double t)
            {
                double x = (t - Start) * Speed;
                return Back ? Math.Max(From, From + Length * Speed - Math.Max(0, x)) : From + x;
            }
            public MediaInfo Info;
            public Bitmap Picture;
        }

        public sealed class Beside
        {
            public Clip Clip;
            public string Place = "";
            public double Size;
            public bool Round, Sync;
            public Step Step;
            public RectangleF Box;
            public Beside Same() { return (Beside)MemberwiseClone(); }
        }

        public sealed class Logo
        {
            public string Path, Place = "";
            public double Size, See = 1, From, To = 1e9;
            public Bitmap Picture;
            public Point At;
        }

        public sealed class Sound
        {
            public string Path;
            public double At, Volume = 1, FadeIn, FadeOut;
            public float[] Data;
            public bool Voice, Own;
        }

        public sealed class Step
        {
            public double Begin, Off, Rate;

            public double At(double t) { return Off + Rate * (t - Begin); }
        }

        public sealed class Track
        {
            public string Path;
            public double At, From, Length, Volume = 1, In, Out;
            public List<double[]> Quiet;

            public double Still(double t)
            {
                if (Quiet != null) foreach (double[] q in Quiet) if (t > q[0] && t < q[1]) return 0;
                return 1;
            }
        }

        public sealed class Caption
        {
            public string Text;
            public double From, To;
        }

        public readonly List<Clip> Clips = new List<Clip>();
        public readonly List<Sound> Sounds = new List<Sound>();
        public readonly List<Track> Tracks = new List<Track>();
        public readonly List<Inset> Insets = new List<Inset>();
        public Sound Music;
        public Logo Mark;
        public List<MusicPart> MusicParts;
        public readonly List<double[]> Talk = new List<double[]>(), Told = new List<double[]>();
        public double Gain = 1, Loud = -100;
        public FilmReel Reel;
        public int Width, Height, FpsNum = 30, FpsDen = 1;
        public double Total;
        public bool AudioOnly, Plain, Raw;
        public long Bits;
        public int SoundBytes;
        public string Output;

        public void Dispose()
        {
            foreach (Clip c in Clips) if (c.Picture != null) { c.Picture.Dispose(); c.Picture = null; }
            if (Mark != null && Mark.Picture != null) { Mark.Picture.Dispose(); Mark.Picture = null; }
        }
    }

    static class MediaThread
    {
        public static T Run<T>(Func<T> work, Func<bool> cancelled)
        {
            T result = default(T);
            Exception error = null;
            Thread th = new Thread(delegate()
            {
                int co = Mf.CoInitializeEx(IntPtr.Zero, 0);
                bool started = false;
                try
                {
                    int hr = Mf.MFStartup(0x00020070, 0);
                    if (hr < 0) throw new MediaException("Windows Media Foundation is not available on this PC (Windows N editions get it with the Media Feature Pack)");
                    started = true;
                    result = work();
                }
                catch (Exception e) { error = e; }
                finally
                {
                    if (started) Mf.MFShutdown();
                    if (co >= 0) Mf.CoUninitialize();
                }
            }, 64 * 1024 * 1024);
            th.IsBackground = true;
            th.Priority = ThreadPriority.BelowNormal;
            th.SetApartmentState(ApartmentState.MTA);
            th.Start();
            th.Join();
            if (error is MediaException) throw error;
            if (error is OutOfMemoryException) throw new MediaException("ran out of memory; try a smaller size or shorter clips");
            if (error != null && Crash.Fault(error)) Program.LogError(error);
            if (error != null) throw new MediaException(error.GetType().Name + ": " + error.Message + (Crash.Fault(error) ? Crash.Place(error) : ""));
            return result;
        }
    }

    sealed class MediaWriter : IDisposable
    {
        MfSinkWriter w;
        int video = -1, audio = -1, width, height, fpsNum, fpsDen;
        public bool Hardware;

        readonly long wanted;
        readonly int soundBytes;
        bool planes;

        public MediaWriter(string path, bool hasVideo, int width, int height, int fpsNum, int fpsDen, long wanted, int soundBytes)
        {
            this.width = width; this.height = height; this.fpsNum = fpsNum; this.fpsDen = fpsDen; this.wanted = wanted; this.soundBytes = soundBytes > 0 ? soundBytes : 24000;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            Exception last = null;
            foreach (bool hw in hasVideo ? new[] { true, false } : new[] { false })
                foreach (bool flat in hasVideo && width % 2 == 0 && height % 2 == 0 ? new[] { true, false } : new[] { false })
                {
                    try { planes = flat; Open(path, ext, hasVideo, hw); Hardware = hw; return; }
                    catch (MediaException e) { last = e; Close(); try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { } }
                }
            throw last;
        }

        bool Wide { get { return Math.Max(width, height) >= 1280 || Math.Min(width, height) >= 720; } }

        void Colours(MfMediaType t)
        {
            t.SetUINT32(ref Mf.Primaries, 2);
            t.SetUINT32(ref Mf.Transfer, 5);
            t.SetUINT32(ref Mf.Matrix, Wide ? 1 : 2);
            t.SetUINT32(ref Mf.Range, 2);
        }

        void Open(string path, string ext, bool hasVideo, bool hw)
        {
            MfAttributes a;
            Mf.Check(Mf.MFCreateAttributes(out a, 3), "Media Foundation is not working");
            try
            {
                a.SetUINT32(ref Mf.Hardware, hw ? 1 : 0);
                a.SetUINT32(ref Mf.NoThrottle, 1);
                Guid box = ext == ".mp3" ? Mf.Mp3Container : Mf.Mpeg4;
                a.SetGUID(ref Mf.Container, ref box);
                Mf.Check(Mf.MFCreateSinkWriterFromURL(Path.GetFullPath(path), IntPtr.Zero, a, out w), "Windows could not create " + Path.GetFileName(path));
            }
            finally { Mf.Release(a); }
            if (hasVideo)
            {
                MfMediaType o = Mf.Type(Mf.Video, Mf.H264);
                try
                {
                    double rate = (double)fpsNum / fpsDen;
                    long bits = wanted > 0 ? wanted : (long)Math.Min(40000000, Math.Max(1500000, width * (double)height * rate * 0.14));
                    o.SetUINT32(ref Mf.Bitrate, (int)bits);
                    o.SetUINT32(ref Mf.Interlace, 2);
                    o.SetUINT64(ref Mf.FrameSize, Mf.Pack(width, height));
                    o.SetUINT64(ref Mf.FrameRate, Mf.Pack(fpsNum, fpsDen));
                    o.SetUINT64(ref Mf.PixelAspect, Mf.Pack(1, 1));
                    o.SetUINT32(ref Mf.Profile, 100);
                    if (planes) Colours(o);
                    Mf.Check(w.AddStream(o, out video), "Windows has no H.264 video encoder for this size");
                }
                finally { Mf.Release(o); }
                MfMediaType i = Mf.Type(Mf.Video, planes ? Mf.Nv12 : Mf.Rgb32);
                try
                {
                    if (planes) Colours(i);
                    i.SetUINT32(ref Mf.Interlace, 2);
                    i.SetUINT64(ref Mf.FrameSize, Mf.Pack(width, height));
                    i.SetUINT64(ref Mf.FrameRate, Mf.Pack(fpsNum, fpsDen));
                    i.SetUINT64(ref Mf.PixelAspect, Mf.Pack(1, 1));
                    i.SetUINT32(ref Mf.Stride, planes ? width : width * 4);
                    i.SetUINT32(ref Mf.Independent, 1);
                    Mf.Check(w.SetInputMediaType(video, i, null), "the video encoder does not take pictures of " + width + "x" + height);
                }
                finally { Mf.Release(i); }
            }
            if (ext != ".wav")
            {
                MfMediaType o = Mf.Type(Mf.Audio, ext == ".mp3" ? Mf.Mp3 : Mf.Aac);
                try
                {
                    if (ext != ".mp3") o.SetUINT32(ref Mf.Bits, 16);
                    o.SetUINT32(ref Mf.SampleRate, AudioSource.Rate);
                    o.SetUINT32(ref Mf.Channels, 2);
                    o.SetUINT32(ref Mf.AvgBytes, soundBytes);
                    Mf.Check(w.AddStream(o, out audio), "Windows has no " + (ext == ".mp3" ? "MP3" : "AAC") + " audio encoder");
                }
                finally { Mf.Release(o); }
                MfMediaType i = Mf.Type(Mf.Audio, Mf.Pcm);
                try
                {
                    i.SetUINT32(ref Mf.Bits, 16);
                    i.SetUINT32(ref Mf.SampleRate, AudioSource.Rate);
                    i.SetUINT32(ref Mf.Channels, 2);
                    i.SetUINT32(ref Mf.BlockAlign, 4);
                    i.SetUINT32(ref Mf.AvgBytes, AudioSource.Rate * 4);
                    Mf.Check(w.SetInputMediaType(audio, i, null), "the audio encoder does not take 48 kHz stereo sound");
                }
                finally { Mf.Release(i); }
            }
            Mf.Check(w.BeginWriting(), "Windows could not start writing the file");
        }

        static void Luma(int[] from, byte[] to, int kr, int kg, int kb, int up)
        {
            for (int x = 0; x < from.Length && x < to.Length; x++)
            {
                int q = from[x];
                to[x] = (byte)((q >> 16 & 255) * kr + (q >> 8 & 255) * kg + (q & 255) * kb + up >> 16);
            }
        }

        static void Chroma(int[] rb, int[] g, byte[] to, int ur, int ug, int half, int vg, int vb, int middle)
        {
            int left = rb[0], green = g[0];
            for (int x = 0; x + 1 < rb.Length; x += 2)
            {
                int after = rb[x + 1], next = g[x + 1], s = left + rb[x] * 2 + after, t = green + g[x] * 2 + next, red = s >> 16, blue = s & 0xFFFF;
                to[x] = (byte)(red * ur + t * ug + blue * half + middle >> 16);
                to[x + 1] = (byte)(red * half + t * vg + blue * vb + middle >> 16);
                left = after;
                green = next;
            }
        }

        void Planes(BitmapData bd, IntPtr p)
        {
            double kr = Wide ? 0.2126 : 0.299, kb = Wide ? 0.0722 : 0.114, kg = 1 - kr - kb, y = 219 / 255.0 * 65536, c = 224 / 255.0 * 8192;
            int yr = (int)Math.Round(kr * y), yb = (int)Math.Round(kb * y), yg = (int)Math.Round(y) - yr - yb, yo = (16 << 16) + 32768;
            int half = (int)Math.Round(c / 2), ur = -(int)Math.Round(kr / (2 * (1 - kb)) * c), ug = -half - ur, vb = -(int)Math.Round(kb / (2 * (1 - kr)) * c), vg = -half - vb, co = (128 << 16) + 32768;
            long from = bd.Scan0.ToInt64(), luma = p.ToInt64(), chroma = luma + (long)width * height;
            int n = width, stride = bd.Stride;
            Scaler.Share(height / 2, delegate(int a, int b)
            {
                int[] one = new int[n], two = new int[n];
                byte[] line = new byte[n];
                for (int r = a; r < b; r++)
                {
                    Marshal.Copy(new IntPtr(from + r * 2L * stride), one, 0, n);
                    Marshal.Copy(new IntPtr(from + (r * 2L + 1) * stride), two, 0, n);
                    Luma(one, line, yr, yg, yb, yo);
                    Marshal.Copy(line, 0, new IntPtr(luma + r * 2L * n), n);
                    Luma(two, line, yr, yg, yb, yo);
                    Marshal.Copy(line, 0, new IntPtr(luma + (r * 2L + 1) * n), n);
                    for (int x = 0; x < one.Length; x++) { int u = one[x], d = two[x]; one[x] = (u & 0xFF00FF) + (d & 0xFF00FF); two[x] = (u >> 8 & 255) + (d >> 8 & 255); }
                    Chroma(one, two, line, ur, ug, half, vg, vb, co);
                    Marshal.Copy(line, 0, new IntPtr(chroma + (long)r * n), n);
                }
            });
        }

        void Wait(int size)
        {
            IntPtr s = Marshal.AllocHGlobal(112);
            try
            {
                long had = -1;
                Stopwatch idle = Stopwatch.StartNew();
                while (true)
                {
                    Marshal.WriteInt32(s, 112);
                    if (w.GetStatistics(video, s) < 0) return;
                    long got = Marshal.ReadInt64(s, 48), made = Marshal.ReadInt64(s, 56);
                    if ((got - made) * size < 400000000L) return;
                    if (made != had) { had = made; idle.Restart(); }
                    else if (idle.ElapsedMilliseconds > 4000) return;
                    Thread.Sleep(3);
                }
            }
            finally { Marshal.FreeHGlobal(s); }
        }

        public void Frame(Bitmap canvas, long index)
        {
            int size = planes ? width * height * 3 / 2 : width * height * 4;
            Wait(size);
            MfBuffer b;
            Mf.Check(Mf.MFCreateMemoryBuffer(size, out b), "out of memory for a video frame");
            MfSample s = null;
            try
            {
                IntPtr p;
                int max, cur;
                Mf.Check(b.Lock(out p, out max, out cur), "a video frame buffer could not be locked");
                BitmapData bd = canvas.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try
                {
                    IntPtr row = new IntPtr(width * 4);
                    if (planes) Planes(bd, p);
                    else for (int y = 0; y < height; y++)
                        Mf.Copy(new IntPtr(p.ToInt64() + (long)y * width * 4), new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), row);
                }
                finally { canvas.UnlockBits(bd); b.Unlock(); }
                b.SetCurrentLength(size);
                Mf.Check(Mf.MFCreateSample(out s), "out of memory for a video frame");
                s.AddBuffer(b);
                long t0 = index * fpsDen * 10000000L / fpsNum, t1 = (index + 1) * fpsDen * 10000000L / fpsNum;
                s.SetSampleTime(t0);
                s.SetSampleDuration(t1 - t0);
                Mf.Check(w.WriteSample(video, s), "the video encoder stopped");
            }
            finally { Mf.Release(s); Mf.Release(b); }
        }

        public void Sound(short[] pcm, int frames, long first)
        {
            if (audio < 0 || frames <= 0) return;
            int size = frames * 4;
            MfBuffer b;
            Mf.Check(Mf.MFCreateMemoryBuffer(size, out b), "out of memory for sound");
            MfSample s = null;
            try
            {
                IntPtr p;
                int max, cur;
                Mf.Check(b.Lock(out p, out max, out cur), "a sound buffer could not be locked");
                try { Marshal.Copy(pcm, 0, p, frames * 2); }
                finally { b.Unlock(); }
                b.SetCurrentLength(size);
                Mf.Check(Mf.MFCreateSample(out s), "out of memory for sound");
                s.AddBuffer(b);
                s.SetSampleTime(first * 10000000L / AudioSource.Rate);
                s.SetSampleDuration((long)frames * 10000000L / AudioSource.Rate);
                Mf.Check(w.WriteSample(audio, s), "the audio encoder stopped");
            }
            finally { Mf.Release(s); Mf.Release(b); }
        }

        public void Finish()
        {
            Mf.Check(w.Close(), "Windows could not finish the file");
        }

        void Close()
        {
            Mf.Release(w);
            w = null;
            video = audio = -1;
        }

        public void Dispose() { Close(); }
    }

    static class MediaRender
    {
        const int Block = 4800;

        public static void Render(MediaPlan plan, Func<bool> cancelled, Action<string> phase)
        {
            string ext = Path.GetExtension(plan.Output).ToLowerInvariant();
            string tmp = plan.Output + ".part" + ext;
            if (File.Exists(tmp)) File.Delete(tmp);
            SoundLine mixer = null;
            BinaryWriter wav = null;
            MediaWriter writer = null;
            long totalAudio = (long)Math.Round(plan.Total * AudioSource.Rate);
            long audioDone = 0;
            short[] pcm = new short[Block * 2];
            float[] mix = new float[Block * 2];
            try
            {
                Level(plan, totalAudio, cancelled, phase);
                mixer = new SoundLine(plan);
                if (ext == ".wav") wav = Wav(tmp, totalAudio);
                else writer = new MediaWriter(tmp, !plan.AudioOnly, plan.Width, plan.Height, plan.FpsNum, plan.FpsDen, plan.Bits, plan.SoundBytes);
                if (!plan.AudioOnly)
                {
                    long frames = (long)Math.Ceiling(plan.Total * plan.FpsNum / plan.FpsDen - 1e-6);
                    using (Composer comp = new Composer(plan) { Ahead = true })
                    {
                        int lastPct = -1;
                        for (long k = 0; k < frames; k++)
                        {
                            if (cancelled()) throw new MediaException("stopped");
                            double t = (double)k * plan.FpsDen / plan.FpsNum;
                            writer.Frame(plan.Reel == null ? comp.Over(t, null) : comp.At(t, k), k);
                            double until = t + 0.5;
                            while (audioDone < totalAudio && audioDone < until * AudioSource.Rate)
                                audioDone += Pump(mixer, writer, null, mix, pcm, audioDone, totalAudio);
                            int pct = (int)(100 * k / Math.Max(1, frames));
                            if (pct != lastPct && pct % 5 == 0) { lastPct = pct; phase("Filming (" + pct + "%)"); }
                        }
                    }
                }
                while (audioDone < totalAudio)
                {
                    if (cancelled()) throw new MediaException("stopped");
                    audioDone += Pump(mixer, writer, wav, mix, pcm, audioDone, totalAudio);
                }
                if (writer != null) { phase("Finishing the file"); writer.Finish(); writer.Dispose(); writer = null; }
                if (wav != null) { wav.Close(); wav = null; }
                if (File.Exists(plan.Output)) File.Delete(plan.Output);
                File.Move(tmp, plan.Output);
            }
            finally
            {
                if (mixer != null) mixer.Dispose();
                if (writer != null) writer.Dispose();
                if (wav != null) wav.Close();
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { }
            }
        }

        static void Level(MediaPlan plan, long total, Func<bool> cancelled, Action<string> phase)
        {
            plan.Gain = 1;
            if (plan.Raw && plan.Total > 90) { plan.Loud = double.NaN; return; }
            phase("Setting the sound");
            LoudMeter meter = new LoudMeter();
            float[] mix = new float[Block * 2];
            using (Mixer m = new Mixer(plan))
                for (long at = 0; at < total; at += Block)
                {
                    if (cancelled()) throw new MediaException("stopped");
                    int n = (int)Math.Min(Block, total - at);
                    m.Mix(mix, at, n);
                    meter.Add(mix, 0, n);
                }
            double had = meter.Lufs;
            plan.Gain = plan.Raw ? 1 : SoundShape.Factor(had, -14, 16);
            plan.Loud = had < -70 ? -100 : had + 20 * Math.Log10(plan.Gain);
        }

        sealed class SoundLine : IDisposable
        {
            readonly Mixer mixer;
            readonly Limiter limiter;
            readonly float gain;
            readonly float[] early = new float[Limiter.Delay * 2];
            long read;
            bool begun;

            public SoundLine(MediaPlan plan) { mixer = new Mixer(plan); gain = (float)plan.Gain; limiter = new Limiter(0.87); }

            void Next(float[] x, int n)
            {
                mixer.Mix(x, read, n);
                read += n;
                if (gain != 1) for (int i = 0; i < n * 2; i++) x[i] *= gain;
                limiter.Pass(x, n);
            }

            public void Read(float[] x, int n)
            {
                if (!begun) { begun = true; Next(early, Limiter.Delay); }
                Next(x, n);
            }

            public void Dispose() { mixer.Dispose(); }
        }

        static BinaryWriter Wav(string path, long frames)
        {
            BinaryWriter w = new BinaryWriter(File.Create(path));
            long data = frames * 4;
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write((int)Math.Min(int.MaxValue, 36 + data));
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(AudioSource.Rate); w.Write(AudioSource.Rate * 4); w.Write((short)4); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write((int)Math.Min(int.MaxValue, data));
            return w;
        }

        static int Pump(SoundLine line, MediaWriter writer, BinaryWriter wav, float[] mix, short[] pcm, long at, long total)
        {
            int n = (int)Math.Min(Block, total - at);
            line.Read(mix, n);
            for (int i = 0; i < n * 2; i++) pcm[i] = (short)Math.Max(-32768, Math.Min(32767, (int)Math.Round(mix[i] * 32767f)));
            if (writer != null) writer.Sound(pcm, n, at);
            if (wav != null) for (int i = 0; i < n * 2; i++) wav.Write(pcm[i]);
            return n;
        }

        sealed class Mixer : IDisposable
        {
            const int Step = 240;
            readonly MediaPlan plan;
            readonly Dictionary<object, AudioSource> open = new Dictionary<object, AudioSource>();
            readonly Ducking music, own;
            float[] temp = new float[Block * 2];

            public Mixer(MediaPlan p)
            {
                plan = p;
                if (p.Talk.Count > 0) music = new Ducking(p.Talk, 15);
                if (p.Told.Count > 0) own = new Ducking(p.Told, 16);
            }

            void Add(float[] mix, int to, int from, int n, long first, Func<double, double> gain, Ducking duck)
            {
                for (int i = 0; i < n; i += Step)
                {
                    int m = Math.Min(Step, n - i);
                    double t0 = (first + i) / (double)AudioSource.Rate, t1 = (first + i + m) / (double)AudioSource.Rate;
                    double a = gain(t0) * (duck == null ? 1 : duck.At(t0)), b = gain(t1) * (duck == null ? 1 : duck.At(t1));
                    for (int k = 0; k < m; k++)
                    {
                        float g = (float)(a + (b - a) * k / m);
                        int o = (to + i + k) * 2, s = (from + i + k) * 2;
                        mix[o] += temp[s] * g;
                        mix[o + 1] += temp[s + 1] * g;
                    }
                }
            }

            public void Mix(float[] mix, long at, int n)
            {
                Array.Clear(mix, 0, n * 2);
                if (temp.Length < n * 2) temp = new float[n * 2];
                long end = at + n;
                foreach (MediaPlan.Track track in plan.Tracks)
                {
                    MediaPlan.Track c = track;
                    long cs = (long)Math.Round(c.At * AudioSource.Rate), ce = (long)Math.Round((c.At + c.Length) * AudioSource.Rate);
                    if (ce <= at || cs >= end) { if (ce <= at) Close(c); continue; }
                    AudioSource src;
                    if (!open.TryGetValue(c, out src)) { src = new AudioSource(c.Path, c.From); open[c] = src; }
                    long a = Math.Max(at, cs);
                    int m = (int)(Math.Min(end, ce) - a);
                    src.Read(temp, 0, m);
                    Add(mix, (int)(a - at), 0, m, a, delegate(double t) { return c.Volume * c.Still(t) * Envelope(t - c.At, c.Length, Math.Max(0.008, c.In), Math.Max(0.008, c.Out)); }, own);
                    if (ce <= end) Close(c);
                }
                foreach (MediaPlan.Sound s in plan.Sounds)
                {
                    if (s.Data == null || s.Data.Length == 0) continue;
                    long ss = (long)Math.Round(s.At * AudioSource.Rate), len = s.Data.Length / 2;
                    long a = Math.Max(at, ss), b = Math.Min(end, ss + len);
                    double length = len / (double)AudioSource.Rate;
                    for (long f = a; f < b; f++)
                    {
                        long k = f - ss;
                        float g = (float)(s.Volume * Envelope(k / (double)AudioSource.Rate, length, Math.Max(0.003, s.FadeIn), Math.Max(0.003, s.FadeOut)) * (s.Own && own != null ? own.At(f / (double)AudioSource.Rate) : 1));
                        int o = (int)(f - at) * 2;
                        mix[o] += s.Data[k * 2] * g;
                        mix[o + 1] += s.Data[k * 2 + 1] * g;
                    }
                }
                if (plan.Music == null || plan.Music.Volume <= 0) return;
                MediaPlan.Sound mu = plan.Music;
                foreach (MusicPart part in plan.MusicParts)
                {
                    MusicPart p = part;
                    long ps = (long)Math.Round(p.At * AudioSource.Rate), pe = ps + (long)Math.Round(p.Length * AudioSource.Rate);
                    if (pe <= at || ps >= end) { if (pe <= at) Close(p); continue; }
                    AudioSource src;
                    if (!open.TryGetValue(p, out src)) { src = new AudioSource(mu.Path, Math.Max(0, p.From)); open[p] = src; }
                    long a = Math.Max(at, ps);
                    int m = (int)(Math.Min(end, pe) - a);
                    src.Read(temp, 0, m);
                    Add(mix, (int)(a - at), 0, m, a, delegate(double t) { return mu.Volume * p.Gain(t); }, music);
                    if (pe <= end) Close(p);
                }
            }

            void Close(object c)
            {
                AudioSource s;
                if (open.TryGetValue(c, out s)) { s.Dispose(); open.Remove(c); }
            }

            public void Dispose()
            {
                foreach (AudioSource s in open.Values) s.Dispose();
                open.Clear();
            }
        }

        public static double Envelope(double t, double length, double fadeIn, double fadeOut)
        {
            if (t < 0 || t > length) return 0;
            double g = 1;
            if (fadeIn > 0 && t < fadeIn) g = Math.Min(g, t / fadeIn);
            if (fadeOut > 0 && length - t < fadeOut) g = Math.Min(g, (length - t) / fadeOut);
            return g * g * (3 - 2 * g);
        }

        sealed class Series : IDisposable
        {
            sealed class Shot { public Bitmap B; public readonly ManualResetEvent Done = new ManualResetEvent(false); }

            readonly string[] files;
            readonly double side;
            readonly bool ahead;
            readonly Dictionary<int, Shot> held = new Dictionary<int, Shot>();
            Bitmap last;

            public Series(string[] files, double side, bool ahead) { this.files = files; this.side = side; this.ahead = ahead; }

            Shot Begin(int i, bool now)
            {
                Shot s;
                if (held.TryGetValue(i, out s)) return s;
                held[i] = s = new Shot();
                Shot one = s;
                WaitCallback load = delegate
                {
                    try
                    {
                        using (Workspace.Picture p = Workspace.Picture.Load(files[i]))
                        {
                            double k = Math.Min(1, side * 1.05 / Math.Max(p.Width, p.Height));
                            Bitmap b = new Bitmap(Math.Max(2, (int)Math.Round(p.Width * k)), Math.Max(2, (int)Math.Round(p.Height * k)), PixelFormat.Format32bppRgb);
                            using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(p.Bitmap, new Rectangle(0, 0, b.Width, b.Height), 0, 0, p.Width, p.Height, GraphicsUnit.Pixel); }
                            one.B = b;
                        }
                    }
                    catch (Exception) { }
                    finally { one.Done.Set(); }
                };
                if (now) load(null); else ThreadPool.QueueUserWorkItem(load);
                return s;
            }

            public Bitmap At(int i)
            {
                i = Math.Max(0, Math.Min(files.Length - 1, i));
                Shot s = Begin(i, true);
                if (ahead) for (int k = 1; k < 4 && i + k < files.Length; k++) Begin(i + k, false);
                s.Done.WaitOne();
                foreach (int k in new List<int>(held.Keys)) if (k < i || k > i + 6) { Shot o = held[k]; o.Done.WaitOne(); if (o.B != null && o.B != last) o.B.Dispose(); o.Done.Dispose(); held.Remove(k); }
                if (s.B == null) return last;
                if (last != null && last != s.B) last.Dispose();
                return last = s.B;
            }

            public void Dispose()
            {
                foreach (Shot s in held.Values) { s.Done.WaitOne(); if (s.B != null && s.B != last) s.B.Dispose(); s.Done.Dispose(); }
                held.Clear();
                if (last != null) last.Dispose();
                last = null;
            }
        }

        sealed class Feed : IDisposable
        {
            readonly MediaPlan.Clip clip;
            readonly double start, need;
            readonly bool ahead;
            readonly Touch touch;
            readonly Bitmap[] toned = new Bitmap[2];
            readonly List<Bitmap> held = new List<Bitmap>();
            readonly List<double> when = new List<double>();
            double low = -1;
            readonly ManualResetEvent rest = new ManualResetEvent(true);
            VideoSource source;
            Bitmap shown, next;
            double told = -1, before = -1, soon = -1;
            long stamp = -1;
            int turn;
            string error;

            public Feed(MediaPlan.Clip clip, double start, bool ahead, double side)
            {
                this.clip = clip; this.start = start; this.ahead = ahead;
                double seen = 1;
                foreach (double[] r in new[] { clip.CropA, clip.CropB }) if (r != null) seen = Math.Min(seen, Math.Max(0.05, Math.Max(r[2], r[3])));
                foreach (double[] r in clip.Way ?? new double[0][]) seen = Math.Min(seen, Math.Max(0.1, Math.Max(r[3], r[4])));
                need = side / seen;
                if (clip.Touch != null && clip.Touch.Draws) touch = clip.Touch.Same();
                if (ahead && !clip.Back) Fetch(start);
            }

            public int Rotation { get { return touch != null ? 0 : source == null ? (clip.Info.Rotation + clip.Info.Turn) % 360 : source.Rotation; } }

            Bitmap Make(double at)
            {
                if (source == null) source = new VideoSource(clip.Path, start, clip.Info, need);
                Bitmap f = source.At(at);
                if (f == null || clip.Grade == null && touch == null) return shown = f;
                if (source.Stamp == stamp) return shown;
                if (touch != null) f = touch.Apply(f, source.Rotation, source.When);
                stamp = source.Stamp;
                turn ^= 1;
                if (toned[turn] == null || toned[turn].Width != f.Width || toned[turn].Height != f.Height) { if (toned[turn] != null) toned[turn].Dispose(); toned[turn] = new Bitmap(f.Width, f.Height, PixelFormat.Format32bppRgb); }
                if (clip.Grade != null) clip.Grade.Apply(f, toned[turn]); else Pixels.Upright(f, toned[turn], 0);
                return shown = toned[turn];
            }

            Bitmap Behind(double want)
            {
                if (held.Count == 0 || want < low - 1e-6 || want > when[when.Count - 1] + 1)
                {
                    foreach (Bitmap b in held) b.Dispose();
                    held.Clear(); when.Clear();
                    double fps = clip.Info.Fps > 0 ? Math.Min(120, clip.Info.Fps) : 30, k = Math.Min(1, need * 1.05 / Math.Max(clip.Info.ShownWidth, clip.Info.ShownHeight)), each = clip.Info.ShownWidth * k * clip.Info.ShownHeight * k * 4;
                    int most = (int)Math.Max(6, Math.Min(90, 2.6e8 / each));
                    low = Math.Max(0, want - (most - 1) / fps);
                    if (source != null) source.Dispose();
                    source = new VideoSource(clip.Path, low, clip.Info, need);
                    stamp = -1;
                    long had = -1;
                    for (double t = low; t < want + 0.5 / fps; t += 1 / fps)
                    {
                        Bitmap f = Make(Math.Min(t, want));
                        if (f == null) break;
                        if (source.Stamp == had) continue;
                        had = source.Stamp;
                        Bitmap c = new Bitmap(Math.Max(2, (int)Math.Round(f.Width * k)), Math.Max(2, (int)Math.Round(f.Height * k)), PixelFormat.Format32bppRgb);
                        if (k > 0.999) Pixels.Upright(f, c, 0);
                        else using (Graphics g = Graphics.FromImage(c)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(f, new Rectangle(0, 0, c.Width, c.Height), 0, 0, f.Width, f.Height, GraphicsUnit.Pixel); }
                        held.Add(c); when.Add(Math.Max(low, Math.Min(want, source.When)));
                    }
                    if (held.Count == 0) return null;
                }
                int at = 0;
                for (int i = 0; i < held.Count; i++) if (when[i] <= want + 5e-4) at = i;
                return held[at];
            }

            void Fetch(double at)
            {
                soon = at;
                rest.Reset();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try { next = Make(at); }
                    catch (Exception e) { error = e.Message; }
                    finally { rest.Set(); }
                });
            }

            public bool Past(double want)
            {
                if (clip.Back) return false;
                rest.WaitOne();
                double last = soon >= 0 ? soon : told;
                return last >= 0 && (want < last - 0.001 || want > last + 6);
            }

            public Bitmap At(double want)
            {
                if (clip.Back) return Behind(want);
                rest.WaitOne();
                if (error != null) throw new MediaException(error);
                Bitmap f = soon >= 0 && Math.Abs(want - soon) < 1e-4 ? next : Make(want);
                double step = told < 0 ? -1 : want - told;
                bool steady = ahead && step >= 0 && step < 0.6 && (before < 0 || Math.Abs(told - before - step) < 1e-3);
                before = told; told = want; soon = -1;
                if (steady) Fetch(want + step);
                return f;
            }

            public void Dispose()
            {
                rest.WaitOne();
                if (source != null) source.Dispose();
                for (int i = 0; i < 2; i++) if (toned[i] != null) toned[i].Dispose();
                foreach (Bitmap b in held) b.Dispose();
                held.Clear();
                if (touch != null) touch.Clear();
                rest.Dispose();
            }
        }

        internal sealed class Composer : IDisposable
        {
            sealed class Sheet : IDisposable
            {
                public readonly Bitmap B;
                public readonly Graphics G;

                public Sheet(int w, int h)
                {
                    B = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                    G = Graphics.FromImage(B);
                    G.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    G.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    G.SmoothingMode = SmoothingMode.AntiAlias;
                }

                public void Dispose() { G.Dispose(); B.Dispose(); }
            }

            readonly MediaPlan plan;
            readonly Sheet main;
            readonly Bitmap canvas;
            readonly Graphics g;
            readonly Dictionary<MediaPlan.Clip, Feed> open = new Dictionary<MediaPlan.Clip, Feed>();
            readonly Dictionary<Size, Sheet> boxes = new Dictionary<Size, Sheet>();
            readonly Dictionary<Size, Bitmap> shadows = new Dictionary<Size, Bitmap>();
            readonly Dictionary<string[], Series> series = new Dictionary<string[], Series>();
            public bool Ahead;
            readonly Scaler scaler = new Scaler();
            Bitmap small;
            Sheet spare;

            public Composer(MediaPlan p)
            {
                plan = p;
                main = new Sheet(p.Width, p.Height);
                canvas = main.B;
                g = main.G;
            }

            public Bitmap At(double t, long k)
            {
                Bitmap page = plan.Reel.Page(k);
                return plan.Reel.Covers(k) ? Marked(page, t) : Over(t, page, plan.Reel.Used);
            }

            public Bitmap Over(double t, Bitmap page) { return Over(t, page, page == null ? Rectangle.Empty : new Rectangle(0, 0, page.Width, page.Height)); }

            Bitmap Marked(Bitmap b, double t)
            {
                MediaPlan.Logo m = plan.Mark;
                if (m == null || m.Picture == null || t < m.From || t >= m.To) return b;
                if (b != canvas) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImageUnscaled(b, 0, 0); g.CompositingMode = CompositingMode.SourceOver; }
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(m.Picture, new Rectangle(m.At, m.Picture.Size), 0, 0, m.Picture.Width, m.Picture.Height, GraphicsUnit.Pixel);
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                return canvas;
            }

            static IEnumerable<MediaPlan.Clip> With(MediaPlan.Clip c)
            {
                yield return c;
                if (c.Key != null && c.Key.Behind != null) yield return c.Key.Behind;
                if (c.Others != null) foreach (MediaPlan.Beside o in c.Others) { yield return o.Clip; if (o.Clip.Key != null && o.Clip.Key.Behind != null) yield return o.Clip.Key.Behind; }
            }

            Bitmap Frame(MediaPlan.Clip c, double want, double early, out int turned)
            {
                turned = 0;
                if (c.Frames != null)
                {
                    Series s;
                    if (!series.TryGetValue(c.Frames, out s)) series[c.Frames] = s = new Series(c.Frames, Math.Max(plan.Width, plan.Height), Ahead);
                    return s.At((int)Math.Floor(want * c.Rate + 1e-4));
                }
                if (c.Kind != "video") return c.Picture;
                Feed feed;
                if (open.TryGetValue(c, out feed) && feed.Past(want)) { feed.Dispose(); open.Remove(c); feed = null; }
                if (feed == null) open[c] = feed = new Feed(c, Math.Max(early, want - 0.001), Ahead, Math.Max(plan.Width, plan.Height));
                Bitmap f = feed.At(want);
                turned = feed.Rotation;
                return f;
            }

            Bitmap Over(double t, Bitmap page, Rectangle used)
            {
                bool any = false;
                foreach (MediaPlan.Clip c in plan.Clips)
                {
                    if (c.ShowFrom < 0) continue;
                    double early = Math.Max(0, c.From - Math.Max(0, c.Start - c.ShowFrom) * c.Speed), want = c.Back ? c.Source(t) : Math.Max(early, c.Source(t));
                    if (t < c.ShowFrom - 1e-6 || t >= c.ShowTo - 1e-6)
                    {
                        Feed old;
                        if (t >= c.ShowTo) foreach (MediaPlan.Clip k in With(c)) if (open.TryGetValue(k, out old)) { old.Dispose(); open.Remove(k); }
                        if (Ahead && c.Kind == "video" && !c.Back && t < c.ShowFrom && t > c.ShowFrom - 1.6 && !open.ContainsKey(c)) open[c] = new Feed(c, early, true, Math.Max(plan.Width, plan.Height));
                        continue;
                    }
                    int turned;
                    Bitmap f = Frame(c, want, early, out turned);
                    if (f == null) continue;
                    double p = 1;
                    if (any && c.Enter == "fade") p = Math.Max(0, Math.Min(1, (t - c.ShowFrom) / Math.Max(0.05, c.Start - c.ShowFrom)));
                    else if (any && c.Enter != "cut") p = Curve((t - c.ShowFrom) / 0.567, 0.76, 0, 0.2, 1);
                    if (p <= 0) continue;
                    Rectangle shown = new Rectangle(0, 0, plan.Width, plan.Height);
                    if (p < 1 && c.Enter != "fade")
                    {
                        if (c.Enter == "side") shown.X = (int)Math.Round(plan.Width * (1 - p)); else shown.Y = (int)Math.Round(plan.Height * (1 - p));
                    }
                    double seen = c.Enter == "fade" ? p : 1;
                    RectangleF area = new RectangleF(0, 0, plan.Width, plan.Height);
                    if (c.Cell != null)
                    {
                        area = new RectangleF((float)(c.Cell[0] * plan.Width), (float)(c.Cell[1] * plan.Height), (float)(c.Cell[2] * plan.Width), (float)(c.Cell[3] * plan.Height));
                        using (SolidBrush black = new SolidBrush(Color.FromArgb((int)Math.Round(255 * seen), 0, 0, 0))) g.FillRectangle(black, shown);
                    }
                    Paint(main, c, f, turned, want, t - c.Start, area, shown, seen);
                    if (c.Others != null) foreach (MediaPlan.Beside o in c.Others) Seat(o, t - c.Start, shown, seen);
                    double a = Envelope(t - c.Start, c.Length, c.FadeIn, c.FadeOut);
                    if (a < 0.999 && (c.FadeIn > 0 || c.FadeOut > 0))
                        using (SolidBrush b = new SolidBrush(Color.FromArgb((int)Math.Round(255 * (1 - a)), 0, 0, 0))) g.FillRectangle(b, 0, 0, plan.Width, plan.Height);
                    any = true;
                }
                if (!any) g.Clear(Color.Black);
                if (page != null && used.Width > 0) Lay(page, used);
                return Marked(canvas, t);
            }

            void Lay(Bitmap page, Rectangle used)
            {
                used.Intersect(new Rectangle(0, 0, Math.Min(page.Width, canvas.Width), Math.Min(page.Height, canvas.Height)));
                if (used.Width <= 0 || used.Height <= 0) return;
                g.Flush(FlushIntention.Sync);
                BitmapData top = page.LockBits(used, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb), under = null;
                try
                {
                    under = canvas.LockBits(used, ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
                    long from = top.Scan0.ToInt64(), into = under.Scan0.ToInt64();
                    int a = top.Stride, b = under.Stride, w = used.Width;
                    Scaler.Share(used.Height, delegate(int y0, int y1)
                    {
                        int[] ink = new int[w], ground = new int[w];
                        for (int y = y0; y < y1; y++)
                        {
                            Marshal.Copy(new IntPtr(from + (long)y * a), ink, 0, w);
                            if (Blank(ink)) continue;
                            IntPtr row = new IntPtr(into + (long)y * b);
                            Marshal.Copy(row, ground, 0, w);
                            Mix(ink, ground);
                            Marshal.Copy(ground, 0, row, w);
                        }
                    });
                }
                finally { page.UnlockBits(top); if (under != null) canvas.UnlockBits(under); }
            }

            static bool Blank(int[] ink)
            {
                for (int x = 0; x < ink.Length; x++) if (ink[x] != 0) return false;
                return true;
            }

            static void Mix(int[] ink, int[] ground)
            {
                for (int x = 0; x < ink.Length && x < ground.Length; x++)
                {
                    int p = ink[x];
                    if (p == 0) continue;
                    int left = 255 - (p >> 24 & 255);
                    if (left == 0) { ground[x] = p; continue; }
                    int q = ground[x], rb = (q & 0xFF00FF) * left + 0x800080, green = (q >> 8 & 255) * left + 128;
                    rb = rb + (rb >> 8 & 0xFF00FF) >> 8 & 0xFF00FF;
                    green = green + (green >> 8) >> 8;
                    ground[x] = p + (rb | green << 8) | -16777216;
                }
            }

            static double[] Along(double[][] way, double t)
            {
                int a = 0, b = way.Length - 1;
                while (b - a > 1) { int m = (a + b) / 2; if (way[m][0] <= t) a = m; else b = m; }
                double p = b == a ? 0 : Math.Max(0, Math.Min(1, (t - way[a][0]) / Math.Max(1e-6, way[b][0] - way[a][0])));
                double[] r = new double[4];
                for (int k = 0; k < 4; k++) r[k] = way[a][k + 1] + (way[b][k + 1] - way[a][k + 1]) * p;
                return r;
            }

            void Paint(Sheet on, MediaPlan.Clip c, Bitmap f, int turned, double want, double x, RectangleF area, Rectangle shown, double seen)
            {
                Sheet to = on;
                if (c.Key != null && c.Key.Ready)
                {
                    MediaPlan.Clip b = c.Key.Behind;
                    if (b != null)
                    {
                        double at = b.From + (b.Kind == "video" && b.Length > 0 ? Math.Max(0, x + c.Key.Later) % b.Length : 0);
                        int round;
                        Bitmap back = Frame(b, at, at, out round);
                        if (back != null) { if (b.CropA != null) Cropped(on, back, round, b.CropA, area, shown, seen); else Draw(on, back, round, "cover", area, shown, seen); }
                    }
                    else if (!c.Key.Solid.IsEmpty) { Rectangle r = Rectangle.Intersect(shown, Rectangle.Round(area)); using (SolidBrush s = new SolidBrush(Color.FromArgb((int)Math.Round(255 * seen), c.Key.Solid))) on.G.FillRectangle(s, r); }
                    to = spare = spare ?? new Sheet(plan.Width, plan.Height);
                }
                double[] part = c.Way != null ? Along(c.Way, want) : null;
                if (part == null && c.CropA != null)
                {
                    double p = Math.Max(0, Math.Min(1, (x + 0.42) / (c.Length + 0.84)));
                    part = new double[4];
                    for (int i = 0; i < 4; i++) part[i] = c.CropA[i] + (c.CropB[i] - c.CropA[i]) * p;
                }
                if (part == null && to != on)
                {
                    bool turn = turned == 90 || turned == 270;
                    double sw = turn ? f.Height : f.Width, sh = turn ? f.Width : f.Height, k = Math.Max(area.Width / sw, area.Height / sh), w = area.Width / k / sw, h = area.Height / k / sh;
                    part = new[] { (1 - w) / 2, (1 - h) / 2, w, h };
                }
                if (part != null) Cropped(to, f, turned, part, area, shown, to == on ? seen : 1);
                else Draw(to, f, turned, c.Fit, area, shown, seen);
                if (to == on) return;
                on.G.Flush(FlushIntention.Sync);
                c.Key.Mix(to.B, on.B, area, shown, part, seen);
            }

            internal static GraphicsPath Rounded(RectangleF r, float radius)
            {
                GraphicsPath p = new GraphicsPath();
                float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
                if (d < 1) { p.AddRectangle(r); return p; }
                p.AddArc(r.X, r.Y, d, d, 180, 90);
                p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                return p;
            }

            void Seat(MediaPlan.Beside o, double x, Rectangle shown, double seen)
            {
                double want = Math.Max(0, o.Clip.From + x * o.Clip.Speed);
                int turned;
                Bitmap f = Frame(o.Clip, want, want, out turned);
                if (f == null) return;
                if (o.Place.IndexOf(' ') < 0 || o.Clip.Key != null) { Paint(main, o.Clip, f, turned, want, x, o.Box, shown, seen); return; }
                Size size = new Size((int)Math.Round(o.Box.Width), (int)Math.Round(o.Box.Height));
                Sheet s;
                if (!boxes.TryGetValue(size, out s)) boxes[size] = s = new Sheet(size.Width, size.Height);
                Paint(s, o.Clip, f, turned, want, x, new RectangleF(0, 0, size.Width, size.Height), new Rectangle(0, 0, size.Width, size.Height), 1);
                s.G.Flush(FlushIntention.Sync);
                int pad = Math.Max(8, Math.Min(plan.Width, plan.Height) / 26);
                float radius = o.Round ? Math.Min(size.Width, size.Height) / 2f : Math.Min(plan.Width, plan.Height) * 0.018f;
                Bitmap shade;
                if (!shadows.TryGetValue(size, out shade)) shadows[size] = shade = Shadow(size, radius, pad);
                Point at = new Point((int)Math.Round(o.Box.X), (int)Math.Round(o.Box.Y));
                GraphicsState st = g.Save();
                g.SetClip(shown);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(new ColorMatrix { Matrix33 = (float)seen });
                    g.DrawImage(shade, new Rectangle(at.X - pad, at.Y - pad + pad / 4, shade.Width, shade.Height), 0, 0, shade.Width, shade.Height, GraphicsUnit.Pixel, ia);
                    ia.SetWrapMode(WrapMode.Clamp);
                    using (GraphicsPath p = Rounded(new RectangleF(at.X, at.Y, size.Width, size.Height), radius))
                    using (TextureBrush b = new TextureBrush(s.B, new Rectangle(0, 0, size.Width, size.Height), ia)) { b.TranslateTransform(at.X, at.Y); g.FillPath(b, p); }
                }
                g.Restore(st);
            }

            static Bitmap Shadow(Size size, float radius, int pad)
            {
                Bitmap b = new Bitmap(size.Width + pad * 2, size.Height + pad * 2, PixelFormat.Format32bppArgb);
                using (Graphics q = Graphics.FromImage(b))
                {
                    q.SmoothingMode = SmoothingMode.AntiAlias;
                    int n = Math.Min(24, pad);
                    using (SolidBrush s = new SolidBrush(Color.FromArgb(Math.Max(2, 70 / n), 0, 0, 0)))
                        for (int i = 0; i < n; i++)
                        {
                            float out2 = pad * (1 - (i + 0.5f) / n) - pad * 0.25f;
                            using (GraphicsPath p = Rounded(new RectangleF(pad - out2, pad - out2, size.Width + out2 * 2, size.Height + out2 * 2), Math.Max(1, radius + out2))) q.FillPath(s, p);
                        }
                }
                return b;
            }

            internal static double Curve(double x, double x1, double y1, double x2, double y2)
            {
                if (x <= 0) return 0;
                if (x >= 1) return 1;
                double lo = 0, hi = 1, u = x;
                for (int i = 0; i < 24; i++)
                {
                    double v = 3 * u * (1 - u) * (1 - u) * x1 + 3 * u * u * (1 - u) * x2 + u * u * u;
                    if (v < x) lo = u; else hi = u;
                    u = (lo + hi) / 2;
                }
                return 3 * u * (1 - u) * (1 - u) * y1 + 3 * u * u * (1 - u) * y2 + u * u * u;
            }

            void Put(Sheet on, Bitmap f, int rotation, RectangleF part, RectangleF to, Rectangle shown, double alpha)
            {
                on.G.Flush(FlushIntention.Sync);
                scaler.Put(f, rotation, part, on.B, to, shown, alpha);
            }

            void Cropped(Sheet on, Bitmap f, int rotation, double[] r, RectangleF area, Rectangle shown, double alpha)
            {
                bool turn = rotation == 90 || rotation == 270;
                float sw = turn ? f.Height : f.Width, sh = turn ? f.Width : f.Height;
                Put(on, f, rotation, new RectangleF((float)(r[0] * sw), (float)(r[1] * sh), (float)(r[2] * sw), (float)(r[3] * sh)), area, shown, alpha);
            }

            void Draw(Sheet on, Bitmap f, int rotation, string fit, RectangleF area, Rectangle shown, double alpha)
            {
                bool turn = rotation == 90 || rotation == 270;
                float sw = turn ? f.Height : f.Width, sh = turn ? f.Width : f.Height, W = area.Width, H = area.Height;
                RectangleF all = new RectangleF(0, 0, sw, sh);
                bool bars = fit != "cover" && Math.Abs(sw / sh - W / H) > 0.004 * W / H;
                float scale = bars ? Math.Min(W / sw, H / sh) : Math.Max(W / sw, H / sh);
                if (!bars)
                {
                    float pw = W / scale, ph = H / scale;
                    Put(on, f, rotation, new RectangleF((sw - pw) / 2, (sh - ph) / 2, pw, ph), area, shown, alpha);
                    return;
                }
                float dw = (float)Math.Round(sw * scale), dh = (float)Math.Round(sh * scale);
                RectangleF to = new RectangleF((float)Math.Floor(area.X + (W - dw) / 2), (float)Math.Floor(area.Y + (H - dh) / 2), dw, dh);
                if (fit == "blur")
                {
                    int bw = Math.Max(8, (int)W / 24), bh = Math.Max(8, (int)H / 24);
                    if (small != null && (small.Width != bw || small.Height != bh)) { small.Dispose(); small = null; }
                    if (small == null) small = new Bitmap(bw, bh, PixelFormat.Format32bppRgb);
                    using (Graphics sg = Graphics.FromImage(small))
                    using (SolidBrush dim = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        double cs = Math.Max(bw / (double)sw, bh / (double)sh);
                        Place(sg, f, rotation, bw / 2.0, bh / 2.0, sw * cs, sh * cs);
                        sg.FillRectangle(dim, 0, 0, bw, bh);
                    }
                    Haze(small, Math.Max(2, Math.Min(bw, bh) / 14));
                    Put(on, small, 0, new RectangleF(0.5f, 0.5f, bw - 1, bh - 1), area, shown, alpha);
                }
                else
                {
                    using (SolidBrush black = new SolidBrush(Color.FromArgb((int)Math.Round(255 * alpha), 0, 0, 0)))
                    {
                        Region keep = on.G.Clip;
                        on.G.SetClip(Rectangle.Intersect(shown, Rectangle.Round(area)));
                        on.G.ExcludeClip(Rectangle.Round(to));
                        on.G.FillRectangle(black, area);
                        on.G.Clip = keep;
                        keep.Dispose();
                    }
                }
                Put(on, f, rotation, all, to, shown, alpha);
            }

            static void Haze(Bitmap b, int r)
            {
                int w = b.Width, h = b.Height;
                int[] p = MinGent.Pixels.Read(b), o = new int[p.Length];
                for (int pass = 0; pass < 6; pass++)
                {
                    bool across = pass % 2 == 0;
                    int n = across ? w : h, lines = across ? h : w, step = across ? 1 : w, next = across ? w : 1;
                    for (int l = 0; l < lines; l++)
                    {
                        int at = l * next, R = 0, G = 0, B = 0;
                        for (int k = -r; k <= r; k++) { int c = p[at + Math.Max(0, Math.Min(n - 1, k)) * step]; R += c >> 16 & 255; G += c >> 8 & 255; B += c & 255; }
                        for (int i = 0; i < n; i++)
                        {
                            int m = 2 * r + 1;
                            o[at + i * step] = (R + r) / m << 16 | (G + r) / m << 8 | (B + r) / m;
                            int a = p[at + Math.Min(n - 1, i + r + 1) * step], z = p[at + Math.Max(0, i - r) * step];
                            R += (a >> 16 & 255) - (z >> 16 & 255); G += (a >> 8 & 255) - (z >> 8 & 255); B += (a & 255) - (z & 255);
                        }
                    }
                    int[] t = p; p = o; o = t;
                }
                MinGent.Pixels.Write(b, p);
            }

            static void Place(Graphics gr, Bitmap f, int rotation, double cx, double cy, double dw, double dh)
            {
                GraphicsState st = gr.Save();
                gr.TranslateTransform((float)cx, (float)cy);
                if (rotation != 0) gr.RotateTransform(-rotation);
                bool turn = rotation == 90 || rotation == 270;
                float w = (float)(turn ? dh : dw), h = (float)(turn ? dw : dh);
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    gr.DrawImage(f, new Rectangle((int)Math.Round(-w / 2), (int)Math.Round(-h / 2), (int)Math.Round(w), (int)Math.Round(h)), 0, 0, f.Width, f.Height, GraphicsUnit.Pixel, ia);
                }
                gr.Restore(st);
            }

            public void Dispose()
            {
                foreach (Feed s in open.Values) s.Dispose();
                open.Clear();
                if (small != null) small.Dispose();
                foreach (Sheet s in boxes.Values) s.Dispose();
                foreach (Bitmap b in shadows.Values) b.Dispose();
                foreach (Series s in series.Values) s.Dispose();
                boxes.Clear(); shadows.Clear(); series.Clear();
                if (spare != null) spare.Dispose();
                main.Dispose();
            }
        }
    }

    static class Captions
    {
        public static string Family(bool bold)
        {
            foreach (string f in bold ? new[] { "Segoe UI Semibold", "Segoe UI", "Arial" } : new[] { "Segoe UI", "Arial" })
                using (Font test = new Font(f, 10)) if (string.Equals(test.Name, f, StringComparison.OrdinalIgnoreCase)) return f;
            return FontFamily.GenericSansSerif.Name;
        }

        public static List<MediaPlan.Caption> Srt(string text)
        {
            List<MediaPlan.Caption> l = new List<MediaPlan.Caption>();
            foreach (string block in Regex.Split(text.Replace("\r\n", "\n").Trim(), @"\n\s*\n"))
            {
                Match m = Regex.Match(block, @"(\d+):(\d{2}):(\d{2})[,.](\d{1,3})\s*-->\s*(\d+):(\d{2}):(\d{2})[,.](\d{1,3})");
                if (!m.Success) continue;
                string body = block.Substring(m.Index + m.Length).Trim();
                body = Regex.Replace(body, "<[^>]+>", "");
                if (body.Length == 0) continue;
                l.Add(new MediaPlan.Caption { Text = body, From = T(m, 1), To = T(m, 5) });
            }
            return l;
        }

        static double T(Match m, int i)
        {
            string ms = m.Groups[i + 3].Value.PadRight(3, '0');
            return int.Parse(m.Groups[i].Value) * 3600 + int.Parse(m.Groups[i + 1].Value) * 60 + int.Parse(m.Groups[i + 2].Value) + int.Parse(ms) / 1000.0;
        }
    }

    static class MediaSheet
    {
        public static Bitmap Frames(string path, List<double> times, MediaInfo info)
        {
            List<Bitmap> shots = new List<Bitmap>();
            List<double> sorted = new List<double>(times);
            sorted.Sort();
            try
            {
                using (VideoSource src = new VideoSource(path, 0, info.Rotation))
                {
                    foreach (double t in sorted)
                    {
                        Bitmap f = src.At(t);
                        if (f == null) continue;
                        int rot = src.Rotation;
                        bool turn = rot == 90 || rot == 270;
                        int sw = turn ? f.Height : f.Width, sh = turn ? f.Width : f.Height;
                        int tw = sw >= sh ? 480 : 300, th = (int)Math.Round(tw * (double)sh / sw);
                        Bitmap shot = new Bitmap(tw, th, PixelFormat.Format32bppRgb);
                        using (Graphics g = Graphics.FromImage(shot))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.TranslateTransform(tw / 2f, th / 2f);
                            if (rot != 0) g.RotateTransform(-rot);
                            float w = turn ? th : tw, h = turn ? tw : th;
                            g.DrawImage(f, -w / 2, -h / 2, w, h);
                        }
                        shots.Add(shot);
                    }
                }
                if (shots.Count == 0) return null;
                int cols = Math.Min(3, shots.Count), cw = 0, ch = 0;
                foreach (Bitmap s in shots) { cw = Math.Max(cw, s.Width); ch = Math.Max(ch, s.Height); }
                int label = 26, pad = 8;
                int rows = (shots.Count + cols - 1) / cols;
                Bitmap sheet = new Bitmap(cols * (cw + pad) + pad, rows * (ch + label + pad) + pad, PixelFormat.Format32bppRgb);
                using (Graphics g = Graphics.FromImage(sheet))
                using (Font font = new Font(Captions.Family(false), 13, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush ink = new SolidBrush(Color.FromArgb(230, 232, 236)))
                {
                    g.Clear(Color.FromArgb(24, 26, 30));
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    for (int i = 0; i < shots.Count; i++)
                    {
                        int x = pad + (i % cols) * (cw + pad), y = pad + (i / cols) * (ch + label + pad);
                        g.DrawImage(shots[i], x + (cw - shots[i].Width) / 2, y + (ch - shots[i].Height) / 2, shots[i].Width, shots[i].Height);
                        g.DrawString(Stamp(sorted[i]), font, ink, x, y + ch + 5);
                    }
                }
                return sheet;
            }
            finally { foreach (Bitmap s in shots) s.Dispose(); }
        }

        public static string Stamp(double t)
        {
            int ms = (int)Math.Round(t * 10);
            int m = ms / 600, s = ms / 10 % 60, d = ms % 10;
            return m.ToString(CultureInfo.InvariantCulture) + ":" + s.ToString("00", CultureInfo.InvariantCulture) + "." + d.ToString(CultureInfo.InvariantCulture);
        }
    }
}
