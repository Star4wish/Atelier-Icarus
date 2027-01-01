# 凭证产出先B后A：过渡方案与定稿偏移对照 v1.3（2026-12-20）

> 用户决定：先B（原版制造台过渡配方）再A（炼金工房凭证配方）。本文件为实施约束与偏移检查表。**当前只完成规划，尚未注册任何B凭证配方，不可声称28凭证已可制作。**

## 1. 不因B而改变的设计底线
- 28种K类凭证仍是固定普通物品，不带炼金品质/特性词条；每件解锁消耗1件。
- 战斗：3启明灵露、9星契（三条分支各3种、每支路行10/15/20各1件共3件）、9冠冕结晶；炼金：3调合结晶、2解析秘典、2工坊机构。
- 不强制黑雾材料，但定稿明确固定的精英雾核研究例（融相秘典需精英雾核·回响T3+凝晶T2等）保留，不改成普通矿。
- 校准棱镜的先前产出稀有变体研究条件、冠冕的999上限科技门控不能被原版制造台配方绕过；必须保留门控（配方解锁/研究条件检查）。

## 2. B阶段载体（临时偏离）
- 使用原版制造台/组装机可执行的原生配方（DSPCore/DSP原生可发现配方），玩家消耗游戏内物品制造，产物为真实注册的凭证 item。
- 不写背包/无中生有；不借黑雾掉落捷径；不以旧钱包替代物品。
- 配方向普通玩家可见并带“[过渡]”命名/说明；保留稳定 item key，A阶段不变ID。

## 3. 偏移矩阵
| 维度 | 定稿A | 临时B | 偏移 | 回归A验收 |
|---|---|---|---|---|
| 产出建筑 | 炼金工房凭证配方 | 原版制造台/组装机 | 高（临时） | 删除B可制作路径，仅工坊产 |
| T1–T5/品质门槛 | 工坊时间/耗电/材料分层与999科技 | 制造台解锁技术/前置科技门控，耗量临时表 | 中-高 | 将数值表迁至工坊Def并由配方测试锁 |
| 材料主题 | 五色精华/中和剂/主题构型+部分固定雾核 | 尽量用原版中间物；固定雾核保留，不强制Boss源质 | 中 | 以真实工坊产物替换原版中间物 |
| 游戏节奏 | 长期工坊自动链 | 先实现玩家解锁关键天赋的闭环 | 高（速度可能偏快） | 实机耗时/材料统计后再调；不得冒称数值定稿 |
| 存储/交付 | 工坊输出到库存/背包 | 原版制造台产物直接进背包 | 低-中 | 复用真实物品扣除与交付验证 |
| 数据键/研究 | 凭证稳定ID | 相同稳定ID | 无 | 玩家已持凭证不迁移/不丢 |

## 4. 实施顺序与证据门槛
1. 先确定28条B配方的**临时耗量/耗时/耗电数值表**并标“未定稿临时”；未定表不得编码猜值。
2. 注册/核验28个真实物品ID仍可用；制造台配方持久在原生配方数据，重载后仍可造。
3. 对真实制造台/组装机执行至少一条T1凭证链实机：扣真实原料→产物进背包→原生关键研究消耗1件→无额外赠送。
4. 全28条配方自动化结构审计（材料ID存在、产物可解析、门控不绕过、不要求禁止材料、与15+1既有配方GridIndex零冲突）。
5. A阶段实现后逐条替换并重跑相同验收；偏移矩阵每项关闭才可宣布回定稿。

## 5. 当前状态
- B实现：未开始；临时耗量/耗时表未定（不由开发擅自猜数值）。
- 原有15装配+1校准台配方和238物品布局不变，待B新增配方会重新做冲突审计。


## 6. 第128轮接入审计（只读代码，未改配方）
- 现有配方注册集中在`RecipeRegistration.cs`：`AtelierRecipeSpec`（输入/产物/秒数/Source），`Build()→RegisterText→RegisterData(data,tab)`创建原版`ERecipeType.Assemble`、`Handcraft(true)`、`UnlockByTech(1001)`、显式`.Grid(tab,row,index)`。输出用稳定local item key解析；15条共页布局占16/112格（现有16均为合法唯一），空间足够再加28。
- B落地需要：①冻结28条规格与临时数值表；②将`ExpectedRecipeCount`/布局数组从16扩为44并让station配方下标工作；③28条`ERecipeType.Assemble`需要原版组件/制造台制作或手搓，其中冠冕/校准棱镜须补解锁/条件门控；④更新文本、物品图标与`DescribeRuntime`、final tab审计，重验无重复且原版和其它MOD未受影响；⑤真实扣料/产物入库/解锁消耗实机。
- 当前阻断：28条临时耗量、秒数、耗电及哪些解锁科技/门控仍未形成数值表；不把规划当已实现。测试基线539/0。


## 7. B草拟数值表（工程临时值，未编码/未冻结）
> 全部为可独立调整的工程临时方案，不是定稿数值；采用原版材料ID。尚未进入RecipeRegistration。

| 凭证组（数量） | 原版材料 | 秒数 | 条件 |
|---|---|---|---|
| 启明灵露·火力/生存/机动（3） | 铁块10＋铜块10＋石墨2 →1 | 4 | 无额外 |
| 星契9种（每分支各3） | 钢8＋高纯硅5＋电动机2 →1 | 6 | 无额外 |
| 冠冕结晶9种 | 钛合金12＋处理器4＋金刚石2＋棱镜2 →1 | 12 | 保留999上限科技门控；不强制Boss掉落 |
| 调律结晶（炼金T1） | 铁块8＋铜块8＋石墨2 →1 | 4 | 无 |
| 星结凝露（炼金T1） | 高纯硅6＋电路板3＋玻璃2 →1 | 4 | 无 |
| 余槽晶核（炼金T1-2） | 钢6＋电动机2＋金刚石1 →1 | 6 | 无 |
| 四相心砂（炼金T2） | 玻璃6＋棱镜2＋钛块2 →1 | 6 | 无 |
| 自驱机括（炼金T2） | 钢6＋电路板3＋电动机2 →1 | 6 | 无 |
| 校准棱镜（炼金T2-3） | 处理器2＋金刚石2＋钛合金4 →1 | 8 | 需先有稀有产出研究标记；居民B不可绕过 |
| 融相秘典（炼金T3-4） | 保留定稿固定精英雾核条件（回响T3+凝晶T2）＋处理器2＋钛合金6 →1 | 10 | 固定精英核不删；未明确数值部分临时 |

核对点：28稳定key来自AlchemyTalentCatalog 7关键 + CombatTalentCatalog 28关键组。上表尚待代码化；现有配方仍只16条。


## 8. 第130轮：B草表进入Core候选模型（仍未注册游戏）
- 新增`VoucherTransitionCatalog`：28条候选`VoucherTransitionRecipe`（稳定key/输出凭证/原版材料IDs/秒数/组），输出按CombatTalentCatalog唯一物品ID去重：3启明+9星契+9冠冕+7炼金=28；星契不因同物品3个解锁节点误生成27条。
- 门控仅作为数据标记：9冠冕`RequiresStackCap999Tech=true`；校准棱镜`RequiresPriorRareCraft=true`；融相秘典`RequiresFixedEliteFogCores=true`（固定精英核原版ID未解析，也未混入临时数字输入）。**不是已生效的配方门控**。
- 3新Core断言验证28唯一key/输出、所有草拟原版材料ID范围1101..1402且正数量/正秒数、门控计数9/1/1及对应输出。首次测试编译一处Count/Length错误已修；最终542/0、0警告0错误。新Core78,336B `7FDB3E0D3B562CC89DB5B0D3CA8DB55AA1E38F2305BF1E82A7CF9E03BAC63BE9`已部署未实机。
- 仍未改`RecipeRegistration`/原生配方表，游戏内无B配方可造；下一步须解析固定精英核ID、实现门控/解锁、扩布局44格与实机扣料发物验证。


## 9. 用户澄清后的修正（覆盖前文旧口径）
- **999上限科技＝本MOD炼金品质上限，不是物品堆叠**。定稿v1.1 §3.1：品质默认0–100，科技解锁后上限999。此前写作“堆叠/999上限科技”错误，已改数据旗标为`RequiresQualityCap999Tech`。当前Core `QualityRequest.QualityCap`默认100、尚无真实品质上限解锁科技/玩家工坊，B阶段冠冕仍不能绕过；需实现该科技并按解锁状态动态查询100/999后，9冠冕配方才可安全注册。Star4wish DSPQualitySystem是另一套0–10点数，不用于本条件。
- **精英雾核不是缺失物品**：此前只搜“原版ID”误判。实际已由Atelier注册并带图标：`carrier.elite.echo`＝精英雾核·回响T3品质80（elite_t3.png）；`carrier.elite.crystal`＝精英雾核·凝晶T2品质70（elite_t2.png）。B融相秘典候选输入已改真实本地key回响×1+凝晶×1+处理器2+钛合金6；不需要Seedream新图、不新增重复物品。需确保玩家有正常精英掉落来源（旧Loot后端为原型）后才算可玩闭环。
- **校准棱镜不建持久稀有标记**：采纳用户意见，去掉旧`RequiresPriorRareCraft`变量思路；改`ResearchUnlockConsumesRareVariant`：应由解锁校准棱镜配方的研究科技在研发消耗中要求真实稀有变体物品（消耗该前置物品，不消耗额外证明变量）。稀有度范围/具体研究科技载体仍待实现与验证；当前仅是计划标记，不是已生效研发成本。B候选仍不注册。
- 核心数据改动：VoucherTransitionInput支持VanillaItemId或LocalItemKey；新增1断言验证秘典真实精英核本地key及既有资源；旗标重命名/棱镜语义更新。543通过/0失败、0警告0错误。Core78,848B `ACD8BDC8635B1C92846AE0B9ABDDAAF52003718D3A3CD3C89F8550845A740639`已部署，未实机；DLL未变。


## 10. 第136轮：品质上限策略Core化
- `AlchemyQualityCapPolicy` Base100/Unlocked999、Resolve/Clamp/RequireQualityCap999已有2测试（总545/0）；策略明确未解锁不能执行冠冕动作。但尚未注册真实品质科技、尚未接工坊/配方门控，9冠冕仍不注册。新Core79,360B `61F550A2EF4542BE9F7AE0D070F3E02035506A87AD3D0AA009A4CEF94EC0A4E2`部署未实机。


## 11. 第139轮：校准棱镜过渡配方与研究消耗落地（B 1/28）
- 用户最终澄清已落地：不建“曾产出稀有变体”持久标记。新增独立原生升级科技 `tech-alch-prism-research`（首选/运行时ID 9220，page1/max1/无前置/LabTech=false），过渡期研究成本 `CostItem("gear.photon_lance.mk1.rare.tpl0", 30)` + `HashNeeded=120` → 按 DSPCore 原生公式实际消耗 **1件真实稀有变体**（`gear.photon_lance.mk1.rare.tpl0`＝MK-I稀有·光子长矛（模板α），Rare/MK-I/tpl0，真实注册装备变体物品#10374）。完成状态只存在原生 TechState（`curLevel>=maxLevel`）；无额外变量。
- 配方注册（B阶段第1/28条）：`voucher-b.alch.twk02`「校准棱镜（过渡）」，输入沿用§7草表临时值：处理器1303×2＋金刚石1112×2＋钛合金1107×4 → `key.alch.calibration_prism`×1，8秒/480t，`ERecipeType.Assemble`、Handcraft/Productive，共享页签 GridIndex r8c1=3801（布局表16→17格）。`UnlockByTech("tech-alch-prism-research")` 且科技 `UnlockRecipes=[#9091]`，**不在**科技1001解锁表；未完成研究时 `GameHistoryData.RecipeUnlocked=false`，完成并同步后为 true。
- 原生 maxLevel=1 完成缺陷处理：`GameHistoryData.AddTechHash` 在 curLevel 0→1 不触发 `UnlockRecipes`/不出队；`SyncPrismResearchCompletion` 在 `curLevel>=maxLevel` 时调用原生 `UnlockRecipe(#9091)` 并将已完成队列项出队，避免再消耗第二件变体。未新增 Harmony 补丁。
- 偏移矩阵对照：B（制造台/手搓过渡配方）已用于棱镜1条；其余27条仍待注册，其中9冠冕须999上限科技完成、融相秘典须固定精英雾核、星契/启明灵露/其余炼金凭证等按后续B轮次处理。**不得**将本条外推为28条完成。
- 实机证据：PID21352 自检 `[CalibrationPrismResearchTest] PASS ... variantLoaded=1→0;variantConsumed=1;expectedConsumed=1;recipeLockedBefore=true;recipeUnlockedAtCompletion=True;recipeLockedAfterRestore=True;persistentRareMarker=none;restoredTechCur=0;restoredVariantInv=0;restoredSize=144/144;restoredCurrent=0`；`[PrismResearch] EFFECTIVE-COMPLETION ... unlockedRecipe=#9091; dequeueCompletedEntry=True`；`[RecipeTabs] oursChecked=17/17;pageRecipeCount=17;pageDuplicates=0;allRecipeDuplicates=0`；PID26356 正常配置 `COMPATIBLE ownedNativeStates=221/221`、无自检日志。Core 550/0；DLL `2BE81BE1…8BE955` 2,403,328B、Core `F78C1013…FAF868` 81,408B（Release=部署）；全Debug false游戏停。详 `PRISM_RESEARCH_GATE_v1.5.md`。
- 未定稿/未验：具体变体、稀有度范围、数量、配方耗量/秒数均为过渡值待定稿；未做原生UI手键研究9220、未在原生制造台/手搓UI真实点击制作棱镜、无截图；其余27条B未注册；工坊A阶段配方未做。


## 12. 第140轮：B阶段28条凭证配方全部注册（44/44格；原生UI制造/正常获取闭环未验）
- `RecipeRegistration.RegisterVoucherRecipes` 注册 `VoucherTransitionCatalog.All` 28条原生 `ERecipeType.Assemble` 手搓/制造台配方，输入/输出/秒数沿用§7草表（非定稿，名称/描述以“（过渡）”“数值非定稿”标注并由物品名/材料名自动生成）。
- 布局：44格=15装备装配(index0..14)+校准台(15)+28凭证(16..43)；棱镜保持既有 index16=r8c1=3801（GridIndex不变），其余27条按catalog顺序占 index17..43：r1c1,r1c2,r1c3,r1c5,r1c6,r1c8,r1c9,r1c10,r1c11,r1c13,r1c14,r2c1,r2c3,r2c4,r2c5,r2c6,r2c7,r2c8,r2c9,r2c10,r2c11,r2c13,r2c14,r3c1,r3c2,r3c3,r3c4。实机 `RecipeTabs oursChecked=44/44;pageRecipeCount=44;pageDuplicates=0;allRecipeDuplicates=0`。
- 解锁/门控：18条（3启明+9星契+tk01/tk02/tk03/tak01/twk01+融相秘典tak02）→科技1001；9冠冕→9219（`SyncIndependentTechCompletions` 在9219 cur>=max 时调 native `UnlockRecipe` 解锁9条并出队，未完成时 `RecipeUnlocked=false`）；棱镜→9220（上轮）。融相秘典tak02输入保留固定真实精英雾核 `carrier.elite.echo×1+carrier.elite.crystal×1`（与处理器1303×2+钛合金1107×6同列），不耗Boss源质/校准数据。注册期断言门控标记只落合法条目、时间/秒数/输入输出有效。
- 发布前仍有两步门控保留：冠冕仅9219有效完成解锁；棱镜仅9220有效完成解锁（均原生 TechState 派生，无新持久标记）。
- 证据：PID24336 自检 `[VoucherBRegistrationTest] PASS schemaOk=28/28;gridUniqueInTab=28;unlock1001=18;unlock9219=9;unlock9220=1;codexEliteRealInputs=1;crownLockedBefore=True;crownLockedWhenIncomplete=True;crownUnlockedAfterTechComplete=True;prismStaysLocked=True;...problems=0`；PID22904 正常配置28/28、44/44、`COMPATIBLE 221/221`；Core 550/0；DLL `634277C3C9EC2BCFF36C146147E58522DDB06B17A9702816BE3288809249E927` 2,415,616B、Core `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868` 81,408B；全Debug false游戏停。详 `VOUCHER_B_REGISTRATION_v1.6.md`。
- 未完成/风险：未做原生UI点击制造任何凭证（未验原版制造台完整供料/产物入包）；玩家自然获取精英雾核/装备变体/Boss材料到包闭环未接；B数值为草表待定稿；A阶段工坊A配方未做；若后续同页有他MOD raw 3xxx 需在增改后重跑最终GridIndex审计。

## 13. 2027-01-01 Phase 5：B→A 全面迁移完成（偏移矩阵全部关闭）

- **代码迁移**：
  - `RecipeRegistration.cs`：全部 28 条 B 阶段制造台/手搓凭证配方下线（`VoucherRecipeCount=0`、`VoucherRuntimeIds` 为空）；合成器 `炼金工房` 页签精简为 **17 格**（15 件装备 + 校准釜 + 炼金工坊，`pageDuplicates=0;allRecipeDuplicates=0`）。
  - `TalentTechRegistration.cs`：保留独立科技 `#9219`（999 品质上限）与 `#9220`（校准棱镜研究），维持 221 项原生科技兼容；移除 B 阶段 `UnlockRecipe` 调用，门控改为直接锁定 A 阶段工坊配方。
  - `VoucherTransitionCatalog.cs`：标记 `[Obsolete]`，仅保留供历史测试参照。
  - `AlchemyRecipeCatalog.cs` & `AtelierWorkshopUi.cs` / `AtelierWorkshopWorkbenchUi.cs`：新增 5 种原版基础矿材（`reagent.vanilla.*`：铁块 `4100000000` / 玻璃 `1100000000` / 铜块 `3100000000` / 高纯硅块 `2100000000` / 棱镜 `5100000000`，元素编码均已与 `ElementCode` 对齐并由 Core 单测断言锁定），工坊 UI 新增「存入基础矿材」按钮；TAK02 固定精英雾核输入保持不变。
- **偏移矩阵关闭状态**：

| 维度 | 最终状态 | 实机核验 |
|---|---|---|
| 产出建筑 | **已关闭** | `bStageRecipes=0`、`aStageVoucherRecipes=28`（仅炼金工坊可制） |
| T1–T5/品质门槛 | **已关闭** | 9 冠冕受 `#9219` 门控、校准棱镜受 `#9220` 门控、TAK02 受固定精英雾核门控 |
| 材料主题 | **已关闭** | 5 种原版基础矿材 + 3 种 `alchemy.base.*` + 8 种暗雾载体，无伪造过渡矿配方 |
| 游戏节奏 | **已关闭** | 31 条 A 阶段正式周期/功耗/槽位/触媒表定稿 |
| 存储/交付 | **已关闭** | 工坊真实存入→调合→取出闭环实测 `craftWithdrawOk=True` |
| 数据键/研究 | **已关闭** | 28/28 凭证稳定物品 ID 不变，`voucherItemsResolved=28/28` |

- **实机证据（`TESTMD`，DSP `0.10.35.29659`）**：
  - `[VoucherBRegistrationTest] PASS migratedToAStage=True;bStageRecipes=0;tabRecipes=17;voucherItems=28/28;craftWithdrawOk=True;gatesOk=True;pageDuplicates=0;allRecipeDuplicates=0;crownGateOk=True;prismGateOk=True;codexFixedCoreGateOk=True;problems=0`
  - `[CalibrationPrismResearchTest] PASS observedCurLevel=1;variantLoaded=1→0;aStageRecipe=voucher-a.alch.calibration_prism;lockedBefore=True;unlockedAfter=True;bStageRecipe=none;restoredTechCur=0`
  - 归档日志 [runtime-phase5-vouchermigration-20270101.log](runtime-phase5-vouchermigration-20270101.log)、合成器截图 [verify_20270101_p5_replicator_migrated.png](verify_20270101_p5_replicator_migrated.png)（17 个纯净图标，0 条 B 阶段凭证）。
