#include "PipeClient.h"
#include "guids.h"
#include "Logger.h"

#include <climits>
#include <cstdint>
#include <cstring>
#include <vector>

namespace ridgekey {

namespace {

constexpr uint32_t kMaxFrameBytes = 16 * 1024;

class Handle {
public:
    explicit Handle(HANDLE h = nullptr) : _h(h) {}
    ~Handle() { if (Valid()) CloseHandle(_h); }
    Handle(const Handle&) = delete;
    Handle& operator=(const Handle&) = delete;
    bool Valid() const { return _h != nullptr && _h != INVALID_HANDLE_VALUE; }
    HANDLE Get() const { return _h; }
    void Reset(HANDLE h) {
        if (Valid()) CloseHandle(_h);
        _h = h;
    }

private:
    HANDLE _h;
};

class ServiceHandle {
public:
    explicit ServiceHandle(SC_HANDLE h) : _h(h) {}
    ~ServiceHandle() { if (_h) CloseServiceHandle(_h); }
    ServiceHandle(const ServiceHandle&) = delete;
    ServiceHandle& operator=(const ServiceHandle&) = delete;
    SC_HANDLE Get() const { return _h; }

private:
    SC_HANDLE _h;
};

// Response bytes can hold the password, so they are zeroed on every exit path.
struct FrameBuffer {
    std::vector<uint8_t> bytes;
    ~FrameBuffer() {
        if (!bytes.empty()) SecureZeroMemory(bytes.data(), bytes.size());
    }
};

class Deadline {
public:
    explicit Deadline(DWORD ms) : _end(GetTickCount64() + ms) {}
    DWORD Remaining() const {
        ULONGLONG now = GetTickCount64();
        return now >= _end ? 0 : static_cast<DWORD>(_end - now);
    }

private:
    ULONGLONG _end;
};

bool IsSignalled(HANDLE event) {
    return event && WaitForSingleObject(event, 0) == WAIT_OBJECT_0;
}

// Reads or writes exactly `length` bytes, or gives up on cancel, deadline or a closed pipe.
PipeStatus Transfer(HANDLE pipe, bool write, uint8_t* data, DWORD length, HANDLE cancelEvent, const Deadline& deadline) {
    Handle done(CreateEventW(nullptr, TRUE, FALSE, nullptr));
    if (!done.Valid()) return PipeStatus::Unavailable;

    DWORD total = 0;
    while (total < length) {
        OVERLAPPED ov{};
        ov.hEvent = done.Get();
        ResetEvent(done.Get());

        BOOL started = write
            ? WriteFile(pipe, data + total, length - total, nullptr, &ov)
            : ReadFile(pipe, data + total, length - total, nullptr, &ov);
        if (!started && GetLastError() != ERROR_IO_PENDING) return PipeStatus::Unavailable;

        HANDLE waits[2] = { done.Get(), cancelEvent };
        DWORD wait = WaitForMultipleObjects(cancelEvent ? 2 : 1, waits, FALSE, deadline.Remaining());

        DWORD moved = 0;
        if (wait != WAIT_OBJECT_0) {
            // The kernel still owns `ov` and `data` until the cancelled request completes.
            CancelIoEx(pipe, &ov);
            GetOverlappedResult(pipe, &ov, &moved, TRUE);
            return wait == WAIT_OBJECT_0 + 1 ? PipeStatus::Cancelled
                 : wait == WAIT_TIMEOUT      ? PipeStatus::Timeout
                                             : PipeStatus::Unavailable;
        }
        if (!GetOverlappedResult(pipe, &ov, &moved, FALSE) || moved == 0) return PipeStatus::Unavailable;
        total += moved;
    }
    return PipeStatus::Ok;
}

PipeStatus Connect(Handle& pipe, HANDLE cancelEvent, const Deadline& deadline) {
    for (;;) {
        // Identification level: a process posing as the service cannot impersonate SYSTEM.
        pipe.Reset(CreateFileW(
            Endpoint().pipeName,
            GENERIC_READ | GENERIC_WRITE,
            0,
            nullptr,
            OPEN_EXISTING,
            FILE_FLAG_OVERLAPPED | SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION,
            nullptr));
        if (pipe.Valid()) break;
        if (GetLastError() != ERROR_PIPE_BUSY) return PipeStatus::Unavailable;
        if (IsSignalled(cancelEvent)) return PipeStatus::Cancelled;
        if (deadline.Remaining() == 0) return PipeStatus::Timeout;
        Sleep(50); // All instances are in use; retry until one frees up.
    }

    ULONG serverPid = 0;
    if (!GetNamedPipeServerProcessId(pipe.Get(), &serverPid) || !Endpoint().isTrustedServer(serverPid)) {
        LogLine("PipeClient: the pipe is not served by RidgeKeyService; refused.");
        return PipeStatus::Untrusted;
    }
    return PipeStatus::Ok;
}

PipeStatus RoundTrip(const std::string& request, FrameBuffer& response, HANDLE cancelEvent, DWORD deadlineMs, bool* sent) {
    if (request.empty() || request.size() > kMaxFrameBytes) return PipeStatus::Unavailable;

    Deadline deadline(deadlineMs);
    Handle pipe;
    PipeStatus status = Connect(pipe, cancelEvent, deadline);
    if (status != PipeStatus::Ok) return status;

    uint32_t size = static_cast<uint32_t>(request.size());
    std::vector<uint8_t> frame = {
        static_cast<uint8_t>(size), static_cast<uint8_t>(size >> 8),
        static_cast<uint8_t>(size >> 16), static_cast<uint8_t>(size >> 24) };
    frame.insert(frame.end(), request.begin(), request.end());

    if (sent) *sent = true;
    status = Transfer(pipe.Get(), true, frame.data(), static_cast<DWORD>(frame.size()), cancelEvent, deadline);
    if (status != PipeStatus::Ok) return status;

    uint8_t header[4]{};
    status = Transfer(pipe.Get(), false, header, sizeof(header), cancelEvent, deadline);
    if (status != PipeStatus::Ok) return status;

    uint32_t length = static_cast<uint32_t>(header[0]) | (static_cast<uint32_t>(header[1]) << 8) |
                      (static_cast<uint32_t>(header[2]) << 16) | (static_cast<uint32_t>(header[3]) << 24);
    if (length == 0 || length > kMaxFrameBytes) return PipeStatus::Unavailable;

    response.bytes.resize(length);
    return Transfer(pipe.Get(), false, response.bytes.data(), length, cancelEvent, deadline);
}

PipeStatus SendSimple(const char* request, DWORD deadlineMs) {
    FrameBuffer response;
    return RoundTrip(request, response, nullptr, deadlineMs, nullptr);
}

// Strict reader for the service's JSON. Text is decoded straight into its destination, so the
// password is never held in a temporary string.
class JsonReader {
public:
    JsonReader(const char* p, size_t length) : _p(p), _end(p + length) {}

    void SkipSpace() {
        while (_p < _end && (*_p == ' ' || *_p == '\t' || *_p == '\r' || *_p == '\n')) _p++;
    }

    bool Accept(char c) {
        SkipSpace();
        if (_p >= _end || *_p != c) return false;
        _p++;
        return true;
    }

    bool AtEnd() {
        SkipSpace();
        return _p == _end;
    }

    // Decodes a string into UTF-16 code units passed to emit(wchar_t) -> bool.
    template <typename Emit>
    bool String(Emit emit) {
        if (!Accept('"')) return false;
        while (_p < _end) {
            unsigned char c = static_cast<unsigned char>(*_p++);
            if (c == '"') return true;
            if (c < 0x20) return false;
            if (c == '\\') {
                if (!Escape(emit)) return false;
            } else if (c < 0x80) {
                if (!emit(static_cast<wchar_t>(c))) return false;
            } else if (!Utf8(c, emit)) {
                return false;
            }
        }
        return false;
    }

    bool Text(std::wstring& out) {
        out.clear();
        return String([&out](wchar_t c) { out.push_back(c); return true; });
    }

    bool Integer(int& out) {
        SkipSpace();
        bool negative = _p < _end && *_p == '-';
        if (negative) _p++;
        const char* first = _p;
        long long value = 0;
        while (_p < _end && *_p >= '0' && *_p <= '9') {
            value = value * 10 + (*_p++ - '0');
            if (value > INT_MAX) return false;
        }
        if (_p == first) return false;
        out = static_cast<int>(negative ? -value : value);
        return true;
    }

    bool SkipValue(int depth = 0) {
        SkipSpace();
        if (_p >= _end || depth > 8) return false;
        if (*_p == '"') return String([](wchar_t) { return true; });
        if (*_p == '{' || *_p == '[') {
            bool object = *_p++ == '{';
            char close = object ? '}' : ']';
            if (Accept(close)) return true;
            do {
                if (object && (!String([](wchar_t) { return true; }) || !Accept(':'))) return false;
                if (!SkipValue(depth + 1)) return false;
            } while (Accept(','));
            return Accept(close);
        }
        const char* first = _p;
        while (_p < _end && ((*_p >= 'a' && *_p <= 'z') || (*_p >= '0' && *_p <= '9') ||
                             *_p == '-' || *_p == '+' || *_p == '.' || *_p == 'E')) _p++;
        return _p != first;
    }

    bool PeekNull() {
        SkipSpace();
        return _end - _p >= 4 && memcmp(_p, "null", 4) == 0;
    }

private:
    template <typename Emit>
    bool Escape(Emit& emit) {
        if (_p >= _end) return false;
        char e = *_p++;
        switch (e) {
        case '"': case '\\': case '/': return emit(static_cast<wchar_t>(e));
        case 'b': return emit(L'\b');
        case 'f': return emit(L'\f');
        case 'n': return emit(L'\n');
        case 'r': return emit(L'\r');
        case 't': return emit(L'\t');
        case 'u': {
            // \uXXXX is a UTF-16 code unit; surrogate pairs arrive as two escapes and stay two units.
            if (_end - _p < 4) return false;
            unsigned unit = 0;
            for (int i = 0; i < 4; i++) {
                char h = *_p++;
                unsigned digit = h >= '0' && h <= '9' ? h - '0'
                               : h >= 'a' && h <= 'f' ? h - 'a' + 10
                               : h >= 'A' && h <= 'F' ? h - 'A' + 10 : 16;
                if (digit > 15) return false;
                unit = unit * 16 + digit;
            }
            return emit(static_cast<wchar_t>(unit));
        }
        default: return false;
        }
    }

    template <typename Emit>
    bool Utf8(unsigned char lead, Emit& emit) {
        int extra = lead >= 0xF0 && lead <= 0xF4 ? 3 : lead >= 0xE0 && lead < 0xF0 ? 2 : lead >= 0xC2 && lead < 0xE0 ? 1 : 0;
        if (extra == 0 || _end - _p < extra) return false;
        uint32_t cp = lead & (0x3F >> extra);
        for (int i = 0; i < extra; i++) {
            unsigned char c = static_cast<unsigned char>(*_p++);
            if ((c & 0xC0) != 0x80) return false;
            cp = (cp << 6) | (c & 0x3F);
        }
        if (cp < 0x10000) return emit(static_cast<wchar_t>(cp));
        if (cp > 0x10FFFF) return false;
        cp -= 0x10000;
        return emit(static_cast<wchar_t>(0xD800 + (cp >> 10))) && emit(static_cast<wchar_t>(0xDC00 + (cp & 0x3FF)));
    }

    const char* _p;
    const char* _end;
};

} // namespace

PipeEndpoint& Endpoint() {
    static PipeEndpoint endpoint = { kRidgeKeyVerifyPipe, IsRidgeKeyServiceProcess };
    return endpoint;
}

bool IsRidgeKeyServiceProcess(ULONG processId) {
    if (processId == 0) return false;
    ServiceHandle scm(OpenSCManagerW(nullptr, nullptr, SC_MANAGER_CONNECT));
    if (!scm.Get()) return false;
    ServiceHandle service(OpenServiceW(scm.Get(), kRidgeKeyServiceName, SERVICE_QUERY_STATUS));
    if (!service.Get()) return false;

    SERVICE_STATUS_PROCESS info{};
    DWORD needed = 0;
    return QueryServiceStatusEx(service.Get(), SC_STATUS_PROCESS_INFO, reinterpret_cast<BYTE*>(&info), sizeof(info), &needed) &&
           info.dwCurrentState == SERVICE_RUNNING &&
           info.dwProcessId == processId;
}

bool ParseVerifyResponse(const char* json, size_t length, VerifyResponse& out) {
    JsonReader reader(json, length);
    if (!reader.Accept('{')) return false;
    if (!reader.Accept('}')) {
        do {
            std::wstring key;
            if (!reader.Text(key) || !reader.Accept(':')) return false;

            bool ok;
            if (reader.PeekNull()) {
                ok = reader.SkipValue();
            } else if (key == L"result") {
                std::wstring value;
                ok = reader.Text(value);
                out.result.clear();
                for (wchar_t c : value) out.result.push_back(c < 0x80 ? static_cast<char>(c) : '?');
            } else if (key == L"domain") {
                ok = reader.Text(out.domain);
            } else if (key == L"user") {
                ok = reader.Text(out.user);
            } else if (key == L"password") {
                out.password.Wipe();
                ok = reader.String([&out](wchar_t c) { return out.password.Append(c); });
            } else if (key == L"retryAfterSeconds") {
                ok = reader.Integer(out.retryAfterSeconds);
            } else {
                ok = reader.SkipValue();
            }
            if (!ok) return false;
        } while (reader.Accept(','));
        if (!reader.Accept('}')) return false;
    }
    return reader.AtEnd() && !out.result.empty();
}

PipeStatus PipeClient::SendVerify(const std::wstring& userSid, DWORD timeoutMs, HANDLE cancelEvent, VerifyResponse& out) {
    std::string request = "{\"op\":\"verify\"";
    if (!userSid.empty()) {
        request += ",\"user\":\"";
        for (wchar_t c : userSid) {
            // A SID is only "S-1-...": anything else would be a caller bug, not something to escape.
            if (!((c >= L'0' && c <= L'9') || c == L'S' || c == L'-')) return PipeStatus::Unavailable;
            request.push_back(static_cast<char>(c));
        }
        request += "\"";
    }
    request += ",\"timeoutMs\":" + std::to_string(timeoutMs) + "}";

    FrameBuffer response;
    bool sent = false;
    PipeStatus status = RoundTrip(request, response, cancelEvent, timeoutMs + kVerifyMarginMs, &sent);
    if (sent && (status == PipeStatus::Cancelled || status == PipeStatus::Timeout)) {
        // Closing the pipe does not stop a capture; without this the scanner stays busy.
        SendCancel();
    }
    if (status != PipeStatus::Ok) return status;
    return ParseVerifyResponse(reinterpret_cast<const char*>(response.bytes.data()), response.bytes.size(), out)
        ? PipeStatus::Ok
        : PipeStatus::Unavailable;
}

PipeStatus PipeClient::SendInvalidate(DWORD deadlineMs) {
    return SendSimple("{\"op\":\"invalidate\"}", deadlineMs);
}

PipeStatus PipeClient::SendCancel(DWORD deadlineMs) {
    return SendSimple("{\"op\":\"cancel\"}", deadlineMs);
}

} // namespace ridgekey
