using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    public static class ColourNames
    {
        static readonly string[] Names = { "black", "dark grey", "grey", "light grey", "white", "cream", "beige", "brown", "red", "dark red", "orange", "yellow", "gold", "light green", "green", "dark green", "turquoise", "light blue", "blue", "dark blue", "purple", "pink", "magenta", "pale blue", "pale green", "pale pink", "olive", "lilac", "light grey" };
        static readonly int[] Values = { 0x17181A, 0x4A4D50, 0x8C9196, 0xC4C8CC, 0xFAFAF8, 0xF3E9CF, 0xD6C2A0, 0x6B4428, 0xCB2A20, 0x7A1A1A, 0xEE7A22, 0xF7CB2D, 0xB68A35, 0x9BD39A, 0x2E9A4E, 0x1F4D33, 0x2FB3A8, 0x8FC3EA, 0x2563C9, 0x1B2E59, 0x6A3FB0, 0xEE9ABB, 0xC2307F, 0xCFE4F2, 0xCFE8D3, 0xF4D5DC, 0x7E8645, 0xC5AEE0, 0xDADDE0 };

        static double Linear(int c) { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }

        static double[] Lab(int c)
        {
            double r = Linear((c >> 16) & 255), g = Linear((c >> 8) & 255), b = Linear(c & 255);
            double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0), m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0), s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
            return new[] { 0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s, 1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s, 0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s };
        }

        public static double Apart(int a, int b)
        {
            double[] p = Lab(a), q = Lab(b);
            return Math.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2]));
        }

        public static double Unlike(int a, int b)
        {
            double[] p = Lab(a), q = Lab(b);
            return Math.Sqrt(0.36 * (p[0] - q[0]) * (p[0] - q[0]) + 2.25 * ((p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2])));
        }

        public static string Of(int rgb)
        {
            int best = 0;
            double least = double.MaxValue;
            double[] p = Lab(rgb);
            for (int i = 0; i < Values.Length; i++)
            {
                double[] q = Lab(Values[i]);
                double d = 0.7 * (p[0] - q[0]) * (p[0] - q[0]) + 2 * ((p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2]));
                if (d < least) { least = d; best = i; }
            }
            return Names[best];
        }

        public static bool Pale(int rgb) { double[] p = Lab(rgb); return p[0] > 0.78 && Math.Sqrt(p[1] * p[1] + p[2] * p[2]) < 0.05; }
    }

    public sealed class Plastic
    {
        public readonly string Name;
        public readonly string[] Names;
        public readonly int[] Values;

        Plastic(string name, string colours)
        {
            Name = name;
            string[] all = colours.Split(';');
            Names = new string[all.Length];
            Values = new int[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                int cut = all[i].LastIndexOf(' ');
                Names[i] = all[i].Substring(0, cut);
                Values[i] = int.Parse(all[i].Substring(cut + 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
        }

        public static readonly Plastic Basic = new Plastic("PLA Basic", "Black 000000;Jade White FFFFFF;Orange FF6A13;Pumpkin Orange FF9016;Blue Gray 5B6579;Cobalt Blue 0056B8;Turquoise 00B1B7;Cyan 0086D6;Blue 0A2989;Gray 8E9089;Silver A6A9AA;Light Gray D1D3D5;Dark Gray 545454;Mistletoe Green 3F8E43;Bright Green BECF00;Bambu Green 00AE42;Brown 9D432C;Cocoa Brown 6F5034;Beige F7E6DE;Pink F55A74;Indigo Purple 482960;Purple 5E43B7;Magenta EC008C;Red C12E1F;Maroon Red 9D2235;Hot Pink F5547C;Yellow F4EE2A;Sunflower Yellow FEC600;Bronze 847D48;Gold E4BD68");
        static readonly Plastic[] All =
        {
            Basic,
            new Plastic("PETG Basic", "Black 000000;White FFFFFF;Gray 7F7E83;Yellow FCE300;Red D6001C;Reflex Blue 001489;Dark Brown 4F2C1D;Green 009639;Orange FF671F;Pine Green 034638;Navy Blue 0086D6;Misty Blue 688197;Dark Beige DBC8B6;Purple 8A75D1;Sunflower Yellow FFB81C;Bright Green 97D700;Hot Pink F277C6"),
            new Plastic("PLA Matte", "Charcoal 000000;Ivory White FFFFFF;Mandarin Orange F99963;Sky Blue 56B7E6;Marine Blue 0078BF;Ice Blue A3D8E1;Dark Blue 042F56;Nardo Gray 757575;Ash Gray 9B9EA0;Apple Green C2E189;Grass Green 61C680;Dark Green 68724D;Dark Chocolate 4D3324;Latte Brown D3B7A7;Dark Brown 7D6556;Caramel AE835B;Sakura Pink E8AFCF;Lilac Purple AE96D4;Scarlet Red DE4343;Terracotta B15533;Plum 950051;Dark Red BB3D43;Bone White CBC6B8;Lemon Yellow F7D959;Desert Tan E8DBB7"),
            new Plastic("PETG HF", "Black 000000;White FFFFFF;Orange F75403;Blue 002E96;Lake Blue 1F79E5;Gray ADB1B2;Dark Gray 515151;Green 00AE42;Lime Green 6EE53C;Forest Green 39541A;Peanut Brown 875718;Red BC0900;Yellow FFD00B;Cream F9DFB9"),
            new Plastic("ABS", "Black 000000;White FFFFFF;Orange FF6A13;Blue 0A2CA5;Azure 489FDF;Navy Blue 0C2340;Mint 7AE1BF;Silver 87909A;Bambu Green 00AE42;Olive 789D4A;Lavender 7248BD;Purple AF1685;Red D32941;Yellow FCE900;Tangerine Yellow FFC72C;Beige DFD1A7"),
            new Plastic("ASA", "Black 000000;White FFFAF2;Blue 2140B4;Gray 8A949E;Green 00A6A0;Red E02928"),
            new Plastic("PETG Matte", "White FFFFFF;Black 000000;Lime C0DF16;Gray 7F7E83;Pink FABBCB;Baby Blue B9D9EB;Rose Beige F0BDA5;Violet A7A4E0;Avocado Green BCE194;Yellow FFD100;Dark Blue 003087;Cyan 00A9E0;Red D6001C;Orange FF671F;Turquoise 00C7B1;Hot Pink EF4A81;Caramel BF9474"),
            new Plastic("PLA Silk+", "Baby Blue A8C6EE;Blue 008BDA;Titan Gray 5F6367;Silver C8C8C8;Candy Green 018814;Mint 96DCB9;Purple 8671CB;Candy Red D02727;Rose Gold BA9594;Pink F7ADA6;White FFFFFF;Champagne F3CFB2;Gold F4A925"),
            new Plastic("TPU 95A HF", "Blue 0072CE;Gray 898D8D;Black 101820;Red C8102E;White FFFFFF;Yellow F3E600"),
            new Plastic("TPU 90A", "Black 000000;White FFFFFF;Quicksilver 9EA2A2;Cocoa Brown 5C4738"),
            new Plastic("TPU for AMS", "Black 000000;White FFFFFF;Blue 5898DD;Gray 939393;Neon Green 90FF1A;Red ED0000;Yellow F9EF41")
        };

        public static Plastic Of(string said)
        {
            string s = Regex.Replace((said ?? "").ToLowerInvariant(), @"\b(?:bambu|lab|bambulab|filament)\b|[^a-z0-9+ ]", " ").Trim();
            s = Regex.Replace(s, @"\s+", " ");
            if (s.Length == 0 || s == "pla") return Basic;
            if (s == "petg") return All[1];
            return Array.Find(All, delegate(Plastic p) { return p.Name.ToLowerInvariant() == s; });
        }

        public int Nearest(int rgb)
        {
            int best = 0;
            double least = double.MaxValue;
            for (int i = 0; i < Values.Length; i++) { double d = ColourNames.Unlike(rgb & 0xFFFFFF, Values[i] == 0 ? 0x1B1B1D : Values[i] == 0xFFFFFF ? 0xF7F7F5 : Values[i]); if (d < least) { least = d; best = i; } }
            return Values[best];
        }

        public string Called(int rgb) { int i = Array.IndexOf(Values, rgb & 0xFFFFFF); return i < 0 ? null : Names[i]; }
    }

    public sealed class FilamentSet
    {
        public string Label = "", Material = "";
        public readonly List<Mesh.Ink> Parts = new List<Mesh.Ink>();
        public readonly List<int> Colours = new List<int>();
        public double Volume;
        string key;

        const double Layer = 0.2;

        public static List<FilamentSet> Of(List<PartBody> bodies, List<Mat4> at, bool inked, string usual = null)
        {
            List<FilamentSet> sets = new List<FilamentSet>();
            for (int k = 0; k < bodies.Count; k++)
            {
                PartBody b = bodies[k];
                Mesh.Ink ink = new Mesh.Ink { Name = b.Name, Own = b.Own == null ? null : b.Own.All() };
                int plain = (b.Tint == 0 ? PartBody.Tints[0] : b.Tint) & 0xFFFFFF;
                if (inked && b.Inks != null && b.Inks.Count > 1)
                    foreach (KeyValuePair<int, Solid> v in b.Inks) ink.Volumes.Add(new KeyValuePair<int, Mesh>(v.Key < 0 ? plain : v.Key, Moved(v.Value.ToMesh(), at[k])));
                else ink.Volumes.Add(new KeyValuePair<int, Mesh>(b.Inks != null && b.Inks.Count == 1 && b.Inks[0].Key >= 0 ? b.Inks[0].Key : plain, Moved(b.Mesh, at[k])));
                List<int> used = new List<int>();
                foreach (KeyValuePair<int, Mesh> v in ink.Volumes) if (!used.Contains(v.Key)) used.Add(v.Key);
                List<int> sorted = new List<int>(used);
                sorted.Sort();
                string id = (b.Filament ?? "").Trim().ToLowerInvariant() + "|" + (inked ? string.Join(",", sorted.ConvertAll(delegate(int c) { return c.ToString("X6"); }).ToArray()) : "");
                FilamentSet s = sets.Find(delegate(FilamentSet x) { return x.key == id; });
                if (s == null) sets.Add(s = new FilamentSet { key = id, Material = (b.Filament ?? usual ?? "").Trim() });
                s.Parts.Add(ink);
                foreach (int c in used) if (!s.Colours.Contains(c)) s.Colours.Add(c);
                s.Volume += Math.Abs(b.Mesh.Volume);
            }
            FilamentSet main = null;
            foreach (FilamentSet s in sets) if (main == null || s.Volume > main.Volume) main = s;
            if (main != null) { sets.Remove(main); sets.Insert(0, main); }
            HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < sets.Count; i++)
            {
                List<string> words = new List<string>();
                if (sets[i].Material.Length > 0 && !string.Equals(sets[i].Material, main.Material, StringComparison.OrdinalIgnoreCase)) words.Add(sets[i].Material);
                if (inked && (words.Count == 0 || sets[i].Colours.Count > 1)) foreach (int c in sets[i].Colours) { string n = sets[i].Colour(c); if (!words.Contains(n)) words.Add(n); }
                string label = Regex.Replace(string.Join("-", words.ToArray()), @"[^\p{L}\p{Nd}]+", "-").Trim('-');
                if (label.Length == 0) label = "plate " + (i + 1);
                string name = label;
                for (int n = 2; !taken.Add(name); n++) name = label + "-" + n;
                sets[i].Label = name;
            }
            return sets;
        }

        static Mesh Moved(Mesh m, Mat4 by)
        {
            Mesh r = new Mesh();
            foreach (Vec3 v in m.Vertices) r.Vertices.Add(by.Apply(v));
            r.Triangles.AddRange(m.Triangles);
            r.Colors.AddRange(m.Colors);
            return r;
        }

        public void Settle()
        {
            Plastic p = Plastic.Of(Material);
            int best = 0;
            double most = -1;
            foreach (Mesh.Ink k in Parts)
                foreach (KeyValuePair<int, Mesh> v in k.Volumes)
                {
                    int c = v.Value.Colors.Find(delegate(int x) { return x != 0; }) & 0xFFFFFF;
                    double size = Math.Abs(v.Value.Volume);
                    if (size > most) { most = size; best = !v.Value.Colors.Exists(delegate(int x) { return x != 0; }) ? 0xFFFFFF : p == null ? c : p.Nearest(c); }
                }
            Colours.Clear();
            Colours.Add(best);
            foreach (Mesh.Ink k in Parts) for (int i = 0; i < k.Volumes.Count; i++) k.Volumes[i] = new KeyValuePair<int, Mesh>(best, k.Volumes[i].Value);
        }

        public string Colour(int c)
        {
            Plastic p = Plastic.Of(Material);
            if (p == null && Regex.IsMatch(Material, @"translucent|transparent|\bclear\b", RegexOptions.IgnoreCase) && ColourNames.Pale(c)) return "clear";
            return (p == null ? null : p.Called(c)) ?? ColourNames.Of(c);
        }

        public string Names { get { return Plate.Listed(Parts.ConvertAll(delegate(Mesh.Ink p) { return p.Name; })); } }

        public string Report(double density)
        {
            List<string> l = new List<string>();
            foreach (int c in Colours)
            {
                double v = 0;
                foreach (Mesh.Ink p in Parts) foreach (KeyValuePair<int, Mesh> x in p.Volumes) if (x.Key == c) v += Math.Abs(x.Value.Volume);
                double grams = v / 1000 * density;
                l.Add(Colour(c) + " #" + c.ToString("X6") + " (" + (grams < 10 ? Math.Round(grams, 1) : Math.Round(grams)).ToString(CultureInfo.InvariantCulture) + " g)");
            }
            StringBuilder sb = new StringBuilder(string.Join(", ", l.ToArray()));
            if (Colours.Count < 2) return sb.ToString();
            double top = 0;
            Dictionary<int, List<double[]>> spans = new Dictionary<int, List<double[]>>();
            foreach (Mesh.Ink p in Parts)
                foreach (KeyValuePair<int, Mesh> x in p.Volumes)
                {
                    List<double[]> s;
                    if (!spans.TryGetValue(x.Key, out s)) spans[x.Key] = s = new List<double[]>();
                    foreach (Mesh m in Stock.Split(x.Value)) { Box3 b = m.Bounds; s.Add(new[] { b.Min.Z, b.Max.Z }); top = Math.Max(top, b.Max.Z); }
                }
            int both = 0, changes = 0, layers = Math.Max(1, (int)Math.Round(top / Layer));
            for (int k = 0; k < layers; k++)
            {
                double z = (k + 0.5) * Layer;
                int here = 0;
                foreach (List<double[]> s in spans.Values) if (s.Exists(delegate(double[] x) { return z > x[0] && z < x[1]; })) here++;
                if (here > 1) { both++; changes += here - 1; }
            }
            sb.Append("; ").Append(both).Append(" of ").Append(layers).Append(" layers hold more than one colour, so about ").Append(changes).Append(changes == 1 ? " filament change" : " filament changes");
            if (changes > 60) sb.Append(". Each takes a minute or two and flushes away about half a gram, so this costs very roughly ").Append(Math.Round(changes * 1.5 / 60, changes < 400 ? 1 : 0).ToString(CultureInfo.InvariantCulture)).Append(" h and ").Append(Math.Round(changes * 0.5)).Append(" g extra: put the second colour into a few layers only (letters sunk 0.6 mm into the top or the bottom face), or make it a part of its own that is pressed in, unless the user wants it like this");
            return sb.ToString();
        }
    }
}
