"""Erzeugt data/maps/classic/map.json, data/maps/antike/map.json und data/themes/classic/colors.json.

Quelle: docs/analysis/data/classic-map.legacy.json (Legacy-Commit 05d1969f) für Logik, Namen und Farben.
Die Geometrie (Gebietsumrisse, Marken, Seewege) kommt aus tools/map-data/geometry/classic.json; die Datei erzeugt
tools/map-data/generate-geometry.py aus Natural-Earth-Küsten. Die Legacy-Umrisse werden nur noch geprüft, nicht
übernommen.
Nur Standardbibliothek. Idempotent: zweiter Lauf erzeugt byte-identische Dateien.

    python -I tools/map-data/build-map.py            # schreibt die Dateien
    python -I tools/map-data/build-map.py --check    # Exit 1, wenn die Dateien nicht aktuell sind
"""

from __future__ import annotations

import json
import math
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "docs" / "analysis" / "data" / "classic-map.legacy.json"
MAP_OUT = ROOT / "data" / "maps" / "classic" / "map.json"
COLORS_OUT = ROOT / "data" / "themes" / "classic" / "colors.json"
GEOMETRY = Path(__file__).resolve().parent / "geometry" / "classic.json"
ANTIKE_GEOMETRY = Path(__file__).resolve().parent / "geometry" / "antike.json"
ANTIKE_OUT = ROOT / "data" / "maps" / "antike" / "map.json"

# Antike (VORSCHLAG, DECISIONS E-34): eigene Gebiete und Boni, gleiche Kontinent-IDs und Missionen wie classic.
# Reihenfolge = legacyId 1 … 42; Kartensymbole reihum Infanterie, Kavallerie, Artillerie (je 14).
ANTIKE_BONUS = {"north-america": 5, "south-america": 3, "europe": 5, "africa": 3, "asia": 7, "australia": 2}
ANTIKE_TERRITORIES = [
    ("beringia", "north-america", "Beringia"), ("thule", "north-america", "Thule"),
    ("groenland", "north-america", "Grænland"), ("vinland", "north-america", "Vinland"),
    ("clovis", "north-america", "Clovis"), ("cahokia", "north-america", "Cahokia"),
    ("anahuac", "north-america", "Anahuac"), ("mayab", "north-america", "Mayab"),
    ("muisca", "south-america", "Muisca"), ("marajoara", "south-america", "Marajoara"),
    ("tawantinsuyu", "south-america", "Tawantinsuyu"), ("tupinamba", "south-america", "Tupinambá"),
    ("araukanien", "south-america", "Araukanien"),
    ("britannia", "europe", "Britannia"), ("scandia", "europe", "Scandia"), ("hispania", "europe", "Hispania"),
    ("gallia", "europe", "Gallia"), ("germania", "europe", "Germania"), ("italia", "europe", "Italia"),
    ("graecia", "europe", "Graecia"), ("sarmatia", "europe", "Sarmatia"),
    ("mauretania", "africa", "Mauretania"), ("aegyptus", "africa", "Aegyptus"), ("aksum", "africa", "Aksum"),
    ("wagadu", "africa", "Wagadu"), ("kongo", "africa", "Kongo"), ("zimbabwe", "africa", "Zimbabwe"),
    ("mesopotamia", "asia", "Mesopotamia"), ("arabia", "asia", "Arabia"), ("persis", "asia", "Persis"),
    ("bactria", "asia", "Baktrien"), ("scythia", "asia", "Skythien"), ("hyperborea", "asia", "Hyperborea"),
    ("xiongnu", "asia", "Xiongnu"), ("serica", "asia", "Serica"), ("maurya", "asia", "Maurya"),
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

# Missionsfarben im Legacy-Text -> Farb-ID aus playerColors
MISSION_COLOR_WORDS = {"roten": 2, "gelben": 1, "blauen": 4, "rosafarbenen": 6, "schwarzen": 5, "grünen": 3}

CONTINENT_WORDS = {
    "Nordamerika": "north-america", "Südamerika": "south-america", "Europa": "europe",
    "Afrika": "africa", "Asien": "asia", "Australien": "australia",
}


# ---------------------------------------------------------------- SVG-Geometrie

_TOKEN = re.compile(r"[MmLlHhVvCcSsQqTtAaZz]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")
_ARGS = {"M": 2, "L": 2, "H": 1, "V": 1, "C": 6, "S": 4, "Q": 4, "T": 2, "A": 7, "Z": 0}


def path_points(d: str, steps: int = 24) -> list[list[tuple[float, float]]]:
    """Zerlegt einen SVG-Pfad in Polygone (je Teilpfad) mit abgetasteten Kurven und Bögen."""
    raw = _TOKEN.findall(d)
    tokens: list[str] = []
    # Flags in Bögen können ohne Trenner geschrieben sein ("a1,1,0,011,1" -> 0,0,1,1). Wir expandieren
    # sie, indem wir bei A/a die Ziffernfolgen an den Flag-Positionen einzeln aufspalten.
    j = 0
    cmd = None
    argpos = 0
    while j < len(raw):
        t = raw[j]
        if t.isalpha():
            cmd = t
            argpos = 0
            tokens.append(t)
            j += 1
            continue
        if cmd in ("A", "a") and argpos % 7 in (3, 4) and len(t) > 1 and t.isdigit():
            tokens.append(t[0])
            raw[j] = t[1:]
            argpos += 1
            continue
        tokens.append(t)
        argpos += 1
        j += 1

    polys: list[list[tuple[float, float]]] = []
    cur: list[tuple[float, float]] = []
    x = y = sx = sy = 0.0
    last_ctrl: tuple[float, float] | None = None
    last_cmd = ""
    i = 0
    cmd = ""
    while i < len(tokens):
        if tokens[i].isalpha():
            cmd = tokens[i]
            i += 1
            if cmd in "Zz":
                if cur:
                    polys.append(cur)
                cur = []
                x, y = sx, sy
                last_cmd = "Z"
                continue
        up = cmd.upper()
        rel = cmd.islower()
        n = _ARGS[up]
        a = [float(v) for v in tokens[i:i + n]]
        if len(a) < n:
            raise ValueError(f"Unvollständige Argumente für {cmd} in Pfad")
        i += n
        ox, oy = (x, y) if rel else (0.0, 0.0)
        if up == "M":
            if cur:
                polys.append(cur)
            x, y = a[0] + ox, a[1] + oy
            sx, sy = x, y
            cur = [(x, y)]
            cmd = "l" if rel else "L"  # Folgepaare nach M sind implizite Linien
            last_ctrl = None
        elif up == "L":
            x, y = a[0] + ox, a[1] + oy
            cur.append((x, y))
            last_ctrl = None
        elif up == "H":
            x = a[0] + (x if rel else 0.0)
            cur.append((x, y))
            last_ctrl = None
        elif up == "V":
            y = a[0] + (y if rel else 0.0)
            cur.append((x, y))
            last_ctrl = None
        elif up in ("C", "S"):
            if up == "C":
                c1 = (a[0] + ox, a[1] + oy)
                c2 = (a[2] + ox, a[3] + oy)
                end = (a[4] + ox, a[5] + oy)
            else:
                c1 = (2 * x - last_ctrl[0], 2 * y - last_ctrl[1]) if last_cmd in "CS" and last_ctrl else (x, y)
                c2 = (a[0] + ox, a[1] + oy)
                end = (a[2] + ox, a[3] + oy)
            p0 = (x, y)
            for k in range(1, steps + 1):
                t = k / steps
                mt = 1 - t
                cur.append((
                    mt ** 3 * p0[0] + 3 * mt * mt * t * c1[0] + 3 * mt * t * t * c2[0] + t ** 3 * end[0],
                    mt ** 3 * p0[1] + 3 * mt * mt * t * c1[1] + 3 * mt * t * t * c2[1] + t ** 3 * end[1],
                ))
            last_ctrl = c2
            x, y = end
        elif up in ("Q", "T"):
            if up == "Q":
                c = (a[0] + ox, a[1] + oy)
                end = (a[2] + ox, a[3] + oy)
            else:
                c = (2 * x - last_ctrl[0], 2 * y - last_ctrl[1]) if last_cmd in "QT" and last_ctrl else (x, y)
                end = (a[0] + ox, a[1] + oy)
            p0 = (x, y)
            for k in range(1, steps + 1):
                t = k / steps
                mt = 1 - t
                cur.append((mt * mt * p0[0] + 2 * mt * t * c[0] + t * t * end[0],
                            mt * mt * p0[1] + 2 * mt * t * c[1] + t * t * end[1]))
            last_ctrl = c
            x, y = end
        elif up == "A":
            end = (a[5] + ox, a[6] + oy)
            cur.extend(_arc(x, y, a[0], a[1], a[2], int(a[3]), int(a[4]), end[0], end[1], steps))
            x, y = end
            last_ctrl = None
        last_cmd = up
    if cur:
        polys.append(cur)
    return polys


def _arc(x1, y1, rx, ry, phi_deg, large, sweep, x2, y2, steps):
    """Endpunkt- in Mittelpunktparametrisierung umrechnen (SVG 1.1, Anhang F.6.5) und abtasten."""
    if rx == 0 or ry == 0 or (x1 == x2 and y1 == y2):
        return [(x2, y2)]
    rx, ry = abs(rx), abs(ry)
    phi = math.radians(phi_deg % 360)
    cp, sp = math.cos(phi), math.sin(phi)
    dx, dy = (x1 - x2) / 2, (y1 - y2) / 2
    x1p = cp * dx + sp * dy
    y1p = -sp * dx + cp * dy
    lam = (x1p * x1p) / (rx * rx) + (y1p * y1p) / (ry * ry)
    if lam > 1:
        s = math.sqrt(lam)
        rx, ry = rx * s, ry * s
    num = rx * rx * ry * ry - rx * rx * y1p * y1p - ry * ry * x1p * x1p
    den = rx * rx * y1p * y1p + ry * ry * x1p * x1p
    coef = math.sqrt(max(0.0, num / den)) if den else 0.0
    if large == sweep:
        coef = -coef
    cxp = coef * rx * y1p / ry
    cyp = -coef * ry * x1p / rx
    cx = cp * cxp - sp * cyp + (x1 + x2) / 2
    cy = sp * cxp + cp * cyp + (y1 + y2) / 2

    def ang(ux, uy, vx, vy):
        a = math.atan2(ux * vy - uy * vx, ux * vx + uy * vy)
        return a

    t1 = ang(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry)
    dt = ang((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry)
    if not sweep and dt > 0:
        dt -= 2 * math.pi
    elif sweep and dt < 0:
        dt += 2 * math.pi
    pts = []
    for k in range(1, steps + 1):
        t = t1 + dt * k / steps
        ex, ey = rx * math.cos(t), ry * math.sin(t)
        pts.append((cp * ex - sp * ey + cx, sp * ex + cp * ey + cy))
    pts[-1] = (x2, y2)
    return pts


def build_missions(missions, continent_slugs):
    out = []
    for m in missions:
        text = m["legacyText"]
        color = next((cid for word, cid in MISSION_COLOR_WORDS.items() if f"den {word} Armeen" in text), None)
        if color is not None:
            fallback = int(re.search(r"Befreien Sie (\d+) Länder ihrer Wahl\.$", text).group(1))
            out.append({"id": m["id"], "type": "eliminateColor", "colorId": color,
                        "fallback": {"type": "territories", "count": fallback, "minArmiesEach": 1}})
            continue
        count = re.match(r"Befreien Sie (\d+) Länder Ihrer Wahl", text)
        if count:
            min_armies = re.search(r"mind\. (\d+) Armeen", text)
            out.append({"id": m["id"], "type": "territories", "count": int(count.group(1)),
                        "minArmiesEach": int(min_armies.group(1)) if min_armies else 1})
            continue
        found = sorted(((text.index(w), slug) for w, slug in CONTINENT_WORDS.items() if w in text))
        if not found:
            raise ValueError(f"Mission {m['id']} nicht erkannt: {text}")
        conts = [slug for _, slug in found]
        assert all(c in continent_slugs for c in conts)
        out.append({"id": m["id"], "type": "continents", "continents": conts,
                    "plusAnyContinent": "3. Kontinent Ihrer Wahl" in text})
    return out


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

    # Geometrie: Transformation wie JavaFX (Gruppe um Mittelpunkt skaliert, Layout-Bounds nach relocate)
    polys = {c["id"]: path_points(c["svgPath"]) for c in countries}
    xs = [p[0] for ps in polys.values() for poly in ps for p in poly]
    ys = [p[1] for ps in polys.values() for poly in ps for p in poly]
    bb = (min(xs), min(ys), max(xs), max(ys))
    tr = src["legacyRenderTransform"]
    s = tr["mapGroupScale"]
    rx, ry = tr["mapGroupRelocate"]
    cx, cy = (bb[0] + bb[2]) / 2, (bb[1] + bb[3]) / 2
    tx, ty = rx + cx - bb[0] - s * cx, ry + cy - bb[1] - s * cy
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
            "missions": build_missions(src["missions"], {k["id"] for k in continents}),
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
                "pathBounds": [round(v, 2) for v in bb],
                "translate": [round(tx, 2), round(ty, 2)],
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
                "missions": {str(m["id"]): m["legacyText"] for m in src["missions"]},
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
            "note": "Generiert, nicht von Hand ändern. Gebiete, Namen und Boni sind ein VORSCHLAG (E-34).",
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
                "missions": de["missions"],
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
        lg = m["logic"]
        print(f"{m['id']}: {len(lg['territories'])} Länder, {len(lg['edges'])} Kanten, "
              f"{len(m['geometry']['seaRoutes'])} Seewege, Labels außerhalb: {m['geometry']['labelsOutsideTerritory']}")
    return rc


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
