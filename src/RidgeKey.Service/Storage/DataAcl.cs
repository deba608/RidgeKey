using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace RidgeKey.Service.Storage
{
    /// <summary>
    /// NTFS ACLs for the service's data (PHASE2-DESIGN.md §4, SECURITY.md §4). Applied only when the
    /// service runs as SYSTEM; the console host never changes ACLs on the developer's machine.
    /// </summary>
    public static class DataAcl
    {
        private static readonly SecurityIdentifier SystemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        private static readonly SecurityIdentifier AdminsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);

        /// <summary>Data folder: SYSTEM and Administrators full control, inheritance from parent removed.</summary>
        public static void ApplyToDirectory(string directory)
        {
            Directory.CreateDirectory(directory);
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            security.AddAccessRule(new FileSystemAccessRule(SystemSid, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(AdminsSid, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(directory, security);
        }

        public static void ApplySystemAndAdministrators(string file)
        {
            var security = new FileSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new FileSystemAccessRule(SystemSid, FileSystemRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(AdminsSid, FileSystemRights.FullControl, AccessControlType.Allow));
            File.SetAccessControl(file, security);
        }

        public static void ApplySystemOnly(string file)
        {
            var security = new FileSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new FileSystemAccessRule(SystemSid, FileSystemRights.FullControl, AccessControlType.Allow));
            File.SetAccessControl(file, security);
        }
    }
}
