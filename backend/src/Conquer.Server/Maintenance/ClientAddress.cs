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
/// Begrenzt den Verbindungsaufbau zu den Hubs je Adresse (ROADMAP 11.4): Gezählt werden die <c>negotiate</c>-Aufrufe,
/// mit denen jeder SignalR-Client beginnt. Darüber antwortet der Server mit 429, ohne eine Verbindung anzulegen. So
/// bringen neue Verbindungen kein frisches Kontingent für die Grenzen je Verbindung.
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
        var path = context.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/hubs/", StringComparison.OrdinalIgnoreCase) && path.EndsWith("/negotiate", StringComparison.OrdinalIgnoreCase))
        {
            using var lease = _limiter.AttemptAcquire(ClientAddress.Key(context));
            if (!lease.IsAcquired)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers.RetryAfter = "60".ToString(CultureInfo.InvariantCulture);
                await context.Response.WriteAsync("rate.limited", context.RequestAborted).ConfigureAwait(false);
                return;
            }
        }

        await next(context).ConfigureAwait(false);
    }

    public void Dispose() => _limiter.Dispose();
}
