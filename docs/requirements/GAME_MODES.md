# Spielmodi

| Modus | Beschreibung | Meilenstein |
|---|---|---|
| **Hotseat** | Ein Browser steuert alle menschlichen Sitze nacheinander. Läuft über den Server (aktive Verbindung nötig, vom Projektinhaber akzeptiert) | M1 |
| **Gegen KI** | Hotseat mit einem oder mehreren KI-Sitzen | M3 |
| **Online** | Jeder Mensch an eigenem Gerät, Lobby mit Einladungscode, KI-Sitze möglich | M4 |

## Siegbedingungen

| Variante | Beschreibung | Meilenstein |
|---|---|---|
| **Weltherrschaft** (Standard, E-1) | Alle 42 Länder besitzen (GR-S-02) | M1 |
| Missionen (Option) | Geheime Mission erfüllen (GR-S-03 … GR-S-06); Daten liegen strukturiert in `map.json` | M2 |

## Regeloptionen (`RuleSet`)

Eine Option ist ein Wert im `RuleSet`; hinter jeder Option steht in der Engine eine austauschbare Regel
(Strategie), sodass weitere Varianten ohne Umbau hinzukommen (`ARCHITECTURE.md` §2.1).

| Option | Werte (implementiert / vorgesehen) | Standard | Entscheidung |
|---|---|---|---|
| `Victory` | `WorldDomination` / `Missions` | `WorldDomination` | E-1 |
| `Fortify` | `ConnectedOnce` / `AdjacentOnce`, `Unlimited` | `ConnectedOnce` | E-3 |
| `CardValues` | `Escalating` (4, 6, 8, 10, 12, 15, +5) / `Fixed` | `Escalating` | E-4 |
| `Jokers` | `None` / `Classic` (2 Joker, ersetzen jedes Symbol) | `None` | E-4 |
| `DefenderDice` | `AutomaticMax` / `Manual`, KI-Strategien | `AutomaticMax` | E-6, ADR-0005 |
| `TwoPlayer` | `NoNeutral` (40 je Spieler) / `NeutralArmy` | `NoNeutral` | E-5 |
| `InitialPlacementPerTurn` | 1 … 5 | 1 | – |

„Vorgesehen“ heißt: Der Wert ist im Modell benannt und die Erweiterungsstelle existiert, die Regel selbst wird
erst bei Bedarf implementiert. Regeloptionen werden beim Partiestart festgelegt und sind danach unveränderlich
(Teil des Snapshots).
