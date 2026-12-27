using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class GraphFile
    {
        const string Name = "mingent-chart";

        static uint[] table;

        static uint Crc(byte[] d, int from, int count, uint c)
        {
            if (table == null)
            {
                uint[] t = new uint[256];
                for (uint n = 0; n < 256; n++) { uint v = n; for (int k = 0; k < 8; k++) v = (v & 1) != 0 ? 0xEDB88320u ^ (v >> 1) : v >> 1; t[n] = v; }
                table = t;
            }
            for (int i = from; i < from + count; i++) c = table[(c ^ d[i]) & 255] ^ (c >> 8);
            return c;
        }

        static int Big(byte[] d, int at) { return d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]; }
        static void Put(Stream s, uint v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }

        static uint Look(byte[] png)
        {
            uint c = 0xFFFFFFFFu;
            for (int at = 8; at + 12 <= png.Length; )
            {
                int len = Big(png, at);
                if (len < 0 || at + 12 + len > png.Length) break;
                if (png[at + 4] == 'I' && png[at + 5] == 'D' && png[at + 6] == 'A' && png[at + 7] == 'T') c = Crc(png, at + 8 + len, 4, c);
                at += 12 + len;
            }
            return c;
        }

        public static byte[] With(byte[] png, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(Name + "\0\0\0\0\0" + Look(png).ToString("x8") + json), kind = Encoding.ASCII.GetBytes("iTXt");
            int first = 8 + 12 + Big(png, 8);
            using (MemoryStream m = new MemoryStream())
            {
                m.Write(png, 0, first);
                Put(m, (uint)body.Length);
                m.Write(kind, 0, 4);
                m.Write(body, 0, body.Length);
                Put(m, Crc(body, 0, body.Length, Crc(kind, 0, 4, 0xFFFFFFFFu)) ^ 0xFFFFFFFFu);
                m.Write(png, first, png.Length - first);
                return m.ToArray();
            }
        }

        public static string Spec(string path)
        {
            try
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".svg")
                {
                    if (new FileInfo(path).Length > 8000000) return null;
                    Match s = Regex.Match(File.ReadAllText(path, Encoding.UTF8), "<metadata id=\"mingent-chart\">(.*?)</metadata>", RegexOptions.Singleline);
                    return s.Success ? WebUtility.HtmlDecode(s.Groups[1].Value) : null;
                }
                if (ext != ".png") return null;
                byte[] head = new byte[8], id = Encoding.ASCII.GetBytes(Name);
                using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (f.Read(head, 0, 8) != 8 || head[1] != 'P') return null;
                    while (f.Read(head, 0, 8) == 8)
                    {
                        int len = Big(head, 0);
                        string kind = Encoding.ASCII.GetString(head, 4, 4);
                        if (len < 0 || kind == "IDAT" || kind == "IEND") return null;
                        if (kind != "iTXt" || len < id.Length + 14 || len > 6000000) { f.Seek(len + 4, SeekOrigin.Current); continue; }
                        byte[] body = new byte[len];
                        if (f.Read(body, 0, len) != len) return null;
                        f.Seek(4, SeekOrigin.Current);
                        bool ours = true;
                        for (int i = 0; i < id.Length && ours; i++) ours = body[i] == id[i];
                        if (!ours) continue;
                        string all = Encoding.UTF8.GetString(body, id.Length + 5, len - id.Length - 5);
                        return all.Length > 8 && Look(File.ReadAllBytes(path)).ToString("x8") == all.Substring(0, 8) ? all.Substring(8) : null;
                    }
                }
            }
            catch (Exception) { }
            return null;
        }

        public static string Check(string path)
        {
            string spec = Spec(path), problem;
            Graph g = spec == null ? null : Graph.Parse(spec, out problem);
            if (g == null) return null;
            List<string> told = new List<string>();
            using (Bitmap b = GraphPaint.Picture(g, 1000, 0, 0.5f, "en", told)) { }
            return GraphCheck.Report(g, told, true);
        }

        public static void Save(Graph g, string path, int width, int height, string lang, List<string> told)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            bool own = width <= 0;
            if (own) { width = 1000; height = 0; }
            if (ext == ".svg") { File.WriteAllText(path, GraphPaint.Svg(g, width, height, lang, told), new UTF8Encoding(false)); return; }
            using (Bitmap b = GraphPaint.Picture(g, width, height, own ? 2 : 1, lang, told))
            {
                if (ext == ".jpg" || ext == ".jpeg") { using (Bitmap flat = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb)) { using (Graphics q = Graphics.FromImage(flat)) q.DrawImageUnscaled(b, 0, 0); flat.Save(path, ImageFormat.Jpeg); } return; }
                if (ext == ".bmp") { b.Save(path, ImageFormat.Bmp); return; }
                using (MemoryStream m = new MemoryStream())
                {
                    if (own) b.SetResolution(192, 192);
                    b.Save(m, ImageFormat.Png);
                    File.WriteAllBytes(path, With(m.ToArray(), g.ToJson()));
                }
            }
        }
    }
}
