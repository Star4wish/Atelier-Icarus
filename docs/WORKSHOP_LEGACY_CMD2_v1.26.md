# 炼金工坊：旧库存迁移命令零活动/空白参数与双建筑显式实体分支补测（v1.26，2026-12-21 第160轮）

> 第23轮切片：补齐 `MigrateLegacyInventoryCommand` 最后两条参数分支——① `WorkshopCoreSelfTest`（无活动工坊）验证省略参数与纯空白参数均返回 `no_active_workshop` 且旧库存不变（同次实机与 UI 自检组合 PASS）；② `WorkshopAutoStressSelfTest` phase6（两座活动工坊）验证显式指定 `_wstEntityId` 时把旧库存 `echo×1` 成功迁移并合并入工坊 A（echo8→9、总件数13→14、旧库存清空），随后恢复 A 库存快照与原旧库存，同时保留已有的多建筑省略参数错误用例。无生产/Core 改动。

## 1. 本轮测试扩展（`Plugin.cs`）

### 1.1 `WorkshopCoreSelfTestUpdate`（无活动工坊，零目标兼容路径）
- 在设置技能临时状态、铺种子之前：
  - 保存当前 `state.workshopStacks` 克隆到 `legacyCmdOrig`；
  - try：临时写入 `carrier.elite.echo×1@80[mist_echo]`，分别调 `MigrateLegacyInventoryCommand(state, "")` 与 `MigrateLegacyInventoryCommand(state, "   ")`；
  - 断言两者均精确返回 `legacyMigrate;ok=False;error=no_active_workshop`，且旧库存仍 1 栈 1 件（未被修改/清空）→ `zeroLegacyCmdOk`；
  - finally 恢复 `state.workshopStacks = legacyCmdOrig`，后续既有手工库存/沙盒测试照常覆盖为种子。
- `pass` 纳入 `zeroLegacyCmdOk`；详情新增 `zeroCmd=[...];wsCmd=[...];zeroLegacyCmdOk=...`。

### 1.2 `WorkshopAutoStressSelfTest` phase6（双活动工坊显式实体）
- 已有“省略参数多建筑错误”用例后继续：
  - 保存工坊 A 当前库存快照（`cA.InventorySnapshot()`）；
  - 调 `MigrateLegacyInventoryCommand(legacyStressState, _wstEntityId.ToString())`；
  - 断言返回 `legacyMigrate;ok=True;movedStacks=1;movedItems=1;remainderItems=0;legacyStacksLeft=0;targetStacks=3;targetTotalItems=14`，旧库存清空，A 的 `echo` 从 8 变 9、`TotalItems` 从 13 变 14；
  - 立即 `cA.SetInventorySnapshot(explicitBefore)` 复原 A 库存，再由外层 `finally` 恢复原 `state.workshopStacks`。
- `multiLegacyCmdOk = omittedLegacyOk && explicitLegacyOk`；`_wstSecondOk`/PASS 纳入；详情追加 `;multiLegacyExplicitCmd=[...]`。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **590 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,509,312 B SHA256 `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；`Atelier-Icarus.Core.dll` 107,008 B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`。

### 2.2 Core+UI 组合自检（PID 24416，`WorkshopCoreSelfTest=true` + `AlchemyWorkshopUiSelfTest=true`）
- Core 先同步跑完后 UI 生成建筑并执行；两者同日志均 PASS：
  - `[WorkshopCoreTest] PASS quality=90/expected90;...;tw05Base=0;zeroCmd=[legacyMigrate;ok=False;error=no_active_workshop];wsCmd=[legacyMigrate;ok=False;error=no_active_workshop];zeroLegacyCmdOk=True;tw05Quality=92;tw03Cap18=18;...;restoredStacks=0;...`
  - `[AlchemyWorkshopUiTest] PASS ...legacyOk=True;...keysOk=True;...unlockOk=True;...cleanupOk=True`
- 归档 `LogOutput-20261221_081640-final-pid24416.log` → `docs/runtime-workshop-legacycmd2-coreui-v1.26.log`（10行）。

### 2.3 压力自检（PID 20776，`WorkshopAutoStressSelfTest=true`）
- `PASS outageOk=True;...powerResumeOk=True;...tightOk=True;...secondOk=True;twoBuildingIndependentOk=True;interopAggOk=True;...multiLegacyCmdOk=True;multiLegacyCmd=[legacyMigrate;ok=False;error=multiple_active_workshops_specify_entityId];multiLegacyExplicitCmd=[legacyMigrate;ok=True;movedStacks=1;movedItems=1;remainderItems=0;legacyStacksLeft=0;targetStacks=3;targetTotalItems=14];nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`
- 归档 `LogOutput-20261221_081923-final-pid20776.log` → `docs/runtime-workshop-legacycmd2-stress-v1.26.log`（10行）。

### 2.4 正常配置回归（PID 28320，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_082152-final-pid28320.log` → `docs/runtime-workshop-legacycmd2-normal-v1.26.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **仍为自检直调 Host 方法**：未通过 Interop 桥发送 `workshop.legacy.migrate` 命令，未物理点击窗口按钮。
2. **命令参数分支覆盖现状**：单活动建筑指定实体 ID(v1.19)、单活动建筑省略(v1.25)、无效实体 ID(v1.19)、多活动建筑省略错误(v1.25)、零活动建筑省略与纯空白(v1.26)、多活动建筑显式指定成功(v1.26)均已测；**多活动建筑下指定不存在实体 ID**、**多活动建筑显式指定但目标堆叠满/超TW03容量**、**含空白包裹的实体 ID 字符串**（如 `" 4 "`）未单独实测（`arg.Trim()` + int.TryParse 路径与已测一致）。
3. 双建筑显式迁移验证的是 A 库存有空余（echo 8→9、cap100，TW03=0），并立即恢复 A 快照；未把迁移余量、满堆叠跨建筑等组合并入本次压力自检。
4. 本轮无生产逻辑/Core 改动（仍 590/0）；Core+UI 组合同次运行通过，但并无 UI 交互/截图变更；压力自检其它阶段未改动且 PASS。
5. 旧库存状态临时写入均在 finally 恢复；Core 自检结束时 `restoredStacks=0`、`_wst` 清理 `activeEnd=0`，正常回归无残留。
6. 仍无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品、K 凭证自管产出；自然击杀掉落适配器未做；TW01/TW02 暂缓；TK03 标签过滤等近似仍在。
