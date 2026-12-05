# Kartendaten

## 1. Quelle und Ableitung

- Quelle: `docs/analysis/data/classic-map.legacy.json` (extrahiert aus `stammdaten4.csv` und `MatchFX.java`,
  Legacy-Commit `05d1969f`, CSV-SHA-256 `a925c8c0…`). Enthält nur noch Logik, Namen und Farben; Umrisse,
  Label-Koordinaten, Seewege und Missionstexte sind entfernt (E-39). Die Missionen stehen strukturiert in
  `build-map.py` (`MISSIONS`).
- Ziel: `data/maps/classic/map.json` und `data/themes/classic/colors.json`, erzeugt durch
  `python -I tools/map-data/build-map.py` (nur Standardbibliothek). **Nie per Hand ändern.**
- Das Skript ist idempotent; der Workflow `data` prüft mit `--check`, dass ein erneuter Lauf keine Änderung erzeugt.
- Die Geometrie (Umrisse, Marken, Seewege) ist eigen erzeugt. `tools/map-data/generate-geometry.py` setzt jedes
  Gebiet aus echten Staaten und Provinzen von Natural Earth zusammen (`ne_10m_admin_1_states_provinces`, gemeinfrei).
  Die Zuordnung steht im Skript (`REGIONS`, ISO-3166-2- oder ISO-Alpha-3-Codes). Grenzen folgen damit realen Landes-
  und Provinzgrenzen. Gezeichnete Seewege: alle 17 der Legacy-Karte plus jede Kante ohne Landgrenze (außer
  Alaska – Kamtschatka über den Kartenrand). Das Ergebnis liegt in `tools/map-data/geometry/classic.json`;
  `build-map.py` übernimmt es. `map.json` nennt Quelle und SHA-256 der Natural-Earth-Datei in `source.geometrySource`.
- Neu erzeugen (Natural-Earth-Datei vorher herunterladen, nicht im Repo; braucht `numpy`):
  `python -I tools/map-data/generate-geometry.py <ne_10m_admin_1_states_provinces.geojson> classic [--png vorschau.ppm]`,
  danach `python -I tools/map-data/build-map.py`. Das Skript meldet Landgrenzen, die nicht in der Logik stehen; dann
  die Zuordnung anpassen.
- Die antike Karte (`data/maps/antike/map.json`) entsteht aus denselben Skripten, siehe §5.
- Die Legacy-Umrisse sind entfernt (E-39). Die Transformation `derivedMapGroupTransform` wurde einmal aus ihnen
  abgeleitet und steht eingefroren in `build-map.py` (`PATH_BOUNDS`, `MAP_TRANSLATE`).

## 2. Format `map.json` (Version 1)

```jsonc
{
  "schemaVersion": 1,
  "id": "classic",
  "source": { "legacyCommit": "05d1969f…", "legacyCsvSha256": "a925c8c0…" },
  "corrections": [ { "type": "symmetrizeEdge", "from": "central-america", "to": "venezuela", "legacyFrom": 3, "legacyTo": 13, "decision": "E-7" }, … ],
  "logic": {
    "continents": [ { "id": "north-america", "legacyId": 1, "bonus": 5 } ],
    "territories": [ { "id": "alaska", "legacyId": 1, "continent": "north-america", "card": "infantry" } ],
    "edges": [ ["alaska", "northwest-territory"] ],          // ungerichtet, sortiert, eindeutig
    "missions": [
      { "id": 1, "type": "continents", "continents": ["europe", "australia"], "plusAnyContinent": true },
      { "id": 9, "type": "territories", "count": 18, "minArmiesEach": 2 },
      { "id": 10, "type": "eliminateColor", "colorId": 2,
        "fallback": { "type": "territories", "count": 24, "minArmiesEach": 1 } }
    ]
  },
  "geometry": {
    // 1:1 aus der Quelle: Ländergruppe wird um ihren Mittelpunkt skaliert und verschoben;
    // Label-Positionen und Seewege sind absolute Canvas-Koordinaten und werden NICHT skaliert.
    "legacyRenderTransform": { "canvas": [1920, 1080], "mapGroupScale": 0.9, "mapGroupRelocate": [304, 108],
                               "unitLabelSize": [40, 40], "seaRouteOffset": 20 },
    // abgeleitet: Bounding Box der Pfade und resultierende Transformation (Canvas = translate + scale * Pfad)
    "derivedMapGroupTransform": { "pathBounds": [x0, y0, x1, y1], "translate": [tx, ty], "scale": 0.9 },
    // Prüfwert: Labels, deren Mittelpunkt nicht im eigenen Land liegt (erwartet: peru, great-britain,
    // western-europe, indonesia; Küstenlinie, vgl. tools/legacy-analysis/README.md)
    "labelsOutsideTerritory": ["peru", …],
    "territories": { "alaska": { "svgPath": "M…", "labelPosition": [x, y], "labelAnchor": [x, y] } },
    // labelAnchor (optional, E-52): Landmitte, wenn die Marke verschoben wurde; dorthin zeigt eine Hinweislinie.
    // build-map.py --check bricht ab, wenn zwei Marken näher als 50 beieinander liegen.
    // from/to leitet das Skript über die nächstgelegenen Länder je Linienende ab und prüft sie gegen die
    // Kantenliste (jede Route muss eine Kante sein). Alaska–Kamtschatka hat keine Linie (Kartenrand).
    "seaRoutes": [ { "from": "brazil", "to": "north-africa", "points": [[x1, y1], [x2, y2]] } ]
  },
  "i18n": { "de": { "continents": { "north-america": "Nordamerika" }, "territories": { "alaska": "Alaska" } } }
}
```

`data/themes/classic/colors.json`: `{ "colors": [ { "id": 1, "key": "yellow", "hex": "#FFD800" }, … ], "i18n": { "de": { "yellow": "gelb" } } }`.
Die Farb-IDs 1–6 entsprechen den Legacy-IDs; Missionen 10–15 verweisen darauf.

Die Engine liest nur `logic` (`Conquer.Engine.Maps.MapLoader.Parse`) und validiert kartenunabhängig (ADR-0003).
Seeweg-Punkte sind Canvas-Koordinaten ohne `seaRouteOffset`; `from`/`to` sind ordinal sortiert.

Missionen werden **strukturiert** abgelegt (Typ + Parameter). Die Texte erzeugt das Frontend (`frontend/src/app/game/missions.ts`); Legacy-Texte sind entfernt (E-39).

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
| MD-9 | 24 Seewege (die 17 der Legacy-Karte und 7 neue), jeder entspricht einer Kante |

Die Invarianten MD-1 … MD-9 gelten für `classic` („Modern“). Für `antike` siehe §5.

## 4. Stabile IDs

Lesbare englische Slugs (`alaska`, `north-africa`, …) als Schlüssel. Die numerische Legacy-ID bleibt als
`legacyId` erhalten, damit Bezüge zur Analyse nachvollziehbar sind. Die Index-Kopplung „ID − 1 = Array-Index“
(T-6) entfällt.

## 5. Antike Karte (`antike`, E-34)

- Große Reiche verschiedener Epochen, kein einzelner Zeitpunkt. Aufteilung und Namen bestätigt (E-34); die Zuordnung einzelner Staaten und Provinzen ist `VORSCHLAG`.
- Gebiete: `REGIONS["antike"]` in `generate-geometry.py`, Namen, Kontinente und Boni in `build-map.py`
  (`ANTIKE_TERRITORIES`, `ANTIKE_BONUS`). Kontinent-IDs wie `classic`, daher gelten dieselben 15 Missionen.
- Kanten = Landgrenzen aus der Geometrie plus die Seewege in `ANTIKE_SEA_ROUTES`; der Generator schreibt sie nach
  `tools/map-data/geometry/antike.json` (`edges`). Beringia – Hyperborea (über den Kartenrand) ist Kante ohne Linie.
- Neu erzeugen: `python -I tools/map-data/generate-geometry.py <geojson> antike`, danach `build-map.py`.

| # | Invariante (`antike`) |
|---|---|
| MA-1 | 42 Gebiete, 6 Kontinente mit 8/5/8/6/11/4 Gebieten |
| MA-2 | Boni 5/3/5/3/7/2 |
| MA-3 | Karten 14/14/14, eine je Gebiet (reihum in `legacyId`-Reihenfolge) |
| MA-4 | Graph zusammenhängend, jeder gezeichnete Seeweg ist eine Kante |
| MA-5 | Missionen identisch mit `classic` |
