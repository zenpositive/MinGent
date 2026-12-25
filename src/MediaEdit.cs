using System;
using System.Collections.Generic;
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
            public string Kind, Path, Text, Subtitle, Fit = "contain", Label;
            public double From, Length, Start, Volume = 1, FadeIn, FadeOut;
            public bool Mute;
            public Color Back = Color.Black, Fore = Color.White;
            public MediaInfo Info;
            public Bitmap Picture;
        }

        public sealed class Sound
        {
            public string Path;
            public double At, From, Length, Volume = 1, FadeIn, FadeOut;
            public float[] Data;
        }

        public sealed class Caption
        {
            public string Text, Position = "bottom";
            public double From, To, Size = 1;
            public Bitmap Picture;
            public Rectangle Where;
        }

        public readonly List<Clip> Clips = new List<Clip>();
        public readonly List<Sound> Sounds = new List<Sound>();
        public readonly List<Caption> Captions = new List<Caption>();
        public Sound Music;
        public int Width, Height, FpsNum = 30, FpsDen = 1;
        public double Total;
        public bool AudioOnly;
        public string Output;

        public void Layout()
        {
            double t = 0;
            foreach (Clip c in Clips) { c.Start = t; t += c.Length; }
            Total = t;
        }

        public void Dispose()
        {
            foreach (Clip c in Clips) if (c.Picture != null) { c.Picture.Dispose(); c.Picture = null; }
            foreach (Caption c in Captions) if (c.Picture != null) { c.Picture.Dispose(); c.Picture = null; }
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
            th.SetApartmentState(ApartmentState.MTA);
            th.Start();
            th.Join();
            if (error is MediaException) throw error;
            if (error is OutOfMemoryException) throw new MediaException("ran out of memory; try a smaller size or shorter clips");
            if (error != null) throw new MediaException(error.GetType().Name + ": " + error.Message);
            return result;
        }
    }

    sealed class MediaWriter : IDisposable
    {
        MfSinkWriter w;
        int video = -1, audio = -1, width, height, fpsNum, fpsDen;
        public bool Hardware;

        public MediaWriter(string path, bool hasVideo, int width, int height, int fpsNum, int fpsDen)
        {
            this.width = width; this.height = height; this.fpsNum = fpsNum; this.fpsDen = fpsDen;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            Exception last = null;
            foreach (bool hw in hasVideo ? new[] { true, false } : new[] { false })
            {
                try { Open(path, ext, hasVideo, hw); Hardware = hw; return; }
                catch (MediaException e) { last = e; Close(); try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { } }
            }
            throw last;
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
                    long bits = (long)Math.Min(40000000, Math.Max(1500000, width * (double)height * rate * 0.14));
                    o.SetUINT32(ref Mf.Bitrate, (int)bits);
                    o.SetUINT32(ref Mf.Interlace, 2);
                    o.SetUINT64(ref Mf.FrameSize, Mf.Pack(width, height));
                    o.SetUINT64(ref Mf.FrameRate, Mf.Pack(fpsNum, fpsDen));
                    o.SetUINT64(ref Mf.PixelAspect, Mf.Pack(1, 1));
                    o.SetUINT32(ref Mf.Profile, 100);
                    Mf.Check(w.AddStream(o, out video), "Windows has no H.264 video encoder for this size");
                }
                finally { Mf.Release(o); }
                MfMediaType i = Mf.Type(Mf.Video, Mf.Rgb32);
                try
                {
                    i.SetUINT32(ref Mf.Interlace, 2);
                    i.SetUINT64(ref Mf.FrameSize, Mf.Pack(width, height));
                    i.SetUINT64(ref Mf.FrameRate, Mf.Pack(fpsNum, fpsDen));
                    i.SetUINT64(ref Mf.PixelAspect, Mf.Pack(1, 1));
                    i.SetUINT32(ref Mf.Stride, width * 4);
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
                    o.SetUINT32(ref Mf.AvgBytes, 24000);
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

        public void Frame(Bitmap canvas, long index)
        {
            int size = width * height * 4;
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
                    for (int y = 0; y < height; y++)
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

        public static string Render(MediaPlan plan, Func<bool> cancelled, Action<string> phase)
        {
            string ext = Path.GetExtension(plan.Output).ToLowerInvariant();
            string tmp = plan.Output + ".part" + ext;
            if (File.Exists(tmp)) File.Delete(tmp);
            Mixer mixer = new Mixer(plan);
            BinaryWriter wav = null;
            MediaWriter writer = null;
            long totalAudio = (long)Math.Round(plan.Total * AudioSource.Rate);
            long audioDone = 0;
            short[] pcm = new short[Block * 2];
            float[] mix = new float[Block * 2];
            int limited = 0;
            try
            {
                if (ext == ".wav") wav = Wav(tmp, totalAudio);
                else writer = new MediaWriter(tmp, !plan.AudioOnly, plan.Width, plan.Height, plan.FpsNum, plan.FpsDen);
                if (!plan.AudioOnly)
                {
                    long frames = (long)Math.Ceiling(plan.Total * plan.FpsNum / plan.FpsDen - 1e-6);
                    using (Composer comp = new Composer(plan))
                    {
                        int lastPct = -1;
                        for (long k = 0; k < frames; k++)
                        {
                            if (cancelled()) throw new MediaException("stopped");
                            double t = (double)k * plan.FpsDen / plan.FpsNum;
                            writer.Frame(comp.At(t), k);
                            double until = t + 0.5;
                            while (audioDone < totalAudio && audioDone < until * AudioSource.Rate)
                                audioDone += Pump(mixer, writer, null, mix, pcm, audioDone, totalAudio, ref limited);
                            int pct = (int)(100 * k / Math.Max(1, frames));
                            if (pct != lastPct && pct % 5 == 0) { lastPct = pct; phase("Making the video (" + pct + "%)"); }
                        }
                    }
                }
                while (audioDone < totalAudio)
                {
                    if (cancelled()) throw new MediaException("stopped");
                    audioDone += Pump(mixer, writer, wav, mix, pcm, audioDone, totalAudio, ref limited);
                }
                if (writer != null) { phase("Finishing the file"); writer.Finish(); writer.Dispose(); writer = null; }
                if (wav != null) { wav.Close(); wav = null; }
                if (File.Exists(plan.Output)) File.Delete(plan.Output);
                File.Move(tmp, plan.Output);
            }
            finally
            {
                mixer.Dispose();
                if (writer != null) writer.Dispose();
                if (wav != null) wav.Close();
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { }
            }
            string note = limited > AudioSource.Rate / 100 ? "The mix went over full level in places, so those peaks were softened. Lower some volumes if it sounds squashed." : "";
            return note;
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

        static int Pump(Mixer mixer, MediaWriter writer, BinaryWriter wav, float[] mix, short[] pcm, long at, long total, ref int limited)
        {
            int n = (int)Math.Min(Block, total - at);
            mixer.Mix(mix, at, n);
            for (int i = 0; i < n * 2; i++)
            {
                float v = mix[i];
                float a = Math.Abs(v);
                if (a > 0.9f) { v = Math.Sign(v) * (0.9f + 0.1f * (float)Math.Tanh((a - 0.9f) / 0.1f)); if (a > 1.12f) limited++; }
                int s = (int)Math.Round(v * 32767f);
                pcm[i] = (short)Math.Max(-32768, Math.Min(32767, s));
            }
            if (writer != null) writer.Sound(pcm, n, at);
            if (wav != null) for (int i = 0; i < n * 2; i++) wav.Write(pcm[i]);
            return n;
        }

        sealed class Mixer : IDisposable
        {
            readonly MediaPlan plan;
            readonly Dictionary<MediaPlan.Clip, AudioSource> open = new Dictionary<MediaPlan.Clip, AudioSource>();
            AudioSource music;
            float[] temp = new float[Block * 2];

            public Mixer(MediaPlan p) { plan = p; }

            public void Mix(float[] mix, long at, int n)
            {
                Array.Clear(mix, 0, n * 2);
                long end = at + n;
                foreach (MediaPlan.Clip c in plan.Clips)
                {
                    if (c.Mute || c.Volume <= 0 || c.Info == null || !c.Info.HasAudio) continue;
                    long cs = (long)Math.Round(c.Start * AudioSource.Rate), ce = (long)Math.Round((c.Start + c.Length) * AudioSource.Rate);
                    if (ce <= at || cs >= end) { Close(c, ce <= at); continue; }
                    AudioSource src;
                    if (!open.TryGetValue(c, out src)) { src = new AudioSource(c.Path, c.From); open[c] = src; }
                    long a = Math.Max(at, cs), b = Math.Min(end, ce);
                    int m = (int)(b - a);
                    src.Read(temp, 0, m);
                    for (int i = 0; i < m; i++)
                    {
                        double local = (a + i - cs) / (double)AudioSource.Rate;
                        float g = (float)(c.Volume * Envelope(local, c.Length, Math.Max(0.01, c.FadeIn), Math.Max(0.01, c.FadeOut)));
                        int o = (int)(a - at + i) * 2;
                        mix[o] += temp[i * 2] * g;
                        mix[o + 1] += temp[i * 2 + 1] * g;
                    }
                    if (ce <= end) Close(c, true);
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
                        float g = (float)(s.Volume * Envelope(k / (double)AudioSource.Rate, length, Math.Max(0.003, s.FadeIn), Math.Max(0.003, s.FadeOut)));
                        int o = (int)(f - at) * 2;
                        mix[o] += s.Data[k * 2] * g;
                        mix[o + 1] += s.Data[k * 2 + 1] * g;
                    }
                }
                if (plan.Music != null && plan.Music.Volume > 0)
                {
                    long ms = (long)Math.Round(plan.Music.At * AudioSource.Rate);
                    long a = Math.Max(at, ms);
                    if (a < end)
                    {
                        int m = (int)(end - a), got = 0;
                        while (got < m)
                        {
                            if (music == null) music = new AudioSource(plan.Music.Path, plan.Music.From);
                            int r = music.Read(temp, got, m - got);
                            got += r;
                            if (got < m) { music.Dispose(); music = null; if (r == 0 && got == 0) break; }
                        }
                        for (int i = 0; i < got; i++)
                        {
                            double t = (a + i) / (double)AudioSource.Rate;
                            float g = (float)(plan.Music.Volume * Envelope(t - plan.Music.At, plan.Total - plan.Music.At, Math.Max(0.01, plan.Music.FadeIn), Math.Max(0.01, plan.Music.FadeOut)));
                            int o = (int)(a - at + i) * 2;
                            mix[o] += temp[i * 2] * g;
                            mix[o + 1] += temp[i * 2 + 1] * g;
                        }
                    }
                }
            }

            void Close(MediaPlan.Clip c, bool done)
            {
                AudioSource s;
                if (done && open.TryGetValue(c, out s)) { s.Dispose(); open.Remove(c); }
            }

            public void Dispose()
            {
                foreach (AudioSource s in open.Values) s.Dispose();
                open.Clear();
                if (music != null) { music.Dispose(); music = null; }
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

        sealed class Composer : IDisposable
        {
            readonly MediaPlan plan;
            readonly Bitmap canvas;
            readonly Graphics g;
            readonly Dictionary<MediaPlan.Clip, VideoSource> open = new Dictionary<MediaPlan.Clip, VideoSource>();
            readonly Dictionary<MediaPlan.Clip, Bitmap> cards = new Dictionary<MediaPlan.Clip, Bitmap>();
            Bitmap small;

            public Composer(MediaPlan p)
            {
                plan = p;
                canvas = new Bitmap(p.Width, p.Height, PixelFormat.Format32bppRgb);
                g = Graphics.FromImage(canvas);
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (MediaPlan.Caption c in p.Captions) Captions.Make(c, p.Width, p.Height);
            }

            public Bitmap At(double t)
            {
                MediaPlan.Clip c = null;
                foreach (MediaPlan.Clip x in plan.Clips) if (t >= x.Start - 1e-9 && t < x.Start + x.Length) { c = x; break; }
                if (c == null) c = plan.Clips[plan.Clips.Count - 1];
                foreach (MediaPlan.Clip x in new List<MediaPlan.Clip>(open.Keys))
                    if (x != c && x.Start + x.Length <= t) { open[x].Dispose(); open.Remove(x); }
                double local = t - c.Start;
                g.CompositingMode = CompositingMode.SourceCopy;
                if (c.Kind == "video")
                {
                    VideoSource src;
                    if (!open.TryGetValue(c, out src)) { src = new VideoSource(c.Path, c.From, c.Info.Rotation); open[c] = src; }
                    Bitmap f = src.At(c.From + local);
                    if (f == null) Fill(Color.Black);
                    else Draw(f, src.Rotation, c.Fit);
                }
                else if (c.Kind == "image") Draw(c.Picture, 0, c.Fit);
                else
                {
                    Bitmap card;
                    if (!cards.TryGetValue(c, out card)) { card = Card(c); cards[c] = card; }
                    g.DrawImageUnscaled(card, 0, 0);
                }
                g.CompositingMode = CompositingMode.SourceOver;
                double a = Envelope(local, c.Length, c.FadeIn, c.FadeOut);
                if (a < 0.999)
                    using (SolidBrush b = new SolidBrush(Color.FromArgb((int)Math.Round(255 * (1 - a)), 0, 0, 0))) g.FillRectangle(b, 0, 0, plan.Width, plan.Height);
                foreach (MediaPlan.Caption cap in plan.Captions)
                {
                    if (t < cap.From || t >= cap.To || cap.Picture == null) continue;
                    double ca = Envelope(t - cap.From, cap.To - cap.From, 0.12, 0.12);
                    if (ca >= 0.999) g.DrawImage(cap.Picture, cap.Where);
                    else
                    {
                        ColorMatrix cm = new ColorMatrix();
                        cm.Matrix33 = (float)ca;
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ia.SetColorMatrix(cm);
                            g.DrawImage(cap.Picture, cap.Where, 0, 0, cap.Picture.Width, cap.Picture.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                }
                return canvas;
            }

            void Fill(Color c) { g.Clear(c); }

            void Draw(Bitmap f, int rotation, string fit)
            {
                bool turn = rotation == 90 || rotation == 270;
                double sw = turn ? f.Height : f.Width, sh = turn ? f.Width : f.Height;
                double W = plan.Width, H = plan.Height;
                if (fit == "blur" && Math.Abs(sw / sh - W / H) > 0.02)
                {
                    int bw = Math.Max(8, plan.Width / 24), bh = Math.Max(8, plan.Height / 24);
                    if (small == null) small = new Bitmap(bw, bh, PixelFormat.Format32bppRgb);
                    using (Graphics sg = Graphics.FromImage(small))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        double cs = Math.Max(bw / sw, bh / sh);
                        Place(sg, f, rotation, bw / 2.0, bh / 2.0, sw * cs, sh * cs);
                    }
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImage(small, new RectangleF((float)(-W / bw), (float)(-H / bh), (float)(W + 2 * W / bw), (float)(H + 2 * H / bh)));
                    g.CompositingMode = CompositingMode.SourceOver;
                    using (SolidBrush dim = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillRectangle(dim, 0, 0, plan.Width, plan.Height);
                    double s = Math.Min(W / sw, H / sh);
                    Place(g, f, rotation, W / 2, H / 2, sw * s, sh * s);
                    return;
                }
                double scale = fit == "cover" ? Math.Max(W / sw, H / sh) : Math.Min(W / sw, H / sh);
                double dw = sw * scale, dh = sh * scale;
                if (dw < W - 0.5 || dh < H - 0.5) g.Clear(Color.Black);
                if (rotation == 0 && f.Width == plan.Width && f.Height == plan.Height)
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.DrawImage(f, 0, 0, f.Width, f.Height);
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    return;
                }
                Place(g, f, rotation, W / 2, H / 2, dw, dh);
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

            Bitmap Card(MediaPlan.Clip c)
            {
                Bitmap b = new Bitmap(plan.Width, plan.Height, PixelFormat.Format32bppRgb);
                using (Graphics cg = Graphics.FromImage(b))
                {
                    cg.Clear(c.Back);
                    cg.SmoothingMode = SmoothingMode.AntiAlias;
                    cg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    float H = plan.Height, W = plan.Width;
                    float unit = Math.Min(H, W * 9f / 16f);
                    using (Font big = new Font(Captions.Family(true), unit * 0.085f, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (Font sub = new Font(Captions.Family(false), unit * 0.04f, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
                    {
                        float width = W * 0.84f;
                        string title = c.Text ?? "", subtitle = c.Subtitle ?? "";
                        SizeF ts = title.Length > 0 ? cg.MeasureString(title, big, (int)width, sf) : SizeF.Empty;
                        SizeF ss = subtitle.Length > 0 ? cg.MeasureString(subtitle, sub, (int)width, sf) : SizeF.Empty;
                        float gap = title.Length > 0 && subtitle.Length > 0 ? unit * 0.03f : 0;
                        float y = (H - ts.Height - gap - ss.Height) / 2;
                        using (SolidBrush fb = new SolidBrush(c.Fore))
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(190, c.Fore)))
                        {
                            if (title.Length > 0) cg.DrawString(title, big, fb, new RectangleF((W - width) / 2, y, width, ts.Height + 4), sf);
                            if (subtitle.Length > 0) cg.DrawString(subtitle, sub, sb, new RectangleF((W - width) / 2, y + ts.Height + gap, width, ss.Height + 4), sf);
                        }
                    }
                }
                return b;
            }

            public void Dispose()
            {
                foreach (VideoSource s in open.Values) s.Dispose();
                open.Clear();
                foreach (Bitmap b in cards.Values) b.Dispose();
                cards.Clear();
                if (small != null) small.Dispose();
                g.Dispose();
                canvas.Dispose();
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

        public static void Make(MediaPlan.Caption c, int W, int H)
        {
            float unit = Math.Min(H, W * 9f / 16f);
            float size = (float)(unit * 0.05 * Math.Max(0.4, Math.Min(3, c.Size)));
            using (Bitmap probe = new Bitmap(1, 1))
            using (Graphics pg = Graphics.FromImage(probe))
            using (Font font = new Font(Family(true), size, FontStyle.Regular, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                pg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                int maxW = (int)(W * 0.84);
                SizeF ts = pg.MeasureString(c.Text, font, maxW, sf);
                int pad = (int)(size * 0.9);
                int bw = (int)Math.Ceiling(ts.Width) + 2 * pad, bh = (int)Math.Ceiling(ts.Height) + 2 * pad;
                Bitmap b = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
                using (Graphics cg = Graphics.FromImage(b))
                {
                    cg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    cg.Clear(Color.Transparent);
                    using (SolidBrush fore = new SolidBrush(Color.White)) cg.DrawString(c.Text, font, fore, new RectangleF(0, 0, bw, bh), sf);
                }
                Shade(b, new[] { Math.Max(1, (int)(size * 0.05)), Math.Max(2, (int)(size * 0.24)) }, new[] { 0.55, 1.15 });
                c.Picture = b;
                bool tall = H > W;
                int x = (W - bw) / 2;
                int y = c.Position == "top" ? (int)(H * (tall ? 0.1 : 0.06)) - pad : c.Position == "center" || c.Position == "middle" ? (H - bh) / 2 : H - bh + pad - (int)(H * (tall ? 0.2 : 0.07));
                c.Where = new Rectangle(x, y, bw, bh);
            }
        }

        static void Shade(Bitmap b, int[] reach, double[] strength)
        {
            int w = b.Width, h = b.Height;
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int[] px = new int[w * h];
            for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * w, w);
            float[] dark = new float[w * h];
            for (int k = 0; k < reach.Length; k++)
            {
                float[] a = new float[w * h], t = new float[w * h];
                for (int i = 0; i < a.Length; i++) a[i] = ((px[i] >> 24) & 255) / 255f;
                for (int pass = 0; pass < 3; pass++) { Smear(a, t, w, h, reach[k], 1, w); Smear(t, a, h, w, reach[k], w, 1); }
                for (int i = 0; i < a.Length; i++) dark[i] = 1 - (1 - dark[i]) * (1 - Math.Min(0.8f, (float)(a[i] * strength[k])));
            }
            for (int i = 0; i < px.Length; i++)
            {
                float t = ((px[i] >> 24) & 255) / 255f, all = t + dark[i] * (1 - t);
                int v = all <= 0 ? 0 : (int)(255 * t / all + 0.5f);
                px[i] = ((int)(all * 255 + 0.5f) << 24) | (v << 16) | (v << 8) | v;
            }
            for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * w, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w);
            b.UnlockBits(d);
        }

        static void Smear(float[] from, float[] to, int along, int lines, int r, int step, int stride)
        {
            float n = 2 * r + 1;
            for (int l = 0; l < lines; l++)
            {
                int o = l * stride;
                float sum = 0;
                for (int i = 0; i <= r && i < along; i++) sum += from[o + i * step];
                for (int i = 0; i < along; i++)
                {
                    to[o + i * step] = sum / n;
                    if (i + r + 1 < along) sum += from[o + (i + r + 1) * step];
                    if (i - r >= 0) sum -= from[o + (i - r) * step];
                }
            }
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
