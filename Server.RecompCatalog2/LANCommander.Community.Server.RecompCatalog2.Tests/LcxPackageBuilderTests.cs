using System.IO.Compression;
using LANCommander.Community.Server.RecompCatalog2.Core;
using LANCommander.Community.Server.RecompCatalog2.Infrastructure;
using LANCommander.SDK.Helpers;
using LANCommander.SDK.Models.Manifest;

namespace LANCommander.Community.Server.RecompCatalog2.Tests;

public class LcxPackageBuilderTests
{
    [Theory]
    [InlineData("..", "Game")]
    [InlineData(@"..\outside", "outside")]
    [InlineData(@"nested/folder", "nestedfolder")]
    [InlineData("CON", "_CON")]
    public void ProducesSafeSingleSegmentDirectoryNames(string value, string expected)
    {
        Assert.Equal(expected, LcxPackageBuilder.SanitizeDirectoryName(value));
    }

    [Theory]
    [InlineData("bin/game.exe", "bin/game.exe")]
    [InlineData("a'b", "a''b")]
    [InlineData("a\u2018b", "a\u2018\u2018b")]
    [InlineData("a\u2019b", "a\u2019\u2019b")]
    [InlineData("a\u201Ab", "a\u201A\u201Ab")]
    [InlineData("a\u201Bb", "a\u201B\u201Bb")]
    [InlineData("a'\u2019b", "a''\u2019\u2019b")]
    public void EscapesEveryPowerShellSingleQuote(string value, string expected) =>
        Assert.Equal(expected, LcxPackageBuilder.EscapePowerShellLiteral(value));

    [Fact]
    public async Task KeepsExecutableNameInsideItsScriptLiteral()
    {
        const string executable = "a\u2019;calc;#.exe";
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var normalizedPath = Path.Combine(directory, "normalized.zip");
        var outputPath = Path.Combine(directory, "game.lcx");

        try
        {
            using (var normalized = ZipFile.Open(normalizedPath, ZipArchiveMode.Create))
            {
                await using var content = normalized.CreateEntry(executable).Open();
                await content.WriteAsync(new byte[] { 1 });
            }

            await new LcxPackageBuilder().BuildAsync(new PackageRequest(
                new CatalogEntry { Name = "Quote Game", Repository = "owner/quote" },
                new ReleaseInfo("v1", "Release", DateTimeOffset.UtcNow, []),
                new ReleaseAsset("game.zip", new Uri("https://example.test/game.zip"), 1, "application/zip"),
                new NormalizedArtifact(normalizedPath, "ab", new FileInfo(normalizedPath).Length, 1, [executable]),
                executable,
                outputPath));

            using var package = ZipFile.OpenRead(outputPath);
            var scriptEntry = Assert.Single(
                package.Entries,
                zipEntry => zipEntry.FullName.StartsWith("Scripts/", StringComparison.Ordinal));
            using var reader = new StreamReader(scriptEntry.Open());
            var script = await reader.ReadToEndAsync();

            Assert.Contains("$executablePath = 'a\u2019\u2019;calc;#.exe'", script, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task BuildsImportableLcxWithStableIdsAndProvenance()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var normalizedPath = Path.Combine(directory, "normalized.zip");
        var outputPath = Path.Combine(directory, "game.lcx");

        try
        {
            using (var normalized = ZipFile.Open(normalizedPath, ZipArchiveMode.Create))
            {
                var executable = normalized.CreateEntry("bin/game.exe");
                await using var content = executable.Open();
                await content.WriteAsync(new byte[] { 1, 2, 3 });
            }

            var entry = new CatalogEntry
            {
                Name = "Test Game",
                Project = "Test Recomp",
                Repository = "owner/repository",
                FolderName = "TestGame-TestRecomp",
            };
            var release = new ReleaseInfo("v1.2.3", "Release", DateTimeOffset.UtcNow, []);
            var asset = new ReleaseAsset(
                "game-win.zip",
                new Uri("https://example.test/game-win.zip"),
                3,
                "application/zip");
            var artifact = new NormalizedArtifact(
                normalizedPath,
                "0123456789abcdef",
                new FileInfo(normalizedPath).Length,
                3,
                ["bin/game.exe"]);
            var catalogIdentity = CatalogIdentity.Create(
                new Uri("https://catalog.test/index.json"),
                "test",
                new Uri("https://catalog.test/list.json"),
                entry);
            var releaseIdentity = ReleaseIdentity.Create(catalogIdentity, release, asset);
            var provenance = new CatalogImportProvenance(
                StableId.Create("game:owner/repository:Test Game"),
                entry.Name,
                catalogIdentity,
                release.Tag,
                releaseIdentity,
                new PackageUpdatePolicy(
                    "github",
                    entry.Repository,
                    null,
                    asset.Name,
                    "zip",
                    true,
                    "bin/game.exe"));
            var metadata = new EditableMetadataDraft(
                "PCGamingWiki",
                "Test Game",
                "Edited Test Game",
                "An edited description.",
                new DateTime(2024, 4, 5),
                false,
                "Recomp Engine",
                "Developer One, Developer Two",
                "Publisher One",
                "Adventure, Action",
                "Recomp, Community",
                "PCGamingWiki: Test Game, IGDB: 123");

            var result = await new LcxPackageBuilder().BuildAsync(
                new PackageRequest(
                    entry,
                    release,
                    asset,
                    artifact,
                    "bin/game.exe",
                    outputPath,
                    provenance,
                    metadata));

            Assert.True(File.Exists(outputPath));
            Assert.Equal(StableId.Create("game:owner/repository:Test Game"), result.GameId);

            using var package = ZipFile.OpenRead(outputPath);
            Assert.NotNull(package.GetEntry($"Archives/{result.ArchiveId}"));
            var manifestEntry = package.GetEntry(ManifestHelper.ManifestFilename);
            Assert.NotNull(manifestEntry);
            await using var manifestStream = manifestEntry.Open();
            using var reader = new StreamReader(manifestStream);
            var manifest = ManifestHelper.Deserialize<Game>(await reader.ReadToEndAsync());

            Assert.Equal(result.GameId, manifest.Id);
            Assert.Equal("Edited Test Game", manifest.Title);
            Assert.Equal("An edited description.", manifest.Description);
            Assert.Equal(new DateTime(2024, 4, 5), manifest.ReleasedOn);
            Assert.False(manifest.Singleplayer);
            Assert.Equal("Recomp Engine", manifest.Engine.Name);
            Assert.Equal(["Developer One", "Developer Two"], manifest.Developers.Select(value => value.Name));
            Assert.Equal(["Publisher One"], manifest.Publishers.Select(value => value.Name));
            Assert.Equal(["Adventure", "Action"], manifest.Genres.Select(value => value.Name));
            Assert.Equal(["Recomp", "Community"], manifest.Tags.Select(value => value.Name));
            Assert.Contains(
                manifest.ExternalIds,
                value => value.Provider == "PCGamingWiki" && value.ExternalId == "Test Game");
            Assert.Contains(
                manifest.ExternalIds,
                value => value.Provider == "IGDB" && value.ExternalId == "123");
            Assert.Equal("v1.2.3", manifest.Version);
            Assert.Contains("owner/repository", manifest.Notes);
            Assert.Equal(Path.Combine("bin", "game.exe"), Assert.Single(manifest.Actions).Path);
            Assert.Equal(LANCommander.SDK.Enums.ActionType.Primary, Assert.Single(manifest.Actions).Type);
            Assert.Equal(result.ArchiveId, Assert.Single(manifest.Archives).Id);
            Assert.Contains(
                manifest.CustomFields,
                field => field.Name == "RecompCatalog.Identity"
                    && field.Value == catalogIdentity.Value);
            Assert.Contains(
                manifest.CustomFields,
                field => field.Name == "RecompCatalog.Release"
                    && field.Value == releaseIdentity.Value);
            Assert.Contains(
                manifest.CustomFields,
                field => field.Name == "RecompCatalog.UpdatePolicy"
                    && field.Value.Contains(asset.Name, StringComparison.Ordinal));
            var packageScript = Assert.Single(
                manifest.Scripts,
                script => script.Type == LANCommander.SDK.Enums.ScriptType.Package);
            var packageScriptEntry = package.GetEntry($"Scripts/{packageScript.Id}");
            Assert.NotNull(packageScriptEntry);
            await using var packageScriptStream = packageScriptEntry.Open();
            using var packageScriptReader = new StreamReader(packageScriptStream);
            var packageScriptContents = await packageScriptReader.ReadToEndAsync();
            Assert.Contains("owner/repository", packageScriptContents, StringComparison.Ordinal);
            Assert.Contains("$Game.Archives", packageScriptContents, StringComparison.Ordinal);
            Assert.Contains("$latestArchive.Version", packageScriptContents, StringComparison.Ordinal);
            Assert.Contains(
                "if ($latestArchive -and $version -eq [string] $latestArchive.Version) {",
                packageScriptContents,
                StringComparison.Ordinal);
            Assert.DoesNotContain("$Game.Version", packageScriptContents, StringComparison.Ordinal);
            Assert.Contains("New-Package", packageScriptContents, StringComparison.Ordinal);
            Assert.Contains("bin/game.exe", packageScriptContents, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task PackagesCatalogArtworkAsGameMediaAndSkipsUnusableImages()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var normalizedPath = Path.Combine(directory, "normalized.zip");
        var outputPath = Path.Combine(directory, "game.lcx");

        try
        {
            using (var normalized = ZipFile.Open(normalizedPath, ZipArchiveMode.Create))
            {
                await using var content = normalized.CreateEntry("game.exe").Open();
                await content.WriteAsync(new byte[] { 1 });
            }

            byte[] cover = [0x52, 0x49, 0x46, 0x46];
            byte[] icon = [0, 0, 1, 0];
            var entry = new CatalogEntry
            {
                Name = "Art Game",
                Repository = "owner/art",
                Artwork =
                [
                    new(CatalogArtwork.Cover, "https://cdn.test/art/capsule.webp"),
                    new(CatalogArtwork.Background, "https://cdn.test/art/missing.webp"),
                    new(CatalogArtwork.Logo, "https://cdn.test/art/page.html"),
                    new(CatalogArtwork.Grid, "http://cdn.test/art/insecure.webp"),
                    new(CatalogArtwork.Icon, "https://cdn.test/art/game.ico"),
                    new(CatalogArtwork.Cover, "https://cdn.test/art/second-cover.webp"),
                ],
            };
            var asset = new ReleaseAsset("game.zip", new Uri("https://example.test/game.zip"), 1, "application/zip");
            var artifact = new NormalizedArtifact(normalizedPath, "ab", new FileInfo(normalizedPath).Length, 1, ["game.exe"]);
            var requested = new List<string>();
            using var http = new HttpClient(new ArtHandler(request =>
            {
                requested.Add(request.RequestUri!.AbsolutePath);
                return request.RequestUri.AbsolutePath switch
                {
                    "/art/capsule.webp" => Image(cover, "image/webp"),
                    "/art/game.ico" => Image(icon, "application/octet-stream"),
                    "/art/page.html" => Image([60, 104], "text/html"),
                    _ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound),
                };
            }));

            var result = await new LcxPackageBuilder(http).BuildAsync(new PackageRequest(
                entry,
                new ReleaseInfo("v1", "Release", DateTimeOffset.UtcNow, []),
                asset,
                artifact,
                "game.exe",
                outputPath));

            // The insecure URL and the second cover are never requested.
            Assert.Equal(["/art/capsule.webp", "/art/missing.webp", "/art/page.html", "/art/game.ico"], requested);

            using var package = ZipFile.OpenRead(outputPath);
            await using var manifestStream = package.GetEntry(ManifestHelper.ManifestFilename)!.Open();
            using var reader = new StreamReader(manifestStream);
            var manifest = ManifestHelper.Deserialize<Game>(await reader.ReadToEndAsync());

            Assert.Equal(
                [LANCommander.SDK.Enums.MediaType.Cover, LANCommander.SDK.Enums.MediaType.Icon],
                manifest.Media.Select(media => media.Type));
            var coverMedia = manifest.Media.First();
            Assert.Equal(StableId.Create("media:owner/art:Art Game:Cover"), coverMedia.Id);
            Assert.Equal(coverMedia.Id, coverMedia.FileId);
            Assert.Equal("image/webp", coverMedia.MimeType);
            Assert.Equal("https://cdn.test/art/capsule.webp", coverMedia.SourceUrl);
            Assert.Equal("image/x-icon", manifest.Media.Last().MimeType);

            await using var coverStream = package.GetEntry($"Media/{coverMedia.Id}")!.Open();
            using var coverBytes = new MemoryStream();
            await coverStream.CopyToAsync(coverBytes);
            Assert.Equal(cover, coverBytes.ToArray());
            Assert.NotNull(package.GetEntry($"Archives/{result.ArchiveId}"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task BuildsWithoutMediaWhenNoArtworkClientIsGiven()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var normalizedPath = Path.Combine(directory, "normalized.zip");
        var outputPath = Path.Combine(directory, "game.lcx");

        try
        {
            using (var normalized = ZipFile.Open(normalizedPath, ZipArchiveMode.Create))
            {
                await using var content = normalized.CreateEntry("game.exe").Open();
                await content.WriteAsync(new byte[] { 1 });
            }

            var entry = new CatalogEntry
            {
                Name = "Art Game",
                Repository = "owner/art",
                Artwork = [new(CatalogArtwork.Cover, "https://cdn.test/art/capsule.webp")],
            };

            await new LcxPackageBuilder().BuildAsync(new PackageRequest(
                entry,
                new ReleaseInfo("v1", "Release", DateTimeOffset.UtcNow, []),
                new ReleaseAsset("game.zip", new Uri("https://example.test/game.zip"), 1, "application/zip"),
                new NormalizedArtifact(normalizedPath, "ab", new FileInfo(normalizedPath).Length, 1, ["game.exe"]),
                "game.exe",
                outputPath));

            using var package = ZipFile.OpenRead(outputPath);
            Assert.DoesNotContain(package.Entries, zipEntry => zipEntry.FullName.StartsWith("Media/", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("image/png", "https://cdn.test/a.webp", "image/png")]
    [InlineData("application/octet-stream", "https://cdn.test/a.ico", "image/x-icon")]
    [InlineData(null, "https://cdn.test/a.jpg", "image/jpeg")]
    [InlineData("text/html", "https://cdn.test/a.png", null)]
    [InlineData(null, "https://cdn.test/a.txt", null)]
    public void InfersImageMimeTypes(string? contentType, string url, string? expected) =>
        Assert.Equal(expected, LcxPackageBuilder.ImageMimeType(contentType, new Uri(url)));

    private static HttpResponseMessage Image(byte[] bytes, string contentType)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
    }

    private sealed class ArtHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
