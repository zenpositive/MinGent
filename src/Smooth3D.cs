using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Smooth3D
    {
        public const int Budget = 4000000;

        public static Solid Run(Solid solid, double r, bool bottom, out string warning) { return Work(solid, r, bottom, false, 0, out warning); }

        public static Solid Blend(List<Solid> parts, double r, double detail, out string warning)
        {
            warning = null;
            if (parts.Count == 0) return Solid.Empty;
            Solid all = Solid.UnionAll(parts);
            double floor = all.Bounds.Min.Z, area = 0;
            Mesh m = all.ToMesh();
            foreach (int[] t in m.Triangles)
            {
                Vec3 a = m.Vertices[t[0]], b = m.Vertices[t[1]], c = m.Vertices[t[2]];
                if (Math.Abs(a.Z - floor) < 1e-6 && Math.Abs(b.Z - floor) < 1e-6 && Math.Abs(c.Z - floor) < 1e-6) area += (b - a).Cross(c - a).Length / 2;
            }
            return Work(all, r, area < 1, true, detail, out warning);
        }

        static Solid Work(Solid solid, double r, bool bottom, bool fill, double detail, out string warning)
        {
            string name = fill ? "blend(" : "smooth(";
            warning = null;
            if (solid == null || solid.IsEmpty || r <= 0) return solid;
            Mesh mesh = solid.ToMesh();
            if (mesh.Triangles.Count == 0) return solid;
            int color = mesh.Colors != null && mesh.Colors.Count > 0 ? mesh.Colors[0] : 0;
            Box3 box = solid.Bounds;
            double floor = box.Min.Z;
            double h = detail > 0 ? Math.Min(detail, r / 2) : r / 6, pad = 0;
            if (fill && detail <= 0) h = Math.Max(Math.Min(h, box.Size.Length / 160), box.Size.Length / 700);
            Mesh seeds = mesh;
            Field g = null;
            for (int attempt = 0; attempt < 40 && g == null; attempt++)
            {
                pad = (Math.Ceiling((r + 4 * h) / h) + 0.9) * h;
                Mesh ext = bottom ? null : Extended(mesh, floor - r - 2 * h);
                seeds = ext ?? mesh;
                g = Field.Plan(box, pad, h, seeds, r + 2.5 * h, Budget);
                if (g == null) h *= 1.15;
            }
            if (g == null)
            {
                warning = name + Fmt(r) + ") can't work on a part this large; " + (fill ? "blend smaller pieces" : "round its edges with cuboid, cyl or offset_sweep rounding instead");
                return solid;
            }
            g.Alloc();

            bool[] inside = Occupancy(g, mesh, bottom ? double.NaN : floor);
            g.Reset();
            SurfaceSeeds(g, seeds);
            g.Spread();
            int n = g.Count;
            float[] f = new float[n];
            for (int i = 0; i < n; i++)
            {
                float d = g.D2[i] >= float.MaxValue ? 1e9f : (float)Math.Sqrt(g.D2[i]);
                f[i] = inside[i] ? -d : d;
            }

            long deep = 0, solidCount = 0;
            float[] o = new float[n];
            if (fill) Array.Copy(f, o, n);
            else
            {
                g.Reset();
                g.LevelSeeds(f, (float)-r);
                g.Spread();
                for (int i = 0; i < n; i++)
                {
                    float d = g.D2[i] >= float.MaxValue ? 1e9f : (float)Math.Sqrt(g.D2[i]);
                    o[i] = (f[i] <= -r ? -d : d) - (float)r;
                    if (f[i] < 0) solidCount++;
                    if (f[i] < -0.75 * r && o[i] > 0) deep++;
                }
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
                for (int p = 0; p < n; p++)
                {
                    int ci, cj, ck;
                    g.Cell(p, out ci, out cj, out ck);
                    float cut = (float)(floor - (g.Oz + ck * h));
                    if (f[p] < cut) f[p] = cut;
                }

            int bedK = bottom ? -1 : (int)Math.Floor((floor - g.Oz) / h);
            Mesh result = Contour(g, f, bedK, bottom ? 0 : (floor - g.Oz) / h - bedK);
            if (result.Triangles.Count == 0)
            {
                warning = name + Fmt(r) + ") rounded the whole part away; use a smaller radius";
                return Solid.Empty;
            }
            bool[] held = Snap(result, seeds, 0.5 * h, Math.Cos(10 * Math.PI / 180));
            if (!bottom)
            {
                FlattenBed(result, floor, 0.25 * h);
                for (int i = 0; i < held.Length; i++) if (result.Vertices[i].Z <= floor + 0.5 * h) held[i] = true;
            }
            Fair(result, held, 40);
            Simplify(result, 0.02 * h);
            if (!bottom) FlattenBed(result, floor, 0.05 * h);
            if (deep > Math.Max(50, solidCount / 500))
                warning = "smooth(" + Fmt(r) + ") rounded away parts thinner than " + Fmt(2 * r) + " mm; use a smaller radius to keep them";
            else if (h > r / 3 && !fill)
                warning = "smooth(" + Fmt(r) + ") on a part this large works in " + Fmt(h) + " mm steps, so its rounding is rough; smooth smaller pieces before joining them, or use cuboid, cyl or offset_sweep rounding for crisp edges";
            result.Colors = new List<int>(result.Triangles.Count);
            for (int i = 0; i < result.Triangles.Count; i++) result.Colors.Add(color);
            return KeepParts(solid, Solid.FromMesh(result), 2 * r + 2 * h);
        }

        static bool[] Snap(Mesh m, Mesh target, double maxDist, double minCos)
        {
            bool[] held = new bool[m.Vertices.Count];
            if (maxDist <= 0 || target.Triangles.Count == 0) return held;
            MeshIndex ix = new MeshIndex(target);
            Vec3[] vn = new Vec3[m.Vertices.Count];
            foreach (int[] t in m.Triangles)
            {
                Vec3 a = m.Vertices[t[0]], b = m.Vertices[t[1]], c = m.Vertices[t[2]];
                Vec3 nrm = (b - a).Cross(c - a);
                for (int k = 0; k < 3; k++) vn[t[k]] = vn[t[k]] + nrm;
            }
            Vec3[] moved = new Vec3[m.Vertices.Count];
            for (int i = 0; i < m.Vertices.Count; i++)
            {
                moved[i] = m.Vertices[i];
                double len = vn[i].Length;
                if (len <= 0) continue;
                Vec3 q;
                int tri;
                if (!ix.Nearest(m.Vertices[i], maxDist, out q, out tri)) continue;
                if (ix.N[tri].Dot(vn[i] * (1 / len)) < minCos) continue;
                moved[i] = q;
                held[i] = true;
            }
            for (int i = 0; i < moved.Length; i++) m.Vertices[i] = moved[i];
            return held;
        }

        static void Fair(Mesh m, bool[] held, int rounds)
        {
            int n = m.Vertices.Count;
            int[] deg = new int[n + 1];
            foreach (int[] t in m.Triangles) for (int k = 0; k < 3; k++) deg[t[k] + 1] += 2;
            for (int i = 0; i < n; i++) deg[i + 1] += deg[i];
            int[] adj = new int[deg[n]], fill = new int[n];
            foreach (int[] t in m.Triangles)
                for (int k = 0; k < 3; k++)
                {
                    int a = t[k];
                    adj[deg[a] + fill[a]++] = t[(k + 1) % 3];
                    adj[deg[a] + fill[a]++] = t[(k + 2) % 3];
                }
            double[] x = new double[n], y = new double[n], z = new double[n], dx = new double[n], dy = new double[n], dz = new double[n];
            for (int i = 0; i < n; i++) { x[i] = m.Vertices[i].X; y[i] = m.Vertices[i].Y; z[i] = m.Vertices[i].Z; }
            for (int pass = 0; pass < 2 * rounds; pass++)
            {
                double f = pass % 2 == 0 ? 0.5 : -0.53;
                for (int i = 0; i < n; i++)
                {
                    dx[i] = dy[i] = dz[i] = 0;
                    if (held[i] || deg[i + 1] == deg[i]) continue;
                    double sx = 0, sy = 0, sz = 0;
                    for (int e = deg[i]; e < deg[i + 1]; e++) { int j = adj[e]; sx += x[j]; sy += y[j]; sz += z[j]; }
                    double c = deg[i + 1] - deg[i];
                    dx[i] = f * (sx / c - x[i]); dy[i] = f * (sy / c - y[i]); dz[i] = f * (sz / c - z[i]);
                }
                for (int i = 0; i < n; i++) { x[i] += dx[i]; y[i] += dy[i]; z[i] += dz[i]; }
            }
            for (int i = 0; i < n; i++) if (!held[i]) m.Vertices[i] = new Vec3(x[i], y[i], z[i]);
        }

        static void FlattenBed(Mesh m, double floor, double reach)
        {
            Vec3[] vn = new Vec3[m.Vertices.Count];
            foreach (int[] t in m.Triangles)
            {
                Vec3 a = m.Vertices[t[0]], b = m.Vertices[t[1]], c = m.Vertices[t[2]];
                Vec3 nrm = (b - a).Cross(c - a);
                for (int k = 0; k < 3; k++) vn[t[k]] = vn[t[k]] + nrm;
            }
            for (int i = 0; i < m.Vertices.Count; i++)
            {
                Vec3 v = m.Vertices[i];
                double len = vn[i].Length;
                if (Math.Abs(v.Z - floor) < reach && len > 0 && vn[i].Z <= -0.95 * len) m.Vertices[i] = new Vec3(v.X, v.Y, floor);
            }
        }

        static Solid KeepParts(Solid from, Solid to, double reach)
        {
            bool any = false;
            foreach (CsgPolygon p in from.Polys) if (p.Part != 0) { any = true; break; }
            if (!any) return to;
            double cell = Math.Max(reach, 1e-3);
            Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>(MinGent.Workspace.LongKeys.Mixed);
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
            Dictionary<long, int> owner = new Dictionary<long, int>(MinGent.Workspace.LongKeys.Mixed);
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

        internal sealed class Field
        {
            public const int B = 8, BB = 512;
            public int Nx, Ny, Nz, BX, BY, BZ, Blocks;
            public double Ox, Oy, Oz, H;
            public int[] Map, BI, BJ, BK;
            public float[] D2, Sx, Sy, Sz;

            public int Count { get { return Blocks * BB; } }

            public static Field Plan(Box3 box, double pad, double h, Mesh seeds, double band, int budget, Box3 whole = null, Box3 only = null)
            {
                Field g = new Field();
                g.H = h;
                g.Ox = box.Min.X - pad;
                g.Oy = box.Min.Y - pad;
                g.Oz = box.Min.Z - pad;
                Vec3 size = box.Size;
                g.Nx = (int)Math.Ceiling((size.X + 2 * pad) / h) + 1;
                g.Ny = (int)Math.Ceiling((size.Y + 2 * pad) / h) + 1;
                g.Nz = (int)Math.Ceiling((size.Z + 2 * pad) / h) + 1;
                g.BX = (g.Nx + B - 1) / B;
                g.BY = (g.Ny + B - 1) / B;
                g.BZ = (g.Nz + B - 1) / B;
                long total = (long)g.BX * g.BY * g.BZ;
                if (total > 60000000 || (long)g.Nx * g.Ny > 20000000) return null;
                g.Map = new int[total];
                for (int i = 0; i < g.Map.Length; i++) g.Map[i] = -1;
                double bs = B * h, reach = band + bs * Math.Sqrt(3) / 2;
                int count = 0, limit = budget / BB;
                List<Vec3> vs = seeds.Vertices;
                foreach (int[] t in seeds.Triangles)
                {
                    Vec3 a = vs[t[0]], b = vs[t[1]], c = vs[t[2]];
                    Vec3 lo = Vec3.Min(a, Vec3.Min(b, c)), hi = Vec3.Max(a, Vec3.Max(b, c));
                    int x0 = Math.Max(0, (int)Math.Floor((lo.X - reach - g.Ox) / bs)), x1 = Math.Min(g.BX - 1, (int)Math.Floor((hi.X + reach - g.Ox) / bs));
                    int y0 = Math.Max(0, (int)Math.Floor((lo.Y - reach - g.Oy) / bs)), y1 = Math.Min(g.BY - 1, (int)Math.Floor((hi.Y + reach - g.Oy) / bs));
                    int z0 = Math.Max(0, (int)Math.Floor((lo.Z - reach - g.Oz) / bs)), z1 = Math.Min(g.BZ - 1, (int)Math.Floor((hi.Z + reach - g.Oz) / bs));
                    if (only != null)
                    {
                        x0 = Math.Max(x0, (int)Math.Floor((only.Min.X - g.Ox) / bs)); x1 = Math.Min(x1, (int)Math.Floor((only.Max.X - g.Ox) / bs));
                        y0 = Math.Max(y0, (int)Math.Floor((only.Min.Y - g.Oy) / bs)); y1 = Math.Min(y1, (int)Math.Floor((only.Max.Y - g.Oy) / bs));
                        z0 = Math.Max(z0, (int)Math.Floor((only.Min.Z - g.Oz) / bs)); z1 = Math.Min(z1, (int)Math.Floor((only.Max.Z - g.Oz) / bs));
                    }
                    for (int bz = z0; bz <= z1; bz++)
                        for (int by = y0; by <= y1; by++)
                            for (int bx = x0; bx <= x1; bx++)
                            {
                                int at = (bz * g.BY + by) * g.BX + bx;
                                if (g.Map[at] >= 0) continue;
                                Vec3 center = new Vec3(g.Ox + (bx + 0.5) * bs, g.Oy + (by + 0.5) * bs, g.Oz + (bz + 0.5) * bs);
                                if ((Closest(center, a, b, c) - center).Length > reach) continue;
                                if (count >= limit) return null;
                                g.Map[at] = count++;
                            }
                }
                if (whole != null)
                    for (int bz = Math.Max(0, (int)Math.Floor((whole.Min.Z - g.Oz) / bs)); bz <= Math.Min(g.BZ - 1, (int)Math.Floor((whole.Max.Z - g.Oz) / bs)); bz++)
                        for (int by = Math.Max(0, (int)Math.Floor((whole.Min.Y - g.Oy) / bs)); by <= Math.Min(g.BY - 1, (int)Math.Floor((whole.Max.Y - g.Oy) / bs)); by++)
                            for (int bx = Math.Max(0, (int)Math.Floor((whole.Min.X - g.Ox) / bs)); bx <= Math.Min(g.BX - 1, (int)Math.Floor((whole.Max.X - g.Ox) / bs)); bx++)
                                if (g.Map[(bz * g.BY + by) * g.BX + bx] < 0) g.Map[(bz * g.BY + by) * g.BX + bx] = count++;
                if (count > limit) return null;
                g.Blocks = count;
                g.BI = new int[count];
                g.BJ = new int[count];
                g.BK = new int[count];
                for (int bz = 0; bz < g.BZ; bz++)
                    for (int by = 0; by < g.BY; by++)
                        for (int bx = 0; bx < g.BX; bx++)
                        {
                            int m = g.Map[(bz * g.BY + by) * g.BX + bx];
                            if (m < 0) continue;
                            g.BI[m] = bx; g.BJ[m] = by; g.BK[m] = bz;
                        }
                return g;
            }

            public void Alloc()
            {
                int n = Count;
                D2 = new float[n];
                Sx = new float[n];
                Sy = new float[n];
                Sz = new float[n];
            }

            public int Idx(int i, int j, int k)
            {
                if (i < 0 || j < 0 || k < 0 || i >= Nx || j >= Ny || k >= Nz) return -1;
                int b = Map[((k >> 3) * BY + (j >> 3)) * BX + (i >> 3)];
                if (b < 0) return -1;
                return b * BB + ((((k & 7) << 3) | (j & 7)) << 3 | (i & 7));
            }

            public void Cell(int p, out int i, out int j, out int k)
            {
                int b = p >> 9, l = p & 511;
                i = BI[b] * B + (l & 7);
                j = BJ[b] * B + ((l >> 3) & 7);
                k = BK[b] * B + (l >> 6);
            }

            public void Reset()
            {
                for (int i = 0; i < D2.Length; i++) D2[i] = float.MaxValue;
            }

            public float Far(int i) { return D2[i] >= float.MaxValue ? 1e9f : (float)Math.Sqrt(D2[i]); }

            public void Offer(int at, double px, double py, double pz, double qx, double qy, double qz)
            {
                double dx = px - qx, dy = py - qy, dz = pz - qz;
                float d = (float)(dx * dx + dy * dy + dz * dz);
                if (d < D2[at]) { D2[at] = d; Sx[at] = (float)qx; Sy[at] = (float)qy; Sz[at] = (float)qz; }
            }

            public void LevelSeeds(float[] f, float level)
            {
                int n = Count;
                for (int a = 0; a < n; a++)
                {
                    int i, j, k;
                    Cell(a, out i, out j, out k);
                    if (i >= Nx || j >= Ny || k >= Nz) continue;
                    bool ia = f[a] <= level;
                    double px = Ox + i * H, py = Oy + j * H, pz = Oz + k * H;
                    int l = a & 511;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        int b;
                        if (axis == 0) b = (l & 7) < 7 ? a + 1 : Idx(i + 1, j, k);
                        else if (axis == 1) b = ((l >> 3) & 7) < 7 ? a + 8 : Idx(i, j + 1, k);
                        else b = (l >> 6) < 7 ? a + 64 : Idx(i, j, k + 1);
                        if (b < 0) continue;
                        if ((f[b] <= level) == ia) continue;
                        double t = (level - f[a]) / (double)(f[b] - f[a]);
                        double qx = px + (axis == 0 ? t * H : 0), qy = py + (axis == 1 ? t * H : 0), qz = pz + (axis == 2 ? t * H : 0);
                        Offer(a, px, py, pz, qx, qy, qz);
                        Offer(b, px + (axis == 0 ? H : 0), py + (axis == 1 ? H : 0), pz + (axis == 2 ? H : 0), qx, qy, qz);
                    }
                }
            }

            public void Spread(int passes = 2)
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
                for (int pass = 0; pass < passes; pass++)
                {
                    Sweep(di, dj, dk, 1);
                    Sweep(di, dj, dk, -1);
                }
            }

            void Sweep(int[] di, int[] dj, int[] dk, int dir)
            {
                int[] off = new int[13];
                for (int q = 0; q < 13; q++) off[q] = dir * ((dk[q] * B + dj[q]) * B + di[q]);
                int[] nb = new int[27];
                for (int kk = 1; kk < Nz - 1; kk++)
                {
                    int k = dir > 0 ? kk : Nz - 1 - kk;
                    double pz = Oz + k * H;
                    int bk = k >> 3, lk = k & 7;
                    for (int jj = 1; jj < Ny - 1; jj++)
                    {
                        int j = dir > 0 ? jj : Ny - 1 - jj;
                        double py = Oy + j * H;
                        int bj = j >> 3, lj = j & 7;
                        int rowBase = (bk * BY + bj) * BX;
                        bool rowInner = lk >= 1 && lk <= 6 && lj >= 1 && lj <= 6;
                        for (int bb = 0; bb < BX; bb++)
                        {
                            int bx = dir > 0 ? bb : BX - 1 - bb;
                            int blk = Map[rowBase + bx];
                            if (blk < 0) continue;
                            for (int z = -1; z <= 1; z++)
                                for (int y = -1; y <= 1; y++)
                                    for (int x = -1; x <= 1; x++)
                                    {
                                        int qx = bx + x, qy = bj + y, qz = bk + z;
                                        nb[(z + 1) * 9 + (y + 1) * 3 + x + 1] = qx < 0 || qy < 0 || qz < 0 || qx >= BX || qy >= BY || qz >= BZ ? -1 : Map[(qz * BY + qy) * BX + qx];
                                    }
                            int iLo = Math.Max(1, bx * B), iHi = Math.Min(Nx - 2, bx * B + B - 1);
                            int baseIdx = blk * BB + ((lk << 3) | lj) * B;
                            for (int ii = 0; ii <= iHi - iLo; ii++)
                            {
                                int i = dir > 0 ? iLo + ii : iHi - ii;
                                int li = i & 7;
                                int a = baseIdx + li;
                                double px = Ox + i * H;
                                float best = D2[a];
                                bool inner = rowInner && li >= 1 && li <= 6;
                                for (int q = 0; q < 13; q++)
                                {
                                    int b;
                                    if (inner) b = a + off[q];
                                    else
                                    {
                                        int lx = li + dir * di[q], ly = lj + dir * dj[q], lz = lk + dir * dk[q];
                                        int nbk = nb[((lz < 0 ? 0 : lz > 7 ? 2 : 1) * 3 + (ly < 0 ? 0 : ly > 7 ? 2 : 1)) * 3 + (lx < 0 ? 0 : lx > 7 ? 2 : 1)];
                                        if (nbk < 0) continue;
                                        b = nbk * BB + ((((lz & 7) << 3) | (ly & 7)) << 3 | (lx & 7));
                                    }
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
        }

        internal static bool[] Occupancy(Field g, Mesh mesh, double floorZ)
        {
            int n = g.Count;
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
            foreach (List<float> l in cols) if (l != null) l.Sort();
            int k0 = double.IsNaN(floorZ) ? -1 : Math.Max(0, (int)Math.Ceiling((floorZ - g.Oz) / h));
            for (int p = 0; p < n; p++)
            {
                int i, j, k;
                g.Cell(p, out i, out j, out k);
                if (i >= g.Nx || j >= g.Ny || k >= g.Nz) continue;
                List<float> l = null;
                for (int s = 0; s <= 6; s++)
                {
                    int ii = (s & 1) == 0 ? i - s / 2 : i + (s + 1) / 2;
                    if (ii < 0 || ii >= g.Nx) continue;
                    List<float> c = cols[j * g.Nx + ii];
                    if (c == null || c.Count % 2 == 0) { l = c; break; }
                }
                if (l == null) continue;
                double z = g.Oz + (k0 >= 0 ? Math.Max(k, k0) : k) * h;
                int lo = 0, hi = l.Count;
                while (lo < hi) { int mid = (lo + hi) >> 1; if (l[mid] < z) lo = mid + 1; else hi = mid; }
                inside[p] = lo % 2 == 1;
            }
            return inside;
        }

        internal static void SurfaceSeeds(Field g, Mesh mesh)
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
                            if (xa > xb) { double sw = xa; xa = xb; xb = sw; }
                            lo = Math.Max(lo, (int)Math.Ceiling((xa - g.Ox) / h));
                            hi = Math.Min(hi, (int)Math.Floor((xb - g.Ox) / h));
                        }
                        else if (Math.Abs(nrm.Y * y + nrm.Z * z - w) > band) continue;
                        for (int i = lo; i <= hi; i++)
                        {
                            int at = g.Idx(i, j, k);
                            if (at < 0) continue;
                            Vec3 p = new Vec3(g.Ox + i * h, y, z);
                            Vec3 q = Closest(p, a, b, c);
                            g.Offer(at, p.X, p.Y, p.Z, q.X, q.Y, q.Z);
                        }
                    }
                }
            }
        }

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

        static Mesh Contour(Field g, float[] f, int bedK, double bedW)
        {
            Mesh m = new Mesh();
            int nx = g.Nx, ny = g.Ny, nz = g.Nz, n = g.Count;
            double h = g.H;
            float tiny = (float)(h * 1e-6);
            for (int i = 0; i < f.Length; i++) if (f[i] == 0) f[i] = tiny;
            Untangle(g, f, tiny);
            int[] vid = new int[n];
            for (int i = 0; i < n; i++) vid[i] = -1;
            double[] c = new double[8];
            int[] corner = new int[8];
            for (int p = 0; p < n; p++)
            {
                int i, j, k;
                g.Cell(p, out i, out j, out k);
                if (i >= nx - 1 || j >= ny - 1 || k >= nz - 1) continue;
                int neg = 0;
                bool ok = true;
                int lp = p & 511;
                bool local = (lp & 7) < 7 && ((lp >> 3) & 7) < 7 && (lp >> 6) < 7;
                for (int q = 0; q < 8 && ok; q++)
                {
                    int at = local ? p + (q & 1) + ((q >> 1) & 1) * 8 + ((q >> 2) & 1) * 64 : g.Idx(i + (q & 1), j + ((q >> 1) & 1), k + ((q >> 2) & 1));
                    if (at < 0) { ok = false; break; }
                    corner[q] = at;
                    c[q] = f[at];
                    if (c[q] < 0) neg++;
                }
                if (!ok || neg == 0 || neg == 8) continue;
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
                if (k == bedK)
                {
                    double eu = 0, ev = 0;
                    int ec = 0;
                    for (int q = 4; q < 8; q++)
                        for (int bit = 1; bit <= 2; bit <<= 1)
                        {
                            if ((q & bit) != 0) continue;
                            int r = q | bit;
                            if ((c[q] < 0) == (c[r] < 0)) continue;
                            double t = c[q] / (c[q] - c[r]);
                            eu += bit == 1 ? t : q & 1;
                            ev += bit == 2 ? t : (q >> 1) & 1;
                            ec++;
                        }
                    if (ec > 0) { pu = eu / ec; pv = ev / ec; }
                    pw = bedW;
                    vid[p] = m.Vertices.Count;
                    m.Vertices.Add(new Vec3(g.Ox + (i + pu) * h, g.Oy + (j + pv) * h, g.Oz + (k + pw) * h));
                    continue;
                }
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
                vid[p] = m.Vertices.Count;
                m.Vertices.Add(new Vec3(g.Ox + (i + pu) * h, g.Oy + (j + pv) * h, g.Oz + (k + pw) * h));
            }
            Stitch(g, f, vid, m);
            return m;
        }

        static void Untangle(Field g, float[] f, float tiny)
        {
            float near = (float)(2 * g.H);
            int[] di = { 1, 0, 1 }, dj = { 0, 1, 0 }, ei = { 0, 0, 0 }, ej = { 1, 0, 0 }, dk = { 0, 0, 0 }, ek = { 0, 1, 1 };
            for (int pass = 0; pass < 12; pass++)
            {
                bool any = false;
                for (int p = 0; p < g.Count; p++)
                {
                    float fa = f[p];
                    if (Math.Abs(fa) > near) continue;
                    int i, j, k;
                    g.Cell(p, out i, out j, out k);
                    for (int s = 0; s < 3; s++)
                    {
                        int i1 = i + di[s], j1 = j + dj[s], k1 = k + dk[s], i2 = i + ei[s], j2 = j + ej[s], k2 = k + ek[s];
                        if (i1 + ei[s] >= g.Nx || j1 + ej[s] >= g.Ny || k1 + ek[s] >= g.Nz) continue;
                        int b = g.Idx(i1, j1, k1), d = g.Idx(i2, j2, k2);
                        if (b < 0 || d < 0 || (f[b] < 0) == (fa < 0) || (f[d] < 0) == (fa < 0)) continue;
                        int c = g.Idx(i1 + ei[s], j1 + ej[s], k1 + ek[s]);
                        if (c < 0 || (f[c] < 0) != (fa < 0)) continue;
                        int fill = fa < 0 ? (f[b] < f[d] ? b : d) : (fa < f[c] ? p : c);
                        f[fill] = -tiny;
                        fa = f[p];
                        any = true;
                    }
                }
                if (!any) return;
            }
        }

        internal static void Stitch(Field g, float[] f, int[] vid, Mesh m)
        {
            int nx = g.Nx, ny = g.Ny, nz = g.Nz, n = g.Count;
            Func<int, int, int, int> V = delegate(int i, int j, int k) { int at = g.Idx(i, j, k); return at < 0 ? -1 : vid[at]; };
            for (int p = 0; p < n; p++)
            {
                int i, j, k;
                g.Cell(p, out i, out j, out k);
                if (i >= nx || j >= ny || k >= nz) continue;
                float fa = f[p];
                if (i < nx - 1 && j >= 1 && k >= 1)
                {
                    int b = g.Idx(i + 1, j, k);
                    if (b >= 0 && (fa < 0) != (f[b] < 0)) Quad(m, V(i, j - 1, k - 1), V(i, j, k - 1), V(i, j, k), V(i, j - 1, k), fa > 0);
                }
                if (j < ny - 1 && i >= 1 && k >= 1)
                {
                    int b = g.Idx(i, j + 1, k);
                    if (b >= 0 && (fa < 0) != (f[b] < 0)) Quad(m, V(i - 1, j, k - 1), V(i - 1, j, k), V(i, j, k), V(i, j, k - 1), fa > 0);
                }
                if (k < nz - 1 && i >= 1 && j >= 1)
                {
                    int b = g.Idx(i, j, k + 1);
                    if (b >= 0 && (fa < 0) != (f[b] < 0)) Quad(m, V(i - 1, j - 1, k), V(i, j - 1, k), V(i, j, k), V(i - 1, j, k), fa > 0);
                }
            }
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
                        if (c <= limit) heap.Push(c + Tie(a, b), a, b, 0, 0);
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
                        if (cu <= limit) heap.Push(cu + Tie(lo, hi), lo, hi, stamp[lo], stamp[hi]);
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

            double Tie(int a, int b)
            {
                double dx = P[a * 3] - P[b * 3], dy = P[a * 3 + 1] - P[b * 3 + 1], dz = P[a * 3 + 2] - P[b * 3 + 2];
                return 1e-9 * (dx * dx + dy * dy + dz * dz);
            }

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
                    double e1 = Longest(ax, ay, az, bx, by, bz, cx, cy, cz);
                    if (l1 < 0.02 * e1 && l1 * Longest(P[i0 * 3], P[i0 * 3 + 1], P[i0 * 3 + 2], P[i1 * 3], P[i1 * 3 + 1], P[i1 * 3 + 2], P[i2 * 3], P[i2 * 3 + 1], P[i2 * 3 + 2]) < l0 * e1) return true;
                }
                return false;
            }

            static double Longest(double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz)
            {
                double ab = (bx - ax) * (bx - ax) + (by - ay) * (by - ay) + (bz - az) * (bz - az);
                double bc = (cx - bx) * (cx - bx) + (cy - by) * (cy - by) + (cz - bz) * (cz - bz);
                double ca = (ax - cx) * (ax - cx) + (ay - cy) * (ay - cy) + (az - cz) * (az - cz);
                return Math.Max(ab, Math.Max(bc, ca));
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

        internal static void Simplify(Mesh m, double tolerance) { new Simplifier().Run(m, tolerance); }
    }
}
