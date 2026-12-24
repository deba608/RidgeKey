#pragma once

#include <windows.h>
#include <string>
#include "SecretString.h"

namespace ridgekey {

struct VerifyResponse {
    std::string result; // "match", "nomatch", "timeout", "nodevice", "locked_out", "needs_setup", ...
    std::wstring domain;
    std::wstring user;
    SecretString password;
    int retryAfterSeconds = 0;
};

enum class PipeStatus {
    Ok,
    Unavailable, // no pipe, connection lost, or malformed response
    Untrusted,   // the pipe is not served by RidgeKeyService (ADR-008)
    Timeout,
    Cancelled,
};

// Where the client connects and how it checks the server. Tests replace both; the DLL never does.
struct PipeEndpoint {
    const wchar_t* pipeName;
    bool (*isTrustedServer)(ULONG serverProcessId);
};

PipeEndpoint& Endpoint();

// True if the process id is the running RidgeKeyService according to the Service Control Manager.
bool IsRidgeKeyServiceProcess(ULONG processId);

// Parses one flat JSON response object. Returns false if it is malformed or has no result.
bool ParseVerifyResponse(const char* json, size_t length, VerifyResponse& out);

// Every call has a total deadline covering connect, write and read, so it can never hang LogonUI.
class PipeClient {
public:
    // Blocks for up to timeoutMs plus kVerifyMarginMs; run it on a worker thread only.
    // If cancelEvent is signalled or the deadline passes, the service is told to stop capturing.
    static PipeStatus SendVerify(const std::wstring& userSid, DWORD timeoutMs, HANDLE cancelEvent, VerifyResponse& out);

    static PipeStatus SendInvalidate(DWORD deadlineMs = 1500);
    static PipeStatus SendCancel(DWORD deadlineMs = 1500);

    static constexpr DWORD kVerifyMarginMs = 5000;
};

} // namespace ridgekey
