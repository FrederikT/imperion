# UI-Design

> Grundaufbau nach Legacy (LEGACY_ANALYSIS §8), umgesetzt als Web-UI. Legacy-CSS (`style.css`) nur als Referenz.

## 1. Screens
Titel → (Neue Partie: Hotseat-Setup | Online: Lobby erstellen/beitreten → Lobby) → Partie → Ergebnis. Dazu Regeln,
Einstellungen, Credits. Anzeigename: „Risiko - die bib Version“ (E-8).
- **Titel** (`/`, F-01, Schritt 13.1): Titelfeld mit Kartennetz wie im Setup, Schriftzug blendet ein (nicht bei
  `prefers-reduced-motion`); rechts das Hauptmenü „Neue Partie an diesem Gerät“ (`/new`), „Online spielen“,
  „Spielregeln“ (`/rules`), „Credits“ (`/credits`) und darunter „Deine Partien auf diesem Gerät“ mit „Fortsetzen“ und
  „Vergessen“ (F-37). **Spielregeln:** eigene Kurzfassung von `GAME_RULES.md` (F-02). **Credits:** Musik, Schriften,
  Herkunft (Klassenprojekt VPR) und Markenhinweis (F-56).
- **Einstellungen** (`/settings`, F-36, Schritt 13.2): Musik, Klänge bei Knöpfen, Lautstärke, Animationen „wie im
  System“ oder „reduziert“; gespeichert auf dem Gerät. Ton startet erst nach der ersten Bedienung. Unten links auf
  jeder Seite ein Knopf „Musik an/aus“ (`aria-pressed`, F-34; die Seiten lassen unten Platz), in der Partie in der
  Kopfzeile; Menümusik außerhalb, Spielmusik in der Partie.
- **Online spielen** (M4): eigener Name; „Lobby anlegen“ (Farbe, in der Liste zeigen) oder „Beitreten“ per
  Einladungscode bzw. aus der Liste offener Lobbys. **Lobby:** Einladungscode, Sitze mit Marke, Farbe und Status
  (Leitung, bereit, KI), eigene Farbe und „Bereit“; die Leitung ändert Regeln, fügt KI-Sitze hinzu, entfernt Sitze und
  startet. Nach dem Start wechseln alle Geräte in die Partie, jedes mit seinem Sitz und ohne Übergabe. Chat in der Lobby
  und in der Online-Partie (rechte Leiste, nicht im Hotseat).
- **Setup:** Spieler, Farben, Art (Mensch oder KI, mindestens ein Mensch, E-20); Regeloptionen Siegbedingung,
  Kartenwerte, Joker (E-12); bei 2 Spielern zusätzlich „Neutrale Armee“ (E-21). Die Neutralen erscheinen grau mit „?“
  ohne Muster und als „(neutrale Armee)“ in der Spielertabelle.
- **Partie mit KI:** KI-Sitze tragen „(KI)“ in Kopfzeile und Spielertabelle; ist eine KI am Zug, zeigt das
  Aktionsfeld „Die KI ist am Zug …“ ohne Bedienelemente. Übergaben gibt es nur zwischen Menschen. Während die KI zieht,
  zeigt ein Gerät mit mehreren menschlichen Sitzen keine Hand und keine Mission (Zuschauersicht), und die
  Live-Regionen schweigen; das Protokoll enthält alle KI-Züge, angesagt wird der nächste menschliche Zugbeginn.

## 2. Partie-Layout (Gestaltung „Seekarte“, E-22, Schritte 10.1 … 10.5)
Raster aus Kopf, linker Leiste, Karte und rechter Leiste; Vorlage `docs/design/mockups/a-seekarte.*`, Umsetzung und
Abweichungen in `docs/design/UI_ALTERNATIVEN.md`.
- **Kopf:** Zug, aktiver Spieler (Marke mit Farbe und Symbol, Name, „KI“), Phase; rechts die **Phasenleiste**
  Verstärken → Angreifen → Bewegen als reine Anzeige (`occupy` zählt zu Angreifen, Pflichttausch zu Verstärken,
  Startaufstellung und Spielende ohne Leiste). Phasenwechsel bleiben Knöpfe im Aktionsfeld („Angriff beenden“,
  „Zug beenden“), nicht wie früher geplant Phasen-Buttons oben rechts.
- **Linke Leiste:** Bestand (zu setzen, Länder, Einheiten, Karten je Symbol nur für das handelnde Gerät,
  Kontinent-Übersicht mit Besitz und Bonus, F-62), geheime Mission (aufklappbar), Hand als Karteikarten mit Tausch.
- **Karte** zentral mit Gradteilung: 42 SVG-Länder in Spielerfarbe mit Muster, Einheiten-Marken mit Symbol, Seewege,
  Kartennetz, Kompassrose, Kontinentnamen mit Bonus. Wählbare Länder bleiben kräftig, die übrigen treten zurück;
  Kurslinie von der Auswahl zum Ziel; Effekte aus den Ereignissen (Zahl steigt auf, Treffer, Eroberung).
- **Unter der Karte:** Aktionsfeld (Texte und Knöpfe der Phase) und Info zum fokussierten/überfahrenen Land.
- **Rechte Leiste:** Spielertabelle (Länderanteil als Balken, aktiver Sitz markiert) und Ereignisprotokoll (F-59);
  online zusätzlich Chat.
- **Kampfansicht** (Dialog): beide Länder mit Besitzer und Einheiten, Würfelwahl des Angreifers, Würfel mit
  Rollphase und Wertung je Paar, danach Nachrück-Regler (GR-A-06). Öffnet über „Kampf beginnen“, „Rückzug“ hebt die
  Auswahl auf.
  Die Rollphase zeigt 3D-Würfel (E-36, F-66, ADR-0010), die über den Dialog rollen und auf den Serverwerten liegen
  bleiben; Angriff Tusche mit Papier-Augen wie der 2D-Würfel, Verteidigung Magenta (ohne Rand hebt sich die
  Kartenfarbe nicht vom Dialog ab). Die Eroberung
  erscheint erst nach dem Wurf. Ohne WebGL2 oder bei reduzierter Bewegung bleibt die 2D-Rollphase.
- **Ansage:** Kartusche am oberen Kartenrand bei Phasen- und Zugwechsel, rein dekorativ (angesagt wird über die
  Live-Region).
- **Übergabe:** deckender Schleier mit Spielermarke und „Ich bin …“; **Ergebnis:** Dialog mit Sieger und
  aufgedeckten Missionen, „Neue Partie“ und „Karte ansehen“ (auch Escape); „Ergebnis zeigen“ unter der Karte holt ihn
  zurück.
- Unter 1200 px Breite: Karte über die volle Breite, die Leisten darunter.
- **Setup:** Titelfeld mit Kartennetz links („Risiko“ / „die bib Version“), Formular rechts mit Sitzen (Marke, Name,
  Farbe, Art), Regeln und „Partie starten“; unter 1000 px einspaltig.

## 3. Interaktion
- Klick auf eigenes Land → Auswahl; gültige Ziele werden hervorgehoben (Nachbarn bzw. erreichbare Länder).
- Zahlenwahl über Stepper/Schieberegler statt freier Texteingabe (vermeidet F-4).
- Hotseat: Übergabebildschirm zwischen Zügen menschlicher Spieler, damit Karten/Missionen verdeckt bleiben.
- Missionsmodus: eigene Mission im Missions-Panel (nach der Übergabe, nicht in der Startaufstellung, in der die Sitze ohne Übergabe wechseln); bei Spielende alle Missionen aufgedeckt (E-11). Missionstexte entstehen aus den strukturierten Daten, nicht aus den Legacy-Texten (E-9).

## 4. Barrierefreiheit (Anforderung, kein Legacy)
- Karte per Tastatur bedienbar: Tab/Pfeiltasten zwischen Ländern (Nachbarschaftsnavigation), Enter wählt.
- Jedes Land hat einen zugänglichen Namen: „Alaska, Spieler Rot, 5 Einheiten“.
- Spieler zusätzlich zur Farbe per Symbol/Muster unterscheidbar; Kontrast WCAG 2.2 AA für Texte.
- `prefers-reduced-motion` oder die Einstellung „Animationen reduziert“ (`data-motion="reduce"`) reduziert Animationen;
  alle Animationen überspringbar. Seitenwechsel blenden kurz über (View Transitions, F-32) und entfallen dann ganz.
- Dunkles Design (E-35, F-65): Einstellung „Darstellung“ wie im System (`prefers-color-scheme`), hell oder dunkel;
  setzt `data-theme="dark"` bzw. `"light"`; vor dem Start der App greift `prefers-color-scheme` per CSS. Es tauscht nur die Variablen in `styles.scss` (`--paper`, `--ink`, `--card`, `--halo`,
  `--on-magenta` …); Komponenten nutzen keine festen Weißwerte mehr. Texte ≥ 4,5:1, Spielerfarben unverändert.
- Live-Region für Ereignisse (Würfelergebnis, Eroberung).

## 5. Grafiken
Legacy-Grafiken aus `assets/legacy/` als visuelle Grundlage (E-9; Lizenzstatus laut Manifest, `PRÜFEN` nur intern),
Web-Varianten per Skript erzeugt. Die Engine kennt keine Grafiken (ADR-0003).
Schrift (E-22, Schritt 10.1): Spectral für Überschriften und Barlow Semi Condensed für Text, beide SIL Open Font
License, lokal über die `@fontsource`-Pakete eingebunden (kein fremder Server), nicht aus der Legacy-Historie.
Antike Karte (E-34): Uncial Antiqua für Überschriften und Namen, EB Garamond für Text (ebenfalls SIL OFL,
`@fontsource`), dazu Pergamentfarben, Windrose, Kartusche und lateinische Meeresnamen; die Partie-Seite setzt dafür
`data-map-style="antike"` am Wurzelelement.
