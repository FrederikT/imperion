# Antworten des Projektinhabers vom 01.12.2026 (mit Nachträgen vom 04.12.2026)

Antworten des Projektinhabers wörtlich; Fragen und Umsetzung sind Texte des Agenten und als solche gekennzeichnet. Die Fragen stellte der Agent nach PR #62.

## Fragen (Kurzfassung)

- A) Bewegung „beliebig oft“: Ausnahme in den Regeltext aufnehmen (a) oder Regeltext lassen (b)
- B) Zwangszugende eines hängenden KI-Sitzes: nicht gesetzte Einheiten verfallen (a) oder werden automatisch gesetzt (b)
- C) Länder eines aufgebenden Sitzes: bleiben als passive Armee, Karten an den, der das letzte Land erobert (a), oder
  werden neutral, Karten auf den Ablagestapel (b)
- D) Mission „Farbe X vernichten“, X gibt auf: Ziel bleibt (a) oder sofort Ersatzauftrag (b)
- E) Nur noch ein Mensch übrig: gewinnt sofort (a) oder muss die passiven Armeen erobern (b)
- F) Zählt in der Startaufstellung jeder Setzschritt als Runde: ja (a) oder nein (b)
- G) Sieht der Verteidiger die Würfel des Angreifers vor seiner Wahl: nein, beide würfeln nach der Wahl (a), ja (b)
- H) Manuelle Verteidigung online: immer (a) oder Lobby-Option (b)
- I) Verteidiger nicht verbunden: sofort automatisch (a) oder trotzdem 30 s warten (b)
- J) Serverneustart während offener Verteidigung: 30 s von vorn (a) oder sofort automatisch (b)

## Antwort (wörtlich)

> Bezüglich dem Legacy-Code sollte die Regel eigentlich sein, dass der Code selbst nicht einfach copy-pasted wird, weil
> der halt einen sehr geringen Qualitätsstandard hat. Das hatte keinen Bezug zu Wiederverwendung vom Inhaltlichen. Und
> das Design & Grafiken waren ja auch explizit erlaubt.
>
> Was sagt denn bei A das offizielle Hasbro-Regelwerk?
> Gefühlt klingt das für mich nach irgendwas unter Einstellungen, Hausregel, mehrfach bewegen, wenn Hasbro das verbietet.
> Dann sollte beides möglich sein und per Einstellung umschaltbar sein, wenn das geht.
> B)b
> C)a
> D) gibt das Hasbro Regelwerk Informationen? Sonst a
> E)a
> F)a
> G)a
> H)a
> I)b
> J)a

## Umsetzung

- Legacy-Code: AGENTS.md §1.2 und E-23 präzisiert.
- A: Laut Einschätzung in KL-08 (nicht gegen einen Originaltext geprüft) kennen die Classic-Ausgaben nur **eine**
  Bewegung (je nach Ausgabe in ein Nachbarland oder über verbundene eigene Länder); mehrfaches Bewegen ist eine Hausregel
  des Legacy-Projekts. Alle drei Varianten sind seit #57 per Einstellung wählbar: E-29.
- D: Eine Regel zur Aufgabe ist aus den Classic-Regeln nicht bekannt (ebenfalls ungeprüft). Damit gilt a.
- B: E-31. C, D, E: E-30. F: E-25. G … J: E-28.

## Nachtrag (01.12.2026, nach PR #68)

Frage: Passen die als VORSCHLAG markierten Auslegungen (Verteilung reihum, Kartentausch entfällt, Nachrücken bei der
Mindestzahl; Vertretungen geben nie auf; automatische Verteidigung für KI, Neutrale, Aufgebende und bei 1 Einheit;
Verteidiger sieht die Würfelzahl; „ein Mensch übrig“ = „ein Sitz aktiv“, auch im Missionsmodus)?

> Ja, das passt so.

Einordnung: Frage G (oben) betraf das Wurfergebnis; beide würfeln erst nach der Wahl. Sichtbar ist vorher nur die
Würfelzahl des Angreifers; das ist mit diesem Nachtrag bestätigt.

## Nachtrag 2 (01.12.2026): Pause in Online-Partien

Zusammenfassung des Agenten (nicht wörtlich): Der Projektinhaber fragte, wie sich eine Online-Partie pausieren lässt,
ohne dass Zeitlimits weiterlaufen. Der Agent schlug vier Varianten vor (Pause mit Zustimmung, Pause durch den Lobby-Leiter, begrenzte Pause für jeden, nur
KI-Vertretung abschaltbar) und präzisierte Variante 1 (alle Zeitgeber ruhen; feste Dauer oder „bis alle weiter wollen“;
vorzeitiges Ende nur mit Zustimmung aller menschlichen Sitze). Wörtliche Antworten:

> Eins klingt sinnvoll. Wie läuft das dann weiter? Kann jeder zu jeder Zeit einfach weiterklicken? Dann könnte ja die
> Absprache sein, man macht eine halbe Stunde Pause und irgendwer drückt nach einer Minute schon auf Weiter. Oder
> verstehe ich das falsch? Dann sollte es zumindest noch eine Vorwahl an Pausenzeiten geben, bei denen das nicht
> möglich ist, ohne dass alle zustimmen.

> Ne, ich hätte, glaube ich, eine Mischform. Dass man zwar sagt, 30 Minuten oder 5, 15, 30, 60 Minuten und nach Ablauf
> dieser Zeit kann jeder einfach weiterklicken und die Session läuft weiter. Oder bevor die Zeit abgelaufen ist, haben
> alle die Möglichkeit, wenn alle zustimmen, auch schon vorher wieder weiterzuspielen.

Umsetzung: E-32, GR-P-01 … GR-P-06.

## Nachtrag 3 (01.12.2026): Einzelheiten der Pause

Frage (Zusammenfassung des Agenten): Passen die als VORSCHLAG markierten Einzelheiten (30 s Verfall, 5 min Sperre nach
Ablehnung; nur aktive Menschen; vorzeitiges Weiter mit allen aktiven Menschen, auch getrennten; keine Obergrenze)?

> Das mit dem Vorschlag ist so bestätigt für die Pausen. Bitte so implementieren.

Einordnung (Agent): Die Antwort bezieht sich auf alle als `VORSCHLAG` markierten Pause-Einzelheiten aus GR-P-01 …
GR-P-06, also zusätzlich zu den oben genannten: Antragsteller zählt als zustimmend, Chat bleibt in der Pause möglich,
Fristen beginnen nach dem Weiter neu, Hotseat-Erkennung über mehr als einen Menschensitz je Verbindung, Beginn nur mit
den verbundenen aktiven Menschen.

## Nachtrag 4 (04.12.2026): Auslegung des Zug-Timers

Frage (Zusammenfassung des Agenten): Passen die als VORSCHLAG markierten Einzelheiten von E-33 und GR-S-14?
(1) Der Timer gilt auch je Setzschritt der Startaufstellung. (2) Wählt gerade ein Verteidiger, endet der Zug erst danach.
(3) Nach einem Serverneustart beginnt die Zeit von vorn. (4) Wiederholtes Überschreiten hat keine Folgen, keine Aufgabe.
(5) Der Kartentausch entfällt, die Karten bleiben. (6) Nur für Menschen; im Hotseat kein Timer.

> Ja, alle bestätigt

Einordnung (Agent): Die Antwort gilt für die sechs gefragten Punkte. Dass der Timer in einer Pause ruht und danach neu
beginnt, folgt bereits aus E-32 und Nachtrag 3 („alle Zeitlimits ruhen“, Fristen beginnen neu). Zum Stand dieses Nachtrags
nicht gefragt und deshalb `VORSCHLAG`: Bei Ablauf werden offene Einheiten wie beim Zwangszugende (GR-S-11) gesetzt.
Für Verstärkungen ist das in Nachtrag 5 bestätigt.

## Nachtrag 5 (04.12.2026): Offene Verstärkungen bei Ablauf des Zug-Timers

Frage (Zusammenfassung des Agenten): Sollen bei Ablauf des Zug-Timers offene Verstärkungen automatisch gesetzt werden
(wie beim Zwangszugende einer hängenden KI, so umgesetzt) oder verfallen?

> Ja, automatisch setzen

Einordnung (Agent): Bestätigt ist das Setzen offener Verstärkungen. Nicht gefragt und deshalb weiter `VORSCHLAG`:
dasselbe in einem Setzschritt der Startaufstellung und offenes Nachrücken nach einer Eroberung (Mindestzahl wie GR-S-11). Beides ist in Nachtrag 6 bestätigt.

## Nachtrag 6 (04.12.2026): Randfälle bei Ablauf des Zug-Timers

Frage (Zusammenfassung des Agenten): Sollen zwei Randfälle wie bei den Verstärkungen gelten (so umgesetzt)?
(1) Läuft die Zeit in einem Setzschritt der Startaufstellung ab, wird die offene Einheit automatisch gesetzt.
(2) Läuft die Zeit nach einer Eroberung vor dem Nachrücken ab, rückt nur die Mindestzahl nach.

> Ja, genauso

Einordnung (Agent): Beide Punkte sind bestätigt. Damit enthält E-33 keine offenen `VORSCHLAG`-Punkte mehr. Die Pausenregel folgt aus E-32 und Nachtrag 3; sie wurde nicht eigens bestätigt.
