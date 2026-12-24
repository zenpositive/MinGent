using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class RollingBall
    {
        public static bool Round(Solid solid, Box3 room, double r, double h, double off, bool convex, bool concave, out Mesh low, out Mesh high)
        {
            low = high = null;
            Vec3 more = new Vec3(1, 1, 1) * (2 * r + h);
            Box3 wide = new Box3(room.Min - more, room.Max + more);
            Vec3 size = wide.Size;
            Mesh mesh = solid.Intersection(Solid.Cube(size.X, size.Y, size.Z).Translate(wide.Min.X, wide.Min.Y, wide.Min.Z)).ToMesh();
            Mesh skin = new Mesh();
            skin.Vertices.AddRange(mesh.Vertices);
            foreach (int[] t in mesh.Triangles) if (!Cut(mesh, t, wide)) skin.Triangles.Add(t);
            if (skin.Triangles.Count == 0) return false;
            Smooth3D.Field g = Smooth3D.Field.Plan(wide, 2.37 * h, h, skin, r + 3 * h, Smooth3D.Budget, Grown(room, 2 * h), Grown(room, 1.3 * r + 2 * h));
            if (g == null) return false;
            g.Alloc();
            bool[] inside = Smooth3D.Occupancy(g, mesh, double.NaN);
            g.Reset();
            Smooth3D.SurfaceSeeds(g, skin);
            g.Spread(1);
            int n = g.Count;
            float[] f = new float[n], e = new float[n];
            for (int i = 0; i < n; i++) f[i] = inside[i] ? -g.Far(i) : g.Far(i);
            MeshIndex from = new MeshIndex(skin);
            double level = r;
            if (convex)
            {
                for (int i = 0; i < n; i++) e[i] = f[i] + (float)r;
                Mesh core = Skin(g, e, from, r, 1, Grown(room, 1.25 * r), false);
                if (core.Triangles.Count == 0) return false;
                g.Spread(1);
                for (int i = 0; i < n; i++) f[i] = (e[i] < 0 ? -g.Far(i) : g.Far(i)) - (float)r;
                from = new MeshIndex(core);
                if (!concave) { high = Skin(g, Lifted(f, off), from, r + off, -1, room, true); return high.Triangles.Count > 0; }
                level = 2 * r;
            }
            for (int i = 0; i < n; i++) e[i] = (float)r - f[i];
            Mesh air = Skin(g, e, from, level, 1, Grown(room, 0.9 * r), false);
            if (air.Triangles.Count == 0) return false;
            g.Spread(1);
            for (int i = 0; i < n; i++) f[i] = (float)r + (e[i] < 0 ? g.Far(i) : -g.Far(i));
            from = new MeshIndex(air);
            low = Skin(g, Lifted(f, -off), from, r + off, 1, room, true);
            if (convex) high = Skin(g, Lifted(f, off), from, r - off, 1, room, true);
            return low.Triangles.Count > 0 && (!convex || high.Triangles.Count > 0);
        }

        static float[] Lifted(float[] f, double by)
        {
            float[] r = new float[f.Length];
            for (int i = 0; i < r.Length; i++) r[i] = f[i] - (float)by;
            return r;
        }

        static Box3 Grown(Box3 b, double by) { Vec3 m = new Vec3(by, by, by); return new Box3(b.Min - m, b.Max + m); }

        static bool Cut(Mesh m, int[] t, Box3 b)
        {
            Vec3 lo = Vec3.Min(m.Vertices[t[0]], Vec3.Min(m.Vertices[t[1]], m.Vertices[t[2]])), hi = Vec3.Max(m.Vertices[t[0]], Vec3.Max(m.Vertices[t[1]], m.Vertices[t[2]]));
            const double near = 1e-6;
            return hi.X < b.Min.X + near || hi.Y < b.Min.Y + near || hi.Z < b.Min.Z + near || lo.X > b.Max.X - near || lo.Y > b.Max.Y - near || lo.Z > b.Max.Z - near;
        }

        static double Beyond(Box3 b, Vec3 p, out Vec3 n)
        {
            double[] d = { b.Min.X - p.X, p.X - b.Max.X, b.Min.Y - p.Y, p.Y - b.Max.Y, b.Min.Z - p.Z, p.Z - b.Max.Z };
            int k = 0;
            for (int i = 1; i < 6; i++) if (d[i] > d[k]) k = i;
            n = new Vec3(k == 0 ? -1 : k == 1 ? 1 : 0, k == 2 ? -1 : k == 3 ? 1 : 0, k == 4 ? -1 : k == 5 ? 1 : 0);
            return d[k];
        }

        static Mesh Skin(Smooth3D.Field g, float[] f, MeshIndex from, double level, int sense, Box3 room, bool shut)
        {
            Mesh m = new Mesh();
            int n = g.Count;
            double h = g.H;
            Vec3 none;
            float[] v = f;
            if (shut)
            {
                v = new float[n];
                for (int p = 0; p < n; p++)
                {
                    int i, j, k;
                    g.Cell(p, out i, out j, out k);
                    v[p] = Math.Max(f[p], (float)Beyond(room, new Vec3(g.Ox + i * h, g.Oy + j * h, g.Oz + k * h), out none));
                }
            }
            float tiny = (float)(h * 1e-6);
            for (int i = 0; i < n; i++) if (v[i] == 0) v[i] = tiny;
            int[] vid = new int[n], corner = new int[8];
            for (int i = 0; i < n; i++) vid[i] = -1;
            g.Reset();
            List<Vec3> on = new List<Vec3>(), up = new List<Vec3>();
            for (int p = 0; p < n; p++)
            {
                int i, j, k;
                g.Cell(p, out i, out j, out k);
                if (i >= g.Nx - 1 || j >= g.Ny - 1 || k >= g.Nz - 1) continue;
                Vec3 at = new Vec3(g.Ox + i * h, g.Oy + j * h, g.Oz + k * h);
                if (!shut && Beyond(room, at, out none) > 0) continue;
                int neg = 0;
                bool ok = true;
                for (int q = 0; q < 8; q++)
                {
                    corner[q] = g.Idx(i + (q & 1), j + ((q >> 1) & 1), k + ((q >> 2) & 1));
                    if (corner[q] < 0) { ok = false; break; }
                    if (v[corner[q]] < 0) neg++;
                }
                if (!ok || neg == 0 || neg == 8) continue;
                on.Clear();
                up.Clear();
                for (int q = 0; q < 8; q++)
                    for (int bit = 1; bit <= 4; bit <<= 1)
                    {
                        if ((q & bit) != 0) continue;
                        double a = v[corner[q]], b = v[corner[q | bit]];
                        if ((a < 0) == (b < 0)) continue;
                        double t = a / (a - b);
                        Vec3 x = new Vec3(at.X + h * ((q & 1) + (bit == 1 ? t : 0)), at.Y + h * (((q >> 1) & 1) + (bit == 2 ? t : 0)), at.Z + h * (((q >> 2) & 1) + (bit == 4 ? t : 0)));
                        Vec3 way;
                        double past = shut ? Beyond(room, x, out way) : -h;
                        if (shut && past > -0.35 * h && Wall(room, f[corner[q]], f[corner[q | bit]], at, q, bit, h, ref x)) { Beyond(room, x, out way); on.Add(x); up.Add(way); continue; }
                        Vec3 s, normal;
                        if (!Exact(from, x, level, h, sense, out s, out normal)) continue;
                        on.Add(s);
                        up.Add(normal);
                    }
                if (on.Count == 0) continue;
                Vec3 place = Meet(from, level, sense, on, up, at, h);
                vid[p] = m.Vertices.Count;
                m.Vertices.Add(place);
                for (int q = 0; q < 8; q++) g.Offer(corner[q], at.X + h * (q & 1), at.Y + h * ((q >> 1) & 1), at.Z + h * ((q >> 2) & 1), place.X, place.Y, place.Z);
            }
            Smooth3D.Stitch(g, v, vid, m);
            return m;
        }

        static bool Wall(Box3 room, float fa, float fb, Vec3 at, int q, int bit, double h, ref Vec3 x)
        {
            Vec3 a = new Vec3(at.X + h * (q & 1), at.Y + h * ((q >> 1) & 1), at.Z + h * ((q >> 2) & 1)), way;
            Vec3 b = new Vec3(a.X + (bit == 1 ? h : 0), a.Y + (bit == 2 ? h : 0), a.Z + (bit == 4 ? h : 0));
            double da = Beyond(room, a, out way), db = Beyond(room, b, out way);
            if ((da < 0) == (db < 0)) return false;
            double t = da / (da - db), other = fa + (fb - fa) * t;
            if (other > 0) return false;
            x = a + (b - a) * t;
            return true;
        }

        static bool Exact(MeshIndex from, Vec3 x, double level, double h, int sense, out Vec3 s, out Vec3 normal)
        {
            int tri;
            Vec3 near;
            s = x;
            normal = new Vec3(0, 0, 0);
            if (!from.Nearest(x, level + 0.2 * h, out near, out tri) && !from.Nearest(x, 2 * level + h, out near, out tri)) return false;
            Vec3 d = x - near;
            double l = d.Length;
            if (l < 1e-9) return false;
            s = near + d * (level / l);
            normal = d * (-sense / l);
            return true;
        }

        static Vec3 Meet(MeshIndex from, double level, int sense, List<Vec3> on, List<Vec3> up, Vec3 at, double h)
        {
            Vec3 mid = new Vec3(0, 0, 0), mean = mid;
            foreach (Vec3 p in on) mid = mid + p / on.Count;
            foreach (Vec3 p in up) mean = mean + p;
            double turn = 1, l = mean.Length;
            if (l > 1e-9) foreach (Vec3 p in up) turn = Math.Min(turn, p.Dot(mean) / l); else turn = -1;
            Vec3 x = mid;
            if (turn < 0.974)
            {
                double a = 1e-4, b = 0, c = 0, d = 1e-4, e = 0, f = 1e-4, u = 0, v = 0, w = 0;
                for (int i = 0; i < on.Count; i++)
                {
                    Vec3 q = up[i];
                    double t = q.Dot(on[i] - mid);
                    a += q.X * q.X; b += q.X * q.Y; c += q.X * q.Z; d += q.Y * q.Y; e += q.Y * q.Z; f += q.Z * q.Z;
                    u += q.X * t; v += q.Y * t; w += q.Z * t;
                }
                double xx = d * f - e * e, yy = c * e - b * f, zz = b * e - c * d, det = a * xx + b * yy + c * zz;
                Vec3 move = new Vec3(xx * u + yy * v + zz * w, yy * u + (a * f - c * c) * v + (b * c - a * e) * w, zz * u + (b * c - a * e) * v + (a * d - b * b) * w) / det;
                Vec3 y = mid + move - at;
                double slack = 0.3 * h;
                if (y.X > -slack && y.Y > -slack && y.Z > -slack && y.X < h + slack && y.Y < h + slack && y.Z < h + slack)
                {
                    int tri;
                    Vec3 near;
                    x = mid + move;
                    if (up.Exists(delegate(Vec3 q) { return Math.Abs(q.X) + Math.Abs(q.Y) + Math.Abs(q.Z) < 1.000001; }) || !from.Nearest(x, level + 0.2 * h, out near, out tri) || Math.Abs((x - near).Length - level) < 0.01 * h) return x;
                }
            }
            Vec3 s, normal;
            return Exact(from, x, level, h, sense, out s, out normal) && (s - x).Length < h ? s : x;
        }
    }
}
