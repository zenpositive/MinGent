using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    static class PdfPixels
    {
        public static Bitmap Read(PdfFile f, object o, out bool jpeg)
        {
            jpeg = false;
            PdfStream st = f.Resolve(o) as PdfStream;
            PdfNew fresh = f.Resolve(o) as PdfNew;
            Dictionary<string, object> d = st != null ? st.Dict : fresh == null ? null : fresh.Dict;
            if (d == null || true.Equals(f.Get(d, "ImageMask"))) return null;
            int w = f.Int(d, "Width"), h = f.Int(d, "Height"), bits = Math.Max(1, f.Int(d, "BitsPerComponent"));
            if (w < 1 || h < 1 || (long)w * h > 120000000) return null;
            object filter = f.Get(d, "Filter");
            List<object> filters = filter as List<object> ?? (filter == null ? new List<object>() : new List<object> { filter });
            string last = filters.Count == 0 ? "" : f.Resolve(filters[filters.Count - 1]) is PdfName ? ((PdfName)f.Resolve(filters[filters.Count - 1])).V : "";
            if (last == "DCTDecode" || last == "DCT")
            {
                byte[] raw = fresh != null ? fresh.Data : f.Raw(st);
                if (filters.Count > 1) return null;
                if (raw == null || Parts(raw) == 4) return null;
                try { using (MemoryStream ms = new MemoryStream(raw)) using (Image img = Image.FromStream(ms)) { jpeg = true; Bitmap b = new Bitmap(img.Width, img.Height, PixelFormat.Format24bppRgb); using (Graphics g = Graphics.FromImage(b)) g.DrawImage(img, new Rectangle(0, 0, b.Width, b.Height)); return b; } }
                catch (ArgumentException) { return null; }
                catch (ExternalException) { return null; }
            }
            if (Array.IndexOf(new[] { "", "FlateDecode", "Fl", "LZWDecode", "LZW", "RunLengthDecode", "RL", "ASCII85Decode", "ASCIIHexDecode" }, last) < 0 || st == null) return null;
            byte[] data = f.Decode(st);
            object cs = f.Get(d, "ColorSpace");
            byte[] pal = null;
            int n = Spread(f, cs, out pal);
            if (data == null || n == 0 || bits != 8 && bits != 1 && bits != 2 && bits != 4) return null;
            int stride = (w * n * bits + 7) / 8;
            if (data.Length < (long)stride * h) return null;
            List<object> dec = f.Get(d, "Decode") as List<object>;
            bool flip = dec != null && dec.Count > 1 && dec[0] is double && (double)dec[0] > 0 && pal == null;
            Bitmap m = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            BitmapData bd = m.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                byte[] row = new byte[bd.Stride];
                int top = (1 << bits) - 1;
                for (int y = 0; y < h; y++)
                {
                    int at = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        int r, g, b;
                        if (n == 1)
                        {
                            int v = bits == 8 ? data[at + x] : (data[at + x * bits / 8] >> (8 - bits - x * bits % 8)) & top;
                            if (pal != null) { int k = Math.Min(v, pal.Length / 3 - 1) * 3; r = pal[k]; g = pal[k + 1]; b = pal[k + 2]; }
                            else { if (bits < 8) v = v * 255 / top; if (flip) v = 255 - v; r = g = b = v; }
                        }
                        else if (bits != 8) { m.UnlockBits(bd); m.Dispose(); return null; }
                        else if (n == 3) { r = data[at + x * 3]; g = data[at + x * 3 + 1]; b = data[at + x * 3 + 2]; }
                        else { int k0 = 255 - data[at + x * 4 + 3]; r = (255 - data[at + x * 4]) * k0 / 255; g = (255 - data[at + x * 4 + 1]) * k0 / 255; b = (255 - data[at + x * 4 + 2]) * k0 / 255; }
                        row[x * 3] = (byte)b; row[x * 3 + 1] = (byte)g; row[x * 3 + 2] = (byte)r;
                    }
                    Marshal.Copy(row, 0, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), row.Length);
                }
            }
            catch (IndexOutOfRangeException) { }
            try { m.UnlockBits(bd); } catch (Exception) { }
            return m;
        }

        static int Spread(PdfFile f, object cs, out byte[] pal)
        {
            pal = null;
            PdfName n = cs as PdfName;
            if (n != null) return n.V == "DeviceGray" || n.V == "G" || n.V == "CalGray" ? 1 : n.V == "DeviceRGB" || n.V == "RGB" ? 3 : n.V == "DeviceCMYK" || n.V == "CMYK" ? 4 : 0;
            List<object> l = cs as List<object>;
            if (l == null || l.Count < 2) return 0;
            PdfName kind = f.Resolve(l[0]) as PdfName;
            if (kind == null) return 0;
            if (kind.V == "CalGray") return 1;
            if (kind.V == "CalRGB") return 3;
            if (kind.V == "ICCBased") { Dictionary<string, object> d = f.Dict(l[1]); int c = d == null ? 0 : f.Int(d, "N"); return c == 1 || c == 3 || c == 4 ? c : 0; }
            if ((kind.V == "Indexed" || kind.V == "I") && l.Count > 3)
            {
                byte[] inner;
                int c = Spread(f, f.Resolve(l[1]), out inner);
                object t = f.Resolve(l[3]);
                byte[] raw = t is PdfStr ? ((PdfStr)t).B : t is PdfStream ? f.Decode((PdfStream)t) : null;
                if (raw == null || c != 3 && c != 1) return 0;
                pal = new byte[raw.Length / c * 3];
                for (int i = 0; i < raw.Length / c; i++) for (int k = 0; k < 3; k++) pal[i * 3 + k] = raw[i * c + (c == 1 ? 0 : k)];
                return pal.Length == 0 ? 0 : 1;
            }
            return 0;
        }

        public static int Parts(byte[] d)
        {
            for (int i = 2; i + 9 < d.Length; )
            {
                if (d[i] != 0xFF) return 3;
                byte m = d[i + 1];
                if (m == 0xC0 || m == 0xC1 || m == 0xC2) return d[i + 9];
                i += 2 + ((d[i + 2] << 8) | d[i + 3]);
            }
            return 3;
        }

        static bool Grey(Bitmap b)
        {
            for (int y = 0; y < b.Height; y += Math.Max(1, b.Height / 40))
                for (int x = 0; x < b.Width; x += Math.Max(1, b.Width / 40)) { Color c = b.GetPixel(x, y); if (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) > 6) return false; }
            return true;
        }

        public static PdfNew Jpeg(Bitmap b, int quality)
        {
            PdfNew n = Head(b.Width, b.Height, "DeviceRGB");
            ImageCodecInfo codec = Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo c) { return c.MimeType == "image/jpeg"; });
            using (EncoderParameters p = new EncoderParameters(1))
            using (MemoryStream ms = new MemoryStream())
            {
                p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
                b.Save(ms, codec, p);
                n.Data = ms.ToArray();
            }
            if (Parts(n.Data) == 1) n.Dict["ColorSpace"] = new PdfName("DeviceGray");
            n.Dict["Filter"] = new PdfName("DCTDecode");
            return n;
        }

        static PdfNew Head(int w, int h, string cs)
        {
            PdfNew n = new PdfNew();
            n.Dict["Type"] = new PdfName("XObject"); n.Dict["Subtype"] = new PdfName("Image"); n.Dict["Width"] = (double)w; n.Dict["Height"] = (double)h; n.Dict["ColorSpace"] = new PdfName(cs); n.Dict["BitsPerComponent"] = 8.0;
            return n;
        }

        public static PdfNew Exact(Bitmap b, bool alpha)
        {
            int w = b.Width, h = b.Height;
            bool grey = !alpha && Grey(b);
            byte[] rgb = new byte[w * h * (grey ? 1 : 3)], a = new byte[alpha ? w * h : 0];
            using (Bitmap m = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(m)) { g.Clear(Color.Transparent); g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(b, new Rectangle(0, 0, w, h)); }
                BitmapData d = m.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                int[] row = new int[w];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, w);
                    for (int x = 0; x < w; x++)
                    {
                        int at = y * w + x, v = row[x];
                        if (grey) rgb[at] = (byte)(v >> 8); else { rgb[at * 3] = (byte)(v >> 16); rgb[at * 3 + 1] = (byte)(v >> 8); rgb[at * 3 + 2] = (byte)v; }
                        if (alpha) a[at] = (byte)((v >> 24) & 255);
                    }
                }
                m.UnlockBits(d);
            }
            PdfNew n = Head(w, h, grey ? "DeviceGray" : "DeviceRGB"), z = PdfChange.Stream(rgb);
            n.Data = z.Data;
            n.Dict["Filter"] = new PdfName("FlateDecode");
            if (alpha)
            {
                PdfNew s = Head(w, h, "DeviceGray"), za = PdfChange.Stream(a);
                s.Data = za.Data;
                s.Dict["Filter"] = new PdfName("FlateDecode");
                n.Dict["SMask"] = s;
            }
            return n;
        }

        public static Bitmap Smaller(Bitmap b, double by)
        {
            int w = Math.Max(1, (int)Math.Round(b.Width * by)), h = Math.Max(1, (int)Math.Round(b.Height * by));
            Bitmap r = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(r)) using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, ia);
            }
            return r;
        }
    }

    sealed partial class PdfWork
    {
        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "emails", @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}" },
            { "phones", @"(?<![\w.])(?:\+|00)?\d[\d ()/\-]{6,16}\d(?![\w])" },
            { "ibans", @"\b[A-Z]{2}\d{2}(?: ?[A-Z0-9]{2,4}){3,8}\b" },
            { "cards", @"(?<!\d)(?:\d[ \-]?){13,18}\d(?!\d)" }
        };

        static string N(double v) { return PdfBuild.Num(Math.Round(v, 3)); }

        static string Rect(double x, double y, double w, double h) { return N(x) + " " + N(y) + " " + N(w) + " " + N(h) + " re"; }

        public static double[] Dip(double[] box, int turn, double x, double y, double w, double h)
        {
            double W = box[2] - box[0], H = box[3] - box[1];
            switch (turn)
            {
                case 90: return new[] { box[0] + y, box[1] + x, h, w };
                case 180: return new[] { box[0] + W - x - w, box[1] + y, w, h };
                case 270: return new[] { box[0] + W - y - h, box[1] + H - x - w, h, w };
            }
            return new[] { box[0] + x, box[1] + H - y - h, w, h };
        }

        public int Redact(List<int> on, List<string> finds, List<double[]> areas, string color)
        {
            Color c = Picture.Paint(string.IsNullOrEmpty(color) ? "black" : color);
            string ink = N(c.R / 255.0) + " " + N(c.G / 255.0) + " " + N(c.B / 255.0) + " rg ";
            int count = 0;
            HashSet<string> words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<KeyValuePair<string, bool>> look = new List<KeyValuePair<string, bool>>();
            foreach (string f in finds)
            {
                string k;
                if (Kinds.TryGetValue(f.Trim(), out k)) look.Add(new KeyValuePair<string, bool>(k, true));
                else if (f.Length > 2 && f[0] == '/' && f[f.Length - 1] == '/') look.Add(new KeyValuePair<string, bool>(f.Substring(1, f.Length - 2), true));
                else look.Add(new KeyValuePair<string, bool>(f, false));
            }
            foreach (int page in on)
            {
                PdfWords w = Words(page);
                List<double[]> black = new List<double[]>();
                StringBuilder draw = new StringBuilder();
                HashSet<PdfGlyph> gone = new HashSet<PdfGlyph>();
                foreach (KeyValuePair<string, bool> f in look)
                    foreach (PdfHit h in w.Find(f.Key, f.Value))
                    {
                        count++;
                        words.Add(h.Text.Trim());
                        foreach (List<PdfGlyph> l in h.Lines)
                        {
                            foreach (PdfGlyph g in l) gone.Add(g);
                            double[][] q = PdfWords.Corners(l);
                            draw.Append(N(q[0][0])).Append(' ').Append(N(q[0][1])).Append(" m ").Append(N(q[1][0])).Append(' ').Append(N(q[1][1])).Append(" l ").Append(N(q[3][0])).Append(' ').Append(N(q[3][1])).Append(" l ").Append(N(q[2][0])).Append(' ').Append(N(q[2][1])).Append(" l h f ");
                            black.Add(PdfWords.Bounds(l));
                        }
                    }
                foreach (double[] a in areas)
                {
                    if ((int)a[0] != page + 1) continue;
                    double[] r = Dip(Doc.Box(page), Doc.Turn(page), a[1], a[2], a[3], a[4]), b = { r[0], r[1], r[0] + r[2], r[1] + r[3] };
                    count++;
                    black.Add(b);
                    draw.Append(Rect(r[0], r[1], r[2], r[3])).Append(" f ");
                    foreach (PdfGlyph g in w.Glyphs)
                    {
                        double mx = g.X + g.Ux * g.Wide / 2 - g.Uy * g.Size * .3, my = g.Y + g.Uy * g.Wide / 2 + g.Ux * g.Size * .3;
                        if (mx > b[0] && mx < b[2] && my > b[1] && my < b[3]) { gone.Add(g); }
                    }
                }
                if (black.Count == 0) continue;
                w.Drop(gone);
                w.Settle();
                foreach (PdfPlaced p in w.Pictures) Blot(w, p, black, c);
                w.Write(true);
                Doc.Draw(page, ink + draw, false);
                Clean(page, black, words);
                Seen.Add(page);
                pages.Remove(page);
            }
            if (count > 0) Wipe(words);
            return count;
        }

        readonly HashSet<int> blotted = new HashSet<int>();

        void Blot(PdfWords w, PdfPlaced p, List<double[]> black, Color c)
        {
            double[] m = p.M;
            double det = m[0] * m[3] - m[1] * m[2];
            if (Math.Abs(det) < 1e-9 || p.Num == 0) return;
            List<double[]> on = new List<double[]>();
            foreach (double[] b in black)
            {
                double x0 = 1, y0 = 1, x1 = 0, y1 = 0;
                foreach (double[] q in new[] { new[] { b[0], b[1] }, new[] { b[2], b[1] }, new[] { b[0], b[3] }, new[] { b[2], b[3] } })
                {
                    double dx = q[0] - m[4], dy = q[1] - m[5], u = (dx * m[3] - dy * m[2]) / det, v = 1 - (dy * m[0] - dx * m[1]) / det;
                    x0 = Math.Min(x0, u); x1 = Math.Max(x1, u); y0 = Math.Min(y0, v); y1 = Math.Max(y1, v);
                }
                x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(1, x1); y1 = Math.Min(1, y1);
                if (x1 - x0 > .0005 && y1 - y0 > .0005) on.Add(new[] { x0, y0, x1, y1 });
            }
            if (on.Count == 0) return;
            bool jpeg;
            Bitmap img = PdfPixels.Read(Doc.F, new PdfRef { Num = p.Num }, out jpeg);
            Dictionary<string, object> old = Doc.F.Resolve(new PdfRef { Num = p.Num }) is PdfNew ? ((PdfNew)Doc.F.Resolve(new PdfRef { Num = p.Num })).Dict : Doc.F.Dict(new PdfRef { Num = p.Num });
            if (img == null)
            {
                if (true.Equals(Doc.F.Get(old, "ImageMask"))) return;
                using (Bitmap one = new Bitmap(8, 8, PixelFormat.Format24bppRgb)) { using (Graphics g = Graphics.FromImage(one)) g.Clear(Color.Gray); Doc.Set(p.Num, PdfPixels.Exact(one, false)); }
                if (blotted.Add(p.Num)) Told.Add("A picture on page " + (w.Page + 1) + " is stored in a way Mingent can't change in part, so the whole picture was taken out.");
                return;
            }
            using (img)
            {
                using (Graphics g = Graphics.FromImage(img)) using (SolidBrush br = new SolidBrush(c))
                    foreach (double[] r in on) g.FillRectangle(br, (float)Math.Floor(r[0] * img.Width) - 1, (float)Math.Floor(r[1] * img.Height) - 1, (float)Math.Ceiling((r[2] - r[0]) * img.Width) + 2, (float)Math.Ceiling((r[3] - r[1]) * img.Height) + 2);
                PdfNew fresh = jpeg ? PdfPixels.Jpeg(img, 90) : PdfPixels.Exact(img, false);
                foreach (string k in new[] { "SMask", "Mask", "Intent" }) if (old.ContainsKey(k)) fresh.Dict[k] = old[k];
                Doc.Set(p.Num, fresh);
            }
        }

        void Clean(int page, List<double[]> black, HashSet<string> words)
        {
            Dictionary<string, object> p = Doc.S.Pages[page].Value;
            List<object> l = Doc.F.Get(p, "Annots") as List<object>;
            if (l == null) return;
            List<object> keep = new List<object>();
            foreach (object a in l)
            {
                Dictionary<string, object> d = Doc.F.Dict(a);
                double[] r = d == null ? null : PdfText.Box(Doc.F, Doc.F.Get(d, "Rect"));
                bool hit = r != null && black.Exists(delegate(double[] b) { return r[0] < b[2] && r[2] > b[0] && r[1] < b[3] && r[3] > b[1]; });
                if (!hit) keep.Add(a);
            }
            if (keep.Count == l.Count) return;
            Doc.Page(page)["Annots"] = keep;
        }

        bool Says(string s, HashSet<string> words) { if (s == null) return false; string f = PdfWords.Fold(s); foreach (string w in words) if (w.Length > 1 && f.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }

        void Wipe(HashSet<string> words)
        {
            Dictionary<string, object> root = Doc.Catalog();
            root.Remove("Metadata");
            HashSet<object> seen = new HashSet<object>();
            foreach (string k in new[] { "Outlines", "StructTreeRoot", "AcroForm", "Names" }) if (root.ContainsKey(k)) Wipe(root[k], words, seen, 0);
            object info;
            if (Doc.F.Trailer.TryGetValue("Info", out info)) Wipe(info, words, seen, 0);
            foreach (KeyValuePair<int, Dictionary<string, object>> p in Doc.S.Pages) { p.Value.Remove("Thumb"); p.Value.Remove("PieceInfo"); p.Value.Remove("Metadata"); if (p.Value.ContainsKey("Annots")) Wipe(p.Value["Annots"], words, seen, 0); }
            Dictionary<string, object> names = Doc.F.Dict(root.ContainsKey("Names") ? root["Names"] : null);
            if (names != null && names.ContainsKey("EmbeddedFiles")) Told.Add("Files are attached to this PDF. They were not looked through: check or remove them.");
        }

        void Wipe(object o, HashSet<string> words, HashSet<object> seen, int depth)
        {
            if (depth > 400) return;
            object v = Doc.F.Resolve(o);
            Dictionary<string, object> d = v as Dictionary<string, object>;
            List<object> l = v as List<object>;
            if (d == null && l == null || !seen.Add(v)) return;
            if (d != null && PdfFile.Name(d, "Type") == "Page") return;
            int owner = o is PdfRef ? ((PdfRef)o).Num : 0;
            if (l != null) { for (int i = 0; i < l.Count; i++) { if (l[i] is PdfStr && Says(Doc.F.Text(l[i], o as PdfRef), words)) l[i] = new PdfText2(new byte[0]); else Wipe(l[i], words, seen, depth + 1); } return; }
            foreach (string k in new List<string>(d.Keys))
            {
                if (k == "Parent" || k == "P" || k == "Pg" || k == "Prev") continue;
                PdfStr s = Doc.F.Resolve(d[k]) as PdfStr;
                if (s != null) { if (Says(Doc.F.Text(d, k, o as PdfRef), words)) { if (k == "Title") d[k] = new PdfText2(Encoding.ASCII.GetBytes("...")); else d.Remove(k); if (k == "V") d.Remove("AP"); } }
                else Wipe(d[k], words, seen, depth + 1);
            }
        }

        public int Mark(List<int> on, string find, bool pattern, string color, string style, string note, string author)
        {
            int count = 0;
            foreach (int page in on)
            {
                PdfWords w = Words(page);
                if (count == 0 && page == on[0]) Strict(on, find, pattern);
                foreach (PdfHit h in w.Find(find, pattern))
                {
                    Annotate(page, h, color, style, count == 0 ? note : null, author);
                    count++;
                    Seen.Add(page);
                }
            }
            return count;
        }

        static List<object> Paint(string color, string or)
        {
            Color c = Picture.Paint(string.IsNullOrEmpty(color) ? or : color);
            return new List<object> { Math.Round(c.R / 255.0, 3), Math.Round(c.G / 255.0, 3), Math.Round(c.B / 255.0, 3) };
        }

        static PdfText2 Words2(string s)
        {
            bool plain = true;
            foreach (char c in s) if (c > 126 || c < 32) plain = false;
            if (plain) return new PdfText2(Encoding.ASCII.GetBytes(s));
            List<byte> b = new List<byte> { 0xFE, 0xFF };
            b.AddRange(Encoding.BigEndianUnicode.GetBytes(s));
            return new PdfText2(b.ToArray());
        }

        static PdfText2 When() { return new PdfText2(Encoding.ASCII.GetBytes("D:" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + "Z")); }

        void Annotate(int page, PdfHit h, string color, string style, string note, string author)
        {
            bool line = style == "underline" || style == "strike";
            List<object> c = Paint(color, line ? "#d02020" : "#ffe14d"), quads = new List<object>();
            string ink = N((double)c[0]) + " " + N((double)c[1]) + " " + N((double)c[2]);
            StringBuilder ops = new StringBuilder(line ? ink + " RG 1 w " : "/Mg gs " + ink + " rg ");
            double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
            foreach (List<PdfGlyph> l in h.Lines)
            {
                double[][] q = PdfWords.Corners(l);
                foreach (double[] p in q) { quads.Add(Math.Round(p[0], 2)); quads.Add(Math.Round(p[1], 2)); x0 = Math.Min(x0, p[0]); y0 = Math.Min(y0, p[1]); x1 = Math.Max(x1, p[0]); y1 = Math.Max(y1, p[1]); }
                if (line)
                {
                    double t = style == "underline" ? .9 : .52;
                    ops.Append(N(q[0][0] + (q[2][0] - q[0][0]) * t)).Append(' ').Append(N(q[0][1] + (q[2][1] - q[0][1]) * t)).Append(" m ").Append(N(q[1][0] + (q[3][0] - q[1][0]) * t)).Append(' ').Append(N(q[1][1] + (q[3][1] - q[1][1]) * t)).Append(" l S ");
                }
                else ops.Append(N(q[0][0])).Append(' ').Append(N(q[0][1])).Append(" m ").Append(N(q[1][0])).Append(' ').Append(N(q[1][1])).Append(" l ").Append(N(q[3][0])).Append(' ').Append(N(q[3][1])).Append(" l ").Append(N(q[2][0])).Append(' ').Append(N(q[2][1])).Append(" l h f ");
            }
            List<object> rect = new List<object> { Math.Round(x0 - 1, 2), Math.Round(y0 - 1, 2), Math.Round(x1 + 1, 2), Math.Round(y1 + 1, 2) };
            PdfNew ap = PdfChange.Stream(Encoding.ASCII.GetBytes(ops.ToString()));
            Dictionary<string, object> gs = new Dictionary<string, object>(), box = new Dictionary<string, object>(), res = new Dictionary<string, object>();
            gs["BM"] = new PdfName("Multiply");
            box["Mg"] = gs;
            res["ExtGState"] = box;
            ap.Dict["Type"] = new PdfName("XObject"); ap.Dict["Subtype"] = new PdfName("Form"); ap.Dict["BBox"] = rect; ap.Dict["Resources"] = res;
            Dictionary<string, object> apd = new Dictionary<string, object>();
            apd["N"] = ap;
            PdfNew a = new PdfNew();
            a.Dict["Type"] = new PdfName("Annot"); a.Dict["Subtype"] = new PdfName(style == "underline" ? "Underline" : style == "strike" ? "StrikeOut" : "Highlight");
            a.Dict["Rect"] = rect; a.Dict["QuadPoints"] = quads; a.Dict["C"] = c; a.Dict["F"] = 4.0; a.Dict["AP"] = apd; a.Dict["P"] = Doc.PageRef(page); a.Dict["M"] = When();
            a.Dict["NM"] = new PdfText2(Encoding.ASCII.GetBytes(Guid.NewGuid().ToString("N")));
            if (!string.IsNullOrEmpty(author)) a.Dict["T"] = Words2(author);
            if (!string.IsNullOrEmpty(note)) a.Dict["Contents"] = Words2(note);
            Doc.OwnList(Doc.Page(page), "Annots").Add(a);
        }

        public void Note(int page, double x, double y, string note, string author)
        {
            double[] r = Dip(Doc.Box(page), Doc.Turn(page), x, y, 20, 20);
            PdfNew a = new PdfNew();
            a.Dict["Type"] = new PdfName("Annot"); a.Dict["Subtype"] = new PdfName("Text"); a.Dict["Name"] = new PdfName("Comment"); a.Dict["F"] = 28.0; a.Dict["C"] = Paint(null, "#ffe14d"); a.Dict["P"] = Doc.PageRef(page); a.Dict["M"] = When();
            a.Dict["Rect"] = new List<object> { r[0], r[1], r[0] + r[2], r[1] + r[3] };
            a.Dict["Contents"] = Words2(note);
            if (!string.IsNullOrEmpty(author)) a.Dict["T"] = Words2(author);
            Doc.OwnList(Doc.Page(page), "Annots").Add(a);
            Seen.Add(page);
        }

        public double[] Spot(List<int> on, string near, string side, double w, double h, out int page)
        {
            page = -1;
            for (int i = on.Count - 1; i >= 0; i--)
            {
                List<PdfHit> l = Words(on[i]).Find(near, false);
                if (l.Count == 0) continue;
                page = on[i];
                double[] b = PdfWords.Bounds(l[l.Count - 1].Lines[0]);
                if (side == "right") return new[] { b[2] + 8, b[1] + (b[3] - b[1]) / 2 - h * .42, w, h };
                if (side == "below") return new[] { b[0], b[1] - h - 2, w, h };
                if (side == "on") return new[] { b[0], b[1] + (b[3] - b[1]) / 2 - h / 2, w, h };
                return new[] { b[0], b[3] + 1, w, h };
            }
            return null;
        }

        public void Place(int page, double[] at, Bitmap img, bool alpha)
        {
            PdfNew x = alpha ? PdfPixels.Exact(img, true) : PdfPixels.Jpeg(img, 92);
            string name = Doc.Add(page, "XObject", "MgP", x);
            int turn = Doc.Turn(page);
            string m = turn == 90 ? "0 " + N(at[3]) + " " + N(-at[2]) + " 0 " + N(at[0] + at[2]) + " " + N(at[1]) : turn == 180 ? N(-at[2]) + " 0 0 " + N(-at[3]) + " " + N(at[0] + at[2]) + " " + N(at[1] + at[3]) : turn == 270 ? "0 " + N(-at[3]) + " " + N(at[2]) + " 0 " + N(at[0]) + " " + N(at[1] + at[3]) : N(at[2]) + " 0 0 " + N(at[3]) + " " + N(at[0]) + " " + N(at[1]);
            Doc.Draw(page, m + " cm /" + name + " Do", false);
            Seen.Add(page);
        }

        public static Bitmap Signature(Bitmap b)
        {
            int w = b.Width, h = b.Height;
            Bitmap m = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(m)) g.DrawImage(b, new Rectangle(0, 0, w, h));
            BitmapData d = m.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int[] px = new int[w * h];
            for (int y = 0; y < h; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * w, w);
            bool clear = false;
            for (int i = 0; i < px.Length && !clear; i += 7) if (((px[i] >> 24) & 255) < 200) clear = true;
            int x0 = w, y0 = h, x1 = -1, y1 = -1;
            if (!clear)
            {
                int cell = Math.Max(8, Math.Min(w, h) / 24), cw = w / cell + 1, ch = h / cell + 1;
                int[] light = new int[cw * ch];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int v = px[y * w + x], l = (((v >> 16) & 255) * 3 + ((v >> 8) & 255) * 6 + (v & 255)) / 10, k = y / cell * cw + x / cell; if (l > light[k]) light[k] = l; }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int v = px[y * w + x], r = (v >> 16) & 255, gr = (v >> 8) & 255, bl = v & 255, l = (r * 3 + gr * 6 + bl) / 10, paper = 0, cx = x / cell, cy = y / cell;
                        for (int j = Math.Max(0, cy - 1); j <= Math.Min(ch - 1, cy + 1); j++) for (int i = Math.Max(0, cx - 1); i <= Math.Min(cw - 1, cx + 1); i++) paper = Math.Max(paper, light[j * cw + i]);
                        double a = (paper - l) / Math.Max(40.0, paper * .55);
                        a = Math.Max(0, Math.Min(1, (a - .16) / .5));
                        int al = (int)(a * 255);
                        Func<int, int> own = delegate(int q) { return a < .05 ? 0 : (int)Math.Max(0, Math.Min(255, (q - paper * (1 - a)) / a)); };
                        px[y * w + x] = al << 24 | own(r) << 16 | own(gr) << 8 | own(bl);
                    }
            }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (((px[y * w + x] >> 24) & 255) > 60) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            for (int y = 0; y < h; y++) Marshal.Copy(px, y * w, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w);
            m.UnlockBits(d);
            if (x1 < x0) return m;
            Rectangle cut = Rectangle.Intersect(new Rectangle(x0 - 4, y0 - 4, x1 - x0 + 9, y1 - y0 + 9), new Rectangle(0, 0, w, h));
            Bitmap o = m.Clone(cut, PixelFormat.Format32bppArgb);
            m.Dispose();
            return o;
        }

        public void Print(List<int> on, string text, string family, double size, string color, double opacity, Func<int, double, double, double[]> where, double angle)
        {
            Color c = Picture.Paint(string.IsNullOrEmpty(color) ? "black" : color);
            foreach (int page in on)
            {
                string t = text.Replace("{page}", (page + 1).ToString(CultureInfo.InvariantCulture)).Replace("{pages}", Doc.Count.ToString(CultureInfo.InvariantCulture));
                string[] lines = t.Replace("\r", "").Split('\n');
                PdfType k;
                string key = "print " + family;
                if (!types.TryGetValue(key, out k) || !k.Has(t)) { k = PdfType.Named(string.IsNullOrEmpty(family) ? "Arial" : family, family, 0, false, t.Replace("\n", ""), false); if (k == null) throw new InvalidOperationException("No typeface on this PC has the letters of \"" + t + "\"."); types[key] = k; }
                double wide = 0;
                foreach (string l in lines) wide = Math.Max(wide, k.Width(l) * size / 1000);
                double high = size * (k.Up + 1.3 * (lines.Length - 1));
                double[] at = where(page, wide, high);
                string res = PdfChange.Name(Doc.Own(Doc.Own(Doc.Page(page), "Resources"), "Font"), "MgT", k.Font);
                StringBuilder ops = new StringBuilder();
                if (opacity < .999) { Dictionary<string, object> gs = new Dictionary<string, object>(); gs["ca"] = opacity; gs["CA"] = opacity; ops.Append('/').Append(Doc.Add(page, "ExtGState", "MgG", gs)).Append(" gs "); }
                double a = (angle + Doc.Turn(page)) * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
                ops.Append(N(c.R / 255.0)).Append(' ').Append(N(c.G / 255.0)).Append(' ').Append(N(c.B / 255.0)).Append(" rg BT /").Append(res).Append(' ').Append(N(size)).Append(" Tf ");
                for (int i = 0; i < lines.Length; i++)
                {
                    double w;
                    int n;
                    double off = at.Length > 2 && at[2] > 0 ? (wide - k.Width(lines[i]) * size / 1000) * at[2] : 0, down = high - size * (k.Up + 1.3 * i);
                    ops.Append(N(cos)).Append(' ').Append(N(sin)).Append(' ').Append(N(-sin)).Append(' ').Append(N(cos)).Append(' ').Append(N(at[0] + off * cos - down * sin)).Append(' ').Append(N(at[1] + off * sin + down * cos)).Append(" Tm <").Append(k.Codes(lines[i], out w, out n)).Append("> Tj ");
                }
                Doc.Draw(page, ops.Append("ET").ToString(), false);
                Seen.Add(page);
            }
            foreach (PdfType k in types.Values) k.Finish();
        }

        public string Squeeze(double dpi, int quality)
        {
            Dictionary<int, double> need = new Dictionary<int, double>();
            for (int i = 0; i < Doc.Count; i++)
            {
                PdfWords w;
                try { w = new PdfWords(Doc, i, fonts); }
                catch (LimitException) { continue; }
                foreach (PdfPlaced p in w.Pictures)
                {
                    if (p.Num == 0) continue;
                    Dictionary<string, object> d = Doc.F.Dict(new PdfRef { Num = p.Num });
                    double wide = Math.Sqrt(p.M[0] * p.M[0] + p.M[1] * p.M[1]) / 72 * dpi, high = Math.Sqrt(p.M[2] * p.M[2] + p.M[3] * p.M[3]) / 72 * dpi, by = Math.Max(wide / Math.Max(1, Doc.F.Int(d, "Width")), high / Math.Max(1, Doc.F.Int(d, "Height"))), had;
                    need[p.Num] = need.TryGetValue(p.Num, out had) ? Math.Max(had, by) : by;
                }
            }
            int made = 0, left = 0;
            foreach (KeyValuePair<int, double> n in need)
            {
                PdfStream st = Doc.F.Resolve(new PdfRef { Num = n.Key }) as PdfStream;
                if (st == null || st.Length < 6000) continue;
                bool jpeg;
                using (Bitmap b = PdfPixels.Read(Doc.F, new PdfRef { Num = n.Key }, out jpeg))
                {
                    if (b == null) { left++; continue; }
                    double by = n.Value < .92 ? n.Value : 1;
                    using (Bitmap s = by < 1 ? PdfPixels.Smaller(b, by) : new Bitmap(b))
                    {
                        PdfNew j = PdfPixels.Jpeg(s, quality), best = j;
                        if (!jpeg) { PdfNew x = PdfPixels.Exact(s, false); if (x.Data.Length < j.Data.Length * 1.3) best = x; }
                        if (best.Data.Length > st.Length * .92) continue;
                        foreach (string k in new[] { "SMask", "Mask" }) if (st.Dict.ContainsKey(k)) { if (k == "Mask" && Doc.F.Get(st.Dict, k) is List<object>) best = null; else best.Dict[k] = st.Dict[k]; if (best == null) break; }
                        if (best == null) continue;
                        Doc.Set(n.Key, best);
                        made++;
                    }
                }
            }
            for (int num = 1; num < Doc.F.Size; num++)
            {
                PdfStream st = Doc.F.Resolve(new PdfRef { Num = num }) as PdfStream;
                if (st == null || st.Dict.ContainsKey("Filter") || st.Length < 200 || PdfFile.Name(st.Dict, "Type") == "XRef" || PdfFile.Name(st.Dict, "Type") == "Metadata") continue;
                PdfNew z = PdfChange.Stream(Doc.F.Raw(st) ?? new byte[0]);
                foreach (KeyValuePair<string, object> kv in st.Dict) if (kv.Key != "Length") z.Dict[kv.Key] = kv.Value;
                Doc.Set(num, z);
            }
            foreach (KeyValuePair<int, Dictionary<string, object>> p in Doc.S.Pages) { p.Value.Remove("Thumb"); p.Value.Remove("PieceInfo"); }
            return made + " picture" + (made == 1 ? "" : "s") + " made smaller" + (left > 0 ? ", " + left + " left as they are (stored in a way Mingent doesn't change)" : "");
        }

        public List<string> Pictures(List<int> on, string folder, string stem)
        {
            List<string> made = new List<string>();
            HashSet<int> had = new HashSet<int>();
            foreach (int page in on)
                foreach (PdfPlaced p in Words(page).Pictures)
                {
                    if (p.Num == 0 || !had.Add(p.Num)) continue;
                    bool jpeg;
                    PdfStream st = Doc.F.Resolve(new PdfRef { Num = p.Num }) as PdfStream;
                    using (Bitmap b = PdfPixels.Read(Doc.F, new PdfRef { Num = p.Num }, out jpeg))
                    {
                        if (b == null || b.Width < 24 || b.Height < 24) continue;
                        string file = Path.Combine(folder, stem + "-p" + (page + 1) + "-" + (made.Count + 1) + (jpeg ? ".jpg" : ".png"));
                        if (jpeg) File.WriteAllBytes(file, Doc.F.Raw(st)); else b.Save(file, ImageFormat.Png);
                        made.Add(file);
                    }
                }
            return made;
        }
    }
}
