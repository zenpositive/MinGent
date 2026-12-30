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
    class OfficeException : Exception
    {
        public OfficeException(string message) : base(message) { }
    }

    sealed class OfficePackage
    {
        public const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        public const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        public const string P = "http://schemas.openxmlformats.org/presentationml/2006/main";
        public const string S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        public const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        public const string PR = "http://schemas.openxmlformats.org/package/2006/relationships";
        public const string CT = "http://schemas.openxmlformats.org/package/2006/content-types";
        public const string C = "http://schemas.openxmlformats.org/drawingml/2006/chart";
        public const string XDR = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        public const string XmlNs = "http://www.w3.org/XML/1998/namespace";
        const long MostBytes = 400L * 1024 * 1024;

        readonly List<string> order = new List<string>();
        readonly Dictionary<string, byte[]> bytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        readonly Dictionary<string, XmlDocument> docs = new Dictionary<string, XmlDocument>(StringComparer.Ordinal);
        readonly HashSet<string> dirty = new HashSet<string>(StringComparer.Ordinal);
        public readonly string Main;

        public OfficePackage(byte[] data)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(data))
                using (ZipArchive z = new ZipArchive(ms, ZipArchiveMode.Read))
                {
                    long total = 0;
                    foreach (ZipArchiveEntry e in z.Entries)
                    {
                        if (e.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                        total += e.Length;
                        if (total > MostBytes) throw new OfficeException("the file is too big to edit (over 400 MB unpacked)");
                        using (Stream s = e.Open())
                        using (MemoryStream m = new MemoryStream())
                        {
                            s.CopyTo(m);
                            if (!bytes.ContainsKey(e.FullName)) order.Add(e.FullName);
                            bytes[e.FullName] = m.ToArray();
                        }
                    }
                }
            }
            catch (InvalidDataException) { throw new OfficeException("the file is not a valid Office file (it may be password protected or an old .doc/.xls/.ppt)"); }
            if (!Has("[Content_Types].xml")) throw new OfficeException("the file is not a valid Office file");
            foreach (Rel r in Rels(""))
                if (r.Type.EndsWith("/officeDocument", StringComparison.Ordinal)) Main = r.Part;
            if (Main == null || !Has(Main)) throw new OfficeException("the file has no main document part");
        }

        public bool Has(string part) { return part != null && bytes.ContainsKey(part); }
        public IEnumerable<string> Parts { get { return order; } }

        static XmlReaderSettings Safe()
        {
            XmlReaderSettings st = new XmlReaderSettings();
            st.DtdProcessing = DtdProcessing.Prohibit;
            st.XmlResolver = null;
            st.MaxCharactersFromEntities = 0;
            return st;
        }

        public XmlDocument Xml(string part)
        {
            XmlDocument d;
            if (docs.TryGetValue(part, out d)) return d;
            byte[] b;
            if (!bytes.TryGetValue(part, out b)) throw new OfficeException("the file has no part " + part);
            d = new XmlDocument();
            d.PreserveWhitespace = true;
            d.XmlResolver = null;
            try
            {
                using (MemoryStream ms = new MemoryStream(b))
                using (XmlReader r = XmlReader.Create(ms, Safe()))
                    d.Load(r);
            }
            catch (XmlException e) { throw new OfficeException("the part " + part + " is damaged: " + e.Message); }
            docs[part] = d;
            return d;
        }

        public void Touch(string part) { if (docs.ContainsKey(part)) dirty.Add(part); }

        public void Put(string part, byte[] data)
        {
            if (!bytes.ContainsKey(part)) order.Add(part);
            bytes[part] = data;
            docs.Remove(part);
            dirty.Remove(part);
        }

        public void Put(string part, string xml) { Put(part, new UTF8Encoding(false).GetBytes(xml)); }

        public byte[] Bytes(string part)
        {
            if (dirty.Contains(part)) return Serialize(docs[part]);
            byte[] b;
            return bytes.TryGetValue(part, out b) ? b : null;
        }

        public void Remove(string part)
        {
            if (!bytes.Remove(part)) return;
            order.Remove(part);
            docs.Remove(part);
            dirty.Remove(part);
            string rp = RelsPath(part);
            if (bytes.Remove(rp)) { order.Remove(rp); docs.Remove(rp); dirty.Remove(rp); }
            DropOverride(part);
        }

        public byte[] Save()
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (ZipArchive z = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    List<string> names = new List<string>(order);
                    names.Remove("[Content_Types].xml");
                    names.Insert(0, "[Content_Types].xml");
                    foreach (string n in names)
                    {
                        byte[] b = Bytes(n);
                        bool stored = n.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase);
                        ZipArchiveEntry e = z.CreateEntry(n, stored ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
                        e.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                        using (Stream s = e.Open()) s.Write(b, 0, b.Length);
                    }
                }
                return ms.ToArray();
            }
        }

        static byte[] Serialize(XmlDocument d)
        {
            XmlWriterSettings st = new XmlWriterSettings();
            st.Encoding = new UTF8Encoding(false);
            st.Indent = false;
            st.NewLineHandling = NewLineHandling.None;
            using (MemoryStream ms = new MemoryStream())
            {
                using (XmlWriter w = XmlWriter.Create(ms, st)) d.Save(w);
                return ms.ToArray();
            }
        }

        public sealed class Rel
        {
            public string Id, Type, Target, Part;
            public bool External;
        }

        public static string RelsPath(string part)
        {
            int i = part.LastIndexOf('/');
            return (i < 0 ? "" : part.Substring(0, i + 1)) + "_rels/" + part.Substring(i + 1) + ".rels";
        }

        public static string Resolve(string fromPart, string target)
        {
            if (string.IsNullOrEmpty(target)) return null;
            target = Uri.UnescapeDataString(target.Split('#')[0]);
            List<string> segs = new List<string>();
            if (!target.StartsWith("/", StringComparison.Ordinal))
            {
                int i = fromPart.LastIndexOf('/');
                if (i > 0) segs.AddRange(fromPart.Substring(0, i).Split('/'));
            }
            foreach (string s in target.Split('/'))
            {
                if (s.Length == 0 || s == ".") continue;
                if (s == "..") { if (segs.Count > 0) segs.RemoveAt(segs.Count - 1); }
                else segs.Add(s);
            }
            return string.Join("/", segs.ToArray());
        }

        public static string Relative(string fromPart, string toPart)
        {
            string[] a = fromPart.Split('/'), b = toPart.Split('/');
            int common = 0;
            while (common < a.Length - 1 && common < b.Length - 1 && a[common] == b[common]) common++;
            StringBuilder sb = new StringBuilder();
            for (int i = common; i < a.Length - 1; i++) sb.Append("../");
            for (int i = common; i < b.Length; i++) { if (i > common) sb.Append('/'); sb.Append(b[i]); }
            return sb.ToString();
        }

        public List<Rel> Rels(string part)
        {
            List<Rel> l = new List<Rel>();
            string rp = part.Length == 0 ? "_rels/.rels" : RelsPath(part);
            if (!Has(rp)) return l;
            foreach (XmlNode n in Xml(rp).DocumentElement.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e == null || e.LocalName != "Relationship") continue;
                Rel r = new Rel { Id = e.GetAttribute("Id"), Type = e.GetAttribute("Type"), Target = e.GetAttribute("Target") };
                r.External = e.GetAttribute("TargetMode") == "External";
                if (!r.External) r.Part = Resolve(part.Length == 0 ? "x" : part, r.Target);
                l.Add(r);
            }
            return l;
        }

        public Rel RelById(string part, string id)
        {
            foreach (Rel r in Rels(part)) if (r.Id == id) return r;
            return null;
        }

        public List<Rel> RelsOfType(string part, string typeEnd)
        {
            List<Rel> l = new List<Rel>();
            foreach (Rel r in Rels(part)) if (r.Type.EndsWith(typeEnd, StringComparison.Ordinal)) l.Add(r);
            return l;
        }

        public string AddRel(string part, string type, string targetPart)
        {
            string rp = RelsPath(part);
            if (!Has(rp)) Put(rp, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<Relationships xmlns=\"" + PR + "\"></Relationships>");
            XmlDocument d = Xml(rp);
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            foreach (XmlNode n in d.DocumentElement.ChildNodes) { XmlElement e = n as XmlElement; if (e != null) used.Add(e.GetAttribute("Id")); }
            int k = used.Count + 1;
            while (used.Contains("rId" + k)) k++;
            string id = "rId" + k.ToString(CultureInfo.InvariantCulture);
            XmlElement rel = d.CreateElement("Relationship", PR);
            rel.SetAttribute("Id", id);
            rel.SetAttribute("Type", type);
            rel.SetAttribute("Target", Relative(part, targetPart));
            d.DocumentElement.AppendChild(rel);
            Touch(rp);
            return id;
        }

        public void RemoveRel(string part, string id)
        {
            string rp = RelsPath(part);
            if (!Has(rp)) return;
            XmlDocument d = Xml(rp);
            foreach (XmlNode n in d.DocumentElement.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.GetAttribute("Id") == id) { d.DocumentElement.RemoveChild(e); Touch(rp); return; }
            }
        }

        public void Override(string part, string contentType)
        {
            XmlDocument d = Xml("[Content_Types].xml");
            string name = "/" + part;
            foreach (XmlNode n in d.DocumentElement.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.LocalName == "Override" && string.Equals(e.GetAttribute("PartName"), name, StringComparison.OrdinalIgnoreCase))
                {
                    e.SetAttribute("ContentType", contentType);
                    Touch("[Content_Types].xml");
                    return;
                }
            }
            XmlElement o = d.CreateElement("Override", CT);
            o.SetAttribute("PartName", name);
            o.SetAttribute("ContentType", contentType);
            d.DocumentElement.AppendChild(o);
            Touch("[Content_Types].xml");
        }

        public string ContentType(string part)
        {
            XmlDocument d = Xml("[Content_Types].xml");
            string name = "/" + part, ext = Path.GetExtension(part).TrimStart('.');
            string def = null;
            foreach (XmlNode n in d.DocumentElement.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e == null) continue;
                if (e.LocalName == "Override" && string.Equals(e.GetAttribute("PartName"), name, StringComparison.OrdinalIgnoreCase)) return e.GetAttribute("ContentType");
                if (e.LocalName == "Default" && string.Equals(e.GetAttribute("Extension"), ext, StringComparison.OrdinalIgnoreCase)) def = e.GetAttribute("ContentType");
            }
            return def;
        }

        public void DropOverride(string part)
        {
            if (!Has("[Content_Types].xml")) return;
            XmlDocument d = Xml("[Content_Types].xml");
            string name = "/" + part;
            foreach (XmlNode n in d.DocumentElement.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.LocalName == "Override" && string.Equals(e.GetAttribute("PartName"), name, StringComparison.OrdinalIgnoreCase))
                {
                    d.DocumentElement.RemoveChild(e);
                    Touch("[Content_Types].xml");
                    return;
                }
            }
        }

        public void Default(string ext, string contentType)
        {
            XmlDocument d = Xml("[Content_Types].xml");
            foreach (XmlNode n in d.DocumentElement.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.LocalName == "Default" && string.Equals(e.GetAttribute("Extension"), ext, StringComparison.OrdinalIgnoreCase)) return;
            }
            XmlElement o = d.CreateElement("Default", CT);
            o.SetAttribute("Extension", ext);
            o.SetAttribute("ContentType", contentType);
            d.DocumentElement.InsertBefore(o, d.DocumentElement.FirstChild);
            Touch("[Content_Types].xml");
        }

        public string NewName(string pattern)
        {
            for (int k = 1; ; k++)
            {
                string n = string.Format(CultureInfo.InvariantCulture, pattern, k);
                if (!Has(n)) return n;
            }
        }

        public string CopyPart(string part, string pattern)
        {
            string n = NewName(pattern);
            Put(n, Bytes(part));
            string ct = ContentType(part);
            if (ct != null) Override(n, ct);
            return n;
        }
    }

    static class OfficeXml
    {
        public static XmlElement Child(XmlNode n, string ns, string local)
        {
            if (n == null) return null;
            foreach (XmlNode c in n.ChildNodes)
            {
                XmlElement e = c as XmlElement;
                if (e != null && e.LocalName == local && e.NamespaceURI == ns) return e;
            }
            return null;
        }

        public static List<XmlElement> Children(XmlNode n, string ns, string local)
        {
            List<XmlElement> l = new List<XmlElement>();
            if (n == null) return l;
            foreach (XmlNode c in n.ChildNodes)
            {
                XmlElement e = c as XmlElement;
                if (e != null && e.LocalName == local && e.NamespaceURI == ns) l.Add(e);
            }
            return l;
        }

        public static List<XmlElement> All(XmlNode n, string ns, string local)
        {
            List<XmlElement> l = new List<XmlElement>();
            XmlElement root = n as XmlElement ?? (n is XmlDocument ? ((XmlDocument)n).DocumentElement : null);
            if (root == null) return l;
            foreach (XmlNode c in root.GetElementsByTagName(local, ns)) l.Add((XmlElement)c);
            return l;
        }

        public static XmlElement Path(XmlNode n, string ns, params string[] locals)
        {
            XmlNode cur = n;
            foreach (string l in locals)
            {
                cur = Child(cur, ns, l);
                if (cur == null) return null;
            }
            return (XmlElement)cur;
        }

        public static XmlElement Make(XmlDocument d, string prefix, string local, string ns)
        {
            return d.CreateElement(prefix, local, ns);
        }

        public static XmlElement Ensure(XmlElement parent, string prefix, string local, string ns, bool first)
        {
            XmlElement e = Child(parent, ns, local);
            if (e != null) return e;
            e = parent.OwnerDocument.CreateElement(prefix, local, ns);
            if (first) parent.InsertBefore(e, parent.FirstChild);
            else parent.AppendChild(e);
            return e;
        }

        public static void Attr(XmlElement e, string prefix, string local, string ns, string value)
        {
            XmlAttribute a = e.OwnerDocument.CreateAttribute(prefix, local, ns);
            a.Value = value;
            e.SetAttributeNode(a);
        }

        public static string AttrNs(XmlElement e, string local, string ns)
        {
            return e == null ? "" : e.GetAttribute(local, ns);
        }

        public static void Collect(XmlNode n, string ns, string pLocal, string tLocal, List<XmlElement> into, bool top)
        {
            foreach (XmlNode c in n.ChildNodes)
            {
                XmlElement e = c as XmlElement;
                if (e == null) continue;
                if (e.NamespaceURI == ns && e.LocalName == pLocal && !top) continue;
                if (e.NamespaceURI == ns && e.LocalName == tLocal) { into.Add(e); continue; }
                Collect(e, ns, pLocal, tLocal, into, false);
            }
        }

        public static List<XmlElement> Texts(XmlElement p, string ns, string pLocal, string tLocal)
        {
            List<XmlElement> l = new List<XmlElement>();
            Collect(p, ns, pLocal, tLocal, l, true);
            return l;
        }

        public static string Text(XmlElement p, string ns, string pLocal, string tLocal)
        {
            StringBuilder sb = new StringBuilder();
            foreach (XmlElement t in Texts(p, ns, pLocal, tLocal)) sb.Append(t.InnerText);
            return sb.ToString();
        }

        public static int Count(string hay, string needle, StringComparison cmp)
        {
            if (needle.Length == 0) return 0;
            int n = 0, i = 0;
            while ((i = hay.IndexOf(needle, i, cmp)) >= 0) { n++; i += needle.Length; }
            return n;
        }

        public static int Replace(XmlElement p, string ns, string pLocal, string tLocal, string find, string with, bool preserve)
        {
            List<XmlElement> ts = Texts(p, ns, pLocal, tLocal);
            if (ts.Count == 0) return 0;
            string[] parts = new string[ts.Count];
            int[] starts = new int[ts.Count];
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < ts.Count; i++) { starts[i] = sb.Length; parts[i] = ts[i].InnerText; sb.Append(parts[i]); }
            string all = sb.ToString();
            List<int> hits = new List<int>();
            int at = 0;
            while ((at = all.IndexOf(find, at, StringComparison.Ordinal)) >= 0) { hits.Add(at); at += find.Length; }
            for (int h = hits.Count - 1; h >= 0; h--)
            {
                int s = hits[h], e = s + find.Length;
                int i = Node(starts, parts, s, false), j = Node(starts, parts, e, true);
                if (i == j)
                    parts[i] = parts[i].Substring(0, s - starts[i]) + with + parts[i].Substring(e - starts[i]);
                else
                {
                    string tail = parts[j].Substring(e - starts[j]);
                    parts[i] = parts[i].Substring(0, s - starts[i]) + with;
                    for (int k = i + 1; k < j; k++) parts[k] = "";
                    parts[j] = tail;
                }
            }
            for (int i = 0; i < ts.Count; i++)
                if (ts[i].InnerText != parts[i])
                {
                    ts[i].InnerText = parts[i];
                    if (preserve) Preserve(ts[i]);
                }
            return hits.Count;
        }

        static int Node(int[] starts, string[] parts, int offset, bool end)
        {
            for (int i = 0; i < starts.Length; i++)
            {
                int s = starts[i], e = s + parts[i].Length;
                if (end ? (offset > s && offset <= e) : (offset >= s && offset < e)) return i;
            }
            return end ? starts.Length - 1 : 0;
        }

        public static void Preserve(XmlElement t)
        {
            string v = t.InnerText;
            if (v.Length > 0 && (char.IsWhiteSpace(v[0]) || char.IsWhiteSpace(v[v.Length - 1])))
                Attr(t, "xml", "space", OfficePackage.XmlNs, "preserve");
        }

        public static List<KeyValuePair<string, int>> Inline(string line)
        {
            List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>();
            int i = 0, flags = 0;
            StringBuilder cur = new StringBuilder();
            while (i < line.Length)
            {
                char ch = line[i];
                if (ch == '\\' && i + 1 < line.Length && (line[i + 1] == '*' || line[i + 1] == '\\')) { cur.Append(line[i + 1]); i += 2; continue; }
                int flag = 0, len = 0;
                if (ch == '*' && i + 1 < line.Length && line[i + 1] == '*') { flag = 1; len = 2; }
                else if (ch == '*') { flag = 2; len = 1; }
                if (flag != 0)
                {
                    bool on = (flags & flag) != 0;
                    string mark = new string('*', len);
                    int close = line.IndexOf(mark, i + len, StringComparison.Ordinal);
                    if (on || (close > i + len && i + len < line.Length && !char.IsWhiteSpace(line[i + len])))
                    {
                        if (cur.Length > 0) { l.Add(new KeyValuePair<string, int>(cur.ToString(), flags)); cur.Length = 0; }
                        flags ^= flag;
                        i += len;
                        continue;
                    }
                }
                cur.Append(ch);
                i++;
            }
            if (cur.Length > 0 || l.Count == 0) l.Add(new KeyValuePair<string, int>(cur.ToString(), flags));
            return l;
        }

        public static string Short(string s, int max)
        {
            s = Regex.Replace(s ?? "", @"\s+", " ").Trim();
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }
    }

    static class OfficeArgs
    {
        public static string Str(Dictionary<string, object> e, string k)
        {
            object v;
            if (e == null || !e.TryGetValue(k, out v) || v == null) return null;
            if (v is string) return (string)v;
            if (v is double) return ((double)v).ToString("R", CultureInfo.InvariantCulture);
            if (v is bool) return (bool)v ? "true" : "false";
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static bool Has(Dictionary<string, object> e, string k)
        {
            object v;
            return e != null && e.TryGetValue(k, out v) && v != null && !(v is string && ((string)v).Length == 0);
        }

        public static int Int(Dictionary<string, object> e, string k, int def)
        {
            string s = Str(e, k);
            double d;
            if (s != null && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return (int)Math.Round(d);
            return def;
        }

        public static double Num(Dictionary<string, object> e, string k, double def)
        {
            string s = Str(e, k);
            double d;
            return s != null && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : def;
        }

        public static bool IsNumber(Dictionary<string, object> e, string k)
        {
            string s = Str(e, k);
            double d;
            return s != null && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        }

        public static bool Bool(Dictionary<string, object> e, string k)
        {
            object v;
            if (e == null || !e.TryGetValue(k, out v) || v == null) return false;
            if (v is bool) return (bool)v;
            string s = Convert.ToString(v, CultureInfo.InvariantCulture).Trim().ToLowerInvariant();
            return s == "true" || s == "yes" || s == "1";
        }

        public static List<object> List(Dictionary<string, object> e, string k)
        {
            object v;
            if (e == null || !e.TryGetValue(k, out v) || v == null) return null;
            List<object> l = v as List<object>;
            if (l != null) return l;
            string s = v as string;
            if (s != null && s.TrimStart().StartsWith("[", StringComparison.Ordinal)) return Json.TryParse(s) as List<object>;
            return new List<object> { v };
        }

        public static List<string> Lines(Dictionary<string, object> e, string k)
        {
            List<string> l = new List<string>();
            object v;
            if (e == null || !e.TryGetValue(k, out v) || v == null) return l;
            List<object> arr = v as List<object>;
            if (arr != null) { foreach (object o in arr) l.Add(o == null ? "" : Convert.ToString(o, CultureInfo.InvariantCulture)); return l; }
            l.AddRange(Convert.ToString(v, CultureInfo.InvariantCulture).Replace("\r\n", "\n").Split('\n'));
            return l;
        }
    }

    class OfficeTool : FileJobTool
    {
        static readonly string[] Exts = { ".docx", ".docm", ".xlsx", ".xlsm", ".pptx", ".pptm" };

        public override string Name { get { return "office"; } }
        public override string Description { get { return "Read and change existing Word, Excel and PowerPoint files (.docx, .xlsx, .pptx) in place, keeping styles, layouts and everything you don't touch. Without edits it lists the content with anchors (numbered paragraphs and tables, cells with formulas, slides with shape ids) and the edits this kind of file takes, so read first. Edits run in order and are saved together; if one fails nothing is saved. {\"op\": \"replace\", \"find\", \"with\", \"all\"} works everywhere. Formulas are worked out and checked, and what changed is shown to you. guide: \"excel\" says how to make a good workbook (formulas, formats, conditions, lists, charts) with write_file: call it before you make one that is more than a plain table. For a new Word file or slides use design or write_file."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> edits = P("array", "Changes to make, in order; leave out to read the file");
                edits["items"] = Json.O("type", "object");
                return Obj("path", P("string", "The .docx, .xlsx or .pptx file"), false,
                           "guide", P("string", "excel, word or powerpoint: how to do it and every option, without a file"), false,
                           "edits", edits, false,
                           "output", P("string", "Save the changed file here instead of over the original"), false,
                           "track", P("boolean", "Word: make text changes as tracked changes"), false,
                           "what_if", P("boolean", "Excel: show what the edits would change, like other numbers in the inputs, and save nothing"), false,
                           "sheet", P("string", "Reading Excel: only this sheet"), false,
                           "range", P("string", "Reading Excel: only these cells, like A1:H200"), false,
                           "from", P("integer", "Reading Word: start at this paragraph number"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            object e;
            bool editing = a != null && a.TryGetValue("edits", out e) && e != null && !(e is List<object> && ((List<object>)e).Count == 0);
            return (editing ? "Edit " : "Read ") + ReadFileTool.Short(S(a, "path"));
        }

        static List<Dictionary<string, object>> Edits(Dictionary<string, object> a, out string problem)
        {
            problem = null;
            List<Dictionary<string, object>> l = new List<Dictionary<string, object>>();
            object v;
            if (a == null || !a.TryGetValue("edits", out v) || v == null) return l;
            if (v is string) v = Json.TryParse((string)v);
            if (v is Dictionary<string, object>) v = new List<object> { v };
            List<object> arr = v as List<object>;
            if (arr == null) { problem = "edits must be a list of objects like {\"op\": \"replace\", \"find\": \"old\", \"with\": \"new\"}"; return null; }
            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null && o is string) d = Json.TryParse((string)o) as Dictionary<string, object>;
                if (d == null || string.IsNullOrEmpty(OfficeArgs.Str(d, "op"))) { problem = "each edit must be an object with an op"; return null; }
                l.Add(d);
            }
            return l;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            ToolOutcome fail;
            object asked;
            if (string.IsNullOrEmpty(S(a, "path")) && a != null && a.TryGetValue("guide", out asked) && asked != null)
            {
                string text = OfficeGuide.Of(asked is bool ? "excel" : asked as string);
                return text == null ? ToolOutcome.Fail("guide is excel, word or powerpoint") : ToolOutcome.Ok(text, "");
            }
            string input = Input(ctx, S(a, "path"), out fail);
            if (input == null) return fail;
            string ext = Path.GetExtension(input).ToLowerInvariant();
            if (Array.IndexOf(Exts, ext) < 0) return ToolOutcome.Fail("office works on .docx, .xlsx and .pptx files; read other documents with read_file");
            string kind = ext.StartsWith(".doc", StringComparison.Ordinal) ? "word" : ext.StartsWith(".xls", StringComparison.Ordinal) ? "excel" : "powerpoint";
            string problem;
            List<Dictionary<string, object>> edits = Edits(a, out problem);
            if (edits == null) return ToolOutcome.Fail(problem);
            byte[] data;
            try { data = File.ReadAllBytes(input); }
            catch (Exception e) { return ToolOutcome.Fail("could not read " + Path.GetFileName(input) + ": " + Problem(e)); }
            OfficePackage pkg;
            try { pkg = new OfficePackage(data); }
            catch (OfficeException e) { return ToolOutcome.Fail(Path.GetFileName(input) + ": " + e.Message); }
            if (edits.Count == 0)
            {
                try
                {
                    string text;
                    if (kind == "word") { WordEdit w = new WordEdit(pkg); text = w.Inspect(Math.Max(1, I(a, "from", 1)), null) + w.Review(); }
                    else if (kind == "excel") text = Looked(pkg, S(a, "sheet"), S(a, "range"));
                    else text = new DeckEdit(pkg).Inspect(null);
                    return ToolOutcome.Ok(text + OfficeGuide.Once(ctx, kind), "");
                }
                catch (OfficeException e) { return ToolOutcome.Fail(e.Message); }
                catch (XmlException e) { return ToolOutcome.Fail(Path.GetFileName(input) + " is damaged: " + e.Message); }
            }
            foreach (Dictionary<string, object> e in edits)
            {
                string op = (OfficeArgs.Str(e, "op") ?? "").Trim().ToLowerInvariant(), from = OfficeArgs.Str(e, "path") ?? OfficeArgs.Str(e, "picture") ?? OfficeArgs.Str(e, "image");
                if (kind == "excel" || op.IndexOf("picture", StringComparison.Ordinal) < 0 && op.IndexOf("image", StringComparison.Ordinal) < 0) continue;
                string pic = Input(ctx, from, out fail), wrong;
                if (pic == null) return fail;
                DocPicture got = DocPictures.Load(pic, out wrong);
                if (got == null) return ToolOutcome.Fail(Path.GetFileName(pic) + ": " + wrong);
                e["picture data"] = got;
            }
            string outFull = Output(ctx, string.IsNullOrEmpty(S(a, "output")) ? input : S(a, "output"), null, out fail);
            if (outFull == null) return fail;
            if (!string.Equals(Path.GetExtension(outFull), ext, StringComparison.OrdinalIgnoreCase)) return ToolOutcome.Fail("output must be a " + ext + " file too");
            List<string> said = new List<string>();
            string after;
            byte[] outBytes;
            List<string> texts = new List<string>();
            List<int> places = new List<int>();
            List<string> touched = new List<string>();
            bool only = kind == "excel" && B(a, "what_if", false);
            List<string> turned = new List<string>();
            try { outBytes = Edit(pkg, kind, edits, said, out after, kind == "excel" ? touched : texts, places, B(a, "track", false), only ? 60 : 8, turned); }
            catch (OfficeException e) { return ToolOutcome.Fail(e.Message + OfficeGuide.Once(ctx, kind)); }
            catch (XmlException e) { return ToolOutcome.Fail(Path.GetFileName(input) + " is damaged: " + e.Message); }
            if (only)
            {
                string look;
                ToolOutcome tried = ToolOutcome.Ok("", "Tried, not saved");
                tried.Images = SheetShots.For(ctx, outBytes, new HashSet<string>(turned.Count > 0 ? turned : touched, StringComparer.OrdinalIgnoreCase), 1, out look);
                tried.Text = "Nothing was saved. With these changes:\n" + after + look;
                return tried;
            }
            try { File.WriteAllBytes(outFull, outBytes); }
            catch (IOException ex) { return ToolOutcome.Fail("could not save " + Path.GetFileName(outFull) + " (" + ex.Message.TrimEnd('.') + "). If it is open in Word, Excel or PowerPoint, close it there and try again."); }
            StringBuilder sb = new StringBuilder();
            sb.Append("Saved ").Append(Rel(ctx, outFull)).Append(".\n");
            foreach (string s in said) sb.Append("- ").Append(s).Append('\n');
            if (after.Trim().Length > 0) sb.Append("\nNow:\n").Append(after);
            List<ImageData> pics = null;
            if (kind != "excel")
            {
                List<int> which;
                int count;
                pics = OfficePages.Pictures(ctx, outFull, kind == "powerpoint" ? (Predicate<int>)delegate(int i) { return places.Contains(i); } : null, kind == "word" ? texts : null, 3, out which, out count);
                if (pics != null) sb.Append(OfficePages.Say(which, count, kind == "powerpoint"));
            }
            else
            {
                string say;
                pics = SheetShots.For(ctx, outBytes, new HashSet<string>(touched, StringComparer.OrdinalIgnoreCase), 2, out say);
                sb.Append(say);
            }
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), said.Count == 1 ? said[0] : said.Count + " changes");
            o.Images = pics;
            o.Paths = new List<string> { outFull };
            return o;
        }

        static string Turned(byte[] old, OfficePackage now, BookEdit book, int most, List<string> where)
        {
            if (book.Moved || old.Length > 12 * 1024 * 1024) return "";
            SheetBook a = new SheetBook(new OfficePackage(old)), b = new SheetBook(now);
            List<string> l = new List<string>();
            int more = 0;
            foreach (SheetGrid g in b.Calc.Sheets)
            {
                SheetGrid h = a.Calc.Sheet(g.Name);
                HashSet<int> rows;
                book.Rows.TryGetValue(g.Name, out rows);
                if (h == null) continue;
                List<long> keys = new List<long>(g.Cells.Keys);
                keys.Sort();
                foreach (long k in keys)
                {
                    SheetCell c = g.Cells[k], was;
                    if (c.Formula == null || rows != null && rows.Contains((int)(k >> 20)) || !h.Cells.TryGetValue(k, out was) || was.Value == null || c.Value == null || was.Formula == null) continue;
                    if (c.Value is double && was.Value is double ? Math.Abs((double)c.Value - (double)was.Value) <= Math.Abs((double)was.Value) * 1e-9 : c.Value.Equals(was.Value) || c.Value.ToString() == was.Value.ToString()) continue;
                    if (where != null && !where.Contains(g.Name)) where.Add(g.Name);
                    if (l.Count >= most) { more++; continue; }
                    string code = c.Style < b.Formats.Count ? b.Formats[c.Style] : "General", color;
                    l.Add((b.Calc.Sheets.Count > 1 ? g.Name + "!" : "") + BookEdit.Name((int)(k & 0xFFFFF), (int)(k >> 20)) + " " + CellFormat.Show(was.Value, code, CultureInfo.InvariantCulture, out color).Replace("\u0002", "").Trim() + " \u2192 " + CellFormat.Show(c.Value, code, CultureInfo.InvariantCulture, out color).Replace("\u0002", "").Trim() + (c.SpanRows * (long)c.SpanCols > 1 ? " (fills " + BookEdit.Name((int)(k & 0xFFFFF), (int)(k >> 20)) + ":" + BookEdit.Name((int)(k & 0xFFFFF) + c.SpanCols - 1, (int)(k >> 20) + c.SpanRows - 1) + ")" : ""));
                }
            }
            return l.Count == 0 ? "" : "Results that changed: " + string.Join(", ", l.ToArray()) + (more > 0 ? " and " + more + " more" : "") + "\n";
        }

        static string Looked(OfficePackage pkg, string sheet, string range)
        {
            string check = "";
            SheetBook b = new SheetBook(pkg);
            long cells = 0;
            foreach (SheetGrid g in b.Calc.Sheets) cells += g.Cells.Count;
            if (cells < 400000 && b.Formulas)
            {
                bool missing = b.Missing;
                b.Calc.All();
                b.Trust();
                check = SheetCheck.Say(SheetCheck.Look(b));
                if (missing) b.Keep();
            }
            return new BookEdit(pkg).Inspect(sheet, range, null) + check;
        }

        internal static byte[] Edit(OfficePackage pkg, string kind, List<Dictionary<string, object>> edits, List<string> said, out string after) { return Edit(pkg, kind, edits, said, out after, null, null, false, 8); }

        internal static byte[] Edit(OfficePackage pkg, string kind, List<Dictionary<string, object>> edits, List<string> said, out string after, List<string> texts, List<int> places, bool track, int most, List<string> turned = null)
        {
            WordEdit word = kind == "word" ? new WordEdit(pkg) : null;
            BookEdit book = kind == "excel" ? new BookEdit(pkg) : null;
            DeckEdit deck = kind == "powerpoint" ? new DeckEdit(pkg) : null;
            byte[] old = book == null ? null : pkg.Save();
            if (word != null) { word.Track = track; string me = DocXml.Author(); if (!string.IsNullOrEmpty(me)) word.Author = me; }
            List<Dictionary<string, object>> charts = new List<Dictionary<string, object>>();
            for (int i = 0; i < edits.Count; i++)
            {
                Dictionary<string, object> e = edits[i];
                string op = OfficeArgs.Str(e, "op").Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
                if (book != null && (op == "chart" || op == "add_chart")) { charts.Add(e); continue; }
                try { said.Add(Apply(op, e, word, book, deck)); }
                catch (OfficeException ex) { throw new OfficeException("edit " + (i + 1) + " (" + op + "): " + ex.Message + (edits.Count > 1 ? ". Nothing was saved." : "")); }
            }
            if (word != null) word.Done();
            string checkedBook = "";
            if (book != null)
                checkedBook = SheetMaker.Settle(pkg, book, false, charts, delegate(Dictionary<string, object> e, string ok, OfficeException ex)
                {
                    if (ex != null) throw new OfficeException("edit " + (edits.IndexOf(e) + 1) + " (chart): " + ex.Message + (edits.Count > 1 ? ". Nothing was saved." : ""));
                    said.Add(ok);
                });
            byte[] outBytes = pkg.Save();
            OfficePackage check = new OfficePackage(outBytes);
            foreach (string part in check.Parts)
                if (part.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || part.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)) check.Xml(part);
            if (word != null) after = word.Inspect(1, new HashSet<XmlElement>(word.Touched)) + (track ? word.Review() : "");
            else if (book != null) { after = book.Rows.Count == 0 ? checkedBook : new BookEdit(check).Inspect(null, null, new HashSet<string>(book.Rows.Keys, StringComparer.OrdinalIgnoreCase), book.Rows) + Turned(old, check, book, most, turned) + checkedBook; if (texts != null) { book.Changed.UnionWith(book.Touched); texts.AddRange(book.Changed); } }
            else { DeckEdit now = new DeckEdit(check); after = now.Inspect(deck.Touched); if (places != null) places.AddRange(now.Places(deck.Touched)); }
            if (word != null && texts != null) foreach (XmlElement t in word.Touched) if (texts.Count < 12 && t.InnerText.Trim().Length > 3) texts.Add(t.InnerText);
            return outBytes;
        }

        internal static string Apply(string op, Dictionary<string, object> e, WordEdit word, BookEdit book, DeckEdit deck)
        {
            if (op == "replace")
            {
                string find = OfficeArgs.Str(e, "find") ?? OfficeArgs.Str(e, "old");
                string with = OfficeArgs.Str(e, "with") ?? OfficeArgs.Str(e, "new") ?? OfficeArgs.Str(e, "replace") ?? "";
                if (string.IsNullOrEmpty(find)) throw new OfficeException("find is required");
                if (find.IndexOf('\n') >= 0) throw new OfficeException("find can't span paragraphs; replace one paragraph's text at a time");
                bool all = OfficeArgs.Bool(e, "all");
                if (word != null)
                {
                    if (with.IndexOf('\n') >= 0) throw new OfficeException("with can't hold a line break; use insert for new paragraphs");
                    return word.Replace(find, with, all);
                }
                if (book != null) return book.Replace(find, with, all);
                return deck.Replace(find, with, all, OfficeArgs.Int(e, "slide", 0));
            }
            if (word != null)
            {
                switch (op)
                {
                    case "insert": case "add": case "insert_paragraphs": return word.Insert(e);
                    case "delete": case "delete_paragraphs": case "remove": return word.Delete(e);
                    case "table": return word.TableEdit(e);
                    case "chart_data": case "chart": return word.ChartData(e);
                    case "format": case "style": return word.Format(e);
                    case "picture": case "image": case "insert_picture": case "replace_picture": case "add_picture": return word.Picture(e);
                    case "header": case "footer": return word.Edge(e, op == "header");
                    case "comment": case "add_comment": return word.Comment(e);
                    case "delete_comments": case "delete_comment": case "remove_comments": return word.DropComments(e);
                    case "accept_changes": case "accept_all": case "accept": return word.Settle(true);
                    case "reject_changes": case "reject_all": case "reject": return word.Settle(false);
                }
                throw new OfficeException("Word files take replace, insert, delete, table, format, picture, header, footer, comment, delete_comments, accept_changes, reject_changes and chart_data");
            }
            if (book != null)
            {
                switch (op)
                {
                    case "set": case "set_cells": case "cells": return book.SetCells(e);
                    case "insert_rows": return book.InsertRows(e, false);
                    case "append_rows": case "add_rows": return book.InsertRows(e, true);
                    case "delete_rows": return book.DeleteRows(e);
                    case "chart": case "add_chart": return book.Chart(e);
                    case "add": case "new_sheet": case "add_sheet":
                        {
                            object inner;
                            Dictionary<string, object> d = e.TryGetValue("sheet", out inner) ? inner as Dictionary<string, object> : null;
                            if (d != null) foreach (KeyValuePair<string, object> kv in d) e[kv.Key] = kv.Value;
                            return book.AddSheet(e);
                        }
                    case "format": case "style": return book.Style(e);
                    case "size": case "sizes": case "column_width": case "resize": return book.Size(e);
                    case "merge": return book.Merge(e, false);
                    case "unmerge": case "split": return book.Merge(e, true);
                    case "view": case "freeze": case "sheet": return book.View(e);
                    case "condition": case "conditional_format": case "conditional": return book.Condition(e);
                    case "choices": case "validation": case "dropdown": return book.Choices(e);
                    case "name": case "name_cell": case "define_name": return book.CellName(e);
                    case "print": case "page": return book.Print(e);
                    case "inputs": return book.Inputs(e);
                }
                throw new OfficeException("Excel files take replace, set, insert_rows, append_rows, delete_rows, add_sheet, format, size, merge, unmerge, view, condition, choices, name, inputs, print and chart");
            }
            switch (op)
            {
                case "text": case "set_text": return deck.Text(e);
                case "duplicate_slide": case "copy_slide": return deck.Duplicate(e);
                case "delete_slide": return deck.DeleteSlide(e);
                case "move_slide": return deck.Move(e);
                case "notes": return deck.Notes(e);
                case "chart_data": case "chart": return deck.ChartData(e);
                case "format": return deck.Format(e);
                case "place": case "move": case "resize": case "move_shape": return deck.Place(e);
                case "delete_shape": case "remove_shape": return deck.DeleteShape(e);
                case "picture": case "image": case "insert_picture": case "replace_picture": case "add_picture": return deck.Picture(e);
                case "add_slide": case "new_slide": return deck.AddSlide(e);
            }
            throw new OfficeException("PowerPoint files take replace, text, format, place, picture, delete_shape, add_slide, duplicate_slide, delete_slide, move_slide, notes and chart_data");
        }
    }
}
