using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    class MoveFilesTool : AgentTool
    {
        const int Most = 20000;

        public override string Name { get { return "move_files"; } }
        public override string Description { get { return "Move, rename or copy files and folders, any number in one call. Nothing is overwritten (a second file of the same name gets a number) and the user can undo all of it, so sort and rename with this and not with commands. When you sort a folder for somebody, think of where they would look: by what things are for (bills, travel, CVs, photos by month) rather than by file type, and keep what the name of an old folder says (2023/taxes.pdf becomes taxes 2023.pdf)."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> moves = P("array", "Each {from, to}. from: a path or a pattern like *.pdf; the first entry that fits a file takes it. to: a folder (ends with /) or a new name. {year}, {month}, {day} (last changed), {name}, {ext} and {n} in to are filled in for every file");
                moves["items"] = Json.O("type", "object");
                return Obj("moves", moves, true,
                           "folder", P("string", "Where the paths start (default: the workspace)"), false,
                           "copy", P("boolean", ""), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string at = S(a, "folder");
            return (B(a, "copy", false) ? "Copy files" : "Move files") + (string.IsNullOrEmpty(at) ? "" : " in " + ReadFileTool.Short(at.TrimEnd('\\', '/')));
        }

        sealed class Step
        {
            public string From, To, Why;
            public bool Dir, Numbered;
        }

        static readonly Regex Slot = new Regex(@"\{(name|ext|year|month|day|n)\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool Wild(string s) { return s.IndexOf('*') >= 0 || s.IndexOf('?') >= 0; }

        static bool Same(string a, string b) { return string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }

        static bool There(string p) { return File.Exists(p) || Directory.Exists(p); }

        static string Own(string path, bool wild)
        {
            string n = System.IO.Path.GetFileName(path), e = System.IO.Path.GetExtension(n).ToLowerInvariant();
            if (n.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) || n.Equals("thumbs.db", StringComparison.OrdinalIgnoreCase)) return "Windows' own file for that folder";
            if (n.StartsWith("~$", StringComparison.Ordinal)) return "Office keeps it there while the document is open";
            if (wild && (e == ".crdownload" || e == ".part" || e == ".partial" || e == ".opdownload")) return "a download that isn't finished";
            try { if ((File.GetAttributes(path) & (FileAttributes.Hidden | FileAttributes.System)) == (FileAttributes.Hidden | FileAttributes.System)) return "a hidden system file"; } catch (Exception) { }
            return null;
        }

        static List<string> Files(string from, string start, List<Step> left, out string problem)
        {
            problem = null;
            List<string> l = new List<string>();
            string f = from.Replace('/', '\\');
            int deep = f.IndexOf("**", StringComparison.Ordinal), cut = f.LastIndexOf('\\');
            string dir = deep >= 0 ? f.Substring(0, deep) : cut >= 0 ? f.Substring(0, cut + 1) : "", last = cut >= 0 ? f.Substring(cut + 1) : f;
            if (Wild(dir)) { problem = "a pattern is allowed in the last part of from only, or ** before it"; return l; }
            if (last == "**") last = "*";
            string[] below = deep >= 0 ? f.Substring(deep + 2).Trim('\\').Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];
            string err, root = dir.Trim('\\').Length == 0 && !dir.StartsWith("\\") ? start : AgentPaths.Resolve(dir, start, out err);
            if (root == null || !Directory.Exists(root)) { problem = "there is no folder " + dir; return l; }
            Regex rx = ToolKit.Glob(last == "*.*" ? "*" : last, true);
            Action<string> look = null;
            look = delegate(string d)
            {
                bool fits = below.Length < 2 || Under(below, below.Length - 1, d.Substring(Math.Min(d.Length, root.TrimEnd('\\', '/').Length)).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries));
                foreach (string p in Directory.GetFiles(d))
                {
                    string n = System.IO.Path.GetFileName(p);
                    if (!fits || !rx.IsMatch(n)) continue;
                    string own = Own(p, true);
                    if (own == null) l.Add(p);
                    else if (!left.Exists(delegate(Step s) { return s.From == p; })) left.Add(new Step { From = p, Why = own });
                }
                if (deep >= 0) foreach (string s in Directory.GetDirectories(d)) if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) == 0 && l.Count < Most) look(s);
            };
            try { look(root); }
            catch (Exception e) { problem = e.Message; }
            l.Sort(StringComparer.OrdinalIgnoreCase);
            return l;
        }

        static bool Under(string[] want, int count, string[] have) { return Under(want, count, have, have.Length); }

        static bool Under(string[] want, int count, string[] have, int end)
        {
            if (count == 0) return true;
            if (want[count - 1] == "**")
            {
                for (int e = end; e >= 0; e--) if (Under(want, count - 1, have, e)) return true;
                return false;
            }
            return end > 0 && ToolKit.Glob(want[count - 1], true).IsMatch(have[end - 1]) && Under(want, count - 1, have, end - 1);
        }

        static bool Typed(string at, string from)
        {
            string e = System.IO.Path.GetExtension(at);
            if (e.Length < 2) return false;
            if (string.Equals(e, System.IO.Path.GetExtension(from), StringComparison.OrdinalIgnoreCase)) return true;
            if (!Regex.IsMatch(e, @"^\.[A-Za-z0-9]*[A-Za-z][A-Za-z0-9]*$") || Regex.IsMatch(e, @"^\.v\d+$", RegexOptions.IgnoreCase)) return false;
            if (e.Length <= 5) return true;
            try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(e)) return k != null; }
            catch (Exception) { return true; }
        }

        static string Fill(string to, string from, int n)
        {
            if (to.IndexOf('{') < 0) return to;
            DateTime at = DateTime.Now;
            try { at = Directory.Exists(from) ? Directory.GetLastWriteTime(from) : File.GetLastWriteTime(from); } catch (Exception) { }
            return Slot.Replace(to, delegate(Match m)
            {
                switch (m.Groups[1].Value.ToLowerInvariant())
                {
                    case "name": return System.IO.Path.GetFileNameWithoutExtension(from);
                    case "ext": return System.IO.Path.GetExtension(from).TrimStart('.');
                    case "year": return at.ToString("yyyy", CultureInfo.InvariantCulture);
                    case "month": return at.ToString("MM", CultureInfo.InvariantCulture);
                    case "day": return at.ToString("dd", CultureInfo.InvariantCulture);
                    default: return n.ToString(CultureInfo.InvariantCulture);
                }
            });
        }

        static string Free(string want, HashSet<string> taken, HashSet<string> leaving, bool dir, out bool numbered)
        {
            numbered = false;
            string at = want, folder = System.IO.Path.GetDirectoryName(want), ext = dir ? "" : System.IO.Path.GetExtension(want), stem = dir ? System.IO.Path.GetFileName(want) : System.IO.Path.GetFileNameWithoutExtension(want);
            for (int i = 2; taken.Contains(at) || (There(at) && !leaving.Contains(at)); i++) { at = System.IO.Path.Combine(folder, stem + " (" + i.ToString(CultureInfo.InvariantCulture) + ")" + ext); numbered = true; }
            return at;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            object given;
            List<object> asked = a.TryGetValue("moves", out given) ? given as List<object> : null;
            if (asked == null && given is string) asked = Json.TryParse((string)given) as List<object>;
            if (asked == null && S(a, "from") != null && S(a, "to") != null) asked = new List<object> { Json.O("from", S(a, "from"), "to", S(a, "to")) };
            if (asked == null || asked.Count == 0) return ToolOutcome.Fail("moves is required: a list of {from, to}");
            bool copy = B(a, "copy", false);
            string err, start = string.IsNullOrEmpty(S(a, "folder")) ? ctx.Workspace : AgentPaths.Resolve(S(a, "folder"), ctx.Workspace, out err);
            if (start == null || !Directory.Exists(start)) return ToolOutcome.Fail("folder not found: " + (start ?? S(a, "folder")) + ".");
            List<Step> steps = new List<Step>(), left = new List<Step>();
            HashSet<string> stay = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> from = new HashSet<string>(StringComparer.OrdinalIgnoreCase), to = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object one in asked)
            {
                string f = Json.Str(one, "from"), t = Json.Str(one, "to");
                if (string.IsNullOrEmpty(f) || string.IsNullOrEmpty(t)) return ToolOutcome.Fail("every entry in moves needs from and to");
                List<string> sources;
                bool wild = Wild(f);
                if (wild)
                {
                    string problem;
                    int kept = left.Count;
                    sources = Files(f, start, left, out problem);
                    if (problem != null) { left.Add(new Step { From = f, Why = problem }); continue; }
                    if (sources.Count == 0) { if (left.Count == kept) left.Add(new Step { From = f, Why = "no file fits this pattern" }); continue; }
                }
                else
                {
                    string full = AgentPaths.Resolve(f, start, out err);
                    if (f.Length != f.Trim().Length)
                        try { string kept = System.IO.Path.IsPathRooted(f) ? f : System.IO.Path.Combine(start, f); if (File.Exists(kept) || Directory.Exists(kept)) full = kept; } catch (Exception) { }
                    if (full == null || !There(full)) { left.Add(new Step { From = f, Why = "not found" }); continue; }
                    string own = File.Exists(full) ? Own(full, false) : null;
                    if (own != null) { left.RemoveAll(delegate(Step s) { return Same(s.From, full); }); left.Add(new Step { From = full, Why = own + ", so it stays" }); continue; }
                    sources = new List<string> { full.TrimEnd('\\', '/') };
                }
                int n = 0;
                foreach (string s in sources)
                {
                    if (from.Contains(s)) { if (!wild) left.Add(new Step { From = s, Why = "an entry before this one already takes it" }); continue; }
                    if (steps.Count >= Most) return ToolOutcome.Fail("that is more than " + Most + " files; do it in parts");
                    string named = Fill(t, s, ++n).Replace('/', '\\'), at = AgentPaths.Resolve(named, start, out err);
                    if (at == null) { left.Add(new Step { From = s, Why = "\"" + named + "\" isn't a path" }); continue; }
                    bool dir = Directory.Exists(s), folder = named.EndsWith("\\") || Directory.Exists(at) && !Same(at, s) || wild && System.IO.Path.GetFileName(t.Replace('/', '\\')).IndexOf('{') < 0;
                    at = at.TrimEnd('\\');
                    if (folder) at = System.IO.Path.Combine(at, System.IO.Path.GetFileName(s));
                    else if (!dir && !Typed(at, s)) at += System.IO.Path.GetExtension(s);
                    if (!copy && string.Equals(at, s, StringComparison.Ordinal)) { from.Add(s); stay.Add(s); continue; }
                    string no = dir && !copy ? DeleteFileTool.Protected(s) : null;
                    if (no == null && dir && !copy && (Same(s, ctx.Workspace) || AgentPaths.IsInside(ctx.Workspace, s))) no = "that folder holds the workspace";
                    if (no == null && dir && AgentPaths.IsInside(at, s)) no = "a folder can't go into itself";
                    if (no == null) no = (copy ? null : AgentPaths.WriteBlocked(s)) ?? AgentPaths.WriteBlocked(at);
                    if (no != null) { left.Add(new Step { From = s, Why = no }); continue; }
                    from.Add(s);
                    steps.Add(new Step { From = s, To = at, Dir = dir });
                }
            }
            HashSet<string> leaving = copy ? new HashSet<string>() : new HashSet<string>(from, StringComparer.OrdinalIgnoreCase);
            leaving.ExceptWith(stay);
            foreach (Step s in steps) { s.To = Free(s.To, to, leaving, s.Dir, out s.Numbered); to.Add(s.To); }
            if (steps.Count == 0) return ToolOutcome.Fail(left.Count == 0 ? "Every file is already where it should go." : "Nothing was " + (copy ? "copied" : "moved") + ". " + Reasons(left, start));
            string deny = Allowed(ctx, steps, copy, start);
            if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
            int files = 0, folders = 0;
            Dictionary<string, int> into = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<Step> done = new List<Step>(), wait = new List<Step>(steps);
            for (bool any = true; wait.Count > 0 && any; )
            {
                any = false;
                List<Step> again = new List<Step>();
                foreach (Step s in wait)
                {
                    if (ctx.Ct.IsCancelled) { s.Why = "stopped"; left.Add(s); continue; }
                    if (!Same(s.From, s.To) && There(s.To)) { again.Add(s); continue; }
                    try
                    {
                        Folder(ctx, System.IO.Path.GetDirectoryName(s.To));
                        if (copy) Copy(ctx, s.From, s.To);
                        else
                        {
                            if (s.Dir) Directory.Move(s.From, s.To); else File.Move(s.From, s.To);
                            ctx.Changes.Moved(s.From, s.To);
                            if (ctx.Session.ReadFiles.Remove(s.From)) ctx.Session.ReadFiles.Add(s.To);
                            if (ctx.Editor != null) ctx.Editor.FileChangedOnDisk(s.From);
                        }
                        done.Add(s);
                        any = true;
                        if (s.Dir) folders++; else files++;
                        string where = ToolKit.Rel(System.IO.Path.GetDirectoryName(s.To), start);
                        int had;
                        into.TryGetValue(where, out had);
                        into[where] = had + 1;
                    }
                    catch (Exception e) { s.Why = e.Message.Trim().TrimEnd('.'); left.Add(s); }
                }
                wait = again;
            }
            foreach (Step s in wait) { s.Why = "there is something else at " + s.To; left.Add(s); }
            string count = (files > 0 ? files + (files == 1 ? " file" : " files") : "") + (files > 0 && folders > 0 ? " and " : "") + (folders > 0 ? folders + (folders == 1 ? " folder" : " folders") : "");
            if (done.Count == 0) return ToolOutcome.Fail("Nothing was " + (copy ? "copied" : "moved") + ". " + Reasons(left, start));
            StringBuilder sb = new StringBuilder(copy ? "Copied " : "Moved ").Append(count).Append(" in ").Append(start).Append(done.Count <= 12 ? ":" : ", by folder:");
            if (done.Count <= 12) foreach (Step s in done) sb.Append("\n- ").Append(ToolKit.Rel(s.From, start)).Append(" \u2192 ").Append(ToolKit.Rel(s.To, start));
            else
            {
                List<string> names = new List<string>(into.Keys);
                names.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < names.Count && i < 60; i++) sb.Append("\n- ").Append(names[i]).Append(": ").Append(into[names[i]]);
                if (names.Count > 60) sb.Append("\n- and ").Append(names.Count - 60).Append(" more folders");
                List<Step> twice = done.FindAll(delegate(Step s) { return s.Numbered; });
                if (twice.Count > 0) sb.Append("\nThe name was taken, so these got a number: ").Append(string.Join(", ", twice.GetRange(0, Math.Min(12, twice.Count)).ConvertAll(delegate(Step s) { return ToolKit.Rel(s.To, start); }).ToArray())).Append(twice.Count > 12 ? " and " + (twice.Count - 12) + " more" : "").Append('.');
            }
            if (left.Count > 0) sb.Append("\nNot ").Append(copy ? "copied" : "moved").Append(": ").Append(Reasons(left, start));
            if (!copy) sb.Append(Rest(done, left));
            sb.Append("\nThe user can undo this with the link under your reply.");
            return ToolOutcome.Ok(sb.ToString(), count);
        }

        static string Rest(List<Step> done, List<Step> left)
        {
            Dictionary<string, int> dirs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Step s in done)
            {
                string d = System.IO.Path.GetDirectoryName(s.From);
                int n;
                dirs.TryGetValue(d, out n);
                dirs[d] = n + 1;
            }
            StringBuilder sb = new StringBuilder();
            List<string> empty = new List<string>();
            foreach (KeyValuePair<string, int> d in dirs)
            {
                if (!Directory.Exists(d.Key)) continue;
                try
                {
                    string[] files = Directory.GetFiles(d.Key), below = Directory.GetDirectories(d.Key);
                    if (files.Length == 0 && below.Length == 0) { empty.Add(d.Key); continue; }
                    if (d.Value < 4) continue;
                    List<string> names = new List<string>();
                    foreach (string f in files) if (!left.Exists(delegate(Step s) { return Same(s.From, f); }) && Own(f, false) == null) names.Add(System.IO.Path.GetFileName(f));
                    if (names.Count == 0) sb.Append("\nNo other files are left directly in ").Append(System.IO.Path.GetFileName(d.Key)).Append('.');
                    else if (names.Count <= 30) sb.Append("\nStill directly in ").Append(System.IO.Path.GetFileName(d.Key)).Append(": ").Append(string.Join(", ", names.ToArray())).Append('.');
                    else sb.Append("\n").Append(names.Count).Append(" files are still directly in ").Append(System.IO.Path.GetFileName(d.Key)).Append('.');
                }
                catch (Exception) { }
            }
            if (empty.Count > 0) sb.Append("\nEmpty now: ").Append(string.Join(", ", empty.GetRange(0, Math.Min(10, empty.Count)).ConvertAll(delegate(string d) { return System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(d) ?? "") + "\\" + System.IO.Path.GetFileName(d); }).ToArray())).Append('.');
            return sb.ToString();
        }

        static string Reasons(List<Step> l, string start)
        {
            List<string> s = new List<string>();
            for (int i = 0; i < l.Count && i < 15; i++) s.Add(ToolKit.Rel(l[i].From, start) + " (" + l[i].Why + ")");
            return string.Join("; ", s.ToArray()) + (l.Count > 15 ? " and " + (l.Count - 15) + " more" : "") + ".";
        }

        static string Allowed(ToolContext ctx, List<Step> steps, bool copy, string start)
        {
            bool outside = false;
            foreach (Step s in steps)
                foreach (string p in copy ? new[] { s.To } : new[] { s.From, s.To })
                {
                    if (AgentPaths.SensitiveReal(p) != null || AgentPaths.InProgram(p) && !AgentPaths.IsInside(p, ctx.Workspace))
                    {
                        string no = ctx.CheckWrite(p, copy ? "Copy a file" : "Move a file");
                        if (no != null) return no;
                    }
                    else if (!AgentPaths.IsInside(p, ctx.Workspace)) outside = true;
                }
            if (copy) foreach (Step s in steps) { string no = ctx.CheckRead(s.From); if (no != null) return no; }
            PermissionState ps = ctx.Session.Perms;
            bool guard = ps.Auto && ps.WebGuard && ps.Tainted;
            if (!outside || ps.Auto && !guard) return null;
            PermissionAsk k = new PermissionAsk();
            k.Kind = "write";
            k.Title = (copy ? "Copy " : "Move ") + (steps.Count == 1 ? ReadFileTool.Short(steps[0].From) : steps.Count + " files");
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < steps.Count && i < 40; i++) sb.Append(i > 0 ? "\n" : "").Append(ToolKit.Rel(steps[i].From, start)).Append("  \u2192  ").Append(ToolKit.Rel(steps[i].To, start));
            if (steps.Count > 40) sb.Append("\n... and ").Append(steps.Count - 40).Append(" more");
            k.Detail = sb.ToString();
            k.Where = start;
            k.Key = "move:" + start;
            k.Reason = (guard ? ps.HasRead + ", so changes outside the work folder need your OK. " : "") + "Nothing is overwritten, and you can undo it afterwards.";
            return ctx.Approve(k) ? null : "The user did not allow " + (copy ? "copying" : "moving") + " these files. Do not try another way; ask the user if you need it.";
        }

        static void Folder(ToolContext ctx, string dir)
        {
            if (string.IsNullOrEmpty(dir) || Directory.Exists(dir)) return;
            Folder(ctx, System.IO.Path.GetDirectoryName(dir));
            Directory.CreateDirectory(dir);
            ctx.Changes.MadeDir(dir);
        }

        static void Copy(ToolContext ctx, string from, string to)
        {
            if (!Directory.Exists(from)) { ctx.Changes.Before(to); File.Copy(from, to); return; }
            Folder(ctx, to);
            foreach (string f in Directory.GetFiles(from)) Copy(ctx, f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f)));
            foreach (string d in Directory.GetDirectories(from)) if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0) Copy(ctx, d, System.IO.Path.Combine(to, System.IO.Path.GetFileName(d)));
        }
    }
}
