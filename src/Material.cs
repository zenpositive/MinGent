using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class WebFile
    {
        public string Address = "", File, Beside, Title = "", Page = "", Kind = "", Note = "";
        public double Shift, Until = -1, Seconds, Asked = -1;
        public bool Player;

        public double Begins { get { return Asked < 0 ? Shift : Math.Min(Asked, Shift); } }
    }

    static class Material
    {
        const long Most = 3L * 1024 * 1024 * 1024, Shelf = 8L * 1024 * 1024 * 1024;
        const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0 Safari/537.36";
        static readonly object gate = new object();
        static readonly Dictionary<string, WebFile> known = new Dictionary<string, WebFile>(StringComparer.Ordinal);
        static readonly Dictionary<string, object> busy = new Dictionary<string, object>(StringComparer.Ordinal);
        static bool recalled;

        static bool tidied;

        static Dictionary<string, WebFile> Kept { get { Recall(); return known; } }

        static string Index { get { return Path.Combine(Folder, "pieces.json"); } }

        static void Recall()
        {
            if (recalled) return;
            recalled = true;
            try
            {
                if (!System.IO.File.Exists(Index)) return;
                object all = Json.Parse(System.IO.File.ReadAllText(Index));
                Numbers(Json.List(all, "found") ?? new List<object>());
                foreach (object o in Json.List(all, "pieces") ?? new List<object>())
                {
                    string key = Json.Str(o, "key"), name = Json.Str(o, "file"), beside = Json.Str(o, "beside");
                    WebFile f = new WebFile
                    {
                        Address = Json.Str(o, "address") ?? "", Kind = Json.Str(o, "kind") ?? "", Title = Json.Str(o, "title") ?? "", Page = Json.Str(o, "page") ?? "", Note = Json.Str(o, "note") ?? "",
                        File = name == null ? null : Path.Combine(Folder, name), Beside = beside == null ? null : Path.Combine(Folder, beside),
                        Shift = Json.Num(o, "shift"), Until = Json.Num(o, "until"), Seconds = Json.Num(o, "seconds"), Asked = Json.Num(o, "asked"), Player = Json.Bool(o, "player")
                    };
                    if (key == null || known.ContainsKey(key) || !f.Player && !Here(f)) continue;
                    known[key] = f;
                }
            }
            catch (Exception) { }
        }

        static void Remember(string key, WebFile f)
        {
            lock (gate)
            {
                Recall();
                known[key] = f;
                try
                {
                    List<object> l = new List<object>();
                    foreach (KeyValuePair<string, WebFile> k in known)
                    {
                        WebFile x = k.Value;
                        if (!x.Player && !Here(x)) continue;
                        l.Add(Json.O("key", k.Key, "address", x.Address, "kind", x.Kind, "title", x.Title, "page", x.Page, "note", x.Note, "file", x.File == null ? null : Path.GetFileName(x.File), "beside", x.Beside == null ? null : Path.GetFileName(x.Beside),
                            "shift", x.Shift, "until", x.Until, "seconds", x.Seconds, "asked", x.Asked, "player", x.Player));
                    }
                    if (l.Count > 2000) l.RemoveRange(0, l.Count - 2000);
                    Directory.CreateDirectory(Folder);
                    string fresh = Index + ".new";
                    List<object> marks = found.ConvertAll<object>(delegate(string at) { string t; return Json.O("a", at, "t", titles.TryGetValue(at, out t) ? t : ""); });
                    System.IO.File.WriteAllText(fresh, Json.Write(Json.O("found", marks, "pieces", l)));
                    if (System.IO.File.Exists(Index)) System.IO.File.Replace(fresh, Index, null, true); else System.IO.File.Move(fresh, Index);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        public static string Folder { get { return Path.Combine(Program.DataDir ?? Path.GetTempPath(), "Web"); } }

        static readonly List<string> found = new List<string>();
        static readonly Dictionary<string, string> titles = new Dictionary<string, string>(StringComparer.Ordinal);

        public static int Found(string address, string title)
        {
            lock (gate)
            {
                Recall();
                int i = found.IndexOf(address);
                if (i < 0) { found.Add(address); i = found.Count - 1; }
                if (!string.IsNullOrEmpty(title)) titles[address] = title;
                return i + 1;
            }
        }

        static void Numbers(List<object> l)
        {
            foreach (object o in l)
            {
                string at = Json.Str(o, "a"), title = Json.Str(o, "t");
                if (at == null || found.Contains(at)) { found.Add(""); continue; }
                found.Add(at);
                if (!string.IsNullOrEmpty(title)) titles[at] = title;
            }
        }

        public static string Lost(string path) { return Regex.IsMatch(path ?? "", @"^\s*web:\s*\d+\s*$", RegexOptions.IgnoreCase) ? path.Trim() + " isn't known any more. Look for it again and take the number that comes back" : null; }

        public static string Real(string s)
        {
            Match m = Regex.Match(s ?? "", @"^\s*web:\s*(\d{1,5})\s*$", RegexOptions.IgnoreCase);
            int n;
            if (!m.Success || !int.TryParse(m.Groups[1].Value, out n)) return s;
            lock (gate) { Recall(); return n >= 1 && n <= found.Count && found[n - 1].Length > 0 ? found[n - 1] : s; }
        }

        public static object Spelled(object o)
        {
            string s = o as string;
            if (s != null) return s.Length < 14 ? Real(s) : s;
            List<object> l = o as List<object>;
            if (l != null) { for (int i = 0; i < l.Count; i++) l[i] = Spelled(l[i]); return l; }
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null) foreach (string k in new List<string>(d.Keys)) d[k] = Spelled(d[k]);
            return o;
        }

        public static bool Is(string s) { return s != null && Regex.IsMatch(s.Trim(), @"^https?://[^\s/]+\S*$", RegexOptions.IgnoreCase); }

        static string Clean(string address, out int nth)
        {
            string s = address.Trim();
            Match m = Regex.Match(s, @"^(.+)#(\d{1,2})$");
            nth = m.Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
            return m.Success ? m.Groups[1].Value : s;
        }

        static string Sign(string s)
        {
            using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s)), 0, 5).Replace("-", "").ToLowerInvariant();
        }

        static string Plain(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD))
                if (c < 128 && char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
                else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            string t = sb.ToString().Trim('-');
            return t.Length > 44 ? t.Substring(0, 44).Trim('-') : t;
        }

        static string Name(string title, string url, string key)
        {
            string last = Regex.Replace(Uri.UnescapeDataString(Regex.Match(url, @"[^/?#]*(?=[?#]|$)").Value), @"\.\w{2,5}$", ""), t = Plain(title);
            if (t.Length < 3) t = Plain(last);
            return (t.Length < 3 ? "web" : t) + "-" + Sign(key);
        }

        public static string Called(string address)
        {
            int n;
            WebFile f;
            string s = Clean(address, out n);
            lock (gate) if ((Kept.TryGetValue("video|" + address.Trim(), out f) || known.TryGetValue("sound|" + address.Trim(), out f) || known.TryGetValue("picture|" + address.Trim(), out f)) && f.Title.Length > 0) return OfficeXml.Short(f.Title, 60);
            string named;
            lock (gate) if (titles.TryGetValue(address.Trim(), out named)) return OfficeXml.Short(named, 60);
            Uri u;
            return Uri.TryCreate(s, UriKind.Absolute, out u) ? OfficeXml.Short(u.Host + u.AbsolutePath.TrimEnd('/'), 60) : s;
        }

        public static string NameOf(string file)
        {
            lock (gate) foreach (WebFile f in Kept.Values) if (f.File != null && string.Equals(f.File, file, StringComparison.OrdinalIgnoreCase)) return (f.Title.Length > 0 ? OfficeXml.Short(f.Title, 80) + " (" + f.Address + ")" : f.Address);
            return null;
        }

        static string Allowed(ToolContext ctx, string url)
        {
            bool local = Net.IsLocal(url);
            if (Net.Offline && !local) return Net.OfflineMessage;
            return WebAccess.Allow(ctx, url, local) ?? WebAccess.ExfilCheck(ctx, url);
        }

        static void Tidy()
        {
            try
            {
                List<FileInfo> l = new List<FileInfo>(new DirectoryInfo(Folder).GetFiles());
                l.Sort(delegate(FileInfo a, FileInfo b) { return b.LastAccessTimeUtc.CompareTo(a.LastAccessTimeUtc); });
                long sum = 0;
                foreach (FileInfo f in l) { sum += f.Length; if (sum > Shelf || (DateTime.UtcNow - f.LastAccessTimeUtc).TotalDays > 21) try { f.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static HttpWebRequest Ask(string url, string from)
        {
            Http.Init();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(Net.Ascii(url));
            req.UserAgent = Agent;
            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/*,*/*;q=0.8";
            req.Headers["Accept-Language"] = "en-US,en;q=0.8";
            req.Timeout = req.ReadWriteTimeout = 30000;
            req.MaximumAutomaticRedirections = 8;
            if (req.ServicePoint.ConnectionLimit < 8) req.ServicePoint.ConnectionLimit = 8;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (from != null) req.Referer = from;
            if (Net.IsLocal(url)) req.Proxy = null;
            return req;
        }

        static string Trouble(WebException e, string url)
        {
            HttpWebResponse r = e.Response as HttpWebResponse;
            string host = new Uri(url).Host;
            if (r == null) return host + " could not be reached";
            int n = (int)r.StatusCode;
            r.Close();
            return n == 404 || n == 410 ? "there is nothing at that address any more (" + n + ")" : n == 401 || n == 403 ? host + " doesn't hand it out (" + n + ")" : n == 429 ? host + " wants fewer requests right now (429)" : host + " answered with error " + n;
        }

        static string Text(string url, string from, CancelToken ct)
        {
            byte[] b = Bytes(url, from, -1, -1, 30000000, ct);
            return b == null ? null : Encoding.UTF8.GetString(b);
        }

        static byte[] Bytes(string url, string from, long at, long size, long most, CancelToken ct)
        {
            HttpWebRequest req = Ask(url, from);
            if (at >= 0) req.AddRange(at, at + size - 1);
            Action abort = delegate { try { req.Abort(); } catch (Exception) { } };
            ct.Register(abort);
            try
            {
                using (HttpWebResponse r = (HttpWebResponse)req.GetResponse())
                using (Stream s = r.GetResponseStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[1 << 16];
                    for (int n; (n = s.Read(buf, 0, buf.Length)) > 0; ) { ms.Write(buf, 0, n); if (ms.Length > most) return null; }
                    byte[] all = ms.ToArray();
                    if (at < 0 || r.StatusCode == HttpStatusCode.PartialContent || all.LongLength <= size) return all;
                    byte[] part = new byte[Math.Min(size, all.LongLength - at)];
                    Array.Copy(all, at, part, 0, part.Length);
                    return part;
                }
            }
            catch (WebException) { return null; }
            catch (IOException) { return null; }
            finally { ct.Unregister(abort); }
        }

        static string Extension(string type, string url, byte[] head, int n)
        {
            Func<int, string, bool> at = delegate(int i, string s) { for (int k = 0; k < s.Length; k++) if (i + k >= n || head[i + k] != s[k]) return false; return true; };
            string t = (type ?? "").ToLowerInvariant();
            if (n > 3 && head[0] == 0xFF && head[1] == 0xD8) return ".jpg";
            if (at(1, "PNG")) return ".png";
            if (at(0, "GIF8")) return ".gif";
            if (at(0, "RIFF") && at(8, "WEBP")) return ".webp";
            if (at(0, "RIFF") && at(8, "WAVE")) return ".wav";
            if (at(0, "RIFF") && at(8, "AVI ")) return ".avi";
            if (at(4, "ftypavif") || at(4, "ftypavis")) return ".avif";
            if (at(4, "ftyphei") || at(4, "ftypmif")) return ".heic";
            if (at(4, "ftypM4A")) return ".m4a";
            if (at(4, "ftypqt")) return ".mov";
            if (at(4, "ftyp") || at(4, "moov")) return t.StartsWith("audio/", StringComparison.Ordinal) ? ".m4a" : ".mp4";
            if (n > 3 && head[0] == 0x1A && head[1] == 0x45 && head[2] == 0xDF && head[3] == 0xA3) return t.Contains("matroska") ? ".mkv" : ".webm";
            if (at(0, "OggS")) return t.StartsWith("video/", StringComparison.Ordinal) ? ".ogv" : ".ogg";
            if (at(0, "ID3") || n > 1 && head[0] == 0xFF && (head[1] & 0xE6) == 0xE2) return ".mp3";
            if (at(0, "fLaC")) return ".flac";
            if (at(0, "BM") && t.StartsWith("image/", StringComparison.Ordinal)) return ".bmp";
            if (at(0, "%PDF")) return ".pdf";
            if (n > 188 && head[0] == 0x47 && head[188] == 0x47) return ".ts";
            if (at(0, "#EXTM3U")) return ".m3u8";
            string own = Path.GetExtension(Regex.Match(url, @"^[^?#]*").Value).ToLowerInvariant();
            if (own.Length > 1 && own.Length < 7 && !t.Contains("html") && !Regex.IsMatch(own, @"^\.(html?|php|aspx?|jsp|exe|msi|bat|cmd|ps1|vbs|js|scr|com|dll)$")) return own;
            return null;
        }

        static string Load(ToolContext ctx, string url, string from, string name, string label, out string file, out string page, out string text)
        {
            file = page = text = null;
            HttpWebRequest req = Ask(url, from);
            Action abort = delegate { try { req.Abort(); } catch (Exception) { } };
            ctx.Ct.Register(abort);
            string part = null;
            try
            {
                using (HttpWebResponse r = (HttpWebResponse)req.GetResponse())
                using (Stream s = r.GetResponseStream())
                {
                    page = r.ResponseUri.AbsoluteUri;
                    byte[] head = new byte[512];
                    int n = 0;
                    for (int k; n < head.Length && (k = s.Read(head, n, head.Length - n)) > 0; ) n += k;
                    string ext = Extension(r.ContentType, page, head, n), type = (r.ContentType ?? "").ToLowerInvariant();
                    if (ext == null || ext == ".m3u8" || ext == ".mpd" || type.Contains("html") && !Regex.IsMatch(ext, @"^\.(jpg|png|gif|webp|mp4|webm)$"))
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            ms.Write(head, 0, n);
                            byte[] b = new byte[1 << 16];
                            for (int k; ms.Length < 12000000 && (k = s.Read(b, 0, b.Length)) > 0; ) ms.Write(b, 0, k);
                            text = Encoding.UTF8.GetString(ms.ToArray());
                        }
                        return null;
                    }
                    Directory.CreateDirectory(Folder);
                    file = Path.Combine(Folder, name + ext);
                    part = file + ".part";
                    long all = r.ContentLength, done = n, told = 0;
                    if (all > Most) return "it is " + (all >> 20).ToString("N0", CultureInfo.InvariantCulture) + " MB, too much to load";
                    using (FileStream o = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                    {
                        o.Write(head, 0, n);
                        byte[] b = new byte[1 << 17];
                        for (int k; (k = s.Read(b, 0, b.Length)) > 0; )
                        {
                            o.Write(b, 0, k);
                            done += k;
                            if (done > Most) return "it is too much to load";
                            if (done - told > 3000000) { told = done; ctx.Ui.Phase("Getting " + label + " (" + (done >> 20) + (all > 0 ? " of " + (all >> 20) : "") + " MB)"); }
                        }
                    }
                    if (all > 0 && done < all) return "the connection broke off before it was complete";
                    if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
                    System.IO.File.Move(part, file);
                    part = null;
                    return null;
                }
            }
            catch (WebException e) { return ctx.Ct.IsCancelled ? "stopped" : Trouble(e, url); }
            catch (IOException e) { return ctx.Ct.IsCancelled ? "stopped" : e.Message; }
            finally { ctx.Ct.Unregister(abort); if (part != null) try { System.IO.File.Delete(part); } catch (IOException) { } }
        }

        static string Streamed(ToolContext ctx, WebFile f, string url, string text, string from, string name, bool onlySound, double a, double b, double must = 0)
        {
            if (text == null) text = Text(url, from, ctx.Ct);
            if (text == null) return "its video could not be loaded";
            WebStream.Lane video, sound;
            string bad = WebStream.Read(text, url, delegate(string u) { return Text(u, from, ctx.Ct); }, 1080, onlySound, out video, out sound);
            if (bad != null) return bad;
            f.Seconds = (video ?? sound).Seconds;
            if (must > 0 && Math.Abs(f.Seconds - must) > 2) return "it is another recording";
            bool part = b > a && f.Seconds > 600;
            Directory.CreateDirectory(Folder);
            string into = Path.Combine(Folder, name + (part ? "-" + (int)a + "-" + (int)Math.Ceiling(b) : "")), made, beside;
            string label = f.Title.Length > 0 ? OfficeXml.Short(f.Title, 40) : "the video";
            int told = -1;
            bad = WebStream.Save(video, sound, part ? a : 0, part ? b : -1, into, delegate(WebStream.Piece p) { return Bytes(p.Url, from, p.From, p.Size, 400000000, ctx.Ct); },
                delegate(int done, int all) { int k = done * 20 / Math.Max(1, all); if (k != told) { told = k; ctx.Ui.Phase("Getting " + label + " (" + done * 100 / Math.Max(1, all) + "%)"); } }, delegate { return ctx.Ct.IsCancelled; }, out made, out beside, out f.Shift);
            if (bad != null) return bad;
            f.File = made;
            f.Beside = beside;
            if (part) f.Until = b;
            return null;
        }

        static BrowserPane Room(ToolContext ctx)
        {
            BrowserPane p = ctx.Browser as BrowserPane;
            return p == null || !p.Available ? null : p.Studio;
        }

        static string Open(ToolContext ctx, string url, out WebPlayer player)
        {
            player = null;
            BrowserPane pane = Room(ctx);
            if (pane == null) return "it only plays on its page, and the built-in browser isn't there to open it";
            string bad = pane.OpenPlayer(url, ctx.Ct, delegate(string s) { ctx.Ui.Phase(s); }, out player);
            if (bad != null && player == null) pane.Retire();
            return bad;
        }

        static string Taken(ToolContext ctx, WebFile f, List<WebMedia> l, int nth, string page, string name, bool sound, double a, double b)
        {
            WebMedia m = nth > 0 && nth <= l.Count ? l[nth - 1] : l[0];
            if (nth == 0) foreach (WebMedia x in l) if (x.Rank > m.Rank && !x.Loop) m = x;
            if (m.Title.Length > 0) f.Title = m.Title;
            if (l.Count > 1)
            {
                StringBuilder sb = new StringBuilder("The page has ").Append(l.Count).Append(" recordings; this is number ").Append(l.IndexOf(m) + 1).Append(". The others are the same address with ");
                for (int i = 0, k = 0; i < l.Count && k < 8; i++) if (l[i] != m) { sb.Append(k++ > 0 ? ", " : "").Append('#').Append(i + 1); if (l[i].Title.Length > 0) sb.Append(" (").Append(OfficeXml.Short(l[i].Title, 40)).Append(')'); }
                f.Note = sb.Append(" at its end.").ToString();
            }
            string at, text, file, bad = null;
            if (m.Shape == "file")
            {
                bad = Load(ctx, m.Url, page, name, Called(f.Address), out file, out at, out text);
                if (bad == null && file != null) { f.File = file; return null; }
                if (text == null || !text.TrimStart().StartsWith("#EXTM3U", StringComparison.Ordinal)) return bad ?? "its video could not be loaded";
                return Streamed(ctx, f, at, text, page, name, sound, a, b);
            }
            return Streamed(ctx, f, m.Url, null, page, name, sound, a, b);
        }

        static string Shown(ToolContext ctx, WebFile f, string url, string name, string bad)
        {
            const string none = "there is no picture on that page; give the address of the picture itself";
            BrowserPane pane = Room(ctx);
            if (pane == null) return bad ?? none;
            string raw = Path.Combine(Folder, name + ".part");
            try
            {
                ctx.Ui.Phase("Opening " + Called(f.Address));
                WebPlayer page;
                string err = pane.OpenPage(url, ctx.Ct, out page), at, p2, t2, file, type;
                if (ctx.Ct.IsCancelled) return "stopped";
                if (err != null) return bad ?? err;
                at = page.Type.StartsWith("image/", StringComparison.Ordinal) ? url : PageMedia.Picture(page.Html, url);
                if (at == null) return bad ?? none;
                if (f.Title.Length == 0) f.Title = PageMedia.TitleOf(page.Html);
                if (at != url)
                {
                    err = Load(ctx, at, url, name, "a picture", out file, out p2, out t2);
                    if (err == "stopped") return err;
                    if (err == null && file != null) { f.File = file; return null; }
                }
                Directory.CreateDirectory(Folder);
                err = pane.Fetch(at, raw, ctx.Ct, out type);
                if (err != null) return err == "stopped" ? err : bad ?? err;
                byte[] head = new byte[512];
                int n;
                using (FileStream s = System.IO.File.OpenRead(raw)) n = s.Read(head, 0, head.Length);
                string ext = Extension(type, at, head, n);
                if (ext == null || !Regex.IsMatch(ext, @"^\.(jpe?g|png|gif|webp|avif|heic|bmp)$")) return bad ?? none;
                f.File = Path.Combine(Folder, name + ext);
                if (System.IO.File.Exists(f.File)) System.IO.File.Delete(f.File);
                System.IO.File.Move(raw, f.File);
                return null;
            }
            catch (IOException e) { return e.Message; }
            finally { pane.Retire(); try { System.IO.File.Delete(raw); } catch (IOException) { } }
        }

        static string Whole(ToolContext ctx, WebFile f, string address, string kind, double a, double b, out WebPlayer player)
        {
            player = null;
            int nth;
            string url = Clean(address, out nth), key = kind + "|" + address.Trim(), name = Name("", url, key), page, text, file, at, t2;
            bool sound = kind == "sound", picture = kind == "picture";
            ctx.Ui.Phase("Getting " + Called(address));
            string bad = Load(ctx, url, null, name, Called(address), out file, out page, out text);
            if (bad == "stopped") return bad;
            if (bad == null && file != null) { f.File = file; return null; }
            if (text != null)
            {
                f.Page = page;
                f.Title = PageMedia.TitleOf(text);
                name = Name(f.Title, url, key);
                string head = text.TrimStart('\uFEFF', ' ', '\r', '\n');
                if (Regex.IsMatch(head.Substring(0, Math.Min(400, head.Length)), @"^#EXTM3U|<MPD\b")) return Streamed(ctx, f, page, text, null, name, sound, a, b);
                if (picture)
                {
                    string shown = PageMedia.Picture(text, page);
                    if (shown != null) bad = Load(ctx, shown, page, name, "a picture", out file, out at, out t2);
                    if (bad == null && file != null) { f.File = file; return null; }
                    if (bad == "stopped") return bad;
                }
                else
                {
                    List<WebMedia> l = PageMedia.Recordings(text, page, sound);
                    if (l.Count > 0)
                    {
                        bad = Taken(ctx, f, l, nth, page, name, sound, a, b);
                        if (bad == null || bad == "stopped" || bad == WebStream.Live) return bad;
                    }
                    else if (nth > 1) return "there is no recording number " + nth + " on that page";
                }
            }
            if (picture) return Shown(ctx, f, url, name, bad);
            if (ctx.Ct.IsCancelled) return "stopped";
            ctx.Ui.Phase("Opening " + Called(address));
            string none = Open(ctx, url, out player);
            if (none != null && player == null) return none == "there is no video on that page" && bad != null ? bad : none;
            if (player.Title.Length > 0 && f.Title.Length == 0) f.Title = player.Title;
            f.Title = Regex.Replace(f.Title, @"^\(\d+\)\s*|\s+-\s+YouTube$", "");
            f.Seconds = player.Seconds;
            name = Name(f.Title, url, key);
            bad = "";
            if (player.Source.Length > 0)
            {
                bad = player.Shape == "file" ? Load(ctx, player.Source, url, name, Called(address), out file, out at, out t2) : Streamed(ctx, f, player.Source, null, url, name, sound, a, b);
                if (bad == null && player.Shape == "file") f.File = file;
            }
            else if (player.Html.Length > 0)
            {
                List<WebMedia> l = PageMedia.Recordings(player.Html, url, sound);
                l.RemoveAll(delegate(WebMedia m) { return m.Shape == "file"; });
                for (int i = 0; i < l.Count && i < 4 && f.File == null && bad != "stopped"; i++) bad = Streamed(ctx, f, l[i].Url, null, url, name, sound, a, b, player.Seconds);
            }
            if (none != null && f.File == null && bad != "stopped") bad = none;
            if (none != null) { player.Close(); player = null; return bad; }
            if (bad == "stopped" || bad == null && f.File != null) { player.Close(); player = null; return bad; }
            f.Seconds = player.Seconds;
            f.Player = true;
            return null;
        }

        static readonly int Crew = Math.Max(2, Math.Min(4, Environment.ProcessorCount / 3));
        static readonly Semaphore seats = new Semaphore(Crew, Crew);
        static int strikes;

        static string All(ToolContext ctx, WebFile f, WebPlayer player, string address, string url, string kind, List<double[]> runs)
        {
            runs.Sort(delegate(double[] x, double[] y) { return (y[1] - y[0]).CompareTo(x[1] - x[0]); });
            string[] told = new string[runs.Count];
            bool[] done = new bool[runs.Count];
            int next = -1, beside = 0;
            double rest = 0;
            foreach (double[] r in runs) rest += r[1] - r[0] + 3;
            Action<WebPlayer, bool> work = delegate(WebPlayer p, bool helps)
            {
                while (!ctx.Ct.IsCancelled && !(helps && Thread.VolatileRead(ref strikes) > 1))
                {
                    int i = Interlocked.Increment(ref next);
                    if (i >= runs.Count) return;
                    WebFile part;
                    string slot = Slot(kind, address, runs[i][0], runs[i][1]);
                    told[i] = Played(ctx, f, p, runs[i][0], runs[i][1], slot, out part, Thread.VolatileRead(ref beside) > 0);
                    if (told[i] == null) { Remember(slot, part); done[i] = true; continue; }
                    if (told[i] == BrowserPane.Crowded) Interlocked.Increment(ref strikes);
                    else if (helps) return;
                }
            };
            while (!seats.WaitOne(300)) if (ctx.Ct.IsCancelled) return "stopped";
            List<Thread> more = new List<Thread>();
            try
            {
                int extra = strikes > 1 ? 0 : Math.Min(runs.Count - 1, rest > 60 ? 3 : rest > 32 ? 2 : rest > 16 ? 1 : 0);
                for (int k = 0; k < extra && seats.WaitOne(0); k++)
                {
                    Interlocked.Increment(ref beside);
                    Thread t = new Thread(delegate()
                    {
                        WebPlayer own = null;
                        try { if (Open(ctx, url, out own) == null && own != null && Math.Abs(own.Seconds - player.Seconds) < 1.5) work(own, true); }
                        catch (Exception) { }
                        finally
                        {
                            if (own != null) try { own.Close(); } catch (Exception) { }
                            Interlocked.Decrement(ref beside);
                            seats.Release();
                        }
                    });
                    t.IsBackground = true;
                    t.Start();
                    more.Add(t);
                }
                work(player, false);
                foreach (Thread t in more) t.Join();
                for (int i = 0; i < runs.Count; i++)
                {
                    if (done[i]) continue;
                    if (ctx.Ct.IsCancelled) return "stopped";
                    if (told[i] != null && told[i] != BrowserPane.Crowded && more.Count == 0) return told[i];
                    WebFile part;
                    string slot = Slot(kind, address, runs[i][0], runs[i][1]), bad = Played(ctx, f, player, runs[i][0], runs[i][1], slot, out part, false);
                    if (bad != null) return bad;
                    Remember(slot, part);
                }
                return null;
            }
            finally { seats.Release(); }
        }

        static string Played(ToolContext ctx, WebFile whole, WebPlayer player, double a, double b, string key, out WebFile part, bool together = false)
        {
            part = null;
            if (b <= a) return "it only plays on its page, so say which part you need: from and to";
            if (a >= player.Seconds - 0.2) return "it is only " + MediaSheet.Stamp(player.Seconds) + " long";
            b = Math.Min(b, player.Seconds);
            if (b - a > 600) return "it only plays on its page and is recorded while it plays, so take at most ten minutes of it at a time";
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, Name(whole.Title, player.Url, key)), raw = file + ".rec";
            double begins;
            bool mp4;
            ctx.Ui.Phase("Recording " + (b - a).ToString("0", CultureInfo.InvariantCulture) + " s of " + (whole.Title.Length > 0 ? OfficeXml.Short(whole.Title, 40) : "the video"));
            bool only = whole.Kind == "sound";
            string bad = player.Pane.Record(a, b, only, raw, ctx.Ct, out begins, out mp4, together);
            if (bad != null) return bad;
            string done = file + (!mp4 ? ".webm" : only ? ".m4a" : ".mp4");
            if (mp4)
            {
                double zero, first;
                bad = Mp4Join.Join(new List<string> { raw }, done, delegate { return ctx.Ct.IsCancelled; }, out zero, out first);
                if (bad == null) { try { System.IO.File.Delete(raw); } catch (IOException) { } }
            }
            if (!mp4 || bad != null) { if (System.IO.File.Exists(done)) System.IO.File.Delete(done); System.IO.File.Move(raw, done); }
            part = new WebFile { Address = whole.Address, Title = whole.Title, File = done, Shift = begins, Until = b, Asked = a, Seconds = whole.Seconds, Kind = whole.Kind };
            return null;
        }

        static string Slot(string kind, string address, double a, double b) { return kind + "|" + address.Trim() + "|" + a.ToString("0.00", CultureInfo.InvariantCulture) + "|" + b.ToString("0.00", CultureInfo.InvariantCulture); }

        static bool Here(WebFile f) { return f != null && f.File != null && System.IO.File.Exists(f.File); }

        public static WebFile Known(string address, string kind, double a, double b)
        {
            WebFile f;
            lock (gate)
            {
                if (Kept.TryGetValue(kind + "|" + address.Trim(), out f) && Here(f) && (f.Until < 0 || a >= f.Begins - 0.05 && b > a && b <= f.Until + 0.3)) return f;
                if (known.TryGetValue(Slot(kind, address, a, b), out f) && Here(f)) return f;
                foreach (KeyValuePair<string, WebFile> k in known) if (k.Value.Address == address.Trim() && k.Value.Kind == kind && k.Value.Until > 0 && Here(k.Value) && b > a && a >= k.Value.Begins - 0.05 && b <= k.Value.Until + 0.05) return k.Value;
            }
            return null;
        }

        public static WebFile Longest(string address, string kind, double from)
        {
            WebFile best = null;
            double far = from;
            lock (gate)
                foreach (WebFile f in Kept.Values)
                {
                    if (f.Address != address.Trim() || f.Kind != kind || !Here(f)) continue;
                    double to = f.Until < 0 ? double.MaxValue : f.Until;
                    if (to <= far || f.Until > 0 && from < f.Begins - 0.05) continue;
                    best = f;
                    far = to;
                }
            return best;
        }

        public static string Get(ToolContext ctx, string address, string kind, double a, double b, out WebFile file)
        {
            List<double[]> parts = new List<double[]>();
            if (b > a) parts.Add(new[] { a, b });
            string bad = Get(ctx, address, kind, parts, null);
            file = Known(address, kind, a, b);
            if (bad == null && file == null) { WebFile f; lock (gate) Kept.TryGetValue(kind + "|" + address.Trim(), out f); file = f; }
            return bad;
        }

        public static string May(ToolContext ctx, List<string> addresses)
        {
            List<string> ask = new List<string>();
            foreach (string a in addresses)
            {
                int n;
                string url = Clean(a, out n), sent = Net.Offline && !Net.IsLocal(url) ? Net.OfflineMessage : WebAccess.ExfilCheck(ctx, url);
                if (sent != null) return sent;
                if (!Net.IsLocal(url)) ask.Add(url);
            }
            return ask.Count == 0 ? null : WebAccess.Allow(ctx, string.Join("\n", ask.ToArray()));
        }

        public static string Get(ToolContext ctx, string address, string kind, List<double[]> parts, Func<WebFile, WebPlayer, string> look, bool may = false)
        {
            string key = kind + "|" + address.Trim();
            int nth;
            string url = Clean(address, out nth);
            bool all = look == null && parts.Count > 0 && parts.TrueForAll(delegate(double[] p) { return Known(address, kind, p[0], p[1]) != null; });
            WebFile f;
            lock (gate) if (Kept.TryGetValue(key, out f) && Here(f) && f.Until < 0) all = true;
            if (all) return null;
            string no = may ? null : Allowed(ctx, url);
            if (no != null) return no;
            object mine;
            lock (gate) { if (!busy.TryGetValue(key, out mine)) busy[key] = mine = new object(); if (!tidied) { tidied = true; Tidy(); } }
            lock (mine)
            {
                lock (gate) if (known.TryGetValue(key, out f) && Here(f) && f.Until < 0) return null;
                WebFile was = f;
                WebPlayer player = null;
                try
                {
                    string bad;
                    double a = 0, b = -1;
                    if (parts.Count > 0) { a = double.MaxValue; foreach (double[] p in parts) { a = Math.Min(a, p[0]); b = Math.Max(b, p[1]); } }
                    if (was != null && was.Player) { bad = Open(ctx, url, out player); f = was; }
                    else { f = new WebFile { Address = address.Trim(), Kind = kind }; bad = Whole(ctx, f, address, kind, a, b, out player); }
                    if (bad != null) return bad;
                    Remember(key, f);
                    if (player == null) return null;
                    if (look != null) return look(f, player);
                    List<double[]> runs = new List<double[]>(), left = parts.FindAll(delegate(double[] p) { return Known(address, kind, p[0], p[1]) == null; });
                    left.Sort(delegate(double[] x, double[] y) { return x[0].CompareTo(y[0]); });
                    foreach (double[] p in left)
                    {
                        double[] last = runs.Count == 0 ? null : runs[runs.Count - 1];
                        if (last != null && p[0] - last[1] < 6 && Math.Max(last[1], p[1]) - last[0] <= 60) last[1] = Math.Max(last[1], p[1]); else runs.Add(new[] { p[0], p[1] });
                    }
                    if (runs.Count > 0 && (bad = All(ctx, f, player, address, url, kind, runs)) != null) return bad;
                    return parts.Count == 0 ? "it only plays on its page, so say which part you need: from and to" : null;
                }
                finally { if (player != null) player.Close(); }
            }
        }
    }
}
