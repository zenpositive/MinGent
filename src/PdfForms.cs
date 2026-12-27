using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MinGent.Workspace
{
    static class PdfFinish
    {
        const string Here = "https://blank.invalid/";

        public static Dictionary<string, object> Places(byte[] pdf)
        {
            Dictionary<string, object> found = new Dictionary<string, object>();
            PdfSource s = PdfSource.Read(pdf, "page.pdf", 1);
            Dictionary<int, int> at = new Dictionary<int, int>();
            for (int i = 0; i < s.Pages.Count; i++) at[s.Pages[i].Key] = i + 1;
            Dictionary<string, object> d = s.F.Dict(s.Root.ContainsKey("Dests") ? s.Root["Dests"] : null);
            if (d == null) return found;
            foreach (KeyValuePair<string, object> kv in d)
            {
                object v = s.F.Resolve(kv.Value);
                if (v is Dictionary<string, object>) v = s.F.Get((Dictionary<string, object>)v, "D");
                List<object> l = v as List<object>;
                int page;
                byte[] raw = Encoding.GetEncoding(28591).GetBytes(kv.Key);
                if (l != null && l.Count > 0 && l[0] is PdfRef && at.TryGetValue(((PdfRef)l[0]).Num, out page)) found[Encoding.UTF8.GetString(raw)] = (double)page;
            }
            return found;
        }

        static PdfText2 T(string s)
        {
            foreach (char c in s) if (c > 126 || c < 32) { List<byte> b = new List<byte> { 0xFE, 0xFF }; b.AddRange(Encoding.BigEndianUnicode.GetBytes(s)); return new PdfText2(b.ToArray()); }
            return new PdfText2(Encoding.ASCII.GetBytes(s));
        }

        static string N(double v) { return PdfBuild.Num(Math.Round(v, 3)); }

        static PdfNew Look(double w, double h, string ops, Dictionary<string, object> fonts)
        {
            PdfNew n = new PdfNew { Data = Encoding.GetEncoding(1252).GetBytes(ops) };
            n.Dict["Type"] = new PdfName("XObject"); n.Dict["Subtype"] = new PdfName("Form"); n.Dict["BBox"] = new List<object> { 0.0, 0.0, Math.Round(w, 3), Math.Round(h, 3) };
            Dictionary<string, object> res = new Dictionary<string, object>();
            if (fonts != null) res["Font"] = fonts;
            n.Dict["Resources"] = res;
            return n;
        }

        static string Ink(string color)
        {
            string c = (color ?? "#000000").TrimStart('#');
            if (c.Length != 6) c = "000000";
            int v = int.Parse(c, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return v == 0 ? "0 g" : N((v >> 16) / 255.0) + " " + N(((v >> 8) & 255) / 255.0) + " " + N((v & 255) / 255.0) + " rg";
        }

        static string Plain(string s, HashSet<string> had, string group)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s ?? "") sb.Append(c == '.' ? ' ' : c);
            string n = sb.ToString().Trim();
            if (n.Length == 0) n = "field";
            if (n.Length > 60) n = n.Substring(0, 60).Trim();
            if (group != null) return n;
            string own = n;
            for (int i = 2; !had.Add(own); i++) own = n + " " + i;
            return own;
        }

        public static byte[] Make(byte[] pdf, List<object> blanks, string title, out int fields)
        {
            PdfChange doc = new PdfChange(pdf, "page.pdf");
            fields = 0;
            object info;
            if (doc.F.Trailer.TryGetValue("Info", out info) && info is PdfRef)
            {
                Dictionary<string, object> d = doc.F.Dict(info);
                if (d != null) { d["Creator"] = T("Mingent"); doc.Touch(((PdfRef)info).Num); }
            }
            Dictionary<string, object> root = doc.Catalog(), view = doc.Own(root, "ViewerPreferences");
            view["DisplayDocTitle"] = true;
            if (blanks != null && blanks.Count > 0)
            {
                Dictionary<string, object> helv = new Dictionary<string, object>(), dr = new Dictionary<string, object>(), fonts = new Dictionary<string, object>(), form = new Dictionary<string, object>();
                PdfNew font = new PdfNew();
                font.Dict["Type"] = new PdfName("Font"); font.Dict["Subtype"] = new PdfName("Type1"); font.Dict["BaseFont"] = new PdfName("Helvetica"); font.Dict["Encoding"] = new PdfName("WinAnsiEncoding");
                fonts["Helv"] = font;
                dr["Font"] = fonts;
                List<object> all = new List<object>();
                HashSet<string> had = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, PdfNew> groups = new Dictionary<string, PdfNew>();
                bool odd = false;
                for (int page = 0; page < doc.Count; page++)
                {
                    List<object> annots = doc.F.Get(doc.S.Pages[page].Value, "Annots") as List<object>;
                    if (annots == null) continue;
                    foreach (object o in annots)
                    {
                        PdfRef r = o as PdfRef;
                        Dictionary<string, object> a = doc.F.Dict(o), act = a == null ? null : doc.F.Dict(a.ContainsKey("A") ? a["A"] : null);
                        string uri = act == null ? null : doc.F.Text(act, "URI", null);
                        int n;
                        if (r == null || uri == null || !uri.StartsWith(Here, StringComparison.Ordinal) || !int.TryParse(uri.Substring(Here.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0 || n >= blanks.Count) continue;
                        object b = blanks[n];
                        string kind = Json.Str(b, "t"), name = Json.Str(b, "name"), label = Json.Str(b, "label"), value = Json.Str(b, "value") ?? "";
                        double[] box = PdfText.Box(doc.F, doc.F.Get(a, "Rect")) ?? new double[] { 0, 0, 10, 10 };
                        double w = box[2] - box[0], h = box[3] - box[1], size = Math.Max(6, Math.Min(24, Json.Num(b, "size")));
                        object rect = a["Rect"], parent = null;
                        a.Clear();
                        a["Type"] = new PdfName("Annot"); a["Subtype"] = new PdfName("Widget"); a["Rect"] = rect; a["F"] = 4.0; a["P"] = doc.PageRef(page); a["MK"] = new Dictionary<string, object>();
                        Dictionary<string, object> border = new Dictionary<string, object>();
                        border["W"] = 0.0;
                        a["BS"] = border;
                        doc.Touch(r.Num);
                        fields++;
                        int flags = (Json.Bool(b, "fixed") ? 1 : 0) | (Json.Bool(b, "need") ? 2 : 0);
                        if (kind == "checkbox" || kind == "radio")
                        {
                            bool on = Json.Bool(b, "on");
                            string state = "Yes";
                            if (kind == "radio")
                            {
                                StringBuilder sb = new StringBuilder();
                                foreach (char c in value.Length > 0 && value != "on" ? value : label ?? "") if (char.IsLetterOrDigit(c) && c < 128) sb.Append(c);
                                state = sb.Length > 0 ? sb.ToString() : "choice" + n;
                                PdfNew g;
                                string key = name ?? "";
                                if (!groups.TryGetValue(key, out g))
                                {
                                    g = new PdfNew();
                                    g.Dict["FT"] = new PdfName("Btn"); g.Dict["Ff"] = (double)(flags | 1 << 14 | 1 << 15); g.Dict["T"] = T(Plain(name, had, null)); g.Dict["Kids"] = new List<object>(); g.Dict["V"] = new PdfName("Off");
                                    groups[key] = g;
                                    all.Add(g);
                                }
                                ((List<object>)g.Dict["Kids"]).Add(r);
                                if (on) g.Dict["V"] = new PdfName(state);
                                a["Parent"] = g;
                                parent = g;
                            }
                            else { a["FT"] = new PdfName("Btn"); if (flags != 0) a["Ff"] = (double)flags; a["T"] = T(Plain(name, had, null)); a["V"] = new PdfName(on ? state : "Off"); all.Add(r); }
                            double m = Math.Min(w, h);
                            string mark = kind == "radio"
                                ? "q " + Ink(Json.Str(b, "ink")) + " " + Circle(w / 2, h / 2, m * .27) + " f Q"
                                : "q " + Ink(Json.Str(b, "ink")).Replace(" rg", " RG").Replace(" g", " G") + " " + N(m * .12) + " w 1 J 1 j " + N(w / 2 - m * .26) + " " + N(h / 2 - m * .01) + " m " + N(w / 2 - m * .07) + " " + N(h / 2 - m * .21) + " l " + N(w / 2 + m * .28) + " " + N(h / 2 + m * .24) + " l S Q";
                            Dictionary<string, object> states = new Dictionary<string, object>(), ap = new Dictionary<string, object>();
                            states[state] = Look(w, h, mark, null);
                            states["Off"] = Look(w, h, "", null);
                            ap["N"] = states;
                            a["AP"] = ap;
                            a["AS"] = new PdfName(on ? state : "Off");
                        }
                        else
                        {
                            bool list = kind == "choice", area = kind == "area";
                            string da = "/Helv " + N(size) + " Tf " + Ink(Json.Str(b, "ink"));
                            a["FT"] = new PdfName(list ? "Ch" : "Tx");
                            a["T"] = T(Plain(name, had, null));
                            if (list) flags |= 1 << 17;
                            if (area) flags |= 1 << 12;
                            if (flags != 0) a["Ff"] = (double)flags;
                            a["DA"] = T(da);
                            double q = Json.Num(b, "align");
                            if (q > 0) a["Q"] = q;
                            if (Json.Num(b, "max") > 0 && !list) a["MaxLen"] = Json.Num(b, "max");
                            if (list) a["Opt"] = (Json.List(b, "options") ?? new List<object>()).ConvertAll(delegate(object x) { return (object)T(Convert.ToString(x, CultureInfo.InvariantCulture)); });
                            StringBuilder ops = new StringBuilder("/Tx BMC ");
                            if (value.Length > 0)
                            {
                                a["V"] = T(value);
                                byte[] enc = Encoding.GetEncoding(1252).GetBytes(value);
                                if (Encoding.GetEncoding(1252).GetString(enc) != value) odd = true;
                                double y = area ? h - 3 - size : (h - size * .72) / 2;
                                ops.Append("q BT ").Append(da).Append(' ');
                                foreach (string line in value.Replace("\r", "").Split('\n')) { ops.Append("1 0 0 1 2 ").Append(N(y)).Append(" Tm ").Append(Pdf.Literal(Encoding.GetEncoding(1252).GetBytes(line))).Append(" Tj "); y -= size * 1.2; }
                                ops.Append("ET Q ");
                            }
                            Dictionary<string, object> ap = new Dictionary<string, object>();
                            ap["N"] = Look(w, h, ops.Append("EMC").ToString(), fonts);
                            a["AP"] = ap;
                            all.Add(r);
                        }
                        if (!string.IsNullOrEmpty(label) && parent == null) a["TU"] = T(label.Length > 120 ? label.Substring(0, 120) : label);
                    }
                }
                if (all.Count > 0)
                {
                    form["Fields"] = all;
                    form["DR"] = dr;
                    form["DA"] = T("/Helv 0 Tf 0 g");
                    if (odd) form["NeedAppearances"] = true;
                    root["AcroForm"] = form;
                }
            }
            return doc.Save(false);
        }

        static object Bring(PdfSource s, object o, Dictionary<int, object> had, int depth)
        {
            if (depth > 100) return null;
            PdfRef r = o as PdfRef;
            if (r != null)
            {
                object got;
                if (had.TryGetValue(r.Num, out got)) return got;
                object v = s.F.Resolve(r);
                PdfStream st = v as PdfStream;
                Dictionary<string, object> d = st != null ? st.Dict : v as Dictionary<string, object>;
                if (d == null) return Bring(s, v, had, depth + 1);
                PdfNew n = new PdfNew();
                had[r.Num] = n;
                foreach (KeyValuePair<string, object> kv in d) if (kv.Key != "Length" && kv.Key != "Parent" && kv.Key != "StructParents") n.Dict[kv.Key] = Bring(s, kv.Value, had, depth + 1);
                if (st != null) n.Data = s.F.Raw(st);
                return n;
            }
            Dictionary<string, object> q = o as Dictionary<string, object>;
            if (q != null) { Dictionary<string, object> c = new Dictionary<string, object>(); foreach (KeyValuePair<string, object> kv in q) c[kv.Key] = Bring(s, kv.Value, had, depth + 1); return c; }
            List<object> l = o as List<object>;
            return l == null ? o is PdfStr ? new PdfText2(((PdfStr)o).B) : o : l.ConvertAll(delegate(object x) { return Bring(s, x, had, depth + 1); });
        }

        public static byte[] Over(byte[] below, byte[] above)
        {
            PdfChange doc = new PdfChange(below, "pages.pdf");
            PdfSource s = PdfSource.Read(above, "heads.pdf", 2);
            Dictionary<int, object> had = new Dictionary<int, object>();
            for (int i = 0; i < doc.Count && i < s.Pages.Count; i++)
            {
                Dictionary<string, object> p = s.Pages[i].Value;
                object c = s.F.Get(p, "Contents");
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
                {
                    foreach (object x in c as List<object> ?? new List<object> { p.ContainsKey("Contents") ? p["Contents"] : null }) { PdfStream st = s.F.Resolve(x) as PdfStream; byte[] d = st == null ? null : s.F.Decode(st); if (d == null) continue; ms.Write(d, 0, d.Length); ms.WriteByte(10); }
                    PdfNew form = PdfChange.Stream(ms.ToArray());
                    form.Dict["Type"] = new PdfName("XObject"); form.Dict["Subtype"] = new PdfName("Form");
                    double[] box = PdfText.Box(s.F, s.F.Get(p, "MediaBox")) ?? new double[] { 0, 0, 612, 792 };
                    form.Dict["BBox"] = new List<object> { box[0], box[1], box[2], box[3] };
                    form.Dict["Resources"] = Bring(s, p.ContainsKey("Resources") ? p["Resources"] : null, had, 0) ?? new Dictionary<string, object>();
                    doc.Draw(i, "/" + doc.Add(i, "XObject", "MgH", form) + " Do", false);
                }
            }
            return doc.Save(false);
        }

        static string Circle(double x, double y, double r)
        {
            double k = r * .5523;
            return N(x + r) + " " + N(y) + " m " + N(x + r) + " " + N(y + k) + " " + N(x + k) + " " + N(y + r) + " " + N(x) + " " + N(y + r) + " c " + N(x - k) + " " + N(y + r) + " " + N(x - r) + " " + N(y + k) + " " + N(x - r) + " " + N(y) + " c " + N(x - r) + " " + N(y - k) + " " + N(x - k) + " " + N(y - r) + " " + N(x) + " " + N(y - r) + " c " + N(x + k) + " " + N(y - r) + " " + N(x + r) + " " + N(y - k) + " " + N(x + r) + " " + N(y) + " c h";
        }
    }
}
