#pragma once

#include <windows.h>

// {48D1F75E-9B8F-4FBA-BEF3-982D357E6D38}
// Recorded in docs/DECISIONS.md (ADR-012).
static const CLSID CLSID_RidgeKeyProvider =
    { 0x48d1f75e, 0x9b8f, 0x4fba, { 0xbe, 0xf3, 0x98, 0x2d, 0x35, 0x7e, 0x6d, 0x38 } };

static constexpr wchar_t kRidgeKeyClsidString[] = L"{48D1F75E-9B8F-4FBA-BEF3-982D357E6D38}";
static constexpr wchar_t kRidgeKeyProviderName[] = L"RidgeKey";
static constexpr wchar_t kRidgeKeyVerifyPipe[] = L"\\\\.\\pipe\\RidgeKey.Verify";
static constexpr wchar_t kRidgeKeyLogDir[] = L"C:\\ProgramData\\RidgeKey\\logs";
static constexpr wchar_t kRidgeKeyLogFile[] = L"C:\\ProgramData\\RidgeKey\\logs\\cp.log";
