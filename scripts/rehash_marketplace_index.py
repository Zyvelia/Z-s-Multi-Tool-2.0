"""Rewrite index.json sha256 fields from packages/ on disk.

Run against your zmt-marketplace clone when installs fail with
"Package hash does not match the marketplace listing."

Usage:
  py -3 scripts/rehash_marketplace_index.py "E:\\path\\to\\zmt-marketplace"
"""

from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from core.marketplace import index as indexmod


def main() -> int:
    repo = Path(sys.argv[1] if len(sys.argv) > 1 else "").expanduser().resolve()
    if not repo.is_dir():
        print("Usage: py -3 scripts/rehash_marketplace_index.py <zmt-marketplace-folder>", file=sys.stderr)
        return 2
    if not (repo / "index.json").is_file():
        print(f"No index.json in {repo}", file=sys.stderr)
        return 2
    missing = 0
    data = indexmod.load_json(repo / "index.json")
    for listing in data.get("modules") or []:
        for release in listing.get("releases") or []:
            rel = (release.get("file") or "").replace("\\", "/").strip()
            if rel and not (repo / rel).is_file():
                missing += 1
                print(f"[missing] {listing.get('id')} -> {rel}")
    updated = indexmod.rehash_index_from_packages(repo)
    annotated = indexmod.annotate_index_file(repo / "index.json")
    print(f"Done. Updated {updated} release hash(es); {missing} missing file(s).")
    if annotated:
        print(f"Annotated {annotated} GitHub Release URL(s).")
    print("Commit and push index.json only — do not git add packages/ (use GitHub Releases).")
    return 0 if missing == 0 else 1


if __name__ == "__main__":
    raise SystemExit(main())
