# Asset- und Quelleninventar (Legacy VPR)

> Vollständige Liste aller Dateien im Legacy-Referenz-Commit `05d1969f6d7c87c249b1cac7330eb9b7453916c5` (Branch `development`) sowie relevanter Dateien, die nur noch in der Git-Historie existieren. Die SHA-256-Präfixe verknüpfen Original und Kopie: Jede übernommene Datei muss im neuen Repo mit identischem Hash (unverändert) oder mit Verweis auf diesen Hash (konvertiert) nachvollziehbar sein.

**Bilanz:** 68 Dateien = 40 Ressourcen + 24 Java-Quellen + 4 Projekt-/Build-Dateien. Davon sind 7 Ressourcen im Code **ungenutzt**. Hinzu kommen 13 relevante Dateien, die nur in der Historie liegen (§4).

> **Stand E-40 (05.12.2026):** Übernommen sind nur noch A-22 und A-32 (Musik, CC BY 4.0). Alle anderen Dateien sind
> nach den Redesigns ungenutzt und aus `assets/legacy/` entfernt; das Inventar bleibt als Herkunftsnachweis.
> §1–§4 zeigen den Stand **vor** E-40: Spalten „Ziel“ und „Empfehlung“ sowie „zu erhalten“ sind überholt.

## Lizenzstatus: Lesart

> **Stand 30.11.2026 (E-23):** Die Ersteller des Legacy-Projekts erlauben die Nutzung ihrer Arbeit. `PRÜFEN` bedeutet
> seitdem: Rechte von Hasbro oder Dritten mit unbekannter Herkunft nicht geprüft. Die Spalte „Lizenzstatus“ bleibt
> unverändert, bis eine Prüfung vorliegt.

| Status | Bedeutung | Konsequenz für Agents |
|---|---|---|
| **CC BY 4.0, Nennung Pflicht** | Herkunft belegt, Lizenz bekannt | Darf übernommen werden. Credits-Eintrag ist Pflicht (§5) |
| **frei (Teamarbeit)** | Code/Text des Projektteams | Nur als Referenz, nicht kopieren |
| **PRÜFEN** | Herkunft nicht belegt | Laut Projektauftrag **Rücksprache mit dem Projektinhaber**, bevor die Datei ins neue Repo gelangt. Bis dahin nur im lokalen Arbeitsverzeichnis oder über Verweis auf das Legacy-Repo nutzen. **Überholt durch E-9 (14.11.2026):** Übernahme ins private Repo, im Manifest markiert, keine ungeprüfte Veröffentlichung |
| **nicht übernehmen** | Drittanbieter-Binärdatei ohne Nutzen im neuen Stack | Ausschließen |

> **Hinweis zum Projektkontext:** Das Legacy-Projekt ist eine Gruppenarbeit von über 20 Personen (bib Paderborn, 2018/19). Für **selbst erstellte** Grafiken des Teams liegt keine schriftliche Vereinbarung im Repo; laut Projektinhaber erlauben die Ersteller die Nutzung (E-23, 30.11.2026). Offen bleiben Hasbro-Rechte. Das ist keine technische Entscheidung, siehe `LEGACY_ANALYSIS.md` E-8.

## 1. Ressourcen (`src/resources/`)

| # | Datei | Zweck | Format | Größe | SHA-256 (Präfix) | Verwendet in | Herkunft | Lizenzstatus | Ziel im neuen Repo |
|---|---|---|---|---|---|---|---|---|---|
| A-01 | `JDBC-8.0.13.jar` | MySQL Connector/J 8.0.13 | JAR | 2.083 KB | `7652eeeb680ff79f` | `.classpath`, `SqlHelper` (Treiber) | Oracle | GPLv2 + FOSS-Exception | **nicht übernehmen** |
| A-02 | `TODO` | Notiz zu Quellen | TODO | 215 B | `3a7e1a8954aad448` | — | Team | — | Inhalt in diese Datei übernommen |
| A-03 | `benachrichtigung_bg.png` | Hintergrund für Benachrichtigungen | 1314×629 px | 6 KB | `0963e8354ea6f386` | — (ungenutzt) | Team (Vermutung) | PRÜFEN; ungenutzt | `assets/legacy/images/` |
| A-04 | `bg.png` | Menü-Hintergrund | 1920×1080 px | 1.905 KB | `6a08a9a8c706aee3` | MainApp (CSS-Hintergrund) | Photoshop CC 2017 (XMP); Herkunft des Motivs unbekannt | PRÜFEN | `assets/legacy/images/` |
| A-05 | `btn_beitreten.png` | Hauptmenü-Button | 303×303 px | 53 KB | `5b1d626b9789da71` | TitleFX | Team; laut TODO auf Basis Kenney UI Pack (CC0) | PRÜFEN (Ableitung unbelegt) | `assets/legacy/ui/` |
| A-06 | `btn_bereit.png` | Button „Bereit“ | 325×126 px | 3 KB | `71491df7fd3e01a0` | LobbyFX, MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-07 | `btn_close.png` | Schließen-Button | 160×160 px | 3 KB | `42708ff1936b7d69` | — (ungenutzt) | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN; ungenutzt | `assets/legacy/ui/` |
| A-08 | `btn_confirm.png` | Bestätigen-Button | 160×160 px | 3 KB | `fd1a50a833654039` | LobbyFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-09 | `btn_einstellungen.png` | Einstellungen-Button | 174×174 px | 13 KB | `9c1b37a6707eeef7` | — (ungenutzt) | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN; ungenutzt | `assets/legacy/ui/` |
| A-10 | `btn_erstellen.png` | Hauptmenü-Button | 303×303 px | 54 KB | `e57a864a8cb8b3b9` | TitleFX | Team; laut TODO auf Basis Kenney UI Pack (CC0) | PRÜFEN (Ableitung unbelegt) | `assets/legacy/ui/` |
| A-11 | `btn_lobby_host.ico` | Windows-Icon (Krone) | ICO, 6 Größen bis 256×256 | 103 KB | `e5c34d76b2ffd427` | — (ungenutzt) | Team (Vermutung) | PRÜFEN; ungenutzt | `assets/legacy/icons/` (Favicon-Kandidat) |
| A-12 | `btn_lobby_host.png` | Host-Krone | 59×57 px | 1 KB | `ebd12c461a7e37e4` | LobbyFX, MainApp, MediaPlayerFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-13 | `btn_lobby_kick.png` | Kick-Kreuz | 62×60 px | 1 KB | `299267547b3a0271` | LobbyFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-14 | `btn_phase_add.png` | Phase Setzen | 168×99 px | 4 KB | `4296aee1ccd22835` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-15 | `btn_phase_battle.png` | Phase Angriff | 167×99 px | 4 KB | `2f3328608c845d7a` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-16 | `btn_phase_end.png` | Zug beenden | 314×102 px | 4 KB | `73bcf2fb5455a42b` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-17 | `btn_phase_goal.png` | Missions-Panel | 422×169 px | 3 KB | `6bacf2b781e84c06` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-18 | `btn_phase_move.png` | Phase Bewegen | 168×99 px | 5 KB | `41b6fdd4e86788f4` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-19 | `btn_tutorial.png` | Hauptmenü-Button | 303×303 px | 53 KB | `e161ad1e3b119f07` | TitleFX | Team; laut TODO auf Basis Kenney UI Pack (CC0) | PRÜFEN (Ableitung unbelegt) | `assets/legacy/ui/` |
| A-20 | `btn_zurueck.png` | Zurück-Button | 150×150 px | 3 KB | `80694b5b510c7210` | JoinFX, LobbyFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-21 | `color_check.png` | Häkchen für die Farbwahl | 85×68 px | 626 B | `3c163581c031baf5` | — (ungenutzt) | Team / Kenney? | PRÜFEN; ungenutzt | `assets/legacy/ui/` |
| A-22 | `gameBackgroundMusic.mp3` | Spielmusik: „Final Battle of the Dark Wizards“ | MP3 256 kbps | 8.490 KB | `f4b4321aa1e4b705` | MediaPlayerFX | Kevin MacLeod (incompetech.com), ID3-Tag | CC BY 4.0, Nennung Pflicht | `assets/legacy/audio/` plus Credits-Screen |
| A-23 | `game_bg.png` | Spielfeld-Hintergrund (Meer) | 1920×1080 px | 245 KB | `66c00a3175e32113` | MatchFX | Team (Vermutung) | PRÜFEN | `assets/legacy/images/` |
| A-24 | `game_icon_card1.png` | Karte Infanterie | 54×83 px | 2 KB | `aa534d1166e3667b` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-25 | `game_icon_card2.png` | Karte Kavallerie | 54×83 px | 2 KB | `3685b0f022d221c5` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-26 | `game_icon_card3.png` | Karte Artillerie | 54×83 px | 2 KB | `2ea7a456b62233ed` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-27 | `game_icon_lands.png` | Icon Länder | 72×72 px | 3 KB | `ffd9698bd227a3ca` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-28 | `game_icon_units.png` | Icon Einheiten | 72×72 px | 2 KB | `aec8bf702271fb89` | MatchFX | Team; ggf. Kenney UI Pack (CC0) | PRÜFEN | `assets/legacy/ui/` |
| A-29 | `input_bg.png` | Hintergrund Namensfeld | 653×119 px | 1 KB | `26f60f43aa4b5a79` | LobbyFX | Team (Vermutung) | PRÜFEN | `assets/legacy/ui/` |
| A-30 | `lobby_player_name.png` | Spieler-Slot in der Lobby | 382×381 px | 92 KB | `035bbbde2fe4bb60` | LobbyFX | Team (Vermutung) | PRÜFEN | `assets/legacy/ui/` |
| A-31 | `logo.png` | Logo „CONQUER“ | 1073×416 px | 217 KB | `6c21135aefc62efd` | TitleFX | Team (Vermutung) | PRÜFEN | `assets/legacy/images/` |
| A-32 | `menuBackgroundMusic.mp3` | Menümusik: „Mechanolith“ | MP3 320 kbps | 2.165 KB | `56159a05eb0d1b9a` | MediaPlayerFX | Kevin MacLeod (incompetech.com), ID3-Tag | CC BY 4.0, Nennung Pflicht | `assets/legacy/audio/` plus Credits-Screen |
| A-33 | `menuClick.wav` | Klick-Sound | WAV 24 bit 48000 Hz | 30 KB | `2c4605c29f51af08` | MediaPlayerFX | unbekannt (INFO-Chunk ohne Quelle) | PRÜFEN | `assets/legacy/audio/` |
| A-34 | `menuHover.wav` | Hover-Sound | WAV 16 bit 22050 Hz | 7 KB | `1b383a602c1e32c9` | MediaPlayerFX | unbekannt | PRÜFEN | `assets/legacy/audio/` |
| A-35 | `menuHover2.wav` | Alternativer Hover-Sound | WAV 24 bit 48000 Hz | 141 KB | `811afe81261f3144` | — (ungenutzt) | unbekannt | PRÜFEN; ungenutzt | `assets/legacy/audio/` |
| A-36 | `pause_button.png` | Pause (Mediaplayer) | 181×168 px | 31 KB | `e2cf569b7b24c656` | — (ungenutzt) | Team, erstellt 09.01.2019 | PRÜFEN; ungenutzt | `assets/legacy/ui/` |
| A-37 | `play_button.png` | Play (Mediaplayer) | 170×177 px | 34 KB | `5cf5867d750647d4` | MediaPlayerFX | Team, erstellt 09.01.2019 | PRÜFEN | `assets/legacy/ui/` |
| A-38 | `stammdaten4.csv` | Stammdaten Karte, Karten, Missionen, Farben | CSV | 181 KB | `a925c8c0b47d8f17` | SqlReader | Team; SVG-Geometrie, Herkunft unbekannt | PRÜFEN (Geometrie) | `data/maps/classic/` als JSON; Original entfernt (E-39) |
| A-39 | `stop_button.png` | Stop (Mediaplayer) | 175×177 px | 28 KB | `3a1de5fd894050be` | MediaPlayerFX | Team, erstellt 09.01.2019 | PRÜFEN | `assets/legacy/ui/` |
| A-40 | `style.css` | JavaFX-CSS für den Chat | CSS | 1 KB | `6e9887c5dbd9e2a6` | MainApp | Team | frei (Teamarbeit) | nur als Referenz für `UI_DESIGN.md`, nicht übernehmen |
**Ungenutzt im Code (7):** `benachrichtigung_bg.png`, `btn_close.png`, `btn_einstellungen.png`, `btn_lobby_host.ico`, `color_check.png`, `menuHover2.wav`, `pause_button.png`. Sie sind trotzdem zu erhalten, denn sie zeigen geplante Funktionen (Benachrichtigungen, Einstellungen, Pause).

**Herkunftsnotiz des Teams** (`src/resources/TODO`, wörtlich):

```
PACKAGE FOR ALL RESOURCES REGARDING BUTTONS.
SOURCES:
		UI Pack by https://kenney.nl/assets/ui-pack.
		Font by https://www.fontsquirrel.com/fonts/list/popular.
```

Das Kenney UI Pack steht unter CC0 (gemeinfrei). Ob und welche der Button-Grafiken daraus abgeleitet sind, ist **nicht belegt**: Die Buttons sind deutlich größer und tragen deutsche Beschriftungen. Die genannte Schrift ist im aktuellen Stand nicht enthalten (in der Historie: `Roboto-Regular.ttf`, siehe §4).

## 2. Stammdaten und Kartengeometrie

| Datei | Inhalt | Abgeleitete Datei | Verknüpfung |
|---|---|---|---|
| `src/resources/stammdaten4.csv` | Kontinente, Karten, Länder, Farben (SVG-Pfade und Missionstexte entfernt, E-39) | `docs/analysis/data/classic-map.legacy.json` | Feld `_source.sha256` = `a925c8c0b47d…` (voller Hash in der JSON) |
| `src/gui/MatchFX.java` (Z. 105–135, 217–260) | Label-Positionen, Seewege, Transformation | nur noch `legacyRenderTransform` in der JSON (Label-Positionen und Seewege entfernt, E-39) | Erzeugt mit `tools/legacy-analysis/extract.py` |
| — | Gegenprobe des Renderings | entfernt (E-39) | früher `tools/legacy-analysis/render.js` |

**Herkunft der SVG-Ländergeometrie: ungeklärt.** Seit E-39 (05.12.2026) sind Umrisse, Seewege, Label-Koordinaten und Missionstexte aus der JSON entfernt, ebenso A-38 und H-01 aus `assets/legacy/source`. In der Historie gibt es eine Illustrator-Datei `risiko_karte.ai` (§4). Das spricht dafür, dass die Pfade im Team aus einer Vorlage nachgezeichnet oder exportiert wurden. Welche Vorlage das war, ist nicht dokumentiert (Vermutung). Für den ersten spielbaren Stand im **privaten** Repo ist die Nutzung vertretbar. Die Ersteller erlauben die Nutzung (E-23); offen ist, ob die Vorlage Rechte von Hasbro berührt. Vor einer Veröffentlichung ist das zu klären oder die Karte neu zu zeichnen. Überholt für die Historie durch E-58 (Repo öffentlich mit voller Historie, Risiko trägt der Projektinhaber); im Spiel ist die Karte seit E-34 neu gezeichnet.

## 3. Quellcode und Projektdateien

| Datei | Zeilen | Bytes | Encoding | SHA-256 (Präfix) | Rolle |
|---|---|---|---|---|---|
| `.classpath` | 8 | 439 | UTF-8/ASCII | `7bda41da1e5da2ab` | Eclipse-Classpath (Java 8, JDBC-JAR) |
| `.gitignore` | 5 | 43 | UTF-8/ASCII | `6bd521423f8413ec` | Ignoriert bin/, out/, .settings/, .idea/ |
| `.project` | 17 | 369 | UTF-8/ASCII | `81b34257d6bc2d7c` | Eclipse-Projekt „VPR_Risiko“ |
| `README.md` | 12 | 298 | UTF-8/ASCII | `8e3ec828ea6a111a` | Definition of Done des Teams |
| `src/gui/GameMechanics.java` | 769 | 24063 | UTF-8 | `a8e00ddad03e2c47` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/gui/JoinFX.java` | 114 | 3525 | Windows-1252 | `363e97ad67a38d18` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/gui/LobbyFX.java` | 347 | 11781 | UTF-8 | `a98292be716bb22d` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/gui/MainApp.java` | 909 | 32838 | Windows-1252 | `dcce40e10cdd256c` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/gui/MatchFX.java` | 902 | 32471 | UTF-8 | `b75082b78b20da17` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/gui/MediaPlayerFX.java` | 189 | 4546 | Windows-1252 | `fba802752cbf1e55` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/gui/Sounds.java` | 105 | 2553 | Windows-1252 | `39bd81ae43d692b0` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/gui/Sprite.java` | 159 | 3249 | Windows-1252 | `f793848759f7dc9f` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/gui/TitleFX.java` | 116 | 3232 | Windows-1252 | `3ac73d6a76278408` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/network/ChatInterface.java` | 283 | 8946 | Windows-1252 | `72a9df449be02851` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/network/ChatManager.java` | 100 | 2737 | Windows-1252 | `0dde8bf35e2287fd` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/network/ResultSetManager.java` | 56 | 1327 | Windows-1252 | `61c3122c85ac2066` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/Card.java` | 86 | 1569 | UTF-8 | `59c62e33a4821ec3` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/CardStack.java` | 68 | 1302 | Windows-1252 | `b137f6fe73194e49` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/Continent.java` | 99 | 2022 | Windows-1252 | `9267a09897b9f0e3` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/Country.java` | 207 | 4424 | Windows-1252 | `6bccbcbc9058343c` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/Lobby.java` | 146 | 3492 | Windows-1252 | `f87de279036928b6` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/Mission.java` | 41 | 927 | UTF-8 | `fae8c159e31f8f45` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/Player.java` | 289 | 6763 | Windows-1252 | `115d28cfc635786f` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/SqlHelper.java` | 957 | 29186 | Windows-1252 | `0cbb316df539b57a` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlConnection/Username.java` | 102 | 2215 | Windows-1252 | `85b71c2954f6c3b1` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlCreation/SqlCreator.java` | 73 | 2245 | Windows-1252 | `b04084d28f9e3ad4` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlCreation/SqlQuery.java` | 476 | 13613 | Windows-1252 | `2c20fdfb1a1b100a` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
| `src/sqlCreation/SqlReader.java` | 146 | 3906 | Windows-1252 | `3b39c0a95a71c4ae` | Quellcode, siehe LEGACY_ANALYSIS.md §2 |
**Übernahme:** Kein Legacy-Code wird kopiert. Der Code ist fachliche Referenz (Projektauftrag §1). Die Dateien bleiben im Legacy-Repo erhalten. Bei Bedarf kann der Code zur Einsicht als Git-Submodul oder per Verweis auf den Referenz-Commit eingebunden werden, nicht als Kopie.

**Secrets:** `SqlHelper.java` enthält Datenbank-Zugangsdaten (`LEGACY_ANALYSIS.md` A-6/S-1). Allein deshalb darf die Datei nicht ins neue Repo. Ein Secret-Scan (z. B. gitleaks) gehört in die CI des neuen Repos.

## 4. Nur in der Git-Historie vorhandene, relevante Dateien

Alle Dateien sind unverändert wiederherstellbar mit `git show <commit>:<pfad> > <ziel>` im Legacy-Klon.

| Datei | Commit (letzter Stand) | Größe | Bedeutung | Empfehlung |
|---|---|---|---|---|
| `src/resources/risiko_karte.ai` | `8f84e83` | 655 KB | **Vektorquelle der Weltkarte** | Wiederherstellen in `assets/legacy/source/` (PRÜFEN). Wertvoll für spätere Themes und höhere Auflösungen |
| `src/resources/conquer_layout_1080p.ai` | `8f84e83` | 7,8 MB | **Gesamtlayout aller Screens** (Illustrator) | Wie oben. Groß, daher Git LFS erwägen |
| `src/resources/btn_beitreten_hover.png`, `btn_erstellen_hover.png`, `btn_tutorial_hover.png`, `btn_einstellungen_hover.png` | `7726837` | 18–67 KB | Hover-Zustände der Menü-Buttons | Wiederherstellen. Im Legacy-Code durch `ColorAdjust` ersetzt, im Web per CSS möglich |
| `src/resources/btn_bereit_hover.png`, `btn_bereit_empty.png`, `btn_close_hover.png`, `btn_confirm_hover.png` | `8f84e83` | 2–6 KB | Hover- und Disabled-Zustände | Wiederherstellen |
| `src/resources/lobby_player_name_empty.png`, `lobby_player_name_full.png`, `lobby_player_color_empty.png` | `8f84e83` | 1–95 KB | Leere und belegte Lobby-Slots | Wiederherstellen (`lobby_player_name_full.png` hat denselben Hash wie das aktuelle `lobby_player_name.png`) |
| `src/resources/Roboto-Regular.ttf` | `7726837` | 142 KB | Schrift laut TODO | Nicht aus der Historie übernehmen. Roboto steht unter Apache 2.0 bzw. OFL und ist frisch aus offizieller Quelle zu beziehen |
| `src/resources/blue_button_pressed.png`, `blue_button_released.png` | `2e186e1` (gelöscht in `9f02734`) | < 1 KB | Frühe Button-Prototypen, vermutlich Kenney UI Pack (CC0); nachgetragen am 14.11.2026 | Übernommen als H-14/H-15 (PRÜFEN) |
| `src/resources/Black_Vortex.mp3` | `c975902` | 6,5 MB | Weiterer Musiktitel „Black Vortex“, Kevin MacLeod laut ID3-Tag | Optional, CC BY 4.0 mit Nennung |
| `doc/**` (Javadoc-HTML) | `4253d76` | — | Generierte API-Doku | Nicht übernehmen |
| `bin/**`, `*.class`, `VPR_GUI/`, `VPR_Network/`, `VPR_Datenbanken/`, `datenbanken/` | diverse | — | Build-Artefakte und frühe Prototypen | Nicht übernehmen |
| `hallo*.txt`, `test*.txt`, `pommesmitwurst.txt` u. a. | `39729ca` (gelöscht) | — | Git-Übungsdateien | Ignorieren |

## 5. Pflicht-Credits (bei Übernahme der Musik)

Laut incompetech.com sind für CC BY 4.0 Titel, Künstler, Lizenzname und Lizenz-URL anzugeben. In Spielen ist ein Credits-Screen üblich:

```
"Final Battle of the Dark Wizards" Kevin MacLeod (incompetech.com)
Licensed under Creative Commons: By Attribution 4.0
https://creativecommons.org/licenses/by/4.0/

"Mechanolith" Kevin MacLeod (incompetech.com)
Licensed under Creative Commons: By Attribution 4.0
https://creativecommons.org/licenses/by/4.0/
```

Quellen: [incompetech FAQ](https://incompetech.com/music/royalty-free/faq.html), [Kenney UI Pack (CC0)](https://www.kenney.nl/assets/ui-pack).

## 6. Vorgeschlagene Zielstruktur im neuen Repo

```
assets/legacy/                 # 1:1-Kopien, Dateiname und Hash unverändert
  images/  ui/  icons/  audio/  source/
  MANIFEST.json                # Pfad neu ← Pfad alt, Legacy-Commit, SHA-256, Lizenzstatus
data/maps/classic/             # aus classic-map.legacy.json abgeleitetes, korrigiertes Kartenmodell
frontend/src/assets/…          # konvertierte Web-Varianten (z. B. WebP, Sprite-Sheets), jeweils mit Verweis auf MANIFEST-Eintrag
```

Regel für Agents: Konvertierte Dateien entstehen per Skript aus `assets/legacy/`, nie per Hand. Das Skript und das Manifest werden versioniert.
