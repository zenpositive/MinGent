using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent.Workspace
{
    static class Sqlite
    {
        const string Lib = "winsqlite3.dll";
        public const int Row = 100, Done = 101, Integer = 1, Float = 2, Text = 3, Blob = 4, Null = 5;
        public static readonly IntPtr Transient = new IntPtr(-1);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void Func(IntPtr ctx, int argc, IntPtr argv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void Final(IntPtr ctx);

        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern IntPtr sqlite3_libversion();
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] public static extern int sqlite3_open16(string file, out IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_close_v2(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_prepare_v2(IntPtr db, IntPtr sql, int bytes, out IntPtr stmt, out IntPtr tail);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern void sqlite3_interrupt(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_reset(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern IntPtr sqlite3_column_name16(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_column_type(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern double sqlite3_column_double(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern long sqlite3_column_int64(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern IntPtr sqlite3_column_text16(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_column_bytes16(IntPtr stmt, int col);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_bind_parameter_count(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_bind_double(IntPtr stmt, int i, double v);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_bind_int64(IntPtr stmt, int i, long v);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] public static extern int sqlite3_bind_text16(IntPtr stmt, int i, string v, int bytes, IntPtr destructor);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_bind_null(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern IntPtr sqlite3_errmsg16(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern IntPtr sqlite3_sql(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_changes(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] public static extern int sqlite3_create_function16(IntPtr db, string name, int args, int rep, IntPtr app, Func func, Func step, Final final);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern int sqlite3_value_type(IntPtr v);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern double sqlite3_value_double(IntPtr v);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern IntPtr sqlite3_value_text16(IntPtr v);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern void sqlite3_result_double(IntPtr ctx, double v);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern void sqlite3_result_null(IntPtr ctx);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] public static extern void sqlite3_result_text16(IntPtr ctx, string v, int bytes, IntPtr destructor);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] public static extern void sqlite3_result_error16(IntPtr ctx, string v, int bytes);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] public static extern IntPtr sqlite3_aggregate_context(IntPtr ctx, int bytes);

        public static string Version()
        {
            try { return Marshal.PtrToStringAnsi(sqlite3_libversion()); }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
        }
    }

    public sealed class Table
    {
        public string[] Columns;
        public List<object[]> Rows = new List<object[]>();
        public string Name = "";
        internal readonly List<string> Notes = new List<string>();
        internal int Offset = -1;

        public Table(params string[] columns) { Columns = columns ?? new string[0]; }

        public int Count { get { return Rows.Count; } }

        public int Index(string column)
        {
            for (int i = 0; i < Columns.Length; i++) if (string.Equals(Columns[i], column, StringComparison.Ordinal)) return i;
            for (int i = 0; i < Columns.Length; i++) if (string.Equals(Columns[i], column, StringComparison.OrdinalIgnoreCase)) return i;
            throw new ArgumentException("No column named \"" + column + "\". The columns are: " + string.Join(", ", Columns));
        }

        public object this[int row, string column] { get { return Rows[row][Index(column)]; } }

        public void Add(params object[] values)
        {
            object[] r = new object[Columns.Length];
            for (int i = 0; i < r.Length && values != null && i < values.Length; i++) r[i] = values[i];
            Rows.Add(r);
        }

        public double[] Numbers(string column)
        {
            int c = Index(column);
            double[] v = new double[Rows.Count];
            for (int i = 0; i < v.Length; i++) v[i] = Num(Rows[i][c]);
            return v;
        }

        public string[] Texts(string column)
        {
            int c = Index(column);
            string[] v = new string[Rows.Count];
            for (int i = 0; i < v.Length; i++) v[i] = Show(Rows[i][c]);
            return v;
        }

        public static double Num(object o)
        {
            if (o == null) return double.NaN;
            if (o is double) return (double)o;
            if (o is long) return (long)o;
            if (o is int) return (int)o;
            if (o is bool) return (bool)o ? 1 : 0;
            double d;
            return Values.TryNumber(o.ToString(), false, out d) ? d : double.NaN;
        }

        public static string Show(object o)
        {
            if (o == null) return "";
            if (o is double)
            {
                double d = (double)o;
                if (double.IsNaN(d)) return "";
                return d.ToString("G12", CultureInfo.InvariantCulture);
            }
            if (o is long) return ((long)o).ToString(CultureInfo.InvariantCulture);
            if (o is DateTime) { DateTime t = (DateTime)o; return t.ToString(t.TimeOfDay.Ticks == 0 ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }
            if (o is IFormattable) return ((IFormattable)o).ToString(null, CultureInfo.InvariantCulture);
            return o.ToString();
        }

        public string ToMarkdown(int maxRows)
        {
            StringBuilder sb = new StringBuilder();
            if (Columns.Length == 0) return "(no columns)\n";
            sb.Append("| ");
            for (int i = 0; i < Columns.Length; i++) sb.Append(i > 0 ? " | " : "").Append(Cell(Columns[i]));
            sb.Append(" |\n|");
            for (int i = 0; i < Columns.Length; i++) sb.Append(" --- |");
            sb.Append('\n');
            int n = Math.Min(Rows.Count, Math.Max(0, maxRows));
            for (int r = 0; r < n; r++)
            {
                sb.Append("| ");
                for (int i = 0; i < Columns.Length; i++) sb.Append(i > 0 ? " | " : "").Append(Cell(Show(Rows[r][i])));
                sb.Append(" |\n");
            }
            if (Rows.Count > n) sb.Append("(").Append((Rows.Count - n).ToString("N0", CultureInfo.InvariantCulture)).Append(" more rows)\n");
            if (Rows.Count == 0) sb.Append("(no rows)\n");
            return sb.ToString();
        }

        static string Cell(string s)
        {
            s = (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|");
            return s.Length > 200 ? s.Substring(0, 200) + "…" : s;
        }

        public void Print() { Print(50); }

        public void Print(int maxRows) { Console.Write(ToMarkdown(maxRows)); }

        public override string ToString() { return ToMarkdown(50); }

        public void SaveCsv(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(string.Join(",", Array.ConvertAll(Columns, Quote))).Append("\r\n");
            foreach (object[] r in Rows)
            {
                for (int i = 0; i < Columns.Length; i++) sb.Append(i > 0 ? "," : "").Append(Quote(Show(r[i])));
                sb.Append("\r\n");
            }
            File.WriteAllText(Files.Full(path), sb.ToString(), new UTF8Encoding(true));
        }

        static string Quote(string s)
        {
            s = s ?? "";
            return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        public void SaveXlsx(string path)
        {
            XlsxSheet sh = Sheet(this);
            sh.Name = XlsxWriter.SheetName(sh.Name, new List<XlsxSheet>());
            File.WriteAllBytes(Files.Full(path), XlsxWriter.Build(new List<XlsxSheet> { sh }, Path.GetFileNameWithoutExtension(path)));
        }

        public static void SaveXlsx(string path, params Table[] sheets)
        {
            List<XlsxSheet> all = new List<XlsxSheet>();
            foreach (Table t in sheets) { XlsxSheet s = Sheet(t); s.Name = XlsxWriter.SheetName(string.IsNullOrEmpty(t.Name) ? "Sheet" + (all.Count + 1) : t.Name, all); all.Add(s); }
            File.WriteAllBytes(Files.Full(path), XlsxWriter.Build(all, Path.GetFileNameWithoutExtension(path)));
        }

        static bool Typed(Table t, int c)
        {
            bool dates = true, formulas = true, any = false;
            foreach (object[] r in t.Rows)
            {
                if (c >= r.Length || r[c] == null) continue;
                string s = r[c] as string, bad;
                if (s == null) return false;
                if (s.Length == 0) continue;
                any = true;
                if (dates && !XlsxWriter.IsDate(s)) dates = false;
                if (formulas && !(s.Length > 1 && s[0] == '=' && s.IndexOf("HYPERLINK", StringComparison.OrdinalIgnoreCase) < 0 && XlsxWriter.SafeFormula(s.Substring(1), out bad))) formulas = false;
                if (!dates && !formulas) return false;
            }
            return any;
        }

        static XlsxSheet Sheet(Table t)
        {
            XlsxSheet sh = new XlsxSheet();
            sh.Name = string.IsNullOrEmpty(t.Name) ? "Sheet1" : t.Name;
            sh.Header = true;
            List<XlsxCell> head = new List<XlsxCell>();
            foreach (string c in t.Columns) { XlsxCell x = new XlsxCell(); x.Kind = XlsxCell.Text; x.Value = c; x.Bold = true; head.Add(x); }
            sh.Rows.Add(head);
            bool[] typed = new bool[t.Columns.Length];
            for (int c = 0; c < typed.Length; c++) typed[c] = Typed(t, c);
            foreach (object[] r in t.Rows)
            {
                List<XlsxCell> row = new List<XlsxCell>();
                for (int c = 0; c < r.Length; c++)
                {
                    object o = r[c];
                    XlsxCell x = new XlsxCell();
                    if (o == null) x.Kind = XlsxCell.Empty;
                    else if (c < typed.Length && typed[c] && (o as string ?? "").Length > 0) x = XlsxWriter.Typed((string)o, false, null, null);
                    else if (o is double || o is long || o is int) { double d = Num(o); if (double.IsNaN(d) || double.IsInfinity(d)) x.Kind = XlsxCell.Empty; else { x.Kind = XlsxCell.Number; x.Num = d; x.Value = Show(o); } }
                    else if (o is bool) { x.Kind = XlsxCell.Bool; x.Value = (bool)o ? "TRUE" : "FALSE"; }
                    else { x.Kind = XlsxCell.Text; x.Value = Show(o); }
                    row.Add(x);
                }
                sh.Rows.Add(row);
            }
            return sh;
        }

        public static Table Load(string path) { return Load(path, null); }

        public static Table Load(string path, string sheet)
        {
            List<Table> all = Values.Read(Files.Full(path), sheet);
            if (all.Count == 0) throw new InvalidDataException("No table found in " + path);
            return all[0];
        }
    }

    public sealed class Db : IDisposable
    {
        IntPtr db;

        public Db() : this(null) { }

        public Db(string path)
        {
            string file = string.IsNullOrEmpty(path) ? ":memory:" : Files.Full(path);
            if (Sqlite.Version() == null) throw new NotSupportedException("SQLite is not available: Windows 10 or newer ships it as winsqlite3.dll.");
            if (Sqlite.sqlite3_open16(file, out db) != 0) { string e = Error(); Close(); throw new IOException("Can't open the database: " + e); }
            Functions.Register(db);
        }

        internal readonly Dictionary<string, List<string>> notes = new Dictionary<string, List<string>>();
        internal readonly Dictionary<string, int> offsets = new Dictionary<string, int>();

        internal void Interrupt() { IntPtr d = db; if (d != IntPtr.Zero) Sqlite.sqlite3_interrupt(d); }

        internal void Told(string name, Grid g)
        {
            List<string> l;
            int at;
            if (notes.TryGetValue(name, out l)) g.Notes.AddRange(l);
            if (offsets.TryGetValue(name, out at)) g.Offset = at;
        }

        internal void Walk(string sql, Action<IntPtr> row)
        {
            Each(sql, null, delegate(IntPtr st) { while (Step(st) == Sqlite.Row) row(st); });
        }

        internal bool Swap(string a, string b)
        {
            string[] v = (Sqlite.Version() ?? "").Split('.');
            int major, minor;
            if (v.Length < 2 || !int.TryParse(v[0], out major) || !int.TryParse(v[1], out minor) || major == 3 && minor < 26) return false;
            const string between = "mingent_between";
            Exec("begin");
            try
            {
                Exec("alter table " + Name(a) + " rename to " + Name(between));
                Exec("alter table " + Name(b) + " rename to " + Name(a));
                Exec("alter table " + Name(between) + " rename to " + Name(b));
                Exec("commit");
            }
            catch (IOException) { try { Exec("rollback"); } catch (IOException) { } return false; }
            List<string> n;
            int o;
            if (notes.TryGetValue(a, out n)) { notes[a] = notes.ContainsKey(b) ? notes[b] : new List<string>(); notes[b] = n; }
            if (offsets.TryGetValue(a, out o)) { offsets[a] = offsets.ContainsKey(b) ? offsets[b] : -1; offsets[b] = o; }
            return true;
        }

        public static Db Open() { return new Db(null); }

        public static Db Open(string path) { return new Db(path); }

        public void Dispose() { Close(); }

        public void Close()
        {
            if (db == IntPtr.Zero) return;
            Sqlite.sqlite3_close_v2(db);
            db = IntPtr.Zero;
        }

        string Error() { return db == IntPtr.Zero ? "unknown error" : Marshal.PtrToStringUni(Sqlite.sqlite3_errmsg16(db)); }

        public int Exec(string sql, params object[] args)
        {
            int changes = 0;
            Each(sql, args, delegate(IntPtr st) { while (Step(st) == Sqlite.Row) { } changes += Sqlite.sqlite3_changes(db); });
            return changes;
        }

        public Table Query(string sql, params object[] args)
        {
            List<Table> all = new List<Table>();
            All(sql, args, all);
            return all.Count > 0 ? all[all.Count - 1] : new Table();
        }

        internal static List<string> Statements(string sql)
        {
            List<string> l = new List<string>();
            if (Regex.IsMatch(sql, @"\bcreate\s+(?:temp(?:orary)?\s+)?trigger\b", RegexOptions.IgnoreCase)) { l.Add(sql); return l; }
            int from = 0;
            for (int i = 0; i <= sql.Length; i++)
            {
                if (i == sql.Length || sql[i] == ';')
                {
                    string s = sql.Substring(from, i - from).Trim();
                    if (Regex.Replace(s, @"--[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline).Trim().Length > 0) l.Add(s);
                    from = i + 1;
                    continue;
                }
                char c = sql[i], end = c == '[' ? ']' : c;
                if (c == '\'' || c == '"' || c == '`' || c == '[') { int k = sql.IndexOf(end, i + 1); i = k < 0 ? sql.Length - 1 : k; }
                else if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-') { int k = sql.IndexOf('\n', i); i = k < 0 ? sql.Length - 1 : k; }
                else if (c == '/' && i + 1 < sql.Length && sql[i + 1] == '*') { int k = sql.IndexOf("*/", i + 2, StringComparison.Ordinal); i = k < 0 ? sql.Length - 1 : k + 1; }
            }
            return l;
        }

        internal int All(string sql, object[] args, List<Table> into)
        {
            int silent = 0;
            Each(sql, args, delegate(IntPtr st)
            {
                int n = Sqlite.sqlite3_column_count(st);
                if (n == 0) { while (Step(st) == Sqlite.Row) { } silent++; return; }
                string[] cols = new string[n];
                for (int i = 0; i < n; i++) cols[i] = Marshal.PtrToStringUni(Sqlite.sqlite3_column_name16(st, i)) ?? ("column" + (i + 1));
                Table t = new Table(cols);
                t.Name = Said(Sqlite.sqlite3_sql(st));
                while (Step(st) == Sqlite.Row)
                {
                    object[] r = new object[n];
                    for (int i = 0; i < n; i++) r[i] = Column(st, i);
                    t.Rows.Add(r);
                }
                into.Add(t);
            });
            return silent;
        }

        static string Said(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            List<byte> b = new List<byte>();
            for (int i = 0; b.Count < 4000; i++) { byte x = Marshal.ReadByte(p, i); if (x == 0) break; b.Add(x); }
            return Regex.Replace(Encoding.UTF8.GetString(b.ToArray()), @"\s+", " ").Trim().TrimEnd(';');
        }

        public object Scalar(string sql, params object[] args)
        {
            Table t = Query(sql, args);
            return t.Rows.Count > 0 && t.Columns.Length > 0 ? t.Rows[0][0] : null;
        }

        public List<string> Tables()
        {
            List<string> l = new List<string>();
            foreach (object[] r in Query("select name from sqlite_master where type in ('table','view') and name not like 'sqlite_%' order by name").Rows) l.Add(Table.Show(r[0]));
            return l;
        }

        public string Describe()
        {
            StringBuilder sb = new StringBuilder();
            foreach (string t in Tables())
            {
                Table cols = Query("select name, type from pragma_table_info(?)", t);
                long rows = Convert.ToInt64(Scalar("select count(*) from " + Name(t)) ?? 0L);
                sb.Append(Name(t)).Append(" (").Append(rows.ToString("N0", CultureInfo.InvariantCulture)).Append(rows == 1 ? " row): " : " rows): ");
                for (int i = 0; i < cols.Count; i++) sb.Append(i > 0 ? ", " : "").Append(Name(Table.Show(cols.Rows[i][0]))).Append(' ').Append(Table.Show(cols.Rows[i][1]).Length > 0 ? Table.Show(cols.Rows[i][1]) : "ANY");
                sb.Append('\n');
            }
            return sb.Length > 0 ? sb.ToString() : "(no tables)\n";
        }

        public static string Name(string name) { return "\"" + (name ?? "").Replace("\"", "\"\"") + "\""; }

        public List<string> Import(string path) { return Import(path, null, null); }

        public List<string> Import(string path, string name) { return Import(path, name, null); }

        public List<string> Import(string path, string name, string sheet)
        {
            string full = Files.Full(path);
            List<Table> tables = Values.Read(full, sheet);
            List<string> made = new List<string>();
            string baseName = string.IsNullOrEmpty(name) ? Values.SqlName(Path.GetFileNameWithoutExtension(full)) : name;
            for (int i = 0; i < tables.Count; i++)
            {
                string tn = tables.Count == 1 ? baseName : baseName + "_" + Values.SqlName(tables[i].Name);
                Import(tables[i], tn);
                notes[tn] = tables[i].Notes;
                offsets[tn] = tables[i].Offset;
                made.Add(tn);
            }
            return made;
        }

        public void Import(Table t, string name)
        {
            string[] types = Values.ColumnTypes(t);
            foreach (string c in t.Columns) if (Taken.Contains(c)) clash.Add(c);
            StringBuilder sb = new StringBuilder("create table ").Append(Name(name)).Append(" (");
            for (int i = 0; i < t.Columns.Length; i++) sb.Append(i > 0 ? ", " : "").Append(Name(t.Columns[i])).Append(' ').Append(types[i]);
            sb.Append(')');
            Exec("drop table if exists " + Name(name));
            Exec(sb.ToString());
            if (t.Rows.Count == 0) return;
            string ins = "insert into " + Name(name) + " values (" + string.Join(",", Array.ConvertAll(t.Columns, delegate(string c) { return "?"; })) + ")";
            Exec("begin");
            try
            {
                Prepared(ins, delegate(IntPtr st)
                {
                    foreach (object[] r in t.Rows)
                    {
                        Sqlite.sqlite3_reset(st);
                        Bind(st, r);
                        if (Step(st) != Sqlite.Done) throw new IOException(Error());
                    }
                });
                Exec("commit");
            }
            catch { try { Exec("rollback"); } catch (IOException) { } throw; }
        }

        int Step(IntPtr st)
        {
            int rc = Sqlite.sqlite3_step(st);
            if (rc != Sqlite.Row && rc != Sqlite.Done) throw new IOException("SQL error: " + Error());
            return rc;
        }

        static object Column(IntPtr st, int i)
        {
            switch (Sqlite.sqlite3_column_type(st, i))
            {
                case Sqlite.Integer: return Sqlite.sqlite3_column_int64(st, i);
                case Sqlite.Float: return Sqlite.sqlite3_column_double(st, i);
                case Sqlite.Null: return null;
                case Sqlite.Blob: return "(" + Sqlite.sqlite3_column_bytes16(st, i) + " bytes)";
                default: return Marshal.PtrToStringUni(Sqlite.sqlite3_column_text16(st, i), Sqlite.sqlite3_column_bytes16(st, i) / 2);
            }
        }

        static void Bind(IntPtr st, object[] args)
        {
            int n = Sqlite.sqlite3_bind_parameter_count(st);
            for (int i = 0; i < n; i++)
            {
                object o = args != null && i < args.Length ? args[i] : null;
                if (o == null) Sqlite.sqlite3_bind_null(st, i + 1);
                else if (o is long || o is int || o is short || o is byte) Sqlite.sqlite3_bind_int64(st, i + 1, Convert.ToInt64(o));
                else if (o is double || o is float || o is decimal) { double d = Convert.ToDouble(o); if (double.IsNaN(d)) Sqlite.sqlite3_bind_null(st, i + 1); else Sqlite.sqlite3_bind_double(st, i + 1, d); }
                else if (o is bool) Sqlite.sqlite3_bind_int64(st, i + 1, (bool)o ? 1 : 0);
                else if (o is DateTime) Sqlite.sqlite3_bind_text16(st, i + 1, ((DateTime)o).ToString(((DateTime)o).TimeOfDay.Ticks == 0 ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), -1, Sqlite.Transient);
                else Sqlite.sqlite3_bind_text16(st, i + 1, Table.Show(o), -1, Sqlite.Transient);
            }
        }

        void Prepared(string sql, Action<IntPtr> use)
        {
            byte[] b = Encoding.UTF8.GetBytes(sql + "\0");
            GCHandle h = GCHandle.Alloc(b, GCHandleType.Pinned);
            try
            {
                IntPtr st, tail;
                if (Sqlite.sqlite3_prepare_v2(db, h.AddrOfPinnedObject(), b.Length, out st, out tail) != 0) throw new IOException("SQL error: " + Error());
                try { use(st); }
                finally { Sqlite.sqlite3_finalize(st); }
            }
            finally { h.Free(); }
        }

        static readonly HashSet<string> Taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "order", "group", "index", "table", "check", "default", "transaction", "values", "set", "limit", "references", "unique", "primary", "to", "from", "case", "in", "on", "select", "where", "union", "join", "add", "not", "create", "drop" };
        readonly HashSet<string> clash = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly Regex Word = new Regex(@"'(?:[^']|'')*'|""(?:[^""]|"""")*""|`[^`]*`|\[[^\]]*\]|--[^\n]*|/\*.*?\*/|\b[A-Za-z]+\b(?=(\s*(?:[,)=<>!+\-*/|;%]|$)|\s+(?:as|is|in|like|between|desc|asc|and|or|from|not|collate|then|else|end|when|glob|having|order|limit|group|union|where)\b)?)", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

        internal string Named(string sql)
        {
            if (clash.Count == 0) return sql;
            string before = "";
            return Word.Replace(sql, delegate(Match m)
            {
                string w = m.Value, was = before;
                if (!char.IsLetter(w[0])) { before = "x"; return w; }
                before = w.ToLowerInvariant();
                return m.Groups[1].Success && clash.Contains(w) && !(before == "not" || before == "case" || before == "from" && was != "select" && was != "by") ? "\"" + w + "\"" : w;
            });
        }

        void Each(string sql, object[] args, Action<IntPtr> use)
        {
            if (db == IntPtr.Zero) throw new ObjectDisposedException("Db");
            byte[] b = Encoding.UTF8.GetBytes(Named(sql) + "\0");
            GCHandle h = GCHandle.Alloc(b, GCHandleType.Pinned);
            try
            {
                IntPtr start = h.AddrOfPinnedObject();
                long end = start.ToInt64() + b.Length - 1;
                IntPtr at = start;
                bool bound = false;
                while (at.ToInt64() < end)
                {
                    IntPtr st, tail;
                    if (Sqlite.sqlite3_prepare_v2(db, at, (int)(end - at.ToInt64()) + 1, out st, out tail) != 0) throw new IOException("SQL error: " + Error());
                    if (st == IntPtr.Zero) break;
                    try
                    {
                        if (!bound && Sqlite.sqlite3_bind_parameter_count(st) > 0) { Bind(st, args); bound = true; }
                        use(st);
                    }
                    finally { Sqlite.sqlite3_finalize(st); }
                    if (tail == IntPtr.Zero || tail.ToInt64() <= at.ToInt64()) break;
                    at = tail;
                }
            }
            finally { h.Free(); }
        }

        public static Table Run(string sql, params string[] files)
        {
            using (Db d = new Db())
            {
                foreach (string f in files) d.Import(f);
                return d.Query(sql);
            }
        }
    }

    static class Functions
    {
        static readonly Dictionary<int, List<double[]>> states = new Dictionary<int, List<double[]>>();
        static int next = 1;
        static readonly List<Delegate> keep = new List<Delegate>();
        const int Utf16 = 4, Deterministic = 0x800;

        public static void Register(IntPtr db)
        {
            Scalar(db, "sqrt", 1, delegate(double[] a) { return Math.Sqrt(a[0]); });
            Scalar(db, "power", 2, delegate(double[] a) { return Math.Pow(a[0], a[1]); });
            Scalar(db, "pow", 2, delegate(double[] a) { return Math.Pow(a[0], a[1]); });
            Scalar(db, "exp", 1, delegate(double[] a) { return Math.Exp(a[0]); });
            Scalar(db, "ln", 1, delegate(double[] a) { return Math.Log(a[0]); });
            Scalar(db, "log", 1, delegate(double[] a) { return Math.Log10(a[0]); });
            Scalar(db, "log", 2, delegate(double[] a) { return Math.Log(a[1], a[0]); });
            Scalar(db, "log10", 1, delegate(double[] a) { return Math.Log10(a[0]); });
            Scalar(db, "log2", 1, delegate(double[] a) { return Math.Log(a[0], 2); });
            Scalar(db, "floor", 1, delegate(double[] a) { return Math.Floor(a[0]); });
            Scalar(db, "ceil", 1, delegate(double[] a) { return Math.Ceiling(a[0]); });
            Scalar(db, "ceiling", 1, delegate(double[] a) { return Math.Ceiling(a[0]); });
            Scalar(db, "trunc", 1, delegate(double[] a) { return Math.Truncate(a[0]); });
            Scalar(db, "sign", 1, delegate(double[] a) { return Math.Sign(a[0]); });
            Scalar(db, "mod", 2, delegate(double[] a) { return a[0] - a[1] * Math.Floor(a[0] / a[1]); });
            Scalar(db, "pi", 0, delegate(double[] a) { return Math.PI; });
            Scalar(db, "sin", 1, delegate(double[] a) { return Math.Sin(a[0]); });
            Scalar(db, "cos", 1, delegate(double[] a) { return Math.Cos(a[0]); });
            Scalar(db, "tan", 1, delegate(double[] a) { return Math.Tan(a[0]); });
            Scalar(db, "asin", 1, delegate(double[] a) { return Math.Asin(a[0]); });
            Scalar(db, "acos", 1, delegate(double[] a) { return Math.Acos(a[0]); });
            Scalar(db, "atan", 1, delegate(double[] a) { return Math.Atan(a[0]); });
            Scalar(db, "atan2", 2, delegate(double[] a) { return Math.Atan2(a[0], a[1]); });
            Scalar(db, "degrees", 1, delegate(double[] a) { return a[0] * 180 / Math.PI; });
            Scalar(db, "radians", 1, delegate(double[] a) { return a[0] * Math.PI / 180; });
            Aggregate(db, "median", 1, delegate(List<double[]> v) { return Stats.Median(Col(v, 0)); });
            Aggregate(db, "median", 2, delegate(List<double[]> v) { return Stats.Median(Col(v, 0)); });
            Aggregate(db, "percentile", 2, delegate(List<double[]> v) { return v.Count == 0 ? double.NaN : Stats.Percentile(Col(v, 0), v[0][1] > 0 && v[0][1] < 1 ? v[0][1] * 100 : v[0][1]); });
            Aggregate(db, "stdev", 1, delegate(List<double[]> v) { return Stats.StdDev(Col(v, 0)); });
            Aggregate(db, "stddev", 1, delegate(List<double[]> v) { return Stats.StdDev(Col(v, 0)); });
            Aggregate(db, "stdev_pop", 1, delegate(List<double[]> v) { return Stats.StdDevPop(Col(v, 0)); });
            Aggregate(db, "variance", 1, delegate(List<double[]> v) { return Stats.Variance(Col(v, 0)); });
            Aggregate(db, "var_pop", 1, delegate(List<double[]> v) { return Stats.VariancePop(Col(v, 0)); });
            Aggregate(db, "mode", 1, delegate(List<double[]> v) { return Stats.Mode(Col(v, 0)); });
            Aggregate(db, "corr", 2, delegate(List<double[]> v) { return Stats.Correlation(Col(v, 0), Col(v, 1)); });
            Aggregate(db, "covar", 2, delegate(List<double[]> v) { return Stats.Covariance(Col(v, 0), Col(v, 1)); });
            Aggregate(db, "slope", 2, delegate(List<double[]> v) { return Stats.Linear(Col(v, 1), Col(v, 0)).Slope; });
            Aggregate(db, "intercept", 2, delegate(List<double[]> v) { return Stats.Linear(Col(v, 1), Col(v, 0)).Intercept; });
            Aggregate(db, "r2", 2, delegate(List<double[]> v) { return Stats.Linear(Col(v, 1), Col(v, 0)).R2; });
        }

        static double[] Col(List<double[]> v, int c)
        {
            double[] r = new double[v.Count];
            for (int i = 0; i < r.Length; i++) r[i] = v[i][c];
            return r;
        }

        static double Arg(IntPtr argv, int i)
        {
            IntPtr v = Marshal.ReadIntPtr(argv, i * IntPtr.Size);
            int t = Sqlite.sqlite3_value_type(v);
            if (t == Sqlite.Null) return double.NaN;
            if (t == Sqlite.Integer || t == Sqlite.Float) return Sqlite.sqlite3_value_double(v);
            double d;
            return Values.TryNumber(Marshal.PtrToStringUni(Sqlite.sqlite3_value_text16(v)), false, out d) ? d : double.NaN;
        }

        static void Result(IntPtr ctx, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) Sqlite.sqlite3_result_null(ctx);
            else Sqlite.sqlite3_result_double(ctx, d);
        }

        static void Scalar(IntPtr db, string name, int n, Func<double[], double> f)
        {
            Sqlite.Func fn = delegate(IntPtr ctx, int argc, IntPtr argv)
            {
                try
                {
                    double[] a = new double[argc];
                    for (int i = 0; i < argc; i++) { a[i] = Arg(argv, i); if (double.IsNaN(a[i])) { Sqlite.sqlite3_result_null(ctx); return; } }
                    Result(ctx, f(a));
                }
                catch (Exception e) { Sqlite.sqlite3_result_error16(ctx, name + ": " + e.Message, -1); }
            };
            lock (keep) keep.Add(fn);
            Sqlite.sqlite3_create_function16(db, name, n, Utf16 | Deterministic, IntPtr.Zero, fn, null, null);
        }

        static void Aggregate(IntPtr db, string name, int n, Func<List<double[]>, double> f)
        {
            Sqlite.Func step = delegate(IntPtr ctx, int argc, IntPtr argv)
            {
                try
                {
                    double[] a = new double[argc];
                    for (int i = 0; i < argc; i++) a[i] = Arg(argv, i);
                    if (double.IsNaN(a[0]) || (argc > 1 && double.IsNaN(a[1]))) return;
                    IntPtr p = Sqlite.sqlite3_aggregate_context(ctx, 4);
                    if (p == IntPtr.Zero) return;
                    int id = Marshal.ReadInt32(p);
                    lock (states)
                    {
                        if (id == 0) { id = next++; Marshal.WriteInt32(p, id); states[id] = new List<double[]>(); }
                        states[id].Add(a);
                    }
                }
                catch (Exception e) { Sqlite.sqlite3_result_error16(ctx, name + ": " + e.Message, -1); }
            };
            Sqlite.Final final = delegate(IntPtr ctx)
            {
                try
                {
                    IntPtr p = Sqlite.sqlite3_aggregate_context(ctx, 0);
                    List<double[]> v = null;
                    if (p != IntPtr.Zero)
                    {
                        int id = Marshal.ReadInt32(p);
                        lock (states) if (id != 0 && states.TryGetValue(id, out v)) states.Remove(id);
                    }
                    Result(ctx, f(v ?? new List<double[]>()));
                }
                catch (Exception e) { Sqlite.sqlite3_result_error16(ctx, name + ": " + e.Message, -1); }
            };
            lock (keep) { keep.Add(step); keep.Add(final); }
            Sqlite.sqlite3_create_function16(db, name, n, Utf16 | Deterministic, IntPtr.Zero, null, step, final);
        }
    }

    static class Values
    {
        static readonly Regex Iso = new Regex(@"^\d{4}-\d{2}-\d{2}([ T]\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:?\d{2})?)?$");
        static readonly Regex Dotted = new Regex(@"^(\d{1,2})\.(\d{1,2})\.(\d{4})( (\d{1,2})[:.](\d{2})([:.](\d{2}))?)?$");
        static readonly Regex Slashed = new Regex(@"^(\d{1,2})/(\d{1,2})/(\d{4})( (\d{1,2}):(\d{2})(:(\d{2}))?)?$");
        static readonly Regex YearSlash = new Regex(@"^(\d{4})/(\d{1,2})/(\d{1,2})$");
        static readonly Regex Money = new Regex(@"^[\s ]*([-+(]?)[\s ]*([$€£¥]|kr|EUR|USD|GBP)?[\s ]*([-+]?[\d\s .,']*\d)[\s ]*([$€£¥%]|kr|EUR|USD|GBP)?[\s ]*\)?[\s ]*$");

        public static string SqlName(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s ?? "") sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_');
            string r = Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
            if (r.Length == 0) r = "data";
            if (char.IsDigit(r[0])) r = "t_" + r;
            return r;
        }

        static readonly Regex UsThousands = new Regex(@"^\d{1,3}(,\d{3})+(\.\d+)?$"), EuThousands = new Regex(@"^\d{1,3}(\.\d{3})+(,\d+)?$"), CommaDecimal = new Regex(@"^\d+,\d+$"), Plain = new Regex(@"^\d*\.?\d+$");

        public static bool TryNumber(string s, bool decimalComma, out double d)
        {
            d = 0;
            if (string.IsNullOrEmpty(s)) return false;
            string t = s.Trim();
            if (!decimalComma && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return !double.IsNaN(d) && !double.IsInfinity(d);
            Match m = Money.Match(t);
            if (!m.Success) return false;
            string num = m.Groups[3].Value.Replace(" ", "").Replace("\u00a0", "").Replace("'", "");
            bool negative = m.Groups[1].Value == "-" || m.Groups[1].Value == "(";
            if (num.StartsWith("-") || num.StartsWith("+")) { negative |= num[0] == '-'; num = num.Substring(1); }
            if (!decimalComma && UsThousands.IsMatch(num)) num = num.Replace(",", "");
            else if (EuThousands.IsMatch(num)) num = num.Replace(".", "").Replace(',', '.');
            else if (CommaDecimal.IsMatch(num)) num = num.Replace(',', '.');
            else if (!Plain.IsMatch(num)) return false;
            if (!double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return false;
            if (negative) d = -d;
            if (m.Groups[4].Value == "%") d /= 100;
            return true;
        }

        public static string[] ColumnTypes(Table t)
        {
            string[] types = new string[t.Columns.Length];
            for (int c = 0; c < types.Length; c++)
            {
                bool any = false, ints = true, nums = true;
                foreach (object[] r in t.Rows)
                {
                    object o = c < r.Length ? r[c] : null;
                    if (o == null) continue;
                    any = true;
                    if (o is long) continue;
                    if (o is double) { ints = false; continue; }
                    ints = nums = false;
                    break;
                }
                types[c] = !any ? "" : ints ? "INTEGER" : nums ? "REAL" : "TEXT";
            }
            return types;
        }

        public static List<Table> Read(string path, string sheet)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("File not found: " + path);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            List<Table> l = new List<Table>();
            if (ext == ".xlsx" || ext == ".xlsm")
            {
                foreach (KeyValuePair<string, List<List<string>>> sh in DocText.XlsxSheets(path, 2000000))
                {
                    if (sheet != null && !string.Equals(sh.Key, sheet, StringComparison.OrdinalIgnoreCase)) continue;
                    if (sh.Value.Count == 0) continue;
                    Table t = FromGrid(sh.Value, false);
                    t.Name = sh.Key;
                    l.Add(t);
                }
                if (l.Count == 0) throw new InvalidDataException(sheet != null ? "No sheet named \"" + sheet + "\" with data in " + Path.GetFileName(path) : "No data in " + Path.GetFileName(path));
                return l;
            }
            if (ext == ".csv" || ext == ".tsv")
            {
                long size = new FileInfo(path).Length;
                if (size > 1200L * 1024 * 1024) throw new InvalidDataException(Path.GetFileName(path) + " has " + ModelCatalog.Size(size) + ", which is too much to load at once. Go through it line by line with run_code and add up what is needed.");
                using (StreamReader r = Reader(path))
                {
                    char[] start = new char[65536];
                    int n = r.ReadBlock(start, 0, start.Length), end = n == start.Length ? Array.LastIndexOf(start, '\n') : n;
                    string first = new string(start, 0, end > 0 ? end : n);
                    char delim = ext == ".tsv" ? '\t' : Sniff(first);
                    Table big = FromGrid(CsvFlow.Rows(new Ahead(new string(start, 0, n), r), delim), delim == ';');
                    big.Name = Path.GetFileNameWithoutExtension(path);
                    l.Add(big);
                    return l;
                }
            }
            string text = ReadText(path);
            Table one;
            if (ext == ".json" || ext == ".jsonl" || ext == ".ndjson" || (ext != ".csv" && ext != ".tsv" && text.TrimStart().StartsWith("[")))
                one = FromJson(text, ext != ".json");
            else
            {
                char delim = ext == ".tsv" ? '\t' : Sniff(text);
                one = FromGrid(XlsxWriter.Csv(text.Replace("\r\n", "\n").Replace('\r', '\n'), delim), delim == ';');
            }
            one.Name = Path.GetFileNameWithoutExtension(path);
            l.Add(one);
            return l;
        }

        static StreamReader Reader(string path)
        {
            byte[] b = new byte[4096];
            int n;
            using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) n = s.Read(b, 0, 4096);
            bool wide = n >= 2 && (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF), utf8 = true;
            if (!wide)
                using (StreamReader t = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false, true), false, 1 << 16))
                    try { char[] c = new char[65536]; while (t.Read(c, 0, c.Length) > 0) { } }
                    catch (DecoderFallbackException) { utf8 = false; }
            return new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), utf8 ? (Encoding)new UTF8Encoding(false) : Encoding.GetEncoding(1252), true, 1 << 16);
        }

        internal static string ReadText(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            int start = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0;
            try { return new UTF8Encoding(false, true).GetString(b, start, b.Length - start); }
            catch (DecoderFallbackException) { return Encoding.GetEncoding(1252).GetString(b, start, b.Length - start); }
        }

        static char Sniff(string text)
        {
            string[] lines = (text.Length > 65536 ? text.Substring(0, 65536) : text).Replace("\r\n", "\n").Split('\n');
            char best = ',';
            int bestScore = -1;
            foreach (char d in new[] { ',', ';', '\t', '|' })
            {
                int first = -1, same = 0, n = 0;
                for (int i = 0; i < lines.Length && n < 30; i++)
                {
                    if (lines[i].Trim().Length == 0) continue;
                    int count = 0;
                    bool q = false;
                    foreach (char c in lines[i]) { if (c == '"') q = !q; else if (c == d && !q) count++; }
                    n++;
                    if (first < 0) first = count;
                    else if (count == first) same++;
                }
                int score = first <= 0 ? -1 : same * 100 + first;
                if (score > bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        static Table FromGrid(List<List<string>> grid, bool decimalComma)
        {
            while (grid.Count > 0 && grid[grid.Count - 1].TrueForAll(delegate(string s) { return string.IsNullOrEmpty(s) || s.Trim().Length == 0; })) grid.RemoveAt(grid.Count - 1);
            int width = 0;
            List<string> skipped = new List<string>();
            int top = HeadRow(grid, decimalComma);
            if (top > 0)
            {
                for (int i = 0; i < top; i++) { string s = string.Join(" ", grid[i].FindAll(delegate(string x) { return !string.IsNullOrEmpty(x) && x.Trim().Length > 0; }).ToArray()).Trim(); if (s.Length > 0) skipped.Add(s); }
                grid.RemoveRange(0, top);
            }
            foreach (List<string> r in grid) width = Math.Max(width, r.Count);
            if (grid.Count == 0 || width == 0) return new Table();
            bool header = true;
            int numeric = 0, filled = 0;
            foreach (string s in grid[0]) { if (string.IsNullOrEmpty(s)) continue; filled++; double d; if (TryNumber(s, decimalComma, out d)) numeric++; }
            if (filled > 0 && numeric == filled && grid.Count > 1) header = false;
            string[] cols = new string[width];
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < width; c++)
            {
                string nm = header && c < grid[0].Count ? (grid[0][c] ?? "").Trim() : "";
                if (nm.Length == 0) nm = "column" + (c + 1);
                string u = nm;
                for (int k = 2; used.Contains(u); k++) u = nm + "_" + k;
                used.Add(u);
                cols[c] = u;
            }
            Table t = new Table(cols);
            for (int r = header ? 1 : 0; r < grid.Count; r++)
            {
                object[] row = new object[width];
                for (int c = 0; c < width; c++) { string s = c < grid[r].Count ? grid[r][c] : null; row[c] = string.IsNullOrEmpty(s) || s.Trim().Length == 0 ? null : s; }
                t.Rows.Add(row);
                grid[r] = null;
            }
            if (skipped.Count > 0) { string s = string.Join(" / ", skipped.ToArray()); t.Notes.Add("The table starts below other text, which was left out: " + (s.Length > 160 ? s.Substring(0, 159) + "\u2026" : s)); }
            int blank = t.Rows.RemoveAll(delegate(object[] r) { return Array.TrueForAll(r, delegate(object o) { return o == null; }); });
            t.Offset = blank > 0 ? -1 : top + (header ? 1 : 0);
            if (blank > 0 && blank < 1000) t.Notes.Add(blank + (blank == 1 ? " empty row was" : " empty rows were") + " left out.");
            Type(t, decimalComma);
            return t;
        }

        static int HeadRow(List<List<string>> grid, bool decimalComma)
        {
            int look = Math.Min(20, grid.Count);
            int[] filled = new int[look], words = new int[look];
            Dictionary<int, int> usual = new Dictionary<int, int>();
            for (int i = 0; i < Math.Min(80, grid.Count); i++)
            {
                int n = 0, w = 0;
                double d;
                foreach (string s in grid[i]) if (!string.IsNullOrEmpty(s) && s.Trim().Length > 0) { n++; if (!TryNumber(s, decimalComma, out d)) w++; }
                if (i < look) { filled[i] = n; words[i] = w; }
                if (n > 1) { int k; usual.TryGetValue(n, out k); usual[n] = k + 1; }
            }
            int wide = 0, best = 0;
            foreach (KeyValuePair<int, int> kv in usual) if (kv.Value > best || kv.Value == best && kv.Key > wide) { best = kv.Value; wide = kv.Key; }
            if (wide < 2 || grid.Count < 3) return 0;
            for (int i = 0; i < look - 1; i++)
            {
                if (filled[i] < Math.Max(2, wide * 0.6)) continue;
                if (i == 0 || words[i] * 2 < filled[i]) return i == 0 ? 0 : i;
                return i;
            }
            return 0;
        }

        static readonly Regex Nothing = new Regex(@"^(n/?a|n\.a\.|nan|null|none|nil|-+|\u2013|\u2014|\?+|#n/a|#value!|#div/0!|#ref!|\.|unknown|missing|puuttuu|ei tiedossa|k\.? ?a\.?|unbekannt)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Regex MonthOf = new Regex(@"^(?:(?<m>\d{1,2})[/.\-](?<y>(?:19|20)\d{2})|(?<y>(?:19|20)\d{2})[/.\-](?<m>\d{1,2})|(?<y>(?:19|20)\d{2})M(?<m>\d{2})|(?<w>\p{L}{3,}\.?)[ \-/]?['\u2019]?(?<y>(?:19|20)?\d{2}))$", RegexOptions.CultureInvariant);

        static string Month(string s)
        {
            Match m = MonthOf.Match(s);
            if (!m.Success) return null;
            int mo = 0, y = int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture);
            if (m.Groups["w"].Success)
            {
                string w = m.Groups["w"].Value.TrimEnd('.');
                foreach (string lang in new[] { "en", "fi", "de", "sv", "fr", "es", CultureInfo.CurrentCulture.Name })
                {
                    List<string> l = new List<string> { m.Groups["w"].Value.TrimEnd('.') + " 2001" };
                    GraphTime g = GraphTime.Read(l, lang);
                    if (g != null && g.Step == 'm') { mo = g.At[0].Month; break; }
                }
                if (mo == 0 || w.Length < 3) return null;
            }
            else mo = int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture);
            if (mo < 1 || mo > 12) return null;
            if (y < 100) y += y > 60 ? 1900 : 2000;
            return y.ToString("0000", CultureInfo.InvariantCulture) + "-" + mo.ToString("00", CultureInfo.InvariantCulture);
        }

        static bool Months(Table t, int c)
        {
            Dictionary<string, string> said = new Dictionary<string, string>();
            string like = null;
            foreach (object[] r in t.Rows)
            {
                if (r[c] == null) continue;
                string s = r[c] as string, m;
                if (s == null) return false;
                s = s.Trim();
                if (said.ContainsKey(s)) continue;
                if (said.Count > 1200 || (m = Month(s)) == null) return false;
                said[s] = m;
                if (like == null && s != m) like = s;
            }
            if (said.Count < 2) return false;
            HashSet<string> each = new HashSet<string>(said.Values);
            if (each.Count < said.Count) return false;
            if (like == null) return true;
            foreach (object[] r in t.Rows) if (r[c] != null) r[c] = said[((string)r[c]).Trim()];
            t.Notes.Add(t.Columns[c] + ": months are written like " + said[like] + " here (the file has " + like + "), so they sort and go into charts as they are.");
            return true;
        }

        static void Type(Table t, bool decimalComma)
        {
            for (int c = 0; c < t.Columns.Length; c++)
            {
                if (Months(t, c)) continue;
                bool any = false, allNum = true, allInt = true, allDate = true, dayFirst = false, monthFirst = false;
                int hollow = 0, full = 0;
                string mark = null;
                foreach (object[] r in t.Rows) { string s = r[c] as string; if (s == null) continue; full++; if (Nothing.IsMatch(s.Trim())) { hollow++; mark = mark ?? s.Trim(); } }
                if (hollow > 0 && hollow < full)
                {
                    bool other = true;
                    double q;
                    foreach (object[] r in t.Rows) { string s = r[c] as string; if (s != null && !Nothing.IsMatch(s.Trim()) && !TryNumber(s, decimalComma, out q) && !Iso.IsMatch(s.Trim()) && !Dotted.IsMatch(s.Trim()) && !Slashed.IsMatch(s.Trim())) { other = false; break; } }
                    if (other) { foreach (object[] r in t.Rows) if (r[c] is string && Nothing.IsMatch(((string)r[c]).Trim())) r[c] = null; t.Notes.Add(t.Columns[c] + ": \"" + mark + "\" was read as empty in " + hollow + (hollow == 1 ? " row." : " rows.")); }
                }
                foreach (object[] r in t.Rows)
                {
                    string s = r[c] as string;
                    if (s == null) continue;
                    any = true;
                    double d;
                    string x0 = s.Trim();
                    if (x0.Length > 1 && x0[0] == '0' && char.IsDigit(x0[1])) allNum = false;
                    else if (allNum && TryNumber(s, decimalComma, out d)) { if (allInt && (d != Math.Floor(d) || Math.Abs(d) > 9e15 || x0.IndexOf('%') >= 0)) allInt = false; }
                    else allNum = false;
                    if (allDate)
                    {
                        string x = s.Trim();
                        if (Iso.IsMatch(x) || YearSlash.IsMatch(x) || Dotted.IsMatch(x)) continue;
                        Match m = Slashed.Match(x);
                        if (!m.Success) { allDate = false; continue; }
                        if (int.Parse(m.Groups[1].Value) > 12) dayFirst = true;
                        if (int.Parse(m.Groups[2].Value) > 12) monthFirst = true;
                    }
                }
                if (!any) continue;
                if (allNum && !allDate)
                {
                    foreach (object[] r in t.Rows)
                    {
                        string s = r[c] as string;
                        if (s == null) continue;
                        double d;
                        TryNumber(s, decimalComma, out d);
                        r[c] = allInt ? (object)(long)d : d;
                    }
                }
                else if (allDate && !(dayFirst && monthFirst))
                {
                    foreach (object[] r in t.Rows)
                    {
                        string s = r[c] as string;
                        if (s != null) r[c] = IsoDate(s.Trim(), monthFirst);
                    }
                }
            }
        }

        static string IsoDate(string s, bool monthFirst)
        {
            Match m = Dotted.Match(s);
            bool slash = false;
            if (!m.Success) { m = Slashed.Match(s); slash = m.Success; }
            if (m.Success)
            {
                int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value), y = int.Parse(m.Groups[3].Value);
                int day = slash && monthFirst ? b : a, month = slash && monthFirst ? a : b;
                string d = y.ToString("0000") + "-" + month.ToString("00") + "-" + day.ToString("00");
                if (m.Groups[4].Success) d += " " + int.Parse(m.Groups[5].Value).ToString("00") + ":" + m.Groups[6].Value + ":" + (m.Groups[8].Success ? m.Groups[8].Value : "00");
                return d;
            }
            m = YearSlash.Match(s);
            if (m.Success) return m.Groups[1].Value + "-" + int.Parse(m.Groups[2].Value).ToString("00") + "-" + int.Parse(m.Groups[3].Value).ToString("00");
            return s.Replace('T', ' ');
        }

        static Table FromJson(string text, bool lines)
        {
            List<object> items = new List<object>();
            if (lines && !text.TrimStart().StartsWith("["))
            {
                foreach (string line in text.Split('\n')) if (line.Trim().Length > 0) items.Add(Json.Parse(line));
            }
            else
            {
                object o = Json.Parse(text);
                List<object> arr = o as List<object>;
                if (arr == null)
                {
                    Dictionary<string, object> d = o as Dictionary<string, object>;
                    if (d != null) foreach (object v in d.Values) if (v is List<object>) { arr = (List<object>)v; break; }
                }
                if (arr == null) throw new InvalidDataException("The JSON is not a list of records.");
                items = arr;
            }
            List<string> cols = new List<string>();
            foreach (object it in items)
            {
                Dictionary<string, object> d = it as Dictionary<string, object>;
                if (d == null) { if (!cols.Contains("value")) cols.Add("value"); continue; }
                foreach (string k in d.Keys) if (!cols.Contains(k)) cols.Add(k);
            }
            Table t = new Table(cols.ToArray());
            foreach (object it in items)
            {
                object[] r = new object[cols.Count];
                Dictionary<string, object> d = it as Dictionary<string, object>;
                for (int i = 0; i < cols.Count; i++)
                {
                    object v;
                    if (d == null) v = cols[i] == "value" ? it : null;
                    else if (!d.TryGetValue(cols[i], out v)) v = null;
                    if (v is double) { double x = (double)v; r[i] = x == Math.Floor(x) && Math.Abs(x) < 9e15 ? (object)(long)x : x; }
                    else if (v is bool) r[i] = (bool)v ? 1L : 0L;
                    else if (v == null) r[i] = null;
                    else if (v is string) r[i] = v;
                    else r[i] = Json.Write(v);
                }
                t.Rows.Add(r);
            }
            return t;
        }
    }

    sealed class Repeat
    {
        readonly Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.Ordinal);
        int asked, hit;

        public string One(string s)
        {
            if (s.Length == 0) return "";
            if (asked > 8000 && hit * 4 < asked) return s;
            asked++;
            string had;
            if (seen.TryGetValue(s, out had)) { hit++; return had; }
            if (seen.Count < 4000) seen[s] = s;
            return s;
        }
    }

    sealed class Ahead : TextReader
    {
        readonly string first;
        readonly TextReader rest;
        int at;
        public Ahead(string text, TextReader r) { first = text; rest = r; }
        public override int Read(char[] buffer, int index, int count)
        {
            if (at >= first.Length) return rest.Read(buffer, index, count);
            int n = Math.Min(count, first.Length - at);
            first.CopyTo(at, buffer, index, n);
            at += n;
            return n;
        }
    }

    static class CsvFlow
    {
        public static List<List<string>> Rows(TextReader from, char delim)
        {
            List<List<string>> rows = new List<List<string>>();
            List<Repeat> often = new List<Repeat>();
            List<string> row = new List<string>();
            StringBuilder cell = new StringBuilder();
            char[] b = new char[1 << 16];
            bool quoted = false, was = false, blank = true, maybe = false, cr = false;
            int n, wide = 0;
            Action put = delegate
            {
                while (often.Count <= row.Count) often.Add(new Repeat());
                string s = cell.ToString();
                row.Add(often[row.Count].One(was ? s : s.Trim()));
                cell.Length = 0;
                was = false;
                blank = true;
            };
            while ((n = from.Read(b, 0, b.Length)) > 0)
                for (int i = 0; i < n; i++)
                {
                    char c = b[i];
                    if (cr) { cr = false; if (c == '\n') continue; }
                    if (maybe)
                    {
                        maybe = false;
                        if (c == '"') { cell.Append('"'); continue; }
                        quoted = false;
                    }
                    if (c == '\r') { cr = true; c = '\n'; }
                    if (quoted) { if (c == '"') maybe = true; else cell.Append(c); continue; }
                    if (c == '"' && blank && !was) { cell.Length = 0; quoted = was = true; continue; }
                    if (c == delim) { put(); continue; }
                    if (c == '\n')
                    {
                        put();
                        wide = Math.Max(wide, row.Count);
                        rows.Add(row);
                        row = new List<string>(wide);
                        continue;
                    }
                    if (blank && !char.IsWhiteSpace(c)) blank = false;
                    cell.Append(c);
                }
            if (cell.Length > 0 || row.Count > 0 || was) { put(); rows.Add(row); }
            return rows;
        }
    }
}
