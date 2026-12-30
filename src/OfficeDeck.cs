using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed partial class DeckEdit
    {
        const string P = OfficePackage.P, A = OfficePackage.A, R = OfficePackage.R, C = OfficePackage.C;
        const string P14 = "http://schemas.microsoft.com/office/powerpoint/2010/main";
        const string SlideRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide";
        const string SlideType = "application/vnd.openxmlformats-officedocument.presentationml.slide+xml";
        readonly OfficePackage pkg;
        readonly XmlDocument pres;
        public readonly HashSet<string> Touched = new HashSet<string>(StringComparer.Ordinal);

        public DeckEdit(OfficePackage p)
        {
            pkg = p;
            pres = p.Xml(p.Main);
        }

        sealed class Slide
        {
            public XmlElement Id;
            public string Rid, Part;
        }

        XmlElement IdList(bool create)
        {
            XmlElement l = OfficeXml.Child(pres.DocumentElement, P, "sldIdLst");
            if (l == null && create)
            {
                l = pres.CreateElement("p", "sldIdLst", P);
                XmlElement master = OfficeXml.Child(pres.DocumentElement, P, "sldMasterIdLst");
                XmlElement notes = OfficeXml.Child(pres.DocumentElement, P, "notesMasterIdLst");
                XmlElement after = notes ?? master;
                if (after != null) pres.DocumentElement.InsertAfter(l, after); else pres.DocumentElement.PrependChild(l);
            }
            return l;
        }

        List<Slide> Slides()
        {
            List<Slide> l = new List<Slide>();
            XmlElement list = IdList(false);
            if (list == null) return l;
            foreach (XmlElement s in OfficeXml.Children(list, P, "sldId"))
            {
                string rid = s.GetAttribute("id", R);
                OfficePackage.Rel r = pkg.RelById(pkg.Main, rid);
                if (r == null || r.External || !pkg.Has(r.Part)) continue;
                l.Add(new Slide { Id = s, Rid = rid, Part = r.Part });
            }
            return l;
        }

        public List<int> Places(HashSet<string> parts)
        {
            List<int> l = new List<int>();
            List<Slide> ss = Slides();
            for (int i = 0; i < ss.Count; i++) if (parts.Contains(ss[i].Part)) l.Add(i);
            return l;
        }

        Slide Pick(Dictionary<string, object> e, string key)
        {
            List<Slide> ss = Slides();
            if (!OfficeArgs.Has(e, key)) throw new OfficeException(key + " (a slide number) is required");
            int n = OfficeArgs.Int(e, key, 0);
            if (n < 1 || n > ss.Count) throw new OfficeException("there is no slide " + n + " (the deck has " + ss.Count + ")");
            return ss[n - 1];
        }

        sealed class Shape
        {
            public XmlElement El;
            public string Id, Name, Ph, Kind;
            public XmlElement Body;
        }

        static List<Shape> Shapes(XmlDocument slide)
        {
            List<Shape> l = new List<Shape>();
            XmlElement tree = OfficeXml.Path(slide.DocumentElement, P, "cSld", "spTree");
            if (tree != null) Walk(tree, l);
            return l;
        }

        static void Walk(XmlElement tree, List<Shape> l)
        {
            foreach (XmlNode n in tree.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e == null) continue;
                if (e.NamespaceURI == P && e.LocalName == "grpSp") { Walk(e, l); continue; }
                if (e.LocalName == "AlternateContent")
                {
                    foreach (XmlNode c in e.ChildNodes) { XmlElement ce = c as XmlElement; if (ce != null) { Walk(ce, l); break; } }
                    continue;
                }
                if (e.NamespaceURI != P || (e.LocalName != "sp" && e.LocalName != "graphicFrame" && e.LocalName != "pic")) continue;
                Shape s = new Shape { El = e, Kind = e.LocalName };
                foreach (XmlNode c in e.ChildNodes)
                {
                    XmlElement nv = c as XmlElement;
                    if (nv == null || !nv.LocalName.StartsWith("nv", StringComparison.Ordinal)) continue;
                    XmlElement c1 = OfficeXml.Child(nv, P, "cNvPr");
                    if (c1 != null) { s.Id = c1.GetAttribute("id"); s.Name = c1.GetAttribute("name"); }
                    XmlElement ph = OfficeXml.Path(nv, P, "nvPr", "ph");
                    if (ph != null) s.Ph = ph.GetAttribute("type").Length > 0 ? ph.GetAttribute("type") : "body";
                }
                s.Body = OfficeXml.Child(e, P, "txBody");
                if (e.LocalName == "graphicFrame")
                {
                    if (OfficeXml.All(e, A, "tbl").Count > 0) s.Kind = "table";
                    else if (OfficeXml.All(e, C, "chart").Count > 0) s.Kind = "chart";
                }
                l.Add(s);
            }
        }

        static string ShapeText(Shape s)
        {
            if (s.Body == null) return "";
            List<string> lines = new List<string>();
            foreach (XmlElement p in OfficeXml.Children(s.Body, A, "p")) lines.Add(OfficeXml.Text(p, A, "p", "t"));
            return string.Join("\n", lines.ToArray()).Trim('\n');
        }

        static void Listed(XmlNode n, StringBuilder sb)
        {
            foreach (XmlNode c in n.ChildNodes)
            {
                if (c.NodeType != XmlNodeType.Element) continue;
                if (c.LocalName == "br") sb.Append('\u21b5');
                else if (c.LocalName == "t") sb.Append(c.InnerText);
                else if (c.LocalName == "r" || c.LocalName == "fld") Listed(c, sb);
            }
        }

        static string Listed(Shape s)
        {
            if (s.Body == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (XmlElement p in OfficeXml.Children(s.Body, A, "p")) { if (sb.Length > 0) sb.Append('\n'); Listed(p, sb); }
            return sb.ToString().Trim('\n');
        }

        static bool Holds(Shape s, string find)
        {
            return ShapeText(s).IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0 || Listed(s).Replace('\u21b5', ' ').IndexOf(find.Replace('\u21b5', ' '), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public int Count(string find, StringComparison cmp, int slide)
        {
            int n = 0, k = 0;
            foreach (Slide s in Slides())
            {
                k++;
                if (slide > 0 && k != slide) continue;
                foreach (XmlElement p in OfficeXml.All(pkg.Xml(s.Part), A, "p")) n += OfficeXml.Count(OfficeXml.Text(p, A, "p", "t"), find, cmp);
            }
            return n;
        }

        public string Replace(string find, string with, bool all, int slide)
        {
            if (with.IndexOf('\n') >= 0) throw new OfficeException("with can't hold a line break in a slide; use the text op to set a shape's lines");
            int n = Count(find, StringComparison.Ordinal, slide);
            if (n == 0)
            {
                int loose = Count(find, StringComparison.OrdinalIgnoreCase, slide), at = 0;
                foreach (Slide s in Slides())
                {
                    at++;
                    if (slide > 0 && at != slide) continue;
                    foreach (Shape sh in Shapes(pkg.Xml(s.Part))) if (loose == 0 && Holds(sh, find)) throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" stands on slide " + at + " with a line break in it (\u21b5): replace the words before and after the break on their own, or set the lines of shape " + sh.Id + " with the text op");
                }
                throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" is not on " + (slide > 0 ? "slide " + slide : "any slide") + (loose > 0 ? " (found " + loose + " with different capitals)" : ""));
            }
            if (n > 1 && !all) throw new OfficeException("\"" + OfficeXml.Short(find, 60) + "\" appears " + n + " times: add more of the text around it, give slide, or set all to replace every one");
            int done = 0, k = 0;
            foreach (Slide s in Slides())
            {
                k++;
                if (slide > 0 && k != slide) continue;
                int before = done;
                foreach (XmlElement p in OfficeXml.All(pkg.Xml(s.Part), A, "p")) done += OfficeXml.Replace(p, A, "p", "t", find, with, false);
                if (done > before) { pkg.Touch(s.Part); Touched.Add(s.Part); }
            }
            return "Replaced " + done + (done == 1 ? " match" : " matches");
        }

        Shape FindShape(Slide s, Dictionary<string, object> e)
        {
            XmlDocument d = pkg.Xml(s.Part);
            List<Shape> shapes = Shapes(d);
            int no = Slides().FindIndex(delegate(Slide x) { return x.Part == s.Part; }) + 1;
            string want = OfficeArgs.Str(e, "shape");
            if (!string.IsNullOrEmpty(want))
            {
                string w = want.Trim();
                foreach (Shape sh in shapes) if (sh.Id == w || string.Equals(sh.Name, w, StringComparison.OrdinalIgnoreCase)) return sh;
                string ph = w.ToLowerInvariant();
                if (ph == "subtitle") ph = "subtitle";
                foreach (Shape sh in shapes)
                {
                    if (sh.Ph == null) continue;
                    string t = sh.Ph.ToLowerInvariant();
                    if (t == ph || (ph == "title" && t == "ctrtitle") || (ph == "body" && (t == "obj" || t == "body")) || (ph == "content" && (t == "obj" || t == "body"))) return sh;
                }
                throw new OfficeException("slide " + no + " has no shape \"" + w + "\". Its shapes: " + List(shapes));
            }
            string find = OfficeArgs.Str(e, "find");
            if (!string.IsNullOrEmpty(find))
            {
                List<Shape> hits = new List<Shape>();
                foreach (Shape sh in shapes) if (Holds(sh, find)) hits.Add(sh);
                if (hits.Count == 1) return hits[0];
                if (hits.Count > 1) throw new OfficeException("\"" + OfficeXml.Short(find, 50) + "\" is in " + hits.Count + " shapes on slide " + no + ": give shape (its id or name). Shapes: " + List(hits));
                throw new OfficeException("no shape on slide " + no + " contains \"" + OfficeXml.Short(find, 50) + "\". Its shapes: " + List(shapes));
            }
            throw new OfficeException("say which shape: shape (id, name, or title/subtitle/body) or find (text in it)");
        }

        static string List(List<Shape> shapes)
        {
            List<string> l = new List<string>();
            foreach (Shape s in shapes) l.Add("[" + s.Id + "] " + s.Name + (s.Ph != null ? " (" + s.Ph + ")" : ""));
            return l.Count == 0 ? "none" : string.Join(", ", l.ToArray());
        }

        public string Text(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            Shape sh = FindShape(s, e);
            if (sh.Kind == "table" || sh.Kind == "chart") throw new OfficeException("shape " + sh.Id + " is a " + sh.Kind + (sh.Kind == "chart" ? ": use chart_data" : ": use replace with slide"));
            if (!OfficeArgs.Has(e, "text") && !(OfficeArgs.Str(e, "text") == "")) throw new OfficeException("text is required");
            List<string> lines = OfficeArgs.Lines(e, "text");
            XmlDocument d = pkg.Xml(s.Part);
            XmlElement body = sh.Body;
            if (body == null)
            {
                body = d.CreateElement("p", "txBody", P);
                body.AppendChild(d.CreateElement("a", "bodyPr", A));
                body.AppendChild(d.CreateElement("a", "lstStyle", A));
                sh.El.AppendChild(body);
            }
            List<XmlElement> paras = OfficeXml.Children(body, A, "p");
            bool bulleted = sh.Ph == "body" || sh.Ph == "obj";
            foreach (XmlElement p in paras) if (OfficeXml.All(p, A, "buChar").Count > 0 || OfficeXml.All(p, A, "buAutoNum").Count > 0) bulleted = true;
            List<XmlElement> made = new List<XmlElement>();
            for (int k = 0; k < lines.Count; k++)
            {
                string line = lines[k].Replace("\t", "    ");
                int spaces = 0;
                while (spaces < line.Length && line[spaces] == ' ') spaces++;
                int lvl = Math.Min(8, spaces / 2);
                line = line.Substring(spaces).TrimEnd();
                if (bulleted) line = Regex.Replace(line, @"^[-*•]\s+", "");
                XmlElement tpl = null;
                foreach (XmlElement p in paras) if (Level(p) == lvl) { tpl = p; break; }
                if (tpl == null && paras.Count > 0) tpl = paras[Math.Min(k, paras.Count - 1)];
                XmlElement np = d.CreateElement("a", "p", A);
                XmlElement pPr = tpl != null ? OfficeXml.Child(tpl, A, "pPr") : null;
                if (pPr != null) pPr = (XmlElement)pPr.CloneNode(true);
                if (lvl > 0 || (pPr != null && pPr.HasAttribute("lvl")))
                {
                    if (pPr == null) pPr = d.CreateElement("a", "pPr", A);
                    if (lvl > 0) pPr.SetAttribute("lvl", lvl.ToString(CultureInfo.InvariantCulture)); else pPr.RemoveAttribute("lvl");
                }
                if (pPr != null) np.AppendChild(pPr);
                XmlElement rPr = null;
                if (tpl != null)
                {
                    XmlElement r0 = null;
                    foreach (XmlElement r in OfficeXml.Children(tpl, A, "r")) { r0 = r; break; }
                    XmlElement src = r0 != null ? OfficeXml.Child(r0, A, "rPr") : OfficeXml.Child(tpl, A, "endParaRPr");
                    if (src != null)
                    {
                        rPr = d.CreateElement("a", "rPr", A);
                        foreach (XmlAttribute at in src.Attributes) rPr.SetAttribute(at.Name, at.NamespaceURI, at.Value);
                        foreach (XmlNode c in src.ChildNodes) rPr.AppendChild(c.CloneNode(true));
                    }
                }
                if (line.Length > 0)
                    foreach (KeyValuePair<string, int> seg in OfficeXml.Inline(line))
                    {
                        XmlElement r = d.CreateElement("a", "r", A);
                        XmlElement rp = rPr != null ? (XmlElement)rPr.CloneNode(true) : d.CreateElement("a", "rPr", A);
                        if (!rp.HasAttribute("lang")) rp.SetAttribute("lang", "en-US");
                        if ((seg.Value & 1) != 0) rp.SetAttribute("b", "1");
                        if ((seg.Value & 2) != 0) rp.SetAttribute("i", "1");
                        r.AppendChild(rp);
                        XmlElement t = d.CreateElement("a", "t", A);
                        t.InnerText = seg.Key;
                        r.AppendChild(t);
                        np.AppendChild(r);
                    }
                XmlElement end = tpl != null ? OfficeXml.Child(tpl, A, "endParaRPr") : null;
                if (end != null) np.AppendChild(end.CloneNode(true));
                else if (rPr != null)
                {
                    XmlElement ep = d.CreateElement("a", "endParaRPr", A);
                    foreach (XmlAttribute at in rPr.Attributes) ep.SetAttribute(at.Name, at.NamespaceURI, at.Value);
                    np.AppendChild(ep);
                }
                made.Add(np);
            }
            if (made.Count == 0) made.Add(d.CreateElement("a", "p", A));
            foreach (XmlElement p in paras) body.RemoveChild(p);
            foreach (XmlElement p in made) body.AppendChild(p);
            XmlElement norm = OfficeXml.All(body, A, "normAutofit").Count > 0 ? OfficeXml.All(body, A, "normAutofit")[0] : null;
            if (norm != null) { norm.RemoveAttribute("fontScale"); norm.RemoveAttribute("lnSpcReduction"); }
            pkg.Touch(s.Part);
            Touched.Add(s.Part);
            return "Slide " + No(s) + ", " + (sh.Name ?? "shape") + ": " + lines.Count + (lines.Count == 1 ? " line" : " lines");
        }

        static int Level(XmlElement p)
        {
            XmlElement pPr = OfficeXml.Child(p, A, "pPr");
            int l;
            return pPr != null && int.TryParse(pPr.GetAttribute("lvl"), out l) ? l : 0;
        }

        int No(Slide s) { return Slides().FindIndex(delegate(Slide x) { return x.Part == s.Part; }) + 1; }

        public string Duplicate(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            List<Slide> all = Slides();
            int to = OfficeArgs.Int(e, "to", No(s) + 1);
            if (to < 1 || to > all.Count + 1) throw new OfficeException("to must be between 1 and " + (all.Count + 1));
            string part = pkg.NewName("ppt/slides/slide{0}.xml");
            pkg.Put(part, pkg.Bytes(s.Part));
            pkg.Override(part, SlideType);
            foreach (OfficePackage.Rel r in pkg.Rels(s.Part))
            {
                if (r.Type.EndsWith("/notesSlide", StringComparison.Ordinal)) continue;
                string target = r.Part;
                if (!r.External && r.Type.EndsWith("/chart", StringComparison.Ordinal) && pkg.Has(r.Part)) target = CopyChart(r.Part);
                if (r.External) AddExternal(part, r);
                else AddRel(part, r.Id, r.Type, target);
            }
            int id = 255;
            foreach (Slide x in all) { int v; if (int.TryParse(x.Id.GetAttribute("id"), out v)) id = Math.Max(id, v); }
            id++;
            string rid = pkg.AddRel(pkg.Main, SlideRel, part);
            XmlElement el = pres.CreateElement("p", "sldId", P);
            el.SetAttribute("id", id.ToString(CultureInfo.InvariantCulture));
            OfficeXml.Attr(el, "r", "id", R, rid);
            XmlElement list = IdList(true);
            if (to <= all.Count) list.InsertBefore(el, all[to - 1].Id); else list.AppendChild(el);
            Section(el, s.Id.GetAttribute("id"));
            pkg.Touch(pkg.Main);
            Touched.Add(part);
            return "Copied slide " + No(s) + " to slide " + to;
        }

        void AddRel(string part, string id, string type, string target)
        {
            string rp = OfficePackage.RelsPath(part);
            if (!pkg.Has(rp)) pkg.Put(rp, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<Relationships xmlns=\"" + OfficePackage.PR + "\"></Relationships>");
            XmlDocument d = pkg.Xml(rp);
            XmlElement rel = d.CreateElement("Relationship", OfficePackage.PR);
            rel.SetAttribute("Id", id);
            rel.SetAttribute("Type", type);
            rel.SetAttribute("Target", OfficePackage.Relative(part, target));
            d.DocumentElement.AppendChild(rel);
            pkg.Touch(rp);
        }

        void AddExternal(string part, OfficePackage.Rel r)
        {
            string rp = OfficePackage.RelsPath(part);
            if (!pkg.Has(rp)) pkg.Put(rp, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<Relationships xmlns=\"" + OfficePackage.PR + "\"></Relationships>");
            XmlDocument d = pkg.Xml(rp);
            XmlElement rel = d.CreateElement("Relationship", OfficePackage.PR);
            rel.SetAttribute("Id", r.Id);
            rel.SetAttribute("Type", r.Type);
            rel.SetAttribute("Target", r.Target);
            rel.SetAttribute("TargetMode", "External");
            d.DocumentElement.AppendChild(rel);
            pkg.Touch(rp);
        }

        string CopyChart(string chart)
        {
            string copy = pkg.CopyPart(chart, "ppt/charts/chart{0}.xml");
            foreach (OfficePackage.Rel r in pkg.Rels(chart))
            {
                if (r.External) { AddExternal(copy, r); continue; }
                string target = r.Part;
                if (r.Type.EndsWith("/package", StringComparison.Ordinal) && pkg.Has(r.Part))
                {
                    string ext = System.IO.Path.GetExtension(r.Part);
                    target = pkg.NewName("ppt/embeddings/Microsoft_Excel_Worksheet{0}" + ext);
                    pkg.Put(target, pkg.Bytes(r.Part));
                    pkg.Default(ext.TrimStart('.'), OfficeChart.XlsxType);
                }
                else if ((r.Type.EndsWith("/chartStyle", StringComparison.Ordinal) || r.Type.EndsWith("/chartColorStyle", StringComparison.Ordinal)) && pkg.Has(r.Part))
                    target = pkg.CopyPart(r.Part, r.Part.Substring(0, r.Part.LastIndexOf('/') + 1) + (r.Type.EndsWith("/chartStyle", StringComparison.Ordinal) ? "style" : "colors") + "{0}.xml");
                AddRel(copy, r.Id, r.Type, target);
            }
            return copy;
        }

        public string DeleteSlide(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            int no = No(s);
            string id = s.Id.GetAttribute("id");
            s.Id.ParentNode.RemoveChild(s.Id);
            pkg.RemoveRel(pkg.Main, s.Rid);
            foreach (XmlElement x in OfficeXml.All(pres, P14, "sldId"))
                if (x.GetAttribute("id") == id) x.ParentNode.RemoveChild(x);
            foreach (XmlElement x in OfficeXml.All(pres, P, "sld"))
                if (x.GetAttribute("id", R) == s.Rid) x.ParentNode.RemoveChild(x);
            foreach (OfficePackage.Rel r in pkg.Rels(s.Part))
            {
                if (r.External || !pkg.Has(r.Part)) continue;
                if (r.Type.EndsWith("/notesSlide", StringComparison.Ordinal)) pkg.Remove(r.Part);
                else if (r.Type.EndsWith("/chart", StringComparison.Ordinal))
                {
                    foreach (OfficePackage.Rel cr in pkg.Rels(r.Part)) if (!cr.External && pkg.Has(cr.Part) && !cr.Type.EndsWith("/image", StringComparison.Ordinal)) pkg.Remove(cr.Part);
                    pkg.Remove(r.Part);
                }
            }
            pkg.Remove(s.Part);
            pkg.Touch(pkg.Main);
            return "Deleted slide " + no;
        }

        public string Move(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            List<Slide> all = Slides();
            int from = No(s);
            int to = OfficeArgs.Int(e, "to", 0);
            if (to < 1 || to > all.Count) throw new OfficeException("to must be a slide number from 1 to " + all.Count);
            if (to == from) return "Slide " + from + " is already there";
            XmlElement list = s.Id.ParentNode as XmlElement;
            list.RemoveChild(s.Id);
            all.RemoveAt(from - 1);
            if (to - 1 < all.Count) list.InsertBefore(s.Id, all[to - 1].Id); else list.AppendChild(s.Id);
            string id = s.Id.GetAttribute("id");
            XmlElement prev = to >= 2 ? all[to - 2].Id : null;
            foreach (XmlElement x in OfficeXml.All(pres, P14, "sldId"))
                if (x.GetAttribute("id") == id) x.ParentNode.RemoveChild(x);
            if (prev != null) Section(s.Id, prev.GetAttribute("id"), true);
            else
            {
                List<XmlElement> lists = OfficeXml.All(pres, P14, "sldIdLst");
                if (lists.Count > 0)
                {
                    XmlElement nx = pres.CreateElement("p14", "sldId", P14);
                    nx.SetAttribute("id", id);
                    lists[0].PrependChild(nx);
                }
            }
            pkg.Touch(pkg.Main);
            Touched.Add(s.Part);
            return "Moved slide " + from + " to " + to;
        }

        void Section(XmlElement el, string nearId) { Section(el, nearId, true); }

        void Section(XmlElement el, string nearId, bool after)
        {
            foreach (XmlElement x in OfficeXml.All(pres, P14, "sldId"))
                if (x.GetAttribute("id") == nearId)
                {
                    XmlElement nx = pres.CreateElement("p14", "sldId", P14);
                    nx.SetAttribute("id", el.GetAttribute("id"));
                    if (after) x.ParentNode.InsertAfter(nx, x); else x.ParentNode.InsertBefore(nx, x);
                    return;
                }
        }

        List<string> SlideCharts(Slide s)
        {
            List<string> l = new List<string>();
            foreach (XmlElement c in OfficeXml.All(pkg.Xml(s.Part), C, "chart"))
            {
                OfficePackage.Rel r = pkg.RelById(s.Part, c.GetAttribute("id", R));
                if (r != null && !r.External && pkg.Has(r.Part)) l.Add(r.Part);
            }
            return l;
        }

        public string ChartData(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            List<string> charts = SlideCharts(s);
            if (charts.Count == 0) throw new OfficeException("slide " + No(s) + " has no charts");
            int n = OfficeArgs.Int(e, "chart", 1);
            if (n < 1 || n > charts.Count) throw new OfficeException("slide " + No(s) + " has " + charts.Count + (charts.Count == 1 ? " chart" : " charts"));
            Touched.Add(s.Part);
            return "Slide " + No(s) + " chart " + n + ": " + ChartEdit.Update(pkg, charts[n - 1], e);
        }

        public string Notes(Dictionary<string, object> e)
        {
            Slide s = Pick(e, "slide");
            foreach (OfficePackage.Rel r in pkg.Rels(s.Part))
                if (!r.External && r.Type.EndsWith("/notesSlide", StringComparison.Ordinal) && pkg.Has(r.Part))
                {
                    XmlDocument d = pkg.Xml(r.Part);
                    foreach (Shape sh in Shapes(d))
                        if (sh.Ph == "body" && sh.Body != null)
                        {
                            List<string> lines = OfficeArgs.Lines(e, "text");
                            List<XmlElement> paras = OfficeXml.Children(sh.Body, A, "p");
                            foreach (XmlElement p in paras) sh.Body.RemoveChild(p);
                            foreach (string line in lines)
                            {
                                XmlElement p = d.CreateElement("a", "p", A);
                                if (line.Length > 0)
                                {
                                    XmlElement run = d.CreateElement("a", "r", A);
                                    XmlElement rp = d.CreateElement("a", "rPr", A);
                                    rp.SetAttribute("lang", "en-US");
                                    run.AppendChild(rp);
                                    XmlElement t = d.CreateElement("a", "t", A);
                                    t.InnerText = line;
                                    run.AppendChild(t);
                                    p.AppendChild(run);
                                }
                                sh.Body.AppendChild(p);
                            }
                            if (lines.Count == 0) sh.Body.AppendChild(d.CreateElement("a", "p", A));
                            pkg.Touch(r.Part);
                            Touched.Add(s.Part);
                            return "Slide " + No(s) + ": notes set";
                        }
                }
            throw new OfficeException("slide " + No(s) + " has no speaker notes page to write into");
        }

        public string Inspect(HashSet<string> only)
        {
            StringBuilder sb = new StringBuilder();
            List<Slide> ss = Slides();
            if (only == null)
            {
                sb.Append("PowerPoint deck: ").Append(ss.Count).Append(ss.Count == 1 ? " slide" : " slides");
                XmlElement size = OfficeXml.Child(pres.DocumentElement, P, "sldSz");
                long cx, cy;
                if (size != null && long.TryParse(size.GetAttribute("cx"), out cx) && long.TryParse(size.GetAttribute("cy"), out cy) && cy > 0)
                    sb.Append(", ").Append((cx / 360000.0).ToString("0.#", CultureInfo.InvariantCulture)).Append(" x ").Append((cy / 360000.0).ToString("0.#", CultureInfo.InvariantCulture)).Append(" cm");
                sb.Append(". Shapes are shown as [id] name (placeholder): text.\n");
            }
            for (int i = 0; i < ss.Count; i++)
            {
                Slide s = ss[i];
                if (only != null && !only.Contains(s.Part)) continue;
                if (sb.Length > 14000) { sb.Append("… ").Append(ss.Count - i).Append(" more slides\n"); break; }
                XmlDocument d = pkg.Xml(s.Part);
                string layout = "";
                foreach (OfficePackage.Rel r in pkg.Rels(s.Part))
                    if (!r.External && r.Type.EndsWith("/slideLayout", StringComparison.Ordinal) && pkg.Has(r.Part))
                    {
                        XmlElement cs = OfficeXml.Child(pkg.Xml(r.Part).DocumentElement, P, "cSld");
                        if (cs != null) layout = cs.GetAttribute("name");
                    }
                sb.Append("Slide ").Append(i + 1);
                if (layout.Length > 0) sb.Append(" (").Append(layout).Append(')');
                if (s.Id.GetAttribute("show") == "0") sb.Append(" [hidden]");
                sb.Append('\n');
                List<string> charts = SlideCharts(s);
                int ci = 0;
                foreach (Shape sh in Shapes(d))
                {
                    sb.Append("  [").Append(sh.Id).Append("] ").Append(sh.Name);
                    if (sh.Ph != null) sb.Append(" (").Append(sh.Ph).Append(')');
                    if (sh.Kind == "chart") { ci++; sb.Append(": chart ").Append(ci).Append(", ").Append(ci <= charts.Count ? ChartEdit.Describe(pkg, charts[ci - 1]) : ""); }
                    else if (sh.Kind == "table")
                    {
                        List<XmlElement> rows = OfficeXml.All(sh.El, A, "tr");
                        sb.Append(": table, ").Append(rows.Count).Append(" rows");
                        int shown = 0;
                        foreach (XmlElement tr in rows)
                        {
                            List<string> cells = new List<string>();
                            foreach (XmlElement tc in OfficeXml.Children(tr, A, "tc"))
                            {
                                StringBuilder ct = new StringBuilder();
                                foreach (XmlElement p in OfficeXml.All(tc, A, "p")) { if (ct.Length > 0) ct.Append(' '); ct.Append(OfficeXml.Text(p, A, "p", "t")); }
                                cells.Add(OfficeXml.Short(ct.ToString(), 40));
                            }
                            sb.Append("\n    ").Append(string.Join(" | ", cells.ToArray()));
                            if (++shown == 12) { sb.Append("\n    …"); break; }
                        }
                    }
                    else if (sh.Kind == "pic") sb.Append(": picture");
                    else
                    {
                        string t = Listed(sh);
                        if (t.Length > 0) sb.Append(": ").Append(OfficeXml.Short(t.Replace("\n", " / "), 400));
                    }
                    sb.Append('\n');
                }
                foreach (OfficePackage.Rel r in pkg.Rels(s.Part))
                    if (!r.External && r.Type.EndsWith("/notesSlide", StringComparison.Ordinal) && pkg.Has(r.Part))
                        foreach (Shape sh in Shapes(pkg.Xml(r.Part)))
                            if (sh.Ph == "body") { string t = Listed(sh); if (t.Trim().Length > 0) sb.Append("  Notes: ").Append(OfficeXml.Short(t.Replace("\n", " / "), 300)).Append('\n'); }
            }
            return sb.ToString();
        }
    }
}
