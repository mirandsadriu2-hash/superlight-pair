using System;
using System.IO;
using System.Text;

namespace SuperlightPair
{
    /// <summary>A small text log on this computer. It never throws: logging must not break pairing.</summary>
    static class Log
    {
        const long MaxBytes = 512 * 1024;
        static readonly object gate = new object();
        static string file;

        /// <summary>Uses the first folder that can be written to. Until this is called, nothing is logged.</summary>
        public static void Start(params string[] folders)
        {
            foreach (string folder in folders)
            {
                try
                {
                    string path = Path.Combine(folder, "superlight-pair.log");
                    using (new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { }
                    file = path; return;
                }
                catch (Exception) { }
            }
        }

        public static void Write(string text)
        {
            lock (gate)
            {
                if (file == null) return;
                try
                {
                    var info = new FileInfo(file);
                    if (info.Exists && info.Length > MaxBytes)
                    {
                        File.Delete(file + ".old"); File.Move(file, file + ".old"); // keep one older file
                    }
                    File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + text.Replace("\r", "").Replace("\n", " ") + Environment.NewLine, Encoding.UTF8);
                }
                catch (Exception) { }
            }
        }
    }
}
