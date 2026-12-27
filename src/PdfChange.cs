using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    sealed class PdfChange
    {
        public readonly PdfSource S;
        readonly byte[] data;
        readonly SortedDictionary<int, object> now = new SortedDictionary<int, object>();
        readonly int root;

        public PdfChange(byte[] data, string name)
        {
            this.data = data;
            S = PdfSource.Read(data, name, 1);
            PdfRef r = S.F.Trailer["Root"] as PdfRef;
            root = r == null ? 0 : r.Num;
        }

        public static PdfChange Open(string path) { return new PdfChange(File.ReadAllBytes(path), path); }

        public PdfFile F { get { return S.F; } }
        public int Count { get { return S.Pages.Count; } }

        public Dictionary<string, object> Page(int i) { now[S.Pages[i].Key] = S.Pages[i].Value; return S.Pages[i].Value; }

        public PdfRef PageRef(int i) { return new PdfRef { Num = S.Pages[i].Key, Gen = F.Gen(S.Pages[i].Key) }; }

        public Dictionary<string, object> Catalog() { if (root > 0) now[root] = S.Root; return S.Root; }

        public Dictionary<string, object> Own(Dictionary<string, object> d, string key)
        {
            object v;
            d.TryGetValue(key, out v);
            Dictionary<string, object> own = F.Dict(v);
            if (own == null) { own = new Dictionary<string, object>(); d[key] = own; }
            else if (v is PdfRef) now[((PdfRef)v).Num] = F.Resolve(v);
            return own;
        }

        public List<object> OwnList(Dictionary<string, object> d, string key)
        {
            object v;
            d.TryGetValue(key, out v);
            List<object> own = F.Resolve(v) as List<object>;
            if (own == null) { own = new List<object>(); d[key] = own; }
            else if (v is PdfRef) now[((PdfRef)v).Num] = own;
            return own;
        }

        public void Set(int num, object o) { F.Put(num, o); now[num] = o; }

        public void Touch(int num) { now[num] = F.Resolve(new PdfRef { Num = num }); }

        public string Add(int page, string kind, string stem, object what)
        {
            Dictionary<string, object> res = Own(Page(page), "Resources"), box = Own(res, kind);
            return Name(box, stem, what);
        }

        public static string Name(Dictionary<string, object> box, string stem, object what)
        {
            foreach (KeyValuePair<string, object> kv in box) if (ReferenceEquals(kv.Value, what)) return kv.Key;
            for (int i = 1; ; i++)
            {
                string n = stem + i.ToString(CultureInfo.InvariantCulture);
                if (box.ContainsKey(n)) continue;
                box[n] = what;
                return n;
            }
        }

        public void Draw(int page, string ops, bool under)
        {
            Dictionary<string, object> p = Page(page);
            object old;
            p.TryGetValue("Contents", out old);
            List<object> all = new List<object>(), had = F.Resolve(old) as List<object>;
            PdfNew mine = new PdfNew { Data = Encoding.GetEncoding(28591).GetBytes("q\n" + ops + "\nQ\n") };
            if (under) all.Add(mine);
            all.Add(new PdfNew { Data = Encoding.ASCII.GetBytes("q\n") });
            if (had != null) all.AddRange(had); else if (old != null) all.Add(old);
            all.Add(new PdfNew { Data = Encoding.ASCII.GetBytes("\nQ\n") });
            if (!under) all.Add(mine);
            p["Contents"] = all;
        }

        public byte[] Save(bool whole) { return Save(whole, null, null); }

        public byte[] Save(bool whole, string open, string owner)
        {
            long last;
            bool table;
            if (whole || F.Crypt != null || root == 0 || !Tail(out last, out table)) return Fresh(open, owner);
            using (MemoryStream ms = new MemoryStream())
            {
                ms.Write(data, 0, data.Length);
                if (data[data.Length - 1] != 10) ms.WriteByte(10);
                next = F.Size;
                news.Clear();
                queue.Clear();
                foreach (KeyValuePair<int, object> kv in now) queue.Enqueue(kv);
                SortedDictionary<int, long> at = new SortedDictionary<int, long>();
                object infoRef;
                F.Trailer.TryGetValue("Info", out infoRef);
                while (queue.Count > 0)
                {
                    KeyValuePair<int, object> kv = queue.Dequeue();
                    at[kv.Key] = ms.Position;
                    PdfBuild.Put(ms, N(kv.Key) + " " + N(F.Gen(kv.Key)) + " obj\n");
                    PdfNew st = kv.Value as PdfNew;
                    if (st == null) PdfBuild.Write(ms, Fix(kv.Value, 0));
                    else
                    {
                        Dictionary<string, object> d = (Dictionary<string, object>)Fix(st.Dict, 0);
                        if (st.Data != null) d["Length"] = (double)st.Data.Length;
                        PdfBuild.Write(ms, d);
                        if (st.Data != null) { PdfBuild.Put(ms, "\nstream\r\n"); ms.Write(st.Data, 0, st.Data.Length); PdfBuild.Put(ms, "\r\nendstream"); }
                    }
                    PdfBuild.Put(ms, "\nendobj\n");
                }
                long xref = ms.Position;
                int own = next;
                if (!table) { at[own] = xref; next++; }
                Dictionary<string, object> t = new Dictionary<string, object>();
                t["Size"] = (double)next;
                foreach (string k in new[] { "Root", "Info", "ID" }) { object v; if (F.Trailer.TryGetValue(k, out v)) t[k] = v; }
                t["Prev"] = (double)last;
                List<int> nums = new List<int>(at.Keys);
                List<object> index = new List<object>();
                StringBuilder rows = new StringBuilder("xref\n");
                MemoryStream bin = new MemoryStream();
                for (int i = 0; i < nums.Count; )
                {
                    int j = i;
                    while (j + 1 < nums.Count && nums[j + 1] == nums[j] + 1) j++;
                    rows.Append(N(nums[i])).Append(' ').Append(N(j - i + 1)).Append('\n');
                    index.Add((double)nums[i]);
                    index.Add((double)(j - i + 1));
                    for (; i <= j; i++)
                    {
                        long p = at[nums[i]];
                        int g = nums[i] == own ? 0 : F.Gen(nums[i]);
                        rows.Append(p.ToString("0000000000", CultureInfo.InvariantCulture)).Append(' ').Append(g.ToString("00000", CultureInfo.InvariantCulture)).Append(" n\r\n");
                        bin.WriteByte(1);
                        for (int b = 32; b >= 0; b -= 8) bin.WriteByte((byte)(p >> b));
                        bin.WriteByte((byte)(g >> 8));
                        bin.WriteByte((byte)g);
                    }
                }
                if (table)
                {
                    PdfBuild.Put(ms, rows + "trailer\n");
                    PdfBuild.Write(ms, t);
                }
                else
                {
                    t["Type"] = new PdfName("XRef");
                    t["W"] = new List<object> { 1.0, 5.0, 2.0 };
                    t["Index"] = index;
                    t["Length"] = (double)bin.Length;
                    PdfBuild.Put(ms, N(own) + " 0 obj\n");
                    PdfBuild.Write(ms, t);
                    PdfBuild.Put(ms, "\nstream\r\n");
                    bin.WriteTo(ms);
                    PdfBuild.Put(ms, "\r\nendstream\nendobj");
                }
                PdfBuild.Put(ms, "\nstartxref\n" + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
                return ms.ToArray();
            }
        }

        byte[] Fresh(string open, string owner)
        {
            PdfBuild b = new PdfBuild();
            for (int i = 0; i < Count; i++) b.AddPage(S, i);
            Dictionary<string, object> cat = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> kv in S.Root) if (kv.Key != "Type" && kv.Key != "Pages") cat[kv.Key] = b.Copy(S, kv.Value, root);
            return b.Save(cat, Pdf.Info(b, S), open, owner);
        }

        int next;
        readonly Dictionary<PdfNew, int> news = new Dictionary<PdfNew, int>();
        readonly Queue<KeyValuePair<int, object>> queue = new Queue<KeyValuePair<int, object>>();

        static string N(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        object Fix(object o, int depth)
        {
            if (depth > 200) return null;
            PdfNew nw = o as PdfNew;
            if (nw != null)
            {
                int n;
                if (!news.TryGetValue(nw, out n)) { n = next++; news[nw] = n; queue.Enqueue(new KeyValuePair<int, object>(n, nw)); }
                return new PdfRef { Num = n };
            }
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (d != null)
            {
                Dictionary<string, object> c = new Dictionary<string, object>();
                foreach (KeyValuePair<string, object> kv in d) c[kv.Key] = Fix(kv.Value, depth + 1);
                return c;
            }
            List<object> l = o as List<object>;
            return l == null ? o : l.ConvertAll(delegate(object x) { return Fix(x, depth + 1); });
        }

        bool Tail(out long last, out bool table)
        {
            last = 0;
            table = false;
            int p = -1;
            for (int q = Math.Max(0, data.Length - 2048); (q = PdfFile.Find(data, "startxref", q)) >= 0; q += 9) p = q;
            if (p < 0) return false;
            object v = new PdfLexer(data, p + 9, data.Length).Read();
            if (!(v is double)) return false;
            last = (long)(double)v;
            if (last <= 0 || last >= data.Length - 8) return false;
            PdfLexer lx = new PdfLexer(data, (int)last, data.Length);
            if (lx.Keyword("xref")) { table = true; return true; }
            return lx.Read() is double && lx.Read() is double && lx.Keyword("obj");
        }

        public static PdfNew Stream(byte[] raw)
        {
            PdfNew n = new PdfNew();
            using (MemoryStream ms = new MemoryStream())
            {
                ms.WriteByte(0x78);
                ms.WriteByte(0xDA);
                using (DeflateStream z = new DeflateStream(ms, CompressionLevel.Optimal, true)) z.Write(raw, 0, raw.Length);
                uint a = 1, b = 0;
                foreach (byte x in raw) { a = (a + x) % 65521; b = (b + a) % 65521; }
                ms.WriteByte((byte)(b >> 8)); ms.WriteByte((byte)b); ms.WriteByte((byte)(a >> 8)); ms.WriteByte((byte)a);
                n.Data = ms.ToArray();
            }
            n.Dict["Filter"] = new PdfName("FlateDecode");
            return n;
        }

        public double[] Box(int page)
        {
            Dictionary<string, object> p = S.Pages[page].Value;
            return PdfText.Box(F, F.Get(p, "CropBox") ?? F.Get(p, "MediaBox")) ?? new double[] { 0, 0, 612, 792 };
        }

        public int Turn(int page) { return (((int)F.Num(S.Pages[page].Value, "Rotate", 0) % 360) + 360) % 360; }
    }

    sealed class PdfType
    {
        readonly TtfFont t;
        readonly HashSet<int> used = new HashSet<int>();
        readonly Dictionary<int, int> uni = new Dictionary<int, int>();
        readonly Dictionary<int, string> text = new Dictionary<int, string>();
        public readonly PdfNew Font = new PdfNew();
        readonly PdfNew file = new PdfNew(), map = new PdfNew(), cid = new PdfNew(), about = new PdfNew();

        PdfType(TtfFont f) { t = f; }

        public string Family { get { return t.Name; } }

        static readonly string[][] Known =
        {
            new[] { "arial", "arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf" }, new[] { "helvetica", "arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf" }, new[] { "timesnewroman", "times.ttf", "timesbd.ttf", "timesi.ttf", "timesbi.ttf" }, new[] { "times", "times.ttf", "timesbd.ttf", "timesi.ttf", "timesbi.ttf" },
            new[] { "calibri", "calibri.ttf", "calibrib.ttf", "calibrii.ttf", "calibriz.ttf" }, new[] { "carlito", "calibri.ttf", "calibrib.ttf", "calibrii.ttf", "calibriz.ttf" }, new[] { "cambria", "cambria.ttc", "cambriab.ttf", "cambriai.ttf", "cambriaz.ttf" }, new[] { "segoeui", "segoeui.ttf", "segoeuib.ttf", "segoeuii.ttf", "segoeuiz.ttf" }, new[] { "verdana", "verdana.ttf", "verdanab.ttf", "verdanai.ttf", "verdanaz.ttf" },
            new[] { "georgia", "georgia.ttf", "georgiab.ttf", "georgiai.ttf", "georgiaz.ttf" }, new[] { "tahoma", "tahoma.ttf", "tahomabd.ttf", "tahoma.ttf", "tahomabd.ttf" }, new[] { "trebuchet", "trebuc.ttf", "trebucbd.ttf", "trebucit.ttf", "trebucbi.ttf" }, new[] { "garamond", "GARA.TTF", "GARABD.TTF", "GARAIT.TTF", "GARABD.TTF" }, new[] { "couriernew", "cour.ttf", "courbd.ttf", "couri.ttf", "courbi.ttf" },
            new[] { "courier", "cour.ttf", "courbd.ttf", "couri.ttf", "courbi.ttf" }, new[] { "consolas", "consola.ttf", "consolab.ttf", "consolai.ttf", "consolaz.ttf" }, new[] { "segoescript", "segoesc.ttf", "segoescb.ttf", "segoesc.ttf", "segoescb.ttf" }, new[] { "segoeprint", "segoepr.ttf", "segoeprb.ttf", "segoepr.ttf", "segoeprb.ttf" }, new[] { "inkfree", "Inkfree.ttf", "Inkfree.ttf", "Inkfree.ttf", "Inkfree.ttf" },
            new[] { "constantia", "constan.ttf", "constanb.ttf", "constani.ttf", "constanz.ttf" }, new[] { "candara", "Candara.ttf", "Candarab.ttf", "Candarai.ttf", "Candaraz.ttf" }, new[] { "corbel", "corbel.ttf", "corbelb.ttf", "corbeli.ttf", "corbelz.ttf" }, new[] { "liberationsans", "arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf" }, new[] { "liberationserif", "times.ttf", "timesbd.ttf", "timesi.ttf", "timesbi.ttf" }
        };

        static readonly Dictionary<string, string> Spare = new Dictionary<string, string>
        {
            { "arial.ttf", "LiberationSans-Regular.ttf" }, { "arialbd.ttf", "LiberationSans-Bold.ttf" }, { "ariali.ttf", "LiberationSans-Italic.ttf" }, { "arialbi.ttf", "LiberationSans-BoldItalic.ttf" }, { "times.ttf", "LiberationSerif-Regular.ttf" }, { "timesbd.ttf", "LiberationSerif-Bold.ttf" }, { "timesi.ttf", "LiberationSerif-Italic.ttf" }, { "timesbi.ttf", "LiberationSerif-BoldItalic.ttf" }, { "cour.ttf", "LiberationMono-Regular.ttf" }, { "courbd.ttf", "LiberationMono-Bold.ttf" }, { "calibri.ttf", "Carlito-Regular.ttf" }, { "calibrib.ttf", "Carlito-Bold.ttf" }, { "calibrii.ttf", "Carlito-Italic.ttf" }, { "calibriz.ttf", "Carlito-BoldItalic.ttf" }
        };

        public static string Plain(string name)
        {
            string n = name ?? "";
            if (n.Length > 7 && n[6] == '+') n = n.Substring(7);
            return Regex.Replace(n, @"[^A-Za-z0-9]", "").ToLowerInvariant();
        }

        public static bool Heavy(string name) { return Regex.IsMatch(name ?? "", @"bold|black|heavy|semibold|demi|700|600|800", RegexOptions.IgnoreCase); }

        public static bool Slanted(string name) { return Regex.IsMatch(name ?? "", @"italic|oblique", RegexOptions.IgnoreCase); }

        [ThreadStatic] public static Func<string, int, bool, byte[]> Fetch;

        static int Weight(string name)
        {
            string n = name ?? "";
            return Regex.IsMatch(n, "semi.?bold|demi", RegexOptions.IgnoreCase) ? 600 : Regex.IsMatch(n, "extra.?bold|ultra.?bold", RegexOptions.IgnoreCase) ? 800 : Regex.IsMatch(n, "bold", RegexOptions.IgnoreCase) ? 700 : Regex.IsMatch(n, "black|heavy", RegexOptions.IgnoreCase) ? 900 : Regex.IsMatch(n, "medium", RegexOptions.IgnoreCase) ? 500 : Regex.IsMatch(n, "extra.?light|ultra.?light", RegexOptions.IgnoreCase) ? 200 : Regex.IsMatch(n, "light", RegexOptions.IgnoreCase) ? 300 : Regex.IsMatch(n, "thin|hairline", RegexOptions.IgnoreCase) ? 100 : 400;
        }

        static string Parted(string name)
        {
            string n = Regex.Replace(name ?? "", @"^[A-Z]{6}\+", "");
            n = Regex.Replace(n, @"[-,].*$", "");
            n = Regex.Replace(n, @"(Semi|Extra|Ultra|Demi)?(Bold|Light|Medium|Black|Thin|Regular|Italic|Oblique)+$|(MT|PS|PSMT)$", "");
            return Regex.Replace(n, @"(?<=[a-z])(?=[A-Z0-9])|(?<=[A-Z])(?=[A-Z][a-z])", " ").Trim();
        }

        public static PdfType Named(string name, string family, int weight, bool italic, string need, bool only)
        {
            string plain = Plain(name);
            if (weight <= 0) weight = Weight(name);
            italic |= Slanted(name);
            int at = (weight >= 600 ? 1 : 0) + (italic ? 2 : 0);
            PdfType k = null;
            foreach (string[] f in Known)
                if (plain.StartsWith(f[0], StringComparison.Ordinal) && !(f[0] == "times" && plain.StartsWith("timesten", StringComparison.Ordinal))) { k = Load(f[1 + at], need); if (k != null) return k; }
            string asked = string.IsNullOrEmpty(family) ? Parted(name) : family;
            byte[] own = Fetch == null || asked.Length < 3 ? null : Fetch(asked, weight, italic);
            TtfFont got = own == null ? null : TtfFont.Read(own, asked, 0);
            if (got != null && got.Embeddable) { k = new PdfType(got); if (k.Has(need)) return k; }
            return only ? null : Any(at, need, false, false);
        }

        public static PdfType Any(int at, string need, bool serif, bool even)
        {
            foreach (string f in even ? new[] { "consolas", "courier" } : serif ? new[] { "times", "georgia", "cambria" } : new[] { "arial", "segoeui", "calibri" })
                foreach (string[] k in Known) if (k[0] == f) { PdfType t = Load(k[1 + at], need); if (t != null) return t; }
            foreach (string f in new[] { "segoeui.ttf", "arial.ttf", "seguisym.ttf", "msyh.ttc", "YuGothR.ttc", "malgun.ttf", "Nirmala.ttf", "LeelawUI.ttf", "DejaVuSans.ttf", "wqy-zenhei.ttc" }) { PdfType t = Load(f, need); if (t != null) return t; }
            return null;
        }

        static PdfType Load(string file, string need)
        {
            string path = Path.IsPathRooted(file) ? file : FontFiles.Find(file), other;
            if (path == null && Spare.TryGetValue(file, out other)) path = FontFiles.Find(other);
            TtfFont f = null;
            try { f = path == null || !File.Exists(path) ? null : TtfFont.Load(path, 0); }
            catch (Exception) { }
            if (f == null || !f.Embeddable) return null;
            PdfType t = new PdfType(f);
            return t.Has(need) ? t : null;
        }

        public bool Has(string s)
        {
            foreach (int cp in Points(s)) if (cp != 10 && cp != 13 && t.Glyph(cp) <= 0) return false;
            return true;
        }

        static List<int> Points(string s)
        {
            List<int> l = new List<int>();
            for (int i = 0; i < (s ?? "").Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length) { l.Add(char.ConvertToUtf32(s[i], s[i + 1])); i++; }
                else l.Add(s[i] == '\u00A0' ? 32 : s[i]);
            }
            return l;
        }

        public string Codes(string s, out double width, out int count)
        {
            StringBuilder sb = new StringBuilder();
            width = 0;
            count = 0;
            foreach (int cp in Points(s))
            {
                int g = Math.Max(0, t.Glyph(cp));
                used.Add(g);
                uni[cp] = g;
                text[g] = char.ConvertFromUtf32(cp);
                sb.Append(g.ToString("X4", CultureInfo.InvariantCulture));
                width += t.Advance(g) * 1000.0 / t.UnitsPerEm;
                count++;
            }
            return sb.ToString();
        }

        public double Width(string s) { double w = 0; foreach (int cp in Points(s)) w += t.Advance(Math.Max(0, t.Glyph(cp))) * 1000.0 / t.UnitsPerEm; return w; }
        public double Up { get { return t.CapHeight > 0 ? t.CapHeight / (double)t.UnitsPerEm : .72; } }

        public void Finish()
        {
            double k = 1000.0 / t.UnitsPerEm;
            byte[] sub = t.Subset(used, uni);
            string name = "MGTEXT+" + Regex.Replace(t.Name, @"[^A-Za-z0-9\-]", "");
            PdfNew z = PdfChange.Stream(sub);
            file.Data = z.Data;
            file.Dict["Filter"] = new PdfName("FlateDecode"); file.Dict["Length1"] = (double)sub.Length;
            Dictionary<string, object> d = about.Dict;
            d["Type"] = new PdfName("FontDescriptor"); d["FontName"] = new PdfName(name); d["Flags"] = (double)t.Flags; d["ItalicAngle"] = t.ItalicAngle; d["StemV"] = t.Weight >= 600 ? 120.0 : 80.0;
            d["FontBBox"] = new List<object> { Math.Round(t.XMin * k), Math.Round(t.YMin * k), Math.Round(t.XMax * k), Math.Round(t.YMax * k) };
            d["Ascent"] = Math.Round(t.Ascent * k); d["Descent"] = Math.Round(t.Descent * k); d["CapHeight"] = Math.Round(t.CapHeight * k); d["FontFile2"] = file;
            List<int> gids = new List<int>(used);
            gids.Sort();
            List<object> w = new List<object>();
            StringBuilder cm = new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
            for (int i = 0; i < gids.Count; i += 100)
            {
                int n = Math.Min(100, gids.Count - i);
                cm.Append(n).Append(" beginbfchar\n");
                for (int j = i; j < i + n; j++)
                {
                    string u;
                    if (!text.TryGetValue(gids[j], out u)) u = "\uFFFD";
                    cm.Append('<').Append(gids[j].ToString("X4", CultureInfo.InvariantCulture)).Append("> <");
                    foreach (char ch in u) cm.Append(((int)ch).ToString("X4", CultureInfo.InvariantCulture));
                    cm.Append(">\n");
                }
                cm.Append("endbfchar\n");
            }
            foreach (int g in gids) { w.Add((double)g); w.Add(new List<object> { Math.Round(t.Advance(g) * k) }); }
            PdfNew m = PdfChange.Stream(Encoding.ASCII.GetBytes(cm.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n").ToString()));
            map.Data = m.Data;
            map.Dict["Filter"] = new PdfName("FlateDecode");
            Dictionary<string, object> info = new Dictionary<string, object>();
            info["Registry"] = new PdfText2(Encoding.ASCII.GetBytes("Adobe")); info["Ordering"] = new PdfText2(Encoding.ASCII.GetBytes("Identity")); info["Supplement"] = 0.0;
            d = cid.Dict;
            d["Type"] = new PdfName("Font"); d["Subtype"] = new PdfName("CIDFontType2"); d["BaseFont"] = new PdfName(name); d["CIDSystemInfo"] = info; d["FontDescriptor"] = about; d["DW"] = 1000.0; d["W"] = w; d["CIDToGIDMap"] = new PdfName("Identity");
            d = Font.Dict;
            d["Type"] = new PdfName("Font"); d["Subtype"] = new PdfName("Type0"); d["BaseFont"] = new PdfName(name); d["Encoding"] = new PdfName("Identity-H"); d["DescendantFonts"] = new List<object> { cid }; d["ToUnicode"] = map;
        }
    }
}
