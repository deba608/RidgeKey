using System;
using System.IO;

namespace RidgeKey
{
    internal static class Log
    {
        private static readonly object Sync = new object();

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Warn(string message)
        {
            Write("WARN", message);
        }

        public static void Error(string message, Exception ex = null)
        {
            if (ex != null)
            {
                Write("ERROR", message + " :: " + ex.GetType().Name + ": " + ex.Message);
            }
            else
            {
                Write("ERROR", message);
            }
        }

        private static void Write(string level, string message)
        {
            try
            {
                AppPaths.EnsureCreated();
                lock (Sync)
                {
                    var fi = new FileInfo(AppPaths.LogFile);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                    {
                        string old = AppPaths.LogFile + ".old";
                        if (File.Exists(old))
                        {
                            File.Delete(old);
                        }

                        File.Move(AppPaths.LogFile, old);
                    }

                    File.AppendAllText(AppPaths.LogFile,
                        string.Format("{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}{3}", DateTime.Now, level, message, Environment.NewLine));
                }
            }
            catch
            {
                // Logging must never crash the app.
            }
        }
    }
}
