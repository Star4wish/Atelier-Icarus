# 炼金工坊自动模式实机压力验证：真实断电/复电/产物满仓（v1.16，2026-12-21 第150轮）

> 第13轮切片：把上轮仅 Core 单测覆盖的“断电保持、TW04 满仓保留阈值、产物满仓保持周期”搬到**真实工坊建筑组件**上实机验证：临时生成工坊、真实移除/重挂 powerSystem 耗电户、真实驱动 tick，一次自检全部通过。新增默认 false 的 `Debug.WorkshopAutoStressSelfTest` 与组件测试辅助方法 `DetachPowerConsumerForTest()`。

## 1. 实现内容

### 1.1 组件测试辅助（`AlchemyWorkshopBuilding.cs`）
- `public bool DetachPowerConsumerForTest()`：在真实 `PlanetFactory.powerSystem` 上 `RemoveConsumerComponent(powerConsumerId)`、清 `entityPool[EntityId].powerConId=0`、`powerConsumerId=0; LastPowered=false; LastGridServe=0`（与校准台既有断电测试接口同模式）。生产逻辑不调用它，仅自检使用。

### 1.2 压力自检（`Plugin.cs`，`Debug.WorkshopAutoStressSelfTest` 默认 false）
- 条件同其它工作坊自检（兼容档、原生天赋解析、世界就绪、`gameTick>3600`、`realtime>140s`、非 persist 捕获）。
- 阶段：
  0. 生成真实工坊实体（距玩家 3m，确保落在已供电电网区域），记录 active 前值。
  1. 找到组件；**仅在内存临时**把原生 TWK01=1/TW04=5（存原 `TechState`，结束时恢复并刷新）；种子库存 `echo5@80 + crystal3@70`；构造 3×3 请求；`AlchemyScheme.Capture(req, true, baseTicks:2, basePower:500)`；调用 `DetachPowerConsumerForTest()` 真正断电并 `ArmAutoScheme`。
  2. 等待 8 tick：断言无电保持 —— `AutoCompletedCount==0`、`CycleProgressTicks==0`、`AutoLastStatus=="no_power"`、`LastPowered==false`、`PowerConsumerId==0`、echo=5/crystal=3、`UpdateCalls>0`；随后 `AttachPowerConsumer()` 重新接入真实电网。
  3. 等待真实电网供电下首次自动完成（最多 45 tick）：校验 `LastPowered`、完成次数/产物/原料/TW04 进度一致性（允许一帧追 tick 后为 1 或 2 次完成两种情况：1次→product1/echo3/crystal2/tw04进度5/额外0；2次→product3/echo1/crystal1/tw04进度0/额外1）。日志 `POWER-PASS/FAIL`。
  4. 清空并重置库存 `echo10@80 + crystal5@70`；用紧约束请求 `BaseStackCap=1, BaseTicks=1, BasePower=0` 捕获方案，`SeedAutoStateForPersistenceTest(tightScheme, cycleTicks:0, batchProgress:5)` 武装（模拟 TW04 已有 5 点）。
  5. 等待至 `AutoLastStatus` 以 `output_storage_full` 开头或 25 tick：校验 —— 完成增量=1、TW04 额外增量=0、`BatchProgress==10`、`CycleProgressTicks==1`、产物 `workshop.autoselftest.product`@90[mist_crystal,mist_echo]=1、echo=8、crystal=4、`LastPowered==true`（正常产物入满1件；多发因仓满被拒保留10点；下一轮因产物满失败并保持已完成进度1/1、原料未扣、阈值未丢）。
  - 最后 `DisarmAutoScheme`、移除实体、恢复原生 `TechState` 并刷新，核对 active 计数回原值；输出 `[AlchemyWorkshopStressTest] PASS/FAIL`。

## 2. 实机证据

### 2.1 构建
- Core 测试 **576 通过 / 0 失败**（本轮无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,495,488 B SHA256 `2061F2616BB01046DC3A3F615BB10C3F49E121D69E3D4CEF95BC09C3D716AEFC`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 压力自检实机（PID 18340，`Debug.WorkshopAutoStressSelfTest=true`）
- `[AlchemyWorkshop] power consumer attached: entity=4 pcId=2 work=500 idle=80`
- `[AlchemyWorkshopStressTest] ARMED-OUTAGE entity=4;detached=True;pcIdAfterDetach=0;baseTicks=2;basePower=500;twk01=1;tw04=5`
- `[AlchemyWorkshop] power consumer attached: entity=4 pcId=2 work=500 idle=80`（重接电网）
- `[AlchemyWorkshopStressTest] OUTAGE-PASS outageOk=True;outageCompletions=0;outageProgress=0;outageStatus=no_power;outagePowered=False;outageEcho=5;outageCrystal=3;outageUpdateCalls=9;reattached=True;pcId=2`
- `[AlchemyWorkshopAuto] completed entity=4;quality=90;output=1;extraOutputs=0;tw04Granted=0;tw04Progress=5;tw04Held=False;baseTicks=2;basePower=500;powered=True;twk01=true`
- `[AlchemyWorkshopStressTest] POWER-PASS powerResumeOk=True;powered=True;gridServe=1;resumeCompletions=1;product=1;echo=3;crystal=2;tw04Granted=0;batchProgress=5;autoStatus=ok;ticksAfterReattach=2`
- `[AlchemyWorkshopAuto] completed entity=4;quality=90;output=1;extraOutputs=0;tw04Granted=0;tw04Progress=10;tw04Held=True;baseTicks=1;basePower=0;powered=True;twk01=true`
- `[AlchemyWorkshopAuto] held entity=4;reason=output_storage_full;cycleProgress=1/1;tw04Progress=10;powered=True`
- `[AlchemyWorkshopStressTest] PASS outageOk=True;outageCompletions=0;outageProgress=0;outageStatus=no_power;outagePowered=False;outageEcho=5;outageCrystal=3;outageUpdateCalls=9;powerResumeOk=True;powered=True;gridServe=1;resumeCompletions=1;product=1;echo=3;crystal=2;tw04Granted=0;batchProgress=5;autoStatus=ok;ticksAfterReattach=2;tightOk=True;heldStatus=output_storage_full;completedDelta=1;grantedDelta=0;tw04Progress=10;cycleProgress=1;product=1;echo=8;crystal=4;powered=True;ticksAfterArm=2;nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`
- 归档 `LogOutput-20261221_063845-final-pid18340.log` → `docs/runtime-workshop-stress-selftest-v1.16.log`（11行）。

### 2.3 正常配置回归（PID 46156，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无压力/自动/自检/预览日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_064116-final-pid46156.log` → `docs/runtime-workshop-stress-normal-v1.16.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **临时原生科技仅内存**：自检把原生 TWK01=1/TW04=5 用于驱动自动，结束/异常恢复并刷新；正常配置回归确认 `COMPATIBLE 221/221`，`twk01AfterRestore=0`。
2. **断电通过移除组件耗电户构造**：真实移除了 powerSystem consumer 并验证无电保持；重接后真实电网供电（`gridServe=1`）且只验证了正常供电，不包含低供电/部分网络故障/多电网拓扑；实体放在距玩家 3m 处，其供电依赖该测试档玩家基地电网，换存档/换位置可能未供电导致 POWER-FAIL（属环境条件，不是自动逻辑）。
3. **紧约束满仓仍为开发构造**：`BaseStackCap=1` 与初始 `batchProgress=5` 由测试助手写入（`SeedAutoStateForPersistenceTest`），不是真实配方产物；真实验证了组件/引擎的仓满保留与周期保持链路，但未涉及真实配方、TW03>0 堆叠上限或 M 类产物定义。
4. **压力自检为单次脚本场景**：未测试断电中途（周期进度>0）断电、断电跨多次循环、恢复后再断电等；未测多建筑同时自动；结果日志 `resumeCompletions=1` 为实际观测（若帧追多 tick 允许 2 次的分支未在本轮触发）。
5. **未新增玩家 UI/截图**：窗口布局未变；组件新增 `DetachPowerConsumerForTest()` 仅开发测试接口；仍无玩家手动调合/保存启用自动方案 UI、真实配方/触媒/M 类物品、自动/固定产物领取入口；TW01/TW02 按用户决定暂缓；无自然击杀掉落适配器。
6. 组件真实电网重接的 `AttachPowerConsumer` 日志 `pcId=2` 复用同一 ID，说明真实 powerSystem 分配可预测；未观测实际电网发电消耗变化量（仅 `gridServe`/`powered`）。
