using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    static class Hosts
    {
        sealed class Host { public string Name = "", Tag = ""; public double In, Out, Read; public double Typical { get { return 1500 * In + 28500 * Read + 300 * Out; } } }
        sealed class Book { public List<Host> All = new List<Host>(); public DateTime Asked; public bool Busy; }
        sealed class Run { public readonly List<double> Waits = new List<double>(); public DateTime Last, SlowUntil; public double Was; }

        static readonly object gate = new object();
        static readonly Dictionary<string, Book> books = new Dictionary<string, Book>(StringComparer.Ordinal);
        static readonly Dictionary<string, Run> runs = new Dictionary<string, Run>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> at = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, DateTime> off = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        public static Func<DateTime> Now = delegate { return DateTime.UtcNow; };
        public static Func<string, string> Fetch = delegate(string model)
        {
            HttpResult r = Http.Get(ModelCatalog.OpenRouterBase + "/models/" + model + "/endpoints", new Dictionary<string, string>(), 8000, new CancelToken());
            return r.Ok ? r.Text : null;
        };

        static string Plain(string model) { int cut = (model ?? "").IndexOf(':'); return cut > 0 ? model.Substring(0, cut) : model ?? ""; }

        static Book BookOf(string model)
        {
            Book b;
            if (!books.TryGetValue(model, out b)) books[model] = b = new Book();
            if (!b.Busy && (Now() - b.Asked).TotalHours > (b.All.Count > 0 ? 12 : 0.5))
            {
                b.Busy = true;
                b.Asked = Now();
                Book mine = b;
                ThreadPool.QueueUserWorkItem(delegate { Learn(model, mine); });
            }
            return b;
        }

        static void Learn(string model, Book b)
        {
            List<Host> l = new List<Host>();
            try { l = Read(Fetch(model)); }
            catch (Exception) { }
            lock (gate) { if (l.Count > 0) b.All = l; b.Busy = false; }
        }

        static double Price(object o, string key)
        {
            object v = Json.Get(o, "pricing", key);
            double d;
            if (v is double) return (double)v;
            return double.TryParse(v as string ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : -1;
        }

        static List<Host> Read(string json)
        {
            List<Host> l = new List<Host>();
            object root = Json.TryParse(json ?? "");
            List<object> all = Json.List(root, "data", "endpoints") ?? Json.List(root, "endpoints");
            if (all == null) return l;
            foreach (object o in all)
            {
                Host h = new Host { Name = Json.Str(o, "provider_name") ?? "", Tag = Json.Str(o, "tag") ?? "", In = Price(o, "prompt"), Out = Price(o, "completion"), Read = Price(o, "input_cache_read") };
                if (h.Name.Length == 0 || h.Tag.Length == 0 || h.In < 0 || h.Out < 0) continue;
                if (h.Read < 0) h.Read = h.In;
                l.Add(h);
            }
            return l;
        }

        static double Middle(List<double> l)
        {
            if (l.Count == 0) return 0;
            List<double> s = new List<double>(l);
            s.Sort();
            return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
        }

        static bool Choice(Book b)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Host h in b.All) names.Add(h.Name);
            return names.Count >= 4 && Middle(b.All.ConvertAll(delegate(Host h) { return h.In; })) <= 1e-6;
        }

        static Host Which(Book b, string name, int input, int cached, int output, double cost)
        {
            Host best = null;
            double near = double.MaxValue;
            foreach (Host h in b.All)
            {
                if (!string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                int read = Math.Max(0, Math.Min(cached, input));
                double off1 = cost > 0 ? Math.Abs(cost - ((input - read) * h.In + read * h.Read + output * h.Out)) : h.Typical;
                if (off1 < near) { near = off1; best = h; }
            }
            return best;
        }

        static bool Slow(string model, string tag) { Run r; return runs.TryGetValue(model + "|" + tag, out r) && r.SlowUntil > Now(); }

        static List<string> SlowOnes(string model, Book b)
        {
            List<string> l = new List<string>();
            foreach (Host h in b.All) if (Slow(model, h.Tag) && !l.Contains(h.Tag)) l.Add(h.Tag);
            return l;
        }

        static string Best(string model, Book b, bool any)
        {
            double usual = Math.Max(1e-12, Middle(b.All.ConvertAll(delegate(Host h) { return h.Typical; }))), least = double.MaxValue;
            string best = null;
            foreach (Host h in b.All)
            {
                Run r;
                if (!runs.TryGetValue(model + "|" + h.Tag, out r) || (Now() - r.Last).TotalHours > 3) continue;
                double wait = any && r.Waits.Count < 3 ? r.Was : r.Waits.Count < 3 ? double.MaxValue : Middle(r.Waits), dear = h.Typical / usual;
                if (wait <= 0 && any || wait == double.MaxValue || !any && (r.SlowUntil > Now() || wait > 0.8) || dear > 2) continue;
                double score = wait + 0.25 * (dear - 1);
                if (score < least) { least = score; best = h.Tag; }
            }
            return best;
        }

        public static Dictionary<string, object> Route(string model, string session)
        {
            model = Plain(model);
            lock (gate)
            {
                DateTime until;
                if (off.TryGetValue(model, out until) && until > Now()) return null;
                Book b = BookOf(model);
                if (!Choice(b)) return null;
                string mine;
                if (!string.IsNullOrEmpty(session) && at.TryGetValue(session + "|" + model, out mine) && !Slow(model, mine)) return Json.O("order", Json.A(mine));
                List<string> slow = SlowOnes(model, b);
                string best = Best(model, b, slow.Count >= 4);
                if (best != null) return Json.O("order", Json.A(best));
                Dictionary<string, object> r = Json.O("preferred_max_latency", Json.O("p50", 1.0, "p90", 2.5));
                if (slow.Count > 0)
                {
                    List<object> not = new List<object>();
                    foreach (string t in slow) { string base0 = t.IndexOf('/') > 0 ? t.Substring(0, t.IndexOf('/')) : t; if (!not.Contains(base0)) not.Add(base0); }
                    r["ignore"] = not;
                }
                return r;
            }
        }

        public static void Note(string model, string session, string name, double wait, int input, int cached, int output, double cost)
        {
            if (string.IsNullOrEmpty(name) || input <= 0) return;
            model = Plain(model);
            lock (gate)
            {
                Book b;
                if (!books.TryGetValue(model, out b) || !Choice(b)) return;
                Host h = Which(b, name, input, cached < 0 ? input : cached, output, cost);
                if (h == null) return;
                if (at.Count > 400) at.Clear();
                string key = session + "|" + model;
                if (!string.IsNullOrEmpty(session)) at[key] = h.Tag;
                if (wait <= 0 || cached >= 0 && input > 6000 && cached < input * 0.6) return;
                Run r;
                if (!runs.TryGetValue(model + "|" + h.Tag, out r)) runs[model + "|" + h.Tag] = r = new Run();
                r.Last = Now();
                r.Waits.Add(Math.Max(0.05, wait - input * 8e-6));
                if (r.Waits.Count > 12) r.Waits.RemoveAt(0);
                if (r.Waits.Count < 3) return;
                double m = Middle(r.Waits.GetRange(Math.Max(0, r.Waits.Count - 4), Math.Min(4, r.Waits.Count)));
                r.Was = m;
                if (m <= 0.9 || (m - 0.4) * 10 <= 1 + input / 15000.0 || SlowOnes(model, b).Count >= 4) return;
                r.SlowUntil = Now().AddMinutes(40);
                r.Waits.Clear();
                if (!string.IsNullOrEmpty(session)) at.Remove(key);
            }
        }

        public static bool Stop(string model)
        {
            model = Plain(model);
            lock (gate)
            {
                DateTime until;
                if (off.TryGetValue(model, out until) && until > Now()) return false;
                off[model] = Now().AddHours(6);
                return true;
            }
        }
    }
}
