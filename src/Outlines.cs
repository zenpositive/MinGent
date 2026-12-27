using System;
using System.Collections.Generic;

namespace MinGent.Workspace
{
    static class Outlines
    {
        const double Eps = 1e-7;

        sealed class Points
        {
            public readonly List<Vec2> At = new List<Vec2>();
            readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>(MinGent.Workspace.LongKeys.Mixed);
            const double Cell = 1e-6;

            public int Id(Vec2 p)
            {
                long x = (long)Math.Floor(p.X / Cell), y = (long)Math.Floor(p.Y / Cell);
                for (long i = x - 1; i <= x + 1; i++)
                    for (long j = y - 1; j <= y + 1; j++)
                    {
                        List<int> l;
                        if (!cells.TryGetValue((i << 32) ^ (j & 0xffffffffL), out l)) continue;
                        foreach (int k in l) if ((At[k] - p).Length <= Eps) return k;
                    }
                List<int> own;
                long key = (x << 32) ^ (y & 0xffffffffL);
                if (!cells.TryGetValue(key, out own)) cells[key] = own = new List<int>();
                own.Add(At.Count);
                At.Add(p);
                return At.Count - 1;
            }
        }

        static double Along(Vec2 a, Vec2 b, Vec2 p, out double off)
        {
            Vec2 d = b - a;
            double l = d.Dot(d), t = l < 1e-30 ? 0 : (p - a).Dot(d) / l;
            off = (a + d * t - p).Length;
            return t;
        }

        static bool Split(Points pts, List<int[]> seg)
        {
            int n = seg.Count;
            int[] order = new int[n];
            double[] lo = new double[n], hi = new double[n], yl = new double[n], yh = new double[n];
            for (int i = 0; i < n; i++)
            {
                Vec2 a = pts.At[seg[i][0]], b = pts.At[seg[i][1]];
                order[i] = i;
                lo[i] = Math.Min(a.X, b.X) - Eps; hi[i] = Math.Max(a.X, b.X) + Eps;
                yl[i] = Math.Min(a.Y, b.Y) - Eps; yh[i] = Math.Max(a.Y, b.Y) + Eps;
            }
            Array.Sort((double[])lo.Clone(), order);
            List<int>[] cuts = new List<int>[n];
            Action<int, int> cut = delegate(int s, int id)
            {
                if (id == seg[s][0] || id == seg[s][1]) return;
                if (cuts[s] == null) cuts[s] = new List<int>();
                if (!cuts[s].Contains(id)) cuts[s].Add(id);
            };
            for (int u = 0; u < n; u++)
            {
                int i = order[u], a = seg[i][0], b = seg[i][1];
                Vec2 pa = pts.At[a], pb = pts.At[b];
                for (int v = u + 1; v < n; v++)
                {
                    int j = order[v];
                    if (lo[j] > hi[i]) break;
                    if (yl[j] > yh[i] || yh[j] < yl[i]) continue;
                    int c = seg[j][0], d = seg[j][1];
                    if ((a == c && b == d) || (a == d && b == c)) continue;
                    Vec2 pc = pts.At[c], pd = pts.At[d];
                    bool touch = a == c || a == d || b == c || b == d;
                    double off, t;
                    foreach (int e in new[] { c, d })
                    {
                        if (e == a || e == b) continue;
                        t = Along(pa, pb, pts.At[e], out off);
                        if (off <= Eps && t > 0 && t < 1) { cut(i, e); touch = true; }
                    }
                    foreach (int e in new[] { a, b })
                    {
                        if (e == c || e == d) continue;
                        t = Along(pc, pd, pts.At[e], out off);
                        if (off <= Eps && t > 0 && t < 1) { cut(j, e); touch = true; }
                    }
                    if (touch) continue;
                    double d1 = (pd - pc).Cross(pa - pc), d2 = (pd - pc).Cross(pb - pc), d3 = (pb - pa).Cross(pc - pa), d4 = (pb - pa).Cross(pd - pa);
                    if (d1 > 0 == d2 > 0 || d3 > 0 == d4 > 0 || d1 == d2) continue;
                    int at = pts.Id(pa + (pb - pa) * (d1 / (d1 - d2)));
                    cut(i, at);
                    cut(j, at);
                }
            }
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                if (cuts[i] == null) continue;
                int a = seg[i][0], b = seg[i][1];
                Vec2 pa = pts.At[a], dir = pts.At[b] - pa;
                cuts[i].Sort(delegate(int x, int y) { return (pts.At[x] - pa).Dot(dir).CompareTo((pts.At[y] - pa).Dot(dir)); });
                cuts[i].Add(b);
                int from = a;
                seg[i] = new[] { a, cuts[i][0] };
                for (int k = 0; k < cuts[i].Count; k++)
                {
                    if (k > 0) seg.Add(new[] { from, cuts[i][k] });
                    from = cuts[i][k];
                }
                any = true;
            }
            return any;
        }

        public static List<List<Vec2>> Region(IEnumerable<List<Vec2>> rings, int least)
        {
            Points pts = new Points();
            List<int[]> seg = new List<int[]>();
            foreach (List<Vec2> r in rings)
            {
                int[] id = new int[r.Count];
                for (int i = 0; i < id.Length; i++) id[i] = pts.Id(r[i]);
                for (int i = 0; i < id.Length; i++) if (id[i] != id[(i + 1) % id.Length]) seg.Add(new[] { id[i], id[(i + 1) % id.Length] });
            }
            for (int turn = 0; turn < 12 && Split(pts, seg); turn++) seg.RemoveAll(delegate(int[] s) { return s[0] == s[1]; });

            Dictionary<long, int> net = new Dictionary<long, int>(MinGent.Workspace.LongKeys.Mixed);
            foreach (int[] s in seg)
            {
                long key = s[0] < s[1] ? ((long)s[0] << 32) | (uint)s[1] : ((long)s[1] << 32) | (uint)s[0];
                int c;
                net.TryGetValue(key, out c);
                net[key] = c + (s[0] < s[1] ? 1 : -1);
            }
            List<int> from = new List<int>(), gain = new List<int>();
            foreach (KeyValuePair<long, int> e in net)
            {
                if (e.Value == 0) continue;
                from.Add((int)(e.Key >> 32)); from.Add((int)(e.Key & 0xffffffffL));
                gain.Add(e.Value); gain.Add(-e.Value);
            }
            int h = from.Count;
            List<int>[] fan = new List<int>[pts.At.Count];
            double[] angle = new double[h];
            int[] slot = new int[h];
            for (int i = 0; i < h; i++)
            {
                Vec2 d = pts.At[from[i ^ 1]] - pts.At[from[i]];
                angle[i] = Math.Atan2(d.Y, d.X);
                if (fan[from[i]] == null) fan[from[i]] = new List<int>();
                fan[from[i]].Add(i);
            }
            foreach (List<int> f in fan)
            {
                if (f == null) continue;
                f.Sort(delegate(int x, int y) { return angle[x].CompareTo(angle[y]); });
                for (int i = 0; i < f.Count; i++) slot[f[i]] = i;
            }
            int[] face = new int[h];
            for (int i = 0; i < h; i++) face[i] = -1;
            int faces = 0;
            for (int i = 0; i < h; i++)
            {
                if (face[i] >= 0) continue;
                for (int k = i; face[k] < 0; )
                {
                    face[k] = faces;
                    List<int> f = fan[from[k ^ 1]];
                    k = f[(slot[k ^ 1] + f.Count - 1) % f.Count];
                }
                faces++;
            }
            List<int>[] sides = new List<int>[faces];
            for (int i = 0; i < h; i++) { if (sides[face[i]] == null) sides[face[i]] = new List<int>(); sides[face[i]].Add(i); }
            int[] wind = new int[faces], group = new int[faces];
            for (int i = 0; i < faces; i++) group[i] = -1;
            int groups = 0;
            List<int> work = new List<int>();
            for (int f0 = 0; f0 < faces; f0++)
            {
                if (group[f0] >= 0) continue;
                work.Clear();
                work.Add(f0);
                group[f0] = groups;
                int left = -1;
                for (int w = 0; w < work.Count; w++)
                    foreach (int e in sides[work[w]])
                    {
                        Vec2 p = pts.At[from[e]];
                        if (left < 0 || p.X < pts.At[left].X || (p.X == pts.At[left].X && p.Y < pts.At[left].Y)) left = from[e];
                        int g = face[e ^ 1];
                        if (group[g] >= 0) continue;
                        group[g] = groups;
                        work.Add(g);
                    }
                groups++;
                int outer = face[fan[left][fan[left].Count - 1]];
                Vec2 at = pts.At[left];
                int around = 0;
                for (int e = 0; e < h; e += 2)
                {
                    if (group[face[e]] == groups - 1) continue;
                    Vec2 a = pts.At[from[e]], b = pts.At[from[e + 1]];
                    if ((a.Y <= at.Y) == (b.Y <= at.Y)) continue;
                    double side = (b - a).Cross(at - a);
                    if (a.Y <= at.Y && side > 0) around += gain[e];
                    else if (a.Y > at.Y && side < 0) around -= gain[e];
                }
                bool[] seen = new bool[work.Count];
                Dictionary<int, int> index = new Dictionary<int, int>();
                for (int k = 0; k < work.Count; k++) index[work[k]] = k;
                List<int> walk = new List<int> { outer };
                wind[outer] = around;
                seen[index[outer]] = true;
                for (int w = 0; w < walk.Count; w++)
                    foreach (int e in sides[walk[w]])
                    {
                        int g = face[e ^ 1];
                        if (seen[index[g]]) continue;
                        seen[index[g]] = true;
                        wind[g] = wind[walk[w]] - gain[e];
                        walk.Add(g);
                    }
            }

            bool[] edge = new bool[h];
            for (int i = 0; i < h; i++) edge[i] = wind[face[i]] >= least && wind[face[i ^ 1]] < least;
            List<List<Vec2>> result = new List<List<Vec2>>();
            for (int i = 0; i < h; i++)
            {
                if (!edge[i]) continue;
                List<Vec2> ring = new List<Vec2>();
                for (int k = i; edge[k]; )
                {
                    edge[k] = false;
                    ring.Add(pts.At[from[k]]);
                    List<int> f = fan[from[k ^ 1]];
                    int next = -1, back = slot[k ^ 1];
                    for (int s = 1; s <= f.Count && next < 0; s++)
                    {
                        int c = f[(back + f.Count - s) % f.Count];
                        if (edge[c] || c == i) next = c;
                    }
                    if (next < 0) return null;
                    k = next;
                }
                result.Add(ring);
            }
            return result;
        }
    }
}
