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
        private static string _directory;
        private static string _prefix = "ridgekey";

        /// <summary>
        /// Redirects the log to another folder and file prefix. The Phase 2 service runs as SYSTEM and
        /// logs to %PROGRAMDATA%\RidgeKey\logs\service-*.log instead of the per-user folder.
        /// </summary>
        public static void Configure(string directory, string filePrefix)
        {
            lock (Sync)
            {
                _directory = directory;
                _prefix = string.IsNullOrEmpty(filePrefix) ? "ridgekey" : filePrefix;
                _lastCleanupDate = DateTime.MinValue;
            }
        }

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
                // Exception text and stack frames only; callers must never put secrets in messages.
                var sb = new System.Text.StringBuilder(message);
                for (Exception e = ex; e != null; e = e.InnerException)
                {
                    sb.Append(" :: ").Append(e.GetType().Name).Append(": ").Append(e.Message);
                }

                Exception root = ex.GetBaseException();
                if (!string.IsNullOrEmpty(root.StackTrace))
                {
                    sb.Append(Environment.NewLine).Append(root.StackTrace);
                }

                Write("ERROR", sb.ToString());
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
                DateTime now = DateTime.Now;
                lock (Sync)
                {
                    if (_directory == null)
                    {
                        AppPaths.EnsureCreated();
                    }
                    else
                    {
                        Directory.CreateDirectory(_directory);
                    }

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
                    File.AppendAllText(CurrentFile(now), line);
                }
            }
            catch
            {
                // Logging must never crash the app.
            }
        }

        private static string CurrentFile(DateTime now)
        {
            if (_directory == null)
            {
                return AppPaths.LogFileFor(now);
            }

            return Path.Combine(_directory, string.Format(CultureInfo.InvariantCulture, "{0}-{1:yyyyMMdd}.log", _prefix, now));
        }

        private static void CleanupOldLogs(DateTime now)
        {
            try
            {
                DateTime cutoff = now.AddDays(-7);
                string dir = _directory ?? AppPaths.LogDir;
                foreach (string file in Directory.GetFiles(dir, _prefix + "-*.log"))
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
