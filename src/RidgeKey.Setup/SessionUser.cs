using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace RidgeKey.Setup
{
    /// <summary>The Windows account that fingerprint sign-in is set up for.</summary>
    internal sealed class SessionUser
    {
        public string Sid { get; set; }

        /// <summary>Computer or domain name.</summary>
        public string Domain { get; set; }

        public string Name { get; set; }

        /// <summary>Email address of a Microsoft account; null for a local or domain account.</summary>
        public string MicrosoftAccount { get; set; }

        /// <summary>
        /// The user signed in to this desktop. The tool runs elevated, possibly as another
        /// administrator, so the process identity is not used.
        /// </summary>
        public static SessionUser Current()
        {
            string name = QuerySession(WtsUserName);
            string domain = QuerySession(WtsDomainName);
            if (string.IsNullOrEmpty(name))
            {
                throw new InvalidOperationException("No user is signed in to this session.");
            }

            var sid = (SecurityIdentifier)new NTAccount(domain, name).Translate(typeof(SecurityIdentifier));
            return new SessionUser
            {
                Sid = sid.Value,
                Domain = domain,
                Name = name,
                MicrosoftAccount = string.Equals(domain, Environment.MachineName, StringComparison.OrdinalIgnoreCase)
                    ? InternetName(name)
                    : null
            };
        }

        private static string QuerySession(int infoClass)
        {
            IntPtr buffer;
            int bytes;
            if (!WTSQuerySessionInformation(IntPtr.Zero, WtsCurrentSession, infoClass, out buffer, out bytes))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            try
            {
                return Marshal.PtrToStringUni(buffer);
            }
            finally
            {
                WTSFreeMemory(buffer);
            }
        }

        private static string InternetName(string localName)
        {
            IntPtr buffer;
            if (NetUserGetInfo(null, localName, 24, out buffer) != 0)
            {
                return null;
            }

            try
            {
                var info = (UserInfo24)Marshal.PtrToStructure(buffer, typeof(UserInfo24));
                return info.InternetIdentity && !string.IsNullOrEmpty(info.InternetPrincipalName) ? info.InternetPrincipalName : null;
            }
            finally
            {
                NetApiBufferFree(buffer);
            }
        }

        private const int WtsCurrentSession = -1;
        private const int WtsUserName = 5;
        private const int WtsDomainName = 7;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct UserInfo24
        {
            [MarshalAs(UnmanagedType.Bool)]
            public bool InternetIdentity;
            public int Flags;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string InternetProviderName;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string InternetPrincipalName;
            public IntPtr UserSid;
        }

        [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "WTSQuerySessionInformationW")]
        private static extern bool WTSQuerySessionInformation(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);

        [DllImport("wtsapi32.dll")]
        private static extern void WTSFreeMemory(IntPtr memory);

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetUserGetInfo(string server, string user, int level, out IntPtr buffer);

        [DllImport("netapi32.dll")]
        private static extern int NetApiBufferFree(IntPtr buffer);
    }
}
