# UI-Alternativen: drei Entwürfe und ihre Umsetzung

> Status: **Entschieden am 20.11.2026: Entwurf A „Seekarte“** (E-22 in `docs/requirements/DECISIONS.md`). B und C
> bleiben als Referenz erhalten. Die Mockups unter `docs/design/mockups/` sind
> Anschauungsmaterial und Referenz, kein Produktivcode. Dieses Dokument ist so geschrieben, dass ein Agent (z. B.
> Opus 5.5) einen gewählten Entwurf ohne Rückfragen umsetzen kann. Der Auftragstext dafür steht in §9.

## 1. Was es gibt und wie man es ansieht

| Datei | Inhalt |
|---|---|
| `mockups/index.html` | Übersicht mit Vorschau aller drei Entwürfe |
| `mockups/a-seekarte.html` + `.css` | Entwurf A |
| `mockups/b-lagezentrum.html` + `.css` | Entwurf B |
| `mockups/c-spielbrett.html` + `.css` | Entwurf C |
| `mockups/shared/core.js` | Demo-Logik für alle drei: fester Spielstand, Karte, Zustände. **Keine Spielregeln, nicht übernehmen** |
| `mockups/shared/base.css` | Struktur ohne Aussehen (Würfelraster, reduzierte Bewegung, Mockup-Steuerung) |

Die Mockups laden `data/maps/classic/map.json` und brauchen deshalb einen Webserver ab Repo-Wurzel:

```bash
python -m http.server 8765 --bind 127.0.0.1
```

Danach `http://127.0.0.1:8765/docs/design/mockups/index.html` öffnen. Jede Seite hat unten links eine
Mockup-Steuerung; sie springt in einen Zustand und schaltet reduzierte Bewegung. Die Zustände sind auch per
Adresse erreichbar: `#setup`, `#reinforce`, `#attack`, `#battle`, `#occupy`, `#fortify`, `#handover`, `#ai`,
`#gameover`.

Alle drei Entwürfe benutzen **dasselbe Markup und dieselbe Logik**. Sie unterscheiden sich nur im Layout-HTML der
Seite, in der CSS-Datei und in `window.MOCKUP` (Spielerfarben, Kartenausschnitt, Dekoration unter den Ländern). Die
CSS-Datei des Entwurfs ist damit die genaue Vorgabe: Farben, Abstände, Schriften, Dauer und Verlauf jeder Bewegung
stehen dort als Werte und werden übernommen, nicht nachempfunden.

## 2. Die Entwürfe im Vergleich

| | A · Seekarte | B · Lagezentrum | C · Spielbrett |
|---|---|---|---|
| Idee | Admiralitätskarte: Papier, Tusche, Flachwassersaum | Projektion im Lageraum, Karte füllt das Fenster | Brettspiel zum Anfassen: Pappe, Spielsteine, harte Schatten |
| Auffälliges Element | Kartenrahmen mit Gradteilung | Bernsteinlicht auf allem, was gerade wählbar ist | Körperlichkeit: Gewähltes hebt sich, Gedrücktes senkt sich |
| Hintergrund | hell | dunkel | dunkel (Tisch), Flächen hell |
| Auszeichnungsfarbe | Magenta `#A3195B` | Bernstein `#FFB23E`, ruhig: Eisblau `#8FE0F0` | Sonnengelb `#FFD23F`, Aktion: Koralle `#FF5D4D` |
| Schriften | Spectral (Namen, Titel), Barlow Semi Condensed (Bedienung, Zahlen) | Saira Condensed (Titel, Zahlen), IBM Plex Sans (Text) | Bricolage Grotesque (alles) |
| Kartenausschnitt | auf die Landmasse beschnitten | ganze Fläche 1920×1080 | auf die Landmasse beschnitten |
| Einheiten-Marke | weiße Scheibe, Zahl in Tusche | dunkle Scheibe, Ring in Spielerfarbe | Spielstein in Spielerfarbe mit Schattenscheibe |
| Kampf | Dialog über der Karte | Konsole am unteren Rand, Karte bleibt sichtbar, Kräftebalken | Würfelschale als Dialog, Würfel fliegen |
| Karten der Hand | Liste in der linken Leiste | Raster rechts unten | Fächer unten auf dem Tisch |
| Nähe zu UI_DESIGN §2 | sehr nah | Bereiche gleich, aber schwebend | Spieler und Karten an anderer Stelle |
| Aufwand | am geringsten | mittel | am höchsten |

### Aufbau

```
A · Seekarte
┌───────────────────────────────────────────────────────────────┐
│ Zug · Spieler · Phase                  1 ─ ─ 2 ─ ─ 3 (Phasen)  │
├───────────┬───────────────────────────────────┬───────────────┤
│ Bestand   │ ┌ Rahmen mit Gradteilung ───────┐ │ Spieler       │
│ Kontinente│ │            Karte              │ │               │
│ Mission   │ └───────────────────────────────┘ │ Protokoll     │
│ Karten    │ Aktionsfeld            Landinfo   │               │
└───────────┴───────────────────────────────────┴───────────────┘

B · Lagezentrum (Karte unter allem, Flächen schweben über den freien Meeresrändern)
┌───────────────────────────────────────────────────────────────┐
│ ┌Spieler──┐        [Zug · Spieler] [Phasen]        ┌Protokoll┐ │
│ └─────────┘                                        │         │ │
│ ┌Bestand──┐              K A R T E                 └─────────┘ │
│ │Kontin.  │                                        ┌Karten───┐ │
│ └─────────┘            (Landinfo)                  │         │ │
│ ┌Mission──┐      [ Befehlsleiste / Kampf ]         └─────────┘ │
└───────────────────────────────────────────────────────────────┘

C · Spielbrett
┌───────────────────────────────────────────────────────────────┐
│ [Anna] [Ben] [Clara] [Dora] [Emil]         Zug 7  [1│2│3]      │
├─────────────────────────────────────────────┬─────────────────┤
│ ┌ Brett ──────────────────────────────────┐ │ Aktionsfeld     │
│ │                Karte                    │ │ Bestand         │
│ │              (Landinfo)                 │ │ Mission         │
│ └─────────────────────────────────────────┘ │ Protokoll       │
│ Karten der Hand als Fächer      [Tauschen]  │                 │
└─────────────────────────────────────────────┴─────────────────┘
```

Die Karte hat links (x < 370), rechts (x > 1550) und unten (y > 930) freies Meer. A und C schneiden das weg
(`viewBox="335 118 1250 838"`), B legt genau dort die Seitenflächen ab (`--side`).

## 3. Für alle Entwürfe verbindlich

1. **Nur Darstellung.** Engine, Server, Protokoll und `interaction.ts` bleiben unverändert (AGENTS §1.6). Was der
   Entwurf an Zustand braucht, wird aus `PlayerView` und den Ereignissen abgeleitet (§5, §6).
2. **Gestaltungswerte als CSS-Variablen** in `frontend/src/styles.scss` unter `:root`, mit denselben Namen wie im
   `:root`-Block der Entwurfs-CSS. Komponenten-SCSS benutzt nur diese Variablen, keine festen Farbwerte.
3. **Schriften lokal.** Die Mockups laden von Google Fonts; die Umsetzung darf das nicht. Einbinden über die
   `@fontsource`-Pakete (alle fünf Familien stehen unter der SIL Open Font License) oder als Dateien mit
   Manifest-Eintrag. UI_DESIGN §5 nennt bisher Roboto; die neue Schriftwahl wird dort im selben PR nachgezogen und
   im PR genannt. Den übrigen Abgleich von UI_DESIGN (Layout, Phasenleiste) macht Schritt 10.5.
4. **Spielerfarben.** Farb-ID und Farbname bleiben (1 gelb … 6 rosa). Jeder Entwurf hat eigene, auf seinen
   Hintergrund abgestimmte Farbwerte (`window.MOCKUP.colors` in der HTML-Datei). `data/themes/classic/colors.json`
   ist generiert und wird nicht von Hand geändert. Empfehlung: Zuordnung Farb-ID → Farbwert des Entwurfs im
   Frontend (eine Konstante neben `map-data.ts`); alle Stellen, die heute `MapData.color(...).hex` lesen
   (`game-page.ts` `colorHex()`, `world-map.ts` `models`, `setup-page.ts` `colorHex()`), lesen von dort. Das ist eine kleine
   Architekturfrage; im PR benennen.
5. **Nicht nur Farbe.** Symbol je Sitz (●▲■◆★✚) und Muster je Sitz bleiben, wie in `world-map.ts` und
   `pattern-defs.ts`. Markierungen für Auswahl, Ziel und Fokus bleiben doppelt konturiert (Halo + Linie) in Farben
   außerhalb der Spielerpalette.
6. **Tastatur.** Nachbarschaftsnavigation, Tab-Stopp und Fokusmarkierung der Karte bleiben. Jeder neue Knopf ist
   ein `<button>`, Dialoge halten den Fokus und schließen mit Escape, wo ein Abbruch möglich ist.
7. **Reduzierte Bewegung.** Unter `prefers-reduced-motion: reduce` entfallen alle Bewegungen; Zustände (Farbe,
   Kontur, Zahl) wechseln sofort. Der Radarstrahl in B wird dann gar nicht gezeichnet. Würfelergebnisse erscheinen
   ohne Rollphase. Jede Animation lässt sich per Klick überspringen (UI_DESIGN §4).
8. **Kontrast.** Text mindestens 4,5:1 (WCAG 2.2 AA). Die Nebentext-Farben der Entwürfe sind darauf ausgelegt,
   wurden aber nicht gemessen: bei der Umsetzung messen und im PR angeben.
9. **Kein Legacy-Code, keine neuen Assets ohne Manifest.** Die Symbole für Infanterie, Kavallerie, Artillerie und
   Joker in `core.js` sind einfache Platzhalter-Pfade. Für die Umsetzung eigene SVG-Symbole zeichnen (als Code im
   Template, kein Asset) oder die vorhandenen `assets/legacy/ui/game_icon_*.png` benutzen (Lizenzstatus `PRÜFEN`).

## 4. Markup- und Klassenvertrag

Die Entwurfs-CSS gestaltet diese Klassen. Die Angular-Templates erzeugen dieselben Klassen, dann lässt sich die CSS
fast unverändert in die Komponenten-SCSS verteilen.

| Bereich | Klassen (Auswahl) | Heute in |
|---|---|---|
| Karte | `svg.map`, `.sea`, `.sea-route`, `.territory` > `.land` + `.pattern`, `.marks` (`.mark-halo`/`.mark` mit `selected`, `target`, `chosen-target`, `focus`, dazu `.mark-outer.focus`), `.fx`, `.badge` > `.badge-body` > `.badge-shadow`, `.badge-bg`, `text.symbol`, `text.count` | `map/world-map.html` |
| Zustände der Karte | `.map.has-hints`, `.territory.can-act`, `.is-source`, `.is-target`, `.hit`, `.conquered`; `.badge.dim`, `.is-source`, `.is-target`, `.bump`; `text.float.plus`/`.minus`; `.attack-arrow`, `.move-arrow` | neu, siehe §5 |
| Kopf | `.status` (`.turn`, `.current`, `.phase-name`), `ol.phases` > `.phase` (`current`, `done`) > `.phase-no`, `.phase-label` | `game/game-page.html` (`header.status`) |
| Aktionsfeld | `.lead`, `.hint`, `.row`, `.btn`, `.btn.primary`, `.stepper` (Knopf, `output`, Knopf), `.ai-thinking .dots` | `game/play-panel.html` |
| Bestand | `dl.inv` (`.inv-quota`), `ul.card-counts`, `ul.continents` > `li` (`complete`) mit `.c-name`, `.c-count`, `.c-bonus`, `.c-bar` | neu (Zahlen liegen in `PlayerView` vor) |
| Mission | `details.mission` | `game-page.html` (`section.mission`) |
| Hand | `ul.hand` > `li` (`--i`, `--n`) > `button.card` (`chosen`, `data-symbol`) mit `.card-icon`, `.card-land`, `.card-type`; `.trade` | `play-panel.html` (`fieldset.cards`) |
| Spieler | `.players` > `.player` (`active`, `eliminated`) mit `.p-token`, `.p-name`, `.p-kind`, `.p-stats`, `.p-share` | `game-page.html` (`table.players`) |
| Protokoll | `ol.log` > `li` (`new`, `--c`) | `game-page.html` (`section.log`) |
| Landinfo | `.info` (`.info-name`, `.info-continent`, `.info-owner`, `.info-armies`) | `game-page.html` (`p.info`) |
| Kampf | `.battle` > `.battle-title`, `.tray` > `.side.attacker`/`.side.defender` (`.side-role`, `.side-land`, `.side-owner`, `.side-armies`, `.dice` > `.die`), `.versus`, `.balance`, `.battle-controls` (`.result`, `.occupy`) | neu, siehe §6 |
| Würfel | `.die[data-value]` mit neun `<i>`; Zustände `idle`, `rolling`, `win`, `lose` | neu |
| Überlagerungen | `.handover`, `.gameover` (`.missions`), `.banner` (`show`) | `game-page.html` |
| Setup | `.setup`, `.title` (`.title-main`, `.title-sub`), `.setup-form`, `.seat`, `.swatches` > `.swatch`, `.seg`, `.rules` > `.rule` | `setup/setup-page.html` |

Farbe eines Spielers kommt immer als CSS-Variable am Element an: `--c` (Spielerfarbe) und `--on-c` (Schwarz oder
Weiß, je nach Helligkeit von `--c`). `body` trägt `--current`/`--on-current` für den Spieler am Zug.

**Semantik geht vor Mockup-Markup.** Wo das heutige Template das bessere Element hat, bleibt es und bekommt nur die
Klassen: die Spielertabelle (`<table>` mit Spaltenköpfen und Status „ausgeschieden“/„Sieger“), die Regel-Auswahl im
Setup (`<select>` mit Beschriftung) und die Farbwahl. Wer stattdessen die Umschalter (`.seg`) und Farbfelder
(`.swatches`) aus dem Mockup baut, macht daraus echte Radiogruppen mit denselben zugänglichen Namen
(„Siegbedingung“, „Kartenwerte“, „Joker“, „Art von Spieler n“, „Farbe von Spieler n“) und passt die E2E-Tests im
selben PR an. Die Tests greifen heute auf `main.game`, `header.status`, `header.status strong`,
`header.status span`, `table.players` (auch die letzte Spalte), `section.battle`, `section.gameover`, `.mission`,
`.mission p`, `.missions li`, `.log`, `[data-territory]`, `app-play-panel`, `#panel-title`, die Knopfbeschriftungen,
die Beschriftungen im Setup (`getByLabel`: „Siegbedingung“, „Kartenwerte“, „Joker“, „Art von Spieler n“,
„Neutrale Armee“) und auf `getByRole('dialog')` zu (`e2e/tests/`). **Achtung:** `getByRole('dialog')` meint heute
nur den Übergabedialog; einige Tests erwarten dort genau 0 oder 1 Treffer. Die Kampfansicht ist ebenfalls ein
Dialog. Die Tests müssen dann den Übergabedialog über seinen Namen suchen
(`getByRole('dialog', { name: /Übergabe/ })`).

## 5. Bewegung und Effekte

Jede Bewegung antwortet auf eine Handlung oder ein Ereignis der Engine. Einzige Ausnahme: der Radarstrahl in B.
Die Werte stehen in der jeweiligen CSS (`@keyframes` und `--t-*`); die Tabelle sagt, wann was läuft.

| Auslöser | Klasse / Element | A · Seekarte | B · Lagezentrum | C · Spielbrett |
|---|---|---|---|---|
| Maus über Land | `.territory:hover .land` | Fläche heller | Fläche heller | Fläche heller |
| Es gibt wählbare Länder (`highlightTargets` nicht leer) | `.map.has-hints`, `.can-act` | übrige Länder blassen zum Papier aus | übrige Länder dunkeln ab | übrige Länder blassen zum Wasser aus |
| Land als Quelle gewählt | `.is-source`, `.mark.selected` | Tuschekontur 5 px mit weißem Halo, Marke invertiert | weiße Kontur mit Lichtschein | Land, Kontur und Spielstein heben sich 7 px (federnd, 300 ms) |
| Mögliche Ziele | `.mark.target`, `.badge.is-target` | Magenta gestrichelt, Striche wandern (900 ms, endlos) | Bernstein gestrichelt, wandert (800 ms) und pulsiert (1,6 s) | Gelb gestrichelt, wandert (700 ms); Spielstein wackelt (900 ms) |
| Ziel gewählt | `.mark.chosen-target`, `.attack-arrow` | Kurslinie zeichnet sich einmal (700 ms), bleibt stehen | leuchtende Linie fließt dauerhaft (600 ms je Durchlauf) | dicker Pfeil schnellt hin (380 ms) |
| Bewegen: Ziel gewählt | `.move-arrow` | wie Angriff, in Tusche | wie Angriff, in Eisblau | wie Angriff, in Weiß |
| `armiesPlaced`, `tradeBonusPlaced`, `armiesMoved`, `territoryConquered`, Verlust | `.badge.bump`, `text.float` | Marke wächst kurz (420 ms), Zahl „+3“ steigt auf (1,1 s) | wie A (380 ms), Zahl in Eisblau bzw. Rot | Spielstein hüpft (480 ms), Zahl springt auf |
| `diceRolled`: Verlust auf einem Land | `.territory.hit` | Fläche blitzt weiß (500 ms) | weiß, dann rot (500 ms) | Land rüttelt (420 ms) |
| `territoryConquered` | `.territory.conquered`, Farbwechsel der Fläche | weiß mit Magenta-Kontur, dann neue Farbe (1,4 s; Farbübergang 700 ms) | weiß mit Bernstein-Kontur, dann neue Farbe (1,4 s) | Land fällt von oben aufs Brett und federt nach (900 ms) |
| Würfeln läuft | `.die.rolling` | Würfel drehen und hüpfen, 900 ms | Augen flackern, 800 ms | Würfel fliegen im Bogen mit Drehung, 1000 ms |
| Würfel verglichen | `.die.win` / `.lose` | Magenta-Ring, hebt sich / verblasst | Bernstein-Schein / rot und blass | springt vor mit gelbem Ring / kippt und wird grau |
| Kräfteverhältnis ändert sich | `.balance i` | – | Balken verschiebt sich (600 ms) | – |
| Phasen- oder Zugwechsel | `.banner.show` (1,7 s sichtbar) | Kartusche fährt vom oberen Kartenrand ein (320 ms) | Band öffnet sich quer über die Kartenmitte (600 ms) | Aufkleber klatscht schräg aufs Brett (300 ms, federnd) |
| Neue Protokollzeile | `.log li.new` | kurz magenta unterlegt (700 ms) | gleitet von rechts ein (600 ms) | springt auf (300 ms) |
| Karte gewählt | `.card.chosen` | rückt nach rechts, Magenta-Kante | hebt sich, Bernstein-Schein | Karte richtet sich auf und hebt sich 22 px |
| Knopf gedrückt | `.btn:active` | 1 px nach unten | schrumpft leicht | senkt sich auf den Schatten (3 px) |
| KI am Zug | `.ai-thinking .dots` | drei Punkte blinken nacheinander | wie A | drei Punkte hüpfen |
| Dialog öffnet | Überlagerung | Schleier blendet ein (320 ms) | Konsole fährt von unten ein (280 ms) | Schale springt auf (300 ms, federnd) |

Umsetzungshinweise:

- Die Effektklassen (`hit`, `conquered`, `bump`, `float`) entstehen aus den Ereignissen der letzten
  `StateChangedMessage`, nicht aus einem Vergleich alter und neuer Sicht. Die angezeigte Änderung („+3“, „−2“):
  `armiesPlaced` +`count` auf dem Land; `tradeBonusPlaced` +`armies`; `diceRolled` −`attackerLosses` auf `from`,
  −`defenderLosses` auf `to`; `territoryConquered` +`minArmies` auf `to`, −`minArmies` auf `from`; `armiesMoved` bei
  der Truppenbewegung ±`totalArmies` (bewegte Anzahl), beim Nachrücken aber ist `totalArmies` die **Gesamtzahl** im
  eroberten Land: dort ±(`totalArmies` − `minArmies` des vorangehenden `territoryConquered`). `game-page.ts` reicht sie als Eingabe an `app-world-map` weiter; die Karte setzt
  die Klasse und entfernt sie nach Ablauf der Animation (`animationend`).
- `transform` auf `.badge` würde die Position überschreiben. Deshalb liegt in jeder Marke eine innere Gruppe
  `.badge-body`; nur sie wird bewegt.
- Der Würfel ist ein 3×3-Raster mit neun `<i>`; `data-value` blendet die passenden Augen ein (`base.css`). Der
  Würfel hat `role="img"` und den Wert als zugänglichen Namen.
- Die Ansage (`.banner`) ist in der Umsetzung rein dekorativ (`aria-hidden="true"`). Angesagt wird weiterhin über
  die vorhandene Live-Region (`announcement()`); sonst liest ein Screenreader alles doppelt.
- Während die KI zieht, schweigen die Live-Regionen wie bisher (UI_DESIGN §1). Effekte auf der Karte laufen auch
  bei KI-Zügen.
- B braucht `backdrop-filter`. Ohne Unterstützung bleibt die Fläche lesbar, weil `--glass` zu 84 % deckt.
- Der Flachwassersaum in A (`filter: url(#coast)`) liegt auf der ganzen Ländergruppe und wird bei jeder
  Farbänderung neu berechnet. Wenn das beim Erobern ruckelt: den Saum einmalig als eigene, unveränderliche Ebene
  unter die Länder legen (Kopie der Pfade mit breiter heller Kontur).

## 6. Was über reines Umgestalten hinausgeht

| Thema | Heute | Im Entwurf | Hinweis |
|---|---|---|---|
| Kampf | Würfelwahl im Aktionsfeld, letzter Wurf als Zeile (`section.battle`) | eigene Kampfansicht mit beiden Ländern, Würfeln und Nachrück-Regler | steht so schon in UI_DESIGN §2. Neue Komponente. Öffnet über den Knopf „Kampf beginnen“, sobald Quelle und Ziel gewählt sind (wie im Mockup); „Würfeln“ sendet `attack`; das Ergebnis kommt aus `diceRolled`; bei Phase `occupy` erscheint der Regler mit `occupation.minArmies`/`maxArmies`; „Rückzug“ hebt nur die Auswahl auf. Die Rollphase läuft, solange `busy()` gilt, mindestens aber die Dauer aus §5. Verteidigerwürfel sind automatisch (ADR-0005) |
| Phasenleiste | Phase als Text | drei Schritte Verstärken, Angreifen, Bewegen | reine Anzeige; weicht von UI_DESIGN §2 ab (dort Phasen-Buttons oben rechts): Phasenwechsel bleiben Knöpfe im Aktionsfeld („Angriff beenden“, „Zug beenden“). `occupy` zählt zu Angreifen, `forcedTrade` zu Verstärken, `initialPlacement` zeigt statt der Leiste „Startaufstellung“ |
| Kontinent-Übersicht | fehlt | Besitz je Kontinent mit Bonus | reine Anzeige aus `PlayerView.territories` und `map.logic.continents`. Mit E-22 aufgenommen (F-62) |
| Ansage bei Phasenwechsel | fehlt | `.banner` | dekorativ, siehe §5 |
| Dimmen nicht wählbarer Länder | fehlt | `.has-hints` | aus `highlightTargets()`, keine neue Logik |
| Angriffs- und Bewegungspfeil | fehlt | `.attack-arrow`, `.move-arrow` | Kurve zwischen den Markenpositionen, Formel in `core.js` → `arrowPath()` |
| Kontinentnamen auf der Karte | fehlt | nur A | Positionen in `a-seekarte.html` (`continentLabels`) |

Im Mockup vereinfacht und **so nicht zu übernehmen**: Der Tauschwert ist fest 8, der Knopf „Zum Angriff“ ist
erfunden (die Engine wechselt die Phase selbst), Startaufstellung, Pflichttausch, Bonusland beim Tausch,
Fehlermeldungen und Verbindungsstatus kommen nicht vor. Für sie gilt: Texte und Abläufe aus `play-panel.html` und
`game-page.html` bleiben; gestaltet werden sie mit den Bausteinen des Entwurfs (`.lead`, `.hint`, `.row`, `.btn`,
`.stepper`). Fehlermeldungen (`role="alert"`) bekommen das Aktionsfeld-Aussehen mit der Warnfarbe des Entwurfs
(A: Magenta, B: `--danger`, C: Koralle) und ein Symbol, nicht nur Farbe.

## 7. Reihenfolge der Umsetzung

Ein PR je Schritt (AGENTS §2), jeweils mit grünen Unit- und E2E-Tests:

1. **Grundlage:** Variablen in `styles.scss`, Schriften lokal, Spielerfarben des Entwurfs, Knöpfe und Stepper.
   Noch kein neues Layout.
2. **Karte:** `world-map` mit neuem Aussehen, Dekoration unter den Ländern, Marken, Dimmen, Pfeil, Effektklassen.
3. **Partie-Layout:** Raster, Kopf mit Phasenleiste, Spieler, Bestand, Mission, Protokoll, Landinfo, Hand.
4. **Kampfansicht:** neue Komponente mit Würfeln und Nachrück-Regler, Ansage bei Phasenwechsel.
5. **Setup, Übergabe, Ergebnis.** Danach `UI_DESIGN.md` und `FEATURES.md` nachziehen.

Prüfen je PR: Tastaturbedienung der Karte und aller Dialoge, reduzierte Bewegung, Fensterbreite 1000 px bis
1920 px, Kontrast, `ng lint`, `prettier --check`, `ng test`, Playwright.

## 8. Entscheidungen

Mit E-22 (20.11.2026) entschieden: **Entwurf A**. Daraus abgeleitet (Auslegung, siehe DECISIONS E-22):

1. Schriften Spectral und Barlow Semi Condensed statt Roboto, lokal eingebunden.
2. Spielerfarben des Entwurfs werden im Frontend der Farb-ID zugeordnet; `colors.json` bleibt unverändert.
3. Die Kontinent-Übersicht gehört dazu (F-62).
4. Neutrale Armee (E-21, nach den Mockups entstanden, in keinem Mockup gezeigt): neuer Grauwert `#A3ABB0` statt
   `#999999`, auf das Kartenpapier abgestimmt; wie bisher ohne Muster, mit „?“ und außerhalb der Spielerpalette; in Spielerliste und Kampfansicht als „Neutral“ ohne Bestand und Hand.
5. Kein Ton in diesen Schritten (E-22). Für später: `assets/legacy/audio/menuClick.wav` und `menuHover.wav` liegen vor (Lizenzstatus prüfen). In den Entwürfen
   nicht vorgesehen; bei Bedarf eigener Schritt mit Stummschalter.

## 9. Auftrag für die Umsetzung (zum Kopieren)

`<ENTWURF>` durch `a-seekarte`, `b-lagezentrum` oder `c-spielbrett` ersetzen, `<SCHRITT>` durch die Nummer aus §7.

```text
Setze im Angular-Frontend dieses Repositories den UI-Entwurf <ENTWURF> um, und zwar Schritt <SCHRITT> aus
docs/design/UI_ALTERNATIVEN.md §7. Lies zuerst vollständig: AGENTS.md, docs/design/UI_ALTERNATIVEN.md,
docs/requirements/UI_DESIGN.md, docs/design/mockups/<ENTWURF>.html, docs/design/mockups/<ENTWURF>.css und
docs/design/mockups/shared/base.css. Lies docs/design/mockups/shared/core.js nur, um das Markup und die
Zustandsklassen zu verstehen; die Datei ist Demo-Logik und wird nicht übernommen.

Die CSS-Datei des Entwurfs ist die Vorgabe für das Aussehen. Übernimm Farben, Abstände, Schriftgrößen, Radien,
Schatten, @keyframes, Dauern und Verläufe mit ihren Werten. Lege die Variablen aus dem :root-Block in
frontend/src/styles.scss an und verteile die übrigen Regeln auf die SCSS-Dateien der Komponenten. Erfinde keine
eigenen Farben, Effekte oder Abstände; wo der Entwurf zu einem Zustand nichts zeigt, gilt §6 des Dokuments.

Sieh dir den Entwurf an, bevor du schreibst, und vergleiche danach: starte `python -m http.server 8765` in der
Repo-Wurzel und öffne http://127.0.0.1:8765/docs/design/mockups/<ENTWURF>.html mit den Zuständen #setup, #attack,
#battle, #occupy, #fortify, #handover, #ai und #gameover. Stelle deine Umsetzung bei 1440×900 daneben und gleiche
jeden dieser Zustände ab, auch mit eingeschalteter reduzierter Bewegung.

Grenzen: Engine, Server, Protokoll und frontend/src/app/game/interaction.ts bleiben unverändert. Zustand für die
Darstellung leitest du aus PlayerView und den Ereignissen der StateChangedMessage ab (§5). Zugängliche Namen,
Tastaturbedienung der Karte, Symbole und Muster je Sitz sowie die Live-Regionen bleiben erhalten (§3). Schriften
werden lokal eingebunden, nicht von einem fremden Server geladen. Wenn du Markup änderst, auf das die Tests in
e2e/tests zugreifen, passe die Tests im selben PR an (§4).

Fertig ist der Schritt, wenn: der Zustandsvergleich mit dem Mockup stimmt, `ng lint`, `prettier --check`,
`ng test` und die Playwright-Tests grün sind, die Karte und alle Dialoge per Tastatur bedienbar sind, und der PR
nach AGENTS.md §4 ausgefüllt ist. Nenne im PR jede Stelle, an der du vom Entwurf abweichen musstest, mit Grund.
Entscheidungen aus §8, die noch offen sind und deinen Schritt blockieren, dokumentierst du und hältst an
(AGENTS.md §9).
```
