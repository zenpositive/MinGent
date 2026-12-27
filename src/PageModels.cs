using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MinGent.Workspace;

namespace MinGent
{
    static class PageModels
    {
        const int Most = 60000, Side = 64;
        static readonly Regex Used = new Regex(@"<canvas\b[^>]*?\bdata-model\s*=\s*(?:""([^""]+)""|'([^']+)')[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            End = new Regex(@"</body\s*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Fill(string html, string folder, Func<string, string> allowed, List<string> made, List<string> bad)
        {
            StringBuilder add = new StringBuilder();
            HashSet<string> had = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Used.Matches(html))
            {
                string at = Uri.UnescapeDataString((m.Groups[1].Success ? m.Groups[1] : m.Groups[2]).Value.Trim());
                if (at.Length == 0 || !had.Add(at)) continue;
                string script = at.Replace('\\', '/') + ".js", full, no;
                try { full = Path.GetFullPath(Path.Combine(folder, at.Replace('/', Path.DirectorySeparatorChar))); } catch (Exception) { bad.Add(at + ": not a file name"); continue; }
                if (html.IndexOf(script, StringComparison.OrdinalIgnoreCase) < 0) add.Append("<script src=\"").Append(Uri.EscapeUriString(script)).Append("\" defer></script>\n");
                if (!File.Exists(full)) { bad.Add(at + " is not next to the page"); continue; }
                if ((no = allowed == null ? null : allowed(full)) != null) { bad.Add(at + ": " + no); continue; }
                string target = full + ".js";
                try
                {
                    if (File.Exists(target) && File.GetLastWriteTimeUtc(target) > File.GetLastWriteTimeUtc(full) && File.ReadAllText(target).StartsWith(ModelScript.Turn, StringComparison.Ordinal)) continue;
                    File.WriteAllText(target, ModelScript.Turn + Data(Path.GetFileName(full), Mesh.Load(full)), new UTF8Encoding(false));
                    made.Add(at);
                }
                catch (Exception e) { bad.Add(at + ": " + e.Message); }
            }
            if (add.Length == 0) return html;
            Match end = End.Match(html);
            return end.Success ? html.Insert(end.Index, add.ToString()) : html.TrimEnd() + "\n" + add;
        }

        public static bool Is(string file) { return file != null && Regex.IsMatch(file, @"\.(?:stl|3mf|step|stp)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }

        public static string Still(BrowserPane pane, string model, string colour, string folder, CancelToken ct, out string trouble)
        {
            string page = Path.Combine(folder, "model.html"), file = Path.Combine(folder, Path.GetFileNameWithoutExtension(model) + ".png");
            try
            {
                File.WriteAllText(Path.Combine(folder, "model.js"), ModelScript.Turn + Data("model", Mesh.Load(model)), new UTF8Encoding(false));
                File.WriteAllText(page, "<!doctype html><meta charset=\"utf-8\"><style>body{margin:0;background:#ebebed}canvas{display:block;width:1600px;height:1200px}</style><body><canvas data-model=\"model\" data-turn=\"0\" data-colour=\"" + colour + "\"></canvas><script src=\"model.js\"></script>", new UTF8Encoding(false));
            }
            catch (Exception e) { trouble = "the model can't be read: " + e.Message; return null; }
            object found;
            Bitmap shot;
            trouble = pane.Work(page, 1600, 1200, "new Promise(r=>setTimeout(()=>r(1),900))", true, ct, out found, out shot);
            if (trouble == null && shot == null) trouble = "the model could not be pictured";
            if (trouble != null) return null;
            using (shot) shot.Save(file, ImageFormat.Png);
            return file;
        }

        static Vec3 Up(Vec3 v) { return new Vec3(v.X, v.Z, -v.Y); }

        internal static string Data(string name, Mesh mesh)
        {
            if (mesh.Triangles.Count == 0) throw new InvalidDataException("there is no body in this file");
            List<Vec3> points = mesh.Vertices.ConvertAll<Vec3>(Up);
            List<int[]> faces = new List<int[]>(mesh.Triangles);
            List<int> colours = new List<int>(mesh.Colors);
            while (colours.Count < faces.Count) colours.Add(0);
            Vec3 lo, hi;
            Bounds(points, faces, out lo, out hi);
            double wide = Math.Max(hi.X - lo.X, Math.Max(hi.Y - lo.Y, hi.Z - lo.Z));
            for (double cell = wide / 420; faces.Count > Most && cell < wide / 20; cell *= 1.3) Fewer(ref points, ref faces, ref colours, cell);
            Vec3[] flat = new Vec3[faces.Count];
            List<int>[] around = new List<int>[points.Count];
            for (int i = 0; i < faces.Count; i++)
            {
                int[] f = faces[i];
                flat[i] = (points[f[1]] - points[f[0]]).Cross(points[f[2]] - points[f[0]]);
                foreach (int v in f) (around[v] ?? (around[v] = new List<int>())).Add(i);
            }
            Vec3 size = new Vec3(Math.Max(1e-9, hi.X - lo.X), Math.Max(1e-9, hi.Y - lo.Y), Math.Max(1e-9, hi.Z - lo.Z));
            MemoryStream verts = new MemoryStream();
            List<int> index = new List<int>(faces.Count * 3);
            Dictionary<long, int> known = new Dictionary<long, int>(MinGent.Workspace.LongKeys.Mixed);
            int count = 0;
            for (int i = 0; i < faces.Count; i++)
            {
                double own = flat[i].Length;
                if (own < 1e-14) continue;
                foreach (int v in faces[i])
                {
                    Vec3 n = new Vec3(0, 0, 0);
                    foreach (int k in around[v]) { double l = flat[k].Length; if (l > 1e-14 && flat[k].Dot(flat[i]) > .78 * l * own) n = n + flat[k]; }
                    double len = n.Length;
                    n = len < 1e-14 ? flat[i] * (1 / own) : n * (1 / len);
                    int nx = (int)Math.Round(n.X * 127), ny = (int)Math.Round(n.Y * 127), nz = (int)Math.Round(n.Z * 127), c = colours[i];
                    long key = ((long)v << 32) ^ ((long)(nx + 128) << 16) ^ ((long)(ny + 128) << 8) ^ (nz + 128) ^ ((long)c * 2654435761L << 8);
                    int at;
                    if (!known.TryGetValue(key, out at))
                    {
                        known[key] = at = count++;
                        Short(verts, (points[v].X - lo.X) / size.X); Short(verts, (points[v].Y - lo.Y) / size.Y); Short(verts, (points[v].Z - lo.Z) / size.Z); Short(verts, 0);
                        verts.WriteByte(unchecked((byte)(sbyte)nx)); verts.WriteByte(unchecked((byte)(sbyte)ny)); verts.WriteByte(unchecked((byte)(sbyte)nz)); verts.WriteByte(0);
                        verts.WriteByte((byte)(c >> 16)); verts.WriteByte((byte)(c >> 8)); verts.WriteByte((byte)c); verts.WriteByte((byte)(c == 0 ? 0 : 255));
                    }
                    index.Add(at);
                }
            }
            bool big = count > 65535;
            byte[] list = new byte[index.Count * (big ? 4 : 2)];
            for (int i = 0; i < index.Count; i++) { byte[] b = big ? BitConverter.GetBytes(index[i]) : BitConverter.GetBytes((ushort)index[i]); Buffer.BlockCopy(b, 0, list, i * b.Length, b.Length); }
            double edge = wide * .3, left = lo.X - edge, near = lo.Z - edge, w = size.X + edge * 2, d = size.Z + edge * 2;
            return "Model3d(" + Json.Write(name) + ",{lo:" + Three(lo) + ",size:" + Three(size) + (big ? ",wide:1" : "") + ",at:[" + N(left) + "," + N(near) + "," + N(w) + "," + N(d) + "],s:\"" + Convert.ToBase64String(Shadow(points, faces, lo.Y, left, near, w, d, wide)) + "\",v:\"" + Convert.ToBase64String(verts.ToArray()) + "\",i:\"" + Convert.ToBase64String(list) + "\"});\n";
        }

        static string N(double v) { return Math.Round(v, 5).ToString("R", CultureInfo.InvariantCulture); }
        static string Three(Vec3 v) { return "[" + N(v.X) + "," + N(v.Y) + "," + N(v.Z) + "]"; }

        static void Short(Stream s, double v)
        {
            int k = (int)Math.Round(Math.Max(0, Math.Min(1, v)) * 65535);
            s.WriteByte((byte)k);
            s.WriteByte((byte)(k >> 8));
        }

        static void Bounds(List<Vec3> points, List<int[]> faces, out Vec3 lo, out Vec3 hi)
        {
            double a = double.MaxValue, b = a, c = a, x = double.MinValue, y = x, z = x;
            foreach (int[] f in faces) foreach (int i in f) { Vec3 p = points[i]; a = Math.Min(a, p.X); b = Math.Min(b, p.Y); c = Math.Min(c, p.Z); x = Math.Max(x, p.X); y = Math.Max(y, p.Y); z = Math.Max(z, p.Z); }
            lo = new Vec3(a, b, c);
            hi = new Vec3(x, y, z);
        }

        static void Fewer(ref List<Vec3> points, ref List<int[]> faces, ref List<int> colours, double cell)
        {
            Vec3[] sum = new Vec3[points.Count];
            double[] all = new double[points.Count];
            foreach (int[] f in faces)
            {
                Vec3 n = (points[f[1]] - points[f[0]]).Cross(points[f[2]] - points[f[0]]);
                double l = n.Length;
                foreach (int v in f) { sum[v] = sum[v] + n; all[v] += l; }
            }
            Dictionary<string, int> best = new Dictionary<string, int>();
            string[] home = new string[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                if (all[i] <= 0) continue;
                Vec3 p = points[i];
                string k = home[i] = (long)Math.Floor(p.X / cell) + "," + (long)Math.Floor(p.Y / cell) + "," + (long)Math.Floor(p.Z / cell);
                int b;
                if (!best.TryGetValue(k, out b) || sum[i].Length / all[i] < sum[b].Length / all[b] - .02) best[k] = i;
            }
            Dictionary<int, int> now = new Dictionary<int, int>();
            List<Vec3> kept = new List<Vec3>();
            List<int[]> left = new List<int[]>();
            List<int> tints = new List<int>();
            for (int i = 0; i < faces.Count; i++)
            {
                int[] t = new int[3];
                for (int j = 0; j < 3; j++)
                {
                    int b = best[home[faces[i][j]]], at;
                    if (!now.TryGetValue(b, out at)) { now[b] = at = kept.Count; kept.Add(points[b]); }
                    t[j] = at;
                }
                if (t[0] == t[1] || t[1] == t[2] || t[0] == t[2]) continue;
                left.Add(t);
                tints.Add(colours[i]);
            }
            points = kept;
            faces = left;
            colours = tints;
        }

        static byte[] Shadow(List<Vec3> points, List<int[]> faces, double floor, double left, double near, double w, double d, double wide)
        {
            double[] map = new double[Side * Side];
            foreach (int[] f in faces)
            {
                Vec3 a = points[f[0]], b = points[f[1]], c = points[f[2]];
                double ax = (a.X - left) / w * Side, ay = (a.Z - near) / d * Side, bx = (b.X - left) / w * Side, by = (b.Z - near) / d * Side, cx = (c.X - left) / w * Side, cy = (c.Z - near) / d * Side;
                double close = Math.Exp(-(Math.Min(a.Y, Math.Min(b.Y, c.Y)) - floor) / (wide * .22)), area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                int x0 = Math.Max(0, (int)Math.Min(ax, Math.Min(bx, cx))), x1 = Math.Min(Side - 1, (int)Math.Max(ax, Math.Max(bx, cx))), y0 = Math.Max(0, (int)Math.Min(ay, Math.Min(by, cy))), y1 = Math.Min(Side - 1, (int)Math.Max(ay, Math.Max(by, cy)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        if (map[y * Side + x] >= close) continue;
                        double px = x + .5, py = y + .5, u = (bx - ax) * (py - ay) - (by - ay) * (px - ax), v = (cx - bx) * (py - by) - (cy - by) * (px - bx), t = (ax - cx) * (py - cy) - (ay - cy) * (px - cx);
                        if (x0 == x1 && y0 == y1 || (area > 0 ? u >= 0 && v >= 0 && t >= 0 : u <= 0 && v <= 0 && t <= 0)) map[y * Side + x] = close;
                    }
            }
            for (int pass = 0; pass < 3; pass++)
                foreach (bool across in new[] { true, false })
                {
                    double[] to = new double[map.Length];
                    for (int y = 0; y < Side; y++)
                        for (int x = 0; x < Side; x++)
                        {
                            double s = 0;
                            for (int k = -2; k <= 2; k++) { int q = across ? x + k : x, r = across ? y : y + k; if (q >= 0 && r >= 0 && q < Side && r < Side) s += map[r * Side + q]; }
                            to[y * Side + x] = s / 5;
                        }
                    map = to;
                }
            byte[] o = new byte[map.Length];
            for (int i = 0; i < o.Length; i++) { int x = i % Side, y = i / Side; o[i] = x == 0 || y == 0 || x == Side - 1 || y == Side - 1 ? (byte)0 : (byte)Math.Round(Math.Min(1, map[i]) * 255); }
            return o;
        }
    }
}
