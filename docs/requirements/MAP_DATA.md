# Kartendaten

## 1. Quelle und Ableitung

- Quelle: `docs/analysis/data/classic-map.legacy.json` (extrahiert aus `stammdaten4.csv` und `MatchFX.java`,
  Legacy-Commit `05d1969f`, CSV-SHA-256 `a925c8c0…`).
- Ziel: `data/maps/classic/map.json`, erzeugt durch `tools/map-data/build-map.(py|mjs)`. **Nie per Hand ändern.**
- Das Skript ist idempotent; die CI prüft, dass ein erneuter Lauf keine Änderung erzeugt.

## 2. Format `map.json` (Version 1)

```jsonc
{
  "schemaVersion": 1,
  "id": "classic",
  "source": { "legacyCommit": "05d1969f…", "legacyCsvSha256": "a925c8c0…" },
  "corrections": [ { "type": "symmetrizeEdge", "from": 3, "to": 13 }, { "type": "symmetrizeEdge", "from": 19, "to": 17 } ],
  "logic": {
    "continents": [ { "id": "north-america", "legacyId": 1, "bonus": 5 } ],
    "territories": [ { "id": "alaska", "legacyId": 1, "continent": "north-america", "card": "infantry" } ],
    "edges": [ ["alaska", "northwest-territory"] ],          // ungerichtet, sortiert, eindeutig
    "missions": [ { "id": 1, "type": "continents", "continents": ["europe", "australia"], "plusAnyContinent": true } ]
  },
  "geometry": {
    // 1:1 aus der Quelle: Ländergruppe wird um ihren Mittelpunkt skaliert und verschoben;
    // Label-Positionen und Seewege sind absolute Canvas-Koordinaten und werden NICHT skaliert.
    "legacyRenderTransform": { "canvas": [1920, 1080], "mapGroupScale": 0.9, "mapGroupRelocate": [304, 108],
                               "unitLabelSize": [40, 40], "seaRouteOffset": 20 },
    "territories": { "alaska": { "svgPath": "M…", "labelPosition": [x, y] } },
    // from/to leitet das Skript über die nächstgelegenen Länder je Linienende ab und prüft sie gegen die
    // Kantenliste (jede Route muss eine Kante sein). Alaska–Kamtschatka hat keine Linie (Kartenrand).
    "seaRoutes": [ { "from": "brazil", "to": "north-africa", "points": [[x1, y1], [x2, y2]] } ]
  },
  "i18n": { "de": { "alaska": "Alaska", "north-america": "Nordamerika" } }
}
```

Missionen werden **strukturiert** abgelegt (Typ + Parameter), der Legacy-Text bleibt im `i18n`-Teil.

## 3. Invarianten (Engine-Tests)

| # | Invariante |
|---|---|
| MD-1 | 42 Länder, 6 Kontinente mit 9/4/7/6/12/4 Ländern |
| MD-2 | Boni 5/2/5/3/7/2 |
| MD-3 | Kanten symmetrisch, keine Selbstkanten, keine Duplikate |
| MD-4 | Graph zusammenhängend |
| MD-5 | Karten 14/14/14, eine je Land |
| MD-6 | 15 Missionen, jede referenziert existierende Kontinente bzw. Farb-IDs 1–6 aus `data/themes/classic/colors.json` (Farben sind Theme, nicht Logik) |
| MD-7 | Kanten 3↔13 und 19↔17 vorhanden (Regressionstest für die Korrektur) |
| MD-8 | Jede Länder-ID hat Geometrie und Label-Position |
| MD-9 | 17 Seewege, jeder entspricht einer Kante |

## 4. Stabile IDs

Lesbare englische Slugs (`alaska`, `north-africa`, …) als Schlüssel. Die numerische Legacy-ID bleibt als
`legacyId` erhalten, damit Bezüge zur Analyse nachvollziehbar sind. Die Index-Kopplung „ID − 1 = Array-Index“
(T-6) entfällt.
