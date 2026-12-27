"""Generate the small original icons embedded in Atelier-Icarus.dll.

Run from the project root with a Python that has Pillow:
    python tools/generate_icons.py
No game assets or external artwork are used.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
import math
import random

OUT = Path(__file__).resolve().parent.parent / "src" / "Atelier-Icarus" / "Assets" / "Icons"
OUT.mkdir(parents=True, exist_ok=True)
SIZE = 96
SCALE = 3


def canvas(bg_top, bg_bottom):
    w = SIZE * SCALE
    img = Image.new("RGBA", (w, w), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for y in range(w):
        t = y / max(1, w - 1)
        c = tuple(int(bg_top[i] * (1 - t) + bg_bottom[i] * t) for i in range(3)) + (255,)
        d.line([(0, y), (w, y)], fill=c)
    mask = Image.new("L", (w, w), 0)
    ImageDraw.Draw(mask).rounded_rectangle([3 * SCALE, 3 * SCALE, w - 3 * SCALE, w - 3 * SCALE], radius=20 * SCALE, fill=255)
    img.putalpha(mask)
    return img


def finish(img, name):
    img = img.resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    img.save(OUT / name, "PNG", optimize=True)


def star(d, cx, cy, r, fill, points=5, inner=0.45, rotation=-90):
    pts = []
    for i in range(points * 2):
        ang = math.radians(rotation + i * 180 / points)
        rr = r if i % 2 == 0 else r * inner
        pts.append((cx + rr * math.cos(ang), cy + rr * math.sin(ang)))
    d.polygon(pts, fill=fill)


def diamond(d, cx, cy, r, fill, outline=None):
    d.polygon([(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)], fill=fill, outline=outline)


def glyph_tier(d, cx, cy, tier, color):
    r = 16 * SCALE
    for i in range(tier):
        ang = math.radians(-90 + i * 360 / max(1, tier))
        px, py = cx + 20 * SCALE * math.cos(ang), cy + 20 * SCALE * math.sin(ang)
        d.ellipse([px - r / 2, py - r / 2, px + r / 2, py + r / 2], fill=color)
    if tier == 1:
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=color)


def make_tab():
    img = canvas((74, 48, 124), (36, 25, 74))
    d = ImageDraw.Draw(img)
    s = SCALE
    # round-bottom flask with a bright alchemy drop
    d.line([(44 * s, 18 * s), (44 * s, 38 * s)], fill=(238, 228, 255, 255), width=5 * s)
    d.line([(52 * s, 18 * s), (52 * s, 38 * s)], fill=(238, 228, 255, 255), width=5 * s)
    d.ellipse([22 * s, 36 * s, 74 * s, 88 * s], fill=(238, 228, 255, 255))
    d.rectangle([33 * s, 56 * s, 63 * s, 73 * s], fill=(113, 224, 255, 255))
    d.ellipse([33 * s, 53 * s, 63 * s, 68 * s], fill=(113, 224, 255, 255))
    d.ellipse([32 * s, 18 * s, 64 * s, 30 * s], fill=(255, 213, 120, 255))
    star(d, 64 * s, 30 * s, 10 * s, (255, 244, 190, 255), points=4, inner=0.3)
    finish(img, "tab.png")


def make_elite():
    palettes = [
        ((54, 128, 116), (18, 58, 72), (134, 245, 213)),
        ((62, 118, 170), (22, 49, 91), (143, 220, 255)),
        ((161, 76, 60), (76, 25, 38), (255, 190, 135)),
        ((112, 77, 175), (44, 28, 92), (218, 185, 255)),
        ((161, 125, 42), (70, 48, 17), (255, 238, 157)),
    ]
    for i, (top, bottom, glow) in enumerate(palettes, 1):
        img = canvas(top, bottom)
        d = ImageDraw.Draw(img)
        s = SCALE
        # hexagon crystal
        pts = [(48 * s + 27 * s * math.cos(math.radians(60 * k - 30)), 48 * s + 27 * s * math.sin(math.radians(60 * k - 30))) for k in range(6)]
        d.polygon(pts, fill=glow + (255,))
        pts2 = [(48 * s + 19 * s * math.cos(math.radians(60 * k - 30)), 48 * s + 19 * s * math.sin(math.radians(60 * k - 30))) for k in range(6)]
        d.polygon(pts2, fill=(240, 250, 255, 255))
        glyph_tier(d, 48 * s, 48 * s, i, bottom + (255,))
        finish(img, f"elite_t{i}.png")


def make_boss():
    specs = [
        ("boss_echo.png", ((134, 42, 74), (48, 15, 42)), (255, 192, 205), "wave"),
        ("boss_heart.png", ((131, 54, 40), (49, 18, 22)), (255, 209, 150), "heart"),
        ("boss_requiem.png", ((70, 47, 126), (22, 15, 51)), (215, 184, 255), "note"),
    ]
    for name, (top, bottom), glow, kind in specs:
        img = canvas(top, bottom)
        d = ImageDraw.Draw(img)
        s = SCALE
        diamond(d, 48 * s, 48 * s, 31 * s, (40, 20, 40, 180), glow + (255,))
        diamond(d, 48 * s, 48 * s, 25 * s, glow + (255,))
        if kind == "wave":
            for rr in (8, 14):
                d.ellipse([(48 - rr) * s, (48 - rr) * s, (48 + rr) * s, (48 + rr) * s], outline=(75, 24, 51, 255), width=3 * s)
            d.ellipse([43 * s, 43 * s, 53 * s, 53 * s], fill=(75, 24, 51, 255))
        elif kind == "heart":
            d.ellipse([31 * s, 32 * s, 51 * s, 52 * s], fill=(102, 33, 30, 255))
            d.ellipse([45 * s, 32 * s, 65 * s, 52 * s], fill=(102, 33, 30, 255))
            d.polygon([(32 * s, 45 * s), (64 * s, 45 * s), (48 * s, 67 * s)], fill=(102, 33, 30, 255))
        else:
            d.ellipse([35 * s, 57 * s, 51 * s, 68 * s], fill=(48, 27, 78, 255))
            d.line([(50 * s, 60 * s), (50 * s, 27 * s)], fill=(48, 27, 78, 255), width=5 * s)
            d.line([(50 * s, 27 * s), (64 * s, 34 * s)], fill=(48, 27, 78, 255), width=5 * s)
        finish(img, name)


def make_essence():
    img = canvas((120, 82, 30), (44, 25, 17))
    d = ImageDraw.Draw(img)
    s = SCALE
    d.polygon([(48 * s, 13 * s), (72 * s, 40 * s), (62 * s, 82 * s), (34 * s, 82 * s), (24 * s, 40 * s)], fill=(255, 218, 114, 255))
    d.polygon([(48 * s, 13 * s), (56 * s, 43 * s), (48 * s, 82 * s), (34 * s, 82 * s), (24 * s, 40 * s)], fill=(255, 239, 178, 255))
    d.line([(48 * s, 13 * s), (48 * s, 82 * s)], fill=(173, 111, 39, 255), width=3 * s)
    star(d, 70 * s, 24 * s, 8 * s, (255, 251, 228, 255), points=4, inner=0.32)
    finish(img, "boss_essence.png")


def make_calib():
    for i in range(1, 6):
        t = (i - 1) / 4
        top = (int(35 + 30 * t), int(95 + 70 * t), int(138 + 48 * t))
        bottom = (int(12 + 16 * t), int(35 + 35 * t), int(67 + 40 * t))
        img = canvas(top, bottom)
        d = ImageDraw.Draw(img)
        s = SCALE
        d.rounded_rectangle([25 * s, 18 * s, 71 * s, 79 * s], radius=8 * s, fill=(232, 250, 255, 255))
        d.rounded_rectangle([31 * s, 25 * s, 65 * s, 72 * s], radius=4 * s, fill=(35, 81, 116, 255))
        for k in range(i):
            y = 65 * s - k * 8 * s
            d.rounded_rectangle([36 * s, y, 60 * s, y + 4 * s], radius=2 * s, fill=(137, 236, 255, 255))
        d.ellipse([39 * s, 12 * s, 57 * s, 24 * s], fill=(255, 227, 133, 255))
        finish(img, f"calib_t{i}.png")
    img = canvas((102, 60, 149), (37, 19, 63))
    d = ImageDraw.Draw(img)
    s = SCALE
    d.rounded_rectangle([23 * s, 17 * s, 73 * s, 80 * s], radius=9 * s, fill=(255, 242, 185, 255))
    d.rounded_rectangle([30 * s, 24 * s, 66 * s, 72 * s], radius=5 * s, fill=(82, 39, 113, 255))
    star(d, 48 * s, 47 * s, 17 * s, (255, 228, 123, 255), points=5, inner=0.45)
    finish(img, "calib_legend.png")


def make_module():
    img = canvas((76, 83, 100), (31, 37, 54))
    d = ImageDraw.Draw(img)
    s = SCALE
    d.rounded_rectangle([21 * s, 25 * s, 75 * s, 73 * s], radius=8 * s, fill=(179, 195, 224, 255))
    d.rounded_rectangle([28 * s, 32 * s, 68 * s, 66 * s], radius=4 * s, fill=(53, 68, 101, 255))
    d.ellipse([39 * s, 39 * s, 57 * s, 57 * s], fill=(115, 223, 255, 255))
    for x in (30, 42, 54, 66):
        d.rectangle([(x - 2) * s, 19 * s, (x + 2) * s, 29 * s], fill=(255, 216, 123, 255))
        d.rectangle([(x - 2) * s, 70 * s, (x + 2) * s, 80 * s], fill=(255, 216, 123, 255))
    finish(img, "module.png")


def make_gear():
    # Five original, deliberately simple symbols: lance, fan barrage, shield, armor, thruster.
    img = canvas((119, 63, 69), (47, 25, 40))
    d = ImageDraw.Draw(img); s = SCALE
    d.polygon([(16 * s, 76 * s), (68 * s, 22 * s), (81 * s, 35 * s), (29 * s, 88 * s)], fill=(255, 224, 155, 255))
    d.polygon([(68 * s, 22 * s), (81 * s, 35 * s), (71 * s, 43 * s), (61 * s, 31 * s)], fill=(255, 248, 211, 255))
    d.ellipse([54 * s, 12 * s, 84 * s, 42 * s], outline=(255, 203, 111, 255), width=3 * s)
    finish(img, "gear_photon_lance.png")

    img = canvas((139, 89, 43), (54, 31, 17))
    d = ImageDraw.Draw(img); s = SCALE
    for k in range(5):
        x = (22 + k * 13) * s
        d.polygon([(x, 20 * s), (x + 7 * s, 47 * s), (x + 3 * s, 78 * s), (x - 3 * s, 78 * s), (x - 7 * s, 47 * s)], fill=(255, 224, 153, 255) if k % 2 == 0 else (255, 173, 92, 255))
    d.rounded_rectangle([17 * s, 72 * s, 79 * s, 83 * s], radius=5 * s, fill=(255, 239, 196, 255))
    finish(img, "gear_barrage_array.png")

    img = canvas((41, 103, 137), (17, 40, 67))
    d = ImageDraw.Draw(img); s = SCALE
    d.polygon([(48 * s, 12 * s), (78 * s, 28 * s), (73 * s, 63 * s), (48 * s, 86 * s), (23 * s, 63 * s), (18 * s, 28 * s)], fill=(159, 229, 255, 255))
    d.polygon([(48 * s, 23 * s), (66 * s, 34 * s), (63 * s, 57 * s), (48 * s, 73 * s), (33 * s, 57 * s), (30 * s, 34 * s)], fill=(36, 81, 119, 255))
    d.ellipse([38 * s, 36 * s, 58 * s, 56 * s], fill=(255, 224, 143, 255))
    finish(img, "gear_deflection_shield.png")

    img = canvas((92, 97, 115), (36, 39, 55))
    d = ImageDraw.Draw(img); s = SCALE
    d.polygon([(18 * s, 25 * s), (37 * s, 14 * s), (59 * s, 14 * s), (78 * s, 25 * s), (72 * s, 66 * s), (48 * s, 85 * s), (24 * s, 66 * s)], fill=(196, 205, 226, 255))
    d.polygon([(48 * s, 23 * s), (69 * s, 32 * s), (64 * s, 61 * s), (48 * s, 74 * s), (32 * s, 61 * s), (27 * s, 32 * s)], fill=(99, 112, 143, 255))
    d.line([(48 * s, 25 * s), (48 * s, 74 * s)], fill=(238, 244, 255, 255), width=3 * s)
    finish(img, "gear_composite_armor.png")

    img = canvas((102, 69, 160), (40, 22, 76))
    d = ImageDraw.Draw(img); s = SCALE
    d.ellipse([20 * s, 23 * s, 75 * s, 75 * s], fill=(204, 181, 255, 255))
    d.ellipse([31 * s, 34 * s, 65 * s, 66 * s], fill=(56, 32, 104, 255))
    d.polygon([(44 * s, 38 * s), (78 * s, 23 * s), (79 * s, 36 * s), (47 * s, 56 * s)], fill=(246, 220, 137, 255))
    d.polygon([(44 * s, 60 * s), (80 * s, 75 * s), (68 * s, 83 * s), (36 * s, 65 * s)], fill=(117, 236, 255, 255))
    finish(img, "gear_curvature_thruster.png")


def make_keys():
    # Alchemy key items: a faceted crystal/prism motif.
    img = canvas((64, 128, 123), (24, 55, 82))
    d = ImageDraw.Draw(img); s = SCALE
    d.polygon([(48 * s, 11 * s), (78 * s, 42 * s), (62 * s, 86 * s), (34 * s, 86 * s), (18 * s, 42 * s)], fill=(157, 247, 227, 255))
    d.polygon([(48 * s, 11 * s), (48 * s, 86 * s), (34 * s, 86 * s), (18 * s, 42 * s)], fill=(224, 255, 247, 255))
    star(d, 69 * s, 25 * s, 10 * s, (255, 238, 167, 255), points=4, inner=0.3)
    finish(img, "key_alchemy.png")
    # Dawn: three little flame-drops in one clear dawn token.
    img = canvas((135, 85, 63), (54, 30, 57))
    d = ImageDraw.Draw(img); s = SCALE
    for i, (cx, cy) in enumerate([(34, 40), (48, 29), (62, 40)]):
        d.ellipse([(cx - 10) * s, (cy - 10) * s, (cx + 10) * s, (cy + 22) * s], fill=(255, 204, 127, 255))
        d.polygon([(cx * s, (cy - 18) * s), ((cx + 12) * s, cy * s), ((cx - 12) * s, cy * s)], fill=(255, 235, 195, 255))
    d.rounded_rectangle([17 * s, 62 * s, 79 * s, 83 * s], radius=8 * s, fill=(255, 244, 204, 255))
    finish(img, "key_dawn.png")
    # Star契约: four-pointed star with two linked rings.
    img = canvas((75, 63, 136), (29, 24, 70))
    d = ImageDraw.Draw(img); s = SCALE
    d.ellipse([25 * s, 29 * s, 71 * s, 75 * s], outline=(155, 234, 255, 255), width=4 * s)
    star(d, 48 * s, 48 * s, 30 * s, (255, 220, 132, 255), points=4, inner=0.33)
    d.ellipse([42 * s, 42 * s, 54 * s, 54 * s], fill=(124, 86, 216, 255))
    finish(img, "key_star.png")
    # Crown: a deliberately generic crown symbol, no third-party artwork.
    img = canvas((138, 85, 53), (54, 27, 48))
    d = ImageDraw.Draw(img); s = SCALE
    d.polygon([(20 * s, 68 * s), (18 * s, 34 * s), (36 * s, 49 * s), (48 * s, 25 * s), (60 * s, 49 * s), (78 * s, 34 * s), (76 * s, 68 * s)], fill=(255, 210, 115, 255))
    d.rounded_rectangle([20 * s, 66 * s, 76 * s, 82 * s], radius=4 * s, fill=(255, 243, 195, 255))
    for cx, color in [(24, (255, 129, 164, 255)), (48, (132, 229, 255, 255)), (72, (165, 161, 255, 255))]:
        d.ellipse([(cx - 5) * s, 54 * s, (cx + 5) * s, 64 * s], fill=color)
    finish(img, "key_crown.png")


def make_components():
    # Structural frame: layered alloy brackets.
    img = canvas((86, 103, 126), (36, 44, 61))
    d = ImageDraw.Draw(img); s = SCALE
    d.rounded_rectangle([17 * s, 29 * s, 79 * s, 44 * s], radius=4 * s, fill=(204, 216, 235, 255))
    d.rounded_rectangle([28 * s, 44 * s, 43 * s, 72 * s], radius=4 * s, fill=(169, 190, 219, 255))
    d.rounded_rectangle([53 * s, 44 * s, 68 * s, 72 * s], radius=4 * s, fill=(169, 190, 219, 255))
    d.rounded_rectangle([17 * s, 68 * s, 79 * s, 80 * s], radius=4 * s, fill=(204, 216, 235, 255))
    d.ellipse([24 * s, 34 * s, 32 * s, 42 * s], fill=(255, 214, 127, 255))
    d.ellipse([64 * s, 34 * s, 72 * s, 42 * s], fill=(255, 214, 127, 255))
    finish(img, "component_frame.png")
    # Control core: chip with glowing traces.
    img = canvas((65, 92, 145), (26, 36, 77))
    d = ImageDraw.Draw(img); s = SCALE
    d.rounded_rectangle([28 * s, 23 * s, 68 * s, 73 * s], radius=6 * s, fill=(159, 211, 255, 255))
    d.rounded_rectangle([36 * s, 31 * s, 60 * s, 65 * s], radius=4 * s, fill=(38, 59, 114, 255))
    d.ellipse([43 * s, 43 * s, 53 * s, 53 * s], fill=(255, 230, 146, 255))
    for k in range(4):
        x = (34 + k * 10) * s
        d.rectangle([x - 2 * s, 15 * s, x + 2 * s, 27 * s], fill=(255, 224, 135, 255))
        d.rectangle([x - 2 * s, 69 * s, x + 2 * s, 81 * s], fill=(255, 224, 135, 255))
    finish(img, "component_core.png")


if __name__ == "__main__":
    make_tab()
    make_elite()
    make_boss()
    make_essence()
    make_calib()
    make_module()
    make_gear()
    make_keys()
    make_components()
    print("generated", len(list(OUT.glob("*.png"))), "icons in", OUT)
