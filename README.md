# Server.RecompCatalog2

**Recomp Catalog 2** is a LANCommander server plugin that browses the recompilation catalog of
[Quiver Launcher](https://quiverlauncher.com) and imports a GitHub release asset into LANCommander
as a game, via an LCX package and LANCommander's canonical importer.

It is the successor of [Recomp Catalog](https://github.com/LANCommander/LANCommander.Community/tree/main/plugins/Server.RecompCatalog)
(`Server.RecompCatalog` 0.4.6). That plugin read the community feed
`https://raw.githubusercontent.com/tgeorgiadis/quiver-community-app-catalog/main/index.json`, which
is no longer updated. Recomp Catalog 2 reads Quiver Launcher's public catalog API instead. **Only
the catalog retrieval changed**: browsing, list filters, release preview, download/normalization,
metadata, LCX import, re-import safety, package-update script and ROM management are the same code
as Recomp Catalog 0.4.6.

This project is not affiliated with, maintained by, sponsored by, or endorsed by Quiver Launcher
or its maintainers. It calls the same public, unauthenticated, read-only endpoints the launcher
uses, treats every answer as untrusted remote data, and does not bundle or mirror the catalog.

| | Recomp Catalog | Recomp Catalog 2 |
|---|---|---|
| Plugin ID | `dev.aaronpowell.lancommander.recompcatalog` | `community.lancommander.recompcatalog2` |
| Package ID | `LANCommander.Community.Server.RecompCatalog` | `LANCommander.Community.Server.RecompCatalog2` |
| Page | `/Plugins/RecompCatalog` | `/Plugins/RecompCatalog2` |
| Catalog | community feed (~230 apps, 4 lists) | Quiver catalog API (~4,500 ports and games) |
| Configuration | `Plugins:RecompCatalog:*` | `Plugins:RecompCatalog2:*` |

The two plugins have different IDs and routes, so they can be installed side by side.

## Screenshots

Taken on a local LANCommander Server 2.2.1 with plugin 0.7.0 installed.

| | |
|---|---|
| ![Catalog with Quiver's filters](Server.RecompCatalog2/docs/screenshots/01-catalog-filters.jpg) | ![Console filter: an "All <brand>" option, then each console, with counts](Server.RecompCatalog2/docs/screenshots/02-console-filter.jpg) |
| The catalog with Quiver's filters, starting on the Port project type | The Console filter: "All Nintendo", then each console, with entry counts |
| ![Nintendo 64 ports](Server.RecompCatalog2/docs/screenshots/03-nintendo-64.jpg) | ![Details panel after View details](Server.RecompCatalog2/docs/screenshots/04-view-details.jpg) |
| Filtered to Nintendo 64: 228 entries | **View details** clicked deep in the list: the page scrolls back to the details panel |
| ![Imported game with its cover](Server.RecompCatalog2/docs/screenshots/05-imported-cover.jpg) | ![Imported game's media](Server.RecompCatalog2/docs/screenshots/06-imported-media.jpg) |
| The imported game shows Quiver's capsule as its cover | Its media: Logo, Background, Grid and Cover, all from Quiver |

## Workflow

1. Load Quiver Launcher's catalog (CDN snapshot, API as fallback) and join each app with its
   repository.
2. Browse GitHub-backed entries in the LANCommander server UI with Quiver's own filters (console
   or brand, genre, operating system, project type), 50 at a time; **More recomp** shows the next
   page of the filtered list.
3. Resolve the latest GitHub release and select a Windows ZIP or EXE asset.
4. Look up and edit metadata.
5. Download, hash, and normalize the payload without executing it.
6. Select the primary executable.
7. Generate an LCX with deterministic game/archive IDs and source provenance, and import it.
8. Optionally attach a ROM you supply as a LANCommander redistributable (see [ROMs](#roms)).

ZIP normalization rejects rooted and traversal paths, limits download/expanded sizes, limits
entry counts and expansion ratios, and requires at least one executable. This is not a trust
guarantee: administrators must review upstream projects and release artifacts.

## How the catalog is read

The deprecated feed was an `index.json` pointing at one list per console maker, and each entry
named its GitHub repository. Quiver's API is organised differently: its app listing is paged and
does **not** include the repository. Recomp Catalog 2 therefore joins three public documents, the
same ones Quiver Launcher reads (see `packages/api/src/index.ts` in
[quiver-launcher](https://github.com/QuiverLauncher/quiver-launcher)):

| Data | First choice (static CDN) | Fallback (API) |
|---|---|---|
| Apps | `https://cdn.quiverlauncher.com/v1/catalog/added/1.json`, then each `cdn-<run>-<n>` cursor as `v1/catalog/added/<run>/<n>.json` (1,000 apps per file) | `https://api.quiverlauncher.com/api/v1/apps?limit=100&sort=name&projectTypes=…`, following `nextCursor` |
| Repositories | `https://cdn.quiverlauncher.com/v1/release-status.json` | `…/api/v1/release-status?limit=100` |
| Console names | `https://cdn.quiverlauncher.com/v1/facets.json` | `…/api/v1/facets` (optional) |

If the API itself gives no answer, a `499` or a server error, the same request is sent to the
fallback host Quiver Launcher uses (`https://famous-wildebeest-660.convex.site/api/v1`). A CDN
snapshot is used only when every page loads; otherwise the whole list is read from the API, so a
partial catalog is never shown.

Field mapping, from a Quiver app (`Entry`) to the plugin's catalog entry:

| Recomp Catalog entry | Quiver source |
|---|---|
| `name` | `name` (the game) |
| `project` | `projectName` (omitted when it repeats the name) |
| `repository`, `repositorySource` | `repository`, `provider` from the release status feed (`host` for Gitea/Forgejo) |
| `folderName` | `launcher.folderName` (the slug when empty) |
| `releaseAssetFilter`, `filesToAdd` | `launcher.releaseAssetFilter`, `launcher.filesToAdd` |
| `appIconUrl` | `artwork` |
| `tags` | `tags` |
| original platform (formerly the list name) | first of `makers`: Nintendo, PlayStation, Xbox, Sega, Other Platforms |
| target platforms (formerly from tags) | `supportedOS`, plus platform tags as before |
| new: catalog id, slug, consoles, genres, makers | `catalogId`, `slug`, `consoles` (ids, named by the facets), `genres`, all `makers` |

As with the old feed, apps without a repository are skipped, and only GitHub repositories can be
previewed and imported. Every project type is loaded; the page starts on the `port` project type
(the old feed's 232 entries are almost all ports), and the filter offers the other types.

## Game images

Each imported game gets Quiver's library art as its LANCommander media, packaged inside the LCX so
the server stores it like any other game image:

| Quiver (`libraryArt` / `artwork`) | LANCommander media type |
|---|---|
| `capsule` (portrait box art) | Cover |
| `hero` (wide background) | Background |
| `logo` (transparent title) | Logo |
| `header` (wide banner) | Grid |
| `artwork`, only when it is an `.ico` file | Icon |

Images are fetched over HTTPS from Quiver's CDN during the import, up to 20 MB each, with a
30-second timeout per image. An image that cannot be fetched or is not an image is skipped and noted
in the import progress; it never blocks the import. Re-importing the same game updates its media
rather than adding copies, since each media id is derived from the repository, game name and type.

![The imported game's media in LANCommander](Server.RecompCatalog2/docs/screenshots/06-imported-media.jpg)

## Filters

The filter bar mirrors `https://cdn.quiverlauncher.com/v1/facets.json`, the facet list Quiver
Launcher's own catalog uses. Each option shows how many loaded entries it keeps.

| Filter | Facet | Matches |
|---|---|---|
| Search | — | title, project, repository, tags (unchanged) |
| Tag | — | the entry's tags (unchanged) |
| Console | `consoles` (id, name, brand) | "All Nintendo" keeps every app of a brand (`maker:Nintendo`, as Quiver's `console` parameter); a console keeps apps of that console id |
| Genre | `genres` | canonical genre ids of the app's games |
| Operating system | `operatingSystems` | the app's `supportedOS` |
| Project type | `projectTypes` | `port`, `tool`, `emulator`, `game` |
| Import state | — | LANCommander import state (unchanged) |

Clicking **View details** far down the list scrolls back to the details panel (and moves keyboard
focus there), so the selected project is always in view.

The Console and Operating system filters replace the former Original platform and Target platform
filters. When `facets.json` cannot be read, the lists are built from the loaded entries instead.

## Installation

The plugin is distributed as a NuGet package (`.nupkg`). It needs LANCommander Server `2.2.1` or
later (see [Host load-context prerequisite](#host-load-context-prerequisite)).

1. Build the package (see [Building the package](#building-the-package)) or take it from whoever
   built it, with its `.sha256` file, and verify the hash:

   ```powershell
   $package = 'LANCommander.Community.Server.RecompCatalog2.0.7.1.nupkg'
   $expected = (Get-Content "$package.sha256").Split(' ')[0]
   (Get-FileHash $package -Algorithm SHA256).Hash.ToLowerInvariant() -eq $expected
   ```

2. Open **Settings → Plugins** in LANCommander and upload the `.nupkg`.
3. Restart the server to activate the staged installation or update, and check that it logs
   `Loaded plugin 'Recomp Catalog 2' (community.lancommander.recompcatalog2)`.
4. Sign in as an administrator: the sidebar gains a **Recomp Catalog 2** entry.

Imported games, their archives, and their Package scripts are stored by LANCommander, so they are
kept when you upgrade or remove the plugin.

### Coexistence with Recomp Catalog

Recomp Catalog 2 writes the same game custom fields as Recomp Catalog (`RecompCatalog.Identity`,
`RecompCatalog.Release`, `RecompCatalog.UpdatePolicy`) and computes the same deterministic game ID
from the repository and game name. Games imported with Recomp Catalog are therefore recognised
when Quiver lists the same repository under the same game name: they show as imported (current,
update available, or release unknown) and are never imported a second time. Their catalog identity
differs (the old one was keyed by the feed URL), so a game whose Quiver name differs from the old
feed's name is not matched and could be imported again: check the import state before importing a
game you already have.

You can keep Recomp Catalog installed, or remove it: its imported games stay in LANCommander.

## Building the package

Requirements: the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`global.json`
pins `10.0.100` with `latestFeature` roll-forward) and access to nuget.org for the
`LANCommander.SDK`, `LANCommander.Server.Plugins` and `LANCommander.Server.UI` `2.2.1`
packages (compile-time only).

From this folder:

```powershell
.\build\Package-Plugin.ps1
```

The script runs the unit tests, packs the plugin in Release, checks that the package carries the
four private assemblies under `lib/net10.0/` and no host assembly, and writes the `.nupkg` and its
`.sha256` to `artifacts`. `-SkipTests` packs without the tests. The version comes from
`version.txt`; increment it for each test build so package caches and update detection see a new
package, and never reuse a version for different bytes.

Plain `dotnet pack` produces the same layout without the checks:

```powershell
dotnet pack .\LANCommander.Community.Server.RecompCatalog2\LANCommander.Community.Server.RecompCatalog2.csproj -c Release -o artifacts
```

Build and test:

```powershell
dotnet build .\LANCommander.Community.Server.RecompCatalog2.slnx -c Release
dotnet test .\LANCommander.Community.Server.RecompCatalog2.slnx -c Release
```

The host packages are referenced with `ExcludeAssets="runtime"` and `PrivateAssets="all"`, so they
are compile-time only. Plugin output contains the plugin plus its private
`LANCommander.Community.Server.RecompCatalog2.Core`,
`LANCommander.Community.Server.RecompCatalog2.Infrastructure`, and
`LANCommander.Community.Server.RecompCatalog2.Providers` assemblies, but no host or Radzen
binaries. This is required: the server must provide the already-loaded copies so contract types and
Razor controls keep a single identity across the plugin's isolated load context.

## Configuration

Every key is optional; the defaults read Quiver Launcher's public catalog.

```json
{
  "Plugins": {
    "RecompCatalog2": {
      "ApiUrl": "https://api.quiverlauncher.com/api/v1",
      "CdnUrl": "https://cdn.quiverlauncher.com",
      "FallbackApiUrl": "https://famous-wildebeest-660.convex.site/api/v1",
      "ProjectTypes": "all",
      "DefaultProjectType": "port",
      "PageSize": 50
    }
  }
}
```

| Key | Meaning |
|---|---|
| `ApiUrl` | Quiver catalog API base, absolute HTTPS. Empty shows the explicit unconfigured state. |
| `CdnUrl` | Static CDN tried first. Empty disables it and reads every page from the API. |
| `FallbackApiUrl` | Same API on another host, asked when `ApiUrl` fails. Empty disables it. |
| `ProjectTypes` | Comma-separated Quiver project types to load: `port`, `game`, `tool`, `emulator`. `all` or empty (default) loads every type. |
| `DefaultProjectType` | Project type filter the page starts on (default `port`); empty starts on all types. |
| `PageSize` | Entries shown at first and added by each **More recomp** (1–1000). |

A non-HTTPS `CdnUrl` or `FallbackApiUrl` is ignored. The whole catalog is loaded once per page
visit or **Reload** (about 12 MB of JSON from the CDN, compressed in transit), so search and every
filter apply to the full catalog; **More recomp** only pages the display.

GitHub release lookups use `GH_TOKEN` or `GITHUB_TOKEN` from the server's environment when
present. The token is attached only to `api.github.com` requests and is never written to disk or
included in LCX metadata. Public repositories require no token permissions; a fine-grained token
with public-repository access is sufficient. Unauthenticated public-repository lookup remains
supported at GitHub's lower rate limit. When the API rejects a token or exhausts a rate limit,
the plugin reports an actionable error and includes the reset time when GitHub provides one.

The import boundary is the host-provided `IPackageImporter.ImportStreamAsync`, which reuses the
same import context, queue preparation, archive storage, and persistence path as the server API.
The plugin uses only `LANCommander.Server.Plugins` contracts (`IPackageImporter`,
`IMetadataLookup`, `IGameProvider`, `IGameVersionProvider`, and `IRedistributableProvider`) and
never writes game/archive rows directly. The imported package carries the
catalog identity, exact release identity, and serialized update policy so later catalog refreshes
can classify existing games without title matching.

## Server plugin

`LANCommander.Community.Server.RecompCatalog2` is the server-side plugin. It registers an
`IServerRouteAssemblyExtension` and an `IServerNavigationExtension`, and serves an
administrator-only catalog browser at `/Plugins/RecompCatalog2`.

The browser loads the Quiver catalog into a searchable view and supports deterministic tag,
console/brand, genre, operating-system, project-type and import-state filters (see [Filters](#filters)). Selecting an entry shows its catalog
provenance, repository, project, tags, consoles, platform information and Quiver catalog id, with
links to the repository and to the app's page on quiverlauncher.com. "Check release and prepare"
resolves the latest GitHub release and lists selectable Windows ZIP/EXE assets without downloading
them.

Catalog entries have a canonical identity built from the catalog location
(`https://api.quiverlauncher.com/api/v1/apps`, constant whichever host served it), the source
(`quiver`), the repository provider/path, and Quiver's stable catalog id (`qcat_…`), which
survives renames of the app, its folder and its slug. LANCommander games are matched by the
`RecompCatalog.Identity` custom field; packages produced by the plugin write that field plus the
exact `RecompCatalog.Release` identity and serialized `RecompCatalog.UpdatePolicy`. Packages that
predate those fields are detected conservatively by their deterministic game ID, but their exact
imported release is reported as unknown rather than guessed from a display name.

The browser distinguishes never imported, imported/current, update available, imported release
unknown, and state-check failure. Initial browsing only reads LANCommander game/custom-field/version
state and does not call release providers per entry. A release check is explicit and compares exact
provider, repository, tag, selected asset name, and asset URL identity. A difference is reported as
an available update without assuming arbitrary tags are SemVer or claiming which tag is newer.

### Re-import safety

The browser only imports **new games**. For each selected release asset, it shows one of these
outcomes before download:

- The exact provider/repository/tag/asset name/asset URL is already imported: preparation is
  disabled. A stale or concurrent request for that same release is a successful **no-op**, not
  another import; it does not build an LCX, call the importer, or change game/archive/metadata rows.
- The existing game has a different release or asset: an **update available** warning is shown,
  and replacement import is disabled. Use the existing game's LANCommander Package-script
  update workflow rather than importing another game or replacing its metadata.
- The imported release is unknown (including legacy packages), multiple games match the catalog
  identity, or host state cannot be verified: import is blocked with an explicit warning.

Existing-game replacement is deliberately unsupported here: a warning explains that re-import
could overwrite locally edited metadata. There is no force/overwrite button or implicit consent.
This conservatively protects all existing metadata, without claiming to detect individual local
edits or relying on importer merge behavior.

Immediately before package building, the plugin rereads LANCommander state inside a shared,
in-process import gate. Concurrent browser sessions on the same server cannot both pass the
new-game check. The canonical catalog identity matches games even when their local title or
catalog display name changes; deterministic legacy IDs remain a fallback. This is not a database
transaction or distributed lock: imports made outside this plugin or on another server process
are not serialized. End-to-end client installation, host merge behavior, and cross-process races
still require separate acceptance testing against a disposable LANCommander instance.

Run the focused, offline re-import acceptance tests (using the built host assemblies described above):

```powershell
dotnet test .\LANCommander.Community.Server.RecompCatalog2.Tests\LANCommander.Community.Server.RecompCatalog2.Tests.csproj --filter "FullyQualifiedName~CatalogImportSafetyTests|FullyQualifiedName~CatalogBrowserTests|FullyQualifiedName~PluginServiceRegistrationTests" --nologo --verbosity quiet
```

These tests use in-memory host state and importer callbacks; they do not deploy the plugin or
connect to a live LANCommander database.

Selecting a release asset creates a reviewable import preparation containing immutable catalog and
release provenance plus the future Package-script policy: repository provider/path, release asset
filter, selected asset, archive format, and normalization behavior. Metadata lookup is then
explicitly invoked through LANCommander's configured `MetadataService`/`IMetadataProvider`
implementations. The operator can edit every imported metadata field, either from catalog-seeded
defaults or after explicitly applying a lookup result. Lookup never overwrites the draft
automatically, and a zero-result search displays an explicit empty state with guidance to shorten
the query or continue with manual entry. Catalog and release provenance remain read-only and
separate from the editable metadata draft.

After review, the plugin downloads the selected release asset into controlled temporary storage,
enforces the plugin's compressed-size, expanded-size, entry-count, expansion-ratio, path, and
symbolic-link safety checks, and normalizes ZIP or single-EXE releases without executing them. The
administrator explicitly chooses the primary executable when several candidates exist. The plugin
then builds an LCX carrying the edited metadata and immutable provenance, and streams it through
LANCommander's canonical import pipeline (`IPackageImporter`). Temporary downloads and LCX files are removed on
discard, successful import, component disposal, and failed preparation.

The generated LCX also includes a deterministic game `Package` script. LANCommander's existing
package schedule can run it to compare the newest archive version of the imported game with the
repository's latest GitHub release tag, select an asset using the saved filter/name/format policy,
and return `New-Package` only when a different release is available. The script validates that the
saved executable path still exists in the new payload before returning an update.

The plugin does not bundle a catalog snapshot. Quiver's catalog is treated as untrusted remote
input: invalid URLs, HTTP errors, malformed documents, empty catalogs, and release lookup failures
are displayed to the administrator rather than silently replaced with stale data.

### ROMs

Most recomps need a dump of the original game at runtime. The plugin never downloads, bundles, or
locates ROMs; the administrator supplies one they own. During import, the **ROM** card offers
**No ROM**, **Upload ROM**, or **Use stored ROM**. For a game that is already imported, select it
and use **Manage ROM** to attach, change, or remove its ROM without re-importing.

- **Upload:** the file is streamed from the browser (up to 512 MiB) into temporary storage.
  N64 dumps in v64 or n64 byte order are converted to z64 (big-endian); other formats are kept as
  is. The SHA-1 and SHA-256 are shown so you can compare them with the hashes the project expects.
  The plugin packages the ROM as a redistributable LCX and imports it through `IPackageImporter`. Its
  ID is derived from the SHA-256, so uploading the same dump again reuses the existing
  redistributable. Its name, `ROM: <label> [<sha256 prefix>]`, must be unique.
- **Stored:** pick an existing ROM redistributable that this plugin created (recognised by its
  notes), so one dump can serve several games.
- **Placement:** set the file name the recomp expects (for example `mm.n64.us.1.0.z64`) and the
  folder relative to the install directory. The folder defaults to the primary executable's
  folder, which is where portable N64 recomps keep their data. Rooted paths, `..` segments, and
  invalid or reserved Windows names are rejected.

The placement is stored as the redistributable's per-game options on the game's latest version,
and LANCommander carries the options forward to new versions created by package updates. A game
has at most one plugin ROM; redistributables you added by hand are left alone. Removing a ROM
from a game keeps the stored redistributable.

On each client, the redistributable's DetectInstall script reports it installed only when the
target file exists with the expected SHA-256. Otherwise the client downloads the ROM and the
Install script verifies its hash, checks that the target resolves inside the install directory,
and copies it there. Both scripts use `Get-RedistributableOptions` to read the game's placement.

If the game imports but the ROM step fails, the game is kept and the page explains that the ROM
was not attached; use **Manage ROM** to retry.

The import boundary is the host-provided `IPackageImporter.ImportStreamAsync`, which reuses the
same import context, queue preparation, archive storage, and persistence path as the server API.
The plugin uses only `LANCommander.Server.Plugins` contracts (`IPackageImporter`,
`IMetadataLookup`, `IGameProvider`, `IGameVersionProvider`, and `IRedistributableProvider`) and
never writes game/archive rows directly.

The navigation entry only controls visibility. Access is enforced by the server from the page's
`[PluginAccess(PluginAccessLevel.Administrator)]` declaration, and a plugin page that declares
nothing is administrator-only by default.

### Host load-context prerequisite

LANCommander's plugin load context treats `LANCommander.SDK`, `LANCommander.Server.Plugins`, and
`LANCommander.Server.UI` as shared host assemblies, so the plugin resolves the server's
already-loaded copies instead of loading second ones. The server must be LANCommander
`2.2.1` or later; older hosts fail to activate this build.

## Known gaps

- Only GitHub releases and Windows `.zip`/`.exe` assets are supported; Quiver apps hosted on
  GitLab or Gitea/Forgejo are listed but cannot be previewed or imported.
- GitHub's latest release endpoint is the only release provider/strategy. Quiver's own verified
  releases and their SHA-256 checksums (`/apps/<slug>/releases`) are not used yet.
- Quiver's API is undocumented as a public contract and may change; the plugin reports a failed
  load rather than showing stale data.
- Catalog icons and extra file acquisition are not embedded in the LCX.
- ROMs must be supplied by the administrator. The plugin cannot know each recomp's expected ROM
  file name or hash, so the administrator enters the file name and checks the hashes. ROM
  installs use Windows client scripts only.
- The operator must assess upstream licensing and supply-chain trust.
- LCX timestamps are assigned by LANCommander packaging APIs, so IDs are deterministic but the
  package is not byte-for-byte reproducible.

## License

[MIT](Server.RecompCatalog2/LICENSE).

Thanks to Aaron Powell, who wrote Recomp Catalog, the plugin this one builds on. The original copyright notice is kept in the license, as MIT requires.
