using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Accessibility;
using Microsoft.Win32;

namespace MinGent
{
    static class MemoryStore
    {
        static readonly object gate = new object();
        public const int MaxChars = 12000;

        public static string FilePath { get { return Path.Combine(Program.DataDir ?? Path.GetTempPath(), "memory.md"); } }

        public static List<string> Load()
        {
            List<string> l = new List<string>();
            lock (gate)
            {
                try
                {
                    string tmp = FilePath + ".tmp";
                    if (File.Exists(tmp) && (!File.Exists(FilePath) || new FileInfo(FilePath).Length == 0 || File.ReadAllText(FilePath, Encoding.UTF8).Trim('\0', ' ', '\r', '\n').Length == 0))
                        SecureFile.Replace(tmp, FilePath);
                    if (!File.Exists(FilePath)) return l;
                    foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        string t = raw.Trim();
                        if (Points.IsMatch(t)) t = Points.Replace(t, "").Trim();
                        else if (t.StartsWith("#") || t.Length == 0) continue;
                        if (t.Length > 0) l.Add(t);
                    }
                }
                catch { }
            }
            return l;
        }

        public static string Save(List<string> items)
        {
            if (Program.Erased) return null;
            lock (gate)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                    StringBuilder sb = new StringBuilder();
                    sb.Append("# What the Mingent assistant remembers about you and this PC\r\n");
                    sb.Append("# One fact per line. You can edit or delete lines; the agent reads this file at the start of every chat.\r\n\r\n");
                    foreach (string i in items) sb.Append("- ").Append(i.Replace("\r", " ").Replace("\n", " ").Trim()).Append("\r\n");
                    string tmp = FilePath + ".tmp";
                    if (File.Exists(tmp)) SecureFile.Erase(tmp);
                    SecureFile.WriteAll(tmp, sb.ToString());
                    SecureFile.Replace(tmp, FilePath);
                    return null;
                }
                catch (Exception ex) { return ex.Message; }
            }
        }

        static readonly Regex Points = new Regex(@"^\s*(?:[-*\u2022\u2013]\s+)+", RegexOptions.CultureInvariant);
        static readonly Regex Ends = new Regex(@"(?<=[\p{Ll}\p{Nd})\u2019'""]{2}[.!?])\s+(?=\p{Lu})(?!(?:It|Its|They|Their|He|She|His|Her|This|That|These|Those|There|Then|Also|But|And|So|Se|Sen|Ne|H\u00e4n|T\u00e4m\u00e4|Er|Sie|Es|Das|Il|Elle|Den|Det)\b)", RegexOptions.CultureInvariant);

        public static List<string> Apart(string text)
        {
            List<string> l = new List<string>();
            foreach (string line in (text ?? "").Replace("\r", "\n").Split('\n'))
                foreach (string part in Ends.Split(Points.Replace(line, "")))
                {
                    string p = part.Trim();
                    if (p.EndsWith(".", StringComparison.Ordinal) && !Regex.IsMatch(p, @"\.\S*\.$")) p = p.Substring(0, p.Length - 1);
                    if (p.Length > 0) l.Add(p);
                }
            return l;
        }

        public static int CountPresent(List<string> facts)
        {
            if (facts == null || facts.Count == 0) return 0;
            int n = 0;
            foreach (string i in Load())
                foreach (string f in facts)
                    if (string.Equals(i, f, StringComparison.OrdinalIgnoreCase)) { n++; break; }
            return n;
        }

        public static int Forget(List<string> facts)
        {
            if (facts == null || facts.Count == 0) return 0;
            lock (gate)
            {
                List<string> items = Load();
                int before = items.Count;
                items.RemoveAll(delegate (string i)
                {
                    foreach (string f in facts) if (string.Equals(i, f, StringComparison.OrdinalIgnoreCase)) return true;
                    return false;
                });
                int removed = before - items.Count;
                if (removed > 0 && Save(items) != null) return 0;
                return removed;
            }
        }

        public static string RawText()
        {
            try { return File.Exists(FilePath) ? File.ReadAllText(FilePath, Encoding.UTF8) : ""; } catch { return ""; }
        }

        public static string SaveRaw(string text)
        {
            List<string> items = new List<string>();
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string t = raw.Trim();
                if (t.StartsWith("#") || t.Length == 0) continue;
                t = Points.Replace(t, "").Trim(' ', '\u2022');
                if (t.Length > 0) items.Add(t.Length > 400 ? t.Substring(0, 400) : t);
            }
            return Save(items);
        }

        public static string ForPrompt(int maxChars)
        {
            List<string> items = Load();
            if (items.Count == 0) return null;
            StringBuilder sb = new StringBuilder();
            int i = items.Count - 1;
            for (; i >= 0; i--)
            {
                string line = "- " + items[i] + "\n";
                if (sb.Length + line.Length > maxChars) break;
                sb.Insert(0, line);
            }
            if (i >= 0) sb.Insert(0, i == 0 ? "(One older fact doesn't fit here. memory with action list shows all.)\n" : "(" + (i + 1) + " older facts don't fit here. memory with action list shows all.)\n");
            return sb.ToString();
        }
    }

    static class SecureFile
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, out FileInfoByHandle info);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct FileInfoByHandle
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        static bool SharedData(FileStream fs)
        {
            try
            {
                FileInfoByHandle info;
                return GetFileInformationByHandle(fs.SafeFileHandle, out info) && info.Links > 1;
            }
            catch { return false; }
        }

        public static bool Erase(string path)
        {
            if (string.IsNullOrEmpty(path)) return true;
            FileAttributes at;
            try { at = File.GetAttributes(path); }
            catch (FileNotFoundException) { return true; }
            catch (DirectoryNotFoundException) { return true; }
            catch { return false; }
            if ((at & FileAttributes.Directory) != 0) return false;
            if ((at & FileAttributes.ReparsePoint) != 0)
            {
                try { File.Delete(path); } catch { }
                return !File.Exists(path);
            }
            try { if ((at & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, at & ~FileAttributes.ReadOnly); } catch { }
            bool opened = false, shared = false;
            foreach (FileShare share in new FileShare[] { FileShare.None, FileShare.ReadWrite | FileShare.Delete })
            {
                try
                {
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Write, share, 65536, FileOptions.WriteThrough))
                    {
                        shared = SharedData(fs);
                        if (!shared) Overwrite(fs);
                    }
                    opened = true;
                    break;
                }
                catch (FileNotFoundException) { return true; }
                catch (DirectoryNotFoundException) { return true; }
                catch { }
            }
            if (!opened) return false;
            if (!shared)
            {
                string anon = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N").Substring(0, 12));
                bool moved = false;
                try { File.Move(path, anon); moved = true; } catch { }
                if (moved)
                {
                    try { File.Delete(anon); } catch { }
                    if (!File.Exists(anon)) return true;
                    try { File.Move(anon, path); } catch { }
                    return false;
                }
            }
            try { File.Delete(path); } catch { }
            return !File.Exists(path);
        }

        static void Overwrite(FileStream fs)
        {
            long len = fs.Length;
            byte[] noise = new byte[65536];
            long done = 0;
            using (System.Security.Cryptography.RandomNumberGenerator rng = System.Security.Cryptography.RandomNumberGenerator.Create())
            {
                while (done < len)
                {
                    rng.GetBytes(noise);
                    int n = (int)Math.Min(noise.Length, len - done);
                    fs.Write(noise, 0, n);
                    done += n;
                }
            }
            fs.Flush(true);
            fs.SetLength(0);
            fs.Flush(true);
        }

        public static void WriteAll(string path, string text)
        {
            byte[] data = new UTF8Encoding(false).GetBytes(text ?? "");
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 65536, FileOptions.WriteThrough))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush(true);
            }
        }

        public static void Replace(string tmp, string target)
        {
            if (File.Exists(target) && !Erase(target))
            {
                File.Copy(tmp, target, true);
                Erase(tmp);
                return;
            }
            File.Move(tmp, target);
        }
    }

    class MemoryTool : AgentTool
    {
        public override string Name { get { return "memory"; } }
        public override string Description { get { return "Your long-term memory about this user and their PC, kept across chats and shown to you at the start of each. add saves lasting facts you learned (hardware, installed tools, project locations, how the user likes things done) as bullet points: one thing each, short and specific, several at once with facts; never passwords or keys. remove deletes an outdated one."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> act = P("string", "add, remove or list");
                act["enum"] = Json.A("add", "remove", "list");
                Dictionary<string, object> many = P("array", "Several facts at once");
                many["items"] = Json.O("type", "string");
                return Obj("action", act, true, "fact", P("string", "One fact, like: Prefers metric units. Or part of the text of the one to remove"), false, "facts", many, false);
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            string act = (S(a, "action") ?? "list").ToLowerInvariant();
            return act == "add" ? "Remember: " + Clip(S(a, "fact") ?? string.Join(", ", Several(a).ToArray()), 60) : act == "remove" ? "Forget: " + Clip(S(a, "fact"), 60) : "Check memory";
        }

        static string Clip(string s, int n) { s = (s ?? "").Replace('\n', ' '); return s.Length > n ? s.Substring(0, n) + "\u2026" : s; }

        static List<string> Several(Dictionary<string, object> a)
        {
            List<string> l = new List<string>();
            foreach (object o in Json.List(a, "facts") ?? new List<object>()) if (o is string && ((string)o).Trim().Length > 0) l.Add((string)o);
            return l;
        }

        static readonly Regex Secretish = new Regex(@"(?i)(password|passwd|pwd|secret|api[_ -]?key|token|bearer|sk-[a-z0-9]{8,}|private key|-----BEGIN|\b[A-Za-z0-9+/]{40,}={0,2}\b)", RegexOptions.CultureInvariant);

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string act = (S(a, "action") ?? "list").Trim().ToLowerInvariant();
            string fact = (S(a, "fact") ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            List<string> items = MemoryStore.Load(), given = new List<string>();
            foreach (string s in Several(a)) given.AddRange(MemoryStore.Apart(s));
            if (act == "add") given.InsertRange(0, MemoryStore.Apart(S(a, "fact") ?? ""));
            if (act == "list")
            {
                if (items.Count == 0) return ToolOutcome.Ok("Memory is empty.", "empty");
                StringBuilder sb = new StringBuilder();
                foreach (string i in items) sb.Append("- ").Append(i).Append('\n');
                return ToolOutcome.Ok(sb.ToString(), items.Count + (items.Count == 1 ? " fact" : " facts"));
            }
            if (fact.Length == 0 && (act != "add" || given.Count == 0)) return ToolOutcome.Fail("fact is required");
            if (act == "add")
            {
                foreach (string g in given)
                {
                    if (g.Length > 400) return ToolOutcome.Fail("keep each fact under 400 characters");
                    if (Secretish.IsMatch(g)) return ToolOutcome.Fail("this looks like it contains a password, key or token; secrets are never saved to memory");
                }
                given.RemoveAll(delegate(string g) { return items.Exists(delegate(string i) { return string.Equals(i, g, StringComparison.OrdinalIgnoreCase); }); });
                if (given.Count == 0) return ToolOutcome.Ok("Already remembered.", "already known");
                fact = string.Join("\n", given.ToArray());
                string deny = Guard(ctx, "Save to memory", fact);
                if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
                items.AddRange(given);
                int total = 0;
                foreach (string i in items) total += i.Length + 3;
                while (total > MemoryStore.MaxChars && items.Count > 1) { total -= items[0].Length + 3; items.RemoveAt(0); }
                string err = MemoryStore.Save(items);
                if (err != null) return ToolOutcome.Fail("could not save the memory file: " + err);
                if (ctx.Session != null) lock (ctx.Session.Remembered) foreach (string g in given) if (!ctx.Session.Remembered.Contains(g)) ctx.Session.Remembered.Add(g);
                return ToolOutcome.Ok("Saved to memory:\n- " + string.Join("\n- ", given.ToArray()), "saved");
            }
            if (act == "remove")
            {
                int idx = -1;
                for (int i = 0; i < items.Count; i++) if (items[i].IndexOf(fact, StringComparison.OrdinalIgnoreCase) >= 0) { idx = i; break; }
                if (idx < 0) return ToolOutcome.Fail("no remembered fact contains \"" + fact + "\"");
                string deny = Guard(ctx, "Remove from memory", items[idx]);
                if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
                string removed = items[idx];
                items.RemoveAt(idx);
                string err = MemoryStore.Save(items);
                if (err != null) return ToolOutcome.Fail("could not save the memory file: " + err);
                if (ctx.Session != null) lock (ctx.Session.Remembered) ctx.Session.Remembered.Remove(removed);
                return ToolOutcome.Ok("Removed from memory: " + removed, "removed");
            }
            return ToolOutcome.Fail("action must be add, remove or list");
        }

        static string Guard(ToolContext ctx, string title, string fact)
        {
            PermissionState ps = ctx.Session.Perms;
            bool tainted = ps.WebGuard && ps.Tainted;
            if (ps.Auto && !tainted) return null;
            PermissionAsk ask = new PermissionAsk();
            ask.Kind = "memory";
            ask.Title = title;
            ask.Detail = fact;
            ask.Key = tainted ? "" : "memory";
            ask.Reason = tainted ? ps.HasRead + ", so changes to the agent's long-term memory need your OK." : "The agent keeps this in its memory for future chats (Settings > Memory shows all of it).";
            return ctx.Approve(ask) ? null : "The user did not allow changing the memory.";
        }
    }

    class ScheduleTaskTool : AgentTool
    {
        public override string Name { get { return "schedule_task"; } }
        public override string Description { get { return "Scheduled tasks: jobs Mingent starts by itself at a set time, each in a new chat that can't see this one, so write prompt as a complete instruction. A run remembers nothing of the one before: when it has to know what is new since then, let it keep a small file in its folder and compare with that, so that nothing gets lost over a weekend or while the PC was off. Use it when the user asks for something to be done later or regularly. Mingent asks the user before it saves a change."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> act = P("string", "What to do");
                act["enum"] = Json.A("add", "change", "remove", "list");
                Dictionary<string, object> rep = P("string", "How often");
                rep["enum"] = Json.A("daily", "weekdays", "weekly", "monthly", "once");
                return Obj("action", act, true, "name", P("string", "An existing one for change and remove"), false, "prompt", P("string", ""), false,
                    "repeat", rep, false, "time", P("string", "Such as 08:30"), false, "day", P("string", "weekly: weekday; monthly: 1-31; once: like 2026-12-24"), false,
                    "folder", P("string", "Work folder (default: the task's own)"), false, "on", P("boolean", "false pauses it"), false);
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            string act = (S(a, "action") ?? "list").Trim().ToLowerInvariant(), n = (S(a, "name") ?? "").Replace('\n', ' ').Trim();
            if (n.Length > 40) n = n.Substring(0, 40) + "\u2026";
            return act == "add" ? "Schedule a task: " + n : act == "change" ? "Change the scheduled task " + n : act == "remove" ? "Remove the scheduled task " + n : "List the scheduled tasks";
        }

        static string Line(ScheduledTask t, DateTime now)
        {
            DateTime next = t.On ? Schedule.Next(t, t.LastRun > t.Created ? t.LastRun : t.Created) : DateTime.MaxValue;
            if (next != DateTime.MaxValue && next < now) next = now;
            string p = t.Prompt.Replace("\r", "").Replace("\n", " ").Trim();
            return "- \"" + t.Name + "\": " + Schedule.When(t) + (t.On ? "" : ", paused") + (next == DateTime.MaxValue ? (t.On ? ", no run left" : "") : ", next run " + next.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) +
                   (string.IsNullOrEmpty(t.Folder) ? "" : ", in " + t.Folder) + ". It does: " + (p.Length > 300 ? p.Substring(0, 300) + "..." : p) + "\n";
        }

        static ScheduledTask Find(List<ScheduledTask> tasks, string name, out string wrong)
        {
            wrong = null;
            foreach (ScheduledTask t in tasks) if (string.Equals(t.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)) return t;
            List<ScheduledTask> hits = new List<ScheduledTask>();
            foreach (ScheduledTask t in tasks) if (t.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) hits.Add(t);
            if (hits.Count == 1) return hits[0];
            StringBuilder sb = new StringBuilder();
            foreach (ScheduledTask t in hits.Count > 1 ? hits : tasks) sb.Append(sb.Length > 0 ? ", " : "").Append('"').Append(t.Name).Append('"');
            wrong = hits.Count > 1 ? "Several scheduled tasks match \"" + name + "\": " + sb + ". Use the full name." : tasks.Count == 0 ? "There are no scheduled tasks yet." : "No scheduled task is named \"" + name + "\". The tasks are: " + sb + ".";
            return null;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string act = (S(a, "action") ?? "list").Trim().ToLowerInvariant();
            DateTime now = DateTime.Now;
            List<ScheduledTask> tasks = Schedule.Load();
            if (act == "list")
            {
                if (tasks.Count == 0) return ToolOutcome.Ok("There are no scheduled tasks.", "none");
                StringBuilder sb = new StringBuilder("It is " + now.ToString("dddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " on this PC.\n");
                foreach (ScheduledTask each in tasks) sb.Append(Line(each, now));
                return ToolOutcome.Ok(sb.ToString(), tasks.Count + (tasks.Count == 1 ? " task" : " tasks"));
            }
            if (act != "add" && act != "change" && act != "remove") return ToolOutcome.Fail("action must be add, change, remove or list");
            string name = Regex.Replace((S(a, "name") ?? "").Replace("\r", " ").Replace("\n", " "), @"\s+", " ").Trim();
            if (name.Length == 0) return ToolOutcome.Fail("name is required");
            if (name.Length > 60) return ToolOutcome.Fail("keep the name under 60 characters");
            string wrong;
            ScheduledTask was = Find(tasks, name, out wrong);
            if (act == "add" && was != null && string.Equals(was.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)) return ToolOutcome.Fail("A scheduled task named \"" + was.Name + "\" already exists. Change it with action \"change\", or pick another name.");
            if (act == "add") was = null;
            else if (was == null) return ToolOutcome.Fail(wrong);
            if (act == "add" && tasks.Count >= Schedule.Most) return ToolOutcome.Fail("There is room for " + Schedule.Most + " scheduled tasks, and all are in use. The user can delete one under Scheduled, in the list on the left.");
            ScheduledTask t = was != null ? was.Copy() : new ScheduledTask();
            PermissionState ps = ctx.Session.Perms;
            PermissionAsk ask = new PermissionAsk();
            ask.Kind = "schedule";
            ask.Prose = true;
            ask.AllowRemember = false;
            ask.Category = "";
            if (act != "remove")
            {
                if (was == null) t.Name = name;
                string prompt = (S(a, "prompt") ?? "").Replace("\r\n", "\n").Trim();
                if (prompt.Length > 4000) return ToolOutcome.Fail("keep the prompt under 4000 characters");
                if (prompt.Length > 0) t.Prompt = prompt;
                string repeat = (S(a, "repeat") ?? "").Trim().ToLowerInvariant();
                if (repeat.Length > 0)
                {
                    if (Array.IndexOf(Schedule.Kinds, repeat) < 0) return ToolOutcome.Fail("repeat must be daily, weekdays, weekly, monthly or once");
                    t.Kind = repeat;
                }
                else if (was == null) return ToolOutcome.Fail("repeat is required: daily, weekdays, weekly, monthly or once");
                string time = (S(a, "time") ?? "").Trim();
                int hour, minute;
                if (time.Length > 0)
                {
                    if (!Schedule.TryTime(time, out hour, out minute)) return ToolOutcome.Fail("time is a time of day such as 08:00 or 17:30");
                    t.Hour = hour;
                    t.Minute = minute;
                }
                else if (was == null) return ToolOutcome.Fail("time is required, such as 08:00");
                string day = (S(a, "day") ?? "").Trim();
                bool needsDay = t.Kind == ScheduledTask.Weekly || t.Kind == ScheduledTask.Monthly || t.Kind == ScheduledTask.Once;
                if (day.Length > 0 || (needsDay && (was == null || was.Kind != t.Kind)))
                {
                    string bad = Schedule.SetDay(t, day);
                    if (bad != null) return ToolOutcome.Fail(bad.Replace("Day is", "day is") + " It is " + now.ToString("dddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " on this PC.");
                }
                if (a != null && a.ContainsKey("folder"))
                {
                    string folder = (S(a, "folder") ?? "").Trim();
                    if (folder.Length > 0 && ctx.Cfg.WorkspaceIsDefault && WorkFolders.Same(folder, ctx.Workspace) && WorkFolders.CountFiles(ctx.Workspace) <= 0) folder = "";
                    if (folder.Length > 0)
                    {
                        string clean = WorkFolders.Clean(folder);
                        string no = WorkFolders.Check(folder);
                        if (clean == null || no != null) return ToolOutcome.Fail("The folder can't be used for a scheduled task: " + (no ?? "Mingent can't use that as a folder."));
                        folder = clean;
                    }
                    t.Folder = folder;
                }
                if (a != null && a.ContainsKey("on")) t.On = B(a, "on", true);
                else if (was == null) t.On = true;
                bool moved = was == null || was.Kind != t.Kind || was.Hour != t.Hour || was.Minute != t.Minute || was.Day != t.Day || was.Date != t.Date || (t.On && !was.On);
                if (moved && t.Kind == ScheduledTask.Once) t.LastRun = DateTime.MinValue;
                string check = Schedule.Check(t, moved ? now : DateTime.MinValue);
                if (check != null) return ToolOutcome.Fail(check + " It is " + now.ToString("dddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " on this PC.");
                if (moved) t.Created = now;
                ask.Title = was == null ? "Schedule a task: " + t.Name : "Change the scheduled task \"" + t.Name + "\"";
                ask.Summary = Schedule.When(t) + (t.On ? "" : " (paused)") + (string.IsNullOrEmpty(t.Folder) ? "" : ", in " + t.Folder);
                ask.Detail = t.Prompt;
                ask.Reason = "Mingent will start this task by itself at that time, in a new chat, and do what is written here. Scheduled, in the list on the left, shows all tasks.";
            }
            else
            {
                ask.Title = "Remove the scheduled task \"" + was.Name + "\"";
                ask.Summary = Schedule.When(was);
                ask.Detail = was.Prompt;
                ask.Reason = "The task will no longer run.";
            }
            if (ps.WebGuard && ps.Tainted) ask.Reason += " " + ps.HasRead + " (" + ps.TaintSource + "), so make sure " + ps.Planter + " didn't slip in this request.";
            ask.Key = "schedule:" + act + ":" + (was != null ? was.Id : name.ToLowerInvariant()) + ":" + (t.Prompt + "|" + Schedule.When(t) + "|" + t.On + "|" + t.Folder).GetHashCode().ToString(CultureInfo.InvariantCulture);
            if (!ctx.Approve(ask))
            {
                ToolOutcome d = ToolOutcome.Fail("The user did not allow this change to the scheduled tasks. Don't set it up another way; ask the user what they want instead.");
                d.Denied = true;
                d.Summary = "Not allowed";
                return d;
            }
            tasks = Schedule.Load();
            int at = was == null ? -1 : tasks.FindIndex(delegate (ScheduledTask x) { return x.Id == was.Id; });
            if (was != null && at < 0) return ToolOutcome.Fail("The task \"" + was.Name + "\" is no longer there; it was removed in the meantime.");
            if (act == "remove") tasks.RemoveAt(at);
            else if (was == null)
            {
                if (tasks.Count >= Schedule.Most) return ToolOutcome.Fail("There is room for " + Schedule.Most + " scheduled tasks, and all are in use.");
                t.Id = Guid.NewGuid().ToString("N");
                tasks.Add(t);
            }
            else
            {
                if (tasks[at].LastRun > t.LastRun && t.LastRun != DateTime.MinValue) t.LastRun = tasks[at].LastRun;
                tasks[at] = t;
            }
            if (!Schedule.Save(tasks)) return ToolOutcome.Fail("Mingent could not save the scheduled tasks.");
            if (act == "remove") return ToolOutcome.Ok("Removed the scheduled task \"" + was.Name + "\".", "Removed");
            return ToolOutcome.Ok((was == null ? "Scheduled. " : "Changed. ") + Line(t, now).Substring(2).TrimEnd() + "\nIt runs only while Mingent is open, and waits until the user is not in the middle of something. The user can change it under Scheduled, in the list on the left.", was == null ? "Scheduled" : "Changed");
        }
    }

    class SystemInfoTool : AgentTool
    {
        public override string Name { get { return "system_info"; } }
        public override string Description { get { return "Describe this PC without running anything: Windows version, CPU, memory, graphics cards, disks, screens, the shell and the installed developer tools."; } }
        public override Dictionary<string, object> Schema { get { return Obj(); } }
        public override string Label(Dictionary<string, object> a) { return "Look at this PC's setup"; }

        static readonly string[] Tools = { "python", "py", "pip", "node", "npm", "npx", "pnpm", "yarn", "bun", "deno", "git", "gh", "dotnet", "java", "javac", "mvn", "gradle", "go", "cargo", "rustc", "gcc", "g++", "clang", "cl", "cmake", "make", "ninja", "msbuild", "docker", "wsl", "code", "cursor", "pwsh", "winget", "choco", "scoop", "conda", "uv", "ffmpeg", "php", "ruby", "perl", "lua", "lms", "ollama", "nvidia-smi" };

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                Version v = Environment.OSVersion.Version;
                string display = "";
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                        if (k != null)
                        {
                            string product = k.GetValue("ProductName") as string ?? "";
                            if (v.Build >= 22000) product = product.Replace("Windows 10", "Windows 11");
                            display = product + " " + (k.GetValue("DisplayVersion") as string ?? "") + " (build " + v.Build + ")";
                        }
                }
                catch { }
                sb.Append("Windows: ").Append(display.Length > 0 ? display : Environment.OSVersion.VersionString).Append(Environment.Is64BitOperatingSystem ? ", 64-bit" : ", 32-bit").Append('\n');
                sb.Append("User: ").Append(Environment.UserName).Append(", language ").Append(CultureInfo.CurrentUICulture.Name).Append(", time zone ").Append(TimeZoneInfo.Local.Id).Append('\n');
            }
            catch { }
            try
            {
                string cpu = "";
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                    if (k != null) cpu = (k.GetValue("ProcessorNameString") as string ?? "").Trim();
                sb.Append("CPU: ").Append(cpu.Length > 0 ? cpu : "unknown").Append(", ").Append(Environment.ProcessorCount).Append(" logical cores\n");
            }
            catch { }
            long ram = Hardware.RamBytes;
            if (ram > 0) sb.Append("Memory: ").Append(ModelCatalog.Size(ram)).Append('\n');
            try
            {
                foreach (GpuInfo g in Hardware.Gpus())
                    sb.Append("Graphics: ").Append(g.Name).Append(g.VramBytes > 0 ? ", " + ModelCatalog.Size(g.VramBytes) + " VRAM" : "").Append(g.DriverVersion.Length > 0 ? ", driver " + g.DriverVersion : "").Append('\n');
            }
            catch { }
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    sb.Append("Disk ").Append(d.Name).Append(' ').Append(ModelCatalog.Size(d.AvailableFreeSpace)).Append(" free of ").Append(ModelCatalog.Size(d.TotalSize)).Append('\n');
                }
            }
            catch { }
            try
            {
                foreach (Screen s in Screen.AllScreens)
                    sb.Append("Screen: ").Append(s.Bounds.Width).Append('x').Append(s.Bounds.Height).Append(s.Primary ? " (primary)" : "").Append('\n');
            }
            catch { }
            sb.Append("Shell for commands: ").Append(Shell.PowerShellName).Append(" (").Append(Shell.PowerShellExe).Append(")\n");
            sb.Append("Home: ").Append(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)).Append('\n');
            sb.Append("Workspace: ").Append(ctx.Workspace).Append('\n');
            sb.Append("Developer tools on PATH:\n");
            Dictionary<string, string> found = OnPath();
            int n = 0;
            foreach (string t in Tools)
            {
                string p;
                if (!found.TryGetValue(t, out p)) continue;
                if (StoreShortcut(p)) continue;
                if (NoSdk(t, p)) p += " (only runs finished programs: there is no SDK, so it can't build)";
                sb.Append("  ").Append(t).Append(": ").Append(p).Append('\n');
                n++;
            }
            if (n == 0) sb.Append("  (none of the common ones)\n");
            string csc = Native.CSharpCompiler();
            if (csc != null) sb.Append("C# 5 compiler that comes with Windows (.NET Framework, also for programs with a window): ").Append(csc).Append('\n');
            List<string> missing = new List<string>();
            foreach (string t in Key) { string p; if (!found.TryGetValue(t, out p)) missing.Add(t); else if (StoreShortcut(p)) missing.Add(t + " (only a Microsoft Store shortcut)"); }
            if (missing.Count > 0) sb.Append("Not found on PATH: ").Append(string.Join(", ", missing.ToArray())).Append('\n');
            return ToolOutcome.Ok(sb.ToString(), n + " tools found");
        }

        static readonly string[] Key = { "python", "node", "git", "dotnet", "java", "go", "cargo" };

        static readonly object scanLock = new object();
        static string scannedPath;
        static DateTime scannedAt;
        static Dictionary<string, string> scanned;

        public static Dictionary<string, string> OnPath()
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            lock (scanLock)
                if (scanned != null && scannedPath == path && (DateTime.UtcNow - scannedAt).TotalMinutes < 2)
                    return new Dictionary<string, string>(scanned, StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] exts = { ".exe", ".cmd", ".bat", ".ps1" };
            foreach (string dir in path.Split(';'))
            {
                string d = dir.Trim().Trim('"');
                if (!LocalFolder(d)) continue;
                foreach (string t in Tools)
                {
                    if (found.ContainsKey(t)) continue;
                    foreach (string e in exts)
                    {
                        try
                        {
                            string p = Path.Combine(d, t + e);
                            if (File.Exists(p)) { found[t] = p; break; }
                        }
                        catch { }
                    }
                }
            }
            lock (scanLock) { scanned = found; scannedPath = path; scannedAt = DateTime.UtcNow; }
            return new Dictionary<string, string>(found, StringComparer.OrdinalIgnoreCase);
        }

        static bool LocalFolder(string d)
        {
            if (d.Length == 0) return false;
            bool drive = d.Length >= 3 && char.IsLetter(d[0]) && d[1] == ':' && (d[2] == '\\' || d[2] == '/');
            if (!drive && !(Path.DirectorySeparatorChar == '/' && d[0] == '/')) return false;
            try
            {
                if (drive && new DriveInfo(d.Substring(0, 1)).DriveType == DriveType.Network) return false;
                return Directory.Exists(d);
            }
            catch { return false; }
        }

        public static bool StoreShortcut(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Replace('/', '\\').IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) < 0) return false;
            string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (name != "python" && name != "python3") return false;
            try
            {
                string dir = Path.GetDirectoryName(path);
                foreach (string d in Directory.GetDirectories(dir))
                    if (Path.GetFileName(d).StartsWith("PythonSoftwareFoundation.", StringComparison.OrdinalIgnoreCase)) return false;
                foreach (string f in Directory.GetFiles(dir))
                    if (Regex.IsMatch(Path.GetFileName(f), @"^(python3\.\d+|py|pyw|pymanager|pip\d*(\.\d+)?)\.exe$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return false;
                return true;
            }
            catch { return false; }
        }

        static bool NoSdk(string tool, string path)
        {
            if (tool != "dotnet") return false;
            try
            {
                string sdk = Path.Combine(Path.GetDirectoryName(path), "sdk");
                return Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase) && !(Directory.Exists(sdk) && Directory.GetDirectories(sdk).Length > 0);
            }
            catch (Exception) { return false; }
        }

        public static bool HasPython()
        {
            Dictionary<string, string> found = OnPath();
            foreach (string t in new string[] { "python", "py" })
            {
                string p;
                if (found.TryGetValue(t, out p) && !StoreShortcut(p)) return true;
            }
            return false;
        }

        public static string PathLine()
        {
            Dictionary<string, string> found = OnPath();
            List<string> have = new List<string>(), missing = new List<string>();
            foreach (string t in Tools)
            {
                string p;
                if (found.TryGetValue(t, out p) && !StoreShortcut(p)) have.Add(NoSdk(t, p) ? t + " (runs programs, no SDK to build with)" : t);
            }
            foreach (string t in Key)
            {
                string p;
                if (!found.TryGetValue(t, out p)) missing.Add(t);
                else if (StoreShortcut(p)) missing.Add(t + " (only a Microsoft Store shortcut)");
            }
            StringBuilder sb = new StringBuilder("Developer tools on PATH: ");
            sb.Append(have.Count > 0 ? string.Join(", ", have.ToArray()) : "none of the common ones").Append('.');
            if (missing.Count > 0) sb.Append(" Not on PATH: ").Append(string.Join(", ", missing.ToArray())).Append('.');
            return sb.ToString();
        }
    }

    class KeyPress
    {
        public string Key = "", Code = "", Text, Label = "";
        public int Vk, Location;
        public bool Keypad, Extended, Printable;
        public char Char;
        public bool Ctrl, Shift, Alt, Win;
        public List<KeyPress> With;
        public int CdpModifiers { get { return (Alt ? 1 : 0) | (Ctrl ? 2 : 0) | (Win ? 4 : 0) | (Shift ? 8 : 0); } }
    }

    static class KeyCombo
    {
        static readonly Dictionary<string, string[]> Named = new Dictionary<string, string[]>(StringComparer.Ordinal);
        static readonly Dictionary<string, char> Marks = new Dictionary<string, char>(StringComparer.Ordinal);
        const string Shifted = "~!@#$%^&*()_+{}|:\"<>?", Unshifted = "`1234567890-=[]\\;',./";
        static readonly string[] PunctCodes = { "Backquote", "Digit1", "Digit2", "Digit3", "Digit4", "Digit5", "Digit6", "Digit7", "Digit8", "Digit9", "Digit0", "Minus", "Equal", "BracketLeft", "BracketRight", "Backslash", "Semicolon", "Quote", "Comma", "Period", "Slash" };
        static readonly int[] PunctVks = { 192, 49, 50, 51, 52, 53, 54, 55, 56, 57, 48, 189, 187, 219, 221, 220, 186, 222, 188, 190, 191 };

        static void N(string key, string code, int vk, string text, bool ext, params string[] names)
        {
            string[] v = { key, code, vk.ToString(CultureInfo.InvariantCulture), text ?? "", ext ? "1" : "" };
            Named[Norm(key)] = v;
            foreach (string n in names) Named[Norm(n)] = v;
        }

        static string Norm(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"[\s_\-]", ""); }

        static void M(char c, params string[] names) { foreach (string n in names) Marks[Norm(n)] = c; }

        static KeyCombo()
        {
            M('-', "minus", "hyphen", "dash", "subtract", "oemminus");
            M('=', "equal", "equals", "equalsign", "oemplus");
            M('+', "plus", "plussign");
            M(',', "comma", "oemcomma");
            M('.', "period", "dot", "fullstop", "oemperiod");
            M('/', "slash", "forwardslash", "oem2");
            M('\\', "backslash", "oem5", "intlbackslash");
            M(';', "semicolon", "oem1");
            M(':', "colon");
            M('\'', "quote", "apostrophe", "singlequote", "oem7");
            M('"', "doublequote", "quotationmark");
            M('`', "backquote", "backtick", "grave", "graveaccent", "oem3");
            M('~', "tilde");
            M('[', "bracketleft", "leftbracket", "openbracket", "lbracket", "oem4");
            M(']', "bracketright", "rightbracket", "closebracket", "rbracket", "oem6");
            M('{', "braceleft", "leftbrace", "openbrace", "lbrace", "curlyleft");
            M('}', "braceright", "rightbrace", "closebrace", "rbrace", "curlyright");
            M('(', "parenleft", "leftparen", "openparen", "lparen", "leftparenthesis");
            M(')', "parenright", "rightparen", "closeparen", "rparen", "rightparenthesis");
            M('<', "lessthan", "less", "lt");
            M('>', "greaterthan", "greater", "gt");
            M('?', "question", "questionmark");
            M('!', "exclamation", "exclamationmark", "exclaim", "bang");
            M('@', "at", "atsign");
            M('#', "hash", "pound", "numbersign", "sharp");
            M('$', "dollar", "dollarsign");
            M('%', "percent");
            M('^', "caret", "circumflex");
            M('&', "ampersand");
            M('*', "asterisk", "star");
            M('_', "underscore");
            M('|', "pipe", "verticalbar");
            N("Enter", "Enter", 13, "\r", false, "return", "ret", "cr", "newline");
            N("Tab", "Tab", 9, null, false);
            N("Escape", "Escape", 27, null, false, "esc");
            N("Backspace", "Backspace", 8, null, false, "bksp", "back", "bs");
            N("Delete", "Delete", 46, null, true, "del");
            N("Insert", "Insert", 45, null, true, "ins");
            N("Space", "Space", 32, " ", false, "spacebar", "spc");
            N("ArrowUp", "ArrowUp", 38, null, true, "up", "uparrow");
            N("ArrowDown", "ArrowDown", 40, null, true, "down", "downarrow");
            N("ArrowLeft", "ArrowLeft", 37, null, true, "left", "leftarrow");
            N("ArrowRight", "ArrowRight", 39, null, true, "right", "rightarrow");
            N("PageUp", "PageUp", 33, null, true, "pgup", "prior");
            N("PageDown", "PageDown", 34, null, true, "pgdn", "pgdown", "next");
            N("Home", "Home", 36, null, true);
            N("End", "End", 35, null, true);
            N("CapsLock", "CapsLock", 20, null, false, "caps");
            N("NumLock", "NumLock", 144, null, true);
            N("ScrollLock", "ScrollLock", 145, null, false);
            N("Pause", "Pause", 19, null, false, "break");
            N("ContextMenu", "ContextMenu", 93, null, true, "apps", "menu", "application");
            N("PrintScreen", "PrintScreen", 44, null, true, "prtsc", "prtscn", "printscrn", "snapshot");
            N("Shift", "ShiftLeft", 16, null, false, "lshift");
            N("Control", "ControlLeft", 17, null, false, "ctrl", "lctrl", "ctl");
            N("Alt", "AltLeft", 18, null, false, "lalt", "option");
            N("Meta", "MetaLeft", 91, null, true, "win", "windows", "lwin", "cmd", "command", "super");
            for (int i = 1; i <= 24; i++) N("F" + i, "F" + i, 111 + i, null, false);
            for (int i = 0; i <= 9; i++) N("Numpad" + i, "Numpad" + i, 96 + i, i.ToString(CultureInfo.InvariantCulture), false, "num" + i, "kp" + i);
            N("NumpadAdd", "NumpadAdd", 107, "+", false, "numpadplus", "numplus", "kpadd", "kpplus");
            N("NumpadSubtract", "NumpadSubtract", 109, "-", false, "numpadminus", "numminus", "kpsubtract", "kpminus");
            N("NumpadMultiply", "NumpadMultiply", 106, "*", false, "nummultiply", "numstar", "kpmultiply");
            N("NumpadDivide", "NumpadDivide", 111, "/", true, "numdivide", "numslash", "kpdivide");
            N("NumpadDecimal", "NumpadDecimal", 110, ".", false, "numdecimal", "numpadperiod", "numdot", "kpdecimal");
            N("NumpadEnter", "NumpadEnter", 13, "\r", true, "numenter", "kpenter");
        }

        static bool Modifier(string name, KeyPress k)
        {
            switch (Norm(name))
            {
                case "ctrl": case "control": case "ctl": case "strg": case "lctrl": case "rctrl": k.Ctrl = true; return true;
                case "shift": case "lshift": case "rshift": k.Shift = true; return true;
                case "alt": case "option": case "opt": case "lalt": case "ralt": k.Alt = true; return true;
                case "altgr": k.Ctrl = true; k.Alt = true; return true;
                case "meta": case "win": case "windows": case "cmd": case "command": case "super": case "os": case "lwin": case "rwin": k.Win = true; return true;
            }
            return false;
        }

        static readonly Regex Media = new Regex(@"^(media|volume|audio|mute|play|pause?play|nexttrack|prevtrack|previoustrack|stop|browser)", RegexOptions.CultureInvariant);

        static bool IsModifier(string name) { return Modifier(name, new KeyPress()); }

        public static KeyPress Parse(string combo, out string error) { return Parse(combo, false, out error); }

        public static KeyPress Parse(string combo, bool hold, out string error)
        {
            error = null;
            string c = (combo ?? "").Trim();
            if (c.Length == 0 && combo != null && combo.Length > 0) c = " ";
            if (c.Length == 0) { error = "no key given"; return null; }
            List<string> parts = new List<string>();
            bool lone = c.Length == 1;
            if (lone) parts.Add(c);
            else
            {
                string body = c;
                bool plusKey = body.EndsWith("++");
                if (plusKey) body = body.Substring(0, body.Length - 2);
                else if (body.EndsWith("+")) { error = "\"" + combo + "\" has no key after the +"; return null; }
                foreach (string p in body.Split('+')) if (p.Trim().Length > 0) parts.Add(p.Trim());
                if (plusKey) parts.Add("+");
                if (parts.Count == 0) { error = "no key given"; return null; }
            }
            List<string> keys = new List<string>();
            foreach (string p in parts) if (!IsModifier(p)) keys.Add(p);
            KeyPress k = new KeyPress();
            string main;
            if (keys.Count == 0)
            {
                main = parts[parts.Count - 1];
                for (int i = 0; i < parts.Count - 1; i++) Modifier(parts[i], k);
            }
            else
            {
                main = keys[keys.Count - 1];
                foreach (string p in parts) Modifier(p, k);
                if (keys.Count > 4) { error = "\"" + combo + "\" has too many keys at once (at most 4 besides Ctrl, Shift, Alt and Win)"; return null; }
                for (int i = 0; i < keys.Count - 1; i++)
                {
                    KeyPress w = new KeyPress();
                    string werr;
                    if (!Fill(keys[i], false, w, out werr))
                    {
                        error = Named.ContainsKey(Norm(keys[i])) || keys[i].Length == 1 ? werr : "\"" + keys[i] + "\" is not a key or a modifier (modifiers are Ctrl, Shift, Alt and Win)";
                        return null;
                    }
                    w.Label = Shown(w);
                    if (k.With == null) k.With = new List<KeyPress>();
                    k.With.Add(w);
                }
            }
            if (!Fill(main, lone && !hold, k, out error))
            {
                if (keys.Count > 1 && !(Named.ContainsKey(Norm(main)) || main.Length == 1)) error = "\"" + main + "\" is not a key or a modifier (modifiers are Ctrl, Shift, Alt and Win)";
                return null;
            }
            List<string> label = new List<string>();
            if (k.Ctrl) label.Add("Ctrl");
            if (k.Alt) label.Add("Alt");
            if (k.Shift && !(k.Printable && k.Char != 0 && lone && !hold)) label.Add("Shift");
            if (k.Win) label.Add("Win");
            if (k.With != null) foreach (KeyPress w in k.With) label.Add(w.Label);
            label.Add(k.Key == " " ? "Space" : k.Key.Length == 1 && char.IsLetter(k.Key[0]) && (k.Ctrl || k.Alt || k.Win || k.With != null || hold) ? k.Key.ToUpperInvariant() : k.Key);
            k.Label = string.Join("+", label.ToArray());
            return k;
        }

        static string Shown(KeyPress w)
        {
            return w.Key == " " ? "Space" : w.Key.Length == 1 && char.IsLetter(w.Key[0]) ? w.Key.ToUpperInvariant() : w.Key;
        }

        static bool Fill(string main, bool lone, KeyPress k, out string error)
        {
            error = null;
            string nm = Norm(main);
            string[] v;
            char mark;
            if (main.Length > 1 && !Named.ContainsKey(nm))
            {
                Match code = Regex.Match(nm, @"^(?:key([a-z])|digit([0-9]))$");
                if (code.Success) { main = code.Groups[1].Success ? code.Groups[1].Value : code.Groups[2].Value; nm = main; }
                else if (Marks.TryGetValue(nm, out mark)) { main = mark.ToString(); nm = main; }
            }
            if (main.Length > 1 && Named.TryGetValue(nm, out v))
            {
                k.Key = v[0]; k.Code = v[1]; k.Vk = int.Parse(v[2], CultureInfo.InvariantCulture); k.Text = v[3].Length > 0 ? v[3] : null; k.Extended = v[4].Length > 0;
                k.Keypad = k.Code.StartsWith("Numpad", StringComparison.Ordinal);
                if (k.Keypad) k.Location = 3;
                if (k.Code == "Enter" || k.Code == "Space") k.Printable = true;
                return true;
            }
            if (main.Length == 1 || (main.Length == 2 && char.IsSurrogatePair(main, 0)))
            {
                char ch = main[0];
                k.Printable = true;
                k.Char = ch;
                if (ch >= 'a' && ch <= 'z' || ch >= 'A' && ch <= 'Z')
                {
                    char up = char.ToUpperInvariant(ch);
                    if (ch == up && main.Length == 1 && !k.Ctrl && !k.Alt && !k.Win && lone) k.Shift = true;
                    k.Code = "Key" + up;
                    k.Vk = up;
                    k.Key = k.Shift ? up.ToString() : char.ToLowerInvariant(ch).ToString();
                }
                else if (ch >= '0' && ch <= '9') { k.Code = "Digit" + ch; k.Vk = ch; k.Key = ch.ToString(); }
                else if (ch == ' ') { k.Code = "Space"; k.Vk = 32; k.Key = " "; }
                else
                {
                    int i = Unshifted.IndexOf(ch), j = Shifted.IndexOf(ch);
                    if (i >= 0) { k.Code = PunctCodes[i]; k.Vk = PunctVks[i]; }
                    else if (j >= 0) { k.Code = PunctCodes[j]; k.Vk = PunctVks[j]; }
                    k.Key = main;
                }
                if (k.Shift && k.Key.Length == 1)
                {
                    int u = Unshifted.IndexOf(k.Key[0]);
                    if (u >= 0) k.Key = Shifted[u].ToString();
                }
                k.Text = k.Key;
                return true;
            }
            if (Media.IsMatch(nm)) { error = "media and volume keys are not supported"; return false; }
            error = NotAKey + main + "\"" + KeyNames + "Enter, Tab, Escape, Backspace, Delete, Insert, Space, ArrowUp, PageDown, Home, End, F1-F24, Numpad0-9, ContextMenu, Minus, Equal, Comma, Period or Slash, or a single character, with Ctrl+, Shift+, Alt+ in front for shortcuts";
            return false;
        }

        const string TooMany = "press at most 40 keys at a time", NotAKey = "unknown key \"", KeyNames = ". Use a key name such as ";

        public static string TypeInstead(string error, string spec, string typeTool, bool games)
        {
            if (error == null) return null;
            string how = "To type words or a command, use " + typeTool + (games ? ": it types the whole text at once, also into a game's chat or command box once that is open" : ": it types the whole text at once");
            if (error == TooMany)
            {
                int single = 0, all = 0;
                foreach (string t in Regex.Split((spec ?? "").Trim(), @"\s+"))
                {
                    if (t.Length == 0) continue;
                    all++;
                    if (t.Length == 1 || t.Equals("space", StringComparison.OrdinalIgnoreCase)) single++;
                }
                return single * 2 >= all ? error + ". " + how + "." : error;
            }
            int at = error.IndexOf(KeyNames, StringComparison.Ordinal);
            if (!error.StartsWith(NotAKey, StringComparison.Ordinal) || at < 0 || (spec ?? "").IndexOf('+') >= 0) return error;
            return error.Substring(0, at) + ". " + how + ". For a key, use a key name such as " + error.Substring(at + KeyNames.Length);
        }

        public static List<KeyPress> Sequence(string spec, int repeat, out string error) { return Sequence(spec, repeat, false, out error); }

        public static List<KeyPress> Sequence(string spec, int repeat, bool hold, out string error)
        {
            error = null;
            List<KeyPress> res = new List<KeyPress>();
            string s = spec ?? "";
            if (s.Length > 0 && s.Trim().Length == 0) s = "Space";
            s = Regex.Replace(s, @"\b(page|arrow|caps|num|scroll|print|context|space)\s+(up|down|left|right|lock|screen|menu|bar)\b", "$1$2", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            s = Regex.Replace(s, @"(?<=\S)[ \t]*\+[ \t]*(?=\S)", "+");
            List<string> tokens = new List<string>();
            foreach (string t in Regex.Split(s.Trim(), @"\s+"))
            {
                string x = t;
                if (x.Length > 1 && x.EndsWith(",") && x[x.Length - 2] != '+') x = x.Substring(0, x.Length - 1);
                if (x.Length > 0) tokens.Add(x);
            }
            if (tokens.Count == 0) { error = "no key given"; return null; }
            if (tokens.Count > 40) { error = TooMany; return null; }
            foreach (string t in tokens)
            {
                KeyPress k = Parse(t, hold, out error);
                if (k == null) return null;
                res.Add(k);
            }
            int times = Math.Max(1, Math.Min(100, repeat));
            if (times > 1)
            {
                List<KeyPress> all = new List<KeyPress>();
                for (int i = 0; i < times; i++) all.AddRange(res);
                if (all.Count > 200) { error = "that is too many key presses at once (at most 200)"; return null; }
                res = all;
            }
            return res;
        }

        public static string Describe(List<KeyPress> keys, int holdMs)
        {
            if (holdMs <= 0) return "Pressed " + Describe(keys);
            string secs = holdMs % 1000 == 0 ? (holdMs / 1000).ToString(CultureInfo.InvariantCulture) : (holdMs / 1000.0).ToString("0.##", CultureInfo.InvariantCulture);
            return "Held " + Describe(keys) + " down for " + secs + (holdMs == 1000 ? " second" : " seconds") + (keys.Count > 1 ? " each" : "");
        }

        public const int MaxHoldMs = 10000;

        public static List<KeyPress> Parts(KeyPress k)
        {
            List<KeyPress> l = new List<KeyPress>();
            if (k.With != null)
                foreach (KeyPress w in k.With)
                {
                    KeyPress c = new KeyPress();
                    c.Key = w.Key; c.Code = w.Code; c.Vk = w.Vk; c.Text = w.Text; c.Char = w.Char; c.Printable = w.Printable; c.Extended = w.Extended; c.Keypad = w.Keypad;
                    c.Ctrl = k.Ctrl; c.Shift = k.Shift; c.Alt = k.Alt; c.Win = k.Win;
                    c.Label = k.Label;
                    l.Add(c);
                }
            l.Add(k);
            return l;
        }

        public static string HoldError(List<KeyPress> keys, int holdMs)
        {
            if (holdMs < 0) return "hold_ms can't be negative";
            if (holdMs > MaxHoldMs) return "hold keys for at most " + MaxHoldMs + " ms (10 seconds) at a time; to hold longer, call the tool again";
            if (holdMs > 0 && (long)holdMs * keys.Count > 20000) return "that holds keys for more than 20 seconds in one call; hold fewer keys or for a shorter time";
            return null;
        }

        public static string Describe(List<KeyPress> keys)
        {
            if (keys == null || keys.Count == 0) return "";
            List<string> l = new List<string>();
            int i = 0;
            while (i < keys.Count)
            {
                int j = i;
                while (j + 1 < keys.Count && keys[j + 1].Label == keys[i].Label) j++;
                l.Add(keys[i].Label + (j > i ? " x" + (j - i + 1) : ""));
                i = j + 1;
            }
            return string.Join(", ", l.ToArray());
        }
    }

    class AppWindow
    {
        public IntPtr Hwnd;
        public int Pid;
        public string Title = "", Process = "", Class = "";
        public Rectangle Rect;
        public bool Adopted, Terminal, Granted, Veiled, Barred, Other;
        public string Tier = AppTier.Full, Behind = "";
        public int Id;

        public string Ref(List<AppWindow> all) { return "w" + (Id > 0 ? Id : all.IndexOf(this) + 1).ToString(CultureInfo.InvariantCulture); }

        public bool Menu { get { return Class == "#32768"; } }
    }

    static class AppTier
    {
        public const string Full = "full", Look = "look", Never = "never";
    }

    class AppGrant
    {
        public string Exe = "", Name = "", Tier = AppTier.Full;
        public bool SawWeb;
    }

    class OtherApp
    {
        public string Exe = "", Process = "", Name = "", Tier = AppTier.Full;
        public int Windows;
        public readonly List<string> Titles = new List<string>();
        public bool Admin;
    }

    class AppElement
    {
        public IAccessible Acc;
        public object Child;
        public int Role, State;
        public string Name = "", Value = "", Text = "", Details = "";
        public Rectangle Rect;
        public bool Inside, Writable, Number;
    }

    class WalkBudget
    {
        public int Useful, Raw;
        public readonly int MaxUseful, MaxRaw;
        public bool Cut;
        public WalkBudget(int useful, int raw) { MaxUseful = useful; MaxRaw = raw; }
        public bool Full { get { return Useful >= MaxUseful || Raw >= MaxRaw; } }
        public void Seen(AppElement e) { if (e.Name.Length > 0 || AppControl.Actionable(e.Role)) Useful++; }
    }

    static class AppControl
    {
        delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent, IntPtr child);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll", EntryPoint = "SetCursorPos")] static extern bool SetCursorPosRaw(int x, int y);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll", EntryPoint = "SendInput", SetLastError = true)] static extern uint SendInputRaw(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll", EntryPoint = "keybd_event")] static extern void KeybdEventRaw(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool IsProcessInJob(IntPtr process, IntPtr job, out bool result);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object acc);
        [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible container, int start, int count, [Out] object[] children, out int obtained);
        [DllImport("oleacc.dll")] static extern int WindowFromAccessibleObject(IAccessible acc, out IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINTSTRUCT p);
        [StructLayout(LayoutKind.Sequential)] struct POINTSTRUCT { public int X, Y; public POINTSTRUCT(int x, int y) { X = x; Y = y; } }
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] static extern int GetWindowStyle(IntPtr hwnd, int index);
        [DllImport("user32.dll")] static extern short VkKeyScanEx(char ch, IntPtr hkl);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(int thread);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hwnd, IntPtr pid);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int thread, ref GUITHREADINFO info);

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion u; }
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO { public int cbSize, flags; public IntPtr active, focus, capture, menuOwner, moveSize, caret; public RECT caretRect; }

        static int ownInputFrom, ownInputTo, answeredAt, gaveUpAt;
        static bool ownInputSent, answered, gaveUp;
        const int UserQuietMs = 1000, UserWaitMaxMs = 4000;

        static void OwnInputStarts()
        {
            int now = Environment.TickCount;
            if (!ownInputSent || unchecked(now - ownInputTo) > UserQuietMs) ownInputFrom = now;
            ownInputTo = now;
            ownInputSent = true;
        }

        static void OwnInputEnds() { ownInputTo = Environment.TickCount; }

        static uint SendInput(uint n, INPUT[] inputs, int size)
        {
            OwnInputStarts();
            uint sent = SendInputRaw(n, inputs, size);
            OwnInputEnds();
            return sent;
        }

        static void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra)
        {
            OwnInputStarts();
            KeybdEventRaw(vk, scan, flags, extra);
            OwnInputEnds();
        }

        static void MoveTo(int x, int y)
        {
            OwnInputStarts();
            try
            {
                int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = Math.Max(2, GetSystemMetrics(78)), vh = Math.Max(2, GetSystemMetrics(79));
                INPUT[] i = new INPUT[1];
                i[0].type = 0;
                i[0].u.mi.dx = (int)Math.Round((x - vx) * 65535.0 / (vw - 1));
                i[0].u.mi.dy = (int)Math.Round((y - vy) * 65535.0 / (vh - 1));
                i[0].u.mi.dwFlags = 0x0001 | 0x4000 | 0x8000;
                SendInputRaw(1, i, InputSize);
                POINT p;
                if (!GetCursorPos(out p) || p.X != x || p.Y != y) SetCursorPosRaw(x, y);
            }
            finally { OwnInputEnds(); }
        }

        static void Approach(int x, int y, int settle)
        {
            MoveTo(x - 6, y - 6);
            Rest(10, 3);
            MoveTo(x, y);
            Rest(settle, 6);
        }

        public static void UserAnswered()
        {
            answeredAt = Environment.TickCount;
            answered = true;
        }

        static int MsSinceUserInput()
        {
            LASTINPUTINFO li = new LASTINPUTINFO();
            li.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (!GetLastInputInfo(ref li)) return int.MaxValue;
            int last = unchecked((int)li.dwTime);
            if (ownInputSent && unchecked(last - ownInputFrom) >= -50 && unchecked(last - ownInputTo) <= 100) return int.MaxValue;
            if (answered && unchecked(last - answeredAt) <= 20) return int.MaxValue;
            return unchecked(Environment.TickCount - last);
        }

        static bool WaitForUser(CancelToken ct)
        {
            int start = Environment.TickCount;
            bool busyLately = gaveUp && unchecked(start - gaveUpAt) < UserWaitMaxMs;
            while (!busyLately && MsSinceUserInput() < UserQuietMs)
            {
                if (ct != null && ct.IsCancelled) return false;
                if (unchecked(Environment.TickCount - start) >= UserWaitMaxMs)
                {
                    gaveUpAt = Environment.TickCount;
                    gaveUp = true;
                    break;
                }
                Thread.Sleep(50);
            }
            return ct == null || !ct.IsCancelled;
        }

        const int RoleButton = 0x2B, RoleCheck = 0x2C, RoleRadio = 0x2D, RoleText = 0x2A, RoleStatic = 0x29, RoleLink = 0x1E, RoleMenuItem = 0x0C,
                  RoleCombo = 0x2E, RoleList = 0x21, RoleListItem = 0x22, RoleTab = 0x25, RoleOutlineItem = 0x24, RoleSlider = 0x33, RoleSpin = 0x34,
                  RoleCell = 0x1D, RoleRow = 0x1C, RoleDropButton = 0x38, RoleSplitButton = 0x3E, RoleMenuBar = 0x02, RoleTitleBar = 0x01, RoleScrollBar = 0x03,
                  RoleGraphic = 0x28, RoleHeading = 0x14, RoleDocument = 0x0F, RoleColumnHeader = 0x19, RoleRowHeader = 0x1A, RolePageTabList = 0x3C,
                  RoleMenuPopup = 0x0B, RoleToolbar = 0x16, RoleStatusBar = 0x17, RoleOutline = 0x23, RoleTable = 0x18, RoleWindow = 0x09;
        const int StateUnavailable = 0x1, StateSelected = 0x2, StateFocused = 0x4, StatePressed = 0x8, StateChecked = 0x10, StateInvisible = 0x8000, StateOffscreen = 0x10000, StateProtected = 0x20000000, StateExpanded = 0x200;

        static readonly HashSet<string> Blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "cmd", "powershell", "pwsh", "conhost", "openconsole", "windowsterminal", "wt", "bash", "wsl", "wslhost", "mintty", "regedit", "mmc",
            "taskmgr", "explorer", "control", "rundll32", "msiexec", "schtasks", "certmgr", "gpedit", "secpol", "netsh", "sc", "diskpart", "putty", "mingent",
            "systemsettings", "useraccountcontrolsettings", "consent", "credentialuibroker", "lockapp", "logonui", "securityhealthsystray", "windowsdefender", "msmpeng" };

        static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "chrome", "msedge", "firefox", "brave", "opera", "opera_gx", "vivaldi", "iexplore", "arc", "librewolf", "waterfox", "chromium", "yandex", "thorium",
            "browser", "floorp", "zen", "palemoon", "basilisk", "seamonkey", "maxthon", "whale", "epic", "duckduckgo", "sidekick", "comet", "ladybird", "mullvadbrowser",
            "iron", "slimjet", "chrome_proxy", "avastbrowser", "avgbrowser", "ccleanerbrowser", "dragon", "cent", "min", "ungoogled-chromium", "supermium", "mercury" };

        static readonly HashSet<string> Messaging = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "outlook", "olk", "hxoutlook", "thunderbird", "mailbird", "em client", "mailclient", "teams", "ms-teams", "slack", "discord", "telegram", "whatsapp", "signal", "skype", "zoom", "messenger",
            "claude", "chatgpt", "copilot", "perplexity", "lm studio", "jan", "msty", "anythingllm", "chatbox", "gpt4all", "ollama app",
            "element", "viber", "line", "kakaotalk", "wechat", "weixin", "qq", "threema", "wire", "session", "mattermost", "rocket.chat", "zulip", "lync", "jitsi meet",
            "beeper", "ferdium", "franz", "rambox", "discordptb", "discordcanary", "whatsapp.root", "telegramdesktop", "skypeapp" };

        static readonly HashSet<string> Vault = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "msrdc", "rdcman", "mremoteng", "vmconnect", "virtualboxvm", "virtualbox", "vmware", "vmplayer", "royalts", "remotedesktopmanager", "remotedesktopmanager64",
            "termius", "mobaxterm", "securecrt", "xshell", "winscp", "filezilla", "nxplayer", "moonlight", "logmein", "ultraviewer", "remotepc", "aa_v3", "ammyy_admin",
            "dwagent", "screenconnect.windowsclient", "connectwisecontrol.client", "bomgar-scc", "g2mui", "zohoassist",
            "keeweb", "pwsafe", "authy", "authy desktop", "yubioath-desktop", "yubico authenticator", "winauth", "enteauth", "atomic wallet", "wasabi wallet", "sparrow",
            "bitcoin-qt", "monero-wallet-gui", "electrum-ltc",
            "keepass", "keepassxc", "1password", "bitwarden", "lastpass", "dashlane", "enpass", "roboform", "nordpass", "proton pass", "keeper",
            "mstsc", "teamviewer", "teamviewer_service", "anydesk", "rustdesk", "parsec", "vncviewer", "tvnviewer", "remoting_host", "quickassist", "msra", "splashtop", "supremo",
            "exodus", "electrum", "ledger live", "trezor suite", "metamask", "winstore.app", "phoneexperiencehost" };

        static readonly HashSet<string> Guard = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "consent", "credentialuibroker", "lockapp", "logonui", "securityhealthsystray", "securityhealthhost", "windowsdefender", "msmpeng", "sechealthui",
            "useraccountcontrolsettings", "mingent" };

        static readonly HashSet<string> RemoteTerminals = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "putty", "kitty" };

        static readonly HashSet<string> Private = Both(Messaging, Vault);

        static HashSet<string> Both(HashSet<string> x, HashSet<string> y)
        {
            HashSet<string> all = new HashSet<string>(x, StringComparer.OrdinalIgnoreCase);
            all.UnionWith(y);
            return all;
        }

        public static volatile bool Unlocked;
        public const string Switch = "\"Restricted programs\" in Settings > Agent > Tools";
        public const string LockedNote = " The user can allow it with the switch " + Switch + ": if they asked you to use this program, tell them about that switch, and don't work around it.";

        public static bool Hard(string process)
        {
            string p = process ?? "";
            return Vault.Contains(p) || Guard.Contains(p) || SystemHosts.Contains(p);
        }

        public static bool Limited(string process, string cls)
        {
            string p = process ?? "", c = cls ?? "";
            return Blocked.Contains(p) || SystemTools.Contains(p) || Browsers.Contains(p) || Messaging.Contains(p) || c == "ConsoleWindowClass" || c == "CASCADIA_HOSTING_WINDOW_CLASS" || c == "PseudoConsoleWindow";
        }

        static readonly HashSet<string> Terminals = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "cmd", "powershell", "pwsh", "powershell_ise", "conhost", "openconsole", "windowsterminal", "wt", "bash", "wsl", "wslhost", "mintty", "putty", "kitty",
            "alacritty", "wezterm-gui", "hyper", "tabby", "conemu", "conemu64", "cmder", "fluentterminal" };

        static readonly HashSet<string> Editors = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "code", "code - insiders", "codium", "cursor", "windsurf", "trae", "kiro", "zed", "devenv", "idea64", "idea", "pycharm64", "pycharm", "webstorm64", "rider64",
            "clion64", "goland64", "phpstorm64", "rubymine64", "datagrip64", "rustrover64", "studio64", "fleet", "eclipse", "netbeans64", "qtcreator",
            "notepad++", "sublime_text", "sublime_merge", "atom", "geany", "kate", "gvim", "vim", "emacs", "runemacs", "neovide", "nvim-qt", "lapce", "rstudio", "spyder",
            "thonny", "arduino ide", "processing", "codeblocks", "devcpp", "lazarus", "bds", "unity", "unrealeditor", "godot", "blender", "positron", "void", "github desktop",
            "githubdesktop", "sourcetree", "gitkraken", "fork", "tortoisegitproc", "smartgit" };

        static readonly HashSet<string> SystemTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "regedit", "mmc", "taskmgr", "control", "rundll32", "msiexec", "schtasks", "certmgr", "gpedit", "secpol", "netsh", "sc", "diskpart", "systemsettings",
            "useraccountcontrolsettings", "consent", "credentialuibroker", "lockapp", "logonui", "securityhealthsystray", "securityhealthhost", "windowsdefender", "msmpeng",
            "winstore.app", "mingent", "perfmon", "resmon", "eventvwr", "compmgmt", "devmgmt", "services", "msconfig", "systempropertiesadvanced",
            "sechealthui", "regedt32", "procexp", "procexp64", "procmon", "procmon64", "autoruns", "autoruns64", "rammap", "rammap64", "tcpview", "tcpview64",
            "systeminformer", "processhacker", "wf", "gpmc", "lusrmgr", "certlm", "fsquirt", "optionalfeatures", "dfrgui", "cleanmgr", "recoverydrive", "rstrui" };

        public static string TierFor(string process, string cls)
        {
            string p = process ?? "";
            if (Hard(p)) return AppTier.Never;
            if (Messaging.Contains(p) || SystemTools.Contains(p)) return Unlocked ? AppTier.Full : AppTier.Never;
            if (RemoteTerminals.Contains(p)) return AppTier.Look;
            if (Browsers.Contains(p) || Terminals.Contains(p) || Editors.Contains(p) || string.Equals(p, "explorer", StringComparison.OrdinalIgnoreCase) || TerminalClass(cls ?? "") || cls == "PseudoConsoleWindow") return Unlocked ? AppTier.Full : AppTier.Look;
            return AppTier.Full;
        }

        public static string NeverWhy(string process)
        {
            string p = process ?? "";
            if (string.Equals(p, "mingent", StringComparison.OrdinalIgnoreCase)) return "it is Mingent itself";
            if (Vault.Contains(p)) return "it handles your passwords, money or remote access";
            return "it is part of Windows' sign-in and security";
        }

        public static string Refusal(string name, string process)
        {
            string p = process ?? "";
            if (Hard(p)) return "Mingent never lets the agent use " + name + ", because " + NeverWhy(p) + ".";
            return name + " is " + Kind(p, "") + ", which Mingent keeps off limits." + LockedNote;
        }

        public static string Kind(string process, string cls)
        {
            string p = process ?? "";
            if (Browsers.Contains(p)) return "a web browser";
            if (string.Equals(p, "explorer", StringComparison.OrdinalIgnoreCase)) return "File Explorer";
            if (Editors.Contains(p)) return "a code editor";
            if (Terminals.Contains(p) || TerminalClass(cls ?? "") || cls == "PseudoConsoleWindow" || cls == "ConsoleWindowClass") return "a terminal";
            if (Messaging.Contains(p)) return "a mail or chat program";
            if (SystemTools.Contains(p)) return "one of Windows' own tools";
            return "a program";
        }

        public static string Risk(string kind)
        {
            return kind == "a web browser" ? "This is your own browser, with your sign-ins. The agent will see its windows and can click and type in them, so it can act on any site you are signed in to." :
                   kind == "File Explorer" ? "The agent will see File Explorer's windows and can click and type in them, so it can move, rename or delete files and start programs there without asking for each one." :
                   kind == "a terminal" ? "The agent will see this terminal and can type in it. Commands typed there run without Mingent checking them first." :
                   kind == "a code editor" ? "The agent will see this editor's windows and can click and type in them, including a terminal built into it." :
                   kind == "a mail or chat program" ? "This program holds your messages. The agent will see them and can click and type in it, so it can send messages as you." :
                   kind == "one of Windows' own tools" ? "This is one of Windows' own tools. The agent will see its windows and can click and type in them, so it can change how your PC works." : null;
        }

        [DllImport("kernel32.dll", EntryPoint = "OpenProcess", SetLastError = true)] static extern IntPtr OpenProcessErr(uint access, bool inherit, int pid);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr token, int cls, out int info, int len, out int ret);

        static readonly Dictionary<int, KeyValuePair<bool, DateTime>> adminSeen = new Dictionary<int, KeyValuePair<bool, DateTime>>();

        public static bool Admin(int pid)
        {
            if (Program.Elevated || pid == 0 || pid == OwnPid || Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            DateTime now = DateTime.UtcNow;
            lock (adminSeen)
            {
                KeyValuePair<bool, DateTime> known;
                if (adminSeen.TryGetValue(pid, out known) && (now - known.Value).TotalSeconds < 30) return known.Key;
            }
            bool raised = AdminNow(pid);
            lock (adminSeen)
            {
                if (adminSeen.Count > 400) adminSeen.Clear();
                adminSeen[pid] = new KeyValuePair<bool, DateTime>(raised, now);
            }
            return raised;
        }

        static bool AdminNow(int pid)
        {
            try
            {
                IntPtr hp = OpenProcessErr(0x1000, false, pid);
                if (hp == IntPtr.Zero) return Marshal.GetLastWin32Error() == 5;
                try
                {
                    IntPtr tok;
                    if (!OpenProcessToken(hp, 8, out tok)) return Marshal.GetLastWin32Error() == 5;
                    try
                    {
                        int raised, got;
                        return GetTokenInformation(tok, 20, out raised, 4, out got) && raised != 0;
                    }
                    finally { CloseHandle(tok); }
                }
                finally { CloseHandle(hp); }
            }
            catch { return false; }
        }

        public static Dictionary<IntPtr, string> AdminWindows()
        {
            Dictionary<IntPtr, string> found = new Dictionary<IntPtr, string>();
            if (Program.Elevated || Environment.OSVersion.Platform != PlatformID.Win32NT) return found;
            Dictionary<int, bool> admin = new Dictionary<int, bool>();
            EnumProc cb = delegate (IntPtr h, IntPtr l)
            {
                try
                {
                    if (!IsWindowVisible(h) || Cloaked(h)) return true;
                    RECT r;
                    if (!GetWindowRect(h, out r) || r.Right - r.Left < 40 || r.Bottom - r.Top < 30) return true;
                    int pid;
                    GetWindowThreadProcessId(h, out pid);
                    bool raised;
                    if (!admin.TryGetValue(pid, out raised)) { raised = Admin(pid); admin[pid] = raised; }
                    if (!raised) return true;
                    StringBuilder sb = new StringBuilder(256);
                    GetWindowText(h, sb, sb.Capacity);
                    string title = Regex.Replace(sb.ToString(), @"[\x00-\x1F\x7F""]", " ").Trim();
                    if (title.Length == 0) return true;
                    found[h] = title.Length > 60 ? title.Substring(0, 60) : title;
                }
                catch { }
                return true;
            };
            EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return found;
        }

        public static string AdminNote(string name)
        {
            return "\"" + name + "\" runs with administrator rights, and Windows does not let a program without them read, click or type in its window, so it is out of your reach unless Mingent itself is started as administrator. It stays open for the user. Do the job another way, for example with run_command (to end a program: Stop-Process -Name <name>), or tell the user.";
        }

        public static string AdminMatch(string part)
        {
            string w = (part ?? "").Trim();
            if (w.Length < 3) return "";
            foreach (string title in AdminWindows().Values) if (title.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return " " + AdminNote(title);
            return "";
        }

        public static bool AlwaysLook(string process) { return RemoteTerminals.Contains(process ?? ""); }

        public static bool OursInFront()
        {
            try
            {
                int pid;
                GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess()) return pid == me.Id;
            }
            catch { return false; }
        }

        public static IntPtr Foreground()
        {
            try { return GetForegroundWindow(); }
            catch { return IntPtr.Zero; }
        }

        static readonly HashSet<string> Runtimes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "python", "pythonw", "py", "pyw", "node", "electron", "java", "javaw", "dotnet", "deno", "bun", "ruby", "rubyw", "php", "php-cgi", "perl", "lua", "luajit",
            "tauri-driver", "flutter", "dart", "godot", "love", "processing", "pwsh-preview" };

        public static List<IntPtr> OpenWindowsOf(string exe)
        {
            List<IntPtr> list = new List<IntPtr>();
            if (string.IsNullOrEmpty(exe) || Environment.OSVersion.Platform != PlatformID.Win32NT) return list;
            Dictionary<int, bool> theirs = new Dictionary<int, bool>();
            EnumProc cb = delegate (IntPtr h, IntPtr l)
            {
                try
                {
                    if (!IsWindowVisible(h) || IsIconic(h) || GetWindow(h, 4) != IntPtr.Zero) return true;
                    RECT r;
                    if (!GetWindowRect(h, out r) || r.Right - r.Left < 200 || r.Bottom - r.Top < 120) return true;
                    int pid;
                    GetWindowThreadProcessId(h, out pid);
                    bool yes;
                    if (!theirs.TryGetValue(pid, out yes))
                    {
                        string path = ExePath(pid);
                        yes = path != null && string.Equals(path, exe, StringComparison.OrdinalIgnoreCase);
                        theirs[pid] = yes;
                    }
                    if (yes) list.Add(h);
                }
                catch { }
                return true;
            };
            EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return list;
        }

        public static void Tuck(IntPtr h)
        {
            try { if (IsWindow(h) && !IsIconic(h)) ShowWindow(h, GetForegroundWindow() == h ? 6 : 7); } catch { }
        }

        public static IntPtr OwnFront()
        {
            try
            {
                IntPtr h = GetForegroundWindow();
                if (h == IntPtr.Zero) return IntPtr.Zero;
                int pid;
                GetWindowThreadProcessId(h, out pid);
                return pid == OwnPid ? h : IntPtr.Zero;
            }
            catch { return IntPtr.Zero; }
        }

        public static void GiveBack(IntPtr to, string takenBy)
        {
            try
            {
                if (to == IntPtr.Zero || !IsWindow(to) || IsIconic(to)) return;
                IntPtr now = GetForegroundWindow();
                if (now == to) return;
                if (now != IntPtr.Zero)
                {
                    int pid;
                    GetWindowThreadProcessId(now, out pid);
                    string path = ExePath(pid);
                    if (path == null || !string.Equals(path, takenBy, StringComparison.OrdinalIgnoreCase)) return;
                }
                SetForegroundWindow(to);
            }
            catch { }
        }

        public static string ExePath(int pid)
        {
            IntPtr hp = OpenProcess(0x1000, false, pid);
            if (hp == IntPtr.Zero) return null;
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(hp, 0, sb, ref size) ? sb.ToString(0, size) : null;
            }
            catch { return null; }
            finally { CloseHandle(hp); }
        }

        public static bool Trusted(AppWindow w, string workspace)
        {
            if (Runtimes.Contains(w.Process)) return true;
            string exe = ExePath(w.Pid);
            return exe != null && !string.IsNullOrEmpty(workspace) && AgentPaths.IsInside(exe, workspace);
        }

        public static bool RunTimed(Action work, int ms)
        {
            Thread t = new Thread(delegate () { try { work(); } catch { } });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            return t.Join(ms);
        }

        public static bool RunUntil(Action work, int ms, Func<bool> enough)
        {
            Thread t = new Thread(delegate () { try { work(); } catch { } });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            DateTime until = DateTime.UtcNow.AddMilliseconds(ms);
            while (!t.Join(60))
            {
                if (DateTime.UtcNow > until) return false;
                if (enough()) return t.Join(120);
            }
            return true;
        }

        public static void Tap(ushort vk, int times)
        {
            while (times > 0)
            {
                int n = Math.Min(24, times);
                INPUT[] l = new INPUT[n * 2];
                for (int i = 0; i < n; i++) { l[i * 2] = KeyInput(vk, false); l[i * 2 + 1] = KeyInput(vk, true); l[i * 2].u.ki.flags |= 1; l[i * 2 + 1].u.ki.flags |= 1; }
                SendInput((uint)l.Length, l, InputSize);
                times -= n;
                Thread.Sleep(20 + n * 2);
            }
        }

        static readonly object adoptGate = new object();
        static readonly Dictionary<int, DateTime> adopted = new Dictionary<int, DateTime>();
        static readonly List<KeyValuePair<DateTime, DateTime>> launches = new List<KeyValuePair<DateTime, DateTime>>();
        static readonly int OwnPid = Process.GetCurrentProcess().Id;

        static readonly HashSet<string> SystemHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "applicationframehost", "shellexperiencehost", "startmenuexperiencehost", "searchhost", "searchapp", "searchui", "textinputhost", "runtimebroker", "sihost",
            "svchost", "taskhostw", "dwm", "ctfmon", "smartscreen", "msedgewebview2", "phoneexperiencehost", "widgets", "widgetservice", "backgroundtaskhost", "dllhost",
            "wwahost", "screenclippinghost", "useroobebroker", "systemsettingsbroker", "gamebar", "gamebarftserver", "crossdeviceresume", "openwith", "pickerhost",
            "filepicker", "credentialenrollmentmanager" };


        static List<KeyValuePair<AppWindow, Rectangle>> Stack(Rectangle screen, List<AppWindow> mine)
        {
            List<KeyValuePair<AppWindow, Rectangle>> order = new List<KeyValuePair<AppWindow, Rectangle>>();
            Dictionary<IntPtr, AppWindow> own = new Dictionary<IntPtr, AppWindow>();
            if (mine != null) foreach (AppWindow w in mine) own[w.Hwnd] = w;
            if (own.Count == 0) return order;
            EnumProc cb = delegate (IntPtr h, IntPtr l)
            {
                try
                {
                    AppWindow w;
                    if (!own.TryGetValue(h, out w) || !IsWindowVisible(h) || IsIconic(h) || Cloaked(h)) return true;
                    RECT r;
                    if (!GetWindowRect(h, out r)) return true;
                    Rectangle rc = Rectangle.Intersect(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), screen);
                    if (rc.Width < 8 || rc.Height < 8) return true;
                    order.Add(new KeyValuePair<AppWindow, Rectangle>(w, rc));
                }
                catch { }
                return true;
            };
            EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return order;
        }

        public static List<AppWindow> OnScreen(List<AppWindow> mine)
        {
            List<AppWindow> seen = new List<AppWindow>();
            if (mine == null || mine.Count == 0 || Environment.OSVersion.Platform != PlatformID.Win32NT) return seen;
            foreach (KeyValuePair<AppWindow, Rectangle> e in Stack(System.Windows.Forms.Screen.PrimaryScreen.Bounds, mine)) seen.Add(e.Key);
            return seen;
        }

        public static Bitmap ScreenPicture(List<AppWindow> mine, out List<KeyValuePair<AppWindow, Rectangle>> shown, out Size full)
        {
            HashSet<IntPtr> blank;
            return ScreenPicture(mine, out shown, out full, out blank);
        }

        public static Bitmap ScreenPicture(List<AppWindow> mine, out List<KeyValuePair<AppWindow, Rectangle>> shown, out Size full, out HashSet<IntPtr> blank)
        {
            shown = new List<KeyValuePair<AppWindow, Rectangle>>();
            blank = new HashSet<IntPtr>();
            full = Size.Empty;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
            Rectangle screen = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            full = screen.Size;
            List<KeyValuePair<AppWindow, Rectangle>> order = Stack(screen, mine);
            if (order.Count == 0) return null;
            Bitmap canvas = null;
            try
            {
                canvas = new Bitmap(screen.Width, screen.Height, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(canvas))
                {
                    g.Clear(Color.FromArgb(24, 24, 24));
                    for (int i = Math.Min(order.Count, 12) - 1; i >= 0; i--)
                    {
                        AppWindow w = order[i].Key;
                        Rectangle rc = order[i].Value;
                        Rectangle at = new Rectangle(rc.Left - screen.Left, rc.Top - screen.Top, rc.Width, rc.Height);
                        using (Bitmap shot = Hung(w) ? null : Capture(w, false))
                        {
                            if (shot != null) g.DrawImage(shot, at, new Rectangle(rc.Left - w.Rect.Left, rc.Top - w.Rect.Top, rc.Width, rc.Height), GraphicsUnit.Pixel);
                            else
                            {
                                blank.Add(w.Hwnd);
                                using (SolidBrush b = new SolidBrush(Color.FromArgb(58, 58, 58))) g.FillRectangle(b, at);
                                using (Pen p = new Pen(Color.FromArgb(150, 150, 150), 2)) g.DrawRectangle(p, at.X + 1, at.Y + 1, Math.Max(1, at.Width - 2), Math.Max(1, at.Height - 2));
                            }
                        }
                        shown.Insert(0, new KeyValuePair<AppWindow, Rectangle>(w, at));
                    }
                }
                if (shown.Count == 0) return null;
                Bitmap done = canvas;
                canvas = null;
                return done;
            }
            catch { return null; }
            finally
            {
                if (canvas != null) canvas.Dispose();
            }
        }

        public static string Place(AppWindow w)
        {
            if (w == null || Environment.OSVersion.Platform != PlatformID.Win32NT) return "";
            try
            {
                if (IsIconic(w.Hwnd)) return "minimized";
                RECT r;
                if (!GetWindowRect(w.Hwnd, out r)) return "";
                Rectangle on = Rectangle.Intersect(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                return on.Width < 8 || on.Height < 8 ? "on another screen" : "";
            }
            catch { return ""; }
        }

        static readonly HashSet<string> PrivateStart = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Microsoft Teams", "Microsoft Teams (work or school)", "Outlook (new)", "Outlook (classic)", "Mail", "Calendar", "Zoom Workplace",
            "Telegram Desktop", "Messenger", "Skype" };
        static readonly HashSet<string> RemoteStart = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Quick Assist", "Remote Desktop Connection", "Remote Desktop", "Phone Link", "Microsoft Store", "Windows Security" };
        static readonly HashSet<string> BrowserStart = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Google Chrome", "Microsoft Edge", "Opera Browser", "Opera GX Browser", "Firefox Private Browsing", "Tor Browser", "Brave Browser", "DuckDuckGo" };

        static List<string> StartNames(string name, string id)
        {
            List<string> names = new List<string>();
            string i = (id ?? "").Trim(), n = (name ?? "").Trim();
            int cut = Math.Max(i.LastIndexOf('\\'), i.LastIndexOf('/'));
            if (cut >= 0 || i.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                string file = i.Substring(cut + 1);
                int dot = file.LastIndexOf('.');
                names.Add(dot > 0 ? file.Substring(0, dot) : file);
                if (file.EndsWith(".msc", StringComparison.OrdinalIgnoreCase)) names.Add("mmc");
            }
            else if (i.Length > 0 && i.IndexOfAny(new char[] { '!', '_' }) < 0) names.Add(i);
            if (n.Length > 0) names.Add(n);
            if (PrivateStart.Contains(n)) names.Add("outlook");
            if (RemoteStart.Contains(n)) names.Add(n == "Windows Security" ? "sechealthui" : "mstsc");
            if (BrowserStart.Contains(n)) names.Add("chrome");
            if (i.IndexOf("git-bash", StringComparison.OrdinalIgnoreCase) >= 0) names.Add("mintty");
            if (i.IndexOf("Microsoft.WindowsStore", StringComparison.OrdinalIgnoreCase) >= 0) names.Add("winstore.app");
            if (i.IndexOf("ControlPanel", StringComparison.OrdinalIgnoreCase) >= 0 || i.IndexOf("RunDialog", StringComparison.OrdinalIgnoreCase) >= 0) names.Add("control");
            if (i.IndexOf("WindowsTerminal", StringComparison.OrdinalIgnoreCase) >= 0) names.Add("windowsterminal");
            if (i.IndexOf("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) >= 0) names.Add("systemsettings");
            if (i.IndexOf("SecHealthUI", StringComparison.OrdinalIgnoreCase) >= 0) names.Add("sechealthui");
            if (i.IndexOf("Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase) >= 0) names.Add("explorer");
            return names;
        }

        public static string OpenKind(string name, string id, out string process)
        {
            process = null;
            List<string> names = StartNames(name, id);
            foreach (string x in names) if (Hard(x)) { process = x; return "never"; }
            foreach (string x in names)
            {
                process = x;
                if (Messaging.Contains(x)) return "a mail or chat program";
                if (Browsers.Contains(x)) return "a web browser";
                if (RemoteTerminals.Contains(x)) return "never";
                if (Terminals.Contains(x)) return "a terminal";
                if (string.Equals(x, "explorer", StringComparison.OrdinalIgnoreCase)) return "File Explorer";
                if (SystemTools.Contains(x) || Blocked.Contains(x)) return "one of Windows' own tools";
            }
            process = null;
            return null;
        }

        public static string OpenBlock(string name, string id)
        {
            string x, n = (name ?? "").Trim();
            string kind = OpenKind(name, id, out x);
            if (kind == null) return null;
            if (kind == "never") return RemoteTerminals.Contains(x) ? n + " reaches other computers, so Mingent never lets the agent use it. For a server, open a terminal with run_command as your instructions say." : "Mingent never lets the agent use " + n + ", because " + NeverWhy(x) + ".";
            if (kind == "a terminal" && Unlocked) return n + " is a terminal. Run commands with run_command; to work in a terminal window the user can watch, open one with run_command as your instructions say. To type in a terminal the user already has open, ask for it: app with its name.";
            if (kind == "File Explorer" && Unlocked) return "File Explorer opens inside the user's own session, so it can't be opened for you. Work with files through your file tools; to click and type in a File Explorer window the user has open, ask for it: app with its name.";
            if (Unlocked) return null;
            if (kind == "a mail or chat program") return n + " is a mail or chat program, which Mingent keeps off limits." + LockedNote;
            if (kind == "a web browser") return n + " is a web browser, and Mingent keeps the user's own browser off limits. For the web, use your browser tools." + LockedNote;
            if (kind == "a terminal") return n + " is a terminal. Run commands with run_command; to work in a terminal window the user can watch, open one with run_command as your instructions say." + LockedNote;
            if (kind == "File Explorer") return "Work with files through your file tools. To show the user a folder in File Explorer, start it with run_command: explorer \"<folder>\"." + LockedNote;
            return n + " is one of Windows' own tools, which Mingent keeps off limits. If the user only wants it opened for themselves, start it with run_command" + (string.Equals(x, "taskmgr", StringComparison.OrdinalIgnoreCase) ? "; to end a program, use run_command (Stop-Process -Name <name>)." : ".") + LockedNote;
        }

        static readonly object startGate = new object();
        static List<KeyValuePair<string, string>> startApps;
        static DateTime startWhen;

        public static List<KeyValuePair<string, string>> StartApps()
        {
            lock (startGate)
            {
                if (startApps != null && (DateTime.UtcNow - startWhen).TotalSeconds < 60) return startApps;
            }
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return list;
            try
            {
                ProcessStartInfo si = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe"),
                    "-NoProfile -NonInteractive -Command \"[Console]::OutputEncoding = [Text.Encoding]::UTF8; Get-StartApps | ForEach-Object { $_.Name + [char]9 + $_.AppID }\"");
                si.UseShellExecute = false;
                si.CreateNoWindow = true;
                si.RedirectStandardOutput = true;
                si.StandardOutputEncoding = Encoding.UTF8;
                using (Process p = Process.Start(si))
                {
                    StringBuilder got = new StringBuilder();
                    p.OutputDataReceived += delegate (object sender, DataReceivedEventArgs e) { if (e.Data != null) lock (got) got.Append(e.Data).Append('\n'); };
                    p.BeginOutputReadLine();
                    if (p.WaitForExit(15000)) p.WaitForExit();
                    else try { p.Kill(); } catch { }
                    string text;
                    lock (got) text = got.ToString();
                    foreach (string line in text.Split('\n'))
                    {
                        string l = line.Trim('\r', ' ', '\uFEFF');
                        int tab = l.IndexOf('\t');
                        if (tab <= 0 || tab == l.Length - 1) continue;
                        list.Add(new KeyValuePair<string, string>(l.Substring(0, tab).Trim(), l.Substring(tab + 1).Trim()));
                    }
                }
            }
            catch { }
            list.Sort(delegate (KeyValuePair<string, string> x, KeyValuePair<string, string> y) { return string.Compare(x.Key, y.Key, StringComparison.OrdinalIgnoreCase); });
            if (list.Count > 0) lock (startGate) { startApps = list; startWhen = DateTime.UtcNow; }
            return list;
        }

        public static int PickStart(List<KeyValuePair<string, string>> apps, string want, out string error)
        {
            error = null;
            string w = (want ?? "").Trim();
            if (w.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) w = w.Substring(0, w.Length - 4);
            if (w.Length == 0 || apps == null) { error = "Give the program's name."; return -1; }
            for (int i = 0; i < apps.Count; i++) if (string.Equals(apps[i].Key, w, StringComparison.OrdinalIgnoreCase)) return i;
            List<int> hits = new List<int>();
            for (int i = 0; i < apps.Count; i++) if (apps[i].Key.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) hits.Add(i);
            if (hits.Count == 1) return hits[0];
            if (hits.Count == 0)
            {
                for (int i = 0; i < apps.Count; i++) if (w.IndexOf(apps[i].Key, StringComparison.OrdinalIgnoreCase) >= 0 && apps[i].Key.Length >= 4) hits.Add(i);
                if (hits.Count == 1) return hits[0];
            }
            if (hits.Count == 0 && w.Length >= 4 && w.IndexOf(' ') < 0)
            {
                for (int i = 0; i < apps.Count; i++) if (apps[i].Value.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) hits.Add(i);
                if (hits.Count == 1) return hits[0];
            }
            if (hits.Count == 0) { error = "No program in the Start menu matches \"" + w + "\". The app tool with look=programs lists them."; return -1; }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < hits.Count && i < 8; i++) sb.Append(i > 0 ? ", " : "").Append('"').Append(apps[hits[i]].Key).Append('"');
            error = "Several programs match \"" + w + "\": " + sb + (hits.Count > 8 ? " and more" : "") + ". Use the full name of one.";
            return -1;
        }

        public static void LaunchWindow(DateTime start, DateTime until)
        {
            lock (adoptGate)
            {
                launches.Add(new KeyValuePair<DateTime, DateTime>(start.AddSeconds(-1), until));
                if (launches.Count > 40) launches.RemoveRange(0, launches.Count - 40);
            }
        }

        public static void ForgetAdopted() { lock (adoptGate) { adopted.Clear(); launches.Clear(); opened.Clear(); } }

        public const int StartSeconds = 180;

        sealed class Opened { public string Id, Name, Key; public DateTime At; public bool Seen; }

        static readonly List<Opened> opened = new List<Opened>();

        public static void Opening(string id, string name, DateTime at)
        {
            lock (adoptGate)
            {
                opened.RemoveAll(delegate (Opened o) { return o.Id == id; });
                Opened n = new Opened();
                n.Id = id;
                n.Name = name;
                n.Key = NameKey(name);
                n.At = at.AddSeconds(-1);
                opened.Add(n);
                if (opened.Count > 20) opened.RemoveAt(0);
            }
        }

        public static void Showed(string id)
        {
            lock (adoptGate) foreach (Opened o in opened) if (o.Id == id) o.Seen = true;
        }

        public static string Starting(string id, out int seconds)
        {
            seconds = 0;
            DateTime now = DateTime.UtcNow;
            lock (adoptGate)
                for (int i = opened.Count - 1; i >= 0; i--)
                {
                    Opened o = opened[i];
                    if (o.Seen || (id != null && o.Id != id) || (now - o.At).TotalSeconds > StartSeconds) continue;
                    seconds = Math.Max(1, (int)(now - o.At).TotalSeconds);
                    return o.Name;
                }
            return null;
        }

        static string NameKey(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
            return " " + Regex.Replace(sb.ToString(), @"\s+", " ").Trim() + " ";
        }

        static bool NamedAfter(int pid, string process, string title, string key)
        {
            if (key.Trim().Length < 3) return false;
            List<string> names = new List<string> { process, title };
            try
            {
                string exe = ExePath(pid);
                if (!string.IsNullOrEmpty(exe))
                {
                    FileVersionInfo v = FileVersionInfo.GetVersionInfo(exe);
                    names.Add(v.FileDescription);
                    names.Add(v.ProductName);
                }
            }
            catch { }
            foreach (string n in names) if (NameKey(n).Contains(key)) return true;
            return false;
        }

        public static bool AgentInFront(Dictionary<string, AppGrant> grants)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                IntPtr root = GetAncestor(fg, 3);
                foreach (AppWindow w in Windows(grants)) if (w.Hwnd == fg || w.Hwnd == root) return true;
            }
            catch { }
            return false;
        }

        static bool ExplorerWindow(string process, string cls)
        {
            return !string.Equals(process, "explorer", StringComparison.OrdinalIgnoreCase) || cls == "CabinetWClass" || cls == "#32770" || cls == "OperationStatusWindow";
        }

        public static string FriendlyName(string exe, string process)
        {
            if (string.Equals(process, "explorer", StringComparison.OrdinalIgnoreCase)) return "File Explorer";
            string plain = null;
            try
            {
                if (!string.IsNullOrEmpty(exe))
                {
                    string d = (FileVersionInfo.GetVersionInfo(exe).FileDescription ?? "").Trim();
                    d = Regex.Replace(d, @"[\x00-\x1F\x7F""\[\]{}<>`]", " ").Trim();
                    if (d.Length > 0 && d.Length <= 60)
                    {
                        d = Regex.Replace(d, @"\s+", " ");
                        if (!string.Equals(d, process, StringComparison.OrdinalIgnoreCase) && !string.Equals(d, process + ".exe", StringComparison.OrdinalIgnoreCase)) return d;
                        plain = d;
                    }
                }
            }
            catch { }
            return StartName(exe) ?? plain ?? process;
        }

        public static bool FromEntry(string exe, string id)
        {
            string e = exe ?? "", i = id ?? "";
            if (e.Length == 0 || i.Length == 0) return false;
            string family = PackageFamily(e);
            if (family != null) return i.StartsWith(family + "!", StringComparison.OrdinalIgnoreCase);
            int cut = Math.Max(e.LastIndexOf('\\'), e.LastIndexOf('/'));
            string file = e.Substring(cut + 1);
            return file.Length > 4 && i.IndexOf(file, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string PackageFamily(string exe)
        {
            string e = exe ?? "";
            int at = e.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase);
            if (at < 0) return null;
            string rest = e.Substring(at + 13);
            int end = rest.IndexOf('\\');
            if (end <= 0) return null;
            string[] parts = rest.Substring(0, end).Split('_');
            if (parts.Length != 5 || parts[0].Length == 0 || parts[4].Length == 0) return null;
            return parts[0] + "_" + parts[4];
        }

        static string StartName(string exe)
        {
            string family = PackageFamily(exe);
            if (family == null) return null;
            string found = null;
            foreach (KeyValuePair<string, string> a in StartApps())
            {
                if (!a.Value.StartsWith(family + "!", StringComparison.OrdinalIgnoreCase)) continue;
                if (found != null && !string.Equals(found, a.Key, StringComparison.OrdinalIgnoreCase)) return null;
                found = a.Key;
            }
            if (found == null) return null;
            found = Regex.Replace(Regex.Replace(found, @"[\x00-\x1F\x7F""\[\]{}<>`]", " "), @"\s+", " ").Trim();
            return found.Length > 0 && found.Length <= 60 ? found : null;
        }

        public static List<OtherApp> OtherApps()
        {
            List<OtherApp> list = new List<OtherApp>();
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return list;
            List<IntPtr> jobs = Shell.JobHandles();
            Dictionary<int, bool> member = new Dictionary<int, bool>(), seen = new Dictionary<int, bool>();
            Dictionary<string, OtherApp> byExe = new Dictionary<string, OtherApp>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, string> names = new Dictionary<int, string>(), exes = new Dictionary<int, string>();
            bool anyLaunch;
            lock (adoptGate) anyLaunch = adopted.Count > 0 || launches.Count > 0;
            EnumProc cb = delegate (IntPtr h, IntPtr l)
            {
                try
                {
                    if (!IsWindowVisible(h)) return true;
                    RECT r;
                    if (!GetWindowRect(h, out r) || (!IsIconic(h) && (r.Right - r.Left < 40 || r.Bottom - r.Top < 30))) return true;
                    if (Cloaked(h)) return true;
                    int pid;
                    GetWindowThreadProcessId(h, out pid);
                    StringBuilder sb = new StringBuilder(256);
                    GetClassName(h, sb, 256);
                    string cls = sb.ToString();
                    if (TerminalClass(cls) && OwnsTerminal(h, pid, cls)) return true;
                    if (cls == "ApplicationFrameWindow")
                    {
                        pid = HostedPid(h);
                        if (pid == 0) return true;
                    }
                    if (pid == 0 || pid == OwnPid || InJob(pid, jobs, member) || (anyLaunch && !TerminalClass(cls) && Adopt(pid, seen))) return true;
                    string name;
                    if (!names.TryGetValue(pid, out name))
                    {
                        try { using (Process p = Process.GetProcessById(pid)) name = p.ProcessName; } catch { name = null; }
                        names[pid] = name;
                        exes[pid] = name == null ? null : ExePath(pid);
                    }
                    if (name == null || !ExplorerWindow(name, cls)) return true;
                    if (string.Equals(name, "explorer", StringComparison.OrdinalIgnoreCase) && cls != "CabinetWClass") return true;
                    if (SystemHosts.Contains(name)) return true;
                    string exe = exes[pid] ?? name;
                    OtherApp app;
                    if (!byExe.TryGetValue(exe, out app))
                    {
                        app = new OtherApp();
                        app.Exe = exe;
                        app.Process = name;
                        app.Tier = TierFor(name, cls);
                        app.Admin = !Hard(name) && Admin(pid);
                        byExe[exe] = app;
                    }
                    app.Windows++;
                    StringBuilder title = new StringBuilder(300);
                    if (app.Titles.Count < 20 && GetWindowText(h, title, 300) > 0) app.Titles.Add(title.ToString());
                }
                catch { }
                return true;
            };
            EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            foreach (OtherApp app in byExe.Values)
            {
                app.Name = FriendlyName(app.Exe, app.Process);
                list.Add(app);
            }
            list.Sort(delegate (OtherApp x, OtherApp y) { return string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase); });
            return list;
        }

        public static OtherApp FindApp(List<OtherApp> apps, string want)
        {
            string w = (want ?? "").Trim().Trim('"', '\'').Trim();
            if (w.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) w = w.Substring(0, w.Length - 4);
            if (w.Length == 0) return null;
            foreach (OtherApp a in apps) if (string.Equals(a.Name, w, StringComparison.OrdinalIgnoreCase) || string.Equals(a.Process, w, StringComparison.OrdinalIgnoreCase)) return a;
            OtherApp only = null;
            int n = 0;
            foreach (OtherApp a in apps)
                if (a.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0 || a.Process.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) { only = a; n++; }
            return n == 1 ? only : n == 0 ? Running(apps, w, w, null) : null;
        }

        public static bool Is(string exe, string process, string want, string name, string id)
        {
            string kindOf = null;
            if (id != null) OpenKind(name, id, out kindOf);
            if (id != null && FromEntry((exe ?? "").ToLowerInvariant(), id)) return true;
            if (id != null && kindOf != null && string.Equals(process, kindOf, StringComparison.OrdinalIgnoreCase) && (id.IndexOf(kindOf, StringComparison.OrdinalIgnoreCase) >= 0 || (name ?? "").IndexOf(kindOf, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            foreach (string said in new[] { name, want })
            {
                string key = Plain(said);
                if (key.Length > 2 && (Plain(process) == key || Plain(FriendlyName(exe, process)) == key)) return true;
            }
            return false;
        }

        public static OtherApp Running(List<OtherApp> apps, string want, string name, string id)
        {
            foreach (OtherApp x in apps) if (x.Tier != AppTier.Never && Is(x.Exe, x.Process, want, name, id)) return x;
            foreach (string said in new[] { name, want })
            {
                string key = Plain(said);
                if (key.Length < 3) continue;
                foreach (OtherApp x in apps) if (x.Tier == AppTier.Full && x.Titles.Exists(delegate(string t) { return Plain(t) == key; })) return x;
            }
            return null;
        }

        static string Plain(string s)
        {
            string k = NameKey(s).Replace(" ", "");
            return k.EndsWith("exe", StringComparison.Ordinal) && (s ?? "").Trim().EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? k.Substring(0, k.Length - 3) : k;
        }

        static bool Adopt(int pid, Dictionary<int, bool> seen)
        {
            bool r;
            if (seen.TryGetValue(pid, out r)) return r;
            r = AdoptNow(pid);
            seen[pid] = r;
            return r;
        }

        static bool AdoptNow(int pid)
        {
            if (pid == 0 || pid == OwnPid) return false;
            DateTime started;
            string name, title = "";
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    started = p.StartTime.ToUniversalTime();
                    name = p.ProcessName;
                    try { title = p.MainWindowTitle; } catch { }
                }
            }
            catch { return false; }
            lock (adoptGate)
            {
                DateTime known;
                if (adopted.TryGetValue(pid, out known))
                {
                    if (Math.Abs((known - started).TotalSeconds) < 1) return true;
                    adopted.Remove(pid);
                }
                if (launches.Count == 0) return false;
            }
            if (Hard(name) || (!Unlocked && (Blocked.Contains(name) || SystemTools.Contains(name) || Browsers.Contains(name) || Private.Contains(name)))) return false;
            lock (adoptGate)
            {
                foreach (KeyValuePair<DateTime, DateTime> w in launches)
                    if (started >= w.Key && started <= w.Value) { adopted[pid] = started; return true; }
            }
            List<string> keys = new List<string>();
            lock (adoptGate)
                foreach (Opened o in opened)
                    if (started >= o.At && started <= o.At.AddSeconds(StartSeconds)) keys.Add(o.Key);
            foreach (string k in keys)
                if (NamedAfter(pid, name, title, k))
                {
                    lock (adoptGate) adopted[pid] = started;
                    return true;
                }
            return false;
        }

        static int HostedPid(IntPtr frame)
        {
            int found = 0;
            int own;
            GetWindowThreadProcessId(frame, out own);
            EnumProc cb = delegate (IntPtr h, IntPtr l)
            {
                int pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid != own && pid != 0) { found = pid; return false; }
                return true;
            };
            try { EnumChildWindows(frame, cb, IntPtr.Zero); } catch { }
            GC.KeepAlive(cb);
            return found;
        }

        static bool Cloaked(IntPtr h)
        {
            try { int c; return DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0; }
            catch { return false; }
        }

        static bool InJob(int pid, List<IntPtr> jobs, Dictionary<int, bool> member)
        {
            bool inJob;
            if (member.TryGetValue(pid, out inJob)) return inJob;
            inJob = false;
            if (jobs.Count > 0)
            {
                IntPtr hp = OpenProcess(0x1000, false, pid);
                if (hp != IntPtr.Zero)
                {
                    foreach (IntPtr j in jobs)
                    {
                        bool res;
                        if (IsProcessInJob(hp, j, out res) && res) { inJob = true; break; }
                    }
                    CloseHandle(hp);
                }
            }
            member[pid] = inJob;
            return inJob;
        }

        static readonly object termGate = new object();
        static readonly HashSet<IntPtr> seenTerminals = new HashSet<IntPtr>();
        static readonly Dictionary<IntPtr, TerminalState> ownTerminals = new Dictionary<IntPtr, TerminalState>();
        static DateTime termFrom = DateTime.MinValue, termUntil = DateTime.MinValue;
        static int termWanted;

        public static bool TerminalClass(string cls) { return cls == "CASCADIA_HOSTING_WINDOW_CLASS" || cls == "ConsoleWindowClass"; }

        static List<IntPtr> TerminalWindows()
        {
            List<IntPtr> l = new List<IntPtr>();
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return l;
            StringBuilder sb = new StringBuilder(64);
            EnumProc cb = delegate (IntPtr h, IntPtr p)
            {
                sb.Length = 0;
                GetClassName(h, sb, 64);
                if (TerminalClass(sb.ToString())) l.Add(h);
                return true;
            };
            try { EnumWindows(cb, IntPtr.Zero); } catch { }
            GC.KeepAlive(cb);
            return l;
        }

        public static void BeforeTerminal()
        {
            List<IntPtr> now = TerminalWindows();
            lock (termGate) foreach (IntPtr h in now) seenTerminals.Add(h);
        }

        public static void WatchTerminals(DateTime from, DateTime until)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            lock (termGate)
            {
                bool running = termUntil > DateTime.UtcNow && termWanted > 0;
                termFrom = from;
                termWanted++;
                if (until > termUntil) termUntil = until;
                if (running) return;
            }
            Thread t = new Thread(delegate ()
            {
                while (true)
                {
                    try { AdoptTerminals(); } catch { }
                    lock (termGate)
                        if (DateTime.UtcNow > termUntil || termWanted <= 0) { termWanted = 0; break; }
                    Thread.Sleep(250);
                }
            });
            t.IsBackground = true;
            t.Name = "Mingent terminal watch";
            t.Start();
        }

        static void AdoptTerminals()
        {
            foreach (IntPtr h in TerminalWindows())
            {
                lock (termGate)
                {
                    if (termWanted <= 0) return;
                    if (seenTerminals.Contains(h)) continue;
                }
                if (!IsWindowVisible(h)) continue;
                int pid;
                GetWindowThreadProcessId(h, out pid);
                StringBuilder sb = new StringBuilder(64);
                GetClassName(h, sb, 64);
                string cls = sb.ToString();
                lock (termGate) seenTerminals.Add(h);
                if (cls == "ConsoleWindowClass" && !TerminalProbe.FromAgent(pid)) continue;
                TerminalState st = new TerminalState();
                st.Pid = pid;
                st.Class = cls;
                lock (termGate)
                {
                    st.Since = termFrom;
                    ownTerminals[h] = st;
                    termWanted--;
                }
            }
        }

        static bool OwnedTerminals()
        {
            lock (termGate)
            {
                List<IntPtr> gone = new List<IntPtr>();
                foreach (IntPtr h in ownTerminals.Keys) if (!IsWindow(h)) gone.Add(h);
                foreach (IntPtr h in gone) ownTerminals.Remove(h);
                return ownTerminals.Count > 0;
            }
        }

        static bool OwnsTerminal(IntPtr h, int pid, string cls)
        {
            TerminalState st;
            lock (termGate) if (!ownTerminals.TryGetValue(h, out st)) return false;
            return st.Pid == pid && st.Class == cls;
        }

        public static bool InAgentJob(int pid)
        {
            List<IntPtr> jobs = Shell.JobHandles();
            return jobs.Count > 0 && InJob(pid, jobs, new Dictionary<int, bool>());
        }

        public static TerminalState TerminalOf(AppWindow w)
        {
            TerminalState st;
            lock (termGate) return w != null && w.Terminal && ownTerminals.TryGetValue(w.Hwnd, out st) ? st : null;
        }

        public static List<AppWindow> Windows()
        {
            return Windows(null);
        }

        public static List<AppWindow> Windows(Dictionary<string, AppGrant> grants)
        {
            List<AppWindow> list = new List<AppWindow>();
            List<IntPtr> jobs = Shell.JobHandles();
            bool anyLaunch;
            lock (adoptGate) anyLaunch = adopted.Count > 0 || launches.Count > 0;
            bool anyTerminal = OwnedTerminals();
            bool anyGrant = grants != null && grants.Count > 0;
            if (jobs.Count == 0 && !anyLaunch && !anyTerminal && !anyGrant) return list;
            Dictionary<int, bool> member = new Dictionary<int, bool>(), seen = new Dictionary<int, bool>();
            Dictionary<int, AppGrant> grantOf = new Dictionary<int, AppGrant>();
            EnumProc cb = delegate (IntPtr h, IntPtr l)
            {
                try
                {
                    if (!IsWindowVisible(h)) return true;
                    RECT r;
                    if (!GetWindowRect(h, out r) || (!IsIconic(h) && (r.Right - r.Left < 40 || r.Bottom - r.Top < 30))) return true;
                    if (Cloaked(h)) return true;
                    int pid;
                    GetWindowThreadProcessId(h, out pid);
                    StringBuilder sb = new StringBuilder(512);
                    GetClassName(h, sb, 256);
                    string cls = sb.ToString();
                    bool termClass = TerminalClass(cls), term = termClass && OwnsTerminal(h, pid, cls);
                    if (termClass && !term && !anyGrant) return true;
                    if (cls == "ApplicationFrameWindow")
                    {
                        pid = HostedPid(h);
                        if (pid == 0) return true;
                    }
                    bool inJob = term || (!termClass && InJob(pid, jobs, member)), took = term;
                    if (!inJob && !termClass && anyLaunch && Adopt(pid, seen)) { inJob = true; took = true; }
                    AppGrant grant = null;
                    if (!inJob && anyGrant && pid != OwnPid)
                    {
                        if (!grantOf.TryGetValue(pid, out grant))
                        {
                            string exe = ExePath(pid);
                            if (exe == null || !grants.TryGetValue(exe.ToLowerInvariant(), out grant)) grant = null;
                            grantOf[pid] = grant;
                        }
                    }
                    if (!inJob && grant == null) return true;
                    AppWindow w = new AppWindow();
                    w.Hwnd = h;
                    w.Pid = pid;
                    w.Adopted = took;
                    w.Terminal = term;
                    w.Class = cls;
                    sb.Length = 0;
                    GetWindowText(h, sb, sb.Capacity);
                    w.Title = sb.ToString();
                    try { using (Process p = Process.GetProcessById(pid)) w.Process = p.ProcessName; } catch { w.Process = "?"; }
                    if (grant != null)
                    {
                        if (!ExplorerWindow(w.Process, cls)) return true;
                        string tier = TierFor(w.Process, cls);
                        if (tier == AppTier.Never) return true;
                        w.Granted = true;
                        w.Tier = tier == AppTier.Full ? grant.Tier : tier;
                    }
                    w.Rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                    list.Add(w);
                }
                catch { }
                return true;
            };
            EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return list;
        }


        public static string SystemKey(KeyPress k)
        {
            if (k.Win || k.Vk == 91 || k.Vk == 92) return "the Windows key works on Windows itself, not on the program, so the agent can't press it";
            if (k.Alt && (k.Vk == 9 || k.Vk == 27)) return k.Label + " switches to other windows, so the agent can't press it. To work in another window of your program, name it in app (w1, w2...)";
            if (k.Ctrl && k.Vk == 27) return k.Label + " opens the Start menu or Task Manager, so the agent can't press it";
            if (k.Vk == 44) return "PrintScreen works on Windows itself; look=picture shows the window";
            if (k.Ctrl && k.Alt && k.Vk == 46) return "Ctrl+Alt+Delete can't be pressed by programs";
            return null;
        }

        public static string Allowed(AppWindow w)
        {
            if (w.Terminal) return null;
            if (Vault.Contains(w.Process) || Guard.Contains(w.Process)) return "'" + w.Process + "' can't be used because " + NeverWhy(w.Process);
            if (Admin(w.Pid)) return AdminNote(w.Title.Length > 0 ? w.Title : w.Behind.Length > 0 ? w.Behind : w.Process);
            if (w.Granted)
            {
                if (TierFor(w.Process, w.Class) != AppTier.Never) return null;
                return Hard(w.Process) ? "'" + w.Process + "' can't be used because " + NeverWhy(w.Process) : "'" + w.Process + "' is " + Kind(w.Process, w.Class) + ", which Mingent keeps off limits." + LockedNote;
            }
            if (RemoteTerminals.Contains(w.Process)) return "'" + w.Process + "' reaches other computers, so the assistant may not control it. For a server, open a terminal with run_command as your instructions say";
            if (Unlocked) return null;
            if (Blocked.Contains(w.Process) || SystemTools.Contains(w.Process)) return "'" + w.Process + "' is a shell or system tool, which the assistant may not control (use run_command for commands)." + LockedNote;
            if (Browsers.Contains(w.Process)) return "'" + w.Process + "' is a web browser with the user's own sign-ins, which the assistant may not control. Use Mingent's built-in browser instead." + LockedNote;
            if (Messaging.Contains(w.Process)) return "'" + w.Process + "' handles the user's messages, so the assistant may not control it." + LockedNote;
            if (w.Class == "ConsoleWindowClass" || w.Class == "CASCADIA_HOSTING_WINDOW_CLASS" || w.Class == "PseudoConsoleWindow") return "console windows cannot be controlled (use run_command for commands)." + LockedNote;
            return null;
        }

        static readonly string[] FileDialogParts = { "DUIViewWndClassName", "SHELLDLL_DefView", "SHBrowseForFolder ShellNameSpace Control" };

        static readonly string[] FileDialogWords = { "save", "open", "browse", "folder", "select", "upload", "tallenna", "avaa", "speichern", "\u00F6ffnen", "ordner",
            "enregistrer", "ouvrir", "dossier", "guardar", "abrir", "carpeta", "salva", "apri", "cartella", "salvar", "pasta", "opslaan", "openen",
            "zapisz", "otw\u00F3rz", "\u0441\u043E\u0445\u0440\u0430\u043D", "\u043E\u0442\u043A\u0440", "\u043F\u0430\u043F\u043A", "kaydet", "spara", "\u00F6ppna",
            "lagre", "\u00E5pne", "\u00E5bn", "ulo\u017Eit", "otev\u0159\u00EDt", "ment\u00E9s", "megnyit\u00E1s", "\u4FDD\u5B58", "\u6253\u5F00", "\u958B\u304F", "\u958B\u555F",
            "\uC800\uC7A5", "\uC5F4\uAE30", "\u05E9\u05DE\u05D5\u05E8", "\u05E4\u05EA\u05D7", "\u062D\u0641\u0638", "\u0641\u062A\u062D" };

        public static string FileDialogNote(AppWindow w, Dictionary<string, AppElement> refs, string workspace)
        {
            if (!IsFileDialog(w)) return null;
            Rectangle nameBox = Rectangle.Empty, folderBox = Rectangle.Empty, okButton = Rectangle.Empty;
            try
            {
                StringBuilder sb = new StringBuilder(64);
                EnumProc cb = delegate (IntPtr h, IntPtr l)
                {
                    RECT r;
                    if (!IsWindowVisible(h) || !GetWindowRect(h, out r)) return true;
                    int id = GetDlgCtrlID(h);
                    sb.Length = 0;
                    GetClassName(h, sb, 64);
                    string cls = sb.ToString();
                    Rectangle rc = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                    if (id == 1148 && nameBox.IsEmpty && (cls == "ComboBox" || cls == "ComboBoxEx32" || cls == "Edit")) nameBox = rc;
                    else if (id == 1152 && folderBox.IsEmpty && cls == "Edit") folderBox = rc;
                    else if (id == 1 && okButton.IsEmpty && cls == "Button") okButton = rc;
                    return true;
                };
                EnumChildWindows(w.Hwnd, cb, IntPtr.Zero);
                GC.KeepAlive(cb);
            }
            catch { }
            bool folder = nameBox.IsEmpty && !folderBox.IsEmpty;
            Rectangle want = folder ? folderBox : nameBox;
            string box = null, value = "", ok = null, okName = "";
            foreach (KeyValuePair<string, AppElement> r in refs)
            {
                Rectangle er = r.Value.Rect;
                if (er.Width <= 0 || er.Height <= 0) continue;
                Point mid = new Point(er.X + er.Width / 2, er.Y + er.Height / 2);
                if (box == null && (r.Value.Role == RoleText || r.Value.Role == RoleCombo) && want.Contains(mid)) { box = r.Key; value = r.Value.Value; }
                else if (ok == null && r.Value.Role == RoleButton && okButton.Contains(mid)) { ok = r.Key; okName = (r.Value.Name ?? "").Replace("&", "").Trim(); }
            }
            string button = ok != null ? ok + (okName.Length > 0 && okName.Length <= 40 ? " (\"" + okName + "\")" : "") : null;
            string avoid = " Don't type into the address or search boxes at the top: they don't choose anything.";
            if (folder)
                return "This dialog picks a folder. " + (box != null ? "Its folder box is " + box : "Find its folder box") +
                    ": type the folder's full path there, then " + (button != null ? "click " + button : "click the dialog's main button") + ". Enter alone only opens the folder." + avoid;
            return "This is a file dialog. " + (box != null ? "Its file name box is " + box + (value.Length > 0 ? ", which holds \"" + value + "\"" : "") : "Find its file name box") +
                ": type the full path of the file there, folder and name, then press Enter" + (button != null ? " or click " + button : "") +
                ". To open several files from one folder, type the folder's path and press Enter first, then type the names in quotes with spaces between them (\"a.png\" \"b.png\") and press Enter" +
                ". When saving, keep the name the program suggests unless the user asked for another, and save into the chat's work folder (" + workspace + ") when you will use the file yourself; otherwise keep the folder the dialog shows and tell the user where the file went." + avoid;
        }

        public static bool IsFileDialog(AppWindow w)
        {
            if (w.Class != "#32770") return false;
            bool shell = false;
            try
            {
                StringBuilder sb = new StringBuilder(64);
                EnumProc cb = delegate (IntPtr h, IntPtr l)
                {
                    sb.Length = 0;
                    GetClassName(h, sb, 64);
                    if (Array.IndexOf(FileDialogParts, sb.ToString()) >= 0) { shell = true; return false; }
                    return true;
                };
                EnumChildWindows(w.Hwnd, cb, IntPtr.Zero);
                GC.KeepAlive(cb);
            }
            catch { }
            if (shell) return true;
            string t = w.Title.ToLowerInvariant();
            foreach (string word in FileDialogWords) if (t.Contains(word)) return true;
            return false;
        }

        public static bool Exists(IntPtr hwnd) { return IsWindow(hwnd); }

        public static bool Enabled(IntPtr hwnd) { return IsWindowEnabled(hwnd); }

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        public static Rectangle Bounds(IntPtr h) { RECT r; return GetWindowRect(h, out r) ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty; }

        public static void Resize(IntPtr h, int width, int height, bool full)
        {
            if (!IsWindow(h)) return;
            ShowWindow(h, full ? 3 : 9);
            if (!full && width > 0) SetWindowPos(h, IntPtr.Zero, 0, 0, width, height, 0x0002 | 0x0004 | 0x0010);
        }

        public static AppWindow BlockingDialog(AppWindow w, List<AppWindow> all)
        {
            if (w == null || !IsWindow(w.Hwnd) || IsWindowEnabled(w.Hwnd)) return null;
            foreach (AppWindow x in all)
                if (x.Hwnd != w.Hwnd && IsWindowEnabled(x.Hwnd) && OwnedBy(x.Hwnd, w.Hwnd)) return x;
            foreach (AppWindow x in all)
                if (x.Hwnd != w.Hwnd && x.Pid == w.Pid && x.Class == "#32770" && IsWindowEnabled(x.Hwnd)) return x;
            return null;
        }

        public static string NewDialog(AppWindow w)
        {
            if (IsWindow(w.Hwnd) && !IsWindowEnabled(w.Hwnd)) return "typing stopped because the program opened a dialog";
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == w.Hwnd) return null;
            IntPtr root = GetAncestor(w.Hwnd, 3), froot = GetAncestor(fg, 3);
            if (froot == IntPtr.Zero) froot = fg;
            if (froot == root || froot == w.Hwnd) return null;
            StringBuilder sb = new StringBuilder(64);
            GetClassName(froot, sb, 64);
            return sb.ToString() == "#32770" ? "typing stopped because the program opened a dialog" : null;
        }

        public static bool IsTextField(AppElement e) { return e != null && (e.Role == RoleText || e.Role == RoleCombo); }

        public static bool IsEdit(AppElement e) { return e != null && e.Role == RoleText; }

        public static bool IsHeading(AppElement e) { return e != null && e.Role == RoleColumnHeader; }

        public static bool IsCombo(AppElement e) { return e != null && e.Role == RoleCombo; }

        public static bool EditableCombo(AppElement e) { return e != null && e.Role == RoleCombo && e.Writable; }

        public static bool StillDisabled(AppElement e)
        {
            if (e == null || (e.State & StateUnavailable) == 0) return false;
            if (e.Acc == null || Environment.OSVersion.Platform != PlatformID.Win32NT) return true;
            int now = e.State;
            AppElement target = e;
            RunTimed(delegate { try { object st = target.Acc.get_accState(target.Child); if (st is int) now = (int)st; } catch { } }, 2000);
            e.State = now;
            return (now & StateUnavailable) != 0;
        }

        public static AppElement EditInside(AppElement combo, IEnumerable<AppElement> all)
        {
            if (combo == null || combo.Role != RoleCombo || combo.Rect.Width <= 0 || combo.Rect.Height <= 0 || all == null) return null;
            Rectangle room = Rectangle.Inflate(combo.Rect, 2, 2);
            foreach (AppElement e in all)
                if (e != combo && IsEdit(e) && !IsPassword(e) && e.Rect.Width > 0 && e.Rect.Height > 0 && room.Contains(e.Rect)) return e;
            return null;
        }

        public static bool IsItem(AppElement e) { return e != null && (e.Role == RoleListItem || e.Role == RoleOutlineItem || e.Role == RoleCell); }

        public static void Relocate(AppElement e)
        {
            if (e == null || e.Acc == null || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            AppElement t = e;
            RunTimed(delegate
            {
                try
                {
                    int l, tp, wd, ht;
                    t.Acc.accLocation(out l, out tp, out wd, out ht, t.Child);
                    t.Rect = wd > 0 && ht > 0 ? new Rectangle(l, tp, wd, ht) : Rectangle.Empty;
                    object st = t.Acc.get_accState(t.Child);
                    if (st is int) t.State = (int)st;
                }
                catch { }
            }, 1500);
        }

        public static bool InSight(AppElement e, AppWindow w)
        {
            return SightIssue(e, w) == null;
        }

        public static string SightIssue(AppElement e, AppWindow w)
        {
            if (e == null || w == null || e.Rect.Width <= 0 || e.Rect.Height <= 0) return "it has no place on screen";
            if ((e.State & (StateInvisible | StateOffscreen)) != 0) return "the program reports it as out of view";
            Point c = new Point(e.Rect.X + e.Rect.Width / 2, e.Rect.Y + e.Rect.Height / 2);
            if (!w.Rect.Contains(c)) return "it is outside the window";
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
            try
            {
                IntPtr h = WindowFromPoint(new POINTSTRUCT(c.X, c.Y));
                if (h == IntPtr.Zero) return "nothing is shown at its place";
                int pid;
                GetWindowThreadProcessId(h, out pid);
                return pid == w.Pid ? null : "another window covers its place";
            }
            catch { return "its place could not be checked"; }
        }

        public static bool OneLine(AppElement e)
        {
            if (e.Text.IndexOf('\n') >= 0 || e.Value.IndexOf('\r') >= 0) return false;
            IntPtr h = IntPtr.Zero;
            IAccessible acc = e.Acc;
            if (acc != null && (e.Child == null || (e.Child is int && (int)e.Child == 0)) && Environment.OSVersion.Platform == PlatformID.Win32NT)
                RunTimed(delegate { IntPtr x; if (WindowFromAccessibleObject(acc, out x) == 0) h = x; }, 1000);
            if (h != IntPtr.Zero)
            {
                StringBuilder sb = new StringBuilder(64);
                GetClassName(h, sb, 64);
                string c = sb.ToString();
                if (c.Equals("Edit", StringComparison.OrdinalIgnoreCase) || c.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase))
                    return (GetWindowStyle(h, -16) & 0x0004) == 0;
            }
            return e.Rect.Height > 0 && e.Rect.Height < UI.S(56);
        }

        public static AppWindow Pick(List<AppWindow> all, string which, out string error)
        {
            return Pick(all, which, false, out error);
        }

        public static AppWindow Pick(List<AppWindow> all, string which, bool others, out string error)
        {
            error = null;
            int ago = 0;
            string starting = all.Count == 0 ? Starting(null, out ago) : null;
            if (starting != null)
            {
                error = "No window of " + starting + " has shown up yet: Windows was asked to open it " + ago + " seconds ago, and it is still starting. A program that starts through a launcher, such as a game store, can take a minute or more. Name it in app again without waiting yourself, Mingent watches for its window, and don't open it a second time.";
                return null;
            }
            if (all.Count == 0)
            {
                error = "No window of a program you may use is open. " + (others ? "If the user has the program open, name it in app and Mingent asks them. " : "") + "Otherwise name it in app to open it; your own you name by the path of its .exe. " +
                        (others ? "" : "A program that was already open before your command belongs to the user. They can let you ask for such programs with the switch \"Programs you opened yourself\" in Settings > Agent > Tools: tell them that, and don't work around it.") + AdminMatch(which);
                return null;
            }
            string w = (which ?? "").Trim();
            if (w.Length == 0)
            {
                IntPtr fg = Foreground();
                foreach (AppWindow x in all) if (x.Menu && !x.Granted && !x.Veiled) return x;
                foreach (AppWindow x in all) if (x.Hwnd == fg && !x.Granted && !x.Veiled) return x;
                foreach (AppWindow x in all) if (!x.Granted && !x.Veiled && !x.Adopted) return x;
                foreach (AppWindow x in all) if (!x.Granted && !x.Veiled) return x;
                bool users = false;
                foreach (AppWindow x in all) if (x.Granted) users = true;
                error = "Say which window to use with window=\"w...\"" + (users ? ": windows of the user's own programs are never picked by default." : ".") + "\n" + ListText(all);
                return null;
            }
            Match m = Regex.Match(w, @"^w(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (m.Success)
            {
                int n;
                if (int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out n))
                {
                    bool ids = false;
                    foreach (AppWindow x in all) if (x.Id > 0) { ids = true; if (x.Id == n) return x; }
                    if (!ids && n >= 1 && n <= all.Count) return all[n - 1];
                }
                error = "there is no window " + w + " now, it may have closed. The app tool without app shows what is open";
                return null;
            }
            foreach (AppWindow x in all) if (x.Title.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return x;
            error = "no window of your programs has \"" + w + "\" in its title." + AdminMatch(w);
            return null;
        }

        public static string ListText(List<AppWindow> all)
        {
            StringBuilder sb = new StringBuilder();
            List<AppWindow> order = new List<AppWindow>(all);
            order.Sort(delegate (AppWindow x, AppWindow y) { return x.Id != y.Id ? x.Id.CompareTo(y.Id) : all.IndexOf(x).CompareTo(all.IndexOf(y)); });
            foreach (AppWindow w in order)
            {
                if (w.Other) continue;
                sb.Append(w.Ref(all)).Append(": \"").Append(w.Title).Append("\" (").Append(w.Process).Append(", ");
                if (Place(w) == "minimized") sb.Append("minimized");
                else sb.Append(w.Rect.Width).Append('x').Append(w.Rect.Height);
                if (w.Class == "#32770") sb.Append(", dialog");
                if (w.Menu) sb.Append(", open menu");
                if (w.Granted) sb.Append(w.Tier == AppTier.Look ? ", the user's, look only" : ", the user's");
                if (w.Veiled) sb.Append(w.Barred ? ", off limits" : ", needs the user's OK first");
                AppWindow d = BlockingDialog(w, all);
                if (d != null) sb.Append(", waiting for ").Append(d.Ref(all));
                sb.Append(")\n");
            }
            return sb.ToString();
        }

        public static Bitmap Capture(AppWindow w)
        {
            return Capture(w, true);
        }

        public static Bitmap Capture(AppWindow w, bool fromScreen)
        {
            Bitmap result = null;
            if (!RunTimed(delegate { result = CaptureNow(w, fromScreen); }, 8000)) return null;
            return result;
        }

        static Bitmap CaptureNow(AppWindow w, bool fromScreen)
        {
            if (IsIconic(w.Hwnd)) ShowWindow(w.Hwnd, 9);
            RECT r;
            GetWindowRect(w.Hwnd, out r);
            int width = Math.Max(1, r.Right - r.Left), height = Math.Max(1, r.Bottom - r.Top);
            Bitmap bm = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bm))
            {
                bool full = FullScreen(w.Hwnd), ok = full && Shot(w, g);
                if (!ok)
                {
                    IntPtr hdc = g.GetHdc();
                    try { ok = PrintWindow(w.Hwnd, hdc, 2); }
                    finally { g.ReleaseHdc(hdc); }
                    if (!full && ok && WindowShot.Empty(bm)) Shot(w, g);
                }
                if (!ok && !fromScreen)
                {
                    bm.Dispose();
                    return null;
                }
                if (!ok)
                {
                    AppHighlight.OutOfScreenCopy(true);
                    try
                    {
                        Thread.Sleep(50);
                        g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(width, height));
                    }
                    finally { AppHighlight.OutOfScreenCopy(false); }
                }
            }
            w.Rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            return bm;
        }

        static bool Shot(AppWindow w, Graphics g)
        {
            using (Bitmap s = WindowShot.Take(w.Hwnd, 900))
            {
                if (s == null || WindowShot.Empty(s)) return false;
                RECT r, v;
                GetWindowRect(w.Hwnd, out r);
                int dx = 0, dy = 0;
                try { if (DwmGetWindowBox(w.Hwnd, 9, out v, Marshal.SizeOf(typeof(RECT))) == 0) { dx = Math.Max(0, v.Left - r.Left); dy = Math.Max(0, v.Top - r.Top); } }
                catch (Exception) { }
                g.DrawImageUnscaled(s, dx, dy);
                return true;
            }
        }

        public static bool FullScreen(IntPtr h)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            try
            {
                RECT r;
                if (IsIconic(h) || (GetWindowStyle(h, -16) & 0x00C00000) == 0x00C00000 || !GetWindowRect(h, out r)) return false;
                Rectangle all = System.Windows.Forms.Screen.FromHandle(h).Bounds;
                return r.Left <= all.Left && r.Top <= all.Top && r.Right >= all.Right && r.Bottom >= all.Bottom;
            }
            catch (Exception) { return false; }
        }

        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetWindowBox(IntPtr hwnd, int attr, out RECT value, int size);

        public static Rectangle Visible(AppWindow w)
        {
            Rectangle all = new Rectangle(0, 0, w.Rect.Width, w.Rect.Height);
            try
            {
                RECT r;
                if (DwmGetWindowBox(w.Hwnd, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0) return all;
                Rectangle v = Rectangle.Intersect(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), w.Rect);
                if (v.Width * 4 < all.Width * 3 || v.Height * 4 < all.Height * 3) return all;
                v.Offset(-w.Rect.X, -w.Rect.Y);
                return v;
            }
            catch (Exception) { return all; }
        }

        public static bool Splash(AppWindow w)
        {
            if (w == null || w.Menu || Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            try
            {
                int st = GetWindowStyle(w.Hwnd, -16);
                return (st & 0x00C00000) != 0x00C00000 && (st & 0x00040000) == 0;
            }
            catch { return false; }
        }

        public static bool Hung(AppWindow w)
        {
            if (w == null || w.Menu || Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            try { return IsHungAppWindow(w.Hwnd); } catch { return false; }
        }

        public static List<AppElement> Elements(AppWindow w, int max, CancelToken ct, out bool whole)
        {
            bool stuck;
            return Elements(w, max, ct, out whole, out stuck);
        }

        public static List<AppElement> Elements(AppWindow w, int max, CancelToken ct, out bool whole, out bool stuck)
        {
            List<AppElement> list = new List<AppElement>();
            List<AppElement> shared = new List<AppElement>();
            bool done = false;
            stuck = !RunTimed(delegate
            {
                object o;
                Guid iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
                if (AccessibleObjectFromWindow(w.Hwnd, 0, ref iid, out o) != 0) return;
                IAccessible root = o as IAccessible;
                if (root == null) return;
                DateTime until = DateTime.UtcNow.AddSeconds(6);
                List<KeyValuePair<AppElement, IAccessible>> later = new List<KeyValuePair<AppElement, IAccessible>>();
                WalkBudget b = new WalkBudget(max, max * 5);
                Walk(root, 0, shared, b, until, ct, later, Math.Max(300, max));
                int listed = 0;
                foreach (KeyValuePair<AppElement, IAccessible> d in later)
                {
                    int room = Math.Min(80, max / 2 - listed);
                    if (room <= 0 || DateTime.UtcNow > until || (ct != null && ct.IsCancelled)) { b.Cut = true; break; }
                    List<AppElement> inner = new List<AppElement>();
                    WalkBudget lb = new WalkBudget(room, room * 5);
                    Walk(d.Value, 1, inner, lb, until, ct, null, 60);
                    listed += lb.Useful;
                    if (lb.Cut) b.Cut = true;
                    lock (shared)
                    {
                        int at = shared.IndexOf(d.Key);
                        if (at < 0) shared.AddRange(inner);
                        else shared.InsertRange(at + 1, inner);
                    }
                }
                foreach (IntPtr island in Islands(w.Hwnd))
                {
                    int room = max - b.Useful;
                    if (room <= 0 || DateTime.UtcNow > until || (ct != null && ct.IsCancelled)) { b.Cut = true; break; }
                    bool cut;
                    List<AppElement> seen;
                    lock (shared) seen = new List<AppElement>(shared);
                    List<AppElement> fresh = FromUia(island, room, seen, out cut);
                    if (cut) b.Cut = true;
                    foreach (AppElement e in fresh) b.Seen(e);
                    lock (shared) shared.AddRange(fresh);
                }
                done = !b.Cut && DateTime.UtcNow <= until && (ct == null || !ct.IsCancelled);
            }, 9000);
            lock (shared) { list.AddRange(shared); whole = done; }
            return list;
        }

        static readonly HashSet<string> IslandClasses = new HashSet<string>(StringComparer.Ordinal) {
            "Microsoft.UI.Content.DesktopChildSiteBridge", "Microsoft.UI.Content.PopupWindowSiteBridge", "Windows.UI.Composition.DesktopWindowContentBridge", "Xaml_WindowedPopupClass" };

        public const string PopupClass = "Microsoft.UI.Content.PopupWindowSiteBridge";

        public static bool IsPopup(string cls) { return cls == PopupClass || cls == "Xaml_WindowedPopupClass"; }

        static string ClassOf(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(128);
            GetClassName(h, sb, 128);
            return sb.ToString();
        }

        static List<IntPtr> Islands(IntPtr top)
        {
            List<IntPtr> found = new List<IntPtr>();
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return found;
            if (IslandClasses.Contains(ClassOf(top))) { found.Add(top); return found; }
            EnumProc cb = delegate (IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h) || !IslandClasses.Contains(ClassOf(h))) return true;
                foreach (IntPtr f in found) if (IsChild(f, h)) return true;
                found.Add(h);
                return true;
            };
            try { EnumChildWindows(top, cb, IntPtr.Zero); } catch { }
            GC.KeepAlive(cb);
            return found;
        }

        static List<AppElement> FromUia(IntPtr island, int room, List<AppElement> have, out bool cut)
        {
            cut = false;
            List<AppElement> res = new List<AppElement>();
            List<UiaItem> items;
            try { items = Uia.Read(island, Math.Max(400, room * 4), out cut); }
            catch { return res; }
            Dictionary<string, List<Rectangle>> known = new Dictionary<string, List<Rectangle>>(StringComparer.Ordinal);
            foreach (AppElement h in have)
            {
                if (h.Name.Length == 0) continue;
                List<Rectangle> at;
                if (!known.TryGetValue(h.Name, out at)) { at = new List<Rectangle>(); known[h.Name] = at; }
                at.Add(h.Rect);
            }
            int useful = 0;
            foreach (UiaItem it in items)
            {
                if ((it.State & StateInvisible) != 0) continue;
                AppElement e = new AppElement();
                e.Acc = new UiaAccessible(it);
                e.Child = 0;
                e.Role = it.Role;
                e.State = it.State;
                e.Name = it.Name.Replace('\n', ' ').Trim();
                if (e.Role == RoleText || e.Role == RoleCombo || e.Role == RoleSlider || e.Role == RoleSpin || e.Role == RoleCell)
                {
                    e.Value = it.Value.Replace('\n', ' ');
                    if (e.Role == RoleText) e.Text = it.Value;
                }
                e.Rect = it.Rect;
                e.Writable = it.Writable;
                e.Inside = e.Role == RoleListItem || e.Role == RoleOutlineItem || e.Role == RoleCell || e.Role == RoleRow;
                if (e.Name.Length == 0 && !Actionable(e.Role)) continue;
                List<Rectangle> same;
                if (e.Name.Length > 0 && known.TryGetValue(e.Name, out same) && same.Exists(delegate (Rectangle r) { return Near(r, e.Rect); })) continue;
                AppElement prev = res.Count > 0 ? res[res.Count - 1] : null;
                if (prev != null && e.Name.Length > 0 && prev.Name == e.Name && prev.Rect.Contains(e.Rect))
                {
                    if (Actionable(e.Role) || !Actionable(prev.Role)) res[res.Count - 1] = e;
                    continue;
                }
                if (useful >= room) { cut = true; break; }
                res.Add(e);
                useful++;
            }
            return res;
        }

        static bool Near(Rectangle a, Rectangle b)
        {
            return Math.Abs(a.X - b.X) <= 3 && Math.Abs(a.Y - b.Y) <= 3 && Math.Abs(a.Width - b.Width) <= 3 && Math.Abs(a.Height - b.Height) <= 3;
        }

        static void Walk(IAccessible acc, int depth, List<AppElement> list, WalkBudget b, DateTime until, CancelToken ct, List<KeyValuePair<AppElement, IAccessible>> later, int cap)
        {
            if (depth > 30) return;
            int count = 0;
            try { count = acc.accChildCount; } catch { return; }
            if (count <= 0) return;
            if (b.Full || DateTime.UtcNow > until || (ct != null && ct.IsCancelled)) { b.Cut = true; return; }
            int total = count;
            count = Math.Min(count, cap);
            object[] kids = new object[count];
            int got = 0;
            try { if (AccessibleChildren(acc, 0, count, kids, out got) < 0) return; } catch { return; }
            if (total > count && cap < 300 && got == count)
            {
                object[] shown = InView(acc, total, cap, until);
                if (shown != null) { kids = shown; got = shown.Length; }
                AppElement more = new AppElement();
                more.Name = "(" + (total - got).ToString(CultureInfo.InvariantCulture) + " more items in this list are not shown" + (shown != null ? "; these are the ones in view, so scroll the list to bring others into view" : "") + ")";
                more.Rect = Rectangle.Empty;
                try { Walk2(acc, kids, got, depth, list, b, until, ct, later, cap); }
                finally { lock (list) list.Add(more); }
                return;
            }
            if (total > count) b.Cut = true;
            Walk2(acc, kids, got, depth, list, b, until, ct, later, cap);
        }

        static object[] InView(IAccessible acc, int total, int cap, DateTime until)
        {
            int scan = Math.Min(total, 3000);
            object[] all = new object[scan];
            int got = 0;
            try { if (AccessibleChildren(acc, 0, scan, all, out got) < 0 || got <= cap) return null; } catch { return null; }
            List<int> states = new List<int>();
            for (int i = 0; i < got; i++)
            {
                if ((i & 63) == 0 && DateTime.UtcNow > until) break;
                object k = all[i];
                int st = -1;
                try
                {
                    object o = k is IAccessible ? ((IAccessible)k).get_accState(0) : k is int ? acc.get_accState(k) : null;
                    if (o is int) st = (int)o;
                }
                catch { }
                states.Add(st);
            }
            List<int> pick = InViewIndexes(states, cap);
            if (pick == null) return null;
            object[] res = new object[pick.Count];
            for (int i = 0; i < pick.Count; i++) res[i] = all[pick[i]];
            return res;
        }

        public static bool OutOfView(AppElement e, Rectangle window)
        {
            if ((e.State & StateOffscreen) != 0) return true;
            return e.Rect.Width > 0 && e.Rect.Height > 0 && !e.Rect.IntersectsWith(window);
        }

        public static List<AppElement> Page(List<AppElement> items, Rectangle window, int size, int part, out int more, out bool away)
        {
            List<AppElement> reach;
            return Page(items, window, size, part, out more, out away, out reach);
        }

        public static List<AppElement> Page(List<AppElement> items, Rectangle window, int size, int part, out int more, out bool away, out List<AppElement> reach)
        {
            more = 0;
            away = false;
            reach = new List<AppElement>(items);
            if (items.Count <= size) return part <= 1 ? new List<AppElement>(items) : new List<AppElement>();
            List<int> order = new List<int>();
            for (int i = 0; i < items.Count; i++) if (!OutOfView(items[i], window)) order.Add(i);
            for (int i = 0; i < items.Count; i++) if (OutOfView(items[i], window)) order.Add(i);
            int from = Math.Max(0, (part - 1) * size), to = Math.Min(items.Count, part * size);
            List<int> pick = new List<int>(), seen = new List<int>();
            for (int i = from; i < to; i++) pick.Add(order[i]);
            for (int i = 0; i < to; i++) seen.Add(order[i]);
            pick.Sort();
            seen.Sort();
            reach = new List<AppElement>();
            foreach (int i in seen) reach.Add(items[i]);
            List<AppElement> res = new List<AppElement>();
            foreach (int i in pick) res.Add(items[i]);
            more = Math.Max(0, items.Count - Math.Max(to, from));
            if (more > 0)
            {
                away = true;
                for (int i = items.Count - more; i < order.Count; i++) if (!OutOfView(items[order[i]], window)) { away = false; break; }
            }
            return res;
        }

        public static List<int> InViewIndexes(IList<int> states, int cap)
        {
            List<int> pick = new List<int>();
            for (int i = 0; i < states.Count && pick.Count < cap; i++)
            {
                int st = states[i];
                if (st < 0 || (st & (StateInvisible | StateOffscreen)) != 0) continue;
                pick.Add(i);
            }
            if (pick.Count == 0 || pick[0] == 0) return null;
            return pick;
        }

        static void Walk2(IAccessible acc, object[] kids, int got, int depth, List<AppElement> list, WalkBudget b, DateTime until, CancelToken ct, List<KeyValuePair<AppElement, IAccessible>> later, int cap)
        {
            for (int i = 0; i < got; i++)
            {
                if (b.Full || DateTime.UtcNow > until) { b.Cut = true; break; }
                object k = kids[i];
                IAccessible child = k as IAccessible;
                AppElement e = new AppElement();
                if (child != null) { e.Acc = child; e.Child = 0; }
                else if (k is int) { e.Acc = acc; e.Child = k; }
                else continue;
                try
                {
                    object role = e.Acc.get_accRole(e.Child);
                    e.Role = role is int ? (int)role : 0;
                    object st = e.Acc.get_accState(e.Child);
                    e.State = st is int ? (int)st : 0;
                }
                catch { continue; }
                b.Raw++;
                if ((e.State & StateInvisible) != 0 || (depth == 0 && i == 0 && e.Role == RoleMenuBar && later != null)) continue;
                e.Inside = later == null || e.Role == RoleListItem || e.Role == RoleOutlineItem || e.Role == RoleCell || e.Role == RoleRow;
                try { e.Name = (e.Acc.get_accName(e.Child) ?? "").Replace('\n', ' ').Trim(); } catch { }
                try
                {
                    if (e.Role == RoleText || e.Role == RoleCombo || e.Role == RoleSlider || e.Role == RoleSpin || e.Role == RoleCell)
                    {
                        string raw = e.Acc.get_accValue(e.Child) ?? "";
                        if (e.Role == RoleCell && raw == "(null)") raw = "";
                        e.Value = raw.Replace('\n', ' ');
                        if (e.Role == RoleText) e.Text = raw;
                    }
                    else if (e.Role == RoleListItem && e.Name.Length > 0)
                    {
                        string more = (e.Acc.get_accDescription(e.Child) ?? "").Replace('\n', ' ').Trim();
                        if (more.Length > 0 && more != e.Name) e.Details = more;
                    }
                }
                catch { }
                try
                {
                    int l, t, wd, ht;
                    e.Acc.accLocation(out l, out t, out wd, out ht, e.Child);
                    e.Rect = new Rectangle(l, t, wd, ht);
                }
                catch { }
                int at = -1;
                if (e.Role != RoleTitleBar && e.Role != RoleScrollBar && !Echo(list, e)) { lock (list) { at = list.Count; list.Add(e); } b.Seen(e); }
                if (child == null || e.Role == RoleTitleBar || e.Role == RoleScrollBar) continue;
                if (later != null && (e.Role == RoleList || e.Role == RoleOutline || e.Role == RoleTable)) { later.Add(new KeyValuePair<AppElement, IAccessible>(e, child)); continue; }
                if (later == null && (e.Role == RoleListItem || e.Role == RoleOutlineItem) && e.Name.Length > 0) continue;
                Walk(child, depth + 1, list, b, until, ct, later, cap);
                if (at >= 0 && e.Role == RoleWindow) Unwrap(list, at, e, b);
                if (at >= 0 && (e.Role == RoleCombo || e.Role == RoleSpin)) Numbers(list, at, e, b);
            }
        }

        static void Numbers(List<AppElement> list, int at, AppElement e, WalkBudget b)
        {
            lock (list)
            {
                if (at >= list.Count || list[at] != e) return;
                AppElement text = null;
                int spins = 0, buttons = 0;
                for (int j = at + 1; j < list.Count; j++)
                {
                    int r = list[j].Role;
                    if (r == RoleText && text == null) text = list[j];
                    else if (r == RoleSpin) spins++;
                    else if (r == RoleButton) buttons++;
                    else return;
                }
                if (buttons > 2 || spins > 1) return;
                int keep = at;
                if (e.Role == RoleSpin)
                {
                    text = text ?? (at > 0 && list[at - 1].Role == RoleText ? list[at - 1] : null);
                    if (text == null || Math.Abs(text.Rect.Bottom - e.Rect.Bottom) > 12 || e.Rect.Left - text.Rect.Right > 16) return;
                }
                else if (text == null || spins == 0 && !text.Number) return;
                text.Number = true;
                if (text.Name.Length == 0) text.Name = e.Name;
                b.Useful = Math.Max(0, b.Useful - (list.Count - keep - 1));
                list.RemoveRange(keep, list.Count - keep);
                if (!list.Contains(text)) list.Add(text);
            }
        }

        static bool Echo(List<AppElement> list, AppElement e)
        {
            if (e.Name.Length == 0 || Actionable(e.Role)) return false;
            lock (list)
            {
                AppElement prev = list.Count > 0 ? list[list.Count - 1] : null;
                return prev != null && prev.Name == e.Name && (!Actionable(prev.Role) || e.Rect.Width <= 0 || e.Rect.Height <= 0 || prev.Rect.Contains(e.Rect));
            }
        }

        static void Unwrap(List<AppElement> list, int at, AppElement e, WalkBudget b)
        {
            if (e.Name.Length == 0) return;
            lock (list)
            {
                if (at >= list.Count || list[at] != e) return;
                for (int j = at + 1; j < list.Count; j++)
                    if (list[j].Name == e.Name)
                    {
                        list.RemoveAt(at);
                        b.Useful--;
                        return;
                    }
            }
        }

        public static string RoleName(int role)
        {
            switch (role)
            {
                case RoleButton: return "button";
                case RoleCheck: return "checkbox";
                case RoleRadio: return "radio";
                case RoleText: return "textbox";
                case RoleStatic: return "text";
                case RoleLink: return "link";
                case RoleMenuItem: return "menuitem";
                case RoleCombo: return "combobox";
                case RoleList: return "list";
                case RoleListItem: return "listitem";
                case RoleTab: return "tab";
                case RoleOutlineItem: return "treeitem";
                case RoleSlider: return "slider";
                case RoleSpin: return "spinner";
                case RoleCell: return "cell";
                case RoleDropButton: case RoleSplitButton: return "button";
                case RoleMenuBar: return "menubar";
                case RoleGraphic: return "image";
                case RoleDocument: return "document";
                case RoleColumnHeader: return "columnheader";
                case RoleRowHeader: return "rowheader";
                case RolePageTabList: return "tablist";
                case RoleMenuPopup: return "menu";
                case RoleToolbar: return "toolbar";
                case RoleStatusBar: return "statusbar";
                case RoleOutline: return "tree";
                case RoleTable: return "table";
                default: return null;
            }
        }

        public static bool Actionable(int role)
        {
            return role == RoleButton || role == RoleCheck || role == RoleRadio || role == RoleText || role == RoleLink || role == RoleMenuItem || role == RoleCombo ||
                   role == RoleListItem || role == RoleTab || role == RoleOutlineItem || role == RoleSlider || role == RoleSpin || role == RoleDropButton || role == RoleSplitButton || role == RoleCell;
        }

        public static bool IsCell(AppElement e) { return e.Role == RoleCell; }

        public static string Called(AppElement e) { return e.Role == RoleCell && e.Value.Trim().Length > 0 ? e.Value.Trim() : e.Name; }

        public static bool IsRow(AppElement e) { return e.Role == RoleRow; }

        public static int RowEnd(List<AppElement> l, int from, Dictionary<AppElement, string> ids)
        {
            int last = from;
            while (last + 1 < l.Count && l[last + 1].Role == RoleCell && ids.ContainsKey(l[last + 1]) && Math.Abs(l[last + 1].Rect.Y - l[from].Rect.Y) <= 3 && Math.Abs(l[last + 1].Rect.Height - l[from].Rect.Height) <= 6) last++;
            return last;
        }

        public static string DescribeRow(List<AppElement> l, int from, int to, Dictionary<AppElement, string> ids, List<string> heads)
        {
            StringBuilder names = new StringBuilder(), cells = new StringBuilder();
            bool run = true;
            int first = Number(ids[l[from]]), picked = 0;
            string focus = null;
            for (int i = from; i <= to; i++)
            {
                AppElement e = l[i];
                if (Number(ids[e]) != first + i - from) run = false;
                if ((e.State & StateSelected) != 0) picked++;
                if ((e.State & StateFocused) != 0) focus = ids[e];
                string v = e.Value.Trim(), n = e.Name.Trim(), said = v;
                bool made = heads.Exists(delegate(string h) { return h.Length > 0 && n.Length > h.Length + 1 && n.StartsWith(h + " ", StringComparison.Ordinal) && char.IsDigit(n[n.Length - 1]); });
                if (v.Length == 0) said = made ? "" : n;
                else if (n.Length > 0 && !made && n != v) said = n + ": " + v;
                if ((e.State & StateChecked) != 0 && v.Length == 0) said = (said + " checked").Trim();
                cells.Append(i > from ? " | " : "").Append(said.Length > 70 ? said.Substring(0, 67) + "..." : said);
            }
            if (run) names.Append(ids[l[from]]).Append(" to ").Append(ids[l[to]]);
            else for (int i = from; i <= to; i++) names.Append(i > from ? " " : "").Append(ids[l[i]]);
            names.Append(" cells").Append(picked == to - from + 1 ? " selected" : "");
            if (picked > 0 && picked <= to - from) for (int i = from; i <= to; i++) if ((l[i].State & StateSelected) != 0) names.Append(' ').Append(ids[l[i]]).Append(" selected");
            if (focus != null) names.Append(" focus on ").Append(focus);
            return "[" + names + "] " + cells;
        }

        static int Number(string id)
        {
            int n;
            return id.Length > 1 && int.TryParse(id.Substring(1), out n) ? n : -1;
        }

        public static string Describe(AppElement e, string id)
        {
            string role = e.Number ? "number" : RoleName(e.Role) ?? "element";
            StringBuilder sb = new StringBuilder();
            sb.Append('[').Append(id).Append(' ').Append(role);
            if (e.Name.Length > 0) sb.Append(" \"").Append(e.Name.Length > 80 ? e.Name.Substring(0, 80) + "..." : e.Name).Append('"');
            if (e.Details.Length > 0) sb.Append(" (").Append(e.Details.Length > 200 ? e.Details.Substring(0, 200) + "..." : e.Details).Append(')');
            if ((e.State & StateProtected) != 0) sb.Append(" (password)");
            else if (e.Value.Length > 0) sb.Append(" value=\"").Append(e.Value.Length > 100 ? e.Value.Substring(0, 100) + "..." : e.Value).Append('"');
            if (EditableCombo(e)) sb.Append(" editable");
            if ((e.State & StateChecked) != 0) sb.Append(" checked");
            if ((e.State & StateSelected) != 0) sb.Append(" selected");
            if ((e.State & StatePressed) != 0) sb.Append(" pressed");
            if ((e.State & StateExpanded) != 0) sb.Append(" expanded");
            if ((e.State & StateFocused) != 0) sb.Append(" focused");
            if ((e.State & StateUnavailable) != 0) sb.Append(" disabled");
            sb.Append(']');
            return sb.ToString();
        }

        public static bool IsPassword(AppElement e) { return (e.State & StateProtected) != 0; }

        public static string FocusWhenIdle(AppWindow w, CancelToken ct)
        {
            if (!IsWindow(w.Hwnd)) return "the window was closed";
            if (!WaitForUser(ct)) return "stopped by the user";
            return Focus(w);
        }

        public static bool Minimized(AppWindow w)
        {
            if (w == null || w.Menu || Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            try { return Parked(w.Hwnd); } catch { return false; }
        }

        public static void Unminimize(AppWindow w, CancelToken ct)
        {
            if (w == null || w.Menu || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            try
            {
                if (!Parked(w.Hwnd) || !WaitForUser(ct)) return;
                IntPtr before = GetForegroundWindow();
                foreach (int how in new int[] { 4, 9 })
                {
                    if (!Parked(w.Hwnd)) break;
                    ShowWindowAsync(w.Hwnd, how);
                    for (int i = 0; i < 40 && Parked(w.Hwnd); i++) Thread.Sleep(25);
                }
                for (int i = 0; i < 24; i++)
                {
                    Thread.Sleep(25);
                    IntPtr now = GetForegroundWindow();
                    if (now == before || before == IntPtr.Zero || !IsWindow(before) || IsIconic(before)) continue;
                    if (now == w.Hwnd || GetAncestor(now, 3) == w.Hwnd || OwnedBy(now, w.Hwnd)) { SetForegroundWindow(before); break; }
                }
                Refresh(w);
            }
            catch { }
        }

        static bool Parked(IntPtr h)
        {
            RECT r;
            return IsIconic(h) || (GetWindowRect(h, out r) && r.Left <= -30000 && r.Top <= -30000);
        }

        public static void Refresh(AppWindow w)
        {
            if (w == null || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            try
            {
                RECT r;
                if (!Parked(w.Hwnd) && GetWindowRect(w.Hwnd, out r)) w.Rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            }
            catch { }
        }

        public static string Focus(AppWindow w)
        {
            if (!IsWindow(w.Hwnd)) return w.Menu ? "the menu was closed" : "the window was closed";
            if (w.Menu) return IsWindowVisible(w.Hwnd) ? null : "the menu was closed";
            if (IsIconic(w.Hwnd))
            {
                ShowWindow(w.Hwnd, 9);
                for (int i = 0; i < 40 && Parked(w.Hwnd); i++) Thread.Sleep(25);
                Thread.Sleep(120);
                Refresh(w);
            }
            IntPtr root = GetAncestor(w.Hwnd, 3);
            if (root == IntPtr.Zero) root = w.Hwnd;
            IntPtr fg = GetForegroundWindow();
            if (fg == w.Hwnd || fg == root || GetAncestor(fg, 3) == root) return null;
            keybd_event(0x12, 0, 0, UIntPtr.Zero);
            SetForegroundWindow(w.Hwnd);
            keybd_event(0xE8, 0, 0, UIntPtr.Zero);
            keybd_event(0xE8, 0, 2, UIntPtr.Zero);
            keybd_event(0x12, 0, 2, UIntPtr.Zero);
            for (int i = 0; i < 10; i++)
            {
                Thread.Sleep(50);
                fg = GetForegroundWindow();
                if (fg == w.Hwnd || fg == root || GetAncestor(fg, 3) == root || OwnedBy(fg, w.Hwnd)) return null;
            }
            return "Windows did not let the assistant bring \"" + w.Title + "\" to the front. Ask the user to click that window once, then try again.";
        }

        static bool OwnedBy(IntPtr h, IntPtr owner)
        {
            for (int i = 0; i < 6 && h != IntPtr.Zero; i++)
            {
                h = GetWindow(h, 4);
                if (h == owner) return true;
            }
            return false;
        }

        public static bool StillFocused(AppWindow w)
        {
            IntPtr fg = GetForegroundWindow();
            IntPtr root = GetAncestor(w.Hwnd, 3);
            if (root == IntPtr.Zero) root = w.Hwnd;
            int pid;
            GetWindowThreadProcessId(fg, out pid);
            return fg == w.Hwnd || fg == root || GetAncestor(fg, 3) == root || OwnedBy(fg, w.Hwnd) || pid == w.Pid;
        }

        public static bool StaysFocused(AppWindow w)
        {
            for (int i = 0; i < 4; i++)
            {
                if (StillFocused(w)) return true;
                Thread.Sleep(40);
            }
            return StillFocused(w);
        }

        static int InputSize { get { return Marshal.SizeOf(typeof(INPUT)); } }

        static void Mods(MouseSpec m, bool up)
        {
            List<INPUT> l = new List<INPUT>();
            if (m.Ctrl) l.Add(KeyInput(0x11, up));
            if (m.Shift) l.Add(KeyInput(0x10, up));
            if (m.Alt) l.Add(KeyInput(0x12, up));
            if (l.Count > 0) { SendInput((uint)l.Count, l.ToArray(), InputSize); Thread.Sleep(20); }
        }

        static void Button(string button, bool up)
        {
            uint f = button == "right" ? (up ? 0x0010u : 0x0008u) : button == "middle" ? (up ? 0x0040u : 0x0020u) : (up ? 0x0004u : 0x0002u);
            INPUT[] i = new INPUT[1];
            i[0].type = 0;
            i[0].u.mi.dwFlags = f;
            SendInput(1, i, InputSize);
        }

        [ThreadStatic] public static bool Hurry;

        static void Rest(int ms, int hurried) { Thread.Sleep(Hurry ? hurried : ms); }

        static void ShowPointer(int x, int y, bool click)
        {
            int wait = AgentCursor.PointAt(new Point(x, y), click);
            if (click && wait > 0 && !Hurry) Thread.Sleep(Math.Min(wait, 90));
        }

        public static string InFront(AppWindow w, int x, int y, string spot)
        {
            if (w == null || Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
            try
            {
                IntPtr h = WindowFromPoint(new POINTSTRUCT(x, y));
                if (h == IntPtr.Zero) return spot + " is off the screen";
                int pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == w.Pid) return null;
                IntPtr root = GetAncestor(h, 2);
                if (root == IntPtr.Zero) root = h;
                if (root == w.Hwnd || root == GetAncestor(w.Hwnd, 2) || OwnedBy(root, w.Hwnd)) return null;
                if (pid == OwnPid && AppHighlight.Dodge(x, y))
                {
                    Thread.Sleep(80);
                    GetWindowThreadProcessId(WindowFromPoint(new POINTSTRUCT(x, y)), out pid);
                    if (pid == w.Pid) return null;
                }
                string whose = null;
                try { using (Process p = Process.GetProcessById(pid)) whose = p.ProcessName; } catch { }
                return (pid == OwnPid ? "Mingent's own window" : string.IsNullOrEmpty(whose) ? "another window" : "a window of " + whose) + " is in front of " + spot;
            }
            catch { return spot + " could not be checked"; }
        }

        public static bool KeysToPopup(AppWindow w, List<AppWindow> popups)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            int fpid;
            GetWindowThreadProcessId(GetForegroundWindow(), out fpid);
            if (fpid != w.Pid) return false;
            if (InMenuMode(w.Hwnd)) return true;
            if (popups == null) return false;
            foreach (AppWindow p in popups) if (p.Menu && InMenuMode(p.Hwnd)) return true;
            bool inside = false;
            RunTimed(delegate
            {
                foreach (AppWindow p in popups)
                {
                    if (p.Menu) continue;
                    Refresh(p);
                    try { if (Uia.LightDismissFocus(p.Hwnd, p.Rect)) { inside = true; return; } } catch { }
                }
            }, 3000);
            return inside;
        }

        static bool InMenuMode(IntPtr hwnd)
        {
            GUITHREADINFO g = new GUITHREADINFO();
            g.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
            int thread = GetWindowThreadProcessId(hwnd, IntPtr.Zero);
            return thread != 0 && GetGUIThreadInfo(thread, ref g) && (g.flags & 0x4) != 0;
        }

        public static string NotDone(string why, string nothing)
        {
            string s = why + ", so " + nothing + ".";
            if (why.StartsWith("Mingent's own window", StringComparison.Ordinal)) return s + " Use a part of the program that Mingent doesn't cover, or ask the user to move the two windows apart.";
            if (why.StartsWith("another window", StringComparison.Ordinal)) return s + " It may be a notification or a window that stays on top: try again in a moment, or ask the user to move it.";
            return s;
        }

        [DllImport("user32.dll")] static extern int GetDoubleClickTime();
        [ThreadStatic] public static bool Singles;
        static int clickedAt;
        static Point clickedSpot = new Point(-9999, -9999);
        public static readonly Dictionary<int, object> Owners = new Dictionary<int, object>();

        static void KeepSingle(int x, int y)
        {
            if (!Singles || Math.Abs(x - clickedSpot.X) > 6 || Math.Abs(y - clickedSpot.Y) > 6) return;
            int gone = unchecked(Environment.TickCount - clickedAt), most = GetDoubleClickTime();
            if (gone >= 0 && gone < most) Thread.Sleep(most - gone + 15);
        }

        public static string Click(AppWindow w, int x, int y, MouseSpec m)
        {
            if (m == null) m = new MouseSpec();
            string front = InFront(w, x, y, "that spot");
            if (front != null) return front;
            if (m.Clicks <= 1) KeepSingle(x, y);
            ShowPointer(x, y, true);
            POINT old;
            GetCursorPos(out old);
            Approach(x, y, 15);
            front = InFront(w, x, y, "that spot");
            if (front != null) { MoveTo(old.X, old.Y); return front; }
            Mods(m, false);
            try
            {
                for (int i = 0; i < Math.Max(1, m.Clicks); i++)
                {
                    Button(m.Button, false);
                    if (m.HoldMs > 0 && i == m.Clicks - 1) Thread.Sleep(m.HoldMs); else Rest(20, 8);
                    Button(m.Button, true);
                    Rest(15, 6);
                }
            }
            finally { Mods(m, true); }
            clickedAt = Environment.TickCount;
            clickedSpot = new Point(x, y);
            Rest(25, 6);
            if (m.HoldMs == 0) { Unstick(); MoveTo(old.X, old.Y); }
            return null;
        }

        public static string Hover(AppWindow w, int x, int y)
        {
            string front = InFront(w, x, y, "that spot");
            if (front != null) return front;
            ShowPointer(x, y, false);
            Approach(x, y, 60);
            MoveTo(x + 1, y);
            Thread.Sleep(30);
            MoveTo(x, y);
            return null;
        }

        public static string Wheel(AppWindow w, int x, int y, bool horizontal, int notches)
        {
            string front = InFront(w, x, y, "that spot");
            if (front != null) return front;
            ShowPointer(x, y, false);
            POINT old;
            GetCursorPos(out old);
            Approach(x, y, 15);
            front = InFront(w, x, y, "that spot");
            if (front != null) { MoveTo(old.X, old.Y); return front; }
            int left = Math.Max(-200, Math.Min(200, notches));
            while (left != 0)
            {
                int step = Math.Max(-5, Math.Min(5, left));
                INPUT[] i = new INPUT[1];
                i[0].type = 0;
                i[0].u.mi.dwFlags = horizontal ? 0x01000u : 0x0800u;
                i[0].u.mi.mouseData = unchecked((uint)(step * 120));
                SendInput(1, i, InputSize);
                left -= step;
                Thread.Sleep(12);
            }
            Thread.Sleep(40);
            MoveTo(old.X, old.Y);
            return null;
        }

        public static string Drag(AppWindow w, int x1, int y1, int x2, int y2)
        {
            string front = InFront(w, x1, y1, "the start of the drag") ?? InFront(w, x2, y2, "the end of the drag");
            if (front != null) return front;
            ShowPointer(x1, y1, true);
            AgentCursor.PointAt(new Point(x2, y2), false);
            POINT old;
            GetCursorPos(out old);
            Approach(x1, y1, 50);
            front = InFront(w, x1, y1, "the start of the drag");
            if (front != null) { MoveTo(old.X, old.Y); return front; }
            Button("left", false);
            try
            {
                Rest(40, 15);
                const int steps = 12;
                for (int k = 1; k <= steps; k++)
                {
                    MoveTo(x1 + (x2 - x1) * k / steps, y1 + (y2 - y1) * k / steps);
                    Rest(8, 4);
                }
                Rest(40, 15);
            }
            finally { Button("left", true); }
            Rest(25, 8);
            Unstick();
            MoveTo(old.X, old.Y);
            return null;
        }

        static readonly int[] Held = { 0x01, 0x02, 0x04, 0x10, 0x11, 0x12, 0x5B, 0x5C };

        public static void Unstick()
        {
            foreach (int vk in Held)
            {
                if ((GetAsyncKeyState(vk) & 0x8000) == 0) continue;
                if (vk <= 0x04) Button(vk == 0x01 ? "left" : vk == 0x02 ? "right" : "middle", true);
                else keybd_event((byte)vk, 0, 2, UIntPtr.Zero);
            }
        }

        public static void UnstickAfterOwnInput()
        {
            if (ownInputSent && unchecked(Environment.TickCount - ownInputTo) < 10000) Unstick();
        }

        public static string Move(AppWindow w, int dx, int dy, CancelToken ct)
        {
            int steps = Math.Max(1, (Math.Max(Math.Abs(dx), Math.Abs(dy)) + 49) / 50);
            int doneX = 0, doneY = 0;
            for (int k = 1; k <= steps; k++)
            {
                if (ct != null && ct.IsCancelled) return "stopped by the user after moving the mouse by " + doneX + "," + doneY;
                if (!StaysFocused(w)) return "the mouse stopped after moving by " + doneX + "," + doneY + " of " + dx + "," + dy + " because another window came to the front";
                int toX = (int)((long)dx * k / steps), toY = (int)((long)dy * k / steps);
                INPUT[] i = new INPUT[1];
                i[0].type = 0;
                i[0].u.mi.dx = toX - doneX;
                i[0].u.mi.dy = toY - doneY;
                i[0].u.mi.dwFlags = 0x0001;
                SendInput(1, i, InputSize);
                doneX = toX;
                doneY = toY;
                Thread.Sleep(10);
            }
            return null;
        }

        public static string Press(AppWindow w, List<KeyPress> keys) { return Press(w, keys, 0, null); }

        public static string Press(AppWindow w, List<KeyPress> keys, int holdMs, CancelToken ct)
        {
            int tid = GetWindowThreadProcessId(w.Hwnd, IntPtr.Zero);
            IntPtr hkl = GetKeyboardLayout(tid);
            for (int n = 0; n < keys.Count; n++)
            {
                KeyPress k = keys[n];
                string sys = null;
                foreach (KeyPress part in KeyCombo.Parts(k)) if (sys == null) sys = SystemKey(part);
                if (sys != null) return sys;
                if (ct != null && ct.IsCancelled) return "stopped by the user";
                if (!StaysFocused(w)) return "the keys stopped after " + n + " of " + keys.Count + " because another window came to the front";
                List<ushort> mods = new List<ushort>();
                ushort vk;
                bool ext = k.Extended;
                if (k.Printable && k.Char != 0)
                {
                    short r = VkKeyScanEx(k.Char, hkl);
                    if (r == -1)
                    {
                        if (k.Ctrl || k.Alt || holdMs > 0 || k.With != null) return "\"" + k.Label + "\" can't be " + (holdMs > 0 ? "held" : "pressed") + ": the character " + k.Char + " is not on this keyboard layout";
                        TypeChar(k.Char);
                        continue;
                    }
                    vk = (ushort)(r & 0xFF);
                    bool shift = (r & 0x100) != 0 || k.Shift;
                    if (k.Char >= 'A' && k.Char <= 'Z' && !k.Shift && (k.Ctrl || k.Alt || k.With != null)) shift = false;
                    if (k.Ctrl || (r & 0x200) != 0) mods.Add(0x11);
                    if (k.Alt || (r & 0x400) != 0) mods.Add(0x12);
                    if (shift) mods.Add(0x10);
                }
                else
                {
                    vk = (ushort)k.Vk;
                    if (k.Ctrl) mods.Add(0x11);
                    if (k.Alt) mods.Add(0x12);
                    if (k.Shift) mods.Add(0x10);
                }
                if (holdMs <= 0 && k.With == null) Key(vk, mods, ext);
                else
                {
                    List<ushort> with = new List<ushort>();
                    List<bool> withExt = new List<bool>();
                    if (k.With != null)
                        foreach (KeyPress x in k.With)
                        {
                            ushort xv = (ushort)x.Vk;
                            if (x.Printable && x.Char != 0)
                            {
                                short r = VkKeyScanEx(x.Char, hkl);
                                if (r == -1) return "\"" + k.Label + "\" can't be pressed: the character " + x.Char + " is not on this keyboard layout";
                                xv = (ushort)(r & 0xFF);
                            }
                            with.Add(xv);
                            withExt.Add(x.Extended);
                        }
                    string lost = Hold(w, vk, ext, mods, with, withExt, holdMs, ct);
                    if (lost != null) return lost;
                }
                if (n + 1 < keys.Count) Thread.Sleep(k.Code == "Enter" || k.Code == "Tab" ? 50 : 12);
            }
            return null;
        }

        static string Hold(AppWindow w, ushort vk, bool ext, List<ushort> mods, List<ushort> with, List<bool> withExt, int holdMs, CancelToken ct)
        {
            List<INPUT> pressed = new List<INPUT>();
            string why = null;
            try
            {
                foreach (ushort m in mods) { Send(KeyInput(m, false)); pressed.Add(KeyInput(m, true)); Thread.Sleep(15); }
                for (int i = 0; i < with.Count; i++) { Send(Ext(KeyInput(with[i], false), withExt[i])); pressed.Add(Ext(KeyInput(with[i], true), withExt[i])); Thread.Sleep(15); }
                Send(Ext(KeyInput(vk, false), ext));
                pressed.Add(Ext(KeyInput(vk, true), ext));
                if (holdMs <= 0) { Thread.Sleep(40); return null; }
                DateTime start = DateTime.UtcNow, end = start.AddMilliseconds(holdMs), next = start.AddMilliseconds(500);
                while (DateTime.UtcNow < end)
                {
                    if (ct != null && ct.IsCancelled) { why = "stopped by the user; the keys were let go"; break; }
                    if (!StillFocused(w)) { why = "the keys were let go after " + (int)(DateTime.UtcNow - start).TotalMilliseconds + " ms because another window came to the front"; break; }
                    if (DateTime.UtcNow >= next) { Send(Ext(KeyInput(vk, false), ext)); next = next.AddMilliseconds(80); }
                    Thread.Sleep(15);
                }
            }
            finally
            {
                for (int i = pressed.Count - 1; i >= 0; i--) { Send(pressed[i]); Thread.Sleep(10); }
            }
            return why;
        }

        static INPUT Ext(INPUT i, bool extended)
        {
            if (extended) i.u.ki.flags |= 0x0001;
            return i;
        }

        static void Send(INPUT i)
        {
            INPUT[] one = { i };
            SendInput(1, one, InputSize);
        }

        static void TypeChar(char c)
        {
            INPUT[] inputs = new INPUT[2];
            inputs[0].type = 1; inputs[0].u.ki.scan = c; inputs[0].u.ki.flags = 0x0004;
            inputs[1].type = 1; inputs[1].u.ki.scan = c; inputs[1].u.ki.flags = 0x0004 | 0x0002;
            SendInput(2, inputs, InputSize);
            Thread.Sleep(4);
        }

        public static string Click(AppWindow w, int x, int y, bool right, bool dbl)
        {
            string front = InFront(w, x, y, "that spot");
            if (front != null) return front;
            ShowPointer(x, y, true);
            POINT old;
            GetCursorPos(out old);
            Approach(x, y, 40);
            front = InFront(w, x, y, "that spot");
            if (front != null) { MoveTo(old.X, old.Y); return front; }
            uint down = right ? 0x0008u : 0x0002u, up = right ? 0x0010u : 0x0004u;
            for (int i = 0; i < (dbl ? 2 : 1); i++)
            {
                INPUT[] inputs = new INPUT[2];
                inputs[0].type = 0; inputs[0].u.mi.dwFlags = down;
                inputs[1].type = 0; inputs[1].u.mi.dwFlags = up;
                SendInput(2, inputs, InputSize);
                Thread.Sleep(40);
            }
            Thread.Sleep(60);
            MoveTo(old.X, old.Y);
            return null;
        }

        public static string Type(AppWindow w, string text)
        {
            return Type(w, text, null);
        }

        public static string Type(AppWindow w, string text, CancelToken ct)
        {
            int sent = 0;
            foreach (char c in text)
            {
                if (ct != null && ct.IsCancelled) return "stopped by the user after " + sent + " of " + text.Length + " characters";
                if (!StaysFocused(w)) return "typing stopped because another window came to the front";
                if (sent % 16 == 0 || c == '\n' || c == '\t')
                {
                    string d = NewDialog(w);
                    if (d != null) return d;
                }
                if (c == '\r') continue;
                if (c == '\n') { Key(0x0D, null); sent++; Thread.Sleep(30); continue; }
                if (c == '\t') { Key(0x09, null); sent++; continue; }
                INPUT[] inputs = new INPUT[2];
                inputs[0].type = 1; inputs[0].u.ki.scan = c; inputs[0].u.ki.flags = 0x0004;
                inputs[1].type = 1; inputs[1].u.ki.scan = c; inputs[1].u.ki.flags = 0x0004 | 0x0002;
                SendInput(2, inputs, InputSize);
                sent++;
                if (sent % 4 == 0) Thread.Sleep(3);
            }
            return null;
        }

        public static void Key(ushort vk, List<ushort> mods) { Key(vk, mods, false); }

        public static void Key(ushort vk, List<ushort> mods, bool extended)
        {
            List<INPUT> l = new List<INPUT>();
            if (mods != null) foreach (ushort m in mods) l.Add(KeyInput(m, false));
            INPUT down = KeyInput(vk, false), up = KeyInput(vk, true);
            if (extended) { down.u.ki.flags |= 0x0001; up.u.ki.flags |= 0x0001; }
            l.Add(down);
            l.Add(up);
            if (mods != null) for (int i = mods.Count - 1; i >= 0; i--) l.Add(KeyInput(mods[i], true));
            SendInput((uint)l.Count, l.ToArray(), InputSize);
            Rest(12, 4);
        }

        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint kind);

        static INPUT KeyInput(ushort vk, bool up)
        {
            INPUT i = new INPUT();
            i.type = 1;
            i.u.ki.vk = vk;
            i.u.ki.scan = (ushort)MapVirtualKey(vk, 0);
            uint flags = up ? 0x0002u : 0u;
            if (vk == 0x25 || vk == 0x26 || vk == 0x27 || vk == 0x28 || vk == 0x21 || vk == 0x22 || vk == 0x23 || vk == 0x24 || vk == 0x2D || vk == 0x2E) flags |= 0x0001;
            i.u.ki.flags = flags;
            return i;
        }
    }

    static class ClipboardGuard
    {
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        static readonly object gate = new object();
        static uint owned;

        public static uint Now()
        {
            try { return GetClipboardSequenceNumber(); }
            catch { return 0; }
        }

        public static void AfterCopy(uint before)
        {
            uint now = Now();
            lock (gate) owned = now != 0 && now != before ? now : 0;
        }

        public static bool AgentOwns()
        {
            uint now = Now();
            lock (gate) return now != 0 && now == owned;
        }

        static bool Has(KeyPress k, string code)
        {
            foreach (KeyPress p in KeyCombo.Parts(k)) if (p.Code == code) return true;
            return false;
        }

        public static bool IsCopy(KeyPress k) { return k.Ctrl && !k.Alt && (Has(k, "KeyC") || Has(k, "KeyX") || Has(k, "Insert")) || (k.Shift && !k.Ctrl && !k.Alt && Has(k, "Delete")); }

        public static bool IsPaste(KeyPress k) { return (k.Ctrl && !k.Alt && Has(k, "KeyV")) || (k.Shift && !k.Ctrl && !k.Alt && Has(k, "Insert")); }

        static readonly Regex PasteWords = new Regex(@"^\s*(paste|einf\u00FCgen|coller|pegar|incolla|liit\u00E4|plakken|wklej|\u0432\u0441\u0442\u0430\u0432\u0438\u0442\u044C|klistra in|lim inn|inds\u00E6t|vlo\u017Eit|beilleszt\u00E9s|yap\u0131\u015Ft\u0131r|\u8CBC\u308A\u4ED8\u3051|\u7C98\u8D34|\u8CBC\u4E0A|\uBD99\uC5EC\uB123\uAE30)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool PasteLabel(string name) { return !string.IsNullOrEmpty(name) && PasteWords.IsMatch(name.Replace("&", "")); }
    }

    class AppMark
    {
        public string Id;
        public int X, Y;
    }

    class AppSession
    {
        public int CutShort;
        public readonly Dictionary<IntPtr, bool> Foreign = new Dictionary<IntPtr, bool>();
        public readonly HashSet<int> Turns = new HashSet<int>();
        public readonly Dictionary<string, AppElement> Refs = new Dictionary<string, AppElement>();
        readonly Dictionary<IntPtr, Dictionary<string, KeyValuePair<int, string>>> gone = new Dictionary<IntPtr, Dictionary<string, KeyValuePair<int, string>>>();

        public void Put()
        {
            if (Refs.Count > 0)
            {
                Dictionary<string, KeyValuePair<int, string>> of;
                if (gone.Count > 24) gone.Clear();
                if (!gone.TryGetValue(RefsWindow, out of)) gone[RefsWindow] = of = new Dictionary<string, KeyValuePair<int, string>>();
                if (of.Count > 1500) of.Clear();
                foreach (KeyValuePair<string, AppElement> kv in Refs) of[kv.Key] = new KeyValuePair<int, string>(kv.Value.Role, kv.Value.Name ?? "");
            }
            Refs.Clear();
        }

        public bool Get(string r, out AppElement el)
        {
            if (Refs.TryGetValue(r, out el)) return true;
            Dictionary<string, KeyValuePair<int, string>> of;
            KeyValuePair<int, string> was;
            if (!gone.TryGetValue(RefsWindow, out of) || !of.TryGetValue(r, out was) || was.Value.Trim().Length == 0) return false;
            AppElement same = null;
            foreach (AppElement e in Refs.Values)
                if (e.Role == was.Key && e.Name == was.Value) { if (same != null) return false; same = e; }
            el = same;
            return same != null;
        }

        public IntPtr HomeOf(string r)
        {
            foreach (KeyValuePair<IntPtr, Dictionary<string, KeyValuePair<int, string>>> kv in gone) if (kv.Value.ContainsKey(r)) return kv.Key;
            return IntPtr.Zero;
        }

        public HashSet<IntPtr> Before, BeforeAll;
        public int BeforePid;
        public readonly Dictionary<IntPtr, DateTime> Woken = new Dictionary<IntPtr, DateTime>();

        public bool Wake(IntPtr hwnd)
        {
            DateTime last, now = DateTime.UtcNow;
            if (Woken.TryGetValue(hwnd, out last) && (now - last).TotalSeconds < 60) return false;
            Woken[hwnd] = now;
            return true;
        }
        public readonly Dictionary<string, Dictionary<string, AppMark>> Marks = new Dictionary<string, Dictionary<string, AppMark>>(StringComparer.Ordinal);
        public IntPtr RefsWindow = IntPtr.Zero, Shown = IntPtr.Zero, Opened = IntPtr.Zero;
        public bool Quick; public bool Soon;

        public bool Knew(string id)
        {
            foreach (Dictionary<string, AppMark> d in Marks.Values) foreach (AppMark m in d.Values) if (m.Id == id) return true;
            return false;
        }

        public string Head, Body, ToldHead;
        public readonly List<string> Typed = new List<string>();
        public int RefsThread;
        public int Next;

        public List<string> Ids(string window, Point origin, List<AppElement> controls, List<AppElement> all)
        {
            Dictionary<string, int> count = new Dictionary<string, int>(StringComparer.Ordinal);
            if (all != null)
                foreach (AppElement e in all)
                {
                    if (!AppControl.Actionable(e.Role)) continue;
                    int c;
                    count.TryGetValue(MarkKey(e), out c);
                    count[MarkKey(e)] = c + 1;
                }
            Dictionary<string, AppMark> before;
            Marks.TryGetValue(window, out before);
            Dictionary<string, AppMark> now = new Dictionary<string, AppMark>(StringComparer.Ordinal);
            List<string> ids = new List<string>();
            foreach (AppElement e in controls)
            {
                string key = MarkKey(e);
                int x = e.Rect.X - origin.X, y = e.Rect.Y - origin.Y, seen;
                bool single = !e.Inside && count.TryGetValue(key, out seen) && seen == 1, own = single && e.Name.Length > 0;
                if (!single && all != null)
                {
                    key += "\u0001" + x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + "\u0001" + Row(e, all);
                    single = !now.ContainsKey(key);
                }
                AppMark m;
                string id = single && before != null && before.TryGetValue(key, out m) && (own || Math.Abs(m.X - x) <= 2 && Math.Abs(m.Y - y) <= 2)
                    ? m.Id : "a" + (++Next).ToString(CultureInfo.InvariantCulture);
                if (single)
                {
                    AppMark mark = new AppMark();
                    mark.Id = id;
                    mark.X = x;
                    mark.Y = y;
                    now[key] = mark;
                }
                ids.Add(id);
            }
            Marks[window] = now;
            return ids;
        }

        static string Row(AppElement e, List<AppElement> all)
        {
            List<KeyValuePair<int, string>> l = new List<KeyValuePair<int, string>>();
            int mid = e.Rect.Y + e.Rect.Height / 2;
            foreach (AppElement x in all)
            {
                if (x == e || x.Name.Length == 0 || x.Rect.Height <= 0) continue;
                if (Math.Abs(x.Rect.Y + x.Rect.Height / 2 - mid) <= Math.Max(4, Math.Min(x.Rect.Height, e.Rect.Height) / 2)) l.Add(new KeyValuePair<int, string>(x.Rect.X, x.Name.Length > 40 ? x.Name.Substring(0, 40) : x.Name));
            }
            l.Sort(delegate(KeyValuePair<int, string> p, KeyValuePair<int, string> q) { int c = p.Key.CompareTo(q.Key); return c != 0 ? c : string.CompareOrdinal(p.Value, q.Value); });
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < l.Count && i < 8; i++) sb.Append(l[i].Value).Append('\u0002');
            return sb.ToString();
        }

        static string MarkKey(AppElement e) { return e.Role.ToString(CultureInfo.InvariantCulture) + "\u0001" + e.Name; }
        public IntPtr ShotWindow = IntPtr.Zero;
        public double ShotScale = 1;
        public int ShotW, ShotH;
        public Size ShotOf;
        public readonly Dictionary<string, AppGrant> Grants = new Dictionary<string, AppGrant>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<IntPtr, KeyValuePair<int, int>> WinIds = new Dictionary<IntPtr, KeyValuePair<int, int>>();
        public int NextWin = 1;
    }

    abstract class AppTool : AgentTool
    {
        static readonly Dictionary<AgentSession, AppSession> states = new Dictionary<AgentSession, AppSession>();
        public bool Blind;

        protected string Spot { get { return Blind ? "x/y in the window" : "x/y in the last picture"; } }
        protected string Px(string axis) { return Blind ? axis + " in the window, in pixels from its " + (axis == "X" ? "left" : "top") + " edge as app_read gives it" : axis + " position in the screenshot"; }

        protected static AppSession State(ToolContext ctx)
        {
            lock (states)
            {
                AppSession s;
                if (!states.TryGetValue(ctx.Session, out s)) { s = new AppSession(); states[ctx.Session] = s; }
                if (s.RefsThread != Thread.CurrentThread.ManagedThreadId) { s.Put(); s.RefsThread = Thread.CurrentThread.ManagedThreadId; }
                return s;
            }
        }

        protected static Dictionary<string, object> WindowArg() { return P("string", "Which window: w1, w2... from app_read, or part of its title (default: the program's front window)"); }

        public static void ForgetGrants(AgentSession session)
        {
            AppSession st;
            lock (states) if (session == null || !states.TryGetValue(session, out st)) return;
            lock (st.Grants) st.Grants.Clear();
        }

        public static Dictionary<string, AppGrant> GrantsOf(AgentSession session)
        {
            AppSession st;
            lock (states) if (session == null || !states.TryGetValue(session, out st)) return null;
            lock (st.Grants) return new Dictionary<string, AppGrant>(st.Grants, StringComparer.OrdinalIgnoreCase);
        }

        protected static Dictionary<string, AppGrant> Grants(ToolContext ctx)
        {
            if (ctx.Cfg == null || !ctx.Cfg.OtherApps) return null;
            AppSession st = State(ctx);
            lock (st.Grants) return new Dictionary<string, AppGrant>(st.Grants, StringComparer.OrdinalIgnoreCase);
        }

        static List<AppWindow> Popups(ToolContext ctx, AppWindow w)
        {
            List<AppWindow> l = new List<AppWindow>();
            foreach (AppWindow x in All(ctx))
                if (x.Pid == w.Pid && x.Hwnd != w.Hwnd && !x.Veiled && (x.Menu || AppControl.IsPopup(x.Class))) l.Add(x);
            return l;
        }

        protected static string ClosePopups(ToolContext ctx, AppWindow w, Point spot, out bool left)
        {
            left = false;
            if (w.Menu || AppControl.IsPopup(w.Class)) return null;
            List<AppWindow> open = Popups(ctx, w);
            if (open.Count == 0) return null;
            if (!spot.IsEmpty)
                foreach (AppWindow p in open)
                {
                    AppControl.Refresh(p);
                    if (p.Rect.Contains(spot)) return null;
                }
            bool tried = false;
            for (int i = 0; i < 3 && AppControl.KeysToPopup(w, open); i++)
            {
                tried = true;
                AppControl.Key(0x1B, null);
                ctx.Ct.Sleep(250);
                open = Popups(ctx, w);
            }
            if (!tried) return null;
            if (AppControl.KeysToPopup(w, open)) { left = true; return null; }
            return "Mingent closed the program's open pop-up first, since a click outside a pop-up only closes it";
        }

        protected static string LeftNote(ToolContext ctx, AppWindow w, bool left)
        {
            if (!left || Popups(ctx, w).Count > 0) return null;
            return "A pop-up of the program was open, and this closed it. Programs often use a click outside a pop-up only to close it, so check that it did what you wanted";
        }

        static bool Others2(ToolContext ctx, AppSession st, AppWindow w)
        {
            object who;
            lock (AppControl.Owners) if (AppControl.Owners.TryGetValue(w.Pid, out who)) return who != (object)ctx.Session;
            bool other;
            lock (st.WinIds) if (st.Foreign.TryGetValue(w.Hwnd, out other)) return other;
            string exe = AppControl.ExePath(w.Pid), files = MinGent.Program.FilesDir;
            other = exe != null && files != null && !string.IsNullOrEmpty(ctx.Workspace) && AgentPaths.IsInside(exe, files) && !AgentPaths.IsInside(exe, ctx.Workspace);
            lock (st.WinIds) st.Foreign[w.Hwnd] = other;
            return other;
        }

        protected static List<AppWindow> All(ToolContext ctx)
        {
            AppSession st = State(ctx);
            List<AppWindow> all = AppControl.Windows(Grants(ctx));
            lock (st.WinIds)
            {
                foreach (AppWindow w in all)
                {
                    KeyValuePair<int, int> known;
                    if (st.WinIds.TryGetValue(w.Hwnd, out known) && known.Value == w.Pid) w.Id = known.Key;
                    else
                    {
                        w.Id = st.NextWin++;
                        st.WinIds[w.Hwnd] = new KeyValuePair<int, int>(w.Id, w.Pid);
                    }
                }
            }
            foreach (AppWindow w in all) w.Other = Others2(ctx, st, w);
            foreach (AppWindow w in all)
            {
                if (w.Granted || w.Terminal) continue;
                w.Barred = AppControl.Allowed(w) != null;
                if (!w.Barred && Restricted(ctx, w, false) == null) continue;
                w.Veiled = true;
                w.Behind = w.Title;
                w.Title = "";
            }
            return all;
        }

        protected static AppGrant GrantFor(ToolContext ctx, AppWindow w)
        {
            string exe = AppControl.ExePath(w.Pid);
            if (exe == null) return null;
            AppSession st = State(ctx);
            AppGrant g;
            lock (st.Grants) return st.Grants.TryGetValue(exe.ToLowerInvariant(), out g) ? g : null;
        }

        protected virtual string Act { get { return "look"; } }

        public static string TierGate(AppWindow w, string act) { return TierGate(w, act, true); }

        public static string TierGate(AppWindow w, string act, bool vision)
        {
            if (w == null || !w.Granted || w.Tier == AppTier.Full) return null;
            if (act == "look" || act == "scroll" || act == "hover") return null;
            string kind = AppControl.Kind(w.Process, w.Class);
            return "'" + w.Process + "' is " + kind + " the user opened, so you may only look at it, scroll and hover. " +
                   (kind == "a web browser" ? "To open pages, click or type on the web, use Mingent's own browser." :
                    kind == "a terminal" ? "Run commands with run_command instead." :
                    kind == "File Explorer" ? "Work with files through your file tools instead." :
                    "Change files with your file tools and run commands with run_command instead.") +
                   (AppControl.AlwaysLook(w.Process) ? "" : AppControl.Unlocked ? " The user has switched on " + AppControl.Switch + ": ask again to click and type in it." : AppControl.LockedNote);
        }

        protected static string Restricted(ToolContext ctx, AppWindow w, bool ask)
        {
            if (w.Granted || w.Terminal || !AppControl.Limited(w.Process, w.Class)) return null;
            if (!AppControl.Unlocked || AppControl.Allowed(w) != null) return "'" + w.Process + "' is off limits";
            PermissionState ps = ctx.Session.Perms;
            string key = "restricted:" + UseName(w);
            lock (ps.AskLock) if (ps.AllowedKeys.Contains(key)) return null;
            if (!ask) return "not allowed yet";
            string exe = AppControl.ExePath(w.Pid) ?? w.Process;
            return AskRestricted(ctx, key, AppControl.FriendlyName(exe, w.Process), exe, AppControl.Kind(w.Process, w.Class), w.Adopted);
        }

        public static string AskRestricted(ToolContext ctx, string key, string name, string exe, string kind, bool adopted)
        {
            PermissionState ps = ctx.Session.Perms;
            PermissionAsk a = new PermissionAsk();
            a.Kind = "app";
            a.EvenInFull = true;
            a.AllowRemember = false;
            a.Category = "";
            a.High = true;
            a.Title = "Let the agent use " + name;
            a.Detail = exe;
            a.Where = "Until this chat ends";
            a.Reason = (adopted ? "Windows opened this program for something the agent did in this chat. " : "The agent started this program in this chat. ") + (AppControl.Risk(kind) ?? "The agent will see its windows and can click and type in them.") +
                       (ps.WebGuard && ps.Tainted ? " " + ps.HasRead + " (" + ps.TaintSource + "), so make sure " + ps.Planter + " didn't slip in this request." : "");
            a.Key = key;
            if (!ctx.Approve(a)) return "The user did not allow using " + name + ". Don't try to reach it another way; continue without it or ask the user.";
            lock (ps.AskLock) ps.AllowedKeys.Add(key);
            return null;
        }

        protected string Gate(ToolContext ctx, AppWindow w, bool acting)
        {
            return Gate(ctx, w, acting, false, acting ? Act : "look");
        }

        protected string Gate(ToolContext ctx, AppWindow w, bool acting, bool cancelOnly)
        {
            return Gate(ctx, w, acting, cancelOnly, acting ? Act : "look");
        }

        protected static bool OwnWork(ToolContext ctx, AppWindow w)
        {
            string exe = w == null || w.Terminal ? null : AppControl.ExePath(w.Pid);
            if (exe == null || AgentPaths.Foreign(exe)) return false;
            if (!string.IsNullOrEmpty(ctx.Workspace) && AgentPaths.IsInside(exe, ctx.Workspace)) return true;
            return !w.Granted && !w.Adopted && AppControl.Trusted(w, ctx.Workspace);
        }

        protected string Gate(ToolContext ctx, AppWindow w, bool acting, bool cancelOnly, string act)
        {
            ctx.AppOwn = OwnWork(ctx, w);
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return "app control only works on Windows";
            string why = AppControl.Allowed(w);
            if (why != null) return why;
            string tier = TierGate(w, act, ctx.Cfg.Vision);
            if (tier != null) return tier;
            bool arrange = ctx.Cfg.SideBySide;
            bool early = arrange && !w.Granted && !w.Adopted && !Refused(ctx, w);
            if (early) SideBySide(ctx, w);
            AppHighlight.Show(w.Hwnd);
            string denied = Check(ctx, w, acting, cancelOnly, act);
            if (denied != null) { AppHighlight.Hide(); return denied; }
            if (!early && arrange) SideBySide(ctx, w);
            if (acting) Remember(ctx, w);
            return null;
        }

        static string GrantCheck(ToolContext ctx, AppWindow w, bool acting, bool tainted)
        {
            AppGrant g = GrantFor(ctx, w);
            if (g == null) return "The user has not allowed '" + w.Process + "' in this chat. Name it in app first, and Mingent asks them.";
            if (!acting || !tainted || g.SawWeb) return null;
            PermissionAsk a = new PermissionAsk();
            a.Kind = "app";
            a.EvenInFull = true;
            a.AllowRemember = false;
            a.Category = "";
            a.Title = "Keep letting the agent use " + g.Name;
            a.Detail = g.Exe;
            a.Reason = ctx.Session.Perms.HasRead + " since you allowed " + g.Name + ", and " + ctx.Session.Perms.Planter + " could have slipped in instructions. The agent wants to " + (g.Tier == AppTier.Full ? "click and type" : "click") + " in it again.";
            a.Key = "appgrant-web:" + g.Exe.ToLowerInvariant();
            if (!ctx.Approve(a)) return "The user did not allow using " + g.Name + " again after this chat read web content. Don't try to reach it another way.";
            g.SawWeb = true;
            return null;
        }

        protected static void SideBySide(ToolContext ctx, AppWindow w)
        {
            if (!AppHighlight.Arrange(w.Hwnd, OwnWork(ctx, w))) return;
            ctx.Ct.Sleep(400);
            AppControl.Refresh(w);
        }

        static bool Refused(ToolContext ctx, AppWindow w)
        {
            string exe = UseName(w);
            PermissionState ps = ctx.Session.Perms;
            lock (ps.AskLock) return ps.DeniedKeys.Contains("app:" + exe) || ps.DeniedKeys.Contains("appview:" + exe);
        }

        protected static string UseName(AppWindow w)
        {
            string exe = (AppControl.ExePath(w.Pid) ?? w.Process).ToLowerInvariant();
            return w.Terminal ? exe + "#" + w.Hwnd.ToInt64().ToString(CultureInfo.InvariantCulture) : exe;
        }

        protected static string Check(ToolContext ctx, AppWindow w, bool acting, bool cancelOnly, string act)
        {
            PermissionState ps = ctx.Session.Perms;
            bool tainted = ps.WebGuard && ps.TaintedFor(UseName(w));
            string limited = Restricted(ctx, w, true);
            if (limited != null) return limited;
            if (w.Veiled && AppControl.Allowed(w) == null)
            {
                w.Veiled = false;
                w.Title = w.Behind;
            }
            if (w.Terminal && !acting && ps.Auto) return null;
            if (acting && !cancelOnly && AppControl.IsFileDialog(w))
            {
                if (w.Granted)
                {
                    string again = GrantCheck(ctx, w, true, tainted);
                    if (again != null) return again;
                }
                PermissionAsk fd = new PermissionAsk();
                fd.Kind = "app";
                ctx.Guard(fd, PermissionCategory.Launch);
                fd.Title = "Use a file dialog in " + w.Process;
                fd.Detail = "\"" + w.Title + "\"";
                fd.Reason = "Typing in a file dialog can open or save files anywhere on your PC.";
                fd.Key = "appdialog:" + w.Pid;
                if (!ctx.Approve(fd)) return "The user did not allow using this file dialog.";
                return null;
            }
            if (w.Granted) return GrantCheck(ctx, w, act != "look" && act != "scroll" && act != "hover", tainted);
            bool trusted = !w.Adopted && AppControl.Trusted(w, ctx.Workspace);
            if (ps.Auto && !(acting && tainted) && (trusted || (!acting && !w.Adopted))) return null;
            string exe = AppControl.ExePath(w.Pid) ?? w.Process;
            string useKey = "app:" + UseName(w);
            if (!acting) lock (ps.AskLock) if (ps.AllowedKeys.Contains(useKey) || ps.TaskKeys.Contains(useKey)) return null;
            bool use = acting || w.Adopted;
            PermissionAsk a = new PermissionAsk();
            a.Kind = "app";
            if (ps.Auto && !(acting && tainted)) a.Category = PermissionCategory.Launch;
            a.Title = (use ? "Click and type in " : "Look at ") + "\"" + (w.Title.Length > 0 ? w.Title : w.Process) + "\"";
            a.Detail = exe + (w.Adopted ? " (Windows opened it for a command the agent ran in this chat)" : " (started by the agent in this chat)");
            a.Key = use ? useKey : "appview:" + UseName(w);
            if (w.Terminal) a.Title = (use ? "Type commands in " : "Look at ") + "the terminal \"" + (w.Title.Length > 0 ? w.Title : w.Process) + "\"";
            a.Reason = w.Terminal ? "The agent opened this terminal in this chat, and you can watch it work there. Mingent checks each command before Enter runs it and asks before risky ones, also on servers reached with ssh." :
                       tainted && acting ? ps.HasRead + ", so controlling programs needs your OK." :
                       w.Adopted ? "Windows started this program outside the agent's own process group, so it can't be fully told apart from a program you opened yourself. The agent will look at its window, move the mouse and type in it." :
                       acting && !trusted ? "This program is not part of the project in the workspace. The agent will move the mouse and type in its window." :
                       acting ? "It will move the mouse and type into this program's window, like a person testing it." : "It will capture this program's window.";
            return ctx.Approve(a) ? null : "The user did not allow this.";
        }

        protected static AppWindow Find(ToolContext ctx, Dictionary<string, object> a, out string error)
        {
            AppWindow w = Pick(ctx, a, out error);
            if (w != null) ctx.AppSeen = UseName(w);
            if (w != null && !ctx.AppOwn && OwnWork(ctx, w) && !NetUse.Reaches(w.Pid, AppControl.ExePath(w.Pid))) ctx.AppOwn = true;
            return w;
        }

        static AppWindow Pick(ToolContext ctx, Dictionary<string, object> a, out string error)
        {
            List<AppWindow> all = All(ctx);
            bool named = (S(a, "window") ?? "").Trim().Length > 0;
            string r1 = (S(a, "ref") ?? "").Trim(), r2 = (S(a, "to_ref") ?? "").Trim();
            if (r1.Length > 0 || r2.Length > 0)
            {
                AppSession st = State(ctx);
                if (!named || st.Refs.ContainsKey(r1) || st.Refs.ContainsKey(r2))
                {
                    IntPtr from = st.RefsWindow;
                    foreach (AppWindow x in all) if (from != IntPtr.Zero && x.Hwnd == from) { error = null; return x; }
                }
            }
            return AppControl.Pick(all, S(a, "window"), ctx.Cfg.OtherApps, out error);
        }

        protected static string Waiting(ToolContext ctx, AppWindow w)
        {
            List<AppWindow> all = All(ctx);
            AppWindow d = AppControl.BlockingDialog(w, all);
            if (d == null) return null;
            string id = d.Ref(all);
            return "\"" + (w.Title.Length > 0 ? w.Title : w.Process) + "\" is waiting for its dialog \"" + d.Title + "\" (" + id + "), so it does not take clicks or keys now. Use that dialog first: app=\"" + id + "\" shows it; finish it or press Escape there to cancel it.";
        }

        protected static string UnknownRef(string r)
        {
            return r + " is not a known ref. Refs last until the window changes and don't carry over from an earlier request, so read the window first and use the refs it gives.";
        }

        protected static string ScreenPoint(ToolContext ctx, Dictionary<string, object> a, AppWindow w, AppSession st, string refKey, string xKey, string yKey, bool required, out Point p, out string what)
        {
            p = Point.Empty;
            what = null;
            bool vision = ctx.Cfg.Vision;
            string r = (S(a, refKey) ?? "").Trim();
            if (r.Length > 0)
            {
                AppElement el;
                if (!st.Get(r, out el)) return UnknownRef(r);
                AppControl.Relocate(el);
                if (el.Rect.Width <= 0 || el.Rect.Height <= 0) return r + " has no position on screen (it may be hidden or scrolled away). " + (vision ? "Look at a picture and click by position instead." : "Scroll it into view and read the window again, or use x,y.");
                if (AppControl.OutOfView(el, w.Rect)) return r + " is out of view, scrolled away or outside the window, so its place on screen belongs to something else. Scroll it into view first.";
                Rectangle seen = Rectangle.Intersect(el.Rect, w.Rect);
                if (seen.Width <= 0 || seen.Height <= 0) seen = el.Rect;
                p = new Point(seen.X + seen.Width / 2, seen.Y + seen.Height / 2);
                what = r + (el.Name.Length > 0 ? " (" + (el.Name.Length > 40 ? el.Name.Substring(0, 40) + "..." : el.Name) + ")" : "");
                return null;
            }
            if (a != null && a.ContainsKey(xKey) && a.ContainsKey(yKey))
            {
                int x = (int)Math.Round(D(a, xKey, -1)), y = (int)Math.Round(D(a, yKey, -1));
                bool shot = st.ShotWindow == w.Hwnd && st.ShotScale > 0;
                if (shot && !st.ShotOf.IsEmpty && st.ShotOf != w.Rect.Size) return "the window changed size since the last picture, so positions in it no longer match. Get a new picture and use positions from it.";
                double scale = shot ? st.ShotScale : 1;
                int limW = shot && st.ShotW > 0 ? st.ShotW : w.Rect.Width, limH = shot && st.ShotH > 0 ? st.ShotH : w.Rect.Height;
                if (x < 0 || y < 0 || x >= limW || y >= limH) return xKey + "," + yKey + " must be inside the " + (shot ? "screenshot" : "window") + " (0-" + (limW - 1) + ", 0-" + (limH - 1) + ")";
                p = new Point(w.Rect.X + (int)Math.Round(x * scale), w.Rect.Y + (int)Math.Round(y * scale));
                what = "at " + x + "," + y;
                return null;
            }
            if (required) return "give " + refKey + " or " + xKey + " and " + yKey + " (" + (vision ? "a position in the last picture" : "a position in the window") + ")." + Sent(a) + Lost(ctx, a, xKey, yKey);
            p = new Point(w.Rect.X + w.Rect.Width / 2, w.Rect.Y + w.Rect.Height / 2);
            what = "in the middle of the window";
            return null;
        }

        protected static AppWindow RefWindow(ToolContext ctx, Dictionary<string, object> a, AppWindow w, AppSession st, out string error, params string[] refKeys)
        {
            error = null;
            bool anyRef = false;
            foreach (string k in refKeys) if (!string.IsNullOrEmpty((S(a, k) ?? "").Trim())) anyRef = true;
            if (!anyRef || st.RefsWindow == w.Hwnd) return w;
            List<AppWindow> all = All(ctx);
            AppWindow owner = null;
            foreach (AppWindow x in all) if (x.Hwnd == st.RefsWindow) owner = x;
            if (owner == null) { error = "those refs came from a window that is gone now; read the window again"; return null; }
            if (S(a, "window") != null) { error = "those refs came from " + owner.Ref(all) + " (\"" + owner.Title + "\"), not from the window you named. Use app=\"" + owner.Ref(all) + "\", or read the window you mean first."; return null; }
            return owner;
        }

        protected static string PasteGate(ToolContext ctx, AppWindow w)
        {
            if (ClipboardGuard.AgentOwns()) return null;
            PermissionAsk ask = new PermissionAsk();
            ask.Kind = "app";
            ctx.Guard(ask, PermissionCategory.Credentials);
            ask.High = true;
            ask.Title = "Paste your clipboard into \"" + (w.Title.Length > 0 ? w.Title : w.Process) + "\"";
            ask.Detail = w.Process;
            ask.Key = "paste:app:" + w.Process.ToLowerInvariant();
            ask.Reason = "Whatever is on your clipboard (it can hold passwords or private text) would go into this program, where the agent can read it.";
            return ctx.Approve(ask) ? null : "The user did not allow pasting the clipboard. Type the text instead.";
        }

        protected static ToolOutcome Denied(string g)
        {
            ToolOutcome d = ToolOutcome.Fail(g);
            d.Denied = g.StartsWith("The user", StringComparison.Ordinal);
            return d;
        }

        protected static ToolOutcome After(ToolContext ctx, AppWindow w, int ms, string how)
        {
            return After(ctx, w, ms, how, null);
        }

        protected static ToolOutcome After(ToolContext ctx, AppWindow w, int ms, string how, string first)
        {
            AppControl.UnstickAfterOwnInput();
            string note;
            AppWindow now = Settle(ctx, w, ms, out note);
            string left = Elsewhere(ctx, w);
            if (left != null) note = note != null ? note + " " + left : left;
            if (first != null) note = first + "." + (note != null ? " " + note : "");
            if (now != null && how.IndexOf("Alt+F4", StringComparison.OrdinalIgnoreCase) >= 0 && AppControl.Exists(w.Hwnd)) note = "The window \u201C" + w.Title + "\u201D is still open." + (note != null ? " " + note : "");
            if (now == null) return ToolOutcome.Ok(how + "." + (note != null ? " " + note : "") + " The program has no open windows now.", how);
            if (ctx.Cfg.SideBySide && AppHighlight.Unzoom(now.Hwnd))
            {
                ctx.Ct.Sleep(400);
                AppControl.Refresh(now);
                note = (note != null ? note + " " : "") + "The window went full screen, so Mingent put it back on its half of the screen, next to Mingent, where the user can follow along.";
            }
            ToolOutcome o = ToolOutcome.Ok(Read(ctx, now, State(ctx), how + "." + (note != null ? " " + note : "")), how);
            o.Untrusted = true;
            o.App = UseName(now);
            return o;
        }

        protected static AppWindow Settle(ToolContext ctx, AppWindow w, int ms, out string note)
        {
            note = null;
            ctx.Ct.Sleep(State(ctx).Quick ? Math.Min(ms, 20) : State(ctx).Soon ? Math.Min(ms, 60) : ms * 6 / 10);
            for (int i = 0; i < 30 && !ctx.Ct.IsCancelled; i++)
            {
                if (!AppControl.Exists(w.Hwnd) || AppControl.Enabled(w.Hwnd)) break;
                AppWindow d = AppControl.BlockingDialog(w, All(ctx));
                if (d != null && !d.Veiled)
                {
                    ctx.Ct.Sleep(350);
                    foreach (AppWindow x in All(ctx)) if (x.Hwnd == d.Hwnd) d = x;
                    note = "The program opened the dialog \"" + d.Title + "\".";
                    return d;
                }
                ctx.Ct.Sleep(100);
            }
            List<AppWindow> all = All(ctx);
            if (all.Count == 0) return null;
            foreach (AppWindow x in all)
                if (x.Menu && x.Pid == w.Pid && !x.Veiled)
                {
                    note = "A menu is open; its items are below. Click one, or press Escape to close it.";
                    return x;
                }
            AppSession ss = State(ctx);
            if (ss.Before != null && ss.BeforePid == w.Pid)
                foreach (AppWindow x in all)
                    if (AppControl.IsPopup(x.Class) && x.Pid == w.Pid && x.Hwnd != w.Hwnd && !x.Veiled && !ss.Before.Contains(x.Hwnd))
                    {
                        note = "A pop-up opened, such as a drop-down or a tooltip; what it shows is below. To use it, click in it; Escape closes it.";
                        return x;
                    }
            AppWindow chosen = Chosen(all, w);
            if (chosen != null) note = Opened(State(ctx), all, w, chosen);
            return chosen;
        }

        static string Elsewhere(ToolContext ctx, AppWindow w)
        {
            AppSession st = State(ctx);
            if (st.BeforeAll == null || st.BeforePid != w.Pid) return null;
            string gone = AppControl.Exists(w.Hwnd) || w.Menu || AppControl.IsPopup(w.Class) ? null : "The window \"" + (w.Title.Length > 0 ? w.Title : w.Process) + "\" closed.";
            List<AppWindow> all = All(ctx);
            foreach (AppWindow x in all)
                if (x.Pid != w.Pid && !x.Veiled && !x.Menu && !x.Other && x.Title.Length > 0 && !st.BeforeAll.Contains(x.Hwnd))
                    return (gone != null ? gone + " " : "") + "Another program opened a window: " + x.Ref(all) + " \"" + x.Title + "\" (" + x.Process + ").";
            return gone;
        }

        static AppWindow Chosen(List<AppWindow> all, AppWindow w)
        {
            string e2;
            IntPtr fg = AppControl.Foreground();
            foreach (AppWindow x in all) if (x.Hwnd == fg && x.Pid == w.Pid && !x.Veiled) return x;
            foreach (AppWindow x in all) if (x.Hwnd == w.Hwnd) return x;
            foreach (AppWindow x in all) if (x.Pid == w.Pid) return x;
            return AppControl.Pick(all, null, out e2) ?? Open(all);
        }

        protected static void Remember(ToolContext ctx, AppWindow w)
        {
            AppSession st = State(ctx);
            HashSet<IntPtr> had = new HashSet<IntPtr>(), any = new HashSet<IntPtr>();
            foreach (AppWindow x in All(ctx)) { any.Add(x.Hwnd); if (x.Pid == w.Pid) had.Add(x.Hwnd); }
            st.Before = had;
            st.BeforeAll = any;
            st.BeforePid = w.Pid;
        }

        public static string Opened(AppSession st, List<AppWindow> all, AppWindow acted, AppWindow chosen)
        {
            if (st == null || st.Before == null || st.BeforePid != acted.Pid) return null;
            List<string> fresh = new List<string>();
            bool popup = false, waited = false;
            foreach (AppWindow x in all)
            {
                if (x.Pid != acted.Pid || x.Hwnd == chosen.Hwnd || x.Menu || x.Veiled || st.Before.Contains(x.Hwnd)) continue;
                if (x.Title.Length == 0 && Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    if (!waited) { waited = true; Thread.Sleep(180); }
                    if (!AppControl.Exists(x.Hwnd)) continue;
                }
                if (fresh.Count == 0) popup = AppControl.Splash(x);
                fresh.Add(x.Ref(all) + (x.Title.Length > 0 ? " \"" + x.Title + "\"" : ""));
            }
            if (fresh.Count == 0) return null;
            if (fresh.Count == 1 && popup) return "The program also opened a pop-up, " + fresh[0] + ", such as a drop-down, a palette or a tooltip, which is not part of the list below: read it with app=\"" + fresh[0].Split(' ')[0] + "\".";
            return "The program also opened " + (fresh.Count == 1 ? "another window, " + fresh[0] : fresh.Count + " other windows: " + string.Join(", ", fresh.ToArray())) + ". Read " + (fresh.Count == 1 ? "it" : "one") + " with app=\"" + fresh[0].Split(' ')[0] + "\".";
        }

        static AppWindow Open(List<AppWindow> all)
        {
            foreach (AppWindow x in all) if (!x.Veiled) return x;
            return null;
        }

        protected static string TerminalEnter(ToolContext ctx, AppWindow w, TerminalState t, string act)
        {
            return TerminalEnter(ctx, w, t, act, null);
        }

        protected static string TerminalEnter(ToolContext ctx, AppWindow w, TerminalState t, string act, string description)
        {
            string line, why;
            bool known;
            lock (t) { line = t.Line; known = t.Known; why = t.Why; }
            TerminalPlace place = TerminalProbe.Place(w, t);
            string shown = line.Trim().Length > 120 ? line.Trim().Substring(0, 120) + "..." : line.Trim();
            string what = known && shown.Length > 0 ? "\"" + shown + "\"" : "unchecked text";
            string bad = CommandSafety.Invisible(line);
            string refused = bad != null ? "Not run: " + bad + "." : Net.Offline && ((place.Name != null && !place.Linux) || !known || CommandSafety.NeedsInternet(line)) ? "Not run: " + Net.OfflineMessage : null;
            if (refused == null)
            {
                PermissionAsk a = TerminalCheck.Ask(line, known, why, act, place, ctx.Session.Perms, ctx.Workspace, w.Title.Length > 0 ? w.Title : w.Process, description);
                if (a == null || ctx.Approve(a)) return null;
                refused = (act == null ? "The user did not allow running " + what : "The user did not allow the agent to " + act + " while " + what + " is on the command line") + (place.Name != null ? " on " + place.Name : "") + ".";
            }
            bool cleared = ClearLine(w, t);
            return refused + (cleared ? " Mingent cleared the command line, so nothing runs by accident." : " It is still typed in the terminal: press Ctrl+C there to clear it.") + " Don't run it another way.";
        }

        static string OfflineRemote(AppWindow w, TerminalState t)
        {
            if (!Net.Offline) return null;
            TerminalPlace place = TerminalProbe.Place(w, t);
            if (place.Name == null || place.Linux) return null;
            return "Not typed: this terminal is connected to " + place.Name + ", and " + Net.OfflineMessage;
        }

        static string ControlChars(string text)
        {
            foreach (char c in text ?? "")
            {
                if (c == '\t') return "the text has a Tab. In a terminal Tab completes the line, so press it as a key instead.";
                if ((c < ' ' && c != '\n' && c != '\r') || (c >= '\u007F' && c <= '\u009F')) return "the text has control characters, which a terminal treats as keys that can run commands. Type plain text and press keys as key steps.";
            }
            return null;
        }

        static bool ClearLine(AppWindow w, TerminalState t)
        {
            bool? selected = TerminalProbe.Selected(w.Hwnd);
            if (AppControl.Focus(w) != null) return false;
            AppControl.Key(0x1B, null);
            AppControl.Key(0x43, new List<ushort> { 0x11 });
            lock (t) { if (selected == false) t.Cleared(); else { t.Cleared(); t.Lost("clearing the line"); } }
            return true;
        }

        protected static ToolOutcome TerminalType(ToolContext ctx, AppWindow w, string text, bool enter, string description)
        {
            TerminalState t = AppControl.TerminalOf(w);
            if (t == null) return ToolOutcome.Fail("this terminal window is no longer open");
            string ctl = ControlChars(text);
            if (ctl != null) return ToolOutcome.Fail(ctl);
            string off = OfflineRemote(w, t);
            if (off != null) return ToolOutcome.Fail(off);
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int chars = 0, ran = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string part = lines[i];
                if (part.Length > 0)
                {
                    string f = AppControl.FocusWhenIdle(w, ctx.Ct);
                    if (f != null) return ToolOutcome.Fail(f);
                    string terr = AppControl.Type(w, part, ctx.Ct);
                    lock (t) { t.Typed(part); if (terr != null) t.Lost("typing that stopped halfway"); }
                    if (terr != null) return ToolOutcome.Fail(terr);
                    chars += part.Length;
                }
                if (i == lines.Length - 1 && !enter) break;
                string deny = TerminalEnter(ctx, w, t, null, description);
                if (deny != null) return Denied(deny);
                string f2 = AppControl.FocusWhenIdle(w, ctx.Ct);
                if (f2 != null) return ToolOutcome.Fail(f2);
                AppControl.Key(0x0D, null);
                lock (t) t.Ran();
                ran++;
                if (i < lines.Length - 1) ctx.Ct.Sleep(300);
            }
            string how = "Typed " + chars + " characters" + (ran == 1 ? " and pressed Enter" : ran > 1 ? " and ran " + ran + " lines" : "");
            return After(ctx, w, ran > 0 ? 1200 : 300, how);
        }

        protected static ToolOutcome TerminalKeys(ToolContext ctx, AppWindow w, List<KeyPress> keys, string description)
        {
            TerminalState t = AppControl.TerminalOf(w);
            if (t == null) return ToolOutcome.Fail("this terminal window is no longer open");
            foreach (KeyPress k in keys)
                if (k.With != null) return ToolOutcome.Fail("in a terminal, press keys one after another, not several at once (" + k.Label + "). Shortcuts like Ctrl+C are fine.");
            string off = OfflineRemote(w, t);
            if (off != null) return ToolOutcome.Fail(off);
            List<KeyPress> chunk = new List<KeyPress>();
            int ran = 0;
            for (int i = 0; i <= keys.Count; i++)
            {
                KeyPress key = i < keys.Count ? keys[i] : null;
                if (key != null && TerminalState.Free(key)) { chunk.Add(key); continue; }
                if (chunk.Count > 0)
                {
                    bool copyKey = false;
                    foreach (KeyPress k in chunk) if (k.Ctrl && !k.Alt && !k.Shift && k.Vk == 'C') copyKey = true;
                    if (copyKey) { bool? sel = TerminalProbe.Selected(w.Hwnd); lock (t) t.Selection = sel != false; }
                    string f = AppControl.FocusWhenIdle(w, ctx.Ct);
                    if (f != null) return ToolOutcome.Fail(f);
                    string kerr = AppControl.Press(w, chunk, 0, ctx.Ct);
                    lock (t) { foreach (KeyPress k in chunk) t.Pressed(k); if (kerr != null) t.Lost("keys that stopped halfway"); }
                    if (kerr != null) return ToolOutcome.Fail(kerr);
                    chunk.Clear();
                }
                if (key == null) break;
                bool enter = TerminalState.IsEnter(key);
                string deny = TerminalEnter(ctx, w, t, enter ? null : "press " + key.Label, enter ? description : null);
                if (deny != null) return Denied(deny);
                string f2 = AppControl.FocusWhenIdle(w, ctx.Ct);
                if (f2 != null) return ToolOutcome.Fail(f2);
                string err = AppControl.Press(w, new List<KeyPress> { key }, 0, ctx.Ct);
                lock (t)
                {
                    if (err != null) t.Lost("keys that stopped halfway");
                    else if (enter) t.Ran();
                    else t.Pressed(key);
                }
                if (err != null) return ToolOutcome.Fail(err);
                if (enter) ran++;
            }
            return After(ctx, w, ran > 0 ? 1200 : 400, KeyCombo.Describe(keys, 0));
        }

        static string ReadTerminal(AppWindow w, string header)
        {
            string text = TerminalProbe.Text(w.Hwnd, 6000);
            if (text == null) return null;
            TerminalState t = AppControl.TerminalOf(w);
            TerminalPlace at = t != null ? TerminalProbe.Place(w, t) : null;
            string place = at != null ? at.Name : null;
            bool unsure = false;
            if (t != null) lock (t) unsure = !t.Known;
            StringBuilder sb = new StringBuilder();
            if (header != null) sb.Append(header).Append('\n');
            sb.Append("Terminal \"").Append(w.Title).Append("\" (").Append(w.Process).Append("), ").Append(place != null ? (at.Sure ? "connected to " : "maybe connected to ") + place : "on this PC").Append('\n');
            sb.Append("What it shows now, newest at the bottom:\n").Append(text.Length > 0 ? text : "(nothing yet)").Append('\n');
            sb.Append("Type with enter=true to run a line. Mingent checks the command line before Enter and before other special keys or clicks");
            if (unsure) sb.Append("; the command line may hold text it hasn't checked, so the next Enter or special key asks the user (Ctrl+C clears the line)");
            sb.Append(".\n");
            return sb.ToString();
        }

        static string Plain(string t) { return Regex.Replace(t ?? "", @"\s+", " ").Trim(); }

        static readonly Regex Starred = new Regex(@"^\*{14} .+? \*{14}\r?$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

        static string Thrown(string t)
        {
            MatchCollection m = t.Length > 400 ? Starred.Matches(t) : null;
            return m == null || m.Count < 3 ? t : t.Substring(m[0].Index + m[0].Length, m[1].Index - m[0].Index - m[0].Length).Trim();
        }

        public static string LongTexts(List<KeyValuePair<string, AppElement>> longs, bool whole, List<string> typed)
        {
            if (longs == null || longs.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            int room = whole ? 8000 : 1500;
            if (!whole)
            {
                List<string> cut = new List<string>();
                List<KeyValuePair<string, AppElement>> show = new List<KeyValuePair<string, AppElement>>();
                int left = room;
                foreach (KeyValuePair<string, AppElement> kv in longs)
                {
                    int size = Thrown(kv.Value.Text).Length;
                    string t = Plain(kv.Value.Text);
                    if (typed != null && typed.Exists(delegate(string x) { return Plain(x) == t; })) continue;
                    if (size <= left) { show.Add(kv); left -= size; }
                    else if (left == room && size < kv.Value.Text.Length) { show.Add(kv); left = 0; }
                    else cut.Add(kv.Key);
                }
                if (cut.Count > 0) sb.Append("Reading the window again shows the whole text of ").Append(string.Join(", ", cut.ToArray())).Append(", which is cut short above.\n");
                longs = show;
            }
            foreach (KeyValuePair<string, AppElement> kv in longs)
            {
                if (room <= 0) break;
                string t = Thrown(kv.Value.Text).Replace("\r\n", "\n").Replace('\r', '\n');
                int take = Math.Min(t.Length, Math.Min(4000, room));
                room -= take;
                sb.Append("Text in ").Append(kv.Key).Append(" (").Append(t.Length.ToString("N0", CultureInfo.InvariantCulture)).Append(" characters):\n").Append(t.Substring(0, take));
                if (take < t.Length) sb.Append("\n(").Append((t.Length - take).ToString("N0", CultureInfo.InvariantCulture)).Append(" more characters not shown)");
                sb.Append('\n');
            }
            return sb.ToString();
        }

        public static string PageNote(int count, int part, int more, bool away, bool whole, bool vision)
        {
            string n = more.ToString("N0", CultureInfo.InvariantCulture);
            if (more > 0)
                return away ? "(" + n + " more controls are out of view and not listed: scroll to bring them into view, or list them with part=" + (part + 1) + ".)\n"
                            : "(" + n + " more controls are not listed: part=" + (part + 1) + " lists them, find goes straight to one.)\n";
            int parts = Math.Max(1, (count + ReadSize - 1) / ReadSize);
            if (part > parts) return "(There is no part " + part + ": all of this window's controls are in " + (parts == 1 ? "part 1" : "parts 1-" + parts) + ".)\n";
            if (!whole && count > 0) return "(Some of this window's controls may be missing: it has more than Mingent reads at once." + (vision ? " A picture shows the whole window." : "") + ")\n";
            return "";
        }

        public static string Where(AppElement e, AppWindow w)
        {
            if (e.Rect.Width <= 0 || e.Rect.Height <= 0) return "";
            int x = e.Rect.X + e.Rect.Width / 2 - w.Rect.X, y = e.Rect.Y + e.Rect.Height / 2 - w.Rect.Y;
            if (x < 0 || y < 0 || x >= w.Rect.Width || y >= w.Rect.Height) return " (outside the window)";
            if (AppControl.OutOfView(e, w.Rect)) return " (out of view)";
            return " at " + x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + ", " + e.Rect.Width.ToString(CultureInfo.InvariantCulture) + "x" + e.Rect.Height.ToString(CultureInfo.InvariantCulture);
        }

        public const int ReadSize = 300;
        public static readonly string StuckNote = "(The program is not responding right now, so its controls can't be read. It is probably still busy with the last step. Reading the window waits up to " + BusyWait + " seconds for a busy program to answer. Don't click or type in it until it answers.)\n";
        public const int BusyWait = 15;

        protected static string Read(ToolContext ctx, AppWindow w, AppSession st, string header)
        {
            return Read(ctx, w, st, header, false, 1);
        }

        protected static string Read(ToolContext ctx, AppWindow w, AppSession st, string header, bool texts, int part)
        {
            st.Body = null;
            st.Shown = w.Hwnd;
            if (st.Quick && !w.Terminal) return header ?? "";
            string all = ReadAll(ctx, w, st, header, texts, part);
            st.Head = header;
            st.Body = string.IsNullOrEmpty(header) ? all : all.Substring(Math.Min(all.Length, header.Length + 1));
            return all;
        }

        static string ReadAll(ToolContext ctx, AppWindow w, AppSession st, string header, bool texts, int part)
        {
            if (w.Terminal)
            {
                string tt = ReadTerminal(w, header);
                if (tt != null) return tt;
            }
            if (AppControl.Minimized(w)) return (header != null ? header + "\n" : "") + "Window \"" + w.Title + "\" (" + w.Process + ") is minimized now. Reading it brings it back; refs from the last read still work.\n";
            AppControl.Refresh(w);
            bool whole = false, stuck = AppControl.Hung(w);
            bool blind = !ctx.Cfg.Vision;
            List<AppElement> els = new List<AppElement>(), items = new List<AppElement>(), controls = new List<AppElement>();
            for (int pass = 0; pass < 2 && !stuck; pass++)
            {
                els = AppControl.Elements(w, 600, ctx.Ct, out whole, out stuck);
                items = new List<AppElement>();
                controls = new List<AppElement>();
                int areas = 0;
                foreach (AppElement e in els)
                {
                    bool area = blind && e.Name.Length == 0 && !AppControl.Actionable(e.Role) && areas < 4 && (long)e.Rect.Width * e.Rect.Height * 8 >= (long)w.Rect.Width * w.Rect.Height;
                    if (!area && AppControl.RoleName(e.Role) == null && e.Name.Length == 0) continue;
                    if (!area && !AppControl.Actionable(e.Role) && e.Name.Length == 0) continue;
                    if (area) areas++;
                    items.Add(e);
                    if (AppControl.Actionable(e.Role)) controls.Add(e);
                }
                if (stuck || controls.Count > 0 || ctx.Ct.IsCancelled || !st.Wake(w.Hwnd)) break;
                ctx.Ct.Sleep(1000);
            }
            if (stuck && controls.Count == 0)
            {
                st.Refs.Clear();
                st.RefsWindow = w.Hwnd;
                return (header != null ? header + "\n" : "") + "Window \"" + w.Title + "\" (" + w.Process + ")\n" + StuckNote;
            }
            if (controls.Count == 0 && Environment.OSVersion.Platform == PlatformID.Win32NT && !AppControl.Exists(w.Hwnd))
            {
                st.Refs.Clear();
                return (header != null ? header + "\n" : "") + "The window \"" + w.Title + "\" (" + w.Process + ") has closed, for example a start-up screen that made way for the main window. The app tool without app shows the program's windows now.\n";
            }
            if (controls.Count > 0 || st.RefsWindow == w.Hwnd || !AppControl.Exists(st.RefsWindow))
            {
                st.Put();
                st.RefsWindow = w.Hwnd;
            }
            StringBuilder sb = new StringBuilder();
            if (header != null) sb.Append(header).Append('\n');
            sb.Append("Window \"").Append(w.Title).Append("\" (").Append(w.Process).Append("), ").Append(w.Rect.Width).Append('x').Append(w.Rect.Height).Append(" at ").Append(w.Rect.X).Append(',').Append(w.Rect.Y);
            if (part > 1) sb.Append(", part ").Append(part).Append(" of its controls");
            sb.Append('\n');
            int more;
            bool away;
            List<AppElement> reach;
            List<AppElement> shown = AppControl.Page(items, w.Rect, ReadSize, part, out more, out away, out reach);
            controls = reach.FindAll(delegate (AppElement e) { return AppControl.Actionable(e.Role); });
            List<string> ids = st.Ids(w.Hwnd.ToInt64().ToString(CultureInfo.InvariantCulture) + "/" + w.Pid.ToString(CultureInfo.InvariantCulture), w.Rect.Location, controls, whole ? els : null);
            Dictionary<AppElement, string> idOf = new Dictionary<AppElement, string>();
            for (int i = 0; i < controls.Count; i++) { st.Refs[ids[i]] = controls[i]; idOf[controls[i]] = ids[i]; }
            List<KeyValuePair<string, AppElement>> longs = new List<KeyValuePair<string, AppElement>>();
            string columns = null;
            List<string> heads = new List<string>();
            foreach (AppElement h in els) if (AppControl.IsHeading(h) && h.Name.Trim().Length > 0) heads.Add(h.Name.Trim());
            for (int si = 0; si < shown.Count; si++)
            {
                AppElement e = shown[si];
                if (AppControl.IsRow(e) && si + 1 < shown.Count && AppControl.IsCell(shown[si + 1]) && idOf.ContainsKey(shown[si + 1])) continue;
                if (AppControl.IsCell(e) && idOf.ContainsKey(e))
                {
                    int end = AppControl.RowEnd(shown, si, idOf);
                    if (end > si) { sb.Append(AppControl.DescribeRow(shown, si, end, idOf, heads)).Append('\n'); si = end; continue; }
                }
                string at = blind ? Where(e, w) : "";
                string id;
                if (!idOf.ContainsKey(e) && !blind && e.Name.Length > 0)
                {
                    if (AppControl.IsHeading(e)) { columns = columns == null ? "columns: " + e.Name : columns + " | " + e.Name; if (si + 1 < shown.Count && AppControl.IsHeading(shown[si + 1])) continue; sb.Append(columns).Append('\n'); columns = null; continue; }
                    string said = e.Name.Trim().TrimEnd(':');
                    if (said == w.Title.Trim() || si + 1 < shown.Count && shown[si + 1].Name.Trim().TrimEnd(':') == said || si + 2 < shown.Count && shown[si + 2].Name.Trim().TrimEnd(':') == said) continue;
                    bool named = false;
                    for (int back = si - 1; back >= 0 && back >= si - 3; back--) if (AppControl.Actionable(shown[back].Role) && shown[back].Name.Trim().TrimEnd(':') == said) named = true;
                    if (named) continue;
                }
                if (idOf.TryGetValue(e, out id))
                {
                    sb.Append(AppControl.Describe(e, id)).Append(at).Append('\n');
                    if (AppControl.IsEdit(e) && !AppControl.IsPassword(e) && e.Text.Length > 100) longs.Add(new KeyValuePair<string, AppElement>(id, e));
                    continue;
                }
                string role = AppControl.RoleName(e.Role);
                if (e.Name.Length == 0) { sb.Append(role ?? "area").Append(at).Append('\n'); continue; }
                sb.Append(role != null && role != "text" ? role + ": " : "").Append(e.Name.Length > 200 ? e.Name.Substring(0, 200) + "..." : e.Name).Append(at).Append('\n');
            }
            sb.Append(PageNote(items.Count, part, more, away, whole, ctx.Cfg.Vision));
            sb.Append(LongTexts(longs, texts, st.Typed));
            if (blind && els.Count > 0) sb.Append("\"at x,y\" is the middle of each element, in pixels from the window's top-left corner, with its size after it; click, drag and scroll take such positions as x,y.\n");
            if (els.Count == 0) sb.Append(blind ? "(this program does not expose its controls to accessibility tools, and the current model can't see pictures, so work it with keyboard shortcuts and typing, or tell the user)\n" : "(this program does not expose its controls to accessibility tools; look at a picture and click by position)\n");
            string dialog = AppControl.FileDialogNote(w, st.Refs, ctx.Workspace);
            if (dialog != null)
            {
                if (ctx.Cfg.WorkspaceIsDefault) ctx.EnsureWorkspace();
                sb.Append(dialog).Append('\n');
            }
            return sb.ToString();
        }
    }

    class AppAccessTool : AppTool
    {
        public override string Name { get { return "app_access"; } }
        public override string Description { get { return "Ask to use a program the user already has open. That is the one they mostly mean when they name a program, so try this before app_open. Without app it lists the open programs you can ask for. With app Mingent asks the user, and once they allow it, its windows show up in app_read for the rest of this chat." + (AppControl.Unlocked ? "" : " Web browsers, File Explorer, terminals and code editors can only be looked at."); } }
        public override Dictionary<string, object> Schema { get { return Obj("app", P("string", "The program's name from the list, e.g. \"Notepad\""), false, "reason", P("string", "One short sentence for the user: what you need the program for"), false); } }
        public override string Label(Dictionary<string, object> a) { string n = (S(a, "app") ?? "").Trim(); return n.Length == 0 ? "List the open programs" : "Ask to use " + (n.Length > 40 ? n.Substring(0, 40) + "\u2026" : n); }
        public override bool Untrusted { get { return true; } }

        static string TierNote(string tier)
        {
            return tier == AppTier.Look ? "look only" : "look, click and type";
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return ToolOutcome.Fail("app control only works on Windows");
            List<OtherApp> apps = AppControl.OtherApps();
            Dictionary<string, AppGrant> have = Grants(ctx);
            string want = (S(a, "app") ?? "").Trim();
            if (want.Length == 0)
            {
                StringBuilder sb = new StringBuilder();
                List<string> allowed = new List<string>();
                foreach (OtherApp x in apps)
                {
                    if (x.Tier == AppTier.Never) continue;
                    if (have.ContainsKey(x.Exe.ToLowerInvariant())) { allowed.Add(x.Name); continue; }
                    sb.Append("- ").Append(x.Name).Append(" (").Append(x.Process).Append(", ").Append(x.Windows).Append(x.Windows == 1 ? " window" : " windows");
                    if (x.Admin) sb.Append(", runs as administrator: out of reach");
                    else if (x.Tier != AppTier.Full) sb.Append(", ").Append(TierNote(x.Tier));
                    sb.Append(")\n");
                }
                string head = allowed.Count > 0 ? "Already allowed in this chat: " + string.Join(", ", allowed.ToArray()) + ".\n" : "";
                if (sb.Length == 0) return ToolOutcome.Ok(head + "No other programs you could ask for are open. " + (AppControl.Unlocked ? "Programs for passwords, money and remote access and Windows' sign-in and security are never offered." : "Programs for passwords, money and remote access are never offered, and mail, chat and Windows' own tools only when the user switches on " + AppControl.Switch + "."), "No programs to ask for");
                ToolOutcome lo = ToolOutcome.Ok(head + "Programs the user has open that you can ask to use:\n" + sb + "Name one in app only when the task needs that program; Mingent asks the user first.", "Listed open programs");
                lo.Untrusted = true;
                return lo;
            }
            OtherApp hit = AppControl.FindApp(apps, want);
            if (hit == null)
            {
                string proc = want.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? want.Substring(0, want.Length - 4) : want;
                if (AppControl.TierFor(proc, "") == AppTier.Never) return ToolOutcome.Fail(AppControl.Refusal(want, proc));
                return ToolOutcome.Fail("No open program matches \"" + want + "\". look=programs lists the open ones.");
            }
            return Use(ctx, hit, S(a, "reason"), "");
        }

        public static ToolOutcome Use(ToolContext ctx, OtherApp hit, string reason, string first)
        {
            if (hit.Admin) return ToolOutcome.Fail(AppControl.AdminNote(hit.Name));
            if (hit.Tier == AppTier.Never) return ToolOutcome.Fail(AppControl.Refusal(hit.Name, hit.Process));
            Dictionary<string, AppGrant> have = Grants(ctx) ?? new Dictionary<string, AppGrant>();
            string key = hit.Exe.ToLowerInvariant();
            AppGrant old;
            bool more = have.TryGetValue(key, out old) && old.Tier == AppTier.Look && hit.Tier == AppTier.Full;
            if (!have.ContainsKey(key) || more)
            {
                PermissionState ps = ctx.Session.Perms;
                bool tainted = ps.WebGuard && ps.Tainted;
                string kind = AppControl.Kind(hit.Process, "");
                string risk = hit.Tier == AppTier.Full ? AppControl.Risk(kind) : null;
                PermissionAsk ask = new PermissionAsk();
                ask.Kind = "app";
                ask.EvenInFull = true;
                ask.AllowRemember = false;
                ask.Category = "";
                ask.High = hit.Tier != AppTier.Look;
                ask.Title = (hit.Tier == AppTier.Look ? "Let the agent look at " : "Let the agent use ") + hit.Name;
                ask.Summary = PermissionAsk.PlainSummary(reason, 160);
                ask.Detail = hit.Exe;
                ask.Where = "Until this chat ends";
                ask.Reason = risk != null ? "You opened this program yourself. " + risk :
                             hit.Tier == AppTier.Full ? "You opened this program yourself. The agent will see its windows and can click, type and press keys in them, like a person at your PC. Whatever the program can do, such as running macros or scripts, the agent can do in it too." :
                             kind == "a web browser" ? "You opened this browser yourself. The agent will see its windows, including the pages you have open, but can't click or type in them; for the web it uses Mingent's own browser." :
                             kind == "File Explorer" ? "You opened File Explorer yourself. The agent will see its windows, but can't click or type in them; it works with files through its own file tools." :
                             kind == "a terminal" ? "You opened this terminal yourself. The agent will see what it shows, but can't click or type in it, so it can't run anything there." :
                             "You opened this editor yourself. The agent will see its windows, but can't click or type in them; it changes files with its own file tools.";
                if (tainted) ask.Reason += " " + ps.HasRead + " (" + ps.TaintSource + "), so make sure " + ps.Planter + " didn't slip in this request.";
                ask.Key = (more ? "appgrant-full:" : "appgrant:") + key;
                if (!ctx.Approve(ask))
                {
                    ToolOutcome d = ToolOutcome.Fail("The user did not allow using " + hit.Name + ". Don't try to reach it another way; continue without it or ask the user.");
                    d.Denied = true;
                    d.Summary = "Not allowed";
                    return d;
                }
                AppGrant g = new AppGrant();
                g.Exe = hit.Exe;
                g.Name = hit.Name;
                g.Tier = hit.Tier;
                g.SawWeb = tainted;
                AppSession st = State(ctx);
                lock (st.Grants) st.Grants[key] = g;
            }
            List<AppWindow> mine = new List<AppWindow>();
            List<AppWindow> all = All(ctx);
            foreach (AppWindow w in all) if (w.Granted && string.Equals(AppControl.ExePath(w.Pid) ?? "", hit.Exe, StringComparison.OrdinalIgnoreCase)) mine.Add(w);
            if (mine.Count > 0 && ctx.Cfg.SideBySide && AppControl.Allowed(mine[0]) == null) SideBySide(ctx, mine[0]);
            if (mine.Count > 0) State(ctx).Opened = mine[0].Hwnd;
            StringBuilder ws = new StringBuilder();
            foreach (AppWindow w in mine) ws.Append(w.Ref(all)).Append(": \"").Append(w.Title).Append("\"\n");
            ToolOutcome o = ToolOutcome.Ok(first + "You may use " + hit.Name + " in this chat (" + TierNote(hit.Tier) + "). " +
                (mine.Count > 0 ? "Its windows:\n" + ws + "Read one with app=\"" + mine[0].Ref(all) + "\"." : "It has no window open right now; it shows up when it has one."),
                "Allowed: " + hit.Name);
            o.Untrusted = true;
            o.App = mine.Count > 0 ? UseName(mine[0]) : null;
            return o;
        }
    }

    class AppOpenTool : AppTool
    {
        public override string Name { get { return "app_open"; } }
        public bool Others;
        public override string Description { get { return "Open a program that isn't running yet, by its name in the Start menu, such as \"Calculator\" or \"Excel\". If it is already open, Mingent starts no second one and " + (Others ? "gives you the open one instead, after asking the user" : "says so") + ". Without name it lists the programs that can be opened. A program you open this way counts as one you started: read it with app_read."; } }
        public override Dictionary<string, object> Schema { get { return Obj("name", P("string", "The program's name as the Start menu shows it"), false, "reason", P("string", "One short sentence for the user: what you need the program for"), false, "second", P("boolean", "true only if the user wants one more of it beside the one that is open"), false); } }
        public override string Label(Dictionary<string, object> a) { string n = (S(a, "name") ?? "").Trim(); return n.Length == 0 ? "List the programs on this PC" : "Open " + (n.Length > 40 ? n.Substring(0, 40) + "\u2026" : n); }

        static string Usable(List<AppWindow> all) { return Usable(all, all); }

        static string Usable(List<AppWindow> some, List<AppWindow> all)
        {
            StringBuilder sb = new StringBuilder();
            foreach (AppWindow w in some) if (!w.Veiled && !w.Other) sb.Append(w.Ref(all)).Append(": \"").Append(w.Title).Append("\" (").Append(w.Process).Append(")\n");
            return sb.ToString();
        }

        static readonly Dictionary<object, KeyValuePair<string, DateTime>> Asked = new Dictionary<object, KeyValuePair<string, DateTime>>();

        static bool Fits(AppWindow w, string name)
        {
            string n = Regex.Replace(name ?? "", @"[^\p{L}\p{N}]", "").ToLowerInvariant(), t = Regex.Replace(w.Title ?? "", @"[^\p{L}\p{N}]", "").ToLowerInvariant(), p = Regex.Replace(w.Process ?? "", @"[^\p{L}\p{N}]", "").ToLowerInvariant();
            return n.Length > 1 && (t.IndexOf(n, StringComparison.Ordinal) >= 0 || p.Length > 2 && (p.IndexOf(n, StringComparison.Ordinal) >= 0 || n.IndexOf(p, StringComparison.Ordinal) >= 0));
        }

        static bool ForOther(ToolContext ctx, AppWindow w, string name)
        {
            if (Fits(w, name)) return false;
            lock (Asked)
                foreach (KeyValuePair<object, KeyValuePair<string, DateTime>> kv in Asked)
                    if (kv.Key != ctx.Session && (DateTime.UtcNow - kv.Value.Value).TotalSeconds < 60 && Fits(w, kv.Value.Key)) return true;
            return false;
        }

        static List<AppWindow> WaitFresh(ToolContext ctx, Dictionary<IntPtr, bool> before, DateTime until, out List<AppWindow> all)
        {
            List<AppWindow> fresh = new List<AppWindow>();
            all = All(ctx);
            while (DateTime.UtcNow < until && !ctx.Ct.IsCancelled)
            {
                foreach (AppWindow w in all) if (!before.ContainsKey(w.Hwnd)) fresh.Add(w);
                if (fresh.Count > 0) break;
                Thread.Sleep(400);
                all = All(ctx);
            }
            return fresh;
        }

        static readonly HashSet<string> Helpers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "svchost", "conhost", "dllhost", "RuntimeBroker", "backgroundTaskHost", "SearchProtocolHost", "SearchFilterHost", "WmiPrvSE", "taskhostw", "smartscreen", "msedgewebview2", "audiodg", "consent", "explorer", "SystemSettings", "ApplicationFrameHost", "MsMpEng", "TrustedInstaller", "TiWorker", "WerFault" };

        static bool Loading(DateTime since)
        {
            foreach (Process p in Process.GetProcesses())
                using (p)
                    try { if (!Helpers.Contains(p.ProcessName) && p.StartTime.ToUniversalTime() >= since) return true; }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
            return false;
        }

        static string StillStarting(string name)
        {
            return "It may still be starting: a program that starts through a launcher, such as a game store, can take a minute or more, and a launcher window may come first. Name it in app again without waiting yourself: Mingent watches for its window and answers the moment it is there. Don't start it a second time.";
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return ToolOutcome.Fail("app control only works on Windows");
            List<KeyValuePair<string, string>> apps = AppControl.StartApps();
            if (apps.Count == 0) return ToolOutcome.Fail("Windows did not give the list of programs in the Start menu. Start the program with run_command (background=true) instead.");
            string want = (S(a, "name") ?? "").Trim();
            if (want.Length == 0)
            {
                StringBuilder sb = new StringBuilder();
                int n = 0;
                string last = null;
                foreach (KeyValuePair<string, string> x in apps)
                {
                    if (string.Equals(x.Key, last, StringComparison.OrdinalIgnoreCase) || AppControl.OpenBlock(x.Key, x.Value) != null) continue;
                    last = x.Key;
                    if (++n > 250) break;
                    sb.Append(x.Key).Append('\n');
                }
                return ToolOutcome.Ok("Programs in the Start menu of this PC that you can open" + (n > 250 ? " (the first 250; one that is not listed here can still be opened by its name)" : "") + ":\n" + sb + "Open one by naming it in app." +
                                      (n > 250 ? "" : " Store apps are listed too, so a program that isn't here is most likely not installed: tell the user rather than looking for another way to start it."), "Listed the programs");
            }
            string wrong;
            int at = AppControl.PickStart(apps, want, out wrong);
            string name = at < 0 ? want : apps[at].Key, id = at < 0 ? null : apps[at].Value;
            if (!B(a, "second", false))
            {
                List<AppWindow> live = All(ctx), mine = live.FindAll(delegate(AppWindow w) { return !w.Veiled && !w.Terminal && AppControl.Is(AppControl.ExePath(w.Pid) ?? w.Process, w.Process, want, name, id); });
                if (mine.Count > 0)
                {
                    State(ctx).Opened = mine[0].Hwnd;
                    ToolOutcome there = ToolOutcome.Ok(name + " is already open and you may use it, so Mingent did not start it a second time:\n" + Usable(mine, live) + "Read it with app=\"" + mine[0].Ref(live) + "\".", name + " is already open");
                    there.Untrusted = true;
                    there.App = UseName(mine[0]);
                    return there;
                }
                OtherApp open = AppControl.Running(AppControl.OtherApps(), want, name, id);
                if (open != null && Others) return AppAccessTool.Use(ctx, open, S(a, "reason"), name + " is already open, so Mingent did not start it a second time. ");
                if (open != null) return ToolOutcome.Ok(name + " is already open, so it is the user's and Mingent did not start it a second time. It is off limits until they switch on \"Programs you opened yourself\" in Settings > Agent > Tools: tell them that.", name + " is already open");
            }
            if (at < 0) return ToolOutcome.Fail(wrong);
            string block = AppControl.OpenBlock(name, id);
            if (block != null) return ToolOutcome.Fail(block);
            string kindOf;
            string risk = AppControl.Risk(AppControl.OpenKind(name, id, out kindOf));
            if (id.IndexOf('"') >= 0) return ToolOutcome.Fail("Windows gave an unusable entry for " + name + ". Start it with run_command (background=true) instead.");
            int ago;
            if (AppControl.Starting(id, out ago) != null)
            {
                List<AppWindow> cur = All(ctx);
                ctx.Ui.Phase("Waiting for " + name + " to open");
                for (int i = 0; i < 170 && !cur.Exists(delegate(AppWindow w) { return !w.Veiled && !w.Terminal && AppControl.Is(AppControl.ExePath(w.Pid) ?? w.Process, w.Process, want, name, id); }) && (i < 60 || Usable(cur).Length == 0) && !ctx.Ct.IsCancelled; i++) { ctx.Ct.Sleep(150); cur = All(ctx); }
                ctx.Ui.Phase("");
                string list = Usable(cur);
                ToolOutcome again = ToolOutcome.Ok("Windows was asked to open " + name + " " + ago + " seconds ago, so Mingent doesn't open it a second time. " +
                    (list.Length > 0 ? "Windows you may use now:\n" + list + "If none of them is " + name + ", it is still starting: name it in app again, and Mingent watches for its window." : StillStarting(name)),
                    list.Length > 0 ? "Already opening " + name : name + " is still starting");
                again.Untrusted = list.Length > 0;
                return again;
            }
            PermissionState ps = ctx.Session.Perms;
            PermissionAsk ask = new PermissionAsk();
            ask.Kind = "app";
            ctx.Guard(ask, PermissionCategory.Launch);
            ask.Title = "Open " + name;
            ask.Summary = PermissionAsk.PlainSummary(S(a, "reason"), 160);
            int slash = id.IndexOf('\\');
            if (slash >= 0) ask.Detail = id.StartsWith("{", StringComparison.Ordinal) && id.IndexOf('}') == slash - 1 ? id.Substring(slash + 1) : id;
            ask.Where = "Until it closes";
            ask.Reason = "The agent wants to start this program from the Start menu. It will see its windows and can click, type and press keys in them, like a person at your PC. Whatever the program can do, such as running macros or scripts, the agent can do in it too.";
            ask.Key = "open:" + id.ToLowerInvariant();
            if (risk != null)
            {
                ask.Category = "";
                ask.EvenInFull = true;
                ask.AllowRemember = false;
                ask.High = true;
                ask.Title = "Open " + name + " and let the agent use it";
                ask.Reason = "The agent wants to start this program from the Start menu. " + risk + (ps.WebGuard && ps.Tainted ? " " + ps.HasRead + " (" + ps.TaintSource + "), so make sure " + ps.Planter + " didn't slip in this request." : "");
            }
            bool asked = risk != null || (!ps.Full && !(ps.Auto && ps.AutoAllows(ask.Category)));
            if (!ctx.Approve(ask))
            {
                ToolOutcome d = ToolOutcome.Fail("The user did not allow opening " + name + ". Don't start it another way; continue without it or ask the user.");
                d.Denied = true;
                d.Summary = "Not opened";
                return d;
            }
            Dictionary<IntPtr, bool> before = new Dictionary<IntPtr, bool>();
            foreach (AppWindow w in All(ctx)) before[w.Hwnd] = true;
            Dictionary<IntPtr, string> raised = AppControl.AdminWindows();
            DateTime now = DateTime.UtcNow;
            AppControl.LaunchWindow(now, now.AddSeconds(30));
            try
            {
                ProcessStartInfo si = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"shell:AppsFolder\\" + id + "\"");
                si.UseShellExecute = false;
                using (Process p = Process.Start(si)) { }
            }
            catch (Exception ex) { return ToolOutcome.Fail("Windows could not open " + name + ": " + ex.Message); }
            AppControl.Opening(id, name, now);
            lock (Asked) Asked[ctx.Session] = new KeyValuePair<string, DateTime>(name, now);
            List<AppWindow> all = null;
            List<AppWindow> fresh = new List<AppWindow>();
            for (int i = 0; i < 250 && fresh.Count == 0 && !ctx.Ct.IsCancelled; i++)
            {
                Thread.Sleep(100);
                if (i == 20) ctx.Ui.Phase("Waiting for " + name + " to open");
                if (i >= 80 && i % 10 == 0 && !Loading(now)) break;
                all = All(ctx);
                foreach (AppWindow w in all) if (!before.ContainsKey(w.Hwnd) && !ForOther(ctx, w, name)) fresh.Add(w);
            }
            ctx.Ui.Phase("");
            DateTime splashUntil = DateTime.UtcNow.AddSeconds(6), giveUp = DateTime.UtcNow.AddSeconds(20);
            while (fresh.Count > 0 && fresh.TrueForAll(AppControl.Splash) && DateTime.UtcNow < splashUntil && DateTime.UtcNow < giveUp && !ctx.Ct.IsCancelled)
            {
                Thread.Sleep(400);
                all = All(ctx);
                List<AppWindow> later = new List<AppWindow>();
                foreach (AppWindow w in all) if (!before.ContainsKey(w.Hwnd) && !ForOther(ctx, w, name)) later.Add(w);
                if (later.Count > 0) fresh = later;
                else fresh.RemoveAll(delegate (AppWindow x) { return !AppControl.Exists(x.Hwnd); });
                if (fresh.Count == 0) { splashUntil = DateTime.UtcNow.AddSeconds(6); fresh = WaitFresh(ctx, before, splashUntil < giveUp ? splashUntil : giveUp, out all); fresh.RemoveAll(delegate (AppWindow x) { return ForOther(ctx, x, name); }); }
            }
            if (fresh.Exists(delegate (AppWindow x) { return !AppControl.Splash(x); })) fresh.RemoveAll(AppControl.Splash);
            lock (AppControl.Owners) { if (AppControl.Owners.Count > 300) AppControl.Owners.Clear(); foreach (AppWindow x in fresh) AppControl.Owners[x.Pid] = ctx.Session; }
            if (fresh.Count == 0)
            {
                string admin = null;
                foreach (KeyValuePair<IntPtr, string> x in AppControl.AdminWindows())
                    if (!raised.ContainsKey(x.Key) || x.Value.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) { admin = x.Value; break; }
                if (admin != null) { AppControl.Showed(id); return ToolOutcome.Ok("Windows opened " + name + " for the user. " + AppControl.AdminNote(admin), "Opened " + name + ", out of reach"); }
                string have = all != null ? Usable(all) : "";
                ToolOutcome late = ToolOutcome.Ok("Windows was asked to open " + name + ", but no window of it has shown up for you yet. " +
                    (have.Length > 0 ? "Windows you may use now:\n" + have : "") + StillStarting(name) +
                    " If nothing comes within a few minutes, either it was already running and came to the front, which makes it the user's" +
                    (Others ? " (name it in app to ask for it)" : " (off limits until they switch on \"Programs you opened yourself\" in Settings > Agent > Tools)") +
                    ", or it is a kind of program Mingent never hands to you: " + (AppControl.Unlocked ? "" : "browsers, mail, chat, ") + "password, money and remote-access programs and Windows' " + (AppControl.Unlocked ? "sign-in and security." : "own tools."), "Asked to open " + name);
                late.Untrusted = have.Length > 0;
                return late;
            }
            AppControl.Showed(id);
            if (asked)
            {
                string one = null;
                bool same = true;
                foreach (AppWindow w in fresh)
                {
                    string u = UseName(w);
                    if (one == null) one = u;
                    else if (one != u) same = false;
                }
                if (same && !fresh[0].Terminal && AppControl.FromEntry(one, id))
                    lock (ps.AskLock)
                    {
                        ps.AllowedKeys.Add("app:" + one);
                        if (risk != null) ps.AllowedKeys.Add("restricted:" + one);
                    }
                all = All(ctx);
                List<AppWindow> again = new List<AppWindow>();
                foreach (AppWindow w in all) foreach (AppWindow f in fresh) if (f.Hwnd == w.Hwnd) again.Add(w);
                if (again.Count > 0) fresh = again;
            }
            if (ctx.Cfg.SideBySide && AppControl.Allowed(fresh[0]) == null) SideBySide(ctx, fresh[0]);
            State(ctx).Opened = fresh[0].Hwnd;
            StringBuilder ws = new StringBuilder();
            foreach (AppWindow w in fresh) ws.Append(w.Ref(all)).Append(": \"").Append(w.Title).Append("\" (").Append(w.Process).Append(")\n");
            ToolOutcome o = ToolOutcome.Ok("Opened " + name + ". Its window" + (fresh.Count == 1 ? "" : "s") + ":\n" + ws + "Read it with app=\"" + fresh[0].Ref(all) + "\".", "Opened " + name);
            o.Untrusted = true;
            string app = UseName(fresh[0]);
            foreach (AppWindow w in fresh) if (UseName(w) != app) app = null;
            o.App = app;
            return o;
        }
    }

    class ScreenLookTool : AppTool
    {
        public override string Name { get { return "screen_look"; } }
        public bool Others;
        public override string Description { get { return "See all the windows you may use in one picture, each where it is on the main screen, to find your way between them (programs you started" + (Others ? ", and ones the user allowed with app_access" : "") + "). Windows of other programs are left out, also where they are in front of yours. It lists each window with its place in the picture. To act in a window, use app_read or app_screenshot on it."; } }
        public override Dictionary<string, object> Schema { get { return Obj(); } }
        public override string Label(Dictionary<string, object> a) { return "Look at the screen"; }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return ToolOutcome.Fail("app control only works on Windows");
            List<AppWindow> all = All(ctx);
            string none = "No program you may use is open. Name one in app to open it" + (Others ? ", or to ask for one the user has open." : ".");
            if (all.Count == 0) return ToolOutcome.Ok(none, "Nothing to show");
            List<AppWindow> may = new List<AppWindow>();
            Dictionary<IntPtr, bool> refused = new Dictionary<IntPtr, bool>();
            foreach (AppWindow w in AppControl.OnScreen(all))
            {
                if (AppControl.Allowed(w) == null && Restricted(ctx, w, false) == null && Check(ctx, w, false, false, "look") == null) may.Add(w);
                else refused[w.Hwnd] = true;
                if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("stopped");
            }
            List<KeyValuePair<AppWindow, Rectangle>> shown;
            Size full;
            HashSet<IntPtr> blank;
            Bitmap bm = AppControl.ScreenPicture(may, out shown, out full, out blank);
            ImageData img = null;
            int iw = 0, ih = 0;
            if (bm != null)
                using (bm)
                {
                    const int maxSide = 1366;
                    double sc = Math.Min(1.0, (double)maxSide / Math.Max(bm.Width, bm.Height));
                    iw = Math.Max(1, (int)(bm.Width * sc));
                    ih = Math.Max(1, (int)(bm.Height * sc));
                    img = ImageTools.Encode(bm, maxSide);
                }
            double k = full.Width > 0 && iw > 0 ? (double)iw / full.Width : 1.0;
            StringBuilder sb = new StringBuilder();
            if (img != null) sb.Append("The main screen, ").Append(iw).Append("x").Append(ih).Append(" pixels in this picture, with only the windows you may use. Windows of other programs are left out, also where they are in front of yours.\n");
            else sb.Append("None of the windows you may use is on the main screen right now, so there is no picture.\n");
            Dictionary<IntPtr, bool> listed = new Dictionary<IntPtr, bool>();
            foreach (KeyValuePair<AppWindow, Rectangle> e in shown)
            {
                listed[e.Key.Hwnd] = true;
                sb.Append("- ").Append(e.Key.Ref(all)).Append(" \"").Append(e.Key.Title).Append("\" (").Append(e.Key.Process).Append("): at ")
                  .Append((int)(e.Value.Left * k)).Append(",").Append((int)(e.Value.Top * k)).Append(", ").Append((int)(e.Value.Width * k)).Append("x").Append((int)(e.Value.Height * k));
                if (blank.Contains(e.Key.Hwnd)) sb.Append(AppControl.Hung(e.Key) ? ", a blank box: the program is not responding, so it can't be pictured (reading it waits for it)" : ", a blank box: the window could not be pictured here (look=picture may still show it)");
                sb.Append('\n');
            }
            foreach (AppWindow w in all)
            {
                if (listed.ContainsKey(w.Hwnd) || refused.ContainsKey(w.Hwnd) || w.Veiled) continue;
                string where = AppControl.Place(w);
                sb.Append("- ").Append(w.Ref(all)).Append(" \"").Append(w.Title).Append("\" (").Append(w.Process).Append(")").Append(where.Length > 0 ? ": " + where + ", not in the picture" : ": not in the picture").Append('\n');
            }
            sb.Append(img != null ? "This picture is for finding your way. To act in a window, name it in app: positions to click come from its own picture, not from this one."
                : "Reading and picturing a window still work when it is minimized or on another screen.");
            if (img == null)
            {
                ToolOutcome t = ToolOutcome.Ok(sb.ToString(), "No window on the screen");
                t.Untrusted = true;
                return t;
            }
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), shown.Count == 1 ? "1 window on the screen" : shown.Count + " windows on the screen");
            o.Images = new List<ImageData>(new ImageData[] { img });
            o.Untrusted = true;
            return o;
        }
    }

    class AppReadTool : AppTool
    {
        public override string Name { get { return "app_read"; } }
        public bool Others;
        public override string Description { get { return "Test a desktop program you started (with app_open, or run_command background=true): lists its windows and the controls of one window (buttons, fields with their whole text, labels, menus) with refs like a12 for app_click and app_type" + (Blind ? ", and where each one is in the window" : "") + ". Only programs started by you in this chat can be read, including ones Windows opened for your command (such as Store apps)" + (Others ? ", and programs the user allowed with app_access." : ".") + " When the program is busy and not responding, app_read waits up to " + BusyWait + " seconds for it to answer."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("window", WindowArg(), false, "part", P("integer", "2 lists the next controls of a big window"), false,
                           "wait", P("integer", "Seconds to wait first, up to 30, while the program is loading or working"), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { string w = S(a, "window"); int p = I(a, "part", 1), s = BrowserReadTool.Pause(a); return (s > 0 ? "Wait " + s + " s, then read" : "Read") + " the app window" + (string.IsNullOrEmpty(w) ? "" : " " + w) + (p > 1 ? ", part " + p : ""); }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            int pause = BrowserReadTool.Pause(a);
            if (pause > 0) ctx.Ct.Sleep(pause * 1000);
            List<AppWindow> all = All(ctx);
            int ago;
            if (all.Count == 0 && AppControl.Starting(null, out ago) != null)
                for (int i = 0; i < 170 && all.Count == 0 && !ctx.Ct.IsCancelled; i++) { ctx.Ct.Sleep(150); all = All(ctx); }
            string err;
            AppWindow w = AppControl.Pick(all, S(a, "window"), ctx.Cfg.OtherApps, out err);
            if (w == null) return ToolOutcome.Fail(err);
            string g = Gate(ctx, w, false);
            if (g != null)
            {
                if ((S(a, "window") ?? "").Trim().Length == 0)
                {
                    List<AppWindow> rest = All(ctx).FindAll(delegate (AppWindow x) { return x.Hwnd != w.Hwnd; });
                    if (rest.Count > 0) g += " That was \"" + (w.Title.Length > 0 ? w.Title : w.Process) + "\", picked because no window was named. Other windows:\n" + AppControl.ListText(rest) + "Name one with window=\"w...\".";
                }
                ToolOutcome d = ToolOutcome.Fail(g);
                d.Denied = g.StartsWith("The user");
                return d;
            }
            AppControl.Unminimize(w, ctx.Ct);
            for (int i = 0; i < BusyWait * 4 && !ctx.Ct.IsCancelled && AppControl.Hung(w); i++) ctx.Ct.Sleep(250);
            string list = all.Count > 1 ? "Windows you can use:\n" + AppControl.ListText(all) : null;
            if (!all.TrueForAll(delegate(AppWindow x) { return OwnWork(ctx, x); })) ctx.AppOwn = false;
            string wait = Waiting(ctx, w);
            if (wait != null) list = (list != null ? list : "") + wait;
            string text = Read(ctx, w, State(ctx), list, true, Math.Max(1, I(a, "part", 1)));
            ToolOutcome o = ToolOutcome.Ok(text, w.Process + " window");
            o.Untrusted = true;
            o.App = UseName(w);
            return o;
        }
    }

    class AppScreenshotTool : AppTool
    {
        public override string Name { get { return "app_screenshot"; } }
        public override string Description { get { return "Take a screenshot of a window of a desktop program you started. Positions in it can be clicked with app_click. When something is too small to read, call again with ref (the easiest way) or zoom."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("window", WindowArg(), false,
                           "ref", P("string", "A control from app_read, to see it enlarged"), false,
                           "zoom", P("string", "An area of the last screenshot to see enlarged, like \"400,300,500,250\" (x, y, width, height)"), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return AppZoom.Asked(a) || !string.IsNullOrEmpty(S(a, "ref")) ? "Look closer at the app" : "Screenshot the app"; }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string err;
            AppWindow w = Find(ctx, a, out err);
            if (w == null) return ToolOutcome.Fail(err);
            string g = Gate(ctx, w, false);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = g.StartsWith("The user"); return d; }
            ImageData img;
            int iw, ih;
            int[] box = null;
            string r = (S(a, "ref") ?? "").Trim();
            AppElement el = null;
            if (r.Length > 0 && !AppZoom.Asked(a))
            {
                AppSession rs = State(ctx);
                if (!rs.Get(r, out el)) return ToolOutcome.Fail(UnknownRef(r)).Brief("Not done: the window needs reading first");
                string rwhy;
                w = RefWindow(ctx, a, w, rs, out rwhy, "ref");
                if (w == null) return ToolOutcome.Fail(rwhy);
                if (el.Rect.Width <= 0 || el.Rect.Height <= 0) return ToolOutcome.Fail(r + " has no position on screen (it may be hidden or scrolled away). Use zoom with an area of the picture instead.");
            }
            else if (AppZoom.Asked(a))
            {
                string wrong = AppZoom.Parse(a["zoom"], out box);
                if (wrong != null) return ToolOutcome.Fail(wrong);
                AppSession last = State(ctx);
                if (last.ShotWindow != w.Hwnd || last.ShotScale <= 0) return ToolOutcome.Fail("Get a whole picture of this window first: zoom is an area of it.");
                if (!last.ShotOf.IsEmpty && last.ShotOf != w.Rect.Size) return ToolOutcome.Fail("The window changed size since the last picture. Get a new whole one first: zoom is an area of it.");
                wrong = AppZoom.Fit(box, last.ShotW, last.ShotH);
                if (wrong != null) return ToolOutcome.Fail(wrong);
            }
            for (int i = 0; i < BusyWait * 4 && !ctx.Ct.IsCancelled && AppControl.Hung(w); i++) ctx.Ct.Sleep(250);
            if (AppControl.Hung(w)) return ToolOutcome.Fail("the program has not responded for over " + BusyWait + " seconds, so its window can't be pictured now. It is probably still busy: read the window to wait for it.");
            Bitmap shot = AppControl.Capture(w);
            if (shot == null) return ToolOutcome.Fail("the window did not respond to the screenshot (the program may be busy or frozen)");
            if (el != null)
            {
                AppSession fs = State(ctx);
                double fit = Math.Min(1.0, 1366.0 / Math.Max(shot.Width, shot.Height));
                fs.ShotW = Math.Max(1, (int)(shot.Width * fit));
                fs.ShotH = Math.Max(1, (int)(shot.Height * fit));
                fs.ShotScale = (double)shot.Width / fs.ShotW;
                fs.ShotWindow = w.Hwnd;
                fs.ShotOf = w.Rect.Size;
                int pad = UI.S(8);
                box = new int[] {
                    (int)((el.Rect.X - w.Rect.X - pad) / fs.ShotScale), (int)((el.Rect.Y - w.Rect.Y - pad) / fs.ShotScale),
                    (int)Math.Ceiling((el.Rect.Width + pad * 2) / fs.ShotScale), (int)Math.Ceiling((el.Rect.Height + pad * 2) / fs.ShotScale) };
                string off = AppZoom.Fit(box, fs.ShotW, fs.ShotH);
                if (off != null) { shot.Dispose(); return ToolOutcome.Fail(r + " is outside the window's picture. Use zoom with an area of the picture instead."); }
            }
            if (box != null)
            {
                using (Bitmap whole = shot)
                {
                    double times;
                    using (Bitmap near = AppZoom.Cut(whole, box, State(ctx).ShotScale, out times))
                    {
                        img = ImageTools.Encode(near, AppZoom.MaxSide);
                        string waiting = Waiting(ctx, w);
                        ToolOutcome z = ToolOutcome.Ok("Close-up of \"" + w.Title + "\" (" + w.Process + "): the area " + box[2] + "x" + box[3] + " at " + box[0] + "," + box[1] + " of the screenshot, shown " + times.ToString("0.#", CultureInfo.InvariantCulture) +
                            " times as large. For clicks keep using positions from the whole picture: a point at px,py in this picture is at " + box[0] + " + px / " + times.ToString("0.###", CultureInfo.InvariantCulture) + ", " + box[1] + " + py / " + times.ToString("0.###", CultureInfo.InvariantCulture) + " there." +
                            (waiting != null ? "\n" + waiting : ""), "Close-up");
                        z.Images = new List<ImageData>(new ImageData[] { img });
                        z.Untrusted = true;
                        z.App = UseName(w);
                        return z;
                    }
                }
            }
            using (Bitmap bm = shot)
            {
                const int maxSide = 1366;
                double sc = Math.Min(1.0, (double)maxSide / Math.Max(bm.Width, bm.Height));
                iw = Math.Max(1, (int)(bm.Width * sc));
                ih = Math.Max(1, (int)(bm.Height * sc));
                img = ImageTools.Encode(bm, maxSide);
                AppSession st = State(ctx);
                st.ShotWindow = w.Hwnd;
                st.ShotOf = w.Rect.Size;
                st.ShotScale = (double)bm.Width / iw;
                st.ShotW = iw;
                st.ShotH = ih;
            }
            string wait = Waiting(ctx, w);
            ToolOutcome o = ToolOutcome.Ok("Screenshot of \"" + w.Title + "\" (" + w.Process + "), " + iw + "x" + ih + " pixels; clicks at x,y use these pixels (0,0 is the window's top-left corner, with its title bar)." + (wait != null ? "\n" + wait : ""), iw + "x" + ih);
            o.Images = new List<ImageData>(new ImageData[] { img });
            o.Untrusted = true;
            o.App = UseName(w);
            return o;
        }
    }

    static class AppZoom
    {
        public const int MaxSide = 1366;

        public static bool Asked(Dictionary<string, object> a)
        {
            object v;
            if (a == null || !a.TryGetValue("zoom", out v) || v == null) return false;
            string s = v as string;
            return s == null || s.Trim().Length > 0;
        }

        public static string Parse(object value, out int[] box)
        {
            box = null;
            List<double> nums = new List<double>();
            List<object> list = value as List<object>;
            Dictionary<string, object> named = value as Dictionary<string, object>;
            if (named != null)
            {
                foreach (string[] keys in new string[][] { new string[] { "x", "left" }, new string[] { "y", "top" }, new string[] { "width", "w" }, new string[] { "height", "h" } })
                    foreach (string k in keys)
                        if (named.ContainsKey(k)) { nums.Add(Json.Num(named, k)); break; }
            }
            else if (list != null)
            {
                foreach (object o in list)
                {
                    double d;
                    if (double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) nums.Add(d);
                }
            }
            else
            {
                foreach (string part in Convert.ToString(value, CultureInfo.InvariantCulture).Split(new char[] { ',', ';', ' ', 'x', 'X', '[', ']', '(', ')' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    double d;
                    if (double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) nums.Add(d);
                    else { nums.Clear(); break; }
                }
            }
            if (nums.Count != 4) return "zoom is four numbers: x,y,width,height of the area in the last screenshot, such as \"400,300,500,250\".";
            foreach (double d in nums) if (double.IsNaN(d) || double.IsInfinity(d) || Math.Abs(d) > 100000) return "zoom is four numbers: x,y,width,height of the area in the last screenshot, such as \"400,300,500,250\".";
            box = new int[] { (int)Math.Round(nums[0]), (int)Math.Round(nums[1]), (int)Math.Round(nums[2]), (int)Math.Round(nums[3]) };
            return null;
        }

        public static string Fit(int[] box, int shotW, int shotH)
        {
            if (box[2] < 1 || box[3] < 1) return "zoom needs a width and a height above zero.";
            int left = Math.Max(0, box[0]), top = Math.Max(0, box[1]);
            int right = Math.Min(shotW, box[0] + box[2]), bottom = Math.Min(shotH, box[1] + box[3]);
            if (right - left < 8 || bottom - top < 8) return "That area is outside the screenshot, which is " + shotW + "x" + shotH + " pixels, or smaller than 8 pixels.";
            box[0] = left;
            box[1] = top;
            box[2] = right - left;
            box[3] = bottom - top;
            return null;
        }

        public static Rectangle Source(int[] box, double shotScale, int fullW, int fullH)
        {
            int x = Math.Max(0, Math.Min(fullW - 1, (int)Math.Floor(box[0] * shotScale)));
            int y = Math.Max(0, Math.Min(fullH - 1, (int)Math.Floor(box[1] * shotScale)));
            int r = Math.Max(x + 1, Math.Min(fullW, (int)Math.Ceiling((box[0] + box[2]) * shotScale)));
            int b = Math.Max(y + 1, Math.Min(fullH, (int)Math.Ceiling((box[1] + box[3]) * shotScale)));
            return new Rectangle(x, y, r - x, b - y);
        }

        public static double Grow(int w, int h)
        {
            double room = (double)MaxSide / Math.Max(1, Math.Max(w, h));
            return Math.Max(1.0, Math.Min(3.0, room));
        }

        public static Bitmap Cut(Bitmap whole, int[] box, double shotScale, out double times)
        {
            Rectangle src = Source(box, shotScale, whole.Width, whole.Height);
            double grow = Grow(src.Width, src.Height);
            double shrink = Math.Min(1.0, (double)MaxSide / Math.Max(src.Width, src.Height));
            double k = grow > 1.0 ? grow : shrink;
            int w = Math.Max(1, (int)Math.Round(src.Width * k)), h = Math.Max(1, (int)Math.Round(src.Height * k));
            Bitmap near = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(near))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(whole, new Rectangle(0, 0, w, h), src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel);
            }
            times = (double)w / Math.Max(1, box[2]);
            return near;
        }
    }

    class AppClickTool : AppTool
    {
        public override string Name { get { return "app_click"; } }
        public override string Description
        {
            get
            {
                return "Click in a desktop program you started: a control by its ref from app_read (like a12), or x and y in the last app_screenshot. Returns the window's controls afterwards.";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> button = P("string", "left (default), right or middle");
                button["enum"] = Json.A("left", "right", "middle");
                return Obj("ref", P("string", ""), false,
                           "x", P("integer", Px("X") + " (only when there is no ref)"), false,
                           "y", P("integer", Px("Y") + " (only when there is no ref)"), false,
                           "button", button, false,
                           "double", P("boolean", ""), false,
                           "clicks", P("integer", "1-3"), false,
                           "modifiers", P("string", "ctrl, shift, alt, or \"ctrl+shift\""), false,
                           "hold_ms", P("integer", "Press and hold (up to 15000)"), false,
                           "window", WindowArg(), false);
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            string r = S(a, "ref");
            string verb = B(a, "double", false) || I(a, "clicks", 1) == 2 ? "Double-click " : (S(a, "button") ?? "").StartsWith("right", StringComparison.OrdinalIgnoreCase) || B(a, "right", false) ? "Right-click " : "Click ";
            return verb + (string.IsNullOrEmpty(r) ? "at " + S(a, "x") + "," + S(a, "y") : r) + " in the app";
        }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string merr;
            MouseSpec mouse = MouseSpec.From(S(a, "button"), B(a, "right", false), B(a, "double", false), I(a, "clicks", 1), S(a, "modifiers"), I(a, "hold_ms", 0), out merr);
            if (mouse == null) return ToolOutcome.Fail(merr);
            string err;
            AppWindow w = Find(ctx, a, out err);
            if (w == null) return ToolOutcome.Fail(err);
            AppSession st = State(ctx);
            string r = (S(a, "ref") ?? "").Trim();
            AppElement el = null;
            if (r.Length > 0)
            {
                if (!st.Get(r, out el)) return ToolOutcome.Fail(UnknownRef(r)).Brief("Not done: the window needs reading first");
                string rwhy;
                w = RefWindow(ctx, a, w, st, out rwhy, "ref");
                if (w == null) return ToolOutcome.Fail(rwhy);
            }
            else if (a == null || !a.ContainsKey("x") || !a.ContainsKey("y")) return ToolOutcome.Fail("give ref or x and y (" + (ctx.Cfg.Vision ? "a position in the last picture" : "a position in the window") + ")." + Sent(a) + Lost(ctx, a, "x", "y"));
            string waiting = Waiting(ctx, w);
            if (waiting != null) return ToolOutcome.Fail(waiting);
            if (el != null && AppControl.StillDisabled(el))
                return ToolOutcome.Fail(r + (el.Name.Length > 0 ? " (" + el.Name + ")" : "") + " is disabled, so the program ignores clicks on it for now. It usually needs something else first, such as a field filled in or an item picked: look at the window for what is missing.").Brief("Disabled, not clicked");
            bool leftOnly = mouse.Button == "left" && !mouse.Ctrl && !mouse.Shift && !mouse.Alt && mouse.HoldMs == 0;
            string g = Gate(ctx, w, true, false, leftOnly ? "click" : "click+");
            if (g != null) return Denied(g);
            if (w.Terminal && mouse.Button != "left") return ToolOutcome.Fail("in a terminal, right and middle clicks paste the clipboard, so the agent can't use them. Type instead.");
            if (w.Terminal && el != null && ClipboardGuard.PasteLabel(el.Name)) return ToolOutcome.Fail("in a terminal, type the text instead of pasting it, so Mingent can check each command before it runs");
            TerminalState term = AppControl.TerminalOf(w);
            if (term != null)
            {
                string deny = TerminalEnter(ctx, w, term, "click");
                if (deny != null) return Denied(deny);
                lock (term) { term.Clicked = true; term.Lost("a click"); }
            }
            if (el != null && ClipboardGuard.PasteLabel(el.Name))
            {
                string pg = PasteGate(ctx, w);
                if (pg != null) return Denied(pg);
            }
            Point spot;
            string spotWhat;
            if (el != null) spot = new Point(el.Rect.X + el.Rect.Width / 2, el.Rect.Y + el.Rect.Height / 2);
            else if (ScreenPoint(ctx, a, w, st, "ref", "x", "y", true, out spot, out spotWhat) != null) spot = Point.Empty;
            bool left;
            string popup = ClosePopups(ctx, w, spot, out left);
            bool plain = mouse.Button == "left" && mouse.Clicks == 1 && !mouse.Ctrl && !mouse.Shift && !mouse.Alt && mouse.HoldMs == 0;
            string how;
            bool picked = false;
            how = null;
            AppControl.Relocate(el);
            string unseen = el != null ? AppControl.SightIssue(el, w) : null;
            if (el != null && plain && AppControl.IsItem(el) && unseen == null)
            {
                string f = AppControl.FocusWhenIdle(w, ctx.Ct);
                if (f != null) return ToolOutcome.Fail(f);
                string front = AppControl.Click(w, el.Rect.X + el.Rect.Width / 2, el.Rect.Y + el.Rect.Height / 2, mouse);
                if (front != null) return ToolOutcome.Fail(AppControl.NotDone(front.Replace("that spot", r), "it was not clicked")).Brief("Covered, not clicked");
                how = "Clicked " + r + (AppControl.Called(el).Length > 0 ? " (" + AppControl.Called(el) + ")" : "");
                picked = true;
            }
            else if (el != null && plain && AppControl.IsItem(el))
            {
                AppElement target = el;
                bool selected = false;
                AppControl.RunTimed(delegate { try { target.Acc.accSelect(3, target.Child); selected = true; } catch { } }, 4000);
                if (selected)
                {
                    how = "Selected " + r + (AppControl.Called(el).Length > 0 ? " (" + AppControl.Called(el) + ")" : "") + " without a click, since " + unseen + ". To open it, press Enter";
                    picked = true;
                }
            }
            if (!picked && el != null && plain && AppControl.Actionable(el.Role) && el.Role != 0x2A)
            {
                int outcome = 0;
                AppElement target = el;
                bool seen = unseen == null && el.Rect.Width > 0 && el.Rect.Height > 0 && !AppControl.OutOfView(el, w.Rect);
                AppControl.RunUntil(delegate
                {
                    string does = null;
                    if (seen) try { does = target.Acc.get_accDefaultAction(target.Child); } catch (Exception) { }
                    if (seen && string.IsNullOrEmpty(does)) { outcome = 2; return; }
                    try { target.Acc.accDoDefaultAction(target.Child); outcome = 1; }
                    catch { outcome = 2; }
                }, 5000, delegate { return AppControl.Exists(w.Hwnd) && !AppControl.Enabled(w.Hwnd); });
                if (outcome == 2)
                {
                    if (el.Rect.Width <= 0 || el.Rect.Height <= 0) return ToolOutcome.Fail(r + " has no place on screen now (it may be hidden or scrolled away), and the program didn't take the click another way. Read the window again.");
                    if (AppControl.OutOfView(el, w.Rect)) return ToolOutcome.Fail(r + " is out of view, scrolled away or outside the window, and can't be clicked from where it is. Scroll it into view, then click its new ref.");
                    string f = AppControl.FocusWhenIdle(w, ctx.Ct);
                    if (f != null) return ToolOutcome.Fail(f);
                    string front = AppControl.Click(w, el.Rect.X + el.Rect.Width / 2, el.Rect.Y + el.Rect.Height / 2, mouse);
                    if (front != null) return ToolOutcome.Fail(AppControl.NotDone(front.Replace("that spot", r), "it was not clicked")).Brief("Covered, not clicked");
                }
                how = "Clicked " + r + (AppControl.Called(el).Length > 0 ? " (" + AppControl.Called(el) + ")" : "");
                if (outcome == 0 && AppControl.Exists(w.Hwnd) && AppControl.Enabled(w.Hwnd)) how += "; the program is still busy with the click";
            }
            else if (!picked)
            {
                if (el != null && AppControl.OutOfView(el, w.Rect))
                    return ToolOutcome.Fail(r + " is out of view, scrolled away or outside the window, so " + (mouse.Clicks >= 3 ? "a triple-click" : mouse.Clicks == 2 ? "a double-click" : mouse.Button == "right" ? "a right-click" : mouse.Button == "middle" ? "a middle-click" : "a click") + " at its place would land on something else. Scroll it into view, then click its new ref.");
                string f = AppControl.FocusWhenIdle(w, ctx.Ct);
                if (f != null) return ToolOutcome.Fail(f);
                Point pt;
                string what;
                string perr = ScreenPoint(ctx, a, w, st, "ref", "x", "y", true, out pt, out what);
                if (perr != null) return ToolOutcome.Fail(perr);
                string front = AppControl.Click(w, pt.X, pt.Y, mouse);
                if (front != null) return ToolOutcome.Fail(AppControl.NotDone(front, "nothing was clicked")).Brief("Covered, not clicked");
                how = mouse.Describe() + " " + what;
            }
            return After(ctx, w, mouse.HoldMs > 0 ? 300 : 500, how, popup ?? LeftNote(ctx, w, left));
        }
    }

    class AppTypeTool : AppTool
    {
        public override string Name { get { return "app_type"; } }
        protected override string Act { get { return "type"; } }
        public override string Description { get { return "Type text into a desktop program you started, like a person at the keyboard. Give a ref from app_read to click into that field first (otherwise it types where the cursor is): the text replaces what a one-line field holds, and goes at the end of a larger text area, unless you set clear. Set enter=true to press Enter afterwards. It also types into a game's chat or command box once that is open."; } }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("text", P("string", ""), true,
                           "ref", P("string", "Field from app_read"), false,
                           "clear", P("boolean", "With a ref: replace what is in the field (default for a one-line field) or add to its end"), false,
                           "enter", P("boolean", "Press Enter afterwards"), false,
                           "description", P("string", "In a terminal, when this runs a command: a few plain words saying what it does, shown to the user when Mingent asks first"), false,
                           "window", WindowArg(), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { string r = (S(a, "ref") ?? "").Trim(); return r.Length == 0 ? "Type into the app" : "Type into " + r + " in the app"; }
        public override bool Untrusted { get { return true; } }

        static List<string> Offered(ToolContext ctx, AppWindow w, HashSet<IntPtr> before, HashSet<string> had)
        {
            List<string> names = new List<string>();
            bool whole;
            foreach (AppWindow x in All(ctx))
            {
                if (x.Pid != w.Pid || before.Contains(x.Hwnd)) continue;
                foreach (AppElement e in AppControl.Elements(x, 800, ctx.Ct, out whole)) if (AppControl.IsItem(e) && e.Name.Trim().Length > 0) names.Add(e.Name.Trim());
                if (names.Count > 0) return names;
            }
            foreach (AppElement e in AppControl.Elements(w, 1200, ctx.Ct, out whole)) if (AppControl.IsItem(e) && e.Name.Trim().Length > 0 && !had.Contains(e.Name + "@" + e.Rect.X + "," + e.Rect.Y)) names.Add(e.Name.Trim());
            return names;
        }

        static string Flat(string s) { return Regex.Replace(s ?? "", @"\s+", ""); }

        static void Arrived(ToolContext ctx, AppElement el, string text)
        {
            string end = Flat(text);
            if (end.Length == 0) return;
            if (end.Length > 24) end = end.Substring(end.Length - 24);
            DateTime from = DateTime.UtcNow, moved = from;
            string was = null;
            for (bool any = false; !ctx.Ct.IsCancelled && (DateTime.UtcNow - from).TotalSeconds < 8; ctx.Ct.Sleep(20))
            {
                string now = null;
                AppControl.RunTimed(delegate { try { now = el.Acc.get_accValue(el.Child); } catch (Exception) { } }, 1500);
                if (now == null || Flat(now).Contains(end)) return;
                if (now != was) { any = was != null; was = now; moved = DateTime.UtcNow; }
                else if ((DateTime.UtcNow - moved).TotalMilliseconds > (any ? 700 : was.Length == 0 && el.Value.Length == 0 ? 400 : 1500)) return;
            }
        }

        ToolOutcome Choose(ToolContext ctx, AppWindow w, AppSession st, AppElement el, string r, string text)
        {
            string who = r + (el.Name.Length > 0 ? " (" + el.Name + ")" : "");
            string f = AppControl.FocusWhenIdle(w, ctx.Ct);
            if (f != null) return ToolOutcome.Fail(f);
            HashSet<IntPtr> before = new HashSet<IntPtr>();
            foreach (AppWindow x in All(ctx)) before.Add(x.Hwnd);
            HashSet<string> had = new HashSet<string>();
            bool whole;
            foreach (AppElement e in AppControl.Elements(w, 1200, ctx.Ct, out whole)) if (AppControl.IsItem(e)) had.Add(e.Name + "@" + e.Rect.X + "," + e.Rect.Y);
            AppControl.Relocate(el);
            if (el.Rect.Width <= 0 || el.Rect.Height <= 0 || AppControl.OutOfView(el, w.Rect)) return ToolOutcome.Fail(who + " is out of view. Scroll it into view, then choose with its new ref.");
            string front = AppControl.Click(w, el.Rect.X + el.Rect.Width / 2, el.Rect.Y + el.Rect.Height / 2, false, false);
            if (front != null) return ToolOutcome.Fail(AppControl.NotDone(front.Replace("that spot", r), "nothing was chosen")).Brief("Covered, nothing chosen");
            List<string> names = new List<string>();
            for (int i = 0; i < 18 && names.Count == 0 && ctx.Ct.Sleep(80); i++)
            {
                if (i == 9) AppControl.Tap(0x73, 1);
                names = Offered(ctx, w, before, had);
            }
            if (names.Count == 0)
            {
                string typed = AppControl.Type(w, text, ctx.Ct);
                if (typed != null) return ToolOutcome.Fail(typed);
                AppControl.Tap(0x0D, 1);
                return After(ctx, w, 400, "Typed \"" + text + "\" in the list " + who + " and pressed Enter; check that it took it");
            }
            int at = ComboPick.Best(names, text);
            if (at < 0)
            {
                AppControl.Tap(0x1B, 1);
                List<string> some = names.Count > 40 ? names.GetRange(0, 40) : names;
                return ToolOutcome.Fail("no option of " + who + " matches \"" + text + "\". It has: " + string.Join(" | ", some.ToArray()) + (names.Count > 40 ? " | and " + (names.Count - 40) + " more" : "") + ".");
            }
            AppControl.Tap(0x24, 1);
            ctx.Ct.Sleep(25);
            AppControl.Tap(0x28, at);
            ctx.Ct.Sleep(25);
            AppControl.Tap(0x0D, 1);
            return After(ctx, w, 400, "Chose \"" + names[at] + "\" in " + who);
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string text = S(a, "text") ?? "";
            if (text.Length > 20000) return ToolOutcome.Fail("type at most 20000 characters at a time, or put more into a file and open that");
            string err;
            AppWindow w = Find(ctx, a, out err);
            if (w == null) return ToolOutcome.Fail(err);
            AppSession st = State(ctx);
            string r = (S(a, "ref") ?? "").Trim();
            AppElement el = null;
            if (r.Length > 0 && !st.Get(r, out el)) return ToolOutcome.Fail(UnknownRef(r)).Brief("Not done: the window needs reading first");
            AppElement box = AppControl.EditInside(el, st.Refs.Values);
            if (box != null) el = box;
            if (el != null && AppControl.StillDisabled(el))
                return ToolOutcome.Fail(r + (el.Name.Length > 0 ? " (" + el.Name + ")" : "") + " is disabled, so it takes no typing for now. It usually needs something else first, such as an option switched on: look at the window for what is missing.").Brief("Disabled, nothing typed");
            string rerr;
            w = RefWindow(ctx, a, w, st, out rerr, "ref");
            if (w == null) return ToolOutcome.Fail(rerr);
            string waiting = Waiting(ctx, w);
            if (waiting != null) return ToolOutcome.Fail(waiting);
            string g = Gate(ctx, w, true);
            if (g != null) { ToolOutcome d = ToolOutcome.Fail(g); d.Denied = g.StartsWith("The user"); return d; }
            if (el != null && AppControl.IsPassword(el))
            {
                PermissionAsk ask = new PermissionAsk();
                ask.Kind = "app";
                ctx.Guard(ask, PermissionCategory.BrowserSensitive);
                ask.High = true;
                ask.AllowRemember = false;
                ask.Title = "Type into a password field";
                ask.Detail = w.Process + ": \"" + w.Title + "\"";
                ask.Reason = "This field is marked as a password field.";
                if (!ctx.Approve(ask)) { ToolOutcome d = ToolOutcome.Fail("The user did not allow typing into this password field."); d.Denied = true; return d; }
            }
            if (el != null && w.Terminal)
            {
                TerminalState tt = AppControl.TerminalOf(w);
                if (tt != null)
                {
                    string deny = TerminalEnter(ctx, w, tt, "click");
                    if (deny != null) return Denied(deny);
                    lock (tt) { tt.Clicked = true; tt.Lost("a click"); }
                }
            }
            if (el != null && AppControl.IsCombo(el) && !AppControl.EditableCombo(el) && !w.Terminal) return Choose(ctx, w, st, el, r, text);
            bool left = false;
            string popup = el != null ? ClosePopups(ctx, w, new Point(el.Rect.X + el.Rect.Width / 2, el.Rect.Y + el.Rect.Height / 2), out left) : null;
            string f = AppControl.FocusWhenIdle(w, ctx.Ct);
            if (f != null) return ToolOutcome.Fail(f);
            string where = "";
            if (el != null)
            {
                bool focused = false;
                AppElement target = el;
                AppControl.RunTimed(delegate { target.Acc.accSelect(1, target.Child); focused = true; }, 4000);
                AppControl.Relocate(el);
                bool inView = el.Rect.Width > 0 && el.Rect.Height > 0 && !AppControl.OutOfView(el, w.Rect);
                string front = inView ? AppControl.Click(w, el.Rect.X + el.Rect.Width / 2, el.Rect.Y + el.Rect.Height / 2, false, false) : null;
                if (front != null && !focused) return ToolOutcome.Fail(AppControl.NotDone(front.Replace("that spot", r), "nothing was typed")).Brief("Covered, nothing typed");
                if (!inView && !focused) return ToolOutcome.Fail(r + " is out of view and did not take the keyboard focus, so nothing was typed. Scroll it into view, then type with its new ref.");
                Thread.Sleep(AppControl.Hurry ? 8 : 30);
                if (AppControl.IsTextField(el) && AppControl.IsFileDialog(w))
                {
                    if (!AppControl.StaysFocused(w)) return ToolOutcome.Fail("typing stopped because another window came to the front");
                    AppControl.Key(0x24, null);
                    AppControl.Key(0x23, new List<ushort>(new ushort[] { 0x10 }));
                }
                else if ((AppControl.IsEdit(el) || AppControl.EditableCombo(el)) && !w.Terminal)
                {
                    bool clear = a != null && a.ContainsKey("clear") ? B(a, "clear", false) : AppControl.EditableCombo(el) || AppControl.OneLine(el);
                    if (clear || el.Value.Length > 0)
                    {
                        if (!AppControl.StaysFocused(w)) return ToolOutcome.Fail("typing stopped because another window came to the front");
                        List<ushort> ctrl = new List<ushort>(new ushort[] { 0x11 });
                        if (clear)
                        {
                            AppControl.Key(0x24, ctrl);
                            AppControl.Key(0x23, new List<ushort>(new ushort[] { 0x11, 0x10 }));
                        }
                        else AppControl.Key(0x23, ctrl);
                        if (el.Value.Length > 0) where = clear ? " in place of the text the field held" : " after the text already in the field";
                    }
                }
            }
            if (w.Terminal) return TerminalType(ctx, w, text, B(a, "enter", false), S(a, "description"));
            string terr = AppControl.Type(w, text, ctx.Ct);
            if (terr != null) return ToolOutcome.Fail(terr);
            if (el != null && !AppControl.IsPassword(el) && (AppControl.IsTextField(el) || AppControl.EditableCombo(el))) Arrived(ctx, el, text);
            bool emptied = text.Length == 0 && where.StartsWith(" in place", StringComparison.Ordinal);
            if (emptied) AppControl.Key(0x2E, null);
            if (text.Length > 100)
            {
                List<string> typed = State(ctx).Typed;
                if (typed.Count > 3) typed.RemoveAt(0);
                typed.Add(text);
            }
            if (B(a, "enter", false))
            {
                string d = AppControl.NewDialog(w);
                if (d != null) return ToolOutcome.Fail(d.Replace("typing stopped", "Enter was not pressed"));
                if (!AppControl.StaysFocused(w)) return ToolOutcome.Fail("Enter was not pressed because another window came to the front");
                AppControl.Key(0x0D, null);
            }
            string note;
            AppWindow now = Settle(ctx, w, 400, out note);
            string first = popup ?? LeftNote(ctx, w, left);
            if (first != null) note = first + "." + (note != null ? " " + note : "");
            if (AppControl.EditableCombo(el) && !B(a, "enter", false)) note = "A box like this may only take the new value once Tab or Enter is pressed, and some take only one of the two: check that it did." + (note != null ? " " + note : "");
            string summary = (emptied ? "Emptied the field" : "Typed " + text.Length + " characters" + where) + (B(a, "enter", false) ? " and pressed Enter" : "");
            if (now == null) return ToolOutcome.Ok(summary + ". The program has no open windows now.", summary);
            ToolOutcome o = ToolOutcome.Ok(Read(ctx, now, st, summary + "." + (note != null ? " " + note : "")), summary);
            o.Untrusted = true;
            o.App = UseName(now);
            return o;
        }
    }

    static class ComboPick
    {
        static string Plain(string s) { return Regex.Replace((s ?? "").Replace("&", "").Replace('\u2019', '\'').ToLowerInvariant(), @"\s+", " ").Trim(); }

        public static int Best(List<string> names, string text)
        {
            string q = Plain(text);
            if (q.Length == 0) return -1;
            for (int way = 0; way < 3; way++)
                for (int i = 0; i < names.Count; i++)
                {
                    string n = Plain(names[i]);
                    if (way == 0 ? n == q : way == 1 ? n.StartsWith(q, StringComparison.Ordinal) : n.IndexOf(q, StringComparison.Ordinal) >= 0) return i;
                }
            return -1;
        }
    }

    class AppKeyTool : AppTool
    {
        public override string Name { get { return "app_key"; } }
        protected override string Act { get { return "key"; } }
        public override string Description
        {
            get
            {
                return "Press keys in a desktop program you started. Any key works: Enter, Tab, Escape, Backspace, arrows, PageDown, Home, F1-F24, Numpad keys, ContextMenu, Alt (menu bar) or a character, with Ctrl+, Shift+ and Alt+ for shortcuts (Ctrl+S, Alt+F4). Keys joined with + go down together (W+D), keys separated by spaces one after the other (\"Tab Tab Enter\"). To type words use app_type; in a game first open its chat or command box with the game's key for it, often T or /.";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("key", P("string", ""), true,
                           "repeat", P("integer", "Press the whole sequence this many times"), false,
                           "hold_ms", P("integer", "Hold the keys down this long, for games (at most 10000)"), false,
                           "description", P("string", "In a terminal, when Enter runs the command on the line: a few plain words saying what it does"), false,
                           "window", WindowArg(), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { int n = I(a, "repeat", 1), h = I(a, "hold_ms", 0); return (h > 0 ? "Hold " : "Press ") + S(a, "key") + (h > 0 ? " for " + (h % 1000 == 0 ? (h / 1000) + " s" : h + " ms") : "") + (n > 1 ? " x" + n : "") + " in the app"; }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string perr;
            int hold = I(a, "hold_ms", 0);
            List<KeyPress> keys = KeyCombo.Sequence(S(a, "key"), I(a, "repeat", 1), hold > 0, out perr);
            if (keys == null) return ToolOutcome.Fail(KeyCombo.TypeInstead(perr, S(a, "key"), "app_type", true));
            string herr = KeyCombo.HoldError(keys, hold);
            if (herr != null) return ToolOutcome.Fail(herr);
            bool escOnly = hold <= 0, paste = false, copy = false;
            foreach (KeyPress k in keys)
            {
                string sys = null;
                foreach (KeyPress x in KeyCombo.Parts(k)) if (sys == null) sys = AppControl.SystemKey(x);
                if (sys != null) return ToolOutcome.Fail(sys);
                if (!(k.Vk == 27 && !k.Ctrl && !k.Alt && !k.Shift && k.With == null)) escOnly = false;
                if (ClipboardGuard.IsPaste(k)) paste = true;
                if (ClipboardGuard.IsCopy(k)) copy = true;
            }
            string err;
            AppWindow w = Find(ctx, a, out err);
            if (w == null) return ToolOutcome.Fail(err);
            string waiting = Waiting(ctx, w);
            if (waiting != null) return ToolOutcome.Fail(waiting);
            string g = Gate(ctx, w, true, escOnly);
            if (g != null) return Denied(g);
            if (paste && w.Terminal) return ToolOutcome.Fail("in a terminal, type the text instead of pasting it, so Mingent can check each command before it runs");
            if (paste)
            {
                string pg = PasteGate(ctx, w);
                if (pg != null) return Denied(pg);
            }
            if (w.Terminal)
            {
                if (hold > 0) return ToolOutcome.Fail("hold_ms doesn't work in a terminal; press the keys without it");
                uint was = copy ? ClipboardGuard.Now() : 0;
                ToolOutcome to = TerminalKeys(ctx, w, keys, S(a, "description"));
                if (copy) ClipboardGuard.AfterCopy(was);
                return to;
            }
            string f = AppControl.FocusWhenIdle(w, ctx.Ct);
            if (f != null) return ToolOutcome.Fail(f);
            uint before = copy ? ClipboardGuard.Now() : 0;
            string kerr = AppControl.Press(w, keys, hold, ctx.Ct);
            if (kerr != null) return ToolOutcome.Fail(kerr);
            string how = KeyCombo.Describe(keys, hold);
            ToolOutcome o = After(ctx, w, 400, how);
            if (copy) ClipboardGuard.AfterCopy(before);
            return o;
        }
    }

    class AppScrollTool : AppTool
    {
        public override string Name { get { return "app_scroll"; } }
        protected override string Act { get { return "scroll"; } }
        public override string Description
        {
            get
            {
                return "Turn the mouse wheel in a desktop program you started, in the middle of the window or at a list, document or panel (ref from app_read, or x and y in app_screenshot).";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> d = P("string", "up, down, left or right");
                d["enum"] = Json.A("up", "down", "left", "right");
                return Obj("direction", d, true,
                           "notches", P("integer", "1-50 (default 5; one is about 3 lines)"), false,
                           "ref", P("string", ""), false,
                           "x", P("integer", Px("X") + ", to scroll at"), false,
                           "y", P("integer", Px("Y") + ", to scroll at"), false,
                           "window", WindowArg(), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return "Scroll " + (S(a, "direction") ?? "down") + " in the app"; }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string dir = (S(a, "direction") ?? "down").Trim().ToLowerInvariant();
            if (dir != "up" && dir != "down" && dir != "left" && dir != "right") return ToolOutcome.Fail("direction must be up, down, left or right");
            int n = Math.Max(1, Math.Min(50, I(a, "notches", 5)));
            string err;
            AppWindow w = Find(ctx, a, out err);
            if (w == null) return ToolOutcome.Fail(err);
            AppSession st = State(ctx);
            string rwhy;
            w = RefWindow(ctx, a, w, st, out rwhy, "ref");
            if (w == null) return ToolOutcome.Fail(rwhy);
            string waiting = Waiting(ctx, w);
            if (waiting != null) return ToolOutcome.Fail(waiting);
            string g = Gate(ctx, w, true);
            if (g != null) return Denied(g);
            string f = AppControl.FocusWhenIdle(w, ctx.Ct);
            if (f != null) return ToolOutcome.Fail(f);
            Point pt;
            string what;
            string perr = ScreenPoint(ctx, a, w, st, "ref", "x", "y", false, out pt, out what);
            if (perr != null) return ToolOutcome.Fail(perr);
            bool horizontal = dir == "left" || dir == "right";
            int sign = dir == "up" || dir == "right" ? 1 : -1;
            string front = AppControl.Wheel(w, pt.X, pt.Y, horizontal, sign * n);
            if (front != null) return ToolOutcome.Fail(AppControl.NotDone(front, "nothing was scrolled")).Brief("Covered, not scrolled");
            return After(ctx, w, 300, "Scrolled " + dir + " " + n + " notch" + (n == 1 ? "" : "es") + " " + what);
        }
    }

    class AppHoverTool : AppTool
    {
        public override string Name { get { return "app_hover"; } }
        protected override string Act { get { return "hover"; } }
        public override string Description
        {
            get
            {
                return "Move the mouse over a control (ref) or a position (x and y in app_screenshot) in a desktop program you started, to show a tooltip or open a hover menu. dx and dy are for games: they move the mouse by that much from where it is, which turns the view in 3D games. How far depends on the game: try about 100 and check with app_screenshot.";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("ref", P("string", ""), false,
                           "x", P("integer", Px("X") + " (only when there is no ref)"), false,
                           "y", P("integer", Px("Y") + " (only when there is no ref)"), false,
                           "dx", P("integer", "Right, or left if negative (-5000 to 5000)"), false,
                           "dy", P("integer", "Down, or up if negative"), false,
                           "window", WindowArg(), false);
            }
        }
        public override string Label(Dictionary<string, object> a)
        {
            int dx = (int)Math.Round(By(a, "dx")), dy = (int)Math.Round(By(a, "dy"));
            if (dx != 0 || dy != 0) return "Move the mouse by " + dx + "," + dy + " in the app";
            string r = S(a, "ref");
            return "Hover " + (string.IsNullOrEmpty(r) ? "at " + S(a, "x") + "," + S(a, "y") : "over " + r) + " in the app";
        }
        public override bool Untrusted { get { return true; } }

        static bool Given(Dictionary<string, object> a, string k)
        {
            object v;
            return a != null && a.TryGetValue(k, out v) && v != null && !(v is string && ((string)v).Trim().Length == 0);
        }

        static double By(Dictionary<string, object> a, string k)
        {
            double v = D(a, k, 0);
            return double.IsNaN(v) ? 0 : Math.Max(-1e6, Math.Min(1e6, v));
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            double rx = By(a, "dx"), ry = By(a, "dy");
            if (Math.Abs(rx) > 5000 || Math.Abs(ry) > 5000) return ToolOutcome.Fail("dx and dy must be between -5000 and 5000; to move further, hover again");
            int dx = (int)Math.Round(rx), dy = (int)Math.Round(ry);
            bool by = dx != 0 || dy != 0;
            bool to = Given(a, "ref") || Given(a, "x") || Given(a, "y");
            if (by && to) return ToolOutcome.Fail("give either dx/dy to move the mouse from where it is, or a ref or x/y to move it to a place, not both");
            if (!by && !to && (Given(a, "dx") || Given(a, "dy"))) return ToolOutcome.Fail("dx and dy are both 0, so there is nothing to move");
            string err;
            AppWindow w = Find(ctx, a, out err);
            if (w == null) return ToolOutcome.Fail(err);
            AppSession st = State(ctx);
            string rwhy;
            w = RefWindow(ctx, a, w, st, out rwhy, "ref");
            if (w == null) return ToolOutcome.Fail(rwhy);
            string waiting = Waiting(ctx, w);
            if (waiting != null) return ToolOutcome.Fail(waiting);
            string g = Gate(ctx, w, true);
            if (g != null) return Denied(g);
            string f = AppControl.FocusWhenIdle(w, ctx.Ct);
            if (f != null) return ToolOutcome.Fail(f);
            if (by)
            {
                string merr = AppControl.Move(w, dx, dy, ctx.Ct);
                if (merr != null) return ToolOutcome.Fail(merr);
                return After(ctx, w, 700, "Moved the mouse by " + dx + "," + dy);
            }
            Point pt;
            string what;
            string perr = ScreenPoint(ctx, a, w, st, "ref", "x", "y", true, out pt, out what);
            if (perr != null) return ToolOutcome.Fail(perr);
            string front = AppControl.Hover(w, pt.X, pt.Y);
            if (front != null) return ToolOutcome.Fail(AppControl.NotDone(front, "the mouse was not moved")).Brief("Covered, not moved");
            return After(ctx, w, 700, "Moved the mouse " + (what.StartsWith("at ", StringComparison.Ordinal) ? "to " + what.Substring(3) : "over " + what));
        }
    }

    class AppDragTool : AppTool
    {
        public override string Name { get { return "app_drag"; } }
        protected override string Act { get { return "drag"; } }
        public override string Description
        {
            get
            {
                return "Drag with the left mouse button in a desktop program you started, from a ref (or x and y) to another ref (or to_x and to_y): sliders, moving items, resizing panes, drawing, selecting text.";
            }
        }
        public override Dictionary<string, object> Schema
        {
            get
            {
                return Obj("ref", P("string", ""), false,
                           "x", P("integer", "" + (Blind ? "window" : "screenshot")), false,
                           "y", P("integer", "" + (Blind ? "window" : "screenshot")), false,
                           "to_ref", P("string", ""), false,
                           "to_x", P("integer", "" + (Blind ? "window" : "screenshot")), false,
                           "to_y", P("integer", "" + (Blind ? "window" : "screenshot")), false,
                           "window", WindowArg(), false);
            }
        }
        public override string Label(Dictionary<string, object> a) { return "Drag in the app"; }
        public override bool Untrusted { get { return true; } }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string err;
            AppWindow w = Find(ctx, a, out err);
            if (w == null) return ToolOutcome.Fail(err);
            AppSession st = State(ctx);
            string rwhy;
            w = RefWindow(ctx, a, w, st, out rwhy, "ref", "to_ref");
            if (w == null) return ToolOutcome.Fail(rwhy);
            string waiting = Waiting(ctx, w);
            if (waiting != null) return ToolOutcome.Fail(waiting);
            string g = Gate(ctx, w, true);
            if (g != null) return Denied(g);
            TerminalState term = AppControl.TerminalOf(w);
            if (term != null)
            {
                string deny = TerminalEnter(ctx, w, term, "drag");
                if (deny != null) return Denied(deny);
                lock (term) { term.Clicked = true; term.Lost("dragging"); }
            }
            Point spot;
            string spotWhat;
            if (ScreenPoint(ctx, a, w, st, "ref", "x", "y", true, out spot, out spotWhat) != null) spot = Point.Empty;
            bool left;
            string popup = ClosePopups(ctx, w, spot, out left);
            string f = AppControl.FocusWhenIdle(w, ctx.Ct);
            if (f != null) return ToolOutcome.Fail(f);
            Point from, to;
            string fromWhat, toWhat;
            string e1 = ScreenPoint(ctx, a, w, st, "ref", "x", "y", true, out from, out fromWhat);
            if (e1 != null) return ToolOutcome.Fail(e1);
            string e2 = ScreenPoint(ctx, a, w, st, "to_ref", "to_x", "to_y", true, out to, out toWhat);
            if (e2 != null) return ToolOutcome.Fail(e2);
            string front = AppControl.Drag(w, from.X, from.Y, to.X, to.Y);
            if (front != null) return ToolOutcome.Fail(AppControl.NotDone(front, "nothing was dragged")).Brief("Covered, not dragged");
            return After(ctx, w, 400, "Dragged from " + (fromWhat.StartsWith("at ", StringComparison.Ordinal) ? fromWhat.Substring(3) : fromWhat) + " to " + (toWhat.StartsWith("at ", StringComparison.Ordinal) ? toWhat.Substring(3) : toWhat), popup ?? LeftNote(ctx, w, left));
        }
    }
}
