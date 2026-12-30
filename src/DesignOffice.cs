using System;
using System.Collections.Generic;
using System.IO;

namespace MinGent
{
    static class DesignOffice
    {
        static byte[] Picture(ToolContext ctx, string src, OfficeArt art)
        {
            byte[] had;
            if (art.Loaded.TryGetValue(src, out had)) return had;
            try
            {
                if (src.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    int at = src.IndexOf(',');
                    return at > 0 && src.IndexOf(";base64", 0, at, StringComparison.OrdinalIgnoreCase) > 0 ? Convert.FromBase64String(src.Substring(at + 1)) : null;
                }
                Uri u;
                if (!Uri.TryCreate(src, UriKind.Absolute, out u) || !u.IsFile || ctx.CheckRead(u.LocalPath) != null) return null;
                return File.ReadAllBytes(u.LocalPath);
            }
            catch (Exception) { return null; }
        }

        public static byte[] Make(ToolContext ctx, string ext, object office, OfficeArt art, string title, out string told)
        {
            bool asked = false, open = false;
            art.Picture = delegate(string src) { return Picture(ctx, src, art); };
            art.Font = delegate(OfficeFace f)
            {
                byte[] kept = WebFonts.Kept(f);
                if (kept != null) return kept;
                if (!asked) { asked = true; open = !Net.Offline && WebAccess.Allow(ctx, "Download the typeface " + f.Source + " from Google Fonts, to put it into the file") == null; }
                return open ? WebFonts.Whole(f, ctx.Ct) : null;
            };
            List<string> parts = new List<string>(), notes;
            byte[] data;
            if (ext == ".pptx")
            {
                DeckMaker made;
                data = DeckMaker.Build(office, art, title, out made);
                notes = made.Told;
                parts.Add(Many(made.Slides, "slide"));
                if (made.Charts > 0) parts.Add(Many(made.Charts, "chart") + " with " + (made.Charts == 1 ? "its" : "their") + " figures");
                if (made.Tables > 0) parts.Add(Many(made.Tables, "table"));
                if (made.Noted > 0) parts.Add("speaker notes on " + (made.Noted == made.Slides ? "every slide" : made.Noted + " of them") + " (" + Many(made.Said, "word") + ")");
            }
            else
            {
                PaperMaker made;
                data = PaperMaker.Build(office, art, title, out made);
                notes = made.Told;
                parts.Add("headings and texts as styles");
                if (made.Fields > 0) parts.Add(Many(made.Fields, "field") + " that can be filled in or ticked");
                if (made.Tables > 0) parts.Add(Many(made.Tables, "table"));
                if (made.Charts > 0) parts.Add(Many(made.Charts, "chart") + " with " + (made.Charts == 1 ? "its" : "their") + " figures");
                if (made.Photos > 0) parts.Add(Many(made.Photos, "picture"));
            }
            told = string.Join(", ", parts.ToArray()) + ", all of it to be edited in " + (ext == ".pptx" ? "PowerPoint" : "Word") + "." + (notes.Count > 0 ? " Good to know: " + string.Join("; ", notes.ToArray()) + "." : "");
            return data;
        }

        static string Many(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }
    }
}
