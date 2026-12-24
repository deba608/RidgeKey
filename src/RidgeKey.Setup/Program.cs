using System;
using System.Threading;
using System.Windows.Forms;
using RidgeKey.App;
using RidgeKey.Core;

namespace RidgeKey.Setup
{
    internal static class Program
    {
        [STAThread]
        private static int Main()
        {
            bool createdNew;
            using (new Mutex(true, @"Local\RidgeKey.Setup.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) =>
                {
                    Log.Error("Setup: unexpected error", e.Exception);
                    MacAlert.Inform(null, "Something went wrong", "RidgeKey Setup hit an unexpected problem. Close it and try again.");
                };

                SessionUser user;
                try
                {
                    user = SessionUser.Current();
                }
                catch (Exception ex)
                {
                    Log.Error("Setup: could not find the signed-in user", ex);
                    MacAlert.Inform(null, "Your Windows account could not be read", "Sign in to Windows normally, then open RidgeKey Setup again.");
                    return 1;
                }

                Application.Run(new SetupForm(new SetupClient(), new LogonUserChecker(), user, ProviderRegistration.IsInstalled));
                return 0;
            }
        }
    }
}
