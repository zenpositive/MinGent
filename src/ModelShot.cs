using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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

        static readonly string[] Loads = { ".stl", ".3mf", ".step", ".stp" };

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
            return Plate.Stood(Mesh.Load(path));
        }
    }

    struct ModelView
    {
        public double Yaw, Pitch, Zoom, X, Y;

        public static ModelView Start { get { return new ModelView { Yaw = -61.7, Pitch = 26.8, Zoom = 1 }; } }
    }

    sealed class ModelParts
    {
        public readonly List<KeyValuePair<string, List<Vec3[]>>> Names = new List<KeyValuePair<string, List<Vec3[]>>>();
        public float[] X, Y, Z;
        public Box3 Box;

        public static ModelParts Of(Mesh m)
        {
            int n = m.Vertices.Count;
            int[] root = new int[n];
            for (int i = 0; i < n; i++) root[i] = i;
            Func<int, int> find = delegate(int x) { while (root[x] != x) { root[x] = root[root[x]]; x = root[x]; } return x; };
            foreach (int[] t in m.Triangles) { int a = find(t[0]); root[find(t[1])] = a; root[find(t[2])] = a; }
            bool told = m.Named.Count > 1;
            for (int i = 0, g = -1, lead = -1; told && i < n; i++)
            {
                while (g + 1 < m.Named.Count && m.Named[g + 1].Key <= i) { g++; lead = -1; }
                if (lead < 0) lead = i;
                else root[find(i)] = find(lead);
            }
            Dictionary<int, int> which = new Dictionary<int, int>();
            List<Mesh> meshes = new List<Mesh>();
            List<int> first = new List<int>();
            int[] part = new int[n], at = new int[n];
            for (int i = 0; i < n; i++) at[i] = -1;
            foreach (int[] t in m.Triangles)
            {
                int r = find(t[0]), k;
                if (!which.TryGetValue(r, out k)) { which[r] = k = meshes.Count; meshes.Add(new Mesh()); first.Add(t[0]); if (k > 60) return null; }
                int[] c = new int[3];
                for (int j = 0; j < 3; j++)
                {
                    if (at[t[j]] < 0) { at[t[j]] = meshes[k].Vertices.Count; meshes[k].Vertices.Add(m.Vertices[t[j]]); part[t[j]] = k; }
                    c[j] = at[t[j]];
                }
                meshes[k].Triangles.Add(c);
            }
            if (meshes.Count < 2) return null;
            List<string> names = new List<string>();
            Dictionary<string, int> count = new Dictionary<string, int>();
            for (int k = 0; k < meshes.Count; k++)
            {
                string name = "";
                foreach (KeyValuePair<int, string> g in m.Named) if (g.Key <= first[k]) name = g.Value ?? "";
                int had;
                count.TryGetValue(name, out had);
                count[name] = had + 1;
                names.Add(had == 0 ? name : name + " " + (had + 1));
            }
            Together t0 = Together.Of(meshes, names);
            if (t0.Stages.Count < 2 || t0.Pieces.Count != meshes.Count) return null;
            int alone = 0;
            foreach (Together.Piece p in t0.Pieces) if (p.Next.Count == 0) alone++;
            if (alone * 2 > t0.Pieces.Count) return null;
            ModelParts r0 = new ModelParts { X = new float[n], Y = new float[n], Z = new float[n] };
            for (int i = 0; i < n; i++) { Vec3 o = t0.Pieces[part[i]].Out; r0.X[i] = (float)o.X; r0.Y[i] = (float)o.Y; r0.Z[i] = (float)o.Z; }
            Vec3 lo = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), hi = -lo;
            foreach (Together.Piece p in t0.Pieces) { lo = Vec3.Min(lo, p.Box.Min + p.Out); hi = Vec3.Max(hi, p.Box.Max + p.Out); }
            r0.Box = new Box3(lo, hi);
            if (told)
                foreach (Together.Stage s in t0.Stages)
                    foreach (List<Together.Piece> set in Together.Sets(s.Pieces))
                    {
                        string name = Together.Named(set).Replace('_', ' ').Trim();
                        if (name.Length > 0) r0.Names.Add(new KeyValuePair<string, List<Vec3[]>>(name, set.GetRange(0, Math.Min(8, set.Count)).ConvertAll(delegate(Together.Piece p) { return NameTags.Dots(p.Mesh, p.Out, 40); })));
                    }
            return r0;
        }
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
                paint[i] = i < m.Colors.Count && m.Colors[i] != 0 ? Render3D.Lit(m.Colors[i], 0.4) : Painted ? 0xC9CED6 : 0xFFFFFF;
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

        ModelView first;
        bool looked;

        public ModelView First
        {
            get
            {
                if (looked) return first;
                first = ModelView.Start;
                double yaw = first.Yaw, front = Shows(yaw, first.Pitch), most = Math.Max(front * 1.6, front + 120);
                foreach (int turn in new[] { 90, -90, 180 })
                {
                    double shows = Shows(yaw + turn, first.Pitch);
                    if (shows <= most) continue;
                    most = shows;
                    first.Yaw = yaw + turn;
                }
                if (Painted)
                {
                    double above = Dyes(first.Yaw, first.Pitch), under = Dyes(yaw, -first.Pitch);
                    if (under > 2 * above + 60) { first.Yaw = yaw; first.Pitch = -first.Pitch; }
                }
                looked = true;
                return first;
            }
        }

        double Shows(double yaw, double pitch) { return Seen(yaw, pitch, false); }

        double Dyes(double yaw, double pitch) { return Seen(yaw, pitch, true); }

        double Seen(double yaw, double pitch, bool dyes)
        {
            const int n = 170;
            Lens l = new Lens(yaw, pitch);
            l.S = n * 0.49 / radius;
            float[] x = new float[nv], y = new float[nv], d = new float[nv], depth = new float[n * n], lit = new float[n * n];
            for (int i = 0; i < nv; i++)
            {
                Vec3 p = new Vec3(px[i], py[i], pz[i]);
                x[i] = (float)(n / 2.0 + p.Dot(l.R) * l.S);
                y[i] = (float)(n / 2.0 - p.Dot(l.U) * l.S);
                d[i] = (float)p.Dot(l.F);
            }
            int[] who = new int[n * n];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.PositiveInfinity;
            for (int i = 0; i < nt; i++)
            {
                int a = tri[i * 3], b = tri[i * 3 + 1], c = tri[i * 3 + 2];
                Fill(n, 0, n, depth, lit, who, x[a], y[a], d[a], 0, x[b], y[b], d[b], 0, x[c], y[c], d[c], 0, i);
            }
            int seen = 0;
            for (int i = 0; i < depth.Length; i++)
            {
                if (float.IsPositiveInfinity(depth[i])) continue;
                for (int k = 0; k < 2; k++)
                {
                    int o = k == 0 ? i + 1 : i + n;
                    if (o >= depth.Length || k == 0 && o % n == 0 || float.IsPositiveInfinity(depth[o]) || who[o] == who[i]) continue;
                    if (dyes) { if (paint[who[o]] != paint[who[i]]) { seen++; break; } continue; }
                    int p = who[i] * 9, q = who[o] * 9;
                    if (normals[p] * normals[q] + normals[p + 1] * normals[q + 1] + normals[p + 2] * normals[q + 2] < 0.9 || Math.Abs(depth[o] - depth[i]) * l.S > 7) { seen++; break; }
                }
            }
            return seen;
        }

        public double FitScale(int w, int h)
        {
            double r = radius;
            if (parts != null && pull > 0) r += (Math.Max(radius, parts.Box.Size.Length / 2) - radius) * pull;
            return Math.Min(w, h) * 0.46 / r;
        }

        public Bitmap Still(int pw, int ph)
        {
            const int ss = 2;
            ModelView v = First;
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
            return Render(l, pw, ph, ss, Color.Empty, Color.Empty);
        }

        ModelParts parts;
        float pull;

        public void Take(ModelParts p, double much) { parts = p; pull = p == null ? 0 : (float)much; }

        float[] deep;
        int deepW, deepH, deepBy;

        List<NameTags.Spot> Spots(ModelView v, int w, int h, List<Vec3[]> any, RectangleF area)
        {
            Lens l = new Lens(v.Yaw, v.Pitch);
            Vec3 off = center + (parts == null ? new Vec3(0, 0, 0) : (parts.Box.Center - center) * pull);
            double s = FitScale(w, h) * v.Zoom, slack = radius * 0.008;
            bool known = deep != null && deepW == w * deepBy && deepH == h * deepBy;
            List<NameTags.Spot> r = new List<NameTags.Spot>();
            foreach (Vec3[] dots in any)
            {
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = -float.MaxValue, y1 = -float.MaxValue;
                List<PointF> seen = new List<PointF>();
                foreach (Vec3 p in dots)
                {
                    Vec3 q = p - off;
                    PointF at = new PointF((float)(w / 2.0 + v.X + q.Dot(l.R) * s), (float)(h / 2.0 + v.Y - q.Dot(l.U) * s));
                    x0 = Math.Min(x0, at.X); y0 = Math.Min(y0, at.Y); x1 = Math.Max(x1, at.X); y1 = Math.Max(y1, at.Y);
                    if (!area.Contains(at)) continue;
                    if (known)
                    {
                        int x = (int)(at.X * deepBy), y = (int)(at.Y * deepBy);
                        if (x < 0 || y < 0 || x >= deepW || y >= deepH || q.Dot(l.F) > deep[y * deepW + x] + slack) continue;
                    }
                    seen.Add(at);
                }
                if (seen.Count > 0) r.Add(new NameTags.Spot { Part = RectangleF.Intersect(area, RectangleF.FromLTRB(x0, y0, x1 + 1, y1 + 1)), Inner = seen, Seen = seen.Count });
            }
            return r;
        }

        NameTags.Ground Cover(int w, int h, int cell)
        {
            NameTags.Ground g = new NameTags.Ground(w, h, cell);
            if (deep == null || deepW != w * deepBy || deepH != h * deepBy) return g;
            int by = cell * deepBy;
            for (int y = 0; y < g.H; y++)
                for (int x = 0; x < g.W; x++)
                    for (int k = 0; k < 4; k++)
                    {
                        int px0 = x * by + (k % 2 == 0 ? by / 4 : by * 3 / 4), py0 = y * by + (k < 2 ? by / 4 : by * 3 / 4);
                        if (px0 < deepW && py0 < deepH && !float.IsPositiveInfinity(deep[py0 * deepW + px0])) { g.Who[y * g.W + x] = 0; break; }
                    }
            return g;
        }

        public void Name(Bitmap b, ModelView v, ModelParts p, Font f, Color ink, Color paper, int alpha, float unit, Dictionary<string, int> last)
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                RectangleF area = new RectangleF(6 * unit, 6 * unit, b.Width - 12 * unit, b.Height - 12 * unit);
                List<NameTags.Call> l = new List<NameTags.Call>();
                foreach (KeyValuePair<string, List<Vec3[]>> n in p.Names)
                {
                    SizeF s = g.MeasureString(n.Key, f, PointF.Empty, StringFormat.GenericTypographic);
                    NameTags.Call c = new NameTags.Call { Text = n.Key, Size = new SizeF(s.Width + 2 * unit, f.GetHeight(g)) };
                    c.Spots.AddRange(Spots(v, b.Width, b.Height, n.Value, area));
                    if (c.Spots.Count > 0) l.Add(c);
                }
                NameTags.Ground ground = Cover(b.Width, b.Height, 4);
                NameTags.Beside(l, ground, area, 20 * unit, last);
                NameTags.Put(g, l, ground, f, ink, paper, alpha, unit);
            }
        }

        public Bitmap Live(ModelView v, int pw, int ph, bool smooth, Color tone, Color back)
        {
            int ss = smooth ? 2 : 1;
            Lens l = new Lens(v.Yaw, v.Pitch);
            l.S = FitScale(pw, ph) * v.Zoom * ss;
            l.Ox = (pw / 2.0 + v.X) * ss;
            l.Oy = (ph / 2.0 + v.Y) * ss;
            return Render(l, pw, ph, ss, tone, back);
        }

        Bitmap Render(Lens l, int pw, int ph, int ss, Color tone, Color back)
        {
            int W = pw * ss, H = ph * ss;
            float[] X = new float[nv], Y = new float[nv], D = new float[nv];
            float rx = (float)(l.R.X * l.S), ry = (float)(l.R.Y * l.S), rz = (float)(l.R.Z * l.S), ux = (float)(l.U.X * l.S), uy = (float)(l.U.Y * l.S), uz = (float)(l.U.Z * l.S);
            float fx = (float)l.F.X, fy = (float)l.F.Y, fz = (float)l.F.Z, ox = (float)l.Ox, oy = (float)l.Oy, go = parts == null ? 0 : pull;
            float[] ex = go > 0 ? parts.X : null, ey = go > 0 ? parts.Y : null, ez = go > 0 ? parts.Z : null;
            Vec3 mid = go > 0 ? (parts.Box.Center - center) * go : new Vec3(0, 0, 0);
            float cx = (float)mid.X, cy = (float)mid.Y, cz = (float)mid.Z;
            Split(nv, delegate(int a, int b)
            {
                for (int i = a; i < b; i++)
                {
                    float x = px[i], y = py[i], z = pz[i];
                    if (ex != null) { x += ex[i] * go - cx; y += ey[i] * go - cy; z += ez[i] * go - cz; }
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
            deep = depth; deepW = W; deepH = H; deepBy = ss;
            float[] dim = Hollows(W, pw, ph, ss, depth, l.S / ss);
            return Compose(W, pw, ph, ss, depth, lit, dim, col, Shade(l, pw, ph, ss, back), tone, back);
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

        float[] Hollows(int W, int w, int h, int ss, float[] fine, double scale)
        {
            float[] z = fine;
            if (ss > 1)
            {
                z = new float[w * h];
                float[] full = z;
                Parallel.For(0, h, delegate(int y)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float d = float.PositiveInfinity;
                        for (int k = ss * ss - 1; k >= 0 && float.IsPositiveInfinity(d); k--) d = fine[(y * ss + k / ss) * W + x * ss + k % ss];
                        full[y * w + x] = d;
                    }
                });
            }
            const int Pairs = 12;
            double wide = Math.Max(3, Math.Min(Math.Min(w, h) * 0.07, unit * 0.075 * scale));
            float room = (float)(wide / scale);
            int[] ox = new int[16 * Pairs], oy = new int[16 * Pairs];
            float[] near = new float[16 * Pairs];
            for (int p = 0; p < 16; p++)
            {
                int turn = (p * 7 + (p >> 2) * 3) & 15;
                for (int k = 0; k < Pairs; k++)
                {
                    double a = Math.PI * (k + turn / 16.0) / Pairs, part = (k * 0.618034 + ((p * 11) & 15) / 16.0) % 1, r = Math.Max(1.5, wide * (0.12 + 0.88 * part));
                    ox[p * Pairs + k] = (int)Math.Round(r * Math.Cos(a));
                    oy[p * Pairs + k] = (int)Math.Round(r * Math.Sin(a));
                    near[p * Pairs + k] = (float)(scale / (r * 0.75));
                }
            }
            float[] raw = new float[w * h], dim = new float[w * h];
            Parallel.For(0, h, delegate(int y)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float d0 = z[i];
                    if (float.IsPositiveInfinity(d0)) continue;
                    float occ = 0;
                    int from = ((x & 3) + (y & 3) * 4) * Pairs;
                    for (int k = from; k < from + Pairs; k++)
                    {
                        int xa = x + ox[k], ya = y + oy[k], xb = x - ox[k], yb = y - oy[k];
                        if (xa < 0 || ya < 0 || xb < 0 || yb < 0 || xa >= w || ya >= h || xb >= w || yb >= h) continue;
                        float da = z[ya * w + xa], db = z[yb * w + xb];
                        if (da > 1e30f || db > 1e30f) continue;
                        float cave = d0 - (da + db) / 2;
                        if (cave <= 0) continue;
                        float gone = cave / (room * 2.4f), c = cave * near[k];
                        if (gone < 1) occ += (c > 1 ? 1 : c) * (1 - gone);
                    }
                    raw[i] = occ / Pairs;
                }
            });
            float step = room * 0.9f;
            Parallel.For(0, h, delegate(int y)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float d0 = z[i];
                    if (float.IsPositiveInfinity(d0)) continue;
                    float sum = 0;
                    int n = 0;
                    for (int v = Math.Max(0, y - 2); v < Math.Min(h, y + 2); v++)
                        for (int u = Math.Max(0, x - 2); u < Math.Min(w, x + 2); u++)
                        {
                            float d = z[v * w + u] - d0;
                            if (d > step || d < -step) continue;
                            sum += raw[v * w + u];
                            n++;
                        }
                    float o = sum / n;
                    dim[i] = 0.62f * o / (0.35f + o);
                }
            });
            return dim;
        }

        const int Cells = 200;
        const double Lean = 0.44, Soft = 0.14;
        readonly object ground = new object();
        float[][] slabs;
        float[] sky, cast;
        double half, cell, slab, castYaw = double.NaN;

        void Ground()
        {
            Vec3 size = Box.Size;
            double floor = Box.Min.Z - center.Z, h = Math.Max(1e-6, size.Z), foot = Math.Max(size.X, size.Y);
            double open = Math.Min(1.3, 0.9 * Math.Max(foot, 0.3 * h) / h);
            half = Math.Sqrt(size.X * size.X + size.Y * size.Y) / 2 + Math.Max(open, Lean + Soft) * h + foot * 0.04;
            cell = 2 * half / Cells;
            int layers = Math.Max(4, Math.Min(56, (int)Math.Ceiling(h * Lean / cell / 1.4)));
            slab = h / layers;
            const double off = 0.4137;
            int[] count = new int[Cells * Cells + 1];
            int[] at = null;
            float[] hits = null;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < nt; i++)
                {
                    int a = tri[i * 3], b = tri[i * 3 + 1], c = tri[i * 3 + 2];
                    double x0 = (px[a] + half) / cell - off, y0 = (py[a] + half) / cell - off, x1 = (px[b] + half) / cell - off, y1 = (py[b] + half) / cell - off, x2 = (px[c] + half) / cell - off, y2 = (py[c] + half) / cell - off;
                    double area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
                    if (area < 1e-12 && area > -1e-12) continue;
                    int minX = Math.Max(0, (int)Math.Ceiling(Math.Min(x0, Math.Min(x1, x2)))), maxX = Math.Min(Cells - 1, (int)Math.Floor(Math.Max(x0, Math.Max(x1, x2))));
                    int minY = Math.Max(0, (int)Math.Ceiling(Math.Min(y0, Math.Min(y1, y2)))), maxY = Math.Min(Cells - 1, (int)Math.Floor(Math.Max(y0, Math.Max(y1, y2))));
                    for (int y = minY; y <= maxY; y++)
                        for (int x = minX; x <= maxX; x++)
                        {
                            double wa = ((x1 - x) * (y2 - y) - (x2 - x) * (y1 - y)) / area, wb = ((x2 - x) * (y0 - y) - (x0 - x) * (y2 - y)) / area, wc = 1 - wa - wb;
                            if (wa < 0 || wb < 0 || wc < 0) continue;
                            int at1 = y * Cells + x;
                            if (pass == 0) { count[at1 + 1]++; continue; }
                            float z = (float)Math.Max(1e-4 * h, wa * pz[a] + wb * pz[b] + wc * pz[c] - floor);
                            hits[count[at1] + at[at1]++] = area > 0 ? -z : z;
                        }
                }
                if (pass == 1) break;
                for (int i = 0; i < Cells * Cells; i++) count[i + 1] += count[i];
                hits = new float[count[Cells * Cells]];
                at = new int[Cells * Cells];
            }
            float[][] all = new float[layers][];
            for (int k = 0; k < layers; k++) all[k] = new float[Cells * Cells];
            for (int i = 0; i < Cells * Cells; i++)
            {
                int n = count[i + 1] - count[i];
                if (n == 0) continue;
                float[] zs = new float[n];
                Array.Copy(hits, count[i], zs, 0, n);
                Array.Sort(zs, delegate(float p, float q) { return Math.Abs(p).CompareTo(Math.Abs(q)); });
                int inside = 0;
                foreach (float z in zs) inside += z > 0 ? 1 : -1;
                bool sound = inside == 0;
                double low = 0;
                inside = 0;
                foreach (float z in zs)
                {
                    int was = inside;
                    inside += z > 0 ? 1 : -1;
                    if (was == 0) low = Math.Abs(z);
                    else if (inside == 0 && sound) Mark(all, i, low, Math.Abs(z));
                }
                if (!sound) Mark(all, i, Math.Abs(zs[0]), Math.Abs(zs[n - 1]));
            }
            Parallel.For(0, layers, delegate(int k) { all[k] = Blur(all[k], Cells, Math.Max(0.7, Soft * (k + 0.5) * slab / cell)); });
            slabs = all;
            const int Rays = 48;
            float[][] seen = new float[Rays][];
            double most = open * open / (1 + open * open);
            Parallel.For(0, Rays, delegate(int r)
            {
                double u = (r + 0.5) / Rays * most, lean = Math.Sqrt(u / (1 - u)), a = r * 2.39996323;
                seen[r] = Cast(lean * Math.Cos(a), lean * Math.Sin(a), 0);
            });
            float[] sum = new float[Cells * Cells];
            foreach (float[] one in seen) for (int i = 0; i < sum.Length; i++) sum[i] += one[i];
            for (int i = 0; i < sum.Length; i++) sum[i] *= (float)(most / Rays);
            sky = Blur(sum, Cells, 1.6);
        }

        void Mark(float[][] all, int i, double low, double high)
        {
            int a = Math.Max(0, Math.Min(all.Length - 1, (int)(low / slab + 1e-3))), b = Math.Max(a, Math.Min(all.Length - 1, (int)(high / slab - 1e-3)));
            for (int k = a; k <= b; k++) all[k][i] = 1;
        }

        float[] Cast(double sx, double sy, double fade)
        {
            float[] o = new float[Cells * Cells];
            for (int k = 0; k < slabs.Length; k++)
            {
                float[] s = slabs[k];
                double up = (k + 0.5) * slab, dx = -sx * up / cell, dy = -sy * up / cell;
                int ix = (int)Math.Floor(dx), iy = (int)Math.Floor(dy);
                float fx = (float)(dx - ix), fy = (float)(dy - iy), much = (float)(1 - fade * (k + 0.5) / slabs.Length);
                float w00 = (1 - fx) * (1 - fy) * much, w10 = fx * (1 - fy) * much, w01 = (1 - fx) * fy * much, w11 = fx * fy * much;
                int x0 = Math.Max(0, -ix), x1 = Math.Min(Cells - 1, Cells - 2 - ix);
                for (int y = Math.Max(0, -iy); y <= Math.Min(Cells - 1, Cells - 2 - iy); y++)
                {
                    int to = y * Cells, a = (y + iy) * Cells + ix, b = a + Cells;
                    for (int x = x0; x <= x1; x++)
                    {
                        float v = s[a + x] * w00 + s[a + x + 1] * w10 + s[b + x] * w01 + s[b + x + 1] * w11;
                        if (v > o[to + x]) o[to + x] = v;
                    }
                }
            }
            return o;
        }

        static float[] Blur(float[] s, int n, double r)
        {
            for (int k = 0; k < 4; k++) s = Smear(s, n, r / 1.4);
            return s;
        }

        static float[] Smear(float[] s, int n, double r)
        {
            float[] o = new float[s.Length];
            int w = (int)r;
            float part = (float)(r - w), inv = 1 / (2 * w + 1 + 2 * part);
            float[] line = new float[n + 2 * w + 3];
            for (int y = 0; y < n; y++)
            {
                Array.Copy(s, y * n, line, w + 1, n);
                float sum = 0;
                for (int k = 1; k <= 2 * w + 1; k++) sum += line[k];
                for (int x = 0; x < n; x++)
                {
                    o[x * n + y] = Math.Max(0, (sum + part * (line[x] + line[x + 2 * w + 2])) * inv);
                    sum += line[x + 2 * w + 2] - line[x + 1];
                }
            }
            return o;
        }

        sealed class Floor
        {
            public float[] Map;
            public double X, Y, Xx, Xy, Yx, Yy;
        }

        Floor Shade(Lens l, int pw, int ph, int ss, Color back)
        {
            double show = Math.Max(0, Math.Min(1, (-l.F.Z - 0.02) / 0.22)) * (parts == null ? 1 : Math.Max(0, 1 - 1.6 * pull));
            if (show <= 0) return null;
            show = show * show * (3 - 2 * show);
            float[] key;
            lock (ground)
            {
                if (slabs == null) Ground();
                double yaw = Math.Atan2(l.R.Y, l.R.X);
                if (cast == null || Math.Abs(yaw - castYaw) > 1e-6)
                {
                    double a = yaw + 0.72;
                    cast = Cast(Lean * Math.Cos(a), Lean * Math.Sin(a), 0.4);
                    castYaw = yaw;
                }
                key = cast;
            }
            double dark = back == Color.Empty ? 0.5 : 1 - (0.299 * back.R + 0.587 * back.G + 0.114 * back.B) / 255;
            float k = (float)(show * (0.26 + 0.30 * dark)), m = (float)(show * (0.42 + 0.40 * dark));
            float[] map = new float[Cells * Cells];
            for (int y = 0; y < Cells; y++)
                for (int x = 0; x < Cells; x++)
                {
                    int i = y * Cells + x, rim = Math.Min(Math.Min(x, y), Math.Min(Cells - 1 - x, Cells - 1 - y));
                    float v = 1 - (1 - k * key[i]) * (1 - m * sky[i]);
                    map[i] = rim < 14 ? v * rim / 14f : v;
                }
            double s = l.S / ss, ox = l.Ox / ss, oy = l.Oy / ss, floor = Box.Min.Z - center.Z;
            double t0 = floor / l.F.Z, tu = -l.U.Z / l.F.Z;
            double ux = l.U.X + tu * l.F.X, uy = l.U.Y + tu * l.F.Y;
            Floor f = new Floor { Map = map };
            f.Xx = l.R.X / s / cell;
            f.Yx = l.R.Y / s / cell;
            f.Xy = -ux / s / cell;
            f.Yy = -uy / s / cell;
            double shift = half / cell - 0.4137;
            f.X = (t0 * l.F.X + (0.5 - ox) / s * l.R.X + (oy - 0.5) / s * ux) / cell + shift;
            f.Y = (t0 * l.F.Y + (0.5 - ox) / s * l.R.Y + (oy - 0.5) / s * uy) / cell + shift;
            return f;
        }

        static Bitmap Compose(int W, int pw, int ph, int ss, float[] z, float[] lit, float[] dim, int[] col, Floor floor, Color tone, Color back)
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
                    float r = 0, g = 0, b = 0, a = 0, keep = 1 - dim[y * pw + x], sh = -1;
                    for (int dy = 0; dy < ss; dy++)
                        for (int dx = 0; dx < ss; dx++)
                        {
                            int i = (y * ss + dy) * W + x * ss + dx;
                            if (float.IsPositiveInfinity(z[i]))
                            {
                                if (sh < 0) sh = floor == null ? 0 : Under(floor, x, y);
                                a += sh;
                                if (solid) { r += br * (1 - sh); g += bg * (1 - sh); b += bb * (1 - sh); }
                                continue;
                            }
                            a += 1;
                            float k = lit[i] * keep;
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
                    float even = sh > 0 ? Even[(y & 3) * 4 + (x & 3)] : 0;
                    if (solid) { r += even * n; g += even * n; b += even * n; row[x] = unchecked((int)0xFF000000) | (ModelShot.Part(r / n) << 16) | (ModelShot.Part(g / n) << 8) | ModelShot.Part(b / n); continue; }
                    if (a <= 0) continue;
                    row[x] = (ModelShot.Part(a / n * 255 + even) << 24) | (ModelShot.Part(r / a) << 16) | (ModelShot.Part(g / a) << 8) | ModelShot.Part(b / a);
                }
                Marshal.Copy(row, 0, new IntPtr(scan.ToInt64() + (long)y * stride), pw);
            });
            bmp.UnlockBits(bd);
            return bmp;
        }

        static readonly float[] Even = { -0.47f, 0.03f, -0.34f, 0.16f, 0.28f, -0.22f, 0.41f, -0.09f, -0.28f, 0.22f, -0.41f, 0.09f, 0.47f, -0.03f, 0.34f, -0.16f };

        static float Under(Floor f, int x, int y)
        {
            double u = f.X + x * f.Xx + y * f.Xy, v = f.Y + x * f.Yx + y * f.Yy;
            if (u < 0 || v < 0 || u >= Cells - 1 || v >= Cells - 1) return 0;
            int ix = (int)u, iy = (int)v, i = iy * Cells + ix;
            float fx = (float)(u - ix), fy = (float)(v - iy);
            return (f.Map[i] * (1 - fx) + f.Map[i + 1] * fx) * (1 - fy) + (f.Map[i + Cells] * (1 - fx) + f.Map[i + Cells + 1] * fx) * fy;
        }
    }
}
