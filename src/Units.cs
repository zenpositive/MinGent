using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MinGent.Workspace
{
    public static class Units
    {
        sealed class U
        {
            public double Factor, Offset;
            public int[] Dim;
            public U(double f, int[] d, double off = 0) { Factor = f; Dim = d; Offset = off; }
        }

        static readonly string[] DimNames = { "m", "kg", "s", "A", "K", "mol", "cd", "bit", "rad" };
        static readonly Dictionary<string, U> table = new Dictionary<string, U>(StringComparer.Ordinal);
        static readonly Dictionary<string, U> lower = new Dictionary<string, U>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> prefixable = new HashSet<string>(StringComparer.Ordinal);
        static readonly Dictionary<string, U> prefixOnly = new Dictionary<string, U>(StringComparer.Ordinal);

        static int[] D(int m = 0, int kg = 0, int s = 0, int a = 0, int k = 0, int mol = 0, int cd = 0, int bit = 0, int rad = 0) { return new[] { m, kg, s, a, k, mol, cd, bit, rad }; }

        static void Add(string names, double f, int[] d, bool prefix = false, double offset = 0)
        {
            foreach (string n in names.Split(','))
            {
                string k = n.Trim();
                if (k.Length == 0) continue;
                U u = new U(f, d, offset);
                table[k] = u;
                if (!lower.ContainsKey(k)) lower[k] = u;
                if (prefix) prefixable.Add(k);
            }
        }

        static readonly Dictionary<string, double> Prefixes = new Dictionary<string, double> {
            { "Y", 1e24 }, { "Z", 1e21 }, { "E", 1e18 }, { "P", 1e15 }, { "T", 1e12 }, { "G", 1e9 }, { "M", 1e6 }, { "k", 1e3 }, { "h", 1e2 }, { "da", 1e1 },
            { "d", 1e-1 }, { "c", 1e-2 }, { "m", 1e-3 }, { "u", 1e-6 }, { "µ", 1e-6 }, { "μ", 1e-6 }, { "n", 1e-9 }, { "p", 1e-12 }, { "f", 1e-15 }, { "a", 1e-18 } };

        static Units()
        {
            const double inch = 0.0254, lb = 0.45359237, g0 = 9.80665;
            Add("m,meter,meters,metre,metres", 1, D(m: 1), true);
            Add("in,inch,inches,\"", inch, D(m: 1));
            Add("ft,foot,feet,'", 12 * inch, D(m: 1));
            Add("yd,yard,yards", 36 * inch, D(m: 1));
            Add("mi,mile,miles", 1609.344, D(m: 1));
            Add("nmi,nautical mile,nautical miles", 1852, D(m: 1));
            Add("au", 149597870700, D(m: 1));
            Add("ly,lightyear,light year,light years", 9.4607304725808e15, D(m: 1));
            Add("mil,thou", inch / 1000, D(m: 1));
            Add("g,gram,grams,gramme", 1e-3, D(kg: 1), true);
            Add("t,tonne,tonnes,metric ton", 1000, D(kg: 1));
            Add("lb,lbs,pound,pounds", lb, D(kg: 1));
            Add("oz,ounce,ounces", lb / 16, D(kg: 1));
            Add("st,stone", 14 * lb, D(kg: 1));
            Add("ton,short ton", 2000 * lb, D(kg: 1));
            Add("long ton", 2240 * lb, D(kg: 1));
            Add("ct,carat", 2e-4, D(kg: 1));
            Add("s,sec,second,seconds", 1, D(s: 1), true);
            Add("min,minute,minutes", 60, D(s: 1));
            Add("h,hr,hour,hours", 3600, D(s: 1));
            Add("d,day,days", 86400, D(s: 1));
            Add("wk,week,weeks", 604800, D(s: 1));
            Add("yr,year,years", 31557600, D(s: 1));
            Add("month,months", 2629800, D(s: 1));
            Add("A,amp,ampere,amperes", 1, D(a: 1), true);
            Add("K,kelvin", 1, D(k: 1), true);
            Add("°C,C,degC,celsius", 1, D(k: 1), false, 273.15);
            Add("°F,F,degF,fahrenheit", 5.0 / 9, D(k: 1), false, 459.67);
            Add("°R,degR,rankine", 5.0 / 9, D(k: 1));
            Add("mol,mole,moles", 1, D(mol: 1), true);
            Add("cd,candela", 1, D(cd: 1), true);
            Add("bit,bits,b", 1, D(bit: 1), true);
            Add("B,byte,bytes", 8, D(bit: 1), true);
            Add("KiB", 8 * 1024.0, D(bit: 1));
            Add("MiB", 8 * 1048576.0, D(bit: 1));
            Add("GiB", 8 * 1073741824.0, D(bit: 1));
            Add("TiB", 8 * 1099511627776.0, D(bit: 1));
            Add("rad,radian,radians", 1, D(rad: 1), true);
            Add("deg,°,degree,degrees", Math.PI / 180, D(rad: 1));
            Add("arcmin", Math.PI / 10800, D(rad: 1));
            Add("arcsec", Math.PI / 648000, D(rad: 1));
            Add("rev,turn,turns,revolution,revolutions", 2 * Math.PI, D(rad: 1));
            Add("rpm", 2 * Math.PI / 60, D(s: -1, rad: 1));
            Add("Hz,hertz", 1, D(s: -1), true);
            Add("N,newton,newtons", 1, D(m: 1, kg: 1, s: -2), true);
            Add("lbf,pound force", lb * g0, D(m: 1, kg: 1, s: -2));
            Add("kgf,kilogram force", g0, D(m: 1, kg: 1, s: -2));
            Add("dyn,dyne", 1e-5, D(m: 1, kg: 1, s: -2));
            Add("J,joule,joules", 1, D(m: 2, kg: 1, s: -2), true);
            Add("Wh", 3600, D(m: 2, kg: 1, s: -2), true);
            Add("cal,calorie,calories", 4.184, D(m: 2, kg: 1, s: -2), true);
            Add("Cal", 4184, D(m: 2, kg: 1, s: -2));
            Add("eV", 1.602176634e-19, D(m: 2, kg: 1, s: -2), true);
            Add("BTU,Btu,btu", 1055.05585262, D(m: 2, kg: 1, s: -2));
            Add("erg", 1e-7, D(m: 2, kg: 1, s: -2));
            Add("W,watt,watts", 1, D(m: 2, kg: 1, s: -3), true);
            Add("hp,horsepower", 745.69987158227, D(m: 2, kg: 1, s: -3));
            Add("PS,metric horsepower", 735.49875, D(m: 2, kg: 1, s: -3));
            Add("Pa,pascal", 1, D(m: -1, kg: 1, s: -2), true);
            Add("bar", 1e5, D(m: -1, kg: 1, s: -2), true);
            Add("atm", 101325, D(m: -1, kg: 1, s: -2));
            Add("psi", lb * g0 / (inch * inch), D(m: -1, kg: 1, s: -2), true);
            Add("mmHg,torr,Torr", 133.322387415, D(m: -1, kg: 1, s: -2));
            Add("inHg", 3386.389, D(m: -1, kg: 1, s: -2));
            Add("L,l,liter,liters,litre,litres", 1e-3, D(m: 3), true);
            Add("gal,gallon,gallons", 3.785411784e-3, D(m: 3));
            Add("imp gal,imperial gallon", 4.54609e-3, D(m: 3));
            Add("qt,quart,quarts", 0.946352946e-3, D(m: 3));
            Add("pt,pint,pints", 0.473176473e-3, D(m: 3));
            Add("cup,cups", 0.2365882365e-3, D(m: 3));
            Add("floz,fl oz,fluid ounce,fluid ounces", 29.5735295625e-6, D(m: 3));
            Add("tbsp,tablespoon,tablespoons", 14.78676478125e-6, D(m: 3));
            Add("tsp,teaspoon,teaspoons", 4.92892159375e-6, D(m: 3));
            Add("ha,hectare,hectares", 1e4, D(m: 2));
            Add("acre,acres", 4046.8564224, D(m: 2));
            Add("coulomb,coulombs", 1, D(s: 1, a: 1));
            prefixOnly["C"] = new U(1, D(s: 1, a: 1));
            Add("Ah", 3600, D(s: 1, a: 1), true);
            Add("V,volt,volts", 1, D(m: 2, kg: 1, s: -3, a: -1), true);
            Add("ohm,ohms,Ω,Ω", 1, D(m: 2, kg: 1, s: -3, a: -2), true);
            Add("S,siemens", 1, D(m: -2, kg: -1, s: 3, a: 2), true);
            Add("farad,farads", 1, D(m: -2, kg: -1, s: 4, a: 2));
            prefixOnly["F"] = new U(1, D(m: -2, kg: -1, s: 4, a: 2));
            Add("H,henry", 1, D(m: 2, kg: 1, s: -2, a: -2), true);
            Add("T,tesla", 1, D(kg: 1, s: -2, a: -1), true);
            Add("Wb,weber", 1, D(m: 2, kg: 1, s: -2, a: -1), true);
            Add("lm,lumen", 1, D(cd: 1), true);
            Add("lx,lux", 1, D(m: -2, cd: 1), true);
            Add("mph", 1609.344 / 3600, D(m: 1, s: -1));
            Add("kph,kmh", 1000.0 / 3600, D(m: 1, s: -1));
            Add("knot,knots,kn,kt", 1852.0 / 3600, D(m: 1, s: -1));
            Add("c0,speed of light", 299792458, D(m: 1, s: -1));
            Add("g0,gee", g0, D(m: 1, s: -2));
            Add("%,percent", 0.01, D());
            Add("ppm", 1e-6, D());
        }

        static bool Find(string name, out U u)
        {
            if (table.TryGetValue(name, out u)) return true;
            foreach (KeyValuePair<string, double> p in Prefixes)
            {
                if (!name.StartsWith(p.Key, StringComparison.Ordinal) || name.Length == p.Key.Length) continue;
                string rest = name.Substring(p.Key.Length);
                U b;
                if (prefixOnly.TryGetValue(rest, out b)) { u = new U(b.Factor * p.Value, b.Dim); return true; }
                if (table.TryGetValue(rest, out b) && prefixable.Contains(rest) && b.Offset == 0)
                {
                    u = new U(b.Factor * p.Value, b.Dim);
                    if (rest == "B" || rest == "bit" || rest == "b")
                    {
                        if (p.Key == "K") u = new U(b.Factor * 1000, b.Dim);
                    }
                    return true;
                }
            }
            if (name.StartsWith("K", StringComparison.Ordinal) && (name == "KB" || name == "Kb")) { u = new U(name == "KB" ? 8000 : 1000, D(bit: 1)); return true; }
            return lower.TryGetValue(name, out u);
        }

        sealed class Parsed
        {
            public double Factor = 1, Offset;
            public int[] Dim = new int[9];
            public bool Affine;
        }

        static Parsed Parse(string expr)
        {
            string s = (expr ?? "").Trim();
            if (s.Length == 0) throw new ArgumentException("no unit given");
            s = s.Replace("·", "*").Replace("⋅", "*").Replace("²", "^2").Replace("³", "^3").Replace("⁻¹", "^-1").Replace("**", "^");
            Parsed whole;
            if (TryWhole(s, out whole)) return whole;
            Parsed r = new Parsed();
            int sign = 1, i = 0;
            bool any = false;
            while (i < s.Length)
            {
                char ch = s[i];
                if (ch == ' ') { i++; continue; }
                if (ch == '*') { sign = 1; i++; continue; }
                if (ch == '/') { sign = -1; i++; continue; }
                if (ch == '(' || ch == ')') throw new ArgumentException("brackets in units aren't supported; write e.g. kg*m/s^2");
                int st = i;
                while (i < s.Length && s[i] != '*' && s[i] != '/' && s[i] != '^' && s[i] != ' ') i++;
                string name = s.Substring(st, i - st);
                double pow = 1;
                if (i < s.Length && s[i] == '^')
                {
                    i++;
                    int ps = i;
                    if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
                    while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                    pow = double.Parse(s.Substring(ps, i - ps), CultureInfo.InvariantCulture);
                }
                else
                {
                    int k = name.Length;
                    while (k > 0 && char.IsDigit(name[k - 1])) k--;
                    if (k > 0 && k < name.Length && !table.ContainsKey(name)) { pow = int.Parse(name.Substring(k), CultureInfo.InvariantCulture); name = name.Substring(0, k); }
                }
                U u;
                if (!Find(name, out u)) throw new ArgumentException("unknown unit \"" + name + "\"");
                if (u.Offset != 0) r.Affine = true;
                r.Factor *= Math.Pow(u.Factor, sign * pow);
                for (int d = 0; d < 9; d++) r.Dim[d] += (int)Math.Round(u.Dim[d] * sign * pow);
                any = true;
                sign = 1;
            }
            if (!any) throw new ArgumentException("no unit given");
            return r;
        }

        static bool TryWhole(string s, out Parsed p)
        {
            p = null;
            U u;
            if (!table.TryGetValue(s, out u) && !(s.IndexOfAny(new[] { '*', '/', '^' }) < 0 && Find(s, out u))) return false;
            p = new Parsed();
            p.Factor = u.Factor;
            p.Offset = u.Offset;
            p.Affine = u.Offset != 0;
            Array.Copy(u.Dim, p.Dim, 9);
            return true;
        }

        static string DimText(int[] d)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < 9; i++)
            {
                if (d[i] == 0) continue;
                if (sb.Length > 0) sb.Append('*');
                sb.Append(DimNames[i]);
                if (d[i] != 1) sb.Append('^').Append(d[i]);
            }
            return sb.Length == 0 ? "a plain number" : sb.ToString();
        }

        public static double Convert(double value, string from, string to)
        {
            Parsed a = Parse(from), b = Parse(to);
            for (int i = 0; i < 9; i++)
                if (a.Dim[i] != b.Dim[i])
                {
                    int[] ra = (int[])a.Dim.Clone(), rb = (int[])b.Dim.Clone();
                    ra[8] = rb[8] = 0;
                    bool onlyAngle = true;
                    for (int k = 0; k < 8; k++) if (ra[k] != rb[k]) onlyAngle = false;
                    if (onlyAngle) break;
                    throw new ArgumentException("can't convert " + from + " (" + DimText(a.Dim) + ") to " + to + " (" + DimText(b.Dim) + ")");
                }
            double si = (value + a.Offset) * a.Factor;
            return si / b.Factor - b.Offset;
        }

        public static double ToSi(double value, string unit) { Parsed a = Parse(unit); return (value + a.Offset) * a.Factor; }

        public static string Dimension(string unit) { return DimText(Parse(unit).Dim); }

        public static bool Compatible(string a, string b)
        {
            try { Convert(1, a, b); return true; }
            catch (ArgumentException) { return false; }
        }

        public static double Parse(string quantity, string to)
        {
            string s = (quantity ?? "").Trim();
            double total = 0;
            bool any = false;
            int i = 0;
            while (i < s.Length)
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == ',' || s[i] == '+')) i++;
                if (i >= s.Length) break;
                int st = i;
                if (s[i] == '-') i++;
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == 'e' && i + 1 < s.Length && (char.IsDigit(s[i + 1]) || s[i + 1] == '-'))) i++;
                double v;
                if (!double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw new ArgumentException("can't read the number in \"" + quantity + "\"");
                while (i < s.Length && s[i] == ' ') i++;
                int us = i;
                while (i < s.Length && !char.IsDigit(s[i]) && !(s[i] == '-' && i + 1 < s.Length && char.IsDigit(s[i + 1]) && i > us && s[i - 1] == ' ')) i++;
                string unit = s.Substring(us, i - us).Trim().TrimEnd(',', '+').Trim();
                total += unit.Length == 0 ? v : Convert(v, unit, to);
                any = true;
            }
            if (!any) throw new ArgumentException("no quantity in \"" + quantity + "\"");
            return total;
        }
    }
}
