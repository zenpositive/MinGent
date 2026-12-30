using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Xml;

namespace MinGent.Workspace
{
    public struct Vec3
    {
        public double X, Y, Z;

        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator -(Vec3 a) { return new Vec3(-a.X, -a.Y, -a.Z); }
        public static Vec3 operator *(Vec3 a, double s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator *(double s, Vec3 a) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator /(Vec3 a, double s) { return new Vec3(a.X / s, a.Y / s, a.Z / s); }

        public double Dot(Vec3 b) { return X * b.X + Y * b.Y + Z * b.Z; }
        public Vec3 Cross(Vec3 b) { return new Vec3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
        public double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }

        public Vec3 Normalized
        {
            get
            {
                double l = Length;
                return l > 0 ? new Vec3(X / l, Y / l, Z / l) : new Vec3(0, 0, 0);
            }
        }

        public static Vec3 Lerp(Vec3 a, Vec3 b, double t) { return new Vec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t); }
        public static Vec3 Min(Vec3 a, Vec3 b) { return new Vec3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z)); }
        public static Vec3 Max(Vec3 a, Vec3 b) { return new Vec3(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z)); }

        public double this[int i] { get { return i == 0 ? X : i == 1 ? Y : Z; } }

        public override string ToString()
        {
            return "[" + Geo.Num(X) + ", " + Geo.Num(Y) + ", " + Geo.Num(Z) + "]";
        }
    }

    sealed class LongKeys : IEqualityComparer<long>
    {
        public static readonly LongKeys Mixed = new LongKeys();

        public bool Equals(long a, long b) { return a == b; }

        public int GetHashCode(long k)
        {
            unchecked
            {
                ulong x = (ulong)k;
                x ^= x >> 33;
                x *= 0xff51afd7ed558ccdUL;
                x ^= x >> 33;
                x *= 0xc4ceb9fe1a85ec53UL;
                x ^= x >> 33;
                return (int)x;
            }
        }
    }

    public sealed class Box3
    {
        public Vec3 Min, Max;

        public Box3(Vec3 min, Vec3 max) { Min = min; Max = max; }

        public Vec3 Size { get { return Max - Min; } }
        public Vec3 Center { get { return (Min + Max) * 0.5; } }

        public bool Overlaps(Box3 b, double margin)
        {
            return Min.X <= b.Max.X + margin && b.Min.X <= Max.X + margin
                && Min.Y <= b.Max.Y + margin && b.Min.Y <= Max.Y + margin
                && Min.Z <= b.Max.Z + margin && b.Min.Z <= Max.Z + margin;
        }

        public override string ToString()
        {
            Vec3 s = Size;
            return Geo.Num(s.X) + " x " + Geo.Num(s.Y) + " x " + Geo.Num(s.Z) + " mm (from " + Min + " to " + Max + ")";
        }
    }

    public sealed class Mat4
    {
        readonly double[] m = new double[12];

        public Mat4() { m[0] = 1; m[5] = 1; m[10] = 1; }

        public Mat4(double[] rows)
        {
            if (rows.Length < 12) throw new ArgumentException("a matrix needs 12 or 16 numbers");
            Array.Copy(rows, m, 12);
        }

        public double this[int row, int col] { get { return m[row * 4 + col]; } set { m[row * 4 + col] = value; } }

        public static Mat4 Identity { get { return new Mat4(); } }

        public static Mat4 Translate(double x, double y, double z)
        {
            Mat4 r = new Mat4();
            r.m[3] = x; r.m[7] = y; r.m[11] = z;
            return r;
        }

        public static Mat4 Scale(double x, double y, double z)
        {
            Mat4 r = new Mat4();
            r.m[0] = x; r.m[5] = y; r.m[10] = z;
            return r;
        }

        static void SinCos(double degrees, out double s, out double c)
        {
            double a = degrees % 360;
            if (a < 0) a += 360;
            if (a == 0) { s = 0; c = 1; }
            else if (a == 90) { s = 1; c = 0; }
            else if (a == 180) { s = 0; c = -1; }
            else if (a == 270) { s = -1; c = 0; }
            else { double r = a * Math.PI / 180; s = Math.Sin(r); c = Math.Cos(r); }
        }

        public static Mat4 RotateX(double degrees)
        {
            double s, c;
            SinCos(degrees, out s, out c);
            Mat4 r = new Mat4();
            r.m[5] = c; r.m[6] = -s; r.m[9] = s; r.m[10] = c;
            return r;
        }

        public static Mat4 RotateY(double degrees)
        {
            double s, c;
            SinCos(degrees, out s, out c);
            Mat4 r = new Mat4();
            r.m[0] = c; r.m[2] = s; r.m[8] = -s; r.m[10] = c;
            return r;
        }

        public static Mat4 RotateZ(double degrees)
        {
            double s, c;
            SinCos(degrees, out s, out c);
            Mat4 r = new Mat4();
            r.m[0] = c; r.m[1] = -s; r.m[4] = s; r.m[5] = c;
            return r;
        }

        public static Mat4 Rotate(double x, double y, double z) { return RotateZ(z) * RotateY(y) * RotateX(x); }

        public static Mat4 Rotate(double degrees, Vec3 axis)
        {
            Vec3 u = axis.Normalized;
            if (u.Length == 0) return new Mat4();
            double s, c;
            SinCos(degrees, out s, out c);
            double t = 1 - c;
            Mat4 r = new Mat4();
            r.m[0] = t * u.X * u.X + c; r.m[1] = t * u.X * u.Y - s * u.Z; r.m[2] = t * u.X * u.Z + s * u.Y;
            r.m[4] = t * u.X * u.Y + s * u.Z; r.m[5] = t * u.Y * u.Y + c; r.m[6] = t * u.Y * u.Z - s * u.X;
            r.m[8] = t * u.X * u.Z - s * u.Y; r.m[9] = t * u.Y * u.Z + s * u.X; r.m[10] = t * u.Z * u.Z + c;
            return r;
        }

        public static Mat4 Mirror(Vec3 normal)
        {
            double l2 = normal.Dot(normal);
            Mat4 r = new Mat4();
            if (l2 == 0) return r;
            double[] n = { normal.X, normal.Y, normal.Z };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    r.m[i * 4 + j] = (i == j ? 1 : 0) - 2 * n[i] * n[j] / l2;
            return r;
        }

        public static Mat4 operator *(Mat4 a, Mat4 b)
        {
            Mat4 r = new Mat4();
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    double v = a.m[i * 4] * b.m[j] + a.m[i * 4 + 1] * b.m[4 + j] + a.m[i * 4 + 2] * b.m[8 + j];
                    if (j == 3) v += a.m[i * 4 + 3];
                    r.m[i * 4 + j] = v;
                }
            }
            return r;
        }

        internal Mat4 Back()
        {
            Mat4 r = new Mat4();
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++) r.m[i * 4 + j] = m[j * 4 + i];
                r.m[i * 4 + 3] = -(m[i] * m[3] + m[4 + i] * m[7] + m[8 + i] * m[11]);
            }
            return r;
        }

        public Vec3 Apply(Vec3 p)
        {
            return new Vec3(m[0] * p.X + m[1] * p.Y + m[2] * p.Z + m[3],
                            m[4] * p.X + m[5] * p.Y + m[6] * p.Z + m[7],
                            m[8] * p.X + m[9] * p.Y + m[10] * p.Z + m[11]);
        }

        public Vec3 ApplyVector(Vec3 p)
        {
            return new Vec3(m[0] * p.X + m[1] * p.Y + m[2] * p.Z,
                            m[4] * p.X + m[5] * p.Y + m[6] * p.Z,
                            m[8] * p.X + m[9] * p.Y + m[10] * p.Z);
        }

        public double Determinant
        {
            get
            {
                return m[0] * (m[5] * m[10] - m[6] * m[9]) - m[1] * (m[4] * m[10] - m[6] * m[8]) + m[2] * (m[4] * m[9] - m[5] * m[8]);
            }
        }

        public bool IsIdentity
        {
            get
            {
                for (int i = 0; i < 12; i++) if (m[i] != ((i == 0 || i == 5 || i == 10) ? 1 : 0)) return false;
                return true;
            }
        }
    }

    public static class Geo
    {
        public static double DefaultFa = 5, DefaultFs = 0.5;
        internal const double Eps = 1e-5;

        public static int Fragments(double r, double fn, double fa, double fs)
        {
            if (r < 1e-9) return 3;
            if (fn > 0) return (int)Math.Max(Math.Floor(fn), 3);
            if (fa <= 0) fa = DefaultFa;
            if (fs <= 0) fs = DefaultFs;
            return (int)Math.Ceiling(Math.Max(Math.Min(360.0 / fa, r * 2 * Math.PI / fs), 5));
        }

        public static int Fragments(double r) { return Fragments(r, 0, DefaultFa, DefaultFs); }

        public static string Num(double v)
        {
            if (Math.Abs(v) < 5e-7) v = 0;
            return Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture);
        }

        [ThreadStatic] static bool deep;

        public static T Run<T>(Func<T> work, Func<bool> cancelled)
        {
            T result = default(T);
            Exception error = null;
            Thread t = new Thread(delegate()
            {
                deep = true;
                try { result = work(); }
                catch (Exception e) { error = e; }
            }, 512 * 1024 * 1024);
            t.IsBackground = true;
            t.Start();
            while (!t.Join(100))
            {
                if (cancelled == null || !cancelled()) continue;
                try { t.Abort(); } catch (Exception) { }
                t.Join(3000);
                throw new OperationCanceledException("stopped");
            }
            if (error != null)
            {
                if (error is ThreadAbortException) throw new OperationCanceledException("stopped");
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
            }
            return result;
        }

        public static T Deep<T>(Func<T> work)
        {
            if (deep) return work();
            T result = default(T);
            Exception error = null;
            Thread t = new Thread(delegate()
            {
                deep = true;
                try { result = work(); }
                catch (Exception e) { error = e; }
            }, 512 * 1024 * 1024);
            t.IsBackground = true;
            t.Start();
            t.Join();
            if (error != null)
            {
                if (error is ThreadAbortException) throw new OperationCanceledException("stopped");
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
            }
            return result;
        }
    }

    sealed class CsgPlane
    {
        public Vec3 N;
        public double W;

        public CsgPlane(Vec3 n, double w) { N = n; W = w; }

        public CsgPlane Flipped() { return new CsgPlane(-N, -W); }

        public static CsgPlane FromPoints(List<Vec3> pts)
        {
            Vec3 n = new Vec3(0, 0, 0);
            Vec3 c = new Vec3(0, 0, 0);
            for (int i = 0; i < pts.Count; i++)
            {
                Vec3 a = pts[i], b = pts[(i + 1) % pts.Count];
                n.X += (a.Y - b.Y) * (a.Z + b.Z);
                n.Y += (a.Z - b.Z) * (a.X + b.X);
                n.Z += (a.X - b.X) * (a.Y + b.Y);
                c = c + a;
            }
            double len = n.Length;
            if (len < 1e-14) return null;
            n = n / len;
            c = c / pts.Count;
            return new CsgPlane(n, n.Dot(c));
        }

        const int Coplanar = 0, Front = 1, Back = 2, Spanning = 3;

        [ThreadStatic] static double[] distBuf;

        public void Split(CsgPolygon poly, List<CsgPolygon> coplanarFront, List<CsgPolygon> coplanarBack, List<CsgPolygon> front, List<CsgPolygon> back)
        {
            List<Vec3> pv = poly.V;
            int n = pv.Count;
            double[] dist = distBuf;
            if (dist == null || dist.Length < n) distBuf = dist = new double[Math.Max(n, 64)];
            double nx = N.X, ny = N.Y, nz = N.Z, w = W;
            int polyType = 0;
            for (int i = 0; i < n; i++)
            {
                Vec3 v = pv[i];
                double t = nx * v.X + ny * v.Y + nz * v.Z - w;
                dist[i] = t;
                polyType |= t < -Geo.Eps ? Back : t > Geo.Eps ? Front : Coplanar;
            }
            switch (polyType)
            {
                case Coplanar:
                    if (nx * poly.P.N.X + ny * poly.P.N.Y + nz * poly.P.N.Z > 0) coplanarFront.Add(poly); else coplanarBack.Add(poly);
                    return;
                case Front:
                    front.Add(poly);
                    return;
                case Back:
                    back.Add(poly);
                    return;
            }
            List<Vec3> f = new List<Vec3>(n + 2), b = new List<Vec3>(n + 2);
            for (int i = 0; i < n; i++)
            {
                int j = i + 1 == n ? 0 : i + 1;
                double di = dist[i], dj = dist[j];
                int ti = di < -Geo.Eps ? Back : di > Geo.Eps ? Front : Coplanar;
                int tj = dj < -Geo.Eps ? Back : dj > Geo.Eps ? Front : Coplanar;
                Vec3 vi = pv[i];
                if (ti != Back) f.Add(vi);
                if (ti != Front) b.Add(vi);
                if ((ti | tj) == Spanning)
                {
                    Vec3 v = Vec3.Lerp(vi, pv[j], di / (di - dj));
                    f.Add(v);
                    b.Add(v);
                }
            }
            if (f.Count >= 3) front.Add(new CsgPolygon(f, poly.P, poly.Color) { Part = poly.Part });
            if (b.Count >= 3) back.Add(new CsgPolygon(b, poly.P, poly.Color) { Part = poly.Part });
        }
    }

    sealed class CsgPolygon
    {
        public List<Vec3> V;
        public CsgPlane P;
        public int Color, Part;

        public CsgPolygon(List<Vec3> v, CsgPlane p, int color) { V = v; P = p; Color = color; }

        public static CsgPolygon Make(List<Vec3> v, int color)
        {
            for (int i = v.Count - 1; i >= 0 && v.Count > 0; i--)
            {
                Vec3 d = v[i] - v[(i + v.Count - 1) % v.Count];
                if (v.Count > 1 && d.Dot(d) < 1e-24) v.RemoveAt(i);
            }
            if (v.Count < 3) return null;
            CsgPlane p = CsgPlane.FromPoints(v);
            if (p == null) return null;
            return new CsgPolygon(v, p, color);
        }

        public CsgPolygon Flipped()
        {
            List<Vec3> r = new List<Vec3>(V);
            r.Reverse();
            return new CsgPolygon(r, P.Flipped(), Color) { Part = Part };
        }
    }

    sealed class CsgNode
    {
        CsgPlane plane;
        CsgNode front, back;
        List<CsgPolygon> polygons = new List<CsgPolygon>();
        Box3 box;
        bool inverted;

        public CsgNode(List<CsgPolygon> list)
        {
            if (list.Count > 0)
            {
                Vec3 lo = list[0].V[0], hi = lo;
                foreach (CsgPolygon p in list)
                    foreach (Vec3 v in p.V) { lo = Vec3.Min(lo, v); hi = Vec3.Max(hi, v); }
                box = new Box3(lo, hi);
            }
            Build(list);
        }

        CsgNode() { }

        public void Invert()
        {
            inverted = !inverted;
            Stack<CsgNode> todo = new Stack<CsgNode>();
            todo.Push(this);
            while (todo.Count > 0)
            {
                CsgNode n = todo.Pop();
                for (int i = 0; i < n.polygons.Count; i++) n.polygons[i] = n.polygons[i].Flipped();
                if (n.plane != null) n.plane = n.plane.Flipped();
                CsgNode t = n.front; n.front = n.back; n.back = t;
                if (n.front != null) todo.Push(n.front);
                if (n.back != null) todo.Push(n.back);
            }
        }

        static bool Outside(CsgPolygon p, Box3 b)
        {
            double e = Geo.Eps * 4;
            bool loX = true, hiX = true, loY = true, hiY = true, loZ = true, hiZ = true;
            foreach (Vec3 v in p.V)
            {
                if (v.X >= b.Min.X - e) loX = false;
                if (v.X <= b.Max.X + e) hiX = false;
                if (v.Y >= b.Min.Y - e) loY = false;
                if (v.Y <= b.Max.Y + e) hiY = false;
                if (v.Z >= b.Min.Z - e) loZ = false;
                if (v.Z <= b.Max.Z + e) hiZ = false;
            }
            return loX || hiX || loY || hiY || loZ || hiZ;
        }

        public List<CsgPolygon> ClipPolygons(List<CsgPolygon> list)
        {
            if (plane == null) return new List<CsgPolygon>(list);
            List<CsgPolygon> result = new List<CsgPolygon>();
            Stack<KeyValuePair<CsgNode, CsgPolygon>> todo = new Stack<KeyValuePair<CsgNode, CsgPolygon>>();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (box != null && Outside(list[i], box))
                {
                    if (!inverted) result.Add(list[i]);
                    continue;
                }
                todo.Push(new KeyValuePair<CsgNode, CsgPolygon>(this, list[i]));
            }
            List<CsgPolygon> f = new List<CsgPolygon>(2), b = new List<CsgPolygon>(2);
            while (todo.Count > 0)
            {
                KeyValuePair<CsgNode, CsgPolygon> it = todo.Pop();
                CsgNode n = it.Key;
                if (n.plane == null) { result.Add(it.Value); continue; }
                f.Clear();
                b.Clear();
                n.plane.Split(it.Value, f, b, f, b);
                for (int i = 0; i < f.Count; i++)
                {
                    if (n.front != null) todo.Push(new KeyValuePair<CsgNode, CsgPolygon>(n.front, f[i]));
                    else result.Add(f[i]);
                }
                if (n.back != null)
                    for (int i = 0; i < b.Count; i++) todo.Push(new KeyValuePair<CsgNode, CsgPolygon>(n.back, b[i]));
            }
            return result;
        }

        public void ClipTo(CsgNode bsp)
        {
            Stack<CsgNode> todo = new Stack<CsgNode>();
            todo.Push(this);
            while (todo.Count > 0)
            {
                CsgNode n = todo.Pop();
                if (n.polygons.Count > 0) n.polygons = bsp.ClipPolygons(n.polygons);
                if (n.front != null) todo.Push(n.front);
                if (n.back != null) todo.Push(n.back);
            }
        }

        public List<CsgPolygon> AllPolygons()
        {
            List<CsgPolygon> r = new List<CsgPolygon>();
            Stack<CsgNode> todo = new Stack<CsgNode>();
            todo.Push(this);
            while (todo.Count > 0)
            {
                CsgNode n = todo.Pop();
                r.AddRange(n.polygons);
                if (n.front != null) todo.Push(n.front);
                if (n.back != null) todo.Push(n.back);
            }
            return r;
        }

        public void Build(List<CsgPolygon> list)
        {
            if (list.Count == 0) return;
            Stack<KeyValuePair<CsgNode, CsgPolygon>> todo = new Stack<KeyValuePair<CsgNode, CsgPolygon>>();
            for (int i = list.Count - 1; i >= 0; i--) todo.Push(new KeyValuePair<CsgNode, CsgPolygon>(this, list[i]));
            List<CsgPolygon> f = new List<CsgPolygon>(2), b = new List<CsgPolygon>(2);
            while (todo.Count > 0)
            {
                KeyValuePair<CsgNode, CsgPolygon> it = todo.Pop();
                CsgNode n = it.Key;
                if (n.plane == null)
                {
                    n.plane = it.Value.P;
                    n.polygons.Add(it.Value);
                    continue;
                }
                f.Clear();
                b.Clear();
                n.plane.Split(it.Value, n.polygons, n.polygons, f, b);
                for (int i = 0; i < f.Count; i++)
                {
                    if (n.front == null) n.front = new CsgNode();
                    todo.Push(new KeyValuePair<CsgNode, CsgPolygon>(n.front, f[i]));
                }
                for (int i = 0; i < b.Count; i++)
                {
                    if (n.back == null) n.back = new CsgNode();
                    todo.Push(new KeyValuePair<CsgNode, CsgPolygon>(n.back, b[i]));
                }
            }
        }
    }

    public sealed class Solid
    {
        List<CsgPolygon> polys;
        Surface shell;
        bool loose;
        Box3 bounds;
        int mine;
        Dictionary<int, List<Solid>> apart;
        const int Wide = 1 << 20;
        [ThreadStatic] internal static List<int> Dyes;
        [ThreadStatic] internal static Plastic Shades;
        [ThreadStatic] internal static Dictionary<int, int> Matched;
        [ThreadStatic] internal static HashSet<int> Asked;
        internal Solid Raw;
        internal List<EdgeStep> Steps;
        internal bool Waiting;

        internal Solid(List<CsgPolygon> polys) { this.polys = polys; }

        internal Solid(Surface s)
        {
            if (s == null || s.Count == 0) polys = new List<CsgPolygon>();
            else shell = s;
        }

        internal List<CsgPolygon> Polys { get { return polys ?? (polys = shell.Polygons()); } }

        internal Surface Shell
        {
            get
            {
                if (shell == null && !loose)
                {
                    shell = Surface.From(polys);
                    loose = shell == null;
                }
                return shell;
            }
        }

        public static Solid Empty { get { return new Solid(new List<CsgPolygon>()); } }

        public bool IsEmpty { get { return shell == null && polys.Count == 0; } }
        public int PolygonCount { get { return polys != null ? polys.Count : shell.Count; } }

        public Box3 Bounds
        {
            get
            {
                if (bounds != null) return bounds;
                if (shell != null) return bounds = shell.Bounds;
                if (Polys.Count == 0) return bounds = new Box3(new Vec3(0, 0, 0), new Vec3(0, 0, 0));
                Vec3 lo = Polys[0].V[0], hi = lo;
                foreach (CsgPolygon p in Polys)
                    foreach (Vec3 v in p.V) { lo = Vec3.Min(lo, v); hi = Vec3.Max(hi, v); }
                return bounds = new Box3(lo, hi);
            }
        }

        internal static Solid FromFaces(List<List<Vec3>> faces, int color)
        {
            List<CsgPolygon> r = new List<CsgPolygon>(faces.Count);
            foreach (List<Vec3> f in faces)
            {
                CsgPolygon p = CsgPolygon.Make(f, color);
                if (p == null) continue;
                if (p.V.Count > 3 && !Flat(p)) Split(p, r);
                else r.Add(p);
            }
            return new Solid(r);
        }

        static bool Flat(CsgPolygon p)
        {
            foreach (Vec3 v in p.V) if (Math.Abs(p.P.N.Dot(v) - p.P.W) > 1e-7) return false;
            return true;
        }

        static void Split(CsgPolygon p, List<CsgPolygon> into)
        {
            Vec3 n = new Vec3(0, 0, 0), o = p.V[0];
            for (int i = 1; i + 1 < p.V.Count; i++) n = n + (p.V[i] - o).Cross(p.V[i + 1] - o);
            double ax = Math.Abs(n.X), ay = Math.Abs(n.Y), az = Math.Abs(n.Z);
            List<double[]> flat = new List<double[]>();
            List<int> idx = new List<int>();
            foreach (Vec3 v in p.V)
            {
                double[] q = az >= ax && az >= ay ? new[] { n.Z > 0 ? v.X : -v.X, v.Y } : ay >= ax ? new[] { n.Y > 0 ? v.Z : -v.Z, v.X } : new[] { n.X > 0 ? v.Y : -v.Y, v.Z };
                idx.Add(flat.Count);
                flat.Add(q);
            }
            int before = into.Count;
            foreach (int[] t in Ears.Triangulate2D(flat, idx))
            {
                CsgPolygon c = CsgPolygon.Make(new List<Vec3> { p.V[t[0]], p.V[t[1]], p.V[t[2]] }, p.Color);
                if (c != null) into.Add(c);
            }
            if (into.Count == before) into.Add(p);
        }

        public static Solid Cube(double x, double y, double z, bool center = false)
        {
            if (x <= 0 || y <= 0 || z <= 0) return Empty;
            double x0 = center ? -x / 2 : 0, y0 = center ? -y / 2 : 0, z0 = center ? -z / 2 : 0;
            double x1 = x0 + x, y1 = y0 + y, z1 = z0 + z;
            Vec3[] c = {
                new Vec3(x0, y0, z0), new Vec3(x1, y0, z0), new Vec3(x1, y1, z0), new Vec3(x0, y1, z0),
                new Vec3(x0, y0, z1), new Vec3(x1, y0, z1), new Vec3(x1, y1, z1), new Vec3(x0, y1, z1)
            };
            int[][] f = { new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 1, 2, 6, 5 }, new[] { 3, 0, 4, 7 } };
            List<List<Vec3>> faces = new List<List<Vec3>>();
            foreach (int[] face in f)
            {
                List<Vec3> l = new List<Vec3>();
                foreach (int i in face) l.Add(c[i]);
                faces.Add(l);
            }
            return FromFaces(faces, 0);
        }

        public static Solid Cube(double size, bool center = false) { return Cube(size, size, size, center); }

        public static Solid Sphere(double r, int segments = 0)
        {
            if (r <= 0) return Empty;
            int fragments = segments > 0 ? Math.Max(segments, 3) : Geo.Fragments(r);
            return SphereFn(r, fragments);
        }

        internal static Solid SphereFn(double r, int fragments)
        {
            int rings = (fragments + 1) / 2;
            List<Vec3[]> ring = new List<Vec3[]>();
            for (int i = 0; i < rings; i++)
            {
                double phi = Math.PI * (i + 0.5) / rings;
                double rr = r * Math.Sin(phi), z = r * Math.Cos(phi);
                Vec3[] pts = new Vec3[fragments];
                for (int j = 0; j < fragments; j++)
                {
                    double a = 2 * Math.PI * j / fragments;
                    pts[j] = new Vec3(rr * Math.Cos(a), rr * Math.Sin(a), z);
                }
                ring.Add(pts);
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            faces.Add(new List<Vec3>(ring[0]));
            List<Vec3> bottom = new List<Vec3>(ring[rings - 1]);
            bottom.Reverse();
            faces.Add(bottom);
            for (int i = 0; i < rings - 1; i++)
            {
                Vec3[] a = ring[i], b = ring[i + 1];
                for (int j = 0; j < fragments; j++)
                {
                    int k = (j + 1) % fragments;
                    faces.Add(new List<Vec3> { a[j], b[j], b[k], a[k] });
                }
            }
            return FromFaces(faces, 0);
        }

        public static Solid Cylinder(double h, double r1, double r2, bool center = false, int segments = 0)
        {
            if (h <= 0 || (r1 <= 0 && r2 <= 0)) return Empty;
            r1 = Math.Max(r1, 0);
            r2 = Math.Max(r2, 0);
            int fragments = segments > 0 ? Math.Max(segments, 3) : Geo.Fragments(Math.Max(r1, r2));
            return CylinderFn(h, r1, r2, center, fragments);
        }

        public static Solid Cylinder(double h, double r, bool center = false, int segments = 0) { return Cylinder(h, r, r, center, segments); }

        internal static Solid CylinderFn(double h, double r1, double r2, bool center, int fragments)
        {
            double z0 = center ? -h / 2 : 0, z1 = z0 + h;
            Vec3[] lo = new Vec3[fragments], hi = new Vec3[fragments];
            for (int j = 0; j < fragments; j++)
            {
                double a = 2 * Math.PI * j / fragments;
                double c = Math.Cos(a), s = Math.Sin(a);
                lo[j] = new Vec3(r1 * c, r1 * s, z0);
                hi[j] = new Vec3(r2 * c, r2 * s, z1);
            }
            List<List<Vec3>> faces = new List<List<Vec3>>();
            if (r1 > 0)
            {
                List<Vec3> b = new List<Vec3>(lo);
                b.Reverse();
                faces.Add(b);
            }
            if (r2 > 0) faces.Add(new List<Vec3>(hi));
            for (int j = 0; j < fragments; j++)
            {
                int k = (j + 1) % fragments;
                if (r1 <= 0) faces.Add(new List<Vec3> { lo[0], hi[k], hi[j] });
                else if (r2 <= 0) faces.Add(new List<Vec3> { lo[j], lo[k], hi[0] });
                else faces.Add(new List<Vec3> { lo[j], lo[k], hi[k], hi[j] });
            }
            if (r1 <= 0)
            {
                for (int j = 0; j < faces.Count; j++)
                    if (faces[j].Count == 3) faces[j][0] = new Vec3(0, 0, z0);
            }
            if (r2 <= 0)
            {
                for (int j = 0; j < faces.Count; j++)
                    if (faces[j].Count == 3) faces[j][2] = new Vec3(0, 0, z1);
            }
            return FromFaces(faces, 0);
        }

        public static Solid Polyhedron(IList<Vec3> points, IList<int[]> faces, bool openScadWinding = true)
        {
            List<List<Vec3>> list = new List<List<Vec3>>();
            foreach (int[] f in faces)
            {
                List<Vec3> pts = new List<Vec3>();
                foreach (int i in f)
                {
                    if (i < 0 || i >= points.Count) throw new ArgumentException("polyhedron face uses point " + i + ", but there are only " + points.Count + " points");
                    pts.Add(points[i]);
                }
                if (openScadWinding) pts.Reverse();
                foreach (List<Vec3> piece in Triangulate3D(pts)) list.Add(piece);
            }
            return FromFaces(list, 0);
        }

        internal static List<List<Vec3>> Triangulate3D(List<Vec3> pts)
        {
            List<List<Vec3>> r = new List<List<Vec3>>();
            if (pts.Count < 3) return r;
            CsgPlane p = CsgPlane.FromPoints(pts);
            if (p == null) return r;
            bool flat = true, convex = true;
            foreach (Vec3 v in pts) if (Math.Abs(p.N.Dot(v) - p.W) > 1e-6 * (1 + Math.Abs(p.W))) flat = false;
            for (int i = 0; i < pts.Count && flat; i++)
            {
                Vec3 a = pts[i], b = pts[(i + 1) % pts.Count], c = pts[(i + 2) % pts.Count];
                if ((b - a).Cross(c - b).Dot(p.N) < -1e-12) convex = false;
            }
            if (flat && convex) { r.Add(pts); return r; }
            List<int[]> tris = Ears.Triangulate(pts, p.N);
            foreach (int[] t in tris) r.Add(new List<Vec3> { pts[t[0]], pts[t[1]], pts[t[2]] });
            return r;
        }

        public static Solid FromMesh(Mesh mesh)
        {
            Surface closed = Surface.From(mesh);
            if (closed != null) return new Solid(closed);
            List<Vec3> vs = mesh.Vertices;
            int n = mesh.Triangles.Count;
            Vec3[] normal = new Vec3[n];
            double[] area = new double[n];
            for (int i = 0; i < n; i++)
            {
                int[] t = mesh.Triangles[i];
                Vec3 c = (vs[t[1]] - vs[t[0]]).Cross(vs[t[2]] - vs[t[0]]);
                area[i] = c.Length / 2;
                normal[i] = c.Normalized;
            }
            int[] parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            Func<int, int> find = delegate(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            Dictionary<long, int> edgeOwner = new Dictionary<long, int>(LongKeys.Mixed);
            for (int i = 0; i < n; i++)
            {
                int[] t = mesh.Triangles[i];
                for (int k = 0; k < 3; k++) edgeOwner[((long)t[k] << 32) | (uint)t[(k + 1) % 3]] = i;
            }
            for (int i = 0; i < n; i++)
            {
                if (area[i] <= 0) continue;
                int[] t = mesh.Triangles[i];
                for (int k = 0; k < 3; k++)
                {
                    int j;
                    if (!edgeOwner.TryGetValue(((long)t[(k + 1) % 3] << 32) | (uint)t[k], out j) || j == i || area[j] <= 0) continue;
                    if (normal[i].Dot(normal[j]) < 1 - 1e-9) continue;
                    int[] u = mesh.Triangles[j];
                    bool flat = true;
                    foreach (int q in u) if (Math.Abs(normal[i].Dot(vs[q] - vs[t[0]])) > 1e-6) flat = false;
                    if (!flat) continue;
                    int a = find(i), b = find(j);
                    if (a != b) parent[a] = b;
                }
            }
            Dictionary<int, List<int>> groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                if (area[i] <= 0) continue;
                int r = find(i);
                List<int> l;
                if (!groups.TryGetValue(r, out l)) groups[r] = l = new List<int>();
                l.Add(i);
            }
            List<CsgPolygon> polys = new List<CsgPolygon>(n);
            foreach (List<int> g in groups.Values)
            {
                Vec3 nsum = new Vec3(0, 0, 0), csum = new Vec3(0, 0, 0);
                double asum = 0;
                foreach (int i in g)
                {
                    int[] t = mesh.Triangles[i];
                    nsum = nsum + normal[i] * area[i];
                    csum = csum + (vs[t[0]] + vs[t[1]] + vs[t[2]]) * (area[i] / 3);
                    asum += area[i];
                }
                Vec3 pn = nsum.Normalized;
                if (pn.Length == 0) continue;
                CsgPlane plane = new CsgPlane(pn, pn.Dot(csum / asum));
                foreach (List<int> loop in MergeConvex(mesh, g, pn))
                {
                    List<Vec3> pts = new List<Vec3>(loop.Count);
                    foreach (int q in loop) pts.Add(vs[q]);
                    int color = mesh.Colors != null && g[0] < mesh.Colors.Count ? mesh.Colors[g[0]] : 0;
                    polys.Add(new CsgPolygon(pts, plane, color));
                }
            }
            return new Solid(polys);
        }

        static List<List<int>> MergeConvex(Mesh mesh, List<int> group, Vec3 pn)
        {
            List<List<int>> loops = new List<List<int>>(group.Count);
            Dictionary<long, int> owner = new Dictionary<long, int>(LongKeys.Mixed);
            foreach (int ti in group)
            {
                int[] t = mesh.Triangles[ti];
                int id = loops.Count;
                loops.Add(new List<int> { t[0], t[1], t[2] });
                for (int k = 0; k < 3; k++) owner[((long)t[k] << 32) | (uint)t[(k + 1) % 3]] = id;
            }
            if (group.Count == 1) return loops;
            bool merged = true;
            int rounds = 0;
            while (merged && rounds++ < 64)
            {
                merged = false;
                for (int pi = 0; pi < loops.Count; pi++)
                {
                    List<int> p = loops[pi];
                    if (p == null) continue;
                    for (int k = 0; k < p.Count; k++)
                    {
                        int a = p[k], b = p[(k + 1) % p.Count];
                        int qi;
                        if (!owner.TryGetValue(((long)b << 32) | (uint)a, out qi) || qi == pi || loops[qi] == null) continue;
                        List<int> q = loops[qi];
                        int qa = q.IndexOf(a);
                        if (qa < 0 || q[(qa + q.Count - 1) % q.Count] != b) continue;
                        if (!Turns(mesh.Vertices, p[(k + p.Count - 1) % p.Count], a, q[(qa + 1) % q.Count], pn) || !Turns(mesh.Vertices, q[(qa + q.Count - 2) % q.Count], b, p[(k + 2) % p.Count], pn)) continue;
                        List<int> joined = new List<int>(p.Count + q.Count - 2);
                        for (int s = 0; s < p.Count; s++) joined.Add(p[(k + 1 + s) % p.Count]);
                        for (int s = 1; s < q.Count - 1; s++) joined.Add(q[(qa + s) % q.Count]);
                        if (!Distinct(p, q, a, b)) continue;
                        loops[pi] = joined;
                        loops[qi] = null;
                        for (int s = 0; s < q.Count; s++) owner[((long)q[s] << 32) | (uint)q[(s + 1) % q.Count]] = pi;
                        owner.Remove(((long)a << 32) | (uint)b);
                        owner.Remove(((long)b << 32) | (uint)a);
                        k = p.Count - 2;
                        p = joined;
                        merged = true;
                    }
                }
            }
            List<List<int>> r = new List<List<int>>();
            foreach (List<int> l in loops) if (l != null) r.Add(l);
            return r;
        }

        static bool Distinct(List<int> p, List<int> q, int a, int b)
        {
            List<int> small = p.Count < q.Count ? p : q, big = p.Count < q.Count ? q : p;
            if (small.Count > 16)
            {
                HashSet<int> seen = new HashSet<int>(small);
                foreach (int v in big) if (v != a && v != b && seen.Contains(v)) return false;
                return true;
            }
            foreach (int v in big)
            {
                if (v == a || v == b) continue;
                foreach (int u in small) if (u == v) return false;
            }
            return true;
        }

        static bool Turns(List<Vec3> vs, int i, int j, int k, Vec3 pn)
        {
            Vec3 a = vs[i], b = vs[j], c = vs[k];
            return (b - a).Cross(c - b).Dot(pn) >= -1e-9 * Math.Max(1, (b - a).Length * (c - b).Length);
        }

        internal Solid Bare() { return new Solid(polys) { shell = shell, loose = loose, bounds = bounds }; }

        Dictionary<int, List<Solid>> Pieces()
        {
            if (apart != null) return apart;
            return new Dictionary<int, List<Solid>> { { mine, new List<Solid> { Bare() } } };
        }

        Solid Like(Solid from, Func<Solid, Solid> change)
        {
            if (ReferenceEquals(this, from)) return this;
            mine = from.mine;
            if (from.apart == null) return this;
            apart = new Dictionary<int, List<Solid>>();
            foreach (KeyValuePair<int, List<Solid>> kv in from.apart) apart[kv.Key] = kv.Value.ConvertAll(delegate(Solid s) { return change(s); });
            return this;
        }

        Solid Both(Solid a, Solid b)
        {
            if (a.apart == null && b.apart == null && a.mine == b.mine) { mine = a.mine; return this; }
            apart = new Dictionary<int, List<Solid>>();
            foreach (Solid s in new[] { a, b })
                foreach (KeyValuePair<int, List<Solid>> kv in s.Pieces())
                {
                    List<Solid> l;
                    if (!apart.TryGetValue(kv.Key, out l)) apart[kv.Key] = l = new List<Solid>();
                    l.AddRange(kv.Value);
                }
            return this;
        }

        internal Dictionary<int, Solid> Bodies()
        {
            Dictionary<int, List<Solid>> all = new Dictionary<int, List<Solid>>();
            foreach (KeyValuePair<int, List<Solid>> kv in Pieces())
            {
                List<Solid> l;
                if (!all.TryGetValue(kv.Key % Wide, out l)) all[kv.Key % Wide] = l = new List<Solid>();
                l.AddRange(kv.Value);
            }
            Dictionary<int, Solid> r = new Dictionary<int, Solid>();
            foreach (KeyValuePair<int, List<Solid>> kv in all)
            {
                Solid s = UnionAll(kv.Value);
                if (!s.IsEmpty) r[kv.Key] = s;
            }
            return r;
        }

        void Rekey(Func<int, int> change)
        {
            if (apart == null) { mine = change(mine); return; }
            Dictionary<int, List<Solid>> old = apart;
            apart = new Dictionary<int, List<Solid>>();
            foreach (KeyValuePair<int, List<Solid>> kv in old)
            {
                int id = change(kv.Key);
                List<Solid> l;
                if (!apart.TryGetValue(id, out l)) apart[id] = l = new List<Solid>();
                l.AddRange(kv.Value);
            }
        }

        internal Solid Kept(Solid from)
        {
            if (Dyes != null && !ReferenceEquals(this, from) && from.apart == null && apart == null) mine = from.mine;
            return this;
        }

        internal Dictionary<int, List<KeyValuePair<int, Solid>>> Inks(List<int> dyes)
        {
            Dictionary<int, List<KeyValuePair<int, Solid>>> r = new Dictionary<int, List<KeyValuePair<int, Solid>>>();
            foreach (KeyValuePair<int, List<Solid>> kv in Pieces())
            {
                Solid s = UnionAll(kv.Value);
                if (s.IsEmpty) continue;
                int dye = kv.Key / Wide;
                List<KeyValuePair<int, Solid>> l;
                if (!r.TryGetValue(kv.Key % Wide, out l)) r[kv.Key % Wide] = l = new List<KeyValuePair<int, Solid>>();
                l.Add(new KeyValuePair<int, Solid>(dye > 0 && dye < dyes.Count ? dyes[dye] : -1, s));
            }
            foreach (List<KeyValuePair<int, Solid>> l in r.Values)
            {
                for (int i = 0; i < l.Count; i++)
                    for (int k = i + 1; k < l.Count; k++)
                        if (l[i].Value.Bounds.Overlaps(l[k].Value.Bounds, 0)) l[i] = new KeyValuePair<int, Solid>(l[i].Key, l[i].Value.Difference(l[k].Value));
                l.RemoveAll(delegate(KeyValuePair<int, Solid> x) { return x.Value.IsEmpty || Math.Abs(x.Value.Volume) < 0.01; });
            }
            return r;
        }

        public Solid Transform(Mat4 m)
        {
            if (m.IsIdentity) return this;
            return Moved(m).Like(this, delegate(Solid s) { return s.Moved(m); });
        }

        Solid Moved(Mat4 m)
        {
            if (shell != null && Math.Abs(m.Determinant) > 1e-12) return new Solid(shell.Moved(m));
            bool flip = m.Determinant < 0;
            List<CsgPolygon> r = new List<CsgPolygon>(Polys.Count);
            foreach (CsgPolygon p in Polys)
            {
                List<Vec3> v = new List<Vec3>(p.V.Count);
                foreach (Vec3 x in p.V) v.Add(m.Apply(x));
                if (flip) v.Reverse();
                CsgPolygon q = CsgPolygon.Make(v, p.Color);
                if (q != null) { q.Part = p.Part; r.Add(q); }
            }
            return new Solid(r);
        }

        public Solid Tagged(int part, bool over)
        {
            if (Dyes != null)
            {
                bool bare = mine % Wide == 0;
                if (apart != null) foreach (int k in apart.Keys) bare &= k % Wide == 0;
                if (over || bare)
                {
                    Solid d = Tagged(part);
                    d.mine = mine;
                    d.apart = apart;
                    d.Rekey(delegate(int id) { return part + id / Wide * Wide; });
                    return d;
                }
            }
            if (over || mine == 0 && apart == null) return Tagged(part);
            if (apart == null) return this;
            Solid r;
            if (shell != null) r = new Solid(shell.Marked(part));
            else
            {
                List<CsgPolygon> l = new List<CsgPolygon>(Polys.Count);
                foreach (CsgPolygon p in Polys) l.Add(p.Part != 0 ? p : new CsgPolygon(p.V, p.P, p.Color) { Part = part });
                r = new Solid(l);
            }
            r.apart = new Dictionary<int, List<Solid>>();
            foreach (KeyValuePair<int, List<Solid>> kv in apart)
            {
                int id = kv.Key % Wide == 0 ? kv.Key + part : kv.Key;
                List<Solid> l;
                if (!r.apart.TryGetValue(id, out l)) r.apart[id] = l = new List<Solid>();
                l.AddRange(kv.Value);
            }
            return r;
        }

        public Solid Tagged(int part)
        {
            if (shell != null) return new Solid(shell.Painted(int.MinValue, part)) { mine = part };
            List<CsgPolygon> r = new List<CsgPolygon>(Polys.Count);
            foreach (CsgPolygon p in Polys) r.Add(new CsgPolygon(p.V, p.P, p.Color) { Part = part });
            return new Solid(r) { mine = part };
        }

        public Solid Translate(double x, double y, double z) { return Transform(Mat4.Translate(x, y, z)); }
        public Solid Translate(Vec3 v) { return Transform(Mat4.Translate(v.X, v.Y, v.Z)); }
        public Solid Rotate(double x, double y, double z) { return Transform(Mat4.Rotate(x, y, z)); }
        public Solid Rotate(double degrees, Vec3 axis) { return Transform(Mat4.Rotate(degrees, axis)); }
        public Solid Scale(double x, double y, double z) { return Transform(Mat4.Scale(x, y, z)); }
        public Solid Scale(double s) { return Transform(Mat4.Scale(s, s, s)); }
        public Solid Mirror(double x, double y, double z) { return Transform(Mat4.Mirror(new Vec3(x, y, z))); }

        static double Along(Vec3 v, int d) { return d == 0 ? v.X : d == 1 ? v.Y : v.Z; }

        public Solid Stretch(int d, double cut, double by, bool both)
        {
            if (Math.Abs(by) < 1e-9 || IsEmpty) return this;
            return Pulled(d, cut, by, both).Like(this, delegate(Solid s) { return s.Pulled(d, cut, by, both); });
        }

        Solid Pulled(int d, double cut, double by, bool both)
        {
            Vec3 way = d == 0 ? new Vec3(1, 0, 0) : d == 1 ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1), low = way * (both ? -by / 2 : 0), high = way * (both ? by / 2 : by);
            if (by < 0)
            {
                Box3 b = Bounds;
                double big = 2 * b.Size.Length + 10, from = both ? cut + by / 2 : cut, to = from - by;
                Vec3 mid = b.Center, at = mid + way * (from - big / 2 - Along(mid, d)), next = mid + way * (to + big / 2 - Along(mid, d));
                Solid box = Cube(big, true), a = Intersection(this, box.Moved(Mat4.Translate(at.X, at.Y, at.Z))), c = Intersection(this, box.Moved(Mat4.Translate(next.X, next.Y, next.Z)));
                return a.Moved(Mat4.Translate(low.X, low.Y, low.Z)).Union(c.Moved(Mat4.Translate(high.X, high.Y, high.Z)));
            }
            List<CsgPolygon> r = new List<CsgPolygon>();
            foreach (CsgPolygon p in Polys)
            {
                int n = p.V.Count;
                List<Vec3> l = new List<Vec3>(), h = new List<Vec3>();
                Vec3 up = way, down = way;
                bool rises = false, falls = false;
                for (int i = 0; i < n; i++)
                {
                    Vec3 v = p.V[i], w = p.V[(i + 1) % n];
                    bool vh = Along(v, d) > cut + 1e-7, wh = Along(w, d) > cut + 1e-7;
                    if (vh) h.Add(v + high); else l.Add(v + low);
                    if (vh == wh) continue;
                    double t = Math.Max(0, Math.Min(1, (cut - Along(v, d)) / (Along(w, d) - Along(v, d))));
                    Vec3 x = v + (w - v) * t;
                    x = x + way * (cut - Along(x, d));
                    l.Add(x + low);
                    h.Add(x + high);
                    if (wh) { up = x; rises = true; } else { down = x; falls = true; }
                }
                foreach (List<Vec3> v in new[] { l, h, rises && falls ? new List<Vec3> { down + low, up + low, up + high, down + high } : null })
                {
                    if (v == null || v.Count < 3) continue;
                    CsgPolygon q = CsgPolygon.Make(v, p.Color);
                    if (q == null) continue;
                    q.Part = p.Part;
                    r.Add(q);
                }
            }
            return new Solid(r);
        }

        public Solid Color(int argb)
        {
            if (Asked != null && argb != 0) Asked.Add(argb & 0xFFFFFF);
            if (Dyes != null && Shades != null && argb != 0)
            {
                int near = Shades.Nearest(argb), asked = argb & 0xFFFFFF;
                if (Matched != null && near != asked) Matched[asked] = near;
                argb = near | unchecked((int)0xFF000000);
            }
            Solid r = Painted(argb).Like(this, delegate(Solid s) { return s.Painted(argb); });
            if (Dyes == null) return r;
            int k = Dyes.IndexOf(argb & 0xFFFFFF);
            if (k < 1) { k = Dyes.Count; Dyes.Add(argb & 0xFFFFFF); }
            r.Rekey(delegate(int id) { return id % Wide + k * Wide; });
            return r;
        }

        Solid Painted(int argb)
        {
            if (shell != null) return new Solid(shell.Painted(argb, int.MinValue));
            List<CsgPolygon> r = new List<CsgPolygon>(Polys.Count);
            foreach (CsgPolygon p in Polys) r.Add(new CsgPolygon(p.V, p.P, argb) { Part = p.Part });
            return new Solid(r);
        }

        public Solid Color(string color) { return Color(Geo3Color.Parse(color)); }

        static List<CsgPolygon> Copy(List<CsgPolygon> l) { return new List<CsgPolygon>(l); }

        static List<CsgPolygon> Flip(List<CsgPolygon> l)
        {
            List<CsgPolygon> r = new List<CsgPolygon>(l.Count);
            foreach (CsgPolygon p in l) r.Add(p.Flipped());
            return r;
        }

        public Solid Union(Solid b)
        {
            if (b == null || b.IsEmpty) return this;
            if (IsEmpty) return b;
            return Joined(b).Both(this, b);
        }

        Solid Joined(Solid b)
        {
            if (!Bounds.Overlaps(b.Bounds, Geo.Eps))
            {
                if (Shell != null && b.Shell != null) return new Solid(Surface.Join(Shell, b.Shell));
                List<CsgPolygon> all = Copy(Polys);
                all.AddRange(b.Polys);
                return new Solid(all);
            }
            if (Shell != null && b.Shell != null) return new Solid(Weave.Run(Shell, b.Shell, 0));
            Solid self = this;
            return Geo.Deep(delegate()
            {
                CsgNode ta = new CsgNode(Copy(self.Polys)), tb = new CsgNode(Copy(b.Polys));
                List<CsgPolygon> a1 = tb.ClipPolygons(self.Polys);
                List<CsgPolygon> b1 = ta.ClipPolygons(b.Polys);
                List<CsgPolygon> b2 = ta.ClipPolygons(Flip(b1));
                a1.AddRange(Flip(b2));
                return new Solid(a1);
            });
        }

        public Solid Difference(Solid b)
        {
            if (b == null || b.IsEmpty || IsEmpty) return this;
            if (!Bounds.Overlaps(b.Bounds, Geo.Eps)) return this;
            return Without(b).Like(this, delegate(Solid s) { return s.Difference(b); });
        }

        Solid Without(Solid b)
        {
            if (Shell != null && b.Shell != null) return new Solid(Weave.Run(Shell, b.Shell, 1));
            Solid self = this;
            return Geo.Deep(delegate()
            {
                CsgNode ta = new CsgNode(Copy(self.Polys)), tb = new CsgNode(Copy(b.Polys));
                ta.Invert();
                List<CsgPolygon> a1 = tb.ClipPolygons(Flip(self.Polys));
                List<CsgPolygon> b1 = ta.ClipPolygons(b.Polys);
                List<CsgPolygon> b2 = ta.ClipPolygons(Flip(b1));
                a1.AddRange(Flip(b2));
                return new Solid(Flip(a1));
            });
        }

        public Solid Intersection(Solid b)
        {
            if (b == null || b.IsEmpty || IsEmpty) return Empty;
            if (!Bounds.Overlaps(b.Bounds, Geo.Eps)) return Empty;
            Solid tagged = mine == 0 && apart == null ? b : this, other = ReferenceEquals(tagged, b) ? this : b;
            return Shared(b).Like(tagged, delegate(Solid s) { return s.Intersection(other); });
        }

        Solid Shared(Solid b)
        {
            if (Shell != null && b.Shell != null) return new Solid(Weave.Run(Shell, b.Shell, 2));
            Solid self = this;
            return Geo.Deep(delegate()
            {
                CsgNode ta = new CsgNode(Copy(self.Polys)), tb = new CsgNode(Copy(b.Polys));
                ta.Invert();
                List<CsgPolygon> b1 = ta.ClipPolygons(b.Polys);
                tb.Invert();
                List<CsgPolygon> a1 = tb.ClipPolygons(Flip(self.Polys));
                List<CsgPolygon> b3 = ta.ClipPolygons(Flip(b1));
                a1.AddRange(b3);
                return new Solid(Flip(a1));
            });
        }

        public static Solid Union(params Solid[] parts) { return UnionAll(parts); }

        public static Solid UnionAll(IList<Solid> parts)
        {
            List<Solid> list = new List<Solid>();
            foreach (Solid s in parts) if (s != null && !s.IsEmpty) list.Add(s);
            if (list.Count == 0) return Empty;
            while (list.Count > 1)
            {
                List<Solid> next = new List<Solid>();
                for (int i = 0; i < list.Count; i += 2)
                    next.Add(i + 1 < list.Count ? list[i].Union(list[i + 1]) : list[i]);
                list = next;
            }
            return list[0];
        }

        public static Solid Difference(Solid a, params Solid[] cut)
        {
            if (a == null) return Empty;
            Solid holes = UnionAll(cut);
            return a.Difference(holes);
        }

        public static Solid Intersection(params Solid[] parts)
        {
            if (parts.Length == 0) return Empty;
            Solid r = parts[0];
            for (int i = 1; i < parts.Length; i++) r = r.Intersection(parts[i]);
            return r;
        }

        public static Solid Hull(params Solid[] parts) { return Hull3D.Of(parts); }

        public Solid Hull() { return Hull3D.Of(this); }

        public Solid Minkowski(Solid b) { return Hull3D.Minkowski(this, b); }

        public Mesh ToMesh() { return Shell != null ? Shell.ToMesh() : Mesh.FromPolygons(Polys); }

        public double Volume { get { return ToMesh().Volume; } }

        public void Save(string path) { ToMesh().Save(path); }

        public static Solid Load(string path) { return FromMesh(Mesh.Load(path).Whole()); }

        internal IEnumerable<List<Vec3>> Faces()
        {
            foreach (CsgPolygon p in Polys) yield return p.V;
        }
    }

    static class Geo3Color
    {
        public static int Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            try
            {
                System.Drawing.Color c = System.Drawing.ColorTranslator.FromHtml(s.Trim());
                if (c.IsEmpty) return 0;
                return c.ToArgb();
            }
            catch (Exception) { return 0; }
        }
    }

    public sealed class Mesh
    {
        public List<Vec3> Vertices = new List<Vec3>();
        public List<int[]> Triangles = new List<int[]>();
        public List<int> Colors = new List<int>();
        public readonly List<KeyValuePair<int, string>> Named = new List<KeyValuePair<int, string>>();
        public int Side;
        public List<string> Told;
        internal bool Drawn, Gives;
        internal Mesh Firm;
        public int Pieces = 1;

        sealed class Welder
        {
            readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>(LongKeys.Mixed);
            readonly List<Vec3> verts;
            readonly double cell, tol;

            public Welder(List<Vec3> verts, double tol)
            {
                this.verts = verts;
                this.tol = tol;
                cell = tol * 4;
            }

            static long Key(long x, long y, long z) { return (x * 73856093L) ^ (y * 19349663L) ^ (z * 83492791L); }

            public int Add(Vec3 v)
            {
                long cx = (long)Math.Floor(v.X / cell), cy = (long)Math.Floor(v.Y / cell), cz = (long)Math.Floor(v.Z / cell);
                double t2 = tol * tol;
                for (long dx = -1; dx <= 1; dx++)
                    for (long dy = -1; dy <= 1; dy++)
                        for (long dz = -1; dz <= 1; dz++)
                        {
                            List<int> l;
                            if (!grid.TryGetValue(Key(cx + dx, cy + dy, cz + dz), out l)) continue;
                            foreach (int i in l)
                            {
                                Vec3 d = verts[i] - v;
                                if (d.Dot(d) <= t2) return i;
                            }
                        }
                int idx = verts.Count;
                verts.Add(v);
                long k = Key(cx, cy, cz);
                List<int> list;
                if (!grid.TryGetValue(k, out list)) grid[k] = list = new List<int>();
                list.Add(idx);
                return idx;
            }
        }

        internal const double WeldTol = 5e-5;

        internal static Mesh FromTriangles(List<Vec3[]> tris, List<int> colors, List<int> kept)
        {
            Mesh m = new Mesh();
            Welder w = new Welder(m.Vertices, WeldTol);
            for (int i = 0; i < tris.Count; i++)
            {
                int a = w.Add(tris[i][0]), b = w.Add(tris[i][1]), c = w.Add(tris[i][2]);
                if (a == b || b == c || a == c) continue;
                m.Triangles.Add(new[] { a, b, c });
                m.Colors.Add(colors != null && i < colors.Count ? colors[i] : 0);
                if (kept != null) kept.Add(i);
            }
            return m;
        }

        internal static Mesh FromPolygons(List<CsgPolygon> polys)
        {
            Mesh m = new Mesh();
            if (polys.Count == 0) return m;
            List<Vec3> raw = new List<Vec3>();
            foreach (CsgPolygon p in polys) raw.AddRange(p.V);
            int[] map = Cluster(raw, WeldTol, m.Vertices);
            List<List<int>> faces = new List<List<int>>(polys.Count);
            List<int> colors = new List<int>(polys.Count);
            int at = 0;
            foreach (CsgPolygon p in polys)
            {
                List<int> f = new List<int>(p.V.Count);
                for (int k = 0; k < p.V.Count; k++)
                {
                    int i = map[at + k];
                    if (f.Count == 0 || f[f.Count - 1] != i) f.Add(i);
                }
                at += p.V.Count;
                while (f.Count > 1 && f[0] == f[f.Count - 1]) f.RemoveAt(f.Count - 1);
                if (f.Count < 3) continue;
                faces.Add(f);
                colors.Add(p.Color);
            }
            FixTJunctions(m.Vertices, faces);
            for (int fi = 0; fi < faces.Count; fi++)
            {
                List<int> f = faces[fi];
                RemoveSpikes(m.Vertices, f);
                if (f.Count < 3 || TwiceArea(m.Vertices, f) < 1e-10) continue;
                Triangulate(m, f, colors[fi]);
            }
            RemoveFins(m);
            Heal(m);
            return m;
        }

        static List<KeyValuePair<int, int>> Missing(List<int[]> tris)
        {
            HashSet<long> have = new HashSet<long>(LongKeys.Mixed);
            foreach (int[] t in tris) for (int i = 0; i < 3; i++) have.Add(((long)t[i] << 32) | (uint)t[(i + 1) % 3]);
            List<KeyValuePair<int, int>> l = new List<KeyValuePair<int, int>>();
            foreach (int[] t in tris)
                for (int i = 0; i < 3; i++)
                {
                    int a = t[i], b = t[(i + 1) % 3];
                    if (!have.Contains(((long)b << 32) | (uint)a)) l.Add(new KeyValuePair<int, int>(b, a));
                }
            return l;
        }

        static void Heal(Mesh m)
        {
            int open, bad;
            if (m.IsWatertight(out open, out bad) || open + bad > 4000) return;
            for (int pass = 0; pass < 8; pass++)
            {
                double tol = new[] { 0.0, 0.002, 0.01, 0.03 }[pass % 4];
                Mesh h = new Mesh();
                h.Vertices = m.Vertices;
                h.Triangles = new List<int[]>(m.Triangles);
                h.Colors = new List<int>(m.Colors);
                if (pass >= 4) Cut(h);
                if (tol > 0) Pinch(h, tol);
                Patch(h);
                int o, b;
                bool closed = h.IsWatertight(out o, out b);
                if (!closed && o + b >= open + bad) continue;
                m.Triangles = h.Triangles;
                m.Colors = h.Colors;
                open = o;
                bad = b;
                if (closed) return;
            }
        }

        static void Cut(Mesh m)
        {
            Dictionary<long, int> count = new Dictionary<long, int>(LongKeys.Mixed);
            foreach (int[] t in m.Triangles)
                for (int i = 0; i < 3; i++)
                {
                    long k = ((long)t[i] << 32) | (uint)t[(i + 1) % 3];
                    int c;
                    count.TryGetValue(k, out c);
                    count[k] = c + 1;
                }
            List<int[]> tris = new List<int[]>(m.Triangles.Count);
            List<int> cols = new List<int>(m.Triangles.Count);
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                bool drop = false;
                double longest = 0;
                for (int k = 0; k < 3; k++)
                {
                    int a = t[k], b = t[(k + 1) % 3], c;
                    longest = Math.Max(longest, (m.Vertices[a] - m.Vertices[b]).Length);
                    if (count[((long)a << 32) | (uint)b] > 1 || (count.TryGetValue(((long)b << 32) | (uint)a, out c) && c > 1)) drop = true;
                }
                double area = (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]).Length;
                if (drop && (longest < 0.3 || area < 0.02 * longest)) continue;
                tris.Add(t);
                cols.Add(m.Colors[i]);
            }
            m.Triangles = tris;
            m.Colors = cols;
        }

        static void Pinch(Mesh m, double tol)
        {
            HashSet<int> rim = new HashSet<int>();
            foreach (KeyValuePair<int, int> e in Missing(m.Triangles)) { rim.Add(e.Key); rim.Add(e.Value); }
            Dictionary<long, int> count = new Dictionary<long, int>(LongKeys.Mixed);
            foreach (int[] t in m.Triangles)
                for (int i = 0; i < 3; i++)
                {
                    long k = ((long)t[i] << 32) | (uint)t[(i + 1) % 3];
                    int c;
                    count.TryGetValue(k, out c);
                    count[k] = c + 1;
                    if (c > 0) { rim.Add(t[i]); rim.Add(t[(i + 1) % 3]); }
                }
            int[] ids = new int[rim.Count];
            rim.CopyTo(ids);
            Array.Sort(ids);
            Dictionary<int, int> to = new Dictionary<int, int>();
            for (int i = 0; i < ids.Length; i++)
            {
                if (to.ContainsKey(ids[i])) continue;
                for (int j = i + 1; j < ids.Length; j++)
                    if (!to.ContainsKey(ids[j]) && (m.Vertices[ids[i]] - m.Vertices[ids[j]]).Length <= tol) to[ids[j]] = ids[i];
            }
            if (to.Count == 0) return;
            List<int[]> tris = new List<int[]>(m.Triangles.Count);
            List<int> cols = new List<int>(m.Triangles.Count);
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = (int[])m.Triangles[i].Clone();
                for (int k = 0; k < 3; k++) { int n; if (to.TryGetValue(t[k], out n)) t[k] = n; }
                if (t[0] == t[1] || t[1] == t[2] || t[0] == t[2]) continue;
                tris.Add(t);
                cols.Add(m.Colors[i]);
            }
            m.Triangles = tris;
            m.Colors = cols;
            RemoveFins(m);
        }

        static void Patch(Mesh m)
        {
            Dictionary<int, List<int>> next = new Dictionary<int, List<int>>();
            foreach (KeyValuePair<int, int> e in Missing(m.Triangles))
            {
                List<int> l;
                if (!next.TryGetValue(e.Key, out l)) next[e.Key] = l = new List<int>();
                l.Add(e.Value);
            }
            foreach (int start in new List<int>(next.Keys))
                while (next[start].Count > 0)
                {
                    List<int> loop = new List<int> { start };
                    int at = start;
                    bool closed = false;
                    while (loop.Count < 400)
                    {
                        List<int> l;
                        if (!next.TryGetValue(at, out l) || l.Count == 0) break;
                        at = l[l.Count - 1];
                        l.RemoveAt(l.Count - 1);
                        if (at == start) { closed = true; break; }
                        int seen = loop.IndexOf(at);
                        if (seen >= 0)
                        {
                            Fill(m, loop.GetRange(seen, loop.Count - seen));
                            loop.RemoveRange(seen + 1, loop.Count - seen - 1);
                            continue;
                        }
                        loop.Add(at);
                    }
                    if (closed) Fill(m, loop);
                }
        }

        static void Fill(Mesh m, List<int> loop)
        {
            if (loop.Count < 3) return;
            Vec3 lo = m.Vertices[loop[0]], hi = lo, n = new Vec3(0, 0, 0);
            for (int i = 0; i < loop.Count; i++)
            {
                Vec3 v = m.Vertices[loop[i]];
                lo = new Vec3(Math.Min(lo.X, v.X), Math.Min(lo.Y, v.Y), Math.Min(lo.Z, v.Z));
                hi = new Vec3(Math.Max(hi.X, v.X), Math.Max(hi.Y, v.Y), Math.Max(hi.Z, v.Z));
                n = n + (v - m.Vertices[loop[0]]).Cross(m.Vertices[loop[(i + 1) % loop.Count]] - m.Vertices[loop[0]]);
            }
            double size = (hi - lo).Length, width = size > 0 ? n.Length / size : 0;
            if (size > 0.5 && width > 0.05) return;
            while (loop.Count > 3)
            {
                int best = 0;
                double least = double.MaxValue;
                for (int i = 0; i < loop.Count; i++)
                {
                    double d = (m.Vertices[loop[(i + loop.Count - 1) % loop.Count]] - m.Vertices[loop[(i + 1) % loop.Count]]).Length;
                    if (d < least) { least = d; best = i; }
                }
                m.Triangles.Add(new[] { loop[(best + loop.Count - 1) % loop.Count], loop[best], loop[(best + 1) % loop.Count] });
                m.Colors.Add(0);
                loop.RemoveAt(best);
            }
            m.Triangles.Add(new[] { loop[0], loop[1], loop[2] });
            m.Colors.Add(0);
        }

        static int[] Cluster(List<Vec3> pts, double tol, List<Vec3> output)
        {
            int n = pts.Count;
            int[] parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            Func<int, int> find = delegate(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>(LongKeys.Mixed);
            double t2 = tol * tol;
            for (int i = 0; i < n; i++)
            {
                Vec3 v = pts[i];
                long cx = (long)Math.Floor(v.X / tol), cy = (long)Math.Floor(v.Y / tol), cz = (long)Math.Floor(v.Z / tol);
                for (long dx = -1; dx <= 1; dx++)
                    for (long dy = -1; dy <= 1; dy++)
                        for (long dz = -1; dz <= 1; dz++)
                        {
                            List<int> l;
                            if (!grid.TryGetValue(CellKey(cx + dx, cy + dy, cz + dz), out l)) continue;
                            foreach (int j in l)
                            {
                                Vec3 d = pts[j] - v;
                                if (d.Dot(d) <= t2)
                                {
                                    int a = find(i), b = find(j);
                                    if (a != b) parent[a] = b;
                                }
                            }
                        }
                long k = CellKey(cx, cy, cz);
                List<int> cell;
                if (!grid.TryGetValue(k, out cell)) grid[k] = cell = new List<int>();
                bool dup = false;
                foreach (int j in cell) if (pts[j].X == v.X && pts[j].Y == v.Y && pts[j].Z == v.Z) { dup = true; break; }
                if (!dup) cell.Add(i);
            }
            int[] map = new int[n];
            Dictionary<int, int> index = new Dictionary<int, int>();
            for (int i = 0; i < n; i++)
            {
                int r = find(i);
                int idx;
                if (!index.TryGetValue(r, out idx))
                {
                    idx = output.Count;
                    output.Add(pts[r]);
                    index[r] = idx;
                }
                map[i] = idx;
            }
            return map;
        }

        static void RemoveFins(Mesh m)
        {
            Dictionary<string, int> seen = new Dictionary<string, int>();
            bool[] drop = new bool[m.Triangles.Count];
            int dropped = 0;
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                int a = t[0], b = t[1], c = t[2];
                int lo = Math.Min(a, Math.Min(b, c)), hi = Math.Max(a, Math.Max(b, c)), mid = a + b + c - lo - hi;
                bool even = (a == lo && b == mid) || (b == lo && c == mid) || (c == lo && a == mid);
                string key = lo + "," + mid + "," + hi;
                int other;
                if (seen.TryGetValue(key + (even ? ",o" : ",e"), out other) && !drop[other])
                {
                    drop[other] = true;
                    drop[i] = true;
                    dropped += 2;
                    seen.Remove(key + (even ? ",o" : ",e"));
                    continue;
                }
                seen[key + (even ? ",e" : ",o")] = i;
            }
            if (dropped == 0) return;
            List<int[]> tris = new List<int[]>(m.Triangles.Count - dropped);
            List<int> cols = new List<int>(m.Triangles.Count - dropped);
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                if (drop[i]) continue;
                tris.Add(m.Triangles[i]);
                cols.Add(m.Colors[i]);
            }
            m.Triangles = tris;
            m.Colors = cols;
        }

        static double TwiceArea(List<Vec3> verts, List<int> f)
        {
            Vec3 n = new Vec3(0, 0, 0);
            Vec3 o = verts[f[0]];
            for (int i = 1; i + 1 < f.Count; i++) n = n + (verts[f[i]] - o).Cross(verts[f[i + 1]] - o);
            return n.Length;
        }

        static void RemoveSpikes(List<Vec3> verts, List<int> f)
        {
            bool changed = true;
            while (changed && f.Count >= 3)
            {
                changed = false;
                for (int i = 0; i < f.Count; i++)
                {
                    int a = f[(i + f.Count - 1) % f.Count], b = f[i], c = f[(i + 1) % f.Count];
                    if (a == c) { f.RemoveAt(i); if (i < f.Count) f.RemoveAt(i % f.Count); else f.RemoveAt(0); changed = true; break; }
                    if (a == b) { f.RemoveAt(i); changed = true; break; }
                }
            }
        }

        static void FixTJunctions(List<Vec3> verts, List<List<int>> faces)
        {
            if (verts.Count == 0) return;
            Vec3 lo = verts[0], hi = verts[0];
            foreach (Vec3 v in verts) { lo = Vec3.Min(lo, v); hi = Vec3.Max(hi, v); }
            double total = 0;
            int edges = 0;
            foreach (List<int> f in faces)
                for (int i = 0; i < f.Count; i++) { total += (verts[f[(i + 1) % f.Count]] - verts[f[i]]).Length; edges++; }
            double cell = Math.Max(edges > 0 ? total / edges : 1, 1e-3);
            Vec3 size = hi - lo;
            double maxDim = Math.Max(size.X, Math.Max(size.Y, size.Z));
            if (maxDim / cell > 400) cell = maxDim / 400;
            Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>(LongKeys.Mixed);
            for (int i = 0; i < verts.Count; i++)
            {
                Vec3 v = verts[i];
                long k = CellKey((long)Math.Floor((v.X - lo.X) / cell), (long)Math.Floor((v.Y - lo.Y) / cell), (long)Math.Floor((v.Z - lo.Z) / cell));
                List<int> l;
                if (!grid.TryGetValue(k, out l)) grid[k] = l = new List<int>();
                l.Add(i);
            }
            double tol = WeldTol;
            Dictionary<long, List<int>> splitCache = new Dictionary<long, List<int>>(LongKeys.Mixed);
            for (int fi = 0; fi < faces.Count; fi++)
            {
                List<int> f = faces[fi];
                List<int> outF = null;
                for (int i = 0; i < f.Count; i++)
                {
                    int a = f[i], b = f[(i + 1) % f.Count];
                    long ek = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    List<int> mids;
                    if (!splitCache.TryGetValue(ek, out mids))
                    {
                        mids = EdgePoints(verts, grid, lo, cell, Math.Min(a, b), Math.Max(a, b), tol);
                        splitCache[ek] = mids;
                    }
                    if (mids != null && outF == null)
                    {
                        outF = new List<int>();
                        for (int j = 0; j < i; j++) outF.Add(f[j]);
                    }
                    if (outF != null)
                    {
                        outF.Add(a);
                        if (mids != null)
                        {
                            if (a < b) outF.AddRange(mids);
                            else for (int j = mids.Count - 1; j >= 0; j--) outF.Add(mids[j]);
                        }
                    }
                }
                if (outF != null) faces[fi] = outF;
            }
        }

        static long CellKey(long x, long y, long z) { return (x * 73856093L) ^ (y * 19349663L) ^ (z * 83492791L); }

        static List<int> EdgePoints(List<Vec3> verts, Dictionary<long, List<int>> grid, Vec3 lo, double cell, int a, int b, double tol)
        {
            Vec3 pa = verts[a], pb = verts[b];
            Vec3 d = pb - pa;
            double len2 = d.Dot(d);
            if (len2 < tol * tol) return null;
            Vec3 mn = Vec3.Min(pa, pb), mx = Vec3.Max(pa, pb);
            long x0 = (long)Math.Floor((mn.X - tol - lo.X) / cell), x1 = (long)Math.Floor((mx.X + tol - lo.X) / cell);
            long y0 = (long)Math.Floor((mn.Y - tol - lo.Y) / cell), y1 = (long)Math.Floor((mx.Y + tol - lo.Y) / cell);
            long z0 = (long)Math.Floor((mn.Z - tol - lo.Z) / cell), z1 = (long)Math.Floor((mx.Z + tol - lo.Z) / cell);
            List<KeyValuePair<double, int>> found = null;
            long steps = (x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1);
            if (steps > 4096)
            {
                found = WalkEdge(verts, grid, lo, cell, pa, pb, a, b, tol);
            }
            else
            {
                for (long x = x0; x <= x1; x++)
                    for (long y = y0; y <= y1; y++)
                        for (long z = z0; z <= z1; z++)
                        {
                            List<int> l;
                            if (!grid.TryGetValue(CellKey(x, y, z), out l)) continue;
                            foreach (int i in l)
                            {
                                if (i == a || i == b) continue;
                                double t;
                                if (OnSegment(verts[i], pa, d, len2, tol, out t))
                                {
                                    if (found == null) found = new List<KeyValuePair<double, int>>();
                                    found.Add(new KeyValuePair<double, int>(t, i));
                                }
                            }
                        }
            }
            if (found == null) return null;
            found.Sort(delegate(KeyValuePair<double, int> p, KeyValuePair<double, int> q) { return p.Key.CompareTo(q.Key); });
            List<int> r = new List<int>();
            foreach (KeyValuePair<double, int> kv in found) if (r.Count == 0 || r[r.Count - 1] != kv.Value) r.Add(kv.Value);
            return r;
        }

        static List<KeyValuePair<double, int>> WalkEdge(List<Vec3> verts, Dictionary<long, List<int>> grid, Vec3 lo, double cell, Vec3 pa, Vec3 pb, int a, int b, double tol)
        {
            Vec3 d = pb - pa;
            double len = d.Length, len2 = len * len;
            int n = (int)Math.Ceiling(len / (cell * 0.5)) + 1;
            HashSet<long> seen = new HashSet<long>(LongKeys.Mixed);
            List<KeyValuePair<double, int>> found = null;
            HashSet<int> added = new HashSet<int>();
            for (int s = 0; s <= n; s++)
            {
                Vec3 p = Vec3.Lerp(pa, pb, (double)s / n);
                long cx = (long)Math.Floor((p.X - lo.X) / cell), cy = (long)Math.Floor((p.Y - lo.Y) / cell), cz = (long)Math.Floor((p.Z - lo.Z) / cell);
                for (long dx = -1; dx <= 1; dx++)
                    for (long dy = -1; dy <= 1; dy++)
                        for (long dz = -1; dz <= 1; dz++)
                        {
                            long k = CellKey(cx + dx, cy + dy, cz + dz);
                            if (!seen.Add(k)) continue;
                            List<int> l;
                            if (!grid.TryGetValue(k, out l)) continue;
                            foreach (int i in l)
                            {
                                if (i == a || i == b || added.Contains(i)) continue;
                                double t;
                                if (OnSegment(verts[i], pa, d, len2, tol, out t))
                                {
                                    if (found == null) found = new List<KeyValuePair<double, int>>();
                                    found.Add(new KeyValuePair<double, int>(t, i));
                                    added.Add(i);
                                }
                            }
                        }
            }
            return found;
        }

        static bool OnSegment(Vec3 p, Vec3 a, Vec3 d, double len2, double tol, out double t)
        {
            t = (p - a).Dot(d) / len2;
            if (t <= 0 || t >= 1) return false;
            Vec3 q = a + d * t;
            Vec3 e = p - q;
            if (e.Dot(e) > tol * tol) return false;
            double len = Math.Sqrt(len2);
            return t * len > 1e-9 && (1 - t) * len > 1e-9;
        }

        static void Triangulate(Mesh m, List<int> f, int color)
        {
            if (f.Count == 3)
            {
                AddTri(m, f[0], f[1], f[2], color);
                return;
            }
            bool collinear = false;
            for (int i = 0; i < f.Count && !collinear; i++)
            {
                Vec3 a = m.Vertices[f[(i + f.Count - 1) % f.Count]], b = m.Vertices[f[i]], c = m.Vertices[f[(i + 1) % f.Count]];
                Vec3 cr = (b - a).Cross(c - b);
                if (cr.Length <= 1e-9 * Math.Max(1, (b - a).Length * (c - b).Length)) collinear = true;
            }
            if (!collinear)
            {
                for (int i = 1; i + 1 < f.Count; i++) AddTri(m, f[0], f[i], f[i + 1], color);
                return;
            }
            Vec3 center = new Vec3(0, 0, 0);
            foreach (int i in f) center = center + m.Vertices[i];
            center = center / f.Count;
            int ci = m.Vertices.Count;
            m.Vertices.Add(center);
            for (int i = 0; i < f.Count; i++) AddTri(m, ci, f[i], f[(i + 1) % f.Count], color);
        }

        static void AddTri(Mesh m, int a, int b, int c, int color)
        {
            if (a == b || b == c || a == c) return;
            m.Triangles.Add(new[] { a, b, c });
            m.Colors.Add(color);
        }

        public Box3 Bounds
        {
            get
            {
                if (Vertices.Count == 0) return new Box3(new Vec3(0, 0, 0), new Vec3(0, 0, 0));
                Vec3 lo = Vertices[Triangles.Count > 0 ? Triangles[0][0] : 0], hi = lo;
                foreach (int[] t in Triangles)
                    foreach (int i in t) { lo = Vec3.Min(lo, Vertices[i]); hi = Vec3.Max(hi, Vertices[i]); }
                return new Box3(lo, hi);
            }
        }

        public double Volume
        {
            get
            {
                double v = 0;
                foreach (int[] t in Triangles) v += Vertices[t[0]].Dot(Vertices[t[1]].Cross(Vertices[t[2]]));
                return v / 6;
            }
        }

        public double Area
        {
            get
            {
                double a = 0;
                foreach (int[] t in Triangles) a += (Vertices[t[1]] - Vertices[t[0]]).Cross(Vertices[t[2]] - Vertices[t[0]]).Length / 2;
                return a;
            }
        }

        public Vec3 Normal(int tri)
        {
            int[] t = Triangles[tri];
            return (Vertices[t[1]] - Vertices[t[0]]).Cross(Vertices[t[2]] - Vertices[t[0]]).Normalized;
        }

        public double Touching(out Vec3 where)
        {
            Dictionary<long, double> seen = new Dictionary<long, double>(LongKeys.Mixed);
            double all = 0, most = 0;
            where = new Vec3(0, 0, 0);
            foreach (int[] t in Triangles)
                for (int i = 0; i < 3; i++)
                {
                    Vec3 a = Vertices[t[i]], b = Vertices[t[(i + 1) % 3]], c = Vertices[t[(i + 2) % 3]];
                    double d = (b - a).Length, high = d > 0 ? (b - a).Cross(c - a).Length / d : 0, other;
                    long key = ((long)t[i] << 32) | (uint)t[(i + 1) % 3];
                    if (!seen.TryGetValue(key, out other)) { seen[key] = high; continue; }
                    if (Math.Min(high, other) < 0.05) continue;
                    all += d / 2;
                    if (d > most) { most = d; where = (a + b) / 2; }
                }
            return all;
        }

        public bool IsWatertight(out int openEdges, out int badEdges)
        {
            Dictionary<long, int> count = new Dictionary<long, int>(LongKeys.Mixed);
            foreach (int[] t in Triangles)
                for (int i = 0; i < 3; i++)
                {
                    long k = ((long)t[i] << 32) | (uint)t[(i + 1) % 3];
                    int c;
                    count.TryGetValue(k, out c);
                    count[k] = c + 1;
                }
            openEdges = 0;
            badEdges = 0;
            foreach (KeyValuePair<long, int> kv in count)
            {
                int a = (int)(kv.Key >> 32), b = (int)(kv.Key & 0xffffffffL);
                long rev = ((long)b << 32) | (uint)a;
                int r;
                count.TryGetValue(rev, out r);
                if (kv.Value > 1 || r > 1) badEdges++;
                else if (r == 0) openEdges++;
            }
            return openEdges == 0 && badEdges == 0;
        }

        public bool IsWatertight()
        {
            int o, b;
            return IsWatertight(out o, out b);
        }

        public int Parts
        {
            get
            {
                int[] parent = new int[Vertices.Count];
                for (int i = 0; i < parent.Length; i++) parent[i] = i;
                Func<int, int> find = null;
                find = delegate(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
                foreach (int[] t in Triangles)
                {
                    int a = find(t[0]), b = find(t[1]), c = find(t[2]);
                    parent[b] = a;
                    parent[find(c)] = a;
                }
                HashSet<int> roots = new HashSet<int>();
                foreach (int[] t in Triangles) roots.Add(find(t[0]));
                return roots.Count;
            }
        }

        public void Save(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".3mf") SavePlain(path, new List<Mesh> { this }, new List<string> { Path.GetFileNameWithoutExtension(path) });
            else if (ext == ".stl") SaveStl(path);
            else if (ext == ".step" || ext == ".stp") StepFile.Save(this, path, Path.GetFileNameWithoutExtension(path));
            else throw new ArgumentException("save 3D models as .stl, .3mf or .step, not " + (ext.Length > 0 ? ext : "a file without an extension"));
        }

        public void SaveStl(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                byte[] header = new byte[80];
                byte[] text = Encoding.ASCII.GetBytes("Mingent STL, units mm" + (Side > 0 ? ", lies on side " + Side : ""));
                Array.Copy(text, header, text.Length);
                w.Write(header);
                w.Write((uint)Triangles.Count);
                for (int i = 0; i < Triangles.Count; i++)
                {
                    int[] t = Triangles[i];
                    Vec3 n = Normal(i);
                    w.Write((float)n.X); w.Write((float)n.Y); w.Write((float)n.Z);
                    for (int k = 0; k < 3; k++)
                    {
                        Vec3 v = Vertices[t[k]];
                        w.Write((float)v.X); w.Write((float)v.Y); w.Write((float)v.Z);
                    }
                    w.Write((ushort)0);
                }
            }
        }

        public sealed class Ink
        {
            public string Name;
            public Dictionary<string, string> Own;
            public readonly List<KeyValuePair<int, Mesh>> Volumes = new List<KeyValuePair<int, Mesh>>();
        }

        const string Types = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/><Default Extension=\"txt\" ContentType=\"text/plain\"/></Types>";
        const string Rels = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Target=\"/3D/3dmodel.model\" Id=\"rel0\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/></Relationships>";
        const string Head = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<model unit=\"millimeter\" xml:lang=\"en-US\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\"";
        Mesh Slim()
        {
            int n = Triangles.Count;
            Dictionary<long, int[]> edges = new Dictionary<long, int[]>(LongKeys.Mixed);
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    int a = Triangles[i][k], b = Triangles[i][(k + 1) % 3];
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int[] e;
                    if (!edges.TryGetValue(key, out e)) edges[key] = new[] { 1, i, -1 };
                    else { e[0]++; e[2] = i; }
                }
            int[] up = new int[n];
            for (int i = 0; i < n; i++) up[i] = i;
            Func<int, int> root = delegate(int x) { while (up[x] != x) { up[x] = up[up[x]]; x = up[x]; } return x; };
            foreach (int[] e in edges.Values) if (e[0] == 2) up[root(e[1])] = root(e[2]);
            Dictionary<int, double[]> size = new Dictionary<int, double[]>();
            for (int i = 0; i < n; i++)
            {
                int[] t = Triangles[i];
                double[] s;
                int r = root(i);
                if (!size.TryGetValue(r, out s)) size[r] = s = new double[2];
                Vec3 o = Vertices[Triangles[r][0]], a = Vertices[t[0]] - o, b = Vertices[t[1]] - o, c = Vertices[t[2]] - o;
                s[0] += (b - a).Cross(c - a).Length / 2;
                s[1] += a.Dot(b.Cross(c)) / 6;
            }
            if (size.Count < 2) return this;
            Mesh m = new Mesh();
            Dictionary<int, int> at = new Dictionary<int, int>();
            for (int i = 0; i < n; i++)
            {
                double[] s = size[root(i)];
                int[] t = Triangles[i], q = new int[3];
                if (Math.Abs(s[1]) < s[0] * 2e-4)
                {
                    for (int k = 0; k < 3; k++) edges[t[k] < t[(k + 1) % 3] ? ((long)t[k] << 32) | (uint)t[(k + 1) % 3] : ((long)t[(k + 1) % 3] << 32) | (uint)t[k]][0]--;
                    continue;
                }
                for (int k = 0; k < 3; k++) if (!at.TryGetValue(t[k], out q[k])) { q[k] = at[t[k]] = m.Vertices.Count; m.Vertices.Add(Vertices[t[k]]); }
                m.Triangles.Add(q);
                m.Colors.Add(i < Colors.Count ? Colors[i] : 0);
            }
            if (m.Triangles.Count == n || m.Triangles.Count == 0) return this;
            foreach (int[] e in edges.Values) if (e[0] % 2 != 0) return this;
            return m;
        }

        public Mesh Whole()
        {
            int n = Triangles.Count;
            if (n == 0 || n > 200000 || Pieces > 1 || !new MeshIndex(this).Touching) return this;
            int[] up = new int[Vertices.Count];
            for (int i = 0; i < up.Length; i++) up[i] = i;
            Func<int, int> root = delegate(int x) { while (up[x] != x) { up[x] = up[up[x]]; x = up[x]; } return x; };
            foreach (int[] t in Triangles) { up[root(t[0])] = root(t[1]); up[root(t[1])] = root(t[2]); }
            Dictionary<int, Mesh> shells = new Dictionary<int, Mesh>();
            Dictionary<int, int> at = new Dictionary<int, int>();
            for (int i = 0; i < n; i++)
            {
                int[] t = Triangles[i], q = new int[3];
                int r = root(t[0]);
                Mesh m;
                if (!shells.TryGetValue(r, out m)) shells[r] = m = new Mesh();
                for (int k = 0; k < 3; k++) if (!at.TryGetValue(t[k], out q[k])) { q[k] = at[t[k]] = m.Vertices.Count; m.Vertices.Add(Vertices[t[k]]); }
                m.Triangles.Add(q);
                m.Colors.Add(i < Colors.Count ? Colors[i] : 0);
            }
            List<Mesh> solid = new List<Mesh>(), hollow = new List<Mesh>();
            foreach (Mesh m in shells.Values) if (m.Volume > 0) solid.Add(m); else if (m.Volume < 0) hollow.Add(m);
            if (solid.Count < 2 || solid.Count > 400) return this;
            foreach (Mesh h in hollow)
            {
                Box3 b = h.Bounds;
                Mesh home = null;
                foreach (Mesh m in solid)
                {
                    Box3 o = m.Bounds;
                    if (o.Min.X > b.Min.X || o.Min.Y > b.Min.Y || o.Min.Z > b.Min.Z || o.Max.X < b.Max.X || o.Max.Y < b.Max.Y || o.Max.Z < b.Max.Z) continue;
                    if (home == null || m.Volume < home.Volume) home = m;
                }
                if (home == null) return this;
                int from = home.Vertices.Count;
                home.Vertices.AddRange(h.Vertices);
                foreach (int[] t in h.Triangles) home.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from });
                home.Colors.AddRange(h.Colors);
            }
            Mesh one = Solid.UnionAll(solid.ConvertAll(delegate(Mesh m) { return Solid.FromMesh(m); })).ToMesh().Slim();
            double was = Math.Abs(Volume), now = Math.Abs(one.Volume);
            if (one.Triangles.Count == 0 || now > was * 1.005 || now < was * 0.5) return this;
            one.Side = Side;
            one.Told = Told;
            one.Pieces = Pieces;
            return one;
        }

        const string Looks = "Mingent/colours.txt", Lies = "Mingent/side.txt";

        public static void NoteSide(string path, int side)
        {
            if (side < 1 || side > 5 || !File.Exists(path)) return;
            using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Update)) WriteEntry(zip, Lies, side.ToString(CultureInfo.InvariantCulture));
        }

        static string Xml(string s) { return System.Security.SecurityElement.Escape(s ?? ""); }

        public static void SavePlain(string path, List<Mesh> meshes, List<string> names)
        {
            if (File.Exists(path)) File.Delete(path);
            using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                WriteEntry(zip, "[Content_Types].xml", Types);
                WriteEntry(zip, "_rels/.rels", Rels);
                using (StreamWriter w = new StreamWriter(zip.CreateEntry("3D/3dmodel.model", CompressionLevel.Optimal).Open(), new UTF8Encoding(false)))
                {
                    w.Write(Head + ">\n<resources>\n");
                    for (int i = 0; i < meshes.Count; i++) { w.Write("<object id=\"" + (i + 1) + "\" type=\"model\" name=\"" + Xml(names[i]) + "\">\n"); meshes[i].Write3mf(w, null, 0); w.Write("</object>\n"); }
                    w.Write("</resources>\n<build>\n");
                    for (int i = 0; i < meshes.Count; i++) w.Write("<item objectid=\"" + (i + 1) + "\"/>\n");
                    w.Write("</build>\n</model>\n");
                }
                SaveLooks(zip, meshes);
            }
        }

        internal static void SaveLooks(ZipArchive zip, List<Mesh> meshes)
        {
            if (!meshes.Exists(delegate(Mesh m) { return m.Colors.Exists(delegate(int c) { return c != 0; }); })) return;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < meshes.Count; i++)
            {
                sb.Append(i + 1).Append(':');
                List<int> c = meshes[i].Colors;
                for (int t = 0; t < meshes[i].Triangles.Count; )
                {
                    int now = t < c.Count ? c[t] : 0, n = t;
                    while (n < meshes[i].Triangles.Count && (n < c.Count ? c[n] : 0) == now) n++;
                    sb.Append(' ').Append(n - t).Append('x').Append((now & 0xFFFFFF).ToString("X6")).Append(now == 0 ? "-" : "");
                    t = n;
                }
                sb.Append('\n');
            }
            WriteEntry(zip, Looks, sb.ToString());
        }

        public static void SaveInks(string path, List<Ink> parts)
        {
            if (File.Exists(path)) File.Delete(path);
            List<int> paints = new List<int>();
            foreach (Ink p in parts)
                foreach (KeyValuePair<int, Mesh> v in p.Volumes)
                {
                    if (!paints.Contains(v.Key)) paints.Add(v.Key);
                    if (Painted(v.Value)) for (int t = 0; t < v.Value.Triangles.Count; t++) { int c = v.Value.PaintOf(t, v.Key); if (!paints.Contains(c) && paints.Count < 60) paints.Add(c); }
                }
            using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                WriteEntry(zip, "[Content_Types].xml", Types);
                WriteEntry(zip, "_rels/.rels", Rels);
                using (StreamWriter w = new StreamWriter(zip.CreateEntry("3D/3dmodel.model", CompressionLevel.Optimal).Open(), new UTF8Encoding(false)))
                {
                    w.Write(Head + " xmlns:m=\"http://schemas.microsoft.com/3dmanufacturing/material/2015/02\">\n<resources>\n<m:colorgroup id=\"1\">\n");
                    foreach (int c in paints) w.Write("<m:color color=\"#" + c.ToString("X6") + "\"/>\n");
                    w.Write("</m:colorgroup>\n");
                    int id = 2;
                    List<int> build = new List<int>();
                    foreach (Ink p in parts)
                    {
                        List<int> own = new List<int>();
                        foreach (KeyValuePair<int, Mesh> v in p.Volumes)
                        {
                            int main = paints.IndexOf(v.Key);
                            w.Write("<object id=\"" + id + "\" type=\"model\" name=\"" + Xml(p.Volumes.Count == 1 ? p.Name : p.Name + ", " + ColourNames.Of(v.Key)) + "\" pid=\"1\" pindex=\"" + main + "\">\n");
                            v.Value.Inked(w, paints, v.Key);
                            w.Write("</object>\n");
                            own.Add(id++);
                        }
                        if (own.Count == 0) continue;
                        if (own.Count == 1) { build.Add(own[0]); continue; }
                        w.Write("<object id=\"" + id + "\" type=\"model\" name=\"" + Xml(p.Name) + "\">\n<components>\n");
                        foreach (int o in own) w.Write("<component objectid=\"" + o + "\"/>\n");
                        w.Write("</components>\n</object>\n");
                        build.Add(id++);
                    }
                    w.Write("</resources>\n<build>\n");
                    foreach (int b in build) w.Write("<item objectid=\"" + b + "\"/>\n");
                    w.Write("</build>\n</model>\n");
                }
            }
        }

        static bool Painted(Mesh m)
        {
            int first = 0;
            foreach (int c in m.Colors) { if (c == 0) continue; if (first == 0) first = c; else if (c != first) return true; }
            return false;
        }

        internal void Bare(StreamWriter w, Vec3 from)
        {
            w.Write("   <mesh>\n    <vertices>\n");
            foreach (Vec3 v in Vertices) { w.Write("<vertex x=\""); w.Write(F(v.X - from.X)); w.Write("\" y=\""); w.Write(F(v.Y - from.Y)); w.Write("\" z=\""); w.Write(F(v.Z - from.Z)); w.Write("\"/>\n"); }
            w.Write("    </vertices>\n    <triangles>\n");
            foreach (int[] t in Triangles) { w.Write("<triangle v1=\""); w.Write(t[0]); w.Write("\" v2=\""); w.Write(t[1]); w.Write("\" v3=\""); w.Write(t[2]); w.Write("\"/>\n"); }
            w.Write("    </triangles>\n   </mesh>\n");
        }

        void Inked(StreamWriter w, List<int> paints, int main)
        {
            bool own = Painted(this);
            int at = paints.IndexOf(main);
            w.Write("<mesh>\n<vertices>\n");
            foreach (Vec3 v in Vertices) { w.Write("<vertex x=\""); w.Write(F(v.X)); w.Write("\" y=\""); w.Write(F(v.Y)); w.Write("\" z=\""); w.Write(F(v.Z)); w.Write("\"/>\n"); }
            w.Write("</vertices>\n<triangles>\n");
            for (int i = 0; i < Triangles.Count; i++)
            {
                int[] t = Triangles[i];
                int c = own ? Math.Max(0, paints.IndexOf(PaintOf(i, main))) : at;
                w.Write("<triangle v1=\""); w.Write(t[0]); w.Write("\" v2=\""); w.Write(t[1]); w.Write("\" v3=\""); w.Write(t[2]); w.Write("\" pid=\"1\" p1=\""); w.Write(c); w.Write("\"/>\n");
            }
            w.Write("</triangles>\n</mesh>\n");
        }

        static void Colour(Mesh m, string looks)
        {
            Dictionary<string, List<int>> by = new Dictionary<string, List<int>>();
            foreach (string line in looks.Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                List<int> l = new List<int>();
                foreach (string run in line.Substring(colon + 1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int x = run.IndexOf('x'), n, c;
                    if (x <= 0 || run.Length < x + 7 || !int.TryParse(run.Substring(0, x), out n) || n < 0 || l.Count + n > m.Triangles.Count || !int.TryParse(run.Substring(x + 1, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out c)) return;
                    c = run.EndsWith("-", StringComparison.Ordinal) ? 0 : c | unchecked((int)0xFF000000);
                    for (int i = 0; i < n; i++) l.Add(c);
                }
                by[line.Substring(0, colon).Trim()] = l;
            }
            List<int> all = new List<int>();
            for (int i = 1; by.ContainsKey(i.ToString(CultureInfo.InvariantCulture)); i++) all.AddRange(by[i.ToString(CultureInfo.InvariantCulture)]);
            if (all.Count != m.Triangles.Count) return;
            m.Colors.Clear();
            m.Colors.AddRange(all);
        }

        public static void Save3mf(string path, List<Mesh> meshes, List<string> names, List<int> colors)
        {
            if (File.Exists(path)) File.Delete(path);
            using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                WriteEntry(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/></Types>");
                WriteEntry(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Target=\"/3D/3dmodel.model\" Id=\"rel0\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/></Relationships>");
                ZipArchiveEntry e = zip.CreateEntry("3D/3dmodel.model", CompressionLevel.Optimal);
                using (Stream s = e.Open())
                using (StreamWriter w = new StreamWriter(s, new UTF8Encoding(false)))
                {
                    w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<model unit=\"millimeter\" xml:lang=\"en-US\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\">\n<resources>\n<basematerials id=\"1\">\n");
                    List<KeyValuePair<string, int>> paints = new List<KeyValuePair<string, int>>();
                    Dictionary<int, int>[] own = new Dictionary<int, int>[meshes.Count];
                    for (int i = 0; i < meshes.Count; i++)
                    {
                        int main = meshes[i].Shade(colors[i]);
                        own[i] = new Dictionary<int, int>();
                        own[i][main] = paints.Count;
                        paints.Add(new KeyValuePair<string, int>(names[i], main));
                        for (int t = 0; t < meshes[i].Triangles.Count; t++)
                        {
                            int c = meshes[i].PaintOf(t, main);
                            if (own[i].ContainsKey(c) || own[i].Count > 40) continue;
                            own[i][c] = paints.Count;
                            paints.Add(new KeyValuePair<string, int>(names[i] + ", colour " + (own[i].Count), c));
                        }
                    }
                    foreach (KeyValuePair<string, int> p in paints) w.Write("<base name=\"" + System.Security.SecurityElement.Escape(p.Key) + "\" displaycolor=\"#" + p.Value.ToString("X6") + "\"/>\n");
                    w.Write("</basematerials>\n");
                    for (int i = 0; i < meshes.Count; i++) { int main = meshes[i].Shade(colors[i]); w.Write("<object id=\"" + (i + 2) + "\" type=\"model\" name=\"" + System.Security.SecurityElement.Escape(names[i]) + "\" pid=\"1\" pindex=\"" + own[i][main] + "\">\n"); meshes[i].Write3mf(w, own[i], main); w.Write("</object>\n"); }
                    w.Write("</resources>\n<build>\n");
                    for (int i = 0; i < meshes.Count; i++) w.Write("<item objectid=\"" + (i + 2) + "\"/>\n");
                    w.Write("</build>\n</model>\n");
                }
            }
        }

        int PaintOf(int triangle, int otherwise)
        {
            int c = triangle < Colors.Count ? Colors[triangle] : 0;
            return c == 0 ? otherwise : c & 0xFFFFFF;
        }

        int Shade(int otherwise)
        {
            otherwise &= 0xFFFFFF;
            Dictionary<int, double> area = new Dictionary<int, double>();
            int best = otherwise;
            double most = 0;
            for (int i = 0; i < Triangles.Count; i++)
            {
                int c = PaintOf(i, otherwise);
                int[] t = Triangles[i];
                double a, k = (Vertices[t[1]] - Vertices[t[0]]).Cross(Vertices[t[2]] - Vertices[t[0]]).Length;
                area.TryGetValue(c, out a);
                area[c] = a + k;
                if (a + k > most) { most = a + k; best = c; }
            }
            return best;
        }

        void Write3mf(StreamWriter w, Dictionary<int, int> paints, int main)
        {
            w.Write("<mesh>\n<vertices>\n");
            foreach (Vec3 v in Vertices)
            {
                w.Write("<vertex x=\""); w.Write(F(v.X)); w.Write("\" y=\""); w.Write(F(v.Y)); w.Write("\" z=\""); w.Write(F(v.Z)); w.Write("\"/>\n");
            }
            w.Write("</vertices>\n<triangles>\n");
            for (int i = 0; i < Triangles.Count; i++)
            {
                int[] t = Triangles[i];
                int c = paints == null ? main : PaintOf(i, main), at;
                w.Write("<triangle v1=\""); w.Write(t[0]); w.Write("\" v2=\""); w.Write(t[1]); w.Write("\" v3=\""); w.Write(t[2]);
                if (c != main && paints.TryGetValue(c, out at)) { w.Write("\" pid=\"1\" p1=\""); w.Write(at); }
                w.Write("\"/>\n");
            }
            w.Write("</triangles>\n</mesh>\n");
        }

        static string F(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }

        static void WriteEntry(ZipArchive zip, string name, string text)
        {
            ZipArchiveEntry e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (Stream s = e.Open())
            {
                byte[] b = new UTF8Encoding(false).GetBytes(text);
                s.Write(b, 0, b.Length);
            }
        }

        public static Mesh Load(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".3mf") return Load3mf(path);
            if (ext == ".stl") return LoadStl(path);
            if (ext == ".step" || ext == ".stp") return StepFile.Load(path);
            throw new ArgumentException("Mingent opens 3D models from .stl, .3mf and .step files, not " + ext);
        }

        public static Mesh LoadStl(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            Mesh m = new Mesh();
            Welder w = new Welder(m.Vertices, 1e-6);
            bool binary = data.Length >= 84 && 84 + 50L * BitConverter.ToUInt32(data, 80) == data.Length;
            if (binary)
            {
                string head = Encoding.ASCII.GetString(data, 0, 80);
                int lies = head.StartsWith("Mingent STL", StringComparison.Ordinal) ? head.IndexOf("lies on side ", StringComparison.Ordinal) : -1;
                if (lies > 0 && head[lies + 13] >= '1' && head[lies + 13] <= '5') m.Side = head[lies + 13] - '0';
                uint n = BitConverter.ToUInt32(data, 80);
                for (int i = 0; i < n; i++)
                {
                    int o = 84 + i * 50 + 12;
                    int[] t = new int[3];
                    for (int k = 0; k < 3; k++)
                        t[k] = w.Add(new Vec3(BitConverter.ToSingle(data, o + k * 12), BitConverter.ToSingle(data, o + k * 12 + 4), BitConverter.ToSingle(data, o + k * 12 + 8)));
                    if (t[0] != t[1] && t[1] != t[2] && t[0] != t[2]) { m.Triangles.Add(t); m.Colors.Add(0); }
                }
                return m;
            }
            string text = Encoding.ASCII.GetString(data);
            List<int> cur = new List<int>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("vertex", StringComparison.OrdinalIgnoreCase))
                {
                    string[] p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length >= 4)
                        cur.Add(w.Add(new Vec3(double.Parse(p[1], CultureInfo.InvariantCulture), double.Parse(p[2], CultureInfo.InvariantCulture), double.Parse(p[3], CultureInfo.InvariantCulture))));
                }
                else if (line.StartsWith("endloop", StringComparison.OrdinalIgnoreCase))
                {
                    for (int i = 1; i + 1 < cur.Count; i++)
                        if (cur[0] != cur[i] && cur[i] != cur[i + 1] && cur[0] != cur[i + 1]) { m.Triangles.Add(new[] { cur[0], cur[i], cur[i + 1] }); m.Colors.Add(0); }
                    cur.Clear();
                }
            }
            if (m.Triangles.Count == 0) throw new InvalidDataException(Path.GetFileName(path) + " has no triangles in it");
            return m;
        }

        public static Mesh Load3mf(string path)
        {
            Mesh m = new Mesh();
            using (ZipArchive zip = ZipFile.OpenRead(path))
            {
                Dictionary<string, XmlDocument> models = new Dictionary<string, XmlDocument>(StringComparer.OrdinalIgnoreCase);
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    if (!e.FullName.EndsWith(".model", StringComparison.OrdinalIgnoreCase)) continue;
                    XmlDocument doc = new XmlDocument();
                    doc.XmlResolver = null;
                    using (Stream s = e.Open()) doc.Load(s);
                    models["/" + e.FullName.TrimStart('/')] = doc;
                }
                string main = null;
                foreach (string k in models.Keys) if (k.Equals("/3D/3dmodel.model", StringComparison.OrdinalIgnoreCase)) main = k;
                if (main == null) foreach (string k in models.Keys) { main = k; break; }
                if (main == null) throw new InvalidDataException(Path.GetFileName(path) + " has no 3D model in it");
                XmlDocument root = models[main];
                XmlNamespaceManager ns = new XmlNamespaceManager(root.NameTable);
                ns.AddNamespace("m", "http://schemas.microsoft.com/3dmanufacturing/core/2015/02");
                XmlNodeList items = root.SelectNodes("//m:build/m:item", ns);
                if (items == null || items.Count == 0)
                {
                    foreach (XmlElement o in root.SelectNodes("//m:resources/m:object", ns))
                        AddObject(m, models, main, o.GetAttribute("id"), Mat4.Identity, 0);
                }
                else
                {
                    Dictionary<string, List<int>> plates = Plates(zip);
                    List<int[]> spans = new List<int[]>();
                    foreach (XmlElement it in items)
                    {
                        string file = it.GetAttribute("path", "http://schemas.microsoft.com/3dmanufacturing/production/2015/06"), id = it.GetAttribute("objectid");
                        int from = m.Vertices.Count;
                        AddObject(m, models, string.IsNullOrEmpty(file) ? main : file, id, ParseTransform(it.GetAttribute("transform")), 0);
                        List<int> on;
                        int plate = 0;
                        if (plates.TryGetValue(id, out on) && on.Count > 0) { plate = on[0]; if (on.Count > 1) on.RemoveAt(0); }
                        spans.Add(new[] { from, m.Vertices.Count, plate });
                    }
                    Gather(m, spans);
                }
                ZipArchiveEntry looks = zip.GetEntry(Looks);
                if (looks != null && looks.Length < 40000000) using (StreamReader r = new StreamReader(looks.Open(), Encoding.UTF8)) Colour(m, r.ReadToEnd());
                ZipArchiveEntry lies = zip.GetEntry(Lies);
                if (lies != null && lies.Length == 1) using (Stream s = lies.Open()) { int d = s.ReadByte() - '0'; if (d >= 1 && d <= 5) m.Side = d; }
            }
            if (m.Triangles.Count == 0) throw new InvalidDataException(Path.GetFileName(path) + " has no triangles in it");
            return m;
        }

        static Dictionary<string, List<int>> Plates(ZipArchive zip)
        {
            Dictionary<string, List<int>> r = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            ZipArchiveEntry e = zip.GetEntry("Metadata/model_settings.config");
            if (e == null || e.Length > 40000000) return r;
            XmlDocument doc = new XmlDocument();
            doc.XmlResolver = null;
            try { using (Stream s = e.Open()) doc.Load(s); } catch (XmlException) { return r; }
            int k = 0;
            foreach (XmlNode plate in doc.SelectNodes("/config/plate"))
            {
                k++;
                foreach (XmlNode n in plate.SelectNodes("model_instance/metadata[@key='object_id']/@value"))
                {
                    List<int> l;
                    if (!r.TryGetValue(n.Value, out l)) r[n.Value] = l = new List<int>();
                    l.Add(k);
                }
            }
            return r;
        }

        static void Gather(Mesh m, List<int[]> spans)
        {
            SortedDictionary<int, double[]> size = new SortedDictionary<int, double[]>();
            foreach (int[] s in spans)
                for (int i = s[0]; i < s[1]; i++)
                {
                    double[] b;
                    Vec3 v = m.Vertices[i];
                    if (!size.TryGetValue(s[2], out b)) size[s[2]] = b = new[] { v.X, v.Y, v.X, v.Y };
                    b[0] = Math.Min(b[0], v.X); b[1] = Math.Min(b[1], v.Y); b[2] = Math.Max(b[2], v.X); b[3] = Math.Max(b[3], v.Y);
                }
            if (size.Count < 2) return;
            Dictionary<int, Vec3> move = new Dictionary<int, Vec3>();
            double next = 0, middle = 0;
            foreach (KeyValuePair<int, double[]> k in size)
            {
                double[] b = k.Value;
                bool first = move.Count == 0;
                if (first) { next = b[0]; middle = (b[1] + b[3]) / 2; }
                move[k.Key] = new Vec3(next - b[0], middle - (b[1] + b[3]) / 2, 0);
                next += b[2] - b[0] + Math.Max(6, 0.15 * (b[2] - b[0]));
            }
            foreach (int[] s in spans) for (int i = s[0]; i < s[1]; i++) m.Vertices[i] = m.Vertices[i] + move[s[2]];
        }

        static Mat4 ParseTransform(string s)
        {
            if (string.IsNullOrEmpty(s)) return Mat4.Identity;
            string[] p = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 12) return Mat4.Identity;
            double[] v = new double[12];
            for (int i = 0; i < 12; i++) v[i] = double.Parse(p[i], CultureInfo.InvariantCulture);
            return new Mat4(new[] { v[0], v[3], v[6], v[9], v[1], v[4], v[7], v[10], v[2], v[5], v[8], v[11] });
        }

        static int PaintAt(XmlDocument doc, XmlNamespaceManager ns, Dictionary<string, int[]> sets, string id, int at)
        {
            int[] set;
            if (!sets.TryGetValue(id, out set))
            {
                List<int> l = new List<int>();
                XmlElement group = doc.SelectSingleNode("//m:resources/*[@id='" + id.Replace("'", "") + "' and (local-name()='basematerials' or local-name()='colorgroup')]", ns) as XmlElement;
                if (group != null)
                    foreach (XmlNode n in group.ChildNodes)
                    {
                        XmlElement e = n as XmlElement;
                        if (e == null) continue;
                        string c = e.LocalName == "color" ? e.GetAttribute("color") : e.GetAttribute("displaycolor");
                        int v = 0;
                        if (c.Length >= 7 && int.TryParse(c.Substring(1, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) v |= unchecked((int)0xFF000000);
                        l.Add(v);
                    }
                sets[id] = set = l.ToArray();
            }
            return at >= 0 && at < set.Length ? set[at] : 0;
        }

        static void AddObject(Mesh m, Dictionary<string, XmlDocument> models, string file, string id, Mat4 tf, int depth)
        {
            if (depth > 16) return;
            XmlDocument doc;
            if (!models.TryGetValue("/" + (file ?? "").TrimStart('/'), out doc)) return;
            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("m", "http://schemas.microsoft.com/3dmanufacturing/core/2015/02");
            XmlElement obj = doc.SelectSingleNode("//m:resources/m:object[@id='" + id + "']", ns) as XmlElement;
            if (obj == null) return;
            XmlElement mesh = obj.SelectSingleNode("m:mesh", ns) as XmlElement;
            if (mesh != null)
            {
                int baseIndex = m.Vertices.Count, paint = 0, at;
                m.Named.Add(new KeyValuePair<int, string>(baseIndex, obj.GetAttribute("name")));
                Dictionary<string, int[]> sets = new Dictionary<string, int[]>();
                if (int.TryParse(obj.GetAttribute("pindex"), out at)) paint = PaintAt(doc, ns, sets, obj.GetAttribute("pid"), at);
                foreach (XmlElement v in mesh.SelectNodes("m:vertices/m:vertex", ns))
                    m.Vertices.Add(tf.Apply(new Vec3(double.Parse(v.GetAttribute("x"), CultureInfo.InvariantCulture), double.Parse(v.GetAttribute("y"), CultureInfo.InvariantCulture), double.Parse(v.GetAttribute("z"), CultureInfo.InvariantCulture))));
                bool flip = tf.Determinant < 0;
                foreach (XmlElement t in mesh.SelectNodes("m:triangles/m:triangle", ns))
                {
                    int a = baseIndex + int.Parse(t.GetAttribute("v1")), b = baseIndex + int.Parse(t.GetAttribute("v2")), c = baseIndex + int.Parse(t.GetAttribute("v3"));
                    m.Triangles.Add(flip ? new[] { a, c, b } : new[] { a, b, c });
                    int own = 0;
                    if (int.TryParse(t.GetAttribute("p1"), out at)) own = PaintAt(doc, ns, sets, t.HasAttribute("pid") ? t.GetAttribute("pid") : obj.GetAttribute("pid"), at);
                    m.Colors.Add(own == 0 ? paint : own);
                }
            }
            foreach (XmlElement c in obj.SelectNodes("m:components/m:component", ns))
            {
                string p = c.GetAttribute("path", "http://schemas.microsoft.com/3dmanufacturing/production/2015/06");
                AddObject(m, models, string.IsNullOrEmpty(p) ? file : p, c.GetAttribute("objectid"), tf * ParseTransform(c.GetAttribute("transform")), depth + 1);
            }
        }
    }

    static class Ears
    {
        public static List<int[]> Triangulate(List<Vec3> pts, Vec3 normal)
        {
            int ax = 0;
            double nx = Math.Abs(normal.X), ny = Math.Abs(normal.Y), nz = Math.Abs(normal.Z);
            if (ny >= nx && ny >= nz) ax = 1; else if (nz >= nx && nz >= ny) ax = 2;
            List<double[]> p2 = new List<double[]>();
            foreach (Vec3 v in pts)
            {
                if (ax == 0) p2.Add(new[] { v.Y, v.Z });
                else if (ax == 1) p2.Add(new[] { v.Z, v.X });
                else p2.Add(new[] { v.X, v.Y });
            }
            double sign = ax == 0 ? normal.X : ax == 1 ? normal.Y : normal.Z;
            List<int> idx = new List<int>();
            for (int i = 0; i < pts.Count; i++) idx.Add(i);
            if (sign < 0) idx.Reverse();
            List<int[]> tris = Triangulate2D(p2, idx);
            if (sign < 0) foreach (int[] t in tris) { int x = t[1]; t[1] = t[2]; t[2] = x; }
            return tris;
        }

        static bool Same(double[] a, double[] b) { return a[0] == b[0] && a[1] == b[1]; }

        static double Cross(double[] a, double[] b, double[] c) { return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]); }

        internal static bool WithHoles(List<List<Vec2>> rings, out List<Vec2> pts, out List<int[]> tris)
        {
            pts = new List<Vec2>();
            tris = null;
            List<double[]> p = new List<double[]>();
            List<List<int>> idx = new List<List<int>>();
            double area = 0;
            for (int g = 0; g < rings.Count; g++)
            {
                List<int> l = new List<int>();
                foreach (Vec2 v in rings[g]) { l.Add(p.Count); p.Add(new[] { v.X, v.Y }); pts.Add(v); }
                double sa = Math.Abs(Shape2D.SignedArea(rings[g]));
                if ((Shape2D.SignedArea(rings[g]) > 0) != (g == 0)) l.Reverse();
                area += g == 0 ? sa : -sa;
                idx.Add(l);
            }
            List<int> outer = idx[0];
            List<List<int>> holes = idx.GetRange(1, idx.Count - 1);
            foreach (List<int> h in holes)
            {
                int k = 0;
                for (int i = 1; i < h.Count; i++) if (p[h[i]][0] > p[h[k]][0]) k = i;
                h.AddRange(h.GetRange(0, k));
                h.RemoveRange(0, k);
            }
            holes.Sort(delegate(List<int> x, List<int> y) { return p[y[0]][0].CompareTo(p[x[0]][0]); });
            foreach (List<int> h in holes)
            {
                double[] m = p[h[0]];
                int at = -1;
                double hit = double.MaxValue;
                for (int i = 0; i < outer.Count; i++)
                {
                    double[] a = p[outer[i]], b = p[outer[(i + 1) % outer.Count]];
                    if (!(a[1] <= m[1] && b[1] >= m[1]) || a[1] == b[1]) continue;
                    double x = a[0] + (b[0] - a[0]) * (m[1] - a[1]) / (b[1] - a[1]);
                    if (x < m[0] || x >= hit) continue;
                    hit = x;
                    at = a[0] > b[0] ? i : (i + 1) % outer.Count;
                }
                if (at < 0) return false;
                double[] end = p[outer[at]], cut = { hit, m[1] };
                bool below = end[1] < m[1];
                double bestTan = double.MaxValue, bestD = double.MaxValue;
                int bridge = at;
                for (int i = 0; i < outer.Count; i++)
                {
                    double[] q = p[outer[i]];
                    if (q[0] < m[0]) continue;
                    double c1 = Cross(m, below ? end : cut, q), c2 = Cross(below ? end : cut, below ? cut : end, q), c3 = Cross(below ? cut : end, m, q);
                    if (c1 < 0 || c2 < 0 || c3 < 0) continue;
                    double[] before = p[outer[(i + outer.Count - 1) % outer.Count]], after = p[outer[(i + 1) % outer.Count]];
                    bool convex = Cross(before, q, after) > 0;
                    bool sees = convex ? Cross(before, q, m) >= 0 && Cross(q, after, m) >= 0 : Cross(before, q, m) >= 0 || Cross(q, after, m) >= 0;
                    if (!sees) continue;
                    double dx = q[0] - m[0], tan = dx < 1e-12 ? double.MaxValue : Math.Abs(q[1] - m[1]) / dx;
                    if (tan < bestTan - 1e-12 || (tan < bestTan + 1e-12 && dx < bestD)) { bestTan = tan; bestD = dx; bridge = i; }
                }
                List<int> joined = outer.GetRange(0, bridge + 1);
                joined.AddRange(h);
                joined.Add(h[0]);
                joined.Add(outer[bridge]);
                joined.AddRange(outer.GetRange(bridge + 1, outer.Count - bridge - 1));
                outer = joined;
            }
            tris = Triangulate2D(p, outer);
            double got = 0;
            foreach (int[] t in tris)
            {
                double c = Cross(p[t[0]], p[t[1]], p[t[2]]);
                if (c < 0) return false;
                got += c / 2;
            }
            return Math.Abs(got - area) <= 1e-6 * Math.Max(1, area);
        }

        static int Snip(List<double[]> p, List<int> v)
        {
            double big = 0;
            foreach (int i in v) big = Math.Max(big, Math.Max(Math.Abs(p[i][0] - p[v[0]][0]), Math.Abs(p[i][1] - p[v[0]][1])));
            double eps = 1e-12 * big * big;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < v.Count; i++)
                {
                    int a = v[(i + v.Count - 1) % v.Count], b = v[i], c = v[(i + 1) % v.Count];
                    if (Cross(p[a], p[b], p[c]) <= eps) continue;
                    bool inside = false;
                    for (int j = 0; j < v.Count && !inside; j++)
                    {
                        int q = v[j];
                        if (q == a || q == b || q == c || Same(p[q], p[a]) || Same(p[q], p[b]) || Same(p[q], p[c])) continue;
                        inside = Cross(p[a], p[b], p[q]) > eps && Cross(p[b], p[c], p[q]) > eps && Cross(p[c], p[a], p[q]) > (pass == 0 ? -eps : eps);
                    }
                    if (!inside) return i;
                }
            for (int i = 0; i < v.Count; i++) if (Math.Abs(Cross(p[v[(i + v.Count - 1) % v.Count]], p[v[i]], p[v[(i + 1) % v.Count]])) <= eps) return i;
            return 0;
        }

        internal static List<int[]> Triangulate2D(List<double[]> p, List<int> ring)
        {
            List<int[]> r = new List<int[]>();
            List<int> v = new List<int>(ring);
            int guard = v.Count * v.Count + 10;
            double big = 0;
            foreach (int i in v) big = Math.Max(big, Math.Max(Math.Abs(p[i][0] - p[v[0]][0]), Math.Abs(p[i][1] - p[v[0]][1])));
            double near = -1e-13 * big * big;
            while (v.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < v.Count; i++)
                {
                    int a = v[(i + v.Count - 1) % v.Count], b = v[i], c = v[(i + 1) % v.Count];
                    if (Cross(p[a], p[b], p[c]) <= 1e-12) continue;
                    bool inside = false;
                    for (int j = 0; j < v.Count && !inside; j++)
                    {
                        int q = v[j];
                        if (q == a || q == b || q == c) continue;
                        if (Same(p[q], p[a]) || Same(p[q], p[b]) || Same(p[q], p[c])) continue;
                        if (Cross(p[a], p[b], p[q]) >= near && Cross(p[b], p[c], p[q]) >= near && Cross(p[c], p[a], p[q]) >= near) inside = true;
                    }
                    if (inside) continue;
                    r.Add(new[] { a, b, c });
                    v.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    int at = Snip(p, v);
                    r.Add(new[] { v[(at + v.Count - 1) % v.Count], v[at], v[(at + 1) % v.Count] });
                    v.RemoveAt(at);
                }
            }
            if (v.Count == 3) r.Add(new[] { v[0], v[1], v[2] });
            return r;
        }
    }
}
