using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed class OfficeParts : IDisposable
    {
        readonly ZipArchive zip;
        readonly Dictionary<string, ZipArchiveEntry> names = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, XmlElement> read = new Dictionary<string, XmlElement>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Dictionary<string, string[]>> links = new Dictionary<string, Dictionary<string, string[]>>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> saved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly string Folder;
        long total;

        public OfficeParts(Stream s, string folder)
        {
            Folder = folder;
            zip = new ZipArchive(s, ZipArchiveMode.Read);
            foreach (ZipArchiveEntry e in zip.Entries) names[e.FullName.Replace('\\', '/').TrimStart('/')] = e;
        }

        public void Dispose() { zip.Dispose(); }

        public bool Has(string name) { return name != null && names.ContainsKey(name); }

        public byte[] Bytes(string name)
        {
            ZipArchiveEntry e;
            if (name == null || !names.TryGetValue(name, out e) || e.Length > 120000000 || (total += e.Length) > 600000000) return null;
            using (Stream s = e.Open()) using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
        }

        public XmlElement Xml(string name)
        {
            XmlElement x;
            if (name == null) return null;
            if (read.TryGetValue(name, out x)) return x;
            byte[] b = Bytes(name);
            if (b != null)
            {
                XmlDocument d = new XmlDocument { XmlResolver = null, PreserveWhitespace = true };
                XmlReaderSettings set = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                try { using (MemoryStream ms = new MemoryStream(b)) using (XmlReader r = XmlReader.Create(ms, set)) d.Load(r); x = d.DocumentElement; }
                catch (XmlException) { x = null; }
            }
            read[name] = x;
            return x;
        }

        public Dictionary<string, string[]> Links(string part)
        {
            Dictionary<string, string[]> l;
            if (links.TryGetValue(part, out l)) return l;
            links[part] = l = new Dictionary<string, string[]>();
            int cut = part.LastIndexOf('/');
            string dir = cut < 0 ? "" : part.Substring(0, cut + 1);
            XmlElement x = Xml(dir + "_rels/" + part.Substring(cut + 1) + ".rels");
            if (x != null) foreach (XmlNode n in x.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e == null) continue;
                bool outside = e.GetAttribute("TargetMode") == "External";
                string t = e.GetAttribute("Target");
                l[e.GetAttribute("Id")] = new[] { outside ? t : Full(dir, t), e.GetAttribute("Type"), outside ? "x" : "" };
            }
            return l;
        }

        static string Full(string dir, string t)
        {
            t = Uri.UnescapeDataString(t).Replace('\\', '/');
            if (t.StartsWith("/", StringComparison.Ordinal)) return t.TrimStart('/');
            List<string> p = new List<string>((dir + t).Split('/'));
            for (int i = 0; i < p.Count; i++) if (p[i] == ".." && i > 0) { p.RemoveRange(i - 1, 2); i -= 2; } else if (p[i] == ".") p.RemoveAt(i--);
            return string.Join("/", p.ToArray());
        }

        public string Of(string part, string type)
        {
            foreach (string[] l in Links(part).Values) if (l[1].EndsWith("/" + type, StringComparison.Ordinal)) return l[0];
            return null;
        }

        public string Picture(string part, string id)
        {
            string[] l;
            if (id == null || !Links(part).TryGetValue(id, out l) || l[2] == "x") return null;
            string s;
            if (saved.TryGetValue(l[0], out s)) return s;
            byte[] b = Bytes(l[0]);
            string ext = Path.GetExtension(l[0]).ToLowerInvariant();
            if (b != null && (ext == ".emf" || ext == ".wmf" || ext == ".tif" || ext == ".tiff" || ext == ".wdp"))
            {
                try { using (MemoryStream ms = new MemoryStream(b)) using (System.Drawing.Image img = System.Drawing.Image.FromStream(ms)) using (System.Drawing.Bitmap m = new System.Drawing.Bitmap(Math.Max(1, Math.Min(2400, img.Width)), Math.Max(1, (int)(Math.Min(2400, img.Width) / (double)img.Width * img.Height)))) { using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(m)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, m.Width, m.Height); } using (MemoryStream o = new MemoryStream()) { m.Save(o, System.Drawing.Imaging.ImageFormat.Png); b = o.ToArray(); ext = ".png"; } } }
                catch (Exception) { b = null; }
            }
            if (b != null) { s = "p" + (saved.Count + 1) + ext; File.WriteAllBytes(Path.Combine(Folder, s), b); }
            saved[l[0]] = s;
            return s;
        }
    }

    abstract class OfficeView
    {
        protected const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        protected OfficeParts Parts;
        protected readonly Dictionary<string, string> Theme = new Dictionary<string, string>();
        protected string Major = "Calibri", Minor = "Calibri";
        protected readonly StringBuilder Faces = new StringBuilder();
        protected int Charts;

        protected static XmlElement C(XmlNode n, string name)
        {
            if (n == null) return null;
            foreach (XmlNode c in n.ChildNodes) if (c.LocalName == name && c is XmlElement) return (XmlElement)c;
            return null;
        }

        protected static XmlElement C(XmlNode n, string a, string b) { return C(C(n, a), b); }

        protected static IEnumerable<XmlElement> All(XmlNode n) { if (n != null) foreach (XmlNode c in n.ChildNodes) if (c is XmlElement) yield return (XmlElement)c; }

        protected static string A(XmlElement e, string name)
        {
            if (e == null) return null;
            if (e.HasAttribute(name)) return e.GetAttribute(name);
            foreach (XmlAttribute a in e.Attributes) if (a.LocalName == name) return a.Value;
            return null;
        }

        protected static string Id(XmlElement e, string name) { return e == null ? null : e.HasAttribute(name, RelNs) ? e.GetAttribute(name, RelNs) : null; }

        protected static double Num(string s, double none) { double v; return s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : none; }

        protected static string N(double v) { return Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture); }

        protected static string Esc(string s) { return (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;"); }

        protected static bool Hex(string s) { return s != null && Regex.IsMatch(s, "^[0-9A-Fa-f]{6}$"); }

        protected void ReadTheme(string part)
        {
            XmlElement t = C(Parts.Xml(part), "themeElements");
            foreach (XmlElement c in All(C(t, "clrScheme"))) { XmlElement v = C(c, "srgbClr"), y = C(c, "sysClr"); Theme[c.LocalName] = v != null ? A(v, "val") : A(y, "lastClr") ?? "000000"; }
            Looks = C(t, "fmtScheme");
            Major = A(C(C(t, "fontScheme"), "majorFont", "latin"), "typeface") ?? Major;
            Minor = A(C(C(t, "fontScheme"), "minorFont", "latin"), "typeface") ?? Minor;
        }

        protected static double[] Hsl(string hex)
        {
            int v = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            double r = (v >> 16) / 255.0, g = ((v >> 8) & 255) / 255.0, b = (v & 255) / 255.0, hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), l = (hi + lo) / 2, d = hi - lo, h = 0, s = d == 0 ? 0 : l > .5 ? d / (2 - hi - lo) : d / (hi + lo);
            if (d > 0) h = hi == r ? (g - b) / d + (g < b ? 6 : 0) : hi == g ? (b - r) / d + 2 : (r - g) / d + 4;
            return new[] { h / 6, s, l };
        }

        static double Part(double p, double q, double t) { if (t < 0) t++; if (t > 1) t--; return t < 1 / 6.0 ? p + (q - p) * 6 * t : t < .5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p; }

        protected static string Rgb(double h, double s, double l)
        {
            double q = l < .5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
            int r = (int)Math.Round((s == 0 ? l : Part(p, q, h + 1 / 3.0)) * 255), g = (int)Math.Round((s == 0 ? l : Part(p, q, h)) * 255), b = (int)Math.Round((s == 0 ? l : Part(p, q, h - 1 / 3.0)) * 255);
            return Clamp(r).ToString("X2") + Clamp(g).ToString("X2") + Clamp(b).ToString("X2");
        }

        static int Clamp(int v) { return Math.Max(0, Math.Min(255, v)); }

        static string Light(string v, double by, double plus)
        {
            int x = int.Parse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            string s = "";
            foreach (int at in new[] { 16, 8, 0 })
            {
                double c = ((x >> at) & 255) / 255.0;
                c = (c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4)) * by + plus;
                s += Clamp((int)Math.Round((c <= .0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - .055) * 255)).ToString("X2");
            }
            return s;
        }

        protected XmlElement Looks;

        protected string Styled(string list, string idx, string color)
        {
            int n = (int)Num(idx, 0), i = 0;
            if (n > 1000) return color;
            foreach (XmlElement f in All(C(Looks, list))) if (++i == n) return One(f, null, color.TrimStart('#')) ?? color;
            return color;
        }

        protected static string Blend(string a, string b, double part)
        {
            int x = int.Parse(a, NumberStyles.HexNumber, CultureInfo.InvariantCulture), y = int.Parse(b, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            Func<int, int> f = delegate(int s) { return Clamp((int)Math.Round(((x >> s) & 255) * (1 - part) + ((y >> s) & 255) * part)); };
            return f(16).ToString("X2") + f(8).ToString("X2") + f(0).ToString("X2");
        }

        protected virtual string Scheme(string name) { string v; return Theme.TryGetValue(name, out v) ? v : null; }

        protected string Paint(XmlElement holder, string none)
        {
            foreach (XmlElement c in All(holder))
            {
                string v = null;
                switch (c.LocalName)
                {
                    case "srgbClr": v = A(c, "val"); break;
                    case "sysClr": v = A(c, "lastClr") ?? "000000"; break;
                    case "schemeClr": v = A(c, "val") == "phClr" ? none : Scheme(A(c, "val")); break;
                    case "prstClr": try { System.Drawing.Color k = System.Drawing.Color.FromName((A(c, "val") ?? "black").Replace("dk", "dark").Replace("lt", "light")); v = k.R.ToString("X2") + k.G.ToString("X2") + k.B.ToString("X2"); } catch (Exception) { } break;
                    case "scrgbClr": v = ((int)(Num(A(c, "r"), 0) / 100000 * 255)).ToString("X2") + ((int)(Num(A(c, "g"), 0) / 100000 * 255)).ToString("X2") + ((int)(Num(A(c, "b"), 0) / 100000 * 255)).ToString("X2"); break;
                    default: continue;
                }
                if (!Hex(v)) return v != null && v.StartsWith("rgb", StringComparison.Ordinal) ? v : null;
                double a = 1;
                foreach (XmlElement m in All(c))
                {
                    double q = Num(A(m, "val"), 100000) / 100000;
                    double[] hsl = Hsl(v);
                    switch (m.LocalName)
                    {
                        case "alpha": a = q; break;
                        case "lumMod": v = Rgb(hsl[0], hsl[1], Math.Min(1, hsl[2] * q)); break;
                        case "lumOff": v = Rgb(hsl[0], hsl[1], Math.Max(0, Math.Min(1, hsl[2] + q))); break;
                        case "satMod": v = Rgb(hsl[0], Math.Min(1, hsl[1] * q), hsl[2]); break;
                        case "tint": v = Light(v, q, 1 - q); break;
                        case "shade": v = Light(v, q, 0); break;
                    }
                }
                if (a > .995) return "#" + v;
                int n = int.Parse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                return "rgb(" + (n >> 16) + " " + ((n >> 8) & 255) + " " + (n & 255) + " / " + N(a) + ")";
            }
            return none != null && Hex(none) ? "#" + none : none;
        }

        protected string Fill(XmlElement pr, string part, string none)
        {
            foreach (string k in new[] { "solidFill", "gradFill", "blipFill", "pattFill" }) { XmlElement f = C(pr, k); if (f != null) return One(f, part, none); }
            return null;
        }

        string One(XmlElement f, string part, string none)
        {
            if (f.LocalName == "solidFill") return Paint(f, none);
            if (f.LocalName == "gradFill")
            {
                List<KeyValuePair<double, string>> l = new List<KeyValuePair<double, string>>();
                foreach (XmlElement g in All(C(f, "gsLst"))) l.Add(new KeyValuePair<double, string>(Num(A(g, "pos"), 0) / 1000, Paint(g, none) ?? "transparent"));
                l.Sort(delegate(KeyValuePair<double, string> x, KeyValuePair<double, string> y) { return x.Key.CompareTo(y.Key); });
                if (l.Count == 0) return null;
                string stops = string.Join(", ", l.ConvertAll(delegate(KeyValuePair<double, string> x) { return x.Value + " " + N(x.Key) + "%"; }).ToArray());
                return C(f, "path") != null ? "radial-gradient(" + stops + ")" : "linear-gradient(" + N(Num(A(C(f, "lin"), "ang"), 0) / 60000 + 90) + "deg, " + stops + ")";
            }
            if (f.LocalName == "blipFill")
            {
                if (part == null) return null;
                string p = Parts.Picture(part, Id(C(f, "blip"), "embed"));
                return p == null ? null : "url(" + p + ") center / " + (C(f, "tile") != null ? "auto" : "100% 100%");
            }
            return f.LocalName == "pattFill" ? Paint(C(f, "fgClr"), none) : null;
        }

        protected string Family(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.StartsWith("+mj", StringComparison.Ordinal)) name = Major; else if (name.StartsWith("+mn", StringComparison.Ordinal)) name = Minor;
            string like = Regex.IsMatch(name, "times|georgia|garamond|cambria|serif|roman|palatino|book|baskerville|didot|slab", RegexOptions.IgnoreCase) && !Regex.IsMatch(name, "sans", RegexOptions.IgnoreCase) ? "serif" : Regex.IsMatch(name, "consol|courier|mono|code", RegexOptions.IgnoreCase) ? "monospace" : "sans-serif";
            string base1 = Regex.Replace(name, @" (Thin|ExtraLight|Light|Medium|SemiBold|Semibold|ExtraBold|Black|Heavy)$", "");
            return "'" + name.Replace("'", "") + "'" + (base1 != name ? ", '" + base1.Replace("'", "") + "'" : "") + (name == "Calibri" ? ", Carlito" : name == "Cambria" ? ", Caladea" : name == "Arial" || name == "Helvetica" ? ", 'Liberation Sans'" : name == "Times New Roman" ? ", 'Liberation Serif'" : "") + ", " + like;
        }

        protected static string Weight(string name)
        {
            Match m = Regex.Match(name ?? "", @" (Thin|ExtraLight|Light|Medium|SemiBold|Semibold|ExtraBold|Black|Heavy)$");
            if (!m.Success) return "";
            switch (m.Groups[1].Value) { case "Thin": return "font-weight:100;"; case "ExtraLight": return "font-weight:200;"; case "Light": return "font-weight:300;"; case "Medium": return "font-weight:500;"; case "ExtraBold": return "font-weight:800;"; case "Black": case "Heavy": return "font-weight:900;"; }
            return "font-weight:600;";
        }

        protected string Chart(string part, double w, double h, double size)
        {
            XmlElement x = Parts.Xml(part);
            if (x == null || w < 20 || h < 20) return "";
            System.Drawing.Color[] accents = new System.Drawing.Color[6];
            for (int i = 0; i < 6; i++) accents[i] = System.Drawing.ColorTranslator.FromHtml("#" + (Hex(Scheme("accent" + (i + 1))) ? Scheme("accent" + (i + 1)) : "4472C4"));
            string problem, svg;
            double zoom = 1;
            try
            {
                Graph g = SheetGraph.Read(x.OwnerDocument, accents, null, out problem);
                if (g == null) return "";
                string ink = Written(C(x, "txPr")) ?? Scheme("tx1");
                System.Drawing.Color tone = Workspace.ChartColors.Parse(ink == null ? "" : Hashed(ink));
                if (!tone.IsEmpty && GraphColors.Lab(tone)[0] > .62) g.Dark = true;
                if (Fonted(Minor)) g.Font = Minor;
                List<double> sizes = new List<double>();
                double pt;
                foreach (XmlNode q in x.OwnerDocument.GetElementsByTagName("*"))
                    if ((q.LocalName == "defRPr" || q.LocalName == "rPr") && double.TryParse(((XmlElement)q).GetAttribute("sz"), NumberStyles.Float, CultureInfo.InvariantCulture, out pt) && pt >= 500) sizes.Add(pt / 100 * 96 / 72);
                sizes.Sort();
                if (sizes.Count > 0)
                    for (int i = 0; i < 4; i++) zoom = Math.Max(.6, Math.Min(4, sizes[sizes.Count / 2] / PicturePen.Base((int)Math.Round(w / zoom), (int)Math.Round(h / zoom))));
                svg = GraphPaint.Svg(g, (int)Math.Round(w / zoom), (int)Math.Round(h / zoom), "en", null, 0.3f);
            }
            catch (Exception) { return ""; }
            Charts++;
            return "<span style=\"display:block;overflow:hidden;width:" + N(w) + "px;height:" + N(h) + "px\">" + (zoom == 1 ? "" : "<span style=\"display:block;transform-origin:0 0;transform:scale(" + zoom.ToString("0.###", CultureInfo.InvariantCulture) + ")\">") + Regex.Replace(svg, "<rect width=\"100%\" height=\"100%\"[^>]*/>", "") + (zoom == 1 ? "" : "</span>") + "</span>";
        }

        static bool Fonted(string name) { foreach (System.Drawing.FontFamily f in System.Drawing.FontFamily.Families) if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return true; return false; }

        static string Hashed(string c) { return Hex(c) ? "#" + c : c; }

        string Written(XmlElement text)
        {
            if (text != null) foreach (XmlNode q in text.GetElementsByTagName("*")) if (q.LocalName == "defRPr") return Paint(C((XmlElement)q, "solidFill"), null);
            return null;
        }
    }
}
