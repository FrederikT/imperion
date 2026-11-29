# UI-Design

> Grundaufbau nach Legacy (LEGACY_ANALYSIS §8), umgesetzt als Web-UI. Legacy-CSS (`style.css`) nur als Referenz.

## 1. Screens
Titel → (Neue Partie: Hotseat-Setup | Online: Lobby erstellen/beitreten → Lobby) → Partie → Ergebnis. Dazu Regeln,
Einstellungen, Credits. Anzeigename: „Risiko - die bib Version“ (E-8).
- **Setup:** Spieler, Farben, Art (Mensch oder KI, mindestens ein Mensch, E-20); Regeloptionen Siegbedingung,
  Kartenwerte, Joker (E-12); bei 2 Spielern zusätzlich „Neutrale Armee“ (E-21). Die Neutralen erscheinen grau mit „?“
  ohne Muster und als „(neutrale Armee)“ in der Spielertabelle.
- **Partie mit KI:** KI-Sitze tragen „(KI)“ in Kopfzeile und Spielertabelle; ist eine KI am Zug, zeigt das
  Aktionsfeld „Die KI ist am Zug …“ ohne Bedienelemente. Übergaben gibt es nur zwischen Menschen. Während die KI zieht,
  zeigt ein Gerät mit mehreren menschlichen Sitzen keine Hand und keine Mission (Zuschauersicht), und die
  Live-Regionen schweigen; das Protokoll enthält alle KI-Züge, angesagt wird der nächste menschliche Zugbeginn.

## 2. Partie-Layout (Basis 1920×1080, proportional skaliert)
- **Karte** zentral: 42 SVG-Länder in Spielerfarbe, Einheiten-Badges, Seewege als gestrichelte Linien.
- **Oben links:** aktiver Spieler (Name, Farbe, Symbol), Phase.
- **Links:** Inventar – unverteilte Einheiten, Länderzahl, Karten je Symbol, Missions-Panel (aufklappbar).
- **Oben rechts:** Phasen-Buttons Verstärken / Angreifen / Bewegen / Zug beenden; nur aktiv, wenn erlaubt.
- **Rechts:** Ereignisprotokoll (F-59), online zusätzlich Chat.
- **Unten mittig:** Info zum fokussierten/überfahrenen Land.
- **Kampf-Overlay:** Länderfarben links/rechts, Würfelwahl des Angreifers, Würfel mit Animation, danach
  Nachrück-Schieberegler (GR-A-06).

## 3. Interaktion
- Klick auf eigenes Land → Auswahl; gültige Ziele werden hervorgehoben (Nachbarn bzw. erreichbare Länder).
- Zahlenwahl über Stepper/Schieberegler statt freier Texteingabe (vermeidet F-4).
- Hotseat: Übergabebildschirm zwischen Zügen menschlicher Spieler, damit Karten/Missionen verdeckt bleiben.
- Missionsmodus: eigene Mission im Missions-Panel (nach der Übergabe, nicht in der Startaufstellung, in der die Sitze ohne Übergabe wechseln); bei Spielende alle Missionen aufgedeckt (E-11). Missionstexte entstehen aus den strukturierten Daten, nicht aus den Legacy-Texten (E-9).

## 4. Barrierefreiheit (Anforderung, kein Legacy)
- Karte per Tastatur bedienbar: Tab/Pfeiltasten zwischen Ländern (Nachbarschaftsnavigation), Enter wählt.
- Jedes Land hat einen zugänglichen Namen: „Alaska, Spieler Rot, 5 Einheiten“.
- Spieler zusätzlich zur Farbe per Symbol/Muster unterscheidbar; Kontrast WCAG 2.2 AA für Texte.
- `prefers-reduced-motion` reduziert Animationen; alle Animationen überspringbar.
- Live-Region für Ereignisse (Würfelergebnis, Eroberung).

## 5. Grafiken
Legacy-Grafiken aus `assets/legacy/` als visuelle Grundlage (E-9; Lizenzstatus laut Manifest, `PRÜFEN` nur intern),
Web-Varianten per Skript erzeugt. Die Engine kennt keine Grafiken (ADR-0003).
Schrift (E-22, Schritt 10.1): Spectral für Überschriften und Barlow Semi Condensed für Text, beide SIL Open Font
License, lokal über die `@fontsource`-Pakete eingebunden (kein fremder Server), nicht aus der Legacy-Historie.
