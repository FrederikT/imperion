# ADR-0004: Datenbank – EF Core mit SQLite

- Status: Angenommen
- Datum: 2026-11-13

## Kontext
Vorgabe: EF Core, keine kostenpflichtige Infrastruktur. Legacy hing an einer nicht mehr erreichbaren
Schul-MySQL (LEGACY_ANALYSIS §0, HANDOFF §6); ohne DB startete die Anwendung nicht sinnvoll (P-3). Persistiert werden nur Lobbys, Partie-Snapshots, Ereignisprotokolle und Sitzungstokens;
Stammdaten kommen aus `map.json`.

## Entscheidung
- SQLite über `Microsoft.EntityFrameworkCore.Sqlite` für Entwicklung, Tests und den ersten Betrieb.
- Tabellen: `Games` (Id, Status, Version, SnapshotJson, RuleSetJson, CreatedAt, UpdatedAt), `GameEvents`
  (GameId, Version, Type, PayloadJson), `Seats` (GameId, SeatIndex, TokenHash, DisplayName, Color, IsAi),
  `ProcessedActions` (GameId, ActionId, ResultVersion), `Lobbies` (Id, Code, LeaderSeat, Status, CreatedAt).
- Chat wird nicht dauerhaft persistiert (nur im Speicher je Partie, begrenzte Länge). Aufbewahrung und
  Bereinigung beendeter Partien regelt `NON_FUNCTIONAL.md` NF-15.
- Optimistische Nebenläufigkeit über `Version` als Concurrency Token.
- EF-Core-Migrationen; Integrationstests nutzen SQLite In-Memory.
- Provider-spezifisches SQL ist verboten; ein Wechsel auf PostgreSQL bleibt durch Provider-Tausch möglich.

## Konsequenzen
- Null Infrastruktur, Datei-DB, CI ohne Dienste-Container.
- SQLite skaliert schreibend begrenzt; für wenige parallele Partien ausreichend.

## Alternativen
- PostgreSQL: robuster, braucht aber Infrastruktur. Später möglich.
- Nur In-Memory: kein Reconnect/Wiederaufnahme nach Neustart (L-37, M-8).

## Nachtrag (14.11.2026, umgesetzt in #18)
- Umgesetzt sind `Games`, `Seats`, `GameEvents` und `ProcessedActions`; `Lobbies` folgt mit M4.
- Für M1 legt der Server das Schema mit `EnsureCreated` an, **ohne Migrationen**: Es gibt noch keinen Betrieb mit
  Bestandsdaten. Vor der ersten Schemaänderung nach einer Veröffentlichung werden EF-Core-Migrationen eingeführt
  (eigener PR); bis dahin wird eine lokale Datei bei Schemaänderungen gelöscht.
- Paketversion `Microsoft.EntityFrameworkCore.Sqlite` 10.0.15: die Version 10.0.0 zieht eine SQLite-Bibliothek mit
  bekannter hoher Schwachstelle nach (GHSA-2m69-gcr7-jv3q) und wird von der Restore-Prüfung abgewiesen.

## Nachtrag (05.12.2026, F-67)
- Erste Schemaänderung mit Bestandsdaten beim Projektinhaber: neue Spalte `Seats.DiceStyle` (nullable). Statt die
  lokale Datei zu löschen, ergänzt `SchemaUpgrade` beim Start fehlende Spalten per `ALTER TABLE … ADD COLUMN`.
  Das gilt nur für additive, nullable Spalten. Vor einer Veröffentlichung bleibt die Umstellung auf EF-Core-Migrationen
  offen (eigener PR).

## Nachtrag 2 (05.12.2026, Freigabe Projektinhaber)
- Das Schema entsteht jetzt aus **EF-Core-Migrationen** (`backend/src/Conquer.Server/Persistence/Migrations`,
  erste Migration `InitialCreate`). `DatabaseSetup.MigrateAsync` ersetzt `EnsureCreated` und `SchemaUpgrade`.
- Bestandsdateien aus der Zeit vor den Migrationen (Tabelle `Games` vorhanden, `__EFMigrationsHistory` fehlt) werden
  einmalig übernommen: fehlende Spalte `Seats.DiceStyle` ergänzen, `InitialCreate` als angewendet eintragen. Danach
  laufen nur noch Migrationen.
- Werkzeug: `dotnet-ef` 10.0.15 als lokales Tool (`dotnet-tools.json`), `Microsoft.EntityFrameworkCore.Design` 10.0.15
  nur zur Entwurfszeit (`PrivateAssets=all`). Neue Migration:
  `dotnet tool restore`, dann `dotnet ef migrations add <Name> --project backend/src/Conquer.Server -o Persistence/Migrations`.
- Test `MigrationTests` schlägt fehl, wenn das Modell ohne passende Migration geändert wird.
