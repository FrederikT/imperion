# CONQUER Rework (Arbeitstitel)

Neuentwicklung des Schulprojekts **VPR „CONQUER | All risk all fun“** als Browser-Strategiespiel
mit Angular (Frontend), ASP.NET Core + SignalR (Server) und einer eigenständigen .NET-Spiel-Engine.

> „CONQUER“ ist ein Arbeitstitel. Name und Branding sind offen (Entscheidung E-8).
> „Risiko“ ist eine Marke von Hasbro und wird nicht als Produktname verwendet.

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
