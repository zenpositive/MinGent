using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MinGent
{
    sealed class OfficeFace
    {
        public string Family = "", Source = "";
        public int Weight = 400, Wide = 100;
        public bool Bold, Italic, Web;
        public byte[] Data;

        public string Key { get { return Family + "|" + (Bold ? "b" : "") + (Italic ? "i" : ""); } }

        static readonly string[] Widths = { "62 ExtraCondensed", "75 Condensed", "87 SemiCondensed", "112 SemiExpanded", "125 Expanded", "150 ExtraExpanded", "200 UltraExpanded" };

        public static OfficeFace Of(string family, int weight, int wide, bool italic, bool web)
        {
            OfficeFace f = new OfficeFace { Source = family, Weight = weight, Wide = wide, Italic = italic, Web = web };
            string name = family;
            if (!web)
            {
                if (name.StartsWith("Segoe UI Variable", StringComparison.OrdinalIgnoreCase)) name = "Segoe UI";
                if (string.Equals(name, "Segoe UI", StringComparison.OrdinalIgnoreCase) && !italic)
                {
                    if (weight <= 320) name = "Segoe UI Light";
                    else if (weight < 400) name = "Segoe UI Semilight";
                    else if (weight >= 550 && weight < 660) name = "Segoe UI Semibold";
                    else if (weight >= 860) name = "Segoe UI Black";
                    else f.Bold = weight >= 660;
                }
                else f.Bold = weight >= 550;
                f.Family = name;
                return f;
            }
            if (wide != 100)
            {
                string best = null;
                int near = int.MaxValue;
                foreach (string w in Widths)
                {
                    int n = int.Parse(w.Substring(0, w.IndexOf(' '))), d = Math.Abs(n - wide);
                    if (d < near) { near = d; best = w.Substring(w.IndexOf(' ')); }
                }
                name += best;
            }
            if (weight < 150) name += " Thin";
            else if (weight < 250) name += " ExtraLight";
            else if (weight < 350) name += " Light";
            else if (weight > 450 && weight < 550) name += " Medium";
            else if (weight >= 550 && weight < 650) name += " SemiBold";
            else if (weight >= 650 && weight < 750) f.Bold = true;
            else if (weight >= 750 && weight < 850) name += " ExtraBold";
            else if (weight >= 850) name += " Black";
            f.Family = name;
            return f;
        }
    }

    static class OfficeFonts
    {
        static uint U32(byte[] d, int at) { return (uint)(d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]); }
        static int U16(byte[] d, int at) { return d[at] << 8 | d[at + 1]; }
        static void P32(byte[] d, int at, uint v) { d[at] = (byte)(v >> 24); d[at + 1] = (byte)(v >> 16); d[at + 2] = (byte)(v >> 8); d[at + 3] = (byte)v; }
        static void P16(byte[] d, int at, int v) { d[at] = (byte)(v >> 8); d[at + 1] = (byte)v; }

        static SortedDictionary<string, byte[]> Tables(byte[] ttf)
        {
            SortedDictionary<string, byte[]> t = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            if (ttf == null || ttf.Length < 12) return null;
            uint kind = U32(ttf, 0);
            if (kind != 0x00010000 && kind != 0x74727565) return null;
            int n = U16(ttf, 4);
            for (int i = 0; i < n; i++)
            {
                int r = 12 + 16 * i;
                if (r + 16 > ttf.Length) return null;
                long at = U32(ttf, r + 8), len = U32(ttf, r + 12);
                if (at + len > ttf.Length) return null;
                byte[] d = new byte[len];
                Buffer.BlockCopy(ttf, (int)at, d, 0, (int)len);
                t[Encoding.ASCII.GetString(ttf, r, 4)] = d;
            }
            foreach (string need in new[] { "head", "hhea", "hmtx", "maxp", "cmap", "glyf", "loca", "OS/2", "name" }) if (!t.ContainsKey(need)) return null;
            return t["OS/2"].Length < 78 || t["head"].Length < 54 ? null : t;
        }

        static string Told(byte[] name, int id)
        {
            int n = U16(name, 2), store = U16(name, 4);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    int r = 6 + 12 * i;
                    if (r + 12 > name.Length) break;
                    int platform = U16(name, r), len = U16(name, r + 8), at = store + U16(name, r + 10);
                    if (U16(name, r + 6) != id || at + len > name.Length || (pass == 0) != (platform == 3)) continue;
                    if (platform == 3 && U16(name, r + 4) != 0x409 && pass == 0 && n > 40) continue;
                    return platform == 1 ? Encoding.ASCII.GetString(name, at, len) : Encoding.BigEndianUnicode.GetString(name, at, len);
                }
            return "";
        }

        static byte[] Names(byte[] old, string family, string style)
        {
            string full = family + (style == "Regular" ? "" : " " + style);
            List<KeyValuePair<int, string>> l = new List<KeyValuePair<int, string>>();
            string version = Told(old, 5);
            foreach (KeyValuePair<int, string> e in new[] {
                new KeyValuePair<int, string>(0, Told(old, 0)), new KeyValuePair<int, string>(1, family), new KeyValuePair<int, string>(2, style),
                new KeyValuePair<int, string>(3, full + " " + version), new KeyValuePair<int, string>(4, full), new KeyValuePair<int, string>(5, version.Length > 0 ? version : "Version 1.0"),
                new KeyValuePair<int, string>(6, (family.Replace(" ", "") + "-" + style.Replace(" ", ""))), new KeyValuePair<int, string>(13, Told(old, 13)), new KeyValuePair<int, string>(14, Told(old, 14)) })
                if (e.Value.Length > 0) l.Add(e);
            using (MemoryStream texts = new MemoryStream())
            {
                byte[] head = new byte[6 + 12 * l.Count];
                P16(head, 2, l.Count);
                P16(head, 4, head.Length);
                for (int i = 0; i < l.Count; i++)
                {
                    byte[] s = Encoding.BigEndianUnicode.GetBytes(l[i].Value);
                    int r = 6 + 12 * i;
                    P16(head, r, 3); P16(head, r + 2, 1); P16(head, r + 4, 0x409); P16(head, r + 6, l[i].Key); P16(head, r + 8, s.Length); P16(head, r + 10, (int)texts.Length);
                    texts.Write(s, 0, s.Length);
                }
                byte[] all = new byte[head.Length + texts.Length];
                Buffer.BlockCopy(head, 0, all, 0, head.Length);
                Buffer.BlockCopy(texts.ToArray(), 0, all, head.Length, (int)texts.Length);
                return all;
            }
        }

        static uint Sum(byte[] d)
        {
            uint s = 0;
            int i = 0;
            unchecked
            {
                for (; i + 4 <= d.Length; i += 4) s += U32(d, i);
                if (i < d.Length) { byte[] rest = new byte[4]; Buffer.BlockCopy(d, i, rest, 0, d.Length - i); s += U32(rest, 0); }
            }
            return s;
        }

        public static string Style(bool bold, bool italic) { return bold && italic ? "Bold Italic" : bold ? "Bold" : italic ? "Italic" : "Regular"; }

        public static byte[] Renamed(byte[] ttf, string family, bool bold, bool italic)
        {
            SortedDictionary<string, byte[]> t = Tables(ttf);
            if (t == null) return null;
            byte[] os2 = t["OS/2"], head = t["head"];
            int may = U16(os2, 8);
            if ((may & 0x000F) == 2 || (may & 0x0200) != 0) return null;
            foreach (string gone in new[] { "DSIG", "STAT", "fvar", "gvar", "avar", "cvar", "HVAR", "VVAR", "MVAR", "meta" }) t.Remove(gone);
            t["name"] = Names(t["name"], family, Style(bold, italic));
            if (bold) P16(os2, 4, 700);
            P16(os2, 62, (U16(os2, 62) & ~0x61) | (italic ? 1 : 0) | (bold ? 0x20 : 0) | (!italic && !bold ? 0x40 : 0));
            P16(head, 44, (U16(head, 44) & ~3) | (bold ? 1 : 0) | (italic ? 2 : 0));
            P32(head, 8, 0);
            int count = t.Count, power = 1, log = 0;
            while (power * 2 <= count) { power *= 2; log++; }
            int size = 12 + 16 * count;
            foreach (byte[] d in t.Values) size += (d.Length + 3) & ~3;
            byte[] made = new byte[size];
            P32(made, 0, 0x00010000);
            P16(made, 4, count); P16(made, 6, power * 16); P16(made, 8, log); P16(made, 10, count * 16 - power * 16);
            int at = 12 + 16 * count, row = 12, headAt = 0;
            foreach (KeyValuePair<string, byte[]> e in t)
            {
                Encoding.ASCII.GetBytes(e.Key, 0, 4, made, row);
                P32(made, row + 4, Sum(e.Value)); P32(made, row + 8, (uint)at); P32(made, row + 12, (uint)e.Value.Length);
                Buffer.BlockCopy(e.Value, 0, made, at, e.Value.Length);
                if (e.Key == "head") headAt = at;
                at += (e.Value.Length + 3) & ~3;
                row += 16;
            }
            P32(made, headAt + 8, unchecked(0xB1B0AFBA - Sum(made)));
            return made;
        }

        public static byte[] Eot(byte[] ttf, string family, bool bold, bool italic)
        {
            SortedDictionary<string, byte[]> t = Tables(ttf);
            if (t == null) return null;
            byte[] os2 = t["OS/2"], head = t["head"];
            string style = Style(bold, italic), full = family + (style == "Regular" ? "" : " " + style);
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(0u);
                w.Write((uint)ttf.Length);
                w.Write(0x00020001u);
                w.Write(0u);
                w.Write(os2, 32, 10);
                w.Write((byte)1);
                w.Write((byte)(italic ? 1 : 0));
                w.Write((uint)U16(os2, 4));
                w.Write((ushort)U16(os2, 8));
                w.Write((ushort)0x504C);
                for (int i = 0; i < 4; i++) w.Write(U32(os2, 42 + 4 * i));
                bool pages = os2.Length >= 86;
                w.Write(pages ? U32(os2, 78) : 1u);
                w.Write(pages ? U32(os2, 82) : 0u);
                w.Write(U32(head, 8));
                for (int i = 0; i < 4; i++) w.Write(0u);
                w.Write((ushort)0);
                foreach (string s in new[] { family, style, Told(t["name"], 5), full })
                {
                    byte[] b = Encoding.Unicode.GetBytes(s);
                    w.Write((ushort)b.Length);
                    w.Write(b);
                    w.Write((ushort)0);
                }
                w.Write((ushort)0);
                w.Write(ttf);
                w.Flush();
                byte[] all = ms.ToArray();
                Buffer.BlockCopy(BitConverter.GetBytes((uint)all.Length), 0, all, 0, 4);
                return all;
            }
        }

        public static byte[] Bare(byte[] eot)
        {
            if (eot == null || eot.Length < 82) return null;
            uint size = BitConverter.ToUInt32(eot, 4), flags = BitConverter.ToUInt32(eot, 12);
            if (size == 0 || size > eot.Length - 80 || (flags & 4) != 0 || BitConverter.ToUInt16(eot, 34) != 0x504C) return null;
            byte[] d = new byte[size];
            Buffer.BlockCopy(eot, eot.Length - (int)size, d, 0, (int)size);
            if ((flags & 0x10000000) != 0) for (int i = 0; i < d.Length; i++) d[i] ^= 0x50;
            return Tables(d) == null ? null : d;
        }

        public static byte[] Hidden(byte[] ttf, Guid key)
        {
            byte[] d = (byte[])ttf.Clone();
            string hex = key.ToString("N");
            byte[] k = new byte[16];
            for (int i = 0; i < 16; i++) k[i] = Convert.ToByte(hex.Substring(30 - 2 * i, 2), 16);
            for (int i = 0; i < 32 && i < d.Length; i++) d[i] ^= k[i % 16];
            return d;
        }
    }
}
