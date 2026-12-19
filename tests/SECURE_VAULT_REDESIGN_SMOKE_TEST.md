# Secure Vault 1.2.0 Windows smoke tests (not executed here)

Use a disposable Windows account or separate test VM with fake credentials; never overwrite a real vault. Export a backup before upgrade.

1. Build host and secure-vault, run VaultCoreTests via Verify_Windows.ps1. Open an existing test v1.1.0 vault and verify entries and authenticator codes.
2. Create a disposable vault: confirm hints for empty/short/repetitive/long passwords; mismatch rejected; 12-character minimum unchanged.
3. Add entries with mixed-case categories and blank categories. Filter by category, favorites, search; verify counts, empty states and resize. Edit a filtered entry, change category, save; entry appears with filters cleared.
4. Start edit; search, category, list and secondary actions must be disabled. Cancel restores navigation. Lock/minimize/navigate away during edit: draft cleared, saved entries intact. Verify 2-minute inactivity timeout.
5. Reveal a fake password: mask after 10 seconds (responsive UI), selection change, window deactivation, and lock. TOTP still updates normally. Reveal never copies automatically.
6. Copy fake password; verify clipboard clears after 30 seconds if unchanged. Replace clipboard with unrelated text before timeout; it must survive. Check immediate clear on lock, busy clipboard recovery while module remains open. Clipboard history is outside the guarantee.
7. Audit repeated/short passwords, select Inspect entry, verify exact entry. Re-key and backup; verify old backup still opens with old password and active vault with new password. Confirm no plaintext file export.
8. Check 100/125/150% scaling, keyboard navigation, contrast, narrow workspace, standalone close and module unload. Verify no vault API in Live Server.
