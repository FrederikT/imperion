# Spielmodi

| Modus | Beschreibung | Meilenstein |
|---|---|---|
| **Hotseat** | Ein Browser steuert alle menschlichen Sitze nacheinander. Läuft über den Server (aktive Verbindung nötig, vom Projektinhaber akzeptiert) | M1 |
| **Gegen KI** | Hotseat mit einem oder mehreren KI-Sitzen | M3 |
| **Online** | Jeder Mensch an eigenem Gerät, Lobby mit Einladungscode, KI-Sitze möglich | M4 |

## Siegbedingungen

| Variante | Beschreibung | Meilenstein |
|---|---|---|
| Weltherrschaft | Alle 42 Länder besitzen (GR-S-02) | M1 |
| Missionen | Geheime Mission erfüllen (GR-S-03 … GR-S-06) | M2 |

Nach Fertigstellung von M2 ist der Standard für neue Partien **Missionen** (deutsche Classic-Ausgabe),
Weltherrschaft bleibt wählbar.

## Regeloptionen (`RuleSet`)

| Option | Werte | Standard |
|---|---|---|
| `Victory` | `WorldDomination`, `Missions` | `WorldDomination` (bis M2), dann `Missions` |
| `Fortify` | `AdjacentOnce`, `ConnectedOnce`, `Unlimited` | `AdjacentOnce` |
| `CardValues` | `Fixed`, `Escalating` | `Fixed` |
| `DefenderDice` | `AutomaticMax`, `Manual` | `AutomaticMax` |
| `InitialPlacementPerTurn` | 1 … 5 | 1 |

Regeloptionen werden beim Partiestart festgelegt und sind danach unveränderlich (Teil des Snapshots).
