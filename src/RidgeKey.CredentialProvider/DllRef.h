#pragma once

#include <windows.h>

namespace ridgekey {

// Counts every live COM object, so DllCanUnloadNow never lets LogonUI unload code still in use.
extern LONG g_dllRefCount;

class DllRef {
public:
    DllRef() { InterlockedIncrement(&g_dllRefCount); }
    ~DllRef() { InterlockedDecrement(&g_dllRefCount); }
    DllRef(const DllRef&) = delete;
    DllRef& operator=(const DllRef&) = delete;
};

// Scoped CRITICAL_SECTION.
class Lock {
public:
    Lock() { InitializeCriticalSection(&_cs); }
    ~Lock() { DeleteCriticalSection(&_cs); }
    Lock(const Lock&) = delete;
    Lock& operator=(const Lock&) = delete;

    class Guard {
    public:
        explicit Guard(Lock& lock) : _lock(lock) { EnterCriticalSection(&_lock._cs); }
        ~Guard() { LeaveCriticalSection(&_lock._cs); }
        Guard(const Guard&) = delete;
        Guard& operator=(const Guard&) = delete;

    private:
        Lock& _lock;
    };

private:
    CRITICAL_SECTION _cs;
};

} // namespace ridgekey
