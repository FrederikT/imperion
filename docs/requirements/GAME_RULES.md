# Spielregeln

> **Status: ENTWURF.** E-1 ist entschieden; E-2 … E-7 gelten als Standardentscheidungen (siehe
> `DECISIONS.md`). Die Datei wird auf `FREIGEGEBEN` gesetzt, sobald der Projektinhaber die Standards
> bestätigt oder ändert. Regelwerte in eckigen Klammern sind `RuleSet`-Optionen, der Standard ist **fett**.
>
> Grundlage: `LEGACY_ANALYSIS.md` §4 (R-01 … R-24), ergänzt um klassische Regeln (E-1).
> Jede Abweichung vom Legacy-Ist-Stand steht in §9.

## 1. Material

- Karte `classic`: 42 Länder, 6 Kontinente mit Bonus Nordamerika 5, Südamerika 2, Europa 5, Afrika 3, Asien 7, Australien 2.
  Nachbarschaft ungerichtet (`MAP_DATA.md`).
- 42 Länderkarten, je Land eine, Symbol Infanterie/Kavallerie/Artillerie (14/14/14), **keine Joker**.
- 15 Missionen (Missionsmodus, §8).
- 6 Spielerfarben: gelb, rot, grün, blau, schwarz, rosa. Jede Farbe höchstens einmal je Partie.

## 2. Spieler und Aufbau

| Regel | Inhalt |
|---|---|
| G-01 | 2 bis 6 Spieler (Mensch oder KI). Der Start ist erst ab 2 Sitzen möglich |
| G-02 | Die Reihenfolge der Spieler wird zufällig (seedbar) bestimmt; der erste Spieler der Reihenfolge beginnt |
| G-03 | Die 42 Länder werden zufällig und gleichmäßig reihum verteilt (Abweichung höchstens 1). Jedes Land erhält 1 Einheit |
| G-04 | Startkontingent je Spieler inklusive der bereits verteilten Einheiten: 2→40, 3→35, 4→30, 5→25, 6→20 |
| G-05 | Initiale Setzrunde: reihum setzt jeder Spieler [**1**] Einheit auf ein eigenes Land, bis alle Kontingente verbraucht sind. Spieler ohne Restkontingent werden übersprungen |
| G-06 | 2 Spieler: keine neutrale Armee (E-5) |

## 3. Zugablauf

Ein Zug besteht aus den Phasen **Verstärken → Angreifen → Bewegen**. Phasen werden in dieser Reihenfolge
durchlaufen; Angreifen und Bewegen dürfen übersprungen werden.

## 4. Verstärken

| Regel | Inhalt |
|---|---|
| V-01 | Grundverstärkung `max(3, ⌊eigene Länder / 3⌋)` (E-2) |
| V-02 | Für jeden vollständig besessenen Kontinent dessen Bonus |
| V-03 | Kartentausch (§6) zu Beginn der Phase; bei 5 oder mehr Handkarten ist ein Tausch Pflicht |
| V-04 | Alle Verstärkungen müssen auf eigene Länder gesetzt werden, bevor die Angriffsphase beginnt |

## 5. Angreifen

| Regel | Inhalt |
|---|---|
| A-01 | Angriff von einem eigenen Land mit mindestens 2 Einheiten auf ein benachbartes fremdes Land |
| A-02 | Der Angreifer wählt je Kampfrunde 1 bis `min(3, Einheiten − 1)` Würfel |
| A-03 | Der Verteidiger würfelt [**automatisch `min(2, Einheiten)`** / manuell] (E-6) |
| A-04 | Würfel werden absteigend sortiert und paarweise verglichen; höhere Zahl gewinnt, **Gleichstand gewinnt der Verteidiger**. Je verlorenem Vergleich verliert die Seite 1 Einheit |
| A-05 | Angriffe dürfen beliebig oft wiederholt werden, auch auf verschiedene Ziele |
| A-06 | Fällt das Ziel auf 0 Einheiten, ist es erobert. Der Angreifer muss mindestens so viele Einheiten nachziehen, wie er in der letzten Kampfrunde Würfel geworfen hat, und darf bis zu `Einheiten im Quellland − 1` nachziehen (freie Wahl). Bis das Nachziehen abgeschlossen ist, ist keine andere Aktion möglich |
| A-07 | Wer in seinem Zug mindestens ein Land erobert hat, zieht am Zugende **eine** Karte (sofern der Stapel nicht leer ist; abgelegte Karten werden gemischt und bilden einen neuen Stapel) |

## 6. Karten

| Regel | Inhalt |
|---|---|
| K-01 | Tauschbar sind 3 Karten mit gleichem Symbol oder 3 Karten mit drei verschiedenen Symbolen |
| K-02 | Tauschwerte [**fest** / eskalierend] (E-4): 3× Infanterie = 4, 3× Kavallerie = 6, 3× Artillerie = 8, je eine = 10 |
| K-03 | Eskalierend (Option): 4, 6, 8, 10, 12, 15, danach jeweils +5, partieweit gezählt |
| K-04 | Gehört dem Spieler ein Land einer getauschten Karte, erhält er auf genau eines dieser Länder 2 zusätzliche Einheiten (höchstens einmal je Tausch) |
| K-05 | Ein Spieler, der einen anderen eliminiert, erhält dessen Handkarten. Hat er danach 6 oder mehr Karten, muss er sofort tauschen, bis er weniger als 5 hat, und setzt die Einheiten sofort |

## 7. Bewegen

| Regel | Inhalt |
|---|---|
| B-01 | [**eine Bewegung über verbundene eigene Länder** / eine Bewegung in ein Nachbarland / beliebig viele Einzelschritte (Legacy)] (E-3) |
| B-02 | Im Quellland bleibt mindestens 1 Einheit |
| B-03 | Mit der Bewegung (oder dem Verzicht) endet der Zug |

## 8. Spielende

| Regel | Inhalt |
|---|---|
| S-01 | Ein Spieler ohne Länder scheidet aus und wird aus der Zugreihenfolge entfernt |
| S-02 | **Modus Weltherrschaft** (Standard bis Missionen implementiert sind): Sieger ist, wer alle 42 Länder besitzt |
| S-03 | **Modus Missionen**: Jeder Spieler erhält verdeckt eine Mission. Sieger ist, wer seine Mission erfüllt; geprüft wird nach jeder Aktion des aktiven Spielers |
| S-04 | Missionen 1–3: Der „Kontinent nach Wahl“ ist erfüllt, sobald irgendein dritter Kontinent vollständig besessen wird |
| S-05 | Missionen 10–15 („Farbe X vernichten“): Ist die Farbe nicht im Spiel, ist es die eigene Farbe oder wird sie von einem anderen Spieler eliminiert, gilt der Ersatzauftrag „24 Länder“ |
| S-06 | Mission 9: mindestens 18 Länder mit jeweils mindestens 2 Einheiten |
| S-07 | Ein Mensch, der die Partie verlässt, kann zurückkehren (Reconnect); bleibt er weg, kann der Sitz an eine KI übergeben werden (`MULTIPLAYER.md`) |

## 9. Abweichungen vom Legacy-Ist-Stand

| # | Legacy (Ist) | Neu | Begründung |
|---|---|---|---|
| D-01 | R-01: auch 1 Spieler startbar | Mindestens 2 (G-01) | Partie ohne Gegner sinnlos; E-1 |
| D-02 | L-12: Startspieler ist der Letzte der Liste, Reihenfolge = Beitrittsreihenfolge | Zufällige Reihenfolge (G-02) | Fairness, Classic |
| D-03 | R-03: Startkontingent auf 1 überschrieben (Testwert, A-4) | Tabelle 40/35/30/25/20 aktiv (G-04) | Testwert war ein Fehler |
| D-04 | L-14: Setzrunde ohne Prüfung des Restkontingents | Prüfung, Überspringen (G-05) | Fehlerkorrektur |
| D-05 | R-05: Verstärkung konstant 9 | Formel + Boni + Karten (V-01 … V-03) | E-2 |
| D-06 | L-16: Kontinentbonus fehlt | Aktiv (V-02) | Daten R-20 |
| D-07 | L-17: Angriff mit unverteilten Einheiten möglich | Erst alle Verstärkungen setzen (V-04) | Classic |
| D-08 | R-07/L-20: Angreifer legt einmalig 1…(n−1) Einheiten fest, Verteidiger tippt auf Angreifer-Bildschirm | Würfelwahl je Kampfrunde (A-02), Verteidiger automatisch (A-03) | E-6, M-3 |
| D-09 | R-09/L-21: Nachrücken automatisch = überlebende Würfel + Überschuss | Freie Wahl ab Mindestanzahl (A-06) | Classic |
| D-10 | L-24: keine Karten | Ziehen und Tauschen (§6) | Daten R-21, E-4 |
| D-11 | R-10/L-22: beliebig viele Einzelschritte zu Nachbarn | Eine Bewegung über verbundene Länder (B-01) | E-3 |
| D-12 | R-11: gerichtete Nachbarschaft, 2 einseitige Kanten | Ungerichtet, korrigiert | E-7, ADR-0003 |
| D-13 | L-23/L-27: kein Ausscheiden | Ausscheiden (S-01), Kartenübergabe (K-05) | Classic |
| D-14 | L-25/L-26: keine Missionen, kein Spielende | Weltherrschaft und Missionen (S-02 … S-06) | Daten R-22, E-1 |
| D-15 | L-19: `Math.random` | Seedbarer Zufall auf dem Server | ADR-0001 |
