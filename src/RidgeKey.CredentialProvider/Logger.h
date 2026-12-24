#pragma once

#include <windows.h>
#include <stdio.h>
#include "guids.h"

namespace ridgekey {

// Best-effort append logger for LogonUI troubleshooting.
// NEVER pass passwords, templates, or raw pipe frames to LogLine.
inline void LogLine(const char* message) {
    if (!message) return;

    CreateDirectoryW(L"C:\\ProgramData\\RidgeKey", nullptr);
    CreateDirectoryW(kRidgeKeyLogDir, nullptr);

    HANDLE hFile = CreateFileW(
        kRidgeKeyLogFile,
        FILE_APPEND_DATA,
        FILE_SHARE_READ | FILE_SHARE_WRITE,
        nullptr,
        OPEN_ALWAYS,
        FILE_ATTRIBUTE_NORMAL,
        nullptr);
    if (hFile == INVALID_HANDLE_VALUE) return;

    SYSTEMTIME st{};
    GetLocalTime(&st);

    char buf[512];
    int len = _snprintf_s(
        buf, sizeof(buf), _TRUNCATE,
        "[%04u-%02u-%02u %02u:%02u:%02u.%03u] [PID %lu] %s\r\n",
        st.wYear, st.wMonth, st.wDay,
        st.wHour, st.wMinute, st.wSecond, st.wMilliseconds,
        GetCurrentProcessId(),
        message);

    if (len > 0) {
        DWORD written = 0;
        WriteFile(hFile, buf, static_cast<DWORD>(len), &written, nullptr);
    }

    CloseHandle(hFile);
}

} // namespace ridgekey
