using System;
using System.Globalization;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using RidgeKey.Service.Pipes;
using RidgeKey.Service.Protocol;

namespace RidgeKey.Service
{
    internal static class Program
    {
        private const string Usage =
            "RidgeKey.Service - fingerprint verification service (Phase 2, M6)\r\n" +
            "\r\n" +
            "  RidgeKey.Service.exe --console [--data-dir <folder>]\r\n" +
            "      Run in this console as the current user (dev pipes RidgeKey.Verify.Dev / RidgeKey.Setup.Dev,\r\n" +
            "      data in %LOCALAPPDATA%\\RidgeKey\\service-dev, never stores or releases a password).\r\n" +
            "\r\n" +
            "  RidgeKey.Service.exe --call <op> [--dev] [--timeout <ms>] [--label <text>] [--id <id>]\r\n" +
            "      Send one request and print the response. ops: status, verify, cancel, invalidate,\r\n" +
            "      enroll (3 samples + commit), list_fingers, delete_finger, clear_credential, test_verify.\r\n" +
            "      --dev targets the console host's .Dev pipes.\r\n" +
            "\r\n" +
            "Started by the Service Control Manager it runs as the RidgeKeyService Windows service.";

        private static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                if (!Environment.UserInteractive)
                {
                    ServiceBase.Run(new RidgeKeyWindowsService());
                    return 0;
                }

                Console.WriteLine(Usage);
                return 2;
            }

            try
            {
                switch (args[0].ToLowerInvariant())
                {
                    case "--console":
                        return RunConsole(args);
                    case "--call":
                        return RunCall(args);
                    default:
                        Console.WriteLine(Usage);
                        return 2;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
                return 1;
            }
        }

        private static int RunConsole(string[] args)
        {
            var options = new HostOptions { ConsoleMode = true, DataDir = Option(args, "--data-dir") };
            using (var stopped = new ManualResetEventSlim(false))
            using (var host = new ServiceHost(options))
            {
                Console.CancelKeyPress += (s, e) =>
                {
                    e.Cancel = true;
                    stopped.Set();
                };

                host.Start();
                Console.WriteLine("RidgeKey.Service console host running.");
                Console.WriteLine("  verify pipe: \\\\.\\pipe\\" + host.VerifyPipeName);
                Console.WriteLine("  setup pipe:  \\\\.\\pipe\\" + host.SetupPipeName);
                Console.WriteLine("  data:        " + host.DataDir);
                Console.WriteLine("Press Ctrl+C to stop.");
                stopped.Wait();
                Console.WriteLine("Stopping...");
            }

            return 0;
        }

        private static int RunCall(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine(Usage);
                return 2;
            }

            string op = args[1].ToLowerInvariant();
            bool dev = HasFlag(args, "--dev");
            int timeout = 0;
            string timeoutText = Option(args, "--timeout");
            if (timeoutText != null)
            {
                timeout = int.Parse(timeoutText, CultureInfo.InvariantCulture);
            }

            bool verifyPipe = op == Ops.Verify || op == Ops.Invalidate;
            string pipe = (verifyPipe ? PipeNames.Verify : PipeNames.Setup) + (dev ? PipeNames.DevSuffix : string.Empty);

            using (PipeClient client = PipeClient.Connect(pipe, 3000))
            {
                if (op == "enroll")
                {
                    return Enroll(client, timeout, Option(args, "--label"));
                }

                var request = new ServiceRequest { Op = op, TimeoutMs = timeout, Label = Option(args, "--label"), Id = Option(args, "--id") };
                if (op == Ops.Verify || op == Ops.TestVerify)
                {
                    Console.WriteLine("Place your finger on the scanner...");
                }

                ServiceResponse response = client.SendAsync(request).GetAwaiter().GetResult();
                Print(response);
                return response.Result == Results.Ok || response.Result == Results.Match ? 0 : 1;
            }
        }

        private static int Enroll(PipeClient client, int timeout, string label)
        {
            client.SendAsync(new ServiceRequest { Op = Ops.EnrollReset }).GetAwaiter().GetResult();
            int attempts = 0;
            int samples = 0;
            while (samples < 3 && attempts < 8)
            {
                attempts++;
                Console.WriteLine("Sample " + (samples + 1) + " of 3: place your finger on the scanner...");
                ServiceResponse response = client.SendAsync(new ServiceRequest { Op = Ops.EnrollSample, TimeoutMs = timeout }).GetAwaiter().GetResult();
                Print(response);
                if (response.Result == Results.Ok)
                {
                    samples = response.Samples ?? samples + 1;
                    if (samples < 3)
                    {
                        Console.WriteLine("Lift your finger.");
                        Thread.Sleep(1200);
                    }
                }
                else if (response.Result != Results.LowQuality && response.Result != Results.Timeout)
                {
                    return 1;
                }
            }

            if (samples < 3)
            {
                return 1;
            }

            ServiceResponse commit = client.SendAsync(new ServiceRequest { Op = Ops.EnrollCommit, Label = label }).GetAwaiter().GetResult();
            Print(commit);
            return commit.Result == Results.Ok ? 0 : 1;
        }

        private static void Print(ServiceResponse response)
        {
            if (response.Password != null)
            {
                // Never echo a password to the console.
                response.Password = "***";
            }

            Console.WriteLine(Encoding.UTF8.GetString(MessageFraming.Serialize(response)));
        }

        private static string Option(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        private static bool HasFlag(string[] args, string name)
        {
            foreach (string arg in args)
            {
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
