# Z Multi Tool 6.1.4 — Discord setup and troubleshooting

The supplied public application ID `1491150039253258330` is now bundled for fresh profiles and existing disabled profiles with a blank ID. Existing valid custom IDs are preserved. Invalid enabled settings still fail closed. The bundled ID is not a bot token or secret, and no sharing permission is enabled by this change.

## Quick setup
1. Start Discord desktop and sign in. In Discord, enable activity sharing if desired.
2. Open ZMT Settings → Discord. The ID is already populated for new profiles; use **Use bundled application ID** to replace a custom or incorrect ID explicitly.
3. Enable Rich Presence and turn off Privacy Mode if you intend to share. Apply settings. Resume this session if paused.
4. Click **Test presence (30 s)**. Check the applied connection result; local acceptance is not proof of public visibility.
5. Enable supported module names and individual title, artist, timing and other sharing permissions as desired, then apply again.

The readiness panel distinguishes unapplied connection field changes from the effective saved configuration. Clicking Test while blocked explains the reason and does not transmit activity. Desktop detection checks process names once on first viewing settings and again on demand; it cannot prove sign-in or RPC readiness. Retry remains available during a reconnect delay. Applying settings remains explicit. Emergency disable, session pause, existing activity permissions, priority ordering, and webhook controls remain intact.

The ID was supplied by the user; ownership, Discord application name, asset registration and live RPC acceptance are not independently verified. The Discord developer portal must contain the corresponding application and any desired registered artwork. No bot, token or webhook is needed for presence. The integration retains the existing local IPC transport.

## Build
Run `ZMT.bat` option 3 for the client, option 5 for Publisher Studio, and option 4 if an updated installer is needed. No module versions or SDK files changed. Verify using `Verify_Discord.ps1` on Windows with .NET 8, and manually exercise blocked settings, opt-in, the 30-second test, and a live media activity. Existing module packages remain valid if compatible with the AppData migration.

Static checks are not compilation or live integration tests. Historical version assertions in the selected regression checks were synchronized with the current host and migrated module versions.
