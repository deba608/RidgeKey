using System;
using System.IO;

namespace RidgeKey
{
    internal static class AppPaths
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
            get { return Path.Combine(DataDir, "templates.dat"); }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(DataDir, "settings.ini"); }
        }

        public static string LogDir
        {
            get { return Path.Combine(DataDir, "logs"); }
        }

        public static string LogFile
        {
            get { return Path.Combine(LogDir, "ridgekey.log"); }
        }

        public static void EnsureCreated()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(LogDir);
        }
    }
}
