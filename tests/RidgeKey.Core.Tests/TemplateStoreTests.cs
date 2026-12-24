using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RidgeKey.Core;
using Xunit;

namespace RidgeKey.Core.Tests
{
    public sealed class TemplateStoreTests : IDisposable
    {
        private readonly string _dir;

        public TemplateStoreTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "RidgeKeyTests-" + Guid.NewGuid().ToString("N"));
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
                // Test cleanup is best effort.
            }
        }

        private string StorePath
        {
            get { return Path.Combine(_dir, "templates.bin"); }
        }

        private static byte[] Sample(byte seed)
        {
            var data = new byte[240];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (byte)((seed * 31 + i * 7) % 256);
            }

            return data;
        }

        private static EnrollmentStore MakeStore(int fingers)
        {
            var store = new EnrollmentStore();
            for (int f = 0; f < fingers; f++)
            {
                var finger = new StoredFinger
                {
                    Id = "finger-" + f,
                    Label = "Fingerprint " + (f + 1),
                    CreatedUtc = new DateTime(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc)
                };
                for (int s = 0; s < 3; s++)
                {
                    finger.Templates.Add(Sample((byte)(f * 10 + s + 1)));
                }

                store.Fingers.Add(finger);
            }

            return store;
        }

        [Fact]
        public void TryLoad_MissingFile_ReturnsEmptyStore()
        {
            EnrollmentStore store;
            string error;

            bool ok = TemplateStore.TryLoad(out store, out error, StorePath);

            Assert.True(ok);
            Assert.Null(error);
            Assert.NotNull(store);
            Assert.Empty(store.Fingers);
            Assert.False(File.Exists(StorePath));
        }

        [Fact]
        public void SaveThenLoad_RoundTripsAllFingersAndTemplates()
        {
            EnrollmentStore original = MakeStore(2);

            TemplateStore.Save(original, StorePath);

            EnrollmentStore loaded;
            string error;
            Assert.True(TemplateStore.TryLoad(out loaded, out error, StorePath));
            Assert.Null(error);
            Assert.Equal(2, loaded.Fingers.Count);
            Assert.Equal("finger-0", loaded.Fingers[0].Id);
            Assert.Equal("Fingerprint 2", loaded.Fingers[1].Label);
            Assert.Equal(3, loaded.Fingers[1].Templates.Count);
            Assert.Equal(Sample(13), loaded.Fingers[1].Templates[2]);
            Assert.Equal(6, loaded.TemplateCount);
        }

        [Fact]
        public void Save_WritesProtectedBinary_NotReadablePlaintext()
        {
            TemplateStore.Save(MakeStore(1), StorePath);

            byte[] raw = File.ReadAllBytes(StorePath);
            Assert.True(raw.Length > 100);
            string text = Encoding.UTF8.GetString(raw);
            Assert.DoesNotContain("Fingerprint 1", text);
            Assert.DoesNotContain("finger-0", text);
            Assert.DoesNotContain(Convert.ToBase64String(Sample(1)), text);
            Assert.False(File.Exists(StorePath + ".tmp"));
        }

        [Fact]
        public void TryLoad_CorruptFile_ReturnsEmptyAndKeepsBackup()
        {
            byte[] corrupt = Encoding.UTF8.GetBytes("not an encrypted template file");
            File.WriteAllBytes(StorePath, corrupt);

            EnrollmentStore store;
            string error;
            bool ok = TemplateStore.TryLoad(out store, out error, StorePath);

            Assert.False(ok);
            Assert.False(string.IsNullOrEmpty(error));
            Assert.Empty(store.Fingers);
            Assert.True(File.Exists(StorePath + ".bak"));
            Assert.Equal(corrupt, File.ReadAllBytes(StorePath + ".bak"));
        }

        [Fact]
        public void TryLoad_TamperedCiphertext_ReturnsEmptyAndKeepsBackup()
        {
            TemplateStore.Save(MakeStore(1), StorePath);
            byte[] raw = File.ReadAllBytes(StorePath);
            raw[raw.Length / 2] ^= 0xFF;
            File.WriteAllBytes(StorePath, raw);

            EnrollmentStore store;
            string error;
            bool ok = TemplateStore.TryLoad(out store, out error, StorePath);

            Assert.False(ok);
            Assert.Empty(store.Fingers);
            Assert.True(File.Exists(StorePath + ".bak"));
        }

        [Fact]
        public void Save_RejectsMoreThanThreeFingers()
        {
            EnrollmentStore store = MakeStore(4);

            Assert.Throws<InvalidDataException>(() => TemplateStore.Save(store, StorePath));
        }

        [Fact]
        public void Save_RejectsFingerWithoutTemplates()
        {
            var store = new EnrollmentStore();
            store.Fingers.Add(new StoredFinger { Id = "empty", Label = "Empty" });

            Assert.Throws<InvalidDataException>(() => TemplateStore.Save(store, StorePath));
        }

        [Fact]
        public void Save_RejectsInvalidTemplateLength()
        {
            var store = new EnrollmentStore();
            var finger = new StoredFinger { Id = "bad", Label = "Bad" };
            finger.Templates.Add(new byte[10]);
            store.Fingers.Add(finger);

            Assert.Throws<InvalidDataException>(() => TemplateStore.Save(store, StorePath));
        }
    }
}
