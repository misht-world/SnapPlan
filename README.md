# SnapPlan

**Snap + plan:** a fast screen capture tool for Windows 11 with drafting-style markup — leaders, revision clouds, curved arrows, hatched areas — then **Ctrl+C** and paste anywhere, or **Save as** PNG.

Hotkey → select an area → add a few marks → Ctrl+C → paste into Word, Telegram, Outlook, Paint…

![The SnapPlan editor: floating toolbar, style panel for the selected revision cloud](docs/images/editor-light.png)

*The editor opens right over the area you selected: floating toolbar on top, style panel next to the selected mark, zoom and canvas background bottom left, Save as and Copy bottom right.*

![The editor in the dark theme with the dimension selected](docs/images/editor-dark.png)

*Dark theme (same as Windows, light or dark — your choice in Settings), the dimension selected: ticks, arrows or dots at its ends, text in a break of the line.*

### What gets copied

![Every mark and the line types](docs/images/marks.png)

*Curved arrow, leader, revision cloud, ANSI31 hatch, a turned rectangle with semi-transparent fill, an ellipse with a cloud edge, highlighted text and a dimension, then the line types: solid, dashed, dotted, dash-arrows and chevrons — exported exactly as Ctrl+C puts it on the clipboard.*

![The same marks in sketch mode](docs/images/sketch.png)

*The same marks in sketch mode.*

## Features

- **Instant capture.** Ctrl+Shift+W freezes the screen (every monitor, physical pixels, no blur at 125–175 % scaling).
- **Editor right where you selected.** The selection opens in a small editor window placed exactly over the original area; move it anywhere, it grows when your marks go past the edge.
- **Drafting marks** (AutoCAD-inspired):
  - curved **arrow** bent through its middle handle (filled, open or no head, one or both ends), drawn by a drag or two clicks;
  - **leader** with a dot or arrow and a text note that stays attached (first where it points, then where the text goes);
  - **outline** (add a vertex with the "+" handles, remove one with a double-click), **rectangle** (drag, or three clicks for a turned one) and **ellipse**, with semi-transparent fill or **ANSI31 hatch**;
  - lines solid, dashed, dotted, as dash-arrows –> –> or chevrons >>>; rectangles, ellipses and outlines can take a **revision-cloud edge** with equal outward arcs;
  - **highlighter**: a translucent freehand stroke under everything (Shift for a straight one);
  - **text** on a white plate or with an outline, aligned left, centre or right;
  - linear **dimension** (aligned, horizontal or vertical) with 45° ticks, filled or open arrows, or dots and your own text in a break of the line.
- **Readable on busy backgrounds:** white (or black) **halo** under every mark, **fade** the screenshot to make marks stand out.
- **Sketch mode:** a hand-drawn look that never jumps around.
- **Rotate** the picture by 90° or any angle — the marks turn with it, text stays level; crop the empty corners or keep them, and add a **north sign** that keeps pointing north.
- **Canvas grows** when marks go past the screenshot, filled with white, a dot grid, a line grid, light gray or dark. **Crop or extend** it with the handles in the middle of each side (double-click one to go back to automatic).
- Every action can be undone (Ctrl+Z / Ctrl+Y). Each kind of mark remembers its own style (colour, line, fonts, fill); new arrows repeat your last bend.
- Copies **PNG** and **DIB** to the clipboard, so modern and old apps both get the image.

## Install

Download `SnapPlan.exe` from [Releases](https://github.com/misht-world/SnapPlan/releases) and run it — it is a single self-contained file, nothing to install. SnapPlan lives in the tray; right-click the icon for **Settings…** (hotkey, start with Windows, reset styles), **Start with Windows** and **Exit**.

The exe is not code-signed yet, so Windows SmartScreen may say "unknown publisher": choose **More info → Run anyway**.

## Keys

| Key | Action |
|---|---|
| Ctrl+Shift+W | Capture (change it in Settings) |
| V | Select / move (picking it clears the selection) |
| A · L · F · T · R · E · D · M | Arrow · Leader · Outline · Text · Rectangle · Ellipse · Dimension · Highlighter |
| Right click | Close the outline being drawn; otherwise back to the last drawing tool |
| Shift | Square / circle / rectangular outline; 15° steps for arrows and the first side of a three-point rectangle |
| H | Halo on/off for the selection (or new marks) |
| B | Fade the screenshot |
| Del | Delete |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+D | Duplicate |
| Ctrl while dropping a drag | Drop a copy, keep the original |
| Arrows (+Shift) | Nudge 1 px (10 px) |
| Ctrl+wheel · Ctrl+0 | Zoom · actual size |
| Wheel · Shift+wheel · Space+drag | Scroll the canvas |
| Ctrl+C | Copy (the editor stays open); the **Copy** button copies and closes |
| Ctrl+S | Save as PNG (the editor stays open) |
| Esc | Cancel the current action, then close (asks if there are marks) |

Text: Enter = new line, Ctrl+Enter / Esc / click elsewhere = done, double-click to edit.

## Settings

Kept deliberately minimal: tray menu → **Settings…** lets you press a new capture hotkey, pick the theme (same as Windows, light or dark), start SnapPlan with Windows and reset remembered styles.

Screenshots are never written to disk: they live in memory while the editor is open and leave only through the clipboard. The editor's remembered choices are in `%APPDATA%\SnapPlan\settings.json`; logs (text only, kept 7 days) in `%LOCALAPPDATA%\SnapPlan\logs`.

## Build

Requires the .NET 10 SDK on Windows.

```
dotnet build
dotnet test
dotnet run --project src/SnapPlan.App
dotnet publish src/SnapPlan.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Releases are built by GitHub Actions when a `v*` tag is pushed. The README images are rendered by `dotnet run --project tools/SnapPlan.Samples` (no UI needed).

`SnapPlan.Core` (model, geometry, commands — no WPF) is fully unit-tested; `SnapPlan.App` is the WPF front end. See [SPEC.md](SPEC.md) (in Russian) for the full specification.

## License

[MIT](LICENSE)
