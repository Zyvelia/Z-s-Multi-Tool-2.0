# Gaming Hub 2.3.4 — Retro Artwork Manager

- Retro Gaming Studio now lets the user select Box Covers, Gameplay Screenshots, or Title Screens before running a batch lookup.
- Each artwork type is stored independently on its ROM entry (`Cover`, `Snap`, `TitleScreen`), preserving compatibility with existing library JSON. Missing fields deserialize as empty strings.
- Artwork continues to use the Libretro thumbnail repository and the existing validated local PNG cache. Existing artwork is not overwritten by a missing-artwork scan.
- This release does not claim TheGamesDB or LaunchBox provider integration; those require separate provider/API and terms work. Metadata enrichment is not included in this release.
