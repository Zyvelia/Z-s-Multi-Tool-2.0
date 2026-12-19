# Gaming Hub 2.3.2 — Retro Gaming Studio

- Adds a dedicated Retro Gaming Studio launched from Gaming Center.
- Provides console filtering for GB, GBC, GBA, NES, SNES and Genesis.
- Shows ROM availability and artwork-cache coverage.
- Adds a batch action to retrieve missing Libretro Named_Boxarts artwork for existing ROM entries.
- Uses the existing bounded PNG validation/cache pipeline and existing ROM library schema.
- Saves artwork paths incrementally and preserves existing artwork; no ROM files are moved, renamed or modified.
- Existing PC Library, Retro Gaming area, Compatibility Center, servers and mods remain available.

The studio does not claim every ROM has a matching remote image. Unmatched or unavailable images are reported as unavailable. PC-game artwork enrichment remains a separate follow-up because storefront providers expose different identifiers and artwork endpoints.
