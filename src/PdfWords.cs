using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MinGent.Workspace
{
    sealed class PdfItem
    {
        public int Code = -1, Bytes = 1;
        public double Kern, Adv;
        public PdfGlyph Glyph;
        public bool Gone;
        public PdfInsert Before;
    }

    sealed class PdfInsert
    {
        public string Hex, Res;
        public double Wide, Tight = 1, Size, Start, Kern;
        public PdfType Type;
    }

    sealed class PdfShow
    {
        public int From, To;
        public string Op, Lead = "", Res;
        public readonly List<PdfItem> Items = new List<PdfItem>();
        public PdfFont Font;
        public double Size, Gap, Tz, Scale;
        public bool Placed, Hidden, Changed;
        public PdfPart Part;
    }

    sealed class PdfGlyph
    {
        public string Text;
        public double X, Y, Wide, Ux, Uy, Size, Along, Across, Move;
        public PdfShow Show;
        public PdfItem Item;
        public PdfGlyph Twin;
        public bool Kept;
    }

    sealed class PdfPlaced
    {
        public int Num, Form;
        public double[] M;
        public PdfPart Part;
        public int From, To;
    }

    sealed class PdfPart
    {
        public byte[] Data;
        public int Form, Page;
        public Dictionary<string, object> Res;
        public readonly List<PdfShow> Shows = new List<PdfShow>();
        public readonly List<int[]> Spans = new List<int[]>();
        public bool Changed;
    }

    sealed class PdfLine
    {
        public readonly List<PdfGlyph> Glyphs = new List<PdfGlyph>();
        public double Across, Left, Right, Size;
        public int Order;
    }

    sealed class PdfHit
    {
        public readonly List<List<PdfGlyph>> Lines = new List<List<PdfGlyph>>();
        public string Text = "";
        public int Page;
    }

    sealed class PdfWords
    {
        readonly PdfChange doc;
        public readonly int Page;
        public readonly List<PdfPart> Parts = new List<PdfPart>();
        public readonly List<PdfPlaced> Pictures = new List<PdfPlaced>();
        public readonly List<PdfGlyph> Glyphs = new List<PdfGlyph>();
        public List<PdfLine> Lines = new List<PdfLine>();
        readonly Dictionary<object, PdfFont> fonts;
        readonly Dictionary<int, PdfPart> forms = new Dictionary<int, PdfPart>();
        int steps;

        public PdfWords(PdfChange doc, int page, Dictionary<object, PdfFont> fonts)
        {
            this.doc = doc;
            this.fonts = fonts;
            Page = page;
            Dictionary<string, object> p = doc.S.Pages[page].Value;
            object c = doc.F.Get(p, "Contents");
            using (MemoryStream ms = new MemoryStream())
            {
                foreach (object s in c as List<object> ?? new List<object> { c })
                {
                    PdfStream st = doc.F.Resolve(s) as PdfStream;
                    byte[] d = st == null ? null : doc.F.Decode(st);
                    if (d == null) continue;
                    ms.Write(d, 0, d.Length);
                    ms.WriteByte(10);
                }
                PdfPart part = new PdfPart { Data = ms.ToArray(), Page = page, Res = doc.F.Dict(p.ContainsKey("Resources") ? p["Resources"] : null) ?? new Dictionary<string, object>() };
                Parts.Add(part);
                Walk(part, new double[] { 1, 0, 0, 1, 0, 0 }, 0);
            }
            Group();
        }

        static double[] Mul(double[] a, double[] b) { return new[] { a[0] * b[0] + a[1] * b[2], a[0] * b[1] + a[1] * b[3], a[2] * b[0] + a[3] * b[2], a[2] * b[1] + a[3] * b[3], a[4] * b[0] + a[5] * b[2] + b[4], a[4] * b[1] + a[5] * b[3] + b[5] }; }

        sealed class State
        {
            public double[] M;
            public PdfFont Font;
            public string Res;
            public double Size, Tc, Tw, Tz = 1, Tl, Ts;
            public int Tr;
            public State Copy() { return (State)MemberwiseClone(); }
        }

        static double D(List<object> o, int i) { return i >= 0 && i < o.Count && o[i] is double ? (double)o[i] : 0; }

        PdfFont FontOf(PdfPart part, string res)
        {
            Dictionary<string, object> box = doc.F.Dict(part.Res.ContainsKey("Font") ? part.Res["Font"] : null), fd = box == null || !box.ContainsKey(res) ? null : doc.F.Dict(box[res]);
            if (fd == null) return null;
            PdfFont f;
            if (!fonts.TryGetValue(fd, out f)) { try { f = PdfText.LoadFont(doc.F, fd); } catch (LimitException) { throw; } catch (Exception) { f = null; } fonts[fd] = f; }
            return f;
        }

        public Dictionary<string, object> FontDict(PdfPart part, string res)
        {
            Dictionary<string, object> box = doc.F.Dict(part.Res.ContainsKey("Font") ? part.Res["Font"] : null);
            return box == null || !box.ContainsKey(res) ? null : doc.F.Dict(box[res]);
        }

        void Walk(PdfPart part, double[] ctm, int depth)
        {
            bool first = part.Shows.Count == 0;
            int at = 0;
            PdfLexer lx = new PdfLexer(part.Data, 0, part.Data.Length) { Content = true };
            List<object> ops = new List<object>();
            Stack<State> stack = new Stack<State>();
            State g = new State { M = ctm };
            double[] tm = { 1, 0, 0, 1, 0, 0 }, tl = tm;
            bool placed = true;
            int from = -1;
            while (!lx.AtEnd)
            {
                if (++steps > 6000000) throw new LimitException("the page holds more drawing steps than Mingent reads");
                lx.SkipWhite();
                int start = lx.Pos;
                object o;
                try { o = lx.Read(); }
                catch (InvalidDataException) { break; }
                PdfOp op = o as PdfOp;
                if (op == null) { if (ops.Count == 0) from = start; if (ops.Count < 4096) ops.Add(o); continue; }
                if (ops.Count == 0) from = start;
                int n = ops.Count;
                switch (op.V)
                {
                    case "q": stack.Push(g.Copy()); break;
                    case "Q": if (stack.Count > 0) g = stack.Pop(); break;
                    case "cm": if (n >= 6) g.M = Mul(new[] { D(ops, n - 6), D(ops, n - 5), D(ops, n - 4), D(ops, n - 3), D(ops, n - 2), D(ops, n - 1) }, g.M); break;
                    case "BT": tm = tl = new double[] { 1, 0, 0, 1, 0, 0 }; placed = true; break;
                    case "Tf": if (n >= 2 && ops[n - 2] is PdfName) { g.Res = ((PdfName)ops[n - 2]).V; g.Size = D(ops, n - 1); g.Font = FontOf(part, g.Res); } break;
                    case "Tc": g.Tc = D(ops, n - 1); break;
                    case "Tw": g.Tw = D(ops, n - 1); break;
                    case "Tz": g.Tz = D(ops, n - 1) / 100; break;
                    case "TL": g.Tl = D(ops, n - 1); break;
                    case "Ts": g.Ts = D(ops, n - 1); break;
                    case "Tr": g.Tr = (int)D(ops, n - 1); break;
                    case "Tm": if (n >= 6) tm = tl = new[] { D(ops, n - 6), D(ops, n - 5), D(ops, n - 4), D(ops, n - 3), D(ops, n - 2), D(ops, n - 1) }; placed = true; break;
                    case "Td": case "TD": if (n >= 2) { if (op.V == "TD") g.Tl = -D(ops, n - 1); tm = tl = Mul(new[] { 1, 0, 0, 1, D(ops, n - 2), D(ops, n - 1) }, tl); } placed = true; break;
                    case "T*": tm = tl = Mul(new[] { 1, 0, 0, 1, 0, -g.Tl }, tl); placed = true; break;
                    case "Tj": case "TJ": case "'": case "\"":
                        {
                            string lead = "";
                            if (op.V == "'" || op.V == "\"")
                            {
                                if (op.V == "\"" && n >= 3) { g.Tw = D(ops, n - 3); g.Tc = D(ops, n - 2); lead = PdfBuild.Num(g.Tw) + " Tw " + PdfBuild.Num(g.Tc) + " Tc "; }
                                tm = tl = Mul(new[] { 1, 0, 0, 1, 0, -g.Tl }, tl);
                                lead += "T* ";
                                placed = true;
                            }
                            PdfShow s = null;
                            if (!first && at < part.Shows.Count) s = part.Shows[at];
                            at++;
                            bool make = s == null;
                            if (make) { s = new PdfShow { From = from, To = lx.Pos, Op = op.V, Lead = lead, Res = g.Res, Font = g.Font, Size = g.Size, Gap = g.Tc, Tz = g.Tz, Placed = placed, Hidden = g.Tr == 3 || g.Tr == 7, Part = part }; part.Shows.Add(s); }
                            object what = n > 0 ? ops[n - 1] : null;
                            int k = 0;
                            double[] all = Mul(tm, g.M);
                            double sx = Math.Sqrt(all[0] * all[0] + all[1] * all[1]), sy = Math.Sqrt(all[2] * all[2] + all[3] * all[3]);
                            if (make) s.Scale = sx;
                            foreach (object x in what as List<object> ?? new List<object> { what })
                            {
                                double shift = 0;
                                if (x is double)
                                {
                                    if (make) s.Items.Add(new PdfItem { Kern = (double)x, Adv = -(double)x / 1000 * g.Size * g.Tz });
                                    k++;
                                    shift = -(double)x / 1000 * g.Size * g.Tz;
                                    tm = Mul(new[] { 1, 0, 0, 1, shift, 0 }, tm);
                                    continue;
                                }
                                PdfStr str = x as PdfStr;
                                if (str == null || g.Font == null) { if (str != null && make) s.Items.Add(new PdfItem { Code = -2 }); if (str != null) k++; continue; }
                                List<int> codes = g.Font.Codes(str.B);
                                int left = str.B.Length;
                                for (int i = 0; i < codes.Count; i++)
                                {
                                    int c = codes[i], bytes = g.Font.TwoByte ? Math.Min(2, left) : 1;
                                    if (g.Font.TwoByte && !g.Font.FixedCodes && g.Font.Ranges.Count > 0) { bytes = 1; foreach (int[] r in g.Font.Ranges) if (c >= r[0] && c <= r[1]) { bytes = r[2]; break; } }
                                    left -= bytes;
                                    double adv = (g.Font.Width(c) / 1000 * g.Size + g.Tc + (c == 32 && bytes == 1 ? g.Tw : 0)) * g.Tz;
                                    double[] m = Mul(tm, g.M);
                                    PdfItem it = null;
                                    if (make) { it = new PdfItem { Code = c, Bytes = bytes, Adv = adv }; s.Items.Add(it); }
                                    else if (k < s.Items.Count) it = s.Items[k];
                                    k++;
                                    StringBuilder u = new StringBuilder();
                                    PdfText.Append(u, g.Font.Text(c), g.Font.Pua);
                                    if (it != null && !g.Font.Vertical && sx > 1e-6)
                                    {
                                        PdfGlyph y = new PdfGlyph { Text = u.ToString(), X = m[2] * g.Ts + m[4], Y = m[3] * g.Ts + m[5], Wide = adv * sx, Ux = m[0] / sx, Uy = m[1] / sx, Size = Math.Abs(g.Size) * sy, Show = s, Item = it };
                                        if (it.Glyph == null) it.Glyph = y; else y.Twin = it.Glyph;
                                        Glyphs.Add(y);
                                    }
                                    tm = Mul(new[] { 1, 0, 0, 1, adv, 0 }, tm);
                                }
                            }
                            placed = false;
                            break;
                        }
                    case "BDC": if (n >= 2 && ops[n - 1] is Dictionary<string, object>) { Dictionary<string, object> d = (Dictionary<string, object>)ops[n - 1]; if (d.ContainsKey("ActualText") || d.ContainsKey("Alt") || d.ContainsKey("E")) part.Spans.Add(new[] { from, lx.Pos }); } break;
                    case "ID": lx.SkipInlineImage(); break;
                    case "Do": if (n > 0 && ops[n - 1] is PdfName) Use(part, ((PdfName)ops[n - 1]).V, g.M, depth, from, lx.Pos); break;
                }
                ops.Clear();
            }
        }

        void Use(PdfPart part, string name, double[] m, int depth, int from, int to)
        {
            Dictionary<string, object> box = doc.F.Dict(part.Res.ContainsKey("XObject") ? part.Res["XObject"] : null);
            object raw = box == null || !box.ContainsKey(name) ? null : box[name];
            PdfStream st = doc.F.Resolve(raw) as PdfStream;
            if (st == null) return;
            int num = raw is PdfRef ? ((PdfRef)raw).Num : 0;
            string sub = doc.F.NameOf(st.Dict, "Subtype");
            if (sub == "Image") { Pictures.Add(new PdfPlaced { Num = num, M = m, Part = part, From = from, To = to }); return; }
            if (sub != "Form" || depth > 12 || num == 0) return;
            PdfPart f;
            if (!forms.TryGetValue(num, out f))
            {
                byte[] d = doc.F.Decode(st);
                if (d == null) return;
                f = new PdfPart { Data = d, Form = num, Page = Page, Res = doc.F.Dict(st.Dict.ContainsKey("Resources") ? st.Dict["Resources"] : null) ?? part.Res };
                forms[num] = f;
                Parts.Add(f);
            }
            List<object> l = doc.F.Get(st.Dict, "Matrix") as List<object>;
            double[] own = l == null || l.Count < 6 ? new double[] { 1, 0, 0, 1, 0, 0 } : new[] { D(l, 0), D(l, 1), D(l, 2), D(l, 3), D(l, 4), D(l, 5) };
            Walk(f, Mul(own, m), depth + 1);
        }

        void Group()
        {
            List<PdfLine> open = new List<PdfLine>();
            int order = 0;
            foreach (PdfGlyph g in Glyphs)
            {
                if (g.Text.Length == 0 && g.Wide < .01) continue;
                g.Along = g.X * g.Ux + g.Y * g.Uy;
                g.Across = -g.X * g.Uy + g.Y * g.Ux;
                PdfLine at = null;
                for (int i = open.Count - 1; i >= 0 && i > open.Count - 400; i--)
                {
                    PdfGlyph f = open[i].Glyphs[0];
                    if (Math.Abs(f.Ux * g.Ux + f.Uy * g.Uy - 1) < .002 && Math.Abs(open[i].Across - g.Across) < Math.Min(open[i].Size, g.Size) * .12 + .01) { at = open[i]; break; }
                }
                if (at == null) { at = new PdfLine { Across = g.Across, Size = g.Size, Order = order++ }; open.Add(at); }
                at.Glyphs.Add(g);
                at.Size = Math.Max(at.Size, g.Size);
            }
            foreach (PdfLine l in open)
            {
                List<PdfGlyph> all = new List<PdfGlyph>(l.Glyphs);
                Dictionary<PdfGlyph, int> was = new Dictionary<PdfGlyph, int>();
                for (int i = 0; i < all.Count; i++) was[all[i]] = i;
                all.Sort(delegate(PdfGlyph a, PdfGlyph b) { int c = a.Along.CompareTo(b.Along); return c != 0 ? c : was[a].CompareTo(was[b]); });
                l.Glyphs.Clear();
                PdfGlyph last = null;
                foreach (PdfGlyph g in all)
                {
                    if (last != null && g.Text == last.Text && g.Text.Trim().Length > 0 && g.Along - last.Along < g.Size * .09 && !ReferenceEquals(g.Show, last.Show)) { PdfGlyph t = last; while (t.Twin != null) t = t.Twin; t.Twin = g; continue; }
                    l.Glyphs.Add(g);
                    if (g.Text.Trim().Length > 0) last = g;
                }
            }
            Dictionary<PdfGlyph, int> at0 = new Dictionary<PdfGlyph, int>();
            for (int i = 0; i < Glyphs.Count; i++) at0[Glyphs[i]] = i;
            Lines = new List<PdfLine>();
            foreach (PdfLine l in open)
            {
                PdfLine cell = null;
                PdfGlyph last = null;
                foreach (PdfGlyph g in l.Glyphs)
                {
                    bool ink = g.Text.Trim().Length > 0;
                    if (cell == null || ink && last != null && g.Along - last.Along - last.Wide > Math.Max(g.Size, last.Size) * 1.7) { cell = new PdfLine { Across = l.Across, Size = 0, Order = int.MaxValue, Left = 1e9, Right = -1e9 }; Lines.Add(cell); }
                    cell.Glyphs.Add(g);
                    cell.Order = Math.Min(cell.Order, at0[g]);
                    if (!ink) continue;
                    cell.Left = Math.Min(cell.Left, g.Along);
                    cell.Right = Math.Max(cell.Right, g.Along + g.Wide);
                    cell.Size = Math.Max(cell.Size, g.Size);
                    last = g;
                }
            }
            Lines.RemoveAll(delegate(PdfLine l) { return l.Right < l.Left; });
            Lines.Sort(delegate(PdfLine a, PdfLine b) { return a.Order.CompareTo(b.Order); });
        }

        public static string Fold(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s ?? "")
            {
                if (c == '\u00AD' || c == '\u200B') continue;
                if (char.IsWhiteSpace(c) || c == '\u00A0') { if (sb.Length == 0 || sb[sb.Length - 1] != ' ') sb.Append(' '); }
                else if (c == '\u2018' || c == '\u2019' || c == '\u02BC') sb.Append('\'');
                else if (c == '\u201C' || c == '\u201D' || c == '\u201E') sb.Append('"');
                else if (c == '\u2010' || c == '\u2011' || c == '\u2012' || c == '\u2013' || c == '\u2014' || c == '\u2212') sb.Append('-');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        StringBuilder flat;
        List<PdfGlyph> whose;
        Dictionary<PdfGlyph, int> lineOf;

        void Flat()
        {
            if (flat != null) return;
            flat = new StringBuilder();
            whose = new List<PdfGlyph>();
            lineOf = new Dictionary<PdfGlyph, int>();
            for (int n = 0; n < Lines.Count; n++)
            {
                PdfLine l = Lines[n], next = n + 1 < Lines.Count ? Lines[n + 1] : null;
                PdfGlyph last = null;
                foreach (PdfGlyph g in l.Glyphs)
                {
                    lineOf[g] = n;
                    if (last != null)
                    {
                        double gap = g.Along - last.Along - last.Wide;
                        if (gap > g.Size * .17 && last.Text.Trim().Length > 0 && g.Text.Trim().Length > 0) { flat.Append(' '); whose.Add(null); }
                    }
                    string t = Fold(g.Text);
                    if (t == " " && flat.Length > 0 && (flat[flat.Length - 1] == ' ' || flat[flat.Length - 1] == '\n')) { last = g; continue; }
                    foreach (char c in t) { flat.Append(c); whose.Add(g); }
                    last = g;
                }
                bool on = false;
                if (next != null && last != null)
                {
                    PdfGlyph a = l.Glyphs[0], b = next.Glyphs[0];
                    double down = l.Across - next.Across;
                    on = Math.Abs(a.Ux * b.Ux + a.Uy * b.Uy - 1) < .002 && down > l.Size * .5 && down < l.Size * 2.4 && next.Left < l.Right && next.Right > l.Left;
                }
                while (flat.Length > 0 && flat[flat.Length - 1] == ' ') { flat.Length--; whose.RemoveAt(whose.Count - 1); }
                if (on && flat.Length > 1 && flat[flat.Length - 1] == '-' && char.IsLetter(flat[flat.Length - 2])) { flat.Length--; whose.RemoveAt(whose.Count - 1); continue; }
                flat.Append(on ? ' ' : '\n');
                whose.Add(null);
            }
        }

        public bool Loose = true;

        public List<PdfHit> Find(string what, bool pattern)
        {
            Flat();
            List<PdfHit> l = new List<PdfHit>();
            string hay = flat.ToString();
            List<int[]> spots = new List<int[]>();
            if (pattern) foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(hay, what, System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5))) { if (m.Length > 0) spots.Add(new[] { m.Index, m.Length }); }
            else
            {
                string need = Fold(what).Trim();
                if (need.Length == 0) return l;
                foreach (StringComparison how in Loose ? new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase } : new[] { StringComparison.Ordinal })
                {
                    for (int p = 0; (p = hay.IndexOf(need, p, how)) >= 0; p += need.Length) spots.Add(new[] { p, need.Length });
                    if (spots.Count > 0) break;
                }
                bool word = char.IsLetterOrDigit(need[0]) && char.IsLetterOrDigit(need[need.Length - 1]);
                List<int[]> own = !word ? spots : spots.FindAll(delegate(int[] s) { return (s[0] == 0 || !char.IsLetterOrDigit(hay[s[0] - 1])) && (s[0] + s[1] >= hay.Length || !char.IsLetterOrDigit(hay[s[0] + s[1]])); });
                if (own.Count > 0) spots = own;
            }
            foreach (int[] s in spots)
            {
                PdfHit h = new PdfHit { Page = Page, Text = hay.Substring(s[0], s[1]) };
                PdfGlyph a = null, b = null;
                for (int i = s[0]; i < s[0] + s[1]; i++) if (whose[i] != null) { a = a ?? whose[i]; b = whose[i]; }
                if (a == null) continue;
                for (int n = lineOf[a]; n <= lineOf[b]; n++)
                {
                    List<PdfGlyph> part = new List<PdfGlyph>();
                    bool on = n != lineOf[a];
                    foreach (PdfGlyph g in Lines[n].Glyphs)
                    {
                        if (g == a) on = true;
                        if (on) part.Add(g);
                        if (g == b) break;
                    }
                    if (part.Count > 0) h.Lines.Add(part);
                }
                l.Add(h);
            }
            return l;
        }

        public string Around(PdfHit h)
        {
            Flat();
            int a = whose.IndexOf(h.Lines[0][0]);
            if (a < 0) return h.Text;
            int from = Math.Max(0, a - 40), to = Math.Min(flat.Length, a + h.Text.Length + 40);
            return flat.ToString(from, to - from).Replace('\n', ' ').Trim();
        }

        public string Text { get { Flat(); return flat.ToString(); } }

        public static double[] Bounds(List<PdfGlyph> l)
        {
            double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
            foreach (double[] q in Corners(l)) { x0 = Math.Min(x0, q[0]); y0 = Math.Min(y0, q[1]); x1 = Math.Max(x1, q[0]); y1 = Math.Max(y1, q[1]); }
            return new[] { x0, y0, x1, y1 };
        }

        public static double[][] Corners(List<PdfGlyph> l)
        {
            double a = 1e9, b = -1e9, up = 0, down = 0;
            PdfGlyph f = l[0];
            foreach (PdfGlyph g in l) { a = Math.Min(a, g.Along); b = Math.Max(b, g.Along + g.Wide); up = Math.Max(up, g.Size * .84); down = Math.Max(down, g.Size * .23); }
            Func<double, double, double[]> at = delegate(double along, double off) { double c = f.Across + off; return new[] { along * f.Ux - c * f.Uy, along * f.Uy + c * f.Ux }; };
            return new[] { at(a, up), at(b, up), at(a, -down), at(b, -down) };
        }

        public void Drop(IEnumerable<PdfGlyph> l)
        {
            foreach (PdfGlyph g0 in l) for (PdfGlyph g = g0; g != null; g = g.Twin) { g.Item.Gone = true; g.Show.Changed = true; }
        }

        public void Settle()
        {
            double shift = 0;
            PdfPart was = null;
            foreach (PdfPart p in Parts)
                foreach (PdfShow s in p.Shows)
                {
                    if (s.Placed || p != was) shift = 0;
                    was = p;
                    double unit = s.Scale * s.Size * s.Tz / 1000;
                    if (Math.Abs(unit) < 1e-9) continue;
                    foreach (PdfItem it in s.Items)
                    {
                        if (it.Before != null)
                        {
                            double lead = it.Before.Start - shift;
                            it.Before.Kern = Math.Abs(lead) < .02 ? 0 : -lead / unit;
                            if (it.Before.Kern != 0) shift += lead;
                            shift += it.Before.Wide * s.Scale;
                        }
                        if (it.Gone) { shift -= it.Adv * s.Scale; continue; }
                        if (it.Glyph == null || it.Glyph.Text.Trim().Length == 0 && it.Glyph.Move == 0) continue;
                        double off = it.Glyph.Move - shift;
                        if (Math.Abs(off) < .02) continue;
                        it.Kern -= off / unit;
                        s.Changed = true;
                        shift += off;
                    }
                }
        }

        public void Write(bool strip)
        {
            foreach (PdfPart p in Parts)
            {
                bool any = p.Shows.Exists(delegate(PdfShow s) { return s.Changed; });
                if (!any && !(strip && p.Spans.Count > 0)) continue;
                List<KeyValuePair<int[], string>> cuts = new List<KeyValuePair<int[], string>>();
                foreach (PdfShow s in p.Shows) if (s.Changed) cuts.Add(new KeyValuePair<int[], string>(new[] { s.From, s.To }, Say(s)));
                if (strip) foreach (int[] s in p.Spans) cuts.Add(new KeyValuePair<int[], string>(s, Bare(p, s)));
                cuts.Sort(delegate(KeyValuePair<int[], string> a, KeyValuePair<int[], string> b) { return a.Key[0].CompareTo(b.Key[0]); });
                using (MemoryStream ms = new MemoryStream())
                {
                    int at = 0;
                    foreach (KeyValuePair<int[], string> c in cuts)
                    {
                        if (c.Key[0] < at) continue;
                        ms.Write(p.Data, at, c.Key[0] - at);
                        byte[] b = Encoding.GetEncoding(28591).GetBytes(" " + c.Value + " ");
                        ms.Write(b, 0, b.Length);
                        at = c.Key[1];
                    }
                    ms.Write(p.Data, at, p.Data.Length - at);
                    PdfNew fresh = PdfChange.Stream(ms.ToArray());
                    if (p.Form == 0) doc.Page(Page)["Contents"] = fresh;
                    else
                    {
                        PdfStream old = doc.F.Resolve(new PdfRef { Num = p.Form }) as PdfStream;
                        if (old == null) continue;
                        foreach (KeyValuePair<string, object> kv in old.Dict) if (kv.Key != "Length" && kv.Key != "Filter" && kv.Key != "DecodeParms") fresh.Dict[kv.Key] = kv.Value;
                        if (p.Res != null && !fresh.Dict.ContainsKey("Resources")) fresh.Dict["Resources"] = p.Res;
                        doc.Set(p.Form, fresh);
                    }
                }
            }
        }

        static string Bare(PdfPart p, int[] at)
        {
            PdfLexer lx = new PdfLexer(p.Data, at[0], at[1]) { Content = true };
            PdfName tag = lx.Read() as PdfName;
            Dictionary<string, object> d = lx.Read() as Dictionary<string, object>;
            object id = null;
            if (d != null) d.TryGetValue("MCID", out id);
            string n = "/" + (tag == null ? "Span" : tag.V);
            return id is double ? n + " <</MCID " + PdfBuild.Num((double)id) + ">> BDC" : n + " BMC";
        }

        static string Say(PdfShow s)
        {
            StringBuilder sb = new StringBuilder(s.Lead), hex = new StringBuilder();
            sb.Append('[');
            Action flush = delegate { if (hex.Length > 0) { sb.Append('<').Append(hex).Append('>'); hex.Length = 0; } };
            foreach (PdfItem it in s.Items)
            {
                PdfInsert b = it.Before;
                if (b != null)
                {
                    flush();
                    if (Math.Abs(b.Kern) > .001) sb.Append(' ').Append(PdfBuild.Num(Math.Round(b.Kern, 3))).Append(' ');
                    if (b.Res == null && b.Tight > .999) sb.Append(b.Hex);
                    else
                    {
                        sb.Append("] TJ ");
                        if (b.Res != null) sb.Append('/').Append(b.Res).Append(' ').Append(PdfBuild.Num(b.Size)).Append(" Tf ");
                        if (b.Tight < .999) sb.Append(PdfBuild.Num(Math.Round(s.Tz * b.Tight * 100, 3))).Append(" Tz ");
                        sb.Append('[').Append(b.Hex).Append("] TJ ");
                        if (b.Tight < .999) sb.Append(PdfBuild.Num(Math.Round(s.Tz * 100, 3))).Append(" Tz ");
                        if (b.Res != null) sb.Append('/').Append(s.Res).Append(' ').Append(PdfBuild.Num(s.Size)).Append(" Tf ");
                        sb.Append('[');
                    }
                }
                if (it.Gone) continue;
                if (Math.Abs(it.Kern) > .001) { flush(); sb.Append(' ').Append(PdfBuild.Num(Math.Round(it.Kern, 3))).Append(' '); }
                if (it.Code >= 0) hex.Append(it.Code.ToString("X" + it.Bytes * 2, CultureInfo.InvariantCulture));
            }
            flush();
            return sb.Append("] TJ").ToString();
        }
    }
}
