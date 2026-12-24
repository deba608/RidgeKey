using System;
using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace RidgeKey.Service.Pipes
{
    /// <summary>Pipe names (PHASE2-DESIGN.md §3 and §5). The console host uses the <c>.Dev</c> names (ADR-010).</summary>
    public static class PipeNames
    {
        public const string Verify = "RidgeKey.Verify";
        public const string Setup = "RidgeKey.Setup";
        public const string DevSuffix = ".Dev";
    }

    /// <summary>Pipe DACLs. Every ACL also denies NETWORK logons, so no remote client can connect.</summary>
    public static class PipeAcl
    {
        private static readonly SecurityIdentifier SystemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        private static readonly SecurityIdentifier AdminsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        private static readonly SecurityIdentifier NetworkSid = new SecurityIdentifier(WellKnownSidType.NetworkSid, null);

        /// <summary>Verify pipe: SYSTEM full control only (design: <c>D:P(A;;GA;;;SY)</c>).</summary>
        public static PipeSecurity SystemOnly()
        {
            return Build(SystemSid);
        }

        /// <summary>Setup pipe: SYSTEM and elevated Administrators.</summary>
        public static PipeSecurity SystemAndAdministrators()
        {
            return Build(SystemSid, AdminsSid);
        }

        /// <summary>Console host and tests: SYSTEM and the user running the process.</summary>
        public static PipeSecurity CurrentUser()
        {
            using (WindowsIdentity me = WindowsIdentity.GetCurrent())
            {
                return Build(SystemSid, me.User);
            }
        }

        private static PipeSecurity Build(params SecurityIdentifier[] allowed)
        {
            var security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(NetworkSid, PipeAccessRights.FullControl, AccessControlType.Deny));
            foreach (SecurityIdentifier sid in allowed)
            {
                security.AddAccessRule(new PipeAccessRule(sid, PipeAccessRights.FullControl, AccessControlType.Allow));
            }

            return security;
        }
    }

    /// <summary>Second check after the ACL: which process is on the other end of the pipe.</summary>
    public interface IClientValidator
    {
        bool IsAllowed(int clientProcessId, out string reason);
    }

    public sealed class AnyClientValidator : IClientValidator
    {
        public bool IsAllowed(int clientProcessId, out string reason)
        {
            reason = null;
            return true;
        }
    }

    /// <summary>Allows only <c>%SystemRoot%\System32\LogonUI.exe</c> (PHASE2-DESIGN.md §3, SECURITY.md T6).</summary>
    public sealed class ImagePathClientValidator : IClientValidator
    {
        private readonly string _expectedPath;
        private readonly Func<int, string> _imagePathOf;

        public ImagePathClientValidator(string expectedPath, Func<int, string> imagePathOf = null)
        {
            _expectedPath = Path.GetFullPath(expectedPath);
            _imagePathOf = imagePathOf ?? ProcessImage.PathOf;
        }

        public static ImagePathClientValidator LogonUi()
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return new ImagePathClientValidator(Path.Combine(windows, "System32", "LogonUI.exe"));
        }

        public bool IsAllowed(int clientProcessId, out string reason)
        {
            string image;
            try
            {
                image = _imagePathOf(clientProcessId);
            }
            catch (Exception ex)
            {
                reason = "client image unknown (" + ex.GetType().Name + ")";
                return false;
            }

            if (!string.IsNullOrEmpty(image) && string.Equals(Path.GetFullPath(image), _expectedPath, StringComparison.OrdinalIgnoreCase))
            {
                reason = null;
                return true;
            }

            reason = "client is not " + Path.GetFileName(_expectedPath);
            return false;
        }
    }

    internal static class ProcessImage
    {
        private const int ProcessQueryLimitedInformation = 0x1000;

        public static int ClientProcessId(SafePipeHandle handle)
        {
            uint pid;
            if (!GetNamedPipeClientProcessId(handle, out pid))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            return (int)pid;
        }

        public static int ServerProcessId(SafePipeHandle handle)
        {
            uint pid;
            if (!GetNamedPipeServerProcessId(handle, out pid))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            return (int)pid;
        }

        /// <summary>Full Win32 path of a process image; works across WOW64 (returns System32, not SysWOW64).</summary>
        public static string PathOf(int processId)
        {
            IntPtr process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
            if (process == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            try
            {
                var buffer = new StringBuilder(1024);
                int size = buffer.Capacity;
                if (!QueryFullProcessImageName(process, 0, buffer, ref size))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                return buffer.ToString(0, size);
            }
            finally
            {
                CloseHandle(process);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint clientProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(int desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
        private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder exeName, ref int size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
