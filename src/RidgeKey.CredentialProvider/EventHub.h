#pragma once

#include <windows.h>
#include <credentialprovider.h>
#include "DllRef.h"

namespace ridgekey {

// Holds LogonUI's provider events. Credentials keep the hub, not the provider, alive, so there is
// no provider <-> credential reference cycle.
class EventHub {
public:
    void AddRef() { InterlockedIncrement(&_refCount); }
    void Release() {
        if (InterlockedDecrement(&_refCount) == 0) delete this;
    }

    void Set(ICredentialProviderEvents* events, UINT_PTR context) {
        ICredentialProviderEvents* old = nullptr;
        {
            Lock::Guard guard(_lock);
            old = _events;
            _events = events;
            if (_events) _events->AddRef();
            _context = context;
        }
        if (old) old->Release();
    }

    // Asks LogonUI to enumerate the credentials again. Returns false if nobody is listening.
    bool CredentialsChanged() {
        ICredentialProviderEvents* events = nullptr;
        UINT_PTR context = 0;
        {
            Lock::Guard guard(_lock);
            events = _events;
            if (events) events->AddRef();
            context = _context;
        }
        if (!events) return false;
        HRESULT hr = events->CredentialsChanged(context);
        events->Release();
        return SUCCEEDED(hr);
    }

private:
    ~EventHub() {
        if (_events) _events->Release();
    }

    DllRef _dllRef;
    Lock _lock;
    LONG _refCount = 1;
    ICredentialProviderEvents* _events = nullptr;
    UINT_PTR _context = 0;
};

} // namespace ridgekey
