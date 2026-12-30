using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace MinGent.Workspace
{
    struct Mark : IEquatable<Mark>
    {
        ulong a, b;

        public static Mark Of(int kind) { Mark m = new Mark { a = 14695981039346656037UL, b = 7809847782465536322UL }; m.Add(kind); return m; }

        public void Add(ulong x)
        {
            a = (a ^ x) * 1099511628211UL;
            a ^= a >> 29;
            b = (b + x) * 11400714819323198485UL;
            b = (b << 31 | b >> 33) ^ x;
        }

        public void Add(int x) { Add((ulong)(uint)x); }
        public void Add(double x) { Add(x == 0 ? 0UL : (ulong)BitConverter.DoubleToInt64Bits(x)); }
        public void Add(Vec3 v) { Add(v.X); Add(v.Y); Add(v.Z); }
        public void Add(bool x) { Add(x ? 3 : 5); }
        public void Add(Mark m) { Add(m.a); Add(m.b); }

        public void Add(string s)
        {
            if (s == null) { Add(-1); return; }
            Add(s.Length);
            foreach (char c in s) Add((int)c);
        }

        public bool Equals(Mark o) { return a == o.a && b == o.b; }
        public override bool Equals(object o) { return o is Mark && Equals((Mark)o); }
        public override int GetHashCode() { return (int)(a ^ b >> 32); }
    }

    static class ShapeShelf
    {
        sealed class Slot { public object Value; public int Size; public double Worth, Rank; }

        const int Most = 2000000;
        static readonly Dictionary<Mark, Slot> all = new Dictionary<Mark, Slot>();
        static int held;
        static double floor;
        static DateTime used;
        static Timer idle;
        public static bool Off;

        public static T Take<T>(Mark key, Func<T> make, Func<T, int> size) where T : class
        {
            if (Off) return make();
            lock (all)
            {
                used = DateTime.UtcNow;
                Slot s;
                if (all.TryGetValue(key, out s) && s.Value is T)
                {
                    s.Rank = floor + s.Worth;
                    return (T)s.Value;
                }
            }
            Stopwatch w = Stopwatch.StartNew();
            T made = make();
            double took = w.Elapsed.TotalMilliseconds;
            if (made == null || took < 4) return made;
            int big = Math.Max(200, size(made));
            if (big > Most / 3) return made;
            lock (all)
            {
                if (all.ContainsKey(key)) return made;
                double worth = took / big;
                all[key] = new Slot { Value = made, Size = big, Worth = worth, Rank = floor + worth };
                held += big;
                while (held > Most) Drop();
                if (idle == null) idle = new Timer(delegate { Tidy(); }, null, 60000, 60000);
            }
            return made;
        }

        static void Drop()
        {
            Mark least = default(Mark);
            Slot s = null;
            foreach (KeyValuePair<Mark, Slot> kv in all) if (s == null || kv.Value.Rank < s.Rank) { s = kv.Value; least = kv.Key; }
            if (s == null) { held = 0; return; }
            floor = s.Rank;
            held -= s.Size;
            all.Remove(least);
        }

        static void Tidy()
        {
            lock (all)
            {
                if ((DateTime.UtcNow - used).TotalMinutes < 6) return;
                all.Clear();
                held = 0;
                floor = 0;
                if (idle != null) idle.Dispose();
                idle = null;
            }
        }
    }
}
