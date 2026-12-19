# Gaming Hub 2.3.5 — Retro Artwork Network Hardening

- Added bounded manual HTTP redirect handling for artwork requests (maximum five hops).
- Redirect destinations must remain HTTPS and may not contain embedded credentials.
- Redirect responses are disposed before following the next destination.
- Existing PNG size, signature, dimension and WPF decoder validation remains in place.
- Existing box-cover, gameplay-screenshot and title-screen selection/caching behavior is preserved.

## Scope
This is a reliability/security hardening update for the existing Libretro thumbnails provider. It does not add TheGamesDB, LaunchBox, ROM database matching, or a new artwork gallery.
