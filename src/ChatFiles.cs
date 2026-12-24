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
        public string Path, Name = "", Shot;
        public long Size = -1;
        public double Seconds;
        public bool Busy;
        public Rectangle At;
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

        public static List<object> ToJson(List<OutFile> list)
        {
            List<object> l = new List<object>();
            foreach (OutFile f in list)
            {
                Dictionary<string, object> o = Json.O("p", Program.ToStored(f.Path) ?? f.Path, "n", f.Name, "s", (double)f.Size);
                if (f.Shot != null) o["x"] = System.IO.Path.GetFileName(f.Shot);
                if (f.Seconds > 0) o["d"] = f.Seconds;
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
                r.Add(f);
            }
            return r.Count > 0 ? r : null;
        }
    }

    static class OutFiles
    {
        public const int Max = 8;
        static readonly string[] ModelExts = { ".stl", ".3mf", ".step", ".stp", ".obj", ".glb", ".gltf" };
        static readonly Regex Picture = new Regex(@"!\[(?:[^\[\]]|\[[^\]]*\])*\]\(((?:[^()\n]|\([^()\n]*\))+)\)", RegexOptions.CultureInvariant);
        static readonly Regex Link = new Regex(@"(?<!!)\[(?:[^\[\]]|\[[^\]]*\])*\]\(((?:[^()\n]|\([^()\n]*\))+)\)", RegexOptions.CultureInvariant);
        static readonly Regex Helper = new Regex(@"^-(?:views|3d|front|back|left|right|top|bottom|look|closeup|compare|shape|plate|strength|move\d*|section-.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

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
            return l.Count <= 3 ? l : new List<string>();
        }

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

        static readonly string[] Pages = { ".html", ".htm", ".css", ".md" };

        static string TextOf(ICollection<string> files)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string f in files)
                try
                {
                    if (Array.IndexOf(Pages, Ext(f)) < 0) continue;
                    FileInfo fi = new FileInfo(f);
                    if (fi.Exists && fi.Length < 4 * 1024 * 1024) sb.Append(Encoding.UTF8.GetString(ToolKit.ReadShared(f))).Append('\n');
                }
                catch (Exception) { }
            return sb.ToString();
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

        public static HashSet<string> Parts(ICollection<string> changed)
        {
            HashSet<string> l = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string pages = TextOf(changed);
            bool program = false;
            foreach (string f in changed) if (Ext(f) == ".exe" || Ext(f) == ".msi") program = true;
            foreach (string f in changed)
            {
                string e = Ext(f);
                if (program && e == ".ico") l.Add(f);
                bool part = ToolKit.IsImagePath(f) || e == ".svg" || e == ".css" || e == ".js" || e == ".woff2" || e == ".ttf";
                if (part && pages.IndexOf(System.IO.Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0) l.Add(f);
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
                    if (Whole(f)) stems.Add(Stem(f).Substring(0, Stem(f).Length - Together.Length));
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
            foreach (List<string> r in rest) pick.AddRange(r);
            int put = pick.FindIndex(Whole);
            if (put < 0) put = pick.FindIndex(delegate(string x) { return Ext(x) == ".exe" || Ext(x) == ".msi"; });
            if (put > 0) { string f = pick[put]; pick.RemoveAt(put); pick.Insert(0, f); }
            if (pick.Count == 0 && plain.Count <= 3) pick.AddRange(plain);
            if (pick.Count == 0 && parts != null && parts.Count > 0) return Pick(changed, created, linked, shown, null);
            List<OutFile> l = new List<OutFile>();
            foreach (string f in pick)
            {
                OutFile o = new OutFile { Path = f, Name = System.IO.Path.GetFileName(f) };
                try { o.Size = new FileInfo(f).Length; } catch (Exception) { }
                l.Add(o);
            }
            return l;
        }

        const string Together = "-assembled";
        static bool Whole(string f) { return Ext(f) == ".3mf" && Stem(f).EndsWith(Together, StringComparison.OrdinalIgnoreCase); }

        static bool HelperOf(string picture, HashSet<string> stems)
        {
            string s = Stem(picture);
            foreach (string m in stems) if (s.Length > m.Length && s.StartsWith(m, StringComparison.OrdinalIgnoreCase) && Helper.IsMatch(s.Substring(m.Length))) return true;
            return false;
        }

        public static string HelperPicture(string model)
        {
            string stem = Stem(model);
            foreach (string end in new[] { "-3d.png", "-look.png", "-views.png" }) if (File.Exists(stem + end)) return stem + end;
            return null;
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

        public static string KeepPicture(string file, string dir)
        {
            try
            {
                FileInfo fi = new FileInfo(file);
                if (!fi.Exists || fi.Length == 0 || fi.Length > 30L * 1024 * 1024) return null;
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
                using (SHA256 sha = SHA256.Create()) name = Hex(sha.ComputeHash(png)) + ".png";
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
                        List<byte[]> pages = Workspace.WinRt.PdfPages(pdf, null, new List<int> { 1 }, 760, out sizes);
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
                            made = File.Exists(to + ".png") ? to + ".png" : File.Exists(to + "-tint.png") ? to + "-tint.png" : ModelShot.Save(model, to, 720, 540);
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
