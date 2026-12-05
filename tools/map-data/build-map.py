"""Erzeugt data/maps/classic/map.json, data/maps/antike/map.json und data/themes/classic/colors.json.

Quelle: docs/analysis/data/classic-map.legacy.json (Legacy-Commit 05d1969f) für Logik, Namen und Farben.
Die Geometrie (Gebietsumrisse, Marken, Seewege) kommt aus tools/map-data/geometry/classic.json; die Datei erzeugt
tools/map-data/generate-geometry.py aus Natural-Earth-Küsten. Legacy-Umrisse und
-Missionstexte sind entfernt (E-39).
Nur Standardbibliothek. Idempotent: zweiter Lauf erzeugt byte-identische Dateien.

    python -I tools/map-data/build-map.py            # schreibt die Dateien
    python -I tools/map-data/build-map.py --check    # Exit 1, wenn die Dateien nicht aktuell sind
"""

from __future__ import annotations

import json
import math
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "docs" / "analysis" / "data" / "classic-map.legacy.json"
MAP_OUT = ROOT / "data" / "maps" / "classic" / "map.json"
COLORS_OUT = ROOT / "data" / "themes" / "classic" / "colors.json"
GEOMETRY = Path(__file__).resolve().parent / "geometry" / "classic.json"
ANTIKE_GEOMETRY = Path(__file__).resolve().parent / "geometry" / "antike.json"
ANTIKE_OUT = ROOT / "data" / "maps" / "antike" / "map.json"

# Antike (DECISIONS E-34): eigene Gebiete und Boni, gleiche Kontinent-IDs und Missionen wie classic.
# Reihenfolge = legacyId 1 … 42; Kartensymbole reihum Infanterie, Kavallerie, Artillerie (je 14).
ANTIKE_BONUS = {"north-america": 5, "south-america": 3, "europe": 5, "africa": 3, "asia": 7, "australia": 2}
ANTIKE_TERRITORIES = [
    ("beringia", "north-america", "Beringia"), ("thule", "north-america", "Thule"),
    ("groenland", "north-america", "Grænland"), ("vinland", "north-america", "Vinland"),
    ("clovis", "north-america", "Clovis"), ("cahokia", "north-america", "Cahokia"),
    ("azteken", "north-america", "Aztekenreich"), ("maya", "north-america", "Maya-Staaten"),
    ("muisca", "south-america", "Muisca"), ("marajoara", "south-america", "Marajoara"),
    ("inka", "south-america", "Inkareich"), ("tupinamba", "south-america", "Tupinambá"),
    ("araukanien", "south-america", "Araukanien"),
    ("britannia", "europe", "Britannia"), ("scandia", "europe", "Scandia"), ("hispania", "europe", "Hispania"),
    ("gallia", "europe", "Gallia"), ("germania", "europe", "Germania"), ("roma", "europe", "Roma"),
    ("byzantion", "europe", "Byzantion"), ("sarmatia", "europe", "Sarmatia"),
    ("mauretania", "africa", "Mauretania"), ("aegyptus", "africa", "Aegyptus"), ("aksum", "africa", "Aksum"),
    ("wagadu", "africa", "Wagadu"), ("kongo", "africa", "Kongo"), ("zimbabwe", "africa", "Zimbabwe"),
    ("assyrien", "asia", "Assyrien"), ("sumer", "asia", "Sumer"), ("arabia", "asia", "Arabia"),
    ("persis", "asia", "Persis"), ("scythia", "asia", "Scythia"), ("hyperborea", "asia", "Hyperborea"),
    ("mongolen", "asia", "Mongolisches Reich"), ("serica", "asia", "Serica"), ("maurya", "asia", "Maurya"),
    ("funan", "asia", "Funan"), ("yamato", "asia", "Yamato"),
    ("srivijaya", "australia", "Srivijaya"), ("maluku", "australia", "Maluku"),
    ("terra-australis", "australia", "Terra Australis"), ("aotearoa", "australia", "Aotearoa"),
]
CARD_CYCLE = ("infantry", "cavalry", "artillery")

CONTINENT_IDS = {
    1: "north-america",
    2: "south-america",
    3: "europe",
    4: "africa",
    5: "asia",
    6: "australia",
}

TERRITORY_IDS = {
    1: "alaska", 2: "alberta", 3: "central-america", 4: "eastern-united-states", 5: "greenland",
    6: "northwest-territory", 7: "ontario", 8: "quebec", 9: "western-united-states",
    10: "argentina", 11: "brazil", 12: "peru", 13: "venezuela",
    14: "great-britain", 15: "iceland", 16: "northern-europe", 17: "scandinavia", 18: "southern-europe",
    19: "ukraine", 20: "western-europe",
    21: "congo", 22: "east-africa", 23: "egypt", 24: "madagascar", 25: "north-africa", 26: "south-africa",
    27: "afghanistan", 28: "china", 29: "india", 30: "irkutsk", 31: "japan", 32: "kamchatka",
    33: "middle-east", 34: "mongolia", 35: "siam", 36: "siberia", 37: "ural", 38: "yakutsk",
    39: "eastern-australia", 40: "indonesia", 41: "new-guinea", 42: "western-australia",
}

COLOR_KEYS = {"gelb": "yellow", "rot": "red", "grün": "green", "blau": "blue", "schwarz": "black", "rosa": "pink"}

# Missionen (Inhalt wie in VPR, eigene Struktur; die Legacy-Texte sind entfernt, E-39).
# Farb-IDs wie playerColors: 1 gelb, 2 rot, 3 grün, 4 blau, 5 schwarz, 6 rosa.
_EUROPE_PLUS = [("europe", "australia"), ("europe", "south-america"), ("europe", "africa")]
_TWO = [("asia", "africa"), ("asia", "south-america"), ("north-america", "australia"), ("north-america", "africa")]
_ELIMINATE_COLORS = [2, 1, 4, 6, 5, 3]
MISSIONS = (
    [{"type": "continents", "continents": list(c), "plusAnyContinent": True} for c in _EUROPE_PLUS]
    + [{"type": "continents", "continents": list(c), "plusAnyContinent": False} for c in _TWO]
    + [{"type": "territories", "count": 24, "minArmiesEach": 1},
       {"type": "territories", "count": 18, "minArmiesEach": 2}]
    + [{"type": "eliminateColor", "colorId": c, "fallback": {"type": "territories", "count": 24, "minArmiesEach": 1}}
       for c in _ELIMINATE_COLORS]
)
MISSIONS = [{"id": i + 1, **m} for i, m in enumerate(MISSIONS)]

# Kartenausschnitt aus den früheren Legacy-Umrissen, eingefroren (E-39); die Natural-Earth-Geometrie ist darauf
# abgestimmt (generate-geometry.py). Canvas = translate + scale * Pfadkoordinate.
PATH_BOUNDS = [0.04, 0.0, 1312.98, 863.91]
MAP_TRANSLATE = [369.61, 151.19]


def build(src: dict) -> tuple[dict, dict]:
    countries = sorted(src["countries"], key=lambda c: c["id"])
    by_id = {c["id"]: c for c in countries}
    if set(by_id) != set(TERRITORY_IDS):
        raise ValueError("Länder-IDs passen nicht zur Slug-Tabelle")

    # Kanten: Vereinigung der gerichteten Legacy-Nachbarschaft = Symmetrisierung (E-7, ADR-0003)
    pairs = set()
    for c in countries:
        for n in c["legacyNeighborIds"]:
            if n == c["id"]:
                raise ValueError(f"Selbstkante bei {n}")
            pairs.add(tuple(sorted((TERRITORY_IDS[c["id"]], TERRITORY_IDS[n]))))
    corrections = [{"type": "symmetrizeEdge", "from": TERRITORY_IDS[a["from"]], "to": TERRITORY_IDS[a["to"]],
                    "legacyFrom": a["from"], "legacyTo": a["to"], "decision": "E-7"}
                   for a in src["legacyAsymmetricNeighbors"]]
    edges = sorted([list(p) for p in pairs])

    tr = src["legacyRenderTransform"]
    s = tr["mapGroupScale"]
    rx, ry = tr["mapGroupRelocate"]
    off = tr["seaRouteOffset"]

    continents = [{"id": CONTINENT_IDS[k["id"]], "legacyId": k["id"], "bonus": k["bonus"]}
                  for k in sorted(src["continents"], key=lambda k: k["id"])]
    territories = [{"id": TERRITORY_IDS[c["id"]], "legacyId": c["id"], "continent": CONTINENT_IDS[c["continentId"]],
                    "card": c["cardUnitType"]} for c in countries]

    geo = json.loads(GEOMETRY.read_text(encoding="utf-8"))
    if set(geo["territories"]) != set(TERRITORY_IDS.values()):
        raise ValueError("Geometrie passt nicht zu den Gebieten")
    for r in geo["seaRoutes"]:
        if r["from"] >= r["to"] or (r["from"], r["to"]) not in {tuple(sorted(e)) for e in edges}:
            raise ValueError(f"Seeweg {r['from']}–{r['to']} ist keine Kante")

    sha = src["_source"]["sha256"]
    map_json = {
        "schemaVersion": 1,
        "id": "classic",
        "source": {
            "legacyRepository": src["_source"]["repository"],
            "legacyCommit": src["_source"]["commit"],
            "legacyFiles": src["_source"]["files"],
            "legacyCsvSha256": sha,
            "derivedFrom": "docs/analysis/data/classic-map.legacy.json",
            "generator": "tools/map-data/build-map.py",
            "geometrySource": geo["source"],
            "note": "Generiert, nicht von Hand ändern. Die Geometrie ist eigen erzeugt "
                    "(tools/map-data/generate-geometry.py, Küsten: Natural Earth, gemeinfrei).",
        },
        "corrections": corrections,
        "logic": {
            "continents": continents,
            "territories": territories,
            "edges": edges,
            "missions": MISSIONS,
        },
        "geometry": {
            "legacyRenderTransform": {
                "canvas": tr["canvas"],
                "mapGroupScale": s,
                "mapGroupRelocate": [rx, ry],
                "unitLabelSize": tr["unitLabelSize"],
                "seaRouteOffset": off,
            },
            "derivedMapGroupTransform": {
                "note": "Abgeleitet: Canvas = translate + scale * Pfadkoordinate",
                "pathBounds": PATH_BOUNDS,
                "translate": MAP_TRANSLATE,
                "scale": s,
            },
            "labelsOutsideTerritory": geo["labelsOutsideTerritory"],
            "territories": {t["id"]: geo["territories"][t["id"]] for t in territories},
            "seaRoutes": geo["seaRoutes"],
        },
        "i18n": {
            "de": {
                "continents": {CONTINENT_IDS[k["id"]]: k["legacyName"] for k in src["continents"]},
                "territories": {TERRITORY_IDS[c["id"]]: c["legacyName"] for c in countries},
            }
        },
    }
    colors_json = {
        "schemaVersion": 1,
        "theme": "classic",
        "source": {"legacyCommit": src["_source"]["commit"], "legacyCsvSha256": sha,
                   "generator": "tools/map-data/build-map.py"},
        "colors": [{"id": p["id"], "key": COLOR_KEYS[p["legacyName"]], "hex": p["hex"].upper()}
                   for p in sorted(src["playerColors"], key=lambda p: p["id"])],
        "i18n": {"de": {COLOR_KEYS[p["legacyName"]]: p["legacyName"] for p in src["playerColors"]}},
    }
    return map_json, colors_json


def build_antike(classic: dict) -> dict:
    """Antike Karte: Logik aus der eigenen Geometrie (Landgrenzen + festgelegte Seewege), Missionen wie classic."""
    geo = json.loads(ANTIKE_GEOMETRY.read_text(encoding="utf-8"))
    ids = [t[0] for t in ANTIKE_TERRITORIES]
    if set(geo["territories"]) != set(ids) or len(ids) != len(set(ids)):
        raise ValueError("Antike: Geometrie passt nicht zu den Gebieten")
    edges = sorted(sorted(e) for e in geo["edges"])
    edge_set = {tuple(e) for e in edges}
    for r in geo["seaRoutes"]:
        if (r["from"], r["to"]) not in edge_set:
            raise ValueError(f"Antike: Seeweg {r['from']}–{r['to']} ist keine Kante")
    continents = [dict(c, bonus=ANTIKE_BONUS[c["id"]]) for c in classic["logic"]["continents"]]
    territories = [{"id": tid, "legacyId": i + 1, "continent": cont, "card": CARD_CYCLE[i % 3]}
                   for i, (tid, cont, _) in enumerate(ANTIKE_TERRITORIES)]
    de = classic["i18n"]["de"]
    return {
        "schemaVersion": 1,
        "id": "antike",
        "source": {
            "generator": "tools/map-data/build-map.py",
            "geometrySource": geo["source"],
            "missionsFrom": "classic",
            "note": "Generiert, nicht von Hand ändern. Reiche verschiedener Epochen (E-34).",
        },
        "corrections": [],
        "logic": {
            "continents": continents,
            "territories": territories,
            "edges": edges,
            "missions": classic["logic"]["missions"],
        },
        "geometry": {
            "legacyRenderTransform": classic["geometry"]["legacyRenderTransform"],
            "derivedMapGroupTransform": classic["geometry"]["derivedMapGroupTransform"],
            "labelsOutsideTerritory": geo["labelsOutsideTerritory"],
            "territories": {tid: geo["territories"][tid] for tid in ids},
            "seaRoutes": geo["seaRoutes"],
        },
        "i18n": {
            "de": {
                "continents": de["continents"],
                "territories": {tid: name for tid, _, name in ANTIKE_TERRITORIES},
            }
        },
    }


def dump(obj) -> str:
    return json.dumps(obj, ensure_ascii=False, indent=2) + "\n"


def main(argv: list[str]) -> int:
    check = "--check" in argv
    src = json.loads(SOURCE.read_text(encoding="utf-8"))
    map_json, colors_json = build(src)
    rc = 0
    antike_json = build_antike(map_json)
    for path, obj in ((MAP_OUT, map_json), (COLORS_OUT, colors_json), (ANTIKE_OUT, antike_json)):
        text = dump(obj)
        rel = path.relative_to(ROOT).as_posix()
        if check:
            if not path.exists() or path.read_text(encoding="utf-8") != text:
                print(f"veraltet: {rel} (python -I tools/map-data/build-map.py ausführen)", file=sys.stderr)
                rc = 1
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(text.encode("utf-8"))
            print(f"geschrieben: {rel}")
    for m in (map_json, antike_json):
        # Marken (40×40) dürfen sich nicht überdecken (E-52); 50 = MIN_GAP in generate-geometry.py.
        pos = {k: v["labelPosition"] for k, v in m["geometry"]["territories"].items()}
        keys = sorted(pos)
        for i, a in enumerate(keys):
            for b in keys[i + 1:]:
                if math.dist(pos[a], pos[b]) < 49.5:
                    print(f"{m['id']}: Marken {a} und {b} zu nah ({math.dist(pos[a], pos[b]):.1f})", file=sys.stderr)
                    rc = 1
        lg = m["logic"]
        print(f"{m['id']}: {len(lg['territories'])} Länder, {len(lg['edges'])} Kanten, "
              f"{len(m['geometry']['seaRoutes'])} Seewege, Labels außerhalb: {m['geometry']['labelsOutsideTerritory']}")
    return rc


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
