using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Text;

namespace MinGent.Workspace
{
    public sealed class Picture : IDisposable
    {
        Bitmap bmp;

        internal Picture(Bitmap b) { bmp = b; }

        internal List<PropertyItem> Meta;

        public Bitmap Bitmap { get { return bmp; } }
        public int Width { get { return bmp.Width; } }
        public int Height { get { return bmp.Height; } }

        public void Dispose() { if (bmp != null) { bmp.Dispose(); bmp = null; } }

        static readonly string[] Native = { ".png", ".jpg", ".jpeg", ".jpe", ".jfif", ".bmp", ".dib", ".gif", ".tif", ".tiff", ".ico" };

        public static Picture Load(string path)
        {
            string full = Files.Full(path);
            if (!File.Exists(full)) throw new FileNotFoundException("File not found: " + full);
            byte[] data = File.ReadAllBytes(full);
            return FromBytes(data, Path.GetExtension(full));
        }

        public static Picture FromBytes(byte[] data, string ext)
        {
            ext = (ext ?? "").ToLowerInvariant();
            if (Array.IndexOf(Native, ext) >= 0 || !WinRt.Available)
            {
                try
                {
                    using (MemoryStream ms = new MemoryStream(data))
                    using (System.Drawing.Image img = System.Drawing.Image.FromStream(ms, true))
                        return new Picture(Upright(img));
                }
                catch (ArgumentException) { if (!WinRt.Available) throw new NotSupportedException("Windows can't read this image."); }
            }
            byte[] png = WinRt.DecodeToPng(data);
            using (MemoryStream ms = new MemoryStream(png))
            using (System.Drawing.Image img = System.Drawing.Image.FromStream(ms))
                return new Picture(Copy(img));
        }

        static Bitmap Copy(System.Drawing.Image img)
        {
            Bitmap b = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(img, 0, 0, img.Width, img.Height); }
            return b;
        }

        static Bitmap Upright(System.Drawing.Image img)
        {
            Bitmap b = Copy(img);
            int orientation = 1;
            foreach (int id in img.PropertyIdList)
                if (id == 0x0112) { PropertyItem p = img.GetPropertyItem(0x0112); if (p.Value != null && p.Value.Length >= 2) orientation = BitConverter.ToUInt16(p.Value, 0); }
            RotateFlipType t = RotateFlipType.RotateNoneFlipNone;
            switch (orientation)
            {
                case 2: t = RotateFlipType.RotateNoneFlipX; break;
                case 3: t = RotateFlipType.Rotate180FlipNone; break;
                case 4: t = RotateFlipType.Rotate180FlipX; break;
                case 5: t = RotateFlipType.Rotate90FlipX; break;
                case 6: t = RotateFlipType.Rotate90FlipNone; break;
                case 7: t = RotateFlipType.Rotate270FlipX; break;
                case 8: t = RotateFlipType.Rotate270FlipNone; break;
            }
            if (t != RotateFlipType.RotateNoneFlipNone) b.RotateFlip(t);
            return b;
        }

        public static Picture New(int width, int height) { return New(width, height, "transparent"); }

        public static Picture New(int width, int height, string color)
        {
            if (width < 1 || height < 1 || (long)width * height > 400000000L) throw new ArgumentException("The size must be between 1x1 and about 20000x20000 pixels.");
            Bitmap b = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b)) g.Clear(Paint(color));
            return new Picture(b);
        }

        public Picture Clone() { return new Picture(Copy(bmp)); }

        public static Color Paint(string color)
        {
            string c = (color ?? "").Trim();
            if (c.Length == 0 || c.Equals("transparent", StringComparison.OrdinalIgnoreCase) || c.Equals("none", StringComparison.OrdinalIgnoreCase)) return Color.Transparent;
            if (c.StartsWith("#"))
            {
                string h = c.Substring(1);
                if (h.Length == 3) h = "" + h[0] + h[0] + h[1] + h[1] + h[2] + h[2];
                uint v;
                if ((h.Length == 6 || h.Length == 8) && uint.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                    return h.Length == 6 ? Color.FromArgb(255, (int)(v >> 16) & 255, (int)(v >> 8) & 255, (int)v & 255) : Color.FromArgb((int)(v >> 24) & 255, (int)(v >> 16) & 255, (int)(v >> 8) & 255, (int)v & 255);
            }
            if (c.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
            {
                string[] p = c.Substring(c.IndexOf('(') + 1).TrimEnd(')').Split(',');
                if (p.Length >= 3)
                {
                    int a = p.Length > 3 ? (int)Math.Round(double.Parse(p[3], CultureInfo.InvariantCulture) * (p[3].Contains(".") || double.Parse(p[3], CultureInfo.InvariantCulture) <= 1 ? 255 : 1)) : 255;
                    return Color.FromArgb(Clamp(a), Clamp(int.Parse(p[0].Trim())), Clamp(int.Parse(p[1].Trim())), Clamp(int.Parse(p[2].Trim())));
                }
            }
            Color n = Color.FromName(c.Replace(" ", ""));
            if (n.A == 0 && n.R == 0 && n.G == 0 && n.B == 0 && !n.IsKnownColor) throw new ArgumentException("Unknown color \"" + color + "\". Use #RRGGBB, #AARRGGBB, rgb(r,g,b) or a name like red.");
            return n;
        }

        static int Clamp(int v) { return Math.Max(0, Math.Min(255, v)); }

        Picture Replace(Bitmap b) { bmp.Dispose(); bmp = b; return this; }

        static Graphics Smooth(Bitmap b)
        {
            Graphics g = Graphics.FromImage(b);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            return g;
        }

        public Picture Resize(int width, int height)
        {
            if (width < 1 || height < 1) throw new ArgumentException("Width and height must be at least 1.");
            Bitmap b = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Smooth(b))
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(bmp, new Rectangle(0, 0, width, height), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
            }
            return Replace(b);
        }

        public Picture Fit(int maxWidth, int maxHeight)
        {
            double k = Math.Min((double)maxWidth / bmp.Width, (double)maxHeight / bmp.Height);
            return Resize(Math.Max(1, (int)Math.Round(bmp.Width * k)), Math.Max(1, (int)Math.Round(bmp.Height * k)));
        }

        public Picture Scale(double factor) { return Resize(Math.Max(1, (int)Math.Round(bmp.Width * factor)), Math.Max(1, (int)Math.Round(bmp.Height * factor))); }

        public Picture Cover(int width, int height)
        {
            double k = Math.Max((double)width / bmp.Width, (double)height / bmp.Height);
            Resize(Math.Max(width, (int)Math.Ceiling(bmp.Width * k)), Math.Max(height, (int)Math.Ceiling(bmp.Height * k)));
            return Crop((bmp.Width - width) / 2, (bmp.Height - height) / 2, width, height);
        }

        public Picture Crop(int x, int y, int width, int height)
        {
            Rectangle r = Rectangle.Intersect(new Rectangle(x, y, width, height), new Rectangle(0, 0, bmp.Width, bmp.Height));
            if (r.Width < 1 || r.Height < 1) throw new ArgumentException("The crop area is outside the picture (" + bmp.Width + "x" + bmp.Height + ").");
            return Replace(bmp.Clone(r, PixelFormat.Format32bppArgb));
        }

        public Picture Trim() { return Trim(16); }

        public Picture Trim(int tolerance)
        {
            Color corner = bmp.GetPixel(0, 0);
            int x0 = bmp.Width, y0 = bmp.Height, x1 = -1, y1 = -1;
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[d.Stride];
                for (int y = 0; y < bmp.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, row, 0, d.Stride);
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        int i = x * 4;
                        if (Math.Abs(row[i] - corner.B) <= tolerance && Math.Abs(row[i + 1] - corner.G) <= tolerance && Math.Abs(row[i + 2] - corner.R) <= tolerance && Math.Abs(row[i + 3] - corner.A) <= tolerance) continue;
                        if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
                }
            }
            finally { bmp.UnlockBits(d); }
            if (x1 < 0) return this;
            return Crop(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        public Picture Rotate(double degrees)
        {
            double d = ((degrees % 360) + 360) % 360;
            if (d == 90) { bmp.RotateFlip(RotateFlipType.Rotate90FlipNone); return this; }
            if (d == 180) { bmp.RotateFlip(RotateFlipType.Rotate180FlipNone); return this; }
            if (d == 270) { bmp.RotateFlip(RotateFlipType.Rotate270FlipNone); return this; }
            if (d == 0) return this;
            double rad = d * Math.PI / 180, c = Math.Abs(Math.Cos(rad)), s = Math.Abs(Math.Sin(rad));
            int w = (int)Math.Ceiling(bmp.Width * c + bmp.Height * s), h = (int)Math.Ceiling(bmp.Width * s + bmp.Height * c);
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Smooth(b))
            {
                g.TranslateTransform(w / 2f, h / 2f);
                g.RotateTransform((float)d);
                g.DrawImage(bmp, -bmp.Width / 2f, -bmp.Height / 2f, bmp.Width, bmp.Height);
            }
            return Replace(b);
        }

        public Picture FlipHorizontal() { bmp.RotateFlip(RotateFlipType.RotateNoneFlipX); return this; }

        public Picture FlipVertical() { bmp.RotateFlip(RotateFlipType.RotateNoneFlipY); return this; }

        public Picture Adjust(double brightness, double contrast, double saturation)
        {
            float b = (float)(brightness / 100.0), c = (float)(1 + contrast / 100.0), s = (float)(1 + saturation / 100.0);
            float lr = 0.2126f, lg = 0.7152f, lb = 0.0722f;
            float sr = (1 - s) * lr, sg = (1 - s) * lg, sb = (1 - s) * lb;
            float t = (1 - c) / 2 + b;
            ColorMatrix m = new ColorMatrix(new float[][]
            {
                new float[] { c * (sr + s), c * sr, c * sr, 0, 0 },
                new float[] { c * sg, c * (sg + s), c * sg, 0, 0 },
                new float[] { c * sb, c * sb, c * (sb + s), 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { t, t, t, 0, 1 }
            });
            return Matrix(m);
        }

        public Picture Grayscale() { return Adjust(0, 0, -100); }

        public Picture Opacity(double opacity)
        {
            ColorMatrix m = new ColorMatrix();
            m.Matrix33 = (float)Math.Max(0, Math.Min(1, opacity));
            return Matrix(m);
        }

        Picture Matrix(ColorMatrix m)
        {
            Bitmap b = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetColorMatrix(m);
                g.DrawImage(bmp, new Rectangle(0, 0, b.Width, b.Height), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
            }
            return Replace(b);
        }

        public Picture Pad(int pixels, string color) { return Canvas(bmp.Width + pixels * 2, bmp.Height + pixels * 2, color); }

        public Picture Canvas(int width, int height, string color)
        {
            Bitmap b = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Smooth(b))
            {
                g.Clear(Paint(color));
                g.DrawImage(bmp, (width - bmp.Width) / 2, (height - bmp.Height) / 2, bmp.Width, bmp.Height);
            }
            return Replace(b);
        }

        public Picture Background(string color)
        {
            Bitmap b = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b)) { g.Clear(Paint(color)); g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height); }
            return Replace(b);
        }

        public Picture Transparent(string color, int tolerance)
        {
            Color k = Paint(color);
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                byte[] px = new byte[d.Stride * bmp.Height];
                System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
                for (int i = 0; i + 3 < px.Length; i += 4)
                {
                    int dist = Math.Max(Math.Abs(px[i] - k.B), Math.Max(Math.Abs(px[i + 1] - k.G), Math.Abs(px[i + 2] - k.R)));
                    if (dist <= tolerance) px[i + 3] = 0;
                    else if (dist <= tolerance + 24) px[i + 3] = (byte)(px[i + 3] * (dist - tolerance) / 24);
                }
                System.Runtime.InteropServices.Marshal.Copy(px, 0, d.Scan0, px.Length);
            }
            finally { bmp.UnlockBits(d); }
            return this;
        }

        public string Cutout(double x, double y, double wide, double high)
        {
            double share;
            return Workspace.Cutout.Best(bmp, x, y, wide, high, null, null, out share);
        }

        public Bitmap OnChecks()
        {
            Bitmap b = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                int side = Math.Max(8, Math.Max(bmp.Width, bmp.Height) / 60);
                using (Bitmap tile = new Bitmap(side * 2, side * 2))
                {
                    using (Graphics t = Graphics.FromImage(tile))
                    using (SolidBrush dark = new SolidBrush(Color.FromArgb(150, 152, 156)))
                    {
                        t.Clear(Color.FromArgb(188, 190, 194));
                        t.FillRectangle(dark, 0, 0, side, side);
                        t.FillRectangle(dark, side, side, side, side);
                    }
                    using (TextureBrush back = new TextureBrush(tile)) g.FillRectangle(back, 0, 0, b.Width, b.Height);
                }
                g.DrawImage(bmp, new Rectangle(0, 0, b.Width, b.Height));
            }
            return b;
        }

        public Picture RoundCorners(int radius)
        {
            Bitmap b = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format32bppArgb);
            b.SetResolution(96, 96);
            using (Graphics g = Smooth(b))
            using (GraphicsPath p = Rounded(new RectangleF(0, 0, bmp.Width, bmp.Height), radius))
            using (TextureBrush tb = new TextureBrush(bmp))
                g.FillPath(tb, p);
            return Replace(b);
        }

        static GraphicsPath Rounded(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public Picture Text(string text, int x, int y, double size, string color) { return Text(text, x, y, size, color, null, false); }

        public Picture Text(string text, int x, int y, double size, string color, string font, bool bold)
        {
            using (Graphics g = Smooth(bmp))
            using (Font f = new Font(string.IsNullOrEmpty(font) ? "Segoe UI" : font, (float)size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(Paint(color)))
                g.DrawString(text ?? "", f, b, x, y);
            return this;
        }

        public Size Measure(string text, double size, string font, bool bold)
        {
            using (Graphics g = Smooth(bmp))
            using (Font f = new Font(string.IsNullOrEmpty(font) ? "Segoe UI" : font, (float)size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            {
                SizeF s = g.MeasureString(text ?? "", f);
                return new Size((int)Math.Ceiling(s.Width), (int)Math.Ceiling(s.Height));
            }
        }

        public Picture Rect(int x, int y, int width, int height, string color, bool fill) { return Rect(x, y, width, height, color, fill, 2, 0); }

        public Picture Rect(int x, int y, int width, int height, string color, bool fill, double line, double radius)
        {
            using (Graphics g = Smooth(bmp))
            using (GraphicsPath p = Rounded(new RectangleF(x, y, width, height), (float)radius))
            {
                if (fill) using (SolidBrush b = new SolidBrush(Paint(color))) g.FillPath(b, p);
                else using (Pen pen = new Pen(Paint(color), (float)line)) g.DrawPath(pen, p);
            }
            return this;
        }

        public Picture Ellipse(int x, int y, int width, int height, string color, bool fill)
        {
            using (Graphics g = Smooth(bmp))
            {
                if (fill) using (SolidBrush b = new SolidBrush(Paint(color))) g.FillEllipse(b, x, y, width, height);
                else using (Pen pen = new Pen(Paint(color), 2)) g.DrawEllipse(pen, x, y, width, height);
            }
            return this;
        }

        public Picture Line(int x1, int y1, int x2, int y2, string color, double width)
        {
            using (Graphics g = Smooth(bmp))
            using (Pen pen = new Pen(Paint(color), (float)width)) { pen.StartCap = pen.EndCap = LineCap.Round; g.DrawLine(pen, x1, y1, x2, y2); }
            return this;
        }

        public Picture Paste(Picture other, int x, int y) { return Paste(other, x, y, 1); }

        public Picture Paste(Picture other, int x, int y, double opacity)
        {
            using (Graphics g = Smooth(bmp))
            {
                if (opacity >= 1) { g.DrawImage(other.Bitmap, x, y, other.Width, other.Height); return this; }
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ColorMatrix m = new ColorMatrix();
                    m.Matrix33 = (float)Math.Max(0, opacity);
                    ia.SetColorMatrix(m);
                    g.DrawImage(other.Bitmap, new Rectangle(x, y, other.Width, other.Height), 0, 0, other.Width, other.Height, GraphicsUnit.Pixel, ia);
                }
            }
            return this;
        }

        public Color Pixel(int x, int y) { return bmp.GetPixel(x, y); }

        public string Info()
        {
            string size = bmp.Width + "x" + bmp.Height + " pixels";
            long clear = 0, partial = 0;
            bool corners = true;
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[bmp.Width * 4];
                for (int y = 0; y < bmp.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length);
                    for (int i = 3; i < row.Length; i += 4)
                    {
                        if (row[i] == 0) clear++;
                        else if (row[i] < 255) partial++;
                    }
                    if (y == 0 || y == bmp.Height - 1) corners &= row[3] < 128 && row[row.Length - 1] < 128;
                }
            }
            finally { bmp.UnlockBits(d); }
            if (clear + partial == 0) return size + ", opaque";
            double total = (double)bmp.Width * bmp.Height;
            Func<long, string> pct = delegate(long n) { double v = n / total * 100; return v < 0.05 ? "under 0.1" : v.ToString(v < 10 ? "0.#" : "0", CultureInfo.InvariantCulture); };
            List<string> parts = new List<string>();
            if (clear > 0) parts.Add(pct(clear) + "% fully transparent");
            if (partial > 0) parts.Add(pct(partial) + "% partly transparent");
            if (corners) parts.Add("corners transparent");
            return size + ", " + string.Join(", ", parts);
        }

        public void Save(string path) { Save(path, 0); }

        public void Save(string path, int quality)
        {
            string full = Files.Full(path);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(full, Encode(Path.GetExtension(full), quality));
        }

        public byte[] Encode(string ext, int quality)
        {
            ext = (ext ?? ".png").ToLowerInvariant();
            using (MemoryStream ms = new MemoryStream())
            {
                switch (ext)
                {
                    case ".png": bmp.Save(ms, ImageFormat.Png); break;
                    case ".jpg": case ".jpeg": case ".jpe": case ".jfif":
                        using (Bitmap flat = Flat())
                        using (EncoderParameters ep = new EncoderParameters(1))
                        {
                            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)(quality < 1 ? 90 : Math.Min(100, quality)));
                            if (Meta != null) foreach (PropertyItem m in Meta) try { flat.SetPropertyItem(m); } catch (Exception) { }
                            flat.Save(ms, Codec("image/jpeg"), ep);
                        }
                        break;
                    case ".bmp": case ".dib": using (Bitmap flat = Flat()) flat.Save(ms, ImageFormat.Bmp); break;
                    case ".gif": bmp.Save(ms, ImageFormat.Gif); break;
                    case ".tif": case ".tiff": bmp.Save(ms, ImageFormat.Tiff); break;
                    case ".ico": return IconBytes(new[] { 16, 24, 32, 48, 64, 128, 256 });
                    default:
                        bmp.Save(ms, ImageFormat.Png);
                        return WinRt.EncodeFromPng(ms.ToArray(), ext, quality);
                }
                return ms.ToArray();
            }
        }

        Bitmap Flat()
        {
            Bitmap b = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb);
            b.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height); }
            return b;
        }

        static ImageCodecInfo Codec(string mime)
        {
            foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders()) if (c.MimeType == mime) return c;
            throw new NotSupportedException(mime);
        }

        public byte[] IconBytes(int[] sizes)
        {
            List<byte[]> pngs = new List<byte[]>();
            List<int> used = new List<int>();
            foreach (int s in sizes)
            {
                if (s < 1 || s > 256 || used.Contains(s)) continue;
                used.Add(s);
                using (Picture p = Clone())
                {
                    p.Fit(s, s).Canvas(s, s, "transparent");
                    using (MemoryStream ms = new MemoryStream()) { p.bmp.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }
                }
            }
            using (MemoryStream o = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(o))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)pngs.Count);
                int offset = 6 + 16 * pngs.Count;
                for (int i = 0; i < pngs.Count; i++)
                {
                    int s = used[i];
                    w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32); w.Write(pngs[i].Length); w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (byte[] p in pngs) w.Write(p);
                w.Flush();
                return o.ToArray();
            }
        }

        public void SaveIcon(string path, params int[] sizes)
        {
            File.WriteAllBytes(Files.Full(path), IconBytes(sizes == null || sizes.Length == 0 ? new[] { 16, 24, 32, 48, 64, 128, 256 } : sizes));
        }

        public static string[] Readable()
        {
            List<string> l = new List<string>(Native);
            foreach (string e in WinRt.Decoders()) if (!l.Contains(e)) l.Add(e);
            return l.ToArray();
        }

        public static string[] Writable()
        {
            List<string> l = new List<string> { ".png", ".jpg", ".webp", ".bmp", ".gif", ".tif", ".ico" };
            foreach (string e in WinRt.Encoders()) if (!l.Contains(e) && e != ".jpeg" && e != ".tiff") l.Add(e);
            return l.ToArray();
        }
    }

    public static class Ocr
    {
        public static string Read(string imagePath) { return Read(imagePath, null); }

        public static string Read(string imagePath, string language) { return Text(Lines(imagePath, language)); }

        internal static List<List<OcrLine>> Rows(List<OcrLine> lines)
        {
            List<OcrLine> order = new List<OcrLine>(lines);
            order.Sort(delegate(OcrLine a, OcrLine b) { return (a.Y + a.Height / 2).CompareTo(b.Y + b.Height / 2); });
            List<List<OcrLine>> rows = new List<List<OcrLine>>();
            foreach (OcrLine l in order)
            {
                List<OcrLine> row = rows.Count > 0 ? rows[rows.Count - 1] : null;
                if (row != null)
                {
                    double top = double.MaxValue, bottom = 0;
                    foreach (OcrLine r in row) { top = Math.Min(top, r.Y); bottom = Math.Max(bottom, r.Y + r.Height); }
                    double center = l.Y + l.Height / 2, h = Math.Min(bottom - top, l.Height);
                    bool overlaps = false;
                    foreach (OcrLine r in row) if (l.X < r.X + r.Width && r.X < l.X + l.Width) overlaps = true;
                    if (!overlaps && Math.Abs(center - (top + bottom) / 2) < h * 0.5) { row.Add(l); continue; }
                }
                rows.Add(new List<OcrLine> { l });
            }
            return rows;
        }

        public static string Text(List<OcrLine> lines)
        {
            if (lines == null || lines.Count == 0) return "";
            double right = 0;
            foreach (OcrLine l in lines) right = Math.Max(right, l.X + l.Width);
            List<List<OcrLine>> rows = Rows(lines);
            int multi = 0, columns = 0;
            foreach (List<OcrLine> row in rows)
            {
                if (row.Count < 2) continue;
                multi++;
                bool wide = true;
                foreach (OcrLine r in row) if (r.Width < right * 0.3) wide = false;
                if (wide) columns++;
            }
            StringBuilder sb = new StringBuilder();
            if (multi > 0 && columns * 3 >= multi)
            {
                foreach (OcrLine l in lines) sb.Append(l.Text).Append('\n');
                return sb.ToString();
            }
            double lastBottom = -1, lastHeight = 0;
            foreach (List<OcrLine> row in rows)
            {
                row.Sort(delegate(OcrLine a, OcrLine b) { return a.X.CompareTo(b.X); });
                double top = double.MaxValue, bottom = 0;
                foreach (OcrLine r in row) { top = Math.Min(top, r.Y); bottom = Math.Max(bottom, r.Y + r.Height); }
                if (lastBottom >= 0 && top - lastBottom > Math.Max(lastHeight, bottom - top) * 1.2) sb.Append('\n');
                for (int i = 0; i < row.Count; i++)
                {
                    if (i > 0) sb.Append(row[i].X - (row[i - 1].X + row[i - 1].Width) > row[i].Height * 1.5 ? "    " : " ");
                    sb.Append(row[i].Text);
                }
                sb.Append('\n');
                lastBottom = bottom;
                lastHeight = bottom - top;
            }
            return sb.ToString();
        }

        public static List<OcrLine> Lines(string imagePath, string language)
        {
            string used;
            return WinRt.Ocr(File.ReadAllBytes(Files.Full(imagePath)), language, out used);
        }

        public static List<OcrLine> Lines(Picture picture, string language)
        {
            string used;
            return WinRt.Ocr(picture.Encode(".png", 100), language, out used);
        }

        public static string[] Languages() { return WinRt.OcrLanguages(); }
    }
}
