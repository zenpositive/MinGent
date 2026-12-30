using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class WebPrices
    {
        public sealed class Item { public string Name = "", Price = "", Brand = "", Stock = ""; }

        static readonly Regex Key = new Regex(@"""([A-Za-z_]*[Pp]rice[A-Za-z_]*)""\s*:\s*(?=[""\d{])", RegexOptions.CultureInvariant);
        static readonly Regex Other = new Regex(@"(?:^|_|(?<=[a-z]))(?:ex|excl|excluding|without|net|old|original|regular|list|was|before|compare|min|max|lowest|highest|range|url|label|valid|currency|id|text|per|type|suffix|prefix|base|strike|msrp|rrp|recommended|discount|unit|installment|month|monthly|shipping|deposit|rule|book|history|average|filter|group)(?:$|_|(?=[A-Z])|(?=Price|price|Vat|VAT|Tax))|^priceEx|Range$|Id$|Url$|Text$|Label$|Type$|Currency$|List$", RegexOptions.CultureInvariant);
        static readonly string[] Names = { "name", "title", "productName", "displayName", "productTitle", "heading" }, Amounts = { "gross", "withTax", "inclVat", "incVat", "current", "amount", "value", "price", "centAmount" };
        static readonly Regex Number = new Regex(@"^[^\d]{0,6}(\d{1,3}(?:[ \u00A0\u202F.,']\d{3})+|\d+)(?:[.,](\d{1,12}))?[^\d]{0,12}$", RegexOptions.CultureInvariant);

        static string Loose(string s)
        {
            if (s.IndexOf("\\\"", StringComparison.Ordinal) < 0 || Regex.Matches(s, @"\\""[A-Za-z_]*[Pp]rice[A-Za-z_]*\\""\s*:").Count == 0) return s;
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '\\' || i + 1 >= s.Length) { sb.Append(s[i]); continue; }
                char n = s[++i];
                if (n == '"' || n == '\\' || n == '/') sb.Append(n);
                else if (n == 'n' || n == 'r' || n == 't') sb.Append(' ');
                else sb.Append('\\').Append(n);
            }
            return sb.ToString();
        }

        static int Start(string s, int at)
        {
            int depth = 0;
            for (int i = at - 1, n = 0; i >= 0 && n < 60000; i--, n++)
            {
                char c = s[i];
                if (c == '}') depth++;
                else if (c == '{' && depth-- == 0) return i;
            }
            return -1;
        }

        static int End(string s, int from)
        {
            int depth = 0;
            bool text = false;
            for (int i = from, n = 0; i < s.Length && n < 120000; i++, n++)
            {
                char c = s[i];
                if (text) { if (c == '\\') i++; else if (c == '"') text = false; continue; }
                if (c == '"') text = true;
                else if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return i;
            }
            return -1;
        }

        static double Value(object v, bool cents)
        {
            double d;
            if (v is double) d = (double)v;
            else if (v is string)
            {
                Match m = Number.Match(((string)v).Trim());
                if (!m.Success) return -1;
                string frac = m.Groups[2].Value;
                d = double.Parse(Regex.Replace(m.Groups[1].Value, @"\D", "") + (frac.Length > 0 ? "." + frac : ""), CultureInfo.InvariantCulture);
            }
            else
            {
                Dictionary<string, object> o = v as Dictionary<string, object>;
                if (o == null) return -1;
                foreach (string k in Amounts)
                    if (o.ContainsKey(k) && !(o[k] is List<object>))
                    {
                        double x = Value(o[k], cents);
                        if (x > 0) return k == "centAmount" ? x / Math.Pow(10, Math.Max(0, Json.Int(o, "fractionDigits") == 0 ? 2 : Json.Int(o, "fractionDigits"))) : x;
                    }
                return -1;
            }
            return cents && d >= 1000 && d == Math.Floor(d) ? d / 100 : d;
        }

        static string Coin(Dictionary<string, object> o, object price)
        {
            string c = Json.Str(price, "currency") ?? Json.Str(price, "currencyCode") ?? Json.Str(price, "currencyIso") ?? Json.Str(o, "priceCurrency") ?? Json.Str(o, "currency") ?? Json.Str(o, "currencyCode") ?? "";
            return Regex.IsMatch(c, "^[A-Z]{3}$") ? c : "";
        }

        static string Name(Dictionary<string, object> o)
        {
            foreach (string k in Names)
            {
                string s = o.ContainsKey(k) ? o[k] as string : null;
                if (s == null) continue;
                s = Regex.Replace(System.Net.WebUtility.HtmlDecode(Regex.Replace(s, "<[^>]+>", " ")), @"\s+", " ").Trim();
                if (s.Length >= 4 && s.Length <= 180 && s.IndexOf("://", StringComparison.Ordinal) < 0) return s;
            }
            return null;
        }

        public static List<Item> Of(HtmlNode root, string coin)
        {
            List<string> all = new List<string>();
            int budget = 6000000;
            bool shopify = false;
            foreach (HtmlNode n in root.All())
            {
                if (n.Tag == "script" && n.Kids != null && n.Kids.Count > 0 && n.Get("type").IndexOf("ld+json", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    string t = n.Kids[0].Text ?? "";
                    shopify |= t.IndexOf("ShopifyAnalytics", StringComparison.Ordinal) >= 0 || t.IndexOf("Shopify.shop", StringComparison.Ordinal) >= 0;
                    if (t.Length < 60 || (budget -= t.Length) < 0 || t.IndexOf("rice", StringComparison.Ordinal) < 0) continue;
                    all.Add(Loose(t));
                }
                else if (n.Attr != null && n.Attr.Count > 0)
                    foreach (string v in n.Attr.Values)
                        if (v.Length > 60 && v[0] == '{' && v.IndexOf("rice", StringComparison.Ordinal) > 0 && (budget -= v.Length) > 0) all.Add(v);
            }
            List<Item> l = new List<Item>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int looked = 0;
            foreach (string s in all)
            {
                HashSet<int> done = new HashSet<int>();
                for (Match m = Key.Match(s); m.Success && l.Count < 60 && looked < 1500; m = m.NextMatch())
                {
                    if (Other.IsMatch(m.Groups[1].Value)) continue;
                    looked++;
                    int at = m.Index;
                    object price = null;
                    for (int up = 0; up < 4; up++)
                    {
                        int from = Start(s, at);
                        if (from < 0) break;
                        at = from;
                        if (up == 0 ? false : done.Contains(from)) break;
                        int to = End(s, from);
                        if (to < 0 || to - from > 60000) break;
                        Dictionary<string, object> o = Json.TryParse(s.Substring(from, to - from + 1)) as Dictionary<string, object>;
                        if (o == null) break;
                        if (up == 0 && o.ContainsKey(m.Groups[1].Value)) price = o[m.Groups[1].Value];
                        string name = Name(o);
                        if (name == null) continue;
                        if (!done.Add(from)) break;
                        double v = Value(price, shopify);
                        if (v <= 0 || v > 1e8) break;
                        string c = Coin(o, price), shown = (v == Math.Floor(v) ? v.ToString("0", CultureInfo.InvariantCulture) : v.ToString("0.00", CultureInfo.InvariantCulture)) + (c.Length > 0 ? " " + c : coin.Length > 0 ? " " + coin : "");
                        if (!seen.Add(name + "|" + shown)) break;
                        string brand = Json.Str(o, "brand") ?? Json.Str(o, "brand", "name") ?? Json.Str(o, "vendor") ?? Json.Str(o, "manufacturer") ?? Json.Str(o, "brandName") ?? "";
                        object has = o.ContainsKey("inStock") ? o["inStock"] : o.ContainsKey("isInStock") ? o["isInStock"] : o.ContainsKey("available") ? o["available"] : null;
                        l.Add(new Item { Name = name, Price = shown, Brand = brand.Length < 40 && name.IndexOf(brand, StringComparison.OrdinalIgnoreCase) < 0 ? brand : "", Stock = has is bool ? (bool)has ? "in stock" : "not in stock" : "" });
                        break;
                    }
                }
            }
            return l;
        }

        static string CoinOf(string html)
        {
            Match m = Regex.Match(html, @"\\?""(?:priceCurrency|currencyCode|currency|currencyIso)\\?""\s*:\s*\\?""([A-Z]{3})\\?""", RegexOptions.CultureInvariant);
            if (m.Success) return m.Groups[1].Value;
            int e = Regex.Matches(html, "\u20AC|&euro;|&#8364;").Count, p = Regex.Matches(html, "\u00A3|&pound;").Count;
            return e > 0 && e >= p ? "EUR" : p > 1 ? "GBP" : "";
        }

        public static List<Item> In(string html, HtmlNode root, string coin) { return Of(root, coin.Length > 0 ? coin : CoinOf(html)); }

        public static Item Main(List<Item> items, string title)
        {
            string t = Bare(title);
            Item best = null;
            foreach (Item i in items) { string n = Bare(i.Name); if (n.Length > 5 && t.IndexOf(n, StringComparison.Ordinal) >= 0 && (best == null || n.Length > Bare(best.Name).Length)) best = i; }
            return best;
        }

        public static string Line(Item i) { return (i.Brand.Length > 0 ? i.Brand + " " : "") + i.Name + ", " + i.Price + (i.Stock.Length > 0 ? ", " + i.Stock : ""); }

        static string Bare(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+", ""); }

        public static string Say(List<Item> items, string text)
        {
            if (items.Count == 0) return null;
            string have = Bare(text);
            List<Item> l = items.FindAll(delegate(Item i)
            {
                string n = Bare(i.Name), whole = Regex.Match(i.Price, @"^\d+").Value;
                int k = have.IndexOf(n, StringComparison.Ordinal);
                if (k < 0) return true;
                return have.IndexOf(whole, Math.Max(0, k - 200), Math.Min(have.Length - Math.Max(0, k - 200), n.Length + 700), StringComparison.Ordinal) < 0;
            });
            if (l.Count == 0 || l.Count * 3 < items.Count) return null;
            StringBuilder sb = new StringBuilder();
            foreach (Item i in l.GetRange(0, Math.Min(40, l.Count))) sb.Append("- ").Append(Line(i)).Append('\n');
            return sb.ToString().TrimEnd();
        }
    }
}
