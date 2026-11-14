using System.Net;
using System.Text.Json;

namespace Conquer.Server.Tests;

/// <summary>NF-13: Der Server liefert das gebaute Frontend aus, ohne API und Hub zu verdecken.</summary>
public sealed class StaticFrontendTests : IAsyncDisposable
{
    private readonly string _webRoot = Directory.CreateTempSubdirectory("conquer-web-").FullName;
    private readonly ConquerFactory _factory;

    public StaticFrontendTests()
    {
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><title>CONQUER</title><app-root></app-root>");
        File.WriteAllText(Path.Combine(_webRoot, "main.js"), "console.log('conquer');");
        _factory = new ConquerFactory(ConquerFactory.NewDatabasePath(), webRoot: _webRoot);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/game/2a9f7526-9638-4b8f-89e9-09dad83ed99a")]
    public async Task ServesIndexForRootAndClientRoutes(string path)
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<app-root>", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ServesAssetsAndKeepsApiAndHealth()
    {
        using var client = _factory.CreateClient();

        Assert.Contains("conquer", await client.GetStringAsync(new Uri("/main.js", UriKind.Relative)), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(new Uri("/missing.js", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(new Uri("/api/unknown/thing", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(new Uri("/api/maps/other", UriKind.Relative))).StatusCode);

        using var health = JsonDocument.Parse(await client.GetStringAsync(new Uri("/health", UriKind.Relative)));
        Assert.Equal("ok", health.RootElement.GetProperty("status").GetString());
        using var map = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/maps/classic", UriKind.Relative)));
        Assert.Equal("classic", map.RootElement.GetProperty("id").GetString());
    }

    [Fact]
    public async Task HubStillConnects()
    {
        await using var connection = await _factory.ConnectAsync();
        var (gameId, _) = await Hub.CreateAsync(connection);
        Assert.NotEqual(Guid.Empty, gameId);
    }

    [Fact]
    public void RejectsWebRootWithoutIndex()
    {
        var empty = Directory.CreateTempSubdirectory("conquer-web-empty-").FullName;
        try
        {
            using var factory = new ConquerFactory(ConquerFactory.NewDatabasePath(), webRoot: empty);
            var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
            Assert.Contains("index.html", error.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(empty, recursive: true);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_webRoot, recursive: true);
    }
}
