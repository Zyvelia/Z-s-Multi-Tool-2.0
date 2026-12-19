# Z SSH Manager 1.5.0

## Multi-tab terminal workspace
- Added a New tab action that opens another SSH session for the selected saved host, including multiple independent sessions to the same host.
- Added Close tab, Close others, and Close all session controls.
- Each tab retains its own SSH client, shell stream, terminal renderer, scrollback, and connection lifecycle.

## Split-terminal layouts
- Added side-by-side and stacked split layouts using two already-open, independent terminal sessions.
- Added draggable WPF splitters so the pane sizes can be adjusted.
- Added Unsplit to restore the sessions to their original tabs.
- The split action requires two connected terminal tabs; open a second tab or connect to another host first.
- Selecting another tab exits the split view and restores both sessions to their normal tabs.

## Session lifecycle
- Closing one pane/session restores the remaining session to its own tab.
- Closing other tabs and closing all tabs safely clear the split layout first.
- Existing host profiles, host-key fingerprint checks, jump-host support, agent authentication, and terminal input handling are retained.

## Validation and limitations
- Static feature checks, Python syntax compilation, project XML, manifest JSON, and ZIP integrity are checked in this environment.
- A Windows .NET 8 WPF build and live multi-session SSH test are still required; this environment does not have the .NET SDK/compiler.
