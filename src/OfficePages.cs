using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using MinGent.Workspace;

namespace MinGent
{
    static class OfficePages
    {
        static readonly string[] Exts = { ".docx", ".docm", ".dotx", ".pptx", ".pptm", ".ppsx", ".potx" };
        static readonly List<KeyValuePair<string, byte[]>> kept = new List<KeyValuePair<string, byte[]>>();

        public static bool Shows(string path) { return Array.IndexOf(Exts, (Path.GetExtension(path ?? "") ?? "").ToLowerInvariant()) >= 0; }

        [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int AssocQueryString(int flags, int what, string assoc, string extra, StringBuilder to, ref int size);

        public static bool Opens(string path)
        {
            try
            {
                int size = 1024;
                StringBuilder exe = new StringBuilder(size);
                return AssocQueryString(0, 2, Path.GetExtension(path), "open", exe, ref size) == 0 && !Path.GetFileName(exe.ToString()).Equals("OpenWith.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return true; }
        }

        static string Key(string path) { FileInfo f = new FileInfo(path); return f.FullName.ToLowerInvariant() + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks; }

        public static byte[] Had(string path)
        {
            try { string key = Key(path); lock (kept) foreach (KeyValuePair<string, byte[]> k in kept) if (k.Key == key) return k.Value; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        static string Folder(string path)
        {
            string stem = new StringBuilder(Path.GetFileNameWithoutExtension(path)).Replace('#', ' ').Replace('%', ' ').ToString(), dir = Path.Combine(Path.GetTempPath(), "mingent-pages", Guid.NewGuid().ToString("N").Substring(0, 10));
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, stem.Length > 60 ? stem.Substring(0, 60) : stem);
        }

        public static byte[] Pdf(BrowserPane pane, CancelToken ct, string path, out string trouble)
        {
            trouble = null;
            byte[] had = Had(path);
            if (had != null) return had;
            if (pane == null || !pane.Available) { trouble = "the built-in browser that draws the pages is not available"; return null; }
            string at = Folder(path), dir = Path.GetDirectoryName(at);
            try
            {
                string html;
                using (MemoryStream ms = new MemoryStream(ToolKit.ReadShared(path)))
                {
                    int slides;
                    List<string> fonts;
                    html = (Path.GetExtension(path) ?? "").ToLowerInvariant().StartsWith(".d", StringComparison.Ordinal) ? WordView.Make(ms, dir) : DeckView.Make(ms, dir, out slides, out fonts);
                }
                string file = Path.Combine(dir, "index.html");
                File.WriteAllText(file, html, new UTF8Encoding(false));
                byte[] pdf;
                trouble = pane.Backstage.Paged(file, ct, out pdf);
                if (trouble != null || pdf == null) return null;
                string key = Key(path);
                lock (kept) { kept.Insert(0, new KeyValuePair<string, byte[]>(key, pdf)); if (kept.Count > 8) kept.RemoveAt(8); }
                return pdf;
            }
            catch (Exception e) { trouble = e.Message; return null; }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        public static string File2(byte[] pdf, string path)
        {
            string at = Folder(path) + ".pdf";
            File.WriteAllBytes(at, pdf);
            return at;
        }

        public static List<ImageData> Pictures(ToolContext ctx, string path, Predicate<int> want, List<string> words, int most, out List<int> shown, out int count)
        {
            shown = new List<int>();
            count = 0;
            if (!ctx.Cfg.Vision || !Shows(path) || !WinRt.Available) return null;
            string trouble, file = null;
            if (ctx.Ui != null) ctx.Ui.Phase("Drawing the pages of " + Path.GetFileName(path));
            try
            {
                byte[] pdf = Pdf(ctx.Browser as BrowserPane, ctx.Ct, path, out trouble);
                if (pdf == null) return null;
                PdfWork w = new PdfWork(pdf, "pages.pdf");
                count = w.Doc.Count;
                if (words != null)
                    foreach (string s in words)
                        for (int i = 0; i < Math.Min(count, 80); i++) { string t = PdfWords.Fold(s).Trim(); if (t.Length > 3 && w.Words(i).Find(t.Length > 40 ? t.Substring(0, 40) : t, false).Count > 0) { if (!shown.Contains(i)) shown.Add(i); break; } }
                else for (int i = 0; i < count; i++) if (want == null || want(i)) shown.Add(i);
                shown.Sort();
                if (shown.Count == 0) shown.Add(0);
                file = File2(pdf, path);
                List<ImageData> l = PdfTool.Pages(file, shown, most);
                if (l == null) return null;
                if (shown.Count > l.Count) shown.RemoveRange(l.Count, shown.Count - l.Count);
                return l;
            }
            catch (Exception) { return null; }
            finally
            {
                if (ctx.Ui != null) ctx.Ui.Phase("");
                if (file != null) try { Directory.Delete(Path.GetDirectoryName(file), true); } catch (Exception) { }
            }
        }

        public static string Say(List<int> shown, int count, bool slides)
        {
            string what = slides ? "slide" : "page";
            return "\nShown to you: " + what + (shown.Count == 1 ? " " : "s ") + string.Join(", ", shown.ConvertAll(delegate(int i) { return (i + 1).ToString(CultureInfo.InvariantCulture); }).ToArray()) + " of " + count + ", drawn by Mingent (" + (slides ? "PowerPoint" : "Word") + " can break a line a little differently). Look for text that runs over, gaps and headings alone at the end of a page.";
        }
    }
}
