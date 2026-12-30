using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace MinGent
{
    static class WindowShot
    {
        [StructLayout(LayoutKind.Sequential)] struct Extent { public int Width, Height; }
        [StructLayout(LayoutKind.Sequential)] struct TextureShape { public uint Width, Height, Mips, Layers; public int Format; public uint Samples, Quality; public int Usage; public uint Bind, Cpu, Misc; }
        [StructLayout(LayoutKind.Sequential)] struct Mapped { public IntPtr Data; public uint Row, Depth; }

        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string text, int length, out IntPtr made);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr text);
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr name, ref Guid id, out IntPtr factory);
        [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void Move(IntPtr to, IntPtr from, UIntPtr bytes);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Plain(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Flag(IntPtr self, byte on);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Give(IntPtr self, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Turn(IntPtr self, IntPtr a, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ForWindow(IntPtr self, IntPtr window, ref Guid id, out IntPtr item);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReadSize(IntPtr self, out Extent size);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakePool(IntPtr self, IntPtr device, int format, int count, Extent size, out IntPtr pool);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Inner(IntPtr self, ref Guid id, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakeTexture(IntPtr self, ref TextureShape shape, IntPtr data, out IntPtr texture);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Describe(IntPtr self, out TextureShape shape);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Copy(IntPtr self, IntPtr to, IntPtr from);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MapIt(IntPtr self, IntPtr what, uint part, int how, uint flags, out Mapped mapped);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void UnmapIt(IntPtr self, IntPtr what, uint part);

        static readonly Guid itemId = new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760"), itemMaker = new Guid("3628e81b-3cac-4c60-b7f4-23ce0e0c3356"), poolMaker = new Guid("589b103f-6bbc-5df5-a991-02e28b3b66d5");
        static readonly Guid dxgiDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), winrtDevice = new Guid("a37624ab-8d5f-4650-9d3e-9eae3d9bc670"), cursor = new Guid("2c39ae40-7d2e-5044-804e-8b6799d4cf9e"), border = new Guid("f2cdd966-22ae-5ea1-9596-3a289344c3be");
        static readonly Guid access = new Guid("a9b3d012-3df2-4ee3-b8d1-8695f457d3c1"), closable = new Guid("30d5a829-7fa4-4026-83bb-d75bae4ea99e");
        static Guid textureId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        static volatile bool missing;

        sealed class Refused : Exception { public Refused(string step, int code) : base(step + " 0x" + code.ToString("X8")) { } }

        static T Method<T>(IntPtr self, int slot) where T : class
        {
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), slot * IntPtr.Size), typeof(T));
        }

        static void Need(int hr, string step) { if (hr < 0) throw new Refused(step, hr); }

        static IntPtr As(IntPtr self, Guid id, string step) { IntPtr r; Need(Marshal.QueryInterface(self, ref id, out r), step); return r; }

        static IntPtr TryAs(IntPtr self, Guid id) { IntPtr r; return self != IntPtr.Zero && Marshal.QueryInterface(self, ref id, out r) >= 0 ? r : IntPtr.Zero; }

        static void Free(ref IntPtr p) { if (p != IntPtr.Zero) Marshal.Release(p); p = IntPtr.Zero; }

        static void Close(ref IntPtr p)
        {
            IntPtr c = TryAs(p, closable);
            if (c != IntPtr.Zero) Method<Plain>(c, 6)(c);
            Free(ref c);
            Free(ref p);
        }

        static void Off(IntPtr session, Guid id)
        {
            IntPtr s = TryAs(session, id);
            if (s != IntPtr.Zero) Method<Flag>(s, 7)(s, 0);
            Free(ref s);
        }

        static IntPtr Factory(string name, Guid id)
        {
            IntPtr text, factory;
            Need(WindowsCreateString(name, name.Length, out text), "name");
            try { Need(RoGetActivationFactory(text, ref id, out factory), name); }
            finally { WindowsDeleteString(text); }
            return factory;
        }

        public static Bitmap Take(IntPtr window, int patience)
        {
            if (missing || Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
            Bitmap made = null;
            Thread t = new Thread(delegate()
            {
                try { made = Grab(window, patience); }
                catch (Refused) { }
                catch (DllNotFoundException) { missing = true; }
                catch (EntryPointNotFoundException) { missing = true; }
                catch (ExternalException) { }
                catch (ArgumentException) { }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            return t.Join(patience + 4000) ? made : null;
        }

        static Bitmap Grab(IntPtr window, int patience)
        {
            IntPtr device = IntPtr.Zero, context = IntPtr.Zero, dxgi = IntPtr.Zero, plain = IntPtr.Zero, link = IntPtr.Zero, maker = IntPtr.Zero, item = IntPtr.Zero, pool = IntPtr.Zero, session = IntPtr.Zero;
            try
            {
                int level, hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out device, out level, out context);
                if (hr < 0) hr = D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out device, out level, out context);
                Need(hr, "graphics");
                dxgi = As(device, dxgiDevice, "graphics");
                Need(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out plain), "graphics");
                link = As(plain, winrtDevice, "graphics");
                maker = Factory("Windows.Graphics.Capture.GraphicsCaptureItem", itemMaker);
                Guid id = itemId;
                Need(Method<ForWindow>(maker, 3)(maker, window, ref id, out item), "window");
                Free(ref maker);
                Extent size;
                Need(Method<ReadSize>(item, 7)(item, out size), "size");
                size.Width = Math.Max(1, size.Width);
                size.Height = Math.Max(1, size.Height);
                maker = Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool", poolMaker);
                Need(Method<MakePool>(maker, 6)(maker, link, 87, 2, size, out pool), "frames");
                Need(Method<Turn>(pool, 10)(pool, item, out session), "session");
                Off(session, cursor);
                Off(session, border);
                Need(Method<Plain>(session, 6)(session), "start");
                Give next = Method<Give>(pool, 7);
                DateTime until = DateTime.UtcNow.AddMilliseconds(patience);
                Bitmap last = null;
                while (DateTime.UtcNow < until)
                {
                    IntPtr frame;
                    if (next(pool, out frame) < 0 || frame == IntPtr.Zero) { Thread.Sleep(8); continue; }
                    try
                    {
                        if (last != null) last.Dispose();
                        last = Read(device, context, frame);
                    }
                    finally { Close(ref frame); }
                    if (last != null && !Empty(last)) return last;
                    Thread.Sleep(30);
                }
                return last;
            }
            finally
            {
                Close(ref session);
                Close(ref pool);
                Free(ref item);
                Free(ref maker);
                Free(ref link);
                Free(ref plain);
                Free(ref dxgi);
                Free(ref context);
                Free(ref device);
            }
        }

        static Bitmap Read(IntPtr device, IntPtr context, IntPtr frame)
        {
            IntPtr surface = IntPtr.Zero, inner = IntPtr.Zero, texture = IntPtr.Zero, copy = IntPtr.Zero;
            try
            {
                Extent real;
                Need(Method<ReadSize>(frame, 8)(frame, out real), "frame");
                Need(Method<Give>(frame, 6)(frame, out surface), "frame");
                inner = As(surface, access, "frame");
                Need(Method<Inner>(inner, 3)(inner, ref textureId, out texture), "frame");
                TextureShape s;
                Method<Describe>(texture, 10)(texture, out s);
                int w = (int)Math.Min(s.Width, (uint)Math.Max(1, real.Width)), h = (int)Math.Min(s.Height, (uint)Math.Max(1, real.Height));
                s.Usage = 3; s.Bind = 0; s.Cpu = 0x20000; s.Misc = 0; s.Mips = s.Layers = 1;
                Need(Method<MakeTexture>(device, 5)(device, ref s, IntPtr.Zero, out copy), "copy");
                Method<Copy>(context, 47)(context, copy, texture);
                Mapped m;
                Need(Method<MapIt>(context, 14)(context, copy, 0, 1, 0, out m), "read");
                Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                try { for (int y = 0; y < h; y++) Move(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), new IntPtr(m.Data.ToInt64() + (long)y * m.Row), new UIntPtr((uint)(w * 4))); }
                finally { b.UnlockBits(d); Method<UnmapIt>(context, 15)(context, copy, 0); }
                return b;
            }
            finally
            {
                Free(ref copy);
                Free(ref texture);
                Free(ref inner);
                Free(ref surface);
            }
        }

        public static bool Empty(Bitmap b)
        {
            int least = 255, most = 0;
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                {
                    Color c = b.GetPixel((x * 2 + 1) * b.Width / 48, (y * 2 + 1) * b.Height / 48);
                    int v = (c.R * 3 + c.G * 6 + c.B) / 10;
                    least = Math.Min(least, v);
                    most = Math.Max(most, v);
                }
            return most < 10 || most - least < 2 && (most < 10 || least > 245);
        }
    }
}
