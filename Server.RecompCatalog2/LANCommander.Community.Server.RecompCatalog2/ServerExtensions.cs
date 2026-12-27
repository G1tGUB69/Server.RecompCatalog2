using System.Reflection;
using LANCommander.Server.Plugins;

namespace LANCommander.Community.Server.RecompCatalog2;

/// <summary>Exposes this assembly's routable Razor components to the server's router.</summary>
internal sealed record RecompCatalog2RouteAssemblyExtension(Assembly Assembly) : IServerRouteAssemblyExtension;

/// <summary>Adds the plugin's page to the server's primary navigation.</summary>
internal sealed class RecompCatalog2NavigationExtension : IServerNavigationExtension
{
    internal const string Route = "/Plugins/RecompCatalog2";

    public string Id => RecompCatalog2Plugin.PluginId;
    public string Label => "Recomp Catalog 2";
    public string Href => Route;
    public string? Icon => "Download";
    public int Order => 100;

    // Visibility only. The server independently enforces the page's own [PluginAccess] policy.
    public PluginAccessPolicy Access => PluginAccessPolicy.Administrator;
}
