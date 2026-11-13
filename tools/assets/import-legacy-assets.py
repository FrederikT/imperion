"""Übernimmt freigegebene Legacy-Assets und schreibt assets/legacy/MANIFEST.json.

Quelle der Liste ist docs/analysis/ASSET_INVENTORY.md §1 (Tabelle A-01 … A-40). Dateien werden aus dem
Git-Objekt des Legacy-Commits gelesen (nie aus dem Arbeitsverzeichnis, AGENTS.md §1.2) und gegen den
SHA-256-Präfix des Inventars geprüft. Eingecheckt werden nur Dateien, deren Lizenzstatus eine Übernahme
erlaubt (derzeit „CC BY 4.0“). PRÜFEN-Dateien bleiben bis zur Freigabe (E-9) draußen, stehen aber mit
Begründung im Manifest.

    python -I tools/assets/import-legacy-assets.py [--legacy ../VPR]
    python -I tools/assets/import-legacy-assets.py --check   # prüft Manifest und eingecheckte Dateien ohne Legacy-Repo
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

# Lizenzstatus (Präfix) -> darf eingecheckt werden
ALLOWED = ("CC BY 4.0",)

# Zielordner laut Inventar, z. B. "`assets/legacy/audio/` plus Credits-Screen"
_TARGET = re.compile(r"`(assets/legacy/[a-z]+/)`")

# Credits für CC-BY-Dateien (Titel aus der Spalte „Zweck“, Urheber aus „Herkunft“)
ATTRIBUTION = {
    "A-22": {"title": "Final Battle of the Dark Wizards", "author": "Kevin MacLeod", "source": "https://incompetech.com",
             "license": "CC BY 4.0", "licenseUrl": "https://creativecommons.org/licenses/by/4.0/"},
    "A-32": {"title": "Mechanolith", "author": "Kevin MacLeod", "source": "https://incompetech.com",
             "license": "CC BY 4.0", "licenseUrl": "https://creativecommons.org/licenses/by/4.0/"},
}


def read_inventory() -> list[dict]:
    rows = []
    for line in INVENTORY.read_text(encoding="utf-8").splitlines():
        if not re.match(r"^\| A-\d\d \|", line):
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        aid, name, purpose, fmt, size, sha, used, origin, status, target = cells[:10]
        rows.append({
            "id": aid,
            "file": name.strip("`"),
            "purpose": purpose,
            "sha256Prefix": sha.strip("`"),
            "usedIn": used,
            "origin": origin,
            "licenseStatus": status,
            "target": target,
        })
    if len(rows) != 40:
        raise SystemExit(f"Inventar: {len(rows)} statt 40 Ressourcen gefunden")
    return rows


def entry(row: dict) -> dict:
    allowed = row["licenseStatus"].startswith(ALLOWED)
    m = _TARGET.search(row["target"])
    e = {
        "id": row["id"],
        "legacyPath": f"src/resources/{row['file']}",
        "legacyCommit": LEGACY_COMMIT,
        "sha256Prefix": row["sha256Prefix"],
        "licenseStatus": row["licenseStatus"],
        "origin": row["origin"],
        "included": bool(allowed and m),
    }
    if e["included"]:
        e["path"] = f"{m.group(1)}{row['file']}"
        e["conversion"] = "unverändert"
        if row["id"] in ATTRIBUTION:
            e["attribution"] = ATTRIBUTION[row["id"]]
    elif "nicht übernehmen" in row["target"]:
        e["reason"] = "laut Inventar nicht übernehmen"
    elif m is None:
        e["reason"] = "kein Asset-Ziel (Daten/Referenz), siehe Inventar"
    else:
        e["reason"] = "Lizenzstatus erlaubt keine Übernahme vor Freigabe (E-9)"
        e["plannedPath"] = f"{m.group(1)}{row['file']}"
    return e


def build_manifest(rows: list[dict]) -> dict:
    return {
        "schemaVersion": 1,
        "legacyRepository": LEGACY_REPO_URL,
        "legacyCommit": LEGACY_COMMIT,
        "inventory": "docs/analysis/ASSET_INVENTORY.md",
        "generator": "tools/assets/import-legacy-assets.py",
        "note": "Generiert. Jede Datei unter assets/ braucht hier einen Eintrag (AGENTS.md §1.7).",
        "assets": [entry(r) for r in rows],
    }


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def main(argv: list[str]) -> int:
    check = "--check" in argv
    legacy = Path(argv[argv.index("--legacy") + 1]) if "--legacy" in argv else ROOT.parent / "VPR"
    manifest = build_manifest(read_inventory())
    included = [a for a in manifest["assets"] if a["included"]]

    if check:
        problems = []
        if MANIFEST.read_text(encoding="utf-8") != dump(manifest):
            problems.append("MANIFEST.json ist veraltet")
        for a in included:
            p = ROOT / a["path"]
            if not p.exists():
                problems.append(f"fehlt: {a['path']}")
            elif not sha256(p.read_bytes()).startswith(a["sha256Prefix"]):
                problems.append(f"Hash passt nicht: {a['path']}")
        listed = {a["path"] for a in included} | {"assets/legacy/MANIFEST.json", "assets/legacy/CREDITS.md"}
        for f in sorted((ROOT / "assets").rglob("*")):
            rel = f.relative_to(ROOT).as_posix()
            if f.is_file() and rel not in listed:
                problems.append(f"ohne Manifest-Eintrag: {rel}")
        for p in problems:
            print(p, file=sys.stderr)
        print(f"{len(included)} Assets geprüft, {len(problems)} Probleme")
        return 1 if problems else 0

    for a in included:
        data = subprocess.run(["git", "-C", str(legacy), "show", f"{LEGACY_COMMIT}:{a['legacyPath']}"],
                              check=True, capture_output=True).stdout
        if not sha256(data).startswith(a["sha256Prefix"]):
            raise SystemExit(f"Hash von {a['legacyPath']} weicht vom Inventar ab")
        out = ROOT / a["path"]
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_bytes(data)
        a_sha = sha256(data)
        print(f"übernommen: {a['path']} ({len(data)} B, {a_sha[:16]})")
    MANIFEST.parent.mkdir(parents=True, exist_ok=True)
    MANIFEST.write_bytes(dump(manifest).encode("utf-8"))
    print(f"Manifest: {len(manifest['assets'])} Einträge, {len(included)} eingecheckt")
    return 0


def dump(obj) -> str:
    return json.dumps(obj, ensure_ascii=False, indent=2) + "\n"


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
