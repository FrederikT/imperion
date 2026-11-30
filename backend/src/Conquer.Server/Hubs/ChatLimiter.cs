using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Hubs;

/// <summary>Antwort auf eine Chatnachricht.</summary>
public sealed record ChatResponse(bool Ok, string? ErrorCode);

/// <summary>
/// Begrenzt Chatnachrichten je Absender (Sitz), unabhängig von der Verbindung (F-10, MULTIPLAYER §6): ein neuer Tab
/// bringt kein neues Kontingent.
/// </summary>
public sealed class ChatLimiter : IDisposable
{
    public const string Limited = "chat.limited";

    private readonly PartitionedRateLimiter<string> _limiter;

    public ChatLimiter(IOptions<ConquerOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var perTen = options.Value.ChatMessagesPer10Seconds;
        _limiter = PartitionedRateLimiter.Create<string, string>(sender => RateLimitPartition.GetTokenBucketLimiter(sender, _ =>
            new TokenBucketRateLimiterOptions
            {
                TokenLimit = perTen,
                TokensPerPeriod = perTen,
                ReplenishmentPeriod = TimeSpan.FromSeconds(10),
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
    }

    /// <summary>Ob <paramref name="sender"/> jetzt senden darf.</summary>
    public bool TryAcquire(string sender)
    {
        using var lease = _limiter.AttemptAcquire(sender);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
