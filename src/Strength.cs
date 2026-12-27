using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

namespace MinGent.Workspace
{
    public sealed class StrengthMaterial
    {
        public readonly string Name, Kind;
        public readonly double E, Nu, Holds, Across;

        StrengthMaterial(string name, string kind, double e, double nu, double holds, double across) { Name = name; Kind = kind; E = e; Nu = nu; Holds = holds; Across = across; }

        public bool Printed { get { return Kind == "printed"; } }

        public static readonly StrengthMaterial[] All = {
            new StrengthMaterial("PLA", "printed", 2400, 0.35, 45, 22),
            new StrengthMaterial("PETG", "printed", 1700, 0.38, 42, 19),
            new StrengthMaterial("ABS", "printed", 1900, 0.36, 33, 18),
            new StrengthMaterial("ASA", "printed", 2100, 0.36, 38, 22),
            new StrengthMaterial("PC", "printed", 2000, 0.37, 52, 25),
            new StrengthMaterial("nylon", "printed", 1300, 0.39, 38, 20),
            new StrengthMaterial("resin", "cast", 2200, 0.38, 42, 42),
            new StrengthMaterial("acrylic", "cut", 3000, 0.37, 55, 55),
            new StrengthMaterial("plywood", "cut", 7000, 0.3, 30, 30),
            new StrengthMaterial("pine", "cut", 9000, 0.35, 20, 20),
            new StrengthMaterial("MDF", "cut", 2700, 0.3, 18, 18),
            new StrengthMaterial("chipboard", "cut", 2000, 0.3, 9, 9),
            new StrengthMaterial("aluminium", "metal", 69000, 0.33, 150, 150),
            new StrengthMaterial("steel", "metal", 205000, 0.29, 235, 235)
        };

        public static string Names { get { return string.Join(", ", Array.ConvertAll(All, delegate(StrengthMaterial m) { return m.Name; })); } }

        public static StrengthMaterial Find(string name)
        {
            string n = (name ?? "").Trim().ToLowerInvariant();
            if (n.Length == 0) return All[0];
            if (n == "aluminum" || n == "alu") n = "aluminium";
            if (n == "pa" || n == "pa6" || n == "pa12") n = "nylon";
            if (n == "polycarbonate") n = "pc";
            if (n == "pla+" || n == "petg-cf" || n == "pla-cf") n = n.Substring(0, n.IndexOfAny(new[] { '+', '-' }));
            if (n == "wood" || n == "spruce" || n == "fir" || n == "softwood" || n == "larch" || n == "timber") n = "pine";
            if (n == "birch plywood" || n == "birch" || n == "oak" || n == "beech") n = "plywood";
            if (n == "particleboard" || n == "osb") n = "chipboard";
            if (n == "stainless steel" || n == "stainless") n = "steel";
            foreach (StrengthMaterial m in All) if (m.Name.ToLowerInvariant() == n) return m;
            return null;
        }
    }

    public sealed class StrengthPlace
    {
        string said;
        int axis = -1;
        bool low, end;
        double at;
        Vec3 lo, hi;
        double radius = -1;

        static readonly string[] Ends = { "left", "right", "front", "back", "bottom", "top" };

        public string Text { get { return said; } }

        public static bool IsName(string s) { s = s.Trim().ToLowerInvariant(); return Array.IndexOf(Ends, s) >= 0 || s.IndexOf('=') > 0 || s.StartsWith("["); }

        public static StrengthPlace Read(object o, out string problem)
        {
            problem = null;
            StrengthPlace p = new StrengthPlace();
            List<object> l = o as List<object>;
            string s = o as string;
            if (s != null && s.TrimStart().StartsWith("["))
            {
                l = new List<object>();
                foreach (string part in s.Trim('[', ']', ' ').Split(',')) l.Add(part.Trim());
            }
            if (l != null)
            {
                double[] n = new double[l.Count];
                for (int i = 0; i < n.Length; i++)
                    if (l[i] is double) n[i] = (double)l[i];
                    else if (!double.TryParse(Convert.ToString(l[i], CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out n[i])) { problem = "a place should be numbers, like [40, 10, 5, 4]"; return null; }
                p.said = "[" + string.Join(", ", Array.ConvertAll(n, delegate(double v) { return ModelCheck.Mm(v); })) + "]";
                if (n.Length == 3 || n.Length == 4) { p.lo = p.hi = new Vec3(n[0], n[1], n[2]); p.radius = n.Length == 4 ? Math.Abs(n[3]) : 0; return p; }
                if (n.Length == 6) { p.lo = new Vec3(Math.Min(n[0], n[3]), Math.Min(n[1], n[4]), Math.Min(n[2], n[5])); p.hi = new Vec3(Math.Max(n[0], n[3]), Math.Max(n[1], n[4]), Math.Max(n[2], n[5])); return p; }
                problem = "a place is [x, y, z, radius] or a box [x0, y0, z0, x1, y1, z1]";
                return null;
            }
            s = (s ?? "").Trim().ToLowerInvariant();
            p.said = s;
            int e = Array.IndexOf(Ends, s);
            if (e >= 0) { p.axis = e / 2; p.low = e % 2 == 0; p.end = true; return p; }
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s, @"^([xyz])\s*=\s*(-?[0-9]*\.?[0-9]+)\s*(mm)?$");
            if (m.Success) { p.axis = "xyz".IndexOf(m.Groups[1].Value, StringComparison.Ordinal); p.at = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); return p; }
            problem = "\"" + s + "\" isn't a place: use bottom, top, left, right, front or back for the outermost face that way, a face like \"z=0\", a point with a radius [x, y, z, radius], or a box [x0, y0, z0, x1, y1, z1]";
            return null;
        }

        internal List<int> Nodes(Vec3[] at0, double[] weight, Box3 box, Vec3 cell, bool[] rim)
        {
            List<int> r = new List<int>();
            double step = Math.Max(cell.X, Math.Max(cell.Y, cell.Z));
            if (axis >= 0)
            {
                double want = end ? (low ? Part(box.Min) : Part(box.Max)) : at, near = 0.51 * Part(cell);
                for (int i = 0; i < at0.Length; i++) if (rim[i] && weight[i] > 0.4 && Math.Abs(Part(at0[i]) - want) < near) r.Add(i);
                return r;
            }
            if (radius >= 0)
            {
                double reach = Math.Max(radius, 0.9 * step);
                for (int turn = 0; turn < 3 && r.Count == 0; turn++, reach += step)
                    for (int i = 0; i < at0.Length; i++) if (rim[i] && (at0[i] - lo).Length <= reach + 1e-9) r.Add(i);
                return r;
            }
            for (int turn = 0; turn < 2 && r.Count == 0; turn++)
            {
                double more = turn == 0 ? 0.02 * step : 0.55 * step;
                for (int i = 0; i < at0.Length; i++)
                    if (rim[i] && at0[i].X >= lo.X - more && at0[i].Y >= lo.Y - more && at0[i].Z >= lo.Z - more && at0[i].X <= hi.X + more && at0[i].Y <= hi.Y + more && at0[i].Z <= hi.Z + more) r.Add(i);
            }
            return r;
        }

        double Part(Vec3 v) { return axis == 0 ? v.X : axis == 1 ? v.Y : v.Z; }

        internal bool On(PartBody b, Box3 whole)
        {
            Box3 own = b.Mesh.Bounds;
            Vec3 best;
            if (axis >= 0)
            {
                double want = end ? (low ? Part(whole.Min) : Part(whole.Max)) : at;
                return Part(own.Min) <= want + 0.3 && Part(own.Max) >= want - 0.3;
            }
            if (radius >= 0) return b.Index.Nearest(lo, Math.Max(radius, 1), out best);
            Vec3 mid = (lo + hi) * 0.5;
            if (!b.Index.Nearest(mid, (hi - lo).Length / 2 + 0.1, out best)) return false;
            foreach (int[] t in b.Mesh.Triangles)
            {
                best = TriDist.ClosestOnTriangle(mid, b.Mesh.Vertices[t[0]], b.Mesh.Vertices[t[1]], b.Mesh.Vertices[t[2]]);
                if (best.X >= lo.X - 0.05 && best.Y >= lo.Y - 0.05 && best.Z >= lo.Z - 0.05 && best.X <= hi.X + 0.05 && best.Y <= hi.Y + 0.05 && best.Z <= hi.Z + 0.05) return true;
            }
            return false;
        }
    }

    public sealed class StrengthLoad
    {
        public StrengthPlace Where;
        public Vec3 Force, Move;
        public string Said;
    }

    public sealed class StrengthAsk
    {
        public const double Line = ModelCheck.WallShell / 2;
        const double Gravity = 9.81;

        public readonly List<StrengthPlace> Held = new List<StrengthPlace>();
        public readonly List<StrengthLoad> Loads = new List<StrengthLoad>();
        public StrengthMaterial Material = StrengthMaterial.All[0];
        public double Walls = ModelCheck.WallShell, Infill = ModelCheck.Infill;
        public string Part;

        internal static bool Number(object o, out double v)
        {
            v = 0;
            if (o is double) { v = (double)o; return true; }
            string s = o as string;
            return s != null ? double.TryParse(s.Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) : o != null && !(o is bool) && double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        internal static bool Vector(object o, out Vec3 v)
        {
            v = new Vec3(0, 0, 0);
            List<object> l = o as List<object>;
            string s = o as string;
            if (s != null) { l = new List<object>(); foreach (string part in s.Trim('[', ']', ' ').Split(',')) l.Add(part); }
            double x, y, z;
            if (l == null || l.Count != 3 || !Number(l[0], out x) || !Number(l[1], out y) || !Number(l[2], out z)) return false;
            v = new Vec3(x, y, z);
            return true;
        }

        public static StrengthAsk Read(Dictionary<string, object> a, out string problem)
        {
            problem = null;
            StrengthAsk r = new StrengthAsk();
            object o;
            if (a.TryGetValue("part", out o) && o is string && ((string)o).Trim().Length > 0) r.Part = ((string)o).Trim();
            if (!a.TryGetValue("hold", out o) || o == null) { problem = "strength needs hold: where the part is held, like \"back\", \"z=0\" or [x, y, z, radius] for a screw"; return null; }
            List<object> places = o as List<object>;
            double n;
            if (places == null || (places.Count > 0 && Number(places[0], out n) && !(places[0] is string && StrengthPlace.IsName((string)places[0])))) places = new List<object> { o };
            foreach (object one in places)
            {
                StrengthPlace p = StrengthPlace.Read(one, out problem);
                if (p == null) return null;
                r.Held.Add(p);
            }
            if (!a.TryGetValue("loads", out o) || o == null) { problem = "strength needs loads, like [{\"at\": [40, 10, 5, 4], \"kg\": 2}]"; return null; }
            List<object> loads = o as List<object> ?? new List<object> { o };
            foreach (object one in loads)
            {
                Dictionary<string, object> d = one as Dictionary<string, object>;
                object at, by;
                if (d == null || !d.TryGetValue("at", out at)) { problem = "each load needs at (the place that is pushed) and kg, force or move"; return null; }
                StrengthLoad q = new StrengthLoad { Where = StrengthPlace.Read(at, out problem) };
                if (q.Where == null) return null;
                Vec3 v;
                if (d.TryGetValue("kg", out by) && Number(by, out n)) { q.Force = new Vec3(0, 0, -n * Gravity); q.Said = ModelCheck.Mm(n) + " kg"; }
                else if (d.TryGetValue("force", out by) && Vector(by, out v)) { q.Force = v; q.Said = ModelCheck.Mm(v.Length) + " N along " + ModelCheck.P(v.Normalized); }
                else if (d.TryGetValue("move", out by) && Vector(by, out v)) { q.Move = v; q.Said = "a push of " + ModelCheck.Mm(v.Length) + " mm along " + ModelCheck.P(v.Normalized); }
                else { problem = "the load at " + q.Where.Text + " needs kg (a weight), force ([x, y, z] in newtons) or move ([x, y, z] in mm)"; return null; }
                if (q.Force.Length + q.Move.Length <= 0) { problem = "the load at " + q.Where.Text + " is zero"; return null; }
                r.Loads.Add(q);
            }
            if (r.Loads.Count == 0) { problem = "strength needs at least one load"; return null; }
            if (r.Loads.Count > 1 && r.Loads.Exists(delegate(StrengthLoad q) { return q.Move.Length > 0; })) { problem = "a move is tested on its own, with no other load: hold one side and move the other by the whole distance it has to open"; return null; }
            if (a.TryGetValue("material", out o) && o != null)
            {
                string name = Convert.ToString(o, CultureInfo.InvariantCulture);
                if (name.Trim().ToLowerInvariant() == "tpu") { problem = "TPU and other rubbery filaments stretch instead of breaking, so a strength check says nothing about them"; return null; }
                r.Material = StrengthMaterial.Find(name);
                if (r.Material == null) { problem = "unknown material \"" + name + "\": use one of " + StrengthMaterial.Names; return null; }
            }
            if (a.TryGetValue("walls", out o) && Number(o, out n)) r.Walls = Math.Max(1, n) * Line;
            if (a.TryGetValue("infill", out o) && Number(o, out n)) r.Infill = Math.Max(0, Math.Min(1, n > 1 ? n / 100 : n));
            return r;
        }

        public string Says()
        {
            string s = Material.Name;
            if (Material.Printed) s += Infill >= 0.995 ? " printed solid, layers stacked along z" : " printed with " + ModelCheck.Mm(Walls / Line) + " walls and " + ModelCheck.Mm(Infill * 100) + "% infill, layers stacked along z";
            return s + "; held at " + string.Join(" and ", Held.ConvertAll(delegate(StrengthPlace p) { return p.Text; }).ToArray()) + "; " + string.Join(" and ", Loads.ConvertAll(delegate(StrengthLoad q) { return q.Said + " at " + q.Where.Text; }).ToArray());
        }
    }

    sealed class StrengthBrick
    {
        public readonly double[] K = new double[576];
        public readonly double[] D = new double[36];
        readonly double[] back = new double[9 * 24];
        readonly Vec3 h;

        public StrengthBrick(Vec3 cell, double e, double nu)
        {
            h = cell;
            double c = e / ((1 + nu) * (1 - 2 * nu));
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) D[6 * i + j] = i == j ? c * (1 - nu) : c * nu;
            for (int i = 3; i < 6; i++) D[7 * i] = c * (1 - 2 * nu) / 2;
            double g = 1 / Math.Sqrt(3), vol = cell.X * cell.Y * cell.Z / 8;
            double[] kaa = new double[81], kau = new double[9 * 24], b = new double[144], m = new double[54], db = new double[144], dm = new double[54];
            for (int p = 0; p < 8; p++)
            {
                double x = (p & 1) == 0 ? -g : g, y = (p & 2) == 0 ? -g : g, z = (p & 4) == 0 ? -g : g;
                Strain(x, y, z, b);
                Extra(x, y, z, m);
                Times(D, b, 6, 6, 24, db);
                Times(D, m, 6, 6, 9, dm);
                for (int i = 0; i < 24; i++) for (int j = 0; j < 24; j++) { double s = 0; for (int k = 0; k < 6; k++) s += b[24 * k + i] * db[24 * k + j]; K[24 * i + j] += s * vol; }
                for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++) { double s = 0; for (int k = 0; k < 6; k++) s += m[9 * k + i] * dm[9 * k + j]; kaa[9 * i + j] += s * vol; }
                for (int i = 0; i < 9; i++) for (int j = 0; j < 24; j++) { double s = 0; for (int k = 0; k < 6; k++) s += m[9 * k + i] * db[24 * k + j]; kau[24 * i + j] += s * vol; }
            }
            double[] a = (double[])kaa.Clone(), r = (double[])kau.Clone();
            for (int i = 0; i < 9; i++)
            {
                double d = a[10 * i];
                for (int j = 0; j < 9; j++) a[9 * i + j] /= d;
                for (int j = 0; j < 24; j++) r[24 * i + j] /= d;
                for (int k = 0; k < 9; k++)
                {
                    double q = a[9 * k + i];
                    if (k == i || q == 0) continue;
                    for (int j = 0; j < 9; j++) a[9 * k + j] -= q * a[9 * i + j];
                    for (int j = 0; j < 24; j++) r[24 * k + j] -= q * r[24 * i + j];
                }
            }
            for (int i = 0; i < r.Length; i++) back[i] = -r[i];
            for (int i = 0; i < 24; i++) for (int j = 0; j < 24; j++) { double s = 0; for (int k = 0; k < 9; k++) s += kau[24 * k + i] * back[24 * k + j]; K[24 * i + j] += s; }
        }

        void Strain(double x, double y, double z, double[] b)
        {
            Array.Clear(b, 0, b.Length);
            for (int a = 0; a < 8; a++)
            {
                double sx = (a & 1) == 0 ? -1 : 1, sy = (a & 2) == 0 ? -1 : 1, sz = (a & 4) == 0 ? -1 : 1;
                double dx = sx * (1 + sy * y) * (1 + sz * z) / (4 * h.X), dy = sy * (1 + sx * x) * (1 + sz * z) / (4 * h.Y), dz = sz * (1 + sx * x) * (1 + sy * y) / (4 * h.Z);
                int c = 3 * a;
                b[c] = dx; b[24 + c + 1] = dy; b[48 + c + 2] = dz;
                b[72 + c] = dy; b[72 + c + 1] = dx;
                b[96 + c + 1] = dz; b[96 + c + 2] = dy;
                b[120 + c] = dz; b[120 + c + 2] = dx;
            }
        }

        void Extra(double x, double y, double z, double[] m)
        {
            Array.Clear(m, 0, m.Length);
            double[] d = { -4 * x / h.X, -4 * y / h.Y, -4 * z / h.Z };
            for (int k = 0; k < 3; k++)
            {
                int c = 3 * k;
                if (k == 0) { m[c] = d[0]; m[27 + c + 1] = d[0]; m[45 + c + 2] = d[0]; }
                if (k == 1) { m[9 + c + 1] = d[1]; m[27 + c] = d[1]; m[36 + c + 2] = d[1]; }
                if (k == 2) { m[18 + c + 2] = d[2]; m[36 + c + 1] = d[2]; m[45 + c] = d[2]; }
            }
        }

        static void Times(double[] a, double[] b, int n, int k, int m, double[] r)
        {
            for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) { double s = 0; for (int q = 0; q < k; q++) s += a[k * i + q] * b[m * q + j]; r[m * i + j] = s; }
        }

        public double[][] StressAt(double g)
        {
            double[][] r = new double[8][];
            double[] b = new double[144], m = new double[54], full = new double[144];
            for (int p = 0; p < 8; p++)
            {
                double x = (p & 1) == 0 ? -g : g, y = (p & 2) == 0 ? -g : g, z = (p & 4) == 0 ? -g : g;
                Strain(x, y, z, b);
                Extra(x, y, z, m);
                for (int i = 0; i < 6; i++) for (int j = 0; j < 24; j++) { double s = b[24 * i + j]; for (int k = 0; k < 9; k++) s += m[9 * i + k] * back[24 * k + j]; full[24 * i + j] = s; }
                r[p] = new double[144];
                Times(D, full, 6, 6, 24, r[p]);
            }
            return r;
        }
    }

    sealed class Skyline
    {
        public readonly int N;
        readonly int[] first, at;
        double[] a;

        public Skyline(int[] first)
        {
            this.first = first;
            N = first.Length;
            at = new int[N];
            int all = 0;
            for (int i = 0; i < N; i++) { at[i] = all - first[i]; all += i - first[i] + 1; }
            a = new double[all];
        }

        public void Add(int i, int j, double v) { if (j <= i) a[at[i] + j] += v; }

        public void Factor()
        {
            for (int i = 0; i < N; i++)
            {
                int f = first[i], ai = at[i];
                double was = a[ai + i];
                for (int j = f; j < i; j++)
                {
                    int g = first[j], aj = at[j];
                    double s = a[ai + j];
                    for (int k = Math.Max(f, g); k < j; k++) s -= a[ai + k] * a[aj + k];
                    a[ai + j] = s / a[aj + j];
                }
                double d = was;
                for (int k = f; k < i; k++) d -= a[ai + k] * a[ai + k];
                a[ai + i] = d > 1e-9 * was ? Math.Sqrt(d) : 1e150;
            }
        }

        public void Solve(double[] x)
        {
            for (int i = 0; i < N; i++) { int ai = at[i]; double s = x[i]; for (int k = first[i]; k < i; k++) s -= a[ai + k] * x[k]; x[i] = s / a[ai + i]; }
            for (int i = N - 1; i >= 0; i--) { int ai = at[i]; double s = x[i] /= a[ai + i]; for (int k = first[i]; k < i; k++) x[k] -= a[ai + k] * s; }
        }
    }

    sealed class StrengthLevel
    {
        public int Nx, Ny, Nz, N;
        public Vec3 Cell;
        public int[] Elem, Slab, Spot;
        public double[] Part, Own, Diag, Spring;
        public double[][] K;
        public double Top;
        public double[] R, X, T, P;
        public int[] Up;
        public float[] By;

        public void Apply(double[] u, double[] r)
        {
            Array.Clear(r, 0, 3 * N);
            for (int turn = 0; turn < 2; turn++)
            {
                int from = turn, half = (Nz - turn + 1) / 2;
                if (Part.Length < 600) for (int s = 0; s < half; s++) Layer(2 * s + from, u, r);
                else Parallel.For(0, half, delegate(int s) { Layer(2 * s + from, u, r); });
            }
            if (Spring != null) for (int i = 0; i < N; i++) if (Spring[i] != 0) { r[3 * i] += Spring[i] * u[3 * i]; r[3 * i + 1] += Spring[i] * u[3 * i + 1]; r[3 * i + 2] += Spring[i] * u[3 * i + 2]; }
        }

        void Layer(int k, double[] u, double[] r)
        {
            if (k >= Nz) return;
            double[] v = new double[24];
            for (int e = Slab[k]; e < Slab[k + 1]; e++)
            {
                int b = 8 * e;
                for (int q = 0; q < 8; q++) { int n = 3 * Elem[b + q]; v[3 * q] = u[n]; v[3 * q + 1] = u[n + 1]; v[3 * q + 2] = u[n + 2]; }
                double[] m = K != null ? K[e] : Own;
                double f = K != null ? 1 : Part[e];
                int at = 0;
                for (int q = 0; q < 8; q++)
                {
                    int n = 3 * Elem[b + q];
                    for (int d = 0; d < 3; d++, at += 24)
                    {
                        double s = m[at] * v[0] + m[at + 1] * v[1] + m[at + 2] * v[2] + m[at + 3] * v[3] + m[at + 4] * v[4] + m[at + 5] * v[5] + m[at + 6] * v[6] + m[at + 7] * v[7];
                        s += m[at + 8] * v[8] + m[at + 9] * v[9] + m[at + 10] * v[10] + m[at + 11] * v[11] + m[at + 12] * v[12] + m[at + 13] * v[13] + m[at + 14] * v[14] + m[at + 15] * v[15];
                        s += m[at + 16] * v[16] + m[at + 17] * v[17] + m[at + 18] * v[18] + m[at + 19] * v[19] + m[at + 20] * v[20] + m[at + 21] * v[21] + m[at + 22] * v[22] + m[at + 23] * v[23];
                        r[n + d] += f * s;
                    }
                }
            }
        }

        public void Ready()
        {
            Diag = new double[3 * N];
            for (int e = 0; e < Part.Length; e++)
            {
                double[] m = K != null ? K[e] : Own;
                double f = K != null ? 1 : Part[e];
                for (int q = 0; q < 24; q++) Diag[3 * Elem[8 * e + q / 3] + q % 3] += f * m[25 * q];
            }
            if (Spring != null) for (int i = 0; i < N; i++) for (int d = 0; d < 3; d++) Diag[3 * i + d] += Spring[i];
            for (int i = 0; i < Diag.Length; i++) Diag[i] = Diag[i] > 0 ? 1 / Diag[i] : 0;
            R = new double[3 * N]; X = new double[3 * N]; T = new double[3 * N]; P = new double[3 * N];
            Random rnd = new Random(5);
            for (int i = 0; i < X.Length; i++) X[i] = rnd.NextDouble() - 0.5;
            for (int turn = 0; turn < 10; turn++)
            {
                Apply(X, T);
                double big = 0, a = 0, b = 0;
                for (int i = 0; i < T.Length; i++) { T[i] *= Diag[i]; big = Math.Max(big, Math.Abs(T[i])); a += T[i] * X[i]; b += X[i] * X[i]; }
                Top = a / Math.Max(1e-300, b);
                if (big <= 0) { Top = 1; break; }
                for (int i = 0; i < T.Length; i++) X[i] = T[i] / big;
            }
            Top *= 1.2;
        }

        public void Smooth(double[] x, double[] b, int steps, bool fresh)
        {
            double hi = Top, lo = Top / 6, mid = (hi + lo) / 2, half = (hi - lo) / 2, sigma = mid / half, rho = 1 / sigma;
            if (fresh) { Array.Clear(x, 0, x.Length); Array.Copy(b, T, b.Length); }
            else { Apply(x, T); for (int i = 0; i < T.Length; i++) T[i] = b[i] - T[i]; }
            for (int i = 0; i < T.Length; i++) P[i] = Diag[i] * T[i] / mid;
            for (int k = 0; ; k++)
            {
                for (int i = 0; i < x.Length; i++) x[i] += P[i];
                if (k == steps - 1) return;
                Apply(x, T);
                double next = 1 / (2 * sigma - rho), c1 = next * rho, c2 = 2 * next / half;
                for (int i = 0; i < P.Length; i++) P[i] = c1 * P[i] + c2 * Diag[i] * (b[i] - T[i]);
                rho = next;
            }
        }

        public StrengthLevel Coarser()
        {
            double least = Math.Min(Nx > 1 ? Cell.X : 1e300, Math.Min(Ny > 1 ? Cell.Y : 1e300, Nz > 1 ? Cell.Z : 1e300));
            int fx = Nx > 1 && Cell.X < 1.6 * least ? 2 : 1, fy = Ny > 1 && Cell.Y < 1.6 * least ? 2 : 1, fz = Nz > 1 && Cell.Z < 1.6 * least ? 2 : 1;
            StrengthLevel c = new StrengthLevel { Nx = (Nx + fx - 1) / fx, Ny = (Ny + fy - 1) / fy, Nz = (Nz + fz - 1) / fz, Cell = new Vec3(Cell.X * fx, Cell.Y * fy, Cell.Z * fz) };
            double[][] w = new double[8][];
            double[][] ready = K == null ? new double[8][] : null;
            for (int o = 0; o < 8; o++)
            {
                if ((fx == 1 && (o & 1) != 0) || (fy == 1 && (o & 2) != 0) || (fz == 1 && (o & 4) != 0)) continue;
                w[o] = new double[64];
                for (int a = 0; a < 8; a++)
                {
                    double x = ((o & 1) + (a & 1)) / (double)fx, y = (((o >> 1) & 1) + ((a >> 1) & 1)) / (double)fy, z = ((o >> 2) + (a >> 2)) / (double)fz;
                    for (int q = 0; q < 8; q++) w[o][8 * a + q] = ((q & 1) == 0 ? 1 - x : x) * ((q & 2) == 0 ? 1 - y : y) * ((q & 4) == 0 ? 1 - z : z);
                }
                if (ready != null) { ready[o] = new double[576]; Squeeze(Own, w[o], ready[o]); }
            }
            int[] at = new int[c.Nx * c.Ny * c.Nz];
            int[] parent = new int[Part.Length], child = new int[Part.Length];
            for (int e = 0; e < parent.Length; e++)
            {
                int n = Spot[Elem[8 * e]], i = n % (Nx + 1), j = n / (Nx + 1) % (Ny + 1), k = n / ((Nx + 1) * (Ny + 1));
                child[e] = i % fx | j % fy << 1 | k % fz << 2;
                parent[e] = (k / fz * c.Ny + j / fy) * c.Nx + i / fx;
                at[parent[e]] = 1;
            }
            List<int> cells = new List<int>();
            c.Slab = new int[c.Nz + 1];
            for (int g = 0; g < at.Length; g++) { if (g % (c.Nx * c.Ny) == 0) c.Slab[g / (c.Nx * c.Ny)] = cells.Count; if (at[g] != 0) { at[g] = cells.Count; cells.Add(g); } }
            c.Slab[c.Nz] = cells.Count;
            c.K = new double[cells.Count][];
            c.Part = new double[cells.Count];
            for (int i = 0; i < c.K.Length; i++) c.K[i] = new double[576];
            for (int e = 0; e < parent.Length; e++) parent[e] = at[parent[e]];
            for (int turn = 0; turn < 2; turn++)
            {
                int from = turn;
                Parallel.For(0, (c.Nz - turn + 1) / 2, delegate(int half)
                {
                    int z = 2 * half + from;
                    if (z >= c.Nz) return;
                    for (int e = Slab[z * fz]; e < Slab[Math.Min(Nz, z * fz + fz)]; e++)
                    {
                        double[] k = c.K[parent[e]];
                        if (ready == null) { Squeeze(K[e], w[child[e]], k); continue; }
                        double[] r = ready[child[e]];
                        double s = Part[e];
                        for (int i = 0; i < 576; i++) k[i] += s * r[i];
                    }
                });
            }
            int[] id = new int[(c.Nx + 1) * (c.Ny + 1) * (c.Nz + 1)];
            for (int i = 0; i < id.Length; i++) id[i] = -1;
            c.Elem = new int[8 * cells.Count];
            List<int> spots = new List<int>();
            for (int e = 0; e < cells.Count; e++)
            {
                int g = cells[e], i = g % c.Nx, j = g / c.Nx % c.Ny, k = g / (c.Nx * c.Ny);
                for (int q = 0; q < 8; q++)
                {
                    int n = ((k + (q >> 2)) * (c.Ny + 1) + j + ((q >> 1) & 1)) * (c.Nx + 1) + i + (q & 1);
                    if (id[n] < 0) { id[n] = spots.Count; spots.Add(n); }
                    c.Elem[8 * e + q] = id[n];
                }
            }
            c.Spot = spots.ToArray();
            c.N = c.Spot.Length;
            Up = new int[8 * N];
            By = new float[8 * N];
            bool[] done = new bool[N];
            for (int e = 0; e < parent.Length; e++)
                for (int a = 0; a < 8; a++)
                {
                    int n = Elem[8 * e + a];
                    if (done[n]) continue;
                    done[n] = true;
                    double[] by = w[child[e]];
                    for (int q = 0; q < 8; q++) { Up[8 * n + q] = c.Elem[8 * parent[e] + q]; By[8 * n + q] = (float)by[8 * a + q]; }
                    if (Spring == null || Spring[n] == 0) continue;
                    double[] k = c.K[parent[e]];
                    for (int q = 0; q < 8; q++) for (int p = 0; p < 8; p++) { double s = Spring[n] * by[8 * a + q] * by[8 * a + p]; for (int d = 0; d < 3; d++) k[24 * (3 * q + d) + 3 * p + d] += s; }
                }
            return c;
        }

        static void Squeeze(double[] k, double[] w, double[] into)
        {
            double[] half = new double[576];
            for (int i = 0; i < 24; i++)
                for (int b = 0; b < 8; b++)
                {
                    int from = 24 * i + 3 * b;
                    double x = k[from], y = k[from + 1], z = k[from + 2];
                    for (int q = 0; q < 8; q++) { double v = w[8 * b + q]; if (v == 0) continue; int to = 24 * i + 3 * q; half[to] += v * x; half[to + 1] += v * y; half[to + 2] += v * z; }
                }
            for (int a = 0; a < 8; a++)
                for (int q = 0; q < 8; q++)
                {
                    double v = w[8 * a + q];
                    if (v == 0) continue;
                    for (int d = 0; d < 3; d++) { int from = 24 * (3 * a + d), to = 24 * (3 * q + d); for (int j = 0; j < 24; j++) into[to + j] += v * half[from + j]; }
                }
        }

        public Skyline Whole()
        {
            int[] first = new int[3 * N];
            for (int i = 0; i < first.Length; i++) first[i] = i;
            for (int e = 0; e < Part.Length; e++)
            {
                int least = int.MaxValue;
                for (int q = 0; q < 8; q++) least = Math.Min(least, 3 * Elem[8 * e + q]);
                for (int q = 0; q < 24; q++) { int i = 3 * Elem[8 * e + q / 3] + q % 3; first[i] = Math.Min(first[i], least); }
            }
            Skyline s = new Skyline(first);
            for (int e = 0; e < Part.Length; e++)
            {
                double[] k = K != null ? K[e] : Own;
                double f = K != null ? 1 : Part[e];
                for (int i = 0; i < 24; i++) for (int j = 0; j < 24; j++) s.Add(3 * Elem[8 * e + i / 3] + i % 3, 3 * Elem[8 * e + j / 3] + j % 3, f * k[24 * i + j]);
            }
            if (Spring != null) for (int i = 0; i < 3 * N; i++) s.Add(i, i, Spring[i / 3]);
            s.Factor();
            return s;
        }
    }

    sealed class StrengthBlocks
    {
        readonly int[] of;
        readonly Vec3[] arm;
        readonly Skyline a;
        readonly double[] b;

        public StrengthBlocks(StrengthGrid g, StrengthLevel l, int most)
        {
            int n = l.N;
            double size = Math.Pow(n * g.Size * g.Size * g.Size / most, 1.0 / 3);
            int[] root = new int[n], block = new int[n];
            int count;
            for (; ; size *= 1.15)
            {
                int bx = Math.Max(1, (int)Math.Round(size / g.Cell.X)), by = Math.Max(1, (int)Math.Round(size / g.Cell.Y)), bz = Math.Max(1, (int)Math.Round(size / g.Cell.Z));
                for (int i = 0; i < n; i++)
                {
                    int s = l.Spot[i], x = s % (l.Nx + 1), y = s / (l.Nx + 1) % (l.Ny + 1), z = s / ((l.Nx + 1) * (l.Ny + 1));
                    block[i] = (z / bz * (l.Ny / by + 1) + y / by) * (l.Nx / bx + 1) + x / bx;
                    root[i] = i;
                }
                for (int e = 0; e < l.Part.Length; e++)
                    for (int q = 1; q < 8; q++)
                        for (int p = 0; p < q; p++)
                        {
                            int i = l.Elem[8 * e + q], j = l.Elem[8 * e + p];
                            if (block[i] != block[j]) continue;
                            i = Surface.Root(root, i); j = Surface.Root(root, j);
                            if (i != j) root[i] = j;
                        }
                count = 0;
                for (int i = 0; i < n; i++) if (root[i] == i) count++;
                if (count <= 1.3 * most) break;
            }
            Vec3[] mid = new Vec3[n];
            int[] many = new int[n];
            for (int i = 0; i < n; i++) { int r = Surface.Root(root, i); mid[r] = mid[r] + g.Place[i]; many[r]++; }
            Vec3 span = new Vec3(l.Nx * g.Cell.X, l.Ny * g.Cell.Y, l.Nz * g.Cell.Z);
            List<int> heads = new List<int>();
            for (int i = 0; i < n; i++) if (root[i] == i) { mid[i] = mid[i] / many[i]; heads.Add(i); }
            Func<int, double> along = delegate(int i) { return span.X >= span.Y && span.X >= span.Z ? mid[i].X : span.Y >= span.Z ? mid[i].Y : mid[i].Z; };
            heads.Sort(delegate(int i, int j) { int c = along(i).CompareTo(along(j)); return c != 0 ? c : i.CompareTo(j); });
            int[] rank = new int[n];
            for (int i = 0; i < heads.Count; i++) rank[heads[i]] = i;
            of = new int[n];
            arm = new Vec3[n];
            for (int i = 0; i < n; i++) { int r = Surface.Root(root, i); of[i] = rank[r]; arm[i] = (g.Place[i] - mid[r]) / size; }
            int[] first = new int[6 * count];
            for (int i = 0; i < first.Length; i++) first[i] = i / 6 * 6;
            for (int e = 0; e < l.Part.Length; e++)
            {
                int least = int.MaxValue;
                for (int q = 0; q < 8; q++) least = Math.Min(least, of[l.Elem[8 * e + q]]);
                for (int q = 0; q < 8; q++) for (int d = 0; d < 6; d++) { int i = 6 * of[l.Elem[8 * e + q]] + d; first[i] = Math.Min(first[i], 6 * least); }
            }
            a = new Skyline(first);
            b = new double[6 * count];
            double[] kt = new double[24 * 48], t = new double[8 * 18];
            int[] slot = new int[8], who = new int[8];
            for (int e = 0; e < l.Part.Length; e++)
            {
                int m = 0;
                for (int q = 0; q < 8; q++)
                {
                    int o = of[l.Elem[8 * e + q]], s = 0;
                    while (s < m && who[s] != o) s++;
                    if (s == m) who[m++] = o;
                    slot[q] = s;
                }
                if (m == 1) continue;
                for (int q = 0; q < 8; q++) Turn(arm[l.Elem[8 * e + q]], t, 18 * q);
                Array.Clear(kt, 0, kt.Length);
                for (int i = 0; i < 24; i++)
                    for (int q = 0; q < 8; q++)
                        for (int d = 0; d < 3; d++) { double v = l.Own[24 * i + 3 * q + d]; int to = 48 * i + 6 * slot[q], from = 18 * q + 6 * d; for (int c = 0; c < 6; c++) kt[to + c] += v * t[from + c]; }
                for (int p = 0; p < 8; p++)
                    for (int d = 0; d < 3; d++)
                        for (int c = 0; c < 6; c++)
                        {
                            double v = l.Part[e] * t[18 * p + 6 * d + c];
                            if (v == 0) continue;
                            int row = 6 * who[slot[p]] + c, from = 48 * (3 * p + d);
                            for (int s = 0; s < m; s++) for (int j = 0; j < 6; j++) a.Add(row, 6 * who[s] + j, v * kt[from + 6 * s + j]);
                        }
            }
            for (int i = 0; i < n; i++)
            {
                if (l.Spring[i] == 0) continue;
                Turn(arm[i], t, 0);
                for (int d = 0; d < 3; d++) for (int c = 0; c < 6; c++) for (int j = 0; j < 6; j++) a.Add(6 * of[i] + c, 6 * of[i] + j, l.Spring[i] * t[6 * d + c] * t[6 * d + j]);
            }
            a.Factor();
        }

        static void Turn(Vec3 r, double[] t, int at)
        {
            Array.Clear(t, at, 18);
            t[at] = t[at + 7] = t[at + 14] = 1;
            t[at + 4] = r.Z; t[at + 5] = -r.Y;
            t[at + 9] = -r.Z; t[at + 11] = r.X;
            t[at + 15] = r.Y; t[at + 16] = -r.X;
        }

        public void Correct(double[] r, double[] z)
        {
            Array.Clear(b, 0, b.Length);
            for (int i = 0; i < of.Length; i++)
            {
                int o = 6 * of[i];
                double x = r[3 * i], y = r[3 * i + 1], w = r[3 * i + 2];
                Vec3 q = arm[i];
                b[o] += x; b[o + 1] += y; b[o + 2] += w;
                b[o + 3] += q.Y * w - q.Z * y; b[o + 4] += q.Z * x - q.X * w; b[o + 5] += q.X * y - q.Y * x;
            }
            a.Solve(b);
            for (int i = 0; i < of.Length; i++)
            {
                int o = 6 * of[i];
                Vec3 q = arm[i];
                z[3 * i] += b[o] + b[o + 4] * q.Z - b[o + 5] * q.Y;
                z[3 * i + 1] += b[o + 1] + b[o + 5] * q.X - b[o + 3] * q.Z;
                z[3 * i + 2] += b[o + 2] + b[o + 3] * q.Y - b[o + 4] * q.X;
            }
        }
    }

    sealed class StrengthGrid
    {
        const double Least = 0.04, Blunt = 0.8;
        static readonly double Gauss = 1 / Math.Sqrt(3);

        public readonly Vec3 Origin, Cell;
        public readonly int Nx, Ny, Nz;
        public readonly double Size;
        public int[] Elem, Slab, Cells, IdOf, At;
        public double[] Part, Own, Weight, Move;
        public Vec3[] Place;
        public bool[] Rim, Hot, Near;
        public int Rounds;
        float[] stress;

        public StrengthGrid(Mesh mesh, Box3 box, int nx, int ny, int nz)
        {
            Nx = nx; Ny = ny; Nz = nz;
            Origin = box.Min;
            Cell = new Vec3(box.Size.X / nx, box.Size.Y / ny, box.Size.Z / nz);
            Size = Math.Pow(Cell.X * Cell.Y * Cell.Z, 1.0 / 3);
            const int sub = 4;
            int w = nx * sub, h = ny * sub;
            double hx = Cell.X / sub, hy = Cell.Y / sub, ox = Origin.X + hx * 0.50037, oy = Origin.Y + hy * 0.49971;
            int[] at = new int[w * h + 1];
            float[] zs = null;
            sbyte[] ways = null;
            for (int turn = 0; turn < 2; turn++)
            {
                foreach (int[] t in mesh.Triangles)
                {
                    Vec3 p = mesh.Vertices[t[0]], q = mesh.Vertices[t[1]], r = mesh.Vertices[t[2]];
                    double d = (q.X - p.X) * (r.Y - p.Y) - (r.X - p.X) * (q.Y - p.Y);
                    if (Math.Abs(d) < 1e-18) continue;
                    int i0 = Math.Max(0, (int)Math.Ceiling((Math.Min(p.X, Math.Min(q.X, r.X)) - ox) / hx)), i1 = Math.Min(w - 1, (int)Math.Floor((Math.Max(p.X, Math.Max(q.X, r.X)) - ox) / hx));
                    int j0 = Math.Max(0, (int)Math.Ceiling((Math.Min(p.Y, Math.Min(q.Y, r.Y)) - oy) / hy)), j1 = Math.Min(h - 1, (int)Math.Floor((Math.Max(p.Y, Math.Max(q.Y, r.Y)) - oy) / hy));
                    for (int j = j0; j <= j1; j++)
                        for (int i = i0; i <= i1; i++)
                        {
                            double x = ox + i * hx, y = oy + j * hy;
                            double u = ((q.X - x) * (r.Y - y) - (r.X - x) * (q.Y - y)) / d, v = ((r.X - x) * (p.Y - y) - (p.X - x) * (r.Y - y)) / d;
                            if (u < 0 || v < 0 || u + v > 1) continue;
                            int c = j * w + i;
                            if (turn == 0) { at[c + 1]++; continue; }
                            zs[at[c]] = (float)((u * p.Z + v * q.Z + (1 - u - v) * r.Z - Origin.Z) / Cell.Z);
                            ways[at[c]++] = (sbyte)(d < 0 ? 1 : -1);
                        }
                }
                if (turn == 0) { for (int c = 0; c < w * h; c++) at[c + 1] += at[c]; zs = new float[at[w * h]]; ways = new sbyte[zs.Length]; }
            }
            float[] fill = new float[nx * ny * nz];
            for (int c = 0, from = 0; c < w * h; c++)
            {
                int to = at[c];
                if (to - from > 1)
                {
                    Array.Sort(zs, ways, from, to - from);
                    int cell = c / w / sub * nx + c % w / sub, deep = 0;
                    for (int k = from; k < to; k++)
                    {
                        bool open = deep > 0;
                        deep += ways[k];
                        if (!open || k == from) continue;
                        double z0 = Math.Max(0, zs[k - 1]), z1 = Math.Min(nz, zs[k]);
                        for (int z = (int)Math.Floor(z0); z < nz && z < z1; z++) fill[z * nx * ny + cell] += (float)(Math.Max(0, Math.Min(z1, z + 1) - Math.Max(z0, z)) / (sub * sub));
                    }
                }
                from = to;
            }
            List<int> on = new List<int>();
            Slab = new int[nz + 1];
            for (int k = 0; k < nz; k++)
            {
                Slab[k] = on.Count;
                for (int i = k * nx * ny; i < (k + 1) * nx * ny; i++) if (fill[i] >= Least) on.Add(i);
            }
            Slab[nz] = on.Count;
            Cells = on.ToArray();
            Part = new double[Cells.Length];
            for (int e = 0; e < Part.Length; e++) Part[e] = Math.Min(1, fill[Cells[e]]);
            Number();
        }

        void Number()
        {
            IdOf = new int[(Nx + 1) * (Ny + 1) * (Nz + 1)];
            for (int i = 0; i < IdOf.Length; i++) IdOf[i] = -1;
            List<Vec3> places = new List<Vec3>();
            Elem = new int[8 * Cells.Length];
            for (int e = 0; e < Cells.Length; e++)
            {
                int c = Cells[e], i = c % Nx, j = c / Nx % Ny, k = c / (Nx * Ny);
                for (int q = 0; q < 8; q++)
                {
                    int x = i + (q & 1), y = j + ((q >> 1) & 1), z = k + (q >> 2), g = (z * (Ny + 1) + y) * (Nx + 1) + x;
                    if (IdOf[g] < 0) { IdOf[g] = places.Count; places.Add(new Vec3(Origin.X + x * Cell.X, Origin.Y + y * Cell.Y, Origin.Z + z * Cell.Z)); }
                    Elem[8 * e + q] = IdOf[g];
                }
            }
            Place = places.ToArray();
            Weight = new double[Place.Length];
            for (int e = 0; e < Part.Length; e++) for (int q = 0; q < 8; q++) Weight[Elem[8 * e + q]] += Part[e];
            Rim = new bool[Place.Length];
            for (int i = 0; i < Rim.Length; i++) Rim[i] = Weight[i] < 7.8;
            At = new int[Nx * Ny * Nz];
            for (int i = 0; i < At.Length; i++) At[i] = -1;
            for (int e = 0; e < Cells.Length; e++) At[Cells[e]] = e;
        }

        public bool[] Reached(IEnumerable<int> from)
        {
            int[] root = new int[Place.Length];
            for (int i = 0; i < root.Length; i++) root[i] = i;
            for (int e = 0; e < Part.Length; e++)
                for (int q = 1; q < 8; q++)
                {
                    int a = Surface.Root(root, Elem[8 * e]), b = Surface.Root(root, Elem[8 * e + q]);
                    if (a != b) root[a] = b;
                }
            HashSet<int> safe = new HashSet<int>();
            foreach (int i in from) safe.Add(Surface.Root(root, i));
            bool[] r = new bool[root.Length];
            for (int i = 0; i < r.Length; i++) r[i] = safe.Contains(Surface.Root(root, i));
            return r;
        }

        public void Keep(bool[] nodes)
        {
            List<int> cells = new List<int>();
            List<double> part = new List<double>();
            int[] slab = new int[Nz + 1];
            for (int k = 0; k < Nz; k++)
            {
                slab[k] = cells.Count;
                for (int e = Slab[k]; e < Slab[k + 1]; e++) if (nodes[Elem[8 * e]]) { cells.Add(Cells[e]); part.Add(Part[e]); }
            }
            slab[Nz] = cells.Count;
            Slab = slab;
            Cells = cells.ToArray();
            Part = part.ToArray();
            Number();
        }

        public Vec3 Middle(int e) { int c = Cells[e]; return new Vec3(Origin.X + (c % Nx + 0.5) * Cell.X, Origin.Y + (c / Nx % Ny + 0.5) * Cell.Y, Origin.Z + (c / (Nx * Ny) + 0.5) * Cell.Z); }

        public void Print(MeshIndex ix, StrengthAsk ask)
        {
            Own = (double[])Part.Clone();
            if (!ask.Material.Printed || ask.Infill >= 0.995) return;
            double thin = Math.Pow(Math.Max(0.02, ask.Infill), 1.5), h = Size;
            Parallel.For(0, Own.Length, delegate(int e)
            {
                double d = (Part[e] - 0.5) * h;
                Vec3 p = Middle(e), q;
                if (Part[e] > 0.999) d = ix.Nearest(p, ask.Walls + h, out q) ? (p - q).Length : ask.Walls + h;
                double from = Math.Max(0, d - h / 2), to = d + h / 2, shell = to - from < 1e-9 ? 1 : Math.Max(0, Math.Min(1, (Math.Min(ask.Walls, to) - from) / (to - from)));
                Own[e] *= shell + (1 - shell) * thin;
            });
        }

        public bool Solve(StrengthBrick brick, double[] spring, double[] f, bool whole, Action check)
        {
            int n = Place.Length;
            int[] spot = new int[n];
            for (int g = 0; g < IdOf.Length; g++) if (IdOf[g] >= 0) spot[IdOf[g]] = g;
            List<StrengthLevel> levels = new List<StrengthLevel> { new StrengthLevel { Nx = Nx, Ny = Ny, Nz = Nz, N = n, Cell = Cell, Elem = Elem, Slab = Slab, Spot = spot, Part = Own, Own = brick.K, Spring = spring } };
            levels[0].Ready();
            while (levels[levels.Count - 1].N > 300 && levels.Count < 12)
            {
                check();
                StrengthLevel last = levels[levels.Count - 1], c = last.Coarser();
                if (c.N >= last.N) break;
                c.Ready();
                levels.Add(c);
            }
            StrengthLevel end = levels[levels.Count - 1];
            Skyline last1 = end.N <= 900 ? end.Whole() : null;
            check();
            StrengthBlocks blocks = whole && n > 900 ? new StrengthBlocks(this, levels[0], 260) : null;
            double[] x = new double[3 * n], r = (double[])f.Clone(), z = new double[3 * n], p = new double[3 * n], q = new double[3 * n];
            double start = Math.Sqrt(Dot(r, r)), rz = 0;
            Move = x;
            if (start <= 0) return true;
            if (blocks != null) { blocks.Correct(r, x); levels[0].Apply(x, q); for (int i = 0; i < r.Length; i++) r[i] -= q[i]; }
            for (Rounds = 1; Rounds < 400; Rounds++)
            {
                if (Rounds % 4 == 0) check();
                Cycle(levels, 0, z, r, last1);
                if (blocks != null) { levels[0].Apply(z, q); for (int i = 0; i < q.Length; i++) q[i] = r[i] - q[i]; blocks.Correct(q, z); }
                double was = rz;
                rz = Dot(r, z);
                double beta = Rounds == 1 ? 0 : rz / was;
                for (int i = 0; i < p.Length; i++) p[i] = z[i] + beta * p[i];
                levels[0].Apply(p, q);
                double pq = Dot(p, q);
                if (!(pq > 0)) break;
                double a = rz / pq;
                for (int i = 0; i < p.Length; i++) { x[i] += a * p[i]; r[i] -= a * q[i]; }
                if (Math.Sqrt(Dot(r, r)) < 1e-5 * start) return true;
            }
            return Math.Sqrt(Dot(r, r)) < 1e-3 * start;
        }

        static double Dot(double[] a, double[] b) { double s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * b[i]; return s; }

        static void Cycle(List<StrengthLevel> levels, int at, double[] x, double[] b, Skyline last)
        {
            StrengthLevel l = levels[at];
            if (at == levels.Count - 1)
            {
                if (last != null) { Array.Copy(b, x, b.Length); last.Solve(x); }
                else l.Smooth(x, b, 24, true);
                return;
            }
            l.Smooth(x, b, 2, true);
            l.Apply(x, l.T);
            StrengthLevel c = levels[at + 1];
            Array.Clear(c.R, 0, c.R.Length);
            for (int i = 0; i < l.N; i++)
            {
                double rx = b[3 * i] - l.T[3 * i], ry = b[3 * i + 1] - l.T[3 * i + 1], rz = b[3 * i + 2] - l.T[3 * i + 2];
                for (int q = 8 * i; q < 8 * i + 8; q++) { double w = l.By[q]; if (w == 0) continue; int n = 3 * l.Up[q]; c.R[n] += w * rx; c.R[n + 1] += w * ry; c.R[n + 2] += w * rz; }
            }
            Cycle(levels, at + 1, c.X, c.R, last);
            for (int i = 0; i < l.N; i++)
                for (int q = 8 * i; q < 8 * i + 8; q++) { double w = l.By[q]; if (w == 0) continue; int n = 3 * l.Up[q]; x[3 * i] += w * c.X[n]; x[3 * i + 1] += w * c.X[n + 1]; x[3 * i + 2] += w * c.X[n + 2]; }
            l.Smooth(x, b, 2, false);
        }

        public void Stresses(StrengthBrick brick)
        {
            double[][] at = brick.StressAt(Gauss);
            stress = new float[48 * Part.Length];
            Parallel.For(0, Nz, delegate(int k)
            {
                double[] v = new double[24];
                for (int e = Slab[k]; e < Slab[k + 1]; e++)
                {
                    for (int q = 0; q < 24; q++) v[q] = Move[3 * Elem[8 * e + q / 3] + q % 3];
                    for (int p = 0; p < 8; p++)
                        for (int i = 0; i < 6; i++) { double s = 0; for (int j = 0; j < 24; j++) s += at[p][24 * i + j] * v[j]; stress[48 * e + 6 * p + i] = (float)s; }
                }
            });
        }

        public void Warm(IEnumerable<int> from)
        {
            Near = new bool[Place.Length];
            foreach (int i in from) Near[i] = true;
            bool[] now = (bool[])Near.Clone(), next = new bool[Place.Length];
            Hot = new bool[Part.Length];
            for (int turn = 0; turn < 2; turn++)
            {
                for (int e = 0; e < Part.Length; e++)
                {
                    bool any = false;
                    for (int q = 0; q < 8 && !any; q++) any = now[Elem[8 * e + q]];
                    if (!any) continue;
                    Hot[e] = true;
                    for (int q = 0; q < 8; q++) next[Elem[8 * e + q]] = true;
                }
                for (int i = 0; i < next.Length; i++) if (next[i]) now[i] = true;
            }
        }

        public int CellAt(Vec3 p)
        {
            int i = Math.Max(0, Math.Min(Nx - 1, (int)((p.X - Origin.X) / Cell.X))), j = Math.Max(0, Math.Min(Ny - 1, (int)((p.Y - Origin.Y) / Cell.Y))), k = Math.Max(0, Math.Min(Nz - 1, (int)((p.Z - Origin.Z) / Cell.Z)));
            return (k * Ny + j) * Nx + i;
        }

        public bool IsHot(Vec3 p)
        {
            int c = CellAt(p), i = c % Nx, j = c / Nx % Ny, k = c / (Nx * Ny);
            for (int z = Math.Max(0, k - 1); z <= Math.Min(Nz - 1, k + 1); z++)
                for (int y = Math.Max(0, j - 1); y <= Math.Min(Ny - 1, j + 1); y++)
                    for (int x = Math.Max(0, i - 1); x <= Math.Min(Nx - 1, i + 1); x++) { int e = At[(z * Ny + y) * Nx + x]; if (e >= 0 && Hot[e]) return true; }
            return false;
        }

        public bool IsNear(Vec3 p)
        {
            int i = Math.Max(0, Math.Min(Nx, (int)Math.Round((p.X - Origin.X) / Cell.X))), j = Math.Max(0, Math.Min(Ny, (int)Math.Round((p.Y - Origin.Y) / Cell.Y))), k = Math.Max(0, Math.Min(Nz, (int)Math.Round((p.Z - Origin.Z) / Cell.Z)));
            int id = IdOf[(k * (Ny + 1) + j) * (Nx + 1) + i];
            return id >= 0 && Near[id];
        }

        public bool Stress(Vec3 p, double[] r)
        {
            bool warm = IsHot(p);
            return Fit(p, warm ? 4.5 : Math.Min(3.2, Math.Max(1.35, Blunt / Size)), warm, r) || Fit(p, 2.6, false, r);
        }

        bool Fit(Vec3 p, double reach, bool clean, double[] r)
        {
            double fx = (p.X - Origin.X) / Cell.X, fy = (p.Y - Origin.Y) / Cell.Y, fz = (p.Z - Origin.Z) / Cell.Z;
            int i0 = Math.Max(0, (int)Math.Floor(fx - reach)), i1 = Math.Min(Nx - 1, (int)Math.Floor(fx + reach));
            int j0 = Math.Max(0, (int)Math.Floor(fy - reach)), j1 = Math.Min(Ny - 1, (int)Math.Floor(fy + reach));
            int k0 = Math.Max(0, (int)Math.Floor(fz - reach)), k1 = Math.Min(Nz - 1, (int)Math.Floor(fz + reach));
            double m00 = 0, m01 = 0, m02 = 0, m03 = 0, m11 = 0, m12 = 0, m13 = 0, m22 = 0, m23 = 0, m33 = 0, top = 0;
            double[] b = new double[24];
            for (int k = k0; k <= k1; k++)
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        int e = At[(k * Ny + j) * Nx + i];
                        if (e < 0 || (clean && Hot[e])) continue;
                        double share = Own[e] * Own[e];
                        for (int q = 0; q < 8; q++)
                        {
                            double x = i + 0.5 + ((q & 1) == 0 ? -Gauss : Gauss) / 2 - fx, y = j + 0.5 + ((q & 2) == 0 ? -Gauss : Gauss) / 2 - fy, z = k + 0.5 + ((q & 4) == 0 ? -Gauss : Gauss) / 2 - fz;
                            double d = 1 - (x * x + y * y + z * z) / (reach * reach);
                            if (d <= 0) continue;
                            double w = share * d * d;
                            m00 += w; m01 += w * x; m02 += w * y; m03 += w * z;
                            m11 += w * x * x; m12 += w * x * y; m13 += w * x * z; m22 += w * y * y; m23 += w * y * z; m33 += w * z * z;
                            int s = 48 * e + 6 * q;
                            for (int c = 0; c < 6; c++) { double v = w * stress[s + c]; b[4 * c] += v; b[4 * c + 1] += v * x; b[4 * c + 2] += v * y; b[4 * c + 3] += v * z; }
                            if (clean) top = Math.Max(top, Strength.Mises(stress[s], stress[s + 1], stress[s + 2], stress[s + 3], stress[s + 4], stress[s + 5]));
                        }
                    }
            if (m00 < 1e-9) return false;
            double ridge = 0.01 * m00;
            m11 += ridge; m22 += ridge; m33 += ridge;
            double l1 = m01 / m00, l2 = m02 / m00, l3 = m03 / m00;
            m11 -= l1 * m01; m12 -= l1 * m02; m13 -= l1 * m03; m22 -= l2 * m02; m23 -= l2 * m03; m33 -= l3 * m03;
            double l12 = m12 / m11, l13 = m13 / m11;
            m22 -= l12 * m12; m23 -= l12 * m13; m33 -= l13 * m13;
            double l23 = m23 / m22;
            m33 -= l23 * m23;
            for (int c = 0; c < 6; c++)
            {
                double y0 = b[4 * c], y1 = b[4 * c + 1] - l1 * y0, y2 = b[4 * c + 2] - l2 * y0 - l12 * y1, y3 = b[4 * c + 3] - l3 * y0 - l13 * y1 - l23 * y2;
                double x3 = y3 / m33, x2 = y2 / m22 - l23 * x3, x1 = y1 / m11 - l12 * x2 - l13 * x3;
                r[c] = y0 / m00 - l1 * x1 - l2 * x2 - l3 * x3;
            }
            if (!clean) return true;
            double now = Strength.Mises(r[0], r[1], r[2], r[3], r[4], r[5]);
            if (now > 1.08 * top) for (int c = 0; c < 6; c++) r[c] *= 1.08 * top / now;
            return true;
        }

        public Vec3 Shift(Vec3 p)
        {
            double fx = (p.X - Origin.X) / Cell.X, fy = (p.Y - Origin.Y) / Cell.Y, fz = (p.Z - Origin.Z) / Cell.Z;
            int i = Math.Max(0, Math.Min(Nx - 1, (int)Math.Floor(fx))), j = Math.Max(0, Math.Min(Ny - 1, (int)Math.Floor(fy))), k = Math.Max(0, Math.Min(Nz - 1, (int)Math.Floor(fz)));
            fx -= i; fy -= j; fz -= k;
            double all = 0;
            Vec3 d = new Vec3(0, 0, 0);
            for (int q = 0; q < 8; q++)
            {
                int id = IdOf[((k + (q >> 2)) * (Ny + 1) + j + ((q >> 1) & 1)) * (Nx + 1) + i + (q & 1)];
                if (id < 0) continue;
                double w = Math.Max(1e-6, ((q & 1) == 0 ? 1 - fx : fx) * ((q & 2) == 0 ? 1 - fy : fy) * ((q & 4) == 0 ? 1 - fz : fz));
                all += w;
                d = d + new Vec3(Move[3 * id], Move[3 * id + 1], Move[3 * id + 2]) * w;
            }
            return all > 0 ? d / all : d;
        }
    }

    public sealed class Strength
    {
        public StrengthMaterial Material;
        public double Stress, Pull, Safety, Bend, Push;
        public Vec3 StressAt, SafetyAt, BendAt;
        public readonly double[] Standing = new double[3];
        public bool AcrossLayers;
        public string Problem, Stands;
        public int Elements, Rounds, Zooms;
        public double Cell;
        public Mesh Shown;
        public double Magnified;
        public bool Sharp;
        public Vec3 SafetyShown;
        public readonly List<KeyValuePair<Vec3, Vec3>> Arrows = new List<KeyValuePair<Vec3, Vec3>>();
        public readonly List<Vec3> Pins = new List<Vec3>();

        StrengthAsk ask;
        Func<bool> stop;
        MeshIndex index;

        string alone;
        bool glued;

        public static Strength Of(Mesh mesh, StrengthAsk ask, int budget = 25000, Func<bool> stop = null)
        {
            Strength s = new Strength { Material = ask.Material, ask = ask, stop = stop };
            s.Work(mesh, mesh.Bounds, budget);
            return s;
        }

        public static Strength Of(Mesh mesh, List<PartBody> bodies, StrengthAsk ask)
        {
            List<PartBody> own = new List<PartBody>();
            if (bodies != null) foreach (PartBody b in bodies) if (!b.Ghost && b.Mesh != null && b.Mesh.Triangles.Count > 0) own.Add(b);
            if (own.Count < 2) return Of(mesh, ask);
            Strength s = new Strength { Material = ask.Material, ask = ask };
            PartBody one = null;
            int fit = 0;
            foreach (PartBody b in own)
            {
                if (ask.Part != null)
                {
                    if (one != null || !(Same(b.Name, ask.Part) || Same(b.Kin, ask.Part))) continue;
                    one = b;
                    fit = 1;
                    continue;
                }
                bool on = true;
                foreach (StrengthPlace p in ask.Held) on &= p.On(b, mesh.Bounds);
                foreach (StrengthLoad q in ask.Loads) on &= q.Where.On(b, mesh.Bounds);
                if (on) { one = b; fit++; }
            }
            if (ask.Part != null && one == null)
            {
                List<string> names = new List<string>();
                foreach (PartBody b in own) if (!names.Contains(b.Name)) names.Add(b.Name);
                s.Problem = "there is no part called " + ask.Part + "; the parts are " + string.Join(", ", names.ToArray());
                return s;
            }
            s.alone = fit == 1 ? one.Name : null;
            s.glued = fit != 1;
            Mesh m = fit == 1 ? one.Mesh : mesh;
            s.Work(m, ask.Part == null ? mesh.Bounds : m.Bounds, 25000);
            return s;
        }

        static bool Same(string a, string b) { return a != null && string.Equals(a.Trim(), b, StringComparison.OrdinalIgnoreCase); }

        void Check() { if (stop != null && stop()) throw new OperationCanceledException(); }

        internal static double Mises(double x, double y, double z, double xy, double yz, double zx)
        {
            double a = x - y, b = y - z, c = z - x;
            return Math.Sqrt((a * a + b * b + c * c) / 2 + 3 * (xy * xy + yz * yz + zx * zx));
        }

        StrengthGrid Divide(Mesh mesh, int budget)
        {
            Box3 b = mesh.Bounds;
            Vec3 s = b.Size;
            double volume = Math.Max(1e-9, mesh.Volume);
            double[] seen = new double[3], size = { s.X, s.Y, s.Z }, w = new double[3];
            foreach (int[] t in mesh.Triangles)
            {
                Vec3 n = (mesh.Vertices[t[1]] - mesh.Vertices[t[0]]).Cross(mesh.Vertices[t[2]] - mesh.Vertices[t[0]]) / 4;
                seen[0] += Math.Abs(n.X); seen[1] += Math.Abs(n.Y); seen[2] += Math.Abs(n.Z);
            }
            double least = double.MaxValue;
            for (int k = 0; k < 3; k++) { w[k] = Math.Min(size[k], volume / Math.Max(1e-9, seen[k])); least = Math.Min(least, w[k]); }
            for (int k = 0; k < 3; k++) w[k] = Math.Max(1, Math.Min(3, w[k] / least / 4));
            double h = Math.Pow(volume / budget / (w[0] * w[1] * w[2]), 1.0 / 3);
            h = Math.Min(h, Math.Max(least / 3, 0.75 * h));
            int[] c = new int[3];
            for (; ; h *= 1.1)
            {
                for (int k = 0; k < 3; k++) c[k] = Math.Max(1, (int)Math.Round(size[k] / (h * w[k])));
                if ((double)c[0] * c[1] * c[2] <= 5e6) break;
            }
            return new StrengthGrid(mesh, b, c[0], c[1], c[2]);
        }

        void Work(Mesh mesh, Box3 box, int budget)
        {
            StrengthGrid g = Divide(mesh, budget);
            if (g.Part.Length == 0) { Problem = "the part is too small to test"; return; }
            HashSet<int> held = new HashSet<int>(), pushed = new HashSet<int>();
            foreach (StrengthPlace p in ask.Held)
            {
                List<int> l = p.Nodes(g.Place, g.Weight, box, g.Cell, g.Rim);
                if (l.Count == 0) { Problem = "nothing of the part is at " + p.Text + ", so it can't be held there"; return; }
                foreach (int i in l) held.Add(i);
            }
            bool[] safe = g.Reached(held);
            foreach (StrengthLoad q in ask.Loads)
            {
                List<int> l = q.Where.Nodes(g.Place, g.Weight, box, g.Cell, g.Rim);
                if (l.Count == 0) { Problem = "nothing of the part is at " + q.Where.Text + ", so nothing can push there"; return; }
                foreach (int i in l) if (!safe[i]) { Problem = "the pushed place " + q.Where.Text + " and the held place are on separate pieces; join them, or hold the piece that is pushed too"; return; }
            }
            if (Array.IndexOf(safe, false) >= 0) g.Keep(safe);
            held.Clear();
            foreach (StrengthPlace p in ask.Held)
            {
                Vec3 mid = new Vec3(0, 0, 0);
                List<int> l = p.Nodes(g.Place, g.Weight, box, g.Cell, g.Rim);
                foreach (int i in l) { held.Add(i); mid = mid + g.Place[i]; }
                if (l.Count > 0) Pins.Add(mid / l.Count);
            }
            double[] spring = new double[g.Place.Length], f = new double[3 * g.Place.Length];
            foreach (int i in held) spring[i] = Stiff(g) * Math.Max(0.125, g.Weight[i] / 8);
            StrengthLoad moved = null;
            List<KeyValuePair<int, double>> grip = new List<KeyValuePair<int, double>>();
            foreach (StrengthLoad q in ask.Loads)
            {
                bool moves = q.Move.Length > 0;
                if (moves) moved = q;
                Vec3 force = moves ? q.Move.Normalized : q.Force;
                List<int> l = q.Where.Nodes(g.Place, g.Weight, box, g.Cell, g.Rim);
                double all = 0;
                Vec3 mid = new Vec3(0, 0, 0);
                foreach (int i in l) { all += g.Weight[i]; mid = mid + g.Place[i] * g.Weight[i]; }
                Arrows.Add(new KeyValuePair<Vec3, Vec3>(mid / all, force.Normalized));
                foreach (int i in l)
                {
                    double w = g.Weight[i] / all;
                    f[3 * i] += w * force.X; f[3 * i + 1] += w * force.Y; f[3 * i + 2] += w * force.Z;
                    pushed.Add(i);
                    if (moves) grip.Add(new KeyValuePair<int, double>(i, w));
                }
            }
            Cell = g.Size;
            Weigh(mesh);
            index = new MeshIndex(mesh);
            g.Print(index, ask);
            StrengthBrick brick = new StrengthBrick(g.Cell, Material.E, Material.Nu);
            if (!g.Solve(brick, spring, f, true, Check)) { Problem = "the strength check found no steady answer; the part may hang by a very thin bridge"; return; }
            if (moved != null)
            {
                Vec3 dir = moved.Move.Normalized;
                double gives = 0;
                foreach (KeyValuePair<int, double> k in grip) gives += k.Value * new Vec3(g.Move[3 * k.Key], g.Move[3 * k.Key + 1], g.Move[3 * k.Key + 2]).Dot(dir);
                if (!(gives > 0)) { Problem = "the place to move doesn't give at all; is it inside the held part?"; return; }
                Push = moved.Move.Length / gives;
                for (int i = 0; i < g.Move.Length; i++) g.Move[i] *= Push;
            }
            g.Stresses(brick);
            held.UnionWith(pushed);
            g.Warm(held);
            Elements = g.Part.Length;
            Rounds = g.Rounds;
            Cell = g.Size;
            Judge(mesh, g);
        }

        double Stiff(StrengthGrid g) { return 40 * Material.E * g.Size; }

        const double Slide = 1.7;

        sealed class Reading
        {
            public Vec3 At;
            public double Mises, Use;
            public double[] Apart;
            public bool Counts;
        }

        double Across(double[] s, int axis)
        {
            double pull = Math.Max(0, s[axis]), a = axis == 2 ? s[4] : s[3], b = axis == 1 ? s[4] : s[5];
            return Math.Sqrt(pull * pull + Slide * (a * a + b * b));
        }

        static List<Vec3> Spots(Mesh mesh, double most, Box3 inside, List<int[]> tris)
        {
            Dictionary<Vec3, int> seen = new Dictionary<Vec3, int>();
            List<Vec3> spots = new List<Vec3>();
            Func<Vec3, int> add = delegate(Vec3 p)
            {
                int i;
                if (seen.TryGetValue(p, out i)) return i;
                seen[p] = i = spots.Count;
                spots.Add(p);
                return i;
            };
            Stack<Vec3[]> todo = new Stack<Vec3[]>();
            foreach (int[] t in mesh.Triangles)
            {
                todo.Push(new[] { mesh.Vertices[t[0]], mesh.Vertices[t[1]], mesh.Vertices[t[2]] });
                while (todo.Count > 0)
                {
                    Vec3[] q = todo.Pop();
                    if (inside != null && !new Box3(Vec3.Min(q[0], Vec3.Min(q[1], q[2])), Vec3.Max(q[0], Vec3.Max(q[1], q[2]))).Overlaps(inside, 0)) continue;
                    double a = (q[1] - q[0]).Length, b = (q[2] - q[1]).Length, c = (q[0] - q[2]).Length;
                    int k = a >= b && a >= c ? 0 : b >= c ? 1 : 2;
                    if (Math.Max(a, Math.Max(b, c)) > most)
                    {
                        Vec3 p = q[k], r = q[(k + 1) % 3], o = q[(k + 2) % 3], m = (p + r) / 2;
                        todo.Push(new[] { p, m, o });
                        todo.Push(new[] { m, r, o });
                        continue;
                    }
                    int i0 = add(q[0]), i1 = add(q[1]), i2 = add(q[2]);
                    if (i0 != i1 && i1 != i2 && i0 != i2 && tris != null) tris.Add(new[] { i0, i1, i2 });
                }
            }
            return spots;
        }

        Reading[] Read(StrengthGrid g, List<Vec3> spots)
        {
            Reading[] all = new Reading[spots.Count];
            Parallel.For(0, (all.Length + 499) / 500, delegate(int lot)
            {
                double[] s = new double[6];
                for (int i = 500 * lot; i < Math.Min(all.Length, 500 * (lot + 1)); i++)
                {
                    Reading r = all[i] = new Reading { At = spots[i] };
                    if (!g.Stress(r.At, s)) continue;
                    r.Mises = Mises(s[0], s[1], s[2], s[3], s[4], s[5]);
                    r.Counts = !g.IsNear(r.At);
                    r.Apart = new[] { Across(s, 0), Across(s, 1), Across(s, 2) };
                    r.Use = Math.Max(r.Mises / Material.Holds, Material.Printed ? r.Apart[2] / Material.Across : 0);
                }
            });
            return all;
        }

        void Judge(Mesh mesh, StrengthGrid g)
        {
            List<int[]> tris = new List<int[]>();
            double most = 1.4 * g.Size, area = mesh.Area;
            while (area / (0.43 * most * most) > 120000) most *= 1.2;
            List<Vec3> spots = Spots(mesh, most, null, tris);
            Check();
            Reading[] all = Read(g, spots);
            List<Reading> judged = new List<Reading>();
            foreach (Reading r in all) if (r.Counts) judged.Add(r);
            judged.Sort(delegate(Reading p, Reading q) { return q.Use.CompareTo(p.Use); });
            List<Reading> look = new List<Reading>();
            foreach (Reading r in judged)
            {
                if (look.Count == 3 || r.Use < 0.6 * judged[0].Use) break;
                if (g.IsHot(r.At) || look.Exists(delegate(Reading o) { return (o.At - r.At).Length < 6 * g.Size; })) continue;
                look.Add(r);
            }
            List<Reading> closer = new List<Reading>();
            foreach (Reading r in look)
            {
                Check();
                Box3 inner;
                Reading[] near = Zoom(mesh, g, r.At, out inner);
                if (near == null) continue;
                Zooms++;
                judged.RemoveAll(delegate(Reading o) { return Inside(inner, o.At) && !g.IsHot(o.At); });
                closer.AddRange(near);
            }
            judged.AddRange(closer);
            double[] worst = { 0, 0, 0 };
            foreach (Reading r in judged)
            {
                if (r.Mises > Stress) { Stress = r.Mises; StressAt = r.At; }
                for (int k = 0; k < 3; k++) worst[k] = Math.Max(worst[k], Math.Max(r.Mises / Material.Holds, Material.Printed ? r.Apart[k] / Material.Across : 0));
                if (r.Use <= Safety) continue;
                Safety = r.Use;
                SafetyAt = r.At;
                AcrossLayers = Material.Printed && r.Apart[2] / Material.Across > r.Mises / Material.Holds;
                Pull = AcrossLayers ? r.Apart[2] : r.Mises;
            }
            Safety = 1 / Math.Max(1e-9, Safety);
            for (int k = 0; k < 3; k++) Standing[k] = 1 / Math.Max(1e-9, worst[k]);
            Vec3[] shift = new Vec3[spots.Count];
            for (int i = 0; i < shift.Length; i++) { shift[i] = g.Shift(spots[i]); if (shift[i].Length > Bend) { Bend = shift[i].Length; BendAt = spots[i]; } }
            double far = mesh.Bounds.Size.Length, top = 1e-9;
            Sharp = Notched(mesh, SafetyAt, 1.5 * g.Size);
            foreach (Reading r in all) if (r.Counts) top = Math.Max(top, r.Mises);
            Magnified = Bend > 0.03 * far ? 1 : Nice(Math.Max(1, 0.05 * far / Math.Max(1e-9, Bend)));
            SafetyShown = SafetyAt + g.Shift(SafetyAt) * Magnified;
            for (int i = 0; i < Arrows.Count; i++) Arrows[i] = new KeyValuePair<Vec3, Vec3>(Arrows[i].Key + g.Shift(Arrows[i].Key) * Magnified, Arrows[i].Value);
            Shown = new Mesh();
            Shown.Colors = new List<int>();
            for (int i = 0; i < shift.Length; i++) Shown.Vertices.Add(spots[i] + shift[i] * Magnified);
            foreach (int[] t in tris) { Shown.Triangles.Add(t); Shown.Colors.Add(Tone((all[t[0]].Mises + all[t[1]].Mises + all[t[2]].Mises) / 3 / top)); }
        }

        static bool Notched(Mesh mesh, Vec3 at, double reach)
        {
            Dictionary<long, int> other = new Dictionary<long, int>();
            for (int i = 0; i < mesh.Triangles.Count; i++)
            {
                int[] t = mesh.Triangles[i];
                for (int k = 0; k < 3; k++)
                {
                    int a = t[k], b = t[(k + 1) % 3], from;
                    if (!other.TryGetValue(((long)b << 32) | (uint)a, out from)) { other[((long)a << 32) | (uint)b] = i; continue; }
                    Vec3 p = mesh.Vertices[a], d = mesh.Vertices[b] - p, q = p + d * Math.Max(0, Math.Min(1, (at - p).Dot(d) / Math.Max(1e-18, d.Dot(d))));
                    if ((q - at).Length > reach) continue;
                    Vec3 n = mesh.Normal(i), m = mesh.Normal(from);
                    int[] o = mesh.Triangles[from];
                    int c = o[0] != a && o[0] != b ? o[0] : o[1] != a && o[1] != b ? o[1] : o[2];
                    if (n.Dot(m) < 0.82 && n.Dot(mesh.Vertices[c] - p) > 1e-6) return true;
                }
            }
            return false;
        }

        void Weigh(Mesh mesh)
        {
            double low = mesh.Bounds.Min.Z;
            if (Pins.Count == 0 || Pins.Exists(delegate(Vec3 p) { return p.Z > low + 0.6 * Cell + 0.02; }) || ask.Loads.Exists(delegate(StrengthLoad q) { return q.Move.Length > 0; })) return;
            Balance b = Balance.Of(mesh);
            if (b.Foot.Count < 3) return;
            double grams = mesh.Volume / 1000 * (Material.Kind == "metal" ? (Material.Name == "steel" ? 7.85 : 2.7) : Material.Name == "plywood" ? 0.68 : 1.24);
            if (Material.Printed) grams *= Math.Min(1, ask.Infill + (1 - ask.Infill) * Math.Min(1, mesh.Area * ask.Walls / Math.Max(1e-9, mesh.Volume)));
            double down = grams / 1000 * 9.81, x = down * b.Centre.X, y = down * b.Centre.Y;
            for (int i = 0; i < Arrows.Count; i++)
            {
                Vec3 f = ask.Loads[i].Force, p = Arrows[i].Key;
                down -= f.Z;
                x += -f.Z * p.X + f.X * (p.Z - low);
                y += -f.Z * p.Y + f.Y * (p.Z - low);
            }
            if (down <= 0) { Stands = "nothing holds it down against this pull; fasten it"; return; }
            string side;
            double gap = b.Inside(x / down, y / down, out side);
            if (gap < 0) Stands = "Just standing there it would tip over to the " + side + " under this load; make the foot longer or heavier on that side, or fasten it";
            else if (gap < 8) Stands = "Just standing there it is close to tipping over to the " + side + " (" + ModelCheck.Mm(gap) + " mm to spare)";
            else Stands = "It stays standing under this load";
        }

        public string Fault
        {
            get
            {
                if (Problem != null) return null;
                string s = Safety < 1 ? "it breaks under the load" : Safety < (Material.Kind == "metal" ? 1.5 : 2) && ask.Loads[0].Move.Length == 0 ? "it holds only " + Safety.ToString("0.0", CultureInfo.InvariantCulture) + " times the load" : null;
                if (Material.Printed && Stands != null && Stands.Contains("tip over")) s = (s == null ? "" : s + "; ") + "standing free it tips over under the load";
                return s;
            }
        }

        public string Report()
        {
            string says = "strength" + (alone == null ? "" : " of " + alone + " alone") + " (" + ask.Says() + (glued ? "; parts that touch count as glued together, name one with part to test it alone" : "") + "): ";
            if (Problem != null) return says + Problem;
            StringBuilder s = new StringBuilder(says);
            string times = Safety >= 10 ? Safety.ToString("0", CultureInfo.InvariantCulture) : Safety.ToString("0.0#", CultureInfo.InvariantCulture);
            bool move = ask.Loads[0].Move.Length > 0;
            double brief = Material.Kind == "metal" ? 1.5 : 2, long1 = Material.Kind == "metal" ? 1.5 : 4;
            if (move) s.Append("it takes ").Append(ModelCheck.Mm(Push)).Append(" N, and the part holds ").Append(times).Append(" times that bend");
            else s.Append("it holds ").Append(times).Append(" times this load");
            if (Safety < 1) s.Append(", so it breaks");
            else if (Safety < brief) s.Append(", which is too little: prints vary, aim for ").Append(ModelCheck.Mm(brief)).Append(" or more");
            else if (move) s.Append(Safety < 3 ? ": fine for a few times, aim for 3 or more if it is used often" : ": fine for frequent use");
            else if (Safety < long1) s.Append(": fine for a short load; a weight that stays for months needs 4 or more, because plastic slowly gives way");
            else if (Safety < 12) s.Append(": strong enough, also for a weight that stays");
            else s.Append(": plenty to spare, so it could be lighter if that matters");
            s.Append(". Weakest spot ").Append(ModelCheck.P(SafetyAt)).Append(": ").Append(ModelCheck.Mm(Pull)).Append(" MPa, ");
            s.Append(AcrossLayers ? "pulling the layers apart (" + Material.Name + " holds about " + ModelCheck.Mm(Material.Across) + " MPa between layers, " + ModelCheck.Mm(Material.Holds) + " along them)" : "and " + Material.Name + " holds about " + ModelCheck.Mm(Material.Holds) + " MPa" + (Material.Printed ? " along the layers" : ""));
            if (Sharp) s.Append("; it sits at a sharp inside corner: round that corner");
            s.Append(". It bends ").Append(ModelCheck.Mm(Bend)).Append(" mm, most at ").Append(ModelCheck.P(BendAt)).Append('.');
            if (Material.Printed)
            {
                int best = Standing[0] > Standing[1] ? 0 : 1;
                if (Stands != null) s.Append(' ').Append(Stands).Append('.');
                if (Standing[best] > 1.25 * Standing[2]) s.Append(" Printed turned, with its ").Append(best == 0 ? "x" : "y").Append(" axis upright, it would hold ").Append(Standing[best].ToString("0.0", CultureInfo.InvariantCulture)).Append(" times the load.");
            }
            return s.ToString();
        }

        static bool Inside(Box3 b, Vec3 p) { return p.X >= b.Min.X && p.Y >= b.Min.Y && p.Z >= b.Min.Z && p.X <= b.Max.X && p.Y <= b.Max.Y && p.Z <= b.Max.Z; }

        Reading[] Zoom(Mesh mesh, StrengthGrid g, Vec3 at, out Box3 inner)
        {
            double r = 4.5 * g.Size, h = Math.Min(g.Cell.X, Math.Min(g.Cell.Y, g.Cell.Z)), fine = Math.Max(0.35 * h, 2 * r / 34);
            Box3 b = mesh.Bounds, box = new Box3(Vec3.Max(b.Min, at - new Vec3(r, r, r)), Vec3.Min(b.Max, at + new Vec3(r, r, r)));
            inner = new Box3(at - new Vec3(0.6 * r, 0.6 * r, 0.6 * r), at + new Vec3(0.6 * r, 0.6 * r, 0.6 * r));
            Vec3 s = box.Size;
            StrengthGrid z = new StrengthGrid(mesh, box, Math.Max(1, (int)Math.Round(s.X / fine)), Math.Max(1, (int)Math.Round(s.Y / fine)), Math.Max(1, (int)Math.Round(s.Z / fine)));
            if (z.Part.Length < 20) return null;
            List<int> rim = new List<int>(), warm = new List<int>();
            for (int i = 0; i < z.Place.Length; i++)
            {
                Vec3 p = z.Place[i];
                bool cut = Edge(p.X, box.Min.X, box.Max.X, b.Min.X, b.Max.X) || Edge(p.Y, box.Min.Y, box.Max.Y, b.Min.Y, b.Max.Y) || Edge(p.Z, box.Min.Z, box.Max.Z, b.Min.Z, b.Max.Z);
                bool near = g.IsNear(p);
                if (near) warm.Add(i);
                if (cut || near) rim.Add(i);
            }
            if (rim.Count == 0) return null;
            bool[] safe = z.Reached(rim);
            if (Array.IndexOf(safe, false) >= 0) return null;
            double[] spring = new double[z.Place.Length], f = new double[3 * z.Place.Length];
            foreach (int i in rim)
            {
                Vec3 u = g.Shift(z.Place[i]);
                spring[i] = Stiff(z) * Math.Max(0.125, z.Weight[i] / 8);
                f[3 * i] = spring[i] * u.X; f[3 * i + 1] = spring[i] * u.Y; f[3 * i + 2] = spring[i] * u.Z;
            }
            z.Print(index, ask);
            StrengthBrick brick = new StrengthBrick(z.Cell, Material.E, Material.Nu);
            if (!z.Solve(brick, spring, f, false, Check)) return null;
            z.Stresses(brick);
            z.Warm(warm);
            List<Reading> r1 = new List<Reading>();
            Box3 judge = inner;
            foreach (Reading q in Read(z, Spots(mesh, 1.4 * z.Size, inner, null))) if (q.Counts && Inside(judge, q.At) && !g.IsHot(q.At)) r1.Add(q);
            return r1.Count > 0 ? r1.ToArray() : null;
        }

        static bool Edge(double v, double min, double max, double low, double high)
        {
            double e = 1e-6 * (max - min);
            return (v < min + e && min > low + e) || (v > max - e && max < high - e);
        }

        static double Nice(double v)
        {
            double p = Math.Pow(10, Math.Floor(Math.Log10(v))), m = v / p;
            return p * (m >= 5 ? 5 : m >= 2 ? 2 : 1);
        }

        public static int Tone(double t)
        {
            int[][] c = { new[] { 58, 86, 158 }, new[] { 54, 148, 176 }, new[] { 96, 186, 118 }, new[] { 240, 204, 82 }, new[] { 236, 132, 54 }, new[] { 205, 45, 45 } };
            t = Math.Max(0, Math.Min(1, t)) * (c.Length - 1);
            int i = Math.Min(c.Length - 2, (int)t);
            t -= i;
            Func<int, int> f = delegate(int k) { return (int)Math.Round(c[i][k] * (1 - t) + c[i + 1][k] * t); };
            return unchecked((int)0xff000000) | f(0) << 16 | f(1) << 8 | f(2);
        }
    }
}
