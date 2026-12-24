using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace RidgeKey.Setup
{
    internal sealed class PasswordCheck
    {
        /// <summary>Account name form that Windows accepted; null when the check failed.</summary>
        public string Domain { get; set; }

        public string UserName { get; set; }

        /// <summary>What to tell the user; null on success.</summary>
        public string Problem { get; set; }

        /// <summary>True when Windows said the password itself is wrong.</summary>
        public bool WrongPassword { get; set; }

        public bool Ok
        {
            get { return Problem == null; }
        }
    }

    internal interface IPasswordChecker
    {
        PasswordCheck Check(SessionUser user, string password);
    }

    /// <summary>Checks the password with <c>LogonUser</c> before it is stored (FR-2.5).</summary>
    internal sealed class LogonUserChecker : IPasswordChecker
    {
        /// <summary>Domain part Windows uses for Microsoft accounts.</summary>
        internal const string MicrosoftAccountDomain = "MicrosoftAccount";

        private const int ErrorLogonFailure = 1326;

        public PasswordCheck Check(SessionUser user, string password)
        {
            int error = 0;
            foreach (KeyValuePair<string, string> name in NamesToTry(user))
            {
                string sid;
                int result = TryLogon(name.Key, name.Value, password, out sid);
                if (result == 0)
                {
                    // Never store a password under a name that signs in someone else.
                    return string.Equals(sid, user.Sid, StringComparison.OrdinalIgnoreCase)
                        ? new PasswordCheck { Domain = name.Key, UserName = name.Value }
                        : new PasswordCheck { Problem = "Windows matched this password to a different account." };
                }

                // "Wrong password" from any form is more useful than an error about the name.
                error = error == ErrorLogonFailure ? error : result;
            }

            return new PasswordCheck { Problem = Describe(error), WrongPassword = error == ErrorLogonFailure };
        }

        /// <summary>
        /// Forms of the account name, best first. A Microsoft account signs in as
        /// <c>MicrosoftAccount\email</c>; its local name is the fallback.
        /// </summary>
        internal static List<KeyValuePair<string, string>> NamesToTry(SessionUser user)
        {
            var names = new List<KeyValuePair<string, string>>();
            if (!string.IsNullOrEmpty(user.MicrosoftAccount))
            {
                names.Add(new KeyValuePair<string, string>(MicrosoftAccountDomain, user.MicrosoftAccount));
            }

            names.Add(new KeyValuePair<string, string>(user.Domain, user.Name));
            return names;
        }

        internal static int TryLogon(string domain, string name, string password, out string sid)
        {
            sid = null;
            IntPtr token;
            if (!LogonUser(name, domain, password, LogonInteractive, ProviderDefault, out token))
            {
                int error = Marshal.GetLastWin32Error();
                return error == 0 ? -1 : error;
            }

            try
            {
                using (var identity = new WindowsIdentity(token))
                {
                    sid = identity.User == null ? null : identity.User.Value;
                }
            }
            finally
            {
                CloseHandle(token);
            }

            return 0;
        }

        internal static string Describe(int error)
        {
            switch (error)
            {
                case ErrorLogonFailure:
                    return "That password is not correct. Enter your Windows password, not your PIN.";
                case 1327: // ERROR_ACCOUNT_RESTRICTION
                    return "Windows does not allow password sign-in for this account.";
                case 1330: // ERROR_PASSWORD_EXPIRED
                case 1907: // ERROR_PASSWORD_MUST_CHANGE
                    return "This password has expired. Change it in Windows, then try again.";
                case 1331: // ERROR_ACCOUNT_DISABLED
                    return "This account is turned off in Windows.";
                case 1909: // ERROR_ACCOUNT_LOCKED_OUT
                    return "Windows locked this account after too many tries. Wait, then try again.";
                case 1311: // ERROR_NO_LOGON_SERVERS
                    return "Windows could not reach the server that checks this password.";
                default:
                    return "Windows could not check the password (error " + error + ").";
            }
        }

        private const int LogonInteractive = 2;
        private const int ProviderDefault = 0;

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "LogonUserW")]
        private static extern bool LogonUser(string user, string domain, string password, int logonType, int provider, out IntPtr token);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
