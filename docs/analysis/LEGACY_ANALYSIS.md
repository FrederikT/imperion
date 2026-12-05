# Legacy-Analyse: VPR „CONQUER | All risk all fun“

> Phase 1 des VPR-Reworks. Diese Datei ist die verbindliche fachliche und technische Referenz zum Altbestand. Spätere Phasen dürfen sie zitieren, sollen sie aber nicht neu herleiten.

## 0. Steckbrief und Methodik

| Merkmal | Wert |
|---|---|
| Repository | `https://github.com/pbDS2h17a/VPR` (nur Referenz, wird **nicht** verändert) |
| Analysierter Branch | `development` (Default-Branch, enthält den neuesten Stand) |
| **Legacy-Referenz-Commit** | **`05d1969f6d7c87c249b1cac7330eb9b7453916c5`** (13.02.2019, Sebastian Wibbeke) |
| Historie | 428 Commits, 20 Remote-Branches, 24 Autorenkennungen (Klassenprojekt PBS2H17A/PBD2H17A, bib Paderborn) |
| Stack | Java 8 (`JavaSE-1.8` in `.classpath`), JavaFX, MySQL über JDBC (Connector/J 8.0.13 als JAR im Repo) |
| Build | Nur Eclipse-Projektdateien (`.project`, `.classpath`). Kein Maven/Gradle, keine CI, keine Tests |
| Umfang | 24 Java-Dateien mit 6 739 Zeilen, 40 Ressourcen, 1 Stammdaten-CSV |
| Encoding | Gemischt: 15 Dateien Windows-1252, 9 Dateien UTF-8; `MainApp.java` enthält doppelt kodierte Umlaute |

**Methodik.** Die Analyse ist statisch: Quellcode, Git-Historie und Stammdaten wurden vollständig gelesen. Das Spiel konnte nicht ausgeführt werden, weil in der Analyseumgebung keine JavaFX-Runtime vorhanden ist und die Schuldatenbank `mysqlpb.pb.bib.de` nicht erreichbar ist. Die Kartendaten wurden zusätzlich maschinell extrahiert und gerendert (siehe Abschnitt 5.6).

**Evidenzstufen** in den Tabellen:
- **Belegt**: direkt aus Code/Daten mit Zeilenangabe ablesbar
- **Abgeleitet**: logische Folge aus mehreren belegten Stellen, nicht zur Laufzeit beobachtet
- **Vermutung**: plausibel, aber nicht überprüfbar

Zeilenangaben beziehen sich auf den Referenz-Commit.

**Nicht mehr im aktuellen Stand, aber in der Historie:** Die beiden Adobe-Illustrator-Quelldateien `risiko_karte.ai` und `conquer_layout_1080p.ai`, Hover-Varianten aller Buttons, die Schrift `Roboto-Regular.ttf` und drei frühere Prototyp-Projekte. Details stehen in `ASSET_INVENTORY.md`, Abschnitt 4.

---

## 1. Kernaussagen

1. **Das Legacy-Spiel ist kein vollständiges Risiko.** Die Stammdaten beschreiben Risiko Classic mit Kontinentboni, Karten und Missionen. Die Spiellogik nutzt davon nur Länder und Nachbarschaften. Es gibt keine Verstärkungsberechnung (pauschal 9 Einheiten pro Runde), keine Kontinentboni, keine Karten, keine Missionsvergabe, keine Siegbedingung und kein Ausscheiden von Spielern. (Belegt)
2. **„Online-Multiplayer“ funktioniert faktisch nicht.** Nur der Lobby-Leiter erhält eine Spiel-Engine (`MainApp.java:237`). Bei allen anderen Clients ist `gameMechanics` `null`, also wirft jeder Hover oder Klick auf die Karte eine NullPointerException (`MainApp.java:508–552`). Effektiv spielt der Host alle Sitze im Hotseat-Modus, die übrigen Clients schauen zu. (Abgeleitet)
3. **Der Verteidiger entscheidet nicht selbst.** Die Würfelzahl des Verteidigers wird im selben Dialog auf dem Bildschirm des Angreifers eingegeben (`MainApp.java:470–475`). (Belegt)
4. **Jeder Client besitzt Schreibzugriff auf die gesamte Datenbank.** Zugangsdaten stehen im Code, SQL wird per `String.format` zusammengesetzt. Manipulation ist trivial. (Belegt)
5. **„Regelwerk erhalten“ ist mehrdeutig.** Die tatsächlich implementierten Regeln sind ein Fragment, die beabsichtigten Regeln (Stammdaten plus die verlinkte Hasbro-Anleitung „Risiko Classic“) sind vollständig. Welche Variante Grundlage wird, ist eine Produktentscheidung (siehe Abschnitt 11).

---

## 2. Architekturüberblick

### 2.1 Pakete und Verantwortlichkeiten

| Paket | Klassen | Tatsächliche Verantwortung |
|---|---|---|
| `gui` | `MainApp` (909 Z.), `MatchFX` (902), `GameMechanics` (769), `LobbyFX` (347), `MediaPlayerFX`, `Sprite`, `TitleFX`, `JoinFX`, `Sounds` | UI, Event-Handling, Animationen, **Spielregeln**, Netzwerk-Polling, Audio |
| `sqlConnection` | `SqlHelper` (957), `Player`, `Country`, `Lobby`, `Card`, `CardStack`, `Continent`, `Mission`, `Username` | **Domänenobjekte, die gleichzeitig UI-Knoten und DB-Zugriff sind** |
| `sqlCreation` | `SqlCreator`, `SqlQuery`, `SqlReader` | DB-Reset und Import der Stammdaten (eigenständiges `main`) |
| `network` | `ChatInterface`, `ChatManager`, `ResultSetManager` | Chat (UI und Polling), ResultSet-Konvertierung |

### 2.2 Abhängigkeiten (vereinfacht)

```
MainApp ──► TitleFX, JoinFX, LobbyFX, MatchFX, MediaPlayerFX, ChatInterface
MatchFX ──► GameMechanics ──► Country, Player (JavaFX-Labels, TextFormatter)
Country  extends javafx.scene.shape.SVGPath ──► SqlHelper
Player   ──► SqlHelper, LobbyFX (über Lobby), javafx Alert, java.awt.Color
Lobby    ──► SqlHelper, LobbyFX, javafx Alert
SqlHelper ──► gui.MatchFX (Import), java.awt.*, static Statement
```

Es gibt Zyklen zwischen `gui` und `sqlConnection` (`Lobby` → `LobbyFX` → `Lobby`; `SqlHelper` importiert `gui.MatchFX`).

### 2.3 Laufzeitmodell

- **Ein Prozess pro Spieler.** Alle Clients verbinden sich direkt mit derselben MySQL-Datenbank. Einen Server gibt es nicht.
- **Synchronisierung per Polling.** Ein `AnimationTimer` prüft etwa alle 30 Frames (rund 500 ms bei 60 fps) die Spalte `lobby.last_change` auf dem JavaFX-Thread (`MainApp.java:695–866`).
- **Der Chat pollt separat.** Ein eigener Thread fragt alle 500 ms die komplette Historie seit dem Beitritt ab (`ChatInterface.java:235–255`). Der Kommentar dort spricht von 2 s.
- **Zustand liegt doppelt vor:** in JavaFX-Objekten (`Country`, `Player`) und in der DB. Die Setter schreiben sofort in die DB (`Country.setUnits`, `setOwner`, `setColor`).

---

## 3. Funktionskatalog (Ist-Stand)

Statuswerte: **OK** = funktioniert wie beschrieben · **TEIL** = teilweise oder mit Fehlern · **DEFEKT** = vorhanden, aber nicht funktionsfähig · **FEHLT** = nur Daten oder Schema, keine Logik · **TOT** = Code vorhanden, wird nie aufgerufen.

Die IDs `L-xx` werden in `FEATURES.md` als Legacy-Referenz verwendet.

| ID | Funktion | Status | Beleg | Bemerkung |
|---|---|---|---|---|
| L-01 | Titelbildschirm mit animiertem Logo, Buttons Erstellen/Beitreten/Tutorial | OK | `TitleFX`, `MainApp.java:151–197, 766–782` | Logo „schwebt“ ±20 px |
| L-02 | Tutorial: öffnet die Hasbro-PDF-Anleitung im Browser | OK | `MainApp.java:190` | Externer Link auf Marke „Risiko“, nicht übernehmen |
| L-03 | Lobby erstellen | OK | `Lobby(LobbyFX)`, `SqlHelper.insertLobby` | Ersteller wird Leiter |
| L-04 | Lobby-Liste (Beitreten) | TEIL | `JoinFX.java:27`, `SqlHelper.java:159` | Lädt einmalig beim **Programmstart** die letzten 9 Lobby-IDs, auch beendete oder verwaiste. Keine Aktualisierung |
| L-05 | Lobby beitreten | TEIL | `MainApp.java:376–395` | Kein Check auf laufende Partie. Maximal 6 Spieler mit Alert bei vollem Raum |
| L-06 | Spielername ändern (max. 15 Zeichen) | TEIL | `MainApp.java:314–329` | Enter ändert nur die GUI, nur der Bestätigen-Button schreibt in die DB. SQL-Injection möglich |
| L-07 | Spielerfarbe wählen (6 Farben, eindeutig je Lobby) | TEIL | `Player.setColorValue`, `SqlHelper.updateColor` | Eindeutigkeit nur über DB-PK. Die alte Farbe wird vor dem Insert gelöscht, bei einem Konflikt hat der Spieler danach keine Farbe |
| L-08 | Spieler kicken | DEFEKT | `MainApp.java:336`, `LobbyFX.guiRemovePlayer` | Entfernt den Spieler nur aus der lokalen GUI, nicht aus der DB |
| L-09 | Lobby verlassen | DEFEKT | `MainApp.java:200–212` | Spieler bleibt in der DB. `listenLobby` bleibt `true` bei `lobby == null`, daher NPE im Polling (Abgeleitet) |
| L-10 | Lobby-Chat und Ingame-Chat | TEIL | `ChatInterface`, `ChatManager` | Leere Nachrichten werden nicht erkannt (`== ""`, Z. 203). SQL-Injection. Polling der Vollhistorie |
| L-11 | Spielstart („Bereit“) | TEIL | `MainApp.java:215–293` | Jeder Client startet für sich. Kein gemeinsamer Ready-State, keine Mindestspielerzahl, Race Condition (siehe 7.3) |
| L-12 | Zufällige Länderverteilung | OK | `MatchFX.distributeCountries` | Round-Robin über 42 Länder, Startspieler ist der letzte in der Liste, jedes Land startet mit 1 Einheit |
| L-13 | Initiale Truppenvergabe nach Spielerzahl | DEFEKT | `GameMechanics.java:185–211` | Tabelle 2→40 … 6→20 vorhanden, wird durch `firstUnits = 1` überschrieben |
| L-14 | Initiale Setzrunde (reihum je 1 Einheit) | TEIL | `GameMechanics.java:71–89` | Kein Check auf `unassignedUnits > 0` in dieser Phase |
| L-15 | Verstärkung pro Zug | DEFEKT | `Player.java:27`, `GameMechanics.java:298` | Pauschal 9 Einheiten, unabhängig von Ländern und Kontinenten |
| L-16 | Kontinentbonus | FEHLT | `Continent` nie instanziiert | Werte nur in Daten/DB |
| L-17 | Phasensteuerung Setzen → Angreifen → Bewegen → Zugende | TEIL | `phaseAdd/Fight/Move`, `nextTurn` | Angriff ist auch mit unverteilten Einheiten möglich, Restbestand wird mitgenommen |
| L-18 | Angriff auf Nachbarland | OK | `GameMechanics.java:104–121` | Quelle braucht mehr als 1 Einheit, Ziel muss fremd und benachbart sein |
| L-19 | Würfelkampf (A ≤ 3, V ≤ 2, Gleichstand für den Verteidiger) | OK | `rollTheDice`, `updateFightResults` | `Math.random`, nicht deterministisch |
| L-20 | Eingabe der Angriffs- und Verteidigungsstärke | TEIL | `MainApp.java:448–497` | Angreifer setzt 1…(n−1) Einheiten, nur 3 würfeln, der Rest zieht bei Eroberung mit. Verteidiger tippt auf dem Bildschirm des Angreifers |
| L-21 | Eroberung (Besitzwechsel, Nachrücken) | TEIL | `countryAftermath` | Nachrücken = überlebende Würfel + Überschuss. Keine freie Wahl der nachrückenden Truppen |
| L-22 | Truppenbewegung | TEIL | `GameMechanics.java:124–150` | Nur direkte Nachbarn, je Klick 1 Einheit, **beliebig oft** pro Zug |
| L-23 | Spielerwechsel | TEIL | `nextTurn` | Ausgeschiedene Spieler bleiben in der Rotation |
| L-24 | Karten (Ziehen, Tauschen) | FEHLT | `CardStack`, `Card` nie verwendet; `updateCardsPlayer` leer | Inventar-Icons zeigen immer 0 |
| L-25 | Missionen | FEHLT | `Mission` nie instanziiert, Tabelle `mission_player` nie befüllt | Missionsfeld in der UI bleibt leer |
| L-26 | Siegbedingung / Spielende | FEHLT | — | Keine Prüfung |
| L-27 | Ausscheiden von Spielern | FEHLT | — | — |
| L-28 | Online-Synchronisierung der Partie | DEFEKT | `MainApp.java:732–752, 669–679` | Siehe Abschnitt 7 |
| L-29 | Hover-Info (Ländername, Besitzerfarbe) und Nachbarn hervorheben | OK (nur Host) | `MatchFX.updateCountryInfo`, `markNeighbourCountrys` | Auf Nicht-Hosts NPE |
| L-30 | Einheitenanzeige je Land, Seewege als Linien | OK | `MatchFX.java:105–135, 262–277` | Koordinaten hart kodiert (extrahiert, siehe 5.6) |
| L-31 | Kampf-Animation (Hälften fahren ein, Würfel fahren ein, ca. 4 s Anzeige) | OK | `MainApp.java:816–862` | Framebasiert (240 Frames) |
| L-32 | Bildschirmübergänge (Zoom und Fade) | OK | `paneTransition`, `MainApp.java:567–630, 783–814` | — |
| L-33 | Hintergrundmusik Menü/Spiel, Klick- und Hover-Sound | OK | `MediaPlayerFX`, `Sounds`, `Sprite.java:131–157` | — |
| L-34 | Mediaplayer (Play/Stop, Lautstärke-Slider) | OK | `MediaPlayerFX` | Lautstärke wird jeden Frame gesetzt |
| L-35 | Skalierung auf Fenstergröße (Basis 1920×1080) | OK | `MainApp.resizeThat` | Seitenverhältnis bleibt erhalten |
| L-36 | Einstellungen | FEHLT | `btn_einstellungen.png` ungenutzt | — |
| L-37 | Persistenz / Wiederaufnahme einer Partie | FEHLT | — | Zustand liegt zwar in der DB, ein Wiedereinstieg ist aber nicht implementiert |
| L-38 | DB-Reset und Stammdatenimport | OK | `SqlCreator.main` | Windows-Pfad hart kodiert (`src\\resources\\…`) |

---

## 4. Regelkatalog

### 4.1 Tatsächlich implementierte Regeln

| Nr. | Regel im Legacy-Code | Beleg |
|---|---|---|
| R-01 | 2 bis 6 Spieler. Die Untergrenze wird nicht geprüft, auch 1 Spieler ist möglich | `Lobby.MAX_PLAYER_COUNT`, kein Check |
| R-02 | Die Länder werden zufällig und gleichmäßig per Round-Robin verteilt, jedes Land startet mit 1 Einheit | `MatchFX.java:470–513`, `SqlHelper.java:763` |
| R-03 | Startkontingent: 2→40, 3→35, 4→30, 5→25, 6→20, **wird aber auf 1 überschrieben** | `GameMechanics.java:185–211` |
| R-04 | In der initialen Setzrunde setzt reihum jeder Spieler 1 Einheit auf ein eigenes Land | `GameMechanics.java:71–89` |
| R-05 | Verstärkung pro Zug: konstant 9 | `Player.java:27` |
| R-06 | Angreifen: von eigenem Land mit mindestens 2 Einheiten auf ein benachbartes fremdes Land | `GameMechanics.java:108–115` |
| R-07 | Der Angreifer setzt 1 bis (Einheiten − 1), höchstens 3 Würfel. Der Verteidiger wählt 1 oder 2 Würfel (≤ eigene Einheiten) | `MainApp.java:458, 475`, `GameMechanics.java:529–540` |
| R-08 | Die Würfel werden absteigend sortiert und paarweise verglichen, bei Gleichstand gewinnt der Verteidiger | `GameMechanics.java:386–403` |
| R-09 | Eroberung, wenn die Verteidigung auf 0 fällt. Nachrücken = eingesetzte Würfel − Verluste + Überschuss | `GameMechanics.java:451–457` |
| R-10 | Bewegung: beliebig viele Einzelschritte zwischen benachbarten eigenen Ländern, im Quellland bleibt mindestens 1 | `GameMechanics.java:138` |
| R-11 | Die Nachbarschaft ist **gerichtet** (Lookup in der Nachbarliste des Quelllands) | `GameMechanics.java:587–589` |

### 4.2 Durch die Stammdaten beabsichtigt, aber nicht implementiert

| Nr. | Regel | Datenquelle |
|---|---|---|
| R-20 | Kontinentboni: Nordamerika 5, Südamerika 2, Europa 5, Afrika 3, Asien 7, Australien 2 | CSV `KONTINENT` |
| R-21 | 42 Länderkarten mit je 14 × Infanterie/Kavallerie/Artillerie. **Keine Joker** | CSV `KARTE` |
| R-22 | 15 Missionen (Kontinentkombinationen, 24 Länder, 18 Länder mit je 2 Armeen, Farbe vernichten mit Ersatzauftrag) | CSV `MISSION` |
| R-23 | 6 Spielerfarben, deren Namen den Missionen 10–15 entsprechen | CSV `FARBE` |
| R-24 | Verweis auf „Risiko Classic“ (Hasbro, deutsche Ausgabe) als Regelbasis | `MainApp.java:190` |

Folgende Werte stehen **nirgends** im Legacy-Code oder in den Daten: Formel für die Verstärkung (Länder/3, Minimum 3), Kartentauschwerte, Pflicht zum Kartenziehen nach einer Eroberung, Anzahl erlaubter Truppenbewegungen, Regeln für 2 Spieler (neutrale Armee).

---

## 5. Stammdaten

Quelle: `src/resources/stammdaten4.csv` (UTF-8, `;`-getrennt, Blöcke `#START <NAME>` … `#END`, Kommentare `//`). Vollständig extrahiert nach `docs/analysis/data/classic-map.legacy.json` (seit E-39 ohne Geometrie und Missionstexte).

### 5.1 Kontinente

| ID | Name | Bonus | Länder |
|---|---|---|---|
| 1 | Nordamerika | 5 | 9 |
| 2 | Südamerika | 2 | 4 |
| 3 | Europa | 5 | 7 |
| 4 | Afrika | 3 | 6 |
| 5 | Asien | 7 | 12 |
| 6 | Australien | 2 | 4 |

### 5.2 Länder und Nachbarschaften

42 Länder mit ID, Name, Kontinent, Nachbar-IDs und SVG-Pfad (`d`-Attribut, 870 bis 11 487 Zeichen). Ein Abgleich mit der Standard-Risiko-Karte ergab genau **zwei einseitige Kanten**:

| Von | Nach | Auswirkung im Legacy-Spiel (Abgeleitet) |
|---|---|---|
| 3 Mittelamerika | 13 Venezuela | Angriff und Bewegung nur von Mittelamerika nach Venezuela, nicht zurück |
| 19 Ukraine | 17 Skandinavien | Nur von der Ukraine nach Skandinavien, nicht zurück |

Beide Kanten existieren in der Standardkarte in beide Richtungen. Es handelt sich also um Datenfehler, nicht um eine Regel. Empfehlung: Im neuen Kartenmodell werden Nachbarschaften ungerichtet modelliert und beim Laden validiert. Beim Import werden beide Kanten symmetrisch ergänzt (Datenkorrektur, als ADR dokumentieren).

### 5.3 Karten

Karten-ID = Länder-ID. Wert 1 = Infanterie, 2 = Kavallerie, 3 = Artillerie. Die Verteilung ist 14/14/14, Joker gibt es nicht.

### 5.4 Missionen (Originaltext gekürzt)

| ID | Inhalt |
|---|---|
| 1–3 | Europa + Australien / Südamerika / Afrika + ein dritter Kontinent nach Wahl |
| 4–7 | Asien+Afrika, Asien+Südamerika, Nordamerika+Australien, Nordamerika+Afrika |
| 8 | 24 Länder |
| 9 | 18 Länder mit jeweils mindestens 2 Armeen |
| 10–15 | Alle Armeen der Farbe Rot/Gelb/Blau/Rosa/Schwarz/Grün vernichten. Ersatzauftrag: 24 Länder |

### 5.5 Farben

| ID | Name | Hex |
|---|---|---|
| 1 | gelb | `#FFD800` |
| 2 | rot | `#C42B2B` |
| 3 | grün | `#26BF00` |
| 4 | blau | `#0066ED` |
| 5 | schwarz | `#000000` |
| 6 | rosa | `#EF4CE7` |

`Player.DEFAULT_COLOR` (`808080`, AWT-Grau) ist nicht in der Tabelle enthalten. `getColorId` liefert dafür −1.

### 5.6 Darstellungsdaten außerhalb der CSV

In `MatchFX` hart kodiert und **in die JSON übernommen**:
- 42 Positionen der Einheiten-Labels (`worldMapCoordinates`, `MatchFX.java:217–260`)
- 17 Seewege als Linien (`seaRoutesCoordinates`, `MatchFX.java:105–135`, Versatz +20)
- Transformation der Kartengruppe: Skalierung 0,9 um den Mittelpunkt, `relocate(960−656, 540−432)` auf einer Bühne von 1920×1080

**Gegenprobe** (historisch; Bild und Skript seit E-39 entfernt)**:** Die Karte wurde aus der JSON neu gerendert (`data/legacy-map-check.png`, Skript `tools/legacy-analysis/render.js`). Die Bounding Box der Länder beträgt 1312,9 × 863,9, entspricht also exakt den Offsets 656/432. 38 von 42 Label-Mittelpunkten liegen innerhalb ihres Landes. Die übrigen 4 (Peru 12, Großbritannien 14, Westeuropa 20, Indonesien 40) liegen auf der Küstenlinie direkt am Land. Das ist ein Darstellungsdetail, kein Datenfehler.

Die Seewege Alaska↔Kamtschatka (Kartenrand) sind nicht als Linie dargestellt, existieren aber als Nachbarschaft.

---

## 6. Datenbank

### 6.1 Schema (MySQL, erzeugt durch `SqlQuery`)

| Tabelle | Schlüssel | Inhalt | Nutzung |
|---|---|---|---|
| `continent` | PK `continent_id` | Name, Bonus | Gelesen |
| `country` | PK `country_id`, FK `continent` | Name, SVG (`VARCHAR(15000)`) | Gelesen |
| `neighbor` | PK (`country_id`,`neighbor_id`) | Gerichtete Kanten | Gelesen |
| `card` | PK `card_id`, FK `country` | Wert 1–3 | Nie gelesen |
| `mission` | PK `mission_id` | Text `VARCHAR(500)` | Nie gelesen |
| `color` | PK `color_id` | Name `VARCHAR(7)`, Hex `VARCHAR(6)` | Gelesen |
| `lobby` | PK `lobby_id` (AI) | `date`, `last_change`, `player_order`, `leader_id`, `player_turn_id` | `player_order`/`player_turn_id` nie geschrieben |
| `player` | PK `player_id` (AI), FK `lobby` | Name, `address CHAR(15)` (ungenutzt) | Gelesen/geschrieben |
| `country_player` | PK (`country_id`,`lobby_id`) | Besitzer, `unit_count` | Spielzustand |
| `color_player` | PK (`lobby_id`,`color_id`) | Farbwahl | Eindeutigkeit der Farben |
| `cards_player` | PK (`card_id`,`lobby_id`) | Handkarten | Nie verwendet |
| `mission_player` | PK (`lobby_id`,`mission_id`) | Zugewiesene Mission | Nie verwendet |
| `chat` | PK `message_id` (AI) | `timestamp LONG`, Nachricht `VARCHAR(255)` | Gelesen/geschrieben |

### 6.2 Schemafehler

| # | Befund | Beleg | Evidenz |
|---|---|---|---|
| D-1 | `SqlCreator` löscht `card_player` und `player_country`, angelegt werden aber `cards_player` und `country_player`. `cards_player` wird beim Reset nie gelöscht | `SqlCreator.java:28–41` | Belegt |
| D-2 | `chat.timestamp LONG` entspricht in MySQL dem Typ `MEDIUMTEXT`, der Vergleich `> %d` läuft dadurch über Typkonvertierung | `SqlQuery.java:441` | Abgeleitet (MySQL-Typ-Mapping) |
| D-3 | Spaltenbezogene `REFERENCES` in `chat` werden von MySQL ignoriert, es gibt also keine echten Fremdschlüssel | `SqlQuery.java:439–440` | Abgeleitet |
| D-4 | Keine Bereinigung: Lobbys, Spieler und Chatnachrichten wachsen unbegrenzt | — | Belegt |
| D-5 | Statische Stammdaten (Karte) liegen in der DB, Laufzeitzustand ist mit Stammdaten vermischt | — | Belegt |

---

## 7. Multiplayer und Synchronisierung

### 7.1 Ablauf

1. **Erstellen:** Ein Lobby-Datensatz wird angelegt, der Spieler wird angelegt und als Leiter eingetragen.
2. **Beitreten:** Der Spieler wählt eine Lobby aus der beim Programmstart geladenen Liste. Ein neuer Spieler-Datensatz entsteht, der Slot ist die Listenposition.
3. **Lobby-Sync:** Bei geändertem `last_change` wird die komplette Lobby neu geladen, alle Spielerobjekte werden neu erzeugt.
4. **Start:** Jeder Client klickt selbst auf „Bereit“. Der Leiter verteilt die Länder und erzeugt `GameMechanics`. Alle anderen laden die Länder aus der DB.
5. **Spiel-Sync:** Bei geändertem `last_change` werden alle 42 Länder einzeln neu geladen.

### 7.2 Befunde

| # | Befund | Beleg | Evidenz | Schwere |
|---|---|---|---|---|
| M-1 | Nur der Leiter hat eine Engine. Nicht-Host-Clients werfen bei jeder Karteninteraktion eine NPE, also ist kein verteiltes Spiel möglich | `MainApp.java:235–238, 508–552` | Abgeleitet | KRITISCH |
| M-2 | Es gibt keine Zugberechtigung. Wer am Zug ist, existiert nur im Speicher des Hosts, `player_turn_id` wird nie geschrieben | — | Belegt | KRITISCH |
| M-3 | Die Verteidiger-Eingabe erfolgt auf dem Client des Angreifers | `MainApp.java:470–475` | Belegt | HOCH |
| M-4 | **Rückkopplung beim Sync:** `updateCountry` ruft `setOwner`/`setUnits` auf. Diese schreiben in die DB und erhöhen `last_change` (doppelt pro Aufruf, siehe P-4). Dadurch erkennen andere Clients erneut eine Änderung | `MainApp.java:669–679`, `Country.java:135–179` | Abgeleitet | HOCH |
| M-5 | Ein Nicht-Host lädt die Startverteilung sofort beim Klick auf „Bereit“. War der Host noch nicht fertig, bleibt der Zustand leer oder unvollständig | `MainApp.java:215–292` | Abgeleitet | HOCH |
| M-6 | UI-Knoten werden aus einem Hintergrund-Thread geändert, `th.join()` blockiert den FX-Thread | `MainApp.java:244–284` | Belegt | MITTEL |
| M-7 | DB-Polling läuft auf dem FX-Thread, Netzlatenz führt zu Rucklern | `MainApp.java:703–752` | Belegt | MITTEL |
| M-8 | Reconnect, Wiederaufnahme und Abbruch sind nicht vorgesehen | — | Belegt | HOCH |
| M-9 | Keine Idempotenz: Doppelte Klicks oder Nachrichten werden doppelt angewendet | — | Abgeleitet | MITTEL |

---

## 8. Oberfläche und Interaktion

**Screens:** Titel → (Erstellen → Lobby) | (Beitreten → Lobbyliste → Lobby) → Partie. Die Basisauflösung ist 1920×1080, das Fenster startet mit 1600×900 und wird proportional skaliert.

**Lobby:** 6 Slots mit Namensfeld, Farbdreieck sowie Host- bzw. Kick-Icon. Farbauswahl über 6 Quadrate, Namenseingabe mit Bestätigen-Button, Chat unten links.

**Partie:**
- Weltkarte mit 42 SVG-Ländern, Einheiten-Badges und Seewegen
- Spielername oben links in der Spielerfarbe, Ländername unten mittig beim Hover
- Inventar links: unverteilte Einheiten, Länderzahl, 3 Kartentypen (immer 0) sowie ein Missions-Panel, das beim Hover herausfährt (leer)
- 4 Phasen-Buttons oben rechts, Chat rechts

**Kampf:** Vollbild-Overlay mit den Länderfarben links und rechts, Eingabefeldern für Angreifer und Verteidiger, Pfeil und „Bereit“-Button. Die Würfel fahren seitlich ein.

**Eingabevalidierung:** Zahlen-Filter (Regex) mit 2-Zeichen-Limit. `Integer.parseInt` auf leerem Feld wirft eine Ausnahme, die nicht abgefangen wird (Abgeleitet).

**Barrierefreiheit:** Keine Tastatursteuerung der Karte, Farbe ist einziges Unterscheidungsmerkmal der Spieler, keine Texte für Screenreader. Für den Rework als Anforderung aufnehmen, nicht als Legacy-Funktion.

---

## 9. Prüfung der vorab identifizierten Auffälligkeiten

| # | Auffälligkeit | Ergebnis | Beleg | Tatsächliche Auswirkung |
|---|---|---|---|---|
| A-1 | Spielmechanik ist mit JavaFX gekoppelt | **Bestätigt** | `GameMechanics` importiert JavaFX `Label`, `TextFormatter`, `Color` (Z. 10–14) und manipuliert direkt `MatchFX`-Knoten (z. B. Z. 78, 321–353, 414–435, 459–471) | Regeln sind ohne UI weder testbar noch auf einem Server ausführbar. Kampf, Würfel-Rendering und Animation sind eine Einheit |
| A-2 | `Country` erbt von einer UI-Klasse | **Bestätigt** | `Country extends SVGPath` (`Country.java:16`), hält zusätzlich `Label` und `Rectangle` | Das Domänenobjekt ist ein Szenengraph-Knoten. Die Farbe des Landes ist UI-Zustand (`getFill`) und wird als Spielzustand verwendet, etwa bei der Eroberung (`GameMechanics.java:455`) |
| A-3 | SQL ist stark zentralisiert | **Bestätigt, aber zusätzlich verstreut** | `SqlHelper` hat 957 Z. und ca. 40 statische Methoden mit einem geteilten statischen `Statement`. SQL steht außerdem in `SqlQuery` und wird indirekt aus allen Domänen-Settern ausgelöst | Gottklasse ohne Transaktionen, nicht thread-sicher (Chat-Thread und FX-Thread teilen sich ein `Statement`), siehe P-1 |
| A-4 | Initiale Truppenzahl wird durch Testwert überschrieben | **Bestätigt** | `GameMechanics.java:210–211`: `// Setzt die Einheiten auf 1 aus TESTZWECKEN` / `firstUnits = 1;` | Die Setzphase besteht aus 1 Einheit pro Spieler. Danach erhält der erste Spieler sofort 9 Einheiten. Die korrekte Tabelle steht direkt darüber |
| A-5 | `updatePlayerTurn()` aktualisiert die falsche Spalte | **Bestätigt, aber wirkungslos** | `SqlHelper.java:881`: `UPDATE lobby SET leader_id = …` statt `player_turn_id` | Die Methode wird **nirgends aufgerufen** (toter Code). Der Fehler hat derzeit keine Laufzeitwirkung. Würde sie aktiviert, wechselte mit jedem Zug der Lobby-Leiter, und der Join-Dialog zeigte falsche Leiter. Das eigentliche Problem ist M-2: Es gibt gar keine persistierte Zugsteuerung |
| A-6 | Zugangsdaten im Quellcode | **Bestätigt, umfangreicher als angenommen** | `SqlHelper.java:28–32` (aktiv sowie 2 auskommentierte Varianten). In der Git-Historie: 3 unterschiedliche Zugangsdatensätze (2 Schul-Accounts, 1 lokaler `root`) in über 100 Diff-Zeilen | Siehe S-1. Die Zugangsdaten sind dauerhaft in der Historie des öffentlich klonbaren Repos und gelten als kompromittiert |

---

## 10. Weitere technische Befunde

### 10.1 Architektur, Kopplung, SOLID

| # | Befund | Beleg | Schwere |
|---|---|---|---|
| T-1 | Domänenobjekte laden sich selbst aus der DB (Konstruktoren) und schreiben in Settern. Active Record mit UI-Vererbung | `Country.java:67–87`, `Player.java:43–53` | HOCH |
| T-2 | `Player` und `Lobby` öffnen JavaFX-`Alert`s und rufen `LobbyFX` auf | `Player.java:146–165`, `Lobby.java:76–94` | HOCH |
| T-3 | Zustand über Booleans statt Zustandsmaschine (`isAssigning/isAdding/isFighting/isMoving`). Ungültige Kombinationen sind möglich | `GameMechanics.java:37–40` | MITTEL |
| T-4 | `MainApp` vereint Bootstrapping, Event-Verdrahtung, Netzwerk-Polling, Spielstart-Logik und Animationen in 909 Zeilen | `MainApp` | HOCH |
| T-5 | Zyklische Paketabhängigkeiten `gui` ↔ `sqlConnection` | Imports | MITTEL |
| T-6 | Magic Numbers für Layout und Animation in großer Zahl, Index-Kopplung „Länder-ID − 1 = Array-Index“ | `MatchFX`, `GameMechanics.java:141` | NIEDRIG |
| T-7 | Toter Code: `Card`, `CardStack`, `Continent`, `Mission`, `Username`, `SqlHelper.createLobby/joinLobby/clearTable/updateCardsPlayer/updatePlayerTurn/updatePlayerOrder`, `Lobby.removePlayer/clearPlayers`, `MainApp.updateCountryGui` | Grep über alle Aufrufer | NIEDRIG |
| T-8 | Doppelte Implementierungen: zwei `paneTransition`-Überladungen mit identischem Körper, vier identische MOUSE_MOVED-Handler pro Land, zwei fast identische Konstruktoren in `Country` | `MainApp.java:567–630, 522–556` | NIEDRIG |

### 10.2 Zustandsverwaltung

| # | Befund | Beleg | Evidenz |
|---|---|---|---|
| Z-1 | Doppelte Wahrheit: lokale Objekte und DB. Lokale Werte (`units`) werden nach Fremdänderungen nur durch Polling überschrieben | `Country.getUnits` (Reload auskommentiert) | Belegt |
| Z-2 | `Country.setOwner` aktualisiert den Besitz; `Player.addCountry` macht dasselbe Update noch einmal, also 2 identische Updates pro Besitzwechsel | `Country.java:176–178`, `Player.java:129–132` | Belegt |
| Z-3 | `distributeCountries` ruft `setOwner` (UPDATE auf noch nicht existierende Zeile) **vor** `insertCountryOwner` auf | `MatchFX.java:492–495` | Belegt |
| Z-4 | Spielerobjekte werden bei jedem Lobby-Update neu erzeugt, Slot-IDs hängen von der Ladereihenfolge ab | `SqlHelper.getLobby`, `Player(int,String,Lobby,String)` | Belegt |

### 10.3 Fehlerbehandlung

| # | Befund | Beleg |
|---|---|---|
| F-1 | Fast jede DB-Methode fängt `SQLException`, druckt den Fehler und liefert `-1`, `null` oder `"Dummy"` zurück. Fehler laufen so still weiter | `SqlHelper` durchgängig |
| F-2 | Leere `catch`-Blöcke | `Country.java:156–158`, `CardStack.java:27–29` |
| F-3 | `getLobby` verschluckt alle Exceptions einschließlich NPE | `SqlHelper.java:365–368` |
| F-4 | `Integer.parseInt` auf Benutzereingaben ohne Behandlung | `MainApp.java:455, 472` |
| F-5 | Kein Logging-Framework, nur `System.out` | durchgängig |

### 10.4 Testbarkeit

Es gibt keine einzige Testdatei. Die Regeln sind wegen A-1, A-2 und T-1 ohne JavaFX-Toolkit und Datenbank nicht instanziierbar. Würfel nutzen `Math.random` ohne injizierbare Quelle. **Das Legacy-Verhalten kann daher nicht per Characterization Test abgesichert werden.** Die Referenz für das neue Projekt ist dieses Dokument plus die Stammdaten-JSON.

### 10.5 Sicherheit

| # | Befund | Beleg | Schwere |
|---|---|---|---|
| S-1 | Hart kodierte DB-Zugangsdaten (aktiv und in der Historie, 3 Sätze) | `SqlHelper.java:28–32`, Git-Historie | HOCH. Nicht übernehmen, nicht zitieren. Ob die Schul-Accounts noch existieren, ist unbekannt (Vermutung: deaktiviert) |
| S-2 | SQL-Injection über Spielername, Chatnachricht und Farbwert | `SqlHelper.java:643, 711, 932, 615` | HOCH |
| S-3 | Architekturbedingt: Jeder Client hat vollen Schreibzugriff auf alle Lobbys. Betrug, Sabotage und Datenabfluss sind ohne Exploit möglich | Gesamtarchitektur | KRITISCH |
| S-4 | Keine Spieleridentität oder Authentifizierung, `player_id` ist nur eine Zahl im Speicher | — | HOCH |
| S-5 | Treiber-JAR (MySQL Connector/J 8.0.13, 2018) im Repo, veraltet und mit GPL-Lizenz plus FOSS-Exception | `src/resources/JDBC-8.0.13.jar` | MITTEL. Nicht übernehmen (wird im neuen Stack nicht benötigt) |
| S-6 | Externer Link aus der Anwendung auf eine Hasbro-PDF | `MainApp.java:190` | NIEDRIG (Marken- und Rechtsfrage, siehe Assets) |

### 10.6 Datenbank und Performance

| # | Befund | Beleg | Evidenz |
|---|---|---|---|
| P-1 | Ein statisches `Statement` für alle Threads. Ein neuer Query schließt das offene ResultSet derselben Statement-Instanz, Chat-Thread und FX-Thread kollidieren | `SqlHelper.java:18, 76–82`, Kommentar Z. 242–244 | Abgeleitet |
| P-2 | `Connection` wird nie geschlossen, kein Reconnect. Fällt die Verbindung aus, bleibt das Statement unbrauchbar | `SqlHelper.java:41–53` | Belegt |
| P-3 | N+1: Jedes `Country` stellt im Konstruktor 4 Queries, das sind 168 Queries beim Start, schon beim Konstruieren von `MatchFX` (Feldinitialisierung in `MainApp`). **Ohne DB startet die Anwendung nicht sinnvoll** | `Country.java:67–76`, `MainApp.java:56` | Belegt |
| P-4 | `last_change` per Read-Modify-Write (Race). Viele Methoden rufen `updateLastChange` **zweimal** auf (im `try` und danach) | z. B. `SqlHelper.java:651/656, 766/771, 832/837, 851/856` | Belegt |
| P-5 | Der Sync lädt bei jeder Änderung alle 42 Länder einzeln (≥ 84 Queries plus Rückschreibungen, siehe M-4) | `MainApp.java:742–745` | Belegt |
| P-6 | Der Chat lädt alle 500 ms die komplette Historie und baut die UI komplett neu auf | `ChatInterface.java:235–282` | Belegt |
| P-7 | `getCardValue` liest die Spalte `card_id` statt `value` und gibt damit die ID zurück. Derzeit wirkungslos, weil Karten ungenutzt sind | `SqlHelper.java:535` | Belegt |
| P-8 | `updatePlayerOrder` setzt den String ohne Anführungszeichen ein, das SQL ist bei nicht-numerischen Werten ungültig. Ebenfalls toter Code | `SqlHelper.java:897` | Belegt |
| P-9 | `createLobby` ermittelt die neue Lobby über `leader_id`, bei mehreren Lobbys desselben Spielers mehrdeutig. Toter Code | `SqlHelper.java:736` | Belegt |
| P-10 | `Lobby.getNextSlotId` prüft `> 6` statt `>= 6` (Off-by-one, durch `addPlayer` abgefangen) | `Lobby.java:134` | Belegt |

---

## 11. Konsequenzen für den Rework

### 11.1 Übernehmen

- **Kartenmodell** (Länder, Kontinente, Boni, SVG-Pfade, Label-Positionen, Seewege) aus `classic-map.legacy.json` (Geometrie seit E-39 entfernt), mit Korrektur der zwei einseitigen Kanten
- **Missionen, Kartenwerte und Farben** als Daten
- **Kampfmechanik** R-07/R-08 (Standard, belegt)
- **UI-Grundaufbau** (Screens, Inventar, Phasen-Buttons, Kampf-Overlay) und die gelisteten Grafiken und Sounds (Lizenzstatus siehe `ASSET_INVENTORY.md`)
- **Startkontingent-Tabelle** aus R-03, **ohne** den Testwert

### 11.2 Nicht übernehmen

- Direktzugriff der Clients auf die DB, Polling über `last_change`, Zugangsdaten, JDBC-JAR
- Vererbung Domäne → UI, Booleans als Phasenmodell
- Defender-Eingabe beim Angreifer
- Toter Code (T-7)

### 11.3 Ersetzen durch

| Altes Muster | Neues Muster |
|---|---|
| Client-seitige Regeln und DB-Direktzugriff | Server-autoritative .NET-Engine, Clients senden nur Aktionen |
| `last_change`-Polling | SignalR-Push mit Versionsnummer pro Spielzustand |
| `Math.random` | Injizierbarer, seedbarer Zufallsgenerator, nur serverseitig |
| Active-Record-Objekte | Unveränderlicher Spielzustand plus Aktions- und Ereignismodell |

---

## 12. Offene Entscheidungen für den Projektinhaber

Laut Projektauftrag sind wesentliche Regeländerungen freigabepflichtig. Die folgenden Punkte blockieren Phase 2 **nicht**, wohl aber `GAME_RULES.md`:

| # | Frage | Optionen | Empfehlung |
|---|---|---|---|
| E-1 | Welches Regelwerk gilt als „vorhandenes Regelwerk“? | (a) exakt Ist-Stand inkl. Fehlern, (b) Ist-Stand plus beabsichtigte Regeln aus den Daten, ergänzt um Risiko-Classic-Standards | **(b)**. (a) wäre ein nicht spielbares Spiel ohne Ende. Abweichungen vom Ist-Stand stehen einzeln in `GAME_RULES.md` |
| E-2 | Verstärkung | Konstant 9 (Ist) vs. max(3, Länder/3) + Kontinentboni (Standard) | Standard |
| E-3 | Truppenbewegung am Zugende | Beliebig viele Einzelschritte (Ist) vs. ein Zug über verbundene eigene Länder (Classic) | Classic, als Regeloption konfigurierbar |
| E-4 | Karten | Ohne Joker (Daten) vs. mit 2 Jokern (Classic); Tauschwerte fehlen | Daten beibehalten (ohne Joker), Tauschwerte nach Classic, als ADR festhalten |
| E-5 | Zwei-Spieler-Partien | Ist: 2 Spieler à 40 ohne Neutrale | Ist-Stand beibehalten, Neutrale später als Option |
| E-6 | Verteidigerwürfel | Manuelle Wahl 1–2 (Ist) vs. automatisch Maximum | Automatisch maximal mit Option für manuelle Wahl; sonst blockiert jeder Angriff online auf eine Eingabe des Verteidigers |
| E-7 | Asymmetrische Nachbarschaften | Übernehmen vs. korrigieren | Korrigieren (Datenfehler) |
| E-8 | Name/Branding | „CONQUER“ (Legacy-Logo) vs. „Risiko“ | „CONQUER“ oder neutraler Arbeitstitel; „Risiko“ ist eine Marke von Hasbro. Lizenzfrage, nicht technisch |
