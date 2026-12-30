using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    sealed class Frame
    {
        public int Kind, Axis = 2;
        public double BX, BY, TX, TY, H, SX, SY;
        public Mat4 At = new Mat4();
        public SCall Of;

        public static Frame Box(Vec3 s) { return new Frame { BX = s.X, BY = s.Y, TX = s.X, TY = s.Y, H = s.Z }; }
        public static Frame Taper(double bx, double by, double tx, double ty, double h, double sx, double sy) { return new Frame { BX = bx, BY = by, TX = tx, TY = ty, H = h, SX = sx, SY = sy }; }
        public static Frame Round(double r1, double r2, double h, int axis = 2) { return new Frame { Kind = 1, BX = 2 * r1, BY = 2 * r1, TX = 2 * r2, TY = 2 * r2, H = h, Axis = axis }; }
        public static Frame Ball(double r) { return new Frame { Kind = 2, BX = 2 * r, BY = 2 * r, TX = 2 * r, TY = 2 * r, H = 2 * r }; }

        public Frame With(Mat4 at) { Frame f = (Frame)MemberwiseClone(); f.At = at; f.Of = null; return f; }

        Vec3 In(Vec3 v) { return Axis == 0 ? new Vec3(-v.Z, v.Y, v.X) : Axis == 1 ? new Vec3(v.X, -v.Z, v.Y) : v; }
        Vec3 Back(Vec3 v) { return Axis == 0 ? new Vec3(v.Z, v.Y, -v.X) : Axis == 1 ? new Vec3(v.X, v.Z, -v.Y) : v; }

        public Vec3 Size
        {
            get
            {
                Vec3 s = Back(new Vec3(Math.Max(BX, TX), Math.Max(BY, TY), H));
                return new Vec3(Math.Abs(s.X), Math.Abs(s.Y), Math.Abs(s.Z));
            }
        }

        public Vec3 Point(Vec3 a)
        {
            Vec3 v = In(a);
            if (Kind == 2) return a.Length < 1e-9 ? new Vec3(0, 0, 0) : a.Normalized * (H / 2);
            double u = (v.Z + 1) / 2, x = BX + (TX - BX) * u, y = BY + (TY - BY) * u;
            if (Kind == 1)
            {
                double l = Math.Sqrt(v.X * v.X + v.Y * v.Y);
                return Back(l < 1e-9 ? new Vec3(0, 0, v.Z * H / 2) : new Vec3(v.X / l * x / 2, v.Y / l * x / 2, v.Z * H / 2));
            }
            return Back(new Vec3(v.X * x / 2 + SX * (u - 0.5), v.Y * y / 2 + SY * (u - 0.5), v.Z * H / 2));
        }

        public Vec3 Way(Vec3 a)
        {
            if (a.Length < 1e-9) return new Vec3(0, 0, 1);
            Vec3 v = In(a);
            if (Kind == 1 && Math.Abs(v.Z) < 1e-9 && H > 0)
            {
                double l = Math.Sqrt(v.X * v.X + v.Y * v.Y), lean = (BX - TX) / 2;
                return Back(new Vec3(v.X / l * H, v.Y / l * H, lean)).Normalized;
            }
            if (Kind == 0 && Math.Abs(v.Z) < 1e-9 && H > 0 && (Math.Abs(v.X) < 1e-9 || Math.Abs(v.Y) < 1e-9))
            {
                double side = Math.Abs(v.X) > 1e-9 ? v.X : v.Y, lean = (Math.Abs(v.X) > 1e-9 ? BX - TX : BY - TY) / 2 - Math.Sign(side) * (Math.Abs(v.X) > 1e-9 ? SX : SY);
                return Back(new Vec3(Math.Abs(v.X) > 1e-9 ? Math.Sign(side) * H : 0, Math.Abs(v.Y) > 1e-9 ? Math.Sign(side) * H : 0, lean)).Normalized;
            }
            return a.Normalized;
        }

        public static void Axes(Vec3 z, out Vec3 x, out Vec3 y)
        {
            y = Math.Abs(z.X) < 1e-9 && Math.Abs(z.Y) < 1e-9 ? new Vec3(0, 1, 0) : (new Vec3(0, 0, 1) - z * z.Z).Normalized;
            x = y.Cross(z);
        }

        public void Sides(Vec3 anchor, Vec3 z, out Vec3 x, out Vec3 y)
        {
            Vec3 v = In(anchor);
            bool rim = Math.Abs(v.Z) > 1e-9 && (Kind == 1 ? Math.Abs(v.X) + Math.Abs(v.Y) > 1e-9 : Kind == 0 && Math.Abs(v.X) > 1e-9 != Math.Abs(v.Y) > 1e-9);
            if (!rim) { Axes(z, out x, out y); return; }
            Vec3 along = Back(new Vec3(v.Y, -v.X, 0).Normalized * Math.Sign(v.Z));
            y = (along - z * along.Dot(z)).Normalized;
            x = y.Cross(z);
        }

        public static Mat4 Undo(Mat4 m)
        {
            Mat4 r = new Mat4();
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++) r[i, j] = m[j, i];
                r[i, 3] = -(m[0, i] * m[0, 3] + m[1, i] * m[1, 3] + m[2, i] * m[2, 3]);
            }
            return r;
        }
    }

    sealed class Joint
    {
        public Vec3 From;
        public bool Inside;

        public Mat4 Of(Frame f)
        {
            double s = Inside ? 1 : -1;
            Vec3 p = f.Point(From), z = From.Length < 1e-9 ? new Vec3(0, 0, s) : f.Way(From), x, y;
            f.Sides(From, z, out x, out y);
            return new Mat4(new[] { s * x.X, s * x.Y, s * x.Z, 0, y.X, y.Y, y.Z, 0, s * z.X, s * z.Y, s * z.Z, 0 }) * Mat4.Translate(-p.X, -p.Y, -p.Z);
        }
    }

    sealed partial class ScadInterp
    {
        internal static readonly string[] AttachModules = { "align", "attach", "attachable", "color_this", "conv_hull", "diff", "force_tag", "hide", "hide_this", "intersect", "orient", "position", "recolor", "show_only", "tag", "tag_diff", "tag_intersect", "tag_conv_hull", "tag_scope", "tag_this", "text3d" };
        static readonly HashSet<string> Carriers = new HashSet<string> { "union", "group", "render", "difference", "color", "recolor", "color_this", "part", "diff", "tag_diff", "intersect", "tag_intersect", "tag", "force_tag", "tag_this", "tag_scope", "hide_this", "children" };
        static readonly HashSet<string> Wholes = new HashSet<string> { "union", "group", "render", "difference", "intersection", "hull", "minkowski", "diff", "tag_diff", "intersect", "tag_intersect", "conv_hull", "tag_conv_hull", "round_edges", "chamfer_edges", "blend", "smooth", "stretch", "path_sweep", "path_extrude", "offset_sweep", "skin", "stroke" };
        static readonly HashSet<string> Shifts = new HashSet<string> { "up", "down", "left", "right", "fwd", "back", "move", "xmove", "ymove", "zmove", "xrot", "yrot", "zrot", "rot", "xflip", "yflip", "zflip", "xscale", "yscale", "zscale", "xcopies", "ycopies", "zcopies", "line_copies", "grid_copies", "mirror_copy", "xflip_copy", "yflip_copy", "zflip_copy", "rot_copies", "xrot_copies", "yrot_copies", "zrot_copies", "arc_copies", "gear_copies" };

        Frame placed, parent;
        Joint joint;
        SCall now;
        string tagThis, removing, keeping;
        int carving;

        static bool HasTag(string list, string tag)
        {
            if (tag == null || list == null) return false;
            return Array.IndexOf(list.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), tag) >= 0;
        }

        Geom Carve(List<Geom> g, string remove, string keep)
        {
            List<Solid> body = new List<Solid>(), cut = new List<Solid>(), stay = new List<Solid>();
            List<Shape2D> flat = new List<Shape2D>(), hole = new List<Shape2D>(), rest = new List<Shape2D>();
            foreach (Geom x in g)
            {
                bool off = HasTag(remove, x.Tag), on = HasTag(keep, x.Tag);
                if (x.S != null && !x.S.IsEmpty) (off ? cut : on ? stay : body).Add(x.S);
                if (x.P != null && !x.P.IsEmpty) (off ? hole : on ? rest : flat).Add(x.P);
            }
            Geom r = new Geom();
            if (body.Count > 0)
            {
                r.S = Solid.UnionAll(body);
                if (cut.Count > 0) r.S = r.S.Difference(Solid.UnionAll(cut));
            }
            if (stay.Count > 0) { stay.Insert(0, r.S); r.S = Solid.UnionAll(stay); }
            if (flat.Count > 0)
            {
                r.P = Shape2D.UnionAll(flat);
                if (hole.Count > 0) r.P = r.P.Difference(Shape2D.UnionAll(hole));
            }
            if (rest.Count > 0) { if (r.P != null) rest.Insert(0, r.P); r.P = Shape2D.UnionAll(rest); }
            return r;
        }

        List<Geom> Attached(List<Geom> own, Frame f, List<SStmt> kids, ScadEnv env, ScadEnv local)
        {
            if (tagThis != null) foreach (Geom g in own) g.Tag = tagThis;
            if (kids.Count == 0) return tagThis == "\n" ? new List<Geom>() : own;
            List<Geom> all = tagThis == "\n" ? new List<Geom>() : new List<Geom>(own);
            Frame was = parent;
            Joint j = joint;
            string t = tagThis;
            parent = f;
            joint = null;
            tagThis = null;
            try
            {
                ScadEnv e = new ScadEnv(env, local);
                Vec3 s = f.Size;
                e.Vars["$parent_size"] = new List<object> { s.X, s.Y, s.Z };
                all.AddRange(Transform(Block(kids, e), f.At));
            }
            finally { parent = was; joint = j; tagThis = t; }
            return all;
        }

        static readonly Dictionary<string, double[]> Named = new Dictionary<string, double[]>
        {
            { "top", new double[] { 0, 0, 1 } }, { "up", new double[] { 0, 0, 1 } }, { "bottom", new double[] { 0, 0, -1 } }, { "bot", new double[] { 0, 0, -1 } }, { "down", new double[] { 0, 0, -1 } },
            { "left", new double[] { -1, 0, 0 } }, { "right", new double[] { 1, 0, 0 } }, { "front", new double[] { 0, -1, 0 } }, { "fwd", new double[] { 0, -1, 0 } }, { "forward", new double[] { 0, -1, 0 } }, { "back", new double[] { 0, 1, 0 } },
            { "center", new double[] { 0, 0, 0 } }, { "centre", new double[] { 0, 0, 0 } }
        };

        Vec3 AnchorOf(object v, int line)
        {
            string s = v as string;
            if (s == null) return V3(v, 0, line, "anchor");
            Vec3 sum = new Vec3(0, 0, 0);
            foreach (string part in s.ToLowerInvariant().Split(new[] { ' ', '+', '-', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                double[] d;
                if (!Named.TryGetValue(part, out d)) throw new ScadException("the anchor \"" + s + "\" isn't known; use TOP, BOTTOM, LEFT, RIGHT, FRONT, BACK or CENTER, or a sum like TOP+LEFT", line);
                sum += new Vec3(d[0], d[1], d[2]);
            }
            return sum;
        }

        int SideOf(object v, int line)
        {
            Vec3 d = AnchorOf(v, line);
            for (int i = 0; i < 6; i++) if ((ModelCheck.Down(i) - d).Length < 0.01) return i;
            throw new ScadException("bed takes the one side that lies on the printer: BOTTOM, TOP, FRONT, BACK, LEFT or RIGHT", line);
        }

        List<Vec3> AnchorsOf(object v, int line)
        {
            List<Vec3> r = new List<Vec3>();
            List<object> l = v as List<object>;
            if (l != null && l.Count > 0 && (l[0] is List<object> || l[0] is string)) foreach (object x in l) r.Add(AnchorOf(x, line));
            else r.Add(v == null ? new Vec3(0, 0, 0) : AnchorOf(v, line));
            return r;
        }

        static bool Around(List<Geom> g, out Box3 box)
        {
            box = new Box3(new Vec3(0, 0, 0), new Vec3(0, 0, 0));
            bool any = false;
            foreach (Geom x in g)
            {
                if (x.S == null || x.S.IsEmpty) continue;
                Box3 b = x.S.Bounds;
                box = any ? new Box3(Vec3.Min(box.Min, b.Min), Vec3.Max(box.Max, b.Max)) : b;
                any = true;
            }
            return any;
        }

        List<Geom> Kids(SCall c, ScadEnv env, ScadEnv local, int at, Joint j)
        {
            Joint was = joint;
            joint = j;
            try
            {
                ScadEnv e = new ScadEnv(env, local);
                e.Vars["$idx"] = (double)at;
                return Block(c.Children, e);
            }
            finally { joint = was; }
        }

        List<Geom> Attach(string n, SCall c, ScadEnv env, ScadEnv local)
        {
            switch (n)
            {
                case "position":
                case "orient":
                case "attach":
                case "align":
                    if (parent == null && n != "orient") throw new ScadException(n + "() has to stand in the braces behind the shape it belongs to, like cuboid(20) " + (n == "attach" ? "attach(TOP, BOTTOM) cyl(d=5, h=8);" : n == "align" ? "align(TOP, LEFT) cuboid(5);" : "position(TOP) cyl(d=5, h=8, anchor=BOTTOM);"), c.Line);
                    return n == "attach" ? AttachTo(c, env, local) : n == "align" ? AlignTo(c, env, local) : MoveTo(n, c, env, local);
                case "attachable":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "anchor", "spin", "orient" }, env, local);
                        List<SStmt> first = new List<SStmt>(), rest = new List<SStmt>();
                        bool shape = false;
                        foreach (SStmt s in c.Children)
                        {
                            bool made = !(s is SAssign || s is SModuleDef || s is SFuncDef || s is SInclude);
                            if (!made || !shape) first.Add(s);
                            if (!made || shape) rest.Add(s);
                            shape |= made;
                        }
                        Joint j = joint;
                        joint = null;
                        List<Geom> own;
                        try { own = Block(first, new ScadEnv(env, local)); }
                        finally { joint = j; }
                        double h = First(a, 0, "l", "h", "height", "length"), r = Radius(a, 0, "r", "d"), r1 = Radius(a, r, "r1", "d1"), r2 = Radius(a, r, "r2", "d2");
                        Box3 box;
                        Vec3 mid = new Vec3(0, 0, 0);
                        Frame f;
                        if (Get(a, "size") != null)
                        {
                            Vec3 size = V3(Get(a, "size"), 0, c.Line, "size"), top = Get(a, "size2") != null ? V3(Get(a, "size2"), 0, c.Line, "size2") : size, shift = V3(Get(a, "shift"), 0, c.Line, "shift");
                            f = Frame.Taper(size.X, size.Y, top.X, top.Y, size.Z, shift.X, shift.Y);
                        }
                        else if (h > 0 && Math.Max(r1, r2) > 0) f = Frame.Round(r1, r2, h);
                        else if (r > 0) f = Frame.Ball(r);
                        else if (Around(own, out box)) { f = Frame.Box(box.Size); mid = (box.Min + box.Max) / 2; }
                        else return own;
                        Mat4 m = PlaceBy(f, a, new Vec3(0, 0, 0), c.Line);
                        f.At = m;
                        placed = f;
                        own = Transform(own, m * Mat4.Translate(-mid.X, -mid.Y, -mid.Z));
                        own = Attached(own, f, rest, env, local);
                        f.Of = null;
                        return own;
                    }
                case "tag":
                case "force_tag":
                case "tag_scope":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "tag" }, env, local);
                        List<Geom> ch = Children(c, env, local);
                        string t = Get(a, "tag") as string;
                        if (n != "tag_scope") foreach (Geom g in ch) if (g.Tag == null || n == "force_tag") g.Tag = string.IsNullOrEmpty(t) ? null : t;
                        return ch;
                    }
                case "tag_this":
                case "hide_this":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "tag" }, env, local);
                        string was = tagThis;
                        tagThis = n == "hide_this" ? "\n" : Get(a, "tag") as string;
                        try { return Children(c, env, local); }
                        finally { tagThis = was; }
                    }
                case "hide":
                case "show_only":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "tags" }, env, local);
                        string t = Get(a, "tags") as string;
                        return Children(c, env, local).FindAll(delegate(Geom g) { return HasTag(t, g.Tag) == (n == "show_only"); });
                    }
                case "diff": case "tag_diff": case "intersect": case "tag_intersect": case "conv_hull": case "tag_conv_hull":
                    {
                        bool named = n.StartsWith("tag_", StringComparison.Ordinal), both = n.EndsWith("intersect", StringComparison.Ordinal), hull = n.EndsWith("hull", StringComparison.Ordinal);
                        Dictionary<string, object> a = Bind(c.Args, hull ? named ? new[] { "tag", "keep" } : new[] { "keep" } : named ? new[] { "tag", both ? "intersect" : "remove", "keep" } : new[] { both ? "intersect" : "remove", "keep" }, env, local);
                        string cut = (Get(a, both ? "intersect" : "remove") as string) ?? (both ? "intersect" : hull ? "" : "remove"), keep = (Get(a, "keep") as string) ?? "keep", r0 = removing, k0 = keeping;
                        removing = both || hull ? r0 : cut;
                        keeping = keep;
                        carving++;
                        List<Geom> ch;
                        try { ch = Children(c, env, local); }
                        finally { removing = r0; keeping = k0; carving--; }
                        Geom g;
                        if (hull)
                        {
                            List<Geom> stay = ch.FindAll(delegate(Geom x) { return HasTag(keep, x.Tag); });
                            List<Solid> soft = new List<Solid>();
                            foreach (Geom x in ch) if (x.S != null && !x.S.IsEmpty && !HasTag(keep, x.Tag)) soft.Add(x.S);
                            g = new Geom { S = soft.Count > 0 ? Solid.Hull(soft.ToArray()) : null };
                            foreach (Geom x in stay) if (x.S != null) g.S = g.S == null ? x.S : g.S.Union(x.S);
                        }
                        else if (both)
                        {
                            Geom with = Carve(ch.FindAll(delegate(Geom x) { return HasTag(cut, x.Tag); }).ConvertAll(delegate(Geom x) { return new Geom { S = x.S, P = x.P }; }), "", "");
                            g = Carve(ch.FindAll(delegate(Geom x) { return !HasTag(cut, x.Tag) && !HasTag(keep, x.Tag); }).ConvertAll(delegate(Geom x) { return new Geom { S = x.S, P = x.P }; }), "", "");
                            if (g.S != null && with.S != null) g.S = g.S.Intersection(with.S);
                            foreach (Geom x in ch) if (HasTag(keep, x.Tag) && x.S != null) g.S = g.S == null ? x.S : g.S.Union(x.S);
                        }
                        else if (!ch.Exists(delegate(Geom x) { return HasTag(cut, x.Tag); }) && Shapes(c.Children) > 1)
                        {
                            Warn("nothing inside " + n + "() has tag(\"" + cut + "\"), so everything after the first shape was cut away from it, like difference() does", c.Line);
                            g = Boolean(Block(c.Children, new ScadEnv(env, local), true), true, c.Line);
                        }
                        else g = Carve(ch, cut, keep);
                        if (named) g.Tag = Get(a, "tag") as string;
                        return new List<Geom> { g };
                    }
                case "recolor":
                case "color_this":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "c", "alpha" }, env, local);
                        int argb = ColorOf(Get(a, "c"), Num(a, "alpha", 1));
                        return Map(Children(c, env, local), delegate(Solid s) { return s.Color(argb); }, delegate(Shape2D p) { return p; });
                    }
                case "text3d":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "text", "h", "size", "font" }, env, local);
                        double h = First(a, 1, "h", "height", "thickness"), size = First(a, 10, "size");
                        Vec3 at = Get(a, "anchor") != null ? AnchorOf(Get(a, "anchor"), c.Line) : Truthy(Get(a, "center")) || joint != null ? new Vec3(0, 0, 0) : new Vec3(-1, -1, -1);
                        bool line = Get(a, "anchor") == null && !Truthy(Get(a, "center")) && joint == null;
                        Shape2D t = Shape2D.Text(Get(a, "text") == null ? "" : Str(Get(a, "text")), size, Get(a, "font") as string, "left", "baseline", Num(a, "spacing", 1));
                        if (t.IsEmpty) return new List<Geom>();
                        Vec2 lo = t.Min, hi = t.Max;
                        Solid s = t.Extrude(h, true).Translate(-(lo.X + hi.X) / 2, -(lo.Y + hi.Y) / 2, 0);
                        a.Remove("anchor");
                        s = Place(s, new Vec3(hi.X - lo.X, hi.Y - lo.Y, h), a, at, c.Line);
                        return One(line ? s.Translate(lo.X, lo.Y, 0) : s);
                    }
                case "edge_profile": case "edge_profile_asym": case "edge_mask": case "corner_mask": case "corner_profile": case "face_profile": case "face_mask": case "mask2d_roundover": case "mask2d_chamfer":
                    throw new ScadException(n + "() isn't built in. Put the finished shape in round_edges(r, \"top\") { ... } or chamfer_edges(c, \"top\") { ... } instead; edges can be top, bottom, left, right, front, back, vertical, convex, concave, joined with and, or, not", c.Line);
            }
            return null;
        }

        static int Shapes(List<SStmt> l)
        {
            int n = 0;
            foreach (SStmt s in l) if (!(s is SAssign || s is SModuleDef || s is SFuncDef || s is SInclude)) n++;
            return n;
        }

        List<Geom> MoveTo(string n, SCall c, ScadEnv env, ScadEnv local)
        {
            Dictionary<string, object> a = Bind(c.Args, n == "orient" ? new[] { "anchor", "spin" } : new[] { "at" }, env, local);
            List<Geom> all = new List<Geom>();
            List<Vec3> l = AnchorsOf(Get(a, "at") ?? Get(a, "anchor") ?? Get(a, "from") ?? Get(a, "dir"), c.Line);
            for (int i = 0; i < l.Count; i++)
            {
                List<Geom> kids = Kids(c, env, local, i, null);
                if (n == "position") { Vec3 p = parent.Point(l[i]); all.AddRange(Transform(kids, Mat4.Translate(p.X, p.Y, p.Z))); continue; }
                Vec3 z = parent != null ? parent.Way(l[i]) : l[i].Length < 1e-9 ? new Vec3(0, 0, 1) : l[i].Normalized, x, y;
                if (parent != null) parent.Sides(l[i], z, out x, out y); else Frame.Axes(z, out x, out y);
                all.AddRange(Transform(kids, new Mat4(new[] { x.X, y.X, z.X, 0, x.Y, y.Y, z.Y, 0, x.Z, y.Z, z.Z, 0 }) * Mat4.RotateZ(Num(a, "spin", 0))));
            }
            return all;
        }

        List<Geom> AttachTo(SCall c, ScadEnv env, ScadEnv local)
        {
            Dictionary<string, object> a = Bind(c.Args, new[] { "parent", "child", "overlap" }, env, local);
            object on = Get(a, "parent") ?? Get(a, "from"), with = Get(a, "child") ?? Get(a, "to");
            bool inside = Truthy(Get(a, "inside"));
            double lift = Num(a, "shiftout", 0) - Num(a, "overlap", 0), inset = Num(a, "inset", 0);
            List<Geom> all = new List<Geom>();
            List<Vec3> faces = AnchorsOf(on, c.Line), sides = Get(a, "align") == null ? new List<Vec3> { new Vec3(0, 0, 0) } : AnchorsOf(Get(a, "align"), c.Line);
            int at = 0;
            Frame f = parent;
            foreach (Vec3 face in faces)
                foreach (Vec3 side in sides)
                {
                    Vec3 z = f.Way(face), p = f.Point(face), x, y;
                    f.Sides(face, z, out x, out y);
                    List<Geom> kids = Transform(Kids(c, env, local, at++, with == null ? null : new Joint { From = AnchorOf(with, c.Line), Inside = inside }), Mat4.Translate(0, 0, lift) * Mat4.RotateZ(Num(a, "spin", 0)));
                    Box3 b;
                    double dx = 0, dy = 0;
                    if (side.Length > 1e-9 && Around(kids, out b))
                    {
                        Vec3 s = f.Size;
                        double hx = (Math.Abs(x.X) * s.X + Math.Abs(x.Y) * s.Y + Math.Abs(x.Z) * s.Z) / 2, hy = (Math.Abs(y.X) * s.X + Math.Abs(y.Y) * s.Y + Math.Abs(y.Z) * s.Z) / 2, px = p.Dot(x), py = p.Dot(y), sx = side.Dot(x), sy = side.Dot(y);
                        if (Math.Abs(sx) > 0.3) dx = sx > 0 ? hx - inset - px - b.Max.X : -hx + inset - px - b.Min.X;
                        if (Math.Abs(sy) > 0.3) dy = sy > 0 ? hy - inset - py - b.Max.Y : -hy + inset - py - b.Min.Y;
                    }
                    all.AddRange(Transform(kids, new Mat4(new[] { x.X, y.X, z.X, p.X, x.Y, y.Y, z.Y, p.Y, x.Z, y.Z, z.Z, p.Z }) * Mat4.Translate(dx, dy, 0)));
                }
            return all;
        }

        List<Geom> AlignTo(SCall c, ScadEnv env, ScadEnv local)
        {
            Dictionary<string, object> a = Bind(c.Args, new[] { "anchor", "align" }, env, local);
            bool inside = Truthy(Get(a, "inside"));
            double lift = Num(a, "shiftout", 0) - Num(a, "overlap", 0), inset = Num(a, "inset", 0);
            List<Geom> all = new List<Geom>();
            int at = 0;
            Frame f = parent;
            foreach (Vec3 face in AnchorsOf(Get(a, "anchor"), c.Line))
                foreach (Vec3 side in Get(a, "align") == null ? new List<Vec3> { new Vec3(0, 0, 0) } : AnchorsOf(Get(a, "align"), c.Line))
                {
                    List<Geom> kids = Kids(c, env, local, at++, null);
                    Box3 b;
                    if (!Around(kids, out b)) continue;
                    double[] by = new double[3], half = { f.Size.X / 2, f.Size.Y / 2, f.Size.Z / 2 };
                    if (f.Kind == 0 && f.Axis == 2 && Math.Abs(face.Z) > 1e-9) { half[0] = (face.Z > 0 ? f.TX : f.BX) / 2; half[1] = (face.Z > 0 ? f.TY : f.BY) / 2; }
                    for (int k = 0; k < 3; k++)
                    {
                        double to = face[k], edge = side[k];
                        if (Math.Abs(to) > 1e-9) by[k] = to > 0 ? half[k] + lift - (inside ? b.Max[k] : b.Min[k]) : -half[k] - lift - (inside ? b.Min[k] : b.Max[k]);
                        else if (Math.Abs(edge) > 1e-9) by[k] = edge > 0 ? half[k] - inset - b.Max[k] : -half[k] + inset - b.Min[k];
                    }
                    all.AddRange(Transform(kids, Mat4.Translate(by[0], by[1], by[2])));
                }
            return all;
        }

        Mat4 PlaceBy(Frame f, Dictionary<string, object> a, Vec3 anchor, int line)
        {
            Mat4 m;
            double spin = Num(a, "spin", 0);
            if (joint != null) return Mat4.RotateZ(spin) * joint.Of(f);
            object av = Get(a, "anchor");
            if (av is List<object> || av is string) anchor = AnchorOf(av, line);
            Vec3 p = f.Point(anchor);
            m = Mat4.RotateZ(spin) * Mat4.Translate(-p.X, -p.Y, -p.Z);
            object ov = Get(a, "orient");
            if (ov is List<object> || ov is string)
            {
                Vec3 o = AnchorOf(ov, line);
                double len = o.Length;
                if (len > 1e-9)
                {
                    double ang = Math.Acos(Math.Max(-1, Math.Min(1, o.Z / len))) * 180 / Math.PI;
                    if (ang > 179.999) m = Mat4.Rotate(180, new Vec3(1, 0, 0)) * m;
                    else if (ang > 1e-6) m = Mat4.Rotate(ang, new Vec3(-o.Y, o.X, 0)) * m;
                }
            }
            return m;
        }

        Solid Place(Solid s, Vec3 size, Dictionary<string, object> a, Vec3 anchor, int line, Frame f = null)
        {
            f = f ?? Frame.Box(size);
            f.At = PlaceBy(f, a, anchor, line);
            f.Of = now;
            placed = f;
            return s.Transform(f.At);
        }
    }
}
