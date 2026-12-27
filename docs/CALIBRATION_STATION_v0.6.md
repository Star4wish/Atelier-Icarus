# 炼金校准台原型 v0.6.0（CALIBRATION-ALPHA）

> 首个游戏内校准建筑原型已注册并实机解析；**已证明的是数据/组件注册，不是完整的实体放置→投料→产出实机验收**。

## 已实现

- **建筑**：`CalibrationStation.cs` 使用 DSPCore `data.CloneBuilding("atelier-calibration-station", sourceItemId:2101)` 深克隆原版小型储物仓，命名“炼金校准台 / Atelier Calibration Station”，嵌入Seedream校准棱镜最终图，`.UnlockAlways()`，绑定唯一Atelier页 `row8,index29`（38xx范围；与238物品格无重复）及BuildBar category4,row5,index9。
- **制作配方** `recipe.build.calibration_station`：原版制造台Assemble、180 ticks=3s、可手搓，消耗钢材8+电路板6+处理器2+玻璃4产出校准台1，挂原版科技1001；稀疏配方格`3405`（与既有16条配方及原版/MechDawn配方不冲突）。
- **组件** `CalibrationStationComponent : DSPCore.CoreFactoryComponent` 通过 `mod.ComponentForItem<T>(ComponentId, BuildingStableKey)` 注册：
  - 每tick扫描克隆建筑的 `StorageComponent`；
  - 找到任一未校准模块（5种）及仓内对应校准数据（按T1→T5→Legend最低有货档优先；传说额外要求首领源质）；
  - 按Core `CalibrationRules.DurationTicks` 累积进度：T1/T2=180t、T3/T4=240t、T5=300t、Legend=360t；缺料进度归0；
  - 完成时用持久化xorshift64* RNG生成模板/稀有度/MK三roll，调用Core `CalibrationRules.Resolve`得到合法变体；先向仓内AddItem成功后才TakeItem消耗未校准模块1+数据1(+传说源质1)，失败不消耗不推进RNG；
  - 成功重置进度、累计completedCount、通知Storage变化并写一条诊断日志；
  - `Export/Import/IntoOtherSave` 持久化progressTicks、rngState、completedCount；实体拆除由DSPCore生命周期管理。
  - 初始RNG种子固定`0x9E3779B97F4A7C15`，每台实体独立；这是可复现的伪随机，不是加密随机。

## 实机证据（v0.6.0，PID26320）

- BepInEx加载 `Loading [伊卡洛斯的炼金工房 0.6.0]`；本MOD自身Warning/Error=0。
- `Content: registered items=238 plusMachines=1 pages=1 tabs=atelier-materials=3 recipes=15+1 recipeTab=3 finalArtItems=238/238 embeddedFiles=104 talentArt=41/41 boundNodes=219; stage=CALIBRATION-ALPHA.`
- PostLoad原文：`Calibration station at PostLoad: stationId=9658; modules=5; data=6; variants=180; bossEssenceId=9416; stationRecipe=9163@3405 time=180 hand=True; ready=true` → 所有符号ID/变体映射解析成功，组件注册无警告。
- 配方PostLoad仍 `tech1001_attached=15/15`（合法装备装配）；校准台制作配方单独#9163挂科技1001。
- DspBridge `catalog-v0.6.json`：items **498**(+1建筑)、recipes **327**(+1制作配方)、models **696**(+1克隆模型)、techs361；原238物品查询/目录不受影响。
- 离线Core测试 **460通过/0失败**（新增T1..T5/Legend时长与传说首领源质门槛检查）；Release编译0警告0错误。
- `Atelier-Icarus.dll` SHA256 `8A256818C7D879EBC7FD7FC4A3B69F4328631509DE705C6F5F4370F64124ECAE`（2,151,424 bytes），本地与部署一致；最终日志 `LogOutput-20261219_133401-final-pid26320.log`；验证后已退出。
- 证据：`docs/runtime-calibration-v0.6-lines.log`、`docs/catalog-v0.6.json`、`docs/dspbridge-health.json`。

## 必须诚实标注的原型缺口/后续验收

1. **尚未实机做**：在真实新档手搓校准台→放置实体→确认StorageComponent存在/组件OnAdded→用分拣器或手动装入未校准模块+数据→等待180ticks→读回随机变体及材料扣减。当前只在旧测试档验证注册/解析；旧档`recipeUnlocked`不会自动回填新配方。
   - **第7轮尝试记录**：为运行写工具，检查IcarusII sidecar原报`EPERM open %APPDATA%\icarus-ii\runtime.json`；确认目录可由普通PowerShell写入后，备份cfg并把`[Sidecar] DataDir`临时改到`C:\WorkWork\DSP_MOD_runtime\icarus-ii`再启动。日志仍报同一`EPERM`写入失败、sidecar退出，`icarus-ctl status`仅DspBridge可用。已恢复原cfg（DataDir=空）并优雅停止游戏；本轮未给测试存档写入任何材料/实体，因此不把组件注册误报为闭环验收。后续可改用自建调试hotkey/全新存档手动流程或修复sidecar执行环境。
   - **第8轮隔离库存合同自检**：`CalibrationStationComponent.RunIsolatedStorageContractCheck()`在PostLoad创建一个与玩家背包无关、随用随弃的原版 `new StorageComponent(12)`，用真实整数ID调用原版AddItem/GetItemCount/TakeItem：装入未校准光子长矛×1、T1数据×2，再按Core随机结果写入一个合法变体并扣除模块×1/数据×1。实机PID35264日志 `Calibration storage contract: passed:detached-storage seed=3 addOutput=1 tookModule=1 tookData=1 leftVariant=1 leftModule=0 leftT1=1 sample=gear.photon_lance.mk1.fine.tpl1`，自身错误0；证明原版库存API的写入/扣料语义可用。该测试不触碰真实存档/实体，仍**不能替代**真实校准台放置→OnAdded→Update计时→存读档闭环。证据 `docs/runtime-calibration-contract-v0.6.log`。
   - 第8轮最终Release/部署哈希：`Atelier-Icarus.dll`2,152,960 bytes SHA256 `77D97A690CC65B2149907101E31FA2DA8C9B933FD493481D7AD3C2A3F50052D0`；Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`。测试后已退出，最终归档 `LogOutput-20261219_134423-final-pid35264.log`。
2. **未实现电力门槛/耗电**：克隆仓储无电源组件，组件Update在factory活跃时即工作；设计文本中“未校准+数据+电力”的电力项暂未约束，不能宣称完整符合能源规则。
3. **TWK02定向校准未接线**：当前始终四模板随机；未来升级UI解锁后需传templateLocked及目标模板。
4. **UI/物流**：无专属校准台界面/进度条，仅靠仓内物品与完成日志；分拣器自动投入/抽取未实测；普通仓容量可能被输出占据需玩家及时取出。
5. **存档往返未测**：Export/Import代码存在且编译，无真实存读往返证据。
6. **RNG安全/平衡**：固定种子初值、低档数据优先消耗是原型规则；全量历史roll、保底/重铸仍按设计不存在。校准台制作材料数值为工程补全，需平衡。


## 第9轮真实实体+挂载组件自检（opt-in，2026-12-19）

- `Config["Debug","CalibrationStationLiveSelfTest"]`默认false；默认启动确认LiveSelfTest日志0行。备份后仅本次改true重启：真实 `factory.AddEntityDataWithComponents` 生成校准台实体#4（storageId12），`Components.TryGet<CalibrationStationComponent>`成功，真实仓库存入未校准光子长矛#9058×1、T1数据#10009×1。
- **发现真实问题**：直接AddEntity路径上等待15秒自动调度：`componentAttached=True updateCalls=0 progress=0`（DSPCore自动Update桶未回调该direct-spawn组件），**自然实时计时未通过**。
- 为验证已挂载实例逻辑，opt-in harness显式驱动180ticks：`Calibrated photon_lance with T1 -> gear.photon_lance.mk1.rare.tpl1 (MK-1 Rare template 1), completed=1`；`manualTicks=180 componentUpdateCalls=180 progressAfter=0 completedAfter=1`；`PASS stationEntity=4 componentAttached=true completed=1 progress=0 leftModule=0 leftData=0 outputVariants=1 sample=gear.photon_lance.mk1.rare.tpl1 error=none`；`cleanup removed temporary station entity=4`。该输出与第8轮隔离合同的fine/tpl1不同，证明实例RNG状态产生不同合法结果。
- 日志 `docs/runtime-calibration-live-selftest.log`；开关已恢复false。最终Release/部署哈希：`Atelier-Icarus.dll`2,159,104 bytes SHA256 `659D2804CD452912204CC603FCF4E5B4B8E4268AC978C4FA41FECAC68DDD4593`；Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`。归档 `LogOutput-20261219_140025-final-pid39684.log`。
- **仍不算完整实时闭环**：自然工厂Update调度0次，人工显式tick仅验证实例算法+真实实体Storage；还需修查自动调度/用正常建造路径重测并完成真实存读档往返。


## 第10轮：自动tick驱动修复与自然实时自检 PASS（2026-12-19, PID17672）

### 根因
- 安装的DSPCore 0.2.0 `EntityLifecycleRuntimePatches` 只postfix串行 `FactorySystem.GameTick`。本存档多线程工厂启用，`GameLogic` 走 `FactorySystemFacilityGameTick_Parallel`，不调用串行方法，因此DSPCore内部虽 `activeUpdateCount=1,total=1,hookFlags=True/False/False,override=CalibrationStationComponent` 且 `Components.TryGet` 可用，自动 `Update` 却0次。
- 我们的Harmony `FactorySystem.GameTick` postfix同样 `tickPostfixCalls=0`；`OnAdded`正常 `registeredStations=1`。不是组件flags/桶错误，是并行路径绕开串行hook。

### 修复
- 在插件主线程 `Update()` 开头：当已挂载校准台数>0、`GameMain.isRunning`、localPlanet.factory存在时，读取真实模拟计数 `GameMain.gameTick`；只在它变化时调用 `CalibrationStationComponent.TickFactory(factory, simTick, true)`。
- `TickFactory`遍历组件OnAdded/OnRemoved维护的已挂载列表并核对Factory/entityId；组件 `Update(time,isActive)` 首行按time去重，兼容串行DSPCore回调/并行路径，不双计。暂停时gameTick不前进，不推进。
- 彻底移除自检中的人工180次驱动。

### 自然实时实机结果
- opt-in `Debug.CalibrationStationLiveSelfTest=true`（已验证默认false无自检），测试档真实生成校准台实体#4/storage12；真实仓库存入未校准主炮#9058×1、T1数据#10009×1。
- 无人工驱动，等待真实模拟ticks：DSPCore/自研驱动自动调用并输出：
  - `Calibrated photon_lance with T1 -> gear.photon_lance.mk1.rare.tpl1 (MK-1 Rare template 1), completed=1`
  - `PASS stationEntity=4 componentAttached=true completed=1 progress=0 leftModule=0 leftData=0 outputVariants=1 sample=gear.photon_lance.mk1.rare.tpl1 error=none`
  - `cleanup removed temporary station entity=4`
- 同次启动真实库存合同自检也passed；MOD自身Error/Warning=0。原始证据 `docs/runtime-calibration-live-selftest.log`（其中START后 `waiting for natural FactorySystem.GameTick postfix ticks` 是旧日志文案；当次实际生效驱动为上方已安装行所述 main-thread GameMain.gameTick counter，不是Harmony postfix）。
- 最终哈希：`Atelier-Icarus.dll`2,163,712 bytes SHA256 `359045A6811BD85CCAAAF2D244E93835306230F525CA04FDFC9BD16510FAD1FF`；Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`；部署一致。归档最终日志 `LogOutput-20261219_142154-final-pid17672.log`。opt-in开关已恢复false，临时实体已拆除，游戏已停止。
- **本轮已达成**：真实实体+挂载组件+真实仓储+真实模拟tick自然计时+真实随机产出/扣料的一次T1校准端到端验收。仍待：存读档往返、真实新档制作/建造路径、电力门槛、TWK02、进度UI。


## 第11轮：真实电力耗电接入（2026-12-19，PID9016）

- `CalibrationStationComponent.OnAdded` 在克隆建筑实体上调用原版 `PowerSystem.NewConsumerComponent(EntityId, 500, 80)`；工作500J/tick=30kW、待机80J/tick=4.8kW（原型数值）。接入真实耗电户并自动入网；`OnRemoved`仅对仍匹配该实体/槽位的消费者调用`RemoveConsumerComponent`清理。
- 每tick组件先设idle需求；找到未校准模块+数据(+传说首领源质)后把自身`requiredEnergy=workEnergyPerTick`，读取真实 `consumerPool[pcId].networkId` 对应 `powerSystem.networkServes[networkId]`；只有供电比例≥0.999才推进进度，无网/供电不足时进度归0不扣料；空闲无料保持待机功耗。
- 实机opt-in自然自检日志：`Calibration station power consumer attached: entity=4 pcId=2 work=500 idle=80`；START `pcId=2 workEnergy=500 idleEnergy=80`；随后自然tick在供电门槛下仍完成 `Calibrated photon_lance with T1 -> gear.photon_lance.mk1.rare.tpl1 ... completed=1` 与 `PASS stationEntity=4 componentAttached=true completed=1 progress=0 leftModule=0 leftData=0 outputVariants=1 sample=gear.photon_lance.mk1.rare.tpl1 error=none`；cleanup成功，MOD自身Error/Warning=0。
- 证据 `docs/runtime-calibration-power-v0.6.log`；最终哈希 `Atelier-Icarus.dll`2,166,272 bytes `1DA1A404293336C7A0B245421F738AB5DB60E215503BD8904EF85F2D0AF4595E`、Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`，本地与部署一致；归档 `LogOutput-20261219_142849-final-pid9016.log`。开关已恢复false，临时实体已拆，游戏停止。
- **已验证**：真实耗电户创建入网、有电条件下完整自然计时校准PASS。**未单独实机测**：断电/无电网时进度冻结的负向场景（代码路径明确，但还缺负向实机日志）；断电恢复自动续跑。另待存读档、正常新档制作建造、TWK02、进度UI。


## 第12轮：真实断电冻结→重挂恢复，精确模拟tick验收（2026-12-19，PID38404）

- 新增 `AttachPowerConsumer()` / `DetachPowerConsumerForTest()`；真实断开时调用 `RemoveConsumerComponent`并清 `entity.powerConId=0`，重挂调用原版 `NewConsumerComponent`重新入网。
- 自检流程升级：生成真实校准台实体#4→真实入网pcId2→真实拆除耗电户（pcId0/entity.powerConId0）→投入模块9058×1+T1数据10009×1→自然等待→OUTAGE验证→重挂真实消费者→等待自然完工→清理。全过程无人工调用组件Update。
- **驱动精度修复**：发现一渲染帧可跨多个 `GameMain.gameTick`；主线程驱动改为对 `(last,current]` 内每个模拟tick逐一驱动，组件按time去重；自检在实体入仓记录当前tick作为基准避免首帧漏计。防长卡顿追帧：delta>600时只从当前tick重新起算，不快进完成数分钟加工。
- 实机日志（`docs/runtime-calibration-outage-v0.6.log`）：
  - `OUTAGE-BEGIN real consumer detached pcId=0 entity.powerConId=0 planTicks=60`
  - `OUTAGE-PASS elapsedSimTicks=61 updateCalls=61 progress=0 completed=0 powered=False gridServe=0 leftModule=1 leftData=1`
  - `Calibration station power consumer attached: entity=4 pcId=2 work=500 idle=80`；`RECONNECTED pcId=2 entity.powerConId=2`
  - `Calibrated photon_lance with T1 -> gear.photon_lance.mk1.rare.tpl1 (MK-1 Rare template 1), completed=1`
  - `PASS ... pcId=2 powered=True gridServe=1 updateCalls=241 completed=1 progress=0 leftModule=0 leftData=0 outputVariants=1 sample=gear.photon_lance.mk1.rare.tpl1 error=none`
  - 关键算术：断电期间调用61次=模拟流逝61ticks，进度恒0；恢复后总计241，差额 **241−61=180** 恰为T1需求180工作ticks；output=1、输入扣尽、无错误；cleanup移除临时实体与消费者。MOD自身Warning/Error=0。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,168,320 bytes SHA256 `ECA3C90F8FD6AC858E32FBD70148E4D9FFA8B1D9912C2483D9918382C69A2668`；Core保持`A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`。归档最终日志`LogOutput-20261219_143855-final-pid38404.log`。opt-in开关恢复false。
- **已通过**：真实电力耗电入网、断电停机不扣料、断电恢复续跑、精确按模拟tick累计3秒T1、真实随机产出。仍未完成：真实存读档往返（DSPCore SaveAuto/组件Export-Import）、正常新档手搓+建造路径、TWK02、进度UI及后续大功能。


## 第13轮：中途/完工组件持久化往返自检，并修复RNG未推进缺陷（2026-12-19，PID37992）

### 发现并修复的严重缺陷
- 完工后内存快照检查首次FAIL：`POST-SNAPSHOT-FAIL completed=1 progress=0 rng=9E3779B97F4A7C15 rngAdvanced=False`。原因是 `Next(ulong x)` 按值传参，xorshift只返回变换值而未更新种子；组件回写 `rngState=nextState` 仍是初始常量。后果：每台/每次校准都重复同一随机结果，上一轮看到rare或fine不同只是隔离合同与实例使用不同固定种子，并非序列随机。**旧轮“不同输出证明实例RNG变化”的推断作废**。
- 修复：`Next(ref ulong x)`原地迭代并回写非零xorshift状态，种子推进后回写 `rngState=nextState`；`RollPositive`取输出高31位。实机完工后RNG从`9E3779B97F4A7C15`变为`44DA53DEC8EB16D8`。

### 组件Export/Import往返（DSPCore实际调用同一对方法）
- 在自然工作到90/180 ticks时调用真实 `c.Export(BinaryWriter)`→16 bytes；新实例 `Import`→核对progress90、completed0、RNG一致；再Export两字节串完全一致：`SNAPSHOT-PASS midProgress=90 restoredProgress=90 rngEqual=True rng=9E3779B97F4A7C15 completed=0 bytes=16 reexportIdentical=True`（中途尚未roll，故仍旧种子正常）。
- 自然完工后再次Export/Import：`POST-SNAPSHOT-PASS completed=1 progress=0 rng=44DA53DEC8EB16D8 rngAdvanced=True rngEqual=True bytes=16`。证明进度、完成数、已推进RNG均真实序列化恢复，且完工产出变为修复后的公平序列首个结果 `gear.photon_lance.mk1.fine.tpl1`。
- 同次最终自然PASS：`OUTAGE-PASS elapsedSimTicks=62 updateCalls=62 ... powered=False leftModule=1 leftData=1`；恢复后`PASS ... powered=True gridServe=1 updateCalls=242 completed=1 ... sample=gear.photon_lance.mk1.fine.tpl1 error=none`；242−62=180仍精确。自身Warning/Error=0。
- 证据 `docs/runtime-calibration-snapshot-v0.6.log`。最终Release/部署一致：`Atelier-Icarus.dll`2,170,368 bytes SHA256 `7BCB782CC572AC66961763C703B5D76826A793B67924F496939AE429E5402FE4`；Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`。归档 `LogOutput-20261219_144928-final-pid37992.log`；开关恢复false，临时实体已拆。
- **边界**：已证明DSPCore保存会用到的组件字节序列Export/Import往返；尚未用游戏UI把整局保存到盘再重启读档恢复（GameSave/LoadCurrentGame、DspCore SaveAuto注入的真实存档往返仍待验收）。


## 第14轮：真实整局存档落盘→进程重启→从磁盘恢复校准台并续跑（2026-12-19）

- 备份当前测试档 `_lastexit_.dsv/.dspcore/.moddsv` 与 `_autosave_0.*` 到 `_saves-backup-r14/`；新增默认false的 `Debug.CalibrationStationPersistSeed`、`CalibrationStationPersistVerify` 仅测试使用。
- **Seed进程（PID4396）**：在真实工厂生成校准台实体#4（pcId2），真实仓库存入未校准主炮#9058×1/T1数据#10009×1，自然加工到 `progress=90 completed=0 rng=9E3779B97F4A7C15`，日志 `SEED-READY ... requesting graceful Application.Quit to persist full game`；随后请求正常退出，游戏自身写出更新后的 `_lastexit_.dsv`(10,773,823 bytes)/`.dspcore`(31,218 bytes)/`.moddsv`，时间14:55:20。
- **Verify进程（PID39440，全新进程）**：游戏启动先加载默认资源档；插件通过原版菜单同款 `DSPGame.StartGame(GameSave.LastExit='_lastexit_')` 明确从磁盘加载该整局存档。实际恢复日志：
  - `Calibration station power consumer attached: entity=4 pcId=2 work=500 idle=80`（读档生命周期重新挂接耗电户）
  - `VERIFY-RESTORED entity=4 pcId=2 progress=91 completed=0 rng=9E3779B97F4A7C15 leftModule=1 leftData=1 existingVariants=0 timingDriverHeldForCapture=True`
  - Seed日志在progress90请求退出，存档实际快照前又推进1tick，所以磁盘恢复progress91；材料与未产出状态完整保留。
- 恢复后释放驱动，自然续跑到完工：`Calibrated photon_lance with T1 -> gear.photon_lance.mk1.fine.tpl1 (MK-1 Fine template 1), completed=1`；`RESUME-PASS restoredProgress=91 completed=1 finalRng=44DA53DEC8EB16D8 updateCallsAfterRestore=89 expectedRemaining=89 leftModule=0 leftData=0 outputVariants=1 sample=gear.photon_lance.mk1.fine.tpl1 error=none`。**91+89=180** 精确补齐T1总工时，RNG从恢复的初始种子推进到已变化状态，输入各扣1，仅1合法输出，错误0；随后移除临时实体。整进程MOD自身Warning/Error=0。
- 证据：`docs/runtime-persist-seed-v0.6.log`、`docs/runtime-persist-verify-v0.6.log`。最终部署哈希与Verify轮一致：`Atelier-Icarus.dll`2,176,000 bytes SHA256 `674853F1122AAFED27C7FF863C516F38582F0004ACA6FF33439D0307AEC6E51E`；Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`；归档 `LogOutput-20261219_150849-final-pid39440.log`。
- 三个调试开关（LiveSelfTest/PersistSeed/PersistVerify）均已恢复false；验证用临时实体已拆除；测试存档备份保留在 `_saves-backup-r14/`。`seedProgress=0`是该跨进程日志读取内存字段的展示值，真实Seed进程日志为progress90，以`runtime-persist-seed-v0.6.log`为准。
- **本轮完成**：真实整局存盘+新进程读盘恢复实体/组件/库存/进度/RNG并自然续跑完成。仍未完成：正常新档通过玩家制作/建造UI放置校准台、分拣器物流自动投取、TWK02定向模板、进度UI及其余大范围玩法。


## 第15轮：同一实体连续两轮校准与RNG序列（2026-12-19，PID40348）

- 将opt-in live selftest升级：真实仓库存入2套T1料（未校准主炮#9058×2、T1数据#10009×2），真实断电61tick验证两套均保留；重挂真实耗电户后不清理，等待同一校准台实体连续自然完成2次。
- 实机日志（`docs/runtime-calibration-twojobs-v0.6.log`）：`OUTAGE-PASS elapsedSimTicks=61 updateCalls=61 progress=0 completed=0 powered=False gridServe=0 leftModule=2 leftData=2`；`SNAPSHOT-PASS midProgress=90 completed=0 rng=9E3779B97F4A7C15`；第一轮 `Calibrated photon_lance with T1 -> gear.photon_lance.mk1.fine.tpl1 ... completed=1`；无需玩家干预自动开始并完成第二轮 `... -> gear.photon_lance.mk1.fine.tpl3 ... completed=2`。
- 完工后组件内存快照：`POST-SNAPSHOT-PASS completed=2 progress=0 rng=C4A18A6A296864C6 rngAdvanced=True rngEqual=True bytes=16`。最终：`PASS stationEntity=4 componentAttached=true pcId=2 powered=True gridServe=1 updateCalls=421 completed=2 progress=0 snapshotDone=True snapshotProgress=90 leftModule=0 leftData=0 outputVariants=2 distinctVariants=2 samples=gear.photon_lance.mk1.fine.tpl1x1,gear.photon_lance.mk1.fine.tpl3x1 error=none`；cleanup成功，MOD自身Warning/Error=0。
- **算术**：断电61次调用零进度；恢复后总调用421，工作调用421−61=360=2×180，精确连续完成两轮。两轮产出为同稀有度/同MK但不同模板tpl1/tpl3的两个不同合法变体，RNG终态较首轮后状态继续推进，证明不是固定结果、循环会跨多任务持续运行并按套扣除2份输入。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,176,000 bytes SHA256 `A7AF9805958A1CD9199B678CC002A73A1B063F7F51E12CCC8597BC32CFE20411`；Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`；归档 `LogOutput-20261219_151330-final-pid40348.log`；LiveSelfTest恢复false。
- 备注：本轮只测连续2个T1普通任务；最多仓容量24格（含输出占位）时的长期队列、自动出料/分拣器物流、传奇Essence扣料（代码有检查但实机未测）、各档时长实机仅T1验证；正常新档玩家制作/放置路径和TWK02/进度UI仍待验。


## 第16轮：Legend传说校准三输入门槛与360tick完工实机验证（2026-12-19，PID27376）

- 新增默认false的 `Debug.CalibrationStationLegendSelfTest`；真实生成校准台实体#4/真实耗电户pcId2，实际食材：未校准主炮#9058×1、传说校准数据#11551×1、首领源质先0。
- 实机日志（`docs/runtime-calibration-legend-v0.6.log`）：
  - `LegendSelfTest START entity=4 pcId=2 module=9058 legendData=11551 essenceSeeded=0 expectedWorkTicks=360`
  - 缺首领源质自然运行61次：`NO-ESSENCE-PASS updateCalls=61 progress=0 completed=0 leftModule=1 leftLegend=1 essence=0` — 确认传说额外材料门槛真实生效，不提前扣料。
  - 向同一真实仓投入首领源质：`ESSENCE-ADDED id=9416 count=1 baselineCalls=61`；无需再次操作，自动继续。
  - 完工：`Calibrated photon_lance with Legend -> gear.photon_lance.mk3.legendary.tpl1 (MK-3 Legendary template 1), completed=1`
  - `PASS completed=1 workCallsAfterEssence=360 expected=360 leftModule=0 leftLegend=0 leftEssence=0 outputVariants=1 distinctVariants=1 samples=gear.photon_lance.mk3.legendary.tpl1x1 rng=44DA53DEC8EB16D8 error=none`
  - cleanup移除临时实体；MOD自身Warning/Error=0。
- 结论：传奇数据在缺首领源质时停等且不扣未校准模块/传说数据；补入首领源质后精确工作360ticks=6秒，三类输入各扣1（未校准主炮1、传说数据1、首领源质1），产出唯一合法传说装备（MK-3 Legendary模板1），RNG推进至`44DA53DEC8EB16D8`。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,180,608 bytes SHA256 `A488B67B8C5BB70B34523E2144E1DC46DCC6B68FA98D8D86A7CB959A724E7DF0`；Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`；归档`LogOutput-20261219_151806-final-pid27376.log`。所有4个opt-in调试开关（Live/PersistSeed/PersistVerify/Legend）均恢复false，游戏停止。
- 仍待：T2–T5各档实机工时/输出覆盖、缺数据时停等与多档优先级（代码逻辑已做未逐档实测）、正常新档制作放置与分拣物流、TWK02、进度UI及更大范围系统。


## 第17轮：T1–T5全档位连续自然校准矩阵（2026-12-19，PID23016）

- 新增默认false的 `Debug.CalibrationStationTierMatrixSelfTest`；同一真实校准台实体#4/pcId2依次投入T1、T2、T3、T4、T5各一套未校准主炮+对应校准数据，不清理不重造；每完成一档插件才投入下一档，避免仓内最低档优先规则串档。
- 实机逐档结果（`docs/runtime-calibration-tiermatrix-v0.6.log`）：
  - `JOB-T1-PASS workCalls=180 expected=180 rng=44DA53DEC8EB16D8` → `mk1 fine tpl1`
  - `JOB-T2-PASS workCalls=180 expected=180 rng=C4A18A6A296864C6` → `mk2 fine tpl3`
  - `JOB-T3-PASS workCalls=240 expected=240 rng=715D0B71F1DBDF9C` → `mk2 rare tpl0`
  - `JOB-T4-PASS workCalls=240 expected=240 rng=909BDA9496FC9645` → `mk2 fine tpl2`
  - `JOB-T5-PASS workCalls=300 expected=300 rng=4EA5B2871F093955` → `mk3 rare tpl3`
  - 最终`MATRIX-PASS jobs=5 expectedWorkTicks=180+180+240+240+300=1140 actualWorkCalls=1140 totalOutputs=5 distinctSamples=gear.photon_lance.mk1.fine.tpl1x1,gear.photon_lance.mk2.fine.tpl2x1,gear.photon_lance.mk2.fine.tpl3x1,gear.photon_lance.mk2.rare.tpl0x1,gear.photon_lance.mk3.rare.tpl3x1 finalRng=4EA5B2871F093955 error=none`。
- 每档均验证：实际工时精确匹配180/180/240/240/300；RNG相对本档baseline变化；完成数递增1；累计输出数=已完成档数；每档投入的模块与数据均已耗尽、无错误。5件产物全为不同合法变体（包含MK/稀有度/模板均匀依赖随机roll，非按Tier强制品质；此为Core设计）。cleanup移除临时实体；自身Warning/Error=0。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,185,216 bytes SHA256 `0E99D218D7131D92CB25511AC213A4E167F74E84766D78E3E2F323930889AFAB`；Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`；归档`LogOutput-20261219_152335-final-pid23016.log`。5个opt-in开关全部恢复false，游戏退出。
- 覆盖汇总：T1/T2=180ticks；T3/T4=240；T5=300；Legend=360需额外首领源质，均已实机自然工时通过（Legend第16轮）。
- 仍未实测：混合多档数据时最低档优先的完整逐tick实机日志（逻辑按T1→T5→Legend遍历）；T2-T5与Legend的读取进度/断电/存读档组合（单档T1已验证这些横切机制）；正常新档玩家制作/放置与分拣物流、TWK02、进度UI及其他大系统。


## 第18轮：TWK02定向校准策略、Interop选择与γ模板全档实机验证（2026-12-19，PID19836）

- Core新增 `DirectionalCalibrationPolicy`：`RequiredKeyId="TWK02"`、`RandomTemplate=-1`、`Resolve(keyUnlocked,selectedTemplate,...)`；仅当键已解锁且选择0..3时传`templateLocked=true`固定模板，MK/稀有度roll与正常一致；未解锁、未选择或越界选择自动回退四模板随机。Core新增/扩展定向单元检查后 **483 passed / 0 failed**，Release 0警告0错误。
- 插件 `PluginSaveState` 新增 `[CoreSaveField("calibration-template")] int calibrationTemplate=-1`；EngineHost新增Interop命令 `<guid>:calibration.template`，接受 a/b/c/d、alpha/beta/gamma/delta、0..3或空/off/random/none/clear。未解锁TWK02时返回 `error=TWK02-locked;calibrationTemplate=off;mode=random-four-templates` 且不修改。
- 校准台完工roll改为读取实际运行时 `AtelierIcarusPlugin.RuntimeTalentState`（由SaveAuto赋值后同引用发布；定位到SaveAuto读档会刷新同一State对象，因此测试注入必须在存档加载后的运行时进行）调用 `DirectionalCalibrationPolicy.Resolve`。
- 实机opt-in `Debug.CalibrationStationDirectionalSelfTest=true`（同时在测试进程内打开矩阵harness）：真实存档加载后先用Interop选择γ验证未解锁被拒绝；随后仅在内存临时加TWK02并用Interop选gamma得到`calibrationTemplate=2;mode=direction-locked;MK=random;rarity=random`。同一真实校准台#4自然完成T1–T5：
  - T1 → `gear.photon_lance.mk1.fine.tpl2`，wrongTemplateOutputs=0
  - T2 → `mk2.fine.tpl2`，wrongTemplateOutputs=0
  - T3 → `mk2.rare.tpl2`，wrongTemplateOutputs=0
  - T4 → `mk2.fine.tpl2`（第二件同键库存x2），wrongTemplateOutputs=0
  - T5 → `mk3.rare.tpl2`，wrongTemplateOutputs=0
  - 各档日志 `talentSavePresent=True stateHash=-920721174 directionUnlocked=True selectedTemplate=2`，rollTemplate各档不同（113367537/1052181955/1790124068/1769651554/325624043）但全部输出template2；观察到的MK覆盖1/2/3、稀有度覆盖Fine/Rare，证明只锁模板而不锁MK/稀有度。
  - `MATRIX-PASS ... actualWorkCalls=1140 totalOutputs=5 directionMode=TWK02-selected-gamma(2) wrongTemplateOutputs=0 finalRng=4EA5B2871F093955 error=none`；工时/RNG终态与非定向矩阵一致。cleanup后`restored talent state after direction test: TWK02Present=False selectedTemplate=-1 stateHash=-920721174`；自身Warning/Error=0。
- 证据 `docs/runtime-calibration-directional-v0.6.log`。最终本地/部署哈希一致：`Atelier-Icarus.dll`2,189,824 bytes `F5018D116A9BB14F1053B4BC97AA69113A621A8C73E0B6C84ACFDB55E68C0CA1`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`。归档`LogOutput-20261219_154632-final-pid19836.log`。全部6个opt-in开关恢复false。
- **诚实边界**：定向策略和Interop选择已经接入并由真实校准台消费；但当前没有四分支升级页实际UI，玩家还不能通过正常玩法解锁TWK02/选择模板；本轮仅测试进程内临时解锁并在退出前恢复，不是完整玩家侧天赋解锁/操作验收。


## 第19轮：修正装备变体堆叠上限1→10并实机验证物流合并（2026-12-19，PID19652）

- 对照定稿v1.1 §4.3：180固定变体堆叠上限应沿用v0.4建议值**10**；检查发现注册时误写为1，导致相同变体占多个仓格、与“可堆叠进原版物流”不符且降低仓容利用率。Core变体身份/数值/图标未改，仅注册`.StackSize(10)`。
- 重跑TWK02定向γ的全档矩阵实机日志（`docs/runtime-calibration-stack10-v0.6.log`）：
  - T1/T2/T3后 outputs=1/2/3，occupiedOutputSlots=1/2/3。
  - T4后 outputs=**4**，occupiedOutputSlots=**3**：同一`gear.photon_lance.mk2.fine.tpl2`累计×2只占一个仓格，证明真实原版StorageComponent合并堆叠生效。
  - T5后 outputs=**5**，occupiedOutputSlots=**4**：五个变体（mk1 fine tpl2、mk2 fine tpl2×2、mk2 rare tpl2、mk3 rare tpl2）共占4格。
  - `MATRIX-PASS ... actualWorkCalls=1140 totalOutputs=5 occupiedOutputSlots=4 directionMode=TWK02-selected-gamma(2) ... finalRng=4EA5B2871F093955 error=none`；错误0、清理成功、测试状态恢复。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,190,336 bytes SHA256 `45DA1D7497DFE110E105C24F6E520A0396F48B75F9506F6F0A2D5777E0CF3D66`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`。Core测试483/0，编译0警告0错误；归档`LogOutput-20261219_155201-final-pid19652.log`；调试开关恢复false，游戏停止。
- 尚未实机：堆叠到10上限后的行为、仓满时新变体无格→进度保持/不扣料/腾格恢复（代码路径已设计但缺专门full-output实机日志）；分拣器取走堆叠产物；正常新档建造入口与其余大系统。


## 第20轮：满输出不扣料、保持进度、腾格后恢复产出实机验收（2026-12-19，PID29432）

- 新增默认false的 `Debug.CalibrationStationFullOutputSelfTest`：真实校准台实体#4小储物仓实际容量 **30格**；放入必需未校准主炮#9058×1、T1数据#10009×1，再以27种不同其它模块/数据/源质/原版材料各1填满剩余格，日志 `storageSize=30 occupiedSlots=30 fillerAdded=28`（含必需输入总计30）。
- 自然ticks到完工点并额外尝试60次，日志（`docs/runtime-calibration-fulloutput-v0.6.log`）：
  - `HOLD-PASS updateCalls=240 deltaCalls=240 progress=180 completed=0 powered=True leftModule=1 leftData=1 outputs=0 error=none`
  - 证明仓满时已完成应耗180tick但仍保持progress180、completed0、RNG未推进（无输出）、未扣未校准模块/T1数据、无重复尝试副作用；期间真实电网仍供电。
- 真实调用TakeItem移走1种填充物#10013：`FREED-SLOT filler=10013 removed=1 occupiedSlots=29 baselineCalls=240`。
- 下一自然tick即释放：`Calibrated photon_lance with T1 -> gear.photon_lance.mk1.fine.tpl1`；`RELEASE-PASS workCallsAfterSlotFreed=1 expected=1 completed=1 progress=0 leftModule=0 leftData=0 outputVariants=1 samples=gear.photon_lance.mk1.fine.tpl1x1 rng=44DA53DEC8EB16D8 error=none`。仅1个工作tick，RNG在成功承接输出时推进，输入恰好扣1，产出1件，错误0；cleanup移除测试实体。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,195,968 bytes SHA256 `3D92EDB48C4EF7A58E5B427BC17CDDCE163CEB8B4A3EE2B17FDB023F4EDD9490`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`。Core测试483/0，Release 0警告0错误；归档`LogOutput-20261219_155717-final-pid29432.log`；7个opt-in调试开关全部恢复false，游戏已停止。
- 备注：本轮满仓是30格装满测试，输出为空；未专门测试仓库内“同一变体堆叠已满10且余下仓格满”的混合边界；未测分拣器实际取放物流、正常新档玩家建造/校准UI、其余未实现大系统。
