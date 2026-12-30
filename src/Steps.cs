using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class UseStep
    {
        public string Do = "", Value = "", Ref = "", Words = "", Into = "", ToRef = "", ToWords = "";
        public bool At, ToAt, HasInto;
        public double X, Y, ToX, ToY, Seconds = -1;
        public Dictionary<string, object> A = new Dictionary<string, object>();
        public UseStep Swap(string old, string now)
        {
            UseStep c = (UseStep)MemberwiseClone();
            if (c.Ref == old) c.Ref = now;
            if (c.Words == old) c.Words = now;
            if (c.Into == old) c.Into = now;
            if (c.ToRef == old) c.ToRef = now;
            if (c.ToWords == old) c.ToWords = now;
            return c;
        }

        public bool Maybe { get { return StepReader.Yes(A, "if_there") || StepReader.Yes(A, "optional") || StepReader.Yes(A, "if_present") || StepReader.Yes(A, "if_shown"); } }

        public string Name(string way)
        {
            string r = Ref.Length > 0 ? Ref : At ? Num(X) + "," + Num(Y) : Words.Length > 0 ? "\u201C" + StepReader.Cut(Words, 40) + "\u201D" : "";
            switch (Do)
            {
                case "open": return Value == "back" ? "Go back" : Value == "forward" ? "Go forward" : Value == "reload" ? "Reload" : "Open " + (way == "app" ? StepReader.Cut(Value, 40) : WebFetchTool.Host(Value));
                case "click":
                    string b = Json.Str(A, "button") ?? "";
                    return (b == "right" ? "Right-click " : StepReader.Yes(A, "double") || Json.Num(A, "clicks") == 2 ? "Double-click " : "Click ") + r;
                case "type": return Into.Length > 0 ? "Type into " + (StepReader.IsRef(Into) != null ? StepReader.IsRef(Into) : "\u201C" + StepReader.Cut(Into, 30) + "\u201D") : "Type \u201C" + StepReader.Cut(Value, 30) + "\u201D";
                case "key": return (Json.Num(A, "hold_ms") > 0 ? "Hold " : "Press ") + StepReader.Cut(Value, 40);
                case "scroll": return "Scroll " + (r.Length > 0 && Value.Length == 0 ? "to " + r : Value);
                case "hover": return "Hover over " + r;
                case "size": return Value == "normal" || Value == "reset" || Value == "desktop" ? "Back to the normal size" : "Show it at " + (Value == "mobile" ? "phone" : Value) + " size";
                case "drag": return At && ToAt || Ref.Length > 0 && (ToRef.Length > 0 || ToAt) ? way == "app" ? "Draw or drag with the mouse" : "Drag with the mouse" : "Drag " + r + " to " + (ToRef.Length > 0 ? ToRef : ToAt ? Num(ToX) + "," + Num(ToY) : "\u201C" + StepReader.Cut(ToWords, 30) + "\u201D");
                case "upload": return "Upload " + StepReader.Cut(Value.Substring(Math.Max(Value.LastIndexOf('/'), Value.LastIndexOf('\\')) + 1), 48);
                case "wait": return Seconds >= 0 && Words.Length == 0 ? "Wait " + Seconds.ToString("0.#", CultureInfo.InvariantCulture) + " s" : "Wait for \u201C" + StepReader.Cut(Words, 40) + "\u201D";
                case "gone": return "Wait until \u201C" + StepReader.Cut(Words, 40) + "\u201D is gone";
                case "close": return "Close it";
            }
            return Do;
        }

        static string Num(double d) { return d.ToString("0", CultureInfo.InvariantCulture); }
    }

    static class StepReader
    {
        public const int Most = 40;
        static readonly string[] Order = { "open", "hover", "click", "drag", "type", "upload", "key", "scroll", "size", "wait", "gone", "close" };
        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>(StringComparer.Ordinal);

        static StepReader()
        {
            Put("open", "open", "goto", "go_to", "navigate", "navigate_to", "visit", "url", "load", "launch", "start", "browse", "go", "address");
            Put("click", "click", "tap", "left_click", "press_button", "double_click", "doubleclick", "dblclick", "right_click", "rightclick", "context_click", "middle_click", "check", "uncheck", "tick", "toggle", "mouse_click");
            Put("type", "type", "fill", "write", "enter_text", "type_text", "input", "select", "choose", "set", "set_value", "select_option", "fill_in");
            Put("key", "key", "keys", "press", "press_key", "hotkey", "shortcut", "keypress", "send_keys", "keyboard");
            Put("scroll", "scroll", "scroll_to", "scroll_down", "scroll_up", "wheel");
            Put("hover", "hover", "mouse_move", "move_mouse", "mouse_over", "point");
            Put("drag", "drag", "drag_and_drop", "drag_drop", "drag_to", "swipe");
            Put("upload", "upload", "attach", "upload_file", "attach_file", "set_file");
            Put("wait", "wait", "sleep", "pause", "wait_for", "delay", "wait_until", "wait_seconds");
            Put("gone", "gone", "wait_gone", "until_gone", "wait_until_gone");
            Put("close", "close", "quit");
            Put("size", "size", "viewport", "resize", "device", "emulate", "view_as");
            Put("open", "back", "forward", "reload", "refresh", "go_back", "go_forward");
        }

        static void Put(string kind, params string[] names) { foreach (string n in names) if (!Kinds.ContainsKey(n)) Kinds[n] = kind; }

        public static string Cut(string s, int most)
        {
            string t = Regex.Replace(s ?? "", @"\s+", " ").Trim();
            return t.Length > most ? t.Substring(0, most - 1).TrimEnd() + "\u2026" : t;
        }

        public static bool Yes(Dictionary<string, object> a, string key)
        {
            object v;
            if (a == null || !a.TryGetValue(key, out v) || v == null) return false;
            if (v is bool) return (bool)v;
            if (v is double) return (double)v != 0;
            string s = (v as string ?? "").Trim().ToLowerInvariant();
            return s == "true" || s == "yes" || s == "1" || s == "on";
        }

        static readonly Regex RefForm = new Regex(@"^\[?\s*(?:ref\s*[=:]\s*)?([ea]\d{1,5})\s*\]?$|^\[([ea]\d{1,5})\s[^\]]*\]$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string IsRef(string s)
        {
            Match m = RefForm.Match((s ?? "").Trim());
            return !m.Success ? null : (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToLowerInvariant();
        }

        static readonly Regex Spot = new Regex(@"^\s*[\[(]?\s*(?:x\s*[=:]\s*)?(-?\d+(?:\.\d+)?)\s*[,;\s]\s*(?:y\s*[=:]\s*)?(-?\d+(?:\.\d+)?)\s*[\])]?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool Point(object v, out double x, out double y)
        {
            x = y = 0;
            List<object> l = v as List<object>;
            if (l != null) return l.Count >= 2 && Number(l[0], out x) && Number(l[1], out y);
            Dictionary<string, object> d = v as Dictionary<string, object>;
            if (d != null) return Number(Json.Get(d, "x"), out x) && Number(Json.Get(d, "y"), out y);
            Match m = Spot.Match(v as string ?? "");
            return m.Success && Number(m.Groups[1].Value, out x) && Number(m.Groups[2].Value, out y);
        }

        static bool Number(object v, out double d)
        {
            d = 0;
            if (v is double) { d = (double)v; return true; }
            return v is string && double.TryParse(((string)v).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        }

        static string Text(object v)
        {
            if (v == null) return "";
            string s = v as string;
            if (s != null) return s;
            if (v is double) return ((double)v).ToString(CultureInfo.InvariantCulture);
            if (v is bool) return (bool)v ? "true" : "false";
            List<object> l = v as List<object>;
            return l != null ? string.Join(" ", l.ConvertAll(Text).ToArray()) : Json.Write(v);
        }

        static object First(Dictionary<string, object> d, params string[] keys)
        {
            object v;
            foreach (string k in keys) if (d.TryGetValue(k, out v) && v != null && !(v is string && ((string)v).Length == 0)) return v;
            return null;
        }

        public static List<UseStep> Read(Dictionary<string, object> args, out string wrong)
        {
            wrong = null;
            List<UseStep> l = new List<UseStep>();
            object raw = null;
            if (args != null)
            {
                foreach (string k in new[] { "steps", "actions", "step", "action", "do" }) if (raw == null) args.TryGetValue(k, out raw);
                if (raw == null || raw is string && !(((string)raw).TrimStart().StartsWith("[") || ((string)raw).TrimStart().StartsWith("{")) && args.Count > 1 && Kinds.ContainsKey(((string)raw).Trim().ToLowerInvariant()))
                {
                    foreach (string k in args.Keys) if (Kinds.ContainsKey(k)) { raw = args; break; }
                    if (raw is string) raw = args;
                }
            }
            if (raw == null) return l;
            if (raw is string)
            {
                string s = ((string)raw).Trim();
                object parsed = s.StartsWith("[") || s.StartsWith("{") ? Json.TryParse(s) : null;
                if (parsed == null && s.StartsWith("{")) parsed = Json.TryParse("[" + s + "]");
                if (parsed != null) raw = parsed;
                else
                {
                    List<object> lines = new List<object>();
                    foreach (string line in s.Split('\n')) if (line.Trim().Length > 0) lines.Add(line.Trim());
                    raw = lines;
                }
            }
            List<object> list = raw as List<object>;
            if (list == null) { list = new List<object>(); list.Add(raw); }
            for (int i = 0; i < list.Count; i++)
            {
                object o = list[i];
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null && o is string)
                {
                    string s = ((string)o).Trim();
                    d = s.StartsWith("{") ? Json.TryParse(s) as Dictionary<string, object> : null;
                    if (d == null) d = Said(s);
                }
                if (d == null) { wrong = "step " + (i + 1) + " can't be read. Each step is an object such as {\"click\": \"Search\"}."; return l; }
                string bad = One(d, l);
                if (bad != null) { wrong = "step " + (i + 1) + " " + bad; return l; }
                if (l.Count > Most) { wrong = "that is more than " + Most + " steps. Send the first " + Most + ", then the rest."; return l; }
            }
            return l;
        }

        static Dictionary<string, object> Said(string s)
        {
            Match m = Regex.Match(s, @"^\s*(?:\d+[.)]\s*)?([A-Za-z_]+)\s*:?\s*(.*)$", RegexOptions.Singleline | RegexOptions.CultureInvariant);
            if (!m.Success) return null;
            string verb = m.Groups[1].Value.ToLowerInvariant(), rest = m.Groups[2].Value.Trim();
            if (!Kinds.ContainsKey(verb)) return null;
            Dictionary<string, object> d = new Dictionary<string, object>();
            Match into = Kinds[verb] == "type" ? Regex.Match(rest, @"^(.*)\s+(?:in|into|in to)\s+(\S.*)$", RegexOptions.Singleline | RegexOptions.CultureInvariant) : Match.Empty;
            if (into.Success) { d[verb] = Bare(into.Groups[1].Value); d["into"] = Bare(into.Groups[2].Value); }
            else d[verb] = Bare(rest);
            return d;
        }

        static string Bare(string s)
        {
            string t = s.Trim();
            return t.Length > 1 && (t[0] == '"' && t[t.Length - 1] == '"' || t[0] == '\'' && t[t.Length - 1] == '\'' || t[0] == '\u201C') ? t.Substring(1, t.Length - 2) : t;
        }

        static readonly string[] Looks = { "find", "look", "part", "links", "zoom", "read", "snapshot", "reason" };
        static readonly string[] Fields = { "into", "ref", "in", "field", "element", "target", "selector", "label", "on", "field_ref", "field_name", "field_label", "enter_into", "type_into", "to", "placeholder", "box" };

        public static Dictionary<string, object> Lift(Dictionary<string, object> args)
        {
            object raw;
            if (args == null || !args.TryGetValue("steps", out raw) || !(raw is List<object>)) return args;
            Dictionary<string, object> c = null;
            foreach (object o in (List<object>)raw)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                foreach (string k in new[] { "find", "look", "part", "links", "zoom" })
                    if (d.ContainsKey(k) && d[k] != null && !(c ?? args).ContainsKey(k)) { if (c == null) c = new Dictionary<string, object>(args); c[k] = d[k]; }
            }
            return c ?? args;
        }

        static readonly string[] Hints = { "ref", "target", "element", "selector", "url", "direction", "text", "key", "keys", "coordinate", "x", "value", "seconds", "path", "from", "to", "on" };

        static string One(Dictionary<string, object> given, List<UseStep> l)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> kv in given) d[ToolAliases.Norm(kv.Key)] = kv.Value;
            object inner = First(d, "args", "arguments", "parameters", "params", "input_args");
            if (inner is Dictionary<string, object>) foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)inner) if (!d.ContainsKey(ToolAliases.Norm(kv.Key))) d[ToolAliases.Norm(kv.Key)] = kv.Value;
            if (First(d, "into") == null) foreach (string k in new List<string>(d.Keys)) if ((k.IndexOf("into", StringComparison.Ordinal) >= 0 || k.IndexOf("field", StringComparison.Ordinal) >= 0) && !Kinds.ContainsKey(k) && !(d[k] is bool) && Text(d[k]).Trim().Length > 0) { d["into"] = d[k]; break; }
            if (d.Count > 0 && new List<string>(d.Keys).TrueForAll(delegate(string k) { return Array.IndexOf(Looks, k) >= 0; })) return null;
            string verb = null;
            foreach (string k in new[] { "action", "do", "op", "operation", "tool", "name", "kind", "step", "command", "type" })
            {
                object v;
                if (verb != null || !d.TryGetValue(k, out v) || !(v is string)) continue;
                string w = ToolAliases.Norm((string)v);
                if (w.StartsWith("browser_", StringComparison.Ordinal)) w = w.Substring(8); else if (w.StartsWith("app_", StringComparison.Ordinal)) w = w.Substring(4);
                if (!Kinds.ContainsKey(w)) continue;
                if (k == "type" && (d.ContainsKey("into") || !Array.Exists(Hints, delegate(string h) { return h != "text" && d.ContainsKey(h) || h == "text" && d.ContainsKey(h) && Kinds[w] != "type"; }))) continue;
                verb = w;
                d.Remove(k);
            }
            List<KeyValuePair<string, object>> todo = new List<KeyValuePair<string, object>>();
            if (verb != null)
            {
                string kind = Kinds[verb];
                object v = kind == "open" ? First(d, "url", "address", "value", "target", "path", "name", "app") : kind == "click" || kind == "hover" ? First(d, "ref", "target", "element", "selector", "on", "coordinate", "coordinates", "position", "text", "words", "value", "label")
                         : kind == "type" ? First(d, "text", "value", "content", "string", "option") : kind == "key" ? First(d, "key", "keys", "value", "text", "combo") : kind == "scroll" ? First(d, "direction", "value", "to", "ref", "target", "element")
                         : kind == "drag" ? First(d, "from", "ref", "start", "source", "element", "from_ref") : kind == "upload" ? First(d, "path", "file", "files", "value") : First(d, "seconds", "time", "value", "text", "words", "for", "ms", "until", "target", "ref");
                if (v == null && (kind == "click" || kind == "hover") && d.ContainsKey("x")) v = new List<object> { First(d, "x"), First(d, "y") };
                todo.Add(new KeyValuePair<string, object>(verb, v));
            }
            else
                foreach (string kind in Order)
                    foreach (KeyValuePair<string, object> kv in new Dictionary<string, object>(d))
                    {
                        string of;
                        if (!Kinds.TryGetValue(kv.Key, out of) || of != kind || kv.Value is bool && !(bool)kv.Value) continue;
                        if (kv.Key == "input" && d.ContainsKey("type") || kv.Key == "set" && d.ContainsKey("type")) continue;
                        todo.Add(kv);
                        d.Remove(kv.Key);
                    }
            if (todo.Count == 0)
            {
                object r = First(d, "ref", "target", "element"), t = First(d, "text", "value");
                if (Yes(d, "enter") || Yes(d, "submit") || Yes(d, "press_enter")) todo.Add(new KeyValuePair<string, object>("key", "Enter"));
                else if (t != null) todo.Add(new KeyValuePair<string, object>("type", t));
                else if (r != null) todo.Add(new KeyValuePair<string, object>("click", r));
                else return "has no action I know. A step is one of: open, click, type, key, scroll, hover, drag, upload, wait, gone, close.";
            }
            int typing = todo.FindIndex(delegate(KeyValuePair<string, object> k) { return Kinds[k.Key] == "type"; }), clicking = todo.FindIndex(delegate(KeyValuePair<string, object> k) { return Kinds[k.Key] == "click"; });
            if (typing >= 0 && clicking >= 0 && First(d, Fields) == null && !(todo[clicking].Value is bool)) { d["into"] = todo[clicking].Value; todo.RemoveAt(clicking); }
            int keyed = todo.FindIndex(delegate(KeyValuePair<string, object> k) { return Kinds[k.Key] == "key"; });
            if (typing >= 0 && keyed >= 0 && Regex.IsMatch(Text(todo[keyed].Value), "^(enter|return)$", RegexOptions.IgnoreCase)) { d["enter"] = true; todo.RemoveAt(keyed); }
            foreach (KeyValuePair<string, object> kv in todo)
            {
                UseStep s = new UseStep { Do = Kinds[kv.Key], A = d };
                string bad = Fill(s, kv.Key, kv.Value, d);
                if (bad != null) return bad;
                l.Add(s);
            }
            return null;
        }

        static string Fill(UseStep s, string verb, object v, Dictionary<string, object> d)
        {
            string t = Text(v).Trim();
            if (v is bool) t = "";
            switch (s.Do)
            {
                case "open":
                    s.Value = verb == "back" || verb == "go_back" ? "back" : verb == "forward" || verb == "go_forward" ? "forward" : verb == "reload" || verb == "refresh" ? "reload" : t;
                    return s.Value.Length == 0 ? "opens nothing: give the address" : null;
                case "click":
                case "hover":
                case "drag":
                    if (verb == "double_click" || verb == "doubleclick" || verb == "dblclick") s.A = With(d, "double", true);
                    if (verb == "right_click" || verb == "rightclick" || verb == "context_click") s.A = With(d, "button", "right");
                    if (verb == "middle_click") s.A = With(d, "button", "middle");
                    if (t.Length == 0) { v = First(d, "ref", "on", "target", "element", "text", "at", "coordinate"); t = Text(v).Trim(); if (t.Length == 0 && d.ContainsKey("x")) v = new List<object> { First(d, "x"), First(d, "y") }; }
                    s.Ref = IsRef(t) ?? "";
                    if (s.Ref.Length == 0 && Point(v, out s.X, out s.Y)) s.At = true;
                    if (s.Ref.Length == 0 && !s.At) s.Words = Bare(t);
                    if (s.Ref.Length == 0 && !s.At && s.Words.Length == 0 && !d.ContainsKey("points")) return "says " + s.Do + " but not what: give a ref, the words it shows, or x,y in the last picture";
                    if (s.Do != "drag") return null;
                    object to = First(d, "to", "onto", "to_ref", "target", "destination", "end", "drop");
                    if (to == null && d.ContainsKey("to_x")) to = new List<object> { First(d, "to_x"), First(d, "to_y") };
                    s.ToRef = IsRef(Text(to)) ?? "";
                    if (s.ToRef.Length == 0 && Point(to, out s.ToX, out s.ToY)) s.ToAt = true;
                    if (s.ToRef.Length == 0 && !s.ToAt) s.ToWords = Bare(Text(to));
                    return s.ToRef.Length == 0 && !s.ToAt && s.ToWords.Length == 0 ? "drags something but doesn't say where: add to" : null;
                case "type":
                    object into = First(d, Fields);
                    string other = Text(First(d, "text", "value"));
                    if (into == null && other.Length > 0 && (IsRef(t) != null || verb == "fill" || verb == "select")) { into = t; v = other; }
                    s.Value = Text(v);
                    s.Into = Text(into).Trim();
                    s.HasInto = s.Into.Length > 0;
                    if (v == null) return "types nothing: give the text";
                    return null;
                case "key":
                    s.Value = v is List<object> ? string.Join("+", ((List<object>)v).ConvertAll(Text).ToArray()) : t;
                    return t.Length == 0 ? "presses nothing: give the key, such as Enter" : null;
                case "scroll":
                    string dir = verb == "scroll_down" ? "down" : verb == "scroll_up" ? "up" : t.ToLowerInvariant();
                    double px;
                    if (Number(v, out px)) { s.A = With(d, "pixels", Math.Abs(px)); dir = px < 0 ? "up" : "down"; }
                    Match both = Regex.Match(dir, @"^(up|down|left|right)\s+(\d+)");
                    if (both.Success) { dir = both.Groups[1].Value; s.A = With(s.A, "pixels", double.Parse(both.Groups[2].Value, CultureInfo.InvariantCulture)); }
                    if (dir == "bottom" || dir == "end") { dir = "down"; s.A = With(s.A, "pixels", 20000.0); }
                    if (dir == "top" || dir == "start") { dir = "up"; s.A = With(s.A, "pixels", 20000.0); }
                    object where = First(d, "in", "on", "ref", "at", "element", "inside");
                    if (where == null && d.ContainsKey("x")) where = new List<object> { First(d, "x"), First(d, "y") };
                    if (dir == "" || dir == "up" || dir == "down" || dir == "left" || dir == "right")
                    {
                        s.Value = dir.Length == 0 ? "down" : dir;
                        if (where == null) return null;
                        s.Ref = IsRef(Text(where)) ?? "";
                        if (s.Ref.Length == 0 && Point(where, out s.X, out s.Y)) s.At = true;
                        if (s.Ref.Length == 0 && !s.At) s.Words = Bare(Text(where));
                        return null;
                    }
                    s.Ref = IsRef(t) ?? "";
                    if (s.Ref.Length == 0) s.Words = Bare(t);
                    return null;
                case "size":
                    Dictionary<string, object> wh = v as Dictionary<string, object> ?? d;
                    List<object> pair = v as List<object>;
                    if (pair != null && pair.Count >= 2) t = Text(pair[0]) + "x" + Text(pair[1]);
                    else if (First(wh, "width", "w") != null) t = Text(First(wh, "width", "w")) + "x" + Text(First(wh, "height", "h") ?? 844.0);
                    else if (Regex.IsMatch(t, @"^\d{3,4}$")) t += "x" + (int.Parse(t, CultureInfo.InvariantCulture) < 600 ? "844" : "1024");
                    s.Value = Regex.Replace(t, @"\s*px\b", "", RegexOptions.IgnoreCase);
                    return s.Value.Length == 0 ? "sizes nothing: give phone, tablet, normal or 360x740" : null;
                case "upload":
                    s.Value = v is List<object> ? string.Join("|", ((List<object>)v).ConvertAll(Text).ToArray()) : t;
                    s.Into = Text(First(d, Fields)).Trim();
                    return s.Value.Length == 0 ? "uploads nothing: give the file's path" : null;
                case "wait":
                case "gone":
                    double secs;
                    Match unit = Regex.Match(t, @"^(\d+(?:[.,]\d+)?)\s*(ms|milliseconds?|s|secs?|seconds?)?$", RegexOptions.IgnoreCase);
                    object limit = First(d, "seconds", "timeout", "up_to", "for");
                    if (unit.Success && s.Do == "wait")
                    {
                        secs = double.Parse(unit.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                        string u = unit.Groups[2].Value.ToLowerInvariant();
                        if (u.StartsWith("m", StringComparison.Ordinal) || u.Length == 0 && secs > 120) secs /= 1000;
                        s.Seconds = Math.Max(0, Math.Min(120, secs));
                        return null;
                    }
                    s.Words = Bare(t);
                    if (s.Do == "wait" && s.Words.Length < 3 && Array.TrueForAll(s.Words.ToCharArray(), delegate(char c) { return ",.;:'\"`{}[]()_-\u060C\u3001\u3002\uFF0C".IndexOf(c) >= 0; })) s.Words = "";
                    if (s.Words.Length == 0) { if (s.Do == "gone") return "waits for nothing: give the words that should go away"; s.Seconds = limit != null && Number(limit, out secs) ? Math.Min(120, secs) : 2; return null; }
                    if (limit != null && Number(limit, out secs)) s.Seconds = Math.Max(1, Math.Min(120, secs));
                    return null;
            }
            return null;
        }

        static Dictionary<string, object> With(Dictionary<string, object> d, string key, object v)
        {
            Dictionary<string, object> c = new Dictionary<string, object>(d);
            c[key] = v;
            return c;
        }

        public static string Label(List<UseStep> l, string way)
        {
            StringBuilder sb = new StringBuilder();
            int shown = 0;
            foreach (UseStep s in l)
            {
                string n = s.Name(way);
                if (shown > 0 && sb.Length + n.Length > 90) break;
                if (shown > 0) { sb.Append(", "); n = char.ToLowerInvariant(n[0]) + n.Substring(1); }
                sb.Append(n);
                shown++;
            }
            if (shown < l.Count) sb.Append(" and ").Append(l.Count - shown).Append(" more");
            return sb.ToString();
        }
    }

    sealed class SeenText
    {
        public string Where = "", Title = "";
        public List<string> Lines = new List<string>();
        public int Whole, Grown, Asked;
        public bool Partly;
        readonly List<KeyValuePair<Msg, int>> told = new List<KeyValuePair<Msg, int>>();
        int given;

        public bool First { get { return given <= 1; } }
        public void Give() { given++; }
        public void Put(Msg m) { told.Add(new KeyValuePair<Msg, int>(m, (m.Text ?? "").Length)); }

        public bool Stands(AgentSession s)
        {
            if (s == null || told.Count == 0 || told.Count != given) return false;
            foreach (KeyValuePair<Msg, int> t in told) if ((t.Key.Text ?? "").Length < t.Value || !s.History.Contains(t.Key)) return false;
            return true;
        }
    }

    static class Since
    {
        public static List<string> Cut(string text)
        {
            List<string> l = new List<string>();
            foreach (string s in (text ?? "").Replace("\r", "").Split('\n')) { string t = s.TrimEnd(); if (t.Length > 0) l.Add(t); }
            return l;
        }

        static readonly Regex Refs = new Regex(@"\[[ea]\d+ ", RegexOptions.CultureInvariant);
        static readonly Regex Word = new Regex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant);

        static readonly Regex FirstRef = new Regex(@"^(?:- |\| )?\[([ea]\d+) ", RegexOptions.CultureInvariant);

        static bool Alike(string a, string b)
        {
            Match p = FirstRef.Match(a), q = FirstRef.Match(b);
            if (p.Success && q.Success && p.Groups[1].Value == q.Groups[1].Value) return true;
            HashSet<string> x = new HashSet<string>(StringComparer.Ordinal), y = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Word.Matches(a)) x.Add(m.Value);
            foreach (Match m in Word.Matches(b)) y.Add(m.Value);
            if (x.Count == 0 || y.Count == 0) return false;
            int same = 0;
            foreach (string s in x) if (y.Contains(s)) same++;
            return same * 2 >= Math.Max(x.Count, y.Count);
        }

        static readonly Regex RowRefs = new Regex(@"^\[[ea]\d+(?: to)?(?: [ea]\d+)+ cells[^\]]*\] ", RegexOptions.CultureInvariant);

        static string Short(string s, int most) { string t = Refs.Replace(RowRefs.Replace(s, ""), "["); return t.Length > most ? t.Substring(0, most - 3).TrimEnd() + "..." : t; }

        static string Calm(string s) { return s.StartsWith("[a", StringComparison.Ordinal) && s.EndsWith(" focused]", StringComparison.Ordinal) ? s.Substring(0, s.Length - 9) + "]" : s; }

        public static string Of(List<string> before, List<string> after, int most) { return Of(before, after, most, false); }

        public static string Of(List<string> before, List<string> after, int most, bool loose)
        {
            List<string> was = before.ConvertAll(Calm), now = after.ConvertAll(Calm);
            if (loose) return Lines(was.ConvertAll(NoRef), now.ConvertAll(NoRef), now, most);
            string focus = after.Find(delegate(string s) { return s.Length > 9 && Calm(s) != s; });
            string news = Lines(was, now, now, most);
            if (news == null || focus == null || before.Contains(focus)) return news;
            if (news.IndexOf(Calm(focus), StringComparison.Ordinal) >= 0) return news.Replace(Calm(focus), focus);
            return news + (news.Length > 0 ? "\n" : "") + "the focus is on " + Calm(focus);
        }

        static string NoRef(string s) { return Refs.Replace(s, "["); }

        static readonly Regex Pick = new Regex(@" selected(?=(?: [a-z]+)*\]$)", RegexOptions.CultureInvariant);

        static bool Picked(string s) { return Pick.IsMatch(s); }

        static string Unpicked(string s) { return Pick.Replace(s, ""); }

        static string Lines(List<string> was, List<string> now, List<string> show, int most)
        {
            int a = 0, b = was.Count, c = now.Count;
            while (a < b && a < c && was[a] == now[a]) a++;
            while (b > a && c > a && was[b - 1] == now[c - 1]) { b--; c--; }
            if (a == b && a == c) return "";
            int n = b - a, m = c - a;
            if ((long)n * m > 6000000) return null;
            int[,] len = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    len[i, j] = was[a + i] == now[a + j] ? len[i + 1, j + 1] + 1 : Math.Max(len[i + 1, j], len[i, j + 1]);
            StringBuilder sb = new StringBuilder();
            int kept = a + was.Count - b + len[0, 0], longest = Math.Max(was.Count, now.Count);
            if (longest > 4 && kept * 3 < longest) return null;
            int p = 0, q = 0;
            string under = null;
            while (p < n || q < m)
            {
                if (p < n && q < m && was[a + p] == now[a + q]) { p++; q++; continue; }
                List<string> gone = new List<string>(), come = new List<string>();
                int at = a + q;
                while (p < n || q < m)
                {
                    if (p < n && q < m && was[a + p] == now[a + q]) break;
                    if (q < m && (p >= n || len[p, q + 1] >= len[p + 1, q])) come.Add(show[a + q++]);
                    else gone.Add(was[a + p++]);
                }
                string head = null;
                for (int i = at - 1; i >= 0 && i > at - 60; i--) if (now[i].StartsWith("#", StringComparison.Ordinal) || now[i].StartsWith("[on top", StringComparison.Ordinal) || now[i].StartsWith("[end of", StringComparison.Ordinal)) { head = now[i]; break; }
                if (head == null || head.StartsWith("[end of", StringComparison.Ordinal)) head = at > 0 ? now[at - 1] : null;
                if (head != null && head != under) { sb.Append("under ").Append(Short(head, 80)).Append('\n'); under = head; }
                int k = 0;
                while (k < gone.Count && k < come.Count && Alike(gone[k], come[k]))
                {
                    int run = 0;
                    bool on = Picked(come[k]);
                    while (k + run < gone.Count && k + run < come.Count && Picked(come[k + run]) == on && Picked(gone[k + run]) != on && Unpicked(gone[k + run]) == Unpicked(come[k + run]) && FirstRef.IsMatch(come[k + run])) run++;
                    if (run < 3) { sb.Append("~ ").Append(come[k]).Append('\n'); k++; continue; }
                    sb.Append("~ ").Append(FirstRef.Match(come[k]).Groups[1].Value).Append(" to ").Append(FirstRef.Match(come[k + run - 1]).Groups[1].Value).Append(on ? " are selected now\n" : " are no longer selected\n");
                    k += run;
                }
                int left = gone.Count - k;
                for (int i = k; i < gone.Count && i < k + (left > 4 ? 2 : 4); i++) sb.Append("- ").Append(Short(gone[i], 90)).Append('\n');
                if (left > 4) sb.Append("- and ").Append(left - 2).Append(" more lines gone\n");
                for (int i = k; i < come.Count; i++) sb.Append("+ ").Append(come[i]).Append('\n');
                if (sb.Length > most) return null;
            }
            return sb.ToString().TrimEnd();
        }
    }
}
