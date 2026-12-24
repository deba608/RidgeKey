using System;
using System.Threading;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = @"Local\RidgeKey.SingleInstance";

        [STAThread]
        private static int Main(string[] args)
        {
            if (HasArg(args, "--self-test"))
            {
                return RunSelfTest();
            }

            bool quietStartup = HasArg(args, "--autostart");
            bool createdNew;
            using (var mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += OnThreadException;
                AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

                try
                {
                    AppPaths.EnsureCreated();
                    Log.Info("RidgeKey starting (v0.1.0).");
                }
                catch
                {
                    // Logging is best effort.
                }

                // Install the WinForms synchronization context before constructing controllers;
                // their UI marshaling callbacks rely on it.
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

                AppSettings settings = AppSettings.Load();
                IFingerprintDevice device;
                try
                {
                    device = new Mfs100Device();
                }
                catch (Exception ex)
                {
                    Log.Error("Could not load the Mantra MFS100 SDK", ex);
                    MessageBox.Show(
                        "RidgeKey could not load the Mantra MFS100 SDK.\r\n\r\n" +
                        "Install the MFS100 driver and the Visual C++ 2013 x86 redistributable, then try again.\r\n\r\n" +
                        "Expected SDK folder:\r\nC:\\Program Files\\Mantra\\MFS100\\Driver\\MFS100Test\r\n\r\n" +
                        "Detail: " + ex.Message,
                        "RidgeKey",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return 1;
                }

                try
                {
                    using (var tray = new TrayApplication(settings, device, quietStartup))
                    {
                        tray.Initialize();
                        Application.Run(tray);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("Fatal startup error", ex);
                    try
                    {
                        device.Dispose();
                    }
                    catch
                    {
                        // Best effort.
                    }

                    MessageBox.Show(
                        "RidgeKey could not start.\r\n\r\n" + ex.Message,
                        "RidgeKey",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return 1;
                }
            }

            return 0;
        }

        private static bool HasArg(string[] args, string value)
        {
            if (args == null)
            {
                return false;
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Headless hardware smoke test: initializes the SDK, checks the scanner, and exits.
        /// Exit codes: 0 connected, 2 not connected, 3 exception.
        /// </summary>
        private static int RunSelfTest()
        {
            AppPaths.EnsureCreated();
            Log.Info("Self-test starting.");
            try
            {
                using (var device = new Mfs100Device())
                {
                    if (!device.IsConnected)
                    {
                        Log.Warn("Self-test: scanner not connected.");
                        return 2;
                    }

                    ScannerInfo info = device.Info;
                    Log.Info("Self-test: scanner connected (" + (info == null ? "unknown" : info.DisplayName) + ", serial " + (info == null ? "unknown" : info.SerialNo) + ").");
                    return 0;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Self-test failed", ex);
                return 3;
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Log.Error("Unhandled UI exception", e.Exception);
            try
            {
                MessageBox.Show(
                    "RidgeKey encountered an unexpected error:\r\n\r\n" + e.Exception.Message +
                    "\r\n\r\nIf you were locking the PC, choose Use Windows lock on the overlay or press Ctrl+Alt+Del.",
                    "RidgeKey",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch
            {
                // Nothing else we can do.
            }
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var ex = e.ExceptionObject as Exception;
            Log.Error("Unhandled application exception", ex ?? new Exception("Unknown fatal exception"));
        }
    }
}
