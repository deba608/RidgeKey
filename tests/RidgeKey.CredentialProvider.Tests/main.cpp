// Tests for the credential provider, with a fake LogonUI and a fake service in this process.
// Nothing is registered with Windows, and no real password or scanner is used.

#include <initguid.h>
#include <windows.h>
#include <credentialprovider.h>
#include <ntsecapi.h>

#include <atomic>
#include <cstdint>
#include <cstdio>
#include <functional>
#include <mutex>
#include <string>
#include <thread>
#include <vector>

#include "../../src/RidgeKey.CredentialProvider/DllRef.h"
#include "../../src/RidgeKey.CredentialProvider/PipeClient.h"
#include "../../src/RidgeKey.CredentialProvider/RidgeKeyProvider.h"
#include "../../src/RidgeKey.CredentialProvider/guids.h"

STDAPI DllCanUnloadNow();
STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, void** ppv);

using namespace ridgekey;

static int g_failures = 0;
#define CHECK(condition) \
    do { \
        if (!(condition)) { \
            g_failures++; \
            printf("  FAILED line %d: %s\n", __LINE__, #condition); \
        } \
    } while (0)

static bool WaitUntil(const std::function<bool()>& condition, DWORD ms = 3000) {
    ULONGLONG end = GetTickCount64() + ms;
    while (!condition()) {
        if (GetTickCount64() > end) return false;
        Sleep(5);
    }
    return true;
}

static const char kMatch[] = "{\"result\":\"match\",\"domain\":\"PC\",\"user\":\"alice\",\"password\":\"dummy-pw\"}";

// Serves the length-prefixed protocol. The reply function gets the request; "" means never answer.
class FakeService {
public:
    explicit FakeService(std::function<std::string(const std::string&)> reply) : _reply(std::move(reply)) {
        static int counter = 0;
        _name = L"\\\\.\\pipe\\RidgeKey.CpTest." + std::to_wstring(GetCurrentProcessId()) + L"." + std::to_wstring(counter++);
        Endpoint().pipeName = _name.c_str();
        Endpoint().isTrustedServer = [](ULONG pid) { return pid == GetCurrentProcessId(); };
        for (int i = 0; i < 4; i++) _threads.emplace_back([this] { Serve(); });
        WaitUntil([this] { return _listening == 4; });
    }
    ~FakeService() {
        _stop = true;
        for (auto& t : _threads) t.join();
    }
    int Count(const char* op) {
        std::lock_guard<std::mutex> guard(_mutex);
        int n = 0;
        for (auto& r : _requests) n += r.find(std::string("\"op\":\"") + op + "\"") != std::string::npos;
        return n;
    }
    std::string Request(size_t i) {
        std::lock_guard<std::mutex> guard(_mutex);
        return i < _requests.size() ? _requests[i] : "";
    }
    std::atomic<int> connections{0};
    std::atomic<int> impersonationLevel{-1};

private:
    bool Io(HANDLE pipe, bool write, void* data, DWORD length) {
        DWORD total = 0;
        while (total < length) {
            OVERLAPPED ov{};
            ov.hEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
            BYTE* p = static_cast<BYTE*>(data) + total;
            BOOL ok = write ? WriteFile(pipe, p, length - total, nullptr, &ov) : ReadFile(pipe, p, length - total, nullptr, &ov);
            DWORD moved = 0;
            if (ok || GetLastError() == ERROR_IO_PENDING) ok = Finish(pipe, ov, moved);
            CloseHandle(ov.hEvent);
            if (!ok || moved == 0) return false;
            total += moved;
        }
        return true;
    }
    bool Finish(HANDLE pipe, OVERLAPPED& ov, DWORD& moved) {
        while (WaitForSingleObject(ov.hEvent, 10) == WAIT_TIMEOUT) {
            if (_stop) CancelIoEx(pipe, &ov);
        }
        return GetOverlappedResult(pipe, &ov, &moved, TRUE);
    }
    void Serve() {
        HANDLE pipe = CreateNamedPipeW(_name.c_str(), PIPE_ACCESS_DUPLEX | FILE_FLAG_OVERLAPPED, PIPE_TYPE_BYTE, 4, 4096, 4096, 0, nullptr);
        _listening++;
        while (!_stop) {
            OVERLAPPED ov{};
            ov.hEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
            BOOL ok = ConnectNamedPipe(pipe, &ov);
            DWORD moved = 0;
            if (!ok && GetLastError() == ERROR_IO_PENDING) ok = Finish(pipe, ov, moved);
            else if (!ok) ok = GetLastError() == ERROR_PIPE_CONNECTED;
            CloseHandle(ov.hEvent);
            if (ok) {
                connections++;
                uint32_t length = 0;
                if (Io(pipe, false, &length, 4) && length <= 16384) {
                    std::string request(length, '\0');
                    if (Io(pipe, false, &request[0], length)) Answer(pipe, request);
                }
            }
            DisconnectNamedPipe(pipe);
        }
        CloseHandle(pipe);
    }
    void Answer(HANDLE pipe, const std::string& request) {
        if (ImpersonateNamedPipeClient(pipe)) {
            HANDLE token = nullptr;
            if (OpenThreadToken(GetCurrentThread(), TOKEN_QUERY, TRUE, &token)) {
                SECURITY_IMPERSONATION_LEVEL level{};
                DWORD size = 0;
                if (GetTokenInformation(token, TokenImpersonationLevel, &level, sizeof(level), &size)) impersonationLevel = level;
                CloseHandle(token);
            }
            RevertToSelf();
        }
        {
            std::lock_guard<std::mutex> guard(_mutex);
            _requests.push_back(request);
        }
        std::string body = _reply(request);
        uint32_t length = static_cast<uint32_t>(body.size());
        if (length != 0) {
            Io(pipe, true, &length, 4);
            Io(pipe, true, &body[0], length);
            FlushFileBuffers(pipe);
        }
        // Hold the connection until the client closes it, as the real service does.
        BYTE dummy;
        Io(pipe, false, &dummy, 1);
    }

    std::function<std::string(const std::string&)> _reply;
    std::wstring _name;
    std::vector<std::thread> _threads;
    std::vector<std::string> _requests;
    std::mutex _mutex;
    std::atomic<bool> _stop{false};
    std::atomic<int> _listening{0};
};

template <typename Interface>
struct StackCom : Interface {
    IFACEMETHODIMP QueryInterface(REFIID, void** ppv) override { *ppv = nullptr; return E_NOINTERFACE; }
    IFACEMETHODIMP_(ULONG) AddRef() override { return ++refs; }
    IFACEMETHODIMP_(ULONG) Release() override { return --refs; }
    std::atomic<ULONG> refs{1};
};

struct FakeEvents : StackCom<ICredentialProviderEvents> {
    IFACEMETHODIMP CredentialsChanged(UINT_PTR context) override {
        lastContext = context;
        changed++;
        return S_OK;
    }
    std::atomic<int> changed{0};
    std::atomic<UINT_PTR> lastContext{0};
};

struct FakeUser : StackCom<ICredentialProviderUser> {
    IFACEMETHODIMP GetSid(LPWSTR* out) override {
        *out = static_cast<LPWSTR>(CoTaskMemAlloc((sid.size() + 1) * sizeof(wchar_t)));
        wcscpy(*out, sid.c_str());
        return S_OK;
    }
    IFACEMETHODIMP GetProviderID(GUID*) override { return E_NOTIMPL; }
    IFACEMETHODIMP GetStringValue(REFPROPERTYKEY, LPWSTR*) override { return E_NOTIMPL; }
    IFACEMETHODIMP GetValue(REFPROPERTYKEY, PROPVARIANT*) override { return E_NOTIMPL; }
    std::wstring sid;
};

struct FakeUsers : StackCom<ICredentialProviderUserArray> {
    FakeUsers() { users[0].sid = L"S-1-5-21-1"; users[1].sid = L"S-1-5-21-2"; }
    IFACEMETHODIMP SetProviderFilter(REFGUID) override { return S_OK; }
    IFACEMETHODIMP GetAccountOptions(CREDENTIAL_PROVIDER_ACCOUNT_OPTIONS*) override { return E_NOTIMPL; }
    IFACEMETHODIMP GetCount(DWORD* count) override { *count = 2; return S_OK; }
    IFACEMETHODIMP GetAt(DWORD i, ICredentialProviderUser** out) override {
        *out = &users[i];
        users[i].AddRef();
        return S_OK;
    }
    FakeUser users[2];
};

// Drives the provider the way LogonUI does.
struct FakeLogonUi {
    explicit FakeLogonUi(CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus = CPUS_UNLOCK_WORKSTATION) {
        IClassFactory* factory = nullptr;
        CHECK(SUCCEEDED(DllGetClassObject(CLSID_RidgeKeyProvider, IID_IClassFactory, reinterpret_cast<void**>(&factory))));
        CHECK(SUCCEEDED(factory->CreateInstance(nullptr, IID_ICredentialProvider, reinterpret_cast<void**>(&provider))));
        factory->Release();
        CHECK(provider->SetUsageScenario(cpus, 0) == S_OK);
        SetUsers();
        CHECK(provider->Advise(&events, 77) == S_OK);
        Enumerate();
    }
    ~FakeLogonUi() { Close(); }
    void Close() {
        if (!provider) return;
        ReleaseTiles();
        provider->UnAdvise();
        provider->Release();
        provider = nullptr;
    }
    void SetUsers() {
        ICredentialProviderSetUserArray* set = nullptr;
        provider->QueryInterface(IID_ICredentialProviderSetUserArray, reinterpret_cast<void**>(&set));
        set->SetUserArray(&users);
        set->Release();
    }
    void ReleaseTiles() {
        for (auto* t : tiles) t->Release();
        tiles.clear();
    }
    void Enumerate() {
        ReleaseTiles();
        CHECK(provider->GetCredentialCount(&count, &defaultTile, &autoLogon) == S_OK);
        for (DWORD i = 0; i < count; i++) {
            ICredentialProviderCredential* tile = nullptr;
            CHECK(provider->GetCredentialAt(i, &tile) == S_OK);
            tiles.push_back(tile);
        }
    }
    BOOL Select(size_t i) {
        BOOL submit = FALSE;
        tiles[i]->SetSelected(&submit);
        return submit;
    }
    std::wstring Status(size_t i) {
        PWSTR text = nullptr;
        tiles[i]->GetStringValue(FID_STATUS_TEXT, &text);
        std::wstring s = text ? text : L"";
        CoTaskMemFree(text);
        return s;
    }
    CREDENTIAL_PROVIDER_GET_SERIALIZATION_RESPONSE Serialize(size_t i, CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION& out) {
        CREDENTIAL_PROVIDER_GET_SERIALIZATION_RESPONSE response{};
        PWSTR text = nullptr;
        CREDENTIAL_PROVIDER_STATUS_ICON icon{};
        CHECK(SUCCEEDED(tiles[i]->GetSerialization(&response, &out, &text, &icon)));
        return response;
    }

    FakeEvents events;
    FakeUsers users;
    ICredentialProvider* provider = nullptr;
    std::vector<ICredentialProviderCredential*> tiles;
    DWORD count = 0;
    DWORD defaultTile = 0;
    BOOL autoLogon = FALSE;
};

static std::wstring Unpack(const BYTE* buffer, ULONG size, const UNICODE_STRING& s) {
    size_t offset = reinterpret_cast<size_t>(s.Buffer);
    CHECK(offset >= sizeof(KERB_INTERACTIVE_UNLOCK_LOGON) && offset + s.Length <= size);
    if (offset + s.Length > size) return L"<out of range>";
    return std::wstring(reinterpret_cast<const wchar_t*>(buffer + offset), s.Length / sizeof(wchar_t));
}

static bool Parse(const std::string& json, VerifyResponse& out) {
    return ParseVerifyResponse(json.data(), json.size(), out);
}

static std::wstring Password(const VerifyResponse& r) {
    return std::wstring(r.password.data(), r.password.size());
}

static void ParsesResponses() {
    { VerifyResponse r; CHECK(Parse(kMatch, r) && r.result == "match" && r.domain == L"PC" && r.user == L"alice" && Password(r) == L"dummy-pw"); }
    { VerifyResponse r; CHECK(Parse("{\"result\":\"match\",\"password\":\"q\\\"\\\\\\/\\u00e9\\ud83d\\ude00\"}", r) && Password(r) == L"q\"\\/\u00e9\xD83D\xDE00"); }
    { VerifyResponse r; CHECK(Parse("{\"result\":\"match\",\"password\":\"\xC3\xA9\xF0\x9F\x98\x80\"}", r) && Password(r) == L"\u00e9\xD83D\xDE00"); }
    // A value that looks like a key must not be taken for one.
    { VerifyResponse r; CHECK(Parse("{\"domain\":\"password\",\"user\":\"bob\",\"password\":\"p\",\"result\":\"match\"}", r) && Password(r) == L"p" && r.user == L"bob" && r.domain == L"password"); }
    { VerifyResponse r; CHECK(Parse(" { \"fingers\" : [{\"id\":\"1\"},[]], \"x\":null, \"enrolled\":true, \"retryAfterSeconds\": 900, \"result\":\"locked_out\" } ", r) && r.retryAfterSeconds == 900); }
    const char* bad[] = { "", "{}", "[]", "{\"result\":\"ok\"", "{\"result\":\"ok\"}x", "{\"result\":ok}", "{\"result\":\"\\u12\"}",
                          "{\"result\":\"\\q\"}", "{\"result\":\"\xFF\"}", "{\"result\":\"ok\",}", "{\"message\":\"no result\"}" };
    for (const char* json : bad) { VerifyResponse r; CHECK(!Parse(json, r)); }
    { VerifyResponse r; CHECK(!Parse("{\"result\":\"match\",\"password\":\"" + std::string(SecretString::kCapacity + 1, 'a') + "\"}", r)); }
}

static void PacksOffsets() {
    for (auto cpus : { CPUS_LOGON, CPUS_UNLOCK_WORKSTATION }) {
        SecretString password;
        for (wchar_t c : std::wstring(L"dummy-pw")) password.Append(c);
        BYTE* buffer = nullptr;
        ULONG size = 0;
        CHECK(PackLogon(cpus, L"PC", L"alice", password, &buffer, &size) == S_OK);
        auto* logon = reinterpret_cast<KERB_INTERACTIVE_UNLOCK_LOGON*>(buffer);
        CHECK(logon->Logon.MessageType == (cpus == CPUS_LOGON ? KerbInteractiveLogon : KerbWorkstationUnlockLogon));
        CHECK(Unpack(buffer, size, logon->Logon.LogonDomainName) == L"PC");
        CHECK(Unpack(buffer, size, logon->Logon.UserName) == L"alice");
        CHECK(Unpack(buffer, size, logon->Logon.Password) == L"dummy-pw");
        CoTaskMemFree(buffer);
        CHECK(PackLogon(cpus, L"PC", std::wstring(40000, L'a'), password, &buffer, &size) == E_INVALIDARG);
    }
}

static void MatchSignsIn() {
    FakeService service([](const std::string&) { return std::string(kMatch); });
    FakeLogonUi ui;
    CHECK(ui.count == 2 && ui.defaultTile == CREDENTIAL_PROVIDER_NO_DEFAULT && !ui.autoLogon);
    CHECK(!ui.Select(1));
    CHECK(WaitUntil([&] { return ui.events.changed == 1; }));
    CHECK(ui.events.lastContext == 77);
    CHECK(service.Request(0) == "{\"op\":\"verify\",\"user\":\"S-1-5-21-2\",\"timeoutMs\":10000}");
    CHECK(service.impersonationLevel == SecurityIdentification);

    // LogonUI tears the tiles down and enumerates again; the match must survive that.
    ui.tiles[1]->SetDeselected();
    ui.tiles[1]->UnAdvise();
    ui.SetUsers();
    ui.Enumerate();
    CHECK(ui.defaultTile == 1 && ui.autoLogon);
    CHECK(ui.Select(1));

    CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION cs{};
    CHECK(ui.Serialize(1, cs) == CPGSR_RETURN_CREDENTIAL_FINISHED);
    CHECK(cs.clsidCredentialProvider == CLSID_RidgeKeyProvider);
    auto* logon = reinterpret_cast<KERB_INTERACTIVE_UNLOCK_LOGON*>(cs.rgbSerialization);
    CHECK(logon && Unpack(cs.rgbSerialization, cs.cbSerialization, logon->Logon.UserName) == L"alice");
    CHECK(logon && Unpack(cs.rgbSerialization, cs.cbSerialization, logon->Logon.Password) == L"dummy-pw");
    CoTaskMemFree(cs.rgbSerialization);

    // Used once only.
    CHECK(ui.Serialize(1, cs) == CPGSR_NO_CREDENTIAL_NOT_FINISHED && cs.rgbSerialization == nullptr);
    ui.Enumerate();
    CHECK(ui.defaultTile == CREDENTIAL_PROVIDER_NO_DEFAULT && !ui.autoLogon);
    CHECK(service.Count("verify") == 1);
}

static void RejectedPasswordIsInvalidated() {
    FakeService service([](const std::string& r) { return r.find("verify") != std::string::npos ? std::string(kMatch) : std::string("{\"result\":\"ok\"}"); });
    FakeLogonUi ui;
    const NTSTATUS logonFailure = static_cast<NTSTATUS>(0xC000006DL);
    PWSTR text = nullptr;
    CREDENTIAL_PROVIDER_STATUS_ICON icon{};
    ui.tiles[0]->ReportResult(logonFailure, 0, &text, &icon); // not our logon
    CHECK(service.Count("invalidate") == 0 && text == nullptr);

    for (NTSTATUS status : { static_cast<NTSTATUS>(0xC0000234L) /* account locked out */, logonFailure }) {
        int before = ui.events.changed;
        ui.Select(0);
        CHECK(WaitUntil([&] { return ui.events.changed > before; }));
        CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION cs{};
        CHECK(ui.Serialize(0, cs) == CPGSR_RETURN_CREDENTIAL_FINISHED);
        CoTaskMemFree(cs.rgbSerialization);
        ui.tiles[0]->ReportResult(status, 0, &text, &icon);
        CHECK(service.Count("invalidate") == (status == logonFailure ? 1 : 0));
        Sleep(50); // let the worker finish before the next scan
    }
    CHECK(text != nullptr && icon == CPSI_ERROR);
    CoTaskMemFree(text);
}

static void DeselectNeverBlocksAndStopsTheScan() {
    std::atomic<bool> release{false};
    FakeService service([&](const std::string& r) {
        if (r.find("cancel") != std::string::npos) return std::string("{\"result\":\"ok\"}");
        return release ? std::string(kMatch) : std::string();
    });
    FakeLogonUi ui;
    ui.Select(0);
    CHECK(WaitUntil([&] { return service.Count("verify") == 1; }));
    ULONGLONG start = GetTickCount64();
    ui.tiles[0]->SetDeselected();
    CHECK(GetTickCount64() - start < 100);
    release = true;
    ui.Select(0); // selected again while the old scan is still stopping
    CHECK(WaitUntil([&] { return service.Count("cancel") == 1 && service.Count("verify") == 2; }));
    CHECK(WaitUntil([&] { return ui.events.changed == 1; }));
}

static void UntrustedServerGetsNothing() {
    FakeService service([](const std::string&) { return std::string(kMatch); });
    Endpoint().isTrustedServer = IsRidgeKeyServiceProcess; // this process is not the service
    VerifyResponse r;
    CHECK(PipeClient::SendVerify(L"S-1-5-21-1", 1000, nullptr, r) == PipeStatus::Untrusted);
    CHECK(r.password.empty() && service.Count("verify") == 0);
}

static void ServiceProblemsFailCleanly() {
    {
        Endpoint().pipeName = L"\\\\.\\pipe\\RidgeKey.CpTest.Missing";
        VerifyResponse r;
        ULONGLONG start = GetTickCount64();
        CHECK(PipeClient::SendVerify(L"", 10000, nullptr, r) == PipeStatus::Unavailable);
        CHECK(GetTickCount64() - start < 500);
    }
    for (const char* reply : { "not json", "{\"result\":" }) {
        FakeService service([=](const std::string&) { return std::string(reply); });
        VerifyResponse r;
        CHECK(PipeClient::SendVerify(L"", 1000, nullptr, r) == PipeStatus::Unavailable);
    }
    struct { const char* reply; const wchar_t* text; } cases[] = {
        { "{\"result\":\"nomatch\"}", L"not recognized" },
        { "{\"result\":\"nodevice\"}", L"not connected" },
        { "{\"result\":\"needs_setup\"}", L"not set up" },
        { "{\"result\":\"locked_out\",\"retryAfterSeconds\":900}", L"15 min" },
        { "{\"result\":\"match\",\"user\":\"alice\"}", L"Verification failed" }, // match without a password
    };
    for (auto& c : cases) {
        FakeService service([&](const std::string&) { return std::string(c.reply); });
        FakeLogonUi ui;
        ui.Select(0);
        CHECK(WaitUntil([&] { return ui.Status(0).find(c.text) != std::wstring::npos; }));
        CHECK(ui.events.changed == 0);
    }
}

static void HungServiceTimesOut() {
    FakeService service([](const std::string&) { return std::string(); });
    VerifyResponse r;
    ULONGLONG start = GetTickCount64();
    CHECK(PipeClient::SendVerify(L"", 100, nullptr, r) == PipeStatus::Timeout);
    ULONGLONG took = GetTickCount64() - start;
    CHECK(took >= 5000 && took < 7500);
    CHECK(service.Count("cancel") == 1);
}

static void UnclaimedPasswordExpires() {
    FakeService service([](const std::string&) { return std::string(kMatch); });
    FakeLogonUi ui;
    ui.Select(0);
    CHECK(WaitUntil([&] { return ui.events.changed == 1; }));
    CHECK(WaitUntil([&] { return ui.Status(0).find(L"Could not sign in") != std::wstring::npos; }, 7000));
    CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION cs{};
    CHECK(ui.Serialize(0, cs) == CPGSR_NO_CREDENTIAL_NOT_FINISHED);
}

static void ObjectsAreCountedAndFreed() {
    CHECK(WaitUntil([] { return DllCanUnloadNow() == S_OK; }));
    FakeService service([](const std::string&) { return std::string(); });
    {
        FakeLogonUi ui;
        CHECK(DllCanUnloadNow() == S_FALSE);
        ui.Select(0);
        CHECK(WaitUntil([&] { return service.Count("verify") == 1; }));
        ui.Close(); // mid-scan: the worker keeps the DLL loaded until it has stopped
        CHECK(DllCanUnloadNow() == S_FALSE);
        CHECK(WaitUntil([] { return DllCanUnloadNow() == S_OK; }));
        CHECK(ui.events.refs == 1);
    }
}

static void OnlyLogonScenarios() {
    IClassFactory* factory = nullptr;
    ICredentialProvider* provider = nullptr;
    DllGetClassObject(CLSID_RidgeKeyProvider, IID_IClassFactory, reinterpret_cast<void**>(&factory));
    factory->CreateInstance(nullptr, IID_ICredentialProvider, reinterpret_cast<void**>(&provider));
    CHECK(provider->SetUsageScenario(CPUS_LOGON, 0) == S_OK);
    CHECK(provider->SetUsageScenario(CPUS_CREDUI, 0) == E_NOTIMPL);
    CHECK(provider->SetUsageScenario(CPUS_CHANGE_PASSWORD, 0) == E_NOTIMPL);
    provider->Release();
    factory->Release();
}

int main() {
    struct { const char* name; void (*run)(); } tests[] = {
        { "ParsesResponses", ParsesResponses },
        { "PacksOffsets", PacksOffsets },
        { "OnlyLogonScenarios", OnlyLogonScenarios },
        { "MatchSignsIn", MatchSignsIn },
        { "RejectedPasswordIsInvalidated", RejectedPasswordIsInvalidated },
        { "DeselectNeverBlocksAndStopsTheScan", DeselectNeverBlocksAndStopsTheScan },
        { "UntrustedServerGetsNothing", UntrustedServerGetsNothing },
        { "ServiceProblemsFailCleanly", ServiceProblemsFailCleanly },
        { "HungServiceTimesOut", HungServiceTimesOut },
        { "UnclaimedPasswordExpires", UnclaimedPasswordExpires },
        { "ObjectsAreCountedAndFreed", ObjectsAreCountedAndFreed },
    };
    int failed = 0;
    for (auto& test : tests) {
        g_failures = 0;
        printf("%s\n", test.name);
        fflush(stdout);
        test.run();
        failed += g_failures != 0;
    }
    int total = static_cast<int>(sizeof(tests) / sizeof(tests[0]));
    printf("%s: %d of %d passed\n", failed ? "FAILED" : "Passed", total - failed, total);
    return failed ? 1 : 0;
}
