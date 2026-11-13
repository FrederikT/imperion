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
