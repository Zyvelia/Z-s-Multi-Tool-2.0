# Gaming Hub 2.3.0 — Game Compatibility Center

- Adds read-only per-game baseline compatibility diagnostics.
- Existing library entries are checked automatically when selected; newly discovered entries are checked during discovery.
- Adds a Compatibility report action to the selected game's context/actions menu.
- Checks installation folder, executable or Steam app ID, Visual C++ runtime registration, core Direct3D system components, .NET runtime registration, and whether the current user can create a temporary file in the installation folder.
- Persists the baseline status and check timestamp in the existing game library JSON; existing library files remain backward compatible because the new fields are optional.
- No runtimes are installed, no registry settings are changed, and no game files are modified.
- The report explicitly distinguishes detected common components from game-specific requirements. It does not claim that a game is fully compatible or that every prerequisite is present.

## Limitations

This first release is a baseline diagnostic center, not a game-specific compatibility database. It does not yet identify exact per-game runtime requirements, validate anti-cheat, inspect GPU feature levels, or repair installations. Steam games are validated through their Steam app ID and install folder because Steam owns their launch flow.
