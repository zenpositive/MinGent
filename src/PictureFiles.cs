using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MinGent.Workspace;

namespace MinGent
{
    static class Facts
    {
        static readonly int[] Keep = { 0x010E, 0x010F, 0x0110, 0x0132, 0x013B, 0x8298, 0x829A, 0x829D, 0x8822, 0x8827, 0x9003, 0x9004, 0x9010, 0x9011, 0x9012, 0x9204, 0x9205, 0x9207, 0x9209, 0x920A, 0x9291, 0xA402, 0xA403, 0xA405, 0xA432, 0xA433, 0xA434 };

        public static List<PropertyItem> Of(string file, bool withPlace, out string place)
        {
            place = null;
            List<PropertyItem> l = new List<PropertyItem>();
            string e = Path.GetExtension(file).ToLowerInvariant();
            if (e != ".jpg" && e != ".jpeg" && e != ".jpe" && e != ".jfif" && e != ".tif" && e != ".tiff") return l;
            try
            {
                using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image i = Image.FromStream(fs, false, false))
                    foreach (PropertyItem p in i.PropertyItems)
                    {
                        if (p.Value == null || p.Value.Length > 4000) continue;
                        if (p.Id >= 0 && p.Id <= 0x1F) { if (p.Id == 2 || p.Id == 4) place = "place"; if (withPlace) l.Add(p); }
                        else if (Array.IndexOf(Keep, p.Id) >= 0) l.Add(p);
                    }
            }
            catch (Exception) { }
            return l;
        }

        static string Text(List<PropertyItem> l, int id)
        {
            foreach (PropertyItem p in l) if (p.Id == id && p.Type == 2) return Encoding.UTF8.GetString(p.Value).TrimEnd('\0', ' ');
            return "";
        }

        public static DateTime When(string file)
        {
            string place, t = Text(Of(file, false, out place), 0x9003);
            DateTime d;
            return DateTime.TryParseExact(t, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue;
        }

        public static string Told(string file)
        {
            string place;
            List<PropertyItem> l = Of(file, false, out place);
            string made = Text(l, 0x010F), model = Text(l, 0x0110);
            if (made.Length > 0 && model.StartsWith(made.Split(' ')[0], StringComparison.OrdinalIgnoreCase)) made = "";
            string camera = (made + " " + model).Trim();
            DateTime d = When(file);
            string s = d != DateTime.MinValue ? "Taken " + d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "";
            if (camera.Length > 0) s += (s.Length > 0 ? " with " : "Taken with ") + camera;
            if (place != null) s += (s.Length > 0 ? ". " : "") + "The file holds the place where it was taken";
            return s.Length > 0 ? s + "." : "";
        }

        public static bool IsPhoto(Bitmap b)
        {
            int w = b.Width, h = b.Height, step = Math.Max(2, (int)Math.Sqrt((double)w * h / 12000)), same = 0, all = 0;
            HashSet<int> colours = new HashSet<int>();
            for (int y = 0; y + 1 < h; y += step)
                for (int x = 0; x + 1 < w; x += step)
                {
                    Color c = b.GetPixel(x, y), d = b.GetPixel(x + 1, y);
                    all++;
                    if (c.ToArgb() == d.ToArgb()) same++;
                    colours.Add((c.R >> 3) << 10 | (c.G >> 3) << 5 | c.B >> 3);
                }
            return all > 0 && (same < all * 0.62 || colours.Count > all / 9 + 220);
        }

        public static ulong Print(Bitmap b)
        {
            ulong r = 0;
            using (Bitmap s = new Bitmap(9, 8, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(b, new Rectangle(0, 0, 9, 8)); }
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) { Color c = s.GetPixel(x, y), d = s.GetPixel(x + 1, y); r = r << 1 | (0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 0.299 * d.R + 0.587 * d.G + 0.114 * d.B ? 1UL : 0); }
            }
            return r;
        }

        public static int Apart(ulong a, ulong b)
        {
            int n = 0;
            for (ulong x = a ^ b; x != 0; x &= x - 1) n++;
            return n;
        }
    }

    sealed class PicturePage
    {
        public byte[] Jpeg;
        public int W, H;
        public double Wide, High;
        public List<OcrLine> Lines;

        public static PicturePage Of(Picture p, int quality, bool read, string language)
        {
            PicturePage g = new PicturePage { W = p.Width, H = p.Height, Jpeg = p.Encode(".jpg", quality < 1 ? 84 : quality) };
            double r = (double)p.Width / p.Height, a4 = 595.28 / 841.89;
            if (Math.Abs(r / a4 - 1) < 0.02) { g.Wide = 595.28; g.High = 841.89; }
            else if (Math.Abs(r * a4 - 1) < 0.02) { g.Wide = 841.89; g.High = 595.28; }
            else if (Math.Abs(r / (8.5 / 11) - 1) < 0.012) { g.Wide = 612; g.High = 792; }
            else { double k = Math.Min(841.89 / Math.Max(p.Width, p.Height), 72.0 / 150); g.Wide = p.Width * k; g.High = p.Height * k; }
            if (read) try { g.Lines = Ocr.Lines(p, language); } catch (Exception) { }
            return g;
        }

        static double Alike(string a, string b)
        {
            a = Regex.Replace(a, @"\s+", "").ToLowerInvariant(); b = Regex.Replace(b, @"\s+", "").ToLowerInvariant();
            if (a.Length == 0 || b.Length == 0) return 0;
            int[] was = new int[b.Length + 1], now = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) was[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                now[0] = i;
                for (int j = 1; j <= b.Length; j++) now[j] = Math.Min(Math.Min(now[j - 1], was[j]) + 1, was[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                int[] t = was; was = now; now = t;
            }
            return 1 - was[b.Length] / (double)Math.Max(a.Length, b.Length);
        }

        public void Written(string text)
        {
            List<string> right = new List<string>();
            foreach (string s in text.Replace("\r", "").Split('\n')) if (s.Trim().Length > 0) right.Add(s.Trim().Replace("\t", "  "));
            if (right.Count == 0) return;
            List<List<OcrLine>> rows = Lines == null ? new List<List<OcrLine>>() : Ocr.Rows(Lines);
            int n = rows.Count, m = right.Count;
            string[] read = new string[n];
            for (int i = 0; i < n; i++) read[i] = string.Join(" ", rows[i].ConvertAll(delegate(OcrLine l) { return l.Text; }).ToArray());
            double[,] best = new double[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--) for (int j = m - 1; j >= 0; j--) { double s = Alike(read[i], right[j]); best[i, j] = Math.Max(Math.Max(best[i + 1, j], best[i, j + 1]), s > 0.34 ? s + best[i + 1, j + 1] : 0); }
            int[] to = new int[m];
            for (int j = 0; j < m; j++) to[j] = -1;
            for (int i = 0, j = 0; i < n && j < m; )
            {
                double s = Alike(read[i], right[j]);
                if (s > 0.34 && Math.Abs(best[i, j] - s - best[i + 1, j + 1]) < 1e-9) { to[j] = i; i++; j++; }
                else if (best[i + 1, j] >= best[i, j + 1]) i++; else j++;
            }
            List<OcrLine> done = new List<OcrLine>();
            double[] top = new double[m], high = new double[m];
            double tall = H / 60.0, left = W * 0.08, letter = W / 70.0;
            List<double> sizes = new List<double>(), lefts = new List<double>();
            for (int i = 0; i < n; i++) { double x = W, h = 0; foreach (OcrLine l in rows[i]) { x = Math.Min(x, l.X); h = Math.Max(h, l.Height); } sizes.Add(h); lefts.Add(x); }
            if (sizes.Count > 0) { sizes.Sort(); lefts.Sort(); tall = sizes[sizes.Count / 2]; left = lefts[lefts.Count / 2]; letter = tall * 0.55; }
            for (int j = 0; j < m; j++) if (to[j] >= 0) { double y = H, h = 0; foreach (OcrLine l in rows[to[j]]) { y = Math.Min(y, l.Y); h = Math.Max(h, l.Height); } top[j] = y; high[j] = h; }
            for (int j = 0; j < m; j++)
            {
                if (to[j] >= 0)
                {
                    List<OcrLine> row = rows[to[j]];
                    row.Sort(delegate(OcrLine a, OcrLine b) { return a.X.CompareTo(b.X); });
                    string[] parts = Regex.Split(right[j], @"\s{2,}");
                    if (parts.Length == row.Count) { for (int k = 0; k < parts.Length; k++) done.Add(new OcrLine { Text = parts[k], X = row[k].X, Y = row[k].Y, Width = row[k].Width, Height = row[k].Height }); continue; }
                    double x = row[0].X, end = 0;
                    foreach (OcrLine l in row) end = Math.Max(end, l.X + l.Width);
                    done.Add(new OcrLine { Text = right[j], X = x, Y = top[j], Width = end - x, Height = high[j] });
                    continue;
                }
                int a0 = j - 1, b0 = j + 1;
                while (a0 >= 0 && to[a0] < 0) a0--;
                while (b0 < m && to[b0] < 0) b0++;
                double from = a0 >= 0 ? top[a0] : b0 < m ? Math.Max(0, top[b0] - (b0 + 1) * tall * 1.6) : H * 0.05, upto = b0 < m ? top[b0] : a0 >= 0 ? Math.Min(H - tall, from + (m - a0) * tall * 1.6) : H * 0.95;
                done.Add(new OcrLine { Text = right[j], X = left, Y = from + (upto - from) * (j - a0) / (b0 - a0), Width = Math.Min(W - left, right[j].Length * letter), Height = tall });
            }
            Lines = done;
        }

        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static string Hex(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) sb.Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static byte[] Book(List<PicturePage> pages)
        {
            using (MemoryStream o = new MemoryStream())
            {
                List<long> at = new List<long> { 0 };
                Action<string> put = delegate(string s) { byte[] b = Encoding.GetEncoding(28591).GetBytes(s); o.Write(b, 0, b.Length); };
                Func<string, byte[], int> obj = delegate(string head, byte[] data)
                {
                    int n = at.Count;
                    at.Add(o.Position);
                    put(n + " 0 obj\n" + head);
                    if (data != null) { put("\nstream\n"); o.Write(data, 0, data.Length); put("\nendstream"); }
                    put("\nendobj\n");
                    return n;
                };
                put("%PDF-1.5\n%\u00e2\u00e3\u00cf\u00d3\n");
                int font = pages.Count * 3 + 3, map = font + 2, tree = pages.Count * 3 + 1;
                List<string> kids = new List<string>();
                foreach (PicturePage p in pages)
                {
                    int image = obj("<</Type/XObject/Subtype/Image/Width " + p.W + "/Height " + p.H + "/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length " + p.Jpeg.Length + ">>", p.Jpeg);
                    StringBuilder c = new StringBuilder("q " + N(p.Wide) + " 0 0 " + N(p.High) + " 0 0 cm /P Do Q\n");
                    if (p.Lines != null && p.Lines.Count > 0)
                    {
                        double k = p.Wide / p.W;
                        c.Append("BT 3 Tr\n");
                        foreach (OcrLine l in p.Lines)
                            foreach (OcrLine w in l.Words.Count > 0 ? l.Words : new List<OcrLine> { l })
                            {
                                if (string.IsNullOrEmpty(w.Text)) continue;
                                double size = Math.Max(1, w.Height * k * 1.1), wide = w.Width * k;
                                c.Append("/F ").Append(N(size)).Append(" Tf ").Append(N(Math.Max(5, wide / (w.Text.Length * 0.5 * size) * 100))).Append(" Tz 1 0 0 1 ").Append(N(w.X * k)).Append(' ').Append(N(p.High - (w.Y + w.Height) * k + size * 0.12)).Append(" Tm <").Append(Hex(w.Text + " ")).Append("> Tj\n");
                            }
                        c.Append("ET\n");
                    }
                    byte[] body = Encoding.ASCII.GetBytes(c.ToString());
                    int content = obj("<</Length " + body.Length + ">>", body);
                    kids.Add(obj("<</Type/Page/Parent " + tree + " 0 R/MediaBox[0 0 " + N(p.Wide) + " " + N(p.High) + "]/Resources<</XObject<</P " + image + " 0 R>>/Font<</F " + font + " 0 R>>>>/Contents " + content + " 0 R>>", null) + " 0 R");
                }
                obj("<</Type/Pages/Count " + pages.Count + "/Kids[" + string.Join(" ", kids.ToArray()) + "]>>", null);
                int root = obj("<</Type/Catalog/Pages " + tree + " 0 R>>", null);
                obj("<</Type/Font/Subtype/Type0/BaseFont/Helvetica/Encoding/Identity-H/DescendantFonts[" + (font + 1) + " 0 R]/ToUnicode " + map + " 0 R>>", null);
                obj("<</Type/Font/Subtype/CIDFontType2/BaseFont/Helvetica/CIDSystemInfo<</Registry(Adobe)/Ordering(Identity)/Supplement 0>>/DW 500/FontDescriptor " + (map + 1) + " 0 R>>", null);
                byte[] cmap = Encoding.ASCII.GetBytes("/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CIDSystemInfo <</Registry (Adobe) /Ordering (UCS) /Supplement 0>> def /CMapName /Adobe-Identity-UCS def /CMapType 2 def 1 begincodespacerange <0000> <FFFF> endcodespacerange 1 beginbfrange <0000> <FFFF> <0000> endbfrange endcmap CMapName currentdict /CMap defineresource pop end end");
                obj("<</Length " + cmap.Length + ">>", cmap);
                obj("<</Type/FontDescriptor/FontName/Helvetica/Flags 32/FontBBox[-166 -225 1000 931]/ItalicAngle 0/Ascent 718/Descent -207/CapHeight 718/StemV 88>>", null);
                long table = o.Position;
                put("xref\n0 " + at.Count + "\n0000000000 65535 f \n");
                for (int i = 1; i < at.Count; i++) put(at[i].ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n \n");
                put("trailer\n<</Size " + at.Count + "/Root " + root + " 0 R>>\nstartxref\n" + table + "\n%%EOF\n");
                return o.ToArray();
            }
        }
    }

    static class IconSet
    {
        static Bitmap At(Photo p, int size, double fill, Color ground)
        {
            int inner = Math.Max(1, (int)Math.Round(size * fill));
            Photo s = p.Size(inner, inner);
            if (inner < 96 && p.W > inner * 1.5) { s = s.Copy(); Mend.Sharpen(s, inner < 40 ? 0.34 : 0.2, 0.6); }
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b))
            using (Bitmap q = s.Bitmap(false))
            {
                g.Clear(ground);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(q, new Rectangle((size - inner) / 2, (size - inner) / 2, inner, inner));
            }
            return b;
        }

        static byte[] Png(Bitmap b, bool flat)
        {
            using (b)
            using (MemoryStream ms = new MemoryStream())
            {
                if (!flat) { b.Save(ms, ImageFormat.Png); return ms.ToArray(); }
                using (Bitmap f = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb)) { using (Graphics g = Graphics.FromImage(f)) g.DrawImage(b, 0, 0, b.Width, b.Height); f.Save(ms, ImageFormat.Png); }
                return ms.ToArray();
            }
        }

        static byte[] Ico(Photo p, int[] sizes)
        {
            List<byte[]> l = new List<byte[]>();
            foreach (int s in sizes) l.Add(Png(At(p, s, 1, Color.Transparent), false));
            using (MemoryStream o = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(o))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)l.Count);
                int offset = 6 + 16 * l.Count;
                for (int i = 0; i < l.Count; i++) { byte s = (byte)(sizes[i] >= 256 ? 0 : sizes[i]); w.Write(s); w.Write(s); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(l[i].Length); w.Write(offset); offset += l[i].Length; }
                foreach (byte[] b in l) w.Write(b);
                w.Flush();
                return o.ToArray();
            }
        }

        static byte[] Icns(Photo p)
        {
            using (MemoryStream body = new MemoryStream())
            {
                foreach (KeyValuePair<string, int> k in new Dictionary<string, int> { { "icp4", 16 }, { "icp5", 32 }, { "ic07", 128 }, { "ic08", 256 }, { "ic09", 512 }, { "ic10", 1024 }, { "ic11", 32 }, { "ic12", 64 }, { "ic13", 256 }, { "ic14", 512 } })
                {
                    byte[] d = Png(At(p, k.Value, 0.805, Color.Transparent), false);
                    Big(body, k.Key, d.Length + 8);
                    body.Write(d, 0, d.Length);
                }
                using (MemoryStream o = new MemoryStream()) { Big(o, "icns", (int)body.Length + 8); body.WriteTo(o); return o.ToArray(); }
            }
        }

        static void Big(Stream s, string name, int size)
        {
            s.Write(Encoding.ASCII.GetBytes(name), 0, 4);
            s.Write(new[] { (byte)(size >> 24), (byte)(size >> 16), (byte)(size >> 8), (byte)size }, 0, 4);
        }

        static Color Ground(Bitmap b)
        {
            Dictionary<int, int> n = new Dictionary<int, int>();
            int step = Math.Max(1, b.Width / 64), best = -1, most = 0;
            for (int i = 0; i < b.Width; i += step)
                foreach (Point p in new[] { new Point(i, b.Height / 24), new Point(i, b.Height - 1 - b.Height / 24), new Point(b.Width / 24, Math.Min(b.Height - 1, i)), new Point(b.Width - 1 - b.Width / 24, Math.Min(b.Height - 1, i)) })
                {
                    Color c = b.GetPixel(p.X, p.Y);
                    if (c.A < 200) continue;
                    int k = c.R >> 3 << 10 | c.G >> 3 << 5 | c.B >> 3, v;
                    n.TryGetValue(k, out v);
                    n[k] = v + 1;
                    if (v + 1 > most) { most = v + 1; best = k; }
                }
            return best < 0 || most < 30 ? Color.White : Color.FromArgb((best >> 10 & 31) * 255 / 31, (best >> 5 & 31) * 255 / 31, (best & 31) * 255 / 31);
        }

        public static string Make(Picture pic, string set, string dir, Action<string, byte[]> save)
        {
            if (pic.Width != pic.Height) return "the picture has to be square and is " + pic.Width + "x" + pic.Height + ": crop 1:1 in changes makes it so";
            Photo p = Photo.From(pic.Bitmap);
            Color ground = Ground(pic.Bitmap);
            bool clear = p.A != null;
            StringBuilder sb = new StringBuilder();
            List<string> want = new List<string>();
            foreach (string s in set.ToLowerInvariant().Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)) want.Add(s == "ios" || s == "ipad" || s == "apple" ? "iphone" : s == "website" || s == "favicon" || s == "pwa" || s == "site" ? "web" : s == "macos" ? "mac" : s == "win" || s == "exe" ? "windows" : s);
            if (want.Contains("all")) want = new List<string> { "windows", "web", "iphone", "android", "mac" };
            foreach (string w in want)
            {
                string at = want.Count > 1 ? Path.Combine(dir, w) : dir;
                if (w == "windows") { save(Path.Combine(at, "app.ico"), Ico(p, new[] { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 })); sb.Append("Windows: app.ico holds ten sizes from 16 to 256.\n"); }
                else if (w == "web")
                {
                    save(Path.Combine(at, "favicon.ico"), Ico(p, new[] { 16, 32, 48 }));
                    save(Path.Combine(at, "icon-192.png"), Png(At(p, 192, 1, Color.Transparent), false));
                    save(Path.Combine(at, "icon-512.png"), Png(At(p, 512, 1, Color.Transparent), false));
                    save(Path.Combine(at, "icon-maskable-512.png"), Png(At(p, 512, clear ? 0.62 : 0.8, ground), true));
                    save(Path.Combine(at, "apple-touch-icon.png"), Png(At(p, 180, clear ? 0.8 : 1, ground), true));
                    save(Path.Combine(at, "site.webmanifest"), new UTF8Encoding(false).GetBytes("{\n  \"icons\": [\n    { \"src\": \"/icon-192.png\", \"type\": \"image/png\", \"sizes\": \"192x192\" },\n    { \"src\": \"/icon-512.png\", \"type\": \"image/png\", \"sizes\": \"512x512\" },\n    { \"src\": \"/icon-maskable-512.png\", \"type\": \"image/png\", \"sizes\": \"512x512\", \"purpose\": \"maskable\" }\n  ]\n}\n"));
                    sb.Append("Web, into the site's top folder, with this in <head>:\n<link rel=\"icon\" href=\"/favicon.ico\" sizes=\"32x32\">\n<link rel=\"icon\" type=\"image/png\" href=\"/icon-192.png\" sizes=\"192x192\">\n<link rel=\"apple-touch-icon\" href=\"/apple-touch-icon.png\">\n<link rel=\"manifest\" href=\"/site.webmanifest\">\n");
                }
                else if (w == "iphone") { save(Path.Combine(at, "AppIcon-1024.png"), Png(At(p, 1024, clear ? 0.8 : 1, ground), true)); sb.Append("iPhone and iPad: AppIcon-1024.png, square and without transparency; Xcode makes the other sizes and Apple rounds the corners.\n"); }
                else if (w == "mac") { save(Path.Combine(at, "AppIcon.icns"), Icns(p)); sb.Append("Mac: AppIcon.icns with ten sizes and the usual margin.\n"); }
                else if (w == "android")
                {
                    foreach (KeyValuePair<string, double> d in new Dictionary<string, double> { { "mdpi", 1 }, { "hdpi", 1.5 }, { "xhdpi", 2 }, { "xxhdpi", 3 }, { "xxxhdpi", 4 } })
                    {
                        save(Path.Combine(at, "res", "mipmap-" + d.Key, "ic_launcher.png"), Png(At(p, (int)(48 * d.Value), 1, Color.Transparent), false));
                        save(Path.Combine(at, "res", "mipmap-" + d.Key, "ic_launcher_foreground.png"), Png(At(p, (int)(108 * d.Value), 0.61, Color.Transparent), false));
                    }
                    string hex = "#" + ground.R.ToString("X2") + ground.G.ToString("X2") + ground.B.ToString("X2");
                    UTF8Encoding u = new UTF8Encoding(false);
                    save(Path.Combine(at, "res", "mipmap-anydpi-v26", "ic_launcher.xml"), u.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<adaptive-icon xmlns:android=\"http://schemas.android.com/apk/res/android\">\n    <background android:drawable=\"@color/ic_launcher_background\"/>\n    <foreground android:drawable=\"@mipmap/ic_launcher_foreground\"/>\n</adaptive-icon>\n"));
                    save(Path.Combine(at, "res", "values", "ic_launcher_background.xml"), u.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n    <color name=\"ic_launcher_background\">" + hex + "</color>\n</resources>\n"));
                    save(Path.Combine(at, "play-store-512.png"), Png(At(p, 512, clear ? 0.8 : 1, ground), true));
                    sb.Append("Android: res goes into app/src/main; the icon's ground is ").Append(hex).Append(" in values/ic_launcher_background.xml. play-store-512.png is for the shop page.\n");
                }
                else sb.Append("Unknown: ").Append(w).Append(". There are windows, web, iphone, android and mac.\n");
            }
            if (pic.Width < 512) sb.Append("The picture is only ").Append(pic.Width).Append(" pixels wide, so the big sizes are soft; one of 1024 is better.\n");
            return sb.ToString().TrimEnd();
        }

        public static Bitmap Look(Picture pic)
        {
            Photo p = Photo.From(pic.Bitmap);
            int[] sizes = { 128, 64, 48, 32, 24, 16 };
            Bitmap b = new Bitmap(1000, 420, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                g.FillRectangle(new SolidBrush(Color.FromArgb(24, 24, 26)), 0, 210, 1000, 210);
                for (int row = 0; row < 2; row++)
                {
                    int x = 40;
                    foreach (int s in sizes) { using (Bitmap q = At(p, s, 1, Color.Transparent)) g.DrawImage(q, x, row * 210 + (210 - s) / 2, s, s); x += s + 40; }
                    using (Bitmap q = At(p, 16, 1, Color.Transparent)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(q, 640, row * 210 + 41, 128, 128); }
                    using (Bitmap q = At(p, 24, 1, Color.Transparent)) g.DrawImage(q, 800, row * 210 + 33, 144, 144);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Default;
                }
            }
            return b;
        }
    }

    static class WebPicture
    {
        const string Page = "<!doctype html><meta charset=\"utf-8\"><script src=\"picture.js\"></script><script>var made='';function go(q){made='';var i=new Image();i.onload=function(){var c=document.createElement('canvas');c.width=i.naturalWidth;c.height=i.naturalHeight;c.getContext('2d').drawImage(i,0,0);c.toBlob(function(b){if(!b||b.type!='image/webp'){made='!';return}var r=new FileReader();r.onload=function(){made=r.result.slice(r.result.indexOf(',')+1)};r.readAsDataURL(b)},'image/webp',q)};i.onerror=function(){made='!'};i.src=picture;return 1}</script>";

        public static byte[] Encode(ToolContext ctx, Picture p, int quality)
        {
            BrowserPane mine = ctx.Browser as BrowserPane, pane = mine == null ? null : mine.Studio ?? mine.Backstage;
            if (pane == null) throw new NotSupportedException("WebP files are written with the built-in browser, and it isn't there; .jpg or .png work without it");
            string temp = Path.Combine(Path.GetTempPath(), "mingent-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            Directory.CreateDirectory(temp);
            try
            {
                string file = Path.Combine(temp, "page.html");
                File.WriteAllText(file, Page, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(temp, "picture.js"), "var picture='data:image/png;base64," + Convert.ToBase64String(p.Encode(".png", 100)) + "';", new UTF8Encoding(false));
                byte[] data = null;
                string err = pane.Reel(file, 200, 200, ctx.Ct, delegate(ReelPage page)
                {
                    page.Get("go(" + (quality / 100.0).ToString("0.##", CultureInfo.InvariantCulture) + ")");
                    for (int i = 0; i < 600; i++)
                    {
                        if (ctx.Ct.IsCancelled) return "stopped";
                        string got = page.Get("made.length>1?'y':made") as string;
                        if (got == "!") return "the picture could not be written as WebP";
                        if (got == "y") { data = Convert.FromBase64String((string)page.Get("made")); return null; }
                        System.Threading.Thread.Sleep(50);
                    }
                    return "the browser took too long";
                });
                if (err != null || data == null) throw new IOException(err ?? "no WebP file came out");
                return data;
            }
            finally { try { Directory.Delete(temp, true); } catch (Exception) { } }
        }
    }

    static class IconSheet
    {
        public static readonly string[] Usual = { "16", "24", "32", "48", "64", "128", "256" };

        public static Bitmap Of(Picture p, out string busy)
        {
            busy = "";
            Dictionary<int, Bitmap> at = new Dictionary<int, Bitmap>();
            try
            {
                foreach (int s in new[] { 256, 48, 32, 16 })
                    using (Picture q = p.Clone()) { q.Fit(s, s).Canvas(s, s, "transparent"); at[s] = new Bitmap(q.Bitmap); }
                Dictionary<int, int> tones = new Dictionary<int, int>();
                int full = 0, main = 0;
                Bitmap small = at[32];
                for (int y = 0; y < small.Height; y++)
                    for (int x = 0; x < small.Width; x++)
                    {
                        Color c = small.GetPixel(x, y);
                        if (c.A < 128) continue;
                        full++;
                        int tone = c.R >> 4 << 8 | c.G >> 4 << 4 | c.B >> 4, n;
                        tones.TryGetValue(tone, out n);
                        tones[tone] = ++n;
                        main = Math.Max(main, n);
                    }
                if (full > 1000 && tones.Count > 70 && main < full * 0.18) busy = " It is a square piece of a photo with " + tones.Count + " tones at 32 pixels, and that turns to mush among other icons. An icon is one thing seen at once: cutout the subject, crop close to the part people know it by, put it large on one strong colour of the picture (background) and round the corners (round), or leave the ground clear.";
                Bitmap o = new Bitmap(1000, 640, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(o))
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    for (int side = 0; side < 2; side++)
                    {
                        int top = side * 320;
                        using (SolidBrush b = new SolidBrush(side == 0 ? Color.FromArgb(238, 240, 243) : Color.FromArgb(32, 32, 34))) g.FillRectangle(b, 0, top, 1000, 320);
                        g.DrawImage(at[256], new Rectangle(32, top + 32, 256, 256));
                        int x = 328;
                        foreach (int s in new[] { 48, 32, 16 }) { g.DrawImage(at[s], new Rectangle(x, top + 32, s, s)); x += s + 24; }
                        x = 328;
                        foreach (int s in new[] { 48, 32, 16 }) { int big = s == 16 ? 128 : s == 32 ? 160 : 192; g.DrawImage(at[s], new Rectangle(x, top + 96, big, big)); x += big + 24; }
                    }
                }
                return o;
            }
            finally { foreach (Bitmap b in at.Values) b.Dispose(); }
        }
    }
}
