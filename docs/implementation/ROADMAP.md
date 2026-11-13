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
| 6 Kartendaten | `feat/map-data` | `data/maps/classic/map.json` per Skript, Invarianten-Tests, `assets/legacy/` + Manifest | ◐ PR offen; PRÜFEN-Assets warten auf E-9 |

## M1 – Hotseat spielbar

Feature-Branches in dieser Reihenfolge, jeweils mit deterministischen Tests:

| # | Branch | Inhalt | Regeln |
|---|---|---|---|
| 7.1 | `feat/engine-setup` | Spieler 2–6, Reihenfolge, Länderverteilung, Startkontingent | GR-G-01 … GR-G-04, GR-G-06 |
| 7.2 | `feat/engine-reinforce` | Initiale Setzrunde, Verstärkung | GR-G-05, GR-V-01, GR-V-02, GR-V-04 |
| 7.3 | `feat/engine-attack` | Würfel, Kampf, Eroberung, Nachrücken | GR-A-01 … GR-A-06 |
| 7.4 | `feat/engine-fortify` | Truppenbewegung | GR-B-01 … GR-B-03 |
| 7.5 | `feat/engine-turns` | Zugwechsel, Ausscheiden, Weltherrschaft | GR-S-01, GR-S-02 |
| 7.6 | `feat/server-local-game` | GameSession, SignalR-Hub, SQLite-Snapshot, eine lokale Partie | ADR-0002, ADR-0004 |
| 7.7 | `feat/frontend-map` … `feat/frontend-battle` | Karte, Interaktion, Phasen, Kampf-Overlay | UI_DESIGN |
| 7.8 | `test/e2e-hotseat` | Playwright: verkürzte 3-Spieler-Partie mit festem Seed | – |

**M1 erreicht:** 3-Spieler-Hotseat im Browser vom Aufbau bis zum Sieg, E2E-Test grün.

## Danach

| MS | Inhalt |
|---|---|
| M2 | Karten (GR-V-03, GR-A-07, GR-K-01 … GR-K-05), Missionen (GR-S-03 … GR-S-06), Regeloptionen |
| M3 | Einfache KI |
| M4 | Online-Lobby, Chat, getrennte Geräte |
| M5 | Reconnect, Wiederaufnahme, KI-Übernahme |
| M6 | Politur: Audio, Einstellungen, Übergänge, Regelseite, Credits, Barrierefreiheit vervollständigen |
