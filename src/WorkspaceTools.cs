using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MinGent.Workspace;

namespace MinGent
{
    abstract class FileJobTool : AgentTool
    {
        protected static string Input(ToolContext ctx, string path, out ToolOutcome fail)
        {
            fail = null;
            if (string.IsNullOrEmpty(path)) { fail = ToolOutcome.Fail("path is required"); return null; }
            string err;
            string full = AgentPaths.Resolve(path, ctx.Workspace, out err);
            if (full == null) { fail = ToolOutcome.Fail("invalid path: " + err); return null; }
            if (!File.Exists(full))
            {
                fail = ToolOutcome.Fail("file not found: " + full + "." + PathHelp.Describe(PathHelp.Similar(full, ctx.Workspace, ctx.Ct, false), ctx.Workspace));
                return null;
            }
            string deny = ctx.CheckRead(full);
            if (deny != null) { fail = ToolOutcome.Fail(deny); fail.Denied = true; return null; }
            return full;
        }

        protected static string Output(ToolContext ctx, string path, string fallback, out ToolOutcome fail)
        {
            fail = null;
            string want = string.IsNullOrEmpty(path) ? fallback : path;
            if (ctx.Cfg.WorkspaceIsDefault) { string we = ctx.EnsureWorkspace(); if (we != null) { fail = ToolOutcome.Fail(we); return null; } }
            string err;
            string full = AgentPaths.Resolve(want, ctx.Workspace, out err);
            if (full == null) { fail = ToolOutcome.Fail("invalid output path: " + err); return null; }
            string deny = ctx.CheckWrite(full, File.Exists(full) ? "Replace a file" : "Create a file");
            if (deny != null) { fail = ToolOutcome.Fail(deny); fail.Denied = true; return null; }
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) { Directory.CreateDirectory(dir); ctx.Changes.MadeDir(dir); }
            ctx.Changes.Before(full);
            return full;
        }

        protected static string Folder(ToolContext ctx, string path, string fallback, out ToolOutcome fail)
        {
            fail = null;
            string want = string.IsNullOrEmpty(path) ? fallback : path;
            if (ctx.Cfg.WorkspaceIsDefault) { string we = ctx.EnsureWorkspace(); if (we != null) { fail = ToolOutcome.Fail(we); return null; } }
            string err;
            string full = AgentPaths.Resolve(want, ctx.Workspace, out err);
            if (full == null) { fail = ToolOutcome.Fail("invalid folder: " + err); return null; }
            string deny = ctx.CheckWrite(full, "Create files");
            if (deny != null) { fail = ToolOutcome.Fail(deny); fail.Denied = true; return null; }
            if (!Directory.Exists(full)) { Directory.CreateDirectory(full); ctx.Changes.MadeDir(full); }
            return full;
        }

        protected static string Rel(ToolContext ctx, string full)
        {
            return full.StartsWith(ctx.Workspace + "\\", StringComparison.OrdinalIgnoreCase) || full.StartsWith(ctx.Workspace + "/", StringComparison.OrdinalIgnoreCase) ? full.Substring(ctx.Workspace.Length + 1) : full;
        }

        protected static string Sibling(string full, string suffix, string ext)
        {
            return Path.Combine(Path.GetDirectoryName(full) ?? "", Path.GetFileNameWithoutExtension(full) + suffix + (ext ?? Path.GetExtension(full)));
        }

        protected static string Problem(Exception e)
        {
            if (e is System.Reflection.TargetInvocationException && e.InnerException != null) e = e.InnerException;
            return e.Message;
        }

        protected static List<string> Strings(Dictionary<string, object> a, string k)
        {
            List<string> l = new List<string>();
            object v;
            if (a == null || !a.TryGetValue(k, out v) || v == null) return l;
            List<object> arr = v as List<object>;
            if (arr != null) { foreach (object o in arr) if (o != null) l.Add(o.ToString()); return l; }
            string s = v as string;
            if (s != null)
            {
                string t = s.Trim();
                if (t.StartsWith("[")) { try { List<object> p = Json.Parse(t) as List<object>; if (p != null) { foreach (object o in p) if (o != null) l.Add(o.ToString()); return l; } } catch (Exception) { } }
                foreach (string part in t.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)) if (part.Trim().Length > 0) l.Add(part.Trim());
            }
            return l;
        }

        protected static List<ImageData> Show(ToolContext ctx, List<string> files, int most)
        {
            if (!ctx.Cfg.Vision || files == null) return null;
            List<ImageData> l = new List<ImageData>();
            foreach (string f in files)
            {
                if (l.Count >= most) break;
                string err;
                ImageData d = ToolKit.LoadImage(f, out err);
                if (d != null) l.Add(d);
            }
            return l.Count > 0 ? l : null;
        }
    }

    class PdfTool : FileJobTool
    {
        static readonly string[] Actions = { "info", "merge", "pages", "delete", "split", "rotate", "fill", "stamp", "watermark", "images", "ocr" };

        public override string Name { get { return "pdf"; } }
        public override string Description { get { return "Work with PDF files on the user's PC: info (pages and form fields), merge, pages (pick or reorder pages into a new file), delete (pages), split, rotate, fill (form fields), stamp (text at a spot), watermark, images (pages as PNG pictures, shown to you) and ocr (read scanned pages). Page lists look like \"1-3,5\", \"8-\", \"last\", \"odd\". Files that change are written as a new file unless output names the original."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> action = P("string", "What to do");
                action["enum"] = Json.A(Actions);
                Dictionary<string, object> paths = P("array", "merge: the PDFs in order; add :pages to take only some, like \"report.pdf:1-3\"");
                paths["items"] = Json.O("type", "string");
                Dictionary<string, object> values = P("object", "fill: field name to value; checkboxes take yes or no, radio groups and lists one of the options info shows");
                return Obj("action", action, true,
                           "path", P("string", "The PDF (all actions but merge)"), false,
                           "paths", paths, false,
                           "pages", P("string", "Which pages (default all; for pages and delete, the pages to keep or drop)"), false,
                           "output", P("string", "Where to save: a .pdf, or a folder for split and images (default: next to the input; images go to your work folder)"), false,
                           "values", values, false,
                           "text", P("string", "stamp and watermark: the text"), false,
                           "x", P("number", "stamp: points from the left edge (negative: from the right)"), false,
                           "y", P("number", "stamp: points from the bottom edge (negative: from the top)"), false,
                           "size", P("number", "stamp: font size in points (default 12)"), false,
                           "color", P("string", "stamp: text color like #c00000 (default black)"), false,
                           "degrees", P("integer", "rotate: 90, 180 or 270"), false,
                           "every", P("integer", "split: pages per file (default 1)"), false,
                           "width", P("integer", "images: picture width in pixels (default 1600)"), false,
                           "language", P("string", "ocr: language tag like en or fi (default: the user's)"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string act = S(a, "action") ?? "", p = ReadFileTool.Short(S(a, "path"));
            switch (act)
            {
                case "info": return "Read PDF info of " + p;
                case "merge": return "Merge PDFs";
                case "pages": return "Pick pages of " + p;
                case "delete": return "Delete pages of " + p;
                case "split": return "Split " + p;
                case "rotate": return "Rotate pages of " + p;
                case "fill": return "Fill the form in " + p;
                case "stamp": return "Stamp " + p;
                case "watermark": return "Watermark " + p;
                case "images": return "Look at pages of " + p;
                case "ocr": return "Read scanned " + p;
            }
            return "Work on " + p;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string act = (S(a, "action") ?? "").Trim().ToLowerInvariant();
            if (Array.IndexOf(Actions, act) < 0) return ToolOutcome.Fail("action must be one of: " + string.Join(", ", Actions));
            ToolOutcome fail;
            try
            {
                if (act == "merge")
                {
                    List<string> specs = Strings(a, "paths");
                    if (specs.Count < 1) return ToolOutcome.Fail("paths is required for merge");
                    List<string> resolved = new List<string>();
                    string firstFile = null;
                    foreach (string spec in specs)
                    {
                        string file = spec, pages = "";
                        int colon = spec.LastIndexOf(':');
                        if (colon > 1 && Regex.IsMatch(spec.Substring(colon + 1), @"^[\d\s,\-a-z]+$", RegexOptions.IgnoreCase) && !spec.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) { file = spec.Substring(0, colon); pages = spec.Substring(colon); }
                        string f = Input(ctx, file, out fail);
                        if (f == null) return fail;
                        resolved.Add(f + pages);
                        if (firstFile == null) firstFile = f;
                    }
                    string outFull = Output(ctx, S(a, "output"), Sibling(firstFile, "-merged", ".pdf"), out fail);
                    if (outFull == null) return fail;
                    int n = Pdf.Merge(outFull, resolved.ToArray());
                    return Saved(ctx, outFull, "Merged " + specs.Count + " PDFs into " + Rel(ctx, outFull) + " (" + n + " pages).", "Merged " + specs.Count + " PDFs");
                }
                string input = Input(ctx, S(a, "path"), out fail);
                if (input == null) return fail;
                string pagesArg = S(a, "pages");
                switch (act)
                {
                    case "info": return Info(ctx, input);
                    case "pages":
                    case "delete":
                    case "rotate":
                    case "fill":
                    case "stamp":
                    case "watermark":
                        {
                            string outFull = Output(ctx, S(a, "output"), Sibling(input, "-" + (act == "pages" ? "picked" : act == "delete" ? "trimmed" : act == "rotate" ? "rotated" : act == "fill" ? "filled" : act == "stamp" ? "stamped" : "watermarked"), ".pdf"), out fail);
                            if (outFull == null) return fail;
                            string temp = outFull + ".mingent-tmp";
                            int n;
                            if (act == "pages") n = Pdf.Pick(input, temp, pagesArg);
                            else if (act == "delete") n = Pdf.Delete(input, temp, pagesArg);
                            else if (act == "rotate") n = Pdf.Rotate(input, temp, I(a, "degrees", 90), pagesArg);
                            else if (act == "fill")
                            {
                                Dictionary<string, string> v = new Dictionary<string, string>();
                                Dictionary<string, object> raw = a.ContainsKey("values") ? a["values"] as Dictionary<string, object> : null;
                                if (raw == null && a.ContainsKey("values") && a["values"] is string) raw = Json.Parse((string)a["values"]) as Dictionary<string, object>;
                                if (raw == null || raw.Count == 0) return ToolOutcome.Fail("values is required for fill: an object of field name to value (info lists the fields)");
                                foreach (KeyValuePair<string, object> kv in raw) v[kv.Key] = kv.Value is bool ? ((bool)kv.Value ? "yes" : "no") : kv.Value == null ? "" : kv.Value is string ? (string)kv.Value : Json.Write(kv.Value).Trim('"');
                                n = Pdf.Fill(input, temp, v);
                            }
                            else if (act == "stamp")
                            {
                                if (string.IsNullOrEmpty(S(a, "text"))) return ToolOutcome.Fail("text is required for stamp");
                                n = Pdf.Stamp(input, temp, S(a, "text"), pagesArg, D(a, "x", 36), D(a, "y", -36), D(a, "size", 12), S(a, "color"));
                            }
                            else
                            {
                                if (string.IsNullOrEmpty(S(a, "text"))) return ToolOutcome.Fail("text is required for watermark");
                                n = Pdf.Watermark(input, temp, S(a, "text"), pagesArg, D(a, "opacity", 0.18));
                            }
                            File.Copy(temp, outFull, true);
                            File.Delete(temp);
                            string what = act == "pages" ? "Saved " + n + " pages" : act == "delete" ? "Saved the PDF without those pages (" + n + " left)" : act == "rotate" ? "Rotated " + n + " pages" : act == "fill" ? "Filled " + n + " fields" : act == "stamp" ? "Stamped " + n + " pages" : "Watermarked " + n + " pages";
                            return Saved(ctx, outFull, what + " into " + Rel(ctx, outFull) + ".", what);
                        }
                    case "split":
                        {
                            string dir = Folder(ctx, S(a, "output"), Path.Combine(Path.GetDirectoryName(input) ?? ctx.Workspace, Path.GetFileNameWithoutExtension(input) + "-pages"), out fail);
                            if (dir == null) return fail;
                            List<string> made = Pdf.Split(input, dir, Math.Max(1, I(a, "every", 1)));
                            foreach (string m in made) ctx.Changes.Made(m);
                            return ToolOutcome.Ok("Split into " + made.Count + " files in " + Rel(ctx, dir) + ": " + string.Join(", ", made.ConvertAll(delegate(string m) { return Path.GetFileName(m); }).ToArray()), "Split into " + made.Count + " files");
                        }
                    case "images":
                        {
                            string dir = Folder(ctx, S(a, "output"), Path.GetFileNameWithoutExtension(input) + "-pages", out fail);
                            if (dir == null) return fail;
                            List<string> made = Pdf.Render(input, pagesArg, dir, Math.Max(200, Math.Min(4000, I(a, "width", 1600))));
                            foreach (string m in made) ctx.Changes.Made(m);
                            ToolOutcome o = ToolOutcome.Ok("Saved " + made.Count + " page pictures in " + Rel(ctx, dir) + ": " + string.Join(", ", made.ConvertAll(delegate(string m) { return Path.GetFileName(m); }).ToArray()) + (ctx.Cfg.Vision ? (made.Count > 4 ? " (the first 4 are shown)" : " (shown below)") : ""), "Made " + made.Count + " page pictures");
                            o.Images = Show(ctx, made, 4);
                            o.Untrusted = AgentPaths.Foreign(input);
                            return o;
                        }
                    case "ocr":
                        {
                            string text = Pdf.ReadScanned(input, pagesArg, S(a, "language"));
                            ToolOutcome o = ToolOutcome.Ok(text.Trim().Length > 0 ? text : "(Windows found no text on those pages)", "Read scanned pages");
                            o.Untrusted = true;
                            return o;
                        }
                }
            }
            catch (Exception e) { return ToolOutcome.Fail(Problem(e)); }
            return ToolOutcome.Fail("unknown action");
        }

        static ToolOutcome Info(ToolContext ctx, string input)
        {
            StringBuilder sb = new StringBuilder();
            int pages = Pdf.Pages(input);
            sb.Append(Rel(ctx, input)).Append(": ").Append(pages).Append(pages == 1 ? " page" : " pages").Append('\n');
            List<PdfField> fields = Pdf.Fields(input);
            if (fields.Count == 0) sb.Append("No form fields.\n");
            else
            {
                sb.Append(fields.Count).Append(" form fields:\n");
                foreach (PdfField f in fields) sb.Append("- ").Append(f).Append('\n');
            }
            ToolOutcome o = ToolOutcome.Ok(sb.ToString(), "Read PDF info");
            o.Untrusted = AgentPaths.Foreign(input);
            return o;
        }

        static ToolOutcome Saved(ToolContext ctx, string full, string text, string summary)
        {
            ToolOutcome o = ToolOutcome.Ok(text, summary);
            o.Paths = new List<string> { full };
            return o;
        }
    }

    class Model3DTool : FileJobTool
    {
        static readonly string[] Views = { "all", "3d", "front", "back", "left", "right", "top", "bottom", "none" };

        public override string Name { get { return "model_3d"; } }
        public override string Description { get { return "Design and check 3D models on the user's PC with nothing installed: parts to 3D print, brackets, holders, cases, adapters, and 2D shapes for laser cutting. Write OpenSCAD code (mm): modules, functions, for/if/let, list comprehensions, cube, sphere, cylinder, polyhedron, square, circle, polygon, text, linear_extrude (twist, scale), rotate_extrude, translate, rotate, scale, mirror, multmatrix, resize, color, offset, hull, minkowski, union, difference, intersection, projection, import of .stl/.3mf and include/use of local .scad files. BOSL2's common parts are built in (include <BOSL2/std.scad> is fine): cuboid (rounding or chamfer on all edges or just some: edges=\"Z\", edges=TOP, edges=[FRONT+LEFT, FRONT+RIGHT], except=BOTTOM; a negative rounding on TOP or BOTTOM flares out), cyl and xcyl/ycyl/zcyl (rounding1/2, chamfer1/2), tube, torus, wedge, teardrop/teardrop2d, prismoid, rect, regular_ngon/pentagon/hexagon/octagon, round2d, offset_sweep with os_circle/os_chamfer/os_smooth (the cleanest way to a finished look: draw the side profile in 2D with rounded corners, then offset_sweep it to width with rounded edges and turn it upright), part(\"name\") { ... } to name a part so the report lists its size, position and the gaps to other parts, masks to round or chamfer chosen edges (rounding_edge_mask, chamfer_edge_mask, rounding_corner_mask, chamfer_corner_mask, rounding_cylinder_mask, rounding_hole_mask; subtract them) and fillet for inside corners, up/down/left/right/fwd/back/move, xrot/yrot/zrot, x/y/zcopies, grid_copies, rot_copies, anchor/spin/orient. smooth(r) { ... } rounds every edge of a finished part, inside and out (r under half the thinnest wall; bottom=false keeps the face on the bed sharp). Before the code, settle a short brief yourself: what it is for, what it must fit (look up real sizes), the key sizes, the print side and the look, and make the design calls a good designer would without asking. It saves the model (.stl, .3mf or .step; a 2D result as .svg or .dxf) with the code beside it as .scad, and shows you pictures: a 3D view plus front, right and top views on one scale with a 10 mm grid and sizes; look_from and close_up add a view from any angle or up close, see_through shows hidden edges, and compare puts a photo or sketch next to the model. It reports size, volume, watertightness, wall thickness (thin walls red), overhangs, bed contact and a better side to print on. With reference (an .stl, .3mf or .scad of what the part must fit, modelled from real dimensions) the reference shows see-through and the report gives the clearance, contact or overlap. sections cut the model to show holes and walls. path checks or converts an existing .scad, .stl or .3mf."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> view = P("string", "Pictures: all (default: 3D view plus front, right and top), one view for a big picture (3d, front, back, left, right, top, bottom), or none");
                view["enum"] = Json.A(Views);
                Dictionary<string, object> sections = P("array", "Cuts to show, like [\"y=40\", \"z=3\"] (mm)");
                sections["items"] = Json.O("type", "string");
                return Obj("code", P("string", "OpenSCAD code for the model, in mm"), false,
                           "path", P("string", "Instead of code: an existing .scad, .stl or .3mf to check, picture or convert"), false,
                           "output", P("string", "Where to save: .stl (default model.stl in your work folder), .3mf, or .step for CAD programs; .svg or .dxf for a 2D shape. Use the same name to replace an earlier version"), false,
                           "reference", P("string", "An .stl, .3mf or .scad of what the model must fit, placed where it really is"), false,
                           "view", view, false,
                           "sections", sections, false,
                           "look_from", Triple("A camera direction for an extra 3D view from any angle, like [-1, -1, 0.5] (from the front left, a little above)"), false,
                           "close_up", Triple("A point [x, y, z] in mm to zoom in on; everything outside the close-up is cut away and the cut faces are yellow, so you can see inside pockets and joints"), false,
                           "close_up_size", P("number", "How wide the close-up is, in mm (default 20)"), false,
                           "compare", P("string", "A photo or sketch (.png, .jpg) of what the part should look like; it is shown next to the model seen from look_from, so pick look_from to match the photo's angle"), false,
                           "see_through", P("boolean", "Show hidden edges through the part, to check holes, pockets and parts inside"), false,
                           "thin_wall", P("number", "Walls thinner than this are flagged and shown red, in mm (default 0.8)"), false);
            }
        }

        static Dictionary<string, object> Triple(string what)
        {
            Dictionary<string, object> d = P("array", what);
            d["items"] = Json.O("type", "number");
            return d;
        }

        static bool Vec(Dictionary<string, object> a, string k, out Vec3 v)
        {
            v = new Vec3(0, 0, 0);
            object o;
            if (a == null || !a.TryGetValue(k, out o) || o == null) return false;
            List<object> l = o as List<object>;
            if (l == null)
            {
                string str = o as string;
                if (str == null) return false;
                l = new List<object>();
                foreach (string part in str.Trim('[', ']', ' ').Split(',')) l.Add(part.Trim());
            }
            if (l.Count != 3) return false;
            double[] n = new double[3];
            for (int i = 0; i < 3; i++)
            {
                if (l[i] is double) n[i] = (double)l[i];
                else if (!double.TryParse(Convert.ToString(l[i], CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out n[i])) return false;
            }
            v = new Vec3(n[0], n[1], n[2]);
            return true;
        }

        public override string Label(Dictionary<string, object> a)
        {
            string output = S(a, "output"), path = S(a, "path");
            if (!string.IsNullOrEmpty(S(a, "code"))) return "Model " + ReadFileTool.Short(string.IsNullOrEmpty(output) ? "model.stl" : output);
            if (!string.IsNullOrEmpty(output)) return "Convert " + ReadFileTool.Short(path) + " to " + Path.GetExtension(output).TrimStart('.').ToUpperInvariant();
            return "Check " + ReadFileTool.Short(path);
        }

        sealed class Job
        {
            public ScadResult Result;
            public Mesh Mesh, Reference;
            public Shape2D Shape;
            public ModelCheck Check;
            public string PartInfo;
            public List<string> Infos = new List<string>();
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string code = S(a, "code"), path = S(a, "path"), refPath = S(a, "reference");
            ToolOutcome fail;
            if (string.IsNullOrEmpty(code) && string.IsNullOrEmpty(path)) return ToolOutcome.Fail("send code (OpenSCAD) or a path to an .scad, .stl or .3mf");
            if (!string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(path)) return ToolOutcome.Fail("send code or path, not both: code models new OpenSCAD, path checks or converts an existing file");
            Vec3 lookFrom, closeAt;
            bool hasLook = Vec(a, "look_from", out lookFrom), hasClose = Vec(a, "close_up", out closeAt);
            if (a.ContainsKey("look_from") && !hasLook) return ToolOutcome.Fail("look_from should be three numbers, like [-1, -1, 0.5]");
            if (a.ContainsKey("close_up") && !hasClose) return ToolOutcome.Fail("close_up should be a point [x, y, z] in mm");
            bool xray = B(a, "see_through", false);
            string comparePath = S(a, "compare"), compareFull = null;
            if (!string.IsNullOrEmpty(comparePath))
            {
                compareFull = Input(ctx, comparePath, out fail);
                if (compareFull == null) return fail;
                string ce = Path.GetExtension(compareFull).ToLowerInvariant();
                if (ce != ".png" && ce != ".jpg" && ce != ".jpeg" && ce != ".bmp" && ce != ".gif") return ToolOutcome.Fail("compare needs a .png or .jpg picture");
                hasLook = true;
            }
            string view = (S(a, "view") ?? (hasLook || hasClose || !string.IsNullOrEmpty(S(a, "compare")) ? "none" : "all")).Trim().ToLowerInvariant();
            if (Array.IndexOf(Views, view) < 0) view = view == "iso" ? "3d" : "all";
            if (ctx.Cfg.WorkspaceIsDefault) { string we = ctx.EnsureWorkspace(); if (we != null) return ToolOutcome.Fail(we); }
            string baseFolder = ctx.Workspace, input = null, inputExt = null;
            bool fromCode = !string.IsNullOrEmpty(code);
            if (!fromCode)
            {
                input = Input(ctx, path, out fail);
                if (input == null) return fail;
                inputExt = Path.GetExtension(input).ToLowerInvariant();
                if (inputExt != ".scad" && inputExt != ".stl" && inputExt != ".3mf") return ToolOutcome.Fail("path must be an .scad, .stl or .3mf file");
                baseFolder = Path.GetDirectoryName(input);
                if (inputExt == ".scad")
                {
                    try { code = File.ReadAllText(input); }
                    catch (Exception e) { return ToolOutcome.Fail("could not read " + Path.GetFileName(input) + ": " + Problem(e)); }
                }
            }
            string refFull = null;
            if (!string.IsNullOrEmpty(refPath))
            {
                refFull = Input(ctx, refPath, out fail);
                if (refFull == null) return fail;
                string rx = Path.GetExtension(refFull).ToLowerInvariant();
                if (rx != ".scad" && rx != ".stl" && rx != ".3mf") return ToolOutcome.Fail("reference must be an .scad, .stl or .3mf file");
            }
            List<string> cuts = Strings(a, "sections");
            List<KeyValuePair<char, double>> planes = new List<KeyValuePair<char, double>>();
            foreach (string c in cuts)
            {
                Match m = Regex.Match(c.Trim(), @"^([xyzXYZ])\s*=\s*(-?[0-9]*\.?[0-9]+)\s*(mm)?$");
                if (!m.Success) return ToolOutcome.Fail("section \"" + c + "\" should look like y=40");
                planes.Add(new KeyValuePair<char, double>(char.ToLowerInvariant(m.Groups[1].Value[0]), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)));
            }
            double thin = D(a, "thin_wall", 0.8);
            if (thin < 0) thin = 0;
            Func<string, string> resolve = delegate(string p)
            {
                string err;
                string full = AgentPaths.Resolve(Path.IsPathRooted(p) ? p : Path.Combine(baseFolder, p), ctx.Workspace, out err);
                if (full == null) throw new IOException("invalid path: " + err);
                if (!File.Exists(full)) throw new IOException("the file isn't there");
                string deny = ctx.CheckRead(full);
                if (deny != null) throw new IOException(deny);
                return full;
            };
            Job job;
            DateTime began = DateTime.UtcNow;
            bool late = false;
            try
            {
                string scadCode = code, refCode = null;
                if (refFull != null && Path.GetExtension(refFull).ToLowerInvariant() == ".scad") refCode = File.ReadAllText(refFull);
                job = Geo.Run(delegate()
                {
                    Job j = new Job();
                    if (scadCode != null)
                    {
                        j.Result = Scad.Run(scadCode, baseFolder, resolve);
                        if (j.Result.Solid != null && !j.Result.Solid.IsEmpty)
                        {
                            j.Mesh = j.Result.Solid.ToMesh();
                            if (j.Result.Parts.Count > 0) j.PartInfo = PartReport.Of(j.Result.Solid, j.Result.Parts);
                        }
                        else if (j.Result.Shape != null && !j.Result.Shape.IsEmpty) j.Shape = j.Result.Shape;
                    }
                    else j.Mesh = Mesh.Load(input);
                    if (refFull != null)
                    {
                        if (refCode != null)
                        {
                            ScadResult rr;
                            try { rr = Scad.Run(refCode, Path.GetDirectoryName(refFull), resolve); }
                            catch (ScadException e) { throw new InvalidDataException("the reference " + Path.GetFileName(refFull) + " has an error: " + ScadError(refCode, e)); }
                            if (rr.Solid != null && !rr.Solid.IsEmpty) j.Reference = rr.Solid.ToMesh();
                        }
                        else j.Reference = Mesh.Load(refFull);
                    }
                    Scad.Doing = "the check of the finished model";
                    if (j.Mesh != null) j.Check = ModelCheck.Of(j.Mesh, j.Reference, thin);
                    return j;
                }, delegate() { late = (DateTime.UtcNow - began).TotalSeconds > 150; return late || (ctx.Ct != null && ctx.Ct.IsCancelled); });
            }
            catch (ScadException e) { return ToolOutcome.Fail(ScadError(code ?? "", e)); }
            catch (OperationCanceledException)
            {
                return ToolOutcome.Fail(!late ? "stopped" : "the model took over 2.5 minutes, so it was stopped. It was working on " + (Scad.Doing ?? "the code") + ". Make that part simpler: round edges with offset_sweep, cuboid(rounding=...) or smooth(r) instead of minkowski, use a lower $fn on small details, and cut or join shapes in 2D before you extrude them.");
            }
            catch (Exception e) { return ToolOutcome.Fail(Problem(e)); }
            if (job.Mesh == null && job.Shape == null)
            {
                string why = job.Result != null && job.Result.Warnings.Count > 0 ? "\n" + string.Join("\n", job.Result.Warnings.ToArray()) : "";
                return ToolOutcome.Fail("the code made no shape" + why);
            }
            bool twoD = job.Mesh == null;
            string output = S(a, "output");
            string outFull = null, scadFull = null;
            if (!string.IsNullOrEmpty(output) || fromCode)
            {
                string fallback = twoD ? "model.svg" : "model.stl";
                if (!string.IsNullOrEmpty(output))
                {
                    string ox = Path.GetExtension(output).ToLowerInvariant();
                    if (twoD && ox != ".svg" && ox != ".dxf") return ToolOutcome.Fail("the code made a 2D shape: save it as .svg or .dxf, or wrap it in linear_extrude(height) to make a solid");
                    if (!twoD && ox != ".stl" && ox != ".3mf" && ox != ".step" && ox != ".stp") return ToolOutcome.Fail("save a 3D model as .stl, .3mf or .step");
                }
                outFull = Output(ctx, output, fallback, out fail);
                if (outFull == null) return fail;
                if (fromCode)
                {
                    scadFull = Output(ctx, Path.ChangeExtension(outFull, ".scad"), null, out fail);
                    if (scadFull == null) return fail;
                }
            }
            string stem = outFull != null ? Path.ChangeExtension(outFull, null) : Path.Combine(ctx.Workspace, Path.GetFileNameWithoutExtension(input));
            List<string> pictures = new List<string>();
            List<string> sectionInfo = new List<string>();
            string viewsFile = null;
            if (view != "none")
            {
                viewsFile = Output(ctx, stem + (twoD ? "-shape.png" : view == "all" ? "-views.png" : "-" + view + ".png"), null, out fail);
                if (viewsFile == null) return fail;
            }
            string lookFile = null;
            if (!twoD && (hasLook || hasClose))
            {
                lookFile = Output(ctx, stem + (compareFull != null ? "-compare.png" : hasClose ? "-closeup.png" : "-look.png"), null, out fail);
                if (lookFile == null) return fail;
            }
            List<string> sectionFiles = new List<string>();
            if (!twoD)
                foreach (KeyValuePair<char, double> pl in planes)
                {
                    string f = Output(ctx, stem + "-section-" + pl.Key + pl.Value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', '_').Replace("-", "minus") + ".png", null, out fail);
                    if (f == null) return fail;
                    sectionFiles.Add(f);
                }
            string shapeInfo = null;
            try
            {
                Geo.Run(delegate()
                {
                    if (outFull != null)
                    {
                        if (twoD) job.Shape.Save(outFull);
                        else job.Mesh.Save(outFull);
                    }
                    if (scadFull != null) File.WriteAllText(scadFull, code.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(false));
                    if (viewsFile != null)
                    {
                        System.Drawing.Bitmap b;
                        if (twoD) b = Render3D.Shape(job.Shape, out shapeInfo);
                        else if (view == "all") b = Render3D.Views(job.Mesh, job.Reference, job.Check.Thin, 1600, 1200, xray);
                        else b = Render3D.View(job.Mesh, view, job.Reference, job.Check.Thin, 1200, 900, xray);
                        using (b) b.Save(viewsFile, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    if (lookFile != null)
                        using (System.Drawing.Bitmap b = Render3D.Look(job.Mesh, Vec(a, "look_from", out lookFrom) ? lookFrom : new Vec3(1, -1.25, 0.95), hasClose ? (Vec3?)closeAt : null, D(a, "close_up_size", 20), xray, job.Reference, job.Check.Thin))
                        {
                            if (compareFull == null) b.Save(lookFile, System.Drawing.Imaging.ImageFormat.Png);
                            else using (System.Drawing.Bitmap c = Render3D.SideBySide(compareFull, b)) c.Save(lookFile, System.Drawing.Imaging.ImageFormat.Png);
                        }
                    for (int i = 0; i < sectionFiles.Count; i++)
                    {
                        string info;
                        using (System.Drawing.Bitmap b = Render3D.Section(job.Mesh, planes[i].Key, planes[i].Value, job.Reference, out info))
                            b.Save(sectionFiles[i], System.Drawing.Imaging.ImageFormat.Png);
                        sectionInfo.Add(info);
                    }
                    return 0;
                }, delegate() { return ctx.Ct != null && ctx.Ct.IsCancelled; });
            }
            catch (OperationCanceledException) { return ToolOutcome.Fail("stopped"); }
            catch (Exception e) { return ToolOutcome.Fail("could not save: " + Problem(e)); }
            if (viewsFile != null) pictures.Add(viewsFile);
            if (lookFile != null) pictures.Add(lookFile);
            pictures.AddRange(sectionFiles);
            StringBuilder sb = new StringBuilder();
            ToolOutcome o = ToolOutcome.Ok("", "");
            o.Paths = new List<string>();
            if (outFull != null)
            {
                sb.Append("Saved ").Append(Rel(ctx, outFull));
                if (scadFull != null) sb.Append(" and the code as ").Append(Rel(ctx, scadFull));
                sb.Append(".\n");
                o.Paths.Add(outFull);
                if (scadFull != null) o.Paths.Add(scadFull);
            }
            if (job.Result != null)
            {
                foreach (string e in job.Result.Echo) sb.Append(e).Append('\n');
                foreach (string w in job.Result.Warnings) sb.Append("Warning: ").Append(w).Append('\n');
            }
            if (twoD) sb.Append(shapeInfo ?? "2D shape").Append('\n');
            else sb.Append(job.Check.Report).Append('\n');
            if (!twoD && job.PartInfo != null) sb.Append(job.PartInfo).Append('\n');
            foreach (string si in sectionInfo) sb.Append(si).Append('\n');
            if (pictures.Count > 0)
            {
                sb.Append("Pictures: ");
                for (int i = 0; i < pictures.Count; i++) sb.Append(i > 0 ? ", " : "").Append(Rel(ctx, pictures[i]));
                sb.Append(ctx.Cfg.Vision ? " (shown below). Look at them as a product designer before you answer: does it do its job and fit (sizes, gaps, the reference), does it look finished and well proportioned or blocky and unfinished, and will it print well on the side shown. Fix what you find and run again; zoom in on any spot you are unsure about.\n" : ".\n");
                o.Paths.AddRange(pictures);
                o.Images = Show(ctx, pictures, 4);
            }
            o.Text = sb.ToString();
            if (twoD) o.Summary = "2D shape";
            else
            {
                Vec3 sz = job.Mesh.Bounds.Size;
                o.Summary = ModelCheck.Mm(sz.X) + " x " + ModelCheck.Mm(sz.Y) + " x " + ModelCheck.Mm(sz.Z) + " mm";
                if (job.Check.OverlapVolume > 0.5) o.Summary += ", overlaps the reference";
                else if (!double.IsNaN(job.Check.Clearance)) o.Summary += job.Check.Clearance <= 0.001 ? ", touches the reference" : ", " + ModelCheck.Mm(job.Check.Clearance) + " mm clearance";
            }
            return o;
        }

        static string ScadError(string code, ScadException e)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("line ").Append(e.Line).Append(": ").Append(e.Message);
            string[] lines = code.Replace("\r\n", "\n").Split('\n');
            if (e.Line >= 1 && e.Line <= lines.Length)
                for (int i = Math.Max(1, e.Line - 1); i <= Math.Min(lines.Length, e.Line + 1); i++)
                    sb.Append('\n').Append(i == e.Line ? "> " : "  ").Append(i).Append(" | ").Append(lines[i - 1]);
            return sb.ToString();
        }
    }

    class ImageTool : FileJobTool
    {
        public override string Name { get { return "image"; } }
        public override string Description { get { return "Look at, edit or convert a picture on the user's PC, or read its text. Without output it reports the size and transparency (and shows the picture if you can see images). Reads PNG, JPEG, GIF, BMP, TIFF, ICO and, through Windows, WebP, HEIC, AVIF, JPEG XL and camera RAW. The output's extension picks the format (.png .jpg .bmp .gif .tif .ico .heic .jxl). Changes run in order, one per line: resize W H, fit W H, cover W H, scale F, crop X Y W H, trim, rotate DEG, flip h|v, brightness N, contrast N, saturation N (-100..100), grayscale, opacity F, pad PX COLOR, canvas W H COLOR, background COLOR, transparent COLOR [TOLERANCE], round RADIUS, text X Y SIZE COLOR TEXT, rect X Y W H COLOR [fill], paste FILE X Y [OPACITY]. Colors: #rrggbb, rgb(r,g,b) or names."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> ops = P("array", "The changes, in order, like [\"fit 800 800\", \"text 20 20 32 #ffffff Sale\"]");
                ops["items"] = Json.O("type", "string");
                Dictionary<string, object> icons = P("array", "For .ico output: the icon sizes (default 16, 24, 32, 48, 64, 128, 256)");
                icons["items"] = Json.O("type", "integer");
                return Obj("path", P("string", "The picture (or new:WIDTHxHEIGHT:COLOR for a blank one)"), true,
                           "output", P("string", "Where to save; leave out to only look at the picture or read its text"), false,
                           "changes", ops, false,
                           "quality", P("integer", "Quality 1-100 for JPEG, HEIC and other lossy formats (default: 90 for JPEG, the format's own otherwise)"), false,
                           "icon_sizes", icons, false,
                           "read_text", P("boolean", "Read the picture's text with Windows text recognition"), false,
                           "language", P("string", "Text recognition language like en or fi (default: the user's)"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string p = ReadFileTool.Short(S(a, "path"));
            if (B(a, "read_text", false) && string.IsNullOrEmpty(S(a, "output"))) return "Read the text in " + p;
            return string.IsNullOrEmpty(S(a, "output")) ? "Look at " + p : "Edit " + p;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string path = S(a, "path") ?? "";
            ToolOutcome fail;
            Picture pic;
            string input = null;
            try
            {
                Match blank = Regex.Match(path, @"^new:(\d+)x(\d+)(?::(.+))?$", RegexOptions.IgnoreCase);
                if (blank.Success) pic = Picture.New(int.Parse(blank.Groups[1].Value), int.Parse(blank.Groups[2].Value), blank.Groups[3].Success ? blank.Groups[3].Value : "transparent");
                else
                {
                    input = Input(ctx, path, out fail);
                    if (input == null) return fail;
                    pic = Picture.Load(input);
                }
            }
            catch (Exception e) { return ToolOutcome.Fail("could not open the picture: " + Problem(e)); }
            using (pic)
            {
                List<string> done = new List<string>();
                foreach (string op in Strings(a, "changes"))
                {
                    string err = Apply(ctx, pic, op);
                    if (err != null) return ToolOutcome.Fail("\"" + op + "\": " + err + (done.Count > 0 ? " (nothing was saved)" : ""));
                    done.Add(op);
                }
                StringBuilder sb = new StringBuilder();
                ToolOutcome o = ToolOutcome.Ok("", "");
                if (B(a, "read_text", false))
                {
                    try
                    {
                        List<OcrLine> lines = Ocr.Lines(pic, S(a, "language"));
                        sb.Append(lines.Count == 0 ? "(Windows found no text)\n" : "Text in the picture:\n");
                        sb.Append(Ocr.Text(lines));
                        o.Untrusted = true;
                    }
                    catch (Exception e) { sb.Append("Text recognition failed: ").Append(Problem(e)).Append('\n'); }
                }
                string output = S(a, "output");
                if (!string.IsNullOrEmpty(output))
                {
                    string outFull = Output(ctx, output, null, out fail);
                    if (outFull == null) return fail;
                    try
                    {
                        byte[] data;
                        List<string> sizes = Strings(a, "icon_sizes");
                        if (Path.GetExtension(outFull).ToLowerInvariant() == ".ico" && sizes.Count > 0)
                            data = pic.IconBytes(sizes.ConvertAll(delegate(string s) { int v; return int.TryParse(s, out v) ? v : 0; }).ToArray());
                        else data = pic.Encode(Path.GetExtension(outFull), Math.Max(0, Math.Min(100, I(a, "quality", 0))));
                        File.WriteAllBytes(outFull, data);
                    }
                    catch (Exception e) { return ToolOutcome.Fail("could not save " + Path.GetFileName(outFull) + ": " + Problem(e)); }
                    sb.Insert(0, "Saved " + Rel(ctx, outFull) + " (" + pic.Width + "x" + pic.Height + " pixels" + (done.Count > 0 ? ", after " + done.Count + (done.Count == 1 ? " change" : " changes") : "") + ").\n");
                    o.Paths = new List<string> { outFull };
                    o.Summary = "Saved " + Path.GetFileName(outFull);
                }
                else
                {
                    sb.Insert(0, (input != null ? Rel(ctx, input) + ": " : "") + pic.Info() + (done.Count > 0 ? " after the changes (not saved: give output to save)" : "") + ".\n");
                    o.Summary = B(a, "read_text", false) ? "Read the text" : "Looked at the picture";
                }
                if (ctx.Cfg.Vision && !B(a, "read_text", false))
                {
                    try
                    {
                        using (System.Drawing.Bitmap flat = new System.Drawing.Bitmap(pic.Bitmap)) { o.Images = new List<ImageData> { ImageTools.Encode(flat, 1568) }; }
                    }
                    catch (Exception) { }
                }
                o.Text = sb.ToString();
                return o;
            }
        }

        static string Apply(ToolContext ctx, Picture p, string op)
        {
            string[] w = op.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) return null;
            Func<int, int> N = delegate(int i) { return (int)Math.Round(double.Parse(w[i], CultureInfo.InvariantCulture)); };
            Func<int, double> F = delegate(int i) { return double.Parse(w[i], CultureInfo.InvariantCulture); };
            try
            {
                switch (w[0].ToLowerInvariant())
                {
                    case "resize": p.Resize(N(1), N(2)); break;
                    case "fit": p.Fit(N(1), N(2)); break;
                    case "cover": p.Cover(N(1), N(2)); break;
                    case "scale": p.Scale(F(1)); break;
                    case "crop": p.Crop(N(1), N(2), N(3), N(4)); break;
                    case "trim": p.Trim(w.Length > 1 ? N(1) : 16); break;
                    case "rotate": p.Rotate(F(1)); break;
                    case "flip": if (w.Length > 1 && w[1].StartsWith("v", StringComparison.OrdinalIgnoreCase)) p.FlipVertical(); else p.FlipHorizontal(); break;
                    case "brightness": p.Adjust(F(1), 0, 0); break;
                    case "contrast": p.Adjust(0, F(1), 0); break;
                    case "saturation": p.Adjust(0, 0, F(1)); break;
                    case "grayscale": case "greyscale": p.Grayscale(); break;
                    case "opacity": p.Opacity(F(1)); break;
                    case "pad": p.Pad(N(1), w.Length > 2 ? w[2] : "transparent"); break;
                    case "canvas": p.Canvas(N(1), N(2), w.Length > 3 ? w[3] : "transparent"); break;
                    case "background": p.Background(w[1]); break;
                    case "transparent": p.Transparent(w[1], w.Length > 2 ? N(2) : 12); break;
                    case "round": p.RoundCorners(N(1)); break;
                    case "text":
                        {
                            Match m = Regex.Match(op.Trim(), @"^text\s+(-?[\d.]+)\s+(-?[\d.]+)\s+([\d.]+)\s+(\S+)\s+(.+)$", RegexOptions.IgnoreCase);
                            if (!m.Success) return "use: text X Y SIZE COLOR TEXT";
                            string t = m.Groups[5].Value.Trim();
                            bool bold = false;
                            if (t.StartsWith("bold ", StringComparison.OrdinalIgnoreCase)) { bold = true; t = t.Substring(5); }
                            if (t.Length > 1 && (t[0] == '"' || t[0] == '\'') && t[t.Length - 1] == t[0]) t = t.Substring(1, t.Length - 2);
                            p.Text(t, (int)double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), (int)double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), m.Groups[4].Value, null, bold);
                            break;
                        }
                    case "rect": p.Rect(N(1), N(2), N(3), N(4), w[5], w.Length > 6 && w[6].ToLowerInvariant() == "fill", w.Length > 6 && w[6].ToLowerInvariant() != "fill" ? F(6) : 2, 0); break;
                    case "paste":
                        {
                            ToolOutcome fail;
                            string other = Input(ctx, w[1], out fail);
                            if (other == null) return fail.Text.Replace("Error: ", "");
                            using (Picture q = Picture.Load(other)) p.Paste(q, N(2), N(3), w.Length > 4 ? F(4) : 1);
                            break;
                        }
                    default: return "unknown change. Use: resize, fit, cover, scale, crop, trim, rotate, flip, brightness, contrast, saturation, grayscale, opacity, pad, canvas, background, transparent, round, text, rect, paste";
                }
            }
            catch (IndexOutOfRangeException) { return "missing numbers"; }
            catch (FormatException) { return "a number was expected"; }
            catch (Exception e) { return Problem(e); }
            return null;
        }
    }

    class DataTool : FileJobTool
    {
        public override string Name { get { return "query_data"; } }
        public override string Description { get { return "Analyse tables on the user's PC with SQL: load CSV, TSV, Excel or JSON files (each becomes a table named after the file: lowercase, _ for other characters) and run a SQLite query. Without sql it shows each table's columns and first rows. SQL extras: median, percentile(x, p), stdev, variance, corr, slope, intercept, r2, sqrt, pow, ln, log. Can save the result as .csv, .xlsx or .json and draw it as a chart (bar, hbar, stacked, line, area, scatter, histogram, pie, donut, box). For anything bigger, use run_code."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> files = P("array", "The data files");
                files["items"] = Json.O("type", "string");
                Dictionary<string, object> y = P("array", "chart: value columns (default: every number column)");
                y["items"] = Json.O("type", "string");
                Dictionary<string, object> colors = P("array", "chart: one colour per y column, only when a colour means something (losses in red); otherwise colours are picked for you");
                colors["items"] = Json.O("type", "string");
                Dictionary<string, object> chart = Json.O("type", "object", "description", "Draw the result: type, title, x (label or x column), y, x_label and y_label (axis titles with units), file (.png), colors",
                    "properties", Json.O("type", Json.O("type", "string"), "title", Json.O("type", "string"), "x", Json.O("type", "string"), "y", y, "x_label", Json.O("type", "string"), "y_label", Json.O("type", "string"), "file", Json.O("type", "string"), "colors", colors));
                return Obj("files", files, true,
                           "sql", P("string", "A SQLite query over the tables"), false,
                           "output", P("string", "Save the result as .csv, .xlsx or .json"), false,
                           "chart", chart, false,
                           "max_rows", P("integer", "Rows to show (default 50, max 500)"), false);
            }
        }

        public override string Label(Dictionary<string, object> a) { return string.IsNullOrEmpty(S(a, "sql")) ? "Look at data" : "Query data"; }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            List<string> files = Strings(a, "files");
            if (files.Count == 0) return ToolOutcome.Fail("files is required");
            if (Sqlite.Version() == null) return ToolOutcome.Fail("SQLite is not available on this PC (Windows 10 or newer ships it). Use run_code with Table and Stats instead.");
            ToolOutcome fail;
            int max = Math.Max(1, Math.Min(500, I(a, "max_rows", 50)));
            StringBuilder sb = new StringBuilder();
            ToolOutcome o = ToolOutcome.Ok("", "");
            o.Untrusted = true;
            try
            {
                using (Db db = Db.Open())
                {
                    foreach (string f in files)
                    {
                        string full = Input(ctx, f, out fail);
                        if (full == null) return fail;
                        db.Import(full);
                    }
                    string sql = S(a, "sql");
                    if (string.IsNullOrEmpty(sql))
                    {
                        sb.Append(db.Describe());
                        foreach (string t in db.Tables())
                        {
                            sb.Append("\nFirst rows of ").Append(t).Append(":\n");
                            sb.Append(db.Query("select * from " + Db.Name(t) + " limit 5").ToMarkdown(5));
                        }
                        o.Text = sb.ToString();
                        o.Summary = "Looked at " + files.Count + (files.Count == 1 ? " file" : " files");
                        return o;
                    }
                    Table r;
                    try { r = db.Query(sql); }
                    catch (IOException e) { return ToolOutcome.Fail(e.Message + "\nTables: " + db.Describe().Trim()); }
                    sb.Append(r.Count).Append(r.Count == 1 ? " row" : " rows").Append(":\n").Append(r.ToMarkdown(max));
                    string output = S(a, "output");
                    if (!string.IsNullOrEmpty(output))
                    {
                        string outFull = Output(ctx, output, null, out fail);
                        if (outFull == null) return fail;
                        string ext = Path.GetExtension(outFull).ToLowerInvariant();
                        if (ext == ".xlsx") r.SaveXlsx(outFull);
                        else if (ext == ".json") File.WriteAllText(outFull, ToJson(r), new UTF8Encoding(false));
                        else r.SaveCsv(outFull);
                        sb.Append("Saved the result as ").Append(Rel(ctx, outFull)).Append(".\n");
                        o.Paths = new List<string> { outFull };
                    }
                    Dictionary<string, object> chart = a.ContainsKey("chart") ? a["chart"] as Dictionary<string, object> : null;
                    if (chart == null && a.ContainsKey("chart") && a["chart"] is string) chart = MinGent.Json.Parse((string)a["chart"]) as Dictionary<string, object>;
                    if (chart != null && r.Count > 0)
                    {
                        string type = S(chart, "type") ?? "bar", x = S(chart, "x");
                        List<string> ys = Strings(chart, "y");
                        if (x == null && r.Columns.Length > 0 && type != "histogram" && type != "box") x = r.Columns[0];
                        Chart c = type == "histogram" || type == "box" ? new Chart(type) : Chart.From(r, type, x, ys.ToArray());
                        if (type == "histogram" || type == "box")
                            foreach (string col in ys.Count > 0 ? ys : new List<string> { r.Columns[r.Columns.Length - 1] }) c.Add(col, r.Numbers(col));
                        c.Title = S(chart, "title") ?? "";
                        List<string> shades = Strings(chart, "colors");
                        for (int i = 0; i < shades.Count && i < c.Series.Count; i++) c.Series[i].Color = shades[i];
                        if (!string.IsNullOrEmpty(S(chart, "x_label"))) c.XLabel = S(chart, "x_label");
                        if (!string.IsNullOrEmpty(S(chart, "y_label"))) c.YLabel = S(chart, "y_label");
                        string file = Output(ctx, S(chart, "file"), "chart.png", out fail);
                        if (file == null) return fail;
                        c.Save(file);
                        sb.Append("Drew the chart in ").Append(Rel(ctx, file)).Append(ctx.Cfg.Vision ? " (shown below).\n" : ".\n");
                        o.Images = Show(ctx, new List<string> { file }, 1);
                        if (o.Paths == null) o.Paths = new List<string>();
                        o.Paths.Add(file);
                    }
                    o.Summary = r.Count + (r.Count == 1 ? " row" : " rows");
                }
            }
            catch (Exception e) { return ToolOutcome.Fail(Problem(e)); }
            o.Text = sb.ToString();
            return o;
        }

        static string ToJson(Table t)
        {
            List<object> rows = new List<object>();
            foreach (object[] r in t.Rows)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                for (int i = 0; i < t.Columns.Length; i++) d[t.Columns[i]] = r[i] is long ? (double)(long)r[i] : r[i];
                rows.Add(d);
            }
            return MinGent.Json.Write(rows);
        }
    }
}
