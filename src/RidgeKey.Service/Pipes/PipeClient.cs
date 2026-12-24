using System;
using System.IO.Pipes;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using RidgeKey.Service.Protocol;

namespace RidgeKey.Service.Pipes
{
    /// <summary>Client for the setup tool, the console smoke test and tests. One connection, sequential requests.</summary>
    public sealed class PipeClient : IDisposable
    {
        private readonly NamedPipeClientStream _pipe;

        private PipeClient(NamedPipeClientStream pipe)
        {
            _pipe = pipe;
        }

        /// <summary>Process on the other end, so a caller can check it before sending a password.</summary>
        public int ServerProcessId
        {
            get { return ProcessImage.ServerProcessId(_pipe.SafePipeHandle); }
        }

        public static PipeClient Connect(string pipeName, int timeoutMs)
        {
            // Identification only: a server squatting on the pipe name cannot impersonate this client.
            var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
            try
            {
                pipe.Connect(timeoutMs);
                return new PipeClient(pipe);
            }
            catch
            {
                pipe.Dispose();
                throw;
            }
        }

        public async Task<ServiceResponse> SendAsync(ServiceRequest request, CancellationToken ct = default(CancellationToken))
        {
            await MessageFraming.WriteAsync(_pipe, request, ct).ConfigureAwait(false);
            ServiceResponse response = await MessageFraming.ReadAsync<ServiceResponse>(_pipe, ct).ConfigureAwait(false);
            if (response == null)
            {
                throw new System.IO.EndOfStreamException("The service closed the pipe.");
            }

            return response;
        }

        public void Dispose()
        {
            _pipe.Dispose();
        }
    }
}
