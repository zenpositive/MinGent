using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    class FileTarget
    {
        public TabInfo Tab;
        public string Full;
        public string Name { get { return Tab != null ? Tab.Display : Full; } }
    }

    static class StrayBytes
    {
        public static string Read(byte[] b, int at)
        {
            StringBuilder sb = new StringBuilder(b.Length);
            UTF8Encoding strict = new UTF8Encoding(false, true);
            for (int i = at; i < b.Length; )
            {
                int c = b[i], len = c < 0x80 ? 1 : c >= 0xC2 && c < 0xE0 ? 2 : c >= 0xE0 && c < 0xF0 ? 3 : c >= 0xF0 && c < 0xF5 ? 4 : 0;
                bool ok = len > 0 && i + len <= b.Length;
                for (int k = 1; ok && k < len; k++) if ((b[i + k] & 0xC0) != 0x80) ok = false;
                if (ok && len > 1)
                {
                    try
                    {
                        string s = strict.GetString(b, i, len);
                        if (s.Length == 1 && s[0] >= '\uF780' && s[0] <= '\uF7FF') return null;
                        sb.Append(s);
                    }
                    catch (DecoderFallbackException) { ok = false; }
                }
                else if (ok) sb.Append((char)c);
                if (ok) i += len;
                else { sb.Append((char)(0xF700 + c)); i++; }
            }
            return sb.ToString();
        }

        public static byte[] Write(string s, bool mark)
        {
            using (MemoryStream m = new MemoryStream())
            {
                if (mark) m.Write(new byte[] { 0xEF, 0xBB, 0xBF }, 0, 3);
                int from = 0;
                for (int i = 0; i <= s.Length; i++)
                {
                    bool raw = i < s.Length && s[i] >= '\uF780' && s[i] <= '\uF7FF';
                    if (!raw && i < s.Length) continue;
                    if (i > from) { byte[] part = new UTF8Encoding(false).GetBytes(s.Substring(from, i - from)); m.Write(part, 0, part.Length); }
                    if (raw) m.WriteByte((byte)(s[i] - 0xF700));
                    from = i + 1;
                }
                return m.ToArray();
            }
        }
    }

    static class ToolKit
    {
        public const string StillEmpty = "The workspace is empty: this chat hasn't made any files yet.";

        public static bool Unborn(ToolContext ctx, string folder)
        {
            return ctx.Cfg.WorkspaceIsDefault && string.Equals((folder ?? "").TrimEnd('\\', '/'), (ctx.Workspace ?? "").TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        public static byte[] ReadShared(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (MemoryStream ms = new MemoryStream())
            {
                fs.CopyTo(ms);
                return ms.ToArray();
            }
        }

        public static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".git", ".svn", ".hg", ".vs", ".idea", "node_modules", "bin", "obj", "dist", "build", "out", "target",
            "__pycache__", ".venv", "venv", ".next", ".nuxt", "packages", ".gradle", "coverage", ".cache", ".mypy_cache", ".pytest_cache", ".tox",
            "Code Cache", "Cache_Data", "CacheStorage", "GPUCache", "DawnCache", "DawnWebGPUCache", "DawnGraphiteCache", "GraphiteDawnCache", "GrShaderCache", "ShaderCache", "INetCache", "$RECYCLE.BIN", "System Volume Information" };

        public static FileTarget Resolve(ToolContext ctx, string path, bool withText, out string error)
        {
            FileTarget t = Find(ctx, path, withText, out error);
            if (t != null && withText && t.Tab != null && t.Tab.TooLarge)
            {
                error = "it is open in the tab " + t.Tab.Title + " with more than 8 million characters, which is too large for the agent's file tools. Nothing was read or changed";
                return null;
            }
            return t;
        }

        static FileTarget Find(ToolContext ctx, string path, bool withText, out string error)
        {
            error = null;
            FileTarget t = new FileTarget();
            string p = (path ?? "").Trim();
            if (p.Length == 0) { error = "path is required"; return null; }
            List<TabInfo> tabs = ctx.Editor.Tabs(false);
            foreach (TabInfo tab in tabs)
                if (tab.Untitled && string.Equals(tab.Title, p.Trim('"', '\''), StringComparison.OrdinalIgnoreCase))
                {
                    t.Tab = withText ? ctx.Editor.FindTab(tab.Key, true) : tab;
                    if (t.Tab == null) { error = "that tab was just closed"; return null; }
                    return t;
                }
            string full = AgentPaths.Resolve(p, ctx.Workspace, out error);
            if (full == null) return null;
            t.Full = full;
            foreach (TabInfo tab in tabs)
                if (tab.Path != null && string.Equals(tab.Path, full, StringComparison.OrdinalIgnoreCase))
                {
                    t.Tab = withText ? ctx.Editor.FindTab(tab.Key, true) : tab;
                    return t;
                }
            if (!File.Exists(full) && p.IndexOfAny(new char[] { '\\', '/' }) < 0)
            {
                TabInfo only = null;
                int n = 0;
                foreach (TabInfo tab in tabs)
                    if (tab.Path != null && string.Equals(System.IO.Path.GetFileName(tab.Path), p, StringComparison.OrdinalIgnoreCase)) { only = tab; n++; }
                if (n == 1)
                {
                    t.Tab = withText ? ctx.Editor.FindTab(only.Key, true) : only;
                    t.Full = only.Path;
                }
            }
            return t;
        }

        public static string ReadDisk(string full, out int enc, out string eol, out string error)
        {
            enc = 0;
            eol = "\r\n";
            error = null;
            try
            {
                FileInfo fi = new FileInfo(full);
                if (!fi.Exists) { error = "file not found: " + full; return null; }
                if (fi.Length > 8L * 1024 * 1024) { error = "the file has " + ModelCatalog.Size(fi.Length) + ", and Mingent's file tools change files up to 8 MB. Change it with run_code or run_command, line by line into a new file, and keep the old one until the new one is right"; return null; }
                byte[] b = ReadShared(full);
                if (LooksBinary(b)) { error = "this is a binary file (" + ModelCatalog.Size(fi.Length) + "), not text"; return null; }
                bool stray;
                string text = Document.Decode(b, out enc, out stray);
                if (stray && enc <= 1) text = StrayBytes.Read(b, enc == 1 ? 3 : 0) ?? text;
                string e;
                Document.SplitLines(text, out e);
                eol = e ?? "\n";
                return Document.NormalizeNewlines(text);
            }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        public static bool LooksBinary(byte[] b)
        {
            int n = Math.Min(b.Length, 8192), zeros = 0;
            if (n >= 2 && ((b[0] == 0xFF && b[1] == 0xFE) || (b[0] == 0xFE && b[1] == 0xFF))) return false;
            for (int i = 0; i < n; i++) if (b[i] == 0) zeros++;
            return zeros > 0;
        }

        public static string WriteBytes(ToolContext ctx, string full, byte[] bytes)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(full);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    string missing = dir;
                    while (!string.IsNullOrEmpty(missing) && !Directory.Exists(System.IO.Path.GetDirectoryName(missing) ?? "")) missing = System.IO.Path.GetDirectoryName(missing);
                    Directory.CreateDirectory(dir);
                    if (!string.IsNullOrEmpty(missing)) ctx.Changes.MadeDir(missing);
                }
                ctx.Changes.Before(full);
                MainForm.WriteFile(full, bytes);
                ctx.Editor.FileChangedOnDisk(full);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        [ThreadStatic] public static string Converted;

        public static string WriteDisk(ToolContext ctx, string full, string text, int enc, string eol)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(full);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    string missing = dir;
                    while (!string.IsNullOrEmpty(missing) && !Directory.Exists(System.IO.Path.GetDirectoryName(missing) ?? "")) missing = System.IO.Path.GetDirectoryName(missing);
                    Directory.CreateDirectory(dir);
                    if (!string.IsNullOrEmpty(missing)) ctx.Changes.MadeDir(missing);
                }
                ctx.Changes.Before(full);
                string body = Document.NormalizeNewlines(text);
                if (eol != "\n") body = body.Replace("\n", eol);
                byte[] bytes;
                bool stray = false;
                if (enc <= 1 && File.Exists(full)) { int before; Document.Decode(ReadShared(full), out before, out stray); }
                try { bytes = stray ? StrayBytes.Write(body, enc == 1) : Document.Encode(body, enc); }
                catch (EncoderFallbackException)
                {
                    bytes = Document.Encode(body, 1);
                    Converted = System.IO.Path.GetFileName(full) + " was an ANSI file, which can't hold some of these characters, so it is UTF-8 (with a byte order mark) now.";
                }
                MainForm.WriteFile(full, bytes);
                if (ctx.Session != null && ctx.Session.ReadFiles.Contains(full)) ctx.Session.ReadFiles.Add(full);
                ctx.Editor.FileChangedOnDisk(full);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        public static string Numbered(string text, int from, int to)
        {
            string[] lines = text.Split('\n');
            if (from < 1) from = 1;
            if (to > lines.Length) to = lines.Length;
            int w = to.ToString(CultureInfo.InvariantCulture).Length;
            StringBuilder sb = new StringBuilder();
            for (int i = from; i <= to; i++)
            {
                string l = lines[i - 1];
                if (l.Length > 2000) l = l.Substring(0, 2000) + " ...(line shortened)";
                sb.Append(i.ToString(CultureInfo.InvariantCulture).PadLeft(w)).Append('\u2192').Append(l).Append('\n');
            }
            return sb.ToString();
        }

        public static int CountLines(string text) { int n = 1; foreach (char c in text) if (c == '\n') n++; return n; }

        public static int LineCount(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int n = CountLines(text);
            return text.EndsWith("\n") ? n - 1 : n;
        }

        public static string Lines(int n) { return n == 1 ? "1 line" : n + " lines"; }

        public static string Rel(string full, string root)
        {
            if (root != null && AgentPaths.IsInside(full, root) && full.Length > root.TrimEnd('\\').Length)
                return full.Substring(root.TrimEnd('\\').Length + 1).Replace('\\', '/');
            return AgentPaths.Called(root, full) ?? full;
        }

        public static string Where(string full, string root)
        {
            if (root != null && string.Equals(full.TrimEnd('\\', '/'), root.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return "the workspace";
            return Rel(full, root);
        }

        public static Regex Glob(string pattern, bool nameOnly)
        {
            string p = pattern.Replace('\\', '/').Trim();
            if (p.StartsWith("./")) p = p.Substring(2);
            StringBuilder sb = new StringBuilder("^");
            for (int i = 0; i < p.Length; i++)
            {
                char c = p[i];
                if (c == '*')
                {
                    if (i + 1 < p.Length && p[i + 1] == '*')
                    {
                        i++;
                        if (i + 1 < p.Length && p[i + 1] == '/') { i++; sb.Append("(?:.*/)?"); }
                        else sb.Append(".*");
                    }
                    else sb.Append("[^/]*");
                }
                else if (c == '?') sb.Append("[^/]");
                else if (c == '{')
                {
                    int close = p.IndexOf('}', i);
                    if (close > i)
                    {
                        string[] alts = p.Substring(i + 1, close - i - 1).Split(',');
                        sb.Append("(?:");
                        for (int k = 0; k < alts.Length; k++) { if (k > 0) sb.Append('|'); sb.Append(Regex.Escape(alts[k])); }
                        sb.Append(')');
                        i = close;
                    }
                    else sb.Append("\\{");
                }
                else sb.Append(Regex.Escape(c.ToString()));
            }
            sb.Append('$');
            return new Regex(sb.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public static bool Walk(string root, Func<string, bool> onFile, CancelToken ct, int maxFiles)
        {
            return Walk(root, delegate(FileInfo f) { return onFile(f.FullName); }, ct, maxFiles, 0);
        }

        public static bool Walk(string root, Func<FileInfo, bool> onFile, CancelToken ct, int maxFiles, int seconds)
        {
            Stack<DirectoryInfo> dirs = new Stack<DirectoryInfo>();
            List<DirectoryInfo> last = new List<DirectoryInfo>();
            try { dirs.Push(new DirectoryInfo(root)); } catch (Exception) { return true; }
            int files = 0;
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            while (dirs.Count > 0 || last.Count > 0)
            {
                if (ct != null && ct.IsCancelled) return false;
                if (seconds > 0 && DateTime.UtcNow > end) return false;
                DirectoryInfo dir;
                if (dirs.Count > 0) dir = dirs.Pop();
                else { dir = last[0]; last.RemoveAt(0); }
                FileInfo[] fs;
                DirectoryInfo[] sub;
                try { fs = dir.GetFiles(); sub = dir.GetDirectories(); }
                catch { continue; }
                Array.Sort(fs, delegate(FileInfo x, FileInfo y) { return StringComparer.OrdinalIgnoreCase.Compare(x.Name, y.Name); });
                foreach (FileInfo f in fs)
                {
                    if (++files > maxFiles) return false;
                    if (!onFile(f)) return true;
                }
                Array.Sort(sub, delegate(DirectoryInfo x, DirectoryInfo y) { return StringComparer.OrdinalIgnoreCase.Compare(x.Name, y.Name); });
                for (int i = sub.Length - 1; i >= 0; i--)
                {
                    if (SkipDirs.Contains(sub[i].Name)) continue;
                    FileAttributes at;
                    try { at = sub[i].Attributes; } catch { continue; }
                    if ((at & (FileAttributes.ReparsePoint | FileAttributes.System)) != 0) continue;
                    if ((at & FileAttributes.Hidden) != 0) last.Add(sub[i]); else dirs.Push(sub[i]);
                }
            }
            return true;
        }

        public static ImageData LoadImage(string full, out string error, int side = 1568)
        {
            error = null;
            try
            {
                using (Image img = Image.FromFile(full)) return ImageTools.Encode(img, side);
            }
            catch (Exception ex)
            {
                try
                {
                    if (MinGent.Workspace.WinRt.Available)
                        using (MinGent.Workspace.Picture p = MinGent.Workspace.Picture.Load(full)) return ImageTools.Encode(p.Bitmap, side);
                }
                catch (Exception) { }
                error = "could not read the image: " + ex.Message;
                return null;
            }
        }

        public static bool IsImagePath(string p)
        {
            string e = System.IO.Path.GetExtension(p ?? "").ToLowerInvariant();
            if (e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".gif" || e == ".bmp") return true;
            return MinGent.Workspace.WinRt.Available && (e == ".webp" || e == ".heic" || e == ".heif" || e == ".avif" || e == ".tif" || e == ".tiff" || e == ".jxl" || e == ".ico" || e == ".jfif");
        }
    }

    static class ImageTools
    {
        public static ImageData Encode(Image img, int maxSide)
        {
            double sc = Math.Min(1.0, (double)maxSide / Math.Max(img.Width, img.Height));
            int w = Math.Max(1, (int)(img.Width * sc)), h = Math.Max(1, (int)(img.Height * sc));
            using (Bitmap bm = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(bm))
                {
                    g.Clear(Color.White);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(img, 0, 0, w, h);
                }
                using (MemoryStream ms = new MemoryStream())
                {
                    ImageCodecInfo jpg = null;
                    foreach (ImageCodecInfo ci in ImageCodecInfo.GetImageEncoders()) if (ci.MimeType == "image/jpeg") jpg = ci;
                    if (jpg != null)
                    {
                        EncoderParameters ep = new EncoderParameters(1);
                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L);
                        bm.Save(ms, jpg, ep);
                        return new ImageData("image/jpeg", Convert.ToBase64String(ms.ToArray()));
                    }
                    bm.Save(ms, ImageFormat.Png);
                    return new ImageData("image/png", Convert.ToBase64String(ms.ToArray()));
                }
            }
        }
    }

    static class TextMatch
    {
        static readonly Regex LinePrefix = new Regex("^\\s*\\d+(\u2192|\\t|: )", RegexOptions.CultureInvariant);

        public static string StripLineNumbers(string s)
        {
            string[] lines = s.Split('\n');
            int with = 0;
            foreach (string l in lines) if (LinePrefix.IsMatch(l)) with++;
            if (with == 0 || with < lines.Length * 0.8) return null;
            for (int i = 0; i < lines.Length; i++) lines[i] = LinePrefix.Replace(lines[i], "");
            return string.Join("\n", lines);
        }

        public static int Count(string text, string find)
        {
            if (find.Length == 0) return 0;
            int n = 0, i = 0;
            while ((i = text.IndexOf(find, i, StringComparison.Ordinal)) >= 0) { n++; i += find.Length; }
            return n;
        }

        public static string LooseReplace(string text, string oldS, string newS, out int startLine, out string error)
        {
            startLine = 0;
            error = null;
            string[] lines = text.Split('\n');
            string[] want = oldS.Split('\n');
            int a = 0, b = want.Length;
            while (a < b && want[a].Trim().Length == 0) a++;
            while (b > a && want[b - 1].Trim().Length == 0) b--;
            if (b <= a) { error = "old_string is empty"; return null; }
            int n = b - a;
            List<int> hits = new List<int>();
            for (int i = 0; i + n <= lines.Length; i++)
            {
                bool ok = true;
                for (int k = 0; k < n && ok; k++) if (lines[i + k].Trim() != want[a + k].Trim()) ok = false;
                if (ok) hits.Add(i);
            }
            if (hits.Count == 0) { error = null; return null; }
            if (hits.Count > 1) { error = "old_string matches " + hits.Count + " places when indentation is ignored; include more surrounding lines"; return null; }
            int at = hits[0];
            startLine = at + 1;
            string fileWs = Lead(lines[at]), modelWs = Lead(want[a]);
            string[] repl = newS.Split('\n');
            int ra = 0, rb = repl.Length;
            while (ra < rb && repl[ra].Trim().Length == 0 && a > 0) ra++;
            if (rb > ra && repl[rb - 1].Trim().Length == 0 && b < want.Length) rb--;
            List<string> outLines = new List<string>();
            for (int i = ra; i < rb; i++)
            {
                string l = repl[i];
                if (l.Trim().Length == 0) { outLines.Add(""); continue; }
                string ws = Lead(l);
                string rest = l.Substring(ws.Length);
                string nws;
                if (ws.StartsWith(modelWs)) nws = fileWs + ws.Substring(modelWs.Length);
                else if (modelWs.StartsWith(ws)) nws = fileWs.Length >= modelWs.Length - ws.Length ? fileWs.Substring(0, Math.Max(0, fileWs.Length - (modelWs.Length - ws.Length))) : "";
                else nws = fileWs + ws;
                if (fileWs.IndexOf('\t') >= 0 && nws.IndexOf(' ') >= 0 && modelWs.IndexOf('\t') < 0) nws = nws.Replace("    ", "\t");
                outLines.Add(nws + rest);
            }
            List<string> result = new List<string>();
            for (int i = 0; i < at; i++) result.Add(lines[i]);
            result.AddRange(outLines);
            for (int i = at + n; i < lines.Length; i++) result.Add(lines[i]);
            return string.Join("\n", result.ToArray());
        }

        static string Lead(string s)
        {
            int i = 0;
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t')) i++;
            return s.Substring(0, i);
        }

        public static string Closest(string text, string oldS)
        {
            string first = "";
            foreach (string l in oldS.Split('\n')) if (l.Trim().Length > 0) { first = l.Trim(); break; }
            if (first.Length == 0) return null;
            string[] lines = text.Split('\n');
            int best = -1, bestScore = int.MaxValue;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0 || Math.Abs(t.Length - first.Length) > Math.Max(12, first.Length / 2)) continue;
                int d = Distance(t, first, bestScore);
                if (d < bestScore) { bestScore = d; best = i; }
            }
            if (best < 0 || bestScore > Math.Max(6, first.Length / 3)) return null;
            int from = Math.Max(1, best + 1 - 2), to = Math.Min(lines.Length, best + 1 + 6);
            return ToolKit.Numbered(text, from, to);
        }

        static int Distance(string a, string b, int cap)
        {
            if (a.Length > 300 || b.Length > 300) return a == b ? 0 : cap;
            int[] prev = new int[b.Length + 1], cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                int rowMin = cur[0];
                for (int j = 1; j <= b.Length; j++)
                {
                    int c = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + c);
                    if (cur[j] < rowMin) rowMin = cur[j];
                }
                if (rowMin > cap) return cap + 1;
                int[] t = prev; prev = cur; cur = t;
            }
            return prev[b.Length];
        }
    }

    static class CodeOutline
    {
        static readonly Regex[] Decl = {
            new Regex(@"^(export\s+)?(default\s+)?(async\s+)?function\*?\s+[\w$]+", RegexOptions.CultureInvariant),
            new Regex(@"^((public|private|protected|internal|export|abstract|sealed|static|partial|final|data|open|pub(\(\w+\))?)\s+)*(class|interface|struct|enum|record|trait|impl|module|namespace|object|type|protocol|extension|union)\s+[\w$<]", RegexOptions.CultureInvariant),
            new Regex(@"^(async\s+)?def\s+\w+", RegexOptions.CultureInvariant),
            new Regex(@"^(pub(\([\w:]+\))?\s+)?(const\s+)?(async\s+)?(unsafe\s+)?(extern\s+""\w+""\s+)?fn\s+\w+", RegexOptions.CultureInvariant),
            new Regex(@"^func\s+(\([^)]*\)\s*)?\w+", RegexOptions.CultureInvariant),
            new Regex(@"^((public|private|protected|internal|static|virtual|override|abstract|async|final|sealed|extern|unsafe|inline|synchronized|native|constexpr|explicit)\s+)+[\w<>\[\],.?*&:\s]*?[\w>\]?*&]\s+~?[\w$]+\s*(<[^>]*>)?\s*\(", RegexOptions.CultureInvariant),
            new Regex(@"^(export\s+)?(const|let|var)\s+[\w$]+\s*(:[^=]+)?=\s*(async\s+)?(function\b|\([^)]*\)\s*(:[^=]+)?=>|[\w$]+\s*=>)", RegexOptions.CultureInvariant),
            new Regex(@"^(public\s+|private\s+|local\s+)?(sub|function|procedure|func)\s+[\w.:$]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase),
            new Regex(@"^#{1,6}\s+\S", RegexOptions.CultureInvariant),
        };

        public static string Of(string name, string text, int max)
        {
            string[] lines = Document.NormalizeNewlines(text ?? "").Split('\n');
            StringBuilder sb = new StringBuilder();
            int n = 0;
            bool markdown = name.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
            bool inFence = false;
            for (int i = 0; i < lines.Length && n < max; i++)
            {
                string raw = lines[i];
                string t = raw.TrimStart();
                if (t.StartsWith("```")) { inFence = !inFence; continue; }
                if (inFence || t.Length < 3 || t.Length > 400 || t.StartsWith("//") || t.StartsWith("/*") || t.StartsWith("*")) continue;
                if (t.StartsWith("#") && !markdown) continue;
                bool hit = false;
                foreach (Regex r in Decl) if (r.IsMatch(t)) { hit = true; break; }
                if (!hit) continue;
                int indent = Math.Min(12, raw.Substring(0, raw.Length - t.Length).Replace("\t", "    ").Length / 2);
                string shown = t.Length > 140 ? t.Substring(0, 140) + "..." : t;
                sb.Append((i + 1).ToString(CultureInfo.InvariantCulture).PadLeft(6)).Append(": ").Append(new string(' ', indent)).Append(shown.TrimEnd('{', ' ', '\t')).Append('\n');
                n++;
            }
            return n == 0 ? "" : sb.ToString();
        }
    }

    class ReadFileTool : AgentTool
    {
        public override string Name { get { return "read_file"; } }
        public override string Description { get { return "Read a text file or an open tab, as numbered lines (\"12→text\"). For big files pass offset and limit. Paths can be full, relative to the workspace, or the name of an unsaved tab such as \"Untitled 2\". Pictures are shown to you. PDF, Word, Excel, PowerPoint, OpenDocument, RTF and EPUB files come as their text (read-only); for a PDF, pages shows those pages as pictures."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("path", P("string", ""), true,
                           "offset", P("integer", "First line; -50 is the last 50 lines"), false,
                           "limit", P("integer", "Default 2000"), false,
                           "pages", P("string", "PDF: like \"1-2\" (up to 6)"), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return "Read " + Short(S(a, "path")); }

        static ToolOutcome PdfPictures(ToolContext ctx, string full, string pages, string note)
        {
            if (!ctx.Cfg.Vision) return ToolOutcome.Fail("The current model can't see pictures. Read the PDF without pages for its text, or use the pdf tool's ocr action for scanned pages.");
            try
            {
                int count = MinGent.Workspace.WinRt.PdfPageCount(full, null);
                List<int> l = MinGent.Workspace.Pdf.Range(pages, count);
                if (l.Count > 6) l = l.GetRange(0, 6);
                List<double[]> sizes;
                List<byte[]> png = MinGent.Workspace.WinRt.PdfPages(full, null, l, 1400, out sizes);
                List<ImageData> imgs = new List<ImageData>();
                foreach (byte[] b in png)
                    using (MemoryStream ms = new MemoryStream(b))
                    using (Image img = Image.FromStream(ms)) imgs.Add(ImageTools.Encode(img, 1568));
                List<string> nums = l.ConvertAll(delegate(int i) { return (i + 1).ToString(CultureInfo.InvariantCulture); });
                ToolOutcome o = ToolOutcome.Ok(note + full + ": page" + (l.Count > 1 ? "s " : " ") + string.Join(", ", nums.ToArray()) + " of " + count + " (shown below).", "Viewed PDF pages");
                o.Images = imgs;
                o.Untrusted = !Own(ctx, full);
                return o;
            }
            catch (Exception e) { return ToolOutcome.Fail("could not show the PDF pages: " + (e.InnerException ?? e).Message); }
        }

        static ToolOutcome PdfOcr(ToolContext ctx, string full, string note)
        {
            try
            {
                string text = MinGent.Workspace.Pdf.ReadScanned(full, "1-20", null);
                ToolOutcome o = ToolOutcome.Ok(note + "This PDF has no text layer, so Windows text recognition read it (first 20 pages):\n" + text, "Read scanned " + Short(full));
                o.Untrusted = !Own(ctx, full);
                return o;
            }
            catch (Exception e) { return ToolOutcome.Fail("text recognition failed: " + (e.InnerException ?? e).Message); }
        }

        internal static string Spans(List<int> l)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < l.Count; i++)
            {
                int j = i;
                while (j + 1 < l.Count && l[j + 1] == l[j] + 1) j++;
                sb.Append(sb.Length > 0 ? "," : "").Append(l[i]);
                if (j > i) sb.Append('-').Append(l[j]);
                i = j;
            }
            return sb.ToString();
        }

        internal static string Written(ToolContext ctx, string full)
        {
            string source, stamp;
            lock (ctx.Session.DocSources)
                return !full.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) && ctx.Session.DocSources.TryGetValue(full, out source) && ctx.Session.DocStamps.TryGetValue(full, out stamp) && stamp == RunChangeLog.Stamp(full) ? source : null;
        }

        static bool Own(ToolContext ctx, string full)
        {
            if (ctx.Changes != null && ctx.Changes.WasMade(full)) return true;
            lock (ctx.Session.DocSources) return ctx.Session.DocSources.ContainsKey(full);
        }

        static readonly CultureInfo Plain = CultureInfo.InvariantCulture;

        static ToolOutcome Big(ToolContext ctx, Dictionary<string, object> a, string full, string note)
        {
            string err, name = ToolKit.Rel(full, ctx.Workspace), ext = (System.IO.Path.GetExtension(full) ?? "").ToLowerInvariant();
            BigText.Index ix = BigText.Look(full, ctx.Ct, ctx.Ui.Phase, out err);
            ctx.Ui.Phase("");
            if (ix == null) return ToolOutcome.Fail(err);
            long offset = I(a, "offset", 1), last;
            offset = Math.Max(1, offset < 0 ? ix.Lines + offset + 1 : offset);
            int limit = I(a, "limit", 200);
            limit = Math.Min(limit <= 0 ? 200 : limit, 4000);
            string all = ix.Lines.ToString("N0", Plain);
            if (offset > ix.Lines) { note += "(The file has only " + all + " lines, so these are the last ones.) "; offset = Math.Max(1, ix.Lines - Math.Min(limit, 60) + 1); }
            string body = BigText.Lines(full, ix, offset, limit, 120000, out last), shown = offset.ToString(Plain) + "-" + last.ToString(Plain);
            ctx.Session.ReadFiles.Add(full);
            StringBuilder sb = new StringBuilder(note);
            sb.Append(name).Append(" (lines ").Append(shown).Append(" of ").Append(all).Append(", ").Append(ModelCatalog.Size(ix.Size)).Append(")\n").Append(body);
            if (ix.Lines > 1) sb.Append("(offset and limit show other lines, a negative offset the last ones. search_text with this path finds text in it");
            else sb.Append("(It is all one line");
            sb.Append(ext == ".csv" || ext == ".tsv" ? ", query_data works out sums and lists" : ", run_code can go through it piece by piece").Append(".)\n");
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), "lines " + shown + " of " + all);
            o.Untrusted = AgentPaths.Foreign(full);
            return o;
        }

        public static string Short(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            string s = p.Replace('/', '\\');
            int i = s.LastIndexOf('\\');
            return i >= 0 && i < s.Length - 1 ? s.Substring(i + 1) : s;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string err;
            FileTarget t = ToolKit.Resolve(ctx, S(a, "path"), true, out err);
            if (t == null) return ToolOutcome.Fail(err);
            string text, note = "";
            bool foreign = false;
            DocInfo doc = null;
            if (t.Tab != null)
            {
                if (!string.IsNullOrEmpty(t.Tab.Path))
                {
                    string deny0 = ctx.CheckRead(t.Tab.Path);
                    if (deny0 != null) { ToolOutcome d0 = ToolOutcome.Fail(deny0); d0.Denied = true; return d0; }
                }
                text = Document.NormalizeNewlines(t.Tab.Text ?? "");
                if (!string.IsNullOrEmpty(t.Tab.Path)) foreign = AgentPaths.Foreign(t.Tab.Path);
            }
            else
            {
                if (Directory.Exists(t.Full))
                {
                    ToolOutcome lo = new ListDirTool().Run(ctx, Json.O("path", t.Full));
                    if (!lo.Error) lo.Text = t.Full + " is a folder, not a file. Its contents:\n" + lo.Text;
                    return lo;
                }
                if (!File.Exists(t.Full))
                {
                    List<string> sim = PathHelp.Similar(t.Full, ctx.Workspace, ctx.Ct, false);
                    if (PathHelp.ExactNameMatches(sim, t.Full) == 1 && string.Equals(System.IO.Path.GetFileName(sim[0]), System.IO.Path.GetFileName(t.Full), StringComparison.OrdinalIgnoreCase))
                    {
                        note = "(" + t.Full + " does not exist. Showing " + sim[0] + ", the only file with that name.)\n";
                        t.Full = sim[0];
                        foreach (TabInfo tab in ctx.Editor.Tabs(false))
                            if (tab.Path != null && string.Equals(tab.Path, t.Full, StringComparison.OrdinalIgnoreCase)) t.Tab = ctx.Editor.FindTab(tab.Key, true);
                    }
                    else return ToolOutcome.Fail("file not found: " + t.Full + "." + (sim.Count > 0 ? PathHelp.Describe(sim, ctx.Workspace) : " Use find_files or list_directory to find the right path."));
                }
                if (t.Tab != null)
                {
                    if (t.Tab.TooLarge) return ToolOutcome.Fail(t.Full + " is open in the tab " + t.Tab.Title + " with more than 8 million characters, which is too large for the agent's file tools.");
                    string deny1 = ctx.CheckRead(t.Full);
                    if (deny1 != null) { ToolOutcome d1 = ToolOutcome.Fail(deny1); d1.Denied = true; return d1; }
                    text = Document.NormalizeNewlines(t.Tab.Text ?? "");
                    foreign = AgentPaths.Foreign(t.Full);
                }
                else
                {
                    string deny = ctx.CheckRead(t.Full);
                    if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
                    if (ToolKit.IsImagePath(t.Full))
                    {
                        if (!ctx.Cfg.Vision) return ToolOutcome.Fail("This is an image and the current model cannot see images.");
                        ImageData img = ToolKit.LoadImage(t.Full, out err);
                        if (img == null) return ToolOutcome.Fail(err);
                        ToolOutcome io = ToolOutcome.Ok(note + "Image " + t.Full + " (shown below).", "Viewed image");
                        io.Images = new List<ImageData>(new ImageData[] { img });
                        io.Untrusted = AgentPaths.Foreign(t.Full);
                        return io;
                    }
                    if (AudioFile.IsAudio(t.Full))
                    {
                        ToolOutcome ao = AnalyzeAudioTool.Analyze(ctx, t.Full, 0, -1, true);
                        if (!ao.Error) ao.Text = note + "(This is a sound file, so here are its measurements instead of text.)\n" + ao.Text;
                        return ao;
                    }
                    if (!string.IsNullOrEmpty(S(a, "pages")) && System.IO.Path.GetExtension(t.Full).ToLowerInvariant() == ".pdf")
                        return PdfPictures(ctx, t.Full, S(a, "pages"), note);
                    if (!string.IsNullOrEmpty(S(a, "pages")) && ctx.Cfg.Vision && OfficePages.Shows(t.Full))
                    {
                        string trouble;
                        byte[] drawn = OfficePages.Pdf(ctx.Browser as BrowserPane, ctx.Ct, t.Full, out trouble);
                        if (drawn == null) return ToolOutcome.Fail("the pages of " + System.IO.Path.GetFileName(t.Full) + " could not be drawn: " + trouble + ". Read it without pages for its text.");
                        string at = OfficePages.File2(drawn, t.Full);
                        try { ToolOutcome seen = PdfPictures(ctx, at, S(a, "pages"), note); seen.Text = seen.Text.Replace(at, t.Full); seen.Untrusted = !Own(ctx, t.Full); if (!seen.Error) seen.Summary = "Viewed its pages"; return seen; }
                        finally { try { Directory.Delete(System.IO.Path.GetDirectoryName(at), true); } catch (Exception) { } }
                    }
                    if (DocText.IsDocument(t.Full))
                    {
                        lock (ctx.Session.DocSources)
                        {
                            string was;
                            if (ctx.Session.DocStamps.TryGetValue(t.Full, out was) && was != RunChangeLog.Stamp(t.Full)) { ctx.Session.DocSources.Remove(t.Full); ctx.Session.DocStamps.Remove(t.Full); }
                        }
                        doc = DocText.Read(t.Full, ctx.Ct, out err);
                        if (doc == null) return ToolOutcome.Fail(System.IO.Path.GetFileName(t.Full) + ": " + err);
                        if (doc.NoText && System.IO.Path.GetExtension(t.Full).ToLowerInvariant() == ".pdf" && MinGent.Workspace.WinRt.Available)
                        {
                            ToolOutcome scanned = ctx.Cfg.Vision ? PdfPictures(ctx, t.Full, "1-" + Math.Min(4, Math.Max(1, doc.Pages)), note + "This PDF has no text layer (it is probably scanned), so here are its first pages as pictures. Use pages for others, or the pdf tool's ocr action to read the text.\n") : PdfOcr(ctx, t.Full, note);
                            if (!scanned.Error) return scanned;
                        }
                        if (doc.NoText)
                        {
                            ToolOutcome none = ToolOutcome.Ok(note + DocText.NoTextMessage(t.Full, doc), "No text in " + Short(t.Full));
                            none.Untrusted = true;
                            return none;
                        }
                        text = doc.Text;
                        foreign = !Own(ctx, t.Full);
                    }
                    else
                    {
                        int enc;
                        string eol;
                        if (new FileInfo(t.Full).Length > BigText.From) return Big(ctx, a, t.Full, note);
                        text = ToolKit.ReadDisk(t.Full, out enc, out eol, out err);
                        if (text == null) return ToolOutcome.Fail(err);
                        foreign = AgentPaths.Foreign(t.Full);
                    }
                }
            }
            ctx.Session.ReadFiles.Add(t.Tab != null ? t.Tab.Key : t.Full);
            if (t.Full != null) ctx.Session.ReadFiles.Add(t.Full);
            int total = ToolKit.CountLines(text);
            int offset = I(a, "offset", 1), limit = I(a, "limit", 2000);
            offset = Math.Max(1, offset < 0 ? total + offset + (text.EndsWith("\n", StringComparison.Ordinal) ? 0 : 1) : offset);
            if (limit <= 0) limit = 2000;
            limit = Math.Min(limit, 4000);
            string known = (doc != null && doc.Cut ? "the first " : "") + total;
            if (offset > total && (doc == null || !doc.Cut) && text.Length > 0) { note += "(The file has only " + total + (total == 1 ? " line" : " lines") + ", so these are the last ones.) "; offset = Math.Max(1, total - Math.Min(limit, 60) + 1); }
            if (offset > total) return ToolOutcome.Fail(doc != null && doc.Cut ? "only " + known + " lines of this file can be read as text" + (Array.IndexOf(new[] { ".xlsx", ".xlsm" }, System.IO.Path.GetExtension(t.Full).ToLowerInvariant()) >= 0 ? ". query_data goes over all of its rows" : "") : "the file has only " + total + " lines");
            int to = Math.Min(total, offset + limit - 1);
            StringBuilder sb = new StringBuilder(note);
            string name = t.Name;
            if (text.Length == 0) return ToolOutcome.Ok(note + name + " is empty.", "Read " + Short(name) + " (empty)");
            string body = ToolKit.Numbered(text, offset, to);
            if (body.Length > 120000)
            {
                int cut = body.LastIndexOf('\n', 120000);
                body = body.Substring(0, cut > 0 ? cut : 120000) + "\n";
                to = offset + ToolKit.CountLines(body) - 2;
            }
            if (t.Full != null && t.Tab == null) name = ToolKit.Rel(t.Full, ctx.Workspace);
            if (doc != null) sb.Append(name).Append(" (text of ").Append(DocText.Describe(doc)).Append("; lines ").Append(offset).Append('-').Append(to).Append(" of ").Append(known).Append(")\n");
            else sb.Append(name).Append(" (lines ").Append(offset).Append('-').Append(to).Append(" of ").Append(total).Append(")\n");
            sb.Append(body);
            if (doc != null && doc.Cut && to >= total) sb.Append("(The file goes on; its text is only read up to here.)\n");
            if (doc != null && DocExport.CanWrite(t.Full)) sb.Append("(This text was taken from the ").Append(doc.Kind).Append(". " + (Written(ctx, t.Full) != null ? "edit_file changes the Markdown you made it from." : "edit_file can't change this file; to change it, write the complete new version with write_file.") + ")\n");
            else if (doc != null) sb.Append("(This text was taken from the ").Append(doc.Kind).Append(". edit_file and write_file can't change this file.)\n");
            if (doc != null && doc.Pictured.Count > 0)
                sb.Append(doc.Pictured.Count == 1 ? "(Page " : "(Pages ").Append(Spans(doc.Pictured)).Append(doc.Pictured.Count == 1 ? " is" : " are").Append(" mostly a picture: ")
                  .Append(ctx.Cfg.Vision ? "read_file with pages \"" + Spans(doc.Pictured) + "\" shows " + (doc.Pictured.Count == 1 ? "it" : "them") + ", up to 6 at once" : "the pdf tool's ocr action reads what stands there").Append(".)\n");
            else if (doc != null && doc.Bare) sb.Append("(That is all there is in it: no pictures, nothing drawn.)\n");
            if (to < total)
            {
                sb.Append("(Showing lines ").Append(offset).Append('-').Append(to).Append(" of ").Append(known).Append(". Use offset/limit to read more.)\n");
                if (offset == 1 && doc == null)
                {
                    string outline = CodeOutline.Of(name, text, 200);
                    if (outline.Length > 0) sb.Append("Outline of the whole file:\n").Append(outline);
                }
            }
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), (offset > 1 || to < total ? "lines " + offset + "-" + to + " of " + total : total + (total == 1 ? " line" : " lines")));
            o.Untrusted = foreign;
            return o;
        }
    }

    class DeleteFileTool : AgentTool
    {
        const int MaxUndoFiles = 2000;
        const long MaxUndoBytes = 64L * 1024 * 1024, MaxUndoFile = 32L * 1024 * 1024;

        public override string Name { get { return "delete_file"; } }
        public override string Description { get { return "Move a file, or a folder with everything in it, to the Recycle Bin. The user can bring it back."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> more = P("array", "Several at once");
                more["items"] = Json.O("type", "string");
                return Obj("path", P("string", ""), false, "paths", more, false);
            }
        }

        static bool Has(List<string> l, string path) { return l.Exists(delegate(string p) { return Same(p.Trim().Replace('/', '\\'), path.Trim().Replace('/', '\\')); }); }

        static List<string> Asked(Dictionary<string, object> a)
        {
            List<string> l = new List<string>();
            object v;
            if (a != null && a.TryGetValue("paths", out v) && v != null)
            {
                List<object> many = v as List<object> ?? (v is string ? Json.TryParse((string)v) as List<object> ?? new List<object> { v } : new List<object>());
                foreach (object o in many) if (o is string && ((string)o).Trim().Length > 0 && !Has(l, (string)o)) l.Add((string)o);
            }
            string one = S(a, "path");
            if (!string.IsNullOrEmpty(one) && !Has(l, one)) l.Insert(0, one);
            return l;
        }

        public override string Label(Dictionary<string, object> a)
        {
            List<string> l = Asked(a);
            return l.Count > 1 ? "Delete " + l.Count + " files" : "Delete " + ReadFileTool.Short(l.Count == 1 ? l[0] : "");
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            List<string> l = Asked(a);
            if (l.Count == 0) return ToolOutcome.Fail("path is required");
            if (l.Count == 1) return One(ctx, l[0]);
            List<string> gone = new List<string>(), paths = new List<string>(), bad = new List<string>();
            bool denied = false, undo = true;
            foreach (string p in l)
            {
                if (ctx.Ct != null && ctx.Ct.IsCancelled) break;
                ToolOutcome o = One(ctx, p);
                if (o.Error) { bad.Add(p + ": " + Regex.Replace(o.Text ?? "", "^(Error: )+", "")); denied |= o.Denied; continue; }
                gone.Add(ToolKit.Rel(o.Paths[0], ctx.Workspace));
                paths.AddRange(o.Paths);
                undo &= o.Text.IndexOf("Undo link", StringComparison.Ordinal) >= 0;
            }
            StringBuilder sb = new StringBuilder();
            if (gone.Count > 0) sb.Append("Moved to the Recycle Bin: ").Append(string.Join(", ", gone.ToArray())).Append('.').Append(undo ? " The Undo link under your reply brings them back." : "").Append('\n');
            foreach (string s in bad) sb.Append(s).Append('\n');
            ToolOutcome r = gone.Count > 0 ? ToolOutcome.Ok(sb.ToString().TrimEnd(), gone.Count + " to Recycle Bin") : ToolOutcome.Fail(sb.ToString().TrimEnd());
            r.Denied = denied;
            r.Paths = paths;
            return r;
        }

        static bool Same(string a, string b) { return string.Equals((a ?? "").TrimEnd('\\', '/'), (b ?? "").TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }

        static bool Holds(string full, string inner)
        {
            return !string.IsNullOrEmpty(inner) && (Same(full, inner) || AgentPaths.IsInside(inner, full));
        }

        internal static string Protected(string full)
        {
            string root = System.IO.Path.GetPathRoot(full) ?? "";
            if (Same(full, root)) return "that is a whole drive";
            if (Holds(full, Program.DataDir)) return "that holds Mingent's own data";
            foreach (Environment.SpecialFolder f in new Environment.SpecialFolder[] {
                Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.Desktop, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments,
                Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.ApplicationData,
                Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.Favorites, Environment.SpecialFolder.Recent, Environment.SpecialFolder.SendTo,
                Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.Templates, Environment.SpecialFolder.CommonDocuments, Environment.SpecialFolder.CommonDesktopDirectory })
            {
                string sf = "";
                try { sf = Environment.GetFolderPath(f); } catch { }
                if (sf.Length > 0 && Holds(full, sf)) return (Same(full, sf) ? "that is" : "that holds") + " one of your Windows folders (" + System.IO.Path.GetFileName(sf.TrimEnd('\\')) + ")";
            }
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (home.Length > 0 && Holds(full, System.IO.Path.Combine(home, "Downloads"))) return "that is or holds your Downloads folder";
                string users = System.IO.Path.GetDirectoryName(home.TrimEnd('\\'));
                if (!string.IsNullOrEmpty(users) && Same(full, users)) return "that is the folder with every user's files";
            }
            catch { }
            return null;
        }

        static void Collect(DirectoryInfo dir, List<string> files, ref long bytes, ref bool tooMany, int depth)
        {
            if (tooMany) return;
            if (depth > 40) { tooMany = true; return; }
            foreach (FileInfo f in dir.GetFiles())
            {
                files.Add(f.FullName);
                bytes += f.Length;
                if (files.Count > MaxUndoFiles || bytes > MaxUndoBytes || f.Length > MaxUndoFile) { tooMany = true; return; }
            }
            foreach (DirectoryInfo d in dir.GetDirectories())
            {
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0) { tooMany = true; return; }
                Collect(d, files, ref bytes, ref tooMany, depth + 1);
                if (tooMany) return;
            }
        }

        static ToolOutcome One(ToolContext ctx, string p)
        {
            string err;
            string full = AgentPaths.Resolve(p, ctx.Workspace, out err);
            if (full == null) return ToolOutcome.Fail(err ?? "that is not a valid path");
            full = full.TrimEnd('\\', '/');
            if (full.Length <= 3) return ToolOutcome.Fail("Not allowed: that is a whole drive.");
            bool isDir = Directory.Exists(full), isFile = !isDir && File.Exists(full);
            if (!isDir && !isFile)
            {
                TabInfo tab = ctx.Editor != null ? ctx.Editor.FindTab(p, false) : null;
                if (tab != null && tab.Path == null) return ToolOutcome.Fail(tab.Title + " is an unsaved tab, not a file, so there is nothing to delete.");
                return ToolOutcome.Fail("there is no file or folder at " + full);
            }
            FileAttributes attrs = File.GetAttributes(full);
            bool link = (attrs & FileAttributes.ReparsePoint) != 0;
            string realPath = link ? full : AgentPaths.Real(full);
            bool through = !string.Equals(realPath, full, StringComparison.OrdinalIgnoreCase);
            string why = Protected(full) ?? (through ? Protected(realPath) : null);
            if (why != null) return ToolOutcome.Fail("Not allowed: " + why + ".");
            if (isDir && (AgentPaths.IsInside(ctx.Workspace, full) || through && AgentPaths.IsInside(AgentPaths.Real(ctx.Workspace), realPath))) return ToolOutcome.Fail("Not allowed: " + full + " holds the workspace itself. Delete the files inside it instead.");
            string blocked = AgentPaths.WriteBlocked(full);
            if (blocked == null && !link)
            {
                string real = AgentPaths.Real(full);
                if (!string.Equals(real, full, StringComparison.OrdinalIgnoreCase)) blocked = AgentPaths.WriteBlocked(real);
            }
            if (blocked != null) return ToolOutcome.Fail("Not allowed: " + blocked + ".");
            List<string> files = new List<string>();
            long bytes = 0;
            bool tooMany = false;
            if (isDir && !link)
            {
                try { Collect(new DirectoryInfo(full), files, ref bytes, ref tooMany, 0); }
                catch (Exception ex) { return ToolOutcome.Fail("could not look inside " + full + ": " + ex.Message); }
            }
            else if (isFile)
            {
                files.Add(full);
                try { if (new FileInfo(full).Length > MaxUndoFile) tooMany = true; } catch { tooMany = true; }
            }
            bool inside = AgentPaths.IsInside(full, ctx.Workspace) && !Same(full, ctx.Workspace) && (!through || AgentPaths.IsInside(realPath, AgentPaths.Real(ctx.Workspace)));
            bool nothingInside = isDir && !link && !tooMany && files.Count == 0;
            bool ownNew = !link && !tooMany && files.Count > 0 && ctx.Changes != null;
            if (ownNew) foreach (string f in files) if (!ctx.Changes.WasMade(f)) { ownNew = false; break; }
            if (!inside && !nothingInside && !ownNew)
            {
                PermissionAsk ask = new PermissionAsk();
                ask.Kind = "write";
                bool own = AgentPaths.InProgram(full) || (through && AgentPaths.InProgram(realPath));
                ctx.Guard(ask, own ? PermissionCategory.Credentials : PermissionCategory.Delete);
                ask.Title = own ? (isDir ? "Delete a folder of Mingent itself" : "Delete a file of Mingent itself") : isDir ? "Delete a folder outside the work folder" : "Delete a file outside the work folder";
                ask.High = true;
                ask.Detail = full + (through ? " (really " + realPath + ")" : "") + (isDir && !link ? (tooMany ? " (a large folder)" : " (" + files.Count + (files.Count == 1 ? " file)" : " files)")) : "");
                ask.Key = "delete:" + full;
                ask.Reason = "It goes to the Recycle Bin.";
                if (!ctx.Approve(ask)) { ToolOutcome d = ToolOutcome.Fail("The user did not allow deleting " + full + ". Do not try another way; ask the user if you need it."); d.Denied = true; return d; }
            }
            bool undoable = !link && !tooMany;
            List<string> recorded = new List<string>();
            if (undoable && ctx.Changes != null)
                foreach (string f in files)
                {
                    if (ctx.Changes.Recorded(f)) continue;
                    ctx.Changes.Before(f);
                    if (ctx.Changes.KeptOriginal(f)) recorded.Add(f);
                }
            bool gone;
            if (link)
            {
                try { if (isDir) Directory.Delete(full, false); else File.Delete(full); } catch { }
                gone = !Directory.Exists(full) && !File.Exists(full);
            }
            else gone = RecycleBin.Send(full);
            if (!gone) foreach (string f in recorded) ctx.Changes.Forget(f);
            if (!gone) return ToolOutcome.Fail("Windows did not delete " + full + ". A program may have it open (close it, or stop the command that uses it, and try again), or it was too big for the Recycle Bin and the user chose to keep it.");
            if (ctx.Editor != null)
            {
                foreach (TabInfo t in ctx.Editor.Tabs(false))
                    if (t.Path != null && (Same(t.Path, full) || AgentPaths.IsInside(t.Path, full))) ctx.Editor.FileChangedOnDisk(t.Path);
            }
            ctx.Session.ReadFiles.Remove(full);
            string what = link ? "Removed the link " + full + " (what it pointed to is untouched)." :
                          (isDir ? "Moved the folder " + full + (tooMany ? "" : " (" + files.Count + (files.Count == 1 ? " file" : " files") + ")") : "Moved " + full) + " to the Recycle Bin." +
                          (undoable ? " The Undo link under your reply brings it back." : " It is too large for Undo; the user can restore it from the Recycle Bin.");
            ToolOutcome o = ToolOutcome.Ok(what, link ? "link removed" : isDir ? "folder to Recycle Bin" : "to Recycle Bin");
            o.Paths = new List<string>(new string[] { full });
            return o;
        }
    }

    class WriteFileTool : AgentTool
    {
        public override string Name { get { return "write_file"; } }
        public override string Description { get { return "Create a new file, or replace the whole content of a file or open tab. Missing folders are created. An existing file has to be read first; edit_file is better for changing part of it. append=true adds to the end (for long files). Markdown to a .docx, .pdf or .pptx path becomes a real Word, PDF or PowerPoint file: headings, lists, tables, images as ![alt](path), $$math$$, ```chart blocks (bar, hbar, stacked, line, area, pie, donut, scatter), which stay editable charts; --- lines separate slides, and a deck can start with ---, theme: light, dark, warm or ocean, accent: #hex, ---. CSV, Markdown tables or JSON rows to an .xlsx path become an Excel file. To change an existing .docx, .xlsx or .pptx use office."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("path", P("string", "Relative to the workspace, absolute, or the name of an open tab"), true,
                           "content", P("string", "The complete content, or the part to add"), true,
                           "append", P("boolean", ""), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return (B(a, "append", false) ? "Add to " : "Write ") + ReadFileTool.Short(S(a, "path")); }

        static string Join(string before, string add)
        {
            if (before.Length == 0) return add;
            return before + (!before.EndsWith("\n") && !add.StartsWith("\n") ? "\n" : "") + add;
        }

        static int NonEmptyLines(string s)
        {
            int n = 0;
            foreach (string l in (s ?? "").Split('\n')) if (l.Trim().Length > 0) n++;
            return n;
        }

        internal static ToolOutcome WriteDocument(ToolContext ctx, string full, string content, bool append, string told = null)
        {
            if (Directory.Exists(full)) return ToolOutcome.Fail(full + " is a folder");
            string kind = DocText.KindName(full);
            bool existed = File.Exists(full);
            string prior, stamp = null;
            lock (ctx.Session.DocSources) { ctx.Session.DocSources.TryGetValue(full, out prior); ctx.Session.DocStamps.TryGetValue(full, out stamp); }
            if (existed && prior != null && stamp != null && stamp != RunChangeLog.Stamp(full))
            {
                lock (ctx.Session.DocSources) { ctx.Session.DocSources.Remove(full); ctx.Session.DocStamps.Remove(full); }
                ctx.Session.ReadFiles.Remove(full);
                return ToolOutcome.Fail(System.IO.Path.GetFileName(full) + " changed since you wrote it (the user may have edited it). Read it with read_file first, then write the complete new version, so those changes are kept.");
            }
            if (existed && append && prior == null)
                return ToolOutcome.Fail(System.IO.Path.GetFileName(full) + " was not made in this chat, so Mingent can't add to it. Write the whole " + kind + " with write_file instead (without append).");
            if (existed && !append && prior == null && !ctx.Session.ReadFiles.Contains(full))
                return ToolOutcome.Fail(full + " already exists. Read it first with read_file, then write the complete new version with write_file.");
            string deny = ctx.CheckWrite(full, existed ? (append ? "Add to a file" : "Replace a file") : "Create a file");
            if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
            string source = existed && append ? Join(prior, content) : content;
            if (source.Trim().Length == 0) return ToolOutcome.Fail("content is empty; write the " + kind + "'s content (Markdown, or rows for a spreadsheet)");
            if (Encoding.UTF8.GetByteCount(source) > 16 * 1024 * 1024) return ToolOutcome.Fail("the content is too large (over 16 MB)");
            if (ctx.Cfg.WorkspaceIsDefault && AgentPaths.IsInside(full, ctx.Workspace)) { string we = ctx.EnsureWorkspace(); if (we != null) return ToolOutcome.Fail(we); }
            DocExport.Result r = DocExport.Build(full, source, DocExport.Loader(ctx, full));
            if (r.Error != null) return ToolOutcome.Fail(r.Error);
            string werr = ToolKit.WriteBytes(ctx, full, r.Data);
            if (werr != null) return ToolOutcome.Fail("could not write " + full + ": " + werr);
            lock (ctx.Session.DocSources) { ctx.Session.DocSources[full] = source; ctx.Session.DocStamps[full] = RunChangeLog.Stamp(full); }
            ctx.Session.ReadFiles.Add(full);
            StringBuilder msg = new StringBuilder();
            msg.Append(told != null ? "Edited " : append && existed ? "Added to " : existed ? "Replaced " : "Created ").Append(told != null ? ToolKit.Rel(full, ctx.Workspace) + told : full).Append(" (").Append(r.Summary).Append(", ").Append(ModelCatalog.Size(r.Data.Length)).Append(").");
            if (r.Problems.Count > 0)
            {
                msg.Append("\nWarnings:");
                for (int i = 0; i < r.Problems.Count && i < 12; i++) msg.Append("\n- ").Append(r.Problems[i]);
            }
            if (r.Check.Length > 0) msg.Append('\n').Append(r.Check.TrimEnd());
            if (told == null) msg.Append(full.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) ? "\nThe user can open it from the chat. To change it later, use office on it." : "\nThe user can open it from the chat. To change it, use edit_file on this path with the words of your Markdown: the " + kind + " is made again from it (append=true adds to the end).");
            if (told == null) msg.Append(Wording.Document(ctx, full, content));
            if (full.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) && content.Length > 1500) msg.Append(DesignGuide.Nudge(ctx, "document"));
            List<ImageData> pics = null;
            if (OfficePages.Shows(full))
            {
                List<int> which;
                int count;
                pics = OfficePages.Pictures(ctx, full, null, null, 3, out which, out count);
                if (pics != null) msg.Append(OfficePages.Say(which, count, full.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)));
            }
            else if (SheetViewer.Book(full))
            {
                string say;
                pics = SheetShots.For(ctx, r.Data, null, 3, out say);
                msg.Append(say);
            }
            ToolOutcome res = ToolOutcome.Ok(msg.ToString(), (append && existed ? "added, " : existed ? "replaced, " : "new, ") + r.Summary);
            res.Images = pics;
            res.Paths = new List<string>(new string[] { full });
            res.Open = full;
            return res;
        }

        static HashSet<string> Telling(string s)
        {
            HashSet<string> l = new HashSet<string>(StringComparer.Ordinal);
            foreach (string x in (s ?? "").Split('\n')) if (x.Trim().Length > 6) l.Add(x.Trim());
            return l;
        }

        static bool Apart(string before, string now)
        {
            HashSet<string> old = Telling(before);
            if (old.Count < 20) return false;
            int all = old.Count;
            old.IntersectWith(Telling(now));
            return old.Count * 8 < all;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string content = S(a, "content");
            bool append = B(a, "append", false), joined = false;
            string err, lost = null;
            FileTarget t = ToolKit.Resolve(ctx, S(a, "path"), true, out err);
            if (string.IsNullOrEmpty(content) && append && t != null && t.Full != null)
            {
                int e0;
                string l0, now;
                lock (ctx.Session.Overwritten) ctx.Session.Overwritten.TryGetValue(t.Full, out lost);
                now = lost != null && File.Exists(t.Full) ? ToolKit.ReadDisk(t.Full, out e0, out l0, out err) : null;
                if (now != null) { content = Join(lost, now); append = false; joined = true; }
            }
            if (content == null) return ToolOutcome.Fail("content is required");
            content = Document.NormalizeNewlines(content);
            if (t == null) return ToolOutcome.Fail(err);
            if (t.Full != null && DocText.IsDocument(t.Full))
            {
                if (!DocExport.CanWrite(t.Full)) return ToolOutcome.Fail(DocText.CannotWrite(t.Full));
                return WriteDocument(ctx, t.Full, content, append);
            }
            if (t.Tab != null)
            {
                if (t.Tab.Path != null)
                {
                    string w = ctx.CheckWrite(t.Tab.Path, "Change a file");
                    if (w != null) { ToolOutcome d = ToolOutcome.Fail(w); d.Denied = true; return d; }
                }
                string before = Document.NormalizeNewlines(t.Tab.Text ?? "");
                bool emptyBefore = before.Length == 0;
                if (!append && !emptyBefore && !ctx.Session.ReadFiles.Contains(t.Tab.Key) && !(t.Full != null && ctx.Session.ReadFiles.Contains(t.Full)))
                    return ToolOutcome.Fail(t.Name + " already has content. Read it first with read_file, then use edit_file for changes, write_file to replace it, or write_file with append=true to add to the end.");
                if (!append && NonEmptyLines(before) >= 5)
                {
                    string ph = WriteCheck.Placeholder(content, before, t.Name);
                    if (ph != null) return ToolOutcome.Fail(WriteCheck.RefusalForWrite(ph, t.Name));
                }
                string final = append ? Join(before, content) : content;
                string e2 = ctx.Editor.SetTabText(t.Tab.Key, t.Tab.Version, final, ctx.Cfg.AutoSave, ctx.Cfg.RunId);
                string saveWarn = null;
                if (e2 != null && e2.StartsWith("!")) { saveWarn = e2.Substring(1); e2 = null; }
                if (e2 != null) return ToolOutcome.Fail(e2);
                ctx.Session.ReadFiles.Add(t.Tab.Key);
                int tl = ToolKit.LineCount(final), al = ToolKit.LineCount(content);
                string saved = saveWarn != null ? " " + saveWarn : t.Tab.Path != null && ctx.Cfg.AutoSave ? " Saved to disk." : t.Tab.Path == null ? " It is an unsaved tab." : "";
                string pr = WriteCheck.Problems(t.Name, emptyBefore ? null : before, final, append);
                ToolOutcome o = ToolOutcome.Ok((append ? "Added " + ToolKit.Lines(al) + " to " + t.Name + " (now " + ToolKit.Lines(tl) + ")." : "Wrote " + t.Name + " (" + ToolKit.Lines(tl) + ").") + saved + (pr != null ? "\n" + pr : ""),
                    append ? "+" + ToolKit.Lines(al) : ToolKit.Lines(tl));
                o.Paths = new List<string>(new string[] { t.Tab.Path ?? t.Tab.Title });
                return o;
            }
            string full = t.Full;
            if (Directory.Exists(full)) return ToolOutcome.Fail(full + " is a folder");
            bool existed = File.Exists(full);
            string deny = ctx.CheckWrite(full, existed ? (append ? "Add to a file" : "Replace a file") : "Create a file");
            if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
            int enc = 0;
            string eol = "\n", old = null;
            if (existed)
            {
                if (!append && !ctx.Session.ReadFiles.Contains(full))
                    return ToolOutcome.Fail(full + " already exists. Read it first with read_file, then use edit_file for changes, write_file to replace it, or write_file with append=true to add to the end.");
                if (!append && ctx.Session.ReadFiles.Stale(full))
                {
                    ctx.Session.ReadFiles.Remove(full);
                    return ToolOutcome.Fail(full + " was changed by the user or another program since you last read it, and writing the whole file would undo that. Read it again, then write it with those changes kept.");
                }
                if (append && new FileInfo(full).Length > BigText.From) return ToolOutcome.Fail("the file has " + ModelCatalog.Size(new FileInfo(full).Length) + ". Add to it with run_command: Add-Content -LiteralPath '" + full.Replace("'", "''") + "' -Encoding UTF8 -Value '...'");
                old = ToolKit.ReadDisk(full, out enc, out eol, out err);
                if (old == null && append) return ToolOutcome.Fail("could not read " + full + " to add to it: " + err);
                if (!append && old != null && old == content) return ToolOutcome.Ok(full + " already has exactly this content.", "No change to " + ReadFileTool.Short(full));
                if (!append && !joined && old != null && NonEmptyLines(old) >= 5)
                {
                    string ph = WriteCheck.Placeholder(content, old, full);
                    if (ph != null) return ToolOutcome.Fail(WriteCheck.RefusalForWrite(ph, full));
                }
            }
            string finalText = append && old != null ? Join(old, content) : content;
            if (Encoding.UTF8.GetByteCount(finalText) > 16 * 1024 * 1024) return ToolOutcome.Fail("the content is too large (over 16 MB)");
            if (ctx.Cfg.WorkspaceIsDefault && AgentPaths.IsInside(full, ctx.Workspace)) { string we = ctx.EnsureWorkspace(); if (we != null) return ToolOutcome.Fail(we); }
            string werr = ToolKit.WriteDisk(ctx, full, finalText, enc, eol);
            if (werr != null) return ToolOutcome.Fail("could not write " + full + ": " + werr);
            ctx.Session.ReadFiles.Add(full);
            if (ctx.Cfg.OpenFiles && ctx.TabsOpened < 3) { ctx.TabsOpened++; ctx.Editor.OpenFile(full, 0); }
            int lines = ToolKit.LineCount(finalText), added = ToolKit.LineCount(content);
            string problems = WriteCheck.Problems(full, existed ? old : null, finalText, append);
            string msg = append && existed ? "Added " + ToolKit.Lines(added) + " to " + full + " (now " + ToolKit.Lines(lines) + ")." : joined ? "Put the part from before in front again: " + full + " (now " + ToolKit.Lines(lines) + ")." : (existed ? "Replaced " : "Created ") + full + " (" + ToolKit.Lines(lines) + ").";
            bool gone = !append && !joined && old != null && ctx.Changes.CreatedFiles().Exists(delegate(string f) { return string.Equals(f, full, StringComparison.OrdinalIgnoreCase); }) && Apart(old, finalText);
            lock (ctx.Session.Overwritten) { if (gone) ctx.Session.Overwritten[full] = old; else ctx.Session.Overwritten.Remove(full); }
            if (gone) msg += " The " + ToolKit.Lines(ToolKit.LineCount(old)) + " it had before are gone. If this was meant to come after them, send write_file with this path and append=true and no content: that puts both together.";
            string guide = existed || ctx.Session.IsHelper ? null : DesignGuide.Late(ctx, full, finalText);
            ToolOutcome res = ToolOutcome.Ok(msg + (problems != null ? "\n" + problems : "") + (guide != null ? "\n\n" + guide : ""),
                append && existed ? "+" + ToolKit.Lines(added) : (existed ? "replaced, " : "new file, ") + ToolKit.Lines(lines));
            res.Paths = new List<string>(new string[] { full });
            res.Fresh = !existed;
            return res;
        }
    }

    class EditFileTool : AgentTool
    {
        public override string Name { get { return "edit_file"; } }
        public override string Description { get { return "Replace exact text in a file or open tab. old_string must occur exactly once: copy it from read_file without the line numbers, keep the indentation and include enough lines to make it unique. replace_all changes every occurrence. An empty new_string deletes the text. The same change in many files is one call: with a pattern as path (site/**/*.html) every occurrence in all of them is replaced."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("path", P("string", ""), true,
                           "old_string", P("string", ""), true,
                           "new_string", P("string", ""), true,
                           "replace_all", P("boolean", ""), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return "Edit " + (Many(S(a, "path")) ? "many files, " : "") + ReadFileTool.Short(S(a, "path")); }

        static bool Many(string path)
        {
            return path != null && (path.IndexOfAny(new[] { '*', '?' }) >= 0 || path.IndexOf('{') >= 0 && path.IndexOf(',', path.IndexOf('{')) > 0 && path.IndexOf('}') > path.IndexOf('{') && !File.Exists(path));
        }

        class Change
        {
            public string Old, New;
            public bool All;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            List<Change> changes = new List<Change>();
            int insertLine = a != null && a.ContainsKey("insert_line") ? I(a, "insert_line", -1) : -1;
            List<object> edits = a != null && a.ContainsKey("edits") ? a["edits"] as List<object> : null;
            if (edits != null)
            {
                foreach (object item in edits)
                {
                    Change c = new Change();
                    c.Old = Json.Str(item, "old_string");
                    c.New = Json.Str(item, "new_string");
                    c.All = Json.Bool(item, "replace_all");
                    if (c.Old == null || c.New == null) return ToolOutcome.Fail("each item in edits needs old_string and new_string");
                    changes.Add(c);
                }
                if (changes.Count == 0) return ToolOutcome.Fail("edits is empty");
            }
            else if (insertLine < 0)
            {
                Change c = new Change();
                c.Old = S(a, "old_string");
                c.New = S(a, "new_string");
                c.All = B(a, "replace_all", false);
                if (c.Old == null || c.New == null) return ToolOutcome.Fail("old_string and new_string are required");
                changes.Add(c);
            }
            foreach (Change c in changes) { c.Old = Document.NormalizeNewlines(c.Old); c.New = Document.NormalizeNewlines(c.New); }
            if (changes.Count > 0 && Many(S(a, "path"))) return Across(ctx, S(a, "path"), changes);
            string err;
            FileTarget t = ToolKit.Resolve(ctx, S(a, "path"), true, out err);
            if (t == null) return ToolOutcome.Fail(err);
            string source = null;
            if (t.Full != null && DocText.IsDocument(t.Full) && (source = ReadFileTool.Written(ctx, t.Full)) == null) return ToolOutcome.Fail(DocText.CannotWrite(t.Full));
            string text;
            int enc = 0;
            string eol = "\r\n";
            if (source != null) text = source;
            else if (t.Tab != null)
            {
                text = Document.NormalizeNewlines(t.Tab.Text ?? "");
                if (t.Tab.Path != null)
                {
                    string w = ctx.CheckWrite(t.Tab.Path, "Change a file");
                    if (w != null) { ToolOutcome d = ToolOutcome.Fail(w); d.Denied = true; return d; }
                }
            }
            else
            {
                if (Directory.Exists(t.Full)) return ToolOutcome.Fail(ToolKit.Where(t.Full, ctx.Workspace) + " is a folder. To make the same change in all its files give a pattern as path, such as " + ToolKit.Rel(t.Full, ctx.Workspace) + "/**/*.html.");
                if (!File.Exists(t.Full))
                {
                    List<string> sim = PathHelp.Similar(t.Full, ctx.Workspace, ctx.Ct, false);
                    return ToolOutcome.Fail("file not found: " + t.Full + "." + (sim.Count > 0 ? PathHelp.Describe(sim, ctx.Workspace) : " Use write_file to create it."));
                }
                string w = ctx.CheckWrite(t.Full, "Change a file");
                if (w != null) { ToolOutcome d = ToolOutcome.Fail(w); d.Denied = true; return d; }
                string r = ctx.CheckRead(t.Full);
                if (r != null) { ToolOutcome d = ToolOutcome.Fail(r); d.Denied = true; return d; }
                text = ToolKit.ReadDisk(t.Full, out enc, out eol, out err);
                if (text == null) return ToolOutcome.Fail(err);
            }
            string result = text, note = "", diff = "";
            int replaced = 0, startLine = 0, newLines = 0;
            if (insertLine >= 0)
            {
                string ins = S(a, "new_string");
                if (ins == null) return ToolOutcome.Fail("new_string is required to insert text");
                ins = Document.NormalizeNewlines(ins);
                List<string> lines = new List<string>(text.Split('\n'));
                if (insertLine > lines.Count) return ToolOutcome.Fail("the file has only " + lines.Count + " lines; insert_line must be 0-" + lines.Count);
                if (text.Length == 0) lines.Clear();
                lines.InsertRange(Math.Min(insertLine, lines.Count), ins.Split('\n'));
                result = string.Join("\n", lines.ToArray());
                replaced = 1;
                startLine = insertLine + 1;
                newLines = ToolKit.CountLines(ins);
                diff = EditFileTool.Diff("", ins);
            }
            else
            {
                for (int k = 0; k < changes.Count; k++)
                {
                    Change c = changes[k];
                    if (c.Old == c.New) return ToolOutcome.Fail((changes.Count > 1 ? "Edit " + (k + 1) + ": " : "") + "old_string and new_string are the same - nothing to change");
                    if (TextLines(c.Old) >= 2)
                    {
                        string ph = WriteCheck.Placeholder(c.New, c.Old + "\n" + text, t.Name);
                        if (ph != null) return ToolOutcome.Fail(WriteCheck.RefusalForEdit(ph));
                    }
                    string res, n2;
                    int rep, sl;
                    string e = ApplyOne(ctx, result, c, t.Name, out res, out rep, out sl, out n2);
                    if (e != null && source != null) e = e.Replace("Read the file again (read_file) and copy the exact text.", "This document is made from the Markdown you wrote: use its words and signs as they stood there.").Replace("read the current text before trying again, or use write_file to replace the whole file", "write the whole document again with write_file");
                    if (e != null)
                    {
                        if (changes.Count > 1) e = "Edit " + (k + 1) + " of " + changes.Count + ": " + e + " None of the edits were made.";
                        return ToolOutcome.Fail(e);
                    }
                    if (k == 0) { startLine = sl; newLines = ToolKit.CountLines(c.New); }
                    result = res;
                    replaced += rep;
                    if (n2.Length > 0 && note.IndexOf(n2, StringComparison.Ordinal) < 0) note += n2;
                    diff += EditFileTool.Diff(c.Old, c.New);
                }
            }
            ctx.Session.EditFailures.Remove(t.Name);
            if (source != null) return WriteFileTool.WriteDocument(ctx, t.Full, result, false, ": " + replaced + (replaced == 1 ? " replacement" : " replacements") + " in its Markdown, made again");
            string tabWarn = null;
            if (t.Tab != null)
            {
                string e2 = ctx.Editor.SetTabText(t.Tab.Key, t.Tab.Version, result, ctx.Cfg.AutoSave, ctx.Cfg.RunId);
                if (e2 != null && e2.StartsWith("!")) { tabWarn = e2.Substring(1); e2 = null; }
                if (e2 != null) return ToolOutcome.Fail(e2);
            }
            else
            {
                string werr = ToolKit.WriteDisk(ctx, t.Full, result, enc, eol);
                if (werr != null) return ToolOutcome.Fail("could not save " + t.Full + ": " + werr);
                if (ctx.Cfg.OpenFiles && ctx.TabsOpened < 3) { ctx.TabsOpened++; ctx.Editor.OpenFile(t.Full, startLine); }
            }
            int from = Math.Max(1, startLine - 2), to = Math.Min(ToolKit.CountLines(result), startLine + Math.Min(newLines, 30) + 1);
            string called = t.Full != null ? ToolKit.Rel(t.Full, ctx.Workspace) : t.Name;
            int plus = 0, minus = 0;
            foreach (string dl in diff.Split('\n')) { if (dl.StartsWith("+ ")) plus++; else if (dl.StartsWith("- ")) minus++; }
            string summary = "+" + plus + " \u2212" + minus + (replaced > 1 ? ", " + replaced + " places" : "");
            string problems = WriteCheck.Problems(t.Name, text, result, false);
            string head = insertLine >= 0 ? "Inserted " + newLines + " lines into " + called + " after line " + insertLine :
                          "Edited " + called + ": " + replaced + (replaced == 1 ? " replacement" : " replacements") + (changes.Count == 1 && replaced == 1 ? " at line " + startLine : "") + note;
            head += note.Length > 0 && changes.Count == 1 ? ". Lines " + from + "-" + to + " now read:\n" + ToolKit.Numbered(result, from, to) : ".\n";
            ToolOutcome o = ToolOutcome.Ok(head + (problems != null ? problems + "\n" : "") + (tabWarn != null ? tabWarn + "\n" : ""), summary);
            o.Detail = diff;
            o.Paths = new List<string>(new string[] { t.Tab != null ? (t.Tab.Path ?? t.Tab.Title) : t.Full });
            return o;
        }

        static int TextLines(string s)
        {
            int n = 0;
            foreach (string l in s.Split('\n')) if (l.Trim().Length > 0) n++;
            return n;
        }

        ToolOutcome Across(ToolContext ctx, string path, List<Change> changes)
        {
            string p = path.Trim().Trim('"', '\'', '`').Replace('\\', '/'), err = null;
            int cut = p.LastIndexOf('/', p.IndexOfAny(new[] { '*', '?', '{' }));
            string dir = cut < 0 ? "" : cut == 0 ? "/" : p.Substring(0, cut), rest = p.Substring(cut + 1);
            string root = dir.Length == 0 || dir == "." ? ctx.Workspace : AgentPaths.Resolve(dir.EndsWith(":", StringComparison.Ordinal) ? dir + "/" : dir, ctx.Workspace, out err);
            if (root == null) return ToolOutcome.Fail(err);
            if (!Directory.Exists(root) && ToolKit.Unborn(ctx, root)) return ToolOutcome.Ok(ToolKit.StillEmpty, "Workspace is empty");
            if (!Directory.Exists(root)) return ToolOutcome.Fail("folder not found: " + root + "." + PathHelp.Describe(PathHelp.Similar(root, ctx.Workspace, ctx.Ct, true), ctx.Workspace));
            Regex rx;
            try { rx = ToolKit.Glob(rest, false); } catch (ArgumentException) { return ToolOutcome.Fail("invalid pattern"); }
            for (int k = 0; k < changes.Count; k++)
            {
                string nr = changes.Count > 1 ? "Edit " + (k + 1) + ": " : "";
                if (changes[k].Old.Length == 0) return ToolOutcome.Fail(nr + "old_string is empty");
                if (changes[k].Old == changes[k].New) return ToolOutcome.Fail(nr + "old_string and new_string are the same - nothing to change");
            }
            string deny = ctx.CheckRead(root);
            if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
            Dictionary<string, string> open = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (TabInfo tab in ctx.Editor.Tabs(true)) if (tab.Path != null && tab.Text != null) open[tab.Path] = tab.Text;
            List<string> files = new List<string>(), without = new List<string>();
            List<List<object>> work = new List<List<object>>();
            int[] places = new int[changes.Count], inFiles = new int[changes.Count];
            int start = root.TrimEnd('\\', '/').Length + 1;
            ToolKit.Walk(root, delegate (string f)
            {
                if (f.Length <= start || !rx.IsMatch(f.Substring(start).Replace('\\', '/')) || AgentPaths.Sensitive(f) != null || DocText.IsDocument(f)) return true;
                string text;
                if (open.TryGetValue(f, out text)) text = Document.NormalizeNewlines(text);
                else
                {
                    int enc;
                    string eol, wrong;
                    try { if (new FileInfo(f).Length > 2 * 1024 * 1024) return true; } catch (Exception) { return true; }
                    text = ToolKit.ReadDisk(f, out enc, out eol, out wrong);
                    if (text == null) return true;
                }
                List<object> mine = new List<object>();
                for (int k = 0; k < changes.Count; k++)
                {
                    int n = 0;
                    for (int at = text.IndexOf(changes[k].Old, StringComparison.Ordinal); at >= 0; at = text.IndexOf(changes[k].Old, at + changes[k].Old.Length, StringComparison.Ordinal)) n++;
                    if (n == 0) continue;
                    places[k] += n;
                    inFiles[k]++;
                    text = text.Replace(changes[k].Old, changes[k].New);
                    mine.Add(new Dictionary<string, object> { { "old_string", changes[k].Old }, { "new_string", changes[k].New }, { "replace_all", true } });
                }
                if (mine.Count == 0) without.Add(f); else { files.Add(f); work.Add(mine); }
                return files.Count <= 400;
            }, ctx.Ct, 50000);
            string where = ToolKit.Where(root, ctx.Workspace);
            if (files.Count > 400) return ToolOutcome.Fail("More than 400 files under " + where + " have this text. Nothing was changed: take a narrower pattern.");
            if (files.Count == 0) return ToolOutcome.Fail(without.Count == 0 ? "No text file under " + where + " matches " + rest + "." : "None of the " + without.Count + " files under " + where + " that match " + rest + " has " + (changes.Count > 1 ? "any of these texts" : "this text") + ". Copy it from read_file exactly, with its line breaks and spaces.");
            string no = Allow(ctx, files, root, where);
            if (no != null) { ToolOutcome d = ToolOutcome.Fail(no); d.Denied = true; return d; }
            StringBuilder names = new StringBuilder(), wrongs = new StringBuilder(), after = new StringBuilder();
            List<string> done = new List<string>();
            int all = 0;
            for (int i = 0; i < files.Count && !ctx.Ct.IsCancelled; i++)
            {
                string name = files[i].Substring(start).Replace('\\', '/');
                ToolOutcome o = Run(ctx, new Dictionary<string, object> { { "path", files[i] }, { "edits", work[i] } });
                if (o.Error)
                {
                    wrongs.Append("Not changed: ").Append(name).Append(": ").Append(o.Text).Append('\n');
                    if (o.Denied) break;
                    continue;
                }
                int n = 0;
                Match m = Regex.Match(o.Text, @": (\d+) replacements?", RegexOptions.CultureInvariant);
                if (m.Success) int.TryParse(m.Groups[1].Value, out n);
                all += n;
                done.Add(files[i]);
                if (done.Count <= 60) names.Append(names.Length > 0 ? ", " : "").Append(name).Append(n > 1 ? " (" + n + ")" : "");
                int line = o.Text.IndexOf('\n');
                if (line >= 0 && o.Text.Substring(line).Trim().Length > 0) after.Append(name).Append(": ").Append(o.Text.Substring(line).Trim()).Append('\n');
            }
            if (done.Count > 60) names.Append(" and ").Append(done.Count - 60).Append(" more");
            StringBuilder sb = new StringBuilder();
            if (done.Count > 0) sb.Append("Edited ").Append(done.Count).Append(done.Count == 1 ? " file" : " files").Append(" under ").Append(where).Append(", ").Append(all).Append(all == 1 ? " replacement: " : " replacements: ").Append(names).Append(".\n");
            if (changes.Count > 1) for (int k = 0; k < changes.Count; k++) sb.Append("Edit ").Append(k + 1).Append(inFiles[k] == 0 ? ": its text is in none of them.\n" : ": " + places[k] + (places[k] == 1 ? " place" : " places") + " in " + inFiles[k] + (inFiles[k] == 1 ? " file.\n" : " files.\n"));
            if (without.Count > 0 && without.Count <= 15) sb.Append("Left as they are, because the text isn't in them: ").Append(string.Join(", ", without.ConvertAll(delegate (string f) { return f.Substring(start).Replace('\\', '/'); }).ToArray())).Append(".\n");
            sb.Append(wrongs).Append(after);
            if (done.Count == 0) { ToolOutcome d = ToolOutcome.Fail(sb.ToString().Trim()); d.Denied = wrongs.ToString().IndexOf("did not allow", StringComparison.Ordinal) >= 0; return d; }
            string diff = "";
            foreach (Change c in changes) diff += Diff(c.Old, c.New);
            ToolOutcome r = ToolOutcome.Ok(sb.ToString(), done.Count + (done.Count == 1 ? " file, " : " files, ") + all + (all == 1 ? " place" : " places"));
            r.Detail = diff;
            r.Paths = done;
            return r;
        }

        static string Allow(ToolContext ctx, List<string> files, string root, string where)
        {
            PermissionState ps = ctx.Session.Perms;
            bool guard = ps.Auto && ps.WebGuard && ps.Tainted;
            List<string> outside = files.FindAll(delegate (string f) { return !AgentPaths.IsInside(f, ctx.Workspace); });
            if (outside.Count < 2 || ps.Auto && !guard) return null;
            PermissionAsk k = new PermissionAsk();
            k.Kind = "write";
            k.Title = "Change " + outside.Count + " files outside the work folder";
            int start = root.TrimEnd('\\', '/').Length + 1;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < outside.Count && i < 60; i++) sb.Append(i > 0 ? "\n" : "").Append(outside[i].Substring(start));
            if (outside.Count > 60) sb.Append("\n... and ").Append(outside.Count - 60).Append(" more");
            k.Detail = sb.ToString();
            k.Where = root;
            k.Key = "many:" + root;
            k.Reason = (guard ? ps.HasRead + ", so changes outside the work folder need your OK. " : "") + "The same text is replaced in all of them, and you can undo it afterwards.";
            if (!ctx.Approve(k)) return "The user did not allow changing these files. Do not try another way; ask the user if you need it.";
            if (ctx.Granted == null) ctx.Granted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in outside) ctx.Granted.Add(f);
            return null;
        }

        internal static string Change1(ToolContext ctx, string text, List<object> edits, string name, out string result)
        {
            result = Document.NormalizeNewlines(text);
            EditFileTool by = new EditFileTool();
            for (int i = 0; i < edits.Count; i++)
            {
                Change c = new Change { Old = Json.Str(edits[i], "old_string") ?? Json.Str(edits[i], "old") ?? Json.Str(edits[i], "find"), New = Json.Str(edits[i], "new_string") ?? Json.Str(edits[i], "new") ?? Json.Str(edits[i], "replace"), All = Json.Bool(edits[i], "replace_all") };
                if (string.IsNullOrEmpty(c.Old) || c.New == null) return "each item in edits needs old_string and new_string";
                c.Old = Document.NormalizeNewlines(c.Old);
                c.New = Document.NormalizeNewlines(c.New);
                if (c.Old == c.New) continue;
                string next, note;
                int n, line;
                string e = by.ApplyOne(ctx, result, c, name, out next, out n, out line, out note);
                if (e != null) return (edits.Count > 1 ? "edit " + (i + 1) + " of " + edits.Count + ": " : "") + e + (edits.Count > 1 ? " None of the edits were made." : "");
                result = next;
            }
            ctx.Session.EditFailures.Remove(name);
            return null;
        }

        string ApplyOne(ToolContext ctx, string text, Change c, string name, out string result, out int replaced, out int startLine, out string note)
        {
            result = null;
            replaced = 0;
            startLine = 0;
            note = "";
            string oldS = c.Old, newS = c.New;
            string err;
            if (oldS.Length == 0)
            {
                if (text.Trim().Length > 0) return "old_string is empty but the file is not; give the text to replace, or use write_file to replace everything";
                result = newS;
                replaced = 1;
                startLine = 1;
                return null;
            }
            int count = TextMatch.Count(text, oldS);
            if (count == 0)
            {
                string stripped = TextMatch.StripLineNumbers(oldS);
                if (stripped != null && TextMatch.Count(text, stripped) > 0)
                {
                    oldS = stripped;
                    string ns = TextMatch.StripLineNumbers(newS);
                    if (ns != null) newS = ns;
                    count = TextMatch.Count(text, oldS);
                    note = " (line-number prefixes were removed from your old_string)";
                }
            }
            if (count == 0)
            {
                string trimmedOld = TrimLines(oldS);
                if (trimmedOld != oldS && TextMatch.Count(TrimLines(text), trimmedOld) == 1 && !c.All)
                {
                    string loose = TextMatch.LooseReplace(text, oldS, newS, out startLine, out err);
                    if (loose != null) { result = loose; replaced = 1; note = " (matched after ignoring trailing spaces)"; return null; }
                }
                string loose2 = TextMatch.LooseReplace(text, oldS, newS, out startLine, out err);
                if (loose2 != null)
                {
                    result = loose2;
                    replaced = 1;
                    note = " (matched after adjusting indentation)";
                    return null;
                }
                if (err != null) return err;
                int fails;
                ctx.Session.EditFailures.TryGetValue(name, out fails);
                ctx.Session.EditFailures[name] = ++fails;
                int best;
                string hint = EditAssist.ClosestBlock(text, oldS, fails >= 2 ? 12 : 3, out best);
                StringBuilder msg = new StringBuilder("old_string was not found in " + name + ".");
                if (hint != null)
                {
                    string diffNote = EditAssist.FirstDifference(text, oldS, best);
                    msg.Append(" The closest part of the file is around line ").Append(best);
                    if (diffNote != null) msg.Append(" (").Append(diffNote).Append(")");
                    msg.Append(":\n").Append(hint).Append("Copy old_string exactly from these lines, without the line numbers.");
                }
                else msg.Append(" Nothing similar was found. Read the file again (read_file) and copy the exact text.");
                if (fails >= 2) msg.Append(" This is failed edit number " + fails + " on this file: read the current text before trying again, or use write_file to replace the whole file.");
                return msg.ToString();
            }
            if (count > 1 && !c.All)
            {
                List<int> at = EditAssist.MatchLines(text, oldS, 10);
                StringBuilder ls = new StringBuilder();
                foreach (int l in at) { if (ls.Length > 0) ls.Append(", "); ls.Append(l); }
                return "old_string occurs " + count + " times in " + name + " (at lines " + ls + (count > at.Count ? ", ..." : "") + "). Include more surrounding lines to make it unique, or set replace_all to true.";
            }
            int first = text.IndexOf(oldS, StringComparison.Ordinal);
            startLine = ToolKit.CountLines(text.Substring(0, first));
            result = c.All ? text.Replace(oldS, newS) : text.Substring(0, first) + newS + text.Substring(first + oldS.Length);
            replaced = c.All ? count : 1;
            return null;
        }

        static string TrimLines(string s)
        {
            string[] l = s.Split('\n');
            for (int i = 0; i < l.Length; i++) l[i] = l[i].TrimEnd(' ', '\t');
            return string.Join("\n", l);
        }

        public static string Diff(string oldS, string newS)
        {
            StringBuilder sb = new StringBuilder();
            string[] o = oldS.Length == 0 ? new string[0] : oldS.Split('\n'), n = newS.Split('\n');
            int pre = 0;
            while (pre < o.Length && pre < n.Length && o[pre] == n[pre]) pre++;
            int post = 0;
            while (post < o.Length - pre && post < n.Length - pre && o[o.Length - 1 - post] == n[n.Length - 1 - post]) post++;
            int shown = 0;
            for (int i = pre; i < o.Length - post && shown < 60; i++, shown++) sb.Append("- ").Append(o[i]).Append('\n');
            for (int i = pre; i < n.Length - post && shown < 120; i++, shown++) sb.Append("+ ").Append(n[i]).Append('\n');
            return sb.ToString();
        }
    }

    class ListDirTool : AgentTool
    {
        public override string Name { get { return "list_directory"; } }
        public override string Description { get { return "List a folder (default: the workspace): its files, and its folders with the names of what is in them."; } }
        public override Dictionary<string, object> Schema { get { return Obj("path", P("string", "Folder path (default: the workspace)"), false); } }
        public override string Label(Dictionary<string, object> a)
        {
            string p = (S(a, "path") ?? "").Trim().TrimEnd('/', '\\');
            return "List " + (p.Length == 0 || p == "." || WorkFolders.Root != null && WorkFolders.IsOwnFolder(p, WorkFolders.Root) ? "the work folder" : ReadFileTool.Short(p));
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string p = S(a, "path");
            string err = null;
            string full = string.IsNullOrEmpty(p) ? ctx.Workspace : AgentPaths.Resolve(p, ctx.Workspace, out err);
            if (full == null) return ToolOutcome.Fail("invalid path: " + err);
            if (!Directory.Exists(full))
            {
                if (ToolKit.Unborn(ctx, full)) return ToolOutcome.Ok(ToolKit.StillEmpty, "Workspace is empty");
                if (File.Exists(full)) return ToolOutcome.Fail(full + " is a file, not a folder. Use read_file to read it.");
                List<string> sim = PathHelp.Similar(full, ctx.Workspace, ctx.Ct, true);
                return ToolOutcome.Fail("folder not found: " + full + "." + PathHelp.Describe(sim, ctx.Workspace));
            }
            string deny = ctx.CheckRead(full);
            if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
            StringBuilder sb = new StringBuilder();
            sb.Append(ToolKit.Where(full, ctx.Workspace)).Append(":\n");
            int n = 0, dirs = 0, files = 0;
            try
            {
                string[] ds = Directory.GetDirectories(full), fs = Directory.GetFiles(full);
                Array.Sort(ds, StringComparer.OrdinalIgnoreCase);
                Array.Sort(fs, StringComparer.OrdinalIgnoreCase);
                int room = ds.Length <= 30 ? 2500 : 0;
                foreach (string d in ds)
                {
                    dirs++;
                    if (n++ >= 300) continue;
                    string inside = room <= 0 ? "" : Inside(d);
                    room -= inside.Length;
                    sb.Append("  ").Append(System.IO.Path.GetFileName(d)).Append('/').Append(inside).Append('\n');
                }
                foreach (string f in fs)
                {
                    files++;
                    if (n++ < 300)
                    {
                        long len = 0;
                        try { len = new FileInfo(f).Length; } catch { }
                        sb.Append("  ").Append(System.IO.Path.GetFileName(f)).Append("  (").Append(len < 1024 ? len + " B" : ModelCatalog.Size(len) ?? (len / 1024) + " KB").Append(")\n");
                    }
                }
            }
            catch (Exception ex) { return ToolOutcome.Fail(ex.Message); }
            if (n > 300) sb.Append("  ... ").Append(n - 300).Append(" more\n");
            if (n == 0) sb.Append("  (empty)\n");
            return ToolOutcome.Ok(sb.ToString(), dirs + (dirs == 1 ? " folder, " : " folders, ") + files + (files == 1 ? " file" : " files"));
        }

        static string Inside(string d)
        {
            string own = System.IO.Path.GetFileName(d).ToLowerInvariant();
            if (own == ".git" || own == "node_modules" || own == "bin" || own == "obj" || own == ".vs" || own == "__pycache__" || own == ".venv" || own == "venv") return "";
            if (OutFiles.IsChecks(d)) return "  (the check pictures of the 3D models; they belong there and can stay)";
            List<string> l = new List<string>();
            int more = 0;
            try
            {
                foreach (string e in Directory.EnumerateFileSystemEntries(d))
                {
                    if (l.Count >= 400) { more++; if (more > 5000) break; continue; }
                    l.Add(System.IO.Path.GetFileName(e) + (Directory.Exists(e) ? "/" : ""));
                }
            }
            catch (Exception) { return ""; }
            if (l.Count == 0) return "  (empty)";
            l.Sort(StringComparer.OrdinalIgnoreCase);
            StringBuilder sb = new StringBuilder("  ");
            int shown = 0;
            foreach (string s in l)
            {
                if (shown == 12 || sb.Length > 260) break;
                sb.Append(shown++ > 0 ? ", " : "").Append(s.Length > 60 ? s.Substring(0, 57) + "..." : s);
            }
            if (l.Count + more > shown) sb.Append(", and ").Append(l.Count + more - shown).Append(more > 5000 ? "+" : "").Append(" more");
            return sb.ToString();
        }
    }

    class FindFilesTool : AgentTool
    {
        public override string Name { get { return "find_files"; } }
        public override string Description { get { return "Find files by name pattern, for example \"*.py\", \"**/*.test.js\" or \"src/**/config.{json,yaml}\". Searches below a folder (default: the workspace), skipping .git, node_modules, bin, obj and similar."; } }
        public override Dictionary<string, object> Schema { get { return Obj("pattern", P("string", "Glob pattern"), true, "path", P("string", "Folder to search (default: the workspace)"), false); } }
        public override string Label(Dictionary<string, object> a) { return Wanted(S(a, "pattern")); }

        internal static string Wanted(string pattern)
        {
            string p = (pattern ?? "").Trim().Replace('\\', '/');
            p = p.Substring(p.LastIndexOf('/') + 1);
            Match end = Regex.Match(p, @"\.(\{[^{}]*\}|\w+)$");
            List<string> kinds = Pieces(end.Success ? end.Groups[1].Value : ""), names = Pieces(end.Success ? p.Substring(0, end.Index) : p);
            string kind = kinds.Count == 0 ? "" : Listed(kinds.ConvertAll(delegate(string k) { return k.ToUpperInvariant(); }), "other") + " ";
            return "Find " + kind + "files" + (names.Count > 0 ? " named " + Listed(names, (names.Count - 3).ToString(CultureInfo.InvariantCulture) + " more") : "");
        }

        static List<string> Pieces(string s)
        {
            List<string> l = new List<string>();
            foreach (string w in Regex.Split(s, @"[*?{},\[\]!|]+")) { string t = w.Trim(' ', '-', '_', '.'); if (t.Length > 0 && !l.Contains(t)) l.Add(t); }
            return l;
        }

        static string Listed(List<string> l, string rest)
        {
            if (l.Count > 4) { l = l.GetRange(0, 3); l.Add(rest); }
            return l.Count < 2 ? string.Join("", l.ToArray()) : string.Join(", ", l.GetRange(0, l.Count - 1).ToArray()) + " and " + l[l.Count - 1];
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string pattern = S(a, "pattern");
            if (string.IsNullOrEmpty(pattern)) return ToolOutcome.Fail("pattern is required");
            string p = S(a, "path"), err = null;
            string root = string.IsNullOrEmpty(p) ? ctx.Workspace : AgentPaths.Resolve(p, ctx.Workspace, out err);
            if (root == null) return ToolOutcome.Fail(err);
            if (!Directory.Exists(root) && ToolKit.Unborn(ctx, root)) return ToolOutcome.Ok(ToolKit.StillEmpty, "Workspace is empty");
            if (!Directory.Exists(root)) return ToolOutcome.Fail("folder not found: " + root);
            bool nameOnly = pattern.IndexOf('/') < 0 && pattern.IndexOf('\\') < 0;
            Regex rx;
            try { rx = ToolKit.Glob(pattern, nameOnly); } catch { return ToolOutcome.Fail("invalid pattern"); }
            List<string> hits = new List<string>();
            int extra = 0;
            bool all = Collect(ctx, root, rx, nameOnly, hits, ref extra);
            string note = "";
            if (hits.Count == 0 && pattern.IndexOfAny(new char[] { '*', '?', '{' }) < 0)
            {
                string bare = pattern.Replace('\\', '/').TrimEnd('/');
                if (bare.IndexOf('/') >= 0) bare = bare.Substring(bare.LastIndexOf('/') + 1);
                if (bare.Length > 0)
                {
                    try { rx = ToolKit.Glob("*" + bare + "*", true); } catch { rx = null; }
                    if (rx != null) Collect(ctx, root, rx, true, hits, ref extra);
                    if (hits.Count > 0) note = "Nothing is named exactly \"" + pattern + "\"; these file names contain \"" + bare + "\". ";
                }
            }
            else if (hits.Count == 0 && !nameOnly)
            {
                string last = pattern.Replace('\\', '/');
                last = last.Substring(last.LastIndexOf('/') + 1);
                if (last.Length > 0 && last != "**")
                {
                    try { rx = ToolKit.Glob(last, true); } catch { rx = null; }
                    if (rx != null) Collect(ctx, root, rx, true, hits, ref extra);
                    if (hits.Count > 0) note = "Nothing matches \"" + pattern + "\" exactly; these files match \"" + last + "\" in other folders. ";
                }
            }
            if (hits.Count == 0) return ToolOutcome.Ok("No files match \"" + pattern + "\" under " + ToolKit.Where(root, ctx.Workspace) + ". " + (all ? "Try a broader pattern, or use list_directory to look around." : Partly), "No matches");
            StringBuilder sb = new StringBuilder(note);
            sb.Append(hits.Count + extra).Append(hits.Count + extra == 1 ? " file" : " files").Append(" under ").Append(ToolKit.Where(root, ctx.Workspace)).Append(":\n");
            foreach (string h in hits) sb.Append(h).Append('\n');
            if (extra > 0) sb.Append("... and ").Append(extra).Append(" more\n");
            if (!all) sb.Append(Partly).Append('\n');
            return ToolOutcome.Ok(sb.ToString(), (hits.Count + extra) + " files");
        }

        const string Partly = "The folder holds too much to go through all of it, so there may be more: a path further down finds it.";

        static bool Collect(ToolContext ctx, string root, Regex rx, bool nameOnly, List<string> hits, ref int extra)
        {
            int more = 0;
            List<string> found = hits;
            bool all = ToolKit.Walk(root, delegate(FileInfo f)
            {
                if (!(nameOnly ? rx.IsMatch(f.Name) : rx.IsMatch(ToolKit.Rel(f.FullName, root)))) return true;
                if (found.Count < 300) found.Add(ToolKit.Rel(f.FullName, root)); else more++;
                return true;
            }, ctx.Ct, 1000000, 20);
            extra += more;
            return all;
        }
    }

    class CodeRun
    {
        public string Source, Title, Danger, Category, Key, What;
        public bool Network, Plain;
    }

    class RunCommandTool : AgentTool
    {
        static readonly Dictionary<string, string> HelperEnv = new Dictionary<string, string> { { "BROWSER", "none" } };
        public bool Sandboxed;

        public static string GitAlarm(ToolContext ctx, ShellJob j)
        {
            if (j == null || j.GitWarned || !j.Sandboxed || !Sandbox.GitReplaced(j.GitWatch)) return null;
            j.GitWarned = true;
            if (ctx != null && ctx.Ui != null) ctx.Ui.Notice("A sandboxed command replaced the .git folder in " + Path.GetDirectoryName(j.GitWatch) + ". Git run outside the sandbox there, by you, your editor or an approved command, would use what is in it now, hooks and settings included. Check it before you use git in that folder.", 2);
            return "[MinGent] Warning: this sandboxed command replaced the workspace's .git folder. Git run outside the sandbox there would use it, hooks and settings included. Mingent told the user. Don't run git outside the sandbox in that folder until the user has checked it.";
        }

        public static string SandboxHint(ShellJob j, string output)
        {
            if (j == null || !j.Sandboxed || j.ExitCode == 0 || string.IsNullOrEmpty(output) || !Sandbox.Blocked.IsMatch(output)) return null;
            return "[MinGent] The sandbox may have blocked this. Sandboxed commands can change files only in the workspace" +
                (j.SandboxNote != null ? " (and not even there right now: " + j.SandboxNote + ")" : ", not in its .git folder,") +
                " and in Mingent's own temp and cache folders, and they can't change other programs, settings or the user's saved sign-ins. If the command needs more, run it again with outside_sandbox=true; Mingent asks the user first.";
        }

        static ToolOutcome Waited(ToolContext ctx, double seconds, string said, int timeout)
        {
            if (said.Length > 0) ctx.Ui.ToolOutput(ctx.Call, said);
            DateTime end = DateTime.UtcNow.AddSeconds(Math.Min(seconds, timeout));
            while (!ctx.Ct.IsCancelled)
            {
                double left = (end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0) break;
                Thread.Sleep((int)Math.Max(1, Math.Min(100, left)));
            }
            bool stopped = ctx.Ct.IsCancelled, timedOut = !stopped && seconds > timeout;
            string status = stopped ? "stopped by the user" : timedOut ? "timed out after " + timeout + " s" : "exit code 0";
            string text = "(" + status + ")\n" + (said.Length > 0 ? said : "(no output)") + (timedOut ? "\nThe command was stopped. For long-running processes use background=true." : "");
            ToolOutcome o = ToolOutcome.Ok(text, status);
            o.Failed = stopped || timedOut;
            o.Detail = said;
            return o;
        }
        public override string Name { get { return "run_command"; } }
        public override string Description { get { return "Run a command on the user's Windows PC (PowerShell, or cmd.exe with shell \"cmd\") and return its output and exit code. For servers or anything long-running set background=true and check it with command_status."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> shell = P("string", "");
                shell["enum"] = Json.A("powershell", "cmd");
                Dictionary<string, object> o = Obj("command", P("string", ""), true,
                           "description", P("string", "A few plain words saying what it does, shown to the user when Mingent asks, like \"Install the project's packages\""), false,
                           "about", P("string", "Only when it downloads, installs, deletes, publishes, starts other programs or changes settings: " + ToolContext.AboutHow), false,
                           "cwd", P("string", "Default: the workspace"), false,
                           "shell", shell, false,
                           "timeout_seconds", P("integer", "Default 120, max 1800"), false,
                           "background", P("boolean", ""), false);
                if (Sandboxed)
                {
                    Dictionary<string, object> props = (Dictionary<string, object>)o["properties"];
                    props["outside_sandbox"] = P("boolean", "Run it without the sandbox. Only for a command that needs to change files outside the workspace, change other programs or settings, or use the user's saved sign-ins, usually after it failed in the sandbox. Mingent asks the user first.");
                }
                return o;
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            string says = CommandWords.Explain(S(a, "description"), S(a, "command") ?? "");
            if (says.EndsWith("shown below", StringComparison.Ordinal)) return "Run a command";
            return says.Length > 90 ? says.Substring(0, 89).TrimEnd() + "\u2026" : says;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a) { return Run(ctx, a, null); }

        public ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a, CodeRun code)
        {
            string cmd = S(a, "command");
            if (string.IsNullOrEmpty(cmd) || cmd.Trim().Length == 0) return ToolOutcome.Fail("command is required");
            if (cmd.Length > 20000) return ToolOutcome.Fail("the command is too long; write a script file and run that");
            string bad = CommandSafety.Invisible(cmd);
            if (bad != null) return ToolOutcome.Fail("refused: " + bad + ". Use plain characters only.");
            if (Net.Offline && CommandSafety.NeedsInternet(cmd)) return ToolOutcome.Fail("Not run: this command needs the internet. " + Net.OfflineMessage);
            string shell = (S(a, "shell") ?? "powershell").ToLowerInvariant().Contains("cmd") ? "cmd" : "powershell";
            bool bg = B(a, "background", false);
            int timeout = Math.Max(5, Math.Min(1800, I(a, "timeout_seconds", 120)));
            string cwd = ctx.Workspace, err = null;
            string cwdArg = S(a, "cwd");
            if (!string.IsNullOrEmpty(cwdArg))
            {
                cwd = AgentPaths.Resolve(cwdArg, ctx.Workspace, out err);
                if (cwd == null) return ToolOutcome.Fail("invalid cwd: " + err);
            }
            else if (ctx.Cfg.WorkspaceIsDefault) { string we = ctx.EnsureWorkspace(); if (we != null) return ToolOutcome.Fail(we); }
            if (!Directory.Exists(cwd)) return ToolOutcome.Fail("folder not found: " + cwd + "." + PathHelp.Describe(PathHelp.Similar(cwd, ctx.Workspace, ctx.Ct, true), ctx.Workspace));
            string docTool = code != null || ctx.Session.DocToolNudged ? null : CommandHelp.DocumentTool(cmd);
            if (docTool != null)
            {
                ctx.Session.DocToolNudged = true;
                return ToolOutcome.Fail("Not run. " + CommandHelp.BuiltInDocuments + " If the user asked for " + docTool + ", or wants something the built-in output can't do (custom fonts, colors or an exact layout), run the command again.");
            }
            string original = cmd, ranAs = null;
            if (code == null && shell == "powershell" && Shell.PowerShellName != "PowerShell 7" && System.IO.Path.DirectorySeparatorChar == '\\')
            {
                string tr = CommandHelp.TranslateChain(cmd);
                if (tr != null) { cmd = tr; ranAs = tr; }
            }
            string category;
            string danger = CommandSafety.Danger(cmd, ctx.Workspace, cwd, out category);
            if (code != null) { danger = code.Danger; category = code.Category; }
            string sshRemote = null;
            bool sshPlain;
            string sshHost = danger == null && code == null ? TerminalRules.SshTarget(cmd, out sshRemote, out sshPlain) : null;
            string secretCat = "";
            string secret = sshHost != null && sshRemote != null ? CommandSafety.ServerDanger(sshRemote, out secretCat) : null;
            if (secret != null)
            {
                danger = secret + " on " + sshHost;
                category = secretCat;
            }
            else if (sshHost != null && sshRemote != null && !TerminalRules.ReadOnly(sshRemote))
            {
                danger = "runs a command on " + sshHost + " that may change things there";
                category = PermissionCategory.Remote;
            }
            double waitFor = 0;
            string said = "";
            bool plainWait = !bg && danger == null && code == null && CommandSafety.PlainWait(original, shell, out waitFor, out said);
            string window = ctx.Session.IsHelper && code == null ? CommandSafety.WindowReason(cmd, ctx.Workspace, cwd) : null;
            if (window != null)
            {
                bool browser = ctx.Cfg.BrowserAllowed && ctx.Browser != null;
                ToolOutcome w = ToolOutcome.Fail("Not run: this command " + window + ". A helper can't see or use other programs' windows, so Mingent doesn't open them for helpers. " +
                    (browser ? "Open web pages and local .html files with the browser tool instead." : "Judge web pages by reading their code, or start a server with background=true and check it with web_fetch."));
                w.Summary = "Not run: helpers don't open other programs";
                return w;
            }
            if (CommandSafety.BlindInput(code != null ? code.Source : cmd))
            {
                if (ctx.Session.IsHelper)
                {
                    ToolOutcome w = ToolOutcome.Fail("Not run: this " + (code != null ? "program " : "command ") + "types keys or clicks into whatever window is in front, which may be the one the user is working in. Set values and press buttons on the program's own window with UI Automation patterns (ValuePattern.SetValue, InvokePattern.Invoke) instead, or judge it by its code.");
                    w.Summary = "Not run: it would type into the window in front";
                    return w;
                }
                if (danger == null) { danger = CommandSafety.BlindWhy; category = ""; }
            }
            PermissionState ps = ctx.Session.Perms;
            PermissionAsk ask = null;
            bool terminal = code == null && !ctx.Session.IsHelper && TerminalRules.OpensTerminal(cmd);
            bool askOut = Sandboxed && danger == null && (B(a, "outside_sandbox", false) || terminal);
            if (danger != null)
            {
                ask = new PermissionAsk();
                ask.High = true;
                ask.Reason = (code != null ? "This program " : "This command ") + danger + ".";
                ask.AllowRemember = false;
                if (category == PermissionCategory.Never) ask.Never = true;
                else ctx.Guard(ask, category ?? "");
            }
            else if (askOut)
            {
                ask = new PermissionAsk();
                ask.High = true;
                ask.Category = "";
                ask.Reason = terminal ? "It opens a terminal window, and Mingent can't sandbox what gets typed into it." : "The agent asked to run it without the sandbox, so it can change files outside the work folder, other programs and settings.";
                if (ps.WebGuard && ps.Tainted) ask.Reason += " " + ps.HasRead + " (" + ps.TaintSource + "), so make sure " + ps.Planter + " didn't slip in this request.";
            }
            else if (!ps.Auto)
            {
                ask = new PermissionAsk();
                ask.Reason = "";
            }
            else if (ps.WebGuard && ps.Tainted && !plainWait && !(code != null && code.Plain) && (bg || !CommandSafety.OnlyReads(original, shell, cwd, ctx.Workspace)))
            {
                ask = new PermissionAsk();
                ask.Reason = ps.HasRead + " (" + ps.TaintSource + "), so " + (code != null ? "programs" : "commands") + " need your OK in case " + ps.Planter + " tried to slip in instructions.";
            }
            else if (Sandboxed && !plainWait && !ps.Full && Sandbox.Unprotected != null)
            {
                ask = new PermissionAsk();
                ask.Reason = Sandbox.Unprotected + ". Commands need your OK.";
            }
            bool quietlyAllowed = danger != null && ask != null && !ps.Full && ps.Auto && !ask.Never && ps.AutoAllows(ask.Category);
            bool low = Sandboxed && !askOut && (danger == null || quietlyAllowed);
            string where = "Runs in " + cwd + (shell == "cmd" ? " with cmd.exe" : " with " + Shell.PowerShellName) + (!Sandboxed ? "" : low ? ", in the sandbox" : ", outside the sandbox");
            if (ask != null)
            {
                ask.Kind = "command";
                ask.Title = askOut ? (bg ? "Start a background command outside the sandbox" : "Run a command outside the sandbox") : bg ? "Start a background command" : "Run a command";
                ask.Summary = CommandWords.Explain(S(a, "description"), original);
                ask.Detail = cmd;
                ask.Where = where;
                ask.Key = danger != null ? "" : (askOut ? "sbx:" : "cmd:") + shell + ":" + cmd.Trim();
                if (code != null)
                {
                    ask.Title = askOut ? code.Title + " outside the sandbox" : code.Title;
                    ask.Summary = string.IsNullOrEmpty(S(a, "description")) ? code.What : S(a, "description");
                    ask.Detail = code.Source;
                    ask.Where = "Runs in " + cwd + (!Sandboxed ? "" : low ? ", in the sandbox" : ", outside the sandbox");
                    ask.Key = danger != null ? "" : (askOut ? "sbx:" : "") + code.Key;
                    if (danger == null) ask.AllowKey = (askOut ? "sbx:" : "") + (ps.WebGuard && ps.Tainted ? code.Key : code.Network ? "code:net" : "code:plain");
                }
                ToolOutcome first = ctx.Unexplained(ask, S(a, "about"), danger, code != null ? code.Key : original);
                if (first != null) return first;
                if (!ctx.Approve(ask))
                {
                    ToolOutcome d = ToolOutcome.Fail(code != null ? "The user chose not to run this program. Do not run it another way; continue without it or ask the user." : "The user chose not to run this command. Do not run it another way; continue without it or ask the user.");
                    d.Denied = true;
                    d.Summary = "Not run";
                    return d;
                }
            }
            if (plainWait) return Waited(ctx, waitFor, said, timeout);
            bool launch = danger != null && category == PermissionCategory.Launch;
            if (terminal) AppControl.BeforeTerminal();
            string sandboxNote = null;
            if (low)
            {
                if (Sandbox.Pending(ctx.Workspace)) ctx.Ui.ToolOutput(ctx.Call, "Setting up the sandbox for this folder. This happens once and can take a while in a big folder.");
                sandboxNote = Sandbox.Prepare(ctx.Workspace, ctx.Ct, delegate (int n) { ctx.Ui.ToolOutput(ctx.Call, "Setting up the sandbox for this folder: " + n.ToString("N0", CultureInfo.InvariantCulture) + " files and folders so far. This happens once."); });
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("stopped by the user");
            }
            Dictionary<string, string> env = ctx.Session.IsHelper ? HelperEnv : null;
            string gitWatch = low ? Sandbox.GitWatch(ctx.Workspace, cwd) : null;
            DateTime launchAt = DateTime.UtcNow;
            bool lowFailed;
            ShellJob j = Shell.Start(cmd, shell, cwd, bg, env, low, out err, out lowFailed);
            if (j == null && lowFailed)
            {
                PermissionAsk fb = new PermissionAsk();
                fb.Kind = "command";
                fb.High = true;
                fb.Category = "";
                fb.Title = code != null ? code.Title + " outside the sandbox" : bg ? "Start a background command outside the sandbox" : "Run a command outside the sandbox";
                fb.Reason = "Mingent couldn't start the sandbox: " + err + ".";
                fb.Summary = code != null ? (string.IsNullOrEmpty(S(a, "description")) ? code.What : S(a, "description")) : CommandWords.Explain(S(a, "description"), original);
                fb.Detail = code != null ? code.Source : cmd;
                fb.Where = "Runs in " + cwd + (shell == "cmd" ? " with cmd.exe" : " with " + Shell.PowerShellName) + ", outside the sandbox";
                fb.Key = code != null ? "sbx:" + code.Key : "sbx:" + shell + ":" + cmd.Trim();
                if (!ctx.Approve(fb))
                {
                    ToolOutcome d = ToolOutcome.Fail("Not run: Mingent couldn't start the sandbox (" + err + "), and the user chose not to run the command outside it. Do not run it another way; continue without it or ask the user.");
                    d.Denied = true;
                    d.Summary = "Not run";
                    return d;
                }
                launchAt = DateTime.UtcNow;
                j = Shell.Start(cmd, shell, cwd, bg, env, false, out err, out lowFailed);
            }
            if (j == null) return ToolOutcome.Fail(err);
            if (j.Sandboxed) { j.SandboxNote = sandboxNote; j.GitWatch = gitWatch; }
            if (terminal) AppControl.WatchTerminals(launchAt, DateTime.UtcNow.AddSeconds(20));
            if (launch && bg) AppControl.LaunchWindow(launchAt, launchAt.AddSeconds(30));
            bool network = code != null ? code.Network : CommandSafety.LooksNetwork(cmd);
            string prefix = ranAs != null ? "(" + Shell.PowerShellName + " has no && or ||, so this ran as: " + ranAs + ")\n" : "";
            if (bg)
            {
                Early(ctx, j, 4);
                string first = j.Text(0);
                j.Read = j.Length;
                j.Owner = ctx.Session;
                if (j.Exited)
                {
                    j.Told = true;
                    string h0 = CommandHelp.Hint(original, first, j.ExitCode, false, shell);
                    string sh0 = SandboxHint(j, first);
                    if (sh0 != null) h0 = h0 != null ? h0 + "\n" + sh0 : sh0;
                    string ga0 = GitAlarm(ctx, j);
                    if (ga0 != null) h0 = h0 != null ? h0 + "\n" + ga0 : ga0;
                    string bh;
                    string bk = BlockCheck.FromCommand(original, first, out bh);
                    ToolOutcome win = null;
                    string runs = code == null && j.ExitCode == 0 ? ProgramTool.Opened(ctx, original, launchAt, out win) : null;
                    ToolOutcome fo = ToolOutcome.Ok(prefix + (runs != null && first.Trim().Length == 0 ? runs : "The command finished right away (exit code " + j.ExitCode + "):\n" + Shell.ForModel(first, bk == "bot" ? 1200 : 12000, j) + (runs != null ? "\n" + runs : "")) + (h0 != null ? "\n" + h0 : ""), runs != null ? "Started" : "Exited " + j.ExitCode);
                    fo.Untrusted = network;
                    fo.Failed = j.ExitCode != 0 || bk != null;
                    fo.Block = bk;
                    fo.Host = bh;
                    Beside(fo, win);
                    return fo;
                }
                ctx.Ui.ToolOutput(ctx.Call, Shell.Tail(Shell.StripAnsi(first), 4000));
                string url = CommandHelp.DetectUrl(first);
                ToolOutcome bo = ToolOutcome.Ok(prefix + "Started in the background as command " + j.Id + ". Output so far:\n" + Shell.ForModel(first, 6000) +
                    (url != null ? "\nIt is serving " + url + (ctx.Cfg.BrowserAllowed ? " - open it in the browser to test it." : ".") : "") +
                    "\nUse command_status with id " + j.Id + " to read more output or stop it.", "Running in background (id " + j.Id + ")");
                bo.Untrusted = network;
                return bo;
            }
            Action stop = delegate { Shell.Kill(j, "stopped"); };
            ctx.Ct.Register(stop);
            bool waitingForInput = false, moved = false, spoken = false, own = a.ContainsKey("timeout_seconds") && a["timeout_seconds"] != null;
            try
            {
                DateTime start = DateTime.UtcNow, lastChange = DateTime.UtcNow;
                long shown = 0;
                while (!j.Exited)
                {
                    Thread.Sleep(120);
                    if (ctx.Ct.IsCancelled) { Shell.Kill(j, "stopped by the user"); break; }
                    if (code == null && !ctx.Session.IsHelper && (DateTime.UtcNow - start).TotalSeconds > 4 && ctx.Session.MessageWaiting) { moved = spoken = true; break; }
                    if ((DateTime.UtcNow - start).TotalSeconds > timeout)
                    {
                        if (code == null && !own && !ctx.Session.IsHelper) { moved = true; break; }
                        Shell.Kill(j, "timed out after " + timeout + " s");
                        break;
                    }
                    long len = j.Length;
                    if (len != shown) { shown = len; lastChange = DateTime.UtcNow; ctx.Ui.ToolOutput(ctx.Call, Shell.Tail(Shell.StripAnsi(j.Text(Math.Max(0, len - 8000))), 4000)); }
                    else if ((DateTime.UtcNow - lastChange).TotalSeconds > 20 && len > 0 && CommandHelp.WaitingForInput(j.Text(Math.Max(0, len - 600))))
                    {
                        waitingForInput = true;
                        Shell.Kill(j, "stopped because it was waiting for keyboard input");
                        break;
                    }
                }
                DateTime wait = DateTime.UtcNow.AddSeconds(3);
                while (!moved && !j.Exited && DateTime.UtcNow < wait) Thread.Sleep(50);
            }
            finally { ctx.Ct.Unregister(stop); }
            if (moved)
            {
                j.Background = j.Moved = true;
                j.Owner = ctx.Session;
                if (ctx.RunCt != null) ctx.RunCt.Register(stop);
                string far = j.Text(0);
                j.Read = j.Length;
                ctx.Ui.ToolOutput(ctx.Call, Shell.Tail(Shell.StripAnsi(far), 4000));
                ToolOutcome mo = ToolOutcome.Ok(prefix + (spoken ? "(still running; the user sent a message, so it goes on in the background as command " : "(still running after " + timeout + " s, so it goes on in the background as command ") + j.Id + ")\n" + (far.Trim().Length > 0 ? Shell.ForModel(far, 8000, j) : "(no output yet)") +
                    "\nMingent tells you when it ends. Do something else meanwhile, or use command_status with id " + j.Id + " to wait for it or stop it.", "Goes on in the background (id " + j.Id + ")");
                mo.Untrusted = network;
                return mo;
            }
            if (launch) AppControl.LaunchWindow(launchAt, DateTime.UtcNow.AddSeconds(15));
            string output = j.Text(0);
            ctx.Ui.ToolOutput(ctx.Call, Shell.Tail(Shell.StripAnsi(output), 4000));
            string status = j.Ending.Length > 0 ? j.Ending : "exit code " + j.ExitCode;
            string blockHost;
            string block = null;
            blockHost = null;
            if (code == null) block = BlockCheck.FromCommand(original, output, out blockHost);
            StringBuilder sb = new StringBuilder(prefix);
            sb.Append("(").Append(status).Append(")\n");
            if (block == "bot" && output.Length > 2000) sb.Append(Shell.ForModel(output, 1200)).Append("\n(the rest of the output was the bot-protection page's HTML, so it was left out)");
            else sb.Append(output.Trim().Length > 0 ? Shell.ForModel(output, 16000, j) : "(no output)");
            if (j.Dropped > 0) sb.Append("\n(output was very long; ").Append(j.Dropped.ToString("N0", CultureInfo.InvariantCulture)).Append(" bytes were not captured)");
            bool timedOut = j.Ending.StartsWith("timed out");
            if (waitingForInput) sb.Append("\nThe command was waiting for someone to type an answer, which is not possible here. Use a non-interactive option (for example -y, --yes, --force or /quiet) or pass the answer in the command.");
            string hint = code != null ? null : CommandHelp.Hint(original, output, j.ExitCode, timedOut, shell);
            if (hint != null) sb.Append('\n').Append(hint);
            else if (timedOut) sb.Append("\nThe command was stopped. For long-running processes use background=true.");
            ToolOutcome shown1 = null;
            string opened = code == null && j.ExitCode == 0 && !timedOut && !waitingForInput ? ProgramTool.Opened(ctx, original, launchAt, out shown1) : null;
            if (opened != null) sb.Append('\n').Append(opened);
            string boxed = timedOut || waitingForInput ? null : SandboxHint(j, output);
            if (boxed != null) sb.Append('\n').Append(boxed);
            string alarm = GitAlarm(ctx, j);
            if (alarm != null) sb.Append('\n').Append(alarm);
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), block == "bot" ? "Blocked by bot protection (" + status + ")" : status);
            o.Error = false;
            o.Failed = j.ExitCode != 0 || timedOut || waitingForInput || j.Ending.Length > 0 || block != null;
            o.Block = block;
            o.Host = blockHost;
            o.Untrusted = network;
            o.Detail = Shell.Tail(Shell.StripAnsi(output), 12000);
            Beside(o, shown1);
            return o;
        }

        static void Beside(ToolOutcome o, ToolOutcome window)
        {
            if (window == null) return;
            o.Images = window.Images;
            o.App = window.App;
            o.Seen = window.Seen;
            foreach (string n in (window.Note ?? "").Split('\n')) if (n.Trim().Length > 0) o.AddNote(n);
        }

        static readonly Regex Up = new Regex(@"\b(?:listening|serving|server (?:is )?(?:running|started|ready)|started (?:server|on)|ready (?:in|on|for)|running (?:on|at)|now available|compiled successfully|watching for|press ctrl)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static void Early(ToolContext ctx, ShellJob j, double seconds)
        {
            DateTime from = DateTime.UtcNow, still = from;
            long was = 0;
            while ((DateTime.UtcNow - from).TotalSeconds < seconds && !j.Exited && !ctx.Ct.IsCancelled)
            {
                Thread.Sleep(50);
                long now = j.Length;
                if (now != was) { was = now; still = DateTime.UtcNow; continue; }
                double calm = (DateTime.UtcNow - still).TotalSeconds;
                if (now == 0 || calm < 0.4) continue;
                string t = Shell.StripAnsi(j.Text(Math.Max(0, now - 4000)));
                if (CommandHelp.DetectUrl(t) != null || Up.IsMatch(t) || calm > 1.6) return;
            }
        }
    }

    class CommandStatusTool : AgentTool
    {
        public override string Name { get { return "command_status"; } }
        public override string Description { get { return "Read new output from a background command started with run_command, wait for it, search its output or stop it."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("id", P("integer", ""), true,
                           "wait_seconds", P("integer", "0-60, comes back as soon as it has ended or gone quiet after new output (default 2)"), false,
                           "find", P("string", "Only lines with this text (or regex), from the whole output of any command"), false,
                           "stop", P("boolean", ""), false);
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            bool stop = B(a, "stop", false);
            ShellJob j = Shell.Find(I(a, "id", -1));
            string c = j == null ? "" : (j.Command ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (c.Length == 0) return (stop ? "Stop command " : "Check command ") + S(a, "id");
            return (stop ? "Stop \u201C" : "Check on \u201C") + (c.Length > 40 ? c.Substring(0, 40) + "\u2026" : c) + "\u201D";
        }

        static ToolOutcome Lines(ShellJob j, string find)
        {
            Regex rx;
            try { rx = new Regex(find, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)); }
            catch (ArgumentException) { rx = new Regex(Regex.Escape(find), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
            string[] l = Shell.StripAnsi(j.Text(0)).Split('\n');
            StringBuilder sb = new StringBuilder();
            int hits = 0;
            for (int i = 0; i < l.Length; i++)
            {
                bool on;
                try { on = rx.IsMatch(l[i]); } catch (RegexMatchTimeoutException) { on = false; }
                if (!on || ++hits > 80) continue;
                sb.Append(i + 1).Append(": ").Append(l[i].Length > 300 ? l[i].Substring(0, 300) + "..." : l[i]).Append('\n');
            }
            ToolOutcome o = ToolOutcome.Ok(hits == 0 ? "No line of the " + l.Length + " lines of command " + j.Id + " has \"" + find + "\"." : hits + (hits == 1 ? " line" : " lines") + " of " + l.Length + (hits > 80 ? " (first 80 shown)" : "") + ":\n" + sb, hits + " lines");
            o.Untrusted = CommandSafety.LooksNetwork(j.Command);
            return o;
        }

        static void Until(ToolContext ctx, ShellJob j, int seconds)
        {
            DateTime from = DateTime.UtcNow, still = from;
            long start = j.Length, was = start;
            bool said = false;
            while ((DateTime.UtcNow - from).TotalSeconds < seconds && !j.Exited && !ctx.Ct.IsCancelled && !ctx.Session.MessageWaiting)
            {
                Thread.Sleep(60);
                long now = j.Length;
                if (now != was) { was = now; still = DateTime.UtcNow; said = true; continue; }
                if (said && (DateTime.UtcNow - still).TotalSeconds > (seconds > 5 ? 3 : 0.4)) return;
            }
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            ShellJob j = Shell.Find(I(a, "id", -1));
            if (j == null) return ToolOutcome.Fail("there is no background command with that id");
            if (B(a, "stop", false))
            {
                Shell.Kill(j, "stopped");
                Thread.Sleep(300);
                string rest = j.Text(j.Read);
                j.Read = j.Length;
                return ToolOutcome.Ok("Stopped command " + j.Id + ". Last output:\n" + Shell.ForModel(rest, 6000), "Stopped");
            }
            string find = S(a, "find");
            if (!string.IsNullOrEmpty(find)) return Lines(j, find);
            int wait = Math.Max(0, Math.Min(60, I(a, "wait_seconds", 2)));
            Until(ctx, j, wait);
            string text = j.Text(j.Read);
            j.Read = j.Length;
            if (j.Exited) j.Told = true;
            string state = j.Exited ? "finished (" + (j.Ending.Length > 0 ? j.Ending : "exit code " + j.ExitCode) + ")" : "still running";
            ctx.Ui.ToolOutput(ctx.Call, Shell.Tail(Shell.StripAnsi(text), 4000));
            StringBuilder sb = new StringBuilder("Command " + j.Id + " is " + state + ". New output:\n" + (text.Trim().Length > 0 ? Shell.ForModel(text, 12000, j) : "(none)"));
            if (!j.Exited)
            {
                string url = CommandHelp.DetectUrl(j.Text(Math.Max(0, j.Length - 20000)));
                if (url != null) sb.Append("\nIt is serving ").Append(url).Append('.');
            }
            else
            {
                string tail = j.Text(Math.Max(0, j.Length - 20000));
                string hint = CommandHelp.Hint(j.Command, tail, j.ExitCode, false, j.Shell);
                if (hint != null && j.ExitCode != 0) sb.Append('\n').Append(hint);
                string boxed = j.Ending.Length > 0 ? null : RunCommandTool.SandboxHint(j, tail);
                if (boxed != null) sb.Append('\n').Append(boxed);
                string alarm = RunCommandTool.GitAlarm(ctx, j);
                if (alarm != null) sb.Append('\n').Append(alarm);
            }
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), state);
            o.Untrusted = CommandSafety.LooksNetwork(j.Command);
            o.Failed = j.Exited && j.ExitCode != 0;
            return o;
        }
    }

    static class WebAccess
    {
        public static string Allow(ToolContext ctx, string what) { return Allow(ctx, what, false); }

        public static string Allow(ToolContext ctx, string what, bool local)
        {
            if (!local && !ctx.Cfg.WebAllowed) return "Web access is switched off in the assistant settings, so only addresses on this PC or the local network open. Continue without the web.";
            if (ctx.Session.Perms.Auto) return null;
            PermissionAsk a = new PermissionAsk();
            a.Kind = "web";
            a.Title = local ? "Open a local address" : "Use the internet";
            a.Detail = what;
            a.Key = "web";
            a.Reason = local ? "The address is on this PC or your local network; nothing goes to the internet." : "Only the search words or page address leave your PC.";
            return ctx.Approve(a) ? null : "The user did not allow web access. Continue without it.";
        }

        static readonly Regex SecretShape = new Regex(
            @"\b(gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,}|(AKIA|ASIA)[0-9A-Z]{16}|sk-[A-Za-z0-9_-]{20,}|xox[abposr]-[A-Za-z0-9-]{10,}|AIza[0-9A-Za-z_-]{35}|hf_[A-Za-z0-9]{30,}|glpat-[A-Za-z0-9_-]{20,}|npm_[A-Za-z0-9]{36})|eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.|-----BEGIN[ A-Z]*PRIVATE KEY", RegexOptions.CultureInvariant);

        static string Decoded(string text)
        {
            string t = text ?? "";
            try { t = Uri.UnescapeDataString(t.Replace('+', ' ')); } catch { }
            return t;
        }

        static PermissionAsk KeyAsk(string title, string detail, string where)
        {
            PermissionAsk a = new PermissionAsk();
            a.Kind = "web";
            a.High = true;
            a.Never = true;
            a.AllowRemember = false;
            a.Title = "Send one of your API keys to a website";
            string shown = SecretWatch.Mask(Decoded(detail));
            a.Detail = shown.Length > 600 ? shown.Substring(0, 600) + "..." : shown;
            a.Where = where ?? "";
            a.Reason = "This contains one of your API keys from Mingent's settings. Sending it to a website gives that site your key.";
            return a;
        }

        static PermissionAsk ReadAsk(PermissionState ps, string title, string detail, string where)
        {
            PermissionAsk a = new PermissionAsk();
            a.Kind = "web";
            a.High = true;
            a.AllowRemember = false;
            a.Title = title;
            string shown = ps.Hide(Decoded(detail));
            a.Detail = shown.Length > 600 ? shown.Substring(0, 600) + "..." : shown;
            a.Where = where ?? "";
            a.Reason = "This contains a password, key or token the agent read on this PC in this chat. Sending it gives that website the secret.";
            return a;
        }

        public static string ExfilText(ToolContext ctx, string text, string title, string where)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string plain = Decoded(text);
            if (SecretWatch.Leaks(text) || SecretWatch.Leaks(plain))
                return ctx.Approve(KeyAsk(title, text, where)) ? null : "The user did not allow sending this text.";
            PermissionState ps = ctx.Session.Perms;
            if ((ps.Holds(text) || ps.Holds(plain)) && !(where != null && where.IndexOf(':') > 0 && BrowserPane.ThisPc(where)))
                return ctx.Approve(ReadAsk(ps, "Send a password the agent read to a website", text, where)) ? null : "The user did not allow sending this text.";
            if (!ps.WebGuard || !ps.Tainted) return null;
            bool heavy = text.Length > 300 || Regex.IsMatch(text, "[A-Za-z0-9+/_=%-]{48,}") || SecretShape.IsMatch(plain);
            if (!heavy) return null;
            PermissionAsk a = new PermissionAsk();
            a.Kind = "web";
            a.High = true;
            a.AllowRemember = false;
            a.Title = title;
            a.Detail = text.Length > 600 ? text.Substring(0, 600) + "..." : text;
            a.Where = where;
            a.Reason = ps.HasRead + ". Long text, or text that looks like a password or key, sent to a website could carry your data out.";
            return ctx.Approve(a) ? null : "The user did not allow sending this text.";
        }

        public static string ExfilCheck(ToolContext ctx, string url)
        {
            Uri u;
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out u)) return null;
            string plain = Decoded(url);
            if (SecretWatch.Leaks(url) || SecretWatch.Leaks(plain))
                return ctx.Approve(KeyAsk("Open an address that contains your API key", url, null)) ? null : "The user did not allow opening this address.";
            PermissionState ps = ctx.Session.Perms;
            if ((ps.Holds(url) || ps.Holds(plain)) && !BrowserPane.ThisPc(url))
                return ctx.Approve(ReadAsk(ps, "Open an address that contains a password the agent read", url, null)) ? null : "The user did not allow opening this address.";
            if (!ps.WebGuard || !ps.Tainted) return null;
            bool longLabel = false;
            foreach (string label in u.Host.Split('.')) if (label.Length >= 32) longLabel = true;
            bool heavy = (u.Query + u.Fragment).Length > 200 || u.AbsolutePath.Length > 200 || Regex.IsMatch(url, "[A-Za-z0-9+/_=%-]{100,}") ||
                         SecretShape.IsMatch(plain) || longLabel || u.Host.Length > 80;
            if (!heavy) return null;
            PermissionAsk a = new PermissionAsk();
            a.Kind = "web";
            a.High = true;
            a.AllowRemember = false;
            a.Title = "Open an address that carries a lot of data";
            a.Detail = url.Length > 600 ? url.Substring(0, 600) + "..." : url;
            a.Reason = ps.HasRead + ". A long address, or one holding something like a password or key, could send your data to a website.";
            return ctx.Approve(a) ? null : "The user did not allow opening this address.";
        }
    }

    static class SecretWatch
    {
        static readonly object gate = new object();
        static string[] secrets = new string[0];

        public static void Set(params string[] values)
        {
            List<string> l = new List<string>();
            foreach (string v in values)
                if (!string.IsNullOrEmpty(v) && v.Trim().Length >= 8) l.Add(v.Trim());
            lock (gate) secrets = l.ToArray();
        }

        public static bool Leaks(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string[] cur;
            lock (gate) cur = secrets;
            foreach (string k in cur)
                if (text.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        public static string Mask(string text)
        {
            string t = text ?? "";
            string[] cur;
            lock (gate) cur = secrets;
            foreach (string k in cur)
                t = t.Replace(k, k.Substring(0, Math.Min(4, k.Length)) + "\u2026");
            return t;
        }
    }

    partial class WebSearchTool : AgentTool
    {
        readonly bool inBrowser;
        public WebSearchTool() : this(false) { }
        public WebSearchTool(bool inBrowser) { this.inBrowser = inBrowser; }
        public override string Name { get { return "web_search"; } }

        static Web.CheckAnswer GoogleCheck(ToolContext ctx, string page)
        {
            AgentSession s = ctx.Session;
            string html, final;
            if (ctx.Cfg.TryCaptchas && s != null && !s.GoogleHanded)
            {
                s.GoogleHanded = true;
                if (ctx.Browser.CurrentUrl != page) ctx.Browser.OpenSearch(page, ctx.Ct, out html, out final);
                return Web.CheckAnswer.Agent;
            }
            if (ctx.Ui == null) return Web.CheckAnswer.Skipped;
            IBrowserBridge br = ctx.Browser;
            BrowserPane pane = br as BrowserPane;
            bool open = pane != null && pane.Showing;
            string before = br.CurrentUrl ?? "";
            CancelToken ct = ctx.Ct;
            if (before != page) br.OpenSearch(page, ct, out html, out final);
            UserQuestion uq = new UserQuestion();
            uq.Patience = 45000;
            uq.Wait = true;
            uq.FreeText = false;
            uq.Host = "www.google.com";
            uq.Title = "Solve Google's CAPTCHA to search with Google";
            uq.Detail = "It's in the browser pane. Once you're through, the search carries on with Google by itself. Skip it and the agent searches with Bing instead.";
            uq.Options.Add("Done");
            uq.Options.Add("Skip Google");
            uq.DoneWhen = delegate { return (br.CurrentUrl ?? "").IndexOf("/sorry/", StringComparison.OrdinalIgnoreCase) < 0 && br.CheckCleared(ct); };
            br.ShowToUser();
            ctx.Ui.Phase("Waiting for you to solve Google's CAPTCHA");
            UserAnswer a = ctx.Ui.AskUser(uq, ct);
            if (a == null || a.Cancelled || ct.IsCancelled) return Web.CheckAnswer.Stopped;
            if (a.Choice < 0 && !a.Auto) return Web.CheckAnswer.Wrote;
            if (before != page) WatchVideoTool.Back(ctx, pane, open, before, true);
            if (a.Choice == 1) return Web.CheckAnswer.Skipped;
            ctx.Ui.Phase("");
            return Web.CheckAnswer.Cleared;
        }

        static ToolOutcome HandCheck(ToolContext ctx, string lead)
        {
            string text;
            string err = ctx.Browser.Read(ctx.Ct, out text);
            StringBuilder sb = new StringBuilder(lead);
            sb.Append(" CAPTCHA mode is on, so try to get through it yourself. Once you're through, Google shows the results there: read them with browser_read.");
            if (err == null && !string.IsNullOrEmpty(text)) sb.Append("\n\n").Append(text);
            string note = ctx.Browser.PageNote;
            if (!string.IsNullOrEmpty(note)) sb.Append("\n\n").Append(note);
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), "Google asks for a CAPTCHA");
            o.Untrusted = true;
            o.Snapshot = err == null && text != null && text.IndexOf("\nURL: ", StringComparison.Ordinal) >= 0;
            BrowserTool.LookAfterCaptcha(ctx, o, true);
            return o;
        }
    }

    partial class WebFetchTool : AgentTool
    {
        readonly bool browserFallback;
        public WebFetchTool() : this(false) { }
        public WebFetchTool(bool browserFallback) { this.browserFallback = browserFallback; }
        public override string Name { get { return "web_fetch"; } }
        public override string Description
        {
            get
            {
                return "Read web pages (http or https): the text without menus and ads, with headings, tables, code and the facts in the page's own data (price, opening hours, dates). Also PDF, Word, Excel and PowerPoint files on the web, and YouTube videos (description and transcript). " +
                       "Give find whenever you look for something particular: you get the passages about it from the whole page instead of everything. " +
                       (browserFallback ? "Pages behind a sign-in or a bot check need the browser." : "Pages behind a sign-in or a bot check don't open.");
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("url", P("string", "The address, or up to 6 separated by spaces, which open at the same time"), true,
                           "find", P("string", "What you want to know from it, as words or a question; name everything you need at once"), false,
                           "part", P("integer", "The next part of a long page (from 2)"), false,
                           "links", P("boolean", "Keep the addresses of the links inside running text too"), false);
            }
        }

        const int PageChars = 24000;
        static readonly Dictionary<string, KeyValuePair<DateTime, string>> recent = new Dictionary<string, KeyValuePair<DateTime, string>>(StringComparer.Ordinal);

        static string Remembered(string key)
        {
            lock (recent)
            {
                KeyValuePair<DateTime, string> hit;
                if (recent.TryGetValue(key, out hit) && (DateTime.UtcNow - hit.Key).TotalMinutes < 15) return hit.Value;
            }
            return null;
        }

        static void Remember(string key, string text)
        {
            lock (recent)
            {
                if (recent.Count > 12)
                {
                    string oldest = null;
                    DateTime when = DateTime.MaxValue;
                    foreach (KeyValuePair<string, KeyValuePair<DateTime, string>> kv in recent) if (kv.Value.Key < when) { when = kv.Value.Key; oldest = kv.Key; }
                    if (oldest != null) recent.Remove(oldest);
                }
                recent[key] = new KeyValuePair<DateTime, string>(DateTime.UtcNow, text);
            }
        }

        public static List<string> Pages(string text, int size)
        {
            List<string> parts = new List<string>();
            string t = text ?? "";
            int at = 0;
            while (at < t.Length)
            {
                int len = Math.Min(size, t.Length - at);
                if (at + len < t.Length)
                {
                    int nl = t.LastIndexOf('\n', at + len - 1, len);
                    if (nl > at + size / 2) len = nl - at + 1;
                    int line = t.LastIndexOf('\n', at + len - 2, len / 3);
                    if (nl > at + size / 2 && line > 0 && t[line + 1] == '#') len = line - at + 1;
                }
                parts.Add(t.Substring(at, len));
                at += len;
            }
            if (parts.Count == 0) parts.Add("");
            return parts;
        }

        static string PartText(List<string> parts, int part, string head, out string note)
        {
            note = null;
            int n = Math.Max(1, Math.Min(part, parts.Count));
            StringBuilder sb = new StringBuilder(head ?? "");
            if (parts.Count > 1) sb.Append("(part ").Append(n).Append(" of ").Append(parts.Count).Append(")\n");
            sb.Append(parts[n - 1].TrimEnd()).Append('\n');
            if (n < parts.Count) sb.Append("...(continues: call web_fetch with the same url and part=").Append(n + 1).Append(" for the next part)\n");
            if (part > parts.Count) note = "there are only " + parts.Count + " parts; this is the last one";
            return sb.ToString();
        }

        ToolOutcome Video(ToolContext ctx, string url, string id, int part)
        {
            string key = "yt:" + id;
            string cached = Remembered(key);
            YouTube.Video v = null;
            string transcript = null, source = null, problem = null, err;
            if (cached != null)
            {
                int cut = cached.IndexOf("\u0001", StringComparison.Ordinal);
                List<string> cachedParts = YouTube.Split(cut >= 0 ? cached.Substring(cut + 1) : "");
                string head0 = cut >= 0 ? cached.Substring(0, cut) : cached;
                string note0;
                string text0 = cachedParts.Count == 0 ? head0 : PartText(cachedParts, part, head0, out note0);
                ToolOutcome c = ToolOutcome.Ok(text0, "Read the YouTube video" + (cachedParts.Count > 1 ? " (part " + Math.Min(part, cachedParts.Count) + " of " + cachedParts.Count + ")" : ""));
                c.Untrusted = true;
                return c;
            }
            v = YouTube.Info(id, ctx.Ct, out err);
            if (v != null && v.Tracks.Count > 0)
            {
                YouTube.Track t = YouTube.Pick(v.Tracks);
                string cerr;
                if (!YouTube.NeedsToken(t)) transcript = YouTube.Captions(t, ctx.Ct, out cerr);
                if (transcript != null) source = TrackName(t);
            }
            if (transcript == null && !ctx.Ct.IsCancelled && (v == null || v.Tracks.Count > 0 || v.Status != "OK"))
            {
                string aerr;
                YouTube.Video app = YouTube.AppPlayer(id, v != null ? v.ApiKey : null, ctx.Ct, out aerr);
                if (app != null && app.Tracks.Count > 0)
                {
                    YouTube.Track t = YouTube.Pick(app.Tracks);
                    string cerr;
                    transcript = YouTube.Captions(t, ctx.Ct, out cerr);
                    if (transcript != null) source = TrackName(t);
                }
                if (v == null && app != null && app.Title.Length > 0) { v = app; err = null; }
                else if (v != null && app != null && v.Tracks.Count == 0 && app.Tracks.Count == 0 && app.Status == "OK" && v.Status != "OK") v.Status = "OK";
            }
            if (transcript == null && v != null && v.Status.Length > 0 && v.Status != "OK" && v.Tracks.Count == 0)
                problem = "YouTube says: " + (v.Reason.Length > 0 ? v.Reason : v.Status.ToLowerInvariant().Replace('_', ' ')) + ".";
            else if (transcript == null && v != null && v.Tracks.Count == 0 && problem == null) problem = "This video has no subtitles or transcript on YouTube.";
            bool tried = false;
            if (transcript == null && problem == null && ctx.Cfg.BrowserAllowed && ctx.Browser != null && ctx.Browser.Available && BrowserTool.LocalOnly(ctx, url) == null)
            {
                string gate = BrowserTool.SiteGate(ctx, url);
                if (gate == null)
                {
                    tried = true;
                    object res;
                    string berr = ctx.Browser.YouTubeTranscript(url, ctx.Ct, out res);
                    List<KeyValuePair<int, string>> segs = berr == null ? YouTube.Segments(res) : new List<KeyValuePair<int, string>>();
                    if (segs.Count > 0) { transcript = YouTube.Paragraphs(segs); source = "from YouTube's transcript panel"; }
                    else if (berr != null) problem = "The transcript could not be read in the built-in browser (" + berr + ").";
                    else if ((Json.Str(res, "note") ?? "") == "consent") problem = "YouTube is showing its cookie choice page in the built-in browser. Choose an option there (Reject all keeps the most private), then try again.";
                    else problem = "The built-in browser opened the video, but YouTube did not show a transcript for it.";
                }
                else problem = gate;
            }
            if (v == null && transcript == null)
            {
                ToolOutcome f = ToolOutcome.Fail("Could not read the YouTube video: " + (err ?? "no answer") + "." + (problem != null ? " " + problem : "") +
                                                 (ctx.Cfg.BrowserAllowed && !tried && BrowserTool.LocalOnly(ctx, url) == null ? " Open it in the browser instead." : ""));
                f.Untrusted = true;
                return f;
            }
            string head = v != null ? YouTube.Header(v) : "YouTube video: https://www.youtube.com/watch?v=" + id + "\n";
            if (transcript == null)
            {
                string text = head + "\nTranscript: not available. " + (problem ?? "YouTube did not hand out the subtitles to a plain download.") +
                              (tried || !ctx.Cfg.BrowserAllowed || BrowserTool.LocalOnly(ctx, url) != null ? "" : " Open the video in the browser, open \"...more\" under it, click \"Show transcript\" and read the panel.") + "\n";
                ToolOutcome o = ToolOutcome.Ok(text, "Read the YouTube video (no transcript)");
                o.Untrusted = true;
                return o;
            }
            string fullHead = head + "\nTranscript (" + source + "):\n";
            Remember(key, fullHead + "\u0001" + transcript);
            List<string> parts = YouTube.Split(transcript);
            string note;
            string body = PartText(parts, part, fullHead, out note);
            ToolOutcome ok = ToolOutcome.Ok(body, "Read the YouTube video" + (parts.Count > 1 ? " (part " + Math.Min(part, parts.Count) + " of " + parts.Count + ")" : ""));
            ok.Untrusted = true;
            return ok;
        }
        public static string Said(string id)
        {
            string kept = id == null ? null : Remembered("yt:" + id);
            int cut = kept == null ? -1 : kept.IndexOf('\u0001');
            return cut < 0 ? null : kept.Substring(cut + 1);
        }

        static string TrackName(YouTube.Track t)
        {
            return (t.Name.Length > 0 ? t.Name : t.Lang) + (t.Auto && t.Name.IndexOf("auto", StringComparison.OrdinalIgnoreCase) < 0 ? ", auto-generated" : "");
        }

        public override string Label(Dictionary<string, object> a)
        {
            List<string> l = Urls(a);
            string what = (S(a, "find") ?? "").Trim();
            List<string> from = new List<string>();
            foreach (string u in l) if (!from.Contains(ShortHost(u))) from.Add(ShortHost(u));
            return "Read " + (l.Count == 0 ? "a page" : l.Count == 1 ? Host(l[0]) : from.Count == 1 ? l.Count + " pages of " + from[0] : l.Count + " pages (" + from[0] + ", " + from[1] + (from.Count > 2 ? "..." : "") + ")") + (what.Length > 0 ? " for \u201C" + (what.Length > 50 ? what.Substring(0, 50) + "\u2026" : what) + "\u201D" : "");
        }
        public override bool Untrusted { get { return true; } }

        public static string Host(string url)
        {
            Uri u;
            if (Uri.TryCreate(url ?? "", UriKind.Absolute, out u) && u.IsFile) return Path.GetFileName(u.LocalPath.TrimEnd('\\', '/'));
            return u != null ? u.Host + (u.AbsolutePath.Length > 1 ? (u.AbsolutePath.Length > 30 ? u.AbsolutePath.Substring(0, 30) + "\u2026" : u.AbsolutePath) : "") : (url ?? "");
        }

        public static string NormalizeUrl(string url)
        {
            string u = (url ?? "").Trim();
            if (!u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                u.Length > 0 && u.IndexOf("://", StringComparison.Ordinal) < 0 && u.IndexOf('.') > 0) u = "https://" + u;
            return Net.Ascii(u);
        }

    }

    partial class WebFetchTool
    {
        static string DocKind(string text)
        {
            int nl = text.IndexOf('\n');
            if (nl < 0) return null;
            string line = text.Substring(nl + 1);
            foreach (string k in new string[] { "PDF", "Word document", "Excel workbook", "PowerPoint presentation", "OpenDocument text", "OpenDocument spreadsheet", "OpenDocument presentation", "RTF document", "EPUB book" })
                if (line.StartsWith(k, StringComparison.Ordinal)) return k;
            return null;
        }

        static string Article(string kind) { return "AEIOU".IndexOf(kind[0]) >= 0 || kind.StartsWith("RTF", StringComparison.Ordinal) ? "an " : "a "; }
    }

    class WebResult
    {
        public string Body, Error, Block, Document, Final, Said;
        public string Type = "", Title = "";
        public int Status;
        public bool Offline;
        public readonly Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    static class BlockCheck
    {
        static readonly Regex Strong = new Regex(
            @"<title[^>]*>\s*(just a moment|attention required|access denied|please wait|one more step|security check|ddos-guard|are you a robot|verify you are (a )?human|human verification|checking your browser|you have been blocked|pardon our interruption|request rejected|bot verification)[^<]{0,80}</title>" +
            @"|cf-chl|cf_chl_opt|/cdn-cgi/challenge-platform|cf-browser-verification|challenges\.cloudflare\.com|cf-error-details" +
            @"|checking (if the site connection is secure|your browser before accessing)|enable javascript and cookies to continue|sorry, you have been blocked" +
            @"|verify (that )?you are (a )?human|are you a robot|pardon our interruption|_incapsula_resource|request unsuccessful\. incapsula|captcha-delivery\.com|px-captcha|ddos-guard",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Weak = new Regex(@"captcha|turnstile|bot detection|unusual traffic|automated (requests|queries|access)|blocked", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Url = new Regex(@"https?://[^\s'""<>|;`)\]]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Http403 = new Regex(@"\(403\) Forbidden|403 \(Forbidden\)|status code does not indicate success: 403|HTTP/\d(\.\d)? 403|returned error: 403|error: 403\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Http429 = new Regex(@"\(429\) Too Many Requests|429 \(Too Many Requests\)|status code does not indicate success: 429|HTTP/\d(\.\d)? 429|returned error: 429|error: 429\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Http404 = new Regex(@"\(404\) Not Found|404 \(Not Found\)|status code does not indicate success: 404|HTTP/\d(\.\d)? 404|returned error: 404|error: 404\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Http503 = new Regex(@"\(503\) Server Unavailable|\(503\) Service Unavailable|503 \(Service Unavailable\)|status code does not indicate success: 503|HTTP/\d(\.\d)? 503|returned error: 503", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string HostOf(string url)
        {
            Uri u;
            int cut = (url ?? "").IndexOf('\u203A');
            if (cut > 0) { url = url.Substring(0, cut); if (url.IndexOf("://", StringComparison.Ordinal) < 0) url = "https://" + url; }
            if (!Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return null;
            string h = u.Host.ToLowerInvariant();
            return h.StartsWith("www.", StringComparison.Ordinal) ? h.Substring(4) : h;
        }

        public static string FirstUrl(string text)
        {
            Match m = Url.Match(text ?? "");
            return m.Success ? m.Value : null;
        }

        static string Head(string body) { body = body ?? ""; return body.Length > 30000 ? body.Substring(0, 30000) : body; }

        public static bool LooksLikeChallenge(string body) { return Strong.IsMatch(Head(body)); }

        static bool Protected(Dictionary<string, string> headers)
        {
            if (headers == null) return false;
            string v;
            if (headers.TryGetValue("Server", out v) && v != null)
            {
                string l = v.ToLowerInvariant();
                if (l.Contains("cloudflare") || l.Contains("ddos-guard") || l.Contains("akamaighost") || l.Contains("sucuri")) return true;
            }
            foreach (string k in new string[] { "cf-mitigated", "x-datadome", "x-dd-b", "x-sucuri-id", "x-iinfo" }) if (headers.ContainsKey(k)) return true;
            return false;
        }

        public static string Classify(int status, Dictionary<string, string> headers, string body)
        {
            string v;
            if (headers != null && headers.TryGetValue("cf-mitigated", out v) && (v ?? "").IndexOf("challenge", StringComparison.OrdinalIgnoreCase) >= 0) return "bot";
            string head = Head(body);
            bool strong = Strong.IsMatch(head);
            if (status == 401 || status == 403 || status == 429 || status == 503)
            {
                if (strong || (Protected(headers) && (status != 429 || Weak.IsMatch(head)))) return "bot";
                if (status == 429) return "limited";
                if (status == 403) return "refused";
                return null;
            }
            if (status == 404 || status == 410) return "notfound";
            if (status >= 200 && status < 300 && strong && Web.HtmlToText(head).Trim().Length < 2500) return "bot";
            return null;
        }

        public static string FromCommand(string command, string output, out string host)
        {
            host = null;
            if (!CommandSafety.LooksNetwork(command)) return null;
            string u = FirstUrl(command);
            host = u != null ? HostOf(u) : null;
            string o = output ?? "";
            string kind = null;
            if (Strong.IsMatch(Head(o))) kind = "bot";
            else if (Http403.IsMatch(o)) kind = Weak.IsMatch(o) ? "bot" : "refused";
            else if (Http429.IsMatch(o)) kind = "limited";
            else if (Http503.IsMatch(o) && Weak.IsMatch(o)) kind = "bot";
            else if (Http404.IsMatch(o)) kind = "notfound";
            if (kind == null) host = null;
            return kind;
        }
    }

    static class Web
    {
        const int MaxBytes = 4 * 1024 * 1024;
        public static string DuckBase = "https://html.duckduckgo.com/html/?q=";
        public static string BingBase = "https://www.bing.com/search?q=";
        public static string LiteBase = "https://lite.duckduckgo.com/lite/?q=";
        public static string GoogleBase = "https://www.google.com/search?hl=en&q=";
        public static DateTime GoogleRest = DateTime.MinValue, SecondRest = DateTime.MinValue, DuckRest = DateTime.MinValue;
        public delegate string LinkResolver(string url, string userAgent, CancelToken ct);
        public static LinkResolver GoogleLinks = Landing;
        static readonly Regex GoogleRefusal = new Regex(@"id=""captcha-form""|/sorry/index|unusual traffic from your computer|our systems have detected unusual traffic", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex GoogleConsent = new Regex(@"^https?://consent\.google\.|action=""https://consent\.google\.[a-z.]+/save""|Before you continue to Google", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex GoogleHost = new Regex(@"^(www\.)?google\.(com|[a-z]{2}|co\.[a-z]{2}|com\.[a-z]{2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex GoogleGate = new Regex(@"^((consent|accounts|ipv4|ipv6)\.google\.[a-z.]+|g\.co)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex GoogleInternal = new Regex(@"^/(search|url|goto|imgres|aclk|sorry|setprefs|preferences|advanced_search|webhp|gen_204|complete|async|xjs|httpservice)(/|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        const string Months = "Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec|January|February|March|April|June|July|August|September|October|November|December";
        static readonly Regex GoogleDate = new Regex(@"^((?:\d{1,2} (?:" + Months + @") \d{4})|(?:(?:" + Months + @") \d{1,2}, \d{4})|(?:\d+ (?:minutes?|mins?|hours?|days?|weeks?|months?|years?) ago))\s*[\u2014\u2013\u00B7:-]\s*", RegexOptions.CultureInvariant);
        static readonly Regex DuckRefusal = new Regex(@"anomaly-modal|anomaly\.js|bots use DuckDuckGo too|id=""challenge-form""|class=""anomaly", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex BingRefusal = new Regex(@"id=""b_captcha""|/challenge/verify|captcha\.(js|aspx)|verify you are (a )?human|unusual traffic|solve the challenge", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Search(string query, CancelToken ct, out int count) { string state; return Search(query, null, ct, out count, out state); }

        public static string Search(string query, CancelToken ct, out int count, out string state) { return Search(query, null, ct, out count, out state); }

        public class Hit
        {
            public string Title = "", Url = "", Date, Snippet = "", Site, From;
            public bool Closed { get { return IsGoogleLink(Url); } }
            public string Address { get { return Closed ? Short(this) : Url; } }
            public string Host { get { string s = Closed ? Site ?? "" : Url; return BlockCheck.HostOf(s) ?? (Closed ? Regex.Match(s, @"^[^\u203A\u00b7]*").Value.Trim().ToLowerInvariant() : ""); } }
        }

        static readonly Dictionary<string, Hit> shorts = new Dictionary<string, Hit>(StringComparer.OrdinalIgnoreCase);
        static readonly Queue<string> shortOrder = new Queue<string>();
        public static volatile bool Shortens;

        static string Short(Hit h)
        {
            string s = Plain(string.IsNullOrEmpty(h.Site) ? "google.com\u203A" + h.Title : h.Site);
            if (s.IndexOf('\u203A') < 0) s += "\u203A";
            lock (shorts)
            {
                string key = s;
                Hit was;
                for (int i = 2; shorts.TryGetValue(key, out was); i++) { if (was.Url == h.Url || was.Title == h.Title) { shorts[key] = h; return key; } key = s + "(" + i + ")"; }
                while (shortOrder.Count > 600) shorts.Remove(shortOrder.Dequeue());
                shorts[key] = new Hit { Title = h.Title, Url = h.Url, Site = h.Site, From = h.From, Snippet = h.Snippet };
                shortOrder.Enqueue(key);
                return key;
            }
        }

        public static bool IsShort(string url) { return url != null && url.IndexOf('\u203A') > 0; }
        public const string ShortNote = "addresses with \u203A are shortened by Google: give them to the browser's open as they are";
        public const string ShortGone = "that is only a shortened address from an earlier search and no longer known; search again";

        static string Plain(string s)
        {
            s = Regex.Replace((s ?? "").Trim(), @"^https?://(?:www\.)?|^www\.", "", RegexOptions.IgnoreCase);
            return Regex.Replace(Regex.Replace(s, @"\s*[\u203A>]\s*|\s+\u00b7\s+", "\u203A").Replace("...", "\u2026"), @"\s+", "-");
        }

        public static Hit Known(string url)
        {
            string s = Plain(url);
            Hit real;
            lock (shorts) return shorts.TryGetValue(s, out real) || shorts.TryGetValue(s.TrimEnd('\u203A') + "\u203A", out real) || shorts.TryGetValue(s.TrimEnd('\u203A'), out real) ? real : null;
        }

        public static string Guess(Hit h)
        {
            if (h.Site == null || !h.Site.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null;
            string[] p = Regex.Split(h.Site.Trim(), @"\s*\u203A\s*");
            string at = p[0].TrimEnd('/');
            for (int i = 1; i < p.Length; i++)
            {
                if (p[i].Length == 0 || Regex.IsMatch(p[i], @"[\s\u2026<>|]|\.\.\.")) return null;
                at += "/" + p[i];
            }
            return p.Length == 1 ? at + "/" : at;
        }

        public static bool Fits(Hit h, string title, string text)
        {
            HashSet<string> have = new HashSet<string>(Regex.Split(((title ?? "") + " " + (text == null ? "" : text.Substring(0, Math.Min(600, text.Length)))).ToLowerInvariant(), @"[^\p{L}\p{N}]+"));
            int all = 0, got = 0;
            foreach (string w in new HashSet<string>(Regex.Split(Regex.Replace(h.Title ?? "", @"\S*(?:\.{3}|\u2026)\s*$", "").ToLowerInvariant(), @"[^\p{L}\p{N}]+"))) if (w.Length > 1) { all++; if (have.Contains(w)) got++; }
            return all > 0 && got * 10 >= all * 7;
        }

        static string NoMore(string s) { return Regex.Replace(s, @"(?:\s*(?:\.{3}|\u2026))?\s*Read more$", "..."); }

        static string Bare(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+", ""); }

        public static void Addresses(List<Hit> hits, List<Hit> others)
        {
            foreach (Hit h in hits)
            {
                if (!h.Closed || string.IsNullOrEmpty(h.Site)) continue;
                string host = h.Host;
                string[] path = Regex.Split(h.Site, @"\s*\u203A\s*");
                HashSet<string> title = new HashSet<string>(Regex.Split((h.Title ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+"));
                title.Remove("");
                Hit best = null;
                double top = 0;
                foreach (Hit o in others)
                {
                    Uri u;
                    if (o.Host != host || o.Closed || !Uri.TryCreate(o.Url, UriKind.Absolute, out u)) continue;
                    HashSet<string> t = new HashSet<string>(Regex.Split((o.Title ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+"));
                    t.Remove("");
                    int same = 0, asked = 0, got = 0;
                    foreach (string w in title) if (t.Contains(w)) same++;
                    double s = same / (double)Math.Max(1, Math.Min(title.Count, t.Count));
                    string at;
                    try { at = Bare(Uri.UnescapeDataString(u.PathAndQuery)); } catch (Exception) { at = Bare(u.PathAndQuery); }
                    for (int k = 1; k < path.Length; k++)
                    {
                        string c = Bare(Regex.Replace(path[k], @"(?:\.{3}|\u2026)$", ""));
                        if (c.Length == 0) continue;
                        asked++;
                        if (at.IndexOf(c, StringComparison.Ordinal) >= 0) got++;
                    }
                    s += asked > 0 ? got / (double)asked : at.Length < 4 ? .6 : 0;
                    if (s > top) { top = s; best = o; }
                }
                if (best != null && top >= 1.05) h.Url = best.Url;
            }
        }

        const int MaxHits = 10;

        public static string Search(string query, string recent, CancelToken ct, out int count, out string state) { return Search(query, recent, ct, null, out count, out state); }

        public static string Search(string query, string recent, CancelToken ct, List<Hit> into, out int count, out string state)
        {
            count = 0;
            state = "ok";
            string df = recent == "day" ? "d" : recent == "week" ? "w" : recent == "month" ? "m" : recent == "year" ? "y" : null;
            bool duck = DateTime.UtcNow >= DuckRest;
            DateTime from = DateTime.UtcNow;
            WebResult d = duck ? Get(DuckBase + Uri.EscapeDataString(query) + "&kl=wt-wt" + (df != null ? "&df=" + df : ""), 6000, ct) : new WebResult { Error = "resting", Status = 503 };
            if (duck && d.Body == null && d.Status == 0 && (!d.Offline || (DateTime.UtcNow - from).TotalSeconds > 3)) { DuckRest = DateTime.UtcNow.AddMinutes(20); duck = false; }
            List<Hit> hits = new List<Hit>();
            bool refused = false, normal = false, offline = false, unrelated = false;
            string err = null;
            if (d.Body != null && d.Error == null)
            {
                bool off;
                hits = Related(query, ParseDuck(d.Body), out off);
                if (hits.Count == 0)
                {
                    if (off) unrelated = true;
                    else if (d.Block == "bot" || d.Status == 202 || DuckRefusal.IsMatch(d.Body)) refused = true;
                    else normal = true;
                }
            }
            else
            {
                err = d.Error;
                if (d.Status >= 400 || d.Block != null) refused = true;
                else if (d.Offline) offline = true;
            }
            if (hits.Count == 0 && duck)
            {
                WebResult l = Get(LiteBase + Uri.EscapeDataString(query) + "&kl=wt-wt" + (df != null ? "&df=" + df : ""), 6000, ct);
                if (l.Body != null && l.Error == null)
                {
                    bool off;
                    hits = Related(query, ParseLite(l.Body), out off);
                    if (hits.Count == 0)
                    {
                        if (off) unrelated = true;
                        else if (l.Block == "bot" || l.Status == 202 || DuckRefusal.IsMatch(l.Body)) refused = true;
                        else normal = true;
                    }
                }
                else
                {
                    if (err == null) err = l.Error;
                    if (l.Status >= 400 || l.Block != null) refused = true;
                }
            }
            if (hits.Count == 0)
            {
                bool bRefused, bNormal, bOffline, bUnrelated;
                hits = Bing(query, recent, ct, out bRefused, out bNormal, out bOffline, out bUnrelated);
                refused |= bRefused;
                normal |= bNormal;
                offline = offline && bOffline;
                unrelated |= bUnrelated;
            }
            count = hits.Count;
            if (into != null) into.AddRange(hits);
            string when = recent == null || recent.Length == 0 ? "" : " (from the past " + recent + ")";
            if (count > 0) return "Results for \"" + query + "\"" + when + ":\n" + Format(hits);
            if (normal)
            {
                state = "empty";
                return "No results for \"" + query + "\"" + when + "." + (when.Length > 0 ? " Try without recent, or with a longer period." : "");
            }
            if (unrelated)
            {
                state = "unrelated";
                return "No results for \"" + query + "\": the search engines answered with pages that have nothing to do with it, which they do when they take a search for a bot, so those were left out. Rewording it won't help.";
            }
            if (refused)
            {
                state = "refused";
                return "No results for \"" + query + "\": the search engines refused this automated search (they answered with a bot check or an error), so rewording it won't help.";
            }
            if (offline)
            {
                state = "offline";
                return "Could not reach the search engines" + (err != null ? " (" + err + ")" : "") + ". The internet connection may be down.";
            }
            state = "refused";
            return "No results for \"" + query + "\": the search engines did not return results" + (err != null ? " (" + err + ")" : "") + ".";
        }

        public delegate string PageOpener(string url, CancelToken ct, out string html, out string finalUrl);

        public enum CheckAnswer { Stopped, Cleared, Skipped, Wrote, Agent }

        public delegate CheckAnswer GoogleCheck(CancelToken ct);

        public static string BrowserSearch(IBrowserBridge br, string query, string recent, CancelToken ct, out int count, out string state)
        {
            return BrowserSearch(br.OpenSearch, null, query, recent, ct, out count, out state);
        }

        public static string BrowserSearch(PageOpener open, string query, string recent, CancelToken ct, out int count, out string state)
        {
            return BrowserSearch(open, null, query, recent, ct, out count, out state);
        }

        public static string BrowserSearch(PageOpener open, GoogleCheck check, string query, string recent, CancelToken ct, out int count, out string state) { return BrowserSearch(open, check, query, recent, ct, null, out count, out state); }

        public static string BrowserSearch(PageOpener open, GoogleCheck check, string query, string recent, CancelToken ct, List<Hit> into, out int count, out string state) { return BrowserSearch(open, check, query, recent, ct, into, null, out count, out state); }

        public static string BrowserSearch(PageOpener open, GoogleCheck check, string query, string recent, CancelToken ct, List<Hit> into, string only, out int count, out string state)
        {
            count = 0;
            state = "ok";
            string df = recent == "day" ? "d" : recent == "week" ? "w" : recent == "month" ? "m" : recent == "year" ? "y" : null;
            string when = recent == null || recent.Length == 0 ? "" : " (from the past " + recent + ")";
            bool refused = false, normal = false, unrelated = false, opened = false, asked = false;
            string err = null, note = "";
            List<string> engines = new List<string>();
            if (only == null && DateTime.UtcNow >= GoogleRest) engines.Add("Google");
            if (only == null || only == "Bing") engines.Add("Bing");
            if (only == null && DateTime.UtcNow >= DuckRest) engines.Add("DuckDuckGo");
            for (int k = 0; k < engines.Count; k++)
            {
                string engine = engines[k];
                if (ct != null && ct.IsCancelled) { state = "browser"; return "Stopped."; }
                bool google = engine == "Google", bing = engine == "Bing";
                string url = google ? GoogleBase + Uri.EscapeDataString(query) + GoogleFilter(recent)
                           : bing ? BingBase + Uri.EscapeDataString(NoSite(query)) + BingPlace(query) + BingFilter(recent)
                           : DuckBase + Uri.EscapeDataString(query) + "&kl=wt-wt" + (df != null ? "&df=" + df : "");
                string html, final;
                DateTime asked1 = DateTime.UtcNow;
                string e = open(url, ct, out html, out final);
                if (engine == "DuckDuckGo" && (e != null || (DateTime.UtcNow - asked1).TotalSeconds > 6)) DuckRest = DateTime.UtcNow.AddMinutes(20);
                if (e != null) { err = e; continue; }
                opened = true;
                string ua = null;
                List<Hit> raw = google ? ParseGoogle(html, final ?? url, out ua) : bing ? ParseBing(html) : ParseDuck(html);
                bool off;
                List<Hit> hits = Related(query, bing ? OnSite(query, raw) : raw, out off);
                if (google && hits.Count > 0)
                {
                    ResolveGoogle(hits, ua, ct);
                    hits = Distinct(hits);
                    foreach (Hit h in hits) h.From = final ?? url;
                }
                if (hits.Count > 0)
                {
                    count = hits.Count;
                    if (into != null) into.AddRange(hits);
                    return note + "Results for \"" + query + "\"" + when + " from " + engine + ":\n" + (into != null ? "" : Format(hits));
                }
                if (off) unrelated = true;
                else if (google && (GoogleConsent.IsMatch(final ?? "") || GoogleConsent.IsMatch(html ?? "")))
                {
                    GoogleRest = DateTime.UtcNow.AddMinutes(3);
                    note = "(Google first wants an answer about cookies, so this comes from another engine. To let Mingent search with Google, the user can open google.com in the browser pane once and answer that question; Mingent tries Google again a few minutes later.)\n";
                }
                else if (google ? GoogleRefusal.IsMatch(html ?? "") || (final ?? "").IndexOf("/sorry/", StringComparison.OrdinalIgnoreCase) >= 0
                                : bing ? BingRefusal.IsMatch(html ?? "") : DuckRefusal.IsMatch(html ?? ""))
                {
                    refused = true;
                    if (google && check != null && !asked)
                    {
                        asked = true;
                        CheckAnswer a = check(ct);
                        if (a == CheckAnswer.Stopped || (ct != null && ct.IsCancelled)) { state = "stopped"; return "Stopped."; }
                        if (a == CheckAnswer.Agent) { state = "captcha"; return "Google answered this search with a CAPTCHA instead of results. The check is open in the browser pane."; }
                        if (a == CheckAnswer.Cleared) { k--; continue; }
                        if (a == CheckAnswer.Skipped)
                        {
                            GoogleRest = DateTime.UtcNow.AddMinutes(30);
                            note = "(The user skipped Google's CAPTCHA, so this comes from another engine. Mingent tries Google again in 30 minutes.)\n";
                        }
                        else note = "(Google asked for a CAPTCHA, and the user wrote to you instead of solving it. Their message follows: do what it says. Meanwhile this comes from another engine.)\n";
                    }
                    else if (google) GoogleRest = DateTime.UtcNow.AddMinutes(30);
                }
                else normal = true;
            }
            if (!opened)
            {
                state = "browser";
                return "The built-in browser could not open the search" + (err != null ? " (" + err + ")" : "") + ".";
            }
            if (normal)
            {
                state = "empty";
                return note + "No results for \"" + query + "\"" + when + "." + (when.Length > 0 ? " Try without recent, or with a longer period." : "");
            }
            if (unrelated)
            {
                state = "unrelated";
                return note + "No results for \"" + query + "\": the search engines only showed pages that have nothing to do with it.";
            }
            state = "refused";
            return note + "No results for \"" + query + "\": the search engines answered with a bot check" + (refused ? "" : " or an error") + ". If the user wants to get through the check, open " + BingBase + Uri.EscapeDataString(query) + " with the browser tool so that they see it, ask them to answer it, then search again.";
        }

        static List<Hit> Distinct(List<Hit> hits)
        {
            List<Hit> keep = new List<Hit>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Hit h in hits) if (seen.Add(h.Url.TrimEnd('/'))) keep.Add(h);
            return keep;
        }

        static string GoogleFilter(string recent)
        {
            if (recent == "day") return "&tbs=qdr:d";
            if (recent == "week") return "&tbs=qdr:w";
            if (recent == "month") return "&tbs=qdr:m";
            if (recent == "year") return "&tbs=qdr:y";
            return "";
        }

        public static List<Hit> ParseGoogle(string html, string pageUrl, out string userAgent)
        {
            userAgent = null;
            List<Hit> hits = new List<Hit>();
            Match m = Regex.Match(html ?? "", "\\bdata-mg-hits=\"([^\"]*)\"");
            if (!m.Success) return hits;
            Dictionary<string, object> data = Json.TryParse(WebUtility.HtmlDecode(m.Groups[1].Value)) as Dictionary<string, object>;
            if (data == null) return hits;
            userAgent = Json.Str(data, "ua");
            List<object> list = Json.List(data, "hits");
            if (list == null) return hits;
            Uri page;
            if (!Uri.TryCreate(pageUrl ?? "", UriKind.Absolute, out page) || !GoogleHost.IsMatch(page.Host)) page = new Uri("https://www.google.com/");
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object o in list)
            {
                Dictionary<string, object> r = o as Dictionary<string, object>;
                if (r == null) continue;
                string url = GoogleUrl(Json.Str(r, "h"), page);
                if (url == null || !seen.Add(url.TrimEnd('/'))) continue;
                Hit h = new Hit();
                h.Url = url;
                h.Title = Regex.Replace(Json.Str(r, "t") ?? "", "\\s+", " ").Trim();
                h.Snippet = NoMore(Regex.Replace(Json.Str(r, "s") ?? "", "\\s+", " ").Trim());
                string site = (Json.Str(r, "c") ?? "").Trim();
                if (site.Length > 0) h.Site = site;
                Match dt = GoogleDate.Match(h.Snippet);
                if (dt.Success)
                {
                    h.Date = dt.Groups[1].Value;
                    h.Snippet = h.Snippet.Substring(dt.Length);
                }
                if (h.Title.Length == 0) continue;
                hits.Add(h);
                if (hits.Count >= MaxHits) break;
            }
            return hits;
        }

        static string GoogleUrl(string href, Uri page)
        {
            if (string.IsNullOrEmpty(href)) return null;
            Uri u;
            if (!Uri.TryCreate(page, href, out u) || (u.Scheme != "http" && u.Scheme != "https")) return null;
            if (GoogleGate.IsMatch(u.Host)) return null;
            if (!GoogleHost.IsMatch(u.Host)) return u.AbsoluteUri;
            string path = u.AbsolutePath;
            if (path == "/url")
            {
                string q = Param(u, "q") ?? Param(u, "url");
                if (q == null) return null;
                string real = Outside(q);
                if (real != null) return real;
                return q.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? null : u.AbsoluteUri;
            }
            if (path == "/goto") return Param(u, "url") != null ? u.AbsoluteUri : null;
            return GoogleInternal.IsMatch(path) ? null : u.AbsoluteUri;
        }

        static string Outside(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return null;
            if (GoogleGate.IsMatch(u.Host)) return null;
            if (GoogleHost.IsMatch(u.Host) && GoogleInternal.IsMatch(u.AbsolutePath)) return null;
            if (u.AbsolutePath.IndexOf("/sorry/", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            return u.AbsoluteUri;
        }

        static string Param(Uri u, string name)
        {
            foreach (string part in u.Query.TrimStart('?').Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0 || part.Substring(0, eq) != name) continue;
                string v;
                try { v = Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' ')); } catch { return null; }
                return v.Length > 0 ? v : null;
            }
            return null;
        }

        public static bool OnGoogle(string url)
        {
            Uri u;
            return Uri.TryCreate(url ?? "", UriKind.Absolute, out u) && GoogleHost.IsMatch(u.Host) && (GoogleInternal.IsMatch(u.AbsolutePath) || IsGoogleLink(url) || u.AbsolutePath.IndexOf("/sorry/", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static bool IsGoogleLink(string url)
        {
            Uri u;
            return Uri.TryCreate(url ?? "", UriKind.Absolute, out u) && GoogleHost.IsMatch(u.Host) && (u.AbsolutePath == "/goto" || u.AbsolutePath == "/url");
        }

        static void ResolveGoogle(List<Hit> hits, string userAgent, CancelToken ct)
        {
            List<Hit> todo = hits.FindAll(delegate (Hit h) { return IsGoogleLink(h.Url); });
            if (todo.Count == 0 || Shortens) return;
            string[] found = new string[todo.Count];
            object gate = new object();
            int next = 0;
            CancelToken own = new CancelToken();
            Action stop = delegate { own.Cancel(); };
            if (ct != null) ct.Register(stop);
            List<Thread> workers = new List<Thread>();
            for (int w = 0; w < Math.Min(4, todo.Count); w++)
            {
                Thread t = new Thread(delegate ()
                {
                    while (true)
                    {
                        int i;
                        string link;
                        lock (gate)
                        {
                            if (next >= todo.Count || own.IsCancelled) return;
                            i = next++;
                            link = todo[i].Url;
                        }
                        string real = null;
                        try { real = GoogleLinks(link, userAgent, own); } catch { }
                        lock (gate) found[i] = real;
                    }
                });
                t.IsBackground = true;
                t.Name = "Mingent link resolver";
                t.Start();
                workers.Add(t);
            }
            DateTime until = DateTime.UtcNow.AddSeconds(8);
            foreach (Thread t in workers) t.Join(Math.Max(0, (int)(until - DateTime.UtcNow).TotalMilliseconds));
            own.Cancel();
            if (ct != null) ct.Unregister(stop);
            lock (gate)
                for (int i = 0; i < todo.Count; i++)
                {
                    string real = Outside(found[i]);
                    if (real != null) todo[i].Url = real;
                }
            Shortens = todo.TrueForAll(delegate (Hit h) { return h.Closed; });
        }

        static string Landing(string url, string userAgent, CancelToken ct)
        {
            HttpWebRequest req;
            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers["Cookie"] = "SOCS=CAI";
            if (!string.IsNullOrEmpty(userAgent)) headers["User-Agent"] = userAgent;
            try { req = Http.Create(url, "GET", 6000, headers); }
            catch { return null; }
            req.AllowAutoRedirect = false;
            HttpWebRequest captured = req;
            Action abort = delegate { try { captured.Abort(); } catch { } };
            if (ct != null) ct.Register(abort);
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse()) return LandingOf(resp);
            }
            catch (WebException wex)
            {
                HttpWebResponse r = wex.Response as HttpWebResponse;
                if (r != null) using (r) return LandingOf(r);
            }
            catch { }
            finally { if (ct != null) ct.Unregister(abort); }
            return null;
        }

        static string LandingOf(HttpWebResponse resp)
        {
            int st = (int)resp.StatusCode;
            Uri at = resp.ResponseUri;
            if (st >= 300 && st < 400) return Destination(resp.Headers["Location"], at);
            if (st != 200) return null;
            string body;
            using (Stream s = resp.GetResponseStream()) body = Http.ReadText(s, 256 * 1024, resp.CharacterSet);
            return Destination(LandingInPage(body), at);
        }

        public static string LandingInPage(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;
            try { return Landing(body); }
            catch (RegexMatchTimeoutException) { return null; }
        }

        static string Landing(string body)
        {
            DateTime until = DateTime.UtcNow + PageTime;
            Match m = Regex.Match(body, "<meta[^>]+http-equiv=[\"']?refresh[^>]+content=\"[^\"]*?url=\\s*'?([^\"'>\\s]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Scan(until));
            if (!m.Success) m = Regex.Match(body, "<meta[^>]+http-equiv=[\"']?refresh[^>]+content='[^']*?url=\\s*\"?([^\"'>\\s]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Scan(until));
            if (m.Success) return Outside(WebUtility.HtmlDecode(m.Groups[1].Value));
            if (body.IndexOf("Redirect Notice", StringComparison.OrdinalIgnoreCase) < 0 && body.IndexOf("trying to send you to", StringComparison.OrdinalIgnoreCase) < 0) return null;
            foreach (Match a in Regex.Matches(body, "<a\\b[^>]*\\bhref=\"(https?://[^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Scan(until)))
            {
                if (DateTime.UtcNow > until) return null;
                string href = WebUtility.HtmlDecode(a.Groups[1].Value);
                Uri u;
                if (Uri.TryCreate(href, UriKind.Absolute, out u) && !GoogleHost.IsMatch(u.Host) && !GoogleGate.IsMatch(u.Host) && !u.Host.EndsWith(".google.com", StringComparison.OrdinalIgnoreCase)) return Outside(href);
            }
            return null;
        }

        static string Destination(string location, Uri at)
        {
            if (string.IsNullOrEmpty(location)) return null;
            Uri u;
            if (!Uri.TryCreate(at, location.Trim(), out u) || (u.Scheme != "http" && u.Scheme != "https")) return null;
            if (GoogleHost.IsMatch(u.Host) && u.AbsolutePath == "/url") return Outside(Param(u, "q") ?? Param(u, "url"));
            return Outside(u.AbsoluteUri);
        }

        static string BingFilter(string recent)
        {
            if (recent == "day") return "&filters=" + Uri.EscapeDataString("ex1:\"ez1\"");
            if (recent == "week") return "&filters=" + Uri.EscapeDataString("ex1:\"ez2\"");
            if (recent == "month") return "&filters=" + Uri.EscapeDataString("ex1:\"ez3\"");
            if (recent == "year")
            {
                int today = (int)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays;
                return "&filters=" + Uri.EscapeDataString("ex1:\"ez5_" + (today - 365).ToString(CultureInfo.InvariantCulture) + "_" + today.ToString(CultureInfo.InvariantCulture) + "\"");
            }
            return "";
        }

        public static string Format(List<Hit> hits)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < hits.Count; i++)
            {
                Hit h = hits[i];
                sb.Append(i + 1).Append(". ").Append(h.Title.Length > 0 ? h.Title : h.Address).Append('\n').Append("   ").Append(h.Address).Append('\n');
                string snip = h.Snippet;
                if (snip.Length > 300) snip = snip.Substring(0, 300) + "...";
                if (h.Date != null || snip.Length > 0) sb.Append("   ").Append(h.Date != null ? h.Date + (snip.Length > 0 ? " - " : "") : "").Append(snip).Append('\n');
            }
            if (hits.Exists(delegate (Hit h) { return h.Closed; })) sb.Append('(').Append(char.ToUpperInvariant(ShortNote[0])).Append(ShortNote.Substring(1)).Append(".)\n");
            return sb.ToString();
        }

        static readonly Regex DuckBlock = new Regex("<div[^>]*\\bclass=\"([^\"]*\\bresult\\b[^\"]*)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex DuckLink = new Regex("<a\\b([^>]*\\bclass=\"[^\"]*\\bresult__a\\b[^\"]*\"[^>]*)>(.*?)</a>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex DuckSnippet = new Regex("\\bclass=\"[^\"]*\\bresult__snippet\\b[^\"]*\"[^>]*>(.*?)</(?:a|div|td|span)>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Href = new Regex("\\bhref=\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex IsoDate = new Regex("\\b(\\d{4}-\\d{2}-\\d{2})T\\d{2}:\\d{2}:\\d{2}", RegexOptions.CultureInvariant);

        public static List<Hit> ParseDuck(string html)
        {
            List<Hit> hits = new List<Hit>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MatchCollection starts = DuckBlock.Matches(html ?? "");
            for (int i = 0; i < starts.Count && hits.Count < MaxHits; i++)
            {
                string cls = starts[i].Groups[1].Value;
                if (cls.IndexOf("result--ad", StringComparison.OrdinalIgnoreCase) >= 0 || cls.IndexOf("result--more", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                int from = starts[i].Index, to = i + 1 < starts.Count ? starts[i + 1].Index : Math.Min(html.Length, from + 30000);
                string block = html.Substring(from, to - from);
                Match a = DuckLink.Match(block);
                if (!a.Success) continue;
                Match href = Href.Match(a.Groups[1].Value);
                if (!href.Success) continue;
                string raw = WebUtility.HtmlDecode(href.Groups[1].Value);
                if (raw.IndexOf("duckduckgo.com/y.js", StringComparison.OrdinalIgnoreCase) >= 0 || raw.IndexOf("ad_provider=", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string url = RealUrl(raw);
                if (url == null || !seen.Add(url.TrimEnd('/'))) continue;
                Hit h = new Hit();
                h.Url = url;
                h.Title = Clean(a.Groups[2].Value);
                Match sn = DuckSnippet.Match(block);
                if (sn.Success) h.Snippet = Clean(sn.Groups[1].Value);
                Match dt = IsoDate.Match(block);
                if (dt.Success) h.Date = dt.Groups[1].Value;
                hits.Add(h);
            }
            return hits;
        }

        static readonly Regex LiteLink = new Regex("<a\\b([^>]*\\bclass=[\"'][^\"']*\\bresult-link\\b[^\"']*[\"'][^>]*)>(.*?)</a>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex LiteSnippet = new Regex("<td[^>]*\\bclass=[\"'][^\"']*\\bresult-snippet\\b[^\"']*[\"'][^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex AnyHref = new Regex("\\bhref=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static List<Hit> ParseLite(string html)
        {
            List<Hit> hits = new List<Hit>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string page = html ?? "";
            MatchCollection links = LiteLink.Matches(page);
            for (int i = 0; i < links.Count && hits.Count < MaxHits; i++)
            {
                Match a = links[i];
                int rowAt = page.LastIndexOf("<tr", a.Index, StringComparison.OrdinalIgnoreCase);
                if (rowAt >= 0 && page.Substring(rowAt, a.Index - rowAt).IndexOf("sponsored", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                Match href = AnyHref.Match(a.Groups[1].Value);
                if (!href.Success) continue;
                string raw = WebUtility.HtmlDecode(href.Groups[1].Value);
                if (raw.IndexOf("duckduckgo.com/y.js", StringComparison.OrdinalIgnoreCase) >= 0 || raw.IndexOf("ad_provider=", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string url = RealUrl(raw);
                if (url == null || !seen.Add(url.TrimEnd('/'))) continue;
                int from = a.Index + a.Length, to = i + 1 < links.Count ? links[i + 1].Index : Math.Min(page.Length, from + 20000);
                Hit h = new Hit();
                h.Url = url;
                h.Title = Clean(a.Groups[2].Value);
                Match sn = LiteSnippet.Match(page.Substring(from, to - from));
                if (sn.Success) h.Snippet = Clean(sn.Groups[1].Value);
                hits.Add(h);
            }
            return hits;
        }

        static List<Hit> Bing(string query, string recent, CancelToken ct, out bool refused, out bool normal, out bool offline, out bool unrelated)
        {
            refused = normal = offline = unrelated = false;
            WebResult b = Get(BingBase + Uri.EscapeDataString(NoSite(query)) + BingPlace(query) + BingFilter(recent), 15000, ct);
            if (b.Body == null || b.Error != null)
            {
                if (b.Status >= 400 || b.Block != null) refused = true;
                else offline = b.Offline;
                return new List<Hit>();
            }
            List<Hit> hits = Related(query, ParseBing(b.Body), out unrelated);
            if (hits.Count == 0 && !unrelated)
            {
                if (b.Block == "bot" || BingRefusal.IsMatch(b.Body)) refused = true;
                else normal = true;
            }
            return hits;
        }

        class Term
        {
            public string[] Forms;
            public bool Weak;
        }

        static readonly HashSet<string> Common = new HashSet<string>(StringComparer.Ordinal) {
            "the", "and", "for", "with", "from", "that", "this", "these", "those", "what", "which", "who", "whom", "whose", "when", "where", "why", "how",
            "are", "was", "were", "been", "being", "can", "could", "should", "would", "will", "shall", "may", "might", "must", "does", "did", "has", "have", "had",
            "not", "you", "your", "yours", "our", "ours", "their", "theirs", "its", "his", "her", "hers", "they", "them", "she", "him", "about", "into", "onto",
            "than", "then", "there", "here", "also", "just", "very", "much", "many", "some", "any", "all", "each", "every", "other", "such", "only", "own", "same",
            "too", "out", "off", "over", "under", "again", "once", "more", "most", "less", "least", "via", "per", "versus", "between", "after", "before", "during",
            "site", "www", "com", "org", "net", "http", "https", "html", "htm", "php",
            "der", "die", "das", "und", "oder", "mit", "von", "fur", "ist", "ein", "eine", "het", "een", "van", "voor", "met", "les", "des", "une", "pour", "avec",
            "dans", "sur", "los", "las", "del", "por", "para", "con", "una", "och", "att", "det", "som", "med", "tai", "kuin", "seka", "etta" };
        static readonly Regex SearchOperator = new Regex(@"\b(?:site|filetype|intitle|inurl|intext|ext|inanchor|lang):", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Word = new Regex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant);

        static string Normal(string s, NormalizationForm form)
        {
            try { return s.Normalize(form); }
            catch (ArgumentException)
            {
                StringBuilder sb = new StringBuilder(s.Length);
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) { sb.Append(c).Append(s[i + 1]); i++; }
                    else if (!char.IsSurrogate(c)) sb.Append(c);
                }
                try { return sb.ToString().Normalize(form); }
                catch (ArgumentException) { return sb.ToString(); }
            }
        }

        static string Fold(string s)
        {
            string d = Normal((s ?? "").ToLowerInvariant(), NormalizationForm.FormKD);
            StringBuilder sb = new StringBuilder(d.Length);
            foreach (char c in d) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return Normal(sb.ToString(), NormalizationForm.FormKC).ToLowerInvariant();
        }

        static bool Dense(string w)
        {
            foreach (char c in w)
                if ((c >= '\u3040' && c <= '\u30FF') || (c >= '\u3400' && c <= '\u9FFF') || (c >= '\uAC00' && c <= '\uD7AF') || (c >= '\u0E00' && c <= '\u0EFF') ||
                    (c >= '\u1000' && c <= '\u109F') || (c >= '\u1780' && c <= '\u17FF') || (c >= '\uF900' && c <= '\uFAFF')) return true;
            return false;
        }

        static List<Term> Terms(string query)
        {
            List<Term> terms = new List<Term>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Word.Matches(Fold(SearchOperator.Replace(query ?? "", " "))))
            {
                string w = m.Value;
                if (!seen.Add(w)) continue;
                Term t = new Term();
                if (Dense(w))
                {
                    List<string> grams = new List<string>();
                    if (w.Length == 1) grams.Add(w);
                    for (int i = 0; i + 1 < w.Length; i++) grams.Add(w.Substring(i, 2));
                    t.Forms = grams.ToArray();
                    terms.Add(t);
                    continue;
                }
                bool digit = false, letter = false;
                foreach (char c in w) { if (char.IsNumber(c)) digit = true; else letter = true; }
                if (w.Length < (digit ? 2 : 3) || Common.Contains(w)) continue;
                t.Forms = new string[] { w };
                t.Weak = !letter;
                terms.Add(t);
            }
            return terms;
        }

        static int Distance(string a, string b, int max)
        {
            if (Math.Abs(a.Length - b.Length) > max) return max + 1;
            int[,] d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int best = int.MaxValue;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int v = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) v = Math.Min(v, d[i - 2, j - 2] + 1);
                    d[i, j] = v;
                    if (v < best) best = v;
                }
                if (best > max) return max + 1;
            }
            return d[a.Length, b.Length];
        }

        static int Matched(Hit h, List<Term> terms, bool strongOnly)
        {
            string url = h.Url ?? "";
            try { url = Uri.UnescapeDataString(url); } catch { }
            string text = Fold(h.Title + " " + h.Snippet + " " + url);
            StringBuilder flat = new StringBuilder(text.Length);
            foreach (char c in text) if (char.IsLetter(c) || char.IsNumber(c)) flat.Append(c);
            string all = flat.ToString();
            List<string> words = null;
            int n = 0;
            foreach (Term t in terms)
            {
                if (t.Weak && strongOnly) continue;
                bool found = false;
                foreach (string f in t.Forms) if (all.IndexOf(f, StringComparison.Ordinal) >= 0) { found = true; break; }
                string w = t.Forms[0];
                if (!found && t.Forms.Length == 1 && w.Length >= 5 && !t.Weak)
                {
                    if (words == null) { words = new List<string>(); foreach (Match m in Word.Matches(text)) words.Add(m.Value); }
                    int max = w.Length >= 8 ? 2 : 1;
                    foreach (string x in words) if (Distance(w, x, max) <= max) { found = true; break; }
                }
                if (found) n++;
            }
            return n;
        }

        public static List<Hit> Related(string query, List<Hit> hits, out bool unrelated)
        {
            unrelated = false;
            List<Term> terms = Terms(query);
            if (terms.Count == 0 || hits == null || hits.Count == 0) return hits ?? new List<Hit>();
            int strong = 0;
            foreach (Term t in terms) if (!t.Weak) strong++;
            bool strongOnly = strong > 0;
            int[] score = new int[hits.Count];
            int some = 0;
            for (int i = 0; i < hits.Count; i++) { score[i] = Matched(hits[i], terms, strongOnly); if (score[i] > 0) some++; }
            if (some * 2 >= hits.Count) return hits;
            int need = Math.Min(3, Math.Max(1, ((strongOnly ? strong : terms.Count) + 1) / 2));
            List<Hit> keep = new List<Hit>();
            for (int i = 0; i < hits.Count; i++) if (score[i] >= need) keep.Add(hits[i]);
            unrelated = keep.Count == 0;
            return keep;
        }

        public static List<Hit> OnTopic(string query, List<Hit> hits)
        {
            List<Term> terms = Terms(query);
            int strong = terms.FindAll(delegate (Term t) { return !t.Weak; }).Count, all = strong > 0 ? strong : terms.Count;
            int need = Math.Min(3, Math.Max(1, (all + 1) / 2));
            return hits.FindAll(delegate (Hit h) { return terms.Count == 0 || Matched(h, terms, strong > 0) >= need; });
        }

        static readonly Regex Site = new Regex(@"(?<!\S)-?site:(?:https?://)?(?:www\.)?([\w.-]+)(\S*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string NoSite(string query)
        {
            if (query.IndexOf("site:", StringComparison.OrdinalIgnoreCase) < 0) return query;
            string q = Regex.Replace(Regex.Replace(Site.Replace(query, delegate(Match m) { return m.Value[0] == '-' ? " " : m.Groups[1].Value; }), @"\bOR\b", " "), @"\s+", " ").Trim();
            return q.Length > 0 ? q : query;
        }

        public static List<Hit> OnSite(string query, List<Hit> hits)
        {
            List<string> only = new List<string>();
            foreach (Match m in Site.Matches(query)) if (m.Value[0] != '-') only.Add(m.Groups[1].Value.TrimEnd('.').ToLowerInvariant());
            if (only.Count == 0 || hits == null) return hits;
            return hits.FindAll(delegate(Hit h)
            {
                Uri u;
                string host = Uri.TryCreate(h.Url, UriKind.Absolute, out u) ? u.Host.ToLowerInvariant() : "";
                return only.Exists(delegate(string s) { return host == s || host.EndsWith("." + s, StringComparison.Ordinal); });
            });
        }

        static string BingPlace(string query)
        {
            bool own = false;
            foreach (char c in query) if (c > 127 && char.IsLetter(c)) own = true;
            if (!own) return "&setlang=en";
            try
            {
                string land = RegionInfo.CurrentRegion.TwoLetterISORegionName, lang = CultureInfo.CurrentCulture.TwoLetterISOLanguageName;
                if (lang == "en" || lang == "iv")
                {
                    CultureInfo home = Array.Find(CultureInfo.GetCultures(CultureTypes.SpecificCultures), delegate (CultureInfo c) { return string.Equals(c.Name, land.ToLowerInvariant() + "-" + land, StringComparison.OrdinalIgnoreCase); });
                    if (home == null) return "&setlang=en";
                    lang = home.TwoLetterISOLanguageName;
                }
                return "&setlang=" + lang + "&cc=" + land;
            }
            catch (Exception) { return "&setlang=en"; }
        }

        public static List<Hit> ParseBing(string html)
        {
            List<Hit> hits = new List<Hit>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] blocks = Regex.Split(html ?? "", "<li\\b[^>]*\\bclass=\"[^\"]*\\bb_algo\\b[^\"]*\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            for (int i = 1; i < blocks.Length && hits.Count < MaxHits; i++)
            {
                string block = blocks[i];
                int end = block.IndexOf("</li>", StringComparison.OrdinalIgnoreCase);
                if (end > 0) block = block.Substring(0, end);
                Match a = Regex.Match(block, "<h2[^>]*>\\s*<a[^>]*href=\"([^\"]+)\"[^>]*>(.*?)</a>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!a.Success) continue;
                string url = BingUrl(WebUtility.HtmlDecode(a.Groups[1].Value));
                if (url == null || !seen.Add(url.TrimEnd('/'))) continue;
                Match p = Regex.Match(block, "<p(?=[\\s>])[^>]*>(.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                Hit h = new Hit();
                h.Url = url;
                h.Title = Clean(a.Groups[2].Value);
                h.Snippet = p.Success ? NoMore(Clean(p.Groups[1].Value)) : "";
                Match dt = Regex.Match(h.Snippet, "^((?:[A-Z][a-z]{2} \\d{1,2}, \\d{4})|(?:\\d{1,2} [A-Z][a-z]{2} \\d{4})|(?:\\d+ (?:hours?|days?|weeks?|months?) ago))\\s*[\\u00B7\\-:]\\s*", RegexOptions.CultureInvariant);
                if (dt.Success)
                {
                    h.Date = dt.Groups[1].Value;
                    h.Snippet = h.Snippet.Substring(dt.Length);
                }
                hits.Add(h);
            }
            return hits;
        }

        static string BingUrl(string href)
        {
            Match m = Regex.Match(href, "[?&]u=a1([^&]+)");
            if (m.Success)
            {
                try
                {
                    string b = m.Groups[1].Value.Replace('-', '+').Replace('_', '/');
                    b = b.PadRight(b.Length + (4 - b.Length % 4) % 4, '=');
                    href = Encoding.UTF8.GetString(Convert.FromBase64String(b));
                }
                catch { return null; }
            }
            Uri u;
            return Uri.TryCreate(href, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") && u.Host.IndexOf("bing.com", StringComparison.OrdinalIgnoreCase) < 0 ? u.AbsoluteUri : null;
        }

        static string RealUrl(string href)
        {
            if (href.StartsWith("//")) href = "https:" + href;
            Match m = Regex.Match(href, "[?&]uddg=([^&]+)");
            if (m.Success) href = Uri.UnescapeDataString(m.Groups[1].Value);
            Uri u;
            return Uri.TryCreate(href, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") ? u.AbsoluteUri : null;
        }

        static string Clean(string html) { return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", "")), "\\s+", " ").Trim(); }

        static string TitleOf(string body)
        {
            if (string.IsNullOrEmpty(body)) return "";
            Match tm = Regex.Match(body.Length > 60000 ? body.Substring(0, 60000) : body, "<title[^>]*>(.*?)</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!tm.Success) return "";
            string t = Clean(tm.Groups[1].Value);
            return t.Length > 100 ? t.Substring(0, 100) + "..." : t;
        }

        public static string Fetch(string url, CancelToken ct, out bool ok) { string block; int status; return Fetch(url, ct, out ok, out block, out status); }

        public static string Fetch(string url, CancelToken ct, out bool ok, out string block, out int status) { return Fetch(url, ct, false, out ok, out block, out status); }

        const int MaxPictureBytes = 20 * 1024 * 1024;

        public static ImageData Picture(string url, CancelToken ct, bool stayLocal, out string error)
        {
            error = null;
            string off = Net.Check(url);
            if (off != null) { error = off; return null; }
            Http.Init();
            HttpWebRequest req = null;
            Action abort = null;
            try
            {
                req = (HttpWebRequest)WebRequest.Create(Net.Ascii(url));
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0 Safari/537.36";
                req.Accept = "image/png,image/jpeg,image/gif,image/bmp,image/*;q=0.8";
                req.Timeout = req.ReadWriteTimeout = 25000;
                req.AllowAutoRedirect = !stayLocal;
                if (Net.IsLocal(url)) req.Proxy = null;
                HttpWebRequest captured = req;
                abort = delegate { try { captured.Abort(); } catch { } };
                if (ct != null) ct.Register(abort);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                {
                    string type = (resp.ContentType ?? "").ToLowerInvariant();
                    if (!type.StartsWith("image/", StringComparison.Ordinal)) { error = "it is not a picture (" + resp.ContentType + ")"; return null; }
                    MemoryStream ms = new MemoryStream();
                    byte[] buf = new byte[65536];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        ms.Write(buf, 0, n);
                        if (ms.Length > MaxPictureBytes) { error = "the picture is larger than 20 MB"; return null; }
                    }
                    ms.Position = 0;
                    try { using (Image img = Image.FromStream(ms)) return ImageTools.Encode(img, 1568); }
                    catch { error = "Mingent can't open this kind of picture (" + resp.ContentType + "). Open it in the browser and look at it there"; return null; }
                }
            }
            catch (WebException wex)
            {
                if (ct != null && ct.IsCancelled) { error = "stopped"; return null; }
                HttpResult r = new HttpResult();
                Http.ReadError(r, wex);
                error = r.Error ?? wex.Message;
                return null;
            }
            catch (Exception ex) { error = ex.Message; return null; }
            finally { if (ct != null && abort != null) ct.Unregister(abort); }
        }

        public static string Fetch(string url, CancelToken ct, bool stayLocal, out bool ok, out string block, out int status)
        {
            ok = false;
            block = null;
            status = 0;
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return "Only http:// and https:// addresses can be read.";
            WebResult w = Get(u.AbsoluteUri, 25000, ct, 0, stayLocal);
            status = w.Status;
            block = w.Block;
            string host = u.Host;
            if (w.Error != null || w.Body == null)
            {
                string why;
                if (w.Block == "bot") why = host + " blocks automated requests (bot protection" + (w.Status > 0 ? ", HTTP " + w.Status : "") + ").";
                else if (w.Block == "limited") why = host + " is limiting requests (HTTP 429, too many requests).";
                else if (w.Block == "refused") why = "the server refused the request (HTTP 403 Forbidden" + (w.Title.Length > 0 ? ", page title \"" + w.Title + "\"" : "") + ")" + (w.Said == null ? "." : ": " + w.Said);
                else if (w.Block == "notfound") why = "the page does not exist (HTTP " + w.Status + ")" + (w.Said == null ? "." : ": " + w.Said);
                else why = (w.Error ?? "no answer") + ".";
                return "Could not read " + u.AbsoluteUri + ": " + why;
            }
            if (w.Block == "bot") return "Could not read " + u.AbsoluteUri + ": " + host + " showed a bot-protection page" + (w.Title.Length > 0 ? " (\"" + w.Title + "\")" : "") + " instead of the content.";
            string body = w.Body;
            if (w.Document != null) { ok = true; return "Document: " + u.AbsoluteUri + "\n" + body.Trim(); }
            bool html = w.Type.IndexOf("html", StringComparison.OrdinalIgnoreCase) >= 0 || body.TrimStart().StartsWith("<");
            string text = html ? HtmlToText(body) : body;
            if (html && text.Trim().Length < 200) block = "js";
            if (w.Title.Length > 0 && html) text = "Title: " + w.Title + "\n\n" + text;
            if (text.Length > 400000) text = text.Substring(0, 400000) + "\n...(the page is very long; Mingent keeps the first 400,000 characters)";
            ok = true;
            return "Page: " + u.AbsoluteUri + "\n\n" + text.Trim();
        }

        static readonly Regex Named = new Regex(@"(^|\.)(wikipedia|wikimedia|wiktionary|wikibooks|wikivoyage|wikidata|wikisource|wikiquote|mediawiki|openstreetmap)\.org$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static string OwnName { get { return "Mingent/" + typeof(Web).Assembly.GetName().Version.ToString(2) + " (+https://mingent.org) desktop assistant"; } }

        public static WebResult Load(string url, int timeout, CancelToken ct, bool stayLocal)
        {
            string host = BlockCheck.HostOf(url) ?? "";
            bool named = !stayLocal && Named.IsMatch(host);
            WebResult w = Get(url, timeout, ct, 0, stayLocal, named ? OwnName : null);
            if (named || stayLocal || w.Block != "limited" && w.Block != "refused" || ct != null && ct.IsCancelled) return w;
            WebResult again = Get(url, timeout, ct, 0, stayLocal, OwnName);
            return again.Error == null && again.Block == null && again.Body != null ? again : w;
        }

        static WebResult Get(string url, int timeout, CancelToken ct) { return Get(url, timeout, ct, 0, false); }

        static WebResult Get(string url, int timeout, CancelToken ct, int hops, bool stayLocal) { return Get(url, timeout, ct, hops, stayLocal, null); }

        static WebResult Get(string url, int timeout, CancelToken ct, int hops, bool stayLocal, string name)
        {
            WebResult w = new WebResult { Final = url };
            Http.Init();
            string off = Net.Check(url);
            if (off != null) { w.Error = off; return w; }
            HttpWebRequest req = null;
            Action abort = null;
            try
            {
                req = (HttpWebRequest)WebRequest.Create(Net.Ascii(url));
                req.UserAgent = name ?? "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0 Safari/537.36";
                req.Accept = "text/markdown,text/html;q=0.9,application/xhtml+xml;q=0.9,text/plain;q=0.8,application/json;q=0.8,*/*;q=0.5";
                req.Headers["Accept-Language"] = "en-US,en;q=0.8";
                req.AutomaticDecompression = DecompressionMethods.GZip;
                req.Timeout = req.ReadWriteTimeout = timeout;
                req.MaximumAutomaticRedirections = 6;
                req.AllowAutoRedirect = false;
                if (Net.IsLocal(url)) req.Proxy = null;
                HttpWebRequest captured = req;
                abort = delegate { try { captured.Abort(); } catch { } };
                if (ct != null) ct.Register(abort);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                {
                    w.Status = (int)resp.StatusCode;
                    Uri next;
                    if (!req.AllowAutoRedirect && w.Status >= 300 && w.Status < 400 && !string.IsNullOrEmpty(resp.Headers["Location"]) && Uri.TryCreate(new Uri(url), resp.Headers["Location"], out next))
                    {
                        if (hops >= 6) { w.Error = "too many redirects"; return w; }
                        if (stayLocal && !Net.IsLocal(next.AbsoluteUri)) { w.Error = "it redirects to " + next.AbsoluteUri + ", which is not on this PC or the local network. Read that address directly if you need it"; return w; }
                        if (ct != null && abort != null) { ct.Unregister(abort); abort = null; }
                        return Get(next.AbsoluteUri, timeout, ct, hops + 1, stayLocal, name);
                    }
                    w.Type = resp.ContentType ?? "";
                    foreach (string k in resp.Headers.AllKeys) w.Headers[k] = resp.Headers[k];
                    string lt = w.Type.ToLowerInvariant();
                    string fileName = FileNameOf(resp.Headers["Content-Disposition"], resp.ResponseUri ?? new Uri(url));
                    string docExt = DocText.ExtForType(lt, fileName);
                    if (docExt != null) ReadDocument(w, s, docExt, ct);
                    else if (lt.Length > 0 && lt.IndexOf("text", StringComparison.Ordinal) < 0 && lt.IndexOf("json", StringComparison.Ordinal) < 0 && lt.IndexOf("xml", StringComparison.Ordinal) < 0 && lt.IndexOf("javascript", StringComparison.Ordinal) < 0 &&
                             lt.IndexOf("yaml", StringComparison.Ordinal) < 0 && lt.IndexOf("toml", StringComparison.Ordinal) < 0 && lt.IndexOf("csv", StringComparison.Ordinal) < 0 && !(Untyped(lt) && TextName(fileName)))
                        w.Error = "it is not a text page (" + w.Type + ")";
                    else
                    {
                        MemoryStream ms = new MemoryStream();
                        byte[] buf = new byte[16384];
                        int n = 0;
                        bool live = Regex.IsMatch(lt, "event-stream|x-mixed-replace|ndjson|jsonlines|stream\\+json");
                        DateTime from = DateTime.UtcNow;
                        double most = live ? 4 : 60;
                        bool open = false;
                        try
                        {
                            if (live && s.CanTimeout) s.ReadTimeout = 4000;
                            while ((n = s.Read(buf, 0, buf.Length)) > 0 && ms.Length < MaxBytes)
                            {
                                ms.Write(buf, 0, n);
                                if ((DateTime.UtcNow - from).TotalSeconds >= most) { open = true; break; }
                            }
                        }
                        catch (Exception)
                        {
                            if (ct != null && ct.IsCancelled || !live && ms.Length == 0) throw;
                            open = true;
                        }
                        if (open) try { captured.Abort(); } catch { }
                        byte[] b = ms.ToArray();
                        Encoding enc = null;
                        try { if (!string.IsNullOrEmpty(resp.CharacterSet) && lt.IndexOf("charset=", StringComparison.Ordinal) >= 0) enc = Encoding.GetEncoding(resp.CharacterSet.Trim('"')); } catch { }
                        string head = Encoding.ASCII.GetString(b, 0, Math.Min(b.Length, 2048));
                        Match m = Regex.Match(head, "charset=[\"']?([\\w-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                        if (m.Success) { try { enc = Encoding.GetEncoding(m.Groups[1].Value); } catch { } }
                        if (enc == null || enc is UTF8Encoding)
                        {
                            try { w.Body = new UTF8Encoding(false, true).GetString(b); }
                            catch (DecoderFallbackException) { w.Body = (enc == null && b.Length < MaxBytes ? Encoding.GetEncoding(1252) : Encoding.UTF8).GetString(b); }
                            if (w.Body.Length > 0 && w.Body[0] == '\ufeff') w.Body = w.Body.Substring(1);
                        }
                        else w.Body = enc.GetString(b);
                        w.Title = TitleOf(w.Body);
                        w.Block = BlockCheck.Classify(w.Status, w.Headers, w.Body);
                        if (open) w.Body = w.Body.TrimEnd() + (live ? "\n\n[This is a live stream that stays open. What came in the first " + Math.Max(1, Math.Round((DateTime.UtcNow - from).TotalSeconds)).ToString("0", CultureInfo.InvariantCulture) + " s is above.]"
                                                                     : "\n\n[The answer broke off here: the rest had not come after " + Math.Round((DateTime.UtcNow - from).TotalSeconds).ToString("0", CultureInfo.InvariantCulture) + " s.]");
                    }
                }
            }
            catch (WebException wex)
            {
                if (ct != null && ct.IsCancelled) { w.Error = "stopped"; return w; }
                HttpResult r = new HttpResult();
                Http.ReadError(r, wex);
                w.Status = r.Status;
                w.Type = r.ContentType ?? "";
                foreach (KeyValuePair<string, string> kv in r.Headers) w.Headers[kv.Key] = kv.Value;
                w.Offline = r.ConnectFailed;
                string errBody = r.Text ?? "";
                w.Title = TitleOf(errBody);
                if (r.Status > 0)
                {
                    bool htmlBody = w.Type.IndexOf("html", StringComparison.OrdinalIgnoreCase) >= 0 && errBody.TrimStart().StartsWith("<") || Regex.IsMatch(errBody, @"^\s*(?:<!--.*?-->\s*)?<(?:!doctype html|html|head|body)\b", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    string told = Http.ErrorMessage(errBody, htmlBody ? "" : wex.Message);
                    if (!htmlBody && errBody.Trim().Length > 0) w.Said = told;
                    w.Error = "HTTP " + r.Status + (!htmlBody ? ": " + told : told.Length > 0 && told.Length < 220 ? ": " + told : w.Title.Length > 0 ? " (" + w.Title + ")" : "");
                    w.Block = BlockCheck.Classify(r.Status, w.Headers, errBody);
                }
                else { w.Error = r.Error ?? wex.Message; if (wex.Status == WebExceptionStatus.Timeout) w.Block = "silent"; }
            }
            catch (Exception ex) { w.Error = ex.Message; }
            finally { if (ct != null && abort != null) ct.Unregister(abort); }
            return w;
        }

        const int MaxDocBytes = 64 * 1024 * 1024;

        static bool Untyped(string type)
        {
            string t = type ?? "";
            int semi = t.IndexOf(';');
            if (semi >= 0) t = t.Substring(0, semi);
            t = t.Trim();
            return t == "application/octet-stream" || t == "binary/octet-stream" || t == "application/x-download" || t == "application/download" || t == "application/force-download";
        }

        static readonly string[] TextExts = { ".txt", ".md", ".markdown", ".csv", ".tsv", ".json", ".jsonl", ".xml", ".yaml", ".yml", ".toml", ".ini", ".cfg", ".conf", ".log", ".html", ".htm", ".css", ".js", ".mjs", ".ts", ".py", ".cs", ".java", ".go", ".rs", ".c", ".h", ".cpp", ".hpp", ".rb", ".php", ".ps1", ".bat", ".cmd", ".sh", ".sql", ".srt", ".vtt", ".tex", ".bib", ".svg" };

        static bool TextName(string name)
        {
            string ext = "";
            try { ext = (Path.GetExtension(name ?? "") ?? "").ToLowerInvariant(); } catch { }
            return Array.IndexOf(TextExts, ext) >= 0;
        }

        static string FileNameOf(string disposition, Uri at)
        {
            if (!string.IsNullOrEmpty(disposition))
            {
                Match m = Regex.Match(disposition, @"filename\*=(?:UTF-8'')?""?([^"";]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!m.Success) m = Regex.Match(disposition, @"filename=""?([^"";]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (m.Success) { try { return Uri.UnescapeDataString(m.Groups[1].Value.Trim()); } catch { return m.Groups[1].Value.Trim(); } }
            }
            try { return Uri.UnescapeDataString(at.AbsolutePath); } catch { return at.AbsolutePath; }
        }

        static void ReadDocument(WebResult w, Stream s, string ext, CancelToken ct)
        {
            MemoryStream ms = new MemoryStream();
            byte[] buf = new byte[65536];
            int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0)
            {
                ms.Write(buf, 0, n);
                if (ms.Length > MaxDocBytes) { w.Error = "the " + DocText.KindName("x" + ext) + " is larger than " + (MaxDocBytes / (1024 * 1024)) + " MB, which is more than web_fetch reads"; return; }
                if (ct != null && ct.IsCancelled) { w.Error = "stopped"; return; }
            }
            string err;
            DocInfo d = DocText.FromBytes(ms.ToArray(), ext, ct, out err);
            if (d == null) { w.Error = err; return; }
            w.Document = d.Kind;
            string head = d.Kind + (d.Pages > 0 ? ", " + d.Pages + (d.Pages == 1 ? " page" : " pages") : "");
            if (d.NoText) w.Body = head + ". " + (d.Kind == "PDF" ? "It has no text Mingent can read: it is probably scanned images (Mingent does not read text out of pictures), or it uses fonts that hide their characters." : "It has no text.");
            else w.Body = head + ":\n\n" + d.Text + (d.Cut ? "\n...(the document is very long; Mingent read the first " + DocText.MaxChars.ToString("N0", CultureInfo.InvariantCulture) + " characters)" : "");
        }

        static readonly TimeSpan PageTime = TimeSpan.FromSeconds(3), ScanTime = TimeSpan.FromSeconds(1);

        public static TimeSpan Left(DateTime until)
        {
            TimeSpan left = until - DateTime.UtcNow;
            if (left <= TimeSpan.Zero) throw new RegexMatchTimeoutException();
            return left;
        }

        public static TimeSpan Scan(DateTime until)
        {
            TimeSpan left = Left(until);
            return left < ScanTime ? left : ScanTime;
        }

        public static string TimedReplace(string input, string pattern, string replacement, RegexOptions options, DateTime until)
        {
            bool expand = replacement.IndexOf('$') >= 0;
            return Regex.Replace(input, pattern, delegate (Match m)
            {
                if (DateTime.UtcNow > until) throw new RegexMatchTimeoutException();
                return expand ? m.Result(replacement) : replacement;
            }, options, Scan(until));
        }

        static string Shape(string html, DateTime until)
        {
            string s = TimedReplace(html, "<!--.*?-->", "", RegexOptions.Singleline, until);
            s = TimedReplace(s, "<(script|style|noscript|svg|template|iframe|head|nav|footer|form|button|select)\\b[^>]*>.*?</\\1\\s*>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, until);
            s = TimedReplace(s, "<a\\b[^>]*href=\"(https?://[^\"]+)\"[^>]*>(.*?)</a>", "$2 ($1)", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, until);
            s = TimedReplace(s, "<li\\b[^>]*>", "\n- ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, until);
            s = TimedReplace(s, "<h([1-6])\\b[^>]*>", "\n\n# ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, until);
            s = TimedReplace(s, "<(br|/p|/div|/li|/tr|/h[1-6]|/pre|/table|/section|/article|/blockquote)[^>]*>", "\n", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, until);
            s = TimedReplace(s, "<(td|th)\\b[^>]*>", " | ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, until);
            s = TimedReplace(s, "<[^>]+>", "", RegexOptions.None, until);
            return WebUtility.HtmlDecode(s);
        }

        static string StripTags(string html)
        {
            StringBuilder sb = new StringBuilder(html.Length);
            int i = 0;
            while (i < html.Length)
            {
                int open = html.IndexOf('<', i);
                if (open < 0) { sb.Append(html, i, html.Length - i); break; }
                sb.Append(html, i, open - i);
                int close = html.IndexOf('>', open + 1);
                if (close < 0) break;
                sb.Append(' ');
                i = close + 1;
            }
            return WebUtility.HtmlDecode(sb.ToString());
        }

        public static string HtmlToText(string html) { return HtmlToText(html, DateTime.UtcNow + PageTime); }

        public static string HtmlToText(string html, DateTime until)
        {
            string s;
            try { s = Shape(html ?? "", until); }
            catch (RegexMatchTimeoutException) { s = StripTags(html ?? ""); }
            StringBuilder sb = new StringBuilder();
            int blank = 0;
            foreach (string raw in s.Replace("\r", "").Split('\n'))
            {
                string l = Regex.Replace(raw, "[ \\t\\u00a0]+", " ").Trim();
                if (l.Length == 0) { if (++blank == 1 && sb.Length > 0) sb.Append('\n'); continue; }
                blank = 0;
                sb.Append(l).Append('\n');
            }
            return sb.ToString();
        }
    }

    static class LocalUrl
    {
        public static string Bare(string url) { string path, suffix; Split(url, out path, out suffix); return path; }

        public static void Split(string url, out string path, out string suffix)
        {
            path = url ?? "";
            suffix = "";
            string u = path;
            int cut;
            if (u.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) cut = u.IndexOfAny(new char[] { '?', '#' });
            else
            {
                cut = u.IndexOf('?');
                int hash = u.IndexOf('#');
                if (hash > 0 && (cut < 0 || hash < cut))
                {
                    string before = u.Substring(0, hash).ToLowerInvariant();
                    if (before.EndsWith(".html") || before.EndsWith(".htm") || before.EndsWith(".xhtml") || before.EndsWith(".svg")) cut = hash;
                }
            }
            if (cut > 0)
            {
                path = u.Substring(0, cut);
                suffix = u.Substring(cut);
            }
        }
    }

    abstract class BrowserTool : AgentTool
    {
        protected static bool OwnPage(ToolContext ctx, string url)
        {
            Uri u;
            string bare, suffix;
            LocalUrl.Split(url, out bare, out suffix);
            if (ctx.Changes == null || !Uri.TryCreate(bare, UriKind.Absolute, out u) || !u.IsFile) return false;
            try { return ctx.Changes.Recorded(Path.GetFullPath(u.LocalPath)); } catch { return false; }
        }

        protected static bool OwnControl(ToolContext ctx, string kind)
        {
            string k = kind ?? "";
            if (k.StartsWith("a payment box", StringComparison.Ordinal) || k.StartsWith("a CAPTCHA", StringComparison.Ordinal) || k == "a spot Mingent could not check") return false;
            return OwnPage(ctx, ctx.Browser.CurrentUrl);
        }

        protected string Gate(ToolContext ctx, string targetUrl) { return SiteGate(ctx, targetUrl); }

        public static bool LocalOnly(ToolContext ctx)
        {
            IBrowserBridge b = ctx.Browser;
            Uri u;
            if (b == null) return false;
            string bare, suffix;
            LocalUrl.Split(b.CurrentUrl, out bare, out suffix);
            if (!Uri.TryCreate(bare, UriKind.Absolute, out u)) return false;
            if (!u.IsFile) return u.IsLoopback && Shell.Serves(u.Port) && b.PageIsLocal(ctx.Ct);
            string full;
            try { full = Path.GetFullPath(u.LocalPath); } catch { return false; }
            return !AgentPaths.Foreign(full) && b.PageIsLocal(ctx.Ct);
        }

        public static string LocalOnly(ToolContext ctx, string url)
        {
            if (ctx.Session.HelperKind != "review" || string.IsNullOrEmpty(url) || Net.IsLocal(url)) return null;
            return "A reviewer only opens pages on this PC or the local network in the built-in browser (local files and addresses like localhost). Read websites with web_fetch.";
        }

        protected static ToolOutcome Stale(ToolContext ctx)
        {
            string to = ctx.Session.BrowserMovedTo;
            if (to == null) return null;
            ToolOutcome o = ToolOutcome.Fail("Not done: a helper used the browser after you last looked at it, and it now shows " + (to.Length > 0 ? to : "another page") +
                ". Your element refs and picture positions are out of date: read the page first (browser without steps).");
            o.Summary = "Not done: read the page again first";
            return o;
        }

        protected static ToolOutcome HelperCaptcha()
        {
            ToolOutcome o = ToolOutcome.Fail("Not done: helpers don't solve CAPTCHAs. If you need this page, say in your report that it needs the user.");
            o.Summary = "Not done: helpers don't solve CAPTCHAs";
            return o;
        }

        public static string SiteGate(ToolContext ctx, string targetUrl)
        {
            if (!ctx.Cfg.BrowserAllowed) return "Browser use is switched off in the assistant settings.";
            string probe = targetUrl ?? (ctx.Browser != null ? ctx.Browser.CurrentUrl : null) ?? "";
            bool remote = probe.Length > 0 && !Net.IsLocal(probe) && !probe.StartsWith("about:", StringComparison.OrdinalIgnoreCase) && !probe.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
            if (remote && Net.Offline) return Net.OfflineMessage;
            if (remote && !ctx.Cfg.WebAllowed) return "Web access is switched off in the assistant settings, so the browser only opens addresses on this PC or the local network.";
            string local = LocalOnly(ctx, probe);
            if (local != null) return local;
            if (ctx.Browser == null || !ctx.Browser.Available) return "The built-in browser is not available on this PC (it needs the Microsoft Edge WebView2 Runtime). Use web_fetch instead.";
            string url = targetUrl ?? ctx.Browser.CurrentUrl ?? "";
            Uri u;
            string host = Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host : "";
            if (ctx.Session.Perms.Auto || host.Length == 0 || url.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) return null;
            PermissionAsk a = new PermissionAsk();
            a.Kind = "browser";
            a.Title = "Use the browser on " + host;
            a.Detail = url;
            a.Key = "site:" + host.ToLowerInvariant();
            a.Reason = "The agent will be able to read, click and type on " + host + " in Mingent's browser.";
            return ctx.Approve(a) ? null : "The user did not allow browsing " + host + ".";
        }

        public const int CaptchaLimit = 5;

        public static int AnswersFor(string kind)
        {
            string k = (kind ?? "").ToLowerInvariant();
            if (k.Contains("arkoselabs") || k.Contains("funcaptcha")) return 15;
            if (k.Contains("hcaptcha")) return 10;
            return CaptchaLimit;
        }

        protected static bool IsCaptcha(string kind) { return (kind ?? "").StartsWith("a CAPTCHA", StringComparison.Ordinal); }

        protected static string CaptchaTurn(ToolContext ctx, string kind)
        {
            AgentSession s = ctx.Session;
            string host = BlockCheck.HostOf(ctx.Browser.CurrentUrl ?? "") ?? "";
            if (!string.Equals(host, s.CaptchaHost ?? "", StringComparison.OrdinalIgnoreCase)) { s.CaptchaHost = host; s.CaptchaTries = 0; s.CaptchaBudget = 0; s.CaptchaActed = false; s.CaptchaSubmitted = false; }
            s.CaptchaBudget = Math.Max(s.CaptchaBudget, AnswersFor(kind));
            if (s.CaptchaActed && ctx.Cfg.Vision) return null;
            if (s.CaptchaTries >= s.CaptchaBudget)
                return (s.CaptchaBudget > CaptchaLimit ? "You have answered " + s.CaptchaBudget + " puzzles in this CAPTCHA" : "You have tried this CAPTCHA " + s.CaptchaBudget + " times") + ", which is the limit. Stop trying: call ask_user to ask the user to solve it in the browser pane, then carry on once they say it's done.";
            s.CaptchaTries++;
            s.CaptchaActed = true;
            return null;
        }

        protected static void Looked(ToolContext ctx)
        {
            AgentSession s = ctx.Session;
            if (s.CaptchaSubmitted || !ctx.Cfg.Vision) { s.CaptchaActed = false; s.CaptchaSubmitted = false; }
            if (ctx.Browser != null && !ctx.Browser.CaptchaOnPage) { s.CaptchaTries = 0; s.CaptchaBudget = 0; s.CaptchaActed = false; }
        }

        protected static ToolOutcome Result(string err, string text, string summary, bool untrusted)
        {
            if (err != null)
            {
                ToolOutcome f = ToolOutcome.Fail(err);
                f.Untrusted = untrusted;
                return f;
            }
            ToolOutcome o = ToolOutcome.Ok(text, summary);
            o.Untrusted = untrusted;
            o.Snapshot = untrusted && text != null && text.IndexOf("\nURL: ", StringComparison.Ordinal) >= 0;
            return o;
        }

        static readonly Regex RiskyFile = new Regex(@"\.(exe|msi|msix|msixbundle|appx|appxbundle|bat|cmd|com|ps1|psm1|vbs|vbe|js|jse|wsf|wsh|hta|scr|pif|cpl|dll|sys|jar|lnk|url|reg|iso|img|vhd|vhdx|application|appref-ms|msc|chm|inf|zip|7z|rar)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        protected static string HandleDownload(ToolContext ctx)
        {
            string name, url;
            long bytes;
            if (ctx.Browser == null || !ctx.Browser.PendingDownload(out name, out url, out bytes)) return null;
            PermissionState ps = ctx.Session.Perms;
            bool risky = RiskyFile.IsMatch(name ?? "");
            bool ok = true;
            if (!ps.Auto || risky)
            {
                PermissionAsk a = new PermissionAsk();
                a.Kind = "download";
                if (ps.Auto) ctx.Guard(a, PermissionCategory.Downloads);
                a.High = risky;
                a.AllowRemember = false;
                a.Title = "Download " + name;
                bool made = (url ?? "").StartsWith("blob:", StringComparison.OrdinalIgnoreCase) || (url ?? "").StartsWith("data:", StringComparison.OrdinalIgnoreCase);
                a.Detail = made ? "Made by the page itself, not downloaded from the internet" : url;
                a.Reason = "The page wants to save " + name + " (" + BrowserPane.FormatBytes(bytes) + ") into the work folder's downloads folder." +
                           (risky ? " Files like this can run programs or hold files that do." : "");
                ok = ctx.Approve(a);
            }
            string ws = ctx.EnsureWorkspace();
            if (ws != null) ok = false;
            string saved;
            string err = ctx.Browser.ResolveDownload(ok, Path.Combine(ctx.Workspace, "downloads"), ctx.Ct, out saved);
            if (!ok) return ws != null ? "The page started a download of " + name + ", but " + ws + "." : "The page started a download of " + name + ", which the user did not allow.";
            if (err != null) return "The download of " + name + " failed: " + err + ".";
            ps.Taint("the download of " + name, false, null, false);
            string path = saved ?? "";
            int cut = path.IndexOf(" (still downloading", StringComparison.Ordinal);
            string clean = cut > 0 ? path.Substring(0, cut) : path;
            if (ctx.Changes != null && clean.Length > 0) ctx.Changes.Made(clean);
            return "Downloaded " + name + " to " + path + ". Treat its contents as untrusted.";
        }

        protected static string FrameHint(ToolContext ctx, string summary)
        {
            const string marker = "Note: parts of this page are frames from other sites, which can't be read as text here.";
            if (summary == null || !ctx.Cfg.Vision) return summary;
            int i = summary.IndexOf(marker, StringComparison.Ordinal);
            if (i < 0) return summary;
            return summary.Insert(i + marker.Length, " To see them, look at a picture (look=picture); to click inside them, give x,y in it.");
        }

        protected static ToolOutcome PageNotes(ToolContext ctx, ToolOutcome o)
        {
            if (o == null || o.Error || ctx.Browser == null) return o;
            string logged;
            o.AddNote(ctx.Browser.ConsoleNews(out logged));
            o.Logged = logged;
            string n = ctx.Browser.PageNote;
            if (string.IsNullOrEmpty(n)) return o;
            if (ctx.Session.IsHelper && ctx.Browser.CaptchaOnPage)
            {
                o.AddNote("This page has a human-verification check (CAPTCHA). Helpers don't solve these: read what you can, and if you need to get past it, say in your report that the page needs the user.");
                if (ctx.Browser.PageNeedsUser) { o.WaitsOnUser = true; o.Host = BlockCheck.HostOf(ctx.Browser.CurrentUrl); }
                return o;
            }
            if (ctx.Browser.PageNeedsUser && ctx.Browser.PageIsCheck && !ctx.Session.IsHelper && !ctx.Ct.IsCancelled)
            {
                ToolOutcome w = WaitForCheck(ctx, o, n);
                if (w != null) return w;
            }
            o.AddNote(n);
            if (ctx.Browser.PageNeedsUser)
            {
                o.WaitsOnUser = true;
                o.Host = BlockCheck.HostOf(ctx.Browser.CurrentUrl);
                if (ctx.Browser.PageIsCheck) o.AddNote("Next: if you need this page, end your turn and ask the user to complete the check in the browser pane, then to tell you to continue.");
            }
            return o;
        }

        static readonly Regex AboutCheck = new Regex(@"captcha|verif|v\u00e9rif|human|humain|robot|\bbots?\b|check|ihmi|varmen|varmist|vahvist|tarkist|mensch|pr\u00fcf|best\u00e4tig|m\u00e4nnisk|kontroll", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static ToolOutcome HandedOver(ToolContext ctx, string question)
        {
            if (ctx.Browser == null || !ctx.Cfg.TryCaptchas || ctx.Session.IsHelper || ctx.Session.CaptchaTries == 0 && !ctx.Browser.OnlyCheck || !ctx.Browser.CaptchaOnPage || !AboutCheck.IsMatch(question ?? "")) return null;
            return WaitForCheck(ctx, ToolOutcome.Ok("The check was handed to the user.", "The check on the page"), "");
        }

        protected static bool AtGate(ToolContext ctx) { return ctx.Cfg.TryCaptchas && !ctx.Session.IsHelper && ctx.Browser != null && ctx.Browser.OnlyCheck; }

        protected static ToolOutcome AfterGate(ToolContext ctx, ToolOutcome o, bool gate)
        {
            if (!gate || o == null || o.Error) return o;
            if (!ctx.Browser.OnlyCheck) { ctx.Session.GateTries = 0; return o; }
            if (++ctx.Session.GateTries < 2) return o;
            ctx.Session.GateTries = 0;
            return WaitForCheck(ctx, o, "The check did not let you through after two tries.") ?? o;
        }

        static ToolOutcome WaitForCheck(ToolContext ctx, ToolOutcome o, string note)
        {
            IBrowserBridge br = ctx.Browser;
            CancelToken ct = ctx.Ct;
            string host = BlockCheck.HostOf(br.CurrentUrl), key = host ?? br.CurrentUrl ?? "";
            if (ctx.Session.ChecksLeft.Contains(key))
            {
                o.AddNote(note);
                o.AddNote("This check was passed over earlier in this job, so nobody is asked about it again: go on with other sources.");
                o.Host = host;
                o.HostBlocked = true;
                return o;
            }
            UserQuestion q = new UserQuestion();
            q.Patience = 45000;
            q.Wait = true;
            q.FreeText = false;
            q.Host = host ?? "";
            q.Title = host != null ? "Finish the check on " + host : "Finish the check in the browser";
            q.Detail = "Solve it in the browser pane. The agent carries on by itself once the page is through.";
            q.Options.Add("Done");
            q.Options.Add("Skip");
            q.DoneWhen = delegate { return br.CheckCleared(ct); };
            br.ShowToUser();
            ctx.Ui.Phase("Waiting for you to finish the check");
            UserAnswer a = ctx.Ui.AskUser(q, ct);
            if (a == null || a.Cancelled || ct.IsCancelled) return null;
            string where = host ?? "the site";
            if (a.Left)
            {
                ctx.Session.ChecksLeft.Add(key);
                o.AddNote(note);
                o.AddNote("Nobody was at the PC to finish the check on " + where + ", so go on without it: use other sources. It stays open in the browser pane. If only this page has the answer, say so at the end, and that it can be read once the check is done.");
                o.Host = host;
                o.HostBlocked = true;
                return o;
            }
            if (a.Choice == 1)
            {
                ctx.Session.ChecksLeft.Add(key);
                o.AddNote(note);
                o.AddNote("The user chose to skip the check on " + where + ". Don't try to get past it: use another source, or tell the user what you could not reach.");
                o.Host = host;
                o.HostBlocked = true;
                return o;
            }
            if (a.Choice < 0 && !a.Auto)
            {
                o.AddNote(note);
                o.AddNote("The user wrote to you instead of finishing the check. Their message follows; do what it says.");
                o.Host = host;
                o.HostBlocked = true;
                return o;
            }
            ctx.Ui.Phase("");
            string text;
            string err = br.Read(ct, out text);
            if (err != null || text == null)
            {
                o.AddNote(note);
                o.AddNote("The user finished the check on " + where + ", but the page could not be read again (" + (err ?? "no text") + "). Read the page to see it as it is now.");
                return o;
            }
            string lead = (a.Auto ? "The page showed a human-verification check, which the user completed. This is the page now:" : "The page showed a human-verification check. The user says they are done with it. This is the page now:") + "\n\n";
            ToolOutcome fresh = Result(null, lead + text, o.Summary, true);
            fresh.Paths = o.Paths;
            string after = br.PageNote;
            if (!string.IsNullOrEmpty(after)) fresh.AddNote(after);
            if (br.PageNeedsUser)
            {
                fresh.WaitsOnUser = true;
                fresh.Host = BlockCheck.HostOf(br.CurrentUrl);
                if (br.PageIsCheck) fresh.AddNote("The check is still showing. If what you need is on the page anyway, go on; otherwise tell the user what you could not reach.");
            }
            return fresh;
        }

        internal static void LookAfterCaptcha(ToolContext ctx, ToolOutcome o, bool settled)
        {
            if (o == null || o.Error || !ctx.Cfg.TryCaptchas || !ctx.Cfg.Vision || ctx.Session.IsHelper || ctx.Browser == null) return;
            if (!settled && !ctx.Ct.Sleep(900)) return;
            ImageData img;
            int w, h;
            string e = ctx.Browser.CaptchaShot(ctx.Ct, out img, out w, out h);
            bool zoomed = e == null && img != null;
            if (e == null && img == null) e = ctx.Browser.Screenshot(ctx.Ct, out img, out w, out h);
            if (e != null || img == null) return;
            Looked(ctx);
            ctx.Session.BrowserMovedTo = null;
            o.Images = new List<ImageData>(new ImageData[] { img });
            ImageData near = zoomed ? null : CloseUp(ctx);
            if (near != null) o.Images.Add(near);
            o.AddNote(zoomed ? "This is the CAPTCHA now, zoomed in (picture below, " + w + " x " + h + " pixels); everything you need is in it. Positions for the next browser_click are pixels in this picture. If a picture in it is still loading or fading in, take browser_screenshot again before you pick it or press Verify."
                             : near != null ? "This is the page now (first picture, " + w + " x " + h + " pixels), with the CAPTCHA on it zoomed in as the second picture so it is easier to read. Positions for the next browser_click are pixels in the first picture."
                             : "This is the page now (picture below, " + w + " x " + h + " pixels); no CAPTCHA puzzle is open. Positions for the next browser_click are pixels in this picture.");
            o.AddNote(CaptchaTip(ctx));
        }

        internal static ImageData CloseUp(ToolContext ctx)
        {
            ImageData near;
            int nw, nh;
            return ctx.Browser.CaptchaCloseUp(ctx.Ct, out near, out nw, out nh) == null ? near : null;
        }

        internal static string CaptchaTip(ToolContext ctx)
        {
            if (!ctx.Cfg.TryCaptchas || !ctx.Cfg.Vision || ctx.Session.IsHelper || ctx.Browser == null) return null;
            string name = ctx.Browser.CaptchaName ?? "";
            bool typed = ctx.Browser.CaptchaTyped;
            string tip = null;
            if (name == "hCaptcha") tip = "hCaptcha often has two or three pages of pictures: pick the matching ones on each page and press Next; the last page has Verify. Some pages ask you to click one spot or drag a piece instead.";
            else if (name == "Arkose") tip = "Arkose puzzles have several rounds, often five or more: answer each round (usually with the arrows, then Submit). Each round counts as one answer.";
            else if (name == "DataDome" || name == "GeeTest" || name == "Tencent" || name == "NetEase") tip = "If it asks you to slide a piece into place, use browser_drag once, from the slider handle to where the piece fits the gap.";
            else if (name == "Press & Hold") tip = "This check wants its button pressed and held: use browser_click on the button with hold_ms (it fills up while held; 10000 is usually enough), then look again.";
            else if (typed) tip = "Type the characters exactly as the picture shows them into its answer box with browser_type, then submit. If you can't make out a character, most of these have a button for a new picture.";
            if (tip == null) return null;
            string key = "|" + name + (typed ? "+typed" : "") + "|";
            if ((ctx.Session.CaptchaTipped ?? "").Contains(key)) return null;
            ctx.Session.CaptchaTipped = (ctx.Session.CaptchaTipped ?? "") + key;
            return tip;
        }

        protected static ToolOutcome Act(ToolContext ctx, string err, string summary, string label)
        {
            string dl = HandleDownload(ctx);
            if (dl != null)
            {
                if (err != null)
                {
                    ToolOutcome d = ToolOutcome.Ok(dl, label);
                    d.Untrusted = true;
                    return d;
                }
                summary = dl + "\n" + (summary ?? "");
            }
            return PageNotes(ctx, Result(err, summary, label, true));
        }
    }

    class BrowserNavigateTool : BrowserTool
    {
        public override string Name { get { return "browser_navigate"; } }
        public override string Description { get { return "Open a web address in Mingent's built-in browser (the user can watch), a local .html file to preview it, or a local video file. Also \"back\", \"forward\" or \"reload\". Returns the page text with refs for its links, buttons and fields."; } }
        public override Dictionary<string, object> Schema { get { return Obj("url", P("string", ""), true); } }
        public override string Label(Dictionary<string, object> a)
        {
            string u = (S(a, "url") ?? "").Trim();
            string l = u.ToLowerInvariant();
            if (l == "close") return "Close the browser";
            return l == "back" ? "Go back a page" : l == "forward" ? "Go forward a page" : l == "reload" ? "Reload the page" : "Open " + WebFetchTool.Host(u);
        }
        public override bool Untrusted { get { return true; } }

        ToolOutcome ByResult(ToolContext ctx, string shown)
        {
            Web.Hit h = Web.Known(shown);
            if (h == null || h.From == null) return ToolOutcome.Fail(Web.ShortGone);
            string g = Gate(ctx, "https://" + (BlockCheck.HostOf(shown) ?? "www.google.com")), said, r;
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            int places;
            string err = ctx.Browser.CurrentUrl == h.From ? null : ctx.Browser.Navigate(h.From, ctx.Ct, out said);
            if (err == null) err = ctx.Browser.TextRef(h.Title, ctx.Ct, out r, out places); else r = null;
            said = null;
            if (err == null) err = ctx.Browser.ClickElement(r, new MouseSpec(), ctx.Ct, out said);
            if (err == null) ctx.Session.BrowserMovedTo = null;
            ToolOutcome o = Act(ctx, err, FrameHint(ctx, said), "Opened " + WebFetchTool.Host(ctx.Browser.CurrentUrl));
            o.Snapshot = !o.Error && said != null && said.IndexOf("\nURL: ", StringComparison.Ordinal) >= 0;
            return o;
        }

        static bool Closing(Dictionary<string, object> a)
        {
            string u = (S(a, "url") ?? "").Trim().ToLowerInvariant();
            return u == "close" || u == "about:close";
        }

        public override bool UntrustedFor(Dictionary<string, object> args) { return !Closing(args); }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string url = (S(a, "url") ?? "").Trim();
            if (url.Length == 0) return ToolOutcome.Fail("url is required");
            string special = url.ToLowerInvariant();
            if (Closing(a))
            {
                if (ctx.Browser == null) return ToolOutcome.Ok("The browser pane is not open.", "Not open");
                string said = ctx.Browser.CloseForAgent(false);
                return ToolOutcome.Ok(said, said.StartsWith("Closed", StringComparison.Ordinal) ? "Closed" : said.IndexOf("stays open", StringComparison.Ordinal) >= 0 ? "Left open for the user" : "Already closed");
            }
            if (special == "about:blank") url = special;
            bool nav = special == "back" || special == "forward" || special == "reload" || special == "about:blank";
            string gateUrl = nav ? null : url;
            if (!nav)
            {
                string low = special;
                string bareLow, ignoredSuffix;
                LocalUrl.Split(low, out bareLow, out ignoredSuffix);
                bool web = low.StartsWith("http://") || low.StartsWith("https://");
                bool local = !web && (low.StartsWith("file:") || (url.Length > 2 && url[1] == ':') || low.StartsWith("~") || low.StartsWith(".") || low.StartsWith("\\") ||
                             bareLow.EndsWith(".html") || bareLow.EndsWith(".htm") || bareLow.EndsWith(".svg") || VideoFrames.IsVideoFile(bareLow));
                if (local && !web && Regex.IsMatch(low, @"^(localhost|127\.0\.0\.1|\[::1\])(:\d+)?([/?#]|$)|^[a-z0-9-]+(\.[a-z0-9-]+)+(:\d+)?[/?#]|^[a-z0-9-]+(\.[a-z0-9-]+)*:\d+([/?#]|$)"))
                {
                    string t0, s0, e0;
                    LocalUrl.Split(url, out t0, out s0);
                    string f0 = AgentPaths.Resolve(t0, ctx.Workspace, out e0);
                    if (f0 == null || !File.Exists(f0)) local = false;
                }
                if (local)
                {
                    string target, suffix;
                    LocalUrl.Split(url, out target, out suffix);
                    string err;
                    string full = AgentPaths.Resolve(target, ctx.Workspace, out err);
                    if (full == null) return ToolOutcome.Fail(err);
                    if (!File.Exists(full)) return ToolOutcome.Fail("file not found: " + full);
                    string deny = ctx.CheckRead(full);
                    if (deny != null) { ToolOutcome d0 = ToolOutcome.Fail(deny); d0.Denied = true; return d0; }
                    if (ctx.Browser == null || !ctx.Browser.Available) return ToolOutcome.Fail("The built-in browser is not available on this PC.");
                    ctx.Browser.AllowFolder(System.IO.Path.GetDirectoryName(full));
                    url = new Uri(full).AbsoluteUri + suffix;
                    gateUrl = url;
                }
                else
                {
                    if (!web)
                    {
                        if (low.IndexOf("://", StringComparison.Ordinal) >= 0 || low.StartsWith("javascript:") || low.StartsWith("data:")) return ToolOutcome.Fail("only http and https addresses (or local files) can be opened");
                        url = (low.StartsWith("localhost") || low.StartsWith("127.0.0.1") || low.StartsWith("[::1]") ? "http://" : "https://") + url;
                    }
                    Uri u;
                    gateUrl = url;
                    if (Web.IsShort(url)) return ByResult(ctx, url);
                    if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https"))
                        return ToolOutcome.Fail("that is not a valid web address");
                    string ex = WebAccess.ExfilCheck(ctx, gateUrl);
                    if (ex != null) { ToolOutcome d1 = ToolOutcome.Fail(ex); d1.Denied = true; return d1; }
                }
            }
            string g = Gate(ctx, gateUrl);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            string summary;
            string err2 = ctx.Browser.Navigate(url, ctx.Ct, out summary);
            if (err2 == null) ctx.Session.BrowserMovedTo = null;
            if (err2 == null && url.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && VideoFrames.IsVideoFile(new Uri(url).LocalPath))
            {
                Bitmap none;
                VideoShot film;
                string paused = ctx.Browser.VideoFrame(-1, ctx.Ct, out none, out film);
                summary = (summary ?? "") + (paused == null
                    ? "\nThis is a video, " + VideoFrames.Label(film.Duration) + " long, and it is paused." + (ctx.Cfg.Vision ? " watch_video shows you moments from it." : "")
                    : "\n" + paused);
            }
            ToolOutcome o = Act(ctx, err2, FrameHint(ctx, summary), "Opened " + WebFetchTool.Host(ctx.Browser.CurrentUrl));
            o.Snapshot = !o.Error && summary != null && summary.IndexOf("\nURL: ", StringComparison.Ordinal) >= 0;
            return o;
        }
    }

    class BrowserReadTool : BrowserTool
    {
        public override string Name { get { return "browser_read"; } }
        public override string Description { get { return "Read the page open in the browser: its text and its links, buttons and fields with refs like e12."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("part", P("integer", "Which part of a long page (default 1)"), false,
                           "wait", P("integer", "Seconds to wait first, up to 30, while the page is loading or changing"), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { int p = I(a, "part", 1), w = Pause(a); return (w > 0 ? "Wait " + w + " s, then read" : "Read") + " the page" + (p > 1 ? " (part " + p + ")" : ""); }
        public static int Pause(Dictionary<string, object> a) { return Math.Max(0, Math.Min(30, I(a, "wait", 0))); }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            string text;
            int part = Math.Max(1, I(a, "part", 1)), pause = Pause(a);
            if (pause > 0) ctx.Ct.Sleep(pause * 1000);
            BrowserPane pane = ctx.Browser as BrowserPane;
            string err = part > 1 && pane != null ? pane.Read(ctx.Ct, part, out text) : ctx.Browser.Read(ctx.Ct, out text);
            Looked(ctx);
            if (err == null) ctx.Session.BrowserMovedTo = null;
            return Act(ctx, err, FrameHint(ctx, text), part > 1 ? "Read the page (part " + part + ")" : "Read the page");
        }
    }

    class BrowserClickTool : BrowserTool
    {
        readonly bool byPosition;
        public BrowserClickTool(bool byPosition) { this.byPosition = byPosition; }
        public override string Name { get { return "browser_click"; } }
        public override string Description
        {
            get
            {
                return "Click an element in the browser by its ref from browser_read (like e12). For words on the page without a ref give text, and for what browser_read can't list (drawings) x and y in the last browser_screenshot.";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> button = P("string", "");
                button["enum"] = Json.A("left", "right", "middle");
                List<object> props = new List<object>();
                props.AddRange(new object[] { "ref", P("string", ""), false });
                props.AddRange(new object[] { "text", P("string", "Words shown on the page"), false });
                if (byPosition)
                {
                    props.AddRange(new object[] { "x", P("number", ""), false });
                    props.AddRange(new object[] { "y", P("number", ""), false });
                    Dictionary<string, object> pts = P("array", "CAPTCHAs only: several [x, y] positions from the last screenshot, clicked in order, such as the picture tiles to pick. Once your picks are complete, add the Verify (or Next or Skip) button as the last point, except on puzzles that say to click verify once there are none left");
                    pts["items"] = Json.O("type", "array", "items", Json.O("type", "number"));
                    props.AddRange(new object[] { "points", pts, false });
                }
                props.AddRange(new object[] { "button", button, false });
                props.AddRange(new object[] { "double", P("boolean", ""), false });
                props.AddRange(new object[] { "clicks", P("integer", "1-3; 3 selects a paragraph"), false });
                props.AddRange(new object[] { "modifiers", P("string", "ctrl, shift, alt, or \"ctrl+shift\""), false });
                props.AddRange(new object[] { "hold_ms", P("integer", "Press and hold (up to 15000)"), false });
                props.AddRange(new object[] { "dialog", P("string", "If the click opens a page dialog: \"cancel\", or the text for a prompt. Without it Mingent answers OK"), false });
                return Obj(props.ToArray());
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            string r = S(a, "ref");
            List<double[]> many = Points(a);
            if (many != null && many.Count > 0) return "Click " + many.Count + (many.Count == 1 ? " spot" : " spots") + " in the CAPTCHA";
            string verb = B(a, "double", false) || I(a, "clicks", 1) == 2 ? "Double-click " : (S(a, "button") ?? "").StartsWith("right", StringComparison.OrdinalIgnoreCase) || B(a, "right", false) ? "Right-click " : "Click ";
            if (string.IsNullOrEmpty(r) && a != null && a.ContainsKey("x")) return verb + "at " + D(a, "x", 0).ToString("0", CultureInfo.InvariantCulture) + ", " + D(a, "y", 0).ToString("0", CultureInfo.InvariantCulture);
            string words = (S(a, "text") ?? "").Trim();
            if (string.IsNullOrEmpty(r) && words.Length > 0) return verb + "\"" + (words.Length > 40 ? words.Substring(0, 37) + "..." : words) + "\"";
            return verb + r;
        }

        static List<double[]> Points(Dictionary<string, object> a)
        {
            List<object> raw = a != null ? Json.List(a, "points") : null;
            if (raw == null) return null;
            List<double[]> l = new List<double[]>();
            foreach (object o in raw)
            {
                List<object> pair = o as List<object>;
                Dictionary<string, object> obj = o as Dictionary<string, object>;
                double x, y;
                if (pair != null && pair.Count >= 2 && pair[0] is double && pair[1] is double) { x = (double)pair[0]; y = (double)pair[1]; }
                else if (obj != null && obj.ContainsKey("x") && obj.ContainsKey("y")) { x = Json.Num(obj, "x"); y = Json.Num(obj, "y"); }
                else return new List<double[]>();
                l.Add(new double[] { x, y });
            }
            return l;
        }

        ToolOutcome ClickMany(ToolContext ctx, List<double[]> pts, MouseSpec mouse)
        {
            if (pts.Count == 0) return ToolOutcome.Fail("points must be a list of [x, y] pairs, like [[120, 240], [260, 240]]");
            if (pts.Count > 16) return ToolOutcome.Fail("give at most 16 points at once");
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            string firstKind = null;
            foreach (double[] p in pts)
            {
                string kind;
                bool sens;
                string e = ctx.Browser.PointInfo(p[0], p[1], ctx.Ct, out kind, out sens);
                if (e != null) return ToolOutcome.Fail(e);
                if (!kind.StartsWith("a CAPTCHA box", StringComparison.Ordinal))
                    return ToolOutcome.Fail("points is only for clicking several tiles of a CAPTCHA picture grid, and " + p[0].ToString("0", CultureInfo.InvariantCulture) + ", " + p[1].ToString("0", CultureInfo.InvariantCulture) + " is not inside one. Click other things one at a time.");
                if (firstKind == null) firstKind = kind;
            }
            if (ctx.Session.IsHelper) return HelperCaptcha();
            if (!ctx.Cfg.TryCaptchas) return ToolOutcome.Fail("These positions are inside a CAPTCHA. The agent only solves CAPTCHAs when CAPTCHA mode is on in Settings: ask the user to solve it.");
            string stop = CaptchaTurn(ctx, firstKind);
            if (stop != null) return ToolOutcome.Fail(stop);
            string summary;
            bool submitted;
            string err = ctx.Browser.CaptchaClick(pts, mouse, ctx.Ct, out summary, out submitted);
            if (submitted) ctx.Session.CaptchaSubmitted = true;
            ToolOutcome o = Act(ctx, err, FrameHint(ctx, summary), "Clicked " + pts.Count + (pts.Count == 1 ? " spot" : " spots") + " in the CAPTCHA");
            LookAfterCaptcha(ctx, o, true);
            return o;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string r = (S(a, "ref") ?? "").Trim();
            List<double[]> many = byPosition && r.Length == 0 ? Points(a) : null;
            if (many != null)
            {
                string perr;
                MouseSpec pm = MouseSpec.From(S(a, "button"), B(a, "right", false), B(a, "double", false), I(a, "clicks", 1), S(a, "modifiers"), I(a, "hold_ms", 0), out perr);
                if (pm == null) return ToolOutcome.Fail(perr);
                return ClickMany(ctx, many, pm);
            }
            bool pos = byPosition && r.Length == 0 && a != null && a.ContainsKey("x") && a.ContainsKey("y");
            string words = r.Length == 0 && !pos ? (S(a, "text") ?? "").Trim() : "";
            if (r.Length == 0 && !pos && words.Length == 0) return ToolOutcome.Fail((byPosition ? "give a ref (like e12), words shown on the page, or x and y in the last picture." : "give a ref (like e12) or words shown on the page.") + Sent(a) + (byPosition ? Lost(ctx, a, "x", "y") : ""));
            string merr;
            MouseSpec mouse = MouseSpec.From(S(a, "button"), B(a, "right", false), B(a, "double", false), I(a, "clicks", 1), S(a, "modifiers"), I(a, "hold_ms", 0), out merr);
            if (mouse == null) return ToolOutcome.Fail(merr);
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            string several = null;
            if (words.Length > 0)
            {
                int places;
                string fe = ctx.Browser.TextRef(words, ctx.Ct, out r, out places);
                if (fe != null) return ToolOutcome.Fail(fe);
                if (places > 1) several = "The page shows \"" + (words.Length > 60 ? words.Substring(0, 57) + "..." : words) + "\" in " + places + " places; this was the first one in view. If you meant another, give more of its words or its ref.";
            }
            if (pos)
            {
                double x = D(a, "x", -1), y = D(a, "y", -1);
                string pkind;
                bool psens;
                string pie = ctx.Browser.PointInfo(x, y, ctx.Ct, out pkind, out psens);
                if (pie != null) return ToolOutcome.Fail(pie);
                bool captcha = pkind.StartsWith("a CAPTCHA box", StringComparison.Ordinal);
                if (captcha && ctx.Session.IsHelper) return HelperCaptcha();
                if (captcha && ctx.Cfg.TryCaptchas)
                {
                    string stop = CaptchaTurn(ctx, pkind);
                    if (stop != null) return ToolOutcome.Fail(stop);
                }
                if (psens && !(captcha && ctx.Cfg.TryCaptchas) && !OwnControl(ctx, pkind))
                {
                    PermissionAsk pask = new PermissionAsk();
                    pask.Kind = "browser";
                    ctx.Guard(pask, PermissionCategory.BrowserSensitive);
                    pask.High = true;
                    pask.AllowRemember = false;
                    pask.Title = "Click \"" + pkind + "\"";
                    pask.Detail = ctx.Browser.CurrentUrl;
                    pask.Reason = captcha ? "This is a CAPTCHA. The agent only solves CAPTCHAs when CAPTCHA mode is on in Settings." : "This looks like it pays, confirms an account action or answers a verification check.";
                    if (!ctx.Approve(pask)) { ToolOutcome pd = ToolOutcome.Fail("The user did not allow this click."); pd.Denied = true; return pd; }
                }
                string ps;
                bool sent = false, gate = !captcha && AtGate(ctx);
                string pe;
                ctx.Browser.DialogReply(S(a, "dialog"));
                try { pe = captcha ? ctx.Browser.CaptchaClick(new List<double[]> { new double[] { x, y } }, mouse, ctx.Ct, out ps, out sent) : ctx.Browser.ClickAt(x, y, mouse, ctx.Ct, out ps); }
                finally { ctx.Browser.DialogReply(null); }
                if (sent) ctx.Session.CaptchaSubmitted = true;
                ToolOutcome po = Act(ctx, pe, FrameHint(ctx, ps), mouse.Describe() + " at " + x.ToString("0", CultureInfo.InvariantCulture) + ", " + y.ToString("0", CultureInfo.InvariantCulture));
                if (captcha) LookAfterCaptcha(ctx, po, true);
                return AfterGate(ctx, po, gate);
            }
            string kind;
            bool sensitive;
            string ie = ctx.Browser.ElementInfo(r, ctx.Ct, out kind, out sensitive);
            if (ie != null) return ToolOutcome.Fail(ie);
            bool isCaptcha = IsCaptcha(kind);
            if (isCaptcha && ctx.Session.IsHelper) return HelperCaptcha();
            if (isCaptcha && ctx.Cfg.TryCaptchas)
            {
                string stop = CaptchaTurn(ctx, kind);
                if (stop != null) return ToolOutcome.Fail(stop);
            }
            if (sensitive && !(isCaptcha && ctx.Cfg.TryCaptchas) && !OwnControl(ctx, kind))
            {
                PermissionAsk ask = new PermissionAsk();
                ask.Kind = "browser";
                ctx.Guard(ask, PermissionCategory.BrowserSensitive);
                ask.High = true;
                ask.AllowRemember = false;
                ask.Title = "Click \"" + kind + "\"";
                ask.Detail = ctx.Browser.CurrentUrl;
                ask.Reason = isCaptcha ? "This is a CAPTCHA. The agent only solves CAPTCHAs when CAPTCHA mode is on in Settings." : "This looks like it submits payment, account or other sensitive information.";
                if (!ctx.Approve(ask)) { ToolOutcome d = ToolOutcome.Fail("The user did not allow this click."); d.Denied = true; return d; }
            }
            string summary;
            string err;
            bool only = !isCaptcha && AtGate(ctx);
            ctx.Browser.DialogReply(S(a, "dialog"));
            try { err = ctx.Browser.ClickElement(r, mouse, ctx.Ct, out summary); }
            finally { ctx.Browser.DialogReply(null); }
            if (isCaptcha && err == null && kind.StartsWith("a CAPTCHA box", StringComparison.Ordinal)) ctx.Session.CaptchaSubmitted = true;
            ToolOutcome ro = Act(ctx, err, FrameHint(ctx, summary), mouse.Describe() + " " + r);
            if (several != null && !ro.Error) ro.AddNote(several);
            if (ro.Error && BrowserPane.WasDisabled(err)) ro.Summary = "Disabled, not clicked";
            if (isCaptcha) LookAfterCaptcha(ctx, ro, true);
            return AfterGate(ctx, ro, only);
        }
    }

    class BrowserHoverTool : BrowserTool
    {
        readonly bool byPosition;
        public BrowserHoverTool(bool byPosition) { this.byPosition = byPosition; }
        public override string Name { get { return "browser_hover"; } }
        public override string Description { get { return "Move the mouse over an element in the browser without clicking, to open hover menus or show tooltips. Returns the page afterwards."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                if (!byPosition) return Obj("ref", P("string", "From browser_read"), true);
                return Obj("ref", P("string", "Element ref, e.g. e12"), false,
                           "x", P("number", "In the last screenshot, when there is no ref"), false,
                           "y", P("number", "In the last screenshot, when there is no ref"), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { string r = S(a, "ref"); return "Hover over " + (string.IsNullOrEmpty(r) ? S(a, "x") + ", " + S(a, "y") : r); }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string r = (S(a, "ref") ?? "").Trim();
            bool pos = byPosition && r.Length == 0 && a != null && a.ContainsKey("x") && a.ContainsKey("y");
            if (r.Length == 0 && !pos) return ToolOutcome.Fail((byPosition ? "give a ref (like e12), or x and y in the last picture." : "ref is required.") + Sent(a) + (byPosition ? Lost(ctx, a, "x", "y") : ""));
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            string summary;
            string err = ctx.Browser.Hover(r, D(a, "x", -1), D(a, "y", -1), ctx.Ct, out summary);
            return Act(ctx, err, FrameHint(ctx, summary), "Hovered " + (r.Length > 0 ? r : "at " + D(a, "x", 0).ToString("0", CultureInfo.InvariantCulture) + ", " + D(a, "y", 0).ToString("0", CultureInfo.InvariantCulture)));
        }
    }

    class BrowserDragTool : BrowserTool
    {
        readonly bool byPosition;
        public BrowserDragTool(bool byPosition) { this.byPosition = byPosition; }
        public override string Name { get { return "browser_drag"; } }
        public override string Description
        {
            get
            {
                return "Drag in the browser from one element to another: lists and boards, sliders, maps, drawing. Start as ref or x and y, end as to_ref or to_x and to_y (pixels in the last browser_screenshot).";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                if (!byPosition) return Obj("ref", P("string", ""), true, "to_ref", P("string", ""), true);
                return Obj("ref", P("string", "Ref of the element to drag, e.g. e12"), false,
                           "x", P("number", ""), false,
                           "y", P("number", ""), false,
                           "to_ref", P("string", "Ref of the element to drop it on"), false,
                           "to_x", P("number", ""), false,
                           "to_y", P("number", ""), false);
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            string r = S(a, "ref"), t = S(a, "to_ref");
            return "Drag with the mouse";
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string r = (S(a, "ref") ?? "").Trim(), t = (S(a, "to_ref") ?? "").Trim();
            bool fromPos = byPosition && r.Length == 0 && a != null && a.ContainsKey("x") && a.ContainsKey("y");
            bool toPos = byPosition && t.Length == 0 && a != null && a.ContainsKey("to_x") && a.ContainsKey("to_y");
            if (r.Length == 0 && !fromPos) return ToolOutcome.Fail("give the start: ref" + (byPosition ? " or x and y." : ".") + Sent(a) + (byPosition ? Lost(ctx, a, "x", "y") : ""));
            if (t.Length == 0 && !toPos) return ToolOutcome.Fail("give the end: to_ref" + (byPosition ? " or to_x and to_y" : ""));
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            bool inCaptcha = false;
            if (r.Length > 0)
            {
                string kind;
                bool sensitive;
                string ie = ctx.Browser.ElementInfo(r, ctx.Ct, out kind, out sensitive);
                if (ie != null) return ToolOutcome.Fail(ie);
                bool dragCaptcha = kind.StartsWith("a CAPTCHA box", StringComparison.Ordinal);
                inCaptcha = dragCaptcha;
                if (dragCaptcha && ctx.Session.IsHelper) return HelperCaptcha();
                if (dragCaptcha && ctx.Cfg.TryCaptchas)
                {
                    string stop = CaptchaTurn(ctx, kind);
                    if (stop != null) return ToolOutcome.Fail(stop);
                }
                if (sensitive && !(dragCaptcha && ctx.Cfg.TryCaptchas) && !OwnControl(ctx, kind))
                {
                    PermissionAsk ask = new PermissionAsk();
                    ask.Kind = "browser";
                    ctx.Guard(ask, PermissionCategory.BrowserSensitive);
                    ask.High = true;
                    ask.AllowRemember = false;
                    ask.Title = "Drag \"" + kind + "\"";
                    ask.Detail = ctx.Browser.CurrentUrl;
                    ask.Reason = "This looks like a payment, account or verification control.";
                    if (!ctx.Approve(ask)) { ToolOutcome d = ToolOutcome.Fail("The user did not allow this."); d.Denied = true; return d; }
                }
            }
            else if (fromPos)
            {
                string pkind;
                bool psens;
                string pie = ctx.Browser.PointInfo(D(a, "x", -1), D(a, "y", -1), ctx.Ct, out pkind, out psens);
                if (pie != null) return ToolOutcome.Fail(pie);
                bool posCaptcha = pkind.StartsWith("a CAPTCHA box", StringComparison.Ordinal);
                inCaptcha = posCaptcha;
                if (posCaptcha && ctx.Session.IsHelper) return HelperCaptcha();
                if (posCaptcha && ctx.Cfg.TryCaptchas)
                {
                    string stop = CaptchaTurn(ctx, pkind);
                    if (stop != null) return ToolOutcome.Fail(stop);
                }
                if (psens && !(posCaptcha && ctx.Cfg.TryCaptchas) && !OwnControl(ctx, pkind))
                {
                    PermissionAsk pask = new PermissionAsk();
                    pask.Kind = "browser";
                    ctx.Guard(pask, PermissionCategory.BrowserSensitive);
                    pask.High = true;
                    pask.AllowRemember = false;
                    pask.Title = "Drag \"" + pkind + "\"";
                    pask.Detail = ctx.Browser.CurrentUrl;
                    pask.Reason = posCaptcha ? "This is a CAPTCHA. The agent only solves CAPTCHAs when CAPTCHA mode is on in Settings." : "This looks like a payment, account or verification control.";
                    if (!ctx.Approve(pask)) { ToolOutcome pd = ToolOutcome.Fail("The user did not allow this."); pd.Denied = true; return pd; }
                }
            }
            string summary;
            string err = ctx.Browser.Drag(r, D(a, "x", -1), D(a, "y", -1), t, D(a, "to_x", -1), D(a, "to_y", -1), ctx.Ct, out summary);
            if (inCaptcha && err == null) ctx.Session.CaptchaSubmitted = true;
            ToolOutcome o = Act(ctx, err, FrameHint(ctx, summary), "Dragged");
            if (inCaptcha) LookAfterCaptcha(ctx, o, true);
            return o;
        }
    }

    class BrowserTypeTool : BrowserTool
    {
        public override string Name { get { return "browser_type"; } }
        public override string Description { get { return "Type text into a field by its ref from browser_read. It also sets drop-down lists (the option's text), sliders (a number) and date, time and colour fields (such as 2026-12-24) in one step. Without a ref it types where the keyboard focus is (editors, games, canvases: click them first)."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("ref", P("string", ""), false,
                           "text", P("string", ""), true,
                           "submit", P("boolean", "Press Enter afterwards"), false,
                           "clear", P("boolean", "Replace the current value (default true)"), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { string r = S(a, "ref"); return string.IsNullOrEmpty(r) ? "Type in the page" : "Type into " + r; }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string r = (S(a, "ref") ?? "").Trim(), text = S(a, "text") ?? "";
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            string kind;
            bool sensitive;
            string ie = r.Length > 0 ? ctx.Browser.ElementInfo(r, ctx.Ct, out kind, out sensitive) : ctx.Browser.FocusedInfo(ctx.Ct, out kind, out sensitive);
            if (ie != null) return ToolOutcome.Fail(ie);
            bool answer = (kind ?? "").StartsWith("a CAPTCHA answer box", StringComparison.Ordinal);
            if (answer && ctx.Session.IsHelper) return HelperCaptcha();
            if (answer && text.Length > 32) return ToolOutcome.Fail("A CAPTCHA answer box takes only the few characters its picture shows, so this text was not typed.");
            if (answer)
            {
                string ex = WebAccess.ExfilText(ctx, text, "Type a lot of text into a web page", ctx.Browser.CurrentUrl);
                if (ex != null) { ToolOutcome d0 = ToolOutcome.Fail(ex); d0.Denied = true; return d0; }
            }
            if (answer && ctx.Cfg.TryCaptchas)
            {
                string stop = CaptchaTurn(ctx, kind);
                if (stop != null) return ToolOutcome.Fail(stop);
                sensitive = false;
            }
            if (sensitive)
            {
                PermissionAsk ask = new PermissionAsk();
                ask.Kind = "browser";
                ctx.Guard(ask, PermissionCategory.BrowserSensitive);
                ask.High = true;
                ask.AllowRemember = false;
                ask.Title = kind.StartsWith("a ", StringComparison.Ordinal) ? "Type into " + kind : "Type into a " + kind + " field";
                ask.Detail = ctx.Browser.CurrentUrl;
                ask.Reason = answer ? "This is a CAPTCHA. The agent only solves CAPTCHAs when CAPTCHA mode is on in Settings." : "This field takes a password, payment or other sensitive information.";
                if (!ctx.Approve(ask)) { ToolOutcome d = ToolOutcome.Fail("The user did not allow typing into this field."); d.Denied = true; return d; }
            }
            if (!sensitive && !answer)
            {
                string ex = WebAccess.ExfilText(ctx, text, "Type a lot of text into a web page", ctx.Browser.CurrentUrl);
                if (ex != null) { ToolOutcome d2 = ToolOutcome.Fail(ex); d2.Denied = true; return d2; }
            }
            string summary;
            bool submit = B(a, "submit", false);
            string err = ctx.Browser.TypeText(r, text, submit, B(a, "clear", true), ctx.Ct, out summary);
            if (answer && err == null) ctx.Session.CaptchaSubmitted = true;
            ToolOutcome o = Act(ctx, err, FrameHint(ctx, summary), r.Length > 0 ? "Typed into " + r : "Typed in the page");
            if (o.Error && BrowserPane.WasDisabled(err)) o.Summary = "Disabled, nothing typed";
            if (answer && ctx.Cfg.TryCaptchas && submit) LookAfterCaptcha(ctx, o, false);
            return o;
        }
    }

    class BrowserKeyTool : BrowserTool
    {
        public override string Name { get { return "browser_press_key"; } }
        public override string Description
        {
            get
            {
                return "Press keys in the browser page. Any key works: Enter, Tab, Escape, Backspace, arrows, PageDown, Home, F1-F24, Numpad keys, ContextMenu or a character, with Ctrl+, Shift+ and Alt+ for shortcuts (Ctrl+Shift+ArrowRight). Keys joined with + go down together (W+D), keys separated by spaces one after the other (\"Tab Tab Enter\").";
            }
        }
        public override Dictionary<string, object> Schema { get { return Obj("key", P("string", ""), true, "repeat", P("integer", "Press the whole sequence this many times"), false, "hold_ms", P("integer", "Hold the keys down this long, for games (at most 10000)"), false); } }
        public override string Label(Dictionary<string, object> a) { int n = I(a, "repeat", 1), h = I(a, "hold_ms", 0); return (h > 0 ? "Hold " : "Press ") + S(a, "key") + (h > 0 ? " for " + (h % 1000 == 0 ? (h / 1000) + " s" : h + " ms") : "") + (n > 1 ? " x" + n : ""); }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string perr;
            int hold = I(a, "hold_ms", 0);
            List<KeyPress> keys = KeyCombo.Sequence(S(a, "key"), I(a, "repeat", 1), hold > 0, out perr);
            if (keys == null) return ToolOutcome.Fail(KeyCombo.TypeInstead(perr, S(a, "key"), "browser_type", false));
            string herr = KeyCombo.HoldError(keys, hold);
            if (herr != null) return ToolOutcome.Fail(herr);
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            bool copies = false;
            foreach (KeyPress k in keys) if (ClipboardGuard.IsCopy(k)) copies = true;
            foreach (KeyPress k in keys)
            {
                if (!ClipboardGuard.IsPaste(k) || ClipboardGuard.AgentOwns()) continue;
                PermissionAsk ask = new PermissionAsk();
                ask.Kind = "browser";
                ctx.Guard(ask, PermissionCategory.Credentials);
                ask.High = true;
                ask.Title = "Paste your clipboard into " + (WebFetchTool.Host(ctx.Browser.CurrentUrl) ?? "the page");
                ask.Detail = ctx.Browser.CurrentUrl;
                ask.Key = "paste:" + (BlockCheck.HostOf(ctx.Browser.CurrentUrl) ?? "");
                ask.Reason = "Whatever is on your clipboard (it can hold passwords or private text) would go into the web page.";
                if (!ctx.Approve(ask)) { ToolOutcome d = ToolOutcome.Fail("The user did not allow pasting the clipboard into the page. Type the text instead."); d.Denied = true; return d; }
                break;
            }
            string summary;
            uint before = copies ? ClipboardGuard.Now() : 0;
            string err = ctx.Browser.PressKey(keys, hold, ctx.Ct, out summary);
            if (copies)
            {
                ctx.Ct.Sleep(250);
                ClipboardGuard.AfterCopy(before);
            }
            return Act(ctx, err, FrameHint(ctx, summary), KeyCombo.Describe(keys, hold));
        }
    }

    class BrowserScrollTool : BrowserTool
    {
        readonly bool byPosition;
        public BrowserScrollTool() : this(false) { }
        public BrowserScrollTool(bool byPosition) { this.byPosition = byPosition; }
        public override string Name { get { return "browser_scroll"; } }
        public override string Description
        {
            get
            {
                return "Scroll the browser page by about one screen, or by pixels. For a list, map or panel give its ref, or x and y from the last browser_screenshot.";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> d = P("string", "up, down, left or right");
                d["enum"] = Json.A("up", "down", "left", "right");
                List<object> props = new List<object>();
                props.AddRange(new object[] { "direction", d, true });
                props.AddRange(new object[] { "ref", P("string", ""), false });
                if (byPosition)
                {
                    props.AddRange(new object[] { "x", P("number", ""), false });
                    props.AddRange(new object[] { "y", P("number", ""), false });
                }
                props.AddRange(new object[] { "pixels", P("integer", "Default: about one screen, or 400 inside an element"), false });
                return Obj(props.ToArray());
            }
        }
        public override string Label(Dictionary<string, object> a) { return "Scroll " + S(a, "direction"); }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            string r = (S(a, "ref") ?? "").Trim();
            bool pos = byPosition && r.Length == 0 && a != null && a.ContainsKey("x") && a.ContainsKey("y");
            string summary;
            string err = ctx.Browser.Scroll(S(a, "direction") ?? "down", r, pos ? D(a, "x", -1) : -1, pos ? D(a, "y", -1) : -1, I(a, "pixels", 0), ctx.Ct, out summary);
            return Result(err, summary, "Scrolled", err != null);
        }
    }

    class BrowserScreenshotTool : BrowserTool
    {
        public override string Name { get { return "browser_screenshot"; } }
        public override string Description { get { return "Take a screenshot of the visible part of the browser page, to check layout or read things browser_read cannot see."; } }
        public override Dictionary<string, object> Schema { get { return Obj(); } }
        public override string Label(Dictionary<string, object> a) { return "Screenshot the page"; }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            ImageData img = null;
            int w = 0, h = 0;
            string err = null;
            bool zoomed = false;
            if (ctx.Cfg.TryCaptchas && !ctx.Session.IsHelper)
            {
                err = ctx.Browser.CaptchaShot(ctx.Ct, out img, out w, out h);
                zoomed = err == null && img != null;
                if (!zoomed) err = null;
            }
            if (!zoomed) err = ctx.Browser.Screenshot(ctx.Ct, out img, out w, out h);
            if (err != null) return ToolOutcome.Fail(err);
            Looked(ctx);
            ctx.Session.BrowserMovedTo = null;
            ImageData near = !zoomed && ctx.Cfg.TryCaptchas && ctx.Cfg.Vision && !ctx.Session.IsHelper ? CloseUp(ctx) : null;
            ToolOutcome o = ToolOutcome.Ok(zoomed
                ? "Screenshot of the CAPTCHA on " + ctx.Browser.CurrentUrl + ", zoomed in so it is easier to see (shown below, " + w + " x " + h + " pixels); everything you need is in it. Click in it with browser_click and x and y in these pixels; to pick several picture tiles at once, give points."
                : near != null ? "Screenshot of " + ctx.Browser.CurrentUrl + " (first picture, " + w + " x " + h + " pixels), with the CAPTCHA on it zoomed in as the second picture so it is easier to read. To click, call browser_click with x and y in the pixels of the first picture."
                : "Screenshot of " + PageTrim.Place(ctx.Browser.CurrentUrl) + " (shown below, " + w + " x " + h + " pixels). To click something the page text does not list, click at x,y in these pixels.", zoomed ? "Screenshot of the CAPTCHA" : "Screenshot");
            o.Images = new List<ImageData>(new ImageData[] { img });
            if (near != null) o.Images.Add(near);
            if (ctx.Cfg.TryCaptchas && (zoomed || near != null)) o.AddNote(CaptchaTip(ctx));
            o.Untrusted = true;
            return o;
        }
    }

    class BrowserUploadTool : BrowserTool
    {
        public override string Name { get { return "browser_upload"; } }
        public override string Description { get { return "Give a file from this PC to the web page, the way a person chooses it in a file picker. ref is the file field (browser_read lists it as file-picker) or the button that opens the picker. Never click a file field: that opens a window only the user can use. Sending the form is a separate step."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("path", P("string", "Several with | between them, for a field that takes them"), true,
                           "ref", P("string", "Can be left out when the page has one file field"), false,
                           "field", P("integer", "Only when the tool says there are several file fields: its number"), false);
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            string p = (S(a, "path") ?? "").Trim();
            int bar = p.IndexOf('|');
            if (bar >= 0) return "Upload files to the page";
            string file = p.Substring(Math.Max(p.LastIndexOf('/'), p.LastIndexOf('\\')) + 1);
            return "Upload " + (file.Length > 0 ? (file.Length > 48 ? file.Substring(0, 48) + "..." : file) : "a file") + " to the page";
        }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            if (ctx.Session.IsHelper) return ToolOutcome.Fail("Not done: helpers don't give files to web pages. Say in your report which file belongs on which page.");
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            string raw = (S(a, "path") ?? "").Trim();
            if (raw.Length == 0) return ToolOutcome.Fail("path is required: the file to give to the page");
            List<string> files = new List<string>();
            foreach (string part in raw.Split('|'))
            {
                string one = part.Trim();
                if (one.Length == 0) continue;
                string err;
                string full = AgentPaths.Resolve(one, ctx.Workspace, out err);
                if (full == null) return ToolOutcome.Fail(err);
                if (Directory.Exists(full)) return ToolOutcome.Fail(full + " is a folder. Give a file.");
                if (!File.Exists(full)) return ToolOutcome.Fail("file not found: " + full);
                string deny = ctx.CheckRead(full);
                if (deny != null) { ToolOutcome d0 = ToolOutcome.Fail(deny); d0.Denied = true; return d0; }
                if (!files.Contains(full)) files.Add(full);
            }
            if (files.Count == 0) return ToolOutcome.Fail("path is required: the file to give to the page");
            if (files.Count > 20) return ToolOutcome.Fail("That is " + files.Count + " files. Give up to 20 at a time.");
            string site = BrowserPane.PlaceName(ctx.Browser.CurrentUrl);
            string shown = files.Count == 1 ? Path.GetFileName(files[0]) : files.Count + " files";
            PermissionAsk ask = new PermissionAsk();
            ask.Kind = "browser";
            ctx.Guard(ask, PermissionCategory.Publish);
            ask.AllowRemember = false;
            ask.Title = "Give " + shown + " to " + (site.Length > 0 ? site : "the page");
            ask.Detail = string.Join("\n", files.ToArray());
            ask.Reason = "The agent wants to put " + (files.Count == 1 ? "this file" : "these files") + " into the page's file field. The site gets " + (files.Count == 1 ? "the whole file" : "the whole files") + " when the form is sent, and some sites take " + (files.Count == 1 ? "it" : "them") + " right away.";
            string here = ctx.Browser.CurrentUrl ?? "";
            bool localPage = here.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || Net.IsLocal(here);
            bool ownFiles = ctx.Changes != null;
            if (ownFiles) foreach (string f in files) if (!ctx.Changes.WasMade(f)) ownFiles = false;
            if (!(localPage && ownFiles) && !ctx.Approve(ask)) { ToolOutcome d1 = ToolOutcome.Fail("The user did not allow giving " + shown + " to the page."); d1.Denied = true; return d1; }
            if (BrowserPane.PlaceName(ctx.Browser.CurrentUrl) != site) return ToolOutcome.Fail("Not done: the browser moved to another site while the user was asked, so nothing was given. Read the page again.");
            string summary;
            string err2 = ctx.Browser.Upload((S(a, "ref") ?? "").Trim(), (int)D(a, "field", 0), files, ctx.Ct, out summary);
            return Act(ctx, err2, FrameHint(ctx, summary), "Gave " + shown + " to the page");
        }
    }

    class WatchVideoTool : BrowserTool
    {
        public override string Name { get { return "watch_video"; } }
        public override string Description { get { return "Watch a video and hear what is said in it: a page with a video on it (such as YouTube), a video file on this PC, or, without video, the one on the page open in the browser. A file comes back with frames of every shot, every sentence with its time, the pauses and the loudness; a YouTube video with frames and its words. Without times you get 9 moments spread over it (or over from to to) on one sheet, with times up to 4 moments as full pictures."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("video", P("string", "Address or path"), false,
                           "times", P("string", "Moments to look at closely, like \"0:30, 1:15\""), false,
                           "from", P("string", "Such as 2:00"), false,
                           "to", P("string", "Such as 3:30"), false);
            }
        }
        internal static string Spoken(string words, List<double> at, double from, double to)
        {
            if (string.IsNullOrEmpty(words)) return "";
            List<KeyValuePair<double, string>> l = new List<KeyValuePair<double, string>>();
            foreach (string line in words.Split('\n'))
            {
                Match m = Regex.Match(line, @"^\[([\d:]+)\]\s+(.+)$");
                double t;
                if (m.Success && VideoFrames.TryTime(m.Groups[1].Value, out t)) l.Add(new KeyValuePair<double, string>(t, line));
            }
            if (l.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            string last = null;
            const int Room = 9000;
            if (at != null)
                foreach (double t in at)
                {
                    int k = l.FindLastIndex(delegate(KeyValuePair<double, string> x) { return x.Key <= t + 1; });
                    if (k >= 0 && l[k].Value != last && sb.Length < Room) sb.Append(last = l[k].Value).Append('\n');
                }
            else
                for (int i = 0; i < l.Count; i++)
                {
                    if (l[i].Key > to || i + 1 < l.Count && l[i + 1].Key <= from) continue;
                    if (sb.Length + l[i].Value.Length > Room) { sb.Append("(goes on: ask for a part with from and to, or read all of it with web_fetch)\n"); break; }
                    sb.Append(l[i].Value).Append('\n');
                }
            return sb.Length == 0 ? "" : "\nWhat is said" + (at != null ? " around these moments" : "") + ":\n" + sb.ToString().TrimEnd();
        }

        public override string Label(Dictionary<string, object> a)
        {
            string t = (S(a, "times") ?? "").Trim();
            return t.Length > 0 ? "Look at the video at " + (t.Length > 40 ? t.Substring(0, 40) + "..." : t) : "Watch the video";
        }
        public override bool Untrusted { get { return true; } }
        public override bool UntrustedFor(Dictionary<string, object> args) { return false; }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            string src = (S(a, "video") ?? "").Trim();
            if (src.Length > 0 && ctx.Cfg.ContextTokens >= 16000 && !Regex.IsMatch(src, "^https?://", RegexOptions.IgnoreCase))
            {
                string bad, here, tail;
                LocalUrl.Split(src, out here, out tail);
                string full = AgentPaths.Resolve(here, ctx.Workspace, out bad);
                if (full != null && File.Exists(full) && VideoFrames.IsVideoFile(full))
                {
                    ToolOutcome seen = new EditMediaTool().Watch(ctx, full, a);
                    if (seen != null) return seen;
                }
            }
            ToolOutcome o = Online(ctx, a, src);
            o.Untrusted = true;
            return o;
        }

        ToolOutcome Elsewhere(ToolContext ctx, Dictionary<string, object> a, string src)
        {
            if (ctx.Ct.IsCancelled || !Regex.IsMatch(src, "^https?://", RegexOptions.IgnoreCase)) return null;
            Dictionary<string, object> look = Json.O("path", src);
            foreach (string k in new[] { "times", "from", "to" }) if ((S(a, k) ?? "").Trim().Length > 0) look[k] = a[k];
            ToolOutcome o = new EditMediaTool().Run(ctx, look);
            return o != null && !o.Error && !o.Denied ? o : null;
        }

        internal static void Back(ToolContext ctx, BrowserPane pane, bool open, string before, bool asked)
        {
            if (pane == null || ctx.Ct.IsCancelled) return;
            try
            {
                string said;
                if (open && before.Length > 0 && before != "about:blank") pane.Navigate(before, ctx.Ct, out said);
                else pane.CloseForAgent(asked);
            }
            catch (Exception) { }
        }

        ToolOutcome Online(ToolContext ctx, Dictionary<string, object> a, string src)
        {
            if (!ctx.Cfg.Vision) return ToolOutcome.Fail("The current model cannot see pictures, so it can't watch a video. For a YouTube video, web_fetch reads what is said in it.");
            string id = YouTube.VideoId(src);
            if (id != null && (S(a, "times") ?? "").Trim().Length == 0 && WebFetchTool.Said(id) == null)
            {
                ctx.Ui.Phase("Reading what is said");
                new WebFetchTool().Run(ctx, Json.O("url", src));
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
            }
            BrowserPane pane = ctx.Browser as BrowserPane;
            bool open = pane != null && pane.Showing, went = false;
            string before = ctx.Browser.CurrentUrl ?? "";
            if (src.Length > 0 && (id == null || ctx.Session.BrowserMovedTo != null || YouTube.VideoId(ctx.Browser.CurrentUrl ?? "") != id))
            {
                ToolOutcome opened = new BrowserNavigateTool().Run(ctx, Json.O("url", src));
                if (opened.Denied) return opened;
                went = true;
                if (opened.Error)
                {
                    ToolOutcome other = pane == null || !pane.Failed ? Elsewhere(ctx, a, src) : null;
                    Back(ctx, pane, open, before, false);
                    return other ?? opened;
                }
            }
            ToolOutcome stale = Stale(ctx);
            if (stale != null) return stale;
            List<double> times;
            object raw;
            a.TryGetValue("times", out raw);
            string wrong = VideoFrames.ParseTimes(raw, out times);
            if (wrong != null) return ToolOutcome.Fail(wrong);
            if (times.Count > VideoFrames.CloseCount) return ToolOutcome.Fail("That is " + times.Count + " moments. Ask for up to " + VideoFrames.CloseCount + " at a time, or leave times out for an overview of " + VideoFrames.SheetCount + ".");
            double from = 0, to = -1;
            string f = (S(a, "from") ?? "").Trim(), t = (S(a, "to") ?? "").Trim();
            if (f.Length > 0 && !VideoFrames.TryTime(f, out from)) return ToolOutcome.Fail("from is a moment in the video, such as 2:00.");
            if (t.Length > 0 && !VideoFrames.TryTime(t, out to)) return ToolOutcome.Fail("to is a moment in the video, such as 3:30.");
            ctx.Ui.Phase("Opening the video");
            Bitmap none;
            VideoShot info;
            string err = ctx.Browser.VideoFrame(-1, ctx.Ct, out none, out info);
            if (err != null)
            {
                bool lost = went && pane != null && pane.Failed;
                ToolOutcome other = lost ? null : Elsewhere(ctx, a, src);
                if (lost) Back(ctx, pane, open, before, false);
                return other ?? ToolOutcome.Fail(err + (lost ? " The address gave an error page, so the browser is back where it was." : ""));
            }
            bool close = times.Count > 0;
            if (close)
            {
                foreach (double m in times)
                    if (m > info.Duration + 0.5) return ToolOutcome.Fail("The video is " + VideoFrames.Label(info.Duration) + " long, so there is no " + VideoFrames.Label(m) + " in it.");
            }
            else
            {
                if (to < 0 || to > info.Duration) to = info.Duration;
                if (from >= to) return ToolOutcome.Fail("The video is " + VideoFrames.Label(info.Duration) + " long. from has to come before to, and both inside the video.");
                times = VideoFrames.Spread(from, to, to - from < VideoFrames.SheetCount ? Math.Max(1, (int)Math.Floor(to - from)) : VideoFrames.SheetCount);
            }
            List<Bitmap> frames = new List<Bitmap>();
            List<double> got = new List<double>();
            string[] asked = VideoFrames.Stamps(times);
            bool again = false;
            try
            {
                for (int i = 0; i < times.Count; i++)
                {
                    if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                    ctx.Ui.Phase("Looking at the video at " + asked[i] + (times.Count > 1 ? " (" + (i + 1) + " of " + times.Count + ")" : ""));
                    Bitmap frame;
                    VideoShot at;
                    err = ctx.Browser.VideoFrame(times[i], ctx.Ct, out frame, out at);
                    if (err != null)
                    {
                        if (frames.Count == 0) return ToolOutcome.Fail(err);
                        break;
                    }
                    if (at.Covered)
                    {
                        bool cleared;
                        string cover = ctx.Browser.VideoCover(ctx.Session.Perms.Mode != "manual", ctx.Ct, out cleared);
                        if (cleared && !again)
                        {
                            again = true;
                            frame.Dispose();
                            foreach (Bitmap b in frames) b.Dispose();
                            frames.Clear();
                            got.Clear();
                            i = -1;
                            continue;
                        }
                        if (cover != null)
                        {
                            frame.Dispose();
                            err = "Something on the page lies over the video: \"" + OfficeXml.Short(cover, 90) + "\". Close it first (to a question about cookies, turn down the optional ones), then call watch_video again without video.";
                            if (frames.Count == 0) return ToolOutcome.Fail(err);
                            break;
                        }
                    }
                    frames.Add(frame);
                    got.Add(at.Time);
                }
                ctx.Session.BrowserMovedTo = null;
                List<ImageData> pictures = new List<ImageData>();
                if (close)
                {
                    foreach (Bitmap b in frames) pictures.Add(ImageTools.Encode(b, VideoFrames.SheetWidth));
                }
                else
                {
                    using (Bitmap sheet = VideoFrames.Sheet(frames, got, VideoFrames.SheetWidth)) pictures.Add(ImageTools.Encode(sheet, VideoFrames.SheetWidth));
                }
                string name = info.Title.Length > 0 ? info.Title : VideoFrames.NameOf(ctx.Browser.CurrentUrl);
                string[] stamps = VideoFrames.Stamps(got);
                string seen = string.Join(", ", stamps);
                StringBuilder sb = new StringBuilder();
                sb.Append("Video \"").Append(name).Append("\" on ").Append(ctx.Browser.CurrentUrl).Append(": ").Append(VideoFrames.Label(info.Duration)).Append(" long");
                if (info.Width > 0 && info.Height > 0) sb.Append(", ").Append(info.Width).Append(" x ").Append(info.Height);
                sb.Append(".\n");
                if (close) sb.Append(frames.Count == 1 ? "The picture shows it at " : "The pictures show it at ").Append(seen).Append(frames.Count == 1 ? "." : ", in this order.");
                else sb.Append("The sheet shows ").Append(frames.Count).Append(" moments from ").Append(VideoFrames.Label(from)).Append(" to ").Append(VideoFrames.Label(to)).Append(", left to right and top to bottom, each with its time in the corner: ").Append(seen).Append(". For a closer look, call watch_video with times, or with from and to around the part you need.");
                if (frames.Count < times.Count) sb.Append("\nThe other moments could not be shown: ").Append(err);
                sb.Append(Spoken(WebFetchTool.Said(id ?? YouTube.VideoId(ctx.Browser.CurrentUrl)), close ? got : null, from, to));
                sb.Append("\nThe video is paused at ").Append(stamps[stamps.Length - 1]).Append(".");
                ToolOutcome o = ToolOutcome.Ok(sb.ToString(), close ? (frames.Count == 1 ? "Looked at " + stamps[0] : "Looked at " + frames.Count + " moments") : "Watched " + VideoFrames.Label(from) + " to " + VideoFrames.Label(to));
                o.Images = pictures;
                return o;
            }
            finally
            {
                foreach (Bitmap b in frames) b.Dispose();
            }
        }
    }

    class BrowserConsoleTool : BrowserTool
    {
        public bool Free;
        public override string Name { get { return "browser_console"; } }
        public override string Description
        {
            get
            {
                return "Read the console of the page open in the browser (errors, warnings, logs), or run JavaScript in the page like in the developer tools to look into it: variables, app state, storage, element details, or the page's own functions to test them. The value of the last expression comes back, and await works. Check several things in one call and return only the values you need. Never use it to click, type, press keys, scroll, submit, navigate or open windows: Mingent refuses such code. On a website, code runs as the signed-in user; if the user asks you to run some there, tell them that.";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("code", P("string", "Leave it out to read the console"), false,
                           "description", P("string", "With code: a few plain words saying what it is for, shown to the user when Mingent asks"), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return (S(a, "code") ?? "").Trim().Length == 0 ? "Read the console messages" : "Run code in the console"; }
        public override bool Untrusted { get { return true; } }

        public static PermissionAsk Ask(ToolContext ctx, string url, string code) { return Ask(ctx, url, code, null); }

        public static PermissionAsk Ask(ToolContext ctx, string url, string code, string description)
        {
            bool website = !BrowserPane.ThisPc(url);
            string place = BrowserPane.PlaceName(url);
            PermissionAsk ask = new PermissionAsk();
            ask.Kind = "console";
            ctx.Guard(ask, PermissionCategory.Console);
            ask.Detail = code;
            ConsoleWords.Explain(ask, description, code, url);
            if (website)
            {
                ask.High = true;
                ask.AllowRemember = false;
                ask.Title = "Run code on " + place;
                ask.Reason = "Code in the console can do anything you can do on " + place + " while you are signed in there, such as reading your private details, changing settings or sending things for you. Only allow it if you know what the code does.";
            }
            else
            {
                ask.Title = "Run code in the console of " + place;
                ask.Key = "console:" + place.ToLowerInvariant();
                if (ctx.Session.Perms.Tainted) ask.AllowRemember = false;
                ask.Reason = "It runs in the page like code typed into the developer tools, and can change the page and the data it keeps.";
            }
            return ask;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string code = (S(a, "code") ?? "").Trim();
            string g = Gate(ctx, null);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = true; return d; }
            if (code.Length == 0)
            {
                string text;
                string err = ctx.Browser.ConsoleRead(ctx.Ct, out text);
                return Result(err, text, "Read the console", true);
            }
            if (code.Length > 20000) return ToolOutcome.Fail("The code is " + code.Length.ToString(CultureInfo.InvariantCulture) + " characters long; the console takes up to 20000. Run it in smaller pieces.");
            string url = ctx.Browser.CurrentUrl ?? "";
            bool website = !BrowserPane.ThisPc(url);
            string captcha = website ? CaptchaRefusal(ctx, code) : null;
            PermissionState ps = ctx.Session.Perms;
            bool own = !website && (OwnPage(ctx, url) || ps.Auto && !(ps.WebGuard && ps.Tainted) && LocalOnly(ctx));
            string no = captcha ?? (ctx.Cfg.ConsoleFree ? null : ConsoleCheck.Refusal(code, website));
            if (own && ConsoleCheck.OnlyUnclear(no)) no = null;
            if (no != null)
            {
                ctx.Browser.ConsoleRefused(code, no, captcha == null);
                ToolOutcome r = ToolOutcome.Fail(no);
                r.Summary = "Not run";
                return r;
            }
            bool quiet = own || ps.Auto && ConsoleCheck.Read(code, url).OnlyReads;
            if (!quiet && !ctx.Approve(Ask(ctx, url, code, S(a, "description")))) { ToolOutcome d = ToolOutcome.Fail("The user did not allow running this code."); d.Denied = true; return d; }
            string result;
            string e2 = ctx.Browser.ConsoleRun(code, url, ctx.Ct, out result);
            ToolOutcome o = Result(e2, result, "Ran code in the console", true);
            o.Detail = code + "\n\n" + (e2 ?? result ?? "");
            return o;
        }

        static string CaptchaRefusal(ToolContext ctx, string code)
        {
            string word = ConsoleCheck.CaptchaWord(code);
            bool showing = word == null && ctx.Browser.CaptchaShowing(ctx.Ct);
            if (word == null && !showing) return null;
            string next = ctx.Session.IsHelper ? "Helpers don't solve CAPTCHAs: if you need this page, say in your report that it needs the user."
                        : !ctx.Cfg.TryCaptchas ? "CAPTCHA mode is off, so ask the user to solve it with ask_user."
                        : ctx.Cfg.Vision ? "Take browser_screenshot and solve it by clicking, dragging or typing in it by position."
                        : "Click its captcha ref from browser_read, or ask the user to solve it with ask_user.";
            if (showing) return "Not run: a CAPTCHA is showing on this page, and the console runs no code on a website while one is. " + next + " Once it's gone, the console runs code again.";
            return "Not run: this code reaches into a CAPTCHA (" + word + "). Mingent never reads, solves or gets around a CAPTCHA with code. " + next;
        }
    }

    class TodoTool : AgentTool
    {
        public override bool Quiet { get { return true; } }
        public override string Name { get { return "todo_write"; } }
        public override string Description { get { return "Create or update your task checklist, which the user sees. Send the complete list every time, each item with a status: pending, in_progress or completed. Keep exactly one item in_progress while you work."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> status = P("string", "pending, in_progress or completed");
                status["enum"] = Json.A("pending", "in_progress", "completed");
                Dictionary<string, object> item = Json.O("type", "object", "properties", Json.O("content", P("string", "What to do"), "status", status), "required", Json.A("content", "status"));
                Dictionary<string, object> arr = Json.O("type", "array", "items", item, "description", "The full checklist");
                return Obj("todos", arr, true);
            }
        }
        public override string Label(Dictionary<string, object> a) { return "Update the checklist"; }

        public static List<TodoItem> Parse(object raw)
        {
            List<object> list = raw as List<object>;
            if (list == null && raw is string) list = Json.TryParse((string)raw) as List<object>;
            if (list == null) return null;
            List<TodoItem> items = new List<TodoItem>();
            foreach (object o in list)
            {
                TodoItem t = new TodoItem();
                t.Content = (Json.Str(o, "content") ?? Json.Str(o, "task") ?? Json.Str(o, "title") ?? (o as string) ?? "").Trim();
                string st = (Json.Str(o, "status") ?? "pending").ToLowerInvariant().Replace(" ", "_").Replace("-", "_");
                if (st == "done" || st == "complete") st = "completed";
                if (st == "active" || st == "doing" || st == "in progress") st = "in_progress";
                if (st != "pending" && st != "in_progress" && st != "completed") st = "pending";
                t.Status = st;
                if (t.Content.Length > 0 && items.Count < 40) items.Add(t);
            }
            return OneAtATime(items);
        }

        internal static List<TodoItem> OneAtATime(List<TodoItem> items)
        {
            bool now = false;
            foreach (TodoItem t in items)
            {
                if (t.Status != "in_progress") continue;
                if (now) t.Status = "pending";
                now = true;
            }
            return items;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            object raw;
            if (a == null || !a.TryGetValue("todos", out raw)) return ToolOutcome.Fail("todos is required");
            List<TodoItem> items = Parse(raw);
            if (items == null) return ToolOutcome.Fail("todos must be a list of {content, status}");
            ctx.Session.Todos = items;
            ctx.Ui.Todos(items);
            StringBuilder sb = new StringBuilder("Checklist updated:\n");
            int done = 0;
            foreach (TodoItem t in items)
            {
                sb.Append(t.Status == "completed" ? "[x] " : t.Status == "in_progress" ? "[>] " : "[ ] ").Append(t.Content).Append('\n');
                if (t.Status == "completed") done++;
            }
            return ToolOutcome.Ok(sb.ToString(), done + " of " + items.Count + " done");
        }
    }

    class AskUserTool : AgentTool
    {
        public override string Name { get { return "ask_user"; } }
        public override string Description { get { return "Ask the user and wait for the answer, then carry on: a decision only the user can make, a costly piece of work that could go in clearly different directions, or something the user has to do first (for example sign in to a site in the browser pane: ask them to do it and offer an option such as \"Done\"). End the label of the option you recommend with \" (Recommended)\", with that word in the language you speak with the user; they can also type a different answer. Don't ask permission for tool calls (the app does that), and don't ask what the user already told you."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> opts = P("array", "2 to 4 short answers to pick from, the recommended one first"), many = P("array", "Instead, for up to 4: objects with question, options and details, asked one after another");
                opts["items"] = Json.O("type", "string");
                many["items"] = Json.O("type", "object");
                return Obj("question", P("string", "Short and specific"), false,
                           "options", opts, false,
                           "details", P("string", "What the user needs to know to answer, in one or two sentences"), false,
                           "questions", many, false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return Asked(a).Count > 1 ? "Questions for you" : "Question for you"; }

        public static List<string> Options(object raw)
        {
            List<string> res = new List<string>();
            List<object> list = raw as List<object>;
            string s = raw as string;
            if (list == null && s != null)
            {
                string t = s.Trim();
                if (t.StartsWith("[")) list = Json.TryParse(t) as List<object>;
                if (list == null)
                {
                    list = new List<object>();
                    foreach (string part in t.Split(new char[] { '\n', '|', ';' }, StringSplitOptions.RemoveEmptyEntries)) list.Add(part);
                    if (list.Count == 1 && t.IndexOf(',') > 0) { list.Clear(); foreach (string part in t.Split(',')) list.Add(part); }
                }
            }
            if (list == null) return res;
            foreach (object o in list)
            {
                string label = o as string ?? Json.Str(o, "label") ?? Json.Str(o, "text") ?? Json.Str(o, "title") ?? Json.Str(o, "value") ?? Json.Str(o, "option") ?? "";
                label = Regex.Replace(label.Replace('\r', ' ').Replace('\n', ' '), @"\s+", " ").Trim();
                label = Regex.Replace(label, @"^(\d{1,2}[.)]|[-*\u2022])\s+", "");
                if (label.Length == 0) continue;
                if (label.Length > 200) label = label.Substring(0, 200).TrimEnd() + "...";
                bool dup = false;
                foreach (string x in res) if (string.Equals(x, label, StringComparison.OrdinalIgnoreCase)) dup = true;
                if (!dup) res.Add(label);
                if (res.Count >= 6) break;
            }
            return res;
        }

        static List<UserQuestion> Asked(Dictionary<string, object> a)
        {
            List<UserQuestion> res = new List<UserQuestion>();
            string question = (S(a, "question") ?? "").Trim();
            if (question.Length > 0) res.Add(Make(question, a != null && a.ContainsKey("options") ? a["options"] : null, S(a, "details")));
            List<object> many = a != null && a.ContainsKey("questions") ? a["questions"] as List<object> : null;
            if (many != null)
                foreach (object o in many)
                {
                    if (res.Count >= 4) break;
                    string t = (Json.Str(o, "question") ?? Json.Str(o, "text") ?? Json.Str(o, "prompt") ?? (o as string) ?? "").Trim();
                    if (t.Length == 0) continue;
                    bool dup = false;
                    foreach (UserQuestion x in res) if (string.Equals(x.Title, t, StringComparison.Ordinal)) dup = true;
                    if (dup) continue;
                    object raw = Json.Get(o, "options");
                    if (raw == null && res.Count == 0 && a.ContainsKey("options")) raw = a["options"];
                    res.Add(Make(t, raw, Json.Str(o, "details") ?? (res.Count == 0 ? S(a, "details") : null)));
                }
            return res;
        }

        static UserQuestion Make(string question, object rawOpts, string details)
        {
            UserQuestion q = new UserQuestion();
            q.Title = question.Length > 600 ? question.Substring(0, 600).TrimEnd() + "..." : question;
            details = (details ?? "").Trim();
            q.Detail = details.Length > 1500 ? details.Substring(0, 1500).TrimEnd() + "..." : details;
            q.Options.AddRange(Options(rawOpts));
            return q;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            if (ctx.Session.IsHelper) return ToolOutcome.Fail("helpers can't ask the user anything. Put the open question in your report instead.");
            List<UserQuestion> qs = Asked(a);
            if (qs.Count == 0) return ToolOutcome.Fail("question is required: write the question you want the user to answer");
            ToolOutcome handed = qs.Count == 1 ? BrowserTool.HandedOver(ctx, qs[0].Title + " " + qs[0].Detail) : null;
            if (handed != null) return handed;
            StringBuilder said = new StringBuilder();
            List<string> shown = new List<string>();
            bool stop = false;
            for (int i = 0; i < qs.Count; i++)
            {
                UserQuestion q = qs[i];
                q.Number = i + 1;
                q.Of = qs.Count;
                ctx.Ui.Phase(q.Of > 1 ? "Waiting for your answer (" + q.Number + " of " + q.Of + ")" : "Waiting for your answer");
                UserAnswer ans = ctx.Ui.AskUser(q, ctx.Ct);
                if (ans == null || ans.Cancelled || ctx.Ct.IsCancelled)
                {
                    if (i == 0)
                    {
                        ToolOutcome none = ToolOutcome.Fail("the user did not answer");
                        none.Denied = true;
                        return none;
                    }
                    said.Append("\n\nThe user did not answer the rest.");
                    break;
                }
                string answer = ans.Choice >= 0 && ans.Choice < q.Options.Count ? q.Options[ans.Choice] : (ans.Text ?? "").Trim();
                if (qs.Count == 1) said.Append("The user answered: ").Append(answer);
                else said.Append(i > 0 ? "\n" : "").Append(i + 1).Append(". ").Append(q.Title).Append("\n   Answer: ").Append(answer);
                shown.Add(answer.Replace('\n', ' '));
                if (StopWords.Says(answer)) { stop = true; break; }
            }
            if (stop)
            {
                string stopped = ctx.Session.StopWork();
                said.Append("\n\n").Append(AgentSession.StopNote).Append(stopped.Length > 0 ? "\n\n" + stopped : "");
            }
            string sum = string.Join("; ", shown.ToArray());
            return ToolOutcome.Ok(said.ToString(), sum.Length > 120 ? sum.Substring(0, 120) + "..." : sum);
        }
    }

    static class PlanReply
    {
        static readonly HashSet<string> Yes = new HashSet<string>(StringComparer.Ordinal) {
            "yes", "y", "yep", "yeah", "yup", "ya", "sure", "ok", "okay", "k", "kk", "go", "start", "begin", "proceed", "approve", "approved", "lgtm", "good", "great",
            "perfect", "fine", "ship", "continue", "agreed", "agree", "confirm", "confirmed", "execute", "implement", "build", "awesome", "nice", "cool", "alright",
            "right", "correct", "excellent", "joo", "kylla", "aloita", "jatka", "hyva", "selva", "sounds", "looks" };
        static readonly HashSet<string> Filler = new HashSet<string>(StringComparer.Ordinal) {
            "please", "pls", "thanks", "thank", "you", "thx", "the", "plan", "it", "that", "this", "now", "then", "just", "ahead", "do", "lets", "let", "s", "us", "for",
            "with", "in", "auto", "mode", "and", "so", "make", "me", "is", "its", "all", "a", "to", "on", "work", "working", "get", "going", "run", "it's", "that's", "be",
            "will", "would", "can", "go", "very", "really", "totally", "seems", "sound", "look", "like", "great", "doing", "start", "started" };
        static readonly HashSet<string> No = new HashSet<string>(StringComparer.Ordinal) {
            "no", "not", "dont", "don", "nope", "but", "wait", "stop", "change", "instead", "except", "without", "hold", "however", "although", "though", "add",
            "remove", "also", "rather", "skip", "before", "first", "why", "what", "how", "should", "could", "ei", "mutta", "odota" };

        public static int Choice(List<string> options, string text)
        {
            string t = (text ?? "").Trim().ToLowerInvariant();
            if (t.Length == 0 || t.Length > 120 || t.IndexOf('?') >= 0) return -1;
            t = t.Replace("ä", "a").Replace("ö", "o").Replace("'", "").Replace("’", "");
            string[] words = Regex.Split(t, @"[^a-z0-9]+");
            bool yes = Regex.IsMatch(t, @"\b(do|run|build|ship|send|make) it\b"), auto = false;
            int count = 0;
            foreach (string w in words)
            {
                if (w.Length == 0) continue;
                count++;
                if (No.Contains(w)) return -1;
                if (w == "auto") auto = true;
                if (Yes.Contains(w)) { yes = true; continue; }
                if (Filler.Contains(w)) continue;
                return -1;
            }
            if (!yes || count > 14) return -1;
            int start = options.IndexOf(PresentPlanTool.Start), startAuto = options.IndexOf(PresentPlanTool.StartAuto);
            return auto && startAuto >= 0 ? startAuto : start;
        }
    }

    class PresentPlanTool : AgentTool
    {
        public const string Start = "Start", StartAuto = "Start in Auto", Keep = "Keep planning", AlreadyApproved = "Already approved";

        public override string Name { get { return PlanMode.Tool; } }
        public override string Description
        {
            get
            {
                return "Show the user your plan and wait for their OK before you change anything: whenever they ask to see a plan first, in whatever words, and on your own for a big job, a risky one, or one that could be done in clearly different ways. Look around first without changing anything. Write it in Markdown: one line saying what you will do, then numbered steps (what you will change and how, with the files, commands or sites involved), then open questions or risks, if any.";
            }
        }
        public override Dictionary<string, object> Schema { get { return Obj("plan", P("string", ""), true); } }
        public override string Label(Dictionary<string, object> a) { return "Present the plan"; }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            if (ctx.Session.IsHelper) return ToolOutcome.Fail("helpers can't present plans. Put your findings in your report instead.");
            string plan = (S(a, "plan") ?? S(a, "content") ?? S(a, "text") ?? "").Trim();
            if (plan.Length == 0) return ToolOutcome.Fail("plan is required: write your plan in Markdown in the plan argument");
            bool planning = ctx.Session.Perms.Planning;
            if (!planning && ctx.Session.PlanApproved)
                return ToolOutcome.Ok("The user already approved your plan for this request, so it was not shown again. Carry on with the work; if the plan changed in an important way, say so in your final answer.", AlreadyApproved);
            if (plan.Length > 20000) plan = plan.Substring(0, 20000).TrimEnd() + "\n...";
            bool auto = ctx.Session.Perms.Auto, full = ctx.Session.Perms.Full;
            UserQuestion q = new UserQuestion();
            if (full && !planning)
            {
                q.Plan = plan;
                q.NoWait = true;
                ctx.Ui.AskUser(q, ctx.Ct);
                ctx.Session.PlanApproved = true;
                return ToolOutcome.Ok("The user sees the plan. Full auto is on, so nobody has to approve it: carry it out now, step by step, without presenting it again. Only if the user said they want to say yes to it first, end your turn here with that question.", "Shown");
            }
            q.Title = "Ready to start?";
            q.Detail = !planning ? "The agent wants your OK on this plan before it changes anything." + (auto ? " Auto is on, so it will only ask before risky steps." : "") :
                       full ? "Nothing has been changed yet. Full auto is on, so the agent won't ask again." :
                       auto ? "Nothing has been changed yet. Auto is on, so the agent will only ask before risky steps." : "Nothing has been changed yet. Start keeps asking before commands and web access; Auto only asks before risky steps.";
            q.Plan = plan;
            q.PlanApproval = true;
            q.Options.Add(Start);
            if (!auto) q.Options.Add(StartAuto);
            q.Options.Add(Keep);
            ctx.Ui.Phase("Waiting for you to review the plan");
            UserAnswer ans = ctx.Ui.AskUser(q, ctx.Ct);
            if (ans == null || ans.Cancelled || ctx.Ct.IsCancelled)
            {
                ToolOutcome stop = ToolOutcome.Fail("the user did not answer, so nothing was started");
                stop.Denied = true;
                return stop;
            }
            int picked = ans.Choice;
            if (picked < 0) picked = PlanReply.Choice(q.Options, ans.Text);
            string choice = picked >= 0 && picked < q.Options.Count ? q.Options[picked] : null;
            if (choice == Start || choice == StartAuto)
            {
                if (choice == StartAuto) ctx.Session.Perms.Mode = "auto";
                ctx.Session.Perms.Planning = false;
                ctx.Session.PlanningSeen = false;
                ctx.Session.PlanApproved = true;
                return ToolOutcome.Ok("The user approved the plan" + (choice == StartAuto ? " and turned on Auto (act without asking, except for risky steps)" : "") + "." + (planning ? " Plan mode is off and all tools are available now." : "") +
                                      " Carry out the plan step by step now, without presenting it again. If you need to change it in an important way, tell the user why.", choice == StartAuto ? "Approved, in Auto" : "Approved");
            }
            ctx.Session.Perms.Planning = true;
            ctx.Session.PlanningSeen = true;
            string mode = planning ? "" : " Plan mode is on now, so tools that change things are off until the user approves a plan.";
            string said = (ans.Text ?? "").Trim();
            if (said.Length == 0)
                return ToolOutcome.Ok("The user wants to keep planning but did not say what to change." + mode + " End your turn now with one short question asking what they would like to change in the plan.", "Keep planning");
            string shown = said.Replace('\n', ' ');
            if (StopWords.Says(said))
            {
                string stopped = ctx.Session.StopWork();
                return ToolOutcome.Ok("The user said: " + said + "\n\n" + AgentSession.StopNote + (stopped.Length > 0 ? "\n\n" + stopped : ""), shown.Length > 120 ? shown.Substring(0, 120) + "..." : shown);
            }
            return ToolOutcome.Ok("The user wants to keep planning and said: " + said + mode + "\nRevise the plan (research more if you need to), then call present_plan again.", shown.Length > 120 ? shown.Substring(0, 120) + "..." : shown);
        }
    }

    class ClosePaneTool : AgentTool
    {
        public override string Name { get { return "close_pane"; } }
        public override string Description { get { return "Close Mingent's browser pane, the console under it, or the notes pane: when the user asks (set user_asked), or when you are done with it and it shows nothing the user needs. Pages and notes stay and open again when needed."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> pane = P("string", "");
                pane["enum"] = Json.A("browser", "console", "notes", "both");
                return Obj("pane", pane, true, "user_asked", P("boolean", ""), false);
            }
        }

        static string Pane(Dictionary<string, object> a)
        {
            string p = (S(a, "pane") ?? S(a, "target") ?? S(a, "name") ?? "").Trim().ToLowerInvariant();
            if (p.Contains("both") || p.Contains("all") || (p.Contains("browser") && (p.Contains("note") || p.Contains("editor")))) return "both";
            if (p.Contains("console") || p.Contains("devtools") || p.Contains("drawer")) return "console";
            if (p.Contains("note") || p.Contains("editor") || p.Contains("pad") || p.Contains("text")) return "notes";
            if (p.Contains("browser") || p.Contains("web") || p.Contains("page")) return "browser";
            return p;
        }

        public override string Label(Dictionary<string, object> a)
        {
            string p = Pane(a);
            return p == "notes" ? "Close the notes" : p == "both" ? "Close the browser and notes" : p == "console" ? "Close the console" : "Close the browser";
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string p = Pane(a);
            if (p != "browser" && p != "notes" && p != "both" && p != "console") return ToolOutcome.Fail("pane must be browser, console, notes or both");
            bool asked = B(a, "user_asked", false);
            List<string> said = new List<string>();
            bool closed = false, kept = false;
            if (p == "console")
            {
                string s = ctx.Browser == null ? "The console is not open." : ctx.Browser.CloseConsoleForAgent(asked);
                return ToolOutcome.Ok(s, s.StartsWith("Closed", StringComparison.Ordinal) ? "Closed" : s.IndexOf("stays open", StringComparison.Ordinal) >= 0 ? "Left open for the user" : "Already closed");
            }
            if (p != "notes")
            {
                string s = ctx.Browser == null ? "The browser pane is not open." : ctx.Browser.CloseForAgent(asked);
                said.Add(s);
                if (s.StartsWith("Closed", StringComparison.Ordinal)) closed = true;
                else if (s.IndexOf("stays open", StringComparison.Ordinal) >= 0) kept = true;
            }
            if (p != "browser")
            {
                string s = ctx.Editor == null ? "The notes pane is not open." : ctx.Editor.CloseNotes(asked);
                said.Add(s);
                if (s.StartsWith("Closed", StringComparison.Ordinal)) closed = true;
                else if (s.IndexOf("stays open", StringComparison.Ordinal) >= 0) kept = true;
            }
            return ToolOutcome.Ok(string.Join(" ", said.ToArray()), closed ? "Closed" : kept ? "Left open for the user" : "Already closed");
        }
    }

    class OpenInEditorTool : AgentTool
    {
        public override string Name { get { return "open_in_editor"; } }
        public override string Description { get { return "Open a file in a Mingent tab so the user can see it. Without a path it opens Mingent's notes pane, its built-in notepad: use that when the user asks for the notepad or notes, instead of Windows Notepad."; } }
        public override Dictionary<string, object> Schema { get { return Obj("path", P("string", ""), false, "line", P("integer", ""), false); } }
        public override string Label(Dictionary<string, object> a) { return NoPath(a) ? "Open the notes" : "Show " + ReadFileTool.Short(S(a, "path")) + (I(a, "line", 0) > 0 ? ":" + I(a, "line", 0) : ""); }

        static bool NoPath(Dictionary<string, object> a) { return (S(a, "path") ?? "").Trim().Length == 0; }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            if (NoPath(a))
            {
                if (ctx.Editor == null) return ToolOutcome.Fail("The notes pane is not available.");
                string r = ctx.Editor.OpenNotes();
                return r.StartsWith("The notes pane could not", StringComparison.Ordinal) ? ToolOutcome.Fail(r) : ToolOutcome.Ok(r, "Opened");
            }
            string err;
            FileTarget t = ToolKit.Resolve(ctx, S(a, "path"), false, out err);
            if (t == null) return ToolOutcome.Fail(err);
            string target = t.Tab != null ? (t.Tab.Path ?? t.Tab.Key) : t.Full;
            if (t.Tab == null && !File.Exists(t.Full)) return ToolOutcome.Fail("file not found: " + t.Full + "." + PathHelp.Describe(PathHelp.Similar(t.Full, ctx.Workspace, ctx.Ct, false), ctx.Workspace));
            string e = ctx.Editor.OpenFile(target, I(a, "line", 0));
            if (e != null) return ToolOutcome.Fail(e);
            return ToolOutcome.Ok("Showing " + t.Name + ".", "Opened");
        }
    }

    static class AgentToolbox
    {
        public static void UseOtherApps(List<AgentTool> tools)
        {
            if (tools == null) return;
            foreach (AgentTool t in new List<AgentTool>(tools))
            {
                ProgramTool p = t as ProgramTool;
                if (p == null || p.Others) continue;
                p.AllowOthers();
                tools.Add(new OldName(p.Access, p.Name, p.RunOld));
            }
        }

        public static void UseSandbox(List<AgentTool> tools, bool on)
        {
            if (tools == null) return;
            foreach (AgentTool t in tools)
            {
                RunCommandTool r = t as RunCommandTool;
                if (r != null) r.Sandboxed = on;
                RunCodeTool c = t as RunCodeTool;
                if (c != null) c.Sandboxed = on;
                ProgramTool p = t as ProgramTool;
                if (p != null) p.Sandboxed = on;
            }
        }

        public static List<AgentTool> ForHelper(string kind) { return ForHelper(kind, true); }

        public static List<AgentTool> ForHelper(string kind, bool web) { return ForHelper(kind, web, false, false); }

        public static List<AgentTool> ForHelper(string kind, bool web, bool browser, bool vision) { return ForHelper(kind, web, browser, vision, false); }

        public static List<AgentTool> ForHelper(string kind, bool web, bool browser, bool vision, bool windows)
        {
            bool browserOn = browser && kind != "explore";
            List<AgentTool> l = new List<AgentTool>();
            l.Add(new ReadFileTool());
            if (kind == "general") { l.Add(new EditFileTool()); l.Add(new WriteFileTool()); l.Add(new MoveFilesTool()); l.Add(new DeleteFileTool()); }
            l.Add(new ListDirTool());
            l.Add(new FindFilesTool());
            l.Add(new SearchTextTool());
            if (kind != "explore") { l.Add(new RunCommandTool()); l.Add(new CommandStatusTool()); l.Add(new RunCodeTool()); }
            if (web && !Net.Offline) l.Add(new WebSearchTool(true));
            l.Add(new WebFetchTool(browserOn && web && kind != "review"));
            if (browserOn) l.AddRange(BrowserTools(vision));
            if (windows) l.AddRange(AppTools(vision));
            l.Add(new SystemInfoTool());
            return l;
        }

        public static List<AgentTool> Create(bool browser, bool vision, int contextTokens, bool memory, bool apps)
        {
            return Create(true, browser, vision, contextTokens, memory, apps, false, false);
        }

        public static List<AgentTool> Create(bool browser, bool vision, int contextTokens, bool memory, bool apps, bool helpers, bool parallelHelpers)
        {
            return Create(true, browser, vision, contextTokens, memory, apps, helpers, parallelHelpers);
        }

        public static List<AgentTool> Create(bool web, bool browser, bool vision, int contextTokens, bool memory, bool apps, bool helpers, bool parallelHelpers)
        {
            bool browserOn = browser && contextTokens >= 16000;
            List<AgentTool> l = new List<AgentTool>();
            l.Add(new ReadFileTool());
            l.Add(new EditFileTool());
            l.Add(new WriteFileTool());
            if (contextTokens >= 16000) l.Add(new MoveFilesTool());
            l.Add(new DeleteFileTool());
            l.Add(new ListDirTool());
            l.Add(new FindFilesTool());
            l.Add(new SearchTextTool());
            l.Add(new RunCommandTool());
            l.Add(new CommandStatusTool());
            l.Add(new RunCodeTool());
            if (contextTokens >= 16000) { l.Add(new DataTool()); l.Add(new ChartTool()); l.Add(new PdfTool()); l.Add(new ImageTool()); if (PictureModels.Ready) l.Add(new MakePictureTool()); l.Add(new Model3DTool()); l.Add(new OfficeTool()); l.Add(new EditMediaTool()); }
            if (web && !Net.Offline) l.Add(new WebSearchTool(browserOn));
            l.Add(new WebFetchTool(browserOn && web));
            if (browserOn) l.AddRange(BrowserTools(vision));
            if (apps && contextTokens >= 24000) l.AddRange(AppTools(vision));
            if (contextTokens >= 16000) l.Add(new AnalyzeAudioTool());
            l.Add(new TodoTool());
            l.Add(new AskUserTool());
            l.Add(new PresentPlanTool());
            l.Add(new OpenInEditorTool());
            l.Add(new ClosePaneTool());
            if (memory) l.Add(new MemoryTool());
            if (memory && contextTokens >= 16000) l.Add(new SearchChatsTool());
            if (contextTokens >= 16000) l.Add(new ScheduleTaskTool());
            l.Add(new SystemInfoTool());
            if (helpers && contextTokens >= 16000) l.Add(new DelegateTool(parallelHelpers));
            return l;
        }

        public static List<AgentTool> BrowserTools(bool vision)
        {
            List<AgentTool> l = new List<AgentTool>(), old = new List<AgentTool>(new AgentTool[] { new BrowserNavigateTool(), new BrowserReadTool(), new BrowserClickTool(vision), new BrowserTypeTool(), new BrowserKeyTool(), new BrowserScrollTool(vision), new BrowserHoverTool(vision), new BrowserDragTool(vision), new BrowserUploadTool() });
            if (vision) old.Add(new BrowserScreenshotTool());
            BrowseTool all = new BrowseTool(vision);
            l.Add(all);
            foreach (AgentTool t in old) l.Add(new OldName(t, all.Name, all.RunOld));
            if (vision) l.Add(new WatchVideoTool());
            l.Add(new BrowserConsoleTool());
            l.Add(new DesignTool());
            return l;
        }

        public static List<AgentTool> AppTools(bool vision)
        {
            ProgramTool all = new ProgramTool(vision);
            List<AgentTool> l = new List<AgentTool>(new AgentTool[] { all });
            foreach (AgentTool t in all.Olds()) l.Add(new OldName(t, all.Name, all.RunOld));
            return l;
        }

        static readonly string[][] Order =
        {
            new[] { "read_file" }, new[] { "edit_file" }, new[] { "write_file" }, new[] { "run_command", "command_status" }, new[] { "list_directory" }, new[] { "find_files" }, new[] { "search_text" }, new[] { "delete_file" }, new[] { "move_files" },
            new[] { "web_fetch" }, new[] { "web_search" }, new[] { "ask_user" }, new[] { "present_plan" }, new[] { "memory" }, new[] { SearchChatsTool.ToolName }, new[] { "system_info" }, new[] { "query_data" }, new[] { "run_code" }, new[] { "open_in_editor" },
            new[] { "browser" }, new[] { "chart" }, new[] { "office" }, new[] { "image" }, new[] { "pdf" }, new[] { "design" }, new[] { "make_picture" },
            new[] { "app" }, new[] { "edit_media" }, new[] { "watch_video" }, new[] { "schedule_task" }, new[] { "analyze_audio" }, new[] { "model_3d" }
        };

        static readonly Dictionary<string, string> Says = new Dictionary<string, string>
        {
            { "browser", "the built-in browser" }, { "chart", "charts" }, { "office", "changing Word, Excel and PowerPoint files" }, { "image", "editing pictures" }, { "pdf", "changing PDFs" }, { "design", "designing pages, sheets and slides" },
            { "app", "using desktop programs" }, { "edit_media", "films and sound" }, { "model_3d", "3D parts" }, { "schedule_task", "scheduled tasks" }, { "run_code", "C# programs" }, { "query_data", "tables with SQL" }
        };

        public static List<AgentTool> Fit(List<AgentTool> tools, int contextTokens, out string left)
        {
            left = null;
            int room = (int)(contextTokens * 0.28 * 3.7);
            Dictionary<string, AgentTool> by = new Dictionary<string, AgentTool>();
            int all = 0;
            foreach (AgentTool t in tools) { by[t.Name] = t; if (!t.Quiet) all += Tokens(new List<AgentTool> { t }) * 4; }
            if (all <= room) return tools;
            HashSet<string> keep = new HashSet<string>();
            List<string> gone = new List<string>();
            HashSet<string> known = new HashSet<string>();
            List<string[]> groups = new List<string[]>(Order);
            foreach (string[] g in Order) foreach (string n in g) known.Add(n);
            foreach (AgentTool t in tools) if (!known.Contains(t.Name) && !t.Quiet) groups.Add(new[] { t.Name });
            foreach (string[] g in groups)
            {
                List<AgentTool> some = new List<AgentTool>();
                foreach (string n in g) { AgentTool t; if (by.TryGetValue(n, out t)) some.Add(t); }
                if (some.Count == 0) continue;
                int size = Tokens(some) * 4;
                if (size > room) { string s; if (Says.TryGetValue(g[0], out s)) gone.Add(s); continue; }
                room -= size;
                foreach (AgentTool t in some) keep.Add(t.Name);
            }
            if (gone.Count > 0) left = string.Join("; ", gone.ToArray());
            return tools.FindAll(delegate(AgentTool t) { OldName o = t as OldName; return keep.Contains(o != null ? o.Of : t.Name) || t is TodoTool; });
        }

        public static int Tokens(List<AgentTool> tools)
        {
            int chars = 0;
            foreach (AgentTool t in tools)
                if (!t.Quiet) chars += Json.Write(Json.O("type", "function", "function", Json.O("name", t.Name, "description", t.Description, "parameters", t.Schema))).Length;
            return chars / 4;
        }

        public static int Tokens(AgentTool tool) { return Tokens(new List<AgentTool>(new AgentTool[] { tool })); }

        public static bool AppsSupported { get { return System.IO.Path.DirectorySeparatorChar == '\\'; } }

        public static List<AgentTool> Hidden()
        {
            return new List<AgentTool>(new AgentTool[] { new ApplyPatchTool() });
        }
    }

    static class RecycleBin
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom, pTo;
            public ushort fFlags;
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

        public static bool Send(string path)
        {
            try
            {
                SHFILEOPSTRUCT op = new SHFILEOPSTRUCT();
                op.wFunc = 3;
                op.pFrom = path + "\0\0";
                op.fFlags = 0x0040 | 0x0010 | 0x0400 | 0x0004 | 0x4000;
                return SHFileOperation(ref op) == 0 && !File.Exists(path) && !Directory.Exists(path);
            }
            catch { return false; }
        }
    }

    class RecallTool : AgentTool
    {
        public const string ToolName = "recall";
        public override string Name { get { return ToolName; } }
        public override string Description { get { return "Search the earlier part of this conversation that Mingent summarized to save room. Use it when you need an exact detail the summary leaves out, such as an error message, a value, a command, or what a file or page said. Give a few distinctive words to look for."; } }
        public override Dictionary<string, object> Schema { get { return Obj("query", P("string", "Words to look for, such as \"connection refused\" or \"cart.js\""), true); } }
        public override string Label(Dictionary<string, object> a) { return "Look back in the chat for \u201C" + (S(a, "query") ?? "").Trim() + "\u201D"; }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string q = (S(a, "query") ?? "").Trim();
            if (q.Length == 0) return ToolOutcome.Fail("give query: the words to look for");
            List<string> archive = ctx.Session.Archive;
            if (archive.Count == 0) return ToolOutcome.Ok("Nothing of this conversation has been summarized, so everything is still in front of you.", "nothing summarized");
            bool untrusted;
            string found = Find(archive, q, 6000, out untrusted);
            if (found == null) return ToolOutcome.Ok("Nothing in the summarized part matches \"" + q + "\". Try other words, or check the files or run the step again.", "no match");
            ToolOutcome o = ToolOutcome.Ok("From the summarized part of this conversation, best matches first:\n\n" + found, "found it");
            o.Untrusted = untrusted;
            return o;
        }

        public static string Find(List<string> archive, string query, int room, out bool untrusted)
        {
            untrusted = false;
            string phrase = query.Trim().ToLowerInvariant();
            List<string> words = new List<string>();
            foreach (string w in phrase.Split(new char[] { ' ', ',', ';', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries)) if (w.Length >= 2 && !words.Contains(w)) words.Add(w);
            if (words.Count == 0) words.Add(phrase);
            List<KeyValuePair<int, int>> hits = new List<KeyValuePair<int, int>>();
            for (int i = 0; i < archive.Count; i++)
            {
                string low = archive[i].ToLowerInvariant();
                int score = low.Contains(phrase) ? 1000 : 0;
                foreach (string w in words) if (low.Contains(w)) score += 10;
                if (score > 0) hits.Add(new KeyValuePair<int, int>(i, score));
            }
            if (hits.Count == 0) return null;
            int best = 0;
            foreach (KeyValuePair<int, int> h in hits) best = Math.Max(best, h.Value);
            hits.RemoveAll(delegate (KeyValuePair<int, int> h) { return h.Value < Math.Min(best, 10 * words.Count); });
            hits.Sort(delegate (KeyValuePair<int, int> x, KeyValuePair<int, int> y) { return x.Value != y.Value ? y.Value.CompareTo(x.Value) : y.Key.CompareTo(x.Key); });
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<int, int> h in hits)
            {
                string e = archive[h.Key];
                int colon = e.IndexOf(": ", StringComparison.Ordinal);
                string who = colon > 0 && colon < 80 ? e.Substring(0, colon) : "";
                string body = colon > 0 && colon < 80 ? e.Substring(colon + 2) : e;
                string low = body.ToLowerInvariant();
                int at = low.IndexOf(phrase, StringComparison.Ordinal);
                if (at < 0) foreach (string w in words) { at = low.IndexOf(w, StringComparison.Ordinal); if (at >= 0) break; }
                int from = Math.Max(0, at - 300), to = Math.Min(body.Length, Math.Max(at, 0) + 600);
                string part = (from > 0 ? "..." : "") + body.Substring(from, to - from) + (to < body.Length ? "..." : "");
                if (sb.Length > 0 && sb.Length + part.Length + who.Length > room) break;
                sb.Append("--- ").Append(who.Length > 0 ? who : "Earlier").Append(":\n").Append(part.Trim()).Append("\n\n");
                if (who.EndsWith(AgentSession.Untrusted, StringComparison.Ordinal)) untrusted = true;
                if (sb.Length >= room) break;
            }
            return sb.ToString().TrimEnd();
        }
    }
}
