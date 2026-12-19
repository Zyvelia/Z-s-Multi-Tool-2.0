# ZMT 5.4.0 — Live Server, protocol 1

This client-owned read-only server is independent of the existing Remote Hub (8785) and Quick Send. No existing ZMod or publisher needs rebuilding. It runs while ZMT runs, including when navigating to other tools or minimizing. It does not run as a Windows service. Safe mode never starts it.

## Start on Windows

1. Start ZMT 5.4.0 (ZMT.bat option 1) and open **Live Server** on the left rail.
2. For local tests select 127.0.0.1. For phone access install/sign into Tailscale on PC and phone, use **Refresh adapters**, then select the detected Tailscale IPv4 address. Default port 8790 is separate from Remote Hub. Choose another free port if necessary.
3. Start Live Server, approve the private-network warning, copy the server URL. The access code is random, 256-bit, shown only via Copy code, and changes on every start. Do not paste it into chat, logs, URL queries or public repositories.
4. For authenticated requests use `Authorization: Bearer <code>` or `X-Access-Code: <code>`. No cookies or browser cross-origin requests. The unauthenticated health endpoint reveals only protocol/reachability.
5. Use tailnet ACLs/grants to limit which devices can reach TCP port 8790 on this PC. The network adapter is selected exactly, and only loopback or detected Tailscale IPv4 addresses may be used. No LAN wildcard, public IP, router forwarding, Funnel, or automatic firewall changes. The HTTP transport is inside Tailscale's encrypted tunnel; this is not HTTPS and is not an internet-facing endpoint.
6. If HttpListener reports access denied, a Windows administrator can reserve the exact selected URL for your normal account. In elevated PowerShell (replace the example IP with the selected address):

```powershell
$ip = '100.64.1.23' # example only
$port = 8790
$account = 'YOUR-PC\YOUR-WINDOWS-USER' # normal ZMT account, not elevated admin if different
netsh http add urlacl url="http://${ip}:${port}/" user="$account"
```

If Windows Firewall blocks it, create a scoped rule only for the selected Tailscale interface and address, with the relevant tailnet peers restricted by ACLs. Do not allow the port on all interfaces. Remove the URL reservation when no longer needed: `netsh http delete urlacl url="http://${ip}:${port}/"`. No changes are made automatically by the application.

## Protocol

| Method | Path | Authorization | Response |
|---|---|---|---|
| GET | /api/status or /api/v1/status | none | `{status:"ok",protocol:1,auth_required:true}` |
| GET | /api/v1/capabilities | session code | capability flags, protocol and client version |
| GET | /api/v1/modules | session code | `{modules:[{id,name,version,active}]}` installed native ZMods only |
| GET | /api/v1/state | session code | `{version,modules,media}`; media null unless explicitly enabled and available |
| GET (upgrade) | /api/v1/events | session code | JSON text frames `{type:"state",data:{...}}` every ~2 seconds; reconnect after 5 minutes |

Requests are limited to 12 concurrent, with at most 3 simultaneous WebSocket streams. WebSocket consumers must reconnect with the current code. Requests with Origin, a request body, unexpected host or out-of-scope peer are rejected. This initial API only reads state; it cannot execute a remote action. No sensitive module data or arbitrary file paths are published. Music status is off on startup; enable only if desired. Stop cancels live connections and invalidates the code. Auto-start is opt-in and uses the exact saved address; missing adapter is not silently replaced. It issues a new code each start. Settings export does not propagate auto-start configuration.

## Existing Android app compatibility

The Flutter `MultiTool_Going_Moblie` project currently uses legacy Python API endpoints `/api/status`, `/api/songs`, `/api/stream/{id}`, `/api/artwork/{id}`, `/api/now-playing` and `/api/control`. Its `trusted_http.dart` adds device-trust HMAC headers; protocol 1 does not implement that pairing or verify those headers. The status test alone works, but music library, artwork, streaming, remote playback and old HMAC pairing are not compatible yet. The phone's full diagnostics may therefore report music failure. No mobile repository changes were made in this phase. A future mobile adapter must negotiate capabilities and use the new authorization scheme or a separately implemented paired-device protocol. Secure Vault data is not exposed.

## Windows smoke test

- Run ZMT.bat option 7 for the .NET builds and core tests, including `LiveServerCoreTests`. Then start local listener; use PowerShell `Invoke-RestMethod "$url/api/status"`. Set `$headers=@{Authorization="Bearer $code"}` using the session code privately. Verify `/api/v1/modules`, `/api/v1/state`, `/api/v1/capabilities` work with headers and return 401 without them. Wrong code returns 401; POST returns 405; `/api/songs` returns 404 with auth. Use a .NET ClientWebSocket with Authorization header for `/api/v1/events` and check state every ~2s. Verify media null until enabled, module status changes on open/close, and stop closes streams and rotates code on restart.
- Repeat on two Tailscale-connected devices. Confirm non-tailnet devices cannot connect; test adapter disconnection and missing-adapter auto-start. Verify no listening socket in safe mode and after ZMT exits. Confirm Remote Hub and Quick Send still work independently.

This release has static source checks only in the build environment. Windows compilation, URL reservations/firewall behavior, live connections and mobile transport are not verified there.

## v5.4.2 — Live Music (includes v5.4.1 pairing)
Client 5.4.2, Media Player 1.5.1. Rebuild client and Media Player; install the updated module, open it locally, start Live Server on Tailscale, pair phone, select device and toggle streaming / PC control separately. Enable corresponding session switches. Use mobile branch zmt-live-server-v1, Live Server > Open live music. Stream original supported audio with single HTTP ranges; no transcoding. Temporary session credentials cannot stream or control. Track IDs are opaque and rotate at restart. No arbitrary path API. Phone playback is screen-scoped; stop legacy playback first. Windows and Flutter runtime not tested; private HTTP transport may be restricted by OS. Full static suite timed out; targeted live music, live server and source checks passed.

## v5.4.4: hardware readings
GET /api/v1/hardware (Bearer paired-device token) requires hardware_read device grant and active session sharing. Temporary session credentials cannot access it. Returns sampled_at, cpu, ram, ram_used, ram_total, receive, send, drives (name,total,free), gpus (name,usage,temperature,used_mib,total_mib), gpu_status. Rates are bytes/sec; memory and disk sizes are bytes except GPU MiB fields. Nullable readings indicate unavailable counters, including first CPU/network sample. At most one sampler runs at a time; a competing request receives 429. Cache expires after three seconds and is invalidated by sharing changes. No process details. GPU telemetry is NVIDIA-only and explicitly opt-in. Mobile polls while foregrounded, clears history on failure or background and backs off. Test on Windows and a physical phone with Tailscale: pair, deny before granting, enable hardware read and session switch, compare readings with Task Manager, toggle GPU off/on, revoke and verify denial, restart and verify session switch is off, verify temporary code denied. No real-device tests executed here.

## 6.1.63 — Library browsing
`/api/v1/music/library` supports `view=songs|artists|albums|folders`, optional exact `group` (case-insensitive), `sort=title|title_desc|artist|album|duration`, `q`, `offset`, and `limit` (1–100). Group pages return `groups`, `group_total`, `total` matching tracks and `has_more`; track pages return `songs`, `total`, `has_more`. `browse_version=1` marks support. Folder groups use the containing folder name only; identical names are grouped together. Absolute paths never appear in responses. Existing authorization and track IDs are preserved. Large collections still require the desktop to assemble a track snapshot per request; no multi-million-track performance claim.

## Playlist synchronization (6.1.69 / Media Center 3.6.9)
Paired streaming permission allows playlist list and ordered pages. Editing additionally requires existing PC control permission. SQLite remains authoritative. Revision checks reject stale changes. Create, rename, delete, add, remove and move operations are scoped to existing library tracks; deletion never deletes media. Offline downloaded audio remains available. Mobile offline editing and automatic playlist download mirroring are not part of this initial release.

## Remote watchers (6.1.70 / Media Center 3.7.0)
Open Downloads on the PC before using Music → YouTube watchers on mobile 2.9.3. Existing paired music-stream permission permits list and review; music-control permission also permits edits. Review does not update the automation baseline. New watchers start paused and require an existing matching safe subfolder under the configured music root. Cookie settings and paths stay local. Revision checks, recent review membership, blocklist, duplicate checks and existing queue persistence apply. Refresh after changes. Download requests start only the newly queued job; actual progress is still viewed on PC. Artwork, push notifications, bulk mobile selection and live mobile progress are deferred.
