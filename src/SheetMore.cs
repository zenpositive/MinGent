using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed partial class SheetCalc
    {
        static double Finish(double v) { if (double.IsNaN(v) || double.IsInfinity(v)) throw new Stop(XlError.Num); return v; }

        static double Pmt(double r, double n, double pv, double fv, double type) { if (r == 0) return -(pv + fv) / n; double q = Math.Pow(1 + r, n); return -(pv * q + fv) * r / ((1 + r * type) * (q - 1)); }

        static double Fv(double r, double n, double pmt, double pv, double type) { if (r == 0) return -(pv + pmt * n); double q = Math.Pow(1 + r, n); return -(pv * q + pmt * (1 + r * type) * (q - 1) / r); }

        static double Ipmt(double r, double per, double n, double pv, double fv, double type)
        {
            double p = Pmt(r, n, pv, fv, type);
            if (type == 1 && per == 1) return 0;
            double i = Fv(r, per - 1, p, pv, type) * r;
            return type == 1 ? i / (1 + r) : i;
        }

        static double Root(Func<double, double> f, double guess)
        {
            double x = guess;
            for (int i = 0; i < 60; i++)
            {
                double y = f(x), h = Math.Max(1e-7, Math.Abs(x) * 1e-7), d = (f(x + h) - f(x - h)) / (2 * h);
                if (d == 0 || double.IsNaN(d) || double.IsInfinity(d)) break;
                double n = x - y / d;
                if (n <= -1) n = (x - 1) / 2;
                if (Math.Abs(n - x) < 1e-12) return n;
                x = n;
            }
            if (!double.IsNaN(x) && Math.Abs(f(x)) < 1e-6) return x;
            double last = -0.9999, was = f(last);
            for (double q = -0.99; q < 10; q += q < 1 ? 0.01 : 0.1)
            {
                double v = f(q);
                if (!double.IsNaN(was) && !double.IsNaN(v) && was * v <= 0)
                {
                    double lo = last, hi = q, a = was;
                    for (int i = 0; i < 200; i++) { double m = (lo + hi) / 2, w = f(m); if (a * w <= 0) hi = m; else { lo = m; a = w; } }
                    return (lo + hi) / 2;
                }
                last = q;
                was = v;
            }
            throw new Stop(XlError.Num);
        }

        HashSet<double> Free(SheetNode[] a, int i)
        {
            HashSet<double> h = new HashSet<double>();
            if (Has(a, i)) Each(Eval(a[i]), true, delegate(object v, bool part) { if (v == null) return; h.Add(Math.Floor(D(v))); });
            return h;
        }

        bool[] Weekend(SheetNode[] a, int i)
        {
            bool[] w = new bool[7];
            w[5] = w[6] = true;
            if (!Has(a, i)) return w;
            object v = One(a, i);
            string s = v as string;
            if (s != null && s.Length == 7) { for (int k = 0; k < 7; k++) w[k] = s[k] == '1'; return w; }
            int n = (int)D(v);
            w = new bool[7];
            if (n >= 11 && n <= 17) w[(n - 11 + 6) % 7] = true;
            else { int k = (n - 1 + 5) % 7; w[k] = w[(k + 1) % 7] = true; }
            return w;
        }

        static int Weekday(double serial) { return ((int)Math.Floor(serial) + 5) % 7; }

        static double Fraction(double a, double b, int basis)
        {
            if (a > b) { double t = a; a = b; b = t; }
            DateTime s = CellFormat.Day(Math.Floor(a)), e = CellFormat.Day(Math.Floor(b));
            if (basis == 1)
            {
                if (s == e) return 0;
                double years = e.Year - s.Year + 1, days = 0;
                if (e < s.AddYears(1) || e == s.AddYears(1)) { bool leap = false; for (int y = s.Year; y <= e.Year; y++) if (DateTime.IsLeapYear(y)) { DateTime f = new DateTime(y, 2, 29); if (f >= s && f <= e) leap = true; } return (e - s).TotalDays / (s.Year == e.Year && DateTime.IsLeapYear(s.Year) || leap ? 366 : 365); }
                for (int y = s.Year; y <= e.Year; y++) days += DateTime.IsLeapYear(y) ? 366 : 365;
                return (e - s).TotalDays / (days / years);
            }
            if (basis == 2) return (e - s).TotalDays / 360;
            if (basis == 3) return (e - s).TotalDays / 365;
            return Days360(s, e, basis == 4) / 360.0;
        }

        static double Days360(DateTime s, DateTime e, bool europe)
        {
            int d1 = s.Day, d2 = e.Day;
            if (europe) { d1 = Math.Min(30, d1); d2 = Math.Min(30, d2); }
            else
            {
                bool end1 = s.Month == 2 && d1 == DateTime.DaysInMonth(s.Year, 2), end2 = e.Month == 2 && d2 == DateTime.DaysInMonth(e.Year, 2);
                if (end1 && end2) d2 = 30;
                if (end1) d1 = 30;
                if (d2 == 31 && d1 >= 30) d2 = 30;
                if (d1 == 31) d1 = 30;
            }
            return (e.Year - s.Year) * 360 + (e.Month - s.Month) * 30 + d2 - d1;
        }

        static DateTime Months(DateTime t, int n) { return t.AddMonths(n); }

        object More(string f, SheetNode[] a)
        {
            switch (f)
            {
                case "TODAY": return Math.Floor(Serial(Now));
                case "NOW": return Serial(Now);
                case "DATE": return Lift(a, 3, delegate(object[] x) { double y = Math.Floor(D(x[0])), m = Math.Floor(D(x[1])), d = Math.Floor(D(x[2])); if (y < 1900) y += 1900; if (y < 0 || y > 9999) return XlError.Num; DateTime t = new DateTime((int)y, 1, 1).AddMonths((int)m - 1).AddDays(d - 1); double s = Serial(t); return s < 0 ? (object)XlError.Num : s; });
                case "TIME": return Lift(a, 3, delegate(object[] x) { double s = (D(x[0]) * 3600 + D(x[1]) * 60 + D(x[2])) / 86400; return s - Math.Floor(s); });
                case "DATEVALUE": return Lift(a, 1, delegate(object[] x) { double d; return When(Text(x[0]).Trim(), out d) ? Math.Floor(d) : (object)XlError.Value; });
                case "TIMEVALUE": return Lift(a, 1, delegate(object[] x) { double d; return When(Text(x[0]).Trim(), out d) ? d - Math.Floor(d) : (object)XlError.Value; });
                case "YEAR": return Lift(a, 1, delegate(object[] x) { double d = D(x[0]); return d < 0 ? (object)XlError.Num : d < 1 ? 1900.0 : (double)Date(d).Year; });
                case "MONTH": return Lift(a, 1, delegate(object[] x) { double d = D(x[0]); return d < 0 ? (object)XlError.Num : d < 1 ? 1.0 : Math.Floor(d) == 60 ? 2.0 : (double)Date(d).Month; });
                case "DAY": return Lift(a, 1, delegate(object[] x) { double d = D(x[0]); return d < 0 ? (object)XlError.Num : d < 1 ? 0.0 : Math.Floor(d) == 60 ? 29.0 : (double)Date(d).Day; });
                case "HOUR": return Lift(a, 1, delegate(object[] x) { return (double)Date(D(x[0]) + 1).Hour; });
                case "MINUTE": return Lift(a, 1, delegate(object[] x) { return (double)Date(D(x[0]) + 1).Minute; });
                case "SECOND": return Lift(a, 1, delegate(object[] x) { return (double)Date(D(x[0]) + 1).Second; });
                case "WEEKDAY": return Lift(a, 2, delegate(object[] x) { int w = Weekday(D(x[0])), k = x[1] == null ? 1 : (int)D(x[1]); if (k == 1) return (w + 1) % 7 + 1.0; if (k == 2) return w + 1.0; if (k == 3) return (double)w; if (k >= 11 && k <= 17) return (w - (k - 11) + 7) % 7 + 1.0; return XlError.Num; });
                case "WEEKNUM": return Lift(a, 2, delegate(object[] x) { DateTime t = Date(x[0]); int k = x[1] == null ? 1 : (int)D(x[1]); if (k == 21) return (double)IsoWeek(t); int first = k == 1 || k == 17 ? 0 : k == 2 || k == 11 ? 1 : k - 10, w = (int)new DateTime(t.Year, 1, 1).DayOfWeek; return Math.Floor((t.DayOfYear - 1 + (w - first + 7) % 7) / 7.0) + 1; });
                case "ISOWEEKNUM": return Lift(a, 1, delegate(object[] x) { return (double)IsoWeek(Date(x[0])); });
                case "DAYS": return Lift(a, 2, delegate(object[] x) { return Math.Floor(D(x[0])) - Math.Floor(D(x[1])); });
                case "DAYS360": return Days360(Date(One(a, 0)), Date(One(a, 1)), Yes(a, 2, false));
                case "EDATE": return Lift(a, 2, delegate(object[] x) { return Serial(Months(Date(Math.Floor(D(x[0]))), (int)D(x[1]))); });
                case "EOMONTH": return Lift(a, 2, delegate(object[] x) { DateTime t = Months(Date(Math.Floor(D(x[0]))), (int)D(x[1])); return Serial(new DateTime(t.Year, t.Month, DateTime.DaysInMonth(t.Year, t.Month))); });
                case "YEARFRAC": return Lift(a, 3, delegate(object[] x) { return Fraction(D(x[0]), D(x[1]), x[2] == null ? 0 : (int)D(x[2])); });
                case "DATEDIF":
                    return Lift(a, 3, delegate(object[] x)
                    {
                        DateTime s = Date(Math.Floor(D(x[0]))), e = Date(Math.Floor(D(x[1])));
                        if (s > e) return XlError.Num;
                        int m = (e.Year - s.Year) * 12 + e.Month - s.Month - (e.Day < s.Day ? 1 : 0);
                        switch (Text(x[2]).ToUpperInvariant())
                        {
                            case "D": return (e - s).TotalDays;
                            case "M": return (double)m;
                            case "Y": return Math.Floor(m / 12.0);
                            case "YM": return (double)(m % 12);
                            case "MD": { DateTime t = e.Day >= s.Day ? new DateTime(e.Year, e.Month, s.Day) : new DateTime(e.Year, e.Month, 1).AddMonths(-1).AddDays(s.Day - 1); return (e - t).TotalDays; }
                            case "YD": { DateTime t = s.AddYears(e.Year - s.Year); if (t > e) t = s.AddYears(e.Year - s.Year - 1); return (e - t).TotalDays; }
                        }
                        return XlError.Num;
                    });
                case "WORKDAY": case "WORKDAY.INTL":
                    {
                        bool own = f.EndsWith("INTL", StringComparison.Ordinal);
                        double d = Math.Floor(Num(a, 0, 0)), n = Math.Truncate(Num(a, 1, 0));
                        bool[] w = Weekend(a, own ? 2 : 99);
                        HashSet<double> off = Free(a, own ? 3 : 2);
                        if (Array.TrueForAll(w, delegate(bool b) { return b; }) || Math.Abs(n) > 100000) return XlError.Num;
                        for (int step = n < 0 ? -1 : 1; n != 0; ) { d += step; if (!w[Weekday(d)] && !off.Contains(d)) n -= step; }
                        return d;
                    }
                case "NETWORKDAYS": case "NETWORKDAYS.INTL":
                    {
                        bool own = f.EndsWith("INTL", StringComparison.Ordinal);
                        double p = Math.Floor(Num(a, 0, 0)), q = Math.Floor(Num(a, 1, 0)), sign = p > q ? -1 : 1, n = 0;
                        bool[] w = Weekend(a, own ? 2 : 99);
                        HashSet<double> off = Free(a, own ? 3 : 2);
                        for (double d = Math.Min(p, q); d <= Math.Max(p, q) && n < 1000000; d++) if (!w[Weekday(d)] && !off.Contains(d)) n++;
                        return n * sign;
                    }

                case "PMT": return Finish(Pmt(Num(a, 0, 0), Num(a, 1, 0), Num(a, 2, 0), Num(a, 3, 0), Num(a, 4, 0)));
                case "FV": return Finish(Fv(Num(a, 0, 0), Num(a, 1, 0), Num(a, 2, 0), Num(a, 3, 0), Num(a, 4, 0)));
                case "PV": { double r = Num(a, 0, 0), n = Num(a, 1, 0), p = Num(a, 2, 0), v = Num(a, 3, 0), t = Num(a, 4, 0); if (r == 0) return -(v + p * n); double q = Math.Pow(1 + r, n); return Finish(-(v + p * (1 + r * t) * (q - 1) / r) / q); }
                case "NPER": { double r = Num(a, 0, 0), p = Num(a, 1, 0), v = Num(a, 2, 0), z = Num(a, 3, 0), t = Num(a, 4, 0); if (r == 0) return Finish(-(v + z) / p); double k = p * (1 + r * t) / r; return Finish(Math.Log((k - z) / (v + k)) / Math.Log(1 + r)); }
                case "RATE": { double n = Num(a, 0, 0), p = Num(a, 1, 0), v = Num(a, 2, 0), z = Num(a, 3, 0), t = Num(a, 4, 0); return Root(delegate(double r) { return Math.Abs(r) < 1e-11 ? v + p * n + z : v * Math.Pow(1 + r, n) + p * (1 + r * t) * (Math.Pow(1 + r, n) - 1) / r + z; }, Num(a, 5, 0.1)); }
                case "IPMT": return Finish(Ipmt(Num(a, 0, 0), Num(a, 1, 1), Num(a, 2, 1), Num(a, 3, 0), Num(a, 4, 0), Num(a, 5, 0)));
                case "PPMT": return Finish(Pmt(Num(a, 0, 0), Num(a, 2, 1), Num(a, 3, 0), Num(a, 4, 0), Num(a, 5, 0)) - Ipmt(Num(a, 0, 0), Num(a, 1, 1), Num(a, 2, 1), Num(a, 3, 0), Num(a, 4, 0), Num(a, 5, 0)));
                case "CUMIPMT": case "CUMPRINC": { double r = Num(a, 0, 0), n = Num(a, 1, 1), v = Num(a, 2, 0), t = Num(a, 5, 0), s = 0; for (double p = Num(a, 3, 1); p <= Num(a, 4, 1); p++) { double i = Ipmt(r, p, n, v, 0, t); s += f == "CUMIPMT" ? i : Pmt(r, n, v, 0, t) - i; } return Finish(s); }
                case "NPV": { double r = Num(a, 0, 0), s = 0; int i = 1; foreach (double d in Nums(a, 1)) s += d / Math.Pow(1 + r, i++); return Finish(s); }
                case "IRR": { List<double> l = new List<double>(); Add(l, a[0]); if (!l.Exists(delegate(double d) { return d > 0; }) || !l.Exists(delegate(double d) { return d < 0; })) return XlError.Num; return Root(delegate(double r) { double s = 0; for (int i = 0; i < l.Count; i++) s += l[i] / Math.Pow(1 + r, i); return s; }, Num(a, 1, 0.1)); }
                case "XNPV": case "XIRR":
                    {
                        bool irr = f == "XIRR";
                        List<double> v = new List<double>(), d = new List<double>();
                        Add(v, a[irr ? 0 : 1]);
                        Add(d, a[irr ? 1 : 2]);
                        if (v.Count != d.Count || v.Count == 0) return XlError.Num;
                        Func<double, double> at = delegate(double r) { double s = 0; for (int i = 0; i < v.Count; i++) s += v[i] / Math.Pow(1 + r, (d[i] - d[0]) / 365); return s; };
                        return irr ? Root(at, Num(a, 2, 0.1)) : Finish(at(Num(a, 0, 0)));
                    }
                case "MIRR": { List<double> l = new List<double>(); Add(l, a[0]); double fr = Num(a, 1, 0), rr = Num(a, 2, 0), p = 0, n = 0; for (int i = 0; i < l.Count; i++) if (l[i] > 0) p += l[i] / Math.Pow(1 + rr, i + 1); else n += l[i] / Math.Pow(1 + fr, i + 1); return n == 0 || p == 0 ? (object)XlError.Div : Finish(Math.Pow(-p * Math.Pow(1 + rr, l.Count) / (n * (1 + fr)), 1.0 / (l.Count - 1)) - 1); }
                case "SLN": return Finish((Num(a, 0, 0) - Num(a, 1, 0)) / Num(a, 2, 1));
                case "SYD": { double n = Num(a, 2, 1); return Finish((Num(a, 0, 0) - Num(a, 1, 0)) * (n - Num(a, 3, 1) + 1) * 2 / (n * (n + 1))); }
                case "DDB": { double c = Num(a, 0, 0), s = Num(a, 1, 0), n = Num(a, 2, 1), p = Num(a, 3, 1), k = Num(a, 4, 2), left = c, d = 0; for (int i = 1; i <= p; i++) { d = Math.Min(left * k / n, Math.Max(0, left - s)); left -= d; } return Finish(d); }
                case "DB": { double c = Num(a, 0, 0), s = Num(a, 1, 0), n = Num(a, 2, 1), p = Num(a, 3, 1), m = Num(a, 4, 12), r = Math.Round(1 - Math.Pow(s / c, 1 / n), 3), all = c * r * m / 12, d = all; if (p == 1) return d; for (int i = 2; i <= p; i++) { d = i == n + 1 ? (c - all) * r * (12 - m) / 12 : (c - all) * r; all += d; } return Finish(d); }
                case "EFFECT": { double n = Math.Floor(Num(a, 1, 1)); return Math.Pow(1 + Num(a, 0, 0) / n, n) - 1; }
                case "NOMINAL": { double n = Math.Floor(Num(a, 1, 1)); return n * (Math.Pow(1 + Num(a, 0, 0), 1 / n) - 1); }
                case "RRI": return Finish(Math.Pow(Num(a, 2, 0) / Num(a, 1, 1), 1 / Num(a, 0, 1)) - 1);

                case "SEQUENCE": { int r = (int)Num(a, 0, 1), c = (int)Num(a, 1, 1); if (r < 1 || c < 1 || r * (long)c > 1000000) return XlError.Calc; double v = Num(a, 2, 1), by = Num(a, 3, 1); object[,] g = new object[r, c]; for (int i = 0; i < r; i++) for (int j = 0; j < c; j++) { g[i, j] = v; v += by; } return g; }
                case "FILTER":
                    {
                        object[,] g = Box(Eval(a[0])), m = Box(Eval(a[1]));
                        int h = g.GetLength(0), w = g.GetLength(1);
                        bool rows = m.GetLength(0) == h && m.GetLength(1) == 1;
                        if (!rows && (m.GetLength(1) != w || m.GetLength(0) != 1)) return XlError.Value;
                        List<int> keep = new List<int>();
                        for (int i = 0; i < (rows ? h : w); i++) { object v = rows ? m[i, 0] : m[0, i]; if (v is XlError) return v; if (Yes(v)) keep.Add(i); }
                        if (keep.Count == 0) return Has(a, 2) ? Eval(a[2]) : XlError.Calc;
                        return rows ? Picked(g, keep, null) : Picked(g, null, keep);
                    }
                case "SORT": case "SORTBY":
                    {
                        object[,] g = Box(Eval(a[0]));
                        List<object[,]> by = new List<object[,]>();
                        List<int> way = new List<int>();
                        bool across = f == "SORT" && Yes(a, 3, false);
                        int n = across ? g.GetLength(1) : g.GetLength(0);
                        if (f == "SORT")
                        {
                            List<object> at = Has(a, 1) ? Run(Eval(a[1])) : new List<object> { 1.0 }, dir = Has(a, 2) ? Run(Eval(a[2])) : new List<object> { 1.0 };
                            for (int q = 0; q < at.Count; q++) { int k = (int)D(at[q]) - 1; if (k < 0 || k >= (across ? g.GetLength(0) : g.GetLength(1))) return XlError.Value; by.Add(across ? Picked(g, new List<int> { k }, null) : Picked(g, null, new List<int> { k })); way.Add(D(dir[Math.Min(q, dir.Count - 1)]) < 0 ? -1 : 1); }
                        }
                        else for (int i = 1; i < a.Length; i += 2) { by.Add(Box(Eval(a[i]))); way.Add(Num(a, i + 1, 1) < 0 ? -1 : 1); if (i == 1 && by[0].GetLength(0) == 1 && by[0].GetLength(1) == g.GetLength(1) && g.GetLength(1) > 1) { across = true; n = g.GetLength(1); } if (by[by.Count - 1].Length != n) return XlError.Value; }
                        List<List<object>> keys = by.ConvertAll<List<object>>(Line);
                        List<int> order = new List<int>();
                        for (int i = 0; i < n; i++) order.Add(i);
                        order.Sort(delegate(int p, int q) { for (int k = 0; k < keys.Count; k++) { object x = keys[k][p], y = keys[k][q]; if (x == null || y == null) { if (x == null && y == null) continue; return x == null ? 1 : -1; } int c = x is XlError ? y is XlError ? 0 : 1 : y is XlError ? -1 : Order(x, y) * way[k]; if (c != 0) return c; } return p.CompareTo(q); });
                        return across ? Picked(g, null, order) : Picked(g, order, null);
                    }
                case "UNIQUE":
                    {
                        object[,] g = Box(Eval(a[0]));
                        bool cols = Yes(a, 1, false), once = Yes(a, 2, false);
                        int n = cols ? g.GetLength(1) : g.GetLength(0), m = cols ? g.GetLength(0) : g.GetLength(1);
                        Dictionary<string, int> count = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                        List<string> keys = new List<string>();
                        for (int i = 0; i < n; i++) { string k = ""; for (int j = 0; j < m; j++) { object v = cols ? g[j, i] : g[i, j]; k += (v == null ? "n" : v.GetType().Name) + ":" + Text(v) + "\u0001"; } int c; count.TryGetValue(k, out c); count[k] = c + 1; keys.Add(k); }
                        List<int> keep = new List<int>();
                        HashSet<string> had = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < n; i++) if (once ? count[keys[i]] == 1 : had.Add(keys[i])) keep.Add(i);
                        if (keep.Count == 0) return XlError.Calc;
                        return cols ? Picked(g, null, keep) : Picked(g, keep, null);
                    }
                case "TAKE": case "DROP":
                    {
                        object[,] g = Box(Eval(a[0]));
                        List<int>[] keep = new List<int>[2];
                        for (int d = 0; d < 2; d++)
                        {
                            int n = g.GetLength(d);
                            List<int> l = keep[d] = new List<int>();
                            if (!Has(a, d + 1)) { for (int i = 0; i < n; i++) l.Add(i); continue; }
                            int k = (int)Num(a, d + 1, 0), c = Math.Min(n, Math.Abs(k));
                            int from = f == "TAKE" ? k >= 0 ? 0 : n - c : k >= 0 ? c : 0, to = f == "TAKE" ? k >= 0 ? c : n : k >= 0 ? n : n - c;
                            for (int i = from; i < to; i++) l.Add(i);
                            if (l.Count == 0) return XlError.Calc;
                        }
                        return Picked(g, keep[0], keep[1]);
                    }
                case "CHOOSEROWS": case "CHOOSECOLS": { object[,] g = Box(Eval(a[0])); int n = g.GetLength(f == "CHOOSEROWS" ? 0 : 1); List<int> l = new List<int>(); foreach (double d in Nums(a, 1)) { int k = d < 0 ? n + (int)d : (int)d - 1; if (k < 0 || k >= n) return XlError.Value; l.Add(k); } return f == "CHOOSEROWS" ? Picked(g, l, null) : Picked(g, null, l); }
                case "VSTACK": case "HSTACK":
                    {
                        List<object[,]> l = new List<object[,]>();
                        int h = 0, w = 0;
                        foreach (SheetNode n in a) { object[,] g = Box(Eval(n)); l.Add(g); if (f == "VSTACK") { h += g.GetLength(0); w = Math.Max(w, g.GetLength(1)); } else { w += g.GetLength(1); h = Math.Max(h, g.GetLength(0)); } }
                        object[,] r = new object[h, w];
                        for (int i = 0; i < h; i++) for (int j = 0; j < w; j++) r[i, j] = XlError.NA;
                        int at = 0;
                        foreach (object[,] g in l) { for (int i = 0; i < g.GetLength(0); i++) for (int j = 0; j < g.GetLength(1); j++) r[f == "VSTACK" ? at + i : i, f == "VSTACK" ? j : at + j] = g[i, j]; at += f == "VSTACK" ? g.GetLength(0) : g.GetLength(1); }
                        return r;
                    }
                case "TOCOL": case "TOROW": { object[,] g = Box(Eval(a[0])); int skip = (int)Num(a, 1, 0); bool down = Yes(a, 2, false); List<object> l = new List<object>(); if (down) { for (int j = 0; j < g.GetLength(1); j++) for (int i = 0; i < g.GetLength(0); i++) l.Add(g[i, j]); } else l = Line(g); l.RemoveAll(delegate(object v) { return v == null && (skip == 1 || skip == 3) || v is XlError && skip >= 2; }); object[,] r = f == "TOCOL" ? new object[l.Count, 1] : new object[1, l.Count]; for (int i = 0; i < l.Count; i++) if (f == "TOCOL") r[i, 0] = l[i]; else r[0, i] = l[i]; return r; }
                case "WRAPROWS": case "WRAPCOLS": { List<object> l = Run(Eval(a[0])); int n = (int)Num(a, 1, 1), m = (l.Count + n - 1) / n; object pad = Has(a, 2) ? One(a, 2) : XlError.NA; object[,] r = f == "WRAPROWS" ? new object[m, n] : new object[n, m]; for (int i = 0; i < n * m; i++) { object v = i < l.Count ? l[i] : pad; if (f == "WRAPROWS") r[i / n, i % n] = v; else r[i % n, i / n] = v; } return r; }
                case "SUMX2MY2": case "SUMX2PY2": case "SUMXMY2": { double[] x, y; Pairs(a[0], a[1], out x, out y); double s = 0; for (int i = 0; i < x.Length; i++) s += f == "SUMX2MY2" ? x[i] * x[i] - y[i] * y[i] : f == "SUMX2PY2" ? x[i] * x[i] + y[i] * y[i] : (x[i] - y[i]) * (x[i] - y[i]); return s; }
                case "MDETERM": case "MINVERSE":
                    {
                        object[,] g = Box(Eval(a[0]));
                        int n = g.GetLength(0);
                        if (n != g.GetLength(1)) return XlError.Value;
                        double[,] m = new double[n, n];
                        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) m[i, j] = D(g[i, j]);
                        double det = 1;
                        double[,] q = (double[,])m.Clone();
                        for (int c = 0; c < n; c++) { int p = c; for (int i = c + 1; i < n; i++) if (Math.Abs(q[i, c]) > Math.Abs(q[p, c])) p = i; if (Math.Abs(q[p, c]) < 1e-300) { det = 0; break; } if (p != c) { for (int j = 0; j < n; j++) { double t = q[c, j]; q[c, j] = q[p, j]; q[p, j] = t; } det = -det; } det *= q[c, c]; for (int i = c + 1; i < n; i++) { double k = q[i, c] / q[c, c]; for (int j = c; j < n; j++) q[i, j] -= k * q[c, j]; } }
                        if (f == "MDETERM") return det;
                        if (det == 0) return XlError.Num;
                        object[,] r = new object[n, n];
                        for (int j = 0; j < n; j++) { double[] e = new double[n]; e[j] = 1; double[] v = Workspace.Stats.Solve(m, e); for (int i = 0; i < n; i++) r[i, j] = v[i]; }
                        return r;
                    }
                case "MUNIT": { int n = (int)Num(a, 0, 1); object[,] r = new object[n, n]; for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) r[i, j] = i == j ? 1.0 : 0.0; return r; }
                case "BITAND": case "BITOR": case "BITXOR": { long x = (long)Num(a, 0, 0), y = (long)Num(a, 1, 0); return (double)(f == "BITAND" ? x & y : f == "BITOR" ? x | y : x ^ y); }
                case "HEX2DEC": case "BIN2DEC": case "OCT2DEC": { string s = Str(a, 0, "0"); try { return (double)Convert.ToInt64(s, f[0] == 'H' ? 16 : f[0] == 'B' ? 2 : 8); } catch (Exception) { return XlError.Num; } }
                case "DEC2HEX": case "DEC2BIN": case "DEC2OCT": { string s = Convert.ToString((long)Num(a, 0, 0), f.EndsWith("HEX", StringComparison.Ordinal) ? 16 : f.EndsWith("BIN", StringComparison.Ordinal) ? 2 : 8).ToUpperInvariant(); return s.PadLeft((int)Num(a, 1, 0), '0'); }
                case "ROMAN": { int n = (int)Num(a, 0, 0); if (n < 0 || n > 3999) return XlError.Value; string s = ""; int[] v = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 }; string[] t = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" }; for (int i = 0; i < v.Length; i++) while (n >= v[i]) { s += t[i]; n -= v[i]; } return s; }
                case "ARABIC": { string s = Str(a, 0, "").ToUpperInvariant(); int r = 0, was = 0; for (int i = s.Length - 1; i >= 0; i--) { int k = "IVXLCDM".IndexOf(s[i]); if (k < 0) return XlError.Value; int v = new[] { 1, 5, 10, 50, 100, 500, 1000 }[k]; r += v < was ? -v : v; was = Math.Max(was, v); } return (double)r; }
                case "CONVERT": { double v; if (Turn(Num(a, 0, 0), Str(a, 1, ""), Str(a, 2, ""), out v)) return v; return XlError.NA; }
                case "GAMMALN": return Workspace.Chance.LogGamma(Num(a, 0, 1));
                case "GAMMA": return Math.Exp(Workspace.Chance.LogGamma(Num(a, 0, 1)));
                case "BINOM.DIST": case "BINOMDIST": { double k = Math.Floor(Num(a, 0, 0)), n = Math.Floor(Num(a, 1, 0)), p = Num(a, 2, 0), s = 0; bool all = Yes(a, 3, false); for (double i = all ? 0 : k; i <= k; i++) s += Math.Exp(Workspace.Chance.LogGamma(n + 1) - Workspace.Chance.LogGamma(i + 1) - Workspace.Chance.LogGamma(n - i + 1) + (p > 0 ? i * Math.Log(p) : i == 0 ? 0 : -1e300) + (p < 1 ? (n - i) * Math.Log(1 - p) : i == n ? 0 : -1e300)); return s; }
                case "POISSON.DIST": case "POISSON": { double k = Math.Floor(Num(a, 0, 0)), m = Num(a, 1, 0), s = 0; bool all = Yes(a, 2, false); for (double i = all ? 0 : k; i <= k; i++) s += Math.Exp(-m + i * Math.Log(m) - Workspace.Chance.LogGamma(i + 1)); return s; }
                case "EXPON.DIST": case "EXPONDIST": { double x = Num(a, 0, 0), r = Num(a, 1, 1); return Yes(a, 2, true) ? 1 - Math.Exp(-r * x) : r * Math.Exp(-r * x); }
                case "PHONETIC": return Str(a, 0, "");
                case "SINGLE": return One(a, 0);
                case "ANCHORARRAY": { SheetNode n = new SheetNode { Kind = SheetNode.Spill, Args = new[] { a[0] } }; return Eval(n); }
            }
            object mine = null;
            for (int i = lets.Count - 1; i >= 0 && mine == null; i--) lets[i].TryGetValue(f, out mine);
            if (mine is Lambda) return Call(mine, Array.ConvertAll<SheetNode, object>(a, Eval));
            string text;
            if (Names.TryGetValue(f, out text)) { object l = Eval(SheetParser.Parse(text, 0, 1)); if (l is Lambda) return Call(l, Array.ConvertAll<SheetNode, object>(a, Eval)); }
            Unknown.Add(f);
            throw new FormulaException("the function " + f + " isn't known here");
        }

        static int IsoWeek(DateTime t) { DateTime th = t.Date.AddDays(3 - ((int)t.DayOfWeek + 6) % 7); return (th.DayOfYear - 1) / 7 + 1; }

        static object[,] Picked(object[,] g, List<int> rows, List<int> cols)
        {
            int h = rows == null ? g.GetLength(0) : rows.Count, w = cols == null ? g.GetLength(1) : cols.Count;
            object[,] r = new object[h, w];
            for (int i = 0; i < h; i++) for (int j = 0; j < w; j++) r[i, j] = g[rows == null ? i : rows[i], cols == null ? j : cols[j]];
            return r;
        }

        static readonly Dictionary<string, double> Mass = new Dictionary<string, double> { { "g", 1 }, { "kg", 1000 }, { "mg", 0.001 }, { "lbm", 453.59237 }, { "ozm", 28.349523125 }, { "ton", 907184.74 }, { "stone", 6350.29318 }, { "t", 1000000 } };
        static readonly Dictionary<string, double> Way = new Dictionary<string, double> { { "m", 1 }, { "km", 1000 }, { "cm", 0.01 }, { "mm", 0.001 }, { "um", 1e-6 }, { "mi", 1609.344 }, { "Nmi", 1852 }, { "in", 0.0254 }, { "ft", 0.3048 }, { "yd", 0.9144 }, { "ang", 1e-10 }, { "ly", 9460730472580800 } };
        static readonly Dictionary<string, double> Span = new Dictionary<string, double> { { "yr", 31557600 }, { "day", 86400 }, { "d", 86400 }, { "hr", 3600 }, { "mn", 60 }, { "min", 60 }, { "sec", 1 }, { "s", 1 } };
        static readonly Dictionary<string, double> Room = new Dictionary<string, double> { { "l", 1 }, { "L", 1 }, { "lt", 1 }, { "ml", 0.001 }, { "m3", 1000 }, { "cm3", 0.001 }, { "gal", 3.785411784 }, { "qt", 0.946352946 }, { "pt", 0.473176473 }, { "cup", 0.2365882365 }, { "oz", 0.0295735295625 }, { "tbs", 0.01478676478125 }, { "tsp", 0.00492892159375 }, { "uk_gal", 4.54609 }, { "uk_pt", 0.56826125 } };
        static readonly Dictionary<string, double> Work1 = new Dictionary<string, double> { { "J", 1 }, { "kJ", 1000 }, { "Wh", 3600 }, { "kWh", 3600000 }, { "cal", 4.1868 }, { "kcal", 4186.8 }, { "BTU", 1055.05585262 }, { "eV", 1.602176634e-19 } };
        static readonly Dictionary<string, double> Push = new Dictionary<string, double> { { "Pa", 1 }, { "kPa", 1000 }, { "bar", 100000 }, { "atm", 101325 }, { "mmHg", 133.322 }, { "psi", 6894.757293168 } };
        static readonly Dictionary<string, double> Flatness = new Dictionary<string, double> { { "m2", 1 }, { "km2", 1e6 }, { "cm2", 1e-4 }, { "ha", 10000 }, { "ft2", 0.09290304 }, { "in2", 0.00064516 }, { "uk_acre", 4046.8564224 }, { "mi2", 2589988.110336 }, { "yd2", 0.83612736 } };
        static readonly Dictionary<string, double> Fast = new Dictionary<string, double> { { "m/s", 1 }, { "m/h", 1 / 3600.0 }, { "km/h", 1 / 3.6 }, { "mph", 0.44704 }, { "kn", 0.514444444444444 } };

        static bool Turn(double v, string a, string b, out double r)
        {
            r = 0;
            foreach (Dictionary<string, double> d in new[] { Mass, Way, Span, Room, Work1, Push, Flatness, Fast }) if (d.ContainsKey(a) && d.ContainsKey(b)) { r = v * d[a] / d[b]; return true; }
            string t = "CFK";
            string x = a == "cel" ? "C" : a == "fah" ? "F" : a == "kel" ? "K" : a, y = b == "cel" ? "C" : b == "fah" ? "F" : b == "kel" ? "K" : b;
            if (x.Length != 1 || y.Length != 1 || t.IndexOf(x[0]) < 0 || t.IndexOf(y[0]) < 0) return false;
            double c = x == "C" ? v : x == "F" ? (v - 32) / 1.8 : v - 273.15;
            r = y == "C" ? c : y == "F" ? c * 1.8 + 32 : c + 273.15;
            return true;
        }
    }
}
