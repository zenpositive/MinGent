using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed class DeckView : OfficeView
    {
        string part, slidePart, layoutPart, masterPart;
        XmlElement slide, layout, master;
        Dictionary<string, string> map = new Dictionary<string, string>();
        int number;
        double unit = 1;

        protected override string Scheme(string name)
        {
            string m;
            if (map.TryGetValue(name, out m)) name = m;
            else if (name == "tx1") name = "dk1"; else if (name == "bg1") name = "lt1"; else if (name == "tx2") name = "dk2"; else if (name == "bg2") name = "lt2";
            return base.Scheme(name);
        }

        double E(string s, double none) { return s == null ? none : Num(s, 0) / 9525 * unit; }

        static XmlElement Ph(XmlElement sp)
        {
            foreach (XmlElement c in All(sp)) if (c.LocalName.StartsWith("nv", StringComparison.Ordinal)) { XmlElement p = C(C(c, "nvPr"), "ph"); if (p != null) return p; }
            return null;
        }

        static string Kind(string t) { return t == "ctrTitle" ? "title" : t == "subTitle" || t == null || t == "obj" ? "body" : t; }

        static XmlElement Find(XmlElement root, XmlElement ph, bool byNumber)
        {
            if (root == null || ph == null) return null;
            string type = A(ph, "type"), idx = A(ph, "idx") ?? "0";
            XmlElement near = null;
            foreach (XmlElement s in All(C(C(root, "cSld"), "spTree")))
            {
                XmlElement p = Ph(s);
                if (p == null) continue;
                if (byNumber && idx != "0" && (A(p, "idx") ?? "0") == idx) return s;
                if (Kind(A(p, "type")) == Kind(type) && (near == null || (A(p, "type") ?? "") == (type ?? ""))) near = s;
            }
            return near;
        }

        static double[] Box(XmlElement x)
        {
            XmlElement off = C(x, "off"), ext = C(x, "ext");
            return off == null || ext == null ? null : new[] { Num(A(off, "x"), 0), Num(A(off, "y"), 0), Num(A(ext, "cx"), 0), Num(A(ext, "cy"), 0), Num(A(x, "rot"), 0) / 60000, A(x, "flipH") == "1" ? 1 : 0, A(x, "flipV") == "1" ? 1 : 0 };
        }

        sealed class Level
        {
            public readonly Dictionary<string, string> S = new Dictionary<string, string>();
            public XmlElement Bullet, Color, Line, Before, After, Mark;
        }

        void Take(Level l, XmlElement pr)
        {
            if (pr == null) return;
            foreach (string k in new[] { "marL", "marR", "indent", "algn", "rtl" }) if (A(pr, k) != null) l.S[k] = A(pr, k);
            foreach (XmlElement c in All(pr))
            {
                if (c.LocalName == "lnSpc") l.Line = c;
                else if (c.LocalName == "spcBef") l.Before = c;
                else if (c.LocalName == "spcAft") l.After = c;
                else if (c.LocalName == "buNone" || c.LocalName == "buChar" || c.LocalName == "buAutoNum" || c.LocalName == "buBlip") l.Bullet = c;
                else if (c.LocalName == "buClr") l.Mark = c;
                else if (c.LocalName == "buFont") l.S["bufont"] = A(c, "typeface");
                else if (c.LocalName == "buSzPct") l.S["busz"] = A(c, "val");
                else if (c.LocalName == "defRPr") Text(l, c);
            }
        }

        static void Text(Level l, XmlElement r)
        {
            if (r == null) return;
            foreach (string k in new[] { "sz", "b", "i", "u", "strike", "cap", "spc", "baseline" }) if (A(r, k) != null) l.S[k] = A(r, k);
            foreach (string k in new[] { "solidFill", "gradFill", "noFill" }) if (C(r, k) != null) l.Color = r;
            string f = A(C(r, "latin"), "typeface");
            if (f != null) l.S["font"] = f;
            XmlElement h = C(r, "highlight");
            if (h != null) l.S["hl"] = h.InnerXml;
        }

        static Level Copy(Level a)
        {
            Level b = new Level { Bullet = a.Bullet, Color = a.Color, Line = a.Line, Before = a.Before, After = a.After, Mark = a.Mark };
            foreach (KeyValuePair<string, string> k in a.S) b.S[k.Key] = k.Value;
            return b;
        }

        string RunCss(Level l, double scale, string link)
        {
            StringBuilder s = new StringBuilder();
            string font = l.S.ContainsKey("font") ? l.S["font"] : "+mn-lt", v;
            s.Append("font-family:").Append(Family(font)).Append(';');
            s.Append("font-size:").Append(N(Num(l.S.ContainsKey("sz") ? l.S["sz"] : "1800", 1800) / 100 * 4 / 3 * scale)).Append("px;");
            string bare = font.StartsWith("+mj", StringComparison.Ordinal) ? Major : font.StartsWith("+mn", StringComparison.Ordinal) ? Minor : font;
            s.Append(l.S.TryGetValue("b", out v) && v != "0" && v != "false" ? "font-weight:700;" : Weight(bare));
            if (l.S.TryGetValue("i", out v) && v != "0" && v != "false") s.Append("font-style:italic;");
            string deco = (l.S.TryGetValue("u", out v) && v != "none" || link != null ? "underline " : "") + (l.S.TryGetValue("strike", out v) && v != "noStrike" ? "line-through" : "");
            if (deco.Length > 0) s.Append("text-decoration:").Append(deco.Trim()).Append(';');
            if (l.S.TryGetValue("cap", out v) && v != "none") s.Append(v == "all" ? "text-transform:uppercase;" : "font-variant-caps:small-caps;");
            if (l.S.TryGetValue("spc", out v)) s.Append("letter-spacing:").Append(N(Num(v, 0) / 100 * 4 / 3)).Append("px;");
            if (l.S.TryGetValue("baseline", out v) && Num(v, 0) != 0) s.Append(Num(v, 0) > 0 ? "vertical-align:super;font-size:.65em;" : "vertical-align:sub;font-size:.65em;");
            string c = l.Color == null ? "#" + (Scheme("tx1") ?? "000000") : C(l.Color, "noFill") != null ? "transparent" : Fill(l.Color, part, null);
            if (link != null && l.Color == null) c = "#" + (Scheme("hlink") ?? "0563C1");
            if (c != null && c.IndexOf("gradient", StringComparison.Ordinal) > 0) s.Append("background:").Append(c).Append(";-webkit-background-clip:text;color:transparent;"); else s.Append("color:").Append(c ?? "#000").Append(';');
            return s.ToString();
        }

        string Texts(XmlElement body, XmlElement ph, XmlElement inLayout, XmlElement inMaster, XmlElement style, Level cell, double w, double h, out bool any)
        {
            any = false;
            XmlElement bp = C(body, "bodyPr");
            List<XmlElement> bodies = new List<XmlElement> { bp, C(C(inLayout, "txBody"), "bodyPr"), C(C(inMaster, "txBody"), "bodyPr") };
            Func<string, string> at = delegate(string k) { foreach (XmlElement b in bodies) if (A(b, k) != null) return A(b, k); return null; };
            double l = E(at("lIns"), 9.6), t = E(at("tIns"), 4.8), r = E(at("rIns"), 9.6), b0 = E(at("bIns"), 4.8), scale = 1, less = 0;
            string anchor = at("anchor") ?? "t", wrap = at("wrap"), turn = at("vert");
            foreach (XmlElement b in bodies) { XmlElement f = C(b, "normAutofit"); if (f != null) { scale = Num(A(f, "fontScale"), 100000) / 100000; less = Num(A(f, "lnSpcReduction"), 0) / 100000; break; } if (b != null && (C(b, "noAutofit") != null || C(b, "spAutoFit") != null)) break; }
            string kind = ph == null ? null : Kind(A(ph, "type"));
            XmlElement styles = ph == null ? null : C(C(master, "txStyles"), kind == "title" ? "titleStyle" : kind == "body" ? "bodyStyle" : "otherStyle"), preset = C(Parts.Xml("ppt/presentation.xml"), "defaultTextStyle");
            StringBuilder o = new StringBuilder();
            int cols = (int)Num(at("numCol"), 1);
            o.Append("<div class=\"b\" style=\"padding:").Append(N(t)).Append("px ").Append(N(r)).Append("px ").Append(N(b0)).Append("px ").Append(N(l)).Append("px;justify-content:").Append(anchor == "ctr" ? "center" : anchor == "b" ? "flex-end" : "flex-start").Append(';').Append(at("anchorCtr") == "1" ? "align-items:center;" : "").Append(turn == "vert" ? "writing-mode:vertical-rl;" : turn == "vert270" ? "writing-mode:vertical-rl;transform:rotate(180deg);" : "").Append("\"><div class=\"i").Append(wrap == "none" ? " nw" : "").Append("\" style=\"").Append(cols > 1 ? "column-count:" + cols + ";column-gap:" + N(E(at("spcCol"), 0)) + "px;height:100%;column-fill:auto;" : "").Append("\">");
            int[] count = new int[9];
            bool first = true;
            foreach (XmlElement p in All(body))
            {
                if (p.LocalName != "p") continue;
                XmlElement pp = C(p, "pPr");
                int lv = (int)Math.Max(0, Math.Min(8, Num(A(pp, "lvl"), 0)));
                string name = "lvl" + (lv + 1) + "pPr";
                Level v = cell == null ? new Level() : Copy(cell);
                Take(v, C(preset, name));
                if (cell != null) { foreach (KeyValuePair<string, string> k in cell.S) v.S[k.Key] = k.Value; if (cell.Color != null) v.Color = cell.Color; }
                Take(v, C(styles, name));
                if (ph == null && cell == null) { Take(v, C(C(master, "txStyles", "otherStyle"), name)); XmlElement fr = C(style, "fontRef"); if (fr != null) { string c0 = Paint(fr, null); if (c0 != null) v.Color = Wrap(fr); if (A(fr, "idx") == "major") v.S["font"] = "+mj-lt"; } }
                foreach (XmlElement s in new[] { inMaster, inLayout }) if (s != null) Take(v, C(C(C(s, "txBody"), "lstStyle"), name));
                Take(v, C(C(body, "lstStyle"), name));
                Take(v, pp);
                StringBuilder runs = new StringBuilder();
                double big = 0;
                foreach (XmlElement q in All(p))
                {
                    if (q.LocalName == "br") { runs.Append("<br>"); continue; }
                    if (q.LocalName != "r" && q.LocalName != "fld") continue;
                    Level z = Copy(v);
                    XmlElement rp = C(q, "rPr");
                    Text(z, rp);
                    string id = Id(C(rp, "hlinkClick"), "id"), text = C(q, "t") == null ? "" : C(q, "t").InnerText;
                    if (q.LocalName == "fld" && (A(q, "type") ?? "").StartsWith("slidenum", StringComparison.Ordinal)) text = number.ToString(CultureInfo.InvariantCulture);
                    big = Math.Max(big, Num(z.S.ContainsKey("sz") ? z.S["sz"] : "1800", 1800));
                    if (text.Length > 0) any = true;
                    runs.Append("<span style=\"").Append(RunCss(z, scale, string.IsNullOrEmpty(id) ? null : id).Replace('"', '\'')).Append("\">").Append(Esc(text)).Append("</span>");
                }
                Level endv = Copy(v);
                if (runs.Length == 0) { Text(endv, C(p, "endParaRPr")); big = Num(endv.S.ContainsKey("sz") ? endv.S["sz"] : "1800", 1800); }
                double px = big / 100 * 4 / 3 * scale, mar = E(v.S.ContainsKey("marL") ? v.S["marL"] : null, 0), ind = E(v.S.ContainsKey("indent") ? v.S["indent"] : null, 0);
                Func<XmlElement, double, double> gap = delegate(XmlElement g, double none) { if (g == null) return none; XmlElement pc = C(g, "spcPct"), pt = C(g, "spcPts"); return pc != null ? Num(A(pc, "val"), 0) / 100000 * px * 1.2 : pt != null ? Num(A(pt, "val"), 0) / 100 * 4 / 3 * scale : none; };
                StringBuilder css = new StringBuilder();
                string al = v.S.ContainsKey("algn") ? v.S["algn"] : "l";
                css.Append("text-align:").Append(al == "ctr" ? "center" : al == "r" ? "right" : al == "just" || al == "dist" ? "justify" : "left").Append(';');
                double before = first ? 0 : gap(v.Before, 0), after = gap(v.After, 0);
                if (before > 0) css.Append("padding-top:").Append(N(before)).Append("px;");
                if (after > 0) css.Append("padding-bottom:").Append(N(after)).Append("px;");
                XmlElement lp = C(v.Line, "spcPct"), ls = C(v.Line, "spcPts");
                css.Append("font-size:").Append(N(px)).Append("px;font-family:").Append(Family(v.S.ContainsKey("font") ? v.S["font"] : "+mn-lt").Replace('"', '\'')).Append(';');
                double share = (lp == null ? 1 : Num(A(lp, "val"), 100000) / 100000) - less, fix = ls == null ? 0 : Num(A(ls, "val"), 0) / 100 * 4 / 3;
                css.Append("line-height:").Append(N(ls != null ? fix : share * 1.2 * px)).Append("px;--u:").Append(N(ls != null ? fix - .2 * px : TextLines.Rise(share, px))).Append(';');
                string mark = null;
                if (v.Bullet != null && runs.Length > 0)
                {
                    if (v.Bullet.LocalName == "buChar") mark = Mark(A(v.Bullet, "char") ?? "\u2022", v.S.ContainsKey("bufont") ? v.S["bufont"] : null);
                    else if (v.Bullet.LocalName == "buAutoNum") { count[lv] = count[lv] == 0 ? (int)Num(A(v.Bullet, "startAt"), 1) : count[lv] + 1; mark = Auto(count[lv], A(v.Bullet, "type") ?? "arabicPeriod"); }
                }
                if (mark == null || v.Bullet.LocalName != "buAutoNum") count[lv] = 0;
                for (int i = lv + 1; i < 9; i++) count[i] = 0;
                css.Append("margin-left:").Append(N(mar)).Append("px;text-indent:").Append(N(ind)).Append("px;");
                string dot = mark == null ? "" : "<span class=\"m\" style=\"min-width:" + N(Math.Max(0, -ind)) + "px;" + RunCss(First(p, v), scale * (v.S.ContainsKey("busz") ? Num(v.S["busz"], 100000) / 100000 : 1), null).Replace('"', '\'') + (v.Mark != null ? "color:" + Paint(v.Mark, null) + ";" : "") + "\">" + Esc(mark) + "</span>";
                o.Append("<p style=\"").Append(css).Append("\">").Append(dot).Append(runs.Length == 0 ? "&#8203;" : runs.ToString()).Append("</p>");
                first = false;
            }
            return o.Append("</div></div>").ToString();
        }

        Level First(XmlElement p, Level v) { Level z = Copy(v); foreach (XmlElement q in All(p)) if (q.LocalName == "r") { Text(z, C(q, "rPr")); break; } z.S.Remove("u"); return z; }

        static XmlElement Wrap(XmlElement holder)
        {
            XmlElement r = holder.OwnerDocument.CreateElement("rPr"), f = holder.OwnerDocument.CreateElement("solidFill");
            foreach (XmlElement c in All(holder)) f.AppendChild(c.CloneNode(true));
            r.AppendChild(f);
            return r;
        }

        static string Mark(string s, string font)
        {
            int kind = (font ?? "").IndexOf("Symbol", StringComparison.Ordinal) >= 0 ? 1 : (font ?? "").IndexOf("ingdings", StringComparison.Ordinal) >= 0 ? 2 : 0;
            if (kind == 0) return s;
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) sb.Append(PdfText.Pua(c & 0xFF, kind) ?? "\u2022");
            return sb.ToString();
        }

        static string Auto(int n, string type)
        {
            string s = type.StartsWith("alpha", StringComparison.Ordinal) ? ((char)((type.IndexOf("Uc", StringComparison.Ordinal) > 0 ? 'A' : 'a') + (n - 1) % 26)).ToString() : type.StartsWith("roman", StringComparison.Ordinal) ? Roman(n, type.IndexOf("Uc", StringComparison.Ordinal) > 0) : n.ToString(CultureInfo.InvariantCulture);
            return type.EndsWith("ParenBoth", StringComparison.Ordinal) ? "(" + s + ")" : type.EndsWith("ParenR", StringComparison.Ordinal) ? s + ")" : type.EndsWith("Plain", StringComparison.Ordinal) ? s : s + ".";
        }

        static string Roman(int n, bool up)
        {
            int[] v = { 10, 9, 5, 4, 1 };
            string[] r = { "x", "ix", "v", "iv", "i" };
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < 5; i++) while (n >= v[i]) { sb.Append(r[i]); n -= v[i]; }
            return up ? sb.ToString().ToUpperInvariant() : sb.ToString();
        }

        static readonly Dictionary<string, string> Forms = new Dictionary<string, string>
        {
            { "triangle", "M50 0L100 100L0 100Z" }, { "rtTriangle", "M0 0L100 100L0 100Z" }, { "diamond", "M50 0L100 50L50 100L0 50Z" }, { "flowChartDecision", "M50 0L100 50L50 100L0 50Z" }, { "parallelogram", "M25 0L100 0L75 100L0 100Z" }, { "trapezoid", "M25 0L75 0L100 100L0 100Z" }, { "hexagon", "M25 0L75 0L100 50L75 100L25 100L0 50Z" }, { "pentagon", "M50 0L100 38L81 100L19 100L0 38Z" },
            { "octagon", "M29 0L71 0L100 29L100 71L71 100L29 100L0 71L0 29Z" }, { "homePlate", "M0 0L75 0L100 50L75 100L0 100Z" }, { "chevron", "M0 0L75 0L100 50L75 100L0 100L25 50Z" }, { "rightArrow", "M0 25L60 25L60 0L100 50L60 100L60 75L0 75Z" }, { "leftArrow", "M100 25L40 25L40 0L0 50L40 100L40 75L100 75Z" }, { "upArrow", "M25 100L25 40L0 40L50 0L100 40L75 40L75 100Z" }, { "downArrow", "M25 0L25 60L0 60L50 100L100 60L75 60L75 0Z" }, { "leftRightArrow", "M0 50L25 0L25 25L75 25L75 0L100 50L75 100L75 75L25 75L25 100Z" },
            { "star5", "M50 0L62 38L100 38L69 61L81 100L50 76L19 100L31 61L0 38L38 38Z" }, { "plus", "M33 0L67 0L67 33L100 33L100 67L67 67L67 100L33 100L33 67L0 67L0 33L33 33Z" }, { "corner", "M0 0L50 0L50 50L100 50L100 100L0 100Z" }, { "snip1Rect", "M0 0L83 0L100 17L100 100L0 100Z" }, { "wedgeRectCallout", "M0 0L100 0L100 100L42 100L21 112L17 100L0 100Z" }, { "line", "M0 0L100 100" }, { "straightConnector1", "M0 0L100 100" }, { "bentConnector3", "M0 0L50 0L50 100L100 100" }, { "curvedConnector3", "M0 0C50 0 50 100 100 100" }, { "bentConnector2", "M0 0L100 0L100 100" }
        };

        static readonly Dictionary<string, double[]> Insets = new Dictionary<string, double[]> { { "ellipse", new[] { .146, .146, .146, .146 } }, { "diamond", new[] { .25, .25, .25, .25 } }, { "flowChartDecision", new[] { .25, .25, .25, .25 } }, { "triangle", new[] { .5, .25, 0, .25 } }, { "rtTriangle", new[] { .58, .42, .08, .08 } }, { "hexagon", new[] { .12, .14, .12, .14 } }, { "parallelogram", new[] { .1, .14, .1, .14 } }, { "chevron", new[] { 0, .25, 0, .25 } }, { "homePlate", new[] { 0, .12, 0, 0 } }, { "rightArrow", new[] { .25, .2, .25, 0 } }, { "leftArrow", new[] { .25, 0, .25, .2 } }, { "octagon", new[] { .1, .1, .1, .1 } } };

        static string Path2(XmlElement cust, double w, double h, out double pw, out double ph)
        {
            pw = w;
            ph = h;
            StringBuilder d = new StringBuilder();
            foreach (XmlElement p in All(C(cust, "pathLst")))
            {
                pw = Num(A(p, "w"), 0); ph = Num(A(p, "h"), 0);
                if (pw <= 0) pw = Math.Max(1, w * 9525);
                if (ph <= 0) ph = Math.Max(1, h * 9525);
                double x = 0, y = 0;
                foreach (XmlElement c in All(p))
                {
                    List<string> pts = new List<string>();
                    foreach (XmlElement q in All(c)) if (q.LocalName == "pt") { x = Num(A(q, "x"), 0); y = Num(A(q, "y"), 0); pts.Add(N(x) + " " + N(y)); }
                    switch (c.LocalName)
                    {
                        case "moveTo": d.Append('M').Append(string.Join(" ", pts.ToArray())); break;
                        case "lnTo": d.Append('L').Append(string.Join(" ", pts.ToArray())); break;
                        case "cubicBezTo": d.Append('C').Append(string.Join(" ", pts.ToArray())); break;
                        case "quadBezTo": d.Append('Q').Append(string.Join(" ", pts.ToArray())); break;
                        case "close": d.Append('Z'); break;
                        case "arcTo":
                            {
                                double rx = Num(A(c, "wR"), 0), ry = Num(A(c, "hR"), 0), st = Num(A(c, "stAng"), 0) / 60000 * Math.PI / 180, sw = Num(A(c, "swAng"), 0) / 60000 * Math.PI / 180, cx = x - rx * Math.Cos(st), cy = y - ry * Math.Sin(st);
                                x = cx + rx * Math.Cos(st + sw); y = cy + ry * Math.Sin(st + sw);
                                d.Append('A').Append(N(rx)).Append(' ').Append(N(ry)).Append(" 0 ").Append(Math.Abs(sw) > Math.PI ? 1 : 0).Append(' ').Append(sw > 0 ? 1 : 0).Append(' ').Append(N(x)).Append(' ').Append(N(y));
                                break;
                            }
                    }
                }
            }
            return d.ToString();
        }

        string Line(XmlElement ln, XmlElement style, out double wide, out string dash)
        {
            wide = 0;
            dash = null;
            if (ln != null && C(ln, "noFill") != null) return null;
            XmlElement lr = C(style, "lnRef");
            string c = ln == null ? null : Fill(ln, part, null), from = lr != null && A(lr, "idx") != "0" ? Paint(lr, null) : null;
            c = c ?? from;
            if (c == null) return null;
            wide = E(A(ln, "w"), from != null ? .9 : 1);
            dash = A(C(ln, "prstDash"), "val");
            return c;
        }

        string Shape(XmlElement sp, bool inherited)
        {
            XmlElement ph = Ph(sp), pr = C(sp, "spPr"), style = C(sp, "style");
            if (inherited && ph != null) return "";
            XmlElement il = ph == null ? null : Find(layout, ph, true), im = ph == null ? null : Find(master, il == null ? ph : Ph(il) ?? ph, false);
            string type = ph == null ? null : A(ph, "type");
            double[] b = Box(C(pr, "xfrm")) ?? Box(C(C(il, "spPr"), "xfrm")) ?? Box(C(C(im, "spPr"), "xfrm"));
            if (b == null) return "";
            double w = b[2] / 9525, h = b[3] / 9525;
            XmlElement fillIn = pr, geo = C(pr, "prstGeom") ?? C(C(il, "spPr"), "prstGeom"), cust = C(pr, "custGeom") ?? (geo == null ? C(C(il, "spPr"), "custGeom") : null);
            string fill = C(pr, "noFill") != null ? null : Fill(pr, part, null);
            if (fill == null && C(pr, "noFill") == null) { foreach (XmlElement q in new[] { il, im }) if (q != null && fill == null) { if (C(C(q, "spPr"), "noFill") != null) break; string was = part; part = q == il ? layoutPart : masterPart; fill = Fill(C(q, "spPr"), part, null); part = was; } if (fill == null && style != null) { XmlElement fr = C(style, "fillRef"); if (fr != null && A(fr, "idx") != "0") { fill = Paint(fr, null); if (fill != null && fill[0] == '#') fill = Styled("fillStyleLst", A(fr, "idx"), fill); } } }
            double lw;
            string dash, line = Line(C(pr, "ln") ?? C(C(il, "spPr"), "ln"), style, out lw, out dash), g = geo == null ? "rect" : A(geo, "prst"), form;
            StringBuilder o = new StringBuilder("<div class=\"s\" style=\"" + Place(b) + Shade(C(pr, "effectLst")));
            string inner = "";
            bool box = cust == null && !Forms.TryGetValue(g, out form);
            if (box)
            {
                double adj = .16667;
                foreach (XmlElement q in All(C(geo, "avLst"))) { double v = Num((A(q, "fmla") ?? "").Replace("val ", ""), -1); if (v >= 0) { adj = v / 100000; break; } }
                string round = g == "ellipse" || g == "flowChartConnector" ? "50%" : g == "roundRect" || g == "flowChartAlternateProcess" ? N(Math.Min(w, h) * Math.Min(.5, adj)) + "px" : g == "round2SameRect" ? N(Math.Min(w, h) * adj) + "px " + N(Math.Min(w, h) * adj) + "px 0 0" : g == "flowChartTerminator" ? N(Math.Min(w, h) / 2) + "px" : null;
                o.Append(fill == null ? "" : "background:" + fill + ";").Append(line == null ? "" : "outline:" + N(Math.Max(.5, lw)) + "px " + (dash == null || dash == "solid" ? "solid" : dash.IndexOf("ot", StringComparison.Ordinal) > 0 ? "dotted" : "dashed") + " " + line + ";outline-offset:" + N(-lw / 2) + "px;").Append(round == null ? "" : "border-radius:" + round + ";");
            }
            else
            {
                double pw = 100, ph2 = 100;
                string d = cust != null ? Path2(cust, w, h, out pw, out ph2) : Forms[g], thin = w < .01 || h < .01 ? "min-width:1px;min-height:1px" : "";
                if (thin.Length > 0 && cust == null) d = w < .01 ? "M0 0L0 100" : "M0 0L100 0";
                string f = fill == null || g == "line" || g.EndsWith("Connector1", StringComparison.Ordinal) || g.IndexOf("onnector", StringComparison.Ordinal) > 0 ? "none" : fill, def = "";
                if (f.IndexOf("gradient", StringComparison.Ordinal) >= 0) { Match c1 = Regex.Match(f, @"(#[0-9A-F]{6}|rgb\([^)]*\))[^,]*, (#[0-9A-F]{6}|rgb\([^)]*\))"), an = Regex.Match(f, @"\(([\d.]+)deg"); double a = (Num(an.Groups[1].Value, 180) - 90) * Math.PI / 180; string id = "g" + ++ids; def = "<defs><linearGradient id=\"" + id + "\" x1=\"" + N(.5 - Math.Cos(a) / 2) + "\" y1=\"" + N(.5 - Math.Sin(a) / 2) + "\" x2=\"" + N(.5 + Math.Cos(a) / 2) + "\" y2=\"" + N(.5 + Math.Sin(a) / 2) + "\"><stop offset=\"0\" stop-color=\"" + c1.Groups[1].Value + "\"/><stop offset=\"1\" stop-color=\"" + c1.Groups[2].Value + "\"/></linearGradient></defs>"; f = "url(#" + id + ")"; }
                if (f.StartsWith("url(p", StringComparison.Ordinal)) f = "#ccc";
                string ends = "";
                XmlElement ln = C(pr, "ln");
                foreach (string e in new[] { "headEnd", "tailEnd" }) { string k = A(C(ln, e), "type"); if (k != null && k != "none") { string id = "a" + ++ids; def += "<defs><marker id=\"" + id + "\" viewBox=\"0 0 10 10\" refX=\"8\" refY=\"5\" markerWidth=\"5\" markerHeight=\"5\" orient=\"auto-start-reverse\"><path d=\"M0 0L10 5L0 10Z\" fill=\"" + line + "\"/></marker></defs>"; ends += " marker-" + (e == "headEnd" ? "start" : "end") + "=\"url(#" + id + ")\""; } }
                inner = "<svg width=\"100%\" height=\"100%\" style=\"" + thin + "\" viewBox=\"0 0 " + N(pw) + " " + N(ph2) + "\" preserveAspectRatio=\"none\">" + def + "<path d=\"" + d + "\" fill=\"" + f + "\" fill-rule=\"evenodd\"" + (line == null ? "" : " stroke=\"" + line + "\" stroke-width=\"" + N(Math.Max(.5, lw)) + "\" vector-effect=\"non-scaling-stroke\"" + (dash == null || dash == "solid" ? "" : " stroke-dasharray=\"" + N(lw * (dash.IndexOf("ot", StringComparison.Ordinal) > 0 ? 1 : 4)) + " " + N(lw * 3) + "\"")) + ends + "/></svg>";
            }
            o.Append("\">").Append(inner);
            XmlElement body = C(sp, "txBody");
            if (body != null && !(inherited && ph != null))
            {
                bool any;
                string t = Texts(body, ph, il, im, style, null, w, h, out any);
                double[] inset;
                if (any && Insets.TryGetValue(g ?? "", out inset)) t = "<div style=\"position:absolute;left:" + N(inset[3] * 100) + "%;top:" + N(inset[0] * 100) + "%;right:" + N(inset[1] * 100) + "%;bottom:" + N(inset[2] * 100) + "%\">" + t + "</div>";
                if (any) o.Append(b[6] > 0 ? "<div style=\"position:absolute;inset:0;transform:scaleY(-1)\">" + t + "</div>" : t);
            }
            return o.Append("</div>").ToString();
        }

        int ids;

        static string Place(double[] b)
        {
            string t = (b[4] != 0 ? "rotate(" + N(b[4]) + "deg) " : "") + (b[5] > 0 ? "scaleX(-1) " : "") + (b[6] > 0 ? "scaleY(-1)" : "");
            return "left:" + N(b[0] / 9525) + "px;top:" + N(b[1] / 9525) + "px;width:" + N(b[2] / 9525) + "px;height:" + N(b[3] / 9525) + "px;" + (t.Length > 0 ? "transform:" + t.Trim() + ";" : "");
        }

        string Shade(XmlElement fx)
        {
            XmlElement s = C(fx, "outerShdw");
            if (s == null) return "";
            double d = Num(A(s, "dist"), 0) / 9525, a = Num(A(s, "dir"), 0) / 60000 * Math.PI / 180;
            return "box-shadow:" + N(d * Math.Cos(a)) + "px " + N(d * Math.Sin(a)) + "px " + N(Num(A(s, "blurRad"), 0) / 9525) + "px " + (Paint(s, null) ?? "rgb(0 0 0 / .3)") + ";";
        }

        string Pic(XmlElement pic)
        {
            XmlElement pr = C(pic, "spPr"), fill = C(pic, "blipFill"), crop = C(fill, "srcRect"), ph = Ph(pic);
            double[] b = Box(C(pr, "xfrm")) ?? Box(C(C(Find(layout, ph, true), "spPr"), "xfrm"));
            string src = Parts.Picture(part, Id(C(fill, "blip"), "embed"));
            if (b == null || src == null) return "";
            double w = b[2] / 9525, h = b[3] / 9525, l = Num(A(crop, "l"), 0) / 1e5, t = Num(A(crop, "t"), 0) / 1e5, r = Num(A(crop, "r"), 0) / 1e5, q = Num(A(crop, "b"), 0) / 1e5, W = w / Math.Max(.01, 1 - l - r), H = h / Math.Max(.01, 1 - t - q), lw, adj = .16667;
            string g = A(C(pr, "prstGeom"), "prst"), dash, line = Line(C(pr, "ln"), null, out lw, out dash);
            foreach (XmlElement v in All(C(C(pr, "prstGeom"), "avLst"))) { double k = Num((A(v, "fmla") ?? "").Replace("val ", ""), -1); if (k >= 0) { adj = k / 100000; break; } }
            return "<div class=\"s\" style=\"" + Place(b) + Shade(C(pr, "effectLst")) + "overflow:hidden;" + (g == "ellipse" ? "border-radius:50%;" : g == "roundRect" ? "border-radius:" + N(Math.Min(w, h) * adj) + "px;" : "") + "\"><img src=\"" + src + "\" style=\"position:absolute;left:" + N(-l * W) + "px;top:" + N(-t * H) + "px;width:" + N(W) + "px;height:" + N(H) + "px\">" + (line == null ? "" : "<div style=\"position:absolute;inset:0;border:" + N(lw) + "px solid " + line + "\"></div>") + "</div>";
        }

        string Frame(XmlElement f)
        {
            double[] b = Box(C(f, "xfrm"));
            XmlElement d = C(C(f, "graphic"), "graphicData"), t = C(d, "tbl"), c = C(d, "chart");
            if (b == null) return "";
            string place = "<div class=\"s\" style=\"" + Place(b);
            if (c != null) { string[] l; return Parts.Links(part).TryGetValue(Id(c, "id") ?? "", out l) ? place + "\">" + Chart(l[0], b[2] / 9525, b[3] / 9525, Math.Max(12, 16 * b[3] / 9525 / 360)) + "</div>" : ""; }
            if (t == null) return "";
            StringBuilder o = new StringBuilder(place + "height:auto\"><table><colgroup>");
            XmlElement tp = C(t, "tblPr");
            foreach (XmlElement g in All(C(t, "tblGrid"))) if (g.LocalName == "gridCol") o.Append("<col style=\"width:").Append(N(Num(A(g, "w"), 0) / 9525)).Append("px\">");
            o.Append("</colgroup>");
            string id = C(tp, "tableStyleId") == null ? null : C(tp, "tableStyleId").InnerText;
            XmlElement look = null;
            foreach (XmlElement s in All(Parts.Xml("ppt/tableStyles.xml"))) if (A(s, "styleId") == id) look = s;
            bool preset = look == null && id != null && id != "{2D5ABB26-0587-4C30-8999-92F81FD0307C}" && id != "{5940675A-B579-460E-94D1-54222C63F5DA}", grid = id == "{5940675A-B579-460E-94D1-54222C63F5DA}", fr = A(tp, "firstRow") == "1", band = A(tp, "bandRow") == "1";
            string accent = Scheme("accent1") ?? "4472C4";
            int y = 0;
            foreach (XmlElement r in All(t))
            {
                if (r.LocalName != "tr") continue;
                o.Append("<tr style=\"height:").Append(N(Num(A(r, "h"), 0) / 9525)).Append("px\">");
                foreach (XmlElement q in All(r))
                {
                    if (q.LocalName != "tc" || A(q, "hMerge") == "1" || A(q, "vMerge") == "1") continue;
                    XmlElement cp = C(q, "tcPr");
                    Level v = new Level();
                    List<XmlElement> kinds = new List<XmlElement>();
                    if (look != null) { kinds.Add(C(look, "wholeTbl")); if (band && (y - (fr ? 1 : 0)) >= 0) kinds.Add(C(look, (y - (fr ? 1 : 0)) % 2 == 0 ? "band1H" : "band2H")); if (fr && y == 0) kinds.Add(C(look, "firstRow")); }
                    string back = null;
                    StringBuilder css = new StringBuilder();
                    foreach (XmlElement k in kinds)
                    {
                        XmlElement ts = C(k, "tcTxStyle"), fs = C(C(k, "tcStyle"), "fill");
                        if (ts != null) { if (A(ts, "b") == "on") v.S["b"] = "1"; string cl = Paint(ts, null); if (cl != null) v.Color = Wrap(ts); }
                        if (fs != null) back = Fill(fs, part, null) ?? back;
                    }
                    if (preset) { if (fr && y == 0) { back = "#" + accent; v.S["b"] = "1"; XmlElement wht = t.OwnerDocument.CreateElement("x"), clr = t.OwnerDocument.CreateElement("srgbClr"); clr.SetAttribute("val", "FFFFFF"); wht.AppendChild(clr); v.Color = Wrap(wht); } else back = "#" + Blend(accent, "FFFFFF", band && (y - (fr ? 1 : 0)) % 2 == 0 ? .8 : .9); css.Append("border:1px solid #fff;"); }
                    if (grid) css.Append("border:1px solid #000;");
                    if (C(cp, "noFill") != null) back = null; else back = Fill(cp, part, null) ?? back;
                    string[][] sides = { new[] { "lnT", "top" }, new[] { "lnR", "right" }, new[] { "lnB", "bottom" }, new[] { "lnL", "left" } };
                    foreach (string[] s in sides) { XmlElement ln = C(cp, s[0]); if (ln == null) continue; string cl = C(ln, "noFill") != null ? null : Fill(ln, part, null); css.Append("border-").Append(s[1]).Append(':').Append(cl == null ? "0" : N(Math.Max(.5, Num(A(ln, "w"), 12700) / 9525)) + "px solid " + cl).Append(';'); }
                    if (back != null) css.Append("background:").Append(back).Append(';');
                    css.Append("padding:").Append(N(E(A(cp, "marT"), 4.8))).Append("px ").Append(N(E(A(cp, "marR"), 9.6))).Append("px ").Append(N(E(A(cp, "marB"), 4.8))).Append("px ").Append(N(E(A(cp, "marL"), 9.6))).Append("px;");
                    string an = A(cp, "anchor");
                    css.Append("vertical-align:").Append(an == "ctr" ? "middle" : an == "b" ? "bottom" : "top").Append(';');
                    bool any;
                    string text = C(q, "txBody") == null ? "" : Regex.Replace(Texts(C(q, "txBody"), null, null, null, null, v, 0, 0, out any), "^<div class=\"b\"[^>]*>(.*)</div>$", "$1", RegexOptions.Singleline);
                    int cs = (int)Num(A(q, "gridSpan"), 1), rs = (int)Num(A(q, "rowSpan"), 1);
                    o.Append("<td").Append(cs > 1 ? " colspan=\"" + cs + "\"" : "").Append(rs > 1 ? " rowspan=\"" + rs + "\"" : "").Append(" style=\"").Append(css).Append("\">").Append(text).Append("</td>");
                }
                o.Append("</tr>");
                y++;
            }
            return o.Append("</table></div>").ToString();
        }

        string Tree(XmlElement tree, bool inherited)
        {
            StringBuilder o = new StringBuilder();
            foreach (XmlElement s in All(tree))
            {
                XmlElement about = null;
                foreach (XmlElement c in All(s)) if (c.LocalName.StartsWith("nv", StringComparison.Ordinal)) about = C(c, "cNvPr");
                if (A(about, "hidden") == "1") continue;
                switch (s.LocalName)
                {
                    case "sp": case "cxnSp": o.Append(Shape(s, inherited)); break;
                    case "pic": o.Append(Pic(s)); break;
                    case "graphicFrame": o.Append(Frame(s)); break;
                    case "AlternateContent": { string t = Tree(C(s, "Choice"), inherited); o.Append(t.Length > 0 ? t : Tree(C(s, "Fallback"), inherited)); break; }
                    case "grpSp":
                        {
                            XmlElement x = C(C(s, "grpSpPr"), "xfrm");
                            double[] b = Box(x);
                            string t = Tree(s, inherited);
                            if (b == null || t.Length == 0) { o.Append(t); break; }
                            double cx = Num(A(C(x, "chOff"), "x"), b[0]), cy = Num(A(C(x, "chOff"), "y"), b[1]), cw = Num(A(C(x, "chExt"), "cx"), b[2]), ch = Num(A(C(x, "chExt"), "cy"), b[3]), kx = cw > 0 ? b[2] / cw : 1, ky = ch > 0 ? b[3] / ch : 1;
                            o.Append("<div class=\"s\" style=\"").Append(Place(b)).Append("\"><div style=\"position:absolute;left:0;top:0;transform-origin:0 0;transform:scale(").Append(N(kx)).Append(',').Append(N(ky)).Append(") translate(").Append(N(-cx / 9525)).Append("px,").Append(N(-cy / 9525)).Append("px)\">").Append(t).Append("</div></div>");
                            break;
                        }
                }
            }
            return o.ToString();
        }

        string Ground()
        {
            foreach (KeyValuePair<XmlElement, string> k in new[] { new KeyValuePair<XmlElement, string>(slide, slidePart), new KeyValuePair<XmlElement, string>(layout, layoutPart), new KeyValuePair<XmlElement, string>(master, masterPart) })
            {
                XmlElement bg = C(C(k.Key, "cSld"), "bg");
                if (bg == null) continue;
                XmlElement pr = C(bg, "bgPr"), rf = C(bg, "bgRef");
                string v = pr != null ? Fill(pr, k.Value, null) : rf != null ? Paint(rf, null) : null;
                if (v != null) return v;
            }
            return "#fff";
        }

        string Build()
        {
            const string Deck = "ppt/presentation.xml";
            XmlElement pres = Parts.Xml(Deck), sz = C(pres, "sldSz");
            if (pres == null) throw new InvalidDataException("no presentation part");
            double w = Num(A(sz, "cx"), 12192000) / 9525, h = Num(A(sz, "cy"), 6858000) / 9525;
            foreach (XmlElement f in All(C(pres, "embeddedFontLst")))
            {
                string name = A(C(f, "font"), "typeface");
                if (name == null) continue;
                embedded.Add(name);
                foreach (XmlElement e in All(f))
                {
                    string[] at;
                    if (!Parts.Links(Deck).TryGetValue(Id(e, "id") ?? "", out at)) continue;
                    byte[] ttf = OfficeFonts.Bare(Parts.Bytes(at[0]));
                    if (ttf == null) continue;
                    string file = "f" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".ttf";
                    File.WriteAllBytes(Path.Combine(Parts.Folder, file), ttf);
                    Faces.Append("@font-face{font-family:'").Append(name.Replace("'", "")).Append("';src:url(").Append(file).Append(");font-weight:").Append(e.LocalName.StartsWith("bold", StringComparison.Ordinal) ? "700" : "400").Append(e.LocalName.EndsWith("talic", StringComparison.Ordinal) ? ";font-style:italic" : "").Append("}\n");
                }
            }
            StringBuilder o = new StringBuilder();
            foreach (XmlElement s in All(C(pres, "sldIdLst")))
            {
                string[] l;
                if (!Parts.Links(Deck).TryGetValue(Id(s, "id") ?? "", out l)) continue;
                slidePart = l[0]; slide = Parts.Xml(slidePart);
                if (slide == null) continue;
                number++;
                layoutPart = Parts.Of(slidePart, "slideLayout"); layout = Parts.Xml(layoutPart);
                masterPart = layoutPart == null ? null : Parts.Of(layoutPart, "slideMaster"); master = Parts.Xml(masterPart);
                Theme.Clear();
                if (masterPart != null) ReadTheme(Parts.Of(masterPart, "theme"));
                map.Clear();
                XmlElement cm = C(master, "clrMap"), over = C(C(slide, "clrMapOvr"), "overrideClrMapping") ?? C(C(layout, "clrMapOvr"), "overrideClrMapping");
                if (over != null) cm = over;
                if (cm != null) foreach (XmlAttribute a in cm.Attributes) map[a.LocalName] = a.Value;
                part = slidePart;
                o.Append("<section class=\"slide").Append(A(slide, "show") == "0" ? " off" : "").Append("\" style=\"background:").Append(Ground()).Append("\">");
                if (A(slide, "showMasterSp") != "0")
                {
                    if (A(layout, "showMasterSp") != "0") { part = masterPart; o.Append(Tree(C(C(master, "cSld"), "spTree"), true)); }
                    part = layoutPart;
                    o.Append(Tree(C(C(layout, "cSld"), "spTree"), true));
                }
                part = slidePart;
                o.Append(Tree(C(C(slide, "cSld"), "spTree"), false)).Append("</section>");
                if (number >= 200) break;
            }
            return "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><style>" + Faces + "@page{size:" + N(w) + "px " + N(h) + "px;margin:0}*{box-sizing:border-box}html,body{margin:0;-webkit-print-color-adjust:exact;print-color-adjust:exact}.slide{position:relative;width:" + N(w) + "px;height:" + N(h - .5) + @"px;overflow:hidden;contain:strict;break-after:page}
.s{position:absolute}.s>svg{position:absolute;inset:0;overflow:visible}.b{position:absolute;inset:0;display:flex;flex-direction:column}.i{width:100%}.nw{width:max-content;max-width:none}.nw p{white-space:pre}p{margin:0;white-space:pre-wrap;overflow-wrap:break-word}.m{display:inline-block;text-indent:0}
table{border-collapse:collapse;table-layout:fixed;width:100%}td .i{position:static}</style>" + (Charts > 0 ? ChartPart() : "") + "</head><body>" + o + @"<script>
const ready=(async()=>{ await document.fonts.ready; const seen={}, pen=document.createElement('canvas').getContext('2d');
 const r=s=>{ const k=s.fontWeight+' 200px '+s.fontFamily; if(!(k in seen)){ pen.font=k; const m=pen.measureText('Hxg'); seen[k]=[m.fontBoundingBoxAscent/200,m.fontBoundingBoxDescent/200]; } return seen[k]; };
 for(const p of document.querySelectorAll('p')){ const u=parseFloat(p.style.getPropertyValue('--u')), q=p.querySelector('span:not(.m)'); if(!u) continue; if(q){ const k=getComputedStyle(q); p.style.fontFamily=k.fontFamily; p.style.fontWeight=k.fontWeight; } const s=getComputedStyle(q||p), z=parseFloat(s.fontSize), [a,d]=r(s); p.style.position='relative'; p.style.top=(u-((parseFloat(getComputedStyle(p).lineHeight)-(a+d)*z)/2+a*z)).toFixed(2)+'px'; }
 for(const n of document.querySelectorAll('.nw')){ const b=n.parentElement, a=getComputedStyle(n.firstElementChild||n).textAlign; if(a==='center'||a==='right'){ n.style.marginLeft=(b.clientWidth-parseFloat(getComputedStyle(b).paddingLeft)-parseFloat(getComputedStyle(b).paddingRight)-n.offsetWidth)*(a==='center'?.5:1)+'px'; } } })();
</script></body></html>";
        }

        readonly List<string> embedded = new List<string>();

        public static string Make(Stream s, string folder, out int slides, out List<string> fonts)
        {
            using (OfficeParts p = new OfficeParts(s, folder)) { DeckView v = new DeckView { Parts = p }; string h = v.Build(); slides = v.number; fonts = v.embedded; return h; }
        }
    }
}
