# Recovering an already published release (v1.2.1)

If a local rebuild differs from an existing published package, select the affected module/version in Bulk publish and click **Catalog published versions**. Confirm that you want to list the ORIGINAL GitHub assets, not your local changes. The publisher downloads the release and signature, verifies the original publisher key, ID, version and release channel, then updates the online catalog. It does not replace or re-sign any remote asset or local file. An existing conflicting catalog entry is not overwritten. For a genuine code update, increase the version in the module manifest and .csproj, rebuild, scan, select only the new version, sign and publish it. Use the original public key for recovering old releases.

# Z Publisher Studio 1.2 — Publishing Guide

## Current merged module inventory

Publisher Studio lists the active publishable modules, not their retired standalone predecessors. The four legacy source manifests retained in this source tree are intentionally hidden from publishing because their implementation is compiled into the replacement module:

- **Emulator** → **Gaming Center** (`gaming-hub`). Emulator source files are linked into `ZGamingHub.csproj` and exposed by the Gaming Center ROM/emulation workspace.
- **Game Server Manager** → **Gaming Center** (`gaming-hub`). Server setup, console and management source files are linked into `ZGamingHub.csproj` and exposed by its Servers workspace.
- **Image Studio** → **Conversion Studio** (`media-converter-studio`). The unified conversion workspace includes image formats, image adjustments, crop/preview, contact sheets and GIF workflows through the shared conversion engine.
- **Process Commander** → **System Center** (`system-monitor`). Process management, profiles and rules are compiled from the former Process Commander source into `ZSystemMonitor.csproj` and opened from System Center.

**Media Downloader** is also consolidated, but it no longer has a separate source manifest: its implementation lives under `Modules/MediaCenter/Downloader` and is compiled into **Media Center** (`media-player`). Its old package ID is blocked from publication to avoid a second standalone listing.

The Publisher scan log now reports these mappings instead of only saying that four modules were hidden. Keep the legacy source folders that are linked by replacement projects; deleting those folders would break the merged builds.

## Recommended: bulk publishing
1. Build packages in Build & inspect, using All supported native modules. Confirm the build summary has zero failures. If you already built your ten modules successfully, keep those packages; no rebuild is required for this publisher-only update.
2. In Signing, confirm Publisher ID and both existing PEM paths. Generate keys only if you do not have a pair. In GitHub release, confirm repository, stable/beta channel and optional shared release notes. Check GitHub login.
3. Open 05 Bulk publish. Scan Packages discovers validated archives in the source root Packages folder. Review the names and versions. Select all (or check individual rows); select only one version per module. Previous build outputs may also appear.
4. Enter your signing passphrase once on the bulk tab, click Sign selected and confirm. This signs and verifies each selected package. Already valid signatures are skipped; invalid or stale ones are not overwritten. Use Verify selected if you want to recheck all signatures.
5. Click Publish selected, review the module list and destination, and confirm. It creates drafts, verifies the remote package and signature, then publishes. Matching existing releases are reused; different content under an existing version fails. No assets are overwritten.
6. Click Update online catalog, review and confirm. This downloads the current native-index.json from main, verifies the published releases again, assigns each new version the next build number, and commits the verified listings. The remote file SHA protects against concurrent edits. Existing metadata/history is kept, and unchanged listings are skipped. The old Python index is not touched. The online native index must already exist. If the catalog upload fails, select failed rows and retry; a conflict reloads the current remote index.
7. Refresh the ZMT Marketplace and trust your public key for each module. Install and test.

Save publisher preferences remembers the Publisher ID, key file locations, repository, channel and local index path; passphrases, tokens and key contents are never saved. The currently detected source root takes priority so you do not accidentally publish packages from an older extracted source folder.

Bulk operations continue after individual failures. Select failed chooses failed rows for retry. A partially uploaded draft may require manual inspection on GitHub before retrying. Rebuilding can change the package hash even if source is unchanged; do not rebuild or overwrite an already published version. Increment the version for new content.

## Alternative: single-package workflow

## 1. First-time setup
Install the .NET 8 SDK and GitHub CLI (https://cli.github.com/).
In PowerShell, run `gh auth login` and choose GitHub.com, HTTPS and browser authentication. Use an account with write access to Zyvelia/zmt-marketplace.
Open ZMT.bat and choose 5 — Open Publisher Studio.

## 2. Create your signing keys (once)
Open 02 Signing. Publisher ID defaults to `zyvelia`. If you already published with another ID, keep using that original ID.
The default key folder is `%LOCALAPPDATA%\ZPublisherStudio\Keys` (outside the source project).
- Private PEM: publisher-private.pem
- Public PEM: publisher-public.pem

Click Default key paths if needed. Open default key folder creates and opens the standard folder in Explorer. You can also use Browse to select existing keys, or enter two unused full file paths to create a new pair.
Enter a strong, unique passphrase of at least 12 characters. The counter shows whether the minimum length is met. Click Generate key pair and confirm the two paths. Missing folders are created automatically. Existing files are never overwritten.

If both key files already exist, do not generate again. Reuse the same pair for all your modules and future updates. If only one file exists, locate the matching file before proceeding.

Keep the private PEM and its passphrase in secure backups outside your project. Never upload either to GitHub. The public PEM is safe to distribute. Share its fingerprint over an independent trusted channel. Losing the private key or passphrase means you cannot sign future updates with that key; users would need to trust a replacement key.

## 3. Build modules
Open 01 Build & inspect. Select the source root (Browse selects Build_ZMods.ps1). Click Scan modules, choose a module or All supported native modules, then Build selected. The output is in the source root's Packages folder. Building does not install or publish a module.
Use Browse under Package inspector to choose one .zmod. Click Validate contents. Confirm the name, ID and version are correct.

## 4. Sign and verify
Return to 02 Signing. Check the correct publisher ID and the two key paths. Re-enter the private key passphrase and click Sign package. The passphrase is cleared from the input after submission and is not saved. A detached .zmod.sig.json file is created beside the package.
Click Verify signature. Do not publish if verification fails. If a signature already exists, verify it first. The app refuses to overwrite signatures; if rebuilding unpublished content, move the old signature aside before signing the new package. For an already published version, increment the module version and build number rather than overwriting a release.

## 5. Create a release
Open 03 GitHub release. Repository: Zyvelia/zmt-marketplace. Select stable or beta. Enter release notes. Click Check GitHub login, then Create signed draft. This uploads the package and signature to a GitHub draft.
Click Open releases. Review the correct tag, files and release notes, then publish the draft on GitHub. Existing release assets are never overwritten.
Repeat steps 3–5 for each module, or use Bulk publish above. Use the same signing keys and publisher ID.

## 6. Update the marketplace index
Before editing, download the latest native-index.json from:
https://github.com/Zyvelia/zmt-marketplace/blob/main/native-index.json
Use the raw/download option to save the actual JSON file to a local working folder. Do not use the old Python index.json. For a brand-new catalog only, you can choose a new native-index.json path instead. Never start from an empty file if there are already published native listings.

Open 04 Storefront & catalog. Browse to the local native-index.json. Set a positive build number (1 for the first release of each module; increase for updates), listing description, and optional artwork, screenshots, publisher profile and featured status. Verify the selected package, publisher ID and channel are still correct. Click Verify published assets and update index. This checks the published assets and updates the selected local index, retaining prior native releases. Use the same file for each module, so all listings accumulate.

Upload/commit the updated native-index.json to the root of the marketplace repository on main. This step is manual when using the single-package workflow. The Bulk publish tab offers automatic catalog upload. Do not upload your private key or replace the legacy index.json. If another publisher changed the hosted index in the meantime, reconcile changes before uploading.

## 7. Install and test in ZMT
Open the main ZMT client, refresh Marketplace, and select the module. If your existing saved catalog URL points to the old index, use the native URL:
https://raw.githubusercontent.com/Zyvelia/zmt-marketplace/main/native-index.json
Click Trust public key, choose publisher-public.pem, and compare the displayed fingerprint with the trusted publisher fingerprint. Confirm trust for that module. Click Download & install (or Verify & update / repair). Restart ZMT if requested. Test the actual module before publishing additional updates.

## Troubleshooting
- Passphrase too short: enter 12 or more characters in the masked field, not in a path field. Do not share the passphrase in screenshots or logs.
- No PEM files: generate a pair once; default paths are automatically filled. Open default key folder shows where the generated files belong.
- Existing PEM files: reuse them; browse to your previous files if they are elsewhere. Do not delete old keys to clear an error.
- Only one PEM file: recover the matching key from backup before proceeding.
- GitHub authentication error: run gh auth login on your PC and check repository write access.
- Draft cannot be indexed: publish the draft first, then verify published assets.
- Index already contains this version/build: publish a new version and use a higher build number.
- No listings in ZMT: confirm the native-index.json was uploaded to main and ZMT uses the native catalog URL. Refresh the marketplace.

Remember: Build → Inspect → Sign → Verify → Draft → Publish on GitHub → Update and upload index → Test install.


## Empty path error
If a file path is empty, use Browse package directly in Signing or Browse in Package Inspector. Select a built .zmod, not a PEM or a folder. Verify that both PEM paths point to existing files. Missing input is reported by field name before signing.

Build and select a .zmod package before signing or publishing. If you built all modules, choose the specific package you want to publish; the program never guesses which module you intended. Missing paths do not clear your passphrase.

## Module build failed
Use Open build log on Build & inspect. The report includes both compiler output and PowerShell errors. Look for the first error CS, NU or MSB code. You can also build one module using the module dropdown instead of All supported native modules. Do not sign an old package left from an earlier build. Reports are saved locally in %LOCALAPPDATA%\ZPublisherStudio\BuildLogs after the build process exits normally (including nonzero exit). Review personal paths before sharing.

## Repository Manager (v1.2.2)

1. Set the correct repository in GitHub release. Open Repository, then Refresh releases. GitHub CLI must be authenticated with release and contents write permissions. The browser lists canonical native releases with exactly the matching .zmod and .sig.json assets; incomplete drafts, mixed assets and legacy releases are excluded. It is intentionally not a general-purpose GitHub release deleter.
2. Select releases using Ctrl/Shift or Select all. Backup selected downloads the package, signature and release metadata into %LOCALAPPDATA%\ZPublisherStudio\RepositoryBackups. Backup checks package structure, identity, asset size and GitHub digest where present; it does not certify an old signing key. Publish selected drafts requires signature verification using your current public PEM; then use bulk catalog recovery to list them.
3. Unlist selected versions removes catalog entries without deleting releases. Remove missing release listings checks the complete release inventory for absent tags (including legacy and incomplete releases when determining presence). Clear native catalog only empties native-index.json; it never deletes the legacy index.json.
4. Delete selected releases requires the exact displayed confirmation phrase, for example DELETE 2 RELEASES Zyvelia/zmt-marketplace. Reset native marketplace requires RESET NATIVE Zyvelia/zmt-marketplace. All selected assets and the original native index are backed up before deletion. Check Also delete associated Git tags if you intend to reuse version tags. The default keeps tags. Reset empties the native catalog only when all selected releases were deleted and no managed native releases remain; otherwise it prunes successful deletions only. It does not delete unrelated releases or packages. Reuse versions only in development; after public distribution bump versions/builds instead.
5. Local cleanup: Scan local packages, select generated .zmod files, then Move selected to backup. The package and any detached signature are copied, hash-checked and removed from Packages. No source, installed modules or keys are removed. Open backups to recover a file manually. Rebuild and sign again as needed.
6. Version increment: choose Patch, Minor or Major, then choose the module manifest.json inside Modules. Review the exact old/new version, type the confirmation phrase. The tool backs up the manifest and .csproj and updates both matching versions. It does not change existing archives or remote releases. Rebuild, sign, publish and catalog the new version. Some source regression checks with hard-coded baseline versions may need updating after a deliberate bump.

All destructive operations are separate from bulk publishing, require typed confirmation, and are never run on startup. Remote actions are not atomic: deletion may succeed before a tag or catalog update fails. Read the report, refresh and reconcile the saved original/updated index before retrying. Catalog writes use the fetched GitHub blob SHA; concurrent changes cause failure rather than silent overwrite. Local backups do not recreate original GitHub release IDs, tags or timestamps automatically. A reset does not reset installed clients' anti-downgrade state; production versions and build numbers should always increase.
