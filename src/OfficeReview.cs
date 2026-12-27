using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    static class OfficeCut
    {
        public static List<XmlElement> Runs(XmlElement p, string ns, int from, int to)
        {
            List<XmlElement> hit = new List<XmlElement>();
            int at = 0;
            foreach (XmlElement t in OfficeXml.Texts(p, ns, "p", "t"))
            {
                int a = at, b = at + t.InnerText.Length;
                at = b;
                XmlElement r = t.ParentNode as XmlElement;
                if (r == null || r.LocalName != "r" || b <= from || a >= to) continue;
                if (a < from) { r = Split(r, t, from - a, ns); XmlElement q = OfficeXml.Child(r, ns, "t"); a = from; if (b > to) Split(r, q, to - a, ns); }
                else if (b > to) Split(r, t, to - a, ns);
                else if (OfficeXml.Children(r, ns, "t").Count > 1) { if (r.FirstChild != t && First(r, ns) != t) r = Split(r, t, 0, ns); XmlElement q = First(r, ns); XmlNode n = q.NextSibling; if (n != null) { XmlElement rest = Copy(r, ns); while (n != null) { XmlNode x = n.NextSibling; rest.AppendChild(n); n = x; } r.ParentNode.InsertAfter(rest, r); } }
                if (!hit.Contains(r)) hit.Add(r);
            }
            return hit;
        }

        static XmlElement First(XmlElement r, string ns) { return OfficeXml.Child(r, ns, "t"); }

        static XmlElement Copy(XmlElement r, string ns)
        {
            XmlElement c = r.OwnerDocument.CreateElement(r.Prefix, "r", ns), rp = OfficeXml.Child(r, ns, "rPr");
            if (rp != null) c.AppendChild(rp.CloneNode(true));
            return c;
        }

        static XmlElement Split(XmlElement r, XmlElement t, int at, string ns)
        {
            XmlElement rest = Copy(r, ns), u = (XmlElement)t.CloneNode(false);
            string s = t.InnerText;
            u.InnerText = s.Substring(at);
            t.InnerText = s.Substring(0, at);
            if (ns == OfficePackage.W) { OfficeXml.Preserve(u); OfficeXml.Preserve(t); }
            rest.AppendChild(u);
            for (XmlNode n = t.NextSibling; n != null; ) { XmlNode x = n.NextSibling; rest.AppendChild(n); n = x; }
            r.ParentNode.InsertAfter(rest, r);
            if (at == 0) r.RemoveChild(t);
            return rest;
        }

        public static List<KeyValuePair<int[], string>> Differs(string a, string b)
        {
            List<string> x = Words(a), y = Words(b);
            List<KeyValuePair<int[], string>> l = new List<KeyValuePair<int[], string>>();
            int i = 0, j = 0, at = 0, same = 0, from = -1, gone = 0;
            StringBuilder now = new StringBuilder();
            string between = "";
            Action close = delegate { if (from >= 0) l.Add(new KeyValuePair<int[], string>(new[] { from, gone }, now.ToString())); from = -1; gone = 0; now.Length = 0; same = 0; between = ""; };
            foreach (int op in LineDiff.Script(x.ToArray(), y.ToArray()))
            {
                if (op == 0)
                {
                    if (from >= 0) { same++; between += x[i]; if (x[i].Trim().Length > 0) close(); }
                    at += x[i].Length;
                    i++;
                    j++;
                    continue;
                }
                if (from < 0) from = at;
                else if (same > 0) { gone += between.Length; now.Append(between); between = ""; same = 0; }
                if (op < 0) { gone += x[i].Length; at += x[i].Length; i++; } else now.Append(y[j++]);
            }
            close();
            return l;
        }

        static List<string> Words(string s) { List<string> l = new List<string>(); foreach (Match m in Regex.Matches(s, @"\s+|[\w]+(?:[.,:'\u2019/\-][\w]+)*|[^\w\s]")) l.Add(m.Value); return l; }
    }

    sealed partial class WordEdit
    {
        public bool Track;
        public string Author = "Mingent";
        int marks = -1;

        XmlElement El(XmlDocument d, string name, params string[] at)
        {
            XmlElement e = d.CreateElement("w", name, W);
            for (int i = 0; i + 1 < at.Length; i += 2) OfficeXml.Attr(e, "w", at[i], W, at[i + 1]);
            return e;
        }

        XmlElement Signed(XmlDocument d, string name)
        {
            if (marks < 0) { marks = 100; foreach (string part in TextParts()) foreach (XmlNode n in pkg.Xml(part).GetElementsByTagName("*")) { int v; XmlElement e = (XmlElement)n; if (e.HasAttribute("id", W) && int.TryParse(e.GetAttribute("id", W), out v)) marks = Math.Max(marks, v); } }
            return El(d, name, "id", (++marks).ToString(CultureInfo.InvariantCulture), "author", Author, "date", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        }

        void Strike(List<XmlElement> runs)
        {
            foreach (XmlElement r in runs)
            {
                XmlElement up = r.ParentNode as XmlElement;
                if (up.LocalName == "ins" && up.GetAttribute("author", W) == Author) { up.RemoveChild(r); if (OfficeXml.Child(up, W, "r") == null) up.ParentNode.RemoveChild(up); continue; }
                XmlElement del = r.PreviousSibling is XmlElement && r.PreviousSibling.LocalName == "del" && fresh.Contains((XmlElement)r.PreviousSibling) ? (XmlElement)r.PreviousSibling : null;
                if (del == null) { del = Signed(r.OwnerDocument, "del"); fresh.Add(del); up.InsertBefore(del, r); }
                del.AppendChild(r);
                foreach (XmlElement t in OfficeXml.Children(r, W, "t"))
                {
                    XmlElement x = El(r.OwnerDocument, "delText");
                    x.InnerText = t.InnerText;
                    OfficeXml.Preserve(x);
                    r.ReplaceChild(x, t);
                }
            }
        }

        readonly HashSet<XmlElement> fresh = new HashSet<XmlElement>();

        int Tracked(XmlElement p, string find, string with)
        {
            int n = 0, at = 0;
            List<KeyValuePair<int[], string>> cuts = OfficeCut.Differs(find, with);
            while (true)
            {
                int i = OfficeXml.Text(p, W, "p", "t").IndexOf(find, at, StringComparison.Ordinal);
                if (i < 0) return n;
                n++;
                at = i + with.Length;
                for (int k = cuts.Count - 1; k >= 0; k--) Swap(p, i + cuts[k].Key[0], cuts[k].Key[1], cuts[k].Value);
            }
        }

        void Swap(XmlElement p, int from, int gone, string now)
        {
            if (gone > 0)
            {
                List<XmlElement> runs = OfficeCut.Runs(p, W, from, from + gone);
                if (runs.Count == 0) return;
                XmlElement last = runs[runs.Count - 1];
                if (now.Length > 0) { XmlNode anchor = last.ParentNode.LocalName == "ins" ? last.ParentNode : last; anchor.ParentNode.InsertAfter(Made(p.OwnerDocument, now, OfficeXml.Child(runs[0], W, "rPr")), anchor); }
                Strike(runs);
                return;
            }
            if (now.Length == 0) return;
            List<XmlElement> near = OfficeCut.Runs(p, W, Math.Max(0, from - 1), Math.Max(1, from));
            XmlElement by = near.Count > 0 ? near[near.Count - 1] : OfficeXml.Child(p, W, "r"), made = Made(p.OwnerDocument, now, by == null ? null : OfficeXml.Child(by, W, "rPr"));
            if (by == null) p.AppendChild(made);
            else
            {
                XmlNode spot = by.ParentNode.LocalName == "ins" ? by.ParentNode : by;
                if (from == 0) spot.ParentNode.InsertBefore(made, spot); else spot.ParentNode.InsertAfter(made, spot);
            }
        }

        XmlElement Made(XmlDocument d, string text, XmlElement rPr)
        {
            XmlElement ins = Signed(d, "ins"), r = El(d, "r"), t = El(d, "t");
            if (rPr != null) r.AppendChild(rPr.CloneNode(true));
            t.InnerText = text;
            OfficeXml.Preserve(t);
            r.AppendChild(t);
            ins.AppendChild(r);
            return ins;
        }

        void MarkEnd(XmlElement p, string kind)
        {
            XmlElement pPr = OfficeXml.Child(p, W, "pPr");
            if (pPr == null) { pPr = El(p.OwnerDocument, "pPr"); p.InsertBefore(pPr, p.FirstChild); }
            XmlElement rPr = OfficeXml.Child(pPr, W, "rPr");
            if (rPr == null) { rPr = El(p.OwnerDocument, "rPr"); XmlElement stop = OfficeXml.Child(pPr, W, "sectPr") ?? OfficeXml.Child(pPr, W, "pPrChange"); pPr.InsertBefore(rPr, stop); }
            rPr.InsertBefore(Signed(p.OwnerDocument, kind), rPr.FirstChild);
        }

        void AsNew(XmlElement p)
        {
            foreach (XmlElement r in OfficeXml.Children(p, W, "r")) { XmlElement ins = Signed(p.OwnerDocument, "ins"); p.InsertBefore(ins, r); ins.AppendChild(r); }
            MarkEnd(p, "ins");
        }

        void AsGone(XmlElement p)
        {
            Strike(OfficeXml.All(p, W, "r").FindAll(delegate(XmlElement r) { return r.ParentNode.LocalName != "del"; }));
            MarkEnd(p, "del");
        }

        public string Settle(bool accept)
        {
            int n = 0;
            foreach (string part in TextParts())
            {
                XmlDocument d = pkg.Xml(part);
                List<XmlElement> all = new List<XmlElement>();
                foreach (XmlNode x in d.GetElementsByTagName("*")) { XmlElement e = (XmlElement)x; if (e.NamespaceURI == W && Array.IndexOf(Kinds, e.LocalName) >= 0) all.Add(e); }
                if (all.Count == 0) continue;
                pkg.Touch(part);
                List<XmlElement> last = all.FindAll(delegate(XmlElement e) { return e.ParentNode != null && e.ParentNode.LocalName == "rPr" && e.ParentNode.ParentNode != null && e.ParentNode.ParentNode.LocalName == "pPr" && !e.LocalName.EndsWith("Change", StringComparison.Ordinal); });
                all.RemoveAll(last.Contains);
                all.AddRange(last);
                foreach (XmlElement e in all)
                {
                    XmlNode up = e.ParentNode;
                    if (up == null) continue;
                    n++;
                    string k = e.LocalName;
                    if (k.EndsWith("Change", StringComparison.Ordinal))
                    {
                        if (!accept)
                        {
                            XmlElement was = null;
                            foreach (XmlNode c in e.ChildNodes) if (c is XmlElement) was = (XmlElement)c;
                            foreach (XmlNode c in new List<XmlNode>(Nodes(up))) if (c != e && !(up.LocalName == "pPr" && (c.LocalName == "rPr" || c.LocalName == "sectPr"))) up.RemoveChild(c);
                            if (was != null) foreach (XmlNode c in new List<XmlNode>(Nodes(was))) up.InsertBefore(c, e);
                        }
                        up.RemoveChild(e);
                        continue;
                    }
                    if (k.StartsWith("move", StringComparison.Ordinal) && k.IndexOf("Range", StringComparison.Ordinal) > 0) { up.RemoveChild(e); n--; continue; }
                    bool added = k == "ins" || k == "moveTo", keep = added == accept;
                    if (up.LocalName == "rPr")
                    {
                        XmlElement p = up.ParentNode == null ? null : up.ParentNode.ParentNode as XmlElement;
                        up.RemoveChild(e);
                        if (!keep && p != null && p.LocalName == "p") Join(p);
                        continue;
                    }
                    if (up.LocalName == "trPr") { up.RemoveChild(e); XmlNode tr = up.ParentNode; if (!keep && tr != null && tr.ParentNode != null) tr.ParentNode.RemoveChild(tr); continue; }
                    if (keep)
                    {
                        foreach (XmlNode c in new List<XmlNode>(Nodes(e))) up.InsertBefore(c, e);
                        if (!added) foreach (XmlElement t in OfficeXml.All(up, W, "delText")) { XmlElement x = El(d, "t"); x.InnerText = t.InnerText; OfficeXml.Preserve(x); t.ParentNode.ReplaceChild(x, t); }
                    }
                    up.RemoveChild(e);
                }
            }
            return n == 0 ? "There were no tracked changes" : (accept ? "Accepted " : "Refused ") + n + (n == 1 ? " tracked change" : " tracked changes");
        }

        static readonly string[] Kinds = { "ins", "del", "moveFrom", "moveTo", "moveFromRangeStart", "moveFromRangeEnd", "moveToRangeStart", "moveToRangeEnd", "rPrChange", "pPrChange", "tblPrChange", "tcPrChange", "trPrChange", "sectPrChange", "tblGridChange" };

        static List<XmlNode> Nodes(XmlNode n) { List<XmlNode> l = new List<XmlNode>(); foreach (XmlNode c in n.ChildNodes) l.Add(c); return l; }

        static void Join(XmlElement p)
        {
            bool any = false;
            foreach (XmlNode c in p.ChildNodes) if (c.LocalName != "pPr") any = true;
            XmlElement next = null;
            for (XmlNode n = p.NextSibling; n != null && next == null; n = n.NextSibling) if (n is XmlElement) next = n.LocalName == "p" ? (XmlElement)n : null; else continue;
            if (!any) { if (p.ParentNode.LocalName != "tc" || next != null || p.PreviousSibling != null && p.PreviousSibling.LocalName == "p") p.ParentNode.RemoveChild(p); return; }
            if (next == null) return;
            foreach (XmlNode c in Nodes(next)) if (c.LocalName != "pPr") p.AppendChild(c);
            next.ParentNode.RemoveChild(next);
        }

        public string Review()
        {
            StringBuilder sb = new StringBuilder();
            int n = 0;
            foreach (XmlElement p in OfficeXml.All(body, W, "p"))
            {
                StringBuilder own = new StringBuilder();
                foreach (XmlNode x in p.GetElementsByTagName("*"))
                {
                    XmlElement e = (XmlElement)x;
                    if (e.NamespaceURI != W || e.LocalName != "ins" && e.LocalName != "del" || e.ParentNode.LocalName == "rPr") continue;
                    StringBuilder t = new StringBuilder();
                    foreach (XmlNode q in e.GetElementsByTagName("*")) if (q.LocalName == "t" || q.LocalName == "delText") t.Append(q.InnerText);
                    if (t.Length == 0) continue;
                    if (++n <= 60) own.Append(own.Length > 0 ? "; " : "").Append(e.GetAttribute("author", W)).Append(e.LocalName == "ins" ? " added \"" : " deleted \"").Append(OfficeXml.Short(t.ToString(), 120)).Append('"');
                }
                if (own.Length > 0) sb.Append(Where(p)).Append(": ").Append(own).Append('\n');
            }
            if (n > 60) sb.Append("and ").Append(n - 60).Append(" more\n");
            string notes = Comments();
            return (n > 0 ? "\nTracked changes, not decided yet (the text above shows it with them accepted):\n" + sb : "") + notes;
        }

        string CommentPart()
        {
            foreach (OfficePackage.Rel r in pkg.Rels(pkg.Main)) if (r.Type.EndsWith("/comments", StringComparison.Ordinal) && pkg.Has(r.Part)) return r.Part;
            return null;
        }

        string Comments()
        {
            string part = CommentPart();
            if (part == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (XmlElement c in OfficeXml.Children(pkg.Xml(part).DocumentElement, W, "comment"))
            {
                string id = c.GetAttribute("id", W), on = null;
                foreach (XmlElement s in OfficeXml.All(body, W, "commentRangeStart")) if (s.GetAttribute("id", W) == id) { XmlElement p = s; while (p != null && p.LocalName != "p") p = p.ParentNode as XmlElement; if (p != null) on = Where(p) + " \"" + OfficeXml.Short(Text(p), 60) + "\""; }
                sb.Append("- comment ").Append(id).Append(" by ").Append(c.GetAttribute("author", W)).Append(on == null ? "" : " on " + on).Append(": ").Append(OfficeXml.Short(Squash(c.InnerText), 400)).Append('\n');
            }
            return sb.Length == 0 ? "" : "\nComments:\n" + sb;
        }

        public string Comment(Dictionary<string, object> e)
        {
            string find = OfficeArgs.Str(e, "find"), text = OfficeArgs.Str(e, "text") ?? OfficeArgs.Str(e, "comment");
            if (string.IsNullOrEmpty(find) || string.IsNullOrEmpty(text)) throw new OfficeException("comment needs find (the words it is about) and text");
            XmlElement on = null;
            int at = -1;
            foreach (XmlElement p in OfficeXml.All(body, W, "p")) { at = OfficeXml.Text(p, W, "p", "t").IndexOf(find, StringComparison.Ordinal); if (at >= 0) { on = p; break; } }
            if (on == null) throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" is not in the document");
            string part = CommentPart();
            if (part == null)
            {
                part = "word/comments.xml";
                pkg.Put(part, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:comments xmlns:w=\"" + W + "\"/>");
                pkg.Override(part, "application/vnd.openxmlformats-officedocument.wordprocessingml.comments+xml");
                pkg.AddRel(pkg.Main, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/comments", part);
            }
            XmlDocument d = pkg.Xml(part);
            int id = 0;
            foreach (XmlElement c in OfficeXml.Children(d.DocumentElement, W, "comment")) { int v; if (int.TryParse(c.GetAttribute("id", W), out v)) id = Math.Max(id, v + 1); }
            string no = id.ToString(CultureInfo.InvariantCulture), short1 = "";
            foreach (string w in Author.Split(' ')) if (w.Length > 0) short1 += char.ToUpperInvariant(w[0]);
            XmlElement k = El(d, "comment", "id", no, "author", Author, "date", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), "initials", short1);
            foreach (string line in text.Replace("\r", "").Split('\n')) { XmlElement p = El(d, "p"), r = El(d, "r"), t = El(d, "t"); t.InnerText = line; OfficeXml.Preserve(t); r.AppendChild(t); p.AppendChild(r); k.AppendChild(p); }
            d.DocumentElement.AppendChild(k);
            pkg.Touch(part);
            List<XmlElement> runs = OfficeCut.Runs(on, W, at, at + find.Length);
            XmlNode a = runs[0], b = runs[runs.Count - 1];
            while (a.ParentNode != on) a = a.ParentNode;
            while (b.ParentNode != on) b = b.ParentNode;
            on.InsertBefore(El(doc, "commentRangeStart", "id", no), a);
            XmlElement end = El(doc, "commentRangeEnd", "id", no), rr = El(doc, "r");
            rr.AppendChild(El(doc, "commentReference", "id", no));
            on.InsertAfter(end, b);
            on.InsertAfter(rr, end);
            Touched.Add(on);
            return "Commented on " + Where(on);
        }

        public string DropComments(Dictionary<string, object> e)
        {
            string only = OfficeArgs.Has(e, "id") ? OfficeArgs.Str(e, "id") : null, part = CommentPart();
            int n = 0;
            if (part == null) return "There were no comments";
            foreach (XmlElement c in OfficeXml.Children(pkg.Xml(part).DocumentElement, W, "comment"))
            {
                string id = c.GetAttribute("id", W);
                if (only != null && id != only) continue;
                c.ParentNode.RemoveChild(c);
                n++;
                foreach (string k in new[] { "commentRangeStart", "commentRangeEnd", "commentReference" })
                    foreach (XmlElement m in OfficeXml.All(body, W, k)) if (m.GetAttribute("id", W) == id) { XmlNode up = m.ParentNode; up.RemoveChild(m); if (up.LocalName == "r" && OfficeXml.Child(up, W, "t") == null && up.ParentNode != null) up.ParentNode.RemoveChild(up); }
            }
            pkg.Touch(part);
            if (n == 0) throw new OfficeException("there is no comment " + only);
            return "Removed " + n + (n == 1 ? " comment" : " comments");
        }

        static string Hex(string c)
        {
            try { System.Drawing.Color k = Workspace.Picture.Paint(c); return k.R.ToString("X2") + k.G.ToString("X2") + k.B.ToString("X2"); }
            catch (Exception) { throw new OfficeException("color \"" + c + "\" is not a color; use one like #1F4E79"); }
        }

        void Put(XmlElement rPr, string name, params string[] at)
        {
            XmlElement had = OfficeXml.Child(rPr, W, name), e = El(rPr.OwnerDocument, name, at);
            if (had != null) rPr.RemoveChild(had);
            rPr.InsertBefore(e, Before(rPr, name));
        }

        void Paint(XmlElement r, Dictionary<string, object> e)
        {
            XmlElement rPr = OfficeXml.Child(r, W, "rPr");
            if (rPr == null) { rPr = El(r.OwnerDocument, "rPr"); r.InsertBefore(rPr, r.FirstChild); }
            foreach (string[] k in new[] { new[] { "bold", "b" }, new[] { "italic", "i" }, new[] { "strike", "strike" }, new[] { "caps", "caps" } }) if (OfficeArgs.Has(e, k[0])) Put(rPr, k[1], "val", OfficeArgs.Bool(e, k[0]) ? "1" : "0");
            if (OfficeArgs.Has(e, "underline")) Put(rPr, "u", "val", OfficeArgs.Bool(e, "underline") ? "single" : "none");
            if (OfficeArgs.Has(e, "color")) Put(rPr, "color", "val", Hex(OfficeArgs.Str(e, "color")));
            if (OfficeArgs.Has(e, "highlight")) { string h = OfficeArgs.Str(e, "highlight").Trim(); if (h.StartsWith("#", StringComparison.Ordinal)) Put(rPr, "shd", "val", "clear", "color", "auto", "fill", Hex(h)); else Put(rPr, "highlight", "val", h.Length == 0 || h == "false" ? "none" : h == "true" ? "yellow" : h); }
            if (OfficeArgs.Has(e, "size")) { string z = Math.Round(OfficeArgs.Num(e, "size", 11) * 2).ToString(CultureInfo.InvariantCulture); Put(rPr, "sz", "val", z); Put(rPr, "szCs", "val", z); }
            if (OfficeArgs.Has(e, "font")) { string f = OfficeArgs.Str(e, "font"); Put(rPr, "rFonts", "ascii", f, "hAnsi", f, "cs", f, "eastAsia", f); }
        }

        static readonly string[] ParaOrder = { "pStyle", "keepNext", "keepLines", "pageBreakBefore", "framePr", "widowControl", "numPr", "suppressLineNumbers", "pBdr", "shd", "tabs", "suppressAutoHyphens", "kinsoku", "wordWrap", "overflowPunct", "topLinePunct", "autoSpaceDE", "autoSpaceDN", "bidi", "adjustRightInd", "snapToGrid", "spacing", "ind", "contextualSpacing", "mirrorIndents", "suppressOverlap", "jc", "textDirection", "textAlignment", "textboxTightWrap", "outlineLvl", "divId", "cnfStyle", "rPr", "sectPr", "pPrChange" };

        XmlElement ParaPart(XmlElement p, string name, bool make)
        {
            XmlElement pPr = OfficeXml.Child(p, W, "pPr");
            if (pPr == null) { if (!make) return null; pPr = El(p.OwnerDocument, "pPr"); p.InsertBefore(pPr, p.FirstChild); }
            XmlElement e = OfficeXml.Child(pPr, W, name);
            if (e != null || !make) return e;
            e = El(p.OwnerDocument, name);
            int mine = Array.IndexOf(ParaOrder, name);
            XmlNode at = null;
            foreach (XmlNode c in pPr.ChildNodes) if (Array.IndexOf(ParaOrder, c.LocalName) > mine) { at = c; break; }
            pPr.InsertBefore(e, at);
            return e;
        }

        public string Format(Dictionary<string, object> e)
        {
            string find = OfficeArgs.Str(e, "find");
            bool words = !string.IsNullOrEmpty(find) && !OfficeArgs.IsNumber(e, "find");
            bool letters = false, block = false;
            foreach (string k in new[] { "bold", "italic", "underline", "strike", "caps", "color", "highlight", "size", "font" }) letters |= OfficeArgs.Has(e, k);
            foreach (string k in new[] { "align", "style", "before", "after", "line", "keep_next", "page_break", "indent" }) block |= OfficeArgs.Has(e, k);
            if (!letters && !block) throw new OfficeException("say what to change: bold, italic, underline, strike, caps, color, highlight, size, font, or for whole paragraphs align, style, before, after, line, indent, keep_next, page_break");
            List<XmlElement> ps = new List<XmlElement>();
            int n = 0;
            if (words)
            {
                foreach (XmlElement p in OfficeXml.All(body, W, "p"))
                {
                    for (int at = 0; ; )
                    {
                        string all = OfficeXml.Text(p, W, "p", "t");
                        int i = all.IndexOf(find, at, StringComparison.Ordinal);
                        if (i < 0) break;
                        if (letters) foreach (XmlElement r in OfficeCut.Runs(p, W, i, i + find.Length)) Paint(r, e);
                        if (!ps.Contains(p)) ps.Add(p);
                        n++;
                        at = i + find.Length;
                    }
                }
                if (n == 0) throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" is not in the document");
            }
            else
            {
                XmlElement a = Find(e, "paragraph");
                if (a == null) throw new OfficeException("say where: find (words) or paragraph (\u00b6 number or text in it), with through for more than one");
                List<XmlElement> list = Paragraphs();
                int from = list.IndexOf(a), to = from;
                if (OfficeArgs.Has(e, "through")) to = list.IndexOf(Find(e, "through"));
                if (from < 0) ps.Add(a); else for (int i = from; i <= Math.Max(from, to); i++) ps.Add(list[i]);
                if (letters) foreach (XmlElement p in ps) foreach (XmlElement r in OfficeXml.All(p, W, "r")) Paint(r, e);
                n = ps.Count;
            }
            if (block) foreach (XmlElement p in ps)
            {
                if (OfficeArgs.Has(e, "style")) { string id = StyleId(OfficeArgs.Str(e, "style")); if (id == null) throw new OfficeException("this document has no paragraph style \"" + OfficeArgs.Str(e, "style") + "\". Its styles: " + StyleList()); OfficeXml.Attr(ParaPart(p, "pStyle", true), "w", "val", W, id); }
                if (OfficeArgs.Has(e, "align")) { string al = OfficeArgs.Str(e, "align").Trim().ToLowerInvariant(); OfficeXml.Attr(ParaPart(p, "jc", true), "w", "val", W, al == "justify" || al == "justified" ? "both" : al == "centre" ? "center" : al); }
                foreach (string[] k in new[] { new[] { "before", "20" }, new[] { "after", "20" } }) if (OfficeArgs.Has(e, k[0])) OfficeXml.Attr(ParaPart(p, "spacing", true), "w", k[0], W, Math.Round(OfficeArgs.Num(e, k[0], 0) * 20).ToString(CultureInfo.InvariantCulture));
                if (OfficeArgs.Has(e, "line")) { XmlElement s = ParaPart(p, "spacing", true); OfficeXml.Attr(s, "w", "line", W, Math.Round(OfficeArgs.Num(e, "line", 1) * 240).ToString(CultureInfo.InvariantCulture)); OfficeXml.Attr(s, "w", "lineRule", W, "auto"); }
                if (OfficeArgs.Has(e, "indent")) OfficeXml.Attr(ParaPart(p, "ind", true), "w", "left", W, Math.Round(OfficeArgs.Num(e, "indent", 0) * 567).ToString(CultureInfo.InvariantCulture));
                foreach (string[] k in new[] { new[] { "keep_next", "keepNext" }, new[] { "page_break", "pageBreakBefore" } }) if (OfficeArgs.Has(e, k[0])) OfficeXml.Attr(ParaPart(p, k[1], true), "w", "val", W, OfficeArgs.Bool(e, k[0]) ? "1" : "0");
            }
            Touched.AddRange(ps);
            return "Formatted " + n + (words ? n == 1 ? " place" : " places" : n == 1 ? " paragraph" : " paragraphs");
        }

        double Column(XmlElement near)
        {
            XmlElement s = null;
            foreach (XmlElement x in OfficeXml.All(body, W, "sectPr")) s = x;
            XmlElement z = OfficeXml.Child(s, W, "pgSz"), m = OfficeXml.Child(s, W, "pgMar");
            double w, l, r;
            if (z == null || m == null || !double.TryParse(z.GetAttribute("w", W), out w) || !double.TryParse(m.GetAttribute("left", W), out l) || !double.TryParse(m.GetAttribute("right", W), out r)) return 9000 / 567.0;
            return (w - l - r) / 567.0;
        }

        public string Picture(Dictionary<string, object> e)
        {
            DocPicture pic = e.ContainsKey("picture data") ? e["picture data"] as DocPicture : null;
            if (pic == null) throw new OfficeException("path (the picture) is required");
            string part = pkg.NewName("word/media/image{0}." + (pic.Jpeg ? "jpeg" : "png")), alt = OfficeArgs.Str(e, "alt") ?? "";
            pkg.Put(part, pic.Data);
            pkg.Default(pic.Jpeg ? "jpeg" : "png", pic.Jpeg ? "image/jpeg" : "image/png");
            string rid = pkg.AddRel(pkg.Main, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image", part);
            if (OfficeArgs.Has(e, "replace"))
            {
                int n = OfficeArgs.Int(e, "replace", 1), k = 0;
                foreach (XmlElement b in OfficeXml.All(body, OfficePackage.A, "blip"))
                {
                    if (++k != n) continue;
                    OfficeXml.Attr(b, "r", "embed", OfficePackage.R, rid);
                    XmlElement d = b;
                    while (d != null && d.LocalName != "inline" && d.LocalName != "anchor") d = d.ParentNode as XmlElement;
                    XmlElement crop = OfficeXml.Child(b.ParentNode, OfficePackage.A, "srcRect");
                    if (crop != null) crop.ParentNode.RemoveChild(crop);
                    if (d != null) foreach (XmlNode x in d.GetElementsByTagName("*")) if (x.LocalName == "extent" || x.LocalName == "ext" && ((XmlElement)x).HasAttribute("cx")) { long cx; if (long.TryParse(((XmlElement)x).GetAttribute("cx"), out cx)) ((XmlElement)x).SetAttribute("cy", ((long)(cx * (double)pic.Height / pic.Width)).ToString(CultureInfo.InvariantCulture)); }
                    XmlElement p = b;
                    while (p != null && !(p.LocalName == "p" && p.NamespaceURI == W)) p = p.ParentNode as XmlElement;
                    if (p != null) Touched.Add(p);
                    return "Replaced picture " + n;
                }
                throw new OfficeException("there is no picture " + n + " (the document has " + k + ")");
            }
            double room = Column(null), width = OfficeArgs.Num(e, "width", 0);
            if (width <= 0) width = Math.Min(room, Math.Max(3, pic.Width / 96.0 * 2.54 * .75));
            width = Math.Min(width, room);
            string cx1 = ((long)(width * 360000)).ToString(CultureInfo.InvariantCulture), cy1 = ((long)(width * 360000 * pic.Height / pic.Width)).ToString(CultureInfo.InvariantCulture), id = new Random().Next(1000, 99999).ToString(CultureInfo.InvariantCulture), al = (OfficeArgs.Str(e, "align") ?? "").Trim().ToLowerInvariant();
            XmlDocument f = new XmlDocument();
            f.LoadXml("<w:p xmlns:w=\"" + W + "\" xmlns:r=\"" + OfficePackage.R + "\"><w:pPr>" + (al == "center" || al == "right" ? "<w:jc w:val=\"" + al + "\"/>" : "") + "</w:pPr><w:r><w:drawing><wp:inline xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"" + cx1 + "\" cy=\"" + cy1 + "\"/><wp:docPr id=\"" + id + "\" name=\"Picture " + id + "\" descr=\"" + DocXml.Esc(alt) + "\"/><wp:cNvGraphicFramePr><a:graphicFrameLocks xmlns:a=\"" + OfficePackage.A + "\" noChangeAspect=\"1\"/></wp:cNvGraphicFramePr><a:graphic xmlns:a=\"" + OfficePackage.A + "\"><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:nvPicPr><pic:cNvPr id=\"" + id + "\" name=\"Picture " + id + "\"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"" + rid + "\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"" + cx1 + "\" cy=\"" + cy1 + "\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
            XmlElement made = (XmlElement)doc.ImportNode(f.DocumentElement, true), anchor = OfficeArgs.Has(e, "after") ? Find(e, "after") : OfficeArgs.Has(e, "before") ? Find(e, "before") : null;
            if (anchor != null) { if (OfficeArgs.Has(e, "after")) anchor.ParentNode.InsertAfter(made, anchor); else anchor.ParentNode.InsertBefore(made, anchor); }
            else body.InsertBefore(made, OfficeXml.Child(body, W, "sectPr"));
            string cap = OfficeArgs.Str(e, "caption");
            if (!string.IsNullOrEmpty(cap)) { string none = null; XmlElement c = Paragraph(cap, made, StyleId("Caption"), ref none); made.ParentNode.InsertAfter(c, made); Touched.Add(c); }
            Touched.Add(made);
            return "Put the picture at \u00b6" + Number(made) + ", " + width.ToString("0.#", CultureInfo.InvariantCulture) + " cm wide";
        }

        public string Edge(Dictionary<string, object> e, bool head)
        {
            string kind = head ? "header" : "footer", text = OfficeArgs.Str(e, "text"), al = (OfficeArgs.Str(e, "align") ?? (head ? "left" : "right")).Trim().ToLowerInvariant();
            if (text == null) throw new OfficeException("text is required; {page} and {pages} count, an empty text clears it");
            List<XmlElement> sects = OfficeXml.All(body, W, "sectPr");
            if (sects.Count == 0) { XmlElement s = El(doc, "sectPr"); body.AppendChild(s); sects.Add(s); }
            string part = null, rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/" + kind, rid = null;
            foreach (XmlElement s in sects) foreach (XmlElement r in OfficeXml.Children(s, W, kind + "Reference")) if (r.GetAttribute("type", W) == "default" && part == null) { rid = r.GetAttribute("id", OfficePackage.R); OfficePackage.Rel q = pkg.RelById(pkg.Main, rid); if (q != null) part = q.Part; }
            string root = head ? "hdr" : "ftr";
            if (part == null)
            {
                part = pkg.NewName("word/" + kind + "{0}.xml");
                pkg.Put(part, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:" + root + " xmlns:w=\"" + W + "\" xmlns:r=\"" + OfficePackage.R + "\"/>");
                pkg.Override(part, "application/vnd.openxmlformats-officedocument.wordprocessingml." + kind + "+xml");
                rid = pkg.AddRel(pkg.Main, rel, part);
                XmlElement r = El(doc, kind + "Reference", "type", "default");
                OfficeXml.Attr(r, "r", "id", OfficePackage.R, rid);
                sects[0].InsertBefore(r, sects[0].FirstChild);
            }
            XmlDocument d = pkg.Xml(part);
            XmlElement top = d.DocumentElement, like = null;
            foreach (XmlElement p in OfficeXml.All(top, W, "p")) if (like == null) foreach (XmlElement r in OfficeXml.All(p, W, "r")) { like = OfficeXml.Child(r, W, "rPr"); if (like != null) { like = (XmlElement)like.CloneNode(true); break; } }
            foreach (XmlNode c in Nodes(top)) top.RemoveChild(c);
            foreach (string line in text.Replace("\r", "").Split('\n'))
            {
                XmlElement p = El(d, "p"), pPr = El(d, "pPr");
                string st = StyleId(head ? "Header" : "Footer");
                if (st != null) pPr.AppendChild(El(d, "pStyle", "val", st));
                if (al == "center" || al == "right") pPr.AppendChild(El(d, "jc", "val", al));
                p.AppendChild(pPr);
                foreach (string bit in Regex.Split(line, @"(\{page\}|\{pages\})"))
                {
                    if (bit.Length == 0) continue;
                    string code = bit == "{page}" ? "PAGE" : bit == "{pages}" ? "NUMPAGES" : null;
                    XmlElement r = El(d, "r"), t = El(d, "t");
                    if (like != null) r.AppendChild(like.CloneNode(true));
                    t.InnerText = code == null ? bit : "1";
                    OfficeXml.Preserve(t);
                    r.AppendChild(t);
                    if (code == null) { p.AppendChild(r); continue; }
                    XmlElement fld = El(d, "fldSimple", "instr", " " + code + " ");
                    fld.AppendChild(r);
                    p.AppendChild(fld);
                }
                top.AppendChild(p);
            }
            pkg.Touch(part);
            return "Set the " + kind;
        }
    }

    sealed partial class DeckEdit
    {
        const double Cm = 360000;

        static string L(double cm) { return ((long)Math.Round(cm * Cm)).ToString(CultureInfo.InvariantCulture); }

        XmlElement Xfrm(Slide s, Shape sh, bool make)
        {
            XmlElement holder = sh.El.LocalName == "graphicFrame" ? sh.El : OfficeXml.Child(sh.El, P, "spPr");
            string ns = sh.El.LocalName == "graphicFrame" ? P : A;
            XmlElement x = OfficeXml.Child(holder, ns, "xfrm");
            if (x != null || !make || holder == null) return x;
            double[] b = Box(s, sh);
            x = holder.OwnerDocument.CreateElement(ns == P ? "p" : "a", "xfrm", ns);
            holder.InsertBefore(x, holder.FirstChild);
            Size(x, b ?? new double[] { 1, 1, 10, 5 });
            return x;
        }

        static void Size(XmlElement x, double[] cm)
        {
            XmlElement off = OfficeXml.Ensure(x, "a", "off", A, true), ext = OfficeXml.Child(x, A, "ext");
            if (ext == null) { ext = x.OwnerDocument.CreateElement("a", "ext", A); x.InsertAfter(ext, off); }
            off.SetAttribute("x", L(cm[0])); off.SetAttribute("y", L(cm[1])); ext.SetAttribute("cx", L(cm[2])); ext.SetAttribute("cy", L(cm[3]));
        }

        static double[] Read(XmlElement x)
        {
            XmlElement off = OfficeXml.Child(x, A, "off"), ext = OfficeXml.Child(x, A, "ext");
            double a, b, c, d;
            if (off == null || ext == null || !double.TryParse(off.GetAttribute("x"), out a) || !double.TryParse(off.GetAttribute("y"), out b) || !double.TryParse(ext.GetAttribute("cx"), out c) || !double.TryParse(ext.GetAttribute("cy"), out d)) return null;
            return new[] { a / Cm, b / Cm, c / Cm, d / Cm };
        }

        double[] Box(Slide s, Shape sh)
        {
            double[] own = Read(Xfrm(s, sh, false));
            if (own != null) return own;
            XmlElement ph = null;
            foreach (XmlElement p in OfficeXml.All(sh.El, P, "ph")) ph = p;
            string part = s.Part;
            foreach (string up in new[] { "/slideLayout", "/slideMaster" })
            {
                string next = null;
                foreach (OfficePackage.Rel r in pkg.Rels(part)) if (!r.External && r.Type.EndsWith(up, StringComparison.Ordinal)) next = r.Part;
                if (next == null || ph == null) return null;
                part = next;
                foreach (bool number in new[] { true, false })
                    foreach (Shape q in Shapes(pkg.Xml(part)))
                    {
                        XmlElement m = null;
                        foreach (XmlElement p in OfficeXml.All(q.El, P, "ph")) m = p;
                        if (m == null) continue;
                        string a = m.GetAttribute("type"), b = ph.GetAttribute("type");
                        bool same = number ? ph.GetAttribute("idx").Length > 0 && m.GetAttribute("idx") == ph.GetAttribute("idx") && up == "/slideLayout" : a.Replace("ctrTitle", "title") == b.Replace("ctrTitle", "title") || (a == "body" || a == "") && (b == "body" || b == "" || b == "subTitle");
                        double[] got = same ? Read(OfficeXml.Path(q.El, P, "spPr") == null ? null : OfficeXml.Child(OfficeXml.Child(q.El, P, "spPr"), A, "xfrm")) : null;
                        if (got != null) return got;
                    }
            }
            return null;
        }

        double[] Page()
        {
            XmlElement z = OfficeXml.Child(pres.DocumentElement, P, "sldSz");
            double w, h;
            return z != null && double.TryParse(z.GetAttribute("cx"), out w) && double.TryParse(z.GetAttribute("cy"), out h) ? new[] { w / Cm, h / Cm } : new[] { 33.87, 19.05 };
        }

        public string Place(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            Shape sh = FindShape(s, e);
            double[] b = Box(s, sh) ?? new double[] { 1, 1, 10, 5 }, was = (double[])b.Clone();
            string[] k = { "x", "y", "width", "height" };
            for (int i = 0; i < 4; i++) if (OfficeArgs.Has(e, k[i])) b[i] = OfficeArgs.Num(e, k[i], b[i]);
            if (sh.El.LocalName == "pic" && was[2] > 0 && OfficeArgs.Has(e, "width") != OfficeArgs.Has(e, "height")) { if (OfficeArgs.Has(e, "width")) b[3] = was[3] * b[2] / was[2]; else b[2] = was[2] * b[3] / was[3]; }
            Size(Xfrm(s, sh, true), b);
            pkg.Touch(s.Part);
            Touched.Add(s.Part);
            double[] page = Page();
            return "Slide " + No(s) + ": " + (sh.Name ?? "shape") + " is now at " + Cms(b[0]) + ", " + Cms(b[1]) + " and " + Cms(b[2]) + " x " + Cms(b[3]) + " cm" + (b[0] < -.05 || b[1] < -.05 || b[0] + b[2] > page[0] + .05 || b[1] + b[3] > page[1] + .05 ? " (part of it lies outside the slide, which is " + Cms(page[0]) + " x " + Cms(page[1]) + " cm)" : "");
        }

        static string Cms(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        public string DeleteShape(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            Shape sh = FindShape(s, e);
            sh.El.ParentNode.RemoveChild(sh.El);
            pkg.Touch(s.Part);
            Touched.Add(s.Part);
            return "Slide " + No(s) + ": removed " + (sh.Name ?? "the shape");
        }

        public string Format(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            string find = OfficeArgs.Str(e, "find");
            bool part = !string.IsNullOrEmpty(find) && OfficeArgs.Has(e, "find");
            Shape sh = FindShape(s, e);
            XmlDocument d = pkg.Xml(s.Part);
            int n = 0;
            if (OfficeArgs.Has(e, "fill"))
            {
                XmlElement sp = OfficeXml.Child(sh.El, P, "spPr");
                if (sp == null) throw new OfficeException("this shape has no fill of its own");
                foreach (string k in new[] { "noFill", "solidFill", "gradFill", "blipFill", "pattFill", "grpFill" }) { XmlElement f = OfficeXml.Child(sp, A, k); if (f != null) sp.RemoveChild(f); }
                XmlElement fresh = d.CreateElement("a", "solidFill", A), c = d.CreateElement("a", "srgbClr", A);
                c.SetAttribute("val", Color(OfficeArgs.Str(e, "fill")));
                fresh.AppendChild(c);
                XmlNode at = OfficeXml.Child(sp, A, "custGeom") ?? OfficeXml.Child(sp, A, "prstGeom") ?? OfficeXml.Child(sp, A, "xfrm");
                sp.InsertAfter(fresh, at);
                n++;
            }
            if (sh.Body != null)
                foreach (XmlElement p in OfficeXml.Children(sh.Body, A, "p"))
                {
                    List<XmlElement> runs = new List<XmlElement>();
                    if (part) { string all = OfficeXml.Text(p, A, "p", "t"); for (int i = 0; (i = all.IndexOf(find, i, StringComparison.OrdinalIgnoreCase)) >= 0; i += find.Length) { runs.AddRange(OfficeCut.Runs(p, A, i, i + find.Length)); } } else runs = OfficeXml.Children(p, A, "r");
                    foreach (XmlElement r in runs) { Paint(r, e); n++; }
                    if (OfficeArgs.Has(e, "align") && (!part || runs.Count > 0)) { XmlElement pp = OfficeXml.Ensure(p, "a", "pPr", A, true); string al = OfficeArgs.Str(e, "align").Trim().ToLowerInvariant(); pp.SetAttribute("algn", al == "center" || al == "centre" ? "ctr" : al == "right" ? "r" : al == "justify" ? "just" : "l"); n++; }
                }
            if (n == 0) throw new OfficeException("nothing to format there");
            pkg.Touch(s.Part);
            Touched.Add(s.Part);
            return "Slide " + No(s) + ": formatted " + (sh.Name ?? "the shape");
        }

        static string Color(string c)
        {
            try { System.Drawing.Color k = Workspace.Picture.Paint(c); return k.R.ToString("X2") + k.G.ToString("X2") + k.B.ToString("X2"); }
            catch (Exception) { throw new OfficeException("\"" + c + "\" is not a color; use one like #1F4E79"); }
        }

        static void Paint(XmlElement r, Dictionary<string, object> e)
        {
            XmlDocument d = r.OwnerDocument;
            XmlElement rp = OfficeXml.Ensure(r, "a", "rPr", A, true);
            if (OfficeArgs.Has(e, "bold")) rp.SetAttribute("b", OfficeArgs.Bool(e, "bold") ? "1" : "0");
            if (OfficeArgs.Has(e, "italic")) rp.SetAttribute("i", OfficeArgs.Bool(e, "italic") ? "1" : "0");
            if (OfficeArgs.Has(e, "underline")) rp.SetAttribute("u", OfficeArgs.Bool(e, "underline") ? "sng" : "none");
            if (OfficeArgs.Has(e, "size")) rp.SetAttribute("sz", Math.Round(OfficeArgs.Num(e, "size", 18) * 100).ToString(CultureInfo.InvariantCulture));
            if (OfficeArgs.Has(e, "color"))
            {
                foreach (string k in new[] { "noFill", "solidFill", "gradFill", "blipFill", "pattFill" }) { XmlElement f = OfficeXml.Child(rp, A, k); if (f != null) rp.RemoveChild(f); }
                XmlElement s = d.CreateElement("a", "solidFill", A), c = d.CreateElement("a", "srgbClr", A);
                c.SetAttribute("val", Color(OfficeArgs.Str(e, "color")));
                s.AppendChild(c);
                XmlElement ln = OfficeXml.Child(rp, A, "ln");
                if (ln != null) rp.InsertAfter(s, ln); else rp.InsertBefore(s, rp.FirstChild);
            }
            if (OfficeArgs.Has(e, "font"))
            {
                foreach (string k in new[] { "latin", "ea", "cs" }) { XmlElement f = OfficeXml.Child(rp, A, k); if (f != null) rp.RemoveChild(f); }
                XmlNode at = null;
                foreach (XmlNode c in rp.ChildNodes) if (c.LocalName == "sym" || c.LocalName == "hlinkClick" || c.LocalName == "hlinkMouseOver" || c.LocalName == "rtl" || c.LocalName == "extLst") { at = c; break; }
                foreach (string k in new[] { "latin", "cs" }) { XmlElement f = d.CreateElement("a", k, A); f.SetAttribute("typeface", OfficeArgs.Str(e, "font")); rp.InsertBefore(f, at); }
            }
        }

        public string Picture(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            DocPicture pic = e.ContainsKey("picture data") ? e["picture data"] as DocPicture : null;
            if (pic == null) throw new OfficeException("path (the picture) is required");
            XmlDocument d = pkg.Xml(s.Part);
            string part = pkg.NewName("ppt/media/image{0}." + (pic.Jpeg ? "jpeg" : "png")), alt = OfficeArgs.Str(e, "alt") ?? "";
            pkg.Put(part, pic.Data);
            pkg.Default(pic.Jpeg ? "jpeg" : "png", pic.Jpeg ? "image/jpeg" : "image/png");
            string rid = pkg.AddRel(s.Part, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image", part);
            double[] page = Page(), b;
            Shape old = OfficeArgs.Has(e, "shape") || OfficeArgs.Has(e, "replace") ? FindShape(s, OfficeArgs.Has(e, "shape") ? e : new Dictionary<string, object> { { "slide", e["slide"] }, { "shape", OfficeArgs.Str(e, "replace") } }) : null;
            double ratio = pic.Width / (double)Math.Max(1, pic.Height), l = 0, t = 0;
            if (old != null)
            {
                b = Box(s, old) ?? new double[] { 2, 2, 12, 8 };
                double box = b[2] / Math.Max(.01, b[3]);
                if (ratio > box) l = (1 - box / ratio) / 2; else t = (1 - ratio / box) / 2;
            }
            else
            {
                double w = OfficeArgs.Num(e, "width", 0), h = OfficeArgs.Num(e, "height", 0);
                if (w <= 0 && h <= 0) { w = page[0] * .42; h = w / ratio; if (h > page[1] * .68) { h = page[1] * .68; w = h * ratio; } }
                else if (h <= 0) h = w / ratio; else if (w <= 0) w = h * ratio;
                else { double box = w / h; if (ratio > box) l = (1 - box / ratio) / 2; else t = (1 - ratio / box) / 2; }
                b = new[] { OfficeArgs.Num(e, "x", page[0] - w - page[0] * .05), OfficeArgs.Num(e, "y", (page[1] - h) * .55), w, h };
            }
            int id = 1;
            foreach (XmlNode n in d.GetElementsByTagName("cNvPr", P)) { int v; if (int.TryParse(((XmlElement)n).GetAttribute("id"), out v)) id = Math.Max(id, v + 1); }
            string crop = l > .001 || t > .001 ? "<a:srcRect l=\"" + (long)(l * 100000) + "\" t=\"" + (long)(t * 100000) + "\" r=\"" + (long)(l * 100000) + "\" b=\"" + (long)(t * 100000) + "\"/>" : "";
            XmlDocument f = new XmlDocument();
            f.LoadXml("<p:pic xmlns:p=\"" + P + "\" xmlns:a=\"" + A + "\" xmlns:r=\"" + R + "\"><p:nvPicPr><p:cNvPr id=\"" + id + "\" name=\"Picture " + id + "\" descr=\"" + DocXml.Esc(alt) + "\"/><p:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></p:cNvPicPr><p:nvPr/></p:nvPicPr><p:blipFill><a:blip r:embed=\"" + rid + "\"/>" + crop + "<a:stretch><a:fillRect/></a:stretch></p:blipFill><p:spPr><a:xfrm><a:off x=\"" + L(b[0]) + "\" y=\"" + L(b[1]) + "\"/><a:ext cx=\"" + L(b[2]) + "\" cy=\"" + L(b[3]) + "\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr></p:pic>");
            XmlElement made = (XmlElement)d.ImportNode(f.DocumentElement, true);
            if (old != null) old.El.ParentNode.ReplaceChild(made, old.El);
            else
            {
                XmlElement tree = OfficeXml.Path(d.DocumentElement, P, "cSld", "spTree"), ext = OfficeXml.Child(tree, P, "extLst");
                if (OfficeArgs.Bool(e, "behind")) { XmlNode at = OfficeXml.Child(tree, P, "grpSpPr"); tree.InsertAfter(made, at); } else tree.InsertBefore(made, ext);
            }
            pkg.Touch(s.Part);
            Touched.Add(s.Part);
            return "Slide " + No(s) + ": picture " + id + " at " + Cms(b[0]) + ", " + Cms(b[1]) + ", " + Cms(b[2]) + " x " + Cms(b[3]) + " cm" + (old != null ? " in place of " + (old.Name ?? "the shape") : "");
        }

        List<KeyValuePair<string, string>> Layouts()
        {
            List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>();
            foreach (OfficePackage.Rel m in pkg.Rels(pkg.Main))
                if (m.Type.EndsWith("/slideMaster", StringComparison.Ordinal) && pkg.Has(m.Part))
                    foreach (OfficePackage.Rel r in pkg.Rels(m.Part))
                        if (r.Type.EndsWith("/slideLayout", StringComparison.Ordinal) && pkg.Has(r.Part)) { XmlElement c = OfficeXml.Child(pkg.Xml(r.Part).DocumentElement, P, "cSld"); l.Add(new KeyValuePair<string, string>(c == null ? "" : c.GetAttribute("name"), r.Part)); }
            return l;
        }

        public string AddSlide(Dictionary<string, object> e)
        {
            List<KeyValuePair<string, string>> all = Layouts();
            string want = OfficeArgs.Str(e, "layout"), part = null, names = string.Join(", ", all.ConvertAll(delegate(KeyValuePair<string, string> k) { return k.Key; }).ToArray());
            if (!string.IsNullOrEmpty(want)) foreach (KeyValuePair<string, string> k in all) if (string.Equals(k.Key, want.Trim(), StringComparison.OrdinalIgnoreCase)) part = k.Value;
            if (part == null && !string.IsNullOrEmpty(want)) foreach (KeyValuePair<string, string> k in all) if (k.Key.IndexOf(want.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 && part == null) part = k.Value;
            if (part == null) throw new OfficeException("layout must be one of this deck's layouts: " + names);
            List<Slide> ss = Slides();
            int to = OfficeArgs.Int(e, "to", ss.Count + 1);
            if (to < 1 || to > ss.Count + 1) throw new OfficeException("to must be between 1 and " + (ss.Count + 1));
            StringBuilder sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><p:sld xmlns:a=\"" + A + "\" xmlns:r=\"" + R + "\" xmlns:p=\"" + P + "\"><p:cSld><p:spTree><p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr/>");
            int id = 1;
            foreach (Shape sh in Shapes(pkg.Xml(part)))
            {
                XmlElement ph = null;
                foreach (XmlElement q in OfficeXml.All(sh.El, P, "ph")) ph = q;
                if (ph == null) continue;
                string t = ph.GetAttribute("type");
                if (t == "dt" || t == "ftr" || t == "sldNum") continue;
                string x = ph.GetAttribute("idx");
                sb.Append("<p:sp><p:nvSpPr><p:cNvPr id=\"").Append(++id).Append("\" name=\"").Append(DocXml.Esc(sh.Name ?? "Placeholder " + id)).Append("\"/><p:cNvSpPr><a:spLocks noGrp=\"1\"/></p:cNvSpPr><p:nvPr><p:ph").Append(t.Length > 0 ? " type=\"" + t + "\"" : "").Append(x.Length > 0 ? " idx=\"" + x + "\"" : "").Append("/></p:nvPr></p:nvSpPr><p:spPr/><p:txBody><a:bodyPr/><a:lstStyle/><a:p/></p:txBody></p:sp>");
            }
            sb.Append("</p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sld>");
            string made = pkg.NewName("ppt/slides/slide{0}.xml");
            pkg.Put(made, sb.ToString());
            pkg.Override(made, SlideType);
            pkg.AddRel(made, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideLayout", part);
            int sid = 255;
            foreach (Slide x in ss) { int v; if (int.TryParse(x.Id.GetAttribute("id"), out v)) sid = Math.Max(sid, v); }
            string rid = pkg.AddRel(pkg.Main, SlideRel, made);
            XmlElement el = pres.CreateElement("p", "sldId", P), list = IdList(true);
            el.SetAttribute("id", (sid + 1).ToString(CultureInfo.InvariantCulture));
            OfficeXml.Attr(el, "r", "id", R, rid);
            if (to <= ss.Count) list.InsertBefore(el, ss[to - 1].Id); else list.AppendChild(el);
            if (ss.Count > 0) Section(el, ss[Math.Max(0, to - 2)].Id.GetAttribute("id"));
            pkg.Touch(pkg.Main);
            Touched.Add(made);
            foreach (string k in new[] { "title", "text" })
                if (OfficeArgs.Has(e, k)) { Dictionary<string, object> a = new Dictionary<string, object> { { "slide", (double)to }, { "shape", k == "title" ? "title" : "body" }, { "text", e[k] } }; try { Text(a); } catch (OfficeException) { if (k == "text") { a["shape"] = "subtitle"; Text(a); } else throw; } }
            return "Added slide " + to;
        }
    }
}
