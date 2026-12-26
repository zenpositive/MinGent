using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class SaidWord
    {
        public string Text;
        public double From, To;
        public bool Ends;
    }

    sealed class Spoken
    {
        public float[] Data = new float[0];
        public readonly List<SaidWord> Words = new List<SaidWord>();
        public double Seconds { get { return Data.Length / 2.0 / AudioSource.Rate; } }

        static string Key(string s) { return Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}\p{Nd}]+", ""); }

        public List<double> Marks(string shown)
        {
            List<double> l = new List<double>();
            int at = 0;
            foreach (string w in Regex.Split((shown ?? "").Trim(), @"\s+"))
            {
                string k = Key(w);
                if (k.Length == 0) { l.Add(l.Count == 0 ? 0 : l[l.Count - 1]); continue; }
                int hit = -1;
                for (int i = at; i < Words.Count && i < at + 14; i++) if (Key(Words[i].Text) == k) { hit = i; break; }
                if (hit < 0) return null;
                l.Add(Words[hit].From);
                at = hit + 1;
            }
            return l.Count == 0 ? null : l;
        }

        public double Cue(string text, double after)
        {
            List<string> want = new List<string>();
            foreach (string w in Regex.Split(text ?? "", @"\s+")) if (Key(w).Length > 3 || Regex.IsMatch(w, @"\d")) want.Add(Key(w));
            if (want.Count == 0) foreach (string w in Regex.Split(text ?? "", @"\s+")) if (Key(w).Length > 0) want.Add(Key(w));
            foreach (string k in want)
                foreach (SaidWord s in Words)
                {
                    string h = Key(s.Text);
                    if (s.From > after && (h == k || k.Length > 4 && h.Length > 4 && h.Substring(0, 5) == k.Substring(0, 5))) return s.From;
                }
            return -1;
        }
    }

    static class Narrator
    {
        const int Rate = AudioSource.Rate;
        static readonly Dictionary<string, Spoken> takes = new Dictionary<string, Spoken>();
        static readonly List<string> order = new List<string>();
        static readonly Regex Sentence = new Regex(@"(?<=[.!?\u2026][""\u201D\u2019)]*)\s+|\s*\n+\s*", RegexOptions.CultureInvariant);

        public static string Clean(string s) { return Regex.Replace(Regex.Replace(s ?? "", @"[*_`#]+", ""), @"[ \t]+", " ").Trim(); }

        static readonly Regex Done = new Regex(@"\s*<[a-z][a-z ,'-]{1,40}>\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Bare(string s) { return Regex.Replace(Done.Replace(s ?? "", " "), @" +(?=[,.!?;:\n])", "").Trim(); }

        static double Expected(string text)
        {
            double s = 0;
            foreach (Match m in Regex.Matches(text, @"\S+")) { string w = Regex.Replace(m.Value, @"[^\p{L}\p{Nd}]+", ""); s += w.Length * 0.062 + Regex.Matches(w, @"\d").Count * 0.22 + 0.05; }
            return Math.Max(0.4, s + 0.3 * Regex.Matches(text, @"[.!?\u2026](?=\s|$)").Count);
        }

        static List<string> Takes(string block, int most)
        {
            List<string> l = new List<string>();
            string now = "";
            double part = block.Length / Math.Ceiling(block.Length / (double)most);
            foreach (string s in Sentence.Split(block))
            {
                if (s.Trim().Length == 0) continue;
                if (now.Length > 0 && now.Length + s.Length / 2.0 > part) { l.Add(now); now = ""; }
                now += (now.Length > 0 ? " " : "") + s.Trim();
            }
            if (now.Length > 0) l.Add(now);
            return l;
        }

        static string Take(string text, Speaker who, CancelToken ct, out float[] data)
        {
            data = null;
            double best = 99, want = Expected(Bare(text));
            for (int k = 0; k < 3 && !ct.IsCancelled; k++)
            {
                short[] pcm;
                int rate, channels;
                string err = ReadAloud.Record(who.Model.StartsWith("google/", StringComparison.Ordinal) ? text : Bare(text), who, ct, out pcm, out rate, out channels);
                if (err != null) return err;
                float[] made = SoundShape.Stereo(ReadAloud.Trim(pcm, rate, channels, 15, 70), rate, channels);
                double off = Math.Abs(Math.Log(Math.Max(0.05, made.Length / 2.0 / Rate) / want));
                if (off < best) { best = off; data = made; }
                if (best < 0.8) break;
            }
            return null;
        }

        static string Small(string text, Speaker who, CancelToken ct, out float[] data)
        {
            List<float> all = new List<float>();
            data = null;
            foreach (string chunk in SpeechText.Chunks(Bare(text), LocalVoice.Is(who.Model)))
            {
                short[] pcm;
                int rate, channels;
                string err = ReadAloud.Record(chunk, who, ct, out pcm, out rate, out channels);
                if (err != null) return err;
                all.AddRange(SoundShape.Stereo(ReadAloud.Trim(pcm, rate, channels, 15, 70), rate, channels));
            }
            data = all.ToArray();
            return null;
        }

        public static Spoken Say(string text, Speaker who, CancelToken ct, out string trouble)
        {
            trouble = null;
            text = Clean(text);
            string key = who.Key + "|" + text;
            lock (takes) { Spoken old; if (takes.TryGetValue(key, out old)) return old; }
            List<string> parts = new List<string>();
            List<double> rests = new List<double>();
            foreach (string block in Regex.Split(text, who.Whole ? @"\n[ \t]*\n\s*" : @"\n[ \t]*(?=\n)|\n"))
            {
                bool first = true;
                foreach (string s in who.Whole ? Takes(Regex.Replace(block, @"\s+", " ").Trim(), 600) : new List<string>(Sentence.Split(block)))
                    if (Regex.IsMatch(Bare(s), @"[\p{L}\p{Nd}]"))
                    {
                        parts.Add(s.Trim());
                        if (first && rests.Count > 0) rests[rests.Count - 1] = Math.Max(rests[rests.Count - 1], who.Whole ? 0.9 : 0.55);
                        first = false;
                        rests.Add(who.Whole ? 0.38 : 0.3);
                    }
                if (block.Trim().Length == 0 && rests.Count > 0) rests[rests.Count - 1] = 1.1;
            }
            if (parts.Count == 0) { trouble = "there is nothing to say"; return null; }
            string bad = null;
            float[][] made = new float[parts.Count][];
            int next = -1;
            bool own = LocalVoice.Is(who.Model);
            ThreadStart work = delegate
            {
                for (int i = Interlocked.Increment(ref next); i < parts.Count && bad == null && !ct.IsCancelled; i = Interlocked.Increment(ref next))
                {
                    try
                    {
                        float[] data;
                        string err = who.Whole ? Take(parts[i], who, ct, out data) : Small(parts[i], who, ct, out data);
                        if (err != null) { bad = err; return; }
                        made[i] = data ?? new float[0];
                        if (!who.Whole || made[i].Length < Rate) continue;
                        double level = SoundShape.Factor(LoudMeter.Of(made[i]).Lufs, -16, 18);
                        for (int k = 0; k < made[i].Length; k++) made[i][k] = (float)(made[i][k] * level);
                    }
                    catch (Exception e) { bad = "the voice failed: " + e.Message; }
                }
            };
            List<Thread> hands = new List<Thread>();
            for (int i = 1; i < Math.Min(own ? 1 : 4, parts.Count); i++) { Thread t = new Thread(work); t.IsBackground = true; t.Start(); hands.Add(t); }
            work();
            foreach (Thread t in hands) t.Join();
            if (ct.IsCancelled) { trouble = "stopped"; return null; }
            if (bad != null) { trouble = bad; return null; }
            Spoken r = new Spoken();
            List<float> all = new List<float>();
            List<WordTimes.Piece> times = new List<WordTimes.Piece>();
            for (int i = 0; i < parts.Count; i++)
            {
                double at = all.Count / 2.0 / Rate;
                short[] mono = SoundShape.Mono16(made[i]);
                times.Add(new WordTimes.Piece { Mono = mono, From = 0, To = mono.Length, At = at, Text = Bare(parts[i]) });
                all.AddRange(made[i]);
                if (i < parts.Count - 1) all.AddRange(new float[(int)(Rate * rests[i]) * 2]);
            }
            WordTimes.Set(times, times, delegate { return ct.IsCancelled; });
            foreach (WordTimes.Piece p in times) r.Words.AddRange(p.Words);
            r.Data = all.ToArray();
            double g = SoundShape.Factor(LoudMeter.Of(r.Data).Lufs, -16, 18);
            for (int i = 0; i < r.Data.Length; i++) r.Data[i] = (float)(r.Data[i] * g);
            lock (takes)
            {
                takes[key] = r;
                order.Add(key);
                while (order.Count > 60) { takes.Remove(order[0]); order.RemoveAt(0); }
            }
            return r;
        }

        static int Wide(List<SaidWord> l, int n)
        {
            int s = 0;
            for (int i = 0; i < n; i++) s += l[i].Text.Length + (i > 0 ? 1 : 0);
            return s;
        }

        static bool Little(string w) { return Regex.IsMatch(w, @"^\p{L}{1,3}$"); }

        static int Break(List<SaidWord> l, SaidWord next, double full)
        {
            int best = l.Count;
            double top = -99;
            for (int i = 1; i <= l.Count; i++)
            {
                string end = l[i - 1].Text, after = i < l.Count ? l[i].Text : next.Text;
                double size = Wide(l, i) / full, v = size + (Regex.IsMatch(end, @"[,;:][""\u201D)]*$") ? 0.5 : 0) + (Little(end) ? -0.45 : Little(after) ? 0.2 : 0) - (size < 0.4 ? 1 : 0);
                if (v >= top) { top = v; best = i; }
            }
            return best;
        }

        public static List<MediaPlan.Caption> Lines(List<SaidWord> words, bool upright) { return Lines(words, upright, false); }

        public static List<MediaPlan.Caption> Lines(List<SaidWord> words, bool upright, bool single)
        {
            int most = upright ? 22 : 42;
            List<MediaPlan.Caption> l = new List<MediaPlan.Caption>();
            double full = most * (upright || single ? 1.05 : 1.9);
            List<SaidWord> now = new List<SaidWord>();
            Action<int> end = delegate(int n)
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < n; i++) sb.Append(i > 0 ? " " : "").Append(now[i].Text);
                l.Add(new MediaPlan.Caption { Text = sb.ToString(), From = now[0].From, To = now[n - 1].To });
                now.RemoveRange(0, n);
            };
            foreach (SaidWord w in words)
            {
                if (now.Count > 0 && w.From - now[now.Count - 1].To > 0.7) end(now.Count);
                while (now.Count > 0 && Wide(now, now.Count) + 1 + w.Text.Length > full) end(Break(now, w, full));
                now.Add(w);
                if (w.Ends || Regex.IsMatch(w.Text, @"[,;:][""\u201D)]*$") && Wide(now, now.Count) > most * (single ? 0.85 : upright ? 0.7 : 1.15)) end(now.Count);
            }
            if (now.Count > 0) end(now.Count);
            for (int i = 0; i < l.Count; i++)
            {
                l[i].Text = Regex.Replace(l[i].Text, @"[,;.]+$", "");
                double next = i + 1 < l.Count ? l[i + 1].From : double.MaxValue;
                l[i].To = next - l[i].To < 0.5 ? next : Math.Min(next, Math.Max(l[i].To + 0.25, l[i].From + 0.7));
            }
            return l;
        }

        public static string Srt(List<MediaPlan.Caption> l)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < l.Count; i++) sb.Append(i + 1).Append("\r\n").Append(Stamp(l[i].From)).Append(" --> ").Append(Stamp(l[i].To)).Append("\r\n").Append(l[i].Text).Append("\r\n\r\n");
            return sb.ToString();
        }

        static string Stamp(double t)
        {
            TimeSpan s = TimeSpan.FromMilliseconds(Math.Round(Math.Max(0, t) * 1000));
            return ((int)s.TotalHours).ToString("00", CultureInfo.InvariantCulture) + ":" + s.Minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + s.Seconds.ToString("00", CultureInfo.InvariantCulture) + "," + s.Milliseconds.ToString("000", CultureInfo.InvariantCulture);
        }
    }
}
