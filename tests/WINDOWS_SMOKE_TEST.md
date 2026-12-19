# Windows smoke tests (not run in Linux)

1. Run ZMT.bat (option 1) with .NET 8 SDK. Verify startup and six sample cards; search, category, favorites and grid/list.
2. Hover all cards and resize/maximize/restore repeatedly; verify no unexpected exit, clipped labels or layout loops.
3. In Theme Studio try all four card styles and unified colors; change accent and verify preview/card colors update.
4. Toggle waves, artwork, glass, glow, ambient and motion; compare compact/normal/spacious; toggle banner size and media dock. Verify CPU/RAM meters remain visible.
5. Choose a valid PNG/JPEG wallpaper; switch to solid and gradient. Restart with wallpaper selected; verify persistence. Try an invalid file and confirm graceful error.
6. Open marketplace and import previous index; verify entries remain read-only. Restart and confirm cached index and preferences.
7. Run ZMT.bat (option 8); confirm decorative artwork, motion and wallpaper are bypassed, then normal launch restores preferences. Check diagnostic logs.
