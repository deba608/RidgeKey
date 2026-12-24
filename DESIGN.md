---
name: RidgeKey
description: Fingerprint lock for Windows, drawn in the style of macOS system windows and its lock screen.
colors:
  window: "#F5F5F7"
  window-dark: "#1E1E20"
  titlebar: "#ECECEE"
  titlebar-dark: "#2A2A2D"
  group: "#FFFFFF"
  group-dark: "#2C2C2E"
  separator: "#E3E3E6"
  separator-dark: "#3A3A3D"
  control-border: "#C8C8CE"
  control-border-dark: "#505054"
  control-face: "#FFFFFF"
  control-face-dark: "#3E3E41"
  label: "#1D1D1F"
  label-dark: "#F5F5F7"
  secondary-label: "#6E6E73"
  secondary-label-dark: "#A1A1A6"
  tertiary-label: "#747479"
  tertiary-label-dark: "#8C8C92"
  accent: "#007AB2"
  accent-dark: "#2CC4E8"
  on-accent: "#FFFFFF"
  on-accent-dark: "#081626"
  red: "#D72D31"
  red-dark: "#FF5C5F"
  green: "#1E8C4D"
  green-dark: "#32D17A"
  orange: "#A86000"
  orange-dark: "#FFA733"
  toggle-off: "#DEDEE2"
  toggle-off-dark: "#48484A"
  brand-cyan: "#22D3EE"
  brand-navy: "#0B1B33"
  lock-ground-start: "#071426"
  lock-ground-end: "#0D2E45"
  lock-red: "#FF6B6E"
  lock-green: "#3DDC84"
  lock-amber: "#FFBD44"
typography:
  lock-clock:
    fontFamily: "Segoe UI Variable Display Semibold, Segoe UI Semibold, sans-serif"
    fontSize: "124px"
    fontWeight: 600
    lineHeight: 1
  lock-date:
    fontFamily: "Segoe UI Variable Display Semibold, Segoe UI Semibold, sans-serif"
    fontSize: "23px"
    fontWeight: 600
  heading:
    fontFamily: "Segoe UI Variable Display, Segoe UI, sans-serif"
    fontSize: "20px"
    fontWeight: 700
  window-title:
    fontFamily: "Segoe UI Variable Text Semibold, Segoe UI Semibold, sans-serif"
    fontSize: "13px"
    fontWeight: 600
  body:
    fontFamily: "Segoe UI Variable Text, Segoe UI, sans-serif"
    fontSize: "13px"
    fontWeight: 400
  caption:
    fontFamily: "Segoe UI Variable Text, Segoe UI, sans-serif"
    fontSize: "11.5px"
    fontWeight: 400
  section-label:
    fontFamily: "Segoe UI Variable Text Semibold, Segoe UI Semibold, sans-serif"
    fontSize: "12px"
    fontWeight: 600
rounded:
  window: "8px (Windows 11 DWM)"
  button: "6px"
  field: "6px"
  group: "10px"
  chip: "50%"
  app-icon: "22.5%"
spacing:
  titlebar: "32px"
  window-edge: "24px"
  group-row: "62px"
  toggle-row: "44px"
  footer: "64px"
components:
  button-default:
    backgroundColor: "{colors.accent}"
    textColor: "{colors.on-accent}"
    rounded: "{rounded.button}"
    height: "30px face, 36px with focus margin"
  button-regular:
    backgroundColor: "{colors.control-face}"
    borderColor: "{colors.control-border}"
    textColor: "{colors.label}"
    rounded: "{rounded.button}"
  button-destructive:
    backgroundColor: "{colors.control-face}"
    textColor: "{colors.red}"
  switch:
    width: "38px"
    height: "22px"
    on: "{colors.accent}"
    off: "{colors.toggle-off}"
  status-chip:
    background: "tone colour at 11% (light) / 18% (dark)"
    badge: "16px circle with tick, cross, ! or dot"
  sensor-ring:
    track: "{colors.separator}"
    arc: "tone colour, 4px"
---

# Design System: RidgeKey

## Overview

**Creative North Star: "Mac system window"**

RidgeKey looks like a small macOS utility. Dialogs are quiet grey windows with a traffic-light
title bar. Settings and lists sit in white grouped panels with hairline separators. One accent
colour marks the default action, progress and focus. The lock screen borrows the macOS lock
screen: a colour-wash wallpaper, a large clock, and a glass sensor disc with the user's name.

This direction replaced "Station Enamel" (graphite, enamel sign bands, signal-aspect colours).
That look is retired; do not mix its bands, lamps or sign plates back in.

The brand mark is binding: a cyan fingerprint (a natural loop print with broken ridges) on a navy
rounded square. It appears as the app
icon and in the Settings header. Inside the UI the fingerprint takes the current tone colour.

## Colors

Light and dark palettes follow the Windows app setting. The lock screen always uses its own
dark palette.

- **Accent** is RidgeKey cyan. In light mode it is darkened to `#007AB2` so labels and the
  white text on default buttons pass 4.5:1. Use it for the default button, progress, switches,
  the selected menu item and the focus halo, and nowhere else.
- **Red, green, orange** carry error, success and warning. They always appear with a drawn
  symbol (cross, tick, exclamation mark), never as colour alone.
- **Labels:** primary, secondary and tertiary text. Secondary is for helper text; tertiary
  for disabled text and footnotes.

## Typography

Segoe UI Variable on Windows 11 (Display cut for headings and the lock clock, Text cut for
everything else), Segoe UI on older systems. SF Pro is not available on Windows. Sizes are
pixels at 96 dpi, scaled by the system DPI.

## Layout

- Window content has 24 px side edges. A hairline separates the footer. Buttons sit at the
  right of the footer; the default button is rightmost. `Reset to Defaults` sits at the left.
- Settings groups are 472 px wide with a small grey section label above each group. A row has
  a title, an optional helper line, and its control at the right edge.
- The lock screen scales from a 1440×900 reference, with a 0.55× minimum. Height drives the size;
  width only limits it below 1000 px, so portrait monitors stay readable.

## Elevation & Depth

Windows get their shadow and rounded corners from Windows 11. Inside a window, depth comes from
the white group panel on the grey ground and a 1 px button shadow in light mode. On the lock
screen, glass is a translucent white fill with a white hairline; there is no real blur.

## Motion

One shared timer (`Animator`) drives every animation, with ease-out curves. When Windows
"Animation effects" is off, animations jump to their end state.

- Lock screen: entrance (clock settles, cluster rises, 0.9 s); waiting pulse rings (1.6 s
  loop); error shake with red tint and attempt-dot pop; success tick, then close after 0.5 s.
- Dialogs: progress arc fills (0.65 s); sample bar grows; status chip cross-fades its tint;
  the waiting badge breathes; the sensor ring shakes on error and pops a tick on success;
  switches slide (0.18 s).

## Components

- **MacWindow:** borderless form, 32 px title bar, red light closes (same as `Esc`), yellow
  and green shown disabled, drag the bar to move.
- **SignButton:** Primary = default (accent), Secondary = regular bezel, Danger = red label.
- **MacToggle:** switch; behaves as a check box for keyboard and screen readers.
- **StepperField:** rounded field hosting a `NumericUpDown` with drawn chevrons; accent ring
  when focused.
- **PopupButton:** current value with an accent chevron chip; opens a themed menu.
- **GroupPanel:** rounded inset list with separators.
- **StatusChip:** tinted capsule with a symbol badge; first line semibold, rest regular; a
  trailing `(n/N)` renders as `n of N`.
- **SensorRing / SampleDots:** enrollment and verification progress.
- **MacAlert:** confirmation or notice; buttons are verbs, Cancel is the Return key for deletions.
- **PlainLabel:** text without the native side padding, so headings and panels share one edge.
- **MacMenuRenderer:** tray and pop-up menus with a rounded accent highlight.

## Do's and Don'ts

### Do:
- Keep one default button per window.
- Pair every status colour with a symbol.
- Check text contrast in both palettes.

- Align button, switch and pop-up *faces* to the 24 px edge; their bounds add a 3 px focus margin.
- Clear `ControlStyles.Opaque` on every owner-drawn `Button` or `CheckBox`; otherwise stale pixels
  show around the rounded face.
- Mix colours for dimmed text (`UiTheme.Mix`); GDI text ignores alpha.

### Don't:
- Bring back enamel bands, signal lamps or the graphite ground.
- Use the accent for decoration.
- Add glass effects inside dialogs; glass belongs to the lock screen.
