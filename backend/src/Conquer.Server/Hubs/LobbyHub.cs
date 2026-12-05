using System.Collections.Concurrent;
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
/// Welche Verbindung zu welchem Lobby-Sitz gehört (Review #47): Beim Entfernen oder Verlassen werden alle Verbindungen
/// dieses Sitzes aus der Gruppe genommen, auch nach dem Neuladen oder in einem zweiten Tab.
/// </summary>
public sealed class LobbyConnections
{
    private readonly ConcurrentDictionary<string, (Guid LobbyId, string SeatId)> _connections = new();

    /// <summary>Ordnet die Verbindung einem Sitz zu; liefert die Lobby, an der sie vorher hing (oder <c>null</c>).</summary>
    public Guid? Add(string connectionId, Guid lobbyId, string seatId)
    {
        Guid? previous = _connections.TryGetValue(connectionId, out var old) && old.LobbyId != lobbyId ? old.LobbyId : null;
        _connections[connectionId] = (lobbyId, seatId);
        return previous;
    }

    public void Remove(string connectionId) => _connections.TryRemove(connectionId, out _);

    public IReadOnlyList<string> Of(Guid lobbyId, string seatId) =>
        [.. _connections.Where(kv => kv.Value.LobbyId == lobbyId && kv.Value.SeatId == seatId).Select(kv => kv.Key)];
}

/// <summary>
/// SignalR-Hub für Lobbys (MULTIPLAYER §2, ADR-0006). Lobbydaten sind für alle Mitglieder gleich und enthalten keine
/// Geheimnisse; verteilt wird daher über eine SignalR-Gruppe je Lobby (anders als die je Sitz gefilterten Partien).
/// Jede Änderung geht als <see cref="LobbyChanged"/> an die Gruppe; ist <c>gameId</c> gesetzt, wechseln die Clients
/// mit ihrem Token in die Partie.
/// </summary>
internal sealed class LobbyHub(LobbyService lobbies, LobbyConnections connections, AiDriver ai, ChatLimiter chat, TimeProvider clock,
    IOptions<ConquerOptions> options) : Hub
{
    /// <summary>Chatnachricht an alle Mitglieder (F-10).</summary>
    public const string ChatMessage = "ChatMessage";
    public const string LobbyChanged = "LobbyChanged";

    /// <summary>An die Verbindungen eines entfernten oder gegangenen Sitzes (danach keine Lobbydaten mehr).</summary>
    public const string LobbyRemoved = "LobbyRemoved";

    /// <summary>Die Lobby gibt es nicht mehr (letzter Mensch gegangen).</summary>
    public const string LobbyClosed = "LobbyClosed";

    public async Task<LobbyResponse> CreateLobby(CreateLobbyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = lobbies.Create(request.Name, request.ColorId, request.Public, request.Options, Conquer.Server.Maintenance.ClientAddress.Key(Context.GetHttpContext()));
        if (result.IsSuccess)
        {
            await Enter(result.Value).ConfigureAwait(false);
        }

        return LobbyResponse.From(result);
    }

    public async Task<LobbyResponse> JoinLobby(string code, string name)
    {
        var result = lobbies.Join(code, name);
        if (result.IsSuccess)
        {
            await Enter(result.Value).ConfigureAwait(false);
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
            await Enter(result.Value).ConfigureAwait(false);

            // Wurde der Sitz zwischen Prüfen und Eintreten entfernt, die Verbindung wieder herausnehmen (Review #47)
            if (!lobbies.Member(lobbyId, token).IsSuccess)
            {
                connections.Remove(Context.ConnectionId);
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(lobbyId), CancellationToken.None).ConfigureAwait(false);
                return new LobbyResponse(false, null, -1, null, LobbyErrors.NotMember, "Kein Mitglied dieser Lobby.");
            }
        }

        return LobbyResponse.From(result);
    }

    public ImmutableArray<LobbySummary> ListLobbies() => lobbies.ListOpen();

    public Task<LobbyActionResponse> SetReady(Guid lobbyId, string token, bool ready) => Apply(lobbies.SetReady(lobbyId, token, ready));

    public Task<LobbyActionResponse> SetColor(Guid lobbyId, string token, int colorId) => Apply(lobbies.SetColor(lobbyId, token, colorId));

    public Task<LobbyActionResponse> SetDice(Guid lobbyId, string token, string? dice) => Apply(lobbies.SetDice(lobbyId, token, dice));

    public Task<LobbyActionResponse> SetPattern(Guid lobbyId, string token, string? pattern) => Apply(lobbies.SetPattern(lobbyId, token, pattern));

    public Task<LobbyActionResponse> SetOptions(Guid lobbyId, string token, LobbyOptions lobbyOptions) =>
        Apply(lobbies.SetOptions(lobbyId, token, lobbyOptions));

    public Task<LobbyActionResponse> AddAi(Guid lobbyId, string token) => Apply(lobbies.AddAi(lobbyId, token));

    /// <summary>Entfernt den Sitz mit der Kennung <paramref name="seatId"/> (nicht den Index, Review #47).</summary>
    public async Task<LobbyActionResponse> RemoveSeat(Guid lobbyId, string token, string seatId)
    {
        var result = lobbies.RemoveSeat(lobbyId, token, seatId);
        if (result.IsSuccess)
        {
            await Expel(lobbyId, seatId).ConfigureAwait(false);
        }

        return await Apply(result).ConfigureAwait(false);
    }

    public async Task<LobbyActionResponse> LeaveLobby(Guid lobbyId, string token)
    {
        var result = lobbies.Leave(lobbyId, token);
        if (!result.IsSuccess)
        {
            return new LobbyActionResponse(false, result.Error!.Code, result.Error.Message);
        }

        await Expel(lobbyId, result.Value.SeatId).ConfigureAwait(false);
        if (result.Value.Lobby is { } view)
        {
            await Publish(view).ConfigureAwait(false);
        }
        else
        {
            await Clients.Group(Group(lobbyId)).SendAsync(LobbyClosed, lobbyId, CancellationToken.None).ConfigureAwait(false);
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

        var result = await lobbies.StartAsync(lobbyId, token, seed).ConfigureAwait(false);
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

    /// <summary>Chat in der Lobby (F-10): nur Mitglieder, Text geprüft, je Sitz begrenzt, kein Verlauf.</summary>
    public async Task<ChatResponse> SendChat(Guid lobbyId, string token, string text)
    {
        var member = lobbies.Member(lobbyId, token);
        if (!member.IsSuccess)
        {
            return new ChatResponse(false, member.Error!.Code);
        }

        var clean = Conquer.Application.Chat.ChatRules.Normalize(text);
        if (!clean.IsSuccess)
        {
            return new ChatResponse(false, clean.Error!.Code);
        }

        var seat = member.Value.Lobby.Seats[member.Value.Seat];
        if (!chat.TryAcquire($"lobby:{lobbyId:N}:{seat.Id}"))
        {
            return new ChatResponse(false, ChatLimiter.Limited);
        }

        var message = new Conquer.Application.Chat.ChatMessage("lobby", lobbyId, seat.Id, seat.Name, clean.Value, clock.GetUtcNow());
        await Clients.Group(Group(lobbyId)).SendAsync(ChatMessage, message, CancellationToken.None).ConfigureAwait(false);
        return new ChatResponse(true, null);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    private async Task Enter(LobbyMembership membership)
    {
        // Eine Verbindung hängt an höchstens einer Lobby: die vorige Gruppe verlassen (Review #47)
        if (connections.Add(Context.ConnectionId, membership.Lobby.Id, membership.Lobby.Seats[membership.Seat].Id) is { } previous)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(previous), CancellationToken.None).ConfigureAwait(false);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, Group(membership.Lobby.Id), Context.ConnectionAborted).ConfigureAwait(false);
    }

    /// <summary>Nimmt alle Verbindungen eines Sitzes aus der Gruppe und teilt es ihnen mit.</summary>
    private async Task Expel(Guid lobbyId, string seatId)
    {
        foreach (var id in connections.Of(lobbyId, seatId))
        {
            connections.Remove(id);
            await Groups.RemoveFromGroupAsync(id, Group(lobbyId), CancellationToken.None).ConfigureAwait(false);
            await Clients.Client(id).SendAsync(LobbyRemoved, lobbyId, CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>Verteilen ohne das Abbruch-Token des Aufrufers: Trennt er gleich danach, kommt die Änderung trotzdem an.</summary>
    private Task Publish(LobbyView lobby) =>
        Clients.Group(Group(lobby.Id)).SendAsync(LobbyChanged, lobby, CancellationToken.None);

    internal static string Group(Guid lobbyId) => $"lobby:{lobbyId:N}";
}
