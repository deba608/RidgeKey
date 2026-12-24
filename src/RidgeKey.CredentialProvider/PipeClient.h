#pragma once

#include <windows.h>
#include <string>

namespace ridgekey {

struct VerifyResponse {
    std::string result;   // "match", "nomatch", "timeout", "nodevice", "locked_out", "needs_setup", ...
    std::string message;
    std::wstring domain;
    std::wstring user;
    std::wstring password; // Cleared via Wipe() as soon as serialization finishes.
    int retryAfterSeconds = 0;

    void Wipe() {
        if (!password.empty()) {
            SecureZeroMemory(&password[0], password.size() * sizeof(wchar_t));
            password.clear();
        }
    }

    ~VerifyResponse() { Wipe(); }
};

class PipeClient {
public:
    static bool SendVerify(
        const std::wstring& userSid,
        int timeoutMs,
        VerifyResponse& outResponse,
        DWORD connectTimeoutMs = 3000);

    static bool SendInvalidate(DWORD connectTimeoutMs = 2000);
    static bool SendCancel(DWORD connectTimeoutMs = 2000);

private:
    static bool RoundTrip(
        const std::string& requestJson,
        std::string& outResponseJson,
        DWORD connectTimeoutMs);
};

} // namespace ridgekey
