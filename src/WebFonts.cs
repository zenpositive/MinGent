using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class WebFonts
    {
        internal static string Css = "https://fonts.googleapis.com/css2";
        static readonly Dictionary<string, string> Chrome = new Dictionary<string, string> { { "User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36" }, { "Accept", "text/css,*/*;q=0.1" } };
        static readonly Regex Block = new Regex(@"/\*\s*([\w-]+)\s*\*/\s*@font-face\s*\{([^}]*)\}", RegexOptions.CultureInvariant);
        static readonly Regex Scripts = new Regex(@"^(cyrillic|greek|vietnamese|hebrew|arabic|thai|devanagari|bengali|tamil|telugu|gujarati|gurmukhi|kannada|malayalam|khmer|lao|sinhala|armenian|georgian)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        sealed class Want
        {
            public string Name;
            public bool Italic, Wide;
            public readonly List<int> Weights = new List<int>();
            public readonly HashSet<string> Subsets = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "latin", "latin-ext" };

            public void Add(List<int> more) { foreach (int n in more) if (!Weights.Contains(n)) Weights.Add(n); }
        }

        static readonly Regex Old = new Regex(@"@font-face \{ font-family: ""([^""]*)""; font-style: ([^;]*); font-weight: ([^;]*)(?:; font-stretch: ([^;]*))?;[^}]*?(?:src: url\(""([^""]*)""\))[^}]*\}\r?\n?", RegexOptions.CultureInvariant);

        sealed class Face
        {
            public string Subset, Style, Stretch, Url, Range;
            public readonly List<int> Weights = new List<int>();
        }

        internal static string Tired(ToolContext ctx, string text)
        {
            if (ctx.Session.Wished) return null;
            List<string> l = new List<string>();
            foreach (Want w in Parse(text)) if (DesignGuide.Tired(w.Name) && !DesignGuide.InUse(ctx, w.Name)) l.Add(w.Name);
            return l.Count == 0 ? null : string.Join(" and ", l.ToArray()) + (l.Count == 1 ? " is" : " are") + " on most generated pages, so nothing was saved. Choose others and send the call again, for example " + DesignGuide.Others() + ". If the user asked for this typeface, send wanted with their own words as well.";
        }

        static List<Want> Parse(string text)
        {
            List<Want> l = new List<Want>();
            foreach (string part in Regex.Split(text ?? "", "[,;\n]+"))
            {
                Want w = new Want();
                List<string> name = new List<string>();
                foreach (string t in part.Split(new[] { ' ', '\t', '+' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int n;
                    string low = t.Trim('"', '\'', '(', ')').ToLowerInvariant();
                    if (int.TryParse(low, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= 100 && n <= 1000) { if (!w.Weights.Contains(n)) w.Weights.Add(n); }
                    else if (low == "italic" || low == "italics") w.Italic = true;
                    else if (low == "wide" || low == "widest") w.Wide = true;
                    else if (low == "and" || low == "with") continue;
                    else if (name.Count > 0 && Scripts.IsMatch(low)) { w.Subsets.Add(low); w.Subsets.Add(low + "-ext"); }
                    else name.Add(t.Trim('"', '\'', '(', ')'));
                }
                if (name.Count == 0) { if (l.Count > 0 && w.Weights.Count > 0) l[l.Count - 1].Weights.AddRange(w.Weights); continue; }
                w.Name = string.Join(" ", name.ToArray());
                l.Add(w);
            }
            foreach (Want w in l) if (w.Weights.Count == 0) w.Weights.Add(400);
            for (int i = 0; i < l.Count; i++)
            {
                Want w = l[i];
                for (int k = l.Count - 1; k > i; k--)
                {
                    if (l[k].Wide != w.Wide || !string.Equals(l[k].Name, w.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    w.Add(l[k].Weights);
                    w.Italic |= l[k].Italic;
                    w.Subsets.UnionWith(l[k].Subsets);
                    l.RemoveAt(k);
                }
                w.Weights.Sort();
            }
            return l;
        }

        static void Before(Want w, string css)
        {
            foreach (Match m in Old.Matches(css))
            {
                if (!string.Equals(m.Groups[1].Value, w.Name, StringComparison.OrdinalIgnoreCase) || (m.Groups[4].Value.Length > 0) != w.Wide) continue;
                List<int> had = new List<int>();
                foreach (string n in m.Groups[3].Value.Split(' ')) { int v; if (int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out v)) had.Add(v); }
                w.Add(had);
                w.Italic |= m.Groups[2].Value == "italic";
            }
            w.Weights.Sort();
        }

        static string Ask(Want w, int width, bool plain)
        {
            string url = Css + "?family=" + Uri.EscapeDataString(w.Name).Replace("%20", "+");
            if (plain) return url + "&display=swap";
            List<string> sets = new List<string>();
            for (int i = 0; i < (w.Italic ? 2 : 1); i++)
                foreach (int n in w.Weights) sets.Add((w.Italic ? i + "," : "") + (width > 0 ? width + "," : "") + n.ToString(CultureInfo.InvariantCulture));
            return url + ":" + (w.Italic ? "ital," : "") + (width > 0 ? "wdth," : "") + "wght@" + string.Join(";", sets.ToArray()) + "&display=swap";
        }

        static string Get(Want w, CancelToken ct, out string trouble)
        {
            List<string> tries = new List<string>();
            if (!w.Wide && !w.Italic && w.Weights.Count > 2) tries.Add(Css + "?family=" + Uri.EscapeDataString(w.Name).Replace("%20", "+") + ":wght@" + w.Weights[0] + ".." + w.Weights[w.Weights.Count - 1] + "&display=swap");
            if (w.Wide) foreach (int wide in new[] { 200, 151, 150, 125, 112 }) tries.Add(Ask(w, wide, false));
            tries.Add(Ask(w, 0, false));
            if (w.Italic) { w.Italic = false; tries.Add(Ask(w, 0, false)); w.Italic = true; }
            tries.Add(Ask(w, 0, true));
            trouble = null;
            foreach (string url in tries)
            {
                HttpResult r = Http.Get(url, Chrome, 15000, ct);
                if (r.Ok && Block.IsMatch(r.Text ?? "")) return r.Text;
                if (r.Status != 400 && r.Status != 404) { trouble = "Google Fonts did not answer" + (string.IsNullOrEmpty(r.Error) ? "" : " (" + r.Error + ")"); return null; }
            }
            trouble = "Google Fonts has no typeface called " + w.Name;
            return null;
        }

        static string Part(string css, string what)
        {
            Match m = Regex.Match(css, @"(?:^|[;\s])" + Regex.Escape(what) + @"\s*:\s*([^;]+);");
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        static List<Face> Faces(string css, Want w)
        {
            List<Face> l = new List<Face>();
            foreach (Match m in Block.Matches(css))
            {
                if (!w.Subsets.Contains(m.Groups[1].Value)) continue;
                string body = m.Groups[2].Value;
                Match url = Regex.Match(body, @"url\((https?://[^)]+)\)\s*format\(['""]woff2['""]\)");
                int n;
                if (!url.Success) continue;
                int.TryParse(Part(body, "font-weight"), NumberStyles.None, CultureInfo.InvariantCulture, out n);
                string[] range = Part(body, "font-weight").Split(' ');
                Face f = l.Find(delegate(Face x) { return x.Url == url.Groups[1].Value; });
                if (f == null) l.Add(f = new Face { Subset = m.Groups[1].Value, Style = Part(body, "font-style"), Stretch = Part(body, "font-stretch"), Url = url.Groups[1].Value, Range = Part(body, "unicode-range") });
                if (range.Length == 2) foreach (int k in w.Weights) if (!f.Weights.Contains(k)) f.Weights.Add(k);
                if (n > 0 && !f.Weights.Contains(n)) f.Weights.Add(n);
            }
            return l;
        }

        internal static string First(string text, out int weight)
        {
            List<Want> l = Parse(text);
            weight = l.Count == 0 ? 0 : l[0].Weights[l[0].Weights.Count - 1];
            return l.Count == 0 ? null : l[0].Name;
        }

        internal static byte[] One(string family, int weight, CancelToken ct)
        {
            if (Net.Offline) return null;
            Dictionary<string, string> plain = new Dictionary<string, string> { { "User-Agent", "Mozilla/4.0" } };
            foreach (string which in new[] { ":wght@" + weight, "" })
            {
                HttpResult css = Http.Get(Css + "?family=" + Uri.EscapeDataString(family).Replace("%20", "+") + which, plain, 15000, ct);
                Match url = css.Ok ? Regex.Match(css.Text ?? "", @"url\((https?://[^)]+)\)\s*format\(['""]truetype['""]\)") : Match.Empty;
                if (!url.Success) continue;
                HttpResult r = Http.SendBytes(url.Groups[1].Value, "GET", plain, null, 30000, ct, 6000000, true);
                if (r.Ok && r.Bytes != null && r.Bytes.Length > 1000) return r.Bytes;
            }
            return null;
        }

        static string Place(OfficeFace f) { return Path.Combine(Program.DataDir ?? Path.GetTempPath(), "Fonts", "whole", Slug(f.Source) + "-" + f.Weight + (f.Wide != 100 ? "-w" + f.Wide : "") + (f.Italic ? "-italic" : "") + ".ttf"); }

        internal static byte[] Kept(OfficeFace f)
        {
            try { string p = Place(f); return File.Exists(p) ? File.ReadAllBytes(p) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal static byte[] Whole(OfficeFace f, CancelToken ct)
        {
            if (Net.Offline) return null;
            Dictionary<string, string> plain = new Dictionary<string, string> { { "User-Agent", "Mozilla/4.0" } };
            string axes = (f.Italic ? "ital," : "") + (f.Wide != 100 ? "wdth," : "") + "wght", at = (f.Italic ? "1," : "") + (f.Wide != 100 ? f.Wide.ToString(CultureInfo.InvariantCulture) + "," : "") + f.Weight.ToString(CultureInfo.InvariantCulture);
            HttpResult css = Http.Get(Css + "?family=" + Uri.EscapeDataString(f.Source).Replace("%20", "+") + ":" + axes + "@" + at, plain, 15000, ct);
            Match url = css.Ok ? Regex.Match(css.Text ?? "", @"url\((https?://[^)]+)\)\s*format\(['""]truetype['""]\)") : Match.Empty;
            if (!url.Success && f.Weight == 400 && !f.Italic && f.Wide == 100)
            {
                css = Http.Get(Css + "?family=" + Uri.EscapeDataString(f.Source).Replace("%20", "+"), plain, 15000, ct);
                url = css.Ok ? Regex.Match(css.Text ?? "", @"url\((https?://[^)]+)\)\s*format\(['""]truetype['""]\)") : Match.Empty;
            }
            if (!url.Success) return null;
            HttpResult r = Http.SendBytes(url.Groups[1].Value, "GET", plain, null, 30000, ct, 6000000, true);
            if (!r.Ok || r.Bytes == null || r.Bytes.Length < 1000) return null;
            try { string p = Place(f); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, r.Bytes); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return r.Bytes;
        }

        static string Slug(string s) { return Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'); }

        internal static List<SavedFace> Keep(string wanted, CancelToken ct, out string trouble)
        {
            trouble = null;
            List<SavedFace> l = new List<SavedFace>();
            foreach (Want w in Parse(wanted))
            {
                if (l.Count == 2) break;
                string dir = Path.Combine(Program.DataDir, "Fonts", Slug(w.Name) + (w.Wide ? "-wide" : "") + (w.Italic ? "-italic" : "") + "-" + string.Join("-", w.Weights.ConvertAll(delegate(int n) { return n.ToString(CultureInfo.InvariantCulture); }).ToArray()));
                string sheet = Path.Combine(dir, "font.css"), css = null;
                try
                {
                    if (!File.Exists(sheet))
                    {
                        string text = Net.Offline ? null : Get(w, ct, out trouble);
                        if (text == null) { if (Net.Offline) trouble = Net.OfflineMessage; continue; }
                        List<Face> faces = Faces(text, w);
                        if (faces.Count == 0 || faces.Count > 24) { trouble = w.Name + " has no letters that can be used"; continue; }
                        Directory.CreateDirectory(dir);
                        StringBuilder sb = new StringBuilder("/* " + (faces[0].Stretch.IndexOf(' ') < 0 && faces[0].Stretch != "100%" ? faces[0].Stretch : "") + " */\n");
                        for (int i = 0; i < faces.Count; i++)
                        {
                            Face f = faces[i];
                            HttpResult r = Http.SendBytes(f.Url, "GET", Chrome, null, 30000, ct, 4000000, true);
                            if (!r.Ok || r.Bytes == null || r.Bytes.Length < 100) { sb = null; trouble = w.Name + " could not be downloaded"; break; }
                            File.WriteAllBytes(Path.Combine(dir, i + ".woff2"), r.Bytes);
                            f.Weights.Sort();
                            sb.Append("@font-face { font-family: \"").Append(w.Name).Append("\"; font-style: ").Append(f.Style.Length > 0 ? f.Style : "normal").Append("; font-weight: ").Append(f.Weights.Count == 0 ? "400" : f.Weights.Count == 1 ? f.Weights[0].ToString(CultureInfo.InvariantCulture) : f.Weights[0] + " " + f.Weights[f.Weights.Count - 1]);
                            if (f.Stretch.Length > 0 && f.Stretch != "100%") sb.Append("; font-stretch: ").Append(f.Stretch);
                            sb.Append("; src: url(\"").Append(i).Append(".woff2\") format(\"woff2\"); unicode-range: ").Append(f.Range).Append("; }\n");
                        }
                        if (sb == null) continue;
                        File.WriteAllText(sheet, css = sb.ToString());
                    }
                    if (css == null) css = File.ReadAllText(sheet);
                }
                catch (IOException e) { trouble = e.Message; continue; }
                catch (UnauthorizedAccessException e) { trouble = e.Message; continue; }
                SavedFace k = new SavedFace { Name = w.Name, Sheet = sheet, Stretch = Regex.Match(css, @"\A/\* (.*?) ?\*/").Groups[1].Value };
                foreach (int n in w.Weights) k.Weights.Add(n);
                l.Add(k);
            }
            return l;
        }

        static string Joined(string old, string css)
        {
            HashSet<string> now = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Old.Matches(css)) { now.Add(m.Groups[1].Value + "|" + m.Groups[4].Value); now.Add(m.Groups[5].Value); }
            return Old.Replace(old, delegate(Match m) { return now.Contains(m.Groups[1].Value + "|" + m.Groups[4].Value) || now.Contains(m.Groups[5].Value) ? "" : m.Value; }) + css;
        }

        internal static string Beside(ToolContext ctx, string folder, string sheet)
        {
            if (string.IsNullOrEmpty(sheet) || !File.Exists(sheet)) return sheet;
            string slash = Path.DirectorySeparatorChar.ToString(), home = Path.GetFullPath(folder).TrimEnd('\\', '/') + slash, from = Path.GetDirectoryName(Path.GetFullPath(sheet)), root = (Path.GetDirectoryName(from) ?? from).TrimEnd('\\', '/') + slash;
            if (string.Equals(home, root, StringComparison.OrdinalIgnoreCase) || home.StartsWith(from + slash, StringComparison.OrdinalIgnoreCase)) return sheet;
            ToolOutcome no;
            try
            {
                if (home.StartsWith(root, StringComparison.OrdinalIgnoreCase) && Directory.GetFiles(root, "*.htm*").Length > 0) return sheet;
                string css = File.ReadAllText(sheet), to = FileJobTool.Output(ctx, Path.Combine(home + "fonts", "fonts.css"), null, out no);
                if (to == null) return sheet;
                foreach (Match m in Regex.Matches(css, @"url\(""([^""/\\]+\.woff2)""\)"))
                {
                    string at = FileJobTool.Output(ctx, Path.Combine(home + "fonts", m.Groups[1].Value), null, out no);
                    if (at == null) return sheet;
                    File.Copy(Path.Combine(from, m.Groups[1].Value), at, true);
                    ctx.Changes.Part(at, false);
                }
                File.WriteAllText(to, Joined(File.Exists(to) ? File.ReadAllText(to) : "", css));
                ctx.Changes.Part(to, false);
                foreach (SavedFace k in ctx.Session.Faces) if (string.Equals(k.Sheet, sheet, StringComparison.OrdinalIgnoreCase)) k.Sheet = to;
                return to;
            }
            catch (IOException) { return sheet; }
            catch (UnauthorizedAccessException) { return sheet; }
        }

        public static ToolOutcome Save(ToolContext ctx, string wanted, string folder)
        {
            List<Want> all = Parse(wanted);
            if (all.Count == 0) return ToolOutcome.Fail("fonts needs names, like \"Archivo 500 900 wide, Newsreader 400 italic\"");
            if (all.Count > 24) return ToolOutcome.Fail("at most 24 typefaces at a time");
            if (all.Count <= 2)
            {
                Want plain = all[all.Count - 1];
                if (!plain.Weights.Contains(400)) plain.Weights.Add(400);
                if (all.Count == 1 && plain.Weights.Count == 1) plain.Weights.Add(700);
                plain.Weights.Sort();
            }
            if (Net.Offline) { ToolOutcome off = ToolOutcome.Fail(Net.OfflineMessage); off.Denied = true; return off; }
            string no = WebAccess.Allow(ctx, "Download " + string.Join(" and ", all.ConvertAll(delegate(Want w) { return w.Name; }).ToArray()) + " from Google Fonts");
            if (no != null) { ToolOutcome d = ToolOutcome.Fail(no); d.Denied = true; return d; }
            string dir = string.IsNullOrEmpty(folder) ? "fonts" : folder, odd, kept0 = AgentPaths.Resolve(Path.Combine(dir, "fonts.css"), ctx.Workspace, out odd);
            try { if (kept0 != null && File.Exists(kept0) && ctx.CheckRead(kept0) == null) { string had = File.ReadAllText(kept0); foreach (Want w in all) Before(w, had); } }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            StringBuilder css = new StringBuilder(), told = new StringBuilder();
            List<string> paths = new List<string>(), missing = new List<string>(), done = new List<string>();
            List<SavedFace> saved = new List<SavedFace>();
            foreach (Want w in all)
            {
                string trouble, text = Get(w, ctx.Ct, out trouble);
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                if (text == null) { missing.Add(trouble); continue; }
                List<Face> faces = Faces(text, w);
                if (faces.Count == 0) { missing.Add(w.Name + " has no Latin letters on Google Fonts"); continue; }
                if (faces.Count > 24) { missing.Add(w.Name + " comes in too many pieces to save; ask for fewer weights"); continue; }
                List<int> got = new List<int>();
                bool slanted = false;
                foreach (Face f in faces)
                {
                    HttpResult r = Http.SendBytes(f.Url, "GET", Chrome, null, 30000, ctx.Ct, 4000000, true);
                    if (!r.Ok || r.Bytes == null || r.Bytes.Length < 100) { missing.Add("a file of " + w.Name + " could not be downloaded"); continue; }
                    f.Weights.Sort();
                    foreach (int n in f.Weights) if (!got.Contains(n)) got.Add(n);
                    if (f.Style == "italic") slanted = true;
                    bool several = faces.Exists(delegate(Face x) { return x != f && x.Subset == f.Subset && x.Style == f.Style; });
                    string name = Slug(w.Name) + (w.Wide ? "-wide" : "") + (f.Style == "italic" ? "-italic" : "") + (several && f.Weights.Count > 0 ? "-" + f.Weights[0] : "") + "-" + f.Subset + ".woff2";
                    ToolOutcome fail;
                    string full = FileJobTool.Output(ctx, Path.Combine(dir, name), null, out fail);
                    if (full == null) return fail;
                    try { File.WriteAllBytes(full, r.Bytes); }
                    catch (Exception e) { return ToolOutcome.Fail("could not save " + full + ": " + e.Message); }
                    paths.Add(full);
                    ctx.Changes.Part(full, false);
                    css.Append("@font-face { font-family: \"").Append(w.Name).Append("\"; font-style: ").Append(f.Style.Length > 0 ? f.Style : "normal").Append("; font-weight: ")
                       .Append(f.Weights.Count == 0 ? "400" : f.Weights.Count == 1 ? f.Weights[0].ToString(CultureInfo.InvariantCulture) : f.Weights[0] + " " + f.Weights[f.Weights.Count - 1]);
                    if (f.Stretch.Length > 0 && f.Stretch != "100%") css.Append("; font-stretch: ").Append(f.Stretch);
                    css.Append("; font-display: swap; src: url(\"").Append(name).Append("\") format(\"woff2\"); unicode-range: ").Append(f.Range).Append("; }\n");
                }
                if (got.Count == 0) continue;
                got.Sort();
                done.Add(w.Name);
                SavedFace kept = new SavedFace { Name = w.Name, Stretch = faces[0].Stretch.Length > 0 && faces[0].Stretch != "100%" && faces[0].Stretch.IndexOf(' ') < 0 ? faces[0].Stretch : "" };
                kept.Weights.AddRange(got);
                saved.Add(kept);
                List<int> gone = w.Weights.FindAll(delegate(int n) { return !got.Contains(n); });
                told.Append("- \"").Append(w.Name).Append("\": ").Append(string.Join(", ", got.ConvertAll(delegate(int n) { return n.ToString(CultureInfo.InvariantCulture); }).ToArray()));
                if (slanted) told.Append(", also italic");
                else if (w.Italic) told.Append(", no italic");
                Face any = faces[0];
                if (any.Stretch.Length > 0 && any.Stretch != "100%") told.Append(", ").Append(any.Stretch).Append(" wide (set font-stretch: ").Append(any.Stretch).Append(")");
                if (gone.Count > 0) told.Append(". It has no ").Append(string.Join(" or ", gone.ConvertAll(delegate(int n) { return n.ToString(CultureInfo.InvariantCulture); }).ToArray()));
                told.Append('\n');
            }
            if (done.Count == 0) return ToolOutcome.Fail(string.Join("; ", missing.ToArray()) + ". Choose another one, or use a typeface that is on every computer.");
            ToolOutcome bad;
            string sheet = FileJobTool.Output(ctx, Path.Combine(dir, "fonts.css"), null, out bad);
            if (sheet == null) return bad;
            try
            {
                File.WriteAllText(sheet, Joined(File.Exists(sheet) ? File.ReadAllText(sheet) : "", css.ToString()));
            }
            catch (Exception e) { return ToolOutcome.Fail("could not save " + sheet + ": " + e.Message); }
            paths.Add(sheet);
            ctx.Changes.Part(sheet, false);
            foreach (SavedFace k in saved) k.Sheet = sheet;
            List<SavedFace> before = ctx.Session.Faces.FindAll(delegate(SavedFace k) { return !done.Contains(k.Name); });
            ctx.Session.Faces.Clear();
            ctx.Session.Faces.AddRange(saved);
            ctx.Session.Faces.AddRange(before);
            string link = FileJobTool.Rel(ctx, sheet).Replace('\\', '/');
            ToolOutcome o = ToolOutcome.Ok("Saved, with " + link + " beside the files:\n" + told + (missing.Count > 0 ? "Not there: " + string.Join("; ", missing.ToArray()) + "\n" : "") +
                "Put this in the head, with the path as seen from the page:\n<link rel=\"stylesheet\" href=\"" + link + "\">", "Saved " + string.Join(" and ", done.ToArray()));
            o.Paths = paths;
            return o;
        }
    }
}
