using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MinGent.Workspace
{
    sealed class StepPart
    {
        public string Name;
        public int Depth, From, To;
        public Box3 Box;
        public readonly List<StepPart> Kids = new List<StepPart>();
    }

    sealed class StepCad
    {
        readonly byte[] b;
        readonly Dictionary<int, int> far;
        readonly int[] at;
        readonly List<int> ids = new List<int>();
        readonly Dictionary<int, Vec3> points = new Dictionary<int, Vec3>();
        readonly Dictionary<int, StepCurve> curves = new Dictionary<int, StepCurve>();
        readonly Dictionary<int, StepSurface> surfaces = new Dictionary<int, StepSurface>();
        readonly Dictionary<int, Vec3[]> edges = new Dictionary<int, Vec3[]>();
        readonly Dictionary<int, int> paint = new Dictionary<int, int>();
        readonly Dictionary<int, double[]> units = new Dictionary<int, double[]>();
        readonly Dictionary<int, Mesh> shapes = new Dictionary<int, Mesh>();
        double tol = 0.05, turn = 1;
        public readonly Mesh Whole = new Mesh();
        public StepPart Root;
        public int Faces, Lost, Side, Pieces;

        const int Limit = 400 * 1024 * 1024;

        public static StepCad Read(string path)
        {
            FileInfo f = new FileInfo(path);
            if (f.Length > Limit) throw new InvalidDataException(f.Name + " is " + (f.Length >> 20) + " MB, and Mingent reads STEP files up to " + (Limit >> 20) + " MB");
            StepCad r = new StepCad(path, (int)f.Length);
            r.Build();
            r.Pieces = Count(r.Root);
            if (r.Whole.Triangles.Count == 0) throw new InvalidDataException(f.Name + (r.Faces == 0 ? " has no solid or surface in it, only points, lines or notes" : " has faces Mingent can't read"));
            return r;
        }

        StepCad(string path, int length)
        {
            b = new byte[length + 8];
            using (FileStream s = File.OpenRead(path)) for (int got = 0, n; got < length && (n = s.Read(b, got, length - got)) > 0; got += n) { }
            for (int k = length; k < b.Length; k++) b[k] = (byte)';';
            int i = 0;
            string head = Encoding.ASCII.GetString(b, 0, Math.Min(length, 4000));
            int lies = head.IndexOf("'Mingent lies on side ", StringComparison.Ordinal);
            if (lies >= 0 && head[lies + 22] >= '1' && head[lies + 22] <= '5') Side = head[lies + 22] - '0';
            while (i < length && !(b[i] == 'D' && b[i + 1] == 'A' && b[i + 2] == 'T' && b[i + 3] == 'A' && (b[i + 4] == ';' || b[i + 4] <= 32 || b[i + 4] == '('))) i++;
            while (i < length && b[i] != ';') i++;
            i++;
            List<int> start = new List<int>();
            int most = 0;
            while (i < length)
            {
                byte c = b[i];
                if (c <= 32) { i++; continue; }
                if (c == '/' && b[i + 1] == '*') { i += 2; while (i < length && !(b[i] == '*' && b[i + 1] == '/')) i++; i += 2; continue; }
                if (c == '#')
                {
                    int id = 0;
                    i++;
                    while (b[i] >= '0' && b[i] <= '9') id = id * 10 + b[i++] - '0';
                    while (i < length && b[i] != '=') i++;
                    i++;
                    while (i < length && b[i] <= 32) i++;
                    ids.Add(id);
                    start.Add(i);
                    if (id > most) most = id;
                }
                while (i < length)
                {
                    byte d = b[i++];
                    if (d == ';') break;
                    if (d == '\'') { while (i < length && b[i] != '\'') i++; i++; }
                }
            }
            if (most < 60000000)
            {
                at = new int[most + 1];
                for (int k = 0; k < ids.Count; k++) if (ids[k] >= 0) at[ids[k]] = start[k];
            }
            else
            {
                far = new Dictionary<int, int>(ids.Count);
                for (int k = 0; k < ids.Count; k++) far[ids[k]] = start[k];
            }
        }

        int Spot(int id)
        {
            int k;
            if (far != null) return far.TryGetValue(id, out k) ? k : 0;
            return id >= 0 && id < at.Length ? at[id] : 0;
        }

        void Blank(ref int i)
        {
            for (; ; )
            {
                while (b[i] <= 32) i++;
                if (b[i] != '/' || b[i + 1] != '*') return;
                i += 2;
                while (i + 1 < b.Length && !(b[i] == '*' && b[i + 1] == '/')) i++;
                i += 2;
            }
        }

        static bool Letter(byte c) { return c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c == '_' || c >= '0' && c <= '9'; }

        string Word(ref int i)
        {
            int from = i;
            while (Letter(b[i])) i++;
            return Encoding.ASCII.GetString(b, from, i - from);
        }

        string Kind(int id)
        {
            int i = Spot(id);
            return i == 0 ? "" : Word(ref i);
        }

        object Value(ref int i)
        {
            Blank(ref i);
            byte c = b[i];
            if (c == '#')
            {
                int id = 0;
                i++;
                while (b[i] >= '0' && b[i] <= '9') id = id * 10 + b[i++] - '0';
                return id;
            }
            if (c == '\'')
            {
                StringBuilder s = new StringBuilder();
                i++;
                while (i < b.Length)
                {
                    if (b[i] == '\'') { if (b[i + 1] != '\'') break; i++; }
                    s.Append((char)b[i++]);
                }
                i++;
                return s.ToString();
            }
            if (c == '(')
            {
                List<object> l = new List<object>();
                i++;
                while (i < b.Length)
                {
                    Blank(ref i);
                    if (b[i] == ')') { i++; break; }
                    if (b[i] == ';') break;
                    if (b[i] == ',') { i++; continue; }
                    l.Add(Value(ref i));
                }
                return l;
            }
            if (c == '.' && !(b[i + 1] >= '0' && b[i + 1] <= '9'))
            {
                int from = i++;
                while (Letter(b[i])) i++;
                if (b[i] == '.') i++;
                return Encoding.ASCII.GetString(b, from, i - from);
            }
            if (c == '$' || c == '*') { i++; return null; }
            if (c == '"') { i++; while (i < b.Length && b[i] != '"') i++; i++; return null; }
            if (c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z')
            {
                Word(ref i);
                Blank(ref i);
                if (b[i] != '(') return null;
                List<object> l = (List<object>)Value(ref i);
                return l.Count == 1 ? l[0] : l;
            }
            return Figure(ref i);
        }

        double Figure(ref int i)
        {
            int from = i;
            bool minus = b[i] == '-';
            if (b[i] == '-' || b[i] == '+') i++;
            long m = 0;
            int e = 0, digits = 0;
            bool point = false;
            for (; ; i++)
            {
                byte c = b[i];
                if (c == '.' && !point) { point = true; continue; }
                if (c < '0' || c > '9') break;
                if (digits < 18) { m = m * 10 + c - '0'; if (m > 0) digits++; if (point) e--; }
                else if (!point) e++;
            }
            if (b[i] == 'E' || b[i] == 'e')
            {
                i++;
                bool less = b[i] == '-';
                if (b[i] == '-' || b[i] == '+') i++;
                int x = 0;
                while (b[i] >= '0' && b[i] <= '9') x = Math.Min(9999, x * 10 + b[i++] - '0');
                e += less ? -x : x;
            }
            if (i == from) i++;
            double v = e == 0 ? m : e < 0 && e >= -22 ? m / Tens[-e] : e > 0 && e <= 22 ? m * Tens[e] : m * Math.Pow(10, e);
            return minus ? -v : v;
        }

        static readonly double[] Tens = { 1, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11, 1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19, 1e20, 1e21, 1e22 };
        static readonly List<object> None = new List<object>();

        List<object> Args(int id)
        {
            int i = Spot(id);
            if (i == 0) return None;
            Word(ref i);
            Blank(ref i);
            return b[i] == '(' ? Value(ref i) as List<object> ?? None : None;
        }

        Dictionary<string, List<object>> Bits(int id)
        {
            Dictionary<string, List<object>> d = new Dictionary<string, List<object>>();
            int i = Spot(id);
            if (i == 0) return d;
            if (b[i] != '(') { string only = Kind(id); d[only] = Args(id); return d; }
            i++;
            while (i < b.Length)
            {
                Blank(ref i);
                if (!Letter(b[i])) break;
                string n = Word(ref i);
                Blank(ref i);
                d[n] = b[i] == '(' ? Value(ref i) as List<object> ?? None : None;
            }
            return d;
        }

        static int Ref(List<object> a, int k) { return k < a.Count && a[k] is int ? (int)a[k] : 0; }
        static double Num(List<object> a, int k) { return k < a.Count && a[k] is double ? (double)a[k] : 0; }
        static string Str(List<object> a, int k) { return k < a.Count ? a[k] as string ?? "" : ""; }
        static List<object> Of(List<object> a, int k) { return k < a.Count ? a[k] as List<object> ?? None : None; }
        static bool Yes(List<object> a, int k) { return Str(a, k) != ".F."; }

        Vec3 Point(int id)
        {
            Vec3 p;
            if (points.TryGetValue(id, out p)) return p;
            List<object> a = Args(id), n = Of(a, 1);
            return points[id] = new Vec3(Num(n, 0), Num(n, 1), Num(n, 2));
        }

        Vec3 Corner(int id) { return Point(Ref(Args(id), 1)); }

        StepFrame Frame(int id)
        {
            List<object> a = Args(id);
            Vec3 o = Point(Ref(a, 1)), z = Ref(a, 2) == 0 ? new Vec3(0, 0, 1) : Point(Ref(a, 2)).Normalized, x = Ref(a, 3) == 0 ? new Vec3(1, 0, 0) : Point(Ref(a, 3));
            if (z.Length < 0.5) z = new Vec3(0, 0, 1);
            x = x - z * x.Dot(z);
            if (x.Length < 1e-9) { x = Math.Abs(z.X) < 0.8 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0); x = x - z * x.Dot(z); }
            x = x.Normalized;
            return new StepFrame { O = o, X = x, Y = z.Cross(x), Z = z };
        }

        static List<double> Spread(List<object> times, List<object> knots)
        {
            List<double> l = new List<double>();
            for (int i = 0; i < knots.Count; i++) for (int k = 0; k < (int)Num(times, i) + (i < times.Count && times[i] is int ? (int)times[i] : 0); k++) l.Add(Num(knots, i));
            return l;
        }

        static List<double> Even(int count, int degree, bool piecewise)
        {
            List<double> l = new List<double>();
            int n = count + degree + 1;
            if (piecewise) for (int i = 0; i < n; i++) l.Add(Math.Min((count - 1) / degree, Math.Max(0, (i - 1) / degree)));
            else for (int i = 0; i < n; i++) l.Add(i - degree);
            return l;
        }

        StepCurve Curve(int id)
        {
            StepCurve c;
            if (curves.TryGetValue(id, out c)) return c;
            curves[id] = null;
            string k = Kind(id);
            List<object> a = k.Length == 0 ? None : Args(id);
            switch (k)
            {
                case "LINE":
                    c = new StepLine { O = Point(Ref(a, 1)), D = Point(Ref(Args(Ref(a, 2)), 1)).Normalized };
                    break;
                case "CIRCLE": c = new StepRound { F = Frame(Ref(a, 1)), A = Num(a, 2), B = Num(a, 2) }; break;
                case "ELLIPSE": c = new StepRound { F = Frame(Ref(a, 1)), A = Num(a, 2), B = Num(a, 3) }; break;
                case "PARABOLA": c = new StepParabola { F = Frame(Ref(a, 1)), D = Num(a, 2) }; break;
                case "HYPERBOLA": c = new StepHyperbola { F = Frame(Ref(a, 1)), A = Num(a, 2), B = Num(a, 3) }; break;
                case "SURFACE_CURVE":
                case "SEAM_CURVE":
                case "INTERSECTION_CURVE":
                    c = Curve(Ref(a, 1));
                    break;
                case "TRIMMED_CURVE":
                    c = Curve(Ref(a, 1));
                    if (c != null && !Yes(a, 4)) c = new StepBack { C = c };
                    break;
                case "POLYLINE":
                    {
                        StepSpline s = new StepSpline { Degree = 1 };
                        foreach (object o in Of(a, 1)) if (o is int) s.P.Add(Point((int)o));
                        s.Beads = Even(s.P.Count, 1, false);
                        c = s;
                        break;
                    }
                case "B_SPLINE_CURVE_WITH_KNOTS": c = Spline(a, 1, Of(a, 6), Of(a, 7), null); break;
                case "BEZIER_CURVE":
                case "QUASI_UNIFORM_CURVE":
                case "UNIFORM_CURVE": c = Spline(a, 1, null, null, null); break;
                case "":
                    {
                        Dictionary<string, List<object>> d = Bits(id);
                        List<object> s, w, n;
                        if (d.TryGetValue("B_SPLINE_CURVE", out s))
                        {
                            d.TryGetValue("RATIONAL_B_SPLINE_CURVE", out w);
                            d.TryGetValue("B_SPLINE_CURVE_WITH_KNOTS", out n);
                            c = Spline(s, 0, n == null ? null : Of(n, 0), n == null ? null : Of(n, 1), w == null ? null : Of(w, 0));
                        }
                        break;
                    }
            }
            StepSpline q = c as StepSpline;
            if (q != null && !q.Ready()) c = null;
            return curves[id] = c;
        }

        StepSpline Spline(List<object> a, int from, List<object> times, List<object> knots, List<object> weights)
        {
            StepSpline s = new StepSpline { Degree = a[from] is int ? (int)a[from] : (int)Num(a, from) };
            foreach (object o in Of(a, from + 1)) if (o is int) s.P.Add(Point((int)o));
            s.Beads = times == null ? Even(s.P.Count, s.Degree, true) : Spread(times, knots);
            if (weights != null) { s.W = new List<double>(); for (int i = 0; i < weights.Count; i++) s.W.Add(Num(weights, i)); }
            return s;
        }

        StepSurface Surface(int id)
        {
            StepSurface s;
            if (surfaces.TryGetValue(id, out s)) return s;
            surfaces[id] = null;
            string k = Kind(id);
            List<object> a = k.Length == 0 ? None : Args(id);
            switch (k)
            {
                case "PLANE": s = new StepPlane { F = Frame(Ref(a, 1)) }; break;
                case "CYLINDRICAL_SURFACE": s = new StepCone { F = Frame(Ref(a, 1)), R = Num(a, 2), T = 0 }; break;
                case "CONICAL_SURFACE": s = new StepCone { F = Frame(Ref(a, 1)), R = Num(a, 2), T = Math.Tan(Num(a, 3) * turn) }; break;
                case "SPHERICAL_SURFACE": s = new StepBall { F = Frame(Ref(a, 1)), R = Num(a, 2) }; break;
                case "TOROIDAL_SURFACE":
                case "DEGENERATE_TOROIDAL_SURFACE": s = new StepRing { F = Frame(Ref(a, 1)), R = Num(a, 2), Q = Num(a, 3) }; break;
                case "SURFACE_OF_LINEAR_EXTRUSION":
                    {
                        StepCurve c = Curve(Ref(a, 1));
                        Vec3 d = Point(Ref(Args(Ref(a, 2)), 1)).Normalized;
                        if (c != null) s = new StepPulled { C = c, D = d };
                        break;
                    }
                case "SURFACE_OF_REVOLUTION":
                    {
                        StepCurve c = Curve(Ref(a, 1));
                        List<object> x = Args(Ref(a, 2));
                        if (c != null) s = new StepTurned { C = c, O = Point(Ref(x, 1)), Z = Ref(x, 2) == 0 ? new Vec3(0, 0, 1) : Point(Ref(x, 2)).Normalized };
                        break;
                    }
                case "RECTANGULAR_TRIMMED_SURFACE":
                case "CURVE_BOUNDED_SURFACE":
                    s = Surface(Ref(a, 1));
                    break;
                case "B_SPLINE_SURFACE_WITH_KNOTS": s = Net(a, 1, Of(a, 8), Of(a, 9), Of(a, 10), Of(a, 11), null); break;
                case "BEZIER_SURFACE":
                case "QUASI_UNIFORM_SURFACE":
                case "UNIFORM_SURFACE": s = Net(a, 1, null, null, null, null, null); break;
                case "":
                    {
                        Dictionary<string, List<object>> d = Bits(id);
                        List<object> n, w, t;
                        if (d.TryGetValue("B_SPLINE_SURFACE", out n))
                        {
                            d.TryGetValue("RATIONAL_B_SPLINE_SURFACE", out w);
                            d.TryGetValue("B_SPLINE_SURFACE_WITH_KNOTS", out t);
                            s = Net(n, 0, t == null ? null : Of(t, 0), t == null ? null : Of(t, 1), t == null ? null : Of(t, 2), t == null ? null : Of(t, 3), w == null ? null : Of(w, 0));
                        }
                        break;
                    }
            }
            if (s != null && !s.Ready(tol)) s = null;
            return surfaces[id] = s;
        }

        StepNet Net(List<object> a, int from, List<object> tu, List<object> tv, List<object> ku, List<object> kv, List<object> weights)
        {
            StepNet s = new StepNet { Du = a[from] is int ? (int)a[from] : (int)Num(a, from), Dv = a[from + 1] is int ? (int)a[from + 1] : (int)Num(a, from + 1) };
            List<object> rows = Of(a, from + 2);
            foreach (object r in rows)
            {
                List<object> row = r as List<object> ?? None;
                Vec3[] p = new Vec3[row.Count];
                double[] w = new double[row.Count];
                List<object> wr = weights == null || s.P.Count >= weights.Count ? null : weights[s.P.Count] as List<object>;
                for (int i = 0; i < row.Count; i++) { p[i] = row[i] is int ? Point((int)row[i]) : new Vec3(0, 0, 0); w[i] = wr == null ? 1 : Num(wr, i); }
                s.P.Add(p);
                s.W.Add(w);
            }
            if (s.P.Count == 0) return null;
            s.Ku = tu == null ? Even(s.P.Count, s.Du, true) : Spread(tu, ku);
            s.Kv = tv == null ? Even(s.P[0].Length, s.Dv, true) : Spread(tv, kv);
            return s;
        }

        Vec3[] Edge(int id)
        {
            Vec3[] l;
            if (edges.TryGetValue(id, out l)) return l;
            List<object> a = Args(id);
            Vec3 p = Corner(Ref(a, 1)), q = Corner(Ref(a, 2));
            StepCurve c = Curve(Ref(a, 3));
            if (c == null) l = new[] { p, q };
            else
            {
                List<Vec3> w = c.Walk(p, q, Yes(a, 4), Ref(a, 1) == Ref(a, 2) || (p - q).Length < 1e-9, tol);
                w[0] = p;
                w[w.Count - 1] = q;
                l = w.ToArray();
            }
            return edges[id] = l;
        }

        sealed class Way { public int Edge, From, To; public bool Along; }

        List<List<Vec3>> Rings(int bound)
        {
            List<List<Vec3>> r = new List<List<Vec3>>();
            List<object> a = Args(bound);
            int loop = Ref(a, 1);
            bool back = !Yes(a, 2);
            string k = Kind(loop);
            List<object> x = Args(loop);
            if (k == "POLY_LOOP")
            {
                List<Vec3> l = new List<Vec3>();
                foreach (object o in Of(x, 1)) if (o is int) l.Add(Point((int)o));
                if (back) l.Reverse();
                if (l.Count > 2) r.Add(l);
                return r;
            }
            if (k != "EDGE_LOOP") return r;
            List<Way> ways = new List<Way>();
            foreach (object o in Of(x, 1))
            {
                if (!(o is int)) continue;
                List<object> e = Args((int)o);
                int edge = Ref(e, 3);
                bool along = Yes(e, 4);
                if (Kind(edge) == "ORIENTED_EDGE") { List<object> deep = Args(edge); along ^= !Yes(deep, 4); edge = Ref(deep, 3); }
                List<object> c = Args(edge);
                ways.Add(new Way { Edge = edge, Along = along, From = Ref(c, along ? 1 : 2), To = Ref(c, along ? 2 : 1) });
            }
            bool cut = false;
            for (int i = 0; i < ways.Count; i++)
                for (int j = i + 1; j < ways.Count; j++)
                    if (ways[i].Edge == ways[j].Edge && ways[i].Along != ways[j].Along)
                    {
                        ways.RemoveAt(j);
                        ways.RemoveAt(i--);
                        cut = true;
                        break;
                    }
            if (!cut) { if (ways.Count > 0) r.Add(Run(ways)); }
            else
                while (ways.Count > 0)
                {
                    List<Way> own = new List<Way> { ways[0] };
                    ways.RemoveAt(0);
                    while (own[own.Count - 1].To != own[0].From)
                    {
                        int next = ways.FindIndex(delegate(Way w) { return w.From == own[own.Count - 1].To; });
                        if (next < 0) break;
                        own.Add(ways[next]);
                        ways.RemoveAt(next);
                    }
                    r.Add(Run(own));
                }
            r.RemoveAll(delegate(List<Vec3> l) { return l.Count < 3; });
            if (back) foreach (List<Vec3> l in r) l.Reverse();
            return r;
        }

        List<Vec3> Run(List<Way> ways)
        {
            List<Vec3> l = new List<Vec3>();
            foreach (Way w in ways)
            {
                Vec3[] e = Edge(w.Edge);
                for (int i = 0; i < e.Length; i++)
                {
                    Vec3 p = e[w.Along ? i : e.Length - 1 - i];
                    if (l.Count == 0 || (l[l.Count - 1] - p).Length > 1e-9) l.Add(p);
                }
            }
            while (l.Count > 1 && (l[0] - l[l.Count - 1]).Length <= 1e-9) l.RemoveAt(l.Count - 1);
            return l;
        }

        void Face(int id, Mesh m, Dictionary<Vec3, int> weld, int dye)
        {
            Faces++;
            string kind = Kind(id);
            List<object> a = Args(id);
            if (kind == "ORIENTED_FACE") { Face(Ref(a, 2), m, weld, dye); return; }
            StepSurface s = Surface(Ref(a, 2));
            bool same = Yes(a, 3);
            int own;
            if (paint.TryGetValue(id, out own)) dye = own;
            List<List<Vec3>> rings = new List<List<Vec3>>();
            foreach (object o in Of(a, 1)) if (o is int) rings.AddRange(Rings((int)o));
            if (s == null) { Lost++; return; }
            if (!same) foreach (List<Vec3> r in rings) r.Reverse();
            List<Vec3> pts;
            List<int[]> tris;
            try { if (!StepFill.Do(s, rings, tol, out pts, out tris)) { Lost++; return; } }
            catch (ArgumentException) { Lost++; return; }
            catch (InvalidOperationException) { Lost++; return; }
            int[] to = new int[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                int k;
                if (!weld.TryGetValue(pts[i], out k)) { weld[pts[i]] = k = m.Vertices.Count; m.Vertices.Add(pts[i]); }
                to[i] = k;
            }
            foreach (int[] t in tris)
            {
                int x = to[t[0]], y = to[t[1]], z = to[t[2]];
                if (x == y || y == z || x == z) continue;
                m.Triangles.Add(same ? new[] { x, y, z } : new[] { x, z, y });
                m.Colors.Add(dye);
            }
        }

        void Shell(int id, Mesh m, Dictionary<Vec3, int> weld, int dye)
        {
            List<object> a = Args(id);
            int from = m.Triangles.Count;
            if (Kind(id) == "ORIENTED_CLOSED_SHELL" || Kind(id) == "ORIENTED_OPEN_SHELL")
            {
                Shell(Ref(a, 2), m, weld, dye);
                if (!Yes(a, 3)) for (int i = from; i < m.Triangles.Count; i++) { int[] t = m.Triangles[i]; int k = t[1]; t[1] = t[2]; t[2] = k; }
                return;
            }
            foreach (object o in Of(a, 1)) if (o is int) Face((int)o, m, weld, dye);
        }

        bool Solid(int id, Mesh m, int dye)
        {
            string k = Kind(id);
            List<object> a = Args(id);
            int own;
            if (paint.TryGetValue(id, out own)) dye = own;
            Dictionary<Vec3, int> weld = new Dictionary<Vec3, int>(StepExact.Same);
            int from = m.Triangles.Count, first = m.Vertices.Count;
            switch (k)
            {
                case "MANIFOLD_SOLID_BREP":
                case "FACETED_BREP":
                    Shell(Ref(a, 1), m, weld, dye);
                    break;
                case "BREP_WITH_VOIDS":
                    Shell(Ref(a, 1), m, weld, dye);
                    foreach (object o in Of(a, 2)) if (o is int) Shell((int)o, m, weld, dye);
                    break;
                case "SHELL_BASED_SURFACE_MODEL":
                case "FACE_BASED_SURFACE_MODEL":
                    foreach (object o in Of(a, 1)) if (o is int) Shell((int)o, m, weld, dye);
                    return true;
                default:
                    return false;
            }
            double v = 0;
            Vec3 at0 = m.Vertices.Count > first ? m.Vertices[first] : new Vec3(0, 0, 0);
            for (int i = from; i < m.Triangles.Count; i++) { int[] t = m.Triangles[i]; v += (m.Vertices[t[0]] - at0).Dot((m.Vertices[t[1]] - at0).Cross(m.Vertices[t[2]] - at0)); }
            if (v < 0) for (int i = from; i < m.Triangles.Count; i++) { int[] t = m.Triangles[i]; int x = t[1]; t[1] = t[2]; t[2] = x; }
            return true;
        }

        double[] Units(int context)
        {
            double[] u;
            if (units.TryGetValue(context, out u)) return u;
            u = new[] { 1.0, 1.0 };
            List<object> l;
            if (Bits(context).TryGetValue("GLOBAL_UNIT_ASSIGNED_CONTEXT", out l))
                foreach (object o in Of(l, 0))
                {
                    if (!(o is int)) continue;
                    Dictionary<string, List<object>> d = Bits((int)o);
                    if (d.ContainsKey("LENGTH_UNIT")) u[0] = Size(d, 1000);
                    else if (d.ContainsKey("PLANE_ANGLE_UNIT")) u[1] = Size(d, 1);
                }
            return units[context] = u;
        }

        double Size(Dictionary<string, List<object>> d, double metre)
        {
            List<object> l;
            if (d.TryGetValue("SI_UNIT", out l))
            {
                switch (Str(l, 0))
                {
                    case ".MILLI.": return metre / 1000;
                    case ".CENTI.": return metre / 100;
                    case ".DECI.": return metre / 10;
                    case ".MICRO.": return metre / 1e6;
                    case ".KILO.": return metre * 1000;
                }
                return metre;
            }
            if (d.TryGetValue("CONVERSION_BASED_UNIT", out l))
            {
                Dictionary<string, List<object>> w = Bits(Ref(l, 1));
                foreach (KeyValuePair<string, List<object>> k in w)
                    if (k.Key.EndsWith("MEASURE_WITH_UNIT", StringComparison.Ordinal) && k.Value.Count > 1) return Num(k.Value, 0) * Size(Bits(Ref(k.Value, 1)), metre);
                string n = Str(l, 0).ToUpperInvariant();
                return n.StartsWith("INCH", StringComparison.Ordinal) ? 25.4 : n.StartsWith("FOOT", StringComparison.Ordinal) ? 304.8 : n.StartsWith("DEG", StringComparison.Ordinal) ? Math.PI / 180 : 1;
            }
            return metre == 1000 ? 1 : metre;
        }

        void Dyes()
        {
            Dictionary<int, int> known = new Dictionary<int, int>();
            foreach (int id in ids)
            {
                int i = Spot(id);
                if (b[i] != 'S' && b[i] != 'O') continue;
                string k = Word(ref i);
                if (k != "STYLED_ITEM" && k != "OVER_RIDING_STYLED_ITEM") continue;
                List<object> a = Args(id);
                int item = Ref(a, 2), dye = 0;
                foreach (object s in Of(a, 1)) if (s is int && dye == 0) dye = Dye((int)s, known, 0);
                if (item != 0 && dye != 0 && (k == "OVER_RIDING_STYLED_ITEM" || !paint.ContainsKey(item))) paint[item] = dye;
            }
        }

        int Dye(int id, Dictionary<int, int> known, int depth)
        {
            int c;
            if (known.TryGetValue(id, out c)) return c;
            if (depth > 7) return 0;
            string k = Kind(id);
            List<object> a = Args(id);
            c = 0;
            if (k == "COLOUR_RGB")
            {
                Func<int, int> part = delegate(int i) { double v = Num(a, i); return Math.Max(0, Math.Min(255, (int)Math.Round((v > 1 ? v / 255 : v) * 255))); };
                c = unchecked((int)0xFF000000) | part(1) << 16 | part(2) << 8 | part(3);
            }
            else if (k == "DRAUGHTING_PRE_DEFINED_COLOUR" || k == "PRE_DEFINED_COLOUR")
                switch (Str(a, 0).ToLowerInvariant())
                {
                    case "red": c = unchecked((int)0xFFFF0000); break;
                    case "green": c = unchecked((int)0xFF00FF00); break;
                    case "blue": c = unchecked((int)0xFF0000FF); break;
                    case "yellow": c = unchecked((int)0xFFFFFF00); break;
                    case "magenta": c = unchecked((int)0xFFFF00FF); break;
                    case "cyan": c = unchecked((int)0xFF00FFFF); break;
                    case "white": c = unchecked((int)0xFFFFFFFF); break;
                    case "black": c = unchecked((int)0xFF000000); break;
                }
            else if (k != "CURVE_STYLE" && k != "POINT_STYLE" && !k.StartsWith("SURFACE_STYLE_BOUNDARY", StringComparison.Ordinal))
                foreach (object o in a)
                {
                    if (o is int) c = Dye((int)o, known, depth + 1);
                    else if (o is List<object>) foreach (object x in (List<object>)o) if (c == 0 && x is int) c = Dye((int)x, known, depth + 1);
                    if (c != 0) break;
                }
            return known[id] = c;
        }

        sealed class Node { public string Name; public readonly List<int> Shapes = new List<int>(); public readonly List<KeyValuePair<int, int>> Kids = new List<KeyValuePair<int, int>>(); public bool Child; }

        static string Plain(string s)
        {
            if (s.IndexOf('\\') < 0) return s.Trim();
            StringBuilder r = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '\\') { r.Append(s[i]); continue; }
                if (string.CompareOrdinal(s, i, "\\X2\\", 0, 4) == 0)
                {
                    int e = s.IndexOf("\\X0\\", i, StringComparison.Ordinal), c;
                    if (e < 0) break;
                    for (int k = i + 4; k + 4 <= e; k += 4) if (int.TryParse(s.Substring(k, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out c)) r.Append((char)c);
                    i = e + 3;
                }
                else if (string.CompareOrdinal(s, i, "\\X\\", 0, 3) == 0 && i + 5 <= s.Length)
                {
                    int c;
                    if (int.TryParse(s.Substring(i + 3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out c)) r.Append((char)c);
                    i += 4;
                }
                else if (string.CompareOrdinal(s, i, "\\S\\", 0, 3) == 0 && i + 4 <= s.Length) { r.Append((char)(s[i + 3] + 128)); i += 3; }
                else r.Append(s[i]);
            }
            return r.ToString().Trim();
        }

        static StepMove Between(StepFrame from, double a, StepFrame to, double c)
        {
            StepMove m = new StepMove();
            Vec3 o = from.O * a;
            m.X = to.X * from.X.X + to.Y * from.Y.X + to.Z * from.Z.X;
            m.Y = to.X * from.X.Y + to.Y * from.Y.Y + to.Z * from.Z.Y;
            m.Z = to.X * from.X.Z + to.Y * from.Y.Z + to.Z * from.Z.Z;
            m.O = to.O * c - (m.X * o.X + m.Y * o.Y + m.Z * o.Z);
            return m;
        }

        void Build()
        {
            Dictionary<int, Node> nodes = new Dictionary<int, Node>();
            Dictionary<int, int> repOf = new Dictionary<int, int>(), pdOf = new Dictionary<int, int>();
            Dictionary<int, List<int>> more = new Dictionary<int, List<int>>();
            List<int> placed = new List<int>(), brep = new List<int>(), vertices = new List<int>();
            int faces = 0;
            foreach (int id in ids)
            {
                int i = Spot(id);
                if (b[i] == 'A' && b[i + 1] == 'D' && b[i + 9] == 'F') { faces++; continue; }
                if (b[i] == 'V' && b[i + 1] == 'E' && b[i + 2] == 'R') { vertices.Add(id); continue; }
                if (b[i] == '(' || b[i] == 'C' && b[i + 1] == 'A' || b[i] == 'D' || b[i] == 'O' || b[i] == 'E' || b[i] == 'V' || b[i] == 'L') continue;
                string k = Word(ref i);
                switch (k)
                {
                    case "SHAPE_DEFINITION_REPRESENTATION":
                        {
                            List<object> a = Args(id);
                            int pd = Ref(Args(Ref(a, 0)), 2);
                            if (Kind(pd).StartsWith("PRODUCT_DEFINITION", StringComparison.Ordinal) && !repOf.ContainsKey(pd)) { repOf[pd] = Ref(a, 1); pdOf[Ref(a, 1)] = pd; }
                            break;
                        }
                    case "SHAPE_REPRESENTATION_RELATIONSHIP":
                        {
                            List<object> a = Args(id);
                            foreach (int[] p in new[] { new[] { Ref(a, 2), Ref(a, 3) }, new[] { Ref(a, 3), Ref(a, 2) } })
                            {
                                List<int> l;
                                if (!more.TryGetValue(p[0], out l)) more[p[0]] = l = new List<int>();
                                l.Add(p[1]);
                            }
                            break;
                        }
                    case "CONTEXT_DEPENDENT_SHAPE_REPRESENTATION": placed.Add(id); break;
                    case "MANIFOLD_SOLID_BREP":
                    case "BREP_WITH_VOIDS":
                    case "FACETED_BREP":
                    case "SHELL_BASED_SURFACE_MODEL":
                    case "FACE_BASED_SURFACE_MODEL": brep.Add(id); break;
                }
            }
            tol = Math.Max(0.01, Spread(vertices) / 3000) * (faces > 20000 ? 3 : faces > 4000 ? 1.5 : 1);
            Dyes();
            HashSet<int> kids = new HashSet<int>();
            Dictionary<int, List<KeyValuePair<int, StepMove>>> under = new Dictionary<int, List<KeyValuePair<int, StepMove>>>();
            foreach (int id in placed)
            {
                List<object> a = Args(id);
                Dictionary<string, List<object>> d = Bits(Ref(a, 0));
                List<object> rel, by, use = Args(Ref(Args(Ref(a, 1)), 2));
                if (!d.TryGetValue("REPRESENTATION_RELATIONSHIP", out rel) || !d.TryGetValue("REPRESENTATION_RELATIONSHIP_WITH_TRANSFORMATION", out by)) continue;
                int one = Ref(rel, 2), two = Ref(rel, 3), parent = Ref(use, 3), child = Ref(use, 4);
                List<object> t = Args(Ref(by, 0));
                if (Kind(Ref(by, 0)) != "ITEM_DEFINED_TRANSFORMATION" || parent == 0 || child == 0) continue;
                double u1 = Units(Ref(Args(one), 2))[0], u2 = Units(Ref(Args(two), 2))[0];
                int rep;
                bool turned = repOf.TryGetValue(child, out rep) && rep == two && rep != one;
                StepFrame f1 = Frame(Ref(t, 2)), f2 = Frame(Ref(t, 3));
                List<KeyValuePair<int, StepMove>> l;
                if (!under.TryGetValue(parent, out l)) under[parent] = l = new List<KeyValuePair<int, StepMove>>();
                l.Add(new KeyValuePair<int, StepMove>(child, turned ? Between(f2, u2, f1, u1) : Between(f1, u1, f2, u2)));
                kids.Add(child);
            }
            Root = new StepPart { Name = "" };
            HashSet<int> used = new HashSet<int>();
            foreach (int pd in repOf.Keys) if (!kids.Contains(pd)) Put(pd, StepMove.None, Root, repOf, more, under, used, 0);
            foreach (int id in brep)
            {
                if (used.Contains(id)) continue;
                Mesh m = new Mesh();
                int dye;
                paint.TryGetValue(id, out dye);
                if (Solid(id, m, dye)) Add(m, StepMove.None, 1, new StepPart { Name = Plain(Str(Args(id), 0)), Depth = 1 }, Root);
            }
            Bounds(Root);
        }

        double Spread(List<int> vertices)
        {
            if (vertices.Count == 0) return 100;
            double unit = 1;
            foreach (int id in ids) if (b[Spot(id)] == '(' && Bits(id).ContainsKey("GLOBAL_UNIT_ASSIGNED_CONTEXT")) { unit = Units(id)[0]; break; }
            int step = Math.Max(1, vertices.Count / 4000);
            Vec3 lo = Corner(vertices[0]), hi = lo;
            for (int i = 0; i < vertices.Count; i += step) { Vec3 p = Corner(vertices[i]); lo = Vec3.Min(lo, p); hi = Vec3.Max(hi, p); }
            return (hi - lo).Length * unit;
        }

        void Put(int pd, StepMove by, StepPart over, Dictionary<int, int> repOf, Dictionary<int, List<int>> more, Dictionary<int, List<KeyValuePair<int, StepMove>>> under, HashSet<int> used, int depth)
        {
            if (depth > 40) return;
            StepPart own = new StepPart { Name = Named(pd), Depth = depth + 1 };
            over.Kids.Add(own);
            int rep;
            if (repOf.TryGetValue(pd, out rep))
            {
                List<int> reps = new List<int> { rep };
                List<int> l;
                if (more.TryGetValue(rep, out l)) foreach (int r in l) if (!reps.Contains(r)) reps.Add(r);
                foreach (int r in reps) Items(r, by, own, used, 0);
            }
            List<KeyValuePair<int, StepMove>> k;
            if (under.TryGetValue(pd, out k)) foreach (KeyValuePair<int, StepMove> c in k) Put(c.Key, by.Times(c.Value), own, repOf, more, under, used, depth + 1);
        }

        string Named(int pd)
        {
            List<object> p = Args(Ref(Args(Ref(Args(pd), 2)), 2));
            string n = Plain(Str(p, 1));
            return n.Length > 0 ? n : Plain(Str(p, 0));
        }

        void Items(int rep, StepMove by, StepPart own, HashSet<int> used, int depth)
        {
            List<object> a = Args(rep);
            double[] u = Units(Ref(a, 2));
            foreach (object o in Of(a, 1))
            {
                if (!(o is int)) continue;
                int id = (int)o;
                string k = Kind(id);
                if (k == "MAPPED_ITEM" && depth < 20)
                {
                    List<object> m = Args(id), src = Args(Ref(m, 1));
                    int target = Ref(m, 2);
                    if (Kind(target).StartsWith("AXIS2", StringComparison.Ordinal)) Items(Ref(src, 1), by.Times(Between(Frame(Ref(src, 0)), Units(Ref(Args(Ref(src, 1)), 2))[0], Frame(target), u[0])), own, used, depth + 1);
                    continue;
                }
                if (k != "MANIFOLD_SOLID_BREP" && k != "BREP_WITH_VOIDS" && k != "FACETED_BREP" && k != "SHELL_BASED_SURFACE_MODEL" && k != "FACE_BASED_SURFACE_MODEL") continue;
                used.Add(id);
                Mesh s;
                if (!shapes.TryGetValue(id, out s))
                {
                    double was = tol;
                    tol = was / u[0];
                    turn = u[1];
                    int dye;
                    if (!paint.TryGetValue(rep, out dye)) dye = 0;
                    int lost = Lost, faces = Faces, least = int.MaxValue;
                    for (int go = 0; go < 4; go++, tol /= 4)
                    {
                        if (go > 0) { edges.Clear(); surfaces.Clear(); }
                        Mesh m = new Mesh();
                        Lost = lost;
                        Faces = faces;
                        Solid(id, m, dye);
                        if (Lost - lost < least) { least = Lost - lost; s = m; }
                        if (least == 0 || m.Triangles.Count > 400000) break;
                    }
                    Lost = lost + least;
                    tol = was;
                    shapes[id] = s;
                }
                Add(s, by, u[0], own, null);
            }
        }

        void Add(Mesh s, StepMove by, double unit, StepPart own, StepPart over)
        {
            if (Whole.Triangles.Count + s.Triangles.Count > 6000000) throw new InvalidDataException("this STEP file has more than 6 million triangles");
            if (own.To == 0) own.From = Whole.Triangles.Count;
            int from = Whole.Vertices.Count;
            foreach (Vec3 v in s.Vertices) Whole.Vertices.Add(by.Of(v * unit));
            for (int i = 0; i < s.Triangles.Count; i++)
            {
                int[] t = s.Triangles[i];
                Whole.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from });
                Whole.Colors.Add(s.Colors[i]);
            }
            own.To = Whole.Triangles.Count;
            if (over != null) over.Kids.Add(own);
        }

        void Bounds(StepPart p)
        {
            Box3 box = null;
            for (int i = p.From; i < p.To; i++)
                foreach (int k in Whole.Triangles[i])
                {
                    Vec3 v = Whole.Vertices[k];
                    if (box == null) box = new Box3(v, v); else box = new Box3(Vec3.Min(box.Min, v), Vec3.Max(box.Max, v));
                }
            foreach (StepPart k in p.Kids)
            {
                Bounds(k);
                if (k.Box != null) box = box == null ? k.Box : new Box3(Vec3.Min(box.Min, k.Box.Min), Vec3.Max(box.Max, k.Box.Max));
            }
            p.Box = box;
        }

        public List<string> Says()
        {
            List<string> said = new List<string>();
            List<StepPart> show = new List<StepPart> { Root };
            int all = Count(Root);
            for (; ; )
            {
                StepPart open = null;
                foreach (StepPart p in show) if (p.Kids.Count > 0 && (open == null || Size(p) > Size(open))) open = p;
                if (open == null || show.Count > 1 && show.Count + open.Kids.Count > 60 && show.Count >= 8) break;
                show.Remove(open);
                foreach (StepPart k in open.Kids) if (k.Box != null) show.Add(k);
                if (show.Count > 60) break;
            }
            if (show.Count < 2) return said;
            show.Sort(delegate(StepPart x, StepPart y) { return Size(y).CompareTo(Size(x)); });
            int most = Math.Min(show.Count, 45);
            said.Add("made of " + all + " parts" + (show.Count > most ? ", the " + most + " largest" : "") + ", as name: x, y, z from to:");
            StringBuilder s = new StringBuilder();
            for (int i = 0; i < most; i++)
            {
                Box3 q = show[i].Box;
                s.Append(i == 0 ? "" : "; ").Append(show[i].Name.Length == 0 ? "part" : show[i].Name.Length > 40 ? show[i].Name.Substring(0, 40) : show[i].Name).Append(": ");
                s.Append(ModelCheck.Mm(q.Min.X)).Append(" to ").Append(ModelCheck.Mm(q.Max.X)).Append(", ").Append(ModelCheck.Mm(q.Min.Y)).Append(" to ").Append(ModelCheck.Mm(q.Max.Y)).Append(", ").Append(ModelCheck.Mm(q.Min.Z)).Append(" to ").Append(ModelCheck.Mm(q.Max.Z));
            }
            said.Add(s.ToString());
            return said;
        }

        static int Count(StepPart p) { int n = p.To > p.From ? 1 : 0; foreach (StepPart k in p.Kids) n += Count(k); return n; }
        static double Size(StepPart p) { if (p.Box == null) return 0; Vec3 s = p.Box.Size; return (s.X + 0.1) * (s.Y + 0.1) * (s.Z + 0.1); }
    }

    sealed class StepExact : IEqualityComparer<Vec3>
    {
        public static readonly StepExact Same = new StepExact();
        public bool Equals(Vec3 a, Vec3 b) { return a.X == b.X && a.Y == b.Y && a.Z == b.Z; }
        public int GetHashCode(Vec3 v) { unchecked { return (v.X.GetHashCode() * 397 ^ v.Y.GetHashCode()) * 397 ^ v.Z.GetHashCode(); } }
    }

    sealed class StepMove
    {
        public Vec3 X = new Vec3(1, 0, 0), Y = new Vec3(0, 1, 0), Z = new Vec3(0, 0, 1), O = new Vec3(0, 0, 0);
        public static readonly StepMove None = new StepMove();
        public Vec3 Turn(Vec3 p) { return X * p.X + Y * p.Y + Z * p.Z; }
        public Vec3 Of(Vec3 p) { return X * p.X + Y * p.Y + Z * p.Z + O; }
        public StepMove Times(StepMove m) { return new StepMove { X = Turn(m.X), Y = Turn(m.Y), Z = Turn(m.Z), O = Of(m.O) }; }
    }

    sealed class StepFrame
    {
        public Vec3 O, X, Y, Z;
        public Vec3 In(Vec3 p) { p = p - O; return new Vec3(p.Dot(X), p.Dot(Y), p.Dot(Z)); }
        public Vec3 Out(double x, double y, double z) { return O + X * x + Y * y + Z * z; }
    }
}
