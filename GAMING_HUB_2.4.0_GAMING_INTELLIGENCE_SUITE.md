# Gaming Hub 2.4.0 — Gaming Library & Intelligence Suite

## Included

- Smart Gaming Library: completion-aware search and filters for backlog, in-progress and completed games; library summary and existing launcher discovery remain intact.
- Game Profile Pages: central profile workspace for install details, playtime, progress, compatibility, configurations and performance records.
- Wishlist & Watchlist: persistent entries with store/platform, optional URL, target price, release date, notes, Wishlist/Watchlist/Acquired status and safe HTTP(S) store-page opening.
- Completion Tracker: per-game status and 0–100% completion.
- Game Config Manager: multiple named launch profiles per game, including launch arguments, working directory and notes. It can also load and explicitly save selected local text config files (INI/CFG/JSON/XML/TOML/YAML/TXT) after creating a timestamped backup. Activating a profile updates Gaming Hub launch settings; it does not silently edit external game configuration files.
- Dependency Checker: reuses the existing conservative, read-only Compatibility Center.
- Performance History: records session duration, average process CPU and peak process memory for directly tracked processes; manual launcher timers are clearly labeled and do not claim process telemetry.
- Benchmark Center: 20-second process benchmark for a directly tracked running game, recording average process CPU and peak memory. It does not claim in-game FPS or GPU frame-time capture.
- Graphics Settings Advisor: persistent per-game presets for resolution, quality, upscaling, V-Sync, ray tracing and notes. It stores recommendations only and does not alter game files.

## Data and compatibility

- Retains module ID `gaming-hub` and the existing PC and Retro libraries.
- Extends the existing `library.json` schema with additive properties. Existing JSON records retain defaults for newly introduced fields.
- Wishlist, configuration, performance and benchmark records are bounded to avoid unbounded library growth.
- Existing Retro artwork manager and bounded HTTPS redirect handling are preserved from 2.3.5.

## Validation

- Manifest JSON validation.
- Static feature/schema checks.
- ZIP integrity validation.
- A Windows .NET 8 WPF build is still required; this environment does not have the .NET SDK installed.
