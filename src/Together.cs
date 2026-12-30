using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    public sealed class Together
    {
        public sealed class Piece
        {
            public string Name;
            public Mesh Mesh, Dyed;
            public int Tint;
            public bool Own;
            public int Way = -1;
            public Vec3 Out;
            public string Caught;
            public Box3 Box;
            public double Size;
            public string Kin;
            public bool Fix, Soft;
            internal readonly int[] Cells = new int[3];
            internal readonly HashSet<int> Next = new HashSet<int>();
            internal readonly Dictionary<int, double[]> Slides = new Dictionary<int, double[]>();
            internal readonly Dictionary<int, int>[] Blocks = new Dictionary<int, int>[6];
        }

        public sealed class Stage
        {
            public readonly List<Piece> Pieces = new List<Piece>();
            public List<Piece> Base;
            public readonly List<List<Piece>> Units = new List<List<Piece>>();
            internal readonly Dictionary<Piece, int> Ways = new Dictionary<Piece, int>();
            public int WayOf(Piece p) { int w; return Ways.TryGetValue(p, out w) ? w : p.Way; }
        }

        public bool Told, Joins;
        public readonly List<Piece> Pieces = new List<Piece>();
        public readonly List<Stage> Stages = new List<Stage>();
        public readonly List<string> Faults = new List<string>();

        const int Most = 80;
        static readonly Regex Holds = new Regex(@"screw|bolt|nail\b|nails\b|rivet|washer|\b(?:lock|wing|cap|hex|jam)?nuts?\b|staple|ruuvi|naula|pultti|mutteri|schraube|nagel|skruv|spik", RegexOptions.IgnoreCase);
        static readonly string[] From = { "from the right", "from the left", "from the back", "from the front", "from above", "from below" };
        static readonly int[] Liking = { 4, 3, 1, 0, 2, 5 };

        internal static bool Fixes(PartBody b) { return Holds.IsMatch(b.Name) || b.Bought != null && Holds.IsMatch(b.Bought); }

        public static Vec3 Dir(int way)
        {
            double s = way % 2 == 0 ? 1 : -1;
            return way < 2 ? new Vec3(s, 0, 0) : way < 4 ? new Vec3(0, s, 0) : new Vec3(0, 0, s);
        }

        public static Together Of(List<PartBody> bodies)
        {
            Together t = Taken(bodies);
            if (t.Pieces.Count <= Most) t.Solve();
            return t;
        }

        public static Together Of(List<PartBody> bodies, List<object> steps, out string problem)
        {
            HashSet<string> named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Words(steps, named);
            Together t = Taken(bodies, named);
            t.Told = true;
            problem = t.Pieces.Count > Most ? "there are more than " + Most + " parts, too many for step pictures" : t.Order(steps);
            return problem == null ? t : null;
        }

        static void Words(object o, HashSet<string> to)
        {
            List<object> l = o as List<object>;
            Dictionary<string, object> d = o as Dictionary<string, object>;
            if (l != null) foreach (object x in l) Words(x, to);
            else if (d != null) foreach (object x in d.Values) Words(x, to);
            else if (o is string) { string s = ((string)o).Trim(); to.Add(s); to.Add(Regex.Replace(s, @"s$", "")); }
        }

        static Together Taken(List<PartBody> bodies, HashSet<string> named = null)
        {
            Together t = new Together();
            foreach (PartBody b in bodies)
            {
                if (b.Ghost && (named == null || !named.Contains(b.Name) && !named.Contains(b.Kin ?? b.Name) && !named.Contains(Stem(b.Name)))) continue;
                bool fix = Fixes(b);
                List<Mesh> l = Stock.Split(b.Mesh);
                if (l.Count > 60) l = new List<Mesh> { b.Mesh };
                int own = b.Colour();
                for (int i = 0; i < l.Count; i++)
                {
                    Piece p = t.Add(l.Count > 1 ? b.Name + " " + (i + 1) : b.Name, l[i], own != 0 ? own : fix ? 0x8A939F : b.Tint);
                    if (p == null) continue;
                    p.Own = own != 0;
                    if (l.Count == 1 && b.Look != null && b.Look.Count > 1) p.Dyed = b.Dyed;
                    p.Fix = fix;
                    p.Soft = b.Soft;
                    p.Kin = l.Count > 1 ? b.Name : b.Kin;
                }
            }
            return t;
        }

        List<Piece> Called(string n, HashSet<Piece> gone)
        {
            List<Piece> l = Pieces.FindAll(delegate(Piece p) { return string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase); });
            if (l.Count == 0) l = Pieces.FindAll(delegate(Piece p) { return string.Equals(p.Kin, n, StringComparison.OrdinalIgnoreCase); });
            if (l.Count == 0) l = Pieces.FindAll(delegate(Piece p) { return string.Equals(Stem(p.Name), n, StringComparison.OrdinalIgnoreCase) || string.Equals(Stem(p.Name), Regex.Replace(n, @"s$", ""), StringComparison.OrdinalIgnoreCase); });
            List<Piece> free = l.FindAll(delegate(Piece p) { return !gone.Contains(p); });
            return free.Count > 0 ? free : l;
        }

        public List<Piece> There(int k)
        {
            if (Stages[k].Base != null) return Stages[k].Base;
            List<Piece> l = new List<Piece>();
            for (int i = 0; i < k; i++) l.AddRange(Stages[i].Pieces);
            return l;
        }

        string Order(List<object> steps)
        {
            List<List<object>> all = new List<List<object>>();
            foreach (object s in steps)
            {
                List<object> l = s as List<object>;
                Dictionary<string, object> d = s as Dictionary<string, object>;
                if (d != null) foreach (object v in d.Values) if (v is List<object>) l = (List<object>)v;
                all.Add(l ?? new List<object> { s });
            }
            if (all.Count == 0) return "assembly_steps needs at least one step, each a list of part names";
            HashSet<Piece> gone = new HashSet<Piece>();
            List<List<List<Piece>>> asked = new List<List<List<Piece>>>();
            List<List<Piece>> made = new List<List<Piece>>();
            for (int k = 0; k < all.Count; k++)
            {
                List<List<Piece>> units = new List<List<Piece>>();
                foreach (object e in all[k])
                {
                    double n;
                    if (StrengthAsk.Number(e, out n))
                    {
                        if (n < 1 || n > k || n != Math.Floor(n)) return "step " + (k + 1) + " names step " + ModelCheck.Mm(n) + ", but only earlier steps can be joined";
                        Joins = true;
                        units.Add(new List<Piece>(made[(int)n - 1]));
                        continue;
                    }
                    string name = Convert.ToString(e, CultureInfo.InvariantCulture).Trim();
                    List<Piece> found = Called(name, gone);
                    if (found.Count == 0) return "step " + (k + 1) + " names \"" + name + "\", which isn't there; the parts are " + string.Join(", ", new List<string>(new HashSet<string>(Pieces.ConvertAll(delegate(Piece p) { return p.Kin ?? Stem(p.Name); }))).ToArray());
                    foreach (Piece p in found) gone.Add(p);
                    units.Add(found);
                }
                asked.Add(units);
                List<Piece> whole = new List<Piece>();
                foreach (List<Piece> u in units) foreach (Piece p in u) if (!whole.Contains(p)) whole.Add(p);
                made.Add(whole);
            }
            List<Piece> lost = Pieces.FindAll(delegate(Piece p) { return !gone.Contains(p); });
            if (lost.Count > 0) Faults.Add("no building step names " + Named(lost));
            Look();
            for (int k = 0; k < asked.Count; k++)
            {
                Stage s = new Stage();
                List<Piece> there = Joins ? new List<Piece>(asked[k][0]) : null;
                if (Joins) s.Base = there; else { there = new List<Piece>(); foreach (Stage o in Stages) there.AddRange(o.Pieces); }
                for (int u = Joins ? 1 : 0; u < asked[k].Count; u++)
                {
                    bool unit = all[k][u] is double || !(all[k][u] is string);
                    List<List<Piece>> groups = new List<List<Piece>>();
                    if (unit) groups.Add(asked[k][u]); else foreach (Piece p in asked[k][u]) groups.Add(new List<Piece> { p });
                    foreach (List<Piece> g in groups) { s.Units.Add(g); s.Pieces.AddRange(g); }
                }
                List<Piece> placed = new List<Piece>(there);
                foreach (List<Piece> g in s.Units)
                {
                    int way = placed.Count == 0 ? -1 : Entry(g, placed);
                    foreach (Piece p in g) { s.Ways[p] = way; if (p.Way < 0) p.Way = way; }
                    if (Stages.Count > 0 || Joins) placed.AddRange(g);
                }
                Stages.Add(s);
            }
            if (!Joins) Spread();
            return null;
        }

        int Entry(List<Piece> unit, List<Piece> there)
        {
            HashSet<int> left = new HashSet<int>();
            foreach (Piece p in there) left.Add(Pieces.IndexOf(p));
            int best = 4;
            double least = double.MaxValue, easy = double.MaxValue;
            foreach (int d in Liking)
            {
                double sum = 0, slide = 0;
                foreach (Piece p in unit) { int w, i = Pieces.IndexOf(p); left.Remove(i); sum += Share(i, d, left, out w); slide += Held(i, d, left); }
                sum = Math.Round(sum / unit.Count, 2);
                if (sum < least || sum == least && slide < easy - 1e-9) { least = sum; easy = slide; best = d; }
            }
            return best;
        }

        public static Together Of(List<Mesh> meshes, List<string> names)
        {
            Together t = new Together();
            for (int i = 0; i < meshes.Count; i++) { Piece p = t.Add(names[i], meshes[i], 0); if (p != null) p.Fix = Holds.IsMatch(names[i] ?? ""); }
            if (t.Pieces.Count <= Most) t.Solve();
            return t;
        }

        Piece Add(string name, Mesh m, int tint)
        {
            if (m == null || m.Triangles.Count == 0) return null;
            Box3 b = m.Bounds;
            Vec3 s = b.Size;
            Piece p = new Piece { Name = name, Mesh = m, Tint = tint, Box = b, Size = Math.Max(1e-9, s.X) * Math.Max(1e-9, s.Y) * Math.Max(1e-9, s.Z) };
            Pieces.Add(p);
            return p;
        }

        sealed class Rays
        {
            public readonly int W, H;
            readonly int[] head;
            readonly List<double> at = new List<double>();
            readonly List<int> next = new List<int>(), face = new List<int>();
            readonly double[] sort = new double[64];
            readonly int[] side = new int[64];

            public Rays(int w, int h) { W = w; H = h; head = new int[w * h]; }

            public void Cast(Mesh m, int axis, double u0, double v0, double cell)
            {
                for (int i = 0; i < head.Length; i++) head[i] = -1;
                at.Clear();
                next.Clear();
                face.Clear();
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                for (int f = 0; f < m.Triangles.Count; f++)
                {
                    int[] t = m.Triangles[f];
                    Vec3 a = m.Vertices[t[0]], b = m.Vertices[t[1]], c = m.Vertices[t[2]];
                    double ax = (a[ua] - u0) / cell - 0.4871, ay = (a[va] - v0) / cell - 0.5137, bx = (b[ua] - u0) / cell - 0.4871, by = (b[va] - v0) / cell - 0.5137, cx = (c[ua] - u0) / cell - 0.4871, cy = (c[va] - v0) / cell - 0.5137;
                    double x0 = Math.Min(ax, Math.Min(bx, cx)), x1 = Math.Max(ax, Math.Max(bx, cx)), y0 = Math.Min(ay, Math.Min(by, cy)), y1 = Math.Max(ay, Math.Max(by, cy));
                    if (x1 < 0 || y1 < 0 || x0 > W - 1 || y0 > H - 1) continue;
                    double area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                    if (Math.Abs(area) < 1e-12) continue;
                    int fx = Math.Max(0, (int)Math.Ceiling(x0)), tx = Math.Min(W - 1, (int)Math.Floor(x1)), fy = Math.Max(0, (int)Math.Ceiling(y0)), ty = Math.Min(H - 1, (int)Math.Floor(y1));
                    for (int y = fy; y <= ty; y++)
                        for (int x = fx; x <= tx; x++)
                        {
                            double wb = ((x - ax) * (cy - ay) - (y - ay) * (cx - ax)) / area, wc = ((bx - ax) * (y - ay) - (by - ay) * (x - ax)) / area, wa = 1 - wb - wc;
                            if (wa < 0 || wb < 0 || wc < 0) continue;
                            int k = y * W + x;
                            next.Add(head[k]);
                            head[k] = at.Count;
                            face.Add(f);
                            at.Add(wa * a[axis] + wb * b[axis] + wc * c[axis]);
                        }
                }
            }

            public int Spans(int k, double[] into, int[] faces)
            {
                int n = 0;
                for (int i = head[k]; i >= 0 && n < sort.Length; i = next[i]) { side[n] = face[i]; sort[n++] = at[i]; }
                if (n < 2) return 0;
                Array.Sort(sort, side, 0, n);
                if (n % 2 != 0) return 0;
                Array.Copy(sort, into, n);
                Array.Copy(side, faces, n);
                return n / 2;
            }
        }

        void Look()
        {
            int Fine = Pieces.Count > 45 ? 70 : Pieces.Count > 25 ? 100 : 140;
            const double Slack = 0.25, Touch = 0.7;
            System.Threading.Tasks.Parallel.For(0, Pieces.Count, delegate(int i)
            {
                Piece a = Pieces[i];
                double[] sa = new double[64], sb = new double[64], cut = new double[130];
                int[] fa = new int[64], fb = new int[64];
                Vec3[] n0 = new Vec3[a.Mesh.Triangles.Count];
                for (int t = 0; t < n0.Length; t++) n0[t] = a.Mesh.Normal(t);
                for (int axis = 0; axis < 3; axis++)
                {
                    int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                    a.Blocks[axis * 2] = new Dictionary<int, int>();
                    a.Blocks[axis * 2 + 1] = new Dictionary<int, int>();
                    double wide = a.Box.Size[ua], tall = a.Box.Size[va], cell = Math.Max(0.02, Math.Max(wide, tall) / Fine);
                    int w = Math.Max(1, (int)Math.Ceiling(wide / cell)), h = Math.Max(1, (int)Math.Ceiling(tall / cell));
                    double u0 = a.Box.Min[ua], v0 = a.Box.Min[va];
                    Rays own = new Rays(w, h), other = new Rays(w, h);
                    own.Cast(a.Mesh, axis, u0, v0, cell);
                    int cells = 0;
                    for (int k = 0; k < w * h; k++) if (own.Spans(k, sa, fa) > 0) cells++;
                    a.Cells[axis] = Math.Max(1, cells);
                    for (int j = 0; j < Pieces.Count; j++)
                    {
                        if (j == i || a.Soft || Pieces[j].Soft) continue;
                        Box3 b = Pieces[j].Box;
                        if (b.Max[ua] <= a.Box.Min[ua] || b.Min[ua] >= a.Box.Max[ua] || b.Max[va] <= a.Box.Min[va] || b.Min[va] >= a.Box.Max[va]) continue;
                        other.Cast(Pieces[j].Mesh, axis, u0, v0, cell);
                        int up = 0, down = 0, near = 0;
                        for (int k = 0; k < w * h; k++)
                        {
                            int na = own.Spans(k, sa, fa);
                            if (na == 0) continue;
                            int nb = other.Spans(k, sb, fb);
                            if (nb == 0) continue;
                            bool ahead = false, behind = false, close = false;
                            for (int q = 0; q < nb; q++)
                            {
                                double from = sb[2 * q], to = sb[2 * q + 1];
                                for (int p = 0; p < na; p++)
                                {
                                    if (sa[2 * p] >= to + Touch || sa[2 * p + 1] <= from - Touch) continue;
                                    close = true;
                                    if (Math.Abs(sa[2 * p] - to) < Touch) Rub(a, j, n0[fa[2 * p]], axis, u0 + (k % w + 0.4871) * cell, v0 + (k / w + 0.5137) * cell);
                                    if (Math.Abs(sa[2 * p + 1] - from) < Touch) Rub(a, j, n0[fa[2 * p + 1]], axis, u0 + (k % w + 0.4871) * cell, v0 + (k / w + 0.5137) * cell);
                                }
                                int parts = 1;
                                cut[0] = from;
                                cut[1] = to;
                                for (int p = 0; p < na && parts < 60; p++)
                                    for (int r = parts - 1; r >= 0; r--)
                                    {
                                        double x = cut[2 * r], y = cut[2 * r + 1], s = sa[2 * p], e = sa[2 * p + 1];
                                        if (s >= y || e <= x) continue;
                                        bool left = s - x > Slack, right = y - e > Slack;
                                        if (left && right) { cut[2 * parts] = e; cut[2 * parts + 1] = y; parts++; cut[2 * r + 1] = s; }
                                        else if (left) cut[2 * r + 1] = s;
                                        else if (right) cut[2 * r] = e;
                                        else { parts--; cut[2 * r] = cut[2 * parts]; cut[2 * r + 1] = cut[2 * parts + 1]; }
                                    }
                                for (int r = 0; r < parts; r++)
                                {
                                    if (cut[2 * r + 1] - cut[2 * r] < 0.02) continue;
                                    if (sa[0] + Slack < cut[2 * r + 1]) ahead = true;
                                    if (sa[2 * na - 1] - Slack > cut[2 * r]) behind = true;
                                }
                            }
                            if (ahead) up++;
                            if (behind) down++;
                            if (close) near++;
                        }
                        int least = Math.Max(4, cells / 150);
                        if (up >= least) a.Blocks[axis * 2][j] = up;
                        if (down >= least) a.Blocks[axis * 2 + 1][j] = down;
                        if (near >= 3) lock (a.Next) a.Next.Add(j);
                    }
                }
            });
            for (int i = 0; i < Pieces.Count; i++) foreach (int j in new List<int>(Pieces[i].Next)) Pieces[j].Next.Add(i);
        }

        static void Rub(Piece a, int j, Vec3 n, int axis, double u, double v)
        {
            double[] s;
            if (!a.Slides.TryGetValue(j, out s)) a.Slides[j] = s = new[] { double.MaxValue, -double.MaxValue, double.MaxValue, -double.MaxValue, double.MaxValue, -double.MaxValue };
            int ua = (axis + 1) % 3, va = (axis + 2) % 3;
            if (Math.Abs(n[ua]) < 0.15) { s[2 * ua] = Math.Min(s[2 * ua], u); s[2 * ua + 1] = Math.Max(s[2 * ua + 1], u); }
            if (Math.Abs(n[va]) < 0.15) { s[2 * va] = Math.Min(s[2 * va], v); s[2 * va + 1] = Math.Max(s[2 * va + 1], v); }
        }

        bool Joined(HashSet<int> left, int without)
        {
            HashSet<int> seen = new HashSet<int>();
            Stack<int> todo = new Stack<int>();
            int all = 0;
            foreach (int i in left) if (i != without) { all++; if (seen.Count == 0) { seen.Add(i); todo.Push(i); } }
            while (todo.Count > 0) foreach (int j in Pieces[todo.Pop()].Next) if (j != without && left.Contains(j) && seen.Add(j)) todo.Push(j);
            return seen.Count == all;
        }

        double Held(int i, int way, HashSet<int> left)
        {
            double most = 0;
            int k = way / 2;
            foreach (KeyValuePair<int, double[]> s in Pieces[i].Slides)
                if (left.Contains(s.Key)) most = Math.Max(most, s.Value[2 * k + 1] - s.Value[2 * k]);
            return Math.Max(0, most);
        }

        double Share(int i, int way, HashSet<int> left, out int worst)
        {
            int sum = 0, most = 0;
            worst = -1;
            foreach (KeyValuePair<int, int> b in Pieces[i].Blocks[way])
                if (left.Contains(b.Key)) { sum += b.Value; if (b.Value > most) { most = b.Value; worst = b.Key; } }
            return (double)sum / Pieces[i].Cells[way / 2];
        }

        int Best(int i, HashSet<int> left, out double share, out int worst)
        {
            int best = -1;
            share = double.MaxValue;
            worst = -1;
            Box3 all = new Box3(new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), new Vec3(-double.MaxValue, -double.MaxValue, -double.MaxValue));
            foreach (int k in left) all = new Box3(Vec3.Min(all.Min, Pieces[k].Box.Min), Vec3.Max(all.Max, Pieces[k].Box.Max));
            double way = double.MaxValue;
            foreach (int d in Liking)
            {
                int w;
                double s = Share(i, d, left, out w), go = 0.02 * (d % 2 == 0 ? all.Max[d / 2] - Pieces[i].Box.Min[d / 2] : Pieces[i].Box.Max[d / 2] - all.Min[d / 2]);
                if (d == 4) go *= 0.5; else if (d == 5) go *= 2.5;
                go += Held(i, d, left);
                if (s < share - 1e-9 || s < share + 1e-9 && go < way - 1e-9) { share = s; best = d; worst = w; way = go; }
            }
            return best;
        }

        static bool Alike(Piece a, Piece b)
        {
            if (Math.Abs(a.Size - b.Size) > 0.06 * a.Size) return false;
            double[] p = { a.Box.Size.X, a.Box.Size.Y, a.Box.Size.Z }, q = { b.Box.Size.X, b.Box.Size.Y, b.Box.Size.Z };
            Array.Sort(p);
            Array.Sort(q);
            for (int i = 0; i < 3; i++) if (Math.Abs(p[i] - q[i]) > Math.Max(0.5, 0.03 * p[i])) return false;
            return Math.Abs(Math.Abs(a.Mesh.Volume) - Math.Abs(b.Mesh.Volume)) <= 0.06 * Math.Abs(a.Mesh.Volume);
        }

        void Solve()
        {
            if (Pieces.Count < 2) { if (Pieces.Count == 1) { Stage only = new Stage(); only.Pieces.Add(Pieces[0]); Stages.Add(only); } return; }
            Look();
            HashSet<int> left = new HashSet<int>();
            for (int i = 0; i < Pieces.Count; i++) left.Add(i);
            while (left.Count > 1)
            {
                int pick = -1, way = -1, caught = -1;
                double least = double.MaxValue, small = double.MaxValue;
                bool loose = Joined(left, -1);
                List<int> order = new List<int>(left);
                order.Sort();
                foreach (int i in order)
                {
                    double share;
                    int worst, d = Best(i, left, out share, out worst);
                    if (share < 1e-9) share = 0;
                    double ease = Held(i, d, left) + 0.02 * Math.Pow(Pieces[i].Size, 1.0 / 3) + (loose && !Joined(left, i) ? 1e6 : 0);
                    if (share < least - 1e-9 || Math.Abs(share - least) <= 1e-9 && ease < small - 1e-6) { least = share; small = ease; pick = i; way = d; caught = worst; }
                }
                if (left.Count == 2 && least <= 0)
                {
                    int a = order[0], b = order[1];
                    int big = Pieces[a].Size >= Pieces[b].Size ? a : b;
                    if (pick == big) { double s; int w; pick = big == a ? b : a; way = Best(pick, left, out s, out w); caught = s > 1e-9 ? w : -1; }
                }
                Stage stage = new Stage();
                Pieces[pick].Way = way;
                if (least > 0 && caught >= 0) Pieces[pick].Caught = Pieces[caught].Name;
                stage.Pieces.Add(Pieces[pick]);
                left.Remove(pick);
                if (least <= 0)
                    foreach (int i in order)
                    {
                        if (left.Count < 2 || !left.Contains(i) || !Alike(Pieces[i], Pieces[pick]) || loose && !Joined(left, i)) continue;
                        double share;
                        int worst, d = Best(i, left, out share, out worst);
                        if (share > 1e-9 || d / 2 != way / 2) continue;
                        Pieces[i].Way = d;
                        stage.Pieces.Add(Pieces[i]);
                        left.Remove(i);
                    }
                Stages.Add(stage);
            }
            Stage first = new Stage();
            foreach (int i in left) first.Pieces.Add(Pieces[i]);
            Stages.Add(first);
            Stages.Reverse();
            Fasten();
            Spread();
        }

        bool Open(Piece p)
        {
            for (int d = 0; d < 6; d++)
            {
                bool hit = false;
                foreach (KeyValuePair<int, int> o in p.Blocks[d]) hit |= o.Value > 0 && p.Next.Contains(o.Key) && !Pieces[o.Key].Fix;
                if (!hit) return true;
            }
            return false;
        }

        void Fasten()
        {
            double whole = 0;
            foreach (Piece p in Pieces) whole += Math.Abs(p.Mesh.Volume);
            HashSet<int> all = new HashSet<int>();
            for (int i = 0; i < Pieces.Count; i++) all.Add(i);
            List<Piece> fast = new List<Piece>();
            Dictionary<string, string> stuck = new Dictionary<string, string>();
            foreach (Stage s in Stages)
                foreach (Piece p in s.Pieces)
                {
                    if (p.Way < 0 || p.Next.Count == 0) continue;
                    Vec3 z = p.Box.Size;
                    double[] d = { z.X, z.Y, z.Z };
                    Array.Sort(d);
                    if (!p.Fix && !(d[2] > 3 * d[1] && p.Next.Count > 1 && Math.Abs(p.Mesh.Volume) < 0.006 * whole)) continue;
                    double share;
                    int worst, way = Best(Pieces.IndexOf(p), all, out share, out worst);
                    if (share > 1e-9)
                    {
                        if (Open(p)) continue;
                        int most = 0;
                        worst = -1;
                        foreach (KeyValuePair<int, int> o in p.Blocks[p.Way]) if (p.Next.Contains(o.Key) && o.Value > most) { most = o.Value; worst = o.Key; }
                        if (!p.Fix || worst < 0) continue;
                        string k = (p.Kin ?? p.Name) + "|" + (Pieces[worst].Kin ?? Pieces[worst].Name);
                        stuck[k] = (stuck.ContainsKey(k) ? stuck[k] + ", " : "") + ModelCheck.P(p.Box.Center);
                        continue;
                    }
                    p.Way = way;
                    p.Caught = null;
                    fast.Add(p);
                }
            foreach (KeyValuePair<string, string> k in stuck)
            {
                string[] n = k.Key.Split('|');
                Faults.Add("the " + n[0] + " at " + k.Value + " can't be put in or tightened, because the " + n[1] + " it holds is in its way: move it or make room for it and the screwdriver");
            }
            if (fast.Count == 0 || fast.Count == Pieces.Count) return;
            foreach (Stage s in Stages) s.Pieces.RemoveAll(fast.Contains);
            Stages.RemoveAll(delegate(Stage s) { return s.Pieces.Count == 0; });
            List<Stage> sets = new List<Stage>();
            List<int> after = new List<int>();
            foreach (Piece p in fast)
            {
                int me = Pieces.IndexOf(p), at = 0;
                for (int k = 0; k < Stages.Count; k++)
                    foreach (Piece o in Stages[k].Pieces) if (p.Next.Contains(Pieces.IndexOf(o)) || o.Way >= 0 && o.Blocks[o.Way].ContainsKey(me)) at = k;
                int set = -1;
                for (int k = 0; k < sets.Count && set < 0; k++) if (sets[k].Pieces[0].Way == p.Way && Alike(sets[k].Pieces[0], p) && Math.Abs(after[k] - at) <= 1) set = k;
                if (set < 0) { sets.Add(new Stage()); after.Add(at); set = sets.Count - 1; }
                else after[set] = Math.Max(after[set], at);
                sets[set].Pieces.Add(p);
            }
            for (int k = Stages.Count - 1; k >= 0; k--)
                for (int s = sets.Count - 1; s >= 0; s--)
                    if (after[s] == k) Stages.Insert(k + 1, sets[s]);
        }

        public Box3 Whole
        {
            get
            {
                Box3 all = Pieces[0].Box;
                foreach (Piece p in Pieces) all = new Box3(Vec3.Min(all.Min, p.Box.Min), Vec3.Max(all.Max, p.Box.Max));
                return all;
            }
        }

        void Spread()
        {
            Box3 all = Whole;
            double gap = Math.Max(3, 0.13 * Math.Max(all.Size.X, Math.Max(all.Size.Y, all.Size.Z)));
            List<Piece> there = new List<Piece>(Stages[0].Pieces);
            for (int s = 1; s < Stages.Count; s++)
            {
                foreach (Piece p in Stages[s].Pieces)
                {
                    int axis = p.Way / 2, ua = (axis + 1) % 3, va = (axis + 2) % 3;
                    bool up = p.Way % 2 == 0;
                    Piece host = null;
                    double best = 0;
                    foreach (Piece o in there)
                    {
                        double near = 1;
                        for (int k = 0; k < 3; k++) near *= Math.Max(0, Math.Min(p.Box.Max[k], o.Box.Max[k]) - Math.Max(p.Box.Min[k], o.Box.Min[k]) + 1);
                        if (near > best) { best = near; host = o; }
                    }
                    Vec3 carried = host == null ? new Vec3(0, 0, 0) : new Vec3(axis == 0 ? 0 : host.Out.X, axis == 1 ? 0 : host.Out.Y, axis == 2 ? 0 : host.Out.Z);
                    double go = 0;
                    foreach (Piece o in there)
                    {
                        if (Math.Min(p.Box.Max[ua] + carried[ua], o.Box.Max[ua] + o.Out[ua]) - Math.Max(p.Box.Min[ua] + carried[ua], o.Box.Min[ua] + o.Out[ua]) < 0.02 * p.Box.Size[ua]) continue;
                        if (Math.Min(p.Box.Max[va] + carried[va], o.Box.Max[va] + o.Out[va]) - Math.Max(p.Box.Min[va] + carried[va], o.Box.Min[va] + o.Out[va]) < 0.02 * p.Box.Size[va]) continue;
                        double need = up ? o.Box.Max[axis] + o.Out[axis] + gap - p.Box.Min[axis] : p.Box.Max[axis] - o.Box.Min[axis] - o.Out[axis] + gap;
                        go = Math.Max(go, need);
                    }
                    if (go <= 0) go = gap;
                    p.Out = carried + Dir(p.Way) * go;
                }
                there.AddRange(Stages[s].Pieces);
            }
        }

        static string Stem(string n) { return Regex.Replace(n, @"[\s_\-]*\d+$", ""); }

        public static string Named(List<Piece> l)
        {
            if (l.Count == 1) return l[0].Name;
            List<List<Piece>> sets = new List<List<Piece>>();
            foreach (Piece p in l)
            {
                string stem0 = p.Kin ?? Stem(p.Name);
                List<Piece> had = sets.Find(delegate(List<Piece> x) { return (x[0].Kin ?? Stem(x[0].Name)) == stem0; });
                if (had == null) sets.Add(had = new List<Piece>());
                had.Add(p);
            }
            if (sets.Count > 1 && sets.Count < l.Count)
            {
                List<string> say = sets.ConvertAll(delegate(List<Piece> x) { return x.Count == 1 ? x[0].Name : x.Count + " x " + (x[0].Kin ?? Stem(x[0].Name)); });
                return say.Count > 5 ? string.Join(", ", say.GetRange(0, 4).ToArray()) + " and " + (say.Count - 4) + " more" : string.Join(", ", say.GetRange(0, say.Count - 1).ToArray()) + " and " + say[say.Count - 1];
            }
            string stem = l[0].Kin ?? Stem(l[0].Name);
            if (stem.Length > 1 && l[0].Kin != null && l.TrueForAll(delegate(Piece p) { return p.Kin == stem; })) return l.Count + " x " + stem;
            if (stem.Length > 1 && l.TrueForAll(delegate(Piece p) { return Stem(p.Name) == stem; })) return l.Count + " x " + stem;
            List<string> names = l.ConvertAll(delegate(Piece p) { return p.Name; });
            return names.Count > 5 ? string.Join(", ", names.GetRange(0, 4).ToArray()) + " and " + (names.Count - 4) + " more" : string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
        }

        public static List<List<Piece>> Sets(List<Piece> l)
        {
            List<List<Piece>> sets = new List<List<Piece>>();
            foreach (Piece p in l)
            {
                string stem = p.Kin ?? Stem(p.Name);
                List<Piece> had = stem.Length < 2 ? null : sets.Find(delegate(List<Piece> x) { return (x[0].Kin ?? Stem(x[0].Name)) == stem; });
                if (had == null) sets.Add(had = new List<Piece>());
                had.Add(p);
            }
            return sets;
        }

        public static string Coming(Stage s)
        {
            List<string> ways = new List<string>();
            foreach (Piece p in s.Pieces) { int w = s.WayOf(p); if (w >= 0 && !ways.Contains(From[w])) ways.Add(From[w]); }
            return ways.Count == 0 ? "" : ways.Count == 1 ? ways[0] : string.Join(", ", ways.GetRange(0, ways.Count - 1).ToArray()) + " and " + ways[ways.Count - 1];
        }

        public readonly HashSet<string> Passed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public string Report()
        {
            if (Stages.Count < 2) return null;
            StringBuilder sb = new StringBuilder(Told ? "The building steps as you ordered them, with the way each part goes in: " : "How it goes together, worked out from the shapes: ");
            for (int i = 0; i < Stages.Count; i++)
            {
                if (i > 0) sb.Append("; ");
                sb.Append(i + 1).Append(". ").Append(Named(Stages[i].Pieces));
                string c = Coming(Stages[i]);
                if (c.Length > 0) sb.Append(", ").Append(c);
            }
            sb.Append('.');
            List<string> caught = new List<string>();
            foreach (Piece p in Pieces) if (p.Caught != null && !Passed.Contains(p.Name + "|" + p.Caught)) caught.Add(p.Name + " (" + p.Caught + " is in the way)");
            if (caught.Count > 0) sb.Append("\nNo straight way in: ").Append(string.Join(", ", caught.ToArray())).Append(". That is right for what snaps, screws, bends or is printed in place; anything else can't be put together like this.");
            return sb.ToString();
        }
    }
}
