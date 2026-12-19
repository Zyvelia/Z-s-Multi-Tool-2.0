# Z SSH Manager 1.3.3

## Terminal compatibility
- Added separate primary and alternate terminal screen buffers for DEC private modes 47, 1047, 1048, and 1049.
- Preserves the primary screen contents and cursor state while a full-screen application uses the alternate screen, then restores it when the application exits.
- Added bounded fixed-screen scrolling while the alternate screen is active.
- Added bracketed-paste mode detection (DEC private mode 2004) and wraps clipboard paste with the expected start/end markers when the remote application requests it.
- Ignores OSC, DCS, PM, and APC control strings rather than leaking their payload into terminal output.
- Retains the existing VT cursor, erase, insert/delete, scrolling, and ANSI SGR support.

## Scope and limitations
This is an incremental VT compatibility layer, not a complete xterm implementation. Mouse reporting, sixel/graphics, full Unicode grapheme-width handling, terminal hyperlinks, and every terminal private mode are not implemented. Validate against real SSH servers and interactive programs on Windows before relying on it for production administration.
