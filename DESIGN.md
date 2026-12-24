---
name: RidgeKey
description: Fingerprint lock for Windows, drawn as a railway station enamel sign.
colors:
  graphite-ground: "#15171A"
  graphite-panel: "#1E2125"
  graphite-panel-hover: "#282C31"
  hairline: "#2E3338"
  hairline-strong: "#4A5158"
  enamel: "#F2F1EC"
  ink: "#15171A"
  text-primary: "#F2F1EC"
  text-muted: "#9BA1A8"
  text-faint: "#7C838A"
  signal-cyan: "#22D3EE"
  signal-cyan-hover: "#67E8F9"
  signal-cyan-pressed: "#16AAC0"
  logo-navy: "#0B1B33"
  aspect-caution: "#F5B301"
  aspect-stop: "#E5484D"
  aspect-stop-text: "#FF8A8C"
  aspect-clear: "#2FB36B"
typography:
  clock:
    fontFamily: "Segoe UI Light, Segoe UI, sans-serif"
    fontSize: "128px"
    fontWeight: 300
    lineHeight: 1
  status:
    fontFamily: "Segoe UI Semibold, Segoe UI, sans-serif"
    fontSize: "25px"
    fontWeight: 600
  headline:
    fontFamily: "Segoe UI Semibold, Segoe UI, sans-serif"
    fontSize: "16pt"
    fontWeight: 600
  title:
    fontFamily: "Segoe UI Semibold, Segoe UI, sans-serif"
    fontSize: "15pt"
    fontWeight: 600
  section:
    fontFamily: "Segoe UI Semibold, Segoe UI, sans-serif"
    fontSize: "10.5pt"
    fontWeight: 600
  body:
    fontFamily: "Segoe UI, sans-serif"
    fontSize: "10pt"
    fontWeight: 400
  body-small:
    fontFamily: "Segoe UI, sans-serif"
    fontSize: "9.75pt"
    fontWeight: 400
  caption:
    fontFamily: "Segoe UI, sans-serif"
    fontSize: "8.75pt"
    fontWeight: 400
  label:
    fontFamily: "Segoe UI Semibold, Segoe UI, sans-serif"
    fontSize: "10pt"
    fontWeight: 600
rounded:
  check: "3px"
  sign: "4px"
  logo-tile: "22%"
  lamp: "50%"
spacing:
  hairline: "1px"
  row-gap: "12px"
  band-gutter: "16px"
  dialog-edge: "28px"
  overlay-margin: "44px"
components:
  button-primary:
    backgroundColor: "{colors.signal-cyan}"
    textColor: "{colors.ink}"
    typography: "{typography.label}"
    rounded: "{rounded.sign}"
    height: "36px"
  button-primary-hover:
    backgroundColor: "{colors.signal-cyan-hover}"
  button-primary-pressed:
    backgroundColor: "{colors.signal-cyan-pressed}"
  button-secondary:
    backgroundColor: "{colors.graphite-ground}"
    textColor: "{colors.text-primary}"
    typography: "{typography.label}"
    rounded: "{rounded.sign}"
    height: "36px"
  button-secondary-hover:
    backgroundColor: "{colors.graphite-panel-hover}"
  button-danger:
    backgroundColor: "{colors.graphite-ground}"
    textColor: "{colors.aspect-stop-text}"
    rounded: "{rounded.sign}"
    height: "32px"
  status-band-proceed:
    backgroundColor: "{colors.enamel}"
    textColor: "{colors.ink}"
    typography: "{typography.status}"
    rounded: "{rounded.sign}"
    height: "74px"
  status-band-caution:
    backgroundColor: "{colors.aspect-caution}"
    textColor: "{colors.ink}"
  status-band-stop:
    backgroundColor: "{colors.aspect-stop}"
    textColor: "{colors.ink}"
  status-band-clear:
    backgroundColor: "{colors.aspect-clear}"
    textColor: "{colors.ink}"
  status-band-idle:
    backgroundColor: "{colors.graphite-panel}"
    textColor: "{colors.text-muted}"
  numeric-field:
    backgroundColor: "{colors.graphite-panel}"
    textColor: "{colors.text-primary}"
    typography: "{typography.body}"
    height: "28px"
  checkbox-checked:
    backgroundColor: "{colors.signal-cyan}"
    textColor: "{colors.ink}"
    rounded: "{rounded.check}"
    size: "16px"
  sample-cell-current:
    backgroundColor: "{colors.enamel}"
    textColor: "{colors.ink}"
    rounded: "{rounded.sign}"
    width: "64px"
---

# Design System: RidgeKey

## Overview

**Creative North Star: "Station Enamel"**

RidgeKey reads like a railway station sign. A graphite enamel ground carries one clear message on an enamel band, a signal lamp for state, and a precise clock. Everything is flat and drawn with 1 px hairlines; depth comes from tone, never from glow, gradient, or shadow. The system replaced a dark-navy HUD with neon cyan glow, and that look stays retired.

State is carried by signal aspects borrowed from railway signalling: cyan proceed, amber caution, red stop, green clear. Every aspect is paired with a drawn pictogram (fingerprint, exclamation, cross, tick, three dots), so state reads without colour. Cyan is not a decoration colour: it belongs to the emblem, the normal aspect, focus, and the one primary action on a surface.

Density is calm and centred. The lock overlay sits on a strict vertical axis; dialogs are fixed-size, left-aligned forms with a hairline footer rule above their actions. The existing RidgeKey logo (cyan fingerprint on a deep-navy rounded tile) is a binding brand asset and appears unchanged.

**Key Characteristics:**
- Graphite enamel ground, raised panels by tone only, 1 px hairlines for all structure.
- Status as an enamel sign band whose ground is the signal aspect.
- Square-ish 4 px corners on every plate, button, and band.
- Segoe UI throughout; Light only for the clock, Semibold for headings, status, and buttons.
- Native dark title bar (DWM) with a graphite caption and hairline border.

## Colors

A near-neutral graphite and off-white enamel palette, with one brand cyan and three signal aspects that appear only when state demands.

### Primary
- **Signal Cyan** (`signal-cyan`): the emblem's ridges, the proceed aspect lamp and pictogram, the focus ring, the checked checkbox, and the single primary button. Hover lifts to `signal-cyan-hover`; pressed sinks to `signal-cyan-pressed`.
- **Logo Navy** (`logo-navy`): the rounded tile behind the logo fingerprint, and nowhere else.

### Secondary (signal aspects)
- **Caution Amber** (`aspect-caution`): warnings such as a disconnected scanner or a weak read; band ground, lamp, ring.
- **Stop Red** (`aspect-stop`): failures and rejected matches; band ground, lamp, ring, and failed-sample outline. `aspect-stop-text` is its legible text form on graphite (danger button label).
- **Clear Green** (`aspect-clear`): success, unlock, completed samples.

### Neutral
- **Graphite Ground** (`graphite-ground`): every window background and the default canvas behind custom controls.
- **Graphite Panel** (`graphite-panel`): input fields, tray menu, idle status band, completed sample cells. `graphite-panel-hover` is the hover fill for secondary buttons and menu items.
- **Hairline** (`hairline`): rules, row dividers, idle band border, DWM window border, pressed fills. `hairline-strong` outlines secondary buttons, field frames, and the emblem's outer circle.
- **Enamel** (`enamel`): the proceed status band, the current enrollment sample cell, and primary text (`text-primary` shares the value).
- **Ink** (`ink`): text on enamel, cyan, and every aspect ground; the pictogram plate and lamp housing. Same value as the ground, by design.
- **Muted / Faint text** (`text-muted`, `text-faint`): secondary copy, dates, captions, help text; faint for the bottom note, disabled labels, and pending numerals.

### Named Rules
**The One Cyan Action Rule.** A surface has at most one cyan-filled button. Every other action is an outlined secondary sign; destructive actions are outlined in stop red.

**The Aspect-Is-State Rule.** Amber, red, and green appear only to report a live state, always with its pictogram. Never use them as decoration or to colour headings.

**The Ink-On-Enamel Rule.** Text set on any filled ground (enamel, cyan, amber, red, green) is ink, never white.

## Typography

**Display Font:** Segoe UI Light (clock only)
**Body Font:** Segoe UI, with Segoe UI Semibold for emphasis

**Character:** The native Windows face, set like signage: one light, oversized clock, semibold messages, plain regular body. Segoe UI's default figures are tabular, so the clock and n/N counters do not shift as digits change.

### Hierarchy
- **Clock** (Light 300, 128px at the 1440x900 reference, line-height 1): the lock overlay time only. Overlay sizes scale with `min(width/1440, height/900)`, floored at 0.55.
- **Status** (Semibold, 25px overlay / 11pt dialogs): first line of a status band; a following line drops to regular body (16px overlay / 9.75pt dialogs).
- **Headline** (Semibold, 16pt): the step headline under the emblem in Enroll and Verify.
- **Title** (Semibold, 15pt): top-left title of Settings and Manage.
- **Section** (Semibold, 10.5pt): Settings group heading, followed by a hairline that runs to the right edge.
- **Body** (Regular, 10pt / 9.75pt): field labels, instructions, subtitles in muted.
- **Caption** (Regular, 8.75-9pt): help text under a setting, sample captions, row metadata, in muted.
- **Label** (Semibold, 10pt): button text. The overlay uses 19px semibold for the wordmark and 12.5px semibold for the header state tag.

### Named Rules
**The One Light Weight Rule.** Segoe UI Light is reserved for the clock. Everything else is Regular or Semibold.

## Layout

The lock overlay is a full-screen, strict centre axis at a 1440x900 reference: a header row at a 44px margin (30px logo tile and wordmark left; lamp and state tag right) over a full-width hairline; then clock, muted date, the 200px emblem ring, the status band (fixed width 720px at reference, at most 90% of width; 74px tall for one line, growing into a reserved two-line slot so the caption below never moves; wrapped copy breaks after " — "), a muted caption, and the outlined exit button (232x46) 76px above the bottom, with the faint Ctrl+Alt+Del note beneath.

Dialogs are fixed-size forms with a 28px edge. Enroll (580x536) and Verify (560x448) are centred: 140px emblem ring at top, headline, muted instruction, then status content. Settings (560x656) and Manage (520x404) are left-aligned: title and muted subtitle top-left, grouped rows below, values right-aligned in a fixed column. Every dialog ends with a full-width hairline rule and a footer action row, primary action at the right.

Rhythm is loose and fixed rather than gridded: 12px between related items, 16px from the band's plate to its text, roughly 20-36px between groups.

## Elevation & Depth

Flat. There are no shadows, glows, or gradients anywhere. Depth is tonal: ground, then panel, then panel-hover, then the enamel band as the brightest plane. Separation is a 1 px hairline, never a drop shadow.

### Named Rules
**The No-Glow Rule.** Light is shown as a filled lamp or a 2 px ring in the aspect colour, never as a blur, halo, or bloom.

## Shapes

Square-ish 4px corners on every plate: buttons, status bands, pictogram plates, sample cells. Checkboxes use 3px. Circles are reserved for signal objects: lamps, the emblem ring (hairline outer circle plus a 2px aspect ring), and the header lamp dot. The logo tile is the one large-radius shape (22% of its width) and is a fixed brand asset. Strokes are round-capped and round-joined.

## Components

### Buttons (sign plates)
- **Shape:** gently squared (4px), 1px outline; 36-40px tall in dialogs, 46px on the overlay.
- **Primary:** cyan fill and border, ink Semibold label. Used once per surface (Save in Settings; the Enroll action once a sample set succeeds or fails).
- **Secondary:** ground fill, `hairline-strong` outline, enamel label; hover fills `graphite-panel-hover` and brightens the outline to muted; pressed fills hairline.
- **Danger:** ground fill, stop red outline at 59% opacity, `aspect-stop-text` label; hover and pressed darken toward a red-tinted graphite.
- **Focus:** a 2px cyan ring drawn 1px outside the plate (keyboard cues only); the plate insets by 3px to fit.
- **Disabled:** hairline outline, faint label; a disabled primary loses its cyan and fills hairline.

### Status Band (signature)
An enamel sign band whose ground is the aspect: enamel for proceed, amber caution, red stop, green clear; idle is a graphite panel with a hairline border and muted text. At the left, a square ink pictogram plate (up to 44px) carries a drawn symbol in the aspect colour (fingerprint in cyan for proceed). The first message line is Semibold; any second line is regular body. When the message ends in `(n/N)` or an attempt count is supplied, a counter cell sits at the right behind a translucent ink divider. Text is always ink on filled grounds.

### Emblem Ring
The RidgeKey fingerprint (five round-capped arcs plus a core ridge) inside a hairline-strong outer circle and a 2px ring, both ridges and ring in the current aspect colour. 200px on the overlay, 140px in dialogs, 40px as the row marker in Manage.

### Inputs / Fields
- **Numeric field:** borderless graphite panel field inside a 1px `hairline-strong` frame, 28px tall, value right-aligned; native spinner repainted as a hairline split with muted chevrons.
- **Dropdown:** graphite panel fill, enamel text, native control in its dark theme.
- **Checkbox:** 16px box, 3px corners, muted 1px outline; checked fills cyan with a 2px ink tick. Focus underlines the label in cyan.

### Sample Cells (Enroll)
Three 64px cells with 12px gaps. The current sample is an enamel plate with an ink numeral; completed cells are graphite panels with a green tick; a failed set outlines in red with a red cross; pending cells are hairline outlines with faint numerals.

### Lists (Manage)
Rows on the ground separated by bottom hairlines: 40px emblem ring, Semibold name, muted caption metadata, an outlined danger Remove button at the right. The empty state is muted body text.

### Tray Menu
Graphite panel drop-down, `hairline-strong` border, panel-hover selection, hairline separators, enamel item text, muted disabled items and arrows.

### Window Chrome
Native dark title bar via DWM, caption colour set to the ground, border set to hairline.

## Do's and Don'ts

### Do:
- **Do** report every state with both its aspect colour and its pictogram.
- **Do** keep text on any filled ground ink-coloured.
- **Do** use 1px hairlines (`hairline`) for every divider, rule, and outline at rest.
- **Do** end each dialog with a full-width hairline and a footer row, primary action rightmost.
- **Do** keep the logo as shipped: cyan fingerprint on the logo-navy rounded tile.

### Don't:
- **Don't** add glow, blur, gradients, or drop shadows; the neon-cyan HUD look is retired.
- **Don't** put more than one cyan-filled button on a surface.
- **Don't** use amber, red, or green for anything except live state.
- **Don't** use Segoe UI Light outside the clock.
- **Don't** round plates past 4px; circles are only for lamps and the emblem ring.
