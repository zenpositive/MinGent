using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using MinGent.Workspace;

namespace MinGent
{
    sealed class FilmLook
    {
        public MediaInfo Info;
        public Bitmap Sheet;
        public List<double> Times = new List<double>(), Cuts = new List<double>();
        public List<string> Faults = new List<string>();
        public List<WordLine> Words = new List<WordLine>();
        public double Seen;
    }

    static class FlatCheck
    {
        public static readonly string[] Films = { ".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mkv", ".webm" };

        public static bool Film(string ext) { return Array.IndexOf(Films, ext) >= 0; }

        static string Quote(string s) { return "\"" + (s.Length > 40 ? s.Substring(0, 38).TrimEnd() + "\u2026" : s) + "\""; }

        static List<OcrLine> Read(byte[] png)
        {
            try
            {
                string used;
                List<OcrLine> l = WinRt.Ocr(png, null, out used) ?? new List<OcrLine>();
                l.RemoveAll(delegate(OcrLine x) { return x.Text.Trim().Length < 2 || !Regex.IsMatch(x.Text, @"\p{L}{2}|\d"); });
                return l;
            }
            catch (Exception) { return new List<OcrLine>(); }
        }

        static byte[] Png(Bitmap b)
        {
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream()) { b.Save(ms, ImageFormat.Png); return ms.ToArray(); }
        }

        static double[] Light()
        {
            double[] t = new double[256];
            for (int i = 0; i < 256; i++) { double c = i / 255.0; t[i] = c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
            return t;
        }

        static readonly double[] Lin = Light();

        internal static double Contrast(Bitmap b, Rectangle r)
        {
            r.Intersect(new Rectangle(0, 0, b.Width, b.Height));
            if (r.Width < 4 || r.Height < 4) return 21;
            BitmapData d = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            int[] row = new int[r.Width];
            List<double> v = new List<double>();
            int step = Math.Max(1, r.Width * r.Height / 40000);
            for (int y = 0, k = 0; y < r.Height; y++)
            {
                Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length);
                for (int x = 0; x < row.Length; x++, k++)
                    if (k % step == 0) v.Add(0.2126 * Lin[(row[x] >> 16) & 255] + 0.7152 * Lin[(row[x] >> 8) & 255] + 0.0722 * Lin[row[x] & 255]);
            }
            b.UnlockBits(d);
            v.Sort();
            double mid = v[v.Count / 2], low = v[(int)(v.Count * 0.02)], high = v[(int)((v.Count - 1) * 0.98)];
            return Math.Max((mid + 0.05) / (low + 0.05), (high + 0.05) / (mid + 0.05));
        }

        static void Texts(Bitmap b, List<OcrLine> lines, double least, string small, double edge, string where, List<string> faults)
        {
            List<string> tiny = new List<string>(), pale = new List<string>(), tight = new List<string>();
            foreach (OcrLine l in lines)
            {
                string t = l.Text.Trim();
                if (l.Height < least) tiny.Add(Quote(t));
                Rectangle r = new Rectangle((int)l.X - 2, (int)l.Y - 2, (int)l.Width + 4, (int)l.Height + 4);
                if (l.Height > 8 && Contrast(b, r) < 2.6) pale.Add(Quote(t));
                if (edge > 0 && l.Height < b.Height * 0.12 && (l.X < edge || l.X + l.Width > b.Width - edge || l.Y < edge || l.Y + l.Height > b.Height - edge)) tight.Add(Quote(t));
            }
            Say(faults, tiny, small + where);
            Say(faults, pale, "hard to tell from what is behind it" + where);
            Say(faults, tight, "too close to the edge" + where);
        }

        static void Say(List<string> faults, List<string> hits, string what)
        {
            if (hits.Count > 0) faults.Add(what + ": " + string.Join(", ", hits.GetRange(0, Math.Min(3, hits.Count)).ToArray()) + (hits.Count > 3 ? " and " + (hits.Count - 3) + " more" : ""));
        }

        static Bitmap Stronger(Bitmap b)
        {
            int w = b.Width, h = b.Height, cell = Math.Max(8, Math.Min(w, h) / 24), cw = w / cell + 1, ch = h / cell + 1;
            Bitmap r = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(r)) g.DrawImage(b, new Rectangle(0, 0, w, h));
            BitmapData d = r.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
            int[] row = new int[w];
            double[] sum = new double[cw * ch], count = new double[cw * ch];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, w);
                for (int x = 0; x < w; x++) { int k = y / cell * cw + x / cell; sum[k] += ((row[x] >> 16) & 255) + ((row[x] >> 8) & 255) + (row[x] & 255); count[k]++; }
            }
            for (int k = 0; k < sum.Length; k++) sum[k] = count[k] > 0 ? sum[k] / count[k] : 0;
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, w);
                double fy = Math.Max(0, (double)y / cell - 0.5);
                int y0 = Math.Min(ch - 1, (int)fy), y1 = Math.Min((h - 1) / cell, y0 + 1);
                for (int x = 0; x < w; x++)
                {
                    double fx = Math.Max(0, (double)x / cell - 0.5);
                    int x0 = Math.Min(cw - 1, (int)fx), x1 = Math.Min((w - 1) / cell, x0 + 1);
                    double top = sum[y0 * cw + x0] + (sum[y0 * cw + x1] - sum[y0 * cw + x0]) * (fx - x0), low = sum[y1 * cw + x0] + (sum[y1 * cw + x1] - sum[y1 * cw + x0]) * (fx - x0);
                    double mean = top + (low - top) * (fy - y0), v = ((row[x] >> 16) & 255) + ((row[x] >> 8) & 255) + (row[x] & 255);
                    int c = (int)Math.Max(0, Math.Min(255, 128 + (v - mean) * 1.6));
                    row[x] = (c << 16) | (c << 8) | c;
                }
                Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w);
            }
            r.UnlockBits(d);
            return r;
        }

        static bool Over(OcrLine a, OcrLine b) { return a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height; }

        public static List<string> Picture(Bitmap b, List<WordLine> words)
        {
            List<string> faults = new List<string>();
            List<OcrLine> lines = Read(Png(b)), faint;
            using (Bitmap s = Stronger(b)) faint = Read(Png(s));
            faint.RemoveAll(delegate(OcrLine l) { return Regex.Matches(l.Text, @"\p{L}").Count < 5 || lines.Exists(delegate(OcrLine x) { return Over(x, l); }); });
            Say(faults, faint.ConvertAll(delegate(OcrLine l) { return Quote(l.Text.Trim()); }), "hard to tell from what is behind it");
            foreach (OcrLine l in lines) words.Add(new WordLine(l.Height > b.Height * 0.05 ? "heading" : "text", l.Text.Trim()));
            Texts(b, lines, Math.Min(b.Width, b.Height) * 0.016, "too small to read on a phone", Math.Min(b.Width, b.Height) * 0.02, "", faults);
            return faults;
        }

        public static List<string> Pages(List<byte[]> pages, List<double[]> sizes)
        {
            List<string> faults = new List<string>();
            for (int i = 0; i < pages.Count; i++)
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream(pages[i]))
                using (Image raw = Image.FromStream(ms))
                using (Bitmap b = new Bitmap(raw))
                {
                    double wide = sizes != null && i < sizes.Count && sizes[i] != null && sizes[i].Length > 0 && sizes[i][0] > 0 ? sizes[i][0] : 595, pt = b.Width / wide;
                    if (i < 5) Texts(b, Read(pages[i]), 4.6 * pt, "too small to read on paper", 0, " on page " + (i + 1), faults);
                    Rectangle ink = Ink(b);
                    if (ink.IsEmpty) { faults.Add("page " + (i + 1) + " is empty"); continue; }
                    string muddy = i < 3 ? Shades.Muddy(b, 0.25) : null;
                    if (muddy != null) faults.Add("page " + (i + 1) + ": " + muddy + ", unless the user asked for exactly this colour");
                    if (i > 0 && i == pages.Count - 1 && ink.Bottom < b.Height * 0.24) faults.Add("the last page holds only a few lines: shorten the text or the gaps until they fit on the page before");
                }
            return faults;
        }

        static Rectangle Ink(Bitmap b)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            int[] row = new int[b.Width];
            int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1, back = 0, foot = (int)(b.Height * 0.93);
            for (int y = 0; y < b.Height; y++)
            {
                Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length);
                if (y == 0) back = row[0];
                if (y > foot) break;
                for (int x = 0; x < row.Length; x++)
                {
                    if (Math.Abs(((row[x] >> 16) & 255) - ((back >> 16) & 255)) + Math.Abs(((row[x] >> 8) & 255) - ((back >> 8) & 255)) + Math.Abs((row[x] & 255) - (back & 255)) < 60) continue;
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = y;
                }
            }
            b.UnlockBits(d);
            return x1 < 0 ? Rectangle.Empty : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        const double Longest = 120;

        public static FilmLook Film(string path, Func<bool> stop)
        {
            FilmLook f = new FilmLook();
            MediaThread.Run<bool>(delegate
            {
                f.Info = MediaInfo.Probe(path);
                if (!f.Info.HasVideo) return false;
                double length = f.Info.Seconds;
                f.Seen = Math.Min(length, Longest);
                double step = Math.Max(0.1, f.Seen / 400);
                List<double> at = new List<double>(), change = new List<double>(), light = new List<double>();
                byte[] last = null;
                using (VideoSource src = new VideoSource(path, 0, f.Info.Rotation))
                using (Bitmap small = new Bitmap(32, 32, PixelFormat.Format32bppRgb))
                using (Graphics g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    Bitmap held = null;
                    for (double t = 0; t < f.Seen - 0.02 && !stop(); t += step)
                    {
                        Bitmap b = src.At(t);
                        if (b != null) held = b;
                        if (held == null) continue;
                        g.DrawImage(held, new Rectangle(0, 0, 32, 32));
                        byte[] now = Tones(small);
                        double sum = 0, diff = 0;
                        for (int i = 0; i < now.Length; i++) { sum += now[i]; if (last != null) diff += Math.Abs(now[i] - last[i]); }
                        at.Add(t); light.Add(sum / now.Length); change.Add(last == null ? 0 : diff / now.Length);
                        last = now;
                    }
                }
                if (stop() || at.Count == 0) return false;
                Shots(f, at, change, light, step, length);
                List<double> starts = new List<double> { 0 };
                starts.AddRange(f.Cuts);
                for (int i = 0; i < starts.Count; i++) f.Times.Add((starts[i] + (i + 1 < starts.Count ? starts[i + 1] : f.Seen)) / 2);
                if (f.Times.Count < 6) f.Times = VideoFrames.Spread(0, length, 9);
                while (f.Times.Count > 12) { List<double> less = new List<double>(); for (int i = 0; i < 12; i++) less.Add(f.Times[i * (f.Times.Count - 1) / 11]); f.Times = less; }
                for (int i = 0; i < f.Times.Count; i++) f.Times[i] = Math.Min(f.Times[i], Math.Max(0, length - 0.05));
                f.Sheet = MediaSheet.Frames(path, f.Times, f.Info);
                Captions(f, path);
                return true;
            }, stop);
            return f;
        }

        static byte[] Tones(Bitmap b)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            int[] px = new int[b.Width * b.Height];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            b.UnlockBits(d);
            byte[] v = new byte[px.Length * 3];
            for (int i = 0; i < px.Length; i++) { v[i * 3] = (byte)(px[i] >> 16); v[i * 3 + 1] = (byte)(px[i] >> 8); v[i * 3 + 2] = (byte)px[i]; }
            return v;
        }

        internal static void Shots(FilmLook f, List<double> at, List<double> change, List<double> light, double step, double length)
        {
            for (int i = 1; i < at.Count; i++)
            {
                double before = i > 1 ? change[i - 1] : 0, after = i + 1 < at.Count ? change[i + 1] : 0;
                double near = Math.Max(before, after);
                if (!(change[i] >= 14 && change[i] >= 2.2 * near) && !(change[i] >= 4 && change[i] >= 6 * Math.Max(near, 0.4))) continue;
                double cut = at[i] - step / 2;
                if (cut - (f.Cuts.Count > 0 ? f.Cuts[f.Cuts.Count - 1] : 0) > 0.25) f.Cuts.Add(cut);
            }
            List<double> parts = new List<double>();
            for (int i = 0; i <= f.Cuts.Count; i++) parts.Add((i < f.Cuts.Count ? f.Cuts[i] : f.Seen) - (i > 0 ? f.Cuts[i - 1] : 0));
            if (parts.Count >= 5)
            {
                double mean = 0, off = 0;
                List<double> inner = parts.GetRange(0, parts.Count - 1);
                foreach (double p in inner) mean += p / inner.Count;
                foreach (double p in inner) off = Math.Max(off, Math.Abs(p - mean));
                if (off < Math.Max(0.35, mean * 0.12)) f.Faults.Add("every shot lasts about " + mean.ToString("0.#", CultureInfo.InvariantCulture) + " seconds, which feels like a slide show: give each the time it needs");
            }
            double dark = 0;
            while (dark < at.Count && light[(int)dark] < 7) dark++;
            if (dark * step > 0.4 && dark < at.Count) f.Faults.Add("the first " + (dark * step).ToString("0.#", CultureInfo.InvariantCulture) + " seconds are black");
            int from = -1;
            double longest = 0, where = 0;
            for (int i = 1; i <= at.Count; i++)
            {
                if (i < at.Count && change[i] < 0.12) { if (from < 0) from = i - 1; continue; }
                if (from >= 0 && at[i - 1] - at[from] > longest) { longest = at[i - 1] - at[from]; where = at[from]; }
                from = -1;
            }
            if (longest > 5) f.Faults.Add("nothing moves for " + longest.ToString("0", CultureInfo.InvariantCulture) + " seconds from " + MediaSheet.Stamp(where));
            if (parts[0] > 6 && length > 12 && parts.Count > 1) f.Faults.Add("the first shot stays for " + parts[0].ToString("0", CultureInfo.InvariantCulture) + " seconds, so most people are gone before the second");
            if (parts.Count == 1 && length > 20 && length <= Longest) f.Faults.Add("one shot for the whole " + length.ToString("0", CultureInfo.InvariantCulture) + " seconds: cut what is known, or go closer");
        }

        static void Captions(FilmLook f, string path)
        {
            bool tall = f.Info.ShownHeight > f.Info.ShownWidth;
            HashSet<string> said = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> covered = new List<string>(), faults = new List<string>();
            using (VideoSource src = new VideoSource(path, 0, f.Info.Rotation))
                foreach (double t in f.Times)
                {
                    Bitmap raw = src.At(t);
                    if (raw == null) continue;
                    using (Bitmap b = Upright(raw, src.Rotation))
                    {
                        List<OcrLine> lines = Read(Png(b)), fresh = lines.FindAll(delegate(OcrLine l) { return said.Add(l.Text.Trim()); });
                        foreach (OcrLine l in fresh) f.Words.Add(new WordLine(l.Height > b.Height * 0.06 ? "heading" : "text", l.Text.Trim()));
                        Texts(b, fresh.FindAll(delegate(OcrLine l) { return l.Width > b.Width * 0.12; }), b.Height * (tall ? 0.017 : 0.028), "too small on a phone", Math.Min(b.Width, b.Height) * 0.025, " at " + MediaSheet.Stamp(t), faults);
                        if (tall) foreach (OcrLine l in fresh) if (l.Y < b.Height * 0.08 || l.Y + l.Height > b.Height * 0.83) covered.Add(Quote(l.Text.Trim()));
                    }
                }
            f.Faults.AddRange(faults.GetRange(0, Math.Min(6, faults.Count)));
            Say(f.Faults, covered, "where the apps put their buttons in vertical videos (top 8 %, bottom 17 %)");
        }

        static Bitmap Upright(Bitmap raw, int rotation)
        {
            double s = Math.Min(1, 1280.0 / Math.Max(raw.Width, raw.Height));
            Bitmap b = new Bitmap(Math.Max(1, (int)(raw.Width * s)), Math.Max(1, (int)(raw.Height * s)), PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(raw, new Rectangle(0, 0, b.Width, b.Height)); }
            if (rotation == 90) b.RotateFlip(RotateFlipType.Rotate270FlipNone);
            else if (rotation == 180) b.RotateFlip(RotateFlipType.Rotate180FlipNone);
            else if (rotation == 270) b.RotateFlip(RotateFlipType.Rotate90FlipNone);
            return b;
        }

        public static string Report(FilmLook f, string name)
        {
            StringBuilder sb = new StringBuilder("Checked ").Append(name).Append(": ").Append(MediaSheet.Stamp(f.Info.Seconds)).Append(", ").Append(f.Info.ShownWidth).Append(" x ").Append(f.Info.ShownHeight).Append(", ").Append(Math.Round(f.Info.Fps).ToString(CultureInfo.InvariantCulture)).Append(" pictures a second, ").Append(f.Info.HasAudio ? "with sound" : "no sound").Append(".\n");
            if (f.Seen < f.Info.Seconds - 0.5) sb.Append("Measured: the first ").Append((int)f.Seen).Append(" seconds.\n");
            if (f.Cuts.Count > 0)
            {
                sb.Append(f.Cuts.Count + 1).Append(" shots, in seconds:");
                for (int i = 0; i <= f.Cuts.Count && i < 40; i++) sb.Append(' ').Append(((i < f.Cuts.Count ? f.Cuts[i] : f.Seen) - (i > 0 ? f.Cuts[i - 1] : 0)).ToString("0.0", CultureInfo.InvariantCulture));
                sb.Append('\n');
            }
            else sb.Append("One shot.\n");
            return sb.ToString();
        }

        public static string Faults(List<string> faults) { return faults.Count == 0 ? "" : "To put right:\n- " + string.Join("\n- ", faults.ToArray()) + "\n"; }
    }
}
