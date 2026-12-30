using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    static class Drive
    {
        internal sealed class Loose
        {
            public PartBody Hole, Shaft;
            public double Wide;
            public bool Tight;
        }

        static readonly Regex Runs = new Regex(@"bearing|bushing|\bring\b|washer|spacer|laakeri|\blager|roulement|rodamiento|cuscinetto", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Regex Pins = new Regex(@"\bpins?\b|\bdowels?\b|\bkeys?\b|hinge|tappi|sarana", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Regex Sits = new Regex(@"gland|grommet|connector|socket|\bjack|\bplugs?\b|button|switch|\bleds?\b|sensor|cable|\bwires?\b|\bcord|\bhose|\btub(?:e|ing)|\bpipe|fitting|\bbarb|magnet|\bfeet\b|\bfoot\b|stopper|batter|\bcell|18650|\blens|\bbulb|speaker|buzzer|antenna|\bprobe|\bvial|\bbottle|\bcups?\b|\bpot\b|\bjar", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool Skip(PartBody b) { return (b.Ghost || b.Bought != null) && (Sits.IsMatch(b.Name.Replace('_', ' ')) || b.Bought != null && Sits.IsMatch(b.Bought)) || MoveCheck.Fastens(b) || Pins.IsMatch(b.Name) || Runs.IsMatch(b.Name) || b.Bought != null && Runs.IsMatch(b.Bought) || b.Mesh.Triangles.Count > 250000; }

        static Mat4 Around(Vec3 mid, Vec3 dir, double degrees) { return Mat4.Translate(mid.X, mid.Y, mid.Z) * Mat4.Rotate(degrees, dir) * Mat4.Translate(-mid.X, -mid.Y, -mid.Z); }

        static double Apart(PartBody a, PartBody b) { Vec3 p, q; return TriDist.Min(a.Index, b.Index, out p, out q); }

        static bool Near(PartBody a, PartBody b, double within) { Vec3 at; return TriDist.Near(a.Index, b.Index, Mat4.Identity, within, out at); }

        public static List<Loose> Find(List<PartBody> bodies)
        {
            List<Loose> l = new List<Loose>();
            Stopwatch clock = Stopwatch.StartNew();
            foreach (PartBody a in bodies)
            {
                if (Skip(a)) continue;
                foreach (RoundThings.Bore h in RoundThings.Bores(a.Mesh, true))
                {
                    if (h.To - h.From < 0.8) continue;
                    foreach (PartBody b in bodies)
                    {
                        if (b == a || Skip(b) || l.Exists(delegate(Loose x) { return x.Hole == a && x.Shaft == b || x.Hole == b && x.Shaft == a; }) || !Fills(b, h, h.Core)) continue;
                        if (clock.ElapsedMilliseconds > 5000) return l;
                        bool tight;
                        if (Turns(a, b, h.Mid, h.Dir, bodies, h, out tight)) l.Add(new Loose { Hole = a, Shaft = b, Wide = h.Wide, Tight = tight && Fills(b, h, h.Wide / 2 - Math.Max(0.03, h.Wide * 0.0012)) });
                    }
                }
            }
            return l;
        }

        internal static bool Fills(PartBody b, RoundThings.Bore h, double far)
        {
            Box3 box = b.Index.Bounds;
            Vec3 mid = h.Mid, u = (Math.Abs(h.Dir.X) < 0.8 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0)).Cross(h.Dir).Normalized, v = h.Dir.Cross(u);
            if (mid.X < box.Min.X - h.To + h.From || mid.X > box.Max.X + h.To - h.From || mid.Y < box.Min.Y - h.To + h.From || mid.Y > box.Max.Y + h.To - h.From || mid.Z < box.Min.Z - h.To + h.From || mid.Z > box.Max.Z + h.To - h.From) return false;
            int hits = 0;
            for (int i = 0; i < 5; i++)
            {
                Vec3 p = mid + h.Dir * ((h.To - h.From) * ((i + 0.5) / 5 - 0.5));
                int inside = 0;
                for (int k = 0; k < 6; k++) if (b.Index.Contains(p + (u * Math.Cos(k * Math.PI / 3 + 0.2) + v * Math.Sin(k * Math.PI / 3 + 0.2)) * far)) inside++;
                if (inside > 3) hits++;
            }
            return hits > 1;
        }

        static bool Turns(PartBody a, PartBody b, Vec3 mid, Vec3 dir, List<PartBody> bodies, RoundThings.Bore h, out bool tight)
        {
            tight = Near(a, b, 0.01);
            if (Held(a, b, mid, dir)) return false;
            double r = h.Wide / 2 + 1.5, half = (h.To - h.From) / 2 + 1.5;
            Vec3 reach = new Vec3(Math.Abs(dir.X) * half + r, Math.Abs(dir.Y) * half + r, Math.Abs(dir.Z) * half + r);
            Box3 near = new Box3(mid - reach, mid + reach);
            foreach (PartBody c in bodies)
            {
                if (c == a || c == b || !c.Index.Bounds.Overlaps(near, 0) || Runs.IsMatch(c.Name)) continue;
                if (!Near(c, a, 0.35) || !Near(c, b, 0.35)) continue;
                if (Held(c, b, mid, dir) && Held(c, a, mid, dir)) return false;
            }
            return true;
        }

        static bool Held(PartBody a, PartBody b, Vec3 mid, Vec3 dir) { return Stops(a, b, mid, dir, 1) && Stops(a, b, mid, dir, -1); }

        static bool Stops(PartBody a, PartBody b, Vec3 mid, Vec3 dir, int way)
        {
            Vec3 at;
            if (!Near(a, b, 0.01))
            {
                foreach (double turn in new[] { 4.0, 8, 13, 19, 26, 34, 43, 53, 64 })
                    if (TriDist.Near(a.Index, b.Index, Around(mid, dir, way * turn), 0.002, out at)) return true;
                return false;
            }
            double was = PartBody.Overlap(a.Solid, b.Solid, out at);
            foreach (double turn in new[] { 9.0, 22, 40, 60 })
                if (PartBody.Overlap(a.Solid, b.Solid.Transform(Around(mid, dir, way * turn)), out at) > was * 1.35 + 0.6) return true;
            return false;
        }

        static string Called(PartBody b) { return b.Kin ?? b.Name; }

        public static string Says(List<Loose> l)
        {
            if (l.Count == 0) return "";
            List<string> kinds = new List<string>();
            Dictionary<string, int> count = new Dictionary<string, int>();
            foreach (Loose x in l)
            {
                string k = Called(x.Hole) + " on " + Called(x.Shaft) + " (" + ModelCheck.Mm(x.Wide) + " mm hole" + (x.Tight ? ", pressed on" : "") + ")";
                if (!count.ContainsKey(k)) { count[k] = 0; kinds.Add(k); }
                count[k]++;
            }
            for (int i = 0; i < kinds.Count; i++) if (count[kinds[i]] > 1) kinds[i] = count[kinds[i]].ToString(CultureInfo.InvariantCulture) + " x " + kinds[i];
            string rest = kinds.Count > 8 ? " and " + (kinds.Count - 8) + " more" : "";
            if (kinds.Count > 8) kinds.RemoveRange(8, kinds.Count - 8);
            return "Round on round, so each of these turns by itself: " + string.Join("; ", kinds.ToArray()) + rest + ". Fine for a wheel that rolls or a hinge. Where one has to take the other along, nothing does it yet: a flat side or splines on both, a pin or screw through both, or one piece.\n";
        }

        public static string Faults(MoveCheck move, List<Loose> loose)
        {
            string a = loose == null ? null : Slips(move, loose), b = Idle(move);
            return a == null ? b : b == null ? a : a + "; and " + b;
        }

        static string Slips(MoveCheck move, List<Loose> loose)
        {
            List<string> l = new List<string>();
            foreach (List<PartBody> group in move.Groups())
                foreach (Loose x in loose)
                {
                    string s = Called(x.Hole) + " on " + Called(x.Shaft);
                    if (group.Contains(x.Hole) && group.Contains(x.Shaft) && !l.Contains(s)) l.Add(s);
                }
            return l.Count == 0 ? null : string.Join(", ", l.ToArray()) + ": they are moved together here, but it is a round hole on a round shaft, so in real life it slips. A flat side or splines on both, a pin or screw through both, or one piece makes them turn together";
        }

        static string Idle(MoveCheck move)
        {
            List<List<PartBody>> groups = move.Groups();
            if (groups.Count < 2 || groups.Count > 12) return null;
            Stopwatch clock = Stopwatch.StartNew();
            List<int> driven = new List<int> { 0 }, left = new List<int>();
            for (int i = 1; i < groups.Count; i++) if (i >= move.Asks.Count || !move.Asks[i].Driven) left.Add(i);
            for (int k = 0; k < driven.Count; k++)
                for (int j = left.Count - 1; j >= 0; j--)
                {
                    if (clock.ElapsedMilliseconds > 6000) return null;
                    if (!Reaches(groups[driven[k]], move.Asks[driven[k]], groups[left[j]])) continue;
                    driven.Add(left[j]);
                    left.RemoveAt(j);
                }
            List<string> l = new List<string>();
            foreach (int i in left)
            {
                string near = null;
                double best = 4;
                foreach (int k in driven)
                    foreach (PartBody a in groups[k])
                        foreach (PartBody b in groups[i])
                        {
                            if (!a.Index.Bounds.Overlaps(b.Index.Bounds, best)) continue;
                            double d = Apart(a, b);
                            if (d < best) { best = d; near = Called(a); }
                        }
                if (near != null) l.Add(Called(groups[i][0]) + " (" + ModelCheck.Mm(best) + " mm from " + near + ")");
            }
            return l.Count == 0 ? null : "turned alone, " + Called(groups[0][0]) + " never pushes against " + string.Join(" or ", l.ToArray()) + ", so it can't drive it: bring the teeth or the catch closer";
        }

        static bool Reaches(List<PartBody> from, MoveAsk ask, List<PartBody> to)
        {
            foreach (PartBody a in from)
                foreach (PartBody b in to)
                {
                    if (!a.Index.Bounds.Overlaps(b.Index.Bounds, 4)) continue;
                    double d = Apart(a, b);
                    if (d > 4) continue;
                    if (d < 0.002) return true;
                    foreach (int way in new[] { 1, -1 })
                        for (int i = 1; i <= 40; i++)
                        {
                            Mat4 m = ask.Turn != 0 ? Around(ask.About, ask.Axis, way * i * 0.75) : Mat4.Translate(ask.Slide.Normalized.X * way * i * 0.25, ask.Slide.Normalized.Y * way * i * 0.25, ask.Slide.Normalized.Z * way * i * 0.25);
                            Vec3 at;
                            if (TriDist.Near(b.Index, a.Index, m, 0.002, out at)) return true;
                        }
                }
            return false;
        }
    }
}
