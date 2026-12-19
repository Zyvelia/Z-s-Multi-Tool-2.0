# Emulator 1.1.0 / ZMT 5.5.3

The module remains a local ROM catalog and external mGBA launcher. No embedded emulator or ROM download. Existing library JSON, game statistics, selected trusted engine, remote API, and backups stay compatible.

- Compact library with list and cover grid, 48 items per page, platform/favorite/recent filters, search delay 180 ms, local cover thumbnails (96-entry session cache, refreshed when setting a cover), title tooltips and empty/search-result states.
- Move secondary game actions to a menu and right-click; select clicked game before actions. Enter/double-click launch only a registered ROM. No background double-click launch. Page controls disabled when unavailable. Scan cancel hidden when idle; cancellation checked before applying scan results.
- Separate engine settings dialog with executable picker, explicit trust confirmation, official download link and launch of mGBA without ROM for settings. mGBA handles its own controller, display scaling, save states and screenshots. UI does not implement a new emulator viewport.
- Relink a missing ROM to an existing same-platform file, rejecting duplicates and requiring confirmation. Original title, cover, favorites and playtime retained. Does not compare ROM content or move saves; choose the original moved file. Previous session-scoped remote track IDs must be refreshed after changing the path.
- Save backup remains user-selected battery/save-state file, non-destructive, with unique folder and manual restore. Close all emulator instances before backup; module can only track the process it launched. Closing the catalog while mGBA is running ends local tracking but does not kill external mGBA.

Upgrade from 5.5.2: close ZMT, extract patch into project root, run ZMT.bat option 1 and option 2 emulator, import emulator-1.1.0.zmod, restart if old assembly resident. No other module or mobile rebuild needed. See tests/EMULATOR_REDESIGN_SMOKE_TEST.md. Windows compilation and visual testing pending.
