# ZMT 6.1.56 — desktop MagicDNS connection hotfix

Only the Windows desktop source is updated. The native mobile protocol, pairing token format, device store, permissions, existing module APIs and port defaults (Live Server 8790, browser Remote Hub 8785) are preserved.

## Use
1. Open Live Server on the Windows PC and choose its Tailscale adapter, not This PC only.
2. Leave MagicDNS hostname blank to discover the local name with `tailscale status --json`, or enter the full `device.tailnet.ts.net` name. Leave IP-only unchecked. Start the private HTTP listener.
3. Copy the preferred URL. The separate IP URL remains available for older/native clients that reject names. Create a one-time pairing code under Paired devices for native clients. Existing saved IP credentials still work on the original endpoint.
4. Remote Hub browser invitations remain a separate optional feature and use port 8785. They retain their existing hostname discovery and scoped URL reservation assistant.

MagicDNS is resolved asynchronously and must match the selected local Tailscale address. Exact host prefixes, selected local addresses, and private peer scopes are enforced. IPv6 is allowed only when resolved and assigned to that same Tailscale adapter. If discovery or hostname URL registration fails, Live Server explicitly reports the IP-only fallback. HTTPS remains on the original trusted IP certificate endpoint. No firewall or URL ACL changes are made automatically. For Windows access denied, an administrator can reserve the exact reported URL for the current Windows account using `netsh http add urlacl url="http://device.tailnet.ts.net:8790/" user="COMPUTER\User"`; substitute the real hostname and account. Do not use wildcard reservations or expose these listeners publicly.

Manual hostname and IP-only mode are session UI choices, not stored preferences; automatic startup rediscovers the name unless HTTPS is enabled. Existing mobile releases that reject hostname syntax cannot be made to accept it by a desktop change alone.

## Validation
Seven static Python scripts and a Node browser timeout behavior test passed; JavaScript syntax and XAML XML were checked. The browser timeout no longer requires AbortSignal.timeout and remains active during response parsing. .NET SDK is unavailable in the packaging environment, so compilation and Windows/phone integration have not been performed. Use the existing desktop build process and rebuild/package Remote Hub 1.2.2 as well. Verify both host/IP URLs, pairing and permissions, exact host rejection, DNS mismatch fallback, adapter disconnect, URL ACL failure, restart, and browser approval on the actual tailnet before publishing.
