# SnapPlan

**Snap + plan:** a fast screen capture tool for Windows 11 with drafting-style markup — leaders, revision clouds, curved arrows, hatched areas — then **Ctrl+C** and paste anywhere.

Hotkey → select an area → add a few marks → Ctrl+C → paste into Word, Telegram, Outlook, Paint…

<!-- Screenshots: docs/images/editor.png, docs/images/marks.png -->

## Features

- **Instant capture.** Ctrl+Shift+W freezes the screen (every monitor, physical pixels, no blur at 125–175 % scaling).
- **Editor right where you selected.** The selection opens in a small editor window placed exactly over the original area; move it anywhere, it grows when your marks go past the edge.
- **Drafting marks** (AutoCAD-inspired):
  - curved **arrow** bent through its middle handle (filled, open or no head, one or both ends);
  - **leader** with a dot or arrow and a text note that stays attached;
  - **revision cloud** with equal outward arcs;
  - **outline**, **rectangle** and **ellipse** with semi-transparent fill or **ANSI31 hatch**;
  - **text** on a white plate or with an outline.
- **Readable on busy backgrounds:** white (or black) **halo** under every mark, **fade** the screenshot to make marks stand out.
- **Sketch mode:** a hand-drawn look that never jumps around.
- **Canvas grows** when marks go past the screenshot, filled with white, a dot grid, a line grid, light gray or dark.
- Every action can be undone (Ctrl+Z / Ctrl+Y). Your last style, fonts and choices are remembered.
- Copies **PNG** and **DIB** to the clipboard, so modern and old apps both get the image.

## Install

Download `SnapPlan.exe` from [Releases](https://github.com/misht-world/SnapPlan/releases) and run it — it is a single self-contained file, nothing to install. SnapPlan lives in the tray; right-click the icon for **Start with Windows**, settings and Exit.

The exe is not code-signed yet, so Windows SmartScreen may say "unknown publisher": choose **More info → Run anyway**.

## Keys

| Key | Action |
|---|---|
| Ctrl+Shift+W | Capture (configurable in settings.json) |
| V | Select / move (picking it clears the selection) |
| A · L · C · F · T · R · E | Arrow · Leader · Cloud · Filled outline · Text · Rectangle · Ellipse |
| Shift | Square / circle / rectangular cloud and outline; 15° steps for arrows |
| H | Halo on/off for the selection (or new marks) |
| B | Fade the screenshot |
| Del | Delete |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+D | Duplicate |
| Arrows (+Shift) | Nudge 1 px (10 px) |
| Ctrl+wheel · Ctrl+0 | Zoom · actual size |
| Wheel · Shift+wheel · Space+drag | Scroll the canvas |
| Enter · Ctrl+C | Copy and close (Enter first closes an outline in progress) |
| Esc | Cancel the current action, then close (asks if there are marks) |

Text: Enter = new line, Ctrl+Enter / Esc / click elsewhere = done, double-click to edit.

## Settings

Kept deliberately minimal. `%APPDATA%\SnapPlan\settings.json` (tray menu → Open settings) holds the hotkey and the choices the editor remembers by itself. Logs: `%LOCALAPPDATA%\SnapPlan\logs`.

## Build

Requires the .NET 10 SDK on Windows.

```
dotnet build
dotnet test
dotnet run --project src/SnapPlan.App
dotnet publish src/SnapPlan.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Releases are built by GitHub Actions when a `v*` tag is pushed.

`SnapPlan.Core` (model, geometry, commands — no WPF) is fully unit-tested; `SnapPlan.App` is the WPF front end. See [SPEC.md](SPEC.md) (in Russian) for the full specification.

## License

[MIT](LICENSE)
