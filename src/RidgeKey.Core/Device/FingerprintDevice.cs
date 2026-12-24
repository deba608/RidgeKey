using System;
using System.Threading;
using System.Threading.Tasks;

namespace RidgeKey.Core
{
    public sealed class ScannerInfo
    {
        public string Make { get; set; }
        public string Model { get; set; }
        public string SerialNo { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }

        public string DisplayName
        {
            get
            {
                string make = string.IsNullOrEmpty(Make) ? "Mantra" : Make;
                string model = string.IsNullOrEmpty(Model) ? "MFS100" : Model;
                return make + " " + model;
            }
        }
    }

    public enum CaptureOutcome
    {
        Success,
        Timeout,
        NoFinger,
        LowQuality,
        Disconnected,
        Canceled,
        Error
    }

    public sealed class CaptureResult
    {
        public CaptureOutcome Outcome { get; private set; }
        public byte[] IsoTemplate { get; private set; }
        public int Quality { get; private set; }
        public int Nfiq { get; private set; }
        public int ErrorCode { get; private set; }
        public string ErrorMessage { get; private set; }

        public bool Success
        {
            get { return Outcome == CaptureOutcome.Success; }
        }

        public static CaptureResult Ok(byte[] iso, int quality, int nfiq)
        {
            return new CaptureResult
            {
                Outcome = CaptureOutcome.Success,
                IsoTemplate = iso,
                Quality = quality,
                Nfiq = nfiq
            };
        }

        public static CaptureResult Fail(CaptureOutcome outcome, int errorCode = 0, string message = null)
        {
            return new CaptureResult
            {
                Outcome = outcome,
                ErrorCode = errorCode,
                ErrorMessage = message ?? string.Empty
            };
        }

        public static CaptureResult Canceled()
        {
            return Fail(CaptureOutcome.Canceled, -1319, "Capture canceled.");
        }
    }

    public sealed class FingerprintException : Exception
    {
        public int ErrorCode { get; private set; }

        public FingerprintException(string message, int errorCode)
            : base(message)
        {
            ErrorCode = errorCode;
        }
    }

    public interface IFingerprintDevice : IDisposable
    {
        bool IsConnected { get; }

        ScannerInfo Info { get; }

        event EventHandler Attached;

        event EventHandler Detached;

        Task<CaptureResult> CaptureAsync(int timeoutMs, CancellationToken ct);

        /// <summary>Returns the MatchISO score (0-10000 scale) or throws <see cref="FingerprintException"/>.</summary>
        int MatchIso(byte[] probeIso, byte[] galleryIso);
    }
}
