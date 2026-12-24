using System;
using System.ServiceProcess;
using RidgeKey.Core;

namespace RidgeKey.Service
{
    /// <summary>Service entry when started by the SCM. Registration is the install script's job (M8).</summary>
    public sealed class RidgeKeyWindowsService : ServiceBase
    {
        public const string Name = "RidgeKeyService";

        private ServiceHost _host;

        public RidgeKeyWindowsService()
        {
            ServiceName = Name;
            CanStop = true;
            CanShutdown = true;
            CanPauseAndContinue = false;
            AutoLog = true;
        }

        protected override void OnStart(string[] args)
        {
            try
            {
                _host = new ServiceHost(new HostOptions());
                _host.Start();
            }
            catch (Exception ex)
            {
                Log.Error("Service: start failed.", ex);
                throw;
            }
        }

        protected override void OnStop()
        {
            StopHost();
        }

        protected override void OnShutdown()
        {
            StopHost();
        }

        private void StopHost()
        {
            if (_host != null)
            {
                _host.Dispose();
                _host = null;
            }
        }
    }
}
