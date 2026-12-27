# 炼金工坊：旧库存迁移命令参数分支补测与压力自检回归（v1.25，2026-12-21 第159轮）

> 第22轮切片：补齐 `MigrateLegacyInventoryCommand` 剩余参数分支——①UI 自检（一座活动工坊）验证**省略实体 ID 参数**时仍成功迁移 2 件并清空旧库存；②压力自检（两座活动工坊）验证省略参数返回 `multiple_active_workshops_specify_entityId` 且旧库存原样保留。同时顺带重跑压力自检，回归上一轮 `ArmAutoScheme` 原生 TWK01 门控后真实断电/复电/满仓/双建筑场景全部仍为 PASS。无生产逻辑改动，仅自检扩展。

## 1. 本轮测试扩展（`Plugin.cs`）

### 1.1 `AlchemyWorkshopUiSelfTest` phase1（legacy 测试段）
- 在“指定实体 ID 成功迁移”用例后新增：
  - 清空组件；临时旧库存 `carrier.elite.echo×2@80[mist_echo]`；
  - 调 `AtelierWorkshopHost.MigrateLegacyInventoryCommand(legacyState, "")`（单活动建筑 → 自动选中）；
  - 断言结果含 `legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2` 且 `legacyState.workshopStacks` 清空 → `omittedOk`；
  - 之后清空组件再执行既有无效实体 `999999` 用例（`workshop_not_found` 且旧库存保留）。
- `legacyOk = migOk && legacyStatusOk && cmdOk && omittedOk && invalidOk`；详情增 `omitted=[...];omittedOk=...`。

### 1.2 `WorkshopAutoStressSelfTest` phase6（两座活动工坊）
- 在 `INTEROP2` 聚合断言后、清理前：
  - 保存 `RuntimeTalentState ?? State` 的原 `workshopStacks` 克隆（无则空列表）；
  - `try` 临时写入 `carrier.elite.echo×1@80[mist_echo]`，调 `MigrateLegacyInventoryCommand(legacyStressState, "")`；
  - 断言返回恰为 `legacyMigrate;ok=False;error=multiple_active_workshops_specify_entityId`，且旧库存仍 1 栈 1 件（未迁移、未丢失）→ `multiLegacyCmdOk`；
  - `finally` 恢复原 `workshopStacks` 引用。
- `_wstSecondOk = bOk && aStill && aggOk && multiLegacyCmdOk`；`_wstSecondDetail` 追加 `multiLegacyCmdOk=...;multiLegacyCmd=[...]`，纳入 PASS 行。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **590 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,508,288 B SHA256 `395CE3C532841D75670FB45165D81FFEB5DC898B77AC1D37F777B7AB4E351C54`；`Atelier-Icarus.Core.dll` 107,008 B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`。

### 2.2 UI 自检（PID 43312，`Debug.AlchemyWorkshopUiSelfTest=true`）
- `[AlchemyWorkshopUiTest] PASS ... legacyOk=True;legacy=[migrate=[legacyMigrate;ok=True;movedStacks=2;movedItems=102;remainderItems=5;legacyStacksLeft=1;targetStacks=2;targetTotalItems=102];statusOk=True;migOk=True;cmd=[legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2];cmdOk=True;omitted=[legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2];omittedOk=True;invalid=[legacyMigrate;ok=False;error=workshop_not_found];invalidOk=True];keysOk=True;...;cleanupOk=True`
- 归档 `LogOutput-20261221_080620-final-pid43312.log` → `docs/runtime-workshop-legacycmd-ui-v1.25.log`（8行）。

### 2.3 压力自检（PID 16628，`Debug.WorkshopAutoStressSelfTest=true`，回归 Arm 门控）
- `OUTAGE-PASS outageOk=True;outageCompletions=0;outageProgress=0;outageStatus=no_power;...`
- `POWER-PASS powerResumeOk=True;powered=True;gridServe=1;resumeCompletions=1;product=1;...`
- `TIGHT-PASS tightOk=True;heldStatus=output_storage_full;completedDelta=1;grantedDelta=0;tw04Progress=10;...`
- `INTEROP2 ok=workshopBuildings;activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2;legacyAic2Stacks=0;buildings=[#4{...auto=保持(output_storage_full) 1/1},#34{...auto=保持(insufficient_inventory:m0) 3/3}]`
- `PASS outageOk=True;outageCompletions=0;outageProgress=0;outageStatus=no_power;outagePowered=False;outageEcho=5;outageCrystal=3;outageUpdateCalls=9;powerResumeOk=True;powered=True;gridServe=1;resumeCompletions=1;product=1;echo=3;crystal=2;tw04Granted=0;batchProgress=5;autoStatus=ok;ticksAfterReattach=2;tightOk=True;heldStatus=output_storage_full;completedDelta=1;grantedDelta=0;tw04Progress=10;cycleProgress=1;product=1;echo=8;crystal=4;powered=True;ticksAfterArm=2;secondOk=True;twoBuildingIndependentOk=True;interopAggOk=True;bCompleted=1;bProgress=3;bTw04=5;bStatus=insufficient_inventory:m0;bProduct=1;bEcho=1;bCrystal=1;aProduct=1;aBatch=10;aCycle=1;multiLegacyCmdOk=True;multiLegacyCmd=[legacyMigrate;ok=False;error=multiple_active_workshops_specify_entityId];nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`
- 归档 `LogOutput-20261221_080903-final-pid16628.log` → `docs/runtime-workshop-legacycmd-stress-v1.25.log`（15行）。

### 2.4 正常配置回归（PID 32712，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_081134-final-pid32712.log` → `docs/runtime-workshop-legacycmd-normal-v1.25.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **仍为自检直调 Host 方法**：没有通过 Interop 桥发送 `workshop.legacy.migrate` 命令，也未物理点击窗口按钮；验证的是命令解析函数与 `MigrateLegacyInventory` 共用路径。
2. 命令分支覆盖现状：单活动建筑 + 指定实体 ID（v1.19）、单活动建筑 + 省略参数（本轮）、无匹配实体 ID（v1.19）、多活动建筑 + 省略参数（本轮）已测；**多活动建筑 + 指定实体 ID 成功迁移**、**零活动建筑 `no_active_workshop`/旧库存兼容路径**、带空白字符的 entityId 参数未单独测。
3. 本轮无生产逻辑/Core 改动；Core 仍 590/0；无新 UI/截图。压力自检重跑证明 Arm 门控未破坏真实断电/复电等链路，但本轮未重新拉动压力自检的 B 方案含 TK03 等其它组合（无变化）。
4. 状态清理均通过 `finally`/正常流程恢复；压力自检的临时旧库存用例不改变正常玩法路径。
5. 无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品、K 凭证自管产出；自然击杀掉落适配器仍未做；TW01/TW02 按用户决定暂缓；TK03 标签过滤等近似仍在。
