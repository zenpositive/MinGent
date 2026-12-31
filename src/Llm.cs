using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    class ToolSpec
    {
        public string Name, Description;
        public Dictionary<string, object> Schema;
        public ToolSpec(string name, string description, Dictionary<string, object> schema) { Name = name; Description = description; Schema = schema; }
    }

    class ToolCall
    {
        public string Id = "", Name = "", Arguments = "";
        public string Signature, Under;
        public int Item;
        public Dictionary<string, object> Implied;
        public bool Truncated, AutoRefused;
        Dictionary<string, object> parsed;
        bool parsedTried;

        public Dictionary<string, object> Args
        {
            get
            {
                if (!parsedTried)
                {
                    parsedTried = true;
                    parsed = Json.TryParse(string.IsNullOrEmpty(Arguments) ? "{}" : Arguments) as Dictionary<string, object>;
                    if (parsed == null && !Truncated) parsed = LlmText.RepairArgs(Arguments);
                }
                return parsed;
            }
        }

        public bool ArgsValid { get { return Args != null; } }

        public void SetArgs(Dictionary<string, object> a)
        {
            parsed = a;
            parsedTried = true;
            Arguments = Json.Write(a);
        }
    }

    class ImageData
    {
        public string MediaType = "image/png";
        public string Base64 = "";
        public ImageData(string mediaType, string base64) { MediaType = mediaType; Base64 = base64; }
        public string DataUrl { get { return "data:" + MediaType + ";base64," + Base64; } }
    }

    static class EffortLevels
    {
        public static string Nearest(string want, IList<string> options)
        {
            if (options == null || options.Count == 0 || string.IsNullOrEmpty(want)) return null;
            if (options.Contains(want)) return want;
            string[] order;
            switch (want)
            {
                case "none": case "off": order = new string[] { "none", "off", "minimal", "low" }; break;
                case "minimal": order = new string[] { "minimal", "low", "none", "off", "medium" }; break;
                case "low": order = new string[] { "low", "minimal", "medium", "on" }; break;
                case "high": order = new string[] { "high", "xhigh", "max", "medium", "on", "low" }; break;
                case "xhigh": order = new string[] { "xhigh", "max", "high", "medium", "on" }; break;
                case "max": order = new string[] { "max", "xhigh", "high", "medium", "on" }; break;
                default: order = new string[] { "medium", "on", "high", "low", "xhigh" }; break;
            }
            foreach (string v in order) if (options.Contains(v)) return v;
            return null;
        }

        public static string Name(string e)
        {
            switch (e ?? "")
            {
                case "none": case "off": return "Off";
                case "on": return "Thinking on";
                case "xhigh": return "Extra high";
                case "": return "";
            }
            return char.ToUpperInvariant(e[0]) + e.Substring(1);
        }
    }

    class Msg
    {
        public string Role = "user";
        public string Text = "";
        public List<ImageData> Images;
        public List<ToolCall> ToolCalls;
        public string ToolCallId, ToolName;
        public bool ToolError;
        public string Reasoning;
        public double Speed, FirstToken;
        public int Cached = -1;
        public bool SpeedGuess;
        public string RawProvider;
        public List<object> RawBlocks;
        public string Compact, Plan;
        public bool Hidden, SentBack;
        public bool Snapshot, Cut;
        public bool NoThinking;
        public bool PlanApproved, Settled;
        public int Turn;
        public long Id;
        static long nextId;

        public Msg() { Id = System.Threading.Interlocked.Increment(ref nextId); }
        public Msg(string role, string text) : this() { Role = role; Text = text ?? ""; }

        public static Msg ToolResult(ToolCall call, string text, bool error, List<ImageData> images)
        {
            Msg m = new Msg("tool", text);
            m.ToolCallId = call.Id;
            m.ToolName = call.Name;
            m.ToolError = error;
            m.Images = images;
            return m;
        }

        public int ApproxChars
        {
            get
            {
                int n = (Text ?? "").Length + (Plan ?? "").Length + (Reasoning != null ? Reasoning.Length / 4 : 0) + 16;
                if (ToolCalls != null) foreach (ToolCall c in ToolCalls) n += c.Name.Length + (c.Arguments ?? "").Length + 24;
                if (Images != null) n += Images.Count * 3000;
                return n;
            }
        }
    }

    class LlmRequest
    {
        public bool Main;
        public string System = "";
        public List<Msg> Messages = new List<Msg>();
        public List<ToolSpec> Tools = new List<ToolSpec>();
        public int MaxTokens = 8192;
        public string Session;
        public string Effort;
        public bool ShowThinking = true, NoCalls, Spare;
    }

    class LlmResult
    {
        public string Text = "", Reasoning = "", Plan;
        public List<ToolCall> ToolCalls = new List<ToolCall>();
        public List<object> RawBlocks;
        public string RawProvider;
        public string Stop = "";
        public string Error;
        public int Status;
        public bool ConnectFailed, Unauthorized, Retryable, ContextOverflow, Cancelled, Interrupted, SawEnd, EngineGone, ParseFailure, UsedWeb, NoCredit, Filtered, CreditHeld, Walled;
        public DateTime Again;
        public int InputTokens, OutputTokens, HiddenReasoningTokens;
        public int CachedTokens = -1;
        public string ServedBy, ServedNote, ServedFor;
        public bool Truncated { get { return Stop == "length"; } }
        public bool Looped;

        public Msg ToMessage()
        {
            Msg m = new Msg("assistant", Text);
            m.Reasoning = Reasoning.Length > 0 ? Reasoning : null;
            m.ToolCalls = ToolCalls.Count > 0 ? new List<ToolCall>(ToolCalls) : null;
            m.RawProvider = RawProvider;
            m.RawBlocks = RawBlocks;
            m.Plan = Plan;
            return m;
        }
    }

    interface IStreamSink
    {
        void OnText(string delta);
        void OnReasoning(string delta);
        void OnToolProgress(string name, int argChars, string head);
        void OnPromptProgress(int processed, int total, int cached);
        void OnStatus(string text);
    }

    static class Quirks
    {
        public const int HeadChars = 400;
        public static string Head(StringBuilder sb)
        {
            if (sb == null) return "";
            return sb.Length <= HeadChars ? sb.ToString() : sb.ToString(0, HeadChars);
        }

        static readonly Dictionary<string, object> map = new Dictionary<string, object>();
        public static bool Has(string key) { lock (map) return map.ContainsKey(key); }
        public static void Flag(string key, bool on) { lock (map) { if (on) map[key] = true; else map.Remove(key); } }
        public static T Get<T>(string key) where T : class { lock (map) { object o; return map.TryGetValue(key, out o) ? o as T : null; } }
        public static void Put(string key, object v) { lock (map) { if (v == null) map.Remove(key); else map[key] = v; } }
    }

    abstract class LlmBackend
    {
        public string Model = "";
        public string Provider = "";
        public abstract LlmResult Stream(LlmRequest req, IStreamSink sink, CancelToken ct);
        public virtual void KeepWarm() { }

        internal static int SilentMs = 180000, HeadMs = 300000;
        static readonly List<Action> open = new List<Action>();

        int Quiet { get { return Provider == "openrouter" || Provider == "anthropic" ? SilentMs : Provider == "openai" || Provider == "gemini" ? 600000 : 0; } }

        public static void Rejoin()
        {
            Action[] all;
            lock (open) all = open.ToArray();
            foreach (Action a in all) a();
        }

        static long tightUntil;

        public static bool CreditTight { get { return DateTime.UtcNow.Ticks < System.Threading.Interlocked.Read(ref tightUntil); } }

        public static void MarkCreditTight() { System.Threading.Interlocked.Exchange(ref tightUntil, DateTime.UtcNow.AddMinutes(30).Ticks); }

        public static bool CreditHeldError(int status, string error)
        {
            if (status != 402 || error == null) return false;
            string l = error.ToLowerInvariant();
            return l.Contains("in-flight") || l.Contains("inflight") || l.Contains("in flight");
        }

        protected static bool Wait(CancelToken ct, int ms)
        {
            if (ct != null) return ct.Sleep(ms);
            System.Threading.Thread.Sleep(ms);
            return true;
        }

        static readonly Regex Passing = new Regex(@"stream (?:ended|error|closed|was|reset)|terminal (?:response )?event|upstream|timed? ?out|(?:internal|server) (?:server )?error|provider returned error|unavailable|connection (?:reset|closed|error|lost)|bad gateway|econnreset", RegexOptions.CultureInvariant);

        protected static void Classify(LlmResult r)
        {
            if (r.Error == null) return;
            string low = r.Error.ToLowerInvariant();
            if (r.Status == 401 || r.Status == 403 || low.Contains("invalid api key") || low.Contains("invalid x-api-key") || low.Contains("incorrect api key") || low.Contains("unauthorized") ||
                low.Contains("api key not valid") || low.Contains("api_key_invalid"))
                r.Unauthorized = true;
            if (r.Status == 429 || r.Status == 500 || r.Status == 502 || r.Status == 503 || r.Status == 504 || r.Status == 529 ||
                low.Contains("overloaded") || low.Contains("rate limit") || low.Contains("temporarily") || low.Contains("try again"))
                r.Retryable = true;
            else if ((r.Status == 0 || r.Status == 200 || r.Status > 504) && Passing.IsMatch(low)) r.Retryable = r.Interrupted = true;
            if (low.Contains("content exists risk") || low.Contains("content management policy") || low.Contains("data_inspection_failed") || low.Contains("inappropriate content") || low.Contains("considered high risk"))
            {
                r.Filtered = true;
                r.Retryable = false;
            }
            if (r.Status == 402 || low.Contains("insufficient balance") || low.Contains("credit balance is too low") || low.Contains("insufficient credits"))
            {
                r.NoCredit = true;
                r.Retryable = false;
            }
            if (CreditHeldError(r.Status, r.Error))
            {
                r.NoCredit = false;
                r.Retryable = true;
                r.CreditHeld = true;
                MarkCreditTight();
            }
            if (low.Contains("context") && (low.Contains("length") || low.Contains("window") || low.Contains("exceed") || low.Contains("too long") || low.Contains("overflow") || low.Contains("maximum")))
                r.ContextOverflow = true;
            if (low.Contains("prompt is too long") || low.Contains("n_ctx") || low.Contains("too many tokens")) r.ContextOverflow = true;
            if ((r.Status == 200 || r.Status >= 500) && ((low.Contains("does not match the expected") && low.Contains("format")) || low.Contains("failed to parse input at pos")))
            {
                if (!r.Retryable) r.ParseFailure = true;
                r.Retryable = true;
            }
        }

        protected static string HeaderOr(HttpWebResponse resp, string name)
        {
            try { return resp.Headers[name]; } catch { return null; }
        }

        protected LlmResult PostStream(string url, Dictionary<string, string> headers, string body, int timeoutMs, CancelToken ct, Action<string, string, LlmResult> onEvent)
        {
            LlmResult r = new LlmResult();
            HttpWebRequest req = null;
            Action abort = null, slept = null;
            bool woke = false;
            int quiet = Quiet;
            try
            {
                Dictionary<string, string> h = new Dictionary<string, string>(headers);
                h["Content-Type"] = "application/json";
                h["Accept"] = "text/event-stream";
                req = Http.Create(url, "POST", timeoutMs, h);
                if (quiet > 0)
                {
                    req.Timeout = Math.Min(timeoutMs, Math.Max(quiet, HeadMs));
                    req.ReadWriteTimeout = Math.Min(timeoutMs, quiet);
                }
                req.AllowReadStreamBuffering = false;
                req.AutomaticDecompression = DecompressionMethods.None;
                HttpWebRequest captured = req;
                abort = delegate { try { captured.Abort(); } catch { } };
                ct.Register(abort);
                if (quiet > 0) { slept = delegate { woke = true; abort(); }; lock (open) open.Add(slept); }
                if (ct.IsCancelled) { r.Cancelled = true; r.Stop = "cancelled"; return r; }
                byte[] b = Encoding.UTF8.GetBytes(body);
                req.ContentLength = b.Length;
                using (Stream s = req.GetRequestStream()) s.Write(b, 0, b.Length);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    r.Status = (int)resp.StatusCode;
                    string ctype = resp.ContentType ?? "";
                    using (Stream s = resp.GetResponseStream())
                    {
                        if (ctype.IndexOf("event-stream", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            string whole = Http.ReadText(s, 32 * 1024 * 1024, null);
                            if (whole.TrimStart().StartsWith("<", StringComparison.Ordinal))
                            {
                                r.Walled = r.ConnectFailed = quiet > 0;
                                r.Error = quiet > 0 ? "a web page came back instead of an answer" : "The server answered with a web page, so this is probably not the address of its API. Check it in Settings > Models.";
                            }
                            else onEvent("__whole__", whole, r);
                            r.SawEnd = true;
                        }
                        else
                        {
                            SseReader sse = new SseReader(s);
                            string ev, data;
                            while (sse.Next(out ev, out data))
                            {
                                if (ct.IsCancelled) { r.Cancelled = true; break; }
                                if (data == "[DONE]") { r.SawEnd = true; break; }
                                onEvent(ev, data, r);
                                if (r.Error != null || r.Stop == "__end__") break;
                            }
                        }
                    }
                }
            }
            catch (OfflineException off)
            {
                r.Error = off.Message;
            }
            catch (WebException wex)
            {
                if (ct.IsCancelled) r.Cancelled = true;
                else
                {
                    HttpResult hr = new HttpResult();
                    Http.ReadError(hr, wex);
                    r.Status = hr.Status;
                    r.Error = hr.Error;
                    r.Again = Http.Again(hr);
                    r.ConnectFailed = hr.ConnectFailed && r.Text.Length == 0;
                    r.Walled = quiet > 0 && (hr.Status == 511 || hr.Status == 0 && (wex.Status == WebExceptionStatus.TrustFailure || wex.Status == WebExceptionStatus.SecureChannelFailure));
                    if (r.Walled) r.ConnectFailed = true;
                    if (hr.Status == 0 && !hr.ConnectFailed && !r.Walled) r.Retryable = r.Interrupted = true;
                }
            }
            catch (IOException ex)
            {
                if (ct.IsCancelled) r.Cancelled = true;
                else { r.Error = "The connection was interrupted: " + ex.Message; r.Retryable = r.Interrupted = true; }
            }
            catch (Exception ex)
            {
                if (ct.IsCancelled) r.Cancelled = true;
                else r.Error = ex.Message;
            }
            finally
            {
                if (abort != null) ct.Unregister(abort);
                if (slept != null) lock (open) open.Remove(slept);
            }
            if (woke && !ct.IsCancelled)
            {
                r.Cancelled = r.ConnectFailed = r.Walled = false;
                r.Error = "This PC was asleep, so the connection was lost.";
                r.Retryable = r.Interrupted = true;
            }
            if (r.Cancelled) { r.Stop = "cancelled"; r.Error = null; }
            if (r.Stop == "__end__") r.Stop = "";
            Classify(r);
            return r;
        }
    }

    static class LlmText
    {
        public static Dictionary<string, object> RepairArgs(string s)
        {
            if (string.IsNullOrEmpty(s)) return new Dictionary<string, object>();
            string t = s.Trim();
            if (t.StartsWith("```"))
            {
                int nl = t.IndexOf('\n');
                if (nl > 0) t = t.Substring(nl + 1);
                if (t.EndsWith("```")) t = t.Substring(0, t.Length - 3);
                t = t.Trim();
            }
            object o = Json.TryParse(t);
            if (o is Dictionary<string, object>) return (Dictionary<string, object>)o;
            string inner = o as string;
            if (inner != null)
            {
                o = Json.TryParse(inner);
                if (o is Dictionary<string, object>) return (Dictionary<string, object>)o;
            }
            int a = t.IndexOf('{'), b = t.LastIndexOf('}');
            if (a >= 0 && b > a)
            {
                o = Json.TryParse(t.Substring(a, b - a + 1));
                if (o is Dictionary<string, object>) return (Dictionary<string, object>)o;
            }
            if (a >= 0)
            {
                string fixedUp = t.Substring(a);
                int depth = 0; bool inStr = false, esc = false;
                foreach (char c in fixedUp)
                {
                    if (esc) { esc = false; continue; }
                    if (c == '\\') { esc = true; continue; }
                    if (c == '"') inStr = !inStr;
                    else if (!inStr && c == '{') depth++;
                    else if (!inStr && c == '}') depth--;
                }
                if (inStr) fixedUp += "\"";
                while (depth-- > 0) fixedUp += "}";
                o = Json.TryParse(fixedUp);
                if (o is Dictionary<string, object>) return (Dictionary<string, object>)o;
            }
            return null;
        }

        static readonly Regex HermesCall = new Regex(@"<tool_call>\s*(.*?)\s*</tool_call>", RegexOptions.Singleline);
        static readonly Regex LmsCall = new Regex(@"\[TOOL_REQUEST\]\s*(.*?)\s*\[END_TOOL_REQUEST\]", RegexOptions.Singleline);
        static readonly Regex XmlFunc = new Regex(@"<function=([\w\-\.]+)>\s*(.*?)\s*</function>", RegexOptions.Singleline);
        static readonly Regex XmlParam = new Regex(@"<parameter=([\w\-\.]+)>\r?\n?(.*?)\r?\n?</parameter>", RegexOptions.Singleline);
        static readonly Regex FencedJson = new Regex(@"```(?:json|tool_call|tool)?\s*\n(\{.*?\})\s*\n```", RegexOptions.Singleline);

        public static List<ToolCall> ExtractTextToolCalls(ref string text, ICollection<string> known)
        {
            List<ToolCall> calls = new List<ToolCall>();
            if (string.IsNullOrEmpty(text) || known == null || known.Count == 0) return calls;
            string t = text;
            bool found = false;
            foreach (Regex rx in new Regex[] { HermesCall, LmsCall })
            {
                foreach (Match m in rx.Matches(t))
                {
                    ToolCall c = FromJsonOrXml(m.Groups[1].Value, known);
                    if (c != null) { calls.Add(c); found = true; }
                }
                if (found) { t = rx.Replace(t, ""); break; }
            }
            if (!found)
            {
                foreach (Match m in XmlFunc.Matches(t))
                {
                    ToolCall c = FromXml(m.Groups[1].Value, m.Groups[2].Value, known);
                    if (c != null) { calls.Add(c); found = true; }
                }
                if (found) t = XmlFunc.Replace(t, "").Replace("<tool_call>", "").Replace("</tool_call>", "");
            }
            if (!found)
            {
                MatchCollection ms = FencedJson.Matches(t);
                if (ms.Count > 0)
                {
                    string rest = FencedJson.Replace(t, "").Trim();
                    if (rest.Length < 400)
                    {
                        foreach (Match m in ms)
                        {
                            ToolCall c = FromJsonOrXml(m.Groups[1].Value, known);
                            if (c != null) { calls.Add(c); found = true; }
                        }
                        if (found) t = rest;
                    }
                }
            }
            if (!found)
            {
                string tr = t.Trim();
                if (tr.StartsWith("{") && tr.EndsWith("}") && tr.Length < 200000)
                {
                    ToolCall c = FromJsonOrXml(tr, known);
                    if (c != null) { calls.Add(c); found = true; t = ""; }
                }
            }
            if (found)
            {
                for (int i = 0; i < calls.Count; i++) calls[i].Id = "call_t" + DateTime.UtcNow.Ticks.ToString("x") + i;
                text = t.Trim();
            }
            return calls;
        }

        static ToolCall FromJsonOrXml(string body, ICollection<string> known)
        {
            string b = body.Trim();
            Match xm = XmlFunc.Match(b);
            if (xm.Success) return FromXml(xm.Groups[1].Value, xm.Groups[2].Value, known);
            Dictionary<string, object> d = RepairArgs(b);
            if (d == null) return null;
            string name = Json.Str(d, "name") ?? Json.Str(d, "function", "name") ?? Json.Str(d, "tool") ?? Json.Str(d, "tool_name");
            if (name == null || !known.Contains(name)) return null;
            object args = Json.Get(d, "arguments") ?? Json.Get(d, "parameters") ?? Json.Get(d, "args") ?? Json.Get(d, "input") ?? Json.Get(d, "function", "arguments");
            ToolCall c = new ToolCall();
            c.Name = name;
            if (args is string) c.Arguments = (string)args;
            else c.Arguments = Json.Write(args ?? new Dictionary<string, object>());
            return c;
        }

        static ToolCall FromXml(string name, string body, ICollection<string> known)
        {
            if (!known.Contains(name)) return null;
            Dictionary<string, object> d = new Dictionary<string, object>();
            foreach (Match p in XmlParam.Matches(body))
            {
                string v = p.Groups[2].Value;
                object parsed = null;
                string tv = v.Trim();
                if (tv == "true") parsed = true;
                else if (tv == "false") parsed = false;
                else if (tv.Length > 0 && (char.IsDigit(tv[0]) || tv[0] == '-') && Regex.IsMatch(tv, @"^-?\d+(\.\d+)?$"))
                    parsed = double.Parse(tv, CultureInfo.InvariantCulture);
                else if ((tv.StartsWith("[") && tv.EndsWith("]")) || (tv.StartsWith("{") && tv.EndsWith("}"))) parsed = Json.TryParse(tv);
                d[p.Groups[1].Value] = parsed ?? (object)v;
            }
            ToolCall c = new ToolCall();
            c.Name = name;
            c.Arguments = Json.Write(d);
            return c;
        }
    }

    class ThinkSplitter
    {
        readonly StringBuilder pending = new StringBuilder();
        bool inThink, sawAny;
        public string Open = "<think>", Close = "</think>";
        public readonly StringBuilder Visible = new StringBuilder();
        public readonly StringBuilder Thought = new StringBuilder();
        readonly IStreamSink sink;

        public ThinkSplitter(IStreamSink sink) { this.sink = sink; }

        public void Feed(string piece)
        {
            pending.Append(piece);
            Pump(false);
        }

        public void Finish() { Pump(true); }

        void Pump(bool final)
        {
            while (pending.Length > 0)
            {
                string p = pending.ToString();
                string tag = inThink ? Close : Open;
                int at = p.IndexOf(tag, StringComparison.Ordinal);
                if (!inThink && !sawAny)
                {
                    int close = p.IndexOf(Close, StringComparison.Ordinal);
                    if (close >= 0 && (at < 0 || close < at))
                    {
                        Emit(p.Substring(0, close), true);
                        pending.Remove(0, close + Close.Length);
                        sawAny = true;
                        continue;
                    }
                }
                if (at >= 0)
                {
                    Emit(p.Substring(0, at), inThink);
                    pending.Remove(0, at + tag.Length);
                    inThink = !inThink;
                    sawAny = true;
                    continue;
                }
                int keep = final ? 0 : PartialSuffix(p, tag);
                if (!inThink && !sawAny && !final) keep = Math.Max(keep, PartialSuffix(p, Close));
                if (!sawAny && !inThink && !final && p.Length < 12 && Open.StartsWith(p.TrimStart(), StringComparison.Ordinal)) keep = p.Length;
                int emit = p.Length - keep;
                if (emit <= 0) break;
                Emit(p.Substring(0, emit), inThink);
                pending.Remove(0, emit);
            }
        }

        static int PartialSuffix(string s, string tag)
        {
            for (int k = Math.Min(tag.Length - 1, s.Length); k > 0; k--)
                if (string.CompareOrdinal(s, s.Length - k, tag, 0, k) == 0) return k;
            return 0;
        }

        public bool DropThought;

        void Emit(string s, bool thought)
        {
            if (s.Length == 0) return;
            if (thought) { if (DropThought) return; Thought.Append(s); if (sink != null) sink.OnReasoning(s); }
            else { Visible.Append(s); if (sink != null) sink.OnText(s); }
        }
    }

    class OpenAiChatBackend : LlmBackend
    {
        public string BaseUrl = "", ApiKey = "";
        public bool OfficialOpenAi;
        public bool Gemini, GeminiBudget;
        public bool OpenRouter, Quietly;
        public List<string> Others, Spare;
        bool routed;
        int affordable;
        public const string SkipSignature = "skip_thought_signature_validator";
        public bool SendUsage = true;
        public bool PromptProgress;
        public bool BudgetThinking;
        public int BudgetContext;

        public static int ThinkingBudget(string level, int context)
        {
            int b = level == "low" ? 1024 : level == "medium" ? 4096 : level == "high" ? 16384 : 0;
            if (b > 0 && context > 0) b = Math.Max(512, Math.Min(b, context / 4));
            return b;
        }
        public string LmStudioReasoning;
        public Dictionary<string, object> Sampling;
        public int TimeoutMs = 30 * 60 * 1000;
        public bool SupportsVision = true;
        public Func<string> Gate;
        static readonly Dictionary<string, List<string>> acceptedEffort = new Dictionary<string, List<string>>();

        string Key { get { return BaseUrl + "|" + Model; } }

        static readonly Dictionary<string, List<string>> learnedByModel = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        public static List<string> Learned(string model)
        {
            List<string> l;
            lock (learnedByModel) return learnedByModel.TryGetValue(model ?? "", out l) && l != null ? new List<string>(l) : null;
        }

        public override LlmResult Stream(LlmRequest req, IStreamSink sink, CancelToken ct)
        {
            bool tryWithoutExtras = false, triedNoTools = false;
            LlmResult r = null;
            string effort = MapEffort(req.Effort);
            int held = OpenRouter && CreditTight && req.MaxTokens > 16000 ? 16000 : 0;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                string gone = Gate != null ? Gate() : null;
                if (gone != null)
                {
                    LlmResult g = new LlmResult();
                    g.Error = gone;
                    g.EngineGone = true;
                    return g;
                }
                bool usage = SendUsage && !Quirks.Has("chat|nousage|" + BaseUrl) && !tryWithoutExtras;
                string eff = tryWithoutExtras ? null : effort;
                string body = BuildBody(req, eff, usage, triedNoTools, !tryWithoutExtras && !OfficialOpenAi, held);
                r = StreamOnce(body, req, sink, ct);
                if (r.Error == null || r.Cancelled || r.Text.Length > 0 || r.ToolCalls.Count > 0 || r.ContextOverflow) break;
                if (routed && (r.Status == 400 || r.Status == 404) && Regex.IsMatch(r.Error, "provider|endpoint", RegexOptions.IgnoreCase) && Hosts.Stop(Model)) continue;
                string low = r.Error.ToLowerInvariant();
                if (OpenRouter && r.Status == 402)
                {
                    int can = Affordable(r.Error);
                    if (can >= 1024 && (affordable == 0 || can < affordable) && can < req.MaxTokens) { affordable = can; continue; }
                    if (r.CreditHeld && attempt < 3)
                    {
                        int cur = req.MaxTokens;
                        if (affordable > 0) cur = Math.Min(cur, affordable);
                        if (held > 0) cur = Math.Min(cur, held);
                        if (cur > 8192) held = Math.Max(8192, cur / 2);
                        if (!Wait(ct, 1500 * (attempt + 1))) break;
                        continue;
                    }
                    break;
                }
                if (r.NoCredit || r.Filtered) break;
                if (low.Contains("tool call arguments") && !Quirks.Has(ObjArgsKey) && HasBadArgs(req)) { Quirks.Flag(ObjArgsKey, true); continue; }
                if (low.Contains("roles must alternate") && !Quirks.Has(AlternateKey) && UserAfterTool(req)) { Quirks.Flag(AlternateKey, true); continue; }
                bool effortProblem = eff != null && (low.Contains("reasoning") || low.Contains("effort") || low.Contains("think"));
                bool badRequest = r.Status == 400 || r.Status == 422;
                if (!badRequest && !(effortProblem && (r.Status == 200 || r.Status >= 500))) break;
                bool retry = false;
                if (effortProblem)
                {
                    List<string> acc = AcceptedFrom(r.Error) ?? new List<string>();
                    acc.Remove(eff);
                    lock (acceptedEffort) acceptedEffort[Key] = acc;
                    lock (learnedByModel) learnedByModel[Model ?? ""] = acc;
                    effort = MapEffort(req.Effort);
                    retry = true;
                }
                if (usage && (low.Contains("stream_options") || low.Contains("include_usage"))) { Quirks.Flag("chat|nousage|" + BaseUrl, true); retry = true; }
                if (OpenRouter && ClaudeModel && !Quirks.Has(NoCacheKey) && low.Contains("cache")) { Quirks.Flag(NoCacheKey, true); retry = true; }
                if (!retry && !triedNoTools && req.Tools.Count > 0 && (low.Contains("tool") || low.Contains("function")) && !low.Contains("context"))
                {
                    triedNoTools = true;
                    retry = true;
                }
                if (!retry && !tryWithoutExtras) { tryWithoutExtras = true; retry = true; }
                if (!retry) break;
            }
            return r;
        }

        string ObjArgsKey { get { return "chat|objargs|" + Key; } }

        string NoCacheKey { get { return "chat|nocache|" + Key; } }

        bool ClaudeModel { get { string m = Model ?? ""; return m.StartsWith("anthropic/", StringComparison.OrdinalIgnoreCase) || m.IndexOf("claude", StringComparison.OrdinalIgnoreCase) >= 0; } }

        static bool BadArgs(string a) { return !(Json.TryParse(string.IsNullOrEmpty(a) ? "{}" : a) is Dictionary<string, object>); }

        string AlternateKey { get { return "chat|alternate|" + Key; } }

        bool UserAfterTool(LlmRequest req)
        {
            for (int i = 1; i < req.Messages.Count; i++) if (req.Messages[i].Role == "user" && req.Messages[i - 1].Role == "tool") return true;
            if (SupportsVision) foreach (Msg m in req.Messages) if (m.Role == "tool" && m.Images != null && m.Images.Count > 0) return true;
            return false;
        }

        static bool HasBadArgs(LlmRequest req)
        {
            foreach (Msg m in req.Messages)
                if (m.Role == "assistant" && m.ToolCalls != null)
                    foreach (ToolCall c in m.ToolCalls) if (BadArgs(c.Arguments)) return true;
            return false;
        }

        string MapEffort(string want)
        {
            if (string.IsNullOrEmpty(want)) return null;
            string w = want == "off" ? "none" : want == "on" ? "medium" : want;
            List<string> acc;
            lock (acceptedEffort) acceptedEffort.TryGetValue(Key, out acc);
            if (LmStudioReasoning != null && acc == null)
            {
                List<string> opts = new List<string>(LmStudioReasoning.Split(','));
                bool graded = false;
                foreach (string o in opts) if (o != "on" && o != "off") graded = true;
                if (!graded) return w == "none" ? "none" : "medium";
            }
            if (acc == null) return w;
            return EffortLevels.Nearest(w, acc);
        }

        public static int Affordable(string error)
        {
            Match m = Regex.Match(error ?? "", @"can only afford\s+(\d{1,9})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            int n;
            return m.Success && int.TryParse(m.Groups[1].Value, out n) ? n : 0;
        }

        public static List<string> AcceptedFrom(string error)
        {
            Match lead = Regex.Match(error, "\\b(supported|allowed|valid|expected|one of|must be|possible|accepted)\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (lead.Success) error = error.Substring(lead.Index);
            List<string> found = new List<string>();
            foreach (string v in new string[] { "none", "minimal", "low", "medium", "high", "xhigh", "max" })
                if (Regex.IsMatch(error, "(?<![A-Za-z0-9_-])" + v + "(?![A-Za-z0-9_-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) found.Add(v);
            return found.Count >= 1 ? found : null;
        }

        string BuildBody(LlmRequest req, string effort, bool usage, bool noTools, bool reasoningBack, int held)
        {
            noTools = noTools || req.Tools.Count == 0;
            List<object> msgs = new List<object>();
            int lastUser = -1;
            for (int i = req.Messages.Count - 1; i >= 0; i--) if (req.Messages[i].Role == "user" && !req.Messages[i].Hidden) { lastUser = i; break; }
            if (!string.IsNullOrEmpty(req.System))
                msgs.Add(Json.O("role", OfficialOpenAi ? "developer" : "system", "content", req.System));
            List<ImageData> pendingImages = new List<ImageData>();
            bool objArgs = Quirks.Has(ObjArgsKey), alternate = Quirks.Has(AlternateKey);
            for (int i = 0; i < req.Messages.Count; i++)
            {
                Msg m = req.Messages[i];
                if (m.Role == "tool")
                {
                    if (noTools)
                    {
                        msgs.Add(Json.O("role", "user", "content", "Result of " + m.ToolName + ":\n" + m.Text));
                        continue;
                    }
                    msgs.Add(Json.O("role", "tool", "tool_call_id", m.ToolCallId ?? "", "content", m.Text ?? ""));
                    if (m.Images != null) pendingImages.AddRange(m.Images);
                    bool nextIsTool = i + 1 < req.Messages.Count && req.Messages[i + 1].Role == "tool";
                    if (!nextIsTool && pendingImages.Count > 0)
                    {
                        if (SupportsVision)
                        {
                            if (alternate) msgs.Add(Json.O("role", "assistant", "content", "(no reply)"));
                            msgs.Add(UserMsg("(Images returned by the tools above.)", pendingImages));
                        }
                        pendingImages = new List<ImageData>();
                    }
                    continue;
                }
                if (m.Role == "assistant")
                {
                    Dictionary<string, object> a = Json.O("role", "assistant", "content", m.Text ?? "");
                    if (Gemini && string.IsNullOrEmpty(m.Text) && m.ToolCalls != null && m.ToolCalls.Count > 0 && !noTools) a["content"] = null;
                    if (OpenRouter)
                    {
                        if (reasoningBack && !noTools && i > lastUser && m.ToolCalls != null && m.ToolCalls.Count > 0 && m.RawBlocks != null && m.RawProvider == RawTag) a["reasoning_details"] = m.RawBlocks;
                    }
                    else if (reasoningBack && !Gemini && !noTools && i > lastUser && !string.IsNullOrEmpty(m.Reasoning) && m.ToolCalls != null && m.ToolCalls.Count > 0) a["reasoning_content"] = m.Reasoning;
                    if (m.ToolCalls != null && m.ToolCalls.Count > 0)
                    {
                        if (noTools)
                        {
                            StringBuilder sb = new StringBuilder(m.Text ?? "");
                            foreach (ToolCall c in m.ToolCalls) sb.Append("\n[called ").Append(c.Name).Append(' ').Append(c.Arguments).Append(']');
                            a["content"] = sb.ToString();
                        }
                        else
                        {
                            List<object> calls = new List<object>();
                            bool signed = false;
                            foreach (ToolCall c in m.ToolCalls) if (!string.IsNullOrEmpty(c.Signature)) signed = true;
                            foreach (ToolCall c in m.ToolCalls)
                            {
                                string args = string.IsNullOrEmpty(c.Arguments) ? "{}" : c.Arguments;
                                if (objArgs && BadArgs(args)) args = c.Args != null ? Json.Write(c.Args) : "{}";
                                Dictionary<string, object> call = Json.O("id", c.Id, "type", "function", "function", Json.O("name", c.Name, "arguments", args));
                                if (Gemini)
                                {
                                    string sig = !string.IsNullOrEmpty(c.Signature) ? c.Signature : signed ? null : SkipSignature;
                                    if (sig != null) call["extra_content"] = Json.O("google", Json.O("thought_signature", sig));
                                }
                                calls.Add(call);
                            }
                            a["tool_calls"] = calls;
                        }
                    }
                    msgs.Add(a);
                    continue;
                }
                Dictionary<string, object> um = UserMsg(m.Text, SupportsVision ? m.Images : null);
                Dictionary<string, object> prevMsg = msgs.Count > 0 ? msgs[msgs.Count - 1] as Dictionary<string, object> : null;
                if (alternate && prevMsg != null && Json.Str(prevMsg, "role") == "tool") { prevMsg = Json.O("role", "assistant", "content", "(no reply)"); msgs.Add(prevMsg); }
                if (prevMsg != null && Json.Str(prevMsg, "role") == "user")
                {
                    object pc = prevMsg["content"], nc = um["content"];
                    if (pc is string && nc is string) prevMsg["content"] = (string)pc + "\n\n" + (string)nc;
                    else
                    {
                        List<object> parts = new List<object>();
                        foreach (object c in new object[] { pc, nc })
                        {
                            if (c is string) parts.Add(Json.O("type", "text", "text", (string)c));
                            else if (c is List<object>) parts.AddRange((List<object>)c);
                        }
                        prevMsg["content"] = parts;
                    }
                    continue;
                }
                msgs.Add(um);
            }
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["model"] = Model;
            body["messages"] = msgs;
            body["stream"] = true;
            if (OpenRouter && !string.IsNullOrEmpty(req.Session)) body["session_id"] = req.Session;
            routed = false;
            if (Others != null)
            {
                List<object> any = new List<object> { Model };
                foreach (string o in Stand(req)) any.Add(o);
                if (any.Count > 1) body["models"] = any;
                if (Quietly) body["provider"] = Json.O("data_collection", "deny");
            }
            else if (OpenRouter && !ClaudeModel)
            {
                Dictionary<string, object> to = Hosts.Route(Model, req.Session);
                if (to != null) { body["provider"] = to; routed = true; }
            }
            if (req.Tools.Count > 0 && !noTools)
            {
                List<object> tools = new List<object>();
                foreach (ToolSpec t in req.Tools)
                    tools.Add(Json.O("type", "function", "function", Json.O("name", t.Name, "description", t.Description, "parameters", t.Schema)));
                body["tools"] = tools;
                body["tool_choice"] = req.NoCalls ? "none" : "auto";
            }
            if (OfficialOpenAi) body["max_completion_tokens"] = req.MaxTokens;
            else if (req.MaxTokens > 0)
            {
                int max = affordable > 0 ? Math.Min(req.MaxTokens, affordable) : req.MaxTokens;
                body["max_tokens"] = held > 0 ? Math.Min(max, held) : max;
            }
            if (BudgetThinking)
            {
                if (req.Effort == "off") body["reasoning_effort"] = "none";
                else
                {
                    int budget = ThinkingBudget(req.Effort, BudgetContext);
                    if (budget > 0)
                    {
                        body["reasoning_budget_tokens"] = budget;
                        body["reasoning_budget_message"] = "\n\nI have thought enough. Now I will act on what I have worked out so far.\n";
                    }
                }
            }
            else if (OpenRouter)
            {
                if (effort != null) body["reasoning"] = Json.O("effort", effort);
            }
            if (OpenRouter && reasoningBack && ClaudeModel && !Quirks.Has(NoCacheKey)) body["cache_control"] = Json.O("type", "ephemeral");
            else if (Gemini && effort != null && effort != "none" && req.ShowThinking && reasoningBack)
            {
                Dictionary<string, object> cfg = new Dictionary<string, object>();
                if (GeminiBudget) cfg["thinking_budget"] = effort == "minimal" ? 512 : effort == "low" ? 1024 : effort == "medium" ? 8192 : 24576;
                else cfg["thinking_level"] = effort == "xhigh" || effort == "max" ? "high" : effort;
                cfg["include_thoughts"] = true;
                body["extra_body"] = Json.O("google", Json.O("thinking_config", cfg));
            }
            else if (effort != null) body["reasoning_effort"] = effort;
            if (usage) body["stream_options"] = Json.O("include_usage", true);
            if (usage && PromptProgress) body["return_progress"] = true;
            if (Sampling != null && !OfficialOpenAi)
                foreach (KeyValuePair<string, object> kv in Sampling) body[kv.Key] = kv.Value;
            return Json.Write(body);
        }

        static Dictionary<string, object> UserMsg(string text, List<ImageData> images)
        {
            if (images == null || images.Count == 0) return Json.O("role", "user", "content", text ?? "");
            List<object> parts = new List<object>();
            parts.Add(Json.O("type", "text", "text", text ?? ""));
            foreach (ImageData img in images) parts.Add(Json.O("type", "image_url", "image_url", Json.O("url", img.DataUrl)));
            return Json.O("role", "user", "content", parts);
        }

        string RawTag { get { return "openrouter|" + Model; } }

        static readonly Regex Dated = new Regex(@"-20\d{6}(?=:|$)", RegexOptions.CultureInvariant);

        static bool SameModel(string asked, string said) { return string.Equals(asked, Dated.Replace(said ?? "", ""), StringComparison.OrdinalIgnoreCase); }

        public static void MergeDetail(List<object> into, object part)
        {
            Dictionary<string, object> d = part as Dictionary<string, object>;
            if (d == null) return;
            string type = Json.Str(d, "type") ?? "";
            object idx = Json.Get(d, "index");
            Dictionary<string, object> target = null;
            if (idx is double)
            {
                foreach (object o in into)
                {
                    Dictionary<string, object> od = o as Dictionary<string, object>;
                    object oi = od != null ? Json.Get(od, "index") : null;
                    if (oi is double && (double)oi == (double)idx && (Json.Str(od, "type") ?? "") == type) { target = od; break; }
                }
            }
            else if (into.Count > 0 && (type == "reasoning.text" || type == "reasoning.summary"))
            {
                Dictionary<string, object> last = into[into.Count - 1] as Dictionary<string, object>;
                if (last != null && (Json.Str(last, "type") ?? "") == type && !(Json.Get(last, "index") is double) && Json.Get(last, "signature") == null) target = last;
            }
            if (target == null) { into.Add(new Dictionary<string, object>(d)); return; }
            foreach (KeyValuePair<string, object> kv in d)
            {
                if (kv.Value == null || kv.Key == "type" || kv.Key == "index") continue;
                if ((kv.Key == "text" || kv.Key == "summary" || kv.Key == "data") && kv.Value is string)
                    target[kv.Key] = (Json.Str(target, kv.Key) ?? "") + (string)kv.Value;
                else target[kv.Key] = kv.Value;
            }
        }

        static string DetailText(List<object> parts)
        {
            if (parts == null) return null;
            StringBuilder sb = new StringBuilder();
            foreach (object p in parts)
            {
                string t = Json.Str(p, "type");
                if (t == "reasoning.text") sb.Append(Json.Str(p, "text") ?? "");
                else if (t == "reasoning.summary") sb.Append(Json.Str(p, "summary") ?? "");
            }
            return sb.ToString();
        }

        class Acc
        {
            public ThinkSplitter Split;
            public readonly List<object> Details = new List<object>();
            public readonly StringBuilder Reasoning = new StringBuilder();
            public readonly List<ToolCall> Calls = new List<ToolCall>();
            public readonly List<StringBuilder> Args = new List<StringBuilder>();
            public string Finish, Host = "", By = "";
            public double First = -1, Cost;
            public readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
            public bool Looped;
            public Action Halt;
            int looked;

            public void Watch()
            {
                StringBuilder sb = Split.Thought.Length > Reasoning.Length ? Split.Thought : Reasoning;
                if (Looped || sb.Length - looked < 1500) return;
                looked = sb.Length;
                if (!Circles(sb)) return;
                Looped = true;
                if (Halt != null) Halt();
            }
        }

        internal static bool Circles(StringBuilder sb)
        {
            const int span = 4000;
            if (sb.Length < span + 2000) return false;
            string t = sb.ToString(sb.Length - span, span);
            for (int p = 1; p <= span / 4; p++)
            {
                int i = span - 1;
                while (i >= p && t[i] == t[i - p]) i--;
                if (i < p) return true;
            }
            return false;
        }

        List<string> Stand(LlmRequest req)
        {
            List<string> l = new List<string>(Others);
            if (req.Spare && Spare != null) l.AddRange(Spare);
            if (l.Count > 2) l.RemoveRange(2, l.Count - 2);
            return l;
        }

        LlmResult StreamOnce(string body, LlmRequest req, IStreamSink sink, CancelToken ct)
        {
            Dictionary<string, string> h = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(ApiKey)) h["Authorization"] = "Bearer " + ApiKey;
            Acc acc = new Acc();
            acc.Split = new ThinkSplitter(sink);
            if (Gemini) { acc.Split.Open = "<thought>"; acc.Split.Close = "</thought>"; }
            CancelToken own = new CancelToken();
            Action link = own.Cancel;
            acc.Halt = link;
            if (ct != null) ct.Register(link);
            LlmResult r;
            try { r = PostStream(BaseUrl.TrimEnd('/') + "/chat/completions", h, body, TimeoutMs, own, delegate (string ev, string data, LlmResult res) { OnData(ev, data, res, acc, sink); acc.Watch(); }); }
            finally { if (ct != null) ct.Unregister(link); }
            string by = r.Error == null && Others != null ? Stand(req).Find(delegate(string x) { return SameModel(x, acc.By); }) : null;
            if (by != null)
            {
                r.ServedFor = Model;
                r.ServedBy = by;
                r.ServedNote = ModelCatalog.Spoken(Model) + " was busy, so " + ModelCatalog.Spoken(by) + " answered.";
            }
            if (OpenRouter && Others == null && !ClaudeModel && r.Error == null) Hosts.Note(Model, req.Session, acc.Host, acc.First, r.InputTokens, r.CachedTokens, r.OutputTokens, acc.Cost);
            if (acc.Looped && (ct == null || !ct.IsCancelled)) { r.Cancelled = r.Interrupted = false; r.Error = null; r.Looped = true; acc.Finish = "length"; }
            acc.Split.Finish();
            r.Text = acc.Split.Visible.ToString();
            if (OpenRouter && acc.Details.Count > 0) { r.RawProvider = by != null ? "openrouter|" + by : RawTag; r.RawBlocks = acc.Details; }
            string reasoning = acc.Reasoning.ToString();
            if (acc.Split.Thought.Length > 0) reasoning = reasoning.Length > 0 ? reasoning + "\n" + acc.Split.Thought : acc.Split.Thought.ToString();
            r.Reasoning = reasoning;
            for (int i = 0; i < acc.Calls.Count; i++)
            {
                ToolCall c = acc.Calls[i];
                c.Arguments = acc.Args[i].ToString();
                if (string.IsNullOrEmpty(c.Id)) c.Id = "call_" + Guid.NewGuid().ToString("N").Substring(0, 12);
                if (c.Name.Length > 0) r.ToolCalls.Add(c);
            }
            if (r.ToolCalls.Count > 0 && !r.Cancelled && r.Error == null && (acc.Finish == "length" || string.IsNullOrEmpty(acc.Finish)))
            {
                ToolCall last = r.ToolCalls[r.ToolCalls.Count - 1];
                if (!string.IsNullOrEmpty(last.Arguments) && Json.TryParse(last.Arguments) == null)
                {
                    last.Truncated = true;
                    acc.Finish = "length";
                }
            }
            if (r.ToolCalls.Count == 0 && req.Tools.Count > 0 && r.Error == null)
            {
                HashSet<string> known = new HashSet<string>();
                foreach (ToolSpec t in req.Tools) known.Add(t.Name);
                string text = r.Text;
                List<ToolCall> tc = LlmText.ExtractTextToolCalls(ref text, known);
                if (tc.Count == 0 && reasoning.Length > 0 && r.Text.Trim().Length == 0)
                {
                    string rz = reasoning;
                    tc = LlmText.ExtractTextToolCalls(ref rz, known);
                }
                if (tc.Count > 0) { r.ToolCalls.AddRange(tc); r.Text = text; }
            }
            if (!r.Cancelled && r.Error == null && string.IsNullOrEmpty(acc.Finish) && !r.SawEnd)
            {
                r.Error = "The reply stopped before it was finished: the connection to the model server ended early.";
                r.Interrupted = true;
                r.Retryable = true;
                return r;
            }
            if (acc.Finish == "length") r.Stop = "length";
            else if (r.ToolCalls.Count > 0) r.Stop = "tool_calls";
            else if (r.Stop != "cancelled") r.Stop = "end";
            return r;
        }

        void OnData(string ev, string data, LlmResult r, Acc acc, IStreamSink sink)
        {
            if (ev == "__whole__")
            {
                object whole = Json.TryParse(data);
                if (whole == null) { r.Error = "The server sent an answer Mingent could not read."; return; }
                string err0 = ErrorOf(whole);
                if (err0 != null) { r.Error = err0; return; }
                Dictionary<string, object> msg = Json.Obj(whole, "choices", 0, "message");
                if (msg != null)
                {
                    string rz = Json.Str(msg, "reasoning_content") ?? Json.Str(msg, "reasoning");
                    List<object> det = OpenRouter ? Json.List(msg, "reasoning_details") : null;
                    if (det != null) foreach (object d in det) MergeDetail(acc.Details, d);
                    if (string.IsNullOrEmpty(rz)) rz = DetailText(det);
                    if (!string.IsNullOrEmpty(rz)) { acc.Split.DropThought = true; acc.Reasoning.Append(rz); if (sink != null) sink.OnReasoning(rz); }
                    string content = Json.Str(msg, "content");
                    if (!string.IsNullOrEmpty(content)) acc.Split.Feed(content);
                    List<object> tcs = Json.List(msg, "tool_calls");
                    if (tcs != null)
                        foreach (object tc in tcs)
                        {
                            ToolCall c = new ToolCall();
                            c.Id = Json.Str(tc, "id") ?? "";
                            c.Name = Json.Str(tc, "function", "name") ?? "";
                            c.Signature = Json.Str(tc, "extra_content", "google", "thought_signature");
                            acc.Calls.Add(c);
                            object argsObj = Json.Get(tc, "function", "arguments");
                            acc.Args.Add(new StringBuilder(argsObj is string ? (string)argsObj : Json.Write(argsObj ?? new Dictionary<string, object>())));
                        }
                }
                acc.Finish = Json.Str(whole, "choices", 0, "finish_reason");
                Usage(whole, r);
                return;
            }
            object o = Json.TryParse(data);
            if (o == null)
            {
                if (data.IndexOf("\n{", StringComparison.Ordinal) >= 0)
                    foreach (string part in data.Split('\n')) { if (part.Trim().Length > 0) OnData(ev, part.Trim(), r, acc, sink); }
                return;
            }
            string err = ErrorOf(o);
            if (err != null)
            {
                r.Error = err;
                int code = Json.Int(o, "error", "code");
                if (OpenRouter && code >= 400 && code < 600) r.Status = code;
                return;
            }
            Usage(o, r);
            if (OpenRouter)
            {
                if (acc.Host.Length == 0) acc.Host = Json.Str(o, "provider") ?? "";
                if (acc.By.Length == 0) acc.By = Json.Str(o, "model") ?? "";
                object cost = Json.Get(o, "usage", "cost");
                if (cost is double) acc.Cost = (double)cost;
            }
            object pp = Json.Get(o, "prompt_progress");
            if (pp != null && sink != null)
            {
                int total = Json.Int(pp, "total");
                if (total > 0) sink.OnPromptProgress(Json.Int(pp, "processed"), total, Json.Int(pp, "cache"));
            }
            Dictionary<string, object> choice = Json.Obj(o, "choices", 0);
            if (choice == null) return;
            Dictionary<string, object> delta = Json.Obj(choice, "delta") ?? Json.Obj(choice, "message");
            if (delta != null)
            {
                string rz = Json.Str(delta, "reasoning_content") ?? Json.Str(delta, "reasoning");
                List<object> det = OpenRouter ? Json.List(delta, "reasoning_details") : null;
                if (det != null) foreach (object d in det) MergeDetail(acc.Details, d);
                if (string.IsNullOrEmpty(rz)) rz = DetailText(det);
                if (acc.First < 0 && (!string.IsNullOrEmpty(rz) || !string.IsNullOrEmpty(Json.Str(delta, "content")) || Json.List(delta, "tool_calls") != null)) acc.First = acc.Clock.Elapsed.TotalSeconds;
                if (!string.IsNullOrEmpty(rz)) { acc.Split.DropThought = true; acc.Reasoning.Append(rz); if (sink != null) sink.OnReasoning(rz); }
                string content = Json.Str(delta, "content");
                if (!string.IsNullOrEmpty(content)) acc.Split.Feed(content);
                List<object> tcs = Json.List(delta, "tool_calls");
                if (tcs != null)
                    foreach (object tc in tcs)
                    {
                        string id = Json.Str(tc, "id");
                        string nm = Json.Str(tc, "function", "name");
                        int idx;
                        if (Json.Get(tc, "index") is double) idx = Json.Int(tc, "index");
                        else if (!string.IsNullOrEmpty(id))
                        {
                            idx = acc.Calls.Count;
                            for (int k = 0; k < acc.Calls.Count; k++) if (acc.Calls[k].Id == id) { idx = k; break; }
                        }
                        else if (acc.Calls.Count == 0 || (!string.IsNullOrEmpty(nm) && acc.Calls[acc.Calls.Count - 1].Name.Length > 0)) idx = acc.Calls.Count;
                        else idx = acc.Calls.Count - 1;
                        if (idx < 0 || idx > 64) idx = acc.Calls.Count;
                        while (acc.Calls.Count <= idx) { acc.Calls.Add(new ToolCall()); acc.Args.Add(new StringBuilder()); }
                        ToolCall c = acc.Calls[idx];
                        if (!string.IsNullOrEmpty(id)) c.Id = id;
                        string sig = Json.Str(tc, "extra_content", "google", "thought_signature");
                        if (!string.IsNullOrEmpty(sig)) c.Signature = sig;
                        string name = Json.Str(tc, "function", "name");
                        if (!string.IsNullOrEmpty(name)) c.Name = c.Name.Length == 0 ? name : (c.Name == name ? c.Name : c.Name + name);
                        object args = Json.Get(tc, "function", "arguments");
                        if (args is string) acc.Args[idx].Append((string)args);
                        else if (args != null) acc.Args[idx].Append(Json.Write(args));
                        if (sink != null) sink.OnToolProgress(c.Name, acc.Args[idx].Length, Quirks.Head(acc.Args[idx]));
                    }
            }
            string fin = Json.Str(choice, "finish_reason");
            if (!string.IsNullOrEmpty(fin)) acc.Finish = fin;
        }

        static void Usage(object o, LlmResult r)
        {
            int pt = Json.Int(o, "usage", "prompt_tokens"), ct = Json.Int(o, "usage", "completion_tokens");
            if (pt > 0) { r.InputTokens = pt; r.OutputTokens = ct; r.HiddenReasoningTokens = Json.Int(o, "usage", "completion_tokens_details", "reasoning_tokens"); }
            if (pt > 0) r.CachedTokens = CachedOf(o, "usage", "prompt_tokens_details", "cached_tokens") ?? CachedOf(o, "usage", "prompt_cache_hit_tokens") ?? -1;
        }

        public static int? CachedOf(object o, params object[] path)
        {
            object v = Json.Get(o, path);
            if (v is double) return (int)Math.Max(0, (double)v);
            if (v is long) return (int)Math.Max(0, (long)v);
            if (v is int) return Math.Max(0, (int)v);
            return null;
        }

        static string ErrorOf(object o)
        {
            object e = Json.Get(o, "error");
            if (e == null) return null;
            string s = e as string;
            if (s != null) return s.Length > 0 ? s : null;
            string m = Http.Fuller(o, Json.Str(e, "message"));
            return string.IsNullOrEmpty(m) ? "The server reported an error." : m;
        }
    }

    static class CachePlan
    {
        sealed class Used { public DateTime Last; public bool Long; }
        static readonly Dictionary<string, Used> seen = new Dictionary<string, Used>();
        public static Func<DateTime> Now = delegate { return DateTime.UtcNow; };

        public static bool ForAnHour(string key)
        {
            lock (seen)
            {
                DateTime now = Now();
                Used u;
                if (!seen.TryGetValue(key, out u))
                {
                    if (seen.Count > 200) seen.Clear();
                    seen[key] = new Used { Last = now };
                    return false;
                }
                double gap = (now - u.Last).TotalMinutes;
                if (gap >= 180) u.Long = false;
                else if (gap > 4.8 && gap < 60) u.Long = true;
                u.Last = now;
                return u.Long;
            }
        }
    }

    class AnthropicBackend : LlmBackend
    {
        public string ApiKey = "";
        public string BaseUrl = "https://api.anthropic.com";
        public bool SupportsAdaptive = true, SupportsDisable, SupportsBetweenTools, SupportsEnabled, SupportsEffort = true, Binding, Interleaved;
        public List<string> EffortLevels;
        public int TimeoutMs = 20 * 60 * 1000;
        string Q(string name) { return "anthropic|" + name + "|" + BaseUrl + "|" + Model; }
        bool noBinding { get { return Quirks.Has(Q("nobinding")); } set { Quirks.Flag(Q("nobinding"), value); } }
        bool noInterleaved { get { return Quirks.Has(Q("nointerleaved")); } set { Quirks.Flag(Q("nointerleaved"), value); } }
        bool noTitles { get { return Quirks.Has(Q("notitles")); } set { Quirks.Flag(Q("notitles"), value); } }
        const string TitlesBeta = "thinking-display-titles-2026-12-01";
        bool noHour { get { return Quirks.Has(Q("nohour")); } set { Quirks.Flag(Q("nohour"), value); } }

        static readonly HashSet<string> LongInput = new HashSet<string>(StringComparer.Ordinal) { "write_file", "edit_file", "model_3d", "design", "chart", "office", "pdf", "edit_media", "run_code", "query_data", "run_command", "delegate", "remember", "notes_write", "notes_edit" };
        bool noEager { get { return Quirks.Has(Q("noeager")); } set { Quirks.Flag(Q("noeager"), value); } }

        static Dictionary<string, object> Keep(bool hour) { return hour ? Json.O("type", "ephemeral", "ttl", "1h") : Json.O("type", "ephemeral"); }

        readonly object warmGate = new object();
        string warmBody, warmBeta;
        DateTime warmAt;
        int warmed, warmSize;
        static readonly Regex Asked = new Regex("^(\\{\"model\":\"[^\"]*\",\"max_tokens\":)\\d+(,\"stream\":)true", RegexOptions.CultureInvariant);

        public override void KeepWarm()
        {
            string body, beta;
            lock (warmGate)
            {
                if (warmBody == null || warmSize < 12000 || warmed >= 10 || (DateTime.UtcNow - warmAt).TotalSeconds < 255) return;
                body = Asked.Replace(warmBody, "${1}0${2}false", 1);
                if (body == warmBody) { warmBody = null; return; }
                beta = warmBeta;
                warmAt = DateTime.UtcNow;
                warmed++;
            }
            Dictionary<string, string> h = new Dictionary<string, string>();
            h["x-api-key"] = ApiKey;
            h["anthropic-version"] = "2023-06-01";
            if (!string.IsNullOrEmpty(beta)) h["anthropic-beta"] = beta;
            HttpResult r = Http.PostJson(BaseUrl.TrimEnd('/') + "/v1/messages", h, body, 60000, null);
            if (!r.Ok && r.Status >= 400 && r.Status < 500 && r.Status != 429) lock (warmGate) warmed = 10;
        }

        public override LlmResult Stream(LlmRequest req, IStreamSink sink, CancelToken ct)
        {
            bool sendThinking = true, sendEffort = SupportsEffort, sendCache = true, strip = false;
            LlmResult r = null;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                string beta;
                string body = BuildBody(req, sendThinking, sendEffort, sendCache, strip, out beta);
                if (req.Main) lock (warmGate) { warmBody = sendCache && BaseUrl.IndexOf("anthropic.com", StringComparison.OrdinalIgnoreCase) >= 0 ? body : null; warmBeta = beta; warmAt = DateTime.UtcNow; warmed = 0; }
                r = StreamOnce(body, beta, sink, ct, beta != null && beta.Contains(TitlesBeta), req.ShowThinking);
                if (req.Main && r.InputTokens > 0) warmSize = r.InputTokens;
                if (r.Error == null || r.Cancelled || r.Text.Length > 0 || r.ToolCalls.Count > 0) break;
                if (r.Status != 400) break;
                string low = r.Error.ToLowerInvariant();
                if (beta != null && beta.Contains(TitlesBeta) && (low.Contains("titles") || low.Contains("thinking.display") || low.Contains("anthropic-beta") || low.Contains("beta header")))
                {
                    noTitles = true;
                    continue;
                }
                if (beta != null && (low.Contains("anthropic-beta") || low.Contains("block_binding") || low.Contains("prefix_mismatch") || low.Contains("beta header")))
                {
                    if (low.Contains("interleaved")) noInterleaved = true;
                    else noBinding = true;
                    continue;
                }
                if (!strip && (low.Contains("signature") || low.Contains("bound to a different conversation")))
                {
                    strip = true;
                    continue;
                }
                if (sendThinking && low.Contains("thinking")) { sendThinking = false; continue; }
                if (sendEffort && (low.Contains("effort") || low.Contains("output_config"))) { sendEffort = false; continue; }
                if (!noEager && low.Contains("eager_input_streaming")) { noEager = true; continue; }
                if (sendCache && !noHour && low.Contains("ttl")) { noHour = true; continue; }
                if (sendCache && low.Contains("cache")) { sendCache = false; continue; }
                break;
            }
            return r;
        }

        string EffortValue(string want)
        {
            if (string.IsNullOrEmpty(want) || want == "auto") return null;
            string w = want == "off" ? "low" : want == "on" ? null : want;
            if (w == null) return null;
            if (EffortLevels != null && EffortLevels.Count > 0 && !EffortLevels.Contains(w))
            {
                if (w == "xhigh" && EffortLevels.Contains("high")) return "high";
                if (w == "max" && EffortLevels.Contains("high")) return "high";
                return null;
            }
            return w;
        }

        string BuildBody(LlmRequest req, bool sendThinking, bool sendEffort, bool cache, bool strip, out string beta)
        {
            beta = null;
            List<string> betas = new List<string>();
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["model"] = Model;
            int maxTokens = Math.Max(1024, req.MaxTokens);
            body["max_tokens"] = maxTokens;
            body["stream"] = true;
            Dictionary<string, object> sys = Json.O("type", "text", "text", req.System ?? "");
            body["system"] = Json.A(sys);
            Dictionary<string, object> settled;
            List<object> msgs = BuildMessages(req.Messages, strip || !sendThinking, out settled);
            bool hour = false;
            if (cache && !noHour && req.Tools.Count > 0)
            {
                string start = Model + "|" + (req.System ?? "").GetHashCode() + "|" + req.Tools.Count, chat = start + "|" + (req.Messages.Count > 0 ? (req.Messages[0].Text ?? "").GetHashCode() + "|" + (req.Messages[0].Text ?? "").Length : "");
                hour = CachePlan.ForAnHour(start);
                if (CachePlan.ForAnHour(chat)) { hour = true; if (settled != null && msgs.Count > 1) settled["cache_control"] = Keep(true); }
            }
            if (cache) sys["cache_control"] = Keep(hour);
            if (cache && msgs.Count > 0)
            {
                List<object> lastContent = Json.List(msgs[msgs.Count - 1], "content");
                if (lastContent != null && lastContent.Count > 0)
                {
                    Dictionary<string, object> lb = lastContent[lastContent.Count - 1] as Dictionary<string, object>;
                    string lt = lb != null ? Json.Str(lb, "type") : null;
                    if (lb != null && lt != "thinking" && lt != "redacted_thinking" && !lb.ContainsKey("cache_control")) lb["cache_control"] = Keep(false);
                }
            }
            body["messages"] = msgs;
            if (req.Tools.Count > 0)
            {
                List<object> tools = new List<object>();
                bool eager = !noEager;
                foreach (ToolSpec t in req.Tools)
                {
                    Dictionary<string, object> spec = Json.O("name", t.Name, "description", t.Description, "input_schema", t.Schema);
                    if (eager && LongInput.Contains(t.Name)) spec["eager_input_streaming"] = true;
                    tools.Add(spec);
                }
                if (cache) ((Dictionary<string, object>)tools[tools.Count - 1])["cache_control"] = Keep(hour);
                body["tools"] = tools;
            }
            if (sendThinking)
            {
                bool off = req.Effort == "off";
                if (off && SupportsBetweenTools) body["thinking"] = Json.O("type", "between_tools");
                else if (off && SupportsDisable) body["thinking"] = Json.O("type", "disabled");
                else if (SupportsAdaptive && (!off || !(SupportsDisable || SupportsBetweenTools)))
                {
                    bool titles = !noTitles;
                    if (titles) betas.Add(TitlesBeta);
                    Dictionary<string, object> th = Json.O("type", "adaptive", "display", req.ShowThinking ? "summarized" : titles ? "titles" : "omitted");
                    if (Binding && !noBinding)
                    {
                        th["block_binding"] = Json.O("prefix_mismatch_behavior", "drop_block");
                        betas.Add("thinking-binding-controls-2026-08-01");
                    }
                    body["thinking"] = th;
                }
                else if (!SupportsAdaptive && SupportsEnabled && !off && maxTokens > 2048)
                {
                    int budget = req.Effort == "low" ? 2048 : req.Effort == "medium" ? 8192 : req.Effort == "high" ? 16384 : req.Effort == "max" || req.Effort == "xhigh" ? 32000 : 8192;
                    budget = Math.Max(1024, Math.Min(budget, maxTokens - 1024));
                    body["thinking"] = Json.O("type", "enabled", "budget_tokens", budget);
                    if (Interleaved && !noInterleaved) betas.Add("interleaved-thinking-2025-05-14");
                }
            }
            string eff = sendEffort && (SupportsAdaptive || EffortLevels != null) ? EffortValue(req.Effort) : null;
            if (eff != null) body["output_config"] = Json.O("effort", eff);
            if (betas.Count > 0) beta = string.Join(",", betas.ToArray());
            return Json.Write(body);
        }

        static List<object> BuildMessages(List<Msg> list, bool stripThinking, out Dictionary<string, object> settled)
        {
            settled = null;
            List<object> outList = new List<object>();
            List<object> pendingTool = null;
            foreach (Msg m in list)
            {
                if (m.Role == "tool")
                {
                    if (pendingTool == null) pendingTool = new List<object>();
                    List<object> content = new List<object>();
                    content.Add(Json.O("type", "text", "text", string.IsNullOrEmpty(m.Text) ? "(no output)" : m.Text));
                    if (m.Images != null)
                        foreach (ImageData img in m.Images)
                            content.Add(Json.O("type", "image", "source", Json.O("type", "base64", "media_type", img.MediaType, "data", img.Base64)));
                    Dictionary<string, object> tr = Json.O("type", "tool_result", "tool_use_id", m.ToolCallId ?? "", "content", content);
                    if (m.ToolError && content.Count == 1) tr["is_error"] = true;
                    pendingTool.Add(tr);
                    continue;
                }
                if (pendingTool != null) { Append(outList, "user", pendingTool); pendingTool = null; }
                if (m.Role == "assistant")
                {
                    List<object> blocks;
                    if (m.RawProvider == "anthropic" && m.RawBlocks != null) blocks = CloneBlocks(m.RawBlocks, stripThinking || m.NoThinking);
                    else
                    {
                        blocks = new List<object>();
                        if (!string.IsNullOrEmpty(m.Text)) blocks.Add(Json.O("type", "text", "text", m.Text));
                        if (m.ToolCalls != null)
                            foreach (ToolCall c in m.ToolCalls)
                                blocks.Add(Json.O("type", "tool_use", "id", c.Id, "name", c.Name, "input", (object)c.Args ?? new Dictionary<string, object>()));
                    }
                    if (blocks.Count == 0) blocks.Add(Json.O("type", "text", "text", "(no text)"));
                    Append(outList, "assistant", blocks);
                    if (m.Settled)
                    {
                        Dictionary<string, object> end = blocks[blocks.Count - 1] as Dictionary<string, object>;
                        string kind = end == null ? null : Json.Str(end, "type");
                        if (kind == "text" || kind == "tool_use") settled = end;
                    }
                    continue;
                }
                List<object> uc = new List<object>();
                if (m.Images != null)
                    foreach (ImageData img in m.Images)
                        uc.Add(Json.O("type", "image", "source", Json.O("type", "base64", "media_type", img.MediaType, "data", img.Base64)));
                uc.Add(Json.O("type", "text", "text", string.IsNullOrEmpty(m.Text) ? "(empty message)" : m.Text));
                Append(outList, "user", uc);
            }
            if (pendingTool != null) Append(outList, "user", pendingTool);
            return outList;
        }

        static List<object> CloneBlocks(List<object> blocks, bool noThinking)
        {
            List<object> res = new List<object>();
            foreach (object b in blocks)
            {
                Dictionary<string, object> d = b as Dictionary<string, object>;
                if (d == null) continue;
                string ty = Json.Str(d, "type");
                if ((ty == "thinking" || ty == "redacted_thinking") && (noThinking || (ty == "thinking" && string.IsNullOrEmpty(Json.Str(d, "signature"))))) continue;
                Dictionary<string, object> c = new Dictionary<string, object>(d);
                c.Remove("cache_control");
                res.Add(c);
            }
            return res;
        }

        static void Append(List<object> outList, string role, List<object> content)
        {
            if (outList.Count > 0 && Json.Str(outList[outList.Count - 1], "role") == role)
            {
                List<object> prev = Json.List(outList[outList.Count - 1], "content");
                if (role == "user")
                {
                    List<object> merged = new List<object>();
                    foreach (object o in prev) if (Json.Str(o, "type") == "tool_result") merged.Add(o);
                    foreach (object o in content) if (Json.Str(o, "type") == "tool_result") merged.Add(o);
                    foreach (object o in prev) if (Json.Str(o, "type") != "tool_result") merged.Add(o);
                    foreach (object o in content) if (Json.Str(o, "type") != "tool_result") merged.Add(o);
                    ((Dictionary<string, object>)outList[outList.Count - 1])["content"] = merged;
                }
                else prev.AddRange(content);
                return;
            }
            outList.Add(Json.O("role", role, "content", content));
        }

        class Block
        {
            public string Type = "";
            public StringBuilder Text = new StringBuilder();
            public StringBuilder Json2 = new StringBuilder();
            public string Signature, Id, Name, Data;
            public Dictionary<string, object> Raw;
        }

        static string Title(StringBuilder all)
        {
            string t = all.ToString();
            int end = t.LastIndexOf('\n');
            if (end <= 0) return null;
            int from = t.LastIndexOf('\n', end - 1) + 1;
            t = t.Substring(from, end - from).Trim().TrimEnd('.', '\u2026', ' ');
            return t.Length < 3 || t.Length > 110 ? null : t;
        }

        LlmResult StreamOnce(string body, string beta, IStreamSink sink, CancelToken ct, bool titles, bool listed)
        {
            Dictionary<string, string> h = new Dictionary<string, string>();
            h["x-api-key"] = ApiKey;
            h["anthropic-version"] = "2023-06-01";
            if (!string.IsNullOrEmpty(beta)) h["anthropic-beta"] = beta;
            SortedDictionary<int, Block> blocks = new SortedDictionary<int, Block>();
            string stop = null, refusalNote = null;
            LlmResult r = PostStream(BaseUrl.TrimEnd('/') + "/v1/messages", h, body, TimeoutMs, ct,
                delegate (string ev, string data, LlmResult res)
                {
                    object o = Json.TryParse(data);
                    if (o == null) return;
                    string type = Json.Str(o, "type") ?? ev ?? "";
                    switch (type)
                    {
                        case "message_start":
                            res.InputTokens = Json.Int(o, "message", "usage", "input_tokens") + Json.Int(o, "message", "usage", "cache_read_input_tokens") + Json.Int(o, "message", "usage", "cache_creation_input_tokens");
                            res.CachedTokens = OpenAiChatBackend.CachedOf(o, "message", "usage", "cache_read_input_tokens") ?? (res.InputTokens > 0 ? 0 : -1);
                            break;
                        case "content_block_start":
                            {
                                int idx = Json.Int(o, "index");
                                Dictionary<string, object> cb = Json.Obj(o, "content_block");
                                Block b = new Block();
                                b.Type = Json.Str(cb, "type") ?? "";
                                b.Id = Json.Str(cb, "id");
                                b.Name = Json.Str(cb, "name");
                                b.Data = Json.Str(cb, "data");
                                string t0 = Json.Str(cb, "text") ?? Json.Str(cb, "thinking");
                                if (!string.IsNullOrEmpty(t0))
                                {
                                    b.Text.Append(t0);
                                    if (b.Type == "text" && sink != null) sink.OnText(t0);
                                    if (b.Type == "thinking" && sink != null) sink.OnReasoning(t0);
                                }
                                if (b.Type != "text" && b.Type != "thinking" && b.Type != "redacted_thinking" && b.Type != "tool_use") b.Raw = cb;
                                blocks[idx] = b;
                                if (b.Type == "tool_use" && sink != null) sink.OnToolProgress(b.Name ?? "", 0, "");
                                break;
                            }
                        case "content_block_delta":
                            {
                                int idx = Json.Int(o, "index");
                                Block b;
                                if (!blocks.TryGetValue(idx, out b)) { b = new Block(); b.Type = "text"; blocks[idx] = b; }
                                Dictionary<string, object> d = Json.Obj(o, "delta");
                                string dt = Json.Str(d, "type");
                                if (dt == "text_delta") { string s = Json.Str(d, "text") ?? ""; b.Text.Append(s); if (sink != null && s.Length > 0) sink.OnText(s); }
                                else if (dt == "thinking_delta")
                                {
                                    string s = Json.Str(d, "thinking") ?? "";
                                    b.Text.Append(s);
                                    if (sink == null || s.Length == 0) break;
                                    if (!titles) { sink.OnReasoning(s); break; }
                                    string now = s.IndexOf('\n') >= 0 ? Title(b.Text) : null;
                                    if (now == null) break;
                                    if (listed) sink.OnReasoning((b.Text.Length > s.Length ? "\n" : "") + now);
                                    sink.OnStatus(now);
                                }
                                else if (dt == "signature_delta") b.Signature = (b.Signature ?? "") + (Json.Str(d, "signature") ?? "");
                                else if (dt == "input_json_delta") { b.Json2.Append(Json.Str(d, "partial_json") ?? ""); if (sink != null) sink.OnToolProgress(b.Name ?? "", b.Json2.Length, Quirks.Head(b.Json2)); }
                                break;
                            }
                        case "message_delta":
                            stop = Json.Str(o, "delta", "stop_reason") ?? stop;
                            refusalNote = Json.Str(o, "delta", "stop_details", "explanation") ?? refusalNote;
                            if (Json.Int(o, "usage", "output_tokens") > 0) res.OutputTokens = Json.Int(o, "usage", "output_tokens");
                            break;
                        case "message_stop":
                            res.Stop = "__end__";
                            break;
                        case "error":
                            res.Error = (Json.Str(o, "error", "type") ?? "error") + ": " + (Json.Str(o, "error", "message") ?? "The server reported an error.");
                            string et = Json.Str(o, "error", "type") ?? "";
                            if (et == "overloaded_error" || et == "api_error" || et == "rate_limit_error") res.Retryable = true;
                            break;
                    }
                });
            List<object> raw = new List<object>();
            StringBuilder text = new StringBuilder(), thinking = new StringBuilder();
            bool cut = stop == "max_tokens" || stop == "model_context_window_exceeded" || (stop == null && !r.Cancelled && r.Error == null);
            int lastTool = -1;
            foreach (KeyValuePair<int, Block> kv in blocks) if (kv.Value.Type == "tool_use") lastTool = kv.Key;
            if (stop == "refusal")
            {
                List<int> drop = new List<int>();
                foreach (KeyValuePair<int, Block> kv in blocks) if (kv.Value.Type != "text") drop.Add(kv.Key);
                foreach (int k in drop) blocks.Remove(k);
                lastTool = -1;
            }
            foreach (KeyValuePair<int, Block> kv in blocks)
            {
                Block b = kv.Value;
                switch (b.Type)
                {
                    case "text":
                        text.Append(b.Text);
                        raw.Add(Json.O("type", "text", "text", b.Text.ToString()));
                        break;
                    case "thinking":
                        if (!titles || listed) thinking.Append(b.Text);
                        raw.Add(Json.O("type", "thinking", "thinking", b.Text.ToString(), "signature", b.Signature ?? ""));
                        break;
                    case "redacted_thinking":
                        raw.Add(Json.O("type", "redacted_thinking", "data", b.Data ?? ""));
                        break;
                    case "tool_use":
                        {
                            ToolCall c = new ToolCall();
                            c.Id = b.Id ?? ("toolu_" + Guid.NewGuid().ToString("N"));
                            c.Name = b.Name ?? "";
                            c.Arguments = b.Json2.Length > 0 ? b.Json2.ToString() : "{}";
                            if (cut && kv.Key == lastTool && Json.TryParse(c.Arguments) == null) c.Truncated = true;
                            r.ToolCalls.Add(c);
                            raw.Add(Json.O("type", "tool_use", "id", c.Id, "name", c.Name, "input", Json.TryParse(c.Arguments) as Dictionary<string, object> ?? (c.Args == null ? new Dictionary<string, object>() : new Dictionary<string, object>(c.Args))));
                            break;
                        }
                    default:
                        if (b.Raw != null) raw.Add(b.Raw);
                        break;
                }
            }
            r.Text = text.ToString();
            r.Reasoning = thinking.ToString();
            r.RawProvider = "anthropic";
            r.RawBlocks = raw;
            if (!r.Cancelled && r.Error == null && stop == null)
            {
                r.Error = "The reply stopped before it was finished: the connection to the model server ended early.";
                r.Interrupted = true;
                r.Retryable = true;
                return r;
            }
            if (r.Cancelled) r.Stop = "cancelled";
            else if (stop == "refusal")
            {
                r.Stop = "end";
                r.ToolCalls.Clear();
                r.RawBlocks = null;
                r.RawProvider = null;
                r.Text = "(The model stopped and declined to continue" + (string.IsNullOrEmpty(refusalNote) ? "." : ": " + refusalNote.Trim()) + ")";
            }
            else if (stop == "max_tokens" || stop == "model_context_window_exceeded") r.Stop = "length";
            else if (r.ToolCalls.Count > 0 && r.ToolCalls[r.ToolCalls.Count - 1].Truncated) r.Stop = "length";
            else if (r.ToolCalls.Count > 0) r.Stop = "tool_calls";
            else if (stop == "pause_turn") r.Stop = "pause";
            else if (r.Error == null) r.Stop = "end";
            return r;
        }
    }

    class OpenAiResponsesBackend : LlmBackend
    {
        public string ApiKey = "";
        public string BaseUrl = "https://api.openai.com/v1";
        public bool Reasoning = true;
        public int TimeoutMs = 20 * 60 * 1000;
        string Q(string name) { return "responses|" + name + "|" + BaseUrl + "|" + Model; }
        bool dropReasoningItems { get { return Quirks.Has(Q("dropreasoning")); } set { Quirks.Flag(Q("dropreasoning"), value); } }
        bool noSummary { get { return Quirks.Has(Q("nosummary")); } set { Quirks.Flag(Q("nosummary"), value); } }
        bool imagesAsUser { get { return Quirks.Has(Q("imagesasuser")); } set { Quirks.Flag(Q("imagesasuser"), value); } }
        List<string> acceptedEffort { get { return Quirks.Get<List<string>>(Q("effort")); } set { Quirks.Put(Q("effort"), value); } }

        public override LlmResult Stream(LlmRequest req, IStreamSink sink, CancelToken ct)
        {
            bool sendReasoning = Reasoning;
            LlmResult r = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                string body = BuildBody(req, sendReasoning, !noSummary);
                r = StreamOnce(body, sink, ct);
                if (r.Error == null || r.Cancelled || r.Text.Length > 0 || r.ToolCalls.Count > 0) break;
                if (r.Status != 400 && r.Status != 404) break;
                string low = r.Error.ToLowerInvariant();
                if (!dropReasoningItems && (low.Contains("rs_") || low.Contains("not found") || low.Contains("encrypted"))) { dropReasoningItems = true; continue; }
                if (!noSummary && low.Contains("summar")) { noSummary = true; continue; }
                if (!imagesAsUser && (low.Contains("function_call_output") || low.Contains("input_image") || (low.Contains("output") && low.Contains("array")))) { imagesAsUser = true; continue; }
                if (sendReasoning && low.Contains("effort") && acceptedEffort == null)
                {
                    List<string> acc = OpenAiChatBackend.AcceptedFrom(r.Error);
                    if (acc != null && acc.Count > 0) { acceptedEffort = acc; continue; }
                }
                if (sendReasoning && (low.Contains("reasoning") || low.Contains("effort"))) { sendReasoning = false; continue; }
                break;
            }
            return r;
        }

        string EffortFor(string want)
        {
            if (string.IsNullOrEmpty(want) || want == "auto" || want == "on") return null;
            string w = want == "off" ? "none" : want;
            if (acceptedEffort == null) return w;
            if (acceptedEffort.Contains(w)) return w;
            string[] order = w == "none" ? new string[] { "none", "minimal", "low" } : new string[] { w, "high", "medium", "xhigh", "max", "low", "minimal" };
            foreach (string v in order) if (acceptedEffort.Contains(v)) return v;
            return null;
        }

        string BuildBody(LlmRequest req, bool sendReasoning, bool sendSummary)
        {
            Dictionary<string, object> body = new Dictionary<string, object>();
            body["model"] = Model;
            body["stream"] = true;
            body["store"] = false;
            body["instructions"] = req.System ?? "";
            body["max_output_tokens"] = Math.Max(1024, req.MaxTokens);
            if (sendReasoning)
            {
                body["include"] = Json.A("reasoning.encrypted_content");
                Dictionary<string, object> rz = new Dictionary<string, object>();
                string eff = EffortFor(req.Effort);
                if (eff != null) rz["effort"] = eff;
                if (sendSummary && req.ShowThinking) rz["summary"] = "auto";
                if (rz.Count > 0) body["reasoning"] = rz;
            }
            List<object> input = new List<object>();
            List<ImageData> pendingImages = new List<ImageData>();
            for (int i = 0; i < req.Messages.Count; i++)
            {
                Msg m = req.Messages[i];
                if (m.Role == "tool")
                {
                    string outText = string.IsNullOrEmpty(m.Text) ? "(no output)" : m.Text;
                    if (m.Images != null && m.Images.Count > 0 && !imagesAsUser)
                    {
                        List<object> parts = new List<object>();
                        parts.Add(Json.O("type", "input_text", "text", outText));
                        foreach (ImageData img in m.Images) parts.Add(Json.O("type", "input_image", "image_url", img.DataUrl));
                        input.Add(Json.O("type", "function_call_output", "call_id", m.ToolCallId ?? "", "output", parts));
                        continue;
                    }
                    input.Add(Json.O("type", "function_call_output", "call_id", m.ToolCallId ?? "", "output", outText));
                    if (m.Images != null) pendingImages.AddRange(m.Images);
                    bool nextIsTool = i + 1 < req.Messages.Count && req.Messages[i + 1].Role == "tool";
                    if (!nextIsTool && pendingImages.Count > 0) { input.Add(UserItem("(Images returned by the tools above.)", pendingImages)); pendingImages = new List<ImageData>(); }
                    continue;
                }
                if (m.Role == "assistant")
                {
                    if (m.RawProvider == "openai-responses" && m.RawBlocks != null)
                    {
                        foreach (object it in m.RawBlocks)
                        {
                            Dictionary<string, object> d = it as Dictionary<string, object>;
                            if (d == null) continue;
                            string t = Json.Str(d, "type");
                            if (t == "reasoning" && (dropReasoningItems || !sendReasoning)) continue;
                            Dictionary<string, object> c = new Dictionary<string, object>(d);
                            if (dropReasoningItems) c.Remove("id");
                            c.Remove("status");
                            input.Add(c);
                        }
                        continue;
                    }
                    if (!string.IsNullOrEmpty(m.Text))
                        input.Add(Json.O("role", "assistant", "content", Json.A(Json.O("type", "output_text", "text", m.Text))));
                    if (m.ToolCalls != null)
                        foreach (ToolCall c in m.ToolCalls)
                            input.Add(Json.O("type", "function_call", "call_id", c.Id, "name", c.Name, "arguments", string.IsNullOrEmpty(c.Arguments) ? "{}" : c.Arguments));
                    continue;
                }
                input.Add(UserItem(m.Text, m.Images));
            }
            body["input"] = input;
            if (req.Tools.Count > 0)
            {
                List<object> tools = new List<object>();
                foreach (ToolSpec t in req.Tools) tools.Add(Json.O("type", "function", "name", t.Name, "description", t.Description, "parameters", t.Schema, "strict", false));
                body["tools"] = tools;
                body["tool_choice"] = req.NoCalls ? "none" : "auto";
            }
            return Json.Write(body);
        }

        static Dictionary<string, object> UserItem(string text, List<ImageData> images)
        {
            List<object> parts = new List<object>();
            parts.Add(Json.O("type", "input_text", "text", string.IsNullOrEmpty(text) ? "(empty message)" : text));
            if (images != null) foreach (ImageData img in images) parts.Add(Json.O("type", "input_image", "image_url", img.DataUrl));
            return Json.O("role", "user", "content", parts);
        }

        LlmResult StreamOnce(string body, IStreamSink sink, CancelToken ct)
        {
            Dictionary<string, string> h = new Dictionary<string, string>();
            h["Authorization"] = "Bearer " + ApiKey;
            StringBuilder text = new StringBuilder(), reasoning = new StringBuilder();
            List<object> finalOutput = null;
            string incomplete = null;
            bool ended = false;
            Dictionary<string, string> callNames = new Dictionary<string, string>();
            Dictionary<string, int> argLens = new Dictionary<string, int>();
            Dictionary<string, StringBuilder> argHeads = new Dictionary<string, StringBuilder>();
            LlmResult r = PostStream(BaseUrl.TrimEnd('/') + "/responses", h, body, TimeoutMs, ct,
                delegate (string ev, string data, LlmResult res)
                {
                    object o = Json.TryParse(data);
                    if (o == null) return;
                    string type = Json.Str(o, "type") ?? ev ?? "";
                    switch (type)
                    {
                        case "response.output_text.delta":
                            { string d = Json.Str(o, "delta") ?? ""; text.Append(d); if (sink != null && d.Length > 0) sink.OnText(d); break; }
                        case "response.reasoning_summary_text.delta":
                        case "response.reasoning_text.delta":
                            { string d = Json.Str(o, "delta") ?? ""; reasoning.Append(d); if (sink != null && d.Length > 0) sink.OnReasoning(d); break; }
                        case "response.reasoning_summary_part.done":
                            if (reasoning.Length > 0) { reasoning.Append("\n\n"); if (sink != null) sink.OnReasoning("\n\n"); }
                            break;
                        case "response.output_item.added":
                            {
                                string it = Json.Str(o, "item", "type");
                                if (it == "function_call")
                                {
                                    string iid = Json.Str(o, "item", "id") ?? "";
                                    callNames[iid] = Json.Str(o, "item", "name") ?? "";
                                    if (sink != null) sink.OnToolProgress(callNames[iid], 0, "");
                                }
                                break;
                            }
                        case "response.function_call_arguments.delta":
                            {
                                string iid = Json.Str(o, "item_id") ?? "";
                                int n;
                                argLens.TryGetValue(iid, out n);
                                string piece = Json.Str(o, "delta") ?? "";
                                n += piece.Length;
                                argLens[iid] = n;
                                StringBuilder hb;
                                if (!argHeads.TryGetValue(iid, out hb)) { hb = new StringBuilder(); argHeads[iid] = hb; }
                                if (hb.Length < Quirks.HeadChars) hb.Append(piece);
                                string nm;
                                callNames.TryGetValue(iid, out nm);
                                if (sink != null) sink.OnToolProgress(nm ?? "", n, Quirks.Head(hb));
                                break;
                            }
                        case "response.completed":
                            ended = true;
                            finalOutput = Json.List(o, "response", "output");
                            res.InputTokens = Json.Int(o, "response", "usage", "input_tokens");
                            res.OutputTokens = Json.Int(o, "response", "usage", "output_tokens");
                            res.HiddenReasoningTokens = Json.Int(o, "response", "usage", "output_tokens_details", "reasoning_tokens");
                            res.CachedTokens = res.InputTokens > 0 ? OpenAiChatBackend.CachedOf(o, "response", "usage", "input_tokens_details", "cached_tokens") ?? -1 : -1;
                            res.Stop = "__end__";
                            break;
                        case "response.incomplete":
                            ended = true;
                            finalOutput = Json.List(o, "response", "output");
                            incomplete = Json.Str(o, "response", "incomplete_details", "reason") ?? "incomplete";
                            res.InputTokens = Json.Int(o, "response", "usage", "input_tokens");
                            res.OutputTokens = Json.Int(o, "response", "usage", "output_tokens");
                            res.HiddenReasoningTokens = Json.Int(o, "response", "usage", "output_tokens_details", "reasoning_tokens");
                            res.CachedTokens = res.InputTokens > 0 ? OpenAiChatBackend.CachedOf(o, "response", "usage", "input_tokens_details", "cached_tokens") ?? -1 : -1;
                            res.Stop = "__end__";
                            break;
                        case "response.failed":
                            res.Error = Json.Str(o, "response", "error", "message") ?? "The request failed.";
                            break;
                        case "error":
                            res.Error = Json.Str(o, "message") ?? Json.Str(o, "error", "message") ?? "The server reported an error.";
                            break;
                    }
                });
            r.RawProvider = "openai-responses";
            if (finalOutput != null)
            {
                r.RawBlocks = finalOutput;
                StringBuilder t2 = new StringBuilder();
                foreach (object it in finalOutput)
                {
                    string ty = Json.Str(it, "type");
                    if (ty == "function_call")
                    {
                        ToolCall c = new ToolCall();
                        c.Id = Json.Str(it, "call_id") ?? Json.Str(it, "id") ?? "";
                        c.Name = Json.Str(it, "name") ?? "";
                        c.Arguments = Json.Str(it, "arguments") ?? "{}";
                        r.ToolCalls.Add(c);
                    }
                    else if (ty == "message")
                    {
                        List<object> parts = Json.List(it, "content");
                        if (parts != null)
                            foreach (object p in parts)
                            {
                                string pt = Json.Str(p, "type");
                                if (pt == "output_text") t2.Append(Json.Str(p, "text") ?? "");
                                else if (pt == "refusal") t2.Append("(The model declined: " + (Json.Str(p, "refusal") ?? "no reason given") + ")");
                            }
                    }
                }
                r.Text = t2.Length > 0 ? t2.ToString() : text.ToString();
            }
            else r.Text = text.ToString();
            r.Reasoning = reasoning.ToString().Trim();
            if (r.ToolCalls.Count > 0 && (incomplete != null || finalOutput == null) && !r.Cancelled)
            {
                ToolCall last = r.ToolCalls[r.ToolCalls.Count - 1];
                if (Json.TryParse(string.IsNullOrEmpty(last.Arguments) ? "{}" : last.Arguments) == null) { last.Truncated = true; incomplete = "max_output_tokens"; }
            }
            if (!r.Cancelled && r.Error == null && !ended)
            {
                r.Error = "The reply stopped before it was finished: the connection to the model server ended early.";
                r.Interrupted = true;
                r.Retryable = true;
                return r;
            }
            if (r.Cancelled) r.Stop = "cancelled";
            else if (incomplete == "max_output_tokens") r.Stop = "length";
            else if (r.ToolCalls.Count > 0) r.Stop = "tool_calls";
            else if (r.Error == null) r.Stop = "end";
            return r;
        }
    }
}
