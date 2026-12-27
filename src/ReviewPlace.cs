using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class ReviewPlace
    {
        const int MostFiles = 4000;
        const long MostBytes = 120L * 1024 * 1024;
        const string Mark = "~check ";

        public string Root, Copy;
        string top;

        public static ReviewPlace Of(string workspace, List<string> changed, CancelToken ct)
        {
            if (Program.FilesDir == null || changed.Count == 0) return null;
            string root = changed.TrueForAll(delegate(string p) { return AgentPaths.IsInside(p, workspace); }) ? workspace : AgentPaths.NamedOver(workspace, changed);
            if (string.IsNullOrEmpty(root) || root.TrimEnd('\\', '/').Length < 4 || !Directory.Exists(root)) return null;
            ReviewPlace r = new ReviewPlace { Root = root.TrimEnd('\\', '/'), top = Path.Combine(Program.FilesDir, Mark + Guid.NewGuid().ToString("N").Substring(0, 6)) };
            if (AgentPaths.IsInside(r.top, r.Root)) return null;
            r.Copy = Path.Combine(r.top, Path.GetFileName(r.Root));
            try
            {
                Sweep();
                List<string> dirs = new List<string>(), files = new List<string>();
                if (!Look(r.Root, dirs, files, ct)) return null;
                Directory.CreateDirectory(r.Copy);
                foreach (string d in dirs) Directory.CreateDirectory(r.Copy + d.Substring(r.Root.Length));
                foreach (string f in files)
                {
                    if (ct != null && ct.IsCancelled) break;
                    try { File.Copy(f, r.Copy + f.Substring(r.Root.Length), true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                return r;
            }
            catch (Exception) { r.Remove(); return null; }
        }

        static bool Look(string root, List<string> dirs, List<string> files, CancelToken ct)
        {
            Stack<string> todo = new Stack<string>();
            todo.Push(root);
            long bytes = 0;
            while (todo.Count > 0)
            {
                if (ct != null && ct.IsCancelled) return false;
                string d = todo.Pop();
                foreach (FileInfo f in new DirectoryInfo(d).GetFiles())
                {
                    bytes += f.Length;
                    files.Add(f.FullName);
                    if (files.Count > MostFiles || bytes > MostBytes) return false;
                }
                foreach (DirectoryInfo s in new DirectoryInfo(d).GetDirectories())
                {
                    if ((s.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    dirs.Add(s.FullName);
                    todo.Push(s.FullName);
                }
            }
            return true;
        }

        public string There(string text) { return Swap(text, Root, Copy); }

        public string Back(string text) { return Swap(text, Copy, Root); }

        static string Swap(string text, string from, string to)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string[] a = Forms(from), b = Forms(to);
            for (int i = 0; i < a.Length; i++)
            {
                string put = b[i];
                text = Regex.Replace(text, Regex.Escape(a[i]) + @"(?![\p{L}\p{N}_\-])", delegate { return put; }, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            return text;
        }

        static string[] Forms(string path)
        {
            string web = path.Replace('\\', '/');
            try { web = new Uri(path).AbsoluteUri.Substring("file:///".Length); } catch (Exception) { }
            return new[] { path.Replace("\\", "\\\\"), path, path.Replace('\\', '/'), web };
        }

        public void Remove()
        {
            Close(top);
            Delete(top);
        }

        static void Close(string folder)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            foreach (Process p in Process.GetProcesses())
                using (p)
                {
                    try
                    {
                        string exe = AppControl.ExePath(p.Id);
                        if (exe == null || !AgentPaths.IsInside(exe, folder)) continue;
                        p.Kill();
                        p.WaitForExit(2000);
                    }
                    catch (Exception) { }
                }
        }

        static void Delete(string folder)
        {
            for (int i = 0; i < 8; i++)
            {
                try
                {
                    if (!Directory.Exists(folder)) return;
                    foreach (string f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                        if ((File.GetAttributes(f) & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, FileAttributes.Normal);
                    Directory.Delete(folder, true);
                    return;
                }
                catch (Exception) { Thread.Sleep(250); }
            }
        }

        static void Sweep()
        {
            try
            {
                if (!Directory.Exists(Program.FilesDir)) return;
                foreach (string d in Directory.GetDirectories(Program.FilesDir, Mark + "*"))
                    if ((DateTime.UtcNow - Directory.GetCreationTimeUtc(d)).TotalHours > 2) { Close(d); Delete(d); }
            }
            catch (Exception) { }
        }
    }
}
