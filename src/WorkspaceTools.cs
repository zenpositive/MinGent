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

        internal static string Output(ToolContext ctx, string path, string fallback, out ToolOutcome fail)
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

        internal static string Rel(ToolContext ctx, string full)
        {
            return full.StartsWith(ctx.Workspace + "\\", StringComparison.OrdinalIgnoreCase) || full.StartsWith(ctx.Workspace + "/", StringComparison.OrdinalIgnoreCase) ? full.Substring(ctx.Workspace.Length + 1) : AgentPaths.Called(ctx.Workspace, full) ?? full;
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

        protected static List<ImageData> Show(ToolContext ctx, List<string> files, int most, int side = 1568)
        {
            if (!ctx.Cfg.Vision || files == null) return null;
            List<ImageData> l = new List<ImageData>();
            foreach (string f in files)
            {
                if (l.Count >= most) break;
                string err;
                ImageData d = ToolKit.LoadImage(f, out err, side);
                if (d != null) l.Add(d);
            }
            return l.Count > 0 ? l : null;
        }
    }

    class PdfTool : FileJobTool
    {
        static readonly string[] Actions = { "info", "images", "ocr", "edit", "fill", "sign", "mark", "redact", "stamp", "watermark", "merge", "pages", "delete", "split", "rotate", "compress", "protect", "unlock", "pictures", "compare", "steps" };

        public override string Name { get { return "pdf"; } }
        public override string Description { get { return "Look at and change PDF files. info (pages, size, form fields), images (look at pages; with output saved as pictures), ocr (read scanned pages), edit (replace words where they stand, in the same typeface), fill (form fields), sign (put a picture of a signature, or any picture, on a page), mark (highlight, underline or strike words, with a note), redact (black out words, all emails, phones, ibans or cards, or areas, and take them out of the file for good), stamp (text on pages, page numbers too), watermark, merge, pages (pick or reorder), delete (pages), split, rotate, compress, protect and unlock (password), pictures (save the pictures in it), compare (what changed between two versions; Word and text files too). Several changes to one file go into one call with steps. Pages look like \"1-3,5\", \"8-\", \"last\", \"odd\". The result is a new file unless output names the original, and changed pages are shown to you: check them."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> action = P("string", "What to do");
                action["enum"] = Json.A(Actions);
                Dictionary<string, object> paths = P("array", "merge: in order; \"report.pdf:1-3\" takes only some pages");
                paths["items"] = Json.O("type", "string");
                Dictionary<string, object> values = P("object", "fill: field name to value; checkboxes take yes or no, radio groups and lists an option that info shows");
                Dictionary<string, object> find = P("array", "edit, mark, redact: the words as they stand on the page; for redact also emails, phones, ibans or cards");
                find["items"] = Json.O("type", "string");
                Dictionary<string, object> areas = P("array", "redact: [page, x, y, width, height]");
                areas["items"] = Json.O("type", "array", "items", Json.O("type", "number"));
                Dictionary<string, object> side = P("string", "sign: beside near (default above)");
                side["enum"] = Json.A(new[] { "above", "right", "below", "on" });
                Dictionary<string, object> at = P("string", "stamp: instead of x and y");
                at["enum"] = Json.A(new[] { "top-left", "top-center", "top-right", "center", "bottom-left", "bottom-center", "bottom-right" });
                Dictionary<string, object> against = P("string", "protect: opening (default: nobody opens it without the password) or changes (everybody opens and prints it: right for an invoice, offer or contract)");
                against["enum"] = Json.A(new[] { "opening", "changes" });
                Dictionary<string, object> steps = P("array", "Several changes in one go, objects like {\"action\": \"edit\", \"find\": [\"Mill Road 3\"], \"replace\": \"Quay 9\"}, {\"action\": \"protect\", \"password\": \"...\"}. protect comes last");
                steps["items"] = Json.O("type", "object");
                Dictionary<string, object> style = P("string", "mark: default highlight");
                style["enum"] = Json.A(new[] { "highlight", "underline", "strike" });
                return Obj("action", action, false,
                           "path", P("string", "The PDF"), false,
                           "paths", paths, false,
                           "other", P("string", "compare: the newer version"), false,
                           "pages", P("string", "Default all; for pages and delete the ones to keep or drop"), false,
                           "output", P("string", "A .pdf, or a folder for split, images and pictures (default: next to the input)"), false,
                           "values", values, false,
                           "find", find, false,
                           "replace", P("string", "edit: the new words, empty to delete (a list as long as find for several). To rewrite more than a few words give the whole paragraph as find"), false,
                           "nth", P("integer", "edit: only this one of the places found"), false,
                           "areas", areas, false,
                           "picture", P("string", "sign: a photo or scan of a signature on paper is cut out by itself"), false,
                           "near", P("string", "sign: words on the page it goes next to, instead of x and y"), false,
                           "side", side, false,
                           "note", P("string", "mark: a comment"), false,
                           "style", style, false,
                           "text", P("string", "stamp and watermark; {page} and {pages} count"), false,
                           "at", at, false,
                           "x", P("number", "Points from the left (72 are an inch, A4 is 595 x 842; negative: from the right)"), false,
                           "y", P("number", "Points from the top (negative: from the bottom)"), false,
                           "width", P("number", "images: in pixels (default 1600). sign: in points (default 130)"), false,
                           "size", P("number", "stamp: points (default 10)"), false,
                           "font", P("string", "stamp (default Arial)"), false,
                           "color", P("string", "Like #c00000"), false,
                           "degrees", P("integer", "rotate: 90, 180 or 270"), false,
                           "every", P("integer", "split: pages per file (default 1)"), false,
                           "password", P("string", "Only one the user gave you; for protect the new one"), false,
                           "against", against, false,
                           "steps", steps, false,
                           "language", P("string", "ocr: like en or fi"), false);
            }
        }

        public override string Label(Dictionary<string, object> a)
        {
            string act = S(a, "action") ?? "", p = ReadFileTool.Short(S(a, "path"));
            switch (act)
            {
                case "": case "steps": return "Change " + p;
                case "info": return "Read PDF info of " + p;
                case "merge": return "Merge PDFs" + (string.IsNullOrEmpty(S(a, "output")) ? "" : " into " + ReadFileTool.Short(S(a, "output")));
                case "pages": return "Pick pages of " + p;
                case "delete": return "Delete pages of " + p;
                case "split": return "Split " + p;
                case "rotate": return "Rotate pages of " + p;
                case "fill": return "Fill the form in " + p;
                case "stamp": return "Stamp " + p;
                case "watermark": return "Watermark " + p;
                case "edit": return "Change words in " + p;
                case "sign": return "Sign " + p;
                case "mark": return "Mark words in " + p;
                case "redact": return "Black out parts of " + p;
                case "compress": return "Make " + p + " smaller";
                case "protect": return "Lock " + p + " with a password";
                case "unlock": return "Take the password off " + p;
                case "pictures": return "Save the pictures in " + p;
                case "compare": return "Compare " + p + " with " + ReadFileTool.Short(S(a, "other"));
                case "images": return "Look at pages of " + p;
                case "ocr": return "Read scanned " + p;
            }
            return "Work on " + p;
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string act = (S(a, "action") ?? "").Trim().ToLowerInvariant();
            if (a.ContainsKey("steps") && a["steps"] != null && (act.Length == 0 || act == "edit" && !a.ContainsKey("find"))) act = "steps";
            if (Array.IndexOf(Actions, act) < 0) return ToolOutcome.Fail("action must be one of: " + string.Join(", ", Actions));
            ToolOutcome fail;
            try
            {
                PdfSource.Password = act == "protect" ? null : S(a, "password");
                PdfType.Fetch = Typefaces(ctx);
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
                                Dictionary<string, string> v = Values(a);
                                if (v == null) return ToolOutcome.Fail("values is required for fill: an object of field name to value (info lists the fields)");
                                n = Pdf.Fill(input, temp, v);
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
                    case "steps": return Steps(ctx, a, input);
                    case "edit": case "sign": case "mark": case "redact": case "stamp": case "compress": case "protect": case "unlock": return Work(ctx, a, act, input, pagesArg);
                    case "compare":
                        {
                            string second = Input(ctx, S(a, "other"), out fail);
                            if (second == null) return fail;
                            string[] both = new string[2];
                            for (int i = 0; i < 2; i++)
                            {
                                string file = i == 0 ? input : second, trouble = null;
                                DocInfo d = DocText.IsDocument(file) ? DocText.Read(file, ctx.Ct, out trouble) : null;
                                both[i] = d != null ? d.Text : trouble == null ? File.ReadAllText(file) : null;
                                if (both[i] == null) return ToolOutcome.Fail(Path.GetFileName(file) + ": " + trouble);
                            }
                            int places;
                            ToolOutcome o = ToolOutcome.Ok(Rel(ctx, input) + " against " + Rel(ctx, second) + ": " + DocCompare.Changes(both[0], both[1], out places), places == 0 ? "The same words" : places + (places == 1 ? " place differs" : " places differ"));
                            o.Untrusted = AgentPaths.Foreign(input) || AgentPaths.Foreign(second);
                            return o;
                        }
                    case "pictures":
                        {
                            string dir = Folder(ctx, S(a, "output"), Path.Combine(Path.GetDirectoryName(input) ?? ctx.Workspace, Path.GetFileNameWithoutExtension(input) + "-pictures"), out fail);
                            if (dir == null) return fail;
                            PdfWork w = new PdfWork(input);
                            List<string> made = w.Pictures(Pdf.Range(pagesArg, w.Doc.Count), dir, Path.GetFileNameWithoutExtension(input));
                            foreach (string m in made) ctx.Changes.Made(m);
                            ToolOutcome o = ToolOutcome.Ok(made.Count == 0 ? "No pictures on those pages that could be saved. Drawings made of lines are not pictures; use images to get whole pages." : "Saved " + made.Count + " pictures in " + Rel(ctx, dir) + ": " + string.Join(", ", made.ConvertAll(delegate(string m) { return Path.GetFileName(m); }).ToArray()), "Saved " + made.Count + " pictures");
                            o.Images = Show(ctx, made, 4);
                            o.Untrusted = AgentPaths.Foreign(input);
                            return o;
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
                            if (ctx.Cfg.Vision && string.IsNullOrEmpty(S(a, "output")))
                            {
                                int count = PdfSource.Open(input, 0).Pages.Count;
                                List<int> want = Pdf.Range(pagesArg, count);
                                List<ImageData> seen = Pages(input, want, 6);
                                if (seen != null)
                                {
                                    ToolOutcome shown = ToolOutcome.Ok("Shown to you: page" + (seen.Count == 1 ? " " : "s ") + string.Join(", ", want.GetRange(0, seen.Count).ConvertAll(delegate(int i) { return (i + 1).ToString(CultureInfo.InvariantCulture); }).ToArray()) + " of " + count + (want.Count > seen.Count ? ". Ask for the next ones with pages" : "") + ". No files were made; give output to keep them as pictures.", "Looked at " + Path.GetFileName(input));
                                    shown.Images = seen;
                                    shown.Untrusted = AgentPaths.Foreign(input);
                                    return shown;
                                }
                            }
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
            finally { PdfSource.Password = null; PdfType.Fetch = null; }
            return ToolOutcome.Fail("unknown action");
        }

        static Func<string, int, bool, byte[]> Typefaces(ToolContext ctx)
        {
            bool asked = false, open = false;
            return delegate(string family, int weight, bool italic)
            {
                OfficeFace f = OfficeFace.Of(family, weight, 100, italic, true);
                byte[] kept = WebFonts.Kept(f);
                if (kept != null) return kept;
                if (!asked) { asked = true; open = !Net.Offline && WebAccess.Allow(ctx, "Download the typeface " + family + " from Google Fonts, to write in it") == null; }
                return open ? WebFonts.Whole(f, ctx.Ct) : null;
            };
        }

        static List<double[]> Areas(Dictionary<string, object> a)
        {
            List<double[]> l = new List<double[]>();
            object raw;
            if (!a.TryGetValue("areas", out raw) || raw == null) return l;
            if (raw is string) raw = Json.TryParse((string)raw);
            List<object> all = raw as List<object>;
            if (all == null) return l;
            if (all.Count > 0 && !(all[0] is List<object>)) all = new List<object> { all };
            foreach (object o in all)
            {
                List<object> n = o as List<object>;
                if (n == null || n.Count != 5) throw new ArgumentException("Each area is [page, x, y, width, height] in points from the top left corner.");
                l.Add(n.ConvertAll(delegate(object x) { return Json.Num(x); }).ToArray());
            }
            return l;
        }

        ToolOutcome Steps(ToolContext ctx, Dictionary<string, object> a, string input)
        {
            object raw = a.ContainsKey("steps") ? a["steps"] : null;
            if (raw is string) raw = Json.TryParse((string)raw);
            List<object> steps = raw as List<object>;
            if (steps == null || steps.Count == 0) return ToolOutcome.Fail("steps needs a list of actions, each an object with action and what it takes");
            string dir = Path.Combine(Path.GetTempPath(), "mingent-pdf", Guid.NewGuid().ToString("N").Substring(0, 10)), file = Path.Combine(dir, Path.GetFileName(input));
            Directory.CreateDirectory(dir);
            try
            {
                File.Copy(input, file);
                File.SetAttributes(file, FileAttributes.Normal);
                List<string> said = new List<string>();
                List<int> seen = new List<int>();
                for (int i = 0; i < steps.Count; i++)
                {
                    Dictionary<string, object> s = steps[i] as Dictionary<string, object>;
                    string act = (S(s, "action") ?? S(s, "op") ?? "").Trim().ToLowerInvariant(), at = "step " + (i + 1) + (act.Length > 0 ? " (" + act + ")" : "") + ": ";
                    if (s == null || Array.IndexOf(Chained, act) < 0) return ToolOutcome.Fail(at + "a step is one of " + string.Join(", ", Chained) + ". Nothing was saved.");
                    if (act == "protect" && i < steps.Count - 1) return ToolOutcome.Fail(at + "protect comes last. Nothing was saved.");
                    byte[] data;
                    string told, sum;
                    List<int> pages;
                    ToolOutcome bad;
                    try { bad = Array.IndexOf(Old, act) >= 0 ? Whole(s, act, file, out data, out told, out pages) : Make(ctx, s, act, file, S(s, "pages"), out data, out told, out sum, out pages); }
                    catch (Exception e) { return ToolOutcome.Fail(at + e.Message + " Nothing was saved."); }
                    if (bad != null) return ToolOutcome.Fail(at + Regex.Replace(bad.Text ?? "", "^(Error: )+", "") + " Nothing was saved.");
                    File.WriteAllBytes(file, data);
                    said.Add("- " + told);
                    if (act == "pages" || act == "delete") seen.Clear();
                    foreach (int p in pages) if (!seen.Contains(p)) seen.Add(p);
                }
                ToolOutcome fail;
                string full = Output(ctx, S(a, "output"), Sibling(input, "-changed", ".pdf"), out fail);
                if (full == null) return fail;
                byte[] done = File.ReadAllBytes(file);
                File.WriteAllBytes(full, done);
                ToolOutcome o = Saved(ctx, full, "Saved " + Rel(ctx, full) + ":\n" + string.Join("\n", said.ToArray()), said.Count + (said.Count == 1 ? " change" : " changes"));
                o.Untrusted = false;
                seen.Sort();
                Show(ctx, o, full, seen);
                return o;
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        static readonly string[] Old = { "pages", "delete", "rotate", "fill", "watermark" }, Chained = { "edit", "fill", "sign", "mark", "redact", "stamp", "watermark", "pages", "delete", "rotate", "compress", "unlock", "protect" };

        static void Show(ToolContext ctx, ToolOutcome o, string full, List<int> seen)
        {
            if (!ctx.Cfg.Vision || seen.Count == 0) return;
            o.Images = Pages(full, new List<int>(seen), 3);
            if (o.Images != null) o.Text += "\nThe changed page" + (o.Images.Count == 1 ? " is" : "s are") + " shown to you" + (seen.Count > o.Images.Count ? " (the first " + o.Images.Count + " of " + seen.Count + ")" : "") + ".";
        }

        ToolOutcome Whole(Dictionary<string, object> s, string act, string file, out byte[] data, out string told, out List<int> pages)
        {
            string to = file + ".next", which = S(s, "pages");
            data = null;
            told = null;
            pages = new List<int>();
            int n;
            if (act == "pages") told = "Kept " + (n = Pdf.Pick(file, to, which)) + " pages";
            else if (act == "delete") told = "Took pages out, " + (n = Pdf.Delete(file, to, which)) + " left";
            else if (act == "rotate") told = "Rotated " + (n = Pdf.Rotate(file, to, I(s, "degrees", 90), which)) + " pages";
            else if (act == "fill")
            {
                Dictionary<string, string> v = Values(s);
                if (v == null) return ToolOutcome.Fail("values is required for fill: an object of field name to value (info lists the fields).");
                told = "Filled " + (n = Pdf.Fill(file, to, v)) + " fields";
            }
            else
            {
                if (string.IsNullOrEmpty(S(s, "text"))) return ToolOutcome.Fail("text is required for watermark.");
                told = "Put the watermark on " + (n = Pdf.Watermark(file, to, S(s, "text"), which, D(s, "opacity", 0.18))) + " pages";
            }
            pages.Add(0);
            data = File.ReadAllBytes(to);
            File.Delete(to);
            return null;
        }

        static Dictionary<string, string> Values(Dictionary<string, object> a)
        {
            Dictionary<string, object> raw = a.ContainsKey("values") ? a["values"] as Dictionary<string, object> : null;
            if (raw == null && a.ContainsKey("values") && a["values"] is string) raw = Json.TryParse((string)a["values"]) as Dictionary<string, object>;
            if (raw == null || raw.Count == 0) return null;
            Dictionary<string, string> v = new Dictionary<string, string>();
            foreach (KeyValuePair<string, object> kv in raw) v[kv.Key] = kv.Value is bool ? ((bool)kv.Value ? "yes" : "no") : kv.Value == null ? "" : kv.Value is string ? (string)kv.Value : Json.Write(kv.Value).Trim('"');
            return v;
        }

        ToolOutcome Work(ToolContext ctx, Dictionary<string, object> a, string act, string input, string pages)
        {
            byte[] data;
            string said, sum;
            List<int> seen;
            bool mine = act == "edit" && string.IsNullOrEmpty(S(a, "output")) && (ctx.Changes.WasMade(input) || ctx.Session.Made.Contains(input));
            string source = mine ? ReadFileTool.Written(ctx, input) : null;
            if (source != null)
            {
                List<string> find = Strings(a, "find"), with = Strings(a, "replace");
                List<object> edits = new List<object>();
                for (int i = 0; i < find.Count && i < with.Count; i++) if (TextMatch.Count(source, find[i]) > 0) edits.Add(Json.O("old_string", find[i], "new_string", with[i], "replace_all", true));
                if (edits.Count > 0 && edits.Count == find.Count && find.Count == with.Count) return new EditFileTool().Run(ctx, Json.O("path", input, "edits", edits));
            }
            ToolOutcome fail = Make(ctx, a, act, input, pages, out data, out said, out sum, out seen);
            if (fail != null) return fail;
            string suffix = act == "edit" ? "edited" : act == "sign" ? "signed" : act == "mark" ? "marked" : act == "redact" ? "redacted" : act == "stamp" ? "stamped" : act == "compress" ? "small" : act == "protect" ? "locked" : "open";
            string full = Output(ctx, S(a, "output"), mine ? input : Sibling(input, "-" + suffix, ".pdf"), out fail);
            if (full == null) return fail;
            File.WriteAllBytes(full, data);
            ToolOutcome o = Saved(ctx, full, said + "\nSaved as " + Rel(ctx, full) + ".", sum);
            o.Untrusted = false;
            if (act != "protect") Show(ctx, o, full, seen);
            return o;
        }

        ToolOutcome Make(ToolContext ctx, Dictionary<string, object> a, string act, string input, string pages, out byte[] data, out string said, out string sum, out List<int> seen)
        {
            data = null;
            said = sum = null;
            seen = new List<int>();
            ToolOutcome fail;
            PdfWork w = new PdfWork(input);
            List<int> on = Pdf.Range(pages, w.Doc.Count);
            List<string> find = Strings(a, "find");
            string text = S(a, "text"), color = S(a, "color"), near = S(a, "near"), side = S(a, "side") ?? "above", key = null, opens = null, author = Environment.UserName;
            bool whole = false;
            int n = 0;
            Func<int, double, double, double[]> spot = delegate(int page, double wide, double high)
            {
                double[] b = w.Doc.Box(page);
                int turn = w.Doc.Turn(page);
                double W = turn % 180 == 0 ? b[2] - b[0] : b[3] - b[1], H = turn % 180 == 0 ? b[3] - b[1] : b[2] - b[0], x = D(a, "x", 36), y = D(a, "y", 36);
                string at = S(a, "at");
                if (x < 0) x = W + x - wide;
                if (y < 0) y = H + y - high;
                double mid = 0;
                if (!string.IsNullOrEmpty(at))
                {
                    x = at.EndsWith("left", StringComparison.Ordinal) ? 40 : at.EndsWith("right", StringComparison.Ordinal) ? W - 40 - wide : (W - wide) / 2;
                    y = at.StartsWith("top", StringComparison.Ordinal) ? 28 : at.StartsWith("bottom", StringComparison.Ordinal) ? H - 28 - high : (H - high) / 2;
                    mid = at.EndsWith("left", StringComparison.Ordinal) ? 0 : at.EndsWith("right", StringComparison.Ordinal) ? 1 : .5;
                }
                double[] r = PdfWork.Dip(b, turn, x, y, wide, high);
                if (turn == 90) r[0] += r[2]; else if (turn == 180) { r[0] += r[2]; r[1] += r[3]; } else if (turn == 270) r[1] += r[3];
                return new[] { r[0], r[1], mid };
            };
            switch (act)
            {
                case "edit":
                    {
                        if (find.Count == 0) return ToolOutcome.Fail("find is required for edit: the words as they stand on the page");
                        if (!a.ContainsKey("replace")) return ToolOutcome.Fail("replace is required for edit: the new words, or an empty text to delete them");
                        List<string> with = Lines(a["replace"], find.Count);
                        if (with == null) return ToolOutcome.Fail("edit needs one replacement for each entry in find: " + find.Count + " in find, so " + find.Count + " in replace. For different changes in one go use steps.");
                        if (find.Count > 1)
                        {
                            List<object> list = new List<object>();
                            for (int i = 0; i < find.Count; i++) list.Add(Json.O("action", "edit", "find", Json.A(find[i]), "replace", with[i], "pages", pages ?? ""));
                            string many = null;
                            byte[] now = null;
                            string at = Path.Combine(Path.GetTempPath(), "mingent-" + Guid.NewGuid().ToString("N") + ".pdf");
                            try
                            {
                                File.Copy(input, at);
                                File.SetAttributes(at, FileAttributes.Normal);
                                foreach (object one in list)
                                {
                                    string t, u;
                                    List<int> p;
                                    ToolOutcome bad = Make(ctx, (Dictionary<string, object>)one, "edit", at, pages, out now, out t, out u, out p);
                                    if (bad != null) return bad;
                                    File.WriteAllBytes(at, now);
                                    foreach (int q in p) if (!seen.Contains(q)) seen.Add(q);
                                    n += int.Parse(Regex.Match(u, @"\d+").Value, CultureInfo.InvariantCulture);
                                    many = (many == null ? "" : many + "\n") + t;
                                }
                            }
                            finally { try { File.Delete(at); } catch (Exception) { } }
                            data = now;
                            said = many;
                            sum = "Changed " + n + " places";
                            return null;
                        }
                        n = w.Replace(on, find[0], with[0], false, I(a, "nth", 0));
                        if (n == 0) return ToolOutcome.Fail("\"" + find[0] + "\" was not found" + (string.IsNullOrEmpty(pages) ? "" : " on those pages") + ". Read the file with read_file to see its words as they stand. " + (w.Told.Count > 0 ? string.Join(" ", w.Told.ToArray()) : "A scanned page has no words to change; use redact with areas and stamp there."));
                        said = "Changed \"" + (find[0].Length > 50 ? find[0].Substring(0, 50) + "\u2026" : find[0]) + "\"" + (n == 1 ? "" : " in " + n + " places");
                        sum = "Changed " + n + (n == 1 ? " place" : " places");
                        break;
                    }
                case "redact":
                    {
                        List<double[]> areas = Areas(a);
                        if (find.Count == 0 && areas.Count == 0) return ToolOutcome.Fail("redact needs find (words, or emails, phones, ibans, cards) or areas");
                        n = w.Redact(on, find, areas, color);
                        if (n == 0) return ToolOutcome.Fail("None of that was found, so nothing was blacked out. On a scanned page use areas.");
                        whole = true;
                        said = "Blacked out " + n + (n == 1 ? " place" : " places") + ". The words, and what lay under the areas, are gone from the file, not only covered";
                        sum = "Blacked out " + n + (n == 1 ? " place" : " places");
                        break;
                    }
                case "mark":
                    {
                        string note = S(a, "note");
                        if (find.Count == 0 && string.IsNullOrEmpty(note)) return ToolOutcome.Fail("mark needs find, or note with x and y");
                        foreach (string f in find) n += w.Mark(on, f, false, color, (S(a, "style") ?? "highlight").ToLowerInvariant(), note, author);
                        if (find.Count == 0) { w.Note(on.Count > 0 ? on[0] : 0, D(a, "x", 36), D(a, "y", 36), note, author); n = 1; }
                        if (n == 0) return ToolOutcome.Fail("Those words were not found, so nothing was marked.");
                        said = sum = "Marked " + n + (n == 1 ? " place" : " places");
                        break;
                    }
                case "sign":
                    {
                        string pic = Input(ctx, S(a, "picture"), out fail);
                        if (pic == null) return fail;
                        using (System.Drawing.Bitmap raw = PictureOf(pic))
                        {
                            bool drawing = Paper(raw);
                            using (System.Drawing.Bitmap s = drawing ? PdfWork.Signature(raw) : new System.Drawing.Bitmap(raw))
                            {
                                double wide = Math.Max(8, D(a, "width", 130)), high = wide * s.Height / s.Width;
                                if (drawing && !a.ContainsKey("width") && high > 60) { wide *= 60 / high; high = 60; }
                                int page = -1;
                                double[] at;
                                if (!string.IsNullOrEmpty(near))
                                {
                                    at = w.Spot(on, near, side.ToLowerInvariant(), wide, high, out page);
                                    if (at == null) return ToolOutcome.Fail("\"" + near + "\" is not on those pages. Look at the page with images and give x and y instead.");
                                }
                                else
                                {
                                    page = on.Count == 0 ? 0 : on[on.Count - 1];
                                    double[] b = w.Doc.Box(page);
                                    int turn = w.Doc.Turn(page);
                                    double W = turn % 180 == 0 ? b[2] - b[0] : b[3] - b[1], H = turn % 180 == 0 ? b[3] - b[1] : b[2] - b[0], x = D(a, "x", 36), y = D(a, "y", -36);
                                    at = PdfWork.Dip(b, turn, x < 0 ? W + x - wide : x, y < 0 ? H + y - high : y, wide, high);
                                }
                                w.Place(page, at, s, drawing || System.Drawing.Image.IsAlphaPixelFormat(raw.PixelFormat));
                                said = "Put " + Path.GetFileName(pic) + " on page " + (page + 1) + (drawing ? ". It is a picture of a signature, not a digital signature with a certificate" : "");
                                sum = "Signed page " + (page + 1);
                            }
                        }
                        break;
                    }
                case "stamp":
                    if (string.IsNullOrEmpty(text)) return ToolOutcome.Fail("text is required for stamp");
                    w.Print(on, text, S(a, "font"), Math.Max(2, D(a, "size", 10)), color, 1, spot, 0);
                    said = sum = "Wrote on " + on.Count + (on.Count == 1 ? " page" : " pages");
                    break;
                case "compress":
                    said = w.Squeeze(150, 80);
                    said = char.ToUpperInvariant(said[0]) + said.Substring(1);
                    sum = "Made it smaller";
                    whole = true;
                    break;
                case "protect":
                    key = S(a, "password");
                    if (string.IsNullOrEmpty(key)) return ToolOutcome.Fail("protect needs a password. Ask the user which one.");
                    bool changes = (S(a, "against") ?? "").IndexOf("chang", StringComparison.OrdinalIgnoreCase) >= 0;
                    opens = changes ? "" : key;
                    said = changes ? "Locked against changes (AES-256): everybody can open and print it, and changing it needs the password. Programs that ignore such locks exist, so it keeps honest people out, not a determined one" : "Locked with a password (AES-256). Nobody can open the file without it, so whoever gets the file needs the password too. If the user only wanted to stop changes, use against: changes instead";
                    sum = changes ? "Locked against changes" : "Locked with a password";
                    whole = true;
                    break;
                default:
                    if (w.Doc.F.Crypt == null) return ToolOutcome.Fail("This PDF has no password.");
                    said = sum = "Took the password off";
                    whole = true;
                    break;
            }
            data = w.Doc.Save(whole, opens, key);
            long was = new FileInfo(input).Length;
            if (act == "compress")
            {
                if (data.Length > was * .97) return ToolOutcome.Fail("This PDF can't be made noticeably smaller: its pictures are already as small as the pages need.");
                said += ". " + ModelCatalog.Size(was) + " became " + ModelCatalog.Size(data.Length);
            }
            if (act == "redact") Sure(data, find, on.Count == w.Doc.Count);
            said += "." + (w.Told.Count > 0 ? "\n" + string.Join("\n", w.Told.ToArray()) : "");
            seen.AddRange(w.Seen);
            return null;
        }

        static List<string> Lines(object v, int count)
        {
            if (count > 1 && v is string && ((string)v).TrimStart().StartsWith("[", StringComparison.Ordinal)) v = Json.TryParse((string)v) ?? v;
            List<object> l = v as List<object>;
            if (l == null) return count == 1 ? new List<string> { v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture) } : null;
            return l.Count == count ? l.ConvertAll(delegate(object o) { return o == null ? "" : Convert.ToString(o, CultureInfo.InvariantCulture); }) : null;
        }

        static void Sure(byte[] data, List<string> find, bool all)
        {
            if (!all) return;
            StringBuilder sb = new StringBuilder();
            int pages;
            PdfText.Extract(data, sb, 4000000, null, out pages);
            string left = PdfWords.Fold(sb.ToString());
            foreach (string f in find) if (f.Length > 3 && left.IndexOf(PdfWords.Fold(f).Trim(), StringComparison.Ordinal) >= 0) throw new InvalidOperationException("\"" + f + "\" can still be read in the result, so nothing was saved. Black out the area with areas instead.");
        }

        internal static List<ImageData> Pages(string pdf, List<int> pages, int most)
        {
            try
            {
                if (pages.Count > most) pages = pages.GetRange(0, most);
                List<double[]> sizes;
                List<byte[]> png;
                string clear = Pdf.Clear(pdf);
                try { png = WinRt.PdfPages(clear, clear == pdf ? PdfSource.Password : null, pages, 1100, out sizes); }
                finally { if (clear != pdf) File.Delete(clear); }
                List<ImageData> l = new List<ImageData>();
                foreach (byte[] p in png) using (MemoryStream ms = new MemoryStream(p)) using (System.Drawing.Image img = System.Drawing.Image.FromStream(ms)) using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(img)) l.Add(ImageTools.Encode(b, 1500));
                return l.Count > 0 ? l : null;
            }
            catch (Exception) { return null; }
        }

        static System.Drawing.Bitmap PictureOf(string path)
        {
            using (Picture p = Picture.Load(path)) return new System.Drawing.Bitmap(p.Bitmap);
        }

        static bool Paper(System.Drawing.Bitmap b)
        {
            int light = 0, all = 0, ink = 0, clear = 0;
            for (int y = 0; y < b.Height; y += Math.Max(1, b.Height / 90))
                for (int x = 0; x < b.Width; x += Math.Max(1, b.Width / 160))
                {
                    System.Drawing.Color c = b.GetPixel(x, y);
                    all++;
                    if (c.A < 128) { clear++; continue; }
                    int l = (c.R * 3 + c.G * 6 + c.B) / 10, spread = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                    if (l > 118 && spread < 60) light++; else if (l < 118) ink++;
                }
            return light > (all - clear) * .82 && ink < all * .16 || clear > all * .5;
        }

        static ToolOutcome Info(ToolContext ctx, string input)
        {
            StringBuilder sb = new StringBuilder();
            int pages = Pdf.Pages(input);
            PdfChange doc = PdfChange.Open(input);
            double[] box = doc.Box(0);
            bool lying = doc.Turn(0) % 180 != 0;
            sb.Append(Rel(ctx, input)).Append(": ").Append(pages).Append(pages == 1 ? " page" : " pages").Append(", page 1 is ").Append(Math.Round(lying ? box[3] - box[1] : box[2] - box[0])).Append(" x ").Append(Math.Round(lying ? box[2] - box[0] : box[3] - box[1])).Append(" points").Append(doc.F.Crypt != null ? ", protected" : "").Append('\n');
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
        public override string Description { get { return "Design and check physical things with nothing installed: parts to 3D print (brackets, holders, cases, hinges, clips, threads, gears), CAD parts, furniture and boxes from wood, and shapes for laser cutting. Before the first design in a chat send only brief: it answers with the design guide, the shapes it knows and how to get a part right. Then send OpenSCAD code (mm; BOSL2's common parts are built in, plus exact edge rounding). It saves the model with the code beside it as .scad and shows a 3D view plus front, right and top views with sizes, thin walls red, overhangs and a better side to print on, how named parts fit together and the clearance to a reference; strength and moves test it. Parts can also be sawn from boards, cut from sheets or bought: you get the cut list, laser outlines, shopping list and building steps. path checks or converts an existing .scad, .stl or .3mf; path with edits changes a saved .scad."; } }

        public override Dictionary<string, object> Schema
        {
            get
            {
                Dictionary<string, object> view = P("string", "Default all; one view for a big picture");
                view["enum"] = Json.A(Views);
                Dictionary<string, object> sections = P("array", "Cuts to show, like [\"y=40\", \"z=3\"] (mm)");
                sections["items"] = Json.O("type", "string");
                return Obj("brief", P("string", "First: what the part is for, what it must fit, the sizes known so far and the look"), false,
                           "code", P("string", "OpenSCAD code, in mm"), false,
                           "path", P("string", "Instead of code: a .scad, .stl or .3mf to check, picture or convert"), false,
                           "edits", EditsSpec(), false,
                           "output", P("string", ".stl (default model.stl), .3mf, or .step for CAD programs; .svg or .dxf for a 2D shape"), false,
                           "reference", P("string", "An .stl, .3mf or .scad of what the model must fit, placed where it really is"), false,
                           "view", view, false,
                           "sections", sections, false,
                           "look_from", Triple("Direction for an extra 3D view, like [-1, -1, 0.5] (from the front left, a little above)"), false,
                           "close_up", Triple("A point [x, y, z] to zoom in on, cut open there"), false,
                           "close_up_size", P("number", "In mm (default 20)"), false,
                           "compare", P("string", "A photo or sketch of what it should look like, shown next to the model seen from look_from"), false,
                           "see_through", P("boolean", "Show hidden edges through the part"), false,
                           "strength", StrengthSpec(), false,
                           "moves", MovesSpec(), false,
                           "assembly", AssemblySpec(), false,
                           "print_in_place", P("boolean", "Only when the named parts come off the printer working, like a chain"), false,
                           "thin_wall", P("number", "Walls thinner than this are flagged, in mm (default 0.8)"), false);
            }
        }

        static Dictionary<string, object> EditsSpec()
        {
            Dictionary<string, object> d = P("array", "With path to a saved .scad: what to change in it, each {old_string, new_string}, instead of sending all the code again");
            d["items"] = Json.O("type", "object");
            return d;
        }

        static Dictionary<string, object> AssemblySpec()
        {
            Dictionary<string, object> d = P("string", "Pictures of named parts: apart pulls them apart with their names, steps draws one picture for every building step, for instructions");
            d["enum"] = Json.A("apart", "steps");
            return d;
        }

        static Dictionary<string, object> StrengthSpec()
        {
            Dictionary<string, object> hold = P("array", "Places where it is held"), loads = P("array", "Each {at: place} with kg, force or move"), d = P("object", "Test the part under load, for anything that carries, clips in or gets pulled. The guide says how places and loads are given");
            loads["items"] = Json.O("type", "object");
            d["properties"] = Json.O("hold", hold, "loads", loads, "part", P("string", "Named part to test alone"), "material", P("string"), "walls", P("number"), "infill", P("number"));
            d["required"] = Json.A("hold", "loads");
            return d;
        }

        static Dictionary<string, object> MovesSpec()
        {
            Dictionary<string, object> d = P("array", "Check that named parts move without hitting the others: [{part, turn, axis, about, slide, snap}]");
            d["items"] = Json.O("type", "object");
            return d;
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
            if (string.IsNullOrEmpty(S(a, "code")) && string.IsNullOrEmpty(path)) return "Plan the design";
            if (!string.IsNullOrEmpty(S(a, "code"))) return "Design " + ReadFileTool.Short(string.IsNullOrEmpty(output) ? "model.stl" : output);
            if (!string.IsNullOrEmpty(output)) return "Convert " + ReadFileTool.Short(path) + " to " + Path.GetExtension(output).TrimStart('.').ToUpperInvariant();
            return "Check " + ReadFileTool.Short(path);
        }

        static string Drafted(ToolContext ctx, Dictionary<string, object> a, bool fromCode, string input, string code)
        {
            if (!fromCode || string.IsNullOrEmpty(code) || code.Length < 400) return "";
            string full = input;
            if (full == null)
            {
                ToolOutcome no;
                string o = Output(ctx, S(a, "output"), "model.stl", out no);
                if (o == null) return "";
                full = Path.ChangeExtension(o, ".scad");
            }
            ctx.Session.ModelDrafts[full] = code;
            return "\nThis code is kept as a draft. Don't send all of it again: send path \"" + Rel(ctx, full) + "\" with edits for the lines that change.";
        }

        static string Again(ToolContext ctx, string scad)
        {
            string stem = Path.ChangeExtension(scad, null);
            lock (ctx.Session.ModelFiles)
                foreach (string k in ctx.Session.ModelFiles.Keys) if (string.Equals(Path.ChangeExtension(k, null), stem, StringComparison.OrdinalIgnoreCase)) return k;
            foreach (string x in new[] { ".step", ".svg", ".dxf" }) if (File.Exists(stem + x) && !File.Exists(stem + ".stl")) return stem + x;
            return stem + (File.Exists(stem + ".3mf") && !File.Exists(stem + ".stl") ? ".3mf" : ".stl");
        }

        static string Called(string file)
        {
            string n = "";
            try { n = Regex.Replace(Path.GetFileNameWithoutExtension(file ?? ""), @"[_\-\s]+", " ").Trim(); }
            catch (ArgumentException) { }
            return n.Length == 0 || n.Length > 40 || n.Equals("model", StringComparison.OrdinalIgnoreCase) ? "the model" : n.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? n : "the " + n;
        }

        sealed class Job
        {
            public ScadResult Result;
            public Mesh Mesh, Reference, Prints;
            public bool Mixed;
            public Shape2D Shape;
            public ModelCheck Check;
            public Strength Strength;
            public List<MoveCheck> Moves = new List<MoveCheck>();
            public string PartInfo;
            public List<PartBody> Bodies;
            public Plate Plate;
            public Stock Stock;
            public Together Together;
            public List<string> Made = new List<string>();
            public List<string> Infos = new List<string>();
        }

        public override ToolOutcome Run(ToolContext ctx, Dictionary<string, object> a)
        {
            string code = S(a, "code"), path = S(a, "path"), refPath = S(a, "reference");
            ToolOutcome fail;
            if (string.IsNullOrEmpty(code) && string.IsNullOrEmpty(path))
            {
                if (string.IsNullOrEmpty(S(a, "brief"))) return ToolOutcome.Fail("send brief to start a design, code (OpenSCAD), or a path to an .scad, .stl or .3mf");
                bool known = ModelGuide.Known(ctx);
                return ToolOutcome.Ok((known ? "You have the design guide above." + ModelGuide.Later(ctx, S(a, "brief")) : ModelGuide.For(S(a, "brief"))) + ModelExamples.Near(S(a, "brief"), delegate(string s) { return Shown(ctx, s); }) + SecondLook.Idea(ctx, ModelGuide.Built(S(a, "brief")) ? SecondLook.ShopMaker : SecondLook.PartMaker, ModelGuide.Built(S(a, "brief")) ? SecondLook.ShopIdea : SecondLook.PartIdea, S(a, "brief"), null) + (known ? "\n\nNow write the code." : ""), "Read the design guide");
            }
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
            List<object> edits = a.ContainsKey("edits") ? a["edits"] as List<object> : null;
            if (edits != null && edits.Count == 0) edits = null;
            if (edits != null && fromCode) return ToolOutcome.Fail("edits change a saved .scad, so send them with its path instead of code");
            string changed = null;
            string draft0 = null;
            if (!fromCode && edits != null)
            {
                string bad, full = AgentPaths.Resolve(path, ctx.Workspace, out bad);
                if (full != null && Path.GetExtension(full).Equals(".scad", StringComparison.OrdinalIgnoreCase)) ctx.Session.ModelDrafts.TryGetValue(full, out draft0);
                if (draft0 != null) input = full;
            }
            if (!fromCode)
            {
                if (input == null) input = Input(ctx, path, out fail); else fail = null;
                if (input == null) return fail;
                inputExt = Path.GetExtension(input).ToLowerInvariant();
                if (inputExt != ".scad" && !ModelShot.CanDraw(input)) return ToolOutcome.Fail("path must be an .scad, .stl, .3mf or .step file");
                baseFolder = Path.GetDirectoryName(input);
                if (inputExt == ".scad")
                {
                    try { code = draft0 ?? File.ReadAllText(input); }
                    catch (Exception e) { return ToolOutcome.Fail("could not read " + Path.GetFileName(input) + ": " + Problem(e)); }
                }
                if (edits != null)
                {
                    if (inputExt != ".scad") return ToolOutcome.Fail("edits need the path of a .scad; an .stl or .3mf is changed by new code that starts from import(\"" + Path.GetFileName(input) + "\")");
                    string wrong = EditFileTool.Change1(ctx, code, edits, Path.GetFileName(input), out changed);
                    if (wrong != null) return ToolOutcome.Fail(wrong);
                    code = changed;
                    fromCode = true;
                    if (string.IsNullOrEmpty(S(a, "output"))) a["output"] = Again(ctx, input);
                }
            }
            string refFull = null;
            if (!string.IsNullOrEmpty(refPath))
            {
                refFull = Input(ctx, refPath, out fail);
                if (refFull == null) return fail;
                string rx = Path.GetExtension(refFull).ToLowerInvariant();
                if (rx != ".scad" && !ModelShot.CanDraw(refFull)) return ToolOutcome.Fail("reference must be an .scad, .stl, .3mf or .step file");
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
            StrengthAsk load = null;
            object asked;
            if (a.TryGetValue("strength", out asked) && asked != null)
            {
                Dictionary<string, object> spec = asked as Dictionary<string, object>;
                string wrong = "strength should be an object with hold and loads";
                if (spec != null) load = StrengthAsk.Read(spec, out wrong);
                if (load == null) return ToolOutcome.Fail(wrong);
            }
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
            bool together = B(a, "print_in_place", false);
            string build = (S(a, "assembly") ?? "").Trim().ToLowerInvariant();
            if (build != "apart" && build != "steps") build = "";
            string kind = Path.GetExtension(S(a, "output") ?? "").ToLowerInvariant();
            bool lay = (fromCode || inputExt == ".scad") && !together && (kind.Length == 0 || kind == ".stl" || kind == ".3mf");
            List<MoveAsk> moves = new List<MoveAsk>();
            if (a.TryGetValue("moves", out asked) && asked != null)
            {
                string wrong;
                moves = MoveAsk.Read(asked, out wrong);
                if (moves == null) return ToolOutcome.Fail(wrong);
            }
            string told = thin.ToString(CultureInfo.InvariantCulture) + (together ? "t" : "") + refPath + "|" + (code != null ? code.Replace("\r", "").Trim() : input + "|" + RunChangeLog.Stamp(input));
            bool same = !fromCode && (told == ctx.Session.ModelTold || refPath == null && string.Equals(input, ctx.Session.ModelToldOut, StringComparison.OrdinalIgnoreCase) && RunChangeLog.Stamp(input) == ctx.Session.ModelToldStamp) && Shown(ctx, "\nsize ");
            if (same && !string.IsNullOrEmpty(S(a, "output")))
            {
                string bad, to = AgentPaths.Resolve(S(a, "output"), ctx.Workspace, out bad);
                if (to != null && string.Equals(to, ctx.Session.ModelToldOut, StringComparison.OrdinalIgnoreCase) && File.Exists(Path.ChangeExtension(input, ".scad"))) a.Remove("output"); else same = false;
            }
            if (same && string.IsNullOrEmpty(S(a, "view"))) view = "none";
            Job job;
            string it = Called(fromCode ? S(a, "output") : path);
            Action<string> now = delegate(string s) { if (ctx.Ui != null) ctx.Ui.Phase(s); };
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
                        now("Building " + it + " in 3D");
                        j.Result = Scad.Run(scadCode, baseFolder, resolve);
                        if (j.Result.Solid != null && !j.Result.Solid.IsEmpty)
                        {
                            j.Mesh = j.Result.Solid.ToMesh();
                            if (j.Result.Parts.Count > 0 || moves.Count > 0)
                            {
                                Scad.Doing = "the parts";
                                List<PartBody> bodies = PartBody.Of(j.Result.Solid, j.Result.Parts, j.Result.Ghosts);
                                foreach (PartBody b in bodies) { j.Result.Of.TryGetValue(b.Name, out b.From); j.Result.Bought.TryGetValue(b.Name, out b.Bought); }
                                if (!together) bodies = PartBody.Copies(bodies);
                                List<PartBody> real = bodies.FindAll(delegate(PartBody b) { return !b.Ghost; }), printed = real.FindAll(delegate(PartBody b) { return b.Printed; });
                                j.Bodies = bodies;
                                j.Mixed = printed.Count < real.Count;
                                if (j.Mixed) j.Stock = Stock.Of(bodies);
                                if (j.Mixed && printed.Count > 0) j.Prints = Solid.UnionAll(printed.ConvertAll(delegate(PartBody b) { return b.Solid; })).ToMesh();
                                if (real.Count > 1) j.Mesh.Colors = j.Result.Solid.Shell != null ? j.Result.Solid.Shell.Painted(delegate(int id) { return PartBody.TintOf(id, j.Result.Parts, j.Result.Ghosts); }) : j.Mesh.Colors;
                                if (!together && printed.Count > (j.Mixed ? 0 : 1)) j.Plate = Plate.Of(bodies);
                                if (real.Count > 0 && real.Count < bodies.Count)
                                {
                                    Solid ghosts = Solid.UnionAll(bodies.FindAll(delegate(PartBody b) { return b.Ghost; }).ConvertAll(delegate(PartBody b) { return b.Solid; })), kept = Solid.UnionAll(real.ConvertAll(delegate(PartBody b) { return b.Solid; }));
                                    j.Mesh = kept.ToMesh();
                                    if (real.Count > 1 && kept.Shell != null) j.Mesh.Colors = kept.Shell.Painted(delegate(int id) { return PartBody.TintOf(id, j.Result.Parts, j.Result.Ghosts); });
                                    if (refFull == null) j.Reference = ghosts.ToMesh();
                                }
                                if (j.Result.Parts.Count > 0) j.PartInfo = PartBody.Report(bodies, j.Result.Parts, j.Plate, j.Plate != null ? j.Plate.Faults : j.Made);
                                if (j.Stock != null) j.Made.AddRange(j.Stock.Faults);
                                if (real.Count > 1 && !together || !string.IsNullOrEmpty(build)) { Scad.Doing = "the building order"; j.Together = Together.Of(bodies); j.Made.AddRange(j.Together.Faults); }
                                if (moves.Count > 0) now("Testing how the parts of " + it + " move");
                                foreach (MoveAsk m in moves) { Scad.Doing = "the move of " + string.Join(" and ", m.Parts.ToArray()); j.Moves.Add(MoveCheck.Of(m, bodies)); }
                            }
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
                    now("Checking " + it + " for gaps, thin walls and overhangs");
                    if (j.Mesh != null && j.Mixed) j.Check = ModelCheck.Whole(j.Mesh, j.Reference, j.Prints == null ? null : ModelCheck.Of(j.Prints, null, thin, true, true, false, null));
                    else if (j.Mesh != null) j.Check = ModelCheck.Of(j.Mesh, j.Reference, thin, j.Plate != null, j.Result != null, lay, together && j.Bodies != null ? delegate(Vec3 at) { return PartBody.At(j.Bodies, at); } : (Func<Vec3, string>)null);
                    if (j.Mesh != null && load != null)
                    {
                        Scad.Doing = "the strength check";
                        now("Testing how much weight " + it + " holds");
                        j.Strength = Strength.Of(j.Mesh, j.Bodies, load);
                    }
                    return j;
                }, delegate() { late = (DateTime.UtcNow - began).TotalSeconds > 150; return late || (ctx.Ct != null && ctx.Ct.IsCancelled); });
            }
            catch (ScadException e) { return ToolOutcome.Fail(ScadError(code ?? "", e) + Drafted(ctx, a, fromCode, input, code)); }
            catch (OperationCanceledException)
            {
                return ToolOutcome.Fail(!late ? "stopped" : "the model took over 2.5 minutes, so it was stopped. It was working on " + (Scad.Doing ?? "the code") + ". Make that part simpler: round edges with offset_sweep, cuboid(rounding=...) or smooth(r) instead of minkowski, use a lower $fn on small details, and cut or join shapes in 2D before you extrude them." + (late ? Drafted(ctx, a, fromCode, input, code) : ""));
            }
            catch (Exception e) { return ToolOutcome.Fail(Problem(e)); }
            if (job.Mesh == null && job.Shape == null)
            {
                string why = job.Result != null && job.Result.Warnings.Count > 0 ? "\n" + string.Join("\n", job.Result.Warnings.ToArray()) : "";
                return ToolOutcome.Fail("the code made no shape" + why + Drafted(ctx, a, fromCode, input, code));
            }
            bool twoD = job.Mesh == null;
            string output = S(a, "output");
            string outFull = null, scadFull = null, none;
            if (!fromCode && !string.IsNullOrEmpty(output) && input != null && string.Equals(AgentPaths.Resolve(output, ctx.Workspace, out none), input, StringComparison.OrdinalIgnoreCase)) output = null;
            if (!string.IsNullOrEmpty(output) || fromCode)
            {
                string fallback = twoD ? "model.svg" : "model.stl";
                if (!string.IsNullOrEmpty(output))
                {
                    string ox = Path.GetExtension(output).ToLowerInvariant();
                    if (output.EndsWith("\\") || output.EndsWith("/")) output += fallback;
                    else if (ox == ".scad" || ox == "" || (!twoD && job.Mixed && (ox == ".svg" || ox == ".dxf"))) output = Path.ChangeExtension(output, Path.GetExtension(fallback));
                    ox = Path.GetExtension(output).ToLowerInvariant();
                    if (twoD && ox != ".svg" && ox != ".dxf") return ToolOutcome.Fail("the code made a 2D shape: save it as .svg or .dxf, or wrap it in linear_extrude(height) to make a solid");
                    if (!twoD && ox != ".stl" && ox != ".3mf" && ox != ".step" && ox != ".stp") return ToolOutcome.Fail("save a 3D model as .stl, .3mf or .step");
                }
                outFull = Output(ctx, output, fallback, out fail);
                if (outFull == null) return fail;
                if (fromCode)
                {
                    scadFull = Output(ctx, changed != null && string.IsNullOrEmpty(S(a, "output")) ? input : Path.ChangeExtension(outFull, ".scad"), null, out fail);
                    if (scadFull == null) return fail;
                }
            }
            List<string> partFiles = new List<string>();
            string plateFile = null, wholeFile = null;
            if (outFull != null && job.Plate != null)
            {
                string ox = Path.GetExtension(outFull).ToLowerInvariant(), root = Path.ChangeExtension(outFull, null);
                if (ox == ".stl")
                    foreach (Plate.Sheet n in job.Plate.Sheets)
                    {
                        string f = Output(ctx, root + "-" + Safe(n.Name) + ".stl", null, out fail);
                        if (f == null) return fail;
                        partFiles.Add(f);
                    }
                if (view != "none")
                {
                    plateFile = Output(ctx, root + "-plate.png", null, out fail);
                    if (plateFile == null) return fail;
                }
            }
            if (outFull != null && (job.Plate != null || job.Mixed))
            {
                string ox = Path.GetExtension(outFull).ToLowerInvariant();
                if (ox == ".stl" || ox == ".3mf")
                {
                    wholeFile = Output(ctx, Path.ChangeExtension(outFull, null) + "-assembled.3mf", null, out fail);
                    if (wholeFile == null) return fail;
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
            string loadFile = null;
            if (job.Strength != null && job.Strength.Problem == null)
            {
                loadFile = Output(ctx, stem + "-strength.png", null, out fail);
                if (loadFile == null) return fail;
            }
            List<string> moveFiles = new List<string>();
            foreach (MoveCheck m in job.Moves)
            {
                if (m.Problem != null) continue;
                string f = Output(ctx, stem + "-move" + (job.Moves.Count > 1 ? (moveFiles.Count + 1).ToString(CultureInfo.InvariantCulture) : "") + ".png", null, out fail);
                if (f == null) return fail;
                moveFiles.Add(f);
            }
            List<string> sectionFiles = new List<string>();
            if (!twoD)
                foreach (KeyValuePair<char, double> pl in planes)
                {
                    string f = Output(ctx, stem + "-section-" + pl.Key + pl.Value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', '_').Replace("-", "minus") + ".png", null, out fail);
                    if (f == null) return fail;
                    sectionFiles.Add(f);
                }
            List<string> cutFiles = new List<string>(), stepFiles = new List<string>();
            string cutsFile = null, buildFile = null, doneFile = null;
            if (outFull != null && job.Stock != null && job.Stock.Cuts.Count > 0)
            {
                foreach (string n in job.Stock.Files(Path.ChangeExtension(outFull, null)))
                {
                    string f = Output(ctx, n, null, out fail);
                    if (f == null) return fail;
                    cutFiles.Add(f);
                }
                cutsFile = Output(ctx, Path.ChangeExtension(outFull, null) + "-cuts.png", null, out fail);
                if (cutsFile == null) return fail;
            }
            if (build.Length > 0 && job.Together != null && job.Together.Stages.Count > 1)
            {
                buildFile = Output(ctx, stem + "-" + build + ".png", null, out fail);
                if (buildFile == null) return fail;
                if (build == "steps") doneFile = Output(ctx, stem + "-finished.png", null, out fail);
                for (int i = 0; build == "steps" && i < job.Together.Stages.Count && i < 24; i++)
                {
                    string f = Output(ctx, stem + "-step" + (i + 1) + ".png", null, out fail);
                    if (f == null) return fail;
                    stepFiles.Add(f);
                }
            }
            string shapeInfo = null;
            if (view != "none" || lookFile != null) now("Drawing pictures of " + it);
            try
            {
                Geo.Run(delegate()
                {
                    if (outFull != null)
                    {
                        if (twoD) job.Shape.Save(outFull);
                        else if (partFiles.Count > 0) for (int i = 0; i < partFiles.Count; i++) job.Plate.Sheets[i].Mesh.SaveStl(partFiles[i]);
                        else if (job.Plate != null && wholeFile != null) Mesh.Save3mf(outFull, job.Plate.Meshes, job.Plate.Names, job.Plate.Tints);
                        else (job.Check.Side == 0 ? job.Mesh : Plate.Laid(job.Mesh, job.Check.Side)).Save(outFull);
                        if (wholeFile != null)
                        {
                            List<PartBody> all = job.Bodies.FindAll(delegate(PartBody b) { return !b.Ghost; });
                            Mesh.Save3mf(wholeFile, all.ConvertAll(delegate(PartBody b) { return b.Mesh; }), all.ConvertAll(delegate(PartBody b) { return b.Name; }), all.ConvertAll(delegate(PartBody b) { return b.Tint == 0 ? PartBody.Tints[0] : b.Tint; }));
                        }
                        if (fromCode && !twoD && Path.GetExtension(outFull).ToLowerInvariant() == ".stl") Leftovers(ctx, outFull, partFiles, wholeFile, cutFiles);
                    }
                    if (cutsFile != null)
                    {
                        job.Stock.Save(cutFiles);
                        using (System.Drawing.Bitmap b = job.Stock.Picture()) if (b != null) b.Save(cutsFile, System.Drawing.Imaging.ImageFormat.Png); else cutsFile = null;
                    }
                    if (buildFile != null && build == "apart") using (System.Drawing.Bitmap b = Render3D.Apart(job.Together)) b.Save(buildFile, System.Drawing.Imaging.ImageFormat.Png);
                    if (buildFile != null && build == "steps")
                    {
                        using (System.Drawing.Bitmap b = Render3D.Sheet(job.Together)) b.Save(buildFile, System.Drawing.Imaging.ImageFormat.Png);
                        if (doneFile != null) using (System.Drawing.Bitmap b = Render3D.Finished(job.Together)) b.Save(doneFile, System.Drawing.Imaging.ImageFormat.Png);
                        List<System.Drawing.Bitmap> each = Render3D.Steps(job.Together, stepFiles.Count);
                        for (int i = 0; i < stepFiles.Count; i++) using (each[i]) each[i].Save(stepFiles[i], System.Drawing.Imaging.ImageFormat.Png);
                    }
                    if (plateFile != null) using (System.Drawing.Bitmap b = Render3D.Plate(job.Plate.All)) b.Save(plateFile, System.Drawing.Imaging.ImageFormat.Png);
                    if (scadFull != null) ctx.Session.ModelDrafts.Remove(scadFull);
                    if (scadFull != null) File.WriteAllText(scadFull, code.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(false));
                    if (viewsFile != null)
                    {
                        System.Drawing.Bitmap b;
                        if (twoD) b = Render3D.Shape(job.Shape, out shapeInfo);
                        else if (view == "all") b = Render3D.Views(job.Check.Shown, job.Reference, job.Check.ShownThin, 1600, 1200, xray);
                        else b = Render3D.View(job.Check.Shown, view, job.Reference, job.Check.ShownThin, 1200, 900, xray);
                        using (b) b.Save(viewsFile, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    if (lookFile != null)
                        using (System.Drawing.Bitmap b = Render3D.Look(job.Check.Shown, Vec(a, "look_from", out lookFrom) ? lookFrom : new Vec3(1, -1.25, 0.95), hasClose ? (Vec3?)closeAt : null, D(a, "close_up_size", 20), xray, job.Reference, job.Check.ShownThin))
                        {
                            if (compareFull == null) b.Save(lookFile, System.Drawing.Imaging.ImageFormat.Png);
                            else using (System.Drawing.Bitmap c = Render3D.SideBySide(compareFull, b)) c.Save(lookFile, System.Drawing.Imaging.ImageFormat.Png);
                        }
                    if (loadFile != null) using (System.Drawing.Bitmap b = Render3D.Strength(job.Strength)) b.Save(loadFile, System.Drawing.Imaging.ImageFormat.Png);
                    int shown = 0;
                    foreach (MoveCheck m in job.Moves)
                        if (m.Problem == null) using (System.Drawing.Bitmap b = Render3D.Moves(m, hasLook && compareFull == null ? (Vec3?)lookFrom : null)) b.Save(moveFiles[shown++], System.Drawing.Imaging.ImageFormat.Png);
                    for (int i = 0; i < sectionFiles.Count; i++)
                    {
                        string info;
                        using (System.Drawing.Bitmap b = Render3D.Section(job.Mesh, planes[i].Key, planes[i].Value, job.Reference, out info, 1200, 900, job.Bodies))
                            b.Save(sectionFiles[i], System.Drawing.Imaging.ImageFormat.Png);
                        sectionInfo.Add(info);
                    }
                    return 0;
                }, delegate() { return ctx.Ct != null && ctx.Ct.IsCancelled; });
            }
            catch (OperationCanceledException) { return ToolOutcome.Fail("stopped"); }
            catch (Exception e) { return ToolOutcome.Fail("could not save: " + Problem(e)); }
            if (viewsFile != null) pictures.Add(viewsFile);
            if (cutsFile != null && !same) pictures.Add(cutsFile);
            if (buildFile != null) pictures.Add(buildFile);
            if (plateFile != null) pictures.Add(plateFile);
            if (loadFile != null) pictures.Add(loadFile);
            pictures.AddRange(moveFiles);
            if (lookFile != null) pictures.Add(lookFile);
            pictures.AddRange(sectionFiles);
            StringBuilder sb = new StringBuilder();
            ToolOutcome o = ToolOutcome.Ok("", "");
            o.Paths = new List<string>();
            bool look = job.Mixed && job.Plate == null;
            string stepped = stepFiles.Count == 0 ? "" : Rel(ctx, stepFiles[0]) + " to " + Path.GetFileName(stepFiles[stepFiles.Count - 1]) + " (one picture per building step, without words, for instructions)" + (doneFile == null ? "" : ", " + Rel(ctx, doneFile) + " (the finished thing on white)");
            if (outFull != null)
            {
                List<string> made = partFiles.Count > 0 ? partFiles : new List<string> { outFull };
                sb.Append("Saved ").Append(string.Join(", ", made.ConvertAll(delegate(string f) { return Rel(ctx, f); }).ToArray()));
                if (partFiles.Count > 0) sb.Append(" (every part lies the way it prints").Append(job.Plate.Told).Append(')');
                else if (look) sb.Append(" (the whole thing; nothing of it is printed)");
                else if (wholeFile != null) sb.Append(" (every part its own object, laid out the way it prints)");
                if (wholeFile != null) sb.Append(", ").Append(Rel(ctx, wholeFile)).Append(" (put together, in colour, to look at)");
                if (cutFiles.Count > 0) sb.Append(", ").Append(string.Join(", ", cutFiles.ConvertAll(delegate(string f) { return Rel(ctx, f); }).ToArray())).Append(" (outlines to cut)");
                if (cutsFile != null) sb.Append(", ").Append(Rel(ctx, cutsFile)).Append(" (every cut part flat with its sizes and holes, for the workshop)");
                if (stepFiles.Count > 0) sb.Append(", ").Append(stepped);
                if (scadFull != null) sb.Append(" and the code as ").Append(Rel(ctx, scadFull));
                sb.Append(Rel(ctx, outFull) != outFull ? ". Folder: " + Path.GetDirectoryName(outFull) + "\n" : ".\n");
                o.Paths.AddRange(made);
                o.Paths.AddRange(cutFiles);
                if (cutsFile != null) o.Paths.Add(cutsFile);
                if (wholeFile != null) o.Paths.Add(wholeFile);
                if (scadFull != null) o.Paths.Add(scadFull);
            }
            else if (stepFiles.Count > 0) sb.Append("Saved ").Append(stepped).Append(Rel(ctx, stepFiles[0]) != stepFiles[0] ? ". Folder: " + Path.GetDirectoryName(stepFiles[0]) + "\n" : ".\n");
            if (same) sb.Append("The model is the one you had the report for, so here is only what is new:\n");
            else { ctx.Session.ModelTold = told; ctx.Session.ModelToldOut = outFull; ctx.Session.ModelToldStamp = outFull == null ? null : RunChangeLog.Stamp(outFull); }
            if (!twoD && !same)
            {
                List<string> first = new List<string>(job.Check.Faults);
                if (job.Plate != null) first.AddRange(job.Plate.Faults);
                first.AddRange(job.Made);
                foreach (MoveCheck m in job.Moves) if (m.Fault != null) first.Add(m.Fault);
                if (job.Strength != null && job.Strength.Fault != null) first.Add(job.Strength.Fault);
                sb.Append(first.Count > 0 ? "Fix first: " + string.Join("; ", first.ToArray()) + ".\n" : "The checks found nothing that has to be fixed.\n");
                if (job.Check.Support || job.Plate != null && job.Plate.Support) sb.Append("Whatever stays like that prints only with support. Then say so in your answer, and don't tell the user to turn a part over: every file already lies on the side that works best.\n");
            }
            bool draft = fromCode && outFull != null && !Shown(ctx, "Saved " + Path.GetFileNameWithoutExtension(outFull));
            string second = twoD || !fromCode || outFull == null || !SecondLook.Wanted(ctx, outFull) ? "" : Judged(ctx, job, outFull, code ?? "", viewsFile, plateFile);
            if (draft && job.Plate != null && !job.Mixed && moves.Count == 0 && !B(a, "print_in_place", false))
            {
                Vec3 whole = job.Mesh.Bounds.Size;
                if (Math.Max(whole.X, Math.Max(whole.Y, whole.Z)) < 300)
                    sb.Append("It has ").Append(job.Plate.Names.Count).Append(" parts to put together. If nothing has to open, turn or come off, and nothing needs another material, make it one piece.\n");
            }
            if (job.Result != null && !same)
            {
                foreach (string e in job.Result.Echo) sb.Append(e).Append('\n');
                foreach (string w in job.Result.Warnings) sb.Append("Warning: ").Append(w).Append('\n');
            }
            if (twoD) sb.Append(shapeInfo ?? "2D shape").Append('\n');
            else if (!same) sb.Append(job.Check.Report).Append('\n');
            if (!twoD && !same)
            {
                double grams = job.Check.Grams, tall = job.Mesh.Bounds.Size.Z;
                if (job.Plate != null) tall = job.Plate.Tall; else if (job.Check.Side > 1) tall = job.Check.Side < 4 ? job.Mesh.Bounds.Size.Y : job.Mesh.Bounds.Size.X;
                string time = job.Mixed && job.Prints == null ? null : ModelCheck.Time(grams, tall);
                if (time != null) sb.Append(time).Append('\n');
            }
            if (!twoD && !same && job.PartInfo != null) sb.Append(job.PartInfo).Append('\n');
            if (job.Stock != null && !same) sb.Append(job.Stock.Report()).Append('\n');
            if (job.Together != null && (!same || build.Length > 0)) { string order = job.Together.Report(); if (order != null) sb.Append(order).Append('\n'); }
            foreach (MoveCheck m in job.Moves) sb.Append(m.Report()).Append('\n');
            if (moves.Count > 0 && job.Moves.Count == 0) sb.Append("move: parts can only move in a model made from code with part(\"name\") { ... }\n");
            if (job.Strength != null) sb.Append(job.Strength.Report()).Append('\n');
            else if (load != null) sb.Append("strength: a 2D shape has no strength to check; extrude it first\n");
            foreach (string si in sectionInfo) sb.Append(si).Append('\n');
            if (pictures.Count > 0)
            {
                sb.Append("Pictures: ");
                for (int i = 0; i < pictures.Count; i++) sb.Append(i > 0 ? ", " : "").Append(Rel(ctx, pictures[i]));
                bool heard = !(draft && second.Length == 0) && (same || Shown(ctx, "Look at them as a product designer"));
                sb.Append(!ctx.Cfg.Vision ? ".\n" : heard ? " (shown below).\n" : " (shown below). " + (draft && second.Length == 0 ? "This is the first draft, so look at it like a picky buyer: what are the three weakest points of its shape (blocky, stubby, kinked or stacked forms, straight cuts where a curve would flow, clumsy proportions, raw edges, something that looks stuck on)? Fix those and run again before you answer, unless it is a plain technical piece nobody looks at." : "Look at them as a product designer before you answer: does it do its job and fit (sizes, gaps, the reference), does it look finished and well proportioned, " + (look ? "and can it be cut and put together like this" : "and will it print well on the side shown") + ". Fix what you find and run again; zoom in on any spot you are unsure about.") + " Put the work where the person would notice it: shape, fit, strength, how it " + (look ? "goes together" : "prints") + ". A small note above that nobody would see or feel in the finished part can stay.\n");
                o.Paths.AddRange(pictures);
                o.Images = Show(ctx, pictures, 6, 1200);
            }
            sb.Append(second);
            if (fromCode && ctx.Cfg.ContextTokens >= 16000 && !ModelGuide.Known(ctx)) sb.Append("\nYou haven't read the design guide in this chat, so here it is. Check this version against it and improve it before you answer.\n\n").Append(ModelGuide.For(code)).Append(ModelExamples.Near(Path.GetFileNameWithoutExtension(output ?? "") + " " + Remarks(code), null));
            o.Text = sb.ToString();
            if (twoD) o.Summary = "2D shape";
            else
            {
                Vec3 sz = job.Mesh.Bounds.Size;
                o.Summary = ModelCheck.Mm(sz.X) + " x " + ModelCheck.Mm(sz.Y) + " x " + ModelCheck.Mm(sz.Z) + " mm";
                if (job.Check.OverlapVolume > 0.5) o.Summary += ", overlaps the reference";
                else if (!double.IsNaN(job.Check.Clearance)) o.Summary += job.Check.Clearance <= 0.001 ? ", touches the reference" : ", " + ModelCheck.Mm(job.Check.Clearance) + " mm clearance";
                if (job.Strength != null && job.Strength.Problem == null) o.Summary += job.Strength.Safety < 1 ? ", breaks under the load" : ", holds " + job.Strength.Safety.ToString(job.Strength.Safety < 10 ? "0.0" : "0", CultureInfo.InvariantCulture) + " times the load";
            }
            return o;
        }

        static string Judged(ToolContext ctx, Job job, string file, string code, string views, string plate)
        {
            List<ImageData> pictures = Sides(job, views, plate);
            ImageData face = pictures[views != null && pictures.Count > 1 ? 1 : 0];
            StringBuilder words = new StringBuilder();
            foreach (string line in code.Replace("\r", "").Split('\n'))
            {
                string l = line.Trim();
                if (l.StartsWith("//", StringComparison.Ordinal) && words.Length < 600) words.Append(l.TrimStart('/', ' ', '-', '=')).Append(' ');
                else if (l.Length > 0) break;
            }
            string about = "The maker calls it " + Path.GetFileNameWithoutExtension(file) + (words.ToString().Trim().Length > 12 ? " and describes it like this: " + words.ToString().Trim() : "") + "\nThe pictures: " + (views != null ? "four views with sizes in mm, where grey see-through shapes only show the fit and aren't part of it; then the " : "the ") + "part alone from the front and from behind" + (plate != null ? "; last, the separate parts the way they lie on the printer." : ".");
            string who = SecondLook.Part, ask = SecondLook.PartAsk;
            if (job.Mixed)
            {
                who = who.Replace("are made on a 3D printer", "people build at home from boards, sheets, bought hardware and printed parts").Replace("modelled a part", "modelled one");
                ask = ask.Replace("the printed thing", "the finished thing");
            }
            return SecondLook.See(ctx, file, Called(file), who, ask, about, pictures, face);
        }

        static List<ImageData> Sides(Job job, string views, string plate)
        {
            List<ImageData> l = new List<ImageData>();
            string err;
            ImageData d = views != null ? ToolKit.LoadImage(views, out err) : null;
            if (d != null) l.Add(d);
            foreach (Vec3 from in new[] { new Vec3(1, -1.35, 0.6), new Vec3(-1.1, 1.2, 0.35) })
                using (System.Drawing.Bitmap b = Geo.Run(delegate() { return Render3D.Look(job.Check.Shown, from, null, 0, false, null, job.Check.ShownThin, 1100, 850); }, null)) l.Add(ImageTools.Encode(b, 1100));
            d = plate != null ? ToolKit.LoadImage(plate, out err) : null;
            if (d != null) l.Add(d);
            return l;
        }

        static void Leftovers(ToolContext ctx, string outFull, List<string> parts, string whole, List<string> cuts)
        {
            List<string> now = parts.Count > 0 ? new List<string>(parts) : new List<string> { outFull }, before;
            if (whole != null) now.Add(whole);
            now.AddRange(cuts);
            lock (ctx.Session.ModelFiles)
            {
                if (ctx.Session.ModelFiles.TryGetValue(outFull, out before))
                    foreach (string f in before)
                        if (ctx.Changes.WasMade(f) && !now.Exists(delegate(string x) { return string.Equals(x, f, StringComparison.OrdinalIgnoreCase); })) try { File.Delete(f); } catch (IOException) { }
                ctx.Session.ModelFiles[outFull] = now;
            }
        }

        static string Safe(string name)
        {
            StringBuilder s = new StringBuilder();
            foreach (char c in name) s.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : ' ');
            string r = string.Join("_", s.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return r.Length == 0 ? "part" : r.Length > 40 ? r.Substring(0, 40) : r;
        }

        static bool Shown(ToolContext ctx, string text)
        {
            if (ctx == null || ctx.Session == null) return false;
            foreach (Msg m in ctx.Session.History.ToArray())
                if (m.Role == "tool" && m.ToolName == "model_3d" && !m.Cut && m.Text.Contains(text)) return true;
            return false;
        }

        static string Remarks(string code)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string line in code.Split('\n'))
            {
                int at = line.IndexOf("//", StringComparison.Ordinal);
                if (at >= 0) sb.Append(line.Substring(at)).Append(' ');
                at = line.IndexOf("part(\"", StringComparison.Ordinal);
                if (at >= 0) sb.Append(line.Substring(at, Math.Min(40, line.Length - at))).Append(' ');
            }
            return sb.ToString();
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
}
