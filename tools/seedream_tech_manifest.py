"""Seedream 5.5 art manifest for the unified upgrade-tab talent/technology icon library.

61 original theme illustrations support the v2 143-node talent roster:
4 tree crests + 11 combat branch emblems + 14 combat numeric themes + 7 alchemy ordinary themes + 7 alchemy key skills
+ 9 crown capstones + 8 infinite apex emblems + 1 core-engine crest.
This is the asset library for the later TalentUpgradeView; it does not pretend that the tree UI is already wired.
"""
from pathlib import Path
import json

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets" / "seedream-tech-manifest.json"

STYLE = (
    "Ornate game technology-tree medallion icon, richly painted stylized fantasy sci-fi emblem, ONE bold symbolic "
    "object centered in a square canvas occupying about 72 percent, sculpted metallic materials with glowing enamel "
    "inlay, deep midnight-indigo to near-black background, dramatic colored rim light, very clear silhouette readable "
    "at 48 to 64 pixels, premium crafting RPG art direction. No text, no letters, no numbers, no watermark, no logo, "
    "no written runes, no frame around the image, no scenery, no characters."
)


def entry(key, group, title_zh, subject):
    return {"key": key, "group": group, "title_zh": title_zh, "prompt": subject + " " + STYLE}


items = []

# ---------------------------------------------------------------- 4 crests
items += [
    entry("tech_crest_firepower", "crest", "火力系徽记", "A fierce crimson-red and radiant-gold circular firepower tree crest: a stylized golden cannon-star with three upward spear-like rays and warm ember arcs, enamel red center in an engraved bronze-gold medallion."),
    entry("tech_crest_survival", "crest", "生存系徽记", "A noble teal-aquamarine and antique-silver survival tree crest: a stylized layered shield-aegis framed by a golden laurel of small mechanical leaves, glowing turquoise gem at center."),
    entry("tech_crest_mobility", "crest", "机动系徽记", "A swift azure-blue and violet-gold mobility tree crest: a stylized swept-wing comet encircling a bright sapphire star, curving spacetime ribbons in polished silver and indigo enamel."),
    entry("tech_crest_alchemy", "crest", "炼金分支徽记", "A magnificent alchemist's crest: an ornate golden-and-glass round-bottom retort cradled by interlocking turquoise, magenta and amber rings, five tiny colored stars above the flask, a faceted white-gold crystal at its heart, dark lapis enamel medallion."),
]

# ---------------------------------------------------------------- 9 combat branches
branches = [
    ("tech_branch_lance", "光矛分支纹章", "A radiant golden-crimson celestial spearhead of light piercing a faceted ruby star, elegant swift diagonal blade emblem with fine gilded wings and a warm sunflare."),
    ("tech_branch_barrage", "弹幕分支纹章", "A fan-shaped volley of seven stylized glowing orange-gold shooting stars radiating from a central amber crystal breech, bright honey-gold arcs and jewel-blue accents."),
    ("tech_branch_swarm", "蜂群分支纹章", "A regal golden-amber queen-bee sigil fused with tiny faceted honeycomb gems and three miniature mechanical winged drones orbiting it, warm blue energy glows."),
    ("tech_branch_bulwark", "壁垒分支纹章", "Ary of layered turquoise-aquamarine energy shields: a bold rounded gilded shield with glowing concentric protective rings and a pearl cyan core, serene turquoise enamel."),
    ("tech_branch_ironwall", "铁壁分支纹章", "A dark steel-and-bronze fortress battlement crest shaped like an anvil and rampart, silver rivets, brushed gunmetal wings, small warm gold glow in the center."),
    ("tech_branch_drone_worker", "工蜂分支纹章", "A polished golden gear fused with a stylized mechanical bee and honeycomb hexagon at its center, emerald enamel and amber gold highlights, friendly precision-engine emblem."),
    ("tech_branch_sprint", "疾行分支纹章", "A swept turquoise-cyan wing of polished gilded metal cutting diagonally through a bright aqua comet swirl, small golden sparks and wind ribbons, swift aerodynamic emblem."),
    ("tech_branch_warp", "星跃分支纹章", "A luminous sapphire and violet starlight portal: concentric silver-gold astrolabe rings around a swirling deep blue starfield lens, a tiny bright comet leaping through."),
    ("tech_branch_reactor", "反应堆分支纹章", "A magenta-rose and electric-violet nova reactor heart: faceted circular core with three slender gilded gyroscopic rings and tiny hot pink sparks, powerful radiant emblem."),
]
items += [entry(k, "combat_branch", zh, s) for k, zh, s in branches]

# ---------------------------------------------------------------- 14 combat numeric themes
stats = [
    ("tech_stat_damage", "伤害强化", "A blazing faceted crimson-orange crystal spearpoint bursting with golden impact rays, engraved bronze-gold support setting, pure offense symbol."),
    ("tech_stat_fire_rate", "射速强化", "Three golden glowing bolts streaking rapidly in parallel diagonal with bright orange motion-trail chevrons and a small brass clockwork escapement, speed and rhythm emblem."),
    ("tech_stat_crit", "暴击强化", "A fiery red-gold jeweled targeting crosshair reticle with a brilliant four-point starburst at its precise center, polished gold and garnet."),
    ("tech_stat_range", "射程强化", "A slender golden arrow-orbit sweeping a long graceful arc toward three nested turquoise range rings, small hawk-feather silhouette in inlaid enamel."),
    ("tech_stat_armor_pen", "破甲强化", "A radiant gold-white armor-piercing lance shattering a translucent violet-blue crystal shield, sharp wedge facets and cold cyan sparks, crisp directional emblem."),
    ("tech_stat_shield_capacity", "护盾容量强化", "A robust turquoise crystal dome enclosed by thick concentric silver-and-gold shield bands, a bright aquamarine core like a miniature energy vault."),
    ("tech_stat_shield_recharge", "护盾充能强化", "A luminous teal circular arrow-like ring of light replenishing a faceted cyan droplet gem, elegant silver spiral rays spiraling inward."),
    ("tech_stat_armor_hp", "装甲耐久强化", "A gleaming gold-rimmed armored diamond-heart relic with layered silver-violet metal petals and a deep warm magenta jewel core, strong indestructible shape."),
    ("tech_stat_resist", "减伤强化", "A strong pointed steel-blue kite shield with bright silver and pale-gold beveled edging and one inset teal prism, an energy ripple deflecting off its glossy face."),
    ("tech_stat_drone", "无人机强化", "Three small elegant golden mechanical winged drone shapes flying in a tight triangular formation around a glowing amber crystal command node, fine silver wings."),
    ("tech_stat_pickup", "拾取范围强化", "A polished violet-gold horseshoe magnet drawn as an ornate ring pulling several tiny faceted luminous gems inward along curved turquoise spark trails."),
    ("tech_stat_speed", "移动速度强化", "A sleek gilded aerodynamic wing-boot motif suggested by a swept golden wing and bright turquoise wind-streaks with orange motion sparks, clearly swift."),
    ("tech_stat_warp", "曲速强化", "A folded-space tunnel emblem: concentric sapphire and violet lens rings around a bright cyan pulsar streak, polished silver-gold gyroscope accents."),
    ("tech_stat_energy", "能量效率强化", "A tall faceted emerald-teal crystal battery core cradled by two slim golden efficiency arcs and a small stylized amber spark, clean luminous green jewel."),
]
items += [entry(k, "combat_stat", zh, s) for k, zh, s in stats]

# ---------------------------------------------------------------- 7 alchemy ordinary themes + 7 alchemy key skills
alch = [
    ("tech_alch_precision", "普通·精密测算", "A precision golden astrolabe compass and tiny brass calipers surrounding a turquoise mathematical star polygon made of light, tidy luminous lines, alchemy calculation emblem."),
    ("tech_alch_link", "普通·连锁共鸣", "A small constellation of five luminous cyan-and-gold nodes linked by bright turquoise energy bridges in a clean network pattern, polished gold nodes."),
    ("tech_alch_resonance", "普通·同调铭刻", "A slender ornate golden tuning fork with a faceted aquamarine crystal between its prongs, concentric glowing teal sound rings radiating outward."),
    ("tech_alch_catalyst", "普通·触媒亲和", "A pearlescent amber-and-mint catalytic crystal cube hovering inside three fine gilded rings, gentle multicolored sparkles like a reaction accelerator."),
    ("tech_alch_quality", "普通·品质提纯", "A crystal lotus-shaped alchemical ampoule with glowing layered golden elixir rising into a pure white star at its heart, delicate gilded petals and tiny bubbles."),
    ("tech_alch_traits", "普通·特性解析", "A brilliant prismatic hexagonal gemstone divided into three colored facets violet-teal-amber, each holding a simple stylized spark symbol, fine golden settings."),
    ("tech_alch_automation", "普通·自动化工序", "An elegant miniature self-running brass-lead retort engine with two interlocking golden gears, looping turquoise arrow-like energy ribbons and a glowing green elixir drop."),
    # seven key talents
    ("tech_key_element_tuning", "关键·元素调律", "A sacred ornate tuning crystal wheel divided into five luminous elemental colored segments ice-blue wind-green lightning-violet fire-crimson light-gold revolving around a central gilded tuning spire, radiant and powerful key talent emblem."),
    ("tech_key_starlink_form", "关键·星结赋形", "A celestial linked-star lotus sigil: six bright faceted star nodes joined by solid gold filaments forming a glowing crystalline flower, turquoise-and-gold radiance, advanced key talent emblem."),
    ("tech_key_extra_slot", "关键·追加投入", "A luxurious nested open violet-gold prism core revealing an inner extra chamber with a floating luminous green crystal, four tiny gold orbit brackets like added slots, top-tier alchemy key emblem."),
    ("tech_key_tetragon_heart", "关键·四相心裁", "An imperial four-petaled crystal heart with four distinct jeweled blades amber-crimson-cyan-violet radiating around a pure golden core, ornate sculptural gold petals."),
    ("tech_key_deep_fusion", "关键·深融定律", "Two magnificent rings of fire-gold and deep-blue starlight braided seamlessly into one radiant white-gold singularity, flanked by tiny prismatic crystal motes, supreme fusion key emblem."),
    ("tech_key_auto_atelier", "关键·自动调合", "A majestic gilded clockwork alembic retort: bright gears integrated into a transparent glass distillation vessel filled with swirling turquoise-gold dew, a self-turning emerald balance wheel, luxury automation emblem."),
    ("tech_key_directional_calibration", "关键·定向校准", "A precise prism splitter with a large luminous clear crystal in ornate gold-blue calipers, one brilliant white ray resolved into exactly four disciplined colored rays in parallel, fine micrometer wheels."),
]
for k, zh, subject in alch:
    items.append(entry(k, "alchemy_key" if k.startswith("tech_key_") else "alchemy_theme", zh, subject))

# ---------------------------------------------------------------- v2 expansion: 1 core crest + 2 branches + 9 crowns + 8 infinite apex
items += [
    entry("tech_crest_core_engine", "crest", "枢机系徽记", "A radiant azure-sapphire and astral-gold circular core-engine crest: an ornate brass astrolabe gyroscope orbiting a blazing miniature Dyson star reactor core, twin swept aerodynamic wings framing the lower arc, deep indigo enamel."),
    entry("tech_branch_aegis_sky", "combat_branch", "天穹分支纹章", "A noble emerald-gold engineering command spire crest: a glowing golden orbital beacon tower projecting a hexagonal protective energy dome halo above two tiny sleek mechanical construction drones, luminous turquoise-emerald enamel."),
    entry("tech_branch_skyrider", "combat_branch", "巡天分支纹章", "A dynamic supersonic twin-wing crest of polished silver and electric cyan-gold metal slicing upward through crackling sky-blue storm arcs and golden Mach shockwave rings, fierce aerodynamic momentum emblem."),
    entry("tech_crown_corona", "crown", "冠冕·日冕裁决", "An imperial solar-judgment capstone medallion: a blazing miniature white-gold sun erupting with a piercing crimson-gold coronal beam through ornate winged solar-crown rings, dramatic glowing ember flares."),
    entry("tech_crown_barrage_flood", "crown", "冠冕·弹幕洪流", "A dazzling four-turret storm capstone medallion: four symmetrical gilded micro-cannons arranged in a radiant fan unleashing an overwhelming deluge of golden-orange and electric-blue starlight projectiles, intense firepower crest."),
    entry("tech_crown_swarm_calamity", "crown", "冠冕·蜂群天灾", "An apocalyptic imperial swarm capstone medallion: a crowned golden cybernetic queen-hornet sigil splitting into a swirling vortex of dozens of luminous amber-and-cyan phantom star-fighters in fractal formation."),
    entry("tech_crown_immortal_dome", "crown", "冠冕·不灭星穹", "A supreme arcane-energy dome capstone medallion: a crystal celestial hemisphere woven from interlocking cyan shield hexagons and molten magenta-gold core-energy veins, glowing indestructible starlight vault."),
    entry("tech_crown_war_god", "crown", "冠冕·不屈战神", "A titanic crimson-steel juggernaut capstone medallion: an ancient gilded war-titan breastplate crest blazing with an unstoppable molten ruby heart and radiating jagged golden-violet counter-shock lightning spikes."),
    entry("tech_crown_deus_machina", "crown", "冠冕·机械降神", "A majestic clockwork-deity capstone medallion: an ornate golden celestial halo of interlocking precision gears radiating twelve converging emerald-cyan point-defense laser beams from orbiting miniature engineering drones."),
    entry("tech_crown_supersonic", "crown", "冠冕·超音速风暴", "A breathtaking Mach-storm capstone medallion: a sleek silver-gold delta starfighter silhouette breaking through twin glowing cyan sonic-boom cones trailing crackling golden-blue thunderbolts."),
    entry("tech_crown_star_navigator", "crown", "冠冕·星海领航员", "A cosmic grand-navigator capstone medallion: a luminous black-hole accretion disk and blue supergiant star balanced inside an imperial golden armillary sphere with gleaming sapphire warp compass needles."),
    entry("tech_crown_dyson_core", "crown", "冠冕·戴森量子炉心", "A breathtaking Dyson-sphere heart capstone medallion: a miniature golden geodesic Dyson lattice encasing a blinding white-gold star, beaming concentric quantum energy filaments outward into a royal violet-gold ring."),
    entry("tech_inf_firepower", "infinite", "巅峰∞·超维火控增幅", "A transcendent infinity-tier firepower medallion: a glowing golden infinity loop intertwined with a blazing crimson-white hyper-dimensional cannon prism and radiating artillery crosshairs, prismatic gold halo."),
    entry("tech_inf_fleet", "infinite", "巅峰∞·无尽舰队统御", "A transcendent infinity-tier fleet medallion: an endless spiral galaxy arm composed of gleaming golden-cyan miniature starships orbiting a glowing prismatic infinity command emblem."),
    entry("tech_inf_shield", "infinite", "巅峰∞·行星级护盾矩阵", "A transcendent infinity-tier shield medallion: a radiant aquamarine planetary globe wrapped in layered hexagonal crystal energy shields and crowned with a luminous silver-gold infinity ring."),
    entry("tech_inf_titan", "infinite", "巅峰∞·泰坦合金结构", "A transcendent infinity-tier armor medallion: a monumental faceted titanium-gold fortress monolith reinforced by glowing bronze lattice ribs and an eternal glowing golden infinity seal at its heart."),
    entry("tech_inf_reactor", "infinite", "巅峰∞·人造恒星炉心", "A transcendent infinity-tier reactor medallion: an artificial miniature blue-white star suspended inside triple golden magnetic containment rings encircled by a blazing magenta-gold infinity aura."),
    entry("tech_inf_warp", "infinite", "巅峰∞·超光速曲率调谐", "A transcendent infinity-tier warp medallion: an infinite tunnel of nested sapphire and violet spacetime lenses stretching toward a blazing cyan star-point framed by a gleaming golden infinity ribbon."),
    entry("tech_inf_drone_swarm", "infinite", "巅峰·冯·诺依曼工蜂群", "A transcendent golden-emerald industrial medallion: a geometric honeycomb matrix of sleek gilded construction drones multiplying outward in crisp harmonic symmetry with bright turquoise laser welding sparks."),
    entry("tech_inf_alchemy", "infinite", "巅峰∞·贤者之石提纯", "A transcendent infinity-tier philosopher's-stone medallion: a flawless radiant crimson-gold multifaceted crystal philosopher's stone levitating above an ornate golden infinity alembic with five-element starlight motes."),
]

assert len(items) == 61, len(items)
assert len({i["key"] for i in items}) == 61
manifest = {
    "schema": 1, "purpose": "talent_technology_icon_library", "model_requested": "seedream5-5",
    "model_id": "doubao-seedream-5-5-261028", "size": "1K", "output_format": "png", "watermark": False, "optimize": False,
    "count": len(items), "items": items,
    "assignment_rules": {
        "tree_crest": "Each combat tree header / first four common rows uses its crest; alchemy header uses alchemy crest.",
        "combat_branch": "Rows 5,10,15,20,25 branch-specific keys and numeric nodes bind to the nine branch emblems by branch name.",
        "combat_stat": "Other numeric rows bind by effect keyword to damage, fire_rate, crit, range, armor_pen, shield_capacity, shield_recharge, armor_hp, resist, drone, pickup, speed, warp or energy.",
        "alchemy_theme": "Alchemy ordinary nodes bind by theme: precision(TS01/TS05/TS06), link(TS02), resonance(TS03), catalyst(TS04), quality(TA01/TA03/TW04/TW05), traits(TA02/TA05/TA06), automation(TW01/TW02/TW03).",
        "alchemy_key": "Each of the seven alchemy key talents uses its dedicated tech_key_* illustration."
    }
}
OUT.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
print("wrote", len(items), "tech illustrations to", OUT)
from collections import Counter
print(dict(Counter(i["group"] for i in items)))
