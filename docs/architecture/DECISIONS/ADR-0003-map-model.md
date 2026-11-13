# ADR-0003: Kartenmodell – Logik getrennt von Geometrie und Theme; Korrektur einseitiger Kanten

- Status: Angenommen (Korrektur entspricht der Standardentscheidung zu E-7)
- Datum: 2026-11-13

## Kontext
Legacy speichert Karte und Laufzeitzustand gemeinsam in der DB (D-5); `Country` ist ein SVG-Knoten (A-2).
Die Nachbarschaft ist gerichtet und enthält zwei einseitige Kanten (3→13 Mittelamerika→Venezuela,
19→17 Ukraine→Skandinavien), die in der Standardkarte beidseitig sind (LEGACY_ANALYSIS §5.2).

## Entscheidung
- `data/maps/<id>/map.json` enthält zwei getrennte Teile:
  - `logic`: Länder (stabile String-ID + numerische Legacy-ID), Kontinente mit Bonus, **ungerichtete Kanten**
    als Paarliste, Kartentyp je Land, Missionen.
  - `geometry`: SVG-Pfade, Label-Positionen, Seeweg-Linien, `legacyRenderTransform`.
- Anzeigenamen und Farben gehören zu Themes/Lokalisierung, nicht zur Logik.
- Die Datei wird **per versioniertem Skript** aus `docs/analysis/data/classic-map.legacy.json` erzeugt.
  Das Skript symmetrisiert die Kanten und protokolliert die Korrekturen (Feld `corrections`).
- Die Engine validiert beim Laden: Symmetrie, keine Selbstkanten, Zusammenhang, gültige Kontinent-Zuordnung,
  14/14/14 Karten, Bonuswerte.

## Konsequenzen
- Weitere Karten/Themes ohne Engine-Änderung möglich.
- Die Engine lädt nur `logic`; das Frontend nutzt beide Teile.
- Die Abweichung vom Legacy-Ist-Stand (R-11) ist in `GAME_RULES.md` dokumentiert.
