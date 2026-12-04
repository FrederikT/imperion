# ADR-0009: Wählbare Karten je Partie

- Status: Vorgeschlagen (E-34; Branch `feat/own-map`, Merge erst nach Freigabe des Projektinhabers)
- Datum: 2026-12-04

## Kontext
Die Kartengeometrie wird eigen erzeugt (E-34). Neben der Standardkarte „Modern“ (ID `classic`, Logik wie das
Legacy-Projekt) soll es eine zweite Karte „Antike“ geben, die per Einstellung wählbar ist. Bisher kannte der Server
genau eine Karte (`MapDefinition` als Singleton, `/api/maps/classic`). `GameState.MapId` und die Prüfung
`action.mapMismatch` in der Engine gibt es schon (ADR-0003).

## Entscheidung
- **Feste Liste im Server:** `Program.cs` lädt `data/maps/{id}/map.json` für `["classic", "antike"]` beim Start und
  bricht ab, wenn eine Datei fehlt, ungültig ist oder eine andere ID trägt. Die erste Karte ist der Standard.
- **`GameService` kennt alle Karten:** `CreateGameAsync(..., mapId)` wählt die Karte; `null` heißt Standard, eine
  unbekannte ID liefert `game.unknownMap`. Beim Laden nach Neustart oder Verdrängung bestimmt `GameState.MapId`
  die Karte; fehlt sie im Server, wirft das Laden eine Ausnahme (die Partie ist nicht fortsetzbar).
- **Option statt Regel:** `GameOptionsDto.Map` (Hotseat) und `LobbyOptions.Map` (online), Standard `classic`. Die
  Lobby lehnt unbekannte IDs mit `lobby.invalidOptions` ab. `RuleSet` und Engine bleiben unverändert.
- **Auslieferung:** `/api/maps/{id}` liefert nur IDs der Liste (Pfad nie aus der Anfrage). Das Frontend lädt die Karte
  der Partie über `view.mapId` und hält je ID einen Cache.
- **Anzeige-Namen** im Frontend: `classic` = „Modern“, `antike` = „Antike“. Die ID `classic` bleibt, damit
  gespeicherte Partien und Tests gültig bleiben.

## Folgen
- Gespeicherte Partien behalten ihre Karte; das Format des Zustands ändert sich nicht.
- Eine neue Karte braucht nur Daten unter `data/maps/<id>/` und einen Eintrag in der Liste.
- Das Farbtheme bleibt gemeinsam (`themes/classic`); ein eigener Stil für „Antike“ ist ein späterer Schritt.
