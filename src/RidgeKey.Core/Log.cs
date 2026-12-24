using System;
using System.Globalization;
using System.IO;

namespace RidgeKey.Core
{
    /// <summary>
    /// Append-only local log. One file per day, seven days of history.
    /// Never pass templates, images, raw sensor data, or passwords to this class.
    /// </summary>
    public static class Log
    {
        private static readonly object Sync = new object();
        private static DateTime _lastCleanupDate = DateTime.MinValue;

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
                DateTime now = DateTime.Now;
                lock (Sync)
                {
                    if (_lastCleanupDate != now.Date)
                    {
                        _lastCleanupDate = now.Date;
                        CleanupOldLogs(now);
                    }

                    string line = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}{3}",
                        now,
                        level,
                        message,
                        Environment.NewLine);
                    File.AppendAllText(AppPaths.LogFileFor(now), line);
                }
            }
            catch
            {
                // Logging must never crash the app.
            }
        }

        private static void CleanupOldLogs(DateTime now)
        {
            try
            {
                DateTime cutoff = now.AddDays(-7);
                foreach (string file in Directory.GetFiles(AppPaths.LogDir, "ridgekey-*.log"))
                {
                    try
                    {
                        if (File.GetLastWriteTime(file) < cutoff)
                        {
                            File.Delete(file);
                        }
                    }
                    catch
                    {
                        // Best effort cleanup only.
                    }
                }
            }
            catch
            {
                // Best effort cleanup only.
            }
        }
    }
}
