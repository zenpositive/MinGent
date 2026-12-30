using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class WebShow
    {
        internal static string Pics = "https://www.bing.com/images/async?mmasync=1&count=35&first=1&q=", Films = "https://www.bing.com/videos/asyncv2?async=content&count=35&first=1&q=", Duck = "https://duckduckgo.com/";
        static readonly Regex Marked = new Regex(@"(^|\.)(alamy|shutterstock|gettyimages|istockphoto|dreamstime|123rf|depositphotos|bigstockphoto|agefotostock|vectorstock|canstockphoto|stock\.adobe|pond5)\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Regex Generated = new Regex(@"\bA\.?I\.?[ -]?(?:generated|images?|photos?|pictures?|art|illustrations?|prompts?)\b|\bgenerat(?:ed|ive) (?:by|with|with the help of )?\s*AI\b|\bgenerative AI\b|\bmidjourney\b|stable diffusion|\bdall[ -]?e\b|\bprompt\b.{0,20}\bAI\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Machine = new Regex(@"(^|\.)(stockcake\.com|lexica\.art|openart\.ai|playground\.com|nightcafe\.studio|craiyon\.com|prompthero\.com|pixexid\.com|artbreeder\.com|easy-peasy\.ai|deepai\.org|civitai\.com|seaart\.ai|tensor\.art|aiphotoz?\.\w+|imagine\.art|dreamstudio\.ai)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string HostOf(string url)
        {
            Uri u;
            string h = Uri.TryCreate(url ?? "", UriKind.Absolute, out u) ? u.Host : "";
            return h.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? h.Substring(4) : h;
        }

        static string Plain(string s) { return Regex.Replace(WebUtility.HtmlDecode(s ?? ""), @"[\s\uE000\uE001]+", " ").Trim(); }

        static object Packed(string s) { return Json.TryParse(WebUtility.HtmlDecode(s)); }

        internal static List<FoundPicture> ReadPictures(string html)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            foreach (Match m in Regex.Matches(html ?? "", "class=\"iusc\"[^>]*?\\sm=\"([^\"]+)\"([^>]*)>"))
            {
                object o = Packed(m.Groups[1].Value);
                string full = Json.Str(o, "murl") ?? "", page = Json.Str(o, "purl") ?? "";
                if (!Material.Is(full)) continue;
                Match h = Regex.Match(m.Groups[2].Value, @"exph=(\d+)"), w = Regex.Match(m.Groups[2].Value, @"expw=(\d+)");
                l.Add(new FoundPicture { Title = Plain(Json.Str(o, "t") ?? Json.Str(o, "desc")), Full = full, Page = page.Length > 0 ? page : full, Thumb = Json.Str(o, "turl") ?? full, From = HostOf(page.Length > 0 ? page : full), Width = w.Success ? int.Parse(w.Groups[1].Value) : 0, Height = h.Success ? int.Parse(h.Groups[1].Value) : 0 });
            }
            return l;
        }

        internal static List<FoundPicture> ReadFilms(string html)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            string[] parts = Regex.Split(html ?? "", "(?=mmeta=\")");
            foreach (string part in parts)
            {
                Match m = Regex.Match(part, "^mmeta=\"([^\"]+)\"");
                if (!m.Success) continue;
                object o = Packed(m.Groups[1].Value), v = Packed(Regex.Match(part, "vrhm=\"([^\"]+)\"").Groups[1].Value);
                string page = Json.Str(o, "pgurl") ?? Json.Str(o, "murl") ?? "", told = Plain(Regex.Match(part, "aria-label=\"([^\"]+)\"").Groups[1].Value);
                if (!Material.Is(page)) continue;
                FoundPicture p = new FoundPicture { Page = page, Full = page, Thumb = Regex.Replace(Json.Str(o, "turl") ?? "", @"&W=\d+&H=\d+$", ""), From = HostOf(page), Lasts = Json.Str(v, "du") ?? "", Title = Plain(Json.Str(v, "vt")) };
                Match from = Regex.Match(told, @"^(.*) from ([^\u00b7]+) \u00b7");
                if (p.Title.Length == 0 && from.Success) p.Title = from.Groups[1].Value.Trim();
                Match by = Regex.Match(told, @"uploaded by (.+?) \u00b7"), on = Regex.Match(told, @"uploaded on (.+?) \u00b7"), seen = Regex.Match(told, @"([\d.,]+[KMB]?) views");
                p.By = by.Success ? by.Groups[1].Value.Trim() : "";
                p.When = (on.Success ? on.Groups[1].Value.Trim() : "") + (seen.Success ? (on.Success ? ", " : "") + seen.Groups[1].Value + " views" : "");
                l.Add(p);
            }
            return l;
        }

        static string Raw(string url, CancelToken ct)
        {
            WebResult w = Web.Load(url, 8000, ct, false);
            return w.Error == null && w.Status == 200 ? w.Body : null;
        }

        static string Seen(string url, BrowserPane pane, CancelToken ct)
        {
            if (pane == null || !pane.Available || !WebShelf.TakePane(3, ct)) return null;
            string html, final;
            try { return WebShelf.Pane(pane).OpenSearch(url, ct, out html, out final) == null ? html : null; }
            finally { WebShelf.LeavePane(); }
        }

        static readonly Regex Kinds = new Regex(@"(?<![\p{L}\p{N}])(videos?|footage|clips?|films?|movies?|shorts?|trailers?|gameplay|watch|pictures?|photos?|photographs?|images?|pics?|hd|uhd|4k|1080p|youtube|tiktok|vimeo|official)(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static List<FoundPicture> Fitting(string q, List<FoundPicture> l)
        {
            bool off;
            if (q.IndexOf("site:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                HashSet<string> own = new HashSet<string>(Web.OnSite(q, l.ConvertAll<Web.Hit>(delegate(FoundPicture p) { return new Web.Hit { Url = p.Page }; })).ConvertAll<string>(delegate(Web.Hit h) { return h.Url; }));
                l = l.FindAll(delegate(FoundPicture p) { return own.Contains(p.Page); });
                q = Web.NoSite(q);
            }
            string bare = Kinds.Replace(q, " ");
            if (Regex.IsMatch(bare, @"\p{L}{3}")) q = bare;
            List<Web.Hit> all = l.ConvertAll<Web.Hit>(delegate(FoundPicture p) { return new Web.Hit { Title = p.Title, Snippet = p.By, Url = Kinds.Replace(p.Page + " " + p.Full, " ") }; });
            HashSet<Web.Hit> kept = new HashSet<Web.Hit>(Web.Related(q, new List<Web.Hit>(all), out off));
            List<FoundPicture> good = new List<FoundPicture>();
            for (int i = 0; i < l.Count; i++) if (kept.Contains(all[i])) good.Add(l[i]);
            return good;
        }

        static List<FoundPicture> FromDuck(string q, bool films, CancelToken ct)
        {
            List<FoundPicture> l = new List<FoundPicture>();
            if (DateTime.UtcNow < Web.DuckRest) return l;
            string at = Uri.EscapeDataString(q), kind = films ? "videos" : "images";
            DateTime from = DateTime.UtcNow;
            WebResult first = Web.Load(Duck + "?q=" + at + "&iax=" + kind + "&ia=" + kind, 5000, ct, false);
            if (first.Body == null && first.Status == 0 && (!first.Offline || (DateTime.UtcNow - from).TotalSeconds > 3) && !ct.IsCancelled) Web.DuckRest = DateTime.UtcNow.AddMinutes(20);
            string page = first.Error == null && first.Status == 200 ? first.Body : null;
            Match key = Regex.Match(page ?? "", @"vqd=[""']?([\d-]+)");
            if (!key.Success) return l;
            object got = Json.TryParse(Raw(Duck + (films ? "v.js" : "i.js") + "?l=wt-wt&o=json&q=" + at + "&vqd=" + key.Groups[1].Value + "&f=,,,&p=1", ct) ?? "");
            foreach (object o in Json.List(got, "results") ?? new List<object>())
            {
                FoundPicture p = films
                    ? new FoundPicture { Title = Plain(Json.Str(o, "title")), Page = Json.Str(o, "content") ?? "", Full = Json.Str(o, "content") ?? "", Thumb = Json.Str(o, "images", "large") ?? "", From = Json.Str(o, "publisher") ?? "", By = Plain(Json.Str(o, "uploader")), Lasts = Json.Str(o, "duration") ?? "", When = Regex.Match(Json.Str(o, "published") ?? "", @"^\d{4}-\d\d-\d\d").Value }
                    : new FoundPicture { Title = Plain(Json.Str(o, "title")), Page = Json.Str(o, "url") ?? "", Full = Json.Str(o, "image") ?? "", Thumb = Json.Str(o, "thumbnail") ?? "", From = HostOf(Json.Str(o, "url")), Width = Json.Int(o, "width"), Height = Json.Int(o, "height") };
                if (Material.Is(p.Full)) l.Add(p);
            }
            return l;
        }

        static string Since(string recent, bool films)
        {
            int minutes = recent == "day" ? 1440 : recent == "week" ? 10080 : recent == "month" ? 43200 : recent == "year" ? 525600 : 0;
            return minutes == 0 ? "" : "+filterui:" + (films ? "videoage" : "age") + "-lt" + minutes.ToString(CultureInfo.InvariantCulture);
        }

        static List<FoundPicture> Once(List<FoundPicture> l, int most)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<FoundPicture> good = new List<FoundPicture>(), last = new List<FoundPicture>(), made = new List<FoundPicture>();
            foreach (FoundPicture p in l)
            {
                if (!seen.Add(p.Full) || p.Title.Length > 12 && !seen.Add(p.From + "|" + p.Title)) continue;
                if (Marked.IsMatch(HostOf(p.Page)) || Marked.IsMatch(HostOf(p.Full))) { p.Marked = true; last.Add(p); }
                else if (Generated.IsMatch(p.Title) || Machine.IsMatch(HostOf(p.Page)) || Regex.IsMatch(p.Full, @"[/_-]ai-(?:generated|image)|generative-ai", RegexOptions.IgnoreCase)) { p.Made = true; made.Add(p); }
                else good.Add(p);
            }
            good.AddRange(made);
            good.AddRange(last);
            return good.Count > most ? good.GetRange(0, most) : good;
        }

        static DateTime shut = DateTime.MinValue;

        static bool Usable(FoundPicture p) { return !(p.Width > 0 && Math.Max(p.Width, p.Height) < 500 || Regex.IsMatch(p.Full, @"\.svg(\?|$)", RegexOptions.IgnoreCase)); }

        public static List<FoundPicture> Pictures(string q, string recent, bool photo, int most, CancelToken ct, BrowserPane pane = null, string size = null)
        {
            string at = Pics + Uri.EscapeDataString(Web.NoSite(q)), age = Since(recent, false), wide = at + "&qft=" + Uri.EscapeDataString((photo ? "+filterui:photo-photo" : "") + "+filterui:imagesize-" + (size ?? "large") + age);
            List<FoundPicture> l = new List<FoundPicture>();
            if (size != null)
            {
                if (DateTime.UtcNow > shut) l.AddRange(Fitting(q, ReadPictures(Raw(wide, ct))).FindAll(Usable));
                if (l.Count < 5 && !ct.IsCancelled) l.AddRange(Fitting(q, ReadPictures(Seen(wide, pane, ct))).FindAll(Usable));
                if (l.Count < 10 && !ct.IsCancelled) l.AddRange(Pictures(q, recent, photo, most, ct, pane));
                return Once(l, most);
            }
            if (DateTime.UtcNow > shut) l.AddRange(Fitting(q, ReadPictures(Raw(wide, ct))).FindAll(Usable));
            if (l.Count < 5 && !ct.IsCancelled)
            {
                List<FoundPicture> more = Fitting(q, ReadPictures(Seen(wide, pane, ct))).FindAll(Usable);
                if (more.Count > 4) shut = DateTime.UtcNow.AddMinutes(30);
                l.AddRange(more);
            }
            if (l.Count < 5 && !ct.IsCancelled) l.AddRange(Fitting(q, FromDuck(q, false, ct)).FindAll(Usable));
            if (l.Count < 5 && !ct.IsCancelled) l.AddRange(Fitting(q, ReadPictures(Raw(age.Length > 0 ? at + "&qft=" + Uri.EscapeDataString(age) : at, ct))).FindAll(Usable));
            return Once(l, most);
        }

        public static List<FoundPicture> Videos(string q, string recent, int most, CancelToken ct, BrowserPane pane = null)
        {
            string filter = Since(recent, true), at = Films + Uri.EscapeDataString(Web.NoSite(q)) + (filter.Length > 0 ? "&qft=" + Uri.EscapeDataString(filter) : "");
            List<FoundPicture> l = Fitting(q, ReadFilms(Raw(at, ct)));
            if (l.Count < 5 && !ct.IsCancelled) l.AddRange(Fitting(q, FromDuck(q, true, ct)));
            if (l.Count < 3 && !ct.IsCancelled) l.AddRange(Fitting(q, ReadFilms(Seen(at, pane, ct))));
            return Once(l, most);
        }
    }

    partial class WebSearchTool
    {
        ToolOutcome Seen(ToolContext ctx, List<string> queries, bool films, string recent)
        {
            List<FoundPicture> all = new List<FoundPicture>();
            HashSet<string> have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int each = Math.Max(5, 16 / queries.Count);
            List<FoundPicture>[] got = new List<FoundPicture>[queries.Count];
            List<System.Threading.Thread> lanes = new List<System.Threading.Thread>();
            for (int i = 0; i < queries.Count; i++)
            {
                int k = i;
                System.Threading.Thread t = new System.Threading.Thread(delegate()
                {
                    try { got[k] = films ? WebShow.Videos(queries[k], recent, each, ctx.Ct, ctx.Quiet as BrowserPane) : WebShow.Pictures(queries[k], recent, false, each, ctx.Ct, ctx.Quiet as BrowserPane); }
                    catch (Exception) { }
                });
                t.IsBackground = true;
                t.Start();
                lanes.Add(t);
                if (lanes.Count >= 4) { lanes[0].Join(); lanes.RemoveAt(0); }
            }
            foreach (System.Threading.Thread t in lanes) while (!t.Join(60) && !ctx.Ct.IsCancelled) { }
            if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.").Brief("Stopped");
            foreach (List<FoundPicture> l in got) if (l != null) foreach (FoundPicture p in l) if (have.Add(p.Full)) all.Add(p);
            string what = films ? "videos" : "pictures", asked = "\"" + string.Join("\", \"", queries.ToArray()) + "\"";
            if (all.Count == 0) { ToolOutcome none = ToolOutcome.Fail("No " + what + " came back for " + asked + ". Try other words, or look for them in the browser."); none.Block = "engines"; return none; }
            StringBuilder sb = new StringBuilder((films ? "Videos" : "Pictures") + " for " + asked + (ctx.Cfg.Vision ? ", numbered as on the sheet" : "") + ". Every tool that takes a file takes web:NUMBER or the address in its place.\n");
            int first = 0;
            for (int i = 0; i < all.Count; i++)
            {
                FoundPicture p = all[i];
                int n = Material.Found(p.Full, p.Title);
                if (i == 0) first = n;
                sb.Append("web:").Append(n).Append("  ").Append(OfficeXml.Short(p.Title, 90));
                if (films) sb.Append(p.Lasts.Length > 0 ? ", " + p.Lasts : "").Append(p.By.Length > 0 ? ", by " + OfficeXml.Short(p.By, 40) : "").Append(p.When.Length > 0 ? ", " + p.When : "").Append(", ").Append(p.Page);
                else sb.Append(p.Width > 0 ? ", " + p.Width + "x" + p.Height : "").Append(", ").Append(p.From).Append(p.Marked ? " (a preview with a watermark)" : p.Made ? " (made by AI)" : "");
                sb.Append('\n');
            }
            ToolOutcome o = ToolOutcome.Ok(sb.ToString().TrimEnd(), all.Count + " " + what);
            if (ctx.Cfg.Vision) using (Bitmap sheet = PictureSearch.Sheet(all, all.ConvertAll<string>(delegate(FoundPicture p) { return Material.Found(p.Full, p.Title).ToString(CultureInfo.InvariantCulture) + (films && p.Lasts.Length > 0 ? "   " + p.Lasts : ""); }), ctx.Ct)) o.Images = new List<ImageData> { ImageTools.Encode(sheet, 1560) };
            o.Untrusted = true;
            return o;
        }
    }
}
