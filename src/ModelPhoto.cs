using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MinGent.Workspace
{
    sealed class ModelPhoto
    {
        public sealed class Place
        {
            public bool Empty;
            public bool Wall, Lamp;
            public double Wide, Side, Front;
            public Color Paint = Color.Empty;

            public static Place Read(string s, out string problem)
            {
                problem = null;
                string t = (s ?? "").Trim().ToLowerInvariant();
                if (t.Length == 0) return null;
                Place p = new Place();
                Match hex = Regex.Match(t, @"#(?:[0-9a-f]{6}|[0-9a-f]{3})\b", RegexOptions.CultureInvariant);
                if (hex.Success)
                {
                    string h = hex.Value.Length == 4 ? "#" + hex.Value[1] + hex.Value[1] + hex.Value[2] + hex.Value[2] + hex.Value[3] + hex.Value[3] : hex.Value;
                    int v = int.Parse(h.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    p.Paint = Color.FromArgb(255, v >> 16, (v >> 8) & 255, v & 255);
                }
                Match wide = Regex.Match(t, @"(\d+(?:[.,]\d+)?)\s*(mm|cm)\s*(?:wide|across)", RegexOptions.CultureInvariant);
                if (wide.Success) p.Wide = double.Parse(wide.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) * (wide.Groups[2].Value == "cm" ? 10 : 1);
                p.Empty = Regex.IsMatch(t, @"\bempty\b", RegexOptions.CultureInvariant);
                Match lamp = Regex.Match(t, @"\blight(?:ed)? from (?:the )?([a-z ,-]+)", RegexOptions.CultureInvariant);
                if (lamp.Success)
                {
                    string l = lamp.Groups[1].Value;
                    p.Side = l.Contains("left") ? -1 : l.Contains("right") ? 1 : 0;
                    p.Front = l.Contains("front") ? 1 : l.Contains("back") || l.Contains("behind") ? -1 : 0;
                    p.Lamp = p.Side != 0 || p.Front != 0;
                }
                if (Regex.IsMatch(t, @"\bwall\b", RegexOptions.CultureInvariant)) { p.Wall = true; return p; }
                if (Regex.IsMatch(t, @"\b(?:table|desk|floor|shelf|ground|bench|counter|studio)\b", RegexOptions.CultureInvariant)) return p;
                problem = "photo takes wall or table, with the colour of the wall or table after it if you like: \"wall #7c8f87\"";
                return null;
            }
        }

        int nt;
        float[] at, e1, e2, flat, corner, paint, see;
        int[] of;
        float[] box;
        int[] kid, many, order;

        float planeAt, back = float.MaxValue;
        bool wall;
        readonly float[] ground = new float[3];
        readonly float[] key = new float[3], window = new float[3];
        const float Sun = 2.3f, Sky = 1f;

        static float Linear(int c) { double v = c / 255.0; return (float)(v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4)); }

        static double Bright(Color c) { return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B); }

        static readonly int[] Plain = { 0xE8EAEB, 0x8B949C, 0x474D54, 0xC4C9CE, 0x6B747C };

        ModelPhoto(List<PartBody> bodies, Place place)
        {
            wall = place.Wall;
            List<PartBody> own = bodies.FindAll(delegate(PartBody b) { return !b.Ghost; });
            if (own.Count == 0) own = bodies;
            double area = 0, bright = 0;
            foreach (PartBody b in bodies) nt += b.Mesh.Triangles.Count;
            at = new float[nt * 3]; e1 = new float[nt * 3]; e2 = new float[nt * 3]; flat = new float[nt * 3]; corner = new float[nt * 9]; paint = new float[nt * 3];
            int n = 0, plain = 0;
            Dictionary<string, int> tone = new Dictionary<string, int>();
            foreach (PartBody b in bodies)
            {
                Mesh m = b.Mesh;
                int grey;
                string kin = b.Kin ?? b.Name;
                if (!tone.TryGetValue(kin, out grey)) tone[kin] = grey = b.Ghost ? 0x3B4046 : Plain[Math.Min(Plain.Length - 1, plain++)];
                Vec3[] face = new Vec3[m.Triangles.Count];
                double[] big = new double[face.Length];
                List<int>[] round = new List<int>[m.Vertices.Count];
                for (int i = 0; i < face.Length; i++)
                {
                    int[] t = m.Triangles[i];
                    Vec3 c = (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]);
                    big[i] = c.Length;
                    face[i] = big[i] > 0 ? c * (1 / big[i]) : new Vec3(0, 0, 1);
                    for (int k = 0; k < 3; k++) { if (round[t[k]] == null) round[t[k]] = new List<int>(6); round[t[k]].Add(i); }
                }
                int[] same = new int[face.Length];
                for (int i = 0; i < same.Length; i++) same[i] = i;
                foreach (List<int> l in round)
                {
                    if (l == null) continue;
                    for (int i = 0; i < l.Count; i++)
                        for (int k = i + 1; k < l.Count; k++)
                            if (face[l[i]].Dot(face[l[k]]) > 0.99995) same[Root(same, l[i])] = Root(same, l[k]);
                }
                double[] whole = new double[face.Length];
                for (int i = 0; i < face.Length; i++) whole[Root(same, i)] += big[i];
                for (int i = 0; i < face.Length; i++, n++)
                {
                    int[] t = m.Triangles[i];
                    Vec3 a = m.Vertices[t[0]], p = m.Vertices[t[1]] - a, q = m.Vertices[t[2]] - a;
                    Put(at, n, a); Put(e1, n, p); Put(e2, n, q); Put(flat, n, face[i]);
                    for (int k = 0; k < 3; k++)
                    {
                        Vec3 s = new Vec3(0, 0, 0);
                        foreach (int o in round[t[k]]) if (face[o].Dot(face[i]) > 0.85) s = s + face[o] * whole[Root(same, o)];
                        s = s.Length > 0 ? s.Normalized : face[i];
                        corner[n * 9 + k * 3] = (float)s.X; corner[n * 9 + k * 3 + 1] = (float)s.Y; corner[n * 9 + k * 3 + 2] = (float)s.Z;
                    }
                    int col = i < m.Colors.Count && m.Colors[i] != 0 ? m.Colors[i] : grey;
                    Color shade = Color.FromArgb(255, (col >> 16) & 255, (col >> 8) & 255, col & 255);
                    int clear = (col >> 24) & 255;
                    if (col != 0 && clear > 8 && clear < 246)
                    {
                        if (see == null) { see = new float[nt]; for (int k = 0; k < nt; k++) see[k] = 1; of = new int[nt]; }
                        see[n] = clear / 255f;
                    }
                    paint[n * 3] = Linear(shade.R); paint[n * 3 + 1] = Linear(shade.G); paint[n * 3 + 2] = Linear(shade.B);
                    if (!b.Ghost) { area += big[i]; bright += big[i] * Bright(shade); }
                }
            }
            if (of != null) for (int i = 0, k = 0; i < bodies.Count; i++) for (int left = bodies[i].Mesh.Triangles.Count; left > 0; left--) of[k++] = i;
            Box3 mine = own[0].Mesh.Bounds;
            foreach (PartBody b in own) { Box3 x = b.Mesh.Bounds; mine = new Box3(Vec3.Min(mine.Min, x.Min), Vec3.Max(mine.Max, x.Max)); }
            double low = mine.Min.Z;
            if (!wall) foreach (PartBody b in bodies) if (b.Ghost && Carries(b.Mesh.Bounds, mine)) low = Math.Min(low, b.Mesh.Bounds.Min.Z);
            planeAt = (float)(wall ? mine.Max.Y : low);
            Color surface = place.Paint != Color.Empty ? place.Paint : bright / Math.Max(1e-9, area) > 0.45 ? Color.FromArgb(0x9A, 0xA8, 0xAB) : Color.FromArgb(0xD5, 0xD9, 0xDB);
            ground[0] = Linear(surface.R); ground[1] = Linear(surface.G); ground[2] = Linear(surface.B);
            Vec3 sun = (wall ? new Vec3(-0.66, -0.52, 0.66) : new Vec3(-0.62, -0.12, 0.92)).Normalized, glass = new Vec3(-0.78, wall ? -0.6 : -0.45, 0.42).Normalized;
            Set(key, sun); Set(window, glass);
            Tree();
        }

        static int Root(int[] up, int x)
        {
            while (up[x] != x) { up[x] = up[up[x]]; x = up[x]; }
            return x;
        }

        static void Set(float[] to, Vec3 v) { to[0] = (float)v.X; to[1] = (float)v.Y; to[2] = (float)v.Z; }
        static void Put(float[] to, int i, Vec3 v) { to[i * 3] = (float)v.X; to[i * 3 + 1] = (float)v.Y; to[i * 3 + 2] = (float)v.Z; }

        void Tree()
        {
            float[] lo = new float[nt * 3], hi = new float[nt * 3];
            int[] ids = new int[nt];
            for (int i = 0; i < nt; i++)
            {
                ids[i] = i;
                for (int k = 0; k < 3; k++)
                {
                    float a = at[i * 3 + k], b = a + e1[i * 3 + k], c = a + e2[i * 3 + k];
                    lo[i * 3 + k] = Math.Min(a, Math.Min(b, c));
                    hi[i * 3 + k] = Math.Max(a, Math.Max(b, c));
                }
            }
            List<float> boxes = new List<float>();
            List<int> kids = new List<int>(), counts = new List<int>();
            Stack<int[]> todo = new Stack<int[]>();
            for (int k = 0; k < 6; k++) boxes.Add(0);
            kids.Add(0); counts.Add(0);
            todo.Push(new[] { 0, 0, nt });
            const int bins = 14;
            float[] blo = new float[bins * 3], bhi = new float[bins * 3];
            int[] num = new int[bins];
            while (todo.Count > 0)
            {
                int[] w = todo.Pop();
                int node = w[0], s = w[1], e = w[2];
                float[] l = { float.MaxValue, float.MaxValue, float.MaxValue }, h = { -float.MaxValue, -float.MaxValue, -float.MaxValue }, cl = { float.MaxValue, float.MaxValue, float.MaxValue }, ch = { -float.MaxValue, -float.MaxValue, -float.MaxValue };
                for (int i = s; i < e; i++)
                    for (int k = 0; k < 3; k++)
                    {
                        float a = lo[ids[i] * 3 + k], b = hi[ids[i] * 3 + k], c = (a + b) / 2;
                        if (a < l[k]) l[k] = a;
                        if (b > h[k]) h[k] = b;
                        if (c < cl[k]) cl[k] = c;
                        if (c > ch[k]) ch[k] = c;
                    }
                for (int k = 0; k < 3; k++) { boxes[node * 6 + k] = l[k]; boxes[node * 6 + 3 + k] = h[k]; }
                int axis = ch[0] - cl[0] > ch[1] - cl[1] ? 0 : 1;
                if (ch[2] - cl[2] > ch[axis] - cl[axis]) axis = 2;
                float wide = ch[axis] - cl[axis];
                if (e - s <= 4 || wide <= 0) { kids[node] = s; counts[node] = e - s; continue; }
                for (int b = 0; b < bins; b++) { num[b] = 0; for (int k = 0; k < 3; k++) { blo[b * 3 + k] = float.MaxValue; bhi[b * 3 + k] = -float.MaxValue; } }
                float to = bins * 0.9999f / wide;
                for (int i = s; i < e; i++)
                {
                    int id = ids[i], b = (int)(((lo[id * 3 + axis] + hi[id * 3 + axis]) / 2 - cl[axis]) * to);
                    num[b]++;
                    for (int k = 0; k < 3; k++) { blo[b * 3 + k] = Math.Min(blo[b * 3 + k], lo[id * 3 + k]); bhi[b * 3 + k] = Math.Max(bhi[b * 3 + k], hi[id * 3 + k]); }
                }
                float[] right = new float[bins];
                Half(blo, bhi, num, right, true);
                float[] leftCost = new float[bins];
                Half(blo, bhi, num, leftCost, false);
                int cut = -1;
                float best = float.MaxValue;
                for (int b = 1; b < bins; b++) { float c = leftCost[b - 1] + right[b]; if (c < best && leftCost[b - 1] > 0 && right[b] > 0) { best = c; cut = b; } }
                int mid = s;
                if (cut > 0)
                    for (int i = s; i < e; i++)
                    {
                        int id = ids[i];
                        if ((int)(((lo[id * 3 + axis] + hi[id * 3 + axis]) / 2 - cl[axis]) * to) >= cut) continue;
                        ids[i] = ids[mid]; ids[mid] = id; mid++;
                    }
                if (mid == s || mid == e) { mid = (s + e) / 2; Array.Sort(ids, s, e - s, Comparer<int>.Create(delegate(int x, int y) { return (lo[x * 3 + axis] + hi[x * 3 + axis]).CompareTo(lo[y * 3 + axis] + hi[y * 3 + axis]); })); }
                int first = kids.Count;
                for (int k = 0; k < 12; k++) boxes.Add(0);
                kids.Add(0); kids.Add(0); counts.Add(0); counts.Add(0);
                kids[node] = first; counts[node] = 0;
                todo.Push(new[] { first, s, mid });
                todo.Push(new[] { first + 1, mid, e });
            }
            box = boxes.ToArray(); kid = kids.ToArray(); many = counts.ToArray(); order = ids;
            at = Sorted(at, ids, 3); e1 = Sorted(e1, ids, 3); e2 = Sorted(e2, ids, 3); flat = Sorted(flat, ids, 3); corner = Sorted(corner, ids, 9); paint = Sorted(paint, ids, 3);
            if (see != null)
            {
                see = Sorted(see, ids, 1);
                int[] was = of;
                of = new int[was.Length];
                for (int i = 0; i < ids.Length; i++) of[i] = was[ids[i]];
            }
        }

        static void Half(float[] lo, float[] hi, int[] num, float[] cost, bool down)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = -float.MaxValue, y1 = -float.MaxValue, z1 = -float.MaxValue;
            int count = 0;
            for (int j = 0; j < num.Length; j++)
            {
                int b = down ? num.Length - 1 - j : j;
                if (num[b] > 0)
                {
                    count += num[b];
                    x0 = Math.Min(x0, lo[b * 3]); y0 = Math.Min(y0, lo[b * 3 + 1]); z0 = Math.Min(z0, lo[b * 3 + 2]);
                    x1 = Math.Max(x1, hi[b * 3]); y1 = Math.Max(y1, hi[b * 3 + 1]); z1 = Math.Max(z1, hi[b * 3 + 2]);
                }
                float dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
                cost[b] = count == 0 ? 0 : count * (dx * dy + dy * dz + dz * dx + 1e-9f);
            }
        }

        static float[] Sorted(float[] a, int[] ids, int n)
        {
            float[] r = new float[a.Length];
            for (int i = 0; i < ids.Length; i++) Array.Copy(a, ids[i] * n, r, i * n, n);
            return r;
        }

        sealed class Ray
        {
            public float Ox, Oy, Oz, Dx, Dy, Dz, T, U, V;
            public int Tri;
            public readonly int[] Stack = new int[96];
            public readonly float[] Out = new float[3], N = new float[3], Light = new float[3];
            public float X, Y, Z, Nx, Ny, Nz, Ar, Ag, Ab;
            public uint Seed;
            public float Luck = 1;
            public int Past = -1;
            public readonly float[] One = new float[Kept], Two = new float[Kept];
        }

        void Trace(Ray r, bool any)
        {
            float ix = 1 / (Math.Abs(r.Dx) < 1e-12f ? 1e-12f : r.Dx), iy = 1 / (Math.Abs(r.Dy) < 1e-12f ? 1e-12f : r.Dy), iz = 1 / (Math.Abs(r.Dz) < 1e-12f ? 1e-12f : r.Dz);
            float ox = r.Ox, oy = r.Oy, oz = r.Oz, dx = r.Dx, dy = r.Dy, dz = r.Dz, near = r.T, luck = r.Luck;
            int[] stack = r.Stack;
            int top = 0, node = 0, past = r.Past;
            r.Tri = -1;
            while (true)
            {
                if (many[node] > 0)
                {
                    int s = kid[node], e = s + many[node];
                    for (int i = s; i < e; i++)
                    {
                        int k = i * 3;
                        float ax = e1[k], ay = e1[k + 1], az = e1[k + 2], bx = e2[k], by = e2[k + 1], bz = e2[k + 2];
                        float px = dy * bz - dz * by, py = dz * bx - dx * bz, pz = dx * by - dy * bx, det = ax * px + ay * py + az * pz;
                        if (det > -1e-12f && det < 1e-12f) continue;
                        float inv = 1 / det, tx = ox - at[k], ty = oy - at[k + 1], tz = oz - at[k + 2], u = (tx * px + ty * py + tz * pz) * inv;
                        if (u < 0 || u > 1) continue;
                        float qx = ty * az - tz * ay, qy = tz * ax - tx * az, qz = tx * ay - ty * ax, v = (dx * qx + dy * qy + dz * qz) * inv;
                        if (v < 0 || u + v > 1) continue;
                        float t = (bx * qx + by * qy + bz * qz) * inv;
                        if (t <= 1e-4f || t >= near || see != null && (see[i] < luck || see[i] < 1 && of[i] == past)) continue;
                        near = t; r.Tri = i; r.U = u; r.V = v;
                        if (any) { r.T = t; return; }
                    }
                }
                else
                {
                    int a = kid[node], b = a + 1;
                    float ta = Enter(a * 6, ox, oy, oz, ix, iy, iz, near), tb = Enter(b * 6, ox, oy, oz, ix, iy, iz, near);
                    if (ta < float.MaxValue || tb < float.MaxValue)
                    {
                        if (tb < ta) { int c = a; a = b; b = c; float d = ta; ta = tb; tb = d; }
                        if (tb < float.MaxValue) stack[top++] = b;
                        node = a;
                        continue;
                    }
                }
                if (top == 0) break;
                node = stack[--top];
            }
            r.T = near;
        }

        float Enter(int i, float ox, float oy, float oz, float ix, float iy, float iz, float near)
        {
            float a = (box[i] - ox) * ix, b = (box[i + 3] - ox) * ix, lo, hi;
            if (a < b) { lo = a; hi = b; } else { lo = b; hi = a; }
            a = (box[i + 1] - oy) * iy; b = (box[i + 4] - oy) * iy;
            if (a > b) { float c = a; a = b; b = c; }
            if (a > lo) lo = a;
            if (b < hi) hi = b;
            a = (box[i + 2] - oz) * iz; b = (box[i + 5] - oz) * iz;
            if (a > b) { float c = a; a = b; b = c; }
            if (a > lo) lo = a;
            if (b < hi) hi = b;
            return hi >= Math.Max(lo, 0) * 0.99999f && lo < near ? lo : float.MaxValue;
        }

        const int Dims = 9, Kept = 13;
        static readonly double[] Steps = Rooted();

        static double[] Rooted()
        {
            double g = 1.1;
            for (int i = 0; i < 40; i++) g = Math.Pow(1 + g, 1.0 / (Dims + 1));
            double[] a = new double[Dims];
            for (int j = 0; j < Dims; j++) a[j] = Math.Pow(1 / g, j + 1) % 1;
            return a;
        }

        static uint Mix(uint h) { h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16; return h; }

        static float Rnd(uint seed, int i, int dim)
        {
            double v = Mix(seed + (uint)dim * 0x9E3779B9u) / 4294967296.0 + (i + 1) * Steps[dim];
            return (float)(v - Math.Floor(v));
        }

        bool Ground(Ray r)
        {
            float o = wall ? r.Oy : r.Oz, d = wall ? r.Dy : r.Dz;
            if (wall ? d <= 1e-7f : d >= -1e-7f) return false;
            float t = (planeAt - o) / d;
            if (t <= 1e-4f || t >= r.T) return false;
            r.T = t; r.Tri = -2;
            return true;
        }

        void Surface(Ray r)
        {
            if (r.Tri == -2)
            {
                r.X = r.Ox + r.Dx * r.T; r.Y = r.Oy + r.Dy * r.T; r.Z = r.Oz + r.Dz * r.T;
                if (wall) r.Y = planeAt; else r.Z = planeAt;
                r.Nx = 0; r.Ny = wall ? -1 : 0; r.Nz = wall ? 0 : 1;
                r.Ar = ground[0]; r.Ag = ground[1]; r.Ab = ground[2];
                return;
            }
            int k = r.Tri * 9, c = r.Tri * 3;
            r.X = at[c] + e1[c] * r.U + e2[c] * r.V; r.Y = at[c + 1] + e1[c + 1] * r.U + e2[c + 1] * r.V; r.Z = at[c + 2] + e1[c + 2] * r.U + e2[c + 2] * r.V;
            float w = 1 - r.U - r.V, x = corner[k] * w + corner[k + 3] * r.U + corner[k + 6] * r.V, y = corner[k + 1] * w + corner[k + 4] * r.U + corner[k + 7] * r.V, z = corner[k + 2] * w + corner[k + 5] * r.U + corner[k + 8] * r.V;
            float l = (float)Math.Sqrt(x * x + y * y + z * z);
            if (l < 1e-6f) { x = flat[c]; y = flat[c + 1]; z = flat[c + 2]; l = 1; }
            float s = (x * r.Dx + y * r.Dy + z * r.Dz) > 0 ? -1 / l : 1 / l;
            r.Nx = x * s; r.Ny = y * s; r.Nz = z * s;
            r.Ar = paint[c]; r.Ag = paint[c + 1]; r.Ab = paint[c + 2];
        }

        float Open(float x, float y, float z) { return wall ? 0.86f + 0.2f * z - 0.22f * x : 0.62f + 0.5f * z - 0.12f * x; }

        float Room(float x, float y, float z)
        {
            float v = Open(x, y, z) * 0.62f, a = x * window[0] + y * window[1] + z * window[2];
            if (a > 0.84f) v += 3.4f * Math.Min(1, (a - 0.84f) / 0.05f);
            return Math.Max(0.05f, v);
        }

        float Lit(Ray s, float x, float y, float z, float lx, float ly, float lz)
        {
            s.Ox = x; s.Oy = y; s.Oz = z; s.Dx = lx; s.Dy = ly; s.Dz = lz; s.T = float.MaxValue;
            Trace(s, true);
            if (s.Tri != -1) return 0;
            if (see == null) return 1;
            s.Luck = 0;
            s.T = float.MaxValue;
            Trace(s, true);
            s.Luck = 1;
            return s.Tri == -1 ? 1 : 1 - 0.7f * see[s.Tri];
        }

        void Bounce(Ray b, Ray s, float sx, float sy, float sz, float[] to, float much)
        {
            Surface(b);
            float x = b.X, y = b.Y, z = b.Z, eps = far * 1e-4f;
            float c = b.Nx * sx + b.Ny * sy + b.Nz * sz, e = 0.5f * Sky;
            if (c > 0) e += Sun * c * Lit(s, x + b.Nx * eps, y + b.Ny * eps, z + b.Nz * eps, sx, sy, sz);
            to[0] += b.Ar * e * much; to[1] += b.Ag * e * much; to[2] += b.Ab * e * much;
        }

        float far;

        void Sample(Ray r, Ray s, int i, float[] sum)
        {
            if (see == null) { Shade(r, s, i, sum); return; }
            float ox = r.Ox, oy = r.Oy, oz = r.Oz, dx = r.Dx, dy = r.Dy, dz = r.Dz;
            r.T = float.MaxValue;
            r.Luck = 0;
            Trace(r, false);
            Ground(r);
            float film = r.Tri < 0 ? 1 : see[r.Tri];
            int front = r.Tri < 0 ? -1 : of[r.Tri];
            r.Luck = 1;
            r.Ox = ox; r.Oy = oy; r.Oz = oz; r.Dx = dx; r.Dy = dy; r.Dz = dz;
            if (film >= 1) { Shade(r, s, i, sum); return; }
            float[] one = r.One, two = r.Two;
            Array.Clear(one, 0, Kept);
            Array.Clear(two, 0, Kept);
            r.Luck = 0;
            r.Past = front;
            Shade(r, s, i, one);
            r.Ox = ox; r.Oy = oy; r.Oz = oz; r.Dx = dx; r.Dy = dy; r.Dz = dz;
            r.Luck = 0;
            Shade(r, s, i, two);
            r.Luck = 1;
            for (int k = 3; k < Kept; k++) one[k] = one[k] * (1 - film) + two[k] * film;
            for (int k = 0; k < 3; k++) one[k] = one[10 + k] / Math.Max(0.02f, one[3 + k]);
            float way = (float)Math.Sqrt(one[6] * one[6] + one[7] * one[7] + one[8] * one[8]);
            if (way > 0.05f) for (int k = 6; k < 9; k++) one[k] /= way;
            for (int k = 0; k < Kept; k++) sum[k] += one[k];
        }

        void Shade(Ray r, Ray s, int i, float[] sum)
        {
            uint seed = r.Seed;
            r.T = float.MaxValue;
            Trace(r, false);
            Ground(r);
            float film = see == null || r.Tri < 0 || r.Past >= 0 ? 1 : see[r.Tri];
            r.Luck = 1;
            r.Past = -1;
            if (r.Tri == -1)
            {
                float v = 0.92f * (Sun * key[2] * 0.62f + Sky);
                for (int k = 0; k < 3; k++) { sum[k] += v; sum[3 + k] += ground[k]; sum[10 + k] += v * ground[k]; }
                sum[8] += 1; sum[9] += back == float.MaxValue ? far * 9 : back;
                return;
            }
            Surface(r);
            float x = r.X, y = r.Y, z = r.Z, nx = r.Nx, ny = r.Ny, nz = r.Nz, ar = r.Ar, ag = r.Ag, ab = r.Ab, dx = r.Dx, dy = r.Dy, dz = r.Dz, deep = r.T;
            bool floor = r.Tri == -2;
            float eps = far * 1e-4f, px = x + nx * eps, py = y + ny * eps, pz = z + nz * eps;
            float u = Rnd(seed, i, 2), w = Rnd(seed, i, 3), rad = (float)Math.Sqrt(u) * (wall ? 0.075f : 0.1f), ang = 6.2831853f * w;
            float ux, uy, uz, vx, vy, vz;
            Across(key[0], key[1], key[2], out ux, out uy, out uz, out vx, out vy, out vz);
            float ca = (float)Math.Cos(ang) * rad, sa = (float)Math.Sin(ang) * rad, lx = key[0] + ux * ca + vx * sa, ly = key[1] + uy * ca + vy * sa, lz = key[2] + uz * ca + vz * sa, ll = 1 / (float)Math.Sqrt(lx * lx + ly * ly + lz * lz);
            lx *= ll; ly *= ll; lz *= ll;
            float cos = nx * lx + ny * ly + nz * lz, shine = 0;
            float[] e = r.Light;
            e[0] = e[1] = e[2] = 0;
            float view = Math.Max(0.02f, -(nx * dx + ny * dy + nz * dz)), fres = Math.Min(0.96f, (0.04f + 0.96f * (float)Math.Pow(1 - view, 5)) / film);
            float on = cos > 0 ? Lit(s, px, py, pz, lx, ly, lz) : 0;
            if (on > 0)
            {
                e[0] = e[1] = e[2] = Sun * cos * on;
                if (!floor)
                {
                    float hx = lx - dx, hy = ly - dy, hz = lz - dz, hl = 1 / (float)Math.Sqrt(hx * hx + hy * hy + hz * hz), nh = Math.Max(0, (nx * hx + ny * hy + nz * hz) * hl);
                    shine = on * Sun * cos * 0.04f * 2.1f * (float)Math.Pow(nh, 34) / film;
                }
            }
            u = Rnd(seed, i, 4); w = 6.2831853f * Rnd(seed, i, 5);
            Across(nx, ny, nz, out ux, out uy, out uz, out vx, out vy, out vz);
            rad = (float)Math.Sqrt(u); ca = (float)Math.Cos(w) * rad; sa = (float)Math.Sin(w) * rad;
            float up = (float)Math.Sqrt(Math.Max(0, 1 - u));
            r.Ox = px; r.Oy = py; r.Oz = pz; r.Dx = ux * ca + vx * sa + nx * up; r.Dy = uy * ca + vy * sa + ny * up; r.Dz = uz * ca + vz * sa + nz * up; r.T = float.MaxValue;
            Trace(r, false);
            Ground(r);
            if (r.Tri == -1) { float o = Sky * Math.Max(0.1f, Open(r.Dx, r.Dy, r.Dz)); e[0] += o; e[1] += o; e[2] += o; }
            else
            {
                float b0 = e[0], b1 = e[1], b2 = e[2], o = Sky * Math.Max(0.1f, Open(r.Dx, r.Dy, r.Dz));
                Bounce(r, s, lx, ly, lz, e, 0.85f);
                if (floor) { e[0] = Math.Min(e[0], b0 + o); e[1] = Math.Min(e[1], b1 + o); e[2] = Math.Min(e[2], b2 + o); }
            }
            float[] m = r.N;
            m[0] = m[1] = m[2] = 0;
            if (!floor)
            {
                float dn = 2 * (dx * nx + dy * ny + dz * nz), rx = dx - dn * nx, ry = dy - dn * ny, rz = dz - dn * nz;
                Across(rx, ry, rz, out ux, out uy, out uz, out vx, out vy, out vz);
                rad = 0.2f * (float)Math.Sqrt(Rnd(seed, i, 6)); w = 6.2831853f * Rnd(seed, i, 7);
                ca = (float)Math.Cos(w) * rad; sa = (float)Math.Sin(w) * rad;
                rx += ux * ca + vx * sa; ry += uy * ca + vy * sa; rz += uz * ca + vz * sa;
                float rl = 1 / (float)Math.Sqrt(rx * rx + ry * ry + rz * rz);
                r.Ox = px; r.Oy = py; r.Oz = pz; r.Dx = rx * rl; r.Dy = ry * rl; r.Dz = rz * rl; r.T = float.MaxValue;
                Trace(r, false);
                Ground(r);
                if (r.Tri == -1) m[0] = m[1] = m[2] = Room(r.Dx, r.Dy, r.Dz) * fres;
                else Bounce(r, s, lx, ly, lz, m, fres);
            }
            float keep = floor ? 1 : 1 - fres;
            float gr = Math.Max(0.02f, ar), gg = Math.Max(0.02f, ag), gb = Math.Max(0.02f, ab);
            float cr = Math.Min(6, e[0] * keep * ar + m[0] + shine), cg = Math.Min(6, e[1] * keep * ag + m[1] + shine), cb = Math.Min(6, e[2] * keep * ab + m[2] + shine);
            sum[0] += cr / gr; sum[1] += cg / gg; sum[2] += cb / gb;
            sum[10] += cr; sum[11] += cg; sum[12] += cb;
            sum[3] += gr; sum[4] += gg; sum[5] += gb;
            sum[6] += nx; sum[7] += ny; sum[8] += nz; sum[9] += deep;
        }

        static void Across(float x, float y, float z, out float ux, out float uy, out float uz, out float vx, out float vy, out float vz)
        {
            float s = z >= 0 ? 1 : -1, a = -1 / (s + z), b = x * y * a;
            ux = 1 + s * x * x * a; uy = s * b; uz = -s * x;
            vx = b; vy = s + y * y * a; vz = -y;
        }

        static double Reach(Vec3 look, Vec3 right, Vec3 up, List<Vec3> pts, double tan, double aspect, ref Vec3 aim)
        {
            double away = 0;
            foreach (Vec3 p in pts) away = Math.Max(away, (p - aim).Length);
            away = away / tan * 1.6;
            for (int round = 0; round < 14; round++)
            {
                double x0 = double.MaxValue, x1 = -double.MaxValue, y0 = double.MaxValue, y1 = -double.MaxValue;
                Vec3 eye = aim - look * away;
                foreach (Vec3 p in pts)
                {
                    Vec3 d = p - eye;
                    double z = Math.Max(1e-6, d.Dot(look)), x = d.Dot(right) / z / (tan * aspect), y = d.Dot(up) / z / tan;
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                }
                aim = aim + right * ((x0 + x1) / 2 * tan * aspect * away) + up * ((y0 + y1) / 2 * tan * away);
                double big = Math.Max((x1 - x0) / 2, (y1 - y0) / 2);
                away *= 1 + (big / 0.74 - 1) * 0.9;
            }
            return away;
        }

        static bool Carries(Box3 x, Box3 mine)
        {
            Vec3 a = x.Size, b = mine.Size, c = x.Center;
            return x.Min.Z < mine.Min.Z - 2 && x.Max.Z > mine.Min.Z - 1 && a.X < 1.5 * b.X && a.Y < 1.5 * b.Y && c.X > mine.Min.X && c.X < mine.Max.X && c.Y > mine.Min.Y && c.Y < mine.Max.Y;
        }

        static List<Vec3> Frame(List<PartBody> bodies, Box3 mine, double floor)
        {
            List<Vec3> pts = new List<Vec3>();
            Vec3 size = mine.Size, rim = size * 0.16 + new Vec3(1, 1, 1) * (0.05 * Math.Max(size.X, Math.Max(size.Y, size.Z)));
            double most = Math.Max(size.X, Math.Max(size.Y, size.Z));
            Vec3 lo = mine.Min - rim, hi = mine.Max + rim;
            foreach (PartBody b in bodies)
            {
                Box3 x = b.Mesh.Bounds;
                double[] s = { x.Size.X, x.Size.Y, x.Size.Z };
                Array.Sort(s);
                bool all = !b.Ghost || s[2] < 1.9 * most && s[2] < 6 * Math.Max(1e-6, s[1]);
                int step = Math.Max(1, b.Mesh.Vertices.Count / 4000);
                for (int i = 0; i < b.Mesh.Vertices.Count; i += step)
                {
                    Vec3 v = b.Mesh.Vertices[i];
                    if (!all) v = Vec3.Max(lo, Vec3.Min(hi, v));
                    pts.Add(v.Z < floor ? new Vec3(v.X, v.Y, floor) : v);
                }
            }
            return pts;
        }

        internal static int Back(List<PartBody> bodies)
        {
            List<PartBody> own = bodies.FindAll(delegate(PartBody b) { return !b.Ghost; });
            if (own.Count == 0) own = bodies;
            Vec3 lo = own[0].Mesh.Bounds.Min, hi = own[0].Mesh.Bounds.Max;
            foreach (PartBody b in own) { lo = Vec3.Min(lo, b.Mesh.Bounds.Min); hi = Vec3.Max(hi, b.Mesh.Bounds.Max); }
            double[] on = new double[6];
            foreach (PartBody b in own)
                foreach (int[] t in b.Mesh.Triangles)
                {
                    Vec3 p = b.Mesh.Vertices[t[0]], q = b.Mesh.Vertices[t[1]], r = b.Mesh.Vertices[t[2]], c = (q - p).Cross(r - p);
                    for (int k = 0; k < 3; k++)
                    {
                        double n = c[k] / 2;
                        if (Math.Abs(n) < 0.49 * c.Length) continue;
                        if (n > 0 && Math.Min(p[k], Math.Min(q[k], r[k])) > hi[k] - 0.15) on[2 * k] += n;
                        if (n < 0 && Math.Max(p[k], Math.Max(q[k], r[k])) < lo[k] + 0.15) on[2 * k + 1] -= n;
                    }
                }
            Vec3 s = hi - lo;
            double[] face = { s.Y * s.Z, s.X * s.Z, s.X * s.Y };
            for (int i = 0; i < 6; i++) on[i] /= Math.Max(1e-6, face[i / 2]);
            if (on[2] >= 0.12) return 2;
            int best = 2;
            foreach (int i in new[] { 5, 4, 3, 1, 0 }) if (on[i] >= 0.3 && on[i] > 1.2 * on[best]) best = i;
            return best;
        }

        internal static Mesh Hung(Mesh from, int back)
        {
            Mesh m = new Mesh();
            foreach (Vec3 v in from.Vertices) m.Vertices.Add(Hung(v, back));
            m.Triangles.AddRange(from.Triangles);
            m.Colors.AddRange(from.Colors);
            return m;
        }

        static Vec3 Hung(Vec3 p, int back)
        {
            return back == 5 ? new Vec3(p.X, -p.Z, p.Y) : back == 4 ? new Vec3(-p.X, p.Z, p.Y) : back == 3 ? new Vec3(-p.X, -p.Y, p.Z) : back == 1 ? new Vec3(p.Y, -p.X, p.Z) : back == 0 ? new Vec3(-p.Y, p.X, p.Z) : p;
        }

        public static Bitmap Of(List<PartBody> bodies, Place place, Vec3? from, int most, double seconds, Func<bool> stop)
        {
            int back = place.Wall ? Back(bodies) : 2;
            if (back != 2)
            {
                bodies = bodies.ConvertAll(delegate(PartBody b) { return new PartBody { Name = b.Name, Kin = b.Kin, Ghost = b.Ghost, Soft = b.Soft, Tint = b.Tint, Mesh = Hung(b.Mesh, back) }; });
                if (from != null) from = Hung(from.Value, back);
            }
            ModelPhoto p = new ModelPhoto(bodies, place);
            List<PartBody> own = bodies.FindAll(delegate(PartBody b) { return !b.Ghost; });
            if (own.Count == 0) own = bodies;
            Box3 mine = own[0].Mesh.Bounds;
            foreach (PartBody b in own) { Box3 x = b.Mesh.Bounds; mine = new Box3(Vec3.Min(mine.Min, x.Min), Vec3.Max(mine.Max, x.Max)); }
            Vec3 dir = from ?? (place.Wall ? new Vec3(-0.5, -1, 0.3) : new Vec3(-0.62, -1, 0.62));
            if (place.Wall && dir.Y > -0.25) dir = new Vec3(dir.X, -Math.Max(0.4, Math.Abs(dir.X) * 0.5), dir.Z);
            if (!place.Wall && dir.Z < 0.12) dir = new Vec3(dir.X, dir.Y, 0.12 * Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y));
            Vec3 look = dir.Normalized * -1, right = look.Cross(new Vec3(0, 0, 1));
            right = right.Length < 1e-6 ? new Vec3(1, 0, 0) : right.Normalized;
            Vec3 up = right.Cross(look).Normalized;
            List<Vec3> pts = Frame(bodies, mine, place.Wall ? double.MinValue : p.planeAt);
            double x0 = double.MaxValue, x1 = -double.MaxValue, y0 = double.MaxValue, y1 = -double.MaxValue;
            foreach (Vec3 q in pts) { double a = q.Dot(right), b = q.Dot(up); x0 = Math.Min(x0, a); x1 = Math.Max(x1, a); y0 = Math.Min(y0, b); y1 = Math.Max(y1, b); }
            double shape = Math.Max(0.8, Math.Min(1.5, (x1 - x0) / Math.Max(1e-6, y1 - y0)));
            int w = shape >= 1 ? most : (int)(most * shape), h = shape >= 1 ? (int)(most / shape) : most;
            w -= w % 2; h -= h % 2;
            double tan = Math.Tan(13 * Math.PI / 180);
            Vec3 aim = (mine.Min + mine.Max) * 0.5;
            double away = Reach(look, right, up, pts, tan, w / (double)h, ref aim);
            if (place.Wide > 0)
            {
                double ax = double.MaxValue, bx = -double.MaxValue, ay = double.MaxValue, by = -double.MaxValue, wide = place.Wide, ratio = 1.5;
                foreach (PartBody b in own)
                    foreach (Vec3 v in b.Mesh.Vertices) { double q = v.Dot(right), r = v.Dot(up); ax = Math.Min(ax, q); bx = Math.Max(bx, q); ay = Math.Min(ay, r); by = Math.Max(by, r); }
                double high = (by - ay) * 1.22;
                if (wide >= bx - ax && wide / ratio < high)
                {
                    ratio = Math.Max(0.8, wide / high);
                    wide = Math.Max(wide, high * ratio);
                }
                w = ratio >= 1 ? most : (int)(most * ratio);
                h = ratio >= 1 ? (int)(most / ratio) : most;
                w -= w % 2; h -= h % 2;
                away = wide / 2 / (tan * w / h);
            }
            aim = aim + (place.Wall ? right * (0.03 * away * tan) : new Vec3(0, 0, 0)) - up * (0.03 * away * tan);
            Vec3 eye = aim - look * away;
            p.far = (float)(away * tan);
            p.Light(place, own, bodies, eye, look, right, up, tan, w / (double)h);
            return p.Draw(w, h, eye, look, right * (tan * w / h), up * tan, seconds, stop);
        }

        void Light(Place place, List<PartBody> own, List<PartBody> bodies, Vec3 eye, Vec3 look, Vec3 right, Vec3 up, double tan, double shape)
        {
            Vec3 now = new Vec3(key[0], key[1], key[2]), front = new Vec3(-look.X, -look.Y, 0);
            front = front.Length < 0.05 ? new Vec3(0, -1, 0) : front.Normalized;
            Vec3 side = new Vec3(right.X, right.Y, 0).Normalized;
            if (place.Lamp)
            {
                Vec3 to = side * (place.Side * 0.8) + front * (place.Front * 0.75) + new Vec3(0, 0, 0.72);
                if (wall && to.Y > -0.35) to = new Vec3(to.X, -0.35, to.Z);
                Set(key, to.Normalized);
                Set(window, (to + new Vec3(0, 0, -0.3)).Normalized);
                return;
            }
            Ray r = new Ray(), s = new Ray();
            List<float[]> spots = new List<float[]>();
            int all = 0, mineFrom = 0;
            bool[] ours = new bool[nt];
            foreach (PartBody b in bodies) { int n = b.Mesh.Triangles.Count; if (own.Contains(b)) for (int i = 0; i < n; i++) ours[mineFrom + i] = true; mineFrom += n; }
            const int across = 90;
            int down = Math.Max(20, (int)(across / shape));
            for (int y = 0; y < down; y++)
                for (int x = 0; x < across; x++)
                {
                    Vec3 d = (look + right * (tan * shape * (2 * (x + 0.5) / across - 1)) + up * (tan * (1 - 2 * (y + 0.5) / down))).Normalized;
                    r.Ox = (float)eye.X; r.Oy = (float)eye.Y; r.Oz = (float)eye.Z; r.Dx = (float)d.X; r.Dy = (float)d.Y; r.Dz = (float)d.Z; r.T = float.MaxValue;
                    Trace(r, false);
                    Ground(r);
                    if (r.Tri < 0 || !ours[order[r.Tri]]) continue;
                    all++;
                    Surface(r);
                    spots.Add(new[] { r.X, r.Y, r.Z, r.Nx, r.Ny, r.Nz });
                }
            if (all < 12) return;
            double usual = Lights(spots, s, now), best = usual * 1.35 + 0.05;
            Vec3 pick = now;
            bool moved = false;
            foreach (double turn in new[] { -0.75, 0.75, -1.25, 1.25, -0.2, 0.2 })
                foreach (double high in new[] { 1.1, 0.62, 0.34 })
                {
                    Vec3 to = (front * Math.Cos(turn) + side * Math.Sin(turn) + new Vec3(0, 0, high)).Normalized;
                    if (wall && to.Y > -0.3) continue;
                    double got = Lights(spots, s, to) * (Math.Abs(turn) < 0.3 ? 0.8 : 1);
                    if (got > best) { best = got; pick = to; moved = true; }
                }
            if (!moved) return;
            Set(key, pick);
            Set(window, (pick + side * 0.4 + new Vec3(0, 0, -0.1)).Normalized);
        }

        double Lights(List<float[]> spots, Ray s, Vec3 to)
        {
            float lx = (float)to.X, ly = (float)to.Y, lz = (float)to.Z, eps = far * 2e-3f;
            double sum = 0;
            foreach (float[] p in spots)
            {
                float c = p[3] * lx + p[4] * ly + p[5] * lz;
                if (c > 0 && Lit(s, p[0] + p[3] * eps, p[1] + p[4] * eps, p[2] + p[5] * eps, lx, ly, lz) > 0) sum += Math.Sqrt(c);
            }
            return sum / spots.Count;
        }

        Bitmap Draw(int w, int h, Vec3 eye, Vec3 look, Vec3 right, Vec3 up, double seconds, Func<bool> stop)
        {
            float[] sum = new float[w * h * Kept], lum = new float[w * h * 2];
            int[] count = new int[w * h];
            Stopwatch clock = Stopwatch.StartNew();
            int cores = Math.Max(1, Environment.ProcessorCount - 1);
            ParallelOptions busy = new ParallelOptions { MaxDegreeOfParallelism = cores };
            bool[] more = new bool[w * h];
            for (int i = 0; i < more.Length; i++) more[i] = true;
            int[] rounds = { 6, 10, 16, 32 };
            for (int pass = 0; pass < rounds.Length; pass++)
            {
                if (pass > 1 && clock.Elapsed.TotalSeconds > seconds * (pass == 2 ? 0.45 : 0.5)) break;
                int n = rounds[pass];
                Parallel.For(0, (h + 7) / 8, busy, delegate { return new[] { new Ray(), new Ray() }; }, delegate(int band, ParallelLoopState state, Ray[] own)
                {
                    if (stop != null && stop() || pass > 1 && clock.Elapsed.TotalSeconds > seconds) { state.Stop(); return own; }
                    float[] one = new float[Kept];
                    for (int y = band * 8; y < Math.Min(h, band * 8 + 8); y++)
                        for (int x = 0; x < w; x++)
                        {
                            int i = y * w + x;
                            if (!more[i]) continue;
                            uint seed = Mix((uint)(x * 73856093) ^ (uint)(y * 19349663));
                            for (int k = 0; k < n; k++)
                            {
                                int s = count[i];
                                float jx = Rnd(seed, s, 0), jy = Rnd(seed, s, 1);
                                double a = 2 * (x + jx) / w - 1, b = 1 - 2 * (y + jy) / h;
                                Vec3 d = (look + right * a + up * b).Normalized;
                                Ray r = own[0];
                                r.Seed = seed;
                                r.Ox = (float)eye.X; r.Oy = (float)eye.Y; r.Oz = (float)eye.Z; r.Dx = (float)d.X; r.Dy = (float)d.Y; r.Dz = (float)d.Z;
                                Array.Clear(one, 0, Kept);
                                Sample(r, own[1], s, one);
                                for (int c = 0; c < Kept; c++) sum[i * Kept + c] += one[c];
                                float v = one[10] * 0.3f + one[11] * 0.6f + one[12] * 0.1f;
                                lum[i * 2] += v; lum[i * 2 + 1] += v * v;
                                count[i] = s + 1;
                            }
                        }
                    return own;
                }, delegate(Ray[] own) { });
                if (stop != null && stop()) return null;
                if (pass == rounds.Length - 1) break;
                float limit = pass == 0 ? 0 : pass == 1 ? 0.02f : 0.03f;
                for (int i = 0; i < more.Length; i++)
                {
                    float n1 = count[i], m = lum[i * 2] / n1, var = Math.Max(0, lum[i * 2 + 1] / n1 - m * m) / n1;
                    more[i] = Math.Sqrt(var) / (0.12f + m) > limit;
                }
            }
            return Develop(w, h, sum, count, lum, Kept);
        }

        Bitmap Develop(int w, int h, float[] sum, int[] count, float[] lum, int kept)
        {
            float[] light = new float[w * h * 3], tone = new float[w * h * 3], normal = new float[w * h * 4], full = new float[w * h * 3];
            for (int i = 0; i < w * h; i++)
            {
                float n = 1f / Math.Max(1, count[i]);
                for (int k = 0; k < 3; k++) { light[i * 3 + k] = sum[i * kept + k] * n; tone[i * 3 + k] = sum[i * kept + 3 + k] * n; full[i * 3 + k] = sum[i * kept + 10 + k] * n; }
                for (int k = 0; k < 4; k++) normal[i * 4 + k] = sum[i * kept + 6 + k] * n;
            }
            float[] raw = light, doubt = Doubt(w, h, lum, count, tone);
            light = Lone(w, h, light, tone, normal);
            for (int step = 1; step <= 4; step *= 2) light = Calm(w, h, light, tone, normal, doubt, step);
            float flatCos = wall ? -key[1] : key[2], level = 1.02f / (Sun * Math.Max(0.5f, flatCos) + Sky * 0.86f);
            level *= Lift(full, level);
            Bitmap b = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            byte[] row = new byte[d.Stride];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 3;
                    float r = Math.Max(0, full[i] + (light[i] - raw[i]) * tone[i]) * level, g = Math.Max(0, full[i + 1] + (light[i + 1] - raw[i + 1]) * tone[i + 1]) * level, l = Math.Max(0, full[i + 2] + (light[i + 2] - raw[i + 2]) * tone[i + 2]) * level;
                    float peak = Math.Max(r, Math.Max(g, l));
                    const float start = 0.76f;
                    if (peak > start)
                    {
                        float room = 1 - start, now = 1 - room * room / (peak + room - start), keep = now / peak, fade = 1 - 1 / (0.15f * (peak - now) + 1);
                        r = r * keep * (1 - fade) + now * fade; g = g * keep * (1 - fade) + now * fade; l = l * keep * (1 - fade) + now * fade;
                    }
                    float even = Grid[(y & 7) * 8 + (x & 7)] / 64f - 0.4921875f;
                    row[x * 3 + 2] = Byte(r, even); row[x * 3 + 1] = Byte(g, even); row[x * 3] = Byte(l, even);
                }
                Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row.Length);
            }
            b.UnlockBits(d);
            return b;
        }

        static readonly byte[] Grid = { 0, 32, 8, 40, 2, 34, 10, 42, 48, 16, 56, 24, 50, 18, 58, 26, 12, 44, 4, 36, 14, 46, 6, 38, 60, 28, 52, 20, 62, 30, 54, 22, 3, 35, 11, 43, 1, 33, 9, 41, 51, 19, 59, 27, 49, 17, 57, 25, 15, 47, 7, 39, 13, 45, 5, 37, 63, 31, 55, 23, 61, 29, 53, 21 };

        static byte Byte(float v, float shift = 0)
        {
            double c = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(c * 255 + shift)));
        }

        static float Lift(float[] full, float level)
        {
            int[] many = new int[256];
            int all = 0;
            for (int i = 0; i + 2 < full.Length; i += 3, all++) many[Byte((full[i] * 0.2126f + full[i + 1] * 0.7152f + full[i + 2] * 0.0722f) * level)]++;
            int seen = 0, at = 255;
            while (at > 0 && (seen += many[at]) < all * 0.08) at--;
            double bright = Linear(at), wanted = 0.3;
            return bright >= wanted ? 1 : (float)Math.Min(2.6, Math.Pow(wanted / Math.Max(0.004, bright), 0.62));
        }

        static float[] Doubt(int w, int h, float[] lum, int[] count, float[] tone)
        {
            float[] v = new float[w * h], to = new float[w * h];
            for (int i = 0; i < v.Length; i++)
            {
                float n = Math.Max(1, count[i]), m = lum[i * 2] / n, t = Math.Max(0.02f, tone[i * 3] * 0.3f + tone[i * 3 + 1] * 0.6f + tone[i * 3 + 2] * 0.1f);
                v[i] = Math.Max(0, lum[i * 2 + 1] / n - m * m) / n / (t * t) * 9;
            }
            Parallel.For(0, h, delegate(int y)
            {
                for (int x = 0; x < w; x++)
                {
                    float s = 0;
                    int n = 0;
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (y + dy >= 0 && y + dy < h && x + dx >= 0 && x + dx < w) { s += v[(y + dy) * w + x + dx]; n++; }
                    to[y * w + x] = (float)Math.Sqrt(s / n);
                }
            });
            return to;
        }

        static bool Alike(float[] tone, float[] normal, int i, int j)
        {
            int a = i * 3, c = j * 3, n = i * 4, m = j * 4;
            if (normal[n] * normal[m] + normal[n + 1] * normal[m + 1] + normal[n + 2] * normal[m + 2] < 0.94f) return false;
            if (Math.Abs(tone[a] - tone[c]) + Math.Abs(tone[a + 1] - tone[c + 1]) + Math.Abs(tone[a + 2] - tone[c + 2]) > 0.02f) return false;
            return Math.Abs(normal[n + 3] - normal[m + 3]) < 0.02f * Math.Max(1e-6f, normal[n + 3]);
        }

        static float[] Lone(int w, int h, float[] src, float[] tone, float[] normal)
        {
            float[] to = (float[])src.Clone();
            Parallel.For(0, h, delegate() { return new List<KeyValuePair<float, int>>(9); }, delegate(int y, ParallelLoopState state, List<KeyValuePair<float, int>> near)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    near.Clear();
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int yy = y + dy, xx = x + dx, j = yy * w + xx;
                            if (dx == 0 && dy == 0 || yy < 0 || yy >= h || xx < 0 || xx >= w || !Alike(tone, normal, i, j)) continue;
                            near.Add(new KeyValuePair<float, int>(src[j * 3] + src[j * 3 + 1] + src[j * 3 + 2], j));
                        }
                    if (near.Count < 5) continue;
                    near.Sort(delegate(KeyValuePair<float, int> a, KeyValuePair<float, int> b) { return a.Key.CompareTo(b.Key); });
                    float here = src[i * 3] + src[i * 3 + 1] + src[i * 3 + 2], low = near[1].Key, high = near[near.Count - 2].Key;
                    if (here >= low * 0.92f && here <= high * 1.08f) continue;
                    int m = near[near.Count / 2].Value;
                    for (int k = 0; k < 3; k++) to[i * 3 + k] = src[m * 3 + k];
                }
                return near;
            }, delegate(List<KeyValuePair<float, int>> near) { });
            return to;
        }

        static float[] Calm(int w, int h, float[] src, float[] tone, float[] normal, float[] doubt, int step)
        {
            float[] to = new float[src.Length];
            float[] weight = { 0.375f, 0.25f, 0.0625f };
            Parallel.For(0, h, delegate(int y)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, a = i * 3, n = i * 4;
                    float r = 0, g = 0, b = 0, all = 0, here = src[a] + src[a + 1] + src[a + 2], loose = 0.16f / step * (here + 0.25f) + 2.2f * doubt[i] / step;
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int yy = y + dy * step;
                        if (yy < 0 || yy >= h) continue;
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int xx = x + dx * step;
                            if (xx < 0 || xx >= w) continue;
                            int j = yy * w + xx, c = j * 3, m = j * 4;
                            float dot = normal[n] * normal[m] + normal[n + 1] * normal[m + 1] + normal[n + 2] * normal[m + 2];
                            if (dot < 0.96f) continue;
                            float gone = Math.Abs(tone[a] - tone[c]) + Math.Abs(tone[a + 1] - tone[c + 1]) + Math.Abs(tone[a + 2] - tone[c + 2]);
                            if (gone > 0.02f) continue;
                            float deep = Math.Abs(normal[n + 3] - normal[m + 3]) / (0.004f * step * Math.Max(1, Math.Abs(dx) + Math.Abs(dy)) * Math.Max(1e-6f, normal[n + 3]));
                            if (deep > 1) continue;
                            float off = (src[c] + src[c + 1] + src[c + 2] - here) / loose, k = weight[Math.Abs(dx)] * weight[Math.Abs(dy)] / (1 + off * off * off * off);
                            r += src[c] * k; g += src[c + 1] * k; b += src[c + 2] * k; all += k;
                        }
                    }
                    if (all <= 0) { to[a] = src[a]; to[a + 1] = src[a + 1]; to[a + 2] = src[a + 2]; continue; }
                    to[a] = r / all; to[a + 1] = g / all; to[a + 2] = b / all;
                }
            });
            return to;
        }
    }
}
