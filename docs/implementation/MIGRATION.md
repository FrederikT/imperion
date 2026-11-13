# Migration aus dem Legacy-Projekt

> Es wird **kein Code** migriert, nur Daten und Assets. Legacy-Repo und `../VPR` bleiben unverändert.

## 1. Was migriert wird

| Quelle (Legacy `05d1969f`) | Ziel | Verfahren |
|---|---|---|
| `stammdaten4.csv` + `MatchFX.java` (Koordinaten) | `docs/analysis/data/classic-map.legacy.json` | erledigt in Phase 1 (`tools/legacy-analysis/extract.py`) |
| `classic-map.legacy.json` | `data/maps/classic/map.json` | Skript `tools/map-data/` (Schritt 6), Kanten symmetrisiert |
| `src/resources/*` (Grafiken, Audio) | `assets/legacy/<kategorie>/` | Skript `tools/assets/import-legacy` liest per `git show`, prüft SHA-256 gegen `ASSET_INVENTORY.md`, schreibt `MANIFEST.json` |
| Historie-Dateien (`*.ai`, Hover-PNGs) | `assets/legacy/source/`, `assets/legacy/ui/` | wie oben, Commit laut ASSET_INVENTORY §4; `*.ai` > 5 MB nur nach Entscheidung über Git LFS |
| Musik (CC BY 4.0) | `assets/legacy/audio/` | wie oben, Credits-Eintrag Pflicht |

## 2. Was nicht migriert wird
Java-Quellen, `JDBC-8.0.13.jar`, `SqlHelper.java` (Zugangsdaten), Eclipse-Dateien, Javadoc, Prototypen,
Übungsdateien, `Roboto-Regular.ttf` (frisch aus offizieller Quelle), DB-Schema (ersetzt durch EF-Migrationen).

## 3. Regeln für das Import-Skript
- Lesen ausschließlich über `git -C ../VPR show <commit>:<pfad>` (binärtreu, unabhängig von `core.autocrlf`).
- Abbruch, wenn `../VPR` nicht den Referenz-Commit enthält oder ein Hash nicht zum Inventar passt.
- Dateinamen unverändert; konvertierte Web-Varianten entstehen in einem zweiten Skript aus `assets/legacy/`.
- `MANIFEST.json` (Schema 2) je Eintrag: `id` (A-xx aus dem Inventar, H-xx aus der Historie), `legacyPath`,
  `legacyCommit`, `purpose` (Verwendungszweck), `usedInLegacy`, `origin`, `licenseStatus`, `included`; bei
  übernommenen Dateien zusätzlich `path`, `sha256` (voll), `sha256Prefix` (Inventar), `conversion`, `publishable`
  und ggf. `attribution`; bei nicht übernommenen `reason`. `publishable = false` heißt: nicht ungeprüft veröffentlichen (E-9).

## 4. Legacy-Zustand prüfen

```bash
git -C ../VPR rev-parse HEAD   # erwartet 05d1969f6d7c87c249b1cac7330eb9b7453916c5
```
Ergebnis am 13.11.2026: identisch (siehe `docs/requirements/DECISIONS.md` X-3).
