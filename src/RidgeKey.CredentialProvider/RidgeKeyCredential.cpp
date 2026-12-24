#include "RidgeKeyCredential.h"
#include "guids.h"
#include "Logger.h"

#define SECURITY_WIN32
#include <shlwapi.h>
#include <ntsecapi.h>
#include <security.h>

#include <system_error>

namespace ridgekey {

namespace {

constexpr DWORD kVerifyTimeoutMs = 10000;
constexpr DWORD kHandOverTimeoutMs = 5000;   // how long a verified password may wait for LogonUI
constexpr DWORD kBusyRetryMs = 2000;         // another tile's scan may still be stopping
constexpr NTSTATUS kStatusLogonFailure = static_cast<NTSTATUS>(0xC000006DL); // STATUS_LOGON_FAILURE

HRESULT LookupNegotiatePackage(ULONG* outAuthPackage) {
    HANDLE hLsa = nullptr;
    NTSTATUS status = LsaConnectUntrusted(&hLsa);
    if (status < 0) return HRESULT_FROM_NT(status);

    LSA_STRING pkgName{};
    pkgName.Buffer = const_cast<PCHAR>(NEGOSSP_NAME_A);
    pkgName.Length = static_cast<USHORT>(strlen(NEGOSSP_NAME_A));
    pkgName.MaximumLength = pkgName.Length;

    status = LsaLookupAuthenticationPackage(hLsa, &pkgName, outAuthPackage);
    LsaDeregisterLogonProcess(hLsa);
    return (status < 0) ? HRESULT_FROM_NT(status) : S_OK;
}

} // namespace

HRESULT PackLogon(
    CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus,
    const std::wstring& domain,
    const std::wstring& user,
    const SecretString& password,
    BYTE** ppBuffer,
    ULONG* pcbBuffer)
{
    if (!ppBuffer || !pcbBuffer) return E_POINTER;
    *ppBuffer = nullptr;
    *pcbBuffer = 0;

    constexpr size_t kMaxChars = 1024; // well under the USHORT byte lengths of UNICODE_STRING
    if (user.empty() || user.size() > kMaxChars || domain.size() > kMaxChars) return E_INVALIDARG;

    size_t total = sizeof(KERB_INTERACTIVE_UNLOCK_LOGON) +
                   (domain.size() + user.size() + password.size()) * sizeof(wchar_t);
    auto* buffer = static_cast<BYTE*>(CoTaskMemAlloc(total));
    if (!buffer) return E_OUTOFMEMORY;
    ZeroMemory(buffer, total);

    auto* logon = reinterpret_cast<KERB_INTERACTIVE_UNLOCK_LOGON*>(buffer);
    logon->Logon.MessageType = cpus == CPUS_UNLOCK_WORKSTATION ? KerbWorkstationUnlockLogon : KerbInteractiveLogon;

    size_t offset = sizeof(KERB_INTERACTIVE_UNLOCK_LOGON);
    auto append = [&](UNICODE_STRING& target, const wchar_t* text, size_t chars) {
        size_t bytes = chars * sizeof(wchar_t);
        memcpy(buffer + offset, text, bytes);
        target.Length = static_cast<USHORT>(bytes);
        target.MaximumLength = static_cast<USHORT>(bytes);
        target.Buffer = reinterpret_cast<PWSTR>(offset);
        offset += bytes;
    };
    append(logon->Logon.LogonDomainName, domain.data(), domain.size());
    append(logon->Logon.UserName, user.data(), user.size());
    append(logon->Logon.Password, password.data(), password.size());

    *ppBuffer = buffer;
    *pcbBuffer = static_cast<ULONG>(total);
    return S_OK;
}

RidgeKeyCredential::RidgeKeyCredential(
    EventHub* hub,
    CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus,
    const std::wstring& userSid)
    : _hub(hub),
      _cpus(cpus),
      _userSid(userSid),
      _cancelEvent(CreateEventW(nullptr, TRUE, FALSE, nullptr)),
      _consumedEvent(CreateEventW(nullptr, TRUE, FALSE, nullptr))
{
    if (!_cancelEvent || !_consumedEvent) {
        if (_cancelEvent) CloseHandle(_cancelEvent);
        if (_consumedEvent) CloseHandle(_consumedEvent);
        throw std::system_error(static_cast<int>(GetLastError()), std::system_category());
    }
    _hub->AddRef();
}

RidgeKeyCredential::~RidgeKeyCredential() {
    if (_events) _events->Release();
    _hub->Release();
    CloseHandle(_cancelEvent);
    CloseHandle(_consumedEvent);
}

IFACEMETHODIMP RidgeKeyCredential::QueryInterface(REFIID riid, void** ppv) {
    if (!ppv) return E_POINTER;
    *ppv = nullptr;
    if (riid == IID_IUnknown ||
        riid == IID_ICredentialProviderCredential ||
        riid == IID_ICredentialProviderCredential2) {
        *ppv = static_cast<ICredentialProviderCredential2*>(this);
        AddRef();
        return S_OK;
    }
    return E_NOINTERFACE;
}

IFACEMETHODIMP_(ULONG) RidgeKeyCredential::AddRef() {
    return InterlockedIncrement(&_refCount);
}

IFACEMETHODIMP_(ULONG) RidgeKeyCredential::Release() {
    LONG ref = InterlockedDecrement(&_refCount);
    if (ref == 0) delete this;
    return ref;
}

IFACEMETHODIMP RidgeKeyCredential::Advise(ICredentialProviderCredentialEvents* pcpce) {
    ICredentialProviderCredentialEvents* old = nullptr;
    {
        Lock::Guard guard(_lock);
        old = _events;
        _events = pcpce;
        if (_events) _events->AddRef();
    }
    if (old) old->Release();
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::UnAdvise() {
    return Advise(nullptr);
}

bool RidgeKeyCredential::IsReady() {
    Lock::Guard guard(_lock);
    return _ready;
}

void RidgeKeyCredential::Abandon() {
    Lock::Guard guard(_lock);
    _verifyWanted = false;
    _ready = false;
    _password.Wipe();
    SetEvent(_cancelEvent);
    SetEvent(_consumedEvent);
}

IFACEMETHODIMP RidgeKeyCredential::SetSelected(BOOL* pbAutoLogon) {
    if (!pbAutoLogon) return E_POINTER;
    *pbAutoLogon = IsReady() ? TRUE : FALSE;
    if (!*pbAutoLogon) StartVerify();
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::SetDeselected() {
    // LogonUI also deselects the tile while it enumerates again after a match. The password must
    // survive that; kHandOverTimeoutMs bounds how long.
    if (!IsReady()) Abandon();
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::GetFieldState(
    DWORD dwFieldID,
    CREDENTIAL_PROVIDER_FIELD_STATE* pcpfs,
    CREDENTIAL_PROVIDER_FIELD_INTERACTIVE_STATE* pcpfis)
{
    if (!pcpfs || !pcpfis) return E_POINTER;
    *pcpfis = CPFIS_NONE;

    switch (dwFieldID) {
    case FID_TILE_IMAGE:
    case FID_LARGE_TEXT:
        *pcpfs = CPFS_DISPLAY_IN_BOTH;
        return S_OK;
    case FID_STATUS_TEXT:
    case FID_SCAN_LINK:
        *pcpfs = CPFS_DISPLAY_IN_SELECTED_TILE;
        return S_OK;
    default:
        return E_INVALIDARG;
    }
}

IFACEMETHODIMP RidgeKeyCredential::GetStringValue(DWORD dwFieldID, PWSTR* ppsz) {
    if (!ppsz) return E_POINTER;
    *ppsz = nullptr;

    switch (dwFieldID) {
    case FID_LARGE_TEXT:
        return SHStrDupW(L"RidgeKey", ppsz);
    case FID_STATUS_TEXT: {
        Lock::Guard guard(_lock);
        return SHStrDupW(_statusText.c_str(), ppsz);
    }
    case FID_SCAN_LINK:
        return SHStrDupW(L"Scan fingerprint", ppsz);
    default:
        return E_INVALIDARG;
    }
}

IFACEMETHODIMP RidgeKeyCredential::GetBitmapValue(DWORD dwFieldID, HBITMAP* phbmp) {
    if (!phbmp) return E_POINTER;
    *phbmp = nullptr;
    if (dwFieldID != FID_TILE_IMAGE) return E_INVALIDARG;
    return E_NOTIMPL; // LogonUI falls back to default tile image until bitmap resource is added.
}

IFACEMETHODIMP RidgeKeyCredential::GetCheckboxValue(DWORD, BOOL*, PWSTR*) { return E_NOTIMPL; }
IFACEMETHODIMP RidgeKeyCredential::GetSubmitButtonValue(DWORD, DWORD*) { return E_NOTIMPL; }
IFACEMETHODIMP RidgeKeyCredential::GetComboBoxValueCount(DWORD, DWORD*, DWORD*) { return E_NOTIMPL; }
IFACEMETHODIMP RidgeKeyCredential::GetComboBoxValueAt(DWORD, DWORD, PWSTR*) { return E_NOTIMPL; }
IFACEMETHODIMP RidgeKeyCredential::SetStringValue(DWORD, PCWSTR) { return E_NOTIMPL; }
IFACEMETHODIMP RidgeKeyCredential::SetCheckboxValue(DWORD, BOOL) { return E_NOTIMPL; }
IFACEMETHODIMP RidgeKeyCredential::SetComboBoxSelectedValue(DWORD, DWORD) { return E_NOTIMPL; }

IFACEMETHODIMP RidgeKeyCredential::CommandLinkClicked(DWORD dwFieldID) {
    if (dwFieldID != FID_SCAN_LINK) return E_INVALIDARG;
    StartVerify();
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::GetUserSid(PWSTR* ppszSid) {
    if (!ppszSid) return E_POINTER;
    if (_userSid.empty()) {
        *ppszSid = nullptr;
        return S_FALSE;
    }
    return SHStrDupW(_userSid.c_str(), ppszSid);
}

void RidgeKeyCredential::SetStatus(const wchar_t* status) {
    ICredentialProviderCredentialEvents* events = nullptr;
    {
        Lock::Guard guard(_lock);
        _statusText = status;
        events = _events;
        if (events) events->AddRef();
    }
    if (events) {
        events->SetFieldString(this, FID_STATUS_TEXT, status);
        events->Release();
    }
}

void RidgeKeyCredential::StartVerify() {
    {
        Lock::Guard guard(_lock);
        if (_ready) return;
        if (_workerRunning) {
            // A cancelled scan is still winding down: have the worker start again after it.
            if (WaitForSingleObject(_cancelEvent, 0) == WAIT_OBJECT_0) _verifyWanted = true;
            return;
        }
        _verifyWanted = true;
        _workerRunning = true;
    }

    // The thread holds a module reference as well, so its last instructions stay mapped.
    HMODULE self = nullptr;
    HANDLE thread = nullptr;
    AddRef();
    if (GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, reinterpret_cast<LPCWSTR>(&VerifyThreadProc), &self)) {
        thread = CreateThread(nullptr, 0, VerifyThreadProc, this, 0, nullptr);
    }
    if (thread) {
        CloseHandle(thread);
        return;
    }

    if (self) FreeLibrary(self);
    {
        Lock::Guard guard(_lock);
        _workerRunning = false;
        _verifyWanted = false;
    }
    SetStatus(L"Could not start the scan. Use your password.");
    Release();
}

DWORD WINAPI RidgeKeyCredential::VerifyThreadProc(LPVOID param) {
    HMODULE self = nullptr;
    GetModuleHandleExW(
        GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
        reinterpret_cast<LPCWSTR>(&VerifyThreadProc), &self);

    auto* credential = static_cast<RidgeKeyCredential*>(param);
    credential->VerifyLoop();
    credential->Release();
    FreeLibraryAndExitThread(self, 0);
    return 0;
}

void RidgeKeyCredential::VerifyLoop() {
    for (;;) {
        {
            Lock::Guard guard(_lock);
            if (!_verifyWanted) {
                _workerRunning = false;
                return;
            }
            _verifyWanted = false;
            ResetEvent(_cancelEvent);
        }
        try {
            RunVerify();
        } catch (...) {
            LogLine("Credential: verify failed with an exception.");
        }
    }
}

// Publishes a match and waits until LogonUI has taken it, so an unused password never lingers.
bool RidgeKeyCredential::HandOver(VerifyResponse& response) {
    {
        Lock::Guard guard(_lock);
        // Decided under the lock: a tile deselected during the scan must not sign in.
        if (WaitForSingleObject(_cancelEvent, 0) == WAIT_OBJECT_0) return true;
        _domain = response.domain;
        _user = response.user;
        _password.TakeFrom(response.password);
        _ready = true;
        ResetEvent(_consumedEvent);
    }

    if (_hub->CredentialsChanged() && WaitForSingleObject(_consumedEvent, kHandOverTimeoutMs) == WAIT_OBJECT_0) return true;

    Lock::Guard guard(_lock);
    if (!_ready) return true; // taken at the last moment
    _ready = false;
    _password.Wipe();
    return false;
}

void RidgeKeyCredential::RunVerify() {
    SetStatus(L"Place your finger on the scanner...");

    VerifyResponse response;
    PipeStatus status = PipeStatus::Unavailable;
    ULONGLONG retryUntil = GetTickCount64() + kBusyRetryMs;
    for (;;) {
        status = PipeClient::SendVerify(_userSid, kVerifyTimeoutMs, _cancelEvent, response);
        if (status != PipeStatus::Ok || response.result != "busy" || GetTickCount64() >= retryUntil) break;
        if (WaitForSingleObject(_cancelEvent, 200) == WAIT_OBJECT_0) return;
    }

    if (status == PipeStatus::Cancelled) return;
    if (status == PipeStatus::Untrusted) {
        SetStatus(L"RidgeKey service could not be verified. Use your password.");
    } else if (status == PipeStatus::Timeout) {
        LogLine("Credential: the service did not answer in time.");
        SetStatus(L"RidgeKey service did not respond. Use your password.");
    } else if (status != PipeStatus::Ok) {
        LogLine("Credential: the service is unavailable.");
        SetStatus(L"RidgeKey service unavailable. Use your password.");
    } else if (response.result == "match" && !response.user.empty() && !response.password.empty()) {
        LogLine("Credential: fingerprint matched.");
        SetStatus(L"Verified. Signing in...");
        if (!HandOver(response)) {
            LogLine("Credential: LogonUI did not request the credential.");
            SetStatus(L"Could not sign in. Click \"Scan fingerprint\" to retry.");
        }
    } else if (response.result == "nomatch") {
        SetStatus(L"Fingerprint not recognized. Click \"Scan fingerprint\" to retry.");
    } else if (response.result == "low_quality") {
        SetStatus(L"Fingerprint not clear. Click \"Scan fingerprint\" to retry.");
    } else if (response.result == "timeout" || response.result == "canceled") {
        SetStatus(L"No finger detected. Click \"Scan fingerprint\" to retry.");
    } else if (response.result == "busy") {
        SetStatus(L"Scanner in use. Click \"Scan fingerprint\" to retry.");
    } else if (response.result == "nodevice") {
        SetStatus(L"Scanner not connected. Use your password.");
    } else if (response.result == "locked_out") {
        int minutes = (response.retryAfterSeconds + 59) / 60;
        std::wstring text = L"Too many attempts. Use your password";
        if (minutes > 0) text += L", or try again in " + std::to_wstring(minutes) + L" min";
        SetStatus((text + L".").c_str());
    } else if (response.result == "needs_setup") {
        SetStatus(L"Fingerprint sign-in is not set up for this account. Use your password.");
    } else {
        SetStatus(L"Verification failed. Use your password.");
    }
}

IFACEMETHODIMP RidgeKeyCredential::GetSerialization(
    CREDENTIAL_PROVIDER_GET_SERIALIZATION_RESPONSE* pcpgsr,
    CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION* pcpcs,
    PWSTR* ppszOptionalStatusText,
    CREDENTIAL_PROVIDER_STATUS_ICON* pcpsiOptionalStatusIcon)
{
    if (!pcpgsr || !pcpcs) return E_POINTER;
    *pcpgsr = CPGSR_NO_CREDENTIAL_NOT_FINISHED;
    ZeroMemory(pcpcs, sizeof(*pcpcs));
    if (ppszOptionalStatusText) *ppszOptionalStatusText = nullptr;
    if (pcpsiOptionalStatusIcon) *pcpsiOptionalStatusIcon = CPSI_NONE;

    BYTE* buffer = nullptr;
    ULONG size = 0;
    HRESULT hr;
    {
        Lock::Guard guard(_lock);
        if (!_ready) return S_OK;
        hr = PackLogon(_cpus, _domain, _user, _password, &buffer, &size);
        _password.Wipe();
        _ready = false;
        _submitted = SUCCEEDED(hr);
        SetEvent(_consumedEvent);
    }

    ULONG package = 0;
    if (SUCCEEDED(hr)) hr = LookupNegotiatePackage(&package);
    if (FAILED(hr)) {
        if (buffer) {
            SecureZeroMemory(buffer, size);
            CoTaskMemFree(buffer);
        }
        LogLine("Credential: serialization failed.");
        return hr;
    }

    pcpcs->ulAuthenticationPackage = package;
    pcpcs->clsidCredentialProvider = CLSID_RidgeKeyProvider;
    pcpcs->cbSerialization = size;
    pcpcs->rgbSerialization = buffer;
    *pcpgsr = CPGSR_RETURN_CREDENTIAL_FINISHED;
    LogLine("Credential: serialized for LogonUI.");
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::ReportResult(
    NTSTATUS ntsStatus,
    NTSTATUS,
    PWSTR* ppszOptionalStatusText,
    CREDENTIAL_PROVIDER_STATUS_ICON* pcpsiOptionalStatusIcon) try
{
    if (ppszOptionalStatusText) *ppszOptionalStatusText = nullptr;
    if (pcpsiOptionalStatusIcon) *pcpsiOptionalStatusIcon = CPSI_NONE;

    bool submitted;
    {
        Lock::Guard guard(_lock);
        submitted = _submitted;
        _submitted = false;
    }
    if (!submitted || ntsStatus != kStatusLogonFailure) return S_OK;

    // Done here rather than on a thread, so the next scan cannot release the same wrong password.
    // The call has a short deadline.
    LogLine("Credential: Windows rejected the password; marking it stale.");
    if (PipeClient::SendInvalidate() != PipeStatus::Ok) LogLine("Credential: invalidate failed.");
    SetStatus(L"Windows did not accept the stored password. Use your password.");
    if (ppszOptionalStatusText) {
        SHStrDupW(L"Windows did not accept the stored password. Sign in with your password, then run RidgeKey setup again.", ppszOptionalStatusText);
    }
    if (pcpsiOptionalStatusIcon) *pcpsiOptionalStatusIcon = CPSI_ERROR;
    return S_OK;
} catch (...) {
    return S_OK;
}

} // namespace ridgekey
