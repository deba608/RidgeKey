using Microsoft.Win32;

namespace RidgeKey.Setup
{
    internal static class ProviderRegistration
    {
        private const string Clsid = "{48D1F75E-9B8F-4FBA-BEF3-982D357E6D38}"; // ADR-012

        /// <summary>True when the sign-in tile is registered with Windows.</summary>
        public static bool IsInstalled()
        {
            using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\Credential Providers\" + Clsid))
            {
                return key != null;
            }
        }
    }
}
