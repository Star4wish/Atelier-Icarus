# 炼金工坊多建筑独立自动 + 中途断电规则补强（v1.17，2026-12-21 第151轮）

> 第14轮切片：把自动模式的“多建筑独立”与“周期中途断电”补齐验证——Core 新测周期中途断电冻结非零进度、复电续完；实机压力自检扩展到**两座真实工坊同时自动**，各自库存/周期/TW04 状态互不影响，并验证 Interop 状态对双建筑的汇总。仍不臆造配方/领取规则。

## 1. 实现内容

### 1.1 Core 测试 +1（总数 576 → 577）
- 新用例：`ai5 = autoInv()`（echo10/crystal5），用 `scheme`（BaseTicks5, BasePower500 但 Advance 的 `powered` 由参数传入）：
  - 2 次 `powered=true` 后 `ProgressTicks=2`；
  - 两次 `powered=false` 均返回 `Error="no_power"`、`ProgressTicks=2` 不变、`Success=false`；
  - 再次 `powered=true` 连续 3 次：进度 3→4→5 并完成（`Success=true, ProgressTicks=0`），正常产物入库存、原料 echo8/crystal4。
- 验证中途断电冻结的是**非零进度**；此前已有无电在0进度/缺料/满仓保持等用例。

### 1.2 实机压力自检扩展（`Plugin.WorkshopAutoStressSelfTestUpdate`）
- 既有阶段（断电→复电→紧约束满仓）保持不变，新增：
  - 新增字段：`_wstSecondEntityId/_wstSecondStartTick/_wstSecondSpawnTick/_wstSecondComp/_wstSecondOk/_wstSecondDetail`。
  - Phase4 计算完 `tightOk` 后记录 `TIGHT-PASS/FAIL` 并保留建筑 A（#4，处于 `output_storage_full` 保持、TW04=10、cycle=1/1、库存 echo8/crystal4/product1）；
  - 在其旁（距玩家6m）生成**第二座真实工坊**（#34），Phase5 找到组件并写入独立库存 `echo3/crystal2`、`ArmAutoScheme(Capture(req, true, baseTicks:3, basePower:0))`；
  - Phase6 等 B 到达缺料终态（`insufficient_inventory:m0; cycleProgress=3/3`）后断言：
    - B：`AutoCompletedCount=1, AutoTw04GrantedTotal=0, BatchProgress=5, CycleProgressTicks=3, product1@90, echo1, crystal1`；
    - A 在此期间未被影响：`product1@90, echo8, crystal4, BatchProgress=10, CycleProgressTicks=1, AutoLastStatus=output_storage_full`；
    - `AtelierWorkshopHost.InventoryStatus` 返回 `ok=workshopBuildings;activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2;...` 且包含 `#4{...}` 与 `#34{...}` 两条各自状态。
  - `CleanupWorkshopStressSelfTestEntity` 改为同时移除 B 与 A；`FinishWorkshopStressCleanupAndLog(evaluated)` 统一 disarm、清理、恢复原生 TechState、核对活动计数并输出最终日志。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **577 通过 / 0 失败**（新增中途断电用例通过）；Release 首次编译 `_wstSecondStartTick` 类型错误（int vs long），改 long 后 **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,499,072 B SHA256 `592DAA0B0E8B1F9E187D438CA8C4F856DD64BAF718523EC50E6A23CE88BA0307`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 实机压力自检（PID 41352，`Debug.WorkshopAutoStressSelfTest=true`）
- `ARMED-OUTAGE entity=4;detached=True;pcIdAfterDetach=0;baseTicks=2;basePower=500;twk01=1;tw04=5`
- `OUTAGE-PASS outageOk=True;outageCompletions=0;outageProgress=0;outageStatus=no_power;outagePowered=False;outageEcho=5;outageCrystal=3;outageUpdateCalls=9;reattached=True;pcId=2`
- `POWER-PASS powerResumeOk=True;powered=True;gridServe=1;resumeCompletions=1;product=1;echo=3;crystal=2;tw04Granted=0;batchProgress=5;autoStatus=ok;ticksAfterReattach=2`
- `TIGHT-PASS tightOk=True;heldStatus=output_storage_full;completedDelta=1;grantedDelta=0;tw04Progress=10;cycleProgress=1;product=1;echo=8;crystal=4;powered=True;ticksAfterArm=2`
- `SPAWN-SECOND entity=34` → `ARMED-SECOND entity=34;baseTicks=3;basePower=0;echo=3;crystal=2`
- `[AlchemyWorkshopAuto] completed entity=34;quality=90;output=1;extraOutputs=0;tw04Granted=0;tw04Progress=5;tw04Held=False;baseTicks=3;basePower=0;powered=True;twk01=true`
- `[AlchemyWorkshopAuto] held entity=34;reason=insufficient_inventory:m0;cycleProgress=3/3;tw04Progress=5;powered=True`
- `INTEROP2 ok=workshopBuildings;activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2;legacyAic2Stacks=0;buildings=[#4{stacks=3;totalItems=13;items=carrier.elite.echox8@q80[+mist_echo];carrier.elite.crystalx4@q70[+mist_crystal];workshop.autoselftest.productx1@q90[+mist_crystal,mist_echo];batchProgress=10;hasScheme=true;cycleProgress=1;requiredTicks=1;basePower=0;auto=保持(output_storage_full) 1/1},#34{stacks=3;totalItems=3;items=carrier.elite.echox1@q80[+mist_echo];carrier.elite.crystalx1@q70[+mist_crystal];workshop.autoselftest.productx1@q90[+mist_crystal,mist_echo];batchProgress=5;hasScheme=true;cycleProgress=3;requiredTicks=3;basePower=0;auto=保持(insufficient_inventory:m0) 3/3}]`
- `PASS ... TIGHT ...;secondOk=True;twoBuildingIndependentOk=True;interopAggOk=True;bCompleted=1;bProgress=3;bTw04=5;bStatus=insufficient_inventory:m0;bProduct=1;bEcho=1;bCrystal=1;aProduct=1;aBatch=10;aCycle=1;nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`
- 归档 `LogOutput-20261221_064738-final-pid41352.log` → `docs/runtime-workshop-stress2-selftest-v1.17.log`（18行）。

### 2.3 正常配置回归（PID 37520，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无压力/自动/自检日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_065007-final-pid37520.log` → `docs/runtime-workshop-stress2-normal-v1.17.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **多建筑验证为同星球/同工厂/2座**：两座均由自检直接生成（距玩家3m/6m），未测 >2 座、跨星球/多工厂、异厂同刻并发或持久化重启后双方案；聚合状态仅本星球 `ActiveSnapshotForFactory`。
2. **两座共享临时原生 TWK01/TW04**：同一自检统一设 TWK01=1/TW04=5 并恢复；未验证两建筑不同科技等级（等级是全局原生进度，本来不适合逐建筑不同，但只测了一套值）。
3. **第二座建筑用 BasePower=0**：只在 A 上做了断电/复电真实电网验证；B 没有独立电网/断电测试。
4. **实机断电仍为进度0开始**：本轮“中途断电（进度>0）冻结并续完”只在 Core `Advance` 层验证（进度2冻结/复电续完）；组件层未在进度>0 时拉断电路做实机，但两者共用同一引擎/状态字段。
5. **满仓仍为测试构造**（BaseStackCap=1、`SeedAutoStateForPersistenceTest` 初始 TW04=5）；B 用种子 echo3/crystal2 正常 `ArmAutoScheme` 无初始进度。
6. 未新增玩家 UI/截图；仍无玩家手动调合/保存启用自动方案 UI、真实炼金配方/触媒/M 类物品、自动/固定产物领取；自然击杀掉落因底层无精英/Boss/Tn 分类未做；TW01/TW02 暂缓。
7. 首次构建的 CS0266（`_wstSecondStartTick` 用 int 接 long gameTick）仅编译期问题，已修正并重新构建部署；最终部署哈希见上。
