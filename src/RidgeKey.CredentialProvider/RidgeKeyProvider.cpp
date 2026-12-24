#include "RidgeKeyProvider.h"
#include "guids.h"
#include "Logger.h"

#include <shlwapi.h>

namespace ridgekey {

namespace {

const CREDENTIAL_PROVIDER_FIELD_DESCRIPTOR kFieldDescriptors[FID_NUM_FIELDS] = {
    { FID_TILE_IMAGE,  CPFT_TILE_IMAGE,   const_cast<PWSTR>(L"Image"),            GUID_NULL },
    { FID_LARGE_TEXT,  CPFT_LARGE_TEXT,   const_cast<PWSTR>(L"RidgeKey"),         GUID_NULL },
    { FID_STATUS_TEXT, CPFT_SMALL_TEXT,   const_cast<PWSTR>(L"Status"),           GUID_NULL },
    { FID_SCAN_LINK,   CPFT_COMMAND_LINK, const_cast<PWSTR>(L"Scan fingerprint"), GUID_NULL },
};

HRESULT CopyFieldDescriptor(
    const CREDENTIAL_PROVIDER_FIELD_DESCRIPTOR& src,
    CREDENTIAL_PROVIDER_FIELD_DESCRIPTOR** ppDest)
{
    if (!ppDest) return E_POINTER;
    *ppDest = nullptr;

    auto* dest = static_cast<CREDENTIAL_PROVIDER_FIELD_DESCRIPTOR*>(
        CoTaskMemAlloc(sizeof(CREDENTIAL_PROVIDER_FIELD_DESCRIPTOR)));
    if (!dest) return E_OUTOFMEMORY;

    dest->dwFieldID = src.dwFieldID;
    dest->cpft = src.cpft;
    dest->guidFieldType = src.guidFieldType;
    dest->pszLabel = nullptr;

    if (src.pszLabel) {
        HRESULT hr = SHStrDupW(src.pszLabel, &dest->pszLabel);
        if (FAILED(hr)) {
            CoTaskMemFree(dest);
            return hr;
        }
    }

    *ppDest = dest;
    return S_OK;
}

} // namespace

RidgeKeyProvider::RidgeKeyProvider() : _hub(new EventHub()) {
}

RidgeKeyProvider::~RidgeKeyProvider() {
    ClearCredentials();
    _hub->Release();
}

void RidgeKeyProvider::ClearCredentials() {
    for (RidgeKeyCredential* credential : _credentials) {
        credential->Abandon();
        credential->Release();
    }
    _credentials.clear();
}

void RidgeKeyProvider::RebuildCredentials() {
    ClearCredentials();
    // With no user list (for example "Other user" only) one tile without a SID is offered.
    std::vector<std::wstring> sids = _userSids;
    if (sids.empty()) sids.emplace_back();
    _credentials.reserve(sids.size());
    for (const std::wstring& sid : sids) {
        _credentials.push_back(new RidgeKeyCredential(_hub, _cpus, sid));
    }
    _rebuild = false;
}

IFACEMETHODIMP RidgeKeyProvider::QueryInterface(REFIID riid, void** ppv) {
    if (!ppv) return E_POINTER;
    *ppv = nullptr;
    if (riid == IID_IUnknown || riid == IID_ICredentialProvider) {
        *ppv = static_cast<ICredentialProvider*>(this);
        AddRef();
        return S_OK;
    }
    if (riid == IID_ICredentialProviderSetUserArray) {
        *ppv = static_cast<ICredentialProviderSetUserArray*>(this);
        AddRef();
        return S_OK;
    }
    return E_NOINTERFACE;
}

IFACEMETHODIMP_(ULONG) RidgeKeyProvider::AddRef() {
    return InterlockedIncrement(&_refCount);
}

IFACEMETHODIMP_(ULONG) RidgeKeyProvider::Release() {
    LONG ref = InterlockedDecrement(&_refCount);
    if (ref == 0) delete this;
    return ref;
}

IFACEMETHODIMP RidgeKeyProvider::SetUsageScenario(CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus, DWORD) {
    switch (cpus) {
    case CPUS_LOGON:
    case CPUS_UNLOCK_WORKSTATION:
    {
        Lock::Guard guard(_lock);
        if (_cpus != cpus) _rebuild = true;
        _cpus = cpus;
        LogLine("Provider: SetUsageScenario accepted.");
        return S_OK;
    }
    case CPUS_CHANGE_PASSWORD:
    case CPUS_CREDUI:
    default:
        return E_NOTIMPL;
    }
}

IFACEMETHODIMP RidgeKeyProvider::SetSerialization(const CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION*) {
    return E_NOTIMPL;
}

IFACEMETHODIMP RidgeKeyProvider::Advise(ICredentialProviderEvents* pcpe, UINT_PTR upAdviseContext) {
    _hub->Set(pcpe, upAdviseContext);
    return S_OK;
}

IFACEMETHODIMP RidgeKeyProvider::UnAdvise() {
    _hub->Set(nullptr, 0);
    // LogonUI is done with this provider: stop scans and drop any password still held.
    Lock::Guard guard(_lock);
    for (RidgeKeyCredential* credential : _credentials) credential->Abandon();
    return S_OK;
}

IFACEMETHODIMP RidgeKeyProvider::GetFieldDescriptorCount(DWORD* pdwCount) {
    if (!pdwCount) return E_POINTER;
    *pdwCount = FID_NUM_FIELDS;
    return S_OK;
}

IFACEMETHODIMP RidgeKeyProvider::GetFieldDescriptorAt(
    DWORD dwIndex,
    CREDENTIAL_PROVIDER_FIELD_DESCRIPTOR** ppcpfd)
{
    if (dwIndex >= FID_NUM_FIELDS) return E_INVALIDARG;
    return CopyFieldDescriptor(kFieldDescriptors[dwIndex], ppcpfd);
}

IFACEMETHODIMP RidgeKeyProvider::SetUserArray(ICredentialProviderUserArray* users) try {
    std::vector<std::wstring> sids;
    DWORD count = 0;
    if (users && SUCCEEDED(users->GetCount(&count))) {
        for (DWORD i = 0; i < count; i++) {
            ICredentialProviderUser* user = nullptr;
            if (FAILED(users->GetAt(i, &user)) || !user) continue;
            PWSTR sid = nullptr;
            if (SUCCEEDED(user->GetSid(&sid)) && sid) {
                sids.emplace_back(sid);
                CoTaskMemFree(sid);
            }
            user->Release();
        }
    }

    // LogonUI repeats this call when it enumerates again after a match. Keep the same credentials
    // then, because one of them holds the password that is about to be submitted.
    Lock::Guard guard(_lock);
    if (sids != _userSids) {
        _userSids.swap(sids);
        _rebuild = true;
    }
    return S_OK;
} catch (...) {
    return E_OUTOFMEMORY;
}

IFACEMETHODIMP RidgeKeyProvider::GetCredentialCount(
    DWORD* pdwCount,
    DWORD* pdwDefault,
    BOOL* pbAutoLogonWithDefault) try
{
    if (!pdwCount || !pdwDefault || !pbAutoLogonWithDefault) return E_POINTER;
    *pdwCount = 0;
    *pdwDefault = CREDENTIAL_PROVIDER_NO_DEFAULT;
    *pbAutoLogonWithDefault = FALSE;

    Lock::Guard guard(_lock);
    if (_rebuild) RebuildCredentials();
    for (size_t i = 0; i < _credentials.size(); i++) {
        // A verified credential is the default and is submitted at once: LogonUI then calls
        // GetSerialization without the user having to press anything.
        if (_credentials[i]->IsReady()) {
            *pdwDefault = static_cast<DWORD>(i);
            *pbAutoLogonWithDefault = TRUE;
            break;
        }
    }
    *pdwCount = static_cast<DWORD>(_credentials.size());
    return S_OK;
} catch (...) {
    return E_OUTOFMEMORY;
}

IFACEMETHODIMP RidgeKeyProvider::GetCredentialAt(DWORD dwIndex, ICredentialProviderCredential** ppcpc) {
    if (!ppcpc) return E_POINTER;
    *ppcpc = nullptr;

    Lock::Guard guard(_lock);
    if (dwIndex >= _credentials.size()) return E_INVALIDARG;
    return _credentials[dwIndex]->QueryInterface(IID_ICredentialProviderCredential, reinterpret_cast<void**>(ppcpc));
}

} // namespace ridgekey
