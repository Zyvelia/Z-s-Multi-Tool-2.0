from __future__ import annotations

import json
import urllib.request
from datetime import datetime, timezone
from pathlib import Path
from urllib.parse import urljoin

from core.marketplace import dirs, discover, package


def empty_index() -> dict:
    return {"name": "Z's Multi Tool Marketplace", "updated": "", "modules": []}


def load_json(path: Path) -> dict:
    if not path.exists():
        return empty_index()
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except Exception:
        return empty_index()
    data.setdefault("modules", [])
    return data


def save_json(path: Path, data: dict):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2), encoding="utf-8")


def fetch_index(url: str) -> dict:
    url = (url or "").strip()
    if not url:
        return empty_index()
    if url.startswith("file://"):
        return load_json(Path(url[7:]))
    path = Path(url)
    if path.exists():
        return load_json(path)
    req = urllib.request.Request(url, headers={"User-Agent": "ZsMultiTool-Marketplace"})
    with urllib.request.urlopen(req, timeout=20) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    data.setdefault("modules", [])
    return data


def fetch_to_file(url: str, dest: Path, timeout: int = 60) -> None:
    """Download *url* to *dest* atomically using Windows curl when available,
    falling back to urllib (avoids broken _ssl.pyd in frozen builds)."""
    import subprocess
    import tempfile
    import shutil

    dest = Path(dest)
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(dest.suffix + ".tmp")
    try:
        result = subprocess.run(
            ["curl", "-L", "-o", str(tmp), "--max-time", str(timeout), url],
            capture_output=True,
        )
        if result.returncode != 0:
            raise RuntimeError(result.stderr.decode(errors="replace"))
    except FileNotFoundError:
        # curl not on PATH — fall back to urllib
        req = urllib.request.Request(url, headers={"User-Agent": "ZsMultiTool-Marketplace"})
        with urllib.request.urlopen(req, timeout=timeout) as resp, open(tmp, "wb") as fh:
            shutil.copyfileobj(resp, fh)
    tmp.replace(dest)


def merge_indexes(*indexes: dict) -> dict:
    by_id = {}
    for index in indexes:
        for item in (index or {}).get("modules") or []:
            mid = item.get("id")
            if not mid:
                continue
            prev = by_id.get(mid)
            if prev is None or int(item.get("latest_build") or 0) >= int(prev.get("latest_build") or 0):
                by_id[mid] = item
    return {
        "name": "Z's Multi Tool Marketplace",
        "modules": sorted(by_id.values(), key=lambda m: (m.get("category") or "", m.get("name") or "")),
    }


def listing_by_id(index: dict, module_id: str) -> dict | None:
    module_id = dirs.slug(module_id)
    for item in index.get("modules") or []:
        if item.get("id") == module_id:
            return item
    return None


def latest_release(listing: dict) -> dict | None:
    releases = listing.get("releases") or []
    if not releases:
        return None
    return max(releases, key=lambda r: int(r.get("build") or 0))


def listings_with_bundled_tools(index: dict) -> list[dict]:
    """Catalog modules plus any bundled dev tools missing from the index."""
    by_id: dict[str, dict] = {}
    for item in index.get("modules") or []:
        mid = (item.get("id") or "").strip()
        if mid:
            by_id[mid] = item
    for tool in discover.list_bundled_tools():
        mid = tool["id"]
        if mid in by_id:
            continue
        meta = tool.get("meta") or {}
        by_id[mid] = {
            "id": mid,
            "name": meta.get("name") or mid,
            "category": meta.get("category") or "Utilities",
            "desc": meta.get("desc") or "",
            "icon": meta.get("icon") or "📦",
            "publisher": "official",
            "latest_build": 0,
            "releases": [],
        }
    return list(by_id.values())


def rehash_index_from_packages(repo_root: Path) -> int:
    """Set each release sha256 from the .zmod file on disk (repo_root / file)."""
    index_path = Path(repo_root) / "index.json"
    if not index_path.is_file():
        return 0
    data = load_json(index_path)
    changed = 0
    for listing in data.get("modules") or []:
        for release in listing.get("releases") or []:
            rel = (release.get("file") or "").replace("\\", "/").strip()
            if not rel:
                continue
            zmod = Path(repo_root) / rel
            if not zmod.is_file():
                continue
            got = package.sha256_file(zmod)
            if (release.get("sha256") or "").lower() != got.lower():
                release["sha256"] = got
                changed += 1
    if changed:
        data["updated"] = datetime.now(timezone.utc).isoformat()
        save_json(index_path, data)
    return changed


def github_release_asset_url(module_id: str, build: int) -> str:
    """Canonical GitHub Releases download URL for a marketplace .zmod."""
    from core.marketplace.github_releases import asset_download_url

    return asset_download_url(module_id, build)


def annotate_release_urls(data: dict, *, force: bool = False) -> int:
    """Set release['url'] to the GitHub Releases asset URL. Returns how many fields changed.

    Keeps release['file'] for local staging paths. Clients prefer 'url' via resolve_package_url.
    """
    changed = 0
    for listing in data.get("modules") or []:
        mid = (listing.get("id") or "").strip()
        if not mid:
            continue
        for release in listing.get("releases") or []:
            try:
                build = int(release.get("build") or 0)
            except (TypeError, ValueError):
                continue
            if build < 1:
                continue
            want = github_release_asset_url(mid, build)
            have = (release.get("url") or "").strip()
            if force or have != want:
                release["url"] = want
                if have != want:
                    changed += 1
            if not (release.get("file") or "").strip():
                release["file"] = f"packages/{mid}/build-{build}.zmod"
    return changed


def annotate_index_file(index_path: Path, *, force: bool = False) -> int:
    """Load index.json, annotate release URLs, save if anything changed."""
    path = Path(index_path)
    data = load_json(path)
    changed = annotate_release_urls(data, force=force)
    if changed:
        data["updated"] = datetime.now(timezone.utc).isoformat()
        save_json(path, data)
    return changed


def resolve_package_url(index_url: str, release: dict) -> str:
    url = (release.get("url") or "").strip()
    if url:
        return url
    file_rel = (release.get("file") or "").strip()
    if not file_rel:
        return ""
    if Path(file_rel).is_absolute() and Path(file_rel).exists():
        return file_rel
    base = (index_url or "").strip()
    if base.startswith("http://") or base.startswith("https://"):
        if not base.endswith("/") and "/" in base:
            base = base.rsplit("/", 1)[0] + "/"
        return urljoin(base, file_rel)
    index_path = Path(base) if base else dirs.publisher_index_path()
    if str(index_path).endswith(".json"):
        return str(index_path.parent / file_rel)
    return str(Path(base) / file_rel)
