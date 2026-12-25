# HD2Call Project Rules

## UI Testing & Screenshot Capture Monitor Rule

- **Never open live test windows, preview windows, or screenshot captures on the user's primary monitor.**
- All live UI tests, preview window launches, backdrop windows, `Overlay.PresentAt` regions, and visual screenshot captures in this repository **MUST** be placed strictly on the **secondary monitor** (`System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s => !s.Primary)`).
- Always clamp/size temporary test and capture windows so they remain fully inside the secondary monitor's working area and never spill onto the primary monitor.
- If no secondary monitor is attached, fall back to off-screen coordinates (`WindowStartupLocation = WindowStartupLocation.Manual`, `Left = -8000`, `Top = -8000`, `ShowActivated = false`, `ShowInTaskbar = false`) with WPF visual rendering rather than displaying windows on the primary monitor.
- Keep `tests/Tests.cs` windows off-screen at `(-8000, -8000)` with `ShowActivated = false` and `ShowInTaskbar = false` (or on the secondary monitor when live presentation is required).
- Clean up any temporary capture executables/scripts outside `build/` and leave no lingering test `HD2Call` / `Tests` processes running. Do **not** terminate the user's installed `HD2Call.exe` in `%LocalAppData%\Programs\HD2Call\`.
