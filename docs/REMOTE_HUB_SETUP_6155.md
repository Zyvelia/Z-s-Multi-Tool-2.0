# Remote Hub 1.2.1 — connection setup and dark device view

ZMT source 6.1.55, based on 6.1.54. Only Remote Hub and host version metadata changed, plus tests/docs. Media Center remains 3.6.2.

## Start and pair

1. Select the local Tailscale adapter, leave MagicDNS blank for discovery (or enter the full verified hostname), and keep IP mode off. Port defaults to 8785.
2. Start hub and confirm private HTTP use. If Windows reports error 5, choose **Fix access denied**. Read the exact URL in the confirmation and approve UAC. Only the netsh tool is elevated. The reservation grants listening rights to the original process's Windows SID; it does not grant delegation, change firewall rules, delete existing reservations, or reserve wildcard URLs. The reservation persists until removed. Start hub again after success.
3. A first one-use, five-minute invitation is created automatically only after the listener starts. Its QR and copy controls are at the top of the right panel. Keep the link private. Both devices must be on your trusted tailnet. Open the invitation on the intended device; approve its pending request locally. Generate another invite for each additional device. Loopback mode is restricted to this PC.
4. The Devices and Diagnostics views use explicit dark content panels instead of WPF TabControl chrome. Closing the window stops the temporary server and revokes sessions. Persistent mobile Live Server is unchanged.

## Manual fallback

Use **Copy fix command**, then paste the command into an elevated Windows terminal. This contains the exact URL and the SID of the account that originally ran the app (important if UAC uses a different admin account). If the command reports an existing reservation, inspect it using `netsh http show urlacl url="http://YOUR-EXACT-HOSTNAME:8785/"`. Do not delete unrelated reservations. If you need to remove your own verified reservation, `netsh http delete urlacl url="http://YOUR-EXACT-HOSTNAME:8785/"` from an administrator terminal removes that exact reservation; do not do this while another service depends on it. No automatic firewall changes. If startup succeeds but the other device cannot connect, check MagicDNS, tailnet ACLs and scoped Windows firewall configuration.

Reference: https://learn.microsoft.com/en-us/windows/win32/http/add-urlacl

## Windows acceptance tests (not yet run here)

- Build `remote-hub` with Build_ZMods.ps1, verify manifest 1.2.1 and open in client. Check dark Devices/Diagnostics content at default size, minimum size and high DPI. Check QR scanning on a phone.
- Test loopback and verified MagicDNS; simulate missing reservation on a fresh unused port; cancel the confirmation and UAC separately; verify no listener starts; retry approved reservation as a standard user. Verify existing reservations are not overwritten, inspect the exact reservation using netsh and ensure no wildcard entry or firewall change was created.
- Confirm invitation is generated only after successful startup, expires, is consumed once, and still requires desktop approval. Test second invite, stop/close, revoke, permissions and diagnostics redaction. Confirm LAN peers outside permitted private endpoints are rejected. Verify port conflicts and DNS errors remain distinguishable.
- Existing static tests and new setup wiring check pass in Linux; no .NET SDK, WPF rendering, HTTP.sys, UAC or actual Tailscale network test available here.
