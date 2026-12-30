using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MinGent
{
    static class Curve
    {
        public static double Out(double t) { return Bezier(0.22, 1, 0.36, 1, t); }
        public static double Move(double t) { return Bezier(0.7, 0, 0.18, 1, t); }
        public static double Ease(double t) { return Bezier(0.25, 0.1, 0.25, 1, t); }
        public static double Drift(double t) { return Bezier(0.45, 0, 0.55, 1, t); }
        public static double Flat(double t) { return t; }

        static double Bezier(double x1, double y1, double x2, double y2, double x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            double lo = 0, hi = 1, t = x;
            for (int i = 0; i < 24; i++)
            {
                double at = Of(x1, x2, t);
                if (Math.Abs(at - x) < 0.0005) break;
                if (at < x) lo = t; else hi = t;
                t = (lo + hi) / 2;
            }
            return Of(y1, y2, t);
        }

        static double Of(double a, double b, double t) { double u = 1 - t; return 3 * u * u * t * a + 3 * u * t * t * b + t * t * t; }
    }

    sealed class Motion
    {
        [DllImport("dwmapi.dll")] static extern int DwmFlush();

        static readonly List<Motion> running = new List<Motion>();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static SynchronizationContext ui;
        static Thread pacer;
        static volatile bool wanted, posted;
        static double ticked;

        readonly Control owner;
        readonly Action<double> step;
        readonly Action done;
        readonly Func<double, double> curve;
        double start = -1;
        readonly int ms, delay;

        Motion(Control owner, int ms, int delay, Func<double, double> curve, Action<double> step, Action done)
        {
            this.owner = owner;
            this.ms = Math.Max(1, ms);
            this.curve = curve ?? Curve.Out;
            this.step = step;
            this.done = done;
            this.delay = delay;
        }

        public static bool Allowed(Control c) { return Native.Animations && c != null && !c.IsDisposed && c.IsHandleCreated && c.Visible; }

        public static double Now { get { return clock.Elapsed.TotalMilliseconds; } }

        public static Motion Run(Control owner, int ms, Func<double, double> curve, Action<double> step, Action done) { return Run(owner, ms, 0, curve, step, done); }

        public static Motion Run(Control owner, int ms, int delay, Func<double, double> curve, Action<double> step, Action done)
        {
            if (!Allowed(owner))
            {
                step(1);
                if (done != null) done();
                return null;
            }
            Motion m = new Motion(owner, ms, delay, curve, step, done);
            running.Add(m);
            Start();
            return m;
        }

        public void Stop() { running.Remove(this); }

        public void Finish()
        {
            if (!running.Remove(this)) return;
            step(1);
            if (done != null) done();
        }

        public static void FinishAll(Control owner)
        {
            foreach (Motion m in running.ToArray()) if (m.owner == owner) m.Finish();
        }

        static void Start()
        {
            if (ui == null) ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            wanted = true;
            if (pacer == null)
            {
                pacer = new Thread(Pace);
                pacer.IsBackground = true;
                pacer.Name = "Motion";
                pacer.Priority = ThreadPriority.AboveNormal;
                pacer.Start();
            }
            wake.Set();
        }

        static void Pace()
        {
            bool flush = Environment.OSVersion.Platform == PlatformID.Win32NT;
            while (true)
            {
                if (!wanted) { wake.WaitOne(); continue; }
                double before = clock.Elapsed.TotalMilliseconds;
                if (flush) try { if (DwmFlush() != 0) flush = false; } catch (Exception) { flush = false; }
                double took = clock.Elapsed.TotalMilliseconds - before;
                if (took < 3) Thread.Sleep(took < 0.5 ? 8 : 4);
                if (posted) continue;
                posted = true;
                try { ui.Post(Tick, null); } catch (Exception) { posted = false; }
            }
        }

        static void Tick(object state)
        {
            try
            {
                double now = clock.Elapsed.TotalMilliseconds, late = ticked > 0 ? now - ticked - 50 : 0;
                ticked = now;
                foreach (Motion m in running.ToArray())
                {
                    if (m.start < 0) m.start = now + m.delay;
                    else if (late > 0) m.start += late;
                    if (!running.Contains(m)) continue;
                    if (m.owner.IsDisposed) { running.Remove(m); continue; }
                    double t = (now - m.start) / m.ms;
                    if (t < 0) continue;
                    bool last = t >= 1;
                    if (last) running.Remove(m);
                    try
                    {
                        m.step(last ? 1 : m.curve(t));
                        if (last && m.done != null) m.done();
                    }
                    catch (Exception ex) { running.Remove(m); Program.LogError(ex); }
                }
                HashSet<Control> owners = new HashSet<Control>();
                foreach (Motion m in running.ToArray())
                    if (owners.Add(m.owner) && m.owner.IsHandleCreated && !m.owner.IsDisposed) m.owner.Update();
            }
            catch (Exception ex) { Program.LogError(ex); }
            finally
            {
                if (running.Count == 0) { wanted = false; ticked = 0; }
                posted = false;
            }
        }
    }

    sealed class Tween : IDisposable
    {
        readonly Action changed;
        readonly Control owner;
        Motion run;
        public float Value;
        public float Target;

        public Tween(Control owner, float value, Action onChange)
        {
            this.owner = owner;
            Value = Target = value;
            changed = onChange;
        }

        public bool Moving { get { return run != null; } }

        public void To(float target, int ms) { To(target, ms, true); }

        public void To(float target, int ms, bool animate) { To(target, ms, animate, Curve.Out); }

        public void To(float target, int ms, bool animate, Func<double, double> curve)
        {
            if (run != null) { run.Stop(); run = null; }
            Target = target;
            float from = Value;
            if (!animate || ms <= 0 || from == target) { Value = target; changed(); return; }
            run = Motion.Run(owner, ms, curve, delegate(double t) { Value = (float)(from + (target - from) * t); changed(); }, delegate { run = null; });
        }

        public void Dispose() { if (run != null) { run.Stop(); run = null; } }
    }

    sealed class Drum : IDisposable
    {
        readonly Control owner;
        readonly Action changed;
        Dictionary<int, object> words = new Dictionary<int, object>();
        Motion run;
        double before;
        float at;
        int goal;

        public Drum(Control owner, Action changed) { this.owner = owner; this.changed = changed; }

        public bool Still { get { return run == null; } }

        public void Turn(object word, int way, bool animate)
        {
            if (!animate || words.Count == 0 || !Motion.Allowed(owner))
            {
                words.Clear();
                words[goal = 0] = word;
                Rest();
                changed();
                return;
            }
            object there;
            way = way < 0 ? -1 : 1;
            int next = goal + way;
            if (Math.Abs(next - at) < 1 && words.TryGetValue(next, out there) && !Equals(there, word)) next = goal - way;
            words[goal = next] = word;
            float low = Math.Min(at, goal) - 1, high = Math.Max(at, goal) + 1;
            foreach (int k in new List<int>(words.Keys)) if (k < low || k > high) words.Remove(k);
            if (run == null) { before = Motion.Now; run = Motion.Run(owner, 3600000, Curve.Flat, delegate { Step(); }, null); }
            changed();
        }

        public void Put(object word) { words[goal] = word; }

        public static void Edges(Graphics g, Rectangle box, int band, Color ground)
        {
            if (band < 2) return;
            Rectangle top = new Rectangle(box.X, box.Y, box.Width, band), end = new Rectangle(box.X, box.Bottom - band, box.Width, band);
            Color none = Color.FromArgb(0, ground);
            using (LinearGradientBrush b = new LinearGradientBrush(top, ground, none, LinearGradientMode.Vertical)) { b.WrapMode = WrapMode.TileFlipXY; g.FillRectangle(b, top); }
            using (LinearGradientBrush b = new LinearGradientBrush(end, none, ground, LinearGradientMode.Vertical)) { b.WrapMode = WrapMode.TileFlipXY; g.FillRectangle(b, end); }
        }

        public static void Slices(Graphics g, Rectangle box, int band, Action<float> draw)
        {
            Region was = g.Clip;
            g.SetClip(new Rectangle(box.X, box.Y + band, box.Width, box.Height - band * 2), CombineMode.Intersect);
            draw(1);
            for (int i = 0; i < band; i++)
                foreach (int y in new[] { box.Y + i, box.Bottom - 1 - i })
                {
                    g.Clip = was;
                    g.SetClip(new Rectangle(box.X, y, box.Width, 1), CombineMode.Intersect);
                    draw((i + 0.5f) / band);
                }
            g.Clip = was;
            was.Dispose();
        }

        public void Take(Drum d)
        {
            words = new Dictionary<int, object>(d.words);
            goal = d.goal;
            if (run != null) { run.Stop(); run = null; }
            at = d.at;
        }

        void Rest()
        {
            if (run != null) { run.Stop(); run = null; }
            at = goal;
        }

        void Step()
        {
            double now = Motion.Now;
            at = goal + (at - goal) * (float)Math.Exp(-Math.Max(1, Math.Min(40, now - before)) / 52);
            before = now;
            if (Math.Abs(at - goal) < 0.02f) Rest();
            changed();
        }

        public void Paint(Action<object, float> draw)
        {
            int a = (int)Math.Floor(at);
            for (int i = a; i <= a + 1; i++)
            {
                object w;
                if (Math.Abs(i - at) < 0.97f && words.TryGetValue(i, out w)) draw(w, i - at);
            }
        }

        public float Size(Func<object, float> of, bool early)
        {
            int a = (int)Math.Floor(at);
            float part = at - a;
            object p, q;
            bool first = words.TryGetValue(a, out p), second = words.TryGetValue(a + 1, out q);
            if (part <= 0 || !second) return first ? of(p) : 0;
            if (!first) return of(q);
            float x = of(p), y = of(q);
            if (early) part = y > x ? Math.Min(1, part / 0.6f) : Math.Max(0, (part - 0.4f) / 0.6f);
            return x + (y - x) * part;
        }

        public float Most(Func<object, float> of)
        {
            float most = 0;
            Paint(delegate(object w, float d) { most = Math.Max(most, of(w)); });
            return most;
        }

        public void Dispose() { if (run != null) { run.Stop(); run = null; } }
    }

    sealed class Glows : IDisposable
    {
        readonly Control owner;
        readonly int ms;
        readonly Func<double, double> curve;
        readonly Action<string> changed;
        readonly Dictionary<string, Tween> all = new Dictionary<string, Tween>(StringComparer.Ordinal);
        string at;

        public Glows(Control owner, int ms, Func<double, double> curve, Action<string> changed)
        {
            this.owner = owner;
            this.ms = ms;
            this.curve = curve;
            this.changed = changed;
        }

        public static Glows Hover(Control c) { return new Glows(c, 120, Curve.Ease, delegate { c.Invalidate(); }); }
        public static Glows Press(Control c) { return new Glows(c, 140, Curve.Out, delegate { c.Invalidate(); }); }
        public static Glows Hover(Control c, Action<string> changed) { return new Glows(c, 120, Curve.Ease, changed); }
        public static Glows Press(Control c, Action<string> changed) { return new Glows(c, 140, Curve.Out, changed); }

        Tween Of(string key)
        {
            Tween t;
            if (!all.TryGetValue(key, out t)) all[key] = t = new Tween(owner, 0, delegate { changed(key); });
            return t;
        }

        public void To(string key)
        {
            if (key == at) return;
            string was = at;
            at = key;
            if (was != null) Of(was).To(0, ms, true, curve);
            if (key != null) Of(key).To(1, ms, true, curve);
            if (all.Count > 8) foreach (string k in new List<string>(all.Keys)) if (k != at && !all[k].Moving) { all[k].Dispose(); all.Remove(k); }
        }

        public bool On { get { return at != null; } set { To(value ? "" : null); } }
        public float Value { get { return this[""]; } }
        public float this[string key] { get { Tween t; return key != null && all.TryGetValue(key, out t) ? t.Value : 0; } }

        public void Dispose() { foreach (Tween t in all.Values) t.Dispose(); all.Clear(); }

        public static void Shrink(Graphics g, Rectangle r, float push, Action paint)
        {
            if (push < 0.01f || r.Width < 8 || r.Height < 8) { paint(); return; }
            GraphicsState s = g.Save();
            float d = push * Math.Max(1, UI.S(1));
            g.TranslateTransform(r.X + d, r.Y + d);
            g.ScaleTransform(1 - 2 * d / r.Width, 1 - 2 * d / r.Height);
            g.TranslateTransform(-r.X, -r.Y);
            paint();
            g.Restore(s);
        }
    }

    sealed class Grip : IDisposable
    {
        readonly Control owner;
        readonly Func<Rectangle> track;
        readonly Func<int> most, seen, at;
        readonly Action<int> go;
        readonly Tween wide;
        bool over;
        int hold = -1;
        public bool Slim;

        public Grip(Control owner, Func<Rectangle> track, Func<int> most, Func<int> seen, Func<int> at, Action<int> go)
        {
            this.owner = owner;
            this.track = track;
            this.most = most;
            this.seen = seen;
            this.at = at;
            this.go = go;
            wide = new Tween(owner, 0, delegate { owner.Invalidate(Rectangle.Inflate(track(), 2, 2)); });
        }

        public bool Held { get { return hold >= 0; } }

        Rectangle Thumb()
        {
            Rectangle t = track();
            int m = most(), len;
            if (m <= 0 || t.Height < UI.S(24)) return Rectangle.Empty;
            len = Math.Min(t.Height, Math.Max(UI.S(28), (int)((long)t.Height * seen() / Math.Max(1, seen() + m))));
            return new Rectangle(t.X, t.Y + (int)((long)(t.Height - len) * Math.Max(0, Math.Min(m, at())) / m), t.Width, len);
        }

        void Pull(int y)
        {
            Rectangle t = track(), b = Thumb();
            int room = Math.Max(1, t.Height - b.Height), m = most();
            go(Math.Max(0, Math.Min(m, (int)Math.Round((double)(y - hold - t.Y) * m / room))));
            owner.Invalidate();
        }

        public bool Down(MouseEventArgs e)
        {
            Rectangle b = Thumb();
            if (e.Button != MouseButtons.Left || b.IsEmpty || !track().Contains(e.Location)) return false;
            hold = b.Contains(e.Location) ? e.Y - b.Y : b.Height / 2;
            owner.Capture = true;
            Pull(e.Y);
            return true;
        }

        public bool Move(MouseEventArgs e)
        {
            if (Held)
            {
                if ((e.Button & MouseButtons.Left) == 0) { Up(); return false; }
                Pull(e.Y);
                return true;
            }
            bool on = !Thumb().IsEmpty && track().Contains(e.Location);
            if (on != over) { over = on; wide.To(on ? 1 : 0, 120); }
            return on;
        }

        public bool Up()
        {
            if (!Held) return false;
            hold = -1;
            over = track().Contains(owner.PointToClient(Control.MousePosition));
            wide.To(over ? 1 : 0, 120);
            owner.Invalidate();
            return true;
        }

        public void Leave() { if (!Held && over) { over = false; wide.To(0, 120); } }

        public void Paint(Graphics g, Theme th, bool show)
        {
            Rectangle b = Thumb();
            if (b.IsEmpty || !show && !Held && wide.Value < 0.01f) return;
            int w = UI.S(Slim ? 3 : 4) + (int)Math.Round(UI.S(3) * wide.Value);
            Glyphs.FillRound(g, Theme.Blend(th.Thumb, th.ThumbHover, Held ? 1 : wide.Value), new Rectangle(b.Right - UI.S(Slim ? 2 : 3) - w, b.Y, w, b.Height), w / 2);
        }

        public void Dispose() { wide.Dispose(); }
    }

    static class Backdrop
    {
        const int Reach = 320;

        public static Color At(Theme th, int y)
        {
            if (th.HighContrast || th.Lit == th.Back) return th.Back;
            double t = Math.Max(0, Math.Min(1, y / (double)UI.S(Reach))), turn = Turns[y & 3];
            t = t * (2 - t);
            return Color.FromArgb(Step(th.Lit.R, th.Back.R, t, turn), Step(th.Lit.G, th.Back.G, t, turn), Step(th.Lit.B, th.Back.B, t, turn));
        }

        static readonly double[] Turns = { 0.125, 0.625, 0.375, 0.875 };

        static int Step(int a, int b, double t, double turn) { return (int)Math.Floor(a + (b - a) * t + turn); }

        public static void Paint(Graphics g, Theme th, Rectangle r, int top)
        {
            int y = r.Y, end = r.Bottom;
            while (y < end)
            {
                Color c = At(th, top + y);
                int n = y + 1;
                while (n < end && At(th, top + n) == c) n++;
                using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r.X, y, r.Width, n - y);
                y = n;
            }
        }

        public static void Behind(Graphics g, Control c, Theme th)
        {
            int top = c.Top;
            Control p = c.Parent;
            while (p != null && !(p is AppShell) && !(p is Form)) { top += p.Top; p = p.Parent; }
            AppShell s = p as AppShell;
            if (s == null || c.Parent is Sidebar) { g.Clear(c.Parent != null ? c.Parent.BackColor : th.Back); return; }
            Paint(g, th, c.ClientRectangle, top);
        }
    }

    static class Relief
    {
        struct Fall { public double Dy, Blur, Spread, Alpha; public Fall(double dy, double blur, double spread, double alpha) { Dy = dy; Blur = blur; Spread = spread; Alpha = alpha; } }

        static readonly Fall[] BoxDark = { new Fall(1, 2, 0, 0.3), new Fall(8, 18, -6, 0.35), new Fall(26, 50, -20, 0.6) };
        static readonly Fall[] BoxLight = { new Fall(1, 2, 0, 0.05), new Fall(8, 18, -6, 0.09), new Fall(24, 44, -20, 0.16) };
        static readonly Fall[] CardDark = { new Fall(1, 2, 0, 0.2), new Fall(20, 44, -24, 0.7) };
        static readonly Fall[] CardLight = { new Fall(1, 2, 0, 0.05), new Fall(18, 40, -22, 0.2) };
        static readonly Fall[] SaidDark = { new Fall(8, 18, -12, 0.6) };
        static readonly Fall[] SaidLight = { new Fall(6, 14, -10, 0.14) };
        static readonly Fall[] SmallDark = { new Fall(1, 2, 0, 0.4) };
        static readonly Fall[] SmallLight = { new Fall(1, 2, 0, 0.18) };

        static readonly Fall[] PopDark = { new Fall(2, 6, 0, 0.3), new Fall(18, 40, -14, 0.65) };
        static readonly Fall[] PopLight = { new Fall(2, 6, 0, 0.06), new Fall(16, 36, -14, 0.22) };

        static readonly Fall[] WindowDark = { new Fall(-4, 22, 0, 0.31), new Fall(30, 40, 0, 0.52) };
        static readonly Fall[] WindowLight = { new Fall(-4, 22, 0, 0.125), new Fall(30, 40, 0, 0.26) };

        public const int Box = 0, Card = 1, Said = 2, Small = 3, Pop = 4, Window = 5;

        sealed class Core { public int W, H; public int[] Px; }

        static readonly Dictionary<string, Core> cores = new Dictionary<string, Core>();
        static readonly Dictionary<string, Bitmap> made = new Dictionary<string, Bitmap>();
        static readonly Queue<string> order = new Queue<string>();

        static Fall[] Falls(int kind, bool dark)
        {
            switch (kind)
            {
                case Box: return dark ? BoxDark : BoxLight;
                case Card: return dark ? CardDark : CardLight;
                case Said: return dark ? SaidDark : SaidLight;
                case Pop: return dark ? PopDark : PopLight;
                case Window: return dark ? WindowDark : WindowLight;
                default: return dark ? SmallDark : SmallLight;
            }
        }

        public static int Reach(int kind)
        {
            double most = 0;
            foreach (Fall f in Falls(kind, true)) most = Math.Max(most, Math.Abs(f.Dy) + f.Blur + f.Spread);
            return (int)Math.Ceiling(most * UI.Scale) + 2;
        }

        public static void Shadow(Graphics g, Rectangle card, int radius, Theme th, int kind)
        {
            if (th.HighContrast || card.Width < 4 || card.Height < 4 || card.Width > 4000 || card.Height > 3000) return;
            int pad = Reach(kind);
            RectangleF clip = g.VisibleClipBounds;
            if (!clip.IntersectsWith(Rectangle.Inflate(card, pad, pad))) return;
            string key = card.Width + "x" + card.Height + "r" + radius + "k" + kind + (th.Dark ? "d" : "l");
            Bitmap b;
            if (!made.TryGetValue(key, out b))
            {
                while (order.Count > 24) { string old = order.Dequeue(); made[old].Dispose(); made.Remove(old); }
                made[key] = b = Whole(card.Width, card.Height, radius, pad, kind, th.Dark);
                order.Enqueue(key);
            }
            g.DrawImageUnscaled(b, card.X - pad, card.Y - pad);
        }

        static Bitmap Whole(int w, int h, int radius, int pad, int kind, bool dark)
        {
            int cap = 2 * (radius + pad + (kind == Window ? UI.S(44) : 0)) + 3, sw = Math.Min(w, cap), sh = Math.Min(h, cap);
            string key = sw + "x" + sh + "r" + radius + "k" + kind + dark;
            Core c;
            if (!cores.TryGetValue(key, out c)) { if (cores.Count > 40) cores.Clear(); cores[key] = c = Cast(sw, sh, radius, pad, Falls(kind, dark)); }
            int W = w + 2 * pad, H = h + 2 * pad, mx = c.W / 2, my = c.H / 2;
            Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            BitmapData data = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            int[] line = new int[W];
            int was = -1;
            for (int y = 0; y < H; y++)
            {
                int from = y < my ? y : y >= H - (c.H - my) ? c.H - (H - y) : my;
                if (from != was)
                {
                    was = from;
                    int o = from * c.W, right = c.W - mx;
                    Array.Copy(c.Px, o, line, 0, mx);
                    int fill = c.Px[o + mx];
                    for (int x = mx; x < W - right; x++) line[x] = fill;
                    Array.Copy(c.Px, o + mx, line, W - right, right);
                }
                Marshal.Copy(line, 0, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), W);
            }
            b.UnlockBits(data);
            return b;
        }

        static Core Cast(int w, int h, int radius, int pad, Fall[] falls)
        {
            int W = w + 2 * pad, H = h + 2 * pad;
            float[] sum = new float[W * H], tmp = new float[W * H], one = new float[W * H];
            double s = UI.Scale;
            foreach (Fall f in falls)
            {
                double x0 = pad - f.Spread * s, y0 = pad + (f.Dy - f.Spread) * s, x1 = pad + w + f.Spread * s, y1 = pad + h + (f.Dy + f.Spread) * s, r = Math.Max(0, radius + f.Spread * s);
                r = Math.Min(r, Math.Min(x1 - x0, y1 - y0) / 2);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        double px = x + 0.5, py = y + 0.5;
                        double qx = Math.Max(Math.Max(x0 + r - px, px - (x1 - r)), 0), qy = Math.Max(Math.Max(y0 + r - py, py - (y1 - r)), 0);
                        double d = qx > 0 && qy > 0 ? Math.Sqrt(qx * qx + qy * qy) - r : Math.Max(Math.Max(x0 - px, px - x1), Math.Max(y0 - py, py - y1));
                        one[y * W + x] = (float)Math.Max(0, Math.Min(1, 0.5 - d));
                    }
                int box = Math.Max(0, (int)Math.Round(f.Blur * s / 2 * 0.94));
                for (int pass = 0; pass < 3; pass++) { Blur(one, tmp, W, H, box); }
                for (int i = 0; i < sum.Length; i++) { float a = one[i] * (float)f.Alpha; sum[i] = sum[i] + a * (1 - sum[i]); }
            }
            Core c = new Core { W = W, H = H, Px = new int[W * H] };
            for (int i = 0; i < sum.Length; i++) c.Px[i] = (sum[i] < 0.002f ? 0 : Math.Min(255, (int)Math.Round(255 * sum[i]))) << 24;
            return c;
        }

        static void Blur(float[] a, float[] t, int w, int h, int r)
        {
            if (r <= 0) return;
            float k = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                float run = 0;
                int o = y * w;
                for (int x = 0; x <= r && x < w; x++) run += a[o + x];
                for (int x = 0; x < w; x++)
                {
                    t[o + x] = run * k;
                    if (x + r + 1 < w) run += a[o + x + r + 1];
                    if (x - r >= 0) run -= a[o + x - r];
                }
            }
            for (int x = 0; x < w; x++)
            {
                float run = 0;
                for (int y = 0; y <= r && y < h; y++) run += t[y * w + x];
                for (int y = 0; y < h; y++)
                {
                    a[y * w + x] = run * k;
                    if (y + r + 1 < h) run += t[(y + r + 1) * w + x];
                    if (y - r >= 0) run -= t[(y - r) * w + x];
                }
            }
        }

        public static Color Rim(Theme th) { return th.HighContrast ? th.Border : Color.FromArgb(th.Dark ? 22 : 26, th.Dark ? Color.White : Color.Black); }

        public static void Picture(Graphics g, Image pic, Rectangle r, float radius, Color rim)
        {
            SmoothingMode sm = g.SmoothingMode;
            PixelOffsetMode pm = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (GraphicsPath p = Shape(r, radius, radius, radius, radius))
            using (TextureBrush b = new TextureBrush(pic, WrapMode.Clamp))
            {
                b.TranslateTransform(r.X, r.Y);
                g.FillPath(b, p);
            }
            g.SmoothingMode = sm;
            g.PixelOffsetMode = pm;
            if (!rim.IsEmpty) Fill(g, r, radius, Color.Transparent, Color.Transparent, rim, Color.Empty);
        }

        public static GraphicsPath Shape(RectangleF r, float tl, float tr, float br, float bl)
        {
            GraphicsPath p = new GraphicsPath();
            Corner(p, r.X, r.Y, tl, 180);
            Corner(p, r.Right, r.Y, tr, 270);
            Corner(p, r.Right, r.Bottom, br, 0);
            Corner(p, r.X, r.Bottom, bl, 90);
            p.CloseFigure();
            return p;
        }

        static void Corner(GraphicsPath p, float x, float y, float r, float from)
        {
            if (r < 0.5f) { p.AddLine(x, y, x, y); return; }
            float d = r * 2;
            p.AddArc(from == 270 || from == 0 ? x - d : x, from == 0 || from == 90 ? y - d : y, d, d, from, 90);
        }

        public static void Fill(Graphics g, RectangleF r, float radius, Color top, Color bottom, Color edge, Color shine) { Fill(g, r, radius, radius, radius, radius, top, bottom, edge, shine); }

        public static void Fill(Graphics g, RectangleF r, float tl, float tr, float br, float bl, Color top, Color bottom, Color edge, Color shine)
        {
            if (r.Width < 2 || r.Height < 2) return;
            SmoothingMode sm = g.SmoothingMode;
            PixelOffsetMode pm = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            float line = Math.Max(1f, (float)Math.Round(UI.Scale));
            using (GraphicsPath p = Shape(r, tl, tr, br, bl))
            {
                if (top == bottom) using (SolidBrush b = new SolidBrush(top)) g.FillPath(b, p);
                else
                    using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), top, bottom, 90f))
                    {
                        b.WrapMode = WrapMode.TileFlipXY;
                        if (r.Height > UI.S(44))
                        {
                            ColorBlend k = new ColorBlend(3);
                            k.Colors = new[] { top, bottom, bottom };
                            k.Positions = new[] { 0f, Math.Min(0.9f, UI.S(14) / r.Height), 1f };
                            b.InterpolationColors = k;
                        }
                        g.FillPath(b, p);
                    }
            }
            if (!shine.IsEmpty)
            {
                RectangleF i = RectangleF.Inflate(r, -line / 2, -line / 2);
                if (!edge.IsEmpty) i = RectangleF.Inflate(i, -line, -line);
                float span = Math.Max(4f, Math.Max(tl, tr) * 0.9f);
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, i.Y - 1, r.Width, span + 1), shine, Color.FromArgb(0, shine), 90f))
                using (Pen pen = new Pen(b, line))
                using (GraphicsPath p = Shape(i, tl - line, tr - line, br - line, bl - line))
                {
                    GraphicsState st = g.Save();
                    g.SetClip(new RectangleF(r.X, r.Y, r.Width, span), CombineMode.Intersect);
                    g.DrawPath(pen, p);
                    g.Restore(st);
                }
            }
            if (!edge.IsEmpty)
            {
                RectangleF i = RectangleF.Inflate(r, -line / 2, -line / 2);
                using (Pen pen = new Pen(edge, line))
                using (GraphicsPath p = Shape(i, Math.Max(0, tl - line / 2), Math.Max(0, tr - line / 2), Math.Max(0, br - line / 2), Math.Max(0, bl - line / 2)))
                    g.DrawPath(pen, p);
            }
            g.SmoothingMode = sm;
            g.PixelOffsetMode = pm;
        }

        public static int High { get { return UI.S(36); } }
        public static int Round { get { return UI.S(10); } }

        static double Light(Color c)
        {
            double[] v = { c.R / 255.0, c.G / 255.0, c.B / 255.0 };
            for (int i = 0; i < 3; i++) v[i] = v[i] <= 0.04045 ? v[i] / 12.92 : Math.Pow((v[i] + 0.055) / 1.055, 2.4);
            return 0.2126 * v[0] + 0.7152 * v[1] + 0.0722 * v[2];
        }

        static Color loudOf, loudOn, loud;

        public static Color Loud(Color c, Color on)
        {
            if (c == loudOf && on == loudOn) return loud;
            Color to = Light(on) > 0.4 ? Color.Black : Color.White, now = c;
            for (int i = 1; i <= 30; i++)
            {
                double a = Light(now) + 0.05, b = Light(on) + 0.05;
                if (Math.Max(a, b) / Math.Min(a, b) >= 4.6) break;
                now = Theme.Blend(c, to, i * 0.02);
            }
            loudOf = c;
            loudOn = on;
            return loud = now;
        }

        public static Color Lift(Color c, double by)
        {
            int most = Math.Max(Math.Max(1, (int)c.R), Math.Max((int)c.G, (int)c.B));
            double m = Math.Min(1 + by, 255.0 / most);
            return Theme.Blend(Color.FromArgb((int)Math.Round(c.R * m), (int)Math.Round(c.G * m), (int)Math.Round(c.B * m)), Color.White, 1 + by - m);
        }

        public static Color Strong(Color c, Theme th, double hot, double down)
        {
            return th.HighContrast ? c : Theme.Blend(Lift(Loud(c, th.OnAccent), 0.12 * hot), Color.Black, 0.16 * down);
        }

        public static Color Quiet(Theme th, double hot, double down)
        {
            Color c = Theme.Blend(th.Ctl, th.CtlHover, hot);
            return th.HighContrast ? c : Theme.Blend(c, Color.Black, (th.Dark ? 0.22 : 0.05) * down);
        }

        public static void Disc(Graphics g, Rectangle r, Color c, Theme th, double hot, bool flat, double down)
        {
            Color k = th.HighContrast ? c : flat ? Theme.Blend(c, th.Back, 0.08 * hot + 0.1 * down) : Strong(c, th, hot, down);
            Glows.Shrink(g, r, (float)down, delegate { Fill(g, r, r.Height / 2f, k, k, Color.Empty, Color.Empty); });
        }

        public static void Button(Graphics g, Rectangle r, int radius, Color c, Theme th, double hot, double down)
        {
            Color k = Strong(c, th, hot, down);
            Glows.Shrink(g, r, (float)down, delegate { Fill(g, r, radius, k, k, Color.Empty, Color.Empty); });
        }

        public static void Fade(Graphics g, Rectangle r, Theme th, int top, bool fromTop, double strength)
        {
            if (strength <= 0.01 || r.Width <= 0 || r.Height <= 0) return;
            strength = Math.Min(1, strength);
            for (int i = 0; i < r.Height; i++)
            {
                double t = (i + 0.5) / r.Height;
                if (fromTop) t = 1 - t;
                double a = strength * t * t * (3 - 2 * t);
                int v = (int)Math.Round(255 * a);
                if (v <= 0) continue;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(v, Backdrop.At(th, top + r.Y + i)))) g.FillRectangle(b, r.X, r.Y + i, r.Width, 1);
            }
        }
    }
}
