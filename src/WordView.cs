using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed class WordView : OfficeView
    {
        const string Doc = "word/document.xml";

        sealed class Props
        {
            public readonly Dictionary<string, string> S = new Dictionary<string, string>();
            public readonly Dictionary<string, XmlElement> E = new Dictionary<string, XmlElement>();
            public Props Copy() { Props p = new Props(); foreach (KeyValuePair<string, string> k in S) p.S[k.Key] = k.Value; foreach (KeyValuePair<string, XmlElement> k in E) p.E[k.Key] = k.Value; return p; }
            public string Get(string k) { string v; return S.TryGetValue(k, out v) ? v : null; }
            public bool On(string k) { string v = Get(k); return v != null && v != "0" && v != "false" && v != "off" && v != "none"; }
            public double Num(string k, double none) { return OfficeView.Num(Get(k), none); }
        }

        sealed class Style
        {
            public string Based;
            public XmlElement P, R, T;
            public readonly Dictionary<string, XmlElement> Parts = new Dictionary<string, XmlElement>();
        }

        readonly Dictionary<string, Style> styles = new Dictionary<string, Style>();
        readonly Dictionary<string, string> nums = new Dictionary<string, string>();
        readonly Dictionary<string, XmlElement[]> levels = new Dictionary<string, XmlElement[]>();
        readonly Dictionary<string, Dictionary<int, int>> fresh = new Dictionary<string, Dictionary<int, int>>();
        readonly Dictionary<string, int[]> counts = new Dictionary<string, int[]>();
        readonly Dictionary<string, int> families = new Dictionary<string, int>();
        readonly List<string> notes = new List<string>(), remarks = new List<string>();
        readonly Dictionary<string, string> comments = new Dictionary<string, string>();
        Props whole = new Props();
        XmlElement wholeP;
        string normal, part = Doc;
        double tail;
        bool apart, old = true;
        string lastStyle;
        int noted;
        double column = 600;

        static double Tw(string s) { return Num(s, 0) / 15; }

        void Add(Props p, XmlElement pr)
        {
            foreach (XmlElement c in All(pr))
            {
                string n = c.LocalName;
                switch (n)
                {
                    case "pBdr": case "tabs": case "sectPr": case "framePr": p.E[n] = c; continue;
                    case "rPr": case "rPrChange": case "pPrChange": continue;
                    case "numPr": { string id = A(C(c, "numId"), "val"), l = A(C(c, "ilvl"), "val"); if (id != null) p.S["numId"] = id; if (l != null) p.S["ilvl"] = l; continue; }
                    case "rFonts":
                        {
                            string t = A(c, "asciiTheme") ?? A(c, "hAnsiTheme"), f = A(c, "ascii") ?? A(c, "hAnsi");
                            if (t != null) p.S["font"] = t.StartsWith("major", StringComparison.Ordinal) ? Major : Minor;
                            else if (f != null) p.S["font"] = f;
                            continue;
                        }
                    case "ind":
                        if (A(c, "hanging") != null) p.S.Remove("ind.firstLine");
                        if (A(c, "firstLine") != null) p.S.Remove("ind.hanging");
                        break;
                }
                bool any = false;
                foreach (XmlAttribute a in c.Attributes)
                {
                    if (a.Name.StartsWith("xmlns", StringComparison.Ordinal)) continue;
                    any = true;
                    string k = a.LocalName == "start" ? "left" : a.LocalName == "end" ? "right" : a.LocalName;
                    p.S[k == "val" ? n : n + "." + k] = a.Value;
                }
                if (!any) p.S[n] = "1";
            }
        }

        void Chain(Props p, string id, bool run)
        {
            List<Style> l = new List<Style>();
            Style s;
            for (int i = 0; i < 20 && id != null && styles.TryGetValue(id, out s); i++) { l.Add(s); id = s.Based; }
            l.Reverse();
            foreach (Style x in l) Add(p, run ? x.R : x.P);
        }

        void Read()
        {
            ReadTheme(Parts.Of(Doc, "theme"));
            XmlElement compat = C(Parts.Xml(Parts.Of(Doc, "settings")), "compat");
            apart = C(compat, "doNotUseHTMLParagraphAutoSpacing") != null;
            foreach (XmlElement s in All(compat)) if (A(s, "name") == "compatibilityMode" && Num(A(s, "val"), 0) >= 15) old = false;
            XmlElement st = Parts.Xml(Parts.Of(Doc, "styles") ?? "word/styles.xml");
            Add(whole, C(C(st, "docDefaults", "rPrDefault"), "rPr"));
            wholeP = C(C(st, "docDefaults", "pPrDefault"), "pPr");
            foreach (XmlElement s in All(st))
            {
                if (s.LocalName != "style") continue;
                Style x = new Style { Based = A(C(s, "basedOn"), "val"), P = C(s, "pPr"), R = C(s, "rPr"), T = s };
                foreach (XmlElement c in All(s)) if (c.LocalName == "tblStylePr") x.Parts[A(c, "type") ?? ""] = c;
                string id = A(s, "styleId") ?? "";
                styles[id] = x;
                if (A(s, "type") == "paragraph" && A(s, "default") == "1") normal = id;
            }
            XmlElement nm = Parts.Xml(Parts.Of(Doc, "numbering"));
            foreach (XmlElement a in All(nm))
            {
                if (a.LocalName == "abstractNum")
                {
                    XmlElement[] l = new XmlElement[9];
                    foreach (XmlElement v in All(a)) if (v.LocalName == "lvl") { int i = (int)Num(A(v, "ilvl"), 0); if (i >= 0 && i < 9) l[i] = v; }
                    levels[A(a, "abstractNumId") ?? ""] = l;
                }
                else if (a.LocalName == "num")
                {
                    string id = A(a, "numId") ?? "";
                    nums[id] = A(C(a, "abstractNumId"), "val") ?? "";
                    foreach (XmlElement o in All(a)) if (o.LocalName == "lvlOverride" && C(o, "startOverride") != null) { if (!fresh.ContainsKey(id)) fresh[id] = new Dictionary<int, int>(); fresh[id][(int)Num(A(o, "ilvl"), 0)] = (int)Num(A(C(o, "startOverride"), "val"), 1); }
                }
            }
            XmlElement cm = Parts.Xml(Parts.Of(Doc, "comments"));
            foreach (XmlElement c in All(cm)) { StringBuilder sb = new StringBuilder(); foreach (XmlNode t in c.GetElementsByTagName("*")) if (t.LocalName == "t") sb.Append(t.InnerText); else if (t.LocalName == "p" && sb.Length > 0) sb.Append(' '); comments[A(c, "id") ?? ""] = (A(c, "author") ?? "") + ": " + sb; }
            XmlElement ft = Parts.Xml(Parts.Of(Doc, "fontTable"));
            string table = Parts.Of(Doc, "fontTable");
            foreach (XmlElement f in All(ft))
                foreach (XmlElement e in All(f))
                {
                    if (!e.LocalName.StartsWith("embed", StringComparison.Ordinal)) continue;
                    string[] link;
                    Guid key;
                    if (!Parts.Links(table).TryGetValue(Id(e, "id") ?? "", out link) || !Guid.TryParse(A(e, "fontKey") ?? "", out key)) continue;
                    byte[] b = Parts.Bytes(link[0]);
                    if (b == null) continue;
                    string file = "f" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".ttf";
                    File.WriteAllBytes(Path.Combine(Parts.Folder, file), OfficeFonts.Hidden(b, key));
                    Faces.Append("@font-face{font-family:'").Append((A(f, "name") ?? "").Replace("'", "")).Append("';src:url(").Append(file).Append(");font-weight:").Append(e.LocalName.IndexOf("Bold", StringComparison.Ordinal) > 0 ? "700" : "400").Append(e.LocalName.IndexOf("Italic", StringComparison.Ordinal) > 0 ? ";font-style:italic" : "").Append("}\n");
                }
        }

        int FamilyClass(string name)
        {
            int n;
            if (!families.TryGetValue(name, out n)) families[name] = n = families.Count + 1;
            return n;
        }

        string Color(Props p, string key)
        {
            string v = p.Get(key), t = p.Get(key + ".themeColor") ?? p.Get(key + ".themeFill");
            if (Hex(v)) return "#" + v;
            return v == null || v == "auto" ? null : t == null ? null : Scheme(t) == null ? null : "#" + Scheme(t);
        }

        protected override string Scheme(string name)
        {
            switch (name) { case "text1": case "tx1": name = "dk1"; break; case "background1": case "bg1": name = "lt1"; break; case "text2": case "tx2": name = "dk2"; break; case "background2": case "bg2": name = "lt2"; break; }
            return base.Scheme(name);
        }

        static readonly Dictionary<string, string> Pens = new Dictionary<string, string> { { "yellow", "#ffff00" }, { "green", "#00ff00" }, { "cyan", "#00ffff" }, { "magenta", "#ff00ff" }, { "blue", "#0000ff" }, { "red", "#ff0000" }, { "darkBlue", "#000080" }, { "darkCyan", "#008080" }, { "darkGreen", "#008000" }, { "darkMagenta", "#800080" }, { "darkRed", "#800000" }, { "darkYellow", "#808000" }, { "darkGray", "#808080" }, { "lightGray", "#c0c0c0" }, { "black", "#000" }, { "white", "#fff" } };

        string RunCss(Props p, Props from, out string cls)
        {
            StringBuilder s = new StringBuilder();
            cls = "";
            string font = p.Get("font") ?? "Times New Roman";
            if (from == null || font != (from.Get("font") ?? "Times New Roman")) cls = "f" + FamilyClass(font);
            string z = p.Get("sz") ?? "20";
            if (from == null || z != (from.Get("sz") ?? "20")) s.Append("font-size:").Append(N(Num(z, 20) / 2)).Append("pt;");
            if (from == null || p.On("b") != from.On("b")) s.Append(p.On("b") ? "font-weight:700;" : from == null ? Weight(font) : "font-weight:400;");
            if (from == null ? p.On("i") : p.On("i") != from.On("i")) s.Append(p.On("i") ? "font-style:italic;" : "font-style:normal;");
            string c = Color(p, "color");
            if (from == null || c != Color(from, "color")) s.Append("color:").Append(c ?? "#000").Append(';');
            string deco = (p.On("u") ? "underline " : "") + (p.On("strike") || p.On("dstrike") ? "line-through" : "");
            if (deco.Length > 0) s.Append("text-decoration:").Append(deco.Trim()).Append(';');
            if (from == null ? p.On("caps") : p.On("caps") != from.On("caps")) s.Append(p.On("caps") ? "text-transform:uppercase;" : "text-transform:none;");
            if (from == null ? p.On("smallCaps") : p.On("smallCaps") != from.On("smallCaps")) s.Append(p.On("smallCaps") ? "font-variant-caps:small-caps;" : "font-variant-caps:normal;");
            double gap = p.Num("spacing", 0);
            if (from == null ? gap != 0 : gap != from.Num("spacing", 0)) s.Append("letter-spacing:").Append(N(gap / 20)).Append("pt;");
            string pen, hl = p.Get("highlight");
            if (hl != null && Pens.TryGetValue(hl, out pen)) s.Append("background:").Append(pen).Append(';');
            else if (from != null && Hex(p.Get("shd.fill"))) s.Append("background:#").Append(p.Get("shd.fill")).Append(';');
            string va = p.Get("vertAlign");
            if (from != null && va == "superscript") s.Append("vertical-align:super;font-size:.65em;line-height:0;"); else if (from != null && va == "subscript") s.Append("vertical-align:sub;font-size:.65em;line-height:0;");
            return s.ToString();
        }

        static string Side(XmlElement b, string css, bool cell)
        {
            string v = A(b, "val");
            if (b == null) return "";
            if (v == null || v == "nil" || v == "none") return cell ? "border-" + css + ":0;" : "";
            double w = Math.Max(.5, Num(A(b, "sz"), 4) / 8);
            string c = A(b, "color");
            return "border-" + css + ":" + N(w) + "pt " + (v == "double" ? "double" : v.IndexOf("dash", StringComparison.OrdinalIgnoreCase) >= 0 ? "dashed" : v.IndexOf("dot", StringComparison.OrdinalIgnoreCase) >= 0 ? "dotted" : "solid") + " " + (Hex(c) ? "#" + c : "#000") + ";";
        }

        static string Figure(int n, string fmt)
        {
            switch (fmt)
            {
                case "lowerLetter": case "upperLetter": { string s = ""; for (int k = n; k > 0 && s.Length < 4; ) { k--; s = (char)((fmt[0] == 'u' ? 'A' : 'a') + k % 26) + s; k /= 26; } return s; }
                case "lowerRoman": case "upperRoman": { int[] v = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 }; string[] r = { "m", "cm", "d", "cd", "c", "xc", "l", "xl", "x", "ix", "v", "iv", "i" }; StringBuilder sb = new StringBuilder(); for (int i = 0; i < 13 && n > 0 && n < 4000; i++) while (n >= v[i]) { sb.Append(r[i]); n -= v[i]; } return fmt[0] == 'u' ? sb.ToString().ToUpperInvariant() : sb.ToString(); }
                case "decimalZero": return n.ToString("00", CultureInfo.InvariantCulture);
            }
            return n.ToString(CultureInfo.InvariantCulture);
        }

        XmlElement Level(string id, int at) { string a; XmlElement[] l; return id != null && id != "0" && nums.TryGetValue(id, out a) && levels.TryGetValue(a, out l) ? l[Math.Max(0, Math.Min(8, at))] : null; }

        static string Glyphs(string s, string font)
        {
            int kind = (font ?? "").IndexOf("Symbol", StringComparison.Ordinal) >= 0 ? 1 : (font ?? "").IndexOf("ingdings", StringComparison.Ordinal) >= 0 ? 2 : 0;
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) { string m = c >= 0xF020 && c <= 0xF0FF ? PdfText.Pua(c & 0xFF, kind == 0 ? 1 : kind) : kind > 0 && c > 32 && c < 256 ? PdfText.Pua(c, kind) : null; sb.Append(m ?? (c >= 0xF020 && c <= 0xF0FF ? "\u2022" : c.ToString())); }
            return sb.ToString();
        }

        string Label(string id, int at, Props run, out string follow)
        {
            follow = "tab";
            XmlElement lvl = Level(id, at);
            if (lvl == null) return null;
            string a = nums[id], fmt = A(C(lvl, "numFmt"), "val") ?? "decimal", text = A(C(lvl, "lvlText"), "val") ?? "";
            follow = A(C(lvl, "suff"), "val") ?? "tab";
            int[] c;
            if (!counts.TryGetValue(a, out c)) counts[a] = c = new int[9];
            Dictionary<int, int> f;
            int first;
            if (fresh.TryGetValue(id, out f) && f.TryGetValue(at, out first)) { c[at] = first - 1; f.Remove(at); }
            else if (c[at] == 0) c[at] = (int)Num(A(C(lvl, "start"), "val"), 1) - 1;
            c[at]++;
            for (int i = at + 1; i < 9; i++) c[i] = 0;
            Add(run, C(lvl, "rPr"));
            if (fmt == "bullet") { string g = Glyphs(text, run.Get("font")); if (g != text) run.S["font"] = "Arial"; return g; }
            for (int i = 0; i <= at; i++) { XmlElement o = Level(id, i); text = text.Replace("%" + (i + 1), Figure(c[i] == 0 ? (int)Num(A(C(o, "start"), "val"), 1) : c[i], A(C(o, "numFmt"), "val") ?? "decimal")); }
            return fmt == "none" ? "" : text;
        }

        sealed class Cell { public Props Run; public XmlElement P; }

        string Para(XmlElement p, Cell cell, string nextStyle)
        {
            XmlElement direct = C(p, "pPr");
            string id = A(C(direct, "pStyle"), "val") ?? normal;
            Props pr = new Props();
            Add(pr, wholeP);
            if (cell != null) Add(pr, cell.P);
            Chain(pr, id, false);
            string num = A(C(C(direct, "numPr"), "numId"), "val") ?? pr.Get("numId");
            int at = (int)Num(A(C(C(direct, "numPr"), "ilvl"), "val") ?? pr.Get("ilvl"), 0);
            XmlElement lvl = Level(num, at);
            if (lvl != null) Add(pr, C(lvl, "pPr"));
            Add(pr, direct);
            Props run = whole.Copy();
            if (cell != null && cell.Run != null) foreach (KeyValuePair<string, string> k in cell.Run.S) run.S[k.Key] = k.Value;
            Chain(run, id, true);
            Props marks = run.Copy();
            string follow, label = lvl == null ? null : Label(num, at, marks, out follow);
            if (lvl == null) follow = "tab"; else follow = A(C(lvl, "suff"), "val") ?? "tab";
            StringBuilder css = new StringBuilder();
            string cls;
            css.Append(RunCss(run, null, out cls));
            double left = Tw(pr.Get("ind.left")), right = Tw(pr.Get("ind.right")), hang = Tw(pr.Get("ind.hanging")), firstLine = Tw(pr.Get("ind.firstLine")), before = pr.Num("spacing.before", 0) / 20, after = pr.Num("spacing.after", 0) / 20;
            if (pr.On("spacing.beforeAutospacing")) before = 14;
            if (pr.On("spacing.afterAutospacing")) after = 14;
            bool tight = pr.On("contextualSpacing");
            if (tight && lastStyle == id) { before = 0; }
            double top = apart ? tail + before : Math.Max(tail, before);
            tail = tight && nextStyle == id ? 0 : after;
            lastStyle = id;
            if (top > 0) css.Append("margin-top:").Append(N(top)).Append("pt;");
            XmlElement bd;
            bool framed = pr.E.TryGetValue("pBdr", out bd) || Hex(pr.Get("shd.fill"));
            if (left != 0) css.Append(left > 0 && !framed ? "padding-left:" : "margin-left:").Append(N(left)).Append("px;");
            if (right > 0) css.Append(framed ? "margin-right:" : "padding-right:").Append(N(right)).Append("px;");
            if (hang > 0) css.Append("text-indent:-").Append(N(hang)).Append("px;"); else if (firstLine > 0) css.Append("text-indent:").Append(N(firstLine)).Append("px;");
            string jc = pr.Get("jc");
            if (jc != null && jc != "left" && jc != "start") css.Append("text-align:").Append(jc == "both" || jc == "distribute" ? "justify" : jc == "center" ? "center" : "right").Append(';');
            string rule = pr.Get("spacing.lineRule") ?? "auto";
            double line = pr.Num("spacing.line", 240);
            if (rule == "auto") css.Append("--l:").Append(N(line / 240)).Append(';'); else if (rule == "exact") css.Append("line-height:").Append(N(line / 20)).Append("pt!important;"); else css.Append("--l:1;min-height:").Append(N(line / 20)).Append("pt;");
            if (bd != null)
                foreach (string side in new[] { "top", "right", "bottom", "left" })
                {
                    string b = Side(C(bd, side), side, false);
                    if (b.Length > 0) css.Append(b).Append(side == "top" || side == "bottom" ? "padding-" + side + ":" + N(Num(A(C(bd, side), "space"), 1)) + "pt;" : "");
                }
            if (Hex(pr.Get("shd.fill"))) css.Append("background:#").Append(pr.Get("shd.fill")).Append(';');
            if (pr.On("pageBreakBefore")) css.Append("break-before:page;");
            if (pr.On("keepNext")) css.Append("break-after:avoid;");
            if (pr.On("keepLines")) css.Append("break-inside:avoid;");
            StringBuilder stops = new StringBuilder();
            XmlElement tabs;
            if (pr.E.TryGetValue("tabs", out tabs)) foreach (XmlElement t in All(tabs)) if (A(t, "val") != "clear") stops.Append(stops.Length > 0 ? "|" : "").Append(N(Tw(A(t, "pos")))).Append(' ').Append(A(t, "val") ?? "left").Append(' ').Append(A(t, "leader") ?? "none");
            StringBuilder inner = new StringBuilder();
            Fields.Clear();
            Runs(p, run, inner);
            string body = inner.ToString();
            bool empty = body.Length == 0;
            StringBuilder o = new StringBuilder("<p class=\"").Append(rule == "exact" ? cls + " x" : cls).Append("\" style=\"").Append(css).Append('"');
            if (body.IndexOf("class=\"t\"", StringComparison.Ordinal) >= 0 || stops.Length > 0) o.Append(" data-t=\"").Append(stops).Append("\" data-h=\"").Append(N(hang > 0 ? left : 0)).Append('"');
            o.Append('>');
            if (!string.IsNullOrEmpty(label))
            {
                string lc, ls = RunCss(marks, run, out lc);
                o.Append("<span class=\"n ").Append(lc).Append("\" style=\"").Append(ls).Append(hang > 0 && follow == "tab" ? "min-width:" + N(hang) + "px;" : follow == "nothing" ? "" : "margin-right:.45em;").Append("\">").Append(Esc(label)).Append("</span>");
            }
            o.Append(empty ? "&#8203;" : body).Append("</p>");
            XmlElement sp;
            if (body.IndexOf("<!--page-->", StringComparison.Ordinal) >= 0) return o.ToString().Replace("<!--page-->", "</p><p class=\"" + cls + "\" style=\"" + Regex.Replace(css.ToString(), "(margin-top|text-indent):[^;]*;", "") + "break-before:page\">").Replace("break-before:page\"></p>", "break-before:page;height:0;line-height:0\"></p>");
            return o.ToString();
        }

        readonly Stack<string> Fields = new Stack<string>();
        bool heading;

        void Runs(XmlNode n, Props run, StringBuilder o)
        {
            foreach (XmlElement c in All(n))
            {
                switch (c.LocalName)
                {
                    case "r": Run(c, run, o); break;
                    case "hyperlink": case "smartTag": case "customXml": case "dir": case "bdo": Runs(c, run, o); break;
                    case "fldSimple": { string w = (A(c, "instr") ?? "").Trim(); if (heading && Page(w, o)) break; Runs(c, run, o); break; }
                    case "sdt": Runs(C(c, "sdtContent"), run, o); break;
                    case "ins": case "moveTo": o.Append("<ins>"); Runs(c, run, o); o.Append("</ins>"); break;
                    case "del": case "moveFrom": o.Append("<del>"); Runs(c, run, o); o.Append("</del>"); break;
                    case "commentRangeStart": o.Append("<mark>"); open++; break;
                    case "commentRangeEnd": if (open > 0) { o.Append("</mark>"); open--; } break;
                    case "oMath": case "oMathPara": { StringBuilder m = new StringBuilder(); foreach (XmlNode t in c.GetElementsByTagName("*")) if (t.LocalName == "t") m.Append(t.InnerText); o.Append("<i>").Append(Esc(m.ToString())).Append("</i>"); break; }
                }
            }
            if (n.LocalName == "p") while (open > 0) { o.Append("</mark>"); open--; }
        }

        int open;

        static bool Page(string w, StringBuilder o)
        {
            string k = Regex.Match(w, @"^\w+").Value.ToUpperInvariant();
            if (k != "PAGE" && k != "NUMPAGES" && k != "SECTIONPAGES") return false;
            o.Append(k == "PAGE" ? "<b class=\"pn\">1</b>" : "<b class=\"pc\">1</b>");
            return true;
        }

        void Run(XmlElement r, Props from, StringBuilder o)
        {
            XmlElement rp = C(r, "rPr");
            Props p = from;
            string open1 = "", close = "";
            if (rp != null)
            {
                p = from.Copy();
                string cs = A(C(rp, "rStyle"), "val");
                if (cs != null) Chain(p, cs, true);
                Add(p, rp);
                if (p.On("vanish")) return;
                string cls, css = RunCss(p, from, out cls);
                if (css.Length + cls.Length > 0) { open1 = "<span" + (cls.Length > 0 ? " class=\"" + cls + "\"" : "") + (css.Length > 0 ? " style=\"" + css + "\"" : "") + ">"; close = "</span>"; }
            }
            StringBuilder s = new StringBuilder();
            foreach (XmlElement c in All(r))
            {
                bool hidden = Fields.Count > 0 && Fields.Peek().StartsWith("i", StringComparison.Ordinal) || Fields.Count > 0 && Fields.Peek().StartsWith("p", StringComparison.Ordinal);
                switch (c.LocalName)
                {
                    case "fldChar":
                        {
                            string k = A(c, "fldCharType");
                            if (k == "begin") Fields.Push("i");
                            else if (k == "separate" && Fields.Count > 0) { string w = Fields.Pop().Substring(1); Fields.Push(heading && Page(w.Trim(), s) ? "p" : "r"); }
                            else if (k == "end" && Fields.Count > 0) { string w = Fields.Pop(); if (w[0] == 'i' && heading) Page(w.Substring(1).Trim(), s); }
                            break;
                        }
                    case "instrText": if (Fields.Count > 0) Fields.Push(Fields.Pop() + c.InnerText); break;
                    case "t": case "delText": if (!hidden) s.Append(Esc(rp != null && p.Get("font") != null && Regex.IsMatch(p.Get("font"), "Symbol|ingdings") ? Glyphs(c.InnerText, p.Get("font")) : c.InnerText)); break;
                    case "tab": case "ptab": if (!hidden) s.Append("<span class=\"t\"></span>"); break;
                    case "br": if (!hidden) s.Append(A(c, "type") == "page" ? "<!--page-->" : A(c, "type") == "column" ? "" : "<br>"); break;
                    case "cr": s.Append("<br>"); break;
                    case "noBreakHyphen": s.Append("&#8209;"); break;
                    case "softHyphen": s.Append("&shy;"); break;
                    case "sym": { int code; if (int.TryParse(A(c, "char") ?? "", NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) s.Append(Esc(Glyphs(((char)(code < 0xF000 ? code + 0xF000 : code)).ToString(), A(c, "font")))); break; }
                    case "drawing": s.Append(Drawing(c)); break;
                    case "pict": case "object": s.Append(Old(c)); break;
                    case "AlternateContent": { XmlElement pick = C(c, "Choice"); s.Append(pick != null && C(pick, "drawing") != null ? Drawing(C(pick, "drawing")) : Old(C(c, "Fallback", "pict"))); break; }
                    case "footnoteReference": case "endnoteReference": s.Append("<sup>").Append(++noted).Append("</sup>"); Note(c.LocalName == "footnoteReference" ? "footnotes" : "endnotes", A(c, "id")); break;
                    case "commentReference": { string t; if (comments.TryGetValue(A(c, "id") ?? "", out t)) { remarks.Add(t); s.Append("<sup class=\"cm\">").Append(remarks.Count).Append("</sup>"); } break; }
                }
            }
            if (s.Length == 0) return;
            string text = s.ToString();
            int cut = text.IndexOf("<!--page-->", StringComparison.Ordinal);
            if (cut >= 0 && open1.Length > 0) text = text.Substring(0, cut) + close + "<!--page-->" + open1 + text.Substring(cut + 11);
            o.Append(open1).Append(text).Append(close);
        }

        void Note(string kind, string id)
        {
            string file = Parts.Of(Doc, kind);
            foreach (XmlElement n in All(Parts.Xml(file)))
                if (A(n, "id") == id)
                {
                    StringBuilder sb = new StringBuilder();
                    foreach (XmlNode t in n.GetElementsByTagName("*")) if (t.LocalName == "t") sb.Append(t.InnerText);
                    notes.Add("<sup>" + noted + "</sup> " + Esc(sb.ToString().Trim()));
                }
        }

        static double Emu(string s) { return Num(s, 0) / 9525; }

        string Drawing(XmlElement d)
        {
            XmlElement box = C(d, "inline") ?? C(d, "anchor");
            if (box == null) return "";
            XmlElement ext = C(box, "extent"), data = C(C(box, "graphic"), "graphicData");
            double w = Emu(A(ext, "cx")), h = Emu(A(ext, "cy"));
            string inner = "";
            foreach (XmlElement g in All(data))
            {
                if (g.LocalName == "pic") inner += Pic(g, w, h);
                else if (g.LocalName == "chart") { string[] l; if (Parts.Links(part).TryGetValue(Id(g, "id") ?? "", out l)) inner += Chart(l[0], w, h, 12); }
                else if (g.LocalName == "wsp") inner += Shape(g, w, h);
                else if (g.LocalName == "wgp" || g.LocalName == "wpc") foreach (XmlElement k in All(g)) inner += k.LocalName == "pic" ? Pic(k, w, h) : "";
            }
            if (inner.Length == 0) return "";
            if (box.LocalName == "inline")
            {
                XmlElement run = d.ParentNode as XmlElement, low = run == null ? null : C(run, "rPr", "position");
                double drop;
                return "<span class=\"d\" style=\"width:" + N(w) + "px;height:" + N(h) + "px" + (low != null && double.TryParse(A(low, "val"), NumberStyles.Float, CultureInfo.InvariantCulture, out drop) && Math.Abs(drop) < 400 ? ";vertical-align:" + N(drop * 2 / 3) + "px" : "") + "\">" + inner + "</span>";
            }
            XmlElement ph = C(box, "positionH"), pv = C(box, "positionV");
            string al = C(ph, "align") == null ? null : C(ph, "align").InnerText, from = A(ph, "relativeFrom");
            double x = C(ph, "posOffset") == null ? 0 : Emu(C(ph, "posOffset").InnerText), y = C(pv, "posOffset") == null ? 0 : Emu(C(pv, "posOffset").InnerText);
            if (from == "page") x -= margin[3];
            bool wrap = C(box, "wrapSquare") != null || C(box, "wrapTight") != null || C(box, "wrapThrough") != null;
            if (wrap && w < column * .92)
            {
                bool rightSide = al == "right" || al == null && x + w / 2 > column / 2;
                return "<span class=\"d\" style=\"float:" + (rightSide ? "right" : "left") + ";width:" + N(w) + "px;height:" + N(h) + "px;margin:" + N(Math.Max(0, y)) + "px " + (rightSide ? N(Math.Max(0, al == "right" ? 0 : column - x - w)) : N(Emu(A(box, "distR")))) + "px " + N(Emu(A(box, "distB"))) + "px " + (rightSide ? N(Emu(A(box, "distL"))) : N(Math.Max(0, x))) + "px\">" + inner + "</span>";
            }
            if (C(box, "wrapTopAndBottom") != null) return "<span class=\"d\" style=\"display:block;width:" + N(w) + "px;height:" + N(h) + "px;margin:" + N(Math.Max(0, y)) + "px 0 0 " + N(al == "center" ? (column - w) / 2 : al == "right" ? column - w : x) + "px\">" + inner + "</span>";
            string vf = A(pv, "relativeFrom");
            bool whole1 = vf == "page" || vf == "margin" || vf == "topMargin";
            if (vf == "page" || vf == "topMargin") y -= margin[0];
            return "<span class=\"d " + (whole1 ? "pg" : "") + "\" style=\"position:absolute;z-index:" + (A(box, "behindDoc") == "1" ? "-1" : "1") + ";left:" + N(al == "center" ? (column - w) / 2 : al == "right" ? column - w : x) + "px;top:" + N(y) + "px;width:" + N(w) + "px;height:" + N(h) + "px\">" + inner + "</span>";
        }

        string Pic(XmlElement pic, double w, double h)
        {
            XmlElement fill = C(pic, "blipFill"), blip = C(fill, "blip"), crop = C(fill, "srcRect"), geo = C(C(pic, "spPr"), "prstGeom");
            string src = Parts.Picture(part, Id(blip, "embed"));
            if (src == null) return "";
            double l = Num(A(crop, "l"), 0) / 1e5, t = Num(A(crop, "t"), 0) / 1e5, r = Num(A(crop, "r"), 0) / 1e5, b = Num(A(crop, "b"), 0) / 1e5, W = w / Math.Max(.01, 1 - l - r), H = h / Math.Max(.01, 1 - t - b);
            string g = A(geo, "prst"), round = g == "ellipse" ? "border-radius:50%;" : g == "roundRect" ? "border-radius:" + N(Math.Min(w, h) * .1667) + "px;" : "";
            return "<span style=\"position:absolute;inset:0;overflow:hidden;" + round + "\"><img src=\"" + src + "\" style=\"position:absolute;left:" + N(-l * W) + "px;top:" + N(-t * H) + "px;width:" + N(W) + "px;height:" + N(H) + "px\"></span>";
        }

        string Shape(XmlElement s, double w, double h)
        {
            XmlElement pr = C(s, "spPr"), ln = C(pr, "ln"), body = C(s, "bodyPr"), text = C(s, "txbx", "txbxContent");
            string fill = C(pr, "noFill") != null ? null : Fill(pr, part, null), line = C(ln, "noFill") != null || ln == null ? null : Fill(ln, part, null), g = A(C(pr, "prstGeom"), "prst");
            StringBuilder o = new StringBuilder("<span style=\"position:absolute;inset:0;box-sizing:border-box;" + (fill == null ? "" : "background:" + fill + ";") + (line == null ? "" : "border:" + N(Math.Max(.5, Num(A(ln, "w"), 9525) / 12700)) + "pt solid " + line + ";") + (g == "ellipse" ? "border-radius:50%;" : g == "roundRect" ? "border-radius:" + N(Math.Min(w, h) * .1667) + "px;" : "") + "\">");
            if (text != null)
            {
                double t = tail, col = column;
                string ls = lastStyle;
                tail = 0;
                lastStyle = null;
                column = w;
                string an = A(body, "anchor");
                o.Append("<span class=\"tx\" style=\"padding:").Append(N(Num(A(body, "tIns"), 45720) / 9525)).Append("px ").Append(N(Num(A(body, "rIns"), 91440) / 9525)).Append("px ").Append(N(Num(A(body, "bIns"), 45720) / 9525)).Append("px ").Append(N(Num(A(body, "lIns"), 91440) / 9525)).Append("px;justify-content:").Append(an == "ctr" ? "center" : an == "b" ? "flex-end" : "flex-start").Append("\">").Append(Regex.Replace(Blocks(text, null), "<(/?)p\\b", "<$1span").Replace("<span class=\"f", "<span class=\"q f")).Append("</span>");
                tail = t;
                lastStyle = ls;
                column = col;
            }
            return o.Append("</span>").ToString();
        }

        string Old(XmlElement p)
        {
            if (p == null) return "";
            foreach (XmlNode n in p.GetElementsByTagName("*"))
            {
                if (n.LocalName != "imagedata") continue;
                string src = Parts.Picture(part, Id((XmlElement)n, "id")), st = A(n.ParentNode as XmlElement, "style") ?? "";
                Match w = Regex.Match(st, @"width:([\d.]+)pt"), h = Regex.Match(st, @"height:([\d.]+)pt");
                if (src != null) return "<img src=\"" + src + "\" style=\"" + (w.Success ? "width:" + w.Groups[1].Value + "pt;" : "") + (h.Success ? "height:" + h.Groups[1].Value + "pt" : "") + "\">";
            }
            return "";
        }

        static XmlElement Pick(XmlElement a, string holder, string side) { return C(C(a, holder), side) ?? (side == "left" ? C(C(a, holder), "start") : side == "right" ? C(C(a, holder), "end") : null); }

        string Table(XmlElement t, Cell outer)
        {
            XmlElement pr = C(t, "tblPr"), look = C(pr, "tblLook");
            string id = A(C(pr, "tblStyle"), "val");
            List<Style> chain = new List<Style>();
            Style s;
            for (int i = 0; i < 12 && id != null && styles.TryGetValue(id, out s); i++) { chain.Insert(0, s); id = s.Based; }
            int flags = 0;
            string lv = A(look, "val");
            if (lv != null) int.TryParse(lv, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out flags);
            Func<string, int, bool> on = delegate(string n, int bit) { string v = A(look, n); return v != null ? v == "1" || v == "true" : (flags & bit) != 0; };
            bool fr = on("firstRow", 0x20), lr = on("lastRow", 0x40), fc = on("firstColumn", 0x80), lc = on("lastColumn", 0x100), nh = look != null && (A(look, "noHBand") != null ? A(look, "noHBand") == "1" : (flags & 0x200) != 0), nv = look == null || (A(look, "noVBand") != null ? A(look, "noVBand") == "1" : (flags & 0x400) != 0);
            List<double> cols = new List<double>();
            foreach (XmlElement g in All(C(t, "tblGrid"))) if (g.LocalName == "gridCol") cols.Add(Tw(A(g, "w")));
            double sum = 0;
            foreach (double c in cols) sum += c;
            string tw = A(C(pr, "tblW"), "type");
            double tv = Num(A(C(pr, "tblW"), "w"), 0), width = tw == "pct" ? column * tv / 5000 : tw == "dxa" && tv > 0 ? tv / 15 : sum;
            double[] pad = { 0, 7.2, 0, 7.2 };
            string[] names = { "top", "right", "bottom", "left" };
            List<XmlElement> sources = new List<XmlElement>();
            foreach (Style x in chain) sources.Add(C(x.T, "tblPr"));
            sources.Add(pr);
            foreach (XmlElement q in sources) for (int i = 0; i < 4; i++) { XmlElement m = Pick(q, "tblCellMar", names[i]); if (m != null) pad[i] = Tw(A(m, "w")); }
            string jc = A(C(pr, "jc"), "val");
            double ind = Tw(A(C(pr, "tblInd"), "w"));
            StringBuilder o = new StringBuilder("<table style=\"width:" + N(width) + "px;margin-top:" + N(tail) + "pt;" + (jc == "center" ? "margin-left:auto;margin-right:auto;" : jc == "right" || jc == "end" ? "margin-left:auto;" : ind != 0 || outer == null ? "margin-left:" + N(ind - (old && outer == null ? pad[3] : 0)) + "px;" : "") + (C(pr, "tblpPr") != null ? "float:" + (A(C(pr, "tblpPr"), "tblpXSpec") == "right" ? "right" : "left") + ";" : "") + "\"><colgroup>");
            foreach (double c in cols) o.Append("<col style=\"width:").Append(N(c)).Append("px\">");
            o.Append("</colgroup>");
            tail = 0;
            List<XmlElement> rows = new List<XmlElement>();
            foreach (XmlElement r in All(t)) if (r.LocalName == "tr") rows.Add(r); else if (r.LocalName == "sdt") foreach (XmlElement q in All(C(r, "sdtContent"))) if (q.LocalName == "tr") rows.Add(q);
            int[,] deep = new int[rows.Count, 64];
            Dictionary<string, int> top = new Dictionary<string, int>();
            for (int y = 0; y < rows.Count; y++)
            {
                int x = (int)Num(A(C(C(rows[y], "trPr"), "gridBefore"), "val"), 0);
                foreach (XmlElement c in Cells(rows[y]))
                {
                    XmlElement vm = C(C(c, "tcPr"), "vMerge");
                    int span = Math.Max(1, (int)Num(A(C(C(c, "tcPr"), "gridSpan"), "val"), 1)), from;
                    if (x < 64) { if (vm != null && A(vm, "val") != "restart" && top.TryGetValue("c" + x, out from)) { deep[from, x]++; deep[y, x] = -1; } else { deep[y, x] = 1; if (vm != null) top["c" + x] = y; else top.Remove("c" + x); } }
                    x += span;
                }
            }
            bool head = true, opened = false;
            for (int y = 0; y < rows.Count; y++)
            {
                XmlElement rp = C(rows[y], "trPr");
                bool h = head && C(rp, "tblHeader") != null && A(C(rp, "tblHeader"), "val") != "0";
                if (h && !opened) { o.Append("<thead>"); opened = true; }
                if (!h && opened) { o.Append("</thead>"); opened = false; }
                if (!h) head = false;
                double high = Tw(A(C(rp, "trHeight"), "val"));
                o.Append("<tr style=\"").Append(high > 0 ? "height:" + N(high) + "px;" : "").Append(C(rp, "cantSplit") != null ? "break-inside:avoid;" : "").Append("\">");
                int x = (int)Num(A(C(rp, "gridBefore"), "val"), 0), n = 0;
                if (x > 0) o.Append("<td colspan=\"").Append(x).Append("\"></td>");
                List<XmlElement> cells = Cells(rows[y]);
                foreach (XmlElement c in cells)
                {
                    XmlElement cp = C(c, "tcPr");
                    int span = Math.Max(1, (int)Num(A(C(cp, "gridSpan"), "val"), 1)), d = x < 64 ? deep[y, x] : 1;
                    bool last = ++n == cells.Count;
                    if (d < 0) { x += span; continue; }
                    List<XmlElement> looks = new List<XmlElement>();
                    Props run = new Props();
                    XmlElement para = null;
                    List<string> kinds = new List<string>();
                    int band = y - (fr ? 1 : 0);
                    if (!nh && band >= 0) kinds.Add(band % 2 == 0 ? "band1Horz" : "band2Horz");
                    if (!nv) { int k = x - (fc ? 1 : 0); if (k >= 0) kinds.Add(k % 2 == 0 ? "band1Vert" : "band2Vert"); }
                    if (fc && x == 0) kinds.Add("firstCol");
                    if (lc && last) kinds.Add("lastCol");
                    if (fr && y == 0) kinds.Add("firstRow");
                    if (lr && y == rows.Count - 1) kinds.Add("lastRow");
                    foreach (Style q in chain) { looks.Add(q.T); Add(run, q.R); if (q.P != null) para = q.P; }
                    foreach (string kind in kinds) foreach (Style q in chain) { XmlElement w; if (q.Parts.TryGetValue(kind, out w)) { looks.Add(w); Add(run, C(w, "rPr")); if (C(w, "pPr") != null) para = C(w, "pPr"); } }
                    StringBuilder css = new StringBuilder();
                    string back = null;
                    string[] edge = new string[4];
                    for (int i = 0; i < 4; i++)
                    {
                        bool rim = i == 0 ? y == 0 : i == 2 ? y + d >= rows.Count : i == 3 ? x == 0 : last;
                        XmlElement got = null;
                        foreach (XmlElement q in sources) got = Pick(q, "tblBorders", rim ? names[i] : i % 2 == 0 ? "insideH" : "insideV") ?? got;
                        foreach (XmlElement q in looks) got = Pick(C(q, "tcPr"), "tcBorders", names[i]) ?? (rim ? Pick(C(q, "tblPr"), "tblBorders", names[i]) : null) ?? got;
                        got = Pick(cp, "tcBorders", names[i]) ?? got;
                        edge[i] = Side(got, names[i], true);
                        XmlElement m = Pick(cp, "tcMar", names[i]);
                        css.Append("padding-").Append(names[i]).Append(':').Append(N(m == null ? pad[i] : Tw(A(m, "w")))).Append("px;");
                    }
                    foreach (XmlElement q in looks) { string f = A(C(C(q, "tcPr"), "shd"), "fill"); if (Hex(f)) back = f; else if (f == "auto") back = null; }
                    string own = A(C(cp, "shd"), "fill");
                    if (Hex(own)) back = own; else if (own == "auto") back = null;
                    foreach (string e in edge) css.Append(e);
                    if (back != null) css.Append("background:#").Append(back).Append(';');
                    string va = A(C(cp, "vAlign"), "val"), dir = A(C(cp, "textDirection"), "val");
                    if (va == "center") css.Append("vertical-align:middle;"); else if (va == "bottom") css.Append("vertical-align:bottom;");
                    if (dir == "btLr") css.Append("writing-mode:vertical-rl;transform:rotate(180deg);"); else if (dir == "tbRl") css.Append("writing-mode:vertical-rl;");
                    double keep = tail, wide = column;
                    string ls = lastStyle;
                    tail = 0;
                    lastStyle = null;
                    double room = 0;
                    for (int i = x; i < x + span && i < cols.Count; i++) room += cols[i];
                    column = Math.Max(20, room - pad[1] - pad[3]);
                    string text = Blocks(c, new Cell { Run = run, P = para });
                    o.Append("<td").Append(span > 1 ? " colspan=\"" + span + "\"" : "").Append(d > 1 ? " rowspan=\"" + d + "\"" : "").Append(" style=\"").Append(css).Append("\">").Append(text).Append(tail > 0 ? "<i class=\"e\" style=\"height:" + N(tail) + "pt\"></i>" : "").Append("</td>");
                    tail = keep;
                    lastStyle = ls;
                    column = wide;
                    x += span;
                }
                o.Append("</tr>");
            }
            if (opened) o.Append("</thead>");
            lastStyle = null;
            return o.Append("</table>").ToString();
        }

        static List<XmlElement> Cells(XmlElement r)
        {
            List<XmlElement> l = new List<XmlElement>();
            foreach (XmlElement c in All(r)) if (c.LocalName == "tc") l.Add(c); else if (c.LocalName == "sdt") foreach (XmlElement q in All(C(c, "sdtContent"))) if (q.LocalName == "tc") l.Add(q);
            return l;
        }

        static void Flat(XmlNode n, List<XmlElement> l)
        {
            foreach (XmlElement c in All(n))
            {
                if (c.LocalName == "sdt") Flat(C(c, "sdtContent"), l);
                else if (c.LocalName == "ins" || c.LocalName == "customXml" || c.LocalName == "smartTag") Flat(c, l);
                else l.Add(c);
            }
        }

        string Blocks(XmlNode n, Cell cell)
        {
            List<XmlElement> l = new List<XmlElement>();
            Flat(n, l);
            StringBuilder o = new StringBuilder();
            for (int i = 0; i < l.Count; i++) o.Append(One(l, i, cell));
            return o.ToString();
        }

        string One(List<XmlElement> l, int i, Cell cell)
        {
            if (l[i].LocalName == "tbl") return Table(l[i], cell);
            if (l[i].LocalName != "p") return "";
            XmlElement next = i + 1 < l.Count && l[i + 1].LocalName == "p" ? l[i + 1] : null;
            return Para(l[i], cell, next == null ? null : A(C(C(next, "pPr"), "pStyle"), "val") ?? normal);
        }

        readonly double[] margin = { 96, 96, 96, 96 };

        string Head(XmlElement sect, string kind, string type)
        {
            foreach (XmlElement r in All(sect))
            {
                if (r.LocalName != kind + "Reference" || (A(r, "type") ?? "default") != type) continue;
                string[] l;
                if (!Parts.Links(Doc).TryGetValue(Id(r, "id") ?? "", out l)) return null;
                string was = part;
                part = l[0];
                heading = true;
                tail = 0;
                lastStyle = null;
                string s = Blocks(Parts.Xml(part), null);
                part = was;
                heading = false;
                tail = 0;
                return s;
            }
            return null;
        }

        string Build()
        {
            Read();
            XmlElement body = C(Parts.Xml(Doc), "body");
            if (body == null) throw new InvalidDataException("no document part");
            List<XmlElement> l = new List<XmlElement>();
            Flat(body, l);
            List<KeyValuePair<int, XmlElement>> ends = new List<KeyValuePair<int, XmlElement>>();
            for (int i = 0; i < l.Count; i++) { XmlElement q = l[i].LocalName == "sectPr" ? l[i] : C(l[i], "pPr", "sectPr"); if (q != null) ends.Add(new KeyValuePair<int, XmlElement>(i, q)); }
            StringBuilder css = new StringBuilder(), text = new StringBuilder(), heads = new StringBuilder();
            int at = 0;
            Dictionary<string, string> had = new Dictionary<string, string>();
            for (int k = 0; k < Math.Max(1, ends.Count); k++)
            {
                XmlElement s = k < ends.Count ? ends[k].Value : null, sz = C(s, "pgSz"), m = C(s, "pgMar"), cs = C(s, "cols");
                double w = sz == null ? 816 : Tw(A(sz, "w")), h = sz == null ? 1056 : Tw(A(sz, "h"));
                string[] names = { "top", "right", "bottom", "left" };
                for (int i = 0; i < 4; i++) margin[i] = m == null ? 96 : Math.Abs(Tw(A(m, names[i])));
                int count = Math.Max(1, (int)Num(A(cs, "num"), 1));
                double space = cs == null ? 48 : Num(A(cs, "space"), 720) / 15;
                column = (w - margin[1] - margin[3] - (count - 1) * space) / count;
                css.Append("@page s").Append(k).Append("{size:").Append(N(w)).Append("px ").Append(N(h)).Append("px;margin:").Append(N(margin[0])).Append("px 0px ").Append(N(margin[2])).Append("px 0px}\n");
                string type = A(C(s, "type"), "val") ?? "nextPage";
                bool flow = k > 0 && type == "continuous";
                foreach (string kind in new[] { "header", "footer" }) foreach (string which in new[] { "default", "first", "even" }) { string x = Head(s, kind, which); if (x != null) had[kind + which] = x; }
                if (k == 0)
                {
                    heads.Append("<div id=\"heads\" hidden data-w=\"").Append(N(w)).Append("\" data-h=\"").Append(N(h)).Append("\" data-m=\"").Append(string.Join(" ", new List<double>(margin).ConvertAll(delegate(double v) { return N(v); }).ToArray())).Append("\" data-top=\"").Append(N(m == null ? 48 : Tw(A(m, "header")))).Append("\" data-low=\"").Append(N(m == null ? 48 : Tw(A(m, "footer")))).Append("\" data-first=\"").Append(C(s, "titlePg") != null && A(C(s, "titlePg"), "val") != "0" ? 1 : 0).Append("\">");
                    foreach (KeyValuePair<string, string> x in had) heads.Append("<div data-k=\"").Append(x.Key).Append("\">").Append(x.Value).Append("</div>");
                    heads.Append("</div>");
                }
                text.Append("<section style=\"padding:0 ").Append(N(margin[1])).Append("px 0 ").Append(N(margin[3])).Append("px;page:s").Append(flow ? 0 : k).Append(count > 1 ? ";column-count:" + count + ";column-gap:" + N(space) + "px;column-fill:" + (k == ends.Count - 1 ? "auto" : "balance") : "").Append(k > 0 && !flow ? ";break-before:page" : "").Append("\">");
                tail = flow ? tail : 0;
                int end = k < ends.Count ? ends[k].Key : l.Count - 1;
                for (; at <= end && at < l.Count; at++) text.Append(One(l, at, null));
                text.Append("</section>");
            }
            if (notes.Count > 0) text.Append("<section class=\"notes\">").Append("<p>").Append(string.Join("</p><p>", notes.ToArray())).Append("</p></section>");
            if (remarks.Count > 0) { text.Append("<section class=\"notes cmt\">"); for (int i = 0; i < remarks.Count; i++) text.Append("<p><sup class=\"cm\">").Append(i + 1).Append("</sup> ").Append(Esc(remarks[i])).Append("</p>"); text.Append("</section>"); }
            string bg = A(C(Parts.Xml(Doc), "background"), "color");
            StringBuilder fam = new StringBuilder();
            foreach (KeyValuePair<string, int> f in families) fam.Append(".f").Append(f.Value).Append("{font-family:").Append(Family(f.Key)).Append(";line-height:calc(var(--l,1)*var(--r").Append(f.Value).Append(",1.2))}\n");
            bool chart = Charts > 0;
            return "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><style>" + Faces + fam + css + @"
*{box-sizing:border-box}html,body{margin:0;background:" + (Hex(bg) ? "#" + bg : "#fff") + @"}
body{-webkit-print-color-adjust:exact;print-color-adjust:exact}
p,.q{margin:0;white-space:pre-wrap;overflow-wrap:break-word;orphans:2;widows:2;position:relative}.q{display:block}
p.x,p.x *{line-height:inherit!important}
section{position:relative}
table{border-collapse:collapse;table-layout:fixed}td{vertical-align:top;padding:0}thead{display:table-header-group}
.n{display:inline-block;text-indent:0;white-space:nowrap}.t{display:inline-block;min-width:3px;text-indent:0}.d{display:inline-block;position:relative;text-indent:0;vertical-align:baseline}.tx{position:absolute;inset:0;display:flex;flex-direction:column;overflow:hidden}
.pn,.pc{font-weight:inherit}.e{display:block}
ins{color:#0a6b2d;text-decoration:underline}del{color:#b3261e;text-decoration:line-through}mark{background:#fff0b8;color:inherit}.cm{color:#8a5a00;font-weight:700}
.notes{margin-top:18px;border-top:1px solid #999;padding-top:6px;font:9pt/1.35 Calibri,Carlito,sans-serif}.cmt{border-color:#c79a2d}
#heads{position:absolute;visibility:hidden}
@media screen{body{width:" + N(column + margin[1] + margin[3]) + @"px}}
</style>" + (chart ? ChartPart() : "") + "</head><body>" + heads + text + "<script>" + Script(families.Count) + "</script></body></html>";
        }

        static string Script(int fonts)
        {
            return @"
const ready=(async()=>{ await document.fonts.ready; for(const f of document.fonts) try{ await f.load(); }catch(e){}
 const probe=document.createElement('div'); probe.style.cssText='position:absolute;visibility:hidden;white-space:nowrap'; document.body.append(probe);
 for(let i=1;i<=" + fonts + @";i++){ probe.innerHTML='<span class=f'+i+' style=""font-size:200px;line-height:normal;display:block"">Hxg</span>'; const r=probe.firstChild.offsetHeight/200; document.documentElement.style.setProperty('--r'+i,r.toFixed(4)); }
 probe.remove(); tabs(document); })();
function tabs(root){ for(const p of root.querySelectorAll('p[data-t],.q[data-t]')){ const l=[...p.querySelectorAll('.t')]; if(!l.length) continue; const pr=p.getBoundingClientRect(), base=pr.left, stops=(p.dataset.t||'').split('|').filter(Boolean).map(s=>{ const q=s.split(' '); return {x:+q[0],v:q[1],l:q[2]}; }).concat(+p.dataset.h?[{x:+p.dataset.h,v:'left',l:'none'}]:[]).sort((a,b)=>a.x-b.x), rg=document.createRange();
  l.forEach((t,i)=>{ const x=t.getBoundingClientRect().left-base; let s=stops.find(q=>q.x>x+1); if(!s) s={x:(Math.floor((x+1)/48)+1)*48,v:'left',l:'none'}; if(s.x>p.clientWidth+1) p.style.whiteSpace='pre'; let w=s.x-x; if(s.v!=='left'){ rg.setStartAfter(t); if(l[i+1]) rg.setEndBefore(l[i+1]); else rg.setEndAfter(p.lastChild); const f=rg.getBoundingClientRect().width; w-=/right|end/.test(s.v)?f:s.v==='center'?f/2:0; } t.style.width=Math.max(3,w)+'px'; if(s.l==='dot') t.style.borderBottom='1px dotted currentColor'; else if(s.l==='hyphen') t.style.borderBottom='1px dashed currentColor'; else if(/underscore|heavy/.test(s.l)) t.style.borderBottom='1px solid currentColor'; }); } }
function room(){ const h=document.getElementById('heads'), d=h.dataset, m=d.m.split(' ').map(Number); h.hidden=false; h.style.width=(d.w-m[1]-m[3])+'px'; let a=m[0], b=m[2]; for(const e of h.children){ const k=e.offsetHeight; if(e.dataset.k.startsWith('header')) a=Math.max(a,+d.top+k+4); else b=Math.max(b,+d.low+k+4); } h.hidden=true; if(a>m[0]||b>m[2]){ const s=document.createElement('style'); s.textContent=[...document.styleSheets].flatMap(x=>[...x.cssRules]).filter(r=>r.type===6).map(r=>r.cssText.replace(/margin:[^;}]*/,'margin:'+Math.max(a,m[0])+'px 0px '+Math.max(b,m[2])+'px 0px')).join('\n'); document.head.append(s); } return h.children.length; }
function heads(n){ const h=document.getElementById('heads'), d=h.dataset, m=d.m.split(' ').map(Number), g=k=>h.querySelector('[data-k=""'+k+'""]'), out=document.createElement('div'); for(let i=1;i<=n;i++){ const s=document.createElement('div'); s.style.cssText='position:relative;overflow:hidden;break-after:page;width:'+d.w+'px;height:'+(d.h-.5)+'px'; for(const k of ['header','footer']){ const e=+d.first&&i===1?g(k+'first'):(i%2===0&&g(k+'even'))||g(k+'default'); if(!e) continue; const c=e.cloneNode(true); c.style.cssText='position:absolute;left:'+m[3]+'px;width:'+(d.w-m[1]-m[3])+'px;'+(k==='header'?'top:'+d.top:'bottom:'+d.low)+'px'; for(const x of c.querySelectorAll('.pn')) x.textContent=i; for(const x of c.querySelectorAll('.pc')) x.textContent=n; s.append(c); } out.append(s); }
 const st=document.createElement('style'); st.textContent='@page{size:'+d.w+'px '+d.h+'px;margin:0}html,body{background:none!important}'; for(const s of [...document.styleSheets]) for(let i=s.cssRules.length-1;i>=0;i--) if(s.cssRules[i].type===6) s.deleteRule(i); document.head.append(st); document.body.replaceChildren(out); tabs(out); return n; }";
        }

        public static string Make(Stream s, string folder)
        {
            using (OfficeParts p = new OfficeParts(s, folder)) return new WordView { Parts = p }.Build();
        }
    }
}
