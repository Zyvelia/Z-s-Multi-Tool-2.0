# Z Multi Tool 6.1.0 — Discord integration stability release candidate

## Scope

Host-only update from 6.0.33. No module package or SDK changes; all previous presence, priority, artwork, privacy and community notification features are retained. No new NuGet dependencies. This release completes the source roadmap, not live production certification.

## Changes

- Settings → Discord Integration Center summarizes applied presence, webhook and privacy state at the top. Retry connection now is available during reconnect backoff; it cannot enable sharing or bypass permissions.
- Emergency disable all sharing stops presence and webhook requests, disables the community button and persists privacy mode. Existing app ID, permissions, asset mappings and encrypted webhook credential are retained so the user can explicitly reconfigure. If saving fails, shutdown still applies for this session and a warning explains the risk on restart. Previously delivered webhook messages cannot be recalled. In-flight network requests may already have reached Discord.
- Each RPC connection has a linked cancellation token; settings changes, privacy mode and pause cancel the old connection attempt or pending send. Cleanup attempts to clear presence using a separate bounded timeout. A single worker owns the transport. Normal activity updates retain the 15-second minimum interval and 500 ms idle polling. A failed RPC/connection backs off for 2, 5, 15, 30, then at most 60 seconds; acknowledged activity or a configuration change resets the sequence. A retry click interrupts the pending backoff, not an active connection.
- The diagnostics copy includes fixed statuses and session counters only. It excludes app IDs, media/game titles, asset keys, invite URLs, webhook URLs, secrets and file paths. Accepted operations count acknowledged updates/clears in the ordinary worker loop; best-effort disconnect clears are not counted. Webhook submissions, accepted responses, failed/cancelled sends and cooldown/busy drops are separate counters. These are local session totals, not analytics or proof of public presence.
- Missing, malformed, oversized or invalid enabled preferences fail closed. Null persisted strings normalize to empty strings. Existing valid configuration and legacy permission defaults are preserved. No automatic credential deletion or migration to a different transport.
- An internal transport seam allows offline handshake and send cancellation tests. Package compatibility accepts host requirements through 6.1.0; the previously stale negative package test now rejects 6.1.1 instead.

## Build and tests

Run from the extracted source root on Windows with the .NET 8 SDK:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Verify_Discord.ps1
```

This runs DiscordPresenceTests, DiscordWebhookTests, PackageCoreTests and a Release host build. For full application/module compilation and all existing runtime test executables run `Verify_Windows.ps1`. Build the distributable client using ZMT.bat option 3 and Publisher Studio using option 5. Existing installed signed modules need not be rebuilt.

## Live acceptance gate (manual; not executed in source environment)

1. Fresh install and existing 6.0.33 profile: verify defaults, persisted settings and installed module compatibility. Confirm a corrupt preference file disables sharing.
2. With Discord closed, enable valid presence. Observe bounded backoff, try Retry connection now, then launch Discord and verify connection recovery. Close/restart Discord and confirm reconnect; no duplicate worker or UI freeze.
3. With two supported modules active, check configured priority, most-recent mode, manual preference and fallback; rapidly switch tracks, pause/resume and seek. Validate real visible Discord status from a separate account/client if possible. Verify title, album, artist, timing and artwork opt-outs.
4. Pause and emergency disable during active music, download and RPC handshake. Check local UI clears, Discord eventually clears, no new requests are sent under blocked settings. Restart ZMT; verify emergency disable persists. Re-enable explicitly and test again. Verify private modules never emit sensitive content.
5. Register bundled artwork, use an allowed invite and verify actual supported client rendering; test fallback with rejected artwork/buttons. No automatic upload of local covers.
6. Use a dedicated test Discord webhook channel. Enable notifications and verified downloader host notices. Trigger one completed download, check cooldown and optional stable update notifications. Test privacy/pause, invalid/revoked credentials, HTTP rate limiting and failure; ensure downloads and marketplace remain functional. Existing messages cannot be recalled. Do not paste actual webhook credentials into logs or support messages.
7. Copy redacted diagnostics and inspect for secrets and activity metadata. Close ZMT, confirm cleanup and no lingering process. Verify no regressions in installed older modules and signed packages.

## Known limitations

The transport remains local Discord desktop IPC; no new official Social SDK migration. Remote/mobile Discord client rendering, application registration, artwork availability, presence buttons and delivery depend on Discord. Clear is best effort when Discord is unreachable. Windows compilation, mock/runtime tests and live integration are pending until verified on a Windows system. Do not label this build production-certified solely from static checks.
