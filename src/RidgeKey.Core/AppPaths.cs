using System;
using System.Globalization;
using System.IO;

namespace RidgeKey.Core
{
    public static class AppPaths
    {
        public static string DataDir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RidgeKey");
            }
        }

        public static string TemplateFile
        {
            get { return Path.Combine(DataDir, "templates.bin"); }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(DataDir, "settings.ini"); }
        }

        public static string LogDir
        {
            get { return Path.Combine(DataDir, "logs"); }
        }

        public static string LogFileFor(DateTime localTime)
        {
            return Path.Combine(LogDir, string.Format(CultureInfo.InvariantCulture, "ridgekey-{0:yyyyMMdd}.log", localTime));
        }

        public static void EnsureCreated()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(LogDir);
        }
    }
}
