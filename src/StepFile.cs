using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    static class StepFile
    {
        public static void Save(Mesh mesh, string path, string name)
        {
            List<Vec3> vs = mesh.Vertices;
            List<int[]> tris = new List<int[]>();
            foreach (int[] t in mesh.Triangles)
                if (t[0] != t[1] && t[1] != t[2] && t[0] != t[2] && (vs[t[1]] - vs[t[0]]).Cross(vs[t[2]] - vs[t[0]]).Length > 1e-14) tris.Add(t);
            int n = tris.Count;
            Vec3[] normal = new Vec3[n];
            for (int i = 0; i < n; i++) normal[i] = (vs[tris[i][1]] - vs[tris[i][0]]).Cross(vs[tris[i][2]] - vs[tris[i][0]]).Normalized;
            Dictionary<long, int> owner = new Dictionary<long, int>();
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++) owner[Key(tris[i][k], tris[i][(k + 1) % 3])] = i;
            int[] region = new int[n];
            for (int i = 0; i < n; i++) region[i] = -1;
            List<List<int>> regions = new List<List<int>>();
            Stack<int> todo = new Stack<int>();
            for (int i = 0; i < n; i++)
            {
                if (region[i] >= 0) continue;
                int id = regions.Count;
                List<int> members = new List<int>();
                region[i] = id;
                todo.Push(i);
                Vec3 pn = normal[i], p0 = vs[tris[i][0]];
                while (todo.Count > 0)
                {
                    int t = todo.Pop();
                    members.Add(t);
                    for (int k = 0; k < 3; k++)
                    {
                        int j;
                        if (!owner.TryGetValue(Key(tris[t][(k + 1) % 3], tris[t][k]), out j) || region[j] >= 0) continue;
                        if (normal[j].Dot(pn) < 1 - 1e-9) continue;
                        bool flat = true;
                        foreach (int q in tris[j]) if (Math.Abs(pn.Dot(vs[q] - p0)) > 4e-7) flat = false;
                        if (!flat) continue;
                        region[j] = id;
                        todo.Push(j);
                    }
                }
                regions.Add(members);
            }

            StringBuilder sb = new StringBuilder();
            int next = 1;
            Func<string, int> add = delegate(string body) { int id = next++; sb.Append('#').Append(id).Append('=').Append(body).Append(";\n"); return id; };
            int app = add("APPLICATION_CONTEXT('core data for automotive mechanical design processes')");
            add("APPLICATION_PROTOCOL_DEFINITION('international standard','automotive_design',2000,#" + app + ")");
            int pctx = add("PRODUCT_CONTEXT('',#" + app + ",'mechanical')");
            string nm = Text(name);
            int prod = add("PRODUCT('" + nm + "','" + nm + "','',(#" + pctx + "))");
            add("PRODUCT_RELATED_PRODUCT_CATEGORY('part',$,(#" + prod + "))");
            int form = add("PRODUCT_DEFINITION_FORMATION('','',#" + prod + ")");
            int dctx = add("PRODUCT_DEFINITION_CONTEXT('part definition',#" + app + ",'design')");
            int def = add("PRODUCT_DEFINITION('design','',#" + form + ",#" + dctx + ")");
            int pds = add("PRODUCT_DEFINITION_SHAPE('','',#" + def + ")");
            int len = add("(LENGTH_UNIT()NAMED_UNIT(*)SI_UNIT(.MILLI.,.METRE.))");
            int ang = add("(NAMED_UNIT(*)PLANE_ANGLE_UNIT()SI_UNIT($,.RADIAN.))");
            int sol = add("(NAMED_UNIT(*)SI_UNIT($,.STERADIAN.)SOLID_ANGLE_UNIT())");
            int unc = add("UNCERTAINTY_MEASURE_WITH_UNIT(LENGTH_MEASURE(1.E-06),#" + len + ",'distance_accuracy_value','confusion accuracy')");
            int gctx = add("(GEOMETRIC_REPRESENTATION_CONTEXT(3)GLOBAL_UNCERTAINTY_ASSIGNED_CONTEXT((#" + unc + "))GLOBAL_UNIT_ASSIGNED_CONTEXT((#" + len + ",#" + ang + ",#" + sol + "))REPRESENTATION_CONTEXT('Context','3D'))");
            int origin = add("CARTESIAN_POINT('',(0.,0.,0.))");
            int zdir = add("DIRECTION('',(0.,0.,1.))");
            int xdir = add("DIRECTION('',(1.,0.,0.))");
            int world = add("AXIS2_PLACEMENT_3D('',#" + origin + ",#" + zdir + ",#" + xdir + ")");

            Dictionary<int, int> vertexId = new Dictionary<int, int>(), pointOf = new Dictionary<int, int>();
            Func<int, int> vertex = delegate(int v)
            {
                int id;
                if (vertexId.TryGetValue(v, out id)) return id;
                int pt = add("CARTESIAN_POINT('',(" + Num(vs[v].X) + "," + Num(vs[v].Y) + "," + Num(vs[v].Z) + "))");
                pointOf[v] = pt;
                id = add("VERTEX_POINT('',#" + pt + ")");
                vertexId[v] = id;
                return id;
            };
            Dictionary<long, int> edgeId = new Dictionary<long, int>();
            Func<int, int, string> oriented = delegate(int a, int b)
            {
                int lo = Math.Min(a, b), hi = Math.Max(a, b);
                long key = Key(lo, hi);
                int id;
                if (!edgeId.TryGetValue(key, out id))
                {
                    Vec3 d = vs[hi] - vs[lo];
                    double l = d.Length;
                    Vec3 u = d * (1 / l);
                    int va = vertex(lo), vb = vertex(hi);
                    int dir = add("DIRECTION('',(" + Num(u.X) + "," + Num(u.Y) + "," + Num(u.Z) + "))");
                    int vec = add("VECTOR('',#" + dir + "," + Num(l) + ")");
                    int line = add("LINE('',#" + pointOf[lo] + ",#" + vec + ")");
                    id = add("EDGE_CURVE('',#" + va + ",#" + vb + ",#" + line + ",.T.)");
                    edgeId[key] = id;
                }
                return add("ORIENTED_EDGE('',*,*,#" + id + "," + (a == lo ? ".T." : ".F.") + ")").ToString();
            };

            List<int> faces = new List<int>();
            foreach (List<int> members in regions)
            {
                HashSet<int> inside = new HashSet<int>(members);
                Dictionary<int, List<int>> outgoing = new Dictionary<int, List<int>>();
                foreach (int t in members)
                    for (int k = 0; k < 3; k++)
                    {
                        int a = tris[t][k], b = tris[t][(k + 1) % 3];
                        int j;
                        if (owner.TryGetValue(Key(b, a), out j) && inside.Contains(j)) continue;
                        List<int> l;
                        if (!outgoing.TryGetValue(a, out l)) outgoing[a] = l = new List<int>();
                        l.Add(b);
                    }
                List<List<int>> loops = new List<List<int>>();
                foreach (int start in new List<int>(outgoing.Keys))
                {
                    while (outgoing.ContainsKey(start) && outgoing[start].Count > 0)
                    {
                        List<int> loop = new List<int>();
                        int cur = start;
                        while (true)
                        {
                            List<int> l;
                            if (!outgoing.TryGetValue(cur, out l) || l.Count == 0) break;
                            int nx = l[l.Count - 1];
                            l.RemoveAt(l.Count - 1);
                            loop.Add(cur);
                            cur = nx;
                            if (cur == start) break;
                        }
                        if (loop.Count >= 3) loops.Add(loop);
                    }
                }
                if (loops.Count == 0) continue;
                Vec3 pn = normal[members[0]];
                int outer = 0;
                double best = double.MinValue;
                for (int i = 0; i < loops.Count; i++)
                {
                    double area = Area(vs, loops[i], pn);
                    if (area > best) { best = area; outer = i; }
                }
                Vec3 p0 = vs[loops[outer][0]];
                Vec3 refDir = Math.Abs(pn.X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0);
                refDir = (refDir - pn * refDir.Dot(pn)).Normalized;
                int pp = add("CARTESIAN_POINT('',(" + Num(p0.X) + "," + Num(p0.Y) + "," + Num(p0.Z) + "))");
                int pd = add("DIRECTION('',(" + Num(pn.X) + "," + Num(pn.Y) + "," + Num(pn.Z) + "))");
                int pr = add("DIRECTION('',(" + Num(refDir.X) + "," + Num(refDir.Y) + "," + Num(refDir.Z) + "))");
                int ax = add("AXIS2_PLACEMENT_3D('',#" + pp + ",#" + pd + ",#" + pr + ")");
                int plane = add("PLANE('',#" + ax + ")");
                List<string> bounds = new List<string>();
                for (int i = 0; i < loops.Count; i++)
                {
                    List<int> loop = loops[i];
                    List<string> edges = new List<string>();
                    for (int k = 0; k < loop.Count; k++) edges.Add("#" + oriented(loop[k], loop[(k + 1) % loop.Count]));
                    int el = add("EDGE_LOOP('',(" + string.Join(",", edges.ToArray()) + "))");
                    bounds.Add("#" + add((i == outer ? "FACE_OUTER_BOUND" : "FACE_BOUND") + "('',#" + el + ",.T.)"));
                }
                faces.Add(add("ADVANCED_FACE('',(" + string.Join(",", bounds.ToArray()) + "),#" + plane + ",.T.)"));
            }
            List<string> fl = faces.ConvertAll(delegate(int f) { return "#" + f; });
            int shell = add("CLOSED_SHELL('',(" + string.Join(",", fl.ToArray()) + "))");
            int brep = add("MANIFOLD_SOLID_BREP('" + nm + "',#" + shell + ")");
            int rep = add("ADVANCED_BREP_SHAPE_REPRESENTATION('',(#" + world + ",#" + brep + "),#" + gctx + ")");
            add("SHAPE_DEFINITION_REPRESENTATION(#" + pds + ",#" + rep + ")");

            StringBuilder file = new StringBuilder();
            file.Append("ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION(('").Append(nm).Append("'),'2;1');\n");
            file.Append("FILE_NAME('").Append(Text(Path.GetFileName(path))).Append("','").Append(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)).Append("',(''),(''),'Mingent','Mingent").Append(mesh.Side > 0 ? " lies on side " + mesh.Side : "").Append("','');\n");
            file.Append("FILE_SCHEMA(('AUTOMOTIVE_DESIGN { 1 0 10303 214 1 1 1 1 }'));\nENDSEC;\nDATA;\n");
            file.Append(sb);
            file.Append("ENDSEC;\nEND-ISO-10303-21;\n");
            File.WriteAllText(path, file.ToString(), new UTF8Encoding(false));
        }

        static readonly Regex Entry = new Regex(@"^\s*#(\d+)\s*=\s*([A-Z_0-9]+)\s*\((.*)\)\s*$", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        static readonly Regex Number = new Regex(@"#(\d+)", RegexOptions.CultureInvariant);

        public static Mesh Load(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            Dictionary<int, KeyValuePair<string, string>> all = new Dictionary<int, KeyValuePair<string, string>>();
            double unit = 1;
            foreach (string s in Statements(text))
            {
                if (s.IndexOf("CONVERSION_BASED_UNIT", StringComparison.Ordinal) >= 0 && s.IndexOf("INCH", StringComparison.OrdinalIgnoreCase) >= 0) unit = 25.4;
                else if (unit == 1 && s.IndexOf("LENGTH_UNIT", StringComparison.Ordinal) >= 0)
                {
                    if (Regex.IsMatch(s, @"SI_UNIT\s*\(\s*\$\s*,\s*\.METRE\.")) unit = 1000;
                    else if (s.IndexOf(".CENTI.", StringComparison.Ordinal) >= 0) unit = 10;
                }
                Match m = Entry.Match(s);
                if (m.Success) all[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)] = new KeyValuePair<string, string>(m.Groups[2].Value, m.Groups[3].Value);
            }
            Mesh mesh = new Mesh();
            Match side = Regex.Match(text.Length > 4000 ? text.Substring(0, 4000) : text, @"'Mingent lies on side ([1-5])'");
            if (side.Success) mesh.Side = side.Groups[1].Value[0] - '0';
            Dictionary<string, int> known = new Dictionary<string, int>();
            foreach (KeyValuePair<string, string> e in all.Values)
            {
                if (e.Key == "ITEM_DEFINED_TRANSFORMATION" || e.Key == "MAPPED_ITEM") throw Curved(path, "several parts put together");
                if (e.Key != "ADVANCED_FACE" && e.Key != "FACE_SURFACE") continue;
                List<int> refs = Refs(e.Value);
                if (refs.Count < 2 || Kind(all, refs[refs.Count - 1]) != "PLANE") throw Curved(path, "curved faces");
                List<List<Vec3>> rings = new List<List<Vec3>>();
                for (int i = 0; i < refs.Count - 1; i++) rings.Add(Ring(all, refs[i], path));
                Fill(mesh, known, rings, unit);
            }
            if (mesh.Triangles.Count == 0) throw Curved(path, "no faces Mingent can read");
            return mesh;
        }

        static Exception Curved(string path, string what) { return new InvalidDataException(Path.GetFileName(path) + " has " + what + ". Mingent opens STEP files with flat faces, so save this one as .stl or .3mf in your CAD program"); }

        static IEnumerable<string> Statements(string text)
        {
            int from = 0;
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\'') quoted = !quoted;
                else if (text[i] == ';' && !quoted) { yield return text.Substring(from, i - from); from = i + 1; }
            }
        }

        static List<int> Refs(string body)
        {
            List<int> l = new List<int>();
            foreach (Match m in Number.Matches(body)) l.Add(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
            return l;
        }

        static string Kind(Dictionary<int, KeyValuePair<string, string>> all, int id) { KeyValuePair<string, string> e; return all.TryGetValue(id, out e) ? e.Key : ""; }

        static List<Vec3> Ring(Dictionary<int, KeyValuePair<string, string>> all, int bound, string path)
        {
            List<Vec3> l = new List<Vec3>();
            string body = all[bound].Value;
            int loop = Refs(body)[0];
            if (Kind(all, loop) == "POLY_LOOP") foreach (int p in Refs(all[loop].Value)) l.Add(At(all, p));
            else
                foreach (int o in Refs(all[loop].Value))
                {
                    string edge = all[o].Value;
                    KeyValuePair<string, string> curve = all[Refs(edge)[0]];
                    List<int> r = Refs(curve.Value);
                    if (curve.Key != "EDGE_CURVE" || r.Count < 3 || Kind(all, r[2]) != "LINE") throw Curved(path, "curved edges");
                    l.Add(At(all, Refs(all[edge.TrimEnd().EndsWith(".T.", StringComparison.Ordinal) ? r[0] : r[1]].Value)[0]));
                }
            if (body.TrimEnd().EndsWith(".F.", StringComparison.Ordinal)) l.Reverse();
            return l;
        }

        static Vec3 At(Dictionary<int, KeyValuePair<string, string>> all, int point)
        {
            string b = all[point].Value;
            int a = b.LastIndexOf('('), z = b.IndexOf(')', a);
            string[] n = b.Substring(a + 1, z - a - 1).Split(',');
            return new Vec3(double.Parse(n[0], CultureInfo.InvariantCulture), double.Parse(n[1], CultureInfo.InvariantCulture), double.Parse(n[2], CultureInfo.InvariantCulture));
        }

        static void Fill(Mesh mesh, Dictionary<string, int> known, List<List<Vec3>> rings, double unit)
        {
            Vec3 n = new Vec3(0, 0, 0);
            double most = -1;
            int outer = 0;
            for (int i = 0; i < rings.Count; i++)
            {
                Vec3 s = new Vec3(0, 0, 0);
                for (int k = 1; k + 1 < rings[i].Count; k++) s = s + (rings[i][k] - rings[i][0]).Cross(rings[i][k + 1] - rings[i][0]);
                if (s.Length > most) { most = s.Length; n = s; outer = i; }
            }
            if (most <= 0) return;
            List<Vec3> first = rings[outer];
            rings.RemoveAt(outer);
            rings.Insert(0, first);
            n = n.Normalized;
            Vec3 u = Math.Abs(n.X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0);
            u = (u - n * u.Dot(n)).Normalized;
            Vec3 v = n.Cross(u);
            List<List<Vec2>> flat = new List<List<Vec2>>();
            List<int> ids = new List<int>();
            foreach (List<Vec3> r in rings)
            {
                List<Vec2> l = new List<Vec2>();
                foreach (Vec3 p in r)
                {
                    l.Add(new Vec2((p - first[0]).Dot(u), (p - first[0]).Dot(v)));
                    string key = p.X.ToString("R", CultureInfo.InvariantCulture) + " " + p.Y.ToString("R", CultureInfo.InvariantCulture) + " " + p.Z.ToString("R", CultureInfo.InvariantCulture);
                    int id;
                    if (!known.TryGetValue(key, out id)) { known[key] = id = mesh.Vertices.Count; mesh.Vertices.Add(p * unit); }
                    ids.Add(id);
                }
                flat.Add(l);
            }
            List<Vec2> pts;
            List<int[]> tris;
            Ears.WithHoles(flat, out pts, out tris);
            if (tris == null) return;
            foreach (int[] t in tris)
            {
                int a = ids[t[0]], b = ids[t[1]], c = ids[t[2]];
                if (a == b || b == c || a == c) continue;
                mesh.Triangles.Add(new[] { a, b, c });
                mesh.Colors.Add(0);
            }
        }

        static long Key(int a, int b) { return ((long)a << 32) | (uint)b; }

        static double Area(List<Vec3> vs, List<int> loop, Vec3 n)
        {
            Vec3 s = new Vec3(0, 0, 0);
            for (int i = 0; i < loop.Count; i++) s = s + vs[loop[i]].Cross(vs[loop[(i + 1) % loop.Count]]);
            return s.Dot(n) / 2;
        }

        static string Num(double v)
        {
            if (Math.Abs(v) < 1e-12) v = 0;
            string s = v.ToString("0.0#########", CultureInfo.InvariantCulture);
            return s;
        }

        static string Text(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (char ch in s ?? "")
            {
                if (ch == '\'') b.Append("''");
                else if (ch >= 32 && ch < 127 && ch != '\\') b.Append(ch);
                else b.Append('_');
            }
            return b.ToString();
        }
    }
}
