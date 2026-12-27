using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace MinGent
{
    static class SheetShots
    {
        public static List<ImageData> For(ToolContext ctx, byte[] xlsx, HashSet<string> only, int most, out string said)
        {
            said = "";
            if (!ctx.Cfg.Vision) return null;
            if (ctx.Ui != null) ctx.Ui.Phase("Looking at the sheets");
            try
            {
                List<ImageData> l = new List<ImageData>();
                List<string> names = new List<string>(), left = new List<string>();
                using (SheetLook k = new SheetLook(new SheetBook(new OfficePackage(xlsx))))
                    foreach (SheetPage p in k.Pages)
                    {
                        if (p.Hidden || only != null && !only.Contains(p.Name)) continue;
                        if (l.Count >= most) { left.Add(p.Name); continue; }
                        int cols, rows, c, r;
                        SheetPaint.Reach(p, out cols, out rows);
                        using (Bitmap b = SheetPaint.Picture(k, p, 0, 1, cols - 1, rows, 1200, 900, 1, true, out c, out r)) l.Add(ImageTools.Encode(b, 1200));
                        names.Add(p.Name + (c < cols - 1 || r < rows ? " (A1:" + BookEdit.Name(c, r) + " of " + BookEdit.Name(cols - 1, rows) + ")" : ""));
                    }
                if (l.Count == 0) return null;
                said = "\nShown to you: " + (names.Count == 1 ? "sheet " : "sheets ") + string.Join(", ", names.ToArray()) + ", drawn the way they look" + (left.Count > 0 ? ". Not shown: " + string.Join(", ", left.ToArray()) : "") + ". Look for cut-off text, #### and charts lying over cells.";
                return l;
            }
            catch (Exception) { return null; }
            finally { if (ctx.Ui != null) ctx.Ui.Phase(""); }
        }

        public static Bitmap Preview(SheetLook k)
        {
            SheetPage p = k.Pages.Find(delegate(SheetPage x) { return !x.Hidden; }) ?? k.Pages[0];
            int cols, rows;
            SheetPaint.Reach(p, out cols, out rows);
            int high = (int)Math.Max(560, Math.Min(1500, p.Y[Math.Min(p.Rows, rows + 1)] + 24));
            Bitmap b = new Bitmap(900, high, PixelFormat.Format24bppRgb);
            int fc = p.FixCols, fr = p.FixRows;
            p.FixCols = p.FixRows = 0;
            try { using (SheetPaint q = new SheetPaint(k, p, 1) { Hint = System.Drawing.Text.TextRenderingHint.AntiAlias }) using (Graphics g = Graphics.FromImage(b)) q.Draw(g, new Rectangle(0, 0, b.Width, b.Height), 0, 0, true, null); }
            finally { p.FixCols = fc; p.FixRows = fr; }
            return b;
        }

        public static void Draw(string file, string dir, Action<string> done)
        {
            Thread t = new Thread(delegate()
            {
                string made = null;
                try
                {
                    if (new FileInfo(file).Length < 40 * 1024 * 1024)
                        using (SheetLook k = SheetViewer.Read(file))
                        using (Bitmap b = Preview(k))
                        using (MemoryStream m = new MemoryStream()) { b.Save(m, ImageFormat.Png); made = OutFiles.KeepBytes(m.ToArray(), dir); }
                }
                catch (Exception) { }
                done(made);
            }, 16 * 1024 * 1024);
            t.IsBackground = true;
            t.Start();
        }
    }
}
