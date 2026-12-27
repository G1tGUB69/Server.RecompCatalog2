# Changelog

## 0.7.2

- **Security:** fixed a PowerShell injection in the generated "Check upstream release" script. An
  executable name containing a typographic quote (U+2018 to U+201B) could end its string and run
  commands on the server. Every quote PowerShell recognises is now escaped.
- Games imported with an earlier version keep their old script, and the plugin does not re-import
  existing games. In LANCommander, check their "Check upstream release" script for typographic
  quotes, and delete the script if a value contains one.

## 0.7.1

- Credits reworded as thanks to Aaron Powell, author of Recomp Catalog (plugin author line, package metadata, README). The MIT copyright notice is unchanged.

## 0.7.0

- Imported games get Quiver's library art as LANCommander media: capsule as Cover, hero as
  Background, logo as Logo, header as Grid, and the app's `.ico` artwork as Icon. Images are
  packaged in the LCX; one that cannot be downloaded is skipped without failing the import.
- **View details** scrolls back up to the details panel when the entry was picked far down the list.

## 0.6.0

- Filters now mirror Quiver's `v1/facets.json`: console (with an "All <brand>" option per maker,
  matching Quiver's `maker:` filter), genre, operating system and project type, each option with
  its entry count. They replace the Original platform and Target platform filters; search, tag
  and import state are unchanged.
- Load every project type (`ProjectTypes` default is now all) and start the page on `port`
  (`Plugins:RecompCatalog2:DefaultProjectType`).
- Catalog entries carry console ids, genres and every maker; filter lists fall back to the loaded
  entries when the facets cannot be read.

## 0.5.0

First release of **Recomp Catalog 2**, forked from Recomp Catalog 0.4.6
(`LANCommander.Community.Server.RecompCatalog`).

- Read the recompilation catalog from Quiver Launcher's public catalog API instead of the
  deprecated community feed (`tgeorgiadis/quiver-community-app-catalog`, no longer updated):
  CDN snapshot (`cdn.quiverlauncher.com/v1/catalog/added/…`) first, API `/apps` pages as fallback,
  repositories from the release status feed, console names from the facets, and Quiver
  Launcher's fallback host when the API fails.
- Map Quiver apps onto the unchanged catalog entry model; original platform from the console
  maker, target platforms from `supportedOS`; list `port` and `game` projects by default
  (`Plugins:RecompCatalog2:ProjectTypes`).
- Key the catalog identity by Quiver's stable catalog id; keep the `RecompCatalog.*` custom
  fields and deterministic game IDs so games imported with Recomp Catalog are recognised.
- Page the entry list with a **More recomp** button (`Plugins:RecompCatalog2:PageSize`, default
  50); search and filters still apply to the whole catalog.
- Show the original consoles and Quiver catalog id, and link to the app's Quiver page.
- New identity so it installs beside Recomp Catalog: plugin ID
  `community.lancommander.recompcatalog2`, package ID
  `LANCommander.Community.Server.RecompCatalog2`, page `/Plugins/RecompCatalog2`, configuration
  section `Plugins:RecompCatalog2`.
- Standalone build: own `Directory.Build.props`, `Directory.Packages.props`, `global.json`,
  `NuGet.Config` and `build/Package-Plugin.ps1` (no monorepo scripts needed).
- Unchanged: release preview, download and normalization, metadata lookup, LCX import,
  re-import safety, package-update script and ROM management.

## 0.4.6 and earlier

See the Recomp Catalog changelog in
https://github.com/LANCommander/LANCommander.Community/tree/main/plugins/Server.RecompCatalog.
