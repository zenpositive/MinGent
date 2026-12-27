using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    public sealed class Stock
    {
        public sealed class Cut
        {
            public string Name, Of;
            public int Count = 1;
            public readonly List<string> Names = new List<string>();
            public double Long, Wide, Thick, Volume, Pocket;
            public bool Round, Plain, Even, Box;
            public Shape2D Line, Mark, Cutter;
            public List<double> Slants = new List<double>();
            public readonly List<Vec2> Screws = new List<Vec2>();
            internal Mat4 To;
            internal double Low, High;
        }

        public sealed class Sheet
        {
            public string Of;
            public double W, H;
            public readonly List<KeyValuePair<Cut, Mat4>> Parts = new List<KeyValuePair<Cut, Mat4>>();
            public readonly List<string> Names = new List<string>();
        }

        public readonly List<Cut> Cuts = new List<Cut>();
        public readonly List<KeyValuePair<string, int>> Buy = new List<KeyValuePair<string, int>>();
        public readonly List<string> Faults = new List<string>();
        public readonly List<Sheet> Sheets = new List<Sheet>();
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string Mm(double v) { return ModelCheck.Mm(Math.Round(v, 1)); }

        public static List<Mesh> Split(Mesh m)
        {
            int[] parent = new int[m.Vertices.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            Func<int, int> find = delegate(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            foreach (int[] t in m.Triangles) { int a = find(t[0]); parent[find(t[1])] = a; parent[find(t[2])] = a; }
            Dictionary<int, Mesh> by = new Dictionary<int, Mesh>();
            Dictionary<int, int> at = new Dictionary<int, int>();
            List<Mesh> l = new List<Mesh>();
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                int root = find(t[0]);
                Mesh p;
                if (!by.TryGetValue(root, out p)) { by[root] = p = new Mesh(); l.Add(p); }
                int[] n = new int[3];
                for (int k = 0; k < 3; k++)
                {
                    int to;
                    if (!at.TryGetValue(t[k], out to)) { at[t[k]] = to = p.Vertices.Count; p.Vertices.Add(m.Vertices[t[k]]); }
                    n[k] = to;
                }
                p.Triangles.Add(n);
                if (i < m.Colors.Count) p.Colors.Add(m.Colors[i]);
            }
            return l;
        }

        static string Stem(string n)
        {
            string s = Regex.Replace(n, @"[\s_\-]*(\d+|left|right|front|back|top|bottom|upper|lower)$", "", RegexOptions.IgnoreCase).Trim();
            return s.Length < 2 ? n : s;
        }

        static readonly Regex Cross = new Regex(@"(\d+(?:[.,]\d+)?)\s*(?:mm)?\s*[x×*]\s*(\d+(?:[.,]\d+)?)\s*mm", RegexOptions.IgnoreCase), One = new Regex(@"(\d+(?:[.,]\d+)?)\s*mm", RegexOptions.IgnoreCase), Inch = new Regex("(?:(\\d+)\\s+)?(\\d+)(?:/(\\d+))?\\s*(?:\"|''|in\\b|inch)", RegexOptions.IgnoreCase), Room = new Regex(@"(\d{3,4})\s*(?:mm)?\s*[x×*]\s*(\d{3,4})", RegexOptions.IgnoreCase), Burn = new Regex(@"kerf\s*(?:of\s*)?(\d+(?:[.,]\d+)?)", RegexOptions.IgnoreCase);
        static readonly Regex Beam = new Regex(@"laser|cnc|rout|waterjet|plasma|frä|laserleik", RegexOptions.IgnoreCase), Bar = new Regex(@"board|plank|lumber|timber|batten|beam|post|rod|bar\b|tube|pipe|dowel|profile|strip|lauta|lankku|rima|parru|tanko|putki|brett|latte|stab|bräda|regel|\b[1-9]\s*x\s*(?:[2-9]|1[0-2])\b(?!\s*mm)", RegexOptions.IgnoreCase);

        static double Num(string s) { double v; return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, Inv, out v) ? v : 0; }

        static double[] Nominal(string of, out double slack)
        {
            slack = 0.3;
            string t = Room.Replace(Burn.Replace(of, ""), "");
            Match m = Cross.Match(t);
            if (m.Success) return new[] { Num(m.Groups[1].Value), Num(m.Groups[2].Value) };
            m = One.Match(t);
            if (m.Success) return new[] { Num(m.Groups[1].Value) };
            m = Inch.Match(t);
            if (!m.Success) return new double[0];
            slack = 1.3;
            double v = Num(m.Groups[2].Value) / (m.Groups[3].Success ? Math.Max(1, Num(m.Groups[3].Value)) : 1) + (m.Groups[1].Success ? Num(m.Groups[1].Value) : 0);
            return new[] { v * 25.4 };
        }

        static readonly string[] Heavy = { "birch ply|koivuvaneri:0.68", "plywood|vaneri|sperrholz|\\bply\\b:0.58", "mdf:0.75", "chipboard|particle|lastulevy|osb:0.65", "hardboard|kovalevy:0.95", "oak|tammi|eiche:0.72", "beech|pyökki|buche:0.72", "birch|koivu:0.64", "ash\\b|saarni:0.7", "maple|vaahtera:0.7", "walnut|pähkinä:0.64", "larch|lehtikuusi|siberian:0.6", "cedar|setri:0.38", "pine|mänty|kiefer|fir\\b:0.51", "spruce|kuusi|fichte:0.45", "stainless|ruostumaton:7.9", "steel|teräs|stahl:7.85", "alumin|alu\\b|alumiini:2.7", "brass|messinki:8.5", "copper|kupari:8.96", "acryl|plexi|pmma|akryyli:1.19", "polycarb:1.2", "pvc:1.4", "glass|lasi:2.5", "corrugated:0.15", "cardboard|pahvi|karton:0.6", "cork|korkki:0.2", "lumber|timber|wood|board|plank|lauta|puu:0.5" };

        static double Density(string of)
        {
            foreach (string h in Heavy) { int i = h.LastIndexOf(':'); if (Regex.IsMatch(of, h.Substring(0, i), RegexOptions.IgnoreCase)) return Num(h.Substring(i + 1)); }
            return 0;
        }

        static bool Box(List<Vec2> pts, out double angle, out Vec2 lo, out Vec2 hi)
        {
            Shape2D hull = Shape2D.HullOf(pts);
            angle = 0;
            lo = hi = new Vec2(0, 0);
            if (hull.IsEmpty) return false;
            List<Vec2> h = hull.Rings[0];
            double best = double.MaxValue;
            for (int i = 0; i < h.Count; i++)
            {
                Vec2 d = h[(i + 1) % h.Count] - h[i];
                if (d.Length < 1e-6) continue;
                double a = Math.Atan2(d.Y, d.X), c = Math.Cos(-a), s = Math.Sin(-a), x0 = double.MaxValue, x1 = -double.MaxValue, y0 = double.MaxValue, y1 = -double.MaxValue;
                foreach (Vec2 p in h) { double x = p.X * c - p.Y * s, y = p.X * s + p.Y * c; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                double area = (x1 - x0) * (y1 - y0) + 1e-6 * i;
                if (area >= best - 1e-4) continue;
                best = area;
                angle = -a;
                if (y1 - y0 > x1 - x0 + 1e-6) { angle += Math.PI / 2; lo = new Vec2(-y1, x0); hi = new Vec2(-y0, x1); }
                else { lo = new Vec2(x0, y0); hi = new Vec2(x1, y1); }
            }
            return true;
        }

        static Shape2D Slice(Mesh m, double z)
        {
            List<List<Vec2>> rings = new List<List<Vec2>>();
            foreach (List<double[]> l in Render3D.Slice(m, 2, z, 0, 1)) rings.Add(l.ConvertAll(delegate(double[] p) { return new Vec2(p[0], p[1]); }));
            return Shape2D.FromRings(rings);
        }

        static Cut Flat(Mesh m, string of)
        {
            Dictionary<string, KeyValuePair<Vec3, double>> by = new Dictionary<string, KeyValuePair<Vec3, double>>();
            int n = m.Triangles.Count;
            Vec3[] normal = new Vec3[n];
            double[] area = new double[n];
            double all = 0;
            for (int i = 0; i < n; i++)
            {
                int[] t = m.Triangles[i];
                Vec3 c = (m.Vertices[t[1]] - m.Vertices[t[0]]).Cross(m.Vertices[t[2]] - m.Vertices[t[0]]);
                area[i] = c.Length / 2;
                all += area[i];
                if (area[i] < 1e-9) continue;
                normal[i] = c / c.Length;
                Vec3 u = normal[i];
                if (u.X < -1e-4 || Math.Abs(u.X) <= 1e-4 && (u.Y < -1e-4 || Math.Abs(u.Y) <= 1e-4 && u.Z < 0)) u = -u;
                string k = Math.Round(u.X * 150) + " " + Math.Round(u.Y * 150) + " " + Math.Round(u.Z * 150);
                KeyValuePair<Vec3, double> v;
                by[k] = by.TryGetValue(k, out v) ? new KeyValuePair<Vec3, double>(v.Key, v.Value + area[i]) : new KeyValuePair<Vec3, double>(u, area[i]);
            }
            Vec3 way = new Vec3(0, 0, 1);
            double most = -1;
            foreach (KeyValuePair<Vec3, double> v in by.Values) if (v.Value > most) { most = v.Value; way = v.Key; }
            double slack;
            double[] want = Nominal(of, out slack);
            if (want.Length > 0)
            {
                double near = double.MaxValue;
                Vec3 pick = way;
                foreach (KeyValuePair<Vec3, double> v in by.Values)
                {
                    if (v.Value < 0.18 * most) continue;
                    double a = double.MaxValue, b = -double.MaxValue;
                    foreach (Vec3 p in m.Vertices) { double d = p.Dot(v.Key); a = Math.Min(a, d); b = Math.Max(b, d); }
                    double off = Math.Abs(b - a - want[0]);
                    if (off < slack && off < near - 1e-6 || off < slack && Math.Abs(off - near) <= 1e-6 && v.Value > most * 0.99) { near = off; pick = v.Key; }
                }
                if (near < double.MaxValue) way = pick;
            }
            Vec3 x0, y0;
            Frame.Axes(way, out x0, out y0);
            List<Vec2> flat = new List<Vec2>();
            foreach (Vec3 p in m.Vertices) flat.Add(new Vec2(p.Dot(x0), p.Dot(y0)));
            double turn;
            Vec2 lo, hi;
            if (!Box(flat, out turn, out lo, out hi)) return null;
            double cs = Math.Cos(turn), sn = Math.Sin(turn), z0 = double.MaxValue, z1 = -double.MaxValue;
            Mesh f = new Mesh();
            for (int i = 0; i < flat.Count; i++)
            {
                double z = m.Vertices[i].Dot(way);
                z0 = Math.Min(z0, z);
                z1 = Math.Max(z1, z);
                f.Vertices.Add(new Vec3(flat[i].X * cs - flat[i].Y * sn - lo.X, flat[i].X * sn + flat[i].Y * cs - lo.Y, z));
            }
            f.Triangles.AddRange(m.Triangles);
            Cut r = new Cut { Of = of, Long = hi.X - lo.X, Wide = hi.Y - lo.Y, Thick = z1 - z0, Volume = Math.Abs(m.Volume), Low = z0, High = z1 };
            r.To = new Mat4(new[] { cs * x0.X - sn * y0.X, cs * x0.Y - sn * y0.Y, cs * x0.Z - sn * y0.Z, -lo.X, sn * x0.X + cs * y0.X, sn * x0.Y + cs * y0.Y, sn * x0.Z + cs * y0.Z, -lo.Y, way.X, way.Y, way.Z, 0 });
            Shape2D mid = Slice(f, (z0 + z1) / 2), up = Slice(f, z1 - Math.Min(0.06, r.Thick * 0.04)), down = Slice(f, z0 + Math.Min(0.06, r.Thick * 0.04));
            r.Line = mid;
            double whole = mid.Area;
            r.Round = Math.Abs(r.Wide - r.Thick) < 0.03 * r.Thick + 0.05 && Math.Abs(r.Volume / (r.Long * r.Wide * r.Thick) - Math.PI / 4) < 0.02;
            double steep = 0;
            for (int i = 0; i < n; i++)
            {
                if (area[i] < 1e-9) continue;
                double c = Math.Abs(normal[i].Dot(way));
                if (c < 0.01 || c > 0.9998) continue;
                steep += area[i];
                double deg = Math.Round(Math.Asin(Math.Min(1, c)) * 180 / Math.PI * 2) / 2;
                if (!r.Round && area[i] > 0.004 * all && deg < 80 && !r.Slants.Contains(deg) && r.Slants.Count < 4) r.Slants.Add(deg);
            }
            r.Even = whole > 0 && steep < 0.03 * all && r.Volume > 0.8 * whole * r.Thick && r.Volume < 1.01 * whole * r.Thick;
            if (r.Even)
            {
                bool top = up.Area < whole * 0.9985 - 0.3, bottom = down.Area < whole * 0.9985 - 0.3;
                if (top || bottom)
                {
                    r.Mark = mid.Difference(top ? up : down);
                    double a = 0, b = r.Thick / 2, cutArea = (top ? up : down).Area;
                    for (int i = 0; i < 9; i++) { double h = (a + b) / 2; if (Slice(f, top ? z1 - h : z0 + h).Area < (whole + cutArea) / 2) a = h; else b = h; }
                    r.Pocket = Math.Round((a + b) / 2, 1);
                    if (r.Mark.IsEmpty || r.Mark.Area < 0.3) r.Mark = null;
                    if (!top && r.Mark != null)
                    {
                        Mat4 over = Mat4.Translate(r.Long, 0, 0) * Mat4.Mirror(new Vec3(1, 0, 0));
                        r.Line = r.Line.Transform(over);
                        r.Mark = r.Mark.Transform(over);
                        r.To = over * r.To;
                    }
                }
            }
            double outer = 0;
            foreach (List<Vec2> ring in mid.Rings) outer += Math.Max(0, Shape2D.SignedArea(ring));
            r.Box = Math.Abs(outer - r.Long * r.Wide) < 0.002 * outer + 0.2;
            r.Plain = r.Even && r.Mark == null && mid.Rings.Count == 1 && Math.Abs(whole - r.Long * r.Wide) < 0.002 * whole + 0.2;
            return r;
        }

        static bool Same(Cut a, Cut b)
        {
            return a.Of == b.Of && Math.Abs(a.Long - b.Long) < 0.3 && Math.Abs(a.Wide - b.Wide) < 0.3 && Math.Abs(a.Thick - b.Thick) < 0.15 && Math.Abs(a.Volume - b.Volume) < 0.004 * a.Volume + 1 && a.Line.Rings.Count == b.Line.Rings.Count && a.Slants.Count == b.Slants.Count;
        }

        public static Stock Of(List<PartBody> bodies)
        {
            Stock s = new Stock();
            Dictionary<string, int> buy = new Dictionary<string, int>();
            List<string> order = new List<string>();
            foreach (PartBody b in bodies)
            {
                if (b.Printed || b.Ghost) continue;
                List<Mesh> pieces = Split(b.Mesh);
                if (b.Bought != null)
                {
                    string what = b.Bought.Trim().Length > 0 ? b.Bought.Trim() : Stem(b.Name);
                    int had;
                    buy.TryGetValue(what, out had);
                    if (had == 0) order.Add(what);
                    buy[what] = had + pieces.Count;
                    continue;
                }
                foreach (Mesh m in pieces)
                {
                    Cut c = Flat(m, b.From.Trim());
                    if (c == null) continue;
                    c.Name = Stem(b.Name);
                    Cut same = s.Cuts.Find(delegate(Cut o) { return Same(o, c); });
                    if (same != null) { same.Count++; if (!same.Names.Contains(b.Name)) same.Names.Add(b.Name); if (Stem(b.Name) != same.Name) same.Name = same.Names.Count > 3 ? same.Names[0] + " and " + (same.Names.Count - 1) + " like it" : string.Join(" and ", same.Names.ToArray()); }
                    else { c.Names.Add(b.Name); s.Cuts.Add(c); }
                    if (same == null) s.Judge(c, b.Name);
                }
            }
            foreach (string o in order) s.Buy.Add(new KeyValuePair<string, int>(o, buy[o]));
            foreach (PartBody b in bodies)
            {
                if (b.Ghost || b.Bought == null || !Together.Fixes(b)) continue;
                Match size = Shank.Match(b.Bought);
                foreach (Mesh m in Split(b.Mesh)) s.Hold(m, size);
            }
            s.Cuts.Sort(delegate(Cut a, Cut b) { int c = string.CompareOrdinal(a.Of, b.Of); return c != 0 ? c : (b.Long * b.Wide).CompareTo(a.Long * a.Wide); });
            s.Lay();
            return s;
        }

        static readonly Regex Shank = new Regex(@"(?:^|[^\d.,])M?(\d{1,2}(?:[.,]\d+)?)\s*(?:mm)?\s*[x×*]\s*\d+", RegexOptions.IgnoreCase);

        void Hold(Mesh m, Match size)
        {
            foreach (Cut c in Cuts)
            {
                if (c.Round) continue;
                Vec3 lo = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), hi = -lo;
                foreach (Vec3 v in m.Vertices) { Vec3 p = c.To.Apply(v); lo = Vec3.Min(lo, p); hi = Vec3.Max(hi, p); }
                Vec3 s = hi - lo;
                double mid = (lo.Z + hi.Z) / 2, thick = Num(size.Groups[1].Value), into = s.X > s.Y ? Math.Min(hi.X, c.Long) - Math.Max(lo.X, 0) : Math.Min(hi.Y, c.Wide) - Math.Max(lo.Y, 0);
                if (size.Success && s.Z < 0.7 * Math.Max(s.X, s.Y) && mid > c.Low && mid < c.High && into > 1.5 * thick && c.Thick < 2.5 * thick && Math.Min(hi.X, c.Long) > Math.Max(lo.X, 0) && Math.Min(hi.Y, c.Wide) > Math.Max(lo.Y, 0))
                {
                    string say = "a " + Mm(thick) + " mm screw goes into the edge of " + c.Name + ", which is only " + Mm(c.Thick) + " mm thick there and splits: screw through a face into something at least " + Mm(Math.Ceiling(2.5 * thick)) + " mm thick, add a block behind the joint, or let glue and tabs hold it";
                    if (!Faults.Contains(say)) Faults.Add(say);
                }
                if (s.Z < 1.5 * Math.Max(s.X, s.Y) || hi.Z < c.Low + 0.3 * c.Thick || lo.Z > c.High - 0.3 * c.Thick) continue;
                Vec2 at = new Vec2((lo.X + hi.X) / 2, (lo.Y + hi.Y) / 2);
                if (at.X < 0 || at.Y < 0 || at.X > c.Long || at.Y > c.Wide || c.Screws.Exists(delegate(Vec2 o) { return (o - at).Length < 0.5; })) continue;
                c.Screws.Add(at);
            }
        }

        void Judge(Cut c, string name)
        {
            double slack;
            double[] want = Nominal(c.Of, out slack);
            if (want.Length == 2)
            {
                double[] w = { Math.Min(want[0], want[1]), Math.Max(want[0], want[1]) };
                double[] have = { c.Thick, c.Wide, c.Long };
                Array.Sort(have);
                if (Math.Abs(have[0] - w[0]) > slack || have[1] > w[1] + slack) Faults.Add(name + " measures " + Mm(have[1]) + " x " + Mm(have[0]) + " mm across, but it is to be made of " + c.Of);
            }
            else if (want.Length == 1 && Math.Abs(c.Thick - want[0]) > slack) Faults.Add(name + " is " + Mm(c.Thick) + " mm thick in the model, but it is to be made of " + c.Of);
            else if (!c.Even && !c.Round && c.Slants.Count == 0) Faults.Add(name + " is not flat, so it can't be cut out of " + c.Of + " in one go");
            if (Beam.IsMatch(c.Of) && c.Slants.Count > 0) Faults.Add(name + " has edges slanted by " + Degrees(c) + ", which a straight cut through a sheet can't make: end the parts square and let one overlap the other");
        }

        static string Degrees(Cut c) { c.Slants.Sort(); return string.Join(" and ", c.Slants.ConvertAll(delegate(double d) { return d.ToString("0.#", Inv); }).ToArray()) + " degrees"; }

        void Lay()
        {
            List<string> kinds = new List<string>();
            foreach (Cut c in Cuts) if (!kinds.Contains(c.Of)) kinds.Add(c.Of);
            foreach (string of in kinds)
            {
                bool beam = Beam.IsMatch(of);
                List<Cut> l = Cuts.FindAll(delegate(Cut c) { return c.Of == of && c.Even && !c.Round && (beam || !c.Plain); });
                if (l.Count == 0) continue;
                Match kerf = Burn.Match(of), room = Room.Match(of);
                double burn = kerf.Success ? Num(kerf.Groups[1].Value) : 0, gap = Regex.IsMatch(of, "cnc|rout|frä", RegexOptions.IgnoreCase) ? 12 : 4, W = room.Success ? Math.Max(Num(room.Groups[1].Value), Num(room.Groups[2].Value)) : 0, H = room.Success ? Math.Min(Num(room.Groups[1].Value), Num(room.Groups[2].Value)) : 0;
                double wide = 0, high = 0, total = 0;
                foreach (Cut c in l) { wide = Math.Max(wide, c.Long); high = Math.Max(high, c.Wide); total += c.Count * (c.Long + gap) * (c.Wide + gap); }
                bool given = W > 0;
                if (given && (wide + 2 * gap > W || high + 2 * gap > H)) Faults.Add("the largest part is " + Mm(wide) + " x " + Mm(high) + " mm and doesn't fit the " + Mm(W) + " x " + Mm(H) + " mm sheet");
                if (!given) { W = Math.Max(600, wide + 2 * gap); H = Math.Max(beam ? 400 : 1200, high + 2 * gap); }
                W = Math.Max(W, wide + 2 * gap);
                H = Math.Max(H, high + 2 * gap);
                List<Cut> each = new List<Cut>();
                foreach (Cut c in l) for (int i = 0; i < c.Count; i++) each.Add(c);
                List<Spot> best = null;
                double least = double.MaxValue;
                for (int order = 0; order < 4; order++)
                {
                    double cost;
                    List<Spot> at = Pack(each, W - gap, H - gap, gap, order, out cost);
                    if (cost < least - 1e-6) { least = cost; best = at; }
                }
                Dictionary<Cut, int> nth = new Dictionary<Cut, int>();
                foreach (Spot p in best)
                {
                    while (Sheets.FindAll(delegate(Sheet o) { return o.Of == of; }).Count <= p.On) Sheets.Add(new Sheet { Of = of });
                    Sheet s = Sheets.FindAll(delegate(Sheet o) { return o.Of == of; })[p.On];
                    Cut c = p.Cut;
                    int n;
                    nth.TryGetValue(c, out n);
                    nth[c] = ++n;
                    s.Parts.Add(new KeyValuePair<Cut, Mat4>(c, p.Turned ? Mat4.Translate(p.X + gap + c.Wide, p.Y + gap, 0) * Mat4.RotateZ(90) : Mat4.Translate(p.X + gap, p.Y + gap, 0)));
                    s.Names.Add(c.Count == 1 ? c.Name : c.Names.Count >= c.Count ? c.Names[Math.Min(c.Names.Count, n) - 1] : c.Name + " " + n);
                    s.W = Math.Max(s.W, p.X + p.W + gap);
                    s.H = Math.Max(s.H, p.Y + p.H + gap);
                }
                foreach (Sheet o in Sheets)
                {
                    if (o.Of != of) continue;
                    if (given) { o.W = W; o.H = H; }
                    foreach (KeyValuePair<Cut, Mat4> p in o.Parts) if (p.Key.Cutter == null) p.Key.Cutter = burn > 0 ? p.Key.Line.Offset(burn / 2) : p.Key.Line;
                }
            }
        }

        sealed class Spot
        {
            public Cut Cut;
            public int On;
            public double X, Y, W, H;
            public bool Turned;
        }

        static List<Spot> Pack(List<Cut> pieces, double W, double H, double gap, int order, out double cost)
        {
            List<Cut> left = new List<Cut>(pieces);
            if (order == 1) left.Sort(delegate(Cut a, Cut b) { return (b.Long * b.Wide).CompareTo(a.Long * a.Wide); });
            if (order == 2) left.Sort(delegate(Cut a, Cut b) { int c = b.Long.CompareTo(a.Long); return c != 0 ? c : b.Wide.CompareTo(a.Wide); });
            if (order == 3) left.Sort(delegate(Cut a, Cut b) { int c = b.Wide.CompareTo(a.Wide); return c != 0 ? c : b.Long.CompareTo(a.Long); });
            List<Spot> l = new List<Spot>();
            List<double[]> free = null;
            int on = -1;
            while (left.Count > 0)
            {
                if (free == null) { free = new List<double[]> { new[] { 0, 0, W, H } }; on++; }
                double tight = double.MaxValue, second = double.MaxValue;
                Spot best = null;
                int which = -1;
                for (int i = 0; i < (order == 0 ? left.Count : 1); i++)
                    foreach (double[] r in free)
                        for (int turn = 0; turn < 2; turn++)
                        {
                            double w = (turn == 0 ? left[i].Long : left[i].Wide) + gap, h = (turn == 0 ? left[i].Wide : left[i].Long) + gap;
                            if (w > r[2] + 1e-6 || h > r[3] + 1e-6) continue;
                            double a = Math.Min(r[2] - w, r[3] - h), b = Math.Max(r[2] - w, r[3] - h);
                            if (a > tight - 1e-9 && (a > tight + 1e-9 || b > second - 1e-9)) continue;
                            tight = a;
                            second = b;
                            which = i;
                            best = new Spot { Cut = left[i], On = on, X = r[0], Y = r[1], W = w, H = h, Turned = turn == 1 };
                        }
                if (best == null)
                {
                    if (order > 0)
                    {
                        int fits = left.FindIndex(delegate(Cut c) { return free.Exists(delegate(double[] r) { return c.Long + gap <= r[2] + 1e-6 && c.Wide + gap <= r[3] + 1e-6 || c.Wide + gap <= r[2] + 1e-6 && c.Long + gap <= r[3] + 1e-6; }); });
                        if (fits > 0) { Cut c = left[fits]; left.RemoveAt(fits); left.Insert(0, c); continue; }
                    }
                    free = null;
                    continue;
                }
                left.RemoveAt(which);
                l.Add(best);
                List<double[]> next = new List<double[]>();
                foreach (double[] r in free)
                {
                    if (best.X >= r[0] + r[2] - 1e-9 || best.X + best.W <= r[0] + 1e-9 || best.Y >= r[1] + r[3] - 1e-9 || best.Y + best.H <= r[1] + 1e-9) { next.Add(r); continue; }
                    if (best.X > r[0] + 1e-9) next.Add(new[] { r[0], r[1], best.X - r[0], r[3] });
                    if (best.X + best.W < r[0] + r[2] - 1e-9) next.Add(new[] { best.X + best.W, r[1], r[0] + r[2] - best.X - best.W, r[3] });
                    if (best.Y > r[1] + 1e-9) next.Add(new[] { r[0], r[1], r[2], best.Y - r[1] });
                    if (best.Y + best.H < r[1] + r[3] - 1e-9) next.Add(new[] { r[0], best.Y + best.H, r[2], r[1] + r[3] - best.Y - best.H });
                }
                free = new List<double[]>();
                for (int i = 0; i < next.Count; i++)
                {
                    bool inside = false;
                    for (int k = 0; k < next.Count && !inside; k++)
                        inside = k != i && next[i][0] >= next[k][0] - 1e-9 && next[i][1] >= next[k][1] - 1e-9 && next[i][0] + next[i][2] <= next[k][0] + next[k][2] + 1e-9 && next[i][1] + next[i][3] <= next[k][1] + next[k][3] + 1e-9 && (k < i || next[k][2] * next[k][3] > next[i][2] * next[i][3] + 1e-9);
                    if (!inside) free.Add(next[i]);
                }
            }
            double top = 0, area = 0;
            foreach (Spot p in l) if (p.On == on) { top = Math.Max(top, p.Y + p.H); area += p.W * p.H; }
            int turned = 0;
            foreach (Spot p in l) if (p.Turned) turned++;
            cost = on * 10.0 + area / (W * H) + 0.5 * top / H + 0.001 * turned;
            return l;
        }

        static string F(double v) { return Math.Round(v, 3).ToString("0.###", Inv); }

        static void Path(StringBuilder sb, List<Vec2> r, Mat4 at, double h)
        {
            for (int i = 0; i < r.Count; i++) { Vec3 p = at.Apply(new Vec3(r[i].X, r[i].Y, 0)); sb.Append(i == 0 ? "M" : "L").Append(F(p.X)).Append(',').Append(F(h - p.Y)).Append(' '); }
            sb.Append("Z");
        }

        static string Esc(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace("\"", "&quot;"); }

        static void Svg(Sheet s, string path)
        {
            StringBuilder sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"" + F(s.W) + "mm\" height=\"" + F(s.H) + "mm\" viewBox=\"0 0 " + F(s.W) + " " + F(s.H) + "\">\n<title>" + Esc(s.Of) + "</title>\n");
            for (int i = 0; i < s.Parts.Count; i++)
            {
                Cut c = s.Parts[i].Key;
                sb.Append("<g id=\"").Append(Esc(Regex.Replace(s.Names[i], @"[^\p{L}\p{N}]+", "_"))).Append("\"><title>").Append(Esc(s.Names[i])).Append("</title>\n");
                if (c.Mark != null)
                {
                    sb.Append("<path fill=\"#0000ff\" fill-rule=\"evenodd\" stroke=\"none\" d=\"");
                    foreach (List<Vec2> r in c.Mark.Rings) { Path(sb, r, s.Parts[i].Value, s.H); sb.Append(' '); }
                    sb.Append("\"/>\n");
                }
                List<List<Vec2>> rings = new List<List<Vec2>>(c.Cutter.Rings);
                rings.Sort(delegate(List<Vec2> a, List<Vec2> b) { return (Shape2D.SignedArea(a) > 0).CompareTo(Shape2D.SignedArea(b) > 0); });
                foreach (List<Vec2> r in rings) { sb.Append("<path fill=\"none\" stroke=\"#ff0000\" stroke-width=\"0.1\" d=\""); Path(sb, r, s.Parts[i].Value, s.H); sb.Append("\"/>\n"); }
                sb.Append("</g>\n");
            }
            sb.Append("</svg>\n");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        static void Dxf(Sheet s, string path)
        {
            StringBuilder sb = new StringBuilder();
            Action<int, string> g = delegate(int code, string value) { sb.Append(code).Append("\r\n").Append(value).Append("\r\n"); };
            g(0, "SECTION"); g(2, "HEADER"); g(9, "$ACADVER"); g(1, "AC1009"); g(9, "$INSUNITS"); g(70, "4"); g(0, "ENDSEC");
            g(0, "SECTION"); g(2, "TABLES"); g(0, "TABLE"); g(2, "LAYER"); g(70, "2");
            foreach (string[] l in new[] { new[] { "CUT", "1" }, new[] { "ENGRAVE", "5" } }) { g(0, "LAYER"); g(2, l[0]); g(70, "0"); g(62, l[1]); g(6, "CONTINUOUS"); }
            g(0, "ENDTAB"); g(0, "ENDSEC");
            g(0, "SECTION"); g(2, "ENTITIES");
            foreach (KeyValuePair<Cut, Mat4> p in s.Parts)
                foreach (Shape2D shape in new[] { p.Key.Mark, p.Key.Cutter })
                {
                    if (shape == null) continue;
                    string layer = shape == p.Key.Cutter ? "CUT" : "ENGRAVE";
                    foreach (List<Vec2> r in shape.Rings)
                    {
                        g(0, "POLYLINE"); g(8, layer); g(66, "1"); g(10, "0"); g(20, "0"); g(30, "0"); g(70, "1");
                        foreach (Vec2 v in r) { Vec3 q = p.Value.Apply(new Vec3(v.X, v.Y, 0)); g(0, "VERTEX"); g(8, layer); g(10, F(q.X)); g(20, F(q.Y)); g(30, "0"); }
                        g(0, "SEQEND"); g(8, layer);
                    }
                }
            g(0, "ENDSEC"); g(0, "EOF");
            File.WriteAllText(path, sb.ToString(), new ASCIIEncoding());
        }

        public List<string> Files(string stem)
        {
            List<string> l = new List<string>();
            List<string> kinds = new List<string>();
            foreach (Sheet s in Sheets) if (!kinds.Contains(s.Of)) kinds.Add(s.Of);
            foreach (string of in kinds)
            {
                List<Sheet> on = Sheets.FindAll(delegate(Sheet s) { return s.Of == of; });
                for (int i = 0; i < on.Count; i++)
                    foreach (string ext in new[] { ".svg", ".dxf" })
                        l.Add(stem + "-cut" + (kinds.Count > 1 ? (kinds.IndexOf(of) + 1).ToString(Inv) : "") + (on.Count > 1 ? "-sheet" + (i + 1) : "") + ext);
            }
            return l;
        }

        public void Save(List<string> files)
        {
            List<string> kinds = new List<string>();
            foreach (Sheet s in Sheets) if (!kinds.Contains(s.Of)) kinds.Add(s.Of);
            int at = 0;
            foreach (string of in kinds)
                foreach (Sheet s in Sheets) if (s.Of == of) { Svg(s, files[at++]); Dxf(s, files[at++]); }
        }

        static string Kg(double cm3, string of)
        {
            double d = Density(of), kg = cm3 * d / 1000;
            return d <= 0 ? "" : ", about " + (kg < 1 ? Math.Round(kg * 1000).ToString("0", Inv) + " g" : kg.ToString(kg < 10 ? "0.0" : "0", Inv) + " kg");
        }

        public string Report()
        {
            StringBuilder sb = new StringBuilder();
            List<string> kinds = new List<string>();
            foreach (Cut c in Cuts) if (!kinds.Contains(c.Of)) kinds.Add(c.Of);
            foreach (string of in kinds)
            {
                List<Cut> l = Cuts.FindAll(delegate(Cut c) { return c.Of == of; });
                sb.Append(sb.Length > 0 ? "\n" : "").Append("Cut from ").Append(of).Append(" (length x width):");
                string plan = "";
                double volume = 0, area = 0, slack;
                int sized = Nominal(of, out slack).Length;
                Dictionary<double, double> run = new Dictionary<double, double>();
                foreach (Cut c in l)
                {
                    volume += c.Volume * c.Count;
                    area += c.Long * c.Wide * c.Count;
                    double w = Math.Round(c.Wide), had;
                    run.TryGetValue(w, out had);
                    run[w] = had + c.Count * (c.Long + 3);
                    bool each = c.Count > 1 && c.Names.Count == c.Count;
                    sb.Append("\n- ").Append(c.Count > 1 && !each ? c.Count + " x " : "").Append(c.Name).Append(": ").Append(Mm(c.Long)).Append(c.Round ? " mm long, " + Mm(c.Wide) + " mm round" : " x " + Mm(c.Wide) + (sized == 0 ? " x " + Mm(c.Thick) : "") + " mm").Append(each ? " each" : "");
                    int holes = 0;
                    foreach (List<Vec2> r in c.Line.Rings) if (Shape2D.SignedArea(r) < 0) holes++;
                    if (c.Even && !c.Plain && !c.Round) sb.Append(c.Box ? holes == 0 ? "" : ", " + holes + (holes == 1 ? " opening" : " openings") : ", shaped" + (holes > 0 ? ", " + holes + (holes == 1 ? " opening" : " openings") : ""));
                    if (c.Mark != null) sb.Append(", engraved or milled ").Append(Mm(c.Pocket)).Append(" mm deep");
                    if (c.Slants.Count > 0) sb.Append(", edges slanted by ").Append(Degrees(c));
                }
                if (Bar.IsMatch(of) && !Beam.IsMatch(of))
                {
                    List<string> need = new List<string>();
                    List<double> widths = new List<double>(run.Keys);
                    widths.Sort();
                    widths.Reverse();
                    foreach (double w in widths) need.Add((run[w] / 1000).ToString("0.0#", Inv) + " m" + (l.TrueForAll(delegate(Cut c) { return c.Round; }) ? "" : " of " + Mm(w) + " mm wide"));
                    sb.Append("\n  Together ").Append(string.Join(", ", need.ToArray()));
                    plan = Lengths(l, of);
                }
                else sb.Append("\n  Together ").Append((area / 1e6).ToString(area < 1e5 ? "0.000" : "0.00", Inv)).Append(" m2");
                sb.Append(Kg(volume / 1000, of)).Append('.').Append(plan);
                List<Sheet> on = Sheets.FindAll(delegate(Sheet s) { return s.Of == of; });
                if (on.Count > 0 && Beam.IsMatch(of))
                {
                    sb.Append(" Laid out on ").Append(on.Count == 1 ? "one sheet of " : on.Count + " sheets of ").Append(Mm(on[0].W)).Append(" x ").Append(Mm(on[0].H)).Append(" mm").Append(on.Count == 1 ? "" : " (" + string.Join("; ", on.ConvertAll(delegate(Sheet s) { return "sheet " + (on.IndexOf(s) + 1) + ": " + string.Join(", ", s.Names.ToArray()); }).ToArray()) + ")").Append(", red lines cut").Append(on.Exists(delegate(Sheet s) { return s.Parts.Exists(delegate(KeyValuePair<Cut, Mat4> p) { return p.Key.Mark != null; }); }) ? ", blue areas engrave" : "");
                    sb.Append(Burn.IsMatch(of) ? "; the lines stand half a kerf outside, so the parts come out at their exact size." : "; the lines are at the exact size, so with the 0.1 to 0.2 mm a laser burns away the parts come out that much smaller and slots wider. Say kerf 0.15 in of to make up for it.");
                }
            }
            if (Buy.Count > 0) sb.Append(sb.Length > 0 ? "\n" : "").Append("To buy: ").Append(string.Join(", ", Buy.ConvertAll(delegate(KeyValuePair<string, int> b) { return b.Value + " x " + b.Key; }).ToArray())).Append('.');
            return sb.ToString();
        }

        static readonly Regex Metres = new Regex(@"(?<![\d.,])(\d(?:[.,]\d+)?)\s*m\b(?!\s*[²2])", RegexOptions.IgnoreCase);

        static string Lengths(List<Cut> l, string of)
        {
            const double Saw = 3;
            Match m = Metres.Match(of);
            double board = m.Success ? Num(m.Groups[1].Value) * 1000 : 3000;
            StringBuilder sb = new StringBuilder();
            List<double> widths = new List<double>();
            foreach (Cut c in l) { double w = Math.Round(c.Wide); if (!widths.Contains(w)) widths.Add(w); if (c.Long > board && !m.Success) board = Math.Ceiling(c.Long / 600) * 600; }
            foreach (double w in widths)
            {
                List<double> each = new List<double>();
                foreach (Cut c in l) if (Math.Round(c.Wide) == w) for (int i = 0; i < c.Count; i++) each.Add(c.Long);
                each.Sort();
                each.Reverse();
                if (each.Count == 0 || each[0] > board || each.Count > 80) return "";
                List<List<double>> boards = new List<List<double>>();
                foreach (double e in each)
                {
                    List<double> into = null;
                    double least = double.MaxValue;
                    foreach (List<double> b in boards)
                    {
                        double rest = board - e;
                        foreach (double v in b) rest -= v + Saw;
                        if (rest >= -1e-6 && rest < least) { least = rest; into = b; }
                    }
                    if (into == null) boards.Add(into = new List<double>());
                    into.Add(e);
                }
                Dictionary<string, int> same = new Dictionary<string, int>();
                List<string> order = new List<string>();
                foreach (List<double> b in boards)
                {
                    List<string> run = new List<string>();
                    for (int i = 0; i < b.Count; ) { int k = i; while (k < b.Count && Math.Abs(b[k] - b[i]) < 0.05) k++; run.Add((k - i > 1 ? (k - i) + " x " : "") + Mm(b[i])); i = k; }
                    string says = string.Join(" + ", run.ToArray());
                    int had;
                    same.TryGetValue(says, out had);
                    if (had == 0) order.Add(says);
                    same[says] = had + 1;
                }
                sb.Append(" Enough: ").Append(boards.Count).Append(boards.Count == 1 ? " board" : " boards").Append(" of ").Append((board / 1000).ToString("0.##", Inv)).Append(" m").Append(widths.Count > 1 ? ", " + Mm(w) + " mm wide" : "").Append(", sawn into ");
                sb.Append(string.Join("; ", order.ConvertAll(delegate(string o) { return o + (same[o] > 1 ? " (" + same[o] + " times)" : ""); }).ToArray())).Append('.');
            }
            return sb.ToString();
        }

        static bool Drilled(List<Vec2> r, out Vec2 at, out double d)
        {
            double a = Math.Abs(Shape2D.SignedArea(r)), l = 0;
            Vec2 lo = r[0], hi = r[0];
            for (int i = 0; i < r.Count; i++)
            {
                Vec2 p = r[i], q = r[(i + 1) % r.Count];
                l += (q - p).Length;
                lo = new Vec2(Math.Min(lo.X, p.X), Math.Min(lo.Y, p.Y));
                hi = new Vec2(Math.Max(hi.X, p.X), Math.Max(hi.Y, p.Y));
            }
            at = (lo + hi) * 0.5;
            d = Math.Max(hi.X - lo.X, hi.Y - lo.Y);
            return r.Count >= 8 && 4 * Math.PI * a / (l * l) > 0.93;
        }

        public Bitmap Picture()
        {
            List<Cut> l = Cuts.FindAll(delegate(Cut c) { return !c.Round && !c.Line.IsEmpty; });
            if (!l.Exists(delegate(Cut c) { return !c.Plain || c.Screws.Count > 0; })) return null;
            if (l.Count > 16) l = l.GetRange(0, 16);
            int cols = l.Count == 1 ? 1 : l.Count <= 4 ? 2 : 3, rows = (l.Count + cols - 1) / cols, cw = cols == 1 ? 1300 : cols == 2 ? 900 : 700, ch = cw * 62 / 100;
            Bitmap b = new Bitmap(cols * cw, rows * ch, PixelFormat.Format24bppRgb);
            b.SetResolution(96, 96);
            Color ink = Color.FromArgb(32, 38, 46), soft = Color.FromArgb(112, 120, 131), wood = Color.FromArgb(236, 239, 242), rule = Color.FromArgb(222, 226, 231), size = Color.FromArgb(190, 62, 34);
            using (Graphics g = Graphics.FromImage(b))
            using (Font title = new Font("Segoe UI", 19, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font plain = new Font("Segoe UI", 16, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Font small = new Font("Segoe UI", 13.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush inkB = new SolidBrush(ink))
            using (SolidBrush softB = new SolidBrush(soft))
            using (SolidBrush sizeB = new SolidBrush(size))
            using (Pen edge = new Pen(ink, 2))
            using (Pen thin = new Pen(soft, 1))
            using (Pen rulePen = new Pen(rule, 1))
            using (Pen dim = new Pen(size, 1.3f))
            {
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for (int k = 0; k < l.Count; k++)
                {
                    Cut c = l[k];
                    int X = k % cols * cw, Y = k / cols * ch;
                    if (k % cols > 0) g.DrawLine(rulePen, X, Y, X, Y + ch);
                    if (k / cols > 0) g.DrawLine(rulePen, X, Y, X + cw, Y);
                    g.DrawString((c.Count > 1 ? c.Count + " x " : "") + c.Name, title, inkB, X + 22, Y + 16);
                    g.DrawString(c.Of + (c.Mark != null ? ", " + Mm(c.Pocket) + " mm deep where shaded" : "") + (c.Slants.Count > 0 ? ", edges slanted by " + Degrees(c) : ""), small, softB, new RectangleF(X + 23, Y + 42, cw - 40, 20), new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter });
                    double s = Math.Min((cw - 150.0) / c.Long, (ch - 170.0) / c.Wide), ox = X + 86 + (cw - 150 - c.Long * s) / 2, oy = Y + 84 + (ch - 170 - c.Wide * s) / 2 + c.Wide * s;
                    Func<Vec2, PointF> at = delegate(Vec2 p) { return new PointF((float)(ox + p.X * s), (float)(oy - p.Y * s)); };
                    using (GraphicsPath path = new GraphicsPath(FillMode.Alternate))
                    using (SolidBrush fill = new SolidBrush(wood))
                    {
                        foreach (List<Vec2> r in c.Line.Rings) path.AddPolygon(r.ConvertAll(delegate(Vec2 p) { return at(p); }).ToArray());
                        g.FillPath(fill, path);
                        g.DrawPath(edge, path);
                    }
                    if (c.Mark != null)
                        using (GraphicsPath path = new GraphicsPath(FillMode.Alternate))
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(190, 199, 209)))
                        {
                            foreach (List<Vec2> r in c.Mark.Rings) path.AddPolygon(r.ConvertAll(delegate(Vec2 p) { return at(p); }).ToArray());
                            g.FillPath(fill, path);
                        }
                    float x0 = (float)ox, x1 = (float)(ox + c.Long * s), y1 = (float)oy, y0 = (float)(oy - c.Wide * s);
                    g.DrawLine(dim, x0, y1 + 30, x1, y1 + 30);
                    g.DrawLine(dim, x0, y1 + 22, x0, y1 + 38);
                    g.DrawLine(dim, x1, y1 + 22, x1, y1 + 38);
                    Label(g, Mm(c.Long), plain, sizeB, (x0 + x1) / 2, y1 + 30, false);
                    g.DrawLine(dim, x0 - 30, y0, x0 - 30, y1);
                    g.DrawLine(dim, x0 - 38, y0, x0 - 22, y0);
                    g.DrawLine(dim, x0 - 38, y1, x0 - 22, y1);
                    Label(g, Mm(c.Wide), plain, sizeB, x0 - 30, (y0 + y1) / 2, true);
                    int told = 0;
                    List<RectangleF> taken = new List<RectangleF>();
                    foreach (List<Vec2> r in c.Line.Rings)
                    {
                        Vec2 mid0;
                        double wide0;
                        if (Shape2D.SignedArea(r) >= 0) continue;
                        Drilled(r, out mid0, out wide0);
                        PointF q0 = at(mid0);
                        taken.Add(new RectangleF(q0.X - (float)(wide0 * s / 2), q0.Y - (float)(wide0 * s / 2), (float)(wide0 * s), (float)(wide0 * s)));
                    }
                    foreach (List<Vec2> r in c.Line.Rings)
                    {
                        if (Shape2D.SignedArea(r) >= 0)
                        {
                            if (r.Count > 14 || r.Count == 4 && c.Plain) continue;
                            for (int i = 0; i < r.Count; i++)
                            {
                                Vec2 p = r[i], q = r[(i + 1) % r.Count], d = q - p;
                                if (d.Length * s < 46 || Math.Abs(d.Length - c.Long) < 0.3 && Math.Abs(d.Y) < 0.3 || Math.Abs(d.Length - c.Wide) < 0.3 && Math.Abs(d.X) < 0.3) continue;
                                Vec2 inward = new Vec2(-d.Y, d.X) * (1 / d.Length);
                                PointF mid = at((p + q) * 0.5);
                                Label(g, Mm(d.Length), small, softB, mid.X + (float)inward.X * 17, mid.Y - (float)inward.Y * 13, false);
                            }
                            continue;
                        }
                        Vec2 centre;
                        double wide;
                        bool drill = Drilled(r, out centre, out wide);
                        if (++told > 10) continue;
                        PointF o = at(centre);
                        string words;
                        if (drill) { g.DrawLine(thin, o.X - 9, o.Y, o.X + 9, o.Y); g.DrawLine(thin, o.X, o.Y - 9, o.X, o.Y + 9); words = Mm(wide) + " mm hole\n" + Mm(centre.X) + " across, " + Mm(centre.Y) + " up"; }
                        else
                        {
                            Vec2 lo = r[0], hi = r[0];
                            foreach (Vec2 p in r) { lo = new Vec2(Math.Min(lo.X, p.X), Math.Min(lo.Y, p.Y)); hi = new Vec2(Math.Max(hi.X, p.X), Math.Max(hi.Y, p.Y)); }
                            words = Mm(hi.X - lo.X) + " x " + Mm(hi.Y - lo.Y) + "\nfrom " + Mm(lo.X) + " across, " + Mm(lo.Y) + " up";
                        }
                        SizeF sz = g.MeasureString(words, small);
                        float half = (float)(wide * s / 2), tx = o.X + half + 6, ty = o.Y - sz.Height / 2;
                        PointF[] spots = { new PointF(tx, ty), new PointF(o.X - half - 6 - sz.Width, ty), new PointF(o.X - sz.Width / 2, o.Y + half + 5), new PointF(o.X - sz.Width / 2, o.Y - half - 5 - sz.Height) };
                        if (tx + sz.Width > x1 + 40) { tx = spots[1].X; ty = spots[1].Y; }
                        foreach (PointF p in spots)
                        {
                            RectangleF at0 = new RectangleF(p.X, p.Y, sz.Width, sz.Height);
                            if (p.X < x0 - 4 || p.X + sz.Width > x1 + 40 || p.Y < y0 || p.Y + sz.Height > y1 || taken.Exists(delegate(RectangleF t) { return t.IntersectsWith(at0); })) continue;
                            tx = p.X;
                            ty = p.Y;
                            break;
                        }
                        taken.Add(new RectangleF(tx, ty, sz.Width, sz.Height));
                        using (SolidBrush back = new SolidBrush(Color.FromArgb(225, wood))) g.FillRectangle(back, tx, ty, sz.Width, sz.Height);
                        g.DrawString(words, small, inkB, tx, ty);
                    }
                    told = 0;
                    foreach (Vec2 p in c.Screws)
                    {
                        if (c.Line.Rings.Exists(delegate(List<Vec2> r) { return Shape2D.SignedArea(r) < 0 && Shape2D.Inside(r, p); }) || ++told > 12) continue;
                        PointF o = at(p);
                        g.DrawLine(edge, o.X - 6, o.Y, o.X + 6, o.Y);
                        g.DrawLine(edge, o.X, o.Y - 6, o.X, o.Y + 6);
                        string words = Mm(p.X) + " / " + Mm(p.Y);
                        SizeF sz = g.MeasureString(words, small);
                        g.DrawString(words, small, inkB, o.X + 8 + sz.Width > x1 ? o.X - 8 - sz.Width : o.X + 8, o.Y - sz.Height / 2);
                    }
                    if (told > 0) g.DrawString("Crosses: screws, measured from the lower left corner", small, softB, x0, y1 + 46);
                }
            }
            return b;
        }

        static void Label(Graphics g, string text, Font f, Brush ink, float x, float y, bool up)
        {
            SizeF s = g.MeasureString(text, f);
            GraphicsState was = g.Save();
            g.TranslateTransform(x, y);
            if (up) g.RotateTransform(-90);
            using (SolidBrush back = new SolidBrush(Color.FromArgb(235, 255, 255, 255))) g.FillRectangle(back, -s.Width / 2, -s.Height / 2 + 2, s.Width, s.Height - 4);
            g.DrawString(text, f, ink, -s.Width / 2, -s.Height / 2);
            g.Restore(was);
        }
    }
}
