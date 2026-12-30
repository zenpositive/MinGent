using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MinGent
{
    [ComImport, Guid("a714590a-58af-430a-85bf-44f5ec838d85"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfPlayer
    {
        [PreserveSig] int Play();
        [PreserveSig] int Pause();
        [PreserveSig] int Stop();
        [PreserveSig] int FrameStep();
        [PreserveSig] int SetPosition([In] ref Guid kind, IntPtr position);
        [PreserveSig] int GetPosition([In] ref Guid kind, IntPtr position);
        [PreserveSig] int GetDuration([In] ref Guid kind, IntPtr duration);
        [PreserveSig] int SetRate(float rate);
        [PreserveSig] int GetRate(out float rate);
        [PreserveSig] int GetSupportedRates(int forward, out float slowest, out float fastest);
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int CreateMediaItemFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, int sync, IntPtr data, out IntPtr item);
        [PreserveSig] int CreateMediaItemFromObject(IntPtr source, int sync, IntPtr data, out IntPtr item);
        [PreserveSig] int SetMediaItem(IntPtr item);
        [PreserveSig] int ClearMediaItem();
        [PreserveSig] int GetMediaItem(out IntPtr item);
        [PreserveSig] int GetVolume(out float volume);
        [PreserveSig] int SetVolume(float volume);
        [PreserveSig] int GetBalance(out float balance);
        [PreserveSig] int SetBalance(float balance);
        [PreserveSig] int GetMute(out int mute);
        [PreserveSig] int SetMute(int mute);
        [PreserveSig] int GetNativeVideoSize(out Size video, out Size shape);
        [PreserveSig] int GetIdealVideoSize(out Size least, out Size most);
        [PreserveSig] int SetVideoSourceRect(IntPtr rect);
        [PreserveSig] int GetVideoSourceRect(IntPtr rect);
        [PreserveSig] int SetAspectRatioMode(int mode);
        [PreserveSig] int GetAspectRatioMode(out int mode);
        [PreserveSig] int GetVideoWindow(out IntPtr window);
        [PreserveSig] int UpdateVideo();
        [PreserveSig] int SetBorderColor(int color);
        [PreserveSig] int GetBorderColor(out int color);
        [PreserveSig] int InsertEffect(IntPtr effect, int optional);
        [PreserveSig] int RemoveEffect(IntPtr effect);
        [PreserveSig] int RemoveAllEffects();
        [PreserveSig] int Shutdown();
    }

    [ComImport, Guid("766c8ffb-5fdb-4fea-a28d-b912996f51bd"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfPlayerEvents
    {
        [PreserveSig] void OnMediaPlayerEvent(IntPtr header);
    }

    static class VideoShots
    {
        static readonly object one = new object();

        public static bool IsVideo(string path)
        {
            string ext = (Path.GetExtension(path ?? "") ?? "").ToLowerInvariant();
            return Array.IndexOf(new[] { ".mp4", ".m4v", ".mov", ".webm", ".mkv", ".avi", ".wmv", ".ogv" }, ext) >= 0;
        }

        public static void Make(string video, string dir, Action<string, double> done)
        {
            Thread t = new Thread(delegate()
            {
                string made = null;
                double seconds = 0;
                lock (one)
                {
                    try
                    {
                        string name = OutFiles.ShotName(video), to = name == null ? null : Path.Combine(dir, name + "-video.jpg");
                        if (to != null)
                        {
                            bool have = File.Exists(to);
                            using (Bitmap b = Frame(video, !have, out seconds))
                                if (b != null)
                                {
                                    Directory.CreateDirectory(dir);
                                    SaveJpeg(b, to + ".tmp");
                                    File.Move(to + ".tmp", to);
                                    have = true;
                                }
                            if (have) made = to;
                        }
                    }
                    catch (Exception) { }
                }
                done(made, seconds);
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        public static void Cover(string video, Action<ImageData> done)
        {
            Thread t = new Thread(delegate()
            {
                ImageData made = null;
                lock (one)
                {
                    try
                    {
                        double seconds;
                        using (Bitmap b = Frame(video, true, out seconds))
                            if (b != null)
                            {
                                int side = Math.Min(b.Width, b.Height), of = Math.Min(side, 320);
                                using (Bitmap sq = new Bitmap(of, of, PixelFormat.Format24bppRgb))
                                {
                                    using (Graphics g = Graphics.FromImage(sq))
                                    {
                                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                        g.DrawImage(b, new Rectangle(0, 0, of, of), new Rectangle((b.Width - side) / 2, (b.Height - side) / 2, side, side), GraphicsUnit.Pixel);
                                        Badge(g, new RectangleF(0, 0, of, of), of * 0.42f);
                                    }
                                    made = ImageTools.Encode(sq, 320);
                                }
                            }
                    }
                    catch (Exception) { }
                }
                if (made != null) done(made);
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        static Bitmap Frame(string video, bool draw, out double seconds)
        {
            double length = 0;
            Bitmap got = MediaThread.Run<Bitmap>(delegate
            {
                MediaInfo info = MediaInfo.Probe(video);
                length = info.Seconds;
                if (!info.HasVideo || !draw) return null;
                Bitmap best = null;
                double seen = -1;
                foreach (double at in new[] { Math.Min(1, length * 0.1), length * 0.3, length * 0.6 })
                {
                    using (VideoSource src = new VideoSource(video, at, info.Rotation))
                    {
                        Bitmap f = src.At(at);
                        if (f == null) continue;
                        double detail = Detail(f);
                        if (detail > seen * 1.6 + 2)
                        {
                            if (best != null) best.Dispose();
                            best = Fit(f, src.Rotation, 1280);
                            seen = detail;
                        }
                    }
                    if (seen > 24 || length < 0.4) break;
                }
                return best;
            }, null);
            seconds = length;
            return got;
        }

        static double Detail(Bitmap b)
        {
            double sum = 0, square = 0;
            int n = 0;
            for (int y = 0; y < 18; y++)
                for (int x = 0; x < 32; x++)
                {
                    Color c = b.GetPixel(Math.Min(b.Width - 1, (int)((x + 0.5) * b.Width / 32)), Math.Min(b.Height - 1, (int)((y + 0.5) * b.Height / 18)));
                    double v = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
                    sum += v; square += v * v; n++;
                }
            double mean = sum / n;
            return Math.Sqrt(Math.Max(0, square / n - mean * mean));
        }

        static Bitmap Fit(Bitmap b, int turn, int most)
        {
            double k = Math.Min(1, most / (double)Math.Max(b.Width, b.Height));
            Bitmap o = new Bitmap(Math.Max(1, (int)Math.Round(b.Width * k)), Math.Max(1, (int)Math.Round(b.Height * k)), PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(o))
            using (ImageAttributes a = new ImageAttributes())
            {
                a.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(b, new Rectangle(0, 0, o.Width, o.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, a);
            }
            if (turn == 90) o.RotateFlip(RotateFlipType.Rotate90FlipNone);
            else if (turn == 180) o.RotateFlip(RotateFlipType.Rotate180FlipNone);
            else if (turn == 270) o.RotateFlip(RotateFlipType.Rotate270FlipNone);
            return o;
        }

        static void SaveJpeg(Bitmap b, string to)
        {
            foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
                if (c.FormatID == ImageFormat.Jpeg.Guid)
                {
                    using (EncoderParameters p = new EncoderParameters(1))
                    {
                        p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                        b.Save(to, c, p);
                    }
                    return;
                }
            b.Save(to, ImageFormat.Jpeg);
        }

        public static void Badge(Graphics g, RectangleF r, float size)
        {
            SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = r.X + (r.Width - size) / 2, y = r.Y + (r.Height - size) / 2, cx = x + size / 2, cy = y + size / 2, k = size * 0.19f;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(168, 12, 12, 12))) g.FillEllipse(b, x, y, size, size);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddPolygon(new PointF[] { new PointF(cx - k * 0.72f, cy - k), new PointF(cx + k * 1.08f, cy), new PointF(cx - k * 0.72f, cy + k) });
                using (Pen round = new Pen(Color.White, Math.Max(1.5f, size * 0.05f))) { round.LineJoin = LineJoin.Round; g.FillPath(Brushes.White, p); g.DrawPath(round, p); }
            }
            g.SmoothingMode = was;
        }

        public static string Clock(double seconds)
        {
            int s = (int)Math.Max(0, Math.Floor(seconds + 0.001));
            string tail = (s / 60 % 60).ToString(s >= 3600 ? "00" : "0", CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
            return s >= 3600 ? (s / 3600).ToString(CultureInfo.InvariantCulture) + ":" + tail : tail;
        }
    }

    sealed class VideoPane : Control
    {
        [DllImport("mfplay.dll", ExactSpelling = true)] static extern int MFPCreateMediaPlayer([MarshalAs(UnmanagedType.LPWStr)] string url, int start, int options, MfPlayerEvents events, IntPtr window, out MfPlayer player);

        sealed class Listener : MfPlayerEvents
        {
            public VideoPane Pane;

            public void OnMediaPlayerEvent(IntPtr header)
            {
                VideoPane p = Pane;
                if (p == null || header == IntPtr.Zero) return;
                try { p.On(Marshal.ReadInt32(header, 0), Marshal.ReadInt32(header, 4)); } catch (Exception) { }
            }
        }

        sealed class Screen : Control
        {
            public Screen() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true); SetStyle(ControlStyles.Selectable, false); }

            protected override void OnPaint(PaintEventArgs e)
            {
                VideoPane p = (VideoPane)Parent;
                if (p != null && p.player != null && p.live) p.player.UpdateVideo();
                else e.Graphics.Clear(Color.Black);
            }
        }

        sealed class Strip : Control
        {
            public Strip() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); }
        }

        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint what);

        static readonly Color Bar = Color.FromArgb(24, 24, 24), Ink = Color.FromArgb(240, 240, 240), Dim = Color.FromArgb(168, 168, 168), Rail = Color.FromArgb(78, 78, 78);
        static bool muted;
        static float loud = 1;
        static Cursor none;

        public static float Loud { get { return loud; } set { loud = Math.Max(0, Math.Min(1, value)); } }

        readonly Theme th;
        readonly string path;
        readonly Screen screen = new Screen();
        readonly Strip strip = new Strip();
        readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer();
        readonly ThemedTip tip = new ThemedTip();
        readonly List<string> icons = new List<string>();
        readonly List<string> tips = new List<string>();
        readonly List<Action> acts = new List<Action>();
        MfPlayer player;
        Listener events;
        double at, length, from, aim = -1;
        bool live, playing, ended, resting, seeking, dragging, pulling, broken, full, before;
        int hover = -1;
        DateTime moved = DateTime.UtcNow, awake, heard;
        readonly Tween room;
        Point lastMouse;

        public bool Floating = true;
        public event Action Failed, Expand, Ended;
        public event Action<char> Typed;

        public VideoPane(Theme th, string path)
        {
            this.th = th;
            this.path = path;
            SetStyle(ControlStyles.Selectable, true);
            BackColor = Color.Black;
            Font = UI.Font;
            TabStop = true;
            AccessibleName = "Video " + Path.GetFileName(path);
            AccessibleRole = AccessibleRole.Animation;
            tip.Th = th;
            room = new Tween(strip, 0, strip.Invalidate);
            Controls.Add(strip);
            Controls.Add(screen);
            strip.Paint += PaintStrip;
            strip.MouseDown += StripDown;
            strip.MouseMove += StripMove;
            strip.MouseUp += delegate(object o, MouseEventArgs e) { bool was = pulling; dragging = pulling = false; if (was) StripMove(o, e); };
            strip.MouseLeave += delegate { if (hover >= 0) { hover = -1; tip.SetToolTip(strip, null); Room(); strip.Invalidate(); } };
            strip.MouseWheel += delegate(object o, MouseEventArgs e) { Wheel(e, hover == 0 || hover == 1002 || full || !Floating); };
            screen.MouseWheel += delegate(object o, MouseEventArgs e) { Wheel(e, full || !Floating); };
            screen.MouseDown += delegate(object o, MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left && e.Clicks == 1) { before = playing; Toggle(); } };
            screen.MouseDoubleClick += delegate(object o, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || Expand == null) return;
                if (live && before) player.Play(); else Pause();
                Expand();
            };
            beat.Interval = 60;
            beat.Tick += delegate { Beat(); };
            AddIcon("speaker", "Sound", delegate { Mute(!muted && loud > 0); });
        }

        public double Position { get { return ended ? length : aim >= 0 ? aim : at; } }
        public bool Playing { get { return playing; } }
        public bool Done { get { return ended; } }

        public bool Full
        {
            get { return full; }
            set
            {
                full = value;
                hover = -1;
                tip.SetToolTip(strip, null);
                moved = DateTime.UtcNow;
                if (!full) screen.Cursor = Cursors.Default;
                strip.Invalidate();
            }
        }

        public void AddIcon(string icon, string text, Action act) { icons.Add(icon); tips.Add(text); acts.Add(act); }

        public bool Start(double start)
        {
            from = start;
            ReadAloud.Stop();
            try
            {
                events = new Listener { Pane = this };
                IntPtr window = screen.Handle;
                int hr = MFPCreateMediaPlayer(Path.GetFullPath(path), 0, 0, events, window, out player);
                if (hr < 0 || player == null) { Break(); return false; }
                player.SetBorderColor(0);
            }
            catch (Exception) { Break(); return false; }
            beat.Start();
            return true;
        }

        void Break()
        {
            if (broken) return;
            broken = true;
            if (Failed != null && IsHandleCreated) BeginInvoke(new Action(delegate { if (Failed != null) Failed(); }));
        }

        void On(int kind, int hr)
        {
            if (IsDisposed) return;
            if (kind == 10 || (hr < 0 && !live)) { Break(); return; }
            if (kind == 6)
            {
                live = true;
                length = Read(false);
                player.SetVolume(loud * loud);
                player.SetMute(muted ? 1 : 0);
                if (from > 0.05) { aim = from; Send(); }
                player.Play();
            }
            else if (kind == 0 && resting) player.Pause();
            else if (kind == 0) { playing = true; ended = false; }
            else if (kind == 1 || kind == 2)
            {
                playing = false;
                if (kind == 1) Rested();
            }
            else if (kind == 3)
            {
                seeking = false;
                if (Math.Abs(aim - sent) > 0.01 && aim >= 0) Send(); else { at = Math.Max(0, sent); aim = -1; }
            }
            else if (kind == 11)
            {
                playing = false;
                ended = true;
                at = length;
                if (Ended != null && !full) BeginInvoke(new Action(delegate { if (Ended != null) Ended(); }));
                else if (resting) Rested();
                else
                {
                    resting = true;
                    player.SetMute(1);
                    aim = Math.Max(0, length - 0.3);
                    Send();
                    player.Play();
                }
            }
            strip.Invalidate();
        }

        void Rested()
        {
            if (!resting) return;
            resting = false;
            player.SetMute(muted ? 1 : 0);
        }

        double sent;

        double Read(bool position)
        {
            if (player == null) return 0;
            IntPtr pv = Marshal.AllocCoTaskMem(24);
            try
            {
                for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                Guid kind = Guid.Empty;
                int hr = position ? player.GetPosition(ref kind, pv) : player.GetDuration(ref kind, pv);
                return hr < 0 ? position ? at : 0 : Marshal.ReadInt64(pv, 8) / 1e7;
            }
            finally { Marshal.FreeCoTaskMem(pv); }
        }

        void Send()
        {
            if (player == null || aim < 0) return;
            IntPtr pv = Marshal.AllocCoTaskMem(24);
            try
            {
                for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                Marshal.WriteInt16(pv, 0, 20);
                Marshal.WriteInt64(pv, 8, (long)(aim * 1e7));
                Guid kind = Guid.Empty;
                sent = aim;
                seeking = player.SetPosition(ref kind, pv) >= 0;
                if (!seeking) aim = -1;
            }
            finally { Marshal.FreeCoTaskMem(pv); }
        }

        public void Seek(double to)
        {
            if (!live || length <= 0) return;
            aim = Math.Max(0, Math.Min(Math.Max(0, length - 0.05), to));
            Rested();
            ended = false;
            if (!seeking) Send();
            strip.Invalidate();
        }

        public void Toggle()
        {
            if (!live) return;
            moved = DateTime.UtcNow;
            if (playing) player.Pause();
            else { ReadAloud.Stop(); if (ended) Seek(0); player.Play(); }
        }

        public void Pause() { if (live && playing) player.Pause(); }

        public void Mute(bool on)
        {
            if (!on && loud < 0.03f) { loud = 0.5f; if (player != null) player.SetVolume(loud * loud); }
            muted = on;
            if (player != null) player.SetMute(on ? 1 : 0);
            strip.Invalidate();
        }

        void Louder(float to, bool show)
        {
            loud = Math.Max(0, Math.Min(1, to));
            if (loud < 0.03f) loud = 0;
            muted = false;
            if (player != null) { player.SetVolume(loud * loud); if (!resting) player.SetMute(0); }
            if (show) { heard = DateTime.UtcNow; Room(); }
            strip.Invalidate();
        }

        void Wheel(MouseEventArgs e, bool mine)
        {
            HandledMouseEventArgs h = e as HandledMouseEventArgs;
            if (!mine || h == null || h.Handled) return;
            h.Handled = true;
            Louder((muted ? 0 : loud) + 0.05f * e.Delta / 120f, true);
        }

        int Wide { get { return strip.Width < UI.S(250) ? 0 : UI.S(66); } }

        void Room()
        {
            float to = Wide > 0 && (pulling || hover == 0 || hover == 1002 || (DateTime.UtcNow - heard).TotalSeconds < 1.4) ? 1 : 0;
            if (room.Target != to) room.To(to, to > 0 ? 180 : 140, !th.HighContrast);
        }

        void Beat()
        {
            if (player == null) return;
            if (playing && aim < 0) at = Math.Min(length > 0 ? length : double.MaxValue, Read(true));
            Point p = Cursor.Position;
            bool inside = Visible && RectangleToScreen(ClientRectangle).Contains(p);
            if (p != lastMouse) { lastMouse = p; if (inside) moved = DateTime.UtcNow; }
            Room();
            bool show = !Floating || !playing || dragging || pulling || (DateTime.UtcNow - heard).TotalSeconds < 1.8 || (inside && (DateTime.UtcNow - moved).TotalSeconds < 2.2) || (strip.Visible && inside && strip.RectangleToScreen(strip.ClientRectangle).Contains(p));
            if (strip.Visible != show) { strip.Visible = show; if (!show) screen.Invalidate(); }
            if (full)
            {
                if (none == null) using (Bitmap b = new Bitmap(32, 32)) none = new Cursor(b.GetHicon());
                Cursor c = show ? Cursors.Default : none;
                if (screen.Cursor != c) screen.Cursor = c;
            }
            if (playing && (DateTime.UtcNow - awake).TotalSeconds > 25) { awake = DateTime.UtcNow; SetThreadExecutionState(3); }
            if (show) strip.Invalidate(new Rectangle(0, 0, IconRect(0).Left, strip.Height));
        }

        int StripH { get { return UI.S(38); } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            Rectangle r = ClientRectangle;
            strip.SetBounds(0, r.Height - StripH, r.Width, StripH);
            Rectangle s = Floating ? r : new Rectangle(0, 0, r.Width, Math.Max(1, r.Height - StripH));
            if (screen.Bounds != s) { screen.Bounds = s; screen.Invalidate(); }
        }

        Rectangle PlayRect { get { int s = UI.S(30); return new Rectangle(UI.S(5), (StripH - s) / 2, s, s); } }

        Rectangle IconRect(int i)
        {
            int s = UI.S(30);
            return new Rectangle(strip.Width - UI.S(5) - (icons.Count - i) * s, (StripH - s) / 2, s, s);
        }

        Rectangle LoudRect { get { int w = (int)Math.Round(Wide * room.Value); return new Rectangle(IconRect(0).Left - w, 0, w, StripH); } }

        RectangleF LoudLine { get { int w = Wide; return new RectangleF(IconRect(0).Left - w + UI.S(8), 0, w - UI.S(12), StripH); } }

        void LoudTo(int x) { RectangleF r = LoudLine; if (r.Width > 1) Louder((x - r.X) / r.Width, false); }

        string Time { get { return VideoShots.Clock(Position) + " / " + VideoShots.Clock(length); } }

        Rectangle RailRect
        {
            get
            {
                int x = PlayRect.Right + UI.S(6);
                if (strip.Width > UI.S(250)) x += TextRenderer.MeasureText(VideoShots.Clock(length) + " / " + VideoShots.Clock(length), Fonts.Small, Size.Empty, TextFormatFlags.NoPadding).Width + UI.S(10);
                return new Rectangle(x, 0, Math.Max(UI.S(20), LoudRect.Left - UI.S(10) - x), StripH);
            }
        }

        void PaintStrip(object o, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Bar);
            if (hover == 1000) Glyphs.FillRound(g, Color.FromArgb(52, 52, 52), PlayRect, UI.S(7));
            Glyphs.Draw(playing ? "pause" : "play", g, PlayRect, Ink);
            Rectangle rail = RailRect;
            if (strip.Width > UI.S(250))
                TextRenderer.DrawText(g, Time, Fonts.Small, new Rectangle(PlayRect.Right + UI.S(6), 0, rail.X - PlayRect.Right, StripH), Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int h = hover == 1001 || dragging ? UI.S(6) : UI.S(4);
            RectangleF line = new RectangleF(rail.X, (StripH - h) / 2f, rail.Width, h);
            SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Rail)) using (GraphicsPath p = Glyphs.RoundF(line, h / 2f)) g.FillPath(b, p);
            float part = length > 0 ? (float)Math.Max(0, Math.Min(1, Position / length)) : 0;
            Color mark = th.HighContrast ? SystemColors.Highlight : th.Accent;
            if (part > 0) using (SolidBrush b = new SolidBrush(mark)) using (GraphicsPath p = Glyphs.RoundF(new RectangleF(line.X, line.Y, Math.Max(h, line.Width * part), h), h / 2f)) g.FillPath(b, p);
            float k = hover == 1001 || dragging ? UI.S(12) : UI.S(9);
            using (SolidBrush b = new SolidBrush(Ink)) g.FillEllipse(b, line.X + (line.Width - k) * part, (StripH - k) / 2f, k, k);
            Rectangle open = LoudRect;
            if (open.Width > 1)
            {
                RectangleF all = LoudLine;
                float heard = muted ? 0 : loud, tall = UI.S(4), knob = pulling || hover == 1002 ? UI.S(11) : UI.S(9);
                Region clip = g.Clip;
                g.SetClip(open);
                using (SolidBrush b = new SolidBrush(Rail)) using (GraphicsPath p = Glyphs.RoundF(new RectangleF(all.X, (StripH - tall) / 2f, all.Width, tall), tall / 2f)) g.FillPath(b, p);
                if (heard > 0) using (SolidBrush b = new SolidBrush(Dim)) using (GraphicsPath p = Glyphs.RoundF(new RectangleF(all.X, (StripH - tall) / 2f, Math.Max(tall, all.Width * heard), tall), tall / 2f)) g.FillPath(b, p);
                using (SolidBrush b = new SolidBrush(Ink)) g.FillEllipse(b, all.X + (all.Width - knob) * heard, (StripH - knob) / 2f, knob, knob);
                g.Clip = clip;
                clip.Dispose();
            }
            g.SmoothingMode = was;
            for (int i = 0; i < icons.Count; i++)
            {
                Rectangle r = IconRect(i);
                if (hover == i) Glyphs.FillRound(g, Color.FromArgb(52, 52, 52), r, UI.S(7));
                Glyphs.Draw(i == 0 && (muted || loud <= 0) ? "speakeroff" : full && icons[i] == "expand" ? "shrink" : icons[i], g, r, Ink);
            }
        }

        int HitAt(Point p)
        {
            if (PlayRect.Contains(p)) return 1000;
            for (int i = 0; i < icons.Count; i++) if (IconRect(i).Contains(p)) return i;
            if (room.Target > 0 && Rectangle.Inflate(LoudRect, UI.S(4), 0).Contains(p)) return 1002;
            return Rectangle.Inflate(RailRect, UI.S(6), 0).Contains(p) ? 1001 : -1;
        }

        void StripDown(object o, MouseEventArgs e)
        {
            Focus();
            if (e.Button != MouseButtons.Left) return;
            int h = HitAt(e.Location);
            if (h == 1000) Toggle();
            else if (h == 1001) { dragging = true; SeekTo(e.X); }
            else if (h == 1002) { pulling = true; LoudTo(e.X); }
            else if (h >= 0) acts[h]();
        }

        void SeekTo(int x)
        {
            Rectangle r = RailRect;
            Seek(length * Math.Max(0, Math.Min(1, (x - r.X) / (double)Math.Max(1, r.Width))));
        }

        void StripMove(object o, MouseEventArgs e)
        {
            if (dragging) { SeekTo(e.X); return; }
            if (pulling) { LoudTo(e.X); return; }
            int h = HitAt(e.Location);
            if (h == hover) return;
            hover = h;
            Room();
            strip.Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            tip.SetToolTip(strip, h == 1000 ? (playing ? "Pause (Space)" : "Play (Space)") : h == 0 ? (muted || loud <= 0 ? "Turn the sound on" : "Mute") : h > 0 && h < 1000 ? (full && icons[h] == "expand" ? "Leave full screen (Esc)" : tips[h]) : null);
            strip.Invalidate();
        }

        public bool Key(Keys k)
        {
            if (Typed != null && !full && (k == Keys.K || k == Keys.M || k == Keys.Home)) return false;
            switch (k)
            {
                case Keys.Space: case Keys.K: Toggle(); return true;
                case Keys.Left: Seek(Position - 5); return true;
                case Keys.Right: Seek(Position + 5); return true;
                case Keys.Home: Seek(0); return true;
                case Keys.Up: Louder((muted ? 0 : loud) + 0.05f, true); return true;
                case Keys.Down: Louder((muted ? 0 : loud) - 0.05f, true); return true;
                case Keys.M: Mute(!muted && loud > 0); return true;
            }
            return false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) { return Key(keyData) || base.ProcessCmdKey(ref msg, keyData); }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (Typed != null && !full && !char.IsControl(e.KeyChar)) { e.Handled = true; Typed(e.KeyChar); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                beat.Stop();
                beat.Dispose();
                room.Dispose();
                tip.Dispose();
                if (events != null) events.Pane = null;
                MfPlayer p = player;
                player = null;
                live = false;
                if (p != null)
                {
                    try { p.Shutdown(); } catch (Exception) { }
                    try { Marshal.ReleaseComObject(p); } catch (Exception) { }
                }
            }
            base.Dispose(disposing);
        }
    }

    sealed class VideoFull : Form
    {
        readonly VideoPane pane;
        readonly Action back;
        bool left;

        VideoFull(VideoPane pane, Rectangle at, Action back)
        {
            this.pane = pane;
            this.back = back;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            Text = pane.AccessibleName;
            Bounds = at;
        }

        public static VideoFull Show(Control from, VideoPane pane, Action back)
        {
            Form owner = from.FindForm();
            VideoFull f = new VideoFull(pane, System.Windows.Forms.Screen.FromControl(from).Bounds, back);
            if (owner != null) f.Show(owner); else f.Show();
            pane.Full = true;
            f.Controls.Add(pane);
            pane.Dock = DockStyle.Fill;
            pane.Visible = true;
            pane.Focus();
            return f;
        }

        public void Return()
        {
            if (left) return;
            left = true;
            pane.Full = false;
            pane.Dock = DockStyle.None;
            back();
            Close();
        }

        public void Drop()
        {
            left = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (left) return;
            left = true;
            pane.Full = false;
            pane.Dock = DockStyle.None;
            back();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape || keyData == Keys.F || keyData == Keys.F11) { Return(); return true; }
            return pane.Key(keyData) || base.ProcessCmdKey(ref msg, keyData);
        }
    }

    sealed class VideoViewer : ThemedForm
    {
        static readonly List<VideoViewer> open = new List<VideoViewer>();

        readonly Theme th;
        readonly string path;
        readonly VideoPane pane;
        Rectangle back;
        bool full;

        VideoViewer(Theme th, string path, string name, Action folder, Action save, Action other) : base(th, name, 900, 600)
        {
            this.th = th;
            this.path = path;
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            AccessibleName = "Video " + name;
            BackColor = th.Back;
            Padding = new Padding(0, HeadH, 0, 0);
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            MinimumSize = new Size(UI.S(360), UI.S(260));
            pane = new VideoPane(th, path) { Floating = false, Dock = DockStyle.Fill };
            pane.AddIcon("folder", "Show in its folder", folder);
            pane.AddIcon("download", "Save a copy...", save);
            pane.AddIcon("external", "Open in another program", delegate { pane.Pause(); other(); });
            pane.AddIcon("expand", "Full screen (F)", Flip);
            pane.Expand += Flip;
            pane.Failed += delegate { Close(); other(); };
            Controls.Add(pane);
            AddClose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!full) TextRenderer.DrawText(e.Graphics, Text, Fonts.Semi, new Rectangle(UI.S(24), UI.S(14), Math.Max(1, ClientSize.Width - UI.S(90)), UI.S(34)), th.Fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        public static void Show(Form owner, Theme th, string path, string name, Action folder, Action save, Action other)
        {
            foreach (VideoViewer o in open.ToArray()) if (string.Equals(o.path, path, StringComparison.OrdinalIgnoreCase)) o.Close();
            VideoViewer v = new VideoViewer(th, path, name, folder, save, other);
            Rectangle area = owner != null ? owner.Bounds : System.Windows.Forms.Screen.PrimaryScreen.WorkingArea, work = System.Windows.Forms.Screen.FromRectangle(area).WorkingArea;
            double k = Math.Min(Math.Min(UI.S(1100), work.Width * 0.85) / 16, Math.Min(UI.S(760), work.Height * 0.85 - UI.S(80)) / 9);
            int w = Math.Max(v.MinimumSize.Width, (int)(16 * k)), h = Math.Max(v.MinimumSize.Height, (int)(9 * k) + UI.S(38) + HeadH);
            v.Bounds = new Rectangle(Math.Max(work.Left, Math.Min(work.Right - w, area.X + (area.Width - w) / 2)), Math.Max(work.Top, Math.Min(work.Bottom - h, area.Y + (area.Height - h) / 2)), w, h);
            open.Add(v);
            ChatWindows.Add(v, v.pane.Pause);
            if (owner != null) v.Show(owner); else v.Show();
            v.pane.Start(0);
            v.pane.Focus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            open.Remove(this);
        }

        void Flip()
        {
            full = !full;
            if (full)
            {
                back = Bounds;
                sheet.Bare = true;
                Shut.Visible = false;
                Padding = Padding.Empty;
                Bounds = System.Windows.Forms.Screen.FromControl(this).Bounds;
            }
            else
            {
                Padding = new Padding(0, HeadH, 0, 0);
                Shut.Visible = true;
                Bounds = back;
                sheet.Bare = false;
            }
            pane.Floating = full;
            pane.Full = full;
            pane.PerformLayout();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { if (full) Flip(); else Close(); return true; }
            if (keyData == Keys.F || keyData == Keys.F11) { Flip(); return true; }
            return pane.Key(keyData) || base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
