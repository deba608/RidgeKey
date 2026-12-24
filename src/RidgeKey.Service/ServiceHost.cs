using System;
using System.IO;
using RidgeKey.Core;
using RidgeKey.Service.Pipes;
using RidgeKey.Service.Storage;

namespace RidgeKey.Service
{
    public sealed class HostOptions
    {
        /// <summary>
        /// Console host for manual smoke tests: <c>.Dev</c> pipe names, current-user pipe ACL,
        /// no client image check, per-user data folder, no ACL changes, no credential release (ADR-010).
        /// </summary>
        public bool ConsoleMode { get; set; }

        /// <summary>Overrides the data folder. Default: <c>%PROGRAMDATA%\RidgeKey</c>, or <c>%LOCALAPPDATA%\RidgeKey\service-dev</c> in console mode.</summary>
        public string DataDir { get; set; }

        /// <summary>Scanner factory; null means the real MFS100.</summary>
        public IDeviceProvider Devices { get; set; }

        public string ResolveDataDir()
        {
            if (!string.IsNullOrEmpty(DataDir))
            {
                return Path.GetFullPath(DataDir);
            }

            if (ConsoleMode)
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RidgeKey", "service-dev");
            }

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RidgeKey");
        }
    }

    /// <summary>Wires storage, engine and both pipes. Used by the Windows service and the console host.</summary>
    public sealed class ServiceHost : IDisposable
    {
        private readonly HostOptions _options;
        private BiometricEngine _engine;
        private PipeServer _verifyPipe;
        private PipeServer _setupPipe;

        public ServiceHost(HostOptions options)
        {
            _options = options ?? new HostOptions();
        }

        public string DataDir { get; private set; }

        public string VerifyPipeName { get; private set; }

        public string SetupPipeName { get; private set; }

        public void Start()
        {
            bool console = _options.ConsoleMode;
            DataDir = _options.ResolveDataDir();
            Directory.CreateDirectory(DataDir);
            if (!console)
            {
                DataAcl.ApplyToDirectory(DataDir);
            }

            Log.Configure(Path.Combine(DataDir, "logs"), "service");

            // Threshold and quality come from the protected data folder, not the user's settings (SECURITY.md T5).
            AppSettings settings = AppSettings.Load(Path.Combine(DataDir, "settings.ini"));
            var engineOptions = new EngineOptions
            {
                MatchThreshold = settings.MatchThreshold,
                MinQuality = settings.MinQuality,
                ReleaseCredential = !console
            };

            _engine = new BiometricEngine(
                _options.Devices ?? new Mfs100DeviceProvider(),
                new LogonTemplateStore(Path.Combine(DataDir, "logon-templates.bin"), !console),
                new CredentialStore(Path.Combine(DataDir, "credential.bin"), !console),
                new AttemptLimiter(),
                engineOptions);

            string suffix = console ? PipeNames.DevSuffix : string.Empty;
            VerifyPipeName = PipeNames.Verify + suffix;
            SetupPipeName = PipeNames.Setup + suffix;

            _verifyPipe = new PipeServer(new PipeServerOptions
            {
                PipeName = VerifyPipeName,
                Security = console ? (Func<System.IO.Pipes.PipeSecurity>)PipeAcl.CurrentUser : PipeAcl.SystemOnly,
                ClientValidator = console ? (IClientValidator)new AnyClientValidator() : ImagePathClientValidator.LogonUi(),
                Handler = new VerifyRequestHandler(_engine)
            });
            _setupPipe = new PipeServer(new PipeServerOptions
            {
                PipeName = SetupPipeName,
                Security = console ? (Func<System.IO.Pipes.PipeSecurity>)PipeAcl.CurrentUser : PipeAcl.SystemAndAdministrators,
                ClientValidator = new AnyClientValidator(),
                Handler = new SetupRequestHandler(_engine)
            });

            _verifyPipe.Start();
            _setupPipe.Start();
            Log.Info("Service: started (" + (console ? "console" : "service") + " mode, threshold " + engineOptions.MatchThreshold + ", min quality " + engineOptions.MinQuality + ").");
        }

        public void Dispose()
        {
            if (_engine != null)
            {
                _engine.Cancel();
            }

            if (_verifyPipe != null)
            {
                _verifyPipe.Dispose();
                _verifyPipe = null;
            }

            if (_setupPipe != null)
            {
                _setupPipe.Dispose();
                _setupPipe = null;
            }

            if (_engine != null)
            {
                _engine.Dispose();
                _engine = null;
                Log.Info("Service: stopped.");
            }
        }
    }
}
