using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class WebNear
    {
        public sealed class Link { public string Url = "", Text = ""; public double Fit; public bool Same; }

        static readonly HashSet<string> Empty = new HashSet<string>(StringComparer.Ordinal) { "index", "html", "htm", "php", "aspx", "www", "http", "https", "the", "and", "for", "ja", "en", "fi", "sv", "de", "fr", "es", "us", "com", "page", "node", "id", "ref", "utm" };

        public static string Flat(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c == '\u00f8' ? 'o' : c == '\u0142' ? 'l' : c == '\u00df' ? 's' : c));
            return sb.ToString();
        }

        static string Open(string s) { try { return Uri.UnescapeDataString((s ?? "").Replace('+', ' ')); } catch (UriFormatException) { return s ?? ""; } }

        public static List<string> Words(string s)
        {
            List<string> l = new List<string>();
            foreach (string w in Regex.Split(Flat(Open(s)), @"[^\p{L}\p{N}]+"))
                if (w.Length > 1 && !Empty.Contains(w) && !Regex.IsMatch(w, @"^\d{5,}$|^[0-9a-f]{12,}$") && !l.Contains(w)) l.Add(w);
            return l;
        }

        static string Slug(Uri u)
        {
            string p = u.AbsolutePath.TrimEnd('/');
            int cut = p.LastIndexOf('/');
            return Regex.Replace(Flat(Open(cut >= 0 ? p.Substring(cut + 1) : p)), @"\.(?:html?|php|aspx)$", "");
        }

        static bool Alike(string a, string b)
        {
            if (a == b) return true;
            int n = Math.Min(a.Length, b.Length), k = 0;
            while (k < n && a[k] == b[k]) k++;
            return k >= 5 && k >= Math.Max(a.Length, b.Length) - 3;
        }

        static double Fit(List<string> asked, List<string> has)
        {
            if (asked.Count == 0) return 0;
            double got = 0, all = 0;
            foreach (string a in asked)
            {
                double w = a.Length > 4 ? 1.5 : 1;
                all += w;
                if (has.Exists(delegate(string h) { return Alike(a, h); })) got += w;
            }
            return got / all;
        }

        public static List<Link> Of(string html, string at, string asked)
        {
            List<Link> l = new List<Link>();
            Uri root, want;
            if (html == null || !Uri.TryCreate(at, UriKind.Absolute, out root) || !Uri.TryCreate(asked, UriKind.Absolute, out want)) return l;
            List<string> words = Words(want.AbsolutePath + " " + Regex.Replace(want.Query, @"[?&][\w\[\]-]+=", " "));
            string slug = Slug(want);
            if (words.Count == 0) return l;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (HtmlNode a in HtmlTree.Parse(html).All())
            {
                if (a.Tag != "a") continue;
                Uri u;
                string href = a.Get("href");
                if (href.Length == 0 || href[0] == '#' || !Uri.TryCreate(root, href, out u) || u.Scheme != "http" && u.Scheme != "https") continue;
                if (!string.Equals(Host(u), Host(want), StringComparison.OrdinalIgnoreCase) || u.AbsolutePath.Length < 2) continue;
                string url = u.GetLeftPart(UriPartial.Query), text = Regex.Replace(a.Plain(), @"\s+", " ").Trim();
                if (!seen.Add(url.TrimEnd('/')) || string.Equals(url.TrimEnd('/'), asked.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) continue;
                List<string> has = Words(u.AbsolutePath + " " + (text.Length > 120 ? text.Substring(0, 120) : text));
                double fit = Fit(words, has);
                bool same = slug.Length > 5 && Slug(u) == slug;
                if (same) fit = Math.Max(fit, 1);
                if (fit < 0.45) continue;
                l.Add(new Link { Url = url, Text = text.Length > 80 ? text.Substring(0, 80) + "..." : text, Fit = fit - Math.Max(0, has.Count - words.Count) * 0.01, Same = same });
            }
            l.Sort(delegate(Link x, Link y) { int c = y.Fit.CompareTo(x.Fit); return c != 0 ? c : x.Url.Length.CompareTo(y.Url.Length); });
            return l;
        }

        static string Host(Uri u) { return u.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? u.Host.Substring(4) : u.Host; }

        public static string Question(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return null;
            List<string> l = new List<string>();
            string[] parts = Open(u.AbsolutePath + " " + Regex.Replace(u.Query, @"[?&][\w\[\]-]+=", " ")).Split('/');
            for (int i = parts.Length - 1; i >= 0 && l.Count < 7; i--)
                foreach (string w in Regex.Split(parts[i], @"[^\p{L}\p{N}]+"))
                    if (w.Length > 1 && l.Count < 7 && !Empty.Contains(Flat(w)) && !Regex.IsMatch(w, @"^\d{5,}$|^[0-9a-fA-F]{12,}$|^(?:html?|php|aspx)$") && !l.Contains(w)) l.Add(w);
            return l.Count == 0 ? null : Host(u) + " " + string.Join(" ", l.ToArray());
        }

        public static List<Link> Join(List<Link> near, List<Web.Hit> hits, string url)
        {
            Uri want, u;
            List<Link> l = new List<Link>(near);
            if (!Uri.TryCreate(url, UriKind.Absolute, out want)) return l;
            List<string> words = Words(want.AbsolutePath + " " + Regex.Replace(want.Query, @"[?&][\w\[\]-]+=", " "));
            string slug = Slug(want);
            foreach (Web.Hit h in hits)
            {
                if (h.Closed || !Uri.TryCreate(h.Url, UriKind.Absolute, out u) || !string.Equals(Host(u), Host(want), StringComparison.OrdinalIgnoreCase)) continue;
                string at = u.GetLeftPart(UriPartial.Query);
                if (u.AbsolutePath.Length < 2 || string.Equals(at.TrimEnd('/'), url.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) || l.Exists(delegate(Link x) { return string.Equals(x.Url.TrimEnd('/'), at.TrimEnd('/'), StringComparison.OrdinalIgnoreCase); })) continue;
                List<string> has = Words(u.AbsolutePath + " " + h.Title);
                double fit = Fit(words, has);
                bool same = slug.Length > 5 && Slug(u) == slug;
                l.Add(new Link { Url = at, Text = (h.Title ?? "").Length > 80 ? h.Title.Substring(0, 80) + "..." : h.Title ?? "", Fit = same ? Math.Max(1, fit) : Math.Max(0.3, fit * 0.92), Same = same });
            }
            l.Sort(delegate(Link x, Link y) { return y.Fit.CompareTo(x.Fit); });
            if (l.Count > 5) l.RemoveRange(5, l.Count - 5);
            return l;
        }

        public static List<Link> Find(string url, CancelToken ct)
        {
            Uri u;
            List<Link> best = new List<Link>();
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return best;
            List<string> places = new List<string>();
            string path = u.AbsolutePath.TrimEnd('/');
            int cut = path.LastIndexOf('/');
            if (cut > 0) places.Add(u.GetLeftPart(UriPartial.Authority) + path.Substring(0, cut + 1));
            places.Add(u.GetLeftPart(UriPartial.Authority) + "/");
            HashSet<string> have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string p in places)
            {
                if (ct != null && ct.IsCancelled) break;
                WebResult w = Web.Load(p, 6000, ct, false);
                if (w.Error != null || w.Body == null || w.Block != null) continue;
                foreach (Link l in Of(w.Body, w.Final ?? p, url)) if (have.Add(l.Url.TrimEnd('/'))) best.Add(l);
                if (best.Exists(delegate(Link l) { return l.Same || l.Fit > 0.95; })) break;
            }
            best.Sort(delegate(Link x, Link y) { return y.Fit.CompareTo(x.Fit); });
            if (best.Count > 5) best.RemoveRange(5, best.Count - 5);
            return best;
        }
    }
}
