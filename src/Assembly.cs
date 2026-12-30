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
        public bool Ghost, Soft;
        public int Tint, Lies = -1;
        public string From, Bought, Kin, Filament;
        public PrintWish Own;
        public List<KeyValuePair<int, Solid>> Inks, Look;
        Mesh dyed;

        public int Colour()
        {
            if (Look != null && Look.Count == 1) return Look[0].Key < 0 ? 0 : Look[0].Key | unchecked((int)0xFF000000);
            if (Mesh == null || Mesh.Colors == null || Mesh.Colors.Count != Mesh.Triangles.Count) return 0;
            Dictionary<int, double> area = new Dictionary<int, double>();
            for (int i = 0; i < Mesh.Triangles.Count; i++)
            {
                int[] t = Mesh.Triangles[i];
                double a, had;
                a = (Mesh.Vertices[t[1]] - Mesh.Vertices[t[0]]).Cross(Mesh.Vertices[t[2]] - Mesh.Vertices[t[0]]).Length;
                area.TryGetValue(Mesh.Colors[i], out had);
                area[Mesh.Colors[i]] = had + a;
            }
            int best = 0;
            double most = -1;
            foreach (KeyValuePair<int, double> k in area) if (k.Value > most) { most = k.Value; best = k.Key; }
            return best == 0 ? 0 : best | unchecked((int)0xFF000000);
        }

        public Mesh Dyed { get { return dyed ?? (dyed = Look == null || Look.Count < 2 ? Mesh : Painted(Look, Tint)); } }

        public static Mesh Painted(List<KeyValuePair<int, Solid>> inks, int plain)
        {
            Mesh m = new Mesh();
            foreach (KeyValuePair<int, Solid> k in inks)
            {
                Mesh x = k.Value.ToMesh();
                int from = m.Vertices.Count, tint = k.Key < 0 ? plain : k.Key | unchecked((int)0xFF000000);
                m.Vertices.AddRange(x.Vertices);
                foreach (int[] t in x.Triangles) { m.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from }); m.Colors.Add(tint); }
            }
            return m;
        }

        public static List<PartBody> Shown(List<PartBody> bodies)
        {
            List<PartBody> l = new List<PartBody>();
            foreach (PartBody b in bodies)
            {
                if (b.Look == null || b.Look.Count < 2) { l.Add(b); continue; }
                foreach (KeyValuePair<int, Solid> k in b.Look) l.Add(new PartBody { Name = b.Name, Solid = k.Value, Mesh = k.Value.ToMesh(), Tint = k.Key < 0 ? b.Tint : k.Key | unchecked((int)0xFF000000), Ghost = b.Ghost, From = b.From, Bought = b.Bought });
            }
            return l;
        }

        public string Dyes()
        {
            if (Look == null || Look.Count < 2) return null;
            Box3 all = Mesh.Bounds;
            int main = 0;
            for (int i = 1; i < Look.Count; i++) if (Math.Abs(Look[i].Value.Volume) > Math.Abs(Look[main].Value.Volume)) main = i;
            List<string> l = new List<string>();
            for (int i = 0; i < Look.Count; i++)
            {
                string name = Look[i].Key < 0 ? "without a colour" : ColourNames.Of(Look[i].Key) + " #" + Look[i].Key.ToString("X6");
                if (i == main) { l.Insert(0, name + " for most of it"); continue; }
                Box3 b = Look[i].Value.Bounds;
                string flush = Math.Abs(b.Max.Z - all.Max.Z) < 0.01 ? ", level with the top" : Math.Abs(b.Min.Z - all.Min.Z) < 0.01 ? ", level with the bottom" : Math.Abs(b.Min.Y - all.Min.Y) < 0.01 ? ", level with the front" : Math.Abs(b.Max.Y - all.Max.Y) < 0.01 ? ", level with the back" : Math.Abs(b.Min.X - all.Min.X) < 0.01 ? ", level with the left side" : Math.Abs(b.Max.X - all.Max.X) < 0.01 ? ", level with the right side" : "";
                l.Add(name + " at x " + ModelCheck.Mm(b.Min.X) + " to " + ModelCheck.Mm(b.Max.X) + ", y " + ModelCheck.Mm(b.Min.Y) + " to " + ModelCheck.Mm(b.Max.Y) + ", z " + ModelCheck.Mm(b.Min.Z) + " to " + ModelCheck.Mm(b.Max.Z) + flush);
            }
            return "colours of " + Name + ": " + string.Join("; ", l.ToArray());
        }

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

        public static string On(List<PartBody> bodies, Vec3 p, double near)
        {
            string best = null;
            foreach (PartBody b in bodies)
            {
                Box3 x = b.Index.Bounds;
                if (b.Ghost || p.X < x.Min.X - near || p.X > x.Max.X + near || p.Y < x.Min.Y - near || p.Y > x.Max.Y + near || p.Z < x.Min.Z - near || p.Z > x.Max.Z + near) continue;
                foreach (int[] t in b.Mesh.Triangles)
                {
                    Vec3 a = b.Mesh.Vertices[t[0]], u = b.Mesh.Vertices[t[1]] - a, v = b.Mesh.Vertices[t[2]] - a, w = p - a, n = u.Cross(v);
                    double l = n.Length;
                    if (l < 1e-12) continue;
                    double off = Math.Abs(w.Dot(n)) / l;
                    if (off >= near) continue;
                    double s = w.Cross(v).Dot(n) / (l * l), r = u.Cross(w).Dot(n) / (l * l);
                    if (s < -0.01 || r < -0.01 || s + r > 1.01) continue;
                    near = off;
                    best = b.Name;
                }
            }
            return best;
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
                List<Mesh> l = b.Printed && (b.Inks == null || b.Inks.Count < 2) ? Stock.Split(b.Mesh) : null;
                bool alike = Alike(l);
                if (!alike && l != null && l.Count > 3 && l.Count <= 400) alike = Alike(l = Heaps(l));
                if (!alike) { r.Add(b); continue; }
                for (int i = 0; i < l.Count; i++) r.Add(new PartBody { Name = b.Name + " " + (i + 1).ToString(CultureInfo.InvariantCulture), Soft = b.Soft, Kin = b.Name, Solid = Solid.FromMesh(l[i]), Mesh = l[i], Tint = b.Tint, Lies = b.Lies, Filament = b.Filament, Inks = b.Inks, Own = b.Own });
            }
            return r;
        }

        static readonly Regex Shafts = new Regex(@"axle|shaft|spindle|\bpin\b|_pin|dowel|arbor|mandrel", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool Slides(Mesh m, MeshIndex own, List<Mesh> l, List<MeshIndex> at, int i)
        {
            Vec3[] ways = { new Vec3(0, 0, 1), new Vec3(0, 0, -1), new Vec3(1, 0, 0), new Vec3(-1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, -1, 0) };
            foreach (Vec3 d in ways)
            {
                bool stuck = false;
                for (int j = 0; j < l.Count && !stuck; j++)
                {
                    if (j == i || l[j].Volume <= 0 || !Ahead(m.Bounds, l[j].Bounds, d)) continue;
                    if (at[j] == null) at[j] = new MeshIndex(l[j]);
                    stuck = Hits(m, at[j], d) || Hits(l[j], own, d * -1);
                }
                if (!stuck) return true;
            }
            return false;
        }

        static bool Ahead(Box3 a, Box3 b, Vec3 d)
        {
            for (int k = 0; k < 3; k++)
            {
                if (d[k] > 0.5 && b.Max[k] < a.Min[k] || d[k] < -0.5 && b.Min[k] > a.Max[k]) return false;
                if (Math.Abs(d[k]) < 0.5 && (b.Max[k] < a.Min[k] || b.Min[k] > a.Max[k])) return false;
            }
            return true;
        }

        static bool Hits(Mesh m, MeshIndex on, Vec3 d)
        {
            double t;
            int tri, step = Math.Max(1, m.Vertices.Count / 900);
            Vec3 off = new Vec3(0.000137, -0.000211, 0.000173), c = m.Bounds.Center;
            for (int i = 0; i < m.Vertices.Count; i += step) if (on.Ray(m.Vertices[i] + (c - m.Vertices[i]) * 0.0001 + off, d, 1e5, -1, out t, out tri)) return true;
            step = Math.Max(1, m.Triangles.Count / 900);
            for (int i = 0; i < m.Triangles.Count; i += step)
            {
                int[] k = m.Triangles[i];
                if (on.Ray((m.Vertices[k[0]] + m.Vertices[k[1]] + m.Vertices[k[2]]) * (1.0 / 3) + off, d, 1e5, -1, out t, out tri)) return true;
            }
            return false;
        }

        static List<int> Loose(List<Mesh> l, out double away)
        {
            List<int> r = new List<int>();
            List<MeshIndex> at = l.ConvertAll(delegate(Mesh m) { return (MeshIndex)null; });
            away = 0;
            for (int i = 0; i < l.Count; i++)
            {
                if (l[i].Volume <= 1e-6) continue;
                bool alone = true;
                for (int j = 0; j < l.Count && alone; j++) if (j != i && l[i].Bounds.Overlaps(l[j].Bounds, -0.3)) alone = false;
                double near = double.MaxValue;
                for (int j = 0; j < l.Count; j++)
                {
                    if (j == i || l[j].Volume <= 1e-6 || Apart(l[i].Bounds, l[j].Bounds) > near) continue;
                    if (at[i] == null) at[i] = new MeshIndex(l[i]);
                    if (at[j] == null) at[j] = new MeshIndex(l[j]);
                    Vec3 p, q;
                    double d = TriDist.Min(at[i], at[j], out p, out q);
                    if (d < near) near = d;
                    if (near < 0.01) break;
                }
                if (!alone && (near < 0.01 || !Slides(l[i], at[i], l, at, i))) continue;
                r.Add(i);
                away = away == 0 ? near : Math.Min(away, near);
            }
            return r;
        }

        static double Apart(Box3 a, Box3 b)
        {
            double x = Math.Max(0, Math.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X)), y = Math.Max(0, Math.Max(a.Min.Y - b.Max.Y, b.Min.Y - a.Max.Y)), z = Math.Max(0, Math.Max(a.Min.Z - b.Max.Z, b.Min.Z - a.Max.Z));
            return Math.Sqrt(x * x + y * y + z * z);
        }

        static bool Laid(PartBody b, List<Mesh> l, List<int> loose, List<PartBody> bodies)
        {
            Vec3 s = b.Mesh.Bounds.Size;
            if (Math.Min(s.X, Math.Min(s.Y, s.Z)) > 3.2) return false;
            foreach (int i in loose)
            {
                MeshIndex at = new MeshIndex(l[i]);
                bool on = false;
                foreach (PartBody o in bodies)
                {
                    Vec3 p, q;
                    if (o == b || !o.Printed || o.Ghost || o.Mesh == null || o.Mesh.Triangles.Count == 0 || Apart(l[i].Bounds, o.Mesh.Bounds) > 0.05) continue;
                    if (TriDist.Min(at, o.Index, out p, out q) < 0.05) { on = true; break; }
                }
                if (!on) return false;
            }
            return true;
        }

        static string Fallen(string name, List<Mesh> l, List<int> loose, bool main, double away)
        {
            Func<Mesh, string> size = delegate(Mesh m) { Vec3 z = m.Bounds.Size; return ModelCheck.Mm(z.X) + " x " + ModelCheck.Mm(z.Y) + " x " + ModelCheck.Mm(z.Z) + " mm"; };
            List<string> each = new List<string>();
            HashSet<int> told = new HashSet<int>();
            int left = 0;
            foreach (int i in loose)
            {
                if (told.Contains(i)) continue;
                List<int> same = loose.FindAll(delegate(int k) { return !told.Contains(k) && size(l[k]) == size(l[i]); });
                foreach (int k in same) told.Add(k);
                if (each.Count == 4) { left += same.Count; continue; }
                List<string> at = same.ConvertAll(delegate(int k) { return ModelCheck.P(l[k].Bounds.Center); });
                if (at.Count > 6) at.RemoveRange(6, at.Count - 6);
                each.Add((same.Count > 1 ? same.Count + " pieces of " : "a piece of ") + size(l[i]) + " near " + string.Join(", ", at.ToArray()));
            }
            string pieces = string.Join("; ", each.ToArray()) + (left > 0 ? "; and " + left + " more" : ""), gap = away < 0.005 ? "" : each.Count > 1 ? ", the smallest gap is " + ModelCheck.Mm(away) + " mm" : ", the gap is " + ModelCheck.Mm(away) + " mm";
            return name + (main && !loose.Contains(0) ? " isn't one piece: " + pieces + (loose.Count > 1 ? " don't" : " doesn't") + " touch the rest" : " falls into pieces that don't touch each other: " + pieces) + gap + ". Join them (a cut that goes right through, or a joint that ends too early), or give each its own part()";
        }

        public static List<string> Odd(List<PartBody> bodies)
        {
            List<string> said = new List<string>();
            foreach (PartBody b in bodies)
            {
                if (!b.Printed || b.Ghost || b.Mesh == null || b.Mesh.Triangles.Count == 0) continue;
                List<Mesh> l = b.Inks != null && b.Inks.Count > 1 ? null : Stock.Split(b.Mesh);
                if (l != null && l.Count > 1 && l.Count <= 60)
                {
                    l.Sort(delegate(Mesh x, Mesh y) { return Math.Abs(y.Volume).CompareTo(Math.Abs(x.Volume)); });
                    double all = 0, away = 0;
                    foreach (Mesh m in l) all += Math.Abs(m.Volume);
                    bool main = Math.Abs(l[0].Volume) > 0.5 * all;
                    List<int> loose = l.FindAll(delegate(Mesh m) { return m.Volume > 1e-6; }).Count > 1 && (main || l.Count <= 5) ? Loose(l, out away) : new List<int>();
                    if (main && loose.Count > 1) loose.Remove(0);
                    if (loose.Count > 0 && !Laid(b, l, loose, bodies)) said.Add(Fallen(b.Name, l, loose, main, away));
                }
                Vec3 s = b.Mesh.Bounds.Size;
                double[] d = { s.X, s.Y, s.Z };
                Array.Sort(d);
                if (Shafts.IsMatch(b.Name ?? "") && d[2] > 4 * d[1] && d[0] < 0.4 * d[1] && d[0] < 3)
                    said.Add(b.Name + " is a strip " + ModelCheck.Mm(d[0]) + " mm thick and " + ModelCheck.Mm(d[1]) + " mm wide, not a round bar: the cut for its flat has probably kept the wrong side");
            }
            return said;
        }

        static bool Alike(List<Mesh> l)
        {
            if (l == null || l.Count < 2 || l.Count > 40) return false;
            Vec3 s = l[0].Bounds.Size;
            double[] first = { s.X, s.Y, s.Z };
            double v = Math.Abs(l[0].Volume);
            Array.Sort(first);
            foreach (Mesh m in l)
            {
                Vec3 z = m.Bounds.Size;
                double[] d = { z.X, z.Y, z.Z };
                Array.Sort(d);
                for (int k = 0; k < 3; k++) if (Math.Abs(d[k] - first[k]) >= 0.02 * first[k] + 0.05) return false;
                if (m.Volume <= 0 || Math.Abs(m.Volume - v) >= 0.02 * v) return false;
            }
            return true;
        }

        static List<Mesh> Heaps(List<Mesh> l)
        {
            int n = l.Count;
            int[] up = new int[n];
            Box3[] box = new Box3[n];
            for (int i = 0; i < n; i++) { up[i] = i; box[i] = l[i].Bounds; }
            Func<int, int> root = delegate(int x) { while (up[x] != x) x = up[x] = up[up[x]]; return x; };
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) if (root(i) != root(j) && box[i].Overlaps(box[j], 3.5)) up[root(i)] = root(j);
            Dictionary<int, Mesh> heaps = new Dictionary<int, Mesh>();
            List<Mesh> r = new List<Mesh>();
            for (int i = 0; i < n; i++)
            {
                Mesh h;
                if (!heaps.TryGetValue(root(i), out h)) { heaps[root(i)] = h = new Mesh(); r.Add(h); }
                int from = h.Vertices.Count;
                h.Vertices.AddRange(l[i].Vertices);
                foreach (int[] t in l[i].Triangles) h.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from });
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
                    if (!a.Mesh.Bounds.Overlaps(b.Mesh.Bounds, far) || a.Bought != null && !a.Ghost && !a.Soft || b.Bought != null && !b.Ghost && !b.Soft) continue;
                    bool cut = (a.From != null || b.From != null) && !a.Ghost && !b.Ghost;
                    Vec3 pa, pb, at;
                    double over = a.Mesh.Bounds.Overlaps(b.Mesh.Bounds, 0) ? Overlap(a.Solid, b.Solid, out at) : Zero(out at);
                    if ((a.Soft || b.Soft) && over > 0.01)
                    {
                        string pressed = Squeeze.Says(a, b, over);
                        if (Squeeze.Buried(b.Soft ? b : a, b.Soft ? a : b, over)) (plate != null ? plate.Faults : faults).Add(pressed + ": cut a pocket for it");
                        if (pressed != null) pairs.Add(new KeyValuePair<double, string>(-over, pressed));
                        continue;
                    }
                    List<Contact> bits = over > 0.01 && !cut ? Contacts.Pieces(a.Solid.Intersection(b.Solid).ToMesh()) : new List<Contact>();
                    List<Contact> real = bits.FindAll(delegate(Contact c) { return c.Thick > Skin; });
                    double solid = 0, thick = 0;
                    foreach (Contact c in real) { solid += c.Size; thick = Math.Max(thick, c.Thick); }
                    if (cut && over > 8 && plate != null)
                        plate.Faults.Add(a.Name + " and " + b.Name + " run into each other by " + Cubic(over) + " near " + ModelCheck.P(at) + ", so they can't be put together: leave 0.2 to 0.4 mm of room");
                    else if (solid > 8 && plate != null && !a.Ghost && !b.Ghost)
                        plate.Faults.Add(a.Name + " and " + b.Name + " run into each other by " + Cubic(solid) + " near " + ModelCheck.P(real.Count == bits.Count ? at : real[0].At) + (thick < 0.25 ? ", " + thick.ToString("0.0#", CultureInfo.InvariantCulture) + " mm deep: fine where one is meant to be pressed into the other, otherwise leave 0.2 to 0.4 mm of room" : ", so they can't be put together: leave 0.2 to 0.4 mm of room"));
                    if (cut)
                    {
                        if (over > 8) faults.Add(a.Name + " and " + b.Name + " run into each other by " + Cubic(over) + " near " + ModelCheck.P(at) + ": shorten one of them or cut a notch");
                        else if (over < 0.01) { double gap = TriDist.Min(a.Index, b.Index, out pa, out pb); if (gap > 0.05 && gap < 4) pairs.Add(new KeyValuePair<double, string>(gap, a.Name + " and " + b.Name + " are " + ModelCheck.Mm(gap) + " mm apart at the closest, near " + ModelCheck.P(pa))); }
                        continue;
                    }
                    if (bits.Count > 0 && real.Count == 0)
                    {
                        pairs.Add(new KeyValuePair<double, string>(0, a.Name + " and " + b.Name + " touch near " + ModelCheck.P(bits[0].At) + ", drawn " + bits[0].Thick.ToString("0.0##", CultureInfo.InvariantCulture) + " mm into each other"));
                        continue;
                    }
                    if (over > 0.01)
                    {
                        bits.RemoveAll(delegate(Contact c) { return c.Size < 0.02 * over; });
                        pairs.Add(new KeyValuePair<double, string>(-over, a.Name + " and " + b.Name + " overlap by " + Cubic(over) + (bits.Count < 2 ? " near " + ModelCheck.P(at) : " in " + bits.Count + " places, near " + Contacts.Places(bits, 5))));
                        continue;
                    }
                    double d = TriDist.Min(a.Index, b.Index, out pa, out pb);
                    if (d > far) continue;
                    List<Contact> spots = d < 0.1 ? Contacts.Of(a.Index, b.Index) : null;
                    double most = spots != null && spots.Count > 0 ? spots[0].Size : 0;
                    if (spots != null) spots.RemoveAll(delegate(Contact c) { return c.Size < (c.Gap > 0.01 ? 0.05 : 0.01) * most; });
                    pairs.Add(new KeyValuePair<double, string>(d, a.Name + " and " + b.Name + (d < 0.002 ? " touch" : " are " + ModelCheck.Mm(d) + " mm apart at the closest,") + (spots != null && spots.Count > 0 ? (spots.Count == 1 ? " at " : " in " + spots.Count + " places: ") + Contacts.Says(spots, b.Name) : " near " + ModelCheck.P(pa))));
                }
            if (pairs.Count == 0) return s.ToString().TrimEnd();
            pairs.Sort(delegate(KeyValuePair<double, string> p, KeyValuePair<double, string> q) { return p.Key.CompareTo(q.Key); });
            s.Append(plate == null && made > 0 ? "How they fit:\n" : "How they fit (an overlap is fine inside one printed piece; parts printed separately need a gap, about 0.2 mm for a snug fit and 0.3 to 0.4 mm to move freely):\n");
            for (int i = 0; i < pairs.Count && i < 14; i++) s.Append("- ").Append(pairs[i].Value).Append('\n');
            if (pairs.Count > 14) s.Append("- and ").Append(pairs.Count - 14).Append(" more pairs\n");
            return s.ToString().TrimEnd();
        }

        const double Skin = 0.055;

        static double Zero(out Vec3 at) { at = new Vec3(0, 0, 0); return 0; }

        internal static string Cubic(double v) { return v >= 1000 ? (v / 1000).ToString("0.##", CultureInfo.InvariantCulture) + " cm3" : v.ToString(v < 10 ? "0.##" : "0", CultureInfo.InvariantCulture) + " mm3"; }
    }

    static class SinceLast
    {
        static double[] Marks(Mesh m)
        {
            Box3 b = m.Bounds;
            Vec3 s = b.Size;
            double[] r = new double[14];
            r[0] = m.Volume;
            r[1] = m.Area;
            r[2] = s.X; r[3] = s.Y; r[4] = s.Z;
            r[5] = b.Min.X; r[6] = b.Min.Y; r[7] = b.Min.Z;
            foreach (int[] t in m.Triangles)
            {
                Vec3 p = m.Vertices[t[0]], q = m.Vertices[t[1]], w = m.Vertices[t[2]];
                double v = (p.X * (q.Y * w.Z - q.Z * w.Y) - p.Y * (q.X * w.Z - q.Z * w.X) + p.Z * (q.X * w.Y - q.Y * w.X)) / 6;
                r[8] += v * (p.X + q.X + w.X) / 4; r[9] += v * (p.Y + q.Y + w.Y) / 4; r[10] += v * (p.Z + q.Z + w.Z) / 4;
                r[11] += v * Third(p.X, q.X, w.X) / 20; r[12] += v * Third(p.Y, q.Y, w.Y) / 20; r[13] += v * Third(p.Z, q.Z, w.Z) / 20;
            }
            return r;
        }

        static double Third(double a, double b, double c) { return a * a * a + b * b * b + c * c * c + a * a * (b + c) + b * b * (a + c) + c * c * (a + b) + a * b * c; }

        static bool Near(double a, double b, double least) { return Math.Abs(a - b) <= Math.Max(least, Math.Max(Math.Abs(a), Math.Abs(b)) * 1e-6); }

        static int Differs(double[] a, double[] b)
        {
            bool size = true, place = true, inside = true;
            for (int i = 2; i < 5; i++) size &= Near(a[i], b[i], 0.0005);
            for (int i = 5; i < 8; i++) place &= Near(a[i], b[i], 0.0005);
            if (!size || !Near(a[0], b[0], 0.01) || !Near(a[1], b[1], 0.01)) return 3;
            if (!place) return 1;
            double far = Math.Max(1, Math.Max(Math.Abs(a[5]) + a[2], Math.Max(Math.Abs(a[6]) + a[3], Math.Abs(a[7]) + a[4]))), v = Math.Max(1, Math.Abs(a[0]));
            for (int i = 8; i < 11; i++) inside &= Math.Abs(a[i] - b[i]) <= v * far * 1e-5;
            for (int i = 11; i < 14; i++) inside &= Math.Abs(a[i] - b[i]) <= v * far * far * far * 1e-5;
            return inside ? 0 : 2;
        }

        static string Size(double[] a) { return ModelCheck.Mm(a[2]) + " x " + ModelCheck.Mm(a[3]) + " x " + ModelCheck.Mm(a[4]); }

        static string How(string name, double[] was, double[] now, int kind)
        {
            if (kind == 2) return name + " (same size, something in it sits elsewhere)";
            string a = Size(was), b = Size(now);
            if (a != b) return name + " (now " + b + " mm, was " + a + ")";
            string v = PartBody.Cubic(was[0]), w = PartBody.Cubic(now[0]);
            return v != w ? name + " (" + v + " before, now " + w + ")" : name;
        }

        static string Few(List<string> l) { return string.Join(", ", l.GetRange(0, Math.Min(8, l.Count)).ToArray()) + (l.Count > 8 ? " and " + (l.Count - 8) + " more" : ""); }

        public static string Says(AgentSession s, string from, List<PartBody> bodies, Mesh whole)
        {
            Dictionary<string, double[]> now = new Dictionary<string, double[]>(StringComparer.Ordinal), was = string.Equals(s.ModelPartsOf, from, StringComparison.OrdinalIgnoreCase) ? s.ModelParts : null;
            if (bodies != null && bodies.Count > 1)
                foreach (PartBody b in bodies)
                {
                    if (b.Mesh == null || b.Mesh.Triangles.Count == 0) continue;
                    string name = b.Name;
                    for (int i = 2; now.ContainsKey(name); i++) name = b.Name + " " + i;
                    now[name] = Marks(b.Mesh);
                }
            else if (whole != null && whole.Triangles.Count > 0) now["the model"] = Marks(whole);
            s.ModelParts = now;
            s.ModelPartsOf = from;
            if (was == null || now.Count == 0) return null;
            List<string> changed = new List<string>(), moved = new List<string>(), fresh = new List<string>(), gone = new List<string>();
            int kept = 0;
            foreach (KeyValuePair<string, double[]> n in now)
            {
                double[] w;
                if (!was.TryGetValue(n.Key, out w)) { fresh.Add(n.Key); continue; }
                int kind = Differs(w, n.Value);
                if (kind == 0) kept++;
                else if (kind == 1) moved.Add(n.Key);
                else changed.Add(How(n.Key, w, n.Value, kind));
            }
            foreach (string k in was.Keys) if (!now.ContainsKey(k)) gone.Add(k);
            if (changed.Count + moved.Count + fresh.Count + gone.Count == 0)
                return (now.Count > 1 ? "Every part has exactly the shape and place it had" : "It has exactly the shape it had") + " at the last report: what was changed in the code since then has no effect on the model.\n";
            if (now.Count < 2 || was.Count < 2 || kept + changed.Count + moved.Count == 0) return null;
            List<string> l = new List<string>();
            if (changed.Count > 0) l.Add("changed: " + Few(changed));
            if (moved.Count > 0) l.Add("moved: " + Few(moved));
            if (fresh.Count > 0) l.Add("new: " + Few(fresh));
            if (gone.Count > 0) l.Add("gone: " + Few(gone));
            return "Since the last report " + string.Join("; ", l.ToArray()) + (kept == 0 ? "" : kept == 1 ? ". The other part is as it was" : ". The other " + kept + " parts are as they were") + ".\n";
        }
    }

    public sealed class Plate
    {
        sealed class Item
        {
            public PartBody Body;
            public Mat4 Set;
            public Mesh Flat;
            public int Down;
            public double Over, Bed;
        }

        public readonly List<string> Faults = new List<string>();
        readonly List<Item> items = new List<Item>();
        public List<PartBody> Laying { get { return items.ConvertAll(delegate(Item i) { return i.Body; }); } }
        public List<Mat4> Spots { get { return items.ConvertAll(delegate(Item i) { return i.Set; }); } }

        public static Mat4 LaidBy(Mesh m, int side)
        {
            if (side == 0) return Mat4.Identity;
            Mat4 turn = new Mat4(Turn(side));
            Box3 b = Turned(m, turn, 0).Bounds;
            return Mat4.Translate(-b.Center.X, -b.Center.Y, -b.Min.Z) * turn;
        }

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

        internal static string Listed(List<string> names)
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
                if (b.Lies >= 0) i.Down = b.Lies;
                Item twin = p.items.Find(delegate(Item other)
                {
                    Vec3 s = b.Mesh.Bounds.Size, t = other.Body.Mesh.Bounds.Size;
                    return Near(s.X, t.X, 0.03) && Near(s.Y, t.Y, 0.03) && Near(s.Z, t.Z, 0.03) && Math.Abs(Math.Abs(b.Mesh.Volume) - Math.Abs(other.Body.Mesh.Volume)) < 0.1 * Math.Abs(b.Mesh.Volume);
                });
                if (b.Lies < 0 && twin != null && bed[twin.Down] >= 1) i.Down = twin.Down;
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
                i.Set = Mat4.Translate(to.X, to.Y, to.Z) * new Mat4(Turn(i.Down));
                int from = p.All.Vertices.Count;
                Mesh seen = i.Body.Dyed == i.Body.Mesh ? i.Flat : Turned(Turned(i.Body.Dyed, new Mat4(Turn(i.Down)), 0), Mat4.Translate(to.X, to.Y, to.Z), 0);
                p.All.Vertices.AddRange(seen.Vertices);
                foreach (int[] t in seen.Triangles) p.All.Triangles.Add(new[] { t[0] + from, t[1] + from, t[2] + from });
                p.All.Colors.AddRange(seen.Colors);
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
            bool chosen = g.Exists(delegate(Item i) { return i.Body.Lies >= 0; });
            if (free >= 0 && !chosen)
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
            Needy.AddRange(g);
            if (hangs != null) Faults.Add(Listed(hang) + (hang.Count == 1 ? " needs" : " need") + " support to print, " + (hang.Count == 1 ? "" : "on " + hang[0] + " ") + hangs + ModelCheck.Steeper);
            if (floats != null) Faults.Add(Listed(start) + ", lying on " + (start.Count == 1 ? "its " : "their ") + Sides[g[0].Down] + (start.Count == 1 ? ", starts" : ", start") + " in mid-air " + (start.Count == 1 ? "" : "(positions of " + start[0] + ") ") + floats + ModelCheck.Grounded);
            if (way != null) Faults.Add(Listed(g.ConvertAll(delegate(Item i) { return i.Body.Name; })) + way);
            if (free >= 0) Faults.Add(Listed(g.ConvertAll(delegate(Item i) { return i.Body.Name; })) + ": lying on " + (g.Count == 1 ? "its " : "their ") + Sides[free] + " instead of the side given with bed, no support is needed");
        }

        static Mesh Turned(Mesh m, Mat4 by, int tint)
        {
            Mesh r = new Mesh();
            foreach (Vec3 v in m.Vertices) r.Vertices.Add(by.Apply(v));
            r.Triangles.AddRange(m.Triangles);
            for (int i = 0; i < m.Triangles.Count; i++) r.Colors.Add(i < m.Colors.Count && m.Colors[i] != 0 ? m.Colors[i] : tint);
            return r;
        }

        public int DownOf(PartBody b)
        {
            Item i = items.Find(delegate(Item x) { return x.Body == b; });
            return i == null ? 0 : i.Down;
        }

        readonly List<Item> Needy = new List<Item>();

        public string Says(PartBody b)
        {
            Item i = items.Find(delegate(Item x) { return x.Body == b; });
            if (i == null) return "";
            string s = "prints " + new[] { "as modelled", "upside down", "with its front down", "with its back down", "with its left side down", "with its right side down" }[i.Down] + (b.Own == null ? "" : ", " + PrintWish.Spoken(b.Own.All()));
            if (i.Bed < 1) return s + ", but no flat side of it lies on the bed: give it one";
            string spots = i.Over < 12 ? null : ModelCheck.Spots(b.Index, i.Down);
            return s + (Needy.Contains(i) ? ", needs support" : ", no support needed") + (spots == null ? "" : Needy.Contains(i) ? ", see above; past 45 degrees: " + spots : "; what leans more than 45 degrees is short enough to print in the air: " + spots);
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
        public readonly List<string> Parts = new List<string>(), Past = new List<string>(), Gives = new List<string>();
        public string Sits;
        public double Turn, Snap;
        public bool Driven, Rests, Own;
        public double[] Track;
        internal MoveAsk On;
        public Vec3 Axis = new Vec3(0, 0, 1), About, Slide;
        public readonly List<MoveAsk> With = new List<MoveAsk>();

        internal MoveAsk One(PartBody b, Vec3 about) { MoveAsk m = new MoveAsk { Turn = Turn, Driven = Driven, Rests = Rests, Axis = Axis, Slide = Slide, About = about }; m.Parts.Add(b.Name); m.Past.AddRange(Past); return m; }

        internal static bool Middle(PartBody b, Vec3 axis, out Vec3 at)
        {
            Vec3 u = Math.Abs(axis.Z) < 0.9 ? new Vec3(0, 0, 1).Cross(axis).Normalized : new Vec3(1, 0, 0).Cross(axis).Normalized, v = axis.Cross(u);
            List<Vec3> all = b.Mesh.Vertices;
            at = b.Index.Bounds.Center;
            double x = at.Dot(u), y = at.Dot(v);
            for (int round = 0; round < 6; round++)
            {
                double far = 0;
                foreach (Vec3 p in all) { double a = p.Dot(u) - x, c = p.Dot(v) - y; far = Math.Max(far, a * a + c * c); }
                far = Math.Sqrt(far);
                if (far < 1e-6) return false;
                double n = 0, sa = 0, sb = 0, saa = 0, sbb = 0, sab = 0, sr = 0, sar = 0, sbr = 0, wide = round < 2 ? 0.8 : round < 4 ? 0.93 : 0.985;
                bool[] seen = new bool[36];
                foreach (Vec3 p in all)
                {
                    double a = p.Dot(u) - x, c = p.Dot(v) - y, r = a * a + c * c;
                    if (r < wide * wide * far * far) continue;
                    n++; sa += a; sb += c; saa += a * a; sbb += c * c; sab += a * c; sr += r; sar += a * r; sbr += c * r;
                    seen[Math.Min(35, (int)((Math.Atan2(c, a) + Math.PI) / (2 * Math.PI) * 36))] = true;
                }
                int gap = 0, run = 0;
                for (int i = 0; i < 72; i++) { run = seen[i % 36] ? 0 : run + 1; gap = Math.Max(gap, run); }
                if (round > 1 && gap > 13) return false;
                double qa = saa - sa * sa / n, qb = sbb - sb * sb / n, qc = sab - sa * sb / n, ra = (sar - sr * sa / n) / 2, rb = (sbr - sr * sb / n) / 2, det = qa * qb - qc * qc;
                if (n < 3 || Math.Abs(det) < 1e-9) return false;
                double da = (ra * qb - rb * qc) / det, db = (rb * qa - ra * qc) / det;
                if (Math.Abs(da) + Math.Abs(db) > far / 2) return false;
                x += da; y += db;
                if (round > 3 && Math.Abs(da) + Math.Abs(db) < 1e-4) break;
            }
            at = u * x + v * y + axis * at.Dot(axis);
            return true;
        }

        internal MoveAsk Resting(bool on) { MoveAsk m = (MoveAsk)MemberwiseClone(); m.Rests = on; m.Track = null; return m; }

        static bool Pushed(object v) { return v is string && System.Text.RegularExpressions.Regex.IsMatch((string)v, @"^\s*(?:driven|follows?|pushed|contact|free|auto)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }

        public static List<MoveAsk> Read(object o, out string problem) { return Read(o, false, out problem); }

        static List<MoveAsk> Read(object o, bool beside, out string problem)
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
                if (d.TryGetValue("ignore", out v) && v != null)
                {
                    List<object> past = v as List<object> ?? new List<object> { v };
                    foreach (object n in past) m.Past.Add(Convert.ToString(n, CultureInfo.InvariantCulture));
                }
                double turn;
                bool push = false;
                if (d.TryGetValue("turn", out v) && StrengthAsk.Number(v, out turn)) m.Turn = turn;
                else if (Pushed(v)) { m.Driven = true; m.Turn = 1; }
                Vec3 p;
                if (d.TryGetValue("slide", out v) && Pushed(v)) { m.Driven = m.Rests = push = true; m.Turn = 0; }
                else if (v != null)
                {
                    if (!StrengthAsk.Vector(v, out p)) { problem = "slide should be how far it moves, like [0, -60, 0]"; return null; }
                    m.Slide = p;
                }
                if (d.TryGetValue("axis", out v) && v != null)
                {
                    string s = (v as string ?? "").Trim().ToLowerInvariant();
                    int way = s.StartsWith("-") ? -1 : 1;
                    if (s.Length == 2 && (s[0] == '-' || s[0] == '+')) s = s.Substring(1);
                    if (s == "x" || s == "y" || s == "z") m.Axis = new Vec3(s == "x" ? way : 0, s == "y" ? way : 0, s == "z" ? way : 0);
                    else if (StrengthAsk.Vector(v, out p) && p.Length > 0) m.Axis = p.Normalized;
                    else { problem = "axis should be x, y, z or a direction like [0, 1, 0]"; return null; }
                }
                if (d.TryGetValue("about", out v) && v != null)
                {
                    if (!StrengthAsk.Vector(v, out p)) { problem = "about should be a point on the hinge axis, like [0, 40, 20]"; return null; }
                    m.About = p;
                }
                else if (m.Turn != 0) m.Own = true;
                if (push) m.Slide = m.Axis;
                if (m.Driven && d.TryGetValue("rests", out v) && v is bool) m.Rests = (bool)v;
                double snap;
                if (d.TryGetValue("snap", out v) && StrengthAsk.Number(v, out snap)) m.Snap = Math.Abs(snap);
                if (m.Turn == 0 && m.Slide.Length == 0) { problem = "a move needs turn (degrees) or slide ([x, y, z] in mm)"; return null; }
                if (d.TryGetValue("with", out v) && v != null)
                {
                    List<MoveAsk> also = Read(v, true, out problem);
                    if (also == null) return null;
                    foreach (MoveAsk w in also) { m.With.Add(w); m.With.AddRange(w.With); w.With.Clear(); }
                }
                if (m.Driven && !beside)
                {
                    MoveAsk lead = m.With.Find(delegate(MoveAsk w) { return !w.Driven; });
                    if (lead == null) { problem = "driven needs something that drives it: put the part that starts the movement into with, with its own turn in degrees or slide in mm"; return null; }
                    m.With.Remove(lead);
                    lead.With.Add(m);
                    lead.With.AddRange(m.With);
                    lead.Past.AddRange(m.Past);
                    m.With.Clear();
                    m = lead;
                }
                r.Add(m);
            }
            return r;
        }

        double Along(double t)
        {
            if (Track == null || Track.Length < 2) return Driven ? 0 : t;
            double x = Math.Max(0, Math.Min(1, t)) * (Track.Length - 1);
            int i = Math.Min(Track.Length - 2, (int)x);
            return Track[i] + (Track[i + 1] - Track[i]) * (x - i);
        }

        public Mat4 At(double t) { return On == null ? Pose(Along(t)) : On.At(t) * Pose(Along(t)); }

        internal double Goes(double t) { return Along(t) * Turn; }

        internal bool Beside(MoveAsk o) { return Turn != 0 && Slide.Length == 0 && Math.Abs(Axis.Dot(o.Axis)) > 0.9999; }

        internal double Aside(MoveAsk o) { Vec3 d = About - o.About; return (d - o.Axis * d.Dot(o.Axis)).Length; }

        internal MoveAsk Like(List<PartBody> own, double turn) { MoveAsk m = new MoveAsk { Turn = turn, Driven = Driven, Axis = Axis, About = About }; foreach (PartBody b in own) m.Parts.Add(b.Name); return m; }

        internal Mat4 Pose(double t)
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
                if (Driven) return s + (On == null ? "" : " carried round by " + string.Join(" and ", On.Parts.ToArray()) + " and") + " taken along, " + (Turn != 0 ? "about " + ModelCheck.P(About) + " " : "") + "along " + (Axis.X == 1 ? "x" : Axis.Y == 1 ? "y" : Axis.Z == 1 ? "z" : ModelCheck.P(Axis));
                if (Turn != 0) s += " turned " + ModelCheck.Mm(Turn) + " degrees about " + ModelCheck.P(About) + " along " + (Axis.X == 1 ? "x" : Axis.Y == 1 ? "y" : Axis.Z == 1 ? "z" : ModelCheck.P(Axis)) + (Sits == null ? "" : " (" + Sits + ")");
                if (Slide.Length > 0) s += (Turn != 0 ? " while it slides " : " slid by ") + ModelCheck.P(Slide);
                foreach (MoveAsk w in With) s += ", at the same time " + w.Says;
                if (Past.Count > 0) s += ", " + string.Join(" and ", Past.ToArray()) + " left out";
                if (Gives.Count > 0) s += ", " + string.Join(" and ", Gives.ToArray()) + (Gives.Count > 1 ? " are" : " is") + " soft and not in the way";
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
        public string Problem, Hits, Slip;
        public string Fault { get { return Slip != null ? Slip : Problem != null || Free ? null : !Starts ? string.Join(" and ", Ask.Parts.ToArray()) + " already cuts into " + Hits + " before it moves" : string.Join(" and ", Ask.Parts.ToArray()) + " hits " + Hits + " after " + Ask.Stage(HitAt); } }
        public bool Free, Starts = true, Rubs;
        public double HitAt = 1, Least = double.NaN, LeastAt;
        readonly List<Contact> clicks = new List<Contact>();
        bool stuck, printed;
        public string Snug { get { return Problem == null && Free && !Rubs && printed && Ask.Snap <= 0 && Least >= 0.002 && Least < 0.145 ? LeastPair + " pass each other with only " + ModelCheck.Mm(Least) + " mm of room and may bind: printed parts that move need about 0.2 mm on each side" : null; } }
        public Vec3 HitPoint, LeastPoint;
        public Mesh Still;
        public readonly List<KeyValuePair<Mesh, MoveAsk>> Moving = new List<KeyValuePair<Mesh, MoveAsk>>();
        public readonly List<string> Carried = new List<string>(), Along = new List<string>();
        public string LeastPair, RubPair;

        sealed class Mover { public PartBody Body; public MoveAsk Ask; }

        sealed class Pair { public Mover A, B; public PartBody Still; public bool Touch; public List<Vec3> Lifts; public int[] Seed; public string Names { get { return A.Body.Name + " and " + Other; } } public string Other { get { return Still != null ? Still.Name : B.Body.Name; } } }

        readonly List<Taken> takes = new List<Taken>();
        readonly List<Mover> movers = new List<Mover>();
        readonly List<Pair> pairs = new List<Pair>();

        internal List<MoveAsk> Asks { get { List<MoveAsk> l = new List<MoveAsk> { Ask }; l.AddRange(Ask.With); return l; } }

        internal List<List<PartBody>> Groups()
        {
            List<List<PartBody>> l = new List<List<PartBody>>();
            if (Problem == null) foreach (MoveAsk a in Asks) l.Add(movers.FindAll(delegate(Mover m) { return m.Ask == a; }).ConvertAll(delegate(Mover m) { return m.Body; }));
            l.RemoveAll(delegate(List<PartBody> g) { return g.Count == 0; });
            return l;
        }

        static readonly System.Text.RegularExpressions.Regex Fastener = new System.Text.RegularExpressions.Regex(@"\b(screws?|bolts?|(?:lock)?nuts?|washers?|pins?|inserts?|dowels?|rivets?|nails?|anchors?|wall ?plugs?|studs?|circlips?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        public static bool Fastens(PartBody b) { return b.Bought != null && (Together.Fixes(b) || Fastener.IsMatch(b.Name) || Fastener.IsMatch(b.Bought)); }

        const double Slack = 0.05;

        public IEnumerable<string[]> Passed()
        {
            if (!Free || Problem != null) yield break;
            foreach (Pair p in pairs) { yield return new[] { p.A.Body.Name, p.Other }; yield return new[] { p.Other, p.A.Body.Name }; }
        }

        public static MoveCheck Of(MoveAsk ask, List<PartBody> bodies)
        {
            MoveCheck c = new MoveCheck { Ask = ask };
            c.Run(bodies);
            return c;
        }

        static List<PartBody> Named(MoveAsk ask, List<PartBody> bodies, out string problem)
        {
            List<PartBody> go = new List<PartBody>();
            problem = null;
            foreach (string n in ask.Parts)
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
                    problem = "there is no part named \"" + n + "\"" + (known.Count == 0 ? "; wrap it in part(\"" + n + "\") { ... }" : "; the parts are " + string.Join(", ", known.ToArray()));
                    return null;
                }
                go.Add(b);
            }
            return go;
        }

        void Take(List<PartBody> bodies)
        {
            List<Mover> named = new List<Mover>(movers);
            foreach (PartBody b in bodies)
            {
                if (!Fastens(b) || movers.Exists(delegate(Mover m) { return m.Body == b; })) continue;
                Vec3 mid = b.Index.Bounds.Center, p, q;
                double close = 0.4;
                MoveAsk with = null;
                foreach (Mover m in named)
                    if (m.Body.Index.Bounds.Overlaps(new Box3(mid, mid), 1))
                    {
                        double d = TriDist.Min(m.Body.Index, b.Index, out p, out q);
                        if (d < close) { close = d; with = m.Ask; }
                    }
                if (with == null || bodies.Exists(delegate(PartBody s) { return s != b && !s.Ghost && !Fastens(s) && !named.Exists(delegate(Mover m) { return m.Body == s; }) && s.Index.Bounds.Overlaps(b.Index.Bounds, close) && TriDist.Min(s.Index, b.Index, out p, out q) <= close; })) continue;
                movers.Add(new Mover { Body = b, Ask = with });
                Carried.Add(b.Name);
            }
        }

        List<MoveAsk> Centred(MoveAsk ask, List<PartBody> bodies)
        {
            List<MoveAsk> l = new List<MoveAsk>();
            List<PartBody> go = Named(ask, bodies, out Problem);
            if (go == null) return null;
            bool alike = go.Count > 1 && ask.Parts.Count == 1;
            foreach (PartBody b in go)
            {
                Vec3 at;
                if (ask != Ask && !alike && Ask.Turn != 0 && !Ask.Own && ask.Beside(Ask) && !MoveAsk.Middle(b, ask.Axis, out at) && Round(b, Ask)) { ask.About = Ask.About; break; }
                if (!MoveAsk.Middle(b, ask.Axis, out at))
                {
                    string sits;
                    if (!Spindle(b, ask.Axis, bodies, out at, out sits)) { Problem = b.Name + " isn't round, so its turn needs about: a point on the axis it turns around, like [0, 40, 20]" + (sits == null ? "" : ". It could turn on " + sits); return null; }
                    if (!alike) ask.Sits = sits;
                }
                if (!alike) { ask.About = at; break; }
                l.Add(ask.One(b, at));
            }
            if (!alike) l.Add(ask);
            ask.Own = false;
            return l;
        }

        static bool Spindle(PartBody b, Vec3 axis, List<PartBody> bodies, out Vec3 at, out string sits)
        {
            at = new Vec3(0, 0, 0);
            sits = null;
            List<KeyValuePair<Vec3, string>> l = new List<KeyValuePair<Vec3, string>>();
            Action<RoundThings.Bore, string> add = delegate(RoundThings.Bore h, string what)
            {
                foreach (KeyValuePair<Vec3, string> k in l) { Vec3 d = k.Key - h.Mid; if ((d - axis * d.Dot(axis)).Length < 0.3) return; }
                l.Add(new KeyValuePair<Vec3, string>(h.Mid, what));
            };
            foreach (RoundThings.Bore h in RoundThings.Bores(b.Mesh, true))
                if (Math.Abs(h.Dir.Dot(axis)) > 0.999)
                    foreach (PartBody o in bodies) if (o != b && Drive.Fills(o, h, h.Core)) { add(h, "its " + ModelCheck.Mm(h.Wide) + " mm hole on " + (o.Kin ?? o.Name)); break; }
            foreach (PartBody o in bodies)
                if (o != b && o.Mesh.Triangles.Count < 250000 && o.Index.Bounds.Overlaps(b.Index.Bounds, 0.5))
                    foreach (RoundThings.Bore h in RoundThings.Bores(o.Mesh, true))
                        if (Math.Abs(h.Dir.Dot(axis)) > 0.999 && Drive.Fills(b, h, h.Core)) add(h, "the " + ModelCheck.Mm(h.Wide) + " mm hole of " + o.Name);
            Vec3 heart = b.Index.Bounds.Center, sum = new Vec3(0, 0, 0);
            double all = 0;
            foreach (int[] t in b.Mesh.Triangles)
            {
                Vec3 p = b.Mesh.Vertices[t[0]], q = b.Mesh.Vertices[t[1]], r = b.Mesh.Vertices[t[2]];
                double v = p.Dot(q.Cross(r));
                all += v;
                sum += (p + q + r) * (v / 4);
            }
            if (Math.Abs(all) > 1e-6) heart = sum / all;
            Func<Vec3, double> off = delegate(Vec3 p) { Vec3 d = p - heart; return (d - axis * d.Dot(axis)).Length; };
            l.Sort(delegate(KeyValuePair<Vec3, string> x, KeyValuePair<Vec3, string> y) { return off(x.Key).CompareTo(off(y.Key)); });
            double size = b.Index.Bounds.Size.Length;
            if (l.Count == 1 || l.Count > 1 && off(l[0].Key) < 0.06 * size && off(l[1].Key) > 0.12 * size + 2 * off(l[0].Key)) { at = l[0].Key; sits = l[0].Value; return true; }
            double close = 0.03 * size, thin = 0;
            foreach (PartBody o in bodies)
                if (o.Mesh.Triangles.Count < 250000 && o.Index.Bounds.Overlaps(b.Index.Bounds, 0.05 * size))
                    foreach (RoundThings.Bore h in RoundThings.Axes(o.Mesh))
                        if (Math.Abs(h.Dir.Dot(axis)) > 0.999 && (off(h.Mid) < close - 0.001 || sits != null && off(h.Mid) < close + 0.01 && Math.Abs(h.Wide) < thin)) { close = Math.Min(close, off(h.Mid)); thin = Math.Abs(h.Wide); at = h.Mid; sits = (o == b ? "its own" : "the") + " " + ModelCheck.Mm(Math.Abs(h.Wide)) + " mm " + (h.Wide > 0 ? "hole" : "round") + (o == b ? "" : " of " + (o.Kin ?? o.Name)); }
            if (sits != null) return true;
            if (l.Count == 0) return false;
            sits = string.Join(" or ", l.GetRange(0, Math.Min(4, l.Count)).ConvertAll(delegate(KeyValuePair<Vec3, string> k) { return ModelCheck.P(k.Key) + " (" + k.Value + ")"; }).ToArray());
            return false;
        }

        static bool Round(PartBody b, MoveAsk axis)
        {
            Box3 x = b.Index.Bounds;
            Vec3 c = x.Center, p = axis.About + axis.Axis * (c - axis.About).Dot(axis.Axis);
            return p.X >= x.Min.X && p.X <= x.Max.X && p.Y >= x.Min.Y && p.Y <= x.Max.Y && p.Z >= x.Min.Z && p.Z <= x.Max.Z;
        }

        static bool Pinned(PartBody planet, MoveAsk axis, List<PartBody> on)
        {
            Vec3 u = (Math.Abs(axis.Axis.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0)).Cross(axis.Axis).Normalized, v = axis.Axis.Cross(u);
            double lo = double.MaxValue, hi = -double.MaxValue, far = 0;
            foreach (Vec3 p in planet.Mesh.Vertices) { Vec3 r = p - axis.About; double a = r.Dot(axis.Axis); lo = Math.Min(lo, a); hi = Math.Max(hi, a); far = Math.Max(far, (r - axis.Axis * a).Length); }
            int hits = 0;
            for (int i = 0; i < 13; i++)
            {
                Vec3 mid = axis.About + axis.Axis * (lo + (hi - lo) * (i + 0.5) / 13);
                bool solid = planet.Index.Contains(mid), held = false;
                foreach (PartBody b in on)
                    for (int k = 0; k < 14 && !held; k++)
                    {
                        double r = far * 0.05 * k;
                        int round = 0;
                        for (int q = 0; q < 6; q++)
                        {
                            Vec3 p = mid + (u * Math.Cos(q * Math.PI / 3 + 0.3) + v * Math.Sin(q * Math.PI / 3 + 0.3)) * r;
                            if (b.Index.Contains(p) && (!solid || !planet.Index.Contains(p))) round++;
                        }
                        held = round > 4;
                    }
                if (held) hits++;
            }
            return hits > 0;
        }

        List<PartBody> Own(MoveAsk a) { return movers.FindAll(delegate(Mover m) { return m.Ask == a; }).ConvertAll(delegate(Mover m) { return m.Body; }); }

        const string Stages2 = "planets that ride on more than one carrier, or a carrier that drives other wheels, can't be worked out in one move here: check each stage by itself, with the carrier held still";

        bool Rides(List<PartBody> bodies, List<PartBody> stay)
        {
            MoveAsk lead = Ask;
            if (lead.Turn == 0 || lead.Slide.Length > 0 || lead.Snap > 0 || stay.Count == 0 || lead.With.Count == 0) return false;
            if (lead.With.Exists(delegate(MoveAsk a) { return !a.Driven || a.Rests || !a.Beside(lead); })) return false;
            List<MoveAsk> planets = lead.With.FindAll(delegate(MoveAsk a) { return a.Aside(lead) > 0.5; }), mains = lead.With.FindAll(delegate(MoveAsk a) { return a.Aside(lead) <= 0.5; });
            if (planets.Count == 0) return false;
            List<MoveAsk> may = new List<MoveAsk> { lead };
            may.AddRange(mains);
            Func<MoveAsk, MoveAsk, bool> rides = delegate(MoveAsk p, MoveAsk c) { return Own(p).Exists(delegate(PartBody b) { return Pinned(b, p, Own(c)); }); };
            MoveAsk carrier = may.Find(delegate(MoveAsk c) { return planets.TrueForAll(delegate(MoveAsk p) { return rides(p, c); }); });
            if (carrier == null)
            {
                if (!planets.Exists(delegate(MoveAsk p) { return may.Exists(delegate(MoveAsk c) { return rides(p, c); }); })) return false;
                Problem = Stages2;
                return true;
            }
            List<PartBody> use = bodies.FindAll(delegate(PartBody b) { return stay.Contains(b) || movers.Exists(delegate(Mover m) { return m.Body == b; }); });
            MoveAsk fixedOnes = new MoveAsk { Turn = 1, Driven = true, Axis = lead.Axis, About = lead.About }, world = null, head = null;
            MoveCheck inner = null;
            double scale = 1;
            const int N = 720;
            double[] at = new double[N + 1];
            Func<double, double> led = null;
            for (int turn = 0; turn < 3; turn++)
            {
                head = carrier == lead ? new MoveAsk { Turn = -lead.Turn, Axis = lead.Axis, About = lead.About } : lead.Like(Own(lead), lead.Turn * scale);
                if (carrier == lead) foreach (PartBody b in stay) head.Parts.Add(b.Name);
                foreach (MoveAsk p in planets) head.With.Add(p.Like(Own(p), 1));
                world = carrier == lead ? null : fixedOnes.Like(stay, 1);
                if (world != null) head.With.Add(world);
                foreach (MoveAsk m in mains) if (m != carrier) head.With.Add(m.Like(Own(m), 1));
                inner = Of(head, use);
                if (inner.Problem != null)
                {
                    string own = string.Join(" and ", (world ?? head).Parts.ToArray());
                    Problem = inner.Problem.StartsWith(own + " already cuts into what drives it where it is modelled", StringComparison.Ordinal) ? "the planets already cut into " + own + " where they are modelled" + inner.Problem.Substring((own + " already cuts into what drives it where it is modelled").Length) : inner.Problem;
                    return true;
                }
                if (world == null) break;
                MoveAsk w = world, h = head;
                led = delegate(double t) { return (h.Turn * t - w.Goes(t)) / lead.Turn; };
                double end = led(Math.Min(1, inner.HitAt));
                if (inner.HitAt < 1 || end >= 0.999) break;
                if (Math.Abs(end) < 0.02 || turn == 2) { Problem = "it turns the planets, but hardly anything comes out at the carrier"; return true; }
                scale = Math.Max(-8, Math.Min(8, scale / end * 1.02));
            }
            for (int j = 0, i = 0; j <= N; j++)
            {
                double want = j / (double)N;
                if (world == null) { at[j] = want; continue; }
                while (i < N && led((i + 1) / (double)N) < want) i++;
                double a = i / (double)N, b = Math.Min(1, (i + 1) / (double)N), la = led(a), lb = led(b);
                at[j] = lb - la < 1e-9 ? a : Math.Min(1, a + (b - a) * Math.Max(0, Math.Min(1, (want - la) / (lb - la))));
            }
            Func<double, double> far = delegate(double t) { return world == null ? t : led(t); }, real = delegate(double t) { return Math.Max(0, Math.Min(1, far(t))); };
            Func<double, double> back = delegate(double t) { return world == null ? lead.Turn * t : -world.Goes(t); };
            List<MoveAsk> did = head.With;
            foreach (MoveAsk a in lead.With)
            {
                int k = planets.IndexOf(a);
                bool planet = k >= 0;
                if (!planet) k = a == carrier ? did.IndexOf(world) : planets.Count + (world == null ? 0 : 1) + mains.FindAll(delegate(MoveAsk m) { return m != carrier; }).IndexOf(a);
                MoveAsk from = did[k];
                double same = a.Axis.Dot(lead.Axis) < 0 ? -1 : 1;
                if (k < inner.takes.Count) takes.Add(inner.takes[k].As(a, Own(a), at, delegate(double t) { return planet ? from.Goes(t) : a == carrier ? same * back(t) : from.Goes(t) + same * back(t); }, far, a == carrier, planet ? string.Join(" and ", carrier.Parts.ToArray()) : null));
                if (k < inner.takes.Count) a.Track = takes[takes.Count - 1].Way;
                if (planet) a.On = carrier;
            }
            Free = inner.Free; Starts = inner.Starts; HitAt = inner.Free ? 1 : real(inner.HitAt); Hits = inner.Hits;
            if (Hits != null && world != null && Hits.StartsWith(string.Join(" and ", world.Parts.ToArray()), StringComparison.Ordinal)) Hits = (inner.takes.Count > did.IndexOf(world) && inner.takes[did.IndexOf(world)].JamBy != null ? inner.takes[did.IndexOf(world)].JamBy + ", which jams against " : "the planets, which jam against ") + (stay.Count > 3 ? "what stands still" : string.Join(" and ", world.Parts.ToArray())) + ",";
            Rubs = inner.Rubs; RubPair = inner.RubPair; Least = inner.Least; LeastAt = real(inner.LeastAt); LeastPair = inner.LeastPair; printed = inner.printed; Along.AddRange(inner.Along);
            if (HitAt < 1) foreach (Taken k in takes) if (k.Jam < 0) k.Jam = HitAt;
            HitPoint = carrier.At(HitAt).Apply(inner.HitPoint);
            LeastPoint = carrier.At(LeastAt).Apply(inner.LeastPoint);
            return true;
        }

        void Run(List<PartBody> bodies)
        {
            if (Ask.Own)
            {
                List<MoveAsk> l = Centred(Ask, bodies);
                if (l == null) return;
                if (l[0] != Ask) { Ask.Parts.Clear(); Ask.Parts.AddRange(l[0].Parts); Ask.About = l[0].About; l.RemoveAt(0); Ask.With.InsertRange(0, l); }
            }
            for (int i = 0; i < Ask.With.Count; i++)
            {
                if (!Ask.With[i].Own) continue;
                List<MoveAsk> l = Centred(Ask.With[i], bodies);
                if (l == null) return;
                Ask.With.RemoveAt(i);
                Ask.With.InsertRange(i, l);
                i += l.Count - 1;
            }
            for (int i = 0; i < Ask.With.Count; i++)
            {
                MoveAsk q = Ask.With[i];
                if (Ask.Driven || q.Driven || Ask.Snap != q.Snap || (Ask.Slide - q.Slide).Length > 1e-6) continue;
                Vec3 off = q.About - Ask.About;
                bool same = Ask.Turn == 0 && q.Turn == 0 || Math.Abs(Ask.Axis.Dot(q.Axis)) > 0.99999 && Math.Abs(Ask.Turn - q.Turn * Math.Sign(Ask.Axis.Dot(q.Axis))) < 1e-6 && (off - Ask.Axis * off.Dot(Ask.Axis)).Length < 0.02;
                if (!same) continue;
                foreach (string n in q.Parts) if (!Ask.Parts.Contains(n)) Ask.Parts.Add(n);
                foreach (string n in q.Past) if (!Ask.Past.Contains(n)) Ask.Past.Add(n);
                Ask.With.RemoveAt(i--);
            }
            List<MoveAsk> all = new List<MoveAsk> { Ask };
            all.AddRange(Ask.With);
            foreach (MoveAsk ask in all)
            {
                List<PartBody> go = Named(ask, bodies, out Problem);
                if (go == null) return;
                foreach (PartBody b in go)
                {
                    if (movers.Exists(delegate(Mover m) { return m.Body == b; })) { Problem = b.Name + " is in this move twice"; return; }
                    movers.Add(new Mover { Body = b, Ask = ask });
                }
            }
            Take(bodies);
            List<PartBody> stay = bodies.FindAll(delegate(PartBody b) { return !movers.Exists(delegate(Mover m) { return m.Body == b; }) && !Ask.Past.Exists(delegate(string n) { return string.Equals(n, b.Name, StringComparison.OrdinalIgnoreCase) || string.Equals(n, b.Kin, StringComparison.OrdinalIgnoreCase); }); });
            foreach (PartBody b in stay) if (b.Soft && !Ask.Gives.Contains(b.Kin ?? b.Name)) Ask.Gives.Add(b.Kin ?? b.Name);
            stay.RemoveAll(delegate(PartBody b) { return b.Soft; });
            bool rides = Rides(bodies, stay);
            if (Problem != null) return;
            foreach (MoveAsk ask in all)
            {
                if (!ask.Driven || rides) continue;
                List<KeyValuePair<PartBody, MoveAsk>> push = new List<KeyValuePair<PartBody, MoveAsk>>();
                foreach (Mover m in movers) if (m.Ask != ask && (!m.Ask.Driven || m.Ask.Track != null)) push.Add(new KeyValuePair<PartBody, MoveAsk>(m.Body, m.Ask));
                List<PartBody> own = movers.FindAll(delegate(Mover m) { return m.Ask == ask; }).ConvertAll(delegate(Mover m) { return m.Body; });
                Taken k = Taken.Of(ask.Resting(false), own, push, stay, 0);
                if (k.Problem == null && (ask.Rests || k.Open))
                {
                    Taken back = Taken.Of(ask.Resting(true), own, push, stay, -k.Pushes);
                    if (ask.Rests) k = back; else if (back.Problem == null && !back.Fell) k.Back = back;
                }
                takes.Add(k);
                ask.Track = k.Way;
                if (k.Problem != null) { Problem = k.Problem; return; }
                if (k.Jam < 0) continue;
                HitAt = k.Jam; Hits = string.Join(" and ", ask.Parts.ToArray()) + ", which can't get out of the way" + (k.JamBy == null || !stay.Exists(delegate(PartBody b) { return b.Name == k.JamBy; }) ? "" : " because of " + k.JamBy) + ","; HitPoint = k.JamAt;
                break;
            }
            double speed = 0, second = 0;
            foreach (MoveAsk ask in all)
            {
                Mesh part = Joined(movers.FindAll(delegate(Mover m) { return m.Ask == ask; }).ConvertAll(delegate(Mover m) { return m.Body; }));
                Moving.Add(new KeyValuePair<Mesh, MoveAsk>(part, ask));
                double s = ask.Slide.Length;
                if (ask.Turn != 0)
                {
                    double far = 0;
                    foreach (Vec3 v in part.Vertices) { Vec3 a = v - ask.About; far = Math.Max(far, (a - ask.Axis * a.Dot(ask.Axis)).Length); }
                    s += far * Math.Abs(ask.Turn) * Math.PI / 180;
                }
                if (ask.Driven && ask.Track != null) { double fast = 0; for (int i = 1; i < ask.Track.Length; i++) fast = Math.Max(fast, Math.Abs(ask.Track[i] - ask.Track[i - 1])); s *= fast * (ask.Track.Length - 1); }
                if (s > speed) { second = speed; speed = s; } else second = Math.Max(second, s);
            }
            Still = Joined(stay);
            foreach (Mover m in movers)
            {
                foreach (PartBody b in stay) pairs.Add(new Pair { A = m, Still = b });
                foreach (Mover o in movers) if (o.Ask != m.Ask && !o.Ask.Driven && !m.Ask.Driven && movers.IndexOf(o) > movers.IndexOf(m)) pairs.Add(new Pair { A = m, B = o });
            }
            if (HitAt < 1 || rides) return;
            if (pairs.Count == 0 && takes.Count > 0) { Free = true; return; }
            if (pairs.Count == 0) { Problem = "nothing else is in the model for it to move against"; return; }
            speed = Math.Max(speed + second, 1e-6);
            string who;
            Vec3 at;
            double begin = Ask.Snap <= 0 ? 0 : Math.Min(0.9, Ask.Snap / Math.Max(1e-9, Ask.Turn != 0 ? Math.Abs(Ask.Turn) : Ask.Slide.Length));
            for (int k = 0; k <= 12 && begin > 0; k++) Press(begin * k / 12);
            if (Crosses(begin, out who, out at)) { Starts = begin > 0; stuck = begin > 0; HitAt = begin; Hits = who; HitPoint = at; return; }
            foreach (Pair p in pairs)
            {
                Vec3 u, v;
                MeshIndex one = new MeshIndex(p.A.Body.Index, p.A.Ask.At(begin)), two = p.Still != null ? p.Still.Index : new MeshIndex(p.B.Body.Index, p.B.Ask.At(begin));
                p.Touch = Apart(one.Bounds, two.Bounds) < 0.002 && TriDist.Min(one, two, out u, out v) < 0.002;
                if (p.Touch) Along.Add(p.Names);
            }
            const double Grid = 1 / 24.0;
            double small = Math.Min(0.05, Math.Max(1 / 160.0, 0.25 / speed)), t = begin, last = begin;
            int rubs = 0, steps = 0;
            for (; ; steps++)
            {
                Vec3 near;
                Pair pair;
                double d = Gap(t, out near, out pair);
                if (double.IsNaN(Least) || d < Least - 1e-9) { Least = d; LeastAt = t; LeastPoint = near; LeastPair = pair == null ? null : pair.Names; printed = pair != null && pair.A.Body.Bought == null && (pair.Still ?? pair.B.Body).Bought == null; }
                if (d < 0.002 && pair != null) RubPair = pair.Names;
                if (d < 0.002 || Along.Count > 0)
                {
                    if (d < 0.002) rubs++;
                    if (Crosses(t, out who, out at, d >= 0.002))
                    {
                        double lo = last, hi = t;
                        for (int k = 0; k < 7; k++)
                        {
                            double mid = (lo + hi) / 2;
                            string w;
                            Vec3 p;
                            if (Crosses(mid, out w, out p)) { hi = mid; who = w; at = p; } else lo = mid;
                        }
                        HitAt = hi; Hits = who; HitPoint = at;
                        return;
                    }
                }
                last = t;
                if (t >= 1) break;
                t = Math.Min(1, t + Math.Min(Along.Count > 0 ? Grid : 1, Math.Max(small, 0.9 * d / speed)));
            }
            Free = true;
            Rubs = rubs > 1 + steps / 2;
        }

        double Gap(double t, out Vec3 at, out Pair who)
        {
            double best = double.MaxValue;
            at = new Vec3(0, 0, 0);
            who = null;
            Dictionary<Mover, MeshIndex> now = new Dictionary<Mover, MeshIndex>();
            foreach (Mover m in movers) now[m] = new MeshIndex(m.Body.Index, m.Ask.At(t));
            List<KeyValuePair<double, Pair>> order = new List<KeyValuePair<double, Pair>>();
            foreach (Pair p in pairs) if (!p.Touch) order.Add(new KeyValuePair<double, Pair>(Apart(now[p.A].Bounds, p.Still != null ? p.Still.Index.Bounds : now[p.B].Bounds), p));
            order.Sort(delegate(KeyValuePair<double, Pair> x, KeyValuePair<double, Pair> y) { return x.Key.CompareTo(y.Key); });
            foreach (KeyValuePair<double, Pair> o in order)
            {
                if (o.Key >= best) break;
                Vec3 p, q;
                double d = TriDist.Min(now[o.Value.A], o.Value.Still != null ? o.Value.Still.Index : now[o.Value.B], best, 2e-9, ref o.Value.Seed, out p, out q);
                if (d < best) { best = d; at = q; who = o.Value; }
            }
            return best;
        }

        static double Apart(Box3 a, Box3 b)
        {
            double x = Math.Max(0, Math.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X)), y = Math.Max(0, Math.Max(a.Min.Y - b.Max.Y, b.Min.Y - a.Max.Y)), z = Math.Max(0, Math.Max(a.Min.Z - b.Max.Z, b.Min.Z - a.Max.Z));
            return Math.Sqrt(x * x + y * y + z * z);
        }

        void Press(double t)
        {
            foreach (Pair p in pairs)
            {
                Solid moved = p.A.Body.Solid.Transform(p.A.Ask.At(t)), other = p.Still != null ? p.Still.Solid : p.B.Body.Solid.Transform(p.B.Ask.At(t));
                if (!moved.Bounds.Overlaps(other.Bounds, 0)) continue;
                Solid both = moved.Intersection(other);
                if (both.IsEmpty) continue;
                if (both.Volume <= Slack) continue;
                foreach (Contact c in Contacts.Pieces(both.ToMesh()))
                {
                    if (c.Deep < 0.02) continue;
                    Contact old = clicks.Find(delegate(Contact o) { return o.Box.Overlaps(c.Box, 1); });
                    if (old == null) { clicks.Add(c); continue; }
                    if (c.Deep > old.Deep) { old.Deep = c.Deep; old.At = c.At; }
                    old.Box = new Box3(Vec3.Min(old.Box.Min, c.Box.Min), Vec3.Max(old.Box.Max, c.Box.Max));
                }
            }
        }

        readonly Dictionary<PartBody, List<Vec3>> spots = new Dictionary<PartBody, List<Vec3>>();

        List<Vec3> Spots(PartBody b)
        {
            List<Vec3> l;
            if (spots.TryGetValue(b, out l)) return l;
            spots[b] = l = new List<Vec3>();
            Mesh m = b.Mesh;
            int[] up = new int[m.Vertices.Count];
            for (int i = 0; i < up.Length; i++) up[i] = i;
            Func<int, int> top = delegate(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; };
            foreach (int[] t in m.Triangles) { int a = top(t[0]); up[top(t[1])] = a; up[top(t[2])] = a; }
            HashSet<int> seen = new HashSet<int>();
            foreach (int[] t in m.Triangles) if (seen.Add(top(t[0]))) l.Add(m.Vertices[t[0]]);
            return l;
        }

        static void Sides(MoveAsk a, List<Vec3> into)
        {
            const double By = 0.02;
            if (a.Turn != 0) { into.Add(a.Axis * By); into.Add(a.Axis * -By); }
            if (a.Slide.Length < 1e-9) return;
            Vec3 way = a.Slide.Normalized, u = way.Cross(Math.Abs(way.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0)).Normalized * By, v = way.Cross(u);
            foreach (Vec3 s in new[] { v, -v, u, -u, u + v, u - v, -u + v, -u - v }) into.Add(s);
        }

        static bool Slips(Pair p, double t)
        {
            PartBody other = p.Still ?? p.B.Body;
            Mat4 go = p.A.Ask.At(t);
            Mat4 to = p.Still == null ? p.B.Ask.At(t).Back() : Mat4.Identity;
            if (p.Lifts == null) { p.Lifts = new List<Vec3>(); Sides(p.A.Ask, p.Lifts); if (p.Still == null) Sides(p.B.Ask, p.Lifts); }
            for (int i = 0; i < p.Lifts.Count; i++)
            {
                Vec3 l = p.Lifts[i], at;
                Mat4 rel = to * Mat4.Translate(l.X, l.Y, l.Z) * go;
                if (TriDist.Near(other.Index, p.A.Body.Index, rel, 0.002, out at)) continue;
                if (i > 0) { p.Lifts.RemoveAt(i); p.Lifts.Insert(0, l); }
                return true;
            }
            return false;
        }

        bool Within(Pair p, double t)
        {
            PartBody other = p.Still ?? p.B.Body;
            Mat4 go = p.A.Ask.At(t);
            if (p.Touch) { Vec3 l = p.Lifts[0]; go = Mat4.Translate(l.X, l.Y, l.Z) * go; }
            if (p.Still == null) go = p.B.Ask.At(t).Back() * go;
            Mat4 back = go.Back();
            return Spots(p.A.Body).Exists(delegate(Vec3 v) { return other.Index.Contains(go.Apply(v)); }) || Spots(other).Exists(delegate(Vec3 v) { return p.A.Body.Index.Contains(back.Apply(v)); });
        }

        bool Crosses(double t, out string who, out Vec3 at, bool apart = false)
        {
            Dictionary<Mover, Solid> now = new Dictionary<Mover, Solid>();
            foreach (Mover m in movers) now[m] = m.Body.Solid.Transform(m.Ask.At(t));
            foreach (Pair p in pairs)
            {
                if (apart && (!p.Touch || Slips(p, t)) && !Within(p, t)) continue;
                Solid other = p.Still != null ? p.Still.Solid : now[p.B];
                if (now[p.A].Bounds.Overlaps(other.Bounds, 0) && PartBody.Overlap(now[p.A], other, out at) > Slack) { who = (Carried.Contains(p.A.Body.Name) ? p.A.Body.Name + " against " : "") + p.Other; return true; }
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
            if (Free) foreach (Taken k in takes) { double[] s = k.Span; if (s != null) return new List<double> { s[0], s[0] + (s[1] - s[0]) / 3, s[0] + (s[1] - s[0]) * 2 / 3, s[1] }; }
            if (Free) return new List<double> { 0, 1 / 3.0, 2 / 3.0, 1 };
            return HitAt < 0.02 ? new List<double> { 0, HitAt, 0.5, 1 } : new List<double> { 0, HitAt / 2, HitAt, 1 };
        }

        string Clicked()
        {
            clicks.Sort(delegate(Contact x, Contact y) { return x.Deep.CompareTo(y.Deep); });
            if (clicks.Count == 0 || clicks[clicks.Count - 1].Deep < 0.1) return "nothing touches in the first " + ModelCheck.Mm(Ask.Snap) + (Ask.Turn != 0 ? " degrees" : " mm") + ", so it won't click";
            double usual = clicks[(clicks.Count - 1) / 2].Deep, most = Math.Max(0.8, 2.5 * usual);
            List<Contact> snaps = clicks.FindAll(delegate(Contact c) { return c.Deep <= most; }), hits = clicks.FindAll(delegate(Contact c) { return c.Deep > most; });
            string s = "at first it presses past ";
            if (snaps.Count > 0) s += (snaps.Count == 1 ? "one catch, " : snaps.Count + " catches, ") + ModelCheck.Mm(snaps[0].Deep) + (snaps[snaps.Count - 1].Deep - snaps[0].Deep < 0.05 ? "" : " to " + ModelCheck.Mm(snaps[snaps.Count - 1].Deep)) + " mm deep, near " + Contacts.Places(snaps, 6);
            if (hits.Count > 0) s += (snaps.Count > 0 ? ", and runs " : "a place ") + ModelCheck.Mm(hits[hits.Count - 1].Deep) + " mm deep into something near " + Contacts.Places(hits, 4) + ", which is more than a catch gives (0.2 to 0.6 mm clicks well): that has to move out of the way";
            return s;
        }

        public string Report()
        {
            string s = Told();
            List<string> told = new List<string>();
            List<List<string>> whose = new List<List<string>>();
            foreach (Taken k in takes)
            {
                if (k.Problem != null) continue;
                string t = k.Says(Ask, "\u0001"), n = k.Name;
                int at = told.IndexOf(t);
                if (at < 0) { told.Add(t); whose.Add(new List<string> { n }); } else whose[at].Add(n);
            }
            for (int i = 0; i < told.Count; i++)
            {
                List<string> w = whose[i];
                string t = told[i];
                if (w.Count == 1) t = t.Replace("\u0001", w[0]);
                else t = Regex.Replace(t, "^\u0001 (is|doesn't|goes)", delegate(Match m) { return string.Join(", ", w.GetRange(0, w.Count - 1).ToArray()) + " and " + w[w.Count - 1] + ", all alike: each " + m.Groups[1].Value; }).Replace("\u0001", "it");
                s = s.TrimEnd('.') + ". " + t;
            }
            return Slip == null ? s : s.TrimEnd('.') + ". But " + Slip + ".";
        }

        string Shaft()
        {
            if (Ask.Turn == 0 || Free || !Starts || string.IsNullOrEmpty(Hits)) return null;
            foreach (Pair p in pairs)
            {
                if (p.Still == null || p.A.Ask != Ask || !Hits.EndsWith(p.Still.Name, StringComparison.Ordinal)) continue;
                Box3 b = p.A.Body.Mesh.Bounds;
                double lo = double.MaxValue, hi = -double.MaxValue;
                for (int k = 0; k < 8; k++)
                {
                    double x = (new Vec3((k & 1) == 0 ? b.Min.X : b.Max.X, (k & 2) == 0 ? b.Min.Y : b.Max.Y, (k & 4) == 0 ? b.Min.Z : b.Max.Z) - Ask.About).Dot(Ask.Axis);
                    lo = Math.Min(lo, x); hi = Math.Max(hi, x);
                }
                int inside = 0;
                for (int k = 0; k < 9; k++) if (p.Still.Index.Contains(Ask.About + Ask.Axis * (lo + (hi - lo) * (k + 0.5) / 9))) inside++;
                if (inside > 4) return p.Still.Name;
            }
            return null;
        }

        string Idle()
        {
            if (Asks == null || Asks.Count < 2 || string.IsNullOrEmpty(Hits) || Asks.Exists(delegate(MoveAsk q) { return q.Parts.Contains(Hits) || q.Parts.Exists(delegate(string n) { return Hits.StartsWith(n + " ", StringComparison.Ordinal); }); })) return "";
            foreach (Pair p in pairs) if (p.Still != null && p.Still.Name == Hits) return " (" + Hits + " isn't in this move, so it stands still: name it under with, driven, if it should be pushed along)";
            return "";
        }

        string Told()
        {
            string s = "move: " + Ask.Says + (Carried.Count == 0 ? "" : " (" + string.Join(", ", Carried.ToArray()) + (Carried.Count == 1 ? " sits in it and goes along)" : " sit in it and go along)")) + ": ";
            if (Problem != null) return s + Problem;
            if (!Starts) return s + "it can't start, because it already overlaps " + Hits + " where it is modelled, near " + ModelCheck.P(HitPoint);
            if (stuck) return s + Clicked() + "; after " + Ask.Stage(HitAt) + ", where the snap should be over, it still overlaps " + Hits + " near " + ModelCheck.P(HitPoint) + ": give snap a longer way if the catch isn't past by then, or clear what is in the way";
            if (!Free && Hits != null && Shaft() != null) return s + "free up to " + Ask.Stage(HitAt) + ", then it hits " + Hits + " near " + ModelCheck.P(HitPoint) + ". " + Shaft() + " runs through it on the same axis: if the two turn together, name both in part";
            if (!Free) return s + (Ask.Snap > 0 ? Clicked() + ", then " : "") + (HitAt < 0.005 ? "it is blocked right away by " : "free up to " + Ask.Stage(HitAt) + ", then it hits ") + Hits + " near " + ModelCheck.P(HitPoint) + Idle();
            if (Ask.Snap > 0) s += Clicked() + ", after that ";
            string along = Along.Count == 0 ? "" : "; touching from the start, like a shaft in its bearing: " + string.Join("; ", Along.GetRange(0, Math.Min(5, Along.Count)).ToArray()) + (Along.Count > 5 ? " and " + (Along.Count - 5) + " more" : "") + " (what should move freely needs 0.3 mm)";
            if (Rubs) return s + "free all the way, but " + RubPair + " rub along each other without any play; leave a gap of 0.3 mm or so to move freely" + along;
            return s + "free all the way" + (Least < 1e6 ? "; closest " + ModelCheck.Mm(Least) + " mm" + (LeastPair == null ? "" : ", between " + LeastPair + ",") + (LeastAt <= 0 ? " at the start" : " at " + Ask.Stage(LeastAt)) + ", near " + ModelCheck.P(LeastPoint) : "") + along;
        }
    }

    sealed class Taken
    {
        const double Skin = 0.003;
        public double[] Way;
        public double Jam = -1;
        public Vec3 JamAt;
        public string Problem, JamBy;
        readonly List<string> stands = new List<string>();
        readonly List<double[]> play = new List<double[]>();
        MoveAsk ask;
        List<PartBody> parts;
        List<KeyValuePair<PartBody, MoveAsk>> push;
        readonly List<MeshIndex> still = new List<MeshIndex>();
        double arm = 1, fine, most, last;
        Vec3 lift = new Vec3(0, 0, 0);
        double falls = -1;
        int down;
        bool late;
        public Taken Back;
        public bool Fell { get { return falls >= 0; } }

        public static Taken Of(MoveAsk ask, List<PartBody> parts, List<KeyValuePair<PartBody, MoveAsk>> push, List<PartBody> stay, int down)
        {
            Taken k = new Taken { ask = ask, parts = parts, push = push, down = down };
            k.Run(stay);
            return k;
        }

        string upon;

        internal Taken As(MoveAsk now, List<PartBody> own, double[] at, Func<double, double> goes, Func<double, double> real, bool turned, string on)
        {
            Taken k = new Taken { ask = now, parts = own, arm = arm, late = late, upon = on, Way = Array.ConvertAll(at, delegate(double t) { return goes(t); }) };
            if (Jam >= 0) k.Jam = Math.Max(0.0001, real(Jam));
            foreach (double[] p in play) if (real(p[0]) <= 1.0001) k.play.Add(new[] { Math.Max(0, Math.Min(1, real(p[0]))), turned ? p[2] : p[1], turned ? p[1] : p[2] });
            return k;
        }

        static double Reach(PartBody b, MoveAsk a)
        {
            double far = 0;
            if (a.Turn != 0) foreach (Vec3 v in b.Mesh.Vertices) { Vec3 r = v - a.About; far = Math.Max(far, (r - a.Axis * r.Dot(a.Axis)).Length); }
            return far;
        }

        static void Along(PartBody b, Vec3 d, ref double lo, ref double hi) { foreach (Vec3 v in b.Mesh.Vertices) { double x = v.Dot(d); lo = Math.Min(lo, x); hi = Math.Max(hi, x); } }

        bool Meets(PartBody b, MoveAsk a)
        {
            if (a.Driven || a.Turn == 0 || a.Slide.Length > 0) return true;
            if (ask.Turn != 0 ? Math.Abs(ask.Axis.Dot(a.Axis)) < 0.999999 : Math.Abs(ask.Slide.Normalized.Dot(a.Axis)) > 1e-6) return true;
            double lo = double.MaxValue, hi = -double.MaxValue, from = double.MaxValue, to = -double.MaxValue;
            foreach (PartBody p in parts) Along(p, a.Axis, ref lo, ref hi);
            Along(b, a.Axis, ref from, ref to);
            return from < hi + 0.1 && to > lo - 0.1;
        }

        Mat4[] Posed(double t) { return push.ConvertAll(delegate(KeyValuePair<PartBody, MoveAsk> p) { return p.Value.At(t); }).ToArray(); }

        bool Hit(Mat4[] by, double v, out Vec3 at)
        {
            Mat4 pose = Mat4.Translate(lift.X, lift.Y, lift.Z) * ask.Pose(v), back = pose.Back();
            foreach (PartBody b in parts)
            {
                for (int i = 0; i < by.Length; i++) if (TriDist.Near(b.Index, push[i].Key.Index, back * by[i], Skin, out at)) { at = pose.Apply(at); return true; }
                foreach (MeshIndex s in still) if (TriDist.Near(b.Index, s, back, Skin, out at)) { at = pose.Apply(at); return true; }
            }
            at = new Vec3(0, 0, 0);
            return false;
        }

        List<string> Hitting(Mat4[] by, double v, out Vec3 at)
        {
            Mat4 pose = Mat4.Translate(lift.X, lift.Y, lift.Z) * ask.Pose(v), back = pose.Back();
            List<string> l = new List<string>();
            Vec3 p;
            at = new Vec3(0, 0, 0);
            foreach (PartBody b in parts)
            {
                for (int i = 0; i < by.Length; i++) if (TriDist.Near(b.Index, push[i].Key.Index, back * by[i], Skin, out p)) { if (l.Count == 0) at = pose.Apply(p); if (!l.Contains(push[i].Key.Name)) l.Add(push[i].Key.Name); }
                for (int i = 0; i < still.Count; i++) if (TriDist.Near(b.Index, still[i], back, Skin, out p)) { if (l.Count == 0) at = pose.Apply(p); if (!l.Contains(stands[i])) l.Add(stands[i]); }
            }
            return l;
        }

        void Blame(Mat4[] by, double v, int way)
        {
            Vec3 at;
            List<string> all = Hitting(by, v, out at);
            for (int k = 0; k < 2; k++)
                for (double s = fine * 2; s <= most; s += fine * 2)
                {
                    List<string> l = Hitting(by, v + (k == 0 ? way : -way) * s, out at);
                    if (l.Count == 0 || all.TrueForAll(delegate(string n) { return l.Contains(n); })) continue;
                    JamAt = at;
                    JamBy = l[0];
                    return;
                }
        }

        bool Under(Mat4[] by, double v)
        {
            Mat4 back = (Mat4.Translate(lift.X, lift.Y, lift.Z) * ask.Pose(v)).Back();
            Vec3 at;
            foreach (PartBody b in parts) for (int i = 0; i < by.Length; i++) if (TriDist.Near(b.Index, push[i].Key.Index, back * by[i], Skin, out at)) return true;
            return false;
        }

        double Edge(Mat4[] by, double hit, double free)
        {
            Vec3 at;
            while (Math.Abs(free - hit) > fine / 12) { double mid = (hit + free) / 2; if (Hit(by, mid, out at)) hit = mid; else free = mid; }
            return free;
        }

        double Until(Mat4[] by, double from, int way, double step, double far)
        {
            double had = from;
            Vec3 at;
            for (int i = 0; Math.Abs(had - from) < far; i++)
            {
                double v = had + way * step * (i < 12 ? 1 : 2.5);
                if (Hit(by, v, out at)) return Edge(by, v, had);
                had = v;
            }
            return had;
        }

        bool Out(Mat4[] by, ref double v, int first)
        {
            Vec3 at;
            double from = 0, ahead = Math.Min(last * 0.8, 0.5 / arm);
            if (ahead > fine * 3)
            {
                if (!Hit(by, v + first * ahead, out at)) { v = Edge(by, v, v + first * ahead); return true; }
                from = ahead;
                for (int k = 0; k < 6; k++)
                {
                    from += fine;
                    if (Hit(by, v + first * from, out at)) continue;
                    v = Edge(by, v + first * (from - fine), v + first * from);
                    return true;
                }
            }
            for (double s = fine; s <= most; s += fine)
                for (int k = 0; k < 2; k++)
                {
                    if (k == 0 && s <= from) continue;
                    double to = v + (k == 0 ? first : -first) * s;
                    if (Hit(by, to, out at)) continue;
                    v = Edge(by, to - (k == 0 ? first : -first) * fine, to);
                    return true;
                }
            return false;
        }

        bool Step(double t0, double t1, ref double v, int first, int left)
        {
            Mat4[] by = Posed(t1);
            Vec3 at;
            if (!Hit(by, v, out at)) return true;
            double to = v;
            if (Out(by, ref to, first)) { v = to; return true; }
            JamAt = at;
            if (left == 0) Blame(by, v, first);
            double mid = (t0 + t1) / 2;
            return left > 0 && Step(t0, mid, ref v, first, left - 1) && Step(mid, t1, ref v, first, left - 1);
        }

        void Loose(int end)
        {
            int n = Way.Length - 1, every = Math.Max(1, n / 32);
            List<int> at = new List<int>();
            for (int i = 0; i <= end; i += every) at.Add(i);
            double[][] got = new double[at.Count][];
            System.Threading.Tasks.Parallel.For(0, at.Count, delegate(int k)
            {
                double t = at[k] / (double)n, v = Way[at[k]], far = 10 / Math.Max(1, arm);
                Mat4[] by = Posed(t);
                got[k] = new[] { t, v - Until(by, v, -1, fine * 3, far), Until(by, v, 1, fine * 3, far) - v };
            });
            play.AddRange(got);
        }

        void Run(List<PartBody> stay)
        {
            double pace = 0, big = 0, v = 0;
            push = push.FindAll(delegate(KeyValuePair<PartBody, MoveAsk> p) { return Meets(p.Key, p.Value); });
            foreach (KeyValuePair<PartBody, MoveAsk> p in push) if (!p.Value.Driven) pace = Math.Max(pace, p.Value.Slide.Length + Reach(p.Key, p.Value) * Math.Abs(p.Value.Turn) * Math.PI / 180);
            foreach (PartBody b in parts) { arm = Math.Max(arm, Reach(b, ask) * Math.PI / 180); big = Math.Max(big, b.Mesh.Bounds.Size.Length); }
            if (ask.Turn == 0) arm = 1; else big = 180;
            int n = (int)Math.Max(120, Math.Min(720, Math.Ceiling(pace / 0.35))), first = 1;
            fine = 0.04 / arm;
            most = Math.Max(1, 8 * pace / n) / arm;
            Way = new double[n + 1];
            Vec3 where;
            foreach (PartBody s in stay)
                if (!parts.Exists(delegate(PartBody b) { Vec3 at; return TriDist.Near(b.Index, s.Index, Mat4.Identity, Skin, out at); })) { still.Add(s.Index); stands.Add(s.Name); }
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            List<Vec3> lifts = new List<Vec3>();
            if (ask.Turn != 0) { lifts.Add(ask.Axis * 0.013); lifts.Add(ask.Axis * -0.013); }
            lifts.Add(new Vec3(0, 0, 0));
            if (ask.Turn == 0) foreach (KeyValuePair<PartBody, MoveAsk> p in push) if (p.Value.Turn != 0) { lifts.Add(p.Value.Axis * 0.013); lifts.Add(p.Value.Axis * -0.013); break; }
            Mat4[] start = Posed(0);
            int clear = lifts.FindIndex(delegate(Vec3 l) { Vec3 at; lift = l; return !Hit(start, 0, out at); });
            if (clear < 0) clear = lifts.FindIndex(delegate(Vec3 l) { double x = 0; lift = l; return Out(start, ref x, 1); });
            lift = lifts[Math.Max(0, clear)];
            for (int i = 0; i <= n; i++)
            {
                double was = v;
                Mat4[] by = Posed(i / (double)n);
                if (!Hit(by, v, out where))
                {
                    if (ask.Rests && i == 0 && down != 0)
                    {
                        v = Until(by, v, down, fine * 2, big);
                        if (Math.Abs(v) >= big * 0.999) falls = 0;
                    }
                    else if (ask.Rests && i == 0)
                    {
                        double a = Until(by, v, -1, fine * 2, big), b = Until(by, v, 1, fine * 2, big);
                        bool one = Under(by, a - fine / 2), two = Under(by, b + fine / 2);
                        if (!one && !two) falls = 0;
                        else { down = one && (!two || v - a <= b - v) ? -1 : 1; v = down < 0 ? a : b; }
                    }
                    else if (ask.Rests && falls < 0 && !Hit(by, v + down * fine / 6, out where))
                    {
                        v = Until(by, v, down, fine * 2, Math.Min(most, big));
                        if (Math.Abs(v) > big * 2) falls = i / (double)n;
                    }
                }
                else if (i == 0)
                {
                    if (!Out(by, ref v, 1)) { Problem = string.Join(" and ", ask.Parts.ToArray()) + " already cuts into what drives it where it is modelled, near " + ModelCheck.P(where) + ": model them just apart, or just touching"; return; }
                    if (down == 0) down = v > 0 ? -1 : 1;
                }
                else if (!Step((i - 1) / (double)n, i / (double)n, ref v, first, 4))
                {
                    Jam = Math.Max(0.0001, (i - 1) / (double)n);
                    for (int j = i; j <= n; j++) Way[j] = v;
                    if (!ask.Rests) Loose(i - 1);
                    return;
                }
                if (v != was) first = v > was ? 1 : -1;
                last = i == 0 ? 0 : Math.Abs(v - was);
                Way[i] = v;
                if (clock.Elapsed.TotalSeconds > 25) { late = true; for (int j = i + 1; j <= n; j++) Way[j] = v; return; }
            }
            if (!ask.Rests) Loose(n);
        }

        static string D(double v) { return ModelCheck.Mm(Math.Round(v, Math.Abs(v) < 10 ? 2 : 1)); }

        List<int[]> runs;
        double low = double.MaxValue, high = -double.MaxValue;
        int moving;

        int End { get { return Jam >= 0 ? (int)Math.Round(Jam * (Way.Length - 1)) : Way.Length - 1; } }

        void Read()
        {
            if (runs != null) return;
            runs = new List<int[]>();
            int n = Way.Length - 1, end = End, wide = Math.Max(1, n / 180);
            for (int i = 0; i <= end; i++) { low = Math.Min(low, Way[i]); high = Math.Max(high, Way[i]); }
            if (high - low < 0.05 / arm + 0.02) return;
            double near = Math.Max(0.03 / arm, (high - low) * 0.004);
            for (int i = 1; i <= end; i++)
            {
                if (Math.Abs(Way[Math.Min(end, i + wide)] - Way[Math.Max(0, i - 1 - wide)]) < near) continue;
                if (runs.Count > 0 && i - runs[runs.Count - 1][1] <= Math.Max(3, n / 20)) runs[runs.Count - 1][1] = i; else runs.Add(new[] { i - 1, i });
            }
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                int[] r = runs[i];
                while (r[0] < r[1] && Math.Abs(Way[r[0] + 1] - Way[Math.Max(0, r[0] - wide)]) < near / 4) r[0]++;
                while (r[1] > r[0] && Math.Abs(Way[r[1] - 1] - Way[Math.Min(end, r[1] + wide)]) < near / 4) r[1]--;
                if (r[1] <= r[0]) runs.RemoveAt(i);
            }
            foreach (int[] r in runs) moving += r[1] - r[0];
        }

        public double[] Span
        {
            get
            {
                if (Problem != null) return null;
                Read();
                return runs.Count == 0 || moving > End * 0.8 ? null : new[] { runs[0][0] / (double)(Way.Length - 1), runs[0][1] / (double)(Way.Length - 1) };
            }
        }

        bool Moving(int i) { return runs.Exists(delegate(int[] r) { return i >= r[0] - 1 && i <= r[1] + 1; }); }

        double Swing(double[] p) { double limit = 10 / Math.Max(1, arm) * 0.98; return p[1] >= limit || p[2] >= limit ? 1e9 : p[1] + p[2]; }

        public bool Open
        {
            get
            {
                if (Problem != null) return false;
                Read();
                return runs.Count > 0 && play.Exists(delegate(double[] p) { int i = (int)Math.Round(p[0] * (Way.Length - 1)); return i <= End && !Moving(i) && Swing(p) > 1e8; });
            }
        }

        public int Pushes { get { Read(); return runs.Count == 0 ? 0 : Math.Sign(Way[runs[0][1]] - Way[runs[0][0]]); } }

        public string Name { get { return string.Join(" and ", ask.Parts.ToArray()); } }

        double Even(double whole, int n, int end)
        {
            int from = end / 8;
            if (end - from < 8) return 0;
            double slope = (Way[end] - Way[from]) / (whole * (end - from) / n), room = Math.Max(0.4, Math.Abs(Way[end]) * 0.006);
            for (int i = from; i <= end; i++) if (Math.Abs(Way[i] - Way[from] - slope * whole * (i - from) / n) > room) return 0;
            return slope;
        }

        public string Says(MoveAsk lead, string name)
        {
            Read();
            string first = string.Join(" and ", lead.Parts.ToArray());
            if (falls >= 0) return name + " doesn't rest on " + first + ": " + (falls > 0 ? "from " + D((lead.Turn != 0 ? Math.Abs(lead.Turn) : lead.Slide.Length) * falls) + (lead.Turn != 0 ? " degrees" : " mm") + " on it falls away from it" : "it reaches it in neither direction") + ".";
            if (runs.Count == 0) return name + " is never moved by it" + (Jam >= 0 ? "" : ": nothing pushes against it on the whole way") + ".";
            string s = name + (upon == null ? " is taken along by contact: " : " goes round with " + upon + " and turns on it, taken along by contact: ") + Motion(lead, name, first) + ".";
            if (Back == null) return s;
            Back.Read();
            return s + (Back.runs.Count == 0 ? "" : " Brought back by its own weight or a spring (rests: true), " + Back.Motion(lead, name, first) + ".");
        }

        string Motion(MoveAsk lead, string name, string first)
        {
            Read();
            string unit = ask.Turn != 0 ? " degrees" : " mm", by = lead.Turn != 0 ? " degrees" : " mm";
            int n = Way.Length - 1, end = End;
            double whole = lead.Turn != 0 ? Math.Abs(lead.Turn) : lead.Slide.Length;
            StringBuilder sb = new StringBuilder();
            if (ask.Rests) sb.Append("it goes from ").Append(D(low)).Append(" to ").Append(D(high)).Append(unit);
            else sb.Append("it ends ").Append(D(Way[end])).Append(unit).Append(" from where it began").Append(high - low > Math.Abs(Way[end]) + 0.3 ? ", on the way between " + D(low) + " and " + D(high) : "");
            if (moving > end * 0.93) sb.Append(", moving all the time");
            else
            {
                List<string> l = runs.GetRange(0, Math.Min(6, runs.Count)).ConvertAll(delegate(int[] r) { return D(whole * r[0] / n) + " to " + D(whole * r[1] / n); });
                sb.Append(". It moves while ").Append(first).Append(" goes from ").Append(string.Join(", ", l.ToArray())).Append(by).Append(runs.Count > 6 ? " and " + (runs.Count - 6) + " more times" : "").Append(", and stands still the rest of the way");
            }
            double held = 0, heldAt = 0, driven = 0;
            List<double> rests = new List<double>();
            foreach (double[] p in play)
            {
                int i = (int)Math.Round(p[0] * n);
                if (i > end) continue;
                double both = Swing(p);
                if (Moving(i)) { if (both < 1e8) driven = Math.Max(driven, both); }
                else { rests.Add(both); if (both > held) { held = both; heldAt = p[0]; } }
            }
            rests.Sort();
            double usual = rests.Count == 0 ? 0 : rests[rests.Count / 2];
            if (!ask.Rests && moving <= end * 0.93) sb.Append(held > 1e8 ? ". Nothing holds it while it stands: at " + D(whole * heldAt) + by + " it can be moved on by hand" : held > 0 ? ". It is held while it stands, with " + D(usual) + unit + " of play" + (held > usual * 1.5 ? ", at most " + D(held) + " near " + D(whole * heldAt) + by : "") : "");
            if (driven > 0) sb.Append(". Play while it is driven: up to ").Append(D(driven)).Append(unit);
            if (Jam >= 0 && ask.Rests) sb.Append(". It jams at ").Append(D(whole * Jam)).Append(by);
            double even = ask.Rests || Jam >= 0 || moving <= end * 0.93 || end < n ? 0 : Even(whole, n, end);
            if (Math.Abs(even) > 1e-4)
            {
                double turns = 1 / Math.Abs(even);
                sb.Append(". It goes evenly: ").Append(ask.Turn != 0 && lead.Turn != 0 ? "one turn of it takes " + turns.ToString("0.##", CultureInfo.InvariantCulture) + " turns of " + first + ", " + (even * Math.Sign(lead.Turn) * (ask.Axis.Dot(lead.Axis) < 0 ? -1 : 1) < 0 ? "the other way round" : "the same way round") : D(Math.Abs(even) * (lead.Turn != 0 ? 360 : 10)) + unit + " for every " + (lead.Turn != 0 ? "turn" : "10 mm") + " of " + first);
                return sb.ToString();
            }
            sb.Append(". ").Append(first).Append(" : ").Append(name).Append(", 0 being where it is modelled = ");
            List<int> show = new List<int>();
            if (moving <= end * 0.6 && runs.Count < 3) foreach (int[] r in runs) for (int k = 0; k <= 8 / runs.Count; k++) { int i = r[0] + (r[1] - r[0]) * k * runs.Count / 8; if (!show.Contains(i)) show.Add(i); }
            else for (int k = 0; k <= 12 && k * n / 12 <= end; k++) show.Add(k * n / 12);
            sb.Append(string.Join(", ", show.ConvertAll(delegate(int i) { return D(whole * i / n) + " : " + D(Way[i]); }).ToArray()));
            if (late) sb.Append(" (only the first part was worked out, the shapes are very fine)");
            return sb.ToString();
        }
    }
}
