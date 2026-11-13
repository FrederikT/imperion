# Offene Punkte E-1 bis E-9: Entscheidungen zur Umsetzung

Die bisherige Umsetzung ist abgeschlossen. Offen sind nur noch die Punkte E-1 bis E-9, weil dazu Entscheidungen fehlten. Diese Entscheidungen liegen jetzt vor und gelten als bestätigt.

**Auftrag:**
1. Prüfe für jeden Punkt, was im Projekt bereits umgesetzt ist, und setze nur das Fehlende um. Bestehende, funktionierende Teile werden nicht neu gebaut.
2. Aktualisiere die Anforderungsdokumentation und die Roadmap entsprechend.
3. Arbeite wie bisher: Feature-Branches, automatisierte Tests, Code-Review durch einen separaten Agent, Pull Requests, Merge erst bei grüner CI und ohne offene kritische Findings. Keine direkten Pushes auf `main`.
4. Stelle zu diesen neun Entscheidungen keine Rückfragen, außer es tritt ein konkreter technischer Widerspruch auf.

---

## E-1: Regelwerk

Das bisherige Regelwerk dient als Referenz. Es soll aber nicht mitsamt seinen Bugs und unvollständigen Mechaniken übernommen werden.

Ergänze fehlende Funktionen anhand der klassischen Risiko-Regeln, insbesondere Verstärkung, Kontinentboni, Karten, Siegbedingungen und vollständige Spielphasen.

Ziel ist zunächst ein vollständig spielbarer Classic-Modus mit Welteroberung als Siegbedingung. Die vorhandenen Missionsdaten bleiben erhalten, damit später ein Missionsmodus implementiert werden kann.

Dokumentiere die Abweichungen gegenüber dem Legacy-Projekt und gegenüber dem offiziellen Classic-Regelwerk.

## E-2: Verstärkung

Bestätigt: `max(3, floor(Anzahl eigener Länder / 3)) + Kontinentboni`.

Nutze die Kontinentwerte aus den vorhandenen Stammdaten, sofern sie korrekt sind.

## E-3: Truppenbewegung

Eine freiwillige Truppenbewegung am Ende eines Zuges.

Die Bewegung erfolgt zwischen zwei eigenen Ländern über eine durchgehend verbundene Kette eigener Länder. Mindestens eine Einheit muss im Ausgangsgebiet verbleiben.

Die Architektur soll weitere Regelvarianten ermöglichen. Zusätzliche Varianten müssen zunächst nicht implementiert werden.

## E-4: Karten

Zunächst ohne Joker, da diese in den vorhandenen Daten fehlen.

Nutze die klassischen Kartenkombinationen und global steigende Tauschwerte: 4, 6, 8, 10, 12, 15, anschließend jeweils +5.

Berücksichtige die Kartenbelohnung bei Gebietseroberungen, die Tauschpflicht bei zu vielen Karten und den vorgesehenen Bonus für eigene Gebiete, sofern die gewählte Classic-Edition dies vorsieht.

Joker sollen später ohne grundlegenden Architekturumbau ergänzt werden können.

## E-5: Zwei Spieler

Für den ersten spielbaren Stand bleibt die Legacy-Variante: 40 Starteinheiten pro Spieler, keine neutralen Armeen.

Dokumentiere diese Variante bewusst als Abweichung vom offiziellen Classic-Regelwerk.

Die Architektur soll eine spätere alternative Zwei-Spieler-Regel mit neutraler Armee unterstützen.

## E-6: Verteidigerwürfel

Standardmäßig wird automatisch die maximal erlaubte Würfelzahl verwendet: höchstens zwei, abhängig von der vorhandenen Truppenanzahl.

Die Entscheidung trifft die Spiel-Engine bzw. der Verteidigungsmodus, niemals der angreifende Client.

Plane eine erweiterbare Verteidigungsstrategie ein, damit später eine manuelle Würfelwahl durch menschliche Verteidiger und unterschiedliche KI-Strategien möglich werden.

## E-7: Nachbarschaften

Korrigiere beide gefundenen einseitigen Verbindungen: Mittelamerika ↔ Venezuela und Ukraine ↔ Skandinavien.

Prüfe sämtliche Gebietsverbindungen durch automatisierte Tests auf Konsistenz, Vollständigkeit und Bidirektionalität.

## E-8: Name und Branding

Vorläufiger Projektname: `CONQUER`.

Das GitHub-Repository bleibt zunächst privat.

Offizielle Risiko-Marken, Logos und andere geschützte Branding-Elemente dürfen nicht ungeprüft für eine spätere öffentliche Veröffentlichung verwendet werden.

Der endgültige Name wird später festgelegt.

## E-9: Assets

Die vorhandenen Assets bleiben zunächst möglichst vollständig erhalten, damit das ursprüngliche Design weiterhin verfügbar ist.

Erstelle ein Asset-Manifest mit Herkunft, Lizenzstatus und Verwendungszweck.

Assets mit ungeklärten Rechten bleiben entsprechend markiert und dürfen nicht ungeprüft veröffentlicht werden. Übernimm keine Zugangsdaten oder Secrets.

Die vorhandenen Grafiken und SVG-Daten dienen zunächst als visuelle Grundlage, ohne sie fest mit der Spiel-Engine zu koppeln.
