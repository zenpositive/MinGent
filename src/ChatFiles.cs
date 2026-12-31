using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using MinGent.Workspace;

namespace MinGent
{
    class OutFile
    {
        public string Path, Name = "", Shot, Kept, Title, Was, After;
        public int Beside;
        public double Pan;
        public bool Runs;
        public long Size = -1;
        public double Seconds;
        public bool Busy;
        public Rectangle At;
        public List<OutFile> Also;
        Attachment tile;

        public bool Model { get { return OutFiles.IsModel(Path); } }
        public bool Video { get { return VideoShots.IsVideo(Path); } }

        public Attachment Tile
        {
            get
            {
                if (tile == null) tile = new Attachment { Path = Path, Name = Name, Size = Size };
                return tile;
            }
        }

        public string Note
        {
            get
            {
                if (string.IsNullOrEmpty(Title))
                {
                    List<string> kinds = new List<string>();
                    if (Also != null) foreach (OutFile f in Also) if (f.Model) kinds.Add(System.IO.Path.GetExtension(f.Path).Substring(1).ToUpperInvariant());
                    return Attachments.Meta(Tile) + (kinds.Count > 0 ? ", also as " + string.Join(" and ", kinds.ToArray()) : "");
                }
                return Name + (Beside > 0 ? " and " + Beside + (Beside == 1 ? " file" : " files") + " beside it" : "");
            }
        }

        public static List<object> ToJson(List<OutFile> list)
        {
            List<object> l = new List<object>();
            foreach (OutFile f in list)
            {
                Dictionary<string, object> o = Json.O("p", Program.ToStored(f.Path) ?? f.Path, "n", f.Name, "s", (double)f.Size);
                if (f.Shot != null) o["x"] = System.IO.Path.GetFileName(f.Shot);
                if (f.Kept != null) o["k"] = System.IO.Path.GetFileName(f.Kept);
                if (f.Seconds > 0) o["d"] = f.Seconds;
                if (f.After != null) o["a"] = f.After;
                if (f.Was != null) o["w"] = Program.ToStored(f.Was) ?? f.Was;
                if (!string.IsNullOrEmpty(f.Title)) o["tt"] = f.Title;
                if (f.Beside > 0) o["bs"] = f.Beside;
                if (f.Also != null) o["al"] = ToJson(f.Also);
                l.Add(o);
            }
            return l;
        }

        public static List<OutFile> FromJson(object v, string pictures)
        {
            List<object> l = v as List<object>;
            if (l == null) return null;
            List<OutFile> r = new List<OutFile>();
            foreach (object x in l)
            {
                Dictionary<string, object> o = x as Dictionary<string, object>;
                string p = Program.FromStored(Json.Str(o, "p"));
                if (o == null || string.IsNullOrEmpty(p)) continue;
                OutFile f = new OutFile { Path = p, Name = Json.Str(o, "n") ?? System.IO.Path.GetFileName(p), Size = (long)Json.Num(o, "s"), Seconds = Json.Num(o, "d") };
                f.Shot = OutFiles.Kept(pictures, Json.Str(o, "x"));
                f.Kept = OutFiles.Kept(pictures, Json.Str(o, "k"));
                f.Title = Json.Str(o, "tt");
                f.Was = Program.FromStored(Json.Str(o, "w"));
                if (f.Was != null && !File.Exists(f.Was)) f.Was = null;
                f.Beside = Json.Int(o, "bs");
                f.After = Json.Str(o, "a");
                f.Also = FromJson(Json.Get(o, "al"), pictures);
                r.Add(f);
            }
            return r.Count > 0 ? OutFiles.Together(r) : null;
        }
    }

    static class OutFiles
    {
        public const int Max = 9;

        static readonly Regex TitleTag = new Regex(@"<title[^>]*>([^<]{1,300})</title>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static void Describe(OutFile f, ICollection<string> touched)
        {
            string ext = (System.IO.Path.GetExtension(f.Path ?? "") ?? "").ToLowerInvariant();
            if (ext != ".html" && ext != ".htm") return;
            try
            {
                string head = File.ReadAllText(f.Path);
                Match m = TitleTag.Match(head.Length > 20000 ? head.Substring(0, 20000) : head);
                if (m.Success) f.Title = Regex.Replace(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value), @"\s+", " ").Trim();
                if (string.IsNullOrEmpty(f.Title)) f.Title = System.IO.Path.GetFileNameWithoutExtension(f.Path);
                string dir = System.IO.Path.GetDirectoryName(f.Path) + "\\";
                HashSet<string> beside = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string t in touched) if (t.StartsWith(dir, StringComparison.OrdinalIgnoreCase) && !string.Equals(t, f.Path, StringComparison.OrdinalIgnoreCase) && File.Exists(t)) beside.Add(t);
                f.Beside = beside.Count;
            }
            catch (Exception) { }
        }

        static readonly string[] ModelExts = { ".stl", ".3mf", ".step", ".stp", ".obj", ".glb", ".gltf" };
        static readonly Regex Picture = new Regex(@"!\[(?:[^\[\]]|\[[^\]]*\])*\]\((" + Markdown.Address + @")\)", RegexOptions.CultureInvariant);
        static readonly Regex Link = new Regex(@"(?<!!)\[(?:[^\[\]]|\[[^\]]*\])*\]\((" + Markdown.Address + @")\)", RegexOptions.CultureInvariant);
        static readonly Regex Helper = new Regex(@"^-(?:views|3d|front|back|left|right|top|bottom|look|closeup|compare|shape|plate|strength\d*|moves?\d*|section-.*|cuts|apart|steps|step\d+|finished)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsChecks(string folder)
        {
            if (!string.Equals(System.IO.Path.GetFileName(folder.TrimEnd('\\', '/')), "checks", StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                string[] files = System.IO.Directory.GetFiles(folder);
                return files.Length > 0 && System.IO.Directory.GetDirectories(folder).Length == 0 && Array.TrueForAll(files, delegate(string f) { int at = f.LastIndexOf('-'); string s = Stem(f); while (at > 0 && !Helper.IsMatch(s.Substring(at))) at = s.LastIndexOf('-', at - 1); return at > 0 && f.EndsWith(".png", StringComparison.OrdinalIgnoreCase); });
            }
            catch (Exception) { return false; }
        }

        public static bool IsModel(string path) { return Array.IndexOf(ModelExts, (System.IO.Path.GetExtension(path ?? "") ?? "").ToLowerInvariant()) >= 0; }

        public static string Kept(string dir, string name)
        {
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0) return null;
            string full = System.IO.Path.Combine(dir, name);
            return File.Exists(full) ? full : null;
        }

        public static List<string> PictureUrls(string text) { return Urls(Picture, text); }

        public static List<string> LinkUrls(string text) { return Urls(Link, text); }

        public static List<string> Named(string text, ICollection<string> created)
        {
            List<string> l = new List<string>();
            if (string.IsNullOrEmpty(text)) return l;
            foreach (string f in created)
            {
                string n = System.IO.Path.GetFileName(f);
                if (n.Length > 0 && Regex.IsMatch(text, @"(?<![\w.-])" + Regex.Escape(n) + @"(?![\w-]|\.\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) l.Add(f);
            }
            if (l.Count > 3) l.RemoveAll(delegate(string f) { return !Goods(f); });
            l.Sort(delegate(string x, string y) { return text.IndexOf(System.IO.Path.GetFileName(x), StringComparison.OrdinalIgnoreCase).CompareTo(text.IndexOf(System.IO.Path.GetFileName(y), StringComparison.OrdinalIgnoreCase)); });
            return l.Count <= 8 ? l : new List<string>();
        }

        static readonly HashSet<string> Supplies = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".woff", ".woff2", ".ttf", ".otf", ".eot", ".ico", ".wav", ".mp3", ".ogg", ".m4a", ".bin", ".dat", ".dll", ".pdb", ".wasm", ".glb", ".gltf" };

        public static bool Goods(string f) { return !Supplies.Contains(Ext(f)) && (IsModel(f) || Attachments.NotText(f) && !ToolKit.IsImagePath(f)); }

        static List<string> Urls(Regex rx, string text)
        {
            List<string> l = new List<string>();
            if (string.IsNullOrEmpty(text) || text.IndexOf("](", StringComparison.Ordinal) < 0) return l;
            foreach (Match m in rx.Matches(text))
            {
                string u = Markdown.Destination(m.Groups[1].Value);
                if (u.Length > 0 && !l.Contains(u)) l.Add(u);
            }
            return l;
        }

        static readonly HashSet<string> Texts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".html", ".htm", ".css", ".js", ".mjs", ".jsx", ".ts", ".tsx", ".vue", ".svelte", ".php", ".md", ".svg", ".json", ".xml", ".xaml", ".cs", ".py", ".pyw", ".txt", ".tex" };

        static string TextOf(ICollection<string> files, bool pages)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string f in files)
                try
                {
                    string e = Ext(f);
                    if (!Texts.Contains(e) || pages && Array.IndexOf(new[] { ".html", ".htm", ".css", ".md" }, e) < 0) continue;
                    FileInfo fi = new FileInfo(f);
                    if (fi.Exists && fi.Length < 4 * 1024 * 1024) sb.Append(Encoding.UTF8.GetString(ToolKit.ReadShared(f))).Append('\n');
                }
                catch (Exception) { }
            return sb.ToString();
        }

        public static void Tidy(RunChangeLog log, string answer)
        {
            if (log == null) return;
            List<string> fetched = log.Fetched();
            if (fetched.Count == 0) return;
            string all = TextOf(log.NetPaths(), false), pages = TextOf(log.NetPaths(), true);
            if (!fetched.Exists(delegate(string f) { return pages.IndexOf(System.IO.Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0; })) return;
            all += "\n" + answer;
            foreach (string f in fetched)
                if (all.IndexOf(System.IO.Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) < 0 && !UsedNear(f)) RecycleBin.Send(f);
        }

        static bool UsedNear(string f)
        {
            string name = System.IO.Path.GetFileName(f), dir = System.IO.Path.GetDirectoryName(f);
            try
            {
                List<string> near = new List<string>();
                foreach (string d in new[] { dir, System.IO.Path.GetDirectoryName(dir) })
                {
                    if (string.IsNullOrEmpty(d)) continue;
                    foreach (string p in Directory.GetFiles(d)) if (near.Count < 200 && Array.IndexOf(new[] { ".html", ".htm", ".css", ".js", ".md", ".json" }, Ext(p)) >= 0) near.Add(p);
                }
                return TextOf(near, false).IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch (Exception) { return true; }
        }

        static readonly HashSet<string> Results = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".exe", ".msi", ".pdf", ".docx", ".xlsx", ".pptx", ".odt", ".ods", ".odp", ".epub", ".apk", ".zip" };

        public static bool Result(string f) { return Results.Contains(Ext(f)); }

        public static List<string> Fresh(string folder, DateTime since, ICollection<string> known)
        {
            Dictionary<string, KeyValuePair<DateTime, string>> found = new Dictionary<string, KeyValuePair<DateTime, string>>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> have = new HashSet<string>(known, StringComparer.OrdinalIgnoreCase);
            Queue<string> todo = new Queue<string>();
            if (!string.IsNullOrEmpty(folder)) todo.Enqueue(folder);
            int looked = 0, files = 0;
            while (todo.Count > 0 && looked++ < 200 && files < 4000)
            {
                string d = todo.Dequeue();
                try
                {
                    foreach (FileInfo f in new DirectoryInfo(d).GetFiles())
                    {
                        files++;
                        if (f.LastWriteTimeUtc < since || have.Contains(f.FullName) || !Worth(f.FullName)) continue;
                        KeyValuePair<DateTime, string> was;
                        if (!found.TryGetValue(f.Name, out was) || was.Key < f.LastWriteTimeUtc) found[f.Name] = new KeyValuePair<DateTime, string>(f.LastWriteTimeUtc, f.FullName);
                    }
                    foreach (DirectoryInfo sub in new DirectoryInfo(d).GetDirectories())
                        if (Array.IndexOf(Skipped, sub.Name.ToLowerInvariant()) < 0 && (sub.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden)) == 0) todo.Enqueue(sub.FullName);
                }
                catch (Exception) { }
            }
            List<string> l = new List<string>();
            foreach (KeyValuePair<DateTime, string> v in found.Values) l.Add(v.Value);
            return l;
        }

        static readonly string[] Skipped = { "node_modules", ".git", "obj", "__pycache__", ".venv", "venv", "site-packages", "packages", ".vs", ".next", ".cache" };

        public static HashSet<string> Parts(ICollection<string> changed, RunChangeLog log)
        {
            HashSet<string> l = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string pages = TextOf(changed, true);
            bool program = false;
            foreach (string f in changed) if (Ext(f) == ".exe" || Ext(f) == ".msi") program = true;
            foreach (string f in changed)
            {
                string e = Ext(f);
                if (program && e == ".ico") l.Add(f);
                bool part = ToolKit.IsImagePath(f) || e == ".svg" || e == ".css" || e == ".js" || e == ".woff2" || e == ".ttf" || IsModel(f) && pages.IndexOf("data-model", StringComparison.OrdinalIgnoreCase) >= 0;
                if (log != null && log.IsPart(f) || Aside.IsMatch(f) || part && pages.IndexOf(System.IO.Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0) l.Add(f);
            }
            return l;
        }

        public static List<OutFile> Pick(ICollection<string> changed, ICollection<string> created, ICollection<string> linked, ICollection<string> shown) { return Pick(changed, created, linked, shown, null); }

        public static List<OutFile> Pick(ICollection<string> changed, ICollection<string> created, ICollection<string> linked, ICollection<string> shown, HashSet<string> parts)
        {
            HashSet<string> made = new HashSet<string>(created, StringComparer.OrdinalIgnoreCase), seen = new HashSet<string>(shown, StringComparer.OrdinalIgnoreCase);
            List<string> all = new List<string>();
            foreach (string f in changed) if (Worth(f)) all.Add(f);
            HashSet<string> stems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in all)
                if (IsModel(f) || Ext(f) == ".svg" || Ext(f) == ".dxf")
                {
                    stems.Add(Stem(f));
                    if (Whole(f)) stems.Add(Stem(f).Substring(0, Stem(f).Length - Joined.Length));
                }
            List<string> pick = new List<string>();
            foreach (string f in linked) if (all.Exists(delegate(string x) { return Same(x, f); }) && !Has(pick, f) && !seen.Contains(f)) pick.Add(f);
            List<string>[] rest = { new List<string>(), new List<string>(), new List<string>() };
            List<string> plain = new List<string>();
            foreach (string f in all)
            {
                if (Has(pick, f) || seen.Contains(f) || parts != null && parts.Contains(f)) continue;
                bool picture = ToolKit.IsImagePath(f);
                if (picture && HelperOf(f, stems)) continue;
                if (Ext(f) == ".scad" && stems.Contains(Stem(f))) continue;
                if (IsModel(f)) rest[0].Add(f);
                else if (picture) rest[1].Add(f);
                else if (Attachments.NotText(f)) rest[2].Add(f);
                else if (made.Contains(f)) plain.Add(f);
            }
            if (pick.Exists(delegate(string x) { return !ToolKit.IsImagePath(x) && !IsModel(x); })) rest[1].Clear();
            foreach (List<string> r in rest) pick.AddRange(r);
            foreach (string f in all) if (Ext(f) == ".scad" && !Has(pick, f) && pick.Exists(delegate(string x) { return IsModel(x) && Same(Stem(x), Stem(f)); })) pick.Add(f);
            int put = pick.FindIndex(Whole);
            if (put < 0) put = pick.FindIndex(delegate(string x) { return Ext(x) == ".exe" || Ext(x) == ".msi"; });
            if (put > 0) { string f = pick[put]; pick.RemoveAt(put); pick.Insert(0, f); }
            if (pick.Count == 0 && plain.Count <= 3) pick.AddRange(plain);
            if (pick.Count == 0 && parts != null && parts.Count > 0 && !all.Exists(seen.Contains)) return Pick(changed, created, linked, shown, null);
            List<OutFile> l = new List<OutFile>();
            foreach (string f in pick)
            {
                OutFile o = new OutFile { Path = f, Name = System.IO.Path.GetFileName(f) };
                try { o.Size = new FileInfo(f).Length; } catch (Exception) { }
                if (Whole(f)) o.Title = System.IO.Path.GetFileName(Stem(f)).Substring(0, System.IO.Path.GetFileName(Stem(f)).Length - Joined.Length) + ", put together";
                l.Add(o);
            }
            return Together(l);
        }

        static readonly string[] Leads = { ".3mf", ".stl", ".glb", ".gltf", ".obj", ".step", ".stp" };

        public static List<OutFile> Together(List<OutFile> files)
        {
            List<OutFile> l = new List<OutFile>();
            foreach (OutFile f in files)
            {
                bool code = Ext(f.Path) == ".scad";
                int at = !f.Model && !code ? -1 : l.FindIndex(delegate(OutFile x) { return (x.Model || Ext(x.Path) == ".scad") && Same(Stem(x.Path), Stem(f.Path)); });
                if (at < 0) { l.Add(f); continue; }
                OutFile lead = l[at], less = f;
                if (Array.IndexOf(Leads, Ext(f.Path)) >= 0 && (Array.IndexOf(Leads, Ext(lead.Path)) < 0 || Array.IndexOf(Leads, Ext(f.Path)) < Array.IndexOf(Leads, Ext(lead.Path)))) { lead = f; less = l[at]; l[at] = f; }
                List<OutFile> also = lead.Also ?? new List<OutFile>();
                if (less.Also != null) also.AddRange(less.Also);
                less.Also = null;
                also.Add(less);
                lead.Also = also;
            }
            return l;
        }

        const string Joined = "-assembled";
        static bool Whole(string f) { return Ext(f) == ".3mf" && Stem(f).EndsWith(Joined, StringComparison.OrdinalIgnoreCase); }

        static bool HelperOf(string picture, HashSet<string> stems)
        {
            string s = Stem(picture);
            foreach (string m in stems) if (s.Length > m.Length && s.StartsWith(m, StringComparison.OrdinalIgnoreCase) && Helper.IsMatch(s.Substring(m.Length))) return true;
            return false;
        }

        public static string HelperPicture(string model)
        {
            string stem = Stem(model), side = Beside(stem);
            foreach (string end in LookEnds) if (File.Exists(side + end)) return side + end;
            foreach (string end in LookEnds) if (File.Exists(stem + end)) return stem + end;
            return null;
        }

        public static string Beside(string stem) { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(stem) ?? "", "checks", System.IO.Path.GetFileName(stem)); }

        static readonly System.Text.RegularExpressions.Regex Aside = new System.Text.RegularExpressions.Regex(@"[\\/](?:checks?|looks?|tests?|scrap|drafts?|te?mp|unused|old)[\\/][^\\/]+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static readonly string[] LookEnds = { "-3d.png", "-look.png", "-views.png" };

        public static bool Look(string picture) { return Array.Exists(LookEnds, delegate(string e) { return picture.EndsWith(e, StringComparison.OrdinalIgnoreCase); }); }

        public static bool Shows(string file, string model) { return Same(Stem(file), Stem(model)) || Array.Exists(LookEnds, delegate(string e) { return Same(file, Stem(model) + e) || Same(file, Beside(Stem(model)) + e); }); }

        public static string Without(string text, string url)
        {
            StringBuilder sb = new StringBuilder();
            string[] lines = text.Split('\n');
            bool fence = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("```", StringComparison.Ordinal)) fence = !fence;
                Match m = fence ? Match.Empty : Picture.Match(t);
                if (m.Success && m.Length == t.Length && Markdown.Destination(m.Groups[1].Value) == url)
                {
                    if (i + 1 < lines.Length && lines[i + 1].Trim().Length == 0) i++;
                    continue;
                }
                sb.Append(lines[i]);
                if (i + 1 < lines.Length) sb.Append('\n');
            }
            return sb.ToString().TrimEnd();
        }

        static readonly Regex Alone = new Regex(@"^\s*(?:[-*\u2022]\s+|\d+[.)]\s+)?(?:\*\*|__|\*|_)?(!?\[(?:[^\[\]]|\[[^\]]*\])*\]\((?<url>" + Markdown.Address + @")\))(?:\*\*|__|\*|_)?\s*[.:]?\s*$", RegexOptions.CultureInvariant);

        static readonly Regex Row = new Regex(@"^\s*(?:[-*\u2022]\s+|\d+[.)]\s+)", RegexOptions.CultureInvariant);

        public static string Bare(string text, Func<string, bool, bool> carded, Action<string, string> dropped = null)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("](", StringComparison.Ordinal) < 0) return text;
            List<string> keep = new List<string>();
            bool fence = false, gone = false;
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            Predicate<string> only = delegate(string s) { Match q = Alone.Match(s); return q.Success && carded(Markdown.Destination(q.Groups["url"].Value), s.IndexOf("![", StringComparison.Ordinal) >= 0); };
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.TrimStart().StartsWith("```", StringComparison.Ordinal)) fence = !fence;
                bool drop = !fence && only(line);
                if (drop && Row.IsMatch(line))
                {
                    for (int j = i - 1; j >= 0 && drop && lines[j].Trim().Length > 0 && (Row.IsMatch(lines[j]) || lines[j].StartsWith(" ", StringComparison.Ordinal)); j--) drop = only(lines[j]);
                    for (int j = i + 1; j < lines.Length && drop && lines[j].Trim().Length > 0; j++) drop = only(lines[j]);
                }
                if (drop)
                {
                    gone = true;
                    if (dropped != null) dropped(Markdown.Destination(Alone.Match(line).Groups["url"].Value), Line(keep));
                    int last = keep.FindLastIndex(delegate(string x) { return x.Trim().Length > 0; });
                    if (last >= 0 && keep[last].TrimEnd().EndsWith(":", StringComparison.Ordinal) && !keep[last].TrimStart().StartsWith("#", StringComparison.Ordinal)) keep[last] = keep[last].TrimEnd().TrimEnd(':') + ".";
                    continue;
                }
                if (line.Trim().Length == 0 && keep.Count > 0 && keep[keep.Count - 1].Trim().Length == 0 && !fence) continue;
                keep.Add(line);
            }
            string less = string.Join("\n", keep.ToArray()).Trim();
            return gone && less.Length > 0 ? less : text;
        }

        static string Line(List<string> above)
        {
            string l = above.FindLast(delegate(string x) { return x.Trim().Length > 0; });
            return l == null ? "" : l.Trim();
        }

        public static string Above(string text, string url)
        {
            string last = "";
            foreach (string l in (text ?? "").Split('\n'))
            {
                if (url.Length > 0 && l.IndexOf(url, StringComparison.Ordinal) >= 0) return last;
                if (l.Trim().Length > 0) last = l.Trim();
            }
            return null;
        }

        static string Letters(string s) { return Regex.Replace(s ?? "", @"[^\p{L}\p{N}]+", " ").Trim(); }

        public static int Spot(List<MdBlock> blocks, OutFile f, out bool linked)
        {
            linked = true;
            if (f.After != null)
            {
                string above = Letters(Regex.Replace(f.After, @"\[([^\]]*)\]\([^)]*\)|^\s*(?:[-*+]|\d+[.)])\s+", "$1"));
                if (above.Length == 0) return 0;
                for (int i = 0; i < blocks.Count; i++) if (blocks[i].Runs.Count > 0 && Letters(Markdown.PlainText(blocks[i].Runs)).IndexOf(above, StringComparison.OrdinalIgnoreCase) >= 0) return End(blocks, i);
            }
            List<string> names = new List<string> { f.Name };
            if (f.Also != null) foreach (OutFile o in f.Also) names.Add(o.Name);
            names.RemoveAll(string.IsNullOrEmpty);
            for (int i = 0; i < blocks.Count; i++) if (names.Exists(delegate(string n) { return blocks[i].Runs.Exists(delegate(MdRun r) { return Points(r.Link, n); }); })) return End(blocks, i);
            linked = false;
            for (int i = 0; i < blocks.Count; i++)
            {
                MdBlock b = blocks[i];
                if (names.Exists(delegate(string n) { return b.Runs.Count > 0 && Whole(Markdown.PlainText(b.Runs), n) || b.Rows != null && b.Rows.Exists(delegate(List<string> row) { return row.Exists(delegate(string c) { return Whole(c, n); }); }); })) return End(blocks, i);
            }
            return -1;
        }

        static bool Points(string link, string name)
        {
            if (link == null) return false;
            string l = link.Replace('/', '\\').TrimEnd('\\');
            return string.Equals(l, name, StringComparison.OrdinalIgnoreCase) || l.EndsWith("\\" + name, StringComparison.OrdinalIgnoreCase) || l.IndexOf('%') >= 0 && Points(Uri.UnescapeDataString(link), name);
        }

        public static int Last(List<MdBlock> blocks)
        {
            int i = blocks.Count - 1;
            while (i >= 0 && blocks[i].Kind == MdKind.Item && blocks[i].Runs.Exists(delegate(MdRun r) { return r.Link != null && r.Link.StartsWith("http", StringComparison.OrdinalIgnoreCase); })) i--;
            if (i < 0 || i == blocks.Count - 1) return blocks.Count - 1;
            string head = Markdown.PlainText(blocks[i].Runs).Trim();
            if (blocks[i].Kind == MdKind.Heading || head.Length > 0 && head.Length < 60 && (head.EndsWith(":", StringComparison.Ordinal) || blocks[i].Runs.TrueForAll(delegate(MdRun r) { return (r.Style & MdRun.Bold) != 0; }))) i--;
            return i >= 0 ? i : blocks.Count - 1;
        }

        public static int Sort(OutFile f) { return f.Model ? 1 : f.Video ? 2 : ToolKit.IsImagePath(f.Path) ? 3 : Ext(f.Name) == ".html" || Ext(f.Name) == ".htm" ? 4 : 5; }

        public static bool Kin(OutFile f, OutFile named)
        {
            string a = System.IO.Path.GetFileNameWithoutExtension(f.Name), b = System.IO.Path.GetFileNameWithoutExtension(named.Name);
            bool begins = Math.Min(a.Length, b.Length) >= 3 && (a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase));
            bool pic = ToolKit.IsImagePath(f.Path), other = ToolKit.IsImagePath(named.Path);
            if (pic || other) return pic && other;
            return begins || !f.Model && !named.Model && Same(Ext(f.Name), Ext(named.Name));
        }

        static bool Whole(string text, string name) { return Regex.IsMatch(text ?? "", @"(?<![\w.-])" + Regex.Escape(name) + @"(?![\w-]|\.\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }

        static int End(List<MdBlock> blocks, int i)
        {
            bool leads = blocks[i].Runs.Count > 0 && Markdown.PlainText(blocks[i].Runs).TrimEnd().EndsWith(":", StringComparison.Ordinal);
            if (blocks[i].Kind == MdKind.Item || leads && i + 1 < blocks.Count && blocks[i + 1].Kind == MdKind.Item) while (i + 1 < blocks.Count && blocks[i + 1].Kind == MdKind.Item) i++;
            else if (leads && i + 1 < blocks.Count && (blocks[i + 1].Kind == MdKind.Table || blocks[i + 1].Kind == MdKind.Code)) i++;
            return i;
        }

        static string Ext(string f) { return (System.IO.Path.GetExtension(f) ?? "").ToLowerInvariant(); }

        static string Stem(string f) { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(f) ?? "", System.IO.Path.GetFileNameWithoutExtension(f)); }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        static bool Has(List<string> l, string f) { return l.Exists(delegate(string x) { return Same(x, f); }); }

        static bool Worth(string f)
        {
            try
            {
                if (string.IsNullOrEmpty(f) || !File.Exists(f)) return false;
                foreach (string part in f.Split('\\', '/')) if (part == "node_modules" || part == ".git" || part == "obj" || part == "__pycache__") return false;
                return !System.IO.Path.GetFileName(f).StartsWith(".", StringComparison.Ordinal);
            }
            catch (Exception) { return false; }
        }

        const long Largest = 60L * 1024 * 1024;

        static readonly string[] Programs = { ".exe", ".dll", ".msi", ".com" };

        public static bool Keeps(string file) { return !ToolKit.IsImagePath(file) && Array.IndexOf(Programs, Ext(file)) < 0; }

        public static string Earlier(string kept, string name, string now, string dir)
        {
            try
            {
                string stem = System.IO.Path.GetFileNameWithoutExtension(name), ext = System.IO.Path.GetExtension(name), to = System.IO.Path.Combine(System.IO.Path.Combine(dir, System.IO.Path.GetFileNameWithoutExtension(kept)), stem + " (earlier version)" + ext);
                if (File.Exists(to)) return to;
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to));
                string low = ext.ToLowerInvariant();
                if (now != null && (low == ".html" || low == ".htm"))
                {
                    string page = Encoding.UTF8.GetString(File.ReadAllBytes(kept)).TrimStart('\uFEFF'), self = new Uri(to).AbsoluteUri, at = "<base href=\"" + new Uri(System.IO.Path.GetDirectoryName(now) + "\\").AbsoluteUri + "\">";
                    page = Regex.Replace(page, @"(\shref\s*=\s*[""'])#", delegate(Match m) { return m.Groups[1].Value + self + "#"; }, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    Match head = Regex.Match(page, @"<head[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    File.WriteAllText(to, head.Success ? page.Insert(head.Index + head.Length, at) : at + page, new UTF8Encoding(true));
                }
                else File.Copy(kept, to);
                File.SetAttributes(to, FileAttributes.ReadOnly);
                return to;
            }
            catch (Exception) { return null; }
        }

        public static void KeepVersion(string file, string dir, Action<string> done)
        {
            Thread t = new Thread(delegate() { done(KeepPicture(file, dir)); });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        public static string ModelOf(string shot)
        {
            foreach (string e in ModelExts) { string f = Stem(shot) + e; if (File.Exists(f)) return f; }
            return null;
        }

        static void KeepBeside(string model, string shot)
        {
            string to = Stem(shot) + Ext(model);
            if (!File.Exists(to) && new FileInfo(model).Length <= Largest) File.Copy(model, to);
        }

        public static bool SameContent(string a, string b)
        {
            try
            {
                if (Same(a, b)) return true;
                using (FileStream x = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (FileStream y = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (x.Length != y.Length) return false;
                    byte[] p = new byte[1 << 16], q = new byte[1 << 16];
                    int n;
                    while ((n = x.Read(p, 0, p.Length)) > 0)
                    {
                        int m = 0, k;
                        while (m < n && (k = y.Read(q, m, n - m)) > 0) m += k;
                        if (m < n) return false;
                        for (int i = 0; i < n; i++) if (p[i] != q[i]) return false;
                    }
                    return true;
                }
            }
            catch (Exception) { return false; }
        }

        public static string KeepPicture(string file, string dir)
        {
            try
            {
                FileInfo fi = new FileInfo(file);
                if (!fi.Exists || fi.Length == 0 || fi.Length > (Keeps(file) ? Largest : 30L * 1024 * 1024)) return null;
                byte[] b = File.ReadAllBytes(file);
                string name;
                using (SHA256 sha = SHA256.Create()) name = Hex(sha.ComputeHash(b)) + Ext(file);
                string to = System.IO.Path.Combine(dir, name);
                if (File.Exists(to)) return to;
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(to + ".tmp", b);
                File.Move(to + ".tmp", to);
                return to;
            }
            catch (Exception) { return null; }
        }

        public static string ShotName(string model)
        {
            try
            {
                FileInfo fi = new FileInfo(model);
                using (SHA256 sha = SHA256.Create())
                    return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(model.ToLowerInvariant() + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks)));
            }
            catch (Exception) { return null; }
        }

        static string Hex(byte[] h)
        {
            StringBuilder sb = new StringBuilder(24);
            for (int i = 0; i < 12; i++) sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }

        static readonly object drawing = new object();

        public static string KeepBytes(byte[] png, string dir)
        {
            try
            {
                string name;
                using (SHA256 sha = SHA256.Create()) name = Hex(sha.ComputeHash(png)) + (png.Length > 2 && png[0] == 0xFF && png[1] == 0xD8 ? ".jpg" : ".png");
                string to = System.IO.Path.Combine(dir, name);
                if (File.Exists(to)) return to;
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(to + ".tmp", png);
                File.Move(to + ".tmp", to);
                return to;
            }
            catch (Exception) { return null; }
        }

        public static void DrawPdf(string pdf, string dir, Action<string> done)
        {
            Thread t = new Thread(delegate()
            {
                string made = null;
                lock (drawing)
                {
                    try
                    {
                        List<double[]> sizes;
                        List<byte[]> pages = Workspace.WinRt.PdfPages(pdf, null, new List<int> { 0 }, 760, out sizes);
                        if (pages.Count > 0) made = KeepBytes(pages[0], dir);
                    }
                    catch (Exception) { }
                }
                done(made);
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        public static void DrawModel(string model, string dir, Action<string> done)
        {
            string name = ShotName(model);
            Thread t = new Thread(delegate()
            {
                string made = null;
                lock (drawing)
                {
                    try
                    {
                        string to = name == null ? null : System.IO.Path.Combine(dir, name);
                        if (to != null && ModelShot.CanDraw(model))
                        {
                            made = File.Exists(to + ".png") ? to + ".png" : File.Exists(to + "-tint.png") ? to + "-tint.png" : ModelShot.Save(model, to, 720, 540);
                            if (made != null) KeepBeside(model, made);
                        }
                        if (made == null)
                        {
                            string helper = HelperPicture(model);
                            if (helper != null) made = KeepPicture(helper, dir);
                        }
                    }
                    catch (Exception) { }
                }
                done(made);
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        public static string FindIn(string dir, string name)
        {
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(name)) return null;
            string best = null;
            DateTime when = DateTime.MinValue;
            Queue<string> todo = new Queue<string>();
            todo.Enqueue(dir);
            int looked = 0;
            while (todo.Count > 0 && looked++ < 600)
            {
                string d = todo.Dequeue();
                try
                {
                    string f = System.IO.Path.Combine(d, name);
                    if (File.Exists(f))
                    {
                        DateTime w = File.GetLastWriteTimeUtc(f);
                        if (best == null || w > when) { best = f; when = w; }
                    }
                    foreach (string sub in Directory.GetDirectories(d))
                    {
                        string n = System.IO.Path.GetFileName(sub);
                        if (n != "node_modules" && n != ".git" && (File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) todo.Enqueue(sub);
                    }
                }
                catch (Exception) { }
            }
            return best;
        }
    }
}
