#include "RidgeKeyCredential.h"
#include "RidgeKeyProvider.h"
#include "Logger.h"

#include <shlwapi.h>
#include <ntsecapi.h>
#include <wincred.h>
#include <ntstatus.h>
#include <strsafe.h>

namespace ridgekey {

namespace {

// Helper to initialize a UNICODE_STRING pointing inside a contiguous buffer.
void CopyUnicodeString(BYTE* base, SIZE_T& offset, UNICODE_STRING& outUs, const std::wstring& src) {
    SIZE_T byteLen = src.size() * sizeof(wchar_t);
    outUs.Length = static_cast<USHORT>(byteLen);
    outUs.MaximumLength = static_cast<USHORT>(byteLen);
    if (byteLen > 0) {
        memcpy(base + offset, src.data(), byteLen);
        outUs.Buffer = reinterpret_cast<PWSTR>(base + offset);
        offset += byteLen;
    } else {
        outUs.Buffer = nullptr;
    }
}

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

RidgeKeyCredential::RidgeKeyCredential(
    RidgeKeyProvider* provider,
    CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus,
    const std::wstring& userSid,
    const std::wstring& qualifiedUserName)
    : _provider(provider), _cpus(cpus), _userSid(userSid), _qualifiedUserName(qualifiedUserName)
{
    InitializeCriticalSection(&_lock);
    if (_provider) _provider->AddRef();
}

RidgeKeyCredential::~RidgeKeyCredential() {
    _pending.Wipe();
    if (_events) {
        _events->Release();
        _events = nullptr;
    }
    if (_provider) {
        _provider->Release();
        _provider = nullptr;
    }
    DeleteCriticalSection(&_lock);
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
    EnterCriticalSection(&_lock);
    if (_events) _events->Release();
    _events = pcpce;
    if (_events) _events->AddRef();
    LeaveCriticalSection(&_lock);
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::UnAdvise() {
    EnterCriticalSection(&_lock);
    if (_events) {
        _events->Release();
        _events = nullptr;
    }
    LeaveCriticalSection(&_lock);
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::SetSelected(BOOL* pbAutoLogon) {
    if (pbAutoLogon) *pbAutoLogon = FALSE;
    StartVerifyThread();
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::SetDeselected() {
    PipeClient::SendCancel();
    EnterCriticalSection(&_lock);
    _pending.Wipe();
    _hasCredential = false;
    LeaveCriticalSection(&_lock);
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

    std::wstring value;
    switch (dwFieldID) {
    case FID_LARGE_TEXT:
        value = L"RidgeKey";
        break;
    case FID_STATUS_TEXT:
        EnterCriticalSection(&_lock);
        value = _statusText;
        LeaveCriticalSection(&_lock);
        break;
    case FID_SCAN_LINK:
        value = L"Scan fingerprint";
        break;
    default:
        return E_INVALIDARG;
    }

    return SHStrDupW(value.c_str(), ppsz);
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
    StartVerifyThread();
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

void RidgeKeyCredential::SetStatus(const std::wstring& status) {
    ICredentialProviderCredentialEvents* events = nullptr;
    EnterCriticalSection(&_lock);
    _statusText = status;
    events = _events;
    if (events) events->AddRef();
    LeaveCriticalSection(&_lock);

    if (events) {
        events->SetFieldString(this, FID_STATUS_TEXT, status.c_str());
        events->Release();
    }
}

void RidgeKeyCredential::StartVerifyThread() {
    EnterCriticalSection(&_lock);
    if (_verifying) {
        LeaveCriticalSection(&_lock);
        return;
    }
    _verifying = true;
    LeaveCriticalSection(&_lock);

    AddRef();
    HANDLE thread = CreateThread(nullptr, 0, VerifyThreadProc, this, 0, nullptr);
    if (thread) {
        CloseHandle(thread);
    } else {
        EnterCriticalSection(&_lock);
        _verifying = false;
        LeaveCriticalSection(&_lock);
        Release();
        SetStatus(L"Could not start verification.");
    }
}

DWORD WINAPI RidgeKeyCredential::VerifyThreadProc(LPVOID param) {
    auto* self = static_cast<RidgeKeyCredential*>(param);
    self->RunVerify();
    self->Release();
    return 0;
}

void RidgeKeyCredential::RunVerify() {
    SetStatus(L"Place your finger on the scanner...");
    LogLine("Credential: starting verify request.");

    VerifyResponse response;
    bool ok = PipeClient::SendVerify(_userSid, 10000, response);

    if (!ok) {
        LogLine("Credential: verify pipe unreachable.");
        SetStatus(L"RidgeKey service unavailable. Use your password.");
    } else if (response.result == "match" && !response.password.empty()) {
        LogLine("Credential: fingerprint match received.");
        EnterCriticalSection(&_lock);
        _pending.Wipe();
        _pending.result = response.result;
        _pending.domain = response.domain;
        _pending.user = response.user;
        _pending.password = response.password;
        _hasCredential = true;
        LeaveCriticalSection(&_lock);
        response.Wipe();

        SetStatus(L"Verified. Signing in...");
        if (_provider) {
            _provider->NotifyCredentialsChanged();
        }
    } else if (response.result == "nomatch") {
        SetStatus(L"Fingerprint not recognized. Try again.");
    } else if (response.result == "timeout") {
        SetStatus(L"Timed out. Click \"Scan fingerprint\" to retry.");
    } else if (response.result == "nodevice") {
        SetStatus(L"Scanner not connected. Use your password.");
    } else if (response.result == "locked_out") {
        SetStatus(L"Too many attempts. Use your password.");
    } else if (response.result == "needs_setup") {
        SetStatus(L"Run RidgeKey setup to re-enroll your password.");
    } else {
        SetStatus(L"Verification failed. Use your password.");
    }

    EnterCriticalSection(&_lock);
    _verifying = false;
    LeaveCriticalSection(&_lock);
}

HRESULT RidgeKeyCredential::PackCredential(
    const std::wstring& domain,
    const std::wstring& user,
    const std::wstring& password,
    CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION* pcpcs)
{
    if (!pcpcs) return E_POINTER;
    ZeroMemory(pcpcs, sizeof(*pcpcs));

    ULONG authPackage = 0;
    HRESULT hr = LookupNegotiatePackage(&authPackage);
    if (FAILED(hr)) return hr;

    SIZE_T structSize = sizeof(KERB_INTERACTIVE_UNLOCK_LOGON);
    SIZE_T strBytes = (domain.size() + user.size() + password.size()) * sizeof(wchar_t);
    SIZE_T totalSize = structSize + strBytes;

    BYTE* buf = static_cast<BYTE*>(CoTaskMemAlloc(totalSize));
    if (!buf) return E_OUTOFMEMORY;
    ZeroMemory(buf, totalSize);

    auto* kiul = reinterpret_cast<KERB_INTERACTIVE_UNLOCK_LOGON*>(buf);
    kiul->Logon.MessageType = (_cpus == CPUS_UNLOCK_WORKSTATION)
        ? KerbWorkstationUnlockLogon
        : KerbInteractiveLogon;

    SIZE_T offset = structSize;
    CopyUnicodeString(buf, offset, kiul->Logon.LogonDomainName, domain);
    CopyUnicodeString(buf, offset, kiul->Logon.UserName, user);
    CopyUnicodeString(buf, offset, kiul->Logon.Password, password);

    pcpcs->ulAuthenticationPackage = authPackage;
    pcpcs->clsidCredentialProvider = CLSID_RidgeKeyProvider;
    pcpcs->cbSerialization = static_cast<ULONG>(totalSize);
    pcpcs->rgbSerialization = buf;
    return S_OK;
}

IFACEMETHODIMP RidgeKeyCredential::GetSerialization(
    CREDENTIAL_PROVIDER_GET_SERIALIZATION_RESPONSE* pcpgsr,
    CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION* pcpcs,
    PWSTR* ppszOptionalStatusText,
    CREDENTIAL_PROVIDER_STATUS_ICON* pcpsiOptionalStatusIcon)
{
    if (!pcpgsr || !pcpcs) return E_POINTER;
    *pcpgsr = CPGSR_NO_CREDENTIAL_NOT_FINISHED;
    if (ppszOptionalStatusText) *ppszOptionalStatusText = nullptr;
    if (pcpsiOptionalStatusIcon) *pcpsiOptionalStatusIcon = CPSI_NONE;

    std::wstring domain, user, password;
    bool ready = false;
    EnterCriticalSection(&_lock);
    if (_hasCredential) {
        domain = _pending.domain;
        user = _pending.user;
        password = _pending.password;
        _pending.Wipe();
        _hasCredential = false;
        ready = true;
    }
    LeaveCriticalSection(&_lock);

    if (!ready) {
        return S_OK;
    }

    HRESULT hr = PackCredential(domain, user, password, pcpcs);
    if (!password.empty()) {
        SecureZeroMemory(&password[0], password.size() * sizeof(wchar_t));
    }

    if (SUCCEEDED(hr)) {
        *pcpgsr = CPGSR_RETURN_CREDENTIAL_FINISHED;
        LogLine("Credential: serialized for LogonUI.");
    } else {
        *pcpgsr = CPGSR_NO_CREDENTIAL_FINISHED;
        LogLine("Credential: serialization failed.");
    }
    return hr;
}

IFACEMETHODIMP RidgeKeyCredential::ReportResult(
    NTSTATUS ntsStatus,
    NTSTATUS,
    PWSTR* ppszOptionalStatusText,
    CREDENTIAL_PROVIDER_STATUS_ICON* pcpsiOptionalStatusIcon)
{
    if (ppszOptionalStatusText) *ppszOptionalStatusText = nullptr;
    if (pcpsiOptionalStatusIcon) *pcpsiOptionalStatusIcon = CPSI_NONE;

    if (ntsStatus == STATUS_LOGON_FAILURE) {
        LogLine("Credential: STATUS_LOGON_FAILURE received; sending invalidate.");
        PipeClient::SendInvalidate();
        SetStatus(L"Password changed. Run RidgeKey setup.");
        if (ppszOptionalStatusText) {
            SHStrDupW(L"Password changed. Use your Windows password and re-run RidgeKey setup.", ppszOptionalStatusText);
        }
        if (pcpsiOptionalStatusIcon) *pcpsiOptionalStatusIcon = CPSI_ERROR;
    }
    return S_OK;
}

} // namespace ridgekey
