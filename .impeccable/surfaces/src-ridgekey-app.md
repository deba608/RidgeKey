---
version: 1
slug: "src-ridgekey-app"
primary_target: "src/RidgeKey.App"
related_targets: []
---

# Surface: RidgeKey app UI (lock overlay + enroll, verify, manage, settings dialogs)

Mode: Operate. Platform: native Windows desktop (WinForms, GDI+). Build path: code-led.
Audience/job: lock and unlock many times a day; enroll once; settings rarely. Public GitHub users must trust it.
Constraints: keep logo (cyan fingerprint on navy tile) and the emblem shape; keep all behavior, copy, escape hatches, and keyboard rules from docs/UI-GUIDE.md.

## Direction contract

THESIS: Unlocking reads like a railway station sign: one clear message on an enamel band, a signal lamp for state, a precise clock. Refuses the category default of a dark-navy HUD with neon glow.

OWN-WORLD: Graphite enamel ground (#15171A), raised panels (#1E2125), 1 px hairlines (#2E3338), off-white enamel (#F2F1EC) for the status band and primary text. Cyan (#22D3EE) only on the emblem and the one primary action. Signal aspects carry state: cyan proceed/normal, amber caution, red stop, green clear. Square-ish 4 px corners, no glow, no gradients. Segoe UI with tabular figures.

STORY: The user sees what the scanner wants right now, how many attempts remain, and the always-present way out; in dialogs, which step they are on and the one action.

FIRST VIEWPORT: Lock overlay on a strict centre axis: hairline header (emblem tile + RidgeKey left, lamp + LOCKED right), 120 px light tabular clock, muted date, emblem inside a lamp ring, an off-white enamel status band (pictogram plate, message, n/5 counter cell), caption, outlined "Use Windows lock" exit sign, Ctrl+Alt+Del note.

FORM: Station Enamel, candidate 6 of 7; seed:4103a6ac0c7e4988. Signature move: status as an enamel sign band whose ground is the signal aspect, with a wayfinding pictogram plate (fingerprint / ! / x / tick) and an n/N attempt counter cell. Not built: the "dim the rest while capturing" raise (dropped; no reliable capture-in-progress signal to drive it).

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance
