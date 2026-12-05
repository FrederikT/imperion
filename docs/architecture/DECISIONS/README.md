# Architecture Decision Records

Format: Kontext → Entscheidung → Konsequenzen → Alternativen. Status: `Vorgeschlagen`, `Angenommen`, `Ersetzt durch ADR-xxxx`.
Neue ADRs erhalten die nächste freie Nummer und werden im PR verlinkt.

| ADR | Titel | Status |
|---|---|---|
| [0001](ADR-0001-server-authoritative-engine.md) | Server-autoritative Engine mit Aktions-/Ereignismodell und seedbarem Zufall | Angenommen |
| [0002](ADR-0002-signalr-versioning-idempotency.md) | SignalR mit Versionsnummer pro Spielzustand und Idempotenzschlüssel | Angenommen |
| [0003](ADR-0003-map-model.md) | Kartenmodell: Logik getrennt von Geometrie/Theme, symmetrische Kanten | Angenommen (E-7, 14.11.2026) |
| [0004](ADR-0004-database-sqlite.md) | EF Core mit SQLite | Angenommen |
| [0005](ADR-0005-defender-dice-automatic.md) | Verteidigerwürfel automatisch maximal über eine Verteidigungsstrategie der Engine | Angenommen (E-6, 14.11.2026) |
| [0006](ADR-0006-lobby-in-memory-tokens.md) | Lobby im Speicher, Mitgliedstoken werden Sitzungstoken | Angenommen |
| [0007](ADR-0007-system-actions.md) | Systemaktionen des Servers (Zwangszugende, Aufgabe, Zeitlimit der Verteidigung) | Angenommen (E-25, E-28, 01.12.2026) |
| [0008](ADR-0008-pause.md) | Pause als Zustand der Engine (Systemaktionen, Stimmen, Zeitgeber ruhen) | Angenommen (E-32, 01.12.2026) |
| [0009](ADR-0009-map-selection.md) | Wählbare Karten je Partie (Modern, Antike) | Angenommen (E-34, 05.12.2026) |
| [0010](ADR-0010-3d-dice.md) | 3D-Würfel mit three.js und cannon-es, Ergebnis vom Server | Angenommen (E-36, 05.12.2026) |
