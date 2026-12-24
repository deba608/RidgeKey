using System.Security.Cryptography;
using RidgeKey.Core;

namespace RidgeKey.Service.Storage
{
    public interface ILogonTemplateStore
    {
        /// <summary>Returns the stored templates, or an empty store if none or unreadable.</summary>
        EnrollmentStore Load();

        void Save(EnrollmentStore store);
    }

    /// <summary>
    /// <c>logon-templates.bin</c>: Phase 1's <see cref="TemplateStore"/> format with DPAPI
    /// LocalMachine, because SYSTEM cannot unprotect the user's CurrentUser store (ADR-009).
    /// </summary>
    public sealed class LogonTemplateStore : ILogonTemplateStore
    {
        private readonly string _path;
        private readonly bool _hardenAcl;

        public LogonTemplateStore(string path, bool hardenAcl)
        {
            _path = path;
            _hardenAcl = hardenAcl;
        }

        public EnrollmentStore Load()
        {
            EnrollmentStore store;
            string error;
            if (!TemplateStore.TryLoad(out store, out error, _path, DataProtectionScope.LocalMachine))
            {
                // Message only; TemplateStore never puts template bytes into errors.
                Log.Warn("Service: logon template store unreadable, treated as empty: " + error);
            }

            return store;
        }

        public void Save(EnrollmentStore store)
        {
            TemplateStore.Save(store, _path, DataProtectionScope.LocalMachine);
            if (_hardenAcl)
            {
                DataAcl.ApplySystemAndAdministrators(_path);
            }
        }
    }
}
