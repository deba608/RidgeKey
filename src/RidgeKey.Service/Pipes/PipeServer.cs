using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using RidgeKey.Core;
using RidgeKey.Service.Protocol;

namespace RidgeKey.Service.Pipes
{
    public sealed class PipeServerOptions
    {
        public PipeServerOptions()
        {
            MaxInstances = 4;
            IdleTimeout = TimeSpan.FromSeconds(60);
        }

        public string PipeName { get; set; }

        /// <summary>Returns a fresh DACL for each pipe instance.</summary>
        public Func<PipeSecurity> Security { get; set; }

        public IClientValidator ClientValidator { get; set; }

        public IRequestHandler Handler { get; set; }

        /// <summary>Concurrent connections; more than one so <c>cancel</c> can reach a running verify.</summary>
        public int MaxInstances { get; set; }

        /// <summary>Time a connected client may stay silent between requests before it is dropped.</summary>
        public TimeSpan IdleTimeout { get; set; }
    }

    /// <summary>
    /// Named-pipe server: one listener loop per instance, each serving one client at a time with
    /// length-prefixed JSON request/response frames until the client disconnects.
    /// </summary>
    public sealed class PipeServer : IDisposable
    {
        private readonly PipeServerOptions _options;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly List<Task> _loops = new List<Task>();
        private readonly ManualResetEventSlim _firstListening = new ManualResetEventSlim(false);
        private bool _started;

        public PipeServer(PipeServerOptions options)
        {
            if (options == null || string.IsNullOrEmpty(options.PipeName) || options.Security == null || options.Handler == null)
            {
                throw new ArgumentException("Pipe name, security and handler are required.", "options");
            }

            _options = options;
            if (_options.ClientValidator == null)
            {
                _options.ClientValidator = new AnyClientValidator();
            }
        }

        public string PipeName
        {
            get { return _options.PipeName; }
        }

        /// <summary>Starts listening. Returns once the first instance exists, so clients can connect.</summary>
        public void Start()
        {
            if (_started)
            {
                throw new InvalidOperationException("Already started.");
            }

            _started = true;
            int instances = Math.Max(1, _options.MaxInstances);
            for (int i = 0; i < instances; i++)
            {
                _loops.Add(Task.Run(() => ListenLoopAsync(instances)));
            }

            _firstListening.Wait(TimeSpan.FromSeconds(5));
        }

        public void Dispose()
        {
            _stop.Cancel();
            try
            {
                Task.WaitAll(_loops.ToArray(), TimeSpan.FromSeconds(5));
            }
            catch (AggregateException)
            {
                // Loops log their own failures.
            }

            _firstListening.Dispose();
        }

        private async Task ListenLoopAsync(int maxInstances)
        {
            CancellationToken stop = _stop.Token;
            while (!stop.IsCancellationRequested)
            {
                NamedPipeServerStream pipe;
                try
                {
                    pipe = new NamedPipeServerStream(
                        _options.PipeName,
                        PipeDirection.InOut,
                        maxInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous,
                        4096,
                        4096,
                        _options.Security());
                }
                catch (Exception ex)
                {
                    if (stop.IsCancellationRequested)
                    {
                        return;
                    }

                    Log.Error("Service: cannot create pipe " + _options.PipeName + ".", ex);
                    await DelayQuietly(TimeSpan.FromSeconds(2), stop).ConfigureAwait(false);
                    continue;
                }

                using (pipe)
                {
                    try
                    {
                        SetListening();
                        using (stop.Register(pipe.Dispose))
                        {
                            await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
                        }
                    }
                    catch (Exception)
                    {
                        if (stop.IsCancellationRequested)
                        {
                            return;
                        }

                        continue;
                    }

                    await ServeClientAsync(pipe, stop).ConfigureAwait(false);
                }
            }
        }

        private void SetListening()
        {
            try
            {
                _firstListening.Set();
            }
            catch (ObjectDisposedException)
            {
                // Server is shutting down.
            }
        }

        private async Task ServeClientAsync(NamedPipeServerStream pipe, CancellationToken stop)
        {
            int clientPid = 0;
            try
            {
                clientPid = ProcessImage.ClientProcessId(pipe.SafePipeHandle);
                string reason;
                if (!_options.ClientValidator.IsAllowed(clientPid, out reason))
                {
                    Log.Warn("Service: " + _options.PipeName + " rejected pid " + clientPid + ": " + reason + ".");
                    return;
                }

                using (var connection = new ConnectionContext(clientPid))
                {
                    while (!stop.IsCancellationRequested && pipe.IsConnected)
                    {
                        ServiceRequest request;
                        try
                        {
                            request = await ReadWithTimeoutAsync(pipe, stop).ConfigureAwait(false);
                        }
                        catch (InvalidDataException)
                        {
                            await MessageFraming.WriteAsync(pipe, ServiceResponse.Of(Results.BadRequest, "Malformed frame."), stop).ConfigureAwait(false);
                            return;
                        }
                        catch (System.Runtime.Serialization.SerializationException)
                        {
                            await MessageFraming.WriteAsync(pipe, ServiceResponse.Of(Results.BadRequest, "Malformed JSON."), stop).ConfigureAwait(false);
                            return;
                        }

                        if (request == null)
                        {
                            return; // Client closed the pipe or went idle.
                        }

                        ServiceResponse response;
                        try
                        {
                            response = await _options.Handler.HandleAsync(request, connection, stop).ConfigureAwait(false)
                                ?? ServiceResponse.Of(Results.Error);
                        }
                        catch (Exception ex)
                        {
                            Log.Error("Service: request handler failed.", ex);
                            response = ServiceResponse.Of(Results.Error, "Internal error.");
                        }

                        OpLog.Write(_options.PipeName, request, response, clientPid);
                        await MessageFraming.WriteAsync(pipe, response, stop).ConfigureAwait(false);
                    }
                }
            }
            catch (IOException)
            {
                // Client went away mid-frame.
            }
            catch (ObjectDisposedException)
            {
                // Server stopping or idle timeout closed the pipe.
            }
            catch (Exception ex)
            {
                Log.Error("Service: pipe client " + clientPid + " failed.", ex);
            }
            finally
            {
                try
                {
                    if (pipe.IsConnected)
                    {
                        pipe.Disconnect();
                    }
                }
                catch
                {
                    // Best effort.
                }
            }
        }

        /// <summary>
        /// .NET Framework pipe reads ignore the token once started, so the idle timeout closes the
        /// pipe to end a read from a client that connected and then went silent.
        /// </summary>
        private async Task<ServiceRequest> ReadWithTimeoutAsync(NamedPipeServerStream pipe, CancellationToken stop)
        {
            using (var idle = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                idle.CancelAfter(_options.IdleTimeout);
                using (idle.Token.Register(pipe.Dispose))
                {
                    try
                    {
                        return await MessageFraming.ReadAsync<ServiceRequest>(pipe, idle.Token).ConfigureAwait(false);
                    }
                    catch (Exception) when (idle.IsCancellationRequested && !stop.IsCancellationRequested)
                    {
                        return null;
                    }
                }
            }
        }

        private static async Task DelayQuietly(TimeSpan delay, CancellationToken ct)
        {
            try
            {
                await Task.Delay(delay, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Stopping.
            }
        }
    }
}
