using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    static class VoiceModels
    {
        public const string Windows = "windows";
        public static readonly string[] Ids = { "hexgrad/kokoro-82m", "google/gemini-3.8-flash-lite-tts", "mistralai/voxtral-mini-tts-3-0", "elevenlabs/eleven-flash-v2.5", Windows };
        public static readonly string[] Names = { "Kokoro 82M", "Gemini 3.8 Flash Lite TTS", "Voxtral TTS 3", "ElevenLabs Flash v2.5", "Windows voice" };
        public static readonly string[] Notes = { "the cheapest, natural English voices", "many languages, steerable tone", "Mistral, expressive", "the most natural, costs the most", "free and offline, sounds robotic" };
        static readonly string[][] voices = {
            new[] { "af_heart", "af_bella", "af_nicole", "af_sarah", "af_sky", "af_nova", "af_alloy", "af_aoede", "af_jessica", "af_kore", "af_river", "am_adam", "am_echo", "am_eric", "am_fenrir", "am_liam", "am_michael", "am_onyx", "am_puck", "bf_alice", "bf_emma", "bf_isabella", "bf_lily", "bm_daniel", "bm_fable", "bm_george", "bm_lewis" },
            new[] { "Kore", "Zephyr", "Puck", "Charon", "Fenrir", "Leda", "Orus", "Aoede", "Callirrhoe", "Autonoe", "Enceladus", "Iapetus" },
            new[] { "en_paul_neutral", "en_paul_cheerful", "en_paul_confident", "en_paul_happy", "en_paul_excited" },
            new[] { "george", "sarah", "adam", "alice", "bella", "bill", "brian", "callum", "charlie", "chris", "daniel", "eric" },
            new string[0]
        };

        public static int IndexOf(string id)
        {
            int i = Array.IndexOf(Ids, id ?? "");
            return i < 0 ? 0 : i;
        }

        public static string[] VoicesOf(string id)
        {
            int i = IndexOf(id);
            return i == Ids.Length - 1 ? WindowsVoice.Names() : voices[i];
        }

        public static string Voice(string id, string voice)
        {
            string[] v = VoicesOf(id);
            if (!string.IsNullOrEmpty(voice) && Array.IndexOf(v, voice) >= 0) return voice;
            return v.Length > 0 ? v[0] : "";
        }

        public static string Format(string id) { return id != null && id.StartsWith("google/", StringComparison.Ordinal) ? "wav" : "mp3"; }
    }

    static class SpeechText
    {
        static readonly Regex Fence = new Regex(@"^\s*(```|~~~)", RegexOptions.CultureInvariant);
        static readonly Regex Image = new Regex(@"!\[[^\]]*\]\([^)]*\)", RegexOptions.CultureInvariant);
        static readonly Regex Link = new Regex(@"\[([^\]]+)\]\(([^)]*)\)", RegexOptions.CultureInvariant);
        static readonly Regex Url = new Regex(@"\b(?:https?|file)://[^\s)>\]]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        static readonly Regex WinPath = new Regex(@"(?:[A-Za-z]:\\|\\\\)[^\s`*<>""|]*", RegexOptions.CultureInvariant);
        static readonly Regex UnixPath = new Regex(@"(?<![\w.])/(?:[\w.-]+/)+([\w.-]+)", RegexOptions.CultureInvariant);
        static readonly Regex Code = new Regex(@"`([^`]+)`", RegexOptions.CultureInvariant);
        static readonly Regex Cite = new Regex(@"\[\d+(?:\s*,\s*\d+)*\]", RegexOptions.CultureInvariant);
        static readonly Regex Strong = new Regex(@"(\*\*|__)(.+?)\1", RegexOptions.CultureInvariant);
        static readonly Regex Em = new Regex(@"(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])|(?<![\w_])_(?!\s)(.+?)(?<!\s)_(?![\w_])", RegexOptions.CultureInvariant);
        static readonly Regex Strike = new Regex(@"~~(.+?)~~", RegexOptions.CultureInvariant);
        static readonly Regex Html = new Regex(@"</?[a-zA-Z][^>]*>", RegexOptions.CultureInvariant);
        static readonly Regex InlineMath = new Regex(@"\$([^$\n]+)\$", RegexOptions.CultureInvariant);
        static readonly Regex TexCommand = new Regex(@"\\([a-zA-Z]+)", RegexOptions.CultureInvariant);
        static readonly Regex Bullet = new Regex(@"^\s*(?:[-*+]|\d+[.)])\s+(\[[ xX]\]\s+)?", RegexOptions.CultureInvariant);
        static readonly Regex Heading = new Regex(@"^\s*#{1,6}\s+", RegexOptions.CultureInvariant);
        static readonly Regex Quote = new Regex(@"^\s*>+\s?", RegexOptions.CultureInvariant);
        static readonly Regex Rule = new Regex(@"^\s*([-*_]\s*){3,}$", RegexOptions.CultureInvariant);
        static readonly Regex Sources = new Regex(@"^\s*(\*\*|#+\s*)?(sources|references|l\u00E4hteet)\s*:?\s*(\*\*)?\s*:?\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        static readonly Regex Times = new Regex(@"(\d)\s*[\u00D7xX]\s*(?=\d)", RegexOptions.CultureInvariant);
        static readonly Regex Count = new Regex(@"\b(\d+)\s*\u00D7", RegexOptions.CultureInvariant);
        static readonly Regex Space = new Regex(@"[ \t\u00A0]+", RegexOptions.CultureInvariant);
        static readonly Regex Sentence = new Regex(@"(?<=[.!?\u2026])[""'\u201D\u2019)]*\s+(?=[\p{Lu}\p{N}""'\u201C(])", RegexOptions.CultureInvariant);

        static string LastPart(string path)
        {
            string p = path.TrimEnd('\\', '/', '.', ',', ';', ':');
            int i = Math.Max(p.LastIndexOf('\\'), p.LastIndexOf('/'));
            return i >= 0 && i < p.Length - 1 ? p.Substring(i + 1) : p;
        }

        static string Inline(string s)
        {
            s = Image.Replace(s, "");
            s = Link.Replace(s, delegate(Match m)
            {
                string text = m.Groups[1].Value.Trim();
                if (Url.IsMatch(text) || WinPath.IsMatch(text)) return LastPart(text);
                return text;
            });
            s = Code.Replace(s, delegate(Match m)
            {
                string c = m.Groups[1].Value.Trim();
                if (WinPath.IsMatch(c) || c.IndexOf('/') >= 0 && c.IndexOf(' ') < 0) return LastPart(c);
                return c.Length > 40 ? "" : c;
            });
            s = Url.Replace(s, "the link");
            s = WinPath.Replace(s, delegate(Match m) { return LastPart(m.Value); });
            s = UnixPath.Replace(s, "$1");
            s = Cite.Replace(s, "");
            s = InlineMath.Replace(s, delegate(Match m) { return TexCommand.Replace(m.Groups[1].Value, "$1").Replace("{", "").Replace("}", "").Replace("^", " to the power of "); });
            s = Strong.Replace(s, "$2");
            s = Strike.Replace(s, "$1");
            s = Em.Replace(s, delegate(Match m) { return m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value; });
            s = Html.Replace(s, "");
            s = Times.Replace(s, "$1 by ");
            s = Count.Replace(s, "$1 times ");
            s = s.Replace("\u2248", " about ").Replace("\u00D8", " diameter ").Replace("\u2300", " diameter ").Replace("\u00B0", " degrees").Replace("\u00B1", " plus or minus ").Replace("\u2264", " at most ").Replace("\u2265", " at least ");
            s = s.Replace("\u2192", " to ").Replace("->", " to ").Replace("\u2190", " from ").Replace("=>", " to ");
            s = s.Replace("&nbsp;", " ").Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">");
            s = s.Replace("|", " ");
            return Space.Replace(s, " ").Trim();
        }

        static string EndSentence(string s)
        {
            if (s.Length == 0) return s;
            char c = s[s.Length - 1];
            return ".!?:;\u2026".IndexOf(c) >= 0 ? (c == ':' || c == ';' ? s.Substring(0, s.Length - 1) + "." : s) : s + ".";
        }

        public static string Plain(string markdown)
        {
            string[] lines = (markdown ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            StringBuilder sb = new StringBuilder();
            StringBuilder para = new StringBuilder();
            bool inFence = false, inMath = false, saidCode = false, saidTable = false;
            Action flush = delegate
            {
                string t = para.ToString().Trim();
                para.Length = 0;
                if (t.Length == 0) return;
                sb.Append(EndSentence(t)).Append(' ');
            };
            foreach (string raw in lines)
            {
                string line = raw;
                if (Fence.IsMatch(line))
                {
                    if (!inFence)
                    {
                        flush();
                        string lang = line.Trim().TrimStart('`', '~').Trim().ToLowerInvariant();
                        if (lang != "chart" && !saidCode) { sb.Append("The code is in the chat. "); saidCode = true; }
                    }
                    inFence = !inFence;
                    continue;
                }
                if (inFence) continue;
                if (line.Trim() == "$$") { flush(); inMath = !inMath; continue; }
                if (inMath) continue;
                if (line.TrimStart().StartsWith("$$") && line.TrimEnd().EndsWith("$$") && line.Trim().Length > 4) { flush(); continue; }
                if (Sources.IsMatch(line)) break;
                string trimmed = line.Trim();
                if (trimmed.Length == 0) { flush(); continue; }
                if (trimmed.StartsWith("|"))
                {
                    flush();
                    if (!saidTable) { sb.Append("The table is in the chat. "); saidTable = true; }
                    continue;
                }
                if (Rule.IsMatch(trimmed)) { flush(); continue; }
                bool heading = Heading.IsMatch(line), bullet = Bullet.IsMatch(line);
                if (heading || bullet) flush();
                line = Heading.Replace(line, "");
                line = Bullet.Replace(line, "");
                line = Quote.Replace(line, "");
                string text = Inline(line);
                if (text.Length == 0) continue;
                if (para.Length > 0) para.Append(' ');
                para.Append(text);
                if (heading || bullet) flush();
            }
            flush();
            return Space.Replace(sb.ToString(), " ").Trim();
        }

        public static List<string> Chunks(string markdown)
        {
            string plain = Plain(markdown);
            List<string> parts = new List<string>();
            if (plain.Length == 0) return parts;
            string[] sentences = Sentence.Split(plain);
            StringBuilder cur = new StringBuilder();
            foreach (string s0 in sentences)
            {
                string s = s0.Trim();
                if (s.Length == 0) continue;
                int limit = parts.Count == 0 ? 160 : 420;
                if (cur.Length > 0 && cur.Length + s.Length + 1 > limit)
                {
                    parts.Add(cur.ToString());
                    cur.Length = 0;
                }
                while (s.Length > 600)
                {
                    int cut = s.LastIndexOf(", ", 500, StringComparison.Ordinal);
                    if (cut < 100) cut = s.LastIndexOf(' ', 500);
                    if (cut < 100) cut = 500;
                    if (cur.Length > 0) { parts.Add(cur.ToString()); cur.Length = 0; }
                    parts.Add(s.Substring(0, cut + 1).Trim());
                    s = s.Substring(cut + 1).Trim();
                }
                if (cur.Length > 0) cur.Append(' ');
                cur.Append(s);
            }
            if (cur.Length > 0) parts.Add(cur.ToString());
            return parts;
        }
    }

    sealed class PcmPlayer
    {
        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEHDR { public IntPtr lpData; public int dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public int dwFlags, dwLoops; public IntPtr lpNext, reserved; }

        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int device, ref WAVEFORMATEX fmt, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        static readonly int HdrSize = Marshal.SizeOf(typeof(WAVEHDR));
        static readonly int FlagsAt = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags");

        public static string Play(short[] pcm, int rate, int channels, Func<bool> live)
        {
            if (pcm == null || pcm.Length == 0) return null;
            WAVEFORMATEX f = new WAVEFORMATEX();
            f.wFormatTag = 1;
            f.nChannels = (short)channels;
            f.nSamplesPerSec = rate;
            f.wBitsPerSample = 16;
            f.nBlockAlign = (short)(channels * 2);
            f.nAvgBytesPerSec = rate * channels * 2;
            IntPtr h;
            int mm = waveOutOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0);
            if (mm != 0) return "Windows could not open the speakers (error " + mm + ").";
            IntPtr data = Marshal.AllocHGlobal(pcm.Length * 2), hdr = Marshal.AllocHGlobal(HdrSize);
            try
            {
                Marshal.Copy(pcm, 0, data, pcm.Length);
                WAVEHDR w = new WAVEHDR();
                w.lpData = data;
                w.dwBufferLength = pcm.Length * 2;
                Marshal.StructureToPtr(w, hdr, false);
                waveOutPrepareHeader(h, hdr, HdrSize);
                waveOutWrite(h, hdr, HdrSize);
                while ((Marshal.ReadInt32(hdr, FlagsAt) & 1) == 0)
                {
                    if (!live()) { waveOutReset(h); break; }
                    Thread.Sleep(30);
                }
                waveOutReset(h);
                waveOutUnprepareHeader(h, hdr, HdrSize);
            }
            finally
            {
                waveOutClose(h);
                Marshal.FreeHGlobal(hdr);
                Marshal.FreeHGlobal(data);
            }
            return null;
        }
    }

    static class WindowsVoice
    {
        static string[] names;

        static object Create()
        {
            Type t = Type.GetTypeFromProgID("SAPI.SpVoice");
            return t == null ? null : Activator.CreateInstance(t);
        }

        static object Call(object o, string name, params object[] args) { return o.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, o, args); }
        static object Get(object o, string name) { return o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null); }
        static void Set(object o, string name, object v) { o.GetType().InvokeMember(name, BindingFlags.SetProperty, null, o, new object[] { v }); }

        public static string[] Names()
        {
            if (names != null) return names;
            List<string> l = new List<string>();
            object v = null;
            try
            {
                v = Create();
                if (v != null)
                {
                    object list = Call(v, "GetVoices", "", "");
                    int n = (int)Get(list, "Count");
                    for (int i = 0; i < n; i++)
                    {
                        object token = Call(list, "Item", i);
                        string d = Call(token, "GetDescription", 0) as string;
                        if (!string.IsNullOrEmpty(d)) l.Add(d);
                    }
                }
            }
            catch { }
            finally { if (v != null) try { Marshal.ReleaseComObject(v); } catch { } }
            names = l.ToArray();
            return names;
        }

        public static string Speak(List<string> parts, string voice, Func<bool> live)
        {
            object v = null;
            try
            {
                v = Create();
                if (v == null) return "Windows has no speech voices on this PC.";
                if (!string.IsNullOrEmpty(voice))
                {
                    object list = Call(v, "GetVoices", "", "");
                    int n = (int)Get(list, "Count");
                    for (int i = 0; i < n; i++)
                    {
                        object token = Call(list, "Item", i);
                        if (string.Equals(Call(token, "GetDescription", 0) as string, voice, StringComparison.Ordinal)) { Set(v, "Voice", token); break; }
                    }
                }
                foreach (string p in parts)
                {
                    if (!live()) break;
                    Call(v, "Speak", p, 1);
                    while (!(bool)Call(v, "WaitUntilDone", 60))
                        if (!live()) { Call(v, "Speak", "", 3); return null; }
                }
                return null;
            }
            catch (Exception e) { return "The Windows voice failed: " + e.Message; }
            finally { if (v != null) try { Marshal.ReleaseComObject(v); } catch { } }
        }
    }

    static class ReadAloud
    {
        sealed class Clip
        {
            public short[] Pcm;
            public int Rate, Channels;
            public string Error;
        }

        static readonly object gate = new object();
        static int generation;
        static bool speaking;
        static string model = VoiceModels.Ids[0], voice = "", key = "";

        public static event Action Changed;
        public static event Action<string> Problem;

        public static bool Speaking { get { lock (gate) return speaking; } }

        public static void Configure(Settings s)
        {
            lock (gate)
            {
                model = string.IsNullOrEmpty(s.Speech) ? VoiceModels.Ids[0] : s.Speech;
                voice = s.SpeechVoice ?? "";
                key = s.KeyOpenRouter ?? "";
            }
        }

        public static void Stop()
        {
            bool was;
            lock (gate) { generation++; was = speaking; speaking = false; }
            if (was) Raise();
        }

        static void Raise()
        {
            Action h = Changed;
            if (h != null) try { h(); } catch { }
        }

        static void Fail(string msg)
        {
            Action<string> h = Problem;
            if (h != null && msg != null) try { h(msg); } catch { }
        }

        static bool Live(int gen) { lock (gate) return gen == generation; }

        public static void Speak(string markdown)
        {
            List<string> parts = SpeechText.Chunks(markdown);
            if (parts.Count == 0) return;
            int gen;
            string m, v, k;
            lock (gate) { gen = ++generation; speaking = true; m = model; v = voice; k = key; }
            Raise();
            Thread t = new Thread(delegate()
            {
                string err = null;
                try
                {
                    string plainKey = string.IsNullOrEmpty(k) ? "" : Secret.Unprotect(k);
                    bool cloud = m != VoiceModels.Windows && !Net.Offline && !string.IsNullOrEmpty(plainKey);
                    if (!cloud && m != VoiceModels.Windows)
                        Fail(Net.Offline ? "Offline mode is on, so replies are read with the Windows voice." : "Reading aloud with " + VoiceModels.Names[VoiceModels.IndexOf(m)] + " needs your OpenRouter key (Settings > Models), so the Windows voice reads this one.");
                    if (cloud) err = Cloud(gen, parts, m, VoiceModels.Voice(m, v), plainKey);
                    else err = WindowsVoice.Speak(parts, m == VoiceModels.Windows ? v : "", delegate { return Live(gen); });
                }
                catch (Exception e) { err = e.Message; }
                bool mine;
                lock (gate) { mine = gen == generation; if (mine) speaking = false; }
                if (mine)
                {
                    Raise();
                    Fail(err);
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        static string Cloud(int gen, List<string> parts, string m, string v, string k)
        {
            Queue<Clip> ready = new Queue<Clip>();
            object q = new object();
            bool done = false;
            Thread fetch = new Thread(delegate()
            {
                foreach (string p in parts)
                {
                    if (!Live(gen)) break;
                    Clip c = Fetch(p, m, v, k, gen);
                    lock (q)
                    {
                        while (ready.Count >= 2 && Live(gen)) Monitor.Wait(q, 200);
                        ready.Enqueue(c);
                        Monitor.PulseAll(q);
                    }
                    if (c.Error != null) break;
                }
                lock (q) { done = true; Monitor.PulseAll(q); }
            });
            fetch.IsBackground = true;
            fetch.Start();
            while (Live(gen))
            {
                Clip c = null;
                lock (q)
                {
                    while (ready.Count == 0 && !done && Live(gen)) Monitor.Wait(q, 200);
                    if (ready.Count > 0) { c = ready.Dequeue(); Monitor.PulseAll(q); }
                    else if (done) break;
                }
                if (c == null) continue;
                if (c.Error != null) return c.Error;
                string err = PcmPlayer.Play(c.Pcm, c.Rate, c.Channels, delegate { return Live(gen); });
                if (err != null) return err;
            }
            return null;
        }

        static Clip Fetch(string text, string m, string v, string k, int gen)
        {
            Clip c = new Clip();
            Dictionary<string, object> body = Json.O("model", m, "input", text, "response_format", VoiceModels.Format(m));
            if (!string.IsNullOrEmpty(v)) body["voice"] = v;
            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers["Authorization"] = "Bearer " + k;
            headers["Content-Type"] = "application/json";
            byte[] payload = new UTF8Encoding(false).GetBytes(Json.Write(body));
            HttpResult r = null;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (!Live(gen)) { c.Error = null; c.Pcm = new short[0]; return c; }
                r = Http.SendBytes(ModelCatalog.OpenRouterBase + "/audio/speech", "POST", headers, payload, 60000, null, 64L * 1024 * 1024, true);
                if (!LlmBackend.CreditHeldError(r.Status, (r.Error ?? "") + " " + (r.Text ?? ""))) break;
                LlmBackend.MarkCreditTight();
                Thread.Sleep(1500 + attempt * 1000);
            }
            if (r.Status != 200 || r.Bytes == null || r.Bytes.Length == 0)
            {
                c.Error = "Reading aloud failed: " + (r.Error ?? ("HTTP " + r.Status));
                return c;
            }
            string dir = Program.TempDir ?? Path.GetTempPath();
            string file = Path.Combine(dir, "speech-" + Guid.NewGuid().ToString("N") + "." + VoiceModels.Format(m));
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(file, r.Bytes);
                string err;
                c.Pcm = MediaFoundationReader.DecodePcm16(file, out c.Rate, out c.Channels, out err);
                if (c.Pcm == null) c.Error = "Reading aloud failed: " + err;
            }
            catch (Exception e) { c.Error = "Reading aloud failed: " + e.Message; }
            finally { try { File.Delete(file); } catch { } }
            return c;
        }
    }
}
