# ADR-0001: Server-autoritative Engine mit Aktions- und Ereignismodell, seedbarer Zufall

- Status: Angenommen
- Datum: 2026-11-13

## Kontext
Im Legacy-Spiel liegen die Regeln im UI-Code (A-1, A-2), nur der Host hat eine Engine (M-1), es gibt keine
Zugberechtigung (M-2), jeder Client hat vollen DB-Schreibzugriff (S-3) und der Zufall (`Math.random`) ist
nicht reproduzierbar (L-19). Regeln sind dadurch weder testbar noch fair.

## Entscheidung
- Alle Regeln liegen in `Conquer.Engine`, einer .NET-Klassenbibliothek **ohne** Framework-Abhängigkeiten.
- Die Engine ist eine reine Funktion: `Apply(MapDefinition, GameState, PlayerId, GameAction) → Result<(GameState, IReadOnlyList<GameEvent>)>`.
  Die Karte wird übergeben, weil der Zustand nur die `MapId` hält (Nachtrag 14.11.2026, umgesetzt in #12).
- `GameState` ist unveränderlich und enthält eine monoton steigende `Version`.
- Zufall nur über `IRandomSource`; die Standardimplementierung ist ein seedbarer PRNG (z. B. PCG32/xoshiro),
  dessen interner Zustand Teil von `GameState` ist. Kein `System.Random.Shared`, kein `Guid` als Zufall.
- Nur der Server führt die Engine aus. Clients senden Aktionen und erhalten Ereignisse und gefilterte Sichten.
- Der Zufallszustand und die Reihenfolge der Kartenstapel verlassen den Server nie. Clients erhalten eine eigene
  Sicht-Projektion (`PlayerView`, ARCHITECTURE §3), sonst wären Würfe und Kartenziehungen vorhersagbar.

## Konsequenzen
- Deterministische Unit-Tests mit festem Seed sind für jede Regel möglich (statt T-1, LEGACY_ANALYSIS §10.4).
- Wiederaufnahme und Replays: Startzustand + Aktionsliste reproduzieren die Partie exakt.
- Etwas mehr Aufwand für DTO-Mapping und Sichtfilter (verdeckte Karten/Missionen).
- Ein Architekturtest sichert die Abhängigkeitsfreiheit.

## Alternativen
- Regeln im Client (TypeScript): schneller sichtbar, aber manipulierbar und doppelt zu pflegen.
- Veränderlicher Zustand mit Domänenobjekten: weniger Allokationen, aber schwer testbar; Performance ist bei
  42 Ländern irrelevant.
