# KI-Spieler

> Kein Legacy-Vorbild. Ziel: ein spielbarer, nicht perfekter Gegner (M3).

## Grundsätze
- Die KI ist ein `IAiPlayer` in `Conquer.Application` (oder eigenem Projekt `Conquer.Ai`), der nur über die
  öffentliche Engine-Schnittstelle arbeitet: Sicht des eigenen Sitzes → nächste Aktion.
- Sie sieht nur, was ein menschlicher Spieler an diesem Sitz sieht (keine fremden Karten/Missionen).
- Deterministisch: eigene seedbare Zufallsquelle, getrennt vom Spielzufall.
- Zeitbudget je Entscheidung ≤ 50 ms auf dem Server; kleine künstliche Verzögerung nur im Frontend für Lesbarkeit.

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

## Tests
- KI spielt gegen KI 100 Partien mit festen Seeds ohne ungültige Aktion und ohne Endlosschleife (Zuglimit).
- Jede KI-Aktion wird von der Engine validiert; eine abgelehnte KI-Aktion ist ein Testfehler.
