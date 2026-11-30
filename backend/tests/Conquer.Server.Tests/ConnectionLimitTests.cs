using System.Net;
using Conquer.Server.Maintenance;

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
}
