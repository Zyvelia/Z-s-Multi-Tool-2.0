# Media Downloader 1.8.0 — Browser & remote integration

Build and sign only `media-downloader-1.8.0.zmod` using `Build_ZMods.ps1 -Module media-downloader`. Host 6.0.24, Media Player 2.8.1, prior theme and installer fixes are unchanged. No migration; all downloads continue through the same queue and yt-dlp engine.

## Local setup

1. Open Media Downloader → Browser & remote → Start local service. Confirm access and copy the token. The service is off on every module load and the 256-bit token is newly generated on each start. Stop / revoke access invalidates the token immediately; existing transfers are not stopped. Closing the module shuts down the API. Keep the module open to use it remotely.
2. Open dashboard, or visit `http://127.0.0.1:18765/` on the PC. Paste the token and connect. The dashboard holds the token in memory only. It polls the queue every three seconds while connected. Closing or reloading the page forgets the token.
3. Submit an individual HTTP(S) link. Current local format, quality, destination and download settings are captured; playlists are forced off for remote additions. Remote addition is allowed only when idle, and respects the queue capacity, archive, duplicate and blocklist checks. It does not start the job. The queue retains URL records on disk like local jobs.
4. Pause/cancel manual jobs, retry stopped jobs into the queue, and prioritize queued jobs. Retry/prioritize require idle state. Scheduled jobs remain under the existing automation system. If desired, enable **Allow authenticated remote Start queue commands** in the module locally. This is a session-only permission that applies to the whole unscheduled queue, including locally added playlist jobs. All existing yt-dlp safeguards still apply; the manual queue is not subject to automation time/storage/attempt limits. The normal local Start confirmation remains. Remote Start returns an acceptance message, not a guarantee of successful start. Check actual job status and local activity log.

Windows uses HTTP.sys via HttpListener. If you receive Access Denied, do not run the entire application as administrator. In an Administrator PowerShell terminal, reserve only this exact prefix for your Windows account (replace `COMPUTER\YourUser` with the result of `whoami` from your normal user session):

```powershell
netsh http add urlacl url=http://127.0.0.1:18765/ user="COMPUTER\YourUser"
```

If the port is in use, stop the conflicting service rather than opening a wildcard prefix. Remove your reservation when no longer needed using `netsh http delete urlacl url=http://127.0.0.1:18765/`. Do not add firewall exceptions or port forwarding. The API rejects non-loopback TCP peers even if the OS HTTP listener accepts connections on other interfaces. No public binding is supported.

## Chromium browser extension (Chrome / Edge)

Open `chrome://extensions` or `edge://extensions`, enable Developer mode, choose Load unpacked, select `examples/MediaDownloaderBrowser` from the extracted source. It is not a ZMT module and is not automatically installed; it is an optional browser-side companion. It requests only activeTab, storage, contextMenus, and the fixed localhost API permission. Open its popup and paste your session token, then send the active page or a pasted media URL. Right-click a link or page and choose Send media link to ZMT; OK/ERR badge and hover title indicate the result. Chrome storage.session holds the token for the browser session only. Forget clears it. Reconnect after restarting the API. No automatic browsing monitoring or downloads.

## Phone / Tailscale (optional)

With Tailscale already installed on PC and phone, enable MagicDNS/HTTPS in your tailnet as needed. In an Administrator terminal, run:

```powershell
tailscale serve --bg http://127.0.0.1:18765
```

Use the HTTPS URL printed by Serve on your phone. Enter the same temporary token. Configure tailnet access controls to limit access to your trusted devices. Stop this proxy using `tailscale serve --https=443 off` if it is the dedicated default HTTPS mapping you created; inspect `tailscale serve status` first if you share other services. Do not use Funnel or public port forwarding. The module does not install/configure Tailscale or persist sharing. Stop the module's service to revoke its token regardless of proxy state. Official docs: https://tailscale.com/docs/reference/tailscale-cli/serve . Tailscale integration has not been tested in this environment.

## Agent API (v1)

All API routes require `Authorization: Bearer <64 hex characters>`. GET `/api/v1/queue` returns `busy`, `canStart`, `jobs` (id, title, site, format, state, progress, speed, eta, scheduled, active). It does not return saved full URLs, paths, executables, logs, or tokens. POST `/api/v1/command`, Content-Type `application/json`, accepts one of:

- `{"action":"enqueue","url":"https://example.test/media"}`
- `{"action":"start"}` (requires separate local permission)
- `{"action":"pause","id":"<job UUID>"}`
- `{"action":"cancel","id":"<job UUID>"}`
- `{"action":"retry","id":"<job UUID>"}`
- `{"action":"prioritize","id":"<job UUID>"}`

Requests have a 16 KiB body bound and a 5-second handling deadline; sequential request handling limits concurrent dispatch. Unknown/duplicate fields rejected. Mutations use the WPF dispatcher and the existing queue, not a separate worker that launches commands. HTTP 201 = queued; 202 = start/stop requested; 409 = duplicate/blocked/busy/invalid state; 401 = invalid token; 403 = denied; 400 = malformed command. A disconnected/timed-out request may have already committed; refresh before retrying. No CORS allowances, no cookie auth, no token in URL or persistent remote credential storage. HTML uses local scripts and textContent for untrusted media titles.

This API is for trusted devices/agents only, not a multi-user hardened service. yt-dlp is not a network sandbox: a submitted URL may redirect or request other addresses. Remote Start permits downloads using the local user's network access. Queue and file operations retain existing constraints. No remote file browsing, arbitrary command execution or download settings edits. Token grants full API rights; there are no per-device roles. Do not share the token publicly, and clear your clipboard after copying. Remote pause/cancel retains partial files, subject to yt-dlp resume support. Only authorized media should be downloaded.

## Windows acceptance checks

- Compile, sign, install module; verify all nine tabs retain the dark theme and queue controls.
- Open the service; wrong or missing token gets 401 on queue and command routes. A valid token returns only metadata. Try a malformed or >16 KiB body, unknown fields, invalid URL, duplicate and blocked links. Verify no jobs created on rejection.
- Add a permitted link through dashboard, popup and browser context menu. Verify persistence, no immediate start, and no playlist expansion by default. Test start disabled/enabled, progress polling, pause and retry. Test a scheduled job cannot be mutated remotely. Verify a local confirmation still appears for local Start.
- Stop/restart service; old token rejected. Close module; endpoint unreachable. Check dashboard on phone via private Serve, and verify an untrusted tailnet device cannot reach it according to your ACLs. Test access-denied diagnostics and port conflict.
- Existing C# fixtures: `dotnet run --project tests/MediaDownloaderCoreTests/MediaDownloaderCoreTests.csproj` (Windows for path-dependent existing tests). Windows runtime, HTTP.sys, browser installation, tailnet access and real downloads require validation. Static checks and JS fixtures are not equivalent to actual Windows tests.
