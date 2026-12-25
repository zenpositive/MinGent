using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace MinGent
{
    sealed class SoundView : Control
    {
        public const int Off = 0, Listening = 1, Working = 2, Speaking = 3, Deaf = 4;

        public Func<double> Heard, Told;
        public event Action FaceClicked;

        const int Slot = 8, Kept = 1024;
        readonly float[] past = new float[Kept];
        long slot = -1;
        float mine, its, speaks, works, hears, filled;
        double last, born = -1, due = -1, blink, blinked, spoke, felt = -10000, noise;
        int mode, mouth;
        Mood feel = Mood.Open;
        bool talk, over;
        Motion run;
        Theme th = Theme.Light(Color.SteelBlue);
        readonly Dictionary<int, Bitmap> faces = new Dictionary<int, Bitmap>();
        readonly Random dice = new Random();

        public SoundView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Graphic;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { Rest(); Forget(); }
            base.Dispose(disposing);
        }

        void Forget() { foreach (Bitmap b in faces.Values) b.Dispose(); faces.Clear(); }

        public void SetTheme(Theme t) { th = t; Forget(); Invalidate(); }

        public bool Talk { get { return talk; } set { if (talk == value) return; talk = value; Forget(); Invalidate(); } }

        public int Mode
        {
            get { return mode; }
            set
            {
                if (mode == value) return;
                bool was = mode != Off;
                mode = value;
                if (mode == Off) { Rest(); born = -1; return; }
                if (was) return;
                Array.Clear(past, 0, Kept);
                mine = its = speaks = works = filled = 0;
                hears = 1;
                due = -1;
                last = Motion.Now;
                slot = (long)(last / Slot);
                blink = last + 1800;
                noise = last;
                born = -1;
            }
        }

        public void React(Mood m)
        {
            if (m == Mood.Open) return;
            feel = m;
            felt = Motion.Now;
            noise = felt;
        }

        public double Due { get { return due; } set { due = value; } }

        public void Begin() { Begin(0); }

        public void Begin(double age)
        {
            if (mode == Off) return;
            if (born < 0) born = Motion.Now - age;
            Wake();
        }

        public Bitmap Portrait(out Rectangle at)
        {
            at = Face;
            Rectangle r = at;
            return Stage.Clear(r.Width, r.Height, delegate(Graphics q) { Cat.Draw(q, new Rectangle(0, 0, r.Width, r.Height), th, Mood.Open); });
        }

        void Wake()
        {
            if (run != null || mode == Off || !IsHandleCreated || !Visible) return;
            last = Motion.Now;
            run = Motion.Allowed(this) ? Motion.Run(this, int.MaxValue, Curve.Flat, delegate { Step(); }, delegate { run = null; }) : null;
            if (run == null) Invalidate();
        }

        void Rest() { if (run != null) { run.Stop(); run = null; } }

        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible && born >= 0) Wake(); else if (!Visible) Rest(); }

        static float Follow(float v, float to, double dt, double up, double down) { return (float)(v + (to - v) * (1 - Math.Exp(-dt / (to > v ? up : down)))); }

        public void Step()
        {
            double now = Motion.Now, dt = Math.Max(0, Math.Min(100, now - last));
            last = now;
            float a = mode == Listening && Heard != null ? (float)Math.Max(0, Math.Min(1, Heard())) : 0, b = mode == Speaking && Told != null ? (float)Math.Max(0, Math.Min(1, Told())) : 0;
            mine = Follow(mine, a, dt, 28, 150);
            its = Follow(its, b, dt, 28, 120);
            speaks = Follow(speaks, mode == Speaking ? 1 : 0, dt, 110, 160);
            works = Follow(works, mode == Working ? 1 : 0, dt, 220, 120);
            hears = Follow(hears, mode == Deaf ? 0 : 1, dt, 120, 120);
            filled = due < 0 ? Follow(filled, 0, dt, 60, 60) : Follow(filled, (float)due, dt, 90, 60);
            long to = (long)(now / Slot);
            if (to - slot > Kept) slot = to - Kept;
            while (slot < to) { slot++; past[slot & Kept - 1] = mine * Grain(slot * (double)Slot / 46); }
            if (mine > 0.12f || mode != Listening) noise = now;
            if (now > blink) { blinked = now + 120; blink = now + 2600 + dice.Next(3600); }
            int open = its > 0.4f ? 2 : its > 0.13f ? 1 : 0;
            if (open != mouth && now - spoke > 60) { mouth = open; spoke = now; }
            Invalidate();
        }

        static float Hash(long n)
        {
            unchecked
            {
                uint x = (uint)n * 2654435761u;
                x ^= x >> 15; x *= 2246822519u; x ^= x >> 13;
                return (x & 0xFFFF) / 65535f;
            }
        }

        static float Grain(double x)
        {
            long i = (long)Math.Floor(x);
            float f = (float)(x - i);
            f = f * f * (3 - 2 * f);
            return 0.34f + 0.66f * (Hash(i) * (1 - f) + Hash(i + 1) * f);
        }

        float Past(double ago)
        {
            double x = last / Slot - ago / Slot;
            long i = (long)Math.Floor(x);
            if (i >= slot) return past[slot & Kept - 1];
            if (i < slot - Kept + 2) return 0;
            float f = (float)(x - i);
            return past[i & Kept - 1] * (1 - f) + past[i + 1 & Kept - 1] * f;
        }

        static float Smooth(float a, float b, float x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }

        int Unit { get { return Math.Max(1, UI.S(3)); } }
        int Pitch { get { return Unit + Math.Max(2, UI.S(4)); } }

        Rectangle Face
        {
            get
            {
                int u = Unit, s = 32 * u;
                return new Rectangle((Width - s) / 2, Height / 2 - (int)Math.Round(16.5 * u), s, s);
            }
        }

        protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics); }

        public void Draw(Graphics g)
        {
            g.Clear(th.InputBack);
            if (mode == Off || born < 0 || Width < UI.S(20)) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (talk) DrawTalk(g); else DrawLine(g);
        }

        double Age { get { return Native.Animations ? last - born : 100000; } }

        Color Rested { get { return Theme.Blend(th.InputBack, th.Fore, th.Dark ? 0.26 : 0.24); } }
        Color You { get { return th.HighContrast ? th.Fore : Theme.Blend(th.InputBack, th.Fore, 0.94); } }
        Color Its { get { return th.HighContrast ? th.Accent : th.Dark ? Theme.Blend(th.Accent, Color.White, 0.14) : th.Accent; } }

        void Bar(Graphics g, SolidBrush b, int x, float mid, float h, Color c)
        {
            int w = Unit;
            if (h < w) h = w;
            float y = mid - h / 2f, r = w;
            b.Color = c;
            if (h - w < 0.35f) { g.FillEllipse(b, x, mid - w / 2f, w, w); return; }
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddArc(x, y, r, r, 180, 180);
                p.AddArc(x, y + h - r, r, r, 0, 180);
                p.CloseFigure();
                g.FillPath(b, p);
            }
        }

        void DrawLine(Graphics g)
        {
            int pitch = Pitch, n = Math.Max(1, (Width + pitch - Unit) / pitch);
            float mid = Height / 2f, tall = Height - UI.S(4);
            double age = Age;
            Color rest = Rested, you = You;
            using (SolidBrush b = new SolidBrush(rest))
                for (int i = 0; i < n; i++)
                {
                    float born = (float)Curve.Out(Math.Max(0, Math.Min(1, (age - i * 7) / 260)));
                    if (born <= 0.01f) continue;
                    float end = 1 - Smooth(0.62f, 1f, i / (float)Math.Max(1, n - 1)), v = Past(i * 38.0);
                    float h = Unit + (tall - Unit) * (float)Math.Pow(v, 0.85) * (0.45f + 0.55f * end), wave = Glint(i, n, age);
                    Color c = Theme.Blend(rest, you, Math.Min(1, v * 3.2f));
                    if (works > 0.01f) { h += UI.S(6) * works * wave; c = Theme.Blend(c, you, 0.55 * works * wave); }
                    Bar(g, b, Width - Unit - i * pitch, mid, h * born, Theme.Blend(th.InputBack, c, born * (0.12f + 0.88f * end)));
                }
        }

        static float Glint(int i, int n, double age)
        {
            double p = age / 1150 % 1.25 * (n + 6) - 3, d = (i - p) / 2.6;
            return (float)Math.Exp(-d * d);
        }

        void DrawTalk(Graphics g)
        {
            Rectangle face = Face;
            int u = Unit, pitch = Pitch, room = (Width - 32 * u) / 2 - UI.S(10), n = Math.Max(0, room / pitch);
            float mid = Height / 2f, tall = Math.Min(Height - UI.S(28), 22 * u);
            double age = Age, now = last;
            Color rest = Rested, you = You, its = Its;
            float loud = Math.Max(mine, 0), said = this.its;
            using (SolidBrush b = new SolidBrush(rest))
                for (int i = 0; i < n; i++)
                {
                    float born = (float)Curve.Out(Math.Max(0, Math.Min(1, (age - 130 - i * 11) / 300)));
                    if (born <= 0.01f) continue;
                    float x = i / (float)Math.Max(1, n - 1), shape = (0.72f + 0.28f * Math.Min(1, i / 3f)) * (float)Math.Pow(1 - x, 1.15), end = 1 - Smooth(0.7f, 1f, x);
                    float into = loud * Grain((i + now / 52) / 1.7), outof = said * Grain((i - now / 46) / 1.7 + 4000);
                    float v = Math.Max(into * (1 - speaks), outof * speaks) * shape;
                    float h = u + (tall - u) * (float)Math.Pow(v, 0.8), wave = Glint(i, n, age), hint = Glint(n - 1 - i, n, age * 0.42);
                    Color c = Theme.Blend(rest, speaks > 0.5f ? its : you, Math.Min(1, v * 3.4f + 0.1f * speaks));
                    if (mode == Listening && filled < 0.01f) c = Theme.Blend(c, you, 0.3 * hint * (1 - Math.Min(1, loud * 4)));
                    if (works > 0.01f) { h += UI.S(7) * works * wave * (1 - 0.5f * x); c = Theme.Blend(c, you, 0.6 * works * wave); }
                    if (filled > 0.01f)
                    {
                        float lit = Smooth(0, 0.08f, filled * 1.08f - (1 - x));
                        h += UI.S(3) * lit;
                        c = Theme.Blend(c, its, lit);
                    }
                    c = Theme.Blend(th.InputBack, c, born * (0.1f + 0.9f * end) * (0.45f + 0.55f * hears));
                    int off = 16 * u + UI.S(8) + i * pitch, cx = Width / 2;
                    Bar(g, b, cx + off, mid, h * born, c);
                    Bar(g, b, cx - off - u, mid, h * born, c);
                }
            DrawFace(g, face, age, now);
        }

        Pose Look(double age, double now)
        {
            bool shut = now < blinked;
            if (mode == Speaking) return new Pose(ReadAloud.Feeling) { Mouth = mouth, Shut = shut };
            if (now - felt < 2200) return new Pose(feel) { Shut = shut };
            if (mode == Working)
            {
                int beat = (int)(age / 700) % 9;
                return beat == 4 || beat == 5 ? new Pose(Mood.Tongue, 1) { Shut = shut } : new Pose(Mood.Open, beat < 4 ? -Math.Min(2, beat) : beat == 8 ? 0 : 2) { Shut = shut };
            }
            if (filled > 0.5f) return new Pose(Mood.Smug) { Shut = shut };
            if (mine > 0.2f) return new Pose(Mood.Curious) { Shut = shut };
            double quiet = now - noise;
            if (quiet > 60000) return new Pose(Mood.Asleep) { Beat = (int)(now / 700) % 4 };
            return new Pose(quiet > 25000 ? Mood.Bored : Mood.Open) { Shut = shut, Twitch = (int)(now / 170) % 61 == 0 };
        }

        void DrawFace(Graphics g, Rectangle r, double age, double now)
        {
            Pose p = Look(age, now);
            Bitmap b;
            if (!faces.TryGetValue(p.Key, out b)) faces[p.Key] = b = Stage.Clear(r.Width, r.Height, delegate(Graphics q) { Cat.Draw(q, new Rectangle(0, 0, r.Width, r.Height), th, p); });
            double t = Math.Max(0, Math.Min(1, age / 300));
            if (t >= 1) { g.DrawImageUnscaled(b, r.X, r.Y); return; }
            float k = (float)(0.62 + 0.38 * Curve.Out(t));
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix33 = (float)Math.Min(1, t * 2.2);
                ia.SetColorMatrix(cm);
                float cx = r.X + r.Width / 2f, cy = r.Y + 16.5f * Unit, w = r.Width * k, h = r.Height * k;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                PointF at = new PointF(cx - w / 2, cy - 16.5f * Unit * k);
                g.DrawImage(b, new[] { at, new PointF(at.X + w, at.Y), new PointF(at.X, at.Y + h) }, new RectangleF(0, 0, b.Width, b.Height), GraphicsUnit.Pixel, ia);
            }
        }

        bool OnFace(Point p) { return talk && Rectangle.Inflate(Face, -2 * Unit, 0).Contains(p); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool on = mode == Speaking && OnFace(e.Location);
            if (on == over) return;
            over = on;
            Cursor = on ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && OnFace(e.Location) && FaceClicked != null) FaceClicked();
        }
    }
}
