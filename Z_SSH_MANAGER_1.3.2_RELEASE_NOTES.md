# Z SSH Manager 1.3.2

## VT-style terminal rendering

- Replaced append-only ANSI output rendering with a terminal screen model.
- Added CSI cursor movement and positioning (`A`/`B`/`C`/`D`, `H`/`f`, `G`, `d`).
- Added display and line erase (`J`/`K`), character erase (`X`), character insert/delete (`@`/`P`), and line insert/delete (`L`/`M`).
- Added scroll up/down (`S`/`T`), saved/restored cursor (`s`/`u`, ESC 7/8), index/new-line controls, and reset handling.
- Preserved ANSI standard, bright, 256-color, RGB, and bold SGR rendering.
- Added bounded terminal scrollback to prevent unbounded document growth.
- Kept the interactive SSH PTY keyboard input, paste, interrupt, resize negotiation, host fingerprint verification, SFTP, server diagnostics, and port forwarding from 1.3.1.

## Limitations

This is a practical VT-style implementation, not a complete xterm emulator. Alternate-screen handling is only partially recognized; terminal mouse reporting, full Unicode cell-width handling, scroll-region margins, and every DEC private mode are not implemented. Interactive programs such as `nano` and `htop` should be tested against real SSH servers before treating them as fully supported.

## Validation

Static compatibility checks cover the module manifest, version, SSH integration, key handling, and terminal control paths. A Windows .NET 8 WPF build and live SSH terminal test are still required; this environment does not provide the Windows WPF build toolchain.
