using System.Net;
using Conquer.Server.Maintenance;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Conquer.Server.Tests;

/// <summary>Verbindungsaufbau je Adresse (ROADMAP 11.4, MULTIPLAYER §6).</summary>
public sealed class ConnectionLimitTests
{
    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")] // IPv4 in IPv6 zählt als IPv4
    [InlineData("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2::/64")]
    public void IPv6CountsAsItsSlash64(string address, string key) =>
        Assert.Equal(key, ClientAddress.Key(IPAddress.Parse(address)));

    [Fact]
    public void TwoAddressesOfOneSlash64ShareAKeyAndUnknownIsItsOwn()
    {
        Assert.Equal(ClientAddress.Key(IPAddress.Parse("2001:db8::1")), ClientAddress.Key(IPAddress.Parse("2001:db8::ffff:1")));
        Assert.NotEqual(ClientAddress.Key(IPAddress.Parse("2001:db8::1")), ClientAddress.Key(IPAddress.Parse("2001:db8:0:1::1")));
        Assert.Equal(ClientAddress.Unknown, ClientAddress.Key((IPAddress?)null));
    }

    [Fact]
    public async Task NegotiateBeyondTheLimitIsRejectedWith429()
    {
        await using var factory = new ConquerFactory(ConquerFactory.NewDatabasePath(),
            settings: new Dictionary<string, string?> { ["Conquer:ConnectionsPerMinute"] = "2" });
        using var client = factory.CreateClient();
        using var empty = new StringContent(string.Empty);

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            using var response = await client.PostAsync(new Uri("/hubs/game/negotiate?negotiateVersion=1", UriKind.Relative), empty);
            codes.Add(response.StatusCode);
        }

        using var lobby = await client.PostAsync(new Uri("/hubs/lobby/negotiate?negotiateVersion=1", UriKind.Relative), empty);
        using var health = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], codes);
        Assert.Equal(HttpStatusCode.TooManyRequests, lobby.StatusCode); // gemeinsames Kontingent beider Hubs
        Assert.Equal(HttpStatusCode.OK, health.StatusCode); // übrige Anfragen unberührt
        await factory.DisposeAsync();
        GameHubTests.TryDelete(factory.DatabasePath);
    }

    [Theory]
    [InlineData("POST", "/hubs/game/negotiate", "", true)]
    [InlineData("POST", "/hubs/game/negotiate/", "", true)] // Schrägstrich am Ende (Review #50)
    [InlineData("POST", "/HUBS/Lobby/NEGOTIATE", "", true)]
    [InlineData("GET", "/hubs/game", "", true)] // WebSocket ohne Aushandlung (skipNegotiation)
    [InlineData("GET", "/hubs/game/", "", true)]
    [InlineData("GET", "/hubs/game", "?id=", true)] // leere id: SignalR legt eine neue Verbindung an
    [InlineData("GET", "/hubs/game", "?id", true)]
    [InlineData("GET", "/hubs/lobby", "?id=&x=1", true)]
    [InlineData("GET", "/hubs/game", "?id=abc", false)] // Folgeanfrage einer Verbindung
    [InlineData("POST", "/hubs/game", "?id=abc", false)] // Long Polling sendet
    [InlineData("OPTIONS", "/hubs/game/negotiate", "", false)] // CORS-Preflight
    [InlineData("GET", "/health", "", false)]
    [InlineData("GET", "/hubs", "", false)]
    public void RecognizesEveryRequestThatOpensAConnection(string method, string path, string query, bool opens)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query);

        Assert.Equal(opens, ConnectionLimitMiddleware.OpensConnection(context.Request));
    }

    [Fact]
    public async Task AddressesAreCountedSeparatelyAndASkippedNegotiationCountsToo()
    {
        await using var limited = new ConquerFactory(ConquerFactory.NewDatabasePath(),
            settings: new Dictionary<string, string?> { ["Conquer:ConnectionsPerMinute"] = "2" });
        // Testserver ohne echte Adresse: Adresse aus einem Testkopf übernehmen, vor allen anderen Middlewares
        await using var factory = limited.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.AddSingleton<IStartupFilter>(new TestAddressFilter())));
        using var client = factory.CreateClient();

        async Task<HttpStatusCode> Negotiate(string ip)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/hubs/game/negotiate?negotiateVersion=1");
            request.Headers.Add(TestAddressFilter.Header, ip);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, await Negotiate("2001:db8:1:2::1"));
        Assert.Equal(HttpStatusCode.OK, await Negotiate("2001:db8:1:2::2")); // gleiches /64
        Assert.Equal(HttpStatusCode.TooManyRequests, await Negotiate("2001:db8:1:2::ffff"));
        Assert.Equal(HttpStatusCode.OK, await Negotiate("2001:db8:1:3::1")); // anderes /64
        Assert.Equal(HttpStatusCode.OK, await Negotiate("203.0.113.5"));

        // Direkter WebSocket-Aufbau ohne negotiate zählt ebenso und wird abgewiesen (Review #50)
        using var direct = new HttpRequestMessage(HttpMethod.Get, "/hubs/lobby");
        direct.Headers.Add(TestAddressFilter.Header, "2001:db8:1:2::9");
        using var directResponse = await client.SendAsync(direct);
        Assert.Equal(HttpStatusCode.TooManyRequests, directResponse.StatusCode);
        Assert.True(directResponse.Headers.RetryAfter is not null);

        // WebSocket-Aufbau mit leerer id: an der Grenze mit 429 abgewiesen (dritte Prüfung #50)
        using var upgrade = new HttpRequestMessage(HttpMethod.Get, "/hubs/game?id=");
        upgrade.Headers.Add(TestAddressFilter.Header, "2001:db8:1:2::a");
        upgrade.Headers.Add("Connection", "Upgrade");
        upgrade.Headers.Add("Upgrade", "websocket");
        using var upgradeResponse = await client.SendAsync(upgrade);
        Assert.Equal(HttpStatusCode.TooManyRequests, upgradeResponse.StatusCode);

        await factory.DisposeAsync();
        await limited.DisposeAsync();
        GameHubTests.TryDelete(limited.DatabasePath);
    }

    /// <summary>Setzt die Client-Adresse aus <see cref="Header"/> (nur in Tests).</summary>
    private sealed class TestAddressFilter : IStartupFilter
    {
        public const string Header = "X-Test-Address";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Headers.TryGetValue(Header, out var value))
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(value.ToString());
                }

                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
