using System;
using System.Globalization;

namespace MinGent
{
    static class Pace
    {
        public static readonly string[] Values = { "0.8", "", "1.2", "1.5", "2" };
        public static readonly string[] Names = { "0.8\u00D7", "Normal", "1.2\u00D7", "1.5\u00D7", "2\u00D7" };

        public static double Of(string value)
        {
            double v;
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? Math.Max(0.5, Math.Min(3, v)) : 1;
        }

        public static short[] Change(short[] pcm, int rate, int channels, double speed)
        {
            if (pcm == null || rate <= 0 || channels <= 0 || Math.Abs(speed - 1) < 0.01) return pcm;
            int frames = pcm.Length / channels, half = rate * 14 / 1000, seek = rate * 9 / 1000;
            if (frames < half * 6) return pcm;
            float[] mono = new float[frames + 4 * half];
            for (int i = 0; i < frames; i++) { int s = 0; for (int c = 0; c < channels; c++) s += pcm[i * channels + c]; mono[i] = s / (float)channels; }
            int total = (int)(frames / speed);
            float[] sum = new float[(total + 3 * half) * channels];
            float[] fade = new float[half];
            for (int i = 0; i < half; i++) fade[i] = (float)(0.5 - 0.5 * Math.Cos(Math.PI * (i + 0.5) / half));
            int at = 0;
            for (int k = 0; k * half < total; k++)
            {
                int wish = (int)(k * half * speed), from = wish;
                if (k > 0)
                {
                    int natural = at + half;
                    double best = double.MinValue;
                    for (int step = 6; step > 0; step = step == 6 ? 1 : 0)
                    {
                        int lo = step == 6 ? wish - seek : from - 5, hi = step == 6 ? wish + seek : from + 5, skip = step == 6 ? 3 : 1;
                        int found = from;
                        best = double.MinValue;
                        for (int t = Math.Max(0, lo); t <= Math.Min(frames - 1, hi); t += step)
                        {
                            double dot = 0, power = 1;
                            for (int i = 0; i < half && natural + i < mono.Length && t + i < mono.Length; i += skip) { dot += mono[natural + i] * mono[t + i]; power += mono[t + i] * mono[t + i]; }
                            double like = dot / Math.Sqrt(power);
                            if (like > best) { best = like; found = t; }
                        }
                        from = found;
                    }
                }
                at = from;
                int put = k * half;
                for (int i = 0; i < 2 * half; i++)
                {
                    int src = from + i;
                    if (src >= frames) break;
                    float w = i < half ? (k == 0 ? 1 : fade[i]) : fade[2 * half - 1 - i];
                    for (int c = 0; c < channels; c++) sum[(put + i) * channels + c] += w * pcm[src * channels + c];
                }
            }
            short[] res = new short[total * channels];
            for (int i = 0; i < res.Length; i++) res[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(sum[i])));
            return res;
        }
    }
}
