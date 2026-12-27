# 炼金工坊组件跨进程真实存档持久化验证（v1.12，2026-12-21 第146轮）

> 第9轮切片：补齐上一轮最大验收缺口——**工坊建筑组件在真实整局存档落盘、进程退出、新进程从磁盘读回后，库存、TW04 进度、显式自动方案与周期进度完整恢复并可继续自动运行**。按校准台第14轮已验证的 Seed/Verify 流程实现，仅用于开发验证（默认 false）。

## 1. 实现内容

### 1.1 组件测试种子方法（`AlchemyWorkshopBuilding.cs`）
- `AlchemyWorkshopComponent.SeedAutoStateForPersistenceTest(AlchemyScheme scheme, int initialCycleTicks, int initialBatchProgress)`（public、仅持久化验证用）：校验非空/非负后直接装入 `autoScheme`、`cycleProgressTicks`、`batchProgress`，状态串 `persist-seeded`。**不检查原生 TWK01**（种子进程原生 TWK01 保持 0，不污染存档科技）。

### 1.2 插件持久化验证器（`Plugin.cs`）
- 新默认 false 配置项：`Debug.WorkshopPersistSeed`、`Debug.WorkshopPersistVerify`；对应 `WorkshopPersistHarnessUpdate()`、`RestoreWorkshopPersistNativeState()`。
- **Seed 进程**（`WorkshopPersistSeed=true`）：
  - 等待 `GameMain.isRunning`/本地工厂/玩家/`BuildingItemId>0`/`gameTick>=60`。
  - 生成真实工坊实体（同其他自检的 `AddEntityDataWithComponents` + `protoId=9905/modelIndex`）。
  - 注入自管库存 3 堆：`carrier.elite.echo×5@80[mist_echo]`、`carrier.elite.crystal×3@70[mist_crystal]`、`mat.boss.essence×4@60[]`。
  - 构造显式请求（同自动自检 3×3 盘面、2 echo+1 crystal、`BaseStackCap=100`）→ `AlchemyScheme.Capture(req, true, baseCycleTicks:5, baseCyclePower:0)` → `SeedAutoStateForPersistenceTest(scheme, cycleTicks:3, batchProgress:5)`。
  - 日志 `[WorkshopPersist] SEED-READY entity=..;stacks=3;echo=5;crystal=3;essence=4;batchProgress=5;cycleProgress=3;hasScheme=True;nativeTwk01=0;requesting graceful Application.Quit to persist full game`；随后 `Application.Quit()` 让游戏自身写出整局存档（`_lastexit_.dsv/.dspcore/.moddsv`）。
- **Verify 进程**（`WorkshopPersistVerify=true`，全新进程）：
  - 启动先由运行器加载默认测试档；插件调用 `DSPGame.StartGame(GameSave.LastExit)`（与菜单读档同 API）从磁盘加载 `_lastexit_`。
  - 新世界就绪后扫描工坊实体与组件；日志 `VERIFY-RESTORED` 记录恢复字段并断言：echo5/crystal3/essence4/stacks3、`BatchProgress=5`、`CycleProgressTicks=3`、`HasAutoScheme=True`、恢复时原生 `TWK01=0`。
  - 为验证“恢复后可继续自动运行”，**仅在内存中**临时把原生 `TWK01` 设 cur1/max≥1/unlocked、`TW04` 设 cur5/max≥5/unlocked 并刷新快照（保留原 `TechState`，结束/异常恢复）。
  - 自动 tick 驱动从恢复的周期进度 3/5 与 TW04 进度 5 续跑至确定性终态（缺料保持）：随后校验 `AutoCompletedCount==2`、`AutoTw04GrantedTotal==1`、`BatchProgress==5`、`CycleProgressTicks==5`、echo=1/crystal=1/essence=4、产物 `workshop.autoselftest.product` 品质 90 特性 `mist_crystal|mist_echo` 共 3 件、`ticksToTerminal in 1..120`、`AutoLastStatus` 以 `insufficient_inventory` 开头。
  - 然后 `DisarmAutoScheme()` → 恢复原生 `TechState` 并刷新快照 → 移除临时实体 → 核对组件已不在活动列表；日志 `RESUME-PASS/FAIL`。验证结束后进程按正常方式退出。
- 验证调用放在 `Plugin.Update` 中（校准台 Persist 之后、自动/校准 tick 驱动之前）。

### 1.3 测试存档备份
- Seed 前把原 `_lastexit_*`（3 文件）备份到 `C:\WorkWork\DSP MOD\_saves-backup-workshop-persist`（原 `.dspcore` 47,100B、`.dsv` 10,759,342B、`.moddsv` 2,085B，时间 05:39:01）。
- Verify 清理后正常退出保存的 `_lastexit_.dspcore` 回到 **47,100B**（与验证前备份同大小），临时工坊组件已不在存档中；`.dsv` 10,824,983B（正常世界状态变化）。备份保留不动。

## 2. 实机证据

### 2.1 构建
- Core 测试 **574 通过 / 0 失败**（本轮无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,478,080 B SHA256 `D1DD8CF057A058CA07AC51D6AF30E693E5826CA44DF52EE35FC7C72B5E58CE81`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 第一次 Verify（断言过严，界面外未通过）
- PID 33432（旧断言）：已得到 `VERIFY-RESTORED ... restoredOk=True;nativeTwk01BeforeTemp=0`，但随后日志显示一帧内驱动追了多 tick，直接跑到终态：`autoCompleted=2;tw04Granted=1;batchProgressAfter=5;cycleProgressAfter=5;echoAfter=1;crystalAfter=1;productCount=3;ticksToComplete=17;autoLastStatus=insufficient_inventory:m0`，旧断言只接受“恰好完成1次”因此 `RESUME-FAIL`。**恢复本身成功**；修正为等待并校验终态（缺料保持）后重跑。
- 归档 `LogOutput-20261221_054641-final-pid33432.log`（非必需证据）。

### 2.3 最终 Seed → Verify 全流程
- **Seed（05:48 退出）**：
  - `[WorkshopPersist] SEED-READY entity=4;stacks=3;echo=5;crystal=3;essence=4;batchProgress=5;cycleProgress=3;hasScheme=True;nativeTwk01=0;requesting graceful Application.Quit to persist full game`
  - 进程正常退出，`_lastexit_.dspcore` 47,581B（含工坊组件）/`.dsv` 10,795,634B（05:44 第一次 seed 数据；最终 seed 同样写出）– 日志摘录 `logs/LogOutput-20261221_054818-previous.log` → `docs/runtime-workshop-persist-seed-v1.12.log`（5行）。
- **Verify（新进程 PID 22396）**：
  - `[WorkshopPersist] VERIFY-REQUEST-LOAD via DSPGame.StartGame(GameSave.LastExit='_lastexit_') from disk`
  - `[WorkshopPersist] VERIFY-LOAD-REQUESTED awaiting restored factory/component`
  - `[AlchemyWorkshop] power consumer attached: entity=4 pcId=2 work=500 idle=80`（读档后生命周期重新挂接）
  - `[WorkshopPersist] VERIFY-RESTORED entity=4;pcId=2;restoredEcho=5;restoredCrystal=3;restoredEssence=4;restoredStacks=3;restoredBatchProgress=5;restoredCycleProgress=3;hasScheme=True;restoredOk=True;nativeTwk01BeforeTemp=0;updateCallsAtRestore=0`
  - `[AlchemyWorkshopAuto] completed entity=4;quality=90;output=1;extraOutputs=0;tw04Granted=1;tw04Progress=0;tw04Held=False;baseTicks=5;basePower=0;powered=True;twk01=true`
  - `[AlchemyWorkshopAuto] completed entity=4;quality=90;output=1;extraOutputs=0;tw04Granted=0;tw04Progress=5;tw04Held=False;baseTicks=5;basePower=0;powered=True;twk01=true`
  - `[AlchemyWorkshopAuto] held entity=4;reason=insufficient_inventory:m0;cycleProgress=5/5;tw04Progress=5;powered=True`
  - `[WorkshopPersist] RESUME-PASS restoredEcho=5;restoredCrystal=3;restoredEssence=4;restoredStacks=3;restoredBatchProgress=5;restoredCycleProgress=3;hasScheme=True;restoredOk=True;autoCompleted=2;tw04Granted=1;batchProgressAfter=5;cycleProgressAfter=5;echoAfter=1;crystalAfter=1;essenceAfter=4;productCount=3;expectedProduct=3;expectedBatchProgressAfter=5;expectedCycleProgressAfter=5;ticksToTerminal=17;autoLastStatus=insufficient_inventory:m0;completionOk=True;timeout=False;twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`
  - 归档 `LogOutput-20261221_054950-final-pid22396.log` → `docs/runtime-workshop-persist-verify-v1.12.log`（10行）。结束后 `_lastexit_.dspcore` 47,100B。
- **正常配置回归（PID 46432，全开关 false）**：PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`，无 `[WorkshopPersist]`/`[AlchemyWorkshopAuto]`/自检日志，模块仅加载期瞬态警告1条、Error/Exception 0。归档 `LogOutput-20261221_055238-final-pid46432.log` → `docs/runtime-workshop-persist-normal-v1.12.log`（4行）。结束：DSPGAME 0、配置无 `= true`、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **种子状态是测试构造**：Seed 通过 `SeedAutoStateForPersistenceTest` 写入人工方案/进度（`Capture(..., true, ...)` 跳过原生检查，此时原生 TWK01 仍为 0）；验证的是组件序列化往返，不是正常玩家科研→制作→保存方案流程（该 UI 尚无、真实配方数据未定稿）。
2. **Verify 临时改原生科技仅内存**：验证续跑时临时把原生 TWK01=1/TW04=5，随后立即恢复并刷新；最终日志 `twk01AfterRestore=0`，清理后保存的 `.dspcore` 回到 47,100B。未逐字节核对存档内原生科技字段（但恢复发生在移除实体/退出保存前，且之前正常配置回归每次载入都显示 221/221、TWK01 baseline 为 0）。
3. **时序**：一帧内驱动追了多 tick（`ticksToTerminal=17` 后到达缺料终态），没有验证“恢复后第 2 个 tick 完成首轮”的逐 tick 时序；但恢复的 `batchProgress=5`/`cycleProgress=3` 进入续跑后得到终态 `batchProgressAfter=5`（种子5+第一轮累5满10多发1件-10=0，第二轮+5=5）与产物3件，证明恢复的进度实际参与了结算。
4. `RESUME-PASS` 依赖终态（缺料保持）断言；若中途因其他原因提前停止则 FAIL；无电、满仓、TW03>0 的跨进程场景未做。
5. C# 组件 `SeedAutoStateForPersistenceTest` 是新增 public 开发验证接口，不是玩家 UI；仍需玩家自动方案/手动调合 UI、真实配方/触媒/M 类物品数据。
6. 旧存档组件 EOF（无方案字段）兼容分支仍未用旧档实测；`AutoCompletedCount/AutoTw04GrantedTotal/AutoLastStatus` 是运行态不落盘（Verify 恢复后 `AutoCompletedCount` 从 0 开始，完成2次）；`ticksToTerminal` 每次运行因帧追 tick 可能不同。
7. 验证使用的测试存档 `_lastexit_` 已被正常写入（`.dsv` 尺寸变化），原始存档已备份保存到 `_saves-backup-workshop-persist`；未对其它存档/新档做持久化验证。
8. 建筑物品说明文本仍是旧文案（未同步已实现窗口/自动现状）；TW01/TW02 暂缓；自动产物仍只入自管库存不可领取；插件级 `workshopStacks` 仍与组件库存分离。
