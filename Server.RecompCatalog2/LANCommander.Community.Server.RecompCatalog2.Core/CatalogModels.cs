using System.Text.Json.Serialization;

namespace LANCommander.Community.Server.RecompCatalog2.Core;

// ---------------------------------------------------------------------------------------------
// Quiver Launcher public catalog API (https://api.quiverlauncher.com/api/v1) and its static CDN
// snapshots (https://cdn.quiverlauncher.com/v1/...). Only the fields this plugin uses are mapped;
// unknown fields are ignored. Shapes follow the public DTOs of the Quiver Launcher repository
// (packages/api/src/index.ts) and the live responses.
// ---------------------------------------------------------------------------------------------

/// <summary>A cursor page as the Quiver API and CDN return it: <c>{ items, nextCursor, isDone }</c>.</summary>
public sealed record QuiverPage<T>
{
    [JsonPropertyName("items")]
    public IReadOnlyList<T> Items { get; init; } = [];

    [JsonPropertyName("nextCursor")]
    public string? NextCursor { get; init; }

    [JsonPropertyName("isDone")]
    public bool IsDone { get; init; }
}

/// <summary>How Quiver Launcher installs an app (<c>Entry.launcher</c>).</summary>
public sealed record QuiverInstallSettings
{
    [JsonPropertyName("folderName")]
    public string? FolderName { get; init; }

    [JsonPropertyName("filesToAdd")]
    public IReadOnlyList<string>? FilesToAdd { get; init; }

    [JsonPropertyName("releaseAssetFilter")]
    public string? ReleaseAssetFilter { get; init; }
}

/// <summary>An app of the Quiver catalog (<c>Entry</c> in the Quiver API).</summary>
public sealed record QuiverApp
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>Stable catalog id that survives renames (<c>qcat_…</c>).</summary>
    [JsonPropertyName("catalogId")]
    public string? CatalogId { get; init; }

    [JsonPropertyName("changedAt")]
    public double? ChangedAt { get; init; }

    [JsonPropertyName("slug")]
    public string Slug { get; init; } = "";

    /// <summary>The game's name ("The Legend of Zelda: Majora's Mask").</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>The project's name ("2 Ship 2 Harkinian").</summary>
    [JsonPropertyName("projectName")]
    public string? ProjectName { get; init; }

    /// <summary><c>port</c>, <c>tool</c>, <c>emulator</c> or <c>game</c>.</summary>
    [JsonPropertyName("projectType")]
    public string? ProjectType { get; init; }

    [JsonPropertyName("artwork")]
    public string? Artwork { get; init; }

    /// <summary>Library images Quiver shows for the app (capsule, header, hero, logo).</summary>
    [JsonPropertyName("libraryArt")]
    public QuiverLibraryArt? LibraryArt { get; init; }

    [JsonPropertyName("tags")]
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>Original consoles as Quiver console ids (<c>n64</c>, <c>ps2</c>…).</summary>
    [JsonPropertyName("consoles")]
    public IReadOnlyList<string>? Consoles { get; init; }

    /// <summary>Console makers (<c>Nintendo</c>, <c>PlayStation</c>, <c>Xbox</c>, <c>Sega</c>, <c>OtherPlatforms</c>).</summary>
    [JsonPropertyName("makers")]
    public IReadOnlyList<string>? Makers { get; init; }

    /// <summary><c>windows</c>, <c>linux</c>, <c>macos</c>, <c>android</c>, <c>ios</c> or <c>unknown</c>.</summary>
    [JsonPropertyName("supportedOS")]
    public IReadOnlyList<string>? SupportedOS { get; init; }

    /// <summary>Canonical genres of the app's linked games (<c>action</c>, <c>card-board</c>…).</summary>
    [JsonPropertyName("genres")]
    public IReadOnlyList<string>? Genres { get; init; }

    [JsonPropertyName("launcher")]
    public QuiverInstallSettings? Launcher { get; init; }

    [JsonPropertyName("lastReleaseVersion")]
    public string? LastReleaseVersion { get; init; }
}

/// <summary>
/// One app of the release status feed (<c>v1/release-status.json</c> or <c>/release-status</c>):
/// the only catalog listing that names each app's repository.
/// </summary>
public sealed record QuiverReleaseStatus
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    [JsonPropertyName("slug")]
    public string Slug { get; init; } = "";

    [JsonPropertyName("catalogId")]
    public string? CatalogId { get; init; }

    /// <summary><c>github</c>, <c>gitlab</c>, <c>gitea</c>…</summary>
    [JsonPropertyName("provider")]
    public string? Provider { get; init; }

    /// <summary>Host of a self-hosted provider (Gitea/Forgejo); missing for github.com and gitlab.com.</summary>
    [JsonPropertyName("host")]
    public string? Host { get; init; }

    /// <summary><c>owner/name</c>.</summary>
    [JsonPropertyName("repository")]
    public string? Repository { get; init; }
}

/// <summary>A console as <c>v1/facets.json</c> lists it.</summary>
public sealed record QuiverConsole
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    [JsonPropertyName("brand")]
    public string Brand { get; init; } = "";
}

/// <summary>The catalog's facets (<c>v1/facets.json</c> or <c>/facets</c>).</summary>
public sealed record QuiverFacets
{
    [JsonPropertyName("total")]
    public int Total { get; init; }

    [JsonPropertyName("consoles")]
    public IReadOnlyList<QuiverConsole> Consoles { get; init; } = [];

    [JsonPropertyName("genres")]
    public IReadOnlyList<string> Genres { get; init; } = [];

    [JsonPropertyName("operatingSystems")]
    public IReadOnlyList<string> OperatingSystems { get; init; } = [];

    [JsonPropertyName("projectTypes")]
    public IReadOnlyList<string> ProjectTypes { get; init; } = [];
}

/// <summary>An app's library images on Quiver's CDN, in Steam's library-art sizes.</summary>
public sealed class QuiverLibraryArt
{
    /// <summary>Portrait box art (600×900).</summary>
    [JsonPropertyName("capsule")]
    public string? Capsule { get; init; }

    /// <summary>Wide banner (460×215).</summary>
    [JsonPropertyName("header")]
    public string? Header { get; init; }

    /// <summary>Full-width background (1920×620).</summary>
    [JsonPropertyName("hero")]
    public string? Hero { get; init; }

    /// <summary>Transparent title logo.</summary>
    [JsonPropertyName("logo")]
    public string? Logo { get; init; }
}

/// <summary>
/// One image to import with the game. <see cref="Type"/> is a LANCommander media type name
/// (<c>Cover</c>, <c>Background</c>, <c>Logo</c>, <c>Grid</c>, <c>Icon</c>).
/// </summary>
public sealed record CatalogArtwork(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("url")] string Url)
{
    public const string Cover = "Cover";
    public const string Background = "Background";
    public const string Logo = "Logo";
    public const string Grid = "Grid";
    public const string Icon = "Icon";
}

/// <summary>One value of a filter: what is matched, what is shown, and its group (a console's brand).</summary>
public sealed record FacetOption(string Value, string Label, string? Group = null);

/// <summary>
/// The catalog's filter lists, as Quiver's <c>v1/facets.json</c> publishes them: consoles (grouped by
/// brand), genres, operating systems and project types.
/// </summary>
public sealed record CatalogFacets(
    IReadOnlyList<FacetOption> Consoles,
    IReadOnlyList<FacetOption> Genres,
    IReadOnlyList<FacetOption> OperatingSystems,
    IReadOnlyList<FacetOption> ProjectTypes)
{
    public static CatalogFacets Empty { get; } = new([], [], [], []);

    /// <summary>Brands in the order their consoles are listed.</summary>
    public IReadOnlyList<string> Makers =>
        Consoles
            .Select(console => console.Group)
            .OfType<string>()
            .Where(group => !string.IsNullOrWhiteSpace(group))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}

/// <summary>Display names of Quiver's facet values.</summary>
public static class FacetLabels
{
    private static readonly IReadOnlyDictionary<string, string> MakerNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["OtherPlatforms"] = "Other Platforms",
        };

    private static readonly IReadOnlyDictionary<string, string> GenreNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["card-board"] = "Card & Board",
            ["hack-and-slash"] = "Hack & Slash",
            ["music"] = "Music & Rhythm",
            ["rpg"] = "RPG",
            ["sandbox"] = "Sandbox & Open World",
            ["visual-novel"] = "Visual Novel",
        };

    private static readonly IReadOnlyDictionary<string, string> OperatingSystemNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["windows"] = "Windows",
            ["linux"] = "Linux",
            ["macos"] = "macOS",
            ["android"] = "Android",
            ["ios"] = "iOS",
            ["unknown"] = "Unknown",
        };

    private static readonly IReadOnlyDictionary<string, string> ProjectTypeNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["port"] = "Port",
            ["tool"] = "Tool",
            ["emulator"] = "Emulator",
            ["game"] = "Game",
        };

    public static string Maker(string value) => Lookup(MakerNames, value);
    public static string Genre(string value) => Lookup(GenreNames, value);
    public static string OperatingSystem(string value) => Lookup(OperatingSystemNames, value);
    public static string ProjectType(string value) => Lookup(ProjectTypeNames, value);

    private static string Lookup(IReadOnlyDictionary<string, string> names, string value)
    {
        var trimmed = value.Trim();
        if (names.TryGetValue(trimmed, out var name))
            return name;
        if (trimmed.Length == 0)
            return trimmed;

        // "hack-and-slash" -> "Hack And Slash" for values a newer catalog adds.
        return string.Join(" ", trimmed
            .Split(['-', '_', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
    }
}

// ---------------------------------------------------------------------------------------------
// Plugin catalog model. Unchanged in shape from Recomp Catalog so the browser, import, packaging
// and ROM features keep working as before; the Quiver-specific fields are additive.
// ---------------------------------------------------------------------------------------------

public sealed record CatalogEntry
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    [JsonPropertyName("project")]
    public string? Project { get; init; }

    [JsonPropertyName("repository")]
    public string Repository { get; init; } = "";

    [JsonPropertyName("repositorySource")]
    public string? RepositorySource { get; init; }

    /// <summary>Host of a self-hosted repository provider (Gitea/Forgejo), when Quiver names one.</summary>
    [JsonPropertyName("repositoryHost")]
    public string? RepositoryHost { get; init; }

    [JsonPropertyName("folderName")]
    public string FolderName { get; init; } = "";

    [JsonPropertyName("appIconUrl")]
    public string? AppIconUrl { get; init; }

    /// <summary>The app's images, imported as the game's media (cover, background, logo, grid, icon).</summary>
    [JsonPropertyName("artwork")]
    public IReadOnlyList<CatalogArtwork> Artwork { get; init; } = [];

    [JsonPropertyName("releaseAssetFilter")]
    public string? ReleaseAssetFilter { get; init; }

    [JsonPropertyName("tags")]
    public IReadOnlyList<string> Tags { get; init; } = [];

    [JsonPropertyName("filesToAdd")]
    public IReadOnlyList<string> FilesToAdd { get; init; } = [];

    /// <summary>Quiver's stable catalog id (<c>qcat_…</c>); keys the catalog identity when present.</summary>
    [JsonPropertyName("catalogId")]
    public string? CatalogId { get; init; }

    /// <summary>Quiver's app slug, used for the app's page on quiverlauncher.com.</summary>
    [JsonPropertyName("slug")]
    public string? Slug { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("projectType")]
    public string? ProjectType { get; init; }

    /// <summary>Console maker the app's game comes from (Nintendo, PlayStation, Xbox, Sega, OtherPlatforms).</summary>
    [JsonPropertyName("originalPlatform")]
    public string? OriginalPlatform { get; init; }

    /// <summary>Every console maker of the app's games, as display names (an app can span several).</summary>
    [JsonPropertyName("makers")]
    public IReadOnlyList<string> Makers { get; init; } = [];

    /// <summary>Original consoles, as display names when the facets resolve them.</summary>
    [JsonPropertyName("consoles")]
    public IReadOnlyList<string> Consoles { get; init; } = [];

    /// <summary>Original consoles as Quiver console ids (<c>n64</c>, <c>ps2</c>…), matched by the console filter.</summary>
    [JsonPropertyName("consoleIds")]
    public IReadOnlyList<string> ConsoleIds { get; init; } = [];

    /// <summary>Canonical genres of the app's games, as Quiver genre ids.</summary>
    [JsonPropertyName("genres")]
    public IReadOnlyList<string> Genres { get; init; } = [];

    /// <summary>Operating systems the app's releases support, as Quiver ids (<c>windows</c>, <c>linux</c>…).</summary>
    [JsonPropertyName("supportedOS")]
    public IReadOnlyList<string> SupportedOS { get; init; } = [];

    public string DisplayName => string.IsNullOrWhiteSpace(Project) ? Name : $"{Name} - {Project}";
    public bool IsGitHub => string.IsNullOrWhiteSpace(RepositorySource)
        || RepositorySource.Equals("github", StringComparison.OrdinalIgnoreCase);
}

public sealed record CatalogSource(
    string Id,
    Uri Location,
    string Name,
    string Description,
    string Version,
    IReadOnlyList<CatalogEntry> Entries,
    CatalogFacets? Facets = null);
