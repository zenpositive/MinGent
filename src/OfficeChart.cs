using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;

namespace MinGent
{
    class OfficeChartSpec
    {
        public string Type = "bar", Title = "", Format;
        public List<string> Labels = new List<string>();
        public List<string> Names = new List<string>();
        public List<double[]> Values = new List<double[]>();
        public List<double[]> Xs = new List<double[]>();
        public List<string> Colors = new List<string>();

        public bool Scatter { get { return Type == "scatter"; } }
        public bool Round { get { return Type == "pie" || Type == "donut"; } }
        public bool Native { get { return Array.IndexOf(new[] { "bar", "column", "hbar", "stacked", "line", "area", "pie", "donut", "scatter" }, Type) >= 0; } }

        public static OfficeChartSpec Parse(string json, out string problem)
        {
            problem = null;
            object o = Json.TryParse(json ?? "");
            if (!(o is Dictionary<string, object>)) { problem = "the chart block is not JSON"; return null; }
            return From((Dictionary<string, object>)o, out problem);
        }

        public static OfficeChartSpec From(Dictionary<string, object> o, out string problem)
        {
            problem = null;
            OfficeChartSpec c = new OfficeChartSpec();
            c.Type = (Json.Str(o, "type") ?? "bar").Trim().ToLowerInvariant();
            if (c.Type == "doughnut") c.Type = "donut";
            if (c.Type == "horizontal" || c.Type == "barh") c.Type = "hbar";
            c.Title = Json.Str(o, "title") ?? "";
            c.Format = Json.Str(o, "format");
            List<object> labels = OfficeArgs.List(o, "labels");
            if (labels != null) foreach (object l in labels) c.Labels.Add(l == null ? "" : Convert.ToString(l, CultureInfo.InvariantCulture));
            List<object> series = OfficeArgs.List(o, "series");
            if (series == null)
            {
                List<object> vals = OfficeArgs.List(o, "values");
                if (vals != null) series = new List<object> { new Dictionary<string, object> { { "name", Json.Str(o, "name") ?? "" }, { "values", vals } } };
            }
            if (series == null || series.Count == 0) { problem = "the chart has no series"; return null; }
            foreach (object s in series)
            {
                if (!(s is Dictionary<string, object>)) { problem = "each series should look like {\"name\": \"2026\", \"values\": [1, 2, 3]}"; return null; }
                c.Names.Add(Json.Str(s, "name") ?? "Series " + (c.Names.Count + 1));
                c.Values.Add(Nums(Json.Get(s, c.Scatter && Json.Get(s, "y") != null ? "y" : "values") ?? Json.Get(s, "data")));
                c.Xs.Add(c.Scatter ? Nums(Json.Get(s, "x")) : null);
                c.Colors.Add(Json.Str(s, "color") ?? Json.Str(s, "colour"));
            }
            int n = 0;
            foreach (double[] v in c.Values) n = Math.Max(n, v.Length);
            if (n == 0) { problem = "the chart has no values"; return null; }
            if (!c.Scatter) while (c.Labels.Count < n) c.Labels.Add((c.Labels.Count + 1).ToString(CultureInfo.InvariantCulture));
            if (c.Round && c.Values.Count > 1) { c.Values.RemoveRange(1, c.Values.Count - 1); c.Names.RemoveRange(1, c.Names.Count - 1); c.Xs.RemoveRange(1, c.Xs.Count - 1); c.Colors.Clear(); }
            return c;
        }

        static double[] Nums(object o)
        {
            List<object> l = o as List<object>;
            if (l == null) return new double[0];
            double[] r = new double[l.Count];
            for (int i = 0; i < l.Count; i++)
            {
                object v = l[i];
                if (v is double) r[i] = (double)v;
                else if (v is long) r[i] = (long)v;
                else if (v is int) r[i] = (int)v;
                else
                {
                    double d;
                    r[i] = v != null && double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN;
                }
            }
            return r;
        }

        public Workspace.Chart ToChart()
        {
            string t = Type == "column" ? "bar" : Type;
            Workspace.Chart ch = new Workspace.Chart(t, Title);
            ch.Accent = "";
            if (!Scatter) ch.Labels = Labels.ToArray();
            string[] colors = OfficeChart.SeriesColors(this, null, null);
            for (int i = 0; i < Values.Count; i++)
            {
                if (Scatter && Xs[i] != null && Xs[i].Length > 0) ch.Add(Names[i], Xs[i], Values[i]);
                else ch.Add(Names[i], Values[i]);
                if (!Round) ch.Series[ch.Series.Count - 1].Color = "#" + colors[i];
            }
            if (!string.IsNullOrEmpty(Format)) ch.Format = Format;
            return ch;
        }

        public byte[] Workbook()
        {
            XlsxSheet s = new XlsxSheet();
            s.Name = "Sheet1";
            s.Header = true;
            List<XlsxCell> head = new List<XlsxCell>();
            if (Scatter)
            {
                for (int i = 0; i < Values.Count; i++)
                {
                    head.Add(new XlsxCell { Kind = XlsxCell.Text, Value = Names[i] + " x", Bold = true });
                    head.Add(new XlsxCell { Kind = XlsxCell.Text, Value = Names[i], Bold = true });
                }
            }
            else
            {
                head.Add(new XlsxCell { Kind = XlsxCell.Text, Value = "", Bold = true });
                foreach (string n in Names) head.Add(new XlsxCell { Kind = XlsxCell.Text, Value = n, Bold = true });
            }
            s.Rows.Add(head);
            int rows = Points;
            for (int r = 0; r < rows; r++)
            {
                List<XlsxCell> row = new List<XlsxCell>();
                if (Scatter)
                    for (int i = 0; i < Values.Count; i++) { row.Add(Cell(Xs[i], r)); row.Add(Cell(Values[i], r)); }
                else
                {
                    row.Add(new XlsxCell { Kind = XlsxCell.Text, Value = r < Labels.Count ? Labels[r] : "" });
                    foreach (double[] v in Values) row.Add(Cell(v, r));
                }
                s.Rows.Add(row);
            }
            return XlsxWriter.Build(new List<XlsxSheet> { s }, Title.Length > 0 ? Title : "Chart data");
        }

        static XlsxCell Cell(double[] v, int r)
        {
            if (v == null || r >= v.Length || double.IsNaN(v[r])) return new XlsxCell { Kind = XlsxCell.Empty };
            return new XlsxCell { Kind = XlsxCell.Number, Num = v[r], Value = v[r].ToString("R", CultureInfo.InvariantCulture) };
        }

        public int Points
        {
            get
            {
                int n = Scatter ? 0 : Labels.Count;
                foreach (double[] v in Values) n = Math.Max(n, v.Length);
                return n;
            }
        }
    }

    static class OfficeChart
    {
        public const string C = "http://schemas.openxmlformats.org/drawingml/2006/chart";
        const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        public static string[] SeriesColors(OfficeChartSpec c, string accent, string[] extra)
        {
            List<System.Drawing.Color> taken = new List<System.Drawing.Color>();
            System.Drawing.Color[] own = new System.Drawing.Color[c.Values.Count];
            for (int i = 0; i < own.Length; i++)
            {
                own[i] = Workspace.ChartColors.Parse(i < c.Colors.Count ? c.Colors[i] : null);
                if (!own[i].IsEmpty) taken.Add(own[i]);
            }
            string[] pal = accent == null ? Palette : extra;
            System.Drawing.Color[] set = new System.Drawing.Color[pal.Length];
            for (int i = 0; i < pal.Length; i++) set[i] = Workspace.ChartColors.Parse("#" + pal[i]);
            System.Drawing.Color[] auto = Workspace.ChartColors.Order(accent == null ? System.Drawing.Color.Empty : Workspace.ChartColors.Parse("#" + accent), set, taken);
            string[] r = new string[own.Length];
            int k = 0;
            for (int i = 0; i < own.Length; i++)
            {
                System.Drawing.Color col = own[i].IsEmpty ? auto[k++ % auto.Length] : own[i];
                r[i] = col.R.ToString("X2") + col.G.ToString("X2") + col.B.ToString("X2");
            }
            return r;
        }

        public static readonly string[] Palette = { "2B59C3", "1A7F64", "B35900", "8250DF", "0E7490", "B42318", "6E7781", "BF3989" };

        static string Esc(string s) { return DocXml.Esc(s ?? ""); }
        static string N(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }

        public static string Col(int i)
        {
            string s = "";
            i++;
            while (i > 0) { int m = (i - 1) % 26; s = (char)('A' + m) + s; i = (i - 1) / 26; }
            return s;
        }

        static string Quote(string sheet) { return "'" + (sheet ?? "Sheet1").Replace("'", "''") + "'"; }

        public sealed class Source
        {
            public string Sheet;
            public int LabelCol = -1, FirstRow, LastRow;
            public int[] ValueCols, XCols;
            public int NameRow = -1;
        }

        public static Source Embedded(OfficeChartSpec c)
        {
            Source s = new Source();
            s.Sheet = "Sheet1";
            s.NameRow = 0;
            s.FirstRow = 1;
            s.LastRow = c.Points;
            s.ValueCols = new int[c.Values.Count];
            if (c.Scatter)
            {
                s.XCols = new int[c.Values.Count];
                for (int i = 0; i < c.Values.Count; i++) { s.XCols[i] = i * 2; s.ValueCols[i] = i * 2 + 1; }
            }
            else
            {
                s.LabelCol = 0;
                for (int i = 0; i < c.Values.Count; i++) s.ValueCols[i] = i + 1;
            }
            return s;
        }

        static string Ref(Source s, int col, int r0, int r1)
        {
            return Quote(s.Sheet) + "!$" + Col(col) + "$" + (r0 + 1) + (r1 > r0 ? ":$" + Col(col) + "$" + (r1 + 1) : "");
        }

        static string StrCache(IList<string> vals)
        {
            StringBuilder sb = new StringBuilder("<c:strCache><c:ptCount val=\"" + vals.Count + "\"/>");
            for (int i = 0; i < vals.Count; i++) sb.Append("<c:pt idx=\"").Append(i).Append("\"><c:v>").Append(Esc(vals[i])).Append("</c:v></c:pt>");
            return sb.Append("</c:strCache>").ToString();
        }

        static string NumCache(double[] vals, int count, string fmt)
        {
            StringBuilder sb = new StringBuilder("<c:numCache><c:formatCode>" + Esc(fmt ?? "General") + "</c:formatCode><c:ptCount val=\"" + count + "\"/>");
            for (int i = 0; i < count && vals != null && i < vals.Length; i++)
                if (!double.IsNaN(vals[i])) sb.Append("<c:pt idx=\"").Append(i).Append("\"><c:v>").Append(N(vals[i])).Append("</c:v></c:pt>");
            return sb.Append("</c:numCache>").ToString();
        }

        static string Fmt(string f)
        {
            if (string.IsNullOrEmpty(f)) return "General";
            if (f == "%") return "0%";
            return f;
        }

        public static string Xml(OfficeChartSpec c, Source src, bool external)
        {
            return Xml(c, src, external, "4B5563", "E3E6EA", "B8BEC6", null, null, 1100);
        }

        public static string Xml(OfficeChartSpec c, Source src, bool external, string ink, string gridColor, string axisColor, string accent, string[] extra, int size)
        {
            string sz = size.ToString(CultureInfo.InvariantCulture), titleSz = (size + 300).ToString(CultureInfo.InvariantCulture);
            string[] colors = SeriesColors(c, accent, extra);
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<c:chartSpace xmlns:c=\"").Append(C).Append("\" xmlns:a=\"").Append(A).Append("\" xmlns:r=\"").Append(R).Append("\">");
            sb.Append("<c:date1904 val=\"0\"/><c:roundedCorners val=\"0\"/><c:chart>");
            if (c.Title.Length > 0)
                sb.Append("<c:title><c:tx><c:rich><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz=\"").Append(titleSz).Append("\" b=\"1\"/></a:pPr><a:r><a:rPr lang=\"en-US\" sz=\"").Append(titleSz).Append("\" b=\"1\"/><a:t>").Append(Esc(c.Title)).Append("</a:t></a:r></a:p></c:rich></c:tx><c:overlay val=\"0\"/></c:title><c:autoTitleDeleted val=\"0\"/>");
            else sb.Append("<c:autoTitleDeleted val=\"1\"/>");
            sb.Append("<c:plotArea><c:layout/>");
            string t = c.Type, fmt = Fmt(c.Format);
            bool bar = t == "bar" || t == "column" || t == "hbar" || t == "stacked" || t == "histogram";
            string group = t == "stacked" ? "stacked" : t == "area" ? "standard" : bar ? "clustered" : "standard";
            if (bar) sb.Append("<c:barChart><c:barDir val=\"").Append(t == "hbar" ? "bar" : "col").Append("\"/><c:grouping val=\"").Append(group).Append("\"/><c:varyColors val=\"0\"/>");
            else if (t == "line") sb.Append("<c:lineChart><c:grouping val=\"standard\"/><c:varyColors val=\"0\"/>");
            else if (t == "area") sb.Append("<c:areaChart><c:grouping val=\"standard\"/><c:varyColors val=\"0\"/>");
            else if (t == "pie") sb.Append("<c:pieChart><c:varyColors val=\"1\"/>");
            else if (t == "donut") sb.Append("<c:doughnutChart><c:varyColors val=\"1\"/>");
            else if (c.Scatter) sb.Append("<c:scatterChart><c:scatterStyle val=\"lineMarker\"/><c:varyColors val=\"0\"/>");
            else { t = "bar"; bar = true; sb.Append("<c:barChart><c:barDir val=\"col\"/><c:grouping val=\"clustered\"/><c:varyColors val=\"0\"/>"); }
            int pts = c.Points;
            for (int i = 0; i < c.Values.Count; i++)
            {
                string color = colors[i];
                sb.Append("<c:ser><c:idx val=\"").Append(i).Append("\"/><c:order val=\"").Append(i).Append("\"/>");
                if (src.NameRow >= 0) sb.Append("<c:tx><c:strRef><c:f>").Append(Esc(Ref(src, src.ValueCols[i], src.NameRow, src.NameRow))).Append("</c:f>").Append(StrCache(new[] { c.Names[i] })).Append("</c:strRef></c:tx>");
                else sb.Append("<c:tx><c:v>").Append(Esc(c.Names[i])).Append("</c:v></c:tx>");
                if (c.Round) { }
                else if (c.Scatter) sb.Append("<c:spPr><a:ln w=\"19050\"><a:noFill/></a:ln></c:spPr><c:marker><c:symbol val=\"circle\"/><c:size val=\"7\"/><c:spPr><a:solidFill><a:srgbClr val=\"").Append(color).Append("\"/></a:solidFill><a:ln><a:noFill/></a:ln></c:spPr></c:marker>");
                else if (t == "line") sb.Append("<c:spPr><a:ln w=\"28575\" cap=\"rnd\"><a:solidFill><a:srgbClr val=\"").Append(color).Append("\"/></a:solidFill><a:round/></a:ln></c:spPr><c:marker><c:symbol val=\"circle\"/><c:size val=\"5\"/><c:spPr><a:solidFill><a:srgbClr val=\"").Append(color).Append("\"/></a:solidFill><a:ln><a:noFill/></a:ln></c:spPr></c:marker>");
                else sb.Append("<c:spPr><a:solidFill><a:srgbClr val=\"").Append(color).Append("\"/></a:solidFill></c:spPr>");
                if (bar) sb.Append("<c:invertIfNegative val=\"0\"/>");
                if (c.Round)
                {
                    sb.Append("<c:dLbls><c:numFmt formatCode=\"0%\" sourceLinked=\"0\"/><c:showLegendKey val=\"0\"/><c:showVal val=\"0\"/><c:showCatName val=\"0\"/><c:showSerName val=\"0\"/><c:showPercent val=\"1\"/><c:showBubbleSize val=\"0\"/><c:showLeaderLines val=\"1\"/></c:dLbls>");
                }
                if (c.Scatter)
                {
                    int xc = src.XCols != null ? src.XCols[i] : -1;
                    double[] xs = c.Xs[i] ?? new double[0];
                    if (xc >= 0) sb.Append("<c:xVal><c:numRef><c:f>").Append(Esc(Ref(src, xc, src.FirstRow, src.FirstRow + Math.Max(0, xs.Length - 1)))).Append("</c:f>").Append(NumCache(xs, xs.Length, "General")).Append("</c:numRef></c:xVal>");
                    double[] ys = c.Values[i];
                    sb.Append("<c:yVal><c:numRef><c:f>").Append(Esc(Ref(src, src.ValueCols[i], src.FirstRow, src.FirstRow + Math.Max(0, ys.Length - 1)))).Append("</c:f>").Append(NumCache(ys, ys.Length, fmt)).Append("</c:numRef></c:yVal><c:smooth val=\"0\"/>");
                }
                else
                {
                    if (src.LabelCol >= 0) sb.Append("<c:cat><c:strRef><c:f>").Append(Esc(Ref(src, src.LabelCol, src.FirstRow, src.FirstRow + pts - 1))).Append("</c:f>").Append(StrCache(c.Labels.Count > pts ? c.Labels.GetRange(0, pts) : c.Labels)).Append("</c:strRef></c:cat>");
                    sb.Append("<c:val><c:numRef><c:f>").Append(Esc(Ref(src, src.ValueCols[i], src.FirstRow, src.FirstRow + pts - 1))).Append("</c:f>").Append(NumCache(c.Values[i], pts, fmt)).Append("</c:numRef></c:val>");
                    if (t == "line") sb.Append("<c:smooth val=\"0\"/>");
                }
                sb.Append("</c:ser>");
            }
            if (bar) sb.Append("<c:gapWidth val=\"70\"/>").Append(group == "stacked" ? "<c:overlap val=\"100\"/>" : "<c:overlap val=\"-8\"/>");
            if (t == "line") sb.Append("<c:marker val=\"1\"/>");
            if (t == "pie") sb.Append("<c:firstSliceAng val=\"0\"/></c:pieChart>");
            else if (t == "donut") sb.Append("<c:firstSliceAng val=\"0\"/><c:holeSize val=\"55\"/></c:doughnutChart>");
            else
            {
                sb.Append("<c:axId val=\"50010\"/><c:axId val=\"50020\"/>");
                sb.Append(bar ? "</c:barChart>" : t == "line" ? "</c:lineChart>" : t == "area" ? "</c:areaChart>" : "</c:scatterChart>");
                string grid = "<c:majorGridlines><c:spPr><a:ln w=\"9525\"><a:solidFill><a:srgbClr val=\"" + gridColor + "\"/></a:solidFill></a:ln></c:spPr></c:majorGridlines>";
                string axisLine = "<c:spPr><a:ln w=\"9525\"><a:solidFill><a:srgbClr val=\"" + axisColor + "\"/></a:solidFill></a:ln></c:spPr>";
                string noLine = "<c:spPr><a:ln><a:noFill/></a:ln></c:spPr>";
                string catPos = t == "hbar" ? "l" : "b", valPos = t == "hbar" ? "b" : "l";
                if (c.Scatter)
                {
                    sb.Append("<c:valAx><c:axId val=\"50010\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"b\"/><c:numFmt formatCode=\"General\" sourceLinked=\"1\"/><c:majorTickMark val=\"none\"/><c:minorTickMark val=\"none\"/><c:tickLblPos val=\"nextTo\"/>").Append(axisLine).Append("<c:crossAx val=\"50020\"/><c:crosses val=\"autoZero\"/><c:crossBetween val=\"midCat\"/></c:valAx>");
                    sb.Append("<c:valAx><c:axId val=\"50020\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"l\"/>").Append(grid).Append("<c:numFmt formatCode=\"").Append(Esc(fmt)).Append("\" sourceLinked=\"0\"/><c:majorTickMark val=\"none\"/><c:minorTickMark val=\"none\"/><c:tickLblPos val=\"nextTo\"/>").Append(noLine).Append("<c:crossAx val=\"50010\"/><c:crosses val=\"autoZero\"/><c:crossBetween val=\"midCat\"/></c:valAx>");
                }
                else
                {
                    sb.Append("<c:catAx><c:axId val=\"50010\"/><c:scaling><c:orientation val=\"").Append(t == "hbar" ? "maxMin" : "minMax").Append("\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"").Append(catPos).Append("\"/><c:numFmt formatCode=\"General\" sourceLinked=\"1\"/><c:majorTickMark val=\"none\"/><c:minorTickMark val=\"none\"/><c:tickLblPos val=\"nextTo\"/>").Append(axisLine).Append("<c:crossAx val=\"50020\"/><c:crosses val=\"autoZero\"/><c:auto val=\"1\"/><c:lblAlgn val=\"ctr\"/><c:lblOffset val=\"100\"/><c:noMultiLvlLbl val=\"0\"/></c:catAx>");
                    sb.Append("<c:valAx><c:axId val=\"50020\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"").Append(valPos).Append("\"/>").Append(grid).Append("<c:numFmt formatCode=\"").Append(Esc(fmt)).Append("\" sourceLinked=\"0\"/><c:majorTickMark val=\"none\"/><c:minorTickMark val=\"none\"/><c:tickLblPos val=\"nextTo\"/>").Append(noLine).Append("<c:crossAx val=\"50010\"/><c:crosses val=\"").Append(t == "hbar" ? "max" : "autoZero").Append("\"/><c:crossBetween val=\"between\"/></c:valAx>");
                }
            }
            sb.Append("<c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr></c:plotArea>");
            if (c.Values.Count > 1 || c.Round) sb.Append("<c:legend><c:legendPos val=\"").Append(c.Round ? "r" : "b").Append("\"/><c:overlay val=\"0\"/></c:legend>");
            sb.Append("<c:plotVisOnly val=\"1\"/><c:dispBlanksAs val=\"gap\"/></c:chart>");
            sb.Append("<c:spPr><a:noFill/><a:ln><a:noFill/></a:ln></c:spPr>");
            sb.Append("<c:txPr><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz=\"").Append(sz).Append("\"><a:solidFill><a:srgbClr val=\"").Append(ink).Append("\"/></a:solidFill><a:latin typeface=\"Segoe UI\"/><a:cs typeface=\"Segoe UI\"/></a:defRPr></a:pPr><a:endParaRPr lang=\"en-US\"/></a:p></c:txPr>");
            if (external) sb.Append("<c:externalData r:id=\"rId1\"><c:autoUpdate val=\"0\"/></c:externalData>");
            sb.Append("</c:chartSpace>");
            return sb.ToString();
        }

        public static string ChartRels(string workbookTarget)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/package\" Target=\"" + workbookTarget + "\"/></Relationships>";
        }

        public const string ChartType = "application/vnd.openxmlformats-officedocument.drawingml.chart+xml";
        public const string ChartRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart";
        public const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    }

    static class ChartEdit
    {
        const string C = OfficePackage.C, A = OfficePackage.A;

        static XmlElement Plot(XmlDocument d)
        {
            XmlElement area = OfficeXml.Path(d.DocumentElement, C, "chart", "plotArea");
            if (area == null) return null;
            foreach (XmlNode n in area.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.NamespaceURI == C && e.LocalName.EndsWith("Chart", StringComparison.Ordinal) && OfficeXml.Children(e, C, "ser").Count > 0) return e;
            }
            return null;
        }

        static string Kind(XmlElement plot)
        {
            string k = plot.LocalName.Substring(0, plot.LocalName.Length - 5);
            if (k == "bar")
            {
                XmlElement dir = OfficeXml.Child(plot, C, "barDir");
                XmlElement grp = OfficeXml.Child(plot, C, "grouping");
                string g = grp != null ? grp.GetAttribute("val") : "";
                k = dir != null && dir.GetAttribute("val") == "bar" ? "horizontal bar" : "column";
                if (g == "stacked" || g == "percentStacked") k = "stacked " + k;
            }
            else if (k == "doughnut") k = "donut";
            return k;
        }

        static List<string> Cache(XmlElement holder)
        {
            List<string> l = new List<string>();
            if (holder == null) return l;
            XmlElement cache = null;
            foreach (string name in new[] { "strCache", "numCache" })
            {
                List<XmlElement> found = OfficeXml.All(holder, C, name);
                if (found.Count > 0) { cache = found[0]; break; }
            }
            if (cache == null)
            {
                List<XmlElement> lit = OfficeXml.All(holder, C, "v");
                foreach (XmlElement v in lit) l.Add(v.InnerText);
                return l;
            }
            XmlElement count = OfficeXml.Child(cache, C, "ptCount");
            int n = 0;
            if (count != null) int.TryParse(count.GetAttribute("val"), out n);
            for (int i = 0; i < n && i < 10000; i++) l.Add("");
            foreach (XmlElement pt in OfficeXml.Children(cache, C, "pt"))
            {
                int idx;
                if (!int.TryParse(pt.GetAttribute("idx"), out idx) || idx < 0 || idx > 10000) continue;
                while (l.Count <= idx) l.Add("");
                XmlElement v = OfficeXml.Child(pt, C, "v");
                l[idx] = v != null ? v.InnerText : "";
            }
            return l;
        }

        public static string Title(XmlDocument d)
        {
            XmlElement t = OfficeXml.Path(d.DocumentElement, C, "chart", "title");
            if (t == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (XmlElement a in OfficeXml.All(t, A, "t")) sb.Append(a.InnerText);
            if (sb.Length == 0) foreach (XmlElement v in OfficeXml.All(t, C, "v")) sb.Append(v.InnerText);
            return sb.ToString();
        }

        public static string Describe(OfficePackage pkg, string part)
        {
            XmlDocument d;
            try { d = pkg.Xml(part); } catch (OfficeException) { return "chart"; }
            XmlElement plot = Plot(d);
            if (plot == null) return "chart";
            StringBuilder sb = new StringBuilder();
            sb.Append(Kind(plot)).Append(" chart");
            string title = Title(d);
            if (title.Length > 0) sb.Append(" \"").Append(OfficeXml.Short(title, 60)).Append('"');
            List<XmlElement> sers = OfficeXml.Children(plot, C, "ser");
            bool scatter = plot.LocalName == "scatterChart" || plot.LocalName == "bubbleChart";
            List<string> cats = Cache(OfficeXml.Child(sers[0], C, scatter ? "xVal" : "cat"));
            if (cats.Count > 0) sb.Append(scatter ? "; x " : "; labels ").Append(OfficeXml.Short(string.Join(", ", cats.ToArray()), 160));
            foreach (XmlElement s in sers)
            {
                List<string> name = Cache(OfficeXml.Child(s, C, "tx"));
                List<string> vals = Cache(OfficeXml.Child(s, C, scatter ? "yVal" : "val"));
                sb.Append("; ").Append(name.Count > 0 && name[0].Length > 0 ? name[0] : "series").Append(": ").Append(OfficeXml.Short(string.Join(", ", vals.ToArray()), 160));
            }
            return sb.ToString();
        }

        public static string Update(OfficePackage pkg, string part, Dictionary<string, object> e)
        {
            XmlDocument d = pkg.Xml(part);
            XmlElement plot = Plot(d);
            if (plot == null) throw new OfficeException("this chart has no data series to change");
            bool scatter = plot.LocalName == "scatterChart" || plot.LocalName == "bubbleChart";
            Dictionary<string, object> args = new Dictionary<string, object>(e);
            args["type"] = scatter ? "scatter" : "bar";
            string problem = null;
            OfficeChartSpec spec = OfficeArgs.Has(e, "series") || OfficeArgs.Has(e, "values") ? OfficeChartSpec.From(args, out problem) : null;
            List<string> said = new List<string>();
            if (spec != null)
            {
                if (plot.LocalName == "pieChart" || plot.LocalName == "doughnutChart" || plot.LocalName == "pie3DChart" || plot.LocalName == "ofPieChart") spec.Type = "pie";
                List<XmlElement> sers = OfficeXml.Children(plot, C, "ser");
                OfficeChart.Source src = OfficeChart.Embedded(spec);
                int count = spec.Values.Count, pts = spec.Points;
                int nextIdx = 0;
                foreach (XmlElement ser in OfficeXml.All(d, C, "ser"))
                {
                    int v;
                    XmlElement idx = OfficeXml.Child(ser, C, "idx");
                    if (idx != null && int.TryParse(idx.GetAttribute("val"), out v)) nextIdx = Math.Max(nextIdx, v + 1);
                }
                XmlElement last = sers[sers.Count - 1];
                for (int i = 0; i < count; i++)
                {
                    XmlElement ser;
                    if (i < sers.Count) ser = sers[i];
                    else
                    {
                        ser = (XmlElement)last.CloneNode(true);
                        foreach (string drop in new[] { "spPr", "dPt", "dLbls", "trendline", "errBars" })
                            foreach (XmlElement x in OfficeXml.Children(ser, C, drop)) ser.RemoveChild(x);
                        Val(ser, "idx", nextIdx);
                        Val(ser, "order", nextIdx);
                        nextIdx++;
                        plot.InsertAfter(ser, last);
                        last = ser;
                    }
                    string name = spec.Names[i];
                    if (!Named(e, i))
                    {
                        List<string> old = Cache(OfficeXml.Child(ser, C, "tx"));
                        if (old.Count > 0 && old[0].Length > 0) name = spec.Names[i] = old[0];
                    }
                    Text(d, ser, src, i, name);
                    if (scatter)
                    {
                        double[] xs = spec.Xs[i] ?? new double[0];
                        Numbers(d, ser, "xVal", Ref(src, src.XCols[i], src.FirstRow, src.FirstRow + Math.Max(0, xs.Length - 1)), xs, xs.Length);
                        Numbers(d, ser, "yVal", Ref(src, src.ValueCols[i], src.FirstRow, src.FirstRow + Math.Max(0, spec.Values[i].Length - 1)), spec.Values[i], spec.Values[i].Length);
                    }
                    else
                    {
                        Labels(d, ser, Ref(src, src.LabelCol, src.FirstRow, src.FirstRow + pts - 1), spec.Labels.Count > pts ? spec.Labels.GetRange(0, pts) : spec.Labels);
                        Numbers(d, ser, "val", Ref(src, src.ValueCols[i], src.FirstRow, src.FirstRow + pts - 1), spec.Values[i], pts);
                    }
                }
                for (int i = count; i < sers.Count; i++) plot.RemoveChild(sers[i]);
                foreach (OfficePackage.Rel r in pkg.Rels(part))
                    if (!r.External && r.Type.EndsWith("/package", StringComparison.Ordinal) && pkg.Has(r.Part)) pkg.Put(r.Part, spec.Workbook());
                said.Add(count + (count == 1 ? " series" : " series") + " with " + pts + (pts == 1 ? " point" : " points"));
            }
            else if (OfficeArgs.Has(e, "series") || OfficeArgs.Has(e, "values")) throw new OfficeException("chart_data: " + problem);
            else if (!OfficeArgs.Has(e, "title")) throw new OfficeException("chart_data needs series (or values) and labels, or a title");
            string title = OfficeArgs.Str(e, "title");
            if (title != null)
            {
                SetTitle(d, title);
                said.Add("title set");
            }
            pkg.Touch(part);
            return string.Join(", ", said.ToArray());
        }

        static bool Named(Dictionary<string, object> e, int i)
        {
            List<object> series = OfficeArgs.List(e, "series");
            if (series == null || i >= series.Count) return false;
            return OfficeArgs.Has(series[i] as Dictionary<string, object>, "name");
        }

        static string Ref(OfficeChart.Source s, int col, int r0, int r1)
        {
            return "Sheet1!$" + OfficeChart.Col(col) + "$" + (r0 + 1) + (r1 > r0 ? ":$" + OfficeChart.Col(col) + "$" + (r1 + 1) : "");
        }

        static void Val(XmlElement ser, string local, int v)
        {
            XmlElement e = OfficeXml.Child(ser, C, local);
            if (e != null) e.SetAttribute("val", v.ToString(CultureInfo.InvariantCulture));
        }

        static XmlElement Slot(XmlDocument d, XmlElement ser, string local, string[] after)
        {
            XmlElement e = OfficeXml.Child(ser, C, local);
            if (e != null) { e.RemoveAll(); return e; }
            e = d.CreateElement("c", local, C);
            XmlNode refNode = null;
            foreach (XmlNode n in ser.ChildNodes)
            {
                XmlElement x = n as XmlElement;
                if (x != null && Array.IndexOf(after, x.LocalName) >= 0) refNode = x;
            }
            if (refNode != null) ser.InsertAfter(e, refNode); else ser.PrependChild(e);
            return e;
        }

        static readonly string[] Head = { "idx", "order" };
        static readonly string[] BeforeCat = { "idx", "order", "tx", "spPr", "invertIfNegative", "pictureOptions", "marker", "dPt", "dLbls", "trendline", "errBars", "explosion" };

        static void Text(XmlDocument d, XmlElement ser, OfficeChart.Source src, int i, string name)
        {
            XmlElement tx = Slot(d, ser, "tx", Head);
            XmlElement sr = d.CreateElement("c", "strRef", C);
            XmlElement f = d.CreateElement("c", "f", C);
            f.InnerText = "Sheet1!$" + OfficeChart.Col(src.ValueCols[i]) + "$1";
            sr.AppendChild(f);
            sr.AppendChild(StrCache(d, new List<string> { name }));
            tx.AppendChild(sr);
        }

        static XmlElement StrCache(XmlDocument d, List<string> vals)
        {
            XmlElement cache = d.CreateElement("c", "strCache", C);
            XmlElement cnt = d.CreateElement("c", "ptCount", C);
            cnt.SetAttribute("val", vals.Count.ToString(CultureInfo.InvariantCulture));
            cache.AppendChild(cnt);
            for (int k = 0; k < vals.Count; k++)
            {
                XmlElement pt = d.CreateElement("c", "pt", C);
                pt.SetAttribute("idx", k.ToString(CultureInfo.InvariantCulture));
                XmlElement v = d.CreateElement("c", "v", C);
                v.InnerText = vals[k] ?? "";
                pt.AppendChild(v);
                cache.AppendChild(pt);
            }
            return cache;
        }

        static void Labels(XmlDocument d, XmlElement ser, string reference, List<string> labels)
        {
            XmlElement cat = OfficeXml.Child(ser, C, "cat");
            if (cat == null)
            {
                cat = d.CreateElement("c", "cat", C);
                XmlElement val = OfficeXml.Child(ser, C, "val");
                if (val != null) ser.InsertBefore(cat, val); else ser.AppendChild(cat);
            }
            cat.RemoveAll();
            XmlElement sr = d.CreateElement("c", "strRef", C);
            XmlElement f = d.CreateElement("c", "f", C);
            f.InnerText = reference;
            sr.AppendChild(f);
            sr.AppendChild(StrCache(d, labels));
            cat.AppendChild(sr);
        }

        static void Numbers(XmlDocument d, XmlElement ser, string local, string reference, double[] vals, int count)
        {
            XmlElement holder = OfficeXml.Child(ser, C, local);
            string fmt = "General";
            if (holder != null)
            {
                List<XmlElement> fc = OfficeXml.All(holder, C, "formatCode");
                if (fc.Count > 0 && fc[0].InnerText.Length > 0) fmt = fc[0].InnerText;
                holder.RemoveAll();
            }
            else
            {
                holder = d.CreateElement("c", local, C);
                XmlNode refNode = null;
                foreach (XmlNode n in ser.ChildNodes)
                {
                    XmlElement x = n as XmlElement;
                    if (x != null && (Array.IndexOf(BeforeCat, x.LocalName) >= 0 || x.LocalName == "cat" || x.LocalName == "xVal")) refNode = x;
                }
                if (refNode != null) ser.InsertAfter(holder, refNode); else ser.AppendChild(holder);
            }
            XmlElement nr = d.CreateElement("c", "numRef", C);
            XmlElement f = d.CreateElement("c", "f", C);
            f.InnerText = reference;
            nr.AppendChild(f);
            XmlElement cache = d.CreateElement("c", "numCache", C);
            XmlElement fc2 = d.CreateElement("c", "formatCode", C);
            fc2.InnerText = fmt;
            cache.AppendChild(fc2);
            XmlElement cnt = d.CreateElement("c", "ptCount", C);
            cnt.SetAttribute("val", count.ToString(CultureInfo.InvariantCulture));
            cache.AppendChild(cnt);
            for (int k = 0; k < count && k < vals.Length; k++)
            {
                if (double.IsNaN(vals[k])) continue;
                XmlElement pt = d.CreateElement("c", "pt", C);
                pt.SetAttribute("idx", k.ToString(CultureInfo.InvariantCulture));
                XmlElement v = d.CreateElement("c", "v", C);
                v.InnerText = vals[k].ToString("R", CultureInfo.InvariantCulture);
                pt.AppendChild(v);
                cache.AppendChild(pt);
            }
            nr.AppendChild(cache);
            holder.AppendChild(nr);
        }

        static void SetTitle(XmlDocument d, string title)
        {
            XmlElement chart = OfficeXml.Child(d.DocumentElement, C, "chart");
            XmlElement t = OfficeXml.Child(chart, C, "title");
            XmlElement auto = OfficeXml.Child(chart, C, "autoTitleDeleted");
            if (title.Length == 0)
            {
                if (t != null) chart.RemoveChild(t);
                if (auto != null) auto.SetAttribute("val", "1");
                return;
            }
            List<XmlElement> ts = t != null ? OfficeXml.All(t, A, "t") : new List<XmlElement>();
            if (ts.Count > 0)
            {
                ts[0].InnerText = title;
                for (int i = 1; i < ts.Count; i++) ts[i].InnerText = "";
                return;
            }
            if (t != null) chart.RemoveChild(t);
            t = d.CreateElement("c", "title", C);
            XmlElement tx = d.CreateElement("c", "tx", C);
            XmlElement rich = d.CreateElement("c", "rich", C);
            rich.AppendChild(d.CreateElement("a", "bodyPr", A));
            rich.AppendChild(d.CreateElement("a", "lstStyle", A));
            XmlElement p = d.CreateElement("a", "p", A);
            XmlElement r = d.CreateElement("a", "r", A);
            XmlElement at = d.CreateElement("a", "t", A);
            at.InnerText = title;
            r.AppendChild(at);
            p.AppendChild(r);
            rich.AppendChild(p);
            tx.AppendChild(rich);
            t.AppendChild(tx);
            XmlElement ov = d.CreateElement("c", "overlay", C);
            ov.SetAttribute("val", "0");
            t.AppendChild(ov);
            chart.PrependChild(t);
            if (auto != null) auto.SetAttribute("val", "0");
        }
    }
}
