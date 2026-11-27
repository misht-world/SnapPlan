# CLAUDE.md — EskizShot

Screen capture + annotation tool for Windows 11 (C#/.NET 10, WPF). Full spec: **SPEC.md** — read it before any work.

## Working rules
- **Discuss before coding.** At the start of each milestone, restate the scope, list open questions and proposed design decisions, and wait for my OK. Do not start the next milestone on your own.
- Work strictly **milestone by milestone** (SPEC §9). At the end of a milestone: build, run tests, give me a short manual test checklist, then stop.
- One milestone = one or several small commits. Commit messages in English, imperative mood. Do not push without asking.
- **No new NuGet dependencies** beyond those listed in SPEC §8 without asking.
- If the spec is unclear or seems wrong, ask — don't guess silently. Propose changes to SPEC.md as a diff and apply only after approval.

## Architecture rules
- `EskizShot.Core` must not reference WPF / System.Windows / System.Drawing. Pure model + geometry + commands.
- All geometry (Bezier through handle, revision cloud arcs, ANSI31 hatch, sketch jitter, hit-testing) lives in Core and is unit-tested.
- Rendering only through `IRenderer`. The WPF renderer must not contain geometry logic — this keeps a future EMF renderer (v2) cheap.
- Every user-visible change to the scene goes through a Command (undo/redo). No direct mutations from UI code.
- Halo (white outline) is a renderer-level pass per shape: Core gives the outline path, renderer strokes it wider in halo color right before the shape itself. Do not implement halo separately in each shape. Exception: text halo is built by the renderer from glyph outlines (Core cannot measure fonts; it uses `ITextMeasurer` implemented in App).
- Background dimming is a Scene property (undoable), applied to the base image before shapes.
- Sketch effect must be deterministic per shape (`seed` stored in the shape).
- Coordinates in the model: physical pixels of the captured monitor image.

## Code style
- C# 14, nullable enabled, warnings as errors in Core.
- English identifiers and code comments. UI is English only; UI strings kept in one place (`Strings` class in App).
- Keep user settings minimal: prefer sensible constants in code over new settings.
- Small classes; no god-objects in the overlay window — separate tool controllers (`ArrowTool`, `LeaderTool`, `CloudTool`, …) implementing a common `ITool` interface.

## Commands
```
dotnet build
dotnet test
dotnet run --project src/EskizShot.App
dotnet publish src/EskizShot.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

## Gotchas
- Plain Ctrl+W is NOT used as a global hotkey (steals tab-close from browsers). Default Ctrl+Shift+W, configurable.
- Per-Monitor V2 DPI awareness via app.manifest; one overlay window per monitor in v1.
- Clipboard: put both "PNG" format and Bitmap (CF_DIB); retry on clipboard-busy (OpenClipboard can fail transiently).
- Keep the overlay window pre-created and hidden for <200 ms show time.
