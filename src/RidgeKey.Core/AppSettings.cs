using System;
using System.Globalization;
using System.IO;

namespace RidgeKey.Core
{
    public sealed class AppSettings
    {
        public const int DefaultMatchThreshold = 1400;
        public const int DefaultMinQuality = 60;
        public const int DefaultCaptureTimeoutSeconds = 8;
        public const int DefaultMaxFailedAttempts = 5;
        public const string DefaultHotKey = "Ctrl+Alt+Shift+L";

        /// <summary>MatchISO score (0-10000 scale) required to unlock. Higher is stricter.</summary>
        public int MatchThreshold { get; set; }

        /// <summary>Minimum vendor quality value (0-100) accepted from a capture.</summary>
        public int MinQuality { get; set; }

        public int CaptureTimeoutSeconds { get; set; }

        public int MaxFailedAttempts { get; set; }

        public bool AutoStart { get; set; }

        public bool HotKeyEnabled { get; set; }

        public bool LockOnResume { get; set; }

        /// <summary>
        /// Preferred global hotkey. Defaults to Ctrl+Alt+Shift+L because AMD Radeon software
        /// claims Ctrl+Alt+L for performance logging on the target laptop.
        /// </summary>
        public string HotKey { get; set; }

        public AppSettings()
        {
            ResetDefaults();
        }

        public void ResetDefaults()
        {
            MatchThreshold = DefaultMatchThreshold;
            MinQuality = DefaultMinQuality;
            CaptureTimeoutSeconds = DefaultCaptureTimeoutSeconds;
            MaxFailedAttempts = DefaultMaxFailedAttempts;
            AutoStart = false;
            HotKeyEnabled = true;
            LockOnResume = false;
            HotKey = DefaultHotKey;
        }

        public static AppSettings Load(string path = null)
        {
            var settings = new AppSettings();
            string file = path ?? AppPaths.SettingsFile;
            try
            {
                if (!File.Exists(file))
                {
                    return settings;
                }

                foreach (string raw in File.ReadAllLines(file))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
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
                            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
                            {
                                settings.MatchThreshold = Math.Max(1, Math.Min(10000, intValue));
                            }

                            break;
                        case "min_quality":
                            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
                            {
                                settings.MinQuality = Math.Max(0, Math.Min(100, intValue));
                            }

                            break;
                        case "capture_timeout_seconds":
                            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
                            {
                                settings.CaptureTimeoutSeconds = Math.Max(2, Math.Min(30, intValue));
                            }

                            break;
                        case "max_failed_attempts":
                            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
                            {
                                settings.MaxFailedAttempts = Math.Max(1, Math.Min(20, intValue));
                            }

                            break;
                        case "autostart":
                            settings.AutoStart = boolValue;
                            break;
                        case "hotkey_enabled":
                            settings.HotKeyEnabled = boolValue;
                            break;
                        case "lock_on_resume":
                            settings.LockOnResume = boolValue;
                            break;
                        case "hotkey":
                            string hotkey = NormalizeHotKey(value);
                            if (hotkey != null)
                            {
                                settings.HotKey = hotkey;
                            }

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

        public void Save(string path = null)
        {
            string file = path ?? AppPaths.SettingsFile;
            try
            {
                string dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllLines(file, new[]
                {
                    "# RidgeKey settings",
                    "# match_threshold: MatchISO score (1-10000) needed to unlock; vendor sample uses 1400.",
                    "match_threshold=" + MatchThreshold.ToString(CultureInfo.InvariantCulture),
                    "min_quality=" + MinQuality.ToString(CultureInfo.InvariantCulture),
                    "capture_timeout_seconds=" + CaptureTimeoutSeconds.ToString(CultureInfo.InvariantCulture),
                    "max_failed_attempts=" + MaxFailedAttempts.ToString(CultureInfo.InvariantCulture),
                    "autostart=" + (AutoStart ? "1" : "0"),
                    "hotkey_enabled=" + (HotKeyEnabled ? "1" : "0"),
                    "lock_on_resume=" + (LockOnResume ? "1" : "0"),
                    "hotkey=" + (NormalizeHotKey(HotKey) ?? DefaultHotKey)
                });
            }
            catch (Exception ex)
            {
                Log.Warn("Settings save failed: " + ex.Message);
                throw;
            }
        }

        private static string NormalizeHotKey(string value)
        {
            if (string.Equals(value, "Ctrl+Alt+L", StringComparison.OrdinalIgnoreCase))
            {
                return "Ctrl+Alt+L";
            }

            if (string.Equals(value, "Ctrl+Alt+Shift+L", StringComparison.OrdinalIgnoreCase))
            {
                return "Ctrl+Alt+Shift+L";
            }

            if (string.Equals(value, "Ctrl+Alt+K", StringComparison.OrdinalIgnoreCase))
            {
                return "Ctrl+Alt+K";
            }

            if (string.Equals(value, "Ctrl+Alt+Shift+K", StringComparison.OrdinalIgnoreCase))
            {
                return "Ctrl+Alt+Shift+K";
            }

            return null;
        }
    }
}
