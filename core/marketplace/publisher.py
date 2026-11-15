from __future__ import annotations

import json
import shutil
from datetime import datetime, timezone
from pathlib import Path

from core.marketplace import dirs, discover, index as indexmod, package, versions
from core.version import APP_VERSION


def _state() -> dict:
    path = dirs.publisher_state_path()
    if path.exists():
        try:
            return json.loads(path.read_text(encoding="utf-8"))
        except Exception:
            return {"builds": {}}
    return {"builds": {}}


def _save_state(state: dict):
    dirs.publisher_state_path().write_text(json.dumps(state, indent=2), encoding="utf-8")


def current_build(module_id: str) -> int:
    return int((_state().get("builds") or {}).get(dirs.slug(module_id)) or 0)


def _high_water_build(module_id: str, index_data: dict) -> int:
    slug = dirs.slug(module_id)
    from_state = int((_state().get("builds") or {}).get(slug) or 0)
    listing = indexmod.listing_by_id(index_data, slug)
    from_index = int(listing.get("latest_build") or 0) if listing else 0
    return max(from_state, from_index)


def _resolve_publish_build(module_id: str, index_data: dict, increment_build: bool) -> int:
    high = _high_water_build(module_id, index_data)
    if increment_build:
        return versions.next_build(high if high > 0 else None)
    if high < 1:
        return 1
    return high


def publish_tool(tool: dict, publisher: str = "official", *, increment_build: bool = True) -> dict:
    module_id = dirs.slug(tool["id"])
    data = indexmod.load_json(dirs.publisher_index_path())
    build = _resolve_publish_build(module_id, data, increment_build)
    state = _state()
    builds = state.setdefault("builds", {})
    dest = dirs.publisher_root() / "packages" / module_id / f"build-{build}.zmod"
    meta = dict(tool.get("meta") or {})
    meta["publisher"] = publisher
    manifest = package.pack(module_id, meta, tool["root"], tool["relpath"], dest, build)
    builds[module_id] = build
    _save_state(state)

    listing = {
        "id": module_id,
        "name": manifest["name"],
        "category": manifest["category"],
        "desc": manifest["desc"],
        "icon": manifest["icon"],
        "publisher": publisher,
        "publisher_display": manifest.get("publisher_display") or "",
        "latest_build": build,
        "min_app_version": manifest.get("min_app_version") or APP_VERSION,
        "releases": [],
    }
    existing = indexmod.listing_by_id(data, module_id)
    if existing:
        listing["releases"] = list(existing.get("releases") or [])
        data["modules"] = [m for m in data["modules"] if m.get("id") != module_id]
    listing["releases"] = [
        r for r in listing["releases"] if int(r.get("build") or 0) != int(build)
    ]
    listing["releases"].append({
        "build": build,
        "label": manifest["label"],
        "published_at": manifest["published_at"],
        "sha256": manifest["sha256"],
        # Local staging path (never committed to git when using Releases hosting).
        "file": f"packages/{module_id}/build-{build}.zmod",
        # Clients resolve downloads via url first (GitHub Release asset).
        "url": indexmod.github_release_asset_url(module_id, build),
    })
    listing["releases"] = sorted(listing["releases"], key=lambda r: int(r["build"]))[-20:]
    listing["latest_build"] = max(int(r["build"]) for r in listing["releases"])
    data["modules"].append(listing)
    data["updated"] = datetime.now(timezone.utc).isoformat()
    indexmod.save_json(dirs.publisher_index_path(), data)
    return {"manifest": manifest, "package": str(dest), "listing": listing}


def publish_by_id(module_id: str, publisher: str = "official", *, increment_build: bool = True) -> dict:
    module_id = dirs.slug(module_id)
    for tool in discover.list_bundled_tools():
        if tool["id"] == module_id:
            return publish_tool(tool, publisher=publisher, increment_build=increment_build)
    raise FileNotFoundError(f"No bundled tool matching {module_id}")


def seed_listings_from_bundled():
    """List bundled tools in the local index so they show in the Market before a first publish."""
    data = indexmod.load_json(dirs.publisher_index_path())
    have = {m.get("id") for m in data.get("modules") or []}
    merged = indexmod.listings_with_bundled_tools(data)
    new_ids = {m["id"] for m in merged} - have
    if not new_ids:
        return data
    by_id = {m["id"]: m for m in data.get("modules") or [] if m.get("id")}
    for listing in merged:
        mid = listing.get("id")
        if mid in by_id:
            continue
        entry = dict(listing)
        entry.setdefault("included_with_app", True)
        by_id[mid] = entry
    data["modules"] = list(by_id.values())
    data["updated"] = datetime.now(timezone.utc).isoformat()
    indexmod.save_json(dirs.publisher_index_path(), data)
    return data


def copy_index_for_hosting(dest_dir: str | Path, *, copy_packages: bool = False):
    """Copy publisher index into a hosting folder.

    Default is index.json only. Package blobs are published via GitHub Releases,
    not git — pass copy_packages=True only for local disk staging (still never
    git-add packages/ on the Releases catalog path).
    """
    from core.marketplace.staging import publisher_staging_root

    dest = Path(dest_dir).expanduser().resolve()
    dest.mkdir(parents=True, exist_ok=True)
    src = publisher_staging_root().resolve()
    if dest == src:
        indexmod.annotate_index_file(dest / "index.json")
        return dest
    index_src = src / "index.json"
    if index_src.is_file():
        shutil.copy2(index_src, dest / "index.json")
    if copy_packages:
        packages = src / "packages"
        if packages.exists():
            shutil.copytree(packages, dest / "packages", dirs_exist_ok=True)
        indexmod.rehash_index_from_packages(dest)
    else:
        # Prefer hashes from staging packages without copying blobs into the clone.
        indexmod.rehash_index_from_packages(src)
        if (src / "index.json").is_file() and dest != src:
            shutil.copy2(src / "index.json", dest / "index.json")
    indexmod.annotate_index_file(dest / "index.json")
    return dest
