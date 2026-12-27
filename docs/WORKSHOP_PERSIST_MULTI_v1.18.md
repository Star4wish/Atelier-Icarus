# 炼金工坊：两座建筑独立方案跨进程真实存档持久化验证（v1.18，2026-12-21 第152轮）

> 第15轮切片：把上轮“双建筑独立自动（内存） + 单建筑跨进程存档持久化”合并验收——Seed 进程把**两座真实工坊**（不同库存、不同产物 ID、不同周期时长、不同周期/TW04 进度）写入真实整局存档；全新 Verify 进程从磁盘读回，两座各自恢复并从各自恢复点自动续跑到确定性终态；再验证双建筑 Interop 汇总与清理。无 Core 生产改动。

## 1. 实现内容（`Plugin.WorkshopPersistHarnessUpdate`）

- 新字段 `_workshopPersistSecondEntityId`（与既有 `_workshopPersistEntityId` 并存）。
- **Seed 进程**（`Debug.WorkshopPersistSeed=true`）：
  - 生成工坊 A：距玩家 `fwd*10`；库存 `echo5@80[mist_echo]`、`crystal3@70[mist_crystal]`、`mat.boss.essence4@60[]`；方案 `RecipeKey=workshop.persist.selftest, ProductItemId=workshop.autoselftest.product, baseTicks5, basePower0`；`SeedAutoStateForPersistenceTest(schemeA, cycleTicks:3, batchProgress:5)`。
  - 生成工坊 B：距玩家 `fwd*14`；库存 `echo3@80[mist_echo]`、`crystal2@70[mist_crystal]`；**不同产物 ID** `workshop.persist.productB`、`baseTicks3/basePower0`；`SeedAutoStateForPersistenceTest(schemeB, cycleTicks:1, batchProgress:0)`。
  - 原生 TWK01 保持 0；日志 `SEED-READY entityA=4;...entityB=34;...;nativeTwk01=0;requesting graceful Application.Quit...` 后 `Application.Quit()` 写出整局存档。
- **Verify 进程**（全新进程，`Debug.WorkshopPersistVerify=true`）：
  - 启动后用 `DSPGame.StartGame(GameSave.LastExit)` 加载 `_lastexit_`；等 `ActiveSnapshotForFactory` 至少 2 座工坊，按库存签名识别 A（essence4/echo5/crystal3）与 B（essence0/echo3/crystal2）。
  - 断言恢复：
    - A：`entity=4;echo=5;crystal=3;essence=4;stacks=3;batchProgress=5;cycleProgress=3;hasScheme=True;ok=True`
    - B：`entity=34;echo=3;crystal=2;essence=0;stacks=2;batchProgress=0;cycleProgress=1;hasScheme=True;ok=True`
    - `restoredOk=True;pcIdA=2;pcIdB=27;nativeTwk01BeforeTemp=0;updateCallsA=0;updateCallsB=0`
  - 仅在内存临时设置原生 `TWK01=1/TW04=5`（保存原 `TechState`），刷新快照，等待**两座都**到达缺料终态（或 25s 截止）；断言：
    - A 终态：`autoCompletedA=2;tw04GrantedA=1;batchProgressAfterA=5;cycleProgressAfterA=5;echoAfterA=1;crystalAfterA=1;essenceAfterA=4;productCountA=3;autoLastStatusA=insufficient_inventory:m0`
    - B 终态：`autoCompletedB=1;tw04GrantedB=0;batchProgressAfterB=5;cycleProgressAfterB=3;echoAfterB=1;crystalAfterB=1;essenceAfterB=0;productCountB=1;autoLastStatusB=insufficient_inventory:m0`
    - `ticksToTerminal=17;aDone=True;bDone=True`
    - Interop 汇总：`ok=workshopBuildings;activeBuildings=2;stacks=7;totalItems=12;autoBuildings=2;legacyAic2Stacks=0;buildings=[#4{stacks=4;totalItems=9;items=...productx3;batchProgress=5;hasScheme=true;cycleProgress=5;requiredTicks=5;basePower=0;auto=保持(insufficient_inventory:m0) 5/5},#34{stacks=3;totalItems=3;items=...productBx1;batchProgress=5;hasScheme=true;cycleProgress=3;requiredTicks=3;basePower=0;auto=保持(insufficient_inventory:m0) 3/3}]`，`interopAggOk=True`。
  - 清理：两座 `DisarmAutoScheme`、恢复原生科技、移除两实体并确认 `TryGetForEntity` 查不到；`twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`。
  - 日志 `RESUME-PASS`。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **577 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,502,144 B SHA256 `B6E59CB78C9DF86104139AB8A7866BD3DCAB8E1502CDFC8ECC569F9098F74C2E`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 Seed 进程
- 备份 `_lastexit_*` 到 `C:\WorkWork\DSP MOD\_saves-backup-workshop-persist2`。
- `[WorkshopPersist] SEED-READY entityA=4;stacksA=3;echoA=5;crystalA=3;essenceA=4;batchProgressA=5;cycleProgressA=3;hasSchemeA=True;entityB=34;stacksB=2;echoB=3;crystalB=2;batchProgressB=0;cycleProgressB=1;hasSchemeB=True;nativeTwk01=0;requesting graceful Application.Quit to persist full game`
- 进程正常退出；`_lastexit_.dspcore` 48,031B / `.dsv` 10,795,969B（06:55:08）。
- 摘录 `logs/LogOutput-20261221_065524-previous.log` → `docs/runtime-workshop-persist2-seed-v1.18.log`（7行）。

### 2.3 Verify 进程（新进程 PID 24816）
- `VERIFY-RESTORED restoredA[entity=4;echo=5;crystal=3;essence=4;stacks=3;batchProgress=5;cycleProgress=3;hasScheme=True;ok=True];restoredB[entity=34;echo=3;crystal=2;essence=0;stacks=2;batchProgress=0;cycleProgress=1;hasScheme=True;ok=True];restoredOk=True;pcIdA=2;pcIdB=27;nativeTwk01BeforeTemp=0;updateCallsA=0;updateCallsB=0`
- `INTEROP2 ok=workshopBuildings;activeBuildings=2;stacks=7;totalItems=12;autoBuildings=2;legacyAic2Stacks=0;buildings=[#4{stacks=4;totalItems=9;items=carrier.elite.echox1@q80[+mist_echo];carrier.elite.crystalx1@q70[+mist_crystal];mat.boss.essencex4@q60;workshop.autoselftest.productx3@q90[+mist_crystal,mist_echo];batchProgress=5;hasScheme=true;cycleProgress=5;requiredTicks=5;basePower=0;auto=保持(insufficient_inventory:m0) 5/5},#34{stacks=3;totalItems=3;items=carrier.elite.echox1@q80[+mist_echo];carrier.elite.crystalx1@q70[+mist_crystal];workshop.persist.productBx1@q90[+mist_crystal,mist_echo];batchProgress=5;hasScheme=true;cycleProgress=3;requiredTicks=3;basePower=0;auto=保持(insufficient_inventory:m0) 3/3}]`
- `RESUME-PASS restoredA[...ok=True];restoredB[...ok=True];restoredOk=True;autoCompletedA=2;tw04GrantedA=1;batchProgressAfterA=5;cycleProgressAfterA=5;echoAfterA=1;crystalAfterA=1;essenceAfterA=4;productCountA=3;autoCompletedB=1;tw04GrantedB=0;batchProgressAfterB=5;cycleProgressAfterB=3;echoAfterB=1;crystalAfterB=1;essenceAfterB=0;productCountB=1;ticksToTerminal=17;autoLastStatusA=insufficient_inventory:m0;autoLastStatusB=insufficient_inventory:m0;aDone=True;bDone=True;interopAggOk=True;twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`
- 归档 `LogOutput-20261221_065654-final-pid24816.log` → `docs/runtime-workshop-persist2-verify-v1.18.log`（14行）。

### 2.4 正常配置回归（PID 44084，全开关 false）
- 正常退出后 `_lastexit_.dspcore` 回到 47,100B（两座临时工坊已不在存档）。
- PostLoad、`inspect-hook-attached`、`COMPATIBLE 221/221`；无 persist/自动/自检日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_065924-final-pid44084.log` → `docs/runtime-workshop-persist2-normal-v1.18.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **种子状态仍为测试构造**：两座工坊由 Seed 自检生成，方案通过 `Capture(..., true, ...)` + `SeedAutoStateForPersistenceTest` 写入；原生 TWK01 在 Seed 存盘时为 0；不是玩家科研/手动调合路径。
2. **两座共享同一临时原生 TWK01/TW04（仅 Verify 内存）**：Verify 中把 TWK01=1/TW04=5 后同时驱动两座，结束恢复；未验证不同等级/不同供电状态下的双建筑持久化。
3. **B 的建筑方案与产物为测试 ID**：`workshop.persist.productB` 仅是测试产物字符串；真实配方/M 类物品仍未定义。
4. **两座均 BasePower=0**：持久化验证不涉及电网/断电跨重启；B 未测电力消耗/断电恢复。
5. **识别与终态**：Verify 按库存签名识别 A/B（不是持久化实体 ID 映射）；一轮容错运行到终态（`ticksToTerminal=17`），未验证逐 tick 恢复时序；未测 >2 座、跨星球/多工厂、双建筑混合旧 EOF 存档（单建筑旧 EOF 已在上轮自检覆盖）。
6. 未新增 UI/截图；仍无玩家手动调合/保存启用自动方案 UI、真实炼金配方/触媒/M 类物品、自动/固定产物领取；TW01/TW02 暂缓；TK03 追加投入因原始资料未给出基准配料槽数/标签表，本轮未实现（避免臆造）。
7. 测试存档 `_lastexit_` 已被正常写入（清理后大小回到 47,100B），原始备份在 `_saves-backup-workshop-persist2`。
