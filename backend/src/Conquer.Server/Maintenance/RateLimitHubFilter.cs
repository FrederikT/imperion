using System.Threading.RateLimiting;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Maintenance;

/// <summary>
/// Missbrauchsschutz (MULTIPLAYER §6, Issue #19): begrenzt das Anlegen von Partien je IP-Adresse und alle übrigen
/// Hub-Aufrufe je Verbindung. Überschreitungen enden mit <see cref="HubException"/> (<c>rate.limited</c>); es wird
/// nichts verarbeitet.
/// </summary>
public sealed class RateLimitHubFilter : IHubFilter, IDisposable
{
    public const string ErrorMessage = "rate.limited: Zu viele Anfragen, bitte kurz warten.";

    private readonly PartitionedRateLimiter<string> _createGames;
    private readonly PartitionedRateLimiter<string> _calls;
    private readonly PartitionedRateLimiter<string> _joins;

    public RateLimitHubFilter(IOptions<ConquerOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var o = options.Value;
        _createGames = PartitionedRateLimiter.Create<string, string>(ip => RateLimitPartition.GetFixedWindowLimiter(ip, _ =>
            new FixedWindowRateLimiterOptions { PermitLimit = o.CreateGamesPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        _joins = PartitionedRateLimiter.Create<string, string>(ip => RateLimitPartition.GetFixedWindowLimiter(ip, _ =>
            new FixedWindowRateLimiterOptions { PermitLimit = o.JoinLobbiesPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        _calls = PartitionedRateLimiter.Create<string, string>(connection => RateLimitPartition.GetTokenBucketLimiter(connection, _ =>
            new TokenBucketRateLimiterOptions
            {
                TokenLimit = o.CallsPerSecond * 2, // kurzer Stoß erlaubt (z. B. Attach + Snapshot + Aktion)
                TokensPerPeriod = o.CallsPerSecond,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
    }

    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        ArgumentNullException.ThrowIfNull(invocationContext);
        ArgumentNullException.ThrowIfNull(next);

        var context = invocationContext.Context;
        // Anlegen von Partien und Lobbys teilt sich das Kontingent je Adresse (ROADMAP M4); Beitreten hat ein eigenes je
        // Adresse, damit niemand Einladungscodes über viele Verbindungen durchprobiert (Review #47)
        var ip = context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString() ?? "unbekannt";
        using var lease = invocationContext.HubMethodName switch
        {
            nameof(GameHub.CreateGame) or nameof(LobbyHub.CreateLobby) => _createGames.AttemptAcquire(ip),
            nameof(LobbyHub.JoinLobby) => _joins.AttemptAcquire(ip),
            _ => _calls.AttemptAcquire(context.ConnectionId),
        };
        if (!lease.IsAcquired)
        {
            throw new HubException(ErrorMessage);
        }

        return await next(invocationContext).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _createGames.Dispose();
        _joins.Dispose();
        _calls.Dispose();
    }
}
