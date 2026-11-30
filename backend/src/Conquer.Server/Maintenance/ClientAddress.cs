using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Conquer.Server.Hubs;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Maintenance;

/// <summary>
/// Schlüssel für Grenzen je Adresse (MULTIPLAYER §6): IPv4 wie sie ist, IPv6 zusammengefasst auf das /64-Netz (ein
/// Anschluss erhält meist ein ganzes /64, einzelne Adressen daraus wären beliebig viele Kontingente). IPv4 in IPv6
/// (::ffff:a.b.c.d) zählt als IPv4.
/// </summary>
public static class ClientAddress
{
    public const string Unknown = "unbekannt";

    public static string Key(IPAddress? address)
    {
        if (address is null)
        {
            return Unknown;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes).ToString() + "/64";
    }

    public static string Key(HttpContext? context) => Key(context?.Connection.RemoteIpAddress);
}

/// <summary>
/// Begrenzt den Verbindungsaufbau zu den Hubs je Adresse (ROADMAP 11.4). Gezählt wird jede Anfrage, mit der eine
/// Verbindung entsteht: <c>POST /hubs/{hub}/negotiate</c> und jede Anfrage direkt auf <c>/hubs/{hub}</c> ohne
/// Verbindungs-<c>id</c> (WebSocket ohne Aushandlung, <c>skipNegotiation</c>, Review #50). Folgeanfragen einer
/// bestehenden Verbindung tragen eine <c>id</c> und zählen nicht. Darüber antwortet der Server mit 429, ohne eine
/// Verbindung anzulegen. So bringen neue Verbindungen kein frisches Kontingent für die Grenzen je Verbindung.
/// </summary>
public sealed class ConnectionLimitMiddleware : IMiddleware, IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;

    public ConnectionLimitMiddleware(IOptions<ConquerOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var perMinute = options.Value.ConnectionsPerMinute;
        _limiter = PartitionedRateLimiter.Create<string, string>(key => RateLimitPartition.GetFixedWindowLimiter(key, _ =>
            new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (OpensConnection(context.Request))
        {
            using var lease = _limiter.AttemptAcquire(ClientAddress.Key(context));
            if (!lease.IsAcquired)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers.RetryAfter = lease.TryGetMetadata(MetadataName.RetryAfter, out var retry)
                    ? Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds)).ToString(CultureInfo.InvariantCulture)
                    : "60";
                await context.Response.WriteAsync("rate.limited", context.RequestAborted).ConfigureAwait(false);
                return;
            }
        }

        await next(context).ConfigureAwait(false);
    }

    /// <summary>
    /// Ob die Anfrage eine neue Hub-Verbindung beginnt. Der Pfad wird ohne abschließende Schrägstriche verglichen
    /// (<c>/negotiate/</c> wird vom Routing angenommen, Review #50); <c>OPTIONS</c> (CORS-Preflight) zählt nicht.
    /// </summary>
    internal static bool OpensConnection(HttpRequest request)
    {
        var segments = (request.Path.Value ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2 || !string.Equals(segments[0], "hubs", StringComparison.OrdinalIgnoreCase)
            || HttpMethods.IsOptions(request.Method))
        {
            return false;
        }

        return segments.Length switch
        {
            // Wie der SignalR-Dispatcher: leere oder fehlende id = neue Verbindung (erneutes Review #50)
            2 => Microsoft.Extensions.Primitives.StringValues.IsNullOrEmpty(request.Query["id"]),
            3 => string.Equals(segments[2], "negotiate", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsPost(request.Method),
            _ => false,
        };
    }

    public void Dispose() => _limiter.Dispose();
}
