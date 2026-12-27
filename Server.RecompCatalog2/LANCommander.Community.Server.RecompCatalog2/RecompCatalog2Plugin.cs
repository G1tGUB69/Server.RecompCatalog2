using System.Reflection;
using LANCommander.Community.Server.RecompCatalog2.Core;
using LANCommander.Community.Server.RecompCatalog2.Infrastructure;
using LANCommander.Community.Server.RecompCatalog2;
using LANCommander.Community.Server.RecompCatalog2.Providers;
using LANCommander.SDK.Plugins;
using LANCommander.Server.Plugins;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

[assembly: LANCommanderPlugin(
    typeof(RecompCatalog2Plugin),
    Id = RecompCatalog2Plugin.PluginId,
    MinHostVersion = "2.2.1",
    Hosts = PluginHost.Server)]

namespace LANCommander.Community.Server.RecompCatalog2;

/// <summary>
/// Server plugin entry point for browsing Quiver Launcher's recompilation catalog and importing
/// GitHub release assets into LANCommander. Successor of Recomp Catalog, whose community feed is
/// no longer updated; it installs beside it under its own plugin ID.
/// </summary>
public sealed class RecompCatalog2Plugin : IPlugin
{
    internal const string PluginId = "community.lancommander.recompcatalog2";

    private static readonly string AssemblyVersion =
        typeof(RecompCatalog2Plugin).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(RecompCatalog2Plugin).Assembly.GetName().Version?.ToString()
        ?? "0.0.0";

    public string Id => PluginId;
    public string Name => "Recomp Catalog 2";
    public string Version => AssemblyVersion;
    public string Author => "LANCommander Community contributors, with thanks to Aaron Powell";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IServerRouteAssemblyExtension>(
            new RecompCatalog2RouteAssemblyExtension(typeof(RecompCatalog2Plugin).Assembly));

        services.AddSingleton<IServerNavigationExtension>(
            new RecompCatalog2NavigationExtension());

        services.AddSingleton(serviceProvider =>
            RecompCatalog2Settings.FromConfiguration(
                serviceProvider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<RecompCatalog2HttpClient>();
        services.AddSingleton<ICatalogClient>(serviceProvider =>
            new QuiverCatalogClient(
                serviceProvider.GetRequiredService<RecompCatalog2HttpClient>().Client,
                serviceProvider.GetRequiredService<RecompCatalog2Settings>().ToCatalogOptions()));
        services.AddSingleton<IReleaseClient>(serviceProvider =>
            new GitHubReleaseClient(
                serviceProvider.GetRequiredService<RecompCatalog2HttpClient>().Client,
                GitHubAuthentication.FromEnvironment().Token));
        services.AddSingleton<CatalogBrowserService>();
        services.AddSingleton<CatalogImportGate>();
        services.AddScoped<CatalogImportWorkflow>();
        services.AddScoped<ICatalogRomHost, CatalogRomHost>();
        services.AddScoped<ICatalogHostIntegration, CatalogHostIntegration>();
    }

    public Task InitializeAsync(PluginContext context, CancellationToken cancellationToken)
    {
        context.Logger.LogInformation(
            "{Name} v{Version} initialized on host {Host}; page available at {Route}",
            Name, Version, context.Host, RecompCatalog2NavigationExtension.Route);

        return Task.CompletedTask;
    }
}
