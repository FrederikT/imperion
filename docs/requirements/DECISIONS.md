# Offene und getroffene Produktentscheidungen

> Herkunft: `HANDOFF.md` §5 und `docs/analysis/LEGACY_ANALYSIS.md` §12.
> **Status-Werte:** `ENTSCHIEDEN` (vom Projektinhaber bestätigt) · `VORSCHLAG` (begründete Standardentscheidung als
> Arbeitsgrundlage) · `OFFEN` (blockiert einen Schritt, Antwort nötig).
>
> **Quelle der Entscheidungen E-1 … E-9:** Vorgabe des Projektinhabers vom 14.11.2026, unverändert abgelegt unter
> [`decisions/2026-11-14-E1-E9-UMSETZUNG.md`](decisions/2026-11-14-E1-E9-UMSETZUNG.md). Bei Abweichungen gilt diese Datei.
>
> Regeloptionen sind im `RuleSet` der Engine konfigurierbar, sodass eine spätere Änderung einer
> Entscheidung keinen Umbau erfordert (`ARCHITECTURE.md` §2.1, `GAME_MODES.md`).

| # | Thema | Status | Entscheidung | Umsetzung |
|---|---|---|---|---|
| E-1 | Regelwerk | **ENTSCHIEDEN** (13./14.11.2026) | Legacy-Regeln sind Referenz, aber ohne deren Fehler und Lücken. Fehlendes nach klassischem Risiko ergänzen (Verstärkung, Kontinentboni, Karten, Siegbedingung, vollständige Phasen). Ziel zuerst: **vollständig spielbarer Classic-Modus mit Weltherrschaft**. Missionsdaten bleiben für einen späteren Missionsmodus erhalten. Abweichungen zu Legacy (`GAME_RULES.md` §9) und Classic (§10) dokumentieren | M1 (Schritte 7.1 … 7.9), Missionsmodus M2 |
| E-2 | Verstärkung | **ENTSCHIEDEN** (14.11.2026) | `max(3, ⌊eigene Länder / 3⌋)` + Kontinentboni aus den Stammdaten (5/2/5/3/7/2, geprüft durch MD-2) | Schritt 7.2 (GR-V-01, GR-V-02) |
| E-3 | Truppenbewegung | **ENTSCHIEDEN** (14.11.2026) | Eine freiwillige Bewegung am Zugende zwischen zwei eigenen Ländern über eine **durchgehend verbundene Kette eigener Länder**; im Ausgangsland bleibt mindestens 1 Einheit. Weitere Varianten über austauschbare Bewegungsregel, zunächst nicht implementiert | Schritt 7.4 (GR-B-01 … GR-B-03) |
| E-4 | Karten | **ENTSCHIEDEN** (14.11.2026) | Zunächst ohne Joker (fehlen in den Daten). Klassische Kombinationen, **partieweit steigende Tauschwerte 4, 6, 8, 10, 12, 15, danach jeweils +5**. Karte bei Eroberung, Tauschpflicht bei zu vielen Karten, +2 für ein eigenes Land einer getauschten Karte (klassisch vorgesehen). Joker später ohne Umbau ergänzbar | Schritt 7.6 (GR-K-01 … GR-K-05, GR-V-03, GR-A-07) |
| E-5 | 2 Spieler | **ENTSCHIEDEN** (14.11.2026) | Legacy-Variante: 40 Starteinheiten je Spieler, keine neutrale Armee; bewusst als Abweichung vom Classic dokumentiert (KL-03). Architektur erlaubt später eine Zwei-Spieler-Regel mit neutraler Armee | Schritt 7.1 (GR-G-04, GR-G-06) |
| E-6 | Verteidigerwürfel | **ENTSCHIEDEN** (14.11.2026) | Standard: automatisch die maximal erlaubte Zahl, `min(2, Einheiten)`. Entscheidet die Engine über die Verteidigungsstrategie, **nie der angreifende Client**. Strategie erweiterbar (manuelle Wahl, KI-Strategien) | Schritt 7.3 (GR-A-03, ADR-0005) |
| E-7 | Einseitige Nachbarschaften | **ENTSCHIEDEN** (14.11.2026) | Mittelamerika ↔ Venezuela und Ukraine ↔ Skandinavien korrigieren. Alle Verbindungen per Test auf Konsistenz, Vollständigkeit und Bidirektionalität prüfen | Schritt 6 (umgesetzt), Referenztest aller 83 Kanten |
| E-8 | Name/Branding | **ENTSCHIEDEN** (14.11.2026) | Vorläufiger Projektname „CONQUER“, endgültiger Name folgt. Repo `conquer-rework` bleibt privat. Offizielle Risiko-Marken, Logos und geschütztes Branding nicht ungeprüft für eine Veröffentlichung verwenden | umgesetzt (README, NF-12, NF-16) |
| E-9 | Assets | **ENTSCHIEDEN** (14.11.2026) | Vorhandene Assets möglichst vollständig erhalten. Manifest mit Herkunft, Lizenzstatus und Verwendungszweck. Ungeklärte Rechte bleiben markiert und werden nicht ungeprüft veröffentlicht. Keine Zugangsdaten/Secrets. Grafiken und SVG-Daten sind visuelle Grundlage, **nicht fest an die Engine gekoppelt** | Asset-PR (alle Ressourcen + relevante Historie), Engine liest nur `logic` (ADR-0003) |

## Begründungen und Anmerkungen

**E-1.** Der reine Ist-Stand ergibt ein Spiel ohne Ende. Die Daten (Boni, Karten, Missionen) zeigen die
beabsichtigten Regeln; fehlende Werte kommen aus den klassischen Regeln. Gegenüber dem Stand vom 13.11.2026
neu: Karten gehören zum ersten spielbaren Stand (M1), der Missionsmodus folgt danach als Option.

**E-2.** Die konstante 9 im Legacy ist ein Platzhalter (R-05) und macht Kontinentboni (R-20) bedeutungslos.
Die Bonuswerte der Stammdaten entsprechen dem klassischen Brett.

**E-3.** Der Projektinhaber hat die Variante „verbundene Kette“ gewählt. Sie entspricht neueren Classic-Ausgaben;
ältere Ausgaben erlauben nur den Zug in ein Nachbarland (KL-08). Der frühere Vorschlag `AdjacentOnce` ist damit
ersetzt und bleibt nur als mögliche spätere Variante im Modell.

**E-4.** Der frühere Vorschlag „feste Werte“ ist ersetzt. Steigende Werte sind partieweit (ein gemeinsamer
Zähler für alle Spieler). Die Tauschpflicht gilt ab 5 Handkarten zu Beginn der Verstärkung und nach einer
Eliminierung ab 6 Karten (GR-V-03, GR-K-05).

**E-5.** Legacy-Tabelle (R-03) sieht 40 für 2 Spieler vor. Neutrale Armeen erhöhen die Komplexität von KI und UI.

**E-6.** Siehe ADR-0005: Online würde jede manuelle Verteidigerwahl den Angriff blockieren.

**E-7.** Beide Kanten sind in der Standardkarte beidseitig; einseitige Kanten sind Datenfehler.

**E-8.** „CONQUER“ ist der Legacy-Titel (Logo A-31). GitHub leitet nach einer Umbenennung des Repos weiter.

**E-9.** Für ein privates Repo unkritisch. Musik ist CC BY 4.0 (Credits-Screen Pflicht). Ungeklärt sind
Teamgrafiken, Klänge und SVG-Geometrie (Status `PRÜFEN`); vor einer Veröffentlichung ist Klärung oder Neuzeichnung
nötig. Gleiches gilt für die Missionstexte der Legacy-Daten: vor Veröffentlichung neu formulieren. Nicht übernommen
werden Code und Binärbibliotheken (JDBC-Treiber, `style.css`, Javadoc) und die Schrift aus der Historie (frisch aus
offizieller Quelle beziehen).

## Weitere offene Punkte (keine Produktentscheidung, aber gemeldet)

| # | Punkt | Status |
|---|---|---|
| X-1 | Der übergeordnete Projektauftrag („VPR Rework – Projektauftrag für autonome Coding-Agents“, zitiert als §5–§8) liegt nicht im Übergabepaket. `AGENTS.md` wurde aus `HANDOFF.md` abgeleitet und muss gegen §6/§8 abgeglichen werden | OFFEN |
| X-2 | Arbeitsordner heißt `RisikoRework`, nicht `Risiko-Rework` wie in HANDOFF §3 | dokumentiert, keine Auswirkung |
| X-3 | Legacy-Ordner `../VPR` steht auf `05d1969f`, identisch mit dem Referenz-Commit. Arbeitskopie hat `core.autocrlf=true`: Dateien immer per `git show` lesen (CSV-Hash weicht im Arbeitsverzeichnis ab, im Git-Objekt stimmt er) | geprüft |
| X-4 | GitHub CLI `gh` ist auf dem Arbeitsrechner nicht installiert bzw. nicht angemeldet → Schritt 1 (Repo anlegen, Push) blockiert | GELÖST 13.11.2026: `gh` 2.104.0 per winget installiert, Projektinhaber angemeldet; privates Repo `conquer-rework` angelegt |
