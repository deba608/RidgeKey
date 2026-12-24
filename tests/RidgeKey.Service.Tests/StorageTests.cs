using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using RidgeKey.Core;
using RidgeKey.Service.Storage;
using Xunit;

namespace RidgeKey.Service.Tests
{
    public class StorageTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "RidgeKey.Service.Tests." + Guid.NewGuid().ToString("N"));

        public StorageTests()
        {
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_dir, true);
            }
            catch
            {
                // Temp cleanup only.
            }
        }

        [Fact]
        public void Logon_templates_round_trip_with_local_machine_dpapi()
        {
            string path = Path.Combine(_dir, "logon-templates.bin");
            var store = new LogonTemplateStore(path, hardenAcl: false);
            var data = new EnrollmentStore();
            data.Fingers.Add(new StoredFinger
            {
                Id = "a",
                Label = "Thumb",
                CreatedUtc = DateTime.UtcNow,
                Templates = new List<byte[]> { FakeDevice.Template(1), FakeDevice.Template(1), FakeDevice.Template(1) }
            });

            store.Save(data);
            EnrollmentStore back = store.Load();

            Assert.Equal(3, back.TemplateCount);
            Assert.Equal("Thumb", back.Fingers[0].Label);

            // Not readable as a CurrentUser blob (different scope and entropy).
            EnrollmentStore wrong;
            string error;
            Assert.False(TemplateStore.TryLoad(out wrong, out error, path));
        }

        [Fact]
        public void Missing_logon_template_file_is_empty()
        {
            var store = new LogonTemplateStore(Path.Combine(_dir, "none.bin"), hardenAcl: false);
            Assert.Equal(0, store.Load().TemplateCount);
        }

        [Fact]
        public void Credential_round_trips_and_is_not_plain_text()
        {
            string path = Path.Combine(_dir, "credential.bin");
            var store = new CredentialStore(path, hardenAcl: false);
            Assert.Null(store.Load());

            store.Save(new StoredCredential { UserSid = "S-1-5-21-1-2-3-1001", Domain = "PC", UserName = "owner", Password = "pw-test-only" });
            store.Save(new StoredCredential { UserSid = "S-1-5-21-1-2-3-1001", Domain = "PC", UserName = "owner", Password = "pw-test-only-2", Stale = true });

            StoredCredential back = store.Load();
            Assert.Equal("owner", back.UserName);
            Assert.Equal("pw-test-only-2", back.Password);
            Assert.True(back.Stale);

            string raw = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(path));
            Assert.DoesNotContain("pw-test-only", raw);
            Assert.Throws<CryptographicException>(() => ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.LocalMachine));

            store.Delete();
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void Corrupt_credential_file_loads_as_null()
        {
            string path = Path.Combine(_dir, "credential.bin");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            Assert.Null(new CredentialStore(path, hardenAcl: false).Load());
        }
    }
}
