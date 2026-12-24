using System;
using System.IO;

namespace RidgeKey
{
    internal sealed class AppSettings
    {
        /// <summary>MatchISO score (0-10000 scale) required to unlock.</summary>
        public int MatchThreshold = 1400;

        public bool AutoStart = true;

        public bool HotKeyEnabled = true;

        public static AppSettings Load()
        {
            var settings = new AppSettings();
            try
            {
                if (!File.Exists(AppPaths.SettingsFile))
                {
                    return settings;
                }

                foreach (string raw in File.ReadAllLines(AppPaths.SettingsFile))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#"))
                    {
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = line.Substring(eq + 1).Trim();
                    int intValue;
                    bool boolValue = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);

                    switch (key)
                    {
                        case "match_threshold":
                            if (int.TryParse(value, out intValue) && intValue > 0 && intValue <= 10000)
                            {
                                settings.MatchThreshold = intValue;
                            }

                            break;
                        case "autostart":
                            settings.AutoStart = boolValue;
                            break;
                        case "hotkey_enabled":
                            settings.HotKeyEnabled = boolValue;
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Settings load failed: " + ex.Message);
            }

            return settings;
        }

        public void Save()
        {
            try
            {
                AppPaths.EnsureCreated();
                File.WriteAllLines(AppPaths.SettingsFile, new[]
                {
                    "# RidgeKey settings",
                    "# match_threshold: MatchISO score (0-10000) needed to unlock. Vendor sample uses 1400.",
                    "match_threshold=" + MatchThreshold,
                    "autostart=" + (AutoStart ? "1" : "0"),
                    "hotkey_enabled=" + (HotKeyEnabled ? "1" : "0")
                });
            }
            catch (Exception ex)
            {
                Log.Warn("Settings save failed: " + ex.Message);
            }
        }
    }
}
