# Roadmap

> Reihenfolge nach `HANDOFF.md` §4. Ab Schritt 2 läuft jeder Schritt über Branch + PR + unabhängiges Review.
> Status: ☐ offen · ◐ in Arbeit · ☑ erledigt (mit PR-Link).

## Phase 2 – Fundament

| Schritt | Branch | Ergebnis | Status |
|---|---|---|---|
| 1 Bootstrap | `main` (einzige Direkt-Ausnahme) | Privates Repo, Hook aktiv | ☑ Bootstrap-Commit `adb5e28`, Hook-Testpush abgewiesen |
| 2 Agent-Regeln | `docs/agents` | `AGENTS.md`, PR-Vorlage | ☑ [#1](https://github.com/FrederikT/conquer-rework/pull/1) |
| 3 Architektur | `docs/architecture` | `ARCHITECTURE.md`, ADR-0001 … 0005 | ☑ [#5](https://github.com/FrederikT/conquer-rework/pull/5) (ersetzt [#2](https://github.com/FrederikT/conquer-rework/pull/2)) |
| 4 Anforderungen | `docs/requirements` | `docs/requirements/*`, `docs/implementation/*`, E-1 … E-9 | ☑ [#3](https://github.com/FrederikT/conquer-rework/pull/3) |
| 5 Lösungsgerüst + CI | `feat/solution-skeleton` | .NET-Solution, Angular-Workspace, GitHub Actions grün | ☑ [#4](https://github.com/FrederikT/conquer-rework/pull/4) |
| 6 Kartendaten | `feat/map-data` | `data/maps/classic/map.json` per Skript, Invarianten-Tests, `assets/legacy/` + Manifest | ☑ [#7](https://github.com/FrederikT/conquer-rework/pull/7); übrige Assets (E-9) in [#10](https://github.com/FrederikT/conquer-rework/pull/10) |

## M1 – Hotseat spielbar

Feature-Branches in dieser Reihenfolge, jeweils mit deterministischen Tests:

| # | Branch | Inhalt | Regeln | Stand |
|---|---|---|---|---|
| 7.1 | `feat/engine-setup` | Spieler 2–6, Reihenfolge, Länderverteilung, Startkontingent | GR-G-01 … GR-G-04, GR-G-06 | ☑ [#11](https://github.com/FrederikT/conquer-rework/pull/11) |
| 7.2 | `feat/engine-reinforce` | Initiale Setzrunde, Verstärkung | GR-G-05, GR-V-01, GR-V-02, GR-V-04 | ☑ [#12](https://github.com/FrederikT/conquer-rework/pull/12) |
| 7.3 | `feat/engine-attack` | Würfel, Kampf, Eroberung, Nachrücken | GR-A-01 … GR-A-06 | ☑ [#13](https://github.com/FrederikT/conquer-rework/pull/13) |
| 7.4 | `feat/engine-fortify` | Truppenbewegung, Zugende; Regressionstest: `ConqueredThisTurn`/`Occupation` sind zu Beginn des Folgezugs zurückgesetzt | GR-B-01 … GR-B-03 | ☑ [#14](https://github.com/FrederikT/conquer-rework/pull/14) |
| 7.5 | `feat/engine-turns` | Zugwechsel (überspringt Ausgeschiedene und künftig neutrale Sitze, auch in der Setzrunde), Ausscheiden, Weltherrschaft | GR-S-01, GR-S-02 | ☑ [#15](https://github.com/FrederikT/conquer-rework/pull/15) |
| 7.6 | `feat/engine-cards` | Karte bei Eroberung am Zugende, Tausch mit steigenden Werten, Tauschpflicht, +2-Bonus, Kartenübergabe bei Eliminierung (E-4); baut auf Zugwechsel und Ausscheiden aus 7.5 auf | GR-V-03, GR-A-07, GR-K-01 … GR-K-05 | ☑ [#16](https://github.com/FrederikT/conquer-rework/pull/16) |
| 7.7a | `feat/app-session` | Anwendungsschicht: GameSession (Version, Idempotenz, ein Schreiber), Sicht-Projektion ohne verdeckte Daten, JSON-Protokoll, Sitzungstokens, Wiederaufnahme | ADR-0002 | ☑ [#17](https://github.com/FrederikT/conquer-rework/pull/17) |
| 7.7b | `feat/server-local-game` | SignalR-Hub, Kartendaten-Endpunkt, SQLite-Snapshot (EF Core), eine lokale Partie Ende-zu-Ende | ADR-0002, ADR-0004 | ☑ [#18](https://github.com/FrederikT/conquer-rework/pull/18) |
| 7.8a | `feat/frontend-client` | GameClient (SignalR, Versionsreihenfolge, Snapshot bei Lücke, Reconnect), Kartendaten, Token-Speicher, Partie-Setup, Partie-Seite | UI_DESIGN §1 | ☑ [#20](https://github.com/FrederikT/conquer-rework/pull/20) |
| 7.8b | `feat/frontend-map` | SVG-Karte mit Farben und Mustern, Einheiten, Seewege, Tastatur und Screenreader | UI_DESIGN §2, §4 | ☑ [#21](https://github.com/FrederikT/conquer-rework/pull/21) |
| 7.8c | `feat/frontend-play` | Phasen und Aktionen, Kampf, Nachrücken, Bewegen, Kartentausch, Übergabebildschirm, Spielende; Server liefert das Frontend aus (NF-13, `Conquer:WebRoot`) | UI_DESIGN §2, §3 | ☑ |
| 7.9 | `test/e2e-hotseat` | Playwright: verkürzte 3-Spieler-Partie mit festem Seed | – | ☑ |

**M1 erreicht (14.11.2026, Schritt 7.9):** vollständig spielbarer Classic-Modus (E-1): 3-Spieler-Hotseat im Browser vom Aufbau bis zum Sieg
durch Weltherrschaft, inklusive Karten, E2E-Test grün. Für M1 wird je Regeloption nur der Standard implementiert.

## M2 – Missionen und Regeloptionen (E-10 … E-16)

| # | Branch | Inhalt | Regeln | Stand |
|---|---|---|---|---|
| 8.0 | `docs/m2-decisions` | Entscheidungen E-8 (Name), E-10 … E-15, Regeln und Roadmap | – | ☑ [#25](https://github.com/FrederikT/conquer-rework/pull/25) |
| 8.1 | `feat/display-name` | Anzeigename „Risiko - die bib Version“, Auswahl „KI“ im Setup ausgeblendet | E-8, E-13 | ☑ [#26](https://github.com/FrederikT/conquer-rework/pull/26) |
| 8.2 | `feat/engine-missions` | Missionsvergabe, Prüfung nach jeder angenommenen Aktion und bei Zugbeginn, Weltherrschaft zusätzlich, Sicht nur auf die eigene Mission, Aufdecken bei Spielende | GR-S-03 … GR-S-06, GR-S-08 … GR-S-10 | ☑ [#27](https://github.com/FrederikT/conquer-rework/pull/27) |
| 8.3 | `feat/engine-card-options` | Feste Tauschwerte, Joker | GR-K-03, GR-K-06, GR-K-07 | ☑ [#28](https://github.com/FrederikT/conquer-rework/pull/28) |
| 8.4 | `feat/frontend-options` | Regeloptionen im Setup und am Hub, Missions-Panel, Aufdecken bei Spielende, E2E mit Missionen | E-11, E-12 | ☑ [#29](https://github.com/FrederikT/conquer-rework/pull/29) |

**M2 erreicht (15.11.2026, Schritt 8.4):** Missionsmodus, feste Tauschwerte und Joker im Setup wählbar und im Browser spielbar sind,
mit Engine-Tests je Regel und einem E2E-Test einer Missionspartie.

## M3 – Einfache KI (AI.md, E-10, E-17 … E-20)

| # | Branch | Inhalt | Regeln | Stand |
|---|---|---|---|---|
| 9.1 | `feat/ai-simple` | KI-Kern Stufe „Einfach“ (`SimpleAi`) nur auf Basis der Sitzsicht, 100 KI-gegen-KI-Partien, Zeitbudget | AI.md | ☑ [#32](https://github.com/FrederikT/conquer-rework/pull/32) |
| 9.2 | `feat/ai-server` | KI-Züge auf dem Server mit Pause, KI-Sitze nicht von Clients spielbar, mindestens ein Mensch, leichte Missionskenntnis | E-17 … E-20 | ☑ [#33](https://github.com/FrederikT/conquer-rework/pull/33) |
| 9.3 | `feat/frontend-ai` | Auswahl „KI“ im Setup (mindestens ein Mensch), Anzeige „(KI)“ und „Die KI ist am Zug“, keine Aktionen für KI-Sitze, E2E gegen KI | E-20 | ☑ |
| 9.4 | `feat/neutral-army` | Neutrale Armee bei 2 Spielern, im Setup wählbar | E-5, E-10, E-21, GR-G-07 | ☑ [#37](https://github.com/FrederikT/conquer-rework/pull/37) |

**M3 erreicht (19.11.2026, Schritt 9.4):** einfache KI im Spielablauf und im Setup wählbar, neutrale Armee bei 2
Spielern, 100 KI-gegen-KI-Partien und E2E-Tests gegen KI und mit Neutralen.

## Gestaltung „Seekarte“ (E-22, F-61, F-62)

Umsetzung von Entwurf A nach [`docs/design/UI_ALTERNATIVEN.md`](../design/UI_ALTERNATIVEN.md) §7. Nur Frontend;
Engine, Server und Protokoll bleiben unverändert.

| # | Branch | Inhalt | Vorgabe | Stand |
|---|---|---|---|---|
| 10.0 | `docs/ui-entwuerfe` | Drei Entwürfe als Mockups, Umsetzungs-Spezifikation, Entscheidung E-22 | UI_ALTERNATIVEN | ☑ [#39](https://github.com/FrederikT/conquer-rework/pull/39) |
| 10.1 | `feat/ui-seekarte-basis` | Gestaltungsvariablen, Schriften lokal, Spielerfarben des Entwurfs, Knöpfe und Stepper | §3, §7.1 | ☑ [#41](https://github.com/FrederikT/conquer-rework/pull/41) |
| 10.2 | `feat/ui-seekarte-karte` | Karte: Kartennetz, Kompassrose, Küstensaum, Marken, Dimmen, Kurslinie, Effekte aus Ereignissen | §5, §7.2 | ☑ [#43](https://github.com/FrederikT/conquer-rework/pull/43) |
| 10.3 | `feat/ui-seekarte-partie` | Partie-Layout: Kopf mit Phasenleiste, Bestand mit Kontinenten, Mission, Hand, Spieler, Protokoll, Landinfo | §4, §6, §7.3 | ☑ [#44](https://github.com/FrederikT/conquer-rework/pull/44) |
| 10.4 | `feat/ui-seekarte-kampf` | Kampfansicht mit Würfeln und Nachrück-Regler, Ansage bei Phasenwechsel | §5, §6, §7.4 | ☑ [#45](https://github.com/FrederikT/conquer-rework/pull/45) |
| 10.5 | `feat/ui-seekarte-setup` | Setup, Übergabe, Ergebnis; UI_DESIGN nachziehen | §7.5 | ☑ [#46](https://github.com/FrederikT/conquer-rework/pull/46) |

## M4 – Online mit getrennten Geräten (F-03 … F-11, F-52)

| # | Branch | Inhalt | Stand |
|---|---|---|---|
| 11.1 | `feat/lobby-server` | Lobby im Speicher mit Einladungscode, Liste, Farbwahl, Leiter, Bereitschaft, Start; Mitgliedstoken werden Sitzungstoken (ADR-0006); Aufräumen verwaister Lobbys | ☑ [#47](https://github.com/FrederikT/conquer-rework/pull/47) |
| 11.2 | `feat/lobby-ui` | „Online spielen“ (Link im Setup), Lobby anlegen, beitreten (Code, Liste), Lobby-Ansicht, Wechsel in die Partie; E2E mit zwei Browsern | ☑ [#48](https://github.com/FrederikT/conquer-rework/pull/48) |
| 11.3 | `feat/chat` | Chat in Lobby und Partie (Längen- und Ratenlimit, F-10) | ☑ [#49](https://github.com/FrederikT/conquer-rework/pull/49) |
| 11.4 | `feat/connection-limit` | Limit für den Verbindungsaufbau je Adresse, IPv6 als /64 (MULTIPLAYER §6) | ☑ [#50](https://github.com/FrederikT/conquer-rework/pull/50) |

## M5 – Wiederverbinden und Vertretung (F-37, F-53 … F-55)

| # | Branch | Inhalt | Stand |
|---|---|---|---|
| 12.1 | `feat/absent-takeover` | KI spielt den Zug eines abwesenden Menschen, solange andere warten (F-55) | ☑ [#51](https://github.com/FrederikT/conquer-rework/pull/51) |
| 12.2 | `feat/reconnect` | Wiederverbinden ohne Neuladen, Hinweis bei Verbindungsverlust, eigene Partien fortsetzen (F-37, F-53) | ☑ [#52](https://github.com/FrederikT/conquer-rework/pull/52) |

## M6 – Politur (F-01, F-02, F-31 … F-36, F-56, F-57)

| # | Branch | Inhalt | Stand |
|---|---|---|---|
| 13.1 | `feat/title-rules-credits` | Titelbildschirm mit Menü und eigenen Partien, Setup auf `/new`, Regelseite, Credits (F-01, F-02, F-56) | ☑ [#53](https://github.com/FrederikT/conquer-rework/pull/53) |
| 13.2 | `feat/settings-audio` | Einstellungen (Musik, Klänge, Lautstärke, Animationen) gespeichert; Musik und Klänge erst nach Nutzerinteraktion (F-33, F-34, F-36) | ☑ [#54](https://github.com/FrederikT/conquer-rework/pull/54) |
| 13.3 | `feat/transitions` | Bildschirmübergänge und Kampfanimation, überspringbar und mit `prefers-reduced-motion` (F-31, F-32) | ☑ [#55](https://github.com/FrederikT/conquer-rework/pull/55) |
| 13.4 | `feat/a11y` | Barrierefreiheit abschließen: automatische Prüfung im E2E, Kontrast, Fokus, Live-Regionen (F-57) | ☑ [#56](https://github.com/FrederikT/conquer-rework/pull/56) |

## Nach M6 – restliche Optionen und Entscheidungen vom 30.11. und 01.12.2026 (F-57, F-58, F-60, F-63)

| # | Branch | Inhalt | Stand |
|---|---|---|---|
| 14.1 | `feat/fortify-options` | Bewegungsregeln „Nachbarland“ und „beliebig viele Einzelschritte“ (Legacy) im Setup und in der Lobby, KI und Hervorhebung je Regel (F-58, E-3) | ☑ [#57](https://github.com/FrederikT/conquer-rework/pull/57) |
| 14.2 | `feat/system-actions`, `feat/ai-stall` | Systemaktionen (ADR-0007); festhängender KI-Sitz: Zwangszugende, beim 4. Zwangszugende in Folge Aufgabe (E-25, E-30, E-31, GR-S-11 … GR-S-13) | ☑ [#64](https://github.com/FrederikT/conquer-rework/pull/64), [#65](https://github.com/FrederikT/conquer-rework/pull/65) |
| 14.3 | `test/axe-core` | `@axe-core/playwright` in den E2E-Prüfungen zur Barrierefreiheit (F-57, E-27); Fund: Chat-Log nahm der Liste die Semantik | ☑ [#62](https://github.com/FrederikT/conquer-rework/pull/62) |
| 14.4 | `feat/manual-defense` | Manuelle Verteidigerwahl online mit 30 s Zeitlimit (F-58, E-28, ADR-0005, GR-A-08); aufgeteilt in Engine, Server, Oberfläche | ☑ [#67](https://github.com/FrederikT/conquer-rework/pull/67), [#68](https://github.com/FrederikT/conquer-rework/pull/68) |
| 14.5 | `feat/pause` | Pause in Online-Partien: Anfrage mit Dauer, Zustimmung, vorzeitiges Weiter nur mit allen, danach jeder; Zeitlimits ruhen (F-63, E-32) | ☑ [#70](https://github.com/FrederikT/conquer-rework/pull/70), [#71](https://github.com/FrederikT/conquer-rework/pull/71), [#72](https://github.com/FrederikT/conquer-rework/pull/72), [#73](https://github.com/FrederikT/conquer-rework/pull/73) |
| 14.6 | `feat/turn-timer` | Zug-Timer als Lobby-Option (aus, 2, 5, 10 Minuten), Zugende bei Ablauf (F-60, E-33, GR-S-14) | ☑ [#77](https://github.com/FrederikT/conquer-rework/pull/77), [#78](https://github.com/FrederikT/conquer-rework/pull/78) |

## Danach

Alle Meilensteine (M1 … M6) und die Schritte 14.1 … 14.6 sind erledigt. Weitere Schritte entstehen nur aus neuen
Entscheidungen des Projektinhabers (`docs/requirements/DECISIONS.md`) oder aus Issues. Außerhalb der Tabellen vor M4
erledigt: Missbrauchsschutz und Aufbewahrung (Issue #19, [#31](https://github.com/FrederikT/conquer-rework/pull/31)).
