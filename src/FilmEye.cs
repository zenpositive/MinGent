using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    partial class EditMediaTool
    {
        internal sealed class Blot
        {
            public int Scene;
            public string Text;
            public double Ratio = 99, Need = 3, Share;
            public bool Crossed, Face, Said;
            public string Where, On;
        }

        const int ActW = 48, ActH = 27, FineW = 192, FineH = 108;

        internal static double[] Moves(List<byte[]> greys)
        {
            double[] sum = new double[ActW * ActH];
            int[] rest = new int[FineW * FineH];
            for (int k = 1; k < greys.Count; k += 2)
            {
                byte[] a = greys[k - 1], b = greys[k];
                double best = 1e9;
                int bx = 0, by = 0;
                for (int dy = -8; dy <= 8; dy++)
                    for (int dx = -10; dx <= 10; dx++)
                    {
                        long s = 0;
                        int n = 0;
                        for (int y = Math.Max(0, dy); y < FineH + Math.Min(0, dy); y += 3)
                            for (int x = Math.Max(0, dx); x < FineW + Math.Min(0, dx); x += 3) { s += Math.Min(40, Math.Abs(a[y * FineW + x] - b[(y - dy) * FineW + x - dx])); n++; }
                        double v = s / (double)n + 0.01 * (Math.Abs(dx) + Math.Abs(dy));
                        if (v < best) { best = v; bx = dx; by = dy; }
                    }
                for (int y = 0; y < FineH; y++)
                    for (int x = 0; x < FineW; x++)
                    {
                        int u = Math.Max(0, Math.Min(FineW - 1, x - bx)), v = Math.Max(0, Math.Min(FineH - 1, y - by));
                        rest[y * FineW + x] = Math.Abs(a[y * FineW + x] - b[v * FineW + u]);
                    }
                for (int y = 2; y < FineH - 2; y++)
                    for (int x = 2; x < FineW - 2; x++)
                    {
                        int s = 0;
                        for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) s += rest[(y + j) * FineW + x + i];
                        double v = s / 25.0 - best * 1.5;
                        if (v > 0) sum[y / 4 * ActW + x / 4] += v;
                    }
            }
            double top = 0;
            foreach (double v in sum) top = Math.Max(top, v);
            if (top < 40) return new double[ActW * ActH];
            for (int i = 0; i < sum.Length; i++) sum[i] = Math.Max(0, sum[i] / top - 0.1) / 0.9;
            return sum;
        }

        static double[] Act(MediaPlan.Clip c)
        {
            double long_ = c.Length * c.Speed;
            string key = "act|" + Mark(c, c.From, long_);
            double[] had;
            if (Kept(key, out had)) return had;
            List<byte[]> greys = new List<byte[]>();
            List<double[]> faces = new List<double[]>();
            Scaler scaler = new Scaler();
            using (Bitmap small = new Bitmap(FineW, FineH, PixelFormat.Format32bppRgb))
            using (VideoSource v = new VideoSource(c.Path, c.From, c.Info))
                foreach (double p in long_ < 1.5 ? new[] { 0.1, 0.6 } : new[] { 0.08, 0.35, 0.62, 0.88 })
                    for (int k = 0; k < 2; k++)
                    {
                        double t = c.From + Math.Min(long_ - 0.05, long_ * p + k * 0.2);
                        Bitmap f = v.At(t);
                        if (f == null) break;
                        bool turn = v.Rotation == 90 || v.Rotation == 270;
                        scaler.Put(f, v.Rotation, new RectangleF(0, 0, turn ? f.Height : f.Width, turn ? f.Width : f.Height), small, new RectangleF(0, 0, FineW, FineH), new Rectangle(0, 0, FineW, FineH), 1);
                        int[] px = Pixels(small);
                        byte[] g = new byte[px.Length];
                        for (int i = 0; i < px.Length; i++) g[i] = (byte)(((px[i] >> 16 & 255) * 54 + (px[i] >> 8 & 255) * 183 + (px[i] & 255) * 19) >> 8);
                        greys.Add(g);
                        if (k == 0) using (Bitmap up = Upright(f, v.Rotation, 960)) faces.AddRange(Faces.In(up));
                    }
            if (greys.Count % 2 == 1) greys.RemoveAt(greys.Count - 1);
            double[] act = Moves(greys);
            foreach (double[] r in faces)
                for (int y = 0; y < ActH; y++)
                    for (int x = 0; x < ActW; x++)
                    {
                        double u = (x + 0.5) / ActW, w = (y + 0.5) / ActH;
                        if (u > r[0] - 0.25 * r[2] && u < r[0] + 1.25 * r[2] && w > r[1] - 0.55 * r[3] && w < r[1] + 1.2 * r[3]) act[y * ActW + x] = 2;
                        else if (u > r[0] - 0.9 * r[2] && u < r[0] + 1.9 * r[2] && w >= r[1] + 1.2 * r[3] && w < r[1] + 6 * r[3]) act[y * ActW + x] = Math.Max(act[y * ActW + x], 0.5);
                    }
            Keep(key, act);
            return act;
        }

        static Dictionary<string, object> Acted(MediaPlan plan, MediaPlan.Clip c)
        {
            double[] act = Act(c), r = null;
            double ar = c.Info.ShownWidth / (double)c.Info.ShownHeight, want = plan.Width / (double)plan.Height;
            if (c.View != null && c.View[0].Length == 4)
            {
                double[] a = c.View[0], b = c.View[c.View.Length - 1];
                r = new double[4];
                for (int i = 0; i < 4; i++) r[i] = (a[i] + b[i]) / 2;
            }
            else
            {
                bool bars = c.Fit == "contain" || c.Fit == "blur";
                double w = bars ? Math.Max(1, want / ar) : Math.Min(1, want / ar), h = bars ? Math.Max(1, ar / want) : Math.Min(1, ar / want);
                r = new[] { 0.5 - w / 2, 0.5 - h / 2, w, h };
            }
            int gw = want > 1.2 ? 48 : want < 0.83 ? 27 : 36, gh = want > 1.2 ? 27 : want < 0.83 ? 48 : 36;
            char[] s = new char[gw * gh];
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    double u = r[0] + (x + 0.5) / gw * r[2], v = r[1] + (y + 0.5) / gh * r[3], n = u < 0 || v < 0 || u >= 1 || v >= 1 ? 0 : act[(int)(v * ActH) * ActW + (int)(u * ActW)];
                    s[y * gw + x] = (char)('0' + (n > 1.5 ? 9 : (int)Math.Round(n * 8)));
                }
            return Json.O("w", gw, "h", gh, "v", new string(s));
        }

        static readonly Dictionary<string, string> Generated = new Dictionary<string, string>
        {
            { "worn", "the typeface of every generated page; another one through fonts, with a reason for this subject" },
            { "letter", "a letter in a box stands in for a logo; the real logo, or the name written out" },
            { "violet", "indigo and violet are what generated designs wear; a colour of the subject itself" },
            { "tones", "words in four or more colours; black or white, and at most one accent" },
            { "same", "every text comes in the same way, up from below and fading, the best known movement of generated films. One stands there with the cut (film.set), another rises out of a mask (film.split with mask: true) or grows out of the thing it belongs to, most simply stay" },
            { "tint", "one coloured or slanted word in a headline is the first sign of a generated design; the whole line in one colour" },
            { "edge", "words that touch the edge of their own box. They need room on every side, about half the height of a letter or more" },
            { "plate", "words in a box on a photograph, like a label stuck on a slide. The box goes, the words get far bigger and stand on a calm part of the picture, which may get darker towards that side" },
            { "pill", "words in pills; set them as plain words, bigger, beside the thing they name" },
            { "glow", "glow; leave it out" },
            { "gradient", "a colour gradient fills the picture; a real photograph or one flat clear colour instead" },
            { "caps", "labels in capitals; write them the way people write, with a capital only at the beginning" },
            { "track", "a small line in spaced capitals, the best known sign of a generated design; write it like the rest, or leave it out" }
        };

        sealed class Ground
        {
            public string Dull;
            public int Seen, Empty, Main = -1;
            public double Least = 1, Flat, Cover = 1;
        }

        static void Oklab(double r, double g, double b, out double light, out double chroma)
        {
            r = Linear[(int)r]; g = Linear[(int)g]; b = Linear[(int)b];
            double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0), m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0), s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
            double u = 1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s, v = 0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s;
            light = 0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s;
            chroma = Math.Sqrt(u * u + v * v);
        }

        internal static void Grounds(int[] bare, int W, int H, out string dull, out double things, out int main, out double flat)
        {
            int step = Math.Max(1, W / 480), n = 0;
            int[] tally = new int[4096];
            List<int> px = new List<int>();
            for (int y = step / 2; y < H; y += step) for (int x = step / 2; x < W; x += step) { int c = bare[y * W + x]; px.Add(c); tally[(c >> 20 & 15) << 8 | (c >> 12 & 15) << 4 | c >> 4 & 15]++; n++; }
            dull = null;
            main = -1;
            flat = 0;
            for (int k = 0; k < 4; k++)
            {
                int top = 0;
                for (int i = 1; i < tally.Length; i++) if (tally[i] > tally[top]) top = i;
                double r = 0, g = 0, b = 0;
                int m = 0;
                foreach (int c in px) if (((c >> 20 & 15) << 8 | (c >> 12 & 15) << 4 | c >> 4 & 15) == top) { r += c >> 16 & 255; g += c >> 8 & 255; b += c & 255; m++; }
                if (m == 0) break;
                int mean = (int)(r / m) << 16 | (int)(g / m) << 8 | (int)(b / m), had = px.Count;
                px.RemoveAll(delegate(int c) { return Far(c, mean) < 14; });
                double share = (had - px.Count) / (double)n, light, chroma;
                if (k == 0) flat = share;
                if (share < 0.05) break;
                if (k == 0 && share > 0.3)
                {
                    main = mean;
                    Oklab(r / m, g / m, b / m, out light, out chroma);
                    if (share > 0.6 && (light >= 0.17 && light < 0.52 && chroma < 0.1 || light < 0.17 && chroma > 0.03 || light > 0.8 && light < 0.965 && chroma > 0.012 && chroma < 0.06)) dull = "#" + mean.ToString("X6");
                }
                Array.Clear(tally, 0, tally.Length);
                foreach (int c in px) tally[(c >> 20 & 15) << 8 | (c >> 12 & 15) << 4 | c >> 4 & 15]++;
            }
            things = px.Count / (double)n;
        }

        static void Stands(FilmJob job, ReelPage page)
        {
            string how = page.Get("Film.plan(10," + (int)Math.Ceiling(job.Plan.Total * 10) + ")") as string ?? "";
            List<string> l = new List<string>();
            int from = 0;
            for (int i = 0; i <= how.Length; i++)
            {
                if (i < how.Length && (how[i] == '0' || i + 1 < how.Length && how[i + 1] == '0' && (i == 0 || how[i - 1] == '0'))) continue;
                double a = from / 10.0, b = i / 10.0;
                if (b - a >= (from == 0 ? 1.6 : 3.4)) l.Add(Clock(a) + " to " + Clock(b));
                from = i + 1;
            }
            if (l.Count > 0) job.Faults.Add("nothing moves in the picture from " + string.Join(", ", l.ToArray()) + ". Something has to live there: the next part arrives earlier, the camera goes closer, or this part gets shorter");
        }

        internal static double[] Broad(Bitmap b)
        {
            const int cols = 24, rows = 11;
            int[] p = Pixels(b);
            double[] sum = new double[cols * rows * 3];
            int[] n = new int[cols * rows];
            int most = b.Height * 11 / 14;
            for (int y = 0; y < most; y += 2)
                for (int x = 0; x < b.Width; x += 2)
                {
                    int c = p[y * b.Width + x], k = Math.Min(rows - 1, y * rows / most) * cols + x * cols / b.Width;
                    sum[k * 3] += c >> 16 & 255; sum[k * 3 + 1] += c >> 8 & 255; sum[k * 3 + 2] += c & 255;
                    n[k]++;
                }
            for (int i = 0; i < n.Length; i++)
            {
                double[] rgb = new double[3];
                for (int c = 0; c < 3; c++) { double v = sum[i * 3 + c] / Math.Max(1, n[i]) / 255; rgb[c] = v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
                double l = Math.Pow(0.4122214708 * rgb[0] + 0.5363325363 * rgb[1] + 0.0514459929 * rgb[2], 1 / 3.0), m = Math.Pow(0.2119034982 * rgb[0] + 0.6806995451 * rgb[1] + 0.1073969566 * rgb[2], 1 / 3.0), s = Math.Pow(0.0883024619 * rgb[0] + 0.2817188376 * rgb[1] + 0.6299787005 * rgb[2], 1 / 3.0);
                sum[i * 3] = 0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s;
                sum[i * 3 + 1] = 1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s;
                sum[i * 3 + 2] = 0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s;
            }
            return sum;
        }

        internal static double Changed(double[] a, double[] b)
        {
            int n = 0;
            for (int i = 0; i < a.Length; i += 3)
            {
                double x = a[i] - b[i], y = a[i + 1] - b[i + 1], z = a[i + 2] - b[i + 2];
                if (x * x + y * y + z * z > 0.0036) n++;
            }
            return n * 3.0 / a.Length;
        }

        static void Stays(FilmJob job, ReelPage page, List<Bitmap> shots, List<double> times)
        {
            List<string> l = new List<string>(), heap = new List<string>();
            Dictionary<int, int> piled = new Dictionary<int, int>();
            foreach (object o in (page == null ? null : page.Get("Film.piled()") as List<object>) ?? new List<object>()) { List<object> x = o as List<object>; if (x != null && x.Count > 1) piled[Px(x[0])] = Px(x[1]); }
            for (int s = 0; s < job.Scenes.Count; s++)
            {
                if (!Own(job, s) || job.Scenes[s].Length < 14) continue;
                int begins;
                if (piled.TryGetValue(s, out begins)) { if (begins > 3) heap.Add(job.No(s) + ", with " + begins + " at once"); continue; }
                double[] first = null;
                double from = 0, last = 0;
                for (int i = 0; i <= times.Count; i++)
                {
                    if (i < times.Count && (At(job, times[i]) != s || Playing(job, times[i]))) continue;
                    double[] now = i < times.Count ? Broad(shots[i]) : null;
                    if (now != null && first != null && Changed(first, now) < 0.3) { last = times[i]; continue; }
                    if (first != null && last - from >= 12) l.Add(job.No(s) + " from " + Clock(from) + " to " + Clock(last));
                    first = now;
                    if (now != null) from = last = times[i];
                }
            }
            if (heap.Count > 0) job.Faults.Add("nothing is ever seen from close, because the pile begins big: clip " + Some(heap) + ". It begins with one alone ([[0, 1], [1.8, ...], ...]), so close that it fills the picture and its surface is seen; then the first figure falls in, and every step goes further back. At the end the name or the last word gets the picture for itself");
            if (l.Count > 0) job.Faults.Add("the picture stays the same, only small things change in it: clip " + Some(l) + ". Nobody watches that for so long. Change the distance: the camera goes to what is spoken of until it fills the picture (film.view), then back to the whole, or most of the picture changes with the words");
        }

        static void Card(FilmJob job, List<Bitmap> shots)
        {
            if (job.Scenes.Count < 2 || shots.Count == 0 || job.Gif || job.Plan.AudioOnly) return;
            Scene s = job.Scenes[job.Scenes.Count - 1];
            if (s.Image != null || s.Clip != null || s.Overs.Count > 0 || s.Script != null || s.Length > 12) return;
            string dull;
            double things, flat;
            int main;
            Bitmap b = shots[shots.Count - 1];
            Grounds(Pixels(b), b.Width, b.Height, out dull, out things, out main, out flat);
            if (flat < 0.82 || things > 0.1) return;
            job.Faults.Insert(0, "the film ends on an empty card with text, clip " + job.No(job.Scenes.Count - 1) + ". The last shot stays instead, for a second or two, with these words over it: a recording, a photograph or the finished picture of the film, with text in the same clip (unless the user asked for a card)");
        }

        static void Missed(ToolContext ctx, FilmJob job)
        {
            List<string> had = ctx.Session.TheirPhotos;
            if (had.Count < 4 || job.Scenes.Count < 3) return;
            StringBuilder all = new StringBuilder();
            Action<string> add = delegate(string x) { if (x != null) all.Append(x).Append('\n'); };
            Action<string> page = delegate(string x) { if (x != null && File.Exists(x)) add(File.ReadAllText(x)); };
            foreach (Scene s in job.Scenes)
            {
                add(s.Image); add(s.Second); page(s.Page); page(s.Top);
                if (s.Clip != null) add(s.Clip.Path);
                if (s.Under != null) foreach (MediaPlan.Clip c in s.Under) add(c.Path);
                foreach (Over o in s.Overs) { page(o.Page); if (o.Scene != null) { add(o.Scene.Image); if (o.Scene.Clip != null) add(o.Scene.Clip.Path); } }
            }
            string text = all.ToString();
            Predicate<string> there = delegate(string n) { return text.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0; };
            List<string> gone = had.FindAll(delegate(string p) { string n = Path.GetFileName(p); return !there(n) && !there(n.Replace(" ", "%20")) && !there(Uri.EscapeDataString(n)); });
            if (gone.Count == 0 || gone.Count > Math.Max(1, had.Count / 5)) return;
            job.Faults.Add((gone.Count == 1 ? "one" : gone.Count.ToString(CultureInfo.InvariantCulture)) + " of the user's " + had.Count + " photos " + (gone.Count == 1 ? "is" : "are") + " not in the film: " + string.Join(", ", gone.ConvertAll<string>(Path.GetFileName).ToArray()) + ". People miss their own pictures. Put " + (gone.Count == 1 ? "it" : "them") + " in where " + (gone.Count == 1 ? "it belongs" : "they belong") + " in time, unless the user said to choose");
        }

        static readonly Regex Lengths = new Regex(@"(?<![\d.,:])(\d{1,3}(?:[.,]\d)?)\s*-?\s*(?:(s|secs?|seconds?|sek|sekunn\w*|sekunti\w*|sekunden?|segundos?|secondes?)|(mins?|minutes?|minuut\w*|minuten|minutos?))(?![\p{L}\d])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static double Asked(ToolContext ctx, out bool most)
        {
            most = false;
            Msg m = ctx.Session.Request();
            string text = m == null ? "" : Regex.Replace(m.Text ?? "", @"([A-Za-z]:\\|https?://|www\.)\S+", " ");
            MatchCollection all = Lengths.Matches(text);
            if (all.Count != 1) return 0;
            string before = text.Substring(0, all[0].Index);
            if (Regex.IsMatch(before, @"\b(first|last|after|at|every|each|from|to|by|ago|ensimm\w*|viimei\w*|joka|jälkeen|kohdasta|erste\w*|letzte\w*|nach|min\w*\.?|at least|vähintään|mindestens)\s*$", RegexOptions.IgnoreCase)) return 0;
            most = Regex.IsMatch(before, @"\b(under|below|max\w*|at most|up to|no more than|less than|within|alle|enintään|höchstens|unter)\.?\s*$", RegexOptions.IgnoreCase);
            double n = double.Parse(all[0].Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) * (all[0].Groups[3].Success ? 60 : 1);
            return n < 8 || n > 900 ? 0 : n;
        }

        static void Lasts(ToolContext ctx, FilmJob job)
        {
            bool most;
            double want = Asked(ctx, out most), total = job.Plan.Total, over = 0, voice = 0, words = 0, rests = 0;
            foreach (Scene s in job.Scenes)
            {
                if (s.Voice == null) continue;
                voice += s.Voice.Seconds;
                words += Regex.Matches(s.Say, @"\S+").Count;
                rests += Regex.Matches(s.Say.Trim(), @"\n\s*\n").Count;
                if (s.Wished > 0) over += Math.Max(0, s.Lead + s.Voice.Seconds - s.Wished);
            }
            string head;
            if (want > 0)
            {
                over = total - want;
                if (!most && total < want * 0.6) { job.Faults.Insert(0, "the user asked for about " + want.ToString("0", CultureInfo.InvariantCulture) + " s, and the film lasts " + total.ToString("0", CultureInfo.InvariantCulture) + " s"); return; }
                if (total <= want * (most ? 1.02 : 1.15) + 0.5) return;
                head = "the user asked for " + (most ? "at most " : "about ") + want.ToString("0", CultureInfo.InvariantCulture) + " s, and the film lasts " + total.ToString("0", CultureInfo.InvariantCulture) + " s";
            }
            else if (over > 3 && over > voice * 0.12) head = "the voice needs " + over.ToString("0", CultureInfo.InvariantCulture) + " s more than the time you gave it";
            else return;
            if (words > 0 && voice > total * 0.5)
            {
                double speed = words / Math.Max(1, voice - rests), left = over - rests;
                head += ". Take " + (rests > 1 ? "the empty lines out of say, each of them is a second of rest" + (left > 1.5 ? ", and " : "") : "") + (rests > 1 && left <= 1.5 ? "" : Math.Max(4, Math.Round((rests > 1 ? left : over) * speed)).ToString("0", CultureInfo.InvariantCulture) + " of its " + words.ToString("0", CultureInfo.InvariantCulture) + " words");
            }
            job.Faults.Insert(0, head);
        }

        static void Dwells(FilmJob job)
        {
            if (job.Scenes.Count < 2 || job.Gif || Whole(job)) return;
            double most = job.Plan.Height > job.Plan.Width ? 6 : 8.5;
            List<string> l = new List<string>();
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Scene s = job.Scenes[i];
                bool still = s.Clip == null ? s.Kind == "picture" && s.Image != null : s.Clip.Kind == "image";
                if (still && s.Overs.Count == 0 && s.Length > most) l.Add(job.No(i) + " (" + s.Length.ToString("0", CultureInfo.InvariantCulture) + " s)");
            }
            if (l.Count > 0) job.Faults.Add("one photograph stays for a long time: clip " + Some(l) + ". Share out what is said over it: the next sentence gets another picture, or the same photo much closer (zoom 1.6 with focus), unless somebody asked for long, calm pictures");
        }

        static void Slides(FilmJob job, Dictionary<int, Ground> grounds)
        {
            List<int> run = new List<int>(), most = new List<int>();
            for (int i = 0; i < job.Scenes.Count; i++)
            {
                Ground g;
                if (!Own(job, i) || job.Scenes[i].Voice == null || !grounds.TryGetValue(i, out g) || g.Main < 0 || g.Cover < 0.6) { run.Clear(); continue; }
                if (run.Count > 0 && (Far(g.Main, grounds[run[0]].Main) > 20 || job.Scenes[i].Page == job.Scenes[run[run.Count - 1]].Page)) run.Clear();
                run.Add(i);
                if (run.Count > most.Count) most = new List<int>(run);
            }
            if (most.Count < 3) return;
            List<string> l = new List<string>();
            foreach (int i in most) l.Add(job.No(i).ToString(CultureInfo.InvariantCulture));
            string last = l[l.Count - 1];
            l.RemoveAt(l.Count - 1);
            job.Weak = true;
            job.Faults.Insert(0, "this is a slide show: clips " + string.Join(", ", l.ToArray()) + " and " + last + " each begin again on the same empty ground, and what was drawn before is gone. What can be filmed is seen in recordings instead (web_search with show: videos); for what can't, people follow one drawing far better: make them one page with all their texts in its say, in which things stay: each sentence adds or changes one thing (film.cue), one case turns into the next, and the camera goes close to what is spoken of. Nothing is filmed yet, so this costs little");
        }

        string StillWeak(FilmJob job, ReelPage page, MediaRender.Composer comp, InsetFeed feed, List<string> left, ref int pushed)
        {
            Dictionary<int, Ground> grounds = new Dictionary<int, Ground>();
            Dictionary<string, Blot> blots = new Dictionary<string, Blot>();
            List<double> times = new List<double>();
            Times(job, times, new List<string>(), 16);
            foreach (double t in times)
            {
                if (job.Stop()) return null;
                if (Settled(job, t) && Own(job, At(job, t))) using (Bitmap seen = Moment(job, page, comp, feed, t)) Look(job, page, comp, feed, t, seen, blots, grounds);
            }
            int had = job.Faults.Count;
            bool weak = job.Weak;
            job.Weak = false;
            Slides(job, grounds);
            Stands(job);
            foreach (Ground g in grounds.Values) g.Dull = null;
            Saw(job, new Dictionary<string, Blot>(), null, grounds);
            Worn(job, page.Get("Film.signs()") as List<object>);
            string said = job.Weak ? string.Join("\n- ", job.Faults.GetRange(0, job.Faults.Count - had).ToArray()) : null;
            job.Faults.RemoveRange(0, job.Faults.Count - had);
            job.Weak = weak;
            pushed = said != null ? pushed + 1 : 2;
            if (left != null)
            {
                List<string> crossed = new List<string>(), hard = new List<string>(), over = new List<string>();
                foreach (Blot b in blots.Values)
                {
                    if (b.Said && left.Contains("said")) over.Add(job.No(b.Scene) + " at \"" + OfficeXml.Short(b.Text, 44) + "\"");
                    if (b.Said || !left.Contains(b.Text)) continue;
                    string who = job.No(b.Scene) + " \"" + OfficeXml.Short(b.Text, 44) + "\"";
                    if (b.Crossed) crossed.Add(who + b.Where);
                    if (b.Ratio < b.Need) hard.Add(who + " " + b.Ratio.ToString("0.0", CultureInfo.InvariantCulture));
                }
                if (crossed.Count > 0) said = (said == null ? "" : said + "\n- ") + "a line or the edge of something runs through these words: clip " + Some(crossed);
                if (over.Count > 0) said = (said == null ? "" : said + "\n- ") + "what is drawn runs through the captions: clip " + Some(over) + (job.Under < 1e8 ? ". They reach up to y = " + Math.Round(job.Under) + " of " + job.Plan.Height + " px" : "") + ". Only a calm area of one colour goes on behind them";
                if (hard.Count > 0) said = (said == null ? "" : said + "\n- ") + "these words are hard to read, too close to the colour behind them (contrast 3 is the least): clip " + Some(hard);
            }
            return said;
        }

        static void Joined(FilmJob job)
        {
            List<string> l = new List<string>();
            foreach (Line x in job.Read)
            {
                if (x.Scene < 0 || x.Scene < job.Scenes.Count && job.Scenes[x.Scene].Script != null || !Regex.IsMatch(x.Text, @"\S\s?[\u00B7\u2022|]\s?\S|\S\s[\u2013\u2014]\s\S")) continue;
                string who = job.No(x.Scene) + " \"" + OfficeXml.Short(x.Text, 44) + "\"";
                if (!l.Contains(who)) l.Add(who);
            }
            if (l.Count > 0) job.Faults.Add("looks generated: words joined by a dot, a bar or a dash. The figure or name that counts gets big and the rest stands small beside it, or it is written the way people say it (unless the user wrote it so): clip " + Some(l));
        }

        static void Blank(FilmJob job, ReelPage page, MediaRender.Composer comp, InsetFeed feed)
        {
            if (job.Plan.Total < 3 || job.Gif) return;
            using (Bitmap b = Moment(job, page, comp, feed, 0))
            {
                string dull;
                double things, flat;
                int main;
                Grounds(Pixels(b), b.Width, b.Height, out dull, out things, out main, out flat);
                if (flat > 0.985) job.Faults.Insert(0, "the very first picture is empty, and that is the one people see before the film plays. What the film begins with stands there from second 0, big; nothing fades in at 0");
            }
        }

        static readonly Regex Slidy = new Regex(@"\b(slide ?shows?|slides|powerpoint|presentation|photo ?(?:film|album|book|video|montage)s?|(?:from|of|with) (?:my|our|these|those|the) (?:\w+ )?(?:photos|pictures|images)|infographic|animat\w+|motion graphics?|kinetic|typograph\w+|lyrics?|text(?:-| )only|whiteboard|cartoon|kuvaesity\w*|diaesity\w*|diasarja\w*|valokuv\w*|kuvistani|n\u00e4ist\u00e4 kuvista|animaati\w*|piirros\w*|diashow|bildershow|pr\u00e4sentation)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool WantsStills(ToolContext ctx)
        {
            if (ctx.Session.TheirPhotos.Count > 3) return true;
            foreach (Msg m in ctx.Session.History.ToArray()) if (m.Role == "user" && !m.Hidden && m.Text != null && Slidy.IsMatch(m.Text.Length > 6000 ? m.Text.Substring(0, 6000) : m.Text)) return true;
            return false;
        }

        static readonly Regex Runs = new Regex(@"<video\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static void Stands(FilmJob job)
        {
            if (job.Stills || job.Gif || job.Still || job.Plan.AudioOnly || job.Plan.Total < 8) return;
            double still = 0, all = 0;
            List<string> l = new List<string>();
            foreach (Scene s in job.Scenes)
            {
                double lasts = Math.Max(0, s.Length);
                all += lasts;
                bool moves = s.Script != null || s.Clip != null && (s.Clip.Kind == "video" || s.Clip.Frames != null) || s.Under != null && s.Under.Count > 0 || s.Kind == "page" && s.Page != null && File.Exists(s.Page) && (Runs.IsMatch(File.ReadAllText(s.Page)) || s.Voice != null);
                if (moves) continue;
                still += lasts;
                l.Add(s.No.ToString(CultureInfo.InvariantCulture));
            }
            if (all <= 0 || still < all * 0.45 || l.Count < 2) return;
            job.Weak = true;
            job.Faults.Insert(0, "this is a slide show: " + Math.Round(still) + " of its " + Math.Round(all) + " seconds are still pictures or cards with words (clip " + Some(l) + "). A film shows the thing itself in motion. Find videos of it (web_search with show: videos), look at them (edit_media with path) and cut their best shots together; every path takes an address. A still or a card stays only where it is stronger than any shot");
        }

        static void Unreal(FilmJob job)
        {
            if (job.Plan.Total < 20 || job.Plan.Insets.Count > 0 || !job.Scenes.Exists(delegate(Scene s) { return s.Voice != null; })) return;
            for (int i = 0; i < job.Scenes.Count; i++) if (!Own(job, i) || Regex.IsMatch(File.ReadAllText(job.Scenes[i].Page), @"<img|<image|<video|<canvas|data-photo|url\(\s*['""]?(?!#)", RegexOptions.IgnoreCase)) return;
            job.Faults.Add("nothing real is seen in the whole film. If people know from life what it is about, it begins and ends with the thing itself: a shot of it from a recording, or a picture in the page (<video src>, <img src>, both also take an address)");
        }

        static bool Own(FilmJob job, int i) { return i < job.Scenes.Count && job.Scenes[i].Kind == "page" && job.Scenes[i].Script == null; }

        static void Worn(FilmJob job, List<object> signs)
        {
            foreach (string k in new[] { "drawn", "veil", "cream" })
            {
                List<string> l = new List<string>();
                foreach (object o in signs ?? new List<object>())
                    if (Json.Str(o, "k") == k) l.Add(job.No(Json.Int(o, "scene")) + ": " + string.Join(", ", (Json.List(o, "what") ?? new List<object>()).ConvertAll<string>(Convert.ToString).ToArray()));
                if (l.Count == 0) continue;
                job.Weak = true;
                job.Faults.Insert(0, k == "drawn" ? "drawn in code, though everybody knows it from life, so it looks generated: clip " + Some(l) + ". Take it out. A plain area of colour with its label is enough for a room, a wall or the air outside, and a plain shape for what acts. What has to be seen as it is comes from a recording or a photograph (<video src>, <img src>, or <img data-photo=\"...\" data-cut> cut out along its outline). Unless the user asked for a drawing"
                    : k == "cream" ? "cream, beige and brown make it look generated, clip " + Some(l) + ". Words are real white or real black. The ground is white, a real black (#0c0c0d) or one clear full colour, and what is shown stands out from it: bread, wood, coffee and skin are warm, so it is a cool one or a neutral one. Lines and accents in one strong colour, or none (unless the user asked for these colours)"
                    : "a film of colour lies over the whole photograph, so it looks grey and tired, clip " + Some(l) + ". Take it off and let the photograph shine. Where words stand it gets darker only on that side (a gradient that ends in nothing), or the words go to a calm place");
            }
        }

        static void Saw(FilmJob job, Dictionary<string, Blot> blots, List<object> signs, Dictionary<int, Ground> grounds)
        {
            Worn(job, signs);
            List<string> flat = new List<string>(), thin = new List<string>();
            foreach (KeyValuePair<int, Ground> g in grounds)
            {
                if (g.Value.Dull != null) flat.Add(job.No(g.Key) + " " + g.Value.Dull);
                if (g.Value.Empty * 2 > g.Value.Seen) thin.Add(job.No(g.Key) + " (" + Math.Round(g.Value.Flat * 100) + " % one flat colour)");
            }
            if (thin.Count > 0) { job.Weak = true; job.Faults.Insert(0, "the picture is nearly empty: clip " + Some(thin) + ", with a few thin lines and small signs on it. That is a slide, and on a phone nobody sees it. The drawing itself fills the picture: two to four areas of full colour that reach its edges, the real thing cut open (the earth, the air, black space; the wall, the pipe, the water in it), what is spoken of two or three times as big and thick, and the camera close to it. When numbers are compared, what is counted is seen itself (film.pile with one thing cut out of its photograph), or the chart is the whole picture and not a small thing under a title: its bars or piles come up from the lower edge and share the full width, the tallest reaches the top, and the first amount is seen from so close that it fills the picture"); }
            if (flat.Count > 0) job.Faults.Add("the ground is a dull colour: clip " + Some(flat) + ". Take white, a real black or one clear full colour, best the one the film is about");
            List<string> hard = new List<string>(), crossed = new List<string>(), faces = new List<string>(), through = new List<string>();
            Dictionary<string, List<string>> on = new Dictionary<string, List<string>>();
            foreach (Blot b in blots.Values)
            {
                if (b.On != null) { if (!on.ContainsKey(b.On)) on[b.On] = new List<string>(); on[b.On].Add(job.No(b.Scene) + " \"" + OfficeXml.Short(b.Text, 44) + "\""); }
                if (b.Said && !job.Left.Contains("said")) job.Left.Add("said");
                if (b.Said) { through.Add(job.No(b.Scene) + " at \"" + OfficeXml.Short(b.Text, 44) + "\""); continue; }
                string who = job.No(b.Scene) + " \"" + OfficeXml.Short(b.Text, 44) + "\"";
                bool own = b.Scene >= job.Scenes.Count || job.Scenes[b.Scene].Kind == "page" && job.Scenes[b.Scene].Script == null;
                if (b.Ratio < b.Need) hard.Add(who + " " + b.Ratio.ToString("0.0", CultureInfo.InvariantCulture));
                if (b.Crossed && own) crossed.Add(who + b.Where);
                if ((b.Ratio < b.Need || b.Crossed) && own && !job.Left.Contains(b.Text)) job.Left.Add(b.Text);
                if (b.Face) faces.Add(who);
            }
            if (faces.Count > 0) job.Faults.Add("words lie over a face: clip " + Some(faces));
            foreach (KeyValuePair<string, List<string>> k in on) job.Faults.Add("words and " + k.Key + " lie on top of each other: clip " + Some(k.Value) + ". Keep that place free of words, or put it into another corner (place)");
            if (hard.Count > 0) job.Faults.Add("hard to read, too close to the colour behind them (contrast 3 is the least, 4.5 is good): clip " + Some(hard) + ". Another colour, or a calm place");
            if (through.Count > 0) job.Faults.Add("what is drawn runs through the captions: clip " + Some(through) + (job.Under < 1e8 ? ". They reach up to y = " + Math.Round(job.Under) + " of " + job.Plan.Height + " px. Lines, waves and small things end above that; only a calm area of one colour goes on behind them" : ". Keep their place free"));
            if (crossed.Count > 0) job.Faults.Add("a line or the edge of something runs through these words: clip " + Some(crossed) + ". Move one of the two");
            foreach (KeyValuePair<string, string> g in Generated)
            {
                List<string> l = new List<string>();
                foreach (object o in signs ?? new List<object>())
                    if (Json.Str(o, "k") == g.Key)
                        foreach (object w in Json.List(o, "what") ?? new List<object>()) l.Add(job.No(Json.Int(o, "scene")) + " \"" + w + "\"");
                if (l.Count > 0) job.Faults.Add("looks generated: " + g.Value + " (unless the user asked for it): clip " + Some(l));
            }
        }

        static void Look(FilmJob job, ReelPage page, MediaRender.Composer comp, InsetFeed feed, double t, Bitmap seen, Dictionary<string, Blot> blots, Dictionary<int, Ground> grounds)
        {
            List<object> texts = page.Get("Film.read(" + Sec(t) + ")") as List<object> ?? new List<object>();
            if (texts.Count > 0 && true.Equals(page.Get("Film.rain(" + Sec(t) + ")"))) texts = new List<object>();
            int at = At(job, t);
            if (texts.Count == 0 && (grounds == null || !Own(job, at))) return;
            page.Get("Film.bare(" + Sec(t) + ",1)");
            using (Bitmap bare = Moment(job, page, comp, feed, t))
            {
                int[] lines = PageAlone(job, page, t);
                List<double[]> people;
                page.Get("Film.bare(" + Sec(t) + ",2)");
                using (Bitmap marked = Moment(job, page, comp, feed, t))
                {
                    page.Get("Film.bare(" + Sec(t) + ",0)");
                    if (bare.Width != seen.Width || bare.Height != seen.Height || marked.Width != seen.Width || marked.Height != seen.Height) return;
                    people = Faces.In(bare);
                    lock (blots) Legible(Pixels(seen), Pixels(bare), Pixels(marked), seen.Width, seen.Height, texts, blots, Own(job, at) && !Playing(job, t) ? at : -1, lines != null && lines.Length == seen.Width * seen.Height ? lines : null);
                }
                if (grounds != null && Own(job, at) && !Playing(job, t))
                {
                    string dull;
                    double things, big = 0, all;
                    int main;
                    Grounds(Pixels(bare), bare.Width, bare.Height, out dull, out things, out main, out all);
                    foreach (object o in texts) { List<object> x = o as List<object>; if (x != null && x.Count > 7 && Px(x[0]) == at) big = Math.Max(big, Convert.ToDouble(x[7], CultureInfo.InvariantCulture)); }
                    lock (blots)
                    {
                        Ground g;
                        if (!grounds.TryGetValue(at, out g)) grounds[at] = g = new Ground();
                        if (g.Seen++ == 0) g.Main = main;
                        g.Cover = Math.Min(g.Cover, all);
                        if (dull != null) g.Dull = dull;
                        if ((things < 0.05 && all > 0.7 || all > 0.8 && job.Scenes[at].Voice != null) && big < Math.Min(bare.Width, bare.Height) * (job.Scenes[at].Voice != null && job.Scenes[at].Length > 10 ? 0.22 : 0.09)) { g.Empty++; g.Least = Math.Min(g.Least, things); g.Flat = Math.Max(g.Flat, all); }
                    }
                }
                lock (blots)
                {
                    foreach (double[] f in people)
                        foreach (object o in texts)
                        {
                            List<object> x = o as List<object>;
                            if (x == null || x.Count < 8) continue;
                            double fx = f[0] * seen.Width, fy = f[1] * seen.Height, fw = f[2] * seen.Width, fh = f[3] * seen.Height;
                            double w = Math.Min(fx + fw, Px(x[5])) - Math.Max(fx, Px(x[3])), h = Math.Min(fy + fh, Px(x[6])) - Math.Max(fy, Px(x[4]));
                            if (w <= 0 || h <= 0 || w * h < fw * fh * 0.15) continue;
                            string key = x[0] + ":" + x[1];
                            Blot b;
                            if (!blots.TryGetValue(key, out b)) blots[key] = b = new Blot { Scene = Math.Max(0, Px(x[0]) < 0 ? At(job, t) : Px(x[0])), Text = x[2] as string ?? "" };
                            b.Face = true;
                        }
                    foreach (KeyValuePair<string, RectangleF> r in Taken(job, t))
                        foreach (object o in texts)
                        {
                            List<object> x = o as List<object>;
                            if (x == null || x.Count < 8) continue;
                            double w = Math.Min(r.Value.Right, Px(x[5])) - Math.Max(r.Value.Left, Px(x[3])), h = Math.Min(r.Value.Bottom, Px(x[6])) - Math.Max(r.Value.Top, Px(x[4]));
                            if (w <= 2 || h <= 2) continue;
                            string key = x[0] + ":" + x[1];
                            Blot b;
                            if (!blots.TryGetValue(key, out b)) blots[key] = b = new Blot { Scene = Math.Max(0, Px(x[0]) < 0 ? At(job, t) : Px(x[0])), Text = x[2] as string ?? "" };
                            b.On = r.Key;
                        }
                }
            }
        }

        static int[] PageAlone(FilmJob job, ReelPage page, double t)
        {
            if (!job.Plan.Clips.Exists(delegate(MediaPlan.Clip c) { return t >= c.ShowFrom - 1e-6 && t < c.ShowTo - 1e-6; })) return null;
            byte[] data;
            if (page.Shoot("Film.look(" + Sec(t) + ")", true, out data) != null || data == null) return null;
            using (Bitmap top = FilmReel.Read(data))
            using (Bitmap flat = new Bitmap(top.Width, top.Height, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(flat)) { g.Clear(Color.FromArgb(128, 128, 128)); g.DrawImageUnscaled(top, 0, 0); }
                return Pixels(flat);
            }
        }

        static Dictionary<string, RectangleF> Taken(FilmJob job, double t)
        {
            Dictionary<string, RectangleF> l = new Dictionary<string, RectangleF>();
            MediaPlan.Logo m = job.Plan.Mark;
            if (m != null && m.Picture != null && t >= m.From && t < m.To) l["the logo (" + m.At.X + " to " + (m.At.X + m.Picture.Width) + ", " + m.At.Y + " to " + (m.At.Y + m.Picture.Height) + " px)"] = new RectangleF(m.At.X, m.At.Y, m.Picture.Width, m.Picture.Height);
            int at = At(job, t);
            MediaPlan.Clip c = at < 0 || at >= job.Scenes.Count ? null : job.Scenes[at].Clip;
            if (c != null && c.Others != null)
                foreach (MediaPlan.Beside b in c.Others)
                    if (b.Place.IndexOf(' ') > 0 && b.Clip.Key == null) l["the small picture (" + Math.Round(b.Box.Left) + " to " + Math.Round(b.Box.Right) + ", " + Math.Round(b.Box.Top) + " to " + Math.Round(b.Box.Bottom) + " px)"] = b.Box;
            return l;
        }

        static string Where(int hx0, int hy0, int hx1, int hy1, int ix0, int iy0, int ix1, int iy1)
        {
            double w = Math.Max(1, ix1 - ix0), h = Math.Max(1, iy1 - iy0), wide = (hx1 - hx0) / w, tall = (hy1 - hy0) / h;
            if (wide > 0.35 && tall < 0.5)
            {
                bool low = (hy0 + hy1) / 2.0 > (iy0 + iy1) / 2.0;
                double off = (low ? iy1 - hy0 : hy1 - iy0) / h + 0.4;
                return " (it lies across their " + (low ? "lower" : "upper") + " part: they go " + (low ? "up" : "down") + " by about " + Math.Round(off * 20) * 5 + " % of the letters' height)";
            }
            if (tall > 0.5 && wide < 0.3)
            {
                bool right = (hx0 + hx1) / 2.0 > (ix0 + ix1) / 2.0;
                double off = (right ? ix1 - hx0 : hx1 - ix0) / h + 0.4;
                return " (it stands in their " + (right ? "right" : "left") + " end: they go to the " + (right ? "left" : "right") + " by about " + Math.Round(off * 10) / 10 + " times the letters' height, or get smaller)";
            }
            return "";
        }

        static bool Playing(FilmJob job, double t) { return job.Plan.Insets.Exists(delegate(Inset n) { return t >= n.At && t < n.At + n.Length; }); }

        static int At(FilmJob job, double t)
        {
            for (int i = job.Scenes.Count - 1; i >= 0; i--) if (job.Scenes[i].At <= t + 1e-6) return i;
            return 0;
        }

        static bool Settled(FilmJob job, double t)
        {
            for (int i = 0; i < job.Scenes.Count + job.Layers.Count; i++)
            {
                bool layer = i >= job.Scenes.Count;
                Scene s = layer ? null : job.Scenes[i];
                if (!layer && s.Script != null || !layer && s.Clip != null && !s.J.ContainsKey("text")) continue;
                double at = job.At(i), end = layer ? at + Json.Num(job.Times[i], "seconds") : s.At + s.Length;
                if (t >= at + Math.Min(0.7, (end - at) * 0.35) && t < end) return true;
            }
            return false;
        }

        internal static int[] Pixels(Bitmap b)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                int[] p = new int[b.Width * b.Height];
                Marshal.Copy(d.Scan0, p, 0, p.Length);
                return p;
            }
            finally { b.UnlockBits(d); }
        }

        static int Far(int a, int b)
        {
            int r = Math.Abs((a >> 16 & 255) - (b >> 16 & 255)), g = Math.Abs((a >> 8 & 255) - (b >> 8 & 255)), l = Math.Abs((a & 255) - (b & 255));
            return Math.Max(r, Math.Max(g, l));
        }

        static readonly double[] Linear = MakeLinear();

        static double[] MakeLinear()
        {
            double[] l = new double[256];
            for (int i = 0; i < 256; i++) { double v = i / 255.0; l[i] = v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
            return l;
        }

        static double Lum(int c) { return 0.2126 * Linear[c >> 16 & 255] + 0.7152 * Linear[c >> 8 & 255] + 0.0722 * Linear[c & 255]; }

        static int Px(object o) { return (int)Math.Round(Convert.ToDouble(o, CultureInfo.InvariantCulture)); }

        internal static void Legible(int[] seen, int[] bare, int[] marked, int W, int H, List<object> texts, Dictionary<string, Blot> found, int drawn, int[] lines = null)
        {
            lines = lines ?? bare;
            double side = Math.Min(W, H);
            foreach (object o in texts ?? new List<object>())
            {
                List<object> x = o as List<object>;
                if (x == null || x.Count < 10 || Px(x[0]) < 0 && drawn < 0) continue;
                bool said = Px(x[0]) < 0;
                int x0 = Math.Max(6, Px(x[3])), y0 = Math.Max(6, Px(x[4])), x1 = Math.Min(W - 7, Px(x[5])), y1 = Math.Min(H - 7, Px(x[6]));
                double fs = Convert.ToDouble(x[7], CultureInfo.InvariantCulture);
                if (x1 - x0 < 6 || y1 - y0 < 6 || fs < 6) continue;
                bool photo = Px(x[9]) == 1;
                int step = (x1 - x0) * (y1 - y0) > 160000 ? 2 : 1, k = Math.Max(2, Math.Min(6, (int)Math.Round(fs * 0.035)));
                List<int> ink = new List<int>();
                int strong = 0, hit = 0, all = 0, hx0 = W, hy0 = H, hx1 = 0, hy1 = 0, ix0 = W, iy0 = H, ix1 = 0, iy1 = 0;
                Dictionary<int, int> flats = said ? new Dictionary<int, int>() : null;
                for (int y = y0; y < y1; y += step)
                    for (int p = y * W + x0, stop = y * W + x1; p < stop; p += step)
                    {
                        bool letter = Far(marked[p], bare[p]) > 60;
                        int edge = Math.Max(Far(lines[p - 1], lines[p + 1]), Far(lines[p - W], lines[p + W]));
                        all++;
                        if (letter) { int px = p % W; if (px < ix0) ix0 = px; if (px > ix1) ix1 = px; if (y < iy0) iy0 = y; if (y > iy1) iy1 = y; }
                        if (edge > 44) { strong++; if (letter) { int px = p % W; hit++; if (px < hx0) hx0 = px; if (px > hx1) hx1 = px; if (y < hy0) hy0 = y; if (y > hy1) hy1 = y; } }
                        if (said) { int c = bare[p], tint = (c >> 20 & 15) << 8 | (c >> 12 & 15) << 4 | c >> 4 & 15, had; flats.TryGetValue(tint, out had); flats[tint] = had + 1; }
                        if (letter && Far(marked[p - 1], bare[p - 1]) > 60 && Far(marked[p + 1], bare[p + 1]) > 60) ink.Add(p);
                    }
                if (ink.Count < 12) continue;
                if (said)
                {
                    List<int> most = new List<int>(flats.Values);
                    most.Sort();
                    int even = 0;
                    for (int i = 1; i <= 5 && i <= most.Count; i++) even += most[most.Count - i];
                    if (even > all * 0.8 && hit * step * step > fs * 1.2 && !found.ContainsKey("said:" + drawn)) found["said:" + drawn] = new Blot { Scene = drawn, Text = x[2] as string ?? "", Said = true, Crossed = true };
                    continue;
                }
                long r = 0, g = 0, b = 0;
                foreach (int p in ink) { r += seen[p] >> 16 & 255; g += seen[p] >> 8 & 255; b += seen[p] & 255; }
                int n = ink.Count, tone = (int)(r / n) << 16 | (int)(g / n) << 8 | (int)(b / n);
                double own = Lum(tone) + 0.05;
                int[] tally = new int[220];
                int sum = 0;
                foreach (int p in ink)
                    foreach (int d in new[] { -k, k, -k * W, k * W })
                    {
                        int q = p + d;
                        if (Far(marked[q], bare[q]) > 30) continue;
                        double l = Lum(seen[q]) + 0.05, v = Math.Max(own, l) / Math.Min(own, l);
                        tally[Math.Min(219, (int)(v * 10))]++;
                        sum++;
                    }
                if (sum < 12) continue;
                double need = fs >= side * 0.045 ? 2.3 : 3;
                int low = 0, at = 0, bad = 0;
                for (int i = 0; i < tally.Length; i++) { low += tally[i]; if (i < need * 10) bad += tally[i]; if (low >= sum * 0.2) { at = i; break; } }
                string key = x[0] + ":" + x[1];
                Blot was;
                if (!found.TryGetValue(key, out was)) found[key] = was = new Blot { Scene = Px(x[0]), Text = x[2] as string ?? "", Need = need };
                double ratio = (at + 0.5) / 10;
                if (ratio < was.Ratio) { was.Ratio = ratio; was.Share = bad / (double)sum; }
                if (!photo && strong < all * 0.12 && hit * step * step > fs * 0.6) { was.Crossed = true; if (was.Where == null) was.Where = Where(hx0, hy0, hx1, hy1, ix0, iy0, ix1, iy1); }
            }
        }
    }
}
