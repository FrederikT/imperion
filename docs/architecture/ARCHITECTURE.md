# Architektur

> Status: **Entwurf zur Umsetzung freigegeben** (Technologie vom Projektinhaber vorläufig bestätigt, HANDOFF §3).
> Begründungen verweisen auf Befunde in `docs/analysis/LEGACY_ANALYSIS.md` (M-x, S-x, T-x, P-x).

## 1. Zielbild

```
┌──────────────────────┐   SignalR (WebSocket)   ┌───────────────────────────────────────────┐
│ Frontend (Angular)   │ ◄─────────────────────► │ Conquer.Server (ASP.NET Core)             │
│ - SVG-Karte          │   Aktionen ►            │ - GameHub (SignalR), REST für Stammdaten  │
│ - Phasen-UI, Kampf   │   ◄ Ereignisse/Zustand  │ - EF Core (SQLite), Persistenz            │
│ - kein Regelwissen   │                         │ - Hosting, Auth (anonyme Sitzungstokens)  │
└──────────────────────┘                         └───────────────┬───────────────────────────┘
                                                                 │ ruft
                                                 ┌───────────────▼───────────────────────────┐
                                                 │ Conquer.Application                        │
                                                 │ - Spielverwaltung (GameSession, Locks)     │
                                                 │ - Lobby, Sitzplätze, Reconnect             │
                                                 │ - KI-Orchestrierung                        │
                                                 └───────────────┬───────────────────────────┘
                                                                 │ ruft
                                                 ┌───────────────▼───────────────────────────┐
                                                 │ Conquer.Engine (pure .NET, 0 Abhängigk.)   │
                                                 │ - Kartenmodell, Regeln, Zustandsmaschine   │
                                                 │ - Aktion → (Ereignisse, neuer Zustand)     │
                                                 │ - IRandomSource (seedbar)                  │
                                                 └───────────────────────────────────────────┘
```

Abhängigkeitsrichtung: `Server → Application → Engine`. Das Frontend kennt nur die DTOs/Ereignisse des Hubs.
Ein Architekturtest erzwingt, dass `Conquer.Engine` keine Referenz auf `Microsoft.AspNetCore.*`,
`Microsoft.EntityFrameworkCore.*` oder SignalR besitzt und `Conquer.Application` keine auf ASP.NET/EF.

## 2. Schichten

### 2.1 Conquer.Engine
- **Kartenmodell** (`MapDefinition`): Länder, Kontinente, ungerichtete Kanten, Kartentypen, Missionen. Wird aus
  `data/maps/<id>/map.json` geladen und beim Laden validiert (ADR-0003).
- **Spielzustand** (`GameState`): unveränderlich (C#-`record`s, `ImmutableArray`/`ImmutableDictionary`), enthält
  `Version`, Phase, aktiven Spieler, Besitz/Truppen je Land, Hände, Missionen, Zufallszustand.
- **Aktionen** (`PlaceArmies`, `Attack`, `Occupy`, `Fortify`, `TradeCards`, `EndPhase`, …) und **Ereignisse**
  (`ArmiesPlaced`, `DiceRolled`, `TerritoryConquered`, `PlayerEliminated`, `GameWon`, …).
- **Regelkern:** `GameRules.Apply(state, playerId, action) → Result<(newState, events)>`. Ungültige Aktionen
  liefern einen fachlichen Fehlercode, nie eine Exception (Gegenmittel zu F-1/F-4).
- **Zustandsmaschine** statt Booleans (T-3): `Setup → InitialPlacement → Reinforce → Attack → (Occupy) → Fortify → EndTurn`.
- **Zufall:** `IRandomSource` mit seedbarer Implementierung; der Zustand des Generators ist Teil des Spielzustands,
  damit Partien reproduzierbar und Wiederaufnahmen deterministisch sind (ADR-0001).
- **Regeloptionen** (`RuleSet`): z. B. Bewegungsregel, Verteidigerwürfel, Kartentauschwerte (E-3, E-4, E-6).

### 2.2 Conquer.Application
- `GameSession`: hält den aktuellen Zustand einer Partie, serialisiert Aktionen pro Partie (ein Schreiber,
  z. B. `SemaphoreSlim`/Channel), prüft Versionsnummer und Idempotenzschlüssel (ADR-0002).
- `LobbyService`: Lobby anlegen, beitreten, Farben, Bereit-Status, Start. Ein **gemeinsamer** Start durch den
  Server statt Start je Client (Gegenmittel zu L-11, M-5).
- `IGameRepository`, `IClock`, `IAiPlayer`: Schnittstellen, implementiert im Server bzw. in der KI.
- Lokale Hotseat-Partie = Partie, in der ein Client mehrere Sitze steuert. **Gleicher Code-Pfad** wie online.

### 2.3 Conquer.Server
- ASP.NET Core Minimal Hosting, `GameHub` (SignalR), Endpunkte für Kartendaten und Healthcheck.
- EF Core mit SQLite (ADR-0004): Partien als Snapshot (JSON des `GameState`) plus Ereignisprotokoll.
- Identität: anonymes Sitzungstoken je Sitz (zufällig, serverseitig), Grundlage für Reconnect (M-8) und
  Zugberechtigung (M-2, S-4). Kein Client hat Datenbankzugriff (S-3).
- Liefert in Produktion das gebaute Angular-Frontend als statische Dateien aus (ein Prozess, keine Kosten).

### 2.4 Frontend (Angular)
- Standalone Components, TypeScript `strict`, Signals für UI-Zustand.
- `GameClient`-Service kapselt die SignalR-Verbindung, wendet Zustands-Snapshots/Ereignisse anhand der
  Versionsnummer an, erkennt Lücken und fordert dann einen vollständigen Snapshot an.
- Karte als SVG aus `map.json` (Pfade + `legacyRenderTransform`), Tastatur-Navigation und Textalternativen
  (Barrierefreiheit, LEGACY_ANALYSIS §8).
- Keine Spielregeln im Client; Buttons werden anhand der vom Server gelieferten erlaubten Aktionen aktiviert.

## 3. Datenfluss einer Aktion

1. Client sendet `SubmitAction(gameId, expectedVersion, actionId, action)`.
2. Hub authentifiziert Sitz und Partie, übergibt an `GameSession`.
3. `GameSession` prüft `actionId` (bereits verarbeitet → gespeichertes Ergebnis zurück), `expectedVersion`
   (veraltet → Ablehnung mit aktueller Version), ruft `GameRules.Apply`.
4. Neuer Zustand wird persistiert (Snapshot + Ereignisse in einer Transaktion), `Version` steigt um 1.
5. Hub sendet `StateChanged(version, events, view)` an die Gruppe der Partie; verdeckte Informationen
   (Handkarten, Missionen anderer Spieler) werden pro Empfänger gefiltert.

## 4. Repository-Struktur

```
backend/
  Conquer.slnx
  src/Conquer.Engine/  src/Conquer.Application/  src/Conquer.Server/
  tests/Conquer.Engine.Tests/  tests/Conquer.Application.Tests/  tests/Conquer.Server.Tests/  tests/Conquer.Architecture.Tests/
frontend/                 # Angular-Workspace
e2e/                      # Playwright (ab M1)
data/maps/classic/        # abgeleitetes Kartenmodell (Skript in tools/map-data/)
assets/legacy/            # 1:1-Kopien mit MANIFEST.json
docs/                     # analysis, architecture, requirements, implementation
tools/                    # Skripte (Analyse, Kartendaten, Assets, Merge)
```

## 5. Vergleich mit Alternativen

| Thema | Gewählt | Alternative | Warum nicht (jetzt) |
|---|---|---|---|
| Transport | SignalR | rohe WebSockets, gRPC-Web, Polling | SignalR bringt Reconnect, Gruppen, Fallbacks und Typisierung mit; Polling ist genau das Legacy-Problem (P-5, M-7) |
| Regeln | serverseitige .NET-Engine | Regeln im Client (TS) oder geteilt | Client-Regeln ermöglichen Betrug (S-3); eine einzige Implementierung vermeidet Abweichungen |
| Zustand | unveränderlicher Snapshot + Ereignisse | Active Record / ORM-Entitäten als Spielzustand | Legacy zeigt doppelte Wahrheit (Z-1, M-4); Snapshots sind trivial testbar und reproduzierbar |
| Persistenz | Snapshot + Ereignisprotokoll (JSON in SQLite) | voll normalisiertes Schema, reines Event Sourcing | normalisiert ist für Spielzustand unnötig starr; reines Event Sourcing erhöht Komplexität ohne aktuellen Nutzen |
| Frontend | Angular | React, Blazor WASM | Vorgabe des Projektinhabers; Blazor würde Engine-Code im Client verlocken, was hier nicht gewollt ist |
| Lokale Partien | über denselben Server | Engine im Browser (WASM) offline | Vom Projektinhaber akzeptiert: aktive Serververbindung auch lokal; ein Code-Pfad statt zwei |

Abweichungen von der Vorgabe: keine.
