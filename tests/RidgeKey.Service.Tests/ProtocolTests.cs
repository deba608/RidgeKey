using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using RidgeKey.Service.Protocol;
using Xunit;

namespace RidgeKey.Service.Tests
{
    public class ProtocolTests
    {
        [Fact]
        public void Request_round_trips_through_a_frame()
        {
            using (var ms = new MemoryStream())
            {
                MessageFraming.WriteAsync(ms, new ServiceRequest { Op = Ops.Verify, UserSid = "S-1-5-18", TimeoutMs = 10000 }, CancellationToken.None).GetAwaiter().GetResult();
                ms.Position = 0;

                ServiceRequest back = MessageFraming.ReadAsync<ServiceRequest>(ms, CancellationToken.None).GetAwaiter().GetResult();

                Assert.Equal(Ops.Verify, back.Op);
                Assert.Equal("S-1-5-18", back.UserSid);
                Assert.Equal(10000, back.TimeoutMs);
                Assert.Null(MessageFraming.ReadAsync<ServiceRequest>(ms, CancellationToken.None).GetAwaiter().GetResult());
            }
        }

        [Fact]
        public void Frame_is_length_prefixed_little_endian_json()
        {
            using (var ms = new MemoryStream())
            {
                MessageFraming.WriteAsync(ms, new ServiceRequest { Op = "status" }, CancellationToken.None).GetAwaiter().GetResult();
                byte[] bytes = ms.ToArray();
                int length = BitConverter.ToInt32(bytes, 0);
                Assert.Equal(bytes.Length - 4, length);
                Assert.Equal("{\"op\":\"status\"}", Encoding.UTF8.GetString(bytes, 4, length));
            }
        }

        [Fact]
        public void Design_doc_wire_names_are_used_and_unset_fields_omitted()
        {
            var match = new ServiceResponse { Result = Results.Match, Domain = "D", UserName = "u", Password = "p" };
            Assert.Equal("{\"result\":\"match\",\"domain\":\"D\",\"user\":\"u\",\"password\":\"p\"}", Encoding.UTF8.GetString(MessageFraming.Serialize(match)));

            var status = new ServiceResponse { Result = Results.Ok, Device = "connected", Enrolled = false };
            Assert.Equal("{\"result\":\"ok\",\"device\":\"connected\",\"enrolled\":false}", Encoding.UTF8.GetString(MessageFraming.Serialize(status)));
        }

        [Fact]
        public void Design_doc_request_json_parses()
        {
            byte[] json = Encoding.UTF8.GetBytes("{ \"op\": \"verify\", \"user\": \"S-1-5-21-1-2-3-1001\", \"timeoutMs\": 10000 }");
            ServiceRequest request = MessageFraming.Deserialize<ServiceRequest>(json);
            Assert.Equal("verify", request.Op);
            Assert.Equal("S-1-5-21-1-2-3-1001", request.UserSid);
            Assert.Equal(10000, request.TimeoutMs);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(MessageFraming.MaxFrameBytes + 1)]
        public void Invalid_lengths_are_rejected_before_reading_the_body(int length)
        {
            using (var ms = new MemoryStream())
            {
                ms.Write(BitConverter.GetBytes(length), 0, 4);
                ms.Position = 0;
                Assert.Throws<InvalidDataException>(() => MessageFraming.ReadAsync<ServiceRequest>(ms, CancellationToken.None).GetAwaiter().GetResult());
            }
        }

        [Fact]
        public void Truncated_frame_is_an_error()
        {
            using (var ms = new MemoryStream())
            {
                ms.Write(BitConverter.GetBytes(50), 0, 4);
                ms.Write(new byte[10], 0, 10);
                ms.Position = 0;
                Assert.Throws<EndOfStreamException>(() => MessageFraming.ReadAsync<ServiceRequest>(ms, CancellationToken.None).GetAwaiter().GetResult());
            }
        }

        [Fact]
        public void Responses_have_no_field_that_can_carry_biometric_bytes()
        {
            PropertyInfo[] binary = typeof(ServiceResponse).GetProperties()
                .Concat(typeof(FingerInfo).GetProperties())
                .Where(p => p.PropertyType == typeof(byte[]) || typeof(System.Collections.Generic.IEnumerable<byte[]>).IsAssignableFrom(p.PropertyType))
                .ToArray();
            Assert.Empty(binary);
        }
    }
}
