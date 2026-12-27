using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    sealed partial class PdfWork
    {
        public readonly PdfChange Doc;
        public readonly List<string> Told = new List<string>();
        public readonly SortedSet<int> Seen = new SortedSet<int>();
        readonly Dictionary<object, PdfFont> fonts = new Dictionary<object, PdfFont>();
        readonly Dictionary<int, PdfWords> pages = new Dictionary<int, PdfWords>();
        readonly Dictionary<object, Dictionary<string, int[]>> codes = new Dictionary<object, Dictionary<string, int[]>>();
        readonly Dictionary<string, PdfType> types = new Dictionary<string, PdfType>();
        bool all;

        public PdfWork(string path) { Doc = PdfChange.Open(path); }

        public PdfWork(byte[] data, string name) { Doc = new PdfChange(data, name); }

        public PdfWords Words(int page)
        {
            PdfWords w;
            if (!pages.TryGetValue(page, out w)) pages[page] = w = new PdfWords(Doc, page, fonts);
            return w;
        }

        static string Mm(double pt) { return Math.Max(1, Math.Round(pt / 72 * 25.4)).ToString("0", CultureInfo.InvariantCulture) + " mm"; }

        void Learn(int page)
        {
            PdfWords w = Words(page);
            foreach (PdfPart p in w.Parts)
                foreach (PdfShow s in p.Shows)
                {
                    object f = s.Res == null ? null : w.FontDict(p, s.Res);
                    if (f == null) continue;
                    Dictionary<string, int[]> d;
                    if (!codes.TryGetValue(f, out d)) codes[f] = d = Whole(f, s.Font);
                    foreach (PdfItem it in s.Items) if (it.Code >= 0 && it.Glyph != null && it.Glyph.Text.Length > 0 && !d.ContainsKey(it.Glyph.Text)) d[it.Glyph.Text] = new[] { it.Code, it.Bytes };
                }
        }

        Dictionary<string, int[]> Whole(object dict, PdfFont font)
        {
            Dictionary<string, int[]> d = new Dictionary<string, int[]>();
            Dictionary<string, object> f = (Dictionary<string, object>)dict;
            string name = Doc.F.NameOf(f, "BaseFont") ?? "";
            if (font == null || font.TwoByte || name.Length > 7 && name[6] == '+' || Doc.F.NameOf(f, "Subtype") == "Type3") return d;
            for (int c = 32; c < 256; c++)
            {
                string t = font.Text(c);
                bool wide = font.Widths != null && c >= font.FirstChar && c - font.FirstChar < font.Widths.Length && font.Widths[c - font.FirstChar] > 0;
                if (t.Length == 1 && !d.ContainsKey(t) && (wide || font.StdWidths != null && PdfText.StdWidth(font.StdWidths, t[0]) > 0)) d[t] = new[] { c, 1 };
            }
            return d;
        }

        sealed class Pen
        {
            public PdfFont Font;
            public Dictionary<string, int[]> Codes;
            public PdfType Type;
            public string Res;
            public double Size, Gap, Tz, Space;

            public string Set(string text, double more, out double wide)
            {
                StringBuilder sb = new StringBuilder(), hex = new StringBuilder();
                wide = 0;
                double plus = Size > 0 && Tz > 0 ? -more / Tz / Size * 1000 : 0;
                foreach (string ch in Split(text))
                {
                    bool space = ch == " ";
                    if (Type != null)
                    {
                        double w;
                        int n;
                        hex.Append(Type.Codes(ch, out w, out n));
                        wide += (w / 1000 * Size + Gap) * Tz;
                    }
                    else
                    {
                        int[] c;
                        if (Codes.TryGetValue(ch, out c)) { hex.Append(c[0].ToString("X" + c[1] * 2, CultureInfo.InvariantCulture)); wide += (Font.Width(c[0]) / 1000 * Size + Gap) * Tz; }
                        else if (space) { if (hex.Length > 0) { sb.Append('<').Append(hex).Append('>'); hex.Length = 0; } sb.Append(' ').Append(PdfBuild.Num(-Math.Round(Space * 1000))).Append(' '); wide += Space * Size * Tz; }
                    }
                    if (space && Math.Abs(plus) > .5) { if (hex.Length > 0) { sb.Append('<').Append(hex).Append('>'); hex.Length = 0; } sb.Append(' ').Append(PdfBuild.Num(Math.Round(plus, 1))).Append(' '); wide += more; }
                }
                if (hex.Length > 0) sb.Append('<').Append(hex).Append('>');
                return sb.ToString();
            }

            static List<string> Split(string s)
            {
                List<string> l = new List<string>();
                for (int i = 0; i < s.Length; i++)
                {
                    if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length) { l.Add(s.Substring(i, 2)); i++; }
                    else l.Add(s[i] == '\u00A0' ? " " : s[i].ToString());
                }
                return l;
            }

            public bool Knows(string s) { foreach (string c in Split(s)) if (c != " " && !Codes.ContainsKey(c)) return false; return true; }
        }

        Pen PenFor(PdfWords w, PdfGlyph g, string text)
        {
            PdfShow s = g.Show;
            object f = s.Res == null ? null : w.FontDict(s.Part, s.Res);
            Pen p = new Pen { Font = s.Font, Size = s.Size, Gap = s.Gap, Tz = s.Tz, Space = .26 };
            if (f != null && s.Font != null)
            {
                Learn(w.Page);
                codes.TryGetValue(f, out p.Codes);
                if (p.Codes != null && !p.Knows(text) && !all) { all = true; for (int i = 0; i < Doc.Count && i < 80; i++) Learn(i); }
                if (p.Codes != null && p.Knows(text)) return p;
            }
            Dictionary<string, object> fd = f as Dictionary<string, object>;
            List<object> kids = fd == null ? null : Doc.F.Get(fd, "DescendantFonts") as List<object>;
            Dictionary<string, object> about = fd == null ? null : Doc.F.Dict(Doc.F.Get(fd, "FontDescriptor") ?? (kids != null && kids.Count > 0 ? Doc.F.Get(Doc.F.Dict(kids[0]), "FontDescriptor") : null));
            string name = (fd == null ? null : Doc.F.NameOf(fd, "BaseFont")) ?? (about == null ? null : Doc.F.NameOf(about, "FontName")) ?? "Arial";
            int flags = about == null ? 0 : Math.Max(0, Doc.F.Int(about, "Flags"));
            int weight = about == null ? 0 : (int)Doc.F.Num(about, "FontWeight", 0);
            bool italic = PdfType.Slanted(name) || (flags & 64) != 0;
            string family = about == null ? null : Doc.F.Text(about, "FontFamily", null), key = PdfType.Plain(name) + weight + italic;
            PdfType t;
            if (!types.TryGetValue(key, out t) || !t.Has(text))
            {
                t = PdfType.Named(name, family, weight, italic, text, true);
                if (t == null)
                {
                    t = PdfType.Any((weight >= 600 || PdfType.Heavy(name) ? 1 : 0) + (italic ? 2 : 0), text, (flags & 2) != 0 || Regex.IsMatch(name, "times|serif|garamond|georgia|cambria|book|roman|slab", RegexOptions.IgnoreCase) && !Regex.IsMatch(name, "sans", RegexOptions.IgnoreCase), (flags & 1) != 0);
                    if (t != null) Told.Add("The file holds only the letters it uses of the typeface " + Regex.Replace(name, @"^[A-Z]{6}\+", "") + " and it isn't on this PC, so \"" + (text.Length > 40 ? text.Substring(0, 40) + "..." : text) + "\" is set in " + t.Family + ".");
                }
                if (t == null) throw new InvalidOperationException("No typeface on this PC has the letters of \"" + text + "\".");
                types[key] = t;
            }
            p.Type = t;
            p.Codes = new Dictionary<string, int[]>();
            Dictionary<string, object> box = Box(s.Part, w.Page);
            p.Res = PdfChange.Name(box, "MgT", t.Font);
            return p;
        }

        Dictionary<string, object> Box(PdfPart part, int page)
        {
            if (part.Form == 0) { Dictionary<string, object> r = Doc.Own(Doc.Page(page), "Resources"); part.Res = r; return Doc.Own(r, "Font"); }
            Doc.Touch(part.Form);
            return Doc.Own(part.Res, "Font");
        }

        double Limit(PdfWords w, PdfLine l, double page, out string align)
        {
            int left = 0, right = 0, mid = 0, full = 0;
            List<double> ends = new List<double>();
            double most = l.Right, far = 0, near = 1e9, next = 1e9, c = (l.Left + l.Right) / 2;
            foreach (PdfLine o in w.Lines)
            {
                if (o == l || Math.Abs(o.Glyphs[0].Ux * l.Glyphs[0].Ux + o.Glyphs[0].Uy * l.Glyphs[0].Uy - 1) > .002) continue;
                far = Math.Max(far, o.Right);
                near = Math.Min(near, o.Left);
                double down = Math.Abs(o.Across - l.Across);
                if (down < l.Size * .3) { if (o.Left >= l.Right - 1) next = Math.Min(next, o.Left); continue; }
                if (down > l.Size * 26) continue;
                if (Math.Abs(o.Left - l.Left) < .9) { left++; if (Math.Abs(o.Size - l.Size) < l.Size * .3) { most = Math.Max(most, o.Right); ends.Add(o.Right); } }
                if (Math.Abs(o.Right - l.Right) < .9) right++;
                if (Math.Abs((o.Left + o.Right) / 2 - c) < .9) mid++;
            }
            align = right > left ? "right" : mid > left && mid > right ? "centre" : left + right + mid > 0 ? "left" : Math.Abs(c - page / 2) < 2.5 && l.Left > page * .16 ? "centre" : Math.Abs(l.Right - far) < 1.5 && l.Left > page * .5 ? "right" : "left";
            if (near > page) near = l.Left;
            foreach (double e in ends) if (e > most - l.Size * 3) full++;
            if (full < 3 && next < 1e8) return next - l.Size * .9;
            if (full < 2) most = Math.Max(most, Math.Max(far, page - Math.Min(near, page * .12)));
            return Math.Min(most, next - l.Size * .5);
        }

        static bool Justified(PdfWords w, PdfLine l, double limit)
        {
            int flush = 0, all = 0;
            foreach (PdfLine o in w.Lines)
            {
                if (o == l || Math.Abs(o.Left - l.Left) > .9 || Math.Abs(o.Size - l.Size) > l.Size * .1 || Math.Abs(o.Across - l.Across) > l.Size * 26) continue;
                all++;
                if (Math.Abs(o.Right - limit) < 1) flush++;
            }
            return flush >= 2 && flush >= .4 * all;
        }

        public int Replace(List<int> on, string find, string put, bool pattern, int only)
        {
            int n = 0, count = 0;
            bool scan = false;
            put = Regex.Replace(put ?? "", @"\s+", " ");
            Strict(on, find, pattern);
            foreach (int page in on)
            {
                PdfWords w = Words(page);
                List<PdfHit> hits = w.Find(find, pattern);
                Dictionary<PdfLine, List<Action>> later = new Dictionary<PdfLine, List<Action>>();
                bool any = false;
                foreach (PdfHit h in hits)
                {
                    n++;
                    if (only > 0 && n != only) continue;
                    if (h.Lines[0][0].Show.Hidden) { scan = true; continue; }
                    string text = pattern ? Regex.Replace(h.Text, find, put, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5)) : put;
                    One(w, h, text);
                    any = true;
                    count++;
                }
                if (!any) continue;
                w.Settle();
                w.Write(true);
                Seen.Add(page);
                pages.Remove(page);
            }
            if (scan) Told.Add("Some of these words are on a scanned page: the page is a picture and its text only lies behind it. Those were left alone.");
            foreach (PdfType t in types.Values) t.Finish();
            return count;
        }

        void Strict(List<int> on, string find, bool pattern)
        {
            if (pattern) return;
            bool exact = false;
            foreach (int page in on) { PdfWords w = Words(page); w.Loose = false; if (w.Find(find, false).Count > 0) exact = true; }
            foreach (int page in on) Words(page).Loose = !exact;
        }

        void One(PdfWords w, PdfHit h, string text)
        {
            double[] box = Doc.Box(w.Page);
            List<PdfLine> cells = new List<PdfLine>();
            foreach (List<PdfGlyph> part in h.Lines) cells.Add(w.Lines.Find(delegate(PdfLine l) { return l.Glyphs.Contains(part[0]); }));
            Pen pen = PenFor(w, h.Lines[0][0], text);
            List<string> words = new List<string>(text.Split(' '));
            for (int i = 0; i < h.Lines.Count; i++)
            {
                List<PdfGlyph> part = h.Lines[i];
                PdfLine cell = cells[i];
                PdfGlyph a = part[0], b = part[part.Count - 1];
                bool turned = Math.Abs(a.Ux) < .5;
                string align;
                double limit = Limit(w, cell, turned ? box[3] - box[1] : box[2], out align), scale = a.Show.Scale, wide, old = 0;
                string mine;
                if (i == h.Lines.Count - 1) mine = string.Join(" ", words.ToArray());
                else
                {
                    double room = Math.Max(limit, cell.Right) - a.Along;
                    int take = 0;
                    for (int k = 1; k <= words.Count; k++) { pen.Set(string.Join(" ", words.GetRange(0, k).ToArray()), 0, out wide); if (wide * scale > room + .5 && take > 0) break; take = k; }
                    mine = string.Join(" ", words.GetRange(0, take).ToArray());
                    words.RemoveRange(0, take);
                }
                bool before = false;
                foreach (PdfItem it in a.Show.Items) { if (it == a.Item) before = true; if (before && it.Code == -1) it.Gone = part.Exists(delegate(PdfGlyph g) { return g.Show == a.Show && a.Show.Items.IndexOf(g.Item) > a.Show.Items.IndexOf(it); }); }
                w.Drop(part);
                foreach (PdfGlyph g in part) old = Math.Max(old, g.Along + g.Wide - a.Along);
                double more = 0;
                pen.Set(mine, 0, out wide);
                bool ends = b == Last(cell);
                if (h.Lines.Count > 1 && i < h.Lines.Count - 1 && words.Count > 0 && Math.Abs(cell.Right - limit) < 1 && mine.IndexOf(' ') > 0 && Justified(w, cell, limit))
                {
                    double free = (limit - a.Along - wide * scale) / scale / mine.Split(' ').Length;
                    if (free > 0 && free < pen.Size * .5) more = (limit - a.Along - wide * scale) / scale / (mine.Split(' ').Length - 1);
                }
                string say = pen.Set(mine, more, out wide);
                double grow = wide * scale - old, over = align == "right" ? 0 : cell.Right + (ends ? wide * scale - (cell.Right - a.Along) : grow) - Math.Max(limit, cell.Right), tight = 1;
                if (over > .5 && wide > 0)
                {
                    tight = Math.Max(.86, 1 - over / (wide * scale));
                    double miss = over - wide * scale * (1 - tight);
                    if (miss > 1.5) Told.Add("Page " + (w.Page + 1) + ": \"" + (mine.Length > 60 ? mine.Substring(0, 60) + "..." : mine) + "\" runs " + Mm(miss) + " past the end of its line. Shorten it, or replace the whole paragraph in one go so that its lines are filled again.");
                    wide *= tight;
                    grow = wide * scale - old;
                }
                PdfInsert put = new PdfInsert { Hex = say, Res = pen.Res, Size = pen.Size, Tight = tight, Wide = wide, Type = pen.Type };
                a.Item.Before = put;
                for (PdfGlyph t = a.Twin; t != null; t = t.Twin) if (t.Item != a.Item) t.Item.Before = put;
                double start = align == "right" ? -grow : align == "centre" ? -grow / 2 : 0;
                bool after = false;
                foreach (PdfGlyph g in cell.Glyphs)
                {
                    if (part.Contains(g)) { after = true; continue; }
                    if (!after && g.Item.Before != null) g.Item.Before.Start += start;
                    g.Move += after ? start + grow : start;
                    for (PdfGlyph t = g.Twin; t != null; t = t.Twin) t.Move = g.Move;
                }
                put.Start = a.Move + start;
                cell.Right += start + grow;
                cell.Left += start;
            }
        }

        static PdfGlyph Last(PdfLine l) { for (int i = l.Glyphs.Count - 1; i >= 0; i--) if (l.Glyphs[i].Text.Trim().Length > 0) return l.Glyphs[i]; return l.Glyphs[l.Glyphs.Count - 1]; }
    }
}
