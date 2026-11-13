# Legacy-Analyse-Skripte

Reproduzieren `docs/analysis/data/` aus einem Klon des Legacy-Repos (Commit `05d1969f6d7c87c249b1cac7330eb9b7453916c5`).

```bash
git clone https://github.com/pbDS2h17a/VPR.git legacy && git -C legacy checkout 05d1969f6d7c87c249b1cac7330eb9b7453916c5
# MatchFX.java ist UTF-8; bei Bedarf vorher konvertieren
python3 -I extract.py legacy/src/resources/stammdaten4.csv legacy/src/gui/MatchFX.java classic-map.legacy.json 05d1969f6d7c87c249b1cac7330eb9b7453916c5
node render.js classic-map.legacy.json legacy-map-check.png   # benötigt Playwright + Chromium
```

`render.js` gibt die Bounding Box der Karte und die Label-Positionen aus, die nicht innerhalb ihres Landes liegen (erwartet: 12, 14, 20, 40 auf der Küstenlinie).
