# 炼金工坊 Core：方案校验按盘面覆盖结果模拟（v1.28，2026-12-21 第162轮）

> 第25轮切片：消除上一轮留下的静态校验边界——`AlchemyScheme.Validate` 原先按 `Placements` 列表全部互异材料统计 `BaseMaterialSlots`，会把被整片覆盖、执行时并不占槽的材料也算进去。现在 Validate 用 `SynthesisBoard` 顺序模拟所有放置（旋转/镜像/默认整片覆盖/分格覆盖），按最终存活 owner 统计互异材料，与引擎一致；同时在任何 `BaseMaterialSlots` 下都提前拒绝盘面无法接受的放置（越界/阻挡等）。新增 2 项 Core 测试。

## 1. Core 修改（`AlchemyAutomation.cs` `AlchemyScheme.Validate`）

- 在材料/放置/planOp 基本校验之后（不再只在 `BaseMaterialSlots>0` 时）：
  - 创建 `new SynthesisBoard(s.Panel)`；
  - 按 `Placements` 顺序逐个 `ComponentPiece.Parse` 并 `board.Place("p"+i, piece, Rotation, Mirror, Row, Col, CellOnlyOverwrite)`；
  - 若 `Place` 抛 `ArgumentException`（旋转等非法）→ 抛出 `ArgumentException("Invalid placement rotation: " + i, ex)`；
  - 若返回 `null`（越界/阻挡/无法放置）→ 抛出 `ArgumentException("placement_rejected:" + i)`；
  - 记录每个 placement 的 owner id。
- 若 `BaseMaterialSlots > 0`：
  - 读取 `board.SnapshotOwners()` 存活 owner 集合；
  - 只统计 owner 仍存活的 placement 的 `MaterialId` 互异集合；
  - `> BaseMaterialSlots+1` → `too_many_materials_for_slots`；
  - `> BaseMaterialSlots` 且无 `AddExtraIngredient` op → `extra_ingredient_slot_required`；
  - 被整片覆盖的材料不占槽、不要求 op；分格覆盖后仍有剩余格的 placement 仍计 1 种材料。
- 与引擎一致的覆盖判定；Validate 不模拟 planOps（ElementTuning/LinkMorph 不改变 owner 归属，AddExtraIngredient 的“绑定材料实际使用>0”仍由引擎在重放/执行时按存活片与天赋检查）。

## 2. 新增 Core 测试（+2 → 总数 595）

1. `coveredSlotReq`：材料 m0 echo/m1 crystal/m2 essence，base=2，无 op；放置 m2(0,0) 被 m0(0,0) 默认整片覆盖、m1(1,0) 存活；Capture 成功（`BaseMaterialSlots=2; Placements.Count=3; PlanOps.Count=0`）；旧 Validate 会因 3 种材料无 op 抛 `extra_ingredient_slot_required`。
2. `badPlaceReq`：将放置行号改为 9（3×3 越界），Capture 抛 `ArgumentException("placement_rejected:0")`。

## 3. 实机与构建证据

### 3.1 构建
- Core 测试 **595 通过 / 0 失败**；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 未改，2,509,312 B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；`Atelier-Icarus.Core.dll` 108,032 B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`（Release=部署）。

### 3.2 自动自检（PID 30672，`Debug.WorkshopAutoSelfTest=true`）
- `ARMED ...captureLockedThrew=True;nativeArmLocked=True;...`
- `PASS autoCompletions=2;autoTw04Granted=1;tw04Progress=7;cycleProgressTicks=0;autoLastStatus=idle;updateCalls=36;...;countsOk=True;autoOk=True;codecOk=True;captureLockedThrew=True;nativeArmLocked=True;...;interopOk=True;disarmActionOk=True;oldEofOk=True;...;cleanupOk=True`
- 归档 `LogOutput-20261221_083600-final-pid30672.log` → `docs/runtime-workshop-validate-auto-v1.28.log`（9行）。

### 3.3 正常配置回归（PID 28772，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_083831-final-pid28772.log` → `docs/runtime-workshop-validate-normal-v1.28.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 4. 边界与未完成（禁止夸大）

1. **行为变更**：Capture/ReadFrom 现在会提前拒绝越界/被阻挡/非法旋转的放置（以前只会在实际执行时失败）。当前测试存档无遗留非法方案；旧版可能保存过非法方案的假设不适用（无发布档）。
2. **Validate 不检查 planOps 的可执行性**：TK01/TK02/TK03 天赋门控、ElementTuning 目标已被覆盖导致 `plan_op_tuning_failed`、AddExtraIngredient 绑定材料无存活片等仍由引擎执行时返回对应结果；本轮只做放置模拟和槽位统计。
3. **未单独测非法旋转/镜像的抛错分支**：新增测试只覆盖越界 `placement_rejected`；“Invalid placement rotation” 分支复用同一 catch 路径。
4. **槽位统计仍按存活 placement 片**（与上一轮引擎一致），非占格数；分格覆盖剩≥1格仍算 1 种材料。
5. 仅 Core 改动与单测；实机只跑自动自检与正常配置回归，未重跑压力/UI/持久化自检；无新 UI/截图。
6. 仍无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品、K 凭证自管产出；自然击杀掉落适配器未做；TW01/TW02 暂缓；TK03 标签过滤仍未实现（无标签表）。
