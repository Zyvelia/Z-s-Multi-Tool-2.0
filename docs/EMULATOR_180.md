# Emulator 1.8.0 — Additional cartridge consoles

This source milestone expands the v1.7.0 embedded libretro host without changing the host application, SDK, or other modules. Six cores are listed. Import cartridge ROMs with **+ ROM files** or **+ Scan folder**, select a title, and press **Play game**. Approve installation of its default core if needed; after installation press Play again. No external emulator application is launched.

| Console | Extensions | Default core |
|---|---|---|
| GB/GBC/GBA | .gb/.gbc/.gba | mGBA (Gambatte / VBA-M alternatives unchanged) |
| NES | .nes | Nestopia |
| SNES | .sfc/.smc | Snes9x |
| Genesis / Mega Drive | .md/.gen/.smd | Genesis Plus GX |

A .md import requires the standard SEGA header at offset 0x100 so Markdown is not scanned as a game. Unusual headerless .md dumps may not be recognized. Ambiguous .bin files, archive formats, disk-based formats, Nintendo DS and additional Sega systems are intentionally excluded. Extension recognition is not a guarantee of ROM validity. Use your own lawfully obtained ROMs. No firmware, games, or native core binaries are distributed in this source archive.

New console artwork uses platform-specific Libretro thumbnail directories. Existing manual artwork is not replaced. New ROMs receive a platform-specific core ID; existing Game Boy core selections, save paths, favorites and playtime remain intact. Alternate core saves are isolated under `embedded-core-saves/<core ID>/<ROM SHA256>/`. Save states require the same ROM and exact core build. Battery imports require approval and compatible save data. Snapshot backups now accept `.zstate` as offered by the existing backup dialog.

## Controls

Input profiles now expose twelve RetroPad controls. Existing ten-control profiles are upgraded in memory, preserving the first ten bindings and leaving conflicting new controls unbound. The original file is not rewritten until the user saves profiles. New defaults: SNES X = keyboard C / Xbox X; SNES Y = keyboard V / Xbox Y. Genesis three-button mapping: RetroPad Y = Genesis A, RetroPad B = Genesis B, RetroPad A = Genesis C. On default keyboard this is V, Z, X respectively. Actual core mapping should be confirmed in Windows tests. Single-player digital input only; no six-button pad mode, multitap, light gun, mouse, or DS touchscreen is configured.

## Licensing and trust

Nestopia: GPLv2. Snes9x and Genesis Plus GX: non-commercial licenses, **personal/non-commercial use only** unless permission is obtained. Their download consent and engine labels explicitly identify those restrictions. Do not ship commercially with these cores without reviewing the applicable license and obtaining necessary permission or replacing them. Core downloads are official Libretro Windows x64 nightly ZIPs; SHA256 sidecars detect local changes, not publisher authenticity. Native code runs in-process. Review license and corresponding source obligations before redistribution (including earlier MPL/GPL cores). See:

- https://docs.libretro.com/library/nestopia/
- https://docs.libretro.com/library/snes9x/
- https://docs.libretro.com/library/genesis_plus_gx/
- https://docs.libretro.com/development/licenses/
- https://buildbot.libretro.com/nightly/windows/x86_64/latest/
- https://thumbnails.libretro.com/

## Windows validation (not performed here)

Build: `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build_ZMods.ps1 -Module emulator`.

```
dotnet run --project tests/EmulatorCoreTests
dotnet run --project tests/EmulatorArtworkTests
dotnet run --project tests/EmulatorInputTests
dotnet run --project tests/EmbeddedEmulatorCoreTests -- --catalog
dotnet run --project tests/EmbeddedEmulatorCoreTests -- "<installed nestopia DLL>" "<test NES ROM>" nestopia
dotnet run --project tests/EmbeddedEmulatorCoreTests -- "<installed snes9x DLL>" "<test SNES ROM>" snes9x
dotnet run --project tests/EmbeddedEmulatorCoreTests -- "<installed genesis_plus_gx DLL>" "<test Genesis ROM>" genesis_plus_gx
```

Native smoke tests require an installed trusted DLL and its `.sha256` sidecar; confirm rendering/audio, timing, input, save/load, rewind, artwork and battery persistence for each core. Test both PAL and NTSC where applicable. Verify all earlier GB/GBC/GBA engines again. The frontend still uses basic software frame rendering, fixed session audio timing, default core options and raw-pixel scaling, not console-specific aspect correction or advanced peripherals. Windows compilation and runtime gameplay remain unverified. Back up module data before upgrading. Discord integration remains the next major app-wide project after Emulator v2.0.0.
