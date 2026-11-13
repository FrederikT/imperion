using Microsoft.AspNetCore.SignalR;

namespace Conquer.Server.Hubs;

/// <summary>
/// SignalR-Hub für Partien. Wird ab Schritt 7.7 um Aktionen und Ereignisse erweitert (ADR-0002).
/// </summary>
internal sealed class GameHub : Hub
{
    /// <summary>Verbindungstest: liefert die übergebene Nachricht zurück.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "SignalR ruft nur Instanzmethoden des Hubs auf.")]
    public string Ping(string message) => message;
}
