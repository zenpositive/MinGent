using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    sealed partial class ScadInterp
    {
        bool skinTold;
        internal static readonly string[] MoreModules = { "acme_threaded_rod", "bevel_gear", "blend", "buttress_threaded_rod", "chamfer_edges", "cylindrical_extrude", "fillet", "heightfield", "insert_hole", "linear_sweep", "nut", "path_extrude", "path_sweep", "path_sweep2d", "rack", "rack2d", "ring_gear", "ring_gear2d", "rotate_sweep", "round_edges", "screw", "screw_hole", "skin", "spiral_sweep", "spur_gear", "spur_gear2d", "square_threaded_rod", "stroke", "threaded_nut", "threaded_rod", "trapezoidal_threaded_rod", "worm", "worm_gear" };

        static double First(Dictionary<string, object> a, double def, params string[] keys)
        {
            foreach (string k in keys) if (a.ContainsKey(k) && a[k] is double) return (double)a[k];
            return def;
        }

        static double Radius(Dictionary<string, object> a, double def, string r, string d)
        {
            if (a.ContainsKey(d) && a[d] is double) return (double)a[d] / 2;
            return First(a, def, r);
        }

        static bool Flat(List<object> pts) { return pts.Count > 0 && pts[0] is List<object> && ((List<object>)pts[0]).Count < 3; }

        List<Vec3> PathOf(object v, int line, string what)
        {
            List<object> l = v as List<object>;
            if (l == null || l.Count == 0 || !(l[0] is List<object>)) throw new ScadException(what + " needs a list of points", line);
            List<Vec3> r = new List<Vec3>(l.Count);
            int flat = 0;
            foreach (object p in l)
            {
                List<object> q = p as List<object>;
                if (q != null && q.Count == 2) flat++;
                if (q == null || q.Count < 2 || !(q[0] is double) || !(q[1] is double)) throw new ScadException(what + ": every point should be [x, y] or [x, y, z]", line);
                r.Add(new Vec3((double)q[0], (double)q[1], q.Count > 2 && q[2] is double ? (double)q[2] : 0));
            }
            if (flat > 0 && flat < l.Count) Warn(what + " mixes [x, y] and [x, y, z]: " + flat + " of its " + l.Count + " points have no z, so they lie at z 0", line);
            return r;
        }

        static List<object> Pt(Vec3 v, bool flat) { return flat ? new List<object> { v.X, v.Y } : new List<object> { v.X, v.Y, v.Z }; }

        static List<object> Pts(IEnumerable<Vec3> p, bool flat)
        {
            List<object> r = new List<object>();
            foreach (Vec3 v in p) r.Add(Pt(v, flat));
            return r;
        }

        static bool IsPath(object v)
        {
            List<object> l = v as List<object>;
            return l != null && l.Count > 0 && l[0] is List<object> && ((List<object>)l[0]).Count > 0 && ((List<object>)l[0])[0] is double;
        }

        double Slop(ScadEnv e)
        {
            object v;
            return e.TryGet("$slop", out v) && v is double ? (double)v : 0.2;
        }

        List<Geom> One(Solid s) { return new List<Geom> { Wrap(s) }; }

        Shape2D ShapeArg(Dictionary<string, object> a, string key, SCall c, ScadEnv env, ScadEnv local)
        {
            object v = Get(a, key);
            if (v != null) return Region(v, c.Line);
            Solid s;
            Shape2D p;
            Combine(Children(c, env, local), out s, out p);
            return p;
        }

        static double Module(Dictionary<string, object> a)
        {
            if (a.ContainsKey("mod")) return Num(a, "mod", 1);
            if (a.ContainsKey("circ_pitch")) return Num(a, "circ_pitch", Math.PI) / Math.PI;
            if (a.ContainsKey("pitch")) return Num(a, "pitch", Math.PI) / Math.PI;
            if (a.ContainsKey("diam_pitch")) return 25.4 / Num(a, "diam_pitch", 25.4);
            return 1;
        }

        sealed class Screw
        {
            public string Name;
            public double D, Pitch, Close, Clear, Loose, SocketD, SocketK, Key, HexS, HexK, NutS, NutM, FlatD, ButtonD, ButtonK, InsertD, InsertL;
        }

        static readonly double[][] ScrewTable =
        {
            new[] { 2, 0.4, 2.2, 2.4, 2.6, 3.8, 2, 1.5, 4, 1.4, 4, 1.6, 4.4, 3.5, 1.1, 3.2, 4 },
            new[] { 2.5, 0.45, 2.7, 2.9, 3.1, 4.5, 2.5, 2, 5, 1.7, 5, 2, 5.5, 4.5, 1.4, 4, 5.7 },
            new[] { 3, 0.5, 3.2, 3.4, 3.6, 5.5, 3, 2.5, 5.5, 2, 5.5, 2.4, 6.72, 5.7, 1.65, 4, 5.7 },
            new[] { 4, 0.7, 4.3, 4.5, 4.8, 7, 4, 3, 7, 2.8, 7, 3.2, 8.96, 7.6, 2.2, 5.6, 8.1 },
            new[] { 5, 0.8, 5.3, 5.5, 5.8, 8.5, 5, 4, 8, 3.5, 8, 4.7, 11.2, 9.5, 2.75, 6.4, 9.5 },
            new[] { 6, 1, 6.4, 6.6, 7, 10, 6, 5, 10, 4, 10, 5.2, 13.44, 10.5, 3.3, 8, 12.7 },
            new[] { 8, 1.25, 8.4, 9, 10, 13, 8, 6, 13, 5.3, 13, 6.8, 17.92, 14, 4.4, 9.7, 12.7 },
            new[] { 10, 1.5, 10.5, 11, 12, 16, 10, 8, 16, 6.4, 16, 8.4, 22.4, 17.5, 5.5, 0, 0 },
            new[] { 12, 1.75, 13, 13.5, 14.5, 18, 12, 10, 18, 7.5, 18, 10.8, 26.88, 21, 6.6, 0, 0 },
            new[] { 16, 2, 17, 17.5, 18.5, 24, 16, 14, 24, 10, 24, 14.8, 33.6, 28, 8.8, 0, 0 },
            new[] { 20, 2.5, 21, 22, 24, 30, 20, 17, 30, 12.5, 30, 18, 40.32, 35, 11, 0, 0 }
        };

        Screw ScrewOf(object spec, int line, ref double length)
        {
            string s = (spec as string ?? "").Trim().ToUpperInvariant().Replace(" ", "");
            double want = spec is double ? (double)spec : 0, pitch = 0;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s, @"^M([0-9.]+)(?:X([0-9.]+))?(?:,([0-9.]+))?$");
            if (m.Success)
            {
                System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
                double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, inv, out want);
                if (m.Groups[2].Success) double.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.Float, inv, out pitch);
                double l;
                if (m.Groups[3].Success && double.IsNaN(length) && double.TryParse(m.Groups[3].Value, System.Globalization.NumberStyles.Float, inv, out l)) length = l;
            }
            foreach (double[] r in ScrewTable)
                if (Math.Abs(r[0] - want) < 1e-6)
                    return new Screw { Name = "M" + NumStr(r[0]), D = r[0], Pitch = pitch > 0 ? pitch : r[1], Close = r[2], Clear = r[3], Loose = r[4], SocketD = r[5], SocketK = r[6], Key = r[7], HexS = r[8], HexK = r[9], NutS = r[10], NutM = r[11], FlatD = r[12], ButtonD = r[13], ButtonK = r[14], InsertD = r[15], InsertL = r[16] };
            throw new ScadException("screw size " + Repr(spec) + " isn't known; use \"M2\", \"M2.5\", \"M3\", \"M4\", \"M5\", \"M6\", \"M8\", \"M10\", \"M12\", \"M16\" or \"M20\", or threaded_rod with your own size", line);
        }

        static Solid HexPrism(double across, double h) { return Solid.Cylinder(h, across / 2 / Math.Cos(Math.PI / 6), across / 2 / Math.Cos(Math.PI / 6), false, 6); }

        Solid Head(Screw s, string kind, out double wide)
        {
            wide = s.D;
            switch (kind)
            {
                case "none": case "": return null;
                case "hex": wide = s.HexS / Math.Cos(Math.PI / 6); return HexPrism(s.HexS, s.HexK);
                case "socket": wide = s.SocketD; return Solid.Difference(RoundShapes.Cyl(s.SocketK, s.SocketD / 2, s.SocketD / 2, 0, 0, 0, s.D * 0.06, 48).Translate(0, 0, s.SocketK / 2), HexPrism(s.Key, s.SocketK).Translate(0, 0, s.SocketK / 2));
                case "button": case "pan": wide = s.ButtonD; return Solid.Difference(RoundShapes.Cyl(s.ButtonK, s.ButtonD / 2, s.ButtonD / 2, 0, s.ButtonK * 0.95, 0, 0, 48).Translate(0, 0, s.ButtonK / 2), HexPrism(s.Key * 0.8, s.ButtonK).Translate(0, 0, s.ButtonK * 0.45));
                case "flat": wide = s.FlatD; { double k = (s.FlatD - s.D) / 2; return Solid.Difference(Solid.Cylinder(k, s.D / 2, s.FlatD / 2, false, 48).Translate(0, 0, -k), HexPrism(s.Key * 0.8, k).Translate(0, 0, -k * 0.6)); }
            }
            return null;
        }

        Solid ThreadedRod(double d, double l, double pitch, int starts, bool left, bool inside, double depth, double crest, double flank, double b1, double b2, double slop, ScadEnv env, int line, double phase = 0)
        {
            if (d <= 0 || l <= 0 || pitch <= 0) throw new ScadException("a thread needs a diameter, a length and a pitch above 0", line);
            if (depth >= d / 2) throw new ScadException("the thread is deeper than the rod is thick; use a smaller pitch", line);
            int seg = Math.Max(24, Frags(env, d / 2));
            if (l / pitch * seg > 60000) throw new ScadException("that thread has too many turns to draw; make it shorter or use a lower $fn", line);
            List<double[]> profile = Forms.ThreadProfile(d / 2, pitch, depth, crest, flank, inside ? slop : 0);
            return Forms.Thread(l, pitch, starts, left, profile, d / 2 + (inside ? slop : 0), b1, b2, inside, seg, phase);
        }

        List<Geom> ThreadModule(string n, SCall c, ScadEnv env, ScadEnv local)
        {
            Dictionary<string, object> a = Bind(c.Args, new[] { "d", "l", "pitch", "left_handed" }, env, local);
            double d = First(a, 10, "d"), l = First(a, 10, "l", "h", "length", "height"), pitch = First(a, n == "threaded_rod" ? 1.5 : 2, "pitch");
            if (a.ContainsKey("tpi")) pitch = 25.4 / Num(a, "tpi", 25.4);
            int starts = (int)First(a, 1, "starts");
            bool left = Truthy(Get(a, "left_handed")), inside = Truthy(Get(a, "internal"));
            double angle = First(a, n == "acme_threaded_rod" ? 29 : n == "square_threaded_rod" ? 0.1 : 30, "thread_angle");
            double depth = n == "threaded_rod" ? 0.61343 * pitch : First(a, pitch / 2, "thread_depth"), crest, flank;
            if (n == "threaded_rod") { crest = pitch / 8; flank = 30; if (inside) depth = 0.54127 * pitch; }
            else { flank = angle / 2; crest = Math.Max(pitch * 0.05, pitch / 2 - depth * Math.Tan(flank * Math.PI / 180)); }
            object bv = Get(a, "bevel");
            double auto = Math.Min(depth, l / 4), all = bv is double ? (double)bv : bv == null || Truthy(bv) ? auto : 0;
            double b1 = a.ContainsKey("bevel1") ? a["bevel1"] is double ? (double)a["bevel1"] : Truthy(a["bevel1"]) ? auto : 0 : all, b2 = a.ContainsKey("bevel2") ? a["bevel2"] is double ? (double)a["bevel2"] : Truthy(a["bevel2"]) ? auto : 0 : all;
            Solid s = ThreadedRod(d, l, pitch, starts, left, inside, depth, crest, flank, b1, b2, a.ContainsKey("slop") ? Num(a, "slop", 0.2) : Slop(local), local, c.Line);
            return One(Place(s, new Vec3(d, d, l), a, new Vec3(0, 0, 0), c.Line, Frame.Round(d / 2, d / 2, l)));
        }

        List<Geom> GearModule(string n, SCall c, ScadEnv env, ScadEnv local)
        {
            bool rack = n == "rack" || n == "rack2d", flat = n.EndsWith("2d"), ring = n.StartsWith("ring_"), bevel = n == "bevel_gear";
            Dictionary<string, object> a = Bind(c.Args, new[] { "circ_pitch", "teeth", bevel ? "face_width" : "thickness" }, env, local);
            double helical = First(a, 0, "helical"), mod = Module(a), pa = First(a, 20, "pressure_angle", "PA"), shift = First(a, 0, "profile_shift"), backlash = First(a, 0, "backlash"), clearance = First(a, mod / 4, "clearance");
            int teeth = (int)Math.Round(First(a, 11, "teeth"));
            double thick = First(a, 10, "thickness", "h", "height", "width");
            if (mod <= 0) throw new ScadException(n + " needs mod (or circ_pitch) above 0", c.Line);
            if (!rack && teeth < 4) throw new ScadException(n + " needs at least 4 teeth", c.Line);
            double beta = Math.Abs(helical) * Math.PI / 180, mt = mod / Math.Cos(beta), pt = Math.Atan(Math.Tan(pa * Math.PI / 180) / Math.Cos(beta)) * 180 / Math.PI;
            if (rack)
            {
                double add = mod, ded = mod + clearance, back = First(a, mod * 2, "backing"), tan = Math.Tan(pt * Math.PI / 180), p = Math.PI * mt, half = p / 4 - backlash / 4;
                if (a.ContainsKey("bottom")) back = Math.Max(0.1, Num(a, "bottom", 0) - ded);
                List<Vec2> o = new List<Vec2>();
                double w = teeth * p;
                o.Add(new Vec2(-w / 2, -ded - back));
                o.Add(new Vec2(w / 2, -ded - back));
                for (int i = teeth - 1; i >= 0; i--)
                {
                    double x = -w / 2 + p * (i + 0.5);
                    if (i == teeth - 1) o.Add(new Vec2(w / 2, -ded));
                    o.Add(new Vec2(x + half + ded * tan, -ded));
                    o.Add(new Vec2(x + half - add * tan, add));
                    o.Add(new Vec2(x - half + add * tan, add));
                    o.Add(new Vec2(x - half - ded * tan, -ded));
                    if (i == 0) o.Add(new Vec2(-w / 2, -ded));
                }
                Shape2D line = Shape2D.Polygon(o);
                if (flat) return new List<Geom> { Wrap(line) };
                Solid bar = line.Extrude(thick, true).Rotate(90, 0, 0);
                if (helical != 0) { double k = Math.Tan(helical * Math.PI / 180); bar = bar.Transform(new Mat4(new[] { 1, k, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0 })); }
                return One(Place(bar, new Vec3(w, thick, 2 * (ded + back)), a, new Vec3(0, 0, 0), c.Line));
            }
            if (bevel)
            {
                int mate = (int)Math.Round(First(a, teeth, "mate_teeth")), shaftTeeth = teeth;
                double sigma = First(a, 90, "shaft_angle") * Math.PI / 180;
                double cone = a.ContainsKey("pitch_angle") ? Num(a, "pitch_angle", 45) : Math.Atan2(Math.Sin(sigma), (double)mate / shaftTeeth + Math.Cos(sigma)) * 180 / Math.PI;
                double far = mod * teeth / 2 / Math.Sin(cone * Math.PI / 180);
                Solid b = Forms.Bevel(mod, teeth, cone, First(a, far / 3, "face_width", "thickness"), pa, clearance, backlash, First(a, 0, "shaft_diam"), First(a, mod * 2, "backing"));
                double bs = First(a, 0, "gear_spin");
                if (Truthy(Get(a, "mate")) && mate % 2 == 0) bs += 180.0 / teeth;
                if (bs != 0) b = b.Rotate(0, 0, bs);
                if (string.Equals(Get(a, "anchor") as string, "apex", StringComparison.OrdinalIgnoreCase)) return One(b.Translate(0, 0, -Forms.BevelTip(mod, teeth, cone, pa, clearance, backlash, First(a, mod * 2, "backing"))));
                Box3 bb = b.Bounds;
                return One(Place(b.Translate(0, 0, -bb.Size.Z / 2), bb.Size, a, new Vec3(0, 0, -1), c.Line));
            }
            List<Vec2> outline = Forms.Gear(mt, teeth, pt, shift, clearance, backlash, ring, ring ? (int)Math.Round(First(a, Math.Min(17, teeth / 2), "planet")) : 0);
            double rp = mt * teeth / 2, tip = 0, twist = 0;
            foreach (Vec2 q in outline) tip = Math.Max(tip, q.Length);
            Shape2D gear = Shape2D.Polygon(outline);
            double outer = tip;
            if (ring)
            {
                outer = Radius(a, tip + First(a, mod * 2, "backing", "width", "rim_width", "rim", "wall"), "or", "od");
                if (outer <= tip) throw new ScadException("ring_gear's outside must be larger than its teeth: above " + NumStr(Math.Round(2 * tip, 2)) + " mm across", c.Line);
                gear = Shape2D.Circle(outer, Math.Max(64, Frags(local, outer))).Difference(gear);
            }
            else
            {
                double bore = First(a, 0, "shaft_diam");
                if (bore > 0) gear = gear.Difference(Shape2D.Circle(bore / 2, Math.Max(24, Frags(local, bore / 2))));
            }
            double spin = First(a, 0, "gear_spin");
            if (ring && a.ContainsKey("planet"))
            {
                int planet = (int)Math.Round(First(a, 0, "planet")), sun = teeth - 2 * planet;
                if (planet < 4 || sun < 4) throw new ScadException("ring_gear with " + teeth + " teeth and planets with " + planet + " leaves " + sun + " teeth for the sun: ring = sun + 2 * planet", c.Line);
                if (planet % 2 == 0) spin += 180.0 / teeth;
            }
            if (spin != 0) gear = gear.Rotate(spin);
            if (flat) return new List<Geom> { Wrap(gear) };
            Solid s;
            if (helical == 0) s = gear.Extrude(thick, true);
            else
            {
                twist = Math.Tan(helical * Math.PI / 180) / rp * 180 / Math.PI;
                if (Truthy(Get(a, "herringbone")))
                {
                    int cuts = Math.Max(3, (int)Math.Ceiling(Math.Abs(twist * thick / 2) / 3));
                    Solid half = gear.Extrude(thick / 2, false, twist * thick / 2, cuts);
                    s = Solid.UnionAll(new List<Solid> { half, half.Mirror(0, 0, 1) });
                }
                else s = gear.Extrude(thick, true, twist * thick, Math.Max(3, (int)Math.Ceiling(Math.Abs(twist * thick) / 3)));
            }
            return One(Place(s, new Vec3(2 * outer, 2 * outer, thick), a, new Vec3(0, 0, 0), c.Line, Frame.Round(outer, outer, thick)));
        }

        Solid SweepOf(Shape2D shape, List<Vec3> path, Dictionary<string, object> a, bool upright, int line, string n)
        {
            if (shape == null || shape.IsEmpty) throw new ScadException(n + " needs a 2D shape: a path such as circle(d=5) or rect([4,2]) as its first value, or a 2D child", line);
            Forms.SweepSpec o = new Forms.SweepSpec();
            o.Closed = Truthy(Get(a, "closed"));
            o.Twist = Num(a, "twist", 0);
            string method = Get(a, "method") as string;
            object nv = Get(a, "normal");
            if (nv is List<object>) { o.Normal = V3(nv, 0, line, "normal"); o.HasNormal = o.Normal.Length > 1e-9; }
            o.Upright = upright || method == "manual";
            object sv = Get(a, "scale");
            if (sv is double) o.ScaleX = o.ScaleY = (double)sv;
            else if (sv is List<object>)
            {
                List<object> l = (List<object>)sv;
                if (l.Count == 2 && l[0] is double && l[1] is double) { o.ScaleX = (double)l[0]; o.ScaleY = (double)l[1]; }
                else if (l.Count > 2)
                {
                    double[] k = new double[l.Count];
                    for (int i = 0; i < k.Length; i++) k[i] = l[i] is double ? (double)l[i] : 1;
                    o.Size = Eased(k);
                }
            }
            bool folds;
            Solid s;
            try { s = Forms.Sweep(shape, path, o, out folds); }
            catch (ArgumentException e) { throw new ScadException(n + ": " + e.Message, line); }
            if (o.Slip > 0) Warn(n + ": with this twist the end doesn't line up with the start of the closed path (" + NumStr(Math.Round(o.Slip, 2)) + " mm off); twist by a full turn or by an angle at which the shape looks the same", line);
            if (folds) Warn(n + ": the path bends tighter than the shape is wide, so the sweep folds into itself there; use a larger bend radius or a narrower shape", line);
            return s;
        }

        static Func<double, double> Eased(double[] k)
        {
            int n = k.Length;
            double[] m = new double[n];
            for (int i = 1; i + 1 < n; i++)
            {
                double p = k[i] - k[i - 1], q = k[i + 1] - k[i];
                m[i] = p * q <= 0 ? 0 : 2 * p * q / (p + q);
            }
            m[0] = End(k[1] - k[0], k[2] - k[1]);
            m[n - 1] = End(k[n - 1] - k[n - 2], k[n - 2] - k[n - 3]);
            return delegate(double f)
            {
                double x = Math.Max(0, Math.Min(1, f)) * (n - 1);
                int i = Math.Min(n - 2, (int)Math.Floor(x));
                double t = x - i, t2 = t * t, t3 = t2 * t;
                return k[i] * (2 * t3 - 3 * t2 + 1) + m[i] * (t3 - 2 * t2 + t) + k[i + 1] * (3 * t2 - 2 * t3) + m[i + 1] * (t3 - t2);
            };
        }

        static double End(double near, double far)
        {
            double d = (3 * near - far) / 2;
            return d * near <= 0 ? 0 : near * far <= 0 && Math.Abs(d) > 3 * Math.Abs(near) ? 3 * near : d;
        }

        List<Geom> More(string n, SCall c, ScadEnv env, ScadEnv local)
        {
            switch (n)
            {
                case "threaded_rod": case "trapezoidal_threaded_rod": case "acme_threaded_rod": case "square_threaded_rod": case "buttress_threaded_rod":
                    return ThreadModule(n == "buttress_threaded_rod" ? "trapezoidal_threaded_rod" : n, c, env, local);
                case "threaded_nut":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "nutwidth", "id", "h", "pitch" }, env, local);
                        double id = First(a, 10, "id", "d"), w = First(a, id * 1.6, "nutwidth", "od"), h = First(a, id * 0.8, "h", "height", "l", "length", "thickness"), pitch = First(a, 1.5, "pitch");
                        Solid body = Get(a, "shape") as string == "square" ? Solid.Cube(w, w, h, true) : HexPrism(w, h).Translate(0, 0, -h / 2);
                        double wide = w / Math.Cos(Math.PI / 6) / 2, cut = (wide - w / 2) * 0.55;
                        if (Get(a, "shape") as string != "square" && (Get(a, "bevel") == null || Truthy(Get(a, "bevel")))) body = body.Intersection(RoundShapes.Cyl(h, wide, wide, 0, 0, cut, cut, 64));
                        Solid hole = ThreadedRod(id, h, pitch, (int)First(a, 1, "starts"), Truthy(Get(a, "left_handed")), true, 0.54127 * pitch, pitch / 8, 30, pitch * 0.4, pitch * 0.4, a.ContainsKey("slop") ? Num(a, "slop", 0.2) : Slop(local), local, c.Line);
                        return One(Place(body.Difference(hole), new Vec3(w, w, h), a, new Vec3(0, 0, 0), c.Line));
                    }
                case "screw_hole":
                case "insert_hole":
                case "screw":
                case "nut":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "spec", "head" }, env, local);
                        double l = First(a, double.NaN, "l", "length", "h", "depth");
                        Screw s = ScrewOf(Get(a, "spec"), c.Line, ref l);
                        string head = (Get(a, "head") as string ?? (n == "screw" ? "socket" : "none")).ToLowerInvariant();
                        if (n == "nut")
                        {
                            Solid hole = ThreadedRod(s.D, s.NutM, s.Pitch, 1, false, true, 0.54127 * s.Pitch, s.Pitch / 8, 30, s.Pitch * 0.4, s.Pitch * 0.4, Slop(local), local, c.Line);
                            double wide = s.NutS / Math.Cos(Math.PI / 6) / 2, cut = (wide - s.NutS / 2) * 0.55;
                            return One(Place(HexPrism(s.NutS, s.NutM).Translate(0, 0, -s.NutM / 2).Intersection(RoundShapes.Cyl(s.NutM, wide, wide, 0, 0, cut, cut, 64)).Difference(hole), new Vec3(s.NutS, s.NutS, s.NutM), a, new Vec3(0, 0, 0), c.Line));
                        }
                        int fr = Math.Max(32, Frags(local, s.D));
                        if (n == "insert_hole")
                        {
                            if (s.InsertD <= 0) throw new ScadException("insert_hole knows M2 to M8", c.Line);
                            if (double.IsNaN(l)) l = s.InsertL + 1;
                            Solid hole = Solid.UnionAll(new List<Solid> { Solid.Cylinder(l + 0.05, s.InsertD / 2, s.InsertD / 2, false, fr).Translate(0, 0, -l), Solid.Cylinder(0.55, s.InsertD / 2, s.InsertD / 2 + 0.55, false, fr).Translate(0, 0, -0.5) });
                            return One(Place(hole.Translate(0, 0, l / 2), new Vec3(s.InsertD, s.InsertD, l), a, new Vec3(0, 0, 0), c.Line, Frame.Round(s.InsertD / 2, s.InsertD / 2, l)));
                        }
                        if (double.IsNaN(l)) l = n == "screw" ? s.D * 4 : 20;
                        if (n == "screw")
                        {
                            double wide;
                            Solid top = Head(s, head, out wide);
                            Solid rod = ThreadedRod(s.D, l, s.Pitch, 1, Truthy(Get(a, "left_handed")), false, 0.61343 * s.Pitch, s.Pitch / 8, 30, 0.61343 * s.Pitch, 0, 0, local, c.Line).Translate(0, 0, -l / 2);
                            Solid all = top == null ? rod : Solid.UnionAll(new List<Solid> { rod, top });
                            object av = Get(a, "anchor");
                            if (av is List<object>) { Vec3 at = V3(av, 0, c.Line, "anchor"); Box3 bb = all.Bounds; all = all.Translate(0, 0, -(bb.Min.Z + bb.Max.Z) / 2 - at.Z * bb.Size.Z / 2); a.Remove("anchor"); }
                            return One(Place(all, new Vec3(wide, wide, 0), a, new Vec3(0, 0, 0), c.Line));
                        }
                        string fit = Get(a, "tolerance") as string ?? "normal";
                        double hd = (fit == "close" ? s.Close : fit == "loose" ? s.Loose : s.Clear) + First(a, 0, "oversize");
                        List<Solid> parts = new List<Solid>();
                        if (Truthy(Get(a, "thread"))) parts.Add(ThreadedRod(s.D, l, s.Pitch, 1, false, true, 0.54127 * s.Pitch, s.Pitch / 8, 30, 0, s.Pitch * 0.4, Slop(local), local, c.Line).Translate(0, 0, -l / 2));
                        else parts.Add(Solid.Cylinder(l + 0.05, hd / 2, hd / 2, false, fr).Translate(0, 0, -l));
                        object cb = Get(a, "counterbore");
                        double play = 0.4;
                        if (head == "flat")
                        {
                            double r = s.FlatD / 2 + play / 2, sink = cb is double ? (double)cb : 0;
                            parts.Add(Solid.Cylinder(r, 0, r, false, fr).Translate(0, 0, -r - sink));
                            parts.Add(Solid.Cylinder(sink + 0.05, r, r, false, fr).Translate(0, 0, -sink));
                        }
                        else if (head != "none" && head != "")
                        {
                            double k = head == "hex" ? s.HexK : head == "socket" ? s.SocketK : s.ButtonK, w = head == "hex" ? s.HexS / Math.Cos(Math.PI / 6) + 4 : head == "socket" ? s.SocketD : s.ButtonD;
                            double deep = cb is double ? (double)cb : cb != null && !Truthy(cb) ? 0 : k + 0.2;
                            if (deep > 0) parts.Add(Solid.Cylinder(deep + 0.05, (w + play) / 2, (w + play) / 2, false, fr).Translate(0, 0, -deep));
                        }
                        return One(Place(Solid.UnionAll(parts).Translate(0, 0, l / 2), new Vec3(hd, hd, l), a, new Vec3(0, 0, 0), c.Line, Frame.Round(hd / 2, hd / 2, l)));
                    }
                case "spur_gear": case "spur_gear2d": case "ring_gear": case "ring_gear2d": case "rack": case "rack2d": case "bevel_gear":
                    return GearModule(n, c, env, local);
                case "worm_gear":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "circ_pitch", "teeth", "worm_d", "thickness" }, env, local);
                        double mod = Module(a), d = First(a, mod * 10, "worm_d", "worm_diam", "d"), pa = First(a, 20, "pressure_angle");
                        int teeth = (int)Math.Round(First(a, 30, "teeth"));
                        if (mod <= 0) throw new ScadException("worm_gear needs mod (or circ_pitch) above 0", c.Line);
                        if (teeth < 10) throw new ScadException("worm_gear needs at least 10 teeth", c.Line);
                        if (d < mod * 5) throw new ScadException("worm_gear needs worm_d, the d of its worm: at least " + NumStr(mod * 5) + " mm for mod " + NumStr(mod), c.Line);
                        double thick = First(a, Math.Round(Forms.WormFace(mod, d)), "thickness", "h", "height", "width"), clearance = First(a, mod / 4, "clearance");
                        Solid s = Forms.WormGear(mod, teeth, d, thick, (int)First(a, 1, "starts", "worm_starts"), Truthy(Get(a, "left_handed")), pa, clearance, First(a, 0.3, "backlash"), First(a, 0, "shaft_diam"));
                        double spin = First(a, 0, "gear_spin"), outer = mod * teeth / 2 + mod;
                        if (spin != 0) s = s.Rotate(0, 0, spin);
                        return One(Place(s, new Vec3(2 * outer, 2 * outer, thick), a, new Vec3(0, 0, 0), c.Line, Frame.Round(outer, outer, thick)));
                    }
                case "worm":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "circ_pitch", "d", "l" }, env, local);
                        double mod = Module(a), d = First(a, mod * 10, "d"), l = First(a, mod * 20, "l", "h", "length"), pa = First(a, 20, "pressure_angle");
                        int starts = (int)First(a, 1, "starts");
                        double depth = 2.25 * mod, crest = Math.PI * mod / 2 - 2 * mod * Math.Tan(pa * Math.PI / 180) - First(a, 0, "backlash") / 2;
                        Solid s = ThreadedRod(d + 2 * mod, l, Math.PI * mod, starts, Truthy(Get(a, "left_handed")), false, depth, crest, pa, mod, mod, 0, local, c.Line, l / 2 - Math.PI * mod / 2);
                        return One(Place(s, new Vec3(d + 2 * mod, d + 2 * mod, l), a, new Vec3(0, 0, 0), c.Line));
                    }
                case "path_sweep":
                case "path_sweep2d":
                case "path_extrude":
                    {
                        Dictionary<string, object> a = Bind(c.Args, n == "path_extrude" ? new[] { "path" } : new[] { "shape", "path", "method" }, env, local);
                        Shape2D shape = ShapeArg(a, "shape", c, env, local);
                        return One(SweepOf(shape, PathOf(Get(a, "path"), c.Line, n + "'s path"), a, n == "path_sweep2d", c.Line, n));
                    }
                case "spiral_sweep":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "poly", "h", "r", "turns" }, env, local);
                        Shape2D shape = ShapeArg(a, "poly", c, env, local);
                        double h = First(a, 10, "h", "l", "height", "length"), turns = First(a, 1, "turns"), r = Radius(a, 10, "r", "d");
                        double r1 = Radius(a, r, "r1", "d1"), r2 = Radius(a, r, "r2", "d2");
                        if (shape == null || shape.IsEmpty) throw new ScadException("spiral_sweep needs a 2D shape", c.Line);
                        int per = Math.Max(24, Frags(local, Math.Max(r1, r2))), count = Math.Max(4, (int)Math.Ceiling(per * Math.Abs(turns)));
                        List<List<Vec3>> rings = new List<List<Vec3>>();
                        List<Solid> done = new List<Solid>();
                        foreach (List<List<Vec2>> g in shape.Groups())
                        {
                            rings.Clear();
                            for (int i = 0; i <= count; i++)
                            {
                                double f = (double)i / count, ang = 2 * Math.PI * turns * f, rr = r1 + (r2 - r1) * f, cs = Math.Cos(ang), sn = Math.Sin(ang);
                                List<Vec3> ring = new List<Vec3>();
                                foreach (Vec2 q in g[0]) ring.Add(new Vec3((rr + q.X) * cs, (rr + q.X) * sn, h * (f - 0.5) + q.Y));
                                rings.Add(ring);
                            }
                            done.Add(Forms.Coil(rings));
                        }
                        return One(Place(Solid.UnionAll(done), new Vec3(2 * r1, 2 * r1, h), a, new Vec3(0, 0, 0), c.Line));
                    }
                case "stroke":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "path", "width" }, env, local);
                        double w = First(a, 1, "width");
                        if (w <= 0) return new List<Geom>();
                        object pv = Get(a, "path");
                        List<object> l = pv as List<object>;
                        bool closed = Truthy(Get(a, "closed"));
                        List<Vec3> path = Forms.Tidy(PathOf(pv, c.Line, "stroke's path"), closed);
                        bool butt = Get(a, "endcaps") is string && (string)Get(a, "endcaps") == "butt";
                        if (l != null && Flat(l))
                        {
                            if (path.Count < 2) return new List<Geom> { Wrap(Shape2D.Circle(w / 2, Math.Max(12, Frags(local, w / 2))).Translate(path[0].X, path[0].Y)) };
                            return new List<Geom> { Wrap(Shape2D.Strip(path.ConvertAll(delegate(Vec3 v) { return new Vec2(v.X, v.Y); }), w, closed && path.Count > 2, butt, Math.Max(12, Frags(local, w / 2)))) };
                        }
                        int seg = Math.Max(12, Frags(local, w / 2));
                        Solid tube = SweepOf(Shape2D.Circle(w / 2, seg), path, a, false, c.Line, n);
                        if (closed || butt) return One(tube);
                        return One(Solid.UnionAll(new List<Solid> { tube, Solid.SphereFn(w / 2, seg).Translate(path[0]), Solid.SphereFn(w / 2, seg).Translate(path[path.Count - 1]) }));
                    }
                case "skin":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "profiles", "slices" }, env, local);
                        List<object> pl = Get(a, "profiles") as List<object>, zs = Get(a, "z") as List<object>;
                        if (pl == null || pl.Count < 2) throw new ScadException("skin needs a list of at least two profiles, each a list of points", c.Line);
                        List<List<Vec3>> profiles = new List<List<Vec3>>();
                        for (int i = 0; i < pl.Count; i++)
                        {
                            List<Vec3> p = PathOf(pl[i], c.Line, "skin's profile " + (i + 1));
                            if (zs != null && i < zs.Count && zs[i] is double) for (int k = 0; k < p.Count; k++) p[k] = new Vec3(p[k].X, p[k].Y, (double)zs[i]);
                            else if (Flat((List<object>)pl[i])) throw new ScadException("skin: 2D profiles need z=[...] with one height for each of them", c.Line);
                            profiles.Add(p);
                        }
                        string method = Get(a, "method") as string;
                        object slv = Get(a, "slices");
                        bool flow = Truthy(Get(a, "smooth"));
                        if (!(Get(a, "smooth") is bool) && !(slv is double) && Forms.Creased(profiles) > 0)
                        {
                            flow = true;
                            if (!skinTold && profiles.Count <= 12) Warn("skin is drawn as one flowing curve through its outlines; smooth=false makes it run straight from one to the next", c.Line);
                            skinTold = true;
                        }
                        try { return One(Forms.Skin(profiles, method != null && method != "direct", flow, Truthy(Get(a, "closed")), slv is double ? (int)(double)slv : 0)); }
                        catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                    }
                case "linear_sweep":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "region", "height" }, env, local);
                        Shape2D shape = ShapeArg(a, "region", c, env, local);
                        if (shape == null || shape.IsEmpty) throw new ScadException("linear_sweep needs a 2D shape", c.Line);
                        double h = First(a, 1, "height", "h", "l", "length"), twist = First(a, 0, "twist"), sc = First(a, 1, "scale");
                        Solid s = Get(a, "texture") == null ? shape.Extrude(h, false, twist, 0, sc, sc) : TexturedShape(shape, h, a, twist, delegate(double f) { return 1 + (sc - 1) * f; }, c.Line);
                        object center = Get(a, "center");
                        return One(Place(s.Translate(0, 0, -h / 2), new Vec3(shape.Max.X - shape.Min.X, shape.Max.Y - shape.Min.Y, h), a, center != null && Truthy(center) ? new Vec3(0, 0, 0) : new Vec3(0, 0, -1), c.Line));
                    }
                case "rotate_sweep":
                case "rotate_sweeploft":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "shape", "angle" }, env, local);
                        List<Vec3> raw = PathOf(Get(a, "shape"), c.Line, "rotate_sweep's shape");
                        List<Vec2> p = new List<Vec2>();
                        double widest = 0;
                        foreach (Vec3 v in raw) { p.Add(new Vec2(v.X, v.Y)); widest = Math.Max(widest, v.X); if (v.X < -1e-9) throw new ScadException("rotate_sweep needs every x to be 0 or more", c.Line); }
                        int cut = -1;
                        for (int i = 0; i < p.Count; i++) if (p[i].X < 1e-9 && p[(i + 1) % p.Count].X < 1e-9 && i + 1 < p.Count) cut = i;
                        if (cut >= 0) { List<Vec2> q = new List<Vec2>(); for (int i = 0; i < p.Count; i++) q.Add(p[(cut + 1 + i) % p.Count]); p = q; }
                        double up = 0;
                        for (int i = 0; i + 1 < p.Count; i++) up += p[i].X * p[i + 1].Y - p[i + 1].X * p[i].Y;
                        if (up < 0) p.Reverse();
                        double[] ts = TexSize(a);
                        string tex = Get(a, "texture") as string;
                        try { return One(Place(Forms.Revolved(p, tex, ts[0], ts[1], First(a, 1, "tex_depth"), First(a, 0, "tex_taper"), Math.Max(12, Frags(local, widest))), new Vec3(2 * widest, 2 * widest, 0), a, new Vec3(0, 0, 0), c.Line)); }
                        catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                    }
                case "cylindrical_extrude":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "ir", "or" }, env, local);
                        double or = Radius(a, 0, "or", "od"), ir = Radius(a, 0, "ir", "id");
                        if (or <= 0 && ir > 0) or = ir + 1;
                        if (ir <= 0 && or > 0) ir = or - 1;
                        if (ir >= or || or <= 0) throw new ScadException("cylindrical_extrude needs ir smaller than or", c.Line);
                        Shape2D shape = ShapeArg(a, "shape", c, env, local);
                        if (shape == null || shape.IsEmpty) { Warn("cylindrical_extrude needs a 2D shape inside it", c.Line); return new List<Geom>(); }
                        try { return One(Place(Forms.Wrapped(shape, ir, or, Math.Max(1, 360.0 / Math.Max(48, Frags(local, or)))), new Vec3(2 * or, 2 * or, 0), a, new Vec3(0, 0, 0), c.Line)); }
                        catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                    }
                case "blend":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "r", "detail" }, env, local);
                        double r = a.ContainsKey("d") ? Num(a, "d", 0) / 2 : Num(a, "r", 0);
                        List<Geom> ch = Children(c, env, local);
                        if (r <= 0) { Warn("blend needs a radius above 0, like blend(5)", c.Line); return ch; }
                        List<Solid> parts = new List<Solid>();
                        foreach (Geom g in ch) { if (g.S != null && !g.S.IsEmpty) parts.Add(g.S); else if (g.P != null) Warn("blend works on 3D shapes only", c.Line); }
                        string warning;
                        Solid done = Smooth3D.Blend(parts, r, First(a, 0, "detail"), out warning);
                        if (warning != null) Warn(warning, c.Line);
                        return One(done);
                    }
                case "round_edges":
                case "chamfer_edges":
                case "fillet":
                case "chamfer":
                    {
                        bool flat = n[0] == 'c';
                        Dictionary<string, object> a = Bind(c.Args, new[] { flat ? "c" : "r", "edges" }, env, local);
                        double r = a.ContainsKey("d") ? Num(a, "d", 0) / 2 : First(a, 0, flat ? "c" : "r", "r", "c", "radius", "size");
                        bool later = finishing == c;
                        SCall inner = c.Children.Count == 1 ? c.Children[0] as SCall : null;
                        finishing = r > 0 && inner != null && inner.Modifier == '\0' ? inner : null;
                        List<Geom> ch = Children(c, env, local);
                        finishing = null;
                        if (r <= 0) { Warn(n + " needs a size above 0, like " + n + "(2)", c.Line); return ch; }
                        Solid solid;
                        Shape2D plate;
                        Combine(ch, out solid, out plate);
                        if (solid == null || solid.IsEmpty) { Warn(n + " needs a 3D shape inside it", c.Line); return ch; }
                        List<Vec3> marks = null;
                        List<object> at = Get(a, "at") as List<object>, box = Get(a, "inside") as List<object>;
                        if (at != null && at.Count > 0) marks = at[0] is double ? new List<Vec3> { V3(at, 0, c.Line, "at") } : PathOf(at, c.Line, "at");
                        Box3 room = null;
                        if (box != null && box.Count == 2) { Vec3 p = V3(box[0], 0, c.Line, "inside"), q = V3(box[1], 0, c.Line, "inside"); room = new Box3(Vec3.Min(p, q), Vec3.Max(p, q)); }
                        object which = Get(a, "edges");
                        if (which is List<object> && marks == null) { marks = PathOf(which, c.Line, "edges"); which = null; }
                        List<string> notes = new List<string>(), kept = new List<string>();
                        Solid done;
                        EdgeStep step = new EdgeStep { Size = r, Chamfer = flat, Edges = which as string, Points = marks, Inside = room, Frags = delegate(double q) { return Frags(local, q); } };
                        step.Say = delegate(string note) { kept.Add(note); Warn(note, c.Line); };
                        step.Forget = delegate { foreach (string note in kept) Unwarn(note, c.Line); kept.Clear(); };
                        try { done = EdgeWork.Add(solid, step, notes, later); }
                        catch (ArgumentException e) { throw new ScadException(e.Message, c.Line); }
                        foreach (string note in notes) step.Say(note);
                        return One(done.Kept(solid));
                    }
                case "heightfield":
                    {
                        Dictionary<string, object> a = Bind(c.Args, new[] { "data", "size", "bottom", "maxz" }, env, local);
                        List<object> rows = Get(a, "data") as List<object>;
                        if (rows == null || rows.Count < 2 || !(rows[0] is List<object>)) throw new ScadException("heightfield needs a table of heights: [for (y=...) [for (x=...) z]]", c.Line);
                        int ny = rows.Count, nx = ((List<object>)rows[0]).Count;
                        if (nx < 2 || (long)nx * ny > 400000) throw new ScadException("heightfield takes 2 to 400,000 heights", c.Line);
                        object sv = Get(a, "size");
                        Vec3 size = sv == null ? new Vec3(100, 100, 0) : V3(sv, 0, c.Line, "size");
                        double most = First(a, double.MaxValue, "maxz"), least = double.MaxValue;
                        double[,] z = new double[nx, ny];
                        for (int j = 0; j < ny; j++)
                        {
                            List<object> row = rows[j] as List<object>;
                            for (int i = 0; i < nx; i++) { z[i, j] = Math.Min(most, row != null && i < row.Count && row[i] is double ? (double)row[i] : 0); least = Math.Min(least, z[i, j]); }
                        }
                        double floor = First(a, least - 1, "bottom");
                        if (floor >= least) floor = least - 0.01;
                        return One(Place(Forms.Field(z, size.X, size.Y, floor), new Vec3(size.X, size.Y, 0), a, new Vec3(0, 0, 0), c.Line));
                    }
            }
            return null;
        }

        static double[] TexSize(Dictionary<string, object> a)
        {
            object v = Get(a, "tex_size");
            List<object> l = v as List<object>;
            if (l != null && l.Count >= 2 && l[0] is double && l[1] is double) return new[] { Math.Max(0.2, (double)l[0]), Math.Max(0.2, (double)l[1]) };
            double d = v is double ? Math.Max(0.2, (double)v) : 5;
            return new[] { d, d };
        }

        Solid TexturedShape(Shape2D shape, double h, Dictionary<string, object> a, double twist, Func<double, double> grow, int line, Func<double, double> most = null, List<double> stops = null)
        {
            string name = Get(a, "texture") as string;
            if (name == null) throw new ScadException("texture should be a name in quotes: " + string.Join(", ", Forms.Textures), line);
            double[] ts = TexSize(a);
            double depth = First(a, 1, "tex_depth"), taper = First(a, 0, "tex_taper");
            List<Solid> pieces = new List<Solid>();
            try
            {
                foreach (List<List<Vec2>> g in shape.Groups())
                {
                    Solid s = Forms.Textured(g[0], h, grow, name, ts[0], ts[1], depth, taper, twist, most, stops);
                    for (int i = 1; i < g.Count; i++) s = s.Difference(Shape2D.Polygon(g[i]).Extrude(h + 0.02, false, twist, 0, grow(1), grow(1)).Translate(0, 0, -0.01));
                    pieces.Add(s);
                }
            }
            catch (ArgumentException e) { throw new ScadException(e.Message, line); }
            return Solid.UnionAll(pieces);
        }

        static Mat4 Moved(string n, List<object> a, Dictionary<string, object> named, Func<object, double, Vec3> vec, out bool known)
        {
            known = true;
            object f = a.Count > 0 ? a[0] : named.ContainsKey("v") ? named["v"] : named.ContainsKey("a") ? named["a"] : named.ContainsKey("z") ? named["z"] : named.ContainsKey("x") ? named["x"] : named.ContainsKey("y") ? named["y"] : null;
            double d = f is double ? (double)f : 0;
            switch (n)
            {
                case "move": case "translate": { Vec3 v = f is List<object> ? vec(f, 0) : new Vec3(0, 0, 0); return Mat4.Translate(v.X, v.Y, v.Z); }
                case "up": case "zmove": return Mat4.Translate(0, 0, d);
                case "down": return Mat4.Translate(0, 0, -d);
                case "right": case "xmove": return Mat4.Translate(d, 0, 0);
                case "left": return Mat4.Translate(-d, 0, 0);
                case "back": case "ymove": return Mat4.Translate(0, d, 0);
                case "fwd": return Mat4.Translate(0, -d, 0);
                case "xrot": return Mat4.RotateX(d);
                case "yrot": return Mat4.RotateY(d);
                case "zrot": return Mat4.RotateZ(d);
                case "rot": case "rotate": { if (f is List<object>) { Vec3 v = vec(f, 0); return Mat4.Rotate(v.X, v.Y, v.Z); } return named.ContainsKey("v") && named["v"] is List<object> ? Mat4.Rotate(d, vec(named["v"], 0)) : Mat4.RotateZ(d); }
                case "scale": { Vec3 v = vec(f, 1); return Mat4.Scale(v.X, v.Y, v.Z); }
                case "xscale": return Mat4.Scale(d, 1, 1);
                case "yscale": return Mat4.Scale(1, d, 1);
                case "zscale": return Mat4.Scale(1, 1, d);
                case "mirror": return Mat4.Mirror(vec(f, 0));
                case "xflip": return Mat4.Scale(-1, 1, 1);
                case "yflip": return Mat4.Scale(1, -1, 1);
                case "zflip": return Mat4.Scale(1, 1, -1);
            }
            known = false;
            return Mat4.Identity;
        }

        static object Carry(object p, Mat4 m)
        {
            List<object> l = p as List<object>;
            if (l == null) return p;
            if (l.Count > 0 && l[0] is double)
            {
                bool flat = l.Count < 3;
                Vec3 v = m.Apply(new Vec3((double)l[0], l.Count > 1 && l[1] is double ? (double)l[1] : 0, flat || !(l[2] is double) ? 0 : (double)l[2]));
                return Pt(v, flat && Math.Abs(v.Z) < 1e-12);
            }
            List<object> r = new List<object>(l.Count);
            foreach (object o in l) r.Add(Carry(o, m));
            return r;
        }

        static readonly HashSet<string> Movers = new HashSet<string> { "move", "translate", "up", "down", "left", "right", "fwd", "back", "xmove", "ymove", "zmove", "xrot", "yrot", "zrot", "rot", "rotate", "scale", "xscale", "yscale", "zscale", "mirror", "xflip", "yflip", "zflip" };

        static Vec3 Bezier(List<Vec3> p, int from, int count, double u)
        {
            Vec3[] q = new Vec3[count];
            for (int i = 0; i < count; i++) q[i] = p[from + i];
            for (int k = count - 1; k > 0; k--) for (int i = 0; i < k; i++) q[i] = q[i] + (q[i + 1] - q[i]) * u;
            return q[0];
        }

        static List<Vec3> Smoothed(List<Vec3> p, bool closed, int steps)
        {
            int n = p.Count;
            if (n < 3) return p;
            List<Vec3> r = new List<Vec3>();
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                Vec3 b = p[i], c = p[(i + 1) % n], a = i > 0 ? p[i - 1] : closed ? p[n - 1] : b * 2 - c, d = i + 2 < n ? p[i + 2] : closed ? p[(i + 2) % n] : c * 2 - b;
                double t1 = Math.Sqrt(Math.Max(1e-9, (b - a).Length)), t2 = t1 + Math.Sqrt(Math.Max(1e-9, (c - b).Length)), t3 = t2 + Math.Sqrt(Math.Max(1e-9, (d - c).Length));
                for (int s = 0; s < steps; s++)
                {
                    double t = t1 + (t2 - t1) * s / steps;
                    Vec3 a1 = a * ((t1 - t) / t1) + b * (t / t1), a2 = b * ((t2 - t) / (t2 - t1)) + c * ((t - t1) / (t2 - t1)), a3 = c * ((t3 - t) / (t3 - t2)) + d * ((t - t2) / (t3 - t2));
                    Vec3 b1 = a1 * ((t2 - t) / t2) + a2 * (t / t2), b2 = a2 * ((t3 - t) / (t3 - t1)) + a3 * ((t - t1) / (t3 - t1));
                    r.Add(b1 * ((t2 - t) / (t2 - t1)) + b2 * ((t - t1) / (t2 - t1)));
                }
            }
            if (!closed) r.Add(p[n - 1]);
            return r;
        }

        List<Vec3> Rounded(List<Vec3> p, bool closed, Func<int, double> size, string kind, ScadEnv env, int line)
        {
            int n = p.Count;
            List<Vec3> r = new List<Vec3>();
            for (int i = 0; i < n; i++)
            {
                if (!closed && (i == 0 || i == n - 1)) { r.Add(p[i]); continue; }
                Vec3 at = p[i], u = p[(i - 1 + n) % n] - at, v = p[(i + 1) % n] - at;
                double lu = u.Length, lv = v.Length, want = size(i);
                if (lu < 1e-9 || lv < 1e-9 || want <= 0) { r.Add(at); continue; }
                u = u / lu; v = v / lv;
                double half = Math.Acos(Math.Max(-1, Math.Min(1, u.Dot(v)))) / 2;
                if (half > Math.PI / 2 - 1e-4 || half < 1e-3) { r.Add(at); continue; }
                double joint = kind == "joint" ? want : kind == "cut" ? want / (1 / Math.Sin(half) - 1) / Math.Tan(half) : want / Math.Tan(half);
                double room = Math.Min(closed || i > 1 ? lu / 2 : lu, closed || i < n - 2 ? lv / 2 : lv);
                if (joint > room * 1.0001) { Warn("round_corners: the radius doesn't fit at corner " + i + ", so it is smaller there", line); joint = room; }
                double rad = joint * Math.Tan(half), sweep = Math.PI - 2 * half;
                Vec3 center = at + (u + v).Normalized * (rad / Math.Sin(half));
                int k = Math.Max(2, (int)Math.Ceiling(Frags(env, rad) * sweep / (2 * Math.PI)));
                Vec3 e1 = (at + u * joint - center) / rad, axis = u.Cross(v).Normalized * -1, e2 = axis.Cross(e1);
                for (int s = 0; s <= k; s++) { double a = sweep * s / k; r.Add(center + e1 * (rad * Math.Cos(a)) + e2 * (rad * Math.Sin(a))); }
            }
            return Forms.Tidy(r, closed);
        }

        bool MoreFunc(string n, List<object> a, Dictionary<string, object> named, ECall c, ScadEnv env, out object value)
        {
            value = null;
            Func<string, int, object> arg = delegate(string k, int i) { object v; return named.TryGetValue(k, out v) ? v : i >= 0 && i < a.Count ? a[i] : null; };
            Func<string, int, double, double> num = delegate(string k, int i, double def) { object v = arg(k, i); return v is double ? (double)v : def; };
            if (Movers.Contains(n))
            {
                bool known;
                bool bare = n == "xflip" || n == "yflip" || n == "zflip";
                Mat4 m = Moved(n, a, named, delegate(object v, double fill) { return V3(v, fill, c.Line, n); }, out known);
                object p = arg("p", bare ? 0 : 1);
                if (p == null && named.ContainsKey("path")) p = named["path"];
                if (p != null) { value = Carry(p, m); return true; }
                List<object> rows = new List<object>();
                Vec3 o = m.Apply(new Vec3(0, 0, 0)), x = m.Apply(new Vec3(1, 0, 0)) - o, y = m.Apply(new Vec3(0, 1, 0)) - o, z = m.Apply(new Vec3(0, 0, 1)) - o;
                rows.Add(new List<object> { x.X, y.X, z.X, o.X });
                rows.Add(new List<object> { x.Y, y.Y, z.Y, o.Y });
                rows.Add(new List<object> { x.Z, y.Z, z.Z, o.Z });
                rows.Add(new List<object> { 0.0, 0.0, 0.0, 1.0 });
                value = rows;
                return true;
            }
            switch (n)
            {
                case "arc":
                    {
                        List<object> three = arg("points", -1) as List<object> ?? arg("corner", -1) as List<object>;
                        int count = (int)num("n", 0, 0);
                        if (three != null && named.ContainsKey("points"))
                        {
                            List<Vec3> q = PathOf(three, c.Line, "arc's points");
                            if (q.Count < 3) throw new ScadException("arc(points=...) needs three points", c.Line);
                            Vec3 u = q[1] - q[0], v = q[2] - q[0], w = u.Cross(v);
                            double ww = w.Dot(w);
                            if (ww < 1e-14) { value = Pts(q, Flat(three)); return true; }
                            Vec3 center = q[0] + (w.Cross(u) * v.Dot(v) + v.Cross(w) * u.Dot(u)) / (2 * ww), e1 = q[0] - center, e2 = w.Normalized.Cross(e1);
                            double rad = e1.Length, end = Math.Atan2((q[2] - center).Dot(e2), (q[2] - center).Dot(e1));
                            if (end < 0) end += 2 * Math.PI;
                            if (count < 2) count = Math.Max(3, (int)Math.Ceiling(Frags(env, rad) * end / (2 * Math.PI)) + 1);
                            List<Vec3> o = new List<Vec3>();
                            for (int i = 0; i < count; i++) { double t = end * i / (count - 1); o.Add(center + e1 * Math.Cos(t) + e2 * Math.Sin(t)); }
                            value = Pts(o, Flat(three));
                            return true;
                        }
                        double r = named.ContainsKey("d") ? num("d", -1, 2) / 2 : num("r", 1, 1), a0 = num("start", -1, 0), a1 = a0 + 360;
                        object av = arg("angle", 2);
                        List<object> al = av as List<object>;
                        if (al != null && al.Count == 2) { a0 = (double)al[0]; a1 = (double)al[1]; }
                        else if (av is double) a1 = a0 + (double)av;
                        Vec3 cp = named.ContainsKey("cp") ? V3(named["cp"], 0, c.Line, "cp") : new Vec3(0, 0, 0);
                        if (count < 2) count = Math.Max(3, (int)Math.Ceiling(Frags(env, r) * Math.Abs(a1 - a0) / 360) + 1);
                        List<Vec3> pts = new List<Vec3>();
                        for (int i = 0; i < count; i++) { double t = (a0 + (a1 - a0) * i / (count - 1)); pts.Add(new Vec3(cp.X + r * Trig(t, 1), cp.Y + r * Trig(t, 0), 0)); }
                        if (Truthy(arg("wedge", -1))) pts.Insert(0, cp);
                        value = Pts(pts, true);
                        return true;
                    }
                case "helix":
                    {
                        double l = named.ContainsKey("h") ? num("h", -1, 10) : named.ContainsKey("length") ? num("length", -1, 10) : num("l", 0, 10), turns = num("turns", 1, 1);
                        double r = named.ContainsKey("d") ? num("d", -1, 2) / 2 : num("r", 3, 1), r1 = named.ContainsKey("d1") ? num("d1", -1, 2) / 2 : num("r1", -1, r), r2 = named.ContainsKey("d2") ? num("d2", -1, 2) / 2 : num("r2", -1, r);
                        int k = Math.Max(4, (int)Math.Ceiling(Math.Max(24, Frags(env, Math.Max(r1, r2))) * Math.Abs(turns)));
                        List<Vec3> o = new List<Vec3>();
                        for (int i = 0; i <= k; i++) { double f = (double)i / k, t = 360 * turns * f, rr = r1 + (r2 - r1) * f; o.Add(new Vec3(rr * Trig(t, 1), rr * Trig(t, 0), l * f)); }
                        value = Pts(o, false);
                        return true;
                    }
                case "ellipse":
                    {
                        object dv = arg("d", -1);
                        Vec3 r = dv != null ? V3(dv, 1, c.Line, "ellipse") * 0.5 : V3(arg("r", 0) ?? 1.0, 1, c.Line, "ellipse");
                        int k = Frags(env, Math.Max(r.X, r.Y));
                        List<Vec3> o = new List<Vec3>();
                        for (int i = 0; i < k; i++) o.Add(new Vec3(r.X * Trig(360.0 * i / k, 1), r.Y * Trig(360.0 * i / k, 0), 0));
                        value = Pts(o, true);
                        return true;
                    }
                case "star":
                    {
                        int k = (int)num("n", 0, 5);
                        double or = named.ContainsKey("d") ? num("d", -1, 2) / 2 : named.ContainsKey("od") ? num("od", -1, 2) / 2 : named.ContainsKey("or") ? num("or", -1, 1) : num("r", 1, 1);
                        double ir = named.ContainsKey("id") ? num("id", -1, 1) / 2 : num("ir", 2, or / 2);
                        double step = num("step", -1, 0);
                        if (step > 0) ir = or * Math.Cos(Math.PI * step / k) / Math.Cos(Math.PI * (step - 1) / k);
                        List<Vec3> o = new List<Vec3>();
                        for (int i = 0; i < 2 * k; i++) { double t = 180.0 * i / k, r = i % 2 == 0 ? or : ir; o.Add(new Vec3(r * Trig(t, 1), r * Trig(t, 0), 0)); }
                        value = Pts(o, true);
                        return true;
                    }
                case "bezier_points":
                    {
                        List<Vec3> p = PathOf(arg("bezier", 0), c.Line, n);
                        bool flat = Flat((List<object>)arg("bezier", 0));
                        object u = arg("u", 1);
                        if (u is double) { value = Pt(Bezier(p, 0, p.Count, (double)u), flat); return true; }
                        List<object> o = new List<object>();
                        foreach (object x in Iterate(u, c.Line)) if (x is double) o.Add(Pt(Bezier(p, 0, p.Count, (double)x), flat));
                        value = o;
                        return true;
                    }
                case "bezier_curve":
                case "bezpath_curve":
                    {
                        object src = arg(n == "bezier_curve" ? "bezier" : "bezpath", 0);
                        List<Vec3> p = PathOf(src, c.Line, n);
                        int steps = Math.Max(1, (int)num("splinesteps", 1, 16)), deg = n == "bezier_curve" ? p.Count - 1 : (int)num("N", 2, 3);
                        if (deg < 1 || (p.Count - 1) % deg != 0) throw new ScadException(n + " needs " + deg + " times some number, plus 1, points; it got " + p.Count, c.Line);
                        List<Vec3> o = new List<Vec3>();
                        for (int s = deg; s + deg < p.Count; s += deg)
                        {
                            Vec3 come = p[s] - p[s - 1], go = p[s + 1] - p[s];
                            if (come.Length < 1e-6 || go.Length < 1e-6) continue;
                            double turn = Math.Acos(Math.Max(-1, Math.Min(1, come.Normalized.Dot(go.Normalized)))) * 180 / Math.PI;
                            if (turn > 3 && turn < 65) Warn(n + ": the curve has a kink of " + Math.Round(turn) + " degrees at " + ModelCheck.P(p[s]) + ". For a smooth curve the point before it, that point and the point after it lie on one line", c.Line);
                        }
                        for (int s = 0; s + deg < p.Count; s += deg) for (int i = 0; i < steps; i++) o.Add(Bezier(p, s, deg + 1, (double)i / steps));
                        if (named.ContainsKey("endpoint") ? Truthy(named["endpoint"]) : true) o.Add(p[p.Count - 1]);
                        value = Pts(o, Flat((List<object>)src));
                        return true;
                    }
                case "smooth_path":
                    {
                        object src = arg("path", 0);
                        value = Pts(Smoothed(Forms.Tidy(PathOf(src, c.Line, n), Truthy(arg("closed", -1))), Truthy(arg("closed", -1)), Math.Max(1, (int)num("splinesteps", -1, 10))), Flat((List<object>)src));
                        return true;
                    }
                case "round_corners":
                    {
                        object src = arg("path", 0);
                        string kind = named.ContainsKey("cut") ? "cut" : named.ContainsKey("joint") ? "joint" : "radius";
                        object sz = kind == "radius" ? arg("radius", -1) ?? arg("r", 2) : named[kind];
                        List<object> each = sz as List<object>;
                        double same = sz is double ? (double)sz : 0;
                        bool closed = !named.ContainsKey("closed") || Truthy(named["closed"]);
                        int skip = closed ? 0 : 1;
                        value = Pts(Rounded(Forms.Tidy(PathOf(src, c.Line, n), closed), closed, delegate(int i) { return each == null ? same : i - skip >= 0 && i - skip < each.Count && each[i - skip] is double ? (double)each[i - skip] : 0; }, kind, env, c.Line), Flat((List<object>)src));
                        return true;
                    }
                case "path_length":
                case "resample_path":
                case "subdivide_path":
                    {
                        object src = arg("path", 0);
                        bool closed = n == "path_length" ? Truthy(arg("closed", 1)) : !named.ContainsKey("closed") || Truthy(named["closed"]);
                        List<Vec3> p = Forms.Tidy(PathOf(src, c.Line, n), closed);
                        double total = 0;
                        int segs = closed ? p.Count : p.Count - 1;
                        for (int i = 0; i < segs; i++) total += (p[(i + 1) % p.Count] - p[i]).Length;
                        if (n == "path_length") { value = total; return true; }
                        double gap = named.ContainsKey("spacing") ? num("spacing", -1, 1) : named.ContainsKey("maxlen") ? num("maxlen", -1, 1) : 0;
                        List<Vec3> o = new List<Vec3>();
                        if (n == "subdivide_path")
                        {
                            if (gap <= 0) gap = total / Math.Max(1, num("n", 1, p.Count));
                            for (int i = 0; i < segs; i++)
                            {
                                Vec3 q = p[i], w = p[(i + 1) % p.Count];
                                int k = Math.Max(1, (int)Math.Ceiling((w - q).Length / gap - 1e-9));
                                for (int s = 0; s < k; s++) o.Add(q + (w - q) * ((double)s / k));
                            }
                            if (!closed) o.Add(p[p.Count - 1]);
                        }
                        else
                        {
                            int k = gap > 0 ? Math.Max(2, (int)Math.Round(total / gap) + (closed ? 0 : 1)) : Math.Max(2, (int)num("n", 1, p.Count));
                            int seg = 0;
                            double done = 0;
                            for (int i = 0; i < k; i++)
                            {
                                double want = total * i / (closed ? k : k - 1);
                                double len = (p[(seg + 1) % p.Count] - p[seg]).Length;
                                while (seg + 1 < segs && done + len < want - 1e-9) { done += len; seg++; len = (p[(seg + 1) % p.Count] - p[seg]).Length; }
                                o.Add(p[seg] + (p[(seg + 1) % p.Count] - p[seg]) * Math.Min(1, len > 0 ? (want - done) / len : 0));
                            }
                        }
                        value = Pts(o, Flat((List<object>)src));
                        return true;
                    }
                case "path3d":
                    {
                        List<Vec3> p = PathOf(arg("path", 0), c.Line, n);
                        object z = arg("fill", 1);
                        if (z is double) for (int i = 0; i < p.Count; i++) p[i] = new Vec3(p[i].X, p[i].Y, (double)z);
                        value = Pts(p, false);
                        return true;
                    }
                case "path2d": value = Pts(PathOf(arg("path", 0), c.Line, n), true); return true;
                case "reverse":
                    {
                        List<object> l = arg("list", 0) as List<object>;
                        if (l != null) { List<object> r = new List<object>(l); r.Reverse(); value = r; return true; }
                        string s = arg("list", 0) as string;
                        if (s != null) { char[] ch = s.ToCharArray(); Array.Reverse(ch); value = new string(ch); }
                        return true;
                    }
                case "apply":
                    {
                        List<object> rows = arg("transform", 0) as List<object>;
                        double[] mv = { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0 };
                        if (rows != null)
                            for (int i = 0; i < 3 && i < rows.Count; i++)
                            {
                                List<object> row = rows[i] as List<object>;
                                for (int j = 0; row != null && j < 4 && j < row.Count; j++) if (row[j] is double) mv[i * 4 + j] = (double)row[j];
                            }
                        value = Carry(arg("points", 1), new Mat4(mv));
                        return true;
                    }
                case "union":
                case "difference":
                case "intersection":
                case "exclusive_or":
                    {
                        List<object> given = a.Count == 1 && a[0] is List<object> && ((List<object>)a[0]).Count > 0 && !IsPath(a[0]) ? (List<object>)a[0] : a;
                        List<Shape2D> shapes = new List<Shape2D>();
                        foreach (object o in given) shapes.Add(Region(o, c.Line) ?? Shape2D.Empty);
                        if (shapes.Count == 0) { value = new List<object>(); return true; }
                        Shape2D r = shapes[0];
                        for (int i = 1; i < shapes.Count; i++)
                            r = n == "union" ? r.Union(shapes[i]) : n == "difference" ? r.Difference(shapes[i]) : n == "intersection" ? r.Intersection(shapes[i]) : r.Union(shapes[i]).Difference(r.Intersection(shapes[i]));
                        List<object> rings = new List<object>();
                        foreach (List<Vec2> ring in r.Rings) rings.Add(PathValue(ring));
                        value = rings;
                        return true;
                    }
                case "offset":
                    {
                        Shape2D s = Region(arg("path", 0), c.Line);
                        if (s == null) return true;
                        double r = num("r", 1, 0);
                        s = named.ContainsKey("delta") ? s.OffsetDelta(num("delta", -1, 0), Truthy(arg("chamfer", -1))) : s.Offset(r, Frags(env, Math.Abs(r)));
                        List<Vec2> best = null;
                        foreach (List<Vec2> ring in s.Rings) if (best == null || Math.Abs(Shape2D.SignedArea(ring)) > Math.Abs(Shape2D.SignedArea(best))) best = ring;
                        value = best == null ? new List<object>() : PathValue(best);
                        return true;
                    }
            }
            return false;
        }
    }
}
