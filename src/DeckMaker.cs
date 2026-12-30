using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MinGent
{
    sealed class OfficeArt
    {
        public Func<string, byte[]> Picture;
        public Func<OfficeFace, byte[]> Font;
        public readonly Dictionary<int, byte[]> Snaps = new Dictionary<int, byte[]>();
        public readonly Dictionary<string, byte[]> Loaded = new Dictionary<string, byte[]>();
    }

    static class OfficePictures
    {
        public static DocPicture Smaller(DocPicture p, double most)
        {
            double s = most / Math.Max(p.Width, p.Height);
            int w = Math.Max(1, (int)Math.Round(p.Width * s)), h = Math.Max(1, (int)Math.Round(p.Height * s));
            try
            {
                using (MemoryStream from = new MemoryStream(p.Data))
                using (System.Drawing.Image img = System.Drawing.Image.FromStream(from))
                using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(w, h, p.Jpeg ? System.Drawing.Imaging.PixelFormat.Format24bppRgb : System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                using (MemoryStream to = new MemoryStream())
                {
                    using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(b))
                    using (System.Drawing.Imaging.ImageAttributes at = new System.Drawing.Imaging.ImageAttributes())
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                        at.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                        g.DrawImage(img, new System.Drawing.Rectangle(0, 0, w, h), 0, 0, img.Width, img.Height, System.Drawing.GraphicsUnit.Pixel, at);
                    }
                    System.Drawing.Imaging.ImageCodecInfo codec = null;
                    if (p.Jpeg) foreach (System.Drawing.Imaging.ImageCodecInfo c in System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders()) if (c.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid) codec = c;
                    if (codec != null) using (System.Drawing.Imaging.EncoderParameters ep = new System.Drawing.Imaging.EncoderParameters(1))
                    {
                        ep.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                        b.Save(to, codec, ep);
                    }
                    else b.Save(to, System.Drawing.Imaging.ImageFormat.Png);
                    if (to.Length >= p.Data.Length) return p;
                    DocPicture q = p.Use();
                    q.Data = to.ToArray();
                    q.Width = w;
                    q.Height = h;
                    q.Jpeg = codec != null;
                    return q;
                }
            }
            catch (Exception) { return p; }
        }
    }

    sealed class TextBit
    {
        public string Text = "", Face = "Arial", Color = "000000", Link, Ground, Field;
        public object Pic, Blank;
        public double Drop, Room;
        public int Tick;
        public double Size, Alpha = 1, Gap;
        public int Weight = 400, Wide = 100, Up;
        public bool Italic, Under, Struck, Caps, Small, Break;

        public bool Says { get { return Pic == null && Blank == null && Text.Trim(' ', '\u00A0', '\u2002').Length > 0; } }
    }

    sealed class TextLines
    {
        public readonly List<TextBit> Bits = new List<TextBit>();
        public string Align = "l", Bullet, Count, MarkInk;
        public int At = 1, Lines = 1;
        public double Left, Right, Top, Bottom, Base, Last, Size, Up = .95, Down = .25, Height, Next, First;
        public double[] Box = new double[4];
        public double Hung;
        public bool Rtl, MarkBold;

        public double Natural { get { return (Up + Down) * Size; } }
        public double Unit { get { return 1.2 * Size; } }
        public static double Rise(double share, double size) { return share < 1 ? .96 * share * size : (1.2 * share - .2) * size; }
        public double Line { get { return Height > 0 ? Height : Natural; } }
        public double Hang { get { return Bullet != null ? Hung > 0 ? Hung : Size * .64 + 8 : Count != null ? Size * (At > 9 ? 1.7 : 1.15) : 0; } }

        static double D(object o, string key, double none) { object v = Json.Get(o, key); return v is double ? (double)v : none; }

        public static List<TextLines> Read(List<object> list)
        {
            List<TextLines> all = new List<TextLines>();
            if (list != null) foreach (object o in list)
            {
                TextLines p = new TextLines();
                p.Align = Json.Str(o, "al") ?? "l";
                p.Lines = Math.Max(1, (int)D(o, "lines", 1));
                p.Left = D(o, "left", 0); p.Right = D(o, "right", 0); p.Top = D(o, "top", 0); p.Bottom = D(o, "bottom", 0); p.Base = D(o, "base", 0);
                p.Size = Math.Max(1, D(o, "size", 16)); p.Up = D(o, "up", .95); p.Down = D(o, "down", .25); p.Height = D(o, "lh", 0); p.Next = D(o, "next", 0); p.First = D(o, "first", 0); p.Last = D(o, "last", p.Base + (p.Lines - 1) * p.Line);
                p.Rtl = D(o, "rtl", 0) > 0;
                List<object> box = Json.List(o, "box");
                if (box != null && box.Count == 4) for (int i = 0; i < 4; i++) p.Box[i] = Json.Num(box[i]);
                else { p.Box[0] = p.Left; p.Box[1] = p.Top; p.Box[2] = p.Right; p.Box[3] = p.Bottom; }
                object mark = Json.Get(o, "mark");
                if (mark != null) { p.Bullet = Json.Str(mark, "b"); p.Count = Json.Str(mark, "n"); p.At = (int)D(mark, "at", 1); p.MarkInk = Json.Str(mark, "c"); p.MarkBold = D(mark, "w", 400) >= 600; p.Hung = D(mark, "hang", 0); }
                List<object> runs = Json.List(o, "runs");
                if (runs != null) foreach (object r in runs)
                {
                    TextBit b = new TextBit();
                    if (D(r, "br", 0) > 0) { b.Break = true; b.Size = p.Size; if (p.Bits.Count > 0) { b.Face = p.Bits[p.Bits.Count - 1].Face; b.Color = p.Bits[p.Bits.Count - 1].Color; } p.Bits.Add(b); continue; }
                    b.Text = Json.Str(r, "s") ?? ""; b.Face = Json.Str(r, "f") ?? "Arial"; b.Size = D(r, "z", p.Size); b.Weight = (int)D(r, "w", 400); b.Wide = (int)Math.Round(D(r, "wd", 100));
                    b.Color = Json.Str(r, "c") ?? "000000"; b.Alpha = D(r, "a", 1); b.Gap = D(r, "sp", 0); b.Up = (int)D(r, "up", 0); b.Link = Json.Str(r, "link"); b.Ground = Json.Str(r, "bg");
                    b.Italic = D(r, "i", 0) > 0; b.Under = D(r, "u", 0) > 0; b.Struck = D(r, "st", 0) > 0; b.Caps = D(r, "cap", 0) > 0; b.Small = D(r, "small", 0) > 0; b.Tick = (int)D(r, "box", 0); b.Field = Json.Str(r, "name");
                    b.Pic = Json.Get(r, "pic"); b.Blank = Json.Get(r, "fld"); b.Drop = D(r, "drop", 0); b.Room = D(r, "wide", 0);
                    p.Bits.Add(b);
                }
                if (p.Bits.Count > 0) all.Add(p);
            }
            return all;
        }
    }

    sealed class DeckMaker
    {
        const string A = "http://schemas.openxmlformats.org/drawingml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", P = "http://schemas.openxmlformats.org/presentationml/2006/main";
        const string Top = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n", Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
        const string Spaces = " xmlns:a=\"" + A + "\" xmlns:r=\"" + R + "\" xmlns:p=\"" + P + "\"";
        const string Tree = "<p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>";

        sealed class Made
        {
            public string Xml;
            public double X, Y, W, H;
            public int Set;
            public bool Alone;
        }

        sealed class Image { public string Path; public int Width, Height; }

        readonly DocPackage pkg = new DocPackage();
        readonly StringBuilder types = new StringBuilder();
        readonly OfficeArt art;
        readonly HashSet<string> web = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> scheme = new Dictionary<string, string>();
        readonly Dictionary<string, OfficeFace> faces = new Dictionary<string, OfficeFace>();
        readonly Dictionary<string, Image> pictures = new Dictionary<string, Image>();
        readonly List<string> palette = new List<string>();
        readonly string lang;
        readonly double wide, high, k;
        string ground = "FFFFFF", ink = "1A1A1A", soft = "5F6368", rule = "D9DCE0", accent = "2B59C3", major = "Arial", minor = "Arial";
        double titleSize = 48, bodySize = 26, titleShare = 1;
        bool titleBold;
        double[] titleAt, firstAt;
        string titleColor, titleAnchor = "t", firstAnchor = "b";
        double firstSize;
        int media, charts, shape, rid;
        StringBuilder rels;
        string under = "FFFFFF";
        public readonly List<string> Told = new List<string>();
        public int Slides, Texts, Tables, Charts, Photos, Noted, Said;

        DeckMaker(object deck, OfficeArt art)
        {
            this.art = art;
            List<object> slides = Json.List(deck, "slides") ?? new List<object>();
            wide = slides.Count > 0 ? Math.Max(100, Json.Num(slides[0], "w")) : 1280;
            high = slides.Count > 0 ? Math.Max(100, Json.Num(slides[0], "h")) : 720;
            k = (wide >= high ? 12192000.0 : 6858000.0) / wide;
            foreach (object f in Json.List(deck, "web") ?? new List<object>()) web.Add(Convert.ToString(f, CultureInfo.InvariantCulture));
            lang = Tongue(Json.Str(deck, "lang"));
        }

        internal static string Tongue(string l)
        {
            l = (l ?? "").Trim();
            if (l.Length == 0) return "en-US";
            if (l.IndexOf('-') > 0) return l;
            try { return CultureInfo.CreateSpecificCulture(l).Name; } catch (ArgumentException) { return "en-US"; }
        }

        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        static string I(double v) { return ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture); }
        string E(double px) { return I(px * k); }
        int Sz(double px) { return Math.Max(100, (int)Math.Round(px * k / 127 / 10) * 10); }
        static string Esc(string s) { return DocXml.Esc(s ?? ""); }
        static double D(object o, string key, double none) { object v = Json.Get(o, key); return v is double ? (double)v : none; }

        public static byte[] Build(object deck, OfficeArt art, string title, out DeckMaker made)
        {
            made = new DeckMaker(deck, art);
            made.Learn(deck);
            return made.All(deck, string.IsNullOrEmpty(title) ? Json.Str(deck, "title") ?? "" : title);
        }

        static void Add(Dictionary<string, double> d, string key, double n) { double v; d.TryGetValue(key, out v); d[key] = v + n; }

        static string Most(Dictionary<string, double> d, params string[] not)
        {
            string best = null;
            foreach (KeyValuePair<string, double> e in d) if (Array.IndexOf(not, e.Key) < 0 && (best == null || e.Value > d[best])) best = e.Key;
            return best;
        }

        static double Far(string a, string b)
        {
            double s = 0;
            for (int i = 0; i < 6; i += 2) { int d = Convert.ToInt32(a.Substring(i, 2), 16) - Convert.ToInt32(b.Substring(i, 2), 16); s += d * d; }
            return Math.Sqrt(s);
        }

        internal static string Mix(string a, string b, double part)
        {
            string s = "";
            for (int i = 0; i < 6; i += 2) s += ((int)Math.Round(Convert.ToInt32(a.Substring(i, 2), 16) * (1 - part) + Convert.ToInt32(b.Substring(i, 2), 16) * part)).ToString("X2");
            return s;
        }

        void Learn(object deck)
        {
            Dictionary<string, double> grounds = new Dictionary<string, double>(), inks = new Dictionary<string, double>(), texts = new Dictionary<string, double>(), titles = new Dictionary<string, double>(), sizes = new Dictionary<string, double>(), heads = new Dictionary<string, double>(), fills = new Dictionary<string, double>(), places = new Dictionary<string, double>();
            Dictionary<string, object> kept = new Dictionary<string, object>();
            object vars = Json.Get(deck, "vars");
            int n = 0;
            foreach (object s in Json.List(deck, "slides") ?? new List<object>())
            {
                n++;
                string g = Json.Str(s, "bg", "fill", "c");
                if (g != null) Add(grounds, g, 1);
                foreach (object it in Json.List(s, "items") ?? new List<object>())
                {
                    string t = Json.Str(it, "t");
                    foreach (string where in new[] { "fill", "line" }) { string c = Json.Str(it, where, "c"); if (c != null && D(Json.Get(it, where), "a", 1) > .9) Add(fills, c, t == "box" ? 3 : 1); }
                    if (Json.List(it, "ps") == null) continue;
                    bool title = D(it, "title", 0) > 0;
                    foreach (TextLines p in TextLines.Read(Json.List(it, "ps")))
                    {
                        foreach (TextBit b in p.Bits)
                        {
                            if (b.Break) continue;
                            OfficeFace f = OfficeFace.Of(b.Face, b.Weight, b.Wide, b.Italic, web.Contains(b.Face));
                            if (title) { Add(titles, f.Family, b.Text.Length); if (n > 1 || !heads.ContainsKey("any")) { Add(heads, (f.Bold ? "b" : " ") + b.Color + "|" + N(b.Size) + "|" + N(p.Line / p.Unit), b.Text.Length); } }
                            else { Add(texts, f.Family, b.Text.Length); if (b.Size >= 14) Add(sizes, N(b.Size), b.Text.Length); }
                            Add(inks, b.Color, b.Text.Length * (title ? .3 : 1));
                        }
                        if (title)
                        {
                            double[] at = { D(it, "x", 0), D(it, "y", 0), D(it, "w", wide), D(it, "h", 60) };
                            string where = N(Math.Round(at[0] / 8)) + "," + N(Math.Round(at[1] / 8));
                            if (n == 1) { firstAt = at; firstSize = p.Size; firstAnchor = Json.Str(it, "va") ?? "t"; }
                            else { Add(places, where, 1); if (!kept.ContainsKey(where)) kept[where] = it; }
                        }
                    }
                }
            }
            ground = Most(grounds) ?? ground;
            string own = Json.Str(vars, "ink");
            ink = own != null && inks.ContainsKey(own) ? own : Most(inks, ground, "FFFFFF") ?? own ?? ink;
            accent = Json.Str(vars, "accent") ?? Most(fills, ground, ink) ?? accent;
            soft = Json.Str(vars, "soft") ?? Most(inks, ink, ground, "FFFFFF", accent) ?? soft;
            rule = Json.Str(vars, "line") ?? rule;
            major = Most(titles) ?? Most(texts) ?? "Arial";
            minor = Most(texts) ?? major;
            string size = Most(sizes), head = Most(heads), place = Most(places);
            if (size != null) bodySize = double.Parse(size, CultureInfo.InvariantCulture);
            if (head != null)
            {
                string[] h = head.Substring(1).Split('|');
                titleBold = head[0] == 'b';
                titleColor = h[0];
                titleSize = double.Parse(h[1], CultureInfo.InvariantCulture);
                titleShare = Math.Min(1.2, double.Parse(h[2], CultureInfo.InvariantCulture));
            }
            if (place != null)
            {
                object it = kept[place];
                titleAt = new[] { D(it, "x", 0), D(it, "y", 0), D(it, "w", wide), D(it, "h", 60) };
                titleAnchor = Json.Str(it, "va") ?? "t";
            }
            if (titleAt == null) titleAt = new[] { wide * .05, high * .08, wide * .9, titleSize * 2.2 };
            if (firstAt == null) firstAt = new[] { wide * .05, high * .4, wide * .9, titleSize * 2.5 };
            if (firstSize <= 0) firstSize = titleSize * 1.6;
            palette.Add(accent);
            string mark = Json.Str(vars, "mark");
            foreach (string c in new[] { mark, Json.Str(vars, "on-accent") }) if (c != null && c != ground && c != ink && !palette.Exists(delegate(string q) { return Far(q, c) < 60; })) palette.Add(c);
            List<KeyValuePair<string, double>> order = new List<KeyValuePair<string, double>>(fills);
            order.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b) { return b.Value.CompareTo(a.Value); });
            foreach (KeyValuePair<string, double> e in order) if (palette.Count < 4 && Far(e.Key, ground) > 60 && Far(e.Key, ink) > 60 && !palette.Exists(delegate(string q) { return Far(q, e.Key) < 60; })) palette.Add(e.Key);
            foreach (string c in OfficeChart.Palette) if (palette.Count < 6 && !palette.Exists(delegate(string q) { return Far(q, c) < 70; })) palette.Add(c);
            while (palette.Count < 6) palette.Add(soft);
            scheme[ground] = "bg1";
            if (!scheme.ContainsKey(ink)) scheme[ink] = "tx1";
            if (!scheme.ContainsKey(soft)) scheme[soft] = "tx2";
            if (!scheme.ContainsKey(rule)) scheme[rule] = "bg2";
            for (int i = 0; i < 6; i++) if (!scheme.ContainsKey(palette[i])) scheme[palette[i]] = "accent" + (i + 1);
        }

        string Color(string c, double alpha)
        {
            string s, a = alpha < .995 ? "<a:alpha val=\"" + I(Math.Max(0, alpha) * 100000) + "\"/>" : "";
            string tag = scheme.TryGetValue(c, out s) ? "schemeClr val=\"" + s : "srgbClr val=\"" + c;
            return "<a:" + tag + (a.Length > 0 ? "\">" + a + "</a:" + tag.Substring(0, tag.IndexOf(' ')) + ">" : "\"/>");
        }

        string Solid(string c, double alpha) { return alpha < .004 ? "<a:noFill/>" : "<a:solidFill>" + Color(c, alpha) + "</a:solidFill>"; }

        string Fill(object it, double op)
        {
            object f = Json.Get(it, "fill"), g = Json.Get(it, "grad");
            if (g != null)
            {
                StringBuilder sb = new StringBuilder("<a:gradFill rotWithShape=\"1\"><a:gsLst>");
                foreach (object s in Json.List(g, "stops") ?? new List<object>()) sb.Append("<a:gs pos=\"").Append(I(D(s, "at", 0) * 100000)).Append("\">").Append(Color(Json.Str(s, "c"), D(s, "a", 1) * op)).Append("</a:gs>");
                sb.Append("</a:gsLst>");
                if (Json.Str(g, "kind") == "radial") sb.Append("<a:path path=\"circle\"><a:fillToRect l=\"50000\" t=\"50000\" r=\"50000\" b=\"50000\"/></a:path>");
                else sb.Append("<a:lin ang=\"").Append(I(((D(g, "angle", 180) - 90) % 360 + 360) % 360 * 60000)).Append("\" scaled=\"0\"/>");
                return sb.Append("</a:gradFill>").ToString();
            }
            return f == null ? "<a:noFill/>" : Solid(Json.Str(f, "c"), D(f, "a", 1) * op);
        }

        string Stroke(object line, double op, string tag)
        {
            if (line == null) return "<a:" + tag + "><a:noFill/></a:" + tag + ">";
            string dash = Json.Str(line, "d"), cap = Json.Str(line, "cap");
            return "<a:" + tag + " w=\"" + E(D(line, "w", 1)) + (cap == null ? "" : "\" cap=\"" + cap) + "\">" + Solid(Json.Str(line, "c"), D(line, "a", 1) * op) + Dash(dash, Json.List(line, "dash")) + (cap == null ? "" : "<a:round/>") + Tip(Json.Str(line, "head"), "headEnd") + Tip(Json.Str(line, "tail"), "tailEnd") + "</a:" + tag + ">";
        }

        static string Tip(string size, string tag) { return size == null ? "" : "<a:" + tag + " type=\"triangle\" w=\"" + size + "\" len=\"" + size + "\"/>"; }

        static string Dash(string kind, List<object> own)
        {
            if (kind == null) return "";
            if (own == null || own.Count < 2) return "<a:prstDash val=\"" + (kind == "dotted" ? "sysDot" : "dash") + "\"/>";
            StringBuilder s = new StringBuilder("<a:custDash>");
            for (int i = 0; i + 1 < own.Count && i < 8; i += 2) s.Append("<a:ds d=\"").Append(I(Math.Max(.1, Json.Num(own[i])) * 100000)).Append("\" sp=\"").Append(I(Math.Max(.1, Json.Num(own[i + 1])) * 100000)).Append("\"/>");
            return s.Append("</a:custDash>").ToString();
        }

        internal static double[] Corners(object it)
        {
            List<object> r = Json.List(it, "rad");
            double[] d = new double[4];
            if (r != null) for (int i = 0; i < 4 && i < r.Count; i++) d[i] = Math.Max(0, Json.Num(r[i]));
            return d;
        }

        string Shape(double w, double h, double[] r)
        {
            double least = Math.Min(w, h);
            bool same = r[0] == r[1] && r[1] == r[2] && r[2] == r[3];
            if (same && r[0] < .3 || least <= 0) return "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom>";
            if (same && r[0] >= least / 2 - .6 && Math.Abs(w - h) < 1.2) return "<a:prstGeom prst=\"ellipse\"><a:avLst/></a:prstGeom>";
            if (same) return "<a:prstGeom prst=\"roundRect\"><a:avLst><a:gd name=\"adj\" fmla=\"val " + I(Math.Min(50000, r[0] / least * 100000)) + "\"/></a:avLst></a:prstGeom>";
            if (r[0] == r[1] && r[2] == r[3]) return "<a:prstGeom prst=\"round2SameRect\"><a:avLst><a:gd name=\"adj1\" fmla=\"val " + I(Math.Min(50000, r[0] / least * 100000)) + "\"/><a:gd name=\"adj2\" fmla=\"val " + I(Math.Min(50000, r[2] / least * 100000)) + "\"/></a:avLst></a:prstGeom>";
            const double C = .5523;
            Func<double, double, string> pt = delegate(double x, double y) { return "<a:pt x=\"" + E(x) + "\" y=\"" + E(y) + "\"/>"; };
            StringBuilder s = new StringBuilder("<a:custGeom><a:avLst/><a:gdLst/><a:ahLst/><a:cxnLst/><a:rect l=\"0\" t=\"0\" r=\"r\" b=\"b\"/><a:pathLst><a:path w=\"" + E(w) + "\" h=\"" + E(h) + "\">");
            s.Append("<a:moveTo>").Append(pt(r[0], 0)).Append("</a:moveTo><a:lnTo>").Append(pt(w - r[1], 0)).Append("</a:lnTo>");
            s.Append("<a:cubicBezTo>").Append(pt(w - r[1] + r[1] * C, 0)).Append(pt(w, r[1] - r[1] * C)).Append(pt(w, r[1])).Append("</a:cubicBezTo><a:lnTo>").Append(pt(w, h - r[2])).Append("</a:lnTo>");
            s.Append("<a:cubicBezTo>").Append(pt(w, h - r[2] + r[2] * C)).Append(pt(w - r[2] + r[2] * C, h)).Append(pt(w - r[2], h)).Append("</a:cubicBezTo><a:lnTo>").Append(pt(r[3], h)).Append("</a:lnTo>");
            s.Append("<a:cubicBezTo>").Append(pt(r[3] - r[3] * C, h)).Append(pt(0, h - r[3] + r[3] * C)).Append(pt(0, h - r[3])).Append("</a:cubicBezTo><a:lnTo>").Append(pt(0, r[0])).Append("</a:lnTo>");
            s.Append("<a:cubicBezTo>").Append(pt(0, r[0] - r[0] * C)).Append(pt(r[0] - r[0] * C, 0)).Append(pt(r[0], 0)).Append("</a:cubicBezTo><a:close/></a:path></a:pathLst></a:custGeom>");
            return s.ToString();
        }

        string Frame(double x, double y, double w, double h, double turn, string tag)
        {
            return "<" + tag + (Math.Abs(turn) > .01 ? " rot=\"" + I(((turn % 360) + 360) % 360 * 60000) + "\"" : "") + "><a:off x=\"" + E(x) + "\" y=\"" + E(y) + "\"/><a:ext cx=\"" + I(Math.Max(0, w) * k) + "\" cy=\"" + I(Math.Max(0, h) * k) + "\"/></" + tag + ">";
        }

        string Shadow(object s, double op)
        {
            if (s == null) return "";
            double x = D(s, "x", 0), y = D(s, "y", 0);
            return "<a:effectLst><a:outerShdw blurRad=\"" + E(D(s, "blur", 0)) + "\" dist=\"" + E(Math.Sqrt(x * x + y * y)) + "\" dir=\"" + I((Math.Atan2(y, x) * 180 / Math.PI + 360) % 360 * 60000) + "\" algn=\"ctr\" rotWithShape=\"0\"><a:srgbClr val=\"" + Json.Str(s, "c") + "\"><a:alpha val=\"" + I(D(s, "a", 1) * op * 100000) + "\"/></a:srgbClr></a:outerShdw></a:effectLst>";
        }

        string Link(string type, string target, bool outside)
        {
            string id = "rId" + (++rid).ToString(CultureInfo.InvariantCulture);
            rels.Append("<Relationship Id=\"").Append(id).Append("\" Type=\"").Append(type.StartsWith("http", StringComparison.Ordinal) ? type : Rel + type).Append("\" Target=\"").Append(Esc(target)).Append(outside ? "\" TargetMode=\"External\"/>" : "\"/>");
            return id;
        }

        OfficeFace Face(TextBit b)
        {
            OfficeFace f = OfficeFace.Of(b.Face, b.Weight, b.Wide, b.Italic, web.Contains(b.Face)), had;
            if (f.Web && !faces.TryGetValue(f.Key, out had)) faces[f.Key] = f;
            return f;
        }

        void Run(StringBuilder sb, string tag, TextBit b, double op, double size, bool title)
        {
            OfficeFace f = Face(b);
            sb.Append("<a:").Append(tag).Append(" lang=\"").Append(lang).Append("\" sz=\"").Append(Sz(b.Up != 0 ? size : b.Size)).Append(f.Bold ? "\" b=\"1" : "\" b=\"0").Append(b.Italic ? "\" i=\"1" : "");
            if (b.Under && string.IsNullOrEmpty(b.Link)) sb.Append("\" u=\"sng");
            if (b.Struck) sb.Append("\" strike=\"sngStrike");
            if (b.Caps || b.Small) sb.Append(b.Caps ? "\" cap=\"all" : "\" cap=\"small");
            if (b.Gap != 0) sb.Append("\" spc=\"").Append(I(b.Gap * k / 127));
            if (b.Up != 0) sb.Append(b.Up > 0 ? "\" baseline=\"30000" : "\" baseline=\"-25000");
            sb.Append("\" dirty=\"0\">").Append(Solid(b.Color, b.Alpha * op));
            string name = f.Family == major && (title || major != minor) ? "+mj-lt" : f.Family == minor ? "+mn-lt" : f.Family;
            sb.Append("<a:latin typeface=\"").Append(Esc(name)).Append("\"/><a:cs typeface=\"").Append(Esc(name.StartsWith("+", StringComparison.Ordinal) ? name.Replace("-lt", "-cs") : name)).Append("\"/>");
            string link = b.Link == null ? null : DocModel.SafeLink(b.Link);
            if (link != null && link.StartsWith("http", StringComparison.OrdinalIgnoreCase) || link != null && link.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                sb.Append("<a:hlinkClick r:id=\"").Append(Link("hyperlink", link, true)).Append("\"><a:extLst><a:ext uri=\"{A12FA001-AC4F-418D-AE19-62706E023703}\"><ahyp:hlinkClr xmlns:ahyp=\"http://schemas.microsoft.com/office/drawing/2018/hyperlinkcolor\" val=\"tx\"/></a:ext></a:extLst></a:hlinkClick>");
            sb.Append("</a:").Append(tag).Append('>');
        }

        string Paragraphs(List<TextLines> ps, double op, double left, bool title, bool firm, out double top, out double height)
        {
            StringBuilder sb = new StringBuilder();
            bool single = ps.TrueForAll(delegate(TextLines p) { return p.Lines == 1; });
            if (single && ps.Count == 1 && (!title || ps[0].Size > titleSize * 2.5)) firm = true;
            double last = 0, low = 0;
            top = 0;
            for (int i = 0; i < ps.Count; i++)
            {
                TextLines p = ps[i];
                double share = Math.Round(p.Line / p.Unit, 2);
                if (p.Height <= 0 || single && share > 1 || firm && p.Lines == 1 || p.Lines == 1 && ps.Count > 1) share = 1;
                double line = share * p.Unit, rise = TextLines.Rise(share, p.Size), before = i == 0 ? 0 : p.Base - last - rise - low, hang = p.Hang;
                if (before < 0)
                {
                    share = Math.Max(.5, share + before / p.Unit);
                    line = share * p.Unit;
                    rise = TextLines.Rise(share, p.Size);
                    before = 0;
                }
                if (i == 0) top = p.Base - rise;
                last = p.Last;
                double tail = p.Lines > 1 ? Tail(p) : p.Size;
                low = share * 1.2 * tail - TextLines.Rise(share, tail);
                sb.Append("<a:p><a:pPr marL=\"").Append(E(Math.Max(0, (p.Align == "l" || p.Align == "just" ? p.Box[0] : left) - left))).Append("\" indent=\"").Append(E(hang > 0 ? -hang : p.First)).Append("\" algn=\"").Append(p.Align).Append(p.Rtl ? "\" rtl=\"1\">" : "\">");
                sb.Append("<a:lnSpc><a:spcPct val=\"").Append(I(share * 1000) + "00").Append("\"/></a:lnSpc><a:spcBef><a:spcPts val=\"").Append(I(before * k / 127)).Append("\"/></a:spcBef>");
                if (p.MarkInk != null && (p.Bullet != null || p.Count != null)) sb.Append("<a:buClr>").Append(Color(p.MarkInk, 1)).Append("</a:buClr>");
                if (p.Bullet != null) sb.Append("<a:buFont typeface=\"Arial\"/><a:buChar char=\"").Append(Esc(p.Bullet)).Append("\"/>");
                else if (p.Count != null) sb.Append("<a:buFont typeface=\"+mj-lt\"/><a:buAutoNum type=\"").Append(p.Count).Append(p.At > 1 && (i == 0 || ps[i - 1].Count == null) ? "\" startAt=\"" + p.At : "").Append("\"/>");
                else sb.Append("<a:buNone/>");
                sb.Append("</a:pPr>");
                TextBit end = null;
                foreach (TextBit b in p.Bits)
                {
                    if (b.Break) { sb.Append("<a:br>"); Run(sb, "rPr", b, op, p.Size, title); sb.Append("</a:br>"); continue; }
                    sb.Append("<a:r>");
                    Run(sb, "rPr", b, op, p.Size, title);
                    sb.Append("<a:t>").Append(Esc(b.Text)).Append("</a:t></a:r>");
                    end = b;
                }
                if (end != null) sb.Append("<a:endParaRPr lang=\"").Append(lang).Append("\" sz=\"").Append(Sz(end.Size)).Append("\" dirty=\"0\"/>");
                sb.Append("</a:p>");
            }
            height = last + low - top;
            return sb.ToString();
        }

        static double Tail(TextLines p)
        {
            double z = 0;
            for (int i = p.Bits.Count - 1; i >= 0 && !p.Bits[i].Break; i--) z = Math.Max(z, p.Bits[i].Size);
            return z > 0 ? z : p.Size;
        }

        static double Start(List<TextLines> ps)
        {
            double left = double.MaxValue;
            foreach (TextLines p in ps) left = Math.Min(left, p.Box[0] - p.Hang);
            return left;
        }

        void Place(List<TextLines> ps, bool tight, out double x, out double w, out bool wrap)
        {
            double start = Start(ps), left = double.MaxValue, right = 0, need = 0, next = double.MaxValue;
            bool single = true;
            foreach (TextLines p in ps)
            {
                left = Math.Min(left, p.Box[0]);
                right = Math.Max(right, p.Box[2]);
                double from = p.Align == "l" || p.Align == "just" ? p.Left - start : p.Hang;
                need = Math.Max(need, p.Right - p.Left + from);
                if (p.Next > p.Right - p.Left && p.Lines > 1) next = Math.Min(next, p.Next + from);
                if (p.Lines > 1) single = false;
            }
            double room = right - start;
            wrap = true;
            if (single && tight) { wrap = false; w = need; }
            else if (single) w = Math.Max(room, need * 1.04 + 4);
            else
            {
                double lo = need * 1.012 + 2, hi = need + (next - need) * .55;
                w = lo >= hi ? (need + Math.Max(need, next)) / 2 : Math.Max(lo, Math.Min(hi, room));
            }
            string al = ps[0].Align;
            x = al == "ctr" ? (left + right) / 2 - w / 2 : al == "r" ? right - w : start;
        }

        string Body(string inset, string anchor, bool wrap, string fit, string paras, string upright)
        {
            return "<p:txBody><a:bodyPr " + (upright ?? "") + "vert=\"horz\" wrap=\"" + (wrap ? "square" : "none") + "\" " + inset + " rtlCol=\"0\" anchor=\"" + anchor + "\">" + fit + "</a:bodyPr><a:lstStyle/>" + paras + "</p:txBody>";
        }

        string Id(string name, string alt) { return "<p:cNvPr id=\"" + (++shape) + "\" name=\"" + name + " " + (shape - 1) + "\"" + (string.IsNullOrEmpty(alt) ? "" : " descr=\"" + Esc(alt) + "\"") + "/>"; }

        Made Words(object it, double op, bool first)
        {
            List<TextLines> ps = TextLines.Read(Json.List(it, "ps"));
            if (ps.Count == 0) return null;
            bool title = D(it, "title", 0) > 0, wrap;
            double x, w, top, height, turn = D(it, "rot", 0);
            Place(ps, D(it, "tight", 0) > 0, out x, out w, out wrap);
            string paras = Paragraphs(ps, op, Start(ps), title, false, out top, out height), anchor = Json.Str(it, "va") ?? "t";
            double full = height;
            if (title)
            {
                TextLines p = ps[ps.Count - 1];
                full = Math.Max(height, height + p.Unit - p.Line) * 1.02 + 1;
                if (!wrap) { wrap = true; w = w * 1.02 + 4; }
            }
            double y = anchor == "b" ? top + height - full : anchor == "ctr" ? top - (full - height) / 2 : top;
            Texts++;
            string head = "<p:sp><p:nvSpPr>" + Id(title ? "Title" : "Text", null) + "<p:cNvSpPr" + (title ? "><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph type=\"" + (first ? "ctrTitle" : "title") + "\"/></p:nvPr>" : " txBox=\"1\"/><p:nvPr/>") + "</p:nvSpPr><p:spPr>" + Frame(x, y, w, full, turn, "a:xfrm") +
                "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:noFill/></p:spPr>";
            return new Made { X = x, Y = y, W = w, H = full, Alone = title, Xml = head + Body("lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\"", anchor, wrap, title ? "<a:normAutofit/>" : "<a:spAutoFit/>", paras, null) + "</p:sp>" };
        }

        Made Box(object it, double op)
        {
            double x = D(it, "x", 0), y = D(it, "y", 0), w = D(it, "w", 0), h = D(it, "h", 0), turn = D(it, "rot", 0);
            object line = Json.Get(it, "line"), shade = Json.Get(it, "sh");
            double[] r = Corners(it);
            if (line != null)
            {
                double b = D(line, "w", 1);
                x += b / 2; y += b / 2; w -= b; h -= b;
                for (int i = 0; i < 4; i++) r[i] = Math.Max(0, r[i] - b / 2);
            }
            bool filled = Json.Get(it, "fill") != null || Json.Get(it, "grad") != null;
            string body = "<p:txBody><a:bodyPr rtlCol=\"0\" anchor=\"ctr\"/><a:lstStyle/><a:p><a:endParaRPr lang=\"" + lang + "\" dirty=\"0\"/></a:p></p:txBody>";
            List<TextLines> ps = TextLines.Read(Json.List(it, "ps"));
            if (ps.Count > 0)
            {
                double tx, tw, top, height;
                bool wrap;
                Place(ps, false, out tx, out tw, out wrap);
                bool one = ps.Count == 1 && ps[0].Lines == 1;
                string paras = Paragraphs(ps, op, Start(ps), false, one, out top, out height);
                double li = Math.Max(0, tx - x), ri = Math.Max(0, x + w - tx - tw);
                if (ps[0].Align == "ctr") li = ri = Math.Max(0, Math.Min(li, ri));
                if (one && Math.Abs(ps[0].Left + ps[0].Right - 2 * x - w) < 2.5) { li = ri = 0; paras = paras.Replace("algn=\"l\"", "algn=\"ctr\""); }
                body = Body("lIns=\"" + E(li) + "\" tIns=\"" + E(one ? 0 : Math.Max(0, top - y)) + "\" rIns=\"" + E(one && !wrap ? 0 : ri) + "\" bIns=\"0\"", one ? "ctr" : "t", wrap, "<a:noAutofit/>", paras, null);
                Texts++;
            }
            return new Made { X = x, Y = y, W = w, H = h, Xml = "<p:sp><p:nvSpPr>" + Id("Shape", Json.Str(it, "about")) + "<p:cNvSpPr/><p:nvPr/></p:nvSpPr><p:spPr>" + Frame(x, y, w, h, turn, "a:xfrm") + (D(it, "round", 0) > 0 ? "<a:prstGeom prst=\"ellipse\"><a:avLst/></a:prstGeom>" : Shape(w, h, r)) + Fill(it, op) + Stroke(line, op, "ln") + (filled ? Shadow(shade, op) : "") + "</p:spPr>" + body + "</p:sp>" };
        }

        Made Rule(object it, double op)
        {
            double x1 = D(it, "x1", 0), y1 = D(it, "y1", 0), x2 = D(it, "x2", 0), y2 = D(it, "y2", 0);
            double x = Math.Min(x1, x2), y = Math.Min(y1, y2), w = Math.Abs(x2 - x1), h = Math.Abs(y2 - y1);
            string frame = Frame(x, y, w, h, 0, "a:xfrm");
            if (x2 < x1 - .01 || y2 < y1 - .01) frame = "<a:xfrm" + (x2 < x1 - .01 ? " flipH=\"1\"" : "") + (y2 < y1 - .01 ? " flipV=\"1\"" : "") + frame.Substring("<a:xfrm".Length);
            return new Made { X = x, Y = y, W = w, H = h, Xml = "<p:cxnSp><p:nvCxnSpPr>" + Id("Line", Json.Str(it, "about")) + "<p:cNvCxnSpPr/><p:nvPr/></p:nvCxnSpPr><p:spPr>" + frame + "<a:prstGeom prst=\"line\"><a:avLst/></a:prstGeom>" + Stroke(Json.Get(it, "line"), op, "ln") + "</p:spPr></p:cxnSp>" };
        }

        Made Free(object it, double op)
        {
            double x = D(it, "x", 0), y = D(it, "y", 0), w = Math.Max(.5, D(it, "w", 0)), h = Math.Max(.5, D(it, "h", 0));
            StringBuilder s = new StringBuilder("<a:custGeom><a:avLst/><a:gdLst/><a:ahLst/><a:cxnLst/><a:rect l=\"0\" t=\"0\" r=\"r\" b=\"b\"/><a:pathLst><a:path w=\"" + E(w) + "\" h=\"" + E(h) + "\"" + (Json.Get(it, "fill") == null && Json.Get(it, "grad") == null ? " fill=\"none\"" : "") + ">");
            bool open = false;
            foreach (object o in Json.List(it, "path") ?? new List<object>())
            {
                List<object> q = o as List<object>;
                string c = q == null || q.Count == 0 ? null : q[0] as string;
                if (c == "Z") { if (open) s.Append("<a:close/>"); continue; }
                string tag = c == "M" ? "moveTo" : c == "L" ? "lnTo" : c == "C" ? "cubicBezTo" : null;
                if (tag == null || q.Count < (c == "C" ? 7 : 3)) continue;
                open = true;
                s.Append("<a:").Append(tag).Append('>');
                for (int i = 1; i + 1 < q.Count; i += 2) s.Append("<a:pt x=\"").Append(E(Json.Num(q[i]) - x)).Append("\" y=\"").Append(E(Json.Num(q[i + 1]) - y)).Append("\"/>");
                s.Append("</a:").Append(tag).Append('>');
            }
            if (!open) return null;
            s.Append("</a:path></a:pathLst></a:custGeom>");
            return new Made { X = x, Y = y, W = w, H = h, Xml = "<p:sp><p:nvSpPr>" + Id("Drawing", Json.Str(it, "about")) + "<p:cNvSpPr/><p:nvPr/></p:nvSpPr><p:spPr>" + Frame(x, y, w, h, 0, "a:xfrm") + s + Fill(it, op) + Stroke(Json.Get(it, "line"), op, "ln") + "</p:spPr><p:txBody><a:bodyPr rtlCol=\"0\" anchor=\"ctr\"/><a:lstStyle/><a:p><a:endParaRPr lang=\"" + lang + "\" dirty=\"0\"/></a:p></p:txBody></p:sp>" };
        }

        Image Keep(string key, byte[] data, double most, bool exact)
        {
            Image had;
            if (pictures.TryGetValue(key, out had)) return had;
            string trouble;
            DocPicture p = data == null ? null : DocPictures.FromBytes(data, key, out trouble);
            if (p == null) return pictures[key] = null;
            if (!exact && most > 0 && Math.Max(p.Width, p.Height) > most * 1.25) p = OfficePictures.Smaller(p, most);
            Image m = new Image { Path = "media/image" + (++media) + (p.Jpeg ? ".jpeg" : ".png"), Width = p.Width, Height = p.Height };
            pkg.Add("ppt/" + m.Path, p.Data);
            return pictures[key] = m;
        }

        static double Share(string pos, int which, double room)
        {
            string[] s = (pos ?? "50% 50%").Split(',')[0].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (which >= s.Length) return .5;
            double v;
            string t = s[which];
            if (!double.TryParse(t.Replace("%", "").Replace("px", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return .5;
            return t.EndsWith("%", StringComparison.Ordinal) ? v / 100 : Math.Abs(room) < .01 ? 0 : v / room;
        }

        internal static void Fit(double nw, double nh, string fit, string pos, ref double w, ref double h, out double l, out double t, out double r, out double b)
        {
            l = t = r = b = 0;
            if (fit == "scale-down") fit = nw <= w && nh <= h ? "none" : "contain";
            if (fit == "contain") { double s = Math.Min(w / nw, h / nh); w = nw * s; h = nh * s; }
            else if (fit == "cover" || fit == "none")
            {
                double s = fit == "none" ? 1 : Math.Max(w / nw, h / nh), vw = Math.Min(nw, w / s), vh = Math.Min(nh, h / s);
                l = (nw - vw) * Share(pos, 0, (vw - nw) * s) / nw; t = (nh - vh) * Share(pos, 1, (vh - nh) * s) / nh;
                r = 1 - l - vw / nw; b = 1 - t - vh / nh;
            }
        }

        Made Photo(object it, double op)
        {
            double x = D(it, "x", 0), y = D(it, "y", 0), w = D(it, "w", 0), h = D(it, "h", 0), turn = D(it, "rot", 0);
            string src = Json.Str(it, "src") ?? "", alt = Json.Str(it, "alt"), fit = Json.Str(it, "fit") ?? "fill", pos = Json.Str(it, "pos");
            Image m = Keep(src, art.Picture == null ? null : art.Picture(src), Math.Max(1600, Math.Max(w, h) * 2), false);
            if (m == null) { Told.Add("the picture " + src.Substring(src.LastIndexOf('/') + 1) + " could not be read, so it is missing"); return null; }
            double l, t, r, b, fw = w, fh = h;
            Fit(m.Width, m.Height, fit, pos, ref w, ref h, out l, out t, out r, out b);
            x += (fw - w) * Share(pos, 0, fw - w);
            y += (fh - h) * Share(pos, 1, fh - h);
            List<object> clip = Json.List(it, "clip");
            if (clip != null && clip.Count == 4)
            {
                double cx = Json.Num(clip[0]), cy = Json.Num(clip[1]), cw = Json.Num(clip[2]), ch = Json.Num(clip[3]), sx = (1 - l - r) / w, sy = (1 - t - b) / h;
                l += (cx - x) * sx; t += (cy - y) * sy; r += (x + w - cx - cw) * sx; b += (y + h - cy - ch) * sy;
                x = cx; y = cy; w = cw; h = ch;
            }
            string id = Link("image", "../" + m.Path, false), name = Id("Picture", alt);
            if (alt != null && alt.Length == 0) name = name.Replace("/>", "><a:extLst><a:ext uri=\"{C183D7F6-B498-43B3-948B-1728B52AA6E4}\"><adec:decorative xmlns:adec=\"http://schemas.microsoft.com/office/drawing/2017/decorative\" val=\"1\"/></a:ext></a:extLst></p:cNvPr>");
            Photos++;
            string crop = l + t + r + b < .0005 && l > -.0005 ? "" : "<a:srcRect l=\"" + I(l * 100000) + "\" t=\"" + I(t * 100000) + "\" r=\"" + I(r * 100000) + "\" b=\"" + I(b * 100000) + "\"/>";
            return new Made { X = x, Y = y, W = w, H = h, Xml = "<p:pic><p:nvPicPr>" + name + "<p:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></p:cNvPicPr><p:nvPr/></p:nvPicPr><p:blipFill><a:blip r:embed=\"" + id + "\">" + (op < .995 ? "<a:alphaModFix amt=\"" + I(op * 100000) + "\"/>" : "") + "</a:blip>" + crop + "<a:stretch><a:fillRect/></a:stretch></p:blipFill><p:spPr>" + Frame(x, y, w, h, turn, "a:xfrm") + Shape(w, h, Corners(it)) + "</p:spPr></p:pic>" };
        }

        Made Drawn(object it, double op, int slide)
        {
            int n = (int)D(it, "id", 0);
            byte[] data;
            art.Snaps.TryGetValue(n, out data);
            Image m = Keep("snap " + n, data, 0, true);
            if (m == null) return null;
            double x = D(it, "x", 0), y = D(it, "y", 0), w = D(it, "w", 0), h = D(it, "h", 0);
            string svg = Json.Str(it, "svg"), more = "", why = Json.Str(it, "why");
            if (svg != null)
            {
                string path = "media/image" + (++media) + ".svg";
                pkg.Add("ppt/" + path, svg);
                more = "<a:extLst><a:ext uri=\"{96DAC541-7B7A-43D3-8B79-37D633B846F1}\"><asvg:svgBlip xmlns:asvg=\"http://schemas.microsoft.com/office/drawing/2016/SVG/main\" r:embed=\"" + Link("image", "../" + path, false) + "\"/></a:ext></a:extLst>";
            }
            else if (w * h > wide * high * .06) Told.Add((why == "svg" || why == "canvas" ? "the drawing" : why == "video" ? "the video" : "one part") + " on slide " + slide + " is a picture there");
            string id = Link("image", "../" + m.Path, false);
            return new Made { X = x, Y = y, W = w, H = h, Xml = "<p:pic><p:nvPicPr>" + Id("Picture", Json.Str(it, "alt")) + "<p:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></p:cNvPicPr><p:nvPr/></p:nvPicPr><p:blipFill><a:blip r:embed=\"" + id + "\">" + more + "</a:blip><a:stretch><a:fillRect/></a:stretch></p:blipFill><p:spPr>" + Frame(x, y, w, h, 0, "a:xfrm") + "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr></p:pic>" };
        }

        Made Grid(object it, double op)
        {
            List<object> cols = Json.List(it, "cols"), rows = Json.List(it, "rows");
            if (cols == null || rows == null || cols.Count == 0 || rows.Count == 0) return null;
            double x = D(it, "x", 0), y = D(it, "y", 0), w = 0, h = 0;
            StringBuilder sb = new StringBuilder("<a:tbl><a:tblPr" + (Head(rows[0]) ? " firstRow=\"1\"" : "") + "/><a:tblGrid>");
            foreach (object c in cols) { w += Json.Num(c); sb.Append("<a:gridCol w=\"").Append(E(Json.Num(c))).Append("\"/>"); }
            sb.Append("</a:tblGrid>");
            foreach (object row in rows) foreach (object c in Json.List(row, "cells") ?? new List<object>())
            {
                string on = Json.Str(c, "fill", "c") != null && D(Json.Get(c, "fill"), "a", 1) > .9 ? Json.Str(c, "fill", "c") : under;
                foreach (string side in new[] { "bt", "bb", "bl", "br" })
                {
                    Dictionary<string, object> b = Json.Obj(c, side);
                    if (b == null || D(b, "a", 1) > .99) continue;
                    b["c"] = Mix(Json.Str(b, "c"), on, 1 - D(b, "a", 1));
                    b["a"] = 1.0;
                }
            }
            Edges(rows, cols.Count);
            int[] held = new int[cols.Count], over = new int[cols.Count];
            foreach (object row in rows)
            {
                double rh = D(row, "h", 20);
                h += rh;
                sb.Append("<a:tr h=\"").Append(E(rh)).Append("\">");
                Dictionary<int, object> at = new Dictionary<int, object>();
                foreach (object c in Json.List(row, "cells") ?? new List<object>()) at[(int)D(c, "col", 0)] = c;
                for (int i = 0; i < cols.Count; i++)
                {
                    object c;
                    if (held[i] > 0 && !at.ContainsKey(i))
                    {
                        int span = Math.Max(1, over[i]);
                        for (int j = 0; j < span && i + j < cols.Count; j++) { sb.Append("<a:tc").Append(j == 0 && span > 1 ? " gridSpan=\"" + span + "\"" : j > 0 ? " hMerge=\"1\"" : "").Append(" vMerge=\"1\"><a:txBody><a:bodyPr/><a:lstStyle/><a:p><a:endParaRPr lang=\"" + lang + "\"/></a:p></a:txBody><a:tcPr/></a:tc>"); held[i + j]--; }
                        i += span - 1;
                        continue;
                    }
                    if (!at.TryGetValue(i, out c)) { sb.Append("<a:tc><a:txBody><a:bodyPr/><a:lstStyle/><a:p><a:endParaRPr lang=\"" + lang + "\"/></a:p></a:txBody><a:tcPr/></a:tc>"); continue; }
                    int wideness = Math.Max(1, Math.Min(cols.Count - i, (int)D(c, "span", 1))), deep = Math.Max(1, (int)D(c, "rows", 1));
                    double cw = 0;
                    for (int j = 0; j < wideness; j++) { cw += Json.Num(cols[i + j]); if (deep > 1) { held[i + j] = deep - 1; over[i + j] = wideness; } }
                    sb.Append("<a:tc").Append(wideness > 1 ? " gridSpan=\"" + wideness + "\"" : "").Append(deep > 1 ? " rowSpan=\"" + deep + "\"" : "").Append('>').Append(Cell(c, cw, op)).Append("</a:tc>");
                    for (int j = 1; j < wideness; j++) sb.Append("<a:tc hMerge=\"1\"><a:txBody><a:bodyPr/><a:lstStyle/><a:p><a:endParaRPr lang=\"" + lang + "\"/></a:p></a:txBody><a:tcPr/></a:tc>");
                    i += wideness - 1;
                }
                sb.Append("</a:tr>");
            }
            sb.Append("</a:tbl>");
            Tables++;
            return new Made { X = x, Y = y, W = w, H = h, Alone = true, Xml = "<p:graphicFrame><p:nvGraphicFramePr>" + Id("Table", null) + "<p:cNvGraphicFramePr><a:graphicFrameLocks noGrp=\"1\"/></p:cNvGraphicFramePr><p:nvPr/></p:nvGraphicFramePr>" + Frame(x, y, w, h, 0, "p:xfrm") + "<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/table\">" + sb + "</a:graphicData></a:graphic></p:graphicFrame>" };
        }

        internal static void Edges(List<object> rows, int cols)
        {
            Dictionary<string, object>[] above = new Dictionary<string, object>[cols];
            foreach (object row in rows)
            {
                Dictionary<string, object>[] here = new Dictionary<string, object>[cols];
                foreach (object o in Json.List(row, "cells") ?? new List<object>())
                {
                    Dictionary<string, object> c = o as Dictionary<string, object>;
                    int at = (int)D(c, "col", 0), n = Math.Max(1, (int)D(c, "span", 1));
                    for (int i = at; c != null && i < at + n && i < cols; i++) if (i >= 0) here[i] = c;
                }
                for (int i = 0; i < cols; i++)
                {
                    if (here[i] == null) { here[i] = above[i]; continue; }
                    if (above[i] != null && above[i] != here[i]) Share(above[i], "bb", here[i], "bt");
                    if (i > 0 && here[i - 1] != null && here[i - 1] != here[i]) Share(here[i - 1], "br", here[i], "bl");
                }
                above = here;
            }
        }

        static void Share(Dictionary<string, object> a, string one, Dictionary<string, object> b, string two)
        {
            object x = Json.Get(a, one), y = Json.Get(b, two);
            if (x == null) a[one] = y;
            else if (y == null) b[two] = x;
        }

        static bool Head(object row)
        {
            List<object> cells = Json.List(row, "cells");
            return cells != null && cells.Count > 0 && cells.TrueForAll(delegate(object c) { return D(c, "head", 0) > 0; });
        }

        string Cell(object c, double w, double op)
        {
            List<TextLines> ps = TextLines.Read(Json.List(c, "ps"));
            List<object> pad = Json.List(c, "pad");
            double[] m = { 0, 0, 0, 0 };
            if (pad != null) for (int i = 0; i < 4 && i < pad.Count; i++) m[i] = Json.Num(pad[i]);
            string paras = "<a:p><a:endParaRPr lang=\"" + lang + "\"/></a:p>";
            if (ps.Count > 0)
            {
                double top, height, need = 0;
                foreach (TextLines p in ps) need = Math.Max(need, p.Right - p.Left);
                bool one = ps.Count == 1 && ps[0].Lines == 1;
                double lack = need * 1.035 + 3 - (w - m[0] - m[2]), extra = (ps[0].Line - ps[0].Unit) / 2;
                if (lack > 0) { string al = ps[0].Align; if (al == "r") m[0] = Math.Max(0, m[0] - lack); else if (al == "ctr") { m[0] = Math.Max(0, m[0] - lack / 2); m[2] = Math.Max(0, m[2] - lack / 2); } else m[2] = Math.Max(0, m[2] - lack); }
                m[1] = Math.Max(0, m[1] + (one ? extra : -extra));
                m[3] = Math.Max(0, m[3] + extra);
                double start = Start(ps);
                paras = Paragraphs(ps, op, start, false, one, out top, out height);
            }
            string va = Json.Str(c, "va") ?? "t";
            StringBuilder sb = new StringBuilder("<a:txBody><a:bodyPr/><a:lstStyle/>" + paras + "</a:txBody><a:tcPr marL=\"" + E(m[0]) + "\" marR=\"" + E(m[2]) + "\" marT=\"" + E(m[1]) + "\" marB=\"" + E(m[3]) + "\" anchor=\"" + va + "\">");
            sb.Append(Stroke(Json.Get(c, "bl"), op, "lnL")).Append(Stroke(Json.Get(c, "br"), op, "lnR")).Append(Stroke(Json.Get(c, "bt"), op, "lnT")).Append(Stroke(Json.Get(c, "bb"), op, "lnB")).Append(Fill(c, op));
            return sb.Append("</a:tcPr>").ToString();
        }

        Made Chart(object it, double op, int slide)
        {
            string trouble;
            object spec = Json.Get(it, "spec");
            OfficeChartSpec c = spec is Dictionary<string, object> ? OfficeChartSpec.From((Dictionary<string, object>)spec, out trouble) : null;
            if (c == null || !c.Native) return null;
            double x = D(it, "x", 0), y = D(it, "y", 0), w = D(it, "w", 0), h = D(it, "h", 0);
            int n = ++charts;
            List<string> extra = new List<string>(palette);
            extra.RemoveAt(0);
            OfficeChartLook look = new OfficeChartLook { Ink = Json.Str(it, "ink") ?? soft, Strong = ink, Grid = rule, Axis = rule, Accent = accent, Calm = Mix(soft, ground, .62), Extra = extra.ToArray(), Size = Math.Max(1000, Sz(D(it, "size", 18))), Face = "+mn-lt", Lang = lang, Width = w * k / 12700, Height = h * k / 12700 }.Seen(Json.List(it, "bars"), w, h);
            pkg.Add("ppt/charts/chart" + n + ".xml", OfficeChart.Drawn(c, look));
            pkg.Add("ppt/charts/_rels/chart" + n + ".xml.rels", OfficeChart.ChartRels("../embeddings/Microsoft_Excel_Worksheet" + n + ".xlsx"));
            pkg.Add("ppt/embeddings/Microsoft_Excel_Worksheet" + n + ".xlsx", c.Workbook());
            types.Append("<Override PartName=\"/ppt/charts/chart").Append(n).Append(".xml\" ContentType=\"").Append(OfficeChart.ChartType).Append("\"/>");
            string id = Link(OfficeChart.ChartRel, "../charts/chart" + n + ".xml", false);
            Charts++;
            return new Made { X = x, Y = y, W = w, H = h, Xml = "<p:graphicFrame><p:nvGraphicFramePr>" + Id("Chart", c.Title.Length > 0 ? c.Title : Json.Str(it, "alt")) + "<p:cNvGraphicFramePr><a:graphicFrameLocks noGrp=\"1\"/></p:cNvGraphicFramePr><p:nvPr/></p:nvGraphicFramePr>" + Frame(x, y, w, h, 0, "p:xfrm") + "<a:graphic><a:graphicData uri=\"" + OfficeChart.C + "\"><c:chart xmlns:c=\"" + OfficeChart.C + "\" r:id=\"" + id + "\"/></a:graphicData></a:graphic></p:graphicFrame>" };
        }

        string Slide(object s, int n, bool title)
        {
            List<Made> all = new List<Made>();
            under = Json.Str(s, "bg", "fill", "c") ?? ground;
            foreach (object it in Json.List(s, "items") ?? new List<object>())
            {
                string t = Json.Str(it, "t");
                double op = D(it, "op", 1);
                Made m = t == "text" ? Words(it, op, n == 1) : t == "box" ? Box(it, op) : t == "line" ? Rule(it, op) : t == "path" ? Free(it, op) : t == "pic" ? Photo(it, op) : t == "snap" ? Drawn(it, op, n) : t == "table" ? Grid(it, op) : t == "chart" ? Chart(it, op, n) : null;
                if (m == null) continue;
                m.Set = (int)D(it, "g", 0);
                all.Add(m);
            }
            StringBuilder sb = new StringBuilder(Top + "<p:sld" + Spaces + "><p:cSld>");
            object bg = Json.Get(s, "bg");
            if (Json.Get(bg, "grad") != null || Json.Str(bg, "fill", "c") != null && Json.Str(bg, "fill", "c") != ground) sb.Append("<p:bg><p:bgPr>").Append(Fill(bg, 1)).Append("<a:effectLst/></p:bgPr></p:bg>");
            sb.Append("<p:spTree>").Append(Tree);
            for (int i = 0; i < all.Count; i++)
            {
                int j = i;
                while (all[i].Set > 0 && j + 1 < all.Count && all[j + 1].Set == all[i].Set) j++;
                bool whole = j > i && !all.GetRange(i, j - i + 1).Exists(delegate(Made m) { return m.Alone; });
                for (int q = 0; whole && q < all.Count; q++) if ((q < i || q > j) && all[q].Set == all[i].Set) whole = false;
                if (!whole) { sb.Append(all[i].Xml); continue; }
                double x = double.MaxValue, y = double.MaxValue, r = double.MinValue, b = double.MinValue;
                for (int q = i; q <= j; q++) { x = Math.Min(x, all[q].X); y = Math.Min(y, all[q].Y); r = Math.Max(r, all[q].X + all[q].W); b = Math.Max(b, all[q].Y + all[q].H); }
                string at = "<a:off x=\"" + E(x) + "\" y=\"" + E(y) + "\"/><a:ext cx=\"" + E(r - x) + "\" cy=\"" + E(b - y) + "\"/>";
                sb.Append("<p:grpSp><p:nvGrpSpPr>").Append(Id("Group", null)).Append("<p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr><a:xfrm>").Append(at).Append(at.Replace("a:off", "a:chOff").Replace("a:ext", "a:chExt")).Append("</a:xfrm></p:grpSpPr>");
                for (int q = i; q <= j; q++) sb.Append(all[q].Xml);
                sb.Append("</p:grpSp>");
                i = j;
            }
            return sb.Append("</p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sld>").ToString();
        }

        string Theme(string name) { return ThemeXml(name, new[] { ink, ground, soft, rule, palette[0], palette[1], palette[2], palette[3], palette[4], palette[5], accent, soft }, major, minor); }

        internal static string ThemeXml(string name, string[] colors, string major, string minor)
        {
            name = Esc(name);
            StringBuilder t = new StringBuilder(Top + "<a:theme xmlns:a=\"" + A + "\" name=\"" + name + "\"><a:themeElements><a:clrScheme name=\"" + name + "\">");
            string[] order = { "dk1", "lt1", "dk2", "lt2", "accent1", "accent2", "accent3", "accent4", "accent5", "accent6", "hlink", "folHlink" };
            for (int i = 0; i < order.Length; i++) t.Append("<a:").Append(order[i]).Append("><a:srgbClr val=\"").Append(colors[i]).Append("\"/></a:").Append(order[i]).Append('>');
            t.Append("</a:clrScheme><a:fontScheme name=\"").Append(name).Append("\"><a:majorFont><a:latin typeface=\"").Append(Esc(major)).Append("\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:majorFont><a:minorFont><a:latin typeface=\"").Append(Esc(minor)).Append("\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:minorFont></a:fontScheme>");
            const string Fills = "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>";
            t.Append("<a:fmtScheme name=\"").Append(name).Append("\"><a:fillStyleLst>").Append(Fills).Append("</a:fillStyleLst><a:lnStyleLst>");
            foreach (int w in new[] { 9525, 19050, 28575 }) t.Append("<a:ln w=\"").Append(w).Append("\" cap=\"flat\" cmpd=\"sng\" algn=\"ctr\"><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:prstDash val=\"solid\"/></a:ln>");
            t.Append("</a:lnStyleLst><a:effectStyleLst><a:effectStyle><a:effectLst/></a:effectStyle><a:effectStyle><a:effectLst/></a:effectStyle><a:effectStyle><a:effectLst/></a:effectStyle></a:effectStyleLst><a:bgFillStyleLst>").Append(Fills).Append("</a:bgFillStyleLst></a:fmtScheme></a:themeElements>");
            t.Append("<a:objectDefaults><a:spDef><a:spPr><a:solidFill><a:schemeClr val=\"accent1\"/></a:solidFill><a:ln><a:noFill/></a:ln></a:spPr><a:bodyPr rtlCol=\"0\" anchor=\"ctr\"/><a:lstStyle/></a:spDef></a:objectDefaults><a:extraClrSchemeLst/></a:theme>");
            return t.ToString();
        }

        string Level(int n, double left, double size, bool bullet, string face, string color, double share, bool bold, double before)
        {
            string tag = "a:lvl" + n + "pPr";
            return "<" + tag + " marL=\"" + E(left) + "\" indent=\"" + E(bullet ? -size * .9 : 0) + "\" algn=\"l\" defTabSz=\"914400\" rtl=\"0\" eaLnBrk=\"1\" latinLnBrk=\"0\" hangingPunct=\"1\"><a:lnSpc><a:spcPct val=\"" + I(share * 100) + "000\"/></a:lnSpc><a:spcBef><a:spcPts val=\"" + I(before * k / 127) + "\"/></a:spcBef>" +
                (bullet ? "<a:buFont typeface=\"Arial\"/><a:buChar char=\"\u2022\"/>" : "<a:buNone/>") + "<a:defRPr sz=\"" + Sz(size) + "\"" + (bold ? " b=\"1\"" : "") + " kern=\"1200\">" + Solid(color, 1) + "<a:latin typeface=\"" + face + "\"/><a:ea typeface=\"+mn-ea\"/><a:cs typeface=\"+mn-cs\"/></a:defRPr></" + tag + ">";
        }

        string Holder(int id, string name, string ph, double x, double y, double w, double h, string anchor, string style)
        {
            return "<p:sp><p:nvSpPr><p:cNvPr id=\"" + id + "\" name=\"" + name + "\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph " + ph + "/></p:nvPr></p:nvSpPr><p:spPr>" + Frame(x, y, w, h, 0, "a:xfrm") + "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr><p:txBody><a:bodyPr vert=\"horz\" lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\" rtlCol=\"0\" anchor=\"" + anchor + "\"><a:normAutofit/></a:bodyPr>" + (style ?? "<a:lstStyle/>") + "<a:p><a:endParaRPr lang=\"" + lang + "\" dirty=\"0\"/></a:p></p:txBody></p:sp>";
        }

        string Number(int id)
        {
            double w = wide * .08, h = bodySize * 1.2, x = wide - titleAt[0] - w, y = high - Math.Max(h * 1.2, high * .075);
            return "<p:sp><p:nvSpPr><p:cNvPr id=\"" + id + "\" name=\"Slide Number\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph type=\"sldNum\" sz=\"quarter\" idx=\"12\"/></p:nvPr></p:nvSpPr><p:spPr>" + Frame(x, y, w, h, 0, "a:xfrm") + "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr><p:txBody><a:bodyPr lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\" anchor=\"ctr\"/><a:lstStyle><a:lvl1pPr algn=\"r\"><a:defRPr sz=\"" + Sz(18 * wide / 1280) + "\">" + Solid(soft, 1) + "</a:defRPr></a:lvl1pPr></a:lstStyle><a:p><a:fld id=\"{B6F15528-21DE-4FAA-801E-634DDDAF4B2B}\" type=\"slidenum\"><a:rPr lang=\"" + lang + "\"/><a:t>\u2039#\u203A</a:t></a:fld><a:endParaRPr lang=\"" + lang + "\"/></a:p></p:txBody></p:sp>";
        }

        string Layout(string name, string type, string shapes)
        {
            return Top + "<p:sldLayout" + Spaces + (type == null ? "" : " type=\"" + type + "\"") + " preserve=\"1\"><p:cSld name=\"" + name + "\"><p:spTree>" + Tree + shapes + "</p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sldLayout>";
        }

        byte[] All(object deck, string title)
        {
            List<object> slides = Json.List(deck, "slides") ?? new List<object>();
            Slides = slides.Count;
            bool notes = slides.Exists(delegate(object s) { return !string.IsNullOrEmpty(Json.Str(s, "notes")); });
            StringBuilder presRels = new StringBuilder(), ids = new StringBuilder();
            string[] fixedParts = { "slideMaster|slideMasters/slideMaster1", "theme|theme/theme1", "presProps|presProps", "viewProps|viewProps", "tableStyles|tableStyles" };
            for (int i = 0; i < fixedParts.Length; i++) presRels.Append("<Relationship Id=\"rId").Append(i + 1).Append("\" Type=\"" + Rel).Append(fixedParts[i].Split('|')[0]).Append("\" Target=\"").Append(fixedParts[i].Split('|')[1]).Append(".xml\"/>");
            if (notes) presRels.Append("<Relationship Id=\"rId6\" Type=\"" + Rel + "notesMaster\" Target=\"notesMasters/notesMaster1.xml\"/>");
            for (int i = 0; i < slides.Count; i++)
            {
                int n = i + 1;
                object s = slides[i];
                bool titled = (Json.List(s, "items") ?? new List<object>()).Exists(delegate(object it) { return D(it, "title", 0) > 0; });
                rels = new StringBuilder("<Relationship Id=\"rId1\" Type=\"" + Rel + "slideLayout\" Target=\"../slideLayouts/slideLayout" + (!titled ? 4 : n == 1 ? 1 : 3) + ".xml\"/>");
                rid = 1;
                shape = 1;
                string xml = Slide(s, n, titled), said = Json.Str(s, "notes");
                if (!string.IsNullOrEmpty(said))
                {
                    Noted++;
                    Said += said.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    Link("notesSlide", "../notesSlides/notesSlide" + n + ".xml", false);
                    pkg.Add("ppt/notesSlides/notesSlide" + n + ".xml", PptxWriter.NotesXml(said, n));
                    pkg.Add("ppt/notesSlides/_rels/notesSlide" + n + ".xml.rels", Rels("<Relationship Id=\"rId1\" Type=\"" + Rel + "notesMaster\" Target=\"../notesMasters/notesMaster1.xml\"/><Relationship Id=\"rId2\" Type=\"" + Rel + "slide\" Target=\"../slides/slide" + n + ".xml\"/>"));
                    types.Append("<Override PartName=\"/ppt/notesSlides/notesSlide").Append(n).Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.notesSlide+xml\"/>");
                }
                pkg.Add("ppt/slides/slide" + n + ".xml", xml);
                pkg.Add("ppt/slides/_rels/slide" + n + ".xml.rels", Rels(rels.ToString()));
                types.Append("<Override PartName=\"/ppt/slides/slide").Append(n).Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slide+xml\"/>");
                presRels.Append("<Relationship Id=\"rId").Append(10 + i).Append("\" Type=\"" + Rel + "slide\" Target=\"slides/slide").Append(n).Append(".xml\"/>");
                ids.Append("<p:sldId id=\"").Append(256 + i).Append("\" r:id=\"rId").Append(10 + i).Append("\"/>");
            }
            string embedded = Fonts(presRels, 10 + slides.Count);
            string head = Top + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"png\" ContentType=\"image/png\"/><Default Extension=\"jpeg\" ContentType=\"image/jpeg\"/><Default Extension=\"svg\" ContentType=\"image/svg+xml\"/>" +
                (embedded.Length > 0 ? "<Default Extension=\"fntdata\" ContentType=\"application/x-fontdata\"/>" : "") + (charts > 0 ? "<Default Extension=\"xlsx\" ContentType=\"" + OfficeChart.XlsxType + "\"/>" : "");
            const string Main = "application/vnd.openxmlformats-officedocument.presentationml.";
            string[] over = { "/ppt/presentation.xml|" + Main + "presentation.main+xml", "/ppt/slideMasters/slideMaster1.xml|" + Main + "slideMaster+xml", "/ppt/slideLayouts/slideLayout1.xml|" + Main + "slideLayout+xml", "/ppt/slideLayouts/slideLayout2.xml|" + Main + "slideLayout+xml", "/ppt/slideLayouts/slideLayout3.xml|" + Main + "slideLayout+xml", "/ppt/slideLayouts/slideLayout4.xml|" + Main + "slideLayout+xml",
                "/ppt/theme/theme1.xml|application/vnd.openxmlformats-officedocument.theme+xml", "/ppt/presProps.xml|" + Main + "presProps+xml", "/ppt/viewProps.xml|" + Main + "viewProps+xml", "/ppt/tableStyles.xml|" + Main + "tableStyles+xml", "/docProps/core.xml|application/vnd.openxmlformats-package.core-properties+xml" };
            foreach (string o in over) head += "<Override PartName=\"" + o.Split('|')[0] + "\" ContentType=\"" + o.Split('|')[1] + "\"/>";
            if (notes) head += "<Override PartName=\"/ppt/notesMasters/notesMaster1.xml\" ContentType=\"" + Main + "notesMaster+xml\"/><Override PartName=\"/ppt/theme/theme2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.theme+xml\"/>";
            pkg.Add("[Content_Types].xml", head + types + "</Types>");
            pkg.Add("_rels/.rels", Rels("<Relationship Id=\"rId1\" Type=\"" + Rel + "officeDocument\" Target=\"ppt/presentation.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/>"));
            string other = "";
            for (int i = 1; i <= 9; i++) other += Level(i, 0, 24 * wide / 1280, false, "+mn-lt", ink, 1, false, 0);
            pkg.Add("ppt/presentation.xml", Top + "<p:presentation" + Spaces + (embedded.Length > 0 ? " embedTrueTypeFonts=\"1\"" : "") + " saveSubsetFonts=\"1\" autoCompressPictures=\"0\"><p:sldMasterIdLst><p:sldMasterId id=\"2147483648\" r:id=\"rId1\"/></p:sldMasterIdLst>" + (notes ? "<p:notesMasterIdLst><p:notesMasterId r:id=\"rId6\"/></p:notesMasterIdLst>" : "") +
                "<p:sldIdLst>" + ids + "</p:sldIdLst><p:sldSz cx=\"" + E(wide) + "\" cy=\"" + E(high) + "\"/><p:notesSz cx=\"6858000\" cy=\"9144000\"/>" + embedded + "<p:defaultTextStyle><a:defPPr><a:defRPr lang=\"" + lang + "\"/></a:defPPr>" + other + "</p:defaultTextStyle></p:presentation>");
            pkg.Add("ppt/_rels/presentation.xml.rels", Rels(presRels.ToString()));
            double low = Math.Max(titleAt[1] + titleAt[3], titleAt[1] + titleSize * 2.3) + high * .045, deep = high * .9 - low;
            string face = major == minor ? "+mj-lt" : "+mj-lt", body = "";
            for (int i = 1; i <= 9; i++) body += Level(i, bodySize * .9 + bodySize * 1.2 * (i - 1), Math.Max(bodySize * (i == 1 ? 1 : .88), 18), true, "+mn-lt", ink, 1.1, false, bodySize * (i == 1 ? .5 : .25));
            string titleBox = Holder(2, "Title", "type=\"title\"", titleAt[0], titleAt[1], Math.Min(wide - 2 * titleAt[0], wide * .9), titleSize * 2.3, titleAnchor, null);
            string[] layouts = {
                Layout("Title slide", "title", Holder(2, "Title", "type=\"ctrTitle\"", firstAt[0], firstAnchor == "b" ? firstAt[1] + firstAt[3] - firstSize * 2.4 : firstAt[1], wide - 2 * firstAt[0], firstSize * 2.4, firstAnchor, "<a:lstStyle><a:lvl1pPr><a:defRPr sz=\"" + Sz(firstSize) + "\"/></a:lvl1pPr></a:lstStyle>")),
                Layout("Title and text", "obj", titleBox + Holder(3, "Text", "idx=\"1\"", titleAt[0], low, wide - 2 * titleAt[0], deep, "t", null) + Number(4)),
                Layout("Title only", "titleOnly", titleBox + Number(3)),
                Layout("Empty", "blank", Number(2)) };
            StringBuilder mr = new StringBuilder(), li = new StringBuilder();
            for (int i = 0; i < layouts.Length; i++)
            {
                pkg.Add("ppt/slideLayouts/slideLayout" + (i + 1) + ".xml", layouts[i]);
                pkg.Add("ppt/slideLayouts/_rels/slideLayout" + (i + 1) + ".xml.rels", Rels("<Relationship Id=\"rId1\" Type=\"" + Rel + "slideMaster\" Target=\"../slideMasters/slideMaster1.xml\"/>"));
                mr.Append("<Relationship Id=\"rId").Append(i + 1).Append("\" Type=\"" + Rel + "slideLayout\" Target=\"../slideLayouts/slideLayout").Append(i + 1).Append(".xml\"/>");
                li.Append("<p:sldLayoutId id=\"").Append(2147483649 + i).Append("\" r:id=\"rId").Append(i + 1).Append("\"/>");
            }
            const string Map = "<p:clrMap bg1=\"lt1\" tx1=\"dk1\" bg2=\"lt2\" tx2=\"dk2\" accent1=\"accent1\" accent2=\"accent2\" accent3=\"accent3\" accent4=\"accent4\" accent5=\"accent5\" accent6=\"accent6\" hlink=\"hlink\" folHlink=\"folHlink\"/>";
            pkg.Add("ppt/slideMasters/slideMaster1.xml", Top + "<p:sldMaster" + Spaces + "><p:cSld><p:bg><p:bgPr>" + Solid(ground, 1) + "<a:effectLst/></p:bgPr></p:bg><p:spTree>" + Tree + titleBox + Holder(3, "Text", "type=\"body\" idx=\"1\"", titleAt[0], low, wide - 2 * titleAt[0], deep, "t", null) + Number(4) + "</p:spTree></p:cSld>" + Map + "<p:sldLayoutIdLst>" + li + "</p:sldLayoutIdLst><p:txStyles><p:titleStyle>" + Level(1, 0, titleSize, false, face, titleColor ?? ink, titleShare, titleBold, 0) + "</p:titleStyle><p:bodyStyle>" + body + "</p:bodyStyle><p:otherStyle>" + other + "</p:otherStyle></p:txStyles></p:sldMaster>");
            pkg.Add("ppt/slideMasters/_rels/slideMaster1.xml.rels", Rels(mr + "<Relationship Id=\"rId" + (layouts.Length + 1) + "\" Type=\"" + Rel + "theme\" Target=\"../theme/theme1.xml\"/>"));
            string named = title.Length > 0 && title.Length < 60 ? title : "Deck";
            pkg.Add("ppt/theme/theme1.xml", Theme(named));
            if (notes)
            {
                pkg.Add("ppt/theme/theme2.xml", Theme("Notes"));
                pkg.Add("ppt/notesMasters/notesMaster1.xml", PptxWriter.NotesMaster());
                pkg.Add("ppt/notesMasters/_rels/notesMaster1.xml.rels", Rels("<Relationship Id=\"rId1\" Type=\"" + Rel + "theme\" Target=\"../theme/theme2.xml\"/>"));
            }
            pkg.Add("ppt/presProps.xml", Top + "<p:presentationPr" + Spaces + "/>");
            pkg.Add("ppt/viewProps.xml", Top + "<p:viewPr" + Spaces + "><p:normalViewPr><p:restoredLeft sz=\"15620\"/><p:restoredTop sz=\"94660\"/></p:normalViewPr><p:gridSpacing cx=\"76200\" cy=\"76200\"/></p:viewPr>");
            pkg.Add("ppt/tableStyles.xml", Top + "<a:tblStyleLst xmlns:a=\"" + A + "\" def=\"{5C22544A-7EE6-4342-B048-85BDC9FD1C3A}\"/>");
            pkg.Add("docProps/core.xml", DocXml.Core(title, DocXml.Author(), DateTime.UtcNow));
            return pkg.ToBytes();
        }

        static string Rels(string inner) { return Top + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" + inner + "</Relationships>"; }

        string Fonts(StringBuilder presRels, int next)
        {
            StringBuilder sb = new StringBuilder();
            SortedDictionary<string, SortedDictionary<string, string>> families = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
            List<string> missing = new List<string>();
            int n = 0;
            foreach (OfficeFace f in faces.Values)
            {
                byte[] raw = art.Font == null ? null : art.Font(f), ttf = raw == null ? null : OfficeFonts.Renamed(raw, f.Family, f.Bold, f.Italic), eot = ttf == null ? null : OfficeFonts.Eot(ttf, f.Family, f.Bold, f.Italic);
                if (eot == null) { if (!missing.Contains(f.Family)) missing.Add(f.Family); continue; }
                pkg.Add("ppt/fonts/font" + (++n) + ".fntdata", eot);
                string id = "rId" + next++;
                presRels.Append("<Relationship Id=\"").Append(id).Append("\" Type=\"" + Rel + "font\" Target=\"fonts/font").Append(n).Append(".fntdata\"/>");
                SortedDictionary<string, string> set;
                if (!families.TryGetValue(f.Family, out set)) families[f.Family] = set = new SortedDictionary<string, string>(StringComparer.Ordinal);
                set[f.Bold && f.Italic ? "4 boldItalic" : f.Italic ? "3 italic" : f.Bold ? "2 bold" : "1 regular"] = id;
            }
            foreach (KeyValuePair<string, SortedDictionary<string, string>> e in families)
            {
                sb.Append("<p:embeddedFont><p:font typeface=\"").Append(Esc(e.Key)).Append("\" pitchFamily=\"2\" charset=\"0\"/>");
                foreach (KeyValuePair<string, string> w in e.Value) sb.Append("<p:").Append(w.Key.Substring(2)).Append(" r:id=\"").Append(w.Value).Append("\"/>");
                sb.Append("</p:embeddedFont>");
            }
            if (missing.Count > 0) Told.Add("the typeface " + string.Join(" and ", missing.ToArray()) + " could not be put into the file; where it isn't installed another one shows");
            return sb.Length > 0 ? "<p:embeddedFontLst>" + sb + "</p:embeddedFontLst>" : "";
        }
    }
}
