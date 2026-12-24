using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    static class LocalVoice
    {
        static readonly object gate = new object(), setup = new object();
        static readonly Regex RateIn = new Regex(@"rate=(\d+)", RegexOptions.CultureInvariant);
        static string wanted = "";
        static int generation;
        static double progress = -1;
        static string problem;
        static bool busy;
        static CancelToken running;
        static readonly HashSet<string> Spoken = new HashSet<string>("ar da de el en es fi fr he it ja ko nl pl pt sv tr zh".Split(' '));

        static double OwnWork()
        {
            try { using (System.Diagnostics.Process p = System.Diagnostics.Process.GetCurrentProcess()) return p.TotalProcessorTime.TotalSeconds; }
            catch { return 0; }
        }

        static double speed = 1.2;
        static int made;
        static bool warned;

        public static event Action Changed;

        public static double Speed { get { lock (gate) return Math.Max(0.1, speed); } }

        public static string SlowNote(string id)
        {
            lock (gate)
            {
                if (warned || made < 3 || speed >= 0.95) return null;
                warned = true;
            }
            return SpeechModels.Voice(id).Title + " is slower than speech on this processor, so there are pauses between sentences. " + (Kokoro(id) ? "" : "Kokoro is faster, for English. ") + "The OpenRouter voices in Settings > Voice read without them.";
        }

        public static bool Is(string id) { return id != null && id.StartsWith("local/", StringComparison.Ordinal); }
        static bool Kokoro(string id) { return id == SpeechModels.Voices[0].Id; }
        public static bool Speaks(string id, string lang) { return lang.Length == 0 || (Kokoro(id) ? lang == "en" : Spoken.Contains(lang)); }

        static void Fire()
        {
            Action a = Changed;
            if (a != null) try { a(); } catch { }
        }

        static bool Current(int gen) { lock (gate) return gen == generation; }

        public static void Choose(string id)
        {
            int gen;
            CancelToken before;
            lock (gate)
            {
                if (!Is(id)) id = "";
                if (id == wanted && (busy || problem == null)) return;
                wanted = id;
                before = running;
                running = null;
                busy = false;
                problem = null;
                speed = Kokoro(id) ? 1.2 : 0.8;
                made = 0;
                warned = false;
                gen = ++generation;
            }
            if (before != null) before.Cancel();
            if (id.Length == 0)
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    SpeechEngine.Voice.Stop();
                    lock (setup) if (Current(gen)) SpeechEngine.DropParts(SpeechModels.Voices);
                });
                Fire();
                return;
            }
            Download(gen, id);
        }

        static void Download(int gen, string id)
        {
            SpeechModel m = SpeechModels.Voice(id);
            if (SpeechEngine.Installed(m)) { Fire(); return; }
            CancelToken ct = new CancelToken();
            lock (gate) { if (gen != generation) return; busy = true; progress = 0; running = ct; }
            Fire();
            Thread t = new Thread(delegate()
            {
                string err;
                lock (setup)
                    err = !Current(gen) ? null : SpeechEngine.Voice.Setup(m, delegate(long d, long total)
                    {
                        if (!Current(gen)) return;
                        progress = total > 0 ? Math.Min(1.0, d / (double)total) : 0;
                        Fire();
                    }, ct);
                if (!Current(gen)) return;
                lock (gate) { busy = false; progress = -1; problem = err; }
                Fire();
            });
            t.IsBackground = true;
            t.Name = "Voice setup";
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        public static string Waiting(string id)
        {
            SpeechModel m = SpeechModels.Voice(id);
            if (SpeechEngine.Installed(m)) return null;
            bool retry;
            int gen;
            lock (gate)
            {
                if (busy) return m.Title + " is still downloading (" + Percent() + "), so the Windows voice reads for now.";
                retry = problem == null || !Net.Offline;
                gen = generation;
            }
            string why = problem;
            if (retry) Download(gen, id);
            return (why ?? m.Title + " is downloading now.") + " The Windows voice reads for now.";
        }

        static string Percent() { return ((int)Math.Round(Math.Max(0, progress) * 100)).ToString(CultureInfo.InvariantCulture) + "%"; }

        public static string Status(string id)
        {
            if (!Is(id)) return "";
            SpeechModel m = SpeechModels.Voice(id);
            lock (gate)
                if (id == wanted)
                {
                    if (busy) return "Downloading: " + Percent();
                    if (problem != null) return problem;
                }
            return SpeechEngine.Installed(m) ? "Downloaded. It runs on the processor and works offline." : "Downloads when you save (" + ModelCatalog.Size(SpeechEngine.MissingBytes(m)) + ").";
        }

        public static string Warm(string id, CancelToken ct)
        {
            lock (setup) return SpeechEngine.Voice.Start(SpeechModels.Voice(id), ct);
        }

        public static string Say(string id, string voice, string lang, string text, CancelToken ct, out short[] pcm, out int rate)
        {
            pcm = null;
            rate = 24000;
            string err = Warm(id, ct);
            if (err != null) return err;
            Dictionary<string, object> body = Json.O("input", text, "voice", voice, "response_format", "pcm16", "n_predict", 1000);
            if (!Kokoro(id)) body["lang"] = lang.Length > 0 ? lang : "en";
            DateTime from = DateTime.UtcNow;
            double own = OwnWork();
            HttpResult r = SpeechEngine.Voice.Post("/tts", body, ct);
            if (r.Status != 200 || r.Bytes == null || r.Bytes.Length < 2) return r.Error ?? "HTTP " + r.Status;
            Match m = RateIn.Match(r.ContentType ?? "");
            if (m.Success) rate = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            pcm = new short[r.Bytes.Length / 2];
            Buffer.BlockCopy(r.Bytes, 0, pcm, 0, pcm.Length * 2);
            double took = (DateTime.UtcNow - from).TotalSeconds, secs = pcm.Length / (double)rate;
            bool calm = OwnWork() - own < took * 0.5;
            if (took > 0.01 && secs > 1 && (calm || made == 0)) lock (gate) { speed = made == 0 ? secs / took : speed * 0.6 + secs / took * 0.4; if (calm) made++; }
            return null;
        }
    }
}
