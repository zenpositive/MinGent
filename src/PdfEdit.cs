using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    public sealed class PdfField
    {
        public string Name = "", Type = "", Value = "", Tip = "";
        public string[] Options = new string[0];
        public int Page;
        public bool ReadOnly, Required;
        public override string ToString()
        {
            return Name + (Tip.Length > 0 && Tip != Name ? " \u201C" + Tip + "\u201D" : "") + " (" + Type + (Page > 0 ? ", page " + Page : "") + (ReadOnly ? ", read-only" : "") + ")" + (Value.Length > 0 ? " = " + Value : "") + (Options.Length > 0 ? " options: " + string.Join(" | ", Options) : "");
        }
    }

    sealed class PdfNew
    {
        public Dictionary<string, object> Dict = new Dictionary<string, object>();
        public byte[] Data;
    }

    sealed class PdfText2
    {
        public byte[] B;
        public PdfText2(byte[] b) { B = b; }
    }

    sealed class PdfSource
    {
        public PdfFile F;
        public int Id;
        public List<KeyValuePair<int, Dictionary<string, object>>> Pages = new List<KeyValuePair<int, Dictionary<string, object>>>();
        public Dictionary<string, object> Root;
        public string Path;
        public readonly List<Dictionary<string, object>> Boxed = new List<Dictionary<string, object>>();

        [ThreadStatic] public static string Password;

        public static PdfSource Open(string path, int id) { return Read(File.ReadAllBytes(path), path, id); }

        public static PdfSource Read(byte[] data, string path, int id)
        {
            PdfSource s = new PdfSource();
            s.Path = path;
            s.Id = id;
            s.F = new PdfFile(data, Password);
            if (s.F.Crypt != null && s.F.Crypt.Failed) throw new UnauthorizedAccessException(System.IO.Path.GetFileName(path) + (string.IsNullOrEmpty(Password) ? " is locked with a password. Ask the user for it and pass it as password." : " does not open with that password."));
            s.Root = s.F.Dict(s.F.Trailer.ContainsKey("Root") ? s.F.Trailer["Root"] : null);
            if (s.Root == null) throw new InvalidDataException(System.IO.Path.GetFileName(path) + " has no document catalog; it may be damaged.");
            s.Walk(s.Root.ContainsKey("Pages") ? s.Root["Pages"] : null, new Dictionary<string, object>(), 0, new HashSet<int>());
            if (s.Pages.Count == 0) throw new InvalidDataException(System.IO.Path.GetFileName(path) + " has no pages Mingent can read.");
            return s;
        }

        void Walk(object node, Dictionary<string, object> inherited, int depth, HashSet<int> seen)
        {
            if (depth > 64) return;
            PdfRef r = node as PdfRef;
            Dictionary<string, object> d = F.Dict(node);
            if (d == null) return;
            if (r != null) { if (seen.Contains(r.Num)) return; seen.Add(r.Num); }
            Dictionary<string, object> inh = new Dictionary<string, object>(inherited);
            foreach (string k in new[] { "Resources", "MediaBox", "CropBox", "Rotate" }) if (d.ContainsKey(k)) inh[k] = d[k];
            string type = PdfFile.Name(d, "Type");
            object kids = F.Resolve(F.Get(d, "Kids") ?? (d.ContainsKey("Kids") ? d["Kids"] : null));
            if (type == "Pages" || (type == null && kids is List<object>))
            {
                List<object> list = kids as List<object>;
                if (list == null) return;
                foreach (object k in list) Walk(k, inh, depth + 1, seen);
                return;
            }
            if (r == null) return;
            Boxed.Add(d);
            foreach (KeyValuePair<string, object> kv in inh) if (!d.ContainsKey(kv.Key)) d[kv.Key] = kv.Value;
            Pages.Add(new KeyValuePair<int, Dictionary<string, object>>(r.Num, d));
        }
    }

    sealed class PdfBuild
    {
        readonly List<object> objs = new List<object>();
        readonly Dictionary<long, int> map = new Dictionary<long, int>(MinGent.Workspace.LongKeys.Mixed);
        readonly Queue<long> todo = new Queue<long>();
        readonly Dictionary<long, PdfSource> sources = new Dictionary<long, PdfSource>(MinGent.Workspace.LongKeys.Mixed);
        readonly HashSet<long> pages = new HashSet<long>(MinGent.Workspace.LongKeys.Mixed);
        readonly Dictionary<object, int> news = new Dictionary<object, int>();
        public int PagesRef;
        readonly List<int> kids = new List<int>();

        public PdfBuild()
        {
            PagesRef = Reserve();
        }

        int Reserve() { objs.Add(null); return objs.Count; }

        static long Key(PdfSource s, int num) { return ((long)s.Id << 32) | (uint)num; }

        public int AddPage(PdfSource s, int pageIndex)
        {
            KeyValuePair<int, Dictionary<string, object>> p = s.Pages[pageIndex];
            long k = Key(s, p.Key);
            int n;
            if (map.TryGetValue(k, out n))
            {
                Dictionary<string, object> copy = (Dictionary<string, object>)Copy(s, p.Value, p.Key);
                copy["Parent"] = new PdfRef { Num = PagesRef };
                n = Reserve();
                objs[n - 1] = copy;
                kids.Add(n);
                return n;
            }
            n = Reserve();
            map[k] = n;
            pages.Add(k);
            sources[k] = s;
            todo.Enqueue(k);
            kids.Add(n);
            return n;
        }

        public object Copy(PdfSource s, object o, int owner)
        {
            return Value(s, o, owner, 0);
        }

        object Value(PdfSource s, object o, int owner, int depth)
        {
            if (depth > 200) return null;
            if (o == null) return null;
            PdfRef r = o as PdfRef;
            if (r != null) return Ref(s, r.Num);
            PdfNew nw = o as PdfNew;
            if (nw != null) return New(s, nw, owner);
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null)
            {
                Dictionary<string, object> c = new Dictionary<string, object>();
                foreach (KeyValuePair<string, object> kv in d) c[kv.Key] = Value(s, kv.Value, owner, depth + 1);
                return c;
            }
            List<object> l = o as List<object>;
            if (l != null)
            {
                List<object> c = new List<object>(l.Count);
                foreach (object x in l) c.Add(Value(s, x, owner, depth + 1));
                return c;
            }
            PdfStr str = o as PdfStr;
            if (str != null)
            {
                byte[] b = str.B;
                if (s != null && s.F.Crypt != null && owner > 0 && !s.F.Packed(owner)) b = s.F.Crypt.Decrypt(b, owner, s.F.Gen(owner), false) ?? b;
                return new PdfText2(b);
            }
            PdfStream st = o as PdfStream;
            if (st != null)
            {
                PdfNew n = new PdfNew();
                foreach (KeyValuePair<string, object> kv in st.Dict) if (kv.Key != "Length") n.Dict[kv.Key] = Value(s, kv.Value, owner, depth + 1);
                n.Data = s.F.Raw(st) ?? new byte[0];
                return n;
            }
            if (o is PdfOp) return null;
            return o;
        }

        PdfRef New(PdfSource s, PdfNew nw, int owner)
        {
            int n;
            if (!news.TryGetValue(nw, out n))
            {
                n = Reserve();
                news[nw] = n;
                objs[n - 1] = Whole(s, nw, owner);
            }
            return new PdfRef { Num = n };
        }

        PdfNew Whole(PdfSource s, PdfNew nw, int owner)
        {
            PdfNew c = new PdfNew();
            foreach (KeyValuePair<string, object> kv in nw.Dict) c.Dict[kv.Key] = Value(s, kv.Value, owner, 1);
            c.Data = nw.Data;
            return c;
        }

        object Ref(PdfSource s, int num)
        {
            if (s == null) return null;
            long k = Key(s, num);
            int n;
            if (map.TryGetValue(k, out n)) return new PdfRef { Num = n };
            object target = s.F.Resolve(new PdfRef { Num = num });
            Dictionary<string, object> td = target as Dictionary<string, object>;
            if (td != null)
            {
                string type = PdfFile.Name(td, "Type");
                if (type == "Page" || type == "Pages") return null;
            }
            if (target == null) return null;
            n = Reserve();
            map[k] = n;
            sources[k] = s;
            todo.Enqueue(k);
            return new PdfRef { Num = n };
        }

        public void Drain()
        {
            while (todo.Count > 0)
            {
                long k = todo.Dequeue();
                PdfSource s = sources[k];
                int num = (int)(k & 0xFFFFFFFF);
                int n = map[k];
                object o = s.F.Resolve(new PdfRef { Num = num });
                object c = o is PdfNew ? Whole(s, (PdfNew)o, num) : Value(s, o, num, 0);
                if (pages.Contains(k))
                {
                    Dictionary<string, object> pd = c as Dictionary<string, object> ?? new Dictionary<string, object>();
                    pd["Parent"] = new PdfRef { Num = PagesRef };
                    pd["Type"] = new PdfName("Page");
                    c = pd;
                }
                objs[n - 1] = c;
            }
        }

        public int Add(object o)
        {
            int n = Reserve();
            objs[n - 1] = o is PdfNew || o is Dictionary<string, object> ? Value(null, o, 0, 0) : o;
            return n;
        }

        public byte[] Save(Dictionary<string, object> catalog, object info) { return Save(catalog, info, null, null); }

        public byte[] Save(Dictionary<string, object> catalog, object info, string open, string owner)
        {
            Drain();
            Dictionary<string, object> pages = new Dictionary<string, object>();
            pages["Type"] = new PdfName("Pages");
            List<object> k = new List<object>();
            foreach (int n in kids) k.Add(new PdfRef { Num = n });
            pages["Kids"] = k;
            pages["Count"] = (double)kids.Count;
            objs[PagesRef - 1] = pages;
            catalog["Type"] = new PdfName("Catalog");
            catalog["Pages"] = new PdfRef { Num = PagesRef };
            int rootNum = Reserve();
            objs[rootNum - 1] = catalog;
            int infoNum = 0;
            if (info != null) { infoNum = Reserve(); objs[infoNum - 1] = info; }
            Drain();
            byte[] key = null;
            int lockNum = 0;
            if (owner != null)
            {
                key = PdfCrypt.Random(32);
                lockNum = Reserve();
                objs[lockNum - 1] = PdfCrypt.Lock(key, open, owner, string.IsNullOrEmpty(open) ? -1068 : -1);
            }
            using (MemoryStream ms = new MemoryStream())
            {
                Put(ms, "%PDF-1.7\n%âãÏÓ\n");
                long[] at = new long[objs.Count];
                for (int i = 0; i < objs.Count; i++)
                {
                    at[i] = ms.Position;
                    Put(ms, (i + 1).ToString(CultureInfo.InvariantCulture) + " 0 obj\n");
                    sealing = i + 1 == lockNum ? null : key;
                    PdfNew st = objs[i] as PdfNew;
                    if (st != null && st.Data == null) Write(ms, st.Dict);
                    else if (st != null)
                    {
                        byte[] data = st.Data ?? new byte[0];
                        if (sealing != null) data = PdfCrypt.Seal(sealing, data);
                        st.Dict["Length"] = (double)data.Length;
                        Write(ms, st.Dict);
                        Put(ms, "\nstream\r\n");
                        ms.Write(data, 0, data.Length);
                        Put(ms, "\r\nendstream");
                    }
                    else Write(ms, objs[i]);
                    Put(ms, "\nendobj\n");
                }
                sealing = null;
                long xref = ms.Position;
                Put(ms, "xref\n0 " + (objs.Count + 1).ToString(CultureInfo.InvariantCulture) + "\n0000000000 65535 f\r\n");
                foreach (long a in at) Put(ms, a.ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n\r\n");
                Put(ms, "trailer\n<< /Size " + (objs.Count + 1).ToString(CultureInfo.InvariantCulture) + " /Root " + rootNum.ToString(CultureInfo.InvariantCulture) + " 0 R" + (infoNum > 0 ? " /Info " + infoNum.ToString(CultureInfo.InvariantCulture) + " 0 R" : "") + (lockNum > 0 ? " /Encrypt " + lockNum.ToString(CultureInfo.InvariantCulture) + " 0 R" : "") + " /ID [<" + Guid.NewGuid().ToString("N") + "> <" + Guid.NewGuid().ToString("N") + ">] >>\nstartxref\n" + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
                return ms.ToArray();
            }
        }

        [ThreadStatic] static byte[] sealing;

        internal static void Put(Stream s, string t)
        {
            byte[] b = new byte[t.Length];
            for (int i = 0; i < t.Length; i++) b[i] = (byte)t[i];
            s.Write(b, 0, b.Length);
        }

        internal static void Write(Stream s, object o)
        {
            if (o == null) { Put(s, "null"); return; }
            if (o is bool) { Put(s, (bool)o ? "true" : "false"); return; }
            if (o is double) { Put(s, Num((double)o)); return; }
            if (o is int) { Put(s, ((int)o).ToString(CultureInfo.InvariantCulture)); return; }
            PdfName nm = o as PdfName;
            if (nm != null) { Put(s, Name(nm.V)); return; }
            PdfRef r = o as PdfRef;
            if (r != null) { Put(s, r.Num.ToString(CultureInfo.InvariantCulture) + " 0 R"); return; }
            PdfText2 t = o as PdfText2 ?? (o is PdfStr ? new PdfText2(((PdfStr)o).B) : null);
            if (t != null)
            {
                StringBuilder sb = new StringBuilder("<");
                foreach (byte b in sealing == null ? t.B : PdfCrypt.Seal(sealing, t.B)) sb.Append(b.ToString("X2"));
                Put(s, sb.Append('>').ToString());
                return;
            }
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null)
            {
                Put(s, "<<");
                foreach (KeyValuePair<string, object> kv in d)
                {
                    if (kv.Value == null) continue;
                    Put(s, " " + Name(kv.Key) + " ");
                    Write(s, kv.Value);
                }
                Put(s, " >>");
                return;
            }
            List<object> l = o as List<object>;
            if (l != null)
            {
                Put(s, "[");
                for (int i = 0; i < l.Count; i++) { if (i > 0) Put(s, " "); Write(s, l[i]); }
                Put(s, "]");
                return;
            }
            Put(s, "null");
        }

        public static string Num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            if (v == Math.Floor(v) && Math.Abs(v) < 1e15) return ((long)v).ToString(CultureInfo.InvariantCulture);
            string t = v.ToString("0.######", CultureInfo.InvariantCulture);
            return t == "-0" ? "0" : t;
        }

        static string Name(string n)
        {
            StringBuilder sb = new StringBuilder("/");
            foreach (char c in n ?? "")
            {
                if (c > 0xFF) { foreach (byte b in Encoding.UTF8.GetBytes(c.ToString())) sb.Append('#').Append(b.ToString("X2")); continue; }
                if (c < 0x21 || c > 0x7E || "#()<>[]{}/%".IndexOf(c) >= 0) sb.Append('#').Append(((int)c).ToString("X2"));
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    public static class Pdf
    {
        public static int Pages(string path)
        {
            return PdfSource.Open(Files.Full(path), 1).Pages.Count;
        }

        public static string Text(string path)
        {
            byte[] data = File.ReadAllBytes(Files.Full(path));
            StringBuilder sb = new StringBuilder();
            int pages;
            PdfText.Extract(data, sb, 4000000, null, out pages);
            return sb.ToString();
        }

        public static List<int> Range(string spec, int count)
        {
            List<int> l = new List<int>();
            string s = (spec ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0 || s == "all") { for (int i = 0; i < count; i++) l.Add(i); return l; }
            foreach (string part0 in s.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string part = part0.Trim();
                if (part == "odd") { for (int i = 0; i < count; i += 2) l.Add(i); continue; }
                if (part == "even") { for (int i = 1; i < count; i += 2) l.Add(i); continue; }
                if (part == "all") { for (int i = 0; i < count; i++) l.Add(i); continue; }
                int dash = part.IndexOf('-', 1);
                int a, b;
                if (dash > 0)
                {
                    a = Page(part.Substring(0, dash), count);
                    string rest = part.Substring(dash + 1);
                    b = rest.Length == 0 ? count : Page(rest, count);
                    if (a <= b) for (int i = a; i <= b; i++) l.Add(i - 1);
                    else for (int i = a; i >= b; i--) l.Add(i - 1);
                }
                else { a = Page(part, count); l.Add(a - 1); }
            }
            return l;
        }

        static int Page(string t, int count)
        {
            t = t.Trim();
            if (t == "last" || t == "end" || t == "z") return count;
            int n;
            if (!int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) throw new ArgumentException("\"" + t + "\" is not a page number. Use page lists like \"1-3,5,8-\", \"last\", \"odd\" or \"even\".");
            if (n < 0) n = count + 1 + n;
            if (n < 1 || n > count) throw new ArgumentException("Page " + t + " doesn't exist: the PDF has " + count + " page" + (count == 1 ? "" : "s") + ".");
            return n;
        }

        public static int Merge(string output, params string[] inputs)
        {
            if (inputs == null || inputs.Length == 0) throw new ArgumentException("Give the PDFs to merge.");
            PdfBuild b = new PdfBuild();
            PdfSource first = null;
            List<PdfSource> all = new List<PdfSource>();
            int id = 1, total = 0;
            foreach (string spec in inputs)
            {
                string path = spec, pages = null;
                int colon = spec.LastIndexOf(':');
                if (colon > 1 && !File.Exists(Files.Full(spec))) { path = spec.Substring(0, colon); pages = spec.Substring(colon + 1); }
                PdfSource s = PdfSource.Open(Files.Full(path), id++);
                all.Add(s);
                if (first == null) first = s;
                foreach (int p in Range(pages, s.Pages.Count)) { b.AddPage(s, p); total++; }
            }
            Dictionary<string, object> cat = Catalog(b, first, all);
            File.WriteAllBytes(Files.Full(output), b.Save(cat, Info(b, first)));
            return total;
        }

        static Dictionary<string, object> Catalog(PdfBuild b, PdfSource first, List<PdfSource> all)
        {
            Dictionary<string, object> cat = new Dictionary<string, object>();
            foreach (string k in new[] { "ViewerPreferences", "PageLayout", "PageMode", "Lang", "MarkInfo", "OCProperties", "Names", "Outlines", "PageLabels" })
                if (first.Root.ContainsKey(k) && (all.Count == 1 || k != "PageLabels")) cat[k] = b.Copy(first, first.Root[k], 0);
            List<object> fields = new List<object>();
            Dictionary<string, object> form = null;
            foreach (PdfSource s in all)
            {
                Dictionary<string, object> af = s.F.Dict(s.F.Get(s.Root, "AcroForm") ?? (s.Root.ContainsKey("AcroForm") ? s.Root["AcroForm"] : null));
                if (af == null) continue;
                Dictionary<string, object> copy = (Dictionary<string, object>)b.Copy(s, af, 0);
                if (form == null) form = copy;
                List<object> f = copy.ContainsKey("Fields") ? copy["Fields"] as List<object> : null;
                if (f != null) foreach (object x in f) if (x != null) fields.Add(x);
            }
            if (form != null) { form["Fields"] = fields; form.Remove("XFA"); cat["AcroForm"] = form; }
            return cat;
        }

        internal static object Info(PdfBuild b, PdfSource s)
        {
            object info = s.F.Trailer.ContainsKey("Info") ? s.F.Trailer["Info"] : null;
            Dictionary<string, object> d = new Dictionary<string, object>();
            Dictionary<string, object> src = s.F.Dict(info);
            int owner = info is PdfRef ? ((PdfRef)info).Num : 0;
            if (src != null) foreach (KeyValuePair<string, object> kv in src) d[kv.Key] = b.Copy(s, kv.Value, owner);
            d["Producer"] = new PdfText2(Encoding.ASCII.GetBytes("Mingent"));
            d["ModDate"] = new PdfText2(Encoding.ASCII.GetBytes("D:" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + "Z"));
            return d;
        }

        public static int Pick(string path, string output, string pages)
        {
            PdfSource s = PdfSource.Open(Files.Full(path), 1);
            List<int> l = Range(pages, s.Pages.Count);
            if (l.Count == 0) throw new ArgumentException("No pages picked.");
            return Rewrite(s, output, l);
        }

        public static int Delete(string path, string output, string pages)
        {
            PdfSource s = PdfSource.Open(Files.Full(path), 1);
            List<int> gone = Range(pages, s.Pages.Count);
            List<int> keep = new List<int>();
            for (int i = 0; i < s.Pages.Count; i++) if (!gone.Contains(i)) keep.Add(i);
            if (keep.Count == 0) throw new ArgumentException("That would delete every page.");
            return Rewrite(s, output, keep);
        }

        static int Rewrite(PdfSource s, string output, List<int> pages)
        {
            PdfBuild b = new PdfBuild();
            foreach (int p in pages) b.AddPage(s, p);
            Dictionary<string, object> cat = Catalog(b, s, new List<PdfSource> { s });
            File.WriteAllBytes(Files.Full(output), b.Save(cat, Info(b, s)));
            return pages.Count;
        }

        public static List<string> Split(string path, string folder) { return Split(path, folder, 1); }

        public static List<string> Split(string path, string folder, int pagesEach)
        {
            string full = Files.Full(path);
            PdfSource s = PdfSource.Open(full, 1);
            string dir = Files.Full(string.IsNullOrEmpty(folder) ? Path.GetDirectoryName(full) : folder);
            Directory.CreateDirectory(dir);
            pagesEach = Math.Max(1, pagesEach);
            List<string> made = new List<string>();
            string stem = Path.GetFileNameWithoutExtension(full);
            int digits = s.Pages.Count.ToString(CultureInfo.InvariantCulture).Length;
            for (int start = 0; start < s.Pages.Count; start += pagesEach)
            {
                List<int> l = new List<int>();
                for (int i = start; i < Math.Min(s.Pages.Count, start + pagesEach); i++) l.Add(i);
                string name = Path.Combine(dir, stem + "-" + (start + 1).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0') + (l.Count > 1 ? "-" + (start + l.Count).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0') : "") + ".pdf");
                PdfSource fresh = PdfSource.Open(full, 1);
                Rewrite(fresh, name, l);
                made.Add(name);
            }
            return made;
        }

        public static int Rotate(string path, string output, int degrees, string pages)
        {
            if (degrees % 90 != 0) throw new ArgumentException("Pages turn in steps of 90 degrees.");
            PdfSource s = PdfSource.Open(Files.Full(path), 1);
            List<int> l = Range(pages, s.Pages.Count);
            foreach (int i in l)
            {
                Dictionary<string, object> p = s.Pages[i].Value;
                int now = (int)s.F.Num(p, "Rotate", 0);
                p["Rotate"] = (double)((((now + degrees) % 360) + 360) % 360);
            }
            List<int> every = Range(null, s.Pages.Count);
            Rewrite(s, output, every);
            return l.Count;
        }

        public static int Stamp(string path, string output, string text, string pages, double x, double y, double size, string color)
        {
            return Mark(path, output, text, pages, x, y, size, color, 1, 0);
        }

        public static int Watermark(string path, string output, string text, string pages, double opacity)
        {
            return Mark(path, output, text, pages, double.NaN, double.NaN, 0, "#808080", opacity <= 0 ? 0.18 : opacity, 45);
        }

        static int Mark(string path, string output, string text, string pages, double x, double y, double size, string color, double opacity, double angle)
        {
            PdfSource s = PdfSource.Open(Files.Full(path), 1);
            List<int> l = Range(pages, s.Pages.Count);
            System.Drawing.Color c = Picture.Paint(string.IsNullOrEmpty(color) ? "black" : color);
            byte[] enc = Encoding.GetEncoding(1252).GetBytes(text ?? "");
            foreach (int i in l)
            {
                Dictionary<string, object> p = s.Pages[i].Value;
                double[] box = PdfText.Box(s.F, s.F.Get(p, "CropBox") ?? s.F.Get(p, "MediaBox")) ?? new double[] { 0, 0, 612, 792 };
                double w = box[2] - box[0], h = box[3] - box[1];
                double fs = size > 0 ? size : angle != 0 ? Math.Min(w, h) / Math.Max(4, enc.Length * 0.55) : 12;
                double tw = TextWidth(enc) * fs / 1000.0;
                double px = double.IsNaN(x) ? box[0] + (w - tw * Math.Cos(angle * Math.PI / 180)) / 2 : box[0] + (x >= 0 ? x : w + x - tw);
                double py = double.IsNaN(y) ? box[1] + (h - tw * Math.Sin(angle * Math.PI / 180)) / 2 : box[1] + (y >= 0 ? y : h + y - fs);
                StringBuilder cs = new StringBuilder();
                cs.Append("q /MGGS gs ").Append(PdfBuild.Num(c.R / 255.0)).Append(' ').Append(PdfBuild.Num(c.G / 255.0)).Append(' ').Append(PdfBuild.Num(c.B / 255.0)).Append(" rg BT /MGF1 ").Append(PdfBuild.Num(fs)).Append(" Tf ");
                double a = angle * Math.PI / 180;
                cs.Append(PdfBuild.Num(Math.Cos(a))).Append(' ').Append(PdfBuild.Num(Math.Sin(a))).Append(' ').Append(PdfBuild.Num(-Math.Sin(a))).Append(' ').Append(PdfBuild.Num(Math.Cos(a))).Append(' ').Append(PdfBuild.Num(px)).Append(' ').Append(PdfBuild.Num(py)).Append(" Tm ");
                cs.Append(Literal(enc)).Append(" Tj ET Q");
                AddContent(s, p, cs.ToString(), opacity);
            }
            Rewrite(s, output, Range(null, s.Pages.Count));
            return l.Count;
        }

        static void AddContent(PdfSource s, Dictionary<string, object> page, string ops, double opacity)
        {
            Dictionary<string, object> res = s.F.Dict(s.F.Get(page, "Resources") ?? (page.ContainsKey("Resources") ? page["Resources"] : null));
            Dictionary<string, object> resCopy = res == null ? new Dictionary<string, object>() : new Dictionary<string, object>(res);
            Dictionary<string, object> fonts = s.F.Dict(resCopy.ContainsKey("Font") ? resCopy["Font"] : null);
            fonts = fonts == null ? new Dictionary<string, object>() : new Dictionary<string, object>(fonts);
            PdfNew font = new PdfNew();
            font.Dict["Type"] = new PdfName("Font"); font.Dict["Subtype"] = new PdfName("Type1"); font.Dict["BaseFont"] = new PdfName("Helvetica"); font.Dict["Encoding"] = new PdfName("WinAnsiEncoding");
            fonts["MGF1"] = font;
            resCopy["Font"] = fonts;
            Dictionary<string, object> gs = s.F.Dict(resCopy.ContainsKey("ExtGState") ? resCopy["ExtGState"] : null);
            gs = gs == null ? new Dictionary<string, object>() : new Dictionary<string, object>(gs);
            Dictionary<string, object> g = new Dictionary<string, object>();
            g["Type"] = new PdfName("ExtGState"); g["CA"] = Math.Max(0.01, Math.Min(1, opacity)); g["ca"] = Math.Max(0.01, Math.Min(1, opacity));
            gs["MGGS"] = g;
            resCopy["ExtGState"] = gs;
            page["Resources"] = resCopy;
            List<object> contents = new List<object>();
            PdfNew open = new PdfNew(); open.Data = Encoding.ASCII.GetBytes("q\n");
            contents.Add(open);
            object old = page.ContainsKey("Contents") ? page["Contents"] : null;
            object resolved = s.F.Resolve(old);
            if (resolved is List<object>) contents.AddRange((List<object>)resolved);
            else if (old != null) contents.Add(old);
            PdfNew close = new PdfNew(); close.Data = Encoding.ASCII.GetBytes("\nQ\n" + ops + "\n");
            contents.Add(close);
            page["Contents"] = contents;
        }

        static double TextWidth(byte[] enc)
        {
            double w = 0;
            string text = Encoding.GetEncoding(1252).GetString(enc);
            foreach (char c in text) { int cw = PdfText.StdWidth(PdfTables.WHelvetica, c); w += cw > 0 ? cw : 556; }
            return w;
        }

        internal static string Literal(byte[] b)
        {
            StringBuilder sb = new StringBuilder("(");
            foreach (byte c in b)
            {
                if (c == '(' || c == ')' || c == '\\') sb.Append('\\').Append((char)c);
                else if (c < 32 || c > 126) sb.Append('\\').Append(Convert.ToString(c, 8).PadLeft(3, '0'));
                else sb.Append((char)c);
            }
            return sb.Append(')').ToString();
        }

        public static List<PdfField> Fields(string path)
        {
            PdfSource s = PdfSource.Open(Files.Full(path), 1);
            List<PdfField> l = new List<PdfField>();
            foreach (FieldRef f in Walk(s)) l.Add(f.Info);
            return l;
        }

        sealed class FieldRef
        {
            public PdfField Info;
            public Dictionary<string, object> Field;
            public List<Dictionary<string, object>> Widgets = new List<Dictionary<string, object>>();
            public int Owner;
            public string Ft, Da;
            public int Ff, Q;
        }

        static List<FieldRef> Walk(PdfSource s)
        {
            List<FieldRef> l = new List<FieldRef>();
            Dictionary<string, object> af = s.F.Dict(s.Root.ContainsKey("AcroForm") ? s.Root["AcroForm"] : null);
            if (af == null) return l;
            Dictionary<int, int> pageOf = new Dictionary<int, int>();
            for (int i = 0; i < s.Pages.Count; i++)
            {
                List<object> annots = s.F.Resolve(s.F.Get(s.Pages[i].Value, "Annots") ?? (s.Pages[i].Value.ContainsKey("Annots") ? s.Pages[i].Value["Annots"] : null)) as List<object>;
                if (annots == null) continue;
                foreach (object a in annots) if (a is PdfRef && !pageOf.ContainsKey(((PdfRef)a).Num)) pageOf[((PdfRef)a).Num] = i + 1;
            }
            List<object> fields = s.F.Resolve(af.ContainsKey("Fields") ? af["Fields"] : null) as List<object>;
            if (fields == null) return l;
            string da = s.F.Text(af, "DA", null);
            foreach (object f in fields) Field(s, f, "", null, 0, da, 0, l, pageOf, new HashSet<int>(), 0);
            return l;
        }

        static void Field(PdfSource s, object node, string prefix, string ft, int ff, string da, int q, List<FieldRef> l, Dictionary<int, int> pageOf, HashSet<int> seen, int depth)
        {
            if (depth > 32) return;
            PdfRef r = node as PdfRef;
            int owner = r != null ? r.Num : 0;
            if (r != null) { if (seen.Contains(r.Num)) return; seen.Add(r.Num); }
            Dictionary<string, object> d = s.F.Dict(node);
            if (d == null) return;
            string t = s.F.Text(d, "T", r);
            string name = t == null ? prefix : prefix.Length > 0 ? prefix + "." + t : t;
            string myFt = PdfFile.Name(d, "FT") ?? ft;
            int myFf = d.ContainsKey("Ff") ? s.F.Int(d, "Ff") : ff;
            string myDa = s.F.Text(d, "DA", r) ?? da;
            int myQ = d.ContainsKey("Q") ? s.F.Int(d, "Q") : q;
            List<object> kids = s.F.Resolve(d.ContainsKey("Kids") ? d["Kids"] : null) as List<object>;
            List<Dictionary<string, object>> widgets = new List<Dictionary<string, object>>();
            int page = 0;
            bool hasFieldKids = false;
            if (kids != null)
                foreach (object k in kids)
                {
                    Dictionary<string, object> kd = s.F.Dict(k);
                    if (kd == null) continue;
                    if (kd.ContainsKey("T")) { hasFieldKids = true; Field(s, k, name, myFt, myFf, myDa, myQ, l, pageOf, seen, depth + 1); }
                    else { widgets.Add(kd); if (page == 0 && k is PdfRef && pageOf.ContainsKey(((PdfRef)k).Num)) page = pageOf[((PdfRef)k).Num]; }
                }
            if (hasFieldKids && widgets.Count == 0) return;
            if (t == null && widgets.Count == 0) return;
            if (PdfFile.Name(d, "Subtype") == "Widget") { widgets.Add(d); if (owner > 0 && pageOf.ContainsKey(owner)) page = pageOf[owner]; }
            FieldRef f = new FieldRef();
            f.Field = d; f.Widgets = widgets; f.Owner = owner; f.Ft = myFt; f.Ff = myFf; f.Da = myDa; f.Q = myQ;
            PdfField info = new PdfField();
            info.Name = name;
            info.Tip = System.Text.RegularExpressions.Regex.Replace(s.F.Text(d, "TU", r) ?? "", @"\s+", " ").Trim();
            if (info.Tip.Length > 110) info.Tip = info.Tip.Substring(0, 108).TrimEnd() + "\u2026";
            info.Page = page;
            info.ReadOnly = (myFf & 1) != 0;
            info.Required = (myFf & 2) != 0;
            info.Type = myFt == "Tx" ? ((myFf & 4096) != 0 ? "text (multi-line)" : "text") : myFt == "Btn" ? ((myFf & 65536) != 0 ? "button" : (myFf & 32768) != 0 ? "radio" : "checkbox") : myFt == "Ch" ? ((myFf & 131072) != 0 ? "dropdown" : "list") : myFt == "Sig" ? "signature" : "unknown";
            object v = s.F.Resolve(d.ContainsKey("V") ? d["V"] : null);
            if (v is PdfName) info.Value = ((PdfName)v).V;
            else if (v is PdfStr) info.Value = s.F.Text(d, "V", r) ?? "";
            else if (v is List<object>) { List<string> parts = new List<string>(); foreach (object x in (List<object>)v) if (x is PdfStr) parts.Add(PdfFile.TextString(((PdfStr)x).B)); info.Value = string.Join(", ", parts.ToArray()); }
            List<string> opts = new List<string>();
            if (myFt == "Ch")
            {
                List<object> o = s.F.Resolve(d.ContainsKey("Opt") ? d["Opt"] : null) as List<object>;
                if (o != null)
                    foreach (object x in o)
                    {
                        object e = s.F.Resolve(x);
                        if (e is List<object> && ((List<object>)e).Count > 1) e = s.F.Resolve(((List<object>)e)[1]);
                        if (e is PdfStr) opts.Add(Decrypted(s, (PdfStr)e, owner));
                    }
            }
            else if (myFt == "Btn")
                foreach (Dictionary<string, object> w in widgets)
                    foreach (string st in States(s, w)) if (!opts.Contains(st)) opts.Add(st);
            info.Options = opts.ToArray();
            f.Info = info;
            l.Add(f);
        }

        static string Decrypted(PdfSource s, PdfStr str, int owner)
        {
            byte[] b = str.B;
            if (s.F.Crypt != null && owner > 0 && !s.F.Packed(owner)) b = s.F.Crypt.Decrypt(b, owner, s.F.Gen(owner), false) ?? b;
            return PdfFile.TextString(b);
        }

        static List<string> States(PdfSource s, Dictionary<string, object> w)
        {
            List<string> l = new List<string>();
            Dictionary<string, object> ap = s.F.Dict(w.ContainsKey("AP") ? w["AP"] : null);
            Dictionary<string, object> n = ap == null ? null : s.F.Dict(ap.ContainsKey("N") ? ap["N"] : null);
            if (n != null) foreach (string k in n.Keys) if (k != "Off") l.Add(k);
            return l;
        }

        public static int Fill(string path, string output, Dictionary<string, string> values)
        {
            PdfSource s = PdfSource.Open(Files.Full(path), 1);
            List<FieldRef> fields = Walk(s);
            if (fields.Count == 0) throw new InvalidDataException("This PDF has no form fields to fill." + (s.Root.ContainsKey("AcroForm") ? "" : " To put text on it anyway, use Stamp with page coordinates."));
            Dictionary<string, object> af = s.F.Dict(s.Root["AcroForm"]);
            int filled = 0;
            List<string> unknown = new List<string>();
            foreach (KeyValuePair<string, string> kv in values)
            {
                FieldRef f = fields.Find(delegate(FieldRef x) { return x.Info.Name == kv.Key; }) ?? fields.Find(delegate(FieldRef x) { return string.Equals(x.Info.Name, kv.Key, StringComparison.OrdinalIgnoreCase); }) ?? fields.Find(delegate(FieldRef x) { return x.Info.Name.EndsWith("." + kv.Key, StringComparison.OrdinalIgnoreCase); });
                if (f == null) { unknown.Add(kv.Key); continue; }
                Set(s, af, f, kv.Value ?? "");
                filled++;
            }
            if (unknown.Count > 0)
            {
                List<string> names = new List<string>();
                foreach (FieldRef f in fields) names.Add(f.Info.Name);
                throw new ArgumentException("No field named " + string.Join(", ", unknown.ToArray()) + ". The fields are: " + string.Join(", ", names.ToArray()));
            }
            af.Remove("XFA");
            Rewrite(s, output, Range(null, s.Pages.Count));
            return filled;
        }

        static void Set(PdfSource s, Dictionary<string, object> af, FieldRef f, string value)
        {
            if (f.Ft == "Btn" && (f.Ff & 65536) == 0)
            {
                string on = null;
                string v = value.Trim();
                bool off = v.Length == 0 || v.Equals("off", StringComparison.OrdinalIgnoreCase) || v.Equals("false", StringComparison.OrdinalIgnoreCase) || v.Equals("no", StringComparison.OrdinalIgnoreCase) || v == "0";
                foreach (string st in f.Info.Options) if (string.Equals(st, v, StringComparison.OrdinalIgnoreCase)) on = st;
                if (on == null && !off && f.Info.Options.Length > 0 && (f.Ff & 32768) == 0) on = f.Info.Options[0];
                if (on == null && !off) throw new ArgumentException("\"" + value + "\" is not a choice for " + f.Info.Name + ". Choices: " + string.Join(", ", f.Info.Options));
                f.Field["V"] = new PdfName(off ? "Off" : on);
                foreach (Dictionary<string, object> w in f.Widgets)
                    w["AS"] = new PdfName(!off && States(s, w).Contains(on) ? on : "Off");
                return;
            }
            f.Field["V"] = new PdfText2(Utf16(value));
            if (f.Ft == "Ch")
            {
                int idx = Array.FindIndex(f.Info.Options, delegate(string o) { return o == value; });
                if (idx >= 0) f.Field["I"] = new List<object> { (double)idx };
                else f.Field.Remove("I");
            }
            foreach (Dictionary<string, object> w in f.Widgets) w["AP"] = Appearance(s, af, f, w, value);
            byte[] round = Encoding.GetEncoding(1252).GetBytes(value);
            if (Encoding.GetEncoding(1252).GetString(round) != value) af["NeedAppearances"] = true;
        }

        static byte[] Utf16(string v)
        {
            bool ascii = true;
            foreach (char c in v) if (c > 126 || c < 32 && c != '\n' && c != '\r' && c != '\t') ascii = false;
            if (ascii) return Encoding.ASCII.GetBytes(v);
            byte[] b = Encoding.BigEndianUnicode.GetBytes(v);
            byte[] r = new byte[b.Length + 2];
            r[0] = 0xFE; r[1] = 0xFF;
            Buffer.BlockCopy(b, 0, r, 2, b.Length);
            return r;
        }

        static Dictionary<string, object> Appearance(PdfSource s, Dictionary<string, object> af, FieldRef f, Dictionary<string, object> w, string value)
        {
            double[] rect = PdfText.Box(s.F, s.F.Get(w, "Rect")) ?? new double[] { 0, 0, 100, 20 };
            double width = Math.Abs(rect[2] - rect[0]), height = Math.Abs(rect[3] - rect[1]);
            string da = f.Da ?? "/Helv 0 Tf 0 g";
            Match m = Regex.Match(da, @"/([^\s/]+)\s+([\d.]+)\s+Tf");
            string fontName = m.Success ? m.Groups[1].Value : "Helv";
            double size = m.Success ? double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
            Match col = Regex.Match(da, @"(?:-?\d*\.?\d+\s+){4}k\b|(?:-?\d*\.?\d+\s+){3}rg\b|(?:-?\d*\.?\d+\s+)g\b");
            string color = col.Success ? col.Value : "0 g";
            Dictionary<string, object> dr = s.F.Dict(af.ContainsKey("DR") ? af["DR"] : null);
            Dictionary<string, object> drFonts = dr == null ? null : s.F.Dict(dr.ContainsKey("Font") ? dr["Font"] : null);
            object fontRef = drFonts != null && drFonts.ContainsKey(fontName) ? drFonts[fontName] : null;
            if (fontRef == null)
            {
                PdfNew helv = new PdfNew();
                helv.Dict["Type"] = new PdfName("Font"); helv.Dict["Subtype"] = new PdfName("Type1"); helv.Dict["BaseFont"] = new PdfName("Helvetica"); helv.Dict["Encoding"] = new PdfName("WinAnsiEncoding");
                fontRef = helv;
                fontName = "Helv";
            }
            bool multi = (f.Ff & 4096) != 0;
            byte[] enc = Encoding.GetEncoding(1252).GetBytes(value.Replace("\r\n", "\n"));
            double inner = width - 4;
            if (size <= 0) size = multi ? 10 : Math.Max(4, Math.Min(12, (height - 3) * 0.75));
            List<byte[]> lines = new List<byte[]>();
            if (multi) lines = Wrap(enc, inner, size);
            else
            {
                double tw = TextWidth(enc) * size / 1000.0;
                if (tw > inner && tw > 0) size = Math.Max(4, size * inner / tw);
                lines.Add(enc);
            }
            StringBuilder cs = new StringBuilder();
            Dictionary<string, object> mk = s.F.Dict(w.ContainsKey("MK") ? w["MK"] : null);
            string bg = mk == null ? null : ColorOp(s.F.Resolve(mk.ContainsKey("BG") ? mk["BG"] : null) as List<object>, false);
            string bc = mk == null ? null : ColorOp(s.F.Resolve(mk.ContainsKey("BC") ? mk["BC"] : null) as List<object>, true);
            Dictionary<string, object> bs = s.F.Dict(w.ContainsKey("BS") ? w["BS"] : null);
            double bw = bs != null && bs.ContainsKey("W") ? s.F.Num(bs, "W", 1) : 1;
            if (bg != null) cs.Append("q ").Append(bg).Append(" 0 0 ").Append(PdfBuild.Num(width)).Append(' ').Append(PdfBuild.Num(height)).Append(" re f Q ");
            if (bc != null && bw > 0) cs.Append("q ").Append(bc).Append(' ').Append(PdfBuild.Num(bw)).Append(" w ").Append(PdfBuild.Num(bw / 2)).Append(' ').Append(PdfBuild.Num(bw / 2)).Append(' ').Append(PdfBuild.Num(width - bw)).Append(' ').Append(PdfBuild.Num(height - bw)).Append(" re S Q ");
            cs.Append("/Tx BMC q BT /").Append(fontName).Append(' ').Append(PdfBuild.Num(size)).Append(" Tf ").Append(color).Append(' ');
            double lead = size * 1.15;
            double y = multi ? height - 2 - size : (height - size * 0.78) / 2;
            for (int i = 0; i < lines.Count; i++)
            {
                double tw = TextWidth(lines[i]) * size / 1000.0;
                double x = f.Q == 1 ? (width - tw) / 2 : f.Q == 2 ? width - 2 - tw : 2;
                cs.Append("1 0 0 1 ").Append(PdfBuild.Num(x)).Append(' ').Append(PdfBuild.Num(y - i * lead)).Append(" Tm ").Append(Literal(lines[i])).Append(" Tj ");
            }
            cs.Append("ET Q EMC");
            PdfNew ap = new PdfNew();
            ap.Dict["Type"] = new PdfName("XObject");
            ap.Dict["Subtype"] = new PdfName("Form");
            ap.Dict["BBox"] = new List<object> { 0.0, 0.0, width, height };
            Dictionary<string, object> fonts = new Dictionary<string, object>();
            fonts[fontName] = fontRef;
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["Font"] = fonts;
            ap.Dict["Resources"] = res;
            ap.Data = Encoding.GetEncoding(1252).GetBytes(cs.ToString());
            Dictionary<string, object> apd = new Dictionary<string, object>();
            apd["N"] = ap;
            return apd;
        }

        static string ColorOp(List<object> c, bool stroke)
        {
            if (c == null) return null;
            List<string> n = new List<string>();
            foreach (object o in c) if (o is double) n.Add(PdfBuild.Num((double)o));
            string op = n.Count == 1 ? "g" : n.Count == 3 ? "rg" : n.Count == 4 ? "k" : null;
            if (op == null) return null;
            return string.Join(" ", n.ToArray()) + " " + (stroke ? op.ToUpperInvariant() : op);
        }

        static List<byte[]> Wrap(byte[] text, double room, double size)
        {
            List<byte[]> lines = new List<byte[]>();
            foreach (string para in Encoding.GetEncoding(1252).GetString(text).Split('\n'))
            {
                string line = "";
                foreach (string word in para.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && TextWidth(Encoding.GetEncoding(1252).GetBytes(next)) * size / 1000.0 > room) { lines.Add(Encoding.GetEncoding(1252).GetBytes(line)); line = word; }
                    else line = next;
                }
                lines.Add(Encoding.GetEncoding(1252).GetBytes(line));
            }
            return lines;
        }

        internal static string Clear(string full)
        {
            try
            {
                PdfChange c = new PdfChange(File.ReadAllBytes(full), Path.GetFileName(full));
                if (c.F.Crypt == null) return full;
                string at = Path.Combine(Path.GetTempPath(), "mingent-" + Guid.NewGuid().ToString("N") + ".pdf");
                File.WriteAllBytes(at, c.Save(true));
                return at;
            }
            catch (InvalidDataException) { return full; }
        }

        public static List<string> Render(string path, string pages, string outputFolder, int widthPx)
        {
            string full = Files.Full(path), clear = Clear(full);
            List<int> l;
            List<byte[]> png;
            try
            {
                List<double[]> sizes;
                l = Range(pages, WinRt.PdfPageCount(clear, null));
                png = WinRt.PdfPages(clear, null, l, widthPx, out sizes);
            }
            finally { if (clear != full) File.Delete(clear); }
            string dir = Files.Full(string.IsNullOrEmpty(outputFolder) ? Path.GetDirectoryName(full) : outputFolder);
            Directory.CreateDirectory(dir);
            List<string> made = new List<string>();
            for (int i = 0; i < l.Count; i++)
            {
                string name = Path.Combine(dir, Path.GetFileNameWithoutExtension(full) + "-page" + (l[i] + 1).ToString(CultureInfo.InvariantCulture) + ".png");
                File.WriteAllBytes(name, png[i]);
                made.Add(name);
            }
            return made;
        }

        public static string ReadScanned(string path, string pages, string language)
        {
            string full = Files.Full(path), clear = Clear(full);
            List<int> l;
            List<byte[]> png;
            try
            {
                List<double[]> sizes;
                l = Range(pages, WinRt.PdfPageCount(clear, null));
                png = WinRt.PdfPages(clear, null, l, 2400, out sizes);
            }
            finally { if (clear != full) File.Delete(clear); }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < l.Count; i++)
            {
                string used;
                sb.Append("## Page ").Append(l[i] + 1).Append('\n');
                sb.Append(Ocr.Text(WinRt.Ocr(png[i], language, out used)));
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
