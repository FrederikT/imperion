using System.Text.Json;
using Conquer.Application;
using Conquer.Application.Games;
using Conquer.Application.Protocol;
using Conquer.Engine.Maps;
using Conquer.Server.Hubs;
using Conquer.Server.Maintenance;
using Conquer.Server.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<ConquerOptions>().Bind(builder.Configuration.GetSection("Conquer")).ValidateDataAnnotations().ValidateOnStart();

// Kartendaten aus data/ (ins Ausgabeverzeichnis kopiert, ADR-0003); die Engine liest nur den logic-Teil.
var dataDirectory = Path.GetFullPath(builder.Configuration["Conquer:DataDirectory"] ?? Path.Combine(AppContext.BaseDirectory, "data"));
// ADR-0009: wählbare Karten; die erste ist der Standard. Feste Liste, die ID stammt nie aus einer Anfrage als Pfad.
string[] mapIds = ["classic", "antike"];
var mapPaths = mapIds.ToDictionary(id => id, id => Path.Combine(dataDirectory, "maps", id, "map.json"), StringComparer.Ordinal);
var maps = new List<MapDefinition>();
foreach (var id in mapIds)
{
    if (!File.Exists(mapPaths[id]))
    {
        throw new InvalidOperationException($"Karte '{id}' fehlt: {mapPaths[id]} (Conquer:DataDirectory prüfen).");
    }

    var loaded = MapLoader.Parse(await File.ReadAllTextAsync(mapPaths[id]).ConfigureAwait(false));
    if (loaded.Id != id)
    {
        throw new InvalidOperationException($"Karte '{mapPaths[id]}' hat die ID '{loaded.Id}' statt '{id}'.");
    }

    maps.Add(loaded);
}


// ADR-0004: SQLite über EF Core; Verbindungszeichenfolge per Konfiguration/Umgebungsvariable, ohne Secrets im Repo.
builder.Services.AddDbContextFactory<ConquerDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Conquer") ?? "Data Source=conquer.db"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IGameRepository, EfGameRepository>();
builder.Services.AddSingleton(sp => new GameService(maps, sp.GetRequiredService<IGameRepository>(), sp.GetRequiredService<TimeProvider>()));
builder.Services.AddSingleton<Conquer.Application.Lobbies.LobbyService>();
builder.Services.AddSingleton<ConnectionRegistry>();
builder.Services.AddSingleton<LobbyConnections>();
builder.Services.AddSingleton<ChatLimiter>();
builder.Services.AddSingleton<GameBroadcaster>();
builder.Services.AddSingleton<AiDriver>();
builder.Services.AddSingleton<AbsenceWatcher>();
builder.Services.AddSingleton<DefenseTimer>();
builder.Services.AddSingleton<PauseCoordinator>();
builder.Services.AddSingleton<TurnTimer>();
builder.Services.AddSingleton<RateLimitHubFilter>();
builder.Services.AddSingleton<ConnectionLimitMiddleware>();
builder.Services.AddSingleton<MaintenanceService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<MaintenanceService>());

builder.Services
    .AddSignalR(o =>
    {
        o.MaximumReceiveMessageSize = 32 * 1024; // Missbrauchsschutz (MULTIPLAYER §6)
        o.AddFilter<RateLimitHubFilter>(); // Issue #19
    })
    .AddJsonProtocol(o => o.PayloadSerializerOptions = new JsonSerializerOptions(GameJson.Options));

var app = builder.Build();
_ = app.Services.GetRequiredService<AbsenceWatcher>(); // abonniert die verteilten Aktionen (F-55)
_ = app.Services.GetRequiredService<DefenseTimer>(); // abonniert die verteilten Aktionen (GR-A-08)
_ = app.Services.GetRequiredService<TurnTimer>(); // abonniert die verteilten Aktionen (F-60)

// Schema anlegen (M1 ohne Migrationen, siehe ADR-0004 Nachtrag).
await using (var scope = app.Services.CreateAsyncScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ConquerDbContext>>();
    await using var db = await factory.CreateDbContextAsync().ConfigureAwait(false);
    await db.Database.EnsureCreatedAsync().ConfigureAwait(false);
    await SchemaUpgrade.ApplyAsync(db).ConfigureAwait(false);
}

app.MapGet("/health", () => Results.Ok(new HealthResponse("ok", ApplicationInfo.RulesModelVersion)));

// Stammdaten für das Frontend: Karte (inkl. Geometrie) und Farbtheme, unverändert aus data/.
// Nur bekannte IDs werden ausgeliefert (kein Pfad aus der Anfrage); absolute Pfade über PhysicalFile.
var colorsPath = Path.Combine(dataDirectory, "themes", "classic", "colors.json");
app.MapGet("/api/maps/{id}", (string id) => mapPaths.TryGetValue(id, out var path)
    ? Results.File(path, "application/json")
    : Results.NotFound());
app.MapGet("/api/themes/{id}/colors", (string id) => id == "classic"
    ? Results.File(colorsPath, "application/json")
    : Results.NotFound());

app.UseMiddleware<ConnectionLimitMiddleware>(); // ROADMAP 11.4: Verbindungsaufbau je Adresse begrenzt
app.MapHub<GameHub>("/hubs/game");
app.MapHub<LobbyHub>("/hubs/lobby");

// NF-13: ein Prozess liefert auch das gebaute Frontend aus (Conquer:WebRoot, absolut oder relativ zum Inhaltsstamm).
// Ohne Einstellung bleibt der Server reine API (Entwicklung mit `ng serve` und Proxy).
var webRoot = builder.Configuration["Conquer:WebRoot"];
if (!string.IsNullOrWhiteSpace(webRoot))
{
    var webRootPath = Path.GetFullPath(webRoot, builder.Environment.ContentRootPath); // relativ zum Inhaltsstamm
    if (!File.Exists(Path.Combine(webRootPath, "index.html")))
    {
        throw new InvalidOperationException($"Conquer:WebRoot '{webRootPath}' enthält keine index.html.");
    }

    var files = new PhysicalFileProvider(webRootPath);
    app.Lifetime.ApplicationStopped.Register(files.Dispose);
    // index.html nie aus dem Cache (sonst bleibt nach einem neuen Build eine alte Shell mit alten Bundle-Namen stehen)
    var staticFiles = new StaticFileOptions
    {
        FileProvider = files,
        OnPrepareResponse = context =>
        {
            if (string.Equals(context.File.Name, "index.html", StringComparison.OrdinalIgnoreCase))
            {
                context.Context.Response.Headers.CacheControl = "no-cache";
            }
        },
    };
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
    app.UseStaticFiles(staticFiles);

    // Unbekannte API-Pfade bleiben 404, statt die Angular-Seite zu liefern; alle übrigen Pfade ohne Dateiendung
    // (Client-Routen wie /game/{id}) bekommen index.html.
    app.Map("/api/{**rest}", () => Results.NotFound());
    app.MapFallbackToFile("index.html", staticFiles);
}

await app.RunAsync().ConfigureAwait(false);

/// <summary>Antwort des Healthchecks.</summary>
/// <param name="Status">„ok“, wenn der Server läuft.</param>
/// <param name="RulesModelVersion">Version des Regelmodells.</param>
internal sealed record HealthResponse(string Status, int RulesModelVersion);

/// <summary>Einstiegspunkt; partiell, damit Integrationstests ihn per WebApplicationFactory hosten können.</summary>
public partial class Program;
