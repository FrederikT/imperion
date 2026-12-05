# Offene und getroffene Produktentscheidungen

> Herkunft: `HANDOFF.md` §5 und `docs/analysis/LEGACY_ANALYSIS.md` §12.
> **Status-Werte:** `ENTSCHIEDEN` (vom Projektinhaber bestätigt) · `VORSCHLAG` (begründete Standardentscheidung als
> Arbeitsgrundlage) · `OFFEN` (blockiert einen Schritt, Antwort nötig).
>
> **Quelle der Entscheidungen E-1 … E-9:** Vorgabe des Projektinhabers vom 14.11.2026, unverändert abgelegt unter
> [`decisions/2026-11-14-E1-E9-UMSETZUNG.md`](decisions/2026-11-14-E1-E9-UMSETZUNG.md). Bei Abweichungen gilt diese Datei, außer für den Namen (E-8):
> dafür gilt die spätere Antwort unten.
> **Quelle von E-10 … E-16 und dem Namen (E-8):** Antworten des Projektinhabers vom 14.11.2026 (E-8, E-10 … E-13) und
> 15.11.2026 (E-14 … E-16, Nachtrag), abgelegt unter
> [`decisions/2026-11-14-M2-ENTSCHEIDUNGEN.md`](decisions/2026-11-14-M2-ENTSCHEIDUNGEN.md).
> **Quelle von E-17 … E-21:** Antworten des Projektinhabers vom 15.11.2026 (E-17 … E-20) und 16.11.2026 (E-21,
> Nachtrag), abgelegt unter
> [`decisions/2026-11-15-M3-ENTSCHEIDUNGEN.md`](decisions/2026-11-15-M3-ENTSCHEIDUNGEN.md).
> **Quelle von E-22:** Antwort des Projektinhabers vom 20.11.2026 auf die Frage, welcher der drei Entwürfe aus
> [`docs/design/UI_ALTERNATIVEN.md`](../design/UI_ALTERNATIVEN.md) umgesetzt wird, wörtlich: „A · Seekarte“.
>
> **Quelle von E-23 … E-33:** Antworten des Projektinhabers vom 30.11.2026, 01.12.2026 und 04.12.2026, abgelegt unter
> [`decisions/2026-11-30-ENTSCHEIDUNGEN.md`](decisions/2026-11-30-ENTSCHEIDUNGEN.md) und
> [`decisions/2026-12-01-ENTSCHEIDUNGEN.md`](decisions/2026-12-01-ENTSCHEIDUNGEN.md).
>
> Regeloptionen sind im `RuleSet` der Engine konfigurierbar, sodass eine spätere Änderung einer
> Entscheidung keinen Umbau erfordert (`ARCHITECTURE.md` §2.1, `GAME_MODES.md`).

| # | Thema | Status | Entscheidung | Umsetzung |
|---|---|---|---|---|
| E-1 | Regelwerk | **ENTSCHIEDEN** (13./14.11.2026) | Legacy-Regeln sind Referenz, aber ohne deren Fehler und Lücken. Fehlendes nach klassischem Risiko ergänzen (Verstärkung, Kontinentboni, Karten, Siegbedingung, vollständige Phasen). Ziel zuerst: **vollständig spielbarer Classic-Modus mit Weltherrschaft**. Missionsdaten bleiben für einen späteren Missionsmodus erhalten. Abweichungen zu Legacy (`GAME_RULES.md` §9) und Classic (§10) dokumentieren | M1 (Schritte 7.1 … 7.9), Missionsmodus M2 |
| E-2 | Verstärkung | **ENTSCHIEDEN** (14.11.2026) | `max(3, ⌊eigene Länder / 3⌋)` + Kontinentboni aus den Stammdaten (5/2/5/3/7/2, geprüft durch MD-2) | Schritt 7.2 (GR-V-01, GR-V-02) |
| E-3 | Truppenbewegung | **ENTSCHIEDEN** (14.11.2026) | Eine freiwillige Bewegung am Zugende zwischen zwei eigenen Ländern über eine **durchgehend verbundene Kette eigener Länder**; im Ausgangsland bleibt mindestens 1 Einheit. Weitere Varianten über austauschbare Bewegungsregel; „Nachbarland“ und Legacy-Einzelschritte seit 14.1 wählbar (E-29) | Schritt 7.4, 14.1 (GR-B-01 … GR-B-03) |
| E-4 | Karten | **ENTSCHIEDEN** (14.11.2026) | Zunächst ohne Joker (fehlen in den Daten). Klassische Kombinationen, **partieweit steigende Tauschwerte 4, 6, 8, 10, 12, 15, danach jeweils +5**. Karte bei Eroberung, Tauschpflicht bei zu vielen Karten, +2 für ein eigenes Land einer getauschten Karte (klassisch vorgesehen). Joker später ohne Umbau ergänzbar | Schritt 7.6 (GR-K-01 … GR-K-05, GR-V-03, GR-A-07) |
| E-5 | 2 Spieler | **ENTSCHIEDEN** (14.11.2026) | Legacy-Variante: 40 Starteinheiten je Spieler, keine neutrale Armee; bewusst als Abweichung vom Classic dokumentiert (KL-03). Architektur erlaubt später eine Zwei-Spieler-Regel mit neutraler Armee | Schritt 7.1 (GR-G-04, GR-G-06) |
| E-6 | Verteidigerwürfel | **ENTSCHIEDEN** (14.11.2026) | Standard: automatisch die maximal erlaubte Zahl, `min(2, Einheiten)`. Entscheidet die Engine über die Verteidigungsstrategie, **nie der angreifende Client**. Strategie erweiterbar (manuelle Wahl, KI-Strategien) | Schritt 7.3 (GR-A-03, ADR-0005) |
| E-7 | Einseitige Nachbarschaften | **ENTSCHIEDEN** (14.11.2026) | Mittelamerika ↔ Venezuela und Ukraine ↔ Skandinavien korrigieren. Alle Verbindungen per Test auf Konsistenz, Vollständigkeit und Bidirektionalität prüfen | Schritt 6 (umgesetzt), Referenztest aller 83 Kanten |
| E-8 | Name/Branding | **ABGELÖST durch E-37** (14.11.2026, Name geändert) | Name des Spiels: **„Risiko - die bib Version“**. Repo `conquer-rework` bleibt privat. Technische Bezeichner (`Conquer.*`, Repo-Name, Konfigurationsschlüssel `Conquer:*`) bleiben unverändert. Offizielle Risiko-Marken, Logos und geschütztes Branding nicht ungeprüft veröffentlichen; da der Name die Marke „Risiko“ (Hasbro) enthält, braucht jede Veröffentlichung vorher eine markenrechtliche Prüfung (NF-16) | Anzeigename im Frontend (Schritt 8.1), README, NF-16 |
| E-9 | Assets | **ENTSCHIEDEN** (14.11.2026) | Vorhandene Assets möglichst vollständig erhalten. Manifest mit Herkunft, Lizenzstatus und Verwendungszweck. Ungeklärte Rechte bleiben markiert und werden nicht ungeprüft veröffentlicht. Keine Zugangsdaten/Secrets. Grafiken und SVG-Daten sind visuelle Grundlage, **nicht fest an die Engine gekoppelt** | Asset-PR (alle Ressourcen + relevante Historie), Engine liest nur `logic` (ADR-0003) |
| E-10 | Umfang M2 | **ENTSCHIEDEN** (14.11.2026) | M2 umfasst **Missionen, Joker und feste Tauschwerte**. Neutrale Armee bei 2 Spielern folgt **nach M3**, manuelle Verteidigerwahl **nach M4** (online) | M2 (Schritte 8.2 … 8.4) |
| E-11 | Missionen | **ENTSCHIEDEN** (14.11.2026) | Im Missionsmodus gewinnt **auch die Weltherrschaft**. Bei Spielende werden **alle Missionen aufgedeckt** (Protokoll, Sieger-Anzeige). Im Hotseat erscheint die eigene Mission erst **nach der Übergabe**, wie die Handkarten | GR-S-03, GR-S-08 … GR-S-10 |
| E-12 | Regeloptionen im Setup | **ENTSCHIEDEN** (14.11.2026; Standard-Siegbedingung seit E-42 Missionen) | Wählbar: **Siegbedingung, Kartenwerte, Joker**; Standard: Missionen (seit E-42, vorher Weltherrschaft), steigend, ohne Joker. Übrige Optionen bleiben fest, bis sie implementiert sind | Schritt 8.4 |
| E-13 | KI-Auswahl | **ENTSCHIEDEN** (14.11.2026), mit M3 durch E-20 abgelöst | Auswahl „KI“ im Setup **ausblenden, bis die KI kommt (M3)** | Schritt 8.1 |
| E-14 | Joker-Details | **ENTSCHIEDEN** (15.11.2026) | 2 Joker zusätzlich (44 Karten). Ein Joker ersetzt jedes Symbol; jede Dreierkombination mit mindestens einem Joker ist tauschbar. Bei festen Werten zählt der höchste mögliche Wert. Joker zählen nicht für den +2-Bonus | GR-K-06, GR-K-07 |
| E-15 | Missionsvergabe | **ENTSCHIEDEN** (15.11.2026) | Jeder Spieler erhält beim Aufbau zufällig (Seed) eine andere der 15 Missionen. Geprüft wird nach jeder angenommenen Aktion die Mission des aktiven Spielers und zu Beginn jedes Zuges die Mission des neuen aktiven Spielers (z. B. Ersatzauftrag nach fremder Eliminierung, GR-S-05); erst ab dem ersten Zug, nicht in der Setzrunde | GR-S-08 |
| E-16 | Mission 9 bei 2 Spielern | **ENTSCHIEDEN** (15.11.2026) | Bei 2 Spielern wird Mission 9 (18 Länder mit je 2 Einheiten) nicht vergeben: Mit 21 Ländern und 40 Einheiten je Spieler wäre sie nach der Setzrunde fast immer erfüllt | GR-S-08 |
| E-17 | KI-Ausführung | **ENTSCHIEDEN** (15.11.2026) | Der **Server** spielt KI-Sitze selbst, sobald sie am Zug sind (auch online in M4). Clients dürfen für KI-Sitze keine Aktionen senden | Schritt 9.2 |
| E-18 | KI-Tempo | **ENTSCHIEDEN** (15.11.2026) | Kurze, einstellbare **Pause auf dem Server** vor jeder KI-Aktion (Standard 0,4 s, Tests 0); alle Bildschirme sehen dasselbe Tempo. Ersetzt die frühere Vorgabe „Verzögerung nur im Frontend“ in AI.md | Schritt 9.2 |
| E-19 | KI und Missionen | **ENTSCHIEDEN** (15.11.2026) | Die einfache KI hat **leichte Missionskenntnis**: Sie bevorzugt Kontinente ihrer Mission und Länder ihrer Zielfarbe | Schritt 9.2 |
| E-20 | KI im Setup | **ENTSCHIEDEN** (15.11.2026) | Die Auswahl „KI“ kommt zurück (beendet E-13); **mindestens ein Sitz muss ein Mensch sein** | Schritt 9.2 (Server), 9.3 (Setup) |
| E-21 | Neutrale Armee | **ENTSCHIEDEN** (16.11.2026) | Bei 2 Spielern **wählbar** (Standard ohne, E-5): Länder auf drei Seiten verteilt, die Neutralen erhalten das Startkontingent sofort, ziehen und verstärken nie und verteidigen nur; eine Eroberung bringt wie sonst eine Karte. Umsetzungsdetails (Arbeitsgrundlage): 40 Einheiten gleichmäßig auf die 14 neutralen Länder, eigene graue Farbe außerhalb der sechs Spielerfarben, keine Mission „Farbe vernichten“ auf die Neutralen | GR-G-07, Schritt 9.4 |
| E-22 | Gestaltung der Oberfläche | **ENTSCHIEDEN** (20.11.2026) | Umgesetzt wird **Entwurf A „Seekarte“** aus `docs/design/UI_ALTERNATIVEN.md` mit den Mockups unter `docs/design/mockups/`. Auslegung als Arbeitsgrundlage (`VORSCHLAG`, aus dem gewählten Entwurf abgeleitet): seine Schriften Spectral und Barlow Semi Condensed statt Roboto (lokal eingebunden), seine Spielerfarben im Frontend, die Kontinent-Übersicht im Bestand, Neutral-Grau `#A3ABB0` statt `#999999`; kein Ton | Schritte 10.1 … 10.5 |
| E-23 | Urheberrecht und Legacy-Code | **ENTSCHIEDEN** (30.11., präzisiert 01.12.2026) | Inhalte (Regeln, Daten, Texte), Design und Grafiken des Legacy-Projekts dürfen verwendet werden; die Ersteller haben zugestimmt. **Legacy-Code wird nicht per Copy-paste übernommen**, weil seine Qualität gering ist (das war der Sinn der alten Regel „Kein Legacy-Code“). Bedenklich ist nur, was Rechte von Hasbro („Risiko“) berührt; diese sind **nicht geprüft**. Ergänzt E-9 | AGENTS.md §1.2/§1.7, ASSET_INVENTORY |
| E-24 | ADR-0006 | **ENTSCHIEDEN** (30.11.2026) | ADR-0006 (Lobby im Speicher, Mitgliedstoken werden Sitzungstoken) ist bestätigt | ADR-0006 |
| E-25 | Festhängender KI-Sitz | **ENTSCHIEDEN** (30.11.2026, Einzelheiten 01.12.2026) | Kommt ein KI-Sitz in seinem Zug nicht weiter, beendet der Server den Zug automatisch. Bei „kontinuierlichem Festhängen über mehr als 3 Runden“ gibt der Sitz auf. „Runde“ = ein eigener Zug des Sitzes, in der Startaufstellung jeder Setzschritt (01.12.2026); gezählt werden aufeinanderfolgende Züge mit Festhängen, beim 4. gibt der Sitz auf. Auslegung (bestätigt 01.12.2026): Vertretungen abwesender Menschen (F-55) behalten ihren eigenen Ablauf und geben nie auf | Schritt 14.2, GR-S-11 … GR-S-13 |
| E-26 | Mission 9 mit neutraler Armee | **ENTSCHIEDEN** (30.11.2026) | Wird nicht vergeben, wie bei 2 Spielern ohne Neutrale (E-16) | bereits umgesetzt (GR-S-08, `NeutralArmyTests`) |
| E-27 | axe-core | **ENTSCHIEDEN** (30.11.2026) | `@axe-core/playwright` darf als Testabhängigkeit in `e2e/` aufgenommen werden | Schritt 14.3 |
| E-28 | Manuelle Verteidigerwahl | **ENTSCHIEDEN** (30.11., ergänzt 01.12.2026) | In Online-Partien **immer**: Der Verteidiger wählt 1 oder 2 Würfel, Zeitlimit 30 s, danach automatisch das Maximum (E-6). Beide würfeln erst nach der Wahl. Auslegung (bestätigt 01.12.2026): Der Verteidiger sieht vorher, mit wie vielen Würfeln angegriffen wird (nicht das Ergebnis). Auch bei getrennter Verbindung läuft das volle Zeitlimit; nach einem Serverneustart beginnt es von vorn. Im Hotseat bleibt die Wahl automatisch. Auslegung (bestätigt 01.12.2026): ebenso automatisch für KI-, neutrale und aufgebende Sitze und bei nur 1 Einheit im Zielland (keine echte Wahl) | Schritt 14.4, GR-A-03, GR-A-08, ADR-0005 |
| E-29 | Mehrfaches Bewegen | **ENTSCHIEDEN** (01.12.2026) | „Dann sollte beides möglich sein und per Einstellung umschaltbar sein“: Alle Varianten bleiben per Einstellung wählbar (seit 14.1); GAME_RULES nennt mehrfaches Bewegen als Hausregel des Legacy-Projekts. Grundlage ist die Einschätzung aus KL-08, dass die Classic-Ausgaben nur eine Bewegung je Zug kennen (nicht gegen einen Originaltext geprüft) | GR-B-01, GR-B-03 |
| E-30 | Folgen einer Aufgabe | **ENTSCHIEDEN** (01.12.2026) | Länder und Einheiten bleiben als passive Armee stehen und können erobert werden; die Handkarten erhält, wer das letzte Land erobert (GR-K-05). Missionen „Farbe X vernichten“ auf die aufgebende Farbe bleiben Ziel. Ist nur noch ein Mensch übrig, gewinnt er sofort. Auslegung (bestätigt 01.12.2026): gemeint ist „nur noch ein Sitz aktiv“ (nicht ausgeschieden, nicht aufgegeben), geprüft nach einer Aufgabe, auch im Missionsmodus | GR-S-12, GR-S-13 |
| E-31 | Zwangszugende | **ENTSCHIEDEN** (01.12.2026) | Nicht gesetzte Einheiten werden beim Zwangszugende automatisch gesetzt. Auslegung (bestätigt 01.12.2026): reihum je 1 auf die eigenen Länder in ID-Reihenfolge; ein offener Kartentausch entfällt (Karten bleiben); ein offenes Nachrücken bleibt bei der Mindestzahl | GR-S-11 |
| E-32 | Pause in Online-Partien | **ENTSCHIEDEN** (01.12.2026) | Pause mit wählbarer Dauer **5, 15, 30 oder 60 Minuten**. Vor Ablauf geht es nur weiter, wenn **alle** zustimmen; nach Ablauf darf **jeder** weiterklicken (kein automatisches Weiter). Während der Pause ruhen Züge und alle Zeitlimits (Teil der Variante 1 aus dem Vorschlag des Agenten, die der Projektinhaber mit „Eins klingt sinnvoll.“ gewählt hat). Auslegung (bestätigt 01.12.2026): beantragen und zustimmen dürfen nur aktive Menschen; Beginn mit Zustimmung aller beim Antrag verbundenen aktiven Menschen (Anfrage verfällt nach 30 s, nach Ablehnung 5 min Sperre für denselben Spieler); „alle“ beim vorzeitigen Weiter = alle aktiven menschlichen Sitze, auch nicht verbundene; keine Obergrenze für Pausen; nach dem Weiter beginnen alle Fristen neu; Chat bleibt möglich; im Hotseat keine Pause | GR-P-01 … GR-P-06, ADR-0008, Schritt 14.5 |
| E-33 | Zug-Timer (F-60) | **ENTSCHIEDEN** (01.12.2026, Auslegung bestätigt 04.12.2026) | Lobby-Option für Online-Partien: Zeit je Zug **aus, 2, 5 oder 10 Minuten**; bei Ablauf endet der Zug automatisch. Auslegung (bestätigt): Kartentausch entfällt, die Karten bleiben, ohne Zähler und ohne Aufgabe; gilt auch je Setzschritt der Startaufstellung; während einer offenen Verteidigerwahl wird das Zugende aufgeschoben, bis sie entschieden ist; nach einem Serverneustart beginnt er von vorn; nur für Menschen; im Hotseat kein Timer. Abgeleitet aus E-32, nicht eigens gefragt: In einer Pause ruht er und beginnt danach von vorn. Bestätigt 04.12.2026 (Nachtrag 5 in `decisions/2026-12-01-ENTSCHEIDUNGEN.md`): Offene Verstärkungen werden wie beim Zwangszugende gesetzt (E-31). Bestätigt 04.12.2026 (Nachtrag 6): Auch in einem Setzschritt der Startaufstellung werden offene Einheiten gesetzt, und offenes Nachrücken bleibt bei der Mindestzahl | GR-S-14, ADR-0007, Schritt 14.6 |
| E-34 | Eigene Karte, Modern und Antike | **ENTSCHIEDEN** (04.12.2026, Einzelheiten teils `VORSCHLAG`) | Die Grenzen der Legacy-Karte sind vom Original übernommen und werden ersetzt. Entschieden: Arbeit auf eigenem Branch `feat/own-map`, **kein Merge nach `main` ohne Freigabe**; Karte in den Einstellungen umschaltbar zwischen **Modern** (Standard, so nah am Original wie möglich) und **Antike**; in Modern bleibt die Zahl der Gebiete je Kontinent gleich, Abweichungen nur in Antike; Grenzen sollen wie echte Grenzen aussehen; alle Seewege des Originals bleiben, neue dürfen dazukommen. Modern aus echten Staats- und Provinzgrenzen (Natural Earth, gemeinfrei) vom Projektinhaber freigegeben (04.12.2026). Antike bestätigt 04.12.2026 („Ja, 'n paar Anpassungen“): 8/5/8/6/11/4 Gebiete, Boni 5/3/5/3/7/2, Reiche verschiedener Epochen; auf Wunsch angepasst: Italia → Roma, Graecia → Byzantion mit Thrakien und Anatolien, Mesopotamien geteilt in Assyrien und Sumer (Baktrien geht in Persis auf), Anahuac → Azteken, Mayab → Maya, Xiongnu → Mongolen, Tawantinsuyu → Inka; Anzeigenamen präzisiert 05.12.2026: Aztekenreich, Maya-Staaten, Mongolisches Reich, Inkareich (deutsch statt lateinisch). `VORSCHLAG` (nicht eigens gefragt): die Zuordnung einzelner Staaten und Provinzen zu den Gebieten (`REGIONS`), Missionen und Missionstexte wie Modern, Seewege der Antike, ein eigener Farbstil für Antike später | `MAP_DATA.md` §1, §5, ADR-0009 |
| E-35 | Dunkles Design | **ENTSCHIEDEN** (05.12.2026) | Einstellung „Darstellung“ mit **Wie im System eingestellt** (Standard, `prefers-color-scheme`), **Hell**, **Dunkel**; gespeichert im `localStorage` wie die übrigen Einstellungen. Gilt für die Gestaltung „Seekarte“; Spielerfarben bleiben gleich. Farbwerte des dunklen Designs: `VORSCHLAG` | F-65, UI_DESIGN §4 |
| E-36 | 3D-Würfel im Kampf | **ENTSCHIEDEN** (05.12.2026) | Realistische 3D-Würfel ähnlich „Dice So Nice“ (Foundry): nur W6, Wurf ausschließlich per Knopf „Würfeln“, nicht verschiebbar; Umsetzung „three.js mit Physik“ vom Projektinhaber gewählt. Abgeleitet, nicht eigens gefragt: Das Ergebnis bestimmt weiter der Server; bei reduzierter Bewegung oder ohne WebGL bleiben die 2D-Würfel | F-66, ADR-0010 |
| E-37 | Neuer Name „Imperion“ | **ENTSCHIEDEN** (05.12.2026) | Das Spiel heißt **„Imperion“** und ersetzt „Risiko - die bib Version“ (E-8). Grund: keine fremde Marke im Namen, eigene Identität passend zu Reichen und Antike-Karte. Hinweis des Agenten vor der Wahl: Ein Browser-Strategiespiel „Imperion“ (Travian Games, 2009) existiert; ein Markeneintrag wurde per Websuche nicht gefunden, eine Registerrecherche (DPMA/EUIPO) steht aus. Der Projektinhaber hat den Namen trotzdem gewählt. Keine Verweise auf Hasbro oder dessen Anleitung im Spiel. Technische Bezeichner (`Conquer.*`, Repo) bleiben | NF-16 |
| E-38 | Würfelstil je Spieler | **ENTSCHIEDEN** (05.12.2026) | Jeder Spieler wählt im Setup bzw. in der Lobby Farbe und Muster seiner Würfel (u. a. einfarbig, Streifen, Punkte, Marmor, Metall). Standard: Spielerfarbe mit dem Muster des Spielers auf der Karte. Der Stil wird mit der Partie gespeichert, damit alle dieselben Würfel sehen. `VORSCHLAG` (nicht eigens gefragt): 13 feste Farben statt freier Farbwahl, zusätzlich die Kartenmuster Kreuze, Gitter, Wellen | F-67 |
| E-39 | Altes Kartenmaterial entfernen, Name freigegeben | **ENTSCHIEDEN** (05.12.2026) | Die alte Kartengeometrie wird gelöscht: `risiko_karte.ai` (H-01), `stammdaten4.csv` (A-38), das Prüfbild `legacy-map-check.png` und die Umrisse, Label-Koordinaten, Seewege und Missionstexte in `classic-map.legacy.json` und `map.json`. Die Git-Historie wird ausnahmsweise nicht bereinigt (Hinweis des Agenten: Alte Fassungen bleiben damit abrufbar). Der Name „Imperion“ ist ohne Registerrecherche freigegeben (Begründung des Projektinhabers: das andere „Imperion“ ist ein eingestelltes Weltraumspiel, keine Verwechslungsgefahr). | E-23, E-34, E-37 |
| E-40 | Ungenutzte Legacy-Assets entfernen | **ENTSCHIEDEN** (05.12.2026) | Assets aus dem alten Design, die das Spiel nach den Redesigns nicht mehr nutzt, werden gelöscht; sie bleiben im Original-Repository. Übrig bleiben nur die beiden Musikstücke (A-22, A-32, CC BY 4.0). Entfernt u. a. Menü-Hintergrund A-04 und die Klänge A-33 … A-35 unbekannter Herkunft, `conquer_layout_1080p.ai` (H-02) und `Black_Vortex.mp3` (H-13). Damit ist für die Veröffentlichung kein Asset mehr zu prüfen. | E-9, E-23, E-39 |
| E-41 | Lizenz | **ENTSCHIEDEN** (05.12.2026) | Code, Dokumentation und Kartendaten unter **MIT** (`LICENSE`). Dateien Dritter behalten ihre Lizenz: Musik CC BY 4.0 (Nennung Pflicht), Schriften OFL 1.1, Natural Earth gemeinfrei. Empfehlung des Agenten (keine Rechtsberatung): MIT statt AGPL-3.0, weil kein eigener öffentlicher Serverbetrieb zu schützen ist und MIT Weiterverwendung und Beiträge erleichtert. | `LICENSE`, README „Lizenz“ |
| E-42 | Standard-Siegbedingung Missionen | **ENTSCHIEDEN** (05.12.2026) | Neue Partien und Lobbys starten standardmäßig mit **geheimen Missionen** statt Weltherrschaft (Teil von E-1 überholt); Weltherrschaft bleibt wählbar und gewinnt auch im Missionsmodus (E-11). Dazu: Die Bewegungsoption „beliebig oft je ein Nachbarland“ heißt in der Oberfläche „Hausregel aus VPR“ statt „wie im Original“, weil „Original“ mit dem Brettspiel verwechselt werden kann (E-29). | GAME_RULES GR-S-02/03, Setup, Lobby, `GameOptionsDto`, `LobbyOptions` |
| E-43 | Kartenstil auch in den Menüs | **ENTSCHIEDEN** (05.12.2026) | Neue Einstellung „Karte“ (Modern/Antike, Standard Modern, im `localStorage`): bestimmt den Stil aller Menüs inkl. Titelbild und die Vorauswahl der Karte im Setup. Setup und Lobby zeigen live den Stil der dort gewählten Karte, eine Partie immer den Stil ihrer Karte. Neue Online-Lobbys starten weiter mit Modern; der Leiter wählt die Karte in der Lobby. | `SettingsService.mapInView`, Einstellungen, Setup, Lobby |
| E-44 | Kartenmuster je Spieler wählbar | **ENTSCHIEDEN** (05.12.2026) | Jeder Sitz wählt im Setup bzw. in der Lobby sein Muster auf der Karte (ohne, Streifen, Punkte, Kreuze, Gitter, Wellen); Standard bleibt das Muster des Sitzes. Muster dürfen mehrfach vorkommen, Farben nicht: Unterscheidendes Merkmal ist die Farbe, zusätzlich das Symbol je Sitz (Barrierefreiheit). „Würfelmuster: wie Karte“ folgt dem gewählten Muster. Server prüft und speichert das Muster je Sitz. | `MapPattern`, `SeatRecord.Pattern`, Migration `AddSeatPattern`, Setup, Lobby |
| E-45 | Missionen wie Anleitung 2016 | **ENTSCHIEDEN** (05.12.2026) | Geprüft gegen die deutsche Hasbro-Anleitung B7404 (2016). (a) Die Mission ist ab der Startaufstellung sichtbar (wird dort vor dem Setzen verteilt); im Hotseat mit mehreren Menschen über eine einmalige Übergabe je Sitz. (b) Eliminiert ein anderer die Zielfarbe einer Mission „Farbe vernichten“, gewinnt der Missionsinhaber sofort (bisher Ersatzauftrag 24 Länder). (c) Bestätigt, keine Änderung: Erfüllt man seine Mission im eigenen Zug, gewinnt man sofort, ohne sie halten zu müssen; angegriffen wird immer von genau einem Land aus. | `MissionRules`, `game-page.ts`, GR-S-05/08/09 |
| E-46 | Startaufstellung schneller (Hausregel) | **ENTSCHIEDEN** (05.12.2026) | Regel bleibt 1 Einheit je Schritt (Anleitung). Option in Setup und Lobby: 3, 5 oder alle Einheiten je Schritt (`InitialPlacementPerTurn` 1/3/5/40). | `RuleSet.InitialPlacementSteps`, GR-G-05 |
| E-47 | Zurück zum Angriff | **ENTSCHIEDEN** (05.12.2026) | Gegen Fehlklicks auf „Angriff beenden“: In der Bewegungsphase führt „Zurück zum Angriff“ zurück, solange nichts bewegt wurde. Kleine Regelerweiterung, verrät keine neue Information. | Aktion `resumeAttack`, GR-B-05 |
| E-48 | Antike: Seewege Hispania–Roma und Thule–Vinland; Island-Marke | **ENTSCHIEDEN** (05.12.2026) | Auf Wunsch des Projektinhabers zwei Seewege ergänzt (Antike jetzt 80 Kanten, 20 Seewege). Modern: Die Einheiten-Marke von Island verdeckte die Insel ganz und liegt jetzt im Meer darüber (`LABEL_SHIFT`). | `generate-geometry.py`, `data/maps/*` |
| E-49 | Spiel-Feedback: Akzent, Theme-Schalter, Kartenziehen, Würfel | **ENTSCHIEDEN** (05.12.2026) | (a) Akzent im dunklen Design Hellblau `#7db8f0` statt Pink (Auswahl des Projektinhabers nach Mockup: Türkis, Bernstein, Hellblau, Pink). (b) Schalter „Dunkel an/aus“ in der Kopfzeile der Partie (nur Modern; Antike bleibt hell, E-34); setzt die Einstellung „Darstellung“. (c) Nach einer Eroberung heißt der Knopf „Zug beenden und Karte ziehen“; die gezogene Karte erscheint in einem Dialog. Am gemeinsamen Gerät mit mehreren Menschen schwärzt der Server die Karte für den nächsten Sitz, dort bleibt der Dialog aus. (d) Tauschhinweis (drei gleiche oder drei verschiedene Symbole) ab der ersten Karte. (e) 3D-Würfel größer (Kamera näher) und schärfer (volle Anisotropie). |
| E-50 | Verteidigerwahl auch am gemeinsamen Gerät; Würfel aller Kämpfe sichtbar | **ENTSCHIEDEN** (05.12.2026) | Auf Wunsch des Projektinhabers („Ich muss ja schon Verteidigung würfeln können“): (a) GR-A-08 gilt auch im Hotseat; ein menschlicher Verteidiger wählt 1 oder 2 Würfel, auch gegen die KI und gegen andere Menschen am selben Gerät; das Zeitlimit von 30 s bleibt (Teil von E-6/E-28 überholt, KL-02 angepasst). (b) Würfe, die das Gerät nicht in der eigenen Kampfansicht sieht (KI, andere Spieler, eigene Verteidigung), erscheinen 4 s lang unten auf der Karte mit Augen, Ländern und Verlusten; das Protokoll sagt sie an. |
| E-51 | Tab-Icon | **ENTSCHIEDEN** (05.12.2026) | Der Projektinhaber stellt ein Wappen (Schild mit Länderkarte, 512×600 PNG) als Browser-Icon bereit. `frontend/public/favicon.png` ist eine auf 64×64 verkleinerte Fassung (System.Drawing, bikubisch, transparent gerändert); das Angular-Standard-`favicon.ico` entfällt. Herkunft: Projektinhaber, Nutzung im Projekt freigegeben. |
| E-52 | Marken in dichten Gebieten | **ENTSCHIEDEN** (05.12.2026) | Feedback des Projektinhabers: Im Antike-Mittelmeer verdeckten die Marken Gallia, Roma, Germania, Byzantion; Assyrien lag unter Sumer. Der Generator setzt dort Marken fest ins Meer oder in ein größeres Landstück (`LABEL_AT`) und schiebt danach alle Marken auf mindestens 50 Canvas-Einheiten Abstand. Weiter als 12 verschobene Marken haben `labelAnchor`; das Frontend zeichnet eine Hinweislinie mit Punkt zum Land. Modern ändert sich nur leicht (Großbritannien/Westeuropa, Nord-/Südeuropa ohne Linie). |

## Begründungen und Anmerkungen

**E-1.** Der reine Ist-Stand ergibt ein Spiel ohne Ende. Die Daten (Boni, Karten, Missionen) zeigen die
beabsichtigten Regeln; fehlende Werte kommen aus den klassischen Regeln. Gegenüber dem Stand vom 13.11.2026
neu: Karten gehören zum ersten spielbaren Stand (M1), der Missionsmodus folgt danach als Option.

**E-2.** Die konstante 9 im Legacy ist ein Platzhalter (R-05) und macht Kontinentboni (R-20) bedeutungslos.
Die Bonuswerte der Stammdaten entsprechen dem klassischen Brett.

**E-3.** Der Projektinhaber hat die Variante „verbundene Kette“ gewählt. Sie entspricht neueren Classic-Ausgaben;
ältere Ausgaben erlauben nur den Zug in ein Nachbarland (KL-08). Der frühere Vorschlag `AdjacentOnce` ist damit
ersetzt und bleibt Standard; `AdjacentOnce` und `Unlimited` sind seit Schritt 14.1 als Optionen wählbar.

**E-4.** Der frühere Vorschlag „feste Werte“ ist ersetzt. Steigende Werte sind partieweit (ein gemeinsamer
Zähler für alle Spieler). Die Tauschpflicht gilt ab 5 Handkarten zu Beginn der Verstärkung und nach einer
Eliminierung ab 6 Karten (GR-V-03, GR-K-05).

**E-5.** Legacy-Tabelle (R-03) sieht 40 für 2 Spieler vor. Neutrale Armeen erhöhen die Komplexität von KI und UI.

**E-6.** Siehe ADR-0005: Online würde jede manuelle Verteidigerwahl den Angriff blockieren.

**E-7.** Beide Kanten sind in der Standardkarte beidseitig; einseitige Kanten sind Datenfehler.

**E-8.** Bis 14.11.2026 galt der Arbeitstitel „CONQUER“ (Legacy-Titel, Logo A-31). Der Projektinhaber hat den Namen
„Risiko - die bib Version“ festgelegt. „Risiko“ ist eine eingetragene Marke von Hasbro. Eine rechtliche Einschätzung
liegt nicht vor; deshalb bleibt alles privat, und vor jeder Veröffentlichung ist eine markenrechtliche Prüfung nötig
(Veröffentlichung meint wie in AGENTS.md §1.7 jedes Deployment und jeden Build außerhalb des privaten Repos, auch eine Vorführung über das Internet). Technische Bezeichner bleiben, weil eine Umbenennung von Namespaces, Repo und Konfiguration keinen
Nutzen bringt.

**E-10.** Neutrale Armee und manuelle Verteidigung verändern den Ablauf (nicht gesteuerter Sitz bzw. Eingabe des
Verteidigers mitten im Zug des Angreifers) und passen besser zu KI (M3) und Online (M4).

**E-14, E-15, E-16.** E-14 und E-15 waren technische Präzisierungen von E-4, E-10 und E-11; der Projektinhaber hat
sie am 15.11.2026 bestätigt. E-16 folgt aus dem Review von #27: Bei 2 Spielern gewönne, wer Mission 9 hat und den
ersten Zug bekommt, praktisch immer bei Zugbeginn ohne eigene Aktion.

**E-9.** Für ein privates Repo unkritisch. Musik ist CC BY 4.0 (Credits-Screen Pflicht). Ungeklärt sind
Teamgrafiken, Klänge und SVG-Geometrie (Status `PRÜFEN`); vor einer Veröffentlichung ist Klärung oder Neuzeichnung
nötig. Gleiches gilt für die Missionstexte der Legacy-Daten: vor Veröffentlichung neu formulieren. Nicht übernommen
werden Code und Binärbibliotheken (JDBC-Treiber, `style.css`, Javadoc) und die Schrift aus der Historie (frisch aus
offizieller Quelle beziehen). Für Code des Teams überholt durch E-23.

**E-22.** (Einschätzung des Agenten, nicht vom Projektinhaber begründet.) Zur Wahl standen drei Entwürfe (A Seekarte, B Lagezentrum, C Spielbrett), siehe UI_ALTERNATIVEN §2. A liegt
am nächsten am Aufbau aus UI_DESIGN §2 und hat den geringsten Umsetzungsaufwand. Die offenen Fragen aus
UI_ALTERNATIVEN §8 (Schrift, Farbzuordnung, Kontinent-Übersicht) sind mit der Wahl so ausgelegt, wie Entwurf A sie
zeigt; widerspricht der Projektinhaber, wird nur die betroffene Einzelheit geändert.

**E-23.** Einschätzung des Agenten, keine Rechtsberatung: Die Zustimmung der Ersteller deckt deren eigene Arbeit. Für
die Klänge A-33 … A-35 und das Motiv des Menü-Hintergrunds A-04 ist die Herkunft unbekannt; ob sie vom Team stammen,
ist nicht belegt, eine Zustimmung also nicht belegbar. Was Hasbro betreffen kann, ohne dass es geprüft ist (die
Spalte „Stand“ enthält Empfehlungen des Agenten, keine Entscheidungen):

| Punkt | Bezug zu Hasbro | Stand |
|---|---|---|
| Name „Risiko - die bib Version“ | Wortmarke „Risiko“ | erledigt: umbenannt in „Imperion“ (E-37) |
| Kartengeometrie (A-38 `stammdaten4.csv`, SVG-Pfade; Quelle vermutlich `risiko_karte.ai` aus der Historie) | könnte vom Spielbrett abgezeichnet sein; Herkunft unbelegt | im Spiel ersetzt durch eigene Karten aus Natural Earth (E-34); aus dem Repository entfernt, nur noch in der Git-Historie (E-39) |
| Missionstexte der Legacy-Daten | ähneln den Missionskarten des Originals | im Spiel nicht verwendet (Texte werden aus den Missionsdaten erzeugt); aus dem Repository entfernt, nur noch in der Git-Historie (E-39) |
| Regeltexte, Verweis auf die Hasbro-Anleitung | Text der Anleitung | nicht übernommen; Regelseite neu formuliert |
| Spielmechanik (Länder, Kontinente, Würfel, Karten) | Spielregeln als solche sind nicht urheberrechtlich geschützt | unkritisch |

**E-25.** „Hängt“ heißt: Die KI-Aktion und die Ersatzaktion des Treibers (`AiDriver.FallbackAction`, Review #33)
werden abgelehnt, die Schutzgrenze an Aktionen greift oder die KI wirft einen Fehler (`AiStalledReasons`). Bisher blieb
die Partie dann stehen und meldete das nur (Issue #34).

**E-31.** Der Projektinhaber hat bewusst „setzen“ statt „verfallen“ gewählt. Dadurch kann ein hängender Sitz im
Missionsmodus durch das automatische Setzen seine Mission erfüllen; das wird wie jede andere Aktion geprüft (GR-S-08).

**E-28.** Ändert ADR-0005 (Verteidigung blockierte online den Angriff). Mit Zeitlimit wartet der Angreifer höchstens
30 s je Wurf.

## Weitere offene Punkte (keine Produktentscheidung, aber gemeldet)

| # | Punkt | Status |
|---|---|---|
| X-1 | Der übergeordnete Projektauftrag („VPR Rework – Projektauftrag für autonome Coding-Agents“, zitiert als §5–§8) liegt nicht im Übergabepaket. `AGENTS.md` wurde aus `HANDOFF.md` abgeleitet und muss gegen §6/§8 abgeglichen werden | GESCHLOSSEN 15.11.2026. Antwort des Projektinhabers auf die Rückfrage zu X-1, wörtlich: „Wenn keine Agents.md existiert kannst du die auch ignorieren.“ Auslegung (im Kontext der Rückfrage): Der fehlende Projektauftrag wird ignoriert; maßgeblich sind `AGENTS.md` und diese Datei; `AGENTS.md` ist nicht mehr vorläufig |
| X-2 | Arbeitsordner heißt `RisikoRework`, nicht `Risiko-Rework` wie in HANDOFF §3 | dokumentiert, keine Auswirkung |
| X-3 | Legacy-Ordner `../VPR` steht auf `05d1969f`, identisch mit dem Referenz-Commit. Arbeitskopie hat `core.autocrlf=true`: Dateien immer per `git show` lesen (CSV-Hash weicht im Arbeitsverzeichnis ab, im Git-Objekt stimmt er) | geprüft |
| X-4 | GitHub CLI `gh` ist auf dem Arbeitsrechner nicht installiert bzw. nicht angemeldet → Schritt 1 (Repo anlegen, Push) blockiert | GELÖST 13.11.2026: `gh` 2.104.0 per winget installiert, Projektinhaber angemeldet; privates Repo `conquer-rework` angelegt |
