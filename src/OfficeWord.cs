using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed partial class WordEdit
    {
        const string W = OfficePackage.W;
        readonly OfficePackage pkg;
        readonly XmlDocument doc;
        readonly XmlElement body;
        readonly Dictionary<string, string> styleIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> styleNames = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, XmlElement> styleEls = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
        string numberingPart;
        public readonly List<XmlElement> Touched = new List<XmlElement>();

        public WordEdit(OfficePackage p)
        {
            pkg = p;
            doc = p.Xml(p.Main);
            body = OfficeXml.Child(doc.DocumentElement, W, "body");
            if (body == null) throw new OfficeException("the document has no body");
            foreach (OfficePackage.Rel r in p.Rels(p.Main))
            {
                if (r.External || !p.Has(r.Part)) continue;
                if (r.Type.EndsWith("/styles", StringComparison.Ordinal))
                    foreach (XmlElement s in OfficeXml.All(p.Xml(r.Part), W, "style"))
                    {
                        if (s.GetAttribute("type", W) != "paragraph") continue;
                        string id = s.GetAttribute("styleId", W);
                        XmlElement n = OfficeXml.Child(s, W, "name");
                        string name = n != null ? n.GetAttribute("val", W) : id;
                        styleNames[id] = name.Length > 0 ? char.ToUpperInvariant(name[0]) + name.Substring(1) : id;
                        styleEls[id] = s;
                        if (!styleIds.ContainsKey(name)) styleIds[name] = id;
                        if (!styleIds.ContainsKey(id)) styleIds[id] = id;
                    }
                if (r.Type.EndsWith("/numbering", StringComparison.Ordinal)) numberingPart = r.Part;
            }
        }

        public void Done() { pkg.Touch(pkg.Main); }

        List<XmlElement> Blocks()
        {
            List<XmlElement> l = new List<XmlElement>();
            Flatten(body, l);
            return l;
        }

        static void Flatten(XmlElement parent, List<XmlElement> l)
        {
            foreach (XmlNode n in parent.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e == null || e.NamespaceURI != W) continue;
                if (e.LocalName == "p" || e.LocalName == "tbl") l.Add(e);
                else if (e.LocalName == "sdt") { XmlElement c = OfficeXml.Child(e, W, "sdtContent"); if (c != null) Flatten(c, l); }
                else if (e.LocalName == "customXml") Flatten(e, l);
            }
        }

        List<XmlElement> Paragraphs()
        {
            List<XmlElement> l = new List<XmlElement>();
            foreach (XmlElement b in Blocks()) if (b.LocalName == "p") l.Add(b);
            return l;
        }

        List<XmlElement> Tables() { return OfficeXml.All(body, W, "tbl"); }

        static string Text(XmlElement p)
        {
            StringBuilder sb = new StringBuilder();
            Runs(p, sb, true);
            return sb.ToString();
        }

        static void Runs(XmlNode n, StringBuilder sb, bool top)
        {
            foreach (XmlNode c in n.ChildNodes)
            {
                XmlElement e = c as XmlElement;
                if (e == null) continue;
                if (e.NamespaceURI == W)
                {
                    if (e.LocalName == "p" && !top) continue;
                    if (e.LocalName == "t") { sb.Append(e.InnerText); continue; }
                    if (e.LocalName == "tab") { sb.Append('\t'); continue; }
                    if (e.LocalName == "br" || e.LocalName == "cr") { sb.Append('\n'); continue; }
                    if (e.LocalName == "del" || e.LocalName == "instrText" || e.LocalName == "delText") continue;
                }
                Runs(e, sb, false);
            }
        }

        string StyleOf(XmlElement p)
        {
            XmlElement s = OfficeXml.Path(p, W, "pPr", "pStyle");
            if (s == null) return null;
            string id = s.GetAttribute("val", W), name;
            return styleNames.TryGetValue(id, out name) ? name : id;
        }

        static bool IsHeading(string style)
        {
            if (string.IsNullOrEmpty(style)) return false;
            string s = style.ToLowerInvariant();
            return s.StartsWith("heading", StringComparison.Ordinal) || s == "title" || s == "subtitle";
        }

        string StyleId(string name)
        {
            string id;
            if (styleIds.TryGetValue(name.Trim(), out id)) return id;
            if (styleIds.TryGetValue(name.Replace(" ", ""), out id)) return id;
            return null;
        }

        string StyleList()
        {
            List<string> l = new List<string>(styleNames.Values);
            l.Sort(StringComparer.OrdinalIgnoreCase);
            if (l.Count > 40) l = l.GetRange(0, 40);
            return string.Join(", ", l.ToArray());
        }

        int Number(XmlElement p)
        {
            List<XmlElement> ps = Paragraphs();
            return ps.IndexOf(p) + 1;
        }

        string Where(XmlElement p)
        {
            int n = Number(p);
            if (n > 0) return "¶" + n;
            XmlElement t = p;
            while (t != null && !(t.LocalName == "tbl" && t.NamespaceURI == W)) t = t.ParentNode as XmlElement;
            return t != null ? "table " + (Tables().IndexOf(t) + 1) : "a text box";
        }

        XmlElement Find(Dictionary<string, object> e, string key)
        {
            if (OfficeArgs.IsNumber(e, key))
            {
                int n = OfficeArgs.Int(e, key, 0);
                List<XmlElement> ps = Paragraphs();
                if (n < 1 || n > ps.Count) throw new OfficeException(key + ": there is no paragraph " + n + " (the document has " + ps.Count + ")");
                return ps[n - 1];
            }
            string text = OfficeArgs.Str(e, key);
            if (string.IsNullOrEmpty(text)) return null;
            List<XmlElement> all = OfficeXml.All(body, W, "p");
            foreach (StringComparison cmp in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
            {
                List<XmlElement> hits = new List<XmlElement>();
                foreach (XmlElement p in all) if (Squash(Text(p)).IndexOf(Squash(text), cmp) >= 0) hits.Add(p);
                if (hits.Count == 1) return hits[0];
                if (hits.Count > 1)
                {
                    int which = OfficeArgs.Int(e, "occurrence", 0);
                    if (which >= 1 && which <= hits.Count) return hits[which - 1];
                    List<string> at = new List<string>();
                    foreach (XmlElement h in hits) { at.Add(Where(h)); if (at.Count == 6) break; }
                    throw new OfficeException(key + ": \"" + OfficeXml.Short(text, 60) + "\" is in " + hits.Count + " paragraphs (" + string.Join(", ", at.ToArray()) + "). Use more of the text, a paragraph number, or occurrence");
                }
            }
            throw new OfficeException(key + ": no paragraph contains \"" + OfficeXml.Short(text, 60) + "\"");
        }

        static string Squash(string s) { return Regex.Replace(s, @"\s+", " "); }

        public int Count(string find, StringComparison cmp)
        {
            int n = 0;
            foreach (string part in TextParts())
                foreach (XmlElement p in OfficeXml.All(pkg.Xml(part), W, "p"))
                    n += OfficeXml.Count(OfficeXml.Text(p, W, "p", "t"), find, cmp);
            return n;
        }

        List<string> TextParts()
        {
            List<string> l = new List<string> { pkg.Main };
            foreach (OfficePackage.Rel r in pkg.Rels(pkg.Main))
            {
                if (r.External || !pkg.Has(r.Part)) continue;
                string t = r.Type.Substring(r.Type.LastIndexOf('/') + 1);
                if (t == "header" || t == "footer" || t == "footnotes" || t == "endnotes" || t == "comments") l.Add(r.Part);
            }
            return l;
        }

        public string Replace(string find, string with, bool all)
        {
            int n = Count(find, StringComparison.Ordinal);
            if (n == 0)
            {
                int loose = Count(find, StringComparison.OrdinalIgnoreCase);
                string hint = loose > 0 ? " (found " + loose + " with different capitals)" : Paragraphs().Count > 0 && FindLoose(find) ? " (it is there with a tab or line break inside: replace the parts on each side)" : "";
                throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" is not in the document" + hint);
            }
            if (n > 1 && !all) throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" is in the document " + n + " times: add more of the text around it, or set all to replace every one");
            int done = 0;
            foreach (string part in TextParts())
            {
                int before = done;
                foreach (XmlElement p in OfficeXml.All(pkg.Xml(part), W, "p"))
                {
                    int k = Track ? Tracked(p, find, with) : OfficeXml.Replace(p, W, "p", "t", find, with, true);
                    if (k > 0 && part == pkg.Main) Touched.Add(p);
                    done += k;
                }
                if (done > before) pkg.Touch(part);
            }
            return "Replaced " + done + (done == 1 ? " match" : " matches");
        }

        bool FindLoose(string find)
        {
            string f = Squash(find);
            foreach (XmlElement p in OfficeXml.All(body, W, "p")) if (Squash(Text(p)).IndexOf(f, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        public string Insert(Dictionary<string, object> e)
        {
            List<string> lines = OfficeArgs.Lines(e, "text");
            lines.RemoveAll(delegate(string s) { return s.Trim().Length == 0; });
            if (lines.Count == 0) throw new OfficeException("text is required");
            string at = (OfficeArgs.Str(e, "at") ?? "").Trim().ToLowerInvariant();
            XmlElement anchor;
            bool after;
            List<XmlElement> blocks = Blocks();
            if (OfficeArgs.Has(e, "after")) { anchor = Find(e, "after"); after = true; }
            else if (OfficeArgs.Has(e, "before")) { anchor = Find(e, "before"); after = false; }
            else if (at == "start" || at == "top" || at == "beginning") { anchor = blocks.Count > 0 ? blocks[0] : null; after = false; }
            else if (at == "end" || at == "bottom") { anchor = blocks.Count > 0 ? blocks[blocks.Count - 1] : null; after = true; }
            else throw new OfficeException("say where: after or before (text or a paragraph number), or at \"start\" or \"end\"");
            XmlElement template = anchor != null && anchor.LocalName == "p" ? anchor : Nearest(anchor);
            string style = OfficeArgs.Str(e, "style");
            string styleId = null;
            if (!string.IsNullOrEmpty(style))
            {
                styleId = StyleId(style);
                if (styleId == null) throw new OfficeException("this document has no paragraph style \"" + style + "\". Its styles: " + StyleList());
            }
            List<XmlElement> made = new List<XmlElement>();
            string newList = null;
            foreach (string raw in lines)
            {
                XmlElement p = Paragraph(raw, template, styleId, ref newList);
                made.Add(p);
            }
            XmlNode parent = anchor != null ? anchor.ParentNode : body;
            if (anchor == null)
            {
                XmlElement sect = OfficeXml.Child(body, W, "sectPr");
                foreach (XmlElement p in made) body.InsertBefore(p, sect);
            }
            else if (after)
            {
                XmlNode refNode = anchor;
                foreach (XmlElement p in made) { parent.InsertAfter(p, refNode); refNode = p; }
            }
            else foreach (XmlElement p in made) parent.InsertBefore(p, anchor);
            if (Track) foreach (XmlElement p in made) AsNew(p);
            Touched.AddRange(made);
            int first = Number(made[0]);
            return "Inserted " + made.Count + (made.Count == 1 ? " paragraph" : " paragraphs") + (first > 0 ? " at ¶" + first : "");
        }

        XmlElement Nearest(XmlElement block)
        {
            List<XmlElement> ps = Paragraphs();
            if (block == null) return ps.Count > 0 ? ps[ps.Count - 1] : null;
            List<XmlElement> blocks = Blocks();
            int i = blocks.IndexOf(block);
            for (int k = i; k >= 0; k--) if (blocks[k].LocalName == "p") return blocks[k];
            for (int k = i; k < blocks.Count; k++) if (blocks[k].LocalName == "p") return blocks[k];
            return null;
        }

        XmlElement Paragraph(string raw, XmlElement template, string styleId, ref string newList)
        {
            string line = raw.TrimEnd();
            XmlElement model = null;
            string forced = styleId;
            bool numbered = false;
            string prefix = "";
            if (styleId == null)
            {
                Match h = Regex.Match(line, @"^(#{1,6})\s+(.*)$");
                Match b = Regex.Match(line, @"^\s*[-*•]\s+(.*)$");
                Match n = Regex.Match(line, @"^\s*(\d+)[.)]\s+(.*)$");
                if (h.Success)
                {
                    int level = h.Groups[1].Value.Length;
                    line = h.Groups[2].Value;
                    forced = StyleId("heading " + level) ?? StyleId("Heading" + level);
                    if (forced == null) line = "**" + line + "**";
                }
                else if (b.Success)
                {
                    line = b.Groups[1].Value;
                    model = ListModel(template, true);
                    if (model == null) { forced = StyleId("List Bullet"); if (forced == null) prefix = "• "; }
                }
                else if (n.Success && template != null && (ListKind(template) == 2 || ListModel(template, false) != null || StyleId("List Number") != null))
                {
                    line = n.Groups[2].Value;
                    numbered = true;
                    model = ListModel(template, false);
                    if (model == null) { forced = StyleId("List Number"); if (forced == null) { prefix = n.Groups[1].Value + ". "; numbered = false; } }
                }
                else
                {
                    model = template;
                    if (model != null && IsHeading(StyleOf(model))) model = Following(model);
                    if (model != null && ListKind(model) != 0 && ListKind(template) == 0) model = null;
                }
            }
            XmlElement p = doc.CreateElement("w", "p", W);
            XmlElement rPr = null;
            if (forced != null)
            {
                XmlElement pPr = doc.CreateElement("w", "pPr", W);
                XmlElement ps = doc.CreateElement("w", "pStyle", W);
                OfficeXml.Attr(ps, "w", "val", W, forced);
                pPr.AppendChild(ps);
                p.AppendChild(pPr);
                if (numbered && ListKind(template) != 2) Fresh(pPr, p, ref newList);
            }
            else if (model != null)
            {
                XmlElement mp = OfficeXml.Child(model, W, "pPr");
                if (mp != null)
                {
                    XmlElement pPr = (XmlElement)mp.CloneNode(true);
                    foreach (string drop in new[] { "sectPr", "pPrChange" })
                    {
                        XmlElement d = OfficeXml.Child(pPr, W, drop);
                        if (d != null) pPr.RemoveChild(d);
                    }
                    if (numbered && model != template && ListKind(template) != 2) Fresh(pPr, model, ref newList);
                    p.AppendChild(pPr);
                }
                foreach (XmlElement r in OfficeXml.All(model, W, "r"))
                    if (OfficeXml.Child(r, W, "t") != null)
                    {
                        XmlElement rp = OfficeXml.Child(r, W, "rPr");
                        if (rp != null)
                        {
                            rPr = (XmlElement)rp.CloneNode(true);
                            XmlElement ch = OfficeXml.Child(rPr, W, "rPrChange");
                            if (ch != null) rPr.RemoveChild(ch);
                        }
                        break;
                    }
            }
            AddRuns(p, prefix + line, rPr);
            return p;
        }

        void AddRuns(XmlElement p, string line, XmlElement rPr)
        {
            foreach (KeyValuePair<string, int> seg in OfficeXml.Inline(line))
            {
                XmlElement r = doc.CreateElement("w", "r", W);
                XmlElement props = rPr != null ? (XmlElement)rPr.CloneNode(true) : null;
                if (seg.Value != 0)
                {
                    if (props == null) props = doc.CreateElement("w", "rPr", W);
                    if ((seg.Value & 2) != 0 && OfficeXml.Child(props, W, "i") == null) props.InsertBefore(doc.CreateElement("w", "i", W), Before(props, "i"));
                    if ((seg.Value & 1) != 0 && OfficeXml.Child(props, W, "b") == null) props.InsertBefore(doc.CreateElement("w", "b", W), Before(props, "b"));
                }
                if (props != null) r.AppendChild(props);
                XmlElement t = doc.CreateElement("w", "t", W);
                t.InnerText = seg.Key;
                OfficeXml.Attr(t, "xml", "space", OfficePackage.XmlNs, "preserve");
                r.AppendChild(t);
                p.AppendChild(r);
            }
        }

        static readonly string[] RunOrder = { "rStyle", "rFonts", "b", "bCs", "i", "iCs", "caps", "smallCaps", "strike", "dstrike", "outline", "shadow", "emboss", "imprint", "noProof", "snapToGrid", "vanish", "webHidden", "color", "spacing", "w", "kern", "position", "sz", "szCs", "highlight", "u", "effect", "bdr", "shd", "fitText", "vertAlign", "rtl", "cs", "em", "lang", "eastAsianLayout", "specVanish", "oMath" };

        static XmlNode Before(XmlElement rPr, string local)
        {
            int mine = Array.IndexOf(RunOrder, local);
            foreach (XmlNode n in rPr.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e == null) continue;
                int at = Array.IndexOf(RunOrder, e.LocalName);
                if (at < 0 || at > mine) return e;
            }
            return null;
        }

        void Fresh(XmlElement pPr, XmlElement model, ref string newList)
        {
            string ilvl;
            string numId = NumId(model, out ilvl);
            if (numId == null) return;
            if (newList == null) newList = Restart(numId);
            if (newList == null) return;
            XmlElement numPr = OfficeXml.Child(pPr, W, "numPr");
            if (numPr == null)
            {
                numPr = doc.CreateElement("w", "numPr", W);
                XmlElement ps = OfficeXml.Child(pPr, W, "pStyle");
                XmlNode after = ps;
                foreach (string k in new[] { "keepNext", "keepLines", "pageBreakBefore", "framePr", "widowControl" }) { XmlElement x = OfficeXml.Child(pPr, W, k); if (x != null) after = x; }
                if (after != null) pPr.InsertAfter(numPr, after); else pPr.PrependChild(numPr);
            }
            numPr.RemoveAll();
            XmlElement lv = doc.CreateElement("w", "ilvl", W);
            OfficeXml.Attr(lv, "w", "val", W, ilvl);
            numPr.AppendChild(lv);
            XmlElement id = doc.CreateElement("w", "numId", W);
            OfficeXml.Attr(id, "w", "val", W, newList);
            numPr.AppendChild(id);
        }

        XmlElement Following(XmlElement p)
        {
            List<XmlElement> ps = Paragraphs();
            int i = ps.IndexOf(p);
            for (int k = i + 1; k >= 1 && k < ps.Count; k++)
            {
                string s = StyleOf(ps[k]);
                if (!IsHeading(s) && ListKind(ps[k]) == 0 && Text(ps[k]).Trim().Length > 0) return ps[k];
            }
            return null;
        }

        int ListKind(XmlElement p)
        {
            string ilvl;
            string numId = NumId(p, out ilvl);
            if (numId == null) return 0;
            string fmt = Format(numId, ilvl);
            if (fmt == null || fmt == "none") return 0;
            return fmt == "bullet" ? 1 : 2;
        }

        string NumId(XmlElement p, out string ilvl)
        {
            ilvl = "0";
            if (p == null) return null;
            XmlElement numPr = OfficeXml.Path(p, W, "pPr", "numPr");
            XmlElement lv = numPr != null ? OfficeXml.Child(numPr, W, "ilvl") : null;
            XmlElement id = numPr != null ? OfficeXml.Child(numPr, W, "numId") : null;
            if (lv != null) ilvl = lv.GetAttribute("val", W);
            if (id != null) return id.GetAttribute("val", W);
            XmlElement ps = OfficeXml.Path(p, W, "pPr", "pStyle");
            string sid = ps != null ? ps.GetAttribute("val", W) : null;
            for (int depth = 0; sid != null && depth < 10; depth++)
            {
                XmlElement st;
                if (!styleEls.TryGetValue(sid, out st)) break;
                XmlElement snum = OfficeXml.Path(st, W, "pPr", "numPr");
                if (snum != null)
                {
                    XmlElement sl = OfficeXml.Child(snum, W, "ilvl"), si = OfficeXml.Child(snum, W, "numId");
                    if (lv == null && sl != null) ilvl = sl.GetAttribute("val", W);
                    if (si != null) return si.GetAttribute("val", W);
                }
                XmlElement based = OfficeXml.Child(st, W, "basedOn");
                sid = based != null ? based.GetAttribute("val", W) : null;
            }
            return null;
        }

        string Format(string numId, string ilvl)
        {
            if (numberingPart == null || !pkg.Has(numberingPart) || numId == "0") return null;
            XmlDocument nd = pkg.Xml(numberingPart);
            string abs = null;
            foreach (XmlElement n in OfficeXml.Children(nd.DocumentElement, W, "num"))
                if (n.GetAttribute("numId", W) == numId)
                {
                    XmlElement a = OfficeXml.Child(n, W, "abstractNumId");
                    if (a != null) abs = a.GetAttribute("val", W);
                }
            if (abs == null) return null;
            foreach (XmlElement a in OfficeXml.Children(nd.DocumentElement, W, "abstractNum"))
                if (a.GetAttribute("abstractNumId", W) == abs)
                    foreach (XmlElement l in OfficeXml.Children(a, W, "lvl"))
                        if (l.GetAttribute("ilvl", W) == ilvl)
                        {
                            XmlElement f = OfficeXml.Child(l, W, "numFmt");
                            return f != null ? f.GetAttribute("val", W) : "decimal";
                        }
            return null;
        }

        XmlElement ListModel(XmlElement template, bool bullet)
        {
            int want = bullet ? 1 : 2;
            if (ListKind(template) == want) return template;
            foreach (XmlElement p in Paragraphs()) if (ListKind(p) == want) return p;
            return null;
        }

        string Restart(string numId)
        {
            if (numberingPart == null) return null;
            XmlDocument nd = pkg.Xml(numberingPart);
            string abs = null;
            int maxNum = 0, maxAbs = -1;
            XmlElement lastNum = null, lastAbs = null, absEl = null;
            foreach (XmlElement n in OfficeXml.Children(nd.DocumentElement, W, "num"))
            {
                int id;
                if (int.TryParse(n.GetAttribute("numId", W), out id)) maxNum = Math.Max(maxNum, id);
                if (n.GetAttribute("numId", W) == numId) { XmlElement a = OfficeXml.Child(n, W, "abstractNumId"); if (a != null) abs = a.GetAttribute("val", W); }
                lastNum = n;
            }
            foreach (XmlElement a in OfficeXml.Children(nd.DocumentElement, W, "abstractNum"))
            {
                int id;
                if (int.TryParse(a.GetAttribute("abstractNumId", W), out id)) maxAbs = Math.Max(maxAbs, id);
                if (a.GetAttribute("abstractNumId", W) == abs) absEl = a;
                lastAbs = a;
            }
            if (absEl == null) return null;
            XmlElement copy = (XmlElement)absEl.CloneNode(true);
            string newAbs = (maxAbs + 1).ToString(CultureInfo.InvariantCulture);
            OfficeXml.Attr(copy, "w", "abstractNumId", W, newAbs);
            foreach (string drop in new[] { "nsid", "styleLink", "numStyleLink", "tmpl" })
            {
                XmlElement d = OfficeXml.Child(copy, W, drop);
                if (d != null) copy.RemoveChild(d);
            }
            XmlElement nsid = nd.CreateElement("w", "nsid", W);
            OfficeXml.Attr(nsid, "w", "val", W, new Random().Next(0x10000000, int.MaxValue).ToString("X8", CultureInfo.InvariantCulture));
            XmlElement mlt = OfficeXml.Child(copy, W, "multiLevelType");
            copy.InsertBefore(nsid, mlt ?? copy.FirstChild);
            foreach (XmlElement lvl in OfficeXml.Children(copy, W, "lvl"))
            {
                XmlElement ps = OfficeXml.Child(lvl, W, "pStyle");
                if (ps != null) lvl.RemoveChild(ps);
            }
            nd.DocumentElement.InsertAfter(copy, lastAbs);
            string nid = (maxNum + 1).ToString(CultureInfo.InvariantCulture);
            XmlElement num = nd.CreateElement("w", "num", W);
            OfficeXml.Attr(num, "w", "numId", W, nid);
            XmlElement an = nd.CreateElement("w", "abstractNumId", W);
            OfficeXml.Attr(an, "w", "val", W, newAbs);
            num.AppendChild(an);
            if (lastNum != null) nd.DocumentElement.InsertAfter(num, lastNum);
            else nd.DocumentElement.AppendChild(num);
            pkg.Touch(numberingPart);
            return nid;
        }

        public string Delete(Dictionary<string, object> e)
        {
            if (OfficeArgs.Has(e, "table") && !OfficeArgs.Has(e, "find") && !OfficeArgs.Has(e, "paragraph"))
            {
                if (Track) throw new OfficeException("a whole table can't be deleted as a tracked change here; leave track out for that");
                XmlElement t = Table(e);
                XmlNode parent = t.ParentNode;
                parent.RemoveChild(t);
                Keep(parent);
                return "Deleted the table";
            }
            XmlElement start = OfficeArgs.Has(e, "paragraph") ? Find(e, "paragraph") : Find(e, "find");
            if (start == null) throw new OfficeException("say what to delete: find (text in the paragraph), paragraph (its number) or table");
            List<XmlElement> blocks = Blocks();
            int i = blocks.IndexOf(start);
            if (i < 0)
            {
                if (OfficeArgs.Has(e, "through")) throw new OfficeException("through works for paragraphs outside tables; delete table rows with the table op");
                XmlNode parent = start.ParentNode;
                if (Track) { AsGone(start); Touched.Add(start); return "Marked 1 paragraph as deleted"; }
                parent.RemoveChild(start);
                Keep(parent);
                XmlNode up = parent;
                while (up != null && !(up is XmlElement && up.LocalName == "tbl")) up = up.ParentNode;
                if (up != null) Touched.Add((XmlElement)up);
                return "Deleted 1 paragraph";
            }
            int j = i;
            if (OfficeArgs.Has(e, "through"))
            {
                XmlElement end = Find(e, "through");
                j = blocks.IndexOf(end);
                if (j < 0)
                {
                    XmlElement t = end;
                    while (t != null && blocks.IndexOf(t) < 0) t = t.ParentNode as XmlElement;
                    j = t != null ? blocks.IndexOf(t) : -1;
                }
                if (j < i) throw new OfficeException("through must come after the first paragraph");
            }
            int paras = 0, tables = 0;
            int from = Number(blocks[i]);
            if (Track)
            {
                for (int k = i; k <= j; k++) { if (blocks[k].LocalName != "p") throw new OfficeException("a table lies in between, and that can't be deleted as a tracked change here"); AsGone(blocks[k]); Touched.Add(blocks[k]); }
                return "Marked " + (j - i + 1) + (j == i ? " paragraph" : " paragraphs") + " as deleted";
            }
            if (i > 0) Touched.Add(blocks[i - 1]);
            else if (j + 1 < blocks.Count) Touched.Add(blocks[j + 1]);
            for (int k = i; k <= j; k++)
            {
                XmlElement b = blocks[k];
                XmlElement keepSect = b.LocalName == "p" ? OfficeXml.Path(b, W, "pPr", "sectPr") : null;
                if (keepSect != null && k < blocks.Count - 1)
                {
                    XmlElement next = blocks[k + 1];
                    if (k == j && next.LocalName == "p")
                    {
                        XmlElement np = OfficeXml.Ensure(next, "w", "pPr", W, true);
                        if (OfficeXml.Child(np, W, "sectPr") == null) np.AppendChild(keepSect);
                    }
                }
                if (b.LocalName == "p") paras++; else tables++;
                XmlNode parent = b.ParentNode;
                parent.RemoveChild(b);
                Keep(parent);
            }
            if (Paragraphs().Count == 0 && OfficeXml.All(body, W, "tbl").Count == 0)
                body.InsertBefore(doc.CreateElement("w", "p", W), OfficeXml.Child(body, W, "sectPr"));
            string what = paras + (paras == 1 ? " paragraph" : " paragraphs") + (tables > 0 ? " and " + tables + (tables == 1 ? " table" : " tables") : "");
            return "Deleted " + what + (from > 0 ? " from ¶" + from : "");
        }

        void Keep(XmlNode parent)
        {
            XmlElement pe = parent as XmlElement;
            if (pe == null || pe.NamespaceURI != W) return;
            if ((pe.LocalName == "tc" || pe.LocalName == "txbxContent" || pe.LocalName == "sdtContent") && OfficeXml.Children(pe, W, "p").Count == 0 && OfficeXml.Children(pe, W, "tbl").Count == 0)
                pe.AppendChild(doc.CreateElement("w", "p", W));
        }

        XmlElement Table(Dictionary<string, object> e)
        {
            List<XmlElement> ts = Tables();
            if (ts.Count == 0) throw new OfficeException("the document has no tables");
            if (OfficeArgs.IsNumber(e, "table"))
            {
                int n = OfficeArgs.Int(e, "table", 0);
                if (n < 1 || n > ts.Count) throw new OfficeException("there is no table " + n + " (the document has " + ts.Count + ")");
                return ts[n - 1];
            }
            string text = OfficeArgs.Str(e, "table") ?? OfficeArgs.Str(e, "find");
            if (string.IsNullOrEmpty(text)) { if (ts.Count == 1) return ts[0]; throw new OfficeException("say which table: its number or text in it"); }
            foreach (XmlElement t in ts)
                if (Squash(Text(t)).IndexOf(Squash(text), StringComparison.OrdinalIgnoreCase) >= 0) return t;
            throw new OfficeException("no table contains \"" + OfficeXml.Short(text, 60) + "\"");
        }

        static List<XmlElement> Rows(XmlElement tbl) { return OfficeXml.Children(tbl, W, "tr"); }
        static List<XmlElement> Cells(XmlElement tr) { return OfficeXml.Children(tr, W, "tc"); }

        public string TableEdit(Dictionary<string, object> e)
        {
            if (Track) throw new OfficeException("table rows and cells can't be changed as tracked changes here. Use replace for words inside a cell, or leave track out");
            XmlElement tbl = Table(e);
            List<XmlElement> rows = Rows(tbl);
            List<string> said = new List<string>();
            List<object> sets = OfficeArgs.List(e, "set");
            if (sets != null)
            {
                int n = 0;
                foreach (object o in sets)
                {
                    List<object> s = o as List<object>;
                    if (s == null || s.Count < 3) throw new OfficeException("set takes [row, column, \"text\"] items, counted from 1");
                    int r = ToInt(s[0]), c = ToInt(s[1]);
                    if (r < 1 || r > rows.Count) throw new OfficeException("set: there is no row " + r + " (the table has " + rows.Count + ")");
                    List<XmlElement> cells = Cells(rows[r - 1]);
                    if (c < 1 || c > cells.Count) throw new OfficeException("set: row " + r + " has no column " + c + " (it has " + cells.Count + ")");
                    SetCell(cells[c - 1], Convert.ToString(s[2], CultureInfo.InvariantCulture) ?? "");
                    n++;
                }
                said.Add("set " + n + (n == 1 ? " cell" : " cells"));
            }
            List<object> add = OfficeArgs.List(e, "add_rows");
            if (add != null && add.Count > 0)
            {
                int afterRow = OfficeArgs.Has(e, "before_row") ? OfficeArgs.Int(e, "before_row", 1) - 1 : OfficeArgs.Int(e, "after_row", rows.Count);
                if (afterRow < 0 || afterRow > rows.Count) throw new OfficeException("after_row must be between 0 and " + rows.Count);
                XmlElement template = rows[Math.Max(0, Math.Min(rows.Count - 1, afterRow == 1 && rows.Count > 1 ? 1 : afterRow - 1))];
                if (afterRow == 0 && rows.Count > 1) template = rows[1];
                XmlNode refNode = afterRow == 0 ? null : rows[afterRow - 1];
                foreach (object o in add)
                {
                    List<object> vals = o as List<object> ?? new List<object> { o };
                    XmlElement row = (XmlElement)template.CloneNode(true);
                    XmlElement trPr = OfficeXml.Child(row, W, "trPr");
                    if (trPr != null) { XmlElement th = OfficeXml.Child(trPr, W, "tblHeader"); if (th != null) trPr.RemoveChild(th); }
                    List<XmlElement> cells = Cells(row);
                    if (vals.Count > cells.Count) throw new OfficeException("add_rows: a row has " + vals.Count + " values but the table has " + cells.Count + " columns");
                    for (int c = 0; c < cells.Count; c++)
                    {
                        XmlElement vm = OfficeXml.Path(cells[c], W, "tcPr", "vMerge");
                        if (vm != null) vm.ParentNode.RemoveChild(vm);
                        SetCell(cells[c], c < vals.Count && vals[c] != null ? Convert.ToString(vals[c], CultureInfo.InvariantCulture) : "");
                    }
                    if (refNode == null) tbl.InsertBefore(row, rows[0]);
                    else tbl.InsertAfter(row, refNode);
                    refNode = row;
                }
                said.Add("added " + add.Count + (add.Count == 1 ? " row" : " rows"));
            }
            List<object> del = OfficeArgs.List(e, "delete_rows");
            if (del != null && del.Count > 0)
            {
                List<XmlElement> gone = new List<XmlElement>();
                foreach (object o in del)
                {
                    int r = ToInt(o);
                    if (r < 1 || r > rows.Count) throw new OfficeException("delete_rows: there is no row " + r);
                    if (!gone.Contains(rows[r - 1])) gone.Add(rows[r - 1]);
                }
                foreach (XmlElement g in gone) tbl.RemoveChild(g);
                said.Add("deleted " + gone.Count + (gone.Count == 1 ? " row" : " rows"));
            }
            if (said.Count == 0) throw new OfficeException("the table op needs set, add_rows or delete_rows");
            Touched.Add(tbl);
            return "Table " + (Tables().IndexOf(tbl) + 1) + ": " + string.Join(", ", said.ToArray());
        }

        static int ToInt(object o)
        {
            double d;
            if (o is double) return (int)Math.Round((double)o);
            if (o is long) return (int)(long)o;
            if (o is int) return (int)o;
            return o != null && double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? (int)Math.Round(d) : -1;
        }

        void SetCell(XmlElement tc, string text)
        {
            List<XmlElement> paras = OfficeXml.Children(tc, W, "p");
            XmlElement first = paras.Count > 0 ? paras[0] : null;
            XmlElement rPr = null;
            foreach (XmlElement r in OfficeXml.All(tc, W, "r"))
                if (OfficeXml.Child(r, W, "t") != null) { XmlElement rp = OfficeXml.Child(r, W, "rPr"); if (rp != null) rPr = (XmlElement)rp.CloneNode(true); break; }
            if (first == null)
            {
                first = doc.CreateElement("w", "p", W);
                tc.AppendChild(first);
            }
            for (int i = 1; i < paras.Count; i++) tc.RemoveChild(paras[i]);
            foreach (XmlElement t in OfficeXml.Children(tc, W, "tbl")) tc.RemoveChild(t);
            XmlElement pPr = OfficeXml.Child(first, W, "pPr");
            if (rPr == null && pPr != null) { XmlElement mark = OfficeXml.Child(pPr, W, "rPr"); if (mark != null) { rPr = doc.CreateElement("w", "rPr", W); foreach (XmlNode c in mark.ChildNodes) if (c is XmlElement && ((XmlElement)c).LocalName != "rPrChange") rPr.AppendChild(c.CloneNode(true)); } }
            List<XmlNode> drop = new List<XmlNode>();
            foreach (XmlNode c in first.ChildNodes) if (!(c is XmlElement && ((XmlElement)c).LocalName == "pPr")) drop.Add(c);
            foreach (XmlNode c in drop) first.RemoveChild(c);
            string[] lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
            XmlElement cur = first;
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    XmlElement np = doc.CreateElement("w", "p", W);
                    if (pPr != null) np.AppendChild(pPr.CloneNode(true));
                    tc.InsertAfter(np, cur);
                    cur = np;
                }
                if (lines[i].Length > 0) AddRuns(cur, lines[i], rPr);
            }
        }

        public List<string> Charts()
        {
            List<string> l = new List<string>();
            foreach (XmlElement c in OfficeXml.All(doc, OfficePackage.C, "chart"))
            {
                string id = c.GetAttribute("id", OfficePackage.R);
                OfficePackage.Rel r = pkg.RelById(pkg.Main, id);
                if (r != null && !r.External && pkg.Has(r.Part)) l.Add(r.Part);
            }
            return l;
        }

        public string ChartData(Dictionary<string, object> e)
        {
            List<string> charts = Charts();
            if (charts.Count == 0) throw new OfficeException("the document has no charts");
            int n = OfficeArgs.Int(e, "chart", 1);
            if (n < 1 || n > charts.Count) throw new OfficeException("there is no chart " + n + " (the document has " + charts.Count + ")");
            string said = ChartEdit.Update(pkg, charts[n - 1], e);
            int k = 0;
            foreach (XmlElement c in OfficeXml.All(doc, OfficePackage.C, "chart"))
            {
                OfficePackage.Rel r = pkg.RelById(pkg.Main, c.GetAttribute("id", OfficePackage.R));
                if (r == null || r.External || !pkg.Has(r.Part)) continue;
                if (++k != n) continue;
                XmlNode p = c;
                while (p != null && !(p is XmlElement && p.LocalName == "p" && p.NamespaceURI == W)) p = p.ParentNode;
                if (p != null) Touched.Add((XmlElement)p);
            }
            return "Chart " + n + ": " + said;
        }

        public string Inspect(int from, HashSet<XmlElement> only)
        {
            StringBuilder sb = new StringBuilder();
            List<XmlElement> blocks = Blocks();
            List<XmlElement> ps = Paragraphs();
            List<XmlElement> tables = Tables();
            int pics = OfficeXml.All(body, "http://schemas.openxmlformats.org/drawingml/2006/picture", "pic").Count;
            List<string> charts = Charts();
            if (only == null)
            {
                sb.Append("Word document: ").Append(ps.Count).Append(ps.Count == 1 ? " paragraph" : " paragraphs");
                if (tables.Count > 0) sb.Append(", ").Append(tables.Count).Append(tables.Count == 1 ? " table" : " tables");
                if (charts.Count > 0) sb.Append(", ").Append(charts.Count).Append(charts.Count == 1 ? " chart" : " charts");
                if (pics > 0) sb.Append(", ").Append(pics).Append(pics == 1 ? " picture" : " pictures");
                sb.Append(". Paragraph numbers (¶) and table numbers work as anchors in edits.\n");
            }
            int shown = 0, chartNo = 0;
            int lastShown = -2;
            for (int bi = 0; bi < blocks.Count; bi++)
            {
                XmlElement b = blocks[bi];
                if (only != null && !Near(blocks, bi, only)) continue;
                if (only != null && lastShown >= 0 && bi > lastShown + 1) sb.Append("  …\n");
                lastShown = bi;
                if (b.LocalName == "p")
                {
                    int n = ps.IndexOf(b) + 1;
                    if (n < from) continue;
                    if (shown >= 300 || sb.Length > 12000) { sb.Append("… more from ¶").Append(n).Append(": call again with from=").Append(n).Append('\n'); break; }
                    string style = StyleOf(b);
                    string t = Text(b);
                    int ch = OfficeXml.All(b, OfficePackage.C, "chart").Count;
                    sb.Append('¶').Append(n).Append(' ');
                    if (!string.IsNullOrEmpty(style) && !string.Equals(style, "Normal", StringComparison.OrdinalIgnoreCase)) sb.Append('[').Append(style).Append("] ");
                    int lk = ListKind(b);
                    if (lk == 1) sb.Append("• "); else if (lk == 2) sb.Append("# ");
                    sb.Append(OfficeXml.Short(t, 300));
                    for (int k = 0; k < ch; k++) { chartNo++; sb.Append(" [chart ").Append(chartNo).Append(": ").Append(chartNo - 1 < charts.Count ? ChartEdit.Describe(pkg, charts[chartNo - 1]) : "").Append(']'); }
                    if (OfficeXml.All(b, "http://schemas.openxmlformats.org/drawingml/2006/picture", "pic").Count > 0) sb.Append(" [picture]");
                    if (OfficeXml.Path(b, W, "pPr", "sectPr") != null) sb.Append(" [section break]");
                    sb.Append('\n');
                    shown++;
                }
                else
                {
                    int tn = tables.IndexOf(b) + 1;
                    List<XmlElement> rows = Rows(b);
                    int cols = 0;
                    foreach (XmlElement r in rows) cols = Math.Max(cols, Cells(r).Count);
                    sb.Append("Table ").Append(tn).Append(": ").Append(rows.Count).Append(rows.Count == 1 ? " row" : " rows").Append(" x ").Append(cols).Append(cols == 1 ? " column\n" : " columns\n");
                    for (int r = 0; r < rows.Count; r++)
                    {
                        if (r == 25 && rows.Count > 30) { sb.Append("  … ").Append(rows.Count - 30).Append(" more rows\n"); r = rows.Count - 5; }
                        List<string> cells = new List<string>();
                        foreach (XmlElement c in Cells(rows[r])) cells.Add(OfficeXml.Short(Text(c), 60));
                        sb.Append("  ").Append(r + 1).Append(": ").Append(string.Join(" | ", cells.ToArray())).Append('\n');
                    }
                    shown += Math.Min(rows.Count, 30);
                }
            }
            if (only == null)
            {
                foreach (string part in TextParts())
                {
                    if (part == pkg.Main) continue;
                    string name = Regex.Replace(part.Substring(part.LastIndexOf('/') + 1).Replace(".xml", ""), @"\d+$", "");
                    StringBuilder t = new StringBuilder();
                    foreach (XmlElement p in OfficeXml.All(pkg.Xml(part), W, "p")) { string s = Text(p).Trim(); if (s.Length > 0) { if (t.Length > 0) t.Append(" / "); t.Append(s); } }
                    if (t.Length > 0) sb.Append(char.ToUpperInvariant(name[0])).Append(name.Substring(1)).Append(": ").Append(OfficeXml.Short(t.ToString(), 200)).Append('\n');
                }
            }
            return sb.ToString();
        }

        bool Near(List<XmlElement> blocks, int i, HashSet<XmlElement> only)
        {
            for (int k = Math.Max(0, i - 1); k <= Math.Min(blocks.Count - 1, i + 1); k++)
            {
                XmlElement b = blocks[k];
                if (only.Contains(b)) return true;
                foreach (XmlElement t in only)
                {
                    XmlNode n = t;
                    while (n != null && n != body) { if (n == b) return true; n = n.ParentNode; }
                }
            }
            return false;
        }
    }
}
