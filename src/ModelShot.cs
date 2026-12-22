using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MinGent.Workspace
{
    static class ModelShot
    {
        public const double Top = 1.35;

        public static Color Tone(Color accent)
        {
            float hue = accent.GetHue();
            if (accent.GetSaturation() > 0.15f && (hue > 335 || hue < 62)) accent = Theme.Brand(false);
            double k = 0;
            Color c = accent;
            while (Light(c) < 0.52 && k < 0.9) { k += 0.04; c = Theme.Blend(accent, Color.White, k); }
            return c;
        }

        static double Light(Color c) { return Math.Pow((0.2126 * Math.Pow(c.R / 255.0, 2.2) + 0.7152 * Math.Pow(c.G / 255.0, 2.2) + 0.0722 * Math.Pow(c.B / 255.0, 2.2)), 1 / 2.2); }

        public static bool Tints(string png) { return (Path.GetFileNameWithoutExtension(png ?? "") ?? "").EndsWith("-tint", StringComparison.Ordinal); }

        public static void Tint(Bitmap b, Color accent)
        {
            Color c = Tone(accent);
            int[] map = new int[256];
            for (int i = 0; i < 256; i++)
            {
                double k = i / 255.0 * Top, up = Math.Max(0, k - 1) * 255;
                k = Math.Min(1, k);
                map[i] = (Part(c.R * k + up) << 16) | (Part(c.G * k + up) << 8) | Part(c.B * k + up);
            }
            BitmapData bd = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int[] row = new int[b.Width];
            for (int y = 0; y < b.Height; y++)
            {
                IntPtr at = new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride);
                Marshal.Copy(at, row, 0, row.Length);
                for (int x = 0; x < row.Length; x++) row[x] = (row[x] & unchecked((int)0xFF000000)) | map[(row[x] >> 8) & 255];
                Marshal.Copy(row, 0, at, row.Length);
            }
            b.UnlockBits(bd);
        }

        internal static int Part(double v) { return Math.Max(0, Math.Min(255, (int)Math.Round(v))); }

        static readonly string[] Loads = { ".stl", ".3mf" };

        public static bool CanDraw(string path) { return Array.IndexOf(Loads, (Path.GetExtension(path ?? "") ?? "").ToLowerInvariant()) >= 0; }

        public static string Save(string model, string stem, int w, int h)
        {
            Mesh m = Read(model);
            if (m == null || m.Triangles.Count == 0) return null;
            bool painted = m.Colors.Exists(delegate(int c) { return c != 0; });
            string png = stem + (painted ? "" : "-tint") + ".png";
            using (Bitmap b = new ModelScene(m).Still(w, h))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(png));
                string tmp = png + ".tmp";
                b.Save(tmp, ImageFormat.Png);
                if (File.Exists(png)) File.Delete(png);
                File.Move(tmp, png);
            }
            return png;
        }

        public static Mesh Read(string path)
        {
            FileInfo fi = new FileInfo(path);
            if (!fi.Exists || fi.Length == 0 || fi.Length > 300L * 1024 * 1024) return null;
            return Mesh.Load(path);
        }
    }

    struct ModelView
    {
        public double Yaw, Pitch, Zoom, X, Y;

        public static ModelView Start { get { return new ModelView { Yaw = -61.7, Pitch = 26.8, Zoom = 1 }; } }
    }

    sealed class ModelScene
    {
        readonly int nt, nv;
        readonly float[] px, py, pz, normals;
        readonly int[] tri, paint;
        public readonly bool Painted;
        public readonly Box3 Box;
        readonly Vec3 center;
        readonly double radius, unit;

        public ModelScene(Mesh m)
        {
            nt = m.Triangles.Count;
            nv = m.Vertices.Count;
            Box = m.Bounds;
            Vec3 size = Box.Size;
            unit = Math.Max(1e-6, Math.Max(size.X, Math.Max(size.Y, size.Z)));
            center = (Box.Min + Box.Max) * 0.5;
            px = new float[nv]; py = new float[nv]; pz = new float[nv];
            double far = 0;
            for (int i = 0; i < nv; i++)
            {
                Vec3 v = m.Vertices[i] - center;
                px[i] = (float)v.X; py[i] = (float)v.Y; pz[i] = (float)v.Z;
                far = Math.Max(far, v.Length);
            }
            radius = Math.Max(1e-6, far);
            Painted = m.Colors.Exists(delegate(int c) { return c != 0; });
            tri = new int[nt * 3];
            paint = new int[nt];
            Vec3[] fn = new Vec3[nt];
            double[] fa = new double[nt];
            int[] start = new int[nv + 1];
            for (int i = 0; i < nt; i++)
            {
                int[] t = m.Triangles[i];
                for (int k = 0; k < 3; k++) { tri[i * 3 + k] = t[k]; start[t[k] + 1]++; }
                Vec3 c = (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]);
                fa[i] = c.Length;
                fn[i] = fa[i] > 0 ? c * (1 / fa[i]) : new Vec3(0, 0, 0);
                paint[i] = i < m.Colors.Count && m.Colors[i] != 0 ? m.Colors[i] & 0xFFFFFF : Painted ? 0xC9CED6 : 0xFFFFFF;
            }
            for (int i = 0; i < nv; i++) start[i + 1] += start[i];
            int[] around = new int[start[nv]], fill = new int[nv];
            for (int i = 0; i < nt; i++) for (int k = 0; k < 3; k++) { int v = tri[i * 3 + k]; around[start[v] + fill[v]++] = i; }
            normals = new float[nt * 9];
            double crease = Math.Cos(32 * Math.PI / 180);
            Parallel.For(0, nt, delegate(int i)
            {
                for (int k = 0; k < 3; k++)
                {
                    int v = tri[i * 3 + k];
                    Vec3 n = new Vec3(0, 0, 0);
                    for (int e = start[v]; e < start[v + 1]; e++)
                    {
                        int o = around[e];
                        if (fn[o].Dot(fn[i]) >= crease) n = n + fn[o] * fa[o];
                    }
                    n = n.Length > 0 ? n.Normalized : fn[i];
                    normals[i * 9 + k * 3] = (float)n.X;
                    normals[i * 9 + k * 3 + 1] = (float)n.Y;
                    normals[i * 9 + k * 3 + 2] = (float)n.Z;
                }
            });
        }

        public int Triangles { get { return nt; } }

        sealed class Lens
        {
            public Vec3 R, U, F;
            public double S, Ox, Oy;

            public Lens(double yaw, double pitch)
            {
                double y = yaw * Math.PI / 180, p = pitch * Math.PI / 180;
                F = new Vec3(-Math.Cos(p) * Math.Cos(y), -Math.Cos(p) * Math.Sin(y), -Math.Sin(p));
                R = new Vec3(-Math.Sin(y), Math.Cos(y), 0);
                U = R.Cross(F).Normalized;
            }
        }

        public double FitScale(int w, int h) { return Math.Min(w, h) * 0.46 / radius; }

        public Bitmap Still(int pw, int ph)
        {
            const int ss = 2;
            ModelView v = ModelView.Start;
            Lens l = new Lens(v.Yaw, v.Pitch);
            double r0 = double.MaxValue, r1 = -double.MaxValue, u0 = double.MaxValue, u1 = -double.MaxValue;
            for (int i = 0; i < nv; i++)
            {
                double r = px[i] * l.R.X + py[i] * l.R.Y + pz[i] * l.R.Z, u = px[i] * l.U.X + py[i] * l.U.Y + pz[i] * l.U.Z;
                r0 = Math.Min(r0, r); r1 = Math.Max(r1, r); u0 = Math.Min(u0, u); u1 = Math.Max(u1, u);
            }
            int W = pw * ss, H = ph * ss;
            l.S = Math.Min(W * 0.76 / Math.Max(1e-6, r1 - r0), H * 0.82 / Math.Max(1e-6, u1 - u0));
            l.Ox = W * 0.48 - (r0 + r1) / 2 * l.S;
            l.Oy = H * 0.49 + (u0 + u1) / 2 * l.S;
            return Render(l, pw, ph, ss, true, Color.Empty, Color.Empty);
        }

        public Bitmap Live(ModelView v, int pw, int ph, bool fine, Color tone, Color back)
        {
            int ss = fine && (long)pw * ph < 3000000 ? 2 : 1;
            Lens l = new Lens(v.Yaw, v.Pitch);
            l.S = FitScale(pw, ph) * v.Zoom * ss;
            l.Ox = (pw / 2.0 + v.X) * ss;
            l.Oy = (ph / 2.0 + v.Y) * ss;
            return Render(l, pw, ph, ss, fine, tone, back);
        }

        Bitmap Render(Lens l, int pw, int ph, int ss, bool fine, Color tone, Color back)
        {
            int W = pw * ss, H = ph * ss;
            float[] X = new float[nv], Y = new float[nv], D = new float[nv];
            float rx = (float)(l.R.X * l.S), ry = (float)(l.R.Y * l.S), rz = (float)(l.R.Z * l.S), ux = (float)(l.U.X * l.S), uy = (float)(l.U.Y * l.S), uz = (float)(l.U.Z * l.S);
            float fx = (float)l.F.X, fy = (float)l.F.Y, fz = (float)l.F.Z, ox = (float)l.Ox, oy = (float)l.Oy;
            Split(nv, delegate(int a, int b)
            {
                for (int i = a; i < b; i++)
                {
                    float x = px[i], y = py[i], z = pz[i];
                    X[i] = ox + x * rx + y * ry + z * rz;
                    Y[i] = oy - (x * ux + y * uy + z * uz);
                    D[i] = x * fx + y * fy + z * fz;
                }
            });
            float[] light = new float[nt * 3];
            Vec3 key = (-l.F * 0.55 + l.U * 0.75 - l.R * 0.55).Normalized, rim = (-l.F * 0.25 + l.R * 0.9 + l.U * 0.15).Normalized, half = (key - l.F).Normalized;
            float kx = (float)key.X, ky = (float)key.Y, kz = (float)key.Z, mx = (float)rim.X, my = (float)rim.Y, mz = (float)rim.Z, hx = (float)half.X, hy = (float)half.Y, hz = (float)half.Z;
            Split(nt, delegate(int a, int b)
            {
                for (int i = a; i < b; i++)
                {
                    int t0 = tri[i * 3], t1 = tri[i * 3 + 1], t2 = tri[i * 3 + 2];
                    bool away = (X[t1] - X[t0]) * (Y[t2] - Y[t0]) - (X[t2] - X[t0]) * (Y[t1] - Y[t0]) > 0;
                    for (int k = 0; k < 3; k++)
                    {
                        int at = i * 9 + k * 3;
                        float x = normals[at], y = normals[at + 1], z = normals[at + 2];
                        if (away) { x = -x; y = -y; z = -z; }
                        float kd = x * kx + y * ky + z * kz, rd = x * mx + y * my + z * mz, sp = x * hx + y * hy + z * hz, front = -(x * fx + y * fy + z * fz);
                        float s = 0.36f + 0.07f * z;
                        if (front > 0) s += 0.24f * front;
                        if (kd > 0) s += 0.42f * kd;
                        if (rd > 0) s += 0.12f * rd;
                        if (sp > 0.8f) { float q = sp * sp; q *= q; float q8 = q * q; s += 0.16f * q8 * q8 * q8 * q; }
                        light[i * 3 + k] = away ? s * 0.6f : s;
                    }
                }
            });
            float[] depth = new float[W * H], lit = new float[W * H];
            int[] col = Painted ? new int[W * H] : null;
            int bands = Math.Max(1, Math.Min(32, Environment.ProcessorCount * 2));
            Parallel.For(0, bands, delegate(int band)
            {
                int y0 = (int)((long)H * band / bands), y1 = (int)((long)H * (band + 1) / bands);
                for (int i = y0 * W; i < y1 * W; i++) depth[i] = float.PositiveInfinity;
                for (int i = 0; i < nt; i++)
                {
                    int a = tri[i * 3], b = tri[i * 3 + 1], c = tri[i * 3 + 2];
                    float ya = Y[a], yb = Y[b], yc = Y[c];
                    float lo = ya < yb ? (ya < yc ? ya : yc) : (yb < yc ? yb : yc), hi = ya > yb ? (ya > yc ? ya : yc) : (yb > yc ? yb : yc);
                    if (hi < y0 || lo > y1) continue;
                    Fill(W, y0, y1, depth, lit, col, X[a], ya, D[a], light[i * 3], X[b], yb, D[b], light[i * 3 + 1], X[c], yc, D[c], light[i * 3 + 2], paint[i]);
                }
            });
            if (fine) Hollows(W, H, depth, lit, l.S);
            float[] shadow = l.F.Z < -0.02 ? Shadow(l, W, H, ss) : null;
            return Compose(W, H, pw, ph, ss, depth, lit, col, shadow, tone, back);
        }

        static void Split(int count, Action<int, int> work)
        {
            int parts = count < 20000 ? 1 : Environment.ProcessorCount * 2;
            if (parts == 1) { work(0, count); return; }
            Parallel.For(0, parts, delegate(int k) { work((int)((long)count * k / parts), (int)((long)count * (k + 1) / parts)); });
        }

        static void Fill(int W, int top, int bottom, float[] zb, float[] lit, int[] col, float x0, float y0, float z0, float l0, float x1, float y1, float z1, float l1, float x2, float y2, float z2, float l2, int color)
        {
            double area = (double)(x1 - x0) * (y2 - y0) - (double)(x2 - x0) * (y1 - y0);
            if (area < 1e-9 && area > -1e-9) return;
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2)) - 0.5f)), maxX = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2)) - 0.5f));
            int minY = Math.Max(top, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2)) - 0.5f)), maxY = Math.Min(bottom - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2)) - 0.5f));
            if (minX > maxX || minY > maxY) return;
            double inv = 1 / area;
            double ax = (y1 - y2) * inv, ay = (x2 - x1) * inv, bx = (y2 - y0) * inv, by = (x0 - x2) * inv;
            double sx = minX + 0.5, sy = minY + 0.5;
            double ra = ((x1 - sx) * (y2 - sy) - (x2 - sx) * (y1 - sy)) * inv, rb = ((x2 - sx) * (y0 - sy) - (x0 - sx) * (y2 - sy)) * inv;
            const double edge = -1e-6;
            for (int y = minY; y <= maxY; y++, ra += ay, rb += by)
            {
                double a = ra, b = rb;
                int i = y * W + minX;
                bool inside = false;
                for (int x = minX; x <= maxX; x++, i++, a += ax, b += bx)
                {
                    double c = 1 - a - b;
                    if (a < edge || b < edge || c < edge) { if (inside) break; continue; }
                    inside = true;
                    float d = (float)(a * z0 + b * z1 + c * z2);
                    if (d >= zb[i]) continue;
                    zb[i] = d;
                    lit[i] = (float)(a * l0 + b * l1 + c * l2);
                    if (col != null) col[i] = color;
                }
            }
        }

        void Hollows(int W, int H, float[] z, float[] lit, double scale)
        {
            const int Dirs = 8;
            double[] rad = { W * 0.006, W * 0.016, W * 0.034 };
            int n = Dirs * rad.Length;
            int[] ox = new int[n], oy = new int[n];
            for (int r = 0; r < rad.Length; r++)
                for (int d = 0; d < Dirs; d++)
                {
                    double a = Math.PI * (d + r * 0.33) / Dirs;
                    ox[r * Dirs + d] = (int)Math.Round(rad[r] * Math.Cos(a));
                    oy[r * Dirs + d] = (int)Math.Round(rad[r] * Math.Sin(a));
                }
            float[] dim = new float[z.Length];
            float reach = (float)Math.Min(unit * 0.22, W * 0.16 / scale);
            Parallel.For(0, H, delegate(int y)
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    float d0 = z[i];
                    if (float.IsPositiveInfinity(d0)) continue;
                    float occ = 0;
                    for (int k = 0; k < n; k++)
                    {
                        int xa = x + ox[k], ya = y + oy[k], xb = x - ox[k], yb = y - oy[k];
                        if (xa < 0 || ya < 0 || xb < 0 || yb < 0 || xa >= W || ya >= H || xb >= W || yb >= H) continue;
                        float da = z[ya * W + xa], db = z[yb * W + xb];
                        if (float.IsPositiveInfinity(da) || float.IsPositiveInfinity(db)) continue;
                        float cave = d0 - (da + db) / 2;
                        if (cave <= 0 || cave > reach) continue;
                        float c = cave / (reach * 0.12f);
                        occ += (c > 1 ? 1 : c) * (1 - cave / reach);
                    }
                    dim[i] = Math.Min(0.42f, occ / n * 0.95f);
                }
            });
            for (int i = 0; i < z.Length; i++) lit[i] *= 1 - dim[i];
        }

        float[] Shadow(Lens l, int W, int H, int ss)
        {
            int q = 2 * ss;
            int w = W / q, h = H / q;
            if (w < 4 || h < 4) return null;
            float[] s = new float[w * h];
            Vec3 light = new Vec3(0.30, 0.28, -1).Normalized;
            double floor = Box.Min.Z - center.Z;
            float[] X = new float[nv], Y = new float[nv];
            Split(nv, delegate(int a, int b)
            {
                for (int i = a; i < b; i++)
                {
                    double k = (pz[i] - floor) / -light.Z, x = px[i] + light.X * k, y = py[i] + light.Y * k;
                    X[i] = (float)((l.Ox + (x * l.R.X + y * l.R.Y + floor * l.R.Z) * l.S) / q);
                    Y[i] = (float)((l.Oy - (x * l.U.X + y * l.U.Y + floor * l.U.Z) * l.S) / q);
                }
            });
            float[] none = new float[w * h];
            for (int i = 0; i < none.Length; i++) none[i] = float.PositiveInfinity;
            for (int i = 0; i < nt; i++)
            {
                int a = tri[i * 3], b = tri[i * 3 + 1], c = tri[i * 3 + 2];
                Fill(w, 0, h, none, s, null, X[a], Y[a], 0, 1, X[b], Y[b], 0, 1, X[c], Y[c], 0, 1, 0);
            }
            int r = Math.Max(2, Math.Min(w, h) / 45);
            float[] tight = Blur(Blur(s, w, h, Math.Max(1, r / 3)), w, h, Math.Max(1, r / 3)), soft = Blur(Blur(Blur(s, w, h, r), w, h, r), w, h, r);
            for (int i = 0; i < s.Length; i++) s[i] = 0.13f * tight[i] + 0.21f * soft[i];
            float[] full = new float[W * H];
            Parallel.For(0, H, delegate(int y)
            {
                double v = Math.Max(0, Math.Min(h - 1.001, (y + 0.5) / q - 0.5));
                int y0 = (int)v, y1 = Math.Min(h - 1, y0 + 1);
                float fy = (float)(v - y0);
                for (int x = 0; x < W; x++)
                {
                    double u = Math.Max(0, Math.Min(w - 1.001, (x + 0.5) / q - 0.5));
                    int x0 = (int)u, x1 = Math.Min(w - 1, x0 + 1);
                    float fx = (float)(u - x0);
                    full[y * W + x] = (s[y0 * w + x0] * (1 - fx) + s[y0 * w + x1] * fx) * (1 - fy) + (s[y1 * w + x0] * (1 - fx) + s[y1 * w + x1] * fx) * fy;
                }
            });
            return full;
        }

        static float[] Blur(float[] s, int w, int h, int r)
        {
            float[] t = new float[s.Length], o = new float[s.Length];
            float inv = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                float sum = 0;
                for (int x = -r; x <= r; x++) sum += x >= 0 && x < w ? s[y * w + x] : 0;
                for (int x = 0; x < w; x++)
                {
                    t[y * w + x] = sum * inv;
                    int add = x + r + 1, cut = x - r;
                    if (add < w) sum += s[y * w + add];
                    if (cut >= 0) sum -= s[y * w + cut];
                }
            }
            for (int x = 0; x < w; x++)
            {
                float sum = 0;
                for (int y = -r; y <= r; y++) sum += y >= 0 && y < h ? t[y * w + x] : 0;
                for (int y = 0; y < h; y++)
                {
                    o[y * w + x] = sum * inv;
                    int add = y + r + 1, cut = y - r;
                    if (add < h) sum += t[add * w + x];
                    if (cut >= 0) sum -= t[cut * w + x];
                }
            }
            return o;
        }

        static Bitmap Compose(int W, int H, int pw, int ph, int ss, float[] z, float[] lit, int[] col, float[] shadow, Color tone, Color back)
        {
            bool solid = back != Color.Empty;
            const int Steps = 1024;
            int[] map = null;
            if (col == null && tone != Color.Empty)
            {
                map = new int[Steps + 1];
                for (int i = 0; i <= Steps; i++)
                {
                    double k = i / (double)Steps * ModelShot.Top, up = Math.Max(0, k - 1) * 255;
                    k = Math.Min(1, k);
                    map[i] = (ModelShot.Part(tone.R * k + up) << 16) | (ModelShot.Part(tone.G * k + up) << 8) | ModelShot.Part(tone.B * k + up);
                }
            }
            Bitmap bmp = new Bitmap(pw, ph, solid ? PixelFormat.Format32bppRgb : PixelFormat.Format32bppArgb);
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, pw, ph), ImageLockMode.WriteOnly, bmp.PixelFormat);
            IntPtr scan = bd.Scan0;
            int stride = bd.Stride;
            float n = ss * ss, br = back.R, bg = back.G, bb = back.B;
            Parallel.For(0, ph, delegate(int y)
            {
                int[] row = new int[pw];
                for (int x = 0; x < pw; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int dy = 0; dy < ss; dy++)
                        for (int dx = 0; dx < ss; dx++)
                        {
                            int i = (y * ss + dy) * W + x * ss + dx;
                            if (float.IsPositiveInfinity(z[i]))
                            {
                                float sh = shadow == null ? 0 : shadow[i];
                                a += sh;
                                if (solid) { r += br * (1 - sh); g += bg * (1 - sh); b += bb * (1 - sh); }
                                continue;
                            }
                            a += 1;
                            float k = lit[i];
                            if (map != null)
                            {
                                int m = (int)(k / (float)ModelShot.Top * Steps);
                                int c = map[m < 0 ? 0 : m > Steps ? Steps : m];
                                r += (c >> 16) & 255; g += (c >> 8) & 255; b += c & 255;
                            }
                            else if (col == null)
                            {
                                float v = k / (float)ModelShot.Top;
                                v = (v > 1 ? 1 : v) * 255;
                                r += v; g += v; b += v;
                            }
                            else
                            {
                                int c = col[i];
                                float up = k > 1 ? (k - 1) * 255 : 0;
                                if (k > 1) k = 1;
                                r += Math.Min(255, ((c >> 16) & 255) * k + up); g += Math.Min(255, ((c >> 8) & 255) * k + up); b += Math.Min(255, (c & 255) * k + up);
                            }
                        }
                    if (solid) { row[x] = unchecked((int)0xFF000000) | (ModelShot.Part(r / n) << 16) | (ModelShot.Part(g / n) << 8) | ModelShot.Part(b / n); continue; }
                    if (a <= 0) continue;
                    row[x] = (ModelShot.Part(a / n * 255) << 24) | (ModelShot.Part(r / a) << 16) | (ModelShot.Part(g / a) << 8) | ModelShot.Part(b / a);
                }
                Marshal.Copy(row, 0, new IntPtr(scan.ToInt64() + (long)y * stride), pw);
            });
            bmp.UnlockBits(bd);
            return bmp;
        }
    }
}
