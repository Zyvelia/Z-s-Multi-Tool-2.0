# Z SSH Manager 1.4.2

## Added
- Automatic reconnect for direct SSH terminal sessions after an unexpected disconnect. It makes up to three attempts with increasing delays and keeps the existing terminal tab and renderer.
- Reconnect authentication is reused from the current in-memory session only. Passwords and key passphrases are not written to host profiles or persisted by this feature.
- SFTP can now connect through a saved jump host using a local forwarded port. The jump connection and forwarding tunnel are owned by the SFTP window and cleaned up when it closes.
- SFTP supports Windows OpenSSH Agent and PuTTY Pageant identities, in addition to password and private-key authentication.
- Added a Windows-user-scoped credential vault foundation using DPAPI (`DataProtectionScope.CurrentUser`). Its encrypted file is stored under the current user's LocalAppData folder; the existing host-profile editor does not yet expose vault management.

## Security
- SSH host-key fingerprint verification remains enabled for both jump-host and target connections.
- Secrets used by automatic reconnect remain in process memory for the lifetime of the terminal session and are released with the session; they are not serialized to host profile JSON.
- Vault contents are protected by Windows DPAPI for the current Windows user.

## Limitations
- Automatic reconnect is enabled for direct terminal sessions. Jump-host terminal sessions retain manual reconnect; automatic recreation of the complete jump chain is not enabled yet.
- A reconnect restores the SSH shell connection, not the remote process state. A command that was running may have ended on the server when the transport dropped.
- The credential vault is groundwork only; UI for saving/selecting/deleting vault entries and linking them to host profiles is a later step.
- Windows WPF compilation and live SSH/SFTP tests must still be run on a Windows machine with .NET 8 and suitable SSH servers. This environment has no .NET compiler/runtime available.
