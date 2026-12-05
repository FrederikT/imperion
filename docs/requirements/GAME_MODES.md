# Spielmodi

| Modus | Beschreibung | Meilenstein |
|---|---|---|
| **Hotseat** | Ein Browser steuert alle menschlichen Sitze nacheinander. Läuft über den Server (aktive Verbindung nötig, vom Projektinhaber akzeptiert) | M1 |
| **Gegen KI** | Hotseat mit einem oder mehreren KI-Sitzen, mindestens ein Mensch (E-20); der Server spielt die KI-Sitze (E-17) | M3 |
| **Online** | Jeder Mensch an eigenem Gerät, Lobby mit Einladungscode, KI-Sitze möglich | M4 |

## Siegbedingungen

| Variante | Beschreibung | Meilenstein |
|---|---|---|
| Weltherrschaft (Option; bis E-42 Standard) | Alle 42 Länder besitzen (GR-S-02) | M1 |
| **Missionen** (Standard seit E-42) | Geheime Mission erfüllen (GR-S-03 … GR-S-10); Weltherrschaft gewinnt zusätzlich (E-11); Daten liegen strukturiert in `map.json` | M2 |

## Regeloptionen (`RuleSet`)

Eine Option ist ein Wert im `RuleSet`; hinter jeder Option steht in der Engine eine austauschbare Regel
(Strategie), sodass weitere Varianten ohne Umbau hinzukommen (`ARCHITECTURE.md` §2.1).

| Option | Werte (implementiert / vorgesehen) | Standard | Entscheidung |
|---|---|---|---|
| `Victory` | `WorldDomination` / `Missions` | `Missions` (Setup, Lobby, Server; Engine-`RuleSet` weiter `WorldDomination`) | E-1, E-11, E-42; im Setup wählbar (E-12) |
| `Fortify` | `ConnectedOnce`, `AdjacentOnce` (eine Bewegung in ein Nachbarland), `Unlimited` (Legacy: beliebig viele Einzelschritte zu Nachbarländern, der Zug endet erst mit „Zug beenden“; Schritt 14.1) | `ConnectedOnce` | E-3; im Setup und in der Lobby wählbar |
| `CardValues` | `Escalating` (4, 6, 8, 10, 12, 15, +5) / `Fixed` (M2) | `Escalating` | E-4, E-10; im Setup wählbar (E-12) |
| `Jokers` | `None` / `Classic` (2 Joker, ersetzen jedes Symbol, M2) | `None` | E-4, E-14; im Setup wählbar (E-12) |
| `DefenderDice` | `AutomaticMax` / `Manual` (GR-A-08) | `AutomaticMax`; Online-Partien immer `Manual` | E-6, E-28, ADR-0005 |
| `TurnTimeLimitMinutes` | 0, 2, 5, 10 (GR-S-14) | 0 (aus) | E-33; nur in der Lobby wählbar |
| `TwoPlayer` | `NoNeutral` (40 je Spieler) / `NeutralArmy` (M3, GR-G-07) | `NoNeutral` | E-5, E-10, E-21; bei 2 Spielern im Setup wählbar |
| `InitialPlacementPerTurn` | 1 … 5 | 1 | – |

„Vorgesehen“ heißt: Der Wert ist im Modell benannt und die Erweiterungsstelle existiert, die Regel selbst wird
erst bei Bedarf implementiert. Regeloptionen werden beim Partiestart festgelegt und sind danach unveränderlich
(Teil des Snapshots).
