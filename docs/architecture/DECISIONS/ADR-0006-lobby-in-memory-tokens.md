# ADR-0006: Lobby im Speicher, Mitgliedstoken werden Sitzungstoken

- Status: Vorgeschlagen (Arbeitsgrundlage für M4; Bestätigung durch den Projektinhaber offen)
- Datum: 2026-11-30

## Kontext
M4 bringt Online-Partien mit getrennten Geräten (F-03 … F-05, F-08, F-09, F-11, F-52). Vor dem Start müssen sich
Mitspieler finden, Farben wählen, KI-Sitze ergänzen und sich bereit melden (MULTIPLAYER §2). Danach gilt für die
Partie das vorhandene Modell: je Sitz ein Token, gespeichert nur als Hash (MULTIPLAYER §1, ADR-0002). Es gibt keine
Benutzerkonten.

## Entscheidung
- **Lobbys liegen nur im Speicher** (`LobbyService` in `Conquer.Application`), nicht in SQLite. Sie leben Minuten bis
  Stunden; nach einem Neustart legt man eine neue an. Die Partie selbst wird ab dem Start wie bisher persistiert.
- **Einladungscode** aus 6 Zeichen ohne verwechselbare Zeichen (`ABCDEFGHJKMNPQRSTUVWXYZ23456789`), Groß-/Kleinschreibung
  egal, aus dem CSPRNG. Öffentliche Lobbys stehen zusätzlich in der Liste (F-04).
- **Mitgliedstoken:** Wer eine Lobby anlegt oder beitritt, erhält einmalig ein Token (256 Bit, wie Sitzungstoken);
  der Server hält nur den Hash. Beim Start übergibt die Lobby die Hashes an `GameService.CreateGameAsync`
  (`tokenHashes`); das Mitgliedstoken wird damit zum Sitzungstoken desselben Sitzes. Es gibt keinen zweiten Austausch
  von Geheimnissen, und der Server hält nie Klartext.
- Jeder Sitz hat zusätzlich eine **stabile, nicht geheime Kennung** (8 Hex-Zeichen), damit Clients ihren Sitz auch nach
  dem Entfernen anderer Sitze erkennen.
- **Verteilung über SignalR-Gruppen** (`/hubs/lobby`, Gruppe je Lobby): Lobbydaten sind für alle Mitglieder gleich und
  enthalten keine Geheimnisse. Partien bleiben bei der Verteilung je Verbindung (ADR-0002).
- **Regeln:** Leiter = Anleger; nur er ändert Regeln (nimmt die Bereitschaft der übrigen zurück), fügt KI-Sitze hinzu,
  entfernt Sitze und startet. Geht er, übernimmt der nächste Mensch; ohne Menschen wird die Lobby aufgelöst. Start mit
  mindestens 2 Sitzen, wenn alle Menschen bereit sind. Höchstens 6 Sitze, Farben atomar.
- **Schutz:** Anlegen von Lobbys teilt sich mit dem Anlegen von Partien das Kontingent je Adresse; höchstens 5 offene
  Lobbys je Adresse und 500 offene je Server (gestartete zählen nicht mit; höchstens 2000, die ältesten fallen weg); Beitreten je Adresse begrenzt. Offene Lobbys ohne Änderung entfernt die Wartung
  nach `Conquer:LobbyIdleHours` (Standard 24), gestartete nach `Conquer:StartedLobbyMinutes` (Standard 60).
- **Konsistenz:** Während der Start die Partie anlegt, sind Beitreten, Verlassen, Änderungen und Aufräumen gesperrt;
  das Anlegen hängt nicht an der Verbindung des Leiters, und eine Ausnahme gibt die Lobby wieder frei. Jede Sicht trägt
  eine Version. Entfernte und gegangene Sitze verlassen mit allen Verbindungen die Gruppe (`LobbyRemoved`).

## Konsequenzen
- Kein Datenbankschema für Lobbys, keine Migration.
- Ein Serverneustart löscht offene Lobbys (akzeptiert; die Clients zeigen „Lobby nicht gefunden“).
- Ein Client muss sein Mitgliedstoken sicher speichern (`localStorage`) und nach dem Start unter der Partie ablegen.

## Alternativen
- Lobbys in SQLite: überlebt Neustarts, aber Aufwand ohne echten Nutzen für kurzlebige Daten.
- Neues Sitzungstoken beim Start über einen eigenen Aufruf je Mitglied abholen: zusätzlicher Austausch, Klartext
  müsste bis zur Abholung im Speicher liegen.
