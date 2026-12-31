using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MinGent.Workspace;

namespace MinGent
{
    static class CodeBuild
    {
        const int Version = 1;
        static readonly Regex HasMain = new Regex(@"\bstatic\s+(?:void|int)\s+Main\s*\(", RegexOptions.CultureInvariant);
        static readonly Regex Parted = new Regex(@"\A(?:\s*(?://[^\n]*\n|using\s+(?:static\s+)?[A-Za-z_][\w.]*\s*(?:=\s*[\w.<>, ]+)?;))+", RegexOptions.CultureInvariant);
        static readonly Regex LeadingUsing = new Regex(@"^\s*using\s+(?:static\s+)?[A-Za-z_][\w.]*\s*(?:=\s*[\w.<>, ]+)?;\s*$", RegexOptions.CultureInvariant);
        static readonly string[] Defaults = { "System", "System.Collections.Generic", "System.Globalization", "System.IO", "System.Linq", "System.Text", "System.Text.RegularExpressions", "MinGent.Workspace" };
        static readonly string[] Refs = { "System.dll", "System.Core.dll", "System.Drawing.dll", "System.Xml.dll", "System.Xml.Linq.dll", "System.Data.dll", "System.Numerics.dll", "System.IO.Compression.dll", "System.IO.Compression.FileSystem.dll", "System.Net.Http.dll", "System.Windows.Forms.dll", "Microsoft.CSharp.dll", "System.Web.Extensions.dll" };

        public static string Exe { get { return System.Reflection.Assembly.GetExecutingAssembly().Location; } }

        public static string Folder
        {
            get
            {
                string root = Program.TempDir ?? Path.GetTempPath();
                return Path.Combine(root, "code");
            }
        }

        public static string Wrap(string code, out bool script) { return Wrap(code, null, null, out script); }

        static string Wrap(string code, HashSet<string> inside, List<OldSharp.Moved> moved, out bool script)
        {
            script = !HasMain.IsMatch(code);
            string[] lines = Parted.Replace(code.Replace("\r\n", "\n").Replace('\r', '\n'), delegate(Match m) { return Regex.Replace(m.Value, @";[ \t]*(?=using\s)", ";\n"); }).Split('\n');
            List<string> usings = new List<string>(Defaults);
            List<string> verbatim = new List<string>();
            int i = 0;
            for (; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0 || t.StartsWith("//", StringComparison.Ordinal)) continue;
                if (!LeadingUsing.IsMatch(lines[i])) break;
                string u = Regex.Replace(t, @"^using\s+|;\s*$", "").Trim();
                if (Regex.IsMatch(u, @"^static\s+System\.(?:Math|Console)$")) continue;
                if (u.Contains("=") || u.StartsWith("static ", StringComparison.Ordinal)) verbatim.Add(t);
                else if (!usings.Contains(u)) usings.Add(u);
                lines[i] = "";
            }
            StringBuilder sb = new StringBuilder();
            foreach (string u in usings) sb.Append("using ").Append(u).Append(";\n");
            foreach (string v in verbatim) sb.Append(v).Append('\n');
            if (script) sb.Append("static class Script\n{\n[STAThread]\nstatic void Main(string[] args)\n{\n");
            string body = OldSharp.Down(string.Join("\n", lines)), beside = script ? OldSharp.Outside(ref body, inside, moved) : "";
            sb.Append("#line 1 \"program.cs\"\n");
            sb.Append(body);
            if (script) sb.Append("\n#line hidden\n}\n").Append(beside).Append("#line hidden\n}\n");
            else sb.Append("\n#line default\n");
            return sb.ToString();
        }

        static string Runner()
        {
            return @"using System;
using System.Reflection;
using System.Runtime.CompilerServices;
static class MinGentRun
{
    [STAThread]
    static int Main(string[] args)
    {
        try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch (Exception) { }
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        string home = Environment.GetEnvironmentVariable(""MINGENT_EXE"") ?? @""" + Exe.Replace("\"", "\"\"") + @""";
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e) { return string.Equals(new AssemblyName(e.Name).Name, ""Mingent"", StringComparison.OrdinalIgnoreCase) ? Assembly.LoadFrom(home) : null; };
        return Go(args);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Go(string[] args)
    {
        MethodInfo main = null;
        foreach (Type t in typeof(MinGentRun).Assembly.GetTypes())
        {
            if (t == typeof(MinGentRun)) continue;
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                if (m.Name == ""Main"" && (m.GetParameters().Length == 0 || m.GetParameters().Length == 1)) { main = m; break; }
            if (main != null) break;
        }
        if (main == null) { Console.Error.WriteLine(""The program has no static Main method.""); return 2; }
        try
        {
            object r = main.Invoke(null, main.GetParameters().Length == 1 ? new object[] { args } : null);
            Console.Out.Flush();
            return r is int ? (int)r : 0;
        }
        catch (TargetInvocationException e)
        {
            Exception x = e.InnerException ?? e;
            Console.Out.Flush();
            Console.Error.WriteLine(""Unhandled exception: "" + x.GetType().Name + "": "" + x.Message);
            string line = null;
            foreach (string f in (x.StackTrace ?? """").Split('\n'))
                if (f.Contains(""program.cs:line "")) { line = f.Substring(f.LastIndexOf(""program.cs:line "") + 16).Trim(); break; }
            if (line != null) Console.Error.WriteLine(""  at line "" + line + "" of the program"");
            Exception inner = x.InnerException;
            if (inner != null) Console.Error.WriteLine(""  caused by "" + inner.GetType().Name + "": "" + inner.Message);
            return 1;
        }
    }
}
";
        }

        public static string Build(string code, out string exe, out bool script, out string errors)
        {
            HashSet<string> inside = new HashSet<string>();
            string now = code;
            for (int go = 0; ; go++)
            {
                List<OldSharp.Moved> moved = new List<OldSharp.Moved>();
                string source = Wrap(now, inside, moved, out script), bad = Compile(code, source, out exe, out errors);
                if (bad == null || errors == null || go == 3) return bad;
                string mended = OldSharp.Mend(now, errors);
                if (mended == null && !OldSharp.Inside(errors, moved, inside)) return bad;
                now = mended ?? now;
            }
        }

        static string Compile(string code, string source, out string exe, out string errors)
        {
            exe = null;
            errors = null;
            string csc = Native.CSharpCompiler();
            if (csc == null) return "Windows' C# compiler (csc.exe in the .NET Framework 4 folder) was not found on this PC.";
            string stamp;
            try { stamp = File.GetLastWriteTimeUtc(Exe).Ticks.ToString(CultureInfo.InvariantCulture); } catch (Exception) { stamp = "0"; }
            string hash;
            using (SHA256 sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Version + "\n" + stamp + "\n" + source))).Replace("-", "").Substring(0, 20).ToLowerInvariant();
            string dir = Path.Combine(Folder, hash);
            exe = Path.Combine(dir, "program.exe");
            if (File.Exists(exe)) return null;
            Clean();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "program.cs"), source, new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(dir, "runner.cs"), Runner(), new UTF8Encoding(true));
            string fw = Path.GetDirectoryName(csc);
            StringBuilder rsp = new StringBuilder();
            rsp.Append("/nologo /noconfig /optimize+ /debug:pdbonly /target:exe /platform:anycpu /utf8output /codepage:65001 /warn:0 /main:MinGentRun\n");
            rsp.Append("/out:\"").Append(exe).Append("\"\n");
            foreach (string r in Refs) { string p = Path.Combine(fw, r); if (File.Exists(p)) rsp.Append("/r:\"").Append(p).Append("\"\n"); }
            rsp.Append("/r:\"").Append(Exe).Append("\"\n");
            rsp.Append("\"").Append(Path.Combine(dir, "program.cs")).Append("\"\n\"").Append(Path.Combine(dir, "runner.cs")).Append("\"\n");
            File.WriteAllText(Path.Combine(dir, "build.rsp"), rsp.ToString());
            ProcessStartInfo psi = new ProcessStartInfo(csc, "@\"" + Path.Combine(dir, "build.rsp") + "\"");
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.WorkingDirectory = dir;
            string output;
            using (Process p = Process.Start(psi))
            {
                System.Threading.Tasks.Task<string> err = p.StandardError.ReadToEndAsync();
                output = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(120000)) { try { p.Kill(); } catch (Exception) { } return "The C# compiler did not finish within 2 minutes."; }
                output += err.Result;
            }
            if (File.Exists(exe)) return null;
            errors = Errors(output);
            try { Directory.Delete(dir, true); } catch (Exception) { }
            string other = Foreign.IsMatch(code) ? "Python" : Script.IsMatch(code) ? "JavaScript" : null;
            if (other == null) return "The program did not compile.";
            errors = null;
            return "That is " + other + ", and run_code runs C# 5 only. Write the same in C#.";
        }

        static readonly Regex Foreign = new Regex(@"^\s*(?:import [a-z_][\w., ]*|from [\w.]+ import .+|def \w+\(.*\)\s*(?:->.*)?:)\s*(?:#.*)?$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        static readonly Regex Script = new Regex(@"^\s*(?:(?:const|let) \w+\s*=|console\.log\(|function \w+\()", RegexOptions.Multiline | RegexOptions.CultureInvariant);

        static string Errors(string output)
        {
            StringBuilder sb = new StringBuilder();
            int n = 0;
            bool runner = false;
            foreach (string line0 in output.Replace("\r", "").Split('\n'))
            {
                string line = line0.Trim();
                if (line.Length == 0 || line.IndexOf(": error ", StringComparison.Ordinal) < 0) continue;
                if (line.Contains("runner.cs")) { runner = true; continue; }
                Match m = Regex.Match(line, @"program\.cs\((\d+),(\d+)\):\s*error\s+(CS\d+):\s*(.*)$");
                if (m.Success) line = "line " + m.Groups[1].Value + ", column " + m.Groups[2].Value + ": " + m.Groups[3].Value + " " + m.Groups[4].Value;
                else line = Regex.Replace(line, @"^.*?: error ", "error ");
                if (++n > 25) { sb.Append("(more errors not shown)\n"); break; }
                sb.Append(line).Append('\n');
            }
            if (n == 0) sb.Append(runner ? "Mingent's runner failed to compile, which points at a problem in Mingent itself.\n" : output.Trim().Length > 0 ? Shell.ForModel(output, 3000) + "\n" : "(the compiler printed nothing)\n");
            string all = sb.ToString();
            List<string> hints = new List<string>();
            if (Regex.IsMatch(all, @"CS1056|CS1525|CS1002|CS1003|CS1513|CS1519|CS8|CS1061.*Deconstruct|CS1644|CS0246.*\(|\$""", RegexOptions.CultureInvariant))
                hints.Add("Windows' compiler knows C# 5. Mingent turns most newer code into it ($\"...\" strings, => bodies, functions beside the statements, out var, new()), but not tuples, pattern matching, switch expressions, records, ?. in long chains or [1, 2, 3] lists.");
            if (all.Contains("CS0246") || all.Contains("CS0103")) hints.Add("A name was not found: check the spelling and the using lines. Mingent's library is in namespace MinGent.Workspace (run_code with topic shows each part).");
            if (all.Contains("CS0161")) hints.Add("Every code path of a method that returns a value must return one.");
            foreach (string h in hints) all += h + "\n";
            return all;
        }

        static DateTime lastClean = DateTime.MinValue;

        static void Clean()
        {
            if ((DateTime.UtcNow - lastClean).TotalHours < 6) return;
            lastClean = DateTime.UtcNow;
            try
            {
                if (!Directory.Exists(Folder)) return;
                foreach (string d in Directory.GetDirectories(Folder))
                    if ((DateTime.UtcNow - Directory.GetLastWriteTimeUtc(d)).TotalDays > 3) try { Directory.Delete(d, true); } catch (Exception) { }
            }
            catch (Exception) { }
        }

        static readonly Regex Beyond = new Regex(@"\b(WebClient|HttpClient|HttpWebRequest|WebRequest|Socket|TcpClient|UdpClient|FtpWebRequest|SmtpClient|System\s*\.\s*Net|Mail|Dns|WebBrowser|Clipboard|Registry\w*|Win32|Environment|SpecialFolder|DriveInfo|DllImport|extern|unsafe|dynamic|Reflection|Assembly|Activator|GetType|InvokeMember|CodeDom|Expression|Emit|Marshal|Process\w*|AppDomain|ManagementObject\w*|GetFullPath|GetTempPath|GetTempFileName|CreateShortcut|ProtectedData|Uri)\b|[A-Za-z]:\\|\\\\|\.\.[\\/]|\\u[0-9a-fA-F]{4}|file:|https?:", RegexOptions.CultureInvariant);

        public static CodeRun Risk(string code, string source)
        {
            CodeRun r = new CodeRun();
            r.Source = code;
            r.Title = "Run a C# program";
            r.What = "Runs a C# program the agent wrote";
            string hash;
            using (SHA256 sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(code))).Replace("-", "").Substring(0, 24);
            r.Key = "code:" + hash;
            string c = Regex.Replace(source, @"//[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline);
            r.Network = Regex.IsMatch(c, @"\b(WebClient|HttpClient|HttpWebRequest|WebRequest|Socket|TcpClient|UdpClient|FtpWebRequest|SmtpClient|System\.Net)\b");
            if (Regex.IsMatch(c, @"\b(Process\s*\.\s*Start|ProcessStartInfo)\b")) { r.Danger = "starts other programs"; r.Category = PermissionCategory.Launch; }
            else if (Regex.IsMatch(c, @"\b(DllImport|extern\s|Marshal\s*\.\s*GetDelegateForFunctionPointer|Assembly\s*\.\s*(Load|LoadFrom|LoadFile|UnsafeLoadFrom)|Type\s*\.\s*GetTypeFromProgID|Activator\s*\.\s*CreateInstance\s*\(\s*Type\s*\.\s*GetTypeFromCLSID)\b")) { r.Danger = "calls into Windows or loads other code directly"; r.Category = PermissionCategory.System; }
            else if (Regex.IsMatch(c, @"\bRegistry(Key)?\s*\.\s*\w*\s*\.?\s*(SetValue|DeleteValue|DeleteSubKey|DeleteSubKeyTree|CreateSubKey)\b|\.\s*(SetValue|DeleteValue|DeleteSubKey|DeleteSubKeyTree|CreateSubKey)\s*\(") && c.Contains("Registry")) { r.Danger = "changes Windows settings in the registry"; r.Category = PermissionCategory.System; }
            else if (Regex.IsMatch(c, @"EnvironmentVariableTarget\s*\.\s*(Machine|User)")) { r.Danger = "changes environment variables for the whole user or PC"; r.Category = PermissionCategory.System; }
            else if (Regex.IsMatch(c, @"\b(File|Directory|FileSystem)\s*\.\s*(Delete|DeleteDirectory|DeleteFile)\s*\(|\.\s*Delete\s*\(\s*(true)?\s*\)")) { r.Danger = "deletes files or folders"; r.Category = PermissionCategory.Delete; }
            r.Danger = CommandFacts.Say(r.Danger, c);
            r.Plain = r.Danger == null && !Beyond.IsMatch(Regex.Replace(code, @"//[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline));
            return r;
        }

        public static List<string> Pictures(string workspace, DateTime since, int most)
        {
            List<KeyValuePair<DateTime, string>> found = new List<KeyValuePair<DateTime, string>>();
            Collect(workspace, since, found, 0);
            found.Sort(delegate(KeyValuePair<DateTime, string> a, KeyValuePair<DateTime, string> b) { return b.Key.CompareTo(a.Key); });
            List<string> l = new List<string>();
            foreach (KeyValuePair<DateTime, string> kv in found) { if (l.Count >= most) break; l.Add(kv.Value); }
            return l;
        }

        static readonly string[] Shown = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" };

        static void Collect(string dir, DateTime since, List<KeyValuePair<DateTime, string>> found, int depth)
        {
            if (depth > 2 || found.Count > 200) return;
            try
            {
                foreach (string f in Directory.GetFiles(dir))
                {
                    if (Array.IndexOf(Shown, Path.GetExtension(f).ToLowerInvariant()) < 0) continue;
                    DateTime t = File.GetLastWriteTimeUtc(f);
                    if (t >= since) found.Add(new KeyValuePair<DateTime, string>(t, f));
                }
                foreach (string d in Directory.GetDirectories(dir))
                {
                    string n = Path.GetFileName(d);
                    if (n.StartsWith(".") || n == "node_modules" || n == "bin" || n == "obj") continue;
                    Collect(d, since, found, depth + 1);
                }
            }
            catch (Exception) { }
        }
    }

    class RunCodeTool : AgentTool
    {
        public bool Sandboxed;
        static readonly Regex ShowMark = new Regex("\u0001show:([^\r\n]+)\r?\n?");

        public override string Name { get { return "run_code"; } }
        public override string Description { get { return "Run a C# program on the user's PC for anything that needs computing: whether a difference is real or luck (topic stats), solving equations, optimisation, simulations, unit conversion, signal analysis, image and PDF work, text recognition, QR codes and barcodes, file processing. Windows' own C# compiler builds it (C# 5; Mingent translates most newer syntax, but not tuples or pattern matching), with Mingent's library in namespace MinGent.Workspace (Db and Table with SQL; Stats; Chart; Picture; Pdf; Ocr; Solid, Shape2D and Scad; Expr, Solve, Matrix, Optimize, LinearProgram, CurveFit, Calculus, Fft and Units; Codes). Send plain statements, or a whole program with a static Main. It runs in the workspace; print results with Console.WriteLine, and pictures it saves there are shown to you. Before you use a part of the library for the first time, call run_code with only topic to read its reference and examples."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> topic = P("string", "Read the reference for one part of the library");
                topic["enum"] = Json.A(WorkspaceDocs.Topics);
                return Obj("code", P("string", ""), false,
                           "topic", topic, false,
                           "description", P("string", "A few plain words saying what it does, shown to the user when Mingent asks"), false,
                           "about", P("string", "Only when it downloads, installs, deletes, publishes, starts other programs or changes settings: " + ToolContext.AboutHow), false,
                           "timeout_seconds", P("integer", "Default 300, max 1800"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string t = S(a, "topic");
            if (!string.IsNullOrEmpty(t) && string.IsNullOrEmpty(S(a, "code"))) return "Read the " + t + " reference";
            string d = S(a, "description");
            return string.IsNullOrEmpty(d) ? "Run a C# program" : "Run: " + (d.Length > 60 ? d.Substring(0, 60) + "\u2026" : d);
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            ToolOutcome o = Go(ctx, a);
            string topic = S(a, "topic");
            if (string.IsNullOrEmpty(topic) || (S(a, "code") ?? "").Trim().Length == 0 || o.Denied || ctx.Session == null || !ctx.Session.Nudged.Add("topic " + topic)) return o;
            ToolOutcome d = Go(ctx, new Dictionary<string, object> { { "topic", topic } });
            if (!d.Error) o.Text = (o.Text ?? "").TrimEnd() + "\n\n" + d.Text;
            return o;
        }

        ToolOutcome Go(ToolContext ctx, Dictionary<string, object> a)
        {
            string code = S(a, "code"), topic = S(a, "topic");
            if (string.IsNullOrEmpty(code) || code.Trim().Length == 0)
            {
                if (string.IsNullOrEmpty(topic)) return ToolOutcome.Fail("send code to run, or topic to read the library reference (" + string.Join(", ", WorkspaceDocs.Topics) + ")");
                StringBuilder docs = new StringBuilder();
                List<string> read = new List<string>();
                foreach (string one in topic.Split(new[] { ',', ';', ' ', '+', '/', '[', ']', '"' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string doc = one == "and" || read.Contains(one) ? null : WorkspaceDocs.Get(one);
                    if (doc == null) { if (one != "and" && !read.Contains(one)) return ToolOutcome.Fail("unknown topic \"" + one + "\". Topics: " + string.Join(", ", WorkspaceDocs.Topics)); continue; }
                    if (docs.Length > 0) docs.Append("\n\n");
                    docs.Append(doc);
                    read.Add(one);
                }
                return ToolOutcome.Ok(docs.ToString(), "Read the " + string.Join(" and ", read.ToArray()) + " reference");
            }
            if (code.Length > 200000) return ToolOutcome.Fail("the program is too long; split the work into smaller programs");
            string bad = CommandSafety.Invisible(code);
            if (bad != null) return ToolOutcome.Fail("refused: " + bad + ". Use plain characters only.");
            if (ctx.Cfg.WorkspaceIsDefault) { string we = ctx.EnsureWorkspace(); if (we != null) return ToolOutcome.Fail(we); }
            string exe, errors;
            bool script;
            string fail;
            try { fail = CodeBuild.Build(code, out exe, out script, out errors); }
            catch (Exception ex) { return ToolOutcome.Fail("could not compile the program: " + ex.Message); }
            if (fail != null)
            {
                ToolOutcome f = ToolOutcome.Fail(fail + (errors != null ? "\n" + errors : ""));
                f.Summary = "Did not compile";
                return f;
            }
            string source = File.ReadAllText(Path.Combine(Path.GetDirectoryName(exe), "program.cs"));
            CodeRun run = CodeBuild.Risk(code, source);
            Dictionary<string, object> args = new Dictionary<string, object>();
            args["command"] = "\"" + exe + "\"";
            args["shell"] = "cmd";
            args["timeout_seconds"] = (double)Math.Max(5, Math.Min(1800, I(a, "timeout_seconds", 300)));
            string desc = S(a, "description");
            if (!string.IsNullOrEmpty(desc)) args["description"] = desc;
            if (!string.IsNullOrEmpty(S(a, "about"))) args["about"] = S(a, "about");
            RunCommandTool runner = new RunCommandTool();
            runner.Sandboxed = Sandboxed;
            DateTime start = DateTime.UtcNow.AddSeconds(-1);
            Dictionary<string, DateTime> before = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            foreach (string p in CodeBuild.Pictures(ctx.Workspace, start, 200)) before[p] = File.GetLastWriteTimeUtc(p);
            ToolOutcome o = runner.Run(ctx, args, run);
            if (o.Denied || (o.Error && o.Text.StartsWith("Error: Not run")) || o.Text.StartsWith("Not run yet")) return o;
            List<string> shown = new List<string>();
            o.Text = ShowMark.Replace(o.Text ?? "", delegate(Match m) { string p = m.Groups[1].Value.Trim(); if (!shown.Contains(p)) shown.Add(p); return ""; });
            if (o.Detail != null) o.Detail = ShowMark.Replace(o.Detail, "");
            o.Text = o.Text.Replace("(exit code 0)\n", "").Replace("\"" + exe + "\"", "the program");
            if (o.Summary != null && o.Summary.StartsWith("exit code")) o.Summary = o.Summary == "exit code 0" ? "Ran the program" : "Program " + o.Summary;
            foreach (string p in CodeBuild.Pictures(ctx.Workspace, start, 12)) if (shown.Count < 6 && !shown.Contains(p) && !ctx.Changes.AnnouncedSince(p, start) && !(before.ContainsKey(p) && before[p] == File.GetLastWriteTimeUtc(p))) shown.Add(p);
            if (shown.Count > 0)
            {
                foreach (string f in ctx.Changes.CreatedFiles())
                    if (ToolKit.IsImagePath(f) && !shown.Exists(delegate(string p) { return string.Equals(p, f, StringComparison.OrdinalIgnoreCase); }) && code.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0 && File.Exists(f) && File.GetLastWriteTimeUtc(f) < start)
                        ctx.Changes.Used(f);
                List<string> names = new List<string>();
                foreach (string p in shown) names.Add(p.StartsWith(ctx.Workspace, StringComparison.OrdinalIgnoreCase) ? p.Substring(ctx.Workspace.Length).TrimStart('\\', '/') : p);
                if (ctx.Cfg.Vision)
                {
                    o.Images = new List<ImageData>();
                    foreach (string p in shown)
                    {
                        if (o.Images.Count >= 4) break;
                        string err;
                        ImageData img = ToolKit.LoadImage(p, out err);
                        if (img != null) o.Images.Add(img);
                    }
                    o.Text += "\nPictures the program saved (shown below): " + string.Join(", ", names.ToArray()) + (shown.Count > o.Images.Count ? " (the first " + o.Images.Count + " are shown)" : "");
                }
                else o.Text += "\nPictures the program saved: " + string.Join(", ", names.ToArray()) + " (the current model can't see pictures).";
                for (int i = 0, k = 0; i < shown.Count && k < 4; i++)
                {
                    string check = GraphFile.Check(shown[i]);
                    if (check == null) continue;
                    o.Text += "\n" + names[i] + ": " + check.TrimEnd();
                    k++;
                }
            }
            if (script && Regex.IsMatch(o.Text, @"Unhandled exception: .*\n\s+at line \d+")) o.Text += "\nLine numbers count from the first line of the code you sent.";
            return o;
        }
    }

    static class WorkspaceDocs
    {
        public static readonly string[] Topics = { "basics", "data", "stats", "charts", "images", "pdf", "ocr", "3d", "math", "codes" };

        public static string Get(string topic)
        {
            switch ((topic ?? "").Trim().ToLowerInvariant())
            {
                case "basics": return Basics;
                case "data": return Data;
                case "stats": return StatsDoc;
                case "charts": return Charts;
                case "images": return Images;
                case "pdf": return PdfDoc;
                case "ocr": return OcrDoc;
                case "3d": return ThreeD;
                case "math": return MathDoc;
                case "codes": return CodesDoc;
            }
            return null;
        }

        const string Basics = @"run_code basics
- Send plain statements (Mingent wraps them in a Main), or a whole program with a static Main. Usings for System, System.Collections.Generic, System.IO, System.Linq, System.Text, System.Text.RegularExpressions, System.Globalization and MinGent.Workspace are added for you. Also referenced: System.Drawing, System.Xml(.Linq), System.Numerics, System.Net.Http, System.IO.Compression.
- It runs in the workspace folder, so relative paths are files there. Print results with Console.WriteLine; output up to about 16,000 characters comes back. Files.Show(""chart.png"") shows a picture to you; new pictures in the workspace are shown anyway.
- The compiler is C# 5: no $""..."" strings (use string.Format or +), no ?. or ??=, no nameof, no => bodies on methods or properties, no out var, no tuples, no local functions, no pattern matching. var, lambdas, LINQ, generics and anonymous types all work.
- Each run is a fresh program: keep data in files (CSV, JSON, a SQLite file with Db.Open(""data.db"")) to carry it to the next run.
- Numbers print with the invariant culture (a dot for decimals).
Example:
var t = Table.Load(""sales.csv"");
Console.WriteLine(t.Count + "" rows, columns: "" + string.Join("", "", t.Columns));
double[] units = t.Numbers(""Units"");
Console.WriteLine(""mean "" + Stats.Mean(units).ToString(""0.00""));";

        const string Data = @"Data: Table and Db (SQLite built into Windows)
Table: Table.Load(path[, sheet]) reads CSV, TSV, TXT, JSON (a list of records or JSON lines) and Excel (.xlsx/.xlsm; first sheet with data unless you name one). Delimiter, encoding, decimal commas (1,5), thousands separators, currency signs, percentages (12% -> 0.12) and dates (1.2.2026 -> 2026-02-01) are handled; codes with leading zeros stay text.
  t.Columns (string[]), t.Rows (List<object[]>; values are long, double, string or null), t.Count, t[row, ""col""], t.Numbers(""col"") -> double[] (NaN where empty), t.Texts(""col""), t.Add(values...), new Table(""a"", ""b"").
  t.Print() / t.Print(maxRows) prints a Markdown table; t.ToMarkdown(n); t.SaveCsv(path); t.SaveXlsx(path); Table.SaveXlsx(path, t1, t2) (one sheet each, named by t.Name).
Db: using (Db db = Db.Open()) { ... } is an in-memory database; Db.Open(""data.db"") keeps a file.
  db.Import(path) loads a file as a table named after the file (lowercase, _ for other characters; an Excel file with several sheets gives name_sheet tables) and returns the table names. db.Import(path, ""name"") or db.Import(path, ""name"", ""Sheet1""); db.Import(table, ""name"").
  db.Query(sql, args...) -> Table (? placeholders), db.Exec(sql) for statements (several separated by ;), db.Scalar(sql), db.Tables(), db.Describe() (tables, row counts, column types).
  Db.Run(sql, files...) imports the files into a fresh database and returns the result.
SQL is SQLite: JSON functions, window functions (sum(x) over (partition by ... order by ...)), common table expressions, strftime for dates (dates are text 'yyyy-mm-dd').
Mingent adds: sqrt, power/pow, exp, ln, log (base 10; log(b, x)), log2, floor, ceil, trunc, sign, mod, pi, sin, cos, tan, asin, acos, atan, atan2, degrees, radians, and the aggregates median, percentile(x, p 0-100), stdev, stdev_pop, variance, var_pop, mode, corr(x, y), covar(x, y), slope(y, x), intercept(y, x), r2(y, x).
Example:
using (Db db = Db.Open())
{
    db.Import(""orders.xlsx"", ""orders"");
    Console.Write(db.Describe());
    Table m = db.Query(""select strftime('%Y-%m', date) as month, sum(qty * price) as revenue from orders group by month order by month"");
    m.Print();
    m.SaveXlsx(""revenue-by-month.xlsx"");
}";

        const string StatsDoc = @"Stats (all skip NaN)
Stats.Count, Sum, Mean, Min, Max, Median, Percentile(x, p 0-100), Variance, VariancePop, StdDev, StdDevPop, Mode, Covariance(x, y), Correlation(x, y) (Pearson), Spearman(x, y), Ranks(x).
Stats.Linear(x, y) and Stats.Poly(x, y, degree) -> Fit: f.Slope, f.Intercept, f.Coefficients (c0 + c1 x + c2 x^2 ...), f.R2, f.Points, f.Predict(x), f.ToString().
Stats.MovingAverage(x, window), Stats.Change(x) (relative change from the previous value), Stats.Histogram(x, bins) -> Table(from, to, count), Stats.Describe(table) -> Table of count, mean, std, min, p25, median, p75, max for every number column.
Stats.Solve(double[,] a, double[] b) solves a linear system.
Real or chance? Each gives an Outcome: .P, .Difference, .Low, .High, .Real, and ToString() says it in words:
  Stats.Compare(""Old"", a, ""New"", b) two groups (Welch and rank test), Stats.Groups(names, listOfArrays) three or more, Stats.Paired(before, after) the same cases twice,
  Stats.Shares(""A"", hitsA, totalA, ""B"", hitsB, totalB) two percentages (A/B test), Stats.Needed(shareNow, shareThen) how many cases that takes, Stats.Counts(double[,]) a table of counts,
  Stats.Related(x, y) a connection, Stats.Trend(values) a rise or fall, Stats.Interval(x) the 95 % range of the average.
Stats.Forecast(values, steps[, season]) -> Forecast: .Values, .Low, .High (95 %), .Likely, .Likeliest (80 %), .Error (how far off it was on the past); it picks the method that did best on the past. season: 12 for months, 4 for quarters, 7 for days.
Stats.Regress(y, names, x1, x2, ...) -> Table(influence, effect, from, to, p); Stats.Outliers(table, ""column"") -> the rows far off.
Example:
var t = Table.Load(""measurements.csv"");
Fit f = Stats.Linear(t.Numbers(""temp""), t.Numbers(""sales""));
Console.WriteLine(f);
Console.WriteLine(""at 25 degrees: "" + f.Predict(25).ToString(""0.0""));
Stats.Describe(t).Print();";

        const string Charts = @"The chart tool draws charts from files and numbers without any code. This is for charts that come out of a program: many at once, or numbers only the program knows.
Chart -> .png, .svg or .jpg
var c = new Chart(""bar"", ""The finding, as a sentence"");  types: bar (lies or stands, as it fits), column, row, stacked, share, line, area, scatter, histogram, box, dots, slope, heat, waterfall, pie, donut
c.Labels = string[] (names, or dates like 2026-03)
c.Add(""Series name"", double[] values)   one call per series
c.Add(""Series name"", double[] x, double[] y)   numeric x for scatter, line or area
c.Subtitle (what is counted, where, when), c.Unit (""€"", ""%"", ""kWh""), c.Source, c.XLabel, c.YLabel, c.XUnit, c.Format (""0.0"", ""#,0"", ""%"" for 0-1 fractions)
c.Highlight = new[] { ""December"" } (one thing in colour, the rest grey), c.Sort = ""down"", c.Split = true (a small chart per series), c.OwnScales, c.Log, c.ShowValues, c.Bins, c.Decimals, c.Lowest, c.Highest, c.Language
c.Note(""2026-03"", ""New shop opened""), c.Rule(20000, ""Goal""), c.Rule(""2026-03"", ""New price""), c.Band(""2025-12"", ""2026-02"", ""Winter""), c.Trend(1) (a fitted line; 2 for a curve)
c.Series[i].Color = ""#D93025"" only when a colour means something; c.Series[i].Points (names of scatter points), c.Series[i].Sizes
c.Accent, c.Background, c.Font, c.Dark to match a design
c.Save(""chart.png"") takes the height it needs; c.Save(""chart.png"", width, height) for a fixed size. Mingent shows you every saved chart with a check of it.
Chart.From(table, ""bar"", ""labelColumn"", ""valueColumn1"", ""valueColumn2"") builds one from a Table (number columns if you name none).
histogram: c.Add(""Height"", values) with raw values; box: one series per group of raw values; pie/donut: one series, Labels for the parts.
Example:
foreach (string shop in shops)
{
    Table t = db.Query(""select month, revenue from m where shop = ? order by month"", shop);
    var c = Chart.From(t, ""line"", ""month"", ""revenue"");
    c.Title = shop + "": "" + (Stats.Change(t.Numbers(""revenue"")).Last() > 0 ? ""still growing"" : ""down in the last month"");
    c.Unit = ""€"";
    c.Save(shop + "".png"");
}";

        const string Images = @"For single pictures the image tool does all of this and more (light, cut-outs, icons, WebP, a size limit) and shows the result. This is for what it can't do, or for drawing and counting.
Picture (reads PNG, JPEG, GIF, BMP, TIFF, ICO, and through Windows also WebP, HEIC, AVIF, JPEG XL and camera RAW)
using (Picture p = Picture.Load(""photo.heic"")) { ... }   Picture.New(w, h, ""#ffffff""), p.Clone(), p.Width, p.Height, p.Info()
Each change returns the picture, so they chain:
  Resize(w, h) exact, Fit(maxW, maxH) keeps the shape, Cover(w, h) fills and crops the middle, Scale(f), Crop(x, y, w, h), Trim() cuts a plain border
  Rotate(deg), FlipHorizontal(), FlipVertical(), Adjust(brightness, contrast, saturation) each -100..100, Grayscale(), Opacity(0..1)
  Pad(px, color), Canvas(w, h, color) centres it, Background(color) fills transparency, Transparent(color, tolerance), RoundCorners(radius)
  Text(text, x, y, size, color[, font, bold]), Measure(text, size, font, bold) -> Size, Rect(x, y, w, h, color, fill[, line, radius]), Ellipse(...), Line(x1, y1, x2, y2, color, width)
  Paste(other, x, y[, opacity]), Pixel(x, y)
Colors: ""#rrggbb"", ""#aarrggbb"", ""rgb(r,g,b)"", names like ""white"", ""transparent"".
Save(path[, jpegQuality]) picks the format from the extension: .png .jpg .bmp .gif .tif .ico (icon with sizes 16-256), and through Windows .heic .jxl .jxr. SaveIcon(path, 16, 32, 48, 256) for chosen icon sizes. WebP can only be read here.
p.Bitmap is the System.Drawing.Bitmap for anything else.
Example:
foreach (string f in Directory.GetFiles(""photos"", ""*.heic""))
    using (Picture p = Picture.Load(f))
        p.Fit(1600, 1600).Save(Path.ChangeExtension(f, "".jpg""), 88);";

        const string PdfDoc = @"Pdf (pages count from 1; page lists like ""1-3,5"", ""8-"", ""last"", ""odd"", ""even"", ""5-1"" reversed)
Pdf.Pages(path), Pdf.Text(path) (text of every page)
Pdf.Merge(output, ""a.pdf"", ""b.pdf:2-4"", ...) -> page count; Pdf.Pick(path, output, ""3,1,2"") picks and reorders; Pdf.Delete(path, output, ""2,4"")
Pdf.Split(path, folder[, pagesEach]) -> list of files; Pdf.Rotate(path, output, 90, ""odd"")
Pdf.Fields(path) -> List<PdfField> (Name, Type, Value, Options, Page); Pdf.Fill(path, output, new Dictionary<string, string> { { ""name"", ""Ann"" }, { ""agree"", ""yes"" } }) fills a form (checkboxes take yes/no or the option name, radio groups and lists take one of Options)
Pdf.Stamp(path, output, text, pages, x, y, size, color) puts text on pages (points from the left and bottom edge; negative x or y count from the right or top edge)
Pdf.Watermark(path, output, text, pages, opacity) writes big diagonal text
Pdf.Render(path, pages, folder, widthPx) -> PNG files of the pages (shown to you); Pdf.ReadScanned(path, pages, language) reads scanned pages with Windows text recognition
Password-protected PDFs can't be changed. A PDF that opens without a password but has edit restrictions is saved without them.
Example:
foreach (PdfField f in Pdf.Fields(""application.pdf"")) Console.WriteLine(f);";

        const string ThreeD = @"3D models and 2D shapes (units mm). For one model, the model_3d tool with OpenSCAD code is simpler; use these from programs to generate many parts or compute with them.
Scad.Run(code[, folder]) -> ScadResult: Solid (3D), Shape (2D), Echo, Warnings. Scad.Model(code) -> Solid.
Solid: Solid.Cube(x, y, z[, center]), Solid.Sphere(r[, segments]), Solid.Cylinder(h, r[, center, segments]), Solid.Cylinder(h, r1, r2, center, segments), Solid.Polyhedron(points, faces), Solid.Load(""part.stl"") (.stl or .3mf)
  a.Union(b), a.Difference(b), a.Intersection(b), Solid.Union(parts...), Solid.Difference(a, cuts...), Solid.Hull(parts...), a.Minkowski(b)
  Translate(x, y, z), Rotate(x, y, z) in degrees, Rotate(deg, axis), Scale(x, y, z), Mirror(x, y, z), Color(""#3b82f6"")
  s.Bounds (Min, Max, Size as Vec3), s.Volume, s.ToMesh(), s.Save(""part.stl"") or .3mf
Shape2D: Shape2D.Square(w, h[, center]), Shape2D.Circle(r[, segments]), Shape2D.Polygon(points of Vec2), Shape2D.Text(text, size, ""Arial:style=Bold"")
  Union, Difference, Intersection, Offset(r), OffsetDelta(d), Hull(), Translate(x, y), Rotate(deg), Scale(x, y), Area, Min, Max
  Extrude(height[, center, twist, slices, scaleX, scaleY]) -> Solid, Revolve(angle) -> Solid, Shape2D.Project(solid, cut), Save(""cut.svg"") or .dxf
Mesh: Mesh.Load(path), m.Bounds, m.Volume, m.Area, m.Parts, m.IsWatertight(out open, out bad), m.Save(path)
ModelCheck.Of(mesh[, reference, thinWall]) -> c.Report (the text model_3d prints), c.Thin, c.MinWall, c.Clearance, c.OverlapVolume
Render3D.Views(mesh[, reference, c.Thin]) -> Bitmap with a 3D view plus front, right and top; Render3D.View(mesh, ""front""); Render3D.Section(mesh, 'y', 40, reference, out info). Save with .Save(""views.png""); saved pictures are shown to you.
Example: a row of name tags
string[] names = { ""Ann"", ""Ben"", ""Cleo"" };
for (int i = 0; i < names.Length; i++)
{
    Solid plate = Shape2D.Square(60, 20).Offset(3).Extrude(2);
    Solid text = Shape2D.Text(names[i], 9, ""Arial:style=Bold"", ""center"", ""center"").Translate(30, 10).Extrude(1.2).Translate(0, 0, 2);
    plate.Union(text).Save(""tag-"" + names[i] + "".stl"");
}";

        const string MathDoc = @"Math (numbers are double; System.Numerics.Complex for complex values)
Equations from text: Expr.Solve(""x^2 - 5x + 6 = 0"") -> List<double> real solutions (polynomials exactly, others by searching -10..10 then wider; Expr.Solve(eq, ""x"", from, to) for a range). Expr.Parse(""sin(x)*x"").Derivative(""x"") -> Expr; e.Eval(""x"", 2); e.Function(""x"") -> Func<double, double>; e.PolynomialRoots(""x"") -> Complex[].
Solve.Root(f, a, b) (Brent, f(a) and f(b) differ in sign), Solve.Root(f, guess), Solve.Roots(f, a, b) -> all roots in a range, Solve.System(v => new[] { ... }, guess) -> double[] (nonlinear systems), Solve.Polynomial(1, -6, 11, -6) -> Complex[] (coefficients from the highest power), Solve.Linear(double[,] A, double[] b).
Matrix: new Matrix(double[,]), Matrix.FromRows(new[] {1.0, 2}, ...), Matrix.Identity(n); m[i, j]; + - * (also by double[] and numbers); Transpose(), Inverse(), Determinant, Trace, Rank, Solve(b), LeastSquares(b), PseudoInverse(), Eigen() -> Values (Complex[], largest first) and Vectors (symmetric matrices), Decompose() -> SVD with U, S, V; ToString() prints it.
Optimize.Minimize(x => f(x), a, b) (one variable), Optimize.Minimize(v => f(v), start[, lower, upper]) (Nelder-Mead with restarts), Optimize.Maximize(...) -> OptimumResult (X, Value, Converged).
LinearProgram: new LinearProgram(n).Maximize(c...) or .Minimize(c...), .Constraint(new double[] {...}, ""<="" / "">="" / ""="", value), .Integer(i...) or .AllInteger(), .Bound(i, max), .Solve() -> OptimumResult (Value NaN and Status ""infeasible ..."" or ""unbounded ..."" when there's no answer). Variables are >= 0.
CurveFit.Fit((p, x) => p[0] * Math.Exp(-p[1] * x) + p[2], xs, ys, 1, 1, 0) -> Parameters, Errors (standard errors), R2, Rmse, Predict(x). Straight lines and polynomials: Stats.Linear / Stats.Poly.
Calculus.Integrate(f, a, b) (adaptive Gauss-Kronrod; infinite limits allowed), Calculus.Derivative(f, x[, 2]), Calculus.Ode((t, y) => new[] { y[1], -y[0] }, t0, y0, t1, points) -> Table with t, y0, y1...
Fft.Forward(double[] or Complex[]), Fft.Inverse(Complex[]) (any length), Fft.Analyze(samples, sampleRate) -> Spectrum: Frequencies, Magnitudes (amplitude of each sine), Phases, Peak, Peaks(n), ToTable().
Units.Convert(100, ""km/h"", ""mph""), Units.Parse(""5 ft 3 in"", ""cm""), Units.ToSi(v, unit), Units.Dimension(unit), Units.Compatible(a, b). SI prefixes work (kWh, mAh, uF, MPa, GiB); C and F are Celsius and Fahrenheit (coulomb, farad, uF and mC for electricity); write compounds as N*m, kg*m/s^2, W/m^2/K.
Example:
var lp = new LinearProgram(2).Maximize(30, 50).Constraint(new double[] { 1, 2 }, ""<="", 40).Constraint(new double[] { 3, 2 }, ""<="", 60).AllInteger().Solve();
Console.WriteLine(lp + "" "" + lp.Status);
foreach (double x in Expr.Solve(""x^3 - 2x - 5 = 0"")) Console.WriteLine(x);";

        const string CodesDoc = @"QR codes and barcodes (made and read on this PC)
Make: QrCode q = Codes.Qr(text[, 'L'|'M'|'Q'|'H']) (the smallest version that fits; higher error correction when it fits for free); q.Save(""qr.png""[, scale, border, dark, light]) or .svg; q.ToBitmap(scale); q.Version, q.Size, q.Level.
Text helpers: Codes.WiFi(ssid, password[, ""WPA""|""WEP""]) (phones join the network), Codes.Contact(name, phone, email, org, url) (vCard). A plain https:// address opens in the phone's browser.
Barcodes: Codes.SaveBarcode(text, ""label.png"", ""code128"" or ""ean13""[, moduleWidth, height]); Codes.Barcode(...) -> Bitmap; Codes.EanCheck(""12 digits"") -> check digit. Code 128 holds ASCII text; EAN-13 takes 12 digits (the check digit is added) or 13.
Read: Codes.Read(""photo.jpg"") -> List<FoundCode> (Kind QR, EAN-13 or Code 128, Text, Info) for QR codes (rotated, tilted, damaged up to the error correction level, mirrored) and EAN-13 / Code 128 barcodes. Crop to the code if a busy photo finds nothing.
Example:
Codes.Qr(Codes.WiFi(""Home"", ""correct horse"")).Save(""wifi-qr.png"", 12);
foreach (FoundCode c in Codes.Read(""wifi-qr.png"")) Console.WriteLine(c);";

        const string OcrDoc = @"Ocr (Windows text recognition, on this PC, no internet)
Ocr.Read(imagePath[, language]) -> the text row by row; Ocr.Text(lines) does the same for a list of lines; Ocr.Lines(imagePath, language) -> List<OcrLine> with Text, X, Y, Width, Height in pixels; Ocr.Lines(picture, language); Ocr.Languages() lists installed languages (more are added in Windows Settings > Time & language > Language & region).
For PDFs: Pdf.ReadScanned(path, pages, language).
It reads printed text well; handwriting and very small text poorly. Models that can see pictures can also just look at the image.";
    }
}
