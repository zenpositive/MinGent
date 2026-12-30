using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace MinGent
{
    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfAttributes
    {
        [PreserveSig] int GetItem([In] ref Guid key, IntPtr value);
        [PreserveSig] int GetItemType([In] ref Guid key, out int type);
        [PreserveSig] int CompareItem([In] ref Guid key, IntPtr value, out int result);
        [PreserveSig] int Compare(IntPtr theirs, int match, out int result);
        [PreserveSig] int GetUINT32([In] ref Guid key, out int value);
        [PreserveSig] int GetUINT64([In] ref Guid key, out long value);
        [PreserveSig] int GetDouble([In] ref Guid key, out double value);
        [PreserveSig] int GetGUID([In] ref Guid key, out Guid value);
        [PreserveSig] int GetStringLength([In] ref Guid key, out int length);
        [PreserveSig] int GetString([In] ref Guid key, IntPtr value, int size, IntPtr length);
        [PreserveSig] int GetAllocatedString([In] ref Guid key, out IntPtr value, out int length);
        [PreserveSig] int GetBlobSize([In] ref Guid key, out int size);
        [PreserveSig] int GetBlob([In] ref Guid key, IntPtr buf, int size, IntPtr got);
        [PreserveSig] int GetAllocatedBlob([In] ref Guid key, out IntPtr buf, out int size);
        [PreserveSig] int GetUnknown([In] ref Guid key, [In] ref Guid iid, out IntPtr obj);
        [PreserveSig] int SetItem([In] ref Guid key, IntPtr value);
        [PreserveSig] int DeleteItem([In] ref Guid key);
        [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32([In] ref Guid key, int value);
        [PreserveSig] int SetUINT64([In] ref Guid key, long value);
        [PreserveSig] int SetDouble([In] ref Guid key, double value);
        [PreserveSig] int SetGUID([In] ref Guid key, [In] ref Guid value);
        [PreserveSig] int SetString([In] ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] string value);
        [PreserveSig] int SetBlob([In] ref Guid key, IntPtr buf, int size);
        [PreserveSig] int SetUnknown([In] ref Guid key, IntPtr obj);
        [PreserveSig] int LockStore();
        [PreserveSig] int UnlockStore();
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetItemByIndex(int index, out Guid key, IntPtr value);
        [PreserveSig] int CopyAllItems(IntPtr dest);
    }

    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfMediaType
    {
        [PreserveSig] int GetItem([In] ref Guid key, IntPtr value);
        [PreserveSig] int GetItemType([In] ref Guid key, out int type);
        [PreserveSig] int CompareItem([In] ref Guid key, IntPtr value, out int result);
        [PreserveSig] int Compare(IntPtr theirs, int match, out int result);
        [PreserveSig] int GetUINT32([In] ref Guid key, out int value);
        [PreserveSig] int GetUINT64([In] ref Guid key, out long value);
        [PreserveSig] int GetDouble([In] ref Guid key, out double value);
        [PreserveSig] int GetGUID([In] ref Guid key, out Guid value);
        [PreserveSig] int GetStringLength([In] ref Guid key, out int length);
        [PreserveSig] int GetString([In] ref Guid key, IntPtr value, int size, IntPtr length);
        [PreserveSig] int GetAllocatedString([In] ref Guid key, out IntPtr value, out int length);
        [PreserveSig] int GetBlobSize([In] ref Guid key, out int size);
        [PreserveSig] int GetBlob([In] ref Guid key, IntPtr buf, int size, IntPtr got);
        [PreserveSig] int GetAllocatedBlob([In] ref Guid key, out IntPtr buf, out int size);
        [PreserveSig] int GetUnknown([In] ref Guid key, [In] ref Guid iid, out IntPtr obj);
        [PreserveSig] int SetItem([In] ref Guid key, IntPtr value);
        [PreserveSig] int DeleteItem([In] ref Guid key);
        [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32([In] ref Guid key, int value);
        [PreserveSig] int SetUINT64([In] ref Guid key, long value);
        [PreserveSig] int SetDouble([In] ref Guid key, double value);
        [PreserveSig] int SetGUID([In] ref Guid key, [In] ref Guid value);
        [PreserveSig] int SetString([In] ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] string value);
        [PreserveSig] int SetBlob([In] ref Guid key, IntPtr buf, int size);
        [PreserveSig] int SetUnknown([In] ref Guid key, IntPtr obj);
        [PreserveSig] int LockStore();
        [PreserveSig] int UnlockStore();
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetItemByIndex(int index, out Guid key, IntPtr value);
        [PreserveSig] int CopyAllItems(IntPtr dest);
        [PreserveSig] int GetMajorType(out Guid type);
        [PreserveSig] int IsCompressedFormat(out int compressed);
        [PreserveSig] int IsEqual(IntPtr other, out int flags);
        [PreserveSig] int GetRepresentation(Guid rep, out IntPtr data);
        [PreserveSig] int FreeRepresentation(Guid rep, IntPtr data);
    }

    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfSample
    {
        [PreserveSig] int GetItem([In] ref Guid key, IntPtr value);
        [PreserveSig] int GetItemType([In] ref Guid key, out int type);
        [PreserveSig] int CompareItem([In] ref Guid key, IntPtr value, out int result);
        [PreserveSig] int Compare(IntPtr theirs, int match, out int result);
        [PreserveSig] int GetUINT32([In] ref Guid key, out int value);
        [PreserveSig] int GetUINT64([In] ref Guid key, out long value);
        [PreserveSig] int GetDouble([In] ref Guid key, out double value);
        [PreserveSig] int GetGUID([In] ref Guid key, out Guid value);
        [PreserveSig] int GetStringLength([In] ref Guid key, out int length);
        [PreserveSig] int GetString([In] ref Guid key, IntPtr value, int size, IntPtr length);
        [PreserveSig] int GetAllocatedString([In] ref Guid key, out IntPtr value, out int length);
        [PreserveSig] int GetBlobSize([In] ref Guid key, out int size);
        [PreserveSig] int GetBlob([In] ref Guid key, IntPtr buf, int size, IntPtr got);
        [PreserveSig] int GetAllocatedBlob([In] ref Guid key, out IntPtr buf, out int size);
        [PreserveSig] int GetUnknown([In] ref Guid key, [In] ref Guid iid, out IntPtr obj);
        [PreserveSig] int SetItem([In] ref Guid key, IntPtr value);
        [PreserveSig] int DeleteItem([In] ref Guid key);
        [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32([In] ref Guid key, int value);
        [PreserveSig] int SetUINT64([In] ref Guid key, long value);
        [PreserveSig] int SetDouble([In] ref Guid key, double value);
        [PreserveSig] int SetGUID([In] ref Guid key, [In] ref Guid value);
        [PreserveSig] int SetString([In] ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] string value);
        [PreserveSig] int SetBlob([In] ref Guid key, IntPtr buf, int size);
        [PreserveSig] int SetUnknown([In] ref Guid key, IntPtr obj);
        [PreserveSig] int LockStore();
        [PreserveSig] int UnlockStore();
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetItemByIndex(int index, out Guid key, IntPtr value);
        [PreserveSig] int CopyAllItems(IntPtr dest);
        [PreserveSig] int GetSampleFlags(out int flags);
        [PreserveSig] int SetSampleFlags(int flags);
        [PreserveSig] int GetSampleTime(out long time);
        [PreserveSig] int SetSampleTime(long time);
        [PreserveSig] int GetSampleDuration(out long duration);
        [PreserveSig] int SetSampleDuration(long duration);
        [PreserveSig] int GetBufferCount(out int count);
        [PreserveSig] int GetBufferByIndex(int index, out MfBuffer buffer);
        [PreserveSig] int ConvertToContiguousBuffer(out MfBuffer buffer);
        [PreserveSig] int AddBuffer(MfBuffer buffer);
        [PreserveSig] int RemoveBufferByIndex(int index);
        [PreserveSig] int RemoveAllBuffers();
        [PreserveSig] int GetTotalLength(out int length);
        [PreserveSig] int CopyToBuffer(MfBuffer buffer);
    }

    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfBuffer
    {
        [PreserveSig] int Lock(out IntPtr buffer, out int max, out int current);
        [PreserveSig] int Unlock();
        [PreserveSig] int GetCurrentLength(out int length);
        [PreserveSig] int SetCurrentLength(int length);
        [PreserveSig] int GetMaxLength(out int length);
    }

    [ComImport, Guid("7DC9D5F9-9ED9-44ec-9BBF-0600BB589FBB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Mf2DBuffer
    {
        [PreserveSig] int Lock2D(out IntPtr scanline0, out int pitch);
        [PreserveSig] int Unlock2D();
        [PreserveSig] int GetScanline0AndPitch(out IntPtr scanline0, out int pitch);
        [PreserveSig] int IsContiguousFormat(out int contiguous);
        [PreserveSig] int GetContiguousLength(out int length);
        [PreserveSig] int ContiguousCopyTo(IntPtr dest, int length);
        [PreserveSig] int ContiguousCopyFrom(IntPtr src, int length);
    }

    [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfSourceReader
    {
        [PreserveSig] int GetStreamSelection(int stream, out int selected);
        [PreserveSig] int SetStreamSelection(int stream, int selected);
        [PreserveSig] int GetNativeMediaType(int stream, int index, out MfMediaType type);
        [PreserveSig] int GetCurrentMediaType(int stream, out MfMediaType type);
        [PreserveSig] int SetCurrentMediaType(int stream, IntPtr reserved, MfMediaType type);
        [PreserveSig] int SetCurrentPosition([In] ref Guid format, IntPtr position);
        [PreserveSig] int ReadSample(int stream, int flags, out int actual, out int streamFlags, out long timestamp, out MfSample sample);
        [PreserveSig] int Flush(int stream);
        [PreserveSig] int GetServiceForStream(int stream, [In] ref Guid service, [In] ref Guid iid, out IntPtr obj);
        [PreserveSig] int GetPresentationAttribute(int stream, [In] ref Guid key, IntPtr value);
    }

    [ComImport, Guid("bf94c121-5b05-4e6f-8000-ba598961414d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfTransform
    {
        [PreserveSig] int GetStreamLimits(IntPtr inputLeast, IntPtr inputMost, IntPtr outputLeast, IntPtr outputMost);
        [PreserveSig] int GetStreamCount(IntPtr inputs, IntPtr outputs);
        [PreserveSig] int GetStreamIDs(int inputs, IntPtr inputIds, int outputs, IntPtr outputIds);
        [PreserveSig] int GetInputStreamInfo(int stream, IntPtr info);
        [PreserveSig] int GetOutputStreamInfo(int stream, IntPtr info);
        [PreserveSig] int GetAttributes(out MfAttributes attributes);
    }

    [ComImport, Guid("7b981cf0-560e-4116-9875-b099895f23d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfSourceReaderEx
    {
        [PreserveSig] int GetStreamSelection(int stream, out int selected);
        [PreserveSig] int SetStreamSelection(int stream, int selected);
        [PreserveSig] int GetNativeMediaType(int stream, int index, out MfMediaType type);
        [PreserveSig] int GetCurrentMediaType(int stream, out MfMediaType type);
        [PreserveSig] int SetCurrentMediaType(int stream, IntPtr reserved, MfMediaType type);
        [PreserveSig] int SetCurrentPosition([In] ref Guid format, IntPtr position);
        [PreserveSig] int ReadSample(int stream, int flags, out int actual, out int streamFlags, out long timestamp, out MfSample sample);
        [PreserveSig] int Flush(int stream);
        [PreserveSig] int GetServiceForStream(int stream, [In] ref Guid service, [In] ref Guid iid, out IntPtr obj);
        [PreserveSig] int GetPresentationAttribute(int stream, [In] ref Guid key, IntPtr value);
        [PreserveSig] int SetNativeMediaType(int stream, MfMediaType type, out int flags);
        [PreserveSig] int AddTransformForStream(int stream, MfTransform transform);
        [PreserveSig] int RemoveAllTransformsForStream(int stream);
        [PreserveSig] int GetTransformForStream(int stream, int index, out Guid kind, out MfTransform transform);
    }

    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MfSinkWriter
    {
        [PreserveSig] int AddStream(MfMediaType target, out int stream);
        [PreserveSig] int SetInputMediaType(int stream, MfMediaType input, MfAttributes encoding);
        [PreserveSig] int BeginWriting();
        [PreserveSig] int WriteSample(int stream, MfSample sample);
        [PreserveSig] int SendStreamTick(int stream, long timestamp);
        [PreserveSig] int PlaceMarker(int stream, IntPtr context);
        [PreserveSig] int NotifyEndOfSegment(int stream);
        [PreserveSig] int Flush(int stream);
        [PreserveSig] int Close();
        [PreserveSig] int GetServiceForStream(int stream, [In] ref Guid service, [In] ref Guid iid, out IntPtr obj);
        [PreserveSig] int GetStatistics(int stream, IntPtr stats);
    }

    static class Mf
    {
        [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFShutdown();
        [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFCreateMediaType(out MfMediaType type);
        [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFCreateAttributes(out MfAttributes attributes, int size);
        [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFCreateSample(out MfSample sample);
        [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFCreateMemoryBuffer(int max, out MfBuffer buffer);
        [DllImport("mfreadwrite.dll", ExactSpelling = true)] public static extern int MFCreateSourceReaderFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, MfAttributes attributes, out MfSourceReader reader);
        [DllImport("mfreadwrite.dll", ExactSpelling = true)] public static extern int MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr byteStream, MfAttributes attributes, out MfSinkWriter writer);
        [DllImport("ole32.dll", ExactSpelling = true)] public static extern int PropVariantClear(IntPtr pv);
        [DllImport("ole32.dll", ExactSpelling = true)] public static extern int CoInitializeEx(IntPtr reserved, int flags);
        [DllImport("ole32.dll", ExactSpelling = true)] public static extern void CoUninitialize();
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] public static extern void Copy(IntPtr dest, IntPtr src, IntPtr count);

        public const int FirstVideo = unchecked((int)0xFFFFFFFC), FirstAudio = unchecked((int)0xFFFFFFFD), AllStreams = unchecked((int)0xFFFFFFFE), MediaSource = unchecked((int)0xFFFFFFFF);
        public const int EndOfStream = 0x2, TypeChanged = 0x20, StreamTick = 0x100, ReadError = 0x1;

        public static Guid MajorType = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Subtype = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        public static Guid Video = new Guid("73646976-0000-0010-8000-00AA00389B71"), Audio = new Guid("73647561-0000-0010-8000-00AA00389B71");
        public static Guid Rgb32 = new Guid("00000016-0000-0010-8000-00AA00389B71"), H264 = new Guid("34363248-0000-0010-8000-00AA00389B71");
        public static Guid Pcm = new Guid("00000001-0000-0010-8000-00AA00389B71"), Float = new Guid("00000003-0000-0010-8000-00AA00389B71");
        public static Guid Aac = new Guid("00001610-0000-0010-8000-00AA00389B71"), Mp3 = new Guid("00000055-0000-0010-8000-00AA00389B71");
        public static Guid FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), FrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        public static Guid PixelAspect = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), Interlace = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
        public static Guid Bitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), Stride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        public static Guid Profile = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036"), Aperture = new Guid("d7388766-18fe-48c6-a177-ee894867c8c4");
        public static Guid Rotation = new Guid("c380465d-2271-428c-9b83-ecea3b4a85c1"), Independent = new Guid("c9173739-5e56-461c-b713-46fb995cb95f");
        public static Guid Channels = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"), SampleRate = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
        public static Guid Bits = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"), BlockAlign = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d");
        public static Guid AvgBytes = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731"), Duration = new Guid("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
        public static Guid VideoProcessing = new Guid("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"), AdvancedVideo = new Guid("0f81da2c-b537-4672-a8b2-a681b17307a3");
        public static Guid Hardware = new Guid("a634a91c-822b-41b9-a494-4de4643612b0"), NoThrottle = new Guid("08b845d8-2b74-4afe-9d53-be16d2d5ae4f");
        public static Guid Processors = new Guid("302ea3fc-aa5f-47f9-9f7a-c2188bb16302"), KeepRate = new Guid("2c0afa19-7a97-4d5a-9ee8-16d4fc518d8c");
        public static Guid Nv12 = new Guid("3231564e-0000-0010-8000-00AA00389B71"), Primaries = new Guid("dbfbe4d7-0740-4ee0-8192-850ab0e21935"), Matrix = new Guid("3e23d450-2c75-4d25-a00e-b91670d12327");
        public static Guid Transfer = new Guid("5fb0fce9-be5c-4935-a811-ec838f8eed93"), Range = new Guid("c21b8ee5-b956-4071-8daf-325edf5cab11"), Deep = new Guid("30313050-0000-0010-8000-00AA00389B71");
        public static Guid Container = new Guid("150ff23f-4abc-478b-ac4f-e1916fba1cca"), Mpeg4 = new Guid("dc6cd05d-b9d0-40ef-bd35-fa622c1ab28a"), Mp3Container = new Guid("e438b912-83f1-4de6-9e3a-9ffbc6dd24d1");

        public static string Hex(int hr) { return "0x" + hr.ToString("X8"); }

        public static void Release(object o) { if (o != null) { try { Marshal.ReleaseComObject(o); } catch { } } }

        public static long Pack(int hi, int lo) { return ((long)hi << 32) | (uint)lo; }
        public static void Unpack(long v, out int hi, out int lo) { hi = (int)(v >> 32); lo = (int)(v & 0xFFFFFFFF); }

        public static double Length(MfSourceReader r)
        {
            IntPtr pv = Marshal.AllocCoTaskMem(24);
            try
            {
                for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                if (r.GetPresentationAttribute(MediaSource, ref Duration, pv) < 0) return 0;
                long d = Marshal.ReadInt64(pv, 8);
                PropVariantClear(pv);
                return d > 0 ? d / 1e7 : 0;
            }
            finally { Marshal.FreeCoTaskMem(pv); }
        }

        public static bool Seek(MfSourceReader r, double seconds)
        {
            if (seconds <= 0) return true;
            IntPtr pv = Marshal.AllocCoTaskMem(24);
            try
            {
                for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
                Marshal.WriteInt16(pv, 0, 20);
                Marshal.WriteInt64(pv, 8, (long)(seconds * 1e7));
                Guid none = Guid.Empty;
                return r.SetCurrentPosition(ref none, pv) >= 0;
            }
            finally { Marshal.FreeCoTaskMem(pv); }
        }

        public static MfMediaType Type(Guid major, Guid sub)
        {
            MfMediaType t;
            int hr = MFCreateMediaType(out t);
            if (hr < 0) throw new MediaException("Media Foundation could not make a media type (" + Hex(hr) + ")");
            t.SetGUID(ref MajorType, ref major);
            t.SetGUID(ref Subtype, ref sub);
            return t;
        }

        public static void Check(int hr, string what)
        {
            if (hr < 0) throw new MediaException(what + " (" + Hex(hr) + ")");
        }
    }

    class MediaException : Exception
    {
        public MediaException(string message) : base(message) { }
    }

    sealed class MediaInfo
    {
        public string Path;
        public double Seconds;
        public bool HasVideo, HasAudio;
        public int Width, Height, Rotation, FpsNum, FpsDen;
        public int Channels, Rate, Hdr, Turn, SoundBytes;
        public bool Mirror;
        public double[] Crop;
        public long Bits;
        public string VideoCodec = "", AudioCodec = "";

        public int ShownWidth { get { int w = (Rotation + Turn) % 180 == 90 ? Height : Width; return Crop == null ? w : Math.Max(2, (int)Math.Round(w * Crop[2])); } }
        public int ShownHeight { get { int h = (Rotation + Turn) % 180 == 90 ? Width : Height; return Crop == null ? h : Math.Max(2, (int)Math.Round(h * Crop[3])); } }
        public double Fps { get { return FpsDen > 0 ? (double)FpsNum / FpsDen : 0; } }

        static readonly string[][] Names =
        {
            new[] { "34363248", "H.264" }, new[] { "43564548", "HEVC" }, new[] { "35363248", "HEVC" }, new[] { "30395056", "VP9" }, new[] { "30385056", "VP8" },
            new[] { "31305641", "AV1" }, new[] { "5634504D", "MPEG-4" }, new[] { "3253504D", "MPEG-4" }, new[] { "47504A4D", "Motion JPEG" }, new[] { "3334504D", "MPEG-4" },
            new[] { "00001610", "AAC" }, new[] { "00000055", "MP3" }, new[] { "0000F1AC", "FLAC" }, new[] { "00006C61", "ALAC" }, new[] { "0000704F", "Opus" },
            new[] { "00000001", "PCM" }, new[] { "00000003", "float PCM" }, new[] { "00000161", "WMA" }, new[] { "00000162", "WMA Pro" }, new[] { "00002000", "Dolby AC-3" }
        };

        public static string Codec(Guid g)
        {
            string head = g.ToString("N").Substring(0, 8).ToUpperInvariant();
            foreach (string[] n in Names) if (n[0] == head) return n[1];
            return "";
        }

        public static MediaInfo Probe(string path)
        {
            MediaInfo m = new MediaInfo { Path = path };
            MfSourceReader r;
            int hr = Mf.MFCreateSourceReaderFromURL(System.IO.Path.GetFullPath(path), null, out r);
            if (hr < 0 || r == null) throw new MediaException("Windows can't open " + System.IO.Path.GetFileName(path) + " (" + Mf.Hex(hr) + "). It may be damaged, or Windows has no decoder for its format (HEVC and AV1 need the free extensions from the Microsoft Store)");
            try
            {
                m.Seconds = Mf.Length(r);
                MfMediaType t;
                if (r.GetNativeMediaType(Mf.FirstVideo, 0, out t) >= 0 && t != null)
                {
                    try
                    {
                        m.HasVideo = true;
                        long v;
                        Guid sub;
                        if (t.GetUINT64(ref Mf.FrameSize, out v) >= 0) Mf.Unpack(v, out m.Width, out m.Height);
                        if (t.GetUINT64(ref Mf.FrameRate, out v) >= 0) Mf.Unpack(v, out m.FpsNum, out m.FpsDen);
                        int rot;
                        if (t.GetUINT32(ref Mf.Rotation, out rot) >= 0) m.Rotation = ((rot % 360) + 360) % 360;
                        if (t.GetGUID(ref Mf.Subtype, out sub) >= 0) m.VideoCodec = Codec(sub);
                        m.Hdr = HdrTone.Kind(path, t);
                    }
                    finally { Mf.Release(t); }
                }
                if (r.GetNativeMediaType(Mf.FirstAudio, 0, out t) >= 0 && t != null)
                {
                    try
                    {
                        m.HasAudio = true;
                        Guid sub;
                        t.GetUINT32(ref Mf.Channels, out m.Channels);
                        t.GetUINT32(ref Mf.SampleRate, out m.Rate);
                        t.GetUINT32(ref Mf.AvgBytes, out m.SoundBytes);
                        if (t.GetGUID(ref Mf.Subtype, out sub) >= 0) m.AudioCodec = Codec(sub);
                    }
                    finally { Mf.Release(t); }
                }
            }
            finally { Mf.Release(r); }
            if (m.FpsNum <= 0 || m.FpsDen <= 0) { m.FpsNum = 30; m.FpsDen = 1; }
            if (m.Seconds > 0) m.Bits = (long)(new FileInfo(path).Length * 8.0 / m.Seconds);
            return m;
        }
    }

    sealed class VideoSource : IDisposable
    {
        MfSourceReader reader;
        int width, height, stride, cropX, cropY, cropW, cropH, nativeW, nativeH, nativeRotation;
        bool advanced, full, half;
        HdrTone tone;
        int turned, turn;
        bool mirror;
        double[] crop;
        public int Rotation { get { return (turned + turn) % 360; } }
        public string Detail { get; private set; }
        public long Stamp { get; private set; }
        public double Told { get; private set; }
        public double When { get; private set; }
        MfSample pending;
        long pendingTs, bestTs;
        readonly double shift;
        long[] real;
        int place = -1, late, run, far;
        bool ended;
        Bitmap frame;
        readonly Bitmap[] turns = new Bitmap[2];
        bool have;

        public VideoSource(string path, double start, MediaInfo info, double need) : this(path, start, info.Rotation, need)
        {
            turn = info.Turn; mirror = info.Mirror; crop = info.Crop;
            Cropped();
        }

        void Cropped()
        {
            if (crop == null) return;
            double x = mirror ? 1 - crop[0] - crop[2] : crop[0], y = crop[1], w = crop[2], h = crop[3], nx = x, ny = y;
            int r = Rotation;
            if (r == 90) { nx = 1 - y - h; ny = x; } else if (r == 180) { nx = 1 - x - w; ny = 1 - y - h; } else if (r == 270) { nx = y; ny = 1 - x - w; }
            if (r % 180 == 90) { double t = w; w = h; h = t; }
            int left = (int)Math.Round(nx * cropW / 2) * 2, top = (int)Math.Round(ny * cropH / 2) * 2, wide = Math.Max(2, (int)Math.Round(w * cropW / 2) * 2), tall = Math.Max(2, (int)Math.Round(h * cropH / 2) * 2);
            cropX += left; cropY += top;
            cropW = Math.Min(wide, cropW - left); cropH = Math.Min(tall, cropH - top);
        }

        public VideoSource(string path, double start, MediaInfo info) : this(path, start, info, 0) { }

        public VideoSource(string path, double start, int rotation) : this(path, start, rotation, 0) { }

        bool Deep(string path, double need)
        {
            MfSourceReader r;
            if (Mf.MFCreateSourceReaderFromURL(System.IO.Path.GetFullPath(path), null, out r) < 0 || r == null) return false;
            MfMediaType nt = null;
            bool ok = false;
            try
            {
                r.SetStreamSelection(Mf.AllStreams, 0);
                r.SetStreamSelection(Mf.FirstVideo, 1);
                if (r.GetNativeMediaType(Mf.FirstVideo, 0, out nt) < 0 || nt == null) return false;
                int kind = HdrTone.Kind(path, nt), range;
                if (kind == HdrTone.None) return false;
                long v;
                if (nt.GetUINT64(ref Mf.FrameSize, out v) >= 0) Mf.Unpack(v, out nativeW, out nativeH);
                MfMediaType want = Mf.Type(Mf.Video, Mf.Deep);
                int hr = r.SetCurrentMediaType(Mf.FirstVideo, IntPtr.Zero, want);
                Mf.Release(want);
                if (hr < 0) return false;
                full = nt.GetUINT32(ref Mf.Range, out range) >= 0 && range == 1;
                tone = HdrTone.For(kind);
                half = Math.Max(nativeW, nativeH) >= 1.98 * (need > 0 ? need : 960);
                reader = r;
                return ok = true;
            }
            finally { Mf.Release(nt); if (!ok) Mf.Release(r); }
        }

        VideoSource(string path, double start, int rotation, double need)
        {
            nativeRotation = turned = rotation;
            Told = start;
            shift = MediaShift.Video(path);
            real = Mp4Cut.Uneven(path);
            if (Deep(path, need)) { Shape(); Mf.Seek(reader, start + (start > 0 ? shift : 0)); return; }
            foreach (bool tryAdvanced in new[] { true, false })
            {
                advanced = tryAdvanced;
                MfAttributes a;
                Mf.Check(Mf.MFCreateAttributes(out a, 2), "Media Foundation is not working");
                try
                {
                    Guid key = advanced ? Mf.AdvancedVideo : Mf.VideoProcessing;
                    a.SetUINT32(ref key, 1);
                    MfSourceReader r;
                    int hr = Mf.MFCreateSourceReaderFromURL(System.IO.Path.GetFullPath(path), a, out r);
                    if (hr < 0 || r == null) throw new MediaException("Windows can't open " + System.IO.Path.GetFileName(path) + " (" + Mf.Hex(hr) + ")");
                    r.SetStreamSelection(Mf.AllStreams, 0);
                    r.SetStreamSelection(Mf.FirstVideo, 1);
                    MfMediaType want = Mf.Type(Mf.Video, Mf.Rgb32);
                    hr = r.SetCurrentMediaType(Mf.FirstVideo, IntPtr.Zero, want);
                    Mf.Release(want);
                    if (hr < 0) { Mf.Release(r); if (advanced) continue; throw new MediaException("Windows can't turn the video in " + System.IO.Path.GetFileName(path) + " into pictures (" + Mf.Hex(hr) + "); it may need a codec extension"); }
                    reader = r;
                    if (advanced) AsRecorded(r);
                    MfMediaType nt;
                    if (r.GetNativeMediaType(Mf.FirstVideo, 0, out nt) >= 0 && nt != null)
                    {
                        long v;
                        if (nt.GetUINT64(ref Mf.FrameSize, out v) >= 0) Mf.Unpack(v, out nativeW, out nativeH);
                        Mf.Release(nt);
                    }
                    break;
                }
                finally { Mf.Release(a); }
            }
            Shape();
            Mf.Seek(reader, start + (start > 0 ? shift : 0));
        }

        void Shape()
        {
            MfMediaType t;
            Mf.Check(reader.GetCurrentMediaType(Mf.FirstVideo, out t), "the video format is unknown");
            try
            {
                long v;
                Mf.Check(t.GetUINT64(ref Mf.FrameSize, out v), "the video has no frame size");
                Mf.Unpack(v, out width, out height);
                int s;
                stride = t.GetUINT32(ref Mf.Stride, out s) >= 0 ? s : width * (tone != null ? 2 : 4);
                int cur;
                bool hasCur = t.GetUINT32(ref Mf.Rotation, out cur) >= 0;
                cropX = 0; cropY = 0; cropW = width; cropH = height;
                IntPtr buf = Marshal.AllocCoTaskMem(16);
                try
                {
                    if (t.GetBlob(ref Mf.Aperture, buf, 16, IntPtr.Zero) >= 0)
                    {
                        int ox = Marshal.ReadInt16(buf, 2), oy = Marshal.ReadInt16(buf, 6);
                        int aw = Marshal.ReadInt32(buf, 8), ah = Marshal.ReadInt32(buf, 12);
                        if (aw > 0 && ah > 0 && ox >= 0 && oy >= 0 && ox + aw <= width && oy + ah <= height) { cropX = ox; cropY = oy; cropW = aw; cropH = ah; }
                    }
                }
                finally { Marshal.FreeCoTaskMem(buf); }
                int eff = nativeRotation;
                bool swapped = nativeW > 0 && nativeW != nativeH && cropW == nativeH && cropH == nativeW;
                if (nativeRotation == 90 || nativeRotation == 270) { if (swapped) eff = 0; }
                else if (hasCur) eff = ((cur % 360) + 360) % 360;
                else if (advanced) eff = 0;
                turned = eff;
                Cropped();
                Detail = "native " + nativeW + "x" + nativeH + " rot " + nativeRotation + ", decoded " + cropW + "x" + cropH + (hasCur ? " rot attr " + cur : " no rot attr") + ", turning " + eff + (tone != null ? ", HDR" + (half ? " at half size" : "") : "");
            }
            finally { Mf.Release(t); }
        }

        static void AsRecorded(MfSourceReader r)
        {
            MfSourceReaderEx x = r as MfSourceReaderEx;
            for (int i = 0; x != null && i < 8; i++)
            {
                Guid kind;
                MfTransform t;
                MfAttributes a = null;
                if (x.GetTransformForStream(Mf.FirstVideo, i, out kind, out t) < 0 || t == null) return;
                try { if (kind == Mf.Processors && t.GetAttributes(out a) >= 0 && a != null) a.SetUINT32(ref Mf.KeepRate, 1); }
                finally { Mf.Release(a); Mf.Release(t); }
            }
        }

        bool Next(out MfSample sample, out long ts)
        {
            sample = null; ts = 0;
            while (!ended)
            {
                int actual, flags;
                int hr = reader.ReadSample(Mf.FirstVideo, 0, out actual, out flags, out ts, out sample);
                if (hr < 0 || (flags & Mf.ReadError) != 0) { Mf.Release(sample); sample = null; ended = true; return false; }
                if ((flags & Mf.TypeChanged) != 0) Shape();
                if ((flags & Mf.EndOfStream) != 0) { ended = sample == null; if (sample == null) return false; }
                if (sample != null) { ts = Real(ts); return true; }
            }
            return false;
        }

        long Real(long ts)
        {
            if (real == null) return ts;
            int near = Array.BinarySearch(real, ts);
            if (near < 0) near = ~near;
            if (near == real.Length || near > 0 && ts - real[near - 1] < real[near] - ts) near--;
            bool exact = Math.Abs(real[near] - ts) < 2000;
            if (place < 0)
            {
                if (!exact) { real = null; return ts; }
                place = near;
                run = far = 0;
                return real[place];
            }
            place++;
            int off = near - place;
            if (exact && off == 0) run = far = 0;
            else if (exact && Math.Abs(off) >= 8) far++;
            else if (exact) { run = off == late ? run + 1 : 1; late = off; }
            if (run == 6) { place = near; run = 0; }
            if (place >= real.Length || far == 6) { real = null; return ts; }
            return real[place];
        }

        void Jump(double seconds, long target)
        {
            foreach (double back in new[] { 0, 15, 60, seconds })
            {
                Mf.Release(pending);
                pending = null;
                ended = false;
                place = -1;
                if (!Mf.Seek(reader, Math.Max(0.001, seconds + shift - back))) return;
                MfSample s;
                long ts;
                if (!Next(out s, out ts)) continue;
                pending = s;
                pendingTs = ts;
                if (ts <= target) return;
            }
        }

        public Bitmap At(double seconds)
        {
            long target = (long)Math.Round((seconds + shift) * 1e7) + 5000;
            if (seconds > Told + 8) Jump(seconds, target);
            Told = seconds;
            MfSample best = null;
            while (true)
            {
                if (pending == null)
                {
                    MfSample s;
                    long ts;
                    if (!Next(out s, out ts)) break;
                    pending = s;
                    pendingTs = ts;
                }
                if (pendingTs <= target)
                {
                    Mf.Release(best);
                    best = pending;
                    bestTs = pendingTs;
                    pending = null;
                    continue;
                }
                break;
            }
            if (best == null && !have && pending != null) { best = pending; bestTs = pendingTs; pending = null; }
            if (best != null)
            {
                Copy(best);
                Mf.Release(best);
                Stamp++;
                When = bestTs / 1e7 - shift;
                have = true;
            }
            return have ? frame : null;
        }

        static void Flip(BitmapData bd, int w, int h, bool rows)
        {
            Scaler.Share(rows ? h / 2 : h, delegate(int a, int b)
            {
                int[] one = new int[w], two = new int[w];
                for (int y = a; y < b; y++)
                {
                    IntPtr p = new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), q = new IntPtr(bd.Scan0.ToInt64() + (long)(h - 1 - y) * bd.Stride);
                    Marshal.Copy(p, one, 0, w);
                    if (!rows) { Array.Reverse(one); Marshal.Copy(one, 0, p, w); continue; }
                    Marshal.Copy(q, two, 0, w);
                    Marshal.Copy(two, 0, p, w);
                    Marshal.Copy(one, 0, q, w);
                }
            });
        }

        void Copy(MfSample s)
        {
            MfBuffer b;
            if (s.ConvertToContiguousBuffer(out b) < 0 || b == null) return;
            try
            {
                int k = frame != null && frame == turns[0] ? 1 : 0, w = half ? cropW / 2 : cropW, h = half ? cropH / 2 : cropH;
                if (turns[k] != null && (turns[k].Width != w || turns[k].Height != h)) { turns[k].Dispose(); turns[k] = null; }
                frame = turns[k] = turns[k] ?? new Bitmap(w, h, PixelFormat.Format32bppRgb);
                BitmapData bd = frame.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
                try
                {
                    Mf2DBuffer b2 = b as Mf2DBuffer;
                    IntPtr scan0 = IntPtr.Zero;
                    int pitch = 0;
                    bool two = b2 != null && b2.Lock2D(out scan0, out pitch) >= 0;
                    int max = 0, cur = 0;
                    if (!two)
                    {
                        Mf.Check(b.Lock(out scan0, out max, out cur), "a video frame could not be read");
                        pitch = stride;
                        if (pitch < 0) scan0 = new IntPtr(scan0.ToInt64() + (long)(-pitch) * (height - 1));
                    }
                    try
                    {
                        if (tone != null) tone.Draw(scan0, pitch, height, cropX, cropY, cropW, cropH, half, full, bd);
                        else
                        {
                            IntPtr row = new IntPtr(cropW * 4);
                            for (int y = 0; y < cropH; y++)
                            {
                                IntPtr src = new IntPtr(scan0.ToInt64() + (long)(y + cropY) * pitch + cropX * 4);
                                IntPtr dst = new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride);
                                Mf.Copy(dst, src, row);
                            }
                        }
                        if (mirror) Flip(bd, w, h, Rotation % 180 == 90);
                    }
                    finally { if (two) b2.Unlock2D(); else b.Unlock(); }
                }
                finally { frame.UnlockBits(bd); }
            }
            finally { Mf.Release(b); }
        }

        public void Dispose()
        {
            Mf.Release(pending);
            pending = null;
            Mf.Release(reader);
            reader = null;
            frame = null;
            for (int i = 0; i < 2; i++) if (turns[i] != null) { turns[i].Dispose(); turns[i] = null; }
        }
    }

    sealed class AudioSource : IDisposable
    {
        public const int Rate = 48000;
        MfSourceReader reader;
        int channels, rate, bits;
        bool isFloat, ended;
        float[] native = new float[0];
        int nativeCount;
        double pos;
        public bool Ended { get { return ended && pos >= nativeCount - 1; } }

        public AudioSource(string path, double start)
        {
            MfSourceReader r;
            int hr = Mf.MFCreateSourceReaderFromURL(System.IO.Path.GetFullPath(path), null, out r);
            if (hr < 0 || r == null) throw new MediaException("Windows can't open " + System.IO.Path.GetFileName(path) + " (" + Mf.Hex(hr) + ")");
            reader = r;
            r.SetStreamSelection(Mf.AllStreams, 0);
            if (r.SetStreamSelection(Mf.FirstAudio, 1) < 0) { ended = true; return; }
            isFloat = true;
            if (Want(Mf.Float) < 0) { isFloat = false; if (Want(Mf.Pcm) < 0) { ended = true; return; } }
            Shape();
            if (channels <= 0 || rate <= 0 || (isFloat ? bits != 32 : bits != 16 && bits != 24 && bits != 32)) { ended = true; return; }
            double at = start + MediaShift.Audio(path);
            Mf.Seek(r, at);
            skipTo = (long)(at * 1e7);
            if (at < -0.0005) hush = (int)Math.Min(60 * Rate, -at * Rate);
        }

        long skipTo;
        int hush;

        void Shape()
        {
            MfMediaType t;
            if (reader.GetCurrentMediaType(Mf.FirstAudio, out t) < 0) { ended = true; return; }
            try
            {
                t.GetUINT32(ref Mf.Channels, out channels);
                t.GetUINT32(ref Mf.SampleRate, out rate);
                t.GetUINT32(ref Mf.Bits, out bits);
            }
            finally { Mf.Release(t); }
        }

        int Want(Guid sub)
        {
            MfMediaType t = Mf.Type(Mf.Audio, sub);
            try { return reader.SetCurrentMediaType(Mf.FirstAudio, IntPtr.Zero, t); }
            finally { Mf.Release(t); }
        }

        bool Fill()
        {
            while (!ended)
            {
                int actual, flags;
                long ts;
                MfSample s;
                int hr = reader.ReadSample(Mf.FirstAudio, 0, out actual, out flags, out ts, out s);
                if (hr < 0 || (flags & (Mf.ReadError | Mf.EndOfStream)) != 0 && s == null) { Mf.Release(s); ended = true; return false; }
                if ((flags & Mf.TypeChanged) != 0) Shape();
                if ((flags & Mf.EndOfStream) != 0) ended = true;
                if (s == null) continue;
                try
                {
                    MfBuffer b;
                    if (s.ConvertToContiguousBuffer(out b) < 0 || b == null) continue;
                    try
                    {
                        IntPtr p;
                        int max, cur;
                        if (b.Lock(out p, out max, out cur) < 0) continue;
                        try
                        {
                            int bytes = bits / 8, frames = cur / (bytes * channels);
                            int skip = 0;
                            if (skipTo > 0 && ts < skipTo) { skip = (int)Math.Min(frames, (skipTo - ts) * rate / 10000000L); }
                            Add(p, frames, skip, bytes);
                        }
                        finally { b.Unlock(); }
                    }
                    finally { Mf.Release(b); }
                }
                finally { Mf.Release(s); }
                return true;
            }
            return false;
        }

        void Add(IntPtr p, int frames, int skip, int bytes)
        {
            int n = frames - skip;
            if (n <= 0) return;
            if (native.Length < (nativeCount + n) * 2) Array.Resize(ref native, Math.Max((nativeCount + n) * 2, native.Length * 2 + 1024));
            byte[] raw = new byte[frames * bytes * channels];
            Marshal.Copy(p, raw, 0, raw.Length);
            int stride = bytes * channels;
            for (int f = skip; f < frames; f++)
            {
                int o = f * stride;
                float l = Sample(raw, o, bytes), r = channels > 1 ? Sample(raw, o + bytes, bytes) : l;
                if (channels >= 3) { float c = Sample(raw, o + 2 * bytes, bytes) * 0.707f; l += c; r += c; }
                if (channels >= 6) { l += Sample(raw, o + 4 * bytes, bytes) * 0.707f; r += Sample(raw, o + 5 * bytes, bytes) * 0.707f; }
                native[nativeCount * 2] = l;
                native[nativeCount * 2 + 1] = r;
                nativeCount++;
            }
        }

        float Sample(byte[] raw, int o, int bytes)
        {
            if (isFloat) return BitConverter.ToSingle(raw, o);
            if (bytes == 2) return (short)(raw[o] | raw[o + 1] << 8) / 32768f;
            if (bytes == 3) return ((raw[o] << 8 | raw[o + 1] << 16 | raw[o + 2] << 24) >> 8) / 8388608f;
            return BitConverter.ToInt32(raw, o) / 2147483648f;
        }

        public int Read(float[] dst, int offset, int frames)
        {
            if (reader == null || channels <= 0 || rate <= 0) { Array.Clear(dst, offset * 2, frames * 2); return 0; }
            int made = Math.Min(hush, frames);
            if (made > 0) { Array.Clear(dst, offset * 2, made * 2); hush -= made; }
            for (int i = made; i < frames; i++)
            {
                while ((int)pos + 2 >= nativeCount && !ended) Fill();
                int k = (int)pos;
                if (k >= nativeCount) { Array.Clear(dst, (offset + i) * 2, (frames - i) * 2); break; }
                double fr = pos - k;
                for (int c = 0; c < 2; c++)
                {
                    float y0 = native[Math.Max(0, k - 1) * 2 + c], y1 = native[k * 2 + c];
                    float y2 = k + 1 < nativeCount ? native[(k + 1) * 2 + c] : y1, y3 = k + 2 < nativeCount ? native[(k + 2) * 2 + c] : y2;
                    double a = -0.5 * y0 + 1.5 * y1 - 1.5 * y2 + 0.5 * y3, b = y0 - 2.5 * y1 + 2 * y2 - 0.5 * y3, cc = -0.5 * y0 + 0.5 * y2;
                    dst[(offset + i) * 2 + c] = (float)(((a * fr + b) * fr + cc) * fr + y1);
                }
                made++;
                pos += (double)rate / Rate;
                if (pos > 65536 && (int)pos - 4 > 0)
                {
                    int drop = (int)pos - 4;
                    Array.Copy(native, drop * 2, native, 0, (nativeCount - drop) * 2);
                    nativeCount -= drop;
                    pos -= drop;
                }
            }
            return made;
        }

        public static float[] All(string path, double start, double length, double most)
        {
            using (AudioSource s = new AudioSource(path, start))
            {
                int cap = (int)(Math.Min(length > 0 ? length : most, most) * Rate);
                float[] buf = new float[Math.Max(0, cap) * 2];
                int got = 0, block = 4800;
                while (got < cap && !s.Ended)
                {
                    int n = Math.Min(block, cap - got);
                    int m = s.Read(buf, got, n);
                    got += m;
                    if (m < n) break;
                }
                if (got * 2 < buf.Length) Array.Resize(ref buf, got * 2);
                return buf;
            }
        }

        public void Dispose()
        {
            Mf.Release(reader);
            reader = null;
        }
    }
}
