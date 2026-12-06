# Feature-Katalog

> Jede Legacy-Funktion `L-xx` (`LEGACY_ANALYSIS.md` §3) ist einem Feature `F-xx` zugeordnet.
> **Legacy-Status:** OK · TEIL · DEFEKT · FEHLT · TOT (wie in der Analyse).
> **Neu-Status:** `GEPLANT` · `IN ARBEIT` · `FERTIG` · `VERWORFEN` (mit Begründung).
> **Meilenstein:** M1 Hotseat spielbar (Classic inkl. Karten) · M2 Missionen/Regeloptionen · M3 KI · M4 Online · M5 Reconnect/Wiederaufnahme · M6 Politur · nach M6: Schritte 14.x (ROADMAP).
> Der Status wird in jedem PR aktualisiert, der ein Feature berührt.

## 1. Übernommene Legacy-Funktionen

| F | L | Funktion | Legacy | Neu | MS | Anmerkung |
|---|---|---|---|---|---|---|
| F-01 | L-01 | Titelbildschirm mit Logo-Animation, Menü | OK | FERTIG | M6 | Buttons: Neue Partie, Beitreten, Regeln, Credits; Titel auf `/` mit Menü (Neue Partie, Online spielen, Spielregeln, Credits), eingeblendetem Schriftzug (ohne bei reduzierter Bewegung) und den eigenen Partien; Setup auf `/new` (13.1) |
| F-02 | L-02 | Tutorial/Regeln | OK | FERTIG | M6 | Eigene Regelseite aus `GAME_RULES.md` statt Hasbro-PDF (S-6); Seite `/rules`, eigene Kurzfassung mit Inhaltsverzeichnis und Tabellen (13.1) |
| F-03 | L-03 | Lobby erstellen | OK | FERTIG | M4 | Server-Lobby, Einladungscode; Server: `CreateLobby`, Einladungscode (ADR-0006); UI: „Online spielen“ → „Lobby anlegen“, Code in der Lobby-Ansicht (11.2) |
| F-04 | L-04 | Lobby-Liste | TEIL | FERTIG | M4 | Nur offene Lobbys, Live-Aktualisierung; Server: `ListLobbies` (öffentlich, offen, nicht voll); UI: Liste offener Lobbys, alle 5 s aktualisiert (11.2) |
| F-05 | L-05 | Lobby beitreten | TEIL | FERTIG | M4 | Prüfung auf laufende Partie und volle Lobby; Server: Beitritt per Code, Prüfung auf Start und volle Lobby; UI: Beitritt per Code oder aus der Liste (11.2) |
| F-06 | L-06 | Spielername (max. 15 Zeichen) | TEIL | FERTIG | M1 | Setup-Formular mit Prüfung (7.8a); Serverseitig validiert, kein Injection-Risiko; Namen max. 15 Zeichen serverseitig geprüft (7.7a); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-07 | L-07 | Spielerfarbe (6, eindeutig) | TEIL | FERTIG | M1 | Farbwahl im Setup (7.8a); Eindeutigkeit prüft die Engine beim Aufbau (7.1); atomar serverseitig, zusätzlich Muster/Symbol je Spieler (Barrierefreiheit); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-08 | L-08 | Spieler entfernen | DEFEKT | FERTIG | M4 | Nur Lobby-Leiter, nur vor Spielstart; Server: nur Leiter, nur vor dem Start; UI: „Entfernen“ nur für die Leitung (11.2) |
| F-09 | L-09 | Lobby verlassen | DEFEKT | FERTIG | M4 | Sauberes Verlassen, Leiterwechsel; Server: Verlassen mit Leiterwechsel, leere Lobby wird aufgelöst; UI: „Lobby verlassen“ (11.2) |
| F-10 | L-10 | Chat (Lobby, Partie) | TEIL | FERTIG | M4 | SignalR, Längenlimit, Rate-Limit, nur neue Nachrichten; umgesetzt (11.3): Lobby und Online-Partie, 200 Zeichen, 5 Nachrichten je 10 s und Sitz, kein Verlauf, Text statt Markup |
| F-11 | L-11 | Gemeinsamer Spielstart | TEIL | FERTIG | M1/M4 | Leiter startet; der Server lässt den Start nur zu, wenn alle bereit sind und ≥ 2 Sitze besetzt sind, und erzeugt die Aufstellung; Server: Start nur durch den Leiter, alle Menschen bereit, ≥ 2 Sitze; UI: „Bereit“, Start nur für die Leitung, danach Wechsel in die Partie (11.2); E2E mit zwei Browsern |
| F-12 | L-12 | Länderverteilung | OK | FERTIG | M1 | GR-G-02, GR-G-03; Engine fertig (Schritt 7.1), Anzeige in der Partie (7.8b/c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-13 | L-13 | Startkontingent | DEFEKT | FERTIG | M1 | GR-G-04, GR-G-06; Engine fertig (Schritt 7.1), Anzeige in der Partie (7.8b/c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-14 | L-14 | Initiale Setzrunde | TEIL | FERTIG | M1 | GR-G-05; Engine fertig (Schritt 7.2), UI (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-15 | L-15 | Verstärkung pro Zug | DEFEKT | FERTIG | M1 | GR-V-01, GR-V-04; Engine fertig (Schritt 7.2), Kartentausch GR-V-03 mit 7.6, UI (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-16 | L-16 | Kontinentbonus | FEHLT | FERTIG | M1 | GR-V-02; Engine fertig (Schritt 7.2), UI (7.8c); im E2E-Test über den Hub (Bot) durchlaufen, UI per Komponententest (7.9) |
| F-17 | L-17 | Phasensteuerung | TEIL | FERTIG | M1 | Zustandsmaschine; Setzrunde → Verstärken → Angreifen ⇄ Nachrücken → Bewegen → Zugende → Spielende umgesetzt (7.2–7.5); Engine fertig; im E2E-Test der ganzen Partie geprüft (7.9) |
| F-18 | L-18 | Angriff auf Nachbarland | OK | FERTIG | M1 | GR-A-01, GR-A-05; Engine fertig (7.3), UI (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-19 | L-19 | Würfelkampf | OK | FERTIG | M1 | GR-A-02 … GR-A-04, seedbar (AB-15); Engine fertig (7.3), Würfelanzeige je Runde (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-20 | L-20 | Angriffs-/Verteidigungsstärke wählen | TEIL | FERTIG | M1 | Angreifer wählt Würfel je Runde, Verteidiger über Strategie der Engine (E-6, AB-08); Engine fertig (7.3), Würfel-Stepper (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-21 | L-21 | Eroberung und Nachrücken | TEIL | FERTIG | M1 | GR-A-06, freie Wahl ab Mindestzahl (AB-09); Engine fertig (7.3), Nachrück-Stepper (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-22 | L-22 | Truppenbewegung | TEIL | FERTIG | M1 | GR-B-01 … GR-B-03: verbundene Kette eigener Länder (E-3, AB-11); Engine fertig (7.4), UI mit Hervorhebung verbundener Ziele (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-23 | L-23 | Spielerwechsel | TEIL | FERTIG | M1 | Zugwechsel reihum, Ausgeschiedene übersprungen; Engine fertig (7.4/7.5), Übergabebildschirm (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-24 | L-24 | Karten ziehen und tauschen | FEHLT | FERTIG | M1 | `GAME_RULES.md` §6, steigende Werte (E-4, AB-10); Engine fertig (7.6), Hand und Tausch in der Partie (7.8c); im E2E-Test über den Hub (Bot) durchlaufen, UI per Komponententest (7.9); Optionen feste Tauschwerte und Joker in der Engine (8.3), im Setup wählbar (8.4) |
| F-25 | L-25 | Missionen | FEHLT | FERTIG | M2 | GR-S-03 … GR-S-10; Weltherrschaft gewinnt zusätzlich, Aufdecken bei Spielende (E-11); Mission 9 nicht bei 2 Spielern (E-16); Engine (8.2), Setup, Missions-Panel und E2E (8.4) |
| F-26 | L-26 | Siegbedingung | FEHLT | FERTIG | M1 | Missionen als Standard seit E-42 (vorher Weltherrschaft, E-1), Engine fertig (7.5); Sieger-Anzeige (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-27 | L-27 | Ausscheiden | FEHLT | FERTIG | M1 | GR-S-01, Kartenübergabe GR-K-05; Engine fertig (7.5/7.6); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-28 | L-28 | Online-Synchronisierung | DEFEKT | FERTIG | M1/M4 | SignalR + Versionen (ADR-0002); M1 nutzt bereits denselben Hub; Versionen, Idempotenz, ein Schreiber, gefilterte Sichten (7.7a), SignalR-Hub mit Sicht je Verbindung (7.7b); getrennte Geräte über die Lobby (11.2, #48); Wiederverbinden ohne Neuladen (12.2, #52); Ausgangswarteschlange je Verbindung (Issue #60) |
| F-29 | L-29 | Hover-Info, Nachbarn hervorheben | OK (nur Host) | FERTIG | M1 | Auch per Tastaturfokus; Fokus/Hover-Infozeile und Pfeiltasten-Navigation zwischen Nachbarn (7.8b); Hervorhebung gültiger Quellen und Ziele (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-30 | L-30 | Einheitenanzeige, Seewege | OK | FERTIG | M1 | Daten fertig (`map.json`: Label-Positionen, 17 Seewege), Darstellung folgt; Karte zeigt Einheiten-Abzeichen mit Spielersymbol und 17 Seewege (7.8b); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-31 | L-31 | Kampf-Animation | OK | FERTIG | M1 | Zeitbasiert, überspringbar, `prefers-reduced-motion`; Würfelergebnis je Runde ohne Animation (7.8c); Rollphase der Würfel mit „Überspringen“ (10.4), Treffer- und Eroberungseffekte auf der Karte (10.2); entfällt bei reduzierter Bewegung, auch per Einstellung (13.2, 13.3) |
| F-32 | L-32 | Bildschirmübergänge | OK | FERTIG | M6 | CSS/Angular Animations; Überblenden zwischen den Seiten per View Transitions (`withViewTransitions`), nicht beim ersten Laden, übersprungen bei reduzierter Bewegung (System oder Einstellung); Browser ohne die API wechseln ohne Übergang (13.3) |
| F-33 | L-33 | Musik und Klänge | OK | FERTIG | M6 | Erst nach Nutzerinteraktion (Autoplay-Regeln); Menü- und Spielmusik (CC BY 4.0, A-32/A-22) per Skript mit Hash-Prüfung aus `assets/legacy/audio` in den Build kopiert, Klick-Klang per Web Audio statt Legacy-WAV (Lizenz ungeklärt) (13.2) |
| F-34 | L-34 | Mediaplayer (Play/Stop, Lautstärke) | OK | FERTIG | M6 | Einstellung gespeichert; Knopf „Musik an/aus“ unten links auf jeder Seite, Lautstärke in den Einstellungen (13.2) |
| F-35 | L-35 | Skalierung | OK | FERTIG | M1 | Responsive SVG, Partie unterstützt ab 1024 px Breite (NF-09); SVG mit viewBox skaliert mit der Fensterbreite (7.8b); unter 1200 px Karte über volle Breite, Leisten darunter; bei 1024 × 768 ohne waagrechtes Scrollen manuell geprüft (Chromium, 30.11.2026) |
| F-36 | L-36 | Einstellungen | FEHLT | FERTIG | M6 | Audio, Animationen, Sprache; Seite `/settings`: Musik, Klänge, Lautstärke, Animationen (System/reduziert), Darstellung (System/hell/dunkel, F-65), gespeichert im `localStorage`; Sprache nur Deutsch (13.2) |
| F-37 | L-37 | Persistenz/Wiederaufnahme | FEHLT | FERTIG | M5 | Snapshot in SQLite; Startseite listet die eigenen Partien dieses Geräts (höchstens 20) mit „Fortsetzen“ und „Vergessen“ (12.2) |
| F-38 | L-38 | DB-Reset/Stammdatenimport | OK | VERWORFEN | – | Ersetzt durch `map.json` + Skript und EF-Migrationen (Legacy-Befund D-5) |

## 2. Neue Features

| F | Funktion | Neu | MS | Anmerkung |
|---|---|---|---|---|
| F-50 | Hotseat-Partie (mehrere Sitze an einem Gerät) | FERTIG | M1 | Über denselben Server-Core; alle Sitze an einem Gerät, Übergabebildschirm verdeckt die Karten (7.8c), E2E-Test mit 7.9; im E2E-Test der ganzen Partie geprüft (7.9) |
| F-51 | Einfache KI (`AI.md`) | FERTIG | M3 | Deterministisch bei festem Seed; KI-Kern (9.1), Ausführung auf dem Server mit Pause und leichter Missionskenntnis (9.2, E-17 … E-19), Auswahl im Setup und Anzeige (9.3, E-20); im E2E-Test gegen zwei KI-Sitze geprüft |
| F-52 | Online-Partie mit getrennten Geräten | FERTIG | M4 | Lobby, Einladungscode; Lobby (11.1, 11.2), je Gerät ein Sitz, ohne Übergabe; E2E mit zwei Browsern |
| F-53 | Reconnect nach Verbindungsabbruch | FERTIG | M5 | Sitzungstoken; nach aufgegebenem SignalR-Reconnect neue Versuche nach 2/5/10/20/30 s und Knopf „Jetzt neu verbinden“, ohne Neuladen (12.2) |
| F-54 | Wiederaufnahme nach Serverneustart | FERTIG | M5 | Snapshot + Ereignisse; Wiederaufnahme aus der Persistenz (7.7a), SQLite-Snapshot und Neustart-Test (7.7b); Client verbindet sich nach dem Neustart selbst wieder (12.2) |
| F-55 | Sitzübernahme durch KI bei Abwesenheit | FERTIG | M5 | Zeitlimit konfigurierbar; umgesetzt (12.1): `Conquer:AbsentTurnSeconds` (Standard 90, 0 = aus), nur wenn andere verbunden sind, Hinweis an alle, Rückkehr beendet die Vertretung sofort |
| F-56 | Credits-Screen (Pflicht für CC-BY-Musik) | FERTIG | M6 | Spätestens mit dem PR, der Musik einbindet (F-33). Texte stehen in `assets/legacy/CREDITS.md`; Seite `/credits` mit Musik (CC BY 4.0), Schriften (OFL), Herkunft und Markenhinweis (13.1) |
| F-57 | Barrierefreiheit: Tastatursteuerung der Karte, Screenreader-Texte, Kontrast, nicht nur Farbe | FERTIG | M1 (Basis) / M6 | `UI_DESIGN.md` §4; Karte: ein Tab-Stopp, Pfeiltasten, Enter, zugängliche Namen, Muster und Symbole zusätzlich zur Farbe (7.8b); Fokus dunkel–hell–dunkel, Ringe am Abzeichen, Stepper statt freier Eingabe, Ansagen per Live-Region (7.8c); automatische Prüfung im E2E (13.4): je Seite eine h1 und ein `main`, alle Bedienelemente mit zugänglichem Namen (Accessibility-Baum von Chromium), Textkontrast AA, Titel und Karte per Tastatur; Übergabe- und Ergebnisdialog im Hotseat-Test; Partie mit Seitenüberschrift; axe-core mit WCAG-2.2-AA-Regeln in allen Prüfungen (14.3, E-27) |
| F-58 | Regeloptionen je Partie (Bewegung, Kartenwerte, Joker, Neutrale, Verteidigung, Modus) | FERTIG | M2/M3 | Siegbedingung, feste Tauschwerte, Joker (8.4), neutrale Armee bei 2 Spielern (9.4, E-21); Bewegungsregeln Nachbarland und Legacy-Einzelschritte (14.1, E-3); manuelle Verteidigung online mit 30 s Zeitlimit (14.4, E-28) |
| F-59 | Aktionsprotokoll (Ereignisliste) in der Partie | FERTIG | M1 | Ersetzt fehlendes Feedback; deutsches Protokoll und Live-Region für Screenreader (7.8c); im E2E-Test der ganzen Partie geprüft (7.9) |
| F-60 | Zug-Timer (online, optional) | FERTIG | nach M6 (14.6) | E-33, GR-S-14; Lobby-Option aus/2/5/10 Minuten, Restzeit in der Kopfzeile; #77, #78 |
| F-61 | Gestaltung „Seekarte“ (Entwurf A) für Partie, Kampf, Setup, Übergabe und Ergebnis | FERTIG | M6 | E-22, `docs/design/UI_ALTERNATIVEN.md`; Schritte 10.1 … 10.5; Grundlage mit Variablen, Schriften und Farben (10.1); Karte mit Kartennetz, Kompassrose, Küstensaum, Kontinentnamen, Dimmen, Kurslinie und Effekten aus Ereignissen (10.2); Partie-Layout mit Kopf und Phasenleiste, Bestand, Mission, Hand als Karteikarten, Spielerliste, Protokoll und Landinfo (10.3); Kampfansicht mit Würfeln, Rollphase und Nachrück-Regler, Ansage bei Phasen- und Zugwechsel (10.4); Setup mit Titelfeld, deckende Übergabe, Ergebnisdialog, UI_DESIGN nachgezogen (10.5) |
| F-62 | Kontinent-Übersicht im Bestand (Besitz und Bonus je Kontinent) | FERTIG | M6 | E-22; reine Anzeige aus der Sitzsicht (`inventoryOf`), Schritt 10.3 |
| F-63 | Pause in Online-Partien (Dauer wählbar, vorzeitig nur mit allen, danach jeder) | FERTIG | nach M6 (14.5) | E-32, GR-P-01 … GR-P-06, Schritt 14.5; #70–#73 |
| F-64 | Eigene Karte, wählbar „Modern“ oder „Antike“ (Setup und Lobby) | FERTIG | nach M6 | E-34, ADR-0009, `MAP_DATA.md` §5; vom Projektinhaber freigegeben und gemergt (#84, 05.12.2026) |
| F-65 | Dunkles Design (Hell/Dunkel/wie im System) | FERTIG | nach M6 | E-35; Einstellung „Darstellung“ auf `/settings`, `data-theme="dark"` am Wurzelelement, nur Variablen in `styles.scss` |
| F-66 | 3D-Würfel in der Kampfansicht (W6, nur per Knopf) | FERTIG | nach M6 | E-36, ADR-0010; three.js + cannon-es im eigenen Chunk, Wurf vorab simuliert, Augenzahl vom Server; Fallback 2D bei reduzierter Bewegung oder ohne WebGL2 |
| F-67 | Würfelfarbe und -muster je Spieler | FERTIG | nach M6 | E-38; Auswahl im Setup und in der Lobby (13 Farben, Muster Einfarbig/Streifen/Punkte/Kreuze/Gitter/Wellen/Marmor/Metall), Standard Spielerfarbe mit Kartenmuster; Server prüft und speichert je Sitz, alle sehen dieselben Würfel; 3D-Texturen 512 px (schärfer) |
| F-68 | Fortschritt der eigenen Mission, Hinweise zu Missionen und Karten | FERTIG | nach M6 | Engine `MissionRules.Progress` (Teilziele wie `IsFulfilled`), Sicht `missionProgress` nur für den eigenen Sitz; Spielseite mit Balken je Teilziel; Hinweis bei Partien ohne Missionen und bei leerer Hand (Karten gibt es am Zugende nach einer Eroberung, GR-A-07) |
| F-69 | Kartenstil der Menüs (Modern/Antike) | FERTIG | nach M6 | E-43; Einstellung „Karte“, Titelbild und Menüs im Stil der gewählten Karte, Setup und Lobby zeigen live die dort gewählte Karte |
| F-70 | Kartenmuster je Spieler | FERTIG | nach M6 | E-44; Auswahl im Setup und in der Lobby, Muster mehrfach erlaubt, Farben eindeutig; Legende, Karte und Standardwürfel folgen dem gewählten Muster |
| F-71 | Mission ab der Startaufstellung, Sieg bei fremder Eliminierung | FERTIG | nach M6 | E-45; Hotseat mit einmaliger Übergabe je Sitz in der Startaufstellung |
| F-72 | Startaufstellung in größeren Schritten | FERTIG | nach M6 | E-46; Option 1 (Regel), 3, 5 oder alle Einheiten je Schritt |
| F-73 | Zurück zum Angriff | FERTIG | nach M6 | E-47; Knopf in der Bewegungsphase, solange nichts bewegt wurde |
| F-74 | Theme-Schalter in der Partie | FERTIG | nach M6 | E-49; Knopf „Dunkel an/aus“ in der Kopfzeile, nur Modern |
| F-75 | Gezogene Karte anzeigen | FERTIG | nach M6 | E-49; Knopf „Zug beenden und Karte ziehen“ nach Eroberung, Dialog mit der Karte (nicht bei mehreren Menschen am selben Gerät) |
| F-76 | Verteidigerwahl am gemeinsamen Gerät | FERTIG | nach M6 | E-50; GR-A-08 auch im Hotseat, gegen KI und Menschen |
| F-77 | Würfel fremder Kämpfe sichtbar | FERTIG | nach M6 | E-50, E-53; Kampfansicht im Zuschaumodus mit 3D-Würfeln, schließt 6 s nach dem letzten Wurf; KI pausiert im Kampf 3 s je Aktion; E-55: Ergebnis vor dem nächsten Verteidigerdialog 4,5 s sichtbar, Verteidiger im Protokoll; Zuschauansicht meldet die Eroberung |
| F-78 | Startaufstellung auf mehrere Länder verteilen, KI setzt verteilt und sichtbar | FERTIG | nach M6 | E-54 |
| F-79 | Angriffspfeil über den Kartenrand | FERTIG | nach M6 | E-56 |
