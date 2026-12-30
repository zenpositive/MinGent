using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MinGent.Workspace;

namespace MinGent
{
    class ImageTool : FileJobTool
    {
        const int Many = 400;

        public override string Name { get { return "image"; } }
        public override string Description { get { return "Look at, edit, repair or convert pictures, or read their text: light and colour, cutting out people and things with hair, new backgrounds with real shadows, taking things out, enlarging, scanning a photographed page into a clean picture or PDF, marking up screenshots, covering private details, crop, text, icon sets. For anything beyond a plain crop, resize or conversion send brief first: it returns how good retouchers go about it and every change there is. Without changes and output it shows the picture and measures it (light, colour cast, tilt, noise, sharpness, faces); a whole folder comes as one numbered sheet. changes run in order, like [\"straighten\", \"auto\", \"on background: exposure -0.4\", \"remove 62% 40% 12% 50%\", \"crop 4:5\"]; places are X Y WIDTH HEIGHT in pixels or percent. The plain ones: resize W H, fit W H, cover W H, crop X Y W H, rotate DEG, flip h|v, trim, pad PX COLOR, grayscale, cutout, background COLOR, text X Y SIZE COLOR TEXT, paste FILE X Y. The output's extension picks the format (.png .jpg .webp .pdf .ico .bmp .gif .tif .heic .jxl); it also reads AVIF and camera RAW."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> ops = P("array", "The changes, in order");
                ops["items"] = Json.O("type", "string");
                Dictionary<string, object> icons = P("array", "For .ico output: the icon sizes (default 16, 24, 32, 48, 64, 128, 256)");
                icons["items"] = Json.O("type", "integer");
                Dictionary<string, object> more = P("array", "Instead of path, for several pictures that get the same changes or become one PDF");
                more["items"] = Json.O("type", "string");
                return Obj("path", P("string", "The picture, several with a pattern (photos\\*.jpg), one out of a recording (clip.mp4@0:12.5), or new:WIDTHxHEIGHT:COLOR for a blank one"), false,
                           "paths", more, false,
                           "brief", P("string", "What the picture is for and what should become of it, in a sentence"), false,
                           "changes", ops, false,
                           "output", P("string", "For several pictures a folder, or folder\\*.webp, or one .pdf. Leave out to only look"), false,
                           "quality", P("integer", "1-100 (default 90)"), false,
                           "max_kb", P("integer", "Quality first, then size gives way"), false,
                           "keep_location", P("boolean", "Keep the place a photo was taken in the file"), false,
                           "icon_sizes", icons, false,
                           "icon_set", P("string", "A square picture as all icon files an app or site needs: windows, web, iphone, android, mac, or several with commas"), false,
                           "read_text", P("boolean", "With Windows text recognition"), false,
                           "text", P("string", "For the PDF of a scan: what is written on it, line by line, if you read it better than Windows does, so that it can be searched. Two spaces between columns, --- between pages"), false,
                           "language", P("string", "Text recognition: like en or fi"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            List<string> all = Strings(a, "paths");
            string p = ReadFileTool.Short(S(a, "path"));
            if (all.Count > 0) p = all.Count == 1 ? ReadFileTool.Short(all[0]) : all.Count + " pictures";
            else if (string.IsNullOrEmpty(p) || p == ".") return "Think about how to edit the picture";
            if (B(a, "read_text", false) && string.IsNullOrEmpty(S(a, "output"))) return "Read the text in " + p;
            if (!string.IsNullOrEmpty(S(a, "icon_set"))) return "Make icons from " + p;
            List<string> ops = Strings(a, "changes");
            if (ops.Count == 0) return string.IsNullOrEmpty(S(a, "output")) ? "Look at " + p : "Convert " + p;
            foreach (string o in ops)
            {
                string w = o.Trim().ToLowerInvariant();
                if (w.StartsWith("remove", StringComparison.Ordinal)) return "Take something out of " + p;
                if (w.StartsWith("scan", StringComparison.Ordinal)) return "Scan " + p;
                if (w.StartsWith("hide", StringComparison.Ordinal)) return "Cover private details in " + p;
                if (w.StartsWith("background", StringComparison.Ordinal) || w.StartsWith("onto", StringComparison.Ordinal)) return "Give " + p + " a new background";
                if (w.StartsWith("cutout", StringComparison.Ordinal)) return "Cut the subject out of " + p;
                if (w.StartsWith("enlarge", StringComparison.Ordinal)) return "Enlarge " + p;
                if (w.StartsWith("arrow", StringComparison.Ordinal) || w.StartsWith("number", StringComparison.Ordinal)) return "Mark up " + p;
            }
            return "Edit " + p;
        }

        static bool IsPicture(string f)
        {
            string e = (Path.GetExtension(f) ?? "").ToLowerInvariant();
            return Array.IndexOf(Picture.Readable(), e) >= 0 && e != ".ico";
        }

        static int Natural(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int s = i, t = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string x = a.Substring(s, i - s).TrimStart('0'), y = b.Substring(t, j - t).TrimStart('0');
                    if (x.Length != y.Length) return x.Length - y.Length;
                    int c = string.CompareOrdinal(x, y);
                    if (c != 0) return c;
                    continue;
                }
                int d = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j]));
                if (d != 0) return d;
                i++;
                j++;
            }
            return a.Length - i - (b.Length - j);
        }

        static string Deeper(string dir, string mask)
        {
            List<string> l = new List<string>();
            int more = 0;
            try
            {
                foreach (string d in Directory.GetDirectories(dir))
                {
                    int n = 0;
                    try { foreach (string f in Directory.GetFiles(d, mask)) if (IsPicture(f)) n++; }
                    catch (Exception e) { if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw; }
                    if (n == 0) continue;
                    if (l.Count < 12) l.Add(Path.GetFileName(d) + " (" + n + ")"); else more++;
                }
            }
            catch (Exception e) { if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw; }
            return l.Count == 0 ? "" : ". Its folders have some: " + string.Join(", ", l.ToArray()) + (more > 0 ? " and " + more + " more" : "");
        }

        static List<string> Gather(ToolContext ctx, Dictionary<string, object> a, out ToolOutcome fail)
        {
            fail = null;
            List<string> asked = Strings(a, "paths"), all = new List<string>();
            if (asked.Count == 0) asked = Strings(a, "path");
            foreach (string s in asked)
            {
                string p = s.Trim().Trim('"');
                string err, tail = Path.GetFileName(p.Replace('/', '\\').Substring(p.Replace('/', '\\').LastIndexOf('\\') + 1));
                bool pattern = tail.IndexOf('*') >= 0 || tail.IndexOf('?') >= 0;
                string dir = pattern ? p.Substring(0, p.Length - tail.Length) : p, full = AgentPaths.Resolve(dir.Length == 0 ? "." : dir, ctx.Workspace, out err);
                if (full != null && Directory.Exists(full))
                {
                    string deny = ctx.CheckRead(full);
                    if (deny != null) { fail = ToolOutcome.Fail(deny); fail.Denied = true; return null; }
                    List<string> found = new List<string>();
                    foreach (string f in Directory.GetFiles(full, pattern ? tail : "*")) if (IsPicture(f)) found.Add(f);
                    found.Sort(delegate(string x, string y) { return Natural(Path.GetFileName(x), Path.GetFileName(y)); });
                    if (found.Count == 0) { fail = ToolOutcome.Fail("no picture found in " + full + (pattern ? " for " + tail : "") + Deeper(full, pattern ? tail : "*")); return null; }
                    all.AddRange(found);
                    continue;
                }
                if (pattern) { fail = ToolOutcome.Fail("folder not found: " + (full ?? dir)); return null; }
                string one = Input(ctx, p, out fail);
                if (one == null) return null;
                all.Add(one);
            }
            return all;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string path = (S(a, "path") ?? "").Trim(), brief = (S(a, "brief") ?? "").Trim(), output = (S(a, "output") ?? "").Trim(), set = (S(a, "icon_set") ?? "").Trim();
            List<string> ops = Strings(a, "changes");
            bool read = B(a, "read_text", false), none = path.Length == 0 && Strings(a, "paths").Count == 0;
            string guide = brief.Length == 0 ? "" : PhotoGuide.For(ctx) + "\n\n";
            if (none) return brief.Length > 0 ? ToolOutcome.Ok(guide.TrimEnd(), "Read the guide for pictures") : ToolOutcome.Fail("path is required");
            ToolOutcome fail;
            Match shot = Regex.Match(path, @"^(.+\.(?:mp4|mov|m4v|mkv|webm|avi|wmv|mpg|mpeg|mts|m2ts|3gp))(?:\s*(?:@|#t=|\sat\s)\s*([\d:.]+)\s*s?)?$", RegexOptions.IgnoreCase);
            if (shot.Success && path.IndexOf('*') < 0)
            {
                double at;
                if (!shot.Groups[2].Success || !VideoFrames.TryTime(shot.Groups[2].Value, out at)) return ToolOutcome.Fail(Path.GetFileName(shot.Groups[1].Value) + " is a recording. One picture of it is path recording.mp4@0:12.5; the whole recording is for edit_media");
                string video = Input(ctx, shot.Groups[1].Value, out fail), wrong;
                if (video == null) return fail;
                string frame = EditMediaTool.Picked(video, at, ctx.Ct, out wrong);
                if (frame == null) return ToolOutcome.Fail(wrong);
                Dictionary<string, object> one = new Dictionary<string, object>(a);
                one["path"] = frame;
                ToolOutcome r = Run(ctx, one);
                if (!r.Error) r.Text = "The picture at " + MediaSheet.Stamp(at) + " of " + Path.GetFileName(video) + ". " + r.Text;
                r.Untrusted |= AgentPaths.Foreign(video);
                return r;
            }
            Match blank = Regex.Match(path, @"^new:(\d+)x(\d+)(?::(.+))?$", RegexOptions.IgnoreCase);
            List<string> files = blank.Success ? new List<string> { null } : Gather(ctx, a, out fail);
            fail = null;
            if (files == null) { Gather(ctx, a, out fail); return fail ?? ToolOutcome.Fail("path is required"); }
            if (files.Count > Many) return ToolOutcome.Fail(files.Count + " pictures are too many for one go; at most " + Many + ". Take a part of them with a pattern.");
            ToolOutcome o;
            if (set.Length > 0) o = Icons(ctx, a, files, ops, output, set);
            else if (files.Count > 1 && ops.Count == 0 && output.Length == 0) o = Overview(ctx, files, read, S(a, "language"));
            else if (files.Count > 1 || output.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) o = Several(ctx, a, files, ops, output, read);
            else o = One(ctx, a, files[0], blank, ops, output, read);
            if (guide.Length > 0 && !o.Error) o.Text = guide + o.Text;
            return o;
        }

        static Studio Open(ToolContext ctx, Picture pic, string input)
        {
            return new Studio(pic, delegate(string name)
            {
                ToolOutcome no;
                string full = Input(ctx, name, out no);
                if (full == null) throw new StudioProblem(no.Text.Replace("Error: ", ""));
                return full;
            }, delegate(string s) { if (ctx.Ui != null) ctx.Ui.Phase(s); }, ctx.Ct);
        }

        static string Do(Studio s, List<string> ops, out int done)
        {
            done = 0;
            foreach (string op in ops)
            {
                s.Coming = ops.GetRange(done + 1, ops.Count - done - 1);
                string err = s.Do(op);
                if (err != null) return "\"" + op + "\": " + err;
                done++;
            }
            return null;
        }

        ToolOutcome One(ToolContext ctx, Dictionary<string, object> a, string input, Match blank, List<string> ops, string output, bool read)
        {
            Picture pic;
            List<PropertyItem> meta = null;
            string place = null;
            ToolOutcome fail;
            try
            {
                if (input == null) pic = Picture.New(int.Parse(blank.Groups[1].Value), int.Parse(blank.Groups[2].Value), blank.Groups[3].Success ? blank.Groups[3].Value : "transparent");
                else { pic = Picture.Load(input); meta = Facts.Of(input, B(a, "keep_location", false), out place); }
            }
            catch (Exception e) { return ToolOutcome.Fail("could not open the picture: " + Problem(e)); }
            StringBuilder sb = new StringBuilder();
            ToolOutcome o = ToolOutcome.Ok("", "");
            bool photo = false, icon = false;
            ImageData first = null;
            using (Studio s = Open(ctx, pic, input))
            {
                if (ops.Count > 0 && ctx.Cfg.Vision && input != null) first = Shown(pic.Bitmap, 1200);
                int n;
                string err = Do(s, ops, out n);
                if (ctx.Ui != null) ctx.Ui.Phase("");
                if (err != null) return ToolOutcome.Fail(err + (n > 0 ? " (the " + n + (n == 1 ? " change" : " changes") + " before it worked; nothing was saved)" : ""));
                using (Picture made = new Picture(s.Finish()))
                {
                    made.Meta = meta;
                    if (read)
                    {
                        try
                        {
                            List<OcrLine> lines = Ocr.Lines(made, S(a, "language"));
                            sb.Append(lines.Count == 0 ? "(Windows found no text)\n" : "Text in the picture:\n").Append(Ocr.Text(lines));
                            o.Untrusted = true;
                        }
                        catch (Exception e) { sb.Append("Text recognition failed: ").Append(Problem(e)).Append('\n'); }
                    }
                    if (output.Length > 0)
                    {
                        string target = output;
                        if (input != null && (output.EndsWith("\\", StringComparison.Ordinal) || output.EndsWith("/", StringComparison.Ordinal) || Path.GetExtension(output).Length == 0)) target = Path.Combine(output, Path.GetFileName(input));
                        string full = Output(ctx, target, null, out fail);
                        if (full == null) return fail;
                        string note;
                        long bytes;
                        try { bytes = Save(ctx, made, full, a, out note); }
                        catch (Exception e) { return ToolOutcome.Fail("could not save " + Path.GetFileName(full) + ": " + Problem(e)); }
                        icon = full.EndsWith(".ico", StringComparison.OrdinalIgnoreCase);
                        string head = "Saved " + Rel(ctx, full) + " (" + (icon ? "with " + string.Join(", ", (Strings(a, "icon_sizes").Count > 0 ? Strings(a, "icon_sizes") : new List<string>(IconSheet.Usual)).ToArray()) : made.Width + "x" + made.Height) + " pixels, " + Size(bytes) + (n > 0 ? ", after " + n + (n == 1 ? " change" : " changes") : "") + ").\n" + note;
                        sb.Insert(0, head);
                        o.Paths = new List<string> { full };
                        if (input != null && ctx.Changes.IsPart(input)) ctx.Changes.Part(full, true);
                        if (input != null && n > 0) ctx.Session.MadeFrom(full, input);
                        o.Summary = "Saved " + Path.GetFileName(full);
                        if (place != null && !B(a, "keep_location", false) && Regex.IsMatch(full, @"\.jpe?g$", RegexOptions.IgnoreCase)) sb.Append("The original holds the place where it was taken; the new file doesn't.\n");
                    }
                    else
                    {
                        sb.Insert(0, (input != null ? Rel(ctx, input) + ": " : "") + made.Info() + (n > 0 ? " after the changes (not saved: give output to save)" : "") + ".\n");
                        o.Summary = read ? "Read the text" : "Looked at the picture";
                    }
                    foreach (string t in s.Told) sb.Append(t).Append('\n');
                    if (!read) { string measured = Measured(made, input, n > 0, s, out photo); if (measured.Length > 0) sb.Append(measured).Append('\n'); }
                    if (ctx.Cfg.Vision && !read)
                    {
                        o.Images = new List<ImageData>();
                        try
                        {
                            if (icon)
                            {
                                string busy;
                                using (Bitmap sheet = IconSheet.Of(made, out busy)) o.Images.Add(ImageTools.Encode(sheet, 1568));
                                sb.Append("The picture shows it on a light and a dark taskbar at 256, 48, 32 and 16 pixels, the small ones also enlarged. Judge it by 16 and 32.").Append(busy).Append('\n');
                            }
                            else using (Bitmap flat = made.OnChecks())
                            {
                                o.Images.Add(ImageTools.Encode(flat, 1568));
                                ImageData close = Closer(flat, s.Look);
                                if (close != null) { o.Images.Add(close); sb.Append("The second picture shows ").Append(s.Look.Count == 1 ? "the place that was worked on" : "the places that were worked on").Append(" closer. Look for edges, rims, smears and leftovers there.\n"); }
                            }
                        }
                        catch (Exception) { }
                    }
                    if (output.Length > 0 && photo && (s.Retouched || s.Styled) && first != null && o.Images != null && o.Images.Count > 0 && PhotoGuide.Known(ctx) && SecondLook.Able(ctx))
                    {
                        string root = input == null ? null : ctx.Session.OriginalOf(input), of = "photo:" + (root ?? input ?? output).ToLowerInvariant();
                        if (root != null && File.Exists(root)) try { using (Picture was = Picture.Load(root)) using (Bitmap flat = was.OnChecks()) first = ImageTools.Encode(flat, 1200); } catch (Exception) { }
                        string size = s.Before.IsEmpty ? "" : " The photo had only " + s.Before.Width + "x" + s.Before.Height + " pixels and was enlarged, so fine things far away can't be sharp; don't ask for that.";
                        bool one = ctx.Session.Nudged.Add(of), two = !one && ctx.Session.Nudged.Add(of + " again");
                        List<ImageData> see = new List<ImageData> { first };
                        see.AddRange(o.Images);
                        if (one || two) sb.Append(SecondLook.See(ctx, of, "the picture", PhotoGuide.Who, PhotoGuide.Ask + (two ? PhotoGuide.Last : ""), "The changes: " + string.Join("; ", ops.ToArray()) + "." + size, see, null));
                        else sb.Append("This is the third version. Take the best of them and stop, unless something in it is plainly broken; tell the user what the photo doesn't allow.");
                    }
                    else if (output.Length > 0 && s.Drew && !s.Retouched && ops.Exists(delegate(string x) { return Regex.IsMatch(x, @"^\s*(text|paste)\b", RegexOptions.IgnoreCase); })) sb.Append(DesignGuide.Nudge(ctx, "picture").TrimStart('\n'));
                    if (output.Length > 0 && !icon && ctx.Cfg.BrowserAllowed && ctx.Session != null && Titled(ops, made.Height) && ctx.Session.Nudged.Add("title")) sb.Append(sb.Length > 0 && sb[sb.Length - 1] != '\n' ? "\n" : "").Append("The words are plain type laid over the photo, good for a caption or a date. A cover, poster, thumbnail or post that people should remember is designed: design with headline (these words), picture (the file without words), format ").Append(made.Width + "x" + made.Height).Append(" and path (like cover.html) sets the words into the picture in several layouts, then save_as makes the file. Do that now, unless the user asked for exactly this.");
                }
            }
            o.Text = sb.ToString().TrimEnd();
            GC.Collect(2, GCCollectionMode.Optimized);
            return o;
        }

        static bool Titled(List<string> ops, int high)
        {
            foreach (string op in ops)
            {
                Match m = Regex.Match(op, @"^\s*text\s+\S+\s+\S+\s+(\d+(?:\.\d+)?)(%?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (m.Success && double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * (m.Groups[2].Length > 0 ? high / 100.0 : 1) > high * 0.05) return true;
            }
            return false;
        }

        static string Size(long bytes) { return bytes < 1000000 ? Math.Max(1, bytes / 1000).ToString(CultureInfo.InvariantCulture) + " KB" : (bytes / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + " MB"; }

        static string Measured(Picture p, string input, bool changed, Studio s, out bool photo)
        {
            photo = false;
            StringBuilder sb = new StringBuilder();
            try
            {
                if (p.Width < 60 || p.Height < 60 || (long)p.Width * p.Height > 70000000L) return "";
                photo = Facts.IsPhoto(p.Bitmap);
                if (!photo) return "";
                Photo f = Photo.From(p.Bitmap);
                Judge j = Judge.Of(f, null);
                if (!changed)
                {
                    if (input != null) { string when = Facts.Told(input); if (when.Length > 0) sb.Append(when).Append('\n'); }
                    sb.Append(j.Words(true));
                    double sure, tilt = Judge.Tilt(f, out sure);
                    if (p.Pixel(0, 0).A > 200 && p.Pixel(p.Width - 1, p.Height - 1).A > 200 && sure > 0.1 && Math.Abs(tilt) > 0.35 && Math.Abs(tilt) < 9) sb.Append(" Lines in it lean ").Append(Math.Abs(tilt).ToString("0.0", CultureInfo.InvariantCulture)).Append(tilt > 0 ? " degrees clockwise" : " degrees anticlockwise").Append("; if they should be level or upright, straighten.");
                    List<double[]> faces = Faces.In(p.Bitmap);
                    if (faces.Count > 0)
                    {
                        sb.Append(faces.Count == 1 ? " One face at " : " " + faces.Count + " faces at ");
                        for (int i = 0; i < Math.Min(6, faces.Count); i++) sb.Append(i > 0 ? ", " : "").Append(string.Join(" ", Array.ConvertAll(faces[i], delegate(double v) { return Math.Round(v * 100).ToString(CultureInfo.InvariantCulture) + "%"; })));
                        sb.Append('.');
                    }
                }
                else if (s.Styled || s.Retouched)
                {
                    string w = j.Words(false);
                    sb.Append("Now measured: ").Append(w);
                }
            }
            catch (Exception) { }
            return sb.ToString();
        }

        static ImageData Shown(Bitmap b, int most)
        {
            try { using (Picture p = new Picture((Bitmap)b.Clone())) using (Bitmap flat = p.OnChecks()) return ImageTools.Encode(flat, most); }
            catch (Exception) { return null; }
        }

        static ImageData Closer(Bitmap b, List<double[]> places)
        {
            if (places.Count == 0) return null;
            List<Rectangle> cuts = new List<Rectangle>();
            for (int i = Math.Max(0, places.Count - 3); i < places.Count; i++)
            {
                double[] q = places[i];
                double x = q[0] * b.Width / 100, y = q[1] * b.Height / 100, w = q[2] * b.Width / 100, h = q[3] * b.Height / 100, pad = Math.Max(24, Math.Max(w, h) * 0.18);
                Rectangle r = Rectangle.Intersect(Rectangle.FromLTRB((int)(x - pad), (int)(y - pad), (int)(x + w + pad), (int)(y + h + pad)), new Rectangle(0, 0, b.Width, b.Height));
                if (r.Width < 8 || r.Height < 8 || r.Width * (double)r.Height > 0.7 * b.Width * b.Height && Math.Max(b.Width, b.Height) <= 1568) continue;
                if (r.Width * (double)r.Height > 0.7 * b.Width * b.Height) r = new Rectangle(r.X + r.Width / 5, r.Y, r.Width * 3 / 5, r.Height / 2);
                cuts.Add(r);
            }
            if (cuts.Count == 0) return null;
            int high = cuts.Count == 1 ? 900 : 640, wide = 0;
            List<Size> sizes = new List<Size>();
            foreach (Rectangle r in cuts) { double k = Math.Min(3, Math.Min((double)high / r.Height, (cuts.Count == 1 ? 1400.0 : 760.0) / r.Width)); Size z = new Size(Math.Max(1, (int)(r.Width * k)), Math.Max(1, (int)(r.Height * k))); sizes.Add(z); wide += z.Width + 8; }
            int tall = 0;
            foreach (Size z in sizes) tall = Math.Max(tall, z.Height);
            using (Bitmap o = new Bitmap(wide - 8, tall, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(o))
                {
                    g.Clear(Color.FromArgb(120, 120, 120));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    int x = 0;
                    for (int i = 0; i < cuts.Count; i++) { g.DrawImage(b, new Rectangle(x, 0, sizes[i].Width, sizes[i].Height), cuts[i], GraphicsUnit.Pixel); x += sizes[i].Width + 8; }
                }
                return ImageTools.Encode(o, 1568);
            }
        }

        static byte[] Coded(ToolContext ctx, Picture p, string ext, int quality)
        {
            if (ext == ".webp") return WebPicture.Encode(ctx, p, quality < 1 ? 86 : quality);
            return p.Encode(ext, quality);
        }

        static long Save(ToolContext ctx, Picture p, string full, Dictionary<string, object> a, out string note)
        {
            note = "";
            string ext = Path.GetExtension(full).ToLowerInvariant();
            int quality = Math.Max(0, Math.Min(100, I(a, "quality", 0))), most = I(a, "max_kb", 0);
            List<string> sizes = Strings(a, "icon_sizes");
            byte[] data = ext == ".ico" && sizes.Count > 0 ? p.IconBytes(sizes.ConvertAll(delegate(string s) { int v; return int.TryParse(s, out v) ? v : 0; }).ToArray()) : Coded(ctx, p, ext, quality);
            if (most > 0 && data.Length > most * 1000L)
            {
                bool lossy = ext == ".jpg" || ext == ".jpeg" || ext == ".webp" || ext == ".heic" || ext == ".avif" || ext == ".jxl";
                int q = quality < 1 ? 90 : quality;
                double k = 1;
                Picture less = null;
                try
                {
                    for (int round = 0; round < 40 && data.Length > most * 1000L; round++)
                    {
                        if (lossy && q > 62) q -= q > 80 ? 4 : 6;
                        else
                        {
                            k *= Math.Max(0.6, Math.Min(0.93, Math.Sqrt(most * 1000.0 / data.Length)));
                            if (less != null) less.Dispose();
                            using (Studio s = new Studio(p.Clone(), delegate(string n) { return n; }, null, ctx.Ct)) { s.Do("scale " + k.ToString("0.0000", CultureInfo.InvariantCulture)); less = new Picture(s.Finish()); }
                            less.Meta = p.Meta;
                            q = Math.Max(q, 74);
                        }
                        data = Coded(ctx, less ?? p, ext, q);
                    }
                    note = "To stay under " + most + " KB it was saved" + (lossy ? " with quality " + q : "") + (less != null ? (lossy ? " and" : "") + " at " + less.Width + "x" + less.Height + " pixels" : "") + (data.Length > most * 1000L ? ", and it is still bigger" : "") + ".\n";
                }
                finally { if (less != null) less.Dispose(); }
            }
            File.WriteAllBytes(full, data);
            return data.Length;
        }

        ToolOutcome Several(ToolContext ctx, Dictionary<string, object> a, List<string> files, List<string> ops, string output, bool read)
        {
            ToolOutcome fail;
            if (output.Length == 0) return ToolOutcome.Fail("give output: a folder for the " + files.Count + " results, folder\\*.webp for another format, or one .pdf. To try the changes, send one of the pictures as path without output.");
            bool pdf = output.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
            string change = null, dir = null, book = null;
            if (pdf) { book = Output(ctx, output, null, out fail); if (book == null) return fail; }
            else
            {
                string tail = output.Replace('/', '\\').Substring(output.Replace('/', '\\').LastIndexOf('\\') + 1), folder = output;
                if (tail.StartsWith("*.", StringComparison.Ordinal)) { change = tail.Substring(1).ToLowerInvariant(); folder = output.Substring(0, output.Length - tail.Length); if (folder.Length == 0) folder = "."; }
                else if (Path.GetExtension(tail).Length > 0) return ToolOutcome.Fail("output has to be a folder for several pictures, or folder\\*" + Path.GetExtension(tail) + " to save them all in that format, or a .pdf that holds them all");
                dir = Folder(ctx, folder, null, out fail);
                if (dir == null) return fail;
            }
            StringBuilder sb = new StringBuilder();
            List<string> made = new List<string>(), bad = new List<string>(), told = new List<string>();
            List<PicturePage> pages = new List<PicturePage>();
            List<Bitmap> small = new List<Bitmap>();
            long all = 0;
            HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                for (int i = 0; i < files.Count; i++)
                {
                    if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped after " + made.Count + " of " + files.Count + " pictures.");
                    string f = files[i], name = Path.GetFileName(f);
                    if (ctx.Ui != null) ctx.Ui.Phase((pdf ? "Page " : "Picture ") + (i + 1) + " of " + files.Count);
                    try
                    {
                        string place;
                        List<PropertyItem> meta = Facts.Of(f, B(a, "keep_location", false), out place);
                        using (Studio s = Open(ctx, Picture.Load(f), f))
                        {
                            int n;
                            string err = Do(s, ops, out n);
                            if (err != null) { bad.Add(name + ": " + err); continue; }
                            using (Picture p = new Picture(s.Finish()))
                            {
                                p.Meta = meta;
                                if (pdf) pages.Add(PicturePage.Of(p, I(a, "quality", 0), read || ops.Exists(delegate(string x) { return x.Trim().StartsWith("scan", StringComparison.OrdinalIgnoreCase); }), S(a, "language")));
                                else
                                {
                                    string ext = change ?? Path.GetExtension(f).ToLowerInvariant(), stem = Path.GetFileNameWithoutExtension(f);
                                    if (change == null && Array.IndexOf(new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp" }, ext) < 0) ext = ".jpg";
                                    if (Clear(p) && (ext == ".jpg" || ext == ".jpeg" || ext == ".bmp")) ext = ".png";
                                    string to = Path.Combine(dir, stem + ext);
                                    for (int k = 2; taken.Contains(to); k++) to = Path.Combine(dir, stem + "-" + k + ext);
                                    taken.Add(to);
                                    string deny = ctx.CheckWrite(to, File.Exists(to) ? "Replace a file" : "Create a file"), note;
                                    if (deny != null) { ToolOutcome d = ToolOutcome.Fail(deny); d.Denied = true; return d; }
                                    ctx.Changes.Before(to);
                                    all += Save(ctx, p, to, a, out note);
                                    made.Add(to);
                                    if (n > 0) ctx.Session.MadeFrom(to, f);
                                }
                                foreach (string t in s.Told) if (told.Count < 30) told.Add(name + ": " + t);
                                if (small.Count < 40) small.Add(Tile(p, i + 1));
                            }
                        }
                    }
                    catch (Exception e) { bad.Add(name + ": " + Problem(e)); }
                }
                if (ctx.Ui != null) ctx.Ui.Phase("");
                ToolOutcome o = ToolOutcome.Ok("", "");
                if (pdf)
                {
                    if (pages.Count == 0) return ToolOutcome.Fail("no page could be made. " + string.Join("; ", bad.ToArray()));
                    string given = S(a, "text") ?? "";
                    string[] sheets = Regex.Split(given, @"^\s*-{3,}\s*$", RegexOptions.Multiline);
                    if (given.Trim().Length > 0) for (int i = 0; i < pages.Count && i < sheets.Length; i++) pages[i].Written(sheets[i]);
                    byte[] data = PicturePage.Book(pages);
                    File.WriteAllBytes(book, data);
                    bool words = pages.Exists(delegate(PicturePage p) { return p.Lines != null && p.Lines.Count > 0; });
                    sb.Append("Saved ").Append(Rel(ctx, book)).Append(" (").Append(pages.Count).Append(pages.Count == 1 ? " page, " : " pages, ").Append(Size(data.Length)).Append(words ? ", its text can be searched and copied" : "").Append(").\n");
                    o.Paths = new List<string> { book };
                    o.Summary = "Saved " + Path.GetFileName(book);
                    if (given.Trim().Length > 0) sb.Append("The lines you gave lie under it, so they are what a search finds.\n");
                    else if (!read) sb.Append("What Windows' text recognition could read lies under it. Where its language isn't installed or the print is pale it gets words wrong; if you can read the paper in the picture, save it again with text: the lines as they really are.\n");
                    else if (words)
                    {
                        StringBuilder seen = new StringBuilder();
                        foreach (PicturePage p in pages) if (p.Lines != null && seen.Length < 3000) seen.Append(seen.Length > 0 ? "---\n" : "").Append(Ocr.Text(p.Lines).Trim()).Append('\n');
                        sb.Append("Windows read this in it, and this is what a search finds:\n").Append(seen.Length > 3000 ? seen.ToString(0, 3000) + " ..." : seen.ToString()).Append("Where that is wrong, save it again with text: the lines as they really are.\n");
                        o.Untrusted = true;
                    }
                }
                else
                {
                    if (made.Count == 0) return ToolOutcome.Fail("none of the " + files.Count + " pictures could be done. " + string.Join("; ", bad.ToArray()));
                    sb.Append("Saved ").Append(made.Count).Append(" pictures in ").Append(Rel(ctx, dir)).Append(" (").Append(Size(all)).Append(ops.Count > 0 ? ", each after " + ops.Count + (ops.Count == 1 ? " change" : " changes") : "").Append("). The originals are as they were.\n");
                    o.Paths = made;
                    o.Summary = "Saved " + made.Count + " pictures";
                }
                foreach (string b in bad) sb.Append("Left out ").Append(b).Append('\n');
                foreach (string t in told) sb.Append(t).Append('\n');
                if (ctx.Cfg.Vision && small.Count > 0) { o.Images = new List<ImageData> { Sheet(small) }; sb.Append(pdf ? "You see its pages here as they are in the PDF, so it needs no second look; numbered in this order" : "The sheet shows them numbered in this order").Append(files.Count > small.Count + bad.Count ? " (the first " + small.Count + ")" : "").Append(".\n"); }
                o.Text = sb.ToString().TrimEnd();
                return o;
            }
            finally { foreach (Bitmap b in small) b.Dispose(); }
        }

        static bool Clear(Picture p)
        {
            Bitmap b = p.Bitmap;
            if (!Image.IsAlphaPixelFormat(b.PixelFormat)) return false;
            int w = b.Width, h = b.Height, step = Math.Max(1, (int)Math.Sqrt((double)w * h / 40000));
            for (int y = 0; y < h; y += step) for (int x = 0; x < w; x += step) if (b.GetPixel(x, y).A < 250) return true;
            return b.GetPixel(0, 0).A < 250;
        }

        const int TileW = 300, TileH = 240;

        static Bitmap Tile(Picture p, int n)
        {
            Bitmap t = new Bitmap(TileW, TileH, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(t))
            using (Font f = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush dark = new SolidBrush(Color.FromArgb(20, 20, 22)))
            {
                g.Clear(Color.FromArgb(70, 72, 76));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                double k = Math.Min((double)TileW / p.Width, (double)TileH / p.Height);
                int w = Math.Max(1, (int)(p.Width * k)), h = Math.Max(1, (int)(p.Height * k));
                g.DrawImage(p.Bitmap, new Rectangle((TileW - w) / 2, (TileH - h) / 2, w, h));
                string s = n.ToString(CultureInfo.InvariantCulture);
                SizeF z = g.MeasureString(s, f);
                g.FillRectangle(dark, 0, 0, z.Width + 6, z.Height + 2);
                g.DrawString(s, f, Brushes.White, 3, 1);
            }
            return t;
        }

        static ImageData Sheet(List<Bitmap> tiles)
        {
            int across = tiles.Count < 5 ? tiles.Count : tiles.Count < 13 ? 4 : tiles.Count < 26 ? 5 : 6, down = (tiles.Count + across - 1) / across;
            using (Bitmap b = new Bitmap(across * (TileW + 6) - 6, down * (TileH + 6) - 6, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); for (int i = 0; i < tiles.Count; i++) g.DrawImage(tiles[i], i % across * (TileW + 6), i / across * (TileH + 6), TileW, TileH); }
                return ImageTools.Encode(b, 1568);
            }
        }

        ToolOutcome Overview(ToolContext ctx, List<string> files, bool read, string language)
        {
            StringBuilder sb = new StringBuilder(files.Count + " pictures" + (files.Count > 60 ? ", the first 60 measured" : "") + ":\n");
            List<Bitmap> small = new List<Bitmap>();
            List<Known> known = new List<Known>();
            ToolOutcome o = ToolOutcome.Ok("", "Looked at " + files.Count + " pictures");
            try
            {
                for (int i = 0; i < files.Count && i < 60; i++)
                {
                    if (ctx.Ct.IsCancelled) return ToolOutcome.Fail("Stopped.");
                    if (ctx.Ui != null) ctx.Ui.Phase("Picture " + (i + 1) + " of " + files.Count);
                    Known q = new Known { Number = i + 1, File = files[i] };
                    known.Add(q);
                    try
                    {
                        using (Picture p = Picture.Load(files[i]))
                        {
                            q.W = p.Width; q.H = p.Height;
                            if (small.Count < 40) small.Add(Tile(p, i + 1));
                            q.When = Facts.When(files[i]);
                            if (read) { List<OcrLine> l = Ocr.Lines(p, language); q.Text = Ocr.Text(l).Trim().Replace("\r", "").Replace("\n", " / "); o.Untrusted = true; }
                            else if (Facts.IsPhoto(p.Bitmap))
                            {
                                Photo f = Photo.From(p.Bitmap);
                                q.Sharp = Judge.Of(f, null);
                                q.Print = Facts.Print(p.Bitmap);
                                q.Faces = Faces.In(p.Bitmap).Count;
                            }
                        }
                    }
                    catch (Exception e) { q.Bad = Problem(e); }
                }
                if (ctx.Ui != null) ctx.Ui.Phase("");
                foreach (Known q in known)
                {
                    sb.Append(q.Number).Append(". ").Append(Path.GetFileName(q.File));
                    if (q.Bad != null) { sb.Append(": can't be opened (").Append(q.Bad).Append(")\n"); continue; }
                    sb.Append(", ").Append(q.W).Append('x').Append(q.H);
                    if (q.When != DateTime.MinValue) sb.Append(", ").Append(q.When.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                    if (q.Text != null) sb.Append(q.Text.Length == 0 ? ", no text" : ": " + (q.Text.Length > 300 ? q.Text.Substring(0, 300) + " ..." : q.Text));
                    if (q.Sharp != null)
                    {
                        List<string> w = new List<string>();
                        if (q.Faces > 0) w.Add(q.Faces == 1 ? "1 face" : q.Faces + " faces");
                        if (q.Sharp.Sharp > 0 && q.Sharp.Sharp < 1.25) w.Add("blurred"); else if (q.Sharp.Sharp > 0 && q.Sharp.Sharp < 1.5) w.Add("slightly soft");
                        if (q.Sharp.Middle < 0.24) w.Add("dark");
                        if (q.Sharp.Burnt > 0.03) w.Add(Math.Round(q.Sharp.Burnt * 100) + " % burnt out");
                        if (q.Sharp.Low > 0.09 && q.Sharp.High < 0.88) w.Add("flat");
                        if (q.Sharp.Noise > 3) w.Add("noisy");
                        if (q.Sharp.Warm > 0.3) w.Add("bluish"); else if (q.Sharp.Warm < -0.7) w.Add("yellowish");
                        if (w.Count > 0) sb.Append(", ").Append(string.Join(", ", w.ToArray()));
                    }
                    sb.Append('\n');
                }
                sb.Append(Twins(known));
                if (ctx.Cfg.Vision && small.Count > 0) { o.Images = new List<ImageData> { Sheet(small) }; if (files.Count > small.Count) sb.Append("The sheet shows the first ").Append(small.Count).Append(". The others come with a pattern that names them.\n"); }
                o.Text = sb.ToString().TrimEnd();
                return o;
            }
            finally { foreach (Bitmap b in small) b.Dispose(); }
        }

        sealed class Known { public int Number, W, H, Faces; public string File, Bad, Text; public DateTime When; public Judge Sharp; public ulong Print; }

        static string Twins(List<Known> all)
        {
            StringBuilder sb = new StringBuilder();
            HashSet<int> done = new HashSet<int>();
            foreach (Known a in all)
            {
                if (a.Sharp == null || done.Contains(a.Number)) continue;
                List<Known> same = new List<Known> { a };
                foreach (Known b in all) if (b != a && b.Sharp != null && !done.Contains(b.Number) && Facts.Apart(a.Print, b.Print) <= 7) same.Add(b);
                if (same.Count < 2) continue;
                Known best = null;
                foreach (Known b in same) { done.Add(b.Number); if (best == null || b.Sharp.Sharp > best.Sharp.Sharp * 1.03) best = b; }
                sb.Append("Nearly the same: ").Append(string.Join(", ", same.ConvertAll(delegate(Known b) { return b.Number.ToString(CultureInfo.InvariantCulture); }).ToArray())).Append(", the sharpest is ").Append(best.Number).Append(".\n");
            }
            return sb.ToString();
        }

        ToolOutcome Icons(ToolContext ctx, Dictionary<string, object> a, List<string> files, List<string> ops, string output, string set)
        {
            if (files.Count != 1 || files[0] == null) return ToolOutcome.Fail("icon_set wants one picture: a square one, at least 512x512 pixels, better 1024x1024");
            ToolOutcome fail;
            string name = null, kind = (Path.GetExtension(output) ?? "").ToLowerInvariant();
            if (kind == ".ico" || kind == ".icns" || kind == ".png") { name = Path.GetFileName(output); output = Path.GetDirectoryName(output); if (string.IsNullOrEmpty(output)) output = "."; }
            string dir = Folder(ctx, output.Length == 0 ? "icons" : output, null, out fail);
            if (dir == null) return fail;
            try
            {
                using (Studio s = Open(ctx, Picture.Load(files[0]), files[0]))
                {
                    int n;
                    string err = Do(s, ops, out n);
                    if (err != null) return ToolOutcome.Fail(err);
                    using (Picture p = new Picture(s.Finish()))
                    {
                        List<string> made = new List<string>();
                        string own = null;
                        string told = IconSet.Make(p, set, dir, delegate(string to, byte[] data)
                        {
                            string sub = Path.GetDirectoryName(to), file = Path.GetFileName(to);
                            if (own == null && name != null && (file == "app.ico" || file == "AppIcon.icns" || file == "AppIcon-1024.png") && Path.GetExtension(to) == kind) { own = file; to = Path.Combine(sub, name); }
                            if (!Directory.Exists(sub)) { Directory.CreateDirectory(sub); ctx.Changes.MadeDir(sub); }
                            ctx.Changes.Before(to);
                            File.WriteAllBytes(to, data);
                            made.Add(to);
                        });
                        if (made.Count == 0) return ToolOutcome.Fail(told);
                        if (own != null) told = told.Replace(own, name);
                        ToolOutcome o = ToolOutcome.Ok("Saved " + (made.Count == 1 ? Rel(ctx, made[0]) : made.Count + " files in " + Rel(ctx, dir)) + ".\n" + told, made.Count == 1 ? "Made " + Path.GetFileName(made[0]) : "Made " + made.Count + " icon files");
                        o.Paths = made;
                        if (ctx.Cfg.Vision) { using (Bitmap look = IconSet.Look(p)) o.Images = new List<ImageData> { ImageTools.Encode(look, 1200) }; o.Text += "\nThe picture shows it at the sizes people see, on light and dark. If it can't be recognised at 16 and 24 pixels, make it simpler: fewer parts, thicker shapes, more contrast."; }
                        return o;
                    }
                }
            }
            catch (Exception e) { return ToolOutcome.Fail("the icons could not be made: " + Problem(e)); }
        }
    }
}
