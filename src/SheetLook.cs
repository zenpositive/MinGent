using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinGent
{
    sealed class SheetFace
    {
        public string Name = "Calibri";
        public double Size = 11;
        public bool Bold, Italic, Underline, Strike;
        public Color Color = Color.Empty;
    }

    sealed class SheetEdge { public string Line = "thin"; public Color Color = Color.Black; }

    sealed class SheetStyle
    {
        public SheetFace Face = new SheetFace();
        public Color Fill = Color.Empty;
        public SheetEdge Left, Right, Top, Bottom;
        public string Format = "General", Align = "", Up = "bottom";
        public bool Wrap, Shrink, HasFace;
        public int Indent, Turn;
    }

    sealed class SheetJoin { public int C1, R1, C2, R2; }

    sealed class SheetRule
    {
        public List<SheetJoin> At = new List<SheetJoin>();
        public string Type = "", Op = "", Text = "", Icons = "3TrafficLights1";
        public int Rank = 10, Order, Extra = -1;
        public bool Bottom, Percent, Stop, Above = true, Equal, Flip, Alone;
        public List<SheetNode> Formulas = new List<SheetNode>();
        public List<string[]> Marks = new List<string[]>();
        public List<Color> Colors = new List<Color>();
        public double Low = double.NaN, High = double.NaN, Mid = double.NaN;
        public List<double> Values;
        public Dictionary<string, int> Seen;
    }

    sealed class SheetThing
    {
        public RectangleF At;
        public Graph Graph;
        public Bitmap Picture;
        public string Name = "", Problem;
    }

    sealed class SheetPage
    {
        public string Name = "", Part;
        public bool Hidden, Grid = true, Right2Left;
        public Color Tab = Color.Empty;
        public double Wide = 64, High = 20;
        public int FixCols, FixRows, Cols, Rows;
        public double[] X, Y;
        public SheetGrid Cells;
        public Dictionary<int, double> Widths = new Dictionary<int, double>(), Heights = new Dictionary<int, double>();
        public Dictionary<int, int> ColStyles = new Dictionary<int, int>(), RowStyles = new Dictionary<int, int>();
        public List<SheetJoin> Joins = new List<SheetJoin>();
        public Dictionary<long, SheetJoin> Joined = new Dictionary<long, SheetJoin>(MinGent.Workspace.LongKeys.Mixed);
        public List<SheetRule> Rules = new List<SheetRule>();
        public List<SheetThing> Things = new List<SheetThing>();
        public List<SheetTable> Tables = new List<SheetTable>();
        public Dictionary<SheetTable, string> Looks = new Dictionary<SheetTable, string>();

        public int ColAt(double x) { return Find(X, x); }
        public int RowAt(double y) { return Find(Y, y); }

        static int Find(double[] a, double v)
        {
            int lo = 0, hi = a.Length - 2;
            while (lo < hi) { int m = (lo + hi + 1) / 2; if (a[m] <= v) lo = m; else hi = m - 1; }
            return Math.Max(0, lo);
        }

        public RectangleF Span(int c1, int r1, int c2, int r2)
        {
            c2 = Math.Min(c2, X.Length - 2);
            r2 = Math.Min(r2, Y.Length - 1);
            c1 = Math.Min(c1, c2);
            r1 = Math.Min(r1, r2);
            return new RectangleF((float)X[c1], (float)Y[r1 - 1], (float)(X[c2 + 1] - X[c1]), (float)(Y[r2] - Y[r1 - 1]));
        }
    }

    sealed class SheetLook : IDisposable
    {
        const string S = OfficePackage.S, R = OfficePackage.R, A = OfficePackage.A, C = OfficePackage.C, XDR = OfficePackage.XDR;
        public readonly SheetBook Book;
        public readonly List<SheetStyle> Styles = new List<SheetStyle>(), Extras = new List<SheetStyle>();
        public readonly List<SheetPage> Pages = new List<SheetPage>();
        readonly Color[] theme = new Color[12];
        public Color[] Accents { get { Color[] a = new Color[6]; Array.Copy(theme, 4, a, 0, 6); return a; } }
        static readonly string[] Slots = { "lt1", "dk1", "lt2", "dk2", "accent1", "accent2", "accent3", "accent4", "accent5", "accent6", "hlink", "folHlink" };
        static readonly string[] Office = { "FFFFFF", "000000", "E7E6E6", "44546A", "4472C4", "ED7D31", "A5A5A5", "FFC000", "5B9BD5", "70AD47", "0563C1", "954F72" };
        const string Old = "000000FFFFFFFF000000FF000000FFFFFF00FF00FF00FFFF000000FFFFFFFF000000FF000000FFFFFF00FF00FF00FFFF800000008000000080808000800080008080C0C0C08080809999FF993366FFFFCCCCFFFF660066FF80800066CCCCCCFF000080FF00FFFFFF0000FFFF800080800000008080" +
            "0000FF00CCFFCCFFFFCCFFCCFFFF9999CCFFFF99CCCC99FFFFCC993366FF33CCCC99CC00FFCC00FF9900FF6600666699969696003366339966003300333300993300993366333399333333";

        public SheetLook(SheetBook b)
        {
            Book = b;
            for (int i = 0; i < 12; i++) theme[i] = Hex(Office[i]);
            foreach (OfficePackage.Rel r in b.Pkg.Rels(b.Pkg.Main))
            {
                if (r.External || !b.Pkg.Has(r.Part)) continue;
                try
                {
                    if (!r.Type.EndsWith("/theme", StringComparison.Ordinal)) continue;
                    foreach (XmlElement set in OfficeXml.All(b.Pkg.Xml(r.Part), A, "clrScheme"))
                        for (int i = 0; i < 12; i++)
                        {
                            XmlElement e = OfficeXml.Child(set, A, Slots[i]);
                            if (e == null) continue;
                            XmlElement v = OfficeXml.Child(e, A, "srgbClr"), y = OfficeXml.Child(e, A, "sysClr");
                            Color c = Hex(v != null ? v.GetAttribute("val") : y != null ? y.GetAttribute("lastClr") : "");
                            if (!c.IsEmpty) theme[i] = c;
                        }
                }
                catch (OfficeException) { }
            }
            foreach (OfficePackage.Rel r in b.Pkg.Rels(b.Pkg.Main)) if (!r.External && r.Type.EndsWith("/styles", StringComparison.Ordinal) && b.Pkg.Has(r.Part)) try { ReadStyles(b.Pkg.Xml(r.Part).DocumentElement); } catch (OfficeException) { }
            if (Styles.Count == 0) Styles.Add(new SheetStyle());
            for (int i = 0; i < b.Calc.Sheets.Count; i++) Pages.Add(ReadPage(b.Calc.Sheets[i], b.Parts[i]));
        }

        public void Dispose() { foreach (SheetPage p in Pages) foreach (SheetThing t in p.Things) if (t.Picture != null) { t.Picture.Dispose(); t.Picture = null; } }

        static Color Hex(string s)
        {
            int v;
            if (string.IsNullOrEmpty(s)) return Color.Empty;
            if (s.Length > 6) s = s.Substring(s.Length - 6);
            return s.Length == 6 && int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) ? Color.FromArgb(255, v >> 16 & 255, v >> 8 & 255, v & 255) : Color.Empty;
        }

        static Color Tinted(Color c, double t)
        {
            if (t == 0 || c.IsEmpty) return c;
            double h = c.GetHue() / 360, s = c.GetSaturation(), l = c.GetBrightness();
            l = t < 0 ? l * (1 + t) : l * (1 - t) + t;
            double q = l < .5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
            Func<double, int> part = delegate(double x) { if (x < 0) x++; if (x > 1) x--; double v = x < 1 / 6.0 ? p + (q - p) * 6 * x : x < .5 ? q : x < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - x) * 6 : p; return Math.Max(0, Math.Min(255, (int)Math.Round((s == 0 ? l : v) * 255))); };
            return Color.FromArgb(255, part(h + 1 / 3.0), part(h), part(h - 1 / 3.0));
        }

        Color Paint(XmlElement e, Color none)
        {
            if (e == null || e.GetAttribute("auto") == "1") return none;
            double tint;
            if (!double.TryParse(e.GetAttribute("tint"), NumberStyles.Float, CultureInfo.InvariantCulture, out tint)) tint = 0;
            int i;
            if (e.HasAttribute("rgb")) { Color c = Hex(e.GetAttribute("rgb")); return c.IsEmpty ? none : Tinted(c, tint); }
            if (int.TryParse(e.GetAttribute("theme"), out i) && i >= 0 && i < 12) return Tinted(theme[i], tint);
            if (int.TryParse(e.GetAttribute("indexed"), out i) && i >= 0 && i < 64) return Tinted(Hex(Old.Substring(i * 6, 6)), tint);
            return none;
        }

        static bool On(XmlElement e) { return e != null && e.GetAttribute("val") != "0" && e.GetAttribute("val") != "false" && e.GetAttribute("val") != "none"; }

        static int Int(XmlElement e, string a, int none) { int v; return e != null && int.TryParse(e.GetAttribute(a), out v) ? v : none; }

        static double Num(string s, double none) { double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : none; }

        SheetFace Face(XmlElement f)
        {
            SheetFace s = new SheetFace();
            if (f == null) return s;
            XmlElement n = OfficeXml.Child(f, S, "name"), z = OfficeXml.Child(f, S, "sz");
            if (n != null && n.GetAttribute("val").Length > 0) s.Name = n.GetAttribute("val");
            if (z != null) s.Size = Math.Max(1, Math.Min(200, Num(z.GetAttribute("val"), 11)));
            s.Bold = On(OfficeXml.Child(f, S, "b"));
            s.Italic = On(OfficeXml.Child(f, S, "i"));
            s.Underline = On(OfficeXml.Child(f, S, "u"));
            s.Strike = On(OfficeXml.Child(f, S, "strike"));
            s.Color = Paint(OfficeXml.Child(f, S, "color"), Color.Empty);
            return s;
        }

        Color Filled(XmlElement f, bool extra)
        {
            XmlElement p = f == null ? null : OfficeXml.Child(f, S, "patternFill"), g = f == null ? null : OfficeXml.Child(f, S, "gradientFill");
            if (g != null) { foreach (XmlElement s in OfficeXml.Children(g, S, "stop")) return Paint(OfficeXml.Child(s, S, "color"), Color.Empty); return Color.Empty; }
            if (p == null) return Color.Empty;
            string kind = p.GetAttribute("patternType");
            if (kind == "none") return Color.Empty;
            Color fore = Paint(OfficeXml.Child(p, S, "fgColor"), Color.Empty), back = Paint(OfficeXml.Child(p, S, "bgColor"), Color.Empty);
            if (extra) return back.IsEmpty ? fore : back;
            if (kind == "solid") return fore;
            if (kind.Length == 0) return Color.Empty;
            double part = kind == "gray125" ? .125 : kind == "gray0625" ? .0625 : kind == "lightGray" ? .25 : kind == "mediumGray" ? .5 : kind == "darkGray" ? .75 : .3;
            return GraphColors.Mix(back.IsEmpty ? Color.White : back, fore.IsEmpty ? Color.Black : fore, part);
        }

        SheetEdge Edge(XmlElement b, string side)
        {
            XmlElement e = b == null ? null : OfficeXml.Child(b, S, side);
            string line = e == null ? "" : e.GetAttribute("style");
            return line.Length == 0 || line == "none" ? null : new SheetEdge { Line = line, Color = Paint(OfficeXml.Child(e, S, "color"), Color.Black) };
        }

        static void Align(SheetStyle s, XmlElement a)
        {
            if (a == null) return;
            s.Align = a.GetAttribute("horizontal");
            if (a.HasAttribute("vertical")) s.Up = a.GetAttribute("vertical");
            s.Wrap = a.GetAttribute("wrapText") == "1" || a.GetAttribute("wrapText") == "true";
            s.Shrink = a.GetAttribute("shrinkToFit") == "1";
            s.Indent = Int(a, "indent", 0);
            s.Turn = Int(a, "textRotation", 0);
        }

        void ReadStyles(XmlElement st)
        {
            List<XmlElement> fonts = OfficeXml.Children(OfficeXml.Child(st, S, "fonts") ?? st, S, "font"), fills = OfficeXml.Children(OfficeXml.Child(st, S, "fills") ?? st, S, "fill"), borders = OfficeXml.Children(OfficeXml.Child(st, S, "borders") ?? st, S, "border");
            List<SheetFace> faces = fonts.ConvertAll<SheetFace>(Face);
            List<Color> paints = fills.ConvertAll<Color>(delegate(XmlElement f) { return Filled(f, false); });
            XmlElement xfs = OfficeXml.Child(st, S, "cellXfs"), more = OfficeXml.Child(st, S, "dxfs");
            if (xfs != null)
                foreach (XmlElement x in OfficeXml.Children(xfs, S, "xf"))
                {
                    int f = Int(x, "fontId", 0), p = Int(x, "fillId", 0), b = Int(x, "borderId", 0);
                    SheetStyle s = new SheetStyle();
                    if (f >= 0 && f < faces.Count) s.Face = faces[f];
                    if (p >= 0 && p < paints.Count) s.Fill = paints[p];
                    XmlElement e = b >= 0 && b < borders.Count ? borders[b] : null;
                    s.Left = Edge(e, "left"); s.Right = Edge(e, "right"); s.Top = Edge(e, "top"); s.Bottom = Edge(e, "bottom");
                    s.Format = Styles.Count < Book.Formats.Count ? Book.Formats[Styles.Count] : "General";
                    Align(s, OfficeXml.Child(x, S, "alignment"));
                    Styles.Add(s);
                }
            if (more != null)
                foreach (XmlElement x in OfficeXml.Children(more, S, "dxf"))
                {
                    SheetStyle s = new SheetStyle { Format = "" };
                    XmlElement f = OfficeXml.Child(x, S, "font"), b = OfficeXml.Child(x, S, "border"), n = OfficeXml.Child(x, S, "numFmt");
                    if (f != null) { s.Face = Face(f); s.HasFace = true; }
                    s.Fill = Filled(OfficeXml.Child(x, S, "fill"), true);
                    s.Left = Edge(b, "left"); s.Right = Edge(b, "right"); s.Top = Edge(b, "top"); s.Bottom = Edge(b, "bottom");
                    if (n != null) s.Format = n.GetAttribute("formatCode");
                    Extras.Add(s);
                }
        }

        static XmlReader Open(byte[] b) { return XmlReader.Create(new MemoryStream(b), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }); }

        public static double Px(double w) { return Math.Truncate((256 * w + Math.Truncate(128 / 7.0)) / 256 * 7); }

        public static double Line(double size) { return Math.Max(Math.Round(size * 1.3125 / .75), 1); }

        static List<SheetJoin> Areas(string s)
        {
            List<SheetJoin> l = new List<SheetJoin>();
            foreach (string p in (s ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] q = p.Split(':');
                SheetJoin j = new SheetJoin();
                if (!BookEdit.ParseRef(q[0], out j.C1, out j.R1)) continue;
                j.C2 = j.C1; j.R2 = j.R1;
                if (q.Length == 2 && !BookEdit.ParseRef(q[1], out j.C2, out j.R2)) continue;
                l.Add(j);
            }
            return l;
        }

        SheetPage ReadPage(SheetGrid g, string part)
        {
            SheetPage p = new SheetPage { Name = g.Name, Part = part, Hidden = g.Hidden, Cells = g };
            XmlDocument doc = new XmlDocument { XmlResolver = null };
            string drawing = null;
            HashSet<int> gone = new HashSet<int>(), lost = new HashSet<int>();
            using (XmlReader r = Open(Book.Pkg.Bytes(part)))
            {
                r.Read();
                int row = 0;
                while (!r.EOF)
                {
                    if (r.NodeType != XmlNodeType.Element) { r.Read(); continue; }
                    string n = r.LocalName;
                    if (n == "c") { r.Skip(); continue; }
                    if (n == "row")
                    {
                        int at;
                        row = int.TryParse(r.GetAttribute("r"), out at) ? at : row + 1;
                        double h = Num(r.GetAttribute("ht"), -1);
                        if (h >= 0) p.Heights[row] = Math.Round(h / .75);
                        if (r.GetAttribute("hidden") == "1" || r.GetAttribute("hidden") == "true") lost.Add(row);
                        if (r.GetAttribute("customFormat") == "1" && int.TryParse(r.GetAttribute("s"), out at)) p.RowStyles[row] = at;
                        r.Read();
                        continue;
                    }
                    if (n == "sheetPr" || n == "sheetViews" || n == "sheetFormatPr" || n == "cols" || n == "mergeCells" || n == "conditionalFormatting" || n == "drawing")
                    {
                        XmlElement e = (XmlElement)doc.ReadNode(r);
                        if (n == "sheetPr") p.Tab = Paint(OfficeXml.Child(e, S, "tabColor"), Color.Empty);
                        else if (n == "drawing") drawing = e.GetAttribute("id", R);
                        else if (n == "sheetViews")
                        {
                            XmlElement v = OfficeXml.Child(e, S, "sheetView"), pane = v == null ? null : OfficeXml.Child(v, S, "pane");
                            if (v == null) continue;
                            p.Grid = v.GetAttribute("showGridLines") != "0" && v.GetAttribute("showGridLines") != "false";
                            p.Right2Left = v.GetAttribute("rightToLeft") == "1";
                            if (pane != null && pane.GetAttribute("state").StartsWith("frozen", StringComparison.Ordinal)) { p.FixCols = (int)Num(pane.GetAttribute("xSplit"), 0); p.FixRows = (int)Num(pane.GetAttribute("ySplit"), 0); }
                        }
                        else if (n == "sheetFormatPr")
                        {
                            double w = Num(e.GetAttribute("defaultColWidth"), -1), h = Num(e.GetAttribute("defaultRowHeight"), -1), b = Num(e.GetAttribute("baseColWidth"), 8);
                            p.Wide = w > 0 ? Px(w) : b == 8 ? 64 : Math.Ceiling((b * 7 + 5) / 8) * 8;
                            if (h > 0) p.High = Math.Round(h / .75);
                        }
                        else if (n == "cols")
                            foreach (XmlElement c in OfficeXml.Children(e, S, "col"))
                            {
                                int a = Int(c, "min", 1) - 1, b = Math.Min(Int(c, "max", 1) - 1, 16383);
                                double w = Num(c.GetAttribute("width"), -1);
                                bool hide = c.GetAttribute("hidden") == "1" || c.GetAttribute("hidden") == "true";
                                int st = Int(c, "style", 0);
                                for (int i = a; i <= Math.Min(b, a + 2000); i++) { if (w >= 0) p.Widths[i] = Px(w); if (hide) gone.Add(i); if (st > 0) p.ColStyles[i] = st; }
                            }
                        else if (n == "mergeCells") foreach (XmlElement m in OfficeXml.Children(e, S, "mergeCell")) p.Joins.AddRange(Areas(m.GetAttribute("ref")));
                        else Condition(p, e);
                        continue;
                    }
                    r.Read();
                }
            }
            foreach (SheetJoin j in p.Joins) if ((j.R2 - j.R1 + 1L) * (j.C2 - j.C1 + 1L) < 40000) for (int y = j.R1; y <= j.R2; y++) for (int x = j.C1; x <= j.C2; x++) p.Joined[SheetGrid.Key(x, y)] = j;
            foreach (SheetTable t in Book.Calc.Tables) if (t.Sheet == g) p.Tables.Add(t);
            foreach (OfficePackage.Rel rel in Book.Pkg.Rels(part))
                if (!rel.External && rel.Type.EndsWith("/table", StringComparison.Ordinal) && Book.Pkg.Has(rel.Part))
                {
                    XmlElement t = Book.Pkg.Xml(rel.Part).DocumentElement, i = OfficeXml.Child(t, S, "tableStyleInfo");
                    foreach (SheetTable x in p.Tables) if (x.Name == t.GetAttribute("displayName")) p.Looks[x] = i == null ? "" : i.GetAttribute("name") + (i.GetAttribute("showRowStripes") == "1" ? "+" : "");
                }
            Sort(p);
            List<XmlElement> anchors = new List<XmlElement>();
            OfficePackage.Rel dr = drawing == null ? null : Book.Pkg.RelById(part, drawing);
            if (dr != null && !dr.External && Book.Pkg.Has(dr.Part)) foreach (XmlNode n in Book.Pkg.Xml(dr.Part).DocumentElement.ChildNodes) if (n is XmlElement && n.LocalName.EndsWith("Anchor", StringComparison.Ordinal)) anchors.Add((XmlElement)n);
            int cols = Math.Max(g.Cols + 6, 26), rows = Math.Max(g.Rows + 20, 60);
            foreach (XmlElement a in anchors) foreach (string k in new[] { "from", "to" }) { XmlElement e = OfficeXml.Child(a, XDR, k); if (e == null) continue; cols = Math.Max(cols, Mark(e, "col") + 14); rows = Math.Max(rows, Mark(e, "row") + 26); }
            p.Cols = Math.Min(cols, 16384);
            p.Rows = Math.Min(rows, 1048576);
            p.X = new double[p.Cols + 1];
            for (int i = 0; i < p.Cols; i++) { double w; p.X[i + 1] = p.X[i] + (gone.Contains(i) ? 0 : p.Widths.TryGetValue(i, out w) ? w : p.Wide); }
            Tall(p);
            p.Y = new double[p.Rows + 1];
            for (int i = 1; i <= p.Rows; i++) { double h; p.Y[i] = p.Y[i - 1] + (lost.Contains(i) ? 0 : p.Heights.TryGetValue(i, out h) ? h : p.High); }
            p.FixCols = Math.Min(p.FixCols, p.Cols);
            p.FixRows = Math.Min(p.FixRows, p.Rows);
            foreach (XmlElement a in anchors) { SheetThing t = Thing(p, a, dr.Part); if (t != null) p.Things.Add(t); }
            return p;
        }

        static int Mark(XmlElement e, string k) { XmlElement x = OfficeXml.Child(e, XDR, k); int v; return x != null && int.TryParse(x.InnerText.Trim(), out v) ? v : 0; }

        void Tall(SheetPage p)
        {
            int seen = 0;
            using (Bitmap b = new Bitmap(1, 1))
            using (Graphics q = Graphics.FromImage(b))
            using (SheetFonts fonts = new SheetFonts(1))
            {
                Dictionary<int, double> need = new Dictionary<int, double>();
                foreach (KeyValuePair<long, SheetCell> kv in p.Cells.Cells)
                {
                    SheetCell c = kv.Value;
                    if (c.Value == null) continue;
                    SheetStyle s = Of(c.Style);
                    int col = (int)(kv.Key & 0xFFFFF), row = (int)(kv.Key >> 20);
                    bool wrap = s.Wrap && c.Value is string;
                    if (p.Heights.ContainsKey(row) || !wrap && s.Face.Size <= 11.5 || ++seen > 20000) continue;
                    double h = Line(s.Face.Size);
                    if (wrap)
                    {
                        SheetJoin j;
                        if (p.Joined.TryGetValue(kv.Key, out j)) continue;
                        double w = (p.X[col + 1] - p.X[col] - 6 - s.Indent * 9) * .96;
                        if (w > 8) h = Math.Max(1, fonts.Lines(q, (string)c.Value, s.Face, (float)w).Count) * Line(s.Face.Size);
                    }
                    double had;
                    if (h > p.High && (!need.TryGetValue(row, out had) || h > had)) need[row] = Math.Min(h, 546);
                }
                foreach (KeyValuePair<int, double> kv in need) p.Heights[kv.Key] = kv.Value;
            }
        }

        public SheetStyle Of(int i) { return i >= 0 && i < Styles.Count ? Styles[i] : Styles[0]; }

        void Condition(SheetPage p, XmlElement e)
        {
            List<SheetJoin> at = Areas(e.GetAttribute("sqref"));
            if (at.Count == 0) return;
            foreach (XmlElement r in OfficeXml.Children(e, S, "cfRule"))
            {
                SheetRule x = new SheetRule { At = at, Type = r.GetAttribute("type"), Op = r.GetAttribute("operator"), Text = r.GetAttribute("text"), Order = Int(r, "priority", 0), Extra = Int(r, "dxfId", -1), Rank = Int(r, "rank", 10), Bottom = r.GetAttribute("bottom") == "1", Percent = r.GetAttribute("percent") == "1", Stop = r.GetAttribute("stopIfTrue") == "1", Above = r.GetAttribute("aboveAverage") != "0", Equal = r.GetAttribute("equalAverage") == "1" };
                foreach (XmlElement f in OfficeXml.Children(r, S, "formula")) try { x.Formulas.Add(SheetParser.Parse(f.InnerText, at[0].C1, at[0].R1)); } catch (FormulaException) { x.Formulas.Add(null); }
                foreach (string k in new[] { "colorScale", "dataBar", "iconSet" })
                {
                    XmlElement h = OfficeXml.Child(r, S, k);
                    if (h == null) continue;
                    if (h.HasAttribute("iconSet")) x.Icons = h.GetAttribute("iconSet");
                    x.Flip = h.GetAttribute("reverse") == "1";
                    x.Alone = h.GetAttribute("showValue") == "0";
                    foreach (XmlElement v in OfficeXml.Children(h, S, "cfvo")) x.Marks.Add(new[] { v.GetAttribute("type"), v.GetAttribute("val") });
                    foreach (XmlElement v in OfficeXml.Children(h, S, "color")) x.Colors.Add(Paint(v, Color.Gray));
                }
                p.Rules.Add(x);
            }
        }

        static void Sort(SheetPage p) { p.Rules.Sort(delegate(SheetRule a, SheetRule b) { return a.Order.CompareTo(b.Order); }); }

        SheetThing Thing(SheetPage p, XmlElement a, string part)
        {
            SheetThing t = new SheetThing();
            XmlElement from = OfficeXml.Child(a, XDR, "from"), to = OfficeXml.Child(a, XDR, "to"), ext = OfficeXml.Child(a, XDR, "ext"), pos = OfficeXml.Child(a, XDR, "pos");
            Func<XmlElement, PointF> at = delegate(XmlElement e)
            {
                int c = Math.Min(Mark(e, "col"), p.Cols - 1), r = Math.Min(Mark(e, "row"), p.Rows - 1);
                return new PointF((float)(p.X[c] + Mark(e, "colOff") / 9525.0), (float)(p.Y[r] + Mark(e, "rowOff") / 9525.0));
            };
            PointF one = from != null ? at(from) : pos != null ? new PointF((float)(Num(pos.GetAttribute("x"), 0) / 9525), (float)(Num(pos.GetAttribute("y"), 0) / 9525)) : PointF.Empty;
            if (to != null) { PointF two = at(to); t.At = new RectangleF(one.X, one.Y, Math.Max(1, two.X - one.X), Math.Max(1, two.Y - one.Y)); }
            else if (ext != null) t.At = new RectangleF(one.X, one.Y, (float)(Num(ext.GetAttribute("cx"), 0) / 9525), (float)(Num(ext.GetAttribute("cy"), 0) / 9525));
            else return null;
            List<XmlElement> name = new List<XmlElement>();
            foreach (XmlElement e in a.GetElementsByTagName("cNvPr", XDR)) name.Add(e);
            if (name.Count > 0) t.Name = name[0].GetAttribute("name");
            foreach (XmlElement e in a.GetElementsByTagName("chart", C))
            {
                OfficePackage.Rel r = Book.Pkg.RelById(part, e.GetAttribute("id", R));
                if (r == null || r.External || !Book.Pkg.Has(r.Part)) return null;
                try { t.Graph = SheetGraph.Read(Book.Pkg.Xml(r.Part), Accents, this, out t.Problem); } catch (OfficeException ex) { t.Problem = ex.Message; }
                return t;
            }
            foreach (XmlElement e in a.GetElementsByTagName("blip", A))
            {
                OfficePackage.Rel r = Book.Pkg.RelById(part, e.GetAttribute("embed", R));
                if (r == null || r.External || !Book.Pkg.Has(r.Part)) return null;
                try { using (MemoryStream m = new MemoryStream(Book.Pkg.Bytes(r.Part))) using (Image i = Image.FromStream(m)) t.Picture = new Bitmap(i); } catch (Exception) { return null; }
                return t;
            }
            return null;
        }
    }

    static class SheetGraph
    {
        const string C = OfficePackage.C, A = OfficePackage.A;
        static readonly string[] Tokens = { "bg1", "tx1", "bg2", "tx2", "accent1", "accent2", "accent3", "accent4", "accent5", "accent6" };

        static string Colour(Color[] accents, XmlElement ser)
        {
            XmlElement sp = ser == null ? null : OfficeXml.Child(ser, C, "spPr");
            if (sp == null) return null;
            XmlElement fill = OfficeXml.Child(sp, A, "solidFill"), ln = OfficeXml.Child(sp, A, "ln");
            if (fill == null && ln != null) fill = OfficeXml.Child(ln, A, "solidFill");
            if (fill == null) return null;
            XmlElement rgb = OfficeXml.Child(fill, A, "srgbClr"), tok = OfficeXml.Child(fill, A, "schemeClr");
            if (rgb != null) return "#" + rgb.GetAttribute("val");
            int i = tok == null ? -1 : Array.IndexOf(Tokens, tok.GetAttribute("val"));
            if (i < 4) return null;
            Color c = accents[i - 4];
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        static List<object> Live(SheetLook k, XmlElement holder, bool words, out string code)
        {
            code = null;
            List<object> l = new List<object>();
            if (holder == null) return l;
            List<XmlElement> f = k == null ? new List<XmlElement>() : OfficeXml.All(holder, C, "f");
            foreach (XmlElement x in f)
            {
                SheetNode n;
                try { n = SheetParser.Parse(x.InnerText, 0, 1); } catch (FormulaException) { continue; }
                foreach (SheetNode q in n.Kind == SheetNode.Union ? n.Args : new[] { n })
                {
                    SheetGrid g = q.Kind != SheetNode.Ref || q.Sheet == null ? null : k.Book.Calc.Sheet(q.Sheet);
                    if (g == null) continue;
                    int c1 = q.C1 + 0, c2 = q.Area ? q.C2 : q.C1, r1 = q.AR1 ? q.R1 : q.R1 + 1, r2 = q.Area ? q.AR2 ? q.R2 : q.R2 + 1 : r1;
                    for (int r = Math.Min(r1, r2); r <= Math.Max(r1, r2) && l.Count < 5000; r++)
                        for (int c = Math.Min(c1, c2); c <= Math.Max(c1, c2); c++)
                        {
                            SheetCell s = g.At(c, r);
                            string fmt = s == null ? "General" : k.Of(s.Style).Format, col;
                            if (code == null && s != null && s.Value is double && fmt != "General") code = fmt;
                            if (words) l.Add(s == null ? "" : CellFormat.Show(s.Value, fmt, CultureInfo.InvariantCulture, out col).Replace("\u0002", "").Trim()); else l.Add(s != null && s.Value is double ? s.Value : null);
                        }
                }
            }
            if (l.Count > 0) return l;
            foreach (string kind in new[] { "strCache", "numCache", "strLit", "numLit" })
                foreach (XmlElement cache in OfficeXml.All(holder, C, kind))
                {
                    XmlElement count = OfficeXml.Child(cache, C, "ptCount"), fmt = OfficeXml.Child(cache, C, "formatCode");
                    if (fmt != null) code = fmt.InnerText;
                    int n = 0;
                    if (count != null) int.TryParse(count.GetAttribute("val"), out n);
                    for (int i = 0; i < Math.Min(n, 5000); i++) l.Add(words ? "" : null);
                    foreach (XmlElement pt in OfficeXml.Children(cache, C, "pt"))
                    {
                        int i;
                        double d;
                        XmlElement v = OfficeXml.Child(pt, C, "v");
                        if (v == null || !int.TryParse(pt.GetAttribute("idx"), out i) || i < 0 || i >= l.Count) continue;
                        if (words) l[i] = v.InnerText; else if (double.TryParse(v.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) l[i] = d;
                    }
                    return l;
                }
            foreach (XmlElement v in OfficeXml.Children(holder, C, "v")) l.Add(v.InnerText);
            return l;
        }

        static string Val(XmlElement e, string name) { XmlElement x = OfficeXml.Child(e, C, name); return x == null ? "" : x.GetAttribute("val"); }

        static bool Flat(List<object> v, out double at)
        {
            at = double.NaN;
            foreach (object o in v) { if (!(o is double)) continue; if (!double.IsNaN(at) && at != (double)o) return false; at = (double)o; }
            return !double.IsNaN(at) && v.Count > 1;
        }

        public static Graph Read(XmlDocument d, Color[] accents, SheetLook k, out string problem)
        {
            problem = null;
            XmlElement area = OfficeXml.Path(d.DocumentElement, C, "chart", "plotArea");
            if (area == null) { problem = "The chart is empty."; return null; }
            List<XmlElement> plots = new List<XmlElement>();
            foreach (XmlNode n in area.ChildNodes) if (n is XmlElement && n.LocalName.EndsWith("Chart", StringComparison.Ordinal) && OfficeXml.Children((XmlElement)n, C, "ser").Count > 0) plots.Add((XmlElement)n);
            if (plots.Count == 0) { problem = "The chart is empty."; return null; }
            XmlElement p = plots[0];
            string kind = p.LocalName.Replace("3D", ""), group = Val(p, "grouping"), type = kind == "barChart" ? group == "percentStacked" ? "share" : group == "stacked" ? "stacked" : Val(p, "barDir") == "bar" ? "row" : "column" : kind == "lineChart" || kind == "radarChart" || kind == "stockChart" ? "line" : kind == "areaChart" ? "area" : kind == "pieChart" || kind == "ofPieChart" ? "pie" : kind == "doughnutChart" ? "donut" : "scatter", code = null, c;
            List<object> labels = new List<object>(), series = new List<object>(), rules = new List<object>();
            bool xy = type == "scatter";
            int guess = -1;
            Dictionary<string, object> o = new Dictionary<string, object> { { "type", type } };
            foreach (XmlElement plot in plots)
                foreach (XmlElement s in OfficeXml.Children(plot, C, "ser"))
                {
                    string f;
                    List<object> name = Live(k, OfficeXml.Child(s, C, "tx"), true, out f), v = Live(k, OfficeXml.Child(s, C, xy ? "yVal" : "val"), false, out f), x = Live(k, OfficeXml.Child(s, C, xy ? "xVal" : "cat"), !xy, out c);
                    if (code == null) code = f;
                    double level;
                    if (plot != p && !xy && plot.LocalName == "lineChart" && Flat(v, out level)) { rules.Add(new Dictionary<string, object> { { "at", level }, { "name", name.Count > 0 ? name[0] as string ?? "" : "" } }); continue; }
                    if (type == "line") foreach (XmlElement pt in OfficeXml.Children(s, C, "dPt")) { int i; if (OfficeXml.All(pt, A, "prstDash").Count > 0 && int.TryParse(Val(pt, "idx"), out i) && (guess < 0 || i < guess)) guess = i; }
                    if (!xy && x.Count > labels.Count) labels = x;
                    Dictionary<string, object> one = new Dictionary<string, object> { { "name", name.Count > 0 ? string.Join(" ", name.ConvertAll<string>(delegate(object q) { return q as string ?? ""; }).ToArray()) : "" }, { "values", v } };
                    if (xy) { one["x"] = x; one["y"] = v; one.Remove("values"); }
                    string col = Colour(accents, s) ?? ColorTranslator.ToHtml(accents[series.Count % 6]);
                    if (type != "pie" && type != "donut") one["color"] = col;
                    if (type == "pie" || type == "donut")
                    {
                        List<object> slices = new List<object>();
                        foreach (XmlElement pt in OfficeXml.Children(s, C, "dPt")) slices.Add(Colour(accents, pt));
                        for (int i = 0; i < v.Count; i++) if (i >= slices.Count) slices.Add(ColorTranslator.ToHtml(accents[i % 6])); else if (slices[i] == null) slices[i] = ColorTranslator.ToHtml(accents[i % 6]);
                        o["colors"] = slices;
                    }
                    if (type == "column" || type == "row")
                    {
                        List<object> mark = new List<object>();
                        List<XmlElement> pts = OfficeXml.Children(s, C, "dPt");
                        if (pts.Count > 0 && pts.Count < v.Count && OfficeXml.Children(plot, C, "ser").Count == 1) { HashSet<int> calm = new HashSet<int>(); foreach (XmlElement pt in pts) { int i; if (int.TryParse(Val(pt, "idx"), out i)) calm.Add(i); } for (int i = 0; i < Math.Min(v.Count, labels.Count); i++) if (!calm.Contains(i)) mark.Add(labels[i]); }
                        if (mark.Count > 0) o["highlight"] = mark;
                    }
                    if (v.Count > 0) series.Add(one);
                }
            if (series.Count == 0) { problem = "The chart is empty."; return null; }
            if (rules.Count > 0) o["rules"] = rules;
            if (guess > 0 && guess < labels.Count) o["forecast"] = labels[guess];
            if (plots.Count > 1 && rules.Count == 0) { o["split"] = true; o["own_scales"] = true; if (type != "line") o["type"] = "line"; }
            if (!xy) o["labels"] = labels;
            o["series"] = series;
            string title = "", note = "";
            XmlElement holder = OfficeXml.Path(d.DocumentElement, C, "chart", "title");
            if (holder != null) foreach (XmlElement line in OfficeXml.All(holder, A, "p")) { string words = ""; foreach (XmlElement t in OfficeXml.All(line, A, "t")) words += t.InnerText; if (title.Length == 0) title = words; else if (words.Length > 0) note += (note.Length > 0 ? " " : "") + words; }
            if (note.Length > 0) o["note"] = note;
            if (title.Length == 0 && holder != null) { List<object> t = Live(k, holder, true, out c); if (t.Count > 0) title = t[0] as string ?? ""; }
            if (title.Length > 0) o["title"] = title;
            if (code != null && code != "General")
            {
                Match m = Regex.Match(code, "\"([^\"]+)\"|\\[\\$([^\\]-]+)|([$\u20AC\u00A3\u00A5])");
                bool part = Regex.Replace(code, "\"[^\"]*\"", "").IndexOf('%') >= 0;
                string unit = part ? "%" : m.Success ? (m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value).Trim() : "";
                if (part) foreach (object s in series) { List<object> v = (List<object>)((Dictionary<string, object>)s)[xy ? "y" : "values"]; for (int i = 0; i < v.Count; i++) if (v[i] is double) v[i] = Math.Round((double)v[i] * 100, 6); }
                int digit = code.IndexOfAny(new[] { '0', '#', '?' }), sign = m.Success ? m.Index : -1;
                if (unit.Length > 0 && unit.Length < 8) o["unit"] = unit == "%" || digit < 0 || sign < 0 ? unit : sign > digit ? " " + unit : unit + " ";
            }
            return Graph.Make(o, out problem);
        }
    }
}
