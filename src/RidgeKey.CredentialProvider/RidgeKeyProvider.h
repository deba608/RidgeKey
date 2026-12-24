#pragma once

#include <windows.h>
#include <credentialprovider.h>
#include <string>
#include <vector>
#include "DllRef.h"
#include "EventHub.h"
#include "RidgeKeyCredential.h"

namespace ridgekey {

// One tile per user that LogonUI lists. The service releases the password only for the user that
// ran setup; the other tiles say that setup is needed.
class RidgeKeyProvider final : public ICredentialProvider, public ICredentialProviderSetUserArray {
public:
    RidgeKeyProvider();

    // IUnknown
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override;
    IFACEMETHODIMP_(ULONG) AddRef() override;
    IFACEMETHODIMP_(ULONG) Release() override;

    // ICredentialProvider
    IFACEMETHODIMP SetUsageScenario(CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus, DWORD dwFlags) override;
    IFACEMETHODIMP SetSerialization(const CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION* pcpcs) override;
    IFACEMETHODIMP Advise(ICredentialProviderEvents* pcpe, UINT_PTR upAdviseContext) override;
    IFACEMETHODIMP UnAdvise() override;
    IFACEMETHODIMP GetFieldDescriptorCount(DWORD* pdwCount) override;
    IFACEMETHODIMP GetFieldDescriptorAt(DWORD dwIndex, CREDENTIAL_PROVIDER_FIELD_DESCRIPTOR** ppcpfd) override;
    IFACEMETHODIMP GetCredentialCount(DWORD* pdwCount, DWORD* pdwDefault, BOOL* pbAutoLogonWithDefault) override;
    IFACEMETHODIMP GetCredentialAt(DWORD dwIndex, ICredentialProviderCredential** ppcpc) override;

    // ICredentialProviderSetUserArray
    IFACEMETHODIMP SetUserArray(ICredentialProviderUserArray* users) override;

private:
    ~RidgeKeyProvider();
    void ClearCredentials();
    void RebuildCredentials();

    DllRef _dllRef;
    LONG _refCount = 1;
    Lock _lock;
    CREDENTIAL_PROVIDER_USAGE_SCENARIO _cpus = CPUS_INVALID;
    EventHub* _hub;
    std::vector<std::wstring> _userSids;
    bool _rebuild = true;
    std::vector<RidgeKeyCredential*> _credentials;
};

} // namespace ridgekey
