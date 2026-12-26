using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    partial class EditMediaTool
    {
        const int Bits = 8;

        static string Megabytes(double bytes) { return (bytes / 1e6).ToString(bytes < 9.95e6 ? "0.0" : "0", CultureInfo.InvariantCulture) + " MB"; }

        static double[] Frame(object v)
        {
            List<object> l = v as List<object> ?? (v is string ? Json.TryParse((string)v) as List<object> : null);
            double[] r = new double[4];
            if (l == null)
            {
                string[] p = Regex.Split(Convert.ToString(v, CultureInfo.InvariantCulture).Trim(), @"[\s,;]+");
                if (p.Length != 4) return null;
                l = new List<object>(p);
            }
            if (l.Count != 4) return null;
            double most = 0;
            for (int i = 0; i < 4; i++)
            {
                if (!double.TryParse(Convert.ToString(l[i], CultureInfo.InvariantCulture).Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out r[i]) || r[i] < 0) return null;
                most = Math.Max(most, r[i]);
            }
            if (most > 1.0001) for (int i = 0; i < 4; i++) r[i] /= 100;
            r[2] = Math.Min(r[2], 1 - r[0]);
            r[3] = Math.Min(r[3], 1 - r[1]);
            return r[2] < 0.04 || r[3] < 0.04 ? null : r;
        }

        static double[] Bars(MediaPlan.Clip c)
        {
            int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1, w = 0, h = 0;
            double span = c.Info.Seconds > 0 ? c.Info.Seconds : 10;
            using (VideoSource v = new VideoSource(c.Path, 0, c.Info))
                foreach (double p in new[] { 0.08, 0.25, 0.4, 0.55, 0.7, 0.88 })
                {
                    Bitmap f = v.At(span * p);
                    if (f == null) continue;
                    using (Bitmap up = Upright(f, v.Rotation, 1920))
                    {
                        w = up.Width; h = up.Height;
                        int[] px = new int[w * h], rows = new int[h], cols = new int[w];
                        BitmapData d = up.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                        try { for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * w, w); }
                        finally { up.UnlockBits(d); }
                        for (int y = 0; y < h; y++)
                            for (int x = 0; x < w; x++)
                            {
                                int q = px[y * w + x];
                                if (((q >> 16 & 255) * 54 + (q >> 8 & 255) * 183 + (q & 255) * 19 >> 8) > 30) { rows[y]++; cols[x]++; }
                            }
                        for (int y = 0; y < h; y++) if (rows[y] > w * 0.02) { top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
                        for (int x = 0; x < w; x++) if (cols[x] > h * 0.02) { left = Math.Min(left, x); right = Math.Max(right, x); }
                    }
                }
            if (right < left || bottom < top) return null;
            int thin = Math.Max(4, h / 90), side = Math.Max(4, w / 90);
            double x0 = left < side ? 0 : left + 2, y0 = top < thin ? 0 : top + 2, x1 = w - 1 - right < side ? w : right - 1, y1 = h - 1 - bottom < thin ? h : bottom - 1;
            return x0 == 0 && y0 == 0 && x1 == w && y1 == h ? null : new[] { x0 / w, y0 / h, (x1 - x0) / w, (y1 - y0) / h };
        }

        static long Usual(MediaPlan plan) { return (long)Math.Min(40000000, Math.Max(1500000, plan.Width * (double)plan.Height * plan.FpsNum / plan.FpsDen * 0.14)); }

        static void Fit(MediaPlan plan, double mb, bool sound)
        {
            double each = mb * 1e6 * Bits * 0.965 / Math.Max(0.5, plan.Total) - 4000;
            plan.SoundBytes = !sound ? 0 : each > 1200000 ? 24000 : each > 450000 ? 16000 : 12000;
            if (plan.AudioOnly)
            {
                bool mp3 = Path.GetExtension(plan.Output).ToLowerInvariant() == ".mp3";
                foreach (int s in mp3 ? new[] { 24000, 16000, 12000, 8000, 6000 } : new[] { 24000, 20000, 16000, 12000 }) { plan.SoundBytes = s; if (s * Bits <= each) return; }
                throw new MediaException(Clock(plan.Total) + " of sound can't be made smaller than about " + Megabytes(plan.SoundBytes * plan.Total * 1.05) + (mp3 ? "" : "; .mp3 gets a little smaller"));
            }
            double left = each - plan.SoundBytes * Bits, fps = plan.FpsNum / (double)plan.FpsDen, least = 320 * 180 * Math.Min(fps, 30) * 0.05 + plan.SoundBytes * Bits;
            if (left < 320 * 180 * Math.Min(fps, 30) * 0.05)
                throw new MediaException(Clock(plan.Total) + " doesn't fit into " + Megabytes(mb * 1e6) + " in a way anybody could still watch. It needs at least " + Megabytes(least * plan.Total / Bits / 0.96) + ", or a part of about " + Clock(Math.Floor(mb * 1e6 * Bits * 0.96 / least)) + ".");
            if (fps > 31 && left < plan.Width * (double)plan.Height * fps * 0.07) { plan.FpsDen *= 2; fps /= 2; }
            double most = left / (fps * 0.055), now = plan.Width * (double)plan.Height;
            if (now > most)
            {
                double k = Math.Sqrt(most / now);
                plan.Width = Math.Max(128, (int)Math.Round(plan.Width * k / 4) * 4);
                plan.Height = Math.Max(128, (int)Math.Round(plan.Height * k / 4) * 4);
            }
            plan.Bits = (long)Math.Min(plan.Bits > 0 ? plan.Bits : Usual(plan), left);
        }

        static void Within(MediaPlan plan, double mb, Func<bool> stop, Action<string> phase)
        {
            for (int turn = 0; ; turn++)
            {
                MediaRender.Render(plan, stop, phase);
                double size = new FileInfo(plan.Output).Length, limit = mb * 1e6;
                if (mb <= 0 || size <= limit) return;
                if (turn == 3) throw new MediaException("The file stays at " + Megabytes(size) + "; allow a little more than " + Megabytes(limit) + " or make it shorter.");
                double k = limit / size * 0.95;
                if (plan.AudioOnly) { plan.SoundBytes = plan.SoundBytes > 16000 ? 16000 : plan.SoundBytes > 12000 ? 12000 : 8000; continue; }
                plan.Bits = (long)(plan.Bits * k);
                if (turn > 0) { plan.Width = Math.Max(128, (int)Math.Round(plan.Width * 0.85 / 4) * 4); plan.Height = Math.Max(128, (int)Math.Round(plan.Height * 0.85 / 4) * 4); }
            }
        }

        static bool Straight(FilmJob job)
        {
            MediaPlan plan = job.Plan;
            if (!plan.Plain || plan.AudioOnly || job.Gif || job.Scenes.Count != 1 || job.Fps > 0 || !string.IsNullOrEmpty(job.Size)) return false;
            MediaPlan.Clip c = job.Scenes[0].Clip;
            if (Math.Abs(c.Speed - 1) > 1e-6 || c.Turn != 0 || c.Mirror || c.Info.Crop != null || c.Grade != null || c.View != null || c.FadeIn > 0 || c.FadeOut > 0) return false;
            string ext = Path.GetExtension(c.Path).ToLowerInvariant(), made = plan.Output + ".part.mp4";
            if (ext != ".mp4" && ext != ".m4v" && ext != ".mov" || c.Info.VideoCodec != "H.264" && c.Info.VideoCodec != "HEVC") return false;
            if (job.Most > 0 && c.Info.Bits * c.Length / Bits > job.Most * 0.97e6) return false;
            try
            {
                double asked = c.From, had = c.Length, from = asked, length = had;
                bool cut = Mp4Cut.Cut(c.Path, made, ref from, ref length, had > 300 ? 12 : 0.04, c.Mute, job.Stop, job.Phase) == null;
                if (job.Stop()) throw new MediaException("stopped");
                if (!cut || job.Most > 0 && new FileInfo(made).Length > job.Most * 1e6) return false;
                c.From = from; c.Length = length;
                if (!Alike(c, made)) { c.From = asked; c.Length = had; return false; }
                if (asked - from > 0.04)
                {
                    job.Notes.Add("It begins " + (asked - from).ToString("0.0", CultureInfo.InvariantCulture) + " s earlier than asked, at " + MediaSheet.Stamp(from) + ", because a recording this long is cut where no new encoding is needed: done in seconds, and nothing is lost. Leave it like that and tell the user. Only if they then want " + MediaSheet.Stamp(asked) + " sharp, send size as well, such as " + Math.Min(c.Info.ShownWidth, c.Info.ShownHeight) + "p. That encodes everything again and takes many minutes.");
                    plan.Total = job.Scenes[0].Length = length;
                    c.Label = Path.GetFileName(c.Path) + " " + MediaSheet.Stamp(from) + " to " + MediaSheet.Stamp(from + length);
                }
                if (File.Exists(plan.Output)) File.Delete(plan.Output);
                File.Move(made, plan.Output);
                return true;
            }
            catch (InvalidDataException) { return false; }
            catch (IndexOutOfRangeException) { return false; }
            catch (OverflowException) { return false; }
            catch (ArgumentException) { return false; }
            finally { try { if (File.Exists(made)) File.Delete(made); } catch (IOException) { } }
        }

        static bool Alike(MediaPlan.Clip c, string made)
        {
            MediaInfo m = MediaInfo.Probe(made);
            if (!m.HasVideo || Math.Abs(m.Seconds - c.Length) > 0.5 || m.ShownWidth != c.Info.ShownWidth || m.HasAudio != (c.Info.HasAudio && !c.Mute)) return false;
            double frame = 1 / Math.Max(5, c.Info.Fps), later = Math.Min(1.5, c.Length * 0.6);
            using (VideoSource was = new VideoSource(c.Path, c.From, c.Info), now = new VideoSource(made, 0, m))
            {
                int[] one = Tiny(now.At(0)), two = Tiny(now.At(later));
                for (int k = 0; k < 7; k++)
                {
                    if (!Near(Tiny(was.At(c.From + k * frame)), one)) continue;
                    for (int n = -1; n < 2; n++) if (Near(Tiny(was.At(c.From + later + (k + n) * frame)), two)) return true;
                    return false;
                }
            }
            return false;
        }

        static int[] Tiny(Bitmap b)
        {
            if (b == null) return null;
            int[] v = new int[48 * 27 * 3];
            using (Bitmap s = new Bitmap(b, 48, 27))
                for (int i = 0; i < 48 * 27; i++) { Color p = s.GetPixel(i % 48, i / 48); v[i * 3] = p.R; v[i * 3 + 1] = p.G; v[i * 3 + 2] = p.B; }
            return v;
        }

        static bool Near(int[] a, int[] b)
        {
            if (a == null || b == null) return false;
            long off = 0;
            for (int i = 0; i < a.Length; i++) off += Math.Abs(a[i] - b[i]);
            return off < a.Length * 4;
        }

        static void Smaller(FilmJob job)
        {
            MediaPlan plan = job.Plan;
            if (new FileInfo(plan.Output).Length <= job.Most * 1e6) return;
            MediaInfo info = MediaInfo.Probe(plan.Output);
            MediaPlan s = new MediaPlan { Output = Path.Combine(job.Temp, "smaller.mp4"), Width = plan.Width, Height = plan.Height, FpsNum = plan.FpsNum, FpsDen = plan.FpsDen, Total = plan.Total, Plain = true, Raw = true };
            s.Clips.Add(new MediaPlan.Clip { Kind = "video", Path = plan.Output, Fit = "cover", Length = plan.Total + 1, ShowFrom = 0, ShowTo = plan.Total + 1, Info = info });
            if (info.HasAudio) s.Tracks.Add(new MediaPlan.Track { Path = plan.Output, Length = plan.Total });
            Fit(s, job.Most, info.HasAudio);
            Within(s, job.Most, job.Stop, delegate(string p) { job.Phase(p.StartsWith("Filming", StringComparison.Ordinal) ? "Making it smaller" + p.Substring(7) : p); });
            File.Copy(s.Output, plan.Output, true);
            plan.Width = s.Width; plan.Height = s.Height; plan.FpsNum = s.FpsNum; plan.FpsDen = s.FpsDen;
        }

        static void Looped(FilmJob job)
        {
            MediaPlan plan = job.Plan;
            int each = job.Tick, w = job.GifWidth, h = job.GifHeight;
            for (int turn = 0; ; turn++)
            {
                int count = Math.Max(1, (int)Math.Round(plan.Total * 100 / each));
                using (VideoSource v = new VideoSource(plan.Output, 0, 0))
                {
                    VideoSource now = v, own = null;
                    double told = -1;
                    try
                    {
                        GifMaker.Make(count, delegate(int k)
                        {
                            double t = Math.Min(plan.Total - 0.01, (k + 0.5) * each / 100.0);
                            if (t < told) { if (own != null) own.Dispose(); now = own = new VideoSource(plan.Output, 0, 0); }
                            told = t;
                            return now.At(t);
                        }, job.Final, w, h, each, job.Stop, job.Phase);
                    }
                    finally { if (own != null) own.Dispose(); }
                }
                double size = new FileInfo(job.Final).Length, limit = job.Most * 1e6;
                job.GifWidth = w; job.GifHeight = h; job.Tick = each;
                if (job.Most <= 0 || size <= limit) return;
                double k2 = Math.Sqrt(limit / size) * 0.96;
                if (turn == 5 || Math.Min(w, h) * k2 < 90) throw new MediaException("The GIF would still have " + Megabytes(size) + ". Make it shorter, or an .mp4: the same pictures need a tenth of the space there.");
                if (each < 8 && k2 < 0.9) { each = each < 6 ? 6 : 10; k2 = Math.Min(1, k2 * 1.2); }
                w = Math.Max(2, (int)Math.Round(w * k2)); h = Math.Max(2, (int)Math.Round(h * k2));
            }
        }

        ToolOutcome Snap(ToolContext ctx, FilmJob job)
        {
            MediaPlan plan = job.Plan;
            ToolOutcome fail;
            if (Output(ctx, job.Final, null, out fail) == null) return fail;
            job.Phase("Taking the picture");
            Bitmap seen = null;
            try
            {
                MediaThread.Run<bool>(delegate
                {
                    using (MediaRender.Composer comp = new MediaRender.Composer(plan)) seen = new Bitmap(comp.Over(0, null));
                    return true;
                }, job.Stop);
                if (job.Final.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) using (Bitmap flat = seen.Clone(new Rectangle(0, 0, seen.Width, seen.Height), PixelFormat.Format24bppRgb)) flat.Save(job.Final, ImageFormat.Png);
                else SaveJpeg(seen, job.Final, 93);
                StringBuilder sb = new StringBuilder("Saved " + Rel(ctx, job.Final) + ": a picture of " + seen.Width + "x" + seen.Height + ", " + (new FileInfo(job.Final).Length / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB.\n" + job.Scenes[0].Clip.Label + "\n");
                foreach (string n in job.Notes) sb.Append(n).Append('\n');
                ToolOutcome o = ToolOutcome.Ok(sb.ToString().TrimEnd(), "made " + Path.GetFileName(job.Final));
                o.Paths = new List<string> { job.Final };
                if (ctx.Cfg.Vision) o.Images = new List<ImageData> { ImageTools.Encode(seen, 1366) };
                return o;
            }
            finally { if (seen != null) seen.Dispose(); }
        }

        static bool Unworded(FilmJob job)
        {
            return !job.Paged && !(job.Spoken && !job.Aside) && !job.Scenes.Exists(delegate(Scene s) { return s.Top != null || s.Say.Length > 0 || s.Overs.Exists(delegate(Over o) { return o.Page != null; }); });
        }

        static bool AsItWas(FilmJob job)
        {
            return job.Plan.Mark == null && OneFile(job) && !job.Scenes.Exists(delegate(Scene s) { return s.Clip.Changed; });
        }

        static bool OneFile(FilmJob job)
        {
            if (!Unworded(job) || job.Music != null || job.Effects.Count > 0 || job.Shorter) return false;
            string file = null;
            foreach (Scene s in job.Scenes)
            {
                MediaPlan.Clip c = s.Clip;
                if (c == null || c.Kind != "video" || s.Overs.Count > 0 || s.Under != null || c.Clean || Math.Abs(c.Volume - 1) > 0.001 || file != null && file != c.Path) return false;
                file = c.Path;
            }
            return file != null;
        }

        static bool Whole(FilmJob job)
        {
            if (job.Scenes.Count != 1 || job.Layers.Count > 0 || job.Shorter) return false;
            Scene s = job.Scenes[0];
            MediaPlan.Clip c = s.Clip;
            return c != null && c.Kind == "video" && s.Overs.Count == 0 && s.Under == null && s.Top == null && s.Say.Length == 0 && s.Said == null && !s.J.ContainsKey("text") && !s.J.ContainsKey("line") && !s.J.ContainsKey("name") && c.From < 0.3 && c.Info != null && c.Info.Seconds > 0 && c.Length * c.Speed > c.Info.Seconds - 0.5;
        }

        static bool Untouched(FilmJob job)
        {
            if (!Whole(job) || job.Music != null || job.Effects.Count > 0) return false;
            MediaPlan.Clip c = job.Scenes[0].Clip;
            return !c.Clean && c.Mic == null && !c.Back && (c.Others == null || !c.Others.Exists(delegate(MediaPlan.Beside o) { return o.Clip.Info != null && o.Clip.Info.HasAudio && !o.Clip.Mute; })) && Math.Abs(c.Volume - 1) < 0.001 && Math.Abs(c.Speed - 1) < 0.001;
        }
    }
}
