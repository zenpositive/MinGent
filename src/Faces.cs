using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using MinGent.Workspace;

namespace MinGent
{
    static class Faces
    {
        public static List<double[]> In(Bitmap b)
        {
            try
            {
                double k = Math.Min(1, 960.0 / Math.Max(b.Width, b.Height));
                using (Bitmap s = new Bitmap(Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k)), PixelFormat.Format24bppRgb))
                using (MemoryStream ms = new MemoryStream())
                {
                    using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; g.DrawImage(b, new Rectangle(0, 0, s.Width, s.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }
                    s.Save(ms, ImageFormat.Bmp);
                    List<double[]> l = WinRt.Faces(ms.ToArray());
                    l.Sort(delegate(double[] x, double[] y) { return (y[2] * y[3]).CompareTo(x[2] * x[3]); });
                    return l;
                }
            }
            catch (Exception) { return new List<double[]>(); }
        }

        public static double[] Middle(Bitmap b)
        {
            List<double[]> l = In(b);
            if (l.Count == 0) return null;
            double x0 = 1, y0 = 1, x1 = 0, y1 = 0;
            foreach (double[] f in l)
                if (f[2] * f[3] > l[0][2] * l[0][3] * 0.35) { x0 = Math.Min(x0, f[0]); y0 = Math.Min(y0, f[1]); x1 = Math.Max(x1, f[0] + f[2]); y1 = Math.Max(y1, f[1] + f[3]); }
            return new[] { (x0 + x1) / 2, (y0 + y1) / 2 };
        }
    }
}
