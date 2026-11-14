# CONQUER Rework (Arbeitstitel)

Neuentwicklung des Schulprojekts **VPR „CONQUER | All risk all fun“** als Browser-Strategiespiel
mit Angular (Frontend), ASP.NET Core + SignalR (Server) und einer eigenständigen .NET-Spiel-Engine.

> „CONQUER“ ist der vorläufige Projektname; der endgültige Name folgt (Entscheidung E-8). Das Repository bleibt privat.
> „Risiko“ ist eine Marke von Hasbro und wird nicht als Produktname verwendet. Offizielle Risiko-Marken, Logos und
> geschütztes Branding werden nicht ungeprüft für eine Veröffentlichung verwendet (NF-16).

## Legacy-Referenz

| Merkmal | Wert |
|---|---|
| Repository | `pbDS2h17a/VPR` (nur lesen, wird nie verändert) |
| Branch | `development` |
| Referenz-Commit | `05d1969f6d7c87c249b1cac7330eb9b7453916c5` |

Es wird **kein Legacy-Code** übernommen. Fachliche Referenz sind
[`docs/analysis/LEGACY_ANALYSIS.md`](docs/analysis/LEGACY_ANALYSIS.md),
[`docs/analysis/ASSET_INVENTORY.md`](docs/analysis/ASSET_INVENTORY.md) und
`docs/analysis/data/classic-map.legacy.json`.

## Einstieg

- Übergabe nach Phase 1: [`HANDOFF.md`](HANDOFF.md)
- Arbeitsregeln für Menschen und Agents: `AGENTS.md` (ab Schritt 2)

Nach dem Klonen einmalig den lokalen Schutz für `main` aktivieren:

```bash
git config core.hooksPath .githooks
```

## Starten (lokale Partie)

Entwicklung mit zwei Prozessen (Angular-Dev-Server mit Proxy auf den Server, Port 4200):

```bash
dotnet run --project backend/src/Conquer.Server --launch-profile http
```

```bash
npm --prefix frontend start
```

Ein Prozess (NF-13): Frontend bauen, dann liefert der Server es selbst aus (`http://localhost:5021`).
`Conquer:WebRoot` ist absolut oder relativ zum Projektordner des Servers; per Umgebungsvariable `Conquer__WebRoot`.

```bash
npm --prefix frontend run build
```

```bash
dotnet run --project backend/src/Conquer.Server --launch-profile http --Conquer:WebRoot=../../../frontend/dist/frontend/browser
```

Ohne `Conquer:WebRoot` ist der Server reine API. Die SQLite-Datei steht unter `ConnectionStrings:Conquer`
(Standard `conquer.db` im Arbeitsverzeichnis).

## E2E-Test

Playwright startet den Server selbst (Port 5099, eigene SQLite-Datei, fester Seed erlaubt) und braucht das gebaute
Frontend:

```bash
npm --prefix frontend run build
```

```bash
npm --prefix e2e ci && npx --prefix e2e playwright install chromium
```

```bash
npm --prefix e2e test
```
