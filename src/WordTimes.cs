using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MinGent
{
    static class WordTimes
    {
        public sealed class Piece
        {
            public short[] Mono;
            public int From, To;
            public double At;
            public string Text;
            public List<SaidWord> Words = new List<SaidWord>();
            internal string[] Said;
            internal List<Unit> Units;
            internal float[] X, Loud;
            internal int Frames;
            internal List<int[]> Found;
        }

        internal struct Unit { public int Kind, Word; public double Long; public bool Keep; }

        const int Hop = 160, Win = 400, Size = 512, Bands = 24, Few = 13, Wide = 26, Kinds = 31;
        const double Weight = 0.22, Late = 0.007;

        static readonly string[] Names = { "", "#", "a", "e", "i", "o", "u", "y", "\u00e4", "\u00f6", "b", "d", "g", "p", "t", "k", "f", "v", "th", "s", "z", "sh", "ch", "j", "h", "m", "n", "ng", "l", "r", "w" };
        static readonly double[] Lasts = { 0, .08, .085, .085, .085, .085, .085, .085, .085, .085, .07, .055, .07, .09, .07, .085, .09, .06, .07, .1, .085, .105, .11, .07, .055, .07, .062, .07, .062, .055, .06 };
        static readonly Dictionary<string, int> Kind = Numbered();
        static readonly Dictionary<char, string> Sounds = Spelled();
        static readonly double[,] BandOf = Mel();
        static readonly double[] Cosine = Dct(), Window = Hann();
        static readonly double[] PriorMean = new double[Kinds * Wide], PriorVar = new double[Kinds * Wide];

        static WordTimes()
        {
            byte[] b = Convert.FromBase64String(Learned);
            for (int i = 0; i < Kinds * Wide; i++) { PriorMean[i] = (sbyte)b[i] / 40.0; PriorVar[i] = Math.Exp((sbyte)b[Kinds * Wide + i] / 40.0); }
        }

        static Dictionary<string, int> Numbered()
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            for (int i = 1; i < Names.Length; i++) d[Names[i]] = i;
            return d;
        }

        static Dictionary<char, string> Spelled()
        {
            Dictionary<char, string> d = new Dictionary<char, string>();
            foreach (string p in ("e:\u00e9\u00e8\u00ea\u00eb\u0119\u011b\u0435\u0451\u044d\u03b5\u03ad a:\u00e1\u00e0\u00e2\u00e3\u0105\u0103\u0430\u044f\u03b1\u03ac i:\u00ed\u00ec\u00ee\u00ef\u0131\u0438\u044b\u0456\u0457\u03b9\u03af\u03b7\u03ae\u03c5\u03cd o:\u00f3\u00f2\u00f4\u00f5\u00e5\u043e\u03bf\u03cc\u03c9\u03ce u:\u00fa\u00f9\u00fb\u016f\u0443\u044e y:\u00fc\u0171\u00fd \u00e4:\u00e6 \u00f6:\u00f8\u0153\u0151 "
                + "b:\u0431 d:\u0434\u010f g:\u0433\u011f\u03b3 p:\u043f\u03c0\u03c8 t:\u0442\u03c4\u0165 k:cq\u043a\u03ba\u03be f:\u0444\u03c6 v:\u0432\u03b2 th:\u03b8\u03b4\u00fe\u00f0 s:x\u00e7\u00df\u015b\u0441\u0446\u03c3\u03c2 z:\u017e\u017a\u017c\u0437\u0436\u03b6 sh:\u0161\u015f\u0448\u0449 ch:\u010d\u0107\u0447 j:\u0439 h:\u0445\u03c7 m:\u043c\u03bc n:\u00f1\u0144\u0148\u043d\u03bd l:\u043b\u03bb\u013a\u013e r:\u0440\u03c1\u0159\u0155 w:\u0142").Split(' '))
            {
                int c = p.IndexOf(':');
                foreach (char x in p.Substring(c + 1)) d[x] = p.Substring(0, c);
            }
            return d;
        }

        static double[,] Mel()
        {
            double[,] w = new double[Bands, Size / 2 + 1];
            double low = 1127 * Math.Log(1 + 80 / 700.0), high = 1127 * Math.Log(1 + 7600 / 700.0);
            double[] at = new double[Bands + 2];
            for (int i = 0; i < at.Length; i++) at[i] = 700 * (Math.Exp((low + (high - low) * i / (Bands + 1)) / 1127) - 1) / (16000.0 / Size);
            for (int i = 0; i < Bands; i++)
                for (int k = 0; k <= Size / 2; k++)
                    if (k > at[i] && k <= at[i + 1]) w[i, k] = (k - at[i]) / (at[i + 1] - at[i]);
                    else if (k > at[i + 1] && k < at[i + 2]) w[i, k] = (at[i + 2] - k) / (at[i + 2] - at[i + 1]);
            return w;
        }

        static double[] Dct()
        {
            double[] d = new double[Few * Bands];
            for (int c = 0; c < Few; c++) for (int b = 0; b < Bands; b++) d[c * Bands + b] = Math.Cos(Math.PI * c * (b + 0.5) / Bands) * Math.Sqrt(2.0 / Bands);
            return d;
        }

        static double[] Hann()
        {
            double[] w = new double[Win];
            for (int i = 0; i < Win; i++) w[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (Win - 1));
            return w;
        }

        static readonly Regex Hum = new Regex(@"^(u+m+|u+h+|h+m+|m+|a+h+|e+h+|\u00f6+h*|\u00e4+h+|e+r+m+)$|^e+r+(?=[,.\u2026-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static void Read(string word, int no, List<Unit> into)
        {
            string w = word.ToLowerInvariant(), bare = Regex.Replace(w, @"^[^\p{L}\p{Nd}]+|[^\p{L}\p{Nd}]+$", "");
            bool hum = Hum.IsMatch(bare) || Regex.IsMatch(w, @"^e+r+[,.\u2026-]");
            int first = into.Count, main = -1;
            string before = null;
            for (int i = 0; i < w.Length; i++)
            {
                char c = w[i], next = i + 1 < w.Length ? w[i + 1] : ' ', third = i + 2 < w.Length ? w[i + 2] : ' ';
                string s = null;
                int many = 1;
                if (char.IsDigit(c) || "%\u20ac\u00a3$+=\u00b0@".IndexOf(c) >= 0) { s = "#"; many = 3; }
                else if (c == '&') { s = "#"; many = 2; }
                else if (!char.IsLetter(c)) { before = null; continue; }
                else if (c == 's' && next == 'c' && third == 'h') { s = "sh"; i += 2; }
                else if (c == 't' && next == 'c' && third == 'h') { s = "ch"; i += 2; }
                else if (next == 'h' && (c == 's' || c == 'c' || c == 't')) { s = c == 's' ? "sh" : c == 'c' ? "ch" : "th"; i++; }
                else if (c == 'p' && next == 'h') { s = "f"; i++; }
                else if (c == 'c' && next == 'k') { s = "k"; i++; }
                else if (c == 'n' && next == 'g') { s = "ng"; i++; }
                else if (c == 'w' && next == 'h') { s = "w"; i++; }
                else if (c == 'q' && next == 'u') { into.Add(new Unit { Kind = Kind["k"], Word = no, Long = Lasts[Kind["k"]] }); s = "w"; i++; }
                else if (c == 'c' && "eiy\u00e9\u00e8".IndexOf(next) >= 0) s = "s";
                else if (c >= 0x3040 && c < 0xD7B0) { s = "#"; many = 2; }
                else if (!Sounds.TryGetValue(c, out s)) s = c.ToString();
                int kind;
                if (!Kind.TryGetValue(s, out kind)) kind = 1;
                if (s == before && many == 1 && into.Count > first)
                {
                    Unit u = into[into.Count - 1];
                    u.Long = Lasts[kind] * 1.5;
                    into[into.Count - 1] = u;
                    continue;
                }
                for (int k = 0; k < many; k++) into.Add(new Unit { Kind = kind, Word = no, Long = Lasts[kind] * (hum ? 3.2 : 1) });
                before = s;
            }
            if (into.Count == first) into.Add(new Unit { Kind = 1, Word = no, Long = Lasts[1] });
            double best = -1;
            for (int i = first; i < into.Count; i++)
            {
                int k = into[i].Kind;
                if (k > 9) continue;
                double v = (k != 3 ? 10 : 0) + into[i].Long;
                if (v > best + 1e-9) { best = v; main = i; }
            }
            if (main < 0) main = first;
            Unit m = into[main];
            m.Keep = true;
            into[main] = m;
        }

        static void Hear(Piece p)
        {
            int length = p.To - p.From, n = Math.Max(1, length / Hop);
            p.Frames = n;
            p.X = new float[n * Wide];
            p.Loud = new float[n];
            double[] re = new double[Size], im = new double[Size], mel = new double[Bands];
            for (int f = 0; f < n; f++)
            {
                Array.Clear(re, 0, Size);
                Array.Clear(im, 0, Size);
                int a = p.From + f * Hop;
                for (int i = 0; i < Win; i++)
                {
                    int k = a + i;
                    double s = k < p.Mono.Length ? p.Mono[k] : 0, was = k > 0 && k - 1 < p.Mono.Length ? p.Mono[k - 1] : 0;
                    re[i] = (s - 0.97 * was) / 32768 * Window[i];
                }
                AudioMath.Fft(re, im, Size);
                double sum = 0;
                for (int b = 0; b < Bands; b++)
                {
                    double e = 0;
                    for (int k = 0; k <= Size / 2; k++) { double w = BandOf[b, k]; if (w > 0) e += w * (re[k] * re[k] + im[k] * im[k]); }
                    mel[b] = Math.Log(e + 1e-9);
                    sum += mel[b];
                }
                p.Loud[f] = (float)(sum / Bands);
                for (int c = 0; c < Few; c++) { double v = 0; for (int b = 0; b < Bands; b++) v += mel[b] * Cosine[c * Bands + b]; p.X[f * Wide + c] = (float)v; }
            }
            for (int f = 0; f < n; f++)
                for (int c = 0; c < Few; c++)
                {
                    int p1 = Math.Min(n - 1, f + 1), p2 = Math.Min(n - 1, f + 2), m1 = Math.Max(0, f - 1), m2 = Math.Max(0, f - 2);
                    p.X[f * Wide + Few + c] = (float)((2 * (p.X[p2 * Wide + c] - p.X[m2 * Wide + c]) + p.X[p1 * Wide + c] - p.X[m1 * Wide + c]) / 10 * 3);
                }
        }

        static void Even(List<Piece> all)
        {
            List<float> loud = new List<float>();
            foreach (Piece p in all) loud.AddRange(p.Loud);
            if (loud.Count == 0) return;
            float[] sorted = loud.ToArray();
            Array.Sort(sorted);
            double limit = sorted[(int)((sorted.Length - 1) * 0.95)] - 4.5, n = 0;
            double[] s = new double[Wide], q = new double[Wide];
            foreach (Piece p in all)
                for (int f = 0; f < p.Frames; f++)
                {
                    if (p.Loud[f] <= limit) continue;
                    n++;
                    for (int c = 0; c < Wide; c++) { double v = p.X[f * Wide + c]; s[c] += v; q[c] += v * v; }
                }
            if (n < 5) return;
            for (int c = 0; c < Wide; c++) { s[c] /= n; q[c] = Math.Sqrt(Math.Max(0, q[c] / n - s[c] * s[c])) + 1e-3; }
            foreach (Piece p in all) for (int f = 0; f < p.Frames; f++) for (int c = 0; c < Wide; c++) p.X[f * Wide + c] = (float)((p.X[f * Wide + c] - s[c]) / q[c]);
        }

        static List<int[]> Path(Piece p, double[] mean, double[] var)
        {
            int T = p.Frames;
            double[] half = new double[Kinds * Wide], start = new double[Kinds], like = new double[Kinds];
            for (int k = 0; k < Kinds; k++) for (int c = 0; c < Wide; c++) { half[k * Wide + c] = 0.5 / var[k * Wide + c]; start[k] -= 0.5 * Math.Log(var[k * Wide + c]); }
            bool[] used = new bool[Kinds];
            foreach (Unit u in p.Units) used[u.Kind] = true;
            float[][] sum = new float[Kinds][];
            for (int k = 0; k < Kinds; k++) sum[k] = new float[T + 1];
            double spoken = 0;
            for (int t = 0; t < T; t++)
            {
                double top = double.MinValue, a = double.MinValue, b = double.MinValue, d = double.MinValue;
                for (int k = 0; k < Kinds; k++)
                {
                    double v = start[k];
                    int m = k * Wide, x = t * Wide;
                    for (int c = 0; c < Wide; c++) { double z = p.X[x + c] - mean[m + c]; v -= z * z * half[m + c]; }
                    like[k] = v;
                    if (v > top) top = v;
                }
                for (int k = 0; k < Kinds; k++)
                {
                    double v = Math.Max(like[k], top - 60) * Weight;
                    sum[k][t + 1] = (float)(sum[k][t] + v);
                    if (k == 0) { like[0] = v; continue; }
                    if (v > a) { d = b; b = a; a = v; } else if (v > b) { d = b; b = v; } else if (v > d) d = v;
                }
                if (like[0] < (a + b + d) / 3) spoken += 0.01;
            }
            double want = 0;
            foreach (Unit u in p.Units) want += u.Long;
            double rate = Math.Max(0.55, Math.Min(1.8, Math.Max(spoken, 0.003 * T) / Math.Max(0.01, want)));
            List<Unit> all = new List<Unit>();
            int last = -1;
            foreach (Unit u in p.Units) { if (u.Word != last) { all.Add(new Unit { Word = -1 }); last = u.Word; } all.Add(u); }
            all.Add(new Unit { Word = -1 });
            if (all.Count * (long)T > 40000000) return null;
            const float none = -1e15f;
            float[] V = new float[T + 1], N = new float[T + 1], Q = new float[T + 1];
            for (int t = 1; t <= T; t++) V[t] = none;
            short[][] back = new short[all.Count][];
            int[][] rest = new int[all.Count][];
            int low = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Unit u = all[i];
                float[] P = sum[u.Kind];
                if (u.Word < 0)
                {
                    int[] r = rest[i] = new int[T + 1];
                    float best = none * 2;
                    int from = 0;
                    for (int t = 0; t <= T; t++)
                    {
                        float q = V[t] <= none ? none * 2 : V[t] - P[t];
                        if (q > best) { best = q; from = t; }
                        float c = best <= none ? none : best + P[t] - 0.8f;
                        if (c > V[t]) { N[t] = c; r[t] = t - from; } else N[t] = V[t];
                    }
                }
                else
                {
                    short[] b = back[i] = new short[T + 1];
                    double mu = u.Long * rate * 100;
                    float skip = (float)(2.2 * (u.Kind == 3 || u.Kind == 24 ? 1 : u.Kind < 10 && u.Kind > 1 ? 2 : 2.6));
                    for (int t = 0; t <= T; t++) { Q[t] = V[t] <= none ? none * 2 : V[t] - P[t]; N[t] = none * 2; }
                    int most = Math.Min(T, 45 + (int)(mu * 1.5));
                    for (int d = 2; d < most; d++)
                    {
                        double z = Math.Log(d / mu) / 0.45;
                        float pay = (float)(0.5 * z * z);
                        for (int t = d + low; t <= T; t++) { float c = Q[t - d] - pay; if (c > N[t]) { N[t] = c; b[t] = (short)d; } }
                    }
                    for (int t = 0; t <= T; t++)
                    {
                        float c = N[t] <= none ? none : N[t] + P[t];
                        if (!u.Keep && V[t] > none && V[t] - skip > c) { c = V[t] - skip; b[t] = 0; }
                        N[t] = c;
                    }
                }
                float[] swap = V; V = N; N = swap;
                while (low < T && V[low] <= none) low++;
            }
            if (V[T] <= none) return null;
            List<int[]> l = new List<int[]>();
            for (int i = all.Count - 1, t = T; i >= 0; i--)
            {
                int d = back[i] != null ? back[i][t] : rest[i][t];
                l.Add(new[] { all[i].Kind, t - d, t, all[i].Word });
                t -= d;
            }
            l.Reverse();
            return l;
        }

        static void Learn(List<Piece> from, double[] mean, double[] var)
        {
            double[] n = new double[Kinds], s = new double[Kinds * Wide], q = new double[Kinds * Wide];
            foreach (Piece p in from)
            {
                if (p.Found == null) continue;
                foreach (int[] g in p.Found)
                    for (int t = g[1]; t < g[2]; t++)
                        for (int twice = 0; twice < (g[0] > 1 ? 2 : 1); twice++)
                        {
                            int k = twice == 0 ? g[0] : 1;
                            n[k]++;
                            for (int c = 0; c < Wide; c++) { double v = p.X[t * Wide + c]; s[k * Wide + c] += v; q[k * Wide + c] += v * v; }
                        }
            }
            const double hold = 150;
            for (int k = 0; k < Kinds; k++)
                for (int c = 0; c < Wide; c++)
                {
                    int i = k * Wide + c;
                    double m = PriorMean[i], v = PriorVar[i];
                    mean[i] = (s[i] + hold * m) / (n[k] + hold);
                    var[i] = Math.Max(0.05, (q[i] + hold * (v + m * m)) / (n[k] + hold) - mean[i] * mean[i]);
                }
        }

        public static void Set(List<Piece> all, List<Piece> wanted, Func<bool> stop)
        {
            foreach (Piece p in all)
            {
                p.Units = new List<Unit>();
                p.Said = Regex.Split((p.Text ?? "").Trim(), @"\s+");
                p.Words.Clear();
                if (Regex.IsMatch(p.Text ?? "", @"[\p{L}\p{Nd}]")) for (int i = 0; i < p.Said.Length; i++) Read(p.Said[i], i, p.Units);
            }
            wanted = wanted.FindAll(delegate(Piece p) { return p.Units.Count > 0; });
            List<Piece> some = all.FindAll(delegate(Piece p) { return p.Units.Count > 0; });
            while (some.Count > 40) for (int i = some.Count - 2; i > 0 && some.Count > 40; i -= 2) some.RemoveAt(i);
            List<Piece> both = new List<Piece>(some);
            foreach (Piece p in wanted) if (!both.Contains(p)) both.Add(p);
            if (both.Count == 0) return;
            Func<bool> off = delegate { return stop != null && stop(); };
            Parallel.For(0, both.Count, delegate(int i) { if (!off()) Hear(both[i]); });
            if (off()) return;
            Even(both);
            double[] mean = (double[])PriorMean.Clone(), var = (double[])PriorVar.Clone();
            for (int round = 0; round < 3 && !off(); round++)
            {
                Parallel.For(0, some.Count, delegate(int i) { if (!off()) some[i].Found = Path(some[i], mean, var); });
                Learn(some, mean, var);
            }
            if (off()) return;
            Parallel.For(0, wanted.Count, delegate(int i) { if (!off()) Write(wanted[i], Path(wanted[i], mean, var)); });
            foreach (Piece p in both) { p.X = p.Loud = null; p.Found = null; p.Units = null; }
        }

        public static string Kept(List<SaidWord> words, double at)
        {
            if (words == null) return "";
            List<string> l = new List<string>();
            foreach (SaidWord w in words) { l.Add(Math.Round((w.From - at) * 1000).ToString(CultureInfo.InvariantCulture)); l.Add(Math.Round((w.To - at) * 1000).ToString(CultureInfo.InvariantCulture)); }
            return string.Join(" ", l.ToArray());
        }

        public static List<SaidWord> Back(string text, double at, string times)
        {
            if (!Regex.IsMatch(text ?? "", @"[\p{L}\p{Nd}]")) return new List<SaidWord>();
            if (string.IsNullOrEmpty(times)) return null;
            string[] said = Regex.Split(text.Trim(), @"\s+"), t = times.Split(' ');
            if (t.Length != said.Length * 2) return null;
            List<SaidWord> l = new List<SaidWord>();
            for (int i = 0; i < said.Length; i++)
            {
                double a, b;
                if (!double.TryParse(t[2 * i], NumberStyles.Float, CultureInfo.InvariantCulture, out a) || !double.TryParse(t[2 * i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out b)) return null;
                l.Add(new SaidWord { Text = said[i], From = at + a / 1000, To = at + b / 1000, Ends = i == said.Length - 1 || Regex.IsMatch(said[i], @"[.!?\u2026][""\u201D)]*$") });
            }
            return l;
        }

        static void Write(Piece p, List<int[]> path)
        {
            if (path == null) { Heard.Align(p.Words, p.Text, p.Mono, p.From, p.To, p.At); return; }
            int n = p.Said.Length;
            int[] a = new int[n], b = new int[n];
            for (int i = 0; i < n; i++) a[i] = -1;
            foreach (int[] g in path)
            {
                if (g[3] < 0 || g[2] <= g[1]) continue;
                if (a[g[3]] < 0) a[g[3]] = g[1];
                b[g[3]] = g[2];
            }
            for (int i = 0, last = 0; i < n; i++)
            {
                if (a[i] < 0) a[i] = b[i] = last;
                last = b[i];
                p.Words.Add(new SaidWord { Text = p.Said[i], From = p.At + a[i] / 100.0 + Late, To = p.At + b[i] / 100.0 + Late, Ends = i == n - 1 || Regex.IsMatch(p.Said[i], @"[.!?\u2026][""\u201D)]*$") });
            }
        }

        const string Learned = 
            "lAn69QUBAQIRBwL2Af3/AP7/AAH/AQAAAADuBQQB/v///v8AAf//Af////8AAP8AAAAAAAwS7+/k/hQJ+g0MBf76AQAAAwQCAAH+Av8A+wj5Hwzq6wD7+fn/APYAA/v+Agb+AwP//gUDCfogCenr//36+f769wMJAwL/AgYA/f/+AxEfAe7f"
            + "BBX29wL9Df76AgP/AgQCAf//AQEC6xMaDez2APf/C/r2/wIF/wECAPwC/wD+/QLxEPcXGvv78e359QT2+wIBAAT///0AAAEBAO4e6uL0CekDDSoh6tT6/gD+AAUFBP/9/f0CAA7+9Bj+AN/q+/8t/P3/B/sD9f4N/QMGAP7gCAf/AwsF9/r/"
            + "Bv4FHvf7CPf4+/z6Afr//bMIEwISCQL2AwMIAQEN+vb59wIA9vwAAQD6l/7u/gH2+Pf0Eh/m5gj+//38/QP6+/4ABP+7BgX0AgcA/gb/BvgAGfvw//r9//b///cAAtbvB/7+Av4BCgUF+QgKAPn//gD///7+AAMAxP327fcM/f8Q+wr2ARP6"
            + "+QH6AAH5/fr6Av7U7QX1CQYI+v35BP7/Bgf9+f7//Pj9/v0B/+YJGhAL8A8I+vwC//sL/fn7+fz/+P8CAAP9wwMF+AoB+O0EDAr/9CH/9Af5+Pb8/QT6Afz0xh75CAr++wkCA/gH/vz+/PsA//0A/gIB/v7vEhAO7AIR+Or8CwMA9QHy+wb7"
            + "/wkCAgD+AdIBFQTuAwUB+v4ABQsF/f7+APf5/P/9AgAB3Q4X9gEH8gQCBQQIDgP8BPsA/wgC/f79++r7Ch0G9vX0CAn5+A4bAPQCA//z8/wGAQQFkBHS98/E79HW+PjC0AD8Av3////8/wAAAQPqHBX8ERIUH/DqAQ4BAf0AA/z6BAAFBP38"
            + "A94aEgsWBAMS+fcE9wfx/gj+BwUEAP4AA/4A5xgKEg/2AgL97foIBPX/CPMEBgEGAAAD/P77GBf+5AIY8ezz/A33Bf37/gH//v4CBwMBAAMl4vAUFs/2E/35CQf++P4NA/n/DAH/Af766icR9uj3DPT4+wMEABv/8AD4APr6/AABAP424fHT"
            + "1+ff8+jy/AIAwbHBwr7NzdLY3d7g4Cz/AQADAwECAwIBAQIMBQUFBAMDAwMDAgMCI8b0AvoA/QAE//0BCQXR9vH6+Pn19vX7/AAezPID9fX2Bg0JDP8B+9r4AvT9/QACAAL+/RjN6f7++f8EBAIE/vsR8v8SCA8LBgoHCwYHBsMC7AQQAAUD"
            + "CgAGBPPU+e4IAP7//P8D/gAS6g/7/vv/AfsBAv0AAwENBwwHCAkEBQQJBTTG/AQGABAECBAaAgXz2/gKCv8HAAgNDwUERPbp7NTo5Oju8PAAAtzJ5uzW2t/q5/Pl8vMS3O7t7+nnCff27wr09gQB8QD4+BAKCQEV+S/29+j8+Pnz+ADy9fky"
            + "FBwVGBAbBBMVDA0NUAb88f/v9PX57/X17R8fEA8IAAT/Bf/3AQJg+AUPIRIEDRUmHhYVEPv+EwEEBAcFCAgHBDL0/N/f9OTs7PLw8fYvGBsKBQsEBAAEBQsHJ//87ur17/Pz9PH19yElEgsHAwUGAv3/BQE/7gX89gf0AgQEAvv+IhAXFgoP"
            + "CgoFDAsSBwLv6t7e5uDu5+/48AT5GPPy9fPy9vXy+fn5DvIG9v8X6/gA+PIAAAUH/f8TDgkCCfb/Bf5d5fTvD/8AAP8C+fEFJgkRCwwJCREKDgkEE/r8Af79AvPt9/T1+fL0LAsJAAD39//6+Pz8DPb/EfwL8vX5APcK+PYCBhQDCO75C/sE"
            + "E/kSEfb68e319/vr+PDxBi36Bv7zBf4K/wL3+hIV/gXx9fcQB/8B8fUNLRINAw0BDAcGAvwGJ/LwAfbx+e3q8Aj9/wgSBSYL/QD79/0QBwU+z+7V7gPk9A0DCx8O1MDTzdHe1Nzt4+X0+AnC7en78/UG9QH4AfsD3f35GPz0EwQY/QwCEM33"
            + "5OPw6/gB/ff/BtvH9PDs7er2/vj19/3/1fXU6uXwDPYA+/7729Pk6+Tt7O706ff28gzJ8vgFCfkFEAMIBwUF4AsMEg0VFRIXCgwNAdjo++32FRYI/wPyAfb3Awf7DiMWEw0LBAc65wnsCQ39/QMHBAQFHv0dDyUTEBQZFxkVEg==";
    }
}
