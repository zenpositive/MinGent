using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace MinGent
{
    class SpeechModel
    {
        public readonly string Id, Title, Note, Repo;
        public readonly string[] Files, Sha256;
        public readonly long Bytes;

        public SpeechModel(string id, string title, string note, string repo, string[] files, string[] sha256, long bytes)
        {
            Id = id;
            Title = title;
            Note = note;
            Repo = repo;
            Files = files;
            Sha256 = sha256;
            Bytes = bytes;
        }
    }

    static class SpeechModels
    {
        public static readonly SpeechModel[] All = {
            new SpeechModel("cohere-transcribe-2", "Cohere Transcribe 2", "most accurate, 14 languages", "ggml-org/cohere-transcribe-2.0-GGUF",
                new string[] { "cohere-transcribe-2.0-Q8_0.gguf", "mmproj-cohere-transcribe-2.0-Q8_0.gguf" },
                new string[] { "5f116bff673ecc27741874ee67d1a21e81afac19ea6bdf0444a49d91dbf1077b", "0e454afa0be67a1bd0b9bd9ee04ddd3edaec613a0ba709d0ef9b067000b94a7a" },
                160930880L + 2105130240L),
            new SpeechModel("cohere-transcribe-2-nano", "Cohere Transcribe 2 Nano", "light and fast, 14 languages", "ggml-org/cohere-transcribe-2.0-nano-GGUF",
                new string[] { "cohere-transcribe-2.0-nano-Q8_0.gguf", "mmproj-cohere-transcribe-2.0-nano-Q8_0.gguf" },
                new string[] { "f74c2d3aad7fd4d21a35d4f073c52f773174f23f08e45714310defbc5ca711b7", "8d63b09ac86cea21f190e35a3e7dabd0a1357499590fa9c7984c6e72c51ef90c" },
                89564544L + 383457888L),
            new SpeechModel("qwen3-asr-1.7b", "Qwen3-ASR 1.7B", "30 languages", "ggml-org/Qwen3-ASR-1.7B-GGUF",
                new string[] { "Qwen3-ASR-1.7B-Q8_0.gguf", "mmproj-Qwen3-ASR-1.7B-Q8_0.gguf" },
                new string[] { "cd5f5ce9d7c9c03ff47d54d7f2726e63a39e61e3001640c5d08b6e4d3aed1e6d", "24eaf9a96fa94fe36ed0c1de68d44cccdb3f2229ee614e5b1b5bab951bc37883" },
                2165035232L + 355709376L),
            new SpeechModel("qwen3-asr-0.6b", "Qwen3-ASR 0.6B", "30 languages, lighter", "ggml-org/Qwen3-ASR-0.6B-GGUF",
                new string[] { "Qwen3-ASR-0.6B-Q8_0.gguf", "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf" },
                new string[] { "05c9e10cecb37f6fc0cac0e786195dba82f12c15021f0b8a09473dbf3b6f090d", "3b5e371a03e7d14bc1b5a66f38ff3c5eec3a99b3f96deb72b3814da9adafb16d" },
                804749536L + 214392544L)
        };

        public static readonly SpeechModel[] Voices = {
            new SpeechModel("local/kokoro-82m", "Kokoro", "", "ggml-org/Kokoro-82M-GGUF",
                new string[] { "Kokoro-82M-F32.gguf", "mmproj-Kokoro-82M-F16.gguf" },
                new string[] { "be19298184f1a2577eb20e4689f1e2b315cbf474c39e113f192991fef3c85c6e", "071d20f53b7c5d64b08a24bff5dfb77c2ea0df843a7c6c2356998a735ec6929d" },
                61774240L + 208456512L),
            new SpeechModel("local/lfm3-audio-2b", "LFM3-Audio", "", "LiquidAI/LFM3-Audio-2B-GGUF",
                new string[] { "LFM3-Audio-2B-Q4_K_M.gguf", "mmproj-LFM3-Audio-2B-Q8_0.gguf" },
                new string[] { "9a773289bd321ed879cd3a76545f6aca506e403851a45fb315420aee45625be2", "2b6648b1fd48af16aa0877b0592b144d15070783673e038a379fdbc51d40e365" },
                1099626016L + 303811840L),
            new SpeechModel("local/phonon-31m", "Phonon", "", "ggml-org/phonon-31m-en-GGUF",
                new string[] { "phonon-31m-en-F32.gguf", "mmproj-phonon-31m-en-F32.gguf" },
                new string[] { "14e42d66d95f2b3f8065f5767919346db0c81f6b62caf4148ca451c72ef91ae8", "3327c52c8e20b3f245159ef19bdc09e65c78fd00f9fa4bd74bc4664e488bcdc2" },
                83838944L + 71564416L)
        };

        public static SpeechModel Voice(string id)
        {
            foreach (SpeechModel m in Voices) if (m.Id == id) return m;
            return Voices[0];
        }

        public static SpeechModel Find(string id)
        {
            foreach (SpeechModel m in All) if (m.Id == id) return m;
            return Array.IndexOf(Fourteen, System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) >= 0 ? All[0] : All[2];
        }

        static readonly string[] Fourteen = { "en", "fr", "de", "it", "es", "pt", "el", "nl", "pl", "zh", "ja", "ko", "vi", "ar" };

        static readonly string[] Thirty = { "zh", "en", "yue", "ar", "de", "fr", "es", "pt", "id", "it", "ko", "ru", "th", "vi", "ja", "tr", "hi", "ms", "nl", "sv", "da", "fi", "pl", "cs", "tl", "fil", "fa", "el", "hu", "mk", "ro" };

        public static bool Knows(SpeechModel m, string lang) { return string.IsNullOrEmpty(lang) || Array.IndexOf(m.Id.StartsWith("qwen", StringComparison.Ordinal) ? Thirty : Fourteen, lang) >= 0; }

        static readonly string[] Common = {
            "en the and you to is that it of in for this can what we",
            "fr le la les et je est que pas un une des pour dans avec",
            "de der die das und ich nicht ist ein eine zu es mit wir auf",
            "it il che di \u00e8 una non per sono con della mi come questo",
            "es el los que y es una por est\u00e1 con para lo del qu\u00e9 pero",
            "pt o que n\u00e3o uma para \u00e9 os com do da voc\u00ea isso mais em",
            "nl de het een en ik is van niet dat je met voor we op",
            "pl i w nie to si\u0119 na jest \u017ce z do jak co mam tak",
            "vi v\u00e0 l\u00e0 c\u1ee7a kh\u00f4ng c\u00f3 t\u00f4i cho \u0111\u01b0\u1ee3c n\u00e0y m\u1ed9t b\u1ea1n"
        };

        static string[] likely;

        public static string[] Homes
        {
            get
            {
                if (likely != null) return likely;
                List<string> l = new List<string>();
                try { l.Add(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName); l.Add(System.Globalization.CultureInfo.InstalledUICulture.TwoLetterISOLanguageName); } catch (Exception) { }
                try { foreach (System.Windows.Forms.InputLanguage i in System.Windows.Forms.InputLanguage.InstalledInputLanguages) l.Add(i.Culture.TwoLetterISOLanguageName); } catch (Exception) { }
                l.Add("en");
                return likely = l.ToArray();
            }
        }

        public static string First { get { return Array.IndexOf(Fourteen, Chat) >= 0 ? Chat : Array.Find(Homes, delegate(string x) { return Array.IndexOf(Fourteen, x) >= 0; }) ?? "en"; } }

        public static bool Likely(string lang) { return Array.IndexOf(Homes, lang) >= 0 || lang == Chat; }

        public static volatile string Chat = "";

        public static string ScriptOf(string text)
        {
            int kana = 0, han = 0, hangul = 0, arabic = 0, greek = 0, letters = 0;
            foreach (char c in text)
            {
                if (!char.IsLetter(c)) continue;
                letters++;
                if (c >= 0x3040 && c <= 0x30ff) kana++;
                else if (c >= 0x4e00 && c <= 0x9fff) han++;
                else if (c >= 0xac00 && c <= 0xd7a3) hangul++;
                else if (c >= 0x0600 && c <= 0x06ff) arabic++;
                else if (c >= 0x0370 && c <= 0x03ff) greek++;
            }
            if (letters == 0) return null;
            return kana * 10 > letters ? "ja" : han * 2 > letters ? "zh" : hangul * 2 > letters ? "ko" : arabic * 2 > letters ? "ar" : greek * 2 > letters ? "el" : null;
        }

        public static string LanguageOf(string text)
        {
            int letters = 0;
            foreach (char c in text) if (char.IsLetter(c)) letters++;
            if (letters < 8) return null;
            string script = ScriptOf(text);
            if (script != null) return script;
            string[] words = text.ToLowerInvariant().Split(new[] { ' ', '\n', ',', '.', '!', '?', ';', ':', '"', '\u2019', '\'' }, StringSplitOptions.RemoveEmptyEntries);
            string best = null;
            int most = 0, next = 0;
            foreach (string l in Common)
            {
                string[] known = l.Split(' ');
                int hits = 0;
                foreach (string w in words) if (Array.IndexOf(known, w, 1) > 0) hits++;
                if (hits > most) { next = most; most = hits; best = known[0]; } else next = Math.Max(next, hits);
            }
            return most >= 3 && most >= 2 * next ? best : null;
        }

        public static readonly string[] CloudIds = { "microsoft/mai-transcribe-2.5", "elevenlabs/scribe-v2", "mistralai/voxtral-small-transcribe-3-0", "qwen/qwen3-asr-1.7b" };
        public static readonly string[] CloudNames = { "MAI-Transcribe 2.5", "ElevenLabs Scribe v2", "Voxtral Small Transcribe 3", "Qwen3-ASR 1.7B" };
        public static readonly string[] CloudNotes = { "Microsoft, most accurate and one of the fastest", "ElevenLabs", "Mistral", "the same model as on this PC" };

        public static string CloudName(string id)
        {
            int i = Array.IndexOf(CloudIds, id);
            return i >= 0 ? CloudNames[i] : id;
        }
    }

    class SpeechEngine
    {
        public static readonly SpeechEngine Instance = new SpeechEngine(), Voice = new SpeechEngine();
        static readonly object installing = new object();
        const string VersionFile = "llama.cpp-version.txt";
        const string BuildTag = "b13368", BuildFile = "llama-b13368-bin-win-cpu-x64.zip", BuildSha256 = "6ddc1b22f4d41c191097cb1474e6ccc64d76f006c2b178cb04c61e64cddc103f";
        const long BuildBytes = 27446602;

        public static string Root { get { return Path.Combine(Program.DataDir ?? Path.GetTempPath(), "speech"); } }
        static string EngineDir { get { return Path.Combine(Root, "engine"); } }
        static string ModelDir { get { return Path.Combine(Root, "models"); } }

        readonly object gate = new object();
        readonly StringBuilder log = new StringBuilder();
        Process proc;
        string key = "", modelId = "";
        volatile string spoken = "", strange = "";
        volatile int port, listenPort;
        int generation;

        public static string ModelFile(SpeechModel m, int i) { return Path.Combine(ModelDir, m.Files[i]); }

        public static bool EngineInstalled
        {
            get
            {
                try
                {
                    string v = Path.Combine(EngineDir, VersionFile);
                    return File.Exists(Path.Combine(EngineDir, "llama-server.exe")) && File.Exists(v) && File.ReadAllText(v).Trim() == BuildTag;
                }
                catch { return false; }
            }
        }

        public static bool ModelInstalled(SpeechModel m)
        {
            for (int i = 0; i < m.Files.Length; i++) if (!File.Exists(ModelFile(m, i))) return false;
            return true;
        }

        public static bool Installed(SpeechModel m) { return EngineInstalled && ModelInstalled(m); }

        public static long MissingBytes(SpeechModel m)
        {
            return (ModelInstalled(m) ? 0 : m.Bytes) + (EngineInstalled ? 0 : BuildBytes);
        }

        public string Setup(SpeechModel m, Action<long, long> progress, CancelToken ct)
        {
            if (Net.Offline) return "Offline mode is on (Settings > Privacy), so Mingent can\u2019t download the speech model.";
            lock (m) return Fetch(m, progress, ct);
        }

        string Fetch(SpeechModel m, Action<long, long> progress, CancelToken ct)
        {
            long total = MissingBytes(m), done = 0;
            try
            {
                Directory.CreateDirectory(ModelDir);
                lock (installing) if (!EngineInstalled)
                {
                    string tmp = Path.Combine(Root, "download-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.CreateDirectory(tmp);
                    try
                    {
                        string zip = Path.Combine(tmp, BuildFile);
                        long start = done;
                        string err = Engine.DownloadVerified("https://github.com/ggml-org/llama.cpp/releases/download/" + BuildTag + "/" + BuildFile, zip, BuildSha256, false, 256L * 1024 * 1024,
                            delegate (long d, long t) { if (progress != null) progress(start + d, total); }, ct);
                        if (err != null) return err;
                        done += new FileInfo(zip).Length;
                        string stage = Path.Combine(tmp, "x");
                        Directory.CreateDirectory(stage);
                        err = Engine.SafeExtract(zip, stage);
                        if (err != null) return err;
                        string server = null;
                        foreach (string f in Directory.GetFiles(stage, "llama-server.exe", SearchOption.AllDirectories)) { server = f; break; }
                        if (server == null) return "The download did not contain llama-server.exe.";
                        Instance.Stop();
                        Voice.Stop();
                        if (Directory.Exists(EngineDir)) Directory.Delete(EngineDir, true);
                        Directory.Move(Path.GetDirectoryName(server), EngineDir);
                        File.WriteAllText(Path.Combine(EngineDir, VersionFile), BuildTag);
                    }
                    finally { try { Directory.Delete(tmp, true); } catch { } }
                }
                for (int i = 0; i < m.Files.Length; i++)
                {
                    string target = ModelFile(m, i);
                    if (File.Exists(target)) continue;
                    string part = target + ".part";
                    long start = done;
                    string err = Engine.DownloadVerified("https://huggingface.co/" + m.Repo + "/resolve/main/" + m.Files[i], part, m.Sha256[i], false, 4L * 1024 * 1024 * 1024,
                        delegate (long d, long t) { if (progress != null) progress(start + d, total); }, ct, true);
                    if (err != null) return err;
                    done += new FileInfo(part).Length;
                    File.Move(part, target);
                }
                foreach (SpeechModel other in Array.IndexOf(SpeechModels.Voices, m) >= 0 ? SpeechModels.Voices : SpeechModels.All)
                {
                    if (other == m) continue;
                    for (int i = 0; i < other.Files.Length; i++) { try { File.Delete(ModelFile(other, i)); File.Delete(ModelFile(other, i) + ".part"); } catch { } }
                }
                return null;
            }
            catch (Exception ex) { return "The speech model could not be set up: " + ex.Message; }
        }

        public static void DropParts(SpeechModel[] models)
        {
            foreach (SpeechModel m in models)
                lock (m) for (int i = 0; i < m.Files.Length; i++) { try { File.Delete(ModelFile(m, i) + ".part"); } catch { } }
        }

        public bool Ready
        {
            get { lock (gate) { try { return proc != null && !proc.HasExited && port > 0; } catch { return false; } } }
        }

        public bool RunningModel(SpeechModel m)
        {
            lock (gate) { try { return proc != null && !proc.HasExited && modelId == m.Id; } catch { return false; } }
        }

        public string Start(SpeechModel m, CancelToken ct)
        {
            if (RunningModel(m) && Ready) return null;
            Stop();
            string exe = Path.Combine(EngineDir, "llama-server.exe");
            if (!Installed(m)) return "The speech model is not downloaded yet.";
            try
            {
                string k = NewKey();
                StringBuilder args = new StringBuilder();
                args.Append("-m ").Append(Q(ModelFile(m, 0)));
                args.Append(" --mmproj ").Append(Q(ModelFile(m, 1)));
                args.Append(" --host 127.0.0.1 --port 0 --no-webui --no-slots --offline --jinja -np 1 -c 4096 --cache-ram 0 --alias speech");
                ProcessStartInfo psi = new ProcessStartInfo(exe, args.ToString());
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.RedirectStandardInput = true;
                psi.WorkingDirectory = EngineDir;
                List<string> drop = new List<string>();
                foreach (string name in psi.EnvironmentVariables.Keys)
                {
                    string u = name.ToUpperInvariant();
                    if (u.StartsWith("LLAMA_") || u.StartsWith("GGML_") || u.StartsWith("HF_") || u.StartsWith("MTMD_") || u == "HUGGING_FACE_HUB_TOKEN") drop.Add(name);
                }
                foreach (string name in drop) psi.EnvironmentVariables.Remove(name);
                psi.EnvironmentVariables["LLAMA_API_KEY"] = k;
                Process p = new Process();
                p.StartInfo = psi;
                int gen;
                lock (gate) gen = ++generation;
                lock (log) log.Length = 0;
                listenPort = 0;
                p.OutputDataReceived += delegate (object s, DataReceivedEventArgs e) { AddLog(e.Data, gen); };
                p.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e) { AddLog(e.Data, gen); };
                if (!p.Start()) return "Could not start the speech engine.";
                try { p.StandardInput.Close(); } catch { }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                Engine.AttachJob(p);
                if (this == Voice) try { p.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
                lock (gate)
                {
                    proc = p;
                    key = k;
                    modelId = m.Id;
                    port = 0;
                }
                DateTime begin = DateTime.UtcNow;
                while (true)
                {
                    if (ct != null && ct.IsCancelled) { Stop(); return "Cancelled."; }
                    if (p.HasExited) return Failed();
                    List<int> open = ServerPort.Of(listenPort, p);
                    foreach (int lp in open)
                        if (Http.Get("http://127.0.0.1:" + lp + "/health", null, 3000, ct).Status == 200)
                        {
                            lock (gate) { if (proc == p) port = lp; }
                            return null;
                        }
                    if ((DateTime.UtcNow - begin).TotalMinutes > 5) { Stop(); return "The speech model took too long to load."; }
                    Thread.Sleep(open.Count > 0 ? 200 : 300);
                }
            }
            catch (Exception ex)
            {
                Stop();
                if (Engine.BlockedByWindows(ex)) return "Windows blocked the speech engine (llama-server.exe). Smart App Control or an application control policy on this PC does not allow it to run.";
                return "Could not start the speech engine: " + ex.Message;
            }
        }

        string Failed()
        {
            string tail;
            lock (log) tail = log.ToString();
            string low = tail.ToLowerInvariant();
            if (low.Contains("out of memory") || low.Contains("failed to allocate")) return "The speech model doesn\u2019t fit in memory.";
            string[] lines = tail.Split('\n');
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string l = lines[i].Trim();
                string ll = l.ToLowerInvariant();
                if (l.Length > 0 && (ll.Contains("error") || ll.Contains("failed"))) return "The speech engine stopped: " + (l.Length > 200 ? l.Substring(0, 200) + "..." : l);
            }
            return "The speech engine stopped without saying why.";
        }

        void AddLog(string line, int gen)
        {
            if (line == null) return;
            lock (log)
            {
                log.Append(line).Append('\n');
                if (log.Length > 100000) log.Remove(0, log.Length - 50000);
            }
            int v = ServerPort.Said(line);
            if (v > 0) lock (gate) if (gen == generation) listenPort = v;
        }

        public void Stop()
        {
            Process p;
            lock (gate) { p = proc; proc = null; port = 0; modelId = ""; }
            spoken = strange = "";
            if (p == null) return;
            try { if (!p.HasExited) p.Kill(); } catch { }
            try { p.WaitForExit(3000); } catch { }
            try { p.Dispose(); } catch { }
        }

        public string Transcribe(byte[] wav, CancelToken ct, out string text)
        {
            bool brief = wav.Length < 44 + 4 * 2 * MicCapture.Rate, asks;
            lock (gate) asks = modelId.StartsWith("cohere", StringComparison.Ordinal);
            string own = spoken.Length > 0 ? spoken : SpeechModels.First;
            string err = Transcribe(wav, brief && asks ? own : "", ct, out text);
            if (err != null || text == null) return err;
            string l = SpeechModels.LanguageOf(text) ?? SpeechModels.ScriptOf(text);
            if (l == null) return null;
            if (asks && l != own && l != strange && !SpeechModels.Likely(l))
            {
                if (!brief) strange = l;
                string again;
                if (Transcribe(wav, own, ct, out again) == null && !string.IsNullOrEmpty(again) && again.Trim().Length > 0 && SpeechModels.ScriptOf(again) != l) text = again;
                return null;
            }
            if (!brief) { spoken = l; strange = ""; }
            return null;
        }

        public string Transcribe(byte[] wav, string language, CancelToken ct, out string text)
        {
            text = null;
            int pt;
            string k;
            lock (gate) { pt = port; k = key; }
            if (pt <= 0) return "The speech engine is not running.";
            Dictionary<string, string> f = new Dictionary<string, string>();
            f["response_format"] = "json";
            f["temperature"] = "0";
            f["max_tokens"] = "512";
            if (language.Length > 0) f["language"] = language;
            return SpeechHttp.Post("http://127.0.0.1:" + pt + "/v1/audio/transcriptions", k, f, wav, ct, out text);
        }

        public HttpResult Post(string path, Dictionary<string, object> body, CancelToken ct)
        {
            int pt;
            string k;
            lock (gate) { pt = port; k = key; }
            Dictionary<string, string> h = new Dictionary<string, string>();
            h["Authorization"] = "Bearer " + k;
            h["Content-Type"] = "application/json";
            return Http.SendBytes("http://127.0.0.1:" + pt + path, "POST", h, new UTF8Encoding(false).GetBytes(Json.Write(body)), 180000, ct, 64L * 1024 * 1024, true);
        }

        static string NewKey()
        {
            byte[] b = new byte[24];
            using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            StringBuilder sb = new StringBuilder("sp-");
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        static string Q(string s) { return "\"" + (s ?? "").Replace("\"", "") + "\""; }
    }

    static class SpeechHttp
    {
        public static string Post(string url, string bearer, Dictionary<string, string> fields, byte[] wav, CancelToken ct, out string text)
        {
            text = null;
            string boundary = "----mingent" + Guid.NewGuid().ToString("N");
            MemoryStream ms = new MemoryStream();
            Encoding enc = new UTF8Encoding(false);
            foreach (KeyValuePair<string, string> kv in fields)
            {
                byte[] h = enc.GetBytes("--" + boundary + "\r\nContent-Disposition: form-data; name=\"" + kv.Key + "\"\r\n\r\n" + kv.Value + "\r\n");
                ms.Write(h, 0, h.Length);
            }
            byte[] fh = enc.GetBytes("--" + boundary + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"speech.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
            ms.Write(fh, 0, fh.Length);
            ms.Write(wav, 0, wav.Length);
            byte[] end = enc.GetBytes("\r\n--" + boundary + "--\r\n");
            ms.Write(end, 0, end.Length);
            return Send(url, bearer, "multipart/form-data; boundary=" + boundary, ms.ToArray(), ct, out text);
        }

        public static string PostJson(string url, string bearer, Dictionary<string, object> body, CancelToken ct, out string text)
        {
            return Send(url, bearer, "application/json", new UTF8Encoding(false).GetBytes(Json.Write(body)), ct, out text);
        }

        static string Send(string url, string bearer, string type, byte[] body, CancelToken ct, out string text)
        {
            text = null;
            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers["Authorization"] = "Bearer " + bearer;
            headers["Content-Type"] = type;
            headers["Accept"] = "application/json";
            HttpResult r;
            for (int attempt = 0; ; attempt++)
            {
                r = Http.SendBytes(url, "POST", headers, body, 120000, ct, 1024 * 1024);
                if (r.Cancelled) return "Cancelled.";
                if (!LlmBackend.CreditHeldError(r.Status, (r.Error ?? "") + " " + (r.Text ?? ""))) break;
                LlmBackend.MarkCreditTight();
                if (attempt >= 8) return "OpenRouter is holding the rest of your credit for requests that are still running, so it turned the dictation down. Add credit, or dictate again when the agent is done.";
                int ms = Math.Min(6000, 1500 + attempt * 1000);
                if (ct == null) System.Threading.Thread.Sleep(ms);
                else if (!ct.Sleep(ms)) return "Cancelled.";
            }
            if (r.Status == 401) return "The OpenRouter key was rejected. Check it in Settings > Models.";
            if (r.Status != 200) return r.Error ?? ("HTTP " + r.Status);
            object o = Json.TryParse(r.Text ?? "");
            string t = Json.Str(o, "text");
            if (t == null) return "The speech service sent an answer without text.";
            text = Clean(t);
            return null;
        }

        public static string Clean(string t)
        {
            t = t ?? "";
            int i = t.LastIndexOf("<asr_text>", StringComparison.Ordinal);
            if (i >= 0) t = t.Substring(i + "<asr_text>".Length);
            t = t.Replace("</asr_text>", "").Trim();
            return t.Trim('\u55EF', '\u5443', '\u5514', '\u3002', '\uFF0C', '\u3001', '\uFF1F', '\uFF01', '\u2026', '.', ',', '?', '!', ' ').Length == 0 ? "" : t;
        }

        public static byte[] Wav(short[] pcm, int offset, int count, int rate)
        {
            byte[] b = new byte[44 + count * 2];
            Encoding a = Encoding.ASCII;
            a.GetBytes("RIFF").CopyTo(b, 0);
            BitConverter.GetBytes(36 + count * 2).CopyTo(b, 4);
            a.GetBytes("WAVEfmt ").CopyTo(b, 8);
            BitConverter.GetBytes(16).CopyTo(b, 16);
            BitConverter.GetBytes((short)1).CopyTo(b, 20);
            BitConverter.GetBytes((short)1).CopyTo(b, 22);
            BitConverter.GetBytes(rate).CopyTo(b, 24);
            BitConverter.GetBytes(rate * 2).CopyTo(b, 28);
            BitConverter.GetBytes((short)2).CopyTo(b, 32);
            BitConverter.GetBytes((short)16).CopyTo(b, 34);
            a.GetBytes("data").CopyTo(b, 36);
            BitConverter.GetBytes(count * 2).CopyTo(b, 40);
            Buffer.BlockCopy(pcm, offset * 2, b, 44, count * 2);
            return b;
        }
    }

    class MicCapture : ICapture
    {
        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEHDR { public IntPtr lpData; public int dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public int dwFlags, dwLoops; public IntPtr lpNext, reserved; }

        [DllImport("winmm.dll")] static extern int waveInGetNumDevs();
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int device, ref WAVEFORMATEX fmt, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

        public const int Rate = 16000;
        const int Buffers = 12, Samples = 800;
        static readonly int HdrSize = Marshal.SizeOf(typeof(WAVEHDR));
        static readonly int FlagsAt = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags");
        static readonly int RecordedAt = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwBytesRecorded");

        IntPtr handle = IntPtr.Zero;
        readonly IntPtr[] headers = new IntPtr[Buffers], data = new IntPtr[Buffers];
        Thread pump;
        volatile bool running;
        readonly Action<short[]> sink;

        public MicCapture(Action<short[]> sink) { this.sink = sink; }

        public string Start()
        {
            if (waveInGetNumDevs() <= 0) return NoMic;
            WAVEFORMATEX f = new WAVEFORMATEX();
            f.wFormatTag = 1;
            f.nChannels = 1;
            f.nSamplesPerSec = Rate;
            f.wBitsPerSample = 16;
            f.nBlockAlign = 2;
            f.nAvgBytesPerSec = Rate * 2;
            int r = waveInOpen(out handle, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0);
            if (r != 0) { handle = IntPtr.Zero; return r == 4 ? "Another program is using the microphone right now." : NoMic; }
            for (int i = 0; i < Buffers; i++)
            {
                data[i] = Marshal.AllocHGlobal(Samples * 2);
                headers[i] = Marshal.AllocHGlobal(HdrSize);
                WAVEHDR h = new WAVEHDR();
                h.lpData = data[i];
                h.dwBufferLength = Samples * 2;
                Marshal.StructureToPtr(h, headers[i], false);
                waveInPrepareHeader(handle, headers[i], HdrSize);
                waveInAddBuffer(handle, headers[i], HdrSize);
            }
            if (waveInStart(handle) != 0) { Dispose(); return NoMic; }
            running = true;
            pump = new Thread(Pump);
            pump.IsBackground = true;
            pump.Name = "Microphone";
            pump.Start();
            return null;
        }

        public const string NoMic = "Mingent can\u2019t use the microphone. Check that one is connected, and that Windows Settings > Privacy & security > Microphone lets desktop apps use it.";

        void Pump()
        {
            int next = 0;
            while (running)
            {
                bool any = false;
                for (int n = 0; n < Buffers && running; n++)
                {
                    IntPtr h = headers[next];
                    if ((Marshal.ReadInt32(h, FlagsAt) & 1) == 0) break;
                    int bytes = Marshal.ReadInt32(h, RecordedAt);
                    if (bytes > 0)
                    {
                        short[] s = new short[bytes / 2];
                        Marshal.Copy(data[next], s, 0, s.Length);
                        try { sink(s); } catch { }
                    }
                    Marshal.WriteInt32(h, RecordedAt, 0);
                    Marshal.WriteInt32(h, FlagsAt, Marshal.ReadInt32(h, FlagsAt) & ~1);
                    if (running) waveInAddBuffer(handle, h, HdrSize);
                    next = (next + 1) % Buffers;
                    any = true;
                }
                if (!any) Thread.Sleep(15);
            }
        }

        public void Dispose()
        {
            running = false;
            Thread t = pump;
            if (t != null && t != Thread.CurrentThread) { try { t.Join(1000); } catch { } }
            pump = null;
            IntPtr h = handle;
            handle = IntPtr.Zero;
            if (h != IntPtr.Zero)
            {
                try { waveInReset(h); } catch { }
                for (int i = 0; i < Buffers; i++) if (headers[i] != IntPtr.Zero) { try { waveInUnprepareHeader(h, headers[i], HdrSize); } catch { } }
                try { waveInClose(h); } catch { }
            }
            for (int i = 0; i < Buffers; i++)
            {
                if (headers[i] != IntPtr.Zero) { Marshal.FreeHGlobal(headers[i]); headers[i] = IntPtr.Zero; }
                if (data[i] != IntPtr.Zero) { Marshal.FreeHGlobal(data[i]); data[i] = IntPtr.Zero; }
            }
        }
    }

    delegate string SpeechToText(byte[] wav, CancelToken ct, out string text);

    class DictationSession
    {
        const int Rate = MicCapture.Rate, Frame = SpeechDetector.Size;
        const int PreRoll = Rate * 3 / 10, PauseFrames = 35, ShortPauseFrames = 9, WordPauseFrames = 12;
        const int NoticedFrames = 8, SureFrames = 16, StopFrames = 24;
        const int LongSegment = Rate * 16, MaxSegment = Rate * 28;

        readonly object gate = new object();
        readonly SpeechToText stt;
        readonly Func<string> readiness;
        readonly int partialStep, partialGapMs;
        readonly CancelToken ct = new CancelToken();
        ICapture mic;
        Thread worker;
        bool busy;
        long lastSpeech;

        readonly List<short> live = new List<short>();
        sealed class Piece
        {
            public short[] Audio;
            public string Text = "";
            public bool Typed, Over, Open;
        }

        readonly List<Piece> pieces = new List<Piece>();
        short[] frameBuf = new short[Frame];
        int frameFill, speechFrames, silenceRun, firstSpeech = -1, liveId, partialLen;
        long heard, loudSamples;
        double floor = -60, level;
        readonly double[] recent = new double[94], latest = { -100, -100, -100, -100, -100, -100 };
        int recentCount, recentAt, latestAt, voiced, hush;
        bool noticed, worded, strict;
        readonly SpeechDetector detector = new SpeechDetector();
        string partial = "";
        volatile bool stopping, ended;
        string error;
        CancelToken partialCt;
        string raw;
        int rawId = -1, flightId = -1, trace;
        long rawTo, flightTo;
        bool landing, settled;
        double own = -100, lively, pace;

        public event Action<string> TextChanged;
        public event Action<string> Ended;
        public event Action Changed;

        public DictationSession(SpeechToText stt, Func<string> readiness, bool cloud)
        {
            this.stt = stt;
            this.readiness = readiness;
            partialStep = cloud ? Rate * 6 / 5 : Rate * 2 / 5;
            partialGapMs = cloud ? 1500 : 250;
        }

        public double Level { get { return Strict && speechFrames < 4 ? 0 : level * lively; } }
        int Least { get { return WantEchoFree ? 6 : 4; } }
        int Pause { get { return WantEchoFree ? 16 : PauseFrames; } }
        bool Covers(int id, long to) { return id == liveId && to >= lastSpeech + Rate * 3 / 20; }
        bool Underway { get { return partialCt != null && Covers(flightId, flightTo); } }
        public bool Stopping { get { return stopping; } }
        public volatile bool Waiting;
        public bool WantEchoFree;
        public bool EchoFree { get; private set; }
        public volatile bool Muted;
        public event Action SpeechNoticed;

        public bool Strict
        {
            get { return strict; }
            set { lock (gate) { if (strict && !value) worded = false; strict = value; } }
        }

        public bool Hearing
        {
            get
            {
                lock (gate)
                {
                    if (heard - lastSpeech > Rate * 3 / 2 || (speechFrames == 0 && !busy && Pending() == null)) noticed = false;
                    return noticed;
                }
            }
        }

        public bool Talking { get { lock (gate) return voiced >= (Strict ? StopFrames : SureFrames) || worded; } }

        public volatile bool Answers;
        volatile bool hesitates;

        public bool Hesitates { get { return hesitates; } }

        string Tidied(string text)
        {
            hesitates = SpokenWords.Hesitates(text);
            return SpokenWords.Tidy(text);
        }



        public int QuietMs { get { lock (gate) return (int)Math.Min(int.MaxValue, (heard - lastSpeech) * 1000 / Rate); } }

        public bool Settled { get { lock (gate) return Pending() == null && !busy && speechFrames < Least; } }

        public bool Empty { get { lock (gate) return pieces.Count == 0 && partial.Length == 0 && speechFrames < Least; } }

        public void Push()
        {
            lock (gate)
            {
                if (speechFrames < 2 && partial.Length == 0) return;
                if (Covers(rawId, rawTo)) { Settle(raw); settled = true; }
                else PushLive(true);
            }
        }

        static int Count(string t) { return (t ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length; }

        internal static bool Lost(string had, string now)
        {
            int a = Count(had), b = Count(now);
            return !Talk.Noise(had) && (b == 0 ? a > 2 : a > 7 && b * 2 < a);
        }

        public string Take()
        {
            lock (gate)
            {
                string s = Joined(false);
                pieces.Clear();
                partial = "";
                return s;
            }
        }

        Piece Pending()
        {
            foreach (Piece p in pieces) if (p.Audio != null) return p;
            return null;
        }

        string Joined(bool all)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Piece p in pieces) if (p.Typed) sb.Append(p.Text); else Join(sb, p.Text);
            if (all) Join(sb, partial);
            return sb.ToString();
        }

        public void Insert(string typed)
        {
            if (string.IsNullOrEmpty(typed)) return;
            lock (gate)
            {
                if (speechFrames < 2 && partial.Length == 0 && pieces.Count > 0 && pieces[pieces.Count - 1].Typed) { pieces[pieces.Count - 1].Text += typed; return; }
                if (speechFrames >= 2 || partial.Length > 0) PushLive(true);
                pieces.Add(new Piece { Text = typed, Typed = true });
            }
        }

        public void Rewrite(string text)
        {
            lock (gate)
            {
                live.Clear();
                Rest();
                pieces.Clear();
                if (!string.IsNullOrEmpty(text)) pieces.Add(new Piece { Text = text, Typed = true });
            }
        }

        static string Core(string w)
        {
            int a = 0, b = w.Length;
            while (a < b && !char.IsLetterOrDigit(w[a])) a++;
            while (b > a && !char.IsLetterOrDigit(w[b - 1])) b--;
            return w.Substring(a, b - a).ToLowerInvariant();
        }

        internal static string Steady(string shown, string now)
        {
            now = now.Trim();
            int end = now.Length;
            while (end > 0 && ".,;:!?…。，、？！".IndexOf(now[end - 1]) >= 0) end--;
            now = now.Substring(0, end);
            if (shown.Length == 0 || now.Length == 0) return now;
            string[] a = shown.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), b = now.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int keep = 0, most = Math.Min(a.Length - 3, b.Length);
            while (keep < most && Core(a[keep]) == Core(b[keep])) keep++;
            for (int i = 0; i < keep; i++) b[i] = a[i];
            return string.Join(" ", b);
        }

        public string Text
        {
            get
            {
                lock (gate) return Joined(true);
            }
        }

        static void Join(StringBuilder sb, string t)
        {
            if (string.IsNullOrEmpty(t)) return;
            if (sb.Length > 0 && !char.IsWhiteSpace(sb[sb.Length - 1])) sb.Append(' ');
            sb.Append(t);
        }

        public string Start()
        {
            if (WantEchoFree)
            {
                EchoFreeMic e = new EchoFreeMic(OnSamples);
                if (e.Start() == null) { mic = e; EchoFree = true; }
            }
            if (mic == null)
            {
                MicCapture m = new MicCapture(OnSamples);
                string err = m.Start();
                if (err != null) return err;
                mic = m;
            }
            worker = new Thread(Work);
            worker.IsBackground = true;
            worker.Name = "Dictation";
            worker.Start();
            return null;
        }

        public void Stop()
        {
            lock (gate)
            {
                if (!stopping)
                {
                    stopping = true;
                    bool done = Covers(rawId, rawTo);
                    landing = !done && Underway;
                    if (done) Settle(raw);
                    else if (!landing) PushLive(true);
                }
                if (partialCt != null && !landing) partialCt.Cancel();
            }
            ReleaseMic();
            Fire(Changed);
        }

        public void Abort()
        {
            ended = true;
            stopping = true;
            ct.Cancel();
            lock (gate) { if (partialCt != null) partialCt.Cancel(); }
            ReleaseMic();
        }

        readonly StringBuilder recognized = new StringBuilder();

        public string Recognized { get { lock (gate) return recognized.ToString(); } }

        void Obey(Piece p)
        {
            if (p.Text.Length > 0) recognized.Append(recognized.Length > 0 ? " " : "").Append(p.Text);
            string order = WantEchoFree ? null : SpokenWords.Order(p.Text);
            if (order == null) return;
            int at = pieces.IndexOf(p);
            if (order != "-") { p.Text = order; p.Typed = true; return; }
            pieces.RemoveAt(at);
            if (at > 0 && !(pieces[at - 1].Typed && pieces[at - 1].Text.Trim().Length > 0)) pieces.RemoveAt(at - 1);
        }

        void Settle(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length > 0) { Piece p = new Piece { Text = text }; pieces.Add(p); Obey(p); }
            live.Clear();
            Rest();
        }

        void ReleaseMic()
        {
            ICapture m = mic;
            mic = null;
            if (m != null) ThreadPool.QueueUserWorkItem(delegate { m.Dispose(); });
        }

        void OnSamples(short[] s)
        {
            if (stopping) return;
            if (Muted)
            {
                lock (gate)
                {
                    if (speechFrames >= Least || partial.Length > 0) PushLive(true);
                    else if (live.Count > 0 || speechFrames > 0) { live.Clear(); Rest(); }
                    voiced = 0;
                    noticed = false;
                    heard += s.Length;
                    lastSpeech = heard;
                    frameFill = 0;
                    level = 0;
                }
                return;
            }
            bool fresh;
            lock (gate)
            {
                double peak = 0;
                foreach (short x in s)
                {
                    live.Add(x);
                    heard++;
                    if (x != 0) loudSamples++;
                    double a = Math.Abs((int)x) / 32768.0;
                    if (a > peak) peak = a;
                    frameBuf[frameFill++] = x;
                    if (frameFill == Frame) { frameFill = 0; OnFrame(); }
                }
                level = Math.Max(peak > 0 ? Math.Min(1.0, Math.Max(0, (20 * Math.Log10(peak) + 50) / 44)) : 0, level * 0.6);
                if (!EchoFree && heard > Rate * 3 && loudSamples == 0) { error = MicCapture.NoMic; stopping = true; }
                fresh = settled;
                settled = false;
            }
            if (fresh) Fire(TextChanged, Text);
            Fire(Changed);
        }

        void OnFrame()
        {
            double sum = 0;
            for (int i = 0; i < Frame; i++) { double v = frameBuf[i]; sum += v * v; }
            double rms = Math.Sqrt(sum / Frame) / 32768.0;
            double db = rms > 0 ? 20 * Math.Log10(rms) : -100;
            recent[recentAt] = db;
            recentAt = (recentAt + 1) % recent.Length;
            if (recentCount < recent.Length) recentCount++;
            double[] sorted = new double[recentCount];
            Array.Copy(recent, sorted, recentCount);
            Array.Sort(sorted);
            floor = Math.Max(-85, Math.Min(-35, sorted[recentCount * 15 / 100]));
            latest[latestAt] = db;
            latestAt = (latestAt + 1) % latest.Length;
            double loudest = -100;
            foreach (double v in latest) loudest = Math.Max(loudest, v);
            double chance = detector.Hear(frameBuf);
            bool near = loudest > (Strict ? Math.Max(-46, floor + 18) : WantEchoFree ? Math.Max(-50, Math.Max(floor + 10, own - 24)) : -56);
            bool voice = near && chance > (speechFrames > 0 && silenceRun == 0 ? 0.35 : WantEchoFree ? 0.6 : 0.5);
            own = voice && chance > 0.8 ? own < -90 ? loudest : own + (loudest > own ? 0.2 : 0.02) * (loudest - own) : own - 0.01;
            lively = voice ? 1 : lively * 0.8;
            trace = (trace << 1 | (voice ? 1 : 0)) & 0xFF;
            if (voice)
            {
                speechFrames++;
                silenceRun = 0;
                if (!WantEchoFree || Ones(trace) >= 4) lastSpeech = heard;
                if (firstSpeech < 0) firstSpeech = Math.Max(0, live.Count - Frame);
            }
            else silenceRun++;
            if (near && chance > 0.8)
            {
                voiced++;
                hush = 0;
                if (voiced == NoticedFrames) noticed = true;
                if (Strict && (voiced == NoticedFrames || voiced == StopFrames)) Notice();
            }
            else if (++hush > NoticedFrames) voiced = 0;
            if (speechFrames >= Least)
            {
                bool pause = silenceRun >= (Strict && speechFrames < SureFrames ? WordPauseFrames : Pause);
                if (pause && !Strict && Covers(rawId, rawTo)) { Settle(raw); settled = true; }
                else if (pause && !Strict && Underway) { }
                else if (pause || (live.Count >= LongSegment && silenceRun >= ShortPauseFrames) || live.Count >= MaxSegment) PushLive(false);
            }
            else if (firstSpeech < 0 && live.Count > Rate * 2)
            {
                live.RemoveRange(0, live.Count - PreRoll);
            }
            else if (firstSpeech >= 0 && silenceRun > Pause)
            {
                firstSpeech = -1;
                speechFrames = 0;
            }
        }

        static int Ones(int v) { int n = 0; for (; v != 0; v &= v - 1) n++; return n; }

        void Notice() { ThreadPool.QueueUserWorkItem(delegate { Fire(SpeechNoticed); }); }

        void Heard(string text, bool over)
        {
            if (!over || !Strict || Talk.Noise(text) || !Answers && Talk.Nod(text)) return;
            worded = true;
            Notice();
        }

        void PushLive(bool all)
        {
            if (speechFrames >= Least || (all && speechFrames >= 2))
            {
                int from = Math.Max(0, firstSpeech - PreRoll);
                pieces.Add(new Piece { Audio = live.GetRange(from, live.Count - from).ToArray(), Text = partial, Over = Strict, Open = Answers });
            }
            else if (all && partial.Length > 0) pieces.Add(new Piece { Text = partial });
            live.Clear();
            Rest();
        }

        void Rest()
        {
            speechFrames = 0;
            silenceRun = 0;
            firstSpeech = -1;
            liveId++;
            partial = "";
            partialLen = 0;
        }

        void Work()
        {
            DateTime lastPartial = DateTime.MinValue, waitFrom = DateTime.MinValue;
            int missed = 0;
            try
            {
                while (!ended)
                {
                    string ready = readiness != null ? readiness() : null;
                    if (ready == "")
                    {
                        if (!Waiting) { Waiting = true; waitFrom = DateTime.UtcNow; Fire(Changed); }
                        if (stopping) lock (gate) if (Pending() == null) break;
                        if (stopping && (DateTime.UtcNow - waitFrom).TotalSeconds > 60) { error = "The speech model did not finish loading."; break; }
                        Thread.Sleep(100);
                        continue;
                    }
                    if (ready != null) { error = ready; break; }
                    if (Waiting) { Waiting = false; Fire(Changed); }
                    Piece seg = null;
                    short[] snap = null;
                    int id = 0;
                    CancelToken pct = null;
                    lock (gate)
                    {
                        if (error != null) break;
                        seg = Pending();
                        if (seg != null) busy = true;
                        else if (!stopping && speechFrames >= (Strict ? NoticedFrames : WantEchoFree ? Least : 2) && (!WantEchoFree || Strict || pace < 700 || silenceRun >= 5) && firstSpeech >= 0 && live.Count - partialLen >= partialStep && (DateTime.UtcNow - lastPartial).TotalMilliseconds >= partialGapMs)
                        {
                            int from = Math.Max(0, firstSpeech - PreRoll);
                            snap = live.GetRange(from, live.Count - from).ToArray();
                            id = liveId;
                            partialLen = live.Count;
                            pct = partialCt = new CancelToken();
                            flightId = liveId;
                            flightTo = heard;
                        }
                        else if (stopping) break;
                    }
                    if (seg != null)
                    {
                        string text;
                        byte[] wav = SpeechHttp.Wav(seg.Audio, 0, seg.Audio.Length, Rate);
                        string err = stt(wav, ct, out text);
                        if (err != null && !ct.IsCancelled) { Thread.Sleep(600); if (!ct.IsCancelled) err = stt(wav, ct, out text); }
                        if (err != null) { lock (gate) busy = false; if (!ct.IsCancelled) error = err; break; }
                        text = Tidied(text);
                        lock (gate) { if (!Lost(seg.Text, text)) seg.Text = text ?? ""; seg.Audio = null; Heard(seg.Text, seg.Over); if (seg.Text.Length == 0 || seg.Over && !seg.Open && Talk.Nod(seg.Text)) pieces.Remove(seg); else Obey(seg); busy = false; }
                        Fire(TextChanged, Text);
                        continue;
                    }
                    if (snap != null)
                    {
                        lastPartial = DateTime.UtcNow;
                        string text;
                        string err = stt(SpeechHttp.Wav(snap, 0, snap.Length, Rate), pct, out text);
                        if (err == null) text = Tidied(text);
                        double took = (DateTime.UtcNow - lastPartial).TotalMilliseconds;
                        if (err == null) pace = pace == 0 ? took : pace * 0.6 + took * 0.4;
                        bool last;
                        lock (gate)
                        {
                            partialCt = null;
                            last = landing;
                            landing = false;
                            if (last && err != null && !ct.IsCancelled) PushLive(true);
                            else if (last) Settle(Lost(partial, text) ? partial : text);
                            else if (err == null && id == liveId && !Lost(partial, text)) { raw = text; rawId = id; rawTo = flightTo; }
                        }
                        if (last && !ct.IsCancelled) continue;
                        if (err != null && pct.IsCancelled && !ct.IsCancelled) continue;
                        if (err != null && !ct.IsCancelled && ++missed < 3) { Thread.Sleep(300); continue; }
                        if (err != null) { if (!ct.IsCancelled) error = err; break; }
                        missed = 0;
                        bool show = false;
                        lock (gate) { if (id == liveId && !stopping && !Lost(partial, text)) { Heard(text ?? "", true); partial = Steady(partial, text ?? ""); show = true; } }
                        if (show) Fire(TextChanged, Text);
                        continue;
                    }
                    Thread.Sleep(40);
                }
            }
            catch (Exception ex) { error = ex.Message; }
            bool aborted = ended;
            ended = true;
            stopping = true;
            ReleaseMic();
            lock (gate)
            {
                if (partial.Length > 0) pieces.Add(new Piece { Text = partial });
                foreach (Piece p in pieces) p.Audio = null;
                partial = "";
            }
            if (!aborted) { Fire(TextChanged, Text); Fire(Ended, error); }
        }

        void Fire(Action a) { if (a == null) return; try { a(); } catch { } }
        void Fire(Action<string> a, string v) { if (a == null) return; try { a(v); } catch { } }
    }

    static class Dictation
    {
        static readonly object gate = new object();
        static string mode = "off", modelId = "", cloudModel = "", cloudKey = "";
        static readonly object work = new object();
        static int generation;
        static CancelToken running;
        static volatile string problem;
        static volatile bool preparing;
        static double progress = -1;

        public static event Action Changed;

        public static bool On { get { return mode != "off"; } }
        public static bool Local { get { return mode == "local"; } }
        public static SpeechModel Model { get { return SpeechModels.Find(modelId); } }
        public static bool Preparing { get { return preparing; } }
        public static double Progress { get { return progress; } }
        public static string Problem { get { return problem; } }

        public static void Apply(Settings s)
        {
            string m = s.Dictation == "local" || s.Dictation == "cloud" ? s.Dictation : "off";
            SpeechModel model = SpeechModels.Find(s.DictationModel);
            CancelToken ct = new CancelToken(), before;
            int gen;
            lock (gate)
            {
                cloudModel = string.IsNullOrEmpty(s.DictationCloud) ? SpeechModels.CloudIds[0] : s.DictationCloud;
                cloudKey = s.KeyOpenRouter ?? "";
                if (m == "local" && mode == m && modelId == model.Id && (preparing || (problem == null && SpeechEngine.Instance.RunningModel(model)))) return;
                mode = m;
                modelId = model.Id;
                gen = ++generation;
                before = running;
                running = ct;
                preparing = m == "local";
            }
            if (before != null) before.Cancel();
            problem = null;
            if (m != "local")
            {
                progress = -1;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    SpeechEngine.Instance.Stop();
                    lock (work) if (Current(gen)) SpeechEngine.DropParts(SpeechModels.All);
                });
                Fire();
                return;
            }
            progress = SpeechEngine.Installed(model) ? -1 : 0;
            Fire();
            Thread t = new Thread(delegate ()
            {
                string err = null;
                lock (work)
                {
                    if (!Current(gen)) return;
                    if (!SpeechEngine.Installed(model))
                        err = SpeechEngine.Instance.Setup(model, delegate (long d, long total)
                        {
                            if (Current(gen)) { progress = total > 0 ? Math.Min(1.0, d / (double)total) : 0; Fire(); }
                        }, ct);
                    if (err == null && Current(gen)) { progress = -1; Fire(); err = SpeechEngine.Instance.Start(model, ct); }
                }
                if (!Current(gen)) return;
                preparing = false;
                progress = -1;
                problem = err;
                Fire();
            });
            t.IsBackground = true;
            t.Name = "Speech setup";
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        static bool Current(int gen) { lock (gate) return gen == generation; }

        static void Fire()
        {
            Action a = Changed;
            if (a != null) { try { a(); } catch { } }
        }

        public static string StatusText(Settings s)
        {
            if (s.Dictation == "cloud") return string.IsNullOrEmpty(s.KeyOpenRouter) ? "Add your OpenRouter key in Models" : "Uses " + SpeechModels.CloudName(string.IsNullOrEmpty(s.DictationCloud) ? SpeechModels.CloudIds[0] : s.DictationCloud) + " on OpenRouter.";
            SpeechModel m = SpeechModels.Find(s.DictationModel);
            if (mode == "local" && m.Id == modelId)
            {
                if (preparing && progress >= 0) return "Downloading the speech model: " + (int)Math.Round(progress * 100) + "%";
                if (preparing) return "Loading the speech model...";
                if (problem != null) return problem;
                if (SpeechEngine.Instance.Ready) return "Ready. " + m.Title + " is loaded.";
            }
            if (SpeechEngine.Installed(m)) return "Downloaded. It loads when you save.";
            return "Not downloaded yet. It downloads when you save (" + ModelCatalog.Size(SpeechEngine.MissingBytes(m)) + ").";
        }

        public static string Tip
        {
            get
            {
                if (!On) return null;
                if (Local)
                {
                    if (preparing && progress >= 0) return "Dictate. The speech model is downloading: " + (int)Math.Round(progress * 100) + "%";
                    if (preparing) return "Dictate. The speech model is loading.";
                    if (problem != null) return "Dictation is not working: " + problem;
                }
                return "Dictate";
            }
        }

        public static DictationSession Begin(out string err)
        {
            err = null;
            string m, cm, ck;
            lock (gate) { m = mode; cm = cloudModel; ck = cloudKey; }
            if (m == "off") { err = "Dictation is off. Switch it on in Settings > Voice."; return null; }
            DictationSession s;
            if (m == "cloud")
            {
                if (Net.Offline) { err = "Offline mode is on (Settings > Privacy), so dictation through OpenRouter is off. Choose On this PC in Settings > Voice to dictate offline."; return null; }
                string key = Secret.Unprotect(ck);
                if (string.IsNullOrEmpty(key)) { err = "Dictation through OpenRouter needs your OpenRouter key. Add it in Settings > Models."; return null; }
                string model = cm;
                s = new DictationSession(delegate (byte[] wav, CancelToken ct, out string text)
                {
                    Dictionary<string, object> body = Json.O(
                        "model", model,
                        "input_audio", Json.O("data", Convert.ToBase64String(wav), "format", "wav"),
                        "response_format", "json",
                        "provider", Json.O("options", Json.O("azure", Json.O("profanityFilterMode", "None"))));
                    return SpeechHttp.PostJson(ModelCatalog.OpenRouterBase + "/audio/transcriptions", key, body, ct, out text);
                }, null, true);
            }
            else
            {
                if (preparing && progress >= 0) { err = "The speech model is still downloading (" + (int)Math.Round(progress * 100) + "%). Dictation works as soon as it\u2019s done."; return null; }
                if (!preparing && !SpeechEngine.Instance.Ready)
                {
                    if (!SpeechEngine.Installed(Model)) { err = problem ?? "The speech model is not downloaded. Check Settings > Voice."; return null; }
                    Revive();
                }
                s = new DictationSession(SpeechEngine.Instance.Transcribe, delegate
                {
                    if (SpeechEngine.Instance.Ready) return null;
                    if (preparing) return "";
                    return problem ?? "The speech engine is not running. Check Settings > Voice.";
                }, false);
            }
            return s;
        }

        static int borrowed;
        static bool lent;

        internal static bool Knows(string lang)
        {
            string m;
            lock (gate) m = mode;
            SpeechModel own = SpeechEngine.Installed(Model) ? Model : Array.Find(SpeechModels.All, SpeechEngine.Installed);
            return m == "cloud" || own == null || SpeechModels.Knows(own, lang);
        }

        internal static string Listener(string lang, bool strange, Func<string, bool> online, CancelToken ct, Action<string> phase, out Func<byte[], string[]> hear, out Action done, out string by)
        {
            hear = null;
            by = null;
            done = delegate { };
            string m, cm, ck;
            lock (gate) { m = mode; cm = string.IsNullOrEmpty(cloudModel) ? SpeechModels.CloudIds[0] : cloudModel; ck = cloudKey; }
            SpeechModel own = SpeechEngine.Installed(Model) ? Model : Array.Find(SpeechModels.All, delegate(SpeechModel x) { return SpeechEngine.Installed(x) && SpeechModels.Knows(x, lang); }) ?? Array.Find(SpeechModels.All, SpeechEngine.Installed);
            bool knows = own != null && !strange && SpeechModels.Knows(own, lang);
            string key = (m == "cloud" || !knows) && !Net.Offline ? Secret.Unprotect(ck) : "", spoken = strange || lang.Length == 0 ? "the language that is spoken here" : FilmCast.Language(lang);
            if (!string.IsNullOrEmpty(key) && (m == "cloud" || online(own == null ? "There is no speech model on this PC." : own.Title + " on this PC doesn't know " + spoken + ".")))
            {
                if (m != "cloud") by = SpeechModels.CloudName(cm) + " at OpenRouter, because " + (own == null ? "there is no speech model on this PC" : own.Title + " doesn't know " + spoken);
                hear = delegate(byte[] wav)
                {
                    string text, err = SpeechHttp.PostJson(ModelCatalog.OpenRouterBase + "/audio/transcriptions", key, Json.O("model", cm, "input_audio", Json.O("data", Convert.ToBase64String(wav), "format", "wav"), "response_format", "json"), ct, out text);
                    return new[] { err, text };
                };
                return null;
            }
            if (own != null && strange) return own.Title + ", the speech model on this PC, doesn't know the language that is spoken here, so what it wrote down makes no sense. Qwen3-ASR under Settings > Voice (dictation, on this PC) knows 30 languages, and with an OpenRouter key it can be done online";
            if (own == null) return "Turning speech into captions needs a speech model, and there is none on this PC yet. The user gets one in Settings > Voice, under dictation (\"On this PC\", " + ModelCatalog.Size(SpeechEngine.MissingBytes(Model)) + "). Until then write the captions yourself, as a list with times.";
            int mine = Interlocked.Increment(ref borrowed);
            if (!SpeechEngine.Instance.Ready)
            {
                phase("Loading the speech model");
                string err = SpeechEngine.Instance.Start(own, ct);
                if (err != null) return err;
                lent = m != "local";
            }
            if (lent)
                done = delegate
                {
                    Thread t = new Thread(delegate()
                    {
                        Thread.Sleep(60000);
                        lock (gate) { if (mine != borrowed || mode == "local") return; lent = false; }
                        SpeechEngine.Instance.Stop();
                    });
                    t.IsBackground = true;
                    t.Start();
                };
            hear = delegate(byte[] wav) { string text, err = SpeechEngine.Instance.Transcribe(wav, ct, out text); return new[] { err, text }; };
            return null;
        }

        static void Revive()
        {
            Settings s = new Settings();
            lock (gate) { s.Dictation = mode; s.DictationModel = modelId; s.DictationCloud = cloudModel; s.KeyOpenRouter = cloudKey; }
            Apply(s);
        }

        public static void Shutdown()
        {
            lock (gate) generation++;
            SpeechEngine.Instance.Stop();
            SpeechEngine.Voice.Stop();
        }
    }
}
