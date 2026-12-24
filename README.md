# RidgeKey

**RidgeKey** — unlock your Windows laptop with a fingerprint on a **Mantra MFS100** scanner.

Full project details (hardware IDs, installed software, SDK surface, architecture, security
model, roadmap): [PROJECT.md](PROJECT.md).

Project plan and design docs: [docs/](docs/README.md) — plan, requirements, phase designs,
security model, test plan, risks, dev setup, decisions.

## Status

- [x] Project folder + git repo
- [ ] Phase 1: RidgeKey Lock app (tray icon + global hotkey, full-screen lock overlay, DPAPI-protected template) — implemented; hardware unlock testing pending
- [ ] Phase 2: Windows lock-screen integration (Credential Provider + local verification service)

## Target device

| Field | Value |
|---|---|
| Model | Mantra MFS100 |
| Hardware ID | `USB\VID_2C0F&PID_1005` |
| Driver | MFS100 2.2.5.18 (`MYUSB`) |
| SDK | `MANTRA.MFS100.dll` 9.0.2.5 (x86, .NET Framework 4.8) |
| RD Service | Mantra RD Service 1.0.8 (service `MantraAVDM`) |

## Notes

- Biometric templates and credentials are stored only on the local machine and are excluded from git.
- Windows lock-screen integration is opt-in; the normal password sign-in remains available as fallback.
