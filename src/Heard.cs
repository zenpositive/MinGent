using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class Heard
    {
        sealed class Part
        {
            public double From, To;
            public string Text;
            public List<SaidWord> Words;
        }

        public string Path;
        public double Seconds;
        public short[] Mono = new short[0];
        public List<double[]> Talk = new List<double[]>();
        List<double> blocks = new List<double>();
        readonly List<Part> parts = new List<Part>();
        string kept;

        const double Longest = 7200;
        static readonly Dictionary<string, Heard> known = new Dictionary<string, Heard>();
        static readonly List<string> order = new List<string>();

        static string Mark(string path)
        {
            FileInfo f = new FileInfo(path);
            return f.FullName.ToLowerInvariant() + "|" + f.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + f.Length.ToString(CultureInfo.InvariantCulture);
        }

        public static Heard Known(string path) { Heard h; lock (known) return known.TryGetValue(Mark(path), out h) ? h : null; }

        public static Heard Of(string path, Func<bool> stop, Action<string> phase)
        {
            string id = Mark(path);
            lock (known) { Heard old; if (known.TryGetValue(id, out old)) return old; }
            Heard h = new Heard { Path = path };
            if (phase != null) phase("Listening to " + System.IO.Path.GetFileName(path));
            h.Read(stop, phase);
            if (stop != null && stop()) throw new MediaException("stopped");
            h.Talk = SoundShape.Talk(h.Mono, stop);
            h.Pieces();
            using (MD5 md = MD5.Create()) h.kept = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MinGent", "heard", BitConverter.ToString(md.ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-", "").ToLowerInvariant() + ".json");
            h.Recall();
            lock (known)
            {
                known[id] = h;
                order.Add(id);
                long all = 0;
                foreach (string k in order) all += known[k].Mono.Length;
                while (order.Count > 1 && (all > 120000000 || order.Count > 60)) { all -= known[order[0]].Mono.Length; known.Remove(order[0]); order.RemoveAt(0); }
            }
            return h;
        }

        void Read(Func<bool> stop, Action<string> phase)
        {
            LoudMeter meter = new LoudMeter();
            const int block = 48000;
            float[] x = new float[block * 2];
            List<short[]> all = new List<short[]>();
            int count = 0;
            using (AudioSource s = new AudioSource(Path, 0))
                while (!s.Ended && count < Longest * 16000)
                {
                    if (stop != null && stop()) return;
                    int n = s.Read(x, 0, block);
                    if (n <= 0) break;
                    n -= n % 3;
                    if (n == 0) break;
                    meter.Add(x, 0, n);
                    float[] y = x;
                    if (n < block) { y = new float[n * 2]; Array.Copy(x, y, n * 2); }
                    short[] m = SoundShape.Mono16(y);
                    all.Add(m);
                    count += m.Length;
                    if (phase != null && count / 4800000 > (count - m.Length) / 4800000) phase("Listening to " + System.IO.Path.GetFileName(Path) + " (" + count / 960000 + " minutes)");
                    if (n < block) break;
                }
            Mono = new short[count];
            int at = 0;
            foreach (short[] m in all) { Array.Copy(m, 0, Mono, at, m.Length); at += m.Length; }
            Seconds = count / 16000.0;
            blocks = meter.Blocks;
        }

        void Pieces()
        {
            foreach (double[] s in SoundShape.Joined(Talk, 0.55))
            {
                double a = Math.Max(0, s[0] - 0.15), b = Math.Min(Seconds, s[1] + 0.2);
                while (b - a > 14)
                {
                    double cut = Quiet(a + 7, a + 13);
                    parts.Add(new Part { From = a, To = cut });
                    a = cut;
                }
                parts.Add(new Part { From = a, To = b });
            }
        }

        double Quiet(double from, double to)
        {
            int a = (int)(from * 16000), b = Math.Min(Mono.Length, (int)(to * 16000)), w = 1600, at = b;
            double best = double.MaxValue;
            for (int i = a; i + w < b; i += 160)
            {
                double s = 0;
                for (int k = i; k < i + w; k += 4) s += Math.Abs((int)Mono[k]);
                if (s < best) { best = s; at = i + w / 2; }
            }
            return at / 16000.0;
        }

        void Recall()
        {
            try
            {
                if (!File.Exists(kept)) return;
                foreach (object o in Json.List(Json.TryParse(File.ReadAllText(kept, Encoding.UTF8)), "parts") ?? new List<object>())
                {
                    double from = Json.Num(o, "from");
                    Part p = parts.Find(delegate(Part x) { return Math.Abs(x.From - from) < 0.02; });
                    if (p == null) continue;
                    p.Text = Json.Str(o, "text") ?? "";
                    p.Words = WordTimes.Back(p.Text, p.From, Json.Str(o, "times"));
                }
                Set(parts.FindAll(delegate(Part p) { return p.Text != null && p.Words == null; }), null);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void Keep()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(kept));
                List<object> l = new List<object>();
                foreach (Part p in parts) if (p.Text != null) l.Add(Json.O("from", Math.Round(p.From, 3), "text", p.Text, "times", WordTimes.Kept(p.Words, p.From)));
                File.WriteAllText(kept, Json.Write(Json.O("parts", l)), Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public bool Speaks(double from, double to)
        {
            double s = 0;
            foreach (double[] t in Talk) s += Math.Max(0, Math.Min(t[1], to) - Math.Max(t[0], from));
            return s > Math.Min(1.2, (to - from) * 0.25);
        }

        public double Missing(double from, double to)
        {
            double s = 0;
            foreach (Part p in parts) if (p.Text == null && p.To > from && p.From < to) s += p.To - p.From;
            return s;
        }

        public string By;

        public string Listen(ToolContext ctx, double from, double to, Action<string> phase)
        {
            List<Part> want = parts.FindAll(delegate(Part p) { return p.Text == null && p.To > from && p.From < to; });
            if (want.Count == 0) return null;
            StringBuilder theirs = new StringBuilder();
            Msg[] all = ctx.Session == null ? new Msg[0] : ctx.Session.History.ToArray();
            for (int i = all.Length - 1; i >= 0 && theirs.Length < 1500; i--) if (all[i].Role == "user" && !all[i].Hidden) theirs.Append(all[i].Text).Append(' ');
            string lang = Phrases.Of(theirs.ToString()), bad = Hear(ctx, want, lang, false, phase);
            if (bad == null && Mixed(want, By == null && lang.Length > 0 && Script(FilmCast.Letter(lang)) == 0 && !Dictation.Knows(lang)))
            {
                foreach (Part p in want) { p.Text = null; p.Words = null; }
                bad = Hear(ctx, want, lang, true, phase);
            }
            if (bad == null)
            {
                Set(want, delegate { return ctx.Ct != null && ctx.Ct.IsCancelled; });
                if (ctx.Ct != null && ctx.Ct.IsCancelled) bad = "stopped";
            }
            if (bad == null) Keep(); else foreach (Part p in want) { p.Text = null; p.Words = null; }
            return bad;
        }

        static int Script(char c)
        {
            return c < 0x0250 || c >= 0x1E00 && c < 0x1F00 ? 0 : c >= 0x0370 && c < 0x0400 || c >= 0x1F00 && c < 0x2000 ? 1 : c >= 0x0400 && c < 0x0530 ? 2 : c >= 0x0590 && c < 0x0600 ? 3 : c >= 0x0600 && c < 0x0780 ? 4 : c >= 0x0900 && c < 0x0E00 ? 5 : c >= 0x0E00 && c < 0x0E80 ? 6
                : c >= 0x3040 && c < 0x3100 || c >= 0x4E00 && c < 0xA000 ? 7 : c >= 0xAC00 && c < 0xD7B0 ? 8 : 9;
        }

        static bool Mixed(List<Part> l, bool foreign)
        {
            int[] n = new int[10], pieces = new int[10];
            int all = 0;
            foreach (Part p in l)
            {
                int[] here = new int[10];
                foreach (char c in p.Text ?? "") if (char.IsLetter(c)) { here[Script(c)]++; all++; }
                for (int i = 0; i < 10; i++) { n[i] += here[i]; if (here[i] > 3) pieces[i]++; }
            }
            int kinds = 0;
            for (int i = 1; i < 10; i++) if (n[i] > all * 0.05 && pieces[i] > 0) kinds++;
            return all > 40 && kinds > (foreign ? 0 : 1);
        }

        static bool Online(ToolContext ctx, string why)
        {
            if (ctx.Cfg.Model != null && ctx.Cfg.Model.Cloud) return true;
            PermissionAsk a = new PermissionAsk { Kind = "web", Title = "Use the internet", Detail = "A speech model at OpenRouter writes down what is said in the recording.", Key = "web", Reason = why + " Only the sound leaves your PC." };
            return ctx.Cfg.WebAllowed && (ctx.Session.Perms.Auto || ctx.Approve(a));
        }

        string Hear(ToolContext ctx, List<Part> want, string lang, bool strange, Action<string> phase)
        {
            CancelToken ct = ctx.Ct;
            Func<byte[], string[]> hear;
            Action done;
            string by, none = Dictation.Listener(lang, strange, delegate(string why) { return Online(ctx, why); }, ct, phase, out hear, out done, out by);
            if (none != null) return none;
            By = by;
            try
            {
                for (int i = 0; i < want.Count; i++)
                {
                    Part p = want[i];
                    phase("Listening to what is said" + (want.Count > 1 ? " (" + (i + 1) + " of " + want.Count + ")" : ""));
                    int a = (int)(p.From * 16000), n = Math.Min(Mono.Length, (int)(p.To * 16000)) - a;
                    if (n < 1600) { p.Text = ""; continue; }
                    string[] got = hear(SpeechHttp.Wav(Mono, a, n, 16000));
                    if (ct.IsCancelled) return "stopped";
                    if (got[0] != null) return got[0];
                    p.Text = Narrator.Clean(SpeechHttp.Clean(got[1]));
                }
                return null;
            }
            finally { done(); }
        }

        void Set(List<Part> want, Func<bool> stop)
        {
            List<WordTimes.Piece> all = new List<WordTimes.Piece>(), now = new List<WordTimes.Piece>();
            foreach (Part p in parts)
            {
                bool mine = want.Contains(p);
                if (mine) p.Words = new List<SaidWord>();
                if (string.IsNullOrEmpty(p.Text)) continue;
                WordTimes.Piece w = new WordTimes.Piece { Mono = Mono, From = (int)(p.From * 16000), To = Math.Min(Mono.Length, (int)(p.To * 16000)), At = p.From, Text = p.Text };
                all.Add(w);
                if (!mine) continue;
                now.Add(w);
                p.Words = w.Words;
            }
            if (now.Count > 0) WordTimes.Set(all, now, stop);
        }

        public List<SaidWord> Words(double from, double to)
        {
            List<SaidWord> l = new List<SaidWord>();
            foreach (Part p in parts)
                if (p.Words != null && p.To > from && p.From < to)
                    foreach (SaidWord w in p.Words) if ((w.From + w.To) / 2 >= from && (w.From + w.To) / 2 < to) l.Add(w);
            return l;
        }

        public double Loud(double from, double to, bool speech)
        {
            List<double> m = new List<double>();
            for (int i = Math.Max(0, (int)(from * 10)); i + 4 <= blocks.Count && i < to * 10; i++)
            {
                double mid = i / 10.0 + 0.2;
                if (speech && !Talk.Exists(delegate(double[] t) { return mid > t[0] && mid < t[1]; })) continue;
                m.Add((blocks[i] + blocks[i + 1] + blocks[i + 2] + blocks[i + 3]) / 4);
            }
            return LoudMeter.Gated(m);
        }

        public bool OnlySpeech
        {
            get
            {
                double talk = 0;
                foreach (double[] t in Talk) talk += t[1] - t[0];
                if (Talk.Count == 0 || talk < 1.5 || talk < Mono.Length / 16000.0 * 0.4) return false;
                int a = (int)(Talk[0][0] * 16000), b = Math.Min(Mono.Length, (int)(Talk[Talk.Count - 1][1] * 16000)), n = 0, still = 0;
                List<double> level = new List<double>();
                for (int i = a; i + 1600 <= b; i += 1600)
                {
                    double s = 0;
                    for (int k = i; k < i + 1600; k += 2) s += (double)Mono[k] * Mono[k];
                    level.Add(Math.Sqrt(s / 800));
                }
                if (level.Count < 8) return true;
                List<double> order = new List<double>(level);
                order.Sort();
                double loud = order[(int)(order.Count * 0.8)];
                foreach (double v in level) { n++; if (v < loud * 0.04) still++; }
                return still > n * 0.05;
            }
        }

        public double Noise(double from, double to)
        {
            List<double> m = new List<double>();
            for (int i = Math.Max(0, (int)(from * 10)); i < blocks.Count && i < to * 10; i++)
            {
                double mid = i / 10.0 + 0.05;
                if (blocks[i] > 1e-12 && !Talk.Exists(delegate(double[] t) { return mid > t[0] - 0.15 && mid < t[1] + 0.25; })) m.Add(blocks[i]);
            }
            if (m.Count < 3) return -100;
            m.Sort();
            return LoudMeter.Level(m[m.Count / 2]);
        }

        static string Key(string s) { return Regex.Replace((s ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD), @"[^\p{L}\p{Nd}]+", ""); }

        static bool Alike(string a, string b)
        {
            if (a == b) return true;
            if (a.Length < 4 || b.Length < 4) return false;
            int n = Math.Min(a.Length, b.Length), same = 0;
            while (same < n && a[same] == b[same]) same++;
            return same >= Math.Max(3, n - 2) || Apart(a, b) <= Math.Max(1, Math.Max(a.Length, b.Length) / 4);
        }

        static int Apart(string a, string b)
        {
            int[] d = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) d[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int was = d[0];
                d[0] = i;
                for (int j = 1; j <= b.Length; j++) { int up = d[j]; d[j] = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), was + (a[i - 1] == b[j - 1] ? 0 : 1)); was = up; }
            }
            return d[b.Length];
        }

        static double Match(List<SaidWord> words, int at, List<string> want)
        {
            int hit = 0, i = at, over = 0;
            foreach (string w in want)
            {
                for (int k = i; k < Math.Min(words.Count, i + 3); k++) if (Alike(Key(words[k].Text), w)) { hit++; over += k - i; i = k; break; }
                i++;
            }
            return hit / (double)want.Count - 0.03 * over;
        }

        public static double[] Find(List<SaidWord> words, string said, double after, out string trouble)
        {
            trouble = null;
            string[] ends = Regex.Split((said ?? "").Trim(), @"\s*(?:\.{3,}|\u2026)\s*");
            List<List<string>> want = new List<List<string>>();
            foreach (string e in ends) { List<string> l = new List<string>(); foreach (string w in Regex.Split(e, @"\s+")) if (Key(w).Length > 0) l.Add(Key(w)); if (l.Count > 0) want.Add(l); }
            if (want.Count == 0) { trouble = "said has no words in it"; return null; }
            List<string> first = want[0], last = want[want.Count - 1];
            int whole = want.Count == 1 ? first.Count : 0;
            List<string> head = first.GetRange(0, Math.Min(7, first.Count)), tail = last.GetRange(Math.Max(0, last.Count - 7), Math.Min(7, last.Count));
            int from = -1;
            double best = 0;
            for (int i = 0; i < words.Count; i++)
            {
                if (words[i].From < after - 0.05) continue;
                double s = Match(words, i, head);
                if (s > best + 0.01) { best = s; from = i; }
            }
            if (from < 0 || best < 0.6) { trouble = "\"" + OfficeXml.Short(string.Join(" ", ends), 60) + "\" is not said there"; return null; }
            while (from < words.Count - 1 && !Alike(Key(words[from].Text), head[0]) && head.Count > 1 && Alike(Key(words[from + 1].Text), head[0])) from++;
            int to = from + head.Count - 1;
            if (whole == 0 || whole > head.Count)
            {
                int low = whole > 0 ? from + Math.Max(0, whole - tail.Count - whole / 4 - 3) : from + 1, high = whole > 0 ? Math.Min(words.Count - 1, from + whole + whole / 4 + 3) : words.Count - 1, end = -1;
                best = 0;
                for (int i = low; i <= high; i++) { double s = Match(words, i, tail) - (whole > 0 ? Math.Abs(i + tail.Count - from - whole) * 0.004 : 0); if (s > best + 0.01) { best = s; end = i; } }
                if (end < 0 || best < 0.55) { trouble = "the end of \"" + OfficeXml.Short(string.Join(" ", tail.ToArray()), 50) + "\" is not said after its beginning"; return null; }
                to = Math.Min(words.Count - 1, end + tail.Count - 1);
                for (int k = Math.Min(words.Count - 1, to + 2); k >= Math.Max(end, to - 2); k--) if (Alike(Key(words[k].Text), tail[tail.Count - 1])) { to = k; break; }
            }
            to = Math.Min(words.Count - 1, Math.Max(from, to));
            double before = from > 0 ? words[from - 1].To : 0, next = to + 1 < words.Count ? words[to + 1].From : words[to].To + 0.6;
            double a = Math.Max(before + Math.Max(0, words[from].From - before) * 0.5, words[from].From - 0.1), b = Math.Min(next - Math.Max(0, next - words[to].To) * 0.4, words[to].To + 0.18);
            return new[] { Math.Max(0, a), Math.Max(a + 0.1, b) };
        }

        public static List<double[]> Spots(List<SaidWord> words, string wish)
        {
            List<double[]> l = new List<double[]>();
            List<string> want = new List<string>();
            bool more = wish.TrimEnd().EndsWith("*", StringComparison.Ordinal);
            foreach (string w in Regex.Split(wish, @"\s+")) if (Key(w).Length > 0) want.Add(Key(w));
            if (want.Count == 0) return l;
            for (int i = 0; i + want.Count <= words.Count; i++)
            {
                bool same = true;
                for (int k = 0; k < want.Count && same; k++) { string has = Key(words[i + k].Text); same = has == want[k] || more && k == want.Count - 1 && has.StartsWith(want[k], StringComparison.Ordinal); }
                if (!same) continue;
                SaidWord a = words[i], b = words[i + want.Count - 1];
                double from = Math.Max(i > 0 ? Math.Min(a.From, words[i - 1].To) : 0, a.From - 0.05), to = i + want.Count < words.Count ? Math.Min(b.To + 0.06, Math.Max(b.To, words[i + want.Count].From)) : b.To + 0.06;
                l.Add(new[] { from, to });
            }
            return l;
        }

        static double Weight(string word)
        {
            string w = Regex.Replace(word, @"[^\p{L}\p{Nd}]+", "");
            int digits = 0, vowels = 0;
            bool before = false;
            foreach (char c in w.ToLowerInvariant())
            {
                if (char.IsDigit(c)) digits++;
                bool v = "aeiouy\u00e4\u00f6\u00e5\u00e9\u00e8\u00ea\u00fc\u00e1\u00ed\u00f3\u00fa\u00f5\u00e3".IndexOf(c) >= 0;
                if (v && !before) vowels++;
                before = v;
            }
            return 0.8 + w.Length * 0.42 + vowels * 0.8 + digits * 3.4;
        }

        internal static void Align(List<SaidWord> into, string sentence, short[] mono, int a, int b, double at)
        {
            string[] words = Regex.Split(sentence.Trim(), @"\s+");
            const int step = 160;
            int n = Math.Max(1, (b - a) / step);
            double[] e = new double[n];
            for (int i = 0; i < n; i++)
            {
                double s = 0;
                int f = a + i * step, t = Math.Min(b, f + step);
                for (int k = f; k < t; k++) s += (double)mono[k] * mono[k];
                e[i] = Math.Sqrt(s / Math.Max(1, t - f));
            }
            double[] sorted = (double[])e.Clone();
            Array.Sort(sorted);
            double top = sorted[Math.Max(0, (int)(n * 0.97) - 1)], floor = sorted[(int)(n * 0.06)], quiet = Math.Min(top * 0.16, Math.Max(top * 0.035, floor * 1.9));
            int begin = 0, end = n - 1;
            while (begin < end && e[begin] <= quiet) begin++;
            while (end > begin && e[end] <= quiet) end--;
            begin = Math.Max(0, begin - 2);
            end = Math.Min(n - 1, end + 4);
            List<int[]> rests = new List<int[]>();
            for (int i = begin; i < end; i++)
            {
                if (e[i] > quiet) continue;
                int j = i;
                while (j < end && e[j] <= quiet) j++;
                if (j - i >= 8 && i > begin + 3 && j < end - 3) rests.Add(new[] { i, j });
                i = j;
            }
            for (int i = rests.Count - 1; i > 0; i--) if (rests[i][0] - rests[i - 1][1] < 10) { rests[i - 1][1] = rests[i][1]; rests.RemoveAt(i); }
            while (rests.Count > 24) { int least = 0; for (int i = 1; i < rests.Count; i++) if (rests[i][1] - rests[i][0] < rests[least][1] - rests[least][0]) least = i; rests.RemoveAt(least); }
            int w = words.Length, r = rests.Count;
            double[] sum = new double[w + 1];
            for (int i = 0; i < w; i++) sum[i + 1] = sum[i] + Weight(words[i]);
            double speech = end - begin;
            foreach (int[] x in rests) speech -= x[1] - x[0];
            double rate = Math.Max(1, speech) / Math.Max(0.1, sum[w]);
            double[] opens = new double[r + 2], closes = new double[r + 2];
            for (int k = 0; k <= r; k++) { opens[k] = k == 0 ? begin : rests[k - 1][1]; closes[k + 1] = k == r ? end : rests[k][0]; }
            double[,] cost = new double[w + 1, r + 2];
            int[,] fromW = new int[w + 1, r + 2], fromR = new int[w + 1, r + 2];
            for (int i = 0; i <= w; i++) for (int k = 0; k <= r + 1; k++) cost[i, k] = double.MaxValue;
            cost[0, 0] = 0;
            for (int k = 1; k <= r + 1; k++)
                for (int i = k == r + 1 ? w : 1; i <= w; i++)
                    for (int kb = 0; kb < k; kb++)
                    {
                        double skipped = 0, inner = 0;
                        for (int q = kb; q < k - 1; q++) { double len = rests[q][1] - rests[q][0]; inner += len; skipped += 0.15 + len / 14; }
                        double have = closes[k] - opens[kb] - inner;
                        for (int ib = kb == 0 ? 0 : 1; ib < i; ib++)
                        {
                            if (kb == 0 && ib != 0 || cost[ib, kb] == double.MaxValue) continue;
                            double need = (sum[i] - sum[ib]) * rate, off = (have - need) / (9 + 2.6 * Math.Sqrt(Math.Max(1, need))) * (have < need * 0.55 ? 1.5 : 1);
                            double c = cost[ib, kb] + off * off + skipped;
                            if (k <= r) c += Regex.IsMatch(words[i - 1], @"[.!?\u2026][""\u201D)]*$") ? -1.1 : Regex.IsMatch(words[i - 1], @"[,;:\u2013\u2014-][""\u201D)]*$") ? -0.7 : 0.3;
                            if (c < cost[i, k]) { cost[i, k] = c; fromW[i, k] = ib; fromR[i, k] = kb; }
                        }
                    }
            List<int[]> cuts = new List<int[]>();
            for (int i = w, k = r + 1; k > 0; ) { int ib = fromW[i, k], kb = fromR[i, k]; cuts.Insert(0, new[] { ib, i, kb, k }); i = ib; k = kb; if (i == 0 && k == 0) break; }
            foreach (int[] c in cuts)
            {
                double t = opens[c[2]], length = closes[c[3]] - t, all = Math.Max(0.01, sum[c[1]] - sum[c[0]]);
                for (int i = c[0]; i < c[1]; i++)
                {
                    double len = length * (sum[i + 1] - sum[i]) / all, stop = t + len;
                    if (i < c[1] - 1)
                    {
                        int mid = (int)Math.Round(stop), best = mid;
                        for (int q = Math.Max((int)t + 4, mid - 6); q <= Math.Min(n - 1, mid + 6); q++) if (e[q] + Math.Abs(q - mid) * top * 0.012 < e[Math.Min(n - 1, best)] + Math.Abs(best - mid) * top * 0.012) best = q;
                        stop = Math.Max(t + 3, Math.Min(t + len + 8, best));
                    }
                    into.Add(new SaidWord { Text = words[i], From = at + t / 100, To = at + Math.Min(n, stop + (i == c[1] - 1 ? 3 : 0)) / 100, Ends = i == w - 1 || Regex.IsMatch(words[i], @"[.!?\u2026][""\u201D)]*$") });
                    t = stop;
                }
            }
        }
    }
}
