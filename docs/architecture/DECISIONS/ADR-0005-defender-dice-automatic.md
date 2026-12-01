# ADR-0005: Verteidigerwürfel automatisch maximal, über eine Verteidigungsstrategie der Engine

- Status: Angenommen (E-6 entschieden am 14.11.2026)
- Datum: 2026-11-13, aktualisiert 2026-11-14

## Kontext
Legacy: Der Verteidiger wählt 1–2 Würfel, aber auf dem Bildschirm des Angreifers (M-3, L-20). Online würde eine
manuelle Wahl jeden Angriff auf eine Eingabe des Verteidigers warten lassen (Timeouts, Abwesenheit).
Der Projektinhaber verlangt zusätzlich, dass später manuelle Wahl und unterschiedliche KI-Strategien möglich sind.

## Entscheidung
- Die Würfelzahl des Verteidigers bestimmt die Engine über eine **Verteidigungsstrategie** je Sitz
  (`IDefenderDiceStrategy`: Zustand + angegriffenes Land + Angreiferwürfel → Würfelzahl im erlaubten Bereich).
  Der Rückgabewert wird von der Engine gegen `1 … min(2, Einheiten)` validiert.
- Standard (`RuleSet.DefenderDice = AutomaticMax`): `min(2, Einheiten im Land)`.
- Der **angreifende Client** übermittelt nie eine Verteidigerwahl; ein entsprechendes Feld in einer Aktion
  wird abgelehnt.
- Vorgesehen, nicht in M1: `Manual` (eigene Zwischenphase `AwaitDefenderDice` mit Timeout → Maximum) und
  KI-Strategien (`AI.md`).

## Konsequenzen
- Ein Angriff ist in M1 eine einzige Aktion; keine Zwischenphase, die auf einen anderen Spieler wartet.
- „Maximal verteidigen“ ist fast immer optimal; der Verlust an Spieltiefe ist gering.
- Neue Strategien sind zusätzliche Implementierungen ohne Änderung des Kampfablaufs.
- Die Abweichungen von Legacy (R-07) und Classic stehen in `GAME_RULES.md` (AB-08, KL-02).

## Nachtrag (30.11.2026, E-28)
Der Projektinhaber hat die manuelle Verteidigerwahl für Online-Partien beschlossen: 30 s Zeitlimit, danach automatisch
das Maximum; im Hotseat bleibt es automatisch (GR-A-08). Damit gilt die Konsequenz „ein Angriff ist eine einzige
Aktion“ online nicht mehr: Der Angriff eines Menschen auf einen Menschen öffnet eine Zwischenphase, in der nur der
Verteidiger seine Würfelzahl wählt; erst danach wird gewürfelt. Das Zeitlimit löst der Server mit einer Systemaktion aus
(ADR-0007), die Uhr kennt die Engine nicht. Umsetzung: Schritt 14.4.
