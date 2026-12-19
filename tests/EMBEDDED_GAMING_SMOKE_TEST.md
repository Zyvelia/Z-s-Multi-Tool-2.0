# Gaming Hub 1.3 — Windows smoke test

Run against a disposable copy of the client data first. Close other clients; back up `%LOCALAPPDATA%\ZsMultiTool.CSharp.Preview`.

1. Run `ZMT.bat (option 7)`; check old-format layout defaults, saved layout roundtrip, sorting, discovery, backups and recovery. Run `ZMT.bat (option 2, module gaming-hub)` and `ZMT.bat (option 1)`; import the 1.3.0 package before opening any module.
2. Open Gaming Hub from the workspace and from Recently played. Confirm a single tab, not a second window. Add a few game entries or discover installed games. Select a game; test its cover, title, metadata and actions. No bundled game binaries or covers are expected.
3. Switch between grid and list; change cover sizes, sort modes and smart filters; check selection, pagination and collection management. Confirm Steam and local playtime sort separately; unknown size sorts last. Resize from maximized to minimum width; toggle Library panel and Details / library. At very narrow widths use the compact filter and full-width details toggle. Test at 125%/150% display scaling.
4. Switch to Theme Studio and change accent. Return to the Gaming Hub tab and confirm shared styles update. Native dialogs and combo boxes may retain Windows chrome. Pop out the tab, open a dialog, verify its parent is the pop-out, close pop-out to return. Confirm selection and data remain intact. Reopen after closing tab to verify layout persistence.
5. Launch a disposable local test executable or a game you own. Switch to another tab for 35 seconds and return; tracking must continue. Try closing the tab during tracking: decline and confirm tracking remains active; accept and verify time saved without killing the game. For Steam launches end manual tracking explicitly. Test client shutdown similarly.
6. Start discovery, artwork retrieval or a backup against test files. Attempt to close tab or client; close must be refused while a task is active. Cancel or finish the task, then close. Verify no partial backup is reported as success. Check saved library and live game files remain intact.
7. Confirm other modules and marketplace still open normally. Record any build output or `%LOCALAPPDATA%\ZsMultiTool.CSharp.Preview\crash.log` errors for diagnosis.

Tests are a checklist, not claims of a completed Windows run.
