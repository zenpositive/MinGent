using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using MinGent.Workspace;

namespace MinGent
{
    sealed class PictureModel
    {
        public string Id = "", Name = "";
        public long Created;
        public List<string> Shapes = new List<string>(), Sizes = new List<string>(), Qualities = new List<string>(), Formats = new List<string>();
        public bool Edits, Clear, Seed;
        public int Most = 1, References = 1;
        public string Maker { get { int i = Id.IndexOf('/'); string s = i > 0 ? Id.Substring(0, i) : Id; return s == "google" ? "Google" : s == "openai" ? "OpenAI" : s == "black-forest-labs" ? "Black Forest Labs" : s == "bytedance-seed" ? "ByteDance" : s == "x-ai" ? "xAI" : s == "meta" ? "Meta" : s == "microsoft" ? "Microsoft" : s; } }
    }

    static class PictureModels
    {
        static readonly object gate = new object();
        static string key = "";
        static List<PictureModel> list;
        static DateTime got;
        static readonly Dictionary<string, double> paid = new Dictionary<string, double>(), asked = new Dictionary<string, double>();

        public static void Configure(Settings s) { lock (gate) key = s.KeyOpenRouter ?? ""; }
        public static bool Ready { get { lock (gate) return key.Length > 0 && !Net.Offline; } }

        static Dictionary<string, string> Heads()
        {
            string k;
            lock (gate) k = key;
            return new Dictionary<string, string> { { "Authorization", "Bearer " + Secret.Unprotect(k) }, { "Content-Type", "application/json" }, { "HTTP-Referer", "https://mingent.org" }, { "X-Title", "Mingent" } };
        }

        static List<string> Values(Dictionary<string, object> can, string name)
        {
            List<string> l = new List<string>();
            object o;
            Dictionary<string, object> d = can != null && can.TryGetValue(name, out o) ? o as Dictionary<string, object> : null;
            List<object> v = d == null ? null : Json.List(d, "values");
            if (v != null) foreach (object x in v) if (x != null) l.Add(x.ToString());
            return l;
        }

        static int Top(Dictionary<string, object> can, string name, int other)
        {
            object o;
            Dictionary<string, object> d = can != null && can.TryGetValue(name, out o) ? o as Dictionary<string, object> : null;
            if (d == null) return 0;
            double m;
            object v;
            return d.TryGetValue("max", out v) && v != null && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out m) ? (int)m : other;
        }

        public static List<PictureModel> All(CancelToken ct, out string error)
        {
            error = null;
            lock (gate) if (list != null && (DateTime.UtcNow - got).TotalHours < 6) return list;
            HttpResult r = Http.Get(ModelCatalog.OpenRouterBase + "/images/models", Heads(), 20000, ct);
            List<object> data = r.Status == 200 ? Json.List(Json.TryParse(r.Text ?? ""), "data") : null;
            if (data == null) { error = r.Status == 401 ? "the OpenRouter key was rejected; check it in Settings > Models" : "OpenRouter's list of picture models could not be read (" + (r.Error ?? "HTTP " + r.Status) + ")"; return null; }
            List<PictureModel> l = new List<PictureModel>();
            foreach (object o in data)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>, can, arch;
                if (d == null) continue;
                object v;
                can = d.TryGetValue("supported_parameters", out v) ? v as Dictionary<string, object> : null;
                arch = d.TryGetValue("architecture", out v) ? v as Dictionary<string, object> : null;
                List<object> into = arch == null ? null : Json.List(arch, "input_modalities");
                PictureModel m = new PictureModel { Id = Json.Str(d, "id") ?? "", Name = Json.Str(d, "name") ?? "" };
                if (m.Id.Length == 0) continue;
                int colon = m.Name.IndexOf(": ", StringComparison.Ordinal);
                if (colon > 0) m.Name = m.Name.Substring(colon + 2);
                double when;
                if (d.TryGetValue("created", out v) && v != null && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out when)) m.Created = (long)when;
                m.Shapes = Values(can, "aspect_ratio");
                m.Sizes = Values(can, "resolution");
                m.Qualities = Values(can, "quality");
                m.Formats = Values(can, "output_format");
                m.Clear = Values(can, "background").Contains("transparent");
                m.Seed = can != null && can.ContainsKey("seed");
                m.Most = Math.Max(1, Top(can, "n", 1));
                m.References = Top(can, "input_references", 4);
                m.Edits = can != null && can.ContainsKey("input_references") ? m.References > 0 : into != null && into.Exists(delegate(object x) { return "image".Equals(x); });
                if (m.Edits && m.References < 1) m.References = 1;
                l.Add(m);
            }
            lock (gate) { list = l; got = DateTime.UtcNow; }
            return l;
        }

        static readonly string[] Good = { @"^meta/muse-image-", @"^openai/gpt-image-[\d.]+-flare", @"^google/gemini-nano-banana-[\d.]+$", @"^openai/gpt-image-", @"^google/gemini-[\d.]+-flash-image$", @"^bytedance-seed/seedream", @"^black-forest-labs/flux" };
        static readonly string[] Best = { @"^openai/gpt-image-[\d.]+-sunburst", @"^openai/gpt-image-(?!.*(mini|flare))", @"^openai/gpt-image-", @"^microsoft/mai-image-[\d.]+$", @"^google/gemini-nano-banana-[\d.]+$", @"^google/gemini-.*pro-image" };

        static string Plain(string s) { return Regex.Replace((s ?? "").Trim().ToLowerInvariant(), @"[-_\s]+", " "); }

        public static bool Trusted(PictureModel m)
        {
            foreach (string p in Good) if (Regex.IsMatch(m.Id, p, RegexOptions.IgnoreCase)) return !Regex.IsMatch(m.Id, "lite|preview", RegexOptions.IgnoreCase);
            return false;
        }

        public static bool Newer(PictureModel a, PictureModel b)
        {
            if (b == null) return true;
            if (a.Created != b.Created) return a.Created > b.Created;
            MatchCollection x = Regex.Matches(a.Id, @"\d+"), y = Regex.Matches(b.Id, @"\d+");
            for (int i = 0; i < x.Count || i < y.Count; i++)
            {
                double p = i < x.Count ? double.Parse(x[i].Value, CultureInfo.InvariantCulture) : 0, q = i < y.Count ? double.Parse(y[i].Value, CultureInfo.InvariantCulture) : 0;
                if (p != q) return p > q;
            }
            return false;
        }

        public static PictureModel Pick(List<PictureModel> all, string wanted, bool edits, bool clear, string size)
        {
            string w = Plain(wanted);
            PictureModel best = null;
            if (w.Length > 0 && w != "best" && w != "good")
            {
                foreach (PictureModel m in all) if (Plain(m.Id) == w || Plain(m.Name) == w) return m;
                foreach (PictureModel m in all) if (Plain(m.Id + " " + m.Name).IndexOf(w, StringComparison.Ordinal) >= 0 && Newer(m, best)) best = m;
                return best;
            }
            for (int round = 0; round < 2; round++)
                foreach (string p in w == "best" ? Best : Good)
                {
                    foreach (PictureModel m in all) if ((!edits || m.Edits) && (!clear || m.Clear || round > 0) && (round > 0 || Edge(size) < 1500 || m.Sizes.Contains(size)) && Regex.IsMatch(m.Id, p, RegexOptions.IgnoreCase) && !Regex.IsMatch(m.Id, "lite|preview", RegexOptions.IgnoreCase) && Newer(m, best)) best = m;
                    if (best != null) return best;
                }
            foreach (PictureModel m in all) if (!edits || m.Edits) return m;
            return null;
        }

        public static double Edge(string size)
        {
            double v;
            bool k = size.EndsWith("K", StringComparison.OrdinalIgnoreCase);
            return double.TryParse(k ? size.Substring(0, size.Length - 1) : size, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? k ? v * 1024 : v : 1024;
        }

        static double Pixels(string size) { return Edge(size) * Edge(size) / 1e6; }

        public static string Closest(PictureModel m, string size)
        {
            string best = null;
            foreach (string s in m.Sizes)
                if (best == null || Edge(best) > Edge(size) && Edge(s) < Edge(best) || Edge(s) <= Edge(size) && Edge(s) > Edge(best)) best = s;
            return best ?? size;
        }

        public static double Price(PictureModel m, string size, bool high, int references, CancelToken ct)
        {
            string k = m.Id + " " + size;
            lock (gate) { double v; if (paid.TryGetValue(k, out v)) return v; if (asked.TryGetValue(k, out v)) return v; }
            double price = 0;
            HttpResult r = Http.Get(ModelCatalog.OpenRouterBase + "/images/models/" + m.Id + "/endpoints", Heads(), 15000, ct);
            List<object> ends = r.Status == 200 ? Json.List(Json.TryParse(r.Text ?? ""), "endpoints") : null;
            if (ends == null && r.Status == 200) { Dictionary<string, object> outer = Json.TryParse(r.Text ?? "") as Dictionary<string, object>; object inner; if (outer != null && outer.TryGetValue("data", out inner)) ends = Json.List(inner, "endpoints"); }
            if (ends != null)
                foreach (object e in ends)
                {
                    List<object> lines = Json.List(e, "pricing");
                    if (lines == null) continue;
                    double image = 0, special = 0, pixel = 0, token = 0, given = 0;
                    foreach (object o in lines)
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        object v;
                        double c;
                        if (!d.TryGetValue("cost_usd", out v) || v == null || !double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out c)) continue;
                        string what = Json.Str(d, "billable") ?? "", unit = Json.Str(d, "unit") ?? "", kind = (Json.Str(d, "variant") ?? "").ToLowerInvariant();
                        if (what == "output_image")
                        {
                            if (unit == "image") { if (kind.Length > 0 && kind.IndexOf(size.ToLowerInvariant(), StringComparison.Ordinal) >= 0) special = c; else if (kind.Length == 0 || image == 0) image = c; }
                            else if (unit == "megapixel") pixel = c;
                            else if (unit == "token") token = c;
                        }
                        else if ((what == "input_reference" || what == "input_image") && unit == "image") given = Math.Max(given, c);
                    }
                    double one = special > 0 ? special : image > 0 ? image : pixel > 0 ? pixel * Pixels(size) : token > 0 ? token * (high ? 4200 : size == "4K" ? 2600 : size == "2K" ? 1800 : 1400) : 0;
                    one += given * references;
                    if (one > 0 && (price <= 0 || one < price)) price = one;
                }
            if (price > 0) lock (gate) asked[k] = price;
            return price;
        }

        public static HttpResult Make(Dictionary<string, object> body, CancelToken ct)
        {
            byte[] payload = new UTF8Encoding(false).GetBytes(Json.Write(body));
            HttpResult r = null;
            for (int i = 0; i < 4; i++)
            {
                r = Http.SendBytes(ModelCatalog.OpenRouterBase + "/images", "POST", Heads(), payload, 300000, ct, 160L * 1024 * 1024);
                if (r.Status != 429 && r.Status != 502 && r.Status != 503 || ct.IsCancelled) break;
                for (int k = 0; k < 15 * (i + 1) && !ct.IsCancelled; k++) Thread.Sleep(200);
            }
            return r;
        }

        public static void Paid(PictureModel m, string size, double each) { if (each > 0) lock (gate) paid[m.Id + " " + size] = each; }

        public static string Money(double v) { return v <= 0 ? "a few cents" : v < 0.01 ? "less than $0.01" : "$" + v.ToString(v < 1 ? "0.00" : "0.##", CultureInfo.InvariantCulture); }
    }

    class MakePictureTool : FileJobTool
    {
        public override string Name { get { return "make_picture"; } }
        public override string Description { get { return "Make a new picture with a picture model through the user's OpenRouter key, or change a photo in a way the image tool can't (another season, a furnished room, a drawing from a photo). Costs a few cents each; the user is asked first and sees the price. For things that never existed: illustrations, moods, covers, textures, icons. Real places, people, products and events are shown by photographs, the user's own or free ones. Leave writing out of the picture and set it afterwards."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> from = P("array", "Pictures to start from or to keep to (a photo to change, a character, a style)");
                from["items"] = Json.O("type", "string");
                return Obj("prompt", P("string", "The picture in plain sentences: what is in it and where, kind of picture (photograph, gouache, flat vector), light, colours, what the camera or the hand would leave imperfect, and what must not be in it"), true,
                           "output", P("string", "Where to save it, like cover.png"), true,
                           "from", from, false,
                           "shape", P("string", "16:9, 4:5, 9:16 and so on, or the exact size in pixels it has to have, like 1080x2400 for a phone (default 1:1, or the shape of the first picture in from)"), false,
                           "size", P("string", "1K (default), 2K for covers and print, 4K"), false,
                           "count", P("integer", "How many different ones, 1 to 4 (default 1). Each costs, so more than one only when the user wants a choice"), false,
                           "transparent", P("boolean", "Without a background, if the model can"), false,
                           "description", P("string", "For the user, in their language: what it shows, in 2 to 6 words"), false,
                           "model", P("string", "good (default, about a cent), best (the strongest one there is, about 5 cents: for covers, people and anything that is the main thing), or the name of one the user wants; list shows them"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string p = (S(a, "description") ?? "").Trim().TrimEnd('.');
            if (p.Length == 0) p = (S(a, "prompt") ?? "").Trim();
            return Strings(a, "from").Count > 0 ? "Change " + ReadFileTool.Short(Strings(a, "from")[0]) + " with a picture model" : "Make a picture" + (p.Length > 0 ? ": " + (p.Length > 60 ? p.Substring(0, 60).TrimEnd() + "\u2026" : p) : "");
        }

        static readonly Regex Exact = new Regex(@"^\s*(\d{3,5})\s*[:\u00D7*]\s*(\d{3,5})\s*(?:p\:?|pixels?)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static Picture Cut(Picture p, string shape, int wide, int tall, CancelToken ct, out bool same, ref string soft)
        {
            same = true;
            Match r = Regex.Match(shape, @"^(\d+(?:\.\d+)?):(\d+(?:\.\d+)?)$");
            if (!r.Success) return p;
            double k = double.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture) / double.Parse(r.Groups[2].Value, CultureInfo.InvariantCulture);
            bool off = Math.Abs(Math.Log((double)p.Width / p.Height / k)) > 0.006;
            if (!off && (wide == 0 || p.Width == wide && p.Height == tall)) return p;
            same = false;
            using (p)
            using (Studio s = new Studio(p, null, null, ct))
            {
                if (off) s.Do("crop " + shape + " middle");
                if (wide > 0 && s.W * 1.3 < wide) soft = s.W + "x" + s.H;
                if (wide > 0) s.Do("resize " + wide + " " + tall);
                return new Picture(s.Finish());
            }
        }

        static string Nearest(List<string> have, string want, double k)
        {
            if (have.Count == 0) return want.Length > 0 ? want : null;
            if (want.Length > 0) foreach (string s in have) if (s.Equals(want, StringComparison.OrdinalIgnoreCase)) return s;
            string best = null;
            double off = double.MaxValue;
            foreach (string s in have)
            {
                Match m = Regex.Match(s, @"^(\d+(?:\.\d+)?):(\d+(?:\.\d+)?)$");
                if (!m.Success) continue;
                double r = Math.Abs(Math.Log(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) / double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) / k));
                if (r < off) { off = r; best = s; }
            }
            return best;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string prompt = (S(a, "prompt") ?? "").Trim(), output = (S(a, "output") ?? "").Trim(), shape = (S(a, "shape") ?? "").Trim().Replace('x', ':').Replace('/', ':'), size = (S(a, "size") ?? "").Trim().ToUpperInvariant(), wanted = (S(a, "model") ?? "").Trim(), err;
            int wide = 0, tall = 0;
            Match exact = Exact.Match(shape);
            if (!exact.Success) { exact = Exact.Match(size.ToLowerInvariant().Replace('x', ':')); if (exact.Success) size = ""; }
            if (exact.Success && int.Parse(exact.Groups[1].Value) >= 100 && int.Parse(exact.Groups[2].Value) >= 100)
            {
                wide = Math.Min(8000, int.Parse(exact.Groups[1].Value));
                tall = Math.Min(8000, int.Parse(exact.Groups[2].Value));
                shape = wide + ":" + tall;
                string least = wide * (double)tall <= 1.1e6 ? "1K" : wide * (double)tall <= 4.6e6 ? "2K" : "4K";
                if (size.Length == 0 || PictureModels.Edge(size) < PictureModels.Edge(least)) size = least;
            }
            if (Net.Offline) { ToolOutcome off = ToolOutcome.Fail(Net.OfflineMessage); off.Denied = true; return off; }
            if (!PictureModels.Ready) return ToolOutcome.Fail("there is no OpenRouter key. The user can add one in Settings > Models; until then use photographs or type and colour.");
            List<PictureModel> all = PictureModels.All(ctx.Ct, out err);
            if (all == null) return ToolOutcome.Fail(err);
            if (wanted.Equals("list", StringComparison.OrdinalIgnoreCase))
            {
                List<PictureModel> l = new List<PictureModel>(all);
                l.Sort(delegate(PictureModel x, PictureModel y) { return y.Created.CompareTo(x.Created); });
                StringBuilder names = new StringBuilder("Picture models on OpenRouter, newest first:\n");
                foreach (PictureModel q in l) names.Append(q.Name).Append(" (").Append(q.Id).Append(')').Append(q.Edits ? "" : ", new pictures only").Append('\n');
                return ToolOutcome.Ok(names.ToString().TrimEnd(), "Listed the picture models");
            }
            if (prompt.Length < 8) return ToolOutcome.Fail("prompt is required: say what is in the picture, what kind of picture it is, the light and the colours");
            if (output.Length == 0) return ToolOutcome.Fail("output is required, like cover.png");
            List<string> from = new List<string>();
            ToolOutcome fail;
            foreach (string f in Strings(a, "from")) { string full = Input(ctx, f, out fail); if (full == null) return fail; from.Add(full); }
            if (size.Length == 0) size = "1K";
            string asked = size;
            PictureModel m = PictureModels.Pick(all, wanted, from.Count > 0, B(a, "transparent", false), size);
            if (m == null) return ToolOutcome.Fail(wanted.Length > 0 ? "there is no picture model \"" + wanted + "\"; model: list shows them" : "OpenRouter offers no picture model that can do this right now");
            if (from.Count > 0 && !m.Edits) return ToolOutcome.Fail(m.Name + " only makes new pictures and can't start from one");
            if (m.References > 0 && from.Count > m.References) from.RemoveRange(m.References, from.Count - m.References);
            List<object> given = new List<object>();
            double k = 1;
            for (int i = 0; i < from.Count; i++)
            {
                try
                {
                    using (Studio s = new Studio(Picture.Load(from[i]), delegate(string n) { return n; }, null, ctx.Ct))
                    {
                        if (i == 0) k = (double)s.W / s.H;
                        if (Math.Max(s.W, s.H) > 2048) s.Do("fit 2048 2048");
                        using (Picture p = new Picture(s.Finish()))
                        {
                            bool clear = p.Info().IndexOf("transparent", StringComparison.Ordinal) >= 0;
                            given.Add(Json.O("type", "image_url", "image_url", Json.O("url", "data:image/" + (clear ? "png" : "jpeg") + ";base64," + Convert.ToBase64String(p.Encode(clear ? ".png" : ".jpg", 92)))));
                        }
                    }
                }
                catch (Exception e) { return ToolOutcome.Fail("could not open " + Path.GetFileName(from[i]) + ": " + Problem(e)); }
            }
            Match ratio = Regex.Match(shape, @"^(\d+(?:\.\d+)?):(\d+(?:\.\d+)?)$");
            if (ratio.Success) k = double.Parse(ratio.Groups[1].Value, CultureInfo.InvariantCulture) / double.Parse(ratio.Groups[2].Value, CultureInfo.InvariantCulture);
            string form = Nearest(m.Shapes, ratio.Success ? shape : "", k);
            Match given2 = Regex.Match(form ?? "", @"^(\d+(?:\.\d+)?):(\d+(?:\.\d+)?)$");
            double f2 = given2.Success ? double.Parse(given2.Groups[1].Value, CultureInfo.InvariantCulture) / double.Parse(given2.Groups[2].Value, CultureInfo.InvariantCulture) : k, lost = f2 > k ? (1 - k / f2) / 2 : (1 - f2 / k) / 2;
            string told = prompt;
            if (ratio.Success && lost > 0.005) told += "\n\nFraming: afterwards " + Math.Ceiling(lost * 100) + " percent is cut off " + (f2 > k ? "on the left and as much on the right" : "at the top and as much at the bottom") + ". Everything that matters stays well inside that, only background runs to those edges.";
            size = PictureModels.Closest(m, size);
            int count = Math.Max(1, Math.Min(4, I(a, "count", 1)));
            bool high = m.Sizes.Count == 0 && size != "1K" && m.Qualities.Contains("high");
            double price = PictureModels.Price(m, size, high, from.Count, ctx.Ct);
            PermissionAsk ask = new PermissionAsk();
            ask.Kind = "web";
            ask.Prose = true;
            ask.Title = (from.Count > 0 ? "Change a picture with " : count == 1 ? "Make a picture with " : "Make " + count + " pictures with ") + m.Name;
            ask.Detail = prompt.Length > 900 ? prompt.Substring(0, 900) + " ..." : prompt;
            ask.Key = "picture:" + m.Id;
            ask.Where = "OpenRouter, " + m.Maker;
            ask.Reason = "Costs about " + PictureModels.Money(price * count) + " from your OpenRouter credits" + (from.Count > 0 ? ", and " + (from.Count == 1 ? Path.GetFileName(from[0]) + " goes" : from.Count + " pictures go") + " to " + m.Maker : "") + ".";
            if (!ctx.Approve(ask)) { ToolOutcome d = ToolOutcome.Fail("The user did not want this picture made. Do without it: a photograph, or type and colour."); d.Denied = true; return d; }
            string first = Output(ctx, Path.GetExtension(output).Length == 0 ? output + ".png" : output, null, out fail);
            if (first == null) return fail;
            List<string> made = new List<string>();
            double cost = 0;
            ToolOutcome o = ToolOutcome.Ok("", "");
            string wrong = null, soft = null, about = (S(a, "description") ?? "").Trim().TrimEnd('.');
            for (int turn = 0; made.Count < count && turn < count; turn++)
            {
                if (ctx.Ui != null) ctx.Ui.Phase((count > 1 ? "Making picture " + (made.Count + 1) + " of " + count : "Making a picture") + (about.Length > 0 ? ": " + about : ""));
                Dictionary<string, object> body = Json.O("model", m.Id, "prompt", told);
                if (form != null) body["aspect_ratio"] = form;
                if (m.Sizes.Count > 0) body["resolution"] = size;
                if (m.Qualities.Contains("medium")) body["quality"] = high ? "high" : "medium";
                if (m.Most > 1 && count - made.Count > 1) body["n"] = Math.Min(m.Most, count - made.Count);
                if (B(a, "transparent", false) && m.Clear) { body["background"] = "transparent"; if (m.Formats.Contains("png")) body["output_format"] = "png"; }
                if (given.Count > 0) body["input_references"] = given;
                HttpResult r = PictureModels.Make(body, ctx.Ct);
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                Dictionary<string, object> got = r.Status == 200 ? Json.TryParse(r.Text ?? "") as Dictionary<string, object> : null;
                List<object> data = got == null ? null : Json.List(got, "data");
                if (data == null || data.Count == 0)
                {
                    object e = null, inner = null;
                    Dictionary<string, object> bad = Json.TryParse(r.Text ?? "") as Dictionary<string, object>;
                    if (bad != null) bad.TryGetValue("error", out e);
                    Dictionary<string, object> why = e as Dictionary<string, object>;
                    if (why != null) why.TryGetValue("message", out inner);
                    string said = inner as string ?? r.Error ?? "HTTP " + r.Status;
                    wrong = r.Status == 401 ? "the OpenRouter key was rejected; the user can check it in Settings > Models" : r.Status == 402 ? "there are not enough OpenRouter credits: " + said : r.Status == 200 ? m.Name + " gave no picture back. It may not want to draw this; describe it differently" : said;
                    break;
                }
                object u;
                Dictionary<string, object> usage = got.TryGetValue("usage", out u) ? u as Dictionary<string, object> : null;
                object c;
                double paid;
                if (usage != null && usage.TryGetValue("cost", out c) && c != null && double.TryParse(Convert.ToString(c, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out paid)) { cost += paid; PictureModels.Paid(m, size, paid / data.Count); }
                foreach (object d in data)
                {
                    if (made.Count >= count) break;
                    string b64 = Json.Str(d, "b64_json"), kind = Json.Str(d, "media_type") ?? "image/png";
                    if (string.IsNullOrEmpty(b64)) continue;
                    byte[] raw = Convert.FromBase64String(b64);
                    string to = made.Count == 0 ? first : Path.Combine(Path.GetDirectoryName(first), Path.GetFileNameWithoutExtension(first) + "-" + (made.Count + 1) + Path.GetExtension(first));
                    if (made.Count > 0) { string deny = ctx.CheckWrite(to, "Create a file"); if (deny != null) break; ctx.Changes.Before(to); }
                    string ext = Path.GetExtension(to).ToLowerInvariant(), own = kind.IndexOf("jpeg", StringComparison.OrdinalIgnoreCase) >= 0 ? ".jpg" : kind.IndexOf("webp", StringComparison.OrdinalIgnoreCase) >= 0 ? ".webp" : ".png";
                    try
                    {
                        bool same;
                        using (Picture p = Cut(Picture.FromBytes(raw, own), ratio.Success ? shape : "", wide, tall, ctx.Ct, out same, ref soft))
                        {
                            File.WriteAllBytes(to, same && (own == ext || own == ".jpg" && ext == ".jpeg") ? raw : ext == ".webp" ? WebPicture.Encode(ctx, p, 90) : p.Encode(ext, 94));
                            made.Add(to);
                            if (from.Count > 0) ctx.Session.MadeFrom(to, from[0]);
                            if (ctx.Cfg.Vision) { if (o.Images == null) o.Images = new List<ImageData>(); if (o.Images.Count < 4) using (Bitmap flat = p.OnChecks()) o.Images.Add(ImageTools.Encode(flat, count > 1 ? 900 : 1400)); }
                            if (made.Count == 1) o.Text = p.Width + "x" + p.Height;
                        }
                    }
                    catch (Exception e) { wrong = "the picture could not be saved: " + Problem(e); }
                }
            }
            if (ctx.Ui != null) ctx.Ui.Phase("");
            if (made.Count == 0) return ToolOutcome.Fail(wrong ?? "no picture came back");
            StringBuilder sb = new StringBuilder("Saved ");
            for (int i = 0; i < made.Count; i++) sb.Append(i > 0 ? ", " : "").Append(Rel(ctx, made[i]));
            sb.Append(" (").Append(o.Text).Append(" pixels), made with ").Append(m.Name).Append(cost > 0 ? " for " + PictureModels.Money(cost) : "").Append('.');
            if (soft != null) sb.Append("\n").Append(m.Name).Append(" gave only ").Append(soft).Append(" pixels of it, so it was made bigger and looks softer.");
            int across = 0;
            foreach (Match n in Regex.Matches(o.Text, @"\d+")) across = Math.Max(across, int.Parse(n.Value));
            if (wide == 0 && across * 1.3 < PictureModels.Edge(asked))
            {
                PictureModel big = null;
                foreach (PictureModel q in all) if (q != m && q.Sizes.Contains(asked) && PictureModels.Trusted(q) && PictureModels.Newer(q, big)) big = q;
                sb.Append("\nThat is smaller than the ").Append(asked).Append(" you asked for").Append(m.Sizes.Count == 0 ? "; this model has no choice of size" : "").Append(". image with enlarge makes it bigger").Append(big != null ? ", " + big.Name + " (" + big.Id + ") draws " + asked + " itself" : "").Append('.');
            }
            if (wrong != null) sb.Append("\nNot all came out: ").Append(wrong).Append('.');
            if (B(a, "transparent", false) && !m.Clear) sb.Append("\n").Append(m.Name).Append(" can't leave the background out; image with cutout does it.");
            sb.Append("\nLook at it like a stranger: hands, eyes, writing, straight things that bend, shadows from two sides, things that melt into each other. If something is wrong, say exactly that in the next prompt, or give this picture as from and ask for the one change. A cover, a poster or anything else with words on it: design with headline, this picture, format (like 3000x3000) and path sets them into it. Tell the user that it was made with a picture model.");
            o.Text = sb.ToString();
            o.Paths = made;
            o.Summary = made.Count == 1 ? "Made " + Path.GetFileName(made[0]) : "Made " + made.Count + " pictures";
            return o;
        }
    }
}
