# Product

<!-- impeccable:product-schema 1 -->

## Platform

windows

Native Windows desktop (WinForms, .NET Framework 4.8, x86, custom GDI+ drawing). None of
`web` / `ios` / `android` / `adaptive` applies; follow Windows desktop conventions.

## Users

The owner first (a single Windows laptop with a Mantra MFS100 USB scanner), and other people
who find the public GitHub repository and run it on their own machines. They lock and unlock
their laptop many times a day, enroll a finger once, and touch settings rarely.

## Product Purpose

RidgeKey unlocks a Windows laptop with a fingerprint on a Mantra MFS100 scanner. Phase 1 is a
tray app that shows a full-screen lock overlay on every monitor and closes it on a fingerprint
match. Phase 2 (planned) integrates with the real Windows sign-in via a Credential Provider.
Success: unlocking is faster than typing a password, and the user always knows what the
scanner is doing and how to get out safely.

## Positioning

Gives old, cheap, uncertified MFS100 scanners (L0, no Windows Hello driver) a working,
local-only unlock flow. No password is stored; templates stay DPAPI-encrypted on the machine.

## Operating Context

- Tray icon is the entry point: double-click locks, right-click menu for enroll, manage,
  settings, exit.
- Global hotkey (default `Ctrl+Alt+Shift+L`) locks.
- Lock overlay covers every monitor; the user places a finger on a USB scanner beside the
  laptop, often in a dim room or at a desk.
- Sensitive actions (exit, settings, manage, enrolling another finger) require a fingerprint
  match first.

## Capabilities and Constraints

- Up to 3 fingers, each 3 ISO template samples; MatchISO threshold and min quality settable.
- Failed-attempt limit falls back to the real Windows lock (`LockWorkStation`).
- `Use Windows lock`, `Win+L`, and `Ctrl+Alt+Del` are always available while locked.
- Scanner can be missing or disconnected at any time; UI must say so and recover.
- Rendering is WinForms + GDI+ only: no web view, no external UI libraries. Fonts limited to
  what ships with Windows.
- Full behavior and copy: `docs/UI-GUIDE.md`.

## Brand Commitments

- Name: RidgeKey.
- Logo: cyan fingerprint, a natural loop print with broken ridges, on a deep-navy rounded tile
  (`src/RidgeKey.App/Assets/ridgekey.ico`, `assets/ridgekey-logo.png`). Binding: keep the
  icon and the emblem shape. Palette and UI around it may change.
- Voice: plain, short, instructive status lines ("Place your finger on the scanner").

## Evidence on Hand

- Real hardware test notes: `docs/test-runs/2026-12-24-phase1.md`.
- No users, testimonials, or benchmarks exist; do not invent any.

## Product Principles

1. Fingerprint first: one obvious action per screen.
2. Status is always explicit, in text plus color, never color alone.
3. No dead ends while locked: a safe way out is always visible.
4. Safe by default: protected actions need a match; destructive actions confirm.
5. Quiet while idle: lives in the tray, speaks only when it matters.

## Accessibility & Inclusion

Status never relies on color alone. Keyboard escape hatches (`Esc`, `Enter`) on every dialog.
Text must stay legible on high-DPI and multi-monitor setups.
