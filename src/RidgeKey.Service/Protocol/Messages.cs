using System.Collections.Generic;
using System.Runtime.Serialization;

namespace RidgeKey.Service.Protocol
{
    /// <summary>Operation names accepted on the pipes (PHASE2-DESIGN.md §3, ADR-008).</summary>
    public static class Ops
    {
        // Verify pipe (LogonUI) and setup pipe.
        public const string Status = "status";
        public const string Cancel = "cancel";

        // Verify pipe only.
        public const string Verify = "verify";
        public const string Invalidate = "invalidate";

        // Setup pipe only.
        public const string EnrollSample = "enroll_sample";
        public const string EnrollCommit = "enroll_commit";
        public const string EnrollReset = "enroll_reset";
        public const string ListFingers = "list_fingers";
        public const string DeleteFinger = "delete_finger";
        public const string SetCredential = "set_credential";
        public const string ClearCredential = "clear_credential";
        public const string TestVerify = "test_verify";
    }

    /// <summary>Values of the response <c>result</c> field.</summary>
    public static class Results
    {
        public const string Ok = "ok";
        public const string Match = "match";
        public const string NoMatch = "nomatch";
        public const string Timeout = "timeout";
        public const string NoDevice = "nodevice";
        public const string LockedOut = "locked_out";
        public const string NeedsSetup = "needs_setup";
        public const string Busy = "busy";
        public const string Canceled = "canceled";
        public const string LowQuality = "low_quality";
        public const string Mismatch = "mismatch";
        public const string Full = "full";
        public const string NotFound = "not_found";
        public const string NotAllowed = "not_allowed";
        public const string BadRequest = "bad_request";
        public const string Error = "error";
    }

    /// <summary>
    /// One request frame. Fields that an op does not use are omitted from the JSON.
    /// <c>user</c> carries the account SID on requests.
    /// </summary>
    [DataContract]
    public sealed class ServiceRequest
    {
        [DataMember(Name = "op", Order = 0)]
        public string Op { get; set; }

        [DataMember(Name = "user", Order = 1, EmitDefaultValue = false)]
        public string UserSid { get; set; }

        [DataMember(Name = "timeoutMs", Order = 2, EmitDefaultValue = false)]
        public int TimeoutMs { get; set; }

        [DataMember(Name = "label", Order = 3, EmitDefaultValue = false)]
        public string Label { get; set; }

        [DataMember(Name = "id", Order = 4, EmitDefaultValue = false)]
        public string Id { get; set; }

        [DataMember(Name = "domain", Order = 5, EmitDefaultValue = false)]
        public string Domain { get; set; }

        [DataMember(Name = "userName", Order = 6, EmitDefaultValue = false)]
        public string UserName { get; set; }

        [DataMember(Name = "password", Order = 7, EmitDefaultValue = false)]
        public string Password { get; set; }
    }

    [DataContract]
    public sealed class FingerInfo
    {
        [DataMember(Name = "id", Order = 0)]
        public string Id { get; set; }

        [DataMember(Name = "label", Order = 1, EmitDefaultValue = false)]
        public string Label { get; set; }

        [DataMember(Name = "createdUtc", Order = 2, EmitDefaultValue = false)]
        public string CreatedUtc { get; set; }
    }

    /// <summary>
    /// One response frame. Never carries templates, images or scores. The credential fields are
    /// set only on a <c>match</c> from the verify pipe (PHASE2-DESIGN.md §3).
    /// </summary>
    [DataContract]
    public sealed class ServiceResponse
    {
        [DataMember(Name = "result", Order = 0)]
        public string Result { get; set; }

        [DataMember(Name = "message", Order = 1, EmitDefaultValue = false)]
        public string Message { get; set; }

        [DataMember(Name = "device", Order = 2, EmitDefaultValue = false)]
        public string Device { get; set; }

        [DataMember(Name = "enrolled", Order = 3, EmitDefaultValue = false)]
        public bool? Enrolled { get; set; }

        [DataMember(Name = "credential", Order = 4, EmitDefaultValue = false)]
        public bool? CredentialReady { get; set; }

        [DataMember(Name = "samples", Order = 5, EmitDefaultValue = false)]
        public int? Samples { get; set; }

        [DataMember(Name = "quality", Order = 6, EmitDefaultValue = false)]
        public int? Quality { get; set; }

        [DataMember(Name = "fingers", Order = 7, EmitDefaultValue = false)]
        public List<FingerInfo> Fingers { get; set; }

        [DataMember(Name = "id", Order = 8, EmitDefaultValue = false)]
        public string Id { get; set; }

        [DataMember(Name = "retryAfterSeconds", Order = 9, EmitDefaultValue = false)]
        public int? RetryAfterSeconds { get; set; }

        [DataMember(Name = "domain", Order = 10, EmitDefaultValue = false)]
        public string Domain { get; set; }

        /// <summary>Account name on a verify match (the request's <c>user</c> is a SID).</summary>
        [DataMember(Name = "user", Order = 11, EmitDefaultValue = false)]
        public string UserName { get; set; }

        [DataMember(Name = "password", Order = 12, EmitDefaultValue = false)]
        public string Password { get; set; }

        public static ServiceResponse Of(string result, string message = null)
        {
            return new ServiceResponse { Result = result, Message = message };
        }
    }
}
