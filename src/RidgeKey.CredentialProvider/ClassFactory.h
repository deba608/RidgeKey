#pragma once

#include <windows.h>
#include <unknwn.h>
#include "DllRef.h"
#include "RidgeKeyProvider.h"

namespace ridgekey {

class ClassFactory final : public IClassFactory {
public:
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        *ppv = nullptr;
        if (riid == IID_IUnknown || riid == IID_IClassFactory) {
            *ppv = static_cast<IClassFactory*>(this);
            AddRef();
            return S_OK;
        }
        return E_NOINTERFACE;
    }

    IFACEMETHODIMP_(ULONG) AddRef() override {
        return InterlockedIncrement(&_refCount);
    }

    IFACEMETHODIMP_(ULONG) Release() override {
        LONG ref = InterlockedDecrement(&_refCount);
        if (ref == 0) delete this;
        return ref;
    }

    IFACEMETHODIMP CreateInstance(IUnknown* pUnkOuter, REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        *ppv = nullptr;
        if (pUnkOuter != nullptr) return CLASS_E_NOAGGREGATION;

        try {
            auto* provider = new RidgeKeyProvider();
            HRESULT hr = provider->QueryInterface(riid, ppv);
            provider->Release();
            return hr;
        } catch (...) {
            return E_OUTOFMEMORY; // Never let a C++ exception reach LogonUI.
        }
    }

    IFACEMETHODIMP LockServer(BOOL fLock) override {
        if (fLock) InterlockedIncrement(&g_dllRefCount);
        else InterlockedDecrement(&g_dllRefCount);
        return S_OK;
    }

private:
    ~ClassFactory() = default;
    DllRef _dllRef;
    LONG _refCount = 1;
};

} // namespace ridgekey
