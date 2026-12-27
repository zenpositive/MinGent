using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MinGent
{
    [StructLayout(LayoutKind.Sequential)]
    struct EdgeRect { public float Left, Top, Right, Bottom; }

    [ComImport, Guid("CBFD91D9-51B2-45E4-B3DE-D19CCFB863C5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDCompositionAnimation
    {
        [PreserveSig] int Reset();
        [PreserveSig] int SetAbsoluteBeginTime(long time);
        [PreserveSig] int AddCubic(double begin, float constant, float linear, float quadratic, float cubic);
        [PreserveSig] int AddSinusoidal(double begin, float bias, float amplitude, float frequency, float phase);
        [PreserveSig] int AddRepeat(double begin, double span);
        [PreserveSig] int End(double at, float value);
    }

    [ComImport, Guid("4D93059D-097B-4651-9A60-F0F25116E2F3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDCompositionVisual
    {
        [PreserveSig] int MoveX(IDCompositionAnimation a);
        [PreserveSig] int SetX(float x);
        [PreserveSig] int MoveY(IDCompositionAnimation a);
        [PreserveSig] int SetY(float y);
        [PreserveSig] int SetTransform([MarshalAs(UnmanagedType.IUnknown)] object transform);
        [PreserveSig] int SetMatrix(IntPtr matrix);
        [PreserveSig] int SetTransformParent(IDCompositionVisual v);
        [PreserveSig] int SetEffect([MarshalAs(UnmanagedType.IUnknown)] object effect);
        [PreserveSig] int SetInterpolation(int mode);
        [PreserveSig] int SetBorder(int mode);
        [PreserveSig] int SetClip([MarshalAs(UnmanagedType.IUnknown)] object clip);
        [PreserveSig] int SetClipRect(ref EdgeRect r);
        [PreserveSig] int SetContent([MarshalAs(UnmanagedType.IUnknown)] object content);
        [PreserveSig] int AddVisual(IDCompositionVisual v, bool above, IDCompositionVisual reference);
        [PreserveSig] int RemoveVisual(IDCompositionVisual v);
        [PreserveSig] int RemoveAllVisuals();
        [PreserveSig] int SetCompositeMode(int mode);
    }

    [ComImport, Guid("EACDD04C-117E-4E17-88F4-D1B12B0E3D89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDCompositionTarget
    {
        [PreserveSig] int SetRoot(IDCompositionVisual v);
    }

    [ComImport, Guid("BB8A4953-2C99-4F5A-96F5-4819027FA3AC"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDCompositionSurface
    {
        [PreserveSig] int BeginDraw(IntPtr rect, ref Guid iid, out IntPtr texture, out Point offset);
        [PreserveSig] int EndDraw();
    }

    [ComImport, Guid("71FDE914-40EF-45EF-BD51-68B037C339F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDCompositionScaleTransform
    {
        [PreserveSig] int GrowX(IDCompositionAnimation a);
        [PreserveSig] int SetScaleX(float s);
        [PreserveSig] int GrowY(IDCompositionAnimation a);
        [PreserveSig] int SetScaleY(float s);
        [PreserveSig] int MoveCenterX(IDCompositionAnimation a);
        [PreserveSig] int SetCenterX(float x);
        [PreserveSig] int MoveCenterY(IDCompositionAnimation a);
        [PreserveSig] int SetCenterY(float y);
    }

    [ComImport, Guid("A7929A74-E6B2-4BD6-8B95-4040119CA34D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDCompositionEffectGroup
    {
        [PreserveSig] int FadeTo(IDCompositionAnimation a);
        [PreserveSig] int SetOpacity(float a);
        [PreserveSig] int SetTransform3D(IntPtr t);
    }

    [ComImport, Guid("9842AD7D-D9CF-4908-AED7-48B51DA5E7C2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDCompositionRectangleClip
    {
        [PreserveSig] int MoveLeft(IDCompositionAnimation a);
        [PreserveSig] int SetLeft(float v);
        [PreserveSig] int MoveTop(IDCompositionAnimation a);
        [PreserveSig] int SetTop(float v);
        [PreserveSig] int MoveRight(IDCompositionAnimation a);
        [PreserveSig] int SetRight(float v);
        [PreserveSig] int MoveBottom(IDCompositionAnimation a);
        [PreserveSig] int SetBottom(float v);
        [PreserveSig] int A1(IDCompositionAnimation a);
        [PreserveSig] int TopLeftX(float r);
        [PreserveSig] int A2(IDCompositionAnimation a);
        [PreserveSig] int TopLeftY(float r);
        [PreserveSig] int A3(IDCompositionAnimation a);
        [PreserveSig] int TopRightX(float r);
        [PreserveSig] int A4(IDCompositionAnimation a);
        [PreserveSig] int TopRightY(float r);
        [PreserveSig] int A5(IDCompositionAnimation a);
        [PreserveSig] int BottomLeftX(float r);
        [PreserveSig] int A6(IDCompositionAnimation a);
        [PreserveSig] int BottomLeftY(float r);
        [PreserveSig] int A7(IDCompositionAnimation a);
        [PreserveSig] int BottomRightX(float r);
        [PreserveSig] int A8(IDCompositionAnimation a);
        [PreserveSig] int BottomRightY(float r);
    }

    [ComImport, Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDCompositionDevice
    {
        [PreserveSig] int Commit();
        [PreserveSig] int WaitForCommitCompletion();
        [PreserveSig] int GetFrameStatistics(IntPtr stats);
        [PreserveSig] int CreateTargetForHwnd(IntPtr window, bool topmost, out IDCompositionTarget target);
        [PreserveSig] int CreateVisual(out IDCompositionVisual v);
        [PreserveSig] int CreateSurface(int width, int height, int format, int alpha, out IDCompositionSurface s);
        [PreserveSig] int CreateVirtualSurface(int width, int height, int format, int alpha, out IntPtr s);
        [PreserveSig] int CreateSurfaceFromHandle(IntPtr handle, out IntPtr s);
        [PreserveSig] int CreateSurfaceFromHwnd(IntPtr window, out IntPtr s);
        [PreserveSig] int CreateTranslateTransform(out IntPtr t);
        [PreserveSig] int CreateScaleTransform(out IDCompositionScaleTransform t);
        [PreserveSig] int CreateRotateTransform(out IntPtr t);
        [PreserveSig] int CreateSkewTransform(out IntPtr t);
        [PreserveSig] int CreateMatrixTransform(out IntPtr t);
        [PreserveSig] int CreateTransformGroup(IntPtr list, int count, out IntPtr t);
        [PreserveSig] int CreateTranslateTransform3D(out IntPtr t);
        [PreserveSig] int CreateScaleTransform3D(out IntPtr t);
        [PreserveSig] int CreateRotateTransform3D(out IntPtr t);
        [PreserveSig] int CreateMatrixTransform3D(out IntPtr t);
        [PreserveSig] int CreateTransform3DGroup(IntPtr list, int count, out IntPtr t);
        [PreserveSig] int CreateEffectGroup(out IDCompositionEffectGroup e);
        [PreserveSig] int CreateRectangleClip(out IDCompositionRectangleClip c);
        [PreserveSig] int CreateAnimation(out IDCompositionAnimation a);
        [PreserveSig] int CheckDeviceState(out bool valid);
    }

    static class Compositor
    {
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);
        [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice(IntPtr dxgi, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IDCompositionDevice device);

        [StructLayout(LayoutKind.Sequential)]
        struct Box { public int Left, Top, Front, Right, Bottom, Back; }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void Upload(IntPtr context, IntPtr target, uint part, ref Box box, IntPtr pixels, uint row, uint depth);

        static IntPtr d3d, context;
        static Upload upload;
        static int state;
        static readonly ManualResetEvent built = new ManualResetEvent(false);
        public static IDCompositionDevice Device;

        public static void Warm()
        {
            if (state != 0) return;
            state = 1;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT || Environment.OSVersion.Version < new Version(6, 3)) { state = 3; built.Set(); return; }
            Thread t = new Thread(delegate()
            {
                try
                {
                    int level;
                    foreach (int driver in new[] { 1, 5 })
                        if (D3D11CreateDevice(IntPtr.Zero, driver, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out d3d, out level, out context) >= 0) break;
                        else d3d = context = IntPtr.Zero;
                }
                catch (Exception) { d3d = IntPtr.Zero; }
                built.Set();
            });
            t.IsBackground = true;
            t.Start();
        }

        public static bool Ready
        {
            get
            {
                if (state == 2) return true;
                if (state == 3) return false;
                Warm();
                if (state == 3 || !built.WaitOne(state == 1 ? 400 : 0)) return false;
                state = 3;
                if (d3d == IntPtr.Zero) return false;
                try
                {
                    Guid dxgi = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), id = typeof(IDCompositionDevice).GUID;
                    IntPtr p;
                    if (Marshal.QueryInterface(d3d, ref dxgi, out p) < 0) return false;
                    int hr = DCompositionCreateDevice(p, ref id, out Device);
                    Marshal.Release(p);
                    if (hr < 0 || Device == null) return false;
                    IntPtr table = Marshal.ReadIntPtr(context);
                    upload = (Upload)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, 48 * IntPtr.Size), typeof(Upload));
                    state = 2;
                }
                catch (Exception) { state = 3; }
                return state == 2;
            }
        }

        public static void Break() { state = 3; }

        static Guid textureId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

        public static IDCompositionSurface Surface(Bitmap b)
        {
            IDCompositionSurface s;
            if (Device.CreateSurface(b.Width, b.Height, 87, 1, out s) < 0) throw new InvalidOperationException("surface");
            IntPtr texture;
            Point at;
            if (s.BeginDraw(IntPtr.Zero, ref textureId, out texture, out at) < 0) throw new InvalidOperationException("draw");
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                Box box = new Box { Left = at.X, Top = at.Y, Right = at.X + b.Width, Bottom = at.Y + b.Height, Back = 1 };
                upload(context, texture, 0, ref box, d.Scan0, (uint)d.Stride, 0);
            }
            finally
            {
                b.UnlockBits(d);
                Marshal.Release(texture);
                s.EndDraw();
            }
            return s;
        }

        public static IDCompositionAnimation Along(Func<double, double> value, int ms, int delay)
        {
            IDCompositionAnimation a;
            if (Device.CreateAnimation(out a) < 0) throw new InvalidOperationException("animation");
            double from = delay / 1000.0, length = Math.Max(1, ms) / 1000.0;
            if (delay > 0) a.AddCubic(0, (float)value(0), 0, 0, 0);
            int n = Math.Max(8, Math.Min(48, ms / 12));
            double h = length / n, e = 1e-4;
            for (int i = 0; i < n; i++)
            {
                double t0 = i / (double)n, t1 = (i + 1) / (double)n, p0 = value(t0), p1 = value(t1);
                double m0 = (value(Math.Min(1, t0 + e)) - value(Math.Max(0, t0 - e))) / (Math.Min(1, t0 + e) - Math.Max(0, t0 - e)) / n;
                double m1 = (value(Math.Min(1, t1 + e)) - value(Math.Max(0, t1 - e))) / (Math.Min(1, t1 + e) - Math.Max(0, t1 - e)) / n;
                a.AddCubic(from + i * h, (float)p0, (float)(m0 / h), (float)((3 * (p1 - p0) - 2 * m0 - m1) / (h * h)), (float)((2 * (p0 - p1) + m0 + m1) / (h * h * h)));
            }
            a.End(from + length, (float)value(1));
            return a;
        }
    }

    sealed class Layer
    {
        readonly Stage stage;
        internal readonly IDCompositionVisual Visual;
        public readonly int Width, Height;

        internal Layer(Stage s, Bitmap b)
        {
            stage = s;
            if (Compositor.Device.CreateVisual(out Visual) < 0) throw new InvalidOperationException("visual");
            if (b == null) return;
            Width = b.Width;
            Height = b.Height;
            Visual.SetContent(Compositor.Surface(b));
            Visual.SetInterpolation(1);
            Visual.SetBorder(0);
        }

        public Layer Add(Bitmap b, float x, float y)
        {
            Layer l = new Layer(stage, b);
            l.At(x, y);
            Visual.AddVisual(l.Visual, false, null);
            return l;
        }

        public Layer Group() { return Add(null, 0, 0); }

        public Layer At(float x, float y) { Visual.SetX(x); Visual.SetY(y); return this; }

        public Layer Slide(float x0, float y0, float x1, float y1, int ms, int delay, Func<double, double> curve)
        {
            if (x0 != x1) Visual.MoveX(Compositor.Along(delegate(double t) { return x0 + (x1 - x0) * curve(t); }, ms, delay)); else Visual.SetX(x1);
            if (y0 != y1) Visual.MoveY(Compositor.Along(delegate(double t) { return y0 + (y1 - y0) * curve(t); }, ms, delay)); else Visual.SetY(y1);
            stage.Until(ms + delay);
            return this;
        }

        public Layer Path(Func<double, PointF> at, int ms, int delay)
        {
            Visual.MoveX(Compositor.Along(delegate(double t) { return at(t).X; }, ms, delay));
            Visual.MoveY(Compositor.Along(delegate(double t) { return at(t).Y; }, ms, delay));
            stage.Until(ms + delay);
            return this;
        }

        public Layer Fade(double from, double to, int ms, int delay, Func<double, double> curve)
        {
            IDCompositionEffectGroup e;
            if (Compositor.Device.CreateEffectGroup(out e) < 0) throw new InvalidOperationException("effect");
            if (ms <= 0) e.SetOpacity((float)to);
            else e.FadeTo(Compositor.Along(delegate(double t) { return from + (to - from) * curve(t); }, ms, delay));
            Visual.SetEffect(e);
            stage.Until(ms + delay);
            return this;
        }

        public Layer Scale(Func<double, double> size, float cx, float cy, int ms, int delay)
        {
            IDCompositionScaleTransform s;
            if (Compositor.Device.CreateScaleTransform(out s) < 0) throw new InvalidOperationException("scale");
            s.SetCenterX(cx);
            s.SetCenterY(cy);
            if (ms <= 0) { s.SetScaleX((float)size(1)); s.SetScaleY((float)size(1)); }
            else
            {
                IDCompositionAnimation a = Compositor.Along(size, ms, delay);
                s.GrowX(a);
                s.GrowY(a);
            }
            Visual.SetTransform(s);
            stage.Until(ms + delay);
            return this;
        }

        public Layer Scale(double from, double to, float cx, float cy, int ms, int delay, Func<double, double> curve) { return Scale(delegate(double t) { return from + (to - from) * curve(t); }, cx, cy, ms, delay); }

        IDCompositionRectangleClip clip;

        public Layer Clip(RectangleF r, float top, float bottom)
        {
            if (Compositor.Device.CreateRectangleClip(out clip) < 0) throw new InvalidOperationException("clip");
            clip.SetLeft(r.Left);
            clip.SetTop(r.Top);
            clip.SetRight(r.Right);
            clip.SetBottom(r.Bottom);
            clip.TopLeftX(top); clip.TopLeftY(top); clip.TopRightX(top); clip.TopRightY(top);
            clip.BottomLeftX(bottom); clip.BottomLeftY(bottom); clip.BottomRightX(bottom); clip.BottomRightY(bottom);
            Visual.SetClip(clip);
            return this;
        }

        public Layer ClipEdge(char edge, float from, float to, int ms, int delay, Func<double, double> curve)
        {
            IDCompositionAnimation a = Compositor.Along(delegate(double t) { return from + (to - from) * curve(t); }, ms, delay);
            if (edge == 'l') clip.MoveLeft(a); else if (edge == 't') clip.MoveTop(a); else if (edge == 'r') clip.MoveRight(a); else clip.MoveBottom(a);
            stage.Until(ms + delay);
            return this;
        }

        public Layer Stretch(float x, float y)
        {
            IDCompositionScaleTransform s;
            if (Compositor.Device.CreateScaleTransform(out s) < 0) throw new InvalidOperationException("scale");
            s.SetScaleX(x);
            s.SetScaleY(y);
            Visual.SetTransform(s);
            return this;
        }

        public Layer Plain(Rectangle r, Color c)
        {
            using (Bitmap b = Stage.Clear(8, 8, delegate(Graphics g) { g.Clear(c); })) return Add(b, r.X, r.Y).Sharp().Stretch(r.Width / 8f, r.Height / 8f);
        }

        public Layer Sharp() { Visual.SetInterpolation(0); return this; }

        public void Remove(Layer child) { Visual.RemoveVisual(child.Visual); }
    }

    sealed class Stage
    {
        static readonly Dictionary<IntPtr, KeyValuePair<IDCompositionTarget, IDCompositionVisual>> windows = new Dictionary<IntPtr, KeyValuePair<IDCompositionTarget, IDCompositionVisual>>();
        static readonly List<Stage> playing = new List<Stage>();

        readonly Control window;
        readonly IDCompositionVisual root;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        public readonly Layer Top;
        public Action Over, Swap, Gone;
        int length;
        double began;
        bool shown, ended;
        public bool Beneath;

        Stage(Control w, IDCompositionVisual r)
        {
            window = w;
            root = r;
            Top = new Layer(this, null);
        }

        internal void Until(int ms) { length = Math.Max(length, ms); }

        public double Elapsed { get { return shown ? Motion.Now - began : 0; } }
        public bool Ended { get { return ended; } }

        public static bool Possible(Control c) { return Motion.Allowed(c) && Compositor.Ready; }

        public static Stage Open(Control window)
        {
            if (!window.IsHandleCreated || !Compositor.Ready) return null;
            try
            {
                KeyValuePair<IDCompositionTarget, IDCompositionVisual> w;
                IntPtr h = window.Handle;
                if (!windows.TryGetValue(h, out w))
                {
                    IDCompositionTarget t;
                    IDCompositionVisual v;
                    if (Compositor.Device.CreateTargetForHwnd(h, true, out t) < 0 || Compositor.Device.CreateVisual(out v) < 0) return null;
                    t.SetRoot(v);
                    windows[h] = w = new KeyValuePair<IDCompositionTarget, IDCompositionVisual>(t, v);
                    window.HandleDestroyed += delegate { windows.Remove(h); foreach (Stage s in playing.ToArray()) if (s.window == window) s.End(); };
                }
                return new Stage(window, w.Value);
            }
            catch (Exception) { Compositor.Break(); return null; }
        }

        public bool Show()
        {
            if (ended) return false;
            try
            {
                if (!shown)
                {
                    root.AddVisual(Top.Visual, Beneath, null);
                    playing.Add(this);
                    shown = true;
                }
                if (Compositor.Device.Commit() < 0) { Compositor.Break(); End(); return false; }
                began = Motion.Now;
                return true;
            }
            catch (Exception) { Compositor.Break(); End(); return false; }
        }

        public void Play() { Play(null); }

        public void Play(Action over)
        {
            if (over != null) Over += over;
            if (!Show()) return;
            timer.Interval = Math.Max(15, length + 24);
            timer.Tick += delegate { End(); };
            timer.Start();
        }

        [DllImport("dwmapi.dll")] static extern int DwmFlush();

        public static void NextFrame() { try { DwmFlush(); } catch (Exception) { } }

        public void Settled() { try { Compositor.Device.WaitForCommitCompletion(); } catch (Exception) { } }

        public void End()
        {
            if (ended) return;
            ended = true;
            timer.Stop();
            timer.Dispose();
            playing.Remove(this);
            Action a = Over;
            Over = null;
            if (a != null) try { a(); NextFrame(); } catch (Exception ex) { Program.LogError(ex); }
            if (Swap != null) try { Swap(); } catch (Exception ex) { Program.LogError(ex); }
            try
            {
                root.RemoveVisual(Top.Visual);
                if (Compositor.Device != null) Compositor.Device.Commit();
            }
            catch (Exception) { }
            if (Gone != null) Gone();
        }

        public static void EndAll(Control window) { foreach (Stage s in playing.ToArray()) if (window == null || s.window == window) s.End(); }

        [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr w);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, int rop);

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

        public static void Edges(Control window, Control at, Rectangle area, Graphics g, bool seen)
        {
            foreach (Control c in at.Controls)
            {
                if (!c.Visible) continue;
                EdgeFade f = c as EdgeFade;
                WebGround web = c as WebGround;
                if (web != null && web.Live)
                {
                    Rectangle w = window.RectangleToClient(web.RectangleToScreen(web.ClientRectangle));
                    w.Offset(-area.X, -area.Y);
                    if (w.Right <= 0 || w.Bottom <= 0 || w.X >= area.Width || w.Y >= area.Height) continue;
                    if (!seen) { using (SolidBrush b = new SolidBrush(web.BackColor)) g.FillRectangle(b, w); continue; }
                    Point p = web.PointToScreen(Point.Empty);
                    IntPtr to = g.GetHdc(), screen = GetWindowDC(IntPtr.Zero);
                    BitBlt(to, w.X, w.Y, w.Width, w.Height, screen, p.X, p.Y, 0x00CC0020);
                    ReleaseDC(IntPtr.Zero, screen);
                    g.ReleaseHdc(to);
                    continue;
                }
                if (f == null) { if (c.HasChildren) Edges(window, c, area, g, seen); continue; }
                Rectangle r = window.RectangleToClient(f.RectangleToScreen(f.ClientRectangle));
                r.Offset(-area.X, -area.Y);
                if (r.Right > 0 && r.Bottom > 0 && r.X < area.Width && r.Y < area.Height) f.Onto(g, r);
            }
        }

        public static Bitmap Grab(Control window, Rectangle area) { return Grab(window, area, false); }

        public static Bitmap Grab(Control window, Rectangle area, bool seen)
        {
            Bitmap b = new Bitmap(Math.Max(1, area.Width), Math.Max(1, area.Height), PixelFormat.Format32bppRgb);
            Point corner = window.PointToScreen(Point.Empty);
            int dx = corner.X - window.Left, dy = corner.Y - window.Top;
            using (Graphics g = Graphics.FromImage(b))
            {
                IntPtr to = g.GetHdc(), from = GetWindowDC(window.Handle);
                BitBlt(to, 0, 0, b.Width, b.Height, from, area.X + dx, area.Y + dy, 0x00CC0020);
                ReleaseDC(window.Handle, from);
                g.ReleaseHdc(to);
                Edges(window, window, area, g, seen && GetForegroundWindow() == window.Handle);
            }
            return Solid(b);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DibHead { public int Size, Width, Height; public short Planes, Bits; public int Packing, Bytes, AcrossX, AcrossY, Used, Important, Pad; }

        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref DibHead head, int usage, out IntPtr bits, IntPtr section, int offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr what);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr what);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();

        static readonly bool gdi = Environment.OSVersion.Platform == PlatformID.Win32NT;

        public static Bitmap Paint(int w, int h, Action<Graphics> paint)
        {
            w = Math.Max(1, w);
            h = Math.Max(1, h);
            IntPtr dc = gdi ? CreateCompatibleDC(IntPtr.Zero) : IntPtr.Zero, bits = IntPtr.Zero, dib = IntPtr.Zero, old = IntPtr.Zero;
            DibHead head = new DibHead { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
            if (dc != IntPtr.Zero) dib = CreateDIBSection(dc, ref head, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero)
            {
                if (dc != IntPtr.Zero) DeleteDC(dc);
                Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                using (Graphics g = Graphics.FromImage(b)) paint(g);
                return Solid(b);
            }
            try
            {
                old = SelectObject(dc, dib);
                using (Graphics g = Graphics.FromHdc(dc)) paint(g);
                GdiFlush();
                Bitmap c = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                BitmapData d = c.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                int[] row = new int[w];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(bits.ToInt64() + 4L * w * y), row, 0, w);
                    for (int x = 0; x < w; x++) row[x] |= unchecked((int)0xFF000000);
                    Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w);
                }
                c.UnlockBits(d);
                return c;
            }
            finally
            {
                SelectObject(dc, old);
                DeleteObject(dib);
                DeleteDC(dc);
            }
        }

        public static Bitmap Solid(Bitmap b)
        {
            Bitmap c = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb);
            Rectangle r = new Rectangle(0, 0, b.Width, b.Height);
            BitmapData s = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb), d = c.LockBits(r, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            int[] row = new int[b.Width];
            for (int y = 0; y < b.Height; y++)
            {
                Marshal.Copy(new IntPtr(s.Scan0.ToInt64() + (long)y * s.Stride), row, 0, row.Length);
                for (int x = 0; x < row.Length; x++) row[x] |= unchecked((int)0xFF000000);
                Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row.Length);
            }
            b.UnlockBits(s);
            c.UnlockBits(d);
            b.Dispose();
            return c;
        }

        static int[] Pixels(Bitmap b)
        {
            int[] p = new int[b.Width * b.Height];
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < b.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * b.Width, b.Width);
            b.UnlockBits(d);
            return p;
        }

        static bool Plain(int[] p, out int color)
        {
            Dictionary<int, int> seen = new Dictionary<int, int>();
            int all = 0, most = 0;
            color = 0;
            for (int i = 0; i < p.Length; i += 7)
            {
                int n;
                seen.TryGetValue(p[i], out n);
                seen[p[i]] = ++n;
                all++;
                if (n > most) { most = n; color = p[i]; }
            }
            return most * 10 >= all * 4;
        }

        static bool Near(int a, int b) { return a == b || Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) < 3 && Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) < 3 && Math.Abs((a & 255) - (b & 255)) < 3; }

        static Rectangle Whole(int[] p, int[] q, int w, int h, Rectangle r, int ground)
        {
            Func<int, bool> column = delegate(int x) { for (int y = r.Top; y < r.Bottom; y++) if (!Near(p[y * w + x], ground) || !Near(q[y * w + x], ground)) return true; return false; };
            Func<int, bool> row = delegate(int y) { for (int x = r.Left; x < r.Right; x++) if (!Near(p[y * w + x], ground) || !Near(q[y * w + x], ground)) return true; return false; };
            for (bool grew = true; grew; )
            {
                grew = false;
                int gap = Math.Max(3, Math.Min(r.Height, 40) / 5);
                for (int k = gap; k > 0 && !grew; k--) if (r.Left - k >= 0 && column(r.Left - k)) { r = Rectangle.FromLTRB(r.Left - k, r.Top, r.Right, r.Bottom); grew = true; }
                for (int k = gap, was = r.Right; k > 0 && r.Right == was; k--) if (r.Right + k <= w && column(r.Right + k - 1)) { r.Width += k; grew = true; }
                for (int k = 2, was = r.Top; k > 0 && r.Top == was; k--) if (r.Top - k >= 0 && row(r.Top - k)) { r = Rectangle.FromLTRB(r.Left, r.Top - k, r.Right, r.Bottom); grew = true; }
                for (int k = 2, was = r.Bottom; k > 0 && r.Bottom == was; k--) if (r.Bottom + k <= h && row(r.Bottom + k - 1)) { r.Height += k; grew = true; }
            }
            return r;
        }

        static int Ground(int[] p, int w, int h, Rectangle r, out bool even)
        {
            Dictionary<int, int> seen = new Dictionary<int, int>();
            int all = 0, best = 0, most = 0;
            Action<int, int> look = delegate(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                int c = p[y * w + x], n;
                seen.TryGetValue(c, out n);
                seen[c] = ++n;
                all++;
                if (n > most) { most = n; best = c; }
            };
            for (int x = r.Left - 2; x < r.Right + 2; x++) { look(x, r.Top - 2); look(x, r.Bottom + 1); }
            for (int y = r.Top - 1; y < r.Bottom + 1; y++) { look(r.Left - 2, y); look(r.Right + 1, y); }
            even = all > 0 && most * 10 >= all * 6;
            return best;
        }

        public static Bitmap Shared(Bitmap a, Bitmap b)
        {
            const int CellW = 8, CellH = 4;
            int w = a.Width, h = a.Height, gw = (w + CellW - 1) / CellW, gh = (h + CellH - 1) / CellH;
            int[] p = Pixels(a), q = Pixels(b);
            Rectangle[] cells = new Rectangle[gw * gh];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (p[i] == q[i]) continue;
                    int k = y / CellH * gw + x / CellW;
                    cells[k] = cells[k].IsEmpty ? new Rectangle(x, y, 1, 1) : Rectangle.Union(cells[k], new Rectangle(x, y, 1, 1));
                }
            Queue<int> next = new Queue<int>();
            List<Rectangle> parts = new List<Rectangle>();
            for (int k = 0; k < cells.Length; k++)
            {
                if (cells[k].IsEmpty) continue;
                Rectangle r = cells[k];
                cells[k] = Rectangle.Empty;
                next.Enqueue(k);
                while (next.Count > 0)
                {
                    int at = next.Dequeue(), cx = at % gw, cy = at / gw;
                    for (int y = Math.Max(0, cy - 1); y <= Math.Min(gh - 1, cy + 1); y++)
                        for (int x = Math.Max(0, cx - 2); x <= Math.Min(gw - 1, cx + 2); x++)
                        {
                            int n = y * gw + x;
                            if (cells[n].IsEmpty) continue;
                            r = Rectangle.Union(r, cells[n]);
                            cells[n] = Rectangle.Empty;
                            next.Enqueue(n);
                        }
                }
                parts.Add(r);
            }
            int[] c = (int[])p.Clone();
            int plain;
            bool flat = Plain(p, out plain);
            foreach (Rectangle part in parts)
            {
                bool even = flat;
                Rectangle r = flat ? Whole(p, q, w, h, part, plain) : part;
                int ground = flat ? plain : Ground(p, w, h, r, out even);
                for (int y = r.Top; y < r.Bottom; y++)
                {
                    int left = r.Left > 0 ? p[y * w + r.Left - 1] : ground, right = r.Right < w ? p[y * w + r.Right] : left;
                    if (r.Left == 0) left = right;
                    for (int x = r.Left; x < r.Right; x++)
                    {
                        int v = ground;
                        if (!even)
                        {
                            int t = (x - r.Left) * 256 / r.Width, s = 256 - t;
                            v = unchecked((int)0xFF000000) | ((left >> 16 & 255) * s + (right >> 16 & 255) * t >> 8) << 16 | ((left >> 8 & 255) * s + (right >> 8 & 255) * t >> 8) << 8 | (left & 255) * s + (right & 255) * t >> 8;
                        }
                        c[y * w + x] = v;
                    }
                }
            }
            Bitmap o = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            BitmapData z = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < h; y++) Marshal.Copy(c, y * w, new IntPtr(z.Scan0.ToInt64() + (long)y * z.Stride), w);
            o.UnlockBits(z);
            return o;
        }

        public static Bitmap Ink(int w, int h, Color color, Action<Graphics> white)
        {
            Bitmap c = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
            using (Bitmap b = Paint(c.Width, c.Height, delegate(Graphics g) { g.Clear(Color.Black); white(g); }))
            {
                Rectangle r = new Rectangle(0, 0, b.Width, b.Height);
                BitmapData s = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb), d = c.LockBits(r, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                int[] row = new int[b.Width], ink = new int[256];
                for (int i = 0; i < 256; i++) ink[i] = (i << 24) | ((color.R * i + 127) / 255 << 16) | ((color.G * i + 127) / 255 << 8) | (color.B * i + 127) / 255;
                for (int y = 0; y < b.Height; y++)
                {
                    Marshal.Copy(new IntPtr(s.Scan0.ToInt64() + (long)y * s.Stride), row, 0, row.Length);
                    for (int x = 0; x < row.Length; x++) { int v = row[x]; row[x] = ink[((v >> 16 & 255) + (v >> 8 & 255) + (v & 255) + 1) / 3]; }
                    Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row.Length);
                }
                b.UnlockBits(s);
                c.UnlockBits(d);
            }
            return c;
        }

        public static Bitmap Trail(int w, int h, Color color, Action<Graphics> white)
        {
            Bitmap b = Ink(w, h, color, white);
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            int[] row = new int[b.Width];
            for (int y = 0; y < b.Height; y++)
            {
                IntPtr at = new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride);
                Marshal.Copy(at, row, 0, row.Length);
                for (int x = 0; x < row.Length; x++)
                {
                    int v = row[x], k = 256 - (x * 256 + 128) / row.Length;
                    if (v != 0) row[x] = ((v >> 24 & 255) * k >> 8) << 24 | ((v >> 16 & 255) * k >> 8) << 16 | ((v >> 8 & 255) * k >> 8) << 8 | (v & 255) * k >> 8;
                }
                Marshal.Copy(row, 0, at, row.Length);
            }
            b.UnlockBits(d);
            return b;
        }

        public static Bitmap Clear(int w, int h, Action<Graphics> paint)
        {
            Bitmap b = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) paint(g);
            return b;
        }
    }

    sealed class Veil : Form
    {
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr w, int key, byte alpha, int flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int how);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")] static extern int SetOwner32(IntPtr w, int what, int owner);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] static extern IntPtr SetOwner64(IntPtr w, int what, IntPtr owner);

        static readonly List<Veil> idle = new List<Veil>();

        Veil()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Text = "";
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.Style = unchecked((int)0x80000000);
                p.ExStyle = 0x08280000 | 0xA8;
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetLayeredWindowAttributes(Handle, 0, 255, 2); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }
            base.WndProc(ref m);
        }

        public static Stage Hold(IntPtr owner, IntPtr above, Rectangle area, Action<Layer> build)
        {
            if (!Compositor.Ready) return null;
            Veil v = new Veil();
            IntPtr h = v.Handle;
            if (IntPtr.Size == 8) SetOwner64(h, -8, owner); else SetOwner32(h, -8, owner.ToInt32());
            SetWindowPos(h, (IntPtr)(-2), area.X, area.Y, area.Width, area.Height, 0x10);
            Stage s = Stage.Open(v);
            if (s == null) { v.Dispose(); return null; }
            try { build(s.Top); }
            catch (Exception) { Compositor.Break(); v.Dispose(); return null; }
            s.Gone = delegate { v.Dispose(); };
            if (!s.Show()) return null;
            SetWindowPos(h, above, 0, 0, 0, 0, 0x53);
            return s;
        }

        public static bool Play(Rectangle area, Action<Layer> build, Action started, Action over, Action swap)
        {
            if (!Compositor.Ready) return false;
            Veil v = idle.Count > 0 ? idle[idle.Count - 1] : new Veil();
            idle.Remove(v);
            IntPtr h = v.Handle;
            SetWindowPos(h, (IntPtr)(-1), area.X, area.Y, area.Width, area.Height, 0x10);
            Stage s = Stage.Open(v);
            if (s == null) { v.Dispose(); return false; }
            try { build(s.Top); }
            catch (Exception) { Compositor.Break(); v.Dispose(); return false; }
            s.Over = over;
            s.Swap = swap;
            s.Gone = delegate { ShowWindow(h, 0); if (idle.Count < 3) idle.Add(v); else v.Dispose(); };
            if (started != null) Stage.NextFrame();
            if (!s.Show()) return false;
            SetWindowPos(h, (IntPtr)(-1), 0, 0, 0, 0, 0x53);
            if (started != null) started();
            s.Play(null);
            return true;
        }
    }
}
