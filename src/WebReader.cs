using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class HtmlNode
    {
        public string Tag, Text;
        public Dictionary<string, string> Attr;
        public List<HtmlNode> Kids;
        public HtmlNode Up;

        public string Get(string name)
        {
            string v;
            return Attr != null && Attr.TryGetValue(name, out v) ? v : "";
        }

        public bool Has(string name) { return Attr != null && Attr.ContainsKey(name); }

        public void Add(HtmlNode k)
        {
            if (Kids == null) Kids = new List<HtmlNode>();
            k.Up = this;
            Kids.Add(k);
        }

        public IEnumerable<HtmlNode> All()
        {
            Stack<HtmlNode> todo = new Stack<HtmlNode>();
            todo.Push(this);
            while (todo.Count > 0)
            {
                HtmlNode n = todo.Pop();
                yield return n;
                if (n.Kids != null) for (int i = n.Kids.Count - 1; i >= 0; i--) todo.Push(n.Kids[i]);
            }
        }

        public HtmlNode First(string tag) { foreach (HtmlNode n in All()) if (n.Tag == tag) return n; return null; }

        public string Plain()
        {
            StringBuilder sb = new StringBuilder();
            foreach (HtmlNode n in All()) if (n.Text != null && !(n.Up != null && (n.Up.Tag == "script" || n.Up.Tag == "style"))) sb.Append(n.Text).Append(' ');
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }
    }

    static class HtmlTree
    {
        static readonly HashSet<string> Empty = new HashSet<string> { "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr" };
        static readonly HashSet<string> Raw = new HashSet<string> { "script", "style", "textarea", "title", "xmp", "iframe", "noembed", "noframes" };
        static readonly HashSet<string> EndsP = new HashSet<string> { "address", "article", "aside", "blockquote", "center", "details", "dialog", "dir", "div", "dl", "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hr", "main", "menu", "nav", "ol", "p", "pre", "section", "table", "ul" };
        const int MostNodes = 400000, Deepest = 400;

        static readonly HashSet<string> HeadOnly = new HashSet<string> { "title", "meta", "link", "script", "style", "noscript", "base", "template", "head", "html" };

        public static HtmlNode Parse(string html) { return Parse(html, 0); }

        static HtmlNode Parse(string html, int nested)
        {
            string s = html ?? "";
            HtmlNode root = new HtmlNode { Tag = "#root" }, at = root;
            int i = 0, n = s.Length, made = 0, depth = 0;
            StringBuilder text = new StringBuilder();
            Action flush = delegate
            {
                if (text.Length == 0) return;
                string t = text.ToString();
                text.Length = 0;
                at.Add(new HtmlNode { Text = t.IndexOf('&') >= 0 ? WebUtility.HtmlDecode(t) : t });
                made++;
            };
            while (i < n && made < MostNodes)
            {
                int lt = s.IndexOf('<', i);
                if (lt < 0) { text.Append(s, i, n - i); break; }
                if (lt > i) text.Append(s, i, lt - i);
                i = lt;
                char c = i + 1 < n ? s[i + 1] : '\0';
                if (c == '!' || c == '?')
                {
                    if (string.CompareOrdinal(s, i, "<!--", 0, 4) == 0)
                    {
                        int e = s.IndexOf("-->", i + 4, StringComparison.Ordinal);
                        i = e < 0 ? n : e + 3;
                    }
                    else if (string.CompareOrdinal(s, i, "<![CDATA[", 0, 9) == 0)
                    {
                        int e = s.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                        if (e < 0) e = n;
                        text.Append(WebUtility.HtmlEncode(s.Substring(Math.Min(n, i + 9), Math.Max(0, e - i - 9))));
                        i = Math.Min(n, e + 3);
                    }
                    else { int e = s.IndexOf('>', i); i = e < 0 ? n : e + 1; }
                    continue;
                }
                if (c == '/')
                {
                    int e = s.IndexOf('>', i);
                    if (e < 0) break;
                    string name = Name(s, i + 2);
                    i = e + 1;
                    if (name.Length == 0) continue;
                    flush();
                    if (name == "br") { at.Add(new HtmlNode { Tag = "br" }); continue; }
                    HtmlNode k = at;
                    int up = 0;
                    while (k != null && k.Tag != name && !((k.Tag == "td" || k.Tag == "th" || k.Tag == "table") && name != "table" && name != "tr" && name != "tbody" && name != "thead" && name != "tfoot")) { k = k.Up; up++; }
                    if (k != null && k.Tag == name && k.Up != null) { at = k.Up; depth -= up + 1; }
                    continue;
                }
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))) { text.Append('<'); i++; continue; }
                flush();
                string tag = Name(s, i + 1);
                i += 1 + tag.Length;
                if (!HeadOnly.Contains(tag))
                    for (HtmlNode k = at; k != null; k = k.Up) if (k.Tag == "head") { if (k.Up != null) at = k.Up; break; }
                HtmlNode node = new HtmlNode { Tag = tag };
                bool closed = false;
                i = Attributes(s, i, node, out closed);
                made++;
                bool drawn = false;
                if (tag == "title") for (HtmlNode k = at; k != null && !drawn; k = k.Up) if (k.Tag == "svg") drawn = true;
                HtmlNode into = Room(at, tag);
                while (at != into) { at = at.Up; depth--; }
                at.Add(node);
                if (Raw.Contains(tag) && !drawn)
                {
                    int e = i;
                    while (true)
                    {
                        e = s.IndexOf("</", e, StringComparison.Ordinal);
                        if (e < 0) { e = n; break; }
                        if (string.Compare(s, e + 2, tag, 0, tag.Length, StringComparison.OrdinalIgnoreCase) == 0) break;
                        e += 2;
                    }
                    if (e > i)
                    {
                        string t = s.Substring(i, e - i);
                        if (tag == "script" && t.Length > 400 && node.Get("type").IndexOf("template", StringComparison.OrdinalIgnoreCase) >= 0 && t.IndexOf("{{", StringComparison.Ordinal) < 0 && t.IndexOf("<%", StringComparison.Ordinal) < 0 && t.IndexOf("${", StringComparison.Ordinal) < 0 && nested < 3)
                        {
                            node.Tag = "div";
                            HtmlNode inner = Parse(t, nested + 1);
                            if (inner.Kids != null) foreach (HtmlNode k in inner.Kids) node.Add(k);
                        }
                        else node.Add(new HtmlNode { Text = tag == "title" || tag == "textarea" ? WebUtility.HtmlDecode(t) : t });
                    }
                    int g = e < n ? s.IndexOf('>', e) : -1;
                    i = g < 0 ? n : g + 1;
                    continue;
                }
                if (closed && (node.Up != null && (tag.IndexOf('-') > 0 || tag == "path" || tag == "use" || tag == "circle" || tag == "rect")) || Empty.Contains(tag) || depth >= Deepest) continue;
                at = node;
                depth++;
            }
            flush();
            return root;
        }

        static HtmlNode Room(HtmlNode at, string tag)
        {
            if (EndsP.Contains(tag))
                for (HtmlNode k = at; k != null && k.Tag != "#root"; k = k.Up)
                {
                    if (k.Tag == "p") { at = k.Up; break; }
                    if (k.Tag == "button" || k.Tag == "td" || k.Tag == "th" || k.Tag == "table" || k.Tag == "li" || k.Tag == "div" || k.Tag == "section" || k.Tag == "article" || k.Tag == "body") break;
                }
            string[] ends = null, walls = null;
            if (tag == "li") { ends = new[] { "li" }; walls = new[] { "ul", "ol", "menu", "dir" }; }
            else if (tag == "dt" || tag == "dd") { ends = new[] { "dt", "dd" }; walls = new[] { "dl" }; }
            else if (tag == "tr") { ends = new[] { "tr" }; walls = new[] { "table" }; }
            else if (tag == "td" || tag == "th") { ends = new[] { "td", "th" }; walls = new[] { "tr", "table" }; }
            else if (tag == "thead" || tag == "tbody" || tag == "tfoot") { ends = new[] { "thead", "tbody", "tfoot" }; walls = new[] { "table" }; }
            else if (tag == "option" || tag == "optgroup") { ends = new[] { "option" }; walls = new[] { "select" }; }
            if (ends == null) return at;
            for (HtmlNode k = at; k != null && k.Tag != "#root"; k = k.Up)
            {
                if (Array.IndexOf(ends, k.Tag) >= 0) return k.Up;
                if (Array.IndexOf(walls, k.Tag) >= 0) break;
            }
            return at;
        }

        static string Name(string s, int i)
        {
            int from = i;
            while (i < s.Length && s[i] != '>' && s[i] != '/' && !char.IsWhiteSpace(s[i]) && s[i] != '<' && i - from < 60) i++;
            return s.Substring(from, i - from).ToLowerInvariant();
        }

        static int Attributes(string s, int i, HtmlNode node, out bool closed)
        {
            closed = false;
            int n = s.Length, count = 0;
            while (i < n)
            {
                while (i < n && (char.IsWhiteSpace(s[i]) || s[i] == '/')) { closed = s[i] == '/'; i++; }
                if (i >= n) return n;
                if (s[i] == '>') return i + 1;
                closed = false;
                int from = i;
                while (i < n && s[i] != '=' && s[i] != '>' && s[i] != '/' && !char.IsWhiteSpace(s[i])) i++;
                if (i == from) { i++; continue; }
                string name = s.Substring(from, Math.Min(i - from, 80)).ToLowerInvariant();
                int k = i;
                while (k < n && char.IsWhiteSpace(s[k])) k++;
                string value = "";
                if (k < n && s[k] == '=')
                {
                    k++;
                    while (k < n && char.IsWhiteSpace(s[k])) k++;
                    if (k < n && (s[k] == '"' || s[k] == '\''))
                    {
                        int e = s.IndexOf(s[k], k + 1);
                        if (e < 0) return n;
                        value = s.Substring(k + 1, e - k - 1);
                        i = e + 1;
                    }
                    else
                    {
                        int e = k;
                        while (e < n && s[e] != '>' && !char.IsWhiteSpace(s[e])) e++;
                        value = s.Substring(k, e - k);
                        i = e;
                    }
                }
                if (++count > 100) continue;
                if (node.Attr == null) node.Attr = new Dictionary<string, string>();
                if (!node.Attr.ContainsKey(name)) node.Attr[name] = value.IndexOf('&') >= 0 ? WebUtility.HtmlDecode(value) : value;
            }
            return n;
        }
    }

    sealed class WebBlock
    {
        public char Kind;
        public int Level;
        public string Text;
        public string Path;
        public double Links;
        public int Dropped;
    }

    sealed class WebPage
    {
        public string Url = "", Title = "", Site = "", Author = "", Published = "", Modified = "", About = "", Language = "";
        public List<string> Facts = new List<string>();
        public bool Hollow;
        public List<WebBlock> Blocks = new List<WebBlock>();
        public int Whole, Hidden;

        public int Length { get { int n = 0; foreach (WebBlock b in Blocks) n += b.Text.Length + 1; return n; } }

        public string Markdown()
        {
            StringBuilder sb = new StringBuilder();
            WebBlock last = null;
            foreach (WebBlock b in Blocks)
            {
                if (last != null) sb.Append(last.Kind == 'l' && b.Kind == 'l' ? "\n" : "\n\n");
                sb.Append(b.Kind == 'h' ? new string('#', Math.Max(1, Math.Min(6, b.Level))) + " " + b.Text : b.Text);
                last = b;
            }
            return sb.ToString();
        }

        public string Head()
        {
            StringBuilder sb = new StringBuilder();
            if (Title.Length > 0) sb.Append("Title: ").Append(Title).Append('\n');
            List<string> l = new List<string>();
            if (Site.Length > 0 && Title.IndexOf(Site, StringComparison.OrdinalIgnoreCase) < 0) l.Add(Site);
            if (Author.Length > 0) l.Add("by " + Author);
            if (Published.Length > 0) l.Add("published " + Published);
            if (Modified.Length > 0 && Modified != Published) l.Add("updated " + Modified);
            if (l.Count > 0) sb.Append(char.ToUpperInvariant(l[0][0])).Append(string.Join(", ", l.ToArray()).Substring(1)).Append('\n');
            foreach (string f in Facts) sb.Append(f).Append('\n');
            return sb.ToString();
        }
    }

    static class WebReader
    {
        static readonly HashSet<string> Never = new HashSet<string> { "script", "style", "template", "svg", "canvas", "iframe", "object", "embed", "noscript", "button", "select", "input", "textarea", "head", "audio", "video", "map", "datalist", "progress", "meter", "dialog", "link", "meta", "noembed", "noframes", "rt", "rp" };
        static readonly Regex Shell = new Regex(@"\bplaceholder\b|\bskeleton\b|^[\s\-*\d.]*(?:loading|ladataan|laddar|wird geladen|chargement|cargando)\b.{0,60}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly HashSet<string> Inlines = new HashSet<string> { "a", "abbr", "acronym", "b", "bdi", "bdo", "big", "br", "cite", "code", "data", "del", "dfn", "em", "font", "i", "img", "ins", "kbd", "label", "mark", "math", "nobr", "q", "rp", "rt", "ruby", "s", "samp", "small", "span", "strike", "strong", "sub", "sup", "time", "tt", "u", "var", "wbr", "picture", "source" };
        static readonly Regex Strong = new Regex(@"cookie|consent|gdpr|onetrust|didomi|newsletter|subscri(?:be|ption)-?(?:box|form|cta)|share-?(?:bar|button|link|tool|icon)|sharing|sharedaddy|addtoany|social|advert|adsbygoogle|\bads?\b|\bad-|outbrain|taboola|breadcrumb|skip-?(?:link|to|nav)|sr-only|screen-?reader|visually-?hidden|mw-editsection|mw-jump|navbox|noprint|print-?only|related-?(?:posts?|articles?|content|links|stories|products|news|topics)|recommended|recirc|read-?(?:more|next|also)|yarpp|jp-|post-?navigation|nav-links|pager\b|pagination|popup|modal|paywall|promo|sponsor|trending|most-?(?:read|popular)|tag-?(?:s|list|cloud)|post-tags|author-?(?:box|bio|card)|byline-?share|comment-?(?:respond|form)|disqus|livefyre|back-to-top|toolbar|feedback|rating-form|login|sign-?(?:in|up)|site-?(?:header|footer|nav)|footer|masthead|lang(?:uage)?-(?:switch|select)|widget-area|rss", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Weak = new Regex(@"menu|nav|sidebar|side-bar|\baside\b|related|recommend|\btoc\b|table-of-contents|header|banner|topbar|widget|teaser|meta\b|entry-meta|category|categories|\btags?\b|more-|download-?box|infobox-nav|carousel|slider|gallery-nav|author|comments?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Hold = new Regex(@"article|content|post-?body|entry|story|main|body|text", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static WebPage Read(string html, string url) { return Read(html, url, false); }

        public static WebPage Read(string html, string url, bool links)
        {
            WebPage p = new WebPage { Url = url ?? "" };
            HtmlNode root = HtmlTree.Parse(html);
            HtmlNode body = root.First("body") ?? root;
            Uri at;
            Uri.TryCreate(p.Url, UriKind.Absolute, out at);
            HtmlNode b0 = root.First("base");
            Uri bu;
            if (b0 != null && at != null && Uri.TryCreate(at, b0.Get("href"), out bu)) at = bu;
            HtmlNode h = root.First("html");
            if (h != null) p.Language = h.Get("lang");
            About(root, p);
            Dictionary<HtmlNode, int[]> size = new Dictionary<HtmlNode, int[]>();
            Measure(body, size, false);
            p.Whole = size[body][0];
            HtmlNode top = Main(body, size);
            List<WebBlock> best = new Writer(at, size, true, links).Write(top);
            int got = Count(best);
            if (top != body && got < Math.Min(700, p.Whole / 4))
            {
                List<WebBlock> l = new Writer(at, size, true, links).Write(body);
                if (Count(l) > got * 1.3) { best = l; got = Count(l); }
            }
            if (got < 250 && p.Whole > got * 1.6)
            {
                List<WebBlock> l = new Writer(at, size, false, links).Write(body);
                if (Count(l) > got) best = l;
            }
            p.Blocks = best;
            foreach (WebBlock b in best) p.Hidden += b.Dropped;
            Tidy(p);
            int words = 0;
            foreach (WebBlock b in p.Blocks) if (b.Kind != 'n' && b.Kind != 'h' && b.Links < 0.5) foreach (string line in b.Text.Split('\n')) if (Regex.Replace(line, @"\[[^\]]*\]\([^)]*\)", "").Trim().Length > 45) words += line.Length;
            int shells = 0;
            foreach (WebBlock b in p.Blocks) if (b.Text.Length < 400 && Shell.IsMatch(b.Text)) shells++;
            p.Hollow = (words < 400 || shells > 3) && html.Length > 25000 && html.IndexOf("<script", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!Goods(p) && !p.Facts.Exists(delegate(string x) { return x.StartsWith("Product", StringComparison.Ordinal) && x.IndexOf("price", StringComparison.Ordinal) > 0; })) Prices(html, root, p);
            return p;
        }

        static bool Goods(WebPage p)
        {
            List<string> all = p.Facts.FindAll(delegate(string x) { return x.StartsWith("Product: ", StringComparison.Ordinal); });
            if (all.Count < 7) return false;
            p.Facts.RemoveAll(delegate(string x) { return x.StartsWith("Product: ", StringComparison.Ordinal); });
            StringBuilder text = new StringBuilder(), sb = new StringBuilder();
            foreach (WebBlock b in p.Blocks) text.Append(b.Text).Append('\n');
            string have = Regex.Replace(text.ToString().ToLowerInvariant(), @"[^\p{L}\p{N}]+", "");
            int new1 = 0;
            foreach (string f in all.GetRange(0, Math.Min(40, all.Count)))
            {
                string s = f.Substring(9), name = Regex.Replace(Regex.Replace(s, @", (?:brand|price|model) .*$", "").ToLowerInvariant(), @"[^\p{L}\p{N}]+", "");
                if (have.IndexOf(name, StringComparison.Ordinal) < 0) new1++;
                sb.Append("- ").Append(s.Replace(", price ", ", ")).Append('\n');
            }
            p.Hollow = false;
            if (new1 * 3 < Math.Min(40, all.Count)) return true;
            p.Blocks.Insert(0, new WebBlock { Kind = 'h', Level = 2, Text = "Products on this page", Path = "" });
            p.Blocks.Insert(1, new WebBlock { Kind = 'l', Text = sb.ToString().TrimEnd(), Path = "Products on this page" });
            return true;
        }

        static void Prices(string html, HtmlNode root, WebPage p)
        {
            Match coin = Regex.Match(p.Facts.Find(delegate(string x) { return x.StartsWith("Price: ", StringComparison.Ordinal); }) ?? "", @"\b[A-Z]{3}\b");
            List<WebPrices.Item> items = WebPrices.In(html, root, coin.Value);
            if (items.Count == 0) return;
            WebPrices.Item main = WebPrices.Main(items, p.Title);
            if (main != null) p.Facts.Insert(0, "Product: " + WebPrices.Line(main) + " (from the page's own data)");
            StringBuilder sb = new StringBuilder();
            int prose = 0;
            foreach (WebBlock b in p.Blocks) { sb.Append(b.Text).Append('\n'); if (b.Kind == 'p' && b.Links < .4 && b.Text.Length > 80) prose += b.Text.Length; }
            int had = sb.Length;
            if (main == null && (prose > 1800 || items.Count < 3 && items.TrueForAll(delegate(WebPrices.Item x) { return !Regex.IsMatch(x.Price, @"[A-Z]{3}|\p{Sc}"); }))) return;
            if (main != null) items.RemoveAll(delegate(WebPrices.Item x) { return x == main || x.Name == main.Name; });
            if (main != null && items.Count > 8) items.RemoveRange(8, items.Count - 8);
            string said = WebPrices.Say(items, sb.ToString());
            if (said == null || main != null && items.Count < 2) return;
            string name = main != null ? "Other products on this page" : "Products and prices in this page's data";
            int at = main == null && (items.Count > 5 || had < 1500) ? 0 : p.Blocks.Count;
            p.Blocks.Insert(at, new WebBlock { Kind = 'h', Level = 2, Text = name, Path = "" });
            p.Blocks.Insert(at + 1, new WebBlock { Kind = 'l', Text = said, Path = name });
            if (main == null && items.Count > 2) p.Hollow = false;
        }

        static int Count(List<WebBlock> l) { int n = 0; foreach (WebBlock b in l) n += b.Text.Length; return n; }

        static bool Gone(HtmlNode n)
        {
            if (n.Tag == null) return false;
            if (Never.Contains(n.Tag)) return true;
            if (n.Attr == null) return false;
            if (n.Tag == "html" || n.Tag == "body" || n.Tag == "main" || n.Tag == "article") return false;
            string st = n.Get("style");
            bool out0 = n.Has("hidden") && n.Get("hidden") != "until-found" || n.Get("aria-hidden") == "true" || st.Length > 0 && Folded.IsMatch(st);
            if (!out0 || (n.Tag == "ins" || n.Tag == "del") && !n.Has("hidden")) return false;
            if (Inlines.Contains(n.Tag) || Closed.IsMatch(n.Get("class") + " " + n.Get("id") + " " + n.Get("role"))) return true;
            int text = 0, links = 0;
            foreach (HtmlNode k in n.All())
            {
                if (k.Text == null || k.Up != null && (k.Up.Tag == "script" || k.Up.Tag == "style" || k.Up.Tag == "button" || k.Up.Tag == "option")) continue;
                int t = k.Text.Trim().Length;
                text += t;
                if (k.Up != null && k.Up.Tag == "a") links += t;
            }
            return text < 120 || links * 3 > text;
        }

        static readonly Regex Folded = new Regex(@"display\s*:\s*none|visibility\s*:\s*hidden", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Closed = new Regex(@"modal|popup|pop-up|overlay|paywall|premium|cookie|consent|gdpr|dialog|lightbox|menu|nav|mobile|print|tooltip|dropdown|login|signup|newsletter|search|share|toast|banner|error|loading|template|clone", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Regex Cash = new Regex(@"[$\u20ac\u00a3\u00a5]\s?\d|\d[\d.,\u00a0\u202f ]*\s?(?:\u20ac|eur\b|usd\b|gbp\b|kr\b|z\u0142|\u00a3|\$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static int[] Measure(HtmlNode n, Dictionary<HtmlNode, int[]> size, bool link)
        {
            int text = 0, links = 0, inner = 0, paras = 0, cash = 0;
            if (n.Text != null)
            {
                bool space = true;
                foreach (char c in n.Text) { if (char.IsWhiteSpace(c)) { if (!space) text++; space = true; } else { text++; space = false; } }
                if (link) links = text;
            }
            else if (!Gone(n))
            {
                bool a = link || n.Tag == "a";
                int loose = 0;
                if (n.Kids != null)
                    foreach (HtmlNode k in n.Kids)
                    {
                        int[] m = Measure(k, size, a);
                        text += m[0];
                        links += m[1];
                        inner += m[2];
                        paras += m[3];
                        cash += m[4];
                        if (k.Text != null || Inlines.Contains(k.Tag) && m[3] == 0) loose += m[0] - m[1];
                    }
                if (n.Tag == "a") inner++;
                if (!Inlines.Contains(n.Tag) && loose > 60) paras += loose;
                if (cash == 0 && text > 1 && text < 40 && Cash.IsMatch(n.Plain())) cash = 1;
            }
            int[] r = { text, links, inner, paras, cash };
            size[n] = r;
            return r;
        }

        static HtmlNode Main(HtmlNode body, Dictionary<HtmlNode, int[]> size)
        {
            int whole = Math.Max(1, size[body][0]);
            List<HtmlNode> mains = new List<HtmlNode>(), arts = new List<HtmlNode>(), named = new List<HtmlNode>();
            foreach (HtmlNode n in body.All())
            {
                if (n.Tag == null || !size.ContainsKey(n)) continue;
                if (n.Tag == "main" || n.Get("role") == "main") mains.Add(n);
                else if (n.Tag == "article" || n.Get("itemprop") == "articleBody") arts.Add(n);
                else if (n.Attr != null && (n.Tag == "div" || n.Tag == "section" || n.Tag == "td"))
                {
                    string id = n.Get("id") + " " + n.Get("class");
                    if (id.Length > 1 && Regex.IsMatch(id, @"(?:^|[\s_-])(?:article-?(?:body|content|text)|post-?(?:body|content|text)|entry-?content|story-?(?:body|content)|markdown-body|mw-parser-output|main-?content|page-?content|content-?(?:main|body|area|inner)|hentry|content|maincontent|primary)(?:$|[\s_-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) named.Add(n);
                }
            }
            Comparison<HtmlNode> most = delegate(HtmlNode a, HtmlNode b) { return size[b][3].CompareTo(size[a][3]); };
            mains.Sort(most);
            arts.Sort(most);
            named.Sort(most);
            HtmlNode pick = mains.Count > 0 && size[mains[0]][0] > Math.Min(1200, whole * .25) ? mains[0] : null;
            int all = Math.Max(1, size[body][3]);
            HtmlNode scope = pick ?? body;
            if (arts.Count > 0 && size[arts[0]][3] > size[scope][3] * .82 && size[arts[0]][0] > 400) return Tight(arts[0], size);
            if (named.Count > 0)
            {
                HtmlNode best = null;
                foreach (HtmlNode n in named) if (size[n][3] >= size[scope][3] * .88 && size[n][0] > 400 && (best == null || size[n][0] < size[best][0])) best = n;
                if (best != null) return Tight(best, size);
            }
            if (pick != null) return pick;
            if (all > 900)
            {
                HtmlNode n = Tight(body, size);
                if (n != body) return n;
            }
            return body;
        }

        static HtmlNode Tight(HtmlNode n, Dictionary<HtmlNode, int[]> size)
        {
            while (true)
            {
                HtmlNode next = null;
                if (n.Kids != null)
                    foreach (HtmlNode k in n.Kids)
                        if (k.Tag != null && size.ContainsKey(k) && !Inlines.Contains(k.Tag) && k.Tag != "p" && k.Tag != "ul" && k.Tag != "ol" && k.Tag != "table" && k.Tag != "tr" && k.Tag != "tbody" && k.Tag != "blockquote" && k.Tag != "pre" && size[k][3] >= size[n][3] * .93 && size[k][3] > 600) next = k;
                if (next == null) return n;
                foreach (HtmlNode k in n.Kids) if (k != next && (k.Tag == "h1" || k.Tag == "h2" || k.Tag == "header" && k.First("h1") != null)) return n;
                n = next;
            }
        }

        static void Tidy(WebPage p)
        {
            List<WebBlock> l = p.Blocks;
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < l.Count; i++)
            {
                WebBlock b = l[i];
                string t = b.Text.Trim();
                bool drop = t.Length == 0 || t.Length > 60 && b.Kind != 't' && !seen.Add(t) || b.Kind == 'h' && i < 3 && string.Equals(t, p.Title, StringComparison.OrdinalIgnoreCase);
                if (!drop && i > 0 && b.Kind != 't' && string.Equals(t, l[i - 1].Text.Trim(), StringComparison.Ordinal)) drop = true;
                if (drop) { l.RemoveAt(i); i--; }
            }
            for (int i = 0; i < l.Count; i++)
            {
                int to = i;
                while (to < l.Count && l[to].Kind == 'p' && l[to].Text.Length <= 28 && l[to].Text.IndexOf('\n') < 0 && !Regex.IsMatch(l[to].Text, @"[.:!?>]$")) to++;
                if (to - i >= 5)
                {
                    StringBuilder run = new StringBuilder();
                    for (int k = i; k < to; k++) run.Append(k > i ? " | " : "").Append(l[k].Text.Trim());
                    l[i].Text = run.ToString();
                    l.RemoveRange(i + 1, to - i - 1);
                }
                else if (to > i) i = to - 1;
            }
            int solid = 0, whole = 0, first = -1, final = -1;
            for (int i = 0; i < l.Count; i++)
            {
                WebBlock b = l[i];
                whole += b.Text.Length;
                if (b.Kind == 'h' || b.Kind == 'n' || b.Kind != 't' && b.Kind != 'c' && (b.Links > .45 || b.Text.Length < 80)) continue;
                solid += b.Text.Length;
                if (first < 0) first = i;
                final = i;
            }
            if (solid > 600 && solid * 2 > whole)
                for (int i = l.Count - 1; i >= 0; i--)
                {
                    WebBlock b = l[i];
                    if (i < first && b.Kind != 'h' && (b.Links > .6 || b.Kind == 'n' || b.Text.Length < 16) || i > final && b.Kind != 'h' && (b.Links > .6 || b.Kind == 'n' || b.Text.Length < 28 && !Regex.IsMatch(b.Text, @"\d"))) l.RemoveAt(i);
                }
            for (int i = l.Count - 1; i >= 0; i--)
                if (l[i].Kind == 'h' && (i == l.Count - 1 || l[i + 1].Kind == 'h' && l[i + 1].Level <= l[i].Level)) l.RemoveAt(i);
            string[] path = new string[7];
            foreach (WebBlock b in l)
            {
                if (b.Kind == 'h') { int v = Math.Max(1, Math.Min(6, b.Level)); path[v] = b.Text; for (int k = v + 1; k < 7; k++) path[k] = null; }
                StringBuilder sb = new StringBuilder();
                for (int k = 1; k < 7; k++) if (path[k] != null && !(b.Kind == 'h' && k >= b.Level)) sb.Append(sb.Length > 0 ? " > " : "").Append(path[k]);
                b.Path = sb.ToString();
            }
        }

        sealed class Writer
        {
            readonly Uri at;
            readonly Dictionary<HtmlNode, int[]> size;
            readonly bool clean;
            readonly List<WebBlock> blocks = new List<WebBlock>();
            StringBuilder line = new StringBuilder();
            string mark = "";
            int indent, quote, linked, held, prose;

            readonly bool every, wiki;
            readonly Dictionary<string, int> kinds = new Dictionary<string, int>(StringComparer.Ordinal);
            int dropped;

            public Writer(Uri at, Dictionary<HtmlNode, int[]> size, bool clean, bool every)
            {
                this.at = at;
                this.size = size;
                this.clean = clean;
                this.every = every;
                wiki = at != null && (at.AbsolutePath.StartsWith("/wiki/", StringComparison.Ordinal) || at.Host.IndexOf("wikipedia", StringComparison.OrdinalIgnoreCase) >= 0);
            }

            static readonly Regex Link = new Regex("\uE010([^\uE010-\uE012]*)\uE011([^\uE010-\uE012]*)\uE012", RegexOptions.CultureInvariant);

            string Linked(string t, bool prose)
            {
                if (t.IndexOf('\uE010') < 0) return t;
                bool plain = !every && (prose || wiki);
                return Link.Replace(t, delegate(Match m)
                {
                    string to = m.Groups[2].Value;
                    if (plain && (to[0] == '/' || wiki && to.IndexOf("wiki", StringComparison.OrdinalIgnoreCase) >= 0)) { dropped++; return m.Groups[1].Value; }
                    return "[" + m.Groups[1].Value + "](" + to + ")";
                });
            }

            public List<WebBlock> Write(HtmlNode top)
            {
                int[] whole;
                prose = size != null && size.TryGetValue(top, out whole) ? whole[3] : 0;
                Block(top, 0, true);
                Flush('p', 0);
                return blocks;
            }

            void Flush(char kind, int level)
            {
                string t = Regex.Replace(line.ToString(), @"[ \t\u00a0]+", " ");
                t = Regex.Replace(t, @" ?\n ?", "\n").Trim();
                t = Regex.Replace(t, @"\n{3,}", "\n\n");
                line.Length = 0;
                int links = linked, letters = held;
                linked = held = 0;
                if (t.Length == 0) return;
                t = Linked(t, letters > 0 && links < letters * .4);
                int gone = dropped;
                dropped = 0;
                if (leads.Length > 0 && kind == 'p' && t.Length < leads.Length + 60)
                {
                    Match again = Whole.Match(t);
                    if (again.Success && again.Groups[1].Value == leads) return;
                }
                if (mark.Length == 0 && kind == 'p' && Regex.IsMatch(t, @"^[\W_]*$")) return;
                string pad = new string(' ', Math.Max(0, indent - 1) * 2);
                if (mark.Length > 0 || indent > 0)
                {
                    t = pad + (mark.Length > 0 ? mark : "  ") + t.Replace("\n", "\n" + pad + "  ");
                    mark = "";
                    if (kind == 'p') kind = 'l';
                }
                if (quote > 0) t = "> " + t.Replace("\n", "\n> ");
                blocks.Add(new WebBlock { Kind = kind, Level = level, Text = t, Links = letters > 0 ? (double)links / letters : 0, Dropped = gone });
            }

            bool Noise(HtmlNode n, bool top)
            {
                if (!clean || top || n.Tag == null) return false;
                int[] z;
                if (!size.TryGetValue(n, out z)) return true;
                double dense = z[0] > 0 ? (double)z[1] / z[0] : 1;
                string role = n.Get("role");
                if (n.Tag == "nav" || role == "navigation" || role == "search" || role == "menu" || role == "menubar" || role == "alertdialog" || role == "dialog") return true;
                if (n.Tag == "footer" || role == "contentinfo") return z[3] < 400 || dense > .3;
                if (n.Tag == "header" || role == "banner") return n.First("h1") == null && z[3] < 200;
                if (n.Tag == "aside" || role == "complementary") return dense > .25 || z[3] < 120;
                if (n.Attr == null || Inlines.Contains(n.Tag) && n.Tag != "span") return false;
                string id = n.Get("class") + " " + n.Get("id") + " " + n.Get("data-testid");
                if (id.Length < 4 || n.Tag == "body" || n.Tag == "main" || n.Tag == "article" || n.Tag == "table" && z[1] * 2 < z[0]) return false;
                bool strong = z[3] < 1500 && (z[3] < 260 || dense > .3), weak = dense > .5 && z[2] > 1 && z[3] < 500 || z[0] < 25 && z[2] > 0;
                if (!strong && !weak) return false;
                int kind;
                if (!kinds.TryGetValue(id, out kind)) kinds[id] = kind = (Strong.IsMatch(id) ? 1 : 0) + (Weak.IsMatch(id) ? 2 : 0) + (Hold.IsMatch(id) ? 4 : 0);
                bool drop = (kind & 1) != 0 && strong && !((kind & 4) != 0 && z[3] > 200) || (kind & 2) != 0 && weak;
                if (!drop) return false;
                if (prose > 4000) return true;
                if (z[0] > 80 && z[2] > 2 && z[4] > 3) return false;
                int[] near;
                return !(z[0] < 80 && z[4] > 0 && n.Up != null && size.TryGetValue(n.Up, out near) && near[4] == z[4]);
            }


            void Block(HtmlNode n, int depth, bool top)
            {
                if (n.Text != null) { Say(n.Text); return; }
                if (depth > 300 || Gone(n) && !top || Noise(n, top)) return;
                switch (n.Tag)
                {
                    case "br": line.Append('\n'); return;
                    case "hr": Flush('p', 0); return;
                    case "h1": case "h2": case "h3": case "h4": case "h5": case "h6":
                        {
                            Flush('p', 0);
                            string was = mark;
                            int ind = indent, q = quote;
                            mark = "";
                            indent = quote = 0;
                            Kids(n, depth);
                            string t = Regex.Replace(line.ToString(), @"\s+", " ").Trim().TrimEnd('\u00b6', '#').Trim();
                            line.Length = 0;
                            linked = held = 0;
                            string card = t.Length > 0 && t.IndexOf('\uE010') < 0 && t.IndexOf("](", StringComparison.Ordinal) < 0 ? Card(n) : null;
                            t = card != null ? "[" + t + "](" + card + ")" : Linked(t, false);
                            Match goes = Whole.Match(t);
                            leads = goes.Success ? goes.Groups[1].Value : "";
                            dropped = 0;
                            if (t.Length > 0) blocks.Add(new WebBlock { Kind = 'h', Level = n.Tag[1] - '0', Text = t });
                            mark = was;
                            indent = ind;
                            quote = q;
                            return;
                        }
                    case "ul": case "ol": case "menu": case "dir":
                        {
                            Flush('p', 0);
                            if (clean && Menu(n)) { Row(n); return; }
                            string was = mark;
                            indent++;
                            int no = 0, start;
                            if (int.TryParse(n.Get("start"), out start)) no = start - 1;
                            if (n.Kids != null)
                                foreach (HtmlNode k in n.Kids)
                                {
                                    if (k.Tag == "li") { if (Gone(k) || Noise(k, false)) continue; no++; mark = n.Tag == "ol" ? no + ". " : "- "; int had = blocks.Count; Kids(k, depth + 1); Flush('p', 0); if (blocks.Count == had) mark = ""; }
                                    else if (k.Tag != null) Block(k, depth + 1, false);
                                }
                            Flush('p', 0);
                            indent--;
                            mark = blocks.Count > 0 ? "" : was;
                            return;
                        }
                    case "dl":
                        Flush('p', 0);
                        if (n.Kids != null)
                            foreach (HtmlNode k in n.All())
                            {
                                if (k.Tag == "dt") { Flush('p', 0); Kids(k, depth + 1); string t = line.ToString().Trim().TrimEnd(':'); line.Length = 0; if (t.Length > 0) line.Append(t).Append(": "); }
                                else if (k.Tag == "dd") { Kids(k, depth + 1); if (line.Length > 0) line.Append("; "); }
                            }
                        {
                            string t = line.ToString().TrimEnd(' ', ';');
                            line.Length = 0;
                            line.Append(t);
                        }
                        Flush('p', 0);
                        return;
                    case "pre":
                        {
                            Flush('p', 0);
                            Code(n);
                            return;
                        }
                    case "blockquote":
                        Flush('p', 0);
                        quote++;
                        Kids(n, depth);
                        Flush('p', 0);
                        quote--;
                        return;
                    case "table":
                        Flush('p', 0);
                        if (Data(n)) Table(n, depth);
                        else { Kids(n, depth); Flush('p', 0); }
                        return;
                    case "tr": case "td": case "th":
                        Flush('p', 0);
                        Kids(n, depth);
                        Flush('p', 0);
                        return;
                }
                if (Inlines.Contains(n.Tag) && !Holds(n)) { Inline(n, depth); return; }
                Flush('p', 0);
                Kids(n, depth);
                Flush('p', 0);
            }

            static readonly Regex Whole = new Regex(@"^(?:- )?\[[^\[\]]{1,200}\]\(([^()\s]+)\)$", RegexOptions.CultureInvariant);
            string leads = "";

            string Card(HtmlNode n)
            {
                int k = 0;
                for (HtmlNode u = n.Up; u != null && k < 8; u = u.Up, k++) if (u.Tag == "a") return Address(u.Get("href"));
                return null;
            }

            static bool Holds(HtmlNode n)
            {
                if (n.Kids == null) return false;
                foreach (HtmlNode k in n.Kids) if (k.Tag != null && (!Inlines.Contains(k.Tag) && !Never.Contains(k.Tag) || Holds(k))) return true;
                return false;
            }

            void Kids(HtmlNode n, int depth) { if (n.Kids != null) foreach (HtmlNode k in n.Kids) Block(k, depth + 1, false); }

            void Say(string t)
            {
                if (t.Length == 0) return;
                bool space = line.Length == 0 || char.IsWhiteSpace(line[line.Length - 1]);
                foreach (char c in t)
                {
                    if (char.IsWhiteSpace(c) || c == '\u200b' || c == '\u00ad' || c == '\ufeff') { if (c == '\u200b' || c == '\u00ad' || c == '\ufeff') continue; if (!space) line.Append(' '); space = true; }
                    else { line.Append(c); space = false; held++; }
                }
            }

            void Inline(HtmlNode n, int depth)
            {
                switch (n.Tag)
                {
                    case "img":
                        {
                            string alt = Regex.Replace(n.Get("alt"), @"\s+", " ").Trim();
                            if (alt.Length > 12 && alt.IndexOf(' ') > 0 && !Regex.IsMatch(alt, @"^(?:logo|icon|avatar|image|photo|picture)\b.{0,14}$|\.(?:jpe?g|png|gif|webp|svg)$", RegexOptions.IgnoreCase)) line.Append(line.Length > 0 && !char.IsWhiteSpace(line[line.Length - 1]) ? " " : "").Append("[picture: ").Append(alt.Length > 160 ? alt.Substring(0, 157) + "..." : alt).Append("] ");
                            return;
                        }
                    case "math":
                        {
                            string tex = n.Get("alttext");
                            if (tex.Length == 0) foreach (HtmlNode k in n.All()) if (k.Tag == "annotation" && k.Get("encoding").IndexOf("tex", StringComparison.OrdinalIgnoreCase) >= 0) { tex = k.Plain(); break; }
                            if (tex.Length > 0) { line.Append('$').Append(tex.Trim()).Append('$'); return; }
                            break;
                        }
                    case "a":
                        {
                            int from = line.Length, was = held;
                            Kids(n, depth);
                            linked += held - was;
                            string t = line.ToString(from, line.Length - from), to = Address(n.Get("href"));
                            string bare = t.Trim();
                            if (bare.Length == 0) return;
                            if (Regex.IsMatch(bare, @"^(?:\[\d{1,3}\]|\[[a-z]\]|#|\u00b6|\u2191|\^)$")) { line.Length = from; return; }
                            if (to == null || bare.IndexOf('\n') >= 0 || bare.IndexOf('\uE011') >= 0) return;
                            if (bare.StartsWith("[picture: ", StringComparison.Ordinal) && bare.IndexOf(']') == bare.Length - 1) return;
                            line.Length = from;
                            if (string.Equals(bare, to, StringComparison.OrdinalIgnoreCase) || to.EndsWith("//" + bare, StringComparison.OrdinalIgnoreCase)) { line.Append(t); return; }
                            line.Append(t.StartsWith(" ", StringComparison.Ordinal) ? " " : "").Append('\uE010').Append(bare).Append('\uE011').Append(to).Append('\uE012').Append(t.EndsWith(" ", StringComparison.Ordinal) ? " " : "");
                            return;
                        }
                    case "code": case "kbd": case "samp": case "tt":
                        {
                            string t = Regex.Replace(n.Plain(), @"\s+", " ").Trim();
                            if (t.Length > 0) { line.Append('`').Append(t).Append('`'); held += t.Length; }
                            return;
                        }
                    case "del": case "s": case "strike":
                        {
                            string t = n.Plain();
                            if (t.Length > 0) { line.Append("~~").Append(t).Append("~~ "); held += t.Length; }
                            return;
                        }
                    case "sup":
                        {
                            string t = n.Plain();
                            if (Regex.IsMatch(t, @"^\[?(?:\d{1,3}|[a-z]|note \d+|citation needed)\]?$") && n.First("a") != null) return;
                            if (t == "2") { line.Append('\u00b2'); return; }
                            if (t == "3") { line.Append('\u00b3'); return; }
                            if (Regex.IsMatch(t, @"^[-+\u2212]?\d+$")) { line.Append('^').Append(t); return; }
                            break;
                        }
                }
                Kids(n, depth);
            }

            string Address(string href)
            {
                href = (href ?? "").Trim();
                if (href.Length == 0 || href[0] == '#' || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)) return null;
                Uri u;
                if (at == null || !Uri.TryCreate(at, href, out u)) return href.Length > 200 ? null : href;
                if (u.Scheme != "http" && u.Scheme != "https") return u.Scheme == "mailto" || u.Scheme == "tel" ? u.OriginalString : null;
                string q = u.Query;
                if (q.Length > 1)
                {
                    List<string> keep = new List<string>();
                    foreach (string part in q.Substring(1).Split('&')) if (part.Length > 0 && !Regex.IsMatch(part, @"^(?:utm_|fbclid|gclid|mc_|ref=|ref_|source=|cmpid|icid|_ga|spm=|igshid|si=)", RegexOptions.IgnoreCase)) keep.Add(part);
                    q = keep.Count == 0 ? "" : "?" + string.Join("&", keep.ToArray());
                }
                bool same = u.Host == at.Host && u.Port == at.Port && u.Scheme == at.Scheme;
                string s = (same ? "" : u.GetLeftPart(UriPartial.Authority)) + u.AbsolutePath + q + (u.Fragment.Length > 1 && !(same && u.AbsolutePath == at.AbsolutePath) ? u.Fragment : "");
                if (same && u.AbsolutePath == at.AbsolutePath && q == at.Query) return null;
                return s.Length > 300 ? null : s;
            }

            bool Menu(HtmlNode n)
            {
                int[] z = size[n];
                if (z[2] < 5 || z[1] < z[0] * .85 || z[0] > z[2] * 34) return false;
                foreach (HtmlNode k in n.All()) if (k != n && (k.Tag == "ul" || k.Tag == "ol" || k.Tag == "p" || k.Tag == "h2" || k.Tag == "h3")) return false;
                return true;
            }

            void Row(HtmlNode n)
            {
                List<string> l = new List<string>();
                foreach (HtmlNode k in n.Kids)
                {
                    if (k.Tag != "li" || Gone(k)) continue;
                    line.Length = 0;
                    Kids(k, 0);
                    string t = Linked(Regex.Replace(line.ToString(), @"\s+", " ").Trim(), false);
                    dropped = 0;
                    if (t.Length > 0) l.Add(t);
                }
                line.Length = 0;
                linked = held = 0;
                if (l.Count > 0) blocks.Add(new WebBlock { Kind = 'n', Text = string.Join(" | ", l.ToArray()), Links = 1 });
            }

            void Code(HtmlNode n)
            {
                StringBuilder sb = new StringBuilder();
                CodeText(n, sb);
                string t = sb.ToString().Replace("\r\n", "\n").Replace('\u00a0', ' ').Trim('\n').TrimEnd();
                if (t.Trim().Length == 0) return;
                string lang = "";
                foreach (HtmlNode k in n.All())
                {
                    Match m = Regex.Match(k.Get("class") + " " + k.Get("data-lang") + " " + (k.Up != null ? k.Up.Get("class") : ""), @"(?:language|lang|highlight-source|brush:)[-: ]\s*([a-z0-9+#]+)", RegexOptions.IgnoreCase);
                    if (m.Success) { lang = m.Groups[1].Value.ToLowerInvariant(); break; }
                }
                string pad = new string(' ', Math.Max(0, indent) * 2), fence = t.IndexOf("```", StringComparison.Ordinal) >= 0 ? "~~~" : "```";
                blocks.Add(new WebBlock { Kind = 'c', Text = pad + mark.Trim() + (mark.Length > 0 ? "\n" + pad : "") + fence + lang + "\n" + (pad.Length > 0 ? pad + t.Replace("\n", "\n" + pad) : t) + "\n" + pad + fence });
                mark = "";
            }

            static void CodeText(HtmlNode n, StringBuilder sb)
            {
                if (n.Text != null) { sb.Append(n.Text); return; }
                if (n.Tag == "br") { sb.Append('\n'); return; }
                if (n.Tag == "button" || n.Tag == "script" || n.Tag == "style" || n.Tag == "svg") return;
                string c = n.Get("class");
                if (c.Length > 0 && Regex.IsMatch(c, @"line-?num|lineno|gutter|linenumber|copy|toolbar", RegexOptions.IgnoreCase) && n.Tag != "pre" && n.Tag != "code" && n.Tag != "table") return;
                bool own = n.Tag == "div" || n.Tag == "tr" || n.Tag == "li" || n.Tag == "p";
                if (own && sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Append('\n');
                if (n.Kids != null) foreach (HtmlNode k in n.Kids) CodeText(k, sb);
                if (own && sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Append('\n');
            }

            static List<HtmlNode> Rows(HtmlNode t)
            {
                List<HtmlNode> l = new List<HtmlNode>();
                if (t.Kids == null) return l;
                foreach (HtmlNode k in t.Kids)
                {
                    if (k.Tag == "tr") l.Add(k);
                    else if (k.Tag == "thead" || k.Tag == "tbody" || k.Tag == "tfoot") l.AddRange(Rows(k));
                }
                return l;
            }

            bool Data(HtmlNode t)
            {
                if (t.Get("role") == "presentation" || t.Get("role") == "none") return false;
                List<HtmlNode> rows = Rows(t);
                if (rows.Count == 0) return false;
                int wide = 0, cells = 0, heads = 0, big = 0;
                foreach (HtmlNode r in rows)
                {
                    int c = 0;
                    if (r.Kids != null)
                        foreach (HtmlNode k in r.Kids)
                        {
                            if (k.Tag != "td" && k.Tag != "th") continue;
                            c++;
                            cells++;
                            if (k.Tag == "th") heads++;
                            if (size.ContainsKey(k) && size[k][0] > 600 || k.First("table") != null) big++;
                        }
                    wide = Math.Max(wide, c);
                }
                if (wide < 2 || big * 5 > cells) return false;
                foreach (HtmlNode k in t.All()) if (k != t && k.Tag == "table" && Rows(k).Count > 1 && k.First("p") != null) return false;
                return heads > 0 || rows.Count > 1;
            }

            string Cell(HtmlNode k, int depth)
            {
                List<WebBlock> had = new List<WebBlock>(blocks);
                int was = blocks.Count, ind = indent, q = quote;
                string m = mark;
                mark = "";
                indent = quote = 0;
                Kids(k, depth);
                Flush('p', 0);
                List<string> l = new List<string>();
                for (int i = was; i < blocks.Count; i++) l.Add(blocks[i].Text.Trim());
                blocks.RemoveRange(was, blocks.Count - was);
                mark = m;
                indent = ind;
                quote = q;
                return string.Join("; ", l.ToArray()).Replace("\n", " ").Replace("|", "\\|");
            }

            void Table(HtmlNode t, int depth)
            {
                List<HtmlNode> rows = Rows(t);
                List<List<string>> grid = new List<List<string>>();
                Dictionary<int, KeyValuePair<int, string>> down = new Dictionary<int, KeyValuePair<int, string>>();
                int wide = 0;
                HtmlNode cap = null;
                foreach (HtmlNode k in t.Kids) if (k.Tag == "caption") cap = k;
                if (cap != null) { Kids(cap, depth); Flush('p', 0); }
                foreach (HtmlNode r in rows)
                {
                    if (Gone(r) || r.Kids == null) continue;
                    List<string> l = new List<string>();
                    Action hang = delegate
                    {
                        KeyValuePair<int, string> d;
                        while (down.TryGetValue(l.Count, out d) && d.Key > 0) { int at0 = l.Count; l.Add(d.Value); down[at0] = new KeyValuePair<int, string>(d.Key - 1, d.Value); }
                    };
                    foreach (HtmlNode k in r.Kids)
                    {
                        if (k.Tag != "td" && k.Tag != "th" || Gone(k)) continue;
                        hang();
                        string c = Cell(k, depth);
                        int across, high;
                        if (!int.TryParse(k.Get("colspan"), out across) || across < 1) across = 1;
                        if (!int.TryParse(k.Get("rowspan"), out high) || high < 1) high = 1;
                        for (int i = 0; i < Math.Min(across, 30); i++)
                        {
                            if (high > 1) down[l.Count] = new KeyValuePair<int, string>(Math.Min(high - 1, 200), c);
                            l.Add(i == 0 ? c : "");
                        }
                    }
                    hang();
                    if (l.TrueForAll(delegate(string s) { return s.Length == 0; })) continue;
                    wide = Math.Max(wide, l.Count);
                    grid.Add(l);
                }
                if (grid.Count == 0) return;
                for (int c = wide - 1; c >= 0; c--)
                    if (grid.TrueForAll(delegate(List<string> l) { return c >= l.Count || l[c].Length == 0; })) { foreach (List<string> l in grid) if (c < l.Count) l.RemoveAt(c); wide--; }
                if (wide < 2) { foreach (List<string> l in grid) { line.Append(string.Join(" ", l.ToArray())); Flush('p', 0); } return; }
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < grid.Count && i < 600; i++)
                {
                    while (grid[i].Count < wide) grid[i].Add("");
                    sb.Append(i > 0 ? "\n| " : "| ").Append(string.Join(" | ", grid[i].ToArray())).Append(" |");
                    if (i == 0) { sb.Append("\n|"); for (int c = 0; c < wide; c++) sb.Append(" --- |"); }
                }
                if (grid.Count > 600) sb.Append("\n(").Append(grid.Count - 600).Append(" more rows)");
                blocks.Add(new WebBlock { Kind = 't', Text = sb.ToString() });
            }
        }

        static string Day(string s)
        {
            s = (s ?? "").Trim();
            Match m = Regex.Match(s, @"^(\d{4}-\d{2}-\d{2})");
            if (m.Success) return m.Groups[1].Value;
            DateTime d;
            return s.Length > 5 && s.Length < 60 && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d) && d.Year > 1990 && d.Year < 2100 ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
        }

        static string Short(string s, int most)
        {
            s = Regex.Replace(Regex.Replace(WebUtility.HtmlDecode(s ?? ""), "<[^>]{0,400}>", " "), @"\s+", " ").Trim();
            return s.Length > most ? s.Substring(0, most - 3).TrimEnd() + "..." : s;
        }

        static void About(HtmlNode root, WebPage p)
        {
            Dictionary<string, string> meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<object> data = new List<object>();
            string when = "";
            int budget = 3000000;
            foreach (HtmlNode n in root.All())
            {
                if (n.Tag == "title" && p.Title.Length == 0 && !(n.Up != null && n.Up.Tag == "svg")) p.Title = Short(n.Plain(), 240);
                else if (n.Tag == "meta")
                {
                    string k = n.Get("property");
                    if (k.Length == 0) k = n.Get("name");
                    if (k.Length == 0) k = n.Get("itemprop");
                    if (k.Length > 0 && !meta.ContainsKey(k)) meta[k] = n.Get("content");
                }
                else if (n.Tag == "time" && when.Length == 0) when = Day(n.Get("datetime"));
                else if (n.Tag == "script" && n.Get("type").IndexOf("ld+json", StringComparison.OrdinalIgnoreCase) >= 0 && n.Kids != null && n.Kids.Count > 0)
                {
                    string t = n.Kids[0].Text ?? "";
                    budget -= t.Length;
                    if (budget > 0) { object o = Json.TryParse(t.Trim()); if (o != null) data.Add(o); }
                }
            }
            Func<string[], string> of = delegate(string[] keys) { foreach (string k in keys) { string v; if (meta.TryGetValue(k, out v) && v.Trim().Length > 0) return v.Trim(); } return ""; };
            string og = Short(of(new[] { "og:title", "twitter:title" }), 240);
            if (p.Title.Length == 0) p.Title = og;
            p.Site = Short(of(new[] { "og:site_name", "application-name" }), 60);
            p.Author = Short(of(new[] { "author", "article:author", "dc.creator", "parsely-author" }), 80);
            if (p.Author.StartsWith("http", StringComparison.OrdinalIgnoreCase)) p.Author = "";
            p.Published = Day(of(new[] { "article:published_time", "datePublished", "dc.date", "dc.date.issued", "date", "pubdate", "publish-date", "parsely-pub-date", "sailthru.date", "citation_publication_date", "dcterms.created" }));
            p.Modified = Day(of(new[] { "article:modified_time", "og:updated_time", "dateModified", "last-modified", "dcterms.modified", "revised" }));
            p.About = Short(of(new[] { "og:description", "description", "twitter:description" }), 400);
            List<Dictionary<string, object>> things = new List<Dictionary<string, object>>();
            foreach (object o in data) Things(o, things, 0);
            foreach (Dictionary<string, object> t in things)
            {
                if (p.Published.Length == 0) p.Published = Day(Json.Str(t, "datePublished"));
                if (p.Modified.Length == 0) p.Modified = Day(Json.Str(t, "dateModified"));
                if (p.Author.Length == 0 && t.ContainsKey("author")) p.Author = Short(Names(t["author"]), 80);
                string f = Fact(t);
                if (f != null && p.Facts.Count < (f.StartsWith("Product", StringComparison.Ordinal) ? 60 : 6) && !p.Facts.Contains(f)) p.Facts.Add(f);
            }
            string price = of(new[] { "product:price:amount", "og:price:amount" });
            if (price.Length > 0 && !p.Facts.Exists(delegate(string f) { return f.StartsWith("Product", StringComparison.Ordinal); })) p.Facts.Add("Price: " + price + " " + of(new[] { "product:price:currency", "og:price:currency" }));
            if (p.Published.Length == 0 && p.Modified.Length == 0) p.Published = when;
        }

        static void Things(object o, List<Dictionary<string, object>> l, int depth)
        {
            if (depth > 6 || l.Count > 60) return;
            List<object> many = o as List<object>;
            if (many != null) { foreach (object x in many) Things(x, l, depth + 1); return; }
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d == null) return;
            if (d.ContainsKey("@type")) l.Add(d);
            foreach (string k in new[] { "@graph", "mainEntity", "mainEntityOfPage", "itemListElement", "item", "hasVariant", "subjectOf" }) if (d.ContainsKey(k)) Things(d[k], l, depth + 1);
        }

        static string Names(object o)
        {
            List<object> many = o as List<object>;
            if (many != null) { List<string> l = new List<string>(); foreach (object x in many) { string s = Names(x); if (s.Length > 0 && l.Count < 4) l.Add(s); } return string.Join(", ", l.ToArray()); }
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null) return Json.Str(d, "name") ?? "";
            return o as string ?? (o is double ? ((double)o).ToString("0.######", CultureInfo.InvariantCulture) : "");
        }

        static string Last(string s) { int k = (s ?? "").LastIndexOf('/'); return k >= 0 ? s.Substring(k + 1) : s ?? ""; }

        static string Offer(object o)
        {
            List<object> many = o as List<object>;
            if (many != null)
            {
                List<string> l = new List<string>();
                foreach (object x in many) { string s = Offer(x); if (s.Length > 0 && !l.Contains(s) && l.Count < 4) l.Add(s); }
                return string.Join("; ", l.ToArray()) + (many.Count > 4 ? "; and more" : "");
            }
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d == null) return "";
            string cur = Json.Str(d, "priceCurrency") ?? "", price = Names(Json.Get(d, "price")), low = Names(Json.Get(d, "lowPrice")), high = Names(Json.Get(d, "highPrice"));
            Dictionary<string, object> spec = Json.Get(d, "priceSpecification") as Dictionary<string, object>;
            List<object> specs = Json.Get(d, "priceSpecification") as List<object>;
            if (spec == null && specs != null && specs.Count > 0) spec = specs[0] as Dictionary<string, object>;
            if (price.Length == 0 && spec != null) { price = Names(Json.Get(spec, "price")); if (cur.Length == 0) cur = Json.Str(spec, "priceCurrency") ?? ""; }
            StringBuilder sb = new StringBuilder();
            if (price.Length > 0) sb.Append(price).Append(' ').Append(cur);
            else if (low.Length > 0) sb.Append(low).Append(high.Length > 0 && high != low ? " to " + high : "").Append(' ').Append(cur);
            string stock = Last(Json.Str(d, "availability"));
            if (stock.Length > 0) sb.Append(sb.Length > 0 ? ", " : "").Append(Regex.Replace(stock, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant());
            string until = Day(Json.Str(d, "priceValidUntil")), who = Names(Json.Get(d, "seller"));
            if (until.Length > 0) sb.Append(", until ").Append(until);
            if (who.Length > 0) sb.Append(", sold by ").Append(who);
            string inner = sb.Length == 0 && d.ContainsKey("offers") ? Offer(d["offers"]) : "";
            return (inner.Length > 0 ? inner : sb.ToString()).Trim();
        }

        static string Rating(Dictionary<string, object> t)
        {
            object r = Json.Get(t, "aggregateRating");
            string v = Names(Json.Get(r, "ratingValue"));
            if (v.Length == 0) return "";
            string best = Names(Json.Get(r, "bestRating")), n = Names(Json.Get(r, "reviewCount"));
            if (n.Length == 0) n = Names(Json.Get(r, "ratingCount"));
            return "rated " + v + (best.Length > 0 && best != "5" ? " of " + best : " of 5") + (n.Length > 0 ? " by " + n : "");
        }

        static string Place(object o)
        {
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d == null) return o as string ?? "";
            object a = d.ContainsKey("address") ? d["address"] : d;
            string name = Json.Str(d, "name") ?? "";
            if (a is string) return (name.Length > 0 ? name + ", " : "") + a;
            List<string> l = new List<string>();
            if (name.Length > 0) l.Add(name);
            foreach (string k in new[] { "streetAddress", "postalCode", "addressLocality", "addressRegion", "addressCountry" }) { string v = Names(Json.Get(a, k)); if (v.Length > 0) l.Add(v); }
            return string.Join(", ", l.ToArray());
        }

        static string Fact(Dictionary<string, object> t)
        {
            object ty = t["@type"];
            string type = ty as string ?? (ty is List<object> && ((List<object>)ty).Count > 0 ? ((List<object>)ty)[0] as string : "") ?? "";
            type = Last(type);
            List<string> l = new List<string>();
            Action<string, string> put = delegate(string before, string v) { v = Short(v, 300); if (v.Length > 0) l.Add(before + v); };
            string lead = null;
            if (type == "Product" || type == "ProductGroup" || type == "Car" || type == "Book" && t.ContainsKey("offers"))
            {
                lead = "Product";
                put("", Json.Str(t, "name"));
                put("brand ", Names(Json.Get(t, "brand")));
                put("model ", Json.Str(t, "model") ?? Json.Str(t, "mpn"));
                put("price ", Offer(Json.Get(t, "offers")));
                put("", Rating(t));
                if (l.Count < 2) return null;
            }
            else if (type == "SoftwareApplication" || type == "MobileApplication" || type == "WebApplication")
            {
                lead = "Software";
                put("", Json.Str(t, "name"));
                put("version ", Names(Json.Get(t, "softwareVersion")));
                put("for ", Names(Json.Get(t, "operatingSystem")));
                put("price ", Offer(Json.Get(t, "offers")));
                put("", Rating(t));
                if (l.Count < 2) return null;
            }
            else if (type == "Recipe")
            {
                lead = "Recipe";
                put("", Json.Str(t, "name"));
                put("makes ", Names(Json.Get(t, "recipeYield")));
                put("time ", (Json.Str(t, "totalTime") ?? "").Replace("PT", "").ToLowerInvariant());
                List<object> ing = Json.Get(t, "recipeIngredient") as List<object>;
                if (ing != null) { List<string> x = new List<string>(); foreach (object i in ing) if (i is string) x.Add(Short((string)i, 90)); string all = string.Join("; ", x.ToArray()); if (all.Length > 0) l.Add("ingredients: " + (all.Length > 1500 ? all.Substring(0, 1500) + "..." : all)); }
                put("", Rating(t));
            }
            else if (type.EndsWith("Event", StringComparison.Ordinal))
            {
                lead = "Event";
                put("", Json.Str(t, "name"));
                put("starts ", (Json.Str(t, "startDate") ?? "").Replace('T', ' '));
                put("ends ", (Json.Str(t, "endDate") ?? "").Replace('T', ' '));
                put("at ", Place(Json.Get(t, "location")));
                put("tickets ", Offer(Json.Get(t, "offers")));
            }
            else if (type == "JobPosting")
            {
                lead = "Job";
                put("", Json.Str(t, "title"));
                put("at ", Names(Json.Get(t, "hiringOrganization")));
                put("in ", Place(Json.Get(t, "jobLocation")));
                put("posted ", Day(Json.Str(t, "datePosted")));
                put("open until ", Day(Json.Str(t, "validThrough")));
            }
            else if (t.ContainsKey("telephone") || t.ContainsKey("openingHours") || t.ContainsKey("openingHoursSpecification") || t.ContainsKey("address") && type != "Person")
            {
                if (type == "WebSite" || type == "WebPage") return null;
                lead = "Place";
                put("", Json.Str(t, "name"));
                put("", Place(Json.Get(t, "address")));
                put("phone ", Names(Json.Get(t, "telephone")));
                put("open ", Hours(t));
                put("", Rating(t));
                if (l.Count < 2) return null;
            }
            else if (type == "VideoObject")
            {
                lead = "Video";
                put("", Json.Str(t, "name"));
                put("length ", (Json.Str(t, "duration") ?? "").Replace("PT", "").ToLowerInvariant());
                put("uploaded ", Day(Json.Str(t, "uploadDate")));
            }
            return lead == null || l.Count == 0 ? null : lead + ": " + string.Join(", ", l.ToArray());
        }

        static string Hours(Dictionary<string, object> t)
        {
            string plain = Names(Json.Get(t, "openingHours"));
            if (plain.Length > 0) return plain;
            List<object> l = Json.Get(t, "openingHoursSpecification") as List<object>;
            if (l == null) return "";
            List<string> r = new List<string>();
            foreach (object o in l)
            {
                string days = "", open = Json.Str(o, "opens") ?? "", shut = Json.Str(o, "closes") ?? "";
                object d = Json.Get(o, "dayOfWeek");
                List<object> many = d as List<object>;
                if (many != null) { List<string> x = new List<string>(); foreach (object k in many) { string s = Last(k as string); if (s.Length > 2) x.Add(s.Substring(0, 3)); } days = string.Join("/", x.ToArray()); }
                else { days = Last(d as string); if (days.Length > 3) days = days.Substring(0, 3); }
                if (open.Length > 0 && r.Count < 10) r.Add((days + " " + (open.Length > 5 ? open.Substring(0, 5) : open) + "-" + (shut.Length > 5 ? shut.Substring(0, 5) : shut)).Trim());
            }
            return string.Join(", ", r.ToArray());
        }
    }
}
