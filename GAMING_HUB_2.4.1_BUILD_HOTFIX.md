# Gaming Hub 2.4.1 — Build Hotfix

- Fixed a C# auto-property accessor typo in `GameEntry.WorkingFolder` (`set` now has its required semicolon).
- No feature behavior or persisted data schema was intentionally changed.
- Bumped Gaming Hub module/assembly/UI version to 2.4.1.

Validation: static feature checks, project XML and manifest JSON validation, and ZIP integrity. A Windows .NET build must still be run in the target environment.
