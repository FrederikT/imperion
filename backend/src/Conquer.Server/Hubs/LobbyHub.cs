using System.Collections.Immutable;
using Conquer.Application.Lobbies;
using Conquer.Engine;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Hubs;

public sealed record CreateLobbyRequest(string Name, int ColorId, bool Public = true, LobbyOptions? Options = null);

/// <summary>
/// Antwort für ein Mitglied: Lobby, eigener Sitz und nur beim Anlegen/Beitreten das Token (der Client speichert es; es wird
/// beim Start das Sitzungstoken der Partie).
/// </summary>
public sealed record LobbyResponse(bool Ok, LobbyView? Lobby, int Seat, string? Token, string? ErrorCode, string? Message)
{
    public static LobbyResponse From(EngineResult<LobbyMembership> result) => result.IsSuccess
        ? new LobbyResponse(true, result.Value.Lobby, result.Value.Seat, result.Value.Token, null, null)
        : new LobbyResponse(false, null, -1, null, result.Error!.Code, result.Error.Message);
}

public sealed record LobbyActionResponse(bool Ok, string? ErrorCode, string? Message);

/// <summary>
/// SignalR-Hub für Lobbys (MULTIPLAYER §2, ADR-0006). Lobbydaten sind für alle Mitglieder gleich und enthalten keine
/// Geheimnisse; verteilt wird daher über eine SignalR-Gruppe je Lobby (anders als die je Sitz gefilterten Partien).
/// Jede Änderung geht als <see cref="LobbyChanged"/> an die Gruppe; ist <c>gameId</c> gesetzt, wechseln die Clients
/// mit ihrem Token in die Partie.
/// </summary>
internal sealed class LobbyHub(LobbyService lobbies, AiDriver ai, IOptions<ConquerOptions> options) : Hub
{
    public const string LobbyChanged = "LobbyChanged";

    /// <summary>Die Lobby gibt es nicht mehr (letzter Mensch gegangen).</summary>
    public const string LobbyClosed = "LobbyClosed";

    public async Task<LobbyResponse> CreateLobby(CreateLobbyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = lobbies.Create(request.Name, request.ColorId, request.Public, request.Options);
        if (result.IsSuccess)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, Group(result.Value.Lobby.Id), Context.ConnectionAborted).ConfigureAwait(false);
        }

        return LobbyResponse.From(result);
    }

    public async Task<LobbyResponse> JoinLobby(string code, string name)
    {
        var result = lobbies.Join(code, name);
        if (result.IsSuccess)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, Group(result.Value.Lobby.Id), Context.ConnectionAborted).ConfigureAwait(false);
            await Publish(result.Value.Lobby).ConfigureAwait(false);
        }

        return LobbyResponse.From(result);
    }

    /// <summary>Bindet die Verbindung erneut an die Lobby (Neuladen, Wiederverbinden).</summary>
    public async Task<LobbyResponse> AttachLobby(Guid lobbyId, string token)
    {
        var result = lobbies.Member(lobbyId, token);
        if (result.IsSuccess)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, Group(lobbyId), Context.ConnectionAborted).ConfigureAwait(false);
        }

        return LobbyResponse.From(result);
    }

    public ImmutableArray<LobbySummary> ListLobbies() => lobbies.ListOpen();

    public Task<LobbyActionResponse> SetReady(Guid lobbyId, string token, bool ready) => Apply(lobbies.SetReady(lobbyId, token, ready));

    public Task<LobbyActionResponse> SetColor(Guid lobbyId, string token, int colorId) => Apply(lobbies.SetColor(lobbyId, token, colorId));

    public Task<LobbyActionResponse> SetOptions(Guid lobbyId, string token, LobbyOptions lobbyOptions) =>
        Apply(lobbies.SetOptions(lobbyId, token, lobbyOptions));

    public Task<LobbyActionResponse> AddAi(Guid lobbyId, string token) => Apply(lobbies.AddAi(lobbyId, token));

    public Task<LobbyActionResponse> RemoveSeat(Guid lobbyId, string token, int seat) => Apply(lobbies.RemoveSeat(lobbyId, token, seat));

    public async Task<LobbyActionResponse> LeaveLobby(Guid lobbyId, string token)
    {
        var result = lobbies.Leave(lobbyId, token);
        if (!result.IsSuccess)
        {
            return new LobbyActionResponse(false, result.Error!.Code, result.Error.Message);
        }

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(lobbyId), Context.ConnectionAborted).ConfigureAwait(false);
        if (result.Value is { } view)
        {
            await Publish(view).ConfigureAwait(false);
        }
        else
        {
            await Clients.Group(Group(lobbyId)).SendAsync(LobbyClosed, lobbyId, Context.ConnectionAborted).ConfigureAwait(false);
        }

        return new LobbyActionResponse(true, null, null);
    }

    /// <summary>Start durch den Leiter (F-11); ein fester Seed nur mit <c>Conquer:AllowFixedSeed</c> (E2E-Tests).</summary>
    public async Task<LobbyActionResponse> StartLobby(Guid lobbyId, string token, ulong? seed = null)
    {
        if (seed is not null && !options.Value.AllowFixedSeed)
        {
            return new LobbyActionResponse(false, "game.fixedSeedNotAllowed", "Fester Seed ist nur in Entwicklung erlaubt.");
        }

        var result = await lobbies.StartAsync(lobbyId, token, seed, Context.ConnectionAborted).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            return new LobbyActionResponse(false, result.Error!.Code, result.Error.Message);
        }

        ai.Kick(result.Value.GameId!.Value); // beginnt ein KI-Sitz die Setzrunde, spielt er sofort (E-17)
        await Publish(result.Value).ConfigureAwait(false);
        return new LobbyActionResponse(true, null, null);
    }

    private async Task<LobbyActionResponse> Apply(EngineResult<LobbyMembership> result)
    {
        if (!result.IsSuccess)
        {
            return new LobbyActionResponse(false, result.Error!.Code, result.Error.Message);
        }

        await Publish(result.Value.Lobby).ConfigureAwait(false);
        return new LobbyActionResponse(true, null, null);
    }

    private Task Publish(LobbyView lobby) =>
        Clients.Group(Group(lobby.Id)).SendAsync(LobbyChanged, lobby, Context.ConnectionAborted);

    internal static string Group(Guid lobbyId) => $"lobby:{lobbyId:N}";
}
