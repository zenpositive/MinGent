using System;
using System.IO;

namespace MinGent
{
    sealed class SpeechDetector
    {
        public const int Size = 512;
        const int Before = 64, Window = 256, Hop = 128, Bins = 129, Steps = 4, Cells = 128;

        sealed class Layer
        {
            public int Outputs, Inputs;
            public float[] Weights, Bias;
        }

        static readonly object gate = new object();
        static Layer[] layers;
        static readonly double[] window = AudioMath.Hann(Window);

        readonly float[] last = new float[Before], hidden = new float[Cells], cell = new float[Cells];
        readonly float[] samples = new float[Before + Size + Before];
        readonly double[] re = new double[Window], im = new double[Window];
        readonly float[] spectrum = new float[Bins * Steps], a = new float[128 * Steps], b = new float[64 * 2], c = new float[64], d = new float[Cells];
        double peak;

        public SpeechDetector() { Load(); }

        static void Load()
        {
            lock (gate)
            {
                if (layers != null) return;
                using (Stream s = typeof(SpeechDetector).Assembly.GetManifestResourceStream("voice.speech-detector"))
                using (BinaryReader r = new BinaryReader(s))
                {
                    Layer[] l = new Layer[7];
                    l[0] = Read(r, 128, 3 * Bins, 128);
                    l[1] = Read(r, 64, 3 * 128, 64);
                    l[2] = Read(r, 64, 3 * 64, 64);
                    l[3] = Read(r, Cells, 3 * 64, Cells);
                    l[4] = Read(r, 4 * Cells, Cells, 0);
                    l[5] = Read(r, 4 * Cells, Cells, 4 * Cells);
                    l[6] = Read(r, 1, Cells, 1);
                    layers = l;
                }
            }
        }

        static Layer Read(BinaryReader r, int outputs, int inputs, int bias)
        {
            Layer l = new Layer { Outputs = outputs, Inputs = inputs, Weights = new float[outputs * inputs], Bias = new float[outputs] };
            for (int o = 0; o < outputs; o++)
            {
                float scale = r.ReadSingle();
                byte[] row = r.ReadBytes(inputs);
                for (int i = 0; i < inputs; i++) l.Weights[o * inputs + i] = scale * (sbyte)row[i];
            }
            for (int i = 0; i < bias; i++) l.Bias[i] = r.ReadSingle();
            return l;
        }

        public void Reset()
        {
            Array.Clear(last, 0, last.Length);
            Array.Clear(hidden, 0, hidden.Length);
            Array.Clear(cell, 0, cell.Length);
        }

        public double Hear(short[] chunk)
        {
            int top = 0;
            for (int i = 0; i < Size; i++) { int v = Math.Abs((int)chunk[i]); if (v > top) top = v; }
            peak = Math.Max(top / 32768.0, peak * 0.97);
            float gain = (float)(Math.Max(1, Math.Min(16, 0.2 / Math.Max(peak, 1e-4))) / 32768.0);
            for (int i = 0; i < Before; i++) samples[i] = last[i] * gain;
            for (int i = 0; i < Size; i++) samples[Before + i] = chunk[i] * gain;
            for (int i = 0; i < Before; i++) samples[Before + Size + i] = samples[Before + Size - 2 - i];
            for (int i = 0; i < Before; i++) last[i] = chunk[Size - Before + i];
            for (int s = 0; s < Steps; s++)
            {
                for (int i = 0; i < Window; i++) { re[i] = samples[s * Hop + i] * window[i]; im[i] = 0; }
                AudioMath.Fft(re, im, Window);
                for (int k = 0; k < Bins; k++) spectrum[s * Bins + k] = (float)Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
            }
            Fold(layers[0], spectrum, Bins, Steps, 1, a);
            Fold(layers[1], a, 128, Steps, 2, b);
            Fold(layers[2], b, 64, 2, 2, c);
            Fold(layers[3], c, 64, 1, 1, d);
            return Remember();
        }

        static void Fold(Layer l, float[] input, int width, int steps, int stride, float[] output)
        {
            int at = 0;
            for (int s = 0; s < steps; s += stride)
                for (int o = 0; o < l.Outputs; o++)
                {
                    float v = l.Bias[o];
                    for (int k = 0; k < 3; k++)
                    {
                        int from = s + k - 1;
                        if (from >= 0 && from < steps) v += Dot(l.Weights, o * l.Inputs + k * width, input, from * width, width);
                    }
                    output[at++] = v > 0 ? v : 0;
                }
        }

        double Remember()
        {
            Layer input = layers[4], state = layers[5];
            float[] g = new float[4 * Cells];
            for (int o = 0; o < g.Length; o++) g[o] = state.Bias[o] + Dot(input.Weights, o * Cells, d, 0, Cells) + Dot(state.Weights, o * Cells, hidden, 0, Cells);
            double v = layers[6].Bias[0];
            for (int i = 0; i < Cells; i++)
            {
                cell[i] = (float)(Gate(g[Cells + i]) * cell[i] + Gate(g[i]) * Math.Tanh(g[2 * Cells + i]));
                hidden[i] = (float)(Gate(g[3 * Cells + i]) * Math.Tanh(cell[i]));
                if (hidden[i] > 0) v += layers[6].Weights[i] * hidden[i];
            }
            return Gate(v);
        }

        static double Gate(double v) { return 1 / (1 + Math.Exp(-v)); }

        static float Dot(float[] x, int i, float[] y, int j, int n)
        {
            float p = 0, q = 0, r = 0, s = 0;
            int k = 0;
            for (; k + 3 < n; k += 4)
            {
                p += x[i + k] * y[j + k];
                q += x[i + k + 1] * y[j + k + 1];
                r += x[i + k + 2] * y[j + k + 2];
                s += x[i + k + 3] * y[j + k + 3];
            }
            for (; k < n; k++) p += x[i + k] * y[j + k];
            return p + q + r + s;
        }
    }
}
