using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class WebMedia
    {
        public string Url = "", Title = "", Shape = "file", Poster = "";
        public int Width, Height, Rank;
        public double Seconds;
        public bool Loop;
    }

    static class PageMedia
    {
        const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Tag = new Regex(@"<(video|audio|source|meta|link|img)\b([^>]*)>|</(video|audio)>", Any);
        static readonly Regex Part = new Regex(@"([a-zA-Z_:][\w:.-]*)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s""'>]+))", Any);
        static readonly Regex Loose = new Regex(@"(?:https?:)?//[^\s""'<>\\(){}|^`]+?\.(mp4|m4v|webm|mov|m3u8|mpd|mp3|m4a|ogg|opus|wav)(?:\?[^\s""'<>\\(){}|^`]*)?(?=[""'\s<>\\(){}|^`,;]|$)", Any);
        static readonly Regex Data = new Regex(@"<script[^>]+application/ld\+json[^>]*>(.*?)</script>", Any | RegexOptions.Singleline);

        static string At(string page, string rel)
        {
            Uri u;
            rel = WebUtility.HtmlDecode(rel ?? "").Trim();
            if (rel.Length == 0 || rel.StartsWith("blob:", StringComparison.OrdinalIgnoreCase) || rel.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return null;
            return Uri.TryCreate(new Uri(page), rel, out u) && (u.Scheme == "http" || u.Scheme == "https") ? u.AbsoluteUri : null;
        }

        static string ShapeOf(string url)
        {
            string p = Regex.Match(url, @"^[^?#]*").Value.ToLowerInvariant();
            return p.EndsWith(".m3u8", StringComparison.Ordinal) ? "hls" : p.EndsWith(".mpd", StringComparison.Ordinal) ? "dash" : "file";
        }

        static bool Sound(string url) { return Regex.IsMatch(url, @"\.(mp3|m4a|ogg|opus|wav|aac|flac)(\?|$)", Any); }

        static string Family(string url)
        {
            string s = Regex.Match(url, @"^[^?#]*").Value.ToLowerInvariant();
            int cut = s.LastIndexOf('/');
            string file = Regex.Replace(s.Substring(cut + 1), @"\.(mp4|m4v|webm|mov|m3u8|mpd|mp3|m4a|ogg|opus|wav)$", "");
            if (Regex.IsMatch(s, @"\.(m3u8|mpd)$")) file = "";
            return s.Substring(0, cut + 1) + Regex.Replace(file, @"(?:^|[._-])(?:\d{3,4}(?:p\d*|x\d{3,4})?|hd|sd|low|high|max|mobile|desktop|full|small|large|medium|h264|av1|vp9|hevc)(?=$|[._-])", "");
        }

        static int Tall(string url)
        {
            string file = Regex.Match(url, @"[^/?#]*(?=[?#]|$)").Value;
            Match m = Regex.Match(url, @"(?<![0-9a-z])(2160|1440|1080|720|576|540|480|432|360|270|240)(?:p\d*)?(?![0-9])", Any);
            if (m.Success) return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            m = Regex.Match(file, @"(\d{3,4})x(\d{3,4})");
            return m.Success ? Math.Min(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) : 0;
        }

        static int Worth(WebMedia m)
        {
            int tall = m.Height > 0 ? m.Height : Tall(m.Url);
            int size = tall == 0 ? 500 : tall <= 1080 ? tall : 1000 - tall / 20;
            return (m.Shape == "file" ? Regex.IsMatch(m.Url, @"\.(webm)(\?|$)", Any) ? 3000 : 4000 : m.Shape == "hls" ? 2000 : 1000) + size;
        }

        static double Lasts(string iso)
        {
            Match m = Regex.Match(iso ?? "", @"^P(?:(\d+)D)?T?(?:(\d+)H)?(?:(\d+)M)?(?:([\d.]+)S)?$", Any);
            if (!m.Success) return 0;
            Func<int, double> n = delegate(int g) { double d; return double.TryParse(m.Groups[g].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; };
            return n(1) * 86400 + n(2) * 3600 + n(3) * 60 + n(4);
        }

        static void Told(object o, string page, bool pictures, List<WebMedia> into, int depth)
        {
            List<object> l = o as List<object>;
            if (depth > 12) return;
            if (l != null) { foreach (object x in l) Told(x, page, pictures, into, depth + 1); return; }
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d == null) return;
            string type = Json.Str(d, "@type") ?? "";
            if (type.Length == 0 && Json.List(d, "@type") != null) foreach (object t in Json.List(d, "@type")) type += " " + t;
            if (!pictures && (type.Contains("VideoObject") || type.Contains("AudioObject")) || pictures && type.Contains("ImageObject"))
            {
                string url = At(page, Json.Str(d, "contentUrl") ?? (pictures ? Json.Str(d, "url") : null));
                if (url != null) into.Add(new WebMedia { Url = url, Title = WebUtility.HtmlDecode(Json.Str(d, "name") ?? Json.Str(d, "caption") ?? ""), Seconds = Lasts(Json.Str(d, "duration")), Shape = pictures ? "picture" : ShapeOf(url), Rank = 3 });
            }
            foreach (object v in d.Values) if (v is Dictionary<string, object> || v is List<object>) Told(v, page, pictures, into, depth + 1);
        }

        static Dictionary<string, string> Parts(string s)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Part.Matches(s)) if (!d.ContainsKey(m.Groups[1].Value)) d[m.Groups[1].Value] = m.Groups[2].Value + m.Groups[3].Value + m.Groups[4].Value;
            return d;
        }

        static string Of(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v : ""; }

        static int Whole(string s) { int n; return int.TryParse(Regex.Match(s ?? "", @"^\s*\d+").Value.Trim(), out n) ? n : 0; }

        public static List<WebMedia> Recordings(string html, string page, bool sound)
        {
            List<WebMedia> l = new List<WebMedia>();
            foreach (Match m in Data.Matches(html)) Told(Json.TryParse(m.Groups[1].Value.Trim()), page, false, l, 0);
            WebMedia open = null;
            int og = 0, shown = 3;
            foreach (Match m in Tag.Matches(html))
            {
                string kind = m.Groups[1].Value.ToLowerInvariant();
                Dictionary<string, string> p = Parts(m.Groups[2].Value);
                if (kind.Length == 0) { open = null; continue; }
                if (kind == "meta")
                {
                    string name = (Of(p, "property") + Of(p, "name") + Of(p, "itemprop")).ToLowerInvariant(), v = Of(p, "content");
                    if (Regex.IsMatch(name, "^(og:video(:secure_url|:url)?|twitter:player:stream|contenturl|og:audio(:secure_url|:url)?)$"))
                    {
                        string url = At(page, v);
                        if (url != null && (Loose.IsMatch(url) || Regex.IsMatch(Of(p, "type"), "^video/"))) { l.Add(new WebMedia { Url = url, Shape = ShapeOf(url), Rank = 4 }); og = l.Count; }
                    }
                    else if (name == "og:video:height" && og > 0) l[og - 1].Height = Whole(v);
                    continue;
                }
                if (kind != "video" && kind != "audio" && kind != "source") continue;
                if (kind == "source" && Regex.IsMatch(Of(p, "type"), "^image/", Any)) continue;
                string src = At(page, Of(p, "src").Length > 0 ? Of(p, "src") : Of(p, "data-src"));
                if (kind != "source") shown = Regex.IsMatch(m.Groups[2].Value, @"\bloop\b", Any) && !Regex.IsMatch(m.Groups[2].Value, @"\bcontrols\b", Any) ? 0 : 3;
                if (kind != "source") open = new WebMedia { Poster = At(page, Of(p, "poster")) ?? "", Height = Whole(Of(p, "height")), Title = WebUtility.HtmlDecode(Of(p, "title") + (Of(p, "title").Length == 0 ? Of(p, "aria-label") : "")) };
                if (src == null || kind == "source" && open == null && !Loose.IsMatch(src)) continue;
                string type = Of(p, "type").ToLowerInvariant();
                l.Add(new WebMedia { Url = src, Shape = type.Contains("mpegurl") ? "hls" : type.Contains("dash") ? "dash" : ShapeOf(src), Poster = open == null ? "" : open.Poster, Title = open == null ? "" : open.Title, Height = Whole(Of(p, "size")) > 0 ? Whole(Of(p, "size")) : Whole(Of(p, "res")), Rank = shown, Loop = shown == 0 });
            }
            string plain = html.Replace("\\/", "/").Replace("\\u002F", "/").Replace("\\u002f", "/").Replace("\\u0026", "&");
            plain = WebUtility.HtmlDecode(WebUtility.HtmlDecode(plain)).Replace("\\/", "/").Replace("\\u0026", "&");
            foreach (Match m in Loose.Matches(plain))
            {
                string url = At(page, m.Value);
                if (url != null) l.Add(new WebMedia { Url = url, Shape = ShapeOf(url), Rank = 1 });
            }
            l.RemoveAll(delegate(WebMedia m) { return Sound(m.Url) != sound && !(sound && !l.Exists(delegate(WebMedia x) { return Sound(x.Url); })); });
            List<WebMedia> kept = new List<WebMedia>();
            Dictionary<string, WebMedia> best = new Dictionary<string, WebMedia>();
            foreach (WebMedia m in l)
            {
                string f = Family(m.Url);
                WebMedia was;
                if (!best.TryGetValue(f, out was)) { best[f] = m; kept.Add(m); continue; }
                if (was.Title.Length == 0) was.Title = m.Title;
                if (m.Title.Length == 0) m.Title = was.Title;
                if (was.Seconds <= 0) was.Seconds = m.Seconds; else if (m.Seconds <= 0) m.Seconds = was.Seconds;
                int rank = Math.Max(was.Rank, m.Rank);
                bool loop = was.Loop || m.Loop;
                if (Worth(m) > Worth(was)) { kept[kept.IndexOf(was)] = m; best[f] = m; was = m; }
                was.Rank = rank;
                was.Loop = loop;
            }
            if (kept.Exists(delegate(WebMedia m) { return !m.Loop; })) { List<WebMedia> last = kept.FindAll(delegate(WebMedia m) { return m.Loop; }); kept.RemoveAll(delegate(WebMedia m) { return m.Loop; }); kept.AddRange(last); }
            return kept;
        }

        public static string Picture(string html, string page)
        {
            string shared = null, big = null;
            int most = 0;
            foreach (Match m in Tag.Matches(html))
            {
                string kind = m.Groups[1].Value.ToLowerInvariant();
                Dictionary<string, string> p = Parts(m.Groups[2].Value);
                if (kind == "meta" && shared == null && Regex.IsMatch(Of(p, "property") + Of(p, "name"), "^(og:image(:secure_url|:url)?|twitter:image(:src)?)$", Any)) shared = At(page, Of(p, "content"));
                if (kind == "link" && shared == null && Of(p, "rel").Equals("image_src", StringComparison.OrdinalIgnoreCase)) shared = At(page, Of(p, "href"));
                if (kind != "img") continue;
                string src = At(page, Of(p, "src").Length > 0 ? Of(p, "src") : Of(p, "data-src"));
                int size = Math.Max(1, Whole(Of(p, "width"))) * Math.Max(1, Whole(Of(p, "height")));
                foreach (Match s in Regex.Matches(WebUtility.HtmlDecode(Of(p, "srcset")), @"(\S+)\s+(\d{3,5})w")) { int w = int.Parse(s.Groups[2].Value, CultureInfo.InvariantCulture); if (w * w / 2 > size) { size = w * w / 2; src = At(page, s.Groups[1].Value) ?? src; } }
                if (src != null && size > most && !Regex.IsMatch(src, @"\.svg(\?|$)|sprite|logo|avatar|icon", Any)) { most = size; big = src; }
            }
            if (shared != null && Regex.IsMatch(shared, "logo|default[-_]?(share|image|og)|placeholder", Any) && big != null) return big;
            return shared ?? big;
        }

        public static string TitleOf(string html)
        {
            Match m = Regex.Match(html, @"<meta[^>]+(?:property|name)=[""']og:title[""'][^>]+content=[""']([^""']+)[""']", Any);
            if (!m.Success) m = Regex.Match(html, @"<title[^>]*>([^<]+)</title>", Any);
            return m.Success ? Regex.Replace(WebUtility.HtmlDecode(m.Groups[1].Value), @"\s+", " ").Trim() : "";
        }
    }
}
