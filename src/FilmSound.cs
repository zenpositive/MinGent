using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;

namespace MinGent
{
    sealed class LoudMeter
    {
        static readonly double[] Pre = { 1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585 };
        static readonly double[] Low = { 1, -2, 1, -1.99004745483398, 0.99007225036621 };
        readonly double[] z = new double[8];
        readonly List<double> blocks = new List<double>();
        double sum;
        int count;
        public double Peak;

        public void Add(float[] x, int from, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                for (int c = 0; c < 2; c++)
                {
                    double v = x[(from + i) * 2 + c], a = Math.Abs(v);
                    if (a > Peak) Peak = a;
                    int k = c * 4;
                    double y = Pre[0] * v + z[k];
                    z[k] = Pre[1] * v - Pre[3] * y + z[k + 1];
                    z[k + 1] = Pre[2] * v - Pre[4] * y;
                    double w = Low[0] * y + z[k + 2];
                    z[k + 2] = Low[1] * y - Low[3] * w + z[k + 3];
                    z[k + 3] = Low[2] * y - Low[4] * w;
                    sum += w * w;
                }
                if (++count == AudioSource.Rate / 10) { blocks.Add(sum / count); sum = 0; count = 0; }
            }
        }

        List<double> Windows()
        {
            List<double> m = new List<double>();
            if (count > AudioSource.Rate / 50) { blocks.Add(sum / count); sum = 0; count = 0; }
            if (blocks.Count == 0) return m;
            int wide = Math.Min(4, blocks.Count);
            for (int i = 0; i + wide <= blocks.Count; i++)
            {
                double s = 0;
                for (int k = 0; k < wide; k++) s += blocks[i + k];
                m.Add(s / wide);
            }
            return m;
        }

        static double Said(double p) { return p <= 0 ? -100 : -0.691 + 10 * Math.Log10(p); }

        public List<double> Blocks { get { if (count > AudioSource.Rate / 50) { blocks.Add(sum / count); sum = 0; count = 0; } return blocks; } }

        public static double Level(double p) { return Said(p); }

        public static double Gated(List<double> m)
        {
            double rough = Mean(m, Math.Pow(10, -6.9309));
            return Said(rough <= 0 ? 0 : Mean(m, rough * 0.1));
        }

        static double Mean(List<double> l, double least)
        {
            double s = 0;
            int n = 0;
            foreach (double v in l) if (v > least) { s += v; n++; }
            return n == 0 ? 0 : s / n;
        }

        public double Lufs
        {
            get { return Gated(Windows()); }
        }

        public double Top
        {
            get
            {
                double t = 0;
                foreach (double v in Windows()) t = Math.Max(t, v);
                return Said(t);
            }
        }

        public static LoudMeter Of(float[] data)
        {
            LoudMeter m = new LoudMeter();
            m.Add(data, 0, data.Length / 2);
            return m;
        }
    }

    static class SoundShape
    {
        const int Rate = AudioSource.Rate;

        public static float[] Stereo(short[] pcm, int rate, int channels)
        {
            if (pcm == null || rate <= 0 || channels <= 0) return new float[0];
            int n = pcm.Length / channels, made = (int)((long)n * Rate / rate);
            float[] d = new float[made * 2];
            for (int i = 0; i < made; i++)
            {
                double pos = (double)i * rate / Rate;
                int k = (int)pos;
                double f = pos - k;
                for (int c = 0; c < 2; c++)
                {
                    int s = Math.Min(c, channels - 1);
                    double y0 = pcm[Math.Max(0, k - 1) * channels + s], y1 = pcm[Math.Min(n - 1, k) * channels + s], y2 = pcm[Math.Min(n - 1, k + 1) * channels + s], y3 = pcm[Math.Min(n - 1, k + 2) * channels + s];
                    double a = -0.5 * y0 + 1.5 * y1 - 1.5 * y2 + 0.5 * y3, b = y0 - 2.5 * y1 + 2 * y2 - 0.5 * y3, e = 0.5 * (y2 - y0);
                    d[i * 2 + c] = (float)((((a * f + b) * f + e) * f + y1) / 32768.0);
                }
            }
            return d;
        }

        public static double Factor(double from, double to, double most)
        {
            if (from < -70) return 1;
            return Math.Pow(10, Math.Max(-24, Math.Min(most, to - from)) / 20);
        }

        static double[] Envelope(float[] data, int step)
        {
            double[] e = new double[data.Length / 2 / step];
            for (int i = 0; i < e.Length; i++)
            {
                double s = 0;
                for (int k = i * step; k < (i + 1) * step; k++) s += data[k * 2] * data[k * 2] + data[k * 2 + 1] * data[k * 2 + 1];
                e[i] = Math.Sqrt(s / step / 2);
            }
            return e;
        }

        public static double Hit(float[] data)
        {
            const int step = Rate / 200;
            double[] e = Envelope(data, step);
            if (e.Length < 4) return 0;
            double top = 0, mean = 0;
            foreach (double v in e) { top = Math.Max(top, v); mean += v; }
            mean /= e.Length;
            if (top <= 1e-5) return 0;
            int first = Array.FindIndex(e, delegate(double v) { return v > top * 0.02; }), hit = Array.FindIndex(e, delegate(double v) { return v > top * 0.62; });
            double at = hit * step / (double)Rate, starts = first * step / (double)Rate;
            return top > mean * 2.2 && at - starts < 1.6 ? at : starts;
        }

        public static float[] Deeper(float[] x, double by)
        {
            int n = x.Length / 2, m = (int)(n / by);
            float[] y = new float[m * 2];
            for (int i = 0; i < m; i++)
            {
                double at = i * by;
                int k = (int)at;
                double f = at - k;
                for (int c = 0; c < 2; c++)
                {
                    float y0 = x[Math.Max(0, k - 1) * 2 + c], y1 = x[Math.Min(n - 1, k) * 2 + c], y2 = x[Math.Min(n - 1, k + 1) * 2 + c], y3 = x[Math.Min(n - 1, k + 2) * 2 + c];
                    y[i * 2 + c] = (float)(y1 + 0.5 * f * (y2 - y0 + f * (2 * y0 - 5 * y1 + 4 * y2 - y3 + f * (3 * (y1 - y2) + y3 - y0))));
                }
            }
            return Stretch(y, 1 / by);
        }

        public static float[] Stretch(float[] x, double speed)
        {
            const int win = Rate / 25, half = win / 2, thin = 6, reach = Rate / 80 / thin;
            int n = x.Length / 2, made = (int)(n / speed), m = n / thin;
            if (n < win * 2) return x;
            float[] low = new float[m];
            for (int i = 0; i < m; i++) { float s = 0; for (int k = 0; k < thin; k++) s += x[(i * thin + k) * 2] + x[(i * thin + k) * 2 + 1]; low[i] = s; }
            float[] y = new float[made * 2], w = new float[win];
            for (int i = 0; i < win; i++) w[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / win));
            int was = 0, wide = half / thin;
            for (int k = 0; k * half < made + half; k++)
            {
                int to = k * half - half, at = (int)(Math.Max(0, to) * speed);
                if (k > 1)
                {
                    int goal = (was + half) / thin, mid = at / thin;
                    double best = double.MinValue;
                    int shift = 0;
                    for (int d = -reach; d <= reach; d++)
                    {
                        int from = mid + d;
                        if (from < 0 || from + wide >= m || goal + wide >= m) continue;
                        double s = 0, e = 1e-9;
                        for (int i = 0; i < wide; i += 2) { s += low[from + i] * low[goal + i]; e += low[from + i] * low[from + i]; }
                        s /= Math.Sqrt(e);
                        if (s > best) { best = s; shift = d; }
                    }
                    at = Math.Max(0, (mid + shift) * thin);
                }
                else if (k == 1) at = was = 0;
                for (int i = 0; i < win; i++)
                {
                    int o = to + i, s = at + i;
                    if (o < 0 || o >= made || s >= n) continue;
                    float g = k <= 1 && i < half && o < half && k == 1 ? 1 : w[i];
                    if (k == 0) continue;
                    y[o * 2] += x[s * 2] * g;
                    y[o * 2 + 1] += x[s * 2 + 1] * g;
                }
                was = at;
            }
            return y;
        }

        public static short[] Mono16(float[] x)
        {
            int n = x.Length / 2 / 3;
            short[] d = new short[n];
            for (int i = 0; i < n; i++)
            {
                double s = 0;
                for (int k = -3; k <= 5; k++)
                {
                    int f = Math.Max(0, Math.Min(x.Length / 2 - 1, i * 3 + k));
                    s += (x[f * 2] + x[f * 2 + 1]) * (k < -1 || k > 3 ? 0.06 : k == 1 ? 0.2 : 0.14);
                }
                d[i] = (short)Math.Max(-32768, Math.Min(32767, s / 2 * 32767));
            }
            return d;
        }

        static float[] Voiced(short[] mono, Func<bool> stop)
        {
            const int warm = 94;
            int size = SpeechDetector.Size, count = mono.Length / size, parts = Math.Max(1, Math.Min(Math.Min(6, Environment.ProcessorCount), count / 900));
            float[] p = new float[count];
            Exception bad = null;
            ParameterizedThreadStart work = delegate(object o)
            {
                try
                {
                    int q = (int)o, a = (int)((long)count * q / parts), b = (int)((long)count * (q + 1) / parts);
                    SpeechDetector ear = new SpeechDetector();
                    short[] chunk = new short[size];
                    for (int i = Math.Max(0, a - warm); i < b; i++)
                    {
                        if ((i & 255) == 0 && stop != null && stop()) return;
                        Array.Copy(mono, i * size, chunk, 0, size);
                        double v = ear.Hear(chunk);
                        if (i >= a) p[i] = (float)v;
                    }
                }
                catch (Exception e) { bad = e; }
            };
            Thread[] all = new Thread[parts - 1];
            for (int q = 1; q < parts; q++) { all[q - 1] = new Thread(work) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; all[q - 1].Start(q); }
            work(0);
            foreach (Thread t in all) t.Join();
            if (bad != null) throw bad;
            return p;
        }

        public static List<double[]> Talk(short[] mono, Func<bool> stop)
        {
            List<double[]> spans = new List<double[]>();
            float[] said = Voiced(mono, stop);
            double one = SpeechDetector.Size / 16000.0, from = -1, last = 0;
            for (int i = 0; i < said.Length; i++)
            {
                double p = said[i], t = i * one;
                if (p > 0.5) { if (from < 0) from = t; last = t + one; }
                else if (from >= 0 && p < 0.35 && t - last > 0.3) { if (last - from > 0.2) spans.Add(new[] { from, last }); from = -1; }
            }
            if (from >= 0 && last - from > 0.2) spans.Add(new[] { from, last });
            return spans;
        }

        public static List<double[]> Joined(List<double[]> l, double gap)
        {
            List<double[]> r = new List<double[]>();
            l.Sort(delegate(double[] a, double[] b) { return a[0].CompareTo(b[0]); });
            foreach (double[] s in l)
                if (r.Count > 0 && s[0] - r[r.Count - 1][1] < gap) r[r.Count - 1][1] = Math.Max(r[r.Count - 1][1], s[1]);
                else r.Add(new[] { s[0], s[1] });
            return r;
        }
    }

    sealed class Ducking
    {
        readonly List<double[]> spans;
        readonly double down;
        int near;

        public Ducking(List<double[]> talk, double db) { spans = SoundShape.Joined(new List<double[]>(talk), 1.4); down = db; }

        public double At(double t)
        {
            while (near < spans.Count - 1 && spans[near][1] + 1.2 < t) near++;
            double most = 0;
            for (int i = near; i < spans.Count && i < near + 2; i++)
            {
                double[] s = spans[i];
                double v = t < s[0] ? 1 - (s[0] - t) / 0.35 : t > s[1] ? 1 - (t - s[1]) / 1.0 : 1;
                if (v > most) most = v;
            }
            most = Math.Max(0, Math.Min(1, most));
            return Math.Pow(10, -down * most * most * (3 - 2 * most) / 20);
        }
    }

    sealed class Limiter
    {
        const int Ahead = 288;
        readonly float ceiling;
        readonly float[] line = new float[Ahead * 2], need = new float[Ahead + 1];
        readonly long[] when = new long[Ahead + 1];
        int head, size;
        long at;
        float gain = 1;
        static readonly float Down = (float)(1 - Math.Exp(-6.0 / Ahead)), Up = (float)(1 - Math.Exp(-1 / (0.15 * AudioSource.Rate)));
        public const int Delay = Ahead;

        public Limiter(double top) { ceiling = (float)top; }

        public void Pass(float[] x, int frames)
        {
            for (int i = 0; i < frames; i++, at++)
            {
                float l = x[i * 2], r = x[i * 2 + 1], p = Math.Max(Math.Abs(l), Math.Abs(r)), n = p > ceiling ? ceiling / p : 1;
                while (size > 0 && need[(head + size - 1) % need.Length] >= n) size--;
                need[(head + size) % need.Length] = n;
                when[(head + size) % need.Length] = at;
                size++;
                while (when[head] <= at - Ahead) { head = (head + 1) % need.Length; size--; }
                float want = need[head];
                gain += (want - gain) * (want < gain ? Down : Up);
                int k = (int)(at % Ahead) * 2;
                float ol = line[k] * gain, or = line[k + 1] * gain;
                line[k] = l; line[k + 1] = r;
                x[i * 2] = Math.Max(-1, Math.Min(1, ol));
                x[i * 2 + 1] = Math.Max(-1, Math.Min(1, or));
            }
        }
    }

    sealed class MusicPart
    {
        public double At, From, Length, In, Out;

        public double Gain(double t)
        {
            double a = t - At;
            if (a < 0 || a > Length) return 0;
            double g = 1;
            if (In > 0 && a < In) g = Math.Sin(a / In * Math.PI / 2);
            if (Out > 0 && Length - a < Out) g = Math.Min(g, Math.Sin((Length - a) / Out * Math.PI / 2));
            return g;
        }
    }

    sealed class MusicTrack
    {
        public string Path;
        public double Start, End, Lufs, Bpm;
        public readonly List<double> Beats = new List<double>();
        AudioTrack track;
        AudioBeats beats;
        double lastHit;
        bool steady;

        static readonly List<KeyValuePair<string, MusicTrack>> known = new List<KeyValuePair<string, MusicTrack>>();

        public static MusicTrack Read(string path, double from, CancelToken ct, out string trouble)
        {
            trouble = null;
            string key = path.ToLowerInvariant() + "|" + System.IO.File.GetLastWriteTimeUtc(path).Ticks + "|" + from.ToString("0.###", CultureInfo.InvariantCulture);
            lock (known) foreach (KeyValuePair<string, MusicTrack> k in known) if (k.Key == key) return k.Value;
            MusicTrack m = Listen(path, from, ct, out trouble);
            if (m != null) lock (known) { if (known.Count > 3) known.RemoveAt(0); known.Add(new KeyValuePair<string, MusicTrack>(key, m)); }
            return m;
        }

        static MusicTrack Listen(string path, double from, CancelToken ct, out string trouble)
        {
            AudioInfo info = AudioFile.Load(path, 0, 720, ct, false, new AudioKeep { Seconds = 720 });
            if (info.Error == null && info.Data != null) info.Data.Finish();
            return Of(path, info, from, ct, out trouble);
        }

        public bool Loose { get { return Bpm <= 0 && beats != null && beats.Bpm > 0 && beats.Times.Count >= 16; } }
        public double About { get { return beats == null ? 0 : beats.Bpm; } }

        public static MusicTrack Of(string path, AudioInfo info, double from, CancelToken ct, out string trouble)
        {
            trouble = null;
            string name = System.IO.Path.GetFileName(path);
            if (info.Error != null || info.Data == null || info.Data.Frames == 0 || info.Data.Mix.Kept == null || info.Data.Mix.Kept.Count < 1000) { trouble = "no music could be read from " + name; return null; }
            MusicTrack m = new MusicTrack { Path = path };
            m.Lufs = AudioReport.Measure(info.Data).Integrated;
            if (double.IsNaN(m.Lufs) || double.IsInfinity(m.Lufs)) m.Lufs = -16;
            AudioTrack t = AudioTrack.Build(info.Data.Mix.Kept.ToArray(), info.Data.Mix.DecRate, info.Start, false, ct);
            m.track = t;
            if (t.Count < 10) { trouble = "no music could be read from " + name; return null; }
            List<float> level = new List<float>(t.Level);
            level.Sort();
            double loud = level[(int)(level.Count * 0.9)], quiet = Math.Max(0.0012, loud * 0.012);
            int a = 0, b = t.Count - 1;
            while (a < b && t.Level[a] < quiet) a++;
            while (b > a && t.Level[b] < quiet) b--;
            m.Start = Math.Max(from, Math.Max(0, t.Time(a) - 0.03));
            m.End = t.Time(b) + 0.05;
            if (m.End - m.Start < 1) { trouble = name + " has no music after " + MediaSheet.Stamp(from); return null; }
            List<AudioHit> hits = AudioDetail.Hits(t);
            if (from <= 0) m.Start = Body(t, hits, m.Start, m.End);
            m.lastHit = m.Start;
            foreach (AudioHit h in hits) if (h.Time < m.End && h.Strength > 0.12) m.lastHit = Math.Max(m.lastHit, h.Time);
            int after = Math.Max(0, (int)((m.lastHit - t.Start) * t.Fps)), still = b;
            while (still > after && t.Level[still] < loud * 0.1) still--;
            m.End = Math.Min(m.End, t.Time(still) + 0.7);
            m.beats = AudioDetail.Beats(t, hits);
            m.steady = m.beats.Bpm > 0 && m.beats.Times.Count >= 16 && m.beats.Spread < 0.045 && m.beats.MaxBpm - m.beats.MinBpm < m.beats.Bpm * 0.1;
            if (m.steady)
            {
                m.Bpm = m.beats.Bpm;
                foreach (double v in m.beats.Times) if (v >= m.Start - 0.05) m.Beats.Add(v - m.Start);
            }
            return m;
        }

        static double Body(AudioTrack t, List<AudioHit> hits, double start, double end)
        {
            double[] sum = new double[t.Count + 1];
            for (int i = 0; i < t.Count; i++) sum[i + 1] = sum[i] + t.Level[i];
            int a = Math.Max(0, (int)((start - t.Start) * t.Fps)), b = Math.Min(t.Count, (int)((end - t.Start) * t.Fps)), w = (int)(2 * t.Fps), stop = Math.Min(a + (int)(45 * t.Fps), b - (int)(20 * t.Fps));
            if (b - a < w * 4) return start;
            double all = (sum[b] - sum[a]) / (b - a);
            for (int i = a; i < stop; i++)
            {
                if ((sum[i + w] - sum[i]) / w < all * 0.5) continue;
                double at = t.Time(i);
                if (at < start + 1) return start;
                foreach (AudioHit h in hits) if (h.Time >= at - 0.05 && h.Time < at + 1.5 && h.Strength > 0.2) return h.Time - 0.03;
                return at;
            }
            return start;
        }

        public string Shape(double shift, Func<double, string> clock)
        {
            int one = Math.Max(1, (int)Math.Round(track.Fps));
            List<double[]> l = new List<double[]>();
            for (int i = Math.Max(0, (int)((Start - track.Start) * track.Fps)), end = Math.Min(track.Count, (int)((End - track.Start) * track.Fps)); i + one / 2 < end; i += one)
            {
                double s = 0;
                int n = 0;
                for (int k = i; k < Math.Min(end, i + one); k++) { s += track.Level[k] * track.Level[k]; n++; }
                l.Add(new[] { track.Time(i), track.Time(Math.Min(end, i + one)), 10 * Math.Log10(s / Math.Max(1, n) + 1e-9), n });
            }
            if (l.Count < 8) return "";
            while (l.Count > 1)
            {
                int best = -1;
                double least = double.MaxValue;
                for (int i = 0; i + 1 < l.Count; i++)
                {
                    double shorter = Math.Min(l[i][1] - l[i][0], l[i + 1][1] - l[i + 1][0]), apart = Math.Abs(l[i][2] - l[i + 1][2]) * (shorter < 2.5 ? 0.35 : shorter < 4.5 ? 0.7 : 1);
                    if (apart < least) { least = apart; best = i; }
                }
                if (least > 2.6 && l.Count <= 9) break;
                double[] a = l[best], b = l[best + 1];
                double all = a[3] + b[3];
                l[best] = new[] { a[0], b[1], 10 * Math.Log10((Math.Pow(10, a[2] / 10) * a[3] + Math.Pow(10, b[2] / 10) * b[3]) / all), all };
                l.RemoveAt(best + 1);
            }
            List<AudioHit> hits = AudioDetail.Hits(track);
            double top = -99;
            foreach (double[] s in l) top = Math.Max(top, s[2]);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < l.Count; i++)
            {
                if (i > 0 && l[i][2] - l[i - 1][2] > 2.4)
                {
                    AudioHit hard = null;
                    foreach (AudioHit h in hits) if (Math.Abs(h.Time - l[i][0]) < 1.3 && (hard == null || h.Strength > hard.Strength)) hard = h;
                    if (hard != null) l[i - 1][1] = l[i][0] = hard.Time;
                }
            }
            for (int i = 0; i < l.Count; i++)
            {
                double down = top - l[i][2], rise = i == 0 ? 0 : l[i][2] - l[i - 1][2];
                sb.Append(i == 0 ? "" : ", ").Append(clock(l[i][0] + shift)).Append(" to ").Append(clock(l[i][1] + shift)).Append(' ').Append(down < 1.6 ? "loudest" : down < 4 ? "loud" : down < 8 ? "half as loud" : down < 15 ? "quiet" : "almost silent");
                if (rise > 5 && down < 4) sb.Append(" (it breaks open here)"); else if (rise < -6) sb.Append(" (it drops away here)");
            }
            hits.Sort(delegate(AudioHit a, AudioHit b) { return b.Strength.CompareTo(a.Strength); });
            List<double> hard6 = new List<double>();
            foreach (AudioHit h in hits) if (h.Time > Start + 0.5 && h.Time < End && hard6.Count < 8 && hard6.TrueForAll(delegate(double x) { return Math.Abs(x - h.Time) > 1.5; })) hard6.Add(h.Time);
            hard6.Sort();
            return "How it is built: " + sb + "." + (hard6.Count > 2 ? " Its hardest hits: " + string.Join(", ", hard6.ConvertAll<string>(delegate(double x) { return clock(x + shift); }).ToArray()) + "." : "");
        }

        public List<double> Grid(double seconds)
        {
            List<double> l = new List<double>();
            if (!steady || Beats.Count < 8) return l;
            l.AddRange(Beats);
            double one = 60 / Bpm;
            while (l.Count > 0 && l[0] > one * 1.5) l.Insert(0, l[0] - one);
            while (l[l.Count - 1] < seconds && l.Count < 4000) l.Add(l[l.Count - 1] + one);
            return l;
        }

        float[] Look(double from, double to)
        {
            int a = Math.Max(0, Math.Min(track.Count - 1, (int)((from - track.Start) * track.Fps))), b = Math.Max(a + 1, Math.Min(track.Count, (int)((to - track.Start) * track.Fps)));
            float[] v = new float[12 + AudioTrack.BandCount];
            for (int i = a; i < b; i++)
            {
                if (track.Chroma[i] != null) for (int k = 0; k < 12 && k < track.Chroma[i].Length; k++) v[k] += track.Chroma[i][k];
                if (track.Bands[i] != null) for (int k = 0; k < AudioTrack.BandCount && k < track.Bands[i].Length; k++) v[12 + k] += track.Bands[i][k];
            }
            double s = 0, u = 0;
            for (int k = 0; k < 12; k++) s += v[k] * v[k];
            for (int k = 12; k < v.Length; k++) u += v[k] * v[k];
            s = Math.Sqrt(s) + 1e-9; u = Math.Sqrt(u) + 1e-9;
            for (int k = 0; k < v.Length; k++) v[k] = (float)(v[k] / (k < 12 ? s : u));
            return v;
        }

        static double Apart(float[] a, float[] b)
        {
            double s = 0;
            for (int i = 0; i < a.Length; i++) s += (a[i] - b[i]) * (a[i] - b[i]);
            return s;
        }

        public List<MusicPart> Fit(double need, List<double> cuts)
        {
            double have = End - Start, ring = Math.Max(0, End - lastHit), spare = Math.Min(1.8, ring * 0.7);
            List<MusicPart> l = new List<MusicPart>();
            if (have - need <= spare && have >= need - 0.4) { l.Add(new MusicPart { From = Start, Length = Math.Min(need, have), In = 0.02, Out = have > need ? Math.Min(1.5, need / 3) : 0.02 }); return l; }
            List<double> p = new List<double>();
            if (steady) foreach (double v in beats.Times) { if (v > Start + 1 && v < End - 0.8) p.Add(v); }
            else for (double v = Start + 1; v < End - 1; v += Math.Max(0.25, have / 900)) p.Add(v);
            double one = steady ? 60 / Bpm : 0.5;
            List<float[]> looks = new List<float[]>();
            foreach (double v in p) looks.Add(Look(v, v + one));
            int bar = steady ? beats.Meter : 1, n = p.Count, bi = -1, bj = -1, times = 0;
            double best = double.MaxValue, slack = steady ? spare : Math.Min(spare, 0.3);
            for (int i = 2; i < n - 2; i++)
                for (int j = 2; j < n - 2; j++)
                {
                    int turns = 0;
                    double jump = p[j] - p[i], over;
                    if (jump > 0) over = have - jump - need;
                    else
                    {
                        if (have >= need || -jump < Math.Min(8, have * 0.3)) continue;
                        turns = Math.Max(1, (int)Math.Ceiling((need - have - 0.4) / -jump));
                        if (turns > 40) continue;
                        over = have - jump * turns - need;
                    }
                    if (jump > 0 && have < need || over < -0.4 || over > slack) continue;
                    double at = p[i] - Start, left = need - at;
                    if (jump > 0 && (at < Math.Min(3, need * 0.2) || left < Math.Min(4, need * 0.3))) continue;
                    double cost = Apart(looks[i], looks[j]) + 0.7 * Apart(looks[i - 1], looks[j - 1]) + 0.7 * Apart(looks[i + 1], looks[j + 1]) + 0.12 * Math.Abs(over) + 0.05 * turns;
                    if ((j - i) % bar != 0) cost += 0.5;
                    if (jump > 0 && cuts != null) foreach (double c in cuts) if (Math.Abs(c - at) < 0.2) { cost -= 0.25; break; }
                    if (cost < best) { best = cost; bi = i; bj = j; times = turns; }
                }
            double over2, wide = steady ? 0.06 : 0.5, lead = steady ? 0.012 : -0.25;
            if (bi < 0)
            {
                if (have >= need)
                {
                    double from = End - need - 0.02;
                    l.Add(new MusicPart { From = from, Length = need, In = 0.6, Out = 0.02 });
                    return l;
                }
                double atEnd = 0;
                while (atEnd < need) { double len = Math.Min(have, need - atEnd); l.Add(new MusicPart { At = atEnd, From = Start, Length = len, In = atEnd == 0 ? 0.02 : 0.4, Out = 0.4 }); atEnd += Math.Max(1, len - 0.4); }
                l[l.Count - 1].Out = Math.Min(2, l[l.Count - 1].Length / 2);
                return l;
            }
            double film = 0, src = Start;
            for (int k = 0; k <= Math.Max(1, times); k++)
            {
                bool last = k == Math.Max(1, times);
                double stop = last ? End : p[bi], len = stop - src, begin = film;
                MusicPart m = new MusicPart { At = begin, From = src, Length = len, In = 0.02, Out = 0.02 };
                if (k > 0) { m.At -= wide + lead; m.From -= wide + lead; m.Length += wide + lead; m.In = wide; }
                if (!last) { m.Length -= lead; m.Out = wide; }
                l.Add(m);
                film += len;
                src = p[bj];
            }
            MusicPart e = l[l.Count - 1];
            over2 = e.At + e.Length - need;
            if (over2 > 0.02) { e.Length -= over2; e.Out = Math.Min(1.6, Math.Max(0.4, over2)); }
            e.Out = Math.Max(e.Out, 0.6);
            return l;
        }
    }
}
