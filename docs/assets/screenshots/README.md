# Screenshots

| File | View | What it shows |
|---|---|---|
| `sidemic-panel.png` | Main window, mix off | Routing, meters and the second-voice panel in the safe initial state. |

How it is made: `.\build.ps1 -Test` renders the real window's panel off-screen (`CapturePanel` in
`tests/Checks.cs`, WPF `RenderTargetBitmap`, 848×645) to `build/panel.png`; copy that file here. No screen capture,
no simulated input and no audio routing. The device names shown are whatever endpoints the machine reports, so check
them before committing. Captured 2026-12-17.
