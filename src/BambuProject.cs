using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    public sealed class PrintWish
    {
        public string Printer;
        public double Layer;
        public readonly Dictionary<string, string> Set = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool Has(string key) { return Set.ContainsKey(key); }

        public Dictionary<string, string> All()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(Set, StringComparer.Ordinal);
            if (Layer > 0) d["layer_height"] = Layer.ToString("0.###", CultureInfo.InvariantCulture);
            return d;
        }

        public static string Spoken(Dictionary<string, string> set)
        {
            List<string> l = new List<string>();
            foreach (KeyValuePair<string, string> k in set)
                if (k.Key != "sparse_infill_pattern" || !set.ContainsKey("sparse_infill_density"))
                l.Add(k.Key == "wall_loops" ? k.Value + (k.Value == "1" ? " wall" : " walls") : k.Key == "sparse_infill_density" ? k.Value + (set.ContainsKey("sparse_infill_pattern") ? " " + set["sparse_infill_pattern"] : "") + " infill" : k.Key == "layer_height" ? k.Value + " mm layers"
                    : k.Key == "enable_support" ? k.Value == "0" ? "no supports" : "supports" : k.Key == "brim_type" ? k.Value == "no_brim" ? "no brim" : "a brim" : k.Key + " " + k.Value);
            return string.Join(", ", l.ToArray());
        }

        static bool No(string s) { return s == "0" || s == "no" || s == "none" || s == "off" || s == "false"; }

        public static PrintWish Read(string printer, Dictionary<string, object> d)
        {
            PrintWish w = new PrintWish { Printer = (printer ?? "").Trim() };
            if (d == null) return w;
            foreach (KeyValuePair<string, object> kv in d)
            {
                double n;
                bool number = StrengthAsk.Number(kv.Value, out n);
                string s = (kv.Value is bool ? (bool)kv.Value ? "1" : "0" : Convert.ToString(kv.Value, CultureInfo.InvariantCulture)).Trim(), low = s.ToLowerInvariant();
                string key = Regex.Replace(kv.Key.Trim().ToLowerInvariant(), "[ -]+", "_");
                switch (key)
                {
                    case "layer": case "layer_height": if (number && n > 0) w.Layer = n; break;
                    case "walls": w.Set["wall_loops"] = number ? Math.Round(n).ToString(CultureInfo.InvariantCulture) : s; break;
                    case "infill": case "sparse_infill_density":
                        if (!number) StrengthAsk.Number(s.TrimEnd('%', ' '), out n);
                        n = Math.Round(n <= 1 && n > 0 ? n * 100 : n);
                        w.Set["sparse_infill_density"] = n.ToString(CultureInfo.InvariantCulture) + "%";
                        break;
                    case "supports": case "support": case "enable_support":
                        w.Set["enable_support"] = No(low) ? "0" : "1";
                        if (low.Contains("tree")) w.Set["support_type"] = "tree(auto)";
                        if (low.Contains("strong")) w.Set["support_style"] = "tree_strong";
                        break;
                    case "brim": w.Set["brim_type"] = No(low) ? "no_brim" : low == "1" || low == "yes" || low == "on" || low == "true" ? "outer_only" : low; break;
                    default: w.Set[key] = s; break;
                }
            }
            return w;
        }
    }

    public static class BambuProject
    {
        public sealed class Trial
        {
            public string Wrong;
            public readonly List<string> Warnings = new List<string>(), Plates = new List<string>();
            public readonly List<double> Seconds = new List<double>(), Grams = new List<double>();
        }

        public sealed class Slot
        {
            public string Material;
            public int Colour;
            public string Preset, File;
        }

        static string found;
        static bool looked;

        public static string Studio()
        {
            if (looked) return found;
            looked = true;
            List<string> l = new List<string>();
            foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData })
            {
                string at = Environment.GetFolderPath(f);
                if (string.IsNullOrEmpty(at)) continue;
                l.Add(Path.Combine(at, "Bambu Studio"));
                l.Add(Path.Combine(at, "Programs", "Bambu Studio"));
            }
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"Applications\bambu-studio.exe\shell\open\command") ?? Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"bambustudio\shell\open\command"))
                {
                    Match m = Regex.Match(k == null ? "" : k.GetValue(null) as string ?? "", "\"([^\"]+)\"");
                    if (m.Success) l.Insert(0, Path.GetDirectoryName(m.Groups[1].Value));
                }
            }
            catch (Exception) { }
            foreach (string d in l) if (File.Exists(Path.Combine(d, "bambu-studio.exe")) && Directory.Exists(Path.Combine(d, "resources", "profiles", "BBL", "machine"))) { found = d; break; }
            return found;
        }

        static string Presets(string kind) { return Path.Combine(Studio(), "resources", "profiles", "BBL", kind); }

        static string Plain(string s)
        {
            s = Regex.Replace((s ?? "").ToLowerInvariant(), @"\b(?:bambu ?lab|bambu|nozzle|mm|printer|with|a|the)\b", " ");
            s = Regex.Replace(s, @"\bx1c\b", "x1 carbon");
            s = Regex.Replace(s, @"\ba1m\b", "a1 mini");
            s = Regex.Replace(s, @"\bcombo\b", " ");
            return Regex.Replace(s, @"[^a-z0-9.]+", " ").Trim();
        }

        public static string Machine(string said)
        {
            string s = Plain(said);
            Match size = Regex.Match(s, @"(?<![\d.])0[.,]?([2468])(?!\d)");
            string wide = size.Success ? "0." + size.Groups[1].Value : "0.4", model = (size.Success ? s.Remove(size.Index, size.Length) : s).Trim();
            if (model.Length == 0) return null;
            foreach (string f in Directory.GetFiles(Presets("machine"), "Bambu Lab * nozzle.json"))
            {
                string name = Path.GetFileNameWithoutExtension(f);
                Match m = Regex.Match(name, @"^Bambu Lab (.+) (0\.\d) nozzle$");
                if (m.Success && m.Groups[2].Value == wide && Plain(m.Groups[1].Value).Replace(" ", "") == model.Replace(" ", "")) return name;
            }
            return null;
        }

        static Dictionary<string, object> Whole(string kind, string name, int deep = 0)
        {
            string file = Path.Combine(Presets(kind), name + ".json");
            if (deep > 12 || !File.Exists(file)) return null;
            Dictionary<string, object> own = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
            if (own == null) return null;
            Dictionary<string, object> r = new Dictionary<string, object>();
            string parent = Json.Str(own, "inherits");
            if (!string.IsNullOrEmpty(parent)) { Dictionary<string, object> up = Whole(kind, parent, deep + 1); if (up != null) foreach (KeyValuePair<string, object> kv in up) r[kv.Key] = kv.Value; }
            List<object> more = own.ContainsKey("include") ? own["include"] as List<object> ?? new List<object> { own["include"] } : null;
            if (more != null)
                foreach (object o in more)
                {
                    Dictionary<string, object> part = Whole(kind, Convert.ToString(o, CultureInfo.InvariantCulture), deep + 1);
                    if (part != null) foreach (KeyValuePair<string, object> kv in part) if (kv.Key != "name" && kv.Key != "type" && kv.Key != "from" && kv.Key != "instantiation" && kv.Key != "setting_id") r[kv.Key] = kv.Value;
                }
            foreach (KeyValuePair<string, object> kv in own) if (kv.Key != "inherits" && kv.Key != "include") r[kv.Key] = kv.Value;
            return r;
        }

        static bool Fits(Dictionary<string, object> preset, string machine)
        {
            List<object> l = preset.ContainsKey("compatible_printers") ? preset["compatible_printers"] as List<object> : null;
            return l != null && l.Exists(delegate(object o) { return string.Equals(o as string, machine, StringComparison.OrdinalIgnoreCase); });
        }

        static string Process(string machine, PrintWish wish, Dictionary<string, object> printer)
        {
            string usual = Json.Str(printer, "default_print_profile");
            if (wish.Layer <= 0) return usual;
            string head = wish.Layer.ToString("0.00", CultureInfo.InvariantCulture) + "mm ";
            string best = null;
            int most = -1;
            foreach (string f in Directory.GetFiles(Presets("process"), head + "*@BBL*.json"))
            {
                string name = Path.GetFileNameWithoutExtension(f);
                Dictionary<string, object> p = Whole("process", name);
                if (p == null || !Fits(p, machine)) continue;
                int score = name.Contains("Standard") ? 3 : name.Contains("Balanced") ? 2 : 1;
                if (score > most) { most = score; best = name; }
            }
            return best ?? usual;
        }

        static readonly string[] Kinds = { "PLA-CF", "PETG-CF", "PLA", "PETG", "ABS", "ASA", "TPU", "PCTG", "PC", "PA-CF", "PA", "PVA", "HIPS" };

        static string Filament(string machine, string said)
        {
            string s = Regex.Replace(said ?? "", @"\b(?:bambu ?lab|bambu)\b", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim();
            if (s.Length == 0) s = "PLA Basic";
            string kind = Array.Find(Kinds, delegate(string k) { return Regex.IsMatch(s, @"(?<![A-Za-z])" + Regex.Escape(k) + @"(?![A-Za-z])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); });
            List<string> tries = new List<string> { "Bambu " + s + " @" };
            if (kind != null && string.Equals(s, kind, StringComparison.OrdinalIgnoreCase)) tries.Add("Bambu " + kind + (kind == "TPU" ? " 95A HF @" : " Basic @"));
            if (kind != null) { tries.Add("Generic " + kind + " @"); tries.Add("Generic " + kind + "."); }
            string[] files = Directory.GetFiles(Presets("filament"), "*.json");
            foreach (string t in tries)
                foreach (string f in files)
                {
                    string name = Path.GetFileName(f);
                    if (!name.StartsWith(t, StringComparison.OrdinalIgnoreCase) || name.IndexOf("@base", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    name = Path.GetFileNameWithoutExtension(f);
                    Dictionary<string, object> p = Whole("filament", name);
                    if (p != null && Fits(p, machine)) return name;
                }
            return null;
        }

        static bool Put(Dictionary<string, object> config, List<string> changed, string key, string value)
        {
            object old;
            if (!config.TryGetValue(key, out old)) return false;
            List<object> list = old as List<object>;
            string was = list == null ? old as string : list.Exists(delegate(object o) { return o as string != value; }) ? null : value;
            if (was == value) return true;
            config[key] = list == null ? (object)value : list.ConvertAll(delegate(object o) { return (object)value; });
            changed.Add(key);
            return true;
        }

        static string Near(Dictionary<string, object> config, string key)
        {
            List<string> l = new List<string>();
            foreach (string part in key.Split('_'))
                if (part.Length > 3)
                    foreach (string k in config.Keys) if (l.Count < 8 && k.Contains(part) && !l.Contains(k)) l.Add(k);
            return l.Count == 0 ? "" : "; near it: " + string.Join(", ", l.ToArray());
        }

        static string Save(string dir, string name, Dictionary<string, object> preset, string title)
        {
            preset["from"] = "system";
            preset["name"] = title;
            preset.Remove("instantiation");
            preset.Remove("description");
            string f = Path.Combine(dir, name + ".json");
            File.WriteAllText(f, Json.Write(preset), new UTF8Encoding(false));
            return f;
        }

        public sealed class Made
        {
            public string Wrong, Said;
            public Trial Trial;
            internal System.Threading.Thread Slicing;

            public void Wait() { if (Slicing != null) Slicing.Join(); }
            public readonly List<string> On = new List<string>(), Unknown = new List<string>();
        }

        static readonly Dictionary<string, string[]> given = new Dictionary<string, string[]>();

        public static bool Knows(PrintWish wish) { return wish != null && Studio() != null && Machine(wish.Printer) != null; }

        public static Made Make(string path, List<FilamentSet> sets, PrintWish wish, Func<bool> stop, bool trial = true)
        {
            Made made = new Made();
            string machine = Machine(wish.Printer);
            Dictionary<string, object> printer = Whole("machine", machine);
            string processName = Process(machine, wish, printer);
            Dictionary<string, object> process = Whole("process", processName);
            if (process == null) { made.Wrong = "the print preset " + processName + " could not be read"; return made; }
            List<Slot> slots = new List<Slot>();
            Dictionary<string, string> presetOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (FilamentSet s in sets)
                foreach (int c in s.Colours)
                {
                    string m = s.Material.Length == 0 ? "PLA Basic" : s.Material, p;
                    if (slots.Exists(delegate(Slot x) { return x.Colour == c && string.Equals(x.Material, m, StringComparison.OrdinalIgnoreCase); })) continue;
                    if (!presetOf.TryGetValue(m, out p)) presetOf[m] = p = Filament(machine, m);
                    if (p == null) { made.Wrong = "Bambu Studio has no " + m + " preset for the " + machine; return made; }
                    slots.Add(new Slot { Material = m, Colour = c, Preset = p });
                }
            string dir = Path.Combine(Path.GetTempPath(), "mingent-bambu-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string colours = string.Join(";", slots.ConvertAll(delegate(Slot s) { return "#" + s.Colour.ToString("X6"); }).ToArray());
                string sign = machine + "|" + processName + "|" + string.Join(";", slots.ConvertAll(delegate(Slot s) { return s.Preset; }).ToArray()) + "|" + colours;
                string[] got;
                lock (given) given.TryGetValue(sign, out got);
                if (got == null)
                {
                    Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (Slot s in slots)
                        if (!files.TryGetValue(s.Preset, out s.File)) files[s.Preset] = s.File = Save(dir, "filament" + files.Count, Whole("filament", s.Preset), s.Preset);
                    string cube = Path.Combine(dir, "cube.stl"), first = Path.Combine(dir, "first.3mf");
                    Solid.Cube(10).ToMesh().SaveStl(cube);
                    string args = "--load-settings \"" + Save(dir, "machine", printer, machine) + ";" + Save(dir, "process", process, processName) + "\" --load-filaments \"" + string.Join(";", slots.ConvertAll(delegate(Slot s) { return s.File; }).ToArray()) + "\" --filament-colour \"" + colours + "\" --curr-bed-type \"" + Bed(printer, machine) + "\" --outputdir \"" + dir + "\" --export-3mf first.3mf \"" + cube + "\"";
                    if (!Run(args, dir, 60, stop)) { made.Wrong = "Bambu Studio took too long to hand out its settings"; return made; }
                    if (!File.Exists(first)) { made.Wrong = "Bambu Studio didn't hand out its settings"; return made; }
                    using (ZipArchive zip = ZipFile.OpenRead(first)) got = new[] { Read(zip, "Metadata/project_settings.config"), Regex.Match(Read(zip, "3D/3dmodel.model") ?? "", "<metadata name=\"Application\">([^<]+)</metadata>").Groups[1].Value };
                    lock (given) given[sign] = got;
                }
                Dictionary<string, object> config = Json.Parse(got[0]) as Dictionary<string, object>;
                List<string> changed = new List<string>();
                double infill;
                if (wish.Has("sparse_infill_density") && !wish.Has("sparse_infill_pattern") && StrengthAsk.Number(wish.Set["sparse_infill_density"].TrimEnd('%'), out infill) && infill > 15 && infill < 60) Put(config, changed, "sparse_infill_pattern", "gyroid");
                foreach (KeyValuePair<string, string> kv in wish.Set) if (!Put(config, changed, kv.Key, kv.Value)) made.Unknown.Add(kv.Key + Near(config, kv.Key));
                List<object> differ = new List<object> { string.Join(";", changed.ToArray()) };
                for (int i = 0; i <= slots.Count; i++) differ.Add("");
                config["different_settings_to_system"] = differ;
                config["filament_colour"] = slots.ConvertAll(delegate(Slot s) { return (object)("#" + s.Colour.ToString("X6")); });
                foreach (FilamentSet s in sets)
                    foreach (Mesh.Ink k in s.Parts)
                        if (k.Own != null)
                        {
                            string dense;
                            if (k.Own.TryGetValue("sparse_infill_density", out dense) && !k.Own.ContainsKey("sparse_infill_pattern") && StrengthAsk.Number(dense.TrimEnd('%'), out infill) && infill > 15 && infill < 60) k.Own["sparse_infill_pattern"] = "gyroid";
                            foreach (string key in new List<string>(k.Own.Keys))
                            {
                                object had;
                                if (config.TryGetValue(key, out had))
                                {
                                    if (had as string == k.Own[key]) k.Own.Remove(key);
                                    continue;
                                }
                                k.Own.Remove(key);
                                string no = key + Near(config, key);
                                if (!made.Unknown.Contains(no)) made.Unknown.Add(no);
                            }
                        }
                Compose(path, config, got[1], sets, slots, printer, made);
                if (trial) made.Slicing = Slice(made, path, slots, stop);
                List<string> kinds = new List<string>(), own = new List<string>();
                foreach (Slot s in slots) { string k = s.Preset.Split('@')[0].Trim(); if (!kinds.Contains(k)) kinds.Add(k); }
                foreach (string k in changed) own.Add(k + " " + (wish.Has(k) ? wish.Set[k] : config[k] as string));
                made.Said = "a Bambu Studio project for the " + machine + ": " + processName.Split('@')[0].Trim() + (own.Count > 0 ? " with " + string.Join(", ", own.ToArray()) : "") + "; " + string.Join(", ", kinds.ToArray()) + "; " + config["curr_bed_type"] + (kinds.Exists(delegate(string k) { return k.Contains("TPU") && !k.Contains("AMS"); }) ? "; soft TPU goes in from the spool holder, not through an AMS" : "");
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
            return made;
        }

        static System.Threading.Thread Slice(Made made, string path, List<Slot> slots, Func<bool> stop)
        {
            string dir = Path.Combine(Path.GetTempPath(), "mingent-bambu-" + Guid.NewGuid().ToString("N")), cut = Path.Combine(dir, "cut"), own = Path.Combine(dir, "model.3mf");
            Directory.CreateDirectory(cut);
            File.Copy(path, own);
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                try { made.Trial = Run("--slice 0 --outputdir \"" + cut + "\" \"" + own + "\"", dir, 60, stop) ? Told(Path.Combine(cut, "result.json"), slots) : new Trial { Wrong = "" }; }
                catch (Exception) { made.Trial = new Trial { Wrong = "" }; }
                finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
            });
            t.IsBackground = true;
            t.Start();
            return t;
        }

        static bool Run(string args, string dir, int seconds, Func<bool> stop)
        {
            ProcessStartInfo go = new ProcessStartInfo(Path.Combine(Studio(), "bambu-studio.exe"), args) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir };
            using (System.Diagnostics.Process run = System.Diagnostics.Process.Start(go))
            {
                DateTime till = DateTime.UtcNow.AddSeconds(seconds);
                while (!run.WaitForExit(200))
                    if (DateTime.UtcNow > till || stop != null && stop()) { try { run.Kill(); } catch (Exception) { } return false; }
            }
            return true;
        }

        static string Bed(Dictionary<string, object> printer, string machine)
        {
            try
            {
                Dictionary<string, object> model = Json.Parse(File.ReadAllText(Path.Combine(Presets("machine"), (Json.Str(printer, "printer_model") ?? Regex.Replace(machine, @" 0\.\d nozzle$", "")) + ".json"))) as Dictionary<string, object>;
                string s = model == null ? null : Json.Str(model, "default_bed_type");
                if (!string.IsNullOrEmpty(s)) return s;
            }
            catch (IOException) { }
            catch (FormatException) { }
            return "Textured PEI Plate";
        }

        public static string Took(double seconds)
        {
            int m = (int)Math.Max(1, Math.Round(seconds / 60));
            return m < 60 ? m + " min" : m / 60 + " h" + (m % 60 > 0 ? " " + m % 60 + " min" : "");
        }

        static Trial Told(string file, List<Slot> slots)
        {
            Trial t = new Trial();
            Dictionary<string, object> d = File.Exists(file) ? Json.TryParse(File.ReadAllText(file)) as Dictionary<string, object> : null;
            if (d == null) { t.Wrong = ""; return t; }
            double code, n;
            StrengthAsk.Number(d.ContainsKey("return_code") ? d["return_code"] : null, out code);
            if (code != 0)
            {
                StrengthAsk.Number(d.ContainsKey("plate_index") ? d["plate_index"] : null, out n);
                t.Wrong = (n > 0 ? "plate " + n.ToString(CultureInfo.InvariantCulture) + ": " : "") + (Json.Str(d, "error_string") ?? "").Trim();
            }
            List<object> plates = d.ContainsKey("sliced_plates") ? d["sliced_plates"] as List<object> : null;
            if (plates == null) return t;
            foreach (object o in plates)
            {
                Dictionary<string, object> p = o as Dictionary<string, object>;
                if (p == null) continue;
                double time, grams = 0, swaps;
                StrengthAsk.Number(p.ContainsKey("total_predication") ? p["total_predication"] : null, out time);
                StrengthAsk.Number(p.ContainsKey("filament_change_times") ? p["filament_change_times"] : null, out swaps);
                List<object> used = p.ContainsKey("filaments") ? p["filaments"] as List<object> : null;
                if (used != null) foreach (object f in used) { Dictionary<string, object> x = f as Dictionary<string, object>; if (x != null && x.ContainsKey("total_used_g") && StrengthAsk.Number(x["total_used_g"], out n)) grams += n; }
                t.Seconds.Add(time);
                t.Grams.Add(grams);
                t.Plates.Add(Took(time) + ", " + (grams < 10 ? Math.Round(grams, 1) : Math.Round(grams)).ToString(CultureInfo.InvariantCulture) + " g" + (swaps > 0 ? ", " + swaps.ToString(CultureInfo.InvariantCulture) + (swaps == 1 ? " filament change" : " filament changes") : ""));
                string warned = (Json.Str(p, "warning_message") ?? "").Trim();
                if (warned.Length > 0 && !t.Warnings.Contains(warned)) t.Warnings.Add(warned);
            }
            return t;
        }

        static List<double> Bed(Dictionary<string, object> printer)
        {
            double x = 256, y = 256;
            List<object> l = printer.ContainsKey("printable_area") ? printer["printable_area"] as List<object> : null;
            if (l != null)
            {
                double mx = 0, my = 0;
                foreach (object o in l)
                {
                    string[] p = (o as string ?? "").Split('x');
                    double a, b;
                    if (p.Length == 2 && StrengthAsk.Number(p[0], out a) && StrengthAsk.Number(p[1], out b)) { mx = Math.Max(mx, a); my = Math.Max(my, b); }
                }
                if (mx > 0 && my > 0) { x = mx; y = my; }
            }
            return new List<double> { x, y };
        }

        sealed class Stand
        {
            public Mesh.Ink Ink;
            public FilamentSet Set;
            public Box3 Box;
            public int Plate;
            public double X, Y;
        }

        static List<Stand> Arrange(List<FilamentSet> sets, double wide, double deep, out int plates)
        {
            const double Gap = 6, Rim = 12;
            List<Stand> all = new List<Stand>();
            plates = 0;
            foreach (FilamentSet s in sets)
            {
                List<Stand> mine = new List<Stand>();
                foreach (Mesh.Ink ink in s.Parts)
                {
                    Box3 b = null;
                    foreach (KeyValuePair<int, Mesh> v in ink.Volumes) { Box3 q = v.Value.Bounds; b = b == null ? q : new Box3(Vec3.Min(b.Min, q.Min), Vec3.Max(b.Max, q.Max)); }
                    if (b != null) mine.Add(new Stand { Ink = ink, Set = s, Box = b });
                }
                mine.Sort(delegate(Stand p, Stand q) { return q.Box.Size.Y.CompareTo(p.Box.Size.Y); });
                double limit = wide - 2 * Rim, high = deep - 2 * Rim, area = 0;
                foreach (Stand q in mine) area += (q.Box.Size.X + Gap) * (q.Box.Size.Y + Gap);
                double row = Math.Min(limit, Math.Max(Math.Sqrt(area) * 1.25, Widest(mine)));
                double x = 0, y = 0, tall = 0;
                int first = all.Count, plate = plates;
                foreach (Stand q in mine)
                {
                    if (x > 0 && x + q.Box.Size.X > row) { x = 0; y += tall + Gap; tall = 0; }
                    if (y > 0 && y + q.Box.Size.Y > high) { Centre(all, first, plate, wide, deep); plate++; x = y = tall = 0; first = all.Count; }
                    q.Plate = plate; q.X = x; q.Y = y;
                    x += q.Box.Size.X + Gap;
                    tall = Math.Max(tall, q.Box.Size.Y);
                    all.Add(q);
                }
                Centre(all, first, plate, wide, deep);
                plates = plate + 1;
            }
            return all;
        }

        static void Towers(List<Stand> all, int plates, Dictionary<string, object> config, List<double> bed)
        {
            const double Wide = 48, Deep = 48, Gap = 10, Rim = 8;
            List<object> xs = new List<object>(), ys = new List<object>();
            for (int i = 0; i < plates; i++)
            {
                double bx = 15, by = bed[1] - 100, least = double.MaxValue;
                List<Stand> mine = all.FindAll(delegate(Stand s) { return s.Plate == i; });
                if (mine.Count > 0 && mine.Exists(delegate(Stand s) { return s.Set.Colours.Count > 1; }))
                {
                    double x0 = double.MaxValue, y0 = double.MaxValue, x1 = 0, y1 = 0;
                    foreach (Stand s in mine) { x0 = Math.Min(x0, s.X); y0 = Math.Min(y0, s.Y); x1 = Math.Max(x1, s.X + s.Box.Size.X); y1 = Math.Max(y1, s.Y + s.Box.Size.Y); }
                    for (double x = Rim; x + Wide <= bed[0] - Rim; x += 4)
                        for (double y = Rim; y + Deep <= bed[1] - Rim; y += 4)
                        {
                            if (mine.Exists(delegate(Stand s) { return x < s.X + s.Box.Size.X + Gap && x + Wide > s.X - Gap && y < s.Y + s.Box.Size.Y + Gap && y + Deep > s.Y - Gap; })) continue;
                            double dx = x + Wide / 2 - (x0 + x1) / 2, dy = y + Deep / 2 - (y0 + y1) / 2, far = dx * dx + dy * dy;
                            if (far < least) { least = far; bx = x + 6; by = y + 6; }
                        }
                }
                xs.Add(N(bx));
                ys.Add(N(by));
            }
            config["wipe_tower_x"] = xs;
            config["wipe_tower_y"] = ys;
        }

        static double Widest(List<Stand> l) { double w = 0; foreach (Stand s in l) w = Math.Max(w, s.Box.Size.X); return w; }

        static void Centre(List<Stand> all, int from, int plate, double wide, double deep)
        {
            double x = 0, y = 0;
            for (int i = from; i < all.Count; i++) { x = Math.Max(x, all[i].X + all[i].Box.Size.X); y = Math.Max(y, all[i].Y + all[i].Box.Size.Y); }
            for (int i = from; i < all.Count; i++) { all[i].X += (wide - x) / 2; all[i].Y += (deep - y) / 2; }
        }

        static string N(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }

        static string X(string s) { return System.Security.SecurityElement.Escape(s ?? ""); }

        static string Read(ZipArchive zip, string name)
        {
            ZipArchiveEntry e = zip.GetEntry(name);
            if (e == null) return null;
            using (StreamReader r = new StreamReader(e.Open(), Encoding.UTF8)) return r.ReadToEnd();
        }

        static void Entry(ZipArchive zip, string name, string text)
        {
            using (StreamWriter w = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false))) w.Write(text);
        }

        static string Apart(List<Stand> mine)
        {
            List<string> l = new List<string>();
            foreach (Stand s in mine)
            {
                if (s.Ink.Own == null || s.Ink.Own.Count == 0) continue;
                string said = PrintWish.Spoken(s.Ink.Own);
                if (mine.Count > 1) said = s.Ink.Name + " with " + said;
                if (!l.Contains(said)) l.Add(said);
            }
            return l.Count == 0 ? "" : "; " + string.Join("; ", l.ToArray());
        }

        static void Compose(string path, Dictionary<string, object> config, string by, List<FilamentSet> sets, List<Slot> slots, Dictionary<string, object> printer, Made made)
        {
            List<double> bed = Bed(printer);
            int plates;
            List<Stand> stands = Arrange(sets, bed[0], bed[1], out plates);
            int across = (int)Math.Round(Math.Sqrt(plates));
            if (Math.Sqrt(plates) > across) across++;
            Towers(stands, plates, config, bed);
            for (int i = 0; i < plates; i++)
            {
                List<Stand> mine = stands.FindAll(delegate(Stand s) { return s.Plate == i; });
                made.On.Add(Plate.Listed(mine.ConvertAll(delegate(Stand s) { return s.Ink.Name; })) + (mine.Count == 0 || mine[0].Set.Material.Length == 0 ? "" : ", " + mine[0].Set.Material) + (mine.Count == 0 ? "" : ", " + string.Join(" + ", mine[0].Set.Colours.ConvertAll(delegate(int c) { return mine[0].Set.Colour(c) + " #" + c.ToString("X6"); }).ToArray())) + Apart(mine));
            }
            if (File.Exists(path)) File.Delete(path);
            StringBuilder build = new StringBuilder(), parts = new StringBuilder();
            List<string>[] on = new List<string>[plates];
            using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                Entry(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">\n <Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>\n <Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/>\n <Default Extension=\"config\" ContentType=\"text/plain\"/>\n <Default Extension=\"txt\" ContentType=\"text/plain\"/>\n</Types>");
                Entry(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">\n <Relationship Target=\"/3D/3dmodel.model\" Id=\"rel-1\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/>\n</Relationships>");
                using (StreamWriter w = new StreamWriter(zip.CreateEntry("3D/3dmodel.model", CompressionLevel.Optimal).Open(), new UTF8Encoding(false)))
                {
                    w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<model unit=\"millimeter\" xml:lang=\"en-US\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\" xmlns:BambuStudio=\"http://schemas.bambulab.com/package/2021\">\n");
                    w.Write(" <metadata name=\"Application\">" + X(string.IsNullOrEmpty(by) ? "BambuStudio-02.00.00.00" : by) + "</metadata>\n <metadata name=\"BambuStudio:3mfVersion\">1</metadata>\n <metadata name=\"Title\">" + X(Path.GetFileNameWithoutExtension(path)) + "</metadata>\n <resources>\n");
                    int id = 1, known = 100;
                    foreach (Stand s in stands)
                    {
                        Vec3 mid = s.Box.Center;
                        List<int> own = new List<int>();
                        StringBuilder inside = new StringBuilder();
                        int main = 1;
                        double most = -1;
                        foreach (KeyValuePair<int, Mesh> v in s.Ink.Volumes)
                        {
                            string m = s.Set.Material.Length == 0 ? "PLA Basic" : s.Set.Material;
                            int slot = 1 + slots.FindIndex(delegate(Slot x) { return x.Colour == v.Key && string.Equals(x.Material, m, StringComparison.OrdinalIgnoreCase); });
                            if (Math.Abs(v.Value.Volume) > most) { most = Math.Abs(v.Value.Volume); main = slot; }
                            w.Write("  <object id=\"" + id + "\" type=\"model\">\n");
                            v.Value.Bare(w, mid);
                            w.Write("  </object>\n");
                            string name = s.Ink.Volumes.Count == 1 ? s.Ink.Name : s.Ink.Name + ", " + s.Set.Colour(v.Key);
                            inside.Append("    <part id=\"").Append(id).Append("\" subtype=\"normal_part\">\n      <metadata key=\"name\" value=\"").Append(X(name)).Append("\"/>\n      <metadata key=\"matrix\" value=\"1 0 0 0 0 1 0 0 0 0 1 0 0 0 0 1\"/>\n      <metadata key=\"extruder\" value=\"").Append(slot).Append("\"/>\n    </part>\n");
                            own.Add(id++);
                        }
                        w.Write("  <object id=\"" + id + "\" type=\"model\">\n   <components>\n");
                        foreach (int o in own) w.Write("    <component objectid=\"" + o + "\" transform=\"1 0 0 0 1 0 0 0 1 0 0 0\"/>\n");
                        w.Write("   </components>\n  </object>\n");
                        double px = s.X + s.Box.Size.X / 2 + s.Plate % across * bed[0] * 1.2, py = s.Y + s.Box.Size.Y / 2 - s.Plate / across * bed[1] * 1.2;
                        build.Append("  <item objectid=\"").Append(id).Append("\" transform=\"1 0 0 0 1 0 0 0 1 ").Append(N(px)).Append(' ').Append(N(py)).Append(' ').Append(N(s.Box.Size.Z / 2)).Append("\" printable=\"1\"/>\n");
                        StringBuilder alone = new StringBuilder();
                        if (s.Ink.Own != null) foreach (KeyValuePair<string, string> k in s.Ink.Own) alone.Append("    <metadata key=\"").Append(X(k.Key)).Append("\" value=\"").Append(X(k.Value)).Append("\"/>\n");
                        parts.Append("  <object id=\"").Append(id).Append("\">\n    <metadata key=\"name\" value=\"").Append(X(s.Ink.Name)).Append("\"/>\n    <metadata key=\"extruder\" value=\"").Append(main).Append("\"/>\n").Append(alone).Append(inside).Append("  </object>\n");
                        if (on[s.Plate] == null) on[s.Plate] = new List<string>();
                        on[s.Plate].Add("    <model_instance>\n      <metadata key=\"object_id\" value=\"" + id + "\"/>\n      <metadata key=\"instance_id\" value=\"0\"/>\n      <metadata key=\"identify_id\" value=\"" + known++ + "\"/>\n    </model_instance>\n");
                        id++;
                    }
                    w.Write(" </resources>\n <build>\n" + build + " </build>\n</model>\n");
                }
                StringBuilder c = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<config>\n").Append(parts);
                for (int i = 0; i < plates; i++)
                {
                    FilamentSet set = stands.Find(delegate(Stand s) { return s.Plate == i; }).Set;
                    c.Append("  <plate>\n    <metadata key=\"plater_id\" value=\"").Append(i + 1).Append("\"/>\n    <metadata key=\"plater_name\" value=\"").Append(plates > 1 ? X(set.Label.Length > 0 ? set.Label : set.Material) : "").Append("\"/>\n    <metadata key=\"locked\" value=\"false\"/>\n");
                    if (on[i] != null) foreach (string s in on[i]) c.Append(s);
                    c.Append("  </plate>\n");
                }
                Entry(zip, "Metadata/model_settings.config", c.Append("</config>\n").ToString());
                Entry(zip, "Metadata/project_settings.config", Json.Write(config));
                List<Mesh> shown = new List<Mesh>();
                foreach (Stand s in stands)
                    foreach (KeyValuePair<int, Mesh> v in s.Ink.Volumes)
                    {
                        if (s.Set.Colours.Count > 1) { v.Value.Colors.Clear(); for (int t = 0; t < v.Value.Triangles.Count; t++) v.Value.Colors.Add(v.Key | unchecked((int)0xFF000000)); }
                        shown.Add(v.Value);
                    }
                Mesh.SaveLooks(zip, shown);
            }
        }
    }
}
