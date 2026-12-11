using System;
using System.Collections.Generic;
using System.IO;

namespace MinGent.Workspace
{
    public static class Files
    {
        public static string Full(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("A file path is needed.");
            path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(Environment.CurrentDirectory, path));
        }

        public static void Show(string path)
        {
            Console.Out.Flush();
            Console.WriteLine("\u0001show:" + Full(path));
        }
    }
}
