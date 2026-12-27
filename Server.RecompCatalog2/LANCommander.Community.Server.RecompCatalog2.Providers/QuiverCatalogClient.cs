using System.Text.Json;
using System.Text.RegularExpressions;
using LANCommander.Community.Server.RecompCatalog2.Core;

namespace LANCommander.Community.Server.RecompCatalog2.Providers;

/// <summary>Where and what <see cref="QuiverCatalogClient"/> reads from Quiver Launcher's catalog.</summary>
/// <param name="CdnBase">
/// Static CDN serving pre-rendered JSON snapshots (<c>https://cdn.quiverlauncher.com</c>), tried first;
/// <see langword="null"/> skips it and reads every page from the API.
/// </param>
/// <param name="FallbackApiBase">
/// The same API on another host, asked when the configured API gives no answer or a server error;
/// <see langword="null"/> disables the fallback.
/// </param>
/// <param name="ProjectTypes">
/// Quiver project types to keep (<c>port</c>, <c>game</c>, <c>tool</c>, <c>emulator</c>); empty keeps all.
/// </param>
public sealed record QuiverCatalogOptions(
    Uri? CdnBase,
    Uri? FallbackApiBase,
    IReadOnlyCollection<string> ProjectTypes)
{
    public const string DefaultApiUrl = "https://api.quiverlauncher.com/api/v1";
    public const string DefaultCdnUrl = "https://cdn.quiverlauncher.com";
    public const string DefaultFallbackApiUrl = "https://famous-wildebeest-660.convex.site/api/v1";

    /// <summary>
    /// Every project type is loaded by default, so the project type filter offers each value of the
    /// catalog's facets; the page starts on <c>port</c> (see the plugin's <c>DefaultProjectType</c>).
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultProjectTypes = [];

    public static QuiverCatalogOptions Default { get; } = new(
        new Uri(DefaultCdnUrl),
        new Uri(DefaultFallbackApiUrl),
        DefaultProjectTypes);
}

/// <summary>
/// Reads the whole recompilation catalog from Quiver Launcher's public catalog API
/// (<c>https://api.quiverlauncher.com/api/v1</c>) and its static CDN snapshots
/// (<c>https://cdn.quiverlauncher.com/v1/</c>), the same sources Quiver Launcher itself uses.
/// </summary>
/// <remarks>
/// <para>
/// The deprecated community feed (<c>index.json</c> + one list per console maker) named each app's
/// repository. Quiver's app listing does not, so the client joins three documents:
/// </para>
/// <list type="bullet">
/// <item>apps: the CDN's whole-catalog snapshot (<c>v1/catalog/added/1.json</c> and its chained
/// <c>cdn-&lt;run&gt;-&lt;n&gt;</c> pages), or the API's <c>/apps</c> pages when the CDN is unavailable;</item>
/// <item>repositories: the release status feed (<c>v1/release-status.json</c> or <c>/release-status</c>);</item>
/// <item>console names: the facets (<c>v1/facets.json</c> or <c>/facets</c>), optional.</item>
/// </list>
/// <para>
/// The result is one <see cref="CatalogSource"/> whose entries carry the same fields the original feed
/// supplied, so browsing, filtering, release preview, import and ROM management are unchanged.
/// </para>
/// </remarks>
public sealed partial class QuiverCatalogClient(HttpClient httpClient, QuiverCatalogOptions? options = null) : ICatalogClient
{
    /// <summary>
    /// The catalog's identity location. Constant on purpose: imported games keep their catalog identity
    /// whichever host (CDN, API, fallback) served the catalog.
    /// </summary>
    public static readonly Uri CatalogLocation = new("https://api.quiverlauncher.com/api/v1/apps");

    public const string SourceId = "quiver";
    public const string SourceName = "Quiver Launcher catalog";

    /// <summary>The API's largest page.</summary>
    internal const int ApiPageSize = 100;

    /// <summary>Guards against a cursor chain that never ends.</summary>
    internal const int MaxSnapshotPages = 25;
    internal const int MaxApiPages = 500;

    private const string SnapshotFirstPage = "v1/catalog/added/1.json";
    private const string ReleaseStatusSnapshot = "v1/release-status.json";
    private const string FacetsSnapshot = "v1/facets.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
    };

    private static readonly IReadOnlyDictionary<string, string> MakerNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Nintendo"] = "Nintendo",
            ["PlayStation"] = "PlayStation",
            ["Xbox"] = "Xbox",
            ["Sega"] = "Sega",
            ["OtherPlatforms"] = "Other Platforms",
        };

    private const string OtherPlatforms = "Other Platforms";

    private readonly QuiverCatalogOptions _options = options ?? QuiverCatalogOptions.Default;

    /// <summary>Loads the catalog through the API at <paramref name="indexLocation"/> and the configured CDN.</summary>
    /// <param name="indexLocation">The Quiver catalog API base, e.g. <c>https://api.quiverlauncher.com/api/v1</c>.</param>
    public async Task<IReadOnlyList<CatalogSource>> LoadAsync(
        Uri indexLocation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(indexLocation);
        if (indexLocation.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("The Quiver catalog API URL must be an absolute HTTPS URL.");

        var apiBase = WithTrailingSlash(indexLocation);
        var appsTask = LoadAppsAsync(apiBase, cancellationToken);
        var statusesTask = LoadReleaseStatusesAsync(apiBase, cancellationToken);
        var facetsTask = LoadFacetsAsync(apiBase, cancellationToken);
        await Task.WhenAll(appsTask, statusesTask, facetsTask);

        var (apps, origin) = await appsTask;
        var facets = await facetsTask;
        var entries = Map(apps, await statusesTask, facets, _options.ProjectTypes);

        return
        [
            new CatalogSource(
                SourceId,
                CatalogLocation,
                SourceName,
                $"{entries.Count:N0} apps from Quiver Launcher's public catalog ({origin}).",
                DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
                entries,
                facets is null ? null : MapFacets(facets)),
        ];
    }

    /// <summary>The filter lists of <c>v1/facets.json</c>, labelled for display; pure, for tests.</summary>
    internal static CatalogFacets MapFacets(QuiverFacets facets) =>
        new(
            facets.Consoles
                .Where(console => !string.IsNullOrWhiteSpace(console.Id))
                .GroupBy(console => console.Id, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .Select(console => new FacetOption(
                    console.Id,
                    string.IsNullOrWhiteSpace(console.Name) ? console.Id : console.Name,
                    string.IsNullOrWhiteSpace(console.Brand) ? OtherPlatforms : MakerName(console.Brand)))
                .ToList(),
            Options(facets.Genres, FacetLabels.Genre),
            Options(facets.OperatingSystems, FacetLabels.OperatingSystem),
            Options(facets.ProjectTypes, FacetLabels.ProjectType));

    private static IReadOnlyList<FacetOption> Options(IEnumerable<string> values, Func<string, string> label) =>
        values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(value => new FacetOption(value, label(value)))
            .ToList();

    private static string MakerName(string maker) =>
        MakerNames.TryGetValue(maker.Trim(), out var name) ? name : FacetLabels.Maker(maker);

    /// <summary>Joins apps with their repositories and console names; pure, for tests.</summary>
    internal static IReadOnlyList<CatalogEntry> Map(
        IEnumerable<QuiverApp> apps,
        IEnumerable<QuiverReleaseStatus> statuses,
        QuiverFacets? facets,
        IReadOnlyCollection<string> projectTypes)
    {
        var statusList = statuses.ToList();
        var byId = Index(statusList, status => status.Id);
        var bySlug = Index(statusList, status => status.Slug);
        var byCatalogId = Index(statusList, status => status.CatalogId);
        var consoles = (facets?.Consoles ?? [])
            .Where(console => !string.IsNullOrWhiteSpace(console.Id))
            .GroupBy(console => console.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var types = projectTypes
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Select(type => type.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var entries = new List<CatalogEntry>();
        foreach (var app in Deduplicate(apps))
        {
            if (string.IsNullOrWhiteSpace(app.Name))
                continue;
            if (types.Count > 0 && !types.Contains(app.ProjectType ?? ""))
                continue;

            var status = Find(byId, app.Id) ?? Find(bySlug, app.Slug) ?? Find(byCatalogId, app.CatalogId);
            var repository = status?.Repository?.Trim().Trim('/');

            // As with the deprecated feed, an entry without a repository cannot be imported or linked.
            if (string.IsNullOrWhiteSpace(repository))
                continue;

            var consoleIds = (app.Consoles ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
            var provider = status?.Provider;
            var host = status?.Host;
            var folderName = app.Launcher?.FolderName;
            var assetFilter = app.Launcher?.ReleaseAssetFilter;
            var project = string.IsNullOrWhiteSpace(app.ProjectName)
                || app.ProjectName.Trim().Equals(app.Name.Trim(), StringComparison.OrdinalIgnoreCase)
                ? null
                : app.ProjectName.Trim();

            entries.Add(new CatalogEntry
            {
                Name = app.Name.Trim(),
                Project = project,
                Repository = repository,
                RepositorySource = string.IsNullOrWhiteSpace(provider) ? "github" : provider.Trim(),
                RepositoryHost = string.IsNullOrWhiteSpace(host) ? null : host.Trim(),
                FolderName = string.IsNullOrWhiteSpace(folderName) ? app.Slug : folderName.Trim(),
                AppIconUrl = string.IsNullOrWhiteSpace(app.Artwork) ? null : app.Artwork,
                Artwork = Artwork(app),
                ReleaseAssetFilter = string.IsNullOrWhiteSpace(assetFilter) ? null : assetFilter,
                Tags = Clean(app.Tags),
                FilesToAdd = Clean(app.Launcher?.FilesToAdd),
                CatalogId = string.IsNullOrWhiteSpace(app.CatalogId) ? null : app.CatalogId,
                Slug = string.IsNullOrWhiteSpace(app.Slug) ? null : app.Slug,
                Description = string.IsNullOrWhiteSpace(app.Description) ? null : app.Description.Trim(),
                ProjectType = app.ProjectType,
                OriginalPlatform = OriginalPlatform(app, consoleIds, consoles),
                Makers = Makers(app, consoleIds, consoles),
                ConsoleIds = consoleIds.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                Genres = Clean(app.Genres),
                Consoles = consoleIds
                    .Select(id => consoles.TryGetValue(id, out var console) && !string.IsNullOrWhiteSpace(console.Name)
                        ? console.Name
                        : id)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                SupportedOS = Clean(app.SupportedOS),
            });
        }

        return entries;
    }

    private async Task<(IReadOnlyList<QuiverApp> Apps, string Origin)> LoadAppsAsync(
        Uri apiBase,
        CancellationToken cancellationToken)
    {
        if (_options.CdnBase is not null)
        {
            var snapshot = await TryLoadSnapshotAsync(cancellationToken);
            if (snapshot is not null)
                return (snapshot, "CDN snapshot");
        }

        return (await LoadAppsFromApiAsync(apiBase, cancellationToken), "API");
    }

    /// <summary>
    /// Reads the CDN's whole-catalog snapshot. Returns <see langword="null"/> when any page is missing or
    /// malformed, so a partial catalog is never shown: the API is asked instead.
    /// </summary>
    private async Task<IReadOnlyList<QuiverApp>?> TryLoadSnapshotAsync(CancellationToken cancellationToken)
    {
        var apps = new List<QuiverApp>();
        string? key = SnapshotFirstPage;
        for (var step = 0; step < MaxSnapshotPages && key is not null; step++)
        {
            var page = await TryGetCdnAsync<QuiverPage<QuiverApp>>(key, cancellationToken);
            if (page is null)
                return null;

            apps.AddRange(page.Items);
            if (page.IsDone || string.IsNullOrWhiteSpace(page.NextCursor))
                return apps;

            key = SnapshotKey(page.NextCursor);
            if (key is null)
                return null;
        }

        return null;
    }

    /// <summary>The CDN file of a snapshot cursor (<c>cdn-&lt;run&gt;-&lt;n&gt;</c>), or null if it isn't one.</summary>
    internal static string? SnapshotKey(string cursor)
    {
        var match = SnapshotCursor().Match(cursor);
        return match.Success
            ? $"v1/catalog/added/{match.Groups[1].Value}/{match.Groups[2].Value}.json"
            : null;
    }

    private async Task<IReadOnlyList<QuiverApp>> LoadAppsFromApiAsync(Uri apiBase, CancellationToken cancellationToken)
    {
        var query = $"apps?limit={ApiPageSize}&sort=name";
        var types = _options.ProjectTypes.Where(type => !string.IsNullOrWhiteSpace(type)).ToList();
        if (types.Count == 1)
            query += $"&projectType={Uri.EscapeDataString(types[0])}";
        else if (types.Count > 1)
            query += $"&projectTypes={Uri.EscapeDataString(string.Join(",", types))}";

        return await ReadAllApiPagesAsync<QuiverApp>(apiBase, query, cancellationToken);
    }

    private async Task<IReadOnlyList<QuiverReleaseStatus>> LoadReleaseStatusesAsync(
        Uri apiBase,
        CancellationToken cancellationToken)
    {
        if (_options.CdnBase is not null)
        {
            var snapshot = await TryGetCdnAsync<QuiverPage<QuiverReleaseStatus>>(ReleaseStatusSnapshot, cancellationToken);
            if (snapshot is not null)
            {
                if (snapshot.IsDone || string.IsNullOrWhiteSpace(snapshot.NextCursor))
                    return snapshot.Items;

                // The snapshot holds the first pages; the API serves the rest.
                var rest = await ReadAllApiPagesAsync<QuiverReleaseStatus>(
                    apiBase,
                    $"release-status?limit={ApiPageSize}",
                    cancellationToken,
                    snapshot.NextCursor);
                return [.. snapshot.Items, .. rest];
            }
        }

        return await ReadAllApiPagesAsync<QuiverReleaseStatus>(
            apiBase,
            $"release-status?limit={ApiPageSize}",
            cancellationToken);
    }

    /// <summary>Console names only label entries, so a facets failure never fails the catalog.</summary>
    private async Task<QuiverFacets?> LoadFacetsAsync(Uri apiBase, CancellationToken cancellationToken)
    {
        if (_options.CdnBase is not null)
        {
            var snapshot = await TryGetCdnAsync<QuiverFacets>(FacetsSnapshot, cancellationToken);
            if (snapshot is not null)
                return snapshot;
        }

        try
        {
            return await GetApiAsync<QuiverFacets>(apiBase, "facets", cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or JsonException
            || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    private async Task<IReadOnlyList<T>> ReadAllApiPagesAsync<T>(
        Uri apiBase,
        string query,
        CancellationToken cancellationToken,
        string? startCursor = null)
    {
        var items = new List<T>();
        var cursor = startCursor;
        for (var step = 0; step < MaxApiPages; step++)
        {
            var path = cursor is null ? query : $"{query}&cursor={Uri.EscapeDataString(cursor)}";
            var page = await GetApiAsync<QuiverPage<T>>(apiBase, path, cancellationToken);
            items.AddRange(page.Items);
            if (page.IsDone || string.IsNullOrWhiteSpace(page.NextCursor))
                return items;
            cursor = page.NextCursor;
        }

        throw new InvalidDataException($"The Quiver catalog returned more than {MaxApiPages} pages for '{query}'.");
    }

    private async Task<T?> TryGetCdnAsync<T>(string key, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            using var response = await httpClient.GetAsync(new Uri(WithTrailingSlash(_options.CdnBase!), key), cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;
            return await ReadJsonAsync<T>(response, key, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or JsonException
            || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    /// <summary>
    /// Asks the API, and the fallback host when the API gives no answer, a 499 or a server error,
    /// as Quiver Launcher does.
    /// </summary>
    private async Task<T> GetApiAsync<T>(Uri apiBase, string path, CancellationToken cancellationToken)
        where T : class
    {
        Exception? problem;
        try
        {
            using var response = await httpClient.GetAsync(new Uri(apiBase, path), cancellationToken);
            if ((int)response.StatusCode < 499)
            {
                await ThrowIfFailedAsync(response, cancellationToken);
                return await ReadJsonAsync<T>(response, path, cancellationToken);
            }

            problem = new HttpRequestException(
                $"The Quiver catalog answered {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException { StatusCode: null }
            || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            problem = ex;
        }

        if (_options.FallbackApiBase is null)
            throw problem;

        try
        {
            using var response = await httpClient.GetAsync(
                new Uri(WithTrailingSlash(_options.FallbackApiBase), path),
                cancellationToken);
            await ThrowIfFailedAsync(response, cancellationToken);
            return await ReadJsonAsync<T>(response, path, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or JsonException
            || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // The player's real problem is the first one.
            throw problem;
        }
    }

    private static async Task ThrowIfFailedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        string? message = null;
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("message", out var text)
                && text.ValueKind == JsonValueKind.String)
                message = text.GetString();
        }
        catch (JsonException)
        {
        }

        throw new HttpRequestException(
            $"The Quiver catalog answered {(int)response.StatusCode}{(string.IsNullOrWhiteSpace(message) ? "" : $": {message}")}.",
            null,
            response.StatusCode);
    }

    private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response, string path, CancellationToken cancellationToken)
        where T : class
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, cancellationToken)
            ?? throw new InvalidDataException($"The Quiver catalog returned an empty JSON document for '{path}'.");
    }

    /// <summary>Of two copies of an app, keeps the one changed later, as Quiver Launcher does.</summary>
    private static IEnumerable<QuiverApp> Deduplicate(IEnumerable<QuiverApp> apps) =>
        apps
            .Where(app => !string.IsNullOrWhiteSpace(app.Id))
            .GroupBy(app => app.Id, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(app => app.ChangedAt ?? 0).First());

    private static string OriginalPlatform(
        QuiverApp app,
        IReadOnlyList<string> consoleIds,
        IReadOnlyDictionary<string, QuiverConsole> consoles)
    {
        var maker = (app.Makers ?? []).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))
            ?? consoleIds
                .Select(id => consoles.TryGetValue(id, out var console) ? console.Brand : null)
                .FirstOrDefault(brand => !string.IsNullOrWhiteSpace(brand));

        if (string.IsNullOrWhiteSpace(maker))
            return OtherPlatforms;

        return MakerNames.TryGetValue(maker.Trim(), out var name) ? name : maker.Trim();
    }

    /// <summary>
    /// Quiver's library images as LANCommander media: capsule = cover, hero = background, logo = logo,
    /// header = grid, and the app's artwork as icon when it is an icon file. HTTPS URLs only.
    /// </summary>
    internal static IReadOnlyList<CatalogArtwork> Artwork(QuiverApp app)
    {
        var art = app.LibraryArt;
        var candidates = new (string Type, string? Url)[]
        {
            (CatalogArtwork.Cover, art?.Capsule),
            (CatalogArtwork.Background, art?.Hero),
            (CatalogArtwork.Logo, art?.Logo),
            (CatalogArtwork.Grid, art?.Header),
            (CatalogArtwork.Icon, IsIconFile(app.Artwork) ? app.Artwork : null),
        };

        return candidates
            .Where(item => IsHttps(item.Url))
            .Select(item => new CatalogArtwork(item.Type, item.Url!.Trim()))
            .ToList();
    }

    private static bool IsHttps(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    private static bool IsIconFile(string? url) =>
        IsHttps(url)
        && new Uri(url!.Trim()).AbsolutePath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase);

    /// <summary>Every maker of the app, else those of its consoles; Other Platforms when none is known.</summary>
    private static IReadOnlyList<string> Makers(
        QuiverApp app,
        IReadOnlyList<string> consoleIds,
        IReadOnlyDictionary<string, QuiverConsole> consoles)
    {
        var makers = (app.Makers ?? [])
            .Concat(consoleIds.Select(id => consoles.TryGetValue(id, out var console) ? console.Brand : null).OfType<string>())
            .Where(maker => !string.IsNullOrWhiteSpace(maker))
            .Select(MakerName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return makers.Count == 0 ? [OtherPlatforms] : makers;
    }

    private static Dictionary<string, QuiverReleaseStatus> Index(
        IEnumerable<QuiverReleaseStatus> statuses,
        Func<QuiverReleaseStatus, string?> key)
    {
        var index = new Dictionary<string, QuiverReleaseStatus>(StringComparer.Ordinal);
        foreach (var status in statuses)
        {
            var value = key(status);
            if (!string.IsNullOrWhiteSpace(value))
                index.TryAdd(value, status);
        }

        return index;
    }

    private static QuiverReleaseStatus? Find(Dictionary<string, QuiverReleaseStatus> index, string? key) =>
        !string.IsNullOrWhiteSpace(key) && index.TryGetValue(key, out var status) ? status : null;

    private static IReadOnlyList<string> Clean(IEnumerable<string>? values) =>
        (values ?? [])
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static Uri WithTrailingSlash(Uri value) =>
        value.AbsoluteUri.EndsWith('/') ? value : new Uri(value.AbsoluteUri + "/");

    [GeneratedRegex("^cdn-([0-9a-z]{1,12})-([2-9]|[1-9][0-9]{1,3})$", RegexOptions.CultureInvariant)]
    private static partial Regex SnapshotCursor();
}
