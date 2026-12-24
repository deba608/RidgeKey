using System;
using System.Threading;
using System.Threading.Tasks;
using RidgeKey.Core;
using RidgeKey.Service.Protocol;

namespace RidgeKey.Service
{
    /// <summary>State of one pipe connection. Disposed when the client disconnects.</summary>
    public sealed class ConnectionContext : IDisposable
    {
        public ConnectionContext(int clientProcessId)
        {
            ClientProcessId = clientProcessId;
            Enrollment = new EnrollmentSession();
        }

        public int ClientProcessId { get; private set; }

        public EnrollmentSession Enrollment { get; private set; }

        public void Dispose()
        {
            Enrollment.Dispose();
        }
    }

    /// <summary>Turns one request into one response. Implementations decide which ops a pipe allows.</summary>
    public interface IRequestHandler
    {
        Task<ServiceResponse> HandleAsync(ServiceRequest request, ConnectionContext connection, CancellationToken ct);
    }

    /// <summary>
    /// <c>\\.\pipe\RidgeKey.Verify</c> (credential provider): status, verify, cancel, invalidate.
    /// A match here is the only response that carries the stored password.
    /// </summary>
    public sealed class VerifyRequestHandler : IRequestHandler
    {
        private readonly BiometricEngine _engine;

        public VerifyRequestHandler(BiometricEngine engine)
        {
            if (engine == null)
            {
                throw new ArgumentNullException("engine");
            }

            _engine = engine;
        }

        public async Task<ServiceResponse> HandleAsync(ServiceRequest request, ConnectionContext connection, CancellationToken ct)
        {
            string op = request == null ? null : request.Op;
            switch (op)
            {
                case Ops.Status:
                    return _engine.Status();
                case Ops.Verify:
                    return await _engine.VerifyAsync(request.UserSid, request.TimeoutMs, true, ct).ConfigureAwait(false);
                case Ops.Cancel:
                    return _engine.Cancel();
                case Ops.Invalidate:
                    return _engine.Invalidate();
                default:
                    return ServiceResponse.Of(Results.BadRequest, "Unsupported op.");
            }
        }
    }

    /// <summary>
    /// <c>\\.\pipe\RidgeKey.Setup</c> (elevated setup tool): enrollment, finger list, credential
    /// storage and a test verify that never releases the credential.
    /// </summary>
    public sealed class SetupRequestHandler : IRequestHandler
    {
        private readonly BiometricEngine _engine;

        public SetupRequestHandler(BiometricEngine engine)
        {
            if (engine == null)
            {
                throw new ArgumentNullException("engine");
            }

            _engine = engine;
        }

        public async Task<ServiceResponse> HandleAsync(ServiceRequest request, ConnectionContext connection, CancellationToken ct)
        {
            string op = request == null ? null : request.Op;
            switch (op)
            {
                case Ops.Status:
                    return _engine.Status();
                case Ops.Cancel:
                    return _engine.Cancel();
                case Ops.EnrollSample:
                    return await _engine.CaptureEnrollSampleAsync(connection.Enrollment, request.TimeoutMs, ct).ConfigureAwait(false);
                case Ops.EnrollCommit:
                    return await _engine.CommitEnrollmentAsync(connection.Enrollment, request.Label).ConfigureAwait(false);
                case Ops.EnrollReset:
                    connection.Enrollment.Clear();
                    return ServiceResponse.Of(Results.Ok);
                case Ops.ListFingers:
                    return _engine.ListFingers();
                case Ops.DeleteFinger:
                    return _engine.DeleteFinger(request.Id);
                case Ops.SetCredential:
                    return _engine.SetCredential(request);
                case Ops.ClearCredential:
                    return _engine.ClearCredential();
                case Ops.TestVerify:
                    return await _engine.VerifyAsync(null, request.TimeoutMs, false, ct).ConfigureAwait(false);
                default:
                    return ServiceResponse.Of(Results.BadRequest, "Unsupported op.");
            }
        }
    }

    internal static class OpLog
    {
        /// <summary>Op name and result only; never request or response bodies.</summary>
        public static void Write(string pipe, ServiceRequest request, ServiceResponse response, int clientPid)
        {
            string op = "?";
            if (request != null && !string.IsNullOrEmpty(request.Op) && request.Op.Length <= 32)
            {
                // Client text: keep it only if it looks like an op name, so it cannot forge log lines.
                bool plain = true;
                foreach (char c in request.Op)
                {
                    plain &= (c >= 'a' && c <= 'z') || c == '_';
                }

                op = plain ? request.Op : "invalid";
            }

            Log.Info("Service: " + pipe + " pid " + clientPid + " op=" + op + " result=" + (response == null ? "?" : response.Result));
        }
    }
}
