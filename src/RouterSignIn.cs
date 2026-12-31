using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Timer = System.Threading.Timer;

namespace MinGent
{
    static class RouterSignIn
    {
        sealed class Visit
        {
            public readonly List<TcpListener> Doors = new List<TcpListener>();
            public readonly CancelToken Stop = new CancelToken();
            public string Path, State, Verifier, Url, Shown;
            public Action<string> Got;
            public int Taken;
            public Timer Clock;
        }

        const int WaitMs = 30 * 60 * 1000, StayMs = 60 * 1000, Most = 16384;

        public static string AuthPage = "https://openrouter.ai/auth";
        public static Action<string> OpenPage = BrowserPane.OpenExternally;
        public static event Action Changed;

        static readonly object gate = new object();
        static Visit now;
        static string said;

        public static bool Waiting { get { lock (gate) return now != null; } }

        public static string Said { get { lock (gate) return said; } }

        public static string Begin(Action<string> got)
        {
            if (Net.Offline) return "Offline mode is on. Turn it off under Settings > Privacy to connect.";
            Visit v = new Visit { Got = got, Path = "/" + Secret(16), State = Secret(16), Verifier = Secret(32) };
            int port;
            try { port = Open(v, IPAddress.Loopback, 0); }
            catch (SocketException ex) { return "Mingent can\u2019t wait for the browser\u2019s answer on this PC: " + ex.Message; }
            try { Open(v, IPAddress.IPv6Loopback, port); }
            catch (SocketException) { }
            v.Url = AuthPage + "?callback_url=" + Uri.EscapeDataString("http://localhost:" + port.ToString(CultureInfo.InvariantCulture) + v.Path)
                + "&code_challenge=" + Challenge(v.Verifier) + "&code_challenge_method=S256&key_label=Mingent&state=" + v.State;
            Visit old;
            lock (gate) { old = now; now = v; said = null; }
            if (old != null) Shut(old);
            v.Clock = new Timer(delegate { if (!Finish(v, null, null)) Shut(v); }, null, WaitMs, Timeout.Infinite);
            foreach (TcpListener d in v.Doors) Listen(v, d);
            OpenPage(v.Url);
            Tell();
            return null;
        }

        public static void Again()
        {
            Visit v;
            lock (gate) v = now;
            if (v != null) OpenPage(v.Url);
        }

        public static void Cancel()
        {
            Visit v;
            lock (gate) { v = now; now = null; said = null; }
            if (v == null) return;
            Shut(v);
            Tell();
        }

        static int Open(Visit v, IPAddress at, int port)
        {
            TcpListener l = new TcpListener(at, port);
            l.ExclusiveAddressUse = true;
            l.Start();
            v.Doors.Add(l);
            return ((IPEndPoint)l.LocalEndpoint).Port;
        }

        static void Shut(Visit v)
        {
            v.Stop.Cancel();
            if (v.Clock != null) v.Clock.Dispose();
            foreach (TcpListener d in v.Doors) try { d.Stop(); } catch (SocketException) { }
        }

        static bool Finish(Visit v, string why, string key)
        {
            lock (gate)
            {
                if (now != v) return false;
                now = null;
                said = why;
            }
            v.Clock.Change(StayMs, Timeout.Infinite);
            if (key != null) v.Got(key);
            Tell();
            return true;
        }

        static void Tell()
        {
            Action a = Changed;
            if (a != null) a();
        }

        static string Secret(int bytes)
        {
            byte[] b = new byte[bytes];
            using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            return Plain(b);
        }

        static string Plain(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

        static string Challenge(string verifier)
        {
            using (SHA256 h = SHA256.Create()) return Plain(h.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        }

        static void Listen(Visit v, TcpListener door)
        {
            Thread t = new Thread(delegate ()
            {
                while (!v.Stop.IsCancelled)
                {
                    TcpClient c;
                    try { c = door.AcceptTcpClient(); }
                    catch (SocketException) { return; }
                    catch (InvalidOperationException) { return; }
                    ThreadPool.QueueUserWorkItem(delegate { Serve(v, c); });
                }
            });
            t.IsBackground = true;
            t.Name = "OpenRouter sign-in";
            t.Start();
        }

        static void Serve(Visit v, TcpClient c)
        {
            using (c)
            {
                try
                {
                    c.ReceiveTimeout = c.SendTimeout = 5000;
                    NetworkStream s = c.GetStream();
                    string asked = Target(s);
                    if (asked == null) return;
                    int q = asked.IndexOf('?');
                    if ((q < 0 ? asked : asked.Substring(0, q)) != v.Path) { Answer(s, "404 Not Found", Page(false, "Nothing here", "Go back to Mingent.")); return; }
                    if (Interlocked.CompareExchange(ref v.Taken, 1, 0) == 0) v.Shown = Take(v, q < 0 ? "" : asked.Substring(q + 1));
                    for (int i = 0; v.Shown == null && i < 200 && !v.Stop.IsCancelled; i++) Thread.Sleep(100);
                    Answer(s, "200 OK", v.Shown ?? Page(false, "Not connected", "Start again in Mingent."));
                }
                catch (IOException) { }
                catch (SocketException) { }
                catch (InvalidOperationException) { }
            }
        }

        static string Take(Visit v, string query)
        {
            string code = null, state = null;
            foreach (string part in query.Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq < 0) continue;
                string value = Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
                if (part.Substring(0, eq) == "code") code = value;
                else if (part.Substring(0, eq) == "state") state = value;
            }
            if (string.IsNullOrEmpty(code) || state != null && state != v.State)
            {
                Finish(v, "OpenRouter isn\u2019t connected.", null);
                return Page(false, "Not connected", "You can close this page and start again in Mingent.");
            }
            HttpResult r = Http.PostJson(ModelCatalog.OpenRouterBase + "/auth/keys", null, Json.Write(Json.O("code", code, "code_verifier", v.Verifier, "code_challenge_method", "S256")), 20000, v.Stop);
            string key = r.Ok ? (Json.Str(r.Json, "key") ?? "").Trim() : "";
            if (key.Length < 20)
            {
                string why = (r.Error ?? "it sent no key").TrimEnd('.', ' ');
                Finish(v, "OpenRouter didn\u2019t connect: " + why + ".", null);
                return Page(false, "Not connected", "OpenRouter said: " + why + ". Start again in Mingent.");
            }
            if (!Finish(v, null, key)) return Page(false, "Not connected", "This sign-in was stopped in Mingent.");
            return Page(true, "Mingent is connected", "You can close this page and go back to Mingent.");
        }

        static string Target(Stream s)
        {
            byte[] b = new byte[Most];
            int n = 0;
            while (n < b.Length)
            {
                int got = s.Read(b, n, b.Length - n);
                if (got <= 0) return null;
                n += got;
                string text = Encoding.ASCII.GetString(b, 0, n);
                if (text.IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0) continue;
                string[] first = text.Substring(0, text.IndexOf("\r\n", StringComparison.Ordinal)).Split(' ');
                return first.Length == 3 && first[0] == "GET" && first[1].StartsWith("/", StringComparison.Ordinal) ? first[1] : null;
            }
            return null;
        }

        static void Answer(Stream s, string status, string html)
        {
            byte[] body = Encoding.UTF8.GetBytes(html);
            byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length.ToString(CultureInfo.InvariantCulture)
                + "\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; img-src data:; style-src 'unsafe-inline'\r\nConnection: close\r\n\r\n");
            s.Write(head, 0, head.Length);
            s.Write(body, 0, body.Length);
            s.Flush();
        }

        static string Page(bool ok, string title, string text)
        {
            Theme day = Theme.Light(Color.FromArgb(0x16, 0xA3, 0x4A)), night = Theme.DarkTheme(Color.FromArgb(0x4A, 0xDE, 0x80));
            Pose face = new Pose(ok ? Mood.Happy : Mood.Sorry);
            return "<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><meta name=\"color-scheme\" content=\"light dark\"><title>Mingent</title><style>"
                + "html{height:100%}body{margin:0;min-height:100%;display:flex;flex-direction:column;align-items:center;justify-content:center;background:" + Hex(day.Back) + ";color:" + Hex(day.Fore) + ";"
                + "font:16px/1.55 \"Segoe UI Variable Text\",\"Segoe UI\",system-ui,sans-serif;text-align:center}img{display:block;width:128px;height:128px;image-rendering:pixelated}"
                + "h1{font-size:32px;line-height:1.15;font-weight:600;margin:16px 24px 8px}p{margin:0 24px 80px;max-width:30em}"
                + "@media(prefers-color-scheme:dark){body{background:" + Hex(night.Back) + ";color:" + Hex(night.Fore) + "}}</style></head><body>"
                + "<picture><source srcset=\"" + Cat.Url(face, night) + "\" media=\"(prefers-color-scheme:dark)\"><img src=\"" + Cat.Url(face, day) + "\" alt=\"\"></picture>"
                + "<h1>" + WebUtility.HtmlEncode(title) + "</h1><p>" + WebUtility.HtmlEncode(text) + "</p></body></html>";
        }

        static string Hex(Color c)
        {
            return "#" + c.R.ToString("x2", CultureInfo.InvariantCulture) + c.G.ToString("x2", CultureInfo.InvariantCulture) + c.B.ToString("x2", CultureInfo.InvariantCulture);
        }
    }
}
