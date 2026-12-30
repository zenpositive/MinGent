using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;

namespace MinGent
{
    delegate Bitmap PageShot(double x, double y, double w, double h, double scale);

    sealed class PageLook : IDisposable
    {
        public readonly int Width;
        public readonly bool Phone;
        public readonly object Found;
        public readonly double Height;
        public Bitmap Sheet;
        public string Screen = "";
        public double Scale = 1;
        public List<double[]> Papers;
        List<double[]> cells;
        readonly int wide;
        int columns = 1;
        double part;
        const int Gutter = 20, Most = 1560, Tall = 1180, Longest = 9000;

        public PageLook(int width, bool phone, object found)
        {
            Width = width;
            Phone = phone;
            Found = found;
            Height = Math.Max(200, Json.Num(found, "h"));
            wide = Math.Max(width, (int)Json.Num(found, "w"));
        }

        public double Seen { get { return Math.Min(Height, Longest); } }

        byte[] whole;

        public byte[] First()
        {
            if (whole != null) return whole;
            if (Sheet == null) return null;
            Rectangle r;
            if (cells != null && cells.Count > 0) r = new Rectangle((int)cells[0][0], (int)cells[0][1], (int)(Papers[0][2] * Scale), (int)(Papers[0][3] * Scale));
            else { int w = (int)Math.Round(wide * Scale); r = new Rectangle(0, 0, w, Math.Min(Sheet.Height, (int)Math.Round(w * 0.625))); }
            r.Intersect(new Rectangle(0, 0, Sheet.Width, Sheet.Height));
            if (r.Width < 40 || r.Height < 40) return null;
            using (Bitmap b = Sheet.Clone(r, PixelFormat.Format24bppRgb))
            using (MemoryStream ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); return ms.ToArray(); }
        }

        void ShootPapers(PageShot shot)
        {
            double w = 0, h = 0, best = 0;
            foreach (double[] p in Papers) { w = Math.Max(w, p[2]); h = Math.Max(h, p[3]); }
            int count = Papers.Count;
            for (int n = 1; n <= Math.Min(count, 6); n++)
            {
                int rows = (count + n - 1) / n;
                double s = Math.Min(1.4, Math.Min((Most - (n - 1) * Gutter) / (n * w), (Tall - (rows - 1) * Gutter) / (rows * h)));
                if (s > best * 1.02) { best = s; columns = n; }
            }
            Scale = best;
            int cw = Math.Max(1, (int)Math.Round(w * Scale)), ch = Math.Max(1, (int)Math.Round(h * Scale)), down = (count + columns - 1) / columns;
            Sheet = new Bitmap(columns * cw + (columns - 1) * Gutter, down * ch + (down - 1) * Gutter, PixelFormat.Format24bppRgb);
            cells = new List<double[]>();
            using (Graphics g = Graphics.FromImage(Sheet))
            {
                g.Clear(Color.FromArgb(120, 124, 130));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int i = 0; i < count; i++)
                {
                    double[] p = Papers[i];
                    int x = i % columns * (cw + Gutter), y = i / columns * (ch + Gutter);
                    cells.Add(new double[] { x, y });
                    using (Bitmap b = shot(p[0], p[1], p[2], p[3], Scale))
                        if (b != null) g.DrawImage(b, new Rectangle(x, y, (int)Math.Round(p[2] * Scale), (int)Math.Round(p[3] * Scale)));
                }
            }
        }

        public void Shoot(PageShot shot)
        {
            if (Papers != null) { ShootPapers(shot); return; }
            double best = 0;
            for (int n = 1; n <= 8; n++)
            {
                double s = Math.Min(Phone ? 1.4 : 1, Math.Min((Most - (n - 1) * Gutter) / (double)(n * wide), Tall / (Seen / n)));
                if (s <= best * 1.02) continue;
                best = s;
                columns = n;
            }
            Scale = best;
            part = Math.Ceiling(Seen / columns);
            int w = Math.Max(1, (int)Math.Round(wide * Scale)), h = Math.Max(1, (int)Math.Round(part * Scale));
            Sheet = new Bitmap(columns * w + (columns - 1) * Gutter, h, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(Sheet))
            {
                g.Clear(Color.FromArgb(120, 124, 130));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int c = 0; c < columns; c++)
                {
                    double high = Math.Min(part, Seen - c * part);
                    if (high < 1) break;
                    using (Bitmap b = shot(0, c * part, wide, high, Scale))
                        if (b != null) g.DrawImage(b, new Rectangle(c * (w + Gutter), 0, w, (int)Math.Round(high * Scale)));
                }
            }
            if (Phone) return;
            using (Bitmap b = shot(0, 0, wide, Math.Min(Seen, 6000), Math.Min(1, 1152.0 / wide)))
                if (b != null) using (MemoryStream ms = new MemoryStream())
                {
                    using (EncoderParameters q = new EncoderParameters(1))
                    {
                        q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                        b.Save(ms, Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo k) { return k.FormatID == ImageFormat.Jpeg.Guid; }), q);
                    }
                    whole = ms.ToArray();
                }
        }

        public bool Place(double[] r, out RectangleF at)
        {
            at = RectangleF.Empty;
            if (Papers != null)
            {
                if (Sheet == null || r == null) return false;
                double cx = r[0] + r[2] / 2, cy = r[1] + r[3] / 2;
                int k = Papers.FindIndex(delegate(double[] p) { return cx >= p[0] && cx < p[0] + p[2] && cy >= p[1] && cy < p[1] + p[3]; });
                if (k < 0) return false;
                double[] q = Papers[k];
                double l = Math.Max(0, r[0] - q[0]), t = Math.Max(0, r[1] - q[1]), e = Math.Min(q[2], r[0] + r[2] - q[0]), b = Math.Min(q[3], r[1] + r[3] - q[1]);
                at = new RectangleF((float)(cells[k][0] + l * Scale), (float)(cells[k][1] + t * Scale), (float)Math.Max(2, (e - l) * Scale), (float)Math.Max(2, (b - t) * Scale));
                return true;
            }
            if (Sheet == null || r == null || r[1] >= Seen) return false;
            int c = Math.Max(0, Math.Min(columns - 1, (int)(r[1] / part)));
            double left = c * (Math.Round(wide * Scale) + Gutter);
            double x0 = Math.Max(0, Math.Min(wide - 2, r[0])), x1 = Math.Max(x0 + 2, Math.Min(wide, r[0] + r[2]));
            at = new RectangleF((float)(left + x0 * Scale), (float)((r[1] - c * part) * Scale), (float)((x1 - x0) * Scale), (float)(Math.Min(r[3], part - (r[1] - c * part)) * Scale));
            return at.Height > 0;
        }

        static double Light(double r, double g, double b)
        {
            Func<double, double> f = delegate(double v) { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); };
            return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b);
        }

        public double Contrast(double[] r, double[] color)
        {
            RectangleF at;
            if (!Place(r, out at)) return double.NaN;
            int x0 = Math.Max(0, (int)at.Left - 2), y0 = Math.Max(0, (int)at.Top - 2), x1 = Math.Min(Sheet.Width - 1, (int)at.Right + 2), y1 = Math.Min(Sheet.Height - 1, (int)at.Bottom + 2);
            double fg = Light(color[0], color[1], color[2]);
            List<double> all = Against(x0, y0, x1, y1, fg), rim = new List<double>();
            if (all.Count < 12) return double.NaN;
            all.Sort();
            const int Rim = 5;
            int l0 = Math.Max(0, x0 - Rim), t0 = Math.Max(0, y0 - Rim), l1 = Math.Min(Sheet.Width - 1, x1 + Rim), t1 = Math.Min(Sheet.Height - 1, y1 + Rim);
            if (y0 > t0) rim.AddRange(Against(l0, t0, l1, y0 - 1, fg));
            if (t1 > y1) rim.AddRange(Against(l0, y1 + 1, l1, t1, fg));
            if (x0 > l0) rim.AddRange(Against(l0, y0, x0 - 1, y1, fg));
            if (l1 > x1) rim.AddRange(Against(x1 + 1, y0, l1, y1, fg));
            const double Same = 1.15;
            int letters = all.FindIndex(delegate(double d) { return d >= Same; });
            bool apart = rim.Count > 12 && rim.FindAll(delegate(double d) { return d < Same; }).Count < rim.Count / 10;
            if (apart && letters > 0 && all.Count - letters > 12) return all[letters + (int)((all.Count - letters) * 0.52)];
            return all[(int)(all.Count * 0.62)];
        }

        List<double> Against(int x0, int y0, int x1, int y1, double fg)
        {
            List<double> all = new List<double>();
            int w = x1 - x0 + 1, n = w * (y1 - y0 + 1), step = Math.Max(1, n / 6000);
            for (int i = 0; i < n; i += step)
            {
                Color c = Sheet.GetPixel(x0 + i % w, y0 + i / w);
                double l = Light(c.R, c.G, c.B);
                all.Add((Math.Max(l, fg) + 0.05) / (Math.Min(l, fg) + 0.05));
            }
            return all;
        }

        public void Mark(double[] r, string number)
        {
            RectangleF at;
            if (!Place(r, out at)) return;
            at.Inflate(3, 3);
            using (Graphics g = Graphics.FromImage(Sheet))
            using (Pen p = new Pen(Color.FromArgb(230, 30, 60), 2))
            using (Font f = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(230, 30, 60)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawRectangle(p, at.X, at.Y, at.Width, at.Height);
                SizeF s = g.MeasureString(number, f);
                float x = Math.Max(0, Math.Min(Sheet.Width - s.Width - 3, at.X - 1)), y = at.Y - s.Height - 1 < 0 ? at.Bottom : at.Y - s.Height;
                g.FillRectangle(back, x, y, s.Width + 3, s.Height);
                g.DrawString(number, f, Brushes.White, x + 1.5f, y);
            }
        }

        public void Dispose() { if (Sheet != null) { Sheet.Dispose(); Sheet = null; } }

        public static List<Bitmap> Together(List<PageLook> looks)
        {
            List<Bitmap> all = new List<Bitmap>();
            foreach (bool phone in new[] { true, false })
            {
                List<PageLook> l = looks.FindAll(delegate(PageLook k) { return k.Phone == phone && k.Sheet != null; });
                if (l.Count == 0) continue;
                const int Head = 26, Wide = 1560;
                double w = 0, h = 0, best = 0;
                foreach (PageLook k in l) { w = Math.Max(w, k.Sheet.Width); h = Math.Max(h, k.Sheet.Height); }
                int columns = 1, high = phone ? 1180 : 1500;
                for (int n = 1; n <= l.Count; n++)
                {
                    int rows = (l.Count + n - 1) / n;
                    double s = Math.Min(1, Math.Min((Wide - (n - 1) * Gutter) / (n * w), (high - (rows - 1) * Gutter - rows * Head) / (rows * h)));
                    if (s > best * 1.02) { best = s; columns = n; }
                }
                int cw = (int)Math.Ceiling(w * best), down = (l.Count + columns - 1) / columns;
                int[] tall = new int[down];
                for (int i = 0; i < l.Count; i++) tall[i / columns] = Math.Max(tall[i / columns], (int)Math.Ceiling(l[i].Sheet.Height * best));
                int full = (down - 1) * Gutter;
                foreach (int t in tall) full += t + Head;
                Bitmap b = new Bitmap(columns * cw + (columns - 1) * Gutter, full, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(b))
                using (Font f = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.FromArgb(120, 124, 130));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    int y = 0;
                    for (int i = 0; i < l.Count; i++)
                    {
                        int x = i % columns * (cw + Gutter);
                        g.DrawString(l[i].Screen, f, Brushes.White, x, y + 3);
                        g.DrawImage(l[i].Sheet, new Rectangle(x, y + Head, (int)Math.Round(l[i].Sheet.Width * best), (int)Math.Round(l[i].Sheet.Height * best)));
                        if (i % columns == columns - 1) y += tall[i / columns] + Head + Gutter;
                    }
                }
                all.Add(b);
            }
            return all;
        }
    }

    static class PageReport
    {
        sealed class Line
        {
            public string Text, Key;
            public int Rank;
            public bool Phone, Desktop;
            public readonly List<string> On = new List<string>();
            public readonly List<KeyValuePair<PageLook, double[]>> Spots = new List<KeyValuePair<PageLook, double[]>>();
        }

        static readonly string[] Order = { "off", "spill", "thin", "css", "lack0", "wide", "broad", "covered", "hidden", "clash", "cut", "contrast", "drawn", "cream", "wash", "mud", "ink", "violet", "faded", "aifont", "letter", "still", "sizes", "broken", "image", "again", "font", "focus", "small", "zoom", "anchor", "nolink", "label", "near", "both", "alone", "torn", "bent", "tight", "corner", "mute", "tiny", "long", "little", "edge", "words", "sparse", "twice", "lines", "edges", "moving", "h1", "skip", "alt", "lack" };
        const int Serious = 36;
        static readonly string[] Taste = { "drawn", "cream", "wash", "mud", "ink", "violet", "faded", "aifont", "letter", "still", "sizes" };

        static double[] Rect(object o)
        {
            List<object> l = o as List<object>;
            if (l == null || l.Count < 4) return null;
            double[] r = new double[l.Count];
            for (int i = 0; i < r.Length; i++) r[i] = Json.Num(l[i]);
            return r;
        }

        static string Who(object issue)
        {
            object w = Json.Get(issue, "who");
            List<object> l = w as List<object>;
            if (l == null) return w as string ?? "";
            string s = string.Join(", ", l.ConvertAll(delegate(object x) { return x as string ?? ""; }).ToArray());
            int n = Json.Int(issue, "n");
            return n > l.Count ? s + " and " + (n - l.Count) + " more" : s;
        }

        static string Num(double v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }

        static string Say(object i, string k)
        {
            string who = Who(i), by = Json.Str(i, "by");
            int n = Json.Int(i, "n");
            switch (k)
            {
                case "lack0": return "the viewport meta tag is missing, so phones show the whole page shrunk";
                case "broad": return "something is " + Json.Int(i, "by") + " px wider than the page between its margins" + (who.Length > 0 ? ": " + who : "");
                case "wide": return "the page is " + Json.Int(i, "by") + " px wider than the screen and scrolls sideways" + (who.Length > 0 ? ": " + who : "");
                case "covered": return by == "nothing" ? who + " takes no clicks" : (Json.Bool(i, "part") ? "part of " + who + " can't be clicked, " : who + " can't be clicked, ") + by + " lies on top of it";
                case "hidden": return who + " is hidden under " + by;
                case "clash": return who + " and " + by + " overlap";
                case "cut": return who + " is cut off (" + Json.Int(i, "by") + " px don't fit in its box)";
                case "contrast":
                    return Json.Str(i, "fg") == null ? who + " over the picture is about " + Num(Json.Num(i, "ratio")) + ":1, needs " + Num(Json.Num(i, "need")) + ":1"
                        : "text " + Json.Str(i, "fg") + " on " + Json.Str(i, "bg") + " is " + Num(Json.Num(i, "ratio")) + ":1, needs " + Num(Json.Num(i, "need")) + ":1 (" + (n > 1 ? n + " places, like " : "") + who + ")";
                case "off": return "text runs over the edge: " + who;
                case "spill": return Json.Int(i, "by") + " px of the content don't fit and are cut off at the edge";
                case "little": return "too small to read: " + who;
                case "edge": return "text stands too close to the edge: " + who;
                case "words": return n + " words, which is a text and not a slide: keep the one thought";
                case "css": return "the stylesheet does not load: " + who;
                case "broken": return n + (n == 1 ? " picture does" : " pictures do") + " not load: " + who;
                case "image": return who + " " + Json.Str(i, "why");
                case "font": return "the typeface " + who + " did not load, so a fallback shows";
                case "focus": return "nothing shows where the keyboard is on " + who + " (add :focus-visible)";
                case "small": return n + (n == 1 ? " control is" : " controls are") + " under " + Json.Int(i, "least") + " px to hit: " + who;
                case "zoom": return "iPhones zoom in on fields with text under 16 px: " + who;
                case "anchor": return "links lead to a place that isn't on the page: " + who;
                case "nolink": return "links without an address: " + who;
                case "label": return "fields without a label: " + who;
                case "alone": return "one word stands alone on the last line (text-wrap: balance): " + who;
                case "bent": return "the text of a button breaks into two lines: " + who;
                case "tight": return "a heading stands closer to what is above it than to its own text: " + who;
                case "corner": return "the inner corner is as round as the outer one: " + who;
                case "sizes": return n + " different text sizes (" + who + " px): take the text and the headings from one scale, 13.5, 16, 20, 25, 31, 39, 49 in a calm page or 13.5, 16, 24, 36, 54, 81 in a loud one, and use as few as the page needs. The big headline of the opening is fitted to the screen: leave its size alone";
                case "cream": return "cream or beige ground (" + who + "): people take it for a generated page. Make it #fff, a real black or a full colour of the subject";
                case "letter": return "a letter stands in for the logo (" + who + "): " + (Json.Bool(i, "tab") ? "let the icon in the browser tab show the thing itself, or use the real logo" : "take it out and let the name stand there in its typeface, or use the real logo");
                case "mud": return "a muddy brown ground (" + who + "): people take it for a generated page. Make it a real black, #fff or a clear colour of the subject";
                case "ink": return "cream or brown letters (" + who + "): people take it for a generated page. Set them in real white or real black, quieter ones a little transparent, and keep colour for the one accent";
                case "wash": return "a large area is almost white but not quite (" + who + "): make it #fff, a plain grey like #f2f2f2 or a clear colour";
                case "violet": return "indigo or violet carries the page (" + who + "): that is what generated pages wear. Take the colour of the subject itself";
                case "still": return (Json.Int(i, "n") > 0 ? "hardly anything on this page moves" : "nothing on this page moves") + ", things only appear and disappear: give it an opening, answers to the hand, movement that shows what changed, and one moment, as the guide describes";
                case "near": return "a heading sticks to the text above it: " + who + ". It belongs to what follows, so give it at least twice as much space above as below";
                case "both": return "Yes and No can both be ticked. Give the two the same name and type=\"radio\", then only one of them can be chosen, in the PDF too";
                case "torn": return "a heading is torn at a hyphen: " + who + ". Write it with a non-breaking hyphen (&#8209;) or break the line somewhere else";
                case "again": return "the same picture stands twice on the page (" + who + "): put another one in one of the two places, or leave one out";
                case "sparse": return (n > 1 ? "sections with" : "a section with") + " a heading and one short sentence (" + who + "): people who open it want an answer. Write what they ask there, with a gap in [brackets] for what you don't know, or put the sentence where it belongs and take the heading out";
                case "twice": return "the same fact stands in several sections (" + who + "): keep it where people look for it and take it out everywhere else";
                case "faded": return "the darkest text is only " + who + ": set headings and text in a real black (#0c0c0d)";
                case "aifont": return "typeface most generated pages use: " + who + ". Choose another one with fonts";
                case "drawn": return "a thing drawn in code: " + who + ". Drawn boats, animals, people and tools look generated. Take a photograph with pictures (layers cuts it out), or leave it out. Flat shapes, charts and small icons may stay";
                case "lines": return "the left edges don't agree (" + who + "): start all three on one line";
                case "edges": return "things start at " + n + " different left edges in " + who + ": move them onto two or three";
                case "mute": return "buttons or links that say nothing to a screen reader (add aria-label): " + who;
                case "tiny": return n + (n == 1 ? " text is" : " texts are") + " smaller than 12 px (" + Num(Json.Num(i, "size")) + "): " + who;
                case "long": return "lines run up to " + Json.Int(i, "chars") + " characters, about 70 read best (max-width: 65ch): " + who;
                case "moving": return "these keep moving even when the visitor asked for less motion: " + who;
                case "h1": return n == 0 ? "there is no h1" : n + " h1 headings, one is enough";
                case "skip": return "headings jump from h" + Json.Int(i, "from") + " to h" + Json.Int(i, "to") + " at " + who;
                case "alt": return "pictures without alt text: " + who;
                case "lack": return "the page lacks " + who;
            }
            return null;
        }

        static void Add(List<Line> lines, PageLook look, object issue, string k, string merge)
        {
            string text = Say(issue, k);
            if (text == null) return;
            string key = merge ?? k + "|" + text;
            Line l = lines.Find(delegate(Line x) { return x.Key == key; });
            if (l == null) lines.Add(l = new Line { Text = text, Key = key, Rank = Array.IndexOf(Order, k) });
            if (look.Phone) l.Phone = true; else l.Desktop = true;
            if (!l.On.Contains(look.Screen)) l.On.Add(look.Screen);
            List<object> many = Json.List(issue, "rs");
            if (many != null) { foreach (object r in many) if (l.Spots.Count < 8) l.Spots.Add(new KeyValuePair<PageLook, double[]>(look, Rect(r))); }
            else if (Rect(Json.Get(issue, "r")) != null) l.Spots.Add(new KeyValuePair<PageLook, double[]>(look, Rect(Json.Get(issue, "r"))));
        }

        static readonly string[] OnPaper = { "css", "clash", "cut", "contrast", "drawn", "cream", "wash", "mud", "ink", "faded", "aifont", "broken", "image", "font", "near", "both", "wide", "alone", "corner", "off", "spill", "little", "edge", "words", "hidden" };

        public static string Of(string name, List<PageLook> looks, object paper, bool mine, out int faults, out string left)
        {
            List<Line> lines = new List<Line>();
            List<string> generated = new List<string>(), fonts = new List<string>(), craft = new List<string>();
            foreach (PageLook look in looks)
            {
                List<object> alts = new List<object>();
                foreach (object i in Json.List(look.Found, "issues") ?? new List<object>())
                {
                    string k = Json.Str(i, "k");
                    if (paper != null && Array.IndexOf(OnPaper, k) < 0) continue;
                    if (paper != null && k == "wide") { Add(lines, look, i, "broad", "broad"); continue; }
                    if (k == "alt") { alts.Add(Json.Str(i, "who")); continue; }
                    if (k == "lack")
                    {
                        List<object> lack = new List<object>(Json.List(i, "who"));
                        if (lack.RemoveAll(delegate(object x) { return (x as string ?? "").StartsWith("the viewport", StringComparison.Ordinal); }) > 0) Add(lines, look, i, "lack0", null);
                        if (lack.Count > 0) Add(lines, look, Json.O("who", lack), "lack", null);
                        continue;
                    }
                    Add(lines, look, i, k, k == "contrast" ? k + Json.Str(i, "fg") + Json.Str(i, "bg") : k == "focus" || k == "tiny" || k == "long" || k == "anchor" || k == "nolink" || k == "label" || k == "mute" || k == "h1" || k == "css" || k == "broken" || k == "alone" || k == "bent" || k == "near" || k == "both" || k == "tight" || k == "corner" || k == "edges" || Array.IndexOf(Taste, k) >= 0 ? k : null);
                }
                if (alts.Count > 0) Add(lines, look, Json.O("who", alts.GetRange(0, Math.Min(4, alts.Count)), "n", alts.Count), "alt", "alt");
                foreach (object o in Json.List(look.Found, "over") ?? new List<object>())
                {
                    double[] r = Rect(Json.Get(o, "r")), c = Rect4(Json.Get(o, "c"));
                    double need = Json.Num(o, "need"), got = r == null || c == null ? double.NaN : look.Contrast(r, c);
                    if (!double.IsNaN(got) && got < need * 0.9) Add(lines, look, Json.O("who", Json.Str(o, "who"), "ratio", got, "need", need, "r", Json.Get(o, "r")), "contrast", "over" + Json.Str(o, "who"));
                }
                if (look.Phone && Json.List(look.Found, "moving") != null && Json.List(look.Found, "moving").Count > 0) Add(lines, look, Json.O("who", Json.List(look.Found, "moving")), "moving", "moving");
                foreach (object g in Json.List(look.Found, "looks") ?? new List<object>())
                {
                    string s = g as string ?? "", head = s.Split('(')[0];
                    if (!generated.Exists(delegate(string x) { return x.Split('(')[0] == head; })) generated.Add(s);
                }
                foreach (object c in Json.List(look.Found, "craft") ?? new List<object>()) if (!craft.Contains(c as string)) craft.Add(c as string);
                foreach (object f in Json.List(look.Found, "fonts") ?? new List<object>()) if (!fonts.Contains(f as string)) fonts.Add(f as string);
            }
            if (paper != null)
            {
                List<object> sheets = Json.List(paper, "sheets") ?? new List<object>();
                for (int s = 0; s < sheets.Count; s++)
                    foreach (object i in Json.List(sheets[s], "issues") ?? new List<object>())
                    {
                        string k = Json.Str(i, "k"), text = Say(i, k);
                        if (text != null) lines.Add(new Line { Text = (sheets.Count > 1 ? (Json.Bool(paper, "slides") ? "slide " : "sheet ") + (s + 1) + ": " : "") + text, Key = k + "|" + s, Rank = Array.IndexOf(Order, k), Phone = true, Desktop = true });
                    }
                List<string> thin = (Json.List(paper, "thin") ?? new List<object>()).ConvertAll(delegate(object n) { return Json.Num(n).ToString("0", CultureInfo.InvariantCulture); });
                if (thin.Count > 0) lines.Add(new Line { Text = "slide " + string.Join(", ", thin.ToArray()) + (thin.Count == 1 ? " leaves" : " leave") + " a large part empty: make the chart, table or picture as big as the slide allows, or if there are only words, show what they say", Key = "thin", Rank = Array.IndexOf(Order, "thin"), Phone = true, Desktop = true });
                List<string> hollow = (Json.List(paper, "hollow") ?? new List<object>()).ConvertAll(delegate(object n) { return Json.Num(n).ToString("0", CultureInfo.InvariantCulture); });
                if (hollow.Count > 0) lines.Add(new Line { Text = "the drawing on slide " + string.Join(", ", hollow.ToArray()) + " fills less than half of its frame: cut its viewBox down to what is drawn, or draw it larger", Key = "hollow", Rank = Array.IndexOf(Order, "thin"), Phone = true, Desktop = true });
                craft.Clear();
            }
            if (!mine)
            {
                foreach (Line l in lines) if (l.Rank >= 0 && Array.IndexOf(Taste, Order[l.Rank]) >= 0) generated.Add(l.Text);
                lines.RemoveAll(delegate(Line l) { return l.Rank >= 0 && Array.IndexOf(Taste, Order[l.Rank]) >= 0; });
            }
            lines.Sort(delegate(Line a, Line b) { return a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : string.CompareOrdinal(a.Key, b.Key); });
            List<string> screens = new List<string>();
            foreach (PageLook k in looks) if (k.Screen.Length > 0 && !screens.Contains(k.Screen)) screens.Add(k.Screen);
            bool both = looks.Exists(delegate(PageLook k) { return k.Phone; }) && looks.Exists(delegate(PageLook k) { return !k.Phone; });
            Func<Line, string> where = delegate(Line l)
            {
                string on = screens.Count < 2 || l.On.Count == 0 ? "" : l.On.Count == screens.Count ? "every screen" : string.Join(" and ", l.On.ToArray()), at = !both || l.Phone && l.Desktop ? "" : l.Phone ? "phone" : "desktop";
                return on.Length + at.Length == 0 ? "" : on + (on.Length > 0 && at.Length > 0 ? ", " : "") + at + ": ";
            };
            StringBuilder sb = new StringBuilder("Checked " + name + (paper != null ? ": " + Papers(paper) : " at " + string.Join(" and ", looks.FindAll(delegate(PageLook l) { return l.Screen == looks[0].Screen; }).ConvertAll(delegate(PageLook l) { return l.Width + " px (" + (l.Phone ? "phone, set to reduced motion" : "desktop") + (screens.Count > 1 ? "" : ", " + Math.Round(l.Height) + " px long") + ")"; }).ToArray())) + (screens.Count > 1 ? ", all " + screens.Count + " screens: " + string.Join(", ", screens.ToArray()) : "") + ".\n");
            List<Line> first = lines.FindAll(delegate(Line l) { return l.Rank < Serious; }), rest = lines.FindAll(delegate(Line l) { return l.Rank >= Serious; });
            faults = first.Count;
            left = first.Count == 0 ? null : "- " + string.Join("\n- ", first.GetRange(0, Math.Min(8, first.Count)).ConvertAll(delegate(Line l) { return where(l) + l.Text; }).ToArray());
            if (first.Count == 0) sb.Append("The checks found nothing that has to be fixed.\n");
            else
            {
                sb.Append("Fix first (the numbers are marked red in the pictures):\n");
                for (int i = 0; i < first.Count && i < 14; i++)
                {
                    sb.Append(i + 1).Append(". ").Append(where(first[i])).Append(first[i].Text).Append('\n');
                    foreach (KeyValuePair<PageLook, double[]> s in first[i].Spots) if (s.Value != null) s.Key.Mark(s.Value, (i + 1).ToString(CultureInfo.InvariantCulture));
                }
                if (first.Count > 14) sb.Append("and ").Append(first.Count - 14).Append(" more of these\n");
            }
            if (rest.Count > 0)
            {
                sb.Append("Also:\n");
                for (int i = 0; i < rest.Count && i < 11; i++) sb.Append("- ").Append(where(rest[i])).Append(rest[i].Text).Append('\n');
            }
            if (craft.Count > 0) sb.Append("Movement and phones:\n- ").Append(string.Join("\n- ", craft.ToArray())).Append('\n');
            if (generated.Count > 0)
            {
                sb.Append("It looks generated in these places. Change them unless the user or the project's own design asks for them:\n");
                for (int i = 0; i < generated.Count && i < 12; i++) sb.Append("- ").Append(generated[i]).Append('\n');
                if (generated.Count > 12) sb.Append("- and ").Append(generated.Count - 12).Append(" more\n");
            }
            if (looks.Exists(delegate(PageLook l) { return Json.Bool(l.Found, "rooted"); })) sb.Append("Addresses that start with / only work on a server. Use relative ones, or check the page at the address where it runs.\n");
            if (fonts.Count > 0) sb.Append("Typefaces on the page: ").Append(string.Join(", ", fonts.ToArray())).Append('\n');
            return sb.ToString();
        }

        static string Papers(object paper)
        {
            List<object> l = Json.List(paper, "sheets") ?? new List<object>();
            int count = (int)Json.Num(paper, "pages");
            if (l.Count == 0) return "a document" + (count > 0 ? ", " + count + (count == 1 ? " page" : " pages") : "");
            double w = Json.Num(l[0], "w"), h = Json.Num(l[0], "h");
            bool mm = Json.Bool(paper, "mm");
            return l.Count + (Json.Bool(paper, "slides") ? l.Count == 1 ? " slide" : " slides" : l.Count == 1 ? " sheet" : " sheets") + ", " + (mm ? Math.Round(w / 96 * 25.4) + " x " + Math.Round(h / 96 * 25.4) + " mm" : Math.Round(w) + " x " + Math.Round(h) + " px");
        }

        static double[] Rect4(object o)
        {
            List<object> l = o as List<object>;
            if (l == null || l.Count < 3) return null;
            return new[] { Json.Num(l[0]), Json.Num(l[1]), Json.Num(l[2]) };
        }
    }

    partial class BrowserPane
    {
        public string Inspect(string url, List<int> widths, string close, CancelToken ct, List<PageLook> looks, out ImageData near, out ImageData strip)
        {
            near = null;
            strip = null;
            string err = Ensure(ct);
            if (err != null) return err;
            lock (opLock)
            {
                Reveal();
                Busy(true);
                object res;
                try
                {
                    ArmEvents(ct);
                    foreach (int w in widths)
                    {
                        bool phone = w < 700;
                        int most = phone ? 2400 : 2000, normal = phone ? 844 : 900;
                        err = CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", w, "height", normal, "deviceScaleFactor", 1, "mobile", phone), ct, out res);
                        if (err != null) return Late(err, "setting the page to " + w + " px", ct);
                        CdpCall("Emulation.setTouchEmulationEnabled", Json.O("enabled", phone), ct, out res);
                        CdpCall("Emulation.setEmulatedMedia", Json.O("features", Json.A(Json.O("name", "prefers-reduced-motion", "value", phone ? "reduce" : "no-preference"))), ct, out res);
                        err = Arrive(url, ct);
                        if (err != null) return Late(err, "opening the page at " + w + " px", ct);
                        if (userDialogOpen) return "the page opened a dialog that waits for an answer (\"" + userDialogText + "\"), so it can't be checked";
                        err = Frames(ct);
                        if (err != null) return Late(err, "waiting for the first pictures of the page at " + w + " px", ct);
                        if (!phone) { strip = Opening(w, ct); Share(url, w, normal, ct); }
                        List<object> screens = CdpCall("Runtime.evaluate", Json.O("expression", PageScript.Rooms, "returnByValue", true), ct, out res) == null ? Json.Get(res, "result", "value") as List<object> : null;
                        for (int s = 0; s < Math.Max(1, screens == null ? 0 : screens.Count); s++)
                        {
                            object room = screens == null || screens.Count == 0 ? null : screens[s];
                            if (s > 0)
                            {
                                if (CdpCall("Runtime.evaluate", Json.O("expression", "(" + PageScript.Enter + ")(" + Json.Write(Json.Str(room, "id") ?? "") + ")", "awaitPromise", true, "returnByValue", true), ct, out res) != null || !(Json.Get(res, "result", "value") is bool) || !(bool)Json.Get(res, "result", "value")) continue;
                            }
                            double more = CdpCall("Runtime.evaluate", Json.O("expression", "(" + PageScript.Deeper + ")()", "returnByValue", true), ct, out res) == null ? Json.Num(res, "result", "value") : 0;
                            bool longer = more > 40;
                            if (longer) CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", w, "height", Math.Min(most, normal + (int)Math.Ceiling(more)), "deviceScaleFactor", 1, "mobile", phone), ct, out res);
                            err = CdpCall("Runtime.evaluate", Json.O("expression", "(" + PageScript.Check + ")(" + (phone ? "true" : "false") + "," + Json.Write(close ?? "") + ")", "awaitPromise", true, "returnByValue", true), 60000, ct, out res);
                            if (err != null) return Late(err, "measuring the page at " + w + " px", ct);
                            object found = Json.Get(res, "result", "value");
                            if (!(found is Dictionary<string, object>)) return "the page could not be checked: " + (Json.Str(res, "exceptionDetails", "exception", "description") ?? "it gave no answer").Split('\n')[0];
                            PageLook look = new PageLook(w, phone, found);
                            look.Screen = room == null ? "" : Json.Str(room, "name") ?? "";
                            looks.Add(look);
                            string failed = null;
                            PageShot shot = delegate(double x, double y, double wide, double high, double scale)
                            {
                                object pic;
                                failed = CdpCall("Page.captureScreenshot", Json.O("format", "jpeg", "quality", 90, "captureBeyondViewport", true, "clip", Json.O("x", x, "y", y, "width", wide, "height", high, "scale", scale)), 40000, ct, out pic);
                                string data = failed == null ? Json.Str(pic, "data") : null;
                                if (string.IsNullOrEmpty(data)) return null;
                                using (MemoryStream ms = new MemoryStream(Convert.FromBase64String(data))) using (Image img = Image.FromStream(ms)) return new Bitmap(img);
                            };
                            look.Shoot(shot);
                            if (failed != null) return Late(failed, "taking pictures of the page at " + w + " px", ct);
                            double[] at = Box(Json.List(found, "close"));
                            if (at != null && near == null)
                            {
                                double x0 = Math.Max(0, at[0] - 24), y0 = Math.Max(0, at[1] - 24), wide = Math.Min(w - x0, Math.Max(at[2] + 48, 320)), high = Math.Min(Math.Max(at[3] + 48, 200), 1600);
                                using (Bitmap b = shot(x0, y0, wide, high, Math.Min(2, 1500 / Math.Max(wide, high)))) if (b != null) near = ImageTools.Encode(b, 1500);
                            }
                            if (longer) CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", w, "height", normal, "deviceScaleFactor", 1, "mobile", phone), ct, out res);
                        }
                    }
                    return null;
                }
                finally
                {
                    CancelToken last = new CancelToken();
                    CdpCall("Emulation.clearDeviceMetricsOverride", Json.O(), last, out res);
                    CdpCall("Emulation.setTouchEmulationEnabled", Json.O("enabled", false), last, out res);
                    CdpCall("Emulation.setEmulatedMedia", Json.O("features", Json.A()), last, out res);
                    string none;
                    if (BackstageWanted != null) Ui(delegate(Pending p) { wv.Reload(); p.Ok(null); }, 4000, last, out none);
                    Busy(false);
                }
            }
        }

        internal const string Slow = "the browser did not respond in time";

        string Late(string err, string doing, CancelToken ct)
        {
            if (err != Slow || ct.IsCancelled) return err;
            return Slow + " while " + doing + ". " + (StopIfBusy() ?? "The page answers again now. It may draw too much in every frame for this PC: let it draw less, or stand still while nothing changes, and check again");
        }

        const string WholePage = "(()=>{const d=document.documentElement,b=document.body,r=b.getBoundingClientRect(),W=Math.max(d.scrollWidth,b.scrollWidth),H=Math.max(d.scrollHeight,b.scrollHeight),box=q=>({x:q.x+scrollX,y:q.y+scrollY,w:q.width,h:q.height});"
            + "if(r.width>=120&&r.height>=120&&r.width<W-4)return box(r);const big=[...b.children].map(e=>e.getBoundingClientRect()).filter(q=>q.width>=200&&q.height>=150);if(big.length==1&&big[0].width<W-4)return box(big[0]);return{x:0,y:0,w:W,h:Math.min(H,12000)}})()";

        string Arrive(string url, CancelToken ct)
        {
            int start = navStarts;
            string note, wanted = url.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? new Uri(url).LocalPath : null;
            string err = Ui(delegate(Pending p)
            {
                int hr = wv.Navigate(url);
                if (hr < 0) p.Fail("that address could not be opened (0x" + hr.ToString("X8") + ")"); else p.Ok(null);
            }, 8000, ct, out note);
            if (err == null) err = WaitNavigation(start, 3000, 30000, ct, out note);
            if (err != null || wanted == null) return err;
            for (int i = 0; i < 150; i++)
            {
                object res;
                if (CdpCall("Runtime.evaluate", Json.O("expression", "document.readyState==='complete'?location.href:''", "returnByValue", true), ct, out res) == null)
                {
                    Uri at;
                    string here = Json.Str(res, "result", "value") ?? "";
                    if (Uri.TryCreate(here, UriKind.Absolute, out at) && at.IsFile && string.Equals(at.LocalPath, wanted, StringComparison.OrdinalIgnoreCase)) return null;
                }
                if (ct.IsCancelled) return "Stopped.";
                System.Threading.Thread.Sleep(100);
            }
            return "the page did not open in time";
        }

        public string Evaluate(string script, CancelToken ct, out object value)
        {
            string err = Ensure(ct);
            value = null;
            if (err != null) return err;
            lock (opLock) return Said(script, ct, out value);
        }

        string Said(string script, CancelToken ct, out object value)
        {
            object res;
            value = null;
            string err = CdpCall("Runtime.evaluate", Json.O("expression", script, "awaitPromise", true, "returnByValue", true), 60000, ct, out res);
            if (err != null) return err;
            value = Json.Get(res, "result", "value");
            return value == null ? "the browser gave no answer" + (Json.Get(res, "exceptionDetails") == null ? "" : ": " + (Json.Str(res, "exceptionDetails", "exception", "description") ?? "").Split('\n')[0]) : null;
        }

        public string Work(string file, int width, int height, string script, bool shoot, CancelToken ct, out object value, out Bitmap picture)
        {
            value = null;
            picture = null;
            string err = Ensure(ct);
            if (err != null) return err;
            lock (opLock)
            {
                Reveal();
                Busy(true);
                object res;
                try
                {
                    ArmEvents(ct);
                    AllowFolder(Path.GetDirectoryName(file));
                    err = CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", width, "height", height, "deviceScaleFactor", 1, "mobile", false), ct, out res);
                    if (err != null) return err;
                    err = Arrive(new Uri(file).AbsoluteUri, ct);
                    if (err == null) err = Frames(ct);
                    if (err == null) err = Said(script, ct, out value);
                    if (err != null || !shoot) return err;
                    err = CdpCall("Page.captureScreenshot", Json.O("format", "jpeg", "quality", 92, "captureBeyondViewport", true, "clip", Json.O("x", 0, "y", 0, "width", width, "height", height, "scale", 1)), 60000, ct, out res);
                    string data = err == null ? Json.Str(res, "data") : null;
                    if (!string.IsNullOrEmpty(data)) using (MemoryStream ms = new MemoryStream(Convert.FromBase64String(data))) using (Image img = Image.FromStream(ms)) picture = new Bitmap(img);
                    return err;
                }
                finally
                {
                    CancelToken last = new CancelToken();
                    CdpCall("Emulation.clearDeviceMetricsOverride", Json.O(), last, out res);
                    Busy(false);
                }
            }
        }

        const string Freeze = "(t=>{const l=document.getAnimations().filter(a=>a.effect&&a.effect.getComputedTiming().endTime<20000);for(const a of l){a.pause();a.currentTime=t;}return l.length?Math.max(...l.map(a=>a.effect.getComputedTiming().endTime)):0;})";

        void Share(string url, int width, int height, CancelToken ct)
        {
            object res;
            if (!url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return;
            if (CdpCall("Runtime.evaluate", Json.O("expression", "document.querySelector('meta[property=\"og:image\"]')?.content||''", "returnByValue", true), ct, out res) != null || Json.Str(res, "result", "value") != PageComposer.Shared) return;
            try
            {
                string file = Path.Combine(Path.GetDirectoryName(new Uri(url).LocalPath), PageComposer.Shared);
                if (CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", 1200, "height", 630, "deviceScaleFactor", 1, "mobile", false), ct, out res) == null
                    && CdpCall("Runtime.evaluate", Json.O("expression", "new Promise(r=>setTimeout(r,120))", "awaitPromise", true), ct, out res) == null
                    && CdpCall("Page.captureScreenshot", Json.O("format", "jpeg", "quality", 90, "clip", Json.O("x", 0, "y", 0, "width", 1200, "height", 630, "scale", 1)), 20000, ct, out res) == null)
                {
                    string data = Json.Str(res, "data");
                    if (!string.IsNullOrEmpty(data)) File.WriteAllBytes(file, Convert.FromBase64String(data));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (UriFormatException) { }
            CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", width, "height", height, "deviceScaleFactor", 1, "mobile", false), ct, out res);
        }

        ImageData Opening(int width, CancelToken ct)
        {
            object res;
            if (CdpCall("Runtime.evaluate", Json.O("expression", Freeze + "(0)", "returnByValue", true), ct, out res) != null) return null;
            double end = Json.Num(res, "result", "value");
            if (double.IsNaN(end) || end < 150) return null;
            end = Math.Min(end, 1800);
            double[] at = { 0, end * 0.18, end * 0.4, end * 0.68, end };
            const int Wide = 306, High = 191;
            using (Bitmap all = new Bitmap(at.Length * (Wide + 6) - 6, High, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(all))
                using (Font f = new Font("Segoe UI", 12, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.FromArgb(120, 124, 130));
                    for (int i = 0; i < at.Length; i++)
                    {
                        if (CdpCall("Runtime.evaluate", Json.O("expression", Freeze + "(" + at[i].ToString("0", CultureInfo.InvariantCulture) + ")"), ct, out res) != null) return null;
                        if (CdpCall("Page.captureScreenshot", Json.O("format", "jpeg", "quality", 88, "clip", Json.O("x", 0, "y", 0, "width", width, "height", width * High / (double)Wide, "scale", Wide / (double)width)), 20000, ct, out res) != null) return null;
                        string data = Json.Str(res, "data");
                        if (string.IsNullOrEmpty(data)) return null;
                        using (MemoryStream ms = new MemoryStream(Convert.FromBase64String(data))) using (Image img = Image.FromStream(ms)) g.DrawImage(img, new Rectangle(i * (Wide + 6), 0, Wide, High));
                        string t = Math.Round(at[i]).ToString(CultureInfo.InvariantCulture) + " ms";
                        SizeF s = g.MeasureString(t, f);
                        g.FillRectangle(Brushes.Black, i * (Wide + 6), High - s.Height - 2, s.Width + 4, s.Height + 2);
                        g.DrawString(t, f, Brushes.White, i * (Wide + 6) + 2, High - s.Height - 1);
                    }
                }
                return ImageTools.Encode(all, 1560);
            }
        }

        public string InspectPaper(string url, string save, string close, CancelToken ct, List<PageLook> looks, OfficeArt art, out object paper, out byte[] pdf, out List<byte[]> pictures, out object office, out ImageData near)
        {
            near = null;
            paper = null;
            Fields = 0;
            office = null;
            pdf = null;
            pictures = new List<byte[]>();
            string err = Ensure(ct);
            if (err != null) return err;
            lock (opLock)
            {
                Reveal();
                Busy(true);
                object res;
                try
                {
                    ArmEvents(ct);
                    CdpCall("Emulation.setScrollbarsHidden", Json.O("hidden", true), 10000, ct, out res);
                    err = CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", 1500, "height", 1000, "deviceScaleFactor", 1, "mobile", false), ct, out res);
                    if (err != null) return err;
                    err = Arrive(url, ct);
                    if (err != null) return err;
                    if (userDialogOpen) return "the page opened a dialog that waits for an answer (\"" + userDialogText + "\"), so it can't be checked";
                    err = CdpCall("Runtime.evaluate", Json.O("expression", "(" + PageScript.Paper + ")()", "awaitPromise", true, "returnByValue", true), 60000, ct, out res);
                    if (err != null) return err;
                    paper = Json.Get(res, "result", "value");
                    if (!(paper is Dictionary<string, object>)) return "the page could not be checked: " + (Json.Str(res, "exceptionDetails", "exception", "description") ?? "it gave no answer").Split('\n')[0];
                    int across = 1500;
                    foreach (object one in Json.List(paper, "sheets") ?? new List<object>()) across = Math.Max(across, (int)Math.Min(8000, Math.Ceiling(Json.Num(one, "w") - 0.01)));
                    if (across > 1500 && CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", across, "height", 1000, "deviceScaleFactor", 1, "mobile", false), ct, out res) == null
                        && CdpCall("Runtime.evaluate", Json.O("expression", "(" + PageScript.Paper + ")()", "awaitPromise", true, "returnByValue", true), 60000, ct, out res) == null && Json.Get(res, "result", "value") is Dictionary<string, object>) paper = Json.Get(res, "result", "value");
                    if (Json.Bool(paper, "flow")) OnSheet(ct);
                    err = CdpCall("Runtime.evaluate", Json.O("expression", "(" + PageScript.Check + ")(false," + Json.Write(close ?? "") + ")", "awaitPromise", true, "returnByValue", true), 60000, ct, out res);
                    if (err != null) return err;
                    PageLook look = new PageLook(across, false, Json.Get(res, "result", "value") ?? Json.O());
                    looks.Add(look);
                    List<object> sheets = Json.List(paper, "sheets") ?? new List<object>();
                    bool whole = sheets.Count == 0;
                    if (whole && save == ".png" && CdpCall("Runtime.evaluate", Json.O("expression", WholePage, "returnByValue", true), 20000, ct, out res) == null)
                    {
                        object one = Json.Get(res, "result", "value");
                        if (Json.Num(one, "w") >= 8 && Json.Num(one, "h") >= 8) sheets.Add(one);
                    }
                    string failed = null;
                    Func<double, double, double, double, double, string, byte[]> grab = delegate(double x, double y, double wide, double high, double scale, string format)
                    {
                        object pic;
                        Dictionary<string, object> a = Json.O("format", format, "captureBeyondViewport", true, "clip", Json.O("x", x, "y", y, "width", wide, "height", high, "scale", scale));
                        if (format == "jpeg") a["quality"] = 90;
                        failed = CdpCall("Page.captureScreenshot", a, 90000, ct, out pic);
                        string data = failed == null ? Json.Str(pic, "data") : null;
                        return string.IsNullOrEmpty(data) ? null : Convert.FromBase64String(data);
                    };
                    if (sheets.Count > 0)
                    {
                        look.Papers = new List<double[]>();
                        for (int i = 0; i < sheets.Count && i < 24; i++) look.Papers.Add(new[] { Json.Num(sheets[i], "x"), Json.Num(sheets[i], "y"), Json.Num(sheets[i], "w"), Json.Num(sheets[i], "h") });
                        look.Shoot(delegate(double x, double y, double wide, double high, double scale)
                        {
                            byte[] d = grab(x, y, wide, high, scale, "jpeg");
                            if (d == null) return null;
                            using (MemoryStream ms = new MemoryStream(d)) using (Image img = Image.FromStream(ms)) return new Bitmap(img);
                        });
                        if (failed != null) return failed;
                    }
                    double[] at = save == null ? Box(Json.List(look.Found, "close")) : null;
                    if (at != null)
                    {
                        double x0 = Math.Max(0, at[0] - 24), y0 = Math.Max(0, at[1] - 24), wide = Math.Min(Math.Max(across - x0, 40), Math.Max(at[2] + 48, 320)), high = Math.Min(Math.Max(at[3] + 48, 200), 1600);
                        byte[] d = grab(x0, y0, wide, high, Math.Min(2, 1500 / Math.Max(wide, high)), "jpeg");
                        if (d != null) using (MemoryStream ms = new MemoryStream(d)) using (Image img = Image.FromStream(ms)) using (Bitmap b = new Bitmap(img)) near = ImageTools.Encode(b, 1500);
                    }
                    if (save == ".png")
                    {
                        if (sheets.Count == 0) return "the page is empty, so there is no picture to save";
                        double scale = Json.Bool(paper, "mm") ? 300 / 96.0 : 1;
                        bool clear = !whole && CdpCall("Runtime.evaluate", Json.O("expression", "[...document.querySelectorAll('.sheet,.slide')].every(e=>{const c=getComputedStyle(e);return c.backgroundImage!=='none'||!/^rgba\\(.*, 0\\)$|^transparent$/.test(c.backgroundColor)})", "returnByValue", true), 10000, ct, out res) == null && true.Equals(Json.Get(res, "result", "value"));
                        if (clear) CdpCall("Emulation.setDefaultBackgroundColorOverride", Json.O("color", Json.O("r", 0, "g", 0, "b", 0, "a", 0)), 10000, ct, out res);
                        try
                        {
                        foreach (double[] p in look.Papers)
                        {
                            double s = Math.Min(scale, Math.Min(12000 / Math.Max(p[2], p[3]), Math.Sqrt(90e6 / (p[2] * p[3]))));
                            byte[] d = grab(p[0], p[1], p[2], p[3], s, "png");
                            if (d == null) return failed ?? "the picture could not be made";
                            pictures.Add(d);
                        }
                        }
                        finally { if (clear) CdpCall("Emulation.setDefaultBackgroundColorOverride", Json.O(), 10000, ct, out res); }
                    }
                    if (save == ".pptx" || save == ".docx") return Office(save, art, ct, out office);
                    if (save == ".pdf" || sheets.Count == 0)
                    {
                        List<object> blanks = null;
                        if (save == ".pdf") blanks = CdpCall("Runtime.evaluate", Json.O("expression", "(" + OfficeScript.Blanks + ")()", "returnByValue", true), 20000, ct, out res) == null ? Json.Get(res, "result", "value") as List<object> : null;
                        err = Print(ct, out pdf);
                        if (err == null) err = Number(ref pdf, ct);
                        if (err != null) return err;
                        if (save == ".pdf")
                        {
                            try { pdf = MinGent.Workspace.PdfFinish.Make(pdf, blanks, null, out Fields); }
                            catch (Exception ex) { if (blanks != null && blanks.Count > 0) return "the form fields could not be put into the PDF (" + ex.Message + ")"; }
                        }
                    }
                    return null;
                }
                finally
                {
                    CancelToken last = new CancelToken();
                    CdpCall("Emulation.setEmulatedMedia", Json.O("media", ""), last, out res);
                    CdpCall("Emulation.setScrollbarsHidden", Json.O("hidden", false), last, out res);
                    CdpCall("Emulation.clearDeviceMetricsOverride", Json.O(), last, out res);
                    string none;
                    if (BackstageWanted != null) Ui(delegate(Pending p) { wv.Reload(); p.Ok(null); }, 4000, last, out none);
                    Busy(false);
                }
            }
        }

        public int Fields;

        public string Paged(string file, CancelToken ct, out byte[] pdf)
        {
            pdf = null;
            string err = Ensure(ct);
            if (err != null) return err;
            lock (opLock)
            {
                Reveal();
                Busy(true);
                object res;
                try
                {
                    ArmEvents(ct);
                    AllowFolder(Path.GetDirectoryName(file));
                    CdpCall("Emulation.setEmulatedMedia", Json.O("media", "print"), 10000, ct, out res);
                    err = CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", 1400, "height", 1000, "deviceScaleFactor", 1, "mobile", false), ct, out res);
                    if (err == null) err = Arrive(new Uri(file).AbsoluteUri, ct);
                    if (err != null) return err;
                    if (userDialogOpen) return "the page opened a dialog";
                    CdpCall("Runtime.evaluate", Json.O("expression", "Promise.race([Promise.resolve(ready),new Promise(r=>setTimeout(r,8000))]).then(()=>1)", "awaitPromise", true, "returnByValue", true), 15000, ct, out res);
                    bool heads = CdpCall("Runtime.evaluate", Json.O("expression", "typeof room==='function'?room():0", "returnByValue", true), 10000, ct, out res) == null && Json.Num(res, "result", "value") > 0;
                    err = Print(ct, out pdf);
                    if (err != null || !heads) return err;
                    int n = MinGent.Workspace.PdfSource.Read(pdf, "pages.pdf", 1).Pages.Count;
                    if (CdpCall("Runtime.evaluate", Json.O("expression", "heads(" + n + ")", "returnByValue", true), 15000, ct, out res) != null) return null;
                    byte[] over;
                    if (Print(ct, out over) == null) try { pdf = MinGent.Workspace.PdfFinish.Over(pdf, over); } catch (Exception) { }
                    return null;
                }
                finally
                {
                    CancelToken last = new CancelToken();
                    CdpCall("Emulation.setEmulatedMedia", Json.O("media", ""), last, out res);
                    CdpCall("Emulation.clearDeviceMetricsOverride", Json.O(), last, out res);
                    string none;
                    if (BackstageWanted != null) Ui(delegate(Pending p) { wv.Reload(); p.Ok(null); }, 4000, last, out none);
                    Busy(false);
                }
            }
        }

        string Print(CancelToken ct, out byte[] pdf)
        {
            object res;
            pdf = null;
            bool faded = CdpCall("Runtime.evaluate", Json.O("expression", "(" + OfficeScript.Fade + ")(1)", "awaitPromise", true, "returnByValue", true), 20000, ct, out res) == null && Json.Num(res, "result", "value") > 0;
            string err = CdpCall("Page.printToPDF", Json.O("printBackground", true, "preferCSSPageSize", true, "generateTaggedPDF", true, "generateDocumentOutline", true), 90000, ct, out res);
            object none;
            if (faded) CdpCall("Runtime.evaluate", Json.O("expression", "(" + OfficeScript.Fade + ")(0)", "awaitPromise", true, "returnByValue", true), 10000, ct, out none);
            if (err != null) return err;
            string data = Json.Str(res, "data");
            if (string.IsNullOrEmpty(data)) return "the PDF could not be made";
            pdf = Convert.FromBase64String(data);
            return null;
        }

        string Number(ref byte[] pdf, CancelToken ct)
        {
            object res;
            List<object> wanted = CdpCall("Runtime.evaluate", Json.O("expression", "(" + OfficeScript.Contents + ")()", "returnByValue", true), 10000, ct, out res) == null ? Json.Get(res, "result", "value") as List<object> : null;
            if (wanted == null || wanted.Count == 0) return null;
            string was = null;
            for (int turn = 0; turn < 3; turn++)
            {
                if (pdf == null) { string e = Print(ct, out pdf); if (e != null) return e; }
                Dictionary<string, object> at;
                try { at = MinGent.Workspace.PdfFinish.Places(pdf); }
                catch (Exception) { return null; }
                string now = Json.Write(at);
                if (at.Count == 0 || now == was || CdpCall("Runtime.evaluate", Json.O("expression", "(" + OfficeScript.Contents + ")(" + now + ")", "returnByValue", true), 10000, ct, out res) != null) return null;
                was = now;
                string err = Print(ct, out pdf);
                if (err != null) return err;
            }
            return null;
        }

        void OnSheet(CancelToken ct)
        {
            object res;
            List<object> z = CdpCall("Runtime.evaluate", Json.O("expression", "(" + OfficeScript.Page + ")()", "returnByValue", true), 10000, ct, out res) == null ? Json.List(res, "result", "value") : null;
            CdpCall("Emulation.setEmulatedMedia", Json.O("media", "print"), 10000, ct, out res);
            if (z != null && z.Count == 6) CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", (int)Math.Round(Math.Max(200, Json.Num(z[0]) - Json.Num(z[3]) - Json.Num(z[5]))), "height", 1200, "deviceScaleFactor", 1, "mobile", false), ct, out res);
            CdpCall("Runtime.evaluate", Json.O("expression", "new Promise(r=>setTimeout(r,250))", "awaitPromise", true), ct, out res);
        }

        string Office(string save, OfficeArt art, CancelToken ct, out object office)
        {
            office = null;
            object res;
            if (save == ".docx")
            {
                byte[] none = null;
                Number(ref none, ct);
                OnSheet(ct);
            }
            string err = CdpCall("Runtime.evaluate", Json.O("expression", "(" + OfficeScript.Read + ")(" + Json.Write(save == ".pptx" ? "deck" : "paper") + ")", "awaitPromise", true, "returnByValue", true), 90000, ct, out res);
            if (err != null) return err;
            string text = Json.Str(res, "result", "value");
            if (text == null) return "the page could not be read for " + save + ": " + (Json.Str(res, "exceptionDetails", "exception", "description") ?? "it gave no answer").Split('\n')[0];
            office = Json.TryParse(text);
            List<object> snaps = Json.List(office, "snaps") ?? new List<object>();
            if (snaps.Count > 0)
            {
                CdpCall("Emulation.setDefaultBackgroundColorOverride", Json.O("color", Json.O("r", 0, "g", 0, "b", 0, "a", 0)), 10000, ct, out res);
                try
                {
                    foreach (object n in snaps)
                    {
                        if (ct.IsCancelled) return "Stopped.";
                        int id = (int)Json.Num(n);
                        if (CdpCall("Runtime.evaluate", Json.O("expression", "(" + OfficeScript.Alone + ")(" + id + ")", "returnByValue", true), 10000, ct, out res) != null) continue;
                        List<object> at = Json.List(res, "result", "value");
                        if (at == null || at.Count < 4) continue;
                        double w = Json.Num(at[2]), h = Json.Num(at[3]), s = Math.Min(3, Math.Sqrt(14e6 / Math.Max(1, w * h)));
                        object pic;
                        if (CdpCall("Page.captureScreenshot", Json.O("format", "png", "captureBeyondViewport", true, "clip", Json.O("x", Json.Num(at[0]), "y", Json.Num(at[1]), "width", w, "height", h, "scale", s)), 60000, ct, out pic) != null) continue;
                        string data = Json.Str(pic, "data");
                        if (!string.IsNullOrEmpty(data)) art.Snaps[id] = Convert.FromBase64String(data);
                    }
                }
                finally { CdpCall("Emulation.setDefaultBackgroundColorOverride", Json.O(), 10000, ct, out res); }
            }
            object tree;
            string frame = CdpCall("Page.getResourceTree", Json.O(), 10000, ct, out tree) == null ? Json.Str(tree, "frameTree", "frame", "id") : null;
            if (frame != null) foreach (object u in Json.List(office, "far") ?? new List<object>())
            {
                string url = u as string;
                object got;
                if (url == null || CdpCall("Page.getResourceContent", Json.O("frameId", frame, "url", url), 20000, ct, out got) != null || !Json.Bool(got, "base64Encoded")) continue;
                art.Loaded[url] = Convert.FromBase64String(Json.Str(got, "content"));
            }
            return null;
        }

        static double[] Box(List<object> l)
        {
            if (l == null || l.Count < 4) return null;
            return new[] { Json.Num(l[0]), Json.Num(l[1]), Json.Num(l[2]), Json.Num(l[3]) };
        }
    }
}
