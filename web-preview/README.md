# RidgeKey browser preview

This standalone React prototype simulates the fingerprint unlock screen. It does not read biometrics, connect to the Windows desktop app, or change the computer’s lock state.

From this directory, run `pnpm install --frozen-lockfile` and `pnpm dev`. To verify the preview, run `pnpm exec tsc --noEmit` and `pnpm build`.

For the native RidgeKey app and its Windows requirements, see the [repository README](../README.md).
