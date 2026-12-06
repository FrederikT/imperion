# Übergabe an Claude Code: VPR Rework nach Phase 1

> **Historisch:** Stand vor den Entscheidungen E-1 … E-9 vom 14.11.2026. Maßgeblich sind jetzt
> `docs/requirements/DECISIONS.md` und `AGENTS.md`. Der hier genannte Projektauftrag existiert nicht (X-1, geschlossen 15.11.2026).
> Sichtbarkeit (privat) und fehlende Branch Protection sind überholt durch E-58 und E-59 (Repo öffentlich, Ruleset auf `main`).
>
> Stand: 13.11.2026. Lies diese Datei vollständig, bevor du irgendetwas anlegst. Sie ersetzt eine erneute Legacy-Analyse. Der Projektauftrag (`VPR Rework – Projektauftrag für autonome Coding-Agents`) bleibt die übergeordnete Quelle. Bei Widersprüchen gilt der Auftrag, und du meldest den Widerspruch.

## 1. Was erledigt ist (Phase 1)

| Ergebnis | Pfad | Inhalt |
|---|---|---|
| Legacy-Analyse | `docs/analysis/LEGACY_ANALYSIS.md` | Funktionskatalog L-01…L-38, Regelkatalog R-xx, Stammdaten, DB-Schema, Multiplayer, Prüfung der 6 Vorab-Befunde, technische Befunde, offene Entscheidungen E-1…E-8 |
| Asset-Inventar | `docs/analysis/ASSET_INVENTORY.md` | Alle 68 Dateien mit SHA-256, Nutzung, Lizenzstatus, Zielpfad; 13 nur in der Historie vorhandene Dateien mit Commit zum Wiederherstellen |
| Kartendaten | `docs/analysis/data/classic-map.legacy.json` | 42 Länder (Name, Kontinent, Nachbarn, SVG-Pfad, Label-Position, Kartentyp), 6 Kontinente, 15 Missionen, 6 Farben, 17 Seewege, Render-Transformation. Seit E-39 ohne SVG-Pfade, Label-Positionen, Seewege und Missionstexte |
| Render-Gegenprobe | entfernt (E-39), früher `docs/analysis/data/legacy-map-check.png` | Aus der JSON neu gerenderte Karte. Nachweis, dass Geometrie, Labels und Seewege konsistent sind |
| Skripte | `tools/legacy-analysis/extract.py` (`render.js` entfernt, E-39) | Reproduzieren JSON und PNG aus dem Legacy-Klon |

**Legacy-Referenz-Commit:** `05d1969f6d7c87c249b1cac7330eb9b7453916c5` (Branch `development`, Repo `pbDS2h17a/VPR`). Das Legacy-Repo wird **nie** verändert.

## 2. Die fünf Befunde, die die Planung bestimmen

1. Das Legacy-Spiel implementiert nur einen Teil der Regeln (keine Verstärkungsformel, keine Boni, Karten, Missionen oder Siegbedingung). Die Daten dafür sind vorhanden. Deshalb ist zuerst E-1 zu klären (§5).
2. Online-Multiplayer existierte faktisch nicht (nur der Host hatte eine Engine). Es gibt **kein Legacy-Verhalten, das im Multiplayer bewahrt werden muss**.
3. Die Nachbarschaftsdaten enthalten genau 2 einseitige Kanten (3→13, 19→17). Beim Import werden sie symmetrisch korrigiert und per Test abgesichert.
4. Kein Legacy-Code darf ins neue Repo. `SqlHelper.java` enthält Zugangsdaten, die Historie enthält 3 Zugangsdatensätze.
5. Grafiken, SVG-Geometrie und Sounds haben überwiegend ungeklärte Herkunft (Status PRÜFEN). Die Musik ist CC BY 4.0 (Kevin MacLeod) mit Nennungspflicht.

## 3. Verbindliche Rahmenbedingungen (vom Projektinhaber bestätigt)

| Thema | Entscheidung |
|---|---|
| GitHub | Persönliches Konto des Projektinhabers, **GitHub Free**, neues Repo **privat**. Sichtbarkeit niemals ändern |
| Branch Protection | Auf GitHub Free für private Repos **nicht verfügbar**. Kein Workaround (z. B. Repo öffentlich machen) |
| Review | Kein verpflichtendes GitHub-Approval, kein Bot-Konto. Jeder PR erhält einen Code-Review durch einen **anderen Agenten** als den implementierenden (Subagent mit frischem Kontext) |
| Merge | Nur wenn alle CI-Checks grün sind und keine kritischen Review-Findings offen sind. Danach darf der Agent selbst mergen und den Branch löschen |
| `main` | **Keine direkten Pushes**. Einzige Ausnahme: der initiale Bootstrap-Commit eines leeren Repos (§4, Schritt 1) |
| Technologie | Angular (TypeScript strict, Standalone), ASP.NET Core, SignalR, eigenständige .NET-Engine, EF Core. Vorläufig bestätigt; nur bei konkreten technischen Gegenargumenten neu diskutieren |
| Kosten | Keine kostenpflichtige Infrastruktur. Achtung: Private Repos auf GitHub Free haben ein begrenztes Kontingent an Actions-Minuten pro Monat, also CI schlank halten (Caching, Pfadfilter, keine Matrix ohne Grund) |
| Arbeitsverzeichnis | Lokaler Ordner `Risiko-Rework` des Projektinhabers. Dorthin wird das neue Repo geklont. Der Legacy-Inhalt liegt im Nachbarordner `VPR` (nur lesen) |

### Ersatz für die fehlende Branch Protection

Weil GitHub die Regeln nicht erzwingt, setzt du sie selbst durch und dokumentierst sie in `AGENTS.md`:

1. **Lokaler Schutz:** Ein versionierter Git-Hook (`.githooks/pre-push`, aktiviert per `git config core.hooksPath .githooks`) verweigert Pushes auf `refs/heads/main`.
2. **Merge nur per Skript oder Befehlsfolge:** `gh pr checks <nr> --watch` muss erfolgreich enden, danach `gh pr merge <nr> --squash --delete-branch`. Nie `--admin`, nie lokal mergen und pushen.
3. **CI auf `main` nach jedem Merge:** Schlägt sie fehl, hat das Beheben Vorrang vor jeder neuen Arbeit (Fix-PR).
4. **Review-Nachweis im PR:** Der Review-Agent schreibt sein Ergebnis als PR-Kommentar mit Findings und Schweregrad. Ein Review durch denselben Agent wird nicht als unabhängig ausgegeben.

## 4. Nächste Schritte (in dieser Reihenfolge)

Jeder Schritt endet mit einem überprüfbaren Ergebnis. Ab Schritt 2 läuft jeder Schritt über einen eigenen Branch und PR.

### Schritt 1: Repository anlegen (Bootstrap)
- [ ] Prüfen: `gh auth status` zeigt das persönliche Konto. Falls nicht oder falls Rechte fehlen: **Blockade dokumentieren und stoppen**, nicht umgehen.
- [ ] Repo anlegen: `gh repo create <konto>/<name> --private` (Namensvorschlag `conquer-rework`, finaler Name ist Sache des Projektinhabers, siehe E-8). In den Ordner `Risiko-Rework` klonen.
- [ ] Bootstrap-Commit direkt auf `main` (einzige Ausnahme): `README.md` (Kurzbeschreibung und Legacy-Referenz-Commit), `.gitignore` (.NET, Node, Angular, IDEs), `.editorconfig`, `.gitattributes` (LF, Binärdateien), `.githooks/pre-push`, `HANDOFF.md` und der komplette Inhalt dieses Phase-1-Pakets.
- **Ergebnis:** privates Repo mit `main`. `git push origin main` wird lokal vom Hook abgewiesen.

### Schritt 2: Agent-Regeln (`docs/agents`-Branch)
- [ ] `AGENTS.md` nach Projektauftrag §6 und §8, ergänzt um §3 dieser Datei (Ersatz-Schutz, Merge-Befehlsfolge, Review-Ablauf, Definition of Done).
- [ ] `.github/pull_request_template.md` mit den Pflichtabschnitten aus Auftrag §8 (Ziel, Features, Änderungen, Testnachweise, ADRs, Einschränkungen, Review-Ergebnis).
- **Ergebnis:** gemergter PR. Ab hier gilt der Workflow für alles Weitere.

### Schritt 3: Architektur (`docs/architecture`)
- [ ] `docs/architecture/ARCHITECTURE.md`: Zielbild mit Schichten `Engine` (pure .NET, keine Abhängigkeiten) → `Application` (Spielverwaltung, Lobby, KI-Orchestrierung) → `Server` (ASP.NET Core, SignalR-Hub, EF Core) ← `Frontend` (Angular). Lokale und Online-Partien laufen über denselben Server-Core (Auftrag §5).
- [ ] ADRs in `docs/architecture/DECISIONS/`, mindestens:
  - ADR-0001 Server-autoritative Engine mit Aktions- und Ereignismodell, seedbarer Zufall (Begründung: Legacy M-1…M-9, S-3)
  - ADR-0002 SignalR mit Versionsnummer pro Spielzustand und Idempotenzschlüssel pro Aktion (Begründung: Legacy P-4/M-4/M-9)
  - ADR-0003 Kartenmodell: logisches Modell (IDs, ungerichtete Kanten) getrennt von Geometrie und Theme; Korrektur der zwei einseitigen Kanten
  - ADR-0004 Datenbank für EF Core. Empfehlung: SQLite für Entwicklung und Tests (null Infrastruktur, kostenlos), Wechsel offen halten. Begründen, falls du abweichst
  - ADR-0005 Verteidigerwürfel automatisch (falls E-6 so entschieden)
- [ ] Kurzer Vergleich mit Alternativen (Auftrag §5). Abweichen nur bei nachgewiesenem Vorteil.

### Schritt 4: Anforderungen (`docs/requirements`)
- [ ] `FEATURES.md`: jedes L-xx aus `LEGACY_ANALYSIS.md` §3 als Feature mit Legacy-Status **und** neuem Status (Auftrag §7), dazu neue Features (KI, Online, Reconnect, Credits-Screen, Barrierefreiheit).
- [ ] `GAME_RULES.md`: auf Basis von §4 der Analyse. Jede Abweichung vom Legacy-Ist-Stand wird als eigene Zeile mit Begründung aufgeführt. **Bis E-1…E-7 entschieden sind, steht die Datei auf Status ENTWURF** (siehe §5).
- [ ] `MAP_DATA.md`, `GAME_MODES.md`, `MULTIPLAYER.md`, `AI.md`, `UI_DESIGN.md`, `NON_FUNCTIONAL.md`.
- [ ] `docs/implementation/ROADMAP.md`, `MIGRATION.md`, `TEST_STRATEGY.md`.

### Schritt 5: Lösungsgerüst und CI (`feat/solution-skeleton`)
- [ ] Backend: Solution mit `Conquer.Engine` (classlib), `Conquer.Application`, `Conquer.Server`, Testprojekten (xUnit). Architekturtest, der sicherstellt, dass `Engine` keine Referenzen auf ASP.NET, SignalR oder EF hat.
- [ ] Frontend: Angular-Workspace, `strict: true`, Standalone, ESLint, Prettier, Unit-Test-Runner.
- [ ] GitHub Actions: Backend-Build und -Tests, `dotnet format --verify-no-changes`, Frontend-Lint, -Test und -Build, `dotnet list package --vulnerable`, `npm audit --audit-level=high`, Secret-Scan (gitleaks). Pfadfilter pro Teilprojekt.
- [ ] Hinweis: CodeQL-Code-Scanning und Dependency-Review-Action setzen bei privaten Repos GitHub Advanced Security voraus (kostenpflichtig, Vermutung), also nicht einplanen. Vorher prüfen, nicht annehmen.
- **Ergebnis:** CI auf einem leeren Gerüst grün.

### Schritt 6: Kartendaten (`feat/map-data`)
- [ ] `data/maps/classic/map.json` aus `classic-map.legacy.json` per versioniertem Skript ableiten (keine Handkopie), Kanten symmetrisch.
- [ ] Engine-Tests: 42 Länder, 6 Kontinente mit 9/4/7/6/12/4 Ländern, Boni 5/2/5/3/7/2, Nachbarschaft symmetrisch und zusammenhängend, keine Selbstkanten, 14/14/14 Karten.
- [ ] `assets/legacy/` plus `MANIFEST.json` nach `ASSET_INVENTORY.md` §6. Dateien mit Status PRÜFEN **erst nach Freigabe** einchecken (§5).

### Schritt 7: Meilenstein M1, spielbare Hotseat-Partie (Feature-Branches)
Reihenfolge der Engine-Features, jeweils mit deterministischen Tests (fester Seed):
1. Spielaufbau: Spieler 2–6, Länderverteilung, Startkontingent 40/35/30/25/20
2. Setzphase und Verstärkung (Formel nach Entscheidung E-2)
3. Angriff: Würfel 3/2, Gleichstand für den Verteidiger, Eroberung mit Mindestnachrücken
4. Truppenbewegung (nach Entscheidung E-3)
5. Zugwechsel, Ausscheiden, Siegbedingung Weltherrschaft
6. Server-Endpunkt und SignalR-Hub für **eine** lokale Partie (gleicher Server-Core wie online)
7. Angular: Karte aus `map.json` rendern (SVG-Pfade und Transformation aus `legacyRenderTransform`), Klick-Interaktion, Phasen-Buttons, Kampf-Overlay mit Legacy-Grafiken

**M1 ist erreicht**, wenn eine 3-Spieler-Hotseat-Partie im Browser vom Aufbau bis zum Sieg durchspielbar ist und ein E2E-Test einen verkürzten Ablauf mit festem Seed abdeckt.

Danach folgen laut Roadmap: Karten, Missionen, einfache KI, Online-Lobby, Reconnect und Wiederaufnahme.

## 5. Offene Entscheidungen des Projektinhabers (nicht selbst treffen)

Details in `LEGACY_ANALYSIS.md` §12. Diese Punkte **blockieren Schritt 1–6 nicht**. Ab Schritt 7.2 brauchst du die Antworten. Frage sie gebündelt ab, sobald Schritt 4 als Entwurf steht.

| # | Frage | Empfehlung aus Phase 1 |
|---|---|---|
| E-1 | Was heißt „vorhandenes Regelwerk erhalten“? | Ist-Stand plus beabsichtigte Regeln aus den Daten, ergänzt um Risiko-Classic-Standards |
| E-2 | Verstärkung | max(3, Länder/3) + Kontinentboni |
| E-3 | Truppenbewegung | eine Bewegung pro Zug (Classic), als Option konfigurierbar |
| E-4 | Karten / Joker / Tauschwerte | ohne Joker (Daten), Tauschwerte nach Classic |
| E-5 | 2 Spieler | wie Legacy (40 Einheiten, ohne Neutrale) |
| E-6 | Verteidigerwürfel | automatisch maximal |
| E-7 | Einseitige Nachbarschaften | korrigieren |
| E-8 | Name und Branding / Veröffentlichung | Arbeitstitel „CONQUER“; „Risiko“ ist eine Hasbro-Marke |
| E-9 | Assets mit Status PRÜFEN ins private Repo übernehmen? | Ja für das private Repo, mit Herkunftsvermerk im Manifest; Klärung vor jeder Veröffentlichung |

## 6. Bekannte Einschränkungen dieser Übergabe

- Die Legacy-Anwendung wurde **nicht ausgeführt** (keine JavaFX-Runtime, Schul-DB nicht erreichbar). Laufzeitaussagen sind als „Abgeleitet“ markiert.
- Phase 1 lief in einer Cloud-Sitzung ohne Zugriff auf die lokalen Ordner `VPR` und `Risiko-Rework`. Der Legacy-Stand wurde direkt von GitHub geklont. Prüfe beim Start mit `git -C ../VPR rev-parse HEAD`, ob der lokale Ordner denselben Commit enthält. Weicht er ab, dokumentiere die Differenz, bevor du weiterarbeitest.
