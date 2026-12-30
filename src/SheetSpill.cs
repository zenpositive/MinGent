using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;

namespace MinGent
{
    static class SheetArrays
    {
        static readonly HashSet<string> Give = Set("FILTER SORT SORTBY UNIQUE SEQUENCE RANDARRAY TOCOL TOROW WRAPCOLS WRAPROWS VSTACK HSTACK TAKE DROP EXPAND CHOOSECOLS CHOOSEROWS TEXTSPLIT MAP SCAN REDUCE MAKEARRAY BYROW BYCOL " +
            "GROUPBY PIVOTBY TRIMRANGE REGEXEXTRACT STOCKHISTORY TRANSPOSE MMULT MINVERSE MUNIT FREQUENCY MODE.MULT LINEST LOGEST TREND GROWTH");
        static readonly HashSet<string> Native = Set("SUMPRODUCT LOOKUP AGGREGATE");
        static readonly HashSet<string> Plain = Set("IF IFERROR IFNA IFS SWITCH CHOOSE INDEX LET N T");
        static readonly HashSet<string> Whole = Set("SUM SUMSQ PRODUCT AVERAGE AVERAGEA AVEDEV MIN MINA MAX MAXA COUNT COUNTA COUNTBLANK MEDIAN MODE MODE.SNGL STDEV STDEVA STDEVP STDEVPA STDEV.P STDEV.S VAR VARA VARP VARPA VAR.P VAR.S " +
            "DEVSQ SKEW SKEW.P KURT GEOMEAN HARMEAN AND OR XOR CONCAT TEXTJOIN GCD LCM MULTINOMIAL CORREL PEARSON RSQ COVAR COVARIANCE.P COVARIANCE.S SLOPE INTERCEPT STEYX SUMX2MY2 SUMX2PY2 SUMXMY2 F.TEST FTEST CHISQ.TEST CHITEST " +
            "ROWS COLUMNS AREAS ISREF SHEET SHEETS FORMULATEXT CELL PHONETIC SUMPRODUCT AGGREGATE ANCHORARRAY SINGLE LET LAMBDA PERCENTOF");
        static readonly HashSet<string> Same = Set("FILTER SORT SORTBY UNIQUE TAKE DROP CHOOSEROWS TOCOL TRIMRANGE IFERROR IFNA");

        static HashSet<string> Set(string s) { return new HashSet<string>(s.Split(' '), StringComparer.Ordinal); }

        static bool Takes(string f, int i)
        {
            switch (f)
            {
                case "INDEX": case "OFFSET": case "COUNTIF": case "LARGE": case "SMALL": case "PERCENTILE": case "PERCENTILE.INC": case "PERCENTILE.EXC": case "QUARTILE": case "QUARTILE.INC": case "QUARTILE.EXC":
                case "PERCENTRANK": case "PERCENTRANK.INC": case "PERCENTRANK.EXC": case "TRIMMEAN": case "IRR": case "MIRR": case "Z.TEST": case "ZTEST": return i == 0;
                case "MATCH": case "XMATCH": case "VLOOKUP": case "HLOOKUP": case "RANK": case "RANK.EQ": case "RANK.AVG": return i == 1;
                case "SUMIF": case "AVERAGEIF": return i != 1;
                case "COUNTIFS": return i % 2 == 0;
                case "SUMIFS": case "AVERAGEIFS": case "MAXIFS": case "MINIFS": return i == 0 || i % 2 == 1;
                case "XLOOKUP": case "FORECAST.ETS": return i == 1 || i == 2;
                case "LOOKUP": case "IF": case "CHOOSE": case "SUBTOTAL": case "NPV": case "XNPV": case "FORECAST": case "FORECAST.LINEAR": return i > 0;
                case "IFS": return i % 2 == 1;
                case "SWITCH": return i > 1;
                case "XIRR": case "T.TEST": case "TTEST": case "PROB": return i < 2;
                case "NETWORKDAYS": case "WORKDAY": return i == 2;
                case "NETWORKDAYS.INTL": case "WORKDAY.INTL": return i == 3;
                case "SERIESSUM": return i == 3;
            }
            return Whole.Contains(f);
        }

        static bool Zero(SheetNode[] a, int i) { return i < a.Length && (a[i].Kind == SheetNode.Missing || a[i].Kind == SheetNode.Const && a[i].Value is double && (double)a[i].Value == 0); }

        static bool Many(SheetNode n, SheetCalc c, Dictionary<string, bool> own, int deep)
        {
            if (n == null || deep > 8) return false;
            switch (n.Kind)
            {
                case SheetNode.Ref: return n.Area && (n.WholeCol || n.WholeRow || n.AC1 != n.AC2 || n.AR1 != n.AR2 || n.C1 != n.C2 || n.R1 != n.R2);
                case SheetNode.Spill: return true;
                case SheetNode.Table: { string q = n.Value as string ?? ""; return q.IndexOf('@') < 0 && q.IndexOf("#This Row", StringComparison.OrdinalIgnoreCase) < 0; }
                case SheetNode.Name:
                    {
                        bool b;
                        string f;
                        if (own.TryGetValue(n.Text, out b)) return b;
                        if (c.Tables.Exists(delegate(SheetTable t) { return string.Equals(t.Name, n.Text, StringComparison.OrdinalIgnoreCase); })) return true;
                        if (!c.Names.TryGetValue(n.Text, out f)) return false;
                        try { return Many(SheetParser.Parse(f, 0, 1), c, own, deep + 1); } catch (FormulaException) { return false; }
                    }
                case SheetNode.Unary: case SheetNode.Percent: return Many(n.Args[0], c, own, deep + 1);
                case SheetNode.Op:
                    if (n.Text == ":") return true;
                    return Many(n.Args[0], c, own, deep + 1) || Many(n.Args[1], c, own, deep + 1);
                case SheetNode.Call:
                    switch (n.Text)
                    {
                        case "IF": case "CHOOSE": for (int i = 1; i < n.Args.Length; i++) if (Many(n.Args[i], c, own, deep + 1)) return true; return false;
                        case "IFERROR": case "IFNA": return n.Args.Length > 0 && Many(n.Args[0], c, own, deep + 1);
                        case "LET": return n.Args.Length > 0 && Many(n.Args[n.Args.Length - 1], c, own, deep + 1);
                        case "OFFSET": return n.Args.Length > 3;
                        case "INDEX": return n.Args.Length > 1 && Many(n.Args[0], c, own, deep + 1) && (Zero(n.Args, 1) || Zero(n.Args, 2));
                        case "ANCHORARRAY": return true;
                        case "INDIRECT": return n.Args.Length > 0 && n.Args[0].Value is string && ((string)n.Args[0].Value).IndexOf(':') > 0;
                    }
                    return Give.Contains(n.Text);
            }
            return false;
        }

        static bool Walk(SheetNode n, SheetCalc c, Dictionary<string, bool> own, bool native)
        {
            if (n == null || n.Args == null) return false;
            bool sum = n.Kind == SheetNode.Unary || n.Kind == SheetNode.Percent || n.Kind == SheetNode.Op && n.Text != ":";
            if (n.Kind == SheetNode.Call)
            {
                if (Give.Contains(n.Text)) return true;
                if (n.Text == "XLOOKUP" && n.Args.Length > 2 && n.Args[2].Kind == SheetNode.Ref && n.Args[2].Area && n.Args[2].C1 != n.Args[2].C2 && n.Args[2].R1 != n.Args[2].R2) return true;
                if (n.Text == "LET")
                    for (int i = 0; i + 2 < n.Args.Length; i += 2)
                        if (n.Args[i].Kind == SheetNode.Name) own[n.Args[i].Text] = Many(n.Args[i + 1], c, own, 0);
                if (Native.Contains(n.Text)) native = true; else if (Plain.Contains(n.Text)) native = false;
            }
            for (int i = 0; i < n.Args.Length; i++)
            {
                SheetNode a = n.Args[i];
                if (!native && (sum ? a.Kind == SheetNode.Array || Many(a, c, own, 0) : n.Kind == SheetNode.Call && !Takes(n.Text, i) && Many(a, c, own, 0))) return true;
                if (Walk(a, c, own, native)) return true;
            }
            return false;
        }

        public static bool Needs(SheetNode n, SheetCalc c)
        {
            Dictionary<string, bool> own = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            return Walk(n, c, own, false) || Many(n, c, own, 0);
        }

        public static void Mark(SheetBook b, Func<SheetGrid, long, bool> fresh)
        {
            foreach (SheetGrid g in b.Calc.Sheets)
                foreach (KeyValuePair<long, SheetCell> kv in g.Cells)
                {
                    SheetCell c = kv.Value;
                    if (c.Formula == null || c.Array || !fresh(g, kv.Key)) continue;
                    try { if (c.Node == null) c.Node = SheetParser.Parse(c.Formula, (int)(kv.Key & 0xFFFFF), (int)(kv.Key >> 20)); }
                    catch (FormulaException) { continue; }
                    if (Needs(c.Node, b.Calc)) c.Array = c.Dynamic = true;
                }
        }

        public static SheetNode Source(SheetNode n)
        {
            while (n != null && n.Kind == SheetNode.Call && n.Args.Length > 0 && Same.Contains(n.Text)) n = n.Args[0];
            return n != null && (n.Kind == SheetNode.Ref || n.Kind == SheetNode.Table || n.Kind == SheetNode.Name) ? n : null;
        }

        const string Main = OfficePackage.S, Uri = "{bdbb8cdc-fa1e-496e-a857-3c3f30c029c3}", Xda = "http://schemas.microsoft.com/office/spreadsheetml/2017/dynamicarray";

        static XmlElement Under(XmlDocument d, string name, params string[] before)
        {
            XmlElement e = OfficeXml.Child(d.DocumentElement, Main, name);
            if (e != null) return e;
            e = d.CreateElement(d.DocumentElement.Prefix, name, Main);
            XmlNode after = null;
            foreach (XmlNode n in d.DocumentElement.ChildNodes) if (n is XmlElement && Array.IndexOf(before, n.LocalName) >= 0) after = n;
            if (after == null) d.DocumentElement.PrependChild(e); else d.DocumentElement.InsertAfter(e, after);
            return e;
        }

        static int Counted(XmlElement e)
        {
            int n = 0;
            foreach (XmlNode x in e.ChildNodes) if (x is XmlElement && x.LocalName != "extLst") n++;
            e.SetAttribute("count", n.ToString(CultureInfo.InvariantCulture));
            return n;
        }

        static XmlElement Add(XmlElement to, string name, params string[] kv)
        {
            XmlElement e = to.OwnerDocument.CreateElement(to.Prefix, name, Main);
            for (int i = 0; i + 1 < kv.Length; i += 2) e.SetAttribute(kv[i], kv[i + 1]);
            to.AppendChild(e);
            return e;
        }

        public static string Meta(OfficePackage p)
        {
            string part = null;
            foreach (OfficePackage.Rel r in p.Rels(p.Main)) if (!r.External && r.Type.EndsWith("/sheetMetadata", StringComparison.Ordinal) && p.Has(r.Part)) part = r.Part;
            if (part == null)
            {
                part = p.Main.Substring(0, p.Main.LastIndexOf('/') + 1) + "metadata.xml";
                p.Put(part, "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n<metadata xmlns=\"" + Main + "\" xmlns:xda=\"" + Xda + "\"/>");
                p.AddRel(p.Main, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/sheetMetadata", part);
                p.Override(part, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheetMetadata+xml");
            }
            XmlDocument d = p.Xml(part);
            XmlElement types = Under(d, "metadataTypes");
            int type = 0, k = 0;
            foreach (XmlElement t in OfficeXml.Children(types, Main, "metadataType")) { k++; if (t.GetAttribute("name") == "XLDAPR") type = k; }
            XmlElement future = null;
            foreach (XmlElement f in OfficeXml.Children(d.DocumentElement, Main, "futureMetadata")) if (f.GetAttribute("name") == "XLDAPR") future = f;
            XmlElement cells = OfficeXml.Child(d.DocumentElement, Main, "cellMetadata");
            if (type > 0 && cells != null)
            {
                int at = 0;
                foreach (XmlElement bk in OfficeXml.Children(cells, Main, "bk"))
                {
                    at++;
                    XmlElement rc = OfficeXml.Child(bk, Main, "rc");
                    if (rc != null && rc.GetAttribute("t") == type.ToString(CultureInfo.InvariantCulture)) return at.ToString(CultureInfo.InvariantCulture);
                }
            }
            if (type == 0)
            {
                Add(types, "metadataType", "name", "XLDAPR", "minSupportedVersion", "120000", "copy", "1", "pasteAll", "1", "pasteValues", "1", "merge", "1", "splitFirst", "1", "rowColShift", "1", "clearFormats", "1", "clearComments", "1", "assign", "1", "coerce", "1", "cellMeta", "1");
                type = Counted(types);
            }
            if (future == null)
            {
                future = d.CreateElement(d.DocumentElement.Prefix, "futureMetadata", Main);
                future.SetAttribute("name", "XLDAPR");
                XmlNode after = null;
                foreach (XmlNode n in d.DocumentElement.ChildNodes) if (n is XmlElement && Array.IndexOf(new[] { "metadataTypes", "metadataStrings", "mdxMetadata", "futureMetadata" }, n.LocalName) >= 0) after = n;
                d.DocumentElement.InsertAfter(future, after);
            }
            XmlElement ext = Add(Add(Add(future, "bk"), "extLst"), "ext", "uri", Uri), dyn = d.CreateElement("xda", "dynamicArrayProperties", Xda);
            dyn.SetAttribute("fDynamic", "1");
            dyn.SetAttribute("fCollapsed", "0");
            ext.AppendChild(dyn);
            int value = Counted(future) - 1;
            cells = Under(d, "cellMetadata", "metadataTypes", "metadataStrings", "mdxMetadata", "futureMetadata");
            Add(Add(cells, "bk"), "rc", "t", type.ToString(CultureInfo.InvariantCulture), "v", value.ToString(CultureInfo.InvariantCulture));
            string no = Counted(cells).ToString(CultureInfo.InvariantCulture);
            p.Touch(part);
            return no;
        }
    }
}
