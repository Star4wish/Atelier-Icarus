# 炼金工坊 Core：被覆盖放置不再计入材料/扣料（按盘面存活 owner 重算，v1.27，2026-12-21 第161轮）

> 第24轮切片：修正引擎材料使用统计的一处真实语义缺口。此前 `usedCounts` 在放置被接受时立即 +1；默认整片覆盖（`CellOnlyOverwrite=false`）会移除旧片，`CellOnlyOverwrite=true` 只清被占格，导致**已被整片覆盖消失的放置仍计入品质加权/特性候选/材料槽/消耗**；TK03 额外材料的绑定检查同样按接受次数而非存活片数。本轮改为在所有放置与 planOps 完成后，按 `SynthesisBoard.SnapshotOwners()` 的盘面存活 owner 重算使用片数（真实 `placedCells>0` 门控）。

## 1. Core 引擎修改（`AlchemyWorkshop.cs` `AlchemyWorkshopEngine.Execute`）

- 移除放置循环内的 `usedCounts[material]++`。
- 在 planOps 处理之后、`board.Analyze()` / `usedMaterials` 之前：
  - 读取 `board.SnapshotOwners()`（每格最终 owner id），建立存活 owner 集合；
  - 遍历每个 placement，其 `owners[i]` 若仍在存活集合中（即该放置至少还有 1 格未被默认覆盖或分格覆盖清掉），才给对应 `MaterialId` 的 `usedCounts` +1。
- 后续既有逻辑自然生效：
  - `usedMaterials` 只含仍有存活片的材料，参与 `QualityRequest.Materials` 品质加权、特性候选与事务扣料；
  - 整片被覆盖的放置不计质量/特性、不扣材料；分格覆盖后仍有剩余格的放置仍按 1 片计入并扣 1 件（与“一片素材放 1 件”一致，与占格数无关）；
  - TK03 `BaseMaterialSlots` 的“实际使用互异材料数”与绑定材料 `used>0` 检查均按存活片数计数；重复放置但被覆盖的材料只算 1 片，不会再错误多扣或误报库存不足；
  - planOps 仍在重算前执行：对已整片被覆盖的放置调用 TK01 `ElementTuning`/TK02 `LinkMorph` 仍按既有逻辑失败（owner 已不在 board.placements）；AddExtraIngredient 绑定按材料是否有存活片判断（见边界）。

## 2. 新增 Core 测试（+3 → 总数 593）

1. **整片默认覆盖**：m0 echo、m1 crystal 都放在 (0,0)（单格片，后者默认覆盖前者）；库存 echo1/crystal1 → 成功，产物生成，`echo` 剩 1（未扣）、`crystal` 为 0；整片被覆盖的 m0 既不计特性也不扣料。
2. **分格覆盖部分保留**：m0 echo 使用 3 格竖条 `4100100100`（(0,0),(1,0),(2,0)），m1 crystal 单格片以 `CellOnlyOverwrite=true` 放在 (0,0)；m0 余 (1,0),(2,0) 仍存活 → 两者都计入，echo1/crystal1 均被消耗并成功产出。
3. **TK03 重复放置被覆盖**：`BaseMaterialSlots=2`、3 种材料、`TK03=1`；essence 放两次（index0 在 (0,0) 被 index1 的 m0 默认覆盖；index3 在 (2,0) 存活），库存 essence 只有 1 件；op 绑定 index3 → 成功，echo/crystal/essence 各扣 1（旧实现把 essence 计 2 片会报 `insufficient_inventory:m2`）。

## 3. 实机与构建证据

### 3.1 构建
- Core 测试 **593 通过 / 0 失败**；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 未改，2,509,312 B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；`Atelier-Icarus.Core.dll` 107,520 B `7DACEE995214CB239F9377FE9F2DF59811294E5E688797CCF2D9558CB2AD8782`。

### 3.2 自动自检（PID 38628，`Debug.WorkshopAutoSelfTest=true`）
- 回归组件自动循环/方案编解码在新 Core 下正常：
  `PASS autoCompletions=2;autoTw04Granted=1;tw04Progress=7;cycleProgressTicks=0;autoLastStatus=idle;updateCalls=36;...;countsOk=True;autoOk=True;codecOk=True;captureLockedThrew=True;nativeArmLocked=True;...;interopOk=True;disarmActionOk=True;oldEofOk=True;...;cleanupOk=True`
- 归档 `LogOutput-20261221_082813-final-pid38628.log` → `docs/runtime-workshop-overwrite-auto-v1.27.log`（9行）。

### 3.3 正常配置回归（PID 8492，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_083043-final-pid8492.log` → `docs/runtime-workshop-overwrite-normal-v1.27.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 4. 边界与未完成（禁止夸大）

1. **按“存活放置片数”而非“占格数”计数**：一片放置无论占 1 格还是多格都计 1 件材料；部分被分格覆盖后只要还剩 ≥1 格仍计 1 件并扣 1 件，不按剩余格数比例调整。
2. **`AlchemyScheme.Validate` 仍是保守静态校验**：保存/读盘校验 `BaseMaterialSlots` 时按 `Placements` 列表引用的全部互异材料统计（不模拟覆盖后的存活材料），因此“含会被完全覆盖材料的 3 材料、base2 无 op”方案在 Capture/ReadFrom 会被拒，即使实际执行只剩 2 种存活材料；本轮未改该静态校验，重放引擎侧按存活片数计算。
3. **TK03 绑定检查按材料而非精确绑定位置**：如果绑定 placement 被覆盖删除、但同一材料还有其它存活放置，则 `used>0` 仍通过（绑定语义是材料身份）；planOps 的 Tuning/Morph 对已删除 owner 则失败。
4. 覆盖后的变化会影响品质/特性（被覆盖材料不再贡献），与既有盘面规则一致；但**无 UI/预览/自动方案回放中实际覆盖用例的实机样本**，本轮仅 Core 单测覆盖此三种场景；实机 auto 自检只是无重叠回归。
5. 本轮未重跑压力/UI/持久化自检（无 Plugin 改动、Core 变更只影响实际有覆盖的请求，现有自检方案均无重叠）；无新 UI/截图。
6. 仍无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品、K 凭证自管产出；自然击杀掉落适配器未做；TW01/TW02 暂缓；TK03 标签过滤仍未实现（无标签表）。
