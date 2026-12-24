# RidgeKey Documentation

<p align="center">
  <img src="../assets/ridgekey-logo.png" alt="RidgeKey logo: cyan fingerprint on a deep navy rounded tile" width="96" height="96">
</p>

Planning and design documents for RidgeKey. Hardware facts, installed software and the SDK
surface live in [../PROJECT.md](../PROJECT.md); these documents build on it. The Phase 1
UI/UX guide — logo usage, design principles, screens, states, and copy — lives in
[UI-GUIDE.md](UI-GUIDE.md).

| Document | Purpose |
|---|---|
| [PLAN.md](PLAN.md) | Project plan: scope, milestones, work breakdown, schedule, definition of done |
| [REQUIREMENTS.md](REQUIREMENTS.md) | Functional and non-functional requirements with IDs |
| [UI-GUIDE.md](UI-GUIDE.md) | Phase 1 UI/UX: logo, principles, tray, overlay, dialogs, settings, messages |
| [PHASE1-DESIGN.md](PHASE1-DESIGN.md) | Design of RidgeKey Lock (tray app + lock overlay) |
| [PHASE2-DESIGN.md](PHASE2-DESIGN.md) | Design of Windows logon integration (service + credential provider) |
| [SECURITY.md](SECURITY.md) | Threat model, security controls, known limitations |
| [TEST-PLAN.md](TEST-PLAN.md) | Test strategy, test cases, acceptance criteria |
| [test-runs/2026-12-24-phase1.md](test-runs/2026-12-24-phase1.md) | Current Phase 1 pass/pending record (no biometric data) |
| [RECOVERY.md](RECOVERY.md) | Phase 2 uninstall and Safe Mode recovery |
| [RISKS.md](RISKS.md) | Risk register with mitigations |
| [DEV-SETUP.md](DEV-SETUP.md) | Developer environment setup and build/run steps |
| [DECISIONS.md](DECISIONS.md) | Architecture decision records (ADRs) and open questions |

## Reading order

1. `PLAN.md` for the big picture.
2. `REQUIREMENTS.md` for what must be built.
3. The phase design you are working on.
4. `SECURITY.md` before touching templates, credentials, or the logon path.
5. `TEST-PLAN.md` before declaring a milestone done.
