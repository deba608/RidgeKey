using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace RidgeKey.Core
{
    [DataContract]
    public sealed class StoredFinger
    {
        [DataMember(Order = 1)]
        public string Id { get; set; }

        [DataMember(Order = 2)]
        public string Label { get; set; }

        [DataMember(Order = 3)]
        public DateTime CreatedUtc { get; set; }

        /// <summary>Three ISO 19794-2 templates captured during enrollment (base64 in the JSON payload).</summary>
        [DataMember(Order = 4)]
        public List<byte[]> Templates { get; set; }

        public StoredFinger()
        {
            Templates = new List<byte[]>();
        }
    }

    [DataContract]
    public sealed class EnrollmentStore
    {
        public const int CurrentVersion = 1;

        [DataMember(Order = 0)]
        public int Version { get; set; }

        [DataMember(Order = 1)]
        public List<StoredFinger> Fingers { get; set; }

        public EnrollmentStore()
        {
            Version = CurrentVersion;
            Fingers = new List<StoredFinger>();
        }

        public int TemplateCount
        {
            get
            {
                int count = 0;
                if (Fingers != null)
                {
                    foreach (StoredFinger finger in Fingers)
                    {
                        if (finger != null && finger.Templates != null)
                        {
                            count += finger.Templates.Count;
                        }
                    }
                }

                return count;
            }
        }
    }

    /// <summary>
    /// Persists enrollment data at %LOCALAPPDATA%\RidgeKey\templates.bin.
    /// The JSON payload is encrypted with DPAPI (CurrentUser) and app-specific entropy.
    /// </summary>
    public static class TemplateStore
    {
        public const int MaxFingers = 3;
        public const int SamplesPerFinger = 3;

        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RidgeKey.TemplateStore.v1|DPAPI|CurrentUser");

        public static bool TryLoad(out EnrollmentStore store, out string error, string path = null)
        {
            string file = path ?? AppPaths.TemplateFile;
            store = new EnrollmentStore();
            error = null;

            if (!File.Exists(file))
            {
                return true;
            }

            try
            {
                byte[] protectedBytes = File.ReadAllBytes(file);
                if (protectedBytes.Length == 0)
                {
                    throw new InvalidDataException("Template file is empty.");
                }

                byte[] plain = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
                EnrollmentStore loaded = Deserialize(plain);
                Validate(loaded);
                store = loaded;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                store = new EnrollmentStore();
                BackupCorrupt(file);
                return false;
            }
        }

        public static void Save(EnrollmentStore store, string path = null)
        {
            if (store == null)
            {
                throw new ArgumentNullException("store");
            }

            Validate(store);
            string file = path ?? AppPaths.TemplateFile;
            string dir = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            byte[] plain = Serialize(store);
            byte[] protectedBytes = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
            string temp = file + ".tmp";
            try
            {
                File.WriteAllBytes(temp, protectedBytes);
                if (File.Exists(file))
                {
                    File.Replace(temp, file, null, true);
                }
                else
                {
                    File.Move(temp, file);
                }
            }
            catch
            {
                try
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch
                {
                    // Best effort cleanup.
                }

                throw;
            }
        }

        private static byte[] Serialize(EnrollmentStore store)
        {
            var serializer = new DataContractJsonSerializer(typeof(EnrollmentStore));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, store);
                return ms.ToArray();
            }
        }

        private static EnrollmentStore Deserialize(byte[] plain)
        {
            var serializer = new DataContractJsonSerializer(typeof(EnrollmentStore));
            using (var ms = new MemoryStream(plain))
            {
                return serializer.ReadObject(ms) as EnrollmentStore;
            }
        }

        private static void Validate(EnrollmentStore store)
        {
            if (store == null)
            {
                throw new InvalidDataException("Enrollment data is missing.");
            }

            if (store.Version != EnrollmentStore.CurrentVersion)
            {
                throw new InvalidDataException("Unsupported enrollment data version.");
            }

            if (store.Fingers == null)
            {
                throw new InvalidDataException("Enrollment finger list is missing.");
            }

            if (store.Fingers.Count > MaxFingers)
            {
                throw new InvalidDataException("Enrollment contains more than " + MaxFingers + " fingers.");
            }

            foreach (StoredFinger finger in store.Fingers)
            {
                if (finger == null)
                {
                    throw new InvalidDataException("Enrollment contains an empty finger entry.");
                }

                if (string.IsNullOrEmpty(finger.Id))
                {
                    throw new InvalidDataException("Enrollment finger id is missing.");
                }

                if (finger.Templates == null || finger.Templates.Count == 0 || finger.Templates.Count > SamplesPerFinger)
                {
                    throw new InvalidDataException("Enrollment finger has an invalid template count.");
                }

                foreach (byte[] template in finger.Templates)
                {
                    if (template == null || template.Length < 64 || template.Length > 4096)
                    {
                        throw new InvalidDataException("Enrollment contains an invalid template.");
                    }
                }
            }
        }

        private static void BackupCorrupt(string file)
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Copy(file, file + ".bak", true);
                }
            }
            catch
            {
                // The caller already treats the store as empty; backup is best effort.
            }
        }
    }
}
