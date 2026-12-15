# CursorLock

CursorLock automatically detects which program has focus and confines the mouse cursor to the monitor containing that program. This is useful for multi-monitor setups where the mouse may otherwise leave a game running in fullscreen.

The Windows 11 support branch responds to foreground-window changes immediately, with a periodic fallback check. When the configured game loses focus (for example, with Alt+Tab), the cursor is released; when the game becomes the foreground window again, the cursor is confined to that monitor. F11 remains available as a manual lock/unlock override.

## Usage

1. Add the exact game window title to the list, or use **Find** to select its window.
2. Keep CursorLock running in the notification area.
3. When the configured game is in the foreground, the cursor is confined to that game's monitor.
4. Use Alt+Tab to switch away; the cursor is released automatically.
5. Press F11 to manually override automatic locking.

The cursor is confined to the full monitor bounds, not the game window bounds. This also supports portrait monitors and monitors positioned to the left or above the primary display.

## Development

The project is a Windows Forms application targeting .NET Framework 4.8. Build the solution with Visual Studio 2022 Build Tools and the .NET desktop build tools workload.

