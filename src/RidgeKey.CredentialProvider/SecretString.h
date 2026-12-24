#pragma once

#include <windows.h>
#include <string.h>

namespace ridgekey {

// Fixed buffer for the password. Never reallocates, so no stray copies are left on the heap,
// and it is zeroed on every hand-over and on destruction.
class SecretString {
public:
    static constexpr size_t kCapacity = 512;

    SecretString() = default;
    ~SecretString() { Wipe(); }
    SecretString(const SecretString&) = delete;
    SecretString& operator=(const SecretString&) = delete;

    bool Append(wchar_t c) {
        if (_length >= kCapacity) return false;
        _data[_length++] = c;
        return true;
    }

    // Takes the other string's content and wipes the source.
    void TakeFrom(SecretString& other) {
        if (this == &other) return;
        Wipe();
        memcpy(_data, other._data, other._length * sizeof(wchar_t));
        _length = other._length;
        other.Wipe();
    }

    void Wipe() {
        SecureZeroMemory(_data, sizeof(_data));
        _length = 0;
    }

    const wchar_t* data() const { return _data; }
    size_t size() const { return _length; }
    bool empty() const { return _length == 0; }

private:
    wchar_t _data[kCapacity] = {};
    size_t _length = 0;
};

} // namespace ridgekey
