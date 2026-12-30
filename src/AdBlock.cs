using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    static class AdBlock
    {
        sealed class Source { public string Name; public string[] From; public bool Own; public int Hours; }

        const string Home = "https://ublockorigin.github.io/uAssetsCDN/", Spare = "https://cdn.jsdelivr.net/gh/uBlockOrigin/uAssetsCDN@main/", Raw = "https://raw.githubusercontent.com/";

        static readonly Source[] Main =
        {
            One("filters", "filters/filters.min.txt", true, 24), One("privacy", "filters/privacy.min.txt", true, 24), One("quick-fixes", "filters/quick-fixes.min.txt", true, 8), One("unbreak", "filters/unbreak.min.txt", true, 24),
            One("easylist", "thirdparties/easylist.txt", false, 72), One("easyprivacy", "thirdparties/easyprivacy.txt", false, 72),
            new Source { Name = "suffixes", From = new[] { "https://publicsuffix.org/list/public_suffix_list.dat", Raw + "publicsuffix/list/main/public_suffix_list.dat" }, Hours = 24 * 14 }
        };

        static readonly string[][] Lands =
        {
            new[] { "fi", Raw + "finnish-easylist-addition/finnish-easylist-addition/gh-pages/Finland_adb.txt" }, new[] { "sv", Raw + "lassekongo83/Frellwits-filter-lists/master/Frellwits-Swedish-Filter.txt" },
            new[] { "nb nn no da is", Raw + "DandelionSprout/adfilt/master/NorwegianList.txt" }, new[] { "de lb", "https://easylist.to/easylistgermany/easylistgermany.txt" }, new[] { "fr oc", "https://filters.adtidy.org/extension/ublock/filters/16.txt" },
            new[] { "nl fy af", "https://filters.adtidy.org/extension/ublock/filters/8.txt" }, new[] { "es ca eu gl", "https://easylist-downloads.adblockplus.org/easylistspanish.txt" }, new[] { "pt", "https://filters.adtidy.org/extension/ublock/filters/9.txt" },
            new[] { "it", "https://easylist-downloads.adblockplus.org/easylistitaly.txt" }, new[] { "pl", Raw + "MajkiIT/polish-ads-filter/master/polish-adblock-filters/adblock.txt" }, new[] { "cs sk", Raw + "tomasko126/easylistczechandslovak/master/filters.txt" },
            new[] { "et", "https://ubo-et.lepik.io/list.txt" }, new[] { "lv", Raw + "Latvian-List/adblock-latvian/master/lists/latvian-list.txt" }, new[] { "lt", Raw + "EasyList-Lithuania/easylist_lithuania/master/easylistlithuania.txt" },
            new[] { "ru be", Raw + "easylist/ruadlist/master/RuAdList-uBO.txt" }, new[] { "uk", "https://filters.adtidy.org/extension/ublock/filters/23.txt" }, new[] { "hu", "https://cdn.jsdelivr.net/gh/hufilter/hufilter@gh-pages/hufilter-ublock.txt" },
            new[] { "ro", Raw + "tcptomato/ROad-Block/master/road-block-filters-light.txt" }, new[] { "bg", "https://stanev.org/abp/adblock_bg.txt" }, new[] { "el", "https://www.void.gr/kargig/void-gr-filters.txt" }, new[] { "tr", "https://filters.adtidy.org/extension/ublock/filters/13.txt" },
            new[] { "ja", "https://filters.adtidy.org/extension/ublock/filters/7.txt" }, new[] { "zh", "https://filters.adtidy.org/extension/ublock/filters/224.txt" }, new[] { "ar", "https://easylist-downloads.adblockplus.org/Liste_AR.txt" }, new[] { "he", Raw + "easylist/EasyListHebrew/master/EasyListHebrew.txt" },
            new[] { "vi", Raw + "abpvn/abpvn/master/filter/abpvn_ublock.txt" }, new[] { "id ms", Raw + "ABPindo/indonesianadblockrules/master/subscriptions/abpindo.txt" }, new[] { "hr sr bs", Raw + "DandelionSprout/adfilt/master/SerboCroatianList.txt" }, new[] { "sl", Raw + "betterwebleon/slovenian-list/master/filters.txt" }
        };

        static Source One(string name, string path, bool own, int hours) { return new Source { Name = name, From = new[] { Home + path, Spare + path }, Own = own, Hours = hours }; }

        public static bool On = true;
        static readonly HashSet<string> open = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static AdRules rules;
        static int busy;
        static DateTime looked;
        public static event Action Changed;

        public static string Folder { get { return Path.Combine(Program.DataDir, "Ad lists"); } }

        public static AdRules Rules { get { return On ? rules : null; } }

        public static string Open
        {
            get { lock (open) { List<string> l = new List<string>(open); l.Sort(StringComparer.Ordinal); return string.Join(",", l.ToArray()); } }
            set { lock (open) { open.Clear(); foreach (string s in (value ?? "").Split(',')) if (s.Trim().Length > 0) open.Add(s.Trim()); } }
        }

        public static string Site(string host) { AdRules r = rules; return r == null ? host ?? "" : r.Of(host).Site; }
        public static bool Allowed(string host) { string s = Site(host); lock (open) return s.Length > 0 && open.Contains(s); }
        public static void Allow(string host, bool yes) { string s = Site(host); if (s.Length == 0) return; lock (open) { if (yes) open.Add(s); else open.Remove(s); } if (Changed != null) Changed(); }

        static List<Source> Wanted()
        {
            List<Source> l = new List<Source>(Main);
            HashSet<string> tongues = new HashSet<string> { CultureInfo.InstalledUICulture.TwoLetterISOLanguageName, CultureInfo.CurrentCulture.TwoLetterISOLanguageName, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName };
            try
            {
                string land = RegionInfo.CurrentRegion.TwoLetterISORegionName;
                foreach (CultureInfo c in CultureInfo.GetCultures(CultureTypes.SpecificCultures)) if (c.Name.EndsWith("-" + land, StringComparison.Ordinal)) { if (Array.Exists(Lands, delegate(string[] x) { return Array.IndexOf(x[0].Split(' '), c.TwoLetterISOLanguageName) >= 0; })) { tongues.Add(c.TwoLetterISOLanguageName); break; } }
            }
            catch (ArgumentException) { }
            foreach (string[] x in Lands) if (Array.Exists(x[0].Split(' '), tongues.Contains)) l.Add(new Source { Name = "land-" + x[0].Split(' ')[0], From = new[] { x[1] }, Hours = 96 });
            return l;
        }

        public static void Start()
        {
            if (!On || (DateTime.UtcNow - looked).TotalHours < 1 || Interlocked.Exchange(ref busy, 1) == 1) return;
            looked = DateTime.UtcNow;
            Thread t = new Thread(delegate()
            {
                try
                {
                    List<Source> l = Wanted();
                    if (rules == null) Build(l);
                    if (Fetch(l) || rules == null) Build(l);
                }
                catch (Exception e) { Program.LogError(e); }
                finally { busy = 0; }
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Name = "Ad lists";
            t.Start();
        }

        static string Place(Source s) { return Path.Combine(Folder, s.Name + ".txt"); }

        static void Build(List<Source> l)
        {
            List<KeyValuePair<string, bool>> texts = new List<KeyValuePair<string, bool>>();
            string ends = null;
            bool all = true;
            foreach (Source s in l)
            {
                string f = Place(s), text = File.Exists(f) ? File.ReadAllText(f) : null;
                if (text == null) { if (!s.Name.StartsWith("land-", StringComparison.Ordinal) && s.Name != "suffixes") all = false; continue; }
                if (s.Name == "suffixes") ends = text; else texts.Add(new KeyValuePair<string, bool>(text, s.Own));
            }
            if (!all || texts.Count == 0) return;
            AdRules r = new AdRules(new Suffixes(ends));
            r.Read(texts);
            if (r.Count > 1000) rules = r;
        }

        static bool Fetch(List<Source> l)
        {
            bool fresh = false;
            foreach (Source s in l)
            {
                string f = Place(s);
                bool have = File.Exists(f);
                if (have && (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalHours < s.Hours) continue;
                foreach (string url in s.From)
                {
                    string mark = f + ".tag", tag = have && File.Exists(mark) ? File.ReadAllText(mark) : "", text, newer;
                    int state = Get(url, tag.StartsWith(url + "\n", StringComparison.Ordinal) ? tag.Substring(url.Length + 1) : "", out text, out newer);
                    if (state == 304) { File.SetLastWriteTimeUtc(f, DateTime.UtcNow); break; }
                    if (state != 200 || !Sound(s, text)) continue;
                    Directory.CreateDirectory(Folder);
                    File.WriteAllText(f + ".new", text, new UTF8Encoding(false));
                    if (File.Exists(f)) File.Delete(f);
                    File.Move(f + ".new", f);
                    File.WriteAllText(mark, url + "\n" + newer);
                    fresh = true;
                    break;
                }
            }
            return fresh;
        }

        static bool Sound(Source s, string text)
        {
            if (text == null || text.Length < 2000 || text.IndexOf("<html", 0, Math.Min(2000, text.Length), StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (s.Name == "suffixes") return text.IndexOf("\nco.uk", StringComparison.Ordinal) > 0;
            return text.IndexOf("||", StringComparison.Ordinal) >= 0 || text.IndexOf("##", StringComparison.Ordinal) >= 0;
        }

        static int Get(string url, string tag, out string text, out string newer)
        {
            text = newer = null;
            if (Net.Check(url, "Ad blocker lists") != null) return 0;
            try
            {
                Http.Init();
                HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url);
                q.UserAgent = "Mingent";
                q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                q.Timeout = q.ReadWriteTimeout = 60000;
                if (tag.Length > 0) q.Headers["If-None-Match"] = tag;
                using (HttpWebResponse r = (HttpWebResponse)q.GetResponse())
                using (Stream s = r.GetResponseStream())
                {
                    MemoryStream m = new MemoryStream();
                    byte[] b = new byte[65536];
                    for (int n; (n = s.Read(b, 0, b.Length)) > 0; ) { m.Write(b, 0, n); if (m.Length > 24 * 1024 * 1024) return 0; }
                    text = Encoding.UTF8.GetString(m.ToArray()).TrimStart('\ufeff');
                    newer = r.Headers["ETag"] ?? "";
                    return (int)r.StatusCode;
                }
            }
            catch (WebException e) { HttpWebResponse r = e.Response as HttpWebResponse; int c = r == null ? 0 : (int)r.StatusCode; if (r != null) r.Close(); return c; }
            catch (IOException) { return 0; }
        }
    }

    [ComImport, Guid("4bac7e9c-199e-49ed-87ed-249303acf019"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICoreWebView2DOMContentLoadedEventHandler { [PreserveSig] int Invoke(IntPtr p0, IntPtr p1); }

    [ComVisible(true)]
    class WvDomLoaded : ICoreWebView2DOMContentLoadedEventHandler
    {
        readonly Action cb;
        public WvDomLoaded(Action cb) { this.cb = cb; }
        public int Invoke(IntPtr sender, IntPtr args) { try { cb(); } catch { } return 0; }
    }

    sealed class AdView
    {
        public ICoreWebView2_4 View;
        public string Top = "", Host = "";
        public bool Off = true;
        public int Blocked, Page;
        public AdRules.Kind Spared;
        public readonly List<string> Scripts = new List<string>();
        public readonly HashSet<string> Hosts = new HashSet<string>();
        public string Mark = "m" + Guid.NewGuid().ToString("N").Substring(0, 9);
    }

    partial class BrowserPane
    {
        AdView mainAds;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FilterWithKinds(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string uri, int context, int kinds);

        [DllImport("shlwapi.dll")]
        static extern IntPtr SHCreateMemStream(byte[] data, uint size);

        static readonly Guid View22 = new Guid("db75dfc7-a857-4632-a398-6969dde26c0a");
        readonly HashSet<ICoreWebView2_4> watched = new HashSet<ICoreWebView2_4>();

        bool WatchRequests(ICoreWebView2_4 view, bool on)
        {
            if (on == watched.Contains(view)) return true;
            bool done = false;
            IntPtr plain = IntPtr.Zero, newer = IntPtr.Zero;
            try
            {
                plain = Marshal.GetIUnknownForObject(view);
                Guid id = View22;
                if (Marshal.QueryInterface(plain, ref id, out newer) >= 0 && newer != IntPtr.Zero)
                {
                    IntPtr table = Marshal.ReadIntPtr(newer), at = Marshal.ReadIntPtr(table, (on ? 123 : 124) * IntPtr.Size);
                    done = ((FilterWithKinds)Marshal.GetDelegateForFunctionPointer(at, typeof(FilterWithKinds)))(newer, "*", 0, 1) >= 0;
                }
                if (!done) done = (on ? view.AddWebResourceRequestedFilter("*", 0) : view.RemoveWebResourceRequestedFilter("*", 0)) >= 0;
            }
            catch (Exception) { done = false; }
            finally { if (newer != IntPtr.Zero) Marshal.Release(newer); if (plain != IntPtr.Zero) Marshal.Release(plain); }
            if (done) { if (on) watched.Add(view); else watched.Remove(view); }
            return done;
        }

        void WatchPages(AdView v, List<object> hold)
        {
            AdBlock.Start();
            WvDomLoaded dl = new WvDomLoaded(delegate { AdsSettled(v); });
            hold.Add(dl);
            long tok;
            IntPtr p = Marshal.GetComInterfaceForObject(dl, typeof(ICoreWebView2DOMContentLoadedEventHandler));
            try { v.View.add_DOMContentLoaded(p, out tok); } finally { Marshal.Release(p); }
            WatchRequests(v.View, AdBlock.On || Net.Offline);
        }

        static bool AdFree(string url) { return url.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !Net.IsLocal(url); }

        void AdsGoing(AdView v, string url)
        {
            foreach (string id in v.Scripts) try { v.View.RemoveScriptToExecuteOnDocumentCreated(id); } catch { }
            v.Scripts.Clear();
            v.Hosts.Clear();
            v.Top = url;
            v.Blocked = 0;
            v.Page++;
            AdBlock.Start();
            AdRules r = AdBlock.Rules;
            v.Host = AdRules.HostName(url);
            v.Off = r == null || !AdFree(url) || AdBlock.Allowed(v.Host);
            if (v.Off) return;
            v.Spared = r.Spared(url);
            if ((v.Spared & AdRules.Kind.Page) != 0) { v.Off = true; return; }
            AdsHelp(v, r, v.Host, v.Spared);
        }

        void AdsHelp(AdView v, AdRules r, string host, AdRules.Kind spared)
        {
            if (!v.Hosts.Add(host) || v.Hosts.Count > 40) return;
            string page = r.Hide.Page(r.Of(host), v.Mark, spared);
            if (page == null) return;
            int now = v.Page;
            WvScriptDone done = new WvScriptDone(delegate(int hr, string id) { if (hr < 0 || string.IsNullOrEmpty(id)) return; if (v.Page == now) v.Scripts.Add(id); else try { v.View.RemoveScriptToExecuteOnDocumentCreated(id); } catch { } });
            keep.Add(done);
            if (keep.Count > 400) keep.RemoveRange(100, 100);
            try { v.View.AddScriptToExecuteOnDocumentCreated(AdScripts.Page + "([" + page + "]);", done); } catch { }
        }

        bool AdsFrame(AdView v, string url)
        {
            AdRules r = AdBlock.Rules;
            if (v.Off || r == null || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return true;
            AdRules.Verdict j = r.Judge(url, v.Host, AdRules.Kind.Frame, "get", true);
            if (j.Block && j.Stand == null) { v.Blocked++; return false; }
            string host = AdRules.HostName(url);
            if (host != v.Host) AdsHelp(v, r, host, r.Spared(url));
            return true;
        }

        void AdsSettled(AdView v)
        {
            AdRules r = AdBlock.Rules;
            if (v.Off || r == null) return;
            string rest = r.Hide.Everywhere(r.Of(v.Host), v.Mark, v.Spared);
            WvScriptDone done = new WvScriptDone(delegate(int hr, string json) { });
            keep.Add(done);
            if (rest != null) try { v.View.ExecuteScript(rest, done); } catch { }
            int now = v.Page;
            foreach (int wait in new[] { 2500, 7000 })
            {
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = wait };
                t.Tick += delegate { t.Stop(); t.Dispose(); if (v.Page == now && !v.Off && !IsDisposed) AdsWall(v); };
                t.Start();
            }
        }

        const string Wall = @"(()=>{const re=/ad\W?block|advert\w* block|mainosten?\W?esto|annonsblock|reklameblok|werbeblocker|bloqueur de pub|bloqueador(es)? de (anuncios|publicidad)|bloqueo de (anuncios|publicidad)|blocco (degli annunci|della pubblicit)|\u5e83\u544a\u30d6\u30ed\u30c3\u30af|\u5e7f\u544a\u62e6\u622a/i,W=innerWidth,H=innerHeight,e=document.elementsFromPoint(W/2,H/2);
for(const n of e){for(let p=n;p&&p!==document.body&&p!==document.documentElement;p=p.parentElement){const s=getComputedStyle(p);if(s.position!=='fixed'&&s.position!=='absolute')continue;const r=p.getBoundingClientRect(),t=(p.innerText||'').trim();if(r.width*r.height>W*H*.12&&t.length>15&&t.length<1800&&re.test(t)&&(r.width*r.height>W*H*.6||getComputedStyle(document.body).overflowY==='hidden'||s.position==='fixed'))return 1;}}
const t=(document.body?document.body.innerText:'').trim();return t.length<900&&re.test(t)?1:0;})()";

        void AdsWall(AdView v)
        {
            int now = v.Page;
            WvScriptDone done = new WvScriptDone(delegate(int hr, string json)
            {
                if (hr < 0 || json != "1" || v.Page != now || v.Off) return;
                AdBlock.Allow(v.Host, true);
                if (Acting) AddEvent(AdBlock.Site(v.Host) + " only opens without an ad blocker, so ads are allowed there now and the page was loaded again.");
                try { v.View.Reload(); } catch { }
            });
            keep.Add(done);
            try { v.View.ExecuteScript(Wall, done); } catch { }
        }

        static AdRules.Kind AdKind(int context)
        {
            switch (context)
            {
                case 1: return AdRules.Kind.Frame;
                case 2: return AdRules.Kind.Style;
                case 3: return AdRules.Kind.Image;
                case 4: case 9: return AdRules.Kind.Media;
                case 5: return AdRules.Kind.Font;
                case 6: return AdRules.Kind.Script;
                case 7: case 8: case 10: return AdRules.Kind.Fetch;
                case 11: return AdRules.Kind.Socket;
                case 14: case 15: return AdRules.Kind.Ping;
            }
            return AdRules.Kind.Other;
        }

        bool AdsStop(AdView v, ICoreWebView2WebResourceRequestedEventArgs a, ICoreWebView2WebResourceRequest q, string url)
        {
            AdRules r = AdBlock.Rules;
            if (v.Off || r == null || url.Length < 10 || url[0] != 'h' && url[0] != 'w') return false;
            int context;
            if (a.ResourceContext(out context) < 0) return false;
            AdRules.Kind kind = AdKind(context);
            if (context == 1 && Bare(url) == Bare(v.Top)) return false;
            ICoreWebView2HttpRequestHeaders h;
            string from = null, origin = null;
            IntPtr p;
            if (q.Headers(out h) >= 0 && h != null)
            {
                if (h.GetHeader("Referer", out p) >= 0) from = WebView2Runtime.Str(p);
                if (h.GetHeader("Origin", out p) >= 0) origin = WebView2Runtime.Str(p);
            }
            string way = q.Method(out p) >= 0 ? WebView2Runtime.Str(p) : "GET", place = AdRules.HostName(!string.IsNullOrEmpty(from) ? from : origin);
            AdRules.Verdict j = r.Judge(url, place.Length > 0 ? place : v.Host, kind, way, true);
            if (!j.Block) return false;
            v.Blocked++;
            byte[] body = null;
            string mime = null, more = "";
            int code = 403;
            if (j.Stand != null || kind == AdRules.Kind.Image) { body = AdStand.For(j.Stand, kind, out mime); code = 200; }
            else if (kind == AdRules.Kind.Ping) code = 204;
            if (code == 200) more = "Content-Type: " + mime + "\r\nCache-Control: no-store\r\n" + (string.IsNullOrEmpty(origin) || origin == "null" ? "Access-Control-Allow-Origin: *" : "Access-Control-Allow-Origin: " + origin + "\r\nAccess-Control-Allow-Credentials: true");
            IntPtr s = body == null || body.Length == 0 ? IntPtr.Zero : SHCreateMemStream(body, (uint)body.Length), answer = IntPtr.Zero;
            try
            {
                if (env.CreateWebResourceResponse(s, code, code == 200 ? "OK" : code == 204 ? "No Content" : "Blocked", more, out answer) < 0 || answer == IntPtr.Zero) return false;
                a.SetResponse(answer);
            }
            finally { if (answer != IntPtr.Zero) Marshal.Release(answer); if (s != IntPtr.Zero) Marshal.Release(s); }
            return true;
        }

        static string Bare(string url) { int i = url.IndexOf('#'); return (i < 0 ? url : url.Substring(0, i)).TrimEnd('/'); }

        bool? AdsHere { get { return mainAds == null || !AdBlock.On || AdBlock.Rules == null || !AdFree(mainAds.Top) ? (bool?)null : !AdBlock.Allowed(mainAds.Host); } }

        void AdsToggle()
        {
            if (mainAds == null || mainAds.Host.Length == 0) return;
            AdBlock.Allow(mainAds.Host, !AdBlock.Allowed(mainAds.Host));
            try { wv.Reload(); } catch { }
        }

        public void ApplyAds()
        {
            if (AdBlock.On) AdBlock.Start();
            if (wv != null) WatchRequests(wv, AdBlock.On || Net.Offline);
            foreach (BrowserPopup bp in popups) if (bp.View != null) WatchRequests(bp.View, AdBlock.On || Net.Offline);
        }
    }
}
