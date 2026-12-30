using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Mingent")]
[assembly: AssemblyDescription("Mingent - an AI agent for Windows with its own notepad and browser")]
[assembly: AssemblyProduct("Mingent")]
[assembly: AssemblyCopyright("Built locally from source")]
[assembly: AssemblyVersion("2.2.0.0")]
[assembly: AssemblyFileVersion("2.2.0.0")]
[assembly: AssemblyInformationalVersion("2.2.0")]

namespace MinGent
{
    static class Program
    {
        public const string AppName = "Mingent";
        public static string IpcTitle = "MinGent.IPC.Window.v1";
        public static string AppDir, DataDir, SessionDir;
        public static bool Elevated, Primary = true;
        public static volatile bool Erased, KeepErrorLog;
        public static MainForm MainWindow;
        static System.Globalization.CultureInfo regional;

        public static System.Globalization.CultureInfo Regional
        {
            get { return regional ?? System.Globalization.CultureInfo.CurrentCulture; }
        }

        public static void OneCulture()
        {
            if (regional == null) regional = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        }

        [STAThread]
        static void Main(string[] args)
        {
            OneCulture();
            Native.SafeDllSearch();
            if (args.Length == 2 && args[0] == Eraser.FinishArg)
            {
                Eraser.Finish(args[1]);
                return;
            }
            if (args.Length >= 1 && args[0] == Updater.FinishArg)
            {
                Updater.Finish(args);
                return;
            }
            if ((args.Length == 2 || args.Length == 3) && args[0] == Updater.CheckArg)
            {
                Environment.Exit(Updater.CheckOwnRelease(args[1], args.Length == 3 ? args[2] : null));
                return;
            }
            Native.TryDpiAware();
            AppDir = Updater.AppDir;
            DataDir = Path.Combine(AppDir, "Data");
            string unusable = FolderProblem(AppDir, DataDir);
            if (unusable != null)
            {
                MessageBox.Show(unusable, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Elevated = RunsElevated();
            SessionDir = Elevated ? Path.Combine(DataDir, "admin") : DataDir;
            IpcTitle += "." + FolderTag(AppDir) + (Elevated ? ".admin" : "");

            bool primary = true;
            Mutex mutex = null;
            try
            {
                mutex = new Mutex(false, InstanceMutexName(AppDir, Elevated));
                primary = Owns(mutex, 0);
            }
            catch { primary = false; }

            if (!primary)
            {
                if (Native.SendToRunningInstance(args)) return;
                primary = mutex != null && Owns(mutex, 5000);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { ReportError(e.Exception); };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                LogError(e.ExceptionObject as Exception);
                try
                {
                    MainForm w = MainWindow;
                    if (w != null && w.IsHandleCreated && !w.IsDisposed)
                    {
                        if (w.InvokeRequired)
                        {
                            IAsyncResult ar = w.BeginInvoke(new Action(delegate { try { w.EmergencySave(); } catch { } }));
                            ar.AsyncWaitHandle.WaitOne(3000);
                        }
                        else w.EmergencySave();
                    }
                }
                catch { }
            };

            if (primary)
            {
                try { BrowserData.FinishPendingWipe(); } catch { }
                try { BrowserData.FinishTemporary(); } catch { }
                try { Shell.SweepScripts(); } catch { }
                ThreadPool.QueueUserWorkItem(delegate { try { Shell.SweepOld(); } catch (Exception) { } });
                FixNameCase(AppDir);
            }
            UI.Init();
            Compositor.Warm();
            Primary = primary;
            MainWindow = new MainForm(args, primary);
            Application.Run(MainWindow);
            GC.KeepAlive(mutex);
            Thread guard = new Thread(delegate ()
            {
                Thread.Sleep(5000);
                try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
            });
            guard.IsBackground = true;
            guard.Start();
        }

        static void FixNameCase(string dir)
        {
            foreach (string want in new[] { "Mingent.exe", "Build-Mingent.bat", @"src\Mingent.ico", @"src\Mingent.manifest" })
            {
                try
                {
                    string path = Path.Combine(dir, want), folder = Path.GetDirectoryName(path), name = Path.GetFileName(path);
                    if (!Directory.Exists(folder)) continue;
                    foreach (string f in Directory.GetFiles(folder, name))
                    {
                        string have = Path.GetFileName(f);
                        if (have != name && string.Equals(have, name, StringComparison.OrdinalIgnoreCase)) File.Move(f, path);
                    }
                }
                catch { }
            }
        }

        public static bool RunsElevated()
        {
            try
            {
                using (System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent())
                    return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        public static string FilesDir { get { return AppDir == null ? null : Path.Combine(AppDir, "Files"); } }

        public static string TempDir { get { return DataDir == null ? null : Path.Combine(DataDir, "Temp"); } }

        public static string ScratchDir { get { return TempDir ?? Path.Combine(Path.GetTempPath(), "MinGent"); } }

        public static string InstanceMutexName(string appDir, bool elevated)
        {
            return "Local\\MinGent.SingleInstance." + Environment.UserName + "." + FolderTag(appDir) + (elevated ? ".admin" : "");
        }

        public static string FolderTag(string dir)
        {
            string key;
            try { key = Path.GetFullPath(dir ?? "").TrimEnd('\\', '/').ToUpperInvariant(); }
            catch { key = (dir ?? "").TrimEnd('\\', '/').ToUpperInvariant(); }
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 6; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string FolderProblem(string appDir, string dataDir)
        {
            string why = null;
            try { why = Sandbox.Personal(appDir); } catch { why = null; }
            if (why != null) return "Mingent keeps your chats, settings and work files in the folder it runs from, and it runs from " + appDir + " (" + why + "). Put Mingent in a folder of its own, for example a Mingent folder in Documents, and start it from there.";
            try
            {
                Directory.CreateDirectory(dataDir);
                string probe = Path.Combine(dataDir, "write-check-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return null;
            }
            catch (Exception ex) { why = ex.Message; }
            string text = "Mingent can't write to its folder:\n" + appDir + "\n\nIt keeps your chats, settings and work files in this folder, next to Mingent.exe, so it needs a folder it is allowed to change. Move the Mingent folder into your own user folder, for example Documents, and start it from there.";
            if (ControlledFolderAccess())
                text += "\n\nControlled folder access in Windows Security is on and may be blocking it. Allow Mingent.exe there (Windows Security > Virus & threat protection > Ransomware protection > Allow an app through Controlled folder access), or move the folder outside your protected folders.";
            return text + "\n\n(" + why + ")";
        }

        static bool ControlledFolderAccess()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\Windows Defender\\Windows Defender Exploit Guard\\Controlled Folder Access"))
                {
                    object v = k == null ? null : k.GetValue("EnableControlledFolderAccess");
                    return v is int && (int)v == 1;
                }
            }
            catch { return false; }
        }

        public static bool Inside(string path, string dir)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(dir)) return false;
            try
            {
                string p = Path.GetFullPath(path).TrimEnd('\\', '/'), d = Path.GetFullPath(dir).TrimEnd('\\', '/');
                return string.Equals(p, d, StringComparison.OrdinalIgnoreCase) || p.StartsWith(d + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        public static string ToStored(string path)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(AppDir) || !Path.IsPathRooted(path) || !Inside(path, AppDir)) return path;
            try
            {
                string p = Path.GetFullPath(path).TrimEnd('\\', '/'), d = Path.GetFullPath(AppDir).TrimEnd('\\', '/');
                return p.Length <= d.Length ? "." : p.Substring(d.Length + 1);
            }
            catch { return path; }
        }

        public static string FromStored(string stored)
        {
            if (string.IsNullOrEmpty(stored) || string.IsNullOrEmpty(AppDir) || Path.IsPathRooted(stored)) return stored;
            try
            {
                string full = Path.GetFullPath(Path.Combine(AppDir, stored));
                return Inside(full, AppDir) ? full.TrimEnd('\\', '/') : stored;
            }
            catch { return stored; }
        }

        static bool Owns(Mutex m, int wait)
        {
            try { return m.WaitOne(wait); }
            catch (AbandonedMutexException) { return true; }
            catch { return false; }
        }

        static string ErrorLog { get { return Path.Combine(DataDir, "error.log"); } }

        internal static void LogError(Exception ex)
        {
            if (ex == null || !KeepErrorLog || Erased) return;
            try
            {
                Directory.CreateDirectory(DataDir);
                FileInfo fi = new FileInfo(ErrorLog);
                if (fi.Exists && fi.Length > 4L * 1024 * 1024) SecureFile.Erase(ErrorLog);
                File.AppendAllText(ErrorLog,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + "  " + ex + "\r\n\r\n");
            }
            catch { }
        }

        public static string Told(Exception ex)
        {
            string at = null;
            try
            {
                foreach (System.Diagnostics.StackFrame s in new System.Diagnostics.StackTrace(ex, false).GetFrames() ?? new System.Diagnostics.StackFrame[0])
                {
                    System.Reflection.MethodBase m = s.GetMethod();
                    if (m == null || m.DeclaringType == null || !(m.DeclaringType.FullName ?? "").StartsWith("MinGent.", StringComparison.Ordinal)) continue;
                    at = m.DeclaringType.Name + "." + m.Name.Replace("get_", "").Replace("set_", "");
                    break;
                }
            }
            catch (Exception) { }
            return ex.Message + (at == null ? "" : " (" + at + ")");
        }

        static void Tell(string text)
        {
            MainForm w = MainWindow;
            try
            {
                if (w != null && w.IsHandleCreated && !w.IsDisposed && !w.InvokeRequired && w.Look != null) { Alert.Show(w, w.Look, text, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            }
            catch (Exception) { }
            MessageBox.Show(text, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        static int reporting;
        static DateTime lastReport = DateTime.MinValue, lastSave = DateTime.MinValue;
        static string lastMessage;
        static int repeats;

        static void ReportError(Exception ex)
        {
            if (repeats < 200) LogError(ex);
            repeats++;
            if ((DateTime.UtcNow - lastSave).TotalSeconds > 5)
            {
                lastSave = DateTime.UtcNow;
                try { if (MainWindow != null) MainWindow.EmergencySave(); } catch { }
            }
            if (Interlocked.Exchange(ref reporting, 1) == 1) return;
            try
            {
                string msg = Told(ex);
                if (msg == lastMessage && (DateTime.UtcNow - lastReport).TotalSeconds < 60) return;
                lastMessage = msg;
                Tell("Something went wrong, but your chats and notes are safe.\n\n" + msg +
                    (KeepErrorLog ? "\n\nDetails were written to:\n" + ErrorLog : "\n\nTo keep the details for a bug report, turn on the error log in Settings > Privacy."));
                lastReport = DateTime.UtcNow;
            }
            finally { Interlocked.Exchange(ref reporting, 0); }
        }
    }

    static class Crash
    {
        public static string Told(string what, Exception ex)
        {
            Program.LogError(ex);
            return " crashed: " + ex.Message + Place(ex) + " This is a fault in Mingent, not in the call. Try it in smaller steps or another way.";
        }

        public static bool Fault(Exception ex) { return ex is NullReferenceException || ex is IndexOutOfRangeException || ex is InvalidCastException || ex is ArgumentException || ex is System.Collections.Generic.KeyNotFoundException || ex is DivideByZeroException || ex is OverflowException; }

        public static string Place(Exception ex)
        {
            string at = "";
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(ex.StackTrace ?? "", @"MinGent\.(?:Workspace\.)?([\w<>/+`.]+)\s*\("))
            {
                string name = System.Text.RegularExpressions.Regex.Replace(m.Groups[1].Value, @"<>c__\w+[.+/]|<(\w+)>\w+", "$1");
                if (at.IndexOf(name, StringComparison.Ordinal) >= 0) continue;
                at += (at.Length > 0 ? ", from " : "") + name;
                if (at.Split(',').Length == 3) break;
            }
            return at.Length > 0 ? " (in " + at + ")" : "";
        }
    }

    static class UI
    {
        public static float Scale = 1f, Grow = 1f;
        public static Font Font;

        public static void Give(System.Windows.Forms.Control c, Font f)
        {
            if (ReferenceEquals(c.Font, f)) return;
            c.Font = null;
            c.Font = f;
        }

        public static void Init()
        {
            try { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Scale = Math.Max(1f, g.DpiX / 96f); }
            catch { Scale = 1f; }
            try
            {
                using (Font m = SystemFonts.MessageBoxFont)
                {
                    float size = m.SizeInPoints * 7f / 6f;
                    if (m.Name == "Segoe UI") try { using (Font v = new Font("Segoe UI Variable Text", size)) if (v.Name == "Segoe UI Variable Text") Font = new Font(v.Name, size); } catch { }
                    if (Font == null) Font = new Font(m.FontFamily, size);
                }
            }
            catch { Font = null; }
            if (Font == null) Font = new Font("Segoe UI", 10.5f);
        }

        public static int S(int v) { return (int)Math.Round(v * Scale); }
    }

    static class Native
    {
        public const int WM_COPYDATA = 0x004A;
        public const int WM_SETTINGCHANGE = 0x001A;
        public const int WM_SYSCOLORCHANGE = 0x0015;
        public const int WM_THEMECHANGED = 0x031A;
        public const int WM_DWMCOLORIZATIONCOLORCHANGED = 0x0320;
        public const int WM_NCACTIVATE = 0x0086;
        public const int WM_MOUSEHWHEEL = 0x020E;
        public const int WM_IME_STARTCOMPOSITION = 0x010D;
        public const int WM_IME_COMPOSITION = 0x010F;
        public const int IpcMagic = 0x4A504144;

        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint state);
        public static void StayUp(bool on) { SetThreadExecutionState(on ? 0x80000001u : 0x80000000u); }

        [StructLayout(LayoutKind.Sequential)]
        public struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        public struct COMPOSITIONFORM { public int dwStyle; public POINT ptCurrentPos; public RECT rcArea; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string cls, string title);
        [DllImport("user32.dll")]
        static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, ref COPYDATASTRUCT lParam, int flags, int timeout, out IntPtr result);
        [DllImport("user32.dll")]
        static extern int GetWindowThreadProcessId(IntPtr hWnd, out int pid);
        [DllImport("user32.dll")]
        static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public static void ReplaceSelection(System.Windows.Forms.TextBoxBase box, string text) { SendMessage(box.Handle, 0x00C2, (IntPtr)1, text); }

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref RECT lParam);
        [DllImport("user32.dll")]
        static extern bool GetUpdateRect(IntPtr hWnd, ref RECT rect, bool erase);

        [StructLayout(LayoutKind.Sequential)]
        struct PAINTSTRUCT
        {
            public IntPtr Dc;
            public int Erase;
            public RECT Paint;
            public int Restore, IncUpdate;
            public long R1, R2, R3, R4;
        }

        [DllImport("user32.dll")]
        static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT ps);
        [DllImport("user32.dll")]
        static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT ps);

        public static bool PaintAtOnce(System.Windows.Forms.TextBoxBase box, Action<IntPtr> body, Action<Graphics> over)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT || !box.IsHandleCreated) return false;
            PAINTSTRUCT ps;
            IntPtr dc = BeginPaint(box.Handle, out ps);
            if (dc == IntPtr.Zero) return false;
            try
            {
                Rectangle all = box.ClientRectangle;
                if (all.Width < 1 || all.Height < 1) return true;
                using (BufferedGraphics b = BufferedGraphicsManager.Current.Allocate(dc, all))
                {
                    b.Graphics.Clear(box.BackColor);
                    IntPtr to = b.Graphics.GetHdc();
                    try { body(to); }
                    finally { b.Graphics.ReleaseHdc(to); }
                    if (over != null) over(b.Graphics);
                    b.Render();
                }
            }
            finally { EndPaint(box.Handle, ref ps); }
            return true;
        }
        [DllImport("user32.dll")]
        static extern bool HideCaret(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern bool ShowCaret(IntPtr hWnd);
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);
        [DllImport("user32.dll")]
        static extern bool SystemParametersInfo(int action, int param, ref int value, int winIni);

        public static bool WindowsMoves
        {
            get
            {
                int on = 1;
                return !SystemParametersInfo(0x1042, 0, ref on, 0) || on != 0;
            }
        }
        [DllImport("shell32.dll")]
        static extern void SHChangeNotify(int eventId, int flags, IntPtr item1, IntPtr item2);

        public static void AssociationsChanged()
        {
            try { if (Environment.OSVersion.Platform == PlatformID.Win32NT) SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
        }
        [DllImport("imm32.dll")]
        static extern IntPtr ImmGetContext(IntPtr hWnd);
        [DllImport("imm32.dll")]
        static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);
        [DllImport("imm32.dll")]
        static extern bool ImmSetCompositionWindow(IntPtr hIMC, ref COMPOSITIONFORM form);

        static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        public static void TryDpiAware()
        {
            try { SetProcessDPIAware(); } catch { }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetDllDirectoryW(string path);

        public static void SafeDllSearch()
        {
            try { if (Environment.OSVersion.Platform == PlatformID.Win32NT) SetDllDirectoryW(""); } catch { }
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool GetTokenInformation(IntPtr token, int infoClass, out int info, int length, out int returned);

        public static bool ElevatedByChoice()
        {
            try
            {
                using (System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    int type, got;
                    return GetTokenInformation(id.Token, 18, out type, 4, out got) && type == 2;
                }
            }
            catch { return false; }
        }

        public static string CSharpCompiler()
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (string.IsNullOrEmpty(win)) return null;
            foreach (string d in new string[] { "Framework64", "Framework" })
            {
                string p = Path.Combine(Path.Combine(Path.Combine(Path.Combine(win, "Microsoft.NET"), d), "v4.0.30319"), "csc.exe");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        public static string WindowsExe(string name)
        {
            string dir = name == "explorer.exe" ? Environment.GetFolderPath(Environment.SpecialFolder.Windows) : Environment.GetFolderPath(Environment.SpecialFolder.System);
            return string.IsNullOrEmpty(dir) ? name : Path.Combine(dir, name);
        }

        static int ColorRef(Color c)
        {
            return c.IsEmpty ? unchecked((int)0xFFFFFFFF)  : (c.R | (c.G << 8) | (c.B << 16));
        }

        [DllImport("user32.dll")]
        static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, int flags);

        public static bool Cloak(Form f, bool on)
        {
            try
            {
                if (!f.IsHandleCreated || Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
                int v = on ? 1 : 0;
                return DwmSetWindowAttribute(f.Handle, 13, ref v, 4) == 0;
            }
            catch { return false; }
        }

        public static void HoldPainting(Control c, bool hold)
        {
            try { if (c.IsHandleCreated) SendMessage(c.Handle, 0x000B, (IntPtr)(hold ? 0 : 1), IntPtr.Zero); }
            catch { }
        }

        [DllImport("user32.dll")] static extern IntPtr GetDCEx(IntPtr hwnd, IntPtr clip, int flags);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int SaveDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool RestoreDC(IntPtr dc, int saved);
        [DllImport("gdi32.dll")] static extern bool OffsetViewportOrgEx(IntPtr dc, int x, int y, IntPtr was);
        [DllImport("gdi32.dll")] static extern int IntersectClipRect(IntPtr dc, int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] static extern int ExcludeClipRect(IntPtr dc, int left, int top, int right, int bottom);

        public static void ShowAtOnce(Control c, Control live)
        {
            try
            {
                Rectangle all = new Rectangle(Point.Empty, c.ClientSize);
                IntPtr dc = c.IsHandleCreated && c.Visible && all.Width > 0 && all.Height > 0 ? GetDCEx(c.Handle, IntPtr.Zero, 0x12) : IntPtr.Zero;
                if (dc != IntPtr.Zero)
                    try
                    {
                        if (live != null) ExcludeClipRect(dc, live.Left, live.Top, live.Right, live.Bottom);
                        using (BufferedGraphics b = BufferedGraphicsManager.Current.Allocate(dc, all))
                        {
                            IntPtr mem = b.Graphics.GetHdc();
                            try { Print(c, live, mem); }
                            finally { b.Graphics.ReleaseHdc(mem); }
                            b.Render(dc);
                        }
                    }
                    finally { ReleaseDC(c.Handle, dc); }
            }
            catch (Exception) { }
            PaintNow(c);
        }

        static void Print(Control c, Control live, IntPtr mem)
        {
            SendMessage(c.Handle, 0x0317, mem, (IntPtr)0x0E);
            for (int i = c.Controls.Count - 1; i >= 0; i--)
            {
                Control k = c.Controls[i];
                if (k == live || !k.Visible || !k.IsHandleCreated) continue;
                int was = SaveDC(mem);
                OffsetViewportOrgEx(mem, k.Left, k.Top, IntPtr.Zero);
                IntersectClipRect(mem, 0, 0, k.Width, k.Height);
                SendMessage(k.Handle, 0x0317, mem, (IntPtr)0x1E);
                RestoreDC(mem, was);
            }
        }

        public static void PaintDue(Control c)
        {
            try { if (c.IsHandleCreated) RedrawWindow(c.Handle, IntPtr.Zero, IntPtr.Zero, 0x80 | 0x100); }
            catch { }
        }

        public static void PaintNow(Control c)
        {
            try { if (c.IsHandleCreated) RedrawWindow(c.Handle, IntPtr.Zero, IntPtr.Zero, 0x1 | 0x4 | 0x80 | 0x100); }
            catch { }
        }

        [DllImport("uxtheme.dll")]
        static extern int SetWindowThemeAttribute(IntPtr hwnd, int attribute, ref ThemeOptions options, int size);

        [StructLayout(LayoutKind.Sequential)]
        struct ThemeOptions
        {
            public int Flags, Mask;
        }

        public static void HideCaption(Form f)
        {
            try
            {
                if (!f.IsHandleCreated) return;
                ThemeOptions o = new ThemeOptions();
                o.Flags = o.Mask = 3;
                SetWindowThemeAttribute(f.Handle, 1, ref o, Marshal.SizeOf(typeof(ThemeOptions)));
            }
            catch { }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImageW(IntPtr module, IntPtr name, int type, int w, int h, int flags);

        public static Icon OwnIcon(int size)
        {
            IntPtr h = LoadImageW(GetModuleHandleW(null), new IntPtr(32512), 1, size, size, 0);
            return h == IntPtr.Zero ? null : Icon.FromHandle(h);
        }

        public static void SetIcons(Form f, Icon small, Icon big)
        {
            try
            {
                if (!f.IsHandleCreated) return;
                SendMessage(f.Handle, 0x80, IntPtr.Zero, small.Handle);
                SendMessage(f.Handle, 0x80, (IntPtr)1, big.Handle);
            }
            catch { }
        }

        public static void SetTitleBar(Form f, Theme t)
        {
            try
            {
                if (t == null || !f.IsHandleCreated) return;
                int v = t.Dark ? 1 : 0;
                if (DwmSetWindowAttribute(f.Handle, 20, ref v, 4) != 0)
                    DwmSetWindowAttribute(f.Handle, 19, ref v, 4);
                int caption = ColorRef(t.Caption), text = ColorRef(t.CaptionText), border = ColorRef(t.WindowBorder);
                DwmSetWindowAttribute(f.Handle, 35, ref caption, 4);
                DwmSetWindowAttribute(f.Handle, 36, ref text, 4);
                DwmSetWindowAttribute(f.Handle, 34, ref border, 4);
                if (f.Visible)
                {
                    bool active = Form.ActiveForm == f;
                    SendMessage(f.Handle, WM_NCACTIVATE, (IntPtr)(active ? 0 : 1), IntPtr.Zero);
                    SendMessage(f.Handle, WM_NCACTIVATE, (IntPtr)(active ? 1 : 0), IntPtr.Zero);
                }
            }
            catch { }
        }

        static int roundState;

        public static bool PopupsRounded { get { return roundState == 1; } }

        public static bool RoundPopup(IntPtr hwnd, Color border)
        {
            if (roundState == 2 || hwnd == IntPtr.Zero) return false;
            try
            {
                if (Environment.OSVersion.Platform != PlatformID.Win32NT || Environment.OSVersion.Version.Build < 22000) { roundState = 2; return false; }
                int pref = 3;
                if (DwmSetWindowAttribute(hwnd, 33, ref pref, 4) != 0) { roundState = 2; return false; }
                if (!border.IsEmpty)
                {
                    int c = ColorRef(border);
                    DwmSetWindowAttribute(hwnd, 34, ref c, 4);
                }
                roundState = 1;
                return true;
            }
            catch { roundState = 2; return false; }
        }

        public static bool Animations = true;


        public static void SetScrollbarTheme(Control c, Theme t)
        {
            try
            {
                if (t == null || !c.IsHandleCreated || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
                if (t.Dark && !t.HighContrast) SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
                else SetWindowTheme(c.Handle, null, null);
            }
            catch { }
        }

        public static int LineCount(TextBoxBase tb)
        {
            try
            {
                if (tb == null || !tb.IsHandleCreated || Environment.OSVersion.Platform != PlatformID.Win32NT) return 0;
                return (int)SendMessage(tb.Handle, 0x00BA, IntPtr.Zero, IntPtr.Zero);
            }
            catch { return 0; }
        }

        public static int FirstLine(TextBoxBase tb)
        {
            try { return tb != null && tb.IsHandleCreated && Environment.OSVersion.Platform == PlatformID.Win32NT ? (int)SendMessage(tb.Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero) : 0; }
            catch { return 0; }
        }

        public static void ScrollLines(TextBoxBase tb, int lines)
        {
            try { if (lines != 0 && tb.IsHandleCreated && Environment.OSVersion.Platform == PlatformID.Win32NT) SendMessage(tb.Handle, 0x00B6, IntPtr.Zero, (IntPtr)lines); } catch { }
        }

        public static void SetCueBanner(TextBox tb, string text)
        {
            try { SendMessage(tb.Handle, 0x1501 , (IntPtr)1, text); } catch { }
        }

        public static Point EditTextOrigin(TextBox tb)
        {
            try
            {
                if (Environment.OSVersion.Platform == PlatformID.Win32NT && tb.IsHandleCreated)
                {
                    RECT r = new RECT();
                    SendMessage(tb.Handle, 0x00B2, IntPtr.Zero, ref r);
                    if (r.Left >= 0 && r.Top >= 0 && r.Left < tb.ClientSize.Width && r.Top < Math.Max(1, tb.ClientSize.Height)) return new Point(r.Left, r.Top);
                }
            }
            catch { }
            return new Point(1, 0);
        }

        public static bool HideCaretIn(Control c)
        {
            try { return Environment.OSVersion.Platform == PlatformID.Win32NT && c.IsHandleCreated && HideCaret(c.Handle); }
            catch { return false; }
        }

        public static void ShowCaretIn(Control c)
        {
            try { ShowCaret(c.Handle); } catch { }
        }

        public static bool HideCaretNow()
        {
            try { return Environment.OSVersion.Platform == PlatformID.Win32NT && HideCaret(IntPtr.Zero); }
            catch { return false; }
        }

        public static void ShowCaretNow()
        {
            try { ShowCaret(IntPtr.Zero); } catch { }
        }

        public static Rectangle UpdateArea(Control c)
        {
            try
            {
                if (Environment.OSVersion.Platform == PlatformID.Win32NT && c.IsHandleCreated)
                {
                    RECT r = new RECT();
                    return GetUpdateRect(c.Handle, ref r, false) ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty;
                }
            }
            catch { }
            return c.ClientRectangle;
        }

        public static void SetImePosition(Control c, int x, int y)
        {
            try
            {
                IntPtr himc = ImmGetContext(c.Handle);
                if (himc == IntPtr.Zero) return;
                COMPOSITIONFORM cf = new COMPOSITIONFORM();
                cf.dwStyle = 0x0002;
                cf.ptCurrentPos.X = x;
                cf.ptCurrentPos.Y = y;
                ImmSetCompositionWindow(himc, ref cf);
                ImmReleaseContext(c.Handle, himc);
            }
            catch { }
        }

        public static void BringToFront(Form f)
        {
            try
            {
                if (f.WindowState == FormWindowState.Minimized)
                {
                    try { ShowWindow(f.Handle, 9); } catch { }
                    if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
                }
                f.Activate();
                SetForegroundWindow(f.Handle);
            }
            catch { }
        }

        public static void Foreground(IntPtr hwnd)
        {
            try { if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd); } catch { }
        }

        public static bool SendToRunningInstance(string[] args)
        {
            try
            {
                IntPtr hwnd = IntPtr.Zero;
                for (int i = 0; i < 40 && hwnd == IntPtr.Zero; i++)
                {
                    hwnd = FindWindowEx(HWND_MESSAGE, IntPtr.Zero, null, Program.IpcTitle);
                    if (hwnd == IntPtr.Zero) Thread.Sleep(100);
                }
                if (hwnd == IntPtr.Zero) return false;

                StringBuilder sb = new StringBuilder();
                foreach (string a in args)
                {
                    if (string.IsNullOrEmpty(a)) continue;
                    try { sb.Append(Path.GetFullPath(a)).Append('\n'); } catch { }
                }
                int pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid != 0) AllowSetForegroundWindow(pid);

                string payload = sb.ToString();
                IntPtr mem = Marshal.StringToHGlobalUni(payload);
                try
                {
                    COPYDATASTRUCT cds = new COPYDATASTRUCT();
                    cds.dwData = (IntPtr)IpcMagic;
                    cds.cbData = (payload.Length + 1) * 2;
                    cds.lpData = mem;
                    IntPtr result;
                    IntPtr ok = SendMessageTimeout(hwnd, WM_COPYDATA, IntPtr.Zero, ref cds, 0x0002 , 5000, out result);
                    return ok != IntPtr.Zero && result != IntPtr.Zero;
                }
                finally { Marshal.FreeHGlobal(mem); }
            }
            catch { return false; }
        }
    }

    static class FileTypes
    {
        sealed class Names
        {
            public string ProgId, AppKey, CapKey, AppExe, Added, Existed, Friendly;
            public Names(string name)
            {
                ProgId = name + ".Document";
                AppKey = "Software\\" + name;
                CapKey = AppKey + "\\Capabilities";
                AppExe = "Applications\\" + name + ".exe";
                Added = name + "Added";
                Existed = name + "Existed";
                Friendly = name;
            }
        }

        static readonly Names Current = new Names(Program.AppName);
        public static readonly string ProgId = Current.ProgId;
        const string Classes = "Software\\Classes\\";
        const string Registered = "Software\\RegisteredApplications";

        public static readonly string[] Exts = {
            ".txt", ".text", ".log", ".md", ".markdown", ".json", ".jsonc", ".xml", ".yaml", ".yml", ".toml", ".ini", ".cfg", ".conf",
            ".csv", ".tsv", ".properties", ".gitignore", ".editorconfig", ".ps1", ".psm1",
            ".ts", ".tsx", ".jsx", ".css", ".scss", ".html", ".htm", ".c", ".h", ".cpp", ".hpp", ".cs", ".java", ".kt", ".go", ".rs",
            ".rb", ".php", ".sql", ".lua", ".swift", ".dart", ".vue", ".diff", ".patch", ".srt", ".nfo", ".tex", ".rst", ".cmake", ".gradle" };

        static readonly string[] Runnable = { ".bat", ".cmd", ".sh", ".py", ".pyw", ".js", ".mjs", ".vbs", ".wsf", ".exe", ".com", ".msi", ".lnk", ".url" };

        static string Exe { get { return Application.ExecutablePath; } }

        static bool HasValue(RegistryKey k, string name) { return k != null && Array.IndexOf(k.GetValueNames(), name) >= 0; }

        static bool DropValue(string key, string name)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key, true))
            {
                if (!HasValue(k, name)) return false;
                k.DeleteValue(name, false);
                return true;
            }
        }

        static void DropIfEmpty(string key)
        {
            bool empty;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) empty = k != null && k.SubKeyCount == 0 && k.ValueCount == 0;
            if (empty) Registry.CurrentUser.DeleteSubKey(key, false);
        }

        public static void Repair()
        {
            Names n = Current;
            bool changed = false;
            foreach (string e in Runnable)
            {
                try
                {
                    changed |= DropValue(Classes + e + "\\OpenWithProgids", n.ProgId);
                    DropIfEmpty(Classes + e + "\\OpenWithProgids");
                    DropIfEmpty(Classes + e);
                    string fe = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\FileExts\\" + e;
                    changed |= DropValue(fe + "\\OpenWithProgids", n.ProgId);
                    foreach (string uc in new[] { "UserChoice", "UserChoiceLatest" })
                    {
                        string choice;
                        using (RegistryKey u = Registry.CurrentUser.OpenSubKey(fe + "\\" + uc)) choice = u == null ? null : u.GetValue("ProgId") as string;
                        if (choice == null || !(string.Equals(choice, n.ProgId, StringComparison.OrdinalIgnoreCase) || string.Equals(choice, n.AppExe, StringComparison.OrdinalIgnoreCase))) continue;
                        try { Registry.CurrentUser.DeleteSubKeyTree(fe + "\\" + uc, false); changed = true; } catch { }
                    }
                    changed |= DropValue(Classes + n.AppExe + "\\SupportedTypes", e);
                    changed |= DropValue(n.CapKey + "\\FileAssociations", e);
                }
                catch { }
            }
            if (changed) Native.AssociationsChanged();
        }
        static string Command { get { return "\"" + Exe + "\" \"%1\""; } }

        static string CurrentCommand(Names n)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Classes + n.ProgId + "\\shell\\open\\command"))
                    return k == null ? null : k.GetValue("") as string;
            }
            catch { return null; }
        }

        public static bool IsRegistered { get { return string.Equals(CurrentCommand(Current), Command, StringComparison.OrdinalIgnoreCase); } }

        public static string Register()
        {
            Names n = Current;
            try
            {
                string icon = "\"" + Exe + "\",0";
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Classes + n.ProgId))
                {
                    k.SetValue("", "Text document");
                    using (RegistryKey d = k.CreateSubKey("DefaultIcon")) d.SetValue("", "%SystemRoot%\\System32\\imageres.dll,-102", RegistryValueKind.ExpandString);
                    using (RegistryKey c = k.CreateSubKey("shell\\open\\command")) c.SetValue("", Command);
                }
                bool existed, mine = false;
                using (RegistryKey test = Registry.CurrentUser.OpenSubKey(Classes + n.AppExe))
                {
                    existed = test != null;
                    if (test != null) mine = test.GetValue(n.Added) != null;
                }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Classes + n.AppExe))
                {
                    if (!existed) k.SetValue(n.Added, "1");
                    else if (!mine && k.GetValue(n.Existed) == null) k.SetValue(n.Existed, "1");
                    k.SetValue("FriendlyAppName", n.Friendly);
                    using (RegistryKey d = k.CreateSubKey("DefaultIcon")) d.SetValue("", icon);
                    using (RegistryKey c = k.CreateSubKey("shell\\open\\command")) c.SetValue("", Command);
                    using (RegistryKey t = k.CreateSubKey("SupportedTypes")) foreach (string e in Exts) t.SetValue(e, "");
                }
                using (RegistryKey cap = Registry.CurrentUser.CreateSubKey(n.CapKey))
                {
                    cap.SetValue("ApplicationName", n.Friendly);
                    cap.SetValue("ApplicationDescription", "AI agent for Windows with its own notepad and browser");
                    cap.SetValue("ApplicationIcon", icon);
                    using (RegistryKey fa = cap.CreateSubKey("FileAssociations")) foreach (string e in Exts) fa.SetValue(e, n.ProgId);
                }
                using (RegistryKey r = Registry.CurrentUser.CreateSubKey(Registered)) r.SetValue(n.Friendly, n.CapKey);
                foreach (string e in Exts)
                    using (RegistryKey o = Registry.CurrentUser.CreateSubKey(Classes + e + "\\OpenWithProgids"))
                        o.SetValue(n.ProgId, "");
                Native.AssociationsChanged();
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        public static string Unregister()
        {
            string err = Remove(Current);
            Native.AssociationsChanged();
            return err;
        }

        public static void RemoveAll()
        {
            if (IsRegistered) Remove(Current);
            Native.AssociationsChanged();
        }

        static string Remove(Names n)
        {
            string err = null;
            try
            {
                foreach (string e in Exts)
                {
                    try
                    {
                        using (RegistryKey o = Registry.CurrentUser.OpenSubKey(Classes + e + "\\OpenWithProgids", true))
                        {
                            if (o == null) continue;
                            if (o.GetValue(n.ProgId) != null || Array.IndexOf(o.GetValueNames(), n.ProgId) >= 0) o.DeleteValue(n.ProgId, false);
                        }
                    }
                    catch (Exception ex) { err = ex.Message; }
                }
                try { Registry.CurrentUser.DeleteSubKeyTree(Classes + n.ProgId, false); } catch (Exception ex) { err = ex.Message; }
                try
                {
                    bool ours;
                    using (RegistryKey app = Registry.CurrentUser.OpenSubKey(Classes + n.AppExe, true))
                    {
                        ours = app != null && (app.GetValue(n.Added) != null ||
                               (app.GetValue(n.Existed) == null && string.Equals(app.GetValue("FriendlyAppName") as string, n.Friendly, StringComparison.OrdinalIgnoreCase)));
                        if (app != null && !ours)
                        {
                            app.DeleteValue("FriendlyAppName", false);
                            app.DeleteValue(n.Existed, false);
                            app.DeleteSubKeyTree("SupportedTypes", false);
                        }
                    }
                    if (ours) Registry.CurrentUser.DeleteSubKeyTree(Classes + n.AppExe, false);
                }
                catch (Exception ex) { err = ex.Message; }
                try { using (RegistryKey r = Registry.CurrentUser.OpenSubKey(Registered, true)) if (r != null) r.DeleteValue(n.Friendly, false); } catch (Exception ex) { err = ex.Message; }
                try { Registry.CurrentUser.DeleteSubKeyTree(n.CapKey, false); } catch (Exception ex) { err = ex.Message; }
                try
                {
                    using (RegistryKey a = Registry.CurrentUser.OpenSubKey(n.AppKey))
                        if (a != null && a.SubKeyCount == 0 && a.ValueCount == 0) { a.Close(); Registry.CurrentUser.DeleteSubKey(n.AppKey, false); }
                }
                catch { }
            }
            catch (Exception ex) { err = ex.Message; }
            return err;
        }

        static string RegisteredExe(string cmd)
        {
            if (cmd == null) return null;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(cmd, "^\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        public static void UpdateIfMoved()
        {
            string cur = CurrentCommand(Current);
            if (cur == null || string.Equals(cur, Command, StringComparison.OrdinalIgnoreCase)) return;
            string exe = RegisteredExe(cur);
            try { if (exe != null && File.Exists(exe)) return; }
            catch { return; }
            Register();
        }

        public static void OpenDefaultApps()
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=" + Uri.EscapeDataString(Current.Friendly)) { UseShellExecute = true }); }
            catch
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true }); } catch { }
            }
        }
    }

    class IpcWindow : NativeWindow
    {
        readonly MainForm form;

        public IpcWindow(MainForm f)
        {
            form = f;
            CreateParams cp = new CreateParams();
            cp.Caption = Program.IpcTitle;
            cp.Parent = new IntPtr(-3);
            CreateHandle(cp);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_COPYDATA)
            {
                try
                {
                    Native.COPYDATASTRUCT cds = (Native.COPYDATASTRUCT)Marshal.PtrToStructure(m.LParam, typeof(Native.COPYDATASTRUCT));
                    if (cds.dwData == (IntPtr)Native.IpcMagic)
                    {
                        string data = (cds.cbData > 0 && cds.lpData != IntPtr.Zero) ? Marshal.PtrToStringUni(cds.lpData, cds.cbData / 2) : "";
                        string[] files = data.Split(new char[] { '\n', '\0' }, StringSplitOptions.RemoveEmptyEntries);
                        form.BeginInvoke(new Action<string[]>(form.OpenFromOtherInstance), new object[] { files });
                        m.Result = (IntPtr)1;
                        return;
                    }
                }
                catch { }
            }
            base.WndProc(ref m);
        }
    }
}
