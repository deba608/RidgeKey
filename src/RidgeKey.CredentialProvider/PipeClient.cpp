#include "PipeClient.h"
#include "guids.h"
#include "Logger.h"

#include <vector>
#include <cstdint>
#include <cstdio>

namespace ridgekey {

namespace {

constexpr uint32_t kMaxFrameBytes = 16 * 1024;

std::string WideToUtf8(const std::wstring& w) {
    if (w.empty()) return {};
    int needed = WideCharToMultiByte(CP_UTF8, 0, w.data(), static_cast<int>(w.size()), nullptr, 0, nullptr, nullptr);
    if (needed <= 0) return {};
    std::string out(static_cast<size_t>(needed), '\0');
    WideCharToMultiByte(CP_UTF8, 0, w.data(), static_cast<int>(w.size()), &out[0], needed, nullptr, nullptr);
    return out;
}

std::wstring Utf8ToWide(const std::string& s) {
    if (s.empty()) return {};
    int needed = MultiByteToWideChar(CP_UTF8, 0, s.data(), static_cast<int>(s.size()), nullptr, 0);
    if (needed <= 0) return {};
    std::wstring out(static_cast<size_t>(needed), L'\0');
    MultiByteToWideChar(CP_UTF8, 0, s.data(), static_cast<int>(s.size()), &out[0], needed);
    return out;
}

std::string JsonEscape(const std::string& s) {
    std::string out;
    out.reserve(s.size() + 8);
    for (unsigned char c : s) {
        switch (c) {
        case '\"': out += "\\\""; break;
        case '\\': out += "\\\\"; break;
        case '\b': out += "\\b"; break;
        case '\f': out += "\\f"; break;
        case '\n': out += "\\n"; break;
        case '\r': out += "\\r"; break;
        case '\t': out += "\\t"; break;
        default:
            if (c < 0x20) {
                char hex[8];
                _snprintf_s(hex, sizeof(hex), _TRUNCATE, "\\u%04x", c);
                out += hex;
            } else {
                out.push_back(static_cast<char>(c));
            }
            break;
        }
    }
    return out;
}

// Minimal JSON string field extractor matching DataContractJsonSerializer output.
bool ExtractJsonString(const std::string& json, const char* key, std::string& outValue) {
    std::string needle = std::string("\"") + key + "\"";
    size_t pos = json.find(needle);
    if (pos == std::string::npos) return false;

    pos = json.find(':', pos + needle.size());
    if (pos == std::string::npos) return false;

    pos++;
    while (pos < json.size() && (json[pos] == ' ' || json[pos] == '\t')) pos++;
    if (pos >= json.size() || json[pos] != '"') return false;
    pos++;

    std::string value;
    while (pos < json.size()) {
        char c = json[pos++];
        if (c == '"') {
            outValue = std::move(value);
            return true;
        }
        if (c == '\\' && pos < json.size()) {
            char e = json[pos++];
            switch (e) {
            case '"':  value.push_back('"'); break;
            case '\\': value.push_back('\\'); break;
            case '/':  value.push_back('/'); break;
            case 'b':  value.push_back('\b'); break;
            case 'f':  value.push_back('\f'); break;
            case 'n':  value.push_back('\n'); break;
            case 'r':  value.push_back('\r'); break;
            case 't':  value.push_back('\t'); break;
            case 'u':
                if (pos + 4 <= json.size()) {
                    unsigned int cp = 0;
                    if (sscanf_s(json.data() + pos, "%4x", &cp) == 1) {
                        if (cp < 0x80) {
                            value.push_back(static_cast<char>(cp));
                        } else if (cp < 0x800) {
                            value.push_back(static_cast<char>(0xC0 | (cp >> 6)));
                            value.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
                        } else {
                            value.push_back(static_cast<char>(0xE0 | (cp >> 12)));
                            value.push_back(static_cast<char>(0x80 | ((cp >> 6) & 0x3F)));
                            value.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
                        }
                    }
                    pos += 4;
                }
                break;
            default:
                value.push_back(e);
                break;
            }
        } else {
            value.push_back(c);
        }
    }
    return false;
}

bool ExtractJsonInt(const std::string& json, const char* key, int& outValue) {
    std::string needle = std::string("\"") + key + "\"";
    size_t pos = json.find(needle);
    if (pos == std::string::npos) return false;
    pos = json.find(':', pos + needle.size());
    if (pos == std::string::npos) return false;
    pos++;
    while (pos < json.size() && (json[pos] == ' ' || json[pos] == '\t')) pos++;
    int v = 0;
    if (sscanf_s(json.data() + pos, "%d", &v) == 1) {
        outValue = v;
        return true;
    }
    return false;
}

bool WriteAll(HANDLE pipe, const uint8_t* data, DWORD length) {
    DWORD total = 0;
    while (total < length) {
        DWORD written = 0;
        if (!WriteFile(pipe, data + total, length - total, &written, nullptr) || written == 0) {
            return false;
        }
        total += written;
    }
    return true;
}

bool ReadAll(HANDLE pipe, uint8_t* data, DWORD length) {
    DWORD total = 0;
    while (total < length) {
        DWORD read = 0;
        if (!ReadFile(pipe, data + total, length - total, &read, nullptr) || read == 0) {
            return false;
        }
        total += read;
    }
    return true;
}

} // namespace

bool PipeClient::RoundTrip(const std::string& requestJson, std::string& outResponseJson, DWORD connectTimeoutMs) {
    if (requestJson.size() > kMaxFrameBytes) return false;

    if (!WaitNamedPipeW(kRidgeKeyVerifyPipe, connectTimeoutMs)) {
        LogLine("PipeClient: WaitNamedPipeW failed or timed out.");
        return false;
    }

    HANDLE pipe = CreateFileW(
        kRidgeKeyVerifyPipe,
        GENERIC_READ | GENERIC_WRITE,
        0,
        nullptr,
        OPEN_EXISTING,
        0,
        nullptr);
    if (pipe == INVALID_HANDLE_VALUE) {
        LogLine("PipeClient: CreateFileW failed.");
        return false;
    }

    uint32_t reqLen = static_cast<uint32_t>(requestJson.size());
    uint8_t header[4] = {
        static_cast<uint8_t>(reqLen & 0xFF),
        static_cast<uint8_t>((reqLen >> 8) & 0xFF),
        static_cast<uint8_t>((reqLen >> 16) & 0xFF),
        static_cast<uint8_t>((reqLen >> 24) & 0xFF),
    };

    bool ok = WriteAll(pipe, header, 4) &&
              WriteAll(pipe, reinterpret_cast<const uint8_t*>(requestJson.data()), reqLen);

    if (ok) {
        uint8_t respHeader[4]{};
        if (ReadAll(pipe, respHeader, 4)) {
            uint32_t respLen = static_cast<uint32_t>(respHeader[0]) |
                               (static_cast<uint32_t>(respHeader[1]) << 8) |
                               (static_cast<uint32_t>(respHeader[2]) << 16) |
                               (static_cast<uint32_t>(respHeader[3]) << 24);
            if (respLen > 0 && respLen <= kMaxFrameBytes) {
                std::string buffer(respLen, '\0');
                if (ReadAll(pipe, reinterpret_cast<uint8_t*>(&buffer[0]), respLen)) {
                    outResponseJson = std::move(buffer);
                } else {
                    SecureZeroMemory(&buffer[0], buffer.size());
                    ok = false;
                }
            } else {
                ok = false;
            }
        } else {
            ok = false;
        }
    }

    CloseHandle(pipe);
    return ok;
}

bool PipeClient::SendVerify(
    const std::wstring& userSid,
    int timeoutMs,
    VerifyResponse& outResponse,
    DWORD connectTimeoutMs)
{
    std::string req = "{\"op\":\"verify\",\"user\":\"" +
                      JsonEscape(WideToUtf8(userSid)) +
                      "\",\"timeoutMs\":" + std::to_string(timeoutMs) + "}";

    std::string respJson;
    if (!RoundTrip(req, respJson, connectTimeoutMs)) {
        return false;
    }

    ExtractJsonString(respJson, "result", outResponse.result);
    ExtractJsonString(respJson, "message", outResponse.message);
    ExtractJsonInt(respJson, "retryAfterSeconds", outResponse.retryAfterSeconds);

    std::string domainUtf8, userUtf8, passUtf8;
    if (ExtractJsonString(respJson, "domain", domainUtf8)) {
        outResponse.domain = Utf8ToWide(domainUtf8);
    }
    if (ExtractJsonString(respJson, "user", userUtf8)) {
        outResponse.user = Utf8ToWide(userUtf8);
    }
    if (ExtractJsonString(respJson, "password", passUtf8)) {
        outResponse.password = Utf8ToWide(passUtf8);
        SecureZeroMemory(&passUtf8[0], passUtf8.size());
    }

    SecureZeroMemory(&respJson[0], respJson.size());
    return true;
}

bool PipeClient::SendInvalidate(DWORD connectTimeoutMs) {
    std::string respJson;
    bool ok = RoundTrip("{\"op\":\"invalidate\"}", respJson, connectTimeoutMs);
    if (!respJson.empty()) SecureZeroMemory(&respJson[0], respJson.size());
    return ok;
}

bool PipeClient::SendCancel(DWORD connectTimeoutMs) {
    std::string respJson;
    bool ok = RoundTrip("{\"op\":\"cancel\"}", respJson, connectTimeoutMs);
    if (!respJson.empty()) SecureZeroMemory(&respJson[0], respJson.size());
    return ok;
}

} // namespace ridgekey
