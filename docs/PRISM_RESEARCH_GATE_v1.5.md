# 校准棱镜研究解锁与真实稀有变体消耗 — 实现与验收（v1.5，2026-12-21 第139轮）

> 用户最终澄清：**不建“曾产出稀有变体”持久标记**；改为解锁校准棱镜配方的研究科技，在研发成本中**实际消耗真实稀有变体**，完成后才解锁配方；不得只留候选 flag 或偷偷绕过。
> 本轮状态：**已注册独立原生研究科技（9220）与 1 条受其锁定的过渡棱镜配方（B 阶段 1/28），实机通过原生研究真实扣 1 件稀有变体并解锁/恢复配方门控；其余 27 条 B 凭证配方仍未注册。**

## 1. 过渡设计（数值/范围非定稿，均可在后续调整）

- **研究科技**（`CalibrationPrismResearchPolicy` + `TalentTechRegistration`）
  - 稳定键 `tech-alch-prism-research`，名称「校准棱镜解析 / Calibration Prism Analysis」，首选/运行时 ID **9220**（紧接 9219），原生升级页 `page1`、`AsUpgrade`、`LabTech=false`、`MaxLevel=1`、`Level=0`、无 `PreTech`、`Published=true`、`IsHiddenTech=false`、位置 `(30.7, 25.0)`、图标复用 `tech_key_directional_calibration.png`。
  - **过渡期研究成本**：`CostItem("gear.photon_lance.mk1.rare.tpl0", 30)` + `HashNeeded=120` → 按 DSPCore 原生成本公式 `120*30/3600 = 1` 件真实物品。对应真实稀有变体：**MK-I稀有·光子长矛（模板α）**（`GearCatalog` 真实注册的 180 变体之一：Rarity=Rare, Mark=1, Template=0, Base=photon_lance）。具体变体/稀有度范围/数量为透明过渡选择，非定稿。
  - 无独立稀有标记：完成状态只存在原生 `TechState`（`curLevel>=maxLevel`）。
- **过渡配方（B 阶段，1/28）**
  - 稳定键 `voucher-b.alch.twk02`（沿用 `VoucherTransitionCatalog` 候选），显示名「校准棱镜（过渡）/ Calibration Prism (Transitional)」，描述带“过渡配方，数值非定稿”。
  - 输入：处理器 `1303`×2 + 金刚石 `1112`×2 + 钛合金 `1107`×4 → 产出 `key.alch.calibration_prism`×1；`ERecipeType.Assemble`、`Handcraft=true`、`Productive=true`、480 ticks（8 秒）。
  - 页签/格子：共享动态页签（`TabSlot`）**r8c1**（上一轮 16 格：装备装配 15 + 校准台 1；本轮 `SharedRecipeRows/Columns` 扩为 17 格）。`RecipeTabs` 审计 `oursChecked=17/17;pageRecipeCount=17;pageDuplicates=0;allRecipeDuplicates=0`。
  - 解锁只绑定 9220：配方 `.UnlockByTech("tech-alch-prism-research")` 且科技 `.UnlockRecipe("voucher-b.alch.twk02")`；`TechProto.UnlockRecipes=[#9091]`，不在科技 1001 解锁表中。`VoucherTransitionCatalog` 棱镜条目新增 `UnlockTechStableKey` / `ResearchCostItemStableKey` 并与 `CalibrationPrismResearchPolicy` 一致（Core 测试锁定）。
- **原生 maxLevel=1 的完成同步（新增受控逻辑，非新 Harmony 补丁）**
  - 反编译原版 `GameHistoryData.AddTechHash` + `MechaLab.GameTick` 证实：`Level=0, MaxLevel=1` 的科技在 `curLevel 0→1` 时既不置 `unlocked`、不调用 `UnlockRecipes`，也不 `DequeueTech`；若不处理，配方不会解锁且当前科技会继续研究再次消耗第二件稀有变体。
  - `AtelierTalentTechRegistration.SyncPrismResearchCompletion(history)` 在 `Plugin.Update` 且存档兼容时调用：当 9220 `curLevel>=maxLevel` 且配方未在 `recipeUnlocked` 时调用原生 `history.UnlockRecipe(9091)`；若 `currentTech==9220` 则将其从队列移除/停队列，避免额外消耗。仅写原生派生状态，不写额外持久标记。
- **同步项**
  - `AtelierSaveCompatibility`：原生状态基线 220→**221**（219 天赋 + 9219 + 9220）；完整 219 档缺 9219/9220 时分别仅补建零进度状态（`EnsureQualityCapZeroState` / `EnsurePrismResearchZeroState`），缺任一 219 状态则保持 INCOMPATIBLE 且不补建。
  - `IsOwnedTechId` 纳入 9220：研究 9220 完成不返科研 XP（+100 排除），满级后 `IsOwnedTechAtCap` 拒绝再入队。
  - `AtelierNativeTalentSnapshot`：新增 `PrismResearchCompleted`，签名含 `PRISM:<0|1>`，日志 `owned=219+2(...);prismResearch=0|1`；Interop `talent.native.snapshot PRISM_RESEARCH` 可查。
  - 旧 206 机甲替换白名单不变（9220 不在其中；注册时断言）。

## 2. 构建与实机证据（分层）

### 2.1 构建/Core（离线）
- `tools/build-and-test.ps1`：Core **550 通过 / 0 失败**（上一轮 547 + 本轮 3 条：棱镜配方绑定研究科技/成本键唯一；真实变体解析与 `120*30/3600=1` 成本；`RecipeLockedUntilResearch` 锁定/解锁与仅一条被标记配方）。
- Release 插件 **0 警告 / 0 错误**；Release=部署：
  - `Atelier-Icarus.dll` 2,403,328 B SHA256 `2BE81BE11AA186EC0C5C04E31F7B99297BAD8DEAEE8C2A923A4C7CD92D8BE955`
  - `Atelier-Icarus.Core.dll` 81,408 B SHA256 `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868`

### 2.2 实机运行 1：自检（PID 21352，`Debug.CalibrationPrismResearchSelfTest=true`；03:58–04:00）
- DSPCore：`Applied Data proto 9220 ateliericarus.tech.alchprism.name to TechProto at index 536`。
- `[TalentTechSpike]`：`owned=219/219;...;qualityCap999Tech=#9219;qualityCapOk=True;prismResearchTech=#9220;prismRecipe=#9091;prismResearchOk=True;independentTechs=2;invalid=0;...;prismResearch=preferred#9220/runtime#9220/page1/max1/noPrereq/cost=gear.photon_lance.mk1.rare.tpl0#10374;unlocksRecipe=voucher-b.alch.twk02#9091`。
- `[SaveCompatibility]`：加载初期瞬态 INCOMPATIBLE → `COMPATIBLE ownedNativeStates=221/221 (219 talents + qualityCap999#9219 + prismResearch#9220)`。
- `[CalibrationPrismResearchTest] PRESTART`：`techId=9220;recipeId=9091;variantId=10374;techOk=True;recipeOk=True;recipeLockedBefore=True;nativeCanEnqueue=True;stateCur=0/1;preTechs=0;preTechsImplicit=0;variantLoaded=1(orig=0);recipeUnlockRecipes=[9091]`。
- `STARTED currentTech=9220;queue=[9220,0,...];stateCur=0`。
- `[PrismResearch] EFFECTIVE-COMPLETION techId=#9220 cur=1/1; unlockedRecipe=#9091; dequeueCompletedEntry=True; source=nativeTechStateCurEqualsMax; noExtraItemConsumed=true`。
- `[CalibrationPrismResearchTest] PASS observedCurLevel=1;observedMaxLevel=1;observedUnlocked=False;variantLoaded=1→0;variantConsumed=1;expectedConsumed=1;labVariantAtDone=0;recipeLockedBefore=true;recipeUnlockedAtCompletion=True;recipeLockedAfterRestore=True;persistentRareMarker=none;...;restoredTechCur=0;restoredVariantInv=0;restoredSize=144/144;restoredCurrent=0;nativeManualRoute=true`。
- `[RecipeTabs]`：`tabSlot=3;tabId=atelier-materials;oursChecked=17/17;...r8c1=3801];pageRecipeCount=17;pageDuplicates=0;allRecipeDuplicates=0`。
- 归档：`DSP-MPD-runtime-debug/logs/LogOutput-20261221_040051-final-pid21352.log`；摘录 `docs/runtime-prism-research-selftest-v1.5.log`（12行）。

### 2.3 实机运行 2：正常配置（PID 26356，全部 Debug/UI 开关 false；04:02–04:03）
- `COMPATIBLE ownedNativeStates=221/221 ...`；`[NativeTalentSnapshot] REV 1 ... qualityCap999=0;qualityCap=100;prismResearch=0;...`；`[RecipeTabs] ... oursChecked=17/17;pageRecipeCount=17;pageDuplicates=0`。
- 无 `[CalibrationPrismResearchTest]`、无 `[PrismResearch]` 日志；仅原有加载期瞬时 INCOMPATIBLE 警告 1 条；Harmony 显式安装仍 `CanEnqueueTech=2/2;CanEnqueueTechIgnoreFull=2/2;TechUnlocked=1/1;KillEnemyFinally=1/1;KillEnemyFinal=1/1`。
- 归档：`LogOutput-20261221_040344-final-pid26356.log`；摘录 `docs/runtime-prism-research-normal-v1.5.log`（6行）。
- 结束后：DSPGAME 进程 0；Atelier 配置无任何 `= true`；Release 与部署哈希一致。

## 3. 边界与未完成（禁止夸大）

1. **仅棱镜 1 条 B 配方已注册**：其余 27 条 B 凭证配方（含 9 冠冕需 999 品质科技完成、融相秘典保留固定精英雾核、星契等）尚未注册；不得宣称 28 条 B 完成。
2. **未实机试做配方产出**：本轮验证到原生科技研究扣真实稀有变体、`RecipeUnlocked` 门控与 `TechProto.UnlockRecipes`/配方字段/网格；未在原生制造台/手搓 UI 真实点击制作校准棱镜，也未做原生科技 UI 手键研究与截图（自检通过原生 `EnqueueTech` + `MechaLab`）。
3. **过渡数值待定稿**：仅消耗 1 件具体稀有变体（MK-I稀有·光子长矛模板α；未解锁模板锁定时 T1 校准每次命中概率约 1/8 的随机期望）、棱镜配方耗量/8秒来自 B 草表；最终稀有度范围/数量/具体变体/科技载体/耗量均待用户定稿后可调整（改 `CalibrationPrismResearchPolicy` 常量与配方 spec 即可）。
4. **9220 零进度补建**：与 9219 同一守卫路径；本轮真实 TESTMD 加载仍由原生导入补齐 221 状态（无 BACKFILL 日志），守卫路径未单独以内存删除 9220 的自检复测（9219 分支上轮已测）。
5. `SyncPrismResearchCompletion` 每帧仅做 9220 状态判定的受控同步；若科技被其它机制回退为未完成，不自动从 `recipeUnlocked` 移除（正常玩法无此路径；自检恢复时显式移除以还原基线）。
