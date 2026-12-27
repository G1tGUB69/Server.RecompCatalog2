using System.Net;
using System.Text;
using LANCommander.Community.Server.RecompCatalog2.Core;
using LANCommander.Community.Server.RecompCatalog2.Providers;
using Microsoft.Extensions.Configuration;

namespace LANCommander.Community.Server.RecompCatalog2.Tests;

public class QuiverCatalogClientTests
{
    private static readonly Uri Api = new("https://api.quiver.test/api/v1");
    private static readonly Uri Cdn = new("https://cdn.quiver.test");
    private static readonly Uri FallbackApi = new("https://fallback.quiver.test/api/v1");

    [Fact]
    public async Task LoadsCdnSnapshotAndJoinsRepositoriesAndConsoles()
    {
        var handler = new RoutingHandler(new Dictionary<string, string>
        {
            ["https://cdn.quiver.test/v1/catalog/added/1.json"] = "catalog-page-1.json",
            ["https://cdn.quiver.test/v1/catalog/added/my5ucwbt/2.json"] = "catalog-page-2.json",
            ["https://cdn.quiver.test/v1/release-status.json"] = "release-status.json",
            ["https://cdn.quiver.test/v1/facets.json"] = "facets.json",
        });
        var client = new QuiverCatalogClient(new HttpClient(handler), Options(["port", "game"]));

        var source = Assert.Single(await client.LoadAsync(Api));

        Assert.Equal(QuiverCatalogClient.SourceId, source.Id);
        Assert.Equal(QuiverCatalogClient.CatalogLocation, source.Location);
        Assert.DoesNotContain(handler.Requests, request => request.Host == Api.Host);

        // The emulator is filtered out by project type; the repository-less app is skipped as before.
        Assert.Equal(["Crash Bandicoot", "The Legend of Zelda: Majora's Mask"],
            source.Entries.Select(entry => entry.Name).Order(StringComparer.Ordinal));

        var zelda = Assert.Single(source.Entries, entry => entry.CatalogId == "qcat_zelda");
        Assert.Equal("The Legend of Zelda: Majora's Mask - Zelda 64: Recompiled", zelda.DisplayName);
        Assert.Equal("Zelda64Recomp/Zelda64Recomp", zelda.Repository);
        Assert.Equal("github", zelda.RepositorySource);
        Assert.True(zelda.IsGitHub);
        Assert.Equal("Zelda64Recomp", zelda.FolderName);
        Assert.Equal("Windows", zelda.ReleaseAssetFilter);
        Assert.Equal(["portable.txt"], zelda.FilesToAdd);
        Assert.Equal("https://cdn.quiverlauncher.com/art/v1/zelda.webp", zelda.AppIconUrl);
        Assert.Equal("Nintendo", zelda.OriginalPlatform);
        Assert.Equal(["Nintendo 64"], zelda.Consoles);
        Assert.Equal(["windows", "linux"], zelda.SupportedOS);
        Assert.Equal("zelda-64-recompiled", zelda.Slug);
        Assert.Equal(["n64"], zelda.ConsoleIds);
        Assert.Equal(
            [
                new CatalogArtwork(CatalogArtwork.Cover, "https://cdn.quiverlauncher.com/art/v1/zelda-capsule.webp"),
                new CatalogArtwork(CatalogArtwork.Background, "https://cdn.quiverlauncher.com/art/v1/zelda-hero.webp"),
                new CatalogArtwork(CatalogArtwork.Logo, "https://cdn.quiverlauncher.com/art/v1/zelda-logo.webp"),
                new CatalogArtwork(CatalogArtwork.Grid, "https://cdn.quiverlauncher.com/art/v1/zelda-header.webp"),
            ],
            zelda.Artwork);
        Assert.Equal(["action", "rpg"], zelda.Genres);
        Assert.Equal(["Nintendo", "Other Platforms"], zelda.Makers);

        // The facets of v1/facets.json become the filter lists, labelled for display.
        var facets = Assert.IsType<CatalogFacets>(source.Facets);
        Assert.Equal(["Nintendo", "PlayStation", "Other Platforms"], facets.Makers);
        Assert.Equal(new FacetOption("n64", "Nintendo 64", "Nintendo"), facets.Consoles[0]);
        Assert.Equal(["Action", "Card & Board", "RPG"], facets.Genres.Select(option => option.Label));
        Assert.Equal(["windows", "linux", "macos", "android", "ios", "unknown"], facets.OperatingSystems.Select(option => option.Value));
        Assert.Equal("macOS", facets.OperatingSystems[2].Label);
        Assert.Equal(["Port", "Tool", "Emulator", "Game"], facets.ProjectTypes.Select(option => option.Label));

        // Matched by slug, brand from the facets, gitea host kept, folder defaults to the slug.
        var crash = Assert.Single(source.Entries, entry => entry.CatalogId == "qcat_crash");
        Assert.Null(crash.Project);
        Assert.Equal("dev/crash", crash.Repository);
        Assert.Equal("gitea", crash.RepositorySource);
        Assert.Equal("codeberg.org", crash.RepositoryHost);
        Assert.False(crash.IsGitHub);
        Assert.Equal("PlayStation", crash.OriginalPlatform);
        Assert.Equal("crash-gitea", crash.FolderName);
    }

    [Fact]
    public async Task KeepsEveryProjectTypeWhenNoneIsConfigured()
    {
        var handler = new RoutingHandler(new Dictionary<string, string>
        {
            ["https://cdn.quiver.test/v1/catalog/added/1.json"] = "catalog-page-1.json",
            ["https://cdn.quiver.test/v1/catalog/added/my5ucwbt/2.json"] = "catalog-page-2.json",
            ["https://cdn.quiver.test/v1/release-status.json"] = "release-status.json",
            ["https://cdn.quiver.test/v1/facets.json"] = "facets.json",
        });
        var client = new QuiverCatalogClient(new HttpClient(handler), Options([]));

        var source = Assert.Single(await client.LoadAsync(Api));

        var emulator = Assert.Single(source.Entries, entry => entry.CatalogId == "qcat_emu");
        Assert.Equal("Other Platforms", emulator.OriginalPlatform);
        Assert.Equal("PC6001VX", emulator.DisplayName);
    }

    [Fact]
    public async Task FallsBackToApiPagesWhenTheCdnIsUnavailable()
    {
        var handler = new RoutingHandler(new Dictionary<string, string>
        {
            ["https://api.quiver.test/api/v1/apps?limit=100&sort=name&projectType=port"] = "api-apps.json",
            ["https://api.quiver.test/api/v1/release-status?limit=100"] = "release-status.json",
            ["https://api.quiver.test/api/v1/facets"] = "facets.json",
        });
        var client = new QuiverCatalogClient(new HttpClient(handler), Options(["port"]));

        var source = Assert.Single(await client.LoadAsync(Api));

        var zelda = Assert.Single(source.Entries);
        Assert.Equal("Zelda64Recomp/Zelda64Recomp", zelda.Repository);
        Assert.Contains(handler.Requests, request => request.Host == Cdn.Host);
    }

    [Fact]
    public async Task AsksTheFallbackHostWhenTheApiHasAServerError()
    {
        var handler = new RoutingHandler(
            new Dictionary<string, string>
            {
                ["https://fallback.quiver.test/api/v1/apps?limit=100&sort=name&projectType=port"] = "api-apps.json",
                ["https://fallback.quiver.test/api/v1/release-status?limit=100"] = "release-status.json",
                ["https://fallback.quiver.test/api/v1/facets"] = "facets.json",
            },
            unmatched: request => request.Host == Api.Host
                ? HttpStatusCode.ServiceUnavailable
                : HttpStatusCode.NotFound);
        var client = new QuiverCatalogClient(new HttpClient(handler), Options(["port"]));

        var source = Assert.Single(await client.LoadAsync(Api));

        Assert.Single(source.Entries);
        Assert.Contains(handler.Requests, request => request.Host == FallbackApi.Host);
    }

    [Fact]
    public async Task ReportsTheApiErrorMessageWhenNothingAnswers()
    {
        var handler = new RoutingHandler(new Dictionary<string, string>(), unmatched: _ => HttpStatusCode.BadRequest);
        var client = new QuiverCatalogClient(
            new HttpClient(handler),
            new QuiverCatalogOptions(null, null, ["port"]));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.LoadAsync(Api));

        Assert.Contains("400", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsNonHttpsApi()
    {
        var client = new QuiverCatalogClient(new HttpClient(new RoutingHandler(new Dictionary<string, string>())));

        await Assert.ThrowsAsync<InvalidDataException>(
            () => client.LoadAsync(new Uri("http://api.quiver.test/api/v1")));
    }

    [Theory]
    [InlineData("cdn-my5ucwbt-2", "v1/catalog/added/my5ucwbt/2.json")]
    [InlineData("cdn-abc-1234", "v1/catalog/added/abc/1234.json")]
    [InlineData("cdn-abc-1", null)]
    [InlineData("merged.WyJuYW1lIl0", null)]
    [InlineData("cdn-../../x-2", null)]
    public void MapsOnlySnapshotCursorsToCdnFiles(string cursor, string? expected) =>
        Assert.Equal(expected, QuiverCatalogClient.SnapshotKey(cursor));

    [Fact]
    public void CatalogIdentityIsKeyedByQuiverCatalogId()
    {
        var entry = new CatalogEntry
        {
            Name = "Renamed game",
            Repository = "Org/Repo",
            FolderName = "RenamedFolder",
            CatalogId = "qcat_Stable",
        };

        var identity = CatalogIdentity.Create(
            QuiverCatalogClient.CatalogLocation,
            QuiverCatalogClient.SourceId,
            QuiverCatalogClient.CatalogLocation,
            entry);

        Assert.Equal("qcat_stable", identity.EntryKey);
        Assert.Equal(
            "v1|https://api.quiverlauncher.com/api/v1/apps|quiver|https://api.quiverlauncher.com/api/v1/apps|github|org/repo|qcat_stable",
            identity.Value);
    }

    [Fact]
    public void SettingsDefaultToQuiverAndParseOverrides()
    {
        var defaults = RecompCatalog2Settings.FromConfiguration(new ConfigurationBuilder().Build());
        Assert.Equal(QuiverCatalogOptions.DefaultApiUrl, defaults.ApiUrl);
        Assert.Equal(QuiverCatalogOptions.DefaultCdnUrl, defaults.CdnUrl);
        Assert.Empty(defaults.ProjectTypes);
        Assert.Equal("port", defaults.DefaultProjectType);
        Assert.Equal(RecompCatalog2Settings.DefaultPageSize, defaults.PageSize);

        var configured = RecompCatalog2Settings.FromConfiguration(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [RecompCatalog2Settings.CdnConfigurationKey] = "",
                [RecompCatalog2Settings.FallbackApiConfigurationKey] = "http://insecure.test",
                [RecompCatalog2Settings.ProjectTypesConfigurationKey] = "all",
                [RecompCatalog2Settings.PageSizeConfigurationKey] = "25",
                [RecompCatalog2Settings.DefaultProjectTypeConfigurationKey] = "",
            })
            .Build());
        var options = configured.ToCatalogOptions();

        Assert.Null(options.CdnBase);
        Assert.Null(options.FallbackApiBase);
        Assert.Empty(options.ProjectTypes);
        Assert.Equal(25, configured.PageSize);
        Assert.Equal("", configured.DefaultProjectType);
        Assert.Equal(["port", "tool"], RecompCatalog2Settings.ParseProjectTypes(" Port; tool ,port"));
    }

    [Fact]
    public async Task FacetFiltersMatchConsoleMakerGenreSystemAndProjectType()
    {
        var source = new CatalogSource(
            QuiverCatalogClient.SourceId,
            QuiverCatalogClient.CatalogLocation,
            QuiverCatalogClient.SourceName,
            "",
            "",
            [
                new CatalogEntry
                {
                    Name = "Zelda", Repository = "org/zelda", CatalogId = "a", ProjectType = "port",
                    OriginalPlatform = "Nintendo", Makers = ["Nintendo"], ConsoleIds = ["n64"],
                    Genres = ["action"], SupportedOS = ["windows", "linux"],
                },
                new CatalogEntry
                {
                    Name = "Crash", Repository = "org/crash", CatalogId = "b", ProjectType = "port",
                    OriginalPlatform = "PlayStation", Makers = ["PlayStation"], ConsoleIds = ["ps1"],
                    Genres = ["platformer"], SupportedOS = ["android"],
                },
                new CatalogEntry
                {
                    Name = "Emu", Repository = "org/emu", CatalogId = "c", ProjectType = "emulator",
                    OriginalPlatform = "Nintendo", Makers = ["Nintendo", "Sega"], ConsoleIds = ["snes", "gen"],
                    SupportedOS = ["windows"],
                },
            ]);
        var entries = (await new CatalogBrowserService(new StaticCatalog(source), new NoReleases())
            .LoadAsync(Api.AbsoluteUri)).Entries;

        string[] Names(CatalogBrowserFilter filter) =>
            CatalogBrowserService.ApplyFilter(entries, filter).Select(entry => entry.CatalogEntry.Name).ToArray();

        Assert.Equal(["Emu", "Zelda"], Names(new CatalogBrowserFilter(Console: "maker:Nintendo")));
        Assert.Equal(["Emu"], Names(new CatalogBrowserFilter(Console: "maker:Sega")));
        Assert.Equal(["Crash"], Names(new CatalogBrowserFilter(Console: "PS1")));
        Assert.Equal(["Zelda"], Names(new CatalogBrowserFilter(Genre: "action")));
        Assert.Equal(["Emu", "Zelda"], Names(new CatalogBrowserFilter(OperatingSystem: "windows")));
        Assert.Equal(["Crash", "Zelda"], Names(new CatalogBrowserFilter(ProjectType: "port")));
        Assert.Equal(["Zelda"], Names(new CatalogBrowserFilter(Console: "maker:Nintendo", ProjectType: "port", OperatingSystem: "linux")));
    }

    [Fact]
    public async Task DerivesFacetsFromEntriesWhenTheCatalogHasNone()
    {
        var source = new CatalogSource("quiver", QuiverCatalogClient.CatalogLocation, "Quiver", "", "",
            [
                new CatalogEntry
                {
                    Name = "Zelda", Repository = "org/zelda", ProjectType = "port", OriginalPlatform = "Nintendo",
                    ConsoleIds = ["n64"], Genres = ["visual-novel"], SupportedOS = ["macos"],
                },
            ]);

        var facets = (await new CatalogBrowserService(new StaticCatalog(source), new NoReleases())
            .LoadAsync(Api.AbsoluteUri)).Facets;

        Assert.Equal(new FacetOption("n64", "n64", "Nintendo"), Assert.Single(facets.Consoles));
        Assert.Equal("Visual Novel", Assert.Single(facets.Genres).Label);
        Assert.Equal("macOS", Assert.Single(facets.OperatingSystems).Label);
        Assert.Equal("Port", Assert.Single(facets.ProjectTypes).Label);
    }

    private sealed class StaticCatalog(CatalogSource source) : ICatalogClient
    {
        public Task<IReadOnlyList<CatalogSource>> LoadAsync(Uri indexLocation, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogSource>>([source]);
    }

    private sealed class NoReleases : IReleaseClient
    {
        public Task<ReleaseInfo> GetLatestAsync(CatalogEntry entry, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private static QuiverCatalogOptions Options(IReadOnlyCollection<string> projectTypes) =>
        new(Cdn, FallbackApi, projectTypes);

    private static string Fixture(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "quiver", name);

    private sealed class RoutingHandler(
        IReadOnlyDictionary<string, string> routes,
        Func<Uri, HttpStatusCode>? unmatched = null) : HttpMessageHandler
    {
        private readonly List<Uri> _requests = [];

        public IReadOnlyList<Uri> Requests
        {
            get
            {
                lock (_requests)
                    return _requests.ToList();
            }
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            lock (_requests)
                _requests.Add(uri);

            if (routes.TryGetValue(uri.AbsoluteUri, out var fixture))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(File.ReadAllText(Fixture(fixture)), Encoding.UTF8, "application/json"),
                });
            }

            var status = unmatched?.Invoke(uri) ?? HttpStatusCode.NotFound;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(
                    "{\"error\":{\"code\":\"TEST\",\"message\":\"no route\"}}",
                    Encoding.UTF8,
                    "application/json"),
            });
        }
    }
}
