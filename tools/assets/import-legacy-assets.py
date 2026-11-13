"""Übernimmt die Legacy-Assets (E-9) und schreibt assets/legacy/MANIFEST.json.

Entscheidung E-9 (14.11.2026): vorhandene Assets möglichst vollständig erhalten; Manifest mit Herkunft,
Lizenzstatus und Verwendungszweck; Assets mit ungeklärten Rechten bleiben markiert und werden nicht ungeprüft
veröffentlicht; keine Zugangsdaten/Secrets.

Quellen:
- docs/analysis/ASSET_INVENTORY.md §1 (Ressourcen A-01 … A-40 im Referenz-Commit, mit SHA-256-Präfix)
- HISTORIC unten (Inventar §4: relevante Dateien, die nur in der Legacy-Historie liegen, mit vollem SHA-256)

Dateien werden aus Git-Objekten gelesen (nie aus dem Arbeitsverzeichnis, AGENTS.md §1.2) und gegen den Hash geprüft.

    python -I tools/assets/import-legacy-assets.py [--legacy ../VPR]   # holt Dateien, schreibt Manifest
    python -I tools/assets/import-legacy-assets.py --check             # prüft ohne Legacy-Repo (CI)
"""

from __future__ import annotations

import hashlib
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
INVENTORY = ROOT / "docs" / "analysis" / "ASSET_INVENTORY.md"
ASSETS = ROOT / "assets" / "legacy"
MANIFEST = ASSETS / "MANIFEST.json"
LEGACY_COMMIT = "05d1969f6d7c87c249b1cac7330eb9b7453916c5"
LEGACY_REPO_URL = "https://github.com/pbDS2h17a/VPR"

# Nicht übernommen (Begründung erscheint im Manifest)
EXCLUDED = {
    "A-01": "Drittanbieter-Bibliothek (JDBC-Treiber), im neuen Stack ohne Nutzen",
    "A-02": "Notiz des Teams, Inhalt wörtlich in ASSET_INVENTORY.md §1 übernommen",
    "A-40": "JavaFX-CSS ist Code (kein Legacy-Code, AGENTS.md §1.2); nur Referenz für UI_DESIGN.md",
}

LICENSE_FREE = ("CC BY 4.0",)

CC_BY = {"license": "CC BY 4.0", "licenseUrl": "https://creativecommons.org/licenses/by/4.0/"}
ATTRIBUTION = {
    "A-22": {"title": "Final Battle of the Dark Wizards", "author": "Kevin MacLeod", "source": "https://incompetech.com", **CC_BY},
    "A-32": {"title": "Mechanolith", "author": "Kevin MacLeod", "source": "https://incompetech.com", **CC_BY},
}

_TARGET = re.compile(r"`(assets/legacy/[a-z]+/)`")

# Inventar §4: nur in der Historie vorhandene Dateien. Volle SHA-256 beim ersten Import (14.11.2026) aus den Git-Objekten ermittelt.
HISTORIC = [
    {"id": "H-01", "legacyPath": "src/resources/risiko_karte.ai", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "sha256": "cedb1ba6f04078afc87773fd67a17c3d63923465ef3c3c79286cc1f2dc529c46", "path": "assets/legacy/source/risiko_karte.ai",
     "purpose": "Vektorquelle der Weltkarte (Illustrator)", "origin": "Team; Herkunft der Kartengeometrie unbekannt",
     "licenseStatus": "PRÜFEN"},
    {"id": "H-02", "legacyPath": "src/resources/conquer_layout_1080p.ai", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "sha256": "bb62e6f744ad274c2799cfd9f3c267d5d82c73b20f6f67a4dc9092a68d67cda9", "path": "assets/legacy/source/conquer_layout_1080p.ai",
     "purpose": "Gesamtlayout aller Screens (Illustrator)", "origin": "Team (Vermutung)", "licenseStatus": "PRÜFEN"},
    {"id": "H-03", "legacyPath": "src/resources/btn_beitreten_hover.png", "legacyCommit": "7726837b9f97b11bbfa4d8d8a71f8b689fa63cf5",
     "sha256": "8864d529d33118bb9c4583fa61bc075909112e3838b3f4fccf3a6570dee4ea05", "path": "assets/legacy/ui/btn_beitreten_hover.png",
     "purpose": "Hover-Zustand Hauptmenü-Button „Beitreten“", "origin": "Team; ggf. Kenney UI Pack (CC0)", "licenseStatus": "PRÜFEN"},
    {"id": "H-04", "legacyPath": "src/resources/btn_erstellen_hover.png", "legacyCommit": "7726837b9f97b11bbfa4d8d8a71f8b689fa63cf5",
     "sha256": "b98f5d56f26c561f2e5e22d33675cb171cc8cf79d30ed2ad3f93ade5b3e0dbfc", "path": "assets/legacy/ui/btn_erstellen_hover.png",
     "purpose": "Hover-Zustand Hauptmenü-Button „Erstellen“", "origin": "Team; ggf. Kenney UI Pack (CC0)", "licenseStatus": "PRÜFEN"},
    {"id": "H-05", "legacyPath": "src/resources/btn_tutorial_hover.png", "legacyCommit": "7726837b9f97b11bbfa4d8d8a71f8b689fa63cf5",
     "sha256": "6dd2d19035ebe1c88181436ab8823060bc51b16efc91b95c5b2e283bf99a1825", "path": "assets/legacy/ui/btn_tutorial_hover.png",
     "purpose": "Hover-Zustand Hauptmenü-Button „Tutorial“", "origin": "Team; ggf. Kenney UI Pack (CC0)", "licenseStatus": "PRÜFEN"},
    {"id": "H-06", "legacyPath": "src/resources/btn_einstellungen_hover.png", "legacyCommit": "7726837b9f97b11bbfa4d8d8a71f8b689fa63cf5",
     "sha256": "4d3dc6f512449f4f0b08f5f47f847c5efcbfb45a6c3a9def20b3cc2d2e6b686f", "path": "assets/legacy/ui/btn_einstellungen_hover.png",
     "purpose": "Hover-Zustand Einstellungen-Button", "origin": "Team; ggf. Kenney UI Pack (CC0)", "licenseStatus": "PRÜFEN"},
    {"id": "H-07", "legacyPath": "src/resources/btn_bereit_hover.png", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "sha256": "62c31782871b7a99d2323776c75e63f55f21293b9c9d13ad2853c8829bdd9db7", "path": "assets/legacy/ui/btn_bereit_hover.png",
     "purpose": "Hover-Zustand Button „Bereit“", "origin": "Team; ggf. Kenney UI Pack (CC0)", "licenseStatus": "PRÜFEN"},
    {"id": "H-08", "legacyPath": "src/resources/btn_bereit_empty.png", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "sha256": "4f9c5512a7175a306c274191b6aa2cdfadd775085f79235a7a6f3eeba41c7a14", "path": "assets/legacy/ui/btn_bereit_empty.png",
     "purpose": "Deaktivierter Zustand Button „Bereit“", "origin": "Team; ggf. Kenney UI Pack (CC0)", "licenseStatus": "PRÜFEN"},
    {"id": "H-09", "legacyPath": "src/resources/btn_close_hover.png", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "sha256": "667630b84ab6bad071fc31517f8b48d743973a75abb82958fb2ab811ce658727", "path": "assets/legacy/ui/btn_close_hover.png",
     "purpose": "Hover-Zustand Schließen-Button", "origin": "Team; ggf. Kenney UI Pack (CC0)", "licenseStatus": "PRÜFEN"},
    {"id": "H-10", "legacyPath": "src/resources/btn_confirm_hover.png", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "sha256": "1faf6376d92ccd17a2a18b162f391755c515d6f0de189cb636516a8f4d103063", "path": "assets/legacy/ui/btn_confirm_hover.png",
     "purpose": "Hover-Zustand Bestätigen-Button", "origin": "Team; ggf. Kenney UI Pack (CC0)", "licenseStatus": "PRÜFEN"},
    {"id": "H-11", "legacyPath": "src/resources/lobby_player_name_empty.png", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "sha256": "f35d8119054817d449a2550e2fe580bd057833630435769bf0e19d610ac8fc7c", "path": "assets/legacy/ui/lobby_player_name_empty.png",
     "purpose": "Leerer Spieler-Slot in der Lobby", "origin": "Team (Vermutung)", "licenseStatus": "PRÜFEN"},
    {"id": "H-12", "legacyPath": "src/resources/lobby_player_color_empty.png", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "sha256": "91f4d9bbe41b8c79744ff7010b59fb9c2619d544e8fa26806b72d06a0e8fb657", "path": "assets/legacy/ui/lobby_player_color_empty.png",
     "purpose": "Leeres Farbfeld in der Lobby", "origin": "Team (Vermutung)", "licenseStatus": "PRÜFEN"},
    {"id": "H-13", "legacyPath": "src/resources/Black_Vortex.mp3", "legacyCommit": "c975902884eb6fb1427b83225608fad6a1542e1a",
     "sha256": "a00af27dc5d6daa2d6f00c417c921f077c9092a986ad279323ce457689b5cad8", "path": "assets/legacy/audio/Black_Vortex.mp3",
     "purpose": "Weiterer Musiktitel „Black Vortex“ (im Referenz-Commit nicht mehr verwendet)",
     "origin": "Kevin MacLeod laut ID3-Tag (Titel, Künstler, Album „Royalty Free“, 2013)",
     "licenseStatus": "PRÜFEN (laut Inventar CC BY 4.0, Lizenz aber nicht im ID3-Tag belegt)"},
    # Im Inventar §4 nicht aufgeführt, im Review zu #10 gefunden; in 9f02734 gelöscht, daher Stand des Elterncommits
    {"id": "H-14", "legacyPath": "src/resources/blue_button_pressed.png", "legacyCommit": "2e186e1400558cf4ddbebee7b8de372d2e46f25c",
     "sha256": "9fe632c0117a57c0fa4b94a94530a6b301ea3be381b2df245b4b748e4ae0e65f", "path": "assets/legacy/ui/blue_button_pressed.png",
     "purpose": "Früher Button-Prototyp, gedrückt (190×45 px)",
     "origin": "vermutlich Kenney UI Pack (CC0): Name und Maße passen, Herkunft nicht belegt", "licenseStatus": "PRÜFEN"},
    {"id": "H-15", "legacyPath": "src/resources/blue_button_released.png", "legacyCommit": "2e186e1400558cf4ddbebee7b8de372d2e46f25c",
     "sha256": "0d0c8f3754309171cb31c32b9fc41054fea81b224357f6875d3fb47eb69bc165", "path": "assets/legacy/ui/blue_button_released.png",
     "purpose": "Früher Button-Prototyp, nicht gedrückt (190×49 px)",
     "origin": "vermutlich Kenney UI Pack (CC0): Name und Maße passen, Herkunft nicht belegt", "licenseStatus": "PRÜFEN"},
]

# Bewusst nicht aus der Historie übernommen (Inventar §4)
HISTORIC_EXCLUDED = [
    {"id": "H-X1", "legacyPath": "src/resources/lobby_player_name_full.png", "legacyCommit": "8f84e8379e5cdbce277bfebf185e9e2906c47990",
     "reason": "byte-identisch mit A-30 (lobby_player_name.png)"},
    {"id": "H-X2", "legacyPath": "src/resources/Roboto-Regular.ttf", "legacyCommit": "7726837b9f97b11bbfa4d8d8a71f8b689fa63cf5",
     "reason": "Schrift wird frisch aus offizieller Quelle bezogen (Apache 2.0/OFL), nicht aus der Historie"},
    {"id": "H-X3", "legacyPath": "doc/**, bin/**, *.class, Prototyp-Ordner (img/**, VPR_GUI/** u. a.), Übungsdateien",
     "legacyCommit": "diverse", "reason": "generierte Doku, Build-Artefakte, Code und Prototyp-Kopien (Inventar §4)"},
    {"id": "H-X4", "legacyPath": "src/resources/FinalBattleoftheDarkWizards.mp3", "legacyCommit": "c975902884eb6fb1427b83225608fad6a1542e1a",
     "reason": "byte-identisch mit A-22 (gameBackgroundMusic.mp3)"},
    {"id": "H-X5", "legacyPath": "src/resources/Mechanolith.mp3", "legacyCommit": "c975902884eb6fb1427b83225608fad6a1542e1a",
     "reason": "byte-identisch mit A-32 (menuBackgroundMusic.mp3)"},
]


def read_inventory() -> list[dict]:
    rows = []
    for line in INVENTORY.read_text(encoding="utf-8").splitlines():
        if not re.match(r"^\| A-\d\d \|", line):
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        aid, name, purpose, _fmt, _size, sha, used, origin, status, target = cells[:10]
        rows.append({"id": aid, "file": name.strip("`"), "purpose": purpose, "sha256Prefix": sha.strip("`"),
                     "usedIn": used, "origin": origin, "licenseStatus": status, "target": target})
    if len(rows) != 40:
        raise SystemExit(f"Inventar: {len(rows)} statt 40 Ressourcen gefunden")
    return rows


def is_free(status: str) -> bool:
    return status.startswith(LICENSE_FREE)


def file_sha(path: str) -> str:
    p = ROOT / path
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else ""


def inventory_entry(row: dict) -> dict:
    e = {"id": row["id"], "legacyPath": f"src/resources/{row['file']}", "legacyCommit": LEGACY_COMMIT,
         "purpose": row["purpose"], "usedInLegacy": row["usedIn"], "origin": row["origin"],
         "licenseStatus": row["licenseStatus"]}
    m = _TARGET.search(row["target"])
    if row["id"] in EXCLUDED or m is None:
        e.update(included=False, reason=EXCLUDED.get(row["id"], "kein Asset-Ziel laut Inventar"))
        return e
    path = f"{m.group(1)}{row['file']}"
    e.update(included=True, path=path, sha256Prefix=row["sha256Prefix"], sha256=file_sha(path),
             conversion="unverändert", publishable=is_free(row["licenseStatus"]))
    if row["id"] in ATTRIBUTION:
        e["attribution"] = ATTRIBUTION[row["id"]]
    return e


def historic_entry(h: dict) -> dict:
    e = {k: h[k] for k in ("id", "legacyPath", "legacyCommit", "purpose", "origin", "licenseStatus")}
    e.update(included=True, path=h["path"], sha256=file_sha(h["path"]), conversion="unverändert",
             publishable=is_free(h["licenseStatus"]))
    return e


def build_manifest() -> dict:
    return {
        "schemaVersion": 2,
        "legacyRepository": LEGACY_REPO_URL,
        "legacyCommit": LEGACY_COMMIT,
        "inventory": "docs/analysis/ASSET_INVENTORY.md",
        "generator": "tools/assets/import-legacy-assets.py",
        "decision": "E-9 (14.11.2026)",
        "note": "Generiert. Jede Datei unter assets/ braucht hier einen Eintrag (AGENTS.md §1.7). "
                "publishable=false: Rechte ungeklärt, nicht ungeprüft veröffentlichen (E-9, NF-12).",
        "assets": [inventory_entry(r) for r in read_inventory()]
                  + [historic_entry(h) for h in HISTORIC]
                  + [dict(h, included=False) for h in HISTORIC_EXCLUDED],
    }


def dump(obj) -> str:
    return json.dumps(obj, ensure_ascii=False, indent=2) + "\n"


def git_show(legacy: Path, commit: str, path: str) -> bytes:
    res = subprocess.run(["git", "-C", str(legacy), "show", f"{commit}:{path}"], capture_output=True)
    if res.returncode != 0:
        raise SystemExit(f"Abbruch: {commit[:8]}:{path} nicht im Legacy-Repo {legacy} lesbar "
                         f"({res.stderr.decode(errors='replace').strip()})")
    return res.stdout


def check() -> int:
    manifest = build_manifest()
    problems = []
    if not MANIFEST.exists() or MANIFEST.read_text(encoding="utf-8") != dump(manifest):
        problems.append("MANIFEST.json ist veraltet oder eine Datei wurde verändert")
    included = [a for a in manifest["assets"] if a["included"]]
    for a in included:
        if not a["sha256"]:
            problems.append(f"fehlt: {a['path']}")
        elif "sha256Prefix" in a and not a["sha256"].startswith(a["sha256Prefix"]):
            problems.append(f"Hash passt nicht zum Inventar: {a['path']}")
    pinned = {h["path"]: h["sha256"] for h in HISTORIC}
    for a in included:
        if a["path"] in pinned and pinned[a["path"]] and a["sha256"] != pinned[a["path"]]:
            problems.append(f"Hash passt nicht zum Import: {a['path']}")
    listed = {a["path"] for a in included} | {"assets/legacy/MANIFEST.json", "assets/legacy/CREDITS.md"}
    for f in sorted((ROOT / "assets").rglob("*")):
        rel = f.relative_to(ROOT).as_posix()
        if f.is_file() and rel not in listed:
            problems.append(f"ohne Manifest-Eintrag: {rel}")
    for p in problems:
        print(p, file=sys.stderr)
    print(f"{len(included)} Assets geprüft, {len(problems)} Probleme")
    return 1 if problems else 0


def import_all(legacy: Path) -> int:
    for row in read_inventory():
        e = inventory_entry(row)
        if not e["included"]:
            continue
        data = git_show(legacy, LEGACY_COMMIT, e["legacyPath"])
        if not hashlib.sha256(data).hexdigest().startswith(row["sha256Prefix"]):
            raise SystemExit(f"Hash von {e['legacyPath']} weicht vom Inventar ab")
        write(e["path"], data)
    for h in HISTORIC:
        data = git_show(legacy, h["legacyCommit"], h["legacyPath"])
        sha = hashlib.sha256(data).hexdigest()
        if h["sha256"] and sha != h["sha256"]:
            raise SystemExit(f"Hash von {h['legacyPath']} weicht vom festgehaltenen Wert ab")
        if not h["sha256"]:
            print(f"Hash festhalten in HISTORIC: {h['id']} {sha}")
        write(h["path"], data)
    MANIFEST.write_bytes(dump(build_manifest()).encode("utf-8"))
    print("Manifest geschrieben")
    return 0


def write(path: str, data: bytes) -> None:
    out = ROOT / path
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(data)
    print(f"übernommen: {path} ({len(data)} B)")


def main(argv: list[str]) -> int:
    if "--check" in argv:
        return check()
    legacy = ROOT.parent / "VPR"
    if "--legacy" in argv:
        i = argv.index("--legacy")
        if i + 1 >= len(argv):
            raise SystemExit("Abbruch: --legacy erwartet einen Pfad")
        legacy = Path(argv[i + 1])
    return import_all(legacy)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
