# KI-Spieler

> Kein Legacy-Vorbild. Ziel: ein spielbarer, nicht perfekter Gegner (M3).

## Grundsätze
- Die KI ist ein `IAiPlayer` in `Conquer.Application` (oder eigenem Projekt `Conquer.Ai`), der nur über die
  öffentliche Engine-Schnittstelle arbeitet: Sicht des eigenen Sitzes → nächste Aktion.
- Sie sieht nur, was ein menschlicher Spieler an diesem Sitz sieht (keine fremden Karten/Missionen).
- Deterministisch: eigene seedbare Zufallsquelle, getrennt vom Spielzufall.
- Zeitbudget je Entscheidung ≤ 50 ms auf dem Server. Für die Lesbarkeit pausiert der Server vor jeder KI-Aktion kurz
  (E-18, `Conquer:AiActionDelayMs`, Standard 400 ms; im Angriff und beim Nachrücken zusätzlich `Conquer:AiBattleDelayMs`, Standard 2600 ms, E-53; vor Setzaktionen zusätzlich `Conquer:AiPlaceDelayMs`, Standard 600 ms, E-54); so sehen alle Bildschirme dasselbe Tempo.

## Stufe „Einfach“ (M3)
1. **Verstärken:** Länder mit fremden Nachbarn priorisieren, besonders in Kontinenten, die zu ≥ 50 % besessen sind.
2. **Angreifen:** Angriff, wenn eigene Einheiten ≥ Ziel + 2; bevorzugt Ziele, die einen Kontinent vervollständigen
   oder einen fremden Kontinentbonus brechen. Abbruch, wenn die Quote ungünstig wird.
3. **Nachrücken:** alles bis auf 1, wenn das Quellland danach keine fremden Nachbarn hat, sonst
   `max(Würfelzahl der letzten Runde, Hälfte)` (Minimum nach GR-A-06).
4. **Bewegen:** Einheiten aus Binnenländern an die Front.
5. **Karten:** tauschen, sobald möglich.
6. **Verteidigen:** Standard `AutomaticMax` der Engine (ADR-0005). Eigene KI-Verteidigungsstrategien sind als
   `IDefenderDiceStrategy` möglich, aber für „Einfach“ nicht vorgesehen.

## Umsetzung (Schritt 9.1)
- `Conquer.Application.Ai.SimpleAi` (`IAiPlayer.NextAction(MapDefinition, PlayerView)`): bekommt nur die Sicht des
  eigenen Sitzes. Gleichstände entscheidet eine eigene `SeededRandomSource` je KI-Sitz.
- Verstärken: Frontland mit höchster Bedrohung, Vorrang für Kontinente mit ≥ 50 % eigenem Besitz; alles auf ein Land.
- Angreifen: nur mit eigenen Einheiten ≥ Ziel + 2, maximale Würfel; Vorrang für Ziele, die einen Kontinent vervollständigen
  (+50) oder einen fremden Kontinentbonus brechen (+25). Die Bedingung wird vor jeder Kampfrunde neu geprüft (Abbruch).
- Nachrücken: alles, wenn das Quellland danach keine fremden Nachbarn hat, sonst `max(Würfelzahl, ⌈Hälfte⌉)` der
  verfügbaren Einheiten (wie oben unter 3).
- Die KI arbeitet nur mit der Sicht ihres eigenen Sitzes, wenn dieser am Zug ist; sonst löst sie eine Ausnahme aus.
- Bewegen: stärkstes Binnenland an das verbundene Frontland mit dem größten Rückstand zur Bedrohung. Bei den Nachbar-Regeln (`AdjacentOnce`, `Unlimited`, 14.1) nur Binnenländer, die an ein Frontland grenzen, und nur in dieses; bei `Unlimited` wiederholt, bis kein solches Binnenland mit mehr als 1 Einheit bleibt (Frontländer sind nie Quelle, daher endlich).
- Karten: erster gültiger Satz sofort (auch mit Joker).
- Missionen (E-19): Länder in Kontinenten der eigenen Mission +60 beim Verstärken, Ziele dort +40 beim Angriff;
  bei „Farbe vernichten“ (ohne Ersatzauftrag) Frontländer an der Zielfarbe +40 und deren Länder als Ziel +40.

## Ausführung (Schritt 9.2, E-17)
- `AiDriver` im Server: Ist nach `CreateGame`, `Attach` oder einer angenommenen Aktion ein KI-Sitz am Zug, spielt der
  Server dessen Aktionen nacheinander, bis wieder ein Mensch am Zug ist oder die Partie endet. Je Partie läuft
  höchstens ein Durchlauf; Schutzgrenze `Conquer:AiMaxActionsPerRun`. Verteilt wird wie bei Client-Aktionen.
- Der KI-Zufall entsteht je Entscheidung aus Partie, Sitz und Version (zustandslos, nach einem Neustart gleich).
- Clients dürfen für KI-Sitze nicht handeln: KI-Sitze bekommen kein Token (niemand erhält ihre Sicht mit Hand und
  Mission), zusätzlich lehnt der Server Aktionen für sie ab (`session.aiSeat`). Eine Partie braucht mindestens einen
  Menschen (`game.noHuman`, E-20).
- Lehnt die Engine eine KI-Aktion ab, setzt der Server einmal eine sichere Ersatzaktion der Phase (Phase beenden,
  Minimum nachrücken, bei Tauschpflicht den ersten gültigen Satz tauschen, sonst Kontingent auf das erste eigene Land).
  Scheitert auch die oder wirft die KI eine Ausnahme, endet der Durchlauf ohne automatischen Neustart (keine
  Endlosschleife); die Partie steht dann, bis ein Attach oder eine Aktion erneut anstößt, und das Server-Log nennt den
  Grund. Gleiches gilt nach der Schutzgrenze `Conquer:AiMaxActionsPerRun`. Steht danach noch die KI am Zug, sendet
  der Server `AiStalled(gameId, version, seat, reason)` an alle Verbindungen der Partie (`ai.rejected`, `ai.limit`,
  `ai.failed`); die Oberfläche zeigt einen Hinweis, bis eine neuere Version eintrifft (Issue #34). Ob ein hängender
  KI-Sitz aufgibt oder automatisch den Zug beendet, ist nicht entschieden.

## Tests
- KI spielt gegen KI 100 Partien mit festen Seeds ohne ungültige Aktion und ohne Endlosschleife (Zuglimit).
- Jede KI-Aktion wird von der Engine validiert; eine abgelehnte KI-Aktion ist ein Testfehler.
