# 炼金工坊核心切片：自管库存 + 确定性手动调合引擎 + 插件持久化/原生快照接线（v1.7，2026-12-21 第141轮）

> 第4轮切片目标：在没有工坊建筑/UI/配方表的当前基线下，先把**工坊主体最底层可运行、可持久化、与原生科技快照连通**的部分落地：自管库存（`AlchemyStack`/`AlchemyInventory`）、确定性手动调合引擎（盘面/特性/品质/额外产出/事务性扣料与产物入库）、插件 AIC2 尾部 `workshopStacks` 持久化与桥接。
> **明确不是完整工坊**：尚无炼金工坊建筑/组件/UI/配方与触媒目录/自动循环（TWK01、TW01–TW04）/真实玩家获取入口；不得将本文件当作“可玩炼金工坊已完成”。

## 1. Core 实现（`src/Atelier-Icarus.Core/AlchemyWorkshop.cs`）

- **`AlchemyStack`**：字段 `ItemId`、`Count`、`Quality`、`Traits`。特性集按 ordinal 去重排序为规范形式；未知特性抛 `ArgumentException`；同一性 = 物品 + 品质 + 特性集合（集合语义，顺序归一）。
- **`AlchemyInventory`**：
  - 同一性只允许**单个堆叠**（合并语义）：`Add(incoming, stackCap, out remainder)` 命中已有同身份堆叠则填满至 `stackCap`，多余作为 `remainder` 返回、绝不拆出重复身份堆叠；无同身份时新建 ≤cap 的堆叠。
  - `CanAdd` 预检容量；`TryConsume(itemId, quality, traits, count)` 仅精确命中同身份且足量才扣减（不足返回 false、不改数量）；`GetCount`/`GetTotalOfItem`/`TotalItems`/`StackKinds`；`ExportSnapshot`/`FromSnapshot`/`ReplaceWith` 供持久化与事务复制。
  - 堆叠上限由调用方传入（TW03 公式归 `WorkshopTalentPolicy.ManagedBufferStackCap`）。
- **`AlchemySynthesisRequest` / `AlchemySynthesisResult` / `AlchemyWorkshopEngine.Execute(inventory, request)`**（纯确定性、手动模式）：
  - 盘面：按 `request.Panel`（`PanelTemplate`）建 `SynthesisBoard`，按 `Placements` 顺序放置 `PieceCode`（含 `Rotation`/`Mirror`/`Row`/`Col`/`CellOnlyOverwrite`），任一片越界/被挡/解析失败即失败；支持显式 `PlanOps`：`ElementTuning`（TK01，要求 `Talents.TK01>0`，否则失败 `TK01_locked`）与 `LinkMorph`（TK02，要求 `Talents.TK02>0`，否则 `TK02_locked`），作用于指定放置片；失败整个请求不被接受。
  - 材料：每个 `Materials` 项带 `Id/ItemId/Quality/Traits`；放置引用其 `MaterialId` 才计入；**至少放置 1 片的材料才参与品质/特性并在成功时被消耗**（消耗数量=该材料对应的放置片数）；未放置材料既不贡献品质/特性也不扣库存（对应定稿“至少放1片才贡献”）。库存不足立即失败 `insufficient_inventory:<id>`。
  - 特性继承：可用特性 = 已用材料特性并集；`SelectedTraits`（如提供，必须全部来自已用材料且去重后不超过上限，否则失败）或 `TraitPriority`/材料顺序的确定性选择；互异特性上限默认 3，`TALENTS.TAK01>0` 时 4（超限默认截断并置 `TraitSelectionTruncated=true`；显式 `SelectedTraits` 超限直接失败）；融合深度默认 1，`TAK02>0` 时 2；经 `TraitResolver.Resolve` 得 `FinalTraits/FusionCount`。
  - 品质：调用 `QualityEngine.Evaluate(QualityRequest)`：`Materials=[MaterialPortion(quality, placedCount)]`、`Board=board.Analyze()`、`Talents=request.Talents`、`FinalTraits`/`FusionCount`、`CatalystActive/CatalystTableBonus` 透传、`DarkFogIngredientUsed = 任一已用材料 ItemId 以 carrier.elite./carrier.boss. 开头`、`QualityCap=request.QualityCap`、`Tuning=QualityTuning.Default`。结果 `Quality=QOut`（已按上限钳制）。
  - 产出：`OutputCount = 1 + Breakdown.ExtraOutputTotal`（正常额外产出 `min(2, floor((fullLines+r_TS06)/3))` + 最终不灭炉心 +1）；产物 `AlchemyStack(ProductItemId, OutputCount, QOut, FinalTraits)`；产物堆叠上限 `WorkshopTalentPolicy.ManagedBufferStackCap(request.BaseStackCap, Talents.TW03)`。
  - 事务性：在库存快照副本（trial）上先扣已用材料、再检 `CanAdd` 并加入产物；任一失败（包括 `output_storage_full`）返回失败且原库存完全不变；成功后 `ReplaceWith` 提交。
  - `AlchemyWorkshopEngine.IsDarkFogIngredient(itemId)` 公开判定。
- **尚无/未定稿**：M 类动态物品目录未定义（引擎与实际请求用任意稳定 `ProductItemId`/材料稳定键）；触媒目录与 7 触媒规则未接入（仅透传 `CatalystActive/CatalystTableBonus`）；自动模式/TWK01、TW01/TW02/TW04 计时供电进度不在此引擎；无真实配方表（RecipeKey 仅透传标识）。

## 2. 插件侧接线

- **AIC2 持久化**（`Plugin.cs` + `TalentPersistence.cs`）
  - `PluginSaveState.workshopStacks`（`List<AlchemyStack>`，`[CoreSaveField("workshop-stacks")]`）。
  - `PluginStateCodec.Export` 在既有 `talentExperience` 之后追加尾部：栈数量、每栈 `ItemId/Count/Quality/特性数/特性`；`Import` 若流已结束则置空列表（兼容旧档），`Reset` 清空。既有存档/旧调试档可继续加载。
- **`AtelierWorkshopHost`**（`src/Atelier-Icarus/AtelierWorkshop.cs`）
  - `Stacks/LoadInventory/SaveInventory`；`ExecuteManual(state, request)`：调用 `AtelierNativeTalentSnapshot.Refresh(GameMain.history)`，`request.Talents` 为空则填正式快照 `AtelierNativeTalentSnapshot.Alchemy`，`request.QualityCap` 强制取快照 `QualityCap`；仅 `Result.Success` 时写回 `state.workshopStacks`（失败不改状态）。
  - `InventoryStatus(state)` 只读摘要；Interop 命令 `com.ateliericarus.mod:workshop.inventory.status`。没有面向玩家的交互入口/建筑/UI。
- **在线自检**：新增默认 `false` 的 `Debug.WorkshopCoreSelfTest`（`Plugin.cs`），在真实游戏内对 `RuntimeTalentState.workshopStacks` 操作并全部恢复：构造 3 个自管材料堆叠（echo 5@80、crystal 3@70、essence 4@60），用同一请求经 `AtelierWorkshopHost.ExecuteManual` 合成；用独立 `QualityEngine` 计算期望；验证库存扣减/产物合并/失败回滚/AIC2 codec 往返/TW05+2 品质/TW03 上限 18/`workshopBatchProgress` 不被手动合成改动/快照原生天赋驱动，最后恢复原栈与 TW05/TW03 TechState。

## 3. 构建与实机证据（分层）

### 3.1 构建/Core 测试（离线）
- `tools/build-and-test.ps1`：Core **565 通过 / 0 失败**（上轮 550 + 本轮 15 条工坊库存/引擎断言）；Release 插件 **0 警告 / 0 错误**。
- Release=部署：
  - `Atelier-Icarus.dll` 2,425,856 B SHA256 `660AF5F4A6977FA1184FB27DFB17FA8572163B50441B5A4E79D312B73CCCB422`
  - `Atelier-Icarus.Core.dll` 95,744 B SHA256 `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`

### 3.2 实机自检（PID 38320，`Debug.WorkshopCoreSelfTest=true`；04:27–04:30）
- 快照日志依次：REV 1（基准 TW05=0/TW03=0）→ REV 2（临时 TW05=1）→ REV 3（临时 TW03=1）→ REV 4（恢复全 0）。
- `[WorkshopCoreTest] PASS quality=90/expected90;outputCount=1;extra=0;traits=[mist_crystal,mist_echo];tw05Base=0;tw05Quality=92;tw03Cap18=18;craft2Merge=True;failAtomic=True;codecRoundtrip=True;batchUntouched=True;manualOnly=true;actualWorkshopBuilding=false;nativeSnapshotTalents=true;restoredStacks=0;restoredTw05Cur=0;restoredTw03Cur=0`。
  - 解读：同一请求经 `AtelierWorkshopHost.ExecuteManual`（使用正式原生快照天赋/品质上限）得到 `QOut=90`，与独立 `QualityEngine` 期望一致；`TW05=1` 时产物品质 92（+2）；`TW03=1` 时 `ManagedBufferStackCap(10,1)=18` 且 18+5 的库存只收 18、余 5；第二次相同合成产物按 identity 合并（`craft2Merge=True`）；第三次缺料失败且库存不变（`failAtomic=True`）；AIC2 codec 内存往返一致；`workshopBatchProgress` 未被手动合成改动；最后原库存/原生 TW05、TW03 状态恢复。
- 归档 `LogOutput-20261221_043005-final-pid38320.log`；摘录 `docs/runtime-workshop-core-selftest-v1.7.log`（7行）。

### 3.3 正常配置重启（PID 4724，全部 Debug/UI 开关 false；04:31–04:32）
- `COMPATIBLE ownedNativeStates=221/221`；`[NativeTalentSnapshot] REV 1 ... qualityCap999=0;qualityCap=100;prismResearch=0`；`Voucher recipes at PostLoad: voucherRecipes=28/28;invalid=0`；`[RecipeTabs] oursChecked=44/44;pageDuplicates=0`。
- 无 `[WorkshopCoreTest]`；模块 Error/Exception 0；仅原有加载期瞬态 INCOMPATIBLE 警告 1 条（旧档 EOF 兼容正常）。
- 归档 `LogOutput-20261221_043246-final-pid4724.log`；摘录 `docs/runtime-workshop-core-normal-v1.7.log`（6行）。
- 结束：DSPGAME 0、Atelier 配置无 `= true`、Release 与部署哈希一致。

## 4. 边界与未完成（禁止夸大）

1. **没有炼金工坊建筑/组件/UI**：`AtelierWorkshopHost` 是插件状态后端（`workshop.inventory.status` 只读+自检调用 `ExecuteManual`），玩家在游戏里没有工坊可造、没有窗口可开、没有手动点击盘面入口。
2. **没有炼金配方/材料/触媒目录与 M 类动态物品定义**：引擎只执行调用方构造的 `AlchemySynthesisRequest`；没有从物品/配方表自动取输入输出、触媒表（`CatalystTableBonus` 由调用方传）、7 触媒规则或 M 类产物定义。
3. **没有自动模式与 TW01/TW02/TW04 生产接线**：引擎仅手动模式；TW04 账本未被手动调用；TW01/TW02 计时/功率、TW04 自动完成发物、TWK01 自动复放仍只在 Core/既有只读自检范围。
4. **产物不进入任何原版背包/物流**：只写入 AIC2 的 `workshopStacks`；没有真实交付、消费（作为材料再调合引擎可接受但未接真实物品表）、丢弃或跨机。
5. **持久化证据边界**：本轮只做 AIC2 codec 内存往返；`workshopStacks` 跨进程真实磁盘落盘/读回未单独测（采用与既有 `workshopBatchProgress` 相同的尾部追加模式，但需要后续磁盘 Seed/Verify 才可宣称）。
6. **未做原生UI点击/配方面板/撤销重做/预览共享**；盘面放置/旋转/镜像/仅清重叠格由 Core 引擎实现并被单测覆盖，但非玩家交互验收。
