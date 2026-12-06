# Spielregeln

> **Status: FREIGEGEBEN** auf Basis der Entscheidungen E-1 … E-16 (vom Projektinhaber entschieden am 14. und
> 15.11.2026), E-21 (16.11.2026) und E-23 … E-33 (30.11., 01.12. und 04.12.2026), `DECISIONS.md`. Regelwerte in eckigen Klammern sind `RuleSet`-Optionen, der Standard ist **fett**; für M1 wird
> nur der Standard implementiert (`GAME_MODES.md`). Änderungen an dieser Datei brauchen eine Freigabe des
> Projektinhabers (AGENTS.md §4).
>
> Grundlage: `LEGACY_ANALYSIS.md` §4 (R-01 … R-24), ergänzt um klassische Regeln (E-1).
> Jede Abweichung vom Legacy-Ist-Stand steht in §9, jede Abweichung vom klassischen Regelwerk in §10.
> **Regel-IDs** haben das Präfix `GR-` (Regel) bzw. `AB-`/`KL-` (Abweichung), um Verwechslungen mit den
> Legacy-Befund-IDs (A-1 … A-6, S-1 … S-6, D-1 … D-5 usw.) auszuschließen. Testnamen: `GR_A04_…`.
>
> **Referenz „klassische Grundregeln“ (für §10):** die Grundregeln, die klassische Eroberungsspiele dieser Art
> gemeinsam haben: Verstärkung `max(3, ⌊Länder/3⌋)` + Kontinentboni, Sets aus drei gleichen oder drei
> verschiedenen Symbolen, +2 Einheiten für ein eigenes Land einer getauschten Karte, eine Karte je Zug mit Eroberung,
> Tauschpflicht ab 5 Karten, Verteidiger mit bis zu 2 Würfeln, Gleichstand für den Verteidiger. Bei Punkten, in
> denen sich die Ausgaben unterscheiden (Tauschwerte, Bewegung, Zwei-Spieler-Regel, Standard-Siegbedingung),
> nennt §10 beide Varianten und die vom Projektinhaber gewählte (E-1 … E-9). Das Legacy-Spiel verlinkt auf die
> deutsche Ausgabe (R-24). Der Wortlaut einer Anleitung liegt dem Repo nicht vor; die Regeln sind eigenständig formuliert.
> Am 05.12.2026 gegen die deutsche Hasbro-Anleitung B7404 (Druck 2016) geprüft: Startaufstellung, Missionsvergabe,
> Angriff, Verteidigerwürfel, Missionssieg und Tauschwerte (E-45 … E-47, KL-06).

## 1. Material

- Karte `classic`: 42 Länder, 6 Kontinente mit Bonus Nordamerika 5, Südamerika 2, Europa 5, Afrika 3, Asien 7, Australien 2.
  Nachbarschaft ungerichtet (`MAP_DATA.md`).
- 42 Länderkarten, je Land eine, Symbol Infanterie/Kavallerie/Artillerie (14/14/14). Standard ohne Joker; mit der Option `Jokers = Classic` zusätzlich 2 Joker ohne Land (E-4, E-10, E-14).
- 15 Missionen für den Missionsmodus (§8, Standard seit E-42); im Modus Weltherrschaft ungenutzt.
- 6 Spielerfarben: gelb, rot, grün, blau, schwarz, rosa. Jede Farbe höchstens einmal je Partie.

## 2. Spieler und Aufbau

| Regel | Inhalt |
|---|---|
| GR-G-01 | 2 bis 6 Spieler (Mensch oder KI). Der Start ist erst ab 2 Sitzen möglich |
| GR-G-02 | Die Reihenfolge der Spieler wird zufällig (seedbar) bestimmt; der erste Spieler der Reihenfolge beginnt |
| GR-G-03 | Die 42 Länder werden zufällig und gleichmäßig reihum verteilt (Abweichung höchstens 1). Jedes Land erhält 1 Einheit |
| GR-G-04 | Startkontingent je Spieler inklusive der bereits verteilten Einheiten: 2→40, 3→35, 4→30, 5→25, 6→20 |
| GR-G-05 | Initiale Setzrunde: reihum setzt jeder Spieler [**1** / 3 / 5 / alle] Einheit(en) auf eigene Länder, bis alle Kontingente verbraucht sind. Spieler ohne Restkontingent werden übersprungen. 1 ist die Regel der Anleitung; 3, 5 und „alle“ sind Hausregeln (Option, E-46) |
| GR-G-06 | 2 Spieler: standardmäßig keine neutrale Armee (E-5) |
| GR-G-07 | Option neutrale Armee (2 Spieler, E-21): Die Länder werden reihum auf die beiden Spieler und die Neutralen verteilt (je 14). Die Neutralen erhalten sofort 40 Einheiten, gleichmäßig auf ihre Länder (zwölf mit 3, zwei mit 2), stehen nicht in der Zugreihenfolge, setzen, ziehen und bewegen nie und verteidigen nach GR-A-03. Für die Weltherrschaft müssen auch ihre Länder erobert werden; eine Eroberung zählt wie sonst (Karte am Zugende, GR-A-07). Ihre Farbe ist grau und keine Spielerfarbe, deshalb gilt eine Mission „Farbe vernichten“ nie ihnen |

## 3. Zugablauf

Ein Zug besteht aus den Phasen **Verstärken → Angreifen → Bewegen**. Phasen werden in dieser Reihenfolge
durchlaufen; Angreifen und Bewegen dürfen übersprungen werden.

## 4. Verstärken

| Regel | Inhalt |
|---|---|
| GR-V-01 | Grundverstärkung `max(3, ⌊eigene Länder / 3⌋)` (E-2) |
| GR-V-02 | Für jeden vollständig besessenen Kontinent dessen Bonus |
| GR-V-03 | Kartentausch (§6) zu Beginn der Phase; bei 5 oder mehr Handkarten ist ein Tausch Pflicht |
| GR-V-04 | Alle Verstärkungen müssen auf eigene Länder gesetzt werden, bevor die Angriffsphase beginnt |

## 5. Angreifen

| Regel | Inhalt |
|---|---|
| GR-A-01 | Angriff von einem eigenen Land mit mindestens 2 Einheiten auf ein benachbartes fremdes Land |
| GR-A-02 | Der Angreifer wählt je Kampfrunde 1 bis `min(3, Einheiten − 1)` Würfel |
| GR-A-03 | Der Verteidiger würfelt [**automatisch `min(2, Einheiten)`** / manuell] (E-6). Manuell gilt online und am gemeinsamen Gerät (E-28, E-50, GR-A-08) |
| GR-A-04 | Würfel werden absteigend sortiert und paarweise verglichen; höhere Zahl gewinnt, **Gleichstand gewinnt der Verteidiger**. Je verlorenem Vergleich verliert die Seite 1 Einheit |
| GR-A-05 | Angriffe dürfen beliebig oft wiederholt werden, auch auf verschiedene Ziele |
| GR-A-06 | Fällt das Ziel auf 0 Einheiten, ist es erobert. Der Angreifer muss mindestens so viele Einheiten nachziehen, wie er in der letzten Kampfrunde Würfel geworfen hat, und darf bis zu `Einheiten im Quellland − 1` nachziehen (freie Wahl). Bis das Nachziehen abgeschlossen ist, ist keine andere Aktion möglich |
| GR-A-08 | Manuelle Verteidigung (E-28): Hat das Ziel mindestens 2 Einheiten und gehört es einem Menschen, wählt der Verteidiger 1 oder 2 Würfel; erst danach würfeln beide. Er sieht vorher die Würfelzahl des Angreifers (E-28). Wählt er nicht binnen 30 s (auch ohne Verbindung; nach einem Serverneustart von vorn), würfelt er automatisch das Maximum. KI-, neutrale und aufgebende Sitze verteidigen automatisch (E-28). Bis zur Wahl ist keine andere Aktion möglich. Während einer Pause ruht das Zeitlimit (GR-P-02) |
| GR-A-07 | Wer in seinem Zug mindestens ein Land erobert hat, zieht am Zugende **eine** Karte (sofern der Stapel nicht leer ist; abgelegte Karten werden gemischt und bilden einen neuen Stapel) |

## 6. Karten

| Regel | Inhalt |
|---|---|
| GR-K-01 | Tauschbar sind 3 Karten mit gleichem Symbol oder 3 Karten mit drei verschiedenen Symbolen |
| GR-K-02 | Tauschwerte [**steigend** / fest] (E-4): Der partieweit gezählte 1. bis 6. Tausch bringt 4, 6, 8, 10, 12, 15 Einheiten, jeder weitere 5 mehr als der vorherige (7. = 20, 8. = 25 …). Der Zähler gilt für alle Spieler gemeinsam, unabhängig von der Kombination |
| GR-K-03 | Feste Werte (Option, M2, E-10): 3× Infanterie = 4, 3× Kavallerie = 6, 3× Artillerie = 8, je eine = 10 |
| GR-K-04 | Gehört dem Spieler ein Land einer getauschten Karte, erhält er auf genau eines dieser Länder 2 zusätzliche Einheiten (höchstens einmal je Zug, auch wenn im Zug mehrfach getauscht wird) |
| GR-K-05 | Ein Spieler, der einen anderen eliminiert, erhält dessen Handkarten. Hat er danach 6 oder mehr Karten, muss er sofort tauschen, bis er weniger als 5 hat, und setzt die Einheiten sofort |
| GR-K-06 | Joker (Option, M2, E-14): Ein Joker ersetzt jedes Symbol; jede Dreierkombination mit mindestens einem Joker ist tauschbar. Bei festen Werten zählt der höchste mögliche Wert der Kombination (z. B. Joker + Infanterie + Infanterie = 4, Joker + zwei verschiedene = 10) |
| GR-K-07 | (E-14) Joker gehören zu keinem Land und zählen nicht für den +2-Bonus (GR-K-04); sie werden wie andere Karten gezogen, getauscht, abgelegt und übergeben |

## 7. Bewegen

| Regel | Inhalt |
|---|---|
| GR-B-01 | Freiwillig, höchstens einmal je Zug: [**eine Bewegung zwischen zwei eigenen Ländern, die über eine durchgehende Kette eigener, benachbarter Länder verbunden sind** / eine Bewegung in ein angrenzendes eigenes Land] (E-3, KL-08). Ausnahme mit der Hausregel des Legacy-Projekts (Option, E-29): beliebig viele Einzelschritte in angrenzende eigene Länder |
| GR-B-02 | Im Quellland bleibt mindestens 1 Einheit |
| GR-B-03 | Mit der Bewegung (oder dem Verzicht) endet der Zug; bei der Hausregel endet er erst mit „Zug beenden“ |
| GR-B-05 | Solange in der Bewegungsphase noch nichts bewegt wurde, darf der Spieler in die Angriffsphase zurück (E-47; Schutz vor Fehlklicks, nicht in der Anleitung). Nach einer Bewegung (Hausregel mehrfach) nicht mehr |

## 8. Spielende

| Regel | Inhalt |
|---|---|
| GR-S-01 | Ein Spieler ohne Länder scheidet aus und wird aus der Zugreihenfolge entfernt |
| GR-S-02 | **Modus Weltherrschaft** (Option; bis 05.12.2026 Standard, E-1, E-42): Sieger ist, wer alle 42 Länder besitzt |
| GR-S-03 | **Modus Missionen** (Standard seit 05.12.2026, E-42): Jeder Spieler erhält verdeckt eine Mission. Sieger ist, wer seine Mission erfüllt; geprüft wird nach jeder angenommenen Aktion des aktiven Spielers (Einzelheiten GR-S-08). Die Weltherrschaft (GR-S-02) gewinnt auch in diesem Modus (E-11) |
| GR-S-04 | Missionen 1–3: Der „Kontinent nach Wahl“ ist erfüllt, sobald irgendein dritter Kontinent vollständig besessen wird |
| GR-S-05 | Missionen 10–15 („Farbe X vernichten“): Ist die Farbe nicht im Spiel oder die eigene, gilt der Ersatzauftrag „24 Länder“. Eliminiert ein anderer Spieler die Farbe, ist die Mission trotzdem erfüllt und ihr Inhaber gewinnt sofort, auch außerhalb seines Zugs (E-45, Anleitung 2016; bis 05.12.2026: Ersatzauftrag) |
| GR-S-06 | Mission 9: mindestens 18 Länder mit jeweils mindestens 2 Einheiten |
| GR-S-07 | Ein Mensch, der die Partie verlässt, kann zurückkehren (Reconnect); bleibt er weg, kann der Sitz an eine KI übergeben werden (`MULTIPLAYER.md`) |
| GR-S-08 | Missionsvergabe (E-15, E-16): Beim Aufbau erhält jeder Spieler zufällig (Seed) eine andere der 15 Missionen; bei 2 Spielern wird Mission 9 nicht vergeben (umgesetzt als: keine Ländermission mit mindestens 2 Einheiten je Land). Geprüft wird nach jeder angenommenen Aktion die Mission des aktiven Spielers und zu Beginn jedes Zuges die Mission des neuen aktiven Spielers (z. B. Ersatzauftrag „24 Länder“ nach fremder Eliminierung, GR-S-05); ist sie erfüllt, gewinnt er sofort. Danach werden die übrigen Sitze geprüft (fremde Eliminierung, GR-S-05). Missionen zählen erst ab dem ersten Zug, nicht in der Setzrunde |
| GR-S-09 | Die eigene Mission ist bis Spielende nur dem eigenen Sitz sichtbar, schon ab der Startaufstellung (E-45: in der Anleitung wird sie vor dem Setzen verteilt). Im Hotseat mit mehreren Menschen erst nach der Übergabe; in der Startaufstellung gibt es dafür je Sitz eine Übergabe, danach bleibt sie dort verdeckt (E-11, E-45) |
| GR-S-10 | Bei Spielende werden alle Missionen aufgedeckt (E-11) |
| GR-S-11 | Zwangszugende (E-25, E-31): Kommt ein KI-Sitz in seinem Zug nicht weiter, beendet der Server den Zug. Nicht gesetzte Einheiten werden automatisch gesetzt (E-31; Verteilung reihum je 1 auf die eigenen Länder in ID-Reihenfolge, bestätigt), ein offener Kartentausch entfällt, ein offenes Nachrücken bleibt bei der Mindestzahl. In der Startaufstellung gilt jeder Setzschritt als Zug. Eine Karte zieht der Sitz wie bei jedem Zugende (GR-A-07) |
| GR-S-12 | Aufgabe (E-25, E-30): Endet ein Zug eines KI-Sitzes zum 4. Mal in Folge zwangsweise („mehr als 3 Runden“, E-25), gibt der Sitz auf. Er wird übersprungen, seine Länder und Einheiten bleiben als passive Armee stehen und können erobert werden; seine Mission kann nicht mehr erfüllt werden. Verliert er sein letztes Land, scheidet er normal aus (GR-S-01, Karten nach GR-K-05). Missionen auf seine Farbe bleiben Ziel, bis er ausscheidet; danach gilt GR-S-05 |
| GR-S-13 | Ist nach einer Aufgabe nur noch ein Sitz aktiv (nicht ausgeschieden, nicht aufgegeben), gewinnt er sofort, auch im Missionsmodus (E-30; „nur noch ein Mensch“ als „ein Sitz aktiv“ ausgelegt, bestätigt) |
| GR-S-14 | Zug-Timer (Option online, F-60, E-33): Läuft die gewählte Zeit (2, 5 oder 10 Minuten) eines Menschen ab, endet sein Zug automatisch. Auslegung (bestätigt, E-33): Kartentausch entfällt, Karten bleiben; ohne Zählung und ohne Aufgabe; gilt auch je Setzschritt der Startaufstellung, wobei Teilsetzen innerhalb eines Schritts (E-54) die Zeit nicht neu startet (E-57); wählt gerade ein Verteidiger (GR-A-08), endet der Zug erst danach; nach einem Serverneustart beginnt er von vorn; nur für Menschen, im Hotseat kein Timer. Abgeleitet aus E-32 (alle Zeitlimits ruhen), nicht eigens gefragt: In einer Pause ruht er und beginnt danach von vorn. Bestätigt (E-33, 04.12.2026): Wie bei GR-S-11 werden offene Verstärkungen gesetzt. Ebenfalls bestätigt (E-33, 04.12.2026): Auch in einem Setzschritt der Startaufstellung werden offene Einheiten gesetzt, und offenes Nachrücken bleibt bei der Mindestzahl |

## 8a. Pause (nur online, E-32)

| Regel | Inhalt |
|---|---|
| GR-P-01 | Ein aktiver Mensch (nicht ausgeschieden, nicht aufgegeben) kann eine Pause von 5, 15, 30 oder 60 Minuten beantragen. Sie beginnt, wenn alle beim Antrag verbundenen aktiven Menschen zustimmen; der Antragsteller zählt als zustimmend. Die Anfrage verfällt nach 30 s; nach einer Ablehnung kann derselbe Spieler 5 Minuten lang keine neue stellen. Keine Obergrenze für Anzahl oder Gesamtdauer |
| GR-P-02 | Während der Pause ist keine Spielaktion möglich; KI-Sitze ziehen nicht, das Zeitlimit der Verteidigung (GR-A-08) ruht. Eine laufende KI-Vertretung (F-55, GR-S-07) endet mit dem Pausenbeginn, eine Wartezeit darauf wird abgebrochen. Chat bleibt möglich |
| GR-P-03 | Vor Ablauf der Dauer endet die Pause nur, wenn alle aktiven menschlichen Sitze zustimmen, auch nicht verbundene (Ausgeschiedene und Aufgebende zählen nicht). Ist jemand getrennt, kann er nicht abstimmen; die Pause endet dann erst nach Ablauf (GR-P-04) |
| GR-P-04 | Nach Ablauf der Dauer endet die Pause nicht von selbst; jeder aktive Mensch der Partie kann sie mit „Weiter“ beenden |
| GR-P-05 | Nach dem Ende der Pause beginnen alle Fristen neu (KI-Vertretung, Verteidigung) |
| GR-P-06 | Im Hotseat (ein Gerät hält alle Sitze) gibt es keine Pause, weil dort keine Fristen laufen; erkannt daran, dass die anfragende Verbindung mehr als einen menschlichen Sitz hält |

## 9. Abweichungen vom Legacy-Ist-Stand (AB)

| # | Legacy (Ist) | Neu | Begründung |
|---|---|---|---|
| AB-01 | R-01: auch 1 Spieler startbar | Mindestens 2 (GR-G-01) | Partie ohne Gegner sinnlos; E-1 |
| AB-02 | L-12: Startspieler ist der Letzte der Liste, Reihenfolge = Beitrittsreihenfolge | Zufällige Reihenfolge (GR-G-02) | Fairness, Classic |
| AB-03 | R-03: Startkontingent auf 1 überschrieben (Testwert, Legacy-Befund A-4) | Tabelle 40/35/30/25/20 aktiv (GR-G-04) | Testwert war ein Fehler |
| AB-04 | L-14: Setzrunde ohne Prüfung des Restkontingents | Prüfung, Überspringen (GR-G-05) | Fehlerkorrektur |
| AB-05 | R-05: Verstärkung konstant 9 | Formel + Boni + Karten (GR-V-01 … GR-V-03) | E-2 |
| AB-06 | L-16: Kontinentbonus fehlt | Aktiv (GR-V-02) | Daten R-20 |
| AB-07 | L-17: Angriff mit unverteilten Einheiten möglich | Erst alle Verstärkungen setzen (GR-V-04) | Classic |
| AB-08 | R-07/L-20: Angreifer legt einmalig 1…(n−1) Einheiten fest, Verteidiger tippt auf Angreifer-Bildschirm | Würfelwahl je Kampfrunde (GR-A-02), Verteidiger automatisch (GR-A-03) | E-6, M-3 |
| AB-09 | R-09/L-21: Nachrücken automatisch = überlebende Würfel + Überschuss | Freie Wahl ab Mindestanzahl (GR-A-06) | Classic |
| AB-10 | L-24: keine Karten | Ziehen und Tauschen (§6) | Daten R-21, E-4 |
| AB-11 | R-10/L-22: beliebig viele Einzelschritte zu Nachbarn | Eine Bewegung über eine verbundene Kette eigener Länder (GR-B-01) | E-3 |
| AB-12 | R-11: gerichtete Nachbarschaft, 2 einseitige Kanten | Ungerichtet, korrigiert | E-7, ADR-0003 |
| AB-13 | L-23/L-27: kein Ausscheiden | Ausscheiden (GR-S-01), Kartenübergabe (GR-K-05) | Classic |
| AB-14 | L-25/L-26: keine Missionen, kein Spielende | Weltherrschaft und Missionen (GR-S-02 … GR-S-10) | Daten R-22, E-1 |
| AB-15 | L-19: `Math.random` | Seedbarer Zufall auf dem Server | ADR-0001 |

## 10. Abweichungen vom klassischen Regelwerk (KL)

| # | Klassisch | Hier | Begründung |
|---|---|---|---|
| KL-01 | 44 Karten inkl. 2 Joker | 42 Karten ohne Joker (§1, GR-K-01) | Legacy-Daten R-21 enthalten keine Joker; E-4. Option `Jokers = Classic` ab M2 (GR-K-06) |
| KL-02 | Verteidiger wählt 1 oder 2 Würfel | Er wählt wie im Classic, online und am gemeinsamen Gerät, zusätzlich mit 30 s Zeitlimit (GR-A-08) | Zeitlimit gegen Blockade; E-6, E-28, E-50 (Hotseat seit 05.12.2026 manuell), ADR-0005 |
| KL-03 | 2 Spieler je nach Ausgabe mit neutraler Armee | 2 Spieler à 40 ohne Neutrale (GR-G-06) | Bewusste Abweichung (E-5), Legacy-Tabelle R-03. Option `TwoPlayer = NeutralArmy` ab M3 wählbar (GR-G-07, E-21) |
| KL-04 | Missionskarten der jeweiligen Auflage | Die 15 Missionen der Legacy-Daten (R-22) | Daten sind maßgeblich (E-1); Texte vor Veröffentlichung neu formulieren (E-9) |
| KL-05 | Startaufstellung teils durch Länderwahl reihum | Zufällige Verteilung (GR-G-03) | Legacy-Verhalten L-12, zügiger Start |
| KL-06 | Ausgabenabhängig: partieweit steigende Werte 4, 6, 8, 10, 12, 15, dann +5 (aktuelle deutsche Ausgabe B7404, 2016, und internationale Classic-Ausgaben) oder feste Werte je Kombination (ältere deutsche Ausgaben, nicht gegen Originaltext geprüft) | Steigend (GR-K-02), fest als Option | Entscheidung des Projektinhabers (E-4); Bezeichnung korrigiert 05.12.2026 |
| KL-07 | Missionsmodus ist in der deutschen Ausgabe Standard | seit E-42 gleich: Missionen sind Standard, Weltherrschaft wählbar | E-1, E-42 |
| KL-08 | Ausgabenabhängig: Bewegung nur in ein Nachbarland (ältere Ausgaben) oder über verbundene eigene Länder (neuere Ausgaben); jeweils eine (Einschätzung, nicht gegen Originaltext geprüft) | Verbundene Kette eigener Länder (GR-B-01); beide Ausgaben und die Legacy-Hausregel (mehrfach) wählbar | E-3, E-29 |
