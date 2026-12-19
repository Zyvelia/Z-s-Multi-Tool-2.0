# Gaming Hub 1.4.0 — Library redesign

## Changes
- Consolidated discovery, Steam sync, collection creation/deletion, hidden entries and file-task cancellation in the Library menu; view switches in View. The cancel scan button appears only during a scan.
- Per-game context menu and keyboard-accessible Game actions menu retain artwork, launch profiles, notes, collections, saves, recovery, link executable and remove operations. Right click selects the game under the pointer before showing its menu.
- Library totals show actual matching/total games, favorites and recorded local time; no invented art or statistics. Empty library offers import/discovery, and filtered-empty offers reset. Page controls are disabled at their boundaries. Cover density is disabled in list view.
- Reduced detail artwork height, adaptive details panel width, more compact cards and long title tooltips. No duplicate play button when details are visible. In narrow detail-only mode, the action menu remains accessible.
- Double-click only on a game item (left button); Enter on the selected list item launches via the existing confirmation. Clicking blank space no longer launches a selected game. Existing confirmation and remote permission recheck remain unchanged.

## Windows acceptance checklist
1. Build client and gaming-hub; import 1.4.0. Verify both workspace and detached mode at 100%, 125% and 150% scaling; resize across 650/930 DIP thresholds.
2. Check empty library, filter with no results and reset, grid and list, sorting, cover sizes, page boundaries and collapsed navigation/details. Test long names. Right-click a non-selected item and confirm actions affect that item. Verify menu keyboard navigation, blank space double click, Enter and cancel confirmation.
3. Scan launchers and cancel; add manual executable; create, assign and delete collections; remove entry then restore hidden; confirm game files untouched. Check local/custom Steam art, Steam sync, size calculation, save backup/recovery, and launch profiles. Existing data paths and JSON schema unchanged.
4. Launch a known local game and check tracking, end tracking (game must keep running), close guard and automatic process exit; Steam retains manual tracking. Verify paired mobile catalog and approved launch request with permissions on/off.
5. Run Verify_Windows.ps1 and the static tests. Static checks are not compilation or rendering tests. No Windows runtime test performed in the authoring environment.
