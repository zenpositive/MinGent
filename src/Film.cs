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
        long held;
        readonly ReelPage page;
        readonly string plan;
        readonly double fps;
        readonly CancelToken ct;
        readonly List<Inset> insets;
        readonly Queue<KeyValuePair<long, byte[]>> made = new Queue<KeyValuePair<long, byte[]>>();
        readonly object gate = new object();
        Bitmap now;
        public Rectangle Used;
        string error;
        bool over, done = true;

        public FilmReel(ReelPage page, string plan, double fps, CancelToken ct, List<Inset> insets) { this.page = page; this.plan = plan; this.fps = fps; this.ct = ct; this.insets = insets; }

        public bool Covers(long k) { char c = plan[(int)Math.Min(k, plan.Length - 1)]; return c == '0' || c == '1'; }

        public void Start()
        {
            done = false;
            Thread t = new Thread(delegate()
            {
                string err = null;
                int co = Mf.CoInitializeEx(IntPtr.Zero, 0);
                InsetFeed feed = insets.Count > 0 ? new InsetFeed(insets, page) : null;
                try
                {
                    for (int k = 0; k < plan.Length && err == null; k++)
                    {
                        if (plan[k] != '1' && plan[k] != '3') continue;
                        byte[] shot = null;
                        string clips = feed == null ? "" : feed.At(k / fps);
                        for (int tries = 0; tries < 3 && shot == null; tries++)
                        {
                            if (tries > 0) Thread.Sleep(300 * tries);
                            err = page.Shoot("Film.look(" + (k / fps).ToString("0.#####", CultureInfo.InvariantCulture) + (clips.Length > 0 ? "," + clips : "") + ")", plan[k] == '3', out shot);
                            if (ct.IsCancelled) { err = "stopped"; break; }
                        }
                        lock (gate)
                        {
                            while ((made.Count >= Room || held > Most) && !over && !ct.IsCancelled) Monitor.Wait(gate, 200);
                            if (over || ct.IsCancelled) return;
                            if (shot != null) { made.Enqueue(new KeyValuePair<long, byte[]>(k, shot)); held += shot.Length; }
                            Monitor.PulseAll(gate);
                        }
                    }
                }
                catch (Exception e) { err = e.Message; }
                finally
                {
                    if (feed != null) feed.Dispose();
                    if (co >= 0) Mf.CoUninitialize();
                    lock (gate) { if (err != null) error = err; done = true; Monitor.PulseAll(gate); }
                }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.MTA);
            t.Name = "Film";
            t.Start();
        }

        public Bitmap Page(long k)
        {
            char c = plan[(int)Math.Min(k, plan.Length - 1)];
            if (c == '4') return null;
            if (c != '1' && c != '3' || k >= plan.Length) return now;
            byte[] shot = null;
            lock (gate)
            {
                while (made.Count == 0 && error == null && !ct.IsCancelled) Monitor.Wait(gate, 200);
                if (made.Count > 0) { shot = made.Dequeue().Value; held -= shot.Length; }
                Monitor.PulseAll(gate);
            }
            if (ct.IsCancelled) throw new MediaException("stopped");
            if (shot == null) throw new MediaException("the scenes could not be filmed: " + error);
            if (now != null) now.Dispose();
            now = Read(shot);
            Used = Filled(now);
            return now;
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
                for (int i = 0; !done && i < 60; i++) { Monitor.Wait(gate, 500); made.Clear(); Monitor.PulseAll(gate); }
            }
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
