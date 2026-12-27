using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    public sealed class PartBody
    {
        public string Name;
        public Solid Solid;
        public Mesh Mesh;
        public bool Ghost;
        public int Tint;
        public string From, Bought, Kin;
        public bool Printed { get { return !Ghost && From == null && Bought == null; } }
        MeshIndex index;

        public static readonly int[] Tints = { 0x35A867, 0xE0A042, 0x5B8DEF, 0xA57BDB, 0x35B3B0, 0xD9708A, 0xB59B6A, 0x7F8FA6 };

        internal MeshIndex Index { get { return index ?? (index = new MeshIndex(Mesh)); } }

        public static string At(List<PartBody> bodies, Vec3 p)
        {
            foreach (PartBody b in bodies)
            {
                if (b.Ghost) continue;
                Box3 x = b.Index.Bounds;
                if (p.X < x.Min.X - 0.02 || p.X > x.Max.X + 0.02 || p.Y < x.Min.Y - 0.02 || p.Y > x.Max.Y + 0.02 || p.Z < x.Min.Z - 0.02 || p.Z > x.Max.Z + 0.02) continue;
                foreach (Vec3 v in b.Mesh.Vertices) if ((v - p).Length < 0.02) return b.Name;
            }
            return null;
        }

        public static int TintOf(int id, List<string> names, List<string> ghosts)
        {
            if (id > 0 && id <= names.Count && ghosts.Contains(names[id - 1])) return unchecked((int)0xFFA8B0BA);
            int k = 0;
            for (int i = 1; i <= names.Count && i != id; i++) if (!ghosts.Contains(names[i - 1])) k++;
            return k == 0 ? 0 : Tints[k % Tints.Length] | unchecked((int)0xFF000000);
        }

        public static List<PartBody> Of(Solid solid, List<string> names, List<string> ghosts)
        {
            List<PartBody> r = new List<PartBody>();
            if (solid == null || solid.IsEmpty) return r;
            Dictionary<int, Solid> bodies = solid.Bodies();
            List<int> ids = new List<int>(bodies.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                PartBody b = new PartBody { Name = id > 0 && id <= names.Count ? names[id - 1] : "the rest", Solid = bodies[id], Tint = TintOf(id, names, ghosts) };
                b.Ghost = ghosts.Contains(b.Name);
                b.Mesh = b.Solid.ToMesh();
                if (b.Mesh.Triangles.Count == 0) continue;
                if (id == 0) r.Add(b); else r.Insert(r.Count > 0 && r[r.Count - 1].Name == "the rest" ? r.Count - 1 : r.Count, b);
            }
            return r;
        }

        public static List<PartBody> Copies(List<PartBody> bodies)
        {
            List<PartBody> r = new List<PartBody>();
            foreach (PartBody b in bodies)
            {
                List<Mesh> l = b.Printed ? Stock.Split(b.Mesh) : null;
                bool alike = l != null && l.Count > 1 && l.Count <= 40;
                if (alike)
                {
                    Vec3 s = l[0].Bounds.Size;
                    double[] first = { s.X, s.Y, s.Z };
                    double v = Math.Abs(l[0].Volume);
                    Array.Sort(first);
                    foreach (Mesh m in l)
                    {
                        Vec3 z = m.Bounds.Size;
                        double[] d = { z.X, z.Y, z.Z };
                        Array.Sort(d);
                        for (int k = 0; k < 3; k++) alike &= Math.Abs(d[k] - first[k]) < 0.02 * first[k] + 0.05;
                        alike &= m.Volume > 0 && Math.Abs(m.Volume - v) < 0.02 * v;
                    }
                }
                if (!alike) { r.Add(b); continue; }
                for (int i = 0; i < l.Count; i++) r.Add(new PartBody { Name = b.Name + " " + (i + 1).ToString(CultureInfo.InvariantCulture), Kin = b.Name, Solid = Solid.FromMesh(l[i]), Mesh = l[i], Tint = b.Tint });
            }
            return r;
        }

        internal static double Overlap(Solid a, Solid b, out Vec3 at)
        {
            at = new Vec3(0, 0, 0);
            Mesh m = a.Intersection(b).ToMesh();
            if (m.Triangles.Count == 0) return 0;
            at = (m.Bounds.Min + m.Bounds.Max) / 2;
            if (!new MeshIndex(m).Contains(at))
            {
                Vec3 mid = at;
                double best = double.MaxValue;
                foreach (Vec3 v in m.Vertices) if ((v - mid).Length < best) { best = (v - mid).Length; at = v; }
            }
            return Math.Max(0, m.Volume);
        }

        public static string Report(List<PartBody> bodies, List<string> names, Plate plate, List<string> faults)
        {
            StringBuilder s = new StringBuilder("Parts:\n");
            foreach (string n in names)
                if (!bodies.Exists(delegate(PartBody b) { return b.Name == n || b.Kin == n; })) s.Append("- ").Append(n).Append(": nothing left of it, it is cut away completely\n");
            int made = bodies.FindAll(delegate(PartBody b) { return b.From != null; }).Count;
            foreach (PartBody b in bodies)
            {
                if (b.Bought != null && !b.Ghost || b.From != null && made > 14) continue;
                if (b.From != null && !b.Ghost)
                {
                    Box3 at = b.Mesh.Bounds;
                    int many = b.Mesh.Parts;
                    s.Append("- ").Append(b.Name).Append(many > 1 ? " (" + many + " pieces)" : "").Append(": x ").Append(ModelCheck.Mm(at.Min.X)).Append(" to ").Append(ModelCheck.Mm(at.Max.X)).Append(", y ").Append(ModelCheck.Mm(at.Min.Y)).Append(" to ").Append(ModelCheck.Mm(at.Max.Y)).Append(", z ").Append(ModelCheck.Mm(at.Min.Z)).Append(" to ").Append(ModelCheck.Mm(at.Max.Z)).Append('\n');
                    continue;
                }
                Box3 x = b.Mesh.Bounds;
                Vec3 sz = x.Size;
                double v = b.Mesh.Volume;
                List<PartBody> kin = b.Kin == null ? null : bodies.FindAll(delegate(PartBody o) { return o.Kin == b.Kin; });
                if (kin != null && kin[0] != b) continue;
                s.Append("- ").Append(kin != null ? b.Kin + " (" + kin.Count + " alike; this is the first)" : b.Name).Append(": ").Append(ModelCheck.Mm(sz.X)).Append(" x ").Append(ModelCheck.Mm(sz.Y)).Append(" x ").Append(ModelCheck.Mm(sz.Z))
                 .Append(" mm, ").Append(Cubic(v)).Append(", x ").Append(ModelCheck.Mm(x.Min.X)).Append(" to ").Append(ModelCheck.Mm(x.Max.X))
                 .Append(", y ").Append(ModelCheck.Mm(x.Min.Y)).Append(" to ").Append(ModelCheck.Mm(x.Max.Y))
                 .Append(", z ").Append(ModelCheck.Mm(x.Min.Z)).Append(" to ").Append(ModelCheck.Mm(x.Max.Z));
                if (b.Ghost) s.Append("; only there to check the fit, not printed");
                else if (plate != null) s.Append("; ").Append(plate.Says(b));
                s.Append('\n');
            }
            const double far = 10;
            List<KeyValuePair<double, string>> pairs = new List<KeyValuePair<double, string>>();
            for (int i = 0; i < bodies.Count; i++)
                for (int j = i + 1; j < bodies.Count; j++)
                {
                    PartBody a = bodies[i], b = bodies[j];
                    if (!a.Mesh.Bounds.Overlaps(b.Mesh.Bounds, far) || a.Bought != null && !a.Ghost || b.Bought != null && !b.Ghost) continue;
                    bool cut = (a.From != null || b.From != null) && !a.Ghost && !b.Ghost;
                    Vec3 pa, pb, at;
                    double over = a.Mesh.Bounds.Overlaps(b.Mesh.Bounds, 0) ? Overlap(a.Solid, b.Solid, out at) : Zero(out at);
                    if (over > 8 && plate != null && !a.Ghost && !b.Ghost)
                        plate.Faults.Add(a.Name + " and " + b.Name + " run into each other by " + Cubic(over) + " near " + ModelCheck.P(at) + ", so they can't be put together: leave 0.2 to 0.4 mm of room");
                    if (cut)
                    {
                        if (over > 8) faults.Add(a.Name + " and " + b.Name + " run into each other by " + Cubic(over) + " near " + ModelCheck.P(at) + ": shorten one of them or cut a notch");
                        else if (over < 0.01) { double gap = TriDist.Min(a.Index, b.Index, out pa, out pb); if (gap > 0.05 && gap < 4) pairs.Add(new KeyValuePair<double, string>(gap, a.Name + " and " + b.Name + " are " + ModelCheck.Mm(gap) + " mm apart at the closest, near " + ModelCheck.P(pa))); }
                        continue;
                    }
                    if (over > 0.01) { pairs.Add(new KeyValuePair<double, string>(-over, a.Name + " and " + b.Name + " overlap by " + Cubic(over) + " near " + ModelCheck.P(at))); continue; }
                    double d = TriDist.Min(a.Index, b.Index, out pa, out pb);
                    if (d > far) continue;
                    pairs.Add(new KeyValuePair<double, string>(d, a.Name + " and " + b.Name + (d < 0.002 ? " touch near " : " are " + ModelCheck.Mm(d) + " mm apart at the closest, near ") + ModelCheck.P(pa)));
                }
            if (pairs.Count == 0) return s.ToString().TrimEnd();
            pairs.Sort(delegate(KeyValuePair<double, string> p, KeyValuePair<double, string> q) { return p.Key.CompareTo(q.Key); });
            s.Append(plate == null && made > 0 ? "How they fit:\n" : "How they fit (an overlap is fine inside one printed piece; parts printed separately need a gap, about 0.2 mm for a snug fit and 0.3 to 0.4 mm to move freely):\n");
            for (int i = 0; i < pairs.Count && i < 14; i++) s.Append("- ").Append(pairs[i].Value).Append('\n');
            if (pairs.Count > 14) s.Append("- and ").Append(pairs.Count - 14).Append(" more pairs\n");
            return s.ToString().TrimEnd();
        }

        static double Zero(out Vec3 at) { at = new Vec3(0, 0, 0); return 0; }

        internal static string Cubic(double v) { return v >= 1000 ? (v / 1000).ToString("0.##", CultureInfo.InvariantCulture) + " cm3" : v.ToString(v < 10 ? "0.##" : "0", CultureInfo.InvariantCulture) + " mm3"; }
    }

    public sealed class Plate
    {
        sealed class Item
        {
            public PartBody Body;
            public Mesh Flat;
            public int Down;
            public double Over, Bed;
        }

        public readonly List<string> Faults = new List<string>();
        readonly List<Item> items = new List<Item>();
        public List<Mesh> Meshes { get { return items.ConvertAll(delegate(Item i) { return i.Flat; }); } }
        public List<int> Tints { get { return items.ConvertAll(delegate(Item i) { return i.Body.Tint == 0 ? PartBody.Tints[0] : i.Body.Tint; }); } }
        public List<Mesh> Modelled { get { return items.ConvertAll(delegate(Item i) { return i.Body.Mesh; }); } }

        internal static readonly string[] Sides = { "bottom", "top", "front", "back", "left side", "right side" };

        public sealed class Sheet
        {
            public string Name;
            public Mesh Mesh;
            public List<string> Parts = new List<string>();
        }

        public bool Support;
        const double Bed = 220, Apart = 4;

        List<List<Item>> Kin()
        {
            List<List<Item>> l = new List<List<Item>>();
            foreach (Item i in items)
            {
                Vec3 s = i.Flat.Bounds.Size;
                double v = Math.Abs(i.Flat.Volume);
                List<Item> home = l.Find(delegate(List<Item> g)
                {
                    Vec3 r = g[0].Flat.Bounds.Size;
                    double loose = Stem(i.Body.Name).Length > 0 && Stem(i.Body.Name) == Stem(g[0].Body.Name) ? 0.2 : 0.03;
                    return g[0].Down == i.Down && Near(s.X, r.X, loose) && Near(s.Y, r.Y, loose) && Near(s.Z, r.Z, loose) && Math.Abs(v - Math.Abs(g[0].Flat.Volume)) < Math.Max(0.1, 2 * loose) * v;
                });
                if (home == null) l.Add(new List<Item> { i }); else home.Add(i);
            }
            return l;
        }

        static bool Near(double a, double b, double loose) { return Math.Abs(a - b) < Math.Max(0.6, loose * a); }

        static string Stem(string name)
        {
            string s = name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            return s.Length == name.Length ? "" : s;
        }

        static string Listed(List<string> names)
        {
            Match first = Regex.Match(names[0], @"^(.*?)(\d{1,4})$");
            bool row = names.Count > 2 && first.Success;
            for (int i = 1; i < names.Count && row; i++) row = names[i] == first.Groups[1].Value + (int.Parse(first.Groups[2].Value, CultureInfo.InvariantCulture) + i).ToString(CultureInfo.InvariantCulture);
            if (row) return names[0] + " to " + names[names.Count - 1];
            return names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
        }

        static string Many(string s)
        {
            if (Regex.IsMatch(s, "(?:x|z|ch|sh|ss)$", RegexOptions.IgnoreCase)) return s + "es";
            if (Regex.IsMatch(s, "[^aeiou]y$", RegexOptions.IgnoreCase)) return s.Substring(0, s.Length - 1) + "ies";
            if (Regex.IsMatch(s, "(?:l|a)f$", RegexOptions.IgnoreCase)) return s.Substring(0, s.Length - 1) + "ves";
            return s.EndsWith("s", StringComparison.OrdinalIgnoreCase) ? s : s + "s";
        }

        string Title(List<string> names)
        {
            if (names.Count == 1) return names[0];
            string head = names[0], tail = names[0];
            foreach (string n in names)
            {
                int a = 0, b = 0;
                while (a < head.Length && a < n.Length && head[a] == n[a]) a++;
                while (b < tail.Length && b < n.Length && tail[tail.Length - 1 - b] == n[n.Length - 1 - b]) b++;
                head = head.Substring(0, a);
                tail = tail.Substring(tail.Length - b);
            }
            head = head.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').Trim('_', '-', ' ', '.');
            tail = tail.Trim('_', '-', ' ', '.');
            string s = head.Length >= 3 ? Many(head) : tail.Length >= 3 && !char.IsDigit(tail[0]) ? Many(tail) : names.Count < 4 ? string.Join("-", names.ToArray()) : "parts";
            return items.Exists(delegate(Item i) { return string.Equals(i.Body.Name, s, StringComparison.OrdinalIgnoreCase); }) ? s + "-set" : s;
        }

        List<Sheet> sheets;

        public List<Sheet> Sheets
        {
            get
            {
                if (sheets != null) return sheets;
                sheets = new List<Sheet>();
                foreach (List<Item> g in Kin())
                {
                    double w = 0, d = 0;
                    foreach (Item i in g) { Vec3 s = i.Flat.Bounds.Size; w = Math.Max(w, s.X); d = Math.Max(d, s.Y); }
                    int room = Math.Max(1, (int)((Bed + Apart) / (w + Apart))) * Math.Max(1, (int)((Bed + Apart) / (d + Apart)));
                    if (w > Bed || d > Bed) room = 1;
                    string title = Title(g.ConvertAll(delegate(Item i) { return i.Body.Name; }));
                    for (int from = 0, k = 1; from < g.Count; from += room, k++)
                    {
                        List<Item> on = g.GetRange(from, Math.Min(room, g.Count - from));
                        Sheet s = new Sheet { Name = on.Count == 1 ? on[0].Body.Name : g.Count > room ? title + "-" + k.ToString(CultureInfo.InvariantCulture) : title };
                        foreach (Item i in on) s.Parts.Add(i.Body.Name);
                        if (on.Count == 1)
                        {
                            s.Mesh = Settled(on[0].Flat);
                            s.Mesh.Side = on[0].Down;
                        }
                        else s.Mesh = Row(on, w, d);
                        string plain = s.Name;
                        for (int n = 2; sheets.Exists(delegate(Sheet x) { return string.Equals(x.Name, s.Name, StringComparison.OrdinalIgnoreCase); }); n++) s.Name = plain + "-" + n.ToString(CultureInfo.InvariantCulture);
                        sheets.Add(s);
                    }
                }
                return sheets;
            }
        }

        static Mesh Row(List<Item> on, double w, double d)
        {
            int cols = 1;
            double least = double.MaxValue;
            for (int c = 1; c <= on.Count; c++)
            {
                int rows = (on.Count + c - 1) / c;
                double wide = c * (w + Apart) - Apart, deep = rows * (d + Apart) - Apart, cost = Math.Max(wide, deep) + (wide > Bed || deep > Bed ? 1e6 : 0);
                if (cost < least - 1e-6) { least = cost; cols = c; }
            }
            Mesh all = new Mesh();
            for (int k = 0; k < on.Count; k++)
            {
                Mesh one = Settled(on[k].Flat);
                Vec3 to = new Vec3((k % cols) * (w + Apart), -(k / cols) * (d + Apart), 0);
                int from = all.Vertices.Count;
                foreach (Vec3 v in one.Vertices) all.Vertices.Add(v + to);
                foreach (int[] t in one.Triangles) all.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from });
                all.Colors.AddRange(one.Colors);
            }
            return Settled(all);
        }

        public string Told
        {
            get
            {
                List<string> l = new List<string>();
                foreach (Sheet s in Sheets) if (s.Parts.Count > 1) l.Add(s.Name + " holds " + Listed(s.Parts) + " side by side, because they are alike, " + ModelCheck.Mm(Math.Ceiling(s.Mesh.Bounds.Size.X)) + " x " + ModelCheck.Mm(Math.Ceiling(s.Mesh.Bounds.Size.Y)) + " mm in all");
                return l.Count == 0 ? "" : "; " + string.Join("; ", l.ToArray());
            }
        }

        static Mesh Settled(Mesh m)
        {
            Box3 b = m.Bounds;
            return Turned(m, Mat4.Translate(-b.Center.X, -b.Center.Y, -b.Min.Z), 0);
        }

        static double[] Turn(int side)
        {
            Vec3 up = -ModelCheck.Down(side), u = Math.Abs(up.X) > 0.5 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0), w = up.Cross(u);
            return new[] { u.X, u.Y, u.Z, 0, w.X, w.Y, w.Z, 0, up.X, up.Y, up.Z, 0 };
        }

        public static Mesh Laid(Mesh m, int side)
        {
            Mesh r = Settled(Turned(m, new Mat4(Turn(side)), 0));
            r.Side = side;
            return r;
        }

        public static Mesh Stood(Mesh m)
        {
            double[] t = Turn(m.Side);
            return m.Side == 0 ? m : Turned(m, new Mat4(new[] { t[0], t[4], t[8], 0, t[1], t[5], t[9], 0, t[2], t[6], t[10], 0 }), 0);
        }

        public List<string> Names { get { return items.ConvertAll(delegate(Item i) { return i.Body.Name; }); } }
        public double Tall { get { double t = 0; foreach (Item i in items) t = Math.Max(t, i.Flat.Bounds.Size.Z); return t; } }
        public Mesh All;

        const double Gap = 8, Wide = 240;

        public static Plate Of(List<PartBody> bodies)
        {
            Plate p = new Plate();
            foreach (PartBody b in bodies)
            {
                if (!b.Printed) continue;
                double[] bed, over;
                Item i = new Item { Body = b, Down = ModelCheck.BestDown(b.Index, out bed, out over) };
                Item twin = p.items.Find(delegate(Item other)
                {
                    Vec3 s = b.Mesh.Bounds.Size, t = other.Body.Mesh.Bounds.Size;
                    return Near(s.X, t.X, 0.03) && Near(s.Y, t.Y, 0.03) && Near(s.Z, t.Z, 0.03) && Math.Abs(Math.Abs(b.Mesh.Volume) - Math.Abs(other.Body.Mesh.Volume)) < 0.1 * Math.Abs(b.Mesh.Volume);
                });
                if (twin != null && bed[twin.Down] >= 1) i.Down = twin.Down;
                i.Over = over[i.Down];
                i.Bed = bed[i.Down];
                i.Flat = Turned(b.Mesh, new Mat4(Turn(i.Down)), b.Tint);
                p.items.Add(i);
            }
            foreach (List<Item> g in p.Kin()) p.Judge(g);
            List<Item> order = new List<Item>(p.items);
            order.Sort(delegate(Item a, Item b) { return b.Flat.Bounds.Size.Y.CompareTo(a.Flat.Bounds.Size.Y); });
            double limit = Wide, x = 0, y = 0, deep = 0;
            foreach (Item i in order) limit = Math.Max(limit, i.Flat.Bounds.Size.X);
            Dictionary<Item, Vec3> at = new Dictionary<Item, Vec3>();
            foreach (Item i in order)
            {
                Box3 b = i.Flat.Bounds;
                if (x > 0 && x + b.Size.X > limit) { x = 0; y -= deep + Gap; deep = 0; }
                at[i] = new Vec3(x - b.Min.X, y - b.Max.Y, -b.Min.Z);
                x += b.Size.X + Gap;
                deep = Math.Max(deep, b.Size.Y);
            }
            p.All = new Mesh();
            Vec3 lo = new Vec3(double.MaxValue, double.MaxValue, 0), hi = -lo;
            foreach (Item i in order) { Box3 b = i.Flat.Bounds; lo = Vec3.Min(lo, b.Min + at[i]); hi = Vec3.Max(hi, b.Max + at[i]); }
            Vec3 mid = new Vec3((lo.X + hi.X) / 2, (lo.Y + hi.Y) / 2, 0);
            foreach (Item i in p.items)
            {
                Vec3 to = at[i] - mid;
                i.Flat = Turned(i.Flat, Mat4.Translate(to.X, to.Y, to.Z), i.Body.Tint);
                int from = p.All.Vertices.Count;
                p.All.Vertices.AddRange(i.Flat.Vertices);
                foreach (int[] t in i.Flat.Triangles) p.All.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from });
                p.All.Colors.AddRange(i.Flat.Colors);
            }
            return p;
        }

        void Judge(List<Item> g)
        {
            List<string> hang = new List<string>(), start = new List<string>();
            string hangs = null, floats = null;
            Item worst = null;
            foreach (Item i in g)
            {
                string h = ModelCheck.Hangs(i.Body.Index, i.Down), f = ModelCheck.Floats(ModelCheck.Aloft(i.Body.Index, i.Down));
                if (h != null) { hang.Add(i.Body.Name); hangs = hangs ?? h; }
                if (f != null) { start.Add(i.Body.Name); floats = floats ?? f; }
                if (worst == null && (h != null || f != null)) worst = i;
            }
            if (worst == null) return;
            int free;
            string way = ModelCheck.Instead(worst.Body.Index, worst.Down, g.Count > 1, out free);
            if (free >= 0)
            {
                foreach (Item i in g)
                {
                    double[] bed, over;
                    ModelCheck.BestDown(i.Body.Index, out bed, out over);
                    i.Down = free;
                    i.Over = over[free];
                    i.Bed = bed[free];
                    i.Flat = Turned(i.Body.Mesh, new Mat4(Turn(free)), i.Body.Tint);
                }
                return;
            }
            Support = true;
            if (hangs != null) Faults.Add(Listed(hang) + (hang.Count == 1 ? " needs" : " need") + " support to print, " + (hang.Count == 1 ? "" : "on " + hang[0] + " ") + hangs + ModelCheck.Steeper);
            if (floats != null) Faults.Add(Listed(start) + ", lying on " + (start.Count == 1 ? "its " : "their ") + Sides[g[0].Down] + (start.Count == 1 ? ", starts" : ", start") + " in mid-air " + (start.Count == 1 ? "" : "(positions of " + start[0] + ") ") + floats + ModelCheck.Grounded);
            if (way != null) Faults.Add(Listed(g.ConvertAll(delegate(Item i) { return i.Body.Name; })) + way);
        }

        static Mesh Turned(Mesh m, Mat4 by, int tint)
        {
            Mesh r = new Mesh();
            foreach (Vec3 v in m.Vertices) r.Vertices.Add(by.Apply(v));
            r.Triangles.AddRange(m.Triangles);
            for (int i = 0; i < m.Triangles.Count; i++) r.Colors.Add(i < m.Colors.Count && m.Colors[i] != 0 ? m.Colors[i] : tint);
            return r;
        }

        public string Says(PartBody b)
        {
            Item i = items.Find(delegate(Item x) { return x.Body == b; });
            if (i == null) return "";
            string s = "prints " + new[] { "as modelled", "upside down", "with its front down", "with its back down", "with its left side down", "with its right side down" }[i.Down];
            if (i.Bed < 1) return s + ", but no flat side of it lies on the bed: give it one";
            return s + (i.Over < Math.Max(20, 0.02 * b.Mesh.Area) ? ", no support needed" : ", " + ModelCheck.Sq(i.Over) + " mm2 of it hang over more than 45 degrees");
        }
    }

    public sealed class Balance
    {
        public Vec3 Centre;
        public double Floor, Contact, Area;
        public List<Vec2> Foot = new List<Vec2>();

        public static Balance Of(Mesh m)
        {
            Balance b = new Balance { Floor = m.Bounds.Min.Z };
            Vec3 sum = new Vec3(0, 0, 0);
            double volume = 0;
            List<Vec2> down = new List<Vec2>();
            for (int i = 0; i < m.Triangles.Count; i++)
            {
                int[] t = m.Triangles[i];
                Vec3 p = m.Vertices[t[0]], q = m.Vertices[t[1]], r = m.Vertices[t[2]];
                double v = p.Dot(q.Cross(r)) / 6;
                volume += v;
                sum = sum + (p + q + r) * (v / 4);
                if (Math.Max(p.Z, Math.Max(q.Z, r.Z)) > b.Floor + 0.02) continue;
                b.Contact += Math.Abs((q - p).Cross(r - p).Z) / 2;
                foreach (Vec3 c in new[] { p, q, r }) down.Add(new Vec2(c.X, c.Y));
            }
            if (Math.Abs(volume) > 1e-9) b.Centre = sum / volume;
            if (down.Count > 2)
            {
                Shape2D hull = Shape2D.HullOf(down);
                if (!hull.IsEmpty) { b.Foot = new List<Vec2>(hull.Outline[0]); b.Area = hull.Area; }
            }
            return b;
        }

        public double Inside(double x, double y, out string side)
        {
            double least = double.MaxValue;
            side = "";
            for (int i = 0; i < Foot.Count; i++)
            {
                Vec2 a = Foot[i], d = Foot[(i + 1) % Foot.Count] - a;
                double l = d.Length;
                if (l < 1e-9) continue;
                double nx = d.Y / l, ny = -d.X / l, gap = (a.X - x) * nx + (a.Y - y) * ny;
                if (gap >= least) continue;
                least = gap;
                side = Math.Abs(nx) > 2.4 * Math.Abs(ny) ? (nx > 0 ? "right" : "left") : Math.Abs(ny) > 2.4 * Math.Abs(nx) ? (ny > 0 ? "back" : "front") : (ny > 0 ? "back " : "front ") + (nx > 0 ? "right" : "left");
            }
            return least;
        }

        public string Says(Box3 box)
        {
            if (Foot.Count < 3 || Area < 0.25 * box.Size.X * box.Size.Y) return null;
            string side;
            double gap = Inside(Centre.X, Centre.Y, out side), high = Math.Max(0.01, Centre.Z - Floor), tilt = Math.Atan2(gap, high) * 180 / Math.PI;
            if (gap <= 0) return "standing like this it falls over to the " + side + ": its centre of gravity is " + ModelCheck.Mm(-gap) + " mm outside its foot";
            return tilt < 25 ? "standing like this it tips over to the " + side + " when it is tilted " + ModelCheck.Mm(Math.Round(tilt)) + " degrees" + (tilt < 10 ? ", which is little; make the foot larger or the top lighter" : "") : null;
        }
    }

    public sealed class MoveAsk
    {
        public readonly List<string> Parts = new List<string>();
        public double Turn, Snap;
        public Vec3 Axis = new Vec3(0, 0, 1), About, Slide;

        public static List<MoveAsk> Read(object o, out string problem)
        {
            problem = null;
            List<object> l = o as List<object> ?? new List<object> { o };
            List<MoveAsk> r = new List<MoveAsk>();
            foreach (object one in l)
            {
                Dictionary<string, object> d = one as Dictionary<string, object>;
                object v;
                if (d == null || !d.TryGetValue("part", out v) || v == null) { problem = "each move needs part: the name of the part that moves, as in part(\"lid\")"; return null; }
                MoveAsk m = new MoveAsk();
                List<object> names = v as List<object>;
                if (names == null) m.Parts.Add(Convert.ToString(v, CultureInfo.InvariantCulture)); else foreach (object n in names) m.Parts.Add(Convert.ToString(n, CultureInfo.InvariantCulture));
                double turn;
                if (d.TryGetValue("turn", out v) && StrengthAsk.Number(v, out turn)) m.Turn = turn;
                Vec3 p;
                if (d.TryGetValue("slide", out v) && v != null)
                {
                    if (!StrengthAsk.Vector(v, out p)) { problem = "slide should be how far it moves, like [0, -60, 0]"; return null; }
                    m.Slide = p;
                }
                if (d.TryGetValue("axis", out v) && v != null)
                {
                    string s = (v as string ?? "").Trim().ToLowerInvariant();
                    if (s == "x" || s == "y" || s == "z") m.Axis = new Vec3(s == "x" ? 1 : 0, s == "y" ? 1 : 0, s == "z" ? 1 : 0);
                    else if (StrengthAsk.Vector(v, out p) && p.Length > 0) m.Axis = p.Normalized;
                    else { problem = "axis should be x, y, z or a direction like [0, 1, 0]"; return null; }
                }
                if (d.TryGetValue("about", out v) && v != null)
                {
                    if (!StrengthAsk.Vector(v, out p)) { problem = "about should be a point on the hinge axis, like [0, 40, 20]"; return null; }
                    m.About = p;
                }
                else if (m.Turn != 0) { problem = "a turn needs about: a point on the axis it turns around, like [0, 40, 20]"; return null; }
                double snap;
                if (d.TryGetValue("snap", out v) && StrengthAsk.Number(v, out snap)) m.Snap = Math.Abs(snap);
                if (m.Turn == 0 && m.Slide.Length == 0) { problem = "a move needs turn (degrees) or slide ([x, y, z] in mm)"; return null; }
                r.Add(m);
            }
            return r;
        }

        public Mat4 At(double t)
        {
            Mat4 m = Mat4.Translate(Slide.X * t, Slide.Y * t, Slide.Z * t);
            if (Turn != 0) m = m * Mat4.Translate(About.X, About.Y, About.Z) * Mat4.Rotate(Turn * t, Axis) * Mat4.Translate(-About.X, -About.Y, -About.Z);
            return m;
        }

        public string Says
        {
            get
            {
                string s = string.Join(" and ", Parts.ToArray());
                if (Turn != 0) s += " turned " + ModelCheck.Mm(Turn) + " degrees about " + ModelCheck.P(About) + " along " + (Axis.X == 1 ? "x" : Axis.Y == 1 ? "y" : Axis.Z == 1 ? "z" : ModelCheck.P(Axis));
                if (Slide.Length > 0) s += (Turn != 0 ? " while it slides " : " slid by ") + ModelCheck.P(Slide);
                return s;
            }
        }

        public string Stage(double t)
        {
            return Turn != 0 ? ModelCheck.Mm(Math.Round(Turn * t, 1)) + " degrees" : ModelCheck.Mm(Math.Round(Slide.Length * t, 1)) + " mm";
        }
    }

    public sealed class MoveCheck
    {
        public MoveAsk Ask;
        public string Problem, Hits;
        public string Fault { get { return Problem != null || Free ? null : !Starts ? string.Join(" and ", Ask.Parts.ToArray()) + " already cuts into " + Hits + " before it moves" : string.Join(" and ", Ask.Parts.ToArray()) + " hits " + Hits + " after " + Ask.Stage(HitAt); } }
        public bool Free, Starts = true, Rubs;
        public double HitAt = 1, Least = double.NaN, LeastAt, Click;
        public Vec3 ClickPoint;
        public Vec3 HitPoint, LeastPoint;
        public Mesh Still, Moving;

        const double Slack = 0.05;

        public static MoveCheck Of(MoveAsk ask, List<PartBody> bodies)
        {
            MoveCheck c = new MoveCheck { Ask = ask };
            c.Run(bodies);
            return c;
        }

        void Run(List<PartBody> bodies)
        {
            List<PartBody> go = new List<PartBody>(), stay = new List<PartBody>();
            foreach (string n in Ask.Parts)
            {
                PartBody b = bodies.Find(delegate(PartBody x) { return string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase); });
                if (b == null)
                {
                    List<PartBody> kin = bodies.FindAll(delegate(PartBody x) { return string.Equals(x.Kin, n, StringComparison.OrdinalIgnoreCase); });
                    if (kin.Count > 0) { foreach (PartBody k in kin) if (!go.Contains(k)) go.Add(k); continue; }
                }
                if (b == null)
                {
                    List<string> known = bodies.FindAll(delegate(PartBody x) { return x.Name != "the rest"; }).ConvertAll(delegate(PartBody x) { return x.Name; });
                    Problem = "there is no part named \"" + n + "\"" + (known.Count == 0 ? "; wrap it in part(\"" + n + "\") { ... }" : "; the parts are " + string.Join(", ", known.ToArray()));
                    return;
                }
                go.Add(b);
            }
            foreach (PartBody b in bodies) if (!go.Contains(b)) stay.Add(b);
            Moving = Joined(go);
            Still = Joined(stay);
            if (stay.Count == 0) { Problem = "nothing else is in the model for it to move against"; return; }
            double speed = Ask.Slide.Length;
            if (Ask.Turn != 0)
            {
                double far = 0;
                foreach (Vec3 v in Moving.Vertices) { Vec3 a = v - Ask.About; far = Math.Max(far, (a - Ask.Axis * a.Dot(Ask.Axis)).Length); }
                speed += far * Math.Abs(Ask.Turn) * Math.PI / 180;
            }
            speed = Math.Max(speed, 1e-6);
            string who;
            Vec3 at;
            double begin = Ask.Snap <= 0 ? 0 : Math.Min(0.9, Ask.Snap / Math.Max(1e-9, Ask.Turn != 0 ? Math.Abs(Ask.Turn) : Ask.Slide.Length));
            for (int k = 0; k <= 12 && begin > 0; k++) Press(go, stay, begin * k / 12);
            if (Crosses(go, stay, begin, out who, out at)) { Starts = begin > 0; HitAt = begin; Hits = who; HitPoint = at; return; }
            double small = Math.Min(0.05, Math.Max(1 / 160.0, 0.25 / speed)), t = begin, last = begin;
            int rubs = 0, steps = 0;
            for (; ; steps++)
            {
                Vec3 near;
                double d = Gap(go, stay, t, out near);
                if (double.IsNaN(Least) || d < Least - 1e-9) { Least = d; LeastAt = t; LeastPoint = near; }
                if (d < 0.002)
                {
                    rubs++;
                    if (Crosses(go, stay, t, out who, out at))
                    {
                        double lo = last, hi = t;
                        for (int k = 0; k < 7; k++)
                        {
                            double mid = (lo + hi) / 2;
                            string w;
                            Vec3 p;
                            if (Crosses(go, stay, mid, out w, out p)) { hi = mid; who = w; at = p; } else lo = mid;
                        }
                        HitAt = hi; Hits = who; HitPoint = at;
                        return;
                    }
                }
                last = t;
                if (t >= 1) break;
                t = Math.Min(1, t + Math.Max(small, 0.9 * d / speed));
            }
            Free = true;
            Rubs = rubs > 1 + steps / 2;
        }

        double Gap(List<PartBody> go, List<PartBody> stay, double t, out Vec3 at)
        {
            Mat4 m = Ask.At(t);
            double best = double.MaxValue;
            at = new Vec3(0, 0, 0);
            foreach (PartBody a in go)
            {
                MeshIndex moved = new MeshIndex(a.Index, m);
                foreach (PartBody b in stay)
                {
                    if (!moved.Bounds.Overlaps(b.Index.Bounds, Math.Min(best, 1e6))) continue;
                    Vec3 p, q;
                    double d = TriDist.Min(moved, b.Index, out p, out q);
                    if (d < best) { best = d; at = q; }
                }
            }
            return best;
        }

        void Press(List<PartBody> go, List<PartBody> stay, double t)
        {
            Mat4 m = Ask.At(t);
            foreach (PartBody a in go)
            {
                Solid moved = a.Solid.Transform(m);
                foreach (PartBody b in stay)
                {
                    if (!moved.Bounds.Overlaps(b.Solid.Bounds, 0)) continue;
                    Solid both = moved.Intersection(b.Solid);
                    if (both.IsEmpty) continue;
                    Vec3 s = both.Bounds.Size;
                    double deep = Math.Min(s.X, Math.Min(s.Y, s.Z));
                    if (both.Volume > Slack && deep > Click) { Click = deep; ClickPoint = both.Bounds.Center; }
                }
            }
        }

        bool Crosses(List<PartBody> go, List<PartBody> stay, double t, out string who, out Vec3 at)
        {
            Mat4 m = Ask.At(t);
            foreach (PartBody a in go)
            {
                Solid moved = a.Solid.Transform(m);
                foreach (PartBody b in stay)
                    if (moved.Bounds.Overlaps(b.Solid.Bounds, 0) && PartBody.Overlap(moved, b.Solid, out at) > Slack) { who = b.Name; return true; }
            }
            who = null;
            at = new Vec3(0, 0, 0);
            return false;
        }

        static Mesh Joined(List<PartBody> l)
        {
            Mesh r = new Mesh();
            foreach (PartBody b in l)
            {
                int from = r.Vertices.Count;
                r.Vertices.AddRange(b.Mesh.Vertices);
                foreach (int[] t in b.Mesh.Triangles) { r.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from }); r.Colors.Add(b.Ghost ? unchecked((int)0xffa9b0ba) : 0); }
            }
            return r;
        }

        public List<double> Stages()
        {
            if (!Starts) return new List<double> { 0 };
            if (Free) return new List<double> { 0, 1 / 3.0, 2 / 3.0, 1 };
            return HitAt < 0.02 ? new List<double> { 0, HitAt, 0.5, 1 } : new List<double> { 0, HitAt / 2, HitAt, 1 };
        }

        public string Report()
        {
            string s = "move: " + Ask.Says + ": ";
            if (Problem != null) return s + Problem;
            if (!Starts) return s + "it can't start, because it already overlaps " + Hits + " where it is modelled, near " + ModelCheck.P(HitPoint);
            if (!Free) return s + (HitAt < 0.005 ? "it is blocked right away by " : "free up to " + Ask.Stage(HitAt) + ", then it hits ") + Hits + " near " + ModelCheck.P(HitPoint);
            if (Ask.Snap > 0) s += Click < 0.1 ? "nothing touches in the first " + ModelCheck.Mm(Ask.Snap) + (Ask.Turn != 0 ? " degrees" : " mm") + ", so it won't click; after that " : "at first it presses past the snap, up to " + ModelCheck.Mm(Click) + " mm deep near " + ModelCheck.P(ClickPoint) + (Click > 0.8 ? " (a lot: 0.2 to 0.6 mm clicks well in a wall that can give)" : "") + ", after that ";
            if (Rubs) return s + "free all the way, but it rubs along another part without any play; leave a gap of 0.3 mm or so to move freely";
            return s + "free all the way" + (Least < 1e6 ? "; closest " + ModelCheck.Mm(Least) + " mm" + (LeastAt <= 0 ? " at the start" : " at " + Ask.Stage(LeastAt)) + ", near " + ModelCheck.P(LeastPoint) : "");
        }
    }
}
