#pragma once

#include <windows.h>
#include <credentialprovider.h>
#include <string>
#include "DllRef.h"
#include "EventHub.h"
#include "PipeClient.h"
#include "SecretString.h"

namespace ridgekey {

enum FieldId : DWORD {
    FID_TILE_IMAGE = 0,
    FID_LARGE_TEXT = 1,
    FID_STATUS_TEXT = 2,
    FID_SCAN_LINK = 3,
    FID_NUM_FIELDS = 4
};

class RidgeKeyCredential final : public ICredentialProviderCredential2 {
public:
    RidgeKeyCredential(
        EventHub* hub,
        CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus,
        const std::wstring& userSid);

    // True while a verified password is waiting for GetSerialization.
    bool IsReady();

    // Stops any scan and drops any held password. Does not block.
    void Abandon();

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
    void StartVerify();
    void VerifyLoop();
    void RunVerify();
    bool HandOver(VerifyResponse& response);
    void SetStatus(const wchar_t* status);

    static DWORD WINAPI VerifyThreadProc(LPVOID param);

    DllRef _dllRef;
    LONG _refCount = 1;
    EventHub* const _hub;
    const CREDENTIAL_PROVIDER_USAGE_SCENARIO _cpus;
    const std::wstring _userSid;
    HANDLE _cancelEvent;   // set: stop the current scan
    HANDLE _consumedEvent; // set: the pending password was used or dropped

    // Guarded by _lock.
    Lock _lock;
    ICredentialProviderCredentialEvents* _events = nullptr;
    std::wstring _statusText = L"Place your finger on the scanner";
    bool _workerRunning = false;
    bool _verifyWanted = false;
    bool _ready = false;
    bool _submitted = false;
    std::wstring _domain;
    std::wstring _user;
    SecretString _password;
};

// Packs an interactive logon for LSA. String "pointers" are byte offsets from the start of the
// buffer, because LogonUI hands the buffer on to another process. Free it with CoTaskMemFree.
HRESULT PackLogon(
    CREDENTIAL_PROVIDER_USAGE_SCENARIO cpus,
    const std::wstring& domain,
    const std::wstring& user,
    const SecretString& password,
    BYTE** ppBuffer,
    ULONG* pcbBuffer);

} // namespace ridgekey
