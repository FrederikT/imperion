# Imperion

Ein rundenbasiertes Strategiespiel um Länder, Kontinente und Reiche, gespielt im Browser: an einem Gerät
(Hotseat), online mit Freunden oder gegen eine KI. Zwei Karten stehen zur Wahl: **Modern** mit heutigen
Staatsgrenzen und **Antike** mit Reichen wie Roma, Byzantion, Sumer, dem Aztekenreich oder dem Mongolischen Reich.

## Herkunft

Imperion ist die Neuauflage von **[VPR „CONQUER | All risk all fun“](https://github.com/pbDS2h17a/VPR)**, einem
Klassenprojekt der Klassen PBS2H17A und PBD2H17A am bib International College in Paderborn. Das Original war ein
JavaFX-Desktopspiel. Diese Fassung übernimmt seine Spielidee, Regeln und Missionen, ist aber von Grund auf neu
geschrieben: als Webspiel mit eigenem Server, eigener Spiel-Engine, Online-Modus, KI und Tests.

Laut Absprache des Projektinhabers mit den Mitwirkenden des Originalprojekts dürfen Inhalte, Design und Grafiken
weiterverwendet werden. Code aus dem Original wird nicht kopiert. Übernommen sind nur noch
die beiden Musikstücke (CC BY 4.0); die übrigen alten Grafiken und Klänge nutzt das Spiel nach den Redesigns nicht mehr,
sie liegen nur im Original-Repository.

### Warum ein neuer Name und neue Karten

Das Original lehnte sich eng an ein bekanntes Brettspiel an: Name und Kartengeometrie stammten von dort. Für die
Neuauflage wurde beides bewusst ersetzt.

- **Eigene Identität.** „Imperion“ passt zu dem, worum es geht: Reiche aufbauen und verteidigen. Der Name trägt
  auch die neue Antike-Karte, auf der wirklich Imperien gegeneinander antreten.
- **Keine fremden Marken.** Spielregeln als solche sind frei, Namen und gezeichnete Spielbretter nicht unbedingt. Darum
  enthält Imperion keine fremden Marken, Logos, Anleitungstexte oder Verweise darauf.
- **Echte Geografie statt abgezeichneter Umrisse.** Beide Karten entstehen per Skript aus den gemeinfreien Daten von
  [Natural Earth](https://www.naturalearthdata.com): Die Grenzen folgen echten Staats- und Provinzgrenzen
  (Miller-Projektion). Die Karte „Modern“ bleibt dem Original in Gebieten je Kontinent, Nachbarschaften und Seewegen
  treu, sieht aber wie eine echte Weltkarte aus.
- **Eigene Texte.** Die Regelseite ist neu geschrieben, Missionstexte erzeugt das Spiel aus den Missionsdaten. Die
  alten Missionstexte und die alte Kartengeometrie sind aus dem Repository entfernt.

## Funktionen

- Hotseat für 2–6 Spieler an einem Gerät mit verdeckter Übergabe, Online-Lobbys mit Einladungscode, KI-Gegner
- Siegbedingung Weltherrschaft oder geheime Missionen, Karten tauschen mit steigenden Werten, neutrale Armee
- Kartenwahl Modern oder Antike, Antike-Karte im Pergament-Stil
- Kampfansicht mit 3D-Würfeln (three.js, cannon-es); die Augenzahlen bestimmt immer der Server
- Pause, Zug-Timer, Chat, Wiederaufnahme gespeicherter Partien
- Hell, Dunkel oder wie im System; per Tastatur bedienbar, Spieler zusätzlich zur Farbe an einem Symbol erkennbar,
  Kartenmuster je Spieler wählbar, reduzierte Bewegung wird respektiert

## Bilder

| | |
|---|---|
| ![Titelbildschirm](docs/images/titel.png) | ![Online-Lobby mit Einladungscode](docs/images/lobby.png) |
| Titelbildschirm | Online-Lobby mit Einladungscode |
| ![Karte Modern im Angriff](docs/images/karte-modern.png) | ![Karte Antike in der Startaufstellung](docs/images/karte-antike.png) |
| Karte Modern | Karte Antike |

![Kampf mit 3D-Würfeln](docs/images/kampf.png)

Kampf mit 3D-Würfeln. Die Bilder stammen aus dem laufenden Spiel und lassen sich mit
`node tools/scripts/readme-screenshots.cjs [baseURL]` neu erzeugen (Voraussetzungen: laufender Server mit
gebautem Frontend, `npm --prefix e2e ci`).

## Technik

| Teil | Technik |
|---|---|
| Spiel-Engine | .NET 10 (`backend/src/Conquer.Engine`), ohne Abhängigkeit auf Web oder Datenbank; alle Regeln laufen hier |
| Server | ASP.NET Core mit SignalR, EF Core mit SQLite (`backend/src/Conquer.Server`) |
| Client | Angular 22 (zoneless, Signals), keine Spielregeln im Client (`frontend/`) |
| Kartendaten | Python-Skripte unter `tools/map-data`, Ergebnis unter `data/maps` |
| Tests | xUnit (Engine, Architektur, Server), Vitest (Frontend), Playwright (E2E) |

Der Server ist autoritativ: Clients senden Aktionen, der Server prüft sie in der Engine und verteilt die Ereignisse.
Zufall kommt nur aus der injizierbaren Zufallsquelle der Engine; Tests laufen mit festem Seed.

## Starten

Voraussetzungen: .NET SDK 10, Node.js 24 (wie in der CI).

Entwicklung mit zwei Prozessen (Angular-Dev-Server mit Proxy auf den Server, Port 4200):

```bash
dotnet run --project backend/src/Conquer.Server --launch-profile http
```

```bash
npm --prefix frontend ci
npm --prefix frontend start
```

Ein Prozess: Frontend bauen, dann liefert der Server es selbst aus (`http://localhost:5021`).
`Conquer:WebRoot` ist absolut oder relativ zum Projektordner des Servers, per Umgebungsvariable `Conquer__WebRoot`.

```bash
npm --prefix frontend run build
dotnet run --project backend/src/Conquer.Server --launch-profile http --Conquer:WebRoot=../../../frontend/dist/frontend/browser
```

Ohne `Conquer:WebRoot` ist der Server reine API. Weitere Einstellungen (Abschnitt `Conquer`, auch als
Umgebungsvariable `Conquer__…`): `CreateGamesPerMinute` (10), `CallsPerSecond` (20), `SessionIdleMinutes` (30),
`FinishedGameRetentionDays` (30), `MaintenanceIntervalMinutes` (60), `AiActionDelayMs` (400), `AiBattleDelayMs` (2600), `AiPlaceDelayMs` (600),
`AiMaxActionsPerRun` (20000). Die SQLite-Datei steht unter `ConnectionStrings:Conquer`
(Standard `conquer.db` im Arbeitsverzeichnis).
Das Schema legt der Server beim Start per EF-Core-Migrationen an oder aktualisiert es. Neue Migration nach einer
Modelländerung: `dotnet tool restore`, dann
`dotnet ef migrations add <Name> --project backend/src/Conquer.Server -o Persistence/Migrations`.

## Tests

```bash
dotnet test backend/Conquer.slnx
npm --prefix frontend test
```

E2E: Playwright startet den Server selbst (Port 5099, eigene SQLite-Datei) und braucht das gebaute Frontend.

```bash
npm --prefix frontend run build
cd e2e
npm ci
npx playwright install chromium
npm test
```

## Mitwirken

Arbeitsregeln für Menschen und Coding-Agents stehen in [`AGENTS.md`](AGENTS.md): ein Thema je Branch und PR,
Conventional Commits, Merge nur mit grüner CI und dokumentiertem Review. Nach dem Klonen einmalig den lokalen Schutz
für `main` aktivieren:

```bash
git config core.hooksPath .githooks
```

Weitere Dokumentation: Regeln in [`docs/requirements/GAME_RULES.md`](docs/requirements/GAME_RULES.md), Funktionen in
[`docs/requirements/FEATURES.md`](docs/requirements/FEATURES.md), Entscheidungen in
[`docs/requirements/DECISIONS.md`](docs/requirements/DECISIONS.md), Architektur in
[`docs/architecture/DECISIONS`](docs/architecture/DECISIONS), Analyse des Originals in
[`docs/analysis/LEGACY_ANALYSIS.md`](docs/analysis/LEGACY_ANALYSIS.md).

## Lizenz

Code, Dokumentation und Kartendaten dieses Repositorys stehen unter der [MIT-Lizenz](LICENSE). Ausgenommen sind Dateien Dritter mit eigener Lizenz
(siehe Nennungen): Musik CC BY 4.0, Schriften SIL Open Font License 1.1, Kartendaten Natural Earth (gemeinfrei). Ältere Commits enthalten entferntes Material ungeklärter Herkunft (E-39, E-40,
siehe [`assets/legacy/MANIFEST.json`](assets/legacy/MANIFEST.json)); es steht nicht unter der MIT-Lizenz.

## Nennungen

- Musik: „Final Battle of the Dark Wizards“ und „Mechanolith“, Kevin MacLeod ([incompetech.com](https://incompetech.com)),
  [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
- Schriften: Spectral, Barlow Semi Condensed, Uncial Antiqua, EB Garamond, jeweils SIL Open Font License 1.1
- Kartendaten: [Natural Earth](https://www.naturalearthdata.com), gemeinfrei
- Bibliotheken: Angular, ASP.NET Core, SignalR, EF Core, three.js, cannon-es (jeweils MIT), RxJS (Apache 2.0), tslib (0BSD)

Alle übernommenen Dateien unter `assets/` sind mit Quelle und Lizenzstatus in
[`assets/legacy/MANIFEST.json`](assets/legacy/MANIFEST.json) erfasst. Imperion steht in keiner Verbindung zu
Herstellern anderer Brett- oder Computerspiele.
