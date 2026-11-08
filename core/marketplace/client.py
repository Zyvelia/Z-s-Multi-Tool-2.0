from __future__ import annotations

import json
import shutil
import urllib.request
import zipfile
from datetime import datetime, timezone
from pathlib import Path

from packaging import version as _version

from core.marketplace import dirs, discover, index as indexmod, package, publisher, versions
from core.marketplace.dev_loader import is_developer_build
from core.updater import APP_VERSION


def _publisher_label(publisher: str) -> str:
    key = (publisher or "").strip().lower()
    return {
        "official": "Official",
        "community": "Community",
    }.get(key, publisher or "")


def _now() -> str:
    return datetime.now(timezone.utc).isoformat()


def load_installed() -> dict:
    path = dirs.installed_db_path()
    if not path.exists():
        return {}
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except Exception:
        return {}
    modules = data.get("modules")
    if isinstance(modules, dict):
        return modules
    return {}


def save_installed(records: dict):
    dirs.installed_db_path().write_text(
        json.dumps({"modules": records}, indent=2),
        encoding="utf-8",
    )


def app_supports(min_ver: str | None) -> bool:
    if not min_ver:
        return True
    try:
        return _version.parse(APP_VERSION) >= _version.parse(str(min_ver))
    except Exception:
        return True


class MarketplaceClient:
    def __init__(self, settings=None):
        self.settings = settings
        self.last_error = ""
    def catalog_url(self) -> str:
        url = ""
        if self.settings is not None:
            url = str(self.settings.get("marketplace_url") or "").strip()
        return url

    def refresh_index(self) -> dict:
        self.last_error = ""
        publisher.seed_listings_from_bundled()
        local = indexmod.load_json(dirs.publisher_index_path())
        remote_url = self.catalog_url()
        if not remote_url:
            return local
        try:
            remote = indexmod.fetch_index(remote_url)
        except Exception as exc:
            self.last_error = f"Could not reach marketplace URL: {exc}"
            return local
        return indexmod.merge_indexes(local, remote)

    def installed_record(self, module_id: str) -> dict | None:
        return load_installed().get(dirs.slug(module_id))

    def installed_build(self, module_id: str) -> int:
        rec = self.installed_record(module_id)
        if rec:
            return int(rec.get("build") or 0)
        return 0

    def history_builds(self, module_id: str) -> list[int]:
        folder = dirs.history_dir(module_id)
        builds = []
        for path in folder.glob("build-*.zmod"):
            try:
                builds.append(int(path.stem.split("-", 1)[1]))
            except Exception:
                continue
        return sorted(builds)

    def rows(self, plugin_tools: list[dict] | None = None) -> list[dict]:
        from core.marketplace.deps_runtime import marketplace_row_fields, pip_meta_from_tool

        index = self.refresh_index()
        installed = load_installed()
        plugins = {dirs.slug(t.get("name") or ""): t for t in (plugin_tools or [])}
        bundled = {t["id"]: t for t in discover.list_bundled_tools()}
        rows = []
        for listing in indexmod.listings_with_bundled_tools(index):
            mid = listing.get("id")
            if not mid:
                continue
            latest = indexmod.latest_release(listing)
            latest_build = int(listing.get("latest_build") or (latest or {}).get("build") or 0)
            rec = installed.get(mid)
            overlay = rec is not None
            plugin = plugins.get(mid)
            source = bundled.get(mid)
            installed_build = int(rec.get("build") or 0) if rec else 0
            if overlay:
                origin = "marketplace"
            elif plugin or source:
                origin = "bundled"
            else:
                origin = "none"
            if latest_build == 0 and origin == "bundled":
                status = "included"
            elif latest_build == 0 and origin == "none":
                # Catalog stub (e.g. included_with_app) with no .zmod — client builds
                # do not ship modules/; nothing to install until a build is published.
                status = "unpublished"
            elif origin == "none" and latest_build > 0:
                status = "new"
            elif versions.is_newer(latest_build, installed_build if overlay else 0):
                status = "update"
            elif overlay:
                status = "installed"
            elif origin == "bundled":
                status = "included"
            else:
                status = "new"
            pip_meta = pip_meta_from_tool(plugin or source or {})
            if rec:
                pip_meta = {
                    **pip_meta,
                    **pip_meta_from_tool({
                        "python_dependencies": rec.get("python_dependencies"),
                        "python_dependency_urls": rec.get("python_dependency_urls"),
                    }),
                }
            pub_tier = str(listing.get("publisher") or "official").strip().lower()
            row_base = {
                "id": mid,
                "name": listing.get("name") or (plugin or {}).get("name") or mid,
                "category": listing.get("category") or "Utilities",
                "desc": listing.get("desc") or "",
                "icon": listing.get("icon") or "📦",
                "publisher": listing.get("publisher") or "official",
                "publisher_id": str(listing.get("publisher_id") or "").strip(),
                "publisher_display": listing.get("publisher_display") or "",
                "publisher_trust_label": _publisher_label(pub_tier),
                "latest_build": latest_build,
                "latest_label": (latest or {}).get("label") or (
                    versions.label_for(latest_build) if latest_build else "Included with the app"
                ),
                "installed_build": installed_build if overlay else (0 if origin == "bundled" else None),
                "installed_label": (rec or {}).get("label") or (
                    "Included with the app" if origin == "bundled" else "Not installed"
                ),
                "origin": origin,
                "status": status,
                "can_install": origin == "none" and latest_build > 0,
                "can_update": latest_build > 0 and versions.is_newer(
                    latest_build, installed_build if overlay else 0
                ),
                "can_uninstall": overlay,
                "can_rollback": overlay and any(b < installed_build for b in self.history_builds(mid)),
                "can_publish": is_developer_build() and mid in bundled,
                "included": origin == "bundled" and not overlay,
                "min_app_version": listing.get("min_app_version") or (latest or {}).get("min_app_version"),
            }
            row_base.update(marketplace_row_fields(pip_meta))
            rows.append(row_base)
        rows.sort(key=lambda r: ((r.get("category") or ""), (r.get("name") or "")))
        return rows

    def _resolve_release(self, module_id: str, build: int | None = None) -> tuple[dict, dict, dict]:
        index = self.refresh_index()
        listing = indexmod.listing_by_id(index, module_id)
        if listing is None:
            raise FileNotFoundError(f"No marketplace listing for {module_id}")
        if build is None:
            release = indexmod.latest_release(listing)
        else:
            release = None
            for item in listing.get("releases") or []:
                if int(item.get("build") or 0) == int(build):
                    release = item
                    break
        if release is None:
            raise FileNotFoundError(f"No published package for {module_id}")
        return index, listing, release

    def _download(self, index_url: str, release: dict, dest: Path) -> Path:
        url = indexmod.resolve_package_url(index_url or str(dirs.publisher_index_path()), release)
        if not url:
            raise FileNotFoundError("Listing has no package file.")
        dest.parent.mkdir(parents=True, exist_ok=True)
        if url.startswith("http://") or url.startswith("https://"):
            urllib.request.urlretrieve(url, dest)
            return dest
        src = Path(url)
        if src.exists():
            if src.resolve() != dest.resolve():
                shutil.copy2(src, dest)
            return dest
        raise FileNotFoundError(f"Package file not found: {url}")

    def install(
        self,
        module_id: str,
        build: int | None = None,
        *,
        allow_downgrade: bool = False,
    ) -> dict:
        module_id = dirs.slug(module_id)
        index, listing, release = self._resolve_release(module_id, build)
        candidate = int(release.get("build") or 0)
        current = self.installed_build(module_id)
        rec = self.installed_record(module_id)
        if rec and versions.same_or_older(candidate, current) and not allow_downgrade:
            raise ValueError(
                f"{listing.get('name')} is already on {versions.label_for(current)}. "
                "An older build cannot replace a newer one."
            )
        min_ver = listing.get("min_app_version") or release.get("min_app_version")
        if not app_supports(min_ver):
            raise ValueError(
                f"{listing.get('name')} needs Z's Multi Tool {min_ver} or newer "
                f"(this app is {APP_VERSION})."
            )
        dest = dirs.root() / "downloads" / f"{module_id}-build-{candidate}.zmod"
        index_url = self.catalog_url() or str(dirs.publisher_index_path())
        self._download(index_url, release, dest)
        manifest = package.unpack(
            dest,
            dirs.overlay_modules(),
            expected_sha=release.get("sha256"),
        )
        history = dirs.history_dir(module_id) / f"build-{candidate}.zmod"
        if dest.resolve() != history.resolve():
            shutil.copy2(dest, history)
        records = load_installed()
        records[module_id] = {
            "id": module_id,
            "name": manifest.get("name") or listing.get("name"),
            "build": candidate,
            "label": release.get("label") or versions.label_for(candidate),
            "origin": "marketplace",
            "relpath": manifest.get("relpath"),
            "sha256": release.get("sha256") or package.sha256_file(dest),
            "installed_at": _now(),
            "publisher": listing.get("publisher") or "official",
            "publisher_id": manifest.get("publisher_id") or listing.get("publisher_id"),
            "publisher_display": manifest.get("publisher_display") or listing.get("publisher_display"),
            "remote": manifest.get("remote") if isinstance(manifest.get("remote"), dict) else {},
            "python_dependencies": dict(manifest.get("python_dependencies") or {}),
            "python_dependency_urls": list(manifest.get("python_dependency_urls") or []),
            "installed_py_packages": list(manifest.get("installed_py_packages") or []),
            "native_pending_restart": bool(manifest.get("native_pending_restart")),
        }
        save_installed(records)
        return records[module_id]

    def update(self, module_id: str) -> dict:
        return self.install(module_id)

    def update_all(self, plugin_tools: list[dict] | None = None) -> list[dict]:
        results = []
        for row in self.rows(plugin_tools):
            if row.get("can_update"):
                results.append(self.install(row["id"]))
        return results

    def _deps_from_saved_zmod(self, module_id: str) -> dict:
        """Best-effort manifest read for installs predating dependency tracking."""
        candidates: list[Path] = []
        hist = dirs.history_dir(module_id)
        if hist.is_dir():
            candidates.extend(sorted(hist.glob("build-*.zmod")))
        downloads = dirs.root() / "downloads"
        if downloads.is_dir():
            candidates.extend(sorted(downloads.glob(f"{module_id}-build-*.zmod")))
        for path in reversed(candidates):
            try:
                with zipfile.ZipFile(path, "r") as zf:
                    manifest = json.loads(zf.read("manifest.json").decode("utf-8"))
                return {
                    "python_dependencies": dict(manifest.get("python_dependencies") or {}),
                    "installed_py_packages": list(manifest.get("installed_py_packages") or []),
                }
            except Exception:
                continue
        return {}

    def _purge_zmod_artifacts(self, module_id: str) -> list[str]:
        """Delete downloaded .zmod archives and rollback history for this module."""
        removed: list[str] = []
        downloads = dirs.root() / "downloads"
        if downloads.is_dir():
            for path in sorted(downloads.glob(f"{module_id}-build-*.zmod")):
                try:
                    path.unlink()
                    removed.append(str(path))
                except OSError as exc:
                    print(f"[Marketplace] Could not delete {path}: {exc}")
        history = dirs.root() / "history" / module_id
        if history.is_dir():
            try:
                shutil.rmtree(history)
                removed.append(str(history))
            except OSError as exc:
                print(f"[Marketplace] Could not delete {history}: {exc}")
        return removed

    def uninstall_many(
        self,
        module_ids: list[str],
        *,
        delete_packages: bool = False,
        prune_dependencies: bool = False,
    ) -> list[dict]:
        results = []
        for module_id in module_ids:
            results.append(
                self.uninstall(
                    module_id,
                    delete_packages=delete_packages,
                    prune_dependencies=prune_dependencies,
                )
            )
        return results

    def uninstall(
        self,
        module_id: str,
        *,
        delete_packages: bool = False,
        prune_dependencies: bool = False,
    ) -> dict:
        from core.marketplace import pydeps

        module_id = dirs.slug(module_id)
        rec = self.installed_record(module_id)
        if rec is None:
            raise ValueError("This module is included with the app and has no marketplace overlay to remove.")
        rel = (rec.get("relpath") or "").strip("/").replace("\\", "/")
        if rel and ".." not in rel.split("/"):
            target = dirs.overlay_modules().joinpath(*rel.split("/"))
            if target.exists():
                shutil.rmtree(target)
        removed_packages = self._purge_zmod_artifacts(module_id) if delete_packages else []
        records = load_installed()
        pruned_dependencies: list[str] = []
        if prune_dependencies:
            dep_rec = dict(rec)
            if not pydeps.dependency_names_from_record(dep_rec):
                dep_rec.update(self._deps_from_saved_zmod(module_id))
            peers = {k: v for k, v in records.items() if k != module_id}
            pruned_dependencies = pydeps.prune_exclusive_to_module(dep_rec, peers)
        records.pop(module_id, None)
        save_installed(records)
        return {
            "id": module_id,
            "name": rec.get("name"),
            "relpath": rel,
            "removed_packages": removed_packages,
            "pruned_dependencies": pruned_dependencies,
            "fell_back_to_bundled": any(t["id"] == module_id for t in discover.list_bundled_tools()),
        }

    def rollback(self, module_id: str, build: int | None = None) -> dict:
        module_id = dirs.slug(module_id)
        current = self.installed_build(module_id)
        history = [b for b in self.history_builds(module_id) if b < current]
        if not history:
            raise ValueError("No previous build is saved for rollback.")
        target_build = int(build) if build is not None else history[-1]
        if target_build not in history and target_build >= current:
            raise ValueError("Rollback must target an older saved build.")
        saved = dirs.history_dir(module_id) / f"build-{target_build}.zmod"
        if not saved.exists():
            raise FileNotFoundError(f"Saved build {target_build} is missing.")
        try:
            return self.install(module_id, target_build, allow_downgrade=True)
        except FileNotFoundError:
            manifest = package.unpack(saved, dirs.overlay_modules())
            records = load_installed()
            records[module_id] = {
                "id": module_id,
                "name": manifest.get("name") or module_id,
                "build": target_build,
                "label": versions.label_for(target_build),
                "origin": "marketplace",
                "relpath": manifest.get("relpath"),
                "sha256": package.sha256_file(saved),
                "installed_at": _now(),
                "publisher": "official",
                "python_dependencies": dict(manifest.get("python_dependencies") or {}),
                "installed_py_packages": list(manifest.get("installed_py_packages") or []),
            }
            save_installed(records)
            return records[module_id]

    def publish(self, module_id: str) -> dict:
        """Publish a bundled module.

        In a Developer Build the full developer.publisher is used so that
        Python dependency wheels, native asset packs, and dep-scanning are
        all active.  In a Public Build the lightweight core publisher is used
        (no external pip calls, no wheel bundling).
        """
        from core.marketplace.dev_loader import is_developer_build, load_publisher_from_disk

        increment = True
        if self.settings is not None:
            increment = bool(self.settings.get("marketplace_publish_increment_build", True))

        def _publish_with(mod):
            try:
                return mod.publish_by_id(module_id, increment_build=increment)
            except TypeError:
                return mod.publish_by_id(module_id)

        if is_developer_build():
            # The project copy wins so a publisher edit applies without a new exe.
            # A bundled developer.publisher is the fallback when that file is absent.
            try:
                mod, _path = load_publisher_from_disk()
                return _publish_with(mod)
            except FileNotFoundError:
                pass
            try:
                from developer import publisher as dev_pub

                return _publish_with(dev_pub)
            except ImportError:
                pass

        # Public build (or developer publisher genuinely missing): use the
        # lightweight core publisher which needs no external pip.
        return publisher.publish_by_id(module_id, increment_build=increment)

    def install_from_file(
        self,
        zmod_path: str | Path,
        *,
        allow_downgrade: bool = True,
    ) -> dict:
        """Install a .zmod from disk (sideload). Listing metadata is taken from the manifest."""
        path = Path(zmod_path).expanduser().resolve()
        if not path.is_file():
            raise FileNotFoundError(f"Package not found: {path}")
        manifest = package.read_manifest_from_zip(path)
        if manifest.get("submission"):
            raise ValueError("Submission packages cannot be installed directly. Publish or import via review.")
        module_id = dirs.slug(manifest.get("id") or path.stem)
        candidate = int(manifest.get("build") or 0)
        current = self.installed_build(module_id)
        if current and candidate and versions.same_or_older(candidate, current) and not allow_downgrade:
            raise ValueError(
                f"{manifest.get('name') or module_id} is already on build {current}. "
                "Pass allow_downgrade to replace with an older build."
            )
        min_ver = manifest.get("min_app_version")
        if not app_supports(min_ver):
            raise ValueError(
                f"{manifest.get('name') or module_id} needs Z's Multi Tool {min_ver} or newer "
                f"(this app is {APP_VERSION})."
            )
        manifest = package.unpack(path, dirs.overlay_modules())
        history = dirs.history_dir(module_id) / f"build-{candidate or 'sideload'}.zmod"
        if path.resolve() != history.resolve():
            shutil.copy2(path, history)
        records = load_installed()
        records[module_id] = {
            "id": module_id,
            "name": manifest.get("name") or module_id,
            "build": candidate,
            "label": manifest.get("label") or versions.label_for(candidate),
            "origin": "sideload",
            "relpath": manifest.get("relpath"),
            "sha256": package.sha256_file(path),
            "installed_at": _now(),
            "publisher": manifest.get("publisher") or "community",
            "publisher_id": manifest.get("publisher_id"),
            "publisher_display": manifest.get("publisher_display"),
            "remote": manifest.get("remote") if isinstance(manifest.get("remote"), dict) else {},
            "python_dependencies": dict(manifest.get("python_dependencies") or {}),
            "python_dependency_urls": list(manifest.get("python_dependency_urls") or []),
            "installed_py_packages": list(manifest.get("installed_py_packages") or []),
            "native_pending_restart": bool(manifest.get("native_pending_restart")),
        }
        save_installed(records)
        return records[module_id]
