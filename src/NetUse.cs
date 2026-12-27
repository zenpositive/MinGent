using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MinGent
{
    static class NetUse
    {
        [DllImport("iphlpapi.dll")] static extern int GetExtendedTcpTable(IntPtr table, ref int size, bool sorted, int family, int kind, int reserved);

        static readonly string[] Signs = { "System.Net", "System.Web", "HttpClient", "WebClient", "WebRequest", "WebBrowser", "WebView2", "TcpClient", "ws2_32", "wsock32", "wininet", "winhttp", "urlmon", "WS2_32", "WSOCK32", "WININET", "WINHTTP" };
        static readonly Dictionary<string, bool> known = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<int> met = new HashSet<int>();

        public static bool Reaches(int pid, string exe)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT || string.IsNullOrEmpty(exe)) return true;
            try { return Able(exe) || Connected(pid); }
            catch (Exception) { return true; }
        }

        public static bool Able(string exe)
        {
            FileInfo f = new FileInfo(exe);
            string key = exe + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks;
            lock (known)
            {
                bool k;
                if (known.TryGetValue(key, out k)) return k;
            }
            bool can = Holds(f);
            FileInfo[] beside = can ? new FileInfo[0] : f.Directory.GetFiles("*.dll");
            if (beside.Length > 30) can = true;
            foreach (FileInfo d in beside) if (!can) can = Holds(d);
            lock (known) known[key] = can;
            return can;
        }

        static bool Holds(FileInfo f)
        {
            if (f.Length > 40L * 1024 * 1024) return true;
            byte[] b;
            using (FileStream s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                b = new byte[(int)s.Length];
                for (int at = 0; at < b.Length; ) { int n = s.Read(b, at, b.Length - at); if (n <= 0) break; at += n; }
            }
            string text = Encoding.GetEncoding(28591).GetString(b);
            foreach (string sign in Signs) if (text.IndexOf(sign, StringComparison.Ordinal) >= 0) return true;
            string wide = text.Replace("\0", "");
            return wide.IndexOf("http://", StringComparison.OrdinalIgnoreCase) >= 0 && wide.IndexOf("System.Diagnostics", StringComparison.Ordinal) >= 0 && wide.IndexOf("curl", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static bool Connected(int pid)
        {
            lock (met) if (met.Contains(pid)) return true;
            bool on = Rows(2, 24, 12, 4, 20, pid) || Rows(23, 56, 24, 16, 52, pid);
            if (on) lock (met) met.Add(pid);
            return on;
        }

        static bool Rows(int family, int row, int remote, int length, int owner, int pid)
        {
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, 5, 0);
            for (int tries = 0; tries < 4 && size > 0; tries++)
            {
                IntPtr t = Marshal.AllocHGlobal(size);
                try
                {
                    int how = GetExtendedTcpTable(t, ref size, false, family, 5, 0);
                    if (how == 122) continue;
                    if (how != 0) return true;
                    int n = Marshal.ReadInt32(t);
                    for (int i = 0; i < n; i++)
                    {
                        int at = 4 + i * row;
                        if (Marshal.ReadInt32(t, at + owner) != pid) continue;
                        byte[] far = new byte[length];
                        for (int k = 0; k < length; k++) far[k] = Marshal.ReadByte(t, at + remote + k);
                        bool here = length == 4 ? far[0] == 127 : true;
                        if (length == 16) for (int k = 0; k < 15; k++) if (far[k] != 0) here = false;
                        if (length == 4 && far[0] == 0 && far[1] == 0 && far[2] == 0 && far[3] == 0) here = true;
                        if (length == 16 && far[15] > 1) here = false;
                        if (!here) return true;
                    }
                    return false;
                }
                finally { Marshal.FreeHGlobal(t); }
            }
            return false;
        }
    }
}
