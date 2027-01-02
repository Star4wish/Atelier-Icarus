# 伊卡洛斯的炼金工房 · 天赋树与全量节点审阅清单

> **⚠️ 历史审阅基线声明（2027-01-02 更新）：** 下文保留 **v1（`219` 天赋 + `2` 独立科技）** 的原始审阅表供追溯。用户审阅后已拍板落地 **天赋树 v2 全量重构**（提交 `edc046b`，离线 **Core `999/0`、Release `0 警告 / 0 错误`**；按要求**暂缓部署与实机验收**）：
> - **结构与布局**：精简为 **`143` 天赋 + `2` 独立科技（`#9219`/`#9220`）= `145`**（`fire 39`、`survival 39`、`mobility 40` [枢机树]、`alchemy 25`；`98` 普通 + `37` 关键 + `8` 无限）；无主之地从上到下 `page=1` 布局（`maxY=-62.0`、`minDist=2.6`、0 碰撞）；**删除全部 20 个位移天赋**，保留 28 条 A 阶段炼金凭证 `ItemId`；普通 `MaxLevel` 统一 **`3`**（装备 `+3`→最高 `6`，关键/无限零装备加成）。
> - **无限等级与点经济**：取消 50 级上限（`MaximumLevel=100000`，`long` 防溢出 XP 曲线），双轨经验（普通击杀 `+5` / 精英 `+30` / 首领 `+250` / 非自有科技含原版无限 `+100`）；Lv.`2..50` `%5==0?3:1`、Lv.`51+` `%10==0?3:1`；`TalentPointStack=1000`；8 个无限/巅峰节点显式 `LevelCoef1=0, LevelCoef2=0`（恒定 `1` 点/级）。
> - **`INF-M3` 定制**：`combat.mobility.inf.c2`（冯·诺依曼工蜂群）`MaxLevel=40`，枢机树投入 `≥12` 点即可（无专精/R15 锁），`constructionModule.droneCount` 硬封顶 **`128`**、`+5 m/s/级`、每 `4` 级 `+1` 连建。
> - **数值与关键节点**：三层公式 + `Mecha` & `GameHistoryData` 双基线可逆写回（含全局伤害/战舰/无人机倍率与动态 12 舰队扩容）；30 个战斗关键节点全量重设计（热键更新为 `Alt+1..4`：`CK-fire-4-0` / `CK-mobility-4-0` / `CK-fire-15-0` / `CK-survival-15-0`，`BarrageFlood=CK-fire-15-1`，`CK-survival-15-2 机械降神` 最多 128 架空闲建设无人机合批 `8~12` 道激光）；`#9219` 需 `TW05 ≥ 1`，`INF-A1` 需 `#9219`（`+4` 品质/级 + `+10%` TW04 批次/级）。
> - **图标补齐**：新增 20 张 Seedream 5.5 图标，`tech-icons-map.json` `61/61 complete`，`TalentArtBindings.Generated.cs` 全量重生成。以上 v1 §1.3 的 5 项差异已在 v2 代码层全部闭环；最新进度见 [PROGRESS.md](../PROGRESS.md) 与 [CURRENT_IMPLEMENTATION_STATUS.md](CURRENT_IMPLEMENTATION_STATUS.md) `AS` 节。

> **生成依据**：直接读取 `v0.7.0` 当前源码（`TalentTechRegistration.cs`、`TalentArtBindings.Generated.cs`、`Talents.cs`、`CombatStatAggregator.cs`、`CombatKeyEffects.cs`、`MechaStatBridge.cs`、`TraitsAndQuality.cs`、`WorkshopTalentPolicy.cs`、`NativeTalentGate.cs`、`TalentExperienceLedger.cs`、`TalentMilestoneLedger.cs`）。
> **用途**：供策划/作者审阅所有 **219 个天赋节点 + 2 项独立原生科技** 的结构、消耗、数值公式与实装差距，决定后续变更、精简或平衡调整。

---

## 一、全局规则、经济与结构概览

### 1.1 天赋点经济（总上限 80 点）

| 来源 | 数量 | 代码规则 |
|---|---:|---|
| 开局 1 级基础奖励 | 1 点 | `LevelPointLedger.PointsForReachingLevel(1)` |
| 新档开局赠礼 | 1 点 | `AtelierTalentTechRegistration.InitialTalentPointItems = 2`（补齐原设计里程碑“缺1点”） |
| 等级 2..50 常规升级 | 49 点 | 每升 1 级 +1 件 `talent.point` |
| 逢 5 级额外奖励（5/10/…/50） | 20 点 | `level % 5 == 0` 额外 +2 件 |
| 9 个世界里程碑 | 9 点 | 5 类行星首杀基地根（`Vocano`/`Ocean`/`Desert`/`Ice`/`Gas`）+ 4 档戴森球完成率（25/50/75/100%） |
| **总计** | **80 点** | **经验公式**：`XP(L) = 100(L-1) + 35(L-1)(L-2)/2`；非自有科技完成 `+100 XP`，击杀 `+5 XP` |

### 1.2 原生科技树规则与布局

- **挂载位置**：原版科技页「升级」标签（`page = 1`），`IsLabTech = false`（仅机甲手动研究队列）。
- **避让 Mechanical Dawn 布局**：下半区整体下移 `-28f`，战斗三系起点 `Y = -62f`（Row 1..25，`Y = -62 .. -126.32`），火力 `X=5.5±2.6`、生存 `X=14.0±2.6`、机动 `X=22.5±2.6`；炼金区 `X=29.0 + 2.6×slot`、`Y=-62..-82`（6 组行），避让 Mechanical Dawn `3993@(9,-55)` / `3994@(13,-55)`，实测 `page1CollisionPairs = 0`。
- **战斗三系前置与专精锁**：Row `r` 要求本系普通节点累计投入 `≥ r-1` 点；**Row 15 关键节点锁定唯一分支**（三选一），Row 16..25 仅允许研究已锁定分支。
- **关键节点不耗点**：全部 46 个关键节点 `MaxLevel = 1`，消耗 1 件对应凭证（`key.*`），**不消耗** `talent.point`。
- **装备越上限规则**：五槽装备词条只加成**已投入 ≥1 级**的战斗普通节点，公式为 `min(MaxLevel, baseRank) + min(3, gearBonus)`，允许临时越级（如 `5+3=8`）；炼金与关键节点**不吃**装备加成。

### 1.3 ⚠️ 当前代码中的关键差异（审阅必看）

1. **普通节点上限不一致（`5` vs `3`）**：`TalentTechRegistration.NormalLevelCap = 5`（当前游戏内全部 173 个普通科技 `MaxLevel = 5`），但早期设计文档、`CombatTalentCatalog.NormalMaxRank = 3` 以及节点描述文本均写 `(3)`。因为总点只有 **80 点**，若维持 `MaxLevel = 5`，单个节点满级消耗 5 点，整棵树可点节点数偏少（且部分每级 +10% 节点 5+装备3=8 级数值膨胀明显，如 `+80%` 或 `CD -80%`）。
2. **炼金 24 节点缺少科技页文案**：`TalentArtBindings.Generated.cs` 中全部 24 个炼金节点的 `Effect` 字段目前为空字符串 `""`，科技树悬浮说明未展示公式数值。
3. **战斗三系约半数普通节点“仅聚合未挂钩子”**：`CombatStatAggregator` 已完整算出 156 个字段，但部分机制型属性（如燃烧、护盾爆发、近战反伤、冲刺撞击、击杀回能、战斗无人机独立属性、建造/维修速度百分比等）目前**尚未**挂接 DSP 原生战斗/建造 Harmony 补丁，点上去暂无实际效果。
4. **主动技能与位移类关键节点差异**：`Alt+1..5` 目前绑定了 `CK-fire-5-0`、`CK-fire-20-1`、`CK-fire-20-2`、`CK-survival-25-0`、`CK-mobility-5-0`；其中 `CK-fire-20-2`（临时无人机实体）、`CK-mobility-5-0`/`10-1`/`20-1`/`25-0`/`25-1`（物理位移/星图跃迁）和 `CK-fire-25-0`（日冕裁决光束）当前仅完成冷却/状态层，**未实现**实体召唤或坐标跃迁。
5. **主动技能描述键位冲突**：`TalentArtBindings` 中过载核心文案写 `（R）`、冲刺写 `Shift`，而游戏内 R 键为旋转/聊天、Shift 为加速，实际插件热键为 `Alt+1..5`。

---

## 二、2 项独立原生科技

| 科技ID | StableKey | 名称 | 坐标 | 最大等级 | 研究消耗 | 当前门控作用 |
|---:|---|---|---|---:|---|---|
| `9219` | `talent-quality-cap-999` | **炼金品质上限·999** | `(29, -94)` | 1 | `1` 件 `talent.point` | 完成后炼金品质上限 `100 → 999`，并解锁工坊 A 阶段 **9 条冠冕凭证配方** |
| `9220` | `tech-alch-prism-research` | **校准棱镜解析** | `(32, -94)` | 1 | `1` 件 `gear.photon_lance.mk1.rare.tpl0`（MK-I 稀有·光子长矛 α） | 完成后解锁工坊 A 阶段 **「校准棱镜」凭证配方**（无额外持久标记） |

---

## 三、火力树（65 节点：52 普通 + 13 关键）

分支：`光矛`（c0 主炮）/ `弹幕`（c1 副炮）/ `蜂群`（c2 战斗无人机）。标注 `Max=5*` 表示当前原生科技为 5 级而文案/旧目录为 3 级。

| 科技ID | 节点ID | 行/分支 | 名称 | 类型 | 当前消耗 | 代码数值/公式 | 实装状态 | 审阅备注 |
|---:|---|---|---|---|---|---|---|---|
| `9001` | `combat.fire.r01.common` | R01/共通 | **火控校准** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 全武器伤害 +4%/级 | 已写回 `Mecha` (`laser*Damage`, `*DamageScale`) |  |
| `9002` | `combat.fire.r02.common` | R02/共通 | **能量压缩** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 武器能耗 -5%/级 | 已写回 `Mecha` (`laser*EnergyCost`, `*EnergyCost`) |  |
| `9003` | `combat.fire.r03.common` | R03/共通 | **散热矩阵** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 武器射速 +3%/级 | 已写回 `Mecha` (`laser*Interval`, `*ROF`) |  |
| `9004` | `combat.fire.r04.common` | R04/共通 | **瞄准阵列** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 武器射程 +5%/级 | 已写回 `Mecha` (`laser*AttackRange`, `*AttackRange`) |  |
| `9005` | `CK-fire-5-0` | R05/共通 | **过载核心** | 关键 | 启明灵露·火力 (`key.combat.fire.dawn`) | 过载：8秒内伤害×1.5、射速×1.3、能耗×2，冷却45秒 | 主动 Alt+1：已接入运行时（伤害/射速/能耗倍率） | 前置：本系≥4点 |
| `9006` | `combat.fire.r06.c0` | R06/光矛 | **聚焦透镜** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮伤害 +6%/级 | 已写回 `Mecha` (`laser*Damage`) |  |
| `9007` | `combat.fire.r06.c1` | R06/弹幕 | **双联供弹** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮射速 +6%/级 | 已写回 `Mecha` (`*ROF`) |  |
| `9008` | `combat.fire.r06.c2` | R06/蜂群 | **蜂群扩编** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机 +1/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9009` | `combat.fire.r07.c0` | R07/光矛 | **长矛弹道** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮射程 +8%/级 | 已写回 `Mecha` (`laser*AttackRange`) |  |
| `9010` | `combat.fire.r07.c1` | R07/弹幕 | **散布控制** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮射程 +8%/级 | 已写回 `Mecha` (`*AttackRange`) |  |
| `9011` | `combat.fire.r07.c2` | R07/蜂群 | **协同指令** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机伤害 +8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9012` | `combat.fire.r08.c0` | R08/光矛 | **穿透涂层** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮对护盾 +8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9013` | `combat.fire.r08.c1` | R08/弹幕 | **高爆弹头** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮伤害 +6%/级 | 已写回 `Mecha` (`*DamageScale`) |  |
| `9014` | `combat.fire.r08.c2` | R08/蜂群 | **蜂群耐蚀** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机耐久 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9015` | `combat.fire.r09.c0` | R09/光矛 | **充能效率** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮能量容量 +10%/级 | 已写回 `Mecha` (`laserEnergyCapacity`) |  |
| `9016` | `combat.fire.r09.c1` | R09/弹幕 | **弹药节约** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮能耗 -6%/级 | 已写回 `Mecha` (`*EnergyCost`) |  |
| `9017` | `combat.fire.r09.c2` | R09/蜂群 | **回收协议** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机补充 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9018` | `CK-fire-10-0` | R10/光矛 | **光矛贯通** | 关键 | 星契·光矛 (`key.combat.lance.star`) | 光矛贯通：主炮穿透3个目标，后续目标伤害-20% | 被动：仅标记/描述（主炮穿透未挂弹道） | 前置：本系≥9点 |
| `9019` | `CK-fire-10-1` | R10/弹幕 | **双联装填** | 关键 | 星契·弹幕 (`key.combat.barrage.star`) | 双联装填：副炮伤害×1.2 | 被动：已接入 `Mecha`（副炮伤害×1.2） | 前置：本系≥9点 |
| `9020` | `CK-fire-10-2` | R10/蜂群 | **编队指挥** | 关键 | 星契·蜂群 (`key.combat.swarm.star`) | 编队指挥：地面与太空战机编队各+1 | 被动：仅标记/描述（战机编队未写回） | 前置：本系≥9点 |
| `9021` | `combat.fire.r11.c0` | R11/光矛 | **恒星聚焦** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮暴击率 +3%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9022` | `combat.fire.r11.c1` | R11/弹幕 | **弹链加速** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮射速 +5%/级 | 已写回 `Mecha` (`*ROF`) |  |
| `9023` | `combat.fire.r11.c2` | R11/蜂群 | **蜂群战术** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机攻速 +6%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9024` | `combat.fire.r12.c0` | R12/光矛 | **过载电容** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 过载持续 +1s/级 | 已接入主动技能 (`OverloadUntilTick` +1s/级) |  |
| `9025` | `combat.fire.r12.c1` | R12/弹幕 | **穿甲弹芯** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮无视护甲 5%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9026` | `combat.fire.r12.c2` | R12/蜂群 | **蜂群装甲** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机减伤 4%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9027` | `combat.fire.r13.c0` | R13/光矛 | **光矛校准** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮间隔 -4%/级 | 已写回 `Mecha` (`laser*Interval`) |  |
| `9028` | `combat.fire.r13.c1` | R13/弹幕 | **多目标锁定** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 3 级时同时攻击 2 目标 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9029` | `combat.fire.r13.c2` | R13/蜂群 | **蜂王信息素** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机击杀回能 1%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9030` | `combat.fire.r14.c0` | R14/光矛 | **日冕预热** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮附加燃烧 5%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9031` | `combat.fire.r14.c1` | R14/弹幕 | **火力覆盖** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮范围 +8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9032` | `combat.fire.r14.c2` | R14/蜂群 | **自杀无人机** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 死亡爆炸 50%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9033` | `CK-fire-15-0` | R15/光矛 | **恒星级炮术** | 关键 | 星契·光矛 (`key.combat.lance.star`) | 恒星级炮术：主炮伤害×1.25、射程×1.3、间隔×1.1765 | 被动：已接入 `Mecha`（伤害/射程/间隔）；蓄力未实装 | Row15锁定分支 |
| `9034` | `CK-fire-15-1` | R15/弹幕 | **弹药专家** | 关键 | 星契·弹幕 (`key.combat.barrage.star`) | 弹药专家：副炮无需弹药并自动适配弹种 | 被动：部分（虚拟无限弹药已由副炮通用启用；4弹种未实装） | Row15锁定分支 |
| `9035` | `CK-fire-15-2` | R15/蜂群 | **蜂群女皇** | 关键 | 星契·蜂群 (`key.combat.swarm.star`) | 蜂群女皇：战斗无人机×1.5，受击30%概率由无人机拦截 | 被动：仅标记/描述（战斗无人机倍率/拦截未挂原生战斗） | Row15锁定分支 |
| `9036` | `combat.fire.r16.c0` | R16/光矛 | **光矛过载** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 蓄力伤害上限 +15%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9037` | `combat.fire.r16.c1` | R16/弹幕 | **弹种精通** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 自动适配目标后 3s 伤害 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9038` | `combat.fire.r16.c2` | R16/蜂群 | **蜂群规模** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机 +1/级，3 级时编队 +1 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9039` | `combat.fire.r17.c0` | R17/光矛 | **恒星透镜** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮对护盾 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9040` | `combat.fire.r17.c1` | R17/弹幕 | **弹幕密度** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 3 级时齐射 +1 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9041` | `combat.fire.r17.c2` | R17/蜂群 | **蜂群链路** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 每架无人机给玩家 +1% 伤害/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9042` | `combat.fire.r18.c0` | R18/光矛 | **焦点稳定** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 蓄力移速惩罚 -20%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9043` | `combat.fire.r18.c1` | R18/弹幕 | **供弹机器人** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮射速 +8%/级 | 已写回 `Mecha` (`*ROF`) |  |
| `9044` | `combat.fire.r18.c2` | R18/蜂群 | **蜂群护盾** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机吸收 5% 伤害/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9045` | `combat.fire.r19.c0` | R19/光矛 | **日冕爆发** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 满蓄力冲击波 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9046` | `combat.fire.r19.c1` | R19/弹幕 | **饱和打击** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 每 5 发导弹齐射 +15%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9047` | `combat.fire.r19.c2` | R19/蜂群 | **蜂群自爆** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 爆炸伤害 +20%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9048` | `CK-fire-20-0` | R20/光矛 | **日珥** | 关键 | 星契·光矛 (`key.combat.lance.star`) | 日珥：蓄力命中生成日珥区域 | 被动：仅标记/描述（日珥区域伤害未实装） | 前置：本系≥19点 |
| `9049` | `CK-fire-20-1` | R20/弹幕 | **弹幕风暴** | 关键 | 星契·弹幕 (`key.combat.barrage.star`) | 弹幕风暴：6秒内副炮射速×2，冷却30秒 | 主动 Alt+2：已接入运行时（6s 副炮射速×2） | 前置：本系≥19点 |
| `9050` | `CK-fire-20-2` | R20/蜂群 | **蜂群狂潮** | 关键 | 星契·蜂群 (`key.combat.swarm.star`) | 蜂群狂潮：召唤12架临时无人机15秒，冷却60秒 | 主动 Alt+3：已接入运行时计时（12架临时无人机实体未生成） | 前置：本系≥19点 |
| `9051` | `combat.fire.r21.c0` | R21/光矛 | **光矛超载** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 蓄力伤害 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9052` | `combat.fire.r21.c1` | R21/弹幕 | **弹链无限** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 副炮能耗 -8%/级 | 已写回 `Mecha` (`*EnergyCost`) |  |
| `9053` | `combat.fire.r21.c2` | R21/蜂群 | **蜂群数量** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机 +1/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9054` | `combat.fire.r22.c0` | R22/光矛 | **恒星熔炉** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 主炮伤害 +8%/级 | 已写回 `Mecha` (`laser*Damage`) |  |
| `9055` | `combat.fire.r22.c1` | R22/弹幕 | **高爆专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 爆炸范围 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9056` | `combat.fire.r22.c2` | R22/蜂群 | **蜂群伤害** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机伤害 +8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9057` | `combat.fire.r23.c0` | R23/光矛 | **日冕聚焦** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 日珥伤害 +15%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9058` | `combat.fire.r23.c1` | R23/弹幕 | **穿甲专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无视护甲 +8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9059` | `combat.fire.r23.c2` | R23/蜂群 | **蜂群耐久** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机耐久 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9060` | `combat.fire.r24.c0` | R24/光矛 | **终焉校准** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 对 Boss/黑雾核心 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9061` | `combat.fire.r24.c1` | R24/弹幕 | **火控超载** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 暴击率 +4%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9062` | `combat.fire.r24.c2` | R24/蜂群 | **蜂群指挥** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机攻速 +8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9063` | `CK-fire-25-0` | R25/光矛 | **日冕裁决** | 关键 | 冠冕结晶·光矛 (`key.combat.lance.crown`) | 日冕裁决：蓄力贯穿光束，冷却120秒 | 主动：已接入 CD 状态（光束伤害/特效未实装） | 前置：本系≥24点 |
| `9064` | `CK-fire-25-1` | R25/弹幕 | **弹幕洪流** | 关键 | 冠冕结晶·弹幕 (`key.combat.barrage.crown`) | 弹幕洪流：除主炮外四槽均可装副炮，每门副炮射速+15% | 被动：已接入 `CombatStatAggregator`（开放 4 副炮槽+射速叠加） | 前置：本系≥24点 |
| `9065` | `CK-fire-25-2` | R25/蜂群 | **蜂群天灾** | 关键 | 冠冕结晶·蜂群 (`key.combat.swarm.crown`) | 蜂群天灾：战斗无人机×2，击杀20%概率复制临时无人机 | 被动：仅标记/描述（无人机×2/击杀复制未实装） | 前置：本系≥24点 |

## 四、生存树（65 节点：52 普通 + 13 关键）

分支：`壁垒`（c0 护盾）/ `铁壁`（c1 装甲与血量）/ `工蜂`（c2 建设无人机与自动拾取）。静态减伤上限 60%、低血/大招减伤上限 75%、护盾吸收率上限 95%。

| 科技ID | 节点ID | 行/分支 | 名称 | 类型 | 当前消耗 | 代码数值/公式 | 实装状态 | 审阅备注 |
|---:|---|---|---|---|---|---|---|---|
| `9066` | `combat.survival.r01.common` | R01/共通 | **强化蒙皮** | 普通(Max=5*) | 1 点/级 (`talent.point`) | HP +5%/级 | 已写回 `Mecha` (`hpMax`, `hpMaxUpgrade`) |  |
| `9067` | `combat.survival.r02.common` | R02/共通 | **护盾电容** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 护盾容量 +6%/级 | 已写回 `Mecha` (`energyShieldCapacity`) |  |
| `9068` | `combat.survival.r03.common` | R03/共通 | **能量循环** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 护盾充能 +6%/级 | 已写回 `Mecha` (`energyShieldRechargeSpeed`) |  |
| `9069` | `combat.survival.r04.common` | R04/共通 | **损管协议** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 受到伤害 -2%/级 | 已接入 `TakeDamagePrefix` (静态减伤，上限60%) |  |
| `9070` | `CK-survival-5-0` | R05/共通 | **应急护盾** | 关键 | 启明灵露·生存 (`key.combat.survival.dawn`) | 应急护盾：护盾破碎时恢复20%护盾并免疫1秒，冷却30秒 | 被动：已接入 `EnergyShieldResist*`（破盾回20%+1s免疫） | 前置：本系≥4点 |
| `9071` | `combat.survival.r06.c0` | R06/壁垒 | **护盾容量** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +8%/级 | 已写回 `Mecha` (`energyShieldCapacity`) |  |
| `9072` | `combat.survival.r06.c1` | R06/铁壁 | **装甲板** | 普通(Max=5*) | 1 点/级 (`talent.point`) | HP +8%/级 | 已写回 `Mecha` (`hpMax`, `hpMaxUpgrade`) |  |
| `9073` | `combat.survival.r06.c2` | R06/工蜂 | **建设无人机** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +1/级 | 已写回 `Mecha` (`constructionModule.droneCount`) |  |
| `9074` | `combat.survival.r07.c0` | R07/壁垒 | **护盾半径** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +6%/级 | 已写回 `Mecha` (`energyShieldRadius`) |  |
| `9075` | `combat.survival.r07.c1` | R07/铁壁 | **结构强化** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 减伤 +2%/级 | 已接入 `TakeDamagePrefix` (静态减伤) |  |
| `9076` | `combat.survival.r07.c2` | R07/工蜂 | **建造速度** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9077` | `combat.survival.r08.c0` | R08/壁垒 | **抗性涂层** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 吸收率 +2%/级 | 已接入 `EnergyShieldResist*` (吸收率，上限95%) |  |
| `9078` | `combat.survival.r08.c1` | R08/铁壁 | **自修复** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 脱战回复 +1%/s/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9079` | `combat.survival.r08.c2` | R08/工蜂 | **拾取范围** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +3m/级 | 已接入自动拾取 (`MaybeAutoPickup`) |  |
| `9080` | `combat.survival.r09.c0` | R09/壁垒 | **快速充能** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 充能延迟 -8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9081` | `combat.survival.r09.c1` | R09/铁壁 | **韧性** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 低血减伤 +3%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9082` | `combat.survival.r09.c2` | R09/工蜂 | **维修无人机** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 维修速度 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9083` | `CK-survival-10-0` | R10/壁垒 | **相位护盾** | 关键 | 星契·壁垒 (`key.combat.bulwark.star`) | 相位护盾：护盾吸收率+15%，免疫击退与硬直 | 被动：已接入 `EnergyShieldResist*`（吸收+15%）；击退免疫待挂 | 前置：本系≥9点 |
| `9084` | `CK-survival-10-1` | R10/铁壁 | **纳米装甲** | 关键 | 星契·铁壁 (`key.combat.ironwall.star`) | 纳米装甲：脱战每秒回复2%生命，生命低于30%时减伤+30% | 被动：已接入 `CombatKeyRuntime.Tick`+`TakeDamagePrefix`（脱战回血+低血减伤） | 前置：本系≥9点 |
| `9085` | `CK-survival-10-2` | R10/工蜂 | **自动工厂** | 关键 | 星契·工蜂 (`key.combat.drone.star`) | 自动工厂：解锁15米自动拾取 | 被动：已接入 `MaybeAutoPickup`（15m 自动拾取） | 前置：本系≥9点 |
| `9086` | `combat.survival.r11.c0` | R11/壁垒 | **护盾爆发** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 爆发伤害 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9087` | `combat.survival.r11.c1` | R11/铁壁 | **复合装甲** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 减伤 +2%/级 | 已接入 `TakeDamagePrefix` (静态减伤) |  |
| `9088` | `combat.survival.r11.c2` | R11/工蜂 | **蜂群建设** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无人机 +1/级 | 已写回 `Mecha` (`constructionModule.droneCount`) |  |
| `9089` | `combat.survival.r12.c0` | R12/壁垒 | **护盾反射** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 吸收伤害 5% 反射/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9090` | `combat.survival.r12.c1` | R12/铁壁 | **生命回复** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9091` | `combat.survival.r12.c2` | R12/工蜂 | **物流拾取** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +5m/级 | 已接入自动拾取 (`MaybeAutoPickup`) |  |
| `9092` | `combat.survival.r13.c0` | R13/壁垒 | **护盾过载** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 容量 +10%、充能 -10% | 已写回 `Mecha` (`energyShieldCapacity`/`RechargeSpeed`) |  |
| `9093` | `combat.survival.r13.c1` | R13/铁壁 | **不屈** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 致死免疫 CD 120s（等级降 CD） | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9094` | `combat.survival.r13.c2` | R13/工蜂 | **快速建造** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9095` | `combat.survival.r14.c0` | R14/壁垒 | **多层护盾** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 破碎后 2s 重充 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9096` | `combat.survival.r14.c1` | R14/铁壁 | **反伤** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 近战反伤 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9097` | `combat.survival.r14.c2` | R14/工蜂 | **维修效率** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9098` | `CK-survival-15-0` | R15/壁垒 | **绝对壁垒** | 关键 | 星契·壁垒 (`key.combat.bulwark.star`) | 绝对壁垒：护盾容量×1.5、吸收率+25%、充能速度×0.8、反射+10% | 被动：已接入 `Mecha`+`EnergyShieldResist*`（容量/吸收/充能）；反伤待挂 | Row15锁定分支 |
| `9099` | `CK-survival-15-1` | R15/铁壁 | **不动如山** | 关键 | 星契·铁壁 (`key.combat.ironwall.star`) | 不动如山：生命×1.4、减伤+15%、移速×0.9，生命低于30%时减伤再+30% | 被动：已接入 `Mecha`+`TakeDamagePrefix`（HP/移速/减伤/低血减伤） | Row15锁定分支 |
| `9100` | `CK-survival-15-2` | R15/工蜂 | **万机之父** | 关键 | 星契·工蜂 (`key.combat.drone.star`) | 万机之父：建设无人机+10，自动拾取50米 | 被动：已接入 `Mecha`+`MaybeAutoPickup`（建设无人机+10，50m拾取） | Row15锁定分支 |
| `9101` | `combat.survival.r16.c0` | R16/壁垒 | **护盾专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 容量 +10%/级 | 已写回 `Mecha` (`energyShieldCapacity`) |  |
| `9102` | `combat.survival.r16.c1` | R16/铁壁 | **装甲专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | HP +10%/级 | 已写回 `Mecha` (`hpMax`, `hpMaxUpgrade`) |  |
| `9103` | `combat.survival.r16.c2` | R16/工蜂 | **无人机专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +2/级 | 已写回 `Mecha` (`constructionModule.droneCount`) |  |
| `9104` | `combat.survival.r17.c0` | R17/壁垒 | **抗性专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 吸收 +2%/级 | 已接入 `EnergyShieldResist*` (吸收率) |  |
| `9105` | `combat.survival.r17.c1` | R17/铁壁 | **减伤专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +2%/级 | 已接入 `TakeDamagePrefix` (静态减伤) |  |
| `9106` | `combat.survival.r17.c2` | R17/工蜂 | **拾取专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +8m/级 | 已接入自动拾取 (`MaybeAutoPickup`) |  |
| `9107` | `combat.survival.r18.c0` | R18/壁垒 | **护盾回响** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 破碎爆炸 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9108` | `combat.survival.r18.c1` | R18/铁壁 | **再生专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 回复 +15%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9109` | `combat.survival.r18.c2` | R18/工蜂 | **建造专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +12%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9110` | `combat.survival.r19.c0` | R19/壁垒 | **永恒护盾** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 充能 +8%/级 | 已写回 `Mecha` (`energyShieldRechargeSpeed`) |  |
| `9111` | `combat.survival.r19.c1` | R19/铁壁 | **反伤专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +15%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9112` | `combat.survival.r19.c2` | R19/工蜂 | **维修专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +12%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9113` | `CK-survival-20-0` | R20/壁垒 | **护盾棱镜** | 关键 | 星契·壁垒 (`key.combat.bulwark.star`) | 护盾棱镜：护盾吸收伤害的30%转化为核心能量 | 被动：已接入 `EnergyShieldResist*`（30%转核心能量） | 前置：本系≥19点 |
| `9114` | `CK-survival-20-1` | R20/铁壁 | **钢铁之躯** | 关键 | 星契·铁壁 (`key.combat.ironwall.star`) | 钢铁之躯：免疫一次致死并回复50%生命，冷却180秒 | 被动：已接入 `TakeDamagePrefix`（致死回50%，CD180s） | 前置：本系≥19点 |
| `9115` | `CK-survival-20-2` | R20/工蜂 | **蜂群物流** | 关键 | 星契·工蜂 (`key.combat.drone.star`) | 蜂群物流：自动拾取100米 | 被动：已接入 `MaybeAutoPickup`（100m自动拾取） | 前置：本系≥19点 |
| `9116` | `combat.survival.r21.c0` | R21/壁垒 | **容量** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 已写回 `Mecha` (`energyShieldCapacity`) |  |
| `9117` | `combat.survival.r21.c1` | R21/铁壁 | **HP** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 已写回 `Mecha` (`hpMax`, `hpMaxUpgrade`) |  |
| `9118` | `combat.survival.r21.c2` | R21/工蜂 | **无人机** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +2/级 | 已写回 `Mecha` (`constructionModule.droneCount`) |  |
| `9119` | `combat.survival.r22.c0` | R22/壁垒 | **吸收** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +2%/级 | 已接入 `EnergyShieldResist*` (吸收率) |  |
| `9120` | `combat.survival.r22.c1` | R22/铁壁 | **减伤** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +2%/级 | 已接入 `TakeDamagePrefix` (静态减伤) |  |
| `9121` | `combat.survival.r22.c2` | R22/工蜂 | **拾取** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +8m/级 | 已接入自动拾取 (`MaybeAutoPickup`) |  |
| `9122` | `combat.survival.r23.c0` | R23/壁垒 | **反射** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +5%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9123` | `combat.survival.r23.c1` | R23/铁壁 | **回复** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +15%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9124` | `combat.survival.r23.c2` | R23/工蜂 | **建造** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +12%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9125` | `combat.survival.r24.c0` | R24/壁垒 | **充能** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +8%/级 | 已写回 `Mecha` (`energyShieldRechargeSpeed`) |  |
| `9126` | `combat.survival.r24.c1` | R24/铁壁 | **反伤** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +15%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9127` | `combat.survival.r24.c2` | R24/工蜂 | **维修** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +12%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9128` | `CK-survival-25-0` | R25/壁垒 | **永恒壁垒** | 关键 | 冠冕结晶·壁垒 (`key.combat.bulwark.crown`) | 永恒壁垒：8秒免疫伤害、护盾容量×2，冷却180秒 | 主动 Alt+4：已接入运行时（8s全免疫+护盾容量×2） | 前置：本系≥24点 |
| `9129` | `CK-survival-25-1` | R25/铁壁 | **不屈之魂** | 关键 | 冠冕结晶·铁壁 (`key.combat.ironwall.crown`) | 不屈之魂：致死时回复30%生命，冷却120秒；生命低于50%时减伤+30% | 被动：已接入 `TakeDamagePrefix`（致死回30%+低血减伤+30%） | 前置：本系≥24点 |
| `9130` | `CK-survival-25-2` | R25/工蜂 | **机械降神** | 关键 | 冠冕结晶·工蜂 (`key.combat.drone.crown`) | 机械降神：建设无人机+20，自动拾取150米 | 被动：已接入 `Mecha`+`MaybeAutoPickup`（建设无人机+20，150m拾取） | 前置：本系≥24点 |

## 五、机动树（65 节点：52 普通 + 13 关键）

分支：`疾行`（c0 步行与冲刺）/ `星跃`（c1 航行与曲速）/ `反应堆`（c2 核心能量与充能）。能耗减免上限 75%。

| 科技ID | 节点ID | 行/分支 | 名称 | 类型 | 当前消耗 | 代码数值/公式 | 实装状态 | 审阅备注 |
|---:|---|---|---|---|---|---|---|---|
| `9131` | `combat.mobility.r01.common` | R01/共通 | **伺服电机** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 步行 +4%/级 | 已写回 `Mecha` (`walkSpeed`) |  |
| `9132` | `combat.mobility.r02.common` | R02/共通 | **气动外形** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 飞行 +4%/级 | 已写回 `Mecha` (`maxSailSpeed`) |  |
| `9133` | `combat.mobility.r03.common` | R03/共通 | **曲率线圈** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 曲速 +3%/级 | 已写回 `Mecha` (`maxWarpSpeed`) |  |
| `9134` | `combat.mobility.r04.common` | R04/共通 | **能量效率** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 移动能耗 -5%/级 | 已写回 `Mecha` (`walkPower`/`jumpEnergy`/`thrustPowerPerAcc`/`warp*`) |  |
| `9135` | `CK-mobility-5-0` | R05/共通 | **冲刺** | 关键 | 启明灵露·机动 (`key.combat.mobility.dawn`) | 冲刺：短距冲刺，基础冷却3秒，可被天赋缩短至30% | 主动 Alt+5：已接入 CD 与相位疾行联动（物理瞬移冲刺未改写位置） | 前置：本系≥4点 |
| `9136` | `combat.mobility.r06.c0` | R06/疾行 | **加速** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 步行 +5%/级 | 已写回 `Mecha` (`walkSpeed`) |  |
| `9137` | `combat.mobility.r06.c1` | R06/星跃 | **曲速引擎** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 曲速 +5%/级 | 已写回 `Mecha` (`maxWarpSpeed`) |  |
| `9138` | `combat.mobility.r06.c2` | R06/反应堆 | **核心扩容** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 能量上限 +8%/级 | 已写回 `Mecha` (`coreEnergyCap`) |  |
| `9139` | `combat.mobility.r07.c0` | R07/疾行 | **惯性** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 加速/转向 +8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9140` | `combat.mobility.r07.c1` | R07/星跃 | **曲率稳定** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 曲速能耗 -6%/级 | 已写回 `Mecha` (`warpKeepingPowerPerSpeed`) |  |
| `9141` | `combat.mobility.r07.c2` | R07/反应堆 | **燃烧效率** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 燃料热值 +5%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9142` | `combat.mobility.r08.c0` | R08/疾行 | **低空飞行** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 飞行 +6%/级 | 已写回 `Mecha` (`maxSailSpeed`) |  |
| `9143` | `combat.mobility.r08.c1` | R08/星跃 | **星际导航** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 航行 +6%/级 | 已写回 `Mecha` (`maxSailSpeed`) |  |
| `9144` | `combat.mobility.r08.c2` | R08/反应堆 | **能量回收** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 击杀回能 +1%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9145` | `combat.mobility.r09.c0` | R09/疾行 | **能量滑翔** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 飞行能耗 -6%/级 | 已写回 `Mecha` (`walkPower`/`jumpEnergy`/`thrustPowerPerAcc`) |  |
| `9146` | `combat.mobility.r09.c1` | R09/星跃 | **跃迁充能** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 曲速启动能耗 -8%/级 | 已写回 `Mecha` (`warpStartPowerPerSpeed`) |  |
| `9147` | `combat.mobility.r09.c2` | R09/反应堆 | **过载保护** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 低能量回复 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9148` | `CK-mobility-10-0` | R10/疾行 | **相位冲刺** | 关键 | 星契·疾行 (`key.combat.sprint.star`) | 相位冲刺：冲刺后2秒伤害×1.2 | 被动：已接入运行时（冲刺后2s伤害×1.2） | 前置：本系≥9点 |
| `9149` | `CK-mobility-10-1` | R10/星跃 | **曲率折跃** | 关键 | 星契·星跃 (`key.combat.warp.star`) | 曲率折跃：短距跃迁，冷却20秒 | 主动：已接入 CD 状态（短距折跃位移未实装） | 前置：本系≥9点 |
| `9150` | `CK-mobility-10-2` | R10/反应堆 | **能量之心** | 关键 | 星契·反应堆 (`key.combat.reactor.star`) | 能量之心：核心能量上限×1.5，护盾充能耗×0.5 | 被动：已接入 `Mecha`（核心上限×1.5、护盾充能耗×0.5） | 前置：本系≥9点 |
| `9151` | `combat.mobility.r11.c0` | R11/疾行 | **疾跑** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 速度 +5%/级 | 已写回 `Mecha` (`walkSpeed`) |  |
| `9152` | `combat.mobility.r11.c1` | R11/星跃 | **曲速专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +6%/级 | 已写回 `Mecha` (`maxWarpSpeed`) |  |
| `9153` | `combat.mobility.r11.c2` | R11/反应堆 | **反应堆专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 上限 +10%/级 | 已写回 `Mecha` (`coreEnergyCap`) |  |
| `9154` | `combat.mobility.r12.c0` | R12/疾行 | **闪避** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 冲刺 CD -10%/级 | 已接入主动技能 (`CK-mobility-5-0` CD 缩短) |  |
| `9155` | `combat.mobility.r12.c1` | R12/星跃 | **跃迁专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | CD -8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9156` | `combat.mobility.r12.c2` | R12/反应堆 | **燃料专精** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 热值 +6%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9157` | `combat.mobility.r13.c0` | R13/疾行 | **惯性冲刺** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 距离 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9158` | `combat.mobility.r13.c1` | R13/星跃 | **星际航速** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 航行 +8%/级 | 已写回 `Mecha` (`maxSailSpeed`) |  |
| `9159` | `combat.mobility.r13.c2` | R13/反应堆 | **能量护盾** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 充能 +8%/级 | 已写回 `Mecha` (`energyShieldRechargeSpeed`) |  |
| `9160` | `combat.mobility.r14.c0` | R14/疾行 | **风压** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 高速减伤 +3%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9161` | `combat.mobility.r14.c1` | R14/星跃 | **曲速护盾** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 曲速时减伤 5%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9162` | `combat.mobility.r14.c2` | R14/反应堆 | **能量武器** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 武器能耗 -6%/级 | 已写回 `Mecha` (`laser*EnergyCost`, `*EnergyCost`) |  |
| `9163` | `CK-mobility-15-0` | R15/疾行 | **风神** | 关键 | 星契·疾行 (`key.combat.sprint.star`) | 风神：移速×1.4、飞行速度×1.4，免疫击退 | 被动：已接入 `Mecha`（移速/飞行×1.4）；击退免疫待挂 | Row15锁定分支 |
| `9164` | `CK-mobility-15-1` | R15/星跃 | **星门** | 关键 | 星契·星跃 (`key.combat.warp.star`) | 星门：曲速速度×2、曲速能耗×0.5 | 被动：已接入 `Mecha`（曲速×2、曲速能耗×0.5） | Row15锁定分支 |
| `9165` | `CK-mobility-15-2` | R15/反应堆 | **永动机** | 关键 | 星契·反应堆 (`key.combat.reactor.star`) | 永动机：核心上限×2、能量回复×1.5、护盾充能免费 | 被动：已接入 `Mecha`+`Tick`（上限×2、回复×1.5、充能0耗） | Row15锁定分支 |
| `9166` | `combat.mobility.r16.c0` | R16/疾行 | **速度** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +6%/级 | 已写回 `Mecha` (`walkSpeed`) |  |
| `9167` | `combat.mobility.r16.c1` | R16/星跃 | **曲速** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +6%/级 | 已写回 `Mecha` (`maxWarpSpeed`) |  |
| `9168` | `combat.mobility.r16.c2` | R16/反应堆 | **上限** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 已写回 `Mecha` (`coreEnergyCap`) |  |
| `9169` | `combat.mobility.r17.c0` | R17/疾行 | **冲刺** | 普通(Max=5*) | 1 点/级 (`talent.point`) | CD -10%/级 | 已接入主动技能 (`CK-mobility-5-0` CD 缩短) |  |
| `9170` | `combat.mobility.r17.c1` | R17/星跃 | **跃迁** | 普通(Max=5*) | 1 点/级 (`talent.point`) | CD -8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9171` | `combat.mobility.r17.c2` | R17/反应堆 | **回复** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9172` | `combat.mobility.r18.c0` | R18/疾行 | **撞击** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 冲刺撞击 +20%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9173` | `combat.mobility.r18.c1` | R18/星跃 | **航行** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +8%/级 | 已写回 `Mecha` (`maxSailSpeed`) |  |
| `9174` | `combat.mobility.r18.c2` | R18/反应堆 | **燃料** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +6%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9175` | `combat.mobility.r19.c0` | R19/疾行 | **闪避** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 无敌帧 +0.1s/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9176` | `combat.mobility.r19.c1` | R19/星跃 | **星图** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 跃迁范围 +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9177` | `combat.mobility.r19.c2` | R19/反应堆 | **护盾** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 充能 +8%/级 | 已写回 `Mecha` (`energyShieldRechargeSpeed`) |  |
| `9178` | `CK-mobility-20-0` | R20/疾行 | **音爆** | 关键 | 星契·疾行 (`key.combat.sprint.star`) | 音爆：冲刺产生范围伤害与击退 | 被动：仅标记/描述（音爆范围伤害未实装） | 前置：本系≥19点 |
| `9179` | `CK-mobility-20-1` | R20/星跃 | **群星之门** | 关键 | 星契·星跃 (`key.combat.warp.star`) | 群星之门：同星系任意星球跃迁，冷却120秒 | 主动：已接入 CD 状态（跨星跃迁未实装） | 前置：本系≥19点 |
| `9180` | `CK-mobility-20-2` | R20/反应堆 | **零点反应堆** | 关键 | 星契·反应堆 (`key.combat.reactor.star`) | 零点反应堆：核心能量低于50%时回复×3 | 被动：已接入 `CombatKeyRuntime.Tick`（低能<50%回复×3） | 前置：本系≥19点 |
| `9181` | `combat.mobility.r21.c0` | R21/疾行 | **速度** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +6%/级 | 已写回 `Mecha` (`walkSpeed`) |  |
| `9182` | `combat.mobility.r21.c1` | R21/星跃 | **曲速** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +6%/级 | 已写回 `Mecha` (`maxWarpSpeed`) |  |
| `9183` | `combat.mobility.r21.c2` | R21/反应堆 | **上限** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 已写回 `Mecha` (`coreEnergyCap`) |  |
| `9184` | `combat.mobility.r22.c0` | R22/疾行 | **冲刺** | 普通(Max=5*) | 1 点/级 (`talent.point`) | CD -10%/级 | 已接入主动技能 (`CK-mobility-5-0` CD 缩短) |  |
| `9185` | `combat.mobility.r22.c1` | R22/星跃 | **跃迁** | 普通(Max=5*) | 1 点/级 (`talent.point`) | CD -8%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9186` | `combat.mobility.r22.c2` | R22/反应堆 | **回复** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9187` | `combat.mobility.r23.c0` | R23/疾行 | **撞击** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +20%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9188` | `combat.mobility.r23.c1` | R23/星跃 | **能耗** | 普通(Max=5*) | 1 点/级 (`talent.point`) | -8%/级 | 已写回 `Mecha` (`warpKeepingPowerPerSpeed`) |  |
| `9189` | `combat.mobility.r23.c2` | R23/反应堆 | **燃料** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +6%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9190` | `combat.mobility.r24.c0` | R24/疾行 | **闪避** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +0.1s/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9191` | `combat.mobility.r24.c1` | R24/星跃 | **范围** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +10%/级 | 仅聚合(`CombatStatSheet`)，未挂战斗钩子 | 待拍板保留/改版/补钩子 |
| `9192` | `combat.mobility.r24.c2` | R24/反应堆 | **护盾** | 普通(Max=5*) | 1 点/级 (`talent.point`) | +8%/级 | 已写回 `Mecha` (`energyShieldRechargeSpeed`) |  |
| `9193` | `CK-mobility-25-0` | R25/疾行 | **瞬闪** | 关键 | 冠冕结晶·疾行 (`key.combat.sprint.crown`) | 瞬闪：瞬移100米并留下残影，冷却15秒 | 主动：已接入 CD 状态（瞬移100m/残影未实装） | 前置：本系≥24点 |
| `9194` | `CK-mobility-25-1` | R25/星跃 | **曲率跃迁** | 关键 | 冠冕结晶·星跃 (`key.combat.warp.crown`) | 曲率跃迁：跃迁至星图目标，冷却300秒 | 主动：已接入 CD 状态（星图跃迁未实装） | 前置：本系≥24点 |
| `9195` | `CK-mobility-25-2` | R25/反应堆 | **永动核心** | 关键 | 冠冕结晶·反应堆 (`key.combat.reactor.crown`) | 永动核心：能量回复×2、移动与曲速能耗×0.5、护盾充能0耗 | 被动：已接入 `Mecha`+`Tick`（回复×2、能耗×0.5、充能0耗） | 前置：本系≥24点 |

## 六、炼金树（24 节点：17 普通 + 7 关键）

分组：`TS01..06` 面板与连线、`TK01..03` 调合关键、`TA01..06` 品质与特性、`TAK01..02` 特性关键、`TW01..05` 工坊效率与产出、`TWK01..02` 工坊/校准关键。

| 科技ID | 节点ID | 行/分支 | 名称 | 类型 | 当前消耗 | 代码数值/公式 | 实装状态 | 审阅备注 |
|---:|---|---|---|---|---|---|---|---|
| `9196` | `TS01` | 炼金 | **精算描线** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 面板分加成 ×(1 + 4%×级) | 已接入 `QualityEngine` | 作用于填格/提示/连线/满行总板分；`Effect`为空待补文案 |
| `9197` | `TS02` | 炼金 | **连锁直觉** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 连线奖励 ×(1 + 10%×级) | 已接入 `QualityEngine` | 向下取整；`Effect`为空待补文案 |
| `9198` | `TS03` | 炼金 | **同调铭刻** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 提示格匹配 ×(1 + 15%×级) | 已接入 `QualityEngine` | 向下取整；`Effect`为空待补文案 |
| `9199` | `TS04` | 炼金 | **触媒亲和** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 触媒固定加成 +2/级 | 已接入 `QualityEngine` | 仅开启触媒时生效；`Effect`为空待补文案 |
| `9200` | `TS05` | 炼金 | **余晖精算** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 满行/满列额外 +1/级 | 已接入 `QualityEngine` | 每条满行或满列；`Effect`为空待补文案 |
| `9201` | `TS06` | 炼金 | **精算余量** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 额外产出计数 +1/级 | 已接入 `QualityEngine` | `min(2, (满行列+级)/3)`；`Effect`为空待补文案 |
| `9202` | `TA01` | 炼金 | **精料直感** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 材料基础品质 ×(1 + 2%×级) | 已接入 `QualityEngine` | 加权均值后加成；`Effect`为空待补文案 |
| `9203` | `TA02` | 炼金 | **特性增效** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 品质特性百分比 +3 点/级 | 已接入 `QualityEngine` | 仅最终含品质特性时生效；`Effect`为空待补文案 |
| `9204` | `TA03` | 炼金 | **普适提纯** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 特性后额外 +1%/级（基于 Q1） | 已接入 `QualityEngine` | 向下取整；`Effect`为空待补文案 |
| `9205` | `TA04` | 炼金 | **雾纹研读** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 含黑雾材料时品质 +2/级 | 已接入 `QualityEngine` | 任意黑雾载体即触发；`Effect`为空待补文案 |
| `9206` | `TA05` | 炼金 | **融合精修** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 发生特性融合时 ×(1 + 2%×级) | 已接入 `QualityEngine` | `FusionCount≥1`；`Effect`为空待补文案 |
| `9207` | `TA06` | 炼金 | **三相解析** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 最终≥3 种特性且含品质词条时 +1 点/级 | 已接入 `QualityEngine` | 叠加到 `PEffective`；`Effect`为空待补文案 |
| `9208` | `TW01` | 炼金 | **工序熟稔** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 自动调合周期耗时 -4%/级（下限 25%） | 已接入工坊自动循环 | 仅影响自动，不影响手动；`Effect`为空待补文案 |
| `9209` | `TW02` | 炼金 | **余热回收** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 自动调合功耗 -5%/级（下限 25%） | 已接入工坊自动循环 | 仅影响自动，不影响手动；`Effect`为空待补文案 |
| `9210` | `TW03` | 炼金 | **库存调度** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 工坊自管库存单格堆叠上限 +8/级 | 已接入工坊存取 | 基线 100；`Effect`为空待补文案 |
| `9000` | `TW04` | 炼金 | **分装增效** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 自动完成积累 +级/次，每满 10 额外产 1 | 已接入工坊自动循环 | 事务式防丢失；手动不累加；`Effect`为空待补文案 |
| `9211` | `TW05` | 炼金 | **终检打磨** | 普通(Max=5*) | 1 点/级 (`talent.point`) | 最终品质平加 +2/级 | 已接入 `QualityEngine` | 封顶受 `#9219`（100→999）制约；`Effect`为空待补文案 |
| `9212` | `TK01` | 炼金 | **元素调律** | 关键 | 调律结晶 (`key.alch.tuning_crystal`) | 解锁「元素调律」（改变已放组件元素，保留星结） | 已接入调合工作台 | TS01≥2, TS03≥1；`Effect`为空待补文案 |
| `9213` | `TK02` | 炼金 | **星结赋形** | 关键 | 星结凝露 (`key.alch.starlink_dew`) | 解锁「星结赋形」（将已放组件全部格设为星结） | 已接入调合工作台 | TS02≥2, TS04≥1；`Effect`为空待补文案 |
| `9214` | `TK03` | 炼金 | **追加投入** | 关键 | 余槽晶核 (`key.alch.extra_slot_core`) | 解锁「追加投入」（额外配料槽 +1） | 已接入调合工作台 | TS04≥2, TS05≥1；`Effect`为空待补文案 |
| `9215` | `TAK01` | 炼金 | **四相心裁** | 关键 | 四相心砂 (`key.alch.tetragon_sand`) | 解锁「四相心裁」（特性槽上限 3→4） | 已接入 `AlchemyWorkshopEngine` | TA02≥2, TA05≥1；`Effect`为空待补文案 |
| `9216` | `TAK02` | 炼金 | **深融定律** | 关键 | 融相秘典 (`key.alch.fusion_codex`) | 解锁「深融定律」（融合深度 1→2） | 已接入 `AlchemyWorkshopEngine` | TAK01 已解锁, TA05≥2；`Effect`为空待补文案 |
| `9217` | `TWK01` | 炼金 | **自动调合** | 关键 | 自驱机括 (`key.alch.auto_gear`) | 解锁「自动调合」（允许工坊武装自动方案） | 已接入 `AlchemyWorkshopComponent` | TW01≥1, TW02≥1；`Effect`为空待补文案 |
| `9218` | `TWK02` | 炼金 | **定向校准** | 关键 | 校准棱镜 (`key.alch.calibration_prism`) | 解锁「定向校准」（校准台锁定 α/β/γ/δ 模板） | 已接入 `CalibrationStation` | TW04≥2, TW05≥1；`Effect`为空待补文案 |

---

## 七、待审阅决策清单（你可以直接按编号回复修改意见）

1. **普通节点等级上限**：统一改回 **`MaxLevel = 3`**（与文案/80点经济匹配），还是保留 **`MaxLevel = 5`**（需同步重算各节点每级数值与总点数）？
2. **80 点经济分配节奏**：当前 25 行战斗树若走到底至少需 24 点，再加炼金树 17 个普通节点（若 3 级共 51 点、5 级共 85 点），你希望玩家在毕业时能点满“**1 条战斗专精 + 大半炼金**”，还是增加点数上限/下调行前置门槛？
3. **“仅聚合未挂钩子”的普通节点处理方式**：对于火焰燃烧、反伤、护盾爆发、冲刺撞击、击杀回能、战斗无人机加成等尚未接原生战斗补丁的节点，你是想**保留并分批补齐原生补丁**，还是**精简合并**为现有已写回的稳定数值属性？
4. **位移与召唤类主动技能取舍**：`CK-fire-20-2`（12架临时无人机）、`CK-fire-25-0`（日冕裁决光束）、`CK-mobility-5-0/10-1/20-1/25-0/25-1`（冲刺/折跃/星图跃迁）是否保留并投入原生实体/位移开发，或改为纯数值/短时 Buff？
5. **主动技能热键与描述文案**：是否维持 **`Alt+1..5`**（可改为可配置 KeyCode），并统一清理文案里旧的 `(R)` / `Shift`？
6. **炼金树 24 节点文案与数值**：确认 `QualityTuning.Default` 与 `WorkshopTalentPolicy` 的当前系数（如 `TS01 +4%/级`、`TW01 -4%/级 保底25%`、`TW05 +2/级`）是否满意，批准后我将把 24 条公式正式回填进 `TalentArtBindings.Generated.cs` 与游戏内科技说明。
7. **独立科技 `#9219` / `#9220` 成本调整**：`#9219`（品质上限 999）目前消耗 1 点 `talent.point` 且无前置，是否增加前置（如 `TW05≥2`）或改为材料研究？`#9220`（校准棱镜解析）目前固定要求 **MK-I 稀有·光子长矛 α**，是否改为任意稀有装备？
8. **过强/边界节点数值核查**：如 `CK-mobility-15-2`/`25-2` 均使护盾充能耗归零、`combat.fire.r16.c2`/`r21.c2` 等在 `5+3=8` 级时数值叠加过高、以及 `TS06`（额外产出）与 `TW04`（自动多产）是否需要增加软上限。
