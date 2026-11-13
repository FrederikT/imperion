# Offene und getroffene Produktentscheidungen

> Herkunft: `HANDOFF.md` §5 und `docs/analysis/LEGACY_ANALYSIS.md` §12.
> **Status-Werte:** `ENTSCHIEDEN` (vom Projektinhaber bestätigt) · `VORSCHLAG` (begründete Standardentscheidung.
> Der Projektinhaber hat am 13.11.2026 angeordnet, Vorschläge als Arbeitsgrundlage zu verwenden und nur bei
> tatsächlicher Blockade zu unterbrechen. Die gebündelte Abfrage wurde am 13.11.2026 gestellt, Antwort steht aus)
> · `OFFEN` (blockiert einen Schritt, Antwort nötig).
>
> Regeloptionen sind im `RuleSet` der Engine konfigurierbar, sodass eine spätere Änderung einer
> Entscheidung keinen Umbau erfordert.

| # | Thema | Status | Entscheidung | Blockiert |
|---|---|---|---|---|
| E-1 | Regelwerk | **ENTSCHIEDEN** (13.11.2026) | Vorhandene (implementierte + in den Daten beabsichtigte) Regeln, ergänzt um fehlende Regeln des klassischen Risiko, sodass ein vollständig spielbares Spiel entsteht. Jede Abweichung vom Legacy-Ist-Stand steht in `GAME_RULES.md` §9 | – |
| E-2 | Verstärkung | VORSCHLAG | `max(3, ⌊Länder/3⌋)` + Kontinentboni + Kartentausch | Schritt 7.2 |
| E-3 | Truppenbewegung | VORSCHLAG | Eine Bewegung pro Zug von einem eigenen Land in ein **angrenzendes** eigenes Land; mindestens 1 Einheit bleibt. Optionen `AdjacentOnce` (Standard), `ConnectedOnce`, `Unlimited` (Legacy) | Schritt 7.4 |
| E-4 | Karten | VORSCHLAG | 42 Karten ohne Joker (Daten), feste Tauschwerte nach deutscher Classic-Ausgabe: 3× Infanterie = 4, 3× Kavallerie = 6, 3× Artillerie = 8, je eine = 10; +2 Einheiten, wenn ein getauschtes Kartenland dem Spieler gehört. Option `Escalating` (4, 6, 8, 10, 12, 15, +5) | nach M1 |
| E-5 | 2 Spieler | VORSCHLAG | Wie Legacy: 2 Spieler à 40 Einheiten, ohne neutrale Armee. Neutrale als spätere Option | Schritt 7.1 (GR-G-06; Vorschlag reicht als Arbeitsgrundlage) |
| E-6 | Verteidigerwürfel | VORSCHLAG | Automatisch `min(2, Truppen)`; manuelle Wahl als spätere Option (ADR-0005) | Schritt 7.3 |
| E-7 | Einseitige Nachbarschaften | VORSCHLAG | Korrigieren (3↔13, 19↔17), per Skript und Test abgesichert (ADR-0003) | Schritt 6 |
| E-8 | Name/Branding/Veröffentlichung | VORSCHLAG | Arbeitstitel „CONQUER“, Repo `conquer-rework` (Umbenennen auf GitHub jederzeit möglich). „Risiko“ wird nicht als Produktname verwendet. Keine Veröffentlichung ohne gesonderte Freigabe | Schritt 1 (nur Repo-Name) |
| E-9 | Assets mit Status PRÜFEN | VORSCHLAG | Ins **private** Repo übernehmen, mit Herkunftsvermerk und Status `PRÜFEN` im Manifest. Vor jeder Veröffentlichung klären oder ersetzen | Schritt 6 (Asset-Teil) |

## Begründungen

**E-1.** Vom Projektinhaber entschieden. Der reine Ist-Stand (Variante a) ergibt ein Spiel ohne Ende. Die Daten
(Boni, Karten, Missionen) zeigen die beabsichtigten Regeln; fehlende Werte kommen aus den klassischen Regeln.

**E-2.** Die konstante 9 ist ein Platzhalter (LEGACY_ANALYSIS R-05) und macht Kontinentboni (R-20) bedeutungslos.
Die Classic-Formel ist bekannt, fair skalierend und nutzt die vorhandenen Bonusdaten.

**E-3.** Unbegrenzte Einzelschritte (R-10) machen Verteidigung trivial nachrüstbar und verlängern Züge.
„Eine Bewegung in ein angrenzendes Land“ entspricht dem klassischen Regelwerk und bleibt nah am Legacy, das ebenfalls
nur Nachbarn kannte. Die komfortablere Variante „verbunden“ (spätere US-Ausgaben) ist als
Option vorgesehen. Alle drei Varianten sind einfach in der Engine abbildbar.

**E-4.** Die Daten enthalten genau 42 Karten 14/14/14 ohne Joker (R-21). Ohne Joker sind feste Werte stabiler,
und die deutsche Classic-Ausgabe (Regelbasis laut R-24) nutzt feste Werte. Eskalation bleibt als Option für Online-Partien.

**E-5.** Legacy-Tabelle (R-03) sieht 40 für 2 Spieler vor. Neutrale Armeen erhöhen die Komplexität von KI und UI
und werden erst nach M1 als Option ergänzt.

**E-6.** Siehe ADR-0005: Online würde jede manuelle Verteidigerwahl den Angriff blockieren.

**E-7.** Beide Kanten sind in der Standardkarte beidseitig; einseitige Kanten sind Datenfehler.

**E-8.** Rechtsfrage, keine technische. „CONQUER“ ist der Legacy-Titel (Logo A-31). Der Repo-Name ist nicht
endgültig; GitHub leitet nach einer Umbenennung weiter.

**E-9.** Für ein privates Repo unkritisch; Musik (CC BY 4.0) ist ohnehin frei mit Nennungspflicht (Credits-Screen).
Ungeklärt sind Teamgrafiken und SVG-Geometrie; vor Veröffentlichung ist Klärung oder Neuzeichnung nötig. Gleiches gilt
für die Missionstexte der Legacy-Daten, die vermutlich dem Original-Wortlaut folgen: vor Veröffentlichung neu formulieren.

## Weitere offene Punkte (keine Produktentscheidung, aber gemeldet)

| # | Punkt | Status |
|---|---|---|
| X-1 | Der übergeordnete Projektauftrag („VPR Rework – Projektauftrag für autonome Coding-Agents“, zitiert als §5–§8) liegt nicht im Übergabepaket. `AGENTS.md` wurde aus `HANDOFF.md` abgeleitet und muss gegen §6/§8 abgeglichen werden | OFFEN |
| X-2 | Arbeitsordner heißt `RisikoRework`, nicht `Risiko-Rework` wie in HANDOFF §3 | dokumentiert, keine Auswirkung |
| X-3 | Legacy-Ordner `../VPR` steht auf `05d1969f`, identisch mit dem Referenz-Commit. Arbeitskopie hat `core.autocrlf=true`: Dateien immer per `git show` lesen (CSV-Hash weicht im Arbeitsverzeichnis ab, im Git-Objekt stimmt er) | geprüft |
| X-4 | GitHub CLI `gh` ist auf dem Arbeitsrechner nicht installiert bzw. nicht angemeldet → Schritt 1 (Repo anlegen, Push) blockiert | GELÖST 13.11.2026: `gh` 2.104.0 per winget installiert, Projektinhaber angemeldet; privates Repo `conquer-rework` angelegt |
