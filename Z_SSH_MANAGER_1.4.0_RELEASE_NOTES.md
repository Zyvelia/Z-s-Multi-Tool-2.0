# Z SSH Manager 1.4.0

## Connection manager improvements

- Added a connection-group filter with an All groups option.
- Kept the existing live host search and made it work together with group filtering.
- Added a Reconnect action that closes the selected session and starts a fresh connection using the saved profile.
- Added Duplicate connection so users can create a profile from an existing host without re-entering every field.
- Preserved existing saved host profiles, SSH private-key file selection, password/passphrase prompts, and host-key fingerprint verification.
- Kept profile data in the existing per-user LocalAppData JSON store; passwords and key passphrases are not written to host profiles.

## Existing functionality retained

- Interactive VT-style SSH terminal, tabs, copy/paste, scrollback and resize negotiation.
- SFTP browser, server information, and local port forwarding.
- Existing host fingerprint trust checks and saved connection metadata.

## Not included in this milestone

- SSH jump/bastion host chaining.
- SSH agent integration and key generation.
- Automatic background reconnect policy.
- Split terminal panes.
- Multi-server command execution.

These are planned as separate features so each can be implemented and tested without destabilizing the current connection path.

## Validation

Static checks cover the connection manager UI, group filtering, reconnect and duplicate flows, profile persistence, key selection, and host fingerprint verification. A Windows .NET 8 WPF build and live SSH connection test are still required.
