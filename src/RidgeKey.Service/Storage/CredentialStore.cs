using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace RidgeKey.Service.Storage
{
    /// <summary>The Windows account the verify pipe releases on a match (PHASE2-DESIGN.md §4).</summary>
    [DataContract]
    public sealed class StoredCredential
    {
        public const int CurrentVersion = 1;

        [DataMember(Order = 0)]
        public int Version { get; set; }

        [DataMember(Order = 1)]
        public string UserSid { get; set; }

        [DataMember(Order = 2)]
        public string Domain { get; set; }

        [DataMember(Order = 3)]
        public string UserName { get; set; }

        [DataMember(Order = 4)]
        public string Password { get; set; }

        /// <summary>Set by <c>invalidate</c> after a logon failure; verify then returns <c>needs_setup</c>.</summary>
        [DataMember(Order = 5)]
        public bool Stale { get; set; }

        public StoredCredential()
        {
            Version = CurrentVersion;
        }
    }

    public interface ICredentialStore
    {
        /// <summary>Returns null when no credential is stored or it cannot be read.</summary>
        StoredCredential Load();

        void Save(StoredCredential credential);

        void Delete();
    }

    /// <summary>
    /// <c>credential.bin</c>: JSON encrypted with DPAPI LocalMachine and app-specific entropy.
    /// The file ACL (SYSTEM only) is applied by <see cref="DataAcl"/> when the service runs as SYSTEM.
    /// </summary>
    public sealed class CredentialStore : ICredentialStore
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RidgeKey.Credential.v1|DPAPI|LocalMachine");

        private readonly string _path;
        private readonly bool _hardenAcl;

        public CredentialStore(string path, bool hardenAcl)
        {
            _path = path;
            _hardenAcl = hardenAcl;
        }

        public StoredCredential Load()
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            byte[] plain = null;
            try
            {
                byte[] blob = File.ReadAllBytes(_path);
                plain = ProtectedData.Unprotect(blob, Entropy, DataProtectionScope.LocalMachine);
                var serializer = new DataContractJsonSerializer(typeof(StoredCredential));
                using (var ms = new MemoryStream(plain))
                {
                    var credential = serializer.ReadObject(ms) as StoredCredential;
                    if (credential == null || credential.Version != StoredCredential.CurrentVersion)
                    {
                        Core.Log.Warn("Service: credential file has an unsupported format.");
                        return null;
                    }

                    return credential;
                }
            }
            catch (Exception ex)
            {
                Core.Log.Warn("Service: credential file unreadable (" + ex.GetType().Name + ").");
                return null;
            }
            finally
            {
                if (plain != null)
                {
                    Array.Clear(plain, 0, plain.Length);
                }
            }
        }

        public void Save(StoredCredential credential)
        {
            if (credential == null)
            {
                throw new ArgumentNullException("credential");
            }

            string dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            byte[] plain = null;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(StoredCredential));
                using (var ms = new MemoryStream())
                {
                    serializer.WriteObject(ms, credential);
                    plain = ms.ToArray();
                }

                byte[] blob = ProtectedData.Protect(plain, Entropy, DataProtectionScope.LocalMachine);
                string temp = _path + ".tmp";
                File.WriteAllBytes(temp, blob);
                if (_hardenAcl)
                {
                    DataAcl.ApplySystemOnly(temp);
                }

                if (File.Exists(_path))
                {
                    File.Replace(temp, _path, null, true);
                }
                else
                {
                    File.Move(temp, _path);
                }

                if (_hardenAcl)
                {
                    // File.Replace keeps the old file's ACL; set it again so it is always SYSTEM only.
                    DataAcl.ApplySystemOnly(_path);
                }
            }
            finally
            {
                if (plain != null)
                {
                    Array.Clear(plain, 0, plain.Length);
                }
            }
        }

        public void Delete()
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
    }
}
