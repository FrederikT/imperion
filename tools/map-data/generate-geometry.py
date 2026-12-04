"""Erzeugt eigene Kartengeometrie aus gemeinfreien Küstenlinien (Natural Earth) und Gebietszentren.

Hintergrund: Die Legacy-Geometrie ist vermutlich vom Spielbrett abgezeichnet (DECISIONS E-23). Diese Geometrie entsteht
neu: Küsten aus Natural Earth `ne_50m_land` (gemeinfrei), Grenzen als Voronoi-Zerlegung um je ein Zentrum pro Gebiet,
leicht verrauscht, damit sie natürlich wirken. Pro Karte legt `SEEDS` die Zentren fest.

Benötigt numpy (nicht Teil der CI). Ergebnis wird eingecheckt und von build-map.py übernommen.

    python -I tools/map-data/generate-geometry.py <ne_50m_land.geojson> classic [--png vorschau.ppm]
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
SEA_OFFSET = 20  # Frontend verschiebt Seewege um diesen Wert (legacyRenderTransform.seaRouteOffset)

CONTINENTS = ["north-america", "south-america", "europe", "africa", "asia", "australia"]

# Zentren je Karte: id -> (Kontinent, Längengrad, Breitengrad, Gewicht). Gewicht > 1 vergrößert die Fläche.
# Gebiete, die keine fremden Inseln ohne eigenes Zentrum aufnehmen (Ellesmere gehört nicht zu Grönland)
OWN_ISLAND_ONLY = ["greenland"]

SEEDS: dict[str, dict[str, tuple[str, float, float, float]]] = {
    "classic": {
        "alaska": ("north-america", -150, 63, 1.1),
        "northwest-territory": ("north-america", -110, 66, 1.25),
        "greenland": ("north-america", -42, 74, 1.0),
        "alberta": ("north-america", -119, 55, 1.0),
        "ontario": ("north-america", -88, 51, 1.05),
        "quebec": ("north-america", -70, 51, 0.9),
        "western-united-states": ("north-america", -112, 40, 1.0),
        "eastern-united-states": ("north-america", -84, 37, 1.0),
        "central-america": ("north-america", -99, 20, 1.0),
        "venezuela": ("south-america", -66, 6, 1.0),
        "peru": ("south-america", -73, -11, 0.9),
        "brazil": ("south-america", -49, -10, 1.2),
        "argentina": ("south-america", -65, -34, 1.0),
        "iceland": ("europe", -19, 65, 1.0),
        "great-britain": ("europe", -2, 53, 1.0),
        "scandinavia": ("europe", 17, 63, 1.0),
        "northern-europe": ("europe", 13, 51, 0.9),
        "western-europe": ("europe", 0, 44, 1.0),
        "southern-europe": ("europe", 18, 43, 0.9),
        "ukraine": ("europe", 40, 53, 1.3),
        "north-africa": ("africa", 2, 22, 1.2),
        "egypt": ("africa", 29, 25, 0.8),
        "east-africa": ("africa", 37, 4, 1.1),
        "congo": ("africa", 20, -3, 1.0),
        "south-africa": ("africa", 25, -25, 1.0),
        "madagascar": ("africa", 47, -19, 1.0),
        "middle-east": ("asia", 44, 29, 1.0),
        "afghanistan": ("asia", 63, 37, 0.95),
        "ural": ("asia", 66, 54, 1.0),
        "siberia": ("asia", 88, 62, 1.1),
        "yakutsk": ("asia", 124, 67, 1.0),
        "kamchatka": ("asia", 158, 62, 1.1),
        "irkutsk": ("asia", 112, 58, 1.0),
        "mongolia": ("asia", 114, 47, 1.05),
        "china": ("asia", 98, 34, 1.35),
        "india": ("asia", 79, 22, 1.05),
        "siam": ("asia", 99, 18, 1.05),
        "japan": ("asia", 138, 36, 1.0),
        "indonesia": ("australia", 114, -1, 1.0),
        "new-guinea": ("australia", 141, -5, 1.0),
        "western-australia": ("australia", 122, -25, 1.0),
        "eastern-australia": ("australia", 145, -26, 1.0),
    },
}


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


def lonlat_grid(h: int, w: int) -> tuple[np.ndarray, np.ndarray]:
    xs = (np.arange(w) + 0.5) / RES
    ys = (np.arange(h) + 0.5) / RES
    lon, _ = unproject(xs, np.zeros_like(xs))
    _, lat = unproject(np.zeros_like(ys), ys)
    return np.broadcast_to(lon, (h, w)), np.broadcast_to(lat[:, None], (h, w))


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


def continent_rule(lon: np.ndarray, lat: np.ndarray, island: bool) -> np.ndarray:
    """Kontinent nach Lage (Index in CONTINENTS, -1 = weglassen). Festland je Zelle, Inseln nach ihrem Mittelpunkt."""
    lon, lat = np.asarray(lon, dtype=float), np.asarray(lat, dtype=float)
    americas = lon < -26
    na = americas & ((lat > 8.5) | (lon < -78.5) & (lat > 7))  # Panama gehört zu Nordamerika
    # Afrika: westlich/südlich der Linie Suez – Bab al-Mandab, südlich des Mittelmeers (Spanien bleibt Europa)
    red_sea = 32.5 + (30.0 - lat) * (43.3 - 32.5) / (30.0 - 12.6)
    africa = ~americas & (
        (lat < 30.5) & (lat > 12.4) & (lon < red_sea)
        | (lat <= 12.4) & (lon < 52)
        | (lat >= 30.5) & (lat < 37.6) & (lon > -18) & (lon < 11.5) & ((lon > 0) | (lat < 35.95))
        | (lat >= 30.5) & (lat < 33.5) & (lon >= 11.5) & (lon < 32.4)
    )
    # Europa: westlich des Bosporus oder nördlich von Kaukasus/Kasachstan bis zum Ural
    europe = ~americas & ~africa & (
        (lon < 26.5) & (lat > 34.5)
        | (lat > 44.5) & (lon < 58) & ~((lat > 66) & (lon > 48))
        | (lat > 40.5) & (lat < 42.2) & (lon < 29.5)
    )
    oceania = ~americas & (lon > 95) & ((lat < -10.5) | island & (lat < 7.5))
    out = np.full(lon.shape, CONTINENTS.index("asia"), dtype=np.int8)
    out[americas & ~na] = CONTINENTS.index("south-america")
    out[na] = CONTINENTS.index("north-america")
    out[africa] = CONTINENTS.index("africa")
    out[europe] = CONTINENTS.index("europe")
    out[oceania] = CONTINENTS.index("australia")
    # entlegene Inseln ohne passendes Gebiet: Hawaii, Kerguelen und Ähnliches
    out[(lon < -150) & (lat < 30) | (lat < -38) & (lon > 20) & (lon < 110)] = -1
    return out


def noise_field(h: int, w: int, seed: int) -> np.ndarray:
    """Glattes Rauschen aus überlagerten Sinuswellen (deterministisch)."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32) / RES
    field = np.zeros((h, w), dtype=np.float32)
    for wavelength, amp in ((90, 1.0), (45, 0.6), (22, 0.35), (11, 0.2)):
        for _ in range(3):
            a = rng.uniform(0, math.pi)
            phase = rng.uniform(0, 2 * math.pi)
            field += amp * np.sin((xx * math.cos(a) + yy * math.sin(a)) * 2 * math.pi / wavelength + phase)
    return field / 3.0


def assign(land: np.ndarray, seeds: dict, noise_amp: float, seed: int) -> tuple[np.ndarray, list[str]]:
    h, w = land.shape
    lon, lat = lonlat_grid(h, w)
    comp, n = components(land)
    sizes = np.bincount(comp[comp >= 0], minlength=n)
    mainland = set(np.argsort(sizes)[-2:].tolist())  # Afro-Eurasien und Amerika
    cont = np.full((h, w), -1, dtype=np.int8)
    warp_x, warp_y = noise_field(h, w, seed + 1), noise_field(h, w, seed + 2)  # Kontinentgrenzen nicht schnurgerade
    for cid in range(n):
        cells = comp == cid
        if cid in mainland:
            cont[cells] = continent_rule(lon[cells] + 2.0 * warp_x[cells], lat[cells] + 1.2 * warp_y[cells],
                                         island=False)
        else:
            cont[cells] = continent_rule([lon[cells].mean()], [lat[cells].mean()], island=True)[0]
    ids = list(seeds)
    ids_arr = np.array(ids)
    sx = np.array([project(s[1], s[2])[0] * RES for s in seeds.values()])
    sy = np.array([project(s[1], s[2])[1] * RES for s in seeds.values()])
    sw = np.array([s[3] for s in seeds.values()])
    scont = np.array([CONTINENTS.index(s[0]) for s in seeds.values()])
    scomp = np.array([comp[min(int(y), h - 1), min(int(x), w - 1)] for x, y in zip(sx, sy)])
    for i, c in enumerate(scomp):
        if c < 0:
            raise SystemExit(f"Zentrum von {ids[i]} liegt im Wasser")
    noise = noise_field(h, w, seed) * noise_amp * RES
    label = np.full((h, w), -1, dtype=np.int16)
    rr, cc = np.nonzero(land)
    keys = cont[rr, cc].astype(np.int64) * 100000 + comp[rr, cc]
    for key in np.unique(keys):
        k, cid = divmod(int(key), 100000)
        if k < 0:
            continue
        sel = keys == key
        r, c = rr[sel], cc[sel]
        cand = np.flatnonzero((scont == k) & (scomp == cid))
        if len(cand) == 0:
            # Insel ohne eigenes Zentrum: ganz zum nächsten Zentrum des Kontinents (nicht zerschneiden)
            cand = np.flatnonzero((scont == k) & ~np.isin(ids_arr, OWN_ISLAND_ONLY))
            if len(cand) == 0:
                continue  # Land ohne Kontinent-Zentrum bleibt Wasser
            d = np.hypot(r.mean() - sy[cand], c.mean() - sx[cand]) / sw[cand]
            label[r, c] = cand[np.argmin(d)]
            continue
        d = np.hypot(r[:, None] - sy[cand][None, :], c[:, None] - sx[cand][None, :]) / sw[cand][None, :]
        d += noise[r, c][:, None]
        label[r, c] = cand[np.argmin(d, axis=1)]
    return label, ids


def drop_specks(label: np.ndarray, min_cells: int) -> np.ndarray:
    comp, n = components(label >= 0)
    sizes = np.bincount(comp[comp >= 0], minlength=n)
    small = sizes < min_cells
    out = label.copy()
    out[(comp >= 0) & small[np.maximum(comp, 0)]] = -1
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


def main(argv: list[str]) -> int:
    src, map_id = Path(argv[1]), argv[2]
    raw = src.read_bytes()
    seeds = SEEDS[map_id]
    land = rasterize(json.loads(raw))
    label, ids = assign(land, seeds, noise_amp=8.0, seed=20261204)
    label = drop_specks(label, min_cells=12 * RES * RES)
    edges = {(ids[a], ids[b]) if ids[a] < ids[b] else (ids[b], ids[a]) for a, b in land_edges(label)}

    logic_edges = None
    map_file = ROOT / "data" / "maps" / map_id / "map.json"
    if map_file.exists():
        logic = json.loads(map_file.read_text(encoding="utf-8"))["logic"]
        logic_edges = {tuple(sorted(e)) for e in logic["edges"]}
        extra = sorted(edges - logic_edges)
        if extra:
            print("ZUSÄTZLICHE Landgrenzen (nicht in der Logik):", extra, file=sys.stderr)
        sea = sorted(logic_edges - edges)
        print("Logik-Kanten ohne Landgrenze (Seeweg):", sea, file=sys.stderr)
    else:
        sea = []
    rings = trace(label)
    territories = {}
    outside = []
    for i, tid in enumerate(ids):
        lx, ly, radius = label_point(label == i)
        cx, cy = canvas(lx, ly)
        territories[tid] = {"svgPath": to_path(rings.get(i, [])),
                            "labelPosition": [round(cx - BADGE / 2), round(cy - BADGE / 2)]}
        if radius / RES * SCALE < BADGE / 2:
            outside.append(tid)
    routes = []
    for a, b in sea:
        pa, pb, dist = closest(boundary_cells(label == ids.index(a)), boundary_cells(label == ids.index(b)))
        if dist / RES * SCALE > 300:
            continue  # über den Kartenrand (Alaska – Kamtschatka): ohne Linie, wie bisher
        (ax, ay), (bx, by) = canvas(pa[1] / RES, pa[0] / RES), canvas(pb[1] / RES, pb[0] / RES)
        routes.append({"from": a, "to": b, "points": [[round(ax - SEA_OFFSET), round(ay - SEA_OFFSET)],
                                                      [round(bx - SEA_OFFSET), round(by - SEA_OFFSET)]]})
    out = {
        "schemaVersion": 1,
        "map": map_id,
        "source": {
            "coastlines": "Natural Earth ne_50m_land (public domain), https://www.naturalearthdata.com",
            "coastlinesSha256": hashlib.sha256(raw).hexdigest(),
            "generator": "tools/map-data/generate-geometry.py",
            "method": "Miller-Projektion, Voronoi um Gebietszentren mit Rauschen, gemeinsame Grenzketten",
        },
        "labelsOutsideTerritory": outside,
        "territories": territories,
        "seaRoutes": routes,
    }
    dest = Path(__file__).resolve().parent / "geometry" / f"{map_id}.json"
    dest.parent.mkdir(exist_ok=True)
    dest.write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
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
