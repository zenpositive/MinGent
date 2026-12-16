using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Smooth3D
    {
        public const int Budget = 4000000;

        public static Solid Run(Solid solid, double r, bool bottom, out string warning)
        {
            warning = null;
            if (solid == null || solid.IsEmpty || r <= 0) return solid;
            Mesh mesh = solid.ToMesh();
            if (mesh.Triangles.Count == 0) return solid;
            int color = mesh.Colors != null && mesh.Colors.Count > 0 ? mesh.Colors[0] : 0;
            Box3 box = solid.Bounds;
            Vec3 size = box.Size;
            double h = Math.Max(r / 6, Math.Pow((size.X + 2 * r) * (size.Y + 2 * r) * (size.Z + 2 * r) / Budget, 1.0 / 3));
            double pad = r + 3 * h;
            Field g = new Field();
            g.H = h;
            g.Ox = box.Min.X - pad;
            g.Oy = box.Min.Y - pad;
            g.Oz = box.Min.Z - pad;
            g.Nx = (int)Math.Ceiling((size.X + 2 * pad) / h) + 1;
            g.Ny = (int)Math.Ceiling((size.Y + 2 * pad) / h) + 1;
            g.Nz = (int)Math.Ceiling((size.Z + 2 * pad) / h) + 1;
            g.Alloc();

            bool[] inside = Occupancy(g, mesh);
            double floor = box.Min.Z;
            if (!bottom)
            {
                int k0 = Math.Max(0, (int)Math.Ceiling((floor - g.Oz) / h));
                for (int j = 0; j < g.Ny; j++)
                    for (int i = 0; i < g.Nx; i++)
                    {
                        bool v = inside[g.At(i, j, Math.Min(k0, g.Nz - 1))];
                        for (int k = 0; k < k0; k++) inside[g.At(i, j, k)] = v;
                    }
                Mesh ext = Extended(mesh, floor - pad - h);
                if (ext != null) mesh = ext;
            }

            g.Reset();
            SurfaceSeeds(g, mesh);
            g.Spread();
            int n = g.Nx * g.Ny * g.Nz;
            float[] f = new float[n];
            for (int i = 0; i < n; i++)
            {
                float d = g.D2[i] >= float.MaxValue ? 1e9f : (float)Math.Sqrt(g.D2[i]);
                f[i] = inside[i] ? -d : d;
            }

            g.Reset();
            g.LevelSeeds(f, (float)-r);
            g.Spread();
            long deep = 0, solidCount = 0;
            float[] o = new float[n];
            for (int i = 0; i < n; i++)
            {
                float d = g.D2[i] >= float.MaxValue ? 1e9f : (float)Math.Sqrt(g.D2[i]);
                o[i] = (f[i] <= -r ? -d : d) - (float)r;
                if (f[i] < 0) solidCount++;
                if (f[i] < -0.75 * r && o[i] > 0) deep++;
            }

            g.Reset();
            g.LevelSeeds(o, (float)r);
            g.Spread();
            for (int i = 0; i < n; i++)
            {
                float d = g.D2[i] >= float.MaxValue ? 1e9f : (float)Math.Sqrt(g.D2[i]);
                f[i] = (float)r + (o[i] >= r ? d : -d);
            }
            if (!bottom)
                for (int k = 0; k < g.Nz; k++)
                {
                    float cut = (float)(floor - 2 * h - (g.Oz + k * h));
                    if (cut <= 0) break;
                    for (int j = 0; j < g.Ny; j++)
                        for (int i = 0; i < g.Nx; i++)
                        {
                            int at = g.At(i, j, k);
                            if (f[at] < cut) f[at] = cut;
                        }
                }

            Mesh result = Contour(g, f);
            if (result.Triangles.Count == 0)
            {
                warning = "smooth(" + Fmt(r) + ") rounded the whole part away; use a smaller radius";
                return Solid.Empty;
            }
            Simplify(result, 0.02 * h);
            if (deep > Math.Max(50, solidCount / 500))
                warning = "smooth(" + Fmt(r) + ") rounded away parts thinner than " + Fmt(2 * r) + " mm; use a smaller radius to keep them";
            result.Colors = new List<int>(result.Triangles.Count);
            for (int i = 0; i < result.Triangles.Count; i++) result.Colors.Add(color);
            Solid done = Solid.FromMesh(result);
            if (!bottom)
            {
                double w = size.X + 4 * pad, d = size.Y + 4 * pad;
                done = done.Difference(Solid.Cube(w, d, 4 * pad).Translate(box.Min.X - 2 * pad, box.Min.Y - 2 * pad, floor - 4 * pad));
            }
            return KeepParts(solid, done, 2 * r + 2 * h);
        }

        static Solid KeepParts(Solid from, Solid to, double reach)
        {
            bool any = false;
            foreach (CsgPolygon p in from.Polys) if (p.Part != 0) { any = true; break; }
            if (!any) return to;
            double cell = Math.Max(reach, 1e-3);
            Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
            List<Vec3[]> tris = new List<Vec3[]>();
            List<int> parts = new List<int>();
            foreach (CsgPolygon p in from.Polys)
                for (int i = 1; i + 1 < p.V.Count; i++)
                {
                    Vec3[] t = { p.V[0], p.V[i], p.V[i + 1] };
                    int id = tris.Count;
                    tris.Add(t);
                    parts.Add(p.Part);
                    Vec3 lo = Vec3.Min(t[0], Vec3.Min(t[1], t[2])), hi = Vec3.Max(t[0], Vec3.Max(t[1], t[2]));
                    for (long x = (long)Math.Floor(lo.X / cell); x <= (long)Math.Floor(hi.X / cell); x++)
                        for (long y = (long)Math.Floor(lo.Y / cell); y <= (long)Math.Floor(hi.Y / cell); y++)
                            for (long z = (long)Math.Floor(lo.Z / cell); z <= (long)Math.Floor(hi.Z / cell); z++)
                            {
                                long key = (x * 73856093L) ^ (y * 19349663L) ^ (z * 83492791L);
                                List<int> l;
                                if (!grid.TryGetValue(key, out l)) grid[key] = l = new List<int>();
                                l.Add(id);
                            }
                }
            List<CsgPolygon> res = new List<CsgPolygon>(to.Polys.Count);
            foreach (CsgPolygon p in to.Polys)
            {
                Vec3 c = new Vec3(0, 0, 0);
                foreach (Vec3 v in p.V) c = c + v;
                c = c * (1.0 / p.V.Count);
                long cx = (long)Math.Floor(c.X / cell), cy = (long)Math.Floor(c.Y / cell), cz = (long)Math.Floor(c.Z / cell);
                double best = double.MaxValue;
                int part = 0;
                for (long x = cx - 1; x <= cx + 1; x++)
                    for (long y = cy - 1; y <= cy + 1; y++)
                        for (long z = cz - 1; z <= cz + 1; z++)
                        {
                            List<int> l;
                            if (!grid.TryGetValue((x * 73856093L) ^ (y * 19349663L) ^ (z * 83492791L), out l)) continue;
                            foreach (int id in l)
                            {
                                Vec3[] t = tris[id];
                                double d = (Closest(c, t[0], t[1], t[2]) - c).Length;
                                if (d < best) { best = d; part = parts[id]; }
                            }
                        }
                res.Add(new CsgPolygon(p.V, p.P, p.Color) { Part = part });
            }
            return new Solid(res);
        }

        static string Fmt(double v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

        static Mesh Extended(Mesh mesh, double zLow)
        {
            Mesh m = new Mesh();
            m.Vertices.AddRange(mesh.Vertices);
            double floor = double.MaxValue;
            foreach (Vec3 v in mesh.Vertices) floor = Math.Min(floor, v.Z);
            bool any = false;
            foreach (int[] t in mesh.Triangles)
            {
                Vec3 a = mesh.Vertices[t[0]], b = mesh.Vertices[t[1]], c = mesh.Vertices[t[2]];
                bool flat = Math.Abs(a.Z - floor) < 1e-6 && Math.Abs(b.Z - floor) < 1e-6 && Math.Abs(c.Z - floor) < 1e-6;
                Vec3 nrm = (b - a).Cross(c - a);
                if (flat && nrm.Z < 0)
                {
                    any = true;
                    int ia = m.Vertices.Count;
                    m.Vertices.Add(new Vec3(a.X, a.Y, zLow));
                    m.Vertices.Add(new Vec3(b.X, b.Y, zLow));
                    m.Vertices.Add(new Vec3(c.X, c.Y, zLow));
                    m.Triangles.Add(new[] { ia, ia + 1, ia + 2 });
                    continue;
                }
                m.Triangles.Add(t);
            }
            if (!any) return null;
            Dictionary<long, int> owner = new Dictionary<long, int>();
            foreach (int[] t in mesh.Triangles)
            {
                Vec3 a = mesh.Vertices[t[0]], b = mesh.Vertices[t[1]], c = mesh.Vertices[t[2]];
                bool flat = Math.Abs(a.Z - floor) < 1e-6 && Math.Abs(b.Z - floor) < 1e-6 && Math.Abs(c.Z - floor) < 1e-6;
                if (!flat || (b - a).Cross(c - a).Z >= 0) continue;
                for (int k = 0; k < 3; k++) owner[((long)t[k] << 32) | (uint)t[(k + 1) % 3]] = 1;
            }
            foreach (KeyValuePair<long, int> e in owner)
            {
                int u = (int)(e.Key >> 32), v = (int)(e.Key & 0xffffffff);
                if (owner.ContainsKey(((long)v << 32) | (uint)u)) continue;
                Vec3 pu = mesh.Vertices[u], pv = mesh.Vertices[v];
                int q = m.Vertices.Count;
                m.Vertices.Add(new Vec3(pu.X, pu.Y, zLow));
                m.Vertices.Add(new Vec3(pv.X, pv.Y, zLow));
                m.Triangles.Add(new[] { u, v, q + 1 });
                m.Triangles.Add(new[] { u, q + 1, q });
            }
            return m;
        }

        sealed class Field
        {
            public int Nx, Ny, Nz;
            public double Ox, Oy, Oz, H;
            public float[] D2, Sx, Sy, Sz;

            public int At(int i, int j, int k) { return (k * Ny + j) * Nx + i; }

            public void Alloc()
            {
                int n = Nx * Ny * Nz;
                D2 = new float[n];
                Sx = new float[n];
                Sy = new float[n];
                Sz = new float[n];
            }

            public void Reset()
            {
                for (int i = 0; i < D2.Length; i++) D2[i] = float.MaxValue;
            }

            public void Offer(int at, double px, double py, double pz, double qx, double qy, double qz)
            {
                double dx = px - qx, dy = py - qy, dz = pz - qz;
                float d = (float)(dx * dx + dy * dy + dz * dz);
                if (d < D2[at]) { D2[at] = d; Sx[at] = (float)qx; Sy[at] = (float)qy; Sz[at] = (float)qz; }
            }

            public void LevelSeeds(float[] f, float level)
            {
                for (int k = 0; k < Nz; k++)
                    for (int j = 0; j < Ny; j++)
                        for (int i = 0; i < Nx; i++)
                        {
                            int a = At(i, j, k);
                            bool ia = f[a] <= level;
                            double px = Ox + i * H, py = Oy + j * H, pz = Oz + k * H;
                            for (int axis = 0; axis < 3; axis++)
                            {
                                int b;
                                if (axis == 0) { if (i + 1 >= Nx) continue; b = a + 1; }
                                else if (axis == 1) { if (j + 1 >= Ny) continue; b = a + Nx; }
                                else { if (k + 1 >= Nz) continue; b = a + Nx * Ny; }
                                if ((f[b] <= level) == ia) continue;
                                double t = (level - f[a]) / (double)(f[b] - f[a]);
                                double qx = px + (axis == 0 ? t * H : 0), qy = py + (axis == 1 ? t * H : 0), qz = pz + (axis == 2 ? t * H : 0);
                                Offer(a, px, py, pz, qx, qy, qz);
                                Offer(b, px + (axis == 0 ? H : 0), py + (axis == 1 ? H : 0), pz + (axis == 2 ? H : 0), qx, qy, qz);
                            }
                        }
            }

            public void Spread()
            {
                int[] di = new int[13], dj = new int[13], dk = new int[13];
                int c = 0;
                for (int z = -1; z <= 1; z++)
                    for (int y = -1; y <= 1; y++)
                        for (int x = -1; x <= 1; x++)
                        {
                            if (z > 0 || (z == 0 && y > 0) || (z == 0 && y == 0 && x >= 0)) continue;
                            di[c] = x; dj[c] = y; dk[c] = z; c++;
                        }
                for (int pass = 0; pass < 2; pass++)
                {
                    Sweep(di, dj, dk, 1);
                    Sweep(di, dj, dk, -1);
                }
            }

            void Sweep(int[] di, int[] dj, int[] dk, int dir)
            {
                int[] off = new int[13];
                for (int q = 0; q < 13; q++) off[q] = dir * ((dk[q] * Ny + dj[q]) * Nx + di[q]);
                int k0 = dir > 0 ? 1 : Nz - 2, j0 = dir > 0 ? 1 : Ny - 2, i0 = dir > 0 ? 1 : Nx - 2;
                for (int k = k0; k >= 1 && k < Nz - 1; k += dir)
                {
                    double pz = Oz + k * H;
                    for (int j = j0; j >= 1 && j < Ny - 1; j += dir)
                    {
                        double py = Oy + j * H;
                        int row = (k * Ny + j) * Nx;
                        for (int i = i0; i >= 1 && i < Nx - 1; i += dir)
                        {
                            int a = row + i;
                            double px = Ox + i * H;
                            float best = D2[a];
                            for (int q = 0; q < 13; q++)
                            {
                                int b = a + off[q];
                                if (D2[b] >= best) continue;
                                double dx = px - Sx[b], dy = py - Sy[b], dz = pz - Sz[b];
                                float d = (float)(dx * dx + dy * dy + dz * dz);
                                if (d < best) { best = d; D2[a] = d; Sx[a] = Sx[b]; Sy[a] = Sy[b]; Sz[a] = Sz[b]; }
                            }
                        }
                    }
                }
            }
        }

        static bool[] Occupancy(Field g, Mesh mesh)
        {
            int n = g.Nx * g.Ny * g.Nz;
            bool[] inside = new bool[n];
            List<float>[] cols = new List<float>[g.Nx * g.Ny];
            double h = g.H, ex = h * 1.234567e-4, ey = h * 3.456789e-4;
            List<Vec3> vs = mesh.Vertices;
            foreach (int[] t in mesh.Triangles)
            {
                Vec3 a = vs[t[0]], b = vs[t[1]], c = vs[t[2]];
                double d = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                if (Math.Abs(d) < 1e-18) continue;
                int i0 = Math.Max(0, (int)Math.Ceiling((Math.Min(a.X, Math.Min(b.X, c.X)) - g.Ox - ex) / h));
                int i1 = Math.Min(g.Nx - 1, (int)Math.Floor((Math.Max(a.X, Math.Max(b.X, c.X)) - g.Ox - ex) / h));
                int j0 = Math.Max(0, (int)Math.Ceiling((Math.Min(a.Y, Math.Min(b.Y, c.Y)) - g.Oy - ey) / h));
                int j1 = Math.Min(g.Ny - 1, (int)Math.Floor((Math.Max(a.Y, Math.Max(b.Y, c.Y)) - g.Oy - ey) / h));
                for (int j = j0; j <= j1; j++)
                {
                    double y = g.Oy + j * h + ey;
                    for (int i = i0; i <= i1; i++)
                    {
                        double x = g.Ox + i * h + ex;
                        double u = ((b.X - x) * (c.Y - y) - (c.X - x) * (b.Y - y)) / d;
                        if (u < 0) continue;
                        double v = ((c.X - x) * (a.Y - y) - (a.X - x) * (c.Y - y)) / d;
                        if (v < 0 || u + v > 1) continue;
                        List<float> l = cols[j * g.Nx + i];
                        if (l == null) cols[j * g.Nx + i] = l = new List<float>();
                        l.Add((float)(u * a.Z + v * b.Z + (1 - u - v) * c.Z));
                    }
                }
            }
            for (int j = 0; j < g.Ny; j++)
                for (int i = 0; i < g.Nx; i++)
                {
                    List<float> l = cols[j * g.Nx + i];
                    if (l == null) continue;
                    if (l.Count % 2 == 1)
                    {
                        if (i > 0) for (int k = 0; k < g.Nz; k++) inside[g.At(i, j, k)] = inside[g.At(i - 1, j, k)];
                        continue;
                    }
                    l.Sort();
                    int at = 0;
                    for (int k = 0; k < g.Nz; k++)
                    {
                        double z = g.Oz + k * h;
                        while (at < l.Count && l[at] < z) at++;
                        inside[g.At(i, j, k)] = at % 2 == 1;
                    }
                }
            return inside;
        }

        static void SurfaceSeeds(Field g, Mesh mesh)
        {
            double h = g.H, band = 1.5 * h;
            List<Vec3> vs = mesh.Vertices;
            foreach (int[] t in mesh.Triangles)
            {
                Vec3 a = vs[t[0]], b = vs[t[1]], c = vs[t[2]];
                Vec3 nrm = (b - a).Cross(c - a);
                double len = nrm.Length;
                if (len < 1e-18) continue;
                nrm = nrm * (1 / len);
                int i0 = Math.Max(0, (int)Math.Ceiling((Math.Min(a.X, Math.Min(b.X, c.X)) - band - g.Ox) / h));
                int i1 = Math.Min(g.Nx - 1, (int)Math.Floor((Math.Max(a.X, Math.Max(b.X, c.X)) + band - g.Ox) / h));
                int j0 = Math.Max(0, (int)Math.Ceiling((Math.Min(a.Y, Math.Min(b.Y, c.Y)) - band - g.Oy) / h));
                int j1 = Math.Min(g.Ny - 1, (int)Math.Floor((Math.Max(a.Y, Math.Max(b.Y, c.Y)) + band - g.Oy) / h));
                int k0 = Math.Max(0, (int)Math.Ceiling((Math.Min(a.Z, Math.Min(b.Z, c.Z)) - band - g.Oz) / h));
                int k1 = Math.Min(g.Nz - 1, (int)Math.Floor((Math.Max(a.Z, Math.Max(b.Z, c.Z)) + band - g.Oz) / h));
                double w = nrm.Dot(a);
                for (int k = k0; k <= k1; k++)
                {
                    double z = g.Oz + k * h;
                    for (int j = j0; j <= j1; j++)
                    {
                        double y = g.Oy + j * h;
                        int lo = i0, hi = i1;
                        if (Math.Abs(nrm.X) > 1e-9)
                        {
                            double rest = nrm.Y * y + nrm.Z * z - w;
                            double xa = (-band - rest) / nrm.X, xb = (band - rest) / nrm.X;
                            if (xa > xb) { double s = xa; xa = xb; xb = s; }
                            lo = Math.Max(lo, (int)Math.Ceiling((xa - g.Ox) / h));
                            hi = Math.Min(hi, (int)Math.Floor((xb - g.Ox) / h));
                        }
                        else if (Math.Abs(nrm.Y * y + nrm.Z * z - w) > band) continue;
                        for (int i = lo; i <= hi; i++)
                        {
                            Vec3 p = new Vec3(g.Ox + i * h, y, z);
                            Vec3 q = Closest(p, a, b, c);
                            g.Offer(g.At(i, j, k), p.X, p.Y, p.Z, q.X, q.Y, q.Z);
                        }
                    }
                }
            }
        }

        internal static Vec3 ClosestPoint(Vec3 p, Vec3 a, Vec3 b, Vec3 c) { return Closest(p, a, b, c); }

        static Vec3 Closest(Vec3 p, Vec3 a, Vec3 b, Vec3 c)
        {
            Vec3 ab = b - a, ac = c - a, ap = p - a;
            double d1 = ab.Dot(ap), d2 = ac.Dot(ap);
            if (d1 <= 0 && d2 <= 0) return a;
            Vec3 bp = p - b;
            double d3 = ab.Dot(bp), d4 = ac.Dot(bp);
            if (d3 >= 0 && d4 <= d3) return b;
            double vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
            Vec3 cp = p - c;
            double d5 = ab.Dot(cp), d6 = ac.Dot(cp);
            if (d6 >= 0 && d5 <= d6) return c;
            double vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
            double va = d3 * d6 - d5 * d4;
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            double den = 1 / (va + vb + vc);
            return a + ab * (vb * den) + ac * (vc * den);
        }

        static Mesh Contour(Field g, float[] f)
        {
            Mesh m = new Mesh();
            int nx = g.Nx, ny = g.Ny, nz = g.Nz, cx = nx - 1, cy = ny - 1, cz = nz - 1;
            double h = g.H;
            float tiny = (float)(h * 1e-6);
            for (int i = 0; i < f.Length; i++) if (f[i] == 0) f[i] = tiny;
            int[] vid = new int[cx * cy * cz];
            double[] c = new double[8];
            for (int k = 0; k < cz; k++)
                for (int j = 0; j < cy; j++)
                    for (int i = 0; i < cx; i++)
                    {
                        int cell = (k * cy + j) * cx + i;
                        vid[cell] = -1;
                        int a = (k * ny + j) * nx + i, neg = 0;
                        for (int q = 0; q < 8; q++)
                        {
                            c[q] = f[a + ((q & 1) != 0 ? 1 : 0) + ((q & 2) != 0 ? nx : 0) + ((q & 4) != 0 ? nx * ny : 0)];
                            if (c[q] < 0) neg++;
                        }
                        if (neg == 0 || neg == 8) continue;
                        double su = 0, sv = 0, sw = 0;
                        int count = 0;
                        for (int q = 0; q < 8; q++)
                            for (int bit = 1; bit <= 4; bit <<= 1)
                            {
                                if ((q & bit) != 0) continue;
                                int r = q | bit;
                                if ((c[q] < 0) == (c[r] < 0)) continue;
                                double t = c[q] / (c[q] - c[r]);
                                double u = q & 1, v = (q >> 1) & 1, w = (q >> 2) & 1;
                                if (bit == 1) u = t; else if (bit == 2) v = t; else w = t;
                                su += u; sv += v; sw += w;
                                count++;
                            }
                        double pu = su / count, pv = sv / count, pw = sw / count;
                        for (int it = 0; it < 4; it++)
                        {
                            double fv = 0, gu = 0, gv = 0, gw = 0;
                            for (int q = 0; q < 8; q++)
                            {
                                double xu = (q & 1) != 0 ? pu : 1 - pu, xv = (q & 2) != 0 ? pv : 1 - pv, xw = (q & 4) != 0 ? pw : 1 - pw;
                                double du = (q & 1) != 0 ? 1 : -1, dv = (q & 2) != 0 ? 1 : -1, dw = (q & 4) != 0 ? 1 : -1;
                                fv += c[q] * xu * xv * xw;
                                gu += c[q] * du * xv * xw;
                                gv += c[q] * xu * dv * xw;
                                gw += c[q] * xu * xv * dw;
                            }
                            double gg = gu * gu + gv * gv + gw * gw;
                            if (gg < 1e-24) break;
                            double step = fv / gg;
                            pu = Math.Max(0, Math.Min(1, pu - step * gu));
                            pv = Math.Max(0, Math.Min(1, pv - step * gv));
                            pw = Math.Max(0, Math.Min(1, pw - step * gw));
                            if (Math.Abs(fv) < 1e-7 * h) break;
                        }
                        vid[cell] = m.Vertices.Count;
                        m.Vertices.Add(new Vec3(g.Ox + (i + pu) * h, g.Oy + (j + pv) * h, g.Oz + (k + pw) * h));
                    }
            for (int k = 1; k < cz; k++)
                for (int j = 1; j < cy; j++)
                    for (int i = 0; i < cx; i++)
                    {
                        int a = (k * ny + j) * nx + i;
                        float fa = f[a], fb = f[a + 1];
                        if ((fa < 0) == (fb < 0)) continue;
                        Quad(m, vid[((k - 1) * cy + j - 1) * cx + i], vid[((k - 1) * cy + j) * cx + i], vid[(k * cy + j) * cx + i], vid[(k * cy + j - 1) * cx + i], fa > 0);
                    }
            for (int k = 1; k < cz; k++)
                for (int j = 0; j < cy; j++)
                    for (int i = 1; i < cx; i++)
                    {
                        int a = (k * ny + j) * nx + i;
                        float fa = f[a], fb = f[a + nx];
                        if ((fa < 0) == (fb < 0)) continue;
                        Quad(m, vid[((k - 1) * cy + j) * cx + i - 1], vid[(k * cy + j) * cx + i - 1], vid[(k * cy + j) * cx + i], vid[((k - 1) * cy + j) * cx + i], fa > 0);
                    }
            for (int k = 0; k < cz; k++)
                for (int j = 1; j < cy; j++)
                    for (int i = 1; i < cx; i++)
                    {
                        int a = (k * ny + j) * nx + i;
                        float fa = f[a], fb = f[a + nx * ny];
                        if ((fa < 0) == (fb < 0)) continue;
                        Quad(m, vid[(k * cy + j - 1) * cx + i - 1], vid[(k * cy + j - 1) * cx + i], vid[(k * cy + j) * cx + i], vid[(k * cy + j) * cx + i - 1], fa > 0);
                    }
            return m;
        }

        static void Quad(Mesh m, int a, int b, int c, int d, bool flip)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0) return;
            if (flip) { int s = b; b = d; d = s; }
            List<Vec3> v = m.Vertices;
            if ((v[a] - v[c]).Length <= (v[b] - v[d]).Length)
            {
                m.Triangles.Add(new[] { a, b, c });
                m.Triangles.Add(new[] { a, c, d });
            }
            else
            {
                m.Triangles.Add(new[] { a, b, d });
                m.Triangles.Add(new[] { b, c, d });
            }
        }
        sealed class Heap
        {
            double[] cost = new double[4096];
            int[] ea = new int[4096], eb = new int[4096], sa = new int[4096], sb = new int[4096];
            public int Count;

            public void Push(double c, int a, int b, int va, int vb)
            {
                if (Count == cost.Length)
                {
                    int n = Count * 2;
                    Array.Resize(ref cost, n); Array.Resize(ref ea, n); Array.Resize(ref eb, n); Array.Resize(ref sa, n); Array.Resize(ref sb, n);
                }
                int i = Count++;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (cost[p] <= c) break;
                    cost[i] = cost[p]; ea[i] = ea[p]; eb[i] = eb[p]; sa[i] = sa[p]; sb[i] = sb[p];
                    i = p;
                }
                cost[i] = c; ea[i] = a; eb[i] = b; sa[i] = va; sb[i] = vb;
            }

            public void Pop(out int a, out int b, out int va, out int vb)
            {
                a = ea[0]; b = eb[0]; va = sa[0]; vb = sb[0];
                Count--;
                if (Count == 0) return;
                double lc = cost[Count]; int la = ea[Count], lb = eb[Count], lva = sa[Count], lvb = sb[Count];
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1;
                    if (l >= Count) break;
                    int m = l + 1 < Count && cost[l + 1] < cost[l] ? l + 1 : l;
                    if (cost[m] >= lc) break;
                    cost[i] = cost[m]; ea[i] = ea[m]; eb[i] = eb[m]; sa[i] = sa[m]; sb[i] = sb[m];
                    i = m;
                }
                cost[i] = lc; ea[i] = la; eb[i] = lb; sa[i] = lva; sb[i] = lvb;
            }
        }

        sealed class Simplifier
        {
            double[] P, Q;
            int[] T;
            bool[] deadT, goneV;
            List<int>[] around;
            int[] stamp, markA, markB, bufA = new int[256], bufB = new int[256];
            int gen;
            readonly double[] q = new double[10];
            double tx, ty, tz;

            public void Run(Mesh m, double tolerance)
            {
                int nv = m.Vertices.Count, nt = m.Triangles.Count;
                P = new double[nv * 3];
                for (int v = 0; v < nv; v++) { P[v * 3] = m.Vertices[v].X; P[v * 3 + 1] = m.Vertices[v].Y; P[v * 3 + 2] = m.Vertices[v].Z; }
                T = new int[nt * 3];
                for (int t = 0; t < nt; t++) { int[] tr = m.Triangles[t]; T[t * 3] = tr[0]; T[t * 3 + 1] = tr[1]; T[t * 3 + 2] = tr[2]; }
                Q = new double[nv * 10];
                double[] wsum = new double[nv];
                around = new List<int>[nv];
                for (int v = 0; v < nv; v++) around[v] = new List<int>(7);
                deadT = new bool[nt];
                goneV = new bool[nv];
                stamp = new int[nv];
                markA = new int[nv];
                markB = new int[nv];
                for (int t = 0; t < nt; t++)
                {
                    int a = T[t * 3], b = T[t * 3 + 1], c = T[t * 3 + 2];
                    double ux = P[b * 3] - P[a * 3], uy = P[b * 3 + 1] - P[a * 3 + 1], uz = P[b * 3 + 2] - P[a * 3 + 2];
                    double vx = P[c * 3] - P[a * 3], vy = P[c * 3 + 1] - P[a * 3 + 1], vz = P[c * 3 + 2] - P[a * 3 + 2];
                    double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                    double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    around[a].Add(t); around[b].Add(t); around[c].Add(t);
                    if (len < 1e-20) continue;
                    nx /= len; ny /= len; nz /= len;
                    double d = -(nx * P[a * 3] + ny * P[a * 3 + 1] + nz * P[a * 3 + 2]), w = len / 2;
                    for (int k = 0; k < 3; k++)
                    {
                        int v = T[t * 3 + k], o = v * 10;
                        Q[o] += nx * nx * w; Q[o + 1] += nx * ny * w; Q[o + 2] += nx * nz * w; Q[o + 3] += nx * d * w;
                        Q[o + 4] += ny * ny * w; Q[o + 5] += ny * nz * w; Q[o + 6] += ny * d * w;
                        Q[o + 7] += nz * nz * w; Q[o + 8] += nz * d * w; Q[o + 9] += d * d * w;
                        wsum[v] += w;
                    }
                }
                for (int v = 0; v < nv; v++) if (wsum[v] > 0) for (int z = 0; z < 10; z++) Q[v * 10 + z] /= wsum[v];
                double limit = tolerance * tolerance;
                Heap heap = new Heap();
                for (int t = 0; t < nt; t++)
                    for (int k = 0; k < 3; k++)
                    {
                        int a = T[t * 3 + k], b = T[t * 3 + (k + 1) % 3];
                        if (a > b) continue;
                        double c = Cost(a, b);
                        if (c <= limit) heap.Push(c, a, b, 0, 0);
                    }
                while (heap.Count > 0)
                {
                    int a, b, va, vb;
                    heap.Pop(out a, out b, out va, out vb);
                    if (goneV[a] || goneV[b] || stamp[a] != va || stamp[b] != vb) continue;
                    double c = Cost(a, b);
                    if (c > limit) continue;
                    if (!Collapse(a, b)) continue;
                    for (int i = 0; i < nA; i++)
                    {
                        int u = bufA[i];
                        if (u == b || goneV[u]) continue;
                        int lo = Math.Min(a, u), hi = Math.Max(a, u);
                        double cu = Cost(lo, hi);
                        if (cu <= limit) heap.Push(cu, lo, hi, stamp[lo], stamp[hi]);
                    }
                }
                int[] map = new int[nv];
                for (int v = 0; v < nv; v++) map[v] = -1;
                List<Vec3> vs = new List<Vec3>();
                List<int[]> ts = new List<int[]>();
                for (int t = 0; t < nt; t++)
                {
                    if (deadT[t]) continue;
                    int[] o = new int[3];
                    for (int k = 0; k < 3; k++)
                    {
                        int v = T[t * 3 + k];
                        if (map[v] < 0) { map[v] = vs.Count; vs.Add(new Vec3(P[v * 3], P[v * 3 + 1], P[v * 3 + 2])); }
                        o[k] = map[v];
                    }
                    ts.Add(o);
                }
                m.Vertices = vs;
                m.Triangles = ts;
            }

            int nA, nB;

            int Gather(int v, int[] mark, ref int[] buf)
            {
                int n = 0;
                foreach (int t in around[v])
                {
                    if (deadT[t]) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int w = T[t * 3 + k];
                        if (w == v || mark[w] == gen) continue;
                        mark[w] = gen;
                        if (n == buf.Length) Array.Resize(ref buf, n * 2);
                        buf[n++] = w;
                    }
                }
                return n;
            }

            bool Collapse(int a, int b)
            {
                gen++;
                nA = Gather(a, markA, ref bufA);
                if (markA[b] != gen) return false;
                nB = Gather(b, markB, ref bufB);
                int shared = 0;
                for (int i = 0; i < nB; i++) if (markA[bufB[i]] == gen) shared++;
                if (shared != 2 || nA <= 3 || nB <= 3) return false;
                if (Flips(a, b) || Flips(b, a)) return false;
                P[a * 3] = tx; P[a * 3 + 1] = ty; P[a * 3 + 2] = tz;
                for (int z = 0; z < 10; z++) Q[a * 10 + z] += Q[b * 10 + z];
                foreach (int t in around[b])
                {
                    if (deadT[t]) continue;
                    int o = t * 3;
                    if (T[o] == a || T[o + 1] == a || T[o + 2] == a) { deadT[t] = true; continue; }
                    for (int k = 0; k < 3; k++) if (T[o + k] == b) T[o + k] = a;
                    around[a].Add(t);
                }
                Compact(around[a]);
                goneV[b] = true;
                around[b] = null;
                stamp[a]++;
                gen++;
                nA = Gather(a, markA, ref bufA);
                for (int i = 0; i < nA; i++) Compact(around[bufA[i]]);
                return true;
            }

            void Compact(List<int> l)
            {
                int w = 0;
                for (int i = 0; i < l.Count; i++) if (!deadT[l[i]]) l[w++] = l[i];
                l.RemoveRange(w, l.Count - w);
            }

            bool Flips(int v, int other)
            {
                foreach (int t in around[v])
                {
                    if (deadT[t]) continue;
                    int o = t * 3;
                    int i0 = T[o], i1 = T[o + 1], i2 = T[o + 2];
                    if (i0 == other || i1 == other || i2 == other) continue;
                    double ax = P[i0 * 3], ay = P[i0 * 3 + 1], az = P[i0 * 3 + 2];
                    double bx = P[i1 * 3], by = P[i1 * 3 + 1], bz = P[i1 * 3 + 2];
                    double cx = P[i2 * 3], cy = P[i2 * 3 + 1], cz = P[i2 * 3 + 2];
                    double n0x, n0y, n0z;
                    Normal(ax, ay, az, bx, by, bz, cx, cy, cz, out n0x, out n0y, out n0z);
                    if (i0 == v) { ax = tx; ay = ty; az = tz; }
                    else if (i1 == v) { bx = tx; by = ty; bz = tz; }
                    else { cx = tx; cy = ty; cz = tz; }
                    double n1x, n1y, n1z;
                    Normal(ax, ay, az, bx, by, bz, cx, cy, cz, out n1x, out n1y, out n1z);
                    double l0 = Math.Sqrt(n0x * n0x + n0y * n0y + n0z * n0z), l1 = Math.Sqrt(n1x * n1x + n1y * n1y + n1z * n1z);
                    if (l1 < 1e-12 * Math.Max(1, l0)) return true;
                    if (n0x * n1x + n0y * n1y + n0z * n1z < 0.9 * l0 * l1) return true;
                }
                return false;
            }

            static void Normal(double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz, out double nx, out double ny, out double nz)
            {
                double ux = bx - ax, uy = by - ay, uz = bz - az, vx = cx - ax, vy = cy - ay, vz = cz - az;
                nx = uy * vz - uz * vy; ny = uz * vx - ux * vz; nz = ux * vy - uy * vx;
            }

            double Err(double x, double y, double z)
            {
                return q[0] * x * x + 2 * q[1] * x * y + 2 * q[2] * x * z + 2 * q[3] * x + q[4] * y * y + 2 * q[5] * y * z + 2 * q[6] * y + q[7] * z * z + 2 * q[8] * z + q[9];
            }

            double Cost(int a, int b)
            {
                for (int z = 0; z < 10; z++) q[z] = Q[a * 10 + z] + Q[b * 10 + z];
                double ax = P[a * 3], ay = P[a * 3 + 1], az = P[a * 3 + 2], bx = P[b * 3], by = P[b * 3 + 1], bz = P[b * 3 + 2];
                double mx = (ax + bx) / 2, my = (ay + by) / 2, mz = (az + bz) / 2;
                double best = Err(ax, ay, az);
                tx = ax; ty = ay; tz = az;
                double e = Err(bx, by, bz);
                if (e < best) { best = e; tx = bx; ty = by; tz = bz; }
                e = Err(mx, my, mz);
                if (e < best) { best = e; tx = mx; ty = my; tz = mz; }
                double a00 = q[0], a01 = q[1], a02 = q[2], a11 = q[4], a12 = q[5], a22 = q[7];
                double c0 = a11 * a22 - a12 * a12, c1 = a01 * a22 - a12 * a02, c2 = a01 * a12 - a11 * a02;
                double det = a00 * c0 - a01 * c1 + a02 * c2;
                double scale = Math.Abs(a00) + Math.Abs(a11) + Math.Abs(a22);
                if (scale > 0 && Math.Abs(det) > 1e-6 * scale * scale * scale)
                {
                    double b0 = -q[3], b1 = -q[6], b2 = -q[8];
                    double x = (b0 * c0 - a01 * (b1 * a22 - a12 * b2) + a02 * (b1 * a12 - a11 * b2)) / det;
                    double y = (a00 * (b1 * a22 - a12 * b2) - b0 * c1 + a02 * (a01 * b2 - b1 * a02)) / det;
                    double z = (a00 * (a11 * b2 - b1 * a12) - a01 * (a01 * b2 - b1 * a02) + b0 * c2) / det;
                    double dx = x - mx, dy = y - my, dz = z - mz, ex = bx - ax, ey = by - ay, ez = bz - az;
                    if (dx * dx + dy * dy + dz * dz <= ex * ex + ey * ey + ez * ez)
                    {
                        e = Err(x, y, z);
                        if (e < best) { best = e; tx = x; ty = y; tz = z; }
                    }
                }
                return Math.Max(0, best);
            }
        }

        static void Simplify(Mesh m, double tolerance) { new Simplifier().Run(m, tolerance); }
    }
}
