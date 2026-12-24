#pragma once

#include <windows.h>
#include <credentialprovider.h>
#include <string>
#include "PipeClient.h"

namespace ridgekey {

enum FieldId : DWORD {
    FID_TILE_IMAGE = 0,
    FID_LARGE_TEXT = 1,
    FID_STATUS_TEXT = 2,
    FID_SCAN_LINK = 3,
    FID_NUM_FIELDS = 4
};

class RidgeKeyProvider;

class RidgeKeyCredential final : public ICredentialProviderCredential2 {
public:
    RidgeKeyCredential(
        RidgeKeyProvider* provider,
        CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus,
        const std::wstring& userSid,
        const std::wstring& qualifiedUserName);

    // IUnknown
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override;
    IFACEMETHODIMP_(ULONG) AddRef() override;
    IFACEMETHODIMP_(ULONG) Release() override;

    // ICredentialProviderCredential
    IFACEMETHODIMP Advise(ICredentialProviderCredentialEvents* pcpce) override;
    IFACEMETHODIMP UnAdvise() override;
    IFACEMETHODIMP SetSelected(BOOL* pbAutoLogon) override;
    IFACEMETHODIMP SetDeselected() override;
    IFACEMETHODIMP GetFieldState(DWORD dwFieldID, CREDENTIAL_PROVIDER_FIELD_STATE* pcpfs, CREDENTIAL_PROVIDER_FIELD_INTERACTIVE_STATE* pcpfis) override;
    IFACEMETHODIMP GetStringValue(DWORD dwFieldID, PWSTR* ppsz) override;
    IFACEMETHODIMP GetBitmapValue(DWORD dwFieldID, HBITMAP* phbmp) override;
    IFACEMETHODIMP GetCheckboxValue(DWORD dwFieldID, BOOL* pbChecked, PWSTR* ppszLabel) override;
    IFACEMETHODIMP GetSubmitButtonValue(DWORD dwFieldID, DWORD* pdwAdjacentTo) override;
    IFACEMETHODIMP GetComboBoxValueCount(DWORD dwFieldID, DWORD* pcItems, DWORD* pdwSelectedItem) override;
    IFACEMETHODIMP GetComboBoxValueAt(DWORD dwFieldID, DWORD dwItem, PWSTR* ppszItem) override;
    IFACEMETHODIMP SetStringValue(DWORD dwFieldID, PCWSTR psz) override;
    IFACEMETHODIMP SetCheckboxValue(DWORD dwFieldID, BOOL bChecked) override;
    IFACEMETHODIMP SetComboBoxSelectedValue(DWORD dwFieldID, DWORD dwSelectedItem) override;
    IFACEMETHODIMP CommandLinkClicked(DWORD dwFieldID) override;
    IFACEMETHODIMP GetSerialization(CREDENTIAL_PROVIDER_GET_SERIALIZATION_RESPONSE* pcpgsr, CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION* pcpcs, PWSTR* ppszOptionalStatusText, CREDENTIAL_PROVIDER_STATUS_ICON* pcpsiOptionalStatusIcon) override;
    IFACEMETHODIMP ReportResult(NTSTATUS ntsStatus, NTSTATUS ntsSubstatus, PWSTR* ppszOptionalStatusText, CREDENTIAL_PROVIDER_STATUS_ICON* pcpsiOptionalStatusIcon) override;

    // ICredentialProviderCredential2
    IFACEMETHODIMP GetUserSid(PWSTR* ppszSid) override;

private:
    ~RidgeKeyCredential();
    void StartVerifyThread();
    void RunVerify();
    void SetStatus(const std::wstring& status);
    HRESULT PackCredential(
        const std::wstring& domain,
        const std::wstring& user,
        const std::wstring& password,
        CREDENTIAL_PROVIDER_CREDENTIAL_SERIALIZATION* pcpcs);

    static DWORD WINAPI VerifyThreadProc(LPVOID param);

    LONG _refCount = 1;
    CRITICAL_SECTION _lock{};
    RidgeKeyProvider* _provider = nullptr;
    CREDENTIAL_PROVIDER_USAGE_SCENARIO _cpus;
    ICredentialProviderCredentialEvents* _events = nullptr;

    std::wstring _userSid;
    std::wstring _qualifiedUserName;
    std::wstring _statusText = L"Place your finger on the scanner";

    bool _verifying = false;
    bool _hasCredential = false;
    VerifyResponse _pending;
};

} // namespace ridgekey
