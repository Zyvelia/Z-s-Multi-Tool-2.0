# Z SSH Manager 1.4.1

## Advanced connection and key support

- Added optional jump-host selection to saved host profiles. A target terminal session can connect through a saved bastion profile using a local SSH forward. The target host fingerprint is still verified against the target profile; the jump host fingerprint is verified against the jump profile.
- Added Windows OpenSSH Agent / Pageant authentication through the SshNet.Agent extension. Agent identities are requested at connection time and are not copied into saved profiles.
- Added an SSH key manager that generates 3072-bit RSA private keys encrypted as PKCS#8 PEM with AES-256-CBC / PBKDF2-SHA256 and matching OpenSSH `authorized_keys` public-key lines.
- Added connection-profile display for authentication mode and selected jump host.
- Existing profile JSON remains backward-compatible: missing `UseAgent` and `JumpHostId` values default to false/null.
- Added explicit cleanup for target clients, jump clients, local forwarding and agent objects when a connection attempt fails or a terminal closes.

## Limitations

- SFTP currently supports direct password/private-key connections only. SFTP over jump hosts and agent authentication is explicitly blocked with an explanation rather than silently attempting a direct connection.
- Generated RSA private keys are encrypted with the passphrase supplied during generation. Windows credential-vault integration remains follow-up work.
- Automatic retry/reconnect after unexpected network loss is not included yet; the existing manual Reconnect action remains available.
- Windows WPF compilation and live SSH/Pageant/jump-host tests must be run on Windows with the .NET 8 SDK.

## Agent support reference

The Windows agent integration uses the SshNet.Agent extension's Pageant adapter, which can query identities from PuTTY Pageant / the Windows OpenSSH agent. See the package documentation for supported identity types and agent behavior.
