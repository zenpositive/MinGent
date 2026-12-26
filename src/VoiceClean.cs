using System;
using System.Collections.Generic;

namespace MinGent
{
    static class VoiceClean
    {
        const int N = 2048, Hop = 512;
        const double Every = 1;

        public static float[] Run(float[] x, List<double[]> quiet, Func<bool> stop)
        {
            int frames = x.Length / 2, count = frames / Hop + 4, half = N / 2 + 1;
            if (frames < N * 2) return x;
            double[] win = new double[N], re = new double[N], im = new double[N], noise = new double[half];
            List<double[]> floor = Profile(x, quiet, count, stop);
            for (int i = 0; i < N; i++) win[i] = Math.Sqrt(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N));
            float[] y = new float[x.Length];
            double[] was = new double[half], g = new double[half], s = new double[half];
            for (int k = 0; k < half; k++) was[k] = 1;
            for (int f = -3; f < count - 3; f++)
            {
                if ((f & 63) == 0 && stop != null && stop()) return x;
                double when = Math.Max(0, (f * Hop + N / 2.0) / AudioSource.Rate / Every);
                double[] here = floor[Math.Min(floor.Count - 1, (int)when)], then = floor[Math.Min(floor.Count - 1, (int)when + 1)];
                double part = when - Math.Floor(when);
                for (int k = 0; k < half; k++) noise[k] = here[k] + (then[k] - here[k]) * part;
                Load(x, f * Hop, win, re, im);
                AudioMath.Fft(re, im, N);
                for (int k = 0; k < half; k++)
                {
                    int m = (N - k) & (N - 1);
                    double p = re[k] * re[k] + im[k] * im[k] + re[m] * re[m] + im[m] * im[m], post = p / (noise[k] * 1.55 + 1e-9), prior = Math.Max(0.965 * was[k] + 0.035 * Math.Max(0, post - 1), post > 7 ? 0.45 * (post - 1) : 0), v = prior / (1 + prior), hz = k * (double)AudioSource.Rate / N;
                    was[k] = v * v * post;
                    v = Math.Max(0.14, v);
                    if (hz < 95) v *= hz < 60 ? 0.05 : 0.05 + 0.95 * (hz - 60) / 35;
                    g[k] = v;
                }
                for (int k = 0; k < half; k++) s[k] = (g[Math.Max(0, k - 1)] + 2 * g[k] + g[Math.Min(half - 1, k + 1)]) / 4;
                for (int k = 0; k < half; k++)
                {
                    int m = (N - k) & (N - 1);
                    re[k] *= s[k]; im[k] *= s[k];
                    if (m != k) { re[m] *= s[k]; im[m] *= s[k]; }
                }
                for (int i = 0; i < N; i++) im[i] = -im[i];
                AudioMath.Fft(re, im, N);
                for (int i = 0; i < N; i++)
                {
                    int at = f * Hop + i;
                    if (at < 0 || at >= frames) continue;
                    double w = win[i] / N / 2;
                    y[at * 2] += (float)(re[i] * w);
                    y[at * 2 + 1] -= (float)(im[i] * w);
                }
            }
            return y;
        }

        static void Load(float[] x, int at, double[] win, double[] re, double[] im)
        {
            int frames = x.Length / 2;
            for (int i = 0; i < N; i++)
            {
                int k = at + i;
                bool there = k >= 0 && k < frames;
                re[i] = there ? x[k * 2] * win[i] : 0;
                im[i] = there ? x[k * 2 + 1] * win[i] : 0;
            }
        }

        static List<double[]> Profile(float[] x, List<double[]> quiet, int count, Func<bool> stop)
        {
            int half = N / 2 + 1;
            double[] win = new double[N], re = new double[N], im = new double[N], sum = new double[half];
            for (int i = 0; i < N; i++) win[i] = Math.Sqrt(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N));
            List<float[]> every = new List<float[]>(), still = new List<float[]>();
            List<double> times = new List<double>();
            int step = Math.Max(1, count / 1500);
            for (int f = 0; f < count - 4; f += step)
            {
                if ((f & 63) == 0 && stop != null && stop()) break;
                double t0 = f * Hop / (double)AudioSource.Rate, t1 = (f * Hop + N) / (double)AudioSource.Rate;
                bool silent = quiet.Exists(delegate(double[] q) { return t0 >= q[0] && t1 <= q[1]; });
                if (!silent && every.Count > 700) continue;
                Load(x, f * Hop, win, re, im);
                AudioMath.Fft(re, im, N);
                float[] p = new float[half];
                for (int k = 0; k < half; k++) { int m = (N - k) & (N - 1); p[k] = (float)(re[k] * re[k] + im[k] * im[k] + re[m] * re[m] + im[m] * im[m]); }
                if (silent) { still.Add(p); times.Add((t0 + t1) / 2); for (int k = 0; k < half; k++) sum[k] += p[k]; }
                else every.Add(p);
            }
            List<double[]> made = new List<double[]>();
            if (still.Count < 12)
            {
                double[] low = new double[half];
                float[] row = new float[every.Count];
                for (int k = 0; k < half && row.Length > 0; k++)
                {
                    for (int i = 0; i < row.Length; i++) row[i] = every[i][k];
                    Array.Sort(row);
                    low[k] = row[row.Length / 12] * 2.2;
                }
                made.Add(Smooth(low));
                return made;
            }
            double end = x.Length / 2.0 / AudioSource.Rate;
            int first = 0;
            for (double t = 0; t < end + Every; t += Every)
            {
                double all = still.Count * 0.004;
                double[] here = new double[half];
                for (int k = 0; k < half; k++) here[k] = sum[k] * 0.004;
                while (first < times.Count && times[first] < t - 9) first++;
                for (int i = first; i < times.Count && times[i] < t + 9; i++)
                {
                    double d = (times[i] - t) / 3.5, w = Math.Exp(-d * d);
                    float[] p = still[i];
                    all += w;
                    for (int k = 0; k < half; k++) here[k] += p[k] * w;
                }
                for (int k = 0; k < half; k++) here[k] /= all;
                made.Add(Smooth(here));
            }
            return made;
        }

        static double[] Smooth(double[] noise)
        {
            int half = noise.Length;
            double[] smooth = new double[half];
            for (int k = 0; k < half; k++)
            {
                double s = 0;
                int n = 0;
                for (int i = Math.Max(0, k - 2); i <= Math.Min(half - 1, k + 2); i++) { s += noise[i]; n++; }
                smooth[k] = s / n;
            }
            return smooth;
        }
    }
}
