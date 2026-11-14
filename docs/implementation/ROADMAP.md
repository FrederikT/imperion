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

## Danach

| MS | Inhalt |
|---|---|
| M2 | Missionsmodus (GR-S-03 … GR-S-06), weitere Regeloptionen (`GAME_MODES.md`: feste Tauschwerte, Joker, Neutrale, manuelle Verteidigung) |
| M3 | Einfache KI |
| M4 | Online-Lobby, Chat, getrennte Geräte |
| M5 | Reconnect, Wiederaufnahme, KI-Übernahme |
| M6 | Politur: Audio, Einstellungen, Übergänge, Regelseite, Credits, Barrierefreiheit vervollständigen |
