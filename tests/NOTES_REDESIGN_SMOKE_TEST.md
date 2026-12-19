# Notes 1.3.0 Windows smoke checklist
- Build host and notes; run NotesCoreTests with dotnet run --project tests/NotesCoreTests.
- Create notes at root, Projects, Projects/Ideas and Mobile; verify hierarchy, parent filtering and tag filter, pinned sort, search, resize and hide/show library at minimum window width.
- Open note properties, change tags/folder/pin, save, restart, verify unchanged existing database. Switch notes with a dirty draft; verify save. Test import/export and delete confirmation with unsaved edits.
- Test Ctrl+S, Ctrl+F, selection wrapping, word count, Editor/Split/Preview, checklist rendering. Create two notes with mutual links; click backlink, verify correct target; duplicates display folder labels. Verify preview cannot execute embedded content.
- On a disposable database, deny write access; edit and save, verify editor still dirty and saved revision unchanged; restore permissions and save again. Never test on the only copy of real notes.
- Pair mobile, grant note read/edit; test Mobile/subfolder, denied private note, dirty desktop rejection, stale revision rejection, valid remote update and revocation. Confirm new local revision exceeds previous one. Test with the existing phone app.
