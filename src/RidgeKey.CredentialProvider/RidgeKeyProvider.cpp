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

RidgeKeyProvider::RidgeKeyProvider() {
    InitializeCriticalSection(&_lock);
}

RidgeKeyProvider::~RidgeKeyProvider() {
    ClearCredential();
    if (_userArray) {
        _userArray->Release();
        _userArray = nullptr;
    }
    if (_events) {
        _events->Release();
        _events = nullptr;
    }
    DeleteCriticalSection(&_lock);
}

void RidgeKeyProvider::ClearCredential() {
    if (_credential) {
        _credential->Release();
        _credential = nullptr;
    }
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
        _cpus = cpus;
        LogLine("Provider: SetUsageScenario accepted.");
        return S_OK;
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
    EnterCriticalSection(&_lock);
    if (_events) _events->Release();
    _events = pcpe;
    if (_events) _events->AddRef();
    _adviseContext = upAdviseContext;
    LeaveCriticalSection(&_lock);
    return S_OK;
}

IFACEMETHODIMP RidgeKeyProvider::UnAdvise() {
    EnterCriticalSection(&_lock);
    if (_events) {
        _events->Release();
        _events = nullptr;
    }
    _adviseContext = 0;
    LeaveCriticalSection(&_lock);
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

IFACEMETHODIMP RidgeKeyProvider::SetUserArray(ICredentialProviderUserArray* users) {
    EnterCriticalSection(&_lock);
    if (_userArray) _userArray->Release();
    _userArray = users;
    if (_userArray) _userArray->AddRef();
    LeaveCriticalSection(&_lock);
    return S_OK;
}

IFACEMETHODIMP RidgeKeyProvider::GetCredentialCount(
    DWORD* pdwCount,
    DWORD* pdwDefault,
    BOOL* pbAutoLogonWithDefault)
{
    if (!pdwCount || !pdwDefault || !pbAutoLogonWithDefault) return E_POINTER;
    *pdwDefault = CREDENTIAL_PROVIDER_NO_DEFAULT;
    *pbAutoLogonWithDefault = FALSE;

    EnterCriticalSection(&_lock);
    if (!_credential) {
        std::wstring sid, qualifiedName;
        if (_userArray) {
            DWORD count = 0;
            if (SUCCEEDED(_userArray->GetCount(&count)) && count > 0) {
                ICredentialProviderUser* user = nullptr;
                if (SUCCEEDED(_userArray->GetAt(0, &user)) && user) {
                    PWSTR pSid = nullptr;
                    if (SUCCEEDED(user->GetSid(&pSid)) && pSid) {
                        sid = pSid;
                        CoTaskMemFree(pSid);
                    }
                    PWSTR pName = nullptr;
                    if (SUCCEEDED(user->GetStringValue(PKEY_Identity_QualifiedUserName, &pName)) && pName) {
                        qualifiedName = pName;
                        CoTaskMemFree(pName);
                    }
                    user->Release();
                }
            }
        }
        _credential = new RidgeKeyCredential(this, _cpus, sid, qualifiedName);
    }
    *pdwCount = 1;
    LeaveCriticalSection(&_lock);
    return S_OK;
}

IFACEMETHODIMP RidgeKeyProvider::GetCredentialAt(DWORD dwIndex, ICredentialProviderCredential** ppcpc) {
    if (!ppcpc) return E_POINTER;
    *ppcpc = nullptr;
    if (dwIndex != 0) return E_INVALIDARG;

    EnterCriticalSection(&_lock);
    if (!_credential) {
        LeaveCriticalSection(&_lock);
        return E_UNEXPECTED;
    }
    HRESULT hr = _credential->QueryInterface(IID_ICredentialProviderCredential, reinterpret_cast<void**>(ppcpc));
    LeaveCriticalSection(&_lock);
    return hr;
}

void RidgeKeyProvider::NotifyCredentialsChanged() {
    ICredentialProviderEvents* events = nullptr;
    UINT_PTR ctx = 0;
    EnterCriticalSection(&_lock);
    events = _events;
    if (events) events->AddRef();
    ctx = _adviseContext;
    LeaveCriticalSection(&_lock);

    if (events) {
        events->CredentialsChanged(ctx);
        events->Release();
    }
}

} // namespace ridgekey
