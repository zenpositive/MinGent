using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace MinGent.Workspace
{
    sealed class NetFile
    {
        public readonly string Name, Sha256, Title;
        public readonly long Bytes;
        public NetFile(string name, long bytes, string sha, string title) { Name = name; Bytes = bytes; Sha256 = sha; Title = title; }
        public string Path { get { return System.IO.Path.Combine(Nets.Folder, Name); } }
    }

    static class Nets
    {
        const string From = "https://github.com/zenpositive/MinGent/releases/download/networks/";
        const long Piece = 3600000;

        public static readonly NetFile Subject = new NetFile("subject.onnx", 45601730, "99eb7a7d8361f88c9e2d0e959dd0be03f5a2c0aa469c3f49dd5e57cc4132667a", "the network that finds people and things");
        public static readonly NetFile Fill = new NetFile("fill.onnx", 53033661, "384d3efb2954a65d449a85f5c4ae3e893d84f1ab330cc41e60e4cf0d67c9c880", "the network that fills holes");
        public static readonly NetFile Enlarge = new NetFile("enlarge.onnx", 2435090, "f774b98d293f49cf35757d84085775c6e5e0a726daae152f006840c3449e09e1", "the network that enlarges pictures");

        public static Func<NetFile, float[], long[], float[]> Engine;
        static readonly object one = new object();
        static readonly HashSet<string> sure = new HashSet<string>();

        public static string Folder { get { return Path.Combine(Program.DataDir ?? AppDomain.CurrentDomain.BaseDirectory, "nets"); } }
        public static bool Possible { get { return Engine != null || WinRt.Learned; } }

        static bool Right(NetFile f)
        {
            lock (sure) if (sure.Contains(f.Name)) return File.Exists(f.Path);
            FileInfo i = new FileInfo(f.Path);
            if (!i.Exists || i.Length != f.Bytes || ReleaseKey.FileHash(f.Path) != f.Sha256) return false;
            lock (sure) sure.Add(f.Name);
            return true;
        }

        public static string Need(NetFile f, Action<string> say, CancelToken ct)
        {
            if (Engine != null) return null;
            if (!Possible) return "this Windows is too old to run networks";
            lock (one)
            {
                try
                {
                    if (Right(f)) return null;
                    if (Net.Offline) return f.Title + " has to be downloaded once, and offline mode is on (Settings > Privacy)";
                    Directory.CreateDirectory(Folder);
                    string part = f.Path + ".part", size = Math.Round(f.Bytes / 1e6).ToString(System.Globalization.CultureInfo.InvariantCulture) + " MB";
                    if (say != null) say("Downloading " + f.Title + ", " + size + ", only this once");
                    int pieces = (int)((f.Bytes + Piece - 1) / Piece);
                    long have = File.Exists(part) ? new FileInfo(part).Length : 0;
                    if (have % Piece != 0 && have != f.Bytes || have > f.Bytes) { File.Delete(part); have = 0; }
                    for (int k = (int)((have + Piece - 1) / Piece); k < pieces; k++)
                    {
                        long start = k * Piece, size1 = Math.Min(Piece, f.Bytes - start);
                        string err = null, piece1 = part + "." + (k + 1);
                        for (int i = 0; i < 4; i++)
                        {
                            err = Updater.DownloadOnce(From + f.Name + (pieces > 1 ? "." + (k + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture) : ""), piece1, size1, delegate(long got, long all) { if (say != null) say("Downloading " + f.Title + ", " + ((start + got) * 100 / f.Bytes) + "% of " + size); }, ct);
                            if (err == null && new FileInfo(piece1).Length != size1) err = "a part of it is missing";
                            if (err == null || ct != null && ct.IsCancelled) break;
                            Thread.Sleep(1200 * (i + 1));
                        }
                        if (err != null) { try { File.Delete(piece1); } catch (IOException) { } return f.Title + " could not be downloaded: " + err; }
                        using (FileStream into = new FileStream(part, FileMode.Append, FileAccess.Write))
                        using (FileStream piece = File.OpenRead(piece1)) piece.CopyTo(into);
                        File.Delete(piece1);
                    }
                    if (new FileInfo(part).Length != f.Bytes || ReleaseKey.FileHash(part) != f.Sha256) { File.Delete(part); return f.Title + " did not arrive in one piece; try again"; }
                    if (File.Exists(f.Path)) File.Delete(f.Path);
                    File.Move(part, f.Path);
                    lock (sure) sure.Add(f.Name);
                    return null;
                }
                catch (IOException e) { return e.Message; }
                catch (UnauthorizedAccessException e) { return e.Message; }
            }
        }

        public static float[] Run(NetFile f, float[] x, params long[] shape)
        {
            if (f == Enlarge) return Work(f, x, shape);
            ulong k = 14695981039346656037;
            for (int i = 0; i < x.Length; i++) k = (k ^ (ulong)(uint)(int)(x[i] * 1e5f)) * 1099511628211;
            foreach (long v in shape) k = (k ^ (ulong)v) * 1099511628211;
            string key = f.Name + k.ToString("x16");
            lock (lately) foreach (KeyValuePair<string, float[]> e in lately) if (e.Key == key) return (float[])e.Value.Clone();
            float[] r = Work(f, x, shape);
            if (r != null)
                lock (lately)
                {
                    lately.Insert(0, new KeyValuePair<string, float[]>(key, (float[])r.Clone()));
                    long all = 0;
                    for (int i = 0; i < lately.Count; i++) { all += lately[i].Value.Length; if (all > 12000000 || i >= 12) { lately.RemoveRange(i, lately.Count - i); break; } }
                    if (forget == null) forget = new Timer(delegate { lock (lately) lately.Clear(); }, null, -1, -1);
                    forget.Change(900000, -1);
                }
            return r;
        }

        static readonly List<KeyValuePair<string, float[]>> lately = new List<KeyValuePair<string, float[]>>();
        static Timer forget;

        static float[] Work(NetFile f, float[] x, long[] shape) { return Engine != null ? Engine(f, x, shape) : WinRt.Infer(f.Path, x, shape); }
    }
}
