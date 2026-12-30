using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class FilmReel
    {
        const int Room = 240;
        const long Most = 70000000;
        long held, wanted;
        readonly ReelPage page;
        readonly string plan;
        readonly double fps;
        readonly CancelToken ct;
        readonly List<Inset> insets;
        readonly List<int[]> parts;
        readonly List<int[]> left = new List<int[]>();
        readonly Dictionary<long, byte[]> made = new Dictionary<long, byte[]>();
        readonly object gate = new object();
        public readonly List<object> Notes = new List<object>(), Trouble = new List<object>();
        Bitmap now;
        public Rectangle Used;
        string error;
        bool over;
        int next = -1, busy;

        public FilmReel(ReelPage page, string plan, double fps, CancelToken ct, List<Inset> insets, List<double[]> pages)
        {
            this.page = page;
            this.plan = plan;
            this.fps = fps;
            this.ct = ct;
            this.insets = insets;
            parts = Cut(plan.Length, fps, pages);
        }

        static List<int[]> Cut(int frames, double fps, List<double[]> pages)
        {
            List<double[]> spans = new List<double[]>();
            pages.Sort(delegate(double[] x, double[] y) { return x[0].CompareTo(y[0]); });
            foreach (double[] p in pages)
            {
                double[] last = spans.Count == 0 ? null : spans[spans.Count - 1];
                if (last != null && p[0] < last[1] - 1e-6) last[1] = Math.Max(last[1], p[1]); else spans.Add(new[] { p[0], p[1] });
            }
            List<int[]> l = new List<int[]>();
            int at = 0;
            foreach (double[] s in spans)
            {
                int a = Math.Max(at, Math.Min(frames, (int)Math.Ceiling(s[0] * fps - 1e-6))), b = Math.Max(a, Math.Min(frames, (int)Math.Ceiling(s[1] * fps - 1e-6)));
                if (a > at) l.Add(new[] { at, a });
                if (b > a) l.Add(new[] { a, b });
                at = b;
            }
            if (at < frames) l.Add(new[] { at, frames });
            return l;
        }

        public int Shares { get { int n = 0; foreach (int[] p in parts) for (int k = p[0]; k < p[1]; k++) if (plan[k] == '1' || plan[k] == '3') { n++; break; } return n; } }

        public bool Covers(long k) { char c = plan[(int)Math.Min(k, plan.Length - 1)]; return c == '0' || c == '1'; }

        string Film(ReelPage p, InsetFeed feed, int[] part, bool first)
        {
            for (int k = part[0]; k < part[1]; k++)
            {
                if (plan[k] != '1' && plan[k] != '3') continue;
                byte[] shot = null;
                string err = null, clips = feed == null ? "" : feed.At(k / fps);
                for (int tries = 0; tries < 3 && shot == null; tries++)
                {
                    if (tries > 0) Thread.Sleep(300 * tries);
                    err = p.Shoot("Film.look(" + (k / fps).ToString("0.#####", CultureInfo.InvariantCulture) + (clips.Length > 0 ? "," + clips : "") + ")", plan[k] == '3', out shot);
                    if (ct.IsCancelled) return "stopped";
                }
                if (shot == null) { part[0] = k; return err ?? "the browser gave no picture"; }
                while (true)
                {
                    int[] early = null;
                    lock (gate)
                    {
                        if (over || ct.IsCancelled) return null;
                        if (k <= Interlocked.Read(ref wanted) || made.Count < Room && held <= Most) { made[k] = shot; held += shot.Length; Monitor.PulseAll(gate); break; }
                        if (first && left.Count > 0) { early = left[0]; left.RemoveAt(0); }
                        else Monitor.Wait(gate, 200);
                    }
                    string bad = early == null ? null : Film(p, feed, early, true);
                    if (bad != null) return bad;
                }
            }
            return null;
        }

        public void Work(ReelPage p, bool first)
        {
            string err = null;
            lock (gate) busy++;
            int co = Mf.CoInitializeEx(IntPtr.Zero, 0);
            InsetFeed feed = null;
            try
            {
                if (first && insets.Count > 0) feed = new InsetFeed(insets, p);
                while (err == null)
                {
                    int[] part = null;
                    lock (gate)
                    {
                        if (over || ct.IsCancelled || error != null) break;
                        if (first && left.Count > 0) { part = left[0]; left.RemoveAt(0); }
                        else if (next + 1 < parts.Count) part = parts[++next];
                        else if (!first || busy <= 1) break;
                        else { Monitor.Wait(gate, 200); continue; }
                    }
                    err = Film(p, feed, part, first);
                    if (err != null && !first) { lock (gate) { left.Add(part); left.Sort(delegate(int[] x, int[] y) { return x[0].CompareTo(y[0]); }); } break; }
                }
                if (!first && err == null && !over)
                {
                    List<object> notes = p.Get("Film.notes") as List<object>, bad = p.Get("Film.trouble()") as List<object>;
                    lock (gate) { if (notes != null) Notes.AddRange(notes); if (bad != null) Trouble.AddRange(bad); }
                }
            }
            catch (Exception e) { err = e.Message; }
            finally
            {
                if (feed != null) feed.Dispose();
                if (co >= 0) Mf.CoUninitialize();
                lock (gate) { if (err != null && first) error = err; busy--; Monitor.PulseAll(gate); }
            }
        }

        public void Start()
        {
            lock (gate) busy++;
            Thread t = new Thread(delegate()
            {
                lock (gate) busy--;
                Work(page, true);
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.MTA);
            t.Name = "Film";
            t.Start();
        }

        sealed class Leaf
        {
            public Bitmap Picture;
            public Rectangle Used;
            public readonly ManualResetEvent Done = new ManualResetEvent(false);
        }

        readonly Dictionary<long, Leaf> leaves = new Dictionary<long, Leaf>();

        void Unfold(long k, byte[] shot)
        {
            Leaf l = new Leaf();
            leaves[k] = l;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Bitmap b = Read(shot); l.Used = Filled(b); l.Picture = b; }
                catch (Exception) { }
                finally { l.Done.Set(); }
            });
        }

        bool Take(long k, out byte[] shot)
        {
            if (!made.TryGetValue(k, out shot)) return false;
            made.Remove(k);
            held -= shot.Length;
            return true;
        }

        public Bitmap Page(long k)
        {
            char c = plan[(int)Math.Min(k, plan.Length - 1)];
            if (c == '4') return null;
            if (c != '1' && c != '3' || k >= plan.Length) return now;
            Leaf leaf;
            byte[] shot = null;
            lock (gate)
            {
                Interlocked.Exchange(ref wanted, k);
                Monitor.PulseAll(gate);
                if (!leaves.TryGetValue(k, out leaf))
                {
                    while (!Take(k, out shot) && error == null && !ct.IsCancelled) Monitor.Wait(gate, 200);
                    if (shot != null) Unfold(k, shot);
                    leaves.TryGetValue(k, out leaf);
                }
                leaves.Remove(k);
                for (long i = k + 1, ahead = 0; ahead < 4 && i < plan.Length && i < k + 60; i++)
                {
                    if (plan[(int)i] != '1' && plan[(int)i] != '3') continue;
                    ahead++;
                    if (!leaves.ContainsKey(i) && Take(i, out shot)) Unfold(i, shot);
                }
                Monitor.PulseAll(gate);
            }
            if (ct.IsCancelled) { if (leaf != null) Drop(leaf); throw new MediaException("stopped"); }
            if (leaf == null) throw new MediaException("the scenes could not be filmed: " + error);
            leaf.Done.WaitOne();
            leaf.Done.Dispose();
            if (leaf.Picture == null) throw new MediaException("a picture of the page could not be read");
            if (now != null) now.Dispose();
            now = leaf.Picture;
            Used = leaf.Used;
            return now;
        }

        static void Drop(Leaf l)
        {
            l.Done.WaitOne();
            l.Done.Dispose();
            if (l.Picture != null) l.Picture.Dispose();
        }

        public void Rest()
        {
            lock (gate) for (int i = 0; busy > 0 && i < 100 && !ct.IsCancelled; i++) Monitor.Wait(gate, 200);
        }

        public static Rectangle Filled(Bitmap b)
        {
            int w = b.Width, h = b.Height, top = -1, low = -1, left = w, right = -1;
            if (b.PixelFormat != PixelFormat.Format32bppPArgb) return new Rectangle(0, 0, w, h);
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int[] row = new int[w];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, w);
                    int a = 0, z = w - 1;
                    while (a < w && row[a] == 0) a++;
                    if (a == w) continue;
                    while (row[z] == 0) z--;
                    if (top < 0) top = y;
                    low = y;
                    if (a < left) left = a;
                    if (z > right) right = z;
                }
            }
            finally { b.UnlockBits(d); }
            return top < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, low + 1);
        }

        public static Bitmap Read(byte[] shot)
        {
            using (MemoryStream ms = new MemoryStream(shot))
            using (Image img = Image.FromStream(ms, true, false))
            {
                Bitmap b = new Bitmap(img.Width, img.Height, (img.PixelFormat & PixelFormat.Alpha) != 0 ? PixelFormat.Format32bppPArgb : PixelFormat.Format32bppRgb);
                using (Graphics g = Graphics.FromImage(b)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(img, new Rectangle(0, 0, b.Width, b.Height)); }
                return b;
            }
        }

        public void Close()
        {
            lock (gate)
            {
                over = true;
                made.Clear();
                Monitor.PulseAll(gate);
                for (int i = 0; busy > 0 && i < 60; i++) { Monitor.Wait(gate, 500); made.Clear(); Monitor.PulseAll(gate); }
            }
            foreach (Leaf l in leaves.Values) Drop(l);
            leaves.Clear();
            if (now != null) { now.Dispose(); now = null; }
        }
    }

    sealed class SharedFrames : IDisposable
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakeFn(IntPtr self, ulong size, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PostFn(IntPtr self, IntPtr buffer, int access, [MarshalAs(UnmanagedType.LPWStr)] string json);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DataFn(IntPtr self, out IntPtr data);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PlainFn(IntPtr self);

        IntPtr buffer;
        public IntPtr Data;

        static Delegate Slot(IntPtr p, int n, Type t) { return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(p), n * IntPtr.Size), t); }

        static IntPtr As(object o, string id)
        {
            if (o == null) return IntPtr.Zero;
            IntPtr u = Marshal.GetIUnknownForObject(o), p;
            Guid g = new Guid(id);
            int hr = Marshal.QueryInterface(u, ref g, out p);
            Marshal.Release(u);
            return hr < 0 ? IntPtr.Zero : p;
        }

        public static SharedFrames Open(object environment, object view, long size)
        {
            IntPtr e = As(environment, "f503db9b-739f-48dd-b151-fdfcf253f54e"), v = As(view, "702e75d4-fd44-434d-9d70-1a68a6b1192a");
            SharedFrames f = new SharedFrames();
            try
            {
                if (e == IntPtr.Zero || v == IntPtr.Zero) return null;
                if (((MakeFn)Slot(e, 24, typeof(MakeFn)))(e, (ulong)size, out f.buffer) < 0 || f.buffer == IntPtr.Zero) return null;
                if (((DataFn)Slot(f.buffer, 4, typeof(DataFn)))(f.buffer, out f.Data) < 0 || f.Data == IntPtr.Zero) { f.Dispose(); return null; }
                if (((PostFn)Slot(v, 116, typeof(PostFn)))(v, f.buffer, 0, "{}") < 0) { f.Dispose(); return null; }
                return f;
            }
            finally
            {
                if (e != IntPtr.Zero) Marshal.Release(e);
                if (v != IntPtr.Zero) Marshal.Release(v);
            }
        }

        public void Dispose()
        {
            IntPtr b = buffer;
            buffer = Data = IntPtr.Zero;
            if (b == IntPtr.Zero) return;
            ((PlainFn)Slot(b, 7, typeof(PlainFn)))(b);
            Marshal.Release(b);
        }
    }

    sealed class ReelPage
    {
        readonly Func<string, object> ask;
        readonly Func<string, bool, byte[]> shoot;
        readonly Func<long, SharedFrames> share;
        SharedFrames frames;
        string error;

        public ReelPage(Func<string, object> ask, Func<string, bool, byte[]> shoot, Func<long, SharedFrames> share) { this.ask = ask; this.shoot = shoot; this.share = share; }

        public object Get(string script) { return ask(script); }

        public IntPtr Memory { get { return frames == null ? IntPtr.Zero : frames.Data; } }

        public void Share(long size)
        {
            Let();
            frames = share(size);
            for (int i = 0; frames != null && i < 40; i++)
            {
                if (Convert.ToBoolean(ask("Film.ready"), CultureInfo.InvariantCulture)) return;
                Thread.Sleep(50);
            }
            Let();
            ask("Film.give(" + size.ToString(CultureInfo.InvariantCulture) + ")");
        }

        public void Let() { if (frames != null) { frames.Dispose(); frames = null; } }

        public void Fail(string why) { error = why; }

        public string Shoot(string before, bool clear, out byte[] data)
        {
            error = null;
            data = shoot(before, clear);
            return data != null ? null : error ?? "the browser gave no picture";
        }
    }

    partial class BrowserPane
    {
        public Func<BrowserPane> StudioWanted;

        public BrowserPane Studio
        {
            get
            {
                Func<BrowserPane> f = StudioWanted;
                try { return f == null ? null : f(); }
                catch (Exception) { return null; }
            }
        }

        public void Retire() { try { BeginInvoke(new Action(Dispose)); } catch (Exception) { } }

        const string Shot = "\"data\":\"";

        void Letters(bool on, CancelToken ct)
        {
            string none;
            Ui(delegate(Pending p)
            {
                ICoreWebView2Settings s;
                if (wv != null && wv.Settings(out s) >= 0 && s != null) s.SetIsWebMessageEnabled(on ? 1 : 0);
                p.Ok(null);
            }, 4000, ct, out none);
        }

        public string Reel(string file, int width, int height, CancelToken ct, Func<ReelPage, string> work)
        {
            string err = Ensure(ct);
            if (err != null) return err;
            lock (opLock)
            {
                Reveal();
                Busy(true);
                object res;
                ReelPage page = null;
                try
                {
                    ArmEvents(ct);
                    AllowFolder(Path.GetDirectoryName(file));
                    Letters(true, ct);
                    err = CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", width, "height", height, "deviceScaleFactor", 1, "mobile", false), ct, out res);
                    if (err == null) err = CdpCall("Emulation.setDefaultBackgroundColorOverride", Json.O("color", Json.O("r", 0, "g", 0, "b", 0, "a", 0)), ct, out res);
                    if (err != null) return err;
                    int start = navStarts;
                    string note;
                    err = Ui(delegate(Pending p)
                    {
                        int hr = wv.Navigate(new Uri(file).AbsoluteUri);
                        if (hr < 0) p.Fail("the page could not be opened (0x" + hr.ToString("X8") + ")"); else p.Ok(null);
                    }, 8000, ct, out note);
                    if (err == null) err = WaitNavigation(start, 3000, 30000, ct, out note);
                    if (err == null) err = Frames(ct);
                    if (err != null) return err;
                    string clip = "\"clip\":{\"x\":0,\"y\":0,\"width\":" + width + ",\"height\":" + height + ",\"scale\":1}}", solid = "{\"format\":\"jpeg\",\"quality\":95," + clip, clear = "{\"format\":\"png\",\"optimizeForSpeed\":true," + clip;
                    page = new ReelPage(delegate(string script)
                    {
                        object v;
                        string bad = Evaluate(script, ct, out v);
                        if (bad != null) throw new MediaException(bad);
                        return v;
                    }, delegate(string before, bool alpha)
                    {
                        string json, bad = Ui(delegate(Pending p)
                        {
                            Cdp("Runtime.evaluate", "{\"expression\":" + Json.Write(before) + "}", new Pending());
                            if (wv == null) { p.Fail("the browser is not running"); return; }
                            WvScriptDone d = new WvScriptDone(delegate(int hr, string got) { if (hr < 0) p.Fail("no picture (0x" + hr.ToString("X8") + ")"); else p.Ok(got); });
                            int r = wv.CallDevToolsProtocolMethod("Page.captureScreenshot", alpha ? clear : solid, d);
                            if (r < 0) p.Fail("no picture (0x" + r.ToString("X8") + ")");
                        }, 20000, ct, out json);
                        if (bad != null) { page.Fail(bad); return null; }
                        int a = json == null ? -1 : json.IndexOf(Shot, StringComparison.Ordinal), b = a < 0 ? -1 : json.IndexOf('"', a + Shot.Length);
                        return b < 0 ? null : Convert.FromBase64String(json.Substring(a + Shot.Length, b - a - Shot.Length));
                    }, delegate(long size)
                    {
                        SharedFrames made = null;
                        string none, bad = Ui(delegate(Pending p) { made = SharedFrames.Open(env, wv, size); p.Ok(null); }, 8000, ct, out none);
                        return bad == null ? made : null;
                    });
                    return work(page);
                }
                catch (MediaException e) { return e.Message; }
                finally
                {
                    CancelToken last = new CancelToken();
                    string none;
                    if (page != null) Ui(delegate(Pending p) { page.Let(); p.Ok(null); }, 4000, last, out none);
                    Letters(false, last);
                    CdpCall("Emulation.setDefaultBackgroundColorOverride", Json.O(), last, out res);
                    CdpCall("Emulation.clearDeviceMetricsOverride", Json.O(), last, out res);
                    Busy(false);
                }
            }
        }
    }
}
