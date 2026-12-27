using System.Reflection;
using LANCommander.Community.Server.RecompCatalog2.Providers;
using Microsoft.Extensions.Configuration;

namespace LANCommander.Community.Server.RecompCatalog2;

/// <summary>
/// Where Recomp Catalog 2 reads Quiver Launcher's catalog, and how the page shows it.
/// Every key is optional; an empty <see cref="ApiUrl"/> leaves the catalog unconfigured.
/// </summary>
/// <param name="ApiUrl">Quiver catalog API base (<c>Plugins:RecompCatalog2:ApiUrl</c>).</param>
/// <param name="CdnUrl">Quiver static CDN, tried first; empty disables it (<c>Plugins:RecompCatalog2:CdnUrl</c>).</param>
/// <param name="FallbackApiUrl">Same API on another host; empty disables it (<c>Plugins:RecompCatalog2:FallbackApiUrl</c>).</param>
/// <param name="ProjectTypes">Quiver project types to list; empty or <c>all</c> lists every type (<c>Plugins:RecompCatalog2:ProjectTypes</c>).</param>
/// <param name="PageSize">Entries shown before, and added by, each "More recomp" (<c>Plugins:RecompCatalog2:PageSize</c>).</param>
/// <param name="DefaultProjectType">Project type filter the page starts on; empty starts on all (<c>Plugins:RecompCatalog2:DefaultProjectType</c>).</param>
internal sealed record RecompCatalog2Settings(
    string? ApiUrl,
    string? CdnUrl,
    string? FallbackApiUrl,
    IReadOnlyList<string> ProjectTypes,
    int PageSize,
    string DefaultProjectType = RecompCatalog2Settings.InitialProjectType)
{
    /// <summary>The page starts on recompilations, decompilations and ports, as the deprecated feed listed.</summary>
    internal const string InitialProjectType = "port";
    internal const string DefaultProjectTypeConfigurationKey = ConfigurationSection + ":DefaultProjectType";

    internal const string ConfigurationSection = "Plugins:RecompCatalog2";
    internal const string ApiConfigurationKey = ConfigurationSection + ":ApiUrl";
    internal const string CdnConfigurationKey = ConfigurationSection + ":CdnUrl";
    internal const string FallbackApiConfigurationKey = ConfigurationSection + ":FallbackApiUrl";
    internal const string ProjectTypesConfigurationKey = ConfigurationSection + ":ProjectTypes";
    internal const string PageSizeConfigurationKey = ConfigurationSection + ":PageSize";

    internal const int DefaultPageSize = 50;
    internal const int MaxPageSize = 1000;

    internal static RecompCatalog2Settings Default { get; } = new(
        QuiverCatalogOptions.DefaultApiUrl,
        QuiverCatalogOptions.DefaultCdnUrl,
        QuiverCatalogOptions.DefaultFallbackApiUrl,
        QuiverCatalogOptions.DefaultProjectTypes,
        DefaultPageSize);

    internal static RecompCatalog2Settings FromConfiguration(IConfiguration configuration)
    {
        var projectTypes = configuration[ProjectTypesConfigurationKey];
        var pageSize = configuration[PageSizeConfigurationKey];

        return new RecompCatalog2Settings(
            configuration[ApiConfigurationKey]?.Trim() ?? Default.ApiUrl,
            configuration[CdnConfigurationKey]?.Trim() ?? Default.CdnUrl,
            configuration[FallbackApiConfigurationKey]?.Trim() ?? Default.FallbackApiUrl,
            projectTypes is null ? Default.ProjectTypes : ParseProjectTypes(projectTypes),
            int.TryParse(pageSize, out var size) && size > 0 ? Math.Min(size, MaxPageSize) : DefaultPageSize,
            configuration[DefaultProjectTypeConfigurationKey]?.Trim().ToLowerInvariant() ?? InitialProjectType);
    }

    /// <summary>The client options; an invalid or non-HTTPS optional URL disables that host.</summary>
    internal QuiverCatalogOptions ToCatalogOptions() =>
        new(HttpsUri(CdnUrl), HttpsUri(FallbackApiUrl), ProjectTypes);

    internal static IReadOnlyList<string> ParseProjectTypes(string value)
    {
        var types = value
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(type => type.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return types.Contains("all") ? [] : types;
    }

    private static Uri? HttpsUri(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
            ? uri
            : null;
}

internal sealed class RecompCatalog2HttpClient : IDisposable
{
    public RecompCatalog2HttpClient()
    {
        Client = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };

        // A plain product token; requests that set their own User-Agent (GitHub) keep theirs.
        var version = typeof(RecompCatalog2HttpClient).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        Client.DefaultRequestHeaders.UserAgent.ParseAdd($"LANCommander-RecompCatalog2/{version}");
    }

    internal HttpClient Client { get; }

    public void Dispose() => Client.Dispose();
}
