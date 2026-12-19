# Quick Send 1.1.0 Windows smoke test
1. Build host and Quick Send; run core tests with optional --http on loopback (URL reservation may be needed).
2. Resize module to minimum width and at 125%/150% DPI; start/stop and QR/link controls remain accessible. Verify dark address dropdown and tabs, offline empty state.
3. Start a trusted private browser session, pair; drop two files and a folder, reject confirmation first, then approve. Only regular files are added; duplicate report is accurate. Multi-select/unshare; future downloads denied.
4. Upload and download several sizes including zero-byte files. Confirm bytes, average rate and ETA, Finishing before completion, history status and no incomplete published file. Stop session mid-upload and verify cleanup. Test interrupted requests, browser timeout and reconnect via fresh link; no automatic retry.
5. Search history and change direction/status filter; reopen module and verify history retained. Test corrupted history preservation.
6. Open Live Inbox/Outbox shortcuts; check central Live Server permissions unchanged, no browser shares added and independent server continues after closing Quick Send.
