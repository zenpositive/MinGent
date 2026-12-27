using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MinGent
{
    sealed class PaperMaker
    {
        const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        const string Top = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n", Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
        const string Spaces = " xmlns:w=\"" + W + "\" xmlns:r=\"" + R + "\" xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" xmlns:a=\"" + A + "\" xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\" xmlns:c=\"http://schemas.openxmlformats.org/drawingml/2006/chart\" xmlns:mc=\"http://schemas.openxmlformats.org/markup-compatibility/2006\" xmlns:wps=\"http://schemas.microsoft.com/office/word/2010/wordprocessingShape\" xmlns:w14=\"http://schemas.microsoft.com/office/word/2010/wordml\"";

        sealed class Look
        {
            public string Face = "Arial", Color = "000000";
            public double Size = 14;
            public bool Bold, Italic, Caps;
            public double Gap;
            public OfficeFace Real;
            public string Key { get { return Face + "|" + (Bold ? "b" : "") + (Italic ? "i" : "") + (Caps ? "c" : "") + "|" + N(Size) + "|" + Color + "|" + N(Gap); } }
        }

        sealed class Style
        {
            public string Id, Name, Based;
            public Look Look;
            public double Share = 1.2, Before, After, Right;
            public int Level = -1;
            public string Align = "l";
            public object Above;
            public double AboveSpace;
            public readonly Dictionary<string, double> Looks = new Dictionary<string, double>(), Shares = new Dictionary<string, double>(), Aligns = new Dictionary<string, double>();
            public readonly Dictionary<string, Look> Known = new Dictionary<string, Look>();
            public readonly List<double> Gaps = new List<double>(), Heads = new List<double>(), Rights = new List<double>();
            public int Count, Ruled;
        }

        readonly OfficeArt art;
        readonly DocPackage pkg = new DocPackage();
        readonly StringBuilder types = new StringBuilder(), rels = new StringBuilder(), nums = new StringBuilder(), abstracts = new StringBuilder();
        readonly HashSet<string> web = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, OfficeFace> faces = new Dictionary<string, OfficeFace>();
        readonly Dictionary<string, Style> styles = new Dictionary<string, Style>();
        readonly Dictionary<string, KeyValuePair<string, DocPicture>> pictures = new Dictionary<string, KeyValuePair<string, DocPicture>>();
        readonly Dictionary<string, int> lists = new Dictionary<string, int>();
        readonly Dictionary<string, SortedDictionary<int, string>> levels = new Dictionary<string, SortedDictionary<int, string>>();
        readonly string lang;
        string ground = "FFFFFF", accent = "2B59C3", soft = "5F6368", rule = "D9DCE0", ink = "1A1A1A", pending;
        bool single;
        int rid = 10, media, charts, shape, numbers;
        public readonly List<string> Told = new List<string>();
        public int Paragraphs, Tables, Charts, Photos;
        public int Fields { get { return control - 1000; } }

        static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        static string I(double v) { return ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture); }
        static string Tw(double px) { return I(px * 15); }
        static string Emu(double px) { return I(px * 9525); }
        static string Esc(string s) { return DocXml.Esc(s ?? ""); }
        static double D(object o, string key, double none) { object v = Json.Get(o, key); return v is double ? (double)v : none; }

        PaperMaker(object paper, OfficeArt art)
        {
            this.art = art;
            foreach (object f in Json.List(paper, "web") ?? new List<object>()) web.Add(Convert.ToString(f, CultureInfo.InvariantCulture));
            lang = DeckMaker.Tongue(Json.Str(paper, "lang"));
            object vars = Json.Get(paper, "vars");
            accent = Json.Str(vars, "accent") ?? accent;
            soft = Json.Str(vars, "soft") ?? soft;
            rule = Json.Str(vars, "line") ?? rule;
            ink = Json.Str(vars, "ink") ?? ink;
        }

        public static byte[] Build(object paper, OfficeArt art, string title, out PaperMaker made)
        {
            made = new PaperMaker(paper, art);
            return made.All(paper, string.IsNullOrEmpty(title) ? Json.Str(paper, "title") ?? "" : title);
        }

        string Flat(string c, double a, string on) { return a > .99 || c == null ? c : DeckMaker.Mix(c, on ?? ground, 1 - a); }

        Look LookOf(TextBit b)
        {
            OfficeFace f = OfficeFace.Of(b.Face, b.Weight, b.Wide, b.Italic, web.Contains(b.Face));
            return new Look { Face = f.Family, Bold = f.Bold, Italic = f.Italic, Size = b.Size, Color = Flat(b.Color, b.Alpha, null), Gap = b.Gap, Caps = b.Caps, Real = f };
        }

        string StyleOf(object b)
        {
            string tag = Json.Str(b, "tag") ?? "p", cls = Json.Str(b, "cls") ?? "";
            if (Json.Get(b, "toc") != null) return "TOC" + Math.Max(1, Math.Min(9, (int)D(Json.Get(b, "toc"), "lvl", 1)));
            if (tag.Length == 2 && tag[0] == 'h' && char.IsDigit(tag[1]))
            {
                int n = tag[1] - '0';
                if (single) n--;
                return n <= 0 ? "Title" : "Heading" + n;
            }
            if (Json.Get(b, "p", "mark") != null) return Json.Str(b, "p", "mark", "b") != null ? "ListBullet" : "ListNumber";
            if (Json.Get(b, "p", "num") != null) return "Clause" + (D(Json.Get(b, "p", "num"), "lvl", 0) + 1).ToString("0", CultureInfo.InvariantCulture);
            if (tag == "figcaption" || tag == "caption") return "Caption";
            if (tag == "blockquote") return "Quote";
            if (cls.Length > 1 && cls.Length < 30)
            {
                StringBuilder s = new StringBuilder();
                foreach (char c in cls) if (char.IsLetterOrDigit(c) && c < 128) s.Append(c);
                if (s.Length > 1 && char.IsLetter(s[0])) return char.ToUpperInvariant(s[0]) + s.ToString(1, s.Length - 1);
            }
            return "Normal";
        }

        static string NameOf(string id)
        {
            if (id.StartsWith("Heading", StringComparison.Ordinal)) return "heading " + id.Substring(7);
            if (id == "ListBullet") return "List Bullet";
            if (id == "ListNumber") return "List Number";
            if (id == "Caption") return "caption";
            if (id.StartsWith("TOC", StringComparison.Ordinal) && id.Length == 4) return "toc " + id.Substring(3);
            if (id.StartsWith("Clause", StringComparison.Ordinal) && id.Length == 7) return "Clause " + id.Substring(6);
            return id;
        }

        static void Add(Dictionary<string, double> d, string key, double n) { double v; d.TryGetValue(key, out v); d[key] = v + n; }

        static string Most(Dictionary<string, double> d)
        {
            string best = null;
            foreach (KeyValuePair<string, double> e in d) if (best == null || e.Value > d[best]) best = e.Key;
            return best;
        }

        static double Middle(List<double> l)
        {
            if (l.Count == 0) return 0;
            List<double> s = new List<double>(l);
            s.Sort();
            return s[s.Count / 2];
        }

        static IEnumerable<List<object>> Within(object b)
        {
            yield return Json.List(b, "blocks");
            foreach (object r in Json.List(b, "rows") ?? Json.List(b, "it", "rows") ?? new List<object>())
                foreach (object c in Json.List(r, "cells") ?? new List<object>()) yield return Json.List(c, "blocks");
        }

        static void Heads(List<object> blocks, Dictionary<string, int> tags)
        {
            foreach (object b in blocks ?? new List<object>())
            {
                string t = Json.Str(b, "tag");
                if (t != null) { int n; tags.TryGetValue(t, out n); tags[t] = n + 1; }
                foreach (List<object> l in Within(b)) Heads(l, tags);
            }
        }

        void Learn(List<object> blocks, double right, bool cell)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                object b = blocks[i];
                string kind = Json.Str(b, "k");
                if (kind == "grid") { List<object> e = Json.List(b, "edges"); foreach (object r in Json.List(b, "rows")) foreach (object c in Json.List(r, "cells")) Learn(Json.List(c, "blocks"), Edge(e, c), true); continue; }
                if (kind == "table") { foreach (object r in Json.List(b, "it", "rows") ?? new List<object>()) foreach (object c in Json.List(r, "cells") ?? new List<object>()) if (Json.List(c, "blocks") != null) Learn(Json.List(c, "blocks"), D(c, "x1", right), true); continue; }
                if (kind == "box" || kind == "cols") { Learn(Json.List(b, "blocks"), kind == "box" ? D(b, "x1", right) - Pad(b, 1) : right, cell || kind == "box"); continue; }
                if (kind != "p") continue;
                List<TextLines> ps = TextLines.Read(new List<object> { Json.Get(b, "p") });
                if (ps.Count == 0) continue;
                TextLines p = ps[0];
                string id = StyleOf(b);
                Style s;
                if (!styles.TryGetValue(id, out s)) styles[id] = s = new Style { Id = id, Name = NameOf(id), Level = id.StartsWith("Heading", StringComparison.Ordinal) ? id[7] - '1' : -1 };
                s.Count++;
                foreach (TextBit t in p.Bits)
                {
                    if (t.Break || !t.Says) continue;
                    Look k = LookOf(t);
                    Add(s.Looks, k.Key, t.Text.Length);
                    s.Known[k.Key] = k;
                }
                Add(s.Shares, N(Math.Round(p.Line / p.Natural, 2)), p.Lines);
                Add(s.Aligns, p.Align, 1);
                if (p.Lines > 1 && !cell && s.Level < 0 && id != "Title") s.Rights.Add(right - p.Box[2]);
                object next = i + 1 < blocks.Count ? blocks[i + 1] : null, prev = i > 0 ? blocks[i - 1] : null;
                if (next != null && Json.Str(next, "k") == "p") { double g = D(next, "y0", 0) - D(b, "y1", 0); if (id != "Normal" || StyleOf(next) == "Normal") s.Gaps.Add(g); }
                if (prev != null && Json.Str(prev, "k") == "p") s.Heads.Add(D(b, "y0", 0) - D(prev, "y1", 0));
                if (prev != null && Json.Str(prev, "k") == "line" && D(b, "y0", 0) - D(prev, "y1", 0) < 41 && Beside(prev, b)) { s.Ruled++; s.Above = Json.Get(prev, "line"); s.AboveSpace = D(b, "y0", 0) - D(prev, "y1", 0); }
            }
        }

        static double Edge(List<object> edges, object cell) { int to = (int)D(cell, "col", 0) + Math.Max(1, (int)D(cell, "span", 1)); return Json.Num(edges[Math.Min(edges.Count - 1, to)]); }

        static double Pad(object b, int side) { List<object> p = Json.List(b, "deco", "pad"); return p == null || p.Count < 4 ? 0 : Json.Num(p[side]); }

        void Settle()
        {
            Style normal;
            if (!styles.TryGetValue("Normal", out normal))
            {
                string best = null;
                double most = -1;
                foreach (Style s in styles.Values) { double n = 0; foreach (double v in s.Looks.Values) n += v; if (s.Level < 0 && s.Id != "Title" && n > most) { most = n; best = s.Id; } }
                normal = new Style { Id = "Normal", Name = "Normal" };
                if (best != null) { Style s = styles[best]; foreach (KeyValuePair<string, double> e in s.Looks) normal.Looks[e.Key] = e.Value; foreach (KeyValuePair<string, Look> e in s.Known) normal.Known[e.Key] = e.Value; foreach (KeyValuePair<string, double> e in s.Shares) normal.Shares[e.Key] = e.Value; }
                styles["Normal"] = normal;
            }
            foreach (Style s in styles.Values)
            {
                string look = Most(s.Looks), share = Most(s.Shares), al = Most(s.Aligns);
                s.Look = look == null ? new Look() : s.Known[look];
                s.Share = share == null ? 1.2 : double.Parse(share, CultureInfo.InvariantCulture);
                s.Align = al ?? "l";
                s.After = Math.Max(0, Middle(s.Gaps));
                double rights = Middle(s.Rights);
                s.Right = rights > 3 ? rights : 0;
                s.Based = s.Id == "Normal" ? null : "Normal";
            }
            foreach (Style s in styles.Values)
                if (s.Level >= 0) { double b = Middle(s.Heads); s.Before = b > normal.After + .7 ? b : 0; }
        }

        string Face(Look k)
        {
            if (k.Real != null && k.Real.Web && !faces.ContainsKey(k.Real.Key)) faces[k.Real.Key] = k.Real;
            return "<w:rFonts w:ascii=\"" + Esc(k.Face) + "\" w:hAnsi=\"" + Esc(k.Face) + "\" w:cs=\"" + Esc(k.Face) + "\"/>";
        }

        string Marks(Look k, Look from)
        {
            StringBuilder s = new StringBuilder();
            if (from == null || k.Face != from.Face) s.Append(Face(k)); else Face(k);
            if (k.Bold != (from != null && from.Bold)) s.Append(k.Bold ? "<w:b/><w:bCs/>" : "<w:b w:val=\"0\"/><w:bCs w:val=\"0\"/>");
            if (k.Italic != (from != null && from.Italic)) s.Append(k.Italic ? "<w:i/><w:iCs/>" : "<w:i w:val=\"0\"/><w:iCs w:val=\"0\"/>");
            if (k.Caps != (from != null && from.Caps)) s.Append(k.Caps ? "<w:caps/>" : "<w:caps w:val=\"0\"/>");
            if (from == null || k.Color != from.Color) s.Append("<w:color w:val=\"").Append(k.Color).Append("\"/>");
            if (Math.Abs(k.Gap - (from == null ? 0 : from.Gap)) > .03) s.Append("<w:spacing w:val=\"").Append(I(k.Gap * 15)).Append("\"/>");
            if (from == null || Math.Abs(k.Size - from.Size) > .2) { string z = I(k.Size * 1.5); s.Append("<w:sz w:val=\"").Append(z).Append("\"/><w:szCs w:val=\"").Append(z).Append("\"/>"); }
            return s.ToString();
        }

        string Link(string type, string target, bool outside)
        {
            string id = "rId" + (++rid).ToString(CultureInfo.InvariantCulture);
            rels.Append("<Relationship Id=\"").Append(id).Append("\" Type=\"").Append(type.StartsWith("http", StringComparison.Ordinal) ? type : Rel + type).Append("\" Target=\"").Append(Esc(target)).Append(outside ? "\" TargetMode=\"External\"/>" : "\"/>");
            return id;
        }

        string Runs(TextLines p, Look from)
        {
            StringBuilder sb = new StringBuilder();
            foreach (TextBit b in p.Bits)
            {
                if (b.Break) { sb.Append("<w:r><w:br/></w:r>"); continue; }
                if (b.Tick > 0)
                {
                    sb.Append("<w:sdt><w:sdtPr>").Append(string.IsNullOrEmpty(b.Field) ? "" : "<w:alias w:val=\"" + Esc(b.Field) + "\"/><w:tag w:val=\"" + Esc(b.Field) + "\"/>").Append("<w:id w:val=\"").Append(++control).Append("\"/><w14:checkbox><w14:checked w14:val=\"").Append(b.Tick > 1 ? 1 : 0).Append("\"/><w14:checkedState w14:val=\"2612\" w14:font=\"MS Gothic\"/><w14:uncheckedState w14:val=\"2610\" w14:font=\"MS Gothic\"/></w14:checkbox></w:sdtPr><w:sdtContent><w:r><w:rPr><w:rFonts w:ascii=\"MS Gothic\" w:eastAsia=\"MS Gothic\" w:hAnsi=\"MS Gothic\" w:hint=\"eastAsia\"/><w:color w:val=\"").Append(b.Color).Append("\"/><w:sz w:val=\"").Append(I(b.Size * 1.5)).Append("\"/></w:rPr><w:t>").Append(b.Tick > 1 ? "\u2612" : "\u2610").Append("</w:t></w:r></w:sdtContent></w:sdt>");
                    continue;
                }
                if (b.Pic != null)
                {
                    string pic = Picture(b.Pic, null, 0, 0);
                    if (pic != null) sb.Append("<w:r>").Append(Math.Abs(b.Drop) < .5 ? "" : "<w:rPr><w:position w:val=\"" + I(-b.Drop * 1.5) + "\"/></w:rPr>").Append(pic).Append("</w:r>");
                    continue;
                }
                Look k = LookOf(b);
                if (b.Up != 0) k.Size = p.Size;
                string marks = Marks(k, from);
                if (b.Blank != null)
                {
                    string line = Json.Str(b.Blank, "line"), value = Json.Str(b.Blank, "value") ?? "", name = Json.Str(b.Blank, "name") ?? "", label = Json.Str(b.Blank, "label") ?? name;
                    string look = "<w:rPr>" + marks + (line == null ? "" : "<w:u w:val=\"single\" w:color=\"" + line + "\"/>") + "</w:rPr>";
                    sb.Append("<w:sdt><w:sdtPr>").Append(look).Append(label.Length == 0 ? "" : "<w:alias w:val=\"" + Esc(label.Length > 60 ? label.Substring(0, 60) : label) + "\"/><w:tag w:val=\"" + Esc(name) + "\"/>").Append("<w:id w:val=\"").Append(++control).Append("\"/>").Append(value.Length == 0 ? "<w:showingPlcHdr/>" : "").Append(Kind(b.Blank))
                      .Append("</w:sdtPr><w:sdtContent><w:r>").Append(look).Append("<w:t xml:space=\"preserve\">").Append(value.Length > 0 ? Esc(value) : new string('\u2002', Math.Max(4, Math.Min(90, (int)Math.Round(b.Room / Math.Max(1, b.Size * .5)))))).Append("</w:t></w:r></w:sdtContent></w:sdt>");
                    continue;
                }
                if (b.Struck) marks += "<w:strike/>";
                if (b.Small) marks += "<w:smallCaps/>";
                if (b.Under) marks += "<w:u w:val=\"single\"/>";
                if (b.Ground != null) marks += "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"" + b.Ground + "\"/>";
                if (b.Up != 0) marks += "<w:vertAlign w:val=\"" + (b.Up > 0 ? "superscript" : "subscript") + "\"/>";
                string run = "<w:r>" + (marks.Length > 0 ? "<w:rPr>" + marks + "</w:rPr>" : "") + "<w:t xml:space=\"preserve\">" + Esc(b.Text) + "</w:t></w:r>", link = b.Link == null ? null : DocModel.SafeLink(b.Link);
                if (link != null && (link.StartsWith("http", StringComparison.OrdinalIgnoreCase) || link.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) && b.Link[0] != '#') run = "<w:hyperlink r:id=\"" + Link("hyperlink", link, true) + "\" w:history=\"1\">" + run + "</w:hyperlink>";
                else if (b.Link != null && b.Link.Length > 1 && b.Link[0] == '#') run = "<w:hyperlink w:anchor=\"" + Spot(Uri.UnescapeDataString(b.Link.Substring(1))) + "\" w:history=\"1\">" + run + "</w:hyperlink>";
                sb.Append(run);
            }
            return sb.ToString();
        }

        int control = 1000, marks;
        readonly Dictionary<string, string> spots = new Dictionary<string, string>();

        string Spot(string id)
        {
            string s;
            if (!spots.TryGetValue(id, out s)) spots[id] = s = "_Toc" + (260000 + spots.Count).ToString(CultureInfo.InvariantCulture);
            return s;
        }

        string Here(object b, bool end, List<int> open)
        {
            StringBuilder sb = new StringBuilder();
            if (!end) foreach (object id in Json.List(b, "ids") ?? new List<object>()) { open.Add(++marks); sb.Append("<w:bookmarkStart w:id=\"").Append(marks).Append("\" w:name=\"").Append(Spot(Convert.ToString(id, CultureInfo.InvariantCulture))).Append("\"/>"); }
            else foreach (int n in open) sb.Append("<w:bookmarkEnd w:id=\"").Append(n).Append("\"/>");
            return sb.ToString();
        }

        static string Mark(string kind) { return "<w:r><w:fldChar w:fldCharType=\"" + kind + "\"/></w:r>"; }

        static string Ask(string what) { return "<w:r><w:instrText xml:space=\"preserve\"> " + what + " </w:instrText></w:r>"; }

        int deepest = 1;

        void Rows(List<object> blocks, List<double> lefts, Dictionary<string, int> heads)
        {
            foreach (object b in blocks ?? new List<object>())
            {
                object t = Json.Get(b, "toc");
                if (t != null) { double x = D(t, "x", 0); if (!lefts.Exists(delegate(double v) { return Math.Abs(v - x) < 3; })) lefts.Add(x); }
                string tag = Json.Str(b, "tag") ?? "";
                if (tag.Length == 2 && tag[0] == 'h') foreach (object id in Json.List(b, "ids") ?? new List<object>()) heads[Convert.ToString(id, CultureInfo.InvariantCulture)] = Math.Max(1, tag[1] - '0' - (single ? 1 : 0));
                foreach (List<object> l in Within(b)) Rows(l, lefts, heads);
            }
        }

        void Level(List<object> blocks, List<double> lefts, Dictionary<string, int> heads)
        {
            foreach (object b in blocks ?? new List<object>())
            {
                Dictionary<string, object> t = Json.Get(b, "toc") as Dictionary<string, object>;
                if (t != null)
                {
                    double x = D(t, "x", 0);
                    t["lvl"] = (double)(lefts.FindIndex(delegate(double v) { return Math.Abs(v - x) < 3; }) + 1);
                    int h;
                    if (heads.TryGetValue(Json.Str(t, "to") ?? "", out h)) deepest = Math.Max(deepest, h);
                }
                foreach (List<object> l in Within(b)) Level(l, lefts, heads);
            }
        }

        string Border(string side, object line, double space, string on)
        {
            if (line == null) return "";
            return "<w:" + side + " w:val=\"single\" w:sz=\"" + I(Math.Max(2, Math.Min(96, D(line, "w", 1) * 6))) + "\" w:space=\"" + I(Math.Min(31, space * .75)) + "\" w:color=\"" + Flat(Json.Str(line, "c"), D(line, "a", 1), on) + "\"/>";
        }

        string outer = "";

        int List(object p, TextLines t, int depth, string list)
        {
            object num = Json.Get(p, "num");
            if (t.Bullet != null && depth == 0) outer = " " + t.Bullet + t.MarkInk;
            string key = num != null ? "counter " + Json.Str(num, "id") : t.Bullet != null ? "bullets" + outer : "numbers", text, format;
            int level = num != null ? (int)D(num, "lvl", 0) : depth;
            level = Math.Max(0, Math.Min(8, level));
            SortedDictionary<int, string> own;
            if (num != null || t.Bullet != null) { if (!levels.TryGetValue(key, out own)) levels[key] = own = new SortedDictionary<int, string>(); }
            else { key = "numbers " + list; if (!levels.TryGetValue(key, out own)) levels[key] = own = new SortedDictionary<int, string>(); }
            if (!own.ContainsKey(level))
            {
                format = "decimal";
                if (num != null) { text = Json.Str(num, "text"); string f = Json.Str(num, "f"); format = f == "lower-alpha" || f == "lower-latin" ? "lowerLetter" : f == "upper-alpha" || f == "upper-latin" ? "upperLetter" : f == "lower-roman" ? "lowerRoman" : f == "upper-roman" ? "upperRoman" : "decimal"; }
                else if (t.Bullet != null) { text = t.Bullet; format = "bullet"; }
                else { text = "%" + (level + 1) + "."; format = t.Count == "alphaLcPeriod" ? "lowerLetter" : t.Count == "alphaUcPeriod" ? "upperLetter" : t.Count == "romanLcPeriod" ? "lowerRoman" : t.Count == "romanUcPeriod" ? "upperRoman" : "decimal"; }
                double hang = num != null ? D(num, "hang", 24) : t.Hang;
                own[level] = "<w:lvl w:ilvl=\"" + level + "\"><w:start w:val=\"" + (num == null && t.Count != null ? t.At : 1) + "\"/><w:numFmt w:val=\"" + format + "\"/><w:lvlText w:val=\"" + Esc(text) + "\"/><w:lvlJc w:val=\"left\"/><w:pPr><w:ind w:left=\"" + Tw(hang) + "\" w:hanging=\"" + Tw(hang) + "\"/></w:pPr><w:rPr>" + (format == "bullet" ? "<w:rFonts w:ascii=\"Arial\" w:hAnsi=\"Arial\" w:cs=\"Arial\"/>" : num != null && D(num, "w", 400) >= 600 ? "<w:b/>" : num != null ? "<w:b w:val=\"0\"/>" : "") + (num == null && t.MarkBold ? "<w:b/>" : "") + (num == null && t.MarkInk != null ? "<w:color w:val=\"" + t.MarkInk + "\"/>" : "") + "</w:rPr></w:lvl>";
            }
            int id;
            if (!lists.TryGetValue(key, out id)) lists[key] = id = ++numbers;
            return id;
        }

        string Para(object b, double before, double after, double left, double right, bool cell, bool brk)
        {
            object raw = Json.Get(b, "p");
            List<TextLines> ps = TextLines.Read(new List<object> { raw });
            if (ps.Count == 0) return "";
            TextLines p = ps[0];
            string id = StyleOf(b);
            Style s = styles[id];
            StringBuilder pr = new StringBuilder("<w:pStyle w:val=\"" + id + "\"/>");
            bool head = s.Level >= 0 || id == "Title";
            if (D(b, "keep", 0) > 0 && !head) pr.Append("<w:keepNext/>");
            if (D(b, "whole", 0) > 0 && p.Lines > 1) pr.Append("<w:keepLines/>");
            if (brk) pr.Append("<w:pageBreakBefore/>");
            double hang = 0;
            object num = Json.Get(raw, "num");
            if (num != null || p.Bullet != null || p.Count != null)
            {
                int depth = (int)D(b, "depth", 0), n = List(raw, p, depth, D(b, "list", 0).ToString("0", CultureInfo.InvariantCulture));
                hang = num != null ? D(num, "hang", 24) : p.Hang;
                pr.Append("<w:numPr><w:ilvl w:val=\"").Append(num != null ? Math.Min(8, (int)D(num, "lvl", 0)) : Math.Min(8, depth)).Append("\"/><w:numId w:val=\"").Append(n).Append("\"/></w:numPr>");
            }
            object deco = Json.Get(b, "deco");
            string fill = Json.Str(deco, "fill", "c"), edge = "";
            if (fill != null) fill = Flat(fill, D(Json.Get(deco, "fill"), "a", 1), null);
            List<object> sides = Json.List(deco, "sides"), pad = Json.List(deco, "pad");
            if (sides != null && sides.Count == 4)
            {
                double[] m = { 0, 0, 0, 0 };
                if (pad != null) for (int i = 0; i < 4; i++) m[i] = Json.Num(pad[i]);
                edge = Border("top", sides[0], m[0], fill) + Border("left", sides[3], m[3], fill) + Border("bottom", sides[2], m[2], fill) + Border("right", sides[1], m[1], fill);
            }
            if (pending != null && s.Above == null) edge = pending + edge;
            else if (pending == null && s.Above != null && edge.Length == 0) edge = "<w:top w:val=\"nil\"/>";
            pending = null;
            if (edge.Length > 0) pr.Append("<w:pBdr>").Append(edge).Append("</w:pBdr>");
            if (fill != null) pr.Append("<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"").Append(fill).Append("\"/>");
            double share = Math.Round(p.Line / p.Natural, 2);
            string gap = "";
            if (Math.Abs(before - s.Before) > .7) gap += " w:before=\"" + Tw(Math.Max(0, before)) + "\"";
            if (Math.Abs(after - s.After) > .7) gap += " w:after=\"" + Tw(Math.Max(0, after)) + "\"";
            if (Math.Abs(share - s.Share) > .03) gap += " w:line=\"" + I(share * 240) + "\" w:lineRule=\"auto\"";
            if (gap.Length > 0) pr.Append("<w:spacing").Append(gap).Append("/>");
            double from = p.Align == "l" || p.Align == "just" ? p.Box[0] - left : 0, to = s.Right;
            if (cell) to = p.Lines > 1 && right - p.Box[2] > 3 ? right - p.Box[2] : 0;
            else if (p.Lines > 1)
            {
                to = right - p.Box[2];
                if (head && p.Next > 0) { double need = p.Right - p.Left, w = Math.Max(need * 1.012 + 2, Math.Min(need + (p.Next - need) * .55, p.Box[2] - p.Box[0])); to = right - p.Box[0] - w; }
                if (Math.Abs(to - s.Right) < 4) to = s.Right;
            }
            if (edge.Length > 0 && right - D(b, "x1", right) > 3) to = right - D(b, "x1", right);
            string ind = "";
            if (from > .7 || hang > 0 || from < -.7) ind += " w:left=\"" + Tw(from) + "\"";
            if (Math.Abs(to - s.Right) > .7) ind += " w:right=\"" + Tw(Math.Max(0, to)) + "\"";
            if (hang > 0) ind += " w:hanging=\"" + Tw(hang) + "\""; else if (Math.Abs(p.First) > .7) ind += p.First > 0 ? " w:firstLine=\"" + Tw(p.First) + "\"" : " w:hanging=\"" + Tw(-p.First) + "\"";
            if (ind.Length > 0) pr.Append("<w:ind").Append(ind).Append("/>");
            object toc = Json.Get(b, "toc");
            if (toc != null)
            {
                string at = Spot(Json.Str(toc, "to") ?? ""), number = Json.Str(toc, "page");
                pr.Replace("<w:spacing", "<w:tabs><w:tab w:val=\"right\" w:pos=\"" + Tw(D(toc, "end", right) - left) + "\"/></w:tabs><w:spacing");
                if (pr.ToString().IndexOf("<w:tabs>", StringComparison.Ordinal) < 0) { int cut = pr.ToString().IndexOf("<w:ind", StringComparison.Ordinal); pr.Insert(cut < 0 ? pr.Length : cut, "<w:tabs><w:tab w:val=\"right\" w:pos=\"" + Tw(D(toc, "end", right) - left) + "\"/></w:tabs>"); }
                Paragraphs++;
                return "<w:p><w:pPr>" + pr + "</w:pPr>" + (D(b, "first", 0) > 0 ? Mark("begin") + Ask("TOC \\o \"1-" + deepest + "\" \\h \\z \\u") + Mark("separate") : "") + "<w:hyperlink w:anchor=\"" + at + "\" w:history=\"1\">" + Runs(p, s.Look) + "<w:r><w:tab/></w:r>" + Mark("begin") + Ask("PAGEREF " + at + " \\h") + Mark("separate") + "<w:r><w:t>" + Esc(string.IsNullOrEmpty(number) ? "1" : number) + "</w:t></w:r>" + Mark("end") + "</w:hyperlink>" + (D(b, "last", 0) > 0 ? Mark("end") : "") + "</w:p>";
            }
            List<int> open = new List<int>();
            string start = Here(b, false, open), stop = Here(b, true, open);
            if (p.Align != s.Align) pr.Append("<w:jc w:val=\"").Append(p.Align == "ctr" ? "center" : p.Align == "r" ? "right" : p.Align == "just" ? "both" : "left").Append("\"/>");
            Paragraphs++;
            return "<w:p><w:pPr>" + pr + "</w:pPr>" + anchor + Clear() + start + Runs(p, s.Look) + stop + "</w:p>";
        }

        string anchor = "";
        string Clear() { anchor = ""; return ""; }

        static string Spacer(double px) { return px < .4 ? "" : "<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"" + I(Math.Max(20, px * 15)) + "\" w:lineRule=\"exact\"/><w:ind w:right=\"0\"/><w:rPr><w:sz w:val=\"2\"/></w:rPr></w:pPr></w:p>"; }

        static bool Beside(object line, object p)
        {
            List<object> box = Json.List(p, "p", "box");
            return box == null || box.Count < 4 || Math.Abs(D(line, "x0", 0) - Json.Num(box[0])) < 3 && Math.Abs(D(line, "x1", 0) - Json.Num(box[2])) < 3;
        }

        string Blocks(List<object> blocks, double left, double right, bool cell, double lead)
        {
            StringBuilder sb = new StringBuilder();
            string last = null;
            double carry = lead, held = 0;
            for (int i = 0; i < blocks.Count; i++)
            {
                object b = blocks[i], next = i + 1 < blocks.Count ? blocks[i + 1] : null;
                string kind = Json.Str(b, "k"), after = Json.Str(next, "k");
                bool brk = D(b, "brk", 0) > 0 && !cell || i > 0 && D(blocks[i - 1], "brkAfter", 0) > 0 && !cell;
                double gap = next == null ? 0 : Math.Max(0, D(next, "y0", 0) - D(b, "y1", 0)), lead1 = carry > .7 ? carry + held : 0;
                if (kind == "line" && after == "p" && D(next, "y0", 0) - D(b, "y1", 0) < 41 && Json.Get(next, "deco") == null && Beside(b, next))
                {
                    pending = Border("top", Json.Get(b, "line"), gap, null);
                    if (brk) (next as Dictionary<string, object>)["brk"] = 1.0;
                    continue;
                }
                if (kind == "field")
                {
                    bool framed = Framed(b);
                    sb.Append(Field(b, framed ? carry : lead1, after == "p" || after == "line" || after == "field" ? 0 : gap, left, right));
                    carry = after == "p" || after == "line" || after == "field" ? gap : 0;
                    held = 0;
                    last = framed ? "table" : "p";
                    continue;
                }
                if (kind == "p")
                {
                    bool list = Json.Get(b, "toc") != null;
                    if (list) { (b as Dictionary<string, object>)["first"] = i == 0 || Json.Get(blocks[i - 1], "toc") == null ? 1.0 : 0; (b as Dictionary<string, object>)["last"] = next == null || Json.Get(next, "toc") == null ? 1.0 : 0; }
                    Style s = styles[StyleOf(b)];
                    double low = 0;
                    if (next != null)
                    {
                        bool ruled = after == "line";
                        low = after == "p" ? Math.Min(gap, s.After) : ruled && i + 2 < blocks.Count && Json.Str(blocks[i + 2], "k") == "p" ? Math.Min(gap, s.After) : gap;
                    }
                    string xml = Para(b, carry > .7 ? carry + held : 0, low, left, right, cell, brk);
                    if (xml.Length > 0) { sb.Append(xml); last = "p"; }
                    carry = gap - low;
                    held = low;
                    continue;
                }
                if (kind == "space") { carry += gap + D(b, "y1", 0) - D(b, "y0", 0); continue; }
                if (brk) { sb.Append("<w:p><w:pPr><w:pageBreakBefore/><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/></w:pPr></w:p>"); carry = 0; }
                List<object> sides = Json.List(b, "deco", "sides");
                if (kind == "blank" && sides != null && sides[0] != null && sides[2] != null && (sides[1] != null || sides[3] != null))
                {
                    sb.Append(Frame(b, carry, left, right, "<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\"/><w:ind w:right=\"0\"/></w:pPr></w:p>"));
                    last = "table";
                    carry = gap;
                    held = 0;
                    continue;
                }
                if (kind == "line" || kind == "blank")
                {
                    double high = D(b, "y1", 0) - D(b, "y0", 0);
                    object line = kind == "line" ? Json.Get(b, "line") : sides == null ? null : sides[2] ?? sides[0];
                    string fill = Json.Str(b, "deco", "fill", "c");
                    double lines = kind == "blank" && line != null && sides[2] != null ? Math.Max(1.4, high) : fill != null ? high : 1.4;
                    sb.Append("<w:p><w:pPr>").Append(D(b, "keep", 0) > 0 ? "<w:keepNext/>" : "").Append(line == null ? "" : "<w:pBdr>" + Border(kind == "blank" && sides[2] != null ? "bottom" : "top", line, 0, null) + "</w:pBdr>").Append(fill == null ? "" : "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"" + fill + "\"/>");
                    sb.Append("<w:spacing w:before=\"").Append(Tw(lead1)).Append("\" w:after=\"").Append(after == "p" || after == "line" ? "0" : Tw(gap)).Append("\" w:line=\"").Append(Tw(lines)).Append("\" w:lineRule=\"exact\"/><w:ind w:left=\"").Append(Tw(Math.Max(0, D(b, "x0", left) - left))).Append("\" w:right=\"").Append(Tw(Math.Max(0, right - D(b, "x1", right)))).Append("\"/></w:pPr></w:p>");
                    carry = after == "p" || after == "line" ? gap : 0;
                    held = 0;
                    last = "p";
                    continue;
                }
                if (kind == "pic" || kind == "chart")
                {
                    string inner = kind == "pic" ? Picture(Json.Get(b, "it"), Json.Str(b, "side"), left, right) : Chart(Json.Get(b, "it"));
                    if (inner == null) { carry += gap; continue; }
                    double x0 = D(b, "x0", left), x1 = D(b, "x1", right);
                    bool mid = Math.Abs(x0 - left - (right - x1)) < 3 && x0 - left > 6, far = right - x1 < 3 && x0 - left > 6;
                    if (Json.Str(b, "side") != null) { anchor += "<w:r>" + inner + "</w:r>"; continue; }
                    sb.Append("<w:p><w:pPr>").Append(D(b, "keep", 0) > 0 || after == "p" && StyleOf(next) == "Caption" ? "<w:keepNext/>" : "").Append("<w:spacing w:before=\"").Append(Tw(lead1)).Append("\" w:after=\"").Append(after == "p" ? "0" : Tw(gap)).Append("\" w:line=\"240\" w:lineRule=\"auto\"/><w:ind w:left=\"").Append(mid || far ? "0" : Tw(Math.Max(0, x0 - left))).Append("\" w:right=\"0\"/>").Append(mid ? "<w:jc w:val=\"center\"/>" : far ? "<w:jc w:val=\"right\"/>" : "").Append("</w:pPr>").Append(anchor).Append(Clear()).Append("<w:r>").Append(inner).Append("</w:r></w:p>");
                    carry = after == "p" ? gap : 0;
                    held = 0;
                    last = "p";
                    continue;
                }
                if (kind == "cols" && !cell)
                {
                    sb.Append(Spacer(carry)).Append(Section(1, 0, true)).Append(Blocks(Json.List(b, "blocks"), left, left + (right - left - (D(b, "n", 2) - 1) * D(b, "space", 20)) / D(b, "n", 2), false, 0)).Append(Section((int)D(b, "n", 2), D(b, "space", 20), true));
                    carry = gap;
                    last = "p";
                    continue;
                }
                if (kind == "cols") { sb.Append(Blocks(Json.List(b, "blocks"), left, right, true, carry)); carry = gap; last = "p"; continue; }
                if (last == "table" || carry > .4 || anchor.Length > 0)
                {
                    string s = Spacer(Math.Max(1.4, carry));
                    if (anchor.Length > 0) { s = s.Replace("</w:p>", anchor + "</w:p>"); Clear(); }
                    sb.Append(s);
                }
                sb.Append(kind == "table" ? Grid(b, left) : kind == "grid" ? Side(b, left) : Boxed(b, left, right));
                last = "table";
                carry = gap;
                held = 0;
            }
            if (cell && last != "p") sb.Append("<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/><w:rPr><w:sz w:val=\"2\"/></w:rPr></w:pPr></w:p>");
            return sb.ToString();
        }

        static string Kind(object b)
        {
            string kind = Json.Str(b, "f");
            List<object> opts = Json.List(b, "opts");
            if (kind != "list" || opts == null) return "<w:text" + (kind == "area" ? " w:multiLine=\"1\"" : "") + "/>";
            StringBuilder sb = new StringBuilder("<w:dropDownList>");
            foreach (object o in opts) { string t = Esc(Convert.ToString(o, CultureInfo.InvariantCulture)); sb.Append("<w:listItem w:displayText=\"").Append(t).Append("\" w:value=\"").Append(t).Append("\"/>"); }
            return sb.Append("</w:dropDownList>").ToString();
        }

        static bool Framed(object b)
        {
            List<object> sides = Json.List(b, "deco", "sides");
            return Json.Str(b, "f") == "area" || sides != null && sides.TrueForAll(delegate(object s) { return s != null; });
        }

        string Frame(object b, double before, double left, double right, string inner)
        {
            List<object> sides = Json.List(b, "deco", "sides");
            string fill = Json.Str(b, "deco", "fill", "c"), shade = fill == null ? "" : "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"" + fill + "\"/>";
            double x0 = D(b, "x0", left), x1 = D(b, "x1", right), high = D(b, "y1", 0) - D(b, "y0", 0);
            return Spacer(Math.Max(1.4, before)) + Table(x0 - left, x1 - x0, "<w:gridCol w:w=\"" + Tw(x1 - x0) + "\"/>", "<w:tr><w:trPr><w:cantSplit/><w:trHeight w:val=\"" + Tw(high) + "\" w:hRule=\"atLeast\"/></w:trPr><w:tc><w:tcPr><w:tcW w:w=\"" + Tw(x1 - x0) + "\" w:type=\"dxa\"/>" + (sides == null ? "" : Lines(sides[0], sides[3], sides[2], sides[1], fill)) + shade + Margins(high < 48 ? 0 : 5, 6, high < 48 ? 0 : 5, 6) + (high < 48 ? "<w:vAlign w:val=\"center\"/>" : "") + "</w:tcPr>" + inner + "</w:tc></w:tr>", "");
        }

        string Field(object b, double before, double after, double left, double right)
        {
            object deco = Json.Get(b, "deco");
            List<object> sides = Json.List(deco, "sides");
            string kind = Json.Str(b, "f"), name = Json.Str(b, "label") ?? Json.Str(b, "name") ?? "", value = Json.Str(b, "value") ?? "", fill = Json.Str(deco, "fill", "c");
            double x0 = D(b, "x0", left), x1 = D(b, "x1", right), high = D(b, "y1", 0) - D(b, "y0", 0);
            Look k = LookOf(new TextBit { Face = Json.Str(b, "face") ?? "Arial", Size = D(b, "z", 13), Color = Json.Str(b, "c") ?? "000000" });
            string pr = "<w:rPr>" + Marks(k, styles["Normal"].Look) + "</w:rPr>", how = Kind(b);
            string run = "<w:sdt><w:sdtPr>" + (name.Length > 0 ? "<w:alias w:val=\"" + Esc(name.Length > 60 ? name.Substring(0, 60) : name) + "\"/><w:tag w:val=\"" + Esc(Json.Str(b, "name") ?? "") + "\"/>" : "") + "<w:id w:val=\"" + ++control + "\"/>" + (value.Length == 0 ? "<w:showingPlcHdr/>" : "") + how + "</w:sdtPr><w:sdtContent><w:r>" + pr + "<w:t xml:space=\"preserve\">" + (value.Length == 0 ? "\u2002\u2002\u2002\u2002\u2002" : Esc(value)) + "</w:t></w:r></w:sdtContent></w:sdt>";
            if (kind == "area")
            {
                return Frame(b, before, left, right, "<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\"/><w:ind w:right=\"0\"/></w:pPr>" + run + "</w:p>") + (after > .4 ? Spacer(after) : "");
            }
            if (Framed(b))
                return Frame(b, before, left, right, "<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/><w:ind w:right=\"0\"/></w:pPr>" + run + "</w:p>") + (after > .4 ? Spacer(after) : "");
            string edge = sides == null ? "" : Border("bottom", sides[2], 0, fill);
            return "<w:p><w:pPr>" + (edge.Length > 0 ? "<w:pBdr>" + edge + "</w:pBdr>" : "") + (fill == null ? "" : "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"" + fill + "\"/>") + "<w:spacing w:before=\"" + Tw(before) + "\" w:after=\"" + Tw(after) + "\" w:line=\"" + Tw(Math.Max(k.Size * 1.3, high)) + "\" w:lineRule=\"exact\"/><w:ind w:left=\"" + Tw(Math.Max(0, x0 - left)) + "\" w:right=\"" + Tw(Math.Max(0, right - x1)) + "\"/></w:pPr>" + run + "</w:p>";
        }

        string page = "";
        string Section(int cols, double space, bool flow)
        {
            return "<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/><w:rPr><w:sz w:val=\"2\"/></w:rPr><w:sectPr>" + (flow ? "<w:type w:val=\"continuous\"/>" : "") + page + (cols > 1 ? "<w:cols w:num=\"" + cols + "\" w:space=\"" + Tw(space) + "\"/>" : "<w:cols w:space=\"720\"/>") + "</w:sectPr></w:pPr></w:p>";
        }

        static string Table(double left, double w, string cols, string rows, string more)
        {
            return "<w:tbl><w:tblPr>" + more + "<w:tblW w:w=\"" + Tw(w) + "\" w:type=\"dxa\"/><w:tblInd w:w=\"" + Tw(left) + "\" w:type=\"dxa\"/><w:tblLayout w:type=\"fixed\"/><w:tblCellMar><w:top w:w=\"0\" w:type=\"dxa\"/><w:left w:w=\"0\" w:type=\"dxa\"/><w:bottom w:w=\"0\" w:type=\"dxa\"/><w:right w:w=\"0\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr><w:tblGrid>" + cols + "</w:tblGrid>" + rows + "</w:tbl>";
        }

        static string Margins(double t, double r, double b, double l) { return "<w:tcMar><w:top w:w=\"" + Tw(t) + "\" w:type=\"dxa\"/><w:left w:w=\"" + Tw(l) + "\" w:type=\"dxa\"/><w:bottom w:w=\"" + Tw(b) + "\" w:type=\"dxa\"/><w:right w:w=\"" + Tw(r) + "\" w:type=\"dxa\"/></w:tcMar>"; }

        string Lines(object t, object l, object b, object r, string on)
        {
            string s = Border("top", t, 0, on) + Border("left", l, 0, on) + Border("bottom", b, 0, on) + Border("right", r, 0, on);
            return s.Length == 0 ? "" : "<w:tcBorders>" + s + "</w:tcBorders>";
        }

        string Boxed(object b, double left, double right)
        {
            double x0 = D(b, "x0", left), x1 = D(b, "x1", right), w = x1 - x0;
            object deco = Json.Get(b, "deco");
            string fill = Json.Str(deco, "fill", "c"), side = Json.Str(b, "side");
            if (fill != null) fill = Flat(fill, D(Json.Get(deco, "fill"), "a", 1), null);
            List<object> s = Json.List(deco, "sides");
            string more = side == null ? "" : "<w:tblpPr w:leftFromText=\"" + Tw(side == "right" ? 20 : 0) + "\" w:rightFromText=\"" + Tw(side == "right" ? 0 : 20) + "\" w:vertAnchor=\"text\" w:horzAnchor=\"margin\" w:tblpXSpec=\"" + side + "\" w:tblpY=\"1\"/>";
            string cell = "<w:tc><w:tcPr><w:tcW w:w=\"" + Tw(w) + "\" w:type=\"dxa\"/>" + (s == null ? "" : Lines(s[0], s[3], s[2], s[1], fill)) + (fill == null ? "" : "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"" + fill + "\"/>") + Margins(Pad(b, 0), Pad(b, 1), Pad(b, 2), Pad(b, 3)) + "</w:tcPr>" + Blocks(Json.List(b, "blocks"), x0 + Pad(b, 3), x1 - Pad(b, 1), true, 0) + "</w:tc>";
            return Table(x0 - left, w, "<w:gridCol w:w=\"" + Tw(w) + "\"/>", "<w:tr><w:trPr><w:cantSplit/></w:trPr>" + cell + "</w:tr>", more);
        }

        string Side(object b, double left)
        {
            List<object> edges = Json.List(b, "edges"), rows = Json.List(b, "rows");
            int n = edges.Count - 1;
            StringBuilder cols = new StringBuilder(), all = new StringBuilder();
            for (int i = 0; i < n; i++) cols.Append("<w:gridCol w:w=\"").Append(Tw(Json.Num(edges[i + 1]) - Json.Num(edges[i]))).Append("\"/>");
            foreach (object row in rows)
            {
                double gap = D(row, "gap", 0), tall = D(row, "h", 0) + gap;
                all.Append("<w:tr><w:trPr>").Append(D(b, "whole", 0) > 0 || rows.Count > 1 ? "<w:cantSplit/>" : "").Append("<w:trHeight w:val=\"").Append(Tw(Math.Min(tall, 900))).Append("\" w:hRule=\"atLeast\"/></w:trPr>");
                int at = 0;
                foreach (object c in Json.List(row, "cells"))
                {
                    int col = (int)D(c, "col", 0), span = Math.Max(1, (int)D(c, "span", 1));
                    if (col < at) col = at;
                    if (col > at) all.Append(Empty(edges, at, col - at));
                    span = Math.Min(span, n - col);
                    if (span < 1) continue;
                    double x0 = Json.Num(edges[col]), x1 = Json.Num(edges[col + span]), from = Math.Max(0, D(c, "x0", x0) - x0), to = Math.Max(0, x1 - D(c, "x1", x1));
                    object deco = Json.Get(c, "deco");
                    string fill = Json.Str(deco, "fill", "c"), va = Json.Str(c, "va");
                    if (fill != null) fill = Flat(fill, D(Json.Get(deco, "fill"), "a", 1), null);
                    List<object> s = Json.List(deco, "sides");
                    List<object> blocks = Json.List(c, "blocks");
                    double pt = Pad(c, 0), pr = Pad(c, 1), pb = Pad(c, 2), pl = Pad(c, 3), inner = x1 - to - pr;
                    if (fill == null && s == null) { inner = Math.Max(inner, x1 - Math.Min(to, 8)); to = x1 - inner; pr = 0; from = 0; }
                    all.Append("<w:tc><w:tcPr><w:tcW w:w=\"").Append(Tw(x1 - x0)).Append("\" w:type=\"dxa\"/>").Append(span > 1 ? "<w:gridSpan w:val=\"" + span + "\"/>" : "").Append(s == null ? "" : Lines(s[0], s[3], s[2], s[1], fill)).Append(fill == null ? "" : "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"" + fill + "\"/>")
                       .Append(Margins(gap + pt, to + pr, pb, from + pl)).Append(va == "ctr" ? "<w:vAlign w:val=\"center\"/>" : va == "b" ? "<w:vAlign w:val=\"bottom\"/>" : "").Append("</w:tcPr>").Append(Blocks(blocks, x0 + from + pl, inner, true, D(c, "drop", 0))).Append("</w:tc>");
                    at = col + span;
                }
                if (at < n) all.Append(Empty(edges, at, n - at));
                all.Append("</w:tr>");
            }
            return Table(Json.Num(edges[0]) - left, Json.Num(edges[n]) - Json.Num(edges[0]), cols.ToString(), all.ToString(), "");
        }

        static string Empty(List<object> edges, int col, int span)
        {
            return "<w:tc><w:tcPr><w:tcW w:w=\"" + Tw(Json.Num(edges[col + span]) - Json.Num(edges[col])) + "\" w:type=\"dxa\"/>" + (span > 1 ? "<w:gridSpan w:val=\"" + span + "\"/>" : "") + "</w:tcPr><w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/></w:pPr></w:p></w:tc>";
        }

        string Grid(object b, double left)
        {
            object it = Json.Get(b, "it");
            List<object> cols = Json.List(it, "cols"), rows = Json.List(it, "rows");
            int head = (int)D(b, "head", 0), n = cols.Count, at = 0;
            StringBuilder g = new StringBuilder(), all = new StringBuilder();
            double w = 0;
            foreach (object c in cols) { w += Json.Num(c); g.Append("<w:gridCol w:w=\"").Append(Tw(Json.Num(c))).Append("\"/>"); }
            DeckMaker.Edges(rows, n);
            int[] held = new int[n], over = new int[n];
            foreach (object row in rows)
            {
                all.Append("<w:tr><w:trPr><w:cantSplit/>").Append(at < head ? "<w:tblHeader/>" : "").Append("</w:trPr>");
                Dictionary<int, object> cells = new Dictionary<int, object>();
                foreach (object c in Json.List(row, "cells") ?? new List<object>()) cells[(int)D(c, "col", 0)] = c;
                for (int i = 0; i < n; i++)
                {
                    object c;
                    if (!cells.TryGetValue(i, out c))
                    {
                        int span = held[i] > 0 ? Math.Max(1, over[i]) : 1;
                        double sw = 0;
                        for (int j = 0; j < span && i + j < n; j++) { sw += Json.Num(cols[i + j]); if (held[i + j] > 0) held[i + j]--; }
                        all.Append("<w:tc><w:tcPr><w:tcW w:w=\"").Append(Tw(sw)).Append("\" w:type=\"dxa\"/>").Append(span > 1 ? "<w:gridSpan w:val=\"" + span + "\"/>" : "").Append(over[i] > 0 ? "<w:vMerge/>" : "").Append("</w:tcPr><w:p/></w:tc>");
                        i += span - 1;
                        continue;
                    }
                    int wide = Math.Max(1, Math.Min(n - i, (int)D(c, "span", 1))), deep = Math.Max(1, (int)D(c, "rows", 1));
                    double cw = 0;
                    for (int j = 0; j < wide; j++) { cw += Json.Num(cols[i + j]); held[i + j] = deep - 1; over[i + j] = deep > 1 ? wide : 0; }
                    all.Append(Cell(c, cw, wide, deep, at == rows.Count - 1 || at < head));
                    i += wide - 1;
                }
                all.Append("</w:tr>");
                at++;
            }
            Tables++;
            return Table(D(it, "x", 0) - left, w, g.ToString(), all.ToString(), "");
        }

        string Cell(object c, double w, int wide, int deep, bool last)
        {
            List<TextLines> ps = TextLines.Read(Json.List(c, "ps"));
            List<object> pad = Json.List(c, "pad");
            double[] m = { 0, 0, 0, 0 };
            if (pad != null) for (int i = 0; i < 4; i++) m[i] = Json.Num(pad[i]);
            string fill = Json.Str(c, "fill", "c"), va = Json.Str(c, "va");
            if (fill != null) fill = Flat(fill, D(Json.Get(c, "fill"), "a", 1), null);
            StringBuilder sb = new StringBuilder("<w:tc><w:tcPr><w:tcW w:w=\"" + Tw(w) + "\" w:type=\"dxa\"/>" + (wide > 1 ? "<w:gridSpan w:val=\"" + wide + "\"/>" : "") + (deep > 1 ? "<w:vMerge w:val=\"restart\"/>" : ""));
            double need = 0;
            foreach (TextLines p in ps) need = Math.Max(need, p.Right - p.Left);
            double lack = need * 1.035 + 3 - (w - m[0] - m[2]);
            if (lack > 0) { string al = ps.Count > 0 ? ps[0].Align : "l"; if (al == "r") m[0] = Math.Max(0, m[0] - lack); else m[2] = Math.Max(0, m[2] - lack); }
            sb.Append(Lines(Json.Get(c, "bt"), Json.Get(c, "bl"), Json.Get(c, "bb"), Json.Get(c, "br"), fill)).Append(fill == null ? "" : "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"" + fill + "\"/>").Append(Margins(m[1], m[2], m[3], m[0])).Append(va == "ctr" ? "<w:vAlign w:val=\"center\"/>" : va == "b" ? "<w:vAlign w:val=\"bottom\"/>" : "").Append("</w:tcPr>");
            List<object> blocks = Json.List(c, "blocks");
            if (blocks != null && blocks.Count > 0) return sb.Append(Blocks(blocks, D(c, "x0", 0), D(c, "x1", 0), true, D(c, "lead", 0))).Append("</w:tc>").ToString();
            if (ps.Count == 0) return sb.Append("<w:p><w:pPr><w:pStyle w:val=\"TableText\"/></w:pPr></w:p></w:tc>").ToString();
            for (int i = 0; i < ps.Count; i++)
            {
                TextLines p = ps[i];
                double share = Math.Round(p.Line / p.Natural, 2), before = i == 0 ? 0 : Math.Max(0, p.Box[1] - ps[i - 1].Box[3]);
                string pr = "<w:pStyle w:val=\"TableText\"/>" + (last ? "" : "<w:keepNext/>");
                if (before > .5 || Math.Abs(share - tableStyle.Share) > .03) pr += "<w:spacing w:before=\"" + Tw(before) + "\"" + (Math.Abs(share - tableStyle.Share) > .03 ? " w:line=\"" + I(share * 240) + "\" w:lineRule=\"auto\"" : "") + "/>";
                if (p.Align != "l") pr += "<w:jc w:val=\"" + (p.Align == "ctr" ? "center" : p.Align == "r" ? "right" : "both") + "\"/>";
                sb.Append("<w:p><w:pPr>").Append(pr).Append("</w:pPr>").Append(Runs(p, tableStyle.Look)).Append("</w:p>");
            }
            return sb.Append("</w:tc>").ToString();
        }

        Style tableStyle;

        void LearnTables(List<object> blocks, Style s)
        {
            foreach (object b in blocks ?? new List<object>())
            {
                foreach (List<object> l in Within(b)) LearnTables(l, s);
                if (Json.Str(b, "k") != "table") continue;
                foreach (object r in Json.List(b, "it", "rows")) foreach (object c in Json.List(r, "cells") ?? new List<object>())
                    foreach (TextLines p in TextLines.Read(Json.List(c, "ps")))
                    {
                        foreach (TextBit t in p.Bits) if (!t.Break && t.Says) { Look k = LookOf(t); Add(s.Looks, k.Key, t.Text.Length); s.Known[k.Key] = k; }
                        Add(s.Shares, N(Math.Round(p.Line / p.Natural, 2)), p.Lines);
                    }
            }
        }

        string Picture(object it, string side, double left, double right)
        {
            double w = D(it, "w", 10), h = D(it, "h", 10), l = 0, t = 0, r = 0, b = 0;
            string key, alt = Json.Str(it, "alt") ?? "";
            byte[] data;
            bool snap = Json.Str(it, "t") == "snap";
            if (snap) { key = "snap " + I(D(it, "id", 0)); art.Snaps.TryGetValue((int)D(it, "id", 0), out data); }
            else { key = Json.Str(it, "src") ?? ""; data = art.Picture == null ? null : art.Picture(key); }
            KeyValuePair<string, DocPicture> had;
            if (!pictures.TryGetValue(key, out had))
            {
                string trouble;
                DocPicture p = data == null ? null : DocPictures.FromBytes(data, key, out trouble);
                if (p == null) { Told.Add("the picture " + key.Substring(key.LastIndexOf('/') + 1) + " could not be read, so it is missing"); return null; }
                if (!snap && Math.Max(p.Width, p.Height) > Math.Max(1600, Math.Max(w, h) * 3.2) * 1.25) p = OfficePictures.Smaller(p, Math.Max(1600, Math.Max(w, h) * 3.2));
                string path = "media/image" + (++media) + (p.Jpeg ? ".jpeg" : ".png");
                pkg.Add("word/" + path, p.Data);
                had = new KeyValuePair<string, DocPicture>(Link("image", path, false), p);
                pictures[key] = had;
            }
            string fit = Json.Str(it, "fit") ?? "fill", pos = Json.Str(it, "pos");
            if (!snap) DeckMaker.Fit(had.Value.Width, had.Value.Height, fit, pos, ref w, ref h, out l, out t, out r, out b);
            Photos++;
            double[] rad = DeckMaker.Corners(it);
            string crop = l + t + r + b < .0005 ? "" : "<a:srcRect l=\"" + I(l * 100000) + "\" t=\"" + I(t * 100000) + "\" r=\"" + I(r * 100000) + "\" b=\"" + I(b * 100000) + "\"/>";
            int id = ++shape;
            string size = " cx=\"" + Emu(w) + "\" cy=\"" + Emu(h) + "\"", geometry = rad[0] > 1 ? "<a:prstGeom prst=\"roundRect\"><a:avLst><a:gd name=\"adj\" fmla=\"val " + I(Math.Min(50000, rad[0] / Math.Min(w, h) * 100000)) + "\"/></a:avLst></a:prstGeom>" : "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom>";
            string body = "<wp:docPr id=\"" + id + "\" name=\"Picture " + id + "\" descr=\"" + Esc(alt) + "\"/><wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect=\"1\"/></wp:cNvGraphicFramePr><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic><pic:nvPicPr><pic:cNvPr id=\"" + id + "\" name=\"Picture " + id + "\"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"" + had.Key + "\"/>" + crop + "<a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext" + size + "/></a:xfrm>" + geometry + "</pic:spPr></pic:pic></a:graphicData></a:graphic>";
            if (side == null) return "<w:drawing><wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent" + size + "/>" + body + "</wp:inline></w:drawing>";
            return "<w:drawing><wp:anchor distT=\"0\" distB=\"76200\" distL=\"" + (side == "right" ? 190500 : 0) + "\" distR=\"" + (side == "right" ? 0 : 190500) + "\" simplePos=\"0\" relativeHeight=\"" + (1000 + id) + "\" behindDoc=\"0\" locked=\"0\" layoutInCell=\"1\" allowOverlap=\"0\"><wp:simplePos x=\"0\" y=\"0\"/><wp:positionH relativeFrom=\"column\"><wp:align>" + side + "</wp:align></wp:positionH><wp:positionV relativeFrom=\"paragraph\"><wp:posOffset>45720</wp:posOffset></wp:positionV><wp:extent" + size + "/><wp:wrapSquare wrapText=\"bothSides\"/>" + body + "</wp:anchor></w:drawing>";
        }

        string Chart(object it)
        {
            string trouble;
            object spec = Json.Get(it, "spec");
            OfficeChartSpec c = spec is Dictionary<string, object> ? OfficeChartSpec.From((Dictionary<string, object>)spec, out trouble) : null;
            if (c == null || !c.Native) return null;
            double w = D(it, "w", 400), h = D(it, "h", 240);
            int n = ++charts, id = ++shape;
            string[] extra = { soft, DeckMaker.Mix(accent, "FFFFFF", .45), "B35900", "1A7F64", "8250DF" };
            pkg.Add("word/charts/chart" + n + ".xml", OfficeChart.Drawn(c, new OfficeChartLook { Ink = Json.Str(it, "ink") ?? soft, Strong = ink, Grid = rule, Axis = rule, Accent = accent, Calm = DeckMaker.Mix(soft, "FFFFFF", .62), Extra = extra, Size = Math.Max(700, (int)Math.Round(D(it, "size", 12) * 75)), Face = styles["Normal"].Look.Face, Lang = lang, Width = w * .75, Height = h * .75 }.Seen(Json.List(it, "bars"), w, h)));
            pkg.Add("word/charts/_rels/chart" + n + ".xml.rels", OfficeChart.ChartRels("../embeddings/Microsoft_Excel_Worksheet" + n + ".xlsx"));
            pkg.Add("word/embeddings/Microsoft_Excel_Worksheet" + n + ".xlsx", c.Workbook());
            types.Append("<Override PartName=\"/word/charts/chart").Append(n).Append(".xml\" ContentType=\"").Append(OfficeChart.ChartType).Append("\"/>");
            Charts++;
            return "<w:drawing><wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"" + Emu(w) + "\" cy=\"" + Emu(h) + "\"/><wp:docPr id=\"" + id + "\" name=\"Chart " + n + "\" descr=\"" + Esc(c.Title) + "\"/><wp:cNvGraphicFramePr/><a:graphic><a:graphicData uri=\"" + OfficeChart.C + "\"><c:chart r:id=\"" + Link(OfficeChart.ChartRel, "charts/chart" + n + ".xml", false) + "\"/></a:graphicData></a:graphic></wp:inline></w:drawing>";
        }

        string Behind(object it, double pageX, double pageY)
        {
            string t = Json.Str(it, "t"), inner;
            double x = D(it, "x", 0) + pageX, y = D(it, "y", 0) + pageY, w = D(it, "w", 0), h = D(it, "h", 0);
            if (w < 1 || h < 1) return "";
            int id = ++shape;
            string place = "simplePos=\"0\" relativeHeight=\"" + id + "\" behindDoc=\"" + (t == "text" ? 0 : 1) + "\" locked=\"0\" layoutInCell=\"0\" allowOverlap=\"1\"><wp:simplePos x=\"0\" y=\"0\"/><wp:positionH relativeFrom=\"page\"><wp:posOffset>" + Emu(x) + "</wp:posOffset></wp:positionH><wp:positionV relativeFrom=\"page\"><wp:posOffset>" + Emu(y) + "</wp:posOffset></wp:positionV><wp:extent cx=\"" + Emu(w) + "\" cy=\"" + Emu(h) + "\"/><wp:wrapNone/>";
            if (t == "pic" || t == "snap")
            {
                inner = Picture(it, null, 0, 0);
                if (inner == null) return "";
                int at = inner.IndexOf("<wp:docPr", StringComparison.Ordinal);
                return "<w:r><w:drawing><wp:anchor distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\" " + place + inner.Substring(at).Replace("</wp:inline>", "</wp:anchor>") + "</w:r>";
            }
            if (t != "box" && t != "text") return "";
            string fill = Json.Str(it, "fill", "c") ?? (Json.List(it, "grad", "stops") != null ? Json.Str(Json.List(it, "grad", "stops")[0], "c") : null);
            object line = Json.Get(it, "line");
            string text = "";
            List<TextLines> ps = TextLines.Read(Json.List(it, "ps"));
            foreach (TextLines p in ps) text += "<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"" + I(p.Line / p.Natural * 240) + "\" w:lineRule=\"auto\"/><w:ind w:right=\"0\"/>" + (p.Align == "l" ? "" : "<w:jc w:val=\"" + (p.Align == "ctr" ? "center" : "right") + "\"/>") + "</w:pPr>" + Runs(p, styles["Normal"].Look) + "</w:p>";
            return "<w:r><mc:AlternateContent><mc:Choice Requires=\"wps\"><w:drawing><wp:anchor distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\" " + place + "<wp:docPr id=\"" + id + "\" name=\"Shape " + id + "\"/><wp:cNvGraphicFramePr/><a:graphic><a:graphicData uri=\"http://schemas.microsoft.com/office/word/2010/wordprocessingShape\"><wps:wsp><wps:cNvSpPr/><wps:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"" + Emu(w) + "\" cy=\"" + Emu(h) + "\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom>" + (fill == null ? "<a:noFill/>" : "<a:solidFill><a:srgbClr val=\"" + fill + "\"/></a:solidFill>") + (line == null ? "<a:ln><a:noFill/></a:ln>" : "<a:ln w=\"" + Emu(D(line, "w", 1)) + "\"><a:solidFill><a:srgbClr val=\"" + Json.Str(line, "c") + "\"/></a:solidFill></a:ln>") + "</wps:spPr>" + (text.Length == 0 ? "" : "<wps:txbx><w:txbxContent>" + text + "</w:txbxContent></wps:txbx>") + "<wps:bodyPr lIns=\"0\" tIns=\"0\" rIns=\"0\" bIns=\"0\" anchor=\"" + (text.Length > 0 && t == "box" ? "ctr" : "t") + "\"/></wps:wsp></a:graphicData></a:graphic></wp:anchor></w:drawing></mc:Choice></mc:AlternateContent></w:r>";
        }

        string Edges(object page, string where, bool first, double width)
        {
            List<object> l = Json.List(page, first ? "first" : "boxes") ?? new List<object>();
            string[] at = { where + "-left", where + "-center", where + "-right" };
            string[] parts = { "", "", "" };
            bool any = false;
            foreach (object b in l)
            {
                int i = Array.IndexOf(at, Json.Str(b, "at"));
                if (i < 0 || D(b, "none", 0) > 0) continue;
                Look k = LookOf(new TextBit { Face = Json.Str(b, "f") ?? "Arial", Size = D(b, "z", 12), Weight = (int)D(b, "w", 400), Color = Json.Str(b, "c") ?? "555555", Italic = D(b, "i", 0) > 0 });
                string pr = "<w:rPr>" + Marks(k, null) + "</w:rPr>";
                foreach (object p in Json.List(b, "parts") ?? new List<object>())
                {
                    any = true;
                    string field = D(p, "page", 0) > 0 ? "PAGE" : D(p, "pages", 0) > 0 ? "NUMPAGES" : null;
                    if (field == null) parts[i] += "<w:r>" + pr + "<w:t xml:space=\"preserve\">" + Esc(Json.Str(p, "s")) + "</w:t></w:r>";
                    else parts[i] += "<w:r>" + pr + "<w:fldChar w:fldCharType=\"begin\"/></w:r><w:r>" + pr + "<w:instrText xml:space=\"preserve\"> " + field + " </w:instrText></w:r><w:r>" + pr + "<w:fldChar w:fldCharType=\"separate\"/></w:r><w:r>" + pr + "<w:t>1</w:t></w:r><w:r>" + pr + "<w:fldChar w:fldCharType=\"end\"/></w:r>";
                }
            }
            if (!any) return null;
            string body = parts[0];
            if (parts[1].Length > 0) body += "<w:r><w:tab/></w:r>" + parts[1];
            if (parts[2].Length > 0) body += "<w:r><w:tab/></w:r>" + parts[2];
            string tabs = "<w:tabs>" + (parts[1].Length > 0 ? "<w:tab w:val=\"center\" w:pos=\"" + Tw(width / 2) + "\"/>" : "") + "<w:tab w:val=\"right\" w:pos=\"" + Tw(width) + "\"/></w:tabs>";
            return "<w:p><w:pPr>" + tabs + "<w:spacing w:before=\"0\" w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/><w:ind w:right=\"0\"/></w:pPr>" + body + "</w:p>";
        }

        string StyleXml(Style s, Look normal)
        {
            StringBuilder x = new StringBuilder("<w:style w:type=\"paragraph\"" + (s.Id == "Normal" ? " w:default=\"1\"" : s.Name == s.Id && s.Id != "Title" && s.Id != "Quote" ? " w:customStyle=\"1\"" : "") + " w:styleId=\"" + s.Id + "\"><w:name w:val=\"" + s.Name + "\"/>");
            if (s.Based != null) x.Append("<w:basedOn w:val=\"").Append(s.Based).Append("\"/>");
            if (s.Level >= 0 || s.Id == "Title" || s.Id == "Lead") x.Append("<w:next w:val=\"Normal\"/>");
            x.Append("<w:qFormat/><w:pPr>").Append(s.Level >= 0 || s.Id == "Title" ? "<w:keepNext/><w:keepLines/>" : "<w:widowControl/>");
            if (s.Above != null) x.Append("<w:pBdr>").Append(Border("top", s.Above, s.AboveSpace, null)).Append("</w:pBdr>");
            x.Append("<w:spacing w:before=\"").Append(Tw(s.Before)).Append("\" w:after=\"").Append(Tw(s.After)).Append("\" w:line=\"").Append(I(s.Share * 240)).Append("\" w:lineRule=\"auto\"/><w:ind w:right=\"").Append(Tw(s.Right)).Append("\"/>");
            if (s.Align != "l") x.Append("<w:jc w:val=\"").Append(s.Align == "ctr" ? "center" : s.Align == "r" ? "right" : "both").Append("\"/>");
            if (s.Level >= 0) x.Append("<w:outlineLvl w:val=\"").Append(s.Level).Append("\"/>");
            return x.Append("</w:pPr><w:rPr>").Append(Marks(s.Look, normal)).Append("</w:rPr></w:style>").ToString();
        }

        byte[] All(object paper, string title)
        {
            List<object> sheets = Json.List(paper, "slides") ?? new List<object>();
            object pageOf = Json.Get(paper, "page");
            bool hard = sheets.Count > 0 && Json.Bool(sheets[0], "fixed");
            double[] m = { 96, 96, 96, 96 };
            double wide = 793.7, high = 1122.52;
            object w0 = Json.Get(pageOf, "w"), h0 = Json.Get(pageOf, "h");
            if (w0 is double) wide = (double)w0;
            if (h0 is double) high = (double)h0;
            List<object> pm = Json.List(pageOf, "m");
            if (hard)
            {
                wide = D(sheets[0], "w", wide);
                high = D(sheets[0], "h", high);
                List<object> pad = Json.List(sheets[0], "pad");
                for (int i = 0; i < 4 && pad != null; i++) m[i] = Json.Num(pad[i]);
            }
            else if (pm != null) for (int i = 0; i < 4; i++) if (pm[i] is double) m[i] = (double)pm[i];
            object bg = sheets.Count > 0 ? Json.Get(sheets[0], "bg") : null;
            if (bg != null) ground = Json.Str(bg, "c") ?? ground;
            Dictionary<string, int> tags = new Dictionary<string, int>();
            foreach (object s in sheets) Heads(Json.List(s, "blocks"), tags);
            int h1;
            tags.TryGetValue("h1", out h1);
            single = h1 == 1;
            List<double> lefts = new List<double>();
            Dictionary<string, int> targets = new Dictionary<string, int>();
            foreach (object s in sheets) Rows(Json.List(s, "blocks"), lefts, targets);
            lefts.Sort();
            foreach (object s in sheets) Level(Json.List(s, "blocks"), lefts, targets);
            foreach (object s in sheets) Learn(Json.List(s, "blocks"), D(s, "x1", wide), false);
            Settle();
            foreach (string must in new[] { "Heading1", "Heading2", "Heading3" }) if (styles.ContainsKey("Title") && !styles.ContainsKey(must) && must == "Heading1" || false) { Look k = styles["Title"].Look; styles[must] = new Style { Id = must, Name = NameOf(must), Level = must[7] - '1', Based = "Normal", Look = new Look { Face = k.Face, Bold = k.Bold, Real = k.Real, Color = k.Color, Size = styles["Normal"].Look.Size * 1.35 }, Before = 24, After = 6, Share = 1.1 }; }
            foreach (Style s in styles.Values) if (s.Ruled < s.Count || s.Ruled == 0) s.Above = null;
            tableStyle = new Style { Id = "TableText", Name = "Table text", Based = "Normal" };
            foreach (object s in sheets) LearnTables(Json.List(s, "blocks"), tableStyle);
            string tl = Most(tableStyle.Looks), ts = Most(tableStyle.Shares);
            tableStyle.Look = tl == null ? styles["Normal"].Look : tableStyle.Known[tl];
            tableStyle.Share = ts == null ? styles["Normal"].Share : double.Parse(ts, CultureInfo.InvariantCulture);
            double width = wide - m[1] - m[3];
            string heads = "";
            bool own = (Json.List(pageOf, "first") ?? new List<object>()).Count > 0;
            StringBuilder parts = new StringBuilder();
            foreach (string where in new[] { "top", "bottom" })
                foreach (bool first in new[] { false, true })
                {
                    string body = hard ? null : Edges(pageOf, where, first, width);
                    if (body == null && !(first && own)) continue;
                    string kind = where == "top" ? "header" : "footer", file = kind + (first ? 2 : 1) + ".xml", root = where == "top" ? "w:hdr" : "w:ftr";
                    pkg.Add("word/" + file, Top + "<" + root + Spaces + ">" + (body ?? "<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\"/></w:pPr></w:p>") + "</" + root + ">");
                    parts.Append("<Override PartName=\"/word/").Append(file).Append("\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.").Append(kind).Append("+xml\"/>");
                    heads += "<w:" + kind + "Reference w:type=\"" + (first ? "first" : "default") + "\" r:id=\"" + Link(kind, file, false) + "\"/>";
                }
            double foot = 0;
            foreach (object b in Json.List(pageOf, "boxes") ?? new List<object>()) foot = Math.Max(foot, D(b, "z", 12) * 1.25);
            page = "<w:pgSz w:w=\"" + Tw(wide) + "\" w:h=\"" + Tw(high) + "\"" + (wide > high ? " w:orient=\"landscape\"" : "") + "/><w:pgMar w:top=\"" + Tw(m[0]) + "\" w:right=\"" + Tw(m[1]) + "\" w:bottom=\"" + Tw(m[2]) + "\" w:left=\"" + Tw(m[3]) + "\" w:header=\"" + Tw(Math.Max(0, (m[0] - foot) / 2)) + "\" w:footer=\"" + Tw(Math.Max(0, (m[2] - foot) / 2)) + "\" w:gutter=\"0\"/>";
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < sheets.Count; i++)
            {
                List<object> blocks = Json.List(sheets[i], "blocks") ?? new List<object>();
                double x0 = D(sheets[i], "x0", 0), x1 = D(sheets[i], "x1", width);
                foreach (object it in Json.List(sheets[i], "items") ?? new List<object>()) anchor += Behind(it, hard ? 0 : m[3], hard ? 0 : m[0]);
                if (i > 0 && blocks.Count > 0) (blocks[0] as Dictionary<string, object>)["brk"] = 1.0;
                double lead = blocks.Count > 0 ? Math.Max(0, D(blocks[0], "y0", 0) - (hard ? m[0] : 0)) : 0;
                text.Append(Blocks(blocks, x0, x1, false, lead));
                if (anchor.Length > 0) { text.Append("<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/></w:pPr>").Append(anchor).Append("</w:p>"); Clear(); }
            }
            string all = text.ToString();
            if (all.EndsWith("</w:tbl>", StringComparison.Ordinal)) all += "<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/></w:pPr></w:p>";
            string behind = ground == "FFFFFF" ? "" : "<w:background w:color=\"" + ground + "\"/>";
            pkg.Add("word/document.xml", Top + "<w:document" + Spaces + " mc:Ignorable=\"\">" + behind + "<w:body>" + all + "<w:sectPr>" + heads + page + "<w:cols w:space=\"720\"/>" + (own ? "<w:titlePg/>" : "") + "</w:sectPr></w:body></w:document>");
            StringBuilder st = new StringBuilder(Top + "<w:styles xmlns:w=\"" + W + "\"><w:docDefaults><w:rPrDefault><w:rPr><w:lang w:val=\"" + lang + "\" w:eastAsia=\"en-US\" w:bidi=\"ar-SA\"/></w:rPr></w:rPrDefault><w:pPrDefault/></w:docDefaults>");
            st.Append(StyleXml(styles["Normal"], null));
            foreach (Style s in styles.Values) if (s.Id != "Normal") st.Append(StyleXml(s, styles["Normal"].Look));
            if (Tables > 0) { tableStyle.Right = 0; st.Append(StyleXml(tableStyle, styles["Normal"].Look)); }
            st.Append("<w:style w:type=\"table\" w:default=\"1\" w:styleId=\"TableNormal\"><w:name w:val=\"Normal Table\"/><w:uiPriority w:val=\"99\"/><w:semiHidden/><w:unhideWhenUsed/><w:tblPr><w:tblInd w:w=\"0\" w:type=\"dxa\"/><w:tblCellMar><w:top w:w=\"0\" w:type=\"dxa\"/><w:left w:w=\"108\" w:type=\"dxa\"/><w:bottom w:w=\"0\" w:type=\"dxa\"/><w:right w:w=\"108\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr></w:style></w:styles>");
            pkg.Add("word/styles.xml", st.ToString());
            if (lists.Count > 0)
            {
                foreach (KeyValuePair<string, int> e in lists)
                {
                    abstracts.Append("<w:abstractNum w:abstractNumId=\"").Append(e.Value).Append("\"><w:multiLevelType w:val=\"multilevel\"/>");
                    foreach (string lvl in levels[e.Key].Values) abstracts.Append(lvl);
                    abstracts.Append("</w:abstractNum>");
                    nums.Append("<w:num w:numId=\"").Append(e.Value).Append("\"><w:abstractNumId w:val=\"").Append(e.Value).Append("\"/></w:num>");
                }
                pkg.Add("word/numbering.xml", Top + "<w:numbering xmlns:w=\"" + W + "\">" + abstracts + nums + "</w:numbering>");
                parts.Append("<Override PartName=\"/word/numbering.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.numbering+xml\"/>");
                rels.Append("<Relationship Id=\"rId4\" Type=\"" + Rel + "numbering\" Target=\"numbering.xml\"/>");
            }
            bool fonts = Fonts();
            pkg.Add("word/settings.xml", Top + "<w:settings xmlns:w=\"" + W + "\">" + (ground == "FFFFFF" ? "" : "<w:displayBackgroundShape/>") + (fonts ? "<w:embedTrueTypeFonts/><w:saveSubsetFonts/>" : "") + (D(paper, "hyphens", 0) > 0 ? "<w:autoHyphenation/>" : "") + "<w:defaultTabStop w:val=\"720\"/><w:characterSpacingControl w:val=\"doNotCompress\"/><w:compat><w:compatSetting w:name=\"compatibilityMode\" w:uri=\"http://schemas.microsoft.com/office/word\" w:val=\"15\"/></w:compat><w:themeFontLang w:val=\"" + lang + "\"/></w:settings>");
            string major = styles.ContainsKey("Title") ? styles["Title"].Look.Face : styles.ContainsKey("Heading1") ? styles["Heading1"].Look.Face : styles["Normal"].Look.Face;
            pkg.Add("word/theme/theme1.xml", DeckMaker.ThemeXml(title.Length > 0 && title.Length < 60 ? title : "Document", new[] { ink, "FFFFFF", soft, rule, accent, soft, DeckMaker.Mix(accent, "FFFFFF", .45), "B35900", "1A7F64", "8250DF", accent, soft }, major, styles["Normal"].Look.Face));
            const string Main = "application/vnd.openxmlformats-officedocument.wordprocessingml.";
            pkg.Add("[Content_Types].xml", Top + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"png\" ContentType=\"image/png\"/><Default Extension=\"jpeg\" ContentType=\"image/jpeg\"/>" + (fonts ? "<Default Extension=\"odttf\" ContentType=\"application/vnd.openxmlformats-officedocument.obfuscatedFont\"/>" : "") + (charts > 0 ? "<Default Extension=\"xlsx\" ContentType=\"" + OfficeChart.XlsxType + "\"/>" : "") +
                "<Override PartName=\"/word/document.xml\" ContentType=\"" + Main + "document.main+xml\"/><Override PartName=\"/word/styles.xml\" ContentType=\"" + Main + "styles+xml\"/><Override PartName=\"/word/settings.xml\" ContentType=\"" + Main + "settings+xml\"/><Override PartName=\"/word/fontTable.xml\" ContentType=\"" + Main + "fontTable+xml\"/><Override PartName=\"/word/theme/theme1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.theme+xml\"/><Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>" + parts + types + "</Types>");
            pkg.Add("_rels/.rels", Rels("<Relationship Id=\"rId1\" Type=\"" + Rel + "officeDocument\" Target=\"word/document.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/>"));
            pkg.Add("word/_rels/document.xml.rels", Rels("<Relationship Id=\"rId1\" Type=\"" + Rel + "styles\" Target=\"styles.xml\"/><Relationship Id=\"rId2\" Type=\"" + Rel + "settings\" Target=\"settings.xml\"/><Relationship Id=\"rId3\" Type=\"" + Rel + "fontTable\" Target=\"fontTable.xml\"/><Relationship Id=\"rId5\" Type=\"" + Rel + "theme\" Target=\"theme/theme1.xml\"/>" + rels));
            pkg.Add("docProps/core.xml", DocXml.Core(title, DocXml.Author(), DateTime.UtcNow));
            return pkg.ToBytes();
        }

        static string Rels(string inner) { return Top + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" + inner + "</Relationships>"; }

        bool Fonts()
        {
            SortedDictionary<string, SortedDictionary<string, string>> families = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
            StringBuilder links = new StringBuilder(), sb = new StringBuilder();
            List<string> missing = new List<string>();
            int n = 0;
            foreach (OfficeFace f in faces.Values)
            {
                byte[] raw = art.Font == null ? null : art.Font(f), ttf = raw == null ? null : OfficeFonts.Renamed(raw, f.Family, f.Bold, f.Italic);
                if (ttf == null) { if (!missing.Contains(f.Family)) missing.Add(f.Family); continue; }
                Guid key = Guid.NewGuid();
                pkg.Add("word/fonts/font" + (++n) + ".odttf", OfficeFonts.Hidden(ttf, key));
                links.Append("<Relationship Id=\"rId").Append(n).Append("\" Type=\"" + Rel + "font\" Target=\"fonts/font").Append(n).Append(".odttf\"/>");
                SortedDictionary<string, string> set;
                if (!families.TryGetValue(f.Family, out set)) families[f.Family] = set = new SortedDictionary<string, string>(StringComparer.Ordinal);
                set[f.Bold && f.Italic ? "4 embedBoldItalic" : f.Italic ? "3 embedItalic" : f.Bold ? "2 embedBold" : "1 embedRegular"] = " r:id=\"rId" + n + "\" w:fontKey=\"{" + key.ToString("D").ToUpperInvariant() + "}\"";
            }
            foreach (KeyValuePair<string, SortedDictionary<string, string>> e in families)
            {
                sb.Append("<w:font w:name=\"").Append(Esc(e.Key)).Append("\"><w:charset w:val=\"00\"/><w:family w:val=\"auto\"/><w:pitch w:val=\"variable\"/>");
                foreach (KeyValuePair<string, string> w in e.Value) sb.Append("<w:").Append(w.Key.Substring(2)).Append(w.Value).Append("/>");
                sb.Append("</w:font>");
            }
            pkg.Add("word/fontTable.xml", Top + "<w:fonts xmlns:w=\"" + W + "\" xmlns:r=\"" + R + "\">" + sb + "</w:fonts>");
            if (n > 0) pkg.Add("word/_rels/fontTable.xml.rels", Rels(links.ToString()));
            if (missing.Count > 0) Told.Add("the typeface " + string.Join(" and ", missing.ToArray()) + " could not be put into the file; where it isn't installed another one shows");
            return n > 0;
        }
    }
}
