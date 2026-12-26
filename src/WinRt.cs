using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace MinGent.Workspace
{
#if WINRT
    using Windows.Data.Pdf;
    using Windows.Foundation;
    using Windows.Graphics.Imaging;
    using Windows.Media.Ocr;
    using Windows.Storage;
    using Windows.Storage.Streams;
#endif

    public sealed class OcrLine
    {
        public string Text = "";
        public double X, Y, Width, Height;
        public List<OcrLine> Words = new List<OcrLine>();
    }

    static class WinRt
    {
#if WINML
        public static readonly bool Learned = Environment.OSVersion.Version.Build >= 19041 || Environment.OSVersion.Version.Major > 10;

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        interface IBytes { void GetBuffer(out IntPtr at, out uint size); }

        static readonly object net = new object();
        static readonly Dictionary<string, Windows.AI.MachineLearning.LearningModelSession> open = new Dictionary<string, Windows.AI.MachineLearning.LearningModelSession>();
        static Timer shut;

        public static float[] Infer(string file, float[] x, long[] shape)
        {
            lock (net)
            {
                if (shut != null) shut.Dispose();
                shut = null;
                Windows.AI.MachineLearning.LearningModelSession s;
                if (!open.TryGetValue(file, out s))
                {
                    Windows.AI.MachineLearning.LearningModel m = Windows.AI.MachineLearning.LearningModel.LoadFromFilePath(file);
                    open[file] = s = new Windows.AI.MachineLearning.LearningModelSession(m, new Windows.AI.MachineLearning.LearningModelDevice(Windows.AI.MachineLearning.LearningModelDeviceKind.Cpu));
                }
                try
                {
                    Windows.AI.MachineLearning.LearningModelBinding b = new Windows.AI.MachineLearning.LearningModelBinding(s);
                    string input = null, output = null;
                    foreach (Windows.AI.MachineLearning.ILearningModelFeatureDescriptor d in s.Model.InputFeatures) { input = d.Name; break; }
                    foreach (Windows.AI.MachineLearning.ILearningModelFeatureDescriptor d in s.Model.OutputFeatures) { output = d.Name; break; }
                    using (Windows.AI.MachineLearning.TensorFloat t = Windows.AI.MachineLearning.TensorFloat.CreateFromArray(shape, x))
                    {
                        b.Bind(input, t);
                        Windows.AI.MachineLearning.LearningModelEvaluationResult e = s.Evaluate(b, "x");
                        using (Windows.AI.MachineLearning.TensorFloat o = (Windows.AI.MachineLearning.TensorFloat)e.Outputs[output])
                        using (Windows.Foundation.IMemoryBufferReference r = o.CreateReference())
                        {
                            IntPtr at;
                            uint size;
                            ((IBytes)r).GetBuffer(out at, out size);
                            float[] v = new float[size / 4];
                            System.Runtime.InteropServices.Marshal.Copy(at, v, 0, v.Length);
                            return v;
                        }
                    }
                }
                finally { shut = new Timer(delegate { lock (net) { foreach (Windows.AI.MachineLearning.LearningModelSession q in open.Values) q.Dispose(); open.Clear(); } GC.Collect(); }, null, 60000, Timeout.Infinite); }
            }
        }
#else
        public static readonly bool Learned = false;
        public static float[] Infer(string file, float[] x, long[] shape) { throw new NotSupportedException(); }
#endif

#if WINRT
        public static readonly bool Available = true;

        static T Wait<T>(IAsyncOperation<T> op)
        {
            while (op.Status == AsyncStatus.Started) Thread.Sleep(2);
            if (op.Status != AsyncStatus.Completed) throw Failure(op.Status, op.ErrorCode);
            return op.GetResults();
        }

        static void Wait(IAsyncAction op)
        {
            while (op.Status == AsyncStatus.Started) Thread.Sleep(2);
            if (op.Status != AsyncStatus.Completed) throw Failure(op.Status, op.ErrorCode);
            op.GetResults();
        }

        static Exception Failure(AsyncStatus status, Exception e)
        {
            if (e != null) return new IOException(e.Message.Trim(), e);
            return new IOException("Windows reported " + status + ".");
        }

        static byte[] Bytes(IRandomAccessStream st)
        {
            uint n = (uint)st.Size;
            byte[] b = new byte[n];
            if (n == 0) return b;
            using (DataReader r = new DataReader(st.GetInputStreamAt(0)))
            {
                Wait(r.LoadAsync(n));
                r.ReadBytes(b);
            }
            return b;
        }

        static InMemoryRandomAccessStream Stream(byte[] b)
        {
            InMemoryRandomAccessStream ms = new InMemoryRandomAccessStream();
            using (DataWriter w = new DataWriter(ms.GetOutputStreamAt(0)))
            {
                w.WriteBytes(b);
                Wait(w.StoreAsync());
                Wait(w.FlushAsync());
                w.DetachStream();
            }
            ms.Seek(0);
            return ms;
        }

        static PdfDocument Open(string path, string password)
        {
            StorageFile f = Wait(StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)));
            try { return string.IsNullOrEmpty(password) ? Wait(PdfDocument.LoadFromFileAsync(f)) : Wait(PdfDocument.LoadFromFileAsync(f, password)); }
            catch (IOException e)
            {
                if (e.Message.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0) throw new UnauthorizedAccessException("The PDF is password protected.", e);
                throw;
            }
        }

        public static int PdfPageCount(string path, string password)
        {
            return (int)Open(path, password).PageCount;
        }

        public static List<byte[]> PdfPages(string path, string password, List<int> pages, int widthPx, out List<double[]> sizes)
        {
            PdfDocument doc = Open(path, password);
            List<byte[]> l = new List<byte[]>();
            sizes = new List<double[]>();
            foreach (int i in pages)
            {
                if (i < 0 || i >= doc.PageCount) throw new ArgumentOutOfRangeException("page", "The PDF has " + doc.PageCount + " pages.");
                using (PdfPage page = doc.GetPage((uint)i))
                using (InMemoryRandomAccessStream ms = new InMemoryRandomAccessStream())
                {
                    PdfPageRenderOptions o = new PdfPageRenderOptions();
                    double w = page.Size.Width, h = page.Size.Height;
                    int target = widthPx > 0 ? widthPx : (int)Math.Round(w * 2);
                    if ((double)target / w * h > 12000) target = (int)(12000 * w / h);
                    o.DestinationWidth = (uint)Math.Max(16, target);
                    Wait(page.RenderToStreamAsync(ms, o));
                    l.Add(Bytes(ms));
                    sizes.Add(new[] { w * 72 / 96, h * 72 / 96, page.Rotation == PdfPageRotation.Normal ? 0 : page.Rotation == PdfPageRotation.Rotate90 ? 90 : page.Rotation == PdfPageRotation.Rotate180 ? 180 : 270 });
                }
            }
            return l;
        }

        public static string[] OcrLanguages()
        {
            List<string> l = new List<string>();
            foreach (Windows.Globalization.Language lang in OcrEngine.AvailableRecognizerLanguages) l.Add(lang.LanguageTag);
            return l.ToArray();
        }

        public static List<OcrLine> Ocr(byte[] image, string language, out string usedLanguage)
        {
            OcrEngine engine = null;
            if (!string.IsNullOrEmpty(language))
            {
                foreach (Windows.Globalization.Language l in OcrEngine.AvailableRecognizerLanguages)
                    if (l.LanguageTag.StartsWith(language, StringComparison.OrdinalIgnoreCase)) { engine = OcrEngine.TryCreateFromLanguage(l); break; }
                if (engine == null) throw new NotSupportedException("Windows has no text recognition for \"" + language + "\" on this PC. Installed: " + string.Join(", ", OcrLanguages()) + ". More can be added in Windows Settings > Time & language > Language & region.");
            }
            if (engine == null) engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
                foreach (Windows.Globalization.Language l in OcrEngine.AvailableRecognizerLanguages) { engine = OcrEngine.TryCreateFromLanguage(l); if (engine != null) break; }
            if (engine == null) throw new NotSupportedException("Windows has no text recognition language installed. Add one in Windows Settings > Time & language > Language & region.");
            usedLanguage = engine.RecognizerLanguage.LanguageTag;
            using (InMemoryRandomAccessStream ms = Stream(image))
            {
                BitmapDecoder dec = Wait(BitmapDecoder.CreateAsync(ms));
                uint max = OcrEngine.MaxImageDimension;
                SoftwareBitmap bmp;
                if (dec.PixelWidth > max || dec.PixelHeight > max)
                {
                    double k = Math.Min((double)max / dec.PixelWidth, (double)max / dec.PixelHeight);
                    BitmapTransform t = new BitmapTransform();
                    t.ScaledWidth = (uint)(dec.PixelWidth * k);
                    t.ScaledHeight = (uint)(dec.PixelHeight * k);
                    t.InterpolationMode = BitmapInterpolationMode.Fant;
                    bmp = Wait(dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, t, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage));
                }
                else bmp = Wait(dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied));
                OcrResult r;
                lock (reading) r = Wait(engine.RecognizeAsync(bmp));
                List<OcrLine> lines = new List<OcrLine>();
                foreach (Windows.Media.Ocr.OcrLine line in r.Lines)
                {
                    OcrLine o = new OcrLine();
                    o.Text = line.Text;
                    double x0 = double.MaxValue, y0 = double.MaxValue, x1 = 0, y1 = 0;
                    foreach (OcrWord w in line.Words)
                    {
                        o.Words.Add(new OcrLine { Text = w.Text, X = w.BoundingRect.X, Y = w.BoundingRect.Y, Width = w.BoundingRect.Width, Height = w.BoundingRect.Height });
                        x0 = Math.Min(x0, w.BoundingRect.X); y0 = Math.Min(y0, w.BoundingRect.Y);
                        x1 = Math.Max(x1, w.BoundingRect.X + w.BoundingRect.Width); y1 = Math.Max(y1, w.BoundingRect.Y + w.BoundingRect.Height);
                    }
                    if (x0 != double.MaxValue) { o.X = x0; o.Y = y0; o.Width = x1 - x0; o.Height = y1 - y0; }
                    lines.Add(o);
                }
                bmp.Dispose();
                return lines;
            }
        }

        static readonly object reading = new object();
        [ThreadStatic] static Windows.Media.FaceAnalysis.FaceDetector detector;

        public static List<double[]> Faces(byte[] picture)
        {
            List<double[]> l = new List<double[]>();
            if (!Windows.Media.FaceAnalysis.FaceDetector.IsSupported) return l;
            using (InMemoryRandomAccessStream ms = Stream(picture))
            {
                BitmapDecoder dec = Wait(BitmapDecoder.CreateAsync(ms));
                using (SoftwareBitmap bmp = Wait(dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)))
                using (SoftwareBitmap grey = SoftwareBitmap.Convert(bmp, BitmapPixelFormat.Gray8))
                {
                    if (detector == null) detector = Wait(Windows.Media.FaceAnalysis.FaceDetector.CreateAsync());
                    foreach (Windows.Media.FaceAnalysis.DetectedFace f in Wait(detector.DetectFacesAsync(grey)))
                        l.Add(new[] { f.FaceBox.X / (double)grey.PixelWidth, f.FaceBox.Y / (double)grey.PixelHeight, f.FaceBox.Width / (double)grey.PixelWidth, f.FaceBox.Height / (double)grey.PixelHeight });
                }
            }
            return l;
        }

        public static byte[] DecodeToPng(byte[] data)
        {
            using (InMemoryRandomAccessStream ms = Stream(data))
            using (InMemoryRandomAccessStream outMs = new InMemoryRandomAccessStream())
            {
                BitmapDecoder dec = Wait(BitmapDecoder.CreateAsync(ms));
                SoftwareBitmap bmp = Wait(dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform(), ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb));
                BitmapEncoder enc = Wait(BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, outMs));
                enc.SetSoftwareBitmap(bmp);
                Wait(enc.FlushAsync());
                bmp.Dispose();
                return Bytes(outMs);
            }
        }

        static readonly HashSet<string> broken = new HashSet<string>();

        public static byte[] EncodeFromPng(byte[] png, string extension, int quality)
        {
            Guid codec = Guid.Empty;
            string ext = extension.ToLowerInvariant();
            foreach (BitmapCodecInformation c in BitmapEncoder.GetEncoderInformationEnumerator())
                foreach (string e in c.FileExtensions)
                    if (string.Equals(e, ext, StringComparison.OrdinalIgnoreCase)) { codec = c.CodecId; break; }
            if (codec == Guid.Empty) throw new NotSupportedException("Windows can't write " + extension + " files on this PC. It can write: " + string.Join(", ", Encoders()) + ".");
            Exception first = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try { return Encode(png, codec, attempt == 0 ? quality : -1, attempt == 2 ? BitmapAlphaMode.Straight : BitmapAlphaMode.Premultiplied); }
                catch (Exception e) { if (first == null) first = e; }
            }
            lock (broken) broken.Add(ext);
            throw new NotSupportedException("Windows' " + extension + " writer failed to start on this PC (" + first.Message.TrimEnd('.') + "). It can write: " + string.Join(", ", Encoders()) + ".");
        }

        static byte[] Encode(byte[] png, Guid codec, int quality, BitmapAlphaMode alpha)
        {
            using (InMemoryRandomAccessStream ms = Stream(png))
            using (InMemoryRandomAccessStream outMs = new InMemoryRandomAccessStream())
            {
                BitmapDecoder dec = Wait(BitmapDecoder.CreateAsync(ms));
                using (SoftwareBitmap bmp = Wait(dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, alpha)))
                {
                    BitmapEncoder enc;
                    if (quality >= 1 && quality <= 100)
                    {
                        BitmapPropertySet options = new BitmapPropertySet();
                        options.Add("ImageQuality", new BitmapTypedValue((float)(quality / 100.0), PropertyType.Single));
                        enc = Wait(BitmapEncoder.CreateAsync(codec, outMs, options));
                    }
                    else enc = Wait(BitmapEncoder.CreateAsync(codec, outMs));
                    enc.SetSoftwareBitmap(bmp);
                    Wait(enc.FlushAsync());
                }
                return Bytes(outMs);
            }
        }

        public static List<string> Decoders()
        {
            List<string> l = new List<string>();
            foreach (BitmapCodecInformation c in BitmapDecoder.GetDecoderInformationEnumerator()) foreach (string e in c.FileExtensions) l.Add(e.ToLowerInvariant());
            return l;
        }

        public static List<string> Encoders()
        {
            List<string> l = new List<string>();
            foreach (BitmapCodecInformation c in BitmapEncoder.GetEncoderInformationEnumerator())
            {
                bool off = false;
                lock (broken) foreach (string e in c.FileExtensions) if (broken.Contains(e.ToLowerInvariant())) off = true;
                if (!off) foreach (string e in c.FileExtensions) l.Add(e.ToLowerInvariant());
            }
            return l;
        }
#else
        public static readonly bool Available = false;
        const string Missing = "This needs Windows 10 or newer (Mingent was built without the Windows parts it uses).";

        public static int PdfPageCount(string path, string password) { throw new NotSupportedException(Missing); }
        public static List<byte[]> PdfPages(string path, string password, List<int> pages, int widthPx, out List<double[]> sizes) { throw new NotSupportedException(Missing); }
        public static string[] OcrLanguages() { return new string[0]; }
        public static List<OcrLine> Ocr(byte[] image, string language, out string usedLanguage) { throw new NotSupportedException(Missing); }
        public static List<double[]> Faces(byte[] picture) { return new List<double[]>(); }
        public static byte[] DecodeToPng(byte[] data) { throw new NotSupportedException(Missing); }
        public static byte[] EncodeFromPng(byte[] png, string extension, int quality) { throw new NotSupportedException(Missing); }
        public static List<string> Decoders() { return new List<string>(); }
        public static List<string> Encoders() { return new List<string>(); }
#endif
    }
}
