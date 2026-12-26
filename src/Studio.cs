using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    sealed class StudioProblem : Exception { public StudioProblem(string text) : base(text) { } }

    sealed class Studio : IDisposable
    {
        public const string All = "crop, resize, fit, cover, scale, enlarge, straighten, upright, corners, rotate, flip, trim, pad, canvas, round, headshot, auto, levels, exposure, contrast, highlights, shadows, whites, blacks, clarity, texture, dehaze, temperature, tint, whitebalance, vibrance, saturation, red|orange|yellow|green|aqua|blue|purple|magenta hue|saturation|light, grayscale, recolor, match, vignette, grain, denoise, sharpen, blur, on AREA: ..., cutout, background, onto, frame, shadow, remove, clean, scan, arrow, box, number, note, highlight, spotlight, zoom, hide, stage, line, text, rect, paste, opacity, transparent, brightness";

        Bitmap bm;
        Photo px, ground;
        readonly Func<string, string> open;
        readonly Action<string> say;
        readonly CancelToken ct;
        readonly Dictionary<string, float[]> areas = new Dictionary<string, float[]>();
        List<double[]> faces;
        Photo whole;
        float[] wholeAlpha;
        Develop pending;
        bool touched;

        public readonly List<string> Told = new List<string>();
        public readonly List<double[]> Look = new List<double[]>();
        public bool Drew, Styled, Retouched;
        public int Hidden;

        public Studio(Picture p, Func<string, string> open, Action<string> say, CancelToken ct)
        {
            bm = p.Bitmap;
            this.open = open;
            this.say = say;
            this.ct = ct;
        }

        public void Dispose() { px = ground = whole = null; areas.Clear(); }

        public int W { get { return px != null ? px.W : bm != null ? bm.Width : hand.Width; } }
        public int H { get { return px != null ? px.H : bm != null ? bm.Height : hand.Height; } }
        Picture hand;

        void Commit()
        {
            if (pending == null) return;
            Develop d = pending;
            pending = null;
            px = d.Run(px);
        }

        Photo bare;
        string[] shade;
        bool quieted;

        Photo Px
        {
            get
            {
                if (px == null)
                {
                    if ((long)bm.Width * bm.Height > 60000000L) throw new StudioProblem("this picture has " + Math.Round(bm.Width * (double)bm.Height / 1e6) + " megapixels, more than there is room to work on; make it smaller first (fit 6000 6000)");
                    px = Photo.From(bm);
                }
                Commit();
                return px;
            }
        }

        Bitmap Bm
        {
            get
            {
                Flat();
                Commit();
                if (px != null) { Bitmap b = px.Bitmap(touched); b.SetResolution(96, 96); Give(b); }
                return bm;
            }
        }

        void Give(Bitmap b)
        {
            if (b != bm) { bm.Dispose(); bm = b; }
            px = null;
            touched = false;
        }

        void Give(Photo p) { px = p; touched = true; }

        void Moved() { areas.Clear(); faces = null; whole = null; wholeAlpha = null; round = null; }

        sealed class Scene
        {
            public Photo P;
            public Bitmap B;
            public Photo Whole { get { if (P == null) { P = Photo.From(B); B.Dispose(); B = null; } return P; } }
        }

        Scene round, next;
        Point inside, nextAt;

        void Around(int x, int y, int w, int h)
        {
            next = round;
            nextAt = new Point(inside.X + x, inside.Y + y);
            if (next != null) return;
            Rectangle wide = Rectangle.Intersect(new Rectangle(x - w * 35 / 100, y - h * 35 / 100, w + w * 70 / 100, h + h * 70 / 100), new Rectangle(0, 0, W, H));
            if (wide.Width * (long)wide.Height < (long)w * h * 103 / 100 || px != null && px.A != null) return;
            next = px != null ? new Scene { P = Px.Part(wide.X, wide.Y, wide.Width, wide.Height) } : new Scene { B = bm.Clone(wide, PixelFormat.Format32bppArgb) };
            nextAt = new Point(x - wide.X, y - wide.Y);
        }

        void Settled() { Moved(); round = next; inside = nextAt; next = null; }

        void Flat()
        {
            if (ground == null) return;
            Photo top = Px, g = ground;
            ground = null;
            Compose.Over(g, top, null);
            g.A = null;
            Give(g);
            Moved();
        }

        public Bitmap Finish() { return Bm; }

        static double Read(string s)
        {
            double v;
            s = s.Trim().TrimEnd(',', ';');
            if (s.EndsWith("px", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 2);
            if (s.EndsWith("%", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 1);
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw new StudioProblem("a number was expected instead of \"" + s + "\"");
            return v;
        }

        static double Read(string s, double whole) { double v = Read(s); return s.TrimEnd(',', ';').EndsWith("%", StringComparison.Ordinal) ? v * whole / 100 : v; }

        static bool Number(string s) { double v; return double.TryParse(s.Trim().TrimEnd(',', '%').Replace("px", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        double[] Place(string[] w, int at)
        {
            if (w.Length < at + 4) throw new StudioProblem("four values were expected: X Y WIDTH HEIGHT, in pixels or percent (like 20% 30% 15% 40%)");
            double x = Read(w[at], W), y = Read(w[at + 1], H), wide = Read(w[at + 2], W), high = Read(w[at + 3], H);
            if (wide < 0) { x += wide; wide = -wide; }
            if (high < 0) { y += high; high = -high; }
            if (x > W || y > H || x + wide < 0 || y + high < 0 || wide < 1 || high < 1) throw new StudioProblem("that place is outside the picture, which is " + W + "x" + H + " pixels");
            return new[] { x, y, wide, high };
        }

        double[] Percent(double[] r) { return new[] { r[0] * 100 / W, r[1] * 100 / H, r[2] * 100 / W, r[3] * 100 / H }; }

        static string P(double v) { return Math.Round(v).ToString(CultureInfo.InvariantCulture); }
        static string Spot(double[] b) { return P(b[0]) + "% " + P(b[1]) + "% " + P(b[2]) + "% " + P(b[3]) + "%"; }

        static string[] Words(string op)
        {
            List<string> l = new List<string>();
            foreach (Match m in Regex.Matches(op.Trim(), "\"[^\"]*\"|\\S+")) l.Add(m.Value.Length > 1 && m.Value[0] == '"' ? m.Value.Trim('"') : m.Value);
            return l.ToArray();
        }

        static string Rest(string op, int words)
        {
            string s = op.Trim();
            for (int i = 0; i < words; i++) { Match m = Regex.Match(s, "^(\"[^\"]*\"|\\S+)\\s*"); s = m.Success ? s.Substring(m.Length) : ""; }
            return s.Trim();
        }

        Photo Open(string name)
        {
            using (Picture q = Picture.Load(open(name))) return Photo.From(q.Bitmap);
        }

        static bool IsColour(string s) { if (string.IsNullOrEmpty(s)) return false; try { Picture.Paint(s); return true; } catch (Exception) { return false; } }

        static float[] Linear(string colour) { Color c = Picture.Paint(colour); return new[] { Photo.Of(c.R), Photo.Of(c.G), Photo.Of(c.B) }; }

        List<double[]> Faces()
        {
            if (faces != null) return faces;
            List<double[]> l = new List<double[]>();
            using (Bitmap b = Px.Within(1400).Bitmap(false)) foreach (double[] f in MinGent.Faces.In(b)) l.Add(new[] { f[0] * 100, f[1] * 100, f[2] * 100, f[3] * 100 });
            return faces = l;
        }

        float[] Subject(double[] box, double[] at, int only, bool tell, out List<double[]> pieces)
        {
            pieces = new List<double[]>();
            string key = "subject" + (box == null ? "" : " " + string.Join(" ", Array.ConvertAll(box, delegate(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }))) + (at == null ? "" : " at " + at[0].ToString("0.0", CultureInfo.InvariantCulture) + " " + at[1].ToString("0.0", CultureInfo.InvariantCulture)) + (only > 0 ? " no " + only : "");
            float[] a;
            if (areas.TryGetValue(key, out a)) return a;
            Photo p = Px;
            string err = Nets.Need(Nets.Subject, say, ct), why = null;
            float[] m = null;
            if (err == null)
            {
                if (say != null) say("Finding the subject");
                if (round != null && box == null)
                {
                    Photo all = round.Whole;
                    m = Areas.Coarse(all, null, out why);
                    if (m != null)
                    {
                        double[] there = at == null ? null : new[] { (at[0] * p.W / 100 + inside.X) * 100 / all.W, (at[1] * p.H / 100 + inside.Y) * 100 / all.H };
                        m = Areas.Clean(m, all.W, all.H, there, only, pieces);
                        a = Plane.Part(Matte.Alpha(all, m), all.W, all.H, inside.X, inside.Y, p.W, p.H);
                        double kept = 0;
                        foreach (float v in a) kept += v;
                        if (kept > a.Length * 0.004) { areas[key] = a; return a; }
                        pieces.Clear();
                        m = null;
                    }
                }
                if (m == null) m = Areas.Coarse(p, box, out why);
            }
            if (m == null && err != null)
            {
                Bitmap b = p.Bitmap(false);
                double[] q = box ?? new double[] { 6, 6, 88, 88 };
                double share;
                string bad = Cutout.Run(b, q[0] / 100, q[1] / 100, q[2] / 100, q[3] / 100, out share);
                if (bad != null) { b.Dispose(); throw new StudioProblem(bad + " (" + err + ", so only the simple way was tried)"); }
                a = Photo.From(b).A ?? new float[p.W * p.H];
                b.Dispose();
                areas[key] = a;
                return a;
            }
            if (m == null) throw new StudioProblem(why + (box == null ? "; give a box around it" : ""));
            m = Areas.Clean(m, p.W, p.H, at, only, pieces);
            a = Matte.Alpha(p, m);
            areas[key] = a;
            if (tell && pieces.Count > 1)
            {
                StringBuilder sb = new StringBuilder("Found " + pieces.Count + " things: ");
                for (int i = 0; i < pieces.Count; i++) sb.Append(i > 0 ? "; " : "").Append(i + 1).Append(" at ").Append(Spot(pieces[i]));
                Told.Add(sb + (only > 0 ? ". Took " + only + "." : at != null ? "." : ". All were taken; a number after the word takes only one, like cutout 1."));
            }
            return a;
        }

        float[] Area(string text)
        {
            string s = text.Trim().ToLowerInvariant();
            float[] a;
            if (areas.TryGetValue("area " + s, out a)) return a;
            Photo p = Px;
            Match within = Regex.Match(s, @"^(.*?)\s+(?:in|within)\s+(\S+\s+\S+\s+\S+\s+\S+)$");
            if (within.Success)
            {
                a = (float[])Area(within.Groups[1].Value).Clone();
                float[] b = Areas.Box(p.W, p.H, Percent(Place(Words(within.Groups[2].Value), 0)), false, 2);
                for (int i = 0; i < a.Length; i++) a[i] *= b[i];
                return areas["area " + s] = a;
            }
            string[] w = Words(s);
            List<double[]> none;
            if (w.Length == 0) throw new StudioProblem("say which area: subject, background, sky, faces, box, oval, top, bottom, left, right, light or dark");
            switch (w[0])
            {
                case "not": case "all": case "everything":
                    if (w[0] == "not" || w.Length > 2 && w[1] == "but") { a = (float[])Area(Rest(s, w[0] == "not" ? 1 : 2)).Clone(); for (int i = 0; i < a.Length; i++) a[i] = 1 - a[i]; break; }
                    a = new float[p.W * p.H];
                    for (int i = 0; i < a.Length; i++) a[i] = 1;
                    break;
                case "subject": case "person": case "people": case "product": case "foreground": case "object": case "animal":
                    if (p.A != null) a = p.A;
                    else if (w.Length >= 5) a = Subject(Percent(Place(w, 1)), null, 0, false, out none);
                    else if (w.Length >= 3) a = Subject(null, new[] { Read(w[1], W) * 100 / W, Read(w[2], H) * 100 / H }, 0, false, out none);
                    else a = Subject(null, null, w.Length > 1 ? (int)Read(w[1]) : 0, true, out none);
                    break;
                case "background": case "surroundings":
                    a = (float[])(p.A ?? Subject(null, null, 0, false, out none)).Clone();
                    for (int i = 0; i < a.Length; i++) a[i] = 1 - a[i];
                    break;
                case "sky":
                    a = Areas.Sky(p);
                    if (a == null) throw new StudioProblem("no sky was found that reaches the top of the picture; use top 40% or a box");
                    break;
                case "face": case "faces": case "skin":
                    if (Faces().Count == 0) throw new StudioProblem("no face was found; use oval X Y WIDTH HEIGHT around it");
                    a = Areas.Faces(p, Faces());
                    break;
                case "box": case "oval": case "circle":
                    a = Areas.Box(p.W, p.H, Percent(Place(w, 1)), w[0] != "box", w.Length > 5 ? Read(w[5]) : w[0] == "box" ? 3 : 14);
                    break;
                case "top": case "bottom": case "left": case "right":
                    a = Areas.Side(p.W, p.H, w[0], w.Length > 1 ? Read(w[1]) : 50);
                    break;
                case "light": case "highlights": case "bright": a = Areas.Tones(p, false); break;
                case "dark": case "shadows": a = Areas.Tones(p, true); break;
                default: throw new StudioProblem("unknown area \"" + w[0] + "\": use subject, background, sky, faces, box X Y W H, oval X Y W H, top N, bottom N, left N, right N, light, dark, not AREA, or AREA in X Y W H");
            }
            areas["area " + s] = a;
            return a;
        }

        void Cut(string[] w, bool tell)
        {
            Flat();
            List<double[]> pieces;
            double[] box = null, at = null;
            int only = 0;
            if (w.Length >= 5) box = Percent(Place(w, 1));
            else if (w.Length >= 3) at = new[] { Read(w[1], W) * 100 / W, Read(w[2], H) * 100 / H };
            else if (w.Length == 2 && Number(w[1])) only = (int)Read(w[1]);
            Photo p = Px;
            float[] a = Subject(box, at, only, tell, out pieces);
            double[] placed = Coming == null ? null : Compose.Bounds(Photo.Of(p.W, p.H, p.R, p.G, p.B, a));
            double[] inPhoto = placed == null ? null : Percent(new[] { placed[0], placed[1], placed[2] - placed[0], placed[3] - placed[1] });
            double times = placed == null ? 0 : Times(placed);
            if (times > 1.25 && Enlarge.Fits(p) && Nets.Need(Nets.Enlarge, say, ct) == null)
            {
                int mx = (int)((placed[2] - placed[0]) * 0.1) + 6, my = (int)((placed[3] - placed[1]) * 0.1) + 6, x0 = Math.Max(0, (int)placed[0] - mx), y0 = Math.Max(0, (int)placed[1] - my), x1 = Math.Min(p.W, (int)placed[2] + mx), y1 = Math.Min(p.H, (int)placed[3] + my);
                double k = Math.Min(times, 4);
                Photo near = p.Part(x0, y0, x1 - x0, y1 - y0), big = Enlarge.To(near, (int)Math.Round(near.W * k), (int)Math.Round(near.H * k), 0.15, say, ct);
                if (big == null) throw new StudioProblem("stopped");
                a = Matte.Alpha(big, Plane.Size(Plane.Part(a, p.W, p.H, x0, y0, x1 - x0, y1 - y0), near.W, near.H, big.W, big.H));
                p = big;
                Give(p);
                Moved();
                if (times > 2) Told.Add("It is small in the photo and was enlarged " + times.ToString("0.0", CultureInfo.InvariantCulture) + " times to fill the frame; a bigger photo of it would be sharper.");
            }
            whole = p.Copy();
            wholeAlpha = a;
            Photo q = p.Copy();
            Matte.Pure(q, a);
            if (p.A != null) { float[] b = new float[a.Length]; for (int i = 0; i < b.Length; i++) b[i] = a[i] * p.A[i]; a = b; }
            q.A = a;
            Give(q);
            double[] b0 = Compose.Bounds(q);
            if (b0 != null && tell && inPhoto != null && times > 1.25)
            {
                Told.Add("The cut-out filled " + Spot(inPhoto) + " of the photo.");
                Look.Add(Percent(new[] { b0[0], b0[1], b0[2] - b0[0], b0[3] - b0[1] }));
            }
            else if (b0 != null && tell)
            {
                List<string> cut = new List<string>();
                if (b0[3] >= q.H - 1 - q.H / 200) cut.Add("bottom");
                if (b0[1] <= 1 + q.H / 200) cut.Add("top");
                if (b0[0] <= 1 + q.W / 200) cut.Add("left");
                if (b0[2] >= q.W - 1 - q.W / 200) cut.Add("right");
                Told.Add("The cut-out fills " + Spot(Percent(new[] { b0[0], b0[1], b0[2] - b0[0], b0[3] - b0[1] })) + (cut.Count > 0 ? " and is cut off by the photo's " + string.Join(" and ", cut.ToArray()) + " edge, so there it has to touch the edge of the new picture too." : "."));
                Look.Add(Percent(new[] { b0[0], b0[1], b0[2] - b0[0], b0[3] - b0[1] }));
            }
            Retouched = true;
        }

        bool Clear { get { return px != null ? Px.A != null : Image.IsAlphaPixelFormat(bm.PixelFormat) && Px.A != null; } }

        void Behind(string op, string[] w)
        {
            if (w.Length < 2) throw new StudioProblem("use: background COLOR, background FILE, background blur N or background transparent");
            string what = w[1].ToLowerInvariant();
            if (what == "transparent" || what == "remove" || what == "none") { Cut(new[] { "cutout" }, true); return; }
            if (what == "blur")
            {
                Flat();
                double n = w.Length > 2 && Number(w[2]) ? Math.Max(1, Math.Min(100, Read(w[2]))) : 30;
                bool even = Array.IndexOf(w, "even") > 0;
                List<double[]> none;
                Photo p = Px;
                float[] a = Subject(null, null, 0, false, out none);
                Photo q = p.Copy();
                Matte.Pure(q, a);
                Give(Compose.Depth(p, q, a, Math.Max(p.W, p.H) * n / 2600, even));
                Retouched = true;
                double[] b = Bounds(a);
                if (b != null) Look.Add(b);
                return;
            }
            string rest = Rest(op, 1);
            bool file = !IsColour(rest);
            if (!Clear) Cut(new[] { "cutout" }, true);
            Photo top = Px, g;
            if (file)
            {
                g = Open(rest.Trim('"'));
                double k = Math.Max((double)top.W / g.W, (double)top.H / g.H);
                g = g.Size(Math.Max(top.W, (int)Math.Ceiling(g.W * k)), Math.Max(top.H, (int)Math.Ceiling(g.H * k)));
                g = g.Part((g.W - top.W) / 2, (g.H - top.H) / 2, top.W, top.H);
                Compose.Match(top, g, 0.7);
                Told.Add("The subject's light and colour were brought closer to the new background.");
            }
            else g = Sheet(rest, top.W, top.H);
            ground = g;
        }

        static Photo Sheet(string colour, int w, int h)
        {
            Photo g = new Photo(w, h);
            float[] c = Linear(colour);
            for (int i = 0; i < g.R.Length; i++) { g.R[i] = c[0]; g.G[i] = c[1]; g.B[i] = c[2]; }
            return g;
        }

        double[] Bounds(float[] a)
        {
            Photo q = Photo.Of(px.W, px.H, px.R, px.G, px.B, a);
            double[] b = Compose.Bounds(q);
            return b == null ? null : Percent(new[] { b[0], b[1], b[2] - b[0], b[3] - b[1] });
        }

        void Onto(string[] w)
        {
            if (w.Length < 5) throw new StudioProblem("use: onto FILE X Y HEIGHT. X and Y are where its feet stand, HEIGHT how tall it is there, all in percent of the new photo");
            if (!Clear) Cut(new[] { "cutout" }, true);
            Photo top = Px, g = Open(w[1]);
            double[] b = Compose.Bounds(top);
            if (b == null) throw new StudioProblem("there is nothing left to place");
            double k = Math.Max(2, Read(w[4]) / 100 * g.H) / (b[3] - b[1]);
            if (k > 1.6) Told.Add("The subject had to be enlarged " + k.ToString("0.0", CultureInfo.InvariantCulture) + " times and will look softer than its new surroundings.");
            Photo s = top.Size(Math.Max(1, (int)Math.Round(top.W * k)), Math.Max(1, (int)Math.Round(top.H * k)));
            Photo r = s.Part((int)Math.Round((b[0] + b[2]) / 2 * k - Read(w[2]) / 100 * g.W), (int)Math.Round(b[3] * k - Read(w[3]) / 100 * g.H), g.W, g.H);
            if (Array.IndexOf(w, "nomatch") < 0) { Compose.Match(r, g, 0.7); Told.Add("The subject's light and colour were brought closer to the new photo; nomatch at the end leaves them."); }
            Give(r);
            Moved();
            ground = g;
            touched = true;
        }

        void Shade(string[] w)
        {
            Photo p = Px;
            if (p.A == null) throw new StudioProblem("shadow belongs to something cut out: put cutout before it");
            string kind = w.Length > 1 && !Number(w[1]) ? w[1].ToLowerInvariant() : "standing";
            bare = p;
            shade = kind == "own" || kind == "real" || kind == "keep" ? null : w;
            int at = w.Length > 1 && !Number(w[1]) ? 2 : 1;
            float[] s;
            if (kind == "own" || kind == "real" || kind == "keep")
            {
                if (whole == null || whole.W != p.W || whole.H != p.H) throw new StudioProblem("shadow own keeps the shadow the photo already has, so it has to come right after cutout");
                s = Compose.Own(whole, wholeAlpha);
                if (s == null) throw new StudioProblem("the ground around it isn't plain enough to lift its shadow off; use shadow standing");
                double most = 0;
                foreach (float v in s) if (v > most) most = v;
                if (most < 0.06) Told.Add("The photo has hardly any shadow of its own; shadow standing makes one.");
                double k = w.Length > at ? Read(w[at]) / 100 : 1;
                if (k != 1) for (int i = 0; i < s.Length; i++) s[i] = (float)Math.Min(0.95, s[i] * k);
            }
            else if (kind == "thrown" || kind == "cast" || kind == "long") s = Compose.Thrown(p, (w.Length > at + 2 ? Read(w[at + 2]) : 60) / 100, w.Length > at ? Read(w[at]) : 330, (w.Length > at + 1 ? Read(w[at + 1]) : 60) / 100);
            else if (kind == "lying" || kind == "flat") s = Compose.Lying(p, (w.Length > at ? Read(w[at]) : 75) / 100, w.Length > at + 1 ? Read(w[at + 1]) : 60);
            else if (kind == "standing" || kind == "contact" || kind == "soft") s = Compose.Standing(p, (w.Length > at ? Read(w[at]) : 60) / 100);
            else throw new StudioProblem("use: shadow standing|lying [STRENGTH], shadow thrown ANGLE LENGTH [STRENGTH], or shadow own");
            Photo q = p.Copy();
            Photo.Rows(p.H, delegate(int y0, int y1)
            {
                for (int i = y0 * p.W; i < y1 * p.W; i++)
                {
                    float a = p.A[i], all = a + s[i] * (1 - a), k = all > 1e-4f ? a / all : 0;
                    q.R[i] = p.R[i] * k; q.G[i] = p.G[i] * k; q.B[i] = p.B[i] * k; q.A[i] = all;
                }
            });
            px = q;
            touched = true;
        }

        public List<string> Coming;
        public Size Before;

        double Times(double[] b)
        {
            foreach (string op in Coming)
            {
                string[] w = Words(op);
                string name = w.Length == 0 ? "" : w[0].ToLowerInvariant();
                if (name == "shadow" && !(w.Length > 1 && (w[1] == "own" || w[1] == "real" || w[1] == "keep"))) continue;
                if (name != "frame" || w.Length < 3 || !Number(w[1]) || !Number(w[2])) return 0;
                double fill = w.Length > 3 && Number(w[3]) ? Math.Max(5, Math.Min(100, Read(w[3]))) / 100 : 0.85;
                return Math.Min(Read(w[1]) * fill / (b[2] - b[0]), Read(w[2]) * fill / (b[3] - b[1]));
            }
            return 0;
        }

        void Frame(string[] w)
        {
            Photo p = Px;
            if (p.A == null) throw new StudioProblem("frame places something cut out: put cutout before it");
            if (w.Length < 3) throw new StudioProblem("use: frame WIDTH HEIGHT [FILL] [bottom]");
            int fw = (int)Read(w[1]), fh = (int)Read(w[2]);
            if (fw < 8 || fh < 8 || (long)fw * fh > 60000000L) throw new StudioProblem("that size is not possible");
            double fill = w.Length > 3 && Number(w[3]) ? Math.Max(5, Math.Min(100, Read(w[3]))) / 100 : 0.85;
            string[] again = bare == null ? null : shade;
            double[] b = Compose.Bounds(bare ?? p);
            if (again != null) p = bare;
            if (b == null) throw new StudioProblem("there is nothing left to place");
            bool stands = b[3] >= p.H - 1 - p.H / 200, low = Array.IndexOf(w, "bottom") > 0;
            double times = Math.Min(fw * fill / (b[2] - b[0]), fh * fill / (b[3] - b[1]));
            if (times > 1.25 && Enlarge.Fits(p) && Nets.Need(Nets.Enlarge, say, ct) == null)
            {
                double k = Math.Min(times, 4);
                p = Enlarge.To(p, (int)Math.Round(p.W * k), (int)Math.Round(p.H * k), 0.15, say, ct);
                if (p == null) throw new StudioProblem("stopped");
                for (int i = 0; i < 4; i++) b[i] *= k;
                if (times > 2) Told.Add("It is small in the photo and was enlarged " + times.ToString("0.0", CultureInfo.InvariantCulture) + " times to fill the frame; a bigger photo of it would be sharper.");
            }
            Photo q = Compose.Frame(p, b, fw, fh, fill, low || stands ? "bottom" : "middle");
            if (stands && fill < 1)
            {
                int drop = (int)Math.Round(fh * (1 - fill) / 2);
                if (drop > 0) q = q.Part(0, -drop, fw, fh);
                Told.Add("The subject is cut off at the bottom in the photo, so it stands on the lower edge.");
            }
            Give(q);
            Moved();
            bare = null;
            if (again != null) Shade(again);
        }

        void Remove(string[] w)
        {
            Photo p = Px;
            Flat();
            p = Px;
            bool all = w.Length > 1 && (w[1].Equals("all", StringComparison.OrdinalIgnoreCase) || w[1].Equals("everything", StringComparison.OrdinalIgnoreCase));
            string[] v = w;
            if (all) { v = new string[w.Length - 1]; v[0] = w[0]; Array.Copy(w, 2, v, 1, w.Length - 2); }
            float[] hole;
            double[] seen;
            if (v.Length > 1 && v[1].Equals("line", StringComparison.OrdinalIgnoreCase))
            {
                if (v.Length < 6) throw new StudioProblem("use: remove line X1 Y1 X2 Y2 [WIDTH]");
                double x0 = Read(v[2], W), y0 = Read(v[3], H), x1 = Read(v[4], W), y1 = Read(v[5], H), wide = v.Length > 6 ? Read(v[6], W) : Math.Max(3, Math.Max(W, H) / 250.0);
                hole = Areas.Stroke(p.W, p.H, x0, y0, x1, y1, wide / 2 + 1.5);
                seen = Percent(new[] { Math.Min(x0, x1) - wide, Math.Min(y0, y1) - wide, Math.Abs(x1 - x0) + 2 * wide, Math.Abs(y1 - y0) + 2 * wide });
            }
            else if (v.Length >= 5)
            {
                double[] r = Place(v, 1);
                seen = Percent(r);
                hole = all || Math.Min(r[2], r[3]) < 12 ? null : Things(p, seen);
                if (hole == null)
                {
                    hole = Areas.Box(p.W, p.H, seen, false, 0);
                    if (!all && Math.Min(r[2], r[3]) >= 12) Told.Add("No clear thing was found in " + Spot(seen) + ", so the whole box was filled.");
                }
            }
            else if (v.Length >= 3)
            {
                List<double[]> none;
                float[] a = Subject(null, new[] { Read(v[1], W) * 100 / W, Read(v[2], H) * 100 / H }, 0, false, out none);
                seen = Bounds(a);
                if (seen == null) throw new StudioProblem("nothing stands out at that point; give a box around it, its shadow included");
                double[] big = { seen[0] - 3, seen[1] - 3, seen[2] + 6, seen[3] + 9 };
                hole = Things(p, big) ?? Areas.Box(p.W, p.H, seen, false, 0);
            }
            else throw new StudioProblem("use: remove X Y WIDTH HEIGHT (a box round the thing and its shadow), remove all X Y WIDTH HEIGHT (everything in the box), or remove line X1 Y1 X2 Y2 WIDTH");
            string err = Nets.Need(Nets.Fill, say, ct);
            if (err != null) throw new StudioProblem(err);
            if (say != null) say("Filling what was behind it");
            Photo q = p.Copy();
            err = Fill.Remove(q, hole, ct);
            if (err != null) throw new StudioProblem(err);
            Give(q);
            areas.Clear();
            Look.Add(seen);
            Retouched = true;
        }

        float[] Things(Photo p, double[] box)
        {
            string why;
            if (Nets.Need(Nets.Subject, say, ct) != null) return null;
            float[] m = Areas.Coarse(p, box, out why);
            if (m == null) return null;
            double inside = 0, all = 0;
            int x0 = (int)Math.Max(0, box[0] * p.W / 100), y0 = (int)Math.Max(0, box[1] * p.H / 100), x1 = (int)Math.Min(p.W, (box[0] + box[2]) * p.W / 100), y1 = (int)Math.Min(p.H, (box[1] + box[3]) * p.H / 100);
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { all++; if (m[y * p.W + x] > 0.5f) inside++; }
            if (all < 20 || inside < all * 0.03 || inside > all * 0.93) return null;
            float[] hole = new float[p.W * p.H];
            for (int i = 0; i < hole.Length; i++) hole[i] = m[i] > 0.25f ? 1 : 0;
            float[] dark = Areas.ShadowOf(p, m, x0, y0, x1, y1);
            for (int i = 0; i < hole.Length; i++) if (dark[i] > 0) hole[i] = 1;
            int grow = Math.Max(3, Math.Max(p.W, p.H) / 260);
            hole = Plane.Box(hole, p.W, p.H, grow);
            for (int i = 0; i < hole.Length; i++) hole[i] = hole[i] > 0.002f ? 1 : 0;
            return hole;
        }

        void On(string op)
        {
            Match m = Regex.Match(op, @"^\s*on\s+(.+?)\s*:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (!m.Success) throw new StudioProblem("use: on AREA: change, change. For example on background: exposure -0.4, saturation -15");
            string area = m.Groups[1].Value;
            bool front = Regex.IsMatch(area, @"^\s*(subject|person|people|product|foreground|object|animal)\s*$", RegexOptions.IgnoreCase), back = Regex.IsMatch(area, @"^\s*(background|surroundings)\s*$", RegexOptions.IgnoreCase);
            if (ground != null && back)
            {
                Photo top = Px;
                px = ground;
                ground = null;
                try { foreach (string c in m.Groups[2].Value.Split(',', ';')) if (c.Trim().Length > 0) Tune(c.Trim()); }
                finally { ground = Px; px = top; touched = true; }
                return;
            }
            if (ground != null && !front) Flat();
            Photo before = Px;
            float[] mask = ground != null && front ? null : Area(area);
            Photo now = before.Copy();
            px = now;
            foreach (string c in m.Groups[2].Value.Split(',', ';')) if (c.Trim().Length > 0) Tune(c.Trim(), mask);
            now = Px;
            if (now.W != before.W || now.H != before.H) throw new StudioProblem("inside on AREA: only light, colour, blur, denoise and sharpen are possible");
            if (mask != null) { Photo r = before.Copy(); r.Mix(now, mask); r.A = before.A; Give(r); } else Give(now);
            areas.Remove("area light"); areas.Remove("area dark"); areas.Remove("area highlights"); areas.Remove("area shadows");
        }

        bool Tune(string op) { return Tune(op, null); }

        bool Tune(string op, float[] mask)
        {
            string[] w = Words(op);
            if (w.Length == 0) return true;
            string name = w[0].ToLowerInvariant();
            if (name == "black") name = "blacks";
            if (name == "white") name = "whites";
            if (name == "shadow") name = "shadows";
            if (name == "highlight") name = "highlights";
            if (name == "warmth" || name == "temp") name = "temperature";
            if (name == "cyan") name = "aqua";
            switch (name)
            {
                case "grayscale": case "greyscale": case "bw": case "blackwhite":
                    {
                        Photo p = Px;
                        Develop d = new Develop { Grey = true };
                        for (int i = 1; i + 1 < w.Length; i += 2) { string e = d.Set(w[i].ToLowerInvariant() == "cyan" ? "aqua" : w[i].ToLowerInvariant(), new[] { w[i], "light", w[i + 1] }); if (e != null) throw new StudioProblem("use: grayscale, or grayscale red 20 blue -30 to make those colours lighter or darker"); }
                        Give(d.Run(p));
                        Styled = true;
                        return true;
                    }
                case "auto":
                    {
                        Photo p = Px;
                        double much = 1;
                        bool light = true, colour = true;
                        for (int i = 1; i < w.Length; i++) { if (Number(w[i])) much = Math.Max(0, Math.Min(150, Read(w[i]))) / 100; else if (w[i].StartsWith("light", StringComparison.OrdinalIgnoreCase)) colour = false; else if (w[i].StartsWith("col", StringComparison.OrdinalIgnoreCase)) light = false; }
                        string told;
                        List<double[]> f = mask == null && light ? Faces() : new List<double[]>();
                        Give(Judge.Auto(p, f.Count > 0 ? Areas.Faces(p, f) : null, much, light, colour, out told).Run(p));
                        Told.Add("auto did: " + told + ".");
                        Styled = true;
                        return true;
                    }
                case "whitebalance": case "white_balance": case "wb":
                    {
                        Photo p = Px;
                        Develop d = new Develop();
                        if (w.Length > 2 && Number(w[1]) && Number(w[2]))
                        {
                            int x = (int)Read(w[1], W), y = (int)Read(w[2], H), r = Math.Max(1, Math.Max(W, H) / 200);
                            double a = 0, b = 0, c = 0, n = 0;
                            for (int j = Math.Max(0, y - r); j <= Math.Min(H - 1, y + r); j++) for (int i = Math.Max(0, x - r); i <= Math.Min(W - 1, x + r); i++) { int o = j * W + i; a += p.R[o]; b += p.G[o]; c += p.B[o]; n++; }
                            if (n == 0) throw new StudioProblem("that point is outside the picture");
                            if (Math.Max(a, Math.Max(b, c)) / n > 0.97) throw new StudioProblem("that point is burnt out; take one that is grey or white but not blown");
                            if (Math.Max(a, Math.Max(b, c)) / n < 0.004) throw new StudioProblem("that point is black; take one that is grey or white");
                            double grey = (0.2126 * a + 0.7152 * b + 0.0722 * c);
                            d.Gains = new[] { (float)Math.Max(0.3, Math.Min(3.5, grey / a)), (float)Math.Max(0.3, Math.Min(3.5, grey / b)), (float)Math.Max(0.3, Math.Min(3.5, grey / c)) };
                        }
                        else
                        {
                            double sure;
                            d.Gains = Judge.Cast(p.Within(720), null, out sure);
                            if (sure < 0.1) Told.Add("There is hardly anything grey in this photo to measure by, so the white balance is a guess; temperature N puts it right by hand.");
                        }
                        Give(d.Run(p));
                        Styled = true;
                        return true;
                    }
                case "match": case "look":
                    if (w.Length < 2) throw new StudioProblem("use: match FILE [STRENGTH]");
                    {
                        double much = w.Length > 2 && Number(w[w.Length - 1]) ? Read(w[w.Length - 1]) / 100 : 0.65;
                        Photo p = Px.Copy();
                        Mend.Like(p, Open(w.Length > 2 && Number(w[w.Length - 1]) ? string.Join(" ", w, 1, w.Length - 2) : string.Join(" ", w, 1, w.Length - 1)), Math.Max(0, Math.Min(1, much)));
                        Give(p);
                        Styled = true;
                        return true;
                    }
                case "recolor": case "recolour":
                    {
                        if (w.Length < 2) throw new StudioProblem("use: recolor #RRGGBB [STRENGTH], best inside on AREA:");
                        float[] c = Linear(w[1]);
                        Photo p = Px.Copy();
                        Mend.Recolour(p, mask, c[0], c[1], c[2], w.Length > 2 ? Read(w[2]) / 100 : 0.95);
                        Give(p);
                        Styled = true;
                        return true;
                    }
                case "denoise": case "noise":
                    {
                        Photo p = Px.Copy();
                        double was;
                        if (say != null) say("Taking the noise out");
                        Mend.Quiet(p, Math.Max(0, Math.Min(100, w.Length > 1 ? Read(w[1]) : 45)) / 100, out was);
                        quieted = true;
                        Give(p);
                        return true;
                    }
                case "sharpen": case "sharpness":
                    {
                        Photo p = Px.Copy();
                        Mend.Sharpen(p, Math.Max(0, Math.Min(150, w.Length > 1 ? Read(w[1]) : 40)) / 100, w.Length > 2 ? Math.Max(0.4, Math.Min(12, Read(w[2]))) : Math.Max(0.7, Math.Max(p.W, p.H) / 2600.0));
                        Give(p);
                        return true;
                    }
                case "blur":
                    {
                        Photo p = Px;
                        double r = Math.Max(W, H) * Math.Max(0, Math.Min(100, w.Length > 1 ? Read(w[1]) : 20)) / 2600;
                        if (mask != null && p.A == null)
                        {
                            float[] free = new float[mask.Length];
                            for (int i = 0; i < free.Length; i++) free[i] = Math.Max(0.0005f, mask[i]);
                            Give(Compose.Lens(p, r, free));
                        }
                        else { Photo q = Compose.Lens(p, r); q.A = p.A; Give(q); }
                        return true;
                    }
            }
            if (!Develop.Knows(name)) return false;
            if (px == null) { Photo p = Px; }
            if (pending == null) pending = new Develop();
            string err = name == "levels" && pending.Any ? null : pending.Set(name, w);
            if (name == "levels" && pending.Any) { Commit(); pending = new Develop(); err = pending.Set(name, w); }
            if (err != null) { pending = null; throw new StudioProblem(err); }
            touched = true;
            Styled = true;
            return true;
        }

        void Turn(double degrees)
        {
            if (Math.Abs(degrees) < 0.02) return;
            Photo p = Px;
            double t = -degrees * Math.PI / 180, c = Math.Cos(t), s = Math.Sin(t), cx = p.W / 2.0, cy = p.H / 2.0, long0 = Math.Max(p.W, p.H), short0 = Math.Min(p.W, p.H), si = Math.Abs(s), co = Math.Abs(c), w, h;
            if (short0 <= 2 * si * co * long0) { double x = 0.5 * short0; w = p.W >= p.H ? x / si : x / co; h = p.W >= p.H ? x / co : x / si; }
            else { double q = co * co - si * si; w = (p.W * co - p.H * si) / q; h = (p.H * co - p.W * si) / q; }
            int nw = Math.Max(1, (int)Math.Floor(w) - 1), nh = Math.Max(1, (int)Math.Floor(h) - 1);
            Give(p.Warp(nw, nh, delegate(double x, double y) { double u = x - nw / 2.0, v = y - nh / 2.0; return new[] { cx + u * c + v * s, cy - u * s + v * c }; }, false));
            Moved();
        }

        void Upright(string[] w)
        {
            Photo p = Px;
            double tilt = 0, sure = 1, lean;
            if (w.Length > 1 && Number(w[1])) lean = -Read(w[1]) / 100 * 0.6;
            else
            {
                lean = Judge.Lean(p, out tilt, out sure);
                if (sure < 0.02) throw new StudioProblem("no upright lines were found on both sides to go by; upright N (-50 to 50) does it by hand, more than 0 when the lines lean together at the top");
            }
            lean = Math.Max(-0.7, Math.Min(0.7, lean));
            double k = lean / p.W, cx = p.W / 2.0, cy = p.H / 2.0;
            if (Math.Abs(tilt) > 0.15) tilt = 0;
            double co = Math.Cos(Math.Atan(tilt)), si = Math.Sin(Math.Atan(tilt));
            Func<double, double, double[]> back = delegate(double x, double y)
            {
                double z = 1 - k * y, u = x / z, v = y / z;
                return new[] { cx + u * co - v * si, cy + u * si + v * co };
            };
            double lo = 0, hi = 1;
            for (int i = 0; i < 30; i++)
            {
                double m = (lo + hi) / 2;
                bool ok = true;
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { double[] q = back(a * m * cx, b * m * cy); if (q[0] < 0 || q[1] < 0 || q[0] > p.W || q[1] > p.H) ok = false; }
                if (ok) lo = m; else hi = m;
            }
            int nw = (int)(p.W * lo), nh = (int)(p.H * lo);
            if (nw < 16 || nh < 16) throw new StudioProblem("that would leave nothing of the picture");
            Give(p.Warp(nw, nh, delegate(double x, double y) { return back(x - nw / 2.0, y - nh / 2.0); }, false));
            Told.Add("Upright lines put parallel (" + (lean > 0 ? "they leaned apart at the bottom" : "they leaned apart at the top") + "), " + P(100 - lo * lo * 100) + " % was cropped away for it.");
            Moved();
        }

        void Crop(string op, string[] w)
        {
            Match ratio = w.Length > 1 ? Regex.Match(w[1], @"^(\d+(?:\.\d+)?)[:x/](\d+(?:\.\d+)?)$") : Match.Empty;
            if (!ratio.Success)
            {
                double[] r = Place(w, 1);
                Cropped((int)Math.Round(r[0]), (int)Math.Round(r[1]), (int)Math.Round(r[2]), (int)Math.Round(r[3]));
                return;
            }
            double k = Read(ratio.Groups[1].Value) / Read(ratio.Groups[2].Value), cw = Math.Min(W, H * k), ch = cw / k, cx = W / 2.0, cy = H / 2.0;
            string to = w.Length > 2 ? w[2].ToLowerInvariant() : "";
            if (w.Length > 3 && Number(w[2]) && Number(w[3])) { cx = Read(w[2], W); cy = Read(w[3], H); }
            else if (to == "top") cy = 0;
            else if (to == "bottom") cy = H;
            else if (to == "left") cx = 0;
            else if (to == "right") cx = W;
            else if (to != "center" && to != "middle")
            {
                double[] b = null;
                if (to != "subject" && Faces().Count > 0)
                {
                    double x0 = 100, y0 = 100, x1 = 0, y1 = 0;
                    foreach (double[] f in Faces()) if (f[2] * f[3] > Faces()[0][2] * Faces()[0][3] * 0.3) { x0 = Math.Min(x0, f[0]); y0 = Math.Min(y0, f[1]); x1 = Math.Max(x1, f[0] + f[2]); y1 = Math.Max(y1, f[1] + f[3]); }
                    b = new[] { x0, y0, x1 - x0, y1 - y0 };
                    cx = (b[0] + b[2] / 2) * W / 100;
                    cy = (b[1] + b[3] / 2) * H / 100 + ch * 0.1;
                }
                else if (to.StartsWith("face", StringComparison.Ordinal)) throw new StudioProblem("no face was found; give the middle instead, like crop 4:5 50% 40%");
                else
                {
                    List<double[]> none;
                    try { b = Bounds(Px.A ?? Subject(null, null, 0, false, out none)); }
                    catch (StudioProblem) { }
                    if (b != null) { cx = (b[0] + b[2] / 2) * W / 100; cy = (b[1] + b[3] / 2) * H / 100; }
                }
            }
            Cropped((int)Math.Round(Math.Max(0, Math.Min(W - cw, cx - cw / 2))), (int)Math.Round(Math.Max(0, Math.Min(H - ch, cy - ch / 2))), (int)Math.Round(cw), (int)Math.Round(ch));
        }

        void Cropped(int x, int y, int w, int h)
        {
            if (ground != null) Flat();
            Rectangle r = Rectangle.Intersect(new Rectangle(x, y, w, h), new Rectangle(0, 0, W, H));
            if (r.Width < 1 || r.Height < 1) throw new StudioProblem("that place is outside the picture, which is " + W + "x" + H + " pixels");
            Around(r.X, r.Y, r.Width, r.Height);
            if (px != null) { Photo p = Px.Part(r.X, r.Y, r.Width, r.Height); bool t = touched; Give(p); touched = t; }
            else Give(bm.Clone(r, PixelFormat.Format32bppArgb));
            Settled();
        }

        void Head(string[] w)
        {
            Match ratio = w.Length > 1 ? Regex.Match(w[1], @"^(\d+(?:\.\d+)?)[:x/](\d+(?:\.\d+)?)$") : Match.Empty;
            if (!ratio.Success) throw new StudioProblem("use: headshot WIDTH:HEIGHT [HEAD [GAP]]. HEAD is how much of the height goes from chin to crown (default 60), GAP the space above it (default 12), in percent");
            if (Faces().Count == 0) throw new StudioProblem("no face was found");
            Photo p = Px;
            double[] f = Faces()[0];
            List<double[]> none;
            float[] a = p.A ?? Subject(null, new[] { f[0] + f[2] / 2, f[1] + f[3] / 2 }, 0, false, out none);
            int x0 = (int)((f[0] + f[2] * 0.2) * W / 100), x1 = (int)((f[0] + f[2] * 0.8) * W / 100), crown = (int)((f[1] - f[3] * 0.32) * H / 100), chin = (int)((f[1] + f[3] * 1.06) * H / 100);
            for (int y = 0; y < (f[1] + f[3] * 0.3) * H / 100; y++)
            {
                int n = 0;
                for (int x = Math.Max(0, x0); x < Math.Min(W, x1); x++) if (a[y * W + x] > 0.6f) n++;
                if (n > (x1 - x0) * 0.25) { crown = y; break; }
            }
            double head = Math.Max(4, chin - crown), share = (w.Length > 2 ? Read(w[2]) : 60) / 100, gap = (w.Length > 3 ? Read(w[3]) : 12) / 100, h = head / Math.Max(0.05, share), wide = h * Read(ratio.Groups[1].Value) / Read(ratio.Groups[2].Value), top = crown - gap * h, left = (f[0] + f[2] / 2) * W / 100 - wide / 2;
            int xx = (int)Math.Round(left), yy = (int)Math.Round(top), ww = (int)Math.Round(wide), hh = (int)Math.Round(h);
            if (xx < 0 || yy < 0 || xx + ww > W || yy + hh > H)
            {
                if (p.A == null)
                {
                    double mid = (f[0] + f[2] / 2) * W / 100, shape = Read(ratio.Groups[1].Value) / Read(ratio.Groups[2].Value), most = Math.Min(Math.Min(gap > 0 ? crown / gap : 1e9, (H - crown) / Math.Max(0.05, 1 - gap)), Math.Min(2 * mid, 2 * (W - mid)) / shape), least = head / Math.Max(1, most - 1);
                    if (least > 0.97) throw new StudioProblem("the photo is too tight for that shape; put a plain background behind it first (background #e6e8ea), then there is room on every side");
                    Told.Add("There isn't enough room round the head for " + P(share * 100) + ", so the head fills " + P(Math.Ceiling(least * 100)) + " % of the height. With background #e6e8ea before headshot there would be room at the top and the sides.");
                    share = Math.Ceiling(least * 100) / 100;
                    h = head / share; wide = h * shape; top = crown - gap * h; left = mid - wide / 2;
                    xx = Math.Max(0, (int)Math.Round(left)); yy = Math.Max(0, (int)Math.Round(top)); ww = Math.Min(W - xx, (int)Math.Round(wide)); hh = Math.Min(H - yy, (int)Math.Round(h));
                }
            }
            if (p.A == null) Around(xx, yy, ww, hh);
            Give(p.Part(xx, yy, ww, hh));
            Told.Add("Head from chin to crown: " + P(head) + " of " + hh + " pixels, " + P(crown - yy) + " pixels above it.");
            Settled();
        }

        public string Do(string op)
        {
            if (string.IsNullOrEmpty(op) || op.Trim().Length == 0) return null;
            try { Run(op.Trim()); return null; }
            catch (StudioProblem e) { return e.Message; }
            catch (IndexOutOfRangeException) { return "something is missing after it"; }
            catch (FormatException) { return "a number was expected"; }
            catch (OutOfMemoryException) { return "the picture is too big for the memory that is free"; }
        }

        void Run(string op)
        {
            if (ct != null && ct.IsCancelled) throw new StudioProblem("stopped");
            string[] w = Words(op);
            string name = w[0].ToLowerInvariant().TrimEnd(':');
            if (name != "frame") bare = null;
            if (name == "on") { On(op); return; }
            if (ground != null && Array.IndexOf(new[] { "shadow", "background" }, name) < 0) Flat();
            if (name == "shadow" && w.Length == 2 && Number(w[1]) && !Clear) name = "shadows";
            if (name == "highlight" && w.Length >= 5) name = "marker";
            if (name != "shadow" && name != "background" && name != "brightness" && Tune(op)) return;
            switch (name)
            {
                case "resize": Sized(w.Length > 2 && w[1] != "auto" && w[2] != "auto" ? (int)Read(w[1], W) : w[1] == "auto" ? (int)Math.Round(W * Read(w[2], H) / H) : (int)Read(w[1], W), w.Length > 2 && w[2] != "auto" ? (int)Read(w[2], H) : (int)Math.Round(H * Read(w[1], W) / W)); break;
                case "fit": { double k = Math.Min(Read(w[1], W) / W, Read(w.Length > 2 ? w[2] : w[1], H) / H); Sized((int)Math.Round(W * k), (int)Math.Round(H * k)); break; }
                case "scale": { double k = w[1].EndsWith("%", StringComparison.Ordinal) ? Read(w[1]) / 100 : Read(w[1]); Sized((int)Math.Round(W * k), (int)Math.Round(H * k)); break; }
                case "cover":
                    {
                        int cw = (int)Read(w[1]), ch = (int)Read(w[2]);
                        Crop(op, new[] { "crop", cw + ":" + ch, w.Length > 3 ? w[3] : "", w.Length > 4 ? w[4] : "" });
                        Sized(cw, ch);
                        break;
                    }
                case "enlarge": case "upscale":
                    {
                        double k = w.Length > 1 ? Read(w[1].TrimEnd('x')) : 2;
                        if (w.Length > 1 && w[1].EndsWith("%", StringComparison.Ordinal)) k /= 100;
                        if (k > 16) k = k / Math.Max(W, H);
                        if (k <= 1) throw new StudioProblem("enlarge wants a factor above 1 (like 2 or 4) or the length of the long side in pixels, and this picture is " + W + "x" + H);
                        if (k > 8) throw new StudioProblem("more than 8 times invents nearly everything; take at most 8");
                        int nw = (int)Math.Round(W * k), nh = (int)Math.Round(H * k);
                        if ((long)nw * nh > 60000000L) throw new StudioProblem("that would be " + nw + "x" + nh + " pixels, more than there is room to work on");
                        Photo p = Px;
                        string err = Enlarge.Fits(p) ? Nets.Need(Nets.Enlarge, say, ct) : null;
                        if (!quieted && err == null && Enlarge.Fits(p))
                        {
                            double loud = Judge.Of(p, null).Noise, was;
                            if (loud > 1.8)
                            {
                                if (say != null) say("Taking the noise out");
                                p = p.Copy();
                                Mend.Quiet(p, Math.Min(0.6, 0.2 + loud / 14), out was);
                                quieted = true;
                                Told.Add("Its noise was taken out first, because enlarging turns noise into texture; no denoise is needed after it.");
                            }
                        }
                        if (!Enlarge.Fits(p)) Told.Add("The picture has enough pixels already for the network that adds detail, so it was enlarged the plain way.");
                        else if (err != null) Told.Add("Enlarged the plain way: " + err + ".");
                        Photo r = err == null ? Enlarge.To(p, nw, nh, 0.15, say, ct) : p.Size(nw, nh);
                        if (r == null) throw new StudioProblem("stopped");
                        if (Before.IsEmpty) Before = new Size(p.W, p.H);
                        Give(r);
                        Moved();
                        break;
                    }
                case "crop": Crop(op, w); break;
                case "headshot": case "portrait": Head(w); break;
                case "straighten":
                    {
                        double t, sure = 1;
                        if (w.Length > 1 && Number(w[1])) t = Read(w[1]);
                        else
                        {
                            t = -Judge.Tilt(Px, out sure);
                            if (sure < 0.05) throw new StudioProblem("no clear horizon or upright lines to go by; straighten N turns it by N degrees, clockwise when N is above 0");
                            Told.Add("Turned by " + t.ToString("0.0", CultureInfo.InvariantCulture) + " degrees" + (sure < 0.12 ? ", which is a guess: check it" : "") + ".");
                        }
                        Turn(t);
                        break;
                    }
                case "upright": Upright(w); break;
                case "corners": case "flatten": case "perspective":
                    {
                        if (w.Length < 9) throw new StudioProblem("use: corners X1 Y1 X2 Y2 X3 Y3 X4 Y4, the corners in the order top left, top right, bottom right, bottom left");
                        double[] c = new double[8];
                        for (int i = 0; i < 8; i++) c[i] = Read(w[i + 1], i % 2 == 0 ? W : H);
                        Give(Scan.Flat(Px, c, w.Length > 10 ? (int)Read(w[9]) : 0, w.Length > 10 ? (int)Read(w[10]) : 0));
                        Moved();
                        break;
                    }
                case "scan":
                    {
                        string mode = w.Length > 1 ? w[1].ToLowerInvariant() : "color";
                        if (mode != "color" && mode != "colour" && mode != "gray" && mode != "grey" && mode != "bw") throw new StudioProblem("use: scan [color|gray|bw]");
                        Photo p = Px;
                        double[] c = Page();
                        if (c != null)
                        {
                            double mx = (c[0] + c[2] + c[4] + c[6]) / 4, my = (c[1] + c[3] + c[5] + c[7]) / 4;
                            for (int i = 0; i < 4; i++) { c[i * 2] += (mx - c[i * 2]) * 0.006; c[i * 2 + 1] += (my - c[i * 2 + 1]) * 0.006; }
                        }
                        Photo q = c == null ? p : Scan.Flat(p, c, 0, 0);
                        if (c == null) Told.Add("No page edges were found, so the whole photo was taken as the page. If there is more than the page in it, give its corners: corners X1 Y1 X2 Y2 X3 Y3 X4 Y4, then scan.");
                        else Told.Add("Page corners found at " + P(c[0] * 100 / W) + "% " + P(c[1] * 100 / H) + "%, " + P(c[2] * 100 / W) + "% " + P(c[3] * 100 / H) + "%, " + P(c[4] * 100 / W) + "% " + P(c[5] * 100 / H) + "%, " + P(c[6] * 100 / W) + "% " + P(c[7] * 100 / H) + "%.");
                        Give(Scan.Clean(q, mode[0] == 'g' ? "gray" : mode));
                        Moved();
                        break;
                    }
                case "rotate":
                    {
                        double d = ((Read(w[1]) % 360) + 360) % 360;
                        if (d % 90 == 0 && px == null) { bm.RotateFlip(d == 90 ? RotateFlipType.Rotate90FlipNone : d == 180 ? RotateFlipType.Rotate180FlipNone : d == 270 ? RotateFlipType.Rotate270FlipNone : RotateFlipType.RotateNoneFlipNone); Moved(); break; }
                        Old(delegate(Picture p) { p.Rotate(d); });
                        Moved();
                        break;
                    }
                case "flip": Bm.RotateFlip(w.Length > 1 && w[1].StartsWith("v", StringComparison.OrdinalIgnoreCase) ? RotateFlipType.RotateNoneFlipY : RotateFlipType.RotateNoneFlipX); Moved(); break;
                case "trim":
                    if (Clear)
                    {
                        double[] b = Compose.Bounds(Px);
                        if (b != null) Cropped((int)b[0], (int)b[1], (int)(b[2] - b[0]), (int)(b[3] - b[1]));
                    }
                    else Old(delegate(Picture p) { p.Trim(w.Length > 1 ? (int)Read(w[1]) : 16); });
                    Moved();
                    break;
                case "pad": Old(delegate(Picture p) { p.Pad((int)Read(w[1]), w.Length > 2 ? Rest(op, 2) : "transparent"); }); Moved(); break;
                case "canvas": Old(delegate(Picture p) { p.Canvas((int)Read(w[1]), (int)Read(w[2]), w.Length > 3 ? Rest(op, 3) : "transparent"); }); Moved(); break;
                case "round": Old(delegate(Picture p) { p.RoundCorners((int)Read(w[1], Math.Min(W, H))); }); break;
                case "opacity": Old(delegate(Picture p) { p.Opacity(w[1].EndsWith("%", StringComparison.Ordinal) ? Read(w[1]) / 100 : Read(w[1])); }); break;
                case "transparent": Old(delegate(Picture p) { p.Transparent(w[1], w.Length > 2 ? (int)Read(w[2]) : 12); }); break;
                case "brightness": Tune("exposure " + (Read(w[1]) / 55).ToString("0.###", CultureInfo.InvariantCulture)); break;
                case "cutout": case "cut": Cut(w, true); break;
                case "background": Behind(op, w); break;
                case "onto": Onto(w); break;
                case "shadow": Shade(w); break;
                case "frame": Frame(w); break;
                case "remove": case "erase": case "heal": Remove(w); break;
                case "clean": case "dust": case "scratches":
                    {
                        Photo p = Px.Copy();
                        if (say != null) say("Looking for dust and scratches");
                        int found = Fill.Dust(p, Math.Max(0, Math.Min(100, w.Length > 1 && Number(w[1]) ? Read(w[1]) : 50)) / 100);
                        Give(p);
                        Told.Add(found == 0 ? "No dust or scratches found." : "Closed " + found + (found == 1 ? " speck or scratch." : " specks and scratches."));
                        Retouched = true;
                        break;
                    }
                case "arrow": case "box": case "number": case "note": case "marker": case "mark": case "spotlight": case "zoom": case "magnify": case "hide": case "redact": case "stage": case "line": case "text": case "rect":
                    Draw(name, op, w);
                    break;
                case "paste":
                    {
                        string file = open(w[1]);
                        Old(delegate(Picture p) { using (Picture q = Picture.Load(file)) p.Paste(q, (int)Read(w.Length > 2 ? w[2] : "0", W), (int)Read(w.Length > 3 ? w[3] : "0", H), w.Length > 4 ? Read(w[4]) : 1); });
                        Drew = true;
                        break;
                    }
                default: throw new StudioProblem("unknown change. There are: " + All);
            }
        }

        double[] Page()
        {
            Photo p = Px;
            float[] m = null;
            string why;
            if (Nets.Need(Nets.Subject, say, ct) == null) { if (say != null) say("Finding the page"); m = Areas.Coarse(p, null, out why); }
            return Scan.Corners(p, m);
        }

        void Old(Action<Picture> work)
        {
            Picture p = new Picture(Bm);
            hand = p;
            bm = null;
            try { work(p); }
            catch (ArgumentException e) { throw new StudioProblem(e.Message); }
            finally { bm = p.Bitmap; hand = null; }
        }

        void Sized(int w, int h)
        {
            if (w < 1 || h < 1) throw new StudioProblem("the picture would be smaller than one pixel");
            if ((long)w * h > 60000000L) throw new StudioProblem("that would be " + w + "x" + h + " pixels, more than there is room to work on");
            if (w > W * 1.3 && h > H * 1.3) Told.Add("Made bigger the plain way, which looks soft; enlarge adds detail.");
            Photo p = Px.Size(w, h);
            Give(p);
            Moved();
        }

        void Draw(string name, string op, string[] w)
        {
            Drew = true;
            Marks m = new Marks(Bm, delegate(string s, double whole) { return Read(s, whole); }, Told);
            if (name == "hide" || name == "redact") Hidden += m.Hide(op, w, say);
            else if (name == "stage") { Bitmap b = m.Stage(w); Give(b); Moved(); }
            else m.Draw(name, op, w);
            areas.Clear();
        }
    }
}
