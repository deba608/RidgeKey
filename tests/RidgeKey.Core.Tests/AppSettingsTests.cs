using System;
using System.IO;
using RidgeKey.Core;
using Xunit;

namespace RidgeKey.Core.Tests
{
    public sealed class AppSettingsTests : IDisposable
    {
        private readonly string _dir;

        public AppSettingsTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "RidgeKeySettingsTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_dir))
                {
                    Directory.Delete(_dir, true);
                }
            }
            catch
            {
                // Best effort.
            }
        }

        private string SettingsPath
        {
            get { return Path.Combine(_dir, "settings.ini"); }
        }

        [Fact]
        public void NewSettings_UsesDocumentedDefaults()
        {
            var settings = new AppSettings();

            Assert.Equal(1400, settings.MatchThreshold);
            Assert.Equal(60, settings.MinQuality);
            Assert.Equal(8, settings.CaptureTimeoutSeconds);
            Assert.Equal(5, settings.MaxFailedAttempts);
            Assert.False(settings.AutoStart);
            Assert.True(settings.HotKeyEnabled);
            Assert.False(settings.LockOnResume);
            Assert.Equal("Ctrl+Alt+Shift+L", settings.HotKey);
        }

        [Fact]
        public void Load_MissingFile_ReturnsDefaults()
        {
            AppSettings settings = AppSettings.Load(SettingsPath);

            Assert.Equal(1400, settings.MatchThreshold);
            Assert.Equal(60, settings.MinQuality);
            Assert.Equal("Ctrl+Alt+Shift+L", settings.HotKey);
        }

        [Fact]
        public void SaveThenLoad_RoundTripsValues()
        {
            var original = new AppSettings
            {
                MatchThreshold = 1800,
                MinQuality = 70,
                CaptureTimeoutSeconds = 12,
                MaxFailedAttempts = 3,
                AutoStart = true,
                HotKeyEnabled = false,
                HotKey = "Ctrl+Alt+K",
                LockOnResume = true
            };

            original.Save(SettingsPath);
            AppSettings loaded = AppSettings.Load(SettingsPath);

            Assert.Equal(1800, loaded.MatchThreshold);
            Assert.Equal(70, loaded.MinQuality);
            Assert.Equal(12, loaded.CaptureTimeoutSeconds);
            Assert.Equal(3, loaded.MaxFailedAttempts);
            Assert.True(loaded.AutoStart);
            Assert.False(loaded.HotKeyEnabled);
            Assert.Equal("Ctrl+Alt+K", loaded.HotKey);
            Assert.True(loaded.LockOnResume);
        }

        [Fact]
        public void Load_IgnoresCommentsAndMalformedLines_AndClampsRanges()
        {
            File.WriteAllLines(SettingsPath, new[]
            {
                "# comment",
                "not a key value line",
                "match_threshold=99999",
                "min_quality=-4",
                "capture_timeout_seconds=1",
                "max_failed_attempts=99",
                "autostart=yes",
                "hotkey_enabled=0",
                "hotkey=bogus",
                "lock_on_resume=true"
            });

            AppSettings loaded = AppSettings.Load(SettingsPath);

            Assert.Equal(10000, loaded.MatchThreshold);
            Assert.Equal(0, loaded.MinQuality);
            Assert.Equal(2, loaded.CaptureTimeoutSeconds);
            Assert.Equal(20, loaded.MaxFailedAttempts);
            Assert.False(loaded.AutoStart);
            Assert.False(loaded.HotKeyEnabled);
            Assert.Equal("Ctrl+Alt+Shift+L", loaded.HotKey);
            Assert.True(loaded.LockOnResume);
        }
    }
}
