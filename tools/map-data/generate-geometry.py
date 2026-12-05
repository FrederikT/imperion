"""Erzeugt eigene Kartengeometrie aus gemeinfreien Verwaltungsgrenzen (Natural Earth).

Hintergrund: Die Legacy-Geometrie ist vermutlich vom Spielbrett abgezeichnet (DECISIONS E-23). Diese Geometrie entsteht
neu: Jedes Gebiet ist eine Gruppe echter Staaten und Provinzen aus Natural Earth `ne_10m_admin_1_states_provinces`
(gemeinfrei). Grenzen folgen damit realen Landes- und Provinzgrenzen. `REGIONS` legt die Zuordnung je Karte fest.

Benötigt numpy (nicht Teil der CI). Ergebnis wird eingecheckt und von build-map.py übernommen.

    python -I tools/map-data/generate-geometry.py <ne_10m_admin_1_states_provinces.geojson> classic|antike [--png vorschau.ppm]
"""

from __future__ import annotations

import hashlib
import json
import math
import sys
from collections import deque
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
NE_SHA256 = None  # wird beim Lauf ausgegeben und in die Ausgabe geschrieben

# Zeichenfläche wie bisher (derivedMapGroupTransform): Canvas = translate + scale * Pfadkoordinate
PATH_W, PATH_H = 1313.0, 864.0
TRANSLATE, SCALE = (369.61, 151.19), 0.9
RES = 2  # Rasterzellen je Pfadeinheit
LON0, LAT_MAX, LAT_MIN = -169.0, 84.0, -56.0
BADGE = 40  # Kantenlänge der Einheiten-Marke im Canvas
# Marken, die eine kleine Insel ganz verdecken, ins Meer daneben schieben (Canvas-Einheiten, dx/dy)
LABEL_SHIFT = {"iceland": (0, -36)}
# Marken dürfen sich nicht verdecken (Feedback 05.12.2026, Antike-Mittelmeer): Mittelpunkte mindestens MIN_GAP
# auseinander; weiter als ANCHOR_AFTER verschobene Marken bekommen eine Hinweislinie zum Land (labelAnchor).
MIN_GAP = 50
# Dichte Gebiete: Marke fest ins Meer oder in ein größeres Stück des Landes setzen (Mittelpunkt im Canvas), Hinweislinie
# zum Land. Gilt vor dem Auseinanderschieben.
LABEL_AT: dict[str, dict[str, tuple[int, int]]] = {
    "classic": {},
    "antike": {
        "britannia": (872, 392), "gallia": (874, 445), "hispania": (915, 478), "mauretania": (918, 545),
        "roma": (960, 505), "byzantion": (1005, 482), "aegyptus": (1005, 545), "assyrien": (1055, 460),
        "sumer": (1090, 512),
    },
}
MAX_PUSH = 70
ANCHOR_AFTER = 12
SEA_OFFSET = 20  # Frontend verschiebt Seewege um diesen Wert (legacyRenderTransform.seaRouteOffset)

# Zuordnung je Karte: Gebiet -> Codes. Ein Code ist ISO 3166-2 (Provinz, z. B. "RU-SA") oder ISO-Alpha-3 des Staats
# ("DEU"). Die Provinz schlägt den Staat. Nicht genannte Kleinstaaten und Inseln gehen an das Gebiet des nächsten
# zugeordneten Teils, wenn er höchstens FALLBACK_DEG entfernt ist; sonst entfallen sie.
REGIONS: dict[str, dict[str, list[str]]] = {
    "classic": {
        "alaska": ["US-AK"],
        "northwest-territory": ["CA-YT", "CA-NT", "CA-NU"],
        "greenland": ["GRL"],
        "alberta": ["CA-BC", "CA-AB", "CA-SK"],
        "ontario": ["CA-MB", "CA-ON"],
        "quebec": ["CA-QC", "CA-NL", "CA-NB", "CA-NS", "CA-PE", "SPM"],
        "western-united-states": ["US-WA", "US-OR", "US-CA", "US-NV", "US-ID", "US-MT", "US-WY", "US-UT", "US-CO",
                                  "US-AZ", "US-NM", "US-ND", "US-SD", "US-NE", "US-KS"],
        "eastern-united-states": ["USA"],
        "central-america": ["MEX", "GTM", "BLZ", "HND", "SLV", "NIC", "CRI", "PAN", "CUB", "JAM", "HTI", "DOM", "PRI",
                            "BHS", "USG", "FR-GP", "FR-MQ"],
        "venezuela": ["VEN", "COL", "GUY", "SUR", "FR-GF", "TTO"],
        "peru": ["PER", "ECU", "BOL"],
        "brazil": ["BRA"],
        "argentina": ["ARG", "CHL", "URY", "PRY", "FLK"],
        "iceland": ["ISL"],
        "great-britain": ["GBR", "IRL", "IMN", "GGY", "JEY", "FRO"],
        "scandinavia": ["NOR", "SWE", "FIN", "ALD"],
        "northern-europe": ["DEU", "DNK", "NLD", "BEL", "LUX", "POL", "CZE", "SVK"],
        "western-europe": ["FRA", "ESP", "PRT", "AND", "MCO", "GIB"],
        "southern-europe": ["ITA", "CHE", "LIE", "AUT", "SVN", "HRV", "BIH", "SRB", "MNE", "KOS", "ALB", "MKD", "GRC",
                            "BGR", "HUN", "ROU", "SMR", "VAT", "MLT"],
        "ukraine": ["UKR", "BLR", "MDA", "EST", "LVA", "LTU", "RUS"],
        "north-africa": ["MAR", "SAH", "DZA", "TUN", "MRT", "MLI", "NER", "TCD", "SEN", "GMB", "GNB", "GIN", "SLE",
                         "LBR", "CIV", "BFA", "GHA", "TGO", "BEN", "NGA", "CPV"],
        "egypt": ["EGY", "LBY"],
        "east-africa": ["SDN", "SDS", "ERI", "ETH", "DJI", "SOM", "SOL", "KEN", "UGA", "RWA", "BDI", "TZA"],
        "congo": ["CMR", "CAF", "GNQ", "GAB", "COG", "COD", "AGO", "STP"],
        "south-africa": ["ZMB", "MWI", "MOZ", "ZWE", "BWA", "NAM", "ZAF", "LSO", "SWZ"],
        "madagascar": ["MDG", "COM", "MUS", "FR-RE", "FR-YT"],
        "middle-east": ["TUR", "CYP", "CYN", "ESB", "WSB", "SYR", "LBN", "ISR", "PSX", "JOR", "IRQ", "SAU", "KWT",
                        "QAT", "BHR", "ARE", "OMN", "YEM", "IRN", "GEO", "ARM", "AZE"],
        "afghanistan": ["AFG", "TKM", "UZB", "TJK", "KGZ", "KAZ", "KAB"],
        "ural": ["RU-PER", "RU-SVE", "RU-CHE", "RU-KGN", "RU-TYU", "RU-KHM", "RU-YAN", "RU-OMS", "RU-NVS", "RU-TOM",
                 "RU-ALT", "KZ-VOS"],
        "siberia": ["RU-KYA", "RU-KEM", "RU-KK", "RU-TY", "RU-AL"],
        "yakutsk": ["RU-SA"],
        "irkutsk": ["RU-IRK", "RU-BU", "RU-ZAB", "RU-AMU"],
        "kamchatka": ["RU-KAM", "RU-MAG", "RU-CHU", "RU-KHA", "RU-SAK"],
        "mongolia": ["MNG", "CN-NM", "CN-HL", "CN-JL", "RU-YEV", "RU-PRI"],
        "china": ["CHN", "TWN", "HKG", "MAC", "PRK", "KOR"],
        "india": ["IND", "PAK", "NPL", "BTN", "BGD", "LKA", "KAS"],
        "siam": ["MMR", "THA", "LAO", "KHM", "VNM", "MYS", "SGP", "BRN"],
        "japan": ["JPN"],
        "indonesia": ["IDN", "PHL", "TLS"],
        "new-guinea": ["PNG", "ID-PA", "ID-PB", "SLB"],
        "western-australia": ["AU-WA", "AU-NT"],
        "eastern-australia": ["AUS", "NZL"],
    },
    # Antike (E-34): 8/5/8/6/11/4 Gebiete, gleiche Kontinent-IDs wie classic
    "antike": {
        "beringia": ["US-AK", "CA-YT", "CA-BC"],
        "thule": ["CA-NT", "CA-NU"],
        "groenland": ["GRL"],
        "vinland": ["CA-ON", "CA-QC", "CA-NL", "CA-NB", "CA-NS", "CA-PE", "SPM"],
        "clovis": ["CA-AB", "CA-SK", "CA-MB", "US-WA", "US-OR", "US-CA", "US-NV", "US-ID", "US-MT", "US-WY", "US-UT",
                   "US-CO", "US-AZ", "US-NM", "US-ND", "US-SD", "US-NE", "US-KS"],
        "cahokia": ["USA"],
        "azteken": ["MEX"],
        "maya": ["MX-YUC", "MX-CAM", "MX-ROO", "MX-CHP", "MX-TAB", "GTM", "BLZ", "HND", "SLV", "NIC", "CRI", "PAN",
                  "CUB", "JAM", "HTI", "DOM", "PRI", "BHS", "USG", "FR-GP", "FR-MQ"],
        "muisca": ["COL", "VEN", "TTO"],
        "marajoara": ["GUY", "SUR", "FR-GF", "BR-AM", "BR-PA", "BR-AP", "BR-RR", "BR-AC", "BR-RO", "BR-MA", "BR-TO"],
        "inka": ["PER", "ECU", "BOL", "CL-AP", "CL-TA", "CL-AN", "CL-AT"],
        "tupinamba": ["BRA", "PRY", "URY"],
        "araukanien": ["ARG", "CHL", "FLK"],
        "britannia": ["GBR", "IRL", "IMN", "GGY", "JEY", "FRO"],
        "scandia": ["NOR", "SWE", "FIN", "ALD", "ISL", "DNK"],
        "hispania": ["ESP", "PRT", "AND", "GIB"],
        "gallia": ["FRA", "BEL", "LUX", "NLD", "CHE", "LIE", "MCO"],
        "germania": ["DEU", "POL", "CZE", "AUT", "SVK", "HUN"],
        "roma": ["ITA", "SMR", "VAT", "MLT", "SVN", "HRV"],
        "byzantion": ["GRC", "ALB", "MKD", "BGR", "SRB", "MNE", "KOS", "BIH", "ROU", "TUR", "CYP", "CYN", "ESB",
                      "WSB"],
        "sarmatia": ["UKR", "BLR", "MDA", "EST", "LVA", "LTU", "RUS"],
        "mauretania": ["MAR", "SAH", "DZA", "TUN", "MRT"],
        "aegyptus": ["EGY", "LBY"],
        "aksum": ["SDN", "SDS", "ERI", "ETH", "DJI", "SOM", "SOL", "KEN", "UGA"],
        "wagadu": ["MLI", "NER", "TCD", "SEN", "GMB", "GNB", "GIN", "SLE", "LBR", "CIV", "BFA", "GHA", "TGO", "BEN",
                   "NGA", "CPV"],
        "kongo": ["CMR", "CAF", "GNQ", "GAB", "COG", "COD", "AGO", "STP", "RWA", "BDI"],
        "zimbabwe": ["TZA", "ZMB", "MWI", "MOZ", "ZWE", "BWA", "NAM", "ZAF", "LSO", "SWZ", "MDG", "COM", "MUS", "FR-RE",
                     "FR-YT"],
        "assyrien": ["IRQ", "SYR", "LBN", "ISR", "PSX", "JOR", "GEO", "ARM", "AZE"],
        "sumer": ["IQ-BA", "IQ-BB", "IQ-BG", "IQ-DI", "IQ-DQ", "IQ-KA", "IQ-MA", "IQ-MU", "IQ-NA", "IQ-QA", "IQ-WA",
                  "KWT"],
        "arabia": ["SAU", "QAT", "BHR", "ARE", "OMN", "YEM"],
        "persis": ["IRN", "AFG", "TKM", "UZB", "TJK", "KGZ"],
        "scythia": ["KAZ", "RU-PER", "RU-SVE", "RU-CHE", "RU-KGN", "RU-TYU", "RU-KHM", "RU-YAN", "RU-OMS", "RU-NVS",
                    "RU-TOM", "RU-ALT", "RU-KEM"],
        "hyperborea": ["RU-KYA", "RU-SA", "RU-MAG", "RU-CHU", "RU-KAM", "RU-KHA", "RU-SAK", "RU-AMU"],
        "mongolen": ["MNG", "CN-NM", "CN-HL", "CN-JL", "RU-IRK", "RU-BU", "RU-ZAB", "RU-TY", "RU-KK", "RU-AL", "RU-YEV",
                    "RU-PRI"],
        "serica": ["CHN", "TWN", "HKG", "MAC", "PRK", "KOR"],
        "maurya": ["IND", "PAK", "NPL", "BTN", "BGD", "LKA", "KAS"],
        "funan": ["MMR", "THA", "LAO", "KHM", "VNM", "MYS", "SGP", "BRN"],
        "yamato": ["JPN"],
        "srivijaya": ["IDN"],
        "maluku": ["ID-MA", "ID-MU", "ID-PA", "ID-PB", "ID-SA", "ID-ST", "ID-SN", "ID-SG", "ID-GO", "ID-SR", "PNG",
                   "SLB", "TLS", "PHL"],
        "terra-australis": ["AUS"],
        "aotearoa": ["NZL"],
    },
}
DROP = {"US-HI", "ATA"}  # Hawaii, Antarktis
FALLBACK_DEG = 6.0
# Seewege der Legacy-Karte bleiben gezeichnet, auch wenn die Gebiete jetzt an Land aneinandergrenzen
LEGACY_SEA_ROUTES = [
    ("brazil", "north-africa"), ("east-africa", "madagascar"), ("eastern-australia", "new-guinea"),
    ("egypt", "southern-europe"), ("great-britain", "iceland"), ("great-britain", "scandinavia"),
    ("great-britain", "western-europe"), ("greenland", "iceland"), ("greenland", "quebec"),
    ("iceland", "scandinavia"), ("indonesia", "new-guinea"), ("indonesia", "siam"),
    ("indonesia", "western-australia"), ("japan", "kamchatka"), ("japan", "mongolia"),
    ("madagascar", "south-africa"), ("new-guinea", "western-australia"),
]
# Antike: Seewege werden hier festgelegt (Logik-Kanten = Landgrenzen + diese Paare)
ANTIKE_SEA_ROUTES = [
    ("beringia", "hyperborea"), ("groenland", "thule"), ("groenland", "vinland"), ("groenland", "scandia"), ("thule", "vinland"),
    ("britannia", "gallia"), ("britannia", "germania"), ("britannia", "scandia"), ("hispania", "mauretania"), ("hispania", "roma"),
    ("mauretania", "roma"), ("aegyptus", "byzantion"), ("cahokia", "maya"), ("tupinamba", "wagadu"),
    ("aksum", "arabia"), ("serica", "yamato"), ("mongolen", "yamato"), ("hyperborea", "yamato"),
    ("srivijaya", "terra-australis"), ("maluku", "terra-australis"),
    ("aotearoa", "terra-australis"),
]
SEA_ROUTES = {"classic": LEGACY_SEA_ROUTES, "antike": ANTIKE_SEA_ROUTES}
MIN_ROUTE = 44  # Mindestlänge einer Seeweg-Linie im Canvas, damit sie neben den Marken sichtbar bleibt


# ---------- Projektion (Miller, auf die bisherige Fläche gestreckt) ----------

def _miller(lat: float) -> float:
    return 1.25 * math.log(math.tan(math.pi / 4 + 0.4 * math.radians(lat)))


_YM_MAX, _YM_MIN = _miller(LAT_MAX), _miller(LAT_MIN)


def project(lon: float, lat: float) -> tuple[float, float]:
    """Längen-/Breitengrad -> Pfadkoordinate."""
    lat = max(min(lat, LAT_MAX), LAT_MIN)
    x = (lon - LON0) / 360.0 * PATH_W
    y = (_YM_MAX - _miller(lat)) / (_YM_MAX - _YM_MIN) * PATH_H
    return x, y


def unproject(x: np.ndarray, y: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    lon = x / PATH_W * 360.0 + LON0
    ym = _YM_MAX - y / PATH_H * (_YM_MAX - _YM_MIN)
    lat = np.degrees((np.arctan(np.exp(ym / 1.25)) - math.pi / 4) / 0.4)
    return lon, lat


# ---------- Raster ----------

def rasterize(geojson: dict) -> np.ndarray:
    """Even-odd-Scanline über alle Ringe; Ergebnis: bool[H, W] Land."""
    h, w = int(PATH_H * RES), int(PATH_W * RES)
    rows_all, xs_all = [], []
    for feature in geojson["features"]:
        geom = feature["geometry"]
        polys = geom["coordinates"] if geom["type"] == "MultiPolygon" else [geom["coordinates"]]
        for poly in polys:
            for ring in poly:
                pts = np.asarray(ring, dtype=float)
                if pts[:, 0].mean() < LON0:  # über die Datumsgrenze (Tschukotka) nach rechts
                    pts[:, 0] += 360.0
                lat = np.clip(pts[:, 1], LAT_MIN, LAT_MAX)
                x = (pts[:, 0] - LON0) / 360.0 * PATH_W * RES
                ym = 1.25 * np.log(np.tan(np.pi / 4 + 0.4 * np.radians(lat)))
                y = (_YM_MAX - ym) / (_YM_MAX - _YM_MIN) * PATH_H * RES
                x0, y0, x1, y1 = x[:-1], y[:-1], x[1:], y[1:]
                lo, hi = np.minimum(y0, y1), np.maximum(y0, y1)
                r0 = np.ceil(lo - 0.5).astype(int)
                r1 = np.ceil(hi - 0.5).astype(int)  # Zeilenmitten r+0.5 in [lo, hi)
                n = np.maximum(r1 - r0, 0)
                if n.sum() == 0:
                    continue
                idx = np.repeat(np.arange(len(n)), n)
                start = np.repeat(np.cumsum(n) - n, n)
                rows = r0[idx] + (np.arange(n.sum()) - start)
                yc = rows + 0.5
                t = (yc - y0[idx]) / (y1[idx] - y0[idx])
                rows_all.append(rows)
                xs_all.append(x0[idx] + t * (x1[idx] - x0[idx]))
    rows = np.concatenate(rows_all)
    xs = np.concatenate(xs_all)
    keep = (rows >= 0) & (rows < h)
    rows, xs = rows[keep], xs[keep]
    order = np.lexsort((xs, rows))
    rows, xs = rows[order], xs[order]
    diff = np.zeros((h, w + 1), dtype=np.int32)
    # Paare je Zeile: Position innerhalb der Zeile gerade -> Start, ungerade -> Ende
    first = np.r_[0, np.flatnonzero(np.diff(rows)) + 1]
    pos = np.arange(len(rows)) - np.repeat(first, np.diff(np.r_[first, len(rows)]))
    cols = np.clip(np.ceil(xs - 0.5).astype(int), 0, w)
    np.add.at(diff, (rows, cols), np.where(pos % 2 == 0, 1, -1))
    return np.cumsum(diff, axis=1)[:, :w] > 0


def components(mask: np.ndarray) -> tuple[np.ndarray, int]:
    """4-Nachbarschaft; Rückgabe: Komponentennummer je Zelle (-1 = Wasser)."""
    h, w = mask.shape
    comp = np.full(mask.shape, -1, dtype=np.int32)
    flat = mask.ravel()
    cflat = comp.ravel()
    n = 0
    for start in np.flatnonzero(flat):
        if cflat[start] != -1:
            continue
        cflat[start] = n
        queue = deque([start])
        while queue:
            i = queue.popleft()
            r, c = divmod(i, w)
            for j, ok in ((i - w, r > 0), (i + w, r < h - 1), (i - 1, c > 0), (i + 1, c < w - 1)):
                if ok and flat[j] and cflat[j] == -1:
                    cflat[j] = n
                    queue.append(j)
        n += 1
    return comp, n


def feature_center(feature: dict) -> tuple[float, float]:
    p = feature["properties"]
    return float(p["longitude"]), float(p["latitude"])


def assign(geojson: dict, regions: dict[str, list[str]]) -> tuple[np.ndarray, list[str]]:
    """Rastert jedes Gebiet aus seinen Staaten/Provinzen; Rückgabe: Gebietsindex je Zelle (-1 = Wasser)."""
    ids = list(regions)
    code_to = {code: i for i, tid in enumerate(ids) for code in regions[tid]}
    unknown = sorted(set(code_to) - {f["properties"][k] for f in geojson["features"]
                                      for k in ("iso_3166_2", "adm0_a3")})
    if unknown:
        raise SystemExit(f"Unbekannte Codes: {unknown}")
    per: list[list[dict]] = [[] for _ in ids]
    rest = []
    for f in geojson["features"]:
        p = f["properties"]
        if p["iso_3166_2"] in DROP or p["adm0_a3"] in DROP:
            continue
        i = code_to.get(p["iso_3166_2"], code_to.get(p["adm0_a3"]))
        (rest.append(f) if i is None else per[i].append(f))
    centers = [(feature_center(f), i) for i, fs in enumerate(per) for f in fs]
    for f in rest:  # Kleinstaaten und Inseln ohne Eintrag
        (lon, lat) = feature_center(f)
        (clon, clat), i = min(centers, key=lambda c: (c[0][0] - lon) ** 2 + (c[0][1] - lat) ** 2)
        if math.hypot(clon - lon, clat - lat) <= FALLBACK_DEG:
            per[i].append(f)
    h, w = int(PATH_H * RES), int(PATH_W * RES)
    label = np.full((h, w), -1, dtype=np.int16)
    for i, fs in enumerate(per):
        label[rasterize({"features": fs}) & (label < 0)] = i
    return label, ids


def drop_specks(label: np.ndarray, min_cells: int) -> np.ndarray:
    """Kleinstteile eines Gebiets werden Wasser (auch Splitter an fremder Küste, z. B. Killiniq)."""
    out = label.copy()
    for i in range(int(label.max()) + 1):
        comp, n = components(label == i)
        sizes = np.bincount(comp[comp >= 0], minlength=n)
        out[(comp >= 0) & (sizes[np.maximum(comp, 0)] < min_cells)] = -1
    return out


def land_edges(label: np.ndarray) -> set[tuple[int, int]]:
    pairs = set()
    for a, b in ((label[:-1, :], label[1:, :]), (label[:, :-1], label[:, 1:])):
        m = (a >= 0) & (b >= 0) & (a != b)
        for x, y in set(zip(a[m].tolist(), b[m].tolist())):
            pairs.add((min(x, y), max(x, y)))
    return pairs


# ---------- Vektorisierung mit gemeinsamen Grenzzügen ----------

def trace(label: np.ndarray) -> dict[int, list[list[tuple[float, float]]]]:
    """Ringe je Gebiet aus gemeinsamen Grenzketten (jede Grenze wird einmal vereinfacht)."""
    h, w = label.shape
    pad = np.full((h + 2, w + 2), -1, dtype=np.int32)
    pad[1:-1, 1:-1] = label
    # gerichtete Kanten mit dem Gebiet links (Bildschirmkoordinaten, y nach unten)
    out: dict[tuple[int, int], list[tuple[tuple[int, int], int, int]]] = {}

    def add(p, q, left, right):
        out.setdefault(p, []).append((q, left, right))

    # horizontale Kanten auf Eckzeile r zwischen Zelle (r-1,c) oben und (r,c) unten
    up, down = pad[:-1, 1:-1], pad[1:, 1:-1]
    for r, c in zip(*np.nonzero(up != down)):
        a, b = int(up[r, c]), int(down[r, c])
        add((r, c), (r, c + 1), a, b)  # nach rechts: links = oben (a)
    left_, right_ = pad[1:-1, :-1], pad[1:-1, 1:]
    for r, c in zip(*np.nonzero(left_ != right_)):
        a, b = int(left_[r, c]), int(right_[r, c])
        add((r, c), (r + 1, c), b, a)  # nach unten: links = rechte Zelle (b)
    # ungerichteter Grad je Ecke
    degree: dict[tuple[int, int], int] = {}
    for p, lst in out.items():
        for q, _, _ in lst:
            degree[p] = degree.get(p, 0) + 1
            degree[q] = degree.get(q, 0) + 1
    # Nachfolger in Kettenrichtung: wir laufen ungerichtet und merken links/rechts relativ zur Laufrichtung
    nbrs: dict[tuple[int, int], list[tuple[tuple[int, int], int, int]]] = {}
    for p, lst in out.items():
        for q, left, right in lst:
            nbrs.setdefault(p, []).append((q, left, right))
            nbrs.setdefault(q, []).append((p, right, left))
    used: set[tuple[tuple[int, int], tuple[int, int]]] = set()
    chains: list[tuple[list[tuple[int, int]], int, int]] = []

    def walk(start, first):
        q, left, right = first
        pts = [start, q]
        used.add((start, q))
        used.add((q, start))
        prev = start
        while degree[q] == 2 and q != start:
            nxt = next(n for n in nbrs[q] if n[0] != prev and (q, n[0]) not in used)
            used.add((q, nxt[0]))
            used.add((nxt[0], q))
            prev, q = q, nxt[0]
            pts.append(q)
        return pts, left, right

    nodes = [p for p, d in degree.items() if d != 2]
    for p in nodes:
        for n in nbrs[p]:
            if (p, n[0]) not in used:
                chains.append(walk(p, n))
    for p in list(nbrs):  # geschlossene Schleifen ohne Knoten (Inseln)
        for n in nbrs[p]:
            if (p, n[0]) not in used:
                chains.append(walk(p, n))

    rings: dict[int, list[list[tuple[float, float]]]] = {}
    pieces: dict[int, list[list[tuple[float, float]]]] = {}
    for pts, left, right in chains:
        smooth = smooth_chain([(c / RES, r / RES) for r, c in pts])
        if left >= 0:
            pieces.setdefault(left, []).append(smooth)
        if right >= 0:
            pieces.setdefault(right, []).append(list(reversed(smooth)))
    for t, segs in pieces.items():
        by_start: dict[tuple[float, float], list[list[tuple[float, float]]]] = {}
        for s in segs:
            by_start.setdefault(s[0], []).append(s)
        result = []
        remaining = {id(s): s for s in segs}
        while remaining:
            seg = remaining.pop(next(iter(remaining)))
            by_start[seg[0]].remove(seg)
            ring = list(seg)
            while ring[-1] != ring[0]:
                cands = by_start.get(ring[-1])
                if not cands:
                    break
                nxt = cands.pop()
                remaining.pop(id(nxt), None)
                ring.extend(nxt[1:])
            result.append(ring)
        rings[t] = result
    return rings


def simplify(pts: list[tuple[float, float]], eps: float) -> list[tuple[float, float]]:
    if len(pts) < 3:
        return pts
    a = np.asarray(pts)
    keep = np.zeros(len(a), dtype=bool)
    keep[0] = keep[-1] = True
    stack = [(0, len(a) - 1)]
    while stack:
        i, j = stack.pop()
        if j <= i + 1:
            continue
        p, q = a[i], a[j]
        seg = q - p
        n = np.hypot(*seg)
        rel = a[i + 1:j] - p
        d = np.abs(rel[:, 0] * seg[1] - rel[:, 1] * seg[0]) / n if n > 0 else np.hypot(rel[:, 0], rel[:, 1])
        k = int(np.argmax(d))
        if d[k] > eps:
            keep[i + 1 + k] = True
            stack += [(i, i + 1 + k), (i + 1 + k, j)]
    return [tuple(x) for x in a[keep]]


def smooth_chain(pts: list[tuple[float, float]]) -> list[tuple[float, float]]:
    """Treppenstufen entfernen, dann einmal Chaikin; Endpunkte bleiben fest (gemeinsame Knoten)."""
    pts = simplify(pts, 0.55)
    closed = pts[0] == pts[-1]
    if len(pts) < 3:
        return pts
    out = [pts[0]]
    for (x0, y0), (x1, y1) in zip(pts[:-1], pts[1:]):
        out.append((0.75 * x0 + 0.25 * x1, 0.75 * y0 + 0.25 * y1))
        out.append((0.25 * x0 + 0.75 * x1, 0.25 * y0 + 0.75 * y1))
    out.append(pts[-1])
    if closed:
        out = out[1:-1] + [out[1]]
        out = [out[-1]] + out
    return [(round(x, 1), round(y, 1)) for x, y in out]


def to_path(rings: list[list[tuple[float, float]]]) -> str:
    parts = []
    for ring in rings:
        if len(ring) < 4:
            continue
        parts.append("M" + " ".join(f"{x:g},{y:g}" for x, y in ring[:-1]) + "Z")
    return "".join(parts)


# ---------- Beschriftung und Seewege ----------

def label_point(mask: np.ndarray) -> tuple[float, float, int]:
    """Punkt mit größtem Abstand zum Rand (durch wiederholtes Erodieren), Radius in Zellen."""
    m = mask.copy()
    radius = 0
    last = m
    while m.any():
        last = m
        e = m.copy()
        e[1:, :] &= m[:-1, :]
        e[:-1, :] &= m[1:, :]
        e[:, 1:] &= m[:, :-1]
        e[:, :-1] &= m[:, 1:]
        m = e
        radius += 1
    rr, cc = np.nonzero(last)
    cy, cx = rr.mean(), cc.mean()
    k = int(np.argmin((rr - cy) ** 2 + (cc - cx) ** 2))
    return (cc[k] + 0.5) / RES, (rr[k] + 0.5) / RES, radius


def canvas(x: float, y: float) -> tuple[float, float]:
    return TRANSLATE[0] + SCALE * x, TRANSLATE[1] + SCALE * y


def main_parts(mask: np.ndarray) -> np.ndarray:
    """Nur Teilflächen ab 10 % der größten (Seewege nicht an Kleinstinseln ansetzen)."""
    comp, n = components(mask)
    sizes = np.bincount(comp[comp >= 0], minlength=n)
    return (comp >= 0) & (sizes[np.maximum(comp, 0)] >= 0.1 * sizes.max())


def across(label: np.ndarray, a: int, b: int, ca: tuple[float, float], cb: tuple[float, float]):
    """Seeweg-Enden auf der Linie zwischen den Markenpunkten: Küste von a bis Küste von b.

    Kreuzt die Linie ein drittes Gebiet, gelten die nächstgelegenen Küstenpunkte."""
    n = int(math.hypot(cb[0] - ca[0], cb[1] - ca[1])) + 2
    rr = np.linspace(ca[0], cb[0], n).astype(int)
    cc = np.linspace(ca[1], cb[1], n).astype(int)
    v = label[rr, cc]
    first_b = int(np.argmax(v == b))
    on_a = np.flatnonzero(v[:first_b] == a)
    if first_b > 0 and len(on_a):
        last_a = int(on_a[-1])  # letzte Küste von a vor b, nicht der erste Austritt (Inselketten)
        between = v[last_a + 1:first_b]
        if not (between >= 0).any():
            pa, pb = np.array([rr[last_a], cc[last_a]]), np.array([rr[first_b], cc[first_b]])
            return pa, pb, float(np.hypot(*(pb - pa)))
    return closest(boundary_cells(main_parts(label == a)), boundary_cells(main_parts(label == b)))


def boundary_cells(mask: np.ndarray) -> np.ndarray:
    inner = mask.copy()
    inner[1:-1, 1:-1] = mask[1:-1, 1:-1] & mask[:-2, 1:-1] & mask[2:, 1:-1] & mask[1:-1, :-2] & mask[1:-1, 2:]
    return np.argwhere(mask & ~inner)


def closest(a: np.ndarray, b: np.ndarray) -> tuple[np.ndarray, np.ndarray, float]:
    best = (None, None, float("inf"))
    for i in range(0, len(a), 2000):
        chunk = a[i:i + 2000]
        d = (chunk[:, None, 0] - b[None, :, 0]) ** 2 + (chunk[:, None, 1] - b[None, :, 1]) ** 2
        k = np.unravel_index(np.argmin(d), d.shape)
        if d[k] < best[2]:
            best = (chunk[k[0]], b[k[1]], float(d[k]))
    return best[0], best[1], math.sqrt(best[2])


def spread_labels(territories: dict, fixed: dict[str, tuple[int, int]]) -> None:
    """Setzt feste Marken, schiebt zu nahe Marken deterministisch auseinander (höchstens MAX_PUSH vom Start) und merkt
    den Ursprung im Land als labelAnchor."""
    half = BADGE / 2
    home = {t: (v["labelPosition"][0] + half, v["labelPosition"][1] + half) for t, v in territories.items()}
    start = {t: fixed.get(t, p) for t, p in home.items()}
    pos = dict(start)
    ids = sorted(pos)
    for _ in range(300):
        moved = False
        for i, a in enumerate(ids):
            for b in ids[i + 1:]:
                (ax, ay), (bx, by) = pos[a], pos[b]
                d = math.hypot(bx - ax, by - ay)
                if d >= MIN_GAP:
                    continue
                ux, uy = ((bx - ax) / d, (by - ay) / d) if d else (1.0, 0.0)
                push = (MIN_GAP - d) / 2 + 0.5
                pos[a], pos[b] = (ax - ux * push, ay - uy * push), (bx + ux * push, by + uy * push)
                moved = True
        for t in ids:  # nicht beliebig weit vom Land weg
            (hx, hy), (x, y) = start[t], pos[t]
            d = math.hypot(x - hx, y - hy)
            if d > MAX_PUSH:
                pos[t] = (hx + (x - hx) * MAX_PUSH / d, hy + (y - hy) * MAX_PUSH / d)
        if not moved:
            break
    for t in ids:
        (hx, hy), (x, y) = home[t], pos[t]
        territories[t]["labelPosition"] = [round(x - half), round(y - half)]
        if math.hypot(x - hx, y - hy) > ANCHOR_AFTER:
            territories[t]["labelAnchor"] = [round(hx), round(hy)]


def main(argv: list[str]) -> int:
    src, map_id = Path(argv[1]), argv[2]
    raw = src.read_bytes()
    label, ids = assign(json.loads(raw), REGIONS[map_id])
    label = drop_specks(label, min_cells=12 * RES * RES)
    edges = {(ids[a], ids[b]) if ids[a] < ids[b] else (ids[b], ids[a]) for a, b in land_edges(label)}

    map_file = ROOT / "data" / "maps" / map_id / "map.json"
    if map_id == "classic":  # Logik steht fest (Legacy); Geometrie darf keine Landgrenze hinzufügen
        logic = json.loads(map_file.read_text(encoding="utf-8"))["logic"]
        logic_edges = {tuple(sorted(e)) for e in logic["edges"]}
        extra = sorted(edges - logic_edges)
        if extra:
            print("ZUSÄTZLICHE Landgrenzen (nicht in der Logik):", extra, file=sys.stderr)
        sea = sorted(logic_edges - edges)
        print("Logik-Kanten ohne Landgrenze (Seeweg):", sea, file=sys.stderr)
    else:
        sea = []
    sea = sorted({tuple(sorted(p)) for p in sea} | {tuple(sorted(p)) for p in SEA_ROUTES[map_id]})
    shared = sorted(set(sea) & edges)
    if map_id != "classic" and shared:
        print("Seewege mit Landgrenze (überflüssig):", shared, file=sys.stderr)
    rings = trace(label)
    territories = {}
    outside = []
    centers = {}
    for i, tid in enumerate(ids):
        lx, ly, radius = label_point(label == i)
        centers[tid] = (ly * RES, lx * RES)
        cx, cy = canvas(lx, ly)
        territories[tid] = {"svgPath": to_path(rings.get(i, [])),
                            "labelPosition": [round(cx - BADGE / 2 + LABEL_SHIFT.get(tid, (0, 0))[0]),
                                              round(cy - BADGE / 2 + LABEL_SHIFT.get(tid, (0, 0))[1])]}
        if radius / RES * SCALE < BADGE / 2:
            outside.append(tid)
    spread_labels(territories, LABEL_AT[map_id])
    routes = []
    for a, b in sea:
        pa, pb, dist = across(label, ids.index(a), ids.index(b), centers[a], centers[b])
        if dist / RES * SCALE > 300:
            continue  # über den Kartenrand (Alaska – Kamtschatka): ohne Linie, wie bisher
        (ax, ay), (bx, by) = canvas(pa[1] / RES, pa[0] / RES), canvas(pb[1] / RES, pb[0] / RES)
        length = math.hypot(bx - ax, by - ay)
        if length < MIN_ROUTE:  # kurze Linien symmetrisch verlängern
            ux, uy = ((bx - ax) / length, (by - ay) / length) if length else (1.0, 0.0)
            grow = (MIN_ROUTE - length) / 2
            ax, ay, bx, by = ax - ux * grow, ay - uy * grow, bx + ux * grow, by + uy * grow
        routes.append({"from": a, "to": b, "points": [[round(ax - SEA_OFFSET), round(ay - SEA_OFFSET)],
                                                      [round(bx - SEA_OFFSET), round(by - SEA_OFFSET)]]})
    out = {
        "schemaVersion": 1,
        "map": map_id,
        "source": {
            "boundaries": "Natural Earth ne_10m_admin_1_states_provinces (public domain), https://www.naturalearthdata.com",
            "boundariesSha256": hashlib.sha256(raw).hexdigest(),
            "generator": "tools/map-data/generate-geometry.py",
            "method": "Miller-Projektion, Gebiete aus Staaten und Provinzen, gemeinsame Grenzketten",
        },
        "labelsOutsideTerritory": outside,
        "edges": [list(e) for e in sorted(edges | set(sea))],
        "territories": territories,
        "seaRoutes": routes,
    }
    dest = Path(__file__).resolve().parent / "geometry" / f"{map_id}.json"
    dest.parent.mkdir(exist_ok=True)
    dest.write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8", newline="\n")
    print(f"geschrieben: {dest.relative_to(ROOT).as_posix()}; {len(edges)} Landgrenzen, {len(routes)} Seewege, "
          f"Marken außerhalb: {outside}")
    if "--png" in argv:
        write_preview(label, Path(argv[argv.index("--png") + 1]))
    return 0


def write_preview(label: np.ndarray, path: Path) -> None:
    rng = np.random.default_rng(1)
    pal = rng.integers(60, 230, size=(label.max() + 2, 3)).astype(np.uint8)
    pal[-1] = (30, 90, 140)
    img = pal[np.where(label >= 0, label, len(pal) - 1)]
    edge = np.zeros(label.shape, dtype=bool)
    edge[:-1, :] |= label[:-1, :] != label[1:, :]
    edge[:, :-1] |= label[:, :-1] != label[:, 1:]
    img[edge & (label >= 0)] = (20, 20, 20)
    h, w = label.shape
    path.write_bytes(f"P6 {w} {h} 255\n".encode() + img.tobytes())


if __name__ == "__main__":
    sys.exit(main(sys.argv))
