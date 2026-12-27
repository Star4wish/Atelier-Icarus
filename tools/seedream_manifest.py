"""Build the curated Seedream 5.5 illustration manifest for ALL current Atelier-Icarus item art.

Per v0.4/v1.1 art rules, gear needs 5 bases x 3 MK = 15 illustrations; rarity is a local tint/badge overlay
producing 45 final gear icons which cover all 180 variants (4 templates share the same base/MK/rarity art).
The other 58 current registered items get one original Seedream illustration each.
Total raw illustrations: 73. Output: assets/seedream-manifest.json.
"""
from pathlib import Path
import json

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets" / "seedream-manifest.json"

STYLE = (
    "Premium collectible RPG inventory icon, richly painted stylized fantasy sci-fi illustration with "
    "hand-crafted material texture, ONE centered hero object occupying about 70 percent of a square canvas, "
    "deep midnight-indigo to near-black studio background with subtle vignette and faint alchemical motes, "
    "cinematic warm-and-cool rim lighting, crisp silhouette readable at 80 pixels, refined original design. "
    "No text, no letters, no numbers, no watermark, no logo, no frame, no border, no scenery, no characters."
)


def entry(key, category, title_zh, title_en, subject):
    return {
        "key": key,
        "category": category,
        "title_zh": title_zh,
        "title_en": title_en,
        "prompt": subject + " " + STYLE,
    }


items = []

# ------------------------------------------------------------------ 15 gear base x MK originals
GEAR = {
    "photon_lance": {
        "zh": "光子长矛", "en": "Photon Lance", "family": "radiant golden photon lance with cyan crystal core",
        "mk": [
            "MK-I trainee pattern: a compact sleek bronze-and-blued-steel energy lance with one modest cyan crystal emitter at the tip and simple sturdy fittings, practical field equipment.",
            "MK-II adept pattern: a longer elegant steel-and-gold photon lance with twin faceted cyan crystal fins flanking a bright blue plasma channel and fine engraved metal collars, clearly more refined than a trainee model.",
            "MK-III apex pattern: a majestic ornate hand-forged golden photon lance with a large luminous cyan crystal plasma core, intricate brass filigree and blued-steel scrollwork, prismatic crystal tip and supreme regal presence.",
        ],
    },
    "barrage_array": {
        "zh": "弹幕阵列", "en": "Barrage Array", "family": "multi-barrel amber-orange energy barrage cannon fan",
        "mk": [
            "MK-I trainee pattern: a compact utilitarian triple-barrel rotary energy cannon with simple dark bronze housings and small glowing amber-orange emitters, sturdy field craftsmanship.",
            "MK-II adept pattern: an expanded five-barrel fan-shaped rapid-fire cannon array in polished steel and warm gold, with sleek cooling fins, bright orange-glowing plasma vents and intricate mechanical linkages.",
            "MK-III apex pattern: a magnificent seven-barrel celestial barrage reliquary shaped like an ornate fan of prisms, gilded baroque scrollwork, blazing amber-orange sunfire crystal cores and royal jewel inlays.",
        ],
    },
    "deflection_shield": {
        "zh": "偏导护盾", "en": "Deflection Shield", "family": "cyan-turquoise circular energy deflection shield",
        "mk": [
            "MK-I trainee pattern: a compact round shield of brushed steel and bronze with a small luminous cyan crystal boss in the center and simple concentric deflection grooves.",
            "MK-II adept pattern: a layered hexagonal astrolabe-like deflector shield in silver and gold with a clearly visible glowing turquoise energy field ring and floating crystal nodes around the rim.",
            "MK-III apex pattern: a magnificent ornate golden astronomic astrolabe buckler featuring nested luminous aquamarine rings, a large radiant cyan crystal core, jewel studs and exquisite filigree, legendary relic aura.",
        ],
    },
    "composite_armor": {
        "zh": "复合装甲", "en": "Composite Armor", "family": "violet-indigo heavy composite cuirass armor with silver alloy plates",
        "mk": [
            "MK-I trainee pattern: a practical matte steel-and-bronze breastplate with a simple violet cloth underlayer and one small glowing purple rivet-gem in the chest, field-worn utilitarian design.",
            "MK-II adept pattern: a reinforced layered cuirass of dark steel and silver alloy with angular pauldrons, elegant glowing violet energy seams and a faceted amethyst core set in the sternum.",
            "MK-III apex pattern: a regal heavy cuirass of obsidian-indigo alloy and ornate gold trim, layered wing-like shoulder plates, large radiant purple gemstone heart and luminous violet energy channels, legendary masterwork armor.",
        ],
    },
    "curvature_thruster": {
        "zh": "曲率推进器", "en": "Curvature Thruster", "family": "violet-blue warp drive engine and curvature thruster",
        "mk": [
            "MK-I trainee pattern: a compact single-bell bronze-and-steel thruster pod with simple curved stabilizer fins, a small blue-violet plasma flame and basic coiled ignition ring.",
            "MK-II adept pattern: a sleek twin-core thruster engine in silver and deep violet alloy, swept aerodynamic fins, concentric gyroscopic rings and a bright indigo-violet warp plume at its tail.",
            "MK-III apex pattern: a magnificent apex warp drive shaped like a regal mechanical astral comet, ornate gold-violet housing, layered wing-like stabilizers, multiple counter-rotating luminous amethyst rings and a starry cyan-violet plasma exhaust, legendary relic.",
        ],
    },
}
for base, meta in GEAR.items():
    for n, desc in enumerate(meta["mk"], 1):
        items.append(entry(f"gear_{base}_mk{n}", "gear", f"{meta['zh']} MK-{['I','II','III'][n-1]}", f"{meta['en']} MK-{['I','II','III'][n-1]}", desc))

# ------------------------------------------------------------------ 5 elite high-quality trait cores
elite = [
    ("elite_t1", "精英雾核·润泽", "Elite Mist Core — Moisture", "A single living crystal-orb sealed inside a small ornate bronze droplet cradle, translucent sea-green teal core gently glowing like morning dew and soft rain-mist, fresh aqua highlights, T1 humble refined charm."),
    ("elite_t2", "精英雾核·凝晶", "Elite Mist Core — Crystal", "A single perfectly faceted frost-blue crystal cluster orb around a bright cyan-white motes of freezing vapor, set on a delicate silver snowflake cradle, crisp glacial glints, T2 cold crystalline beauty."),
    ("elite_t3", "精英雾核·回响", "Elite Mist Core — Echo", "A single molten crimson amber orb with concentric harmonic resonance rings expanding outward like ripples of sound, glowing embers and dark bronze filigree cradle, warm fiery orange-red inner light, T3 resonant power."),
    ("elite_t4", "精英雾核·星华", "Elite Mist Core — Starlight", "A single violet-amethyst galaxy orb filled with tiny sparkling stardust and a swirling lavender nebula, suspended in a halo of small silver star points, deep cosmic purple radiance, T4 wondrous star-splendor."),
    ("elite_t5", "精英雾核·极萃", "Elite Mist Core — Quintessence", "A single supreme sovereign-gold radiant essence orb with a pearlescent white-gold core, layered petal-like engraved gold cradle and delicate prismatic aurora corona, luminous warm light, T5 ultimate pure quintessence."),
]
for key, zh, en, desc in elite:
    items.append(entry(key, "material", zh, en, desc))

# ------------------------------------------------------------------ 3 boss key trait cores + 1 equipment-only essence
boss = [
    ("boss_echo", "首领特质核心·源质回响", "Boss Trait Core — Origin Echo", "A mysterious pulsating magenta-crimson mist-heart relic floating inside three concentric golden-black echo rings, dark rose and hot pink inner flame radiating wave after wave like a heartbeat, ominous precious boss trophy, clearly a living trait core not raw ore."),
    ("boss_heart", "首领特质核心·不灭炉心", "Boss Trait Core — Undying Heart", "An everlasting furnace-heart relic: a dark glowing crimson-gold ember shaped like an ornate sculpted heart inside an intricate black-iron cage with molten gold seams, tiny sparks circling, warm immortal firelight, precious boss trophy."),
    ("boss_requiem", "首领特质核心·终焉赋格", "Boss Trait Core — Finale Fugue", "An elegant violet celestial requiem star-shaped relic with an ornate tuning-fork spire and a luminous deep purple crystal orb, dark ribbon-like aurora arcs of violet light curling around it, otherworldly cosmic final-song aura, precious boss trophy."),
]
for key, zh, en, desc in boss:
    items.append(entry(key, "material", zh, en, desc))
items.append(entry("boss_essence", "material", "首领源质", "Boss Origin Essence",
                   "Raw high-grade equipment forging material: a single rough angular amber-gold meteoric metal core with a molten orange inner lattice, cooled dark basalt crust breaking open to reveal golden geometric channels, heavy substantial mineral ingot floating upright, radiant industrial forge glow. Clearly an inorganic crafting mineral, NOT a heart and NOT a living creature."))

# ------------------------------------------------------------------ 6 calibration data
calib = [
    ("calib_t1", "校准数据·T1", "Calibration Data · T1", "A modest small bronze-framed glass data prism tablet with one simple etched circuit glyph and muted turquoise-teal inner glow, tidy beginner engineering trinket."),
    ("calib_t2", "校准数据·T2", "Calibration Data · T2", "A refined seafoam-green crystal data shard with two concentric etched mechanical rings and luminous mint-teal energy line, polished silver rim, clear step above basic."),
    ("calib_t3", "校准数据·T3", "Calibration Data · T3", "A sophisticated azure-blue faceted data lens with layered intricate geometric engravings, bright sapphire cyan inner light and fine gold-and-steel casing."),
    ("calib_t4", "校准数据·T4", "Calibration Data · T4", "An advanced violet-indigo cosmic data prism with nested rotating holographic rings, deep purple starry core and ornate platinum filigree frame."),
    ("calib_t5", "校准数据·T5", "Calibration Data · T5", "A masterwork radiant white-gold and amber data cube with intricate precision engraved latticework, brilliant pale-golden inner sunburst and floating small golden halo segments."),
    ("calib_legend", "传说校准数据", "Legendary Calibration Data", "A legendary celestial astrolabe data reliquary: an opulent gold-and-ivory crystalline sphere/octahedron wrapped by several slender luminous rings with prismatic rainbow-white starfire, jeweled crown finial and delicate sparkling aura, unmistakable supreme legendary artifact."),
]
for key, zh, en, desc in calib:
    items.append(entry(key, "material", zh, en, desc))

# ------------------------------------------------------------------ 5 uncalibrated modules
mods = {
    "photon_lance": "Uncalibrated Module — Photon Lance",
    "barrage_array": "Uncalibrated Module — Barrage Array",
    "deflection_shield": "Uncalibrated Module — Deflection Shield",
    "composite_armor": "Uncalibrated Module — Composite Armor",
    "curvature_thruster": "Uncalibrated Module — Curvature Thruster",
}
moddesc = {
    "photon_lance": "A visibly unfinished bare main-cannon module core: an open matte raw bronze-and-grey steel receiver housing with exposed empty socket rails and one dim dormant cyan crystal socket, no outer ornament, no long finished blade and no finished muzzle tip, industrial prototype waiting for calibration.",
    "barrage_array": "A visibly unfinished bare secondary-cannon module: a rough matte grey-steel rotary cylinder housing with six empty barrel sockets and one faint dim amber-orange emitter heart, open exposed mechanical clamps, no external ornament, prototype awaiting calibration.",
    "deflection_shield": "A visibly unfinished bare shield emitter core: an open grey steel ring chassis holding a raw clouded turquoise glass disc and bare copper induction coils, weak dim cyan glow, exposed unpolished casing with missing outer plates, prototype awaiting calibration.",
    "composite_armor": "A visibly unfinished bare armor module: a plain matte unpainted grey layered alloy torso plate with exposed rivets and one loose raw unpolished violet cabochon stone waiting in an empty chest socket, dull dim purple glimmer, no gilded trim, prototype awaiting calibration.",
    "curvature_thruster": "A visibly unfinished bare thruster module: an exposed raw dull-steel engine bell and naked copper vortex coils around an empty violet crystal chamber with only faint dim purple flicker, stripped industrial casing, no outer wings, prototype awaiting calibration.",
}
for base, en in mods.items():
    items.append(entry(f"module_{base}", "material", "未校准模块·" + en.split(" — ")[1], en, moddesc[base]))

# ------------------------------------------------------------------ 10 intermediate frame/control-core items
inter = {
    "photon_lance": ("主炮基体", "Main Cannon Frame", "an assembled bare main-cannon structural frame: sturdy bronze-and-steel mounting chassis, a long skeletal barrel rail with cooling slots and twin clamp brackets, clearly an unfinished mechanical frame with no crystal tip and no glowing weapon core",
                     "武器控制核心", "Weapon Control Core", "a compact precision weapon fire-control computer core: a faceted dark-blue computer crystal inside an octagonal silver-and-brass housing, bright orange-gold targeting reticle light at center, fine exposed circuit conduits and cooling fins, finished electronic subassembly not a weapon"),
    "barrage_array": ("副炮基体", "Secondary Cannon Frame", "an assembled bare rapid-fire cannon cylinder chassis: matte steel rotary receiver frame with six empty barrel bays, bronze bearing ring and mounting yoke, unfinished inert mechanical skeleton without glowing plasma",
                     "连射控制核心", "Rapid-Fire Control Core", "a compact cyclic fire-control module: a small golden-orange timing crystal enclosed in a circular bronze gear housing with concentric copper pulse coils and tiny blue indicator facets, finished electronic subassembly not a weapon"),
    "deflection_shield": ("护盾发生器基体", "Shield Generator Frame", "an assembled bare shield-generator chassis: stacked layered copper-and-silver circular induction rings and a sturdy titanium mounting cradle with open emitter sockets, unfinished industrial framework with no outer shield face and no bright energy field",
                         "偏导场控制核心", "Deflection Field Control Core", "a compact precision field-phase control core: a turquoise prism lens nested inside a silvery octagonal manifold, thin concentric gold modulator rings and delicate reflective mica plates, soft focused mint-cyan glow, finished electronic subassembly not a full shield"),
    "composite_armor": ("装甲基体", "Armor Hull Frame", "an assembled bare armor hull skeleton: layered unpainted grey steel chest plates, titanium ribs and interlocking shoulder hinges with small bronze fasteners, unfinished mechanical chassis with open core cavity and no gem and no glossy finish",
                        "结构控制核心", "Structural Control Core", "a compact structural stabilizer computer core: a dense dark graphite lattice block with a glowing violet pulse crystal at center, silver stress-distribution braces and thin copper sensor traces, finished electronic subassembly not full armor"),
    "curvature_thruster": ("推进器基体", "Thruster Drive Frame", "an assembled bare thruster drive chassis: a heavy raw steel engine bell with titanium outer ribs, copper magnetic coil housings and open mounting struts, unfinished mechanical framework with no glowing plasma and no decorative wings",
                           "曲率控制核心", "Curvature Control Core", "a compact curvature-field governor core: a luminous violet crystal sphere suspended inside nested slim silver gyroscope rings with tiny magenta sensor sparks and a bronze base socket, finished electronic subassembly not a full engine"),
}
for base, (fz, fe, fd, cz, ce, cd) in inter.items():
    zh_base = GEAR[base]["zh"]
    items.append(entry(f"component_{base}_frame", "component", f"{zh_base}组装基体", fe, fd))
    items.append(entry(f"component_{base}_core", "component", f"{zh_base}控制核心", ce, cd))

# ------------------------------------------------------------------ 7 alchemy key items
alch = [
    ("key_alch_tuning_crystal", "调律结晶", "Attunement Crystal", "A luminous multi-faceted prism crystal ring divided into five harmonious colored facets: ice blue, wind green, lightning violet, fire red and light gold, rotating around a small central tuning spire, crystalline musical resonance and delicate wisps of five colors, sacred alchemy tuning token."),
    ("key_alch_starlink_dew", "星结凝露", "Starlink Dew", "A graceful crescent cradle of silver filigree holding a cluster of luminous suspended dewdrops linked together like a constellation by thin golden threads of starlight, every glass-like droplet reflects a tiny star, iridescent transparent beads, exquisite alchemy catalyst."),
    ("key_alch_extra_slot_core", "余槽晶核", "Extra-Slot Core", "A mysterious nested crystal core shaped like an open luminous amethyst cube cradling a smaller floating golden crystal inside an extra empty socket halo, four little orbital ring fragments around it, signifies additional space and expansion, elegant alchemy key."),
    ("key_alch_tetragon_sand", "四相心砂", "Tetragon Sand", "A small exquisite brass-and-glass reliquary hourglass-like vial filled with luminous layered prismatic grains of four colors: icy cyan, emerald wind, fiery coral and violet starlight swirling in a gentle spiral around a tiny bright core, four-phase magic sand."),
    ("key_alch_fusion_codex", "融相秘典", "Deep Fusion Codex", "An ornate ancient alchemical codex made of luminous cobalt crystal plates bound in silver and gold, its open gemstone pages radiate two braided ribbons of teal and golden light merging into one, tiny embossed geometric sigils on cover but absolutely no readable letters, profound fusion knowledge artifact."),
    ("key_alch_auto_gear", "自驱机括", "Self-Driving Mechanism", "An intricate self-moving clockwork core: interlocked polished gold and bronze gears surrounding an emerald crystal heart, tiny glowing cyan governor pins and an elegant silver cage, appears to turn by itself with arcs of turquoise energy, masterwork automaton device."),
    ("key_alch_calibration_prism", "校准棱镜", "Calibration Prism", "A precision crystal optical instrument: a large clear triangular prism set in refined gold-and-blue-steel calipers, a single white-gold beam entering and dividing into four perfectly balanced colored rays, concentric micrometer rings and tiny jewel verniers, pristine scientific alchemy artifact."),
]
for key, zh, en, desc in alch:
    items.append(entry(key, "key", zh, en, desc))

# ------------------------------------------------------------------ 3 dawn dew + 9 star contracts + 9 crown crystals
dawn = [
    ("key_dawn_fire", "启明灵露·火力", "Dawn Dew — Firepower", "A sacred elegant round glass phial filled with swirling luminous crimson-orange dawn dew, sealed with a sculpted gold flame-shaped stopper and wrapped in fine gold wire, tiny sparks of firelight orbit the bright amber-red liquid, dawn enlightenment potion."),
    ("key_dawn_survival", "启明灵露·生存", "Dawn Dew — Survival", "A sacred elegant round crystal vial filled with luminous emerald-gold dawn dew, sealed with a sculpted gold leaf-shaped shield stopper and wrapped in silver-green vines, tiny motes of life-light orbit the jade-green liquid, protective dawn potion."),
    ("key_dawn_mobility", "启明灵露·机动", "Dawn Dew — Mobility", "A sacred elegant teardrop-shaped glass phial filled with luminous azure-sapphire dawn dew, sealed with a delicate gold wing-shaped stopper, fine silver wind ribbons swirling around the bright cyan-blue liquid with tiny feather-like sparkles, swift dawn potion."),
]
for key, zh, en, desc in dawn:
    items.append(entry(key, "key", zh, en, desc))

branches = [
    # code, zh, en, motif short, color description
    ("lance", "光矛", "Lance", "a radiant upright spearhead piercing a tiny golden star", "brilliant crimson and warm gold"),
    ("barrage", "弹幕", "Barrage", "a fan of many tiny shooting stars arranged like a peacock barrage", "vivid tangerine and honey gold"),
    ("swarm", "蜂群", "Swarm", "a honeycomb cluster of tiny glowing drone-bees around a central queen star", "amber yellow and warm emerald-gold"),
    ("bulwark", "壁垒", "Bulwark", "a round turquoise guard shield outlined in starlight", "aquamarine teal and pale gold"),
    ("ironwall", "铁壁", "Ironwall", "a miniature fortress battlement and anvil motif in silver and bronze", "steel silver and antique bronze"),
    ("drone", "工蜂", "Worker Drone", "a single elegant golden cog with tiny honeybee wings and honeycomb dots", "jade green and amber gold"),
    ("sprint", "疾行", "Sprint", "a pair of swept golden wind wings with a bright comet trail", "turquoise cyan and sunlit gold"),
    ("warp", "星跃", "Star Leap", "a tiny gate of concentric starlit rings around a leaping comet", "sapphire blue and amethyst violet"),
    ("reactor", "反应堆", "Reactor", "a glowing atom-like nucleus with three orbiting energy rings", "magenta rose and electric violet"),
]
for code, zh, en, motif, color in branches:
    items.append(entry(f"key_star_{code}", "key", "星契·" + zh, f"Star Contract — {en}",
                       f"A single premium astral contract talisman sculpted as an elegant {color} star-seal medallion: an eight-pointed faceted crystalline star rimmed in engraved gold, its center bearing {motif}, subtle luminous constellation lines engraved across the surface, a short dark indigo silk ribbon with a tiny gold tassel, clearly a collectible branch-bound star token."))
for code, zh, en, motif, color in branches:
    items.append(entry(f"key_crown_{code}", "key", "冠冕结晶·" + zh, f"Crown Crystal — {en}",
                       f"A single regal crown-shaped crystal reliquary: an ornate miniature golden circlet set with large faceted {color} gemstones, its silhouette shaped like a noble crown and centered on {motif}, fine jewel filigree and tiny radiating star sparkles, unmistakably an ultimate crown token more opulent than a star seal."))

assert len(items) == 73, len(items)
assert len({i["key"] for i in items}) == len(items)

manifest = {
    "schema": 1,
    "model_requested": "seedream5-5",
    "model_id": "doubao-seedream-5-5-261028",
    "size": "1K",
    "output_format": "png",
    "watermark": False,
    "optimize": False,
    "background": "opaque dark studio backdrop (native transparent text-to-image unavailable in executor)",
    "notes": [
        "Gear originals: 5 bases x 3 MK = 15; each final rarity uses a local color grade and rarity badge overlay.",
        "Material/component/key originals: 58; all 238 current item prototypes map to a final icon or a documented shared-art projection.",
        "First successful real Seedream 5.5 output is assigned to gear_photon_lance_mk3.",
    ],
    "count": len(items),
    "items": items,
}
OUT.parent.mkdir(parents=True, exist_ok=True)
OUT.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
print(f"wrote {manifest['count']} entries to {OUT}")
from collections import Counter
print(dict(Counter(i["category"] for i in items)))
