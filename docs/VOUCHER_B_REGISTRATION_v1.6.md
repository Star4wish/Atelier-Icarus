# B 阶段 28 条凭证过渡配方注册 — 实现与验收（v1.6，2026-12-21 第140轮）

> 用户最终路线：凭证先 B（原版制造台/组装机可执行的原生过渡配方）再 A（炼金工房凭证配方）。本文件记录 28 条候选 B 配方**全部注册为真实原生配方**及门控接线。
> 状态：**28/28 条 B 过渡配方已注册（44/44 配方网格无重复）；9 冠冕受 999 品质科技门控、校准棱镜受棱镜解析研究科技门控、融相秘典保留真实精英雾核输入；尚未做原生 UI 点击制造/拾取与真实玩家获取闭环验收。** 数值仍是过渡草表，非定稿；不是完整可玩版本。

## 1. 实现内容（源码入口）

- `src/Atelier-Icarus/RecipeRegistration.cs`
  - 布局：`ExpectedRecipeCount=15`（装备装配）+1（校准台）+`VoucherRecipeCount=28` = **44 格**（`SharedRecipeCellCount=44`），`VoucherRecipeStartIndex=17`；棱镜保持原格 `PrismRecipeCellIndex=16`（r8c1=3801，GridIndex 不漂移）；其余 27 条按 `VoucherTransitionCatalog.All` 顺序填格 `r1c1..r1c14, r2c1..r2c14, r3c1..r3c4`（不碰既有 17 格）。`VoucherCellIndex(stableKey)` 是唯一映射；`ValidateLayout` 校验 1..8×1..14 且 44 格唯一。
  - `RegisterVoucherRecipes(data, tab)`：对 `VoucherTransitionCatalog.All` 28 条逐一 `data.CreateRecipe(spec.StableKey, ERecipeType.Assemble, spec.Seconds*60, NameKey)`，`.TimeSpend(spec.Seconds*60).Handcraft(true).Productive(true).Grid(tab, row/col)`，输入把 `VanillaItemId`/`LocalItemKey` 原样交给 DSPCore 解析，输出 `spec.OutputItemId`×1；描述 key 写入 `proto.Description`。
  - 解锁路由（`.UnlockByTech(...)`）：
    - `RequiresQualityCap999Tech`（9 冠冕）→ 稳定键 `talent-quality-cap-999`（9219）
    - `ResearchUnlockConsumesRareVariant`（1 校准棱镜）→ `tech-alch-prism-research`（9220）
    - 其余 18 条（3启明灵露 + 9星契 + 调律/星结/余槽/四相/自驱 + 融相秘典）→ 原版科技 `1001`（与装备/校准台制作配方相同）
  - 注册期断言：28 条稳定键唯一；棱镜专属稀有变体研究门控只允许出现在 `voucher-b.alch.twk02`；质量上限门控只允许出现于 `.crown` 凭证；融相秘典必须保留 `carrier.elite.echo` 与 `carrier.elite.crystal` 两个真实本地物品输入；未知工控/输入直接抛错。
  - 文本：`VoucherRecipeName` / `VoucherRecipeDescription` 统一由 `VoucherTransitionCatalog` + 真实物品名生成，命名带 `（过渡）` / `(Transitional)`，说明标注“【B阶段过渡配方，数值非定稿】”、输入→输出、耗时及门控（冠冕：999科技完成前锁定且无Boss掉落；棱镜：9220研究完成前锁定且消耗1件真实稀有变体；秘典：固定真实精英雾核，不耗Boss源质/校准数据；其余：随1001解锁）。不新增物品/图标。
  - PostLoad 新审计 `DescribeVoucherRuntime(ctx)`（并填充 `VoucherRuntimeIds`）：校验 28 条实际 `GridIndex`、解析后的 `Items/ItemCounts` 与 `Results/ResultCounts` 与 catalog 完全一致、`TimeSpend == Seconds*60`、`Handcraft`、`Type==Assemble`、解锁归属（按首选ID 1001/9219/9220 查找，避免依赖更晚执行的 `ResolveRuntime`），并校验 9219 的 `UnlockRecipes` 数=9、9220=1；返回 `voucherRecipes=28/28;unlockTech1001=18;unlockTech9219=9;unlockTech9220=1;invalid=0; ...`。
  - `AuditFinalRecipeTabs` 把 28 条 voucher 一并检查最终 `GridIndex`，`oursChecked=44/44`。
- `src/Atelier-Icarus/TalentTechRegistration.cs`
  - `SyncPrismResearchCompletion` 泛化为 **`SyncIndependentTechCompletions(history)`**：对 9219 与 9220 两个独立原生 maxLevel=1 科技，在 `curLevel>=maxLevel` 时遍历其原生 `UnlockRecipes`，缺失的调用原生 `GameHistoryData.UnlockRecipe(recipeId)`，并将已完成的当前队列项出队（`RemoveTechInQueue`/`PauseTechQueue`），日志 `[QUALITY_CAP_999]/[PRISM_RESEARCH] EFFECTIVE-COMPLETION ... unlockedRecipes=N/M; dequeueCompletedEntry=...`。
  - 由此 9 冠冕在 9219 完成后自动解锁（首次 0→1 不触发原生 `UnlockRecipes` 的缺陷同样被规避，且防再次扣料）；未完成时 `RecipeUnlocked=false` 保持锁定。
- `src/Atelier-Icarus/Plugin.cs`
  - PostLoad 增加 `Voucher recipes at PostLoad` 日志；`Content` 日志更新 `recipes=15+28voucher+1station`。
  - 新增默认 false 的 `Debug.VoucherBRegistrationSelfTest`：检查 28 条配方 schema/输入输出/网格/解锁归属 18/9/1、融相秘典真实精英雾核输入、棱镜保持锁定；在内存中把 9219 置未完成并移除冠冕 `recipeUnlocked` → 校验 9 冠冕锁定 → 调 `SyncIndependentTechCompletions` 仍锁定 → 置 9219 完成 → 同步后 9 冠冕解锁 → 恢复 9219 及 `recipeUnlocked` 并验证回锁。

## 2. 数据（B 过渡草表，非定稿，来自 VOUCHER_B_FIRST_DEVIATION_PLAN_v1.3 §7）

| 组 | 稳定键/数量 | 输出 | 输入 | 秒 | 解锁科技 |
|---|---|---:|---|---:|---|
| 启明灵露×3 | `voucher-b.{fire,survival,mobility}.dawn` | `key.combat.<tree>.dawn` | 铁块1101×10＋铜块1104×10＋石墨1109×2 | 4 | 1001 |
| 星契×9 | `voucher-b.combat-<branch>-star` | `key.combat.<tree>.star.<branch>` | 钢材1103×8＋高纯硅块1105×5＋电动机1203×2 | 6 | 1001 |
| 冠冕结晶×9 | `voucher-b.combat-<branch>-crown` | `key.combat.<tree>.crown.<branch>` | 钛合金1107×12＋处理器1303×4＋金刚石1112×2＋棱镜1111×2 | 12 | **9219 完成** |
| 调律结晶 | `voucher-b.alch.tk01` | `key.alch.tuning_crystal` | 1101×8＋1104×8＋1109×2 | 4 | 1001 |
| 星结凝露 | `voucher-b.alch.tk02` | `key.alch.starlink_dew` | 1105×6＋电路板1301×3＋玻璃1110×2 | 4 | 1001 |
| 余槽晶核 | `voucher-b.alch.tk03` | `key.alch.extra_slot_core` | 1103×6＋1203×2＋1112×1 | 6 | 1001 |
| 四相心砂 | `voucher-b.alch.tak01` | `key.alch.tetragon_sand` | 1110×6＋1111×2＋钛块1106×2 | 6 | 1001 |
| 自驱机括 | `voucher-b.alch.twk01` | `key.alch.auto_gear` | 1103×6＋1301×3＋1203×2 | 6 | 1001 |
| 校准棱镜 | `voucher-b.alch.twk02` | `key.alch.calibration_prism` | 1303×2＋1112×2＋1107×4 | 8 | **9220 完成** |
| 融相秘典 | `voucher-b.alch.tak02` | `key.alch.fusion_codex` | 1303×2＋1107×6＋**carrier.elite.echo×1＋carrier.elite.crystal×1** | 10 | 1001（输入固定真实精英雾核） |

## 3. 构建与实机证据（分层）

### 3.1 构建/Core（离线）
- `tools/build-and-test.ps1`：Core **550 通过 / 0 失败**（本轮未增 Core 测试；28 条 catalog/门控数据断言沿用上轮 3 条 + 既有 28 条断言）；Release 插件 **0 警告 / 0 错误**。
- Release=部署：
  - `Atelier-Icarus.dll` 2,415,616 B SHA256 `634277C3C9EC2BCFF36C146147E58522DDB06B17A9702816BE3288809249E927`
  - `Atelier-Icarus.Core.dll` 81,408 B SHA256 `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868`（Core 源码本轮未改）
- 施工日志 `docs/build-and-test-latest.log`。

### 3.2 实机运行 1：自检（PID 24336，`Debug.VoucherBRegistrationSelfTest=true`；04:10–04:16 中段）
- PostLoad：`Voucher recipes at PostLoad: voucherRecipes=28/28;unlockTech1001=18;unlockTech9219=9;unlockTech9220=1;invalid=0`（逐条见日志，含 dawn#9024/star#9785/crown#9339/棱镜#9091/秘典等；`io=True`、`time` 匹配、`hand=True`、`icon=True`、`not1001=True`）。
- `[RecipeTabs] tabSlot=3;tabId=atelier-materials;oursChecked=44/44;expectedCells=[r1c4=3104,...,r8c1=3801,r1c1=3101,...,r3c4=3304];pageRecipeCount=44;pageDuplicates=0;allRecipeDuplicates=0`。
- `[VoucherBRegistrationTest] PASS schemaOk=28/28;gridUniqueInTab=28;unlock1001=18(expect18);unlock9219=9(expect9);unlock9220=1(expect1);crownGateCount=9;prismGateCount=1;codexEliteRealInputs=1;crownLockedBefore=True;crownLockedWhenIncomplete=True;crownUnlockedAfterTechComplete=True;prismStaysLocked=True;crownsRestoredToOriginal=True;prismRestored=True;restoredCapCur=0/1;nativeSyncUsed=true;problems=0;inventoryMutation=false;persistentRareMarker=none`。
- 归档 `LogOutput-20261221_041625-final-pid24336.log`；摘录 `docs/runtime-voucher-b-selftest-v1.6.log`（8行）。

### 3.3 实机运行 2：正常配置（PID 22904，全部 Debug/UI 开关 false；04:17–04:19）
- `Voucher recipes at PostLoad: voucherRecipes=28/28;unlockTech1001=18;unlockTech9219=9;unlockTech9220=1;invalid=0`；`[RecipeTabs] oursChecked=44/44;pageRecipeCount=44;pageDuplicates=0;allRecipeDuplicates=0`。
- `[SaveCompatibility] COMPATIBLE ownedNativeStates=221/221`；`[NativeTalentSnapshot] REV 1 ... qualityCap999=0;qualityCap=100;prismResearch=0`；Harmony 显式安装仍 `CanEnqueueTech=2/2;CanEnqueueTechIgnoreFull=2/2;TechUnlocked=1/1;KillEnemyFinally=1/1;KillEnemyFinal=1/1`；无 `[VoucherBRegistrationTest]`、无模块 Error/Exception；仅原有加载期瞬态 INCOMPATIBLE 警告 1 条。
- 归档 `LogOutput-20261221_041910-final-pid22904.log`；摘录 `docs/runtime-voucher-b-normal-v1.6.log`（6行）。
- 结束：DSPGAME 进程 0；Atelier 配置无任何 `= true`；Release 与部署哈希一致。

## 4. 边界与未完成（禁止夸大）

1. **未做真实 UI 制造/试做验证**：自检验证配方原型、解锁表、`RecipeUnlocked` 门控切换与网格；没有在原生合成器/制造台/手搓 UI 用物理点击制作任何一条凭证，也没有截图；原版制造台是否接受这 28 条 `ERecipeType.Assemble` 配方的完整实机生产流程（供料→产物入包）未验证（本次只到配方/解锁/网格层）。
2. **B 数值未定稿**：所有耗量/秒数来自 §7 草表；9 冠冕与棱镜门控已接，最终数值/稀有度范围/具体变体待定稿后可调；A 阶段（炼金工房凭证配方）未做。
3. **玩家自然获取闭环未完成**：28 条凭证配方已注册，但普通黑雾/精英/Boss 自然掉落到真实背包的事件源仍未接入；材料中 3 种精英雾核（`carrier.elite.echo/crystal` 等）与装备变体也依赖尚未打通的正常获取链；不得宣称玩家已能正常造出全部凭证。
4. **配方解锁依赖原生 `recipeUnlocked`**：冠冕由 9219 完成同步解锁（`SyncIndependentTechCompletions`），棱镜由 9220 同步解锁；任何外部直接调用 `UnlockRecipe`/改存档可绕过（非本MOD路径）。`SyncIndependentTechCompletions` 仅在存档兼容时 Update 执行，若完成状态由外部写入而不经过本 MOD 的 Update（正常不会）需等下一次 Update。
5. **44 格密度**：当前实机 `pageRecipeCount=44` 均为本MOD且页内/全表重复0；新增格占用同页 r1..r3 大量格，若未来其它 MOD 也往同一页写 raw `3xxx` 配方可能碰撞，需在每次增改后重跑 `AuditFinalRecipeTabs`。
6. **自检范围**：`VoucherBRegistrationSelfTest` 只临时切换 9219 的 TechState/`recipeUnlocked` 冠冕 9 条并恢复，TECH 9219 本身的真实原生研究扣料仍未在本轮重测（上轮为内存切换）；不动常规 UI/背包。
