using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;

namespace MinGent
{
    sealed class Inset
    {
        public string Path;
        public int K, Scene, W, H;
        public double At, From, Length, Speed = 1, Volume = 1, Shows, Goes;
        public bool Mute;
        public long Offset;
        public MediaInfo Info;
    }

    sealed class InsetFeed : IDisposable
    {
        sealed class Shown
        {
            public VideoSource Source;
            public double At = -1;
            public Bitmap To;
            public byte[] Own;
        }

        readonly List<Inset> insets;
        readonly ReelPage page;
        readonly Dictionary<Inset, Shown> open = new Dictionary<Inset, Shown>();
        readonly Scaler scaler = new Scaler();

        public InsetFeed(List<Inset> insets, ReelPage page) { this.insets = insets; this.page = page; }

        public string At(double t)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Inset n in insets)
            {
                Shown s;
                bool has = open.TryGetValue(n, out s);
                if (t < n.Shows - 1e-6 || t >= n.Goes - 1e-6) { if (has && t >= n.Goes) { Close(s); open.Remove(n); } continue; }
                double at = n.From + Math.Max(0, Math.Min(t - n.At, n.Length - 0.02)) * n.Speed;
                if (has && Math.Abs(at - s.At) < 1e-4) continue;
                if (!has) open[n] = s = new Shown();
                if (s.Source == null || at < s.At - 1e-3 || at > s.At + 4) { if (s.Source != null) s.Source.Dispose(); s.Source = new VideoSource(n.Path, Math.Max(0, at), n.Info, Math.Max(n.W, n.H)); }
                Bitmap f = s.Source.At(at);
                s.At = at;
                if (f == null) continue;
                IntPtr to = page.Memory;
                if (to != IntPtr.Zero)
                {
                    if (s.To == null) s.To = new Bitmap(n.W, n.H, n.W * 4, PixelFormat.Format32bppRgb, new IntPtr(to.ToInt64() + n.Offset));
                    Put(f, s.To, s.Source.Rotation);
                }
                else
                {
                    using (Bitmap b = new Bitmap(n.W, n.H, PixelFormat.Format32bppRgb))
                    {
                        Put(f, b, s.Source.Rotation);
                        BitmapData d = b.LockBits(new Rectangle(0, 0, n.W, n.H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                        try { s.Own = s.Own ?? new byte[n.W * n.H * 4]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, s.Own, 0, s.Own.Length); }
                        finally { b.UnlockBits(d); }
                    }
                    page.Get("Film.put(" + n.Offset.ToString(CultureInfo.InvariantCulture) + ",\"" + Convert.ToBase64String(s.Own) + "\")");
                }
                sb.Append(sb.Length == 0 ? "[" : ",").Append("{\"k\":").Append(n.K).Append(",\"offset\":").Append(n.Offset.ToString(CultureInfo.InvariantCulture)).Append('}');
            }
            return sb.Length == 0 ? "" : sb.Append(']').ToString();
        }

        void Put(Bitmap f, Bitmap to, int rotation)
        {
            if (rotation == 0 && f.Width == to.Width && f.Height == to.Height)
            {
                Rectangle all = new Rectangle(0, 0, f.Width, f.Height);
                BitmapData a = f.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb), b = to.LockBits(all, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                try
                {
                    IntPtr row = new IntPtr(f.Width * 4);
                    for (int y = 0; y < f.Height; y++) Mf.Copy(new IntPtr(b.Scan0.ToInt64() + (long)y * b.Stride), new IntPtr(a.Scan0.ToInt64() + (long)y * a.Stride), row);
                }
                finally { f.UnlockBits(a); to.UnlockBits(b); }
                return;
            }
            bool turn = rotation == 90 || rotation == 270;
            scaler.Put(f, rotation, new RectangleF(0, 0, turn ? f.Height : f.Width, turn ? f.Width : f.Height), to, new RectangleF(0, 0, to.Width, to.Height), new Rectangle(0, 0, to.Width, to.Height), 1);
        }

        static void Close(Shown s)
        {
            if (s.Source != null) s.Source.Dispose();
            if (s.To != null) s.To.Dispose();
        }

        public void Dispose()
        {
            foreach (Shown s in open.Values) Close(s);
            open.Clear();
        }
    }
}
