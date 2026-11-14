# Architektur

> Status: **Entwurf, Arbeitsgrundlage** (Technologie vom Projektinhaber vorläufig bestätigt, HANDOFF §3;
> eine Freigabe dieses Dokuments durch den Projektinhaber steht aus).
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
- **Regelkern:** `GameRules.Apply(map, state, playerId, action) → Result<(newState, events)>`. Ungültige Aktionen
  liefern einen fachlichen Fehlercode, nie eine Exception (Gegenmittel zu F-1/F-4).
- **Zustandsmaschine** statt Booleans (T-3):
  ```
  Setup → InitialPlacement → [Turn:]
    Reinforce(TradeCards? → Place) → Attack ⇄ Occupy
                                      └─ nach Eliminierung mit ≥ 6 Karten: Occupy → ForcedTrade(Trade…, Place) → Attack
    → Fortify → EndTurn(Karte ziehen, falls erobert) → nächster Spieler
  → GameOver
  ```
  Kartentausch (GR-V-03), Pflichttausch nach Eliminierung (GR-K-05) und Kartenziehen am Zugende (GR-A-07) sind
  eigene Unterzustände bzw. Schritte (Regel-IDs siehe `GAME_RULES.md`).
  Karten (7.6): Kartenidentität = Land-ID; Hände, Nachzieh- und Ablagestapel liegen im Zustand (Reihenfolge und
  fremde Hände verlassen den Server nie). Reihenfolge nach einer Eliminierung: Kartenübergabe → Nachrücken → bei
  ≥ 6 Karten `ForcedTrade` (tauschen bis < 5, setzen) → Angriff; beim Sieg entfällt der Pflichttausch. Am Zugende:
  Karte ziehen (leerer Stapel → Ablage mischen) → `TurnEnded` → Zugbeginn. Ereignisse mit Kartenidentität
  (`CardDrawn`, `CardsTransferred`) sind `PrivateGameEvent` und werden für andere Sitze geschwärzt.
  Auslegung (Review #16): Getauscht werden darf während der ganzen Verstärkungsphase, nicht nur vor dem ersten
  Setzen (das Ergebnis ist dasselbe, GR-V-03 verlangt nur, dass ab 5 Karten zuerst getauscht wird); im Pflichttausch
  darf auch unter 5 Karten weiter getauscht werden. Beides ändert keine Regel aus `GAME_RULES.md`.
  Umsetzung von `Occupy` (GR-A-06): Bei der Eroberung rückt die Mindestzahl sofort nach, damit nie ein Land ohne
  Einheiten existiert; die Aktion `Occupy(gesamt)` legt danach die Gesamtzahl fest. `EndAttack` wechselt zu `Fortify`.
- **Zufall:** `IRandomSource` mit seedbarer Implementierung; der Zustand des Generators ist Teil des Spielzustands,
  damit Partien reproduzierbar und Wiederaufnahmen deterministisch sind (ADR-0001).
- **Regeloptionen** (`RuleSet`, `GAME_MODES.md`): Jede Option wählt eine austauschbare Regel. Erweiterungsstellen,
  damit spätere Varianten ohne Umbau hinzukommen (Entscheidungen E-3 … E-6):
  - `IFortifyRule` (E-3): Standard `ConnectedOnce` (Breitensuche über eigene Länder, umgesetzt in 7.4); `AdjacentOnce`/`Unlimited` vorgesehen.
  - `ICardValueRule` (E-4): Standard `Escalating` (umgesetzt in 7.6); `Fixed` vorgesehen. Kartensymbole sind ein offener Wertebereich,
    ein Joker ist ein weiteres Symbol, das in `IsValidSet` jedes Symbol ersetzt.
  - `IDefenderDiceStrategy` je Sitz (E-6, ADR-0005): Standard `AutomaticMax` (umgesetzt in 7.3); manuelle Wahl und KI-Strategien vorgesehen.
    Die Engine ruft die Strategie auf und validiert das Ergebnis; Clients übermitteln keine Verteidigerwahl.
  - Sitzarten `Human`, `Ai` und vorgesehen `Neutral` (E-5): Eine neutrale Armee ist ein Sitz ohne eigenen Zug. Für
    `TwoPlayer = NeutralArmy` betrifft das Aufbau und Zugreihenfolge, zusätzlich ignoriert `IVictoryCondition` den
    neutralen Sitz (er muss nicht eliminiert werden), und er verteidigt mit einer eigenen `IDefenderDiceStrategy`.
  - Siegbedingung `IVictoryCondition` (E-1): Standard Weltherrschaft (umgesetzt in 7.5, geprüft bei jeder Eroberung); Missionen (Daten in `map.json`) vorgesehen.
  - Ausgeschiedene Spieler (GR-S-01) bleiben in `TurnOrder` und sind markiert (`Eliminated`); der Zugwechsel überspringt sie.
- **Kartendaten** sind von Geometrie und Grafiken getrennt: Die Engine liest nur `logic` (ADR-0003); SVG-Pfade und
  Legacy-Grafiken nutzt ausschließlich das Frontend (E-9).

### 2.2 Conquer.Application

Umgesetzt in 7.7a: `GameSession` (SemaphoreSlim als ein Schreiber, `expectedVersion`, Idempotenzschlüssel der letzten
256 Aktionen, Persistieren vor der Rückmeldung), `GameService` (Anlegen, Tokens, Autorisierung, Laden), `ViewFactory`
(Sicht je Betrachter, Schwärzen privater Ereignisse) und `GameJson` (Polymorphie über `type`, unbekannte Felder in
Client-Aktionen werden abgelehnt).

- `GameSession`: hält den aktuellen Zustand einer Partie, serialisiert Aktionen pro Partie (ein Schreiber,
  z. B. `SemaphoreSlim`/Channel), prüft Versionsnummer und Idempotenzschlüssel (ADR-0002).
- `LobbyService`: Lobby anlegen, beitreten, Farben, Bereit-Status, Start. Ein **gemeinsamer** Start durch den
  Server statt Start je Client (Gegenmittel zu L-11, M-5).
- `IGameRepository`, `IClock`, `IAiPlayer`: Schnittstellen, implementiert im Server bzw. in der KI.
- Lokale Hotseat-Partie = Partie, in der ein Client mehrere Sitze steuert. **Gleicher Code-Pfad** wie online.

### 2.3 Conquer.Server

Umgesetzt in 7.7b: `GameHub` (`CreateGame`, `Attach`, `SubmitAction`, `GetSnapshot`, Push `StateChanged` je Verbindung
mit eigener Sicht und geschwärzten Ereignissen; Hotseat = Sicht des aktiven Sitzes), `/api/maps/{id}` und
`/api/themes/{id}/colors`, `EfGameRepository` (SQLite, Snapshot + Ereignisse + verarbeitete Aktion in einer
Transaktion, Version als Concurrency Token). Fester Seed nur mit `Conquer:AllowFixedSeed` (Entwicklung/E2E).
Nachrichten an den Hub sind auf 32 KB begrenzt.

- ASP.NET Core Minimal Hosting, `GameHub` (SignalR), Endpunkte für Kartendaten und Healthcheck.
- EF Core mit SQLite (ADR-0004): Partien als Snapshot (JSON des `GameState`) plus Ereignisprotokoll.
- Identität: anonymes Sitzungstoken je Sitz, erzeugt mit `System.Security.Cryptography.RandomNumberGenerator`
  (nie über `IRandomSource`), Grundlage für Reconnect (M-8) und Zugberechtigung (M-2, S-4). Gespeichert wird nur
  ein Hash. SignalR überträgt das Token bei WebSockets als Query-Parameter `access_token`; dieser wird im
  Request-Logging maskiert (NF-14). Kein Client hat Datenbankzugriff (S-3).
- Liefert in Produktion das gebaute Angular-Frontend als statische Dateien aus (ein Prozess, keine Kosten).

### 2.4 Frontend (Angular)
- Standalone Components, TypeScript `strict`, Signals für UI-Zustand.
- `GameClient`-Service kapselt die SignalR-Verbindung, wendet Zustands-Snapshots/Ereignisse anhand der
  Versionsnummer an, erkennt Lücken und fordert dann einen vollständigen Snapshot an.
- Karte als SVG aus `map.json` (Pfade + `legacyRenderTransform`), Tastatur-Navigation und Textalternativen
  (Barrierefreiheit, LEGACY_ANALYSIS §8).
- Keine Spielregeln im Client; Buttons werden anhand der vom Server gelieferten erlaubten Aktionen aktiviert.

## 3. Datenfluss einer Aktion

1. Client sendet `SubmitAction(gameId, seat, actionId, expectedVersion, action)` (verbindliche Signatur:
   `docs/requirements/MULTIPLAYER.md` §3).
2. Hub authentifiziert Sitz und Partie, übergibt an `GameSession`.
3. `GameSession` prüft `actionId` (bereits verarbeitet → gespeichertes Ergebnis zurück), `expectedVersion`
   (veraltet → Ablehnung mit aktueller Version), ruft `GameRules.Apply`.
4. Neuer Zustand wird persistiert (Snapshot + Ereignisse in einer Transaktion), `Version` steigt um 1.
5. Hub sendet `StateChanged(version, events, view)` an die Gruppe der Partie. `view` ist eine eigene
   **Sicht-Projektion** (`PlayerView`), nie der `GameState` selbst:
   - **nie enthalten:** Zustand des Zufallsgenerators, Reihenfolge von Nachziehstapel und Ablagestapel
     (nur deren Anzahl), Seeds;
   - **nur für den eigenen Sitz:** Handkarten, Mission;
   - **öffentlich:** Besitz und Truppen, Phase, Kartenanzahl je Spieler, Würfelergebnisse.
   Ein Test prüft, dass die serialisierte Sicht keines der „nie“-Felder enthält.

## 4. Repository-Struktur

```
backend/
  Conquer.slnx
  src/Conquer.Engine/  src/Conquer.Application/  src/Conquer.Server/
  tests/Conquer.Engine.Tests/  tests/Conquer.Application.Tests/  tests/Conquer.Server.Tests/  tests/Conquer.Architecture.Tests/
frontend/                 # Angular-Workspace
e2e/                      # Playwright (ab M1)
data/maps/classic/        # abgeleitetes Kartenmodell (Skript in tools/map-data/)
data/themes/classic/      # Darstellung: Farben, Namen je Sprache (nicht Teil der Engine-Logik)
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
