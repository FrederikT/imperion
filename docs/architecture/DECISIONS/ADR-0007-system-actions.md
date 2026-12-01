# ADR-0007: Systemaktionen des Servers

- Status: Angenommen (Umsetzung der Entscheidungen E-25, E-28, E-30, E-31 vom 30.11./01.12.2026)
- Datum: 2026-12-01

## Kontext
Zwei Abläufe brauchen Zustandsübergänge, die kein Spieler auslöst:
- Ein hängender KI-Sitz soll seinen Zug zwangsweise beenden und nach dem 4. Mal in Folge aufgeben (GR-S-11 … GR-S-13).
  Heute versucht `AiDriver` nach einer abgelehnten KI-Aktion eine einzelne Ersatzaktion (`FallbackAction`, Review #33);
  scheitert auch sie, bleibt die Partie stehen (Issue #34).
- Eine offene manuelle Verteidigung soll nach 30 s automatisch entschieden werden (GR-A-08).

Diese Regeln gehören in die Engine (AGENTS §1.6). Sie dürfen aber **nie** von einem Client ausgelöst werden: Das
Protokoll (`GameJson.Polymorphism`) registriert jeden öffentlichen Untertyp von `GameAction` automatisch als Aktion,
die ein Client senden darf. Ein Mensch könnte sonst seinen eigenen Zug zwangsweise beenden oder aufgeben.

## Entscheidung
- Eigene Typfamilie `SystemAction` in `Conquer.Engine.Actions`, **ohne** Ableitung von `GameAction`. Der Parser kennt
  sie nicht; ein Test prüft, dass ihre Typnamen als Client-Aktion abgelehnt werden.
- Eigener Einstieg `GameRules.ApplySystem(map, state, action)`: prüft wie `GameRules.Apply` Karte und Spielende und
  führt Missionsprüfung und Version gleich; einen Spieler nimmt sie nicht entgegen, betroffen ist immer der aktive Sitz
  bzw. der offene Vorgang.
- `GameSession.SubmitSystemAsync(expectedVersion, action, …)`: unter der Sitzungssperre, mit `expectedVersion` gegen
  Wettläufe (eine inzwischen geänderte Partie lehnt mit `session.staleVersion` ab, die Systemaktion entfällt). Der
  Eintrag im Ereignisprotokoll erhält eine aus Partie, Version und Art abgeleitete Aktions-ID.
- Zustand für die Regeln steht in der Engine (neu mit Schritt 14.2: `PlayerState.StalledTurns`,
  `PlayerState.Resigned`), nicht im Serverspeicher: Er überlebt Neustarts im Snapshot. Neue Felder haben Standardwerte;
  die kanonische Zeichenkette (`GameStateCanonical`) nimmt sie nur auf, wenn sie gesetzt sind, damit bestehende
  Golden-Werte gleich bleiben.
- Auslöser liegen im Server: `AiDriver` (Zwangszugende), ein Zeitgeber (Verteidigung). Uhr und Zeitlimit kennt die
  Engine nicht.

## Konsequenzen
- Clients können Systemaktionen weder senden noch vortäuschen.
- Jede Systemaktion ist ein normaler, versionierter Übergang mit Ereignissen; Clients sehen sie wie andere Aktionen.
- Die Engine bleibt deterministisch und ohne Zeitbezug testbar.

## Alternativen
- **Server setzt legale Aktionen zusammen** (setzen, Angriff beenden, Zug beenden), als Ausbau der heutigen
  Einzel-Ersatzaktion `FallbackAction`: scheitert genau dann, wenn die KI hängt; viele Versionen; Zähler und Aufgabe
  wären Regeln im Server. Verworfen; `FallbackAction` bleibt als erste Stufe.
- **Systemaktion als `GameAction` mit Sitzprüfung im Hub:** ein vergessener Filter öffnet die Aktion für Clients.
  Verworfen.

## Nachtrag (01.12.2026, F-60, E-33)
Dritte Systemaktion `TurnTimeout`: Der Server-Zeitgeber reicht sie ein, wenn die Zeit eines Menschen abgelaufen ist. Sie
teilt mit `ForceEndTurn` das Erledigen offener Schritte und den Zugwechsel, zählt aber nichts und führt nie zur Aufgabe.
Das Zeitlimit steht im `RuleSet` (`TurnTimeLimitMinutes`), die Uhr nur im Server.

