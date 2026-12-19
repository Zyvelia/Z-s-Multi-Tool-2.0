# Windows smoke tests

- Build host and remote-hub. Open at minimum size and 125/150% scaling; verify all session controls, tabs, filter, QR and device cards are usable.
- Start loopback, create invitation, check countdown and copy; cancel it and verify the old link fails. Issue another, pair browser; filter pending; approve status-only; verify media unavailable. Grant media, test player, remove grant; verify controls denied. Check that unrelated device changes do not reset a selected device's unsaved permission choice.
- Revoke single device, then create two sessions and an invitation, revoke all and verify all three invalid. Issue fresh invite and repeat. Expire invitation and pending request. Stop/close the window; verify the listener stops. Verify persistent Live Server mobile pairings unaffected.
- Copy diagnostic text; verify no names, IPs, links or credentials. Disconnect network during browser request, verify timeout and no command retry. Check failed listener start and restart. Test browser at phone width. Run RemoteHubCoreTests via Verify_Windows.ps1.
