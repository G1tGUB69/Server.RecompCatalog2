# Recomp Catalog 2: digest and how-to

Date: 2026-12-27. Location: `E:\#CLAUDE#\#lan\#LanCommander2\Server.RecompCatalog2`

## 1. Why

The LANCommander server plugin **Recomp Catalog** (`Server.RecompCatalog` 0.4.6, from
[LANCommander.Community](https://github.com/LANCommander/LANCommander.Community/tree/main/plugins/Server.RecompCatalog))
read the community feed
`https://raw.githubusercontent.com/tgeorgiadis/quiver-community-app-catalog/main/index.json`.
That feed is no longer updated. The catalog now lives behind Quiver Launcher's own API
(`https://cdn.quiverlauncher.com/v1/` and `https://api.quiverlauncher.com/api/v1`), whose
endpoints were found in the launcher's source
([quiver-launcher](https://github.com/QuiverLauncher/quiver-launcher), `packages/api/src/index.ts`).

**Recomp Catalog 2** is a copy of the original with the catalog retrieval replaced. Everything
else works the same way as before: list filters, release preview, download and normalization,
metadata, LCX import, re-import safety, package-update script, ROM management.

## 2. What was done

### Analysis
- Old feed: `index.json` → 4 lists (Nintendo, PlayStation, Xbox, Other Platforms), 232 apps, each
  with its GitHub repository.
- New API: paged, ~4,800 apps. **The app listing has no repository**, so it has to be joined with
  another document.
- Checked against live data: the old feed's apps are all `port` (plus 1 `game`) in Quiver, and
  every JSON field type matches the new C# models.

### New catalog client (`Providers/QuiverCatalogClient.cs`)
It joins three public documents:

| Data | Static CDN (tried first) | API (fallback) |
|---|---|---|
| Apps | `v1/catalog/added/1.json` + chained `cdn-<run>-<n>` pages (1,000 apps each) | `/apps?limit=100&sort=name&projectTypes=…` |
| Repositories | `v1/release-status.json` | `/release-status?limit=100` |
| Console names | `v1/facets.json` | `/facets` (optional) |

- If the API fails, the client retries on Quiver Launcher's fallback host
  (`famous-wildebeest-660.convex.site`).
- A partial CDN snapshot is never shown: the client switches to the API instead.
- Each Quiver app is mapped onto the unchanged catalog entry: name, project, repository/provider,
  folder, asset filter, files to add, icon, tags.
- Original platform = console maker (Nintendo / PlayStation / Xbox / Sega / Other Platforms).
- Target platforms = `supportedOS` plus the platform tags, as before.
- Default filter: `port,game` → **4,570 apps** (4,520 on GitHub).

### Identity and compatibility
- The catalog identity is keyed by Quiver's stable `catalogId`, which survives renames.
- The plugin writes the same custom fields as the original (`RecompCatalog.Identity`, `.Release`,
  `.UpdatePolicy`) and computes the same deterministic game ID. Games imported with the old plugin
  are therefore recognised when the repository and game name match.

### UI (`Pages/Index.razor`)
- New **More recomp** button: the whole catalog is loaded, so search and filters cover all of it;
  the list shows 50 entries and each click adds 50 more.
- Added to the details panel: original consoles, Quiver catalog id, and an **Open on Quiver** link.

### Rename

| | Old | New |
|---|---|---|
| Plugin ID | `dev.aaronpowell.lancommander.recompcatalog` | `community.lancommander.recompcatalog2` |
| Package / namespaces | `LANCommander.Community.Server.RecompCatalog*` | `LANCommander.Community.Server.RecompCatalog2*` |
| Page | `/Plugins/RecompCatalog` | `/Plugins/RecompCatalog2` |
| Config | `Plugins:RecompCatalog:FeedUrl` | `Plugins:RecompCatalog2:*` |

Because the IDs and routes differ, both plugins can be installed side by side.

### Standalone build
- The project no longer needs the original monorepo: its own `Directory.Build.props`,
  `Directory.Packages.props`, `global.json`, `NuGet.Config` and `build/Package-Plugin.ps1` were
  added.
- README, CHANGELOG (0.5.0) and LICENSE (MIT, original author credited) were updated.

### Tests and verification
- The old feed tests were replaced by `QuiverCatalogClientTests` (CDN, API fallback, fallback host,
  errors, project-type filter, cursors, identity, settings), using fixtures trimmed from real
  responses.
- The .NET 10 SDK (10.0.405) was installed in `C:\Users\GS_Bachelor_18\.dotnet`, without admin
  rights.
- Results:
  - **build OK**;
  - **106/106 tests pass**;
  - host-loading tests pass on the `.nupkg` itself (8/8).
- Not done yet: an install on a real LANCommander server.

## 3. Deliverable

`Server.RecompCatalog2\artifacts\LANCommander.Community.Server.RecompCatalog2.0.7.0.nupkg` (earlier versions are superseded)
(plus its `.sha256` file, SHA-256 `8487a4819e9b765d203881528cf746b124ccbe36457518fbe9eb390773941386`).
It contains the 4 plugin DLLs, the README and the LICENSE, and no host assembly.

## 4. How to

### Install in LANCommander (Server 2.2.1 or later)
1. **Settings → Plugins** → upload the `.nupkg`.
2. Restart the server.
3. Check the log for `Loaded plugin 'Recomp Catalog 2' (community.lancommander.recompcatalog2)`.
4. Sign in as an administrator → sidebar **Recomp Catalog 2**.

### Use it
1. Narrow the list with search, tag, original platform, target platform or import state. Click
   **More recomp** to show more entries.
2. **View details** → **Check release and prepare** → pick a Windows ZIP/EXE asset.
3. Look up or edit the metadata, then download and choose the executable.
4. Import. Optionally attach a ROM you own (also possible later with **Manage ROM**).
5. GitHub rate limit: set `GH_TOKEN` or `GITHUB_TOKEN` in the server's environment.

### Configure (optional, LANCommander configuration)
```json
{
  "Plugins": {
    "RecompCatalog2": {
      "ApiUrl": "https://api.quiverlauncher.com/api/v1",
      "CdnUrl": "https://cdn.quiverlauncher.com",
      "FallbackApiUrl": "https://famous-wildebeest-660.convex.site/api/v1",
      "ProjectTypes": "port,game",
      "PageSize": 50
    }
  }
}
```
- `ProjectTypes: "all"` also lists emulators and tools.
- An empty `CdnUrl` or `FallbackApiUrl` disables that host.
- An empty `ApiUrl` shows the "not configured" page.

### Rebuild the package
Run these in PowerShell:
```powershell
$env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"
cd "E:\#CLAUDE#\#lan\#LanCommander2\Server.RecompCatalog2"
.\build\Package-Plugin.ps1            # tests + pack + checks → artifacts\
```
- `-SkipTests` packs without running the tests.
- Before building a new version, bump `version.txt` and add a CHANGELOG entry.
- Build only: `dotnet build .\LANCommander.Community.Server.RecompCatalog2.slnx -c Release`.
- Tests only: `dotnet test .\LANCommander.Community.Server.RecompCatalog2.slnx -c Release`.

### Uninstall the SDK (if no longer needed)
Delete the folder `C:\Users\GS_Bachelor_18\.dotnet`.

## 5. Update 0.6.0: Quiver facet filters

- The filter bar now matches `https://cdn.quiverlauncher.com/v1/facets.json`:
  - **Console**: an "All <brand>" option per maker (Quiver's `maker:` filter), then each console;
  - **Genre**: the 21 canonical genres;
  - **Operating system**: Windows, Linux, macOS, Android, iOS, Unknown;
  - **Project type**: Port, Tool, Emulator, Game.
- Each option shows how many entries it keeps. Search, Tag and Import state are unchanged.
- The Console and Operating system filters replace Original platform and Target platform.
- Every project type is now loaded and the page starts on **Port**. Settings:
  `ProjectTypes` (default all) and `DefaultProjectType` (default `port`).
- Verified: build OK, 108/108 tests pass. The package is now version 0.6.0.
- The filter bar has not been looked at in a running LANCommander server.

## 6. Update 0.7.0: game images and scroll-back

- **Game images:** at import, the plugin downloads the recomp's art from Quiver's CDN and puts it in
  the LCX package as the game's media:
  - capsule → **Cover**, hero → **Background**, logo → **Logo**, header → **Grid**;
  - the app's artwork → **Icon**, only when it is an `.ico` file.
- An image that fails to download is skipped and reported in the progress; the import still
  completes. Re-importing updates the images instead of duplicating them.
- **View details:** clicking it far down the list scrolls back up to the details panel.
- Verified: build OK, 115/115 tests pass (7 new). Package version 0.7.0.
- Checked in a real LANCommander Server 2.2.1 (local, on port 1337), with plugin 0.7.0 installed:
  - the plugin loads and its page shows the facet filters with counts;
  - **View details** clicked deep in the list scrolls back to the details panel;
  - importing Banjo-Tooie: Recompiled gave the game a Cover, Background, Logo and Grid from Quiver.
    Icon stayed empty, as expected: that app's artwork is not an `.ico` file.
- Screenshots are in `Server.RecompCatalog2/docs/screenshots/` and in the README.

## 7. Known limits
- Only GitHub releases and Windows `.zip`/`.exe` assets can be imported. GitLab and Gitea apps are
  listed but cannot be imported.
- Releases still come from GitHub "latest release". Quiver's verified releases and their SHA-256
  checksums are not used yet.
- Quiver's API is not a documented public contract and may change. If it does, the page reports a
  failed load rather than showing stale data.
- A game whose name in Quiver differs from its name in the old feed is not matched with its copy
  imported by the old plugin. Check the import state before importing.
- Loading the catalog downloads about 12 MB of JSON (compressed in transit) at each page visit or
  **Reload**.
