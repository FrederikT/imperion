using Conquer.Application.Games;
using Conquer.Server.Hubs;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Maintenance;

/// <summary>
/// Hintergrunddienst für NF-15 und Issue #19: löscht beendete Partien samt Ereignissen nach der Aufbewahrungsfrist und
/// entlässt inaktive Sitzungen aus dem Speicher (sie werden bei Bedarf aus SQLite geladen); entfernt verwaiste Lobbys (M4).
/// </summary>
public sealed partial class MaintenanceService(
    GameService games,
    Conquer.Application.Lobbies.LobbyService lobbies,
    IGameRepository repository,
    IOptions<ConquerOptions> options,
    TimeProvider clock,
    ILogger<MaintenanceService> logger) : BackgroundService
{
    /// <summary>Ein Durchlauf; öffentlich für Tests. Liefert gelöschte Partien und entlassene Sitzungen.</summary>
    public async Task<(int DeletedGames, int EvictedSessions)> RunOnceAsync(CancellationToken cancellationToken)
    {
        var o = options.Value;
        var cutoff = clock.GetUtcNow() - TimeSpan.FromDays(o.FinishedGameRetentionDays);
        var deleted = await repository.DeleteFinishedBeforeAsync(cutoff, cancellationToken).ConfigureAwait(false);
        foreach (var id in deleted)
        {
            games.Forget(id);
        }

        var evicted = games.EvictIdle(TimeSpan.FromMinutes(o.SessionIdleMinutes));
        var now = clock.GetUtcNow();
        var removedLobbies = lobbies.RemoveIdle(now - TimeSpan.FromHours(o.LobbyIdleHours), now - TimeSpan.FromMinutes(o.StartedLobbyMinutes));
        if (deleted.Count > 0 || evicted > 0 || removedLobbies > 0)
        {
            LogCleanup(logger, deleted.Count, evicted, removedLobbies);
        }

        return (deleted.Count, evicted);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.MaintenanceIntervalMinutes), clock);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // Ein Fehler in einem Durchlauf darf den Dienst nicht beenden; der nächste Durchlauf versucht es erneut.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Wartung: {DeletedGames} beendete Partien gelöscht, {EvictedSessions} Sitzungen aus dem Speicher entlassen, {RemovedLobbies} Lobbys entfernt")]
    private static partial void LogCleanup(ILogger logger, int deletedGames, int evictedSessions, int removedLobbies);

    [LoggerMessage(Level = LogLevel.Error, Message = "Wartung fehlgeschlagen")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
