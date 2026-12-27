"""Convert Seedream 5.5 tech/talent theme originals into 80x80 game icons and a contact sheet preview."""
from pathlib import Path
from PIL import Image, ImageDraw
import hashlib
import json
import sys

ROOT = Path(__file__).resolve().parent.parent
RAW = ROOT / "assets" / "seedream-tech-raw" / "named"
OUT = ROOT / "src" / "Atelier-Icarus" / "Assets" / "TechIcons"
MANIFEST = ROOT / "assets" / "seedream-tech-manifest.json"
MAP_OUT = ROOT / "assets" / "tech-icons-map.json"
SHEET = ROOT / "assets" / "tech-icons-contact-sheet.png"
HI, FINAL, RADIUS = 240, 80, 22


def rounded(raw: Path, radius=RADIUS) -> Image.Image:
    im = Image.open(raw).convert("RGBA").resize((HI, HI), Image.Resampling.LANCZOS)
    mask = Image.new("L", (HI, HI), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, HI - 1, HI - 1], radius=radius, fill=255)
    im.putalpha(mask)
    return im.resize((FINAL, FINAL), Image.Resampling.LANCZOS)


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    records = []
    thumbs = []
    for item in manifest["items"]:
        k = item["key"]
        raw = RAW / (k + ".png")
        if not raw.exists():
            records.append({"key": k, "title_zh": item["title_zh"], "group": item["group"], "available": False})
            continue
        icon = rounded(raw)
        dst = OUT / (k + ".png")
        icon.save(dst, "PNG", optimize=True)
        records.append({"key": k, "title_zh": item["title_zh"], "group": item["group"], "available": True, "file": str(dst.relative_to(ROOT)), "size": [FINAL, FINAL], "sha256": hashlib.sha256(dst.read_bytes()).hexdigest(), "raw_sha256": hashlib.sha256(raw.read_bytes()).hexdigest()})
        thumbs.append((k, icon))
    if thumbs:
        cols = 7
        rows = (len(thumbs) + cols - 1) // cols
        cellw, cellh = 132, 112
        sheet = Image.new("RGB", (cols * cellw, rows * cellh), (22, 24, 42))
        d = ImageDraw.Draw(sheet)
        for i, (k, icon) in enumerate(thumbs):
            x = (i % cols) * cellw + 26
            y = (i // cols) * cellh + 8
            sheet.paste(icon.convert("RGB"), (x, y))
            label = k.replace("tech_", "")
            d.text((x - 6, y + 84), label[:21], fill=(205, 214, 236))
        sheet.save(SHEET, "PNG", optimize=True)
    payload = {"available": len(thumbs), "expected": len(manifest["items"]), "complete": len(thumbs) == len(manifest["items"]), "icons": records, "contact_sheet": str(SHEET.relative_to(ROOT)) if thumbs else None}
    MAP_OUT.write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({"available": payload["available"], "expected": payload["expected"], "complete": payload["complete"]}, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    sys.exit(main())
