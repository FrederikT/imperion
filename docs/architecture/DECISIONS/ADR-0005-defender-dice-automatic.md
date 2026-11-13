# ADR-0005: Verteidigerwürfel automatisch maximal

- Status: Vorgeschlagen (wird mit Entscheidung E-6 angenommen)
- Datum: 2026-11-13

## Kontext
Legacy: Der Verteidiger wählt 1–2 Würfel, aber auf dem Bildschirm des Angreifers (M-3, L-20). Online würde eine
manuelle Wahl jeden Angriff auf eine Eingabe des Verteidigers warten lassen (Timeouts, Abwesenheit).

## Entscheidung
- Standard (`RuleSet.DefenderDice = AutomaticMax`): Der Verteidiger würfelt mit `min(2, Truppen im Land)`.
- Die Option `Manual` bleibt im Modell vorgesehen, wird aber erst nach M1 implementiert (mit Timeout → Maximum).

## Konsequenzen
- Ein Angriff ist eine einzige Aktion; keine Zwischenphase, die auf einen anderen Spieler wartet.
- „Maximal verteidigen“ ist fast immer optimal; der Verlust an Spieltiefe ist gering.
- Die Abweichung vom Legacy-Ist-Stand R-07 wird in `GAME_RULES.md` geführt.
