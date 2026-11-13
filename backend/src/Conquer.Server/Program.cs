using Conquer.Application;
using Conquer.Server.Hubs;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new HealthResponse("ok", ApplicationInfo.RulesModelVersion)));
app.MapHub<GameHub>("/hubs/game");

await app.RunAsync().ConfigureAwait(false);

/// <summary>Antwort des Healthchecks.</summary>
/// <param name="Status">„ok“, wenn der Server läuft.</param>
/// <param name="RulesModelVersion">Version des Regelmodells.</param>
internal sealed record HealthResponse(string Status, int RulesModelVersion);

/// <summary>Einstiegspunkt; partiell, damit Integrationstests ihn per WebApplicationFactory hosten können.</summary>
public partial class Program;
