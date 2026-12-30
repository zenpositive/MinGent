using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    partial class EditMediaTool
    {
        sealed class Scene
        {
            public string Kind, Say = "", Image, Second, Page, Script, ScriptFile;
            public Dictionary<string, object> J = new Dictionary<string, object>();
            public List<Dictionary<string, object>> Spots = new List<Dictionary<string, object>>();
            public MediaPlan.Clip Clip;
            public Spoken Voice;
            public double Length, At, Lead, Shows, Goes, Wished;
            public string Name = "", Said, Cut = "cut", Top, Aimed, Speaker, Tone, Web;
            public bool Set, Joined, Quiet;
            public int No;
            public List<Over> Overs = new List<Over>();
            public List<Scene> Beside = new List<Scene>();
            public List<double[]> Zooms = new List<double[]>();
            public List<object> Bleep = new List<object>();
            public List<MediaPlan.Clip> Under;
        }

        sealed class Over
        {
            public Scene Scene;
            public string Page, Said;
            public double At, Length;
            public MediaPlan.Step Step;
            public bool Sync;
        }

        sealed class Layer
        {
            public string Page;
            public Scene First;
            public double At, Length = -1;
            public List<object> Words = new List<object>();
            public int No;
        }

        static readonly string[][] KindNames =
        {
            new[] { "title", "title", "intro", "opening", "cover", "hero", "titlecard" }, new[] { "words", "words", "text", "statement", "sentence", "card", "message", "headline" },
            new[] { "picture", "picture", "photo", "image", "still", "photograph" }, new[] { "number", "number", "stat", "statistic", "figure", "counter" },
            new[] { "list", "list", "points", "bullets", "steps", "features", "checklist" }, new[] { "chart", "chart", "bars", "barchart", "graph", "data" },
            new[] { "compare", "compare", "comparison", "beforeafter", "before", "versus" }, new[] { "screen", "screen", "screenshot", "app", "ui", "demo", "walkthrough" },
            new[] { "quote", "quote", "testimonial" }, new[] { "end", "end", "outro", "closing", "ending", "cta" }, new[] { "page", "page", "html", "animation", "webpage" },
            new[] { "clip", "clip", "video", "recording", "footage", "shot" }
        };

        static string KindOf(Dictionary<string, object> e, string video, string image, bool first, bool last)
        {
            string said = Regex.Replace((Str(e, "scene", "kind", "type") ?? "").ToLowerInvariant(), "[^a-z]", "");
            foreach (string[] k in KindNames) if (Array.IndexOf(k, said, 1) > 0 && !(k[0] == "clip" && video == null)) return video != null && k[0] != "page" ? "clip" : k[0];
            if (video != null) return "clip";
            if (Str(e, "page", "html") != null) return "page";
            if (e.ContainsKey("spots")) return "screen";
            if (Str(e, "number", "value") != null) return "number";
            if (e.ContainsKey("items") || e.ContainsKey("points")) return "list";
            if (e.ContainsKey("values") || e.ContainsKey("rows")) return "chart";
            if (Str(e, "second", "after") != null) return "compare";
            bool text = Str(e, "text", "title", "headline") != null;
            return image != null ? first && text ? "title" : "picture" : last && !first ? "end" : first ? "title" : "words";
        }

        static bool Recorded(Dictionary<string, object> e, out string video, out string image)
        {
            video = Str(e, "path", "file", "video", "clip", "src");
            image = Str(e, "image", "picture", "photo", "screenshot");
            foreach (string k in new[] { "image", "picture", "photo" }) { object v; if (e.TryGetValue(k, out v) && v is Dictionary<string, object>) image = Str((Dictionary<string, object>)v, "find", "path", "file", "what"); }
            if (video != null && Array.IndexOf(PictureExts, Path.GetExtension(video).ToLowerInvariant()) >= 0) { image = image ?? video; video = null; }
            if (video != null && Regex.IsMatch(video, @"\.html?$", RegexOptions.IgnoreCase)) { if (!e.ContainsKey("page")) e["page"] = video; video = null; }
            return video != null;
        }

        static double[] Pair(object v, double least, double most)
        {
            List<object> l = v as List<object>;
            string s = v as string;
            if (s != null && s.TrimStart().StartsWith("[", StringComparison.Ordinal)) l = Json.TryParse(s) as List<object>;
            if (l == null) l = s != null ? new List<object>(Array.ConvertAll(Regex.Split(s.Trim(), @"\s*(?:,|;|\bto\b|->)\s*"), delegate(string x) { return (object)x; })) : new List<object> { v };
            List<double> d = new List<double>();
            foreach (object o in l)
            {
                double n;
                string t = Convert.ToString(o, CultureInfo.InvariantCulture).Trim();
                if (double.TryParse(t.TrimEnd('%', 'x', 'X'), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) d.Add(Math.Max(least, Math.Min(most, t.EndsWith("%", StringComparison.Ordinal) || n > most * 1.5 && n <= 100 * most ? n / 100 : n)));
            }
            return d.Count == 0 ? null : d.ToArray();
        }

        static void Camera(Dictionary<string, object> e, MediaPlan.Clip c, bool still)
        {
            object v;
            if (e.TryGetValue("focus", out v) && v != null)
            {
                string s = Convert.ToString(v, CultureInfo.InvariantCulture).ToLowerInvariant();
                double[] p = Pair(v, 0, 1);
                if (p != null && p.Length > 1) c.Focus = new[] { p[0], p[1] };
                else if (Regex.IsMatch(s, "left|right|top|bottom|low|high|cent|middle")) c.Focus = new[] { s.Contains("left") ? 0.28 : s.Contains("right") ? 0.72 : 0.5, Regex.IsMatch(s, "top|high") ? 0.28 : Regex.IsMatch(s, "bottom|low") ? 0.72 : 0.5 };
            }
            string move = (Str(e, "move", "camera") ?? "").ToLowerInvariant();
            if (e.TryGetValue("zoom", out v) && v != null && !(v is bool && !(bool)v))
            {
                string s = Convert.ToString(v, CultureInfo.InvariantCulture).ToLowerInvariant();
                double[] z = Pair(v, 1, 6);
                if (z != null) c.View = z.Length == 1 ? new[] { new[] { z[0] } } : new[] { new[] { z[0] }, new[] { z[1] } };
                else if (s.Contains("out")) c.View = new[] { new[] { 1.12 }, new[] { 1.0 } };
                else if (Regex.IsMatch(s, "in|slow|push")) c.View = new[] { new[] { 1.0 }, new[] { 1.12 } };
            }
            else if (!still && Regex.IsMatch(move, @"\bin\b|push")) c.View = new[] { new[] { 1.0 }, new[] { 1.1 } };
            else if (!still && Regex.IsMatch(move, @"\bout\b|pull")) c.View = new[] { new[] { 1.1 }, new[] { 1.0 } };
            else if (c.Focus != null) c.View = new[] { new[] { 1.0 } };
        }

        static string Whole(string s)
        {
            s = Regex.Replace(Narrator.Clean((s ?? "").Replace("\\n", " ").Replace('\n', ' ')), @"\s+", " ");
            return Regex.IsMatch(s, @"^[^.!?]+\.$") ? s.TrimEnd('.') : s;
        }

        static List<object> ListOf(Dictionary<string, object> e, params string[] keys)
        {
            foreach (string k in keys)
            {
                object v;
                if (!e.TryGetValue(k, out v) || v == null) continue;
                string s = v as string;
                if (s != null) { object j = s.TrimStart().StartsWith("[", StringComparison.Ordinal) ? Json.TryParse(s) : null; v = j ?? (object)new List<object>(Array.ConvertAll(Regex.Split(s.Trim(), @"\s*[\n;]\s*"), delegate(string x) { return (object)x; })); }
                Dictionary<string, object> d = v as Dictionary<string, object>;
                if (d != null) { List<object> l = new List<object>(); foreach (KeyValuePair<string, object> kv in d) l.Add(Json.O("label", kv.Key, "value", kv.Value)); return l; }
                if (v is List<object>) return (List<object>)v;
            }
            return new List<object>();
        }

        static void Named(Scene s, string who, string line)
        {
            Match m = Regex.Match(who, @"^(.{2,40}?)\s*(?:,|\s[-\u2013\u2014|]|:)\s+(.{3,80})$");
            string role = line.Length > 0 && !s.J.ContainsKey("text") ? line : m.Success ? m.Groups[2].Value : "";
            s.J["name"] = m.Success ? m.Groups[1].Value : who;
            if (role.Length > 0) s.J["role"] = char.ToUpper(role[0], CultureInfo.CurrentCulture) + role.Substring(1);
        }

        static string FileFor(ToolContext ctx, string path, List<string> trouble, string where, string kind = "picture")
        {
            ToolOutcome fail;
            string full = Input(ctx, path, out fail, kind);
            if (full == null) trouble.Add(where + fail.Text);
            return full;
        }

        Scene ReadScene(ToolContext ctx, Dictionary<string, object> e, int i, int count, List<string> trouble, bool heard = false)
        {
            string video, image, where = "clip " + (i + 1) + ": ", frames = Str(e, "frames", "timelapse");
            if (frames != null) return Lapse(ctx, e, frames, i, trouble, where);
            Recorded(e, out video, out image);
            Scene s = new Scene { Kind = KindOf(e, video, image, i == 0, i == count - 1), No = i + 1 };
            string text = Whole(Str(e, "text", "title", "headline", "heading", "quote")), line = Whole(Str(e, "line", "subtitle", "subtext", "sub", "by", "author"));
            s.J["kind"] = s.Kind;
            if (text.Length > 0) s.J["text"] = text;
            if (s.Kind == "clip")
            {
                string who = Whole(Str(e, "name", "who", "speaker"));
                if (who.Length > 0) Named(s, who, line);
            }
            if (line.Length > 0) s.J["line"] = line;
            string says = Str(e, "say", "narration", "voiceover");
            s.Say = Narrator.Clean(says ?? Str(e, "voice") ?? "");
            if (says != null) s.Speaker = Str(e, "voice");
            s.Tone = Str(e, "tone", "manner", "delivery");
            s.Length = s.Wished = Math.Max(0, Time(e, "seconds", Time(e, "duration", 0)));
            s.Set = s.Length > 0;
            if (s.Length > 0 && s.Kind != "clip") s.J["seconds"] = Math.Min(120, Math.Max(1, s.Length));
            string move = (Str(e, "move", "camera") ?? "").ToLowerInvariant(), enter = (Str(e, "enter", "transition") ?? "").ToLowerInvariant();
            if (move.Length > 0) s.J["move"] = Regex.IsMatch(move, "still|none|no") ? "still" : move.Contains("out") ? "out" : move.Contains("pan") || move.Contains("side") ? "pan" : "in";
            if (enter.Length > 0) s.J["enter"] = Regex.IsMatch(enter, "dip|black") ? "dip" : Regex.IsMatch(enter, "fade|dissolve|cross") ? "fade" : Regex.IsMatch(enter, "side|left|right") ? "side" : Regex.IsMatch(enter, "up|slide|push|wipe") ? "up" : "cut";
            string ground = (Str(e, "ground", "background") ?? "").ToLowerInvariant();
            if (ground == "light" || ground == "paper" || ground == "white") s.J["ground"] = "paper"; else if (ground == "dark" || ground == "night" || ground == "black") s.J["ground"] = "night"; else if (ground == "loud" || ground == "accent" || ground == "colour" || ground == "color") s.J["ground"] = "loud";
            int layout;
            if (int.TryParse(Str(e, "layout") ?? "", out layout) && layout > 0) s.J["layout"] = layout;
            if (s.Kind == "clip")
            {
                MediaPlan.Clip c = s.Clip = new MediaPlan.Clip { Kind = "video", Fit = "" };
                c.From = Time(e, "from", Time(e, "start", 0));
                double to = Time(e, "to", Time(e, "end", -1));
                if (to >= 0 && to <= c.From) trouble.Add(where + "to must come after from");
                c.Length = to >= 0 ? to - c.From : s.Length > 0 ? s.Length : -1;
                if (Material.Is(video))
                {
                    WebFile w = Material.Known(video, "video", c.From, Needs(e, c.From)) ?? Material.Known(video, "video", c.From, c.From + 0.3) ?? Material.Known(video, "video", 0, 0);
                    if (w == null) trouble.Add(where + video + " could not be loaded");
                    else
                    {
                        c.Path = w.File;
                        s.Web = Material.Called(video);
                        c.From = Math.Max(0, c.From - w.Shift);
                        if (w.Until > 0 && Str(e, "said", "words", "quote") != null) trouble.Add(where + "said needs the whole recording; this one only plays on its page, so give from and to");
                        if (w.Beside != null && !e.ContainsKey("sound") && !e.ContainsKey("mute")) c.Mic = w.Beside;
                    }
                }
                else c.Path = FileFor(ctx, video, trouble, where, "video");
                s.Said = Str(e, "said", "words", "quote");
                c.Speed = Num(e, "speed", 1);
                if (c.Speed < 0.1 || c.Speed > 20) { trouble.Add(where + "speed goes from 0.1 to 20"); c.Speed = 1; }
                c.Volume = Math.Max(0, Math.Min(4, Num(e, "volume", 1)));
                c.Mute = OfficeArgs.Bool(e, "mute");
                c.Clean = OfficeArgs.Bool(e, "clean");
                c.Mirror = OfficeArgs.Bool(e, "mirror") || OfficeArgs.Bool(e, "flip");
                object part;
                if (e.TryGetValue("crop", out part) && part != null && !(part is bool && !(bool)part))
                {
                    if (Regex.IsMatch(Convert.ToString(part, CultureInfo.InvariantCulture), "^(bars|auto|black|true)", RegexOptions.IgnoreCase)) c.Crop = new double[0];
                    else if ((c.Crop = Frame(part)) == null) trouble.Add(where + "crop is [left, top, width, height] in percent, or bars to cut black bars off");
                }
                string turn = (Str(e, "turn", "rotate", "rotation") ?? "").Trim().ToLowerInvariant();
                if (turn == "right" || turn == "clockwise") turn = "90"; else if (turn == "left" || turn == "counterclockwise") turn = "270";
                double round = turn.Length == 0 ? 0 : -1;
                if (turn.Length > 0) double.TryParse(turn.TrimEnd('\u00b0', ' '), NumberStyles.Float, CultureInfo.InvariantCulture, out round);
                if (turn.Length > 0 && (Math.Abs(round / 90 - Math.Round(round / 90)) > 0.001 || round == 0 && turn != "0")) trouble.Add(where + "turn is 90, 180 or 270 degrees clockwise");
                else c.Turn = (((int)round % 360) + 360) % 360;
                c.Lead = Math.Max(0, Math.Min(10, Time(e, "lead", 0)));
                c.Lag = Math.Max(0, Math.Min(10, Time(e, "lag", 0)));
                c.FadeIn = Time(e, "fade_in", 0);
                c.FadeOut = Time(e, "fade_out", 0);
                c.Fit = (Str(e, "fit") ?? "").Trim().ToLowerInvariant();
                if (c.Fit != "contain" && c.Fit != "cover" && c.Fit != "blur") c.Fit = "";
                object look;
                if (e.TryGetValue("look", out look) || e.TryGetValue("grade", out look)) c.Grade = Grade.Read(look);
                Camera(e, c, false);
                object wide;
                double[] near = e.TryGetValue("zoom", out wide) && wide != null ? Pair(wide, 0.01, 6) : null;
                if (near != null && Array.Exists(near, delegate(double z) { return z < 0.97; })) trouble.Add(where + "zoom begins at 1, which fills the film's shape; to show more of a wide recording in an upright film use fit: blur");
                Touches(ctx, e, s, i, count, trouble, where);
                string top = Str(e, "page", "html");
                if (top != null) s.Top = FileFor(ctx, top, trouble, where);
                foreach (Dictionary<string, object> o in Objects(e, "over"))
                {
                    string v2, i2;
                    bool page = !Recorded(o, out v2, out i2) && Str(o, "page", "html") != null;
                    Over v = new Over { Said = Str(o, "said", "words"), At = Time(o, "at", 0), Length = Math.Max(0, Time(o, "seconds", 0)) };
                    if (page) v.Page = FileFor(ctx, Str(o, "page", "html"), trouble, where);
                    else
                    {
                        o.Remove("said"); o.Remove("at");
                        v.Sync = Flag(o, "sync");
                        if (!o.ContainsKey("volume")) o["mute"] = true;
                        v.Scene = ReadScene(ctx, o, i, count, trouble);
                        v.Scene.No = s.No;
                    }
                    s.Overs.Add(v);
                }
                s.Name = s.Web ?? (c.Path == null ? "" : Path.GetFileName(c.Path));
                return s;
            }
            if (image != null) s.Image = Shown(ctx, image, trouble, where);
            if (image != null && (s.Kind == "words" || s.Kind == "quote" || s.Kind == "end") && s.Image != null) { if (s.Kind == "words") s.J["kind"] = s.Kind = "picture"; }
            string want = Str(e, "fit");
            if (s.Kind == "picture" && text.Length == 0 && line.Length == 0 && want != null && s.Image != null && (want == "contain" || want == "blur"))
            {
                s.Clip = new MediaPlan.Clip { Kind = "image", Path = s.Image, Fit = want, Length = s.Length > 0 ? s.Length : 3, Label = Path.GetFileName(s.Image) };
                s.J["kind"] = "clip";
            }
            switch (s.Kind)
            {
                case "title": case "words": case "quote": case "end":
                    if (text.Length == 0 && !(heard && s.Say.Length > 0)) trouble.Add(where + s.Kind + " needs text");
                    break;
                case "picture":
                    if (image == null) { if (text.Length > 0) s.J["kind"] = s.Kind = "words"; else trouble.Add(where + "picture needs image"); }
                    break;
                case "number":
                    string n = (Str(e, "number", "value") ?? "").Trim();
                    if (n.Length == 0) { Match m = Regex.Match(text, @"^\s*([\d][\d.,\s]*\s?\S{0,3})\s+(.+)$"); if (m.Success) { n = m.Groups[1].Value.Trim(); s.J["text"] = m.Groups[2].Value; } }
                    if (n.Length == 0) trouble.Add(where + "number needs number, like \"49 \u20ac\"");
                    else if (n.Length > 12) trouble.Add(where + "\"" + n + "\" is too long for a number that fills the screen; put the rest into text");
                    s.J["number"] = n;
                    break;
                case "list":
                    List<object> items = new List<object>();
                    foreach (object o in ListOf(e, "items", "points", "bullets", "list"))
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        string t = Whole(d == null ? Convert.ToString(o, CultureInfo.InvariantCulture) : Str(d, "text", "title", "label", "item")), l = d == null ? "" : Whole(Str(d, "line", "subtitle", "value", "note"));
                        if (t.Length > 0) items.Add(l.Length > 0 ? (object)Json.O("text", t, "line", l) : t);
                    }
                    if (items.Count < 2) trouble.Add(where + "list needs items, two to five short points");
                    else if (items.Count > 6) trouble.Add(where + "a list of " + items.Count + " can't be read in a video; at most five, or two lists");
                    s.J["items"] = items;
                    if (OfficeArgs.Bool(e, "numbered") || (Str(e, "scene", "kind", "type") ?? "").ToLowerInvariant().Contains("step")) s.J["numbered"] = true;
                    break;
                case "chart":
                    List<object> rows = new List<object>();
                    foreach (object o in ListOf(e, "values", "rows", "data", "items"))
                    {
                        Dictionary<string, object> d = o as Dictionary<string, object>;
                        List<object> pair = o as List<object>;
                        string label = d != null ? Str(d, "label", "name", "text", "title") : pair != null && pair.Count > 0 ? Convert.ToString(pair[0], CultureInfo.InvariantCulture) : null;
                        object raw = d != null ? (d.ContainsKey("value") ? d["value"] : d.ContainsKey("number") ? d["number"] : null) : pair != null && pair.Count > 1 ? pair[1] : null;
                        double v;
                        if (label == null || raw == null || !double.TryParse(Regex.Replace(Convert.ToString(raw, CultureInfo.InvariantCulture), @"[^\d.,-]", "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                        rows.Add(Json.O("label", label, "value", v, "loud", d != null && OfficeArgs.Bool(d, "loud")));
                    }
                    if (rows.Count < 2) trouble.Add(where + "chart needs values, like [[\"Brakes\",34],[\"Tyres\",22]]");
                    else if (rows.Count > 8) trouble.Add(where + "a chart of " + rows.Count + " bars can't be read in a video; at most seven, the rest together as one");
                    s.J["values"] = rows;
                    if (Str(e, "unit") != null) s.J["unit"] = Str(e, "unit").Trim();
                    break;
                case "compare":
                    string second = Str(e, "second", "after", "image2");
                    if (image == null || second == null) trouble.Add(where + "compare needs image and second, the same place before and after");
                    else s.Second = Shown(ctx, second, trouble, where);
                    List<object> names = ListOf(e, "items", "names", "labels");
                    if (names.Count > 0) s.J["items"] = names.GetRange(0, Math.Min(2, names.Count)).ConvertAll(delegate(object o) { return (object)Whole(Convert.ToString(o, CultureInfo.InvariantCulture)); });
                    break;
                case "screen":
                    if (image == null) trouble.Add(where + "screen needs image, the screenshot");
                    if (e.ContainsKey("spots")) s.Spots = Objects(e, "spots");
                    break;
                case "page":
                    s.Page = FileFor(ctx, Str(e, "page", "html", "path") ?? "", trouble, where);
                    string run = Str(e, "script", "js", "code");
                    if (run != null && Regex.IsMatch(run.Trim(), @"^[^\n<>;(){}]{1,240}\.(js|mjs)$")) { string js = s.ScriptFile = FileFor(ctx, run.Trim(), trouble, where); run = js == null ? null : File.ReadAllText(js); }
                    s.Script = run;
                    double wide = Num(e, "width", 0);
                    if (wide > 0) s.J["width"] = Math.Max(240, Math.Min(3840, wide));
                    break;
            }
            s.Name = text.Length > 0 ? "\"" + OfficeXml.Short(text, 44) + "\"" : s.Image != null ? Path.GetFileName(s.Image) : s.Page != null ? Path.GetFileName(s.Page) : "";
            return s;
        }
    }
}
