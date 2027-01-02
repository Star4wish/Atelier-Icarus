"""Bind the v2 143-node talent roster to the 61-icon Seedream 5.5 tech art library.

Outputs assets/talent-icon-assignment.json and src/Atelier-Icarus/TalentArtBindings.Generated.cs.
Node ids are canonical C# ids: combat.fire.* / CK-fire-*, combat.survival.* / CK-survival-*,
combat.mobility.* / CK-mobility-* and the alchemy TS/TA/TW/TK/TAK/TWK/INF-A1 nodes.
This is art binding data; it does not claim the talent UI is wired.
"""
from pathlib import Path
from collections import Counter
import json

ROOT = Path(__file__).resolve().parent.parent
TECH_MANIFEST = ROOT / "assets" / "seedream-tech-manifest.json"
OUT_JSON = ROOT / "assets" / "talent-icon-assignment.json"
OUT_CS = ROOT / "src" / "Atelier-Icarus" / "TalentArtBindings.Generated.cs"

# (node_id, tree, row, branch, kind, name_zh, effect, icon_key)
ROSTER = [
    ('combat.fire.r01.common', 'fire', 1, '', 'normal', '火控校准', '机甲全武器伤害 +10%/级，且同步提升原版全局 kinetic/energy/blast/magneticDamageScale +10%/级（全星球防御塔共享）。', 'tech_stat_damage'),
    ('combat.fire.r02.common', 'fire', 2, '', 'normal', '能量压缩', '全武器能耗 -10%/级（3级 -30%，可与分支节能叠加，受全局 75% 减免上限约束）。', 'tech_stat_energy'),
    ('combat.fire.r03.common', 'fire', 3, '', 'normal', '广域火控', '全武器射速 +8%/级、射程 +10%/级（3级 +24% 射速、+30% 射程）。', 'tech_stat_fire_rate'),
    ('CK-fire-4-0', 'fire', 4, '', 'key', '极限射频', '【主动 Alt+1】开启后 10 秒内主/副炮射速 ×2.0，期间每次击杀延长持续时间 0.5 秒（最多续杯至 25 秒），CD 40 秒。', 'tech_crest_firepower'),
    ('combat.fire.r05.c0', 'fire', 5, '光矛', 'normal', '聚焦透镜', '主炮激光伤害 +18%/级（3级 +54%）。', 'tech_stat_damage'),
    ('combat.fire.r05.c1', 'fire', 5, '弹幕', 'normal', '高速弹链', '副炮射速 +15%/级（3级 +45%）。', 'tech_stat_fire_rate'),
    ('combat.fire.r05.c2', 'fire', 5, '蜂群', 'normal', '协同火控', '战斗无人机与太空战舰伤害 +18%/级（3级 +54%）。', 'tech_stat_drone'),
    ('combat.fire.r06.c0', 'fire', 6, '光矛', 'normal', '准直光路', '主炮地表射程 +2.5m/级、太空射程 +120m/级（3级地表 +7.5m / 太空 +360m）。', 'tech_stat_range'),
    ('combat.fire.r06.c1', 'fire', 6, '弹幕', 'normal', '扩膛弹道', '副炮射程 +15%/级（3级 +45%）。', 'tech_stat_range'),
    ('combat.fire.r06.c2', 'fire', 6, '蜂群', 'normal', '蜂群疾射', '战斗无人机与太空战舰攻速 +18%/级（3级 +54%）。', 'tech_stat_drone'),
    ('combat.fire.r07.c0', 'fire', 7, '光矛', 'normal', '蓄能电容', '主炮能量容量 +30%/级、充能速度 +20%/级。', 'tech_stat_energy'),
    ('combat.fire.r07.c1', 'fire', 7, '弹幕', 'normal', '高爆弹芯', '副炮伤害 +15%/级（3级 +45%）。', 'tech_stat_damage'),
    ('combat.fire.r07.c2', 'fire', 7, '蜂群', 'normal', '强化机身', '战斗无人机与太空战舰耐久 +22%/级（3级 +66%）。', 'tech_stat_drone'),
    ('CK-fire-8-0', 'fire', 8, '光矛', 'key', '棱镜折射', '主炮激光命中目标时，自动从受击点向周围 18m 内最多 3 名额外敌人折射次级光束，造成 65% 伤害。', 'tech_branch_lance'),
    ('CK-fire-8-1', 'fire', 8, '弹幕', 'key', '双联齐射', '副炮单轮枪口齐射弹丸数 MuzzleCount +1（写回原生字段真实多发齐射），且每射出 8 轮自动免费附赠 1 枚高爆追踪导弹。', 'tech_branch_barrage'),
    ('CK-fire-8-2', 'fire', 8, '蜂群', 'key', '航母编队', '机甲地面/太空编队上限各 +3，战场分析基站地面/太空端口各 +4，战机索敌半径 +50%。', 'tech_branch_swarm'),
    ('combat.fire.r09.c0', 'fire', 9, '光矛', 'normal', '恒星暴击', '主炮暴击率 +8%/级（3级 +24%，2.0× 暴击伤害，全局暴击上限 60%）。', 'tech_stat_crit'),
    ('combat.fire.r09.c1', 'fire', 9, '弹幕', 'normal', '穿甲钨芯', '副炮无视目标护甲 15%/级（3级 45%）。', 'tech_stat_armor_pen'),
    ('combat.fire.r09.c2', 'fire', 9, '蜂群', 'normal', '跃迁推进', '战斗无人机与太空战舰飞行速度 +20%/级。', 'tech_stat_speed'),
    ('combat.fire.r10.c0', 'fire', 10, '光矛', 'normal', '高频脉冲', '主炮攻击间隔 -10%/级（3级 -30%）。', 'tech_stat_fire_rate'),
    ('combat.fire.r10.c1', 'fire', 10, '弹幕', 'normal', '节能线圈', '副炮能耗 -12%/级（3级 -36%）。', 'tech_stat_energy'),
    ('combat.fire.r10.c2', 'fire', 10, '蜂群', 'normal', '急速整备', '战机补充速度 +25%/级、出击能耗 -12%/级。', 'tech_stat_drone'),
    ('combat.fire.r11.c0', 'fire', 11, '光矛', 'normal', '破盾光谱', '主炮对护盾与重装甲目标伤害 +20%/级（3级 +60%）。', 'tech_stat_armor_pen'),
    ('combat.fire.r11.c1', 'fire', 11, '弹幕', 'normal', '爆破扩张', '副炮爆炸与溅射范围 +18%/级（3级 +54%）。', 'tech_stat_range'),
    ('combat.fire.r11.c2', 'fire', 11, '蜂群', 'normal', '集群扩容', '地面与太空编队上限各 +1/级（3级再各 +3 支舰队）。', 'tech_stat_drone'),
    ('CK-fire-12-0', 'fire', 12, '光矛', 'key', '焦热熔穿', '【专精锁定】主炮持续照射同一目标每发叠加 1 层「熔毁」（承受主炮伤害 +12%/层，最高 15 层 = +180%）；攻击黑雾基地根部与太空巢穴核心直接视作满层。', 'tech_branch_lance'),
    ('CK-fire-12-1', 'fire', 12, '弹幕', 'key', '交响弹链', '【专精锁定】副炮持续自动开火每秒叠 1 层「枪管预热」（射速 +10%/层，最高 10 层 = +100%）；且对生命低于 35% 的目标必定暴击（1.75× 斩杀清群）。', 'tech_branch_barrage'),
    ('CK-fire-12-2', 'fire', 12, '蜂群', 'key', '蜂群女皇', '【专精锁定】地面/太空编队上限再 +4（最高 8~12 支满编舰队）；每支激活中的编队为机甲提供 +8% 全伤与 +4% 减伤；受重击时战机自动拦截分摊 50% 伤害并触发脉冲反击。', 'tech_branch_swarm'),
    ('combat.fire.r13.c0', 'fire', 13, '光矛', 'normal', '熔毁增幅', '「熔毁」每层易伤额外 +4%/级、上限 +3 层/级。', 'tech_stat_damage'),
    ('combat.fire.r13.c1', 'fire', 13, '弹幕', 'normal', '炽热压制', '「枪管预热」上限 +3 层/级，斩杀必暴生命线 +5%/级。', 'tech_stat_fire_rate'),
    ('combat.fire.r13.c2', 'fire', 13, '蜂群', 'normal', '神经共振', '每支编队额外提供 +3% 机甲全伤/级，战机拦截减伤 +8%/级。', 'tech_stat_drone'),
    ('combat.fire.r14.c0', 'fire', 14, '光矛', 'normal', '终焉校准', '对精英、黑雾基地与太空巢穴核心伤害 +25%/级（3级 +75%）。', 'tech_stat_damage'),
    ('combat.fire.r14.c1', 'fire', 14, '弹幕', 'normal', '弹幕暴击', '副炮暴击率 +8%/级、暴击伤害 +25%/级。', 'tech_stat_crit'),
    ('combat.fire.r14.c2', 'fire', 14, '蜂群', 'normal', '自爆装药', '幻影/阵亡战机自爆范围 +25%/级、伤害 +80%/级。', 'tech_stat_drone'),
    ('CK-fire-15-0', 'fire', 15, '光矛', 'key', '日冕裁决', '【终极冠冕】主炮每累计命中 12 次（或主动按键立即触发），下一发自动升格为「日冕裁决炮」：消耗 12% 当前核心能量，轰击目标及半径 25m 全场造成 15× 主炮伤害（对基地/巢穴核心额外 ×2）并留下 6 秒日珥灼烧区。', 'tech_crown_corona'),
    ('CK-fire-15-1', 'fire', 15, '弹幕', 'key', '弹幕洪流', '【终极冠冕】除主炮外其余 4 个装备槽均可装副炮！每装 1 门副炮，全副炮额外获得 +20% 射速、+1 齐射弹丸数与 -12% 单发能耗（4 门副炮倾泻金属风暴）。', 'tech_crown_barrage_flood'),
    ('CK-fire-15-2', 'fire', 15, '蜂群', 'key', '蜂群天灾', '【终极冠冕】舰队全属性 ×1.6；机甲或舰队每次击杀有 25% 概率（精英/Boss 100%）就地裂变复制 1 架不消耗库存的「幻影战机」助战 30 秒（上限 36 架），超时或阵亡时向敌人发起 500% 伤害神风自爆！', 'tech_crown_swarm_calamity'),
    ('combat.fire.inf.c0', 'fire', 16, '光矛', 'infinite', '超维火控增幅', '【无限巅峰 · 1点/级】机甲全武器伤害 +20%/级，且原版全局 kinetic/energy/blast/magneticDamageScale 同步 +20%/级（全星球导弹塔/激光塔/等离子炮同步无限变强）。', 'tech_inf_firepower'),
    ('combat.fire.inf.c2', 'fire', 16, '蜂群', 'infinite', '无尽舰队统御', '【无限巅峰 · 1点/级】战斗无人机与太空战舰伤害 +25%/级、耐久 +15%/级（直接写回 history.combatDrone/Ship*）。', 'tech_inf_fleet'),
    ('combat.survival.r01.common', 'survival', 1, '', 'normal', '钛晶蒙皮', '机甲基础 HP +35,000/级，且原版全局 globalHpEnhancement +6%/级（建筑/防御塔/战机共享）。', 'tech_stat_armor_hp'),
    ('combat.survival.r02.common', 'survival', 2, '', 'normal', '偏导电容', '护盾容量 +250MJ/级 且 +15%/级，护盾充能速度 +15%/级（同时激活 energyShieldUnlocked）。', 'tech_stat_shield_capacity'),
    ('combat.survival.r03.common', 'survival', 3, '', 'normal', '损管与引力网', '全伤害减免 +4%/级，基础自动拾取半径 +8m/级（全流派共通舒适度保底）。', 'tech_stat_resist'),
    ('CK-survival-4-0', 'survival', 4, '', 'key', '应急相位盾', '解锁能量护盾与护盾爆发（energyShieldBurstUnlocked）；破盾瞬间释放电磁震荡波击退周围敌群，立刻回充 30% 护盾并无敌 1.5 秒（CD 25 秒）。', 'tech_crest_survival'),
    ('combat.survival.r05.c0', 'survival', 5, '壁垒', 'normal', '高能盾体', '护盾容量 +30%/级（3级 +90%）。', 'tech_stat_shield_capacity'),
    ('combat.survival.r05.c1', 'survival', 5, '铁壁', 'normal', '重装装甲板', '机甲最大生命值 +25%/级（3级 +75%）。', 'tech_stat_armor_hp'),
    ('combat.survival.r05.c2', 'survival', 5, '天穹', 'normal', '战地抢修', '建设无人机维修速度 +40%/级、维修能耗 -15%/级。', 'tech_stat_drone'),
    ('combat.survival.r06.c0', 'survival', 6, '壁垒', 'normal', '广域力场', '护盾半径 +3m/级（平加基础半径，3级 +9m，告别乘0 Bug）。', 'tech_stat_shield_capacity'),
    ('combat.survival.r06.c1', 'survival', 6, '铁壁', 'normal', '复合防弹层', '受到的最终伤害 -6%/级（静态减伤全局上限 60%）。', 'tech_stat_resist'),
    ('combat.survival.r06.c2', 'survival', 6, '天穹', 'normal', '引力牵引', '自动拾取半径额外 +15m/级（3级 +45m）。', 'tech_stat_pickup'),
    ('combat.survival.r07.c0', 'survival', 7, '壁垒', 'normal', '抗性偏导', '护盾吸收率 +5%/级（全局吸收率上限 95%）。', 'tech_stat_shield_capacity'),
    ('combat.survival.r07.c1', 'survival', 7, '铁壁', 'normal', '纳米再生', '脱战每秒回复 2% 最大生命/级，脱战触发延迟 -20%/级。', 'tech_stat_armor_hp'),
    ('combat.survival.r07.c2', 'survival', 7, '天穹', 'normal', '炮塔协同', '80m「机械神教光环」内己方防御塔伤害 +15%/级（3级 +45%）。', 'tech_stat_damage'),
    ('CK-survival-8-0', 'survival', 8, '壁垒', 'key', '护盾棱镜', '护盾吸收率 +12%；护盾吸收伤害所耗能量的 35% 逆向转化为核心能量，并按近期吸收量最高赋予机甲 +40% 武器增伤。', 'tech_branch_bulwark'),
    ('CK-survival-8-1', 'survival', 8, '铁壁', 'key', '活性纳米躯体', '脱战回血 4%/s；战斗中击杀回复 2% 生命、命中精英/Boss 回复 0.5% 生命，满血溢出治疗自动转为最高 30% 临时过量装甲。', 'tech_branch_ironwall'),
    ('CK-survival-8-2', 'survival', 8, '天穹', 'key', '引力回收场', '60m 全地形瞬吸；建设无人机维修速度与能效 ×3，周围被毁建筑免标记瞬间自动重建。', 'tech_branch_aegis_sky'),
    ('combat.survival.r09.c0', 'survival', 9, '壁垒', 'normal', '极速回充', '护盾充能速度 +25%/级、破盾恢复冷却延迟 -25%/级。', 'tech_stat_shield_recharge'),
    ('combat.survival.r09.c1', 'survival', 9, '铁壁', 'normal', '危境韧性', '生命低于 50% 时额外获得 +8% 减伤/级（低血总减伤上限 75%）。', 'tech_stat_resist'),
    ('combat.survival.r09.c2', 'survival', 9, '天穹', 'normal', '阵地护盾', '光环内行星护盾与己方建筑耐久回复速度 +35%/级。', 'tech_stat_shield_recharge'),
    ('combat.survival.r10.c0', 'survival', 10, '壁垒', 'normal', '折能折射', '护盾吸收转核心能量比例额外 +8%/级（3级总计可达 59%）。', 'tech_stat_energy'),
    ('combat.survival.r10.c1', 'survival', 10, '铁壁', 'normal', '吸血模块', '击杀敌方单位额外回复 1.5% 最大生命/级。', 'tech_stat_armor_hp'),
    ('combat.survival.r10.c2', 'survival', 10, '天穹', 'normal', '自动重建', '自动标记重建速度 +50%/级。', 'tech_stat_drone'),
    ('combat.survival.r11.c0', 'survival', 11, '壁垒', 'normal', '盾能反震', '护盾吸收的伤害按 20%/级 反弹给攻击者（3级 60%）。', 'tech_stat_resist'),
    ('combat.survival.r11.c1', 'survival', 11, '铁壁', 'normal', '荆棘电弧', '受击时触发的周围电弧反伤 +40%/级。', 'tech_stat_resist'),
    ('combat.survival.r11.c2', 'survival', 11, '天穹', 'normal', '工程超频', '光环内制造台、熔炉、炼金工坊工作速度 +10%/级（3级 +30%）。', 'tech_stat_energy'),
    ('CK-survival-12-0', 'survival', 12, '壁垒', 'key', '新星过载盾', '【专精锁定】护盾容量 ×1.6；联动原版护盾爆发——每累计吸收 25% 护盾上限（或满盾每 8 秒）自动向周围 25m 释放「电磁护盾新星」，造成当前护盾总容量 15% 的能量伤害。', 'tech_branch_bulwark'),
    ('CK-survival-12-1', 'survival', 12, '铁壁', 'key', '泰坦反震装甲', '【专精锁定】取消原版扣移速惩罚！生命 ×1.6 且免疫击退；每次受击叠 1 层「重装战意」（+2% 减伤与 +6% 武器伤，最高 10 层），并向 20m 迸发「最大生命 8% + 减免伤害 300%」的荆棘磁暴。', 'tech_branch_ironwall'),
    ('CK-survival-12-2', 'survival', 12, '天穹', 'key', '万机统御力场', '【专精锁定】建设无人机 +25 架；展开 80m「机械神教光环」——光环内所有己方防御塔射速 +50%、建筑耐久回复 ×3、制造台/熔炉/炼金工坊速度 +25%。', 'tech_branch_aegis_sky'),
    ('combat.survival.r13.c0', 'survival', 13, '壁垒', 'normal', '新星增幅', '护盾新星半径 +5m/级，伤害系数额外 +6%/级（3级总计 33% 盾容AOE）。', 'tech_stat_shield_capacity'),
    ('combat.survival.r13.c1', 'survival', 13, '铁壁', 'normal', '狂怒叠层', '「重装战意」上限 +3 层/级、持续时间 +2s/级。', 'tech_stat_resist'),
    ('combat.survival.r13.c2', 'survival', 13, '天穹', 'normal', '激光阵列', '空闲建设无人机点防激光伤害 +30%/级、射程 +8m/级。', 'tech_stat_drone'),
    ('combat.survival.r14.c0', 'survival', 14, '壁垒', 'normal', '稳态穹顶', '护盾存在时全武器伤害 +12%/级（3级 +36%）且免疫敌方暴击。', 'tech_stat_shield_capacity'),
    ('combat.survival.r14.c1', 'survival', 14, '铁壁', 'normal', '巨神躯体', '全局耐久 +10%/级、机甲 HP +20%/级。', 'tech_stat_armor_hp'),
    ('combat.survival.r14.c2', 'survival', 14, '天穹', 'normal', '弹药补给网', '光环内炮塔免耗弹概率 +10%/级、黑雾掉落双倍增殖概率 +8%/级。', 'tech_stat_pickup'),
    ('CK-survival-15-0', 'survival', 15, '壁垒', 'key', '不灭星穹', '【终极冠冕】魔力护盾机制——吸收率锁定 95% 且无破盾恢复冷却；护盾耗尽时溢出伤害直接由「机甲核心能量」1:1 等比代扣（只要燃料/戴森球不断电，护盾永不击穿！）。主动按键可引爆 50% 护盾释放全屏电磁坍缩。', 'tech_crown_immortal_dome'),
    ('CK-survival-15-1', 'survival', 15, '铁壁', 'key', '不屈战神', '【终极冠冕】机甲每拥有 100,000 最大生命值，全武器与反震伤害额外 +8%（配合无限血量天赋越肉输出越爆炸）；致死时进入 5 秒「不灭狂怒」（锁血不死、开火零能耗、击杀回满 50% 血，CD 90s）。', 'tech_crown_war_god'),
    ('CK-survival-15-2', 'survival', 15, '天穹', 'key', '机械降神', '【终极冠冕】200m 引力拾取（黑雾掉落 20% 概率双倍增殖）；最多 128 架空闲建设无人机合批挂载 8–12 道高能点防激光，伤害按实际空闲架数全额叠加（零卡顿）；光环内炮塔 35% 免耗弹。', 'tech_crown_deus_machina'),
    ('combat.survival.inf.c0', 'survival', 16, '壁垒', 'infinite', '行星级护盾矩阵', '【无限巅峰 · 1点/级】机甲护盾容量 +800 MJ/级、护盾充能速度 +15%/级。', 'tech_inf_shield'),
    ('combat.survival.inf.c2', 'survival', 16, '天穹', 'infinite', '泰坦合金结构', '【无限巅峰 · 1点/级】机甲基础 HP +30,000/级，且全局 globalHpEnhancement +5%/级（机甲、全星球建筑、防御塔、战机同步无限成长）。', 'tech_inf_titan'),
    ('combat.mobility.r01.common', 'mobility', 1, '', 'normal', '机械骨骼与推进', '步行速度 +2.0m/s/级（3级 +6m/s，告别赶路腰斩），低空飞行与太空航行速度 +18%/级。', 'tech_stat_speed'),
    ('combat.mobility.r02.common', 'mobility', 2, '', 'normal', '通讯工程阵列', '建设无人机 +4 架/级、无人机飞速 +6m/s/级、单次出舱连建数 +1/级（3级 +12架、+18m/s、+3连建）。', 'tech_stat_drone'),
    ('combat.mobility.r03.common', 'mobility', 3, '', 'normal', '能量回路基础', '核心能量上限 +400MJ/级、燃烧室发电功率 +400k/级、移动能耗 -12%/级。', 'tech_stat_energy'),
    ('CK-mobility-4-0', 'mobility', 4, '', 'key', '矢量推进超频', '常驻步行 +4m/s、太空转向与制动推力 ×2.0；【主动 Alt+2】开启 12 秒内移动/飞行/建造零能耗，移速与建设无人机飞速 ×1.6（CD 35s）。', 'tech_crest_core_engine'),
    ('combat.mobility.r05.c0', 'mobility', 5, '巡天', 'normal', '矢量伺服', '步行速度 +18%/级、加减速与转向响应 +30%/级。', 'tech_stat_speed'),
    ('combat.mobility.r05.c1', 'mobility', 5, '星跃', 'normal', '曲率线圈', '最大曲速速度 +25%/级（3级 +75%）。', 'tech_stat_warp'),
    ('combat.mobility.r05.c2', 'mobility', 5, '反应堆', 'normal', '核心扩容', '核心能量上限 +35%/级（3级 +105%）。', 'tech_stat_energy'),
    ('combat.mobility.r06.c0', 'mobility', 6, '巡天', 'normal', '气动翼面', '低空飞行速度 +22%/级、飞行能耗 -15%/级。', 'tech_stat_speed'),
    ('combat.mobility.r06.c1', 'mobility', 6, '星跃', 'normal', '曲率稳流', '曲速维持功率 -18%/级（3级 -54%）。', 'tech_stat_warp'),
    ('combat.mobility.r06.c2', 'mobility', 6, '反应堆', 'normal', '聚变增压', '燃烧室发电功率 +35%/级（3级 +105%）。', 'tech_stat_energy'),
    ('combat.mobility.r07.c0', 'mobility', 7, '巡天', 'normal', '动能陀螺', '移动与飞行期间全武器射速 +8%/级。', 'tech_stat_fire_rate'),
    ('combat.mobility.r07.c1', 'mobility', 7, '星跃', 'normal', '跃迁点火', '曲速启动能耗 -20%/级、太空推进加速度 +30%/级。', 'tech_stat_warp'),
    ('combat.mobility.r07.c2', 'mobility', 7, '反应堆', 'normal', '燃料精炼', '燃料棒热值与续航效率 +20%/级（3级 +60%）。', 'tech_stat_energy'),
    ('CK-mobility-8-0', 'mobility', 8, '巡天', 'key', '动量火控陀螺', '移动与飞行中实时速度每达 5m/s，全武器射速与射程 +6%（最高 +60%）。', 'tech_branch_skyrider'),
    ('CK-mobility-8-1', 'mobility', 8, '星跃', 'key', '曲率滑流', '曲速能耗 -50%；太空航行或曲速飞行期间，核心能量与护盾每秒自动逆向回充 15%。', 'tech_branch_warp'),
    ('CK-mobility-8-2', 'mobility', 8, '反应堆', 'key', '超临界燃烧室', '核心容量 +1.5GJ 且 ×1.5，燃烧室功率 ×2.5，燃料热值利用率 +50%，己方电网无线充电功率 ×5。', 'tech_branch_reactor'),
    ('combat.mobility.r09.c0', 'mobility', 9, '巡天', 'normal', '气流偏转', '高速移动与飞行时获得 +6% 减伤/级（3级 +18%）。', 'tech_stat_resist'),
    ('combat.mobility.r09.c1', 'mobility', 9, '星跃', 'normal', '星际航道', '太空航行极速 +25%/级（3级 +75%）。', 'tech_stat_warp'),
    ('combat.mobility.r09.c2', 'mobility', 9, '反应堆', 'normal', '杀戮充能', '击杀敌人回复 2.5% 核心能量/级（3级 7.5%）。', 'tech_stat_energy'),
    ('combat.mobility.r10.c0', 'mobility', 10, '巡天', 'normal', '疾风狙击', '移动与飞行中全武器射程 +12%/级、暴击伤害 +25%/级。', 'tech_stat_range'),
    ('combat.mobility.r10.c1', 'mobility', 10, '星跃', 'normal', '滑流回充', '太空航行/曲速回充效率额外 +5%/s/级。', 'tech_stat_energy'),
    ('combat.mobility.r10.c2', 'mobility', 10, '反应堆', 'normal', '危机涌流', '核心能量低于 50% 时，发电与回复速度 +45%/级。', 'tech_stat_energy'),
    ('combat.mobility.r11.c0', 'mobility', 11, '巡天', 'normal', '能量滑翔', '悬停/巡航能耗 -18%/级、核心自然回能 +25%/级。', 'tech_stat_energy'),
    ('combat.mobility.r11.c1', 'mobility', 11, '星跃', 'normal', '轨道冲击', '轨道空降着陆冲击波范围 +12m/级、伤害 +40%/级。', 'tech_stat_damage'),
    ('combat.mobility.r11.c2', 'mobility', 11, '反应堆', 'normal', '高效供能', '武器开火与护盾充能能耗 -12%/级（3级 -36%）。', 'tech_stat_energy'),
    ('CK-mobility-12-0', 'mobility', 12, '巡天', 'key', '苍穹游骑兵', '【专精锁定】步行与飞速 ×1.45；移动/飞行时获得 35% 动能偏转减伤，并将实时移速/航速按比例直接转化为最高 +45% 全武器暴击率（2.0× 暴击伤害）。', 'tech_branch_skyrider'),
    ('CK-mobility-12-1', 'mobility', 12, '星跃', 'key', '轨道空降打击', '【专精锁定】航速 ×1.8、曲速 ×2.2；脱离曲速或突入行星大气层着陆时激起大范围引力震荡波，并获 45 秒「轨道降临」超载：全伤害 ×1.8、护盾容量 ×1.8、无人机出舱速度 ×3！', 'tech_branch_warp'),
    ('CK-mobility-12-2', 'mobility', 12, '反应堆', 'key', '质能倾泻回路', '【专精锁定】护盾充能耗 -60%；武器每次开火额外抽取 0.15% 当前核心能量注入弹体，每抽取 10MJ 使该发最终伤害提高 +25%（配合无限炉心堆到数十 GJ 时，每炮都是恒星级倾泻！）。', 'tech_branch_reactor'),
    ('combat.mobility.r13.c0', 'mobility', 13, '巡天', 'normal', '雷暴增压', '尾流雷暴半径 +6m/级，速度伤害转化系数 +30%/级。', 'tech_stat_speed'),
    ('combat.mobility.r13.c1', 'mobility', 13, '星跃', 'normal', '降临延长', '「轨道降临」持续时间 +15s/级（3级 90 秒）、增伤额外 +20%/级。', 'tech_stat_damage'),
    ('combat.mobility.r13.c2', 'mobility', 13, '反应堆', 'normal', '质能放大', '「质能倾泻回路」每抽取 10MJ 伤害增幅额外 +10%/级（3级 +55%/10MJ）。', 'tech_stat_damage'),
    ('combat.mobility.r14.c0', 'mobility', 14, '巡天', 'normal', '永动超频', '「矢量推进超频」持续时间 +3s/级、冷却时间 -12%/级。', 'tech_stat_energy'),
    ('combat.mobility.r14.c1', 'mobility', 14, '星跃', 'normal', '天体谐振', '「星海领航员」星系天体共鸣全加成额外放大 +25%/级。', 'tech_stat_warp'),
    ('combat.mobility.r14.c2', 'mobility', 14, '反应堆', 'normal', '戴森受电', '戴森球跨星系无线受电效率 +50%/级、反向供电范围 +25m/级。', 'tech_stat_energy'),
    ('CK-mobility-15-0', 'mobility', 15, '巡天', 'key', '超音速风暴', '【终极冠冕】地表飞行速度上限 ×3.0；高速掠过敌群时周围 30m 自动缠绕「电磁尾流雷暴」，每秒对沿途敌群降下随飞行速度放大的高频落雷，击杀自动续杯矢量推进超频。', 'tech_crown_supersonic'),
    ('CK-mobility-15-1', 'mobility', 15, '星跃', 'key', '星海领航员', '【终极冠冕】曲速再 ×1.8 且近乎零维持能耗；激活「星系天体共鸣」：普通星系全属性 +35%；蓝巨星/戴森球星系发电与能量伤害 +80%；黑洞/中子星星系（Boss 决战地）全伤害 +100%、独立减伤 +25%！', 'tech_crown_star_navigator'),
    ('CK-mobility-15-2', 'mobility', 15, '反应堆', 'key', '戴森量子炉心', '【终极冠冕】与全星区已建成的戴森云/戴森球建立量子受电链路——每秒直接从戴森球总发电功率无线灌满机甲核心与护盾（宇宙任何角落彻底免燃料棒！）；机甲化身移动卫星配电站反向供电，核心电量 >75% 时全主动技能冷却速度 ×2.0！', 'tech_crown_dyson_core'),
    ('combat.mobility.inf.c0', 'mobility', 16, '巡天', 'infinite', '人造恒星炉心', '【无限巅峰 · 1点/级】核心能量上限 +2.5 GJ/级，燃烧室发电功率 +1,000,000/级（原版 2506 同单位）。', 'tech_inf_reactor'),
    ('combat.mobility.inf.c1', 'mobility', 16, '星跃', 'infinite', '超光速曲率调谐', '【无限巅峰 · 1点/级】太空航行速度 +250m/s/级、曲速上限 +10,000m/s (0.25 AU/s)/级。', 'tech_inf_warp'),
    ('combat.mobility.inf.c2', 'mobility', 16, '反应堆', 'infinite', '冯·诺依曼工蜂群', '枢纽/工蜂高上限（Max 40，枢机≥12点即可解锁，不锁专精）：建设无人机 +3架/级（总计封顶 128 架）、建设无人机飞速 +5m/s/级、每4级单次出舱连建数 +1（最多 +10）。', 'tech_inf_drone_swarm'),
    ('TS01', 'alchemy', 1, '炼金', 'normal', '精算描线', '面板分加成 ×(1 + 7%×级)（3级 +21%，高于原5级）。', 'tech_alch_precision'),
    ('TS02', 'alchemy', 2, '炼金', 'normal', '连锁直觉', '连线奖励 ×(1 + 18%×级)（3级 +54%）。', 'tech_alch_link'),
    ('TS03', 'alchemy', 3, '炼金', 'normal', '同调铭刻', '提示格匹配 ×(1 + 25%×级)（3级 +75%）。', 'tech_alch_resonance'),
    ('TK01', 'alchemy', 4, '炼金', 'key', '元素调律', '【炼金关键】解锁调合工作台「元素调律」（改变已放组件元素，保留星结）。需 TS01≥2, TS03≥1。', 'tech_key_element_tuning'),
    ('TS04', 'alchemy', 5, '炼金', 'normal', '触媒亲和', '触媒固定加成 +4/级（仅开启触媒时生效）。', 'tech_alch_catalyst'),
    ('TK02', 'alchemy', 6, '炼金', 'key', '星结赋形', '【炼金关键】解锁调合工作台「星结赋形」（将已放组件全部格设为星结）。需 TS02≥2, TS04≥1。', 'tech_key_starlink_form'),
    ('TS05', 'alchemy', 7, '炼金', 'normal', '余晖精算', '每条满行或满列额外 +2/级。', 'tech_alch_precision'),
    ('TS06', 'alchemy', 8, '炼金', 'normal', '精算余量', '额外产出计数 +1/级（min(2, (满行列+级)/3)）。', 'tech_alch_precision'),
    ('TK03', 'alchemy', 9, '炼金', 'key', '追加投入', '【炼金关键】解锁调合工作台「追加投入」（额外配料槽 +1）。需 TS04≥2, TS05≥1。', 'tech_key_extra_slot'),
    ('TA01', 'alchemy', 1, '炼金', 'normal', '精料直感', '材料基础品质 ×(1 + 4%×级)（3级 +12%）。', 'tech_alch_quality'),
    ('TA02', 'alchemy', 2, '炼金', 'normal', '特性增效', '品质特性百分比 +5 点/级（仅含品质特性时生效）。', 'tech_alch_traits'),
    ('TA03', 'alchemy', 3, '炼金', 'normal', '普适提纯', '特性后额外 +2%/级（基于 Q1 向下取整）。', 'tech_alch_quality'),
    ('TA04', 'alchemy', 4, '炼金', 'normal', '雾纹研读', '含黑雾材料时品质 +4/级。', 'tech_alch_traits'),
    ('TA05', 'alchemy', 5, '炼金', 'normal', '融合精修', '发生特性融合时 ×(1 + 4%×级)（FusionCount≥1）。', 'tech_alch_traits'),
    ('TAK01', 'alchemy', 6, '炼金', 'key', '四相心裁', '【炼金关键】解锁「四相心裁」（特性槽上限 3 → 4）。需 TA02≥2, TA05≥1。', 'tech_key_tetragon_heart'),
    ('TA06', 'alchemy', 7, '炼金', 'normal', '三相解析', '最终 ≥3 种特性且含品质词条时 +2 点/级。', 'tech_alch_traits'),
    ('TAK02', 'alchemy', 8, '炼金', 'key', '深融定律', '【炼金关键】解锁「深融定律」（融合深度 1 → 2）。需 TAK01 已解锁, TA05≥2。', 'tech_key_deep_fusion'),
    ('TW01', 'alchemy', 1, '炼金', 'normal', '工序熟稔', '自动调合周期耗时 -10%/级（3级 -30%，保底 25%）。', 'tech_alch_automation'),
    ('TW02', 'alchemy', 2, '炼金', 'normal', '余热回收', '自动调合功耗 -12%/级（3级 -36%，保底 25%）。', 'tech_alch_automation'),
    ('TWK01', 'alchemy', 3, '炼金', 'key', '自动调合', '【炼金关键】解锁「自动调合」（允许炼金工坊武装自动方案）。需 TW01≥1, TW02≥1。', 'tech_key_auto_atelier'),
    ('TW03', 'alchemy', 4, '炼金', 'normal', '库存调度', '工坊自管库存单格堆叠上限 +20/级（基线 100，3级 160）。', 'tech_alch_automation'),
    ('TW04', 'alchemy', 5, '炼金', 'normal', '分装增效', '自动完成每次积累 +级，每满 10 额外产出 1 件（事务式防丢失）。', 'tech_alch_quality'),
    ('TW05', 'alchemy', 6, '炼金', 'normal', '终检打磨', '最终品质平加 +5/级（3级 +15，封顶受 #9219 制约）。', 'tech_alch_quality'),
    ('TWK02', 'alchemy', 7, '炼金', 'key', '定向校准', '【炼金关键】解锁「定向校准」（校准台锁定 α/β/γ/δ 模板）。需 TW04≥2, TW05≥1。', 'tech_key_directional_calibration'),
    ('INF-A1', 'alchemy', 10, '炼金', 'infinite', '贤者之石提纯', '【无限巅峰 · 1点/级】需完成独立科技 #9219 品质上限·999。炼金最终品质平加 +4/级，工坊自动调合多产积累效率 +10%/级。', 'tech_inf_alchemy'),
]


def cs(s: str) -> str:
    return '\"' + s.replace('\\', '\\\\').replace('\"', '\\"') + '\"'


def main() -> int:
    manifest = json.loads(TECH_MANIFEST.read_text(encoding="utf-8"))
    library_keys = [i["key"] for i in manifest["items"]]
    valid_icons = set(library_keys)
    nodes = [
        {"id": nid, "tree": tree, "row": row, "branch": branch, "kind": kind, "name_zh": name, "effect": effect, "icon_key": icon}
        for nid, tree, row, branch, kind, name, effect, icon in ROSTER
    ]
    ids = [n["id"] for n in nodes]
    tree_counts = Counter(n["tree"] for n in nodes)
    kind_counts = Counter(n["kind"] for n in nodes)
    assert len(library_keys) == 61, len(library_keys)
    assert len(nodes) == 143, len(nodes)
    assert len(set(ids)) == 143, len(set(ids))
    assert tree_counts["fire"] == 39, tree_counts
    assert tree_counts["survival"] == 39, tree_counts
    assert tree_counts["mobility"] == 40, tree_counts
    assert tree_counts["alchemy"] == 25, tree_counts
    assert kind_counts["normal"] == 98, kind_counts
    assert kind_counts["key"] == 37, kind_counts
    assert kind_counts["infinite"] == 8, kind_counts
    assert all(n["effect"].strip() for n in nodes), "empty effect strings present"
    assert all(n["icon_key"] in valid_icons for n in nodes), sorted({n["icon_key"] for n in nodes} - valid_icons)
    for n in nodes:
        assert n["kind"] in ("normal", "key", "infinite"), n
        assert n["row"] >= 1, n
    payload = {"schema": 1, "node_count": len(nodes), "icon_library_count": len(library_keys), "nodes": nodes}
    OUT_JSON.write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")
    lines = [
        "// <auto-generated> by tools/build_talent_icon_map.py from the v2 143-node roster and seedream-tech-manifest.json.",
        "// Art binding data only; the game UI is wired in a later slice.",
        "using System;",
        "using System.Collections.Generic;",
        "",
        "namespace AtelierIcarus",
        "{",
        "    public sealed class TalentArtBinding",
        "    {",
        "        public string NodeId, Tree, Branch, Kind, NameZh, Effect, IconKey, IconResource;",
        "        public int Row;",
        "    }",
        "",
        "    public static class AtelierTalentArtBindings",
        "    {",
        '        public const string ResourcePrefix = "AtelierIcarus.TechIcon.";',
        "        // Complete 61-illustration library bound to the 143-node v2 talent roster.",
        "        public static readonly string[] LibraryIconKeys = new[]",
        "        {",
    ]
    lines += ["            " + cs(k) + "," for k in library_keys]
    lines += [
        "        };",
        "        public static readonly IReadOnlyList<TalentArtBinding> All = new[]",
        "        {",
    ]
    for n in nodes:
        lines.append("            new TalentArtBinding { NodeId=" + cs(n["id"]) + ", Tree=" + cs(n["tree"]) + ", Row=" + str(n["row"]) + ", Branch=" + cs(n["branch"]) + ", Kind=" + cs(n["kind"]) + ", NameZh=" + cs(n["name_zh"]) + ", Effect=" + cs(n["effect"]) + ", IconKey=" + cs(n["icon_key"]) + ', IconResource=ResourcePrefix + ' + cs(n["icon_key"] + ".png") + " },")
    lines += [
        "        };",
        "        private static readonly Dictionary<string, TalentArtBinding> ByNode = BuildIndex();",
        "        private static Dictionary<string, TalentArtBinding> BuildIndex()",
        "        {",
        "            var map = new Dictionary<string, TalentArtBinding>(StringComparer.Ordinal);",
        "            foreach (var b in All) map.Add(b.NodeId, b);",
        "            return map;",
        "        }",
        "        public static bool TryGet(string nodeId, out TalentArtBinding binding) { return ByNode.TryGetValue(nodeId ?? string.Empty, out binding); }",
        "        public static string IconResourceFor(string nodeId)",
        "        {",
        "            TalentArtBinding b;",
        "            if (!ByNode.TryGetValue(nodeId ?? string.Empty, out b)) throw new KeyNotFoundException(\"No art binding for talent node \" + nodeId);",
        "            return b.IconResource;",
        "        }",
        "    }",
        "}",
    ]
    OUT_CS.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("assigned", len(nodes), "nodes ->", len(library_keys), "theme illustrations")
    print("tree counts", dict(tree_counts))
    print("kind counts", dict(kind_counts))
    print("icons used", len({n["icon_key"] for n in nodes}))
    print("wrote", OUT_JSON, OUT_CS)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
