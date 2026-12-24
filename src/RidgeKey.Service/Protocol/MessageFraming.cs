using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RidgeKey.Service.Protocol
{
    /// <summary>
    /// Length-prefixed JSON framing: a 4-byte little-endian payload length, then UTF-8 JSON.
    /// Frames larger than <see cref="MaxFrameBytes"/> are rejected before any allocation.
    /// </summary>
    public static class MessageFraming
    {
        public const int MaxFrameBytes = 16 * 1024;

        public static byte[] Serialize<T>(T message)
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, message);
                return ms.ToArray();
            }
        }

        public static T Deserialize<T>(byte[] payload) where T : class
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream(payload))
            {
                return serializer.ReadObject(ms) as T;
            }
        }

        public static async Task WriteAsync<T>(Stream stream, T message, CancellationToken ct)
        {
            byte[] payload = Serialize(message);
            try
            {
                if (payload.Length > MaxFrameBytes)
                {
                    throw new InvalidDataException("Frame too large.");
                }

                byte[] frame = new byte[4 + payload.Length];
                frame[0] = (byte)payload.Length;
                frame[1] = (byte)(payload.Length >> 8);
                frame[2] = (byte)(payload.Length >> 16);
                frame[3] = (byte)(payload.Length >> 24);
                Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);
                try
                {
                    await stream.WriteAsync(frame, 0, frame.Length, ct).ConfigureAwait(false);
                    await stream.FlushAsync(ct).ConfigureAwait(false);
                }
                finally
                {
                    // Frames can carry a password; do not leave copies in managed buffers.
                    Array.Clear(frame, 0, frame.Length);
                }
            }
            finally
            {
                Array.Clear(payload, 0, payload.Length);
            }
        }

        /// <summary>Reads one frame. Returns null when the peer closed the stream before a new frame.</summary>
        public static async Task<T> ReadAsync<T>(Stream stream, CancellationToken ct) where T : class
        {
            byte[] header = new byte[4];
            int got = await ReadExactAsync(stream, header, ct).ConfigureAwait(false);
            if (got == 0)
            {
                return null;
            }

            if (got < 4)
            {
                throw new EndOfStreamException("Truncated frame header.");
            }

            int length = header[0] | (header[1] << 8) | (header[2] << 16) | (header[3] << 24);
            if (length <= 0 || length > MaxFrameBytes)
            {
                throw new InvalidDataException("Invalid frame length.");
            }

            byte[] payload = new byte[length];
            try
            {
                if (await ReadExactAsync(stream, payload, ct).ConfigureAwait(false) != length)
                {
                    throw new EndOfStreamException("Truncated frame.");
                }

                T message = Deserialize<T>(payload);
                if (message == null)
                {
                    throw new InvalidDataException("Frame is not a valid message.");
                }

                return message;
            }
            finally
            {
                Array.Clear(payload, 0, payload.Length);
            }
        }

        private static async Task<int> ReadExactAsync(Stream stream, byte[] buffer, CancellationToken ct)
        {
            int total = 0;
            while (total < buffer.Length)
            {
                int n = await stream.ReadAsync(buffer, total, buffer.Length - total, ct).ConfigureAwait(false);
                if (n == 0)
                {
                    break;
                }

                total += n;
            }

            return total;
        }
    }
}
