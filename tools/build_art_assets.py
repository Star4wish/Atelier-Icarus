"""Convert Seedream 5.5 raw illustrations into 80x80 game icon PNGs (v0.4 IconSet rule).

Raw images stay opaque on a painted midnight studio background. Gear has 15 base x MK illustrations;
this script applies a rarity color grade + border + mint-gold-amber gem badge locally to produce 45
gear icon files covering all 180 variants (4 templates share the same base/MK/rarity artwork).
All other current item illustrations are resized to 80x80 RGBA with softly rounded corners.

Safe during a partial quota-limited run: only raw files that exist are converted; existing AI placeholders
remain untouched unless all 73 originals are present (then obsolete placeholders are pruned).
"""
from __future__ import annotations
from pathlib import Path
from PIL import Image, ImageDraw, ImageEnhance
import hashlib
import json
import shutil
import sys

ROOT = Path(__file__).resolve().parent.parent
RAW = ROOT / "assets" / "seedream-raw" / "named"
OUT = ROOT / "src" / "Atelier-Icarus" / "Assets" / "Icons"
BACKUP = ROOT / "assets" / "placeholder-icons"
FINAL_MAP = ROOT / "assets" / "final-icons-map.json"
HI = 240
FINAL = 80
RADIUS = 26

GEAR_BASES = ["photon_lance", "barrage_array", "deflection_shield", "composite_armor", "curvature_thruster"]
RARITIES = [("fine", 0), ("rare", 1), ("legendary", 2)]
MATERIAL_KEYS = (
    ["elite_t1", "elite_t2", "elite_t3", "elite_t4", "elite_t5", "boss_echo", "boss_heart", "boss_requiem",
     "boss_essence", "calib_t1", "calib_t2", "calib_t3", "calib_t4", "calib_t5", "calib_legend"]
    + [f"module_{b}" for b in GEAR_BASES]
    + [f"component_{b}_{part}" for b in GEAR_BASES for part in ("frame", "core")]
)
KEY_CODES = ["lance", "barrage", "swarm", "bulwark", "ironwall", "drone", "sprint", "warp", "reactor"]
KEY_KEYS = (
    ["key_alch_tuning_crystal", "key_alch_starlink_dew", "key_alch_extra_slot_core", "key_alch_tetragon_sand",
     "key_alch_fusion_codex", "key_alch_auto_gear", "key_alch_calibration_prism"]
    + ["key_dawn_fire", "key_dawn_survival", "key_dawn_mobility"]
    + [f"key_star_{c}" for c in KEY_CODES] + [f"key_crown_{c}" for c in KEY_CODES]
)


def grade(im: Image.Image, rarity: str) -> Image.Image:
    if rarity == "fine":
        return ImageEnhance.Brightness(ImageEnhance.Color(im).enhance(0.96)).enhance(0.98)
    if rarity == "rare":
        im = ImageEnhance.Color(im).enhance(1.10)
        return ImageEnhance.Brightness(ImageEnhance.Contrast(im).enhance(1.03)).enhance(1.04)
    im = ImageEnhance.Color(im).enhance(1.18)
    im = ImageEnhance.Contrast(im).enhance(1.08)
    return ImageEnhance.Brightness(im).enhance(1.06)


def diamond(draw: ImageDraw.ImageDraw, cx: int, cy: int, r: int, fill, outline=None, width: int = 1) -> None:
    draw.polygon([(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)], fill=fill, outline=outline, width=width)


def gear_icon(raw_path: Path, rarity: str) -> Image.Image:
    im = Image.open(raw_path).convert("RGBA").resize((HI, HI), Image.Resampling.LANCZOS)
    rgb = grade(im.convert("RGB"), rarity).convert("RGBA")
    d = ImageDraw.Draw(rgb)
    if rarity == "fine":
        d.rounded_rectangle([3, 3, HI - 4, HI - 4], radius=RADIUS, outline=(181, 201, 222, 255), width=4)
        badge, edge = (54, 78, 101, 255), (211, 228, 242, 255)
    elif rarity == "rare":
        d.rounded_rectangle([2, 2, HI - 3, HI - 3], radius=RADIUS, outline=(74, 203, 255, 255), width=6)
        d.rounded_rectangle([10, 10, HI - 11, HI - 11], radius=RADIUS - 6, outline=(160, 233, 255, 150), width=2)
        badge, edge = (23, 102, 149, 255), (167, 240, 255, 255)
    else:
        # Warm inner glow + double gilded frame for Legendary.
        d.rounded_rectangle([1, 1, HI - 2, HI - 2], radius=RADIUS, outline=(255, 198, 82, 255), width=8)
        d.rounded_rectangle([13, 13, HI - 14, HI - 14], radius=RADIUS - 8, outline=(255, 238, 176, 210), width=2)
        badge, edge = (135, 77, 18, 255), (255, 231, 155, 255)
    # Rarity gem/crown badge at bottom-right.
    cx, cy, rr = 207, 207, 26
    d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=badge, outline=edge, width=4)
    if rarity == "fine":
        diamond(d, cx, cy, 13, (222, 234, 244, 255), (85, 109, 132, 255))
    elif rarity == "rare":
        diamond(d, cx - 8, cy + 1, 9, (164, 240, 255, 255), (31, 106, 148, 255))
        diamond(d, cx + 8, cy + 1, 9, (231, 250, 255, 255), (31, 106, 148, 255))
    else:
        # Tiny five-point crown, no letters.
        d.polygon([(cx - 15, cy + 10), (cx - 17, cy - 8), (cx - 7, cy + 1), (cx, cy - 15), (cx + 7, cy + 1), (cx + 17, cy - 8), (cx + 15, cy + 10)], fill=(255, 225, 115, 255), outline=(125, 70, 12, 255))
        d.rectangle([cx - 15, cy + 9, cx + 15, cy + 14], fill=(255, 242, 178, 255))
    mask = Image.new("L", (HI, HI), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, HI - 1, HI - 1], radius=RADIUS, fill=255)
    rgb.putalpha(mask)
    return rgb.resize((FINAL, FINAL), Image.Resampling.LANCZOS)


def rounded_icon(raw_path: Path, radius: int = 22) -> Image.Image:
    im = Image.open(raw_path).convert("RGBA").resize((HI, HI), Image.Resampling.LANCZOS)
    mask = Image.new("L", (HI, HI), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, HI - 1, HI - 1], radius=radius, fill=255)
    im.putalpha(mask)
    return im.resize((FINAL, FINAL), Image.Resampling.LANCZOS)


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    BACKUP.mkdir(parents=True, exist_ok=True)
    records = []
    written = set()
    preview = []
    raw_available = sorted(p.stem for p in RAW.glob("*.png"))
    for base in GEAR_BASES:
        for mk in (1, 2, 3):
            raw = RAW / f"gear_{base}_mk{mk}.png"
            if not raw.exists():
                continue
            for rarity, _ in RARITIES:
                filename = f"gear_{base}_mk{mk}_{rarity}.png"
                icon = gear_icon(raw, rarity)
                dst = OUT / filename
                icon.save(dst, "PNG", optimize=True)
                written.add(filename)
                records.append({"file": filename, "kind": "gear-rarity-composite", "raw": raw.name, "rarity": rarity, "size": [FINAL, FINAL], "sha256": hashlib.sha256(dst.read_bytes()).hexdigest()})
                if rarity == "legendary":
                    preview.append((f"{base}_mk{mk}", icon))
    for raw_stem in MATERIAL_KEYS + KEY_KEYS:
        raw = RAW / f"{raw_stem}.png"
        if not raw.exists():
            continue
        filename = f"{raw_stem}.png"
        rounded_icon(raw).save(OUT / filename, "PNG", optimize=True)
        written.add(filename)
        records.append({"file": filename, "kind": "item-illustration", "raw": raw.name, "size": [FINAL, FINAL], "sha256": hashlib.sha256((OUT / filename).read_bytes()).hexdigest()})
        preview.append((raw_stem, Image.open(OUT / filename).convert("RGBA")))
    # Tab artwork derives from finished original item illustrations (no third-party assets).
    for tab_src, tab_dst in [("key_alch_tuning_crystal.png", "tab.png")]:
        if (RAW / tab_src).exists():
            rounded_icon(RAW / tab_src, radius=36).save(OUT / tab_dst, "PNG", optimize=True)
            written.add(tab_dst)
            records.append({"file": tab_dst, "kind": "tab-derived", "raw": tab_src, "size": [FINAL, FINAL]})
    complete_originals = len(raw_available) == 73
    if complete_originals:
        legacy = {p.name for p in BACKUP.glob("*.png")}
        # Keep only final files; names that collide with final illustrations have already been overwritten in OUT.
        for name in legacy:
            if name not in written:
                p = OUT / name
                if p.exists():
                    p.unlink()
    else:
        # Old placeholders stay in OUT as fallbacks for raws not yet generated.
        pass
    payload = {"raw_available": len(raw_available), "expected_raw": 73, "complete_originals": complete_originals, "composite_icons_written": len(records), "out_dir": str(OUT), "files": records}
    if preview:
        cols = 10
        rows = (len(preview) + cols - 1) // cols
        cellw, cellh = 112, 106
        sheet = Image.new("RGB", (cols * cellw, rows * cellh), (18, 20, 34))
        draw = ImageDraw.Draw(sheet)
        for i, (label, icon) in enumerate(preview):
            x = (i % cols) * cellw + 16
            y = (i // cols) * cellh + 4
            sheet.paste(icon.convert("RGB"), (x, y))
            draw.text((x, y + 82), label[:17], fill=(207, 217, 239))
        sheet_path = ROOT / "assets" / "item-icons-contact-sheet.png"
        sheet.save(sheet_path, "PNG", optimize=True)
        payload["contact_sheet"] = str(sheet_path.relative_to(ROOT))
    FINAL_MAP.write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({k: payload[k] for k in ("raw_available", "expected_raw", "complete_originals", "composite_icons_written", "out_dir")}, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    sys.exit(main())
