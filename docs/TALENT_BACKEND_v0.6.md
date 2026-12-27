# 天赋持久化与操作后端（v0.6.0，2026-12-19）

> 四分支升级页的插件层后端起点；**不是已完成的天赋UI**，也不代表玩家当前能在正常界面操作。

## 已实现

- `TalentPersistence.cs`：在纯Core `TalentState` 与 `PluginSaveState` 间双向适配。
  - 同步 `TalentPoints / MechaLevel / MilestonePointsGranted / NormalRanks / UnlockedKeys / GearBonuses / Specialization`。
  - 新存档字段 `gear-bonuses`、`specializations`；既有 `talent-points`、`mecha-level`、`normal-ranks`、`unlocked-keys` 继续使用。
  - 所有分配/前置/专精/装备加成上限规则仍只在Core，适配器不复制规则。
- `TalentRuntimeConfig.Resolve(ProtoPhaseContext)`：将7个炼金关键节点稳定物品键解析为真实运行时物品ID。
- DSPCore Interop后端命令（字符串参数）：
  - `<guid>:talent.status`：返回持久化点数、机甲等级、普通节点已分配总和、已解锁炼金关键节点、TWK02定向解锁状态、运行ID解析状态。
  - `<guid>:talent.allocate "<节点ID> [等级]"`：仅炼金普通节点；Core `AllocateAlchemyNormal`原子校验3级上限与扣点，成功后写回 `PluginSaveState`。不授予或伪造点数。
  - `<guid>:talent.unlock "<关键节点ID>"`：Core `TryUnlockAlchemyKey`校验前置/已解锁/凭证；插件先检查真实 `GameMain.mainPlayer.package.GetItemCount(runtimeId)`，在Core消费回调内调用原版 `package.TakeItem(runtimeId,1,out inc)`恰扣1件且校验返回1，成功后才写入解锁集合。

## 实机运行时证据（PID7420）

- BepInEx加载v0.6.0，本MOD自身Warning/Error=0。
- `Talent runtime keys at PostLoad: resolved=7;keys=key.alch.auto_gear#9867,key.alch.calibration_prism#9030,key.alch.extra_slot_core#10517,key.alch.fusion_codex#10054,key.alch.starlink_dew#10630,key.alch.tetragon_sand#11819,key.alch.tuning_crystal#10115`
- `Talent initial state at PostLoad: talentPoints=0;mechaLevel=1;alchemyNormalAllocated=0;alchemyKeys=;alchemyDirectional=False;runtimeKeyIdsResolved=True`
- 证据：`docs/runtime-talent-backend-v0.6.log`。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,203,648 bytes SHA256 `6B2A039FF80DAB6A141566B14A51DD5A83D9FE74574905C38FA3740F630C0EB8`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`。Core测试483/0，编译0警告0错误；归档`LogOutput-20261219_160255-final-pid7420.log`。无调试开关被打开。

## 验收边界/未完成

1. 本轮实机只读取了 `talent.status` 后端与7个ID解析；**尚未通过运行中的Interop实际调用** allocate/unlock 完成正/负向命令测试（方法已编译注册，Core分配/解锁规则已有离线测试）。
2. 没有四分支升级页视觉/点击界面；玩家仍无法在游戏内正常获得/花费点数、点普通节点、消耗凭证解锁关键节点。Interop只是后续UI的控制器后端。
3. 未接等级升级事件/每5级+2点到游戏实际exp升级；当前只有状态字段与Core账本，没有把真实机甲升级事件写入点数。
4. 未实现战斗三系在升级页的展示/点击/专精/重置；未接旧206项科技停用隐藏。
5. TWK02校准台读取持久状态并已验证锁定模板，但正式解锁仍需未来UI解锁凭证后通过Interop/后续控制器完成。


## 第22轮：Interop allocate/unlock运行中正负向实测（PID40004）

- 新增默认false的 `Debug.TalentBackendSelfTest`，仅在测试进程内把真实`EngineHost`/`RuntimeTalentState`置为可控基线并临时给10点；真实玩家背包临时加入1枚测试凭证，全部在`finally`恢复，不写盘。
- 实机日志（`docs/runtime-talent-backend-selftest-v0.6.log`）：
  - `insufficient=[error=insufficient_points;points=0;needed=1]`
  - `invalidLevel=[error=invalid_levels]`；`overRank=[error=max_rank;node=TW04;rank=0;max=3]`
  - `keyAsNormal=[error=unknown_or_key_node:TWK02 (use talent.unlock for keys)]`
  - 无凭证：`missingItem=[error=missing_key_item;node=TWK02;item=key.alch.calibration_prism#9030;have=0]`
  - 前置不足负向：真实背包加入1枚调律结晶#10115后尝试TK01→`failedPrereq=[error=prerequisite_or_consumption;node=TK01;requiredKey=key.alch.tuning_crystal;inventoryBefore=1]`，`noConsumeOnFail=True`，凭证未扣、TK01未解锁。
  - 正向点数：`alloc04=[ok=allocated;node=TW04;levels=2;rank=2;pointsLeft=8;pointsSpent=2]`；`alloc05=[ok=allocated;node=TW05;levels=1;rank=1;pointsLeft=7;pointsSpent=1]`；`pointsOk=True`。
  - 正向解锁：向真实玩家背包加入1枚校准棱镜#9030后 `unlock=[ok=unlocked;node=TWK02;consumed=key.alch.calibration_prism#9030x1;inventoryAfter=0;unlockedKeys=TWK02]`，`unlockOk=True`；`Host.SelectCalibrationTemplate("gamma")`成功后`calibrationTemplate=2;mode=direction-locked;MK=random;rarity=random`。
  - `TalentPersistence.Load`回读TW04=2/TW05=1/TWK02已解锁/directional可用，`adapterRoundTrip=True`。
  - 清理恢复：`RESTORED points=0 TW04=0 TW05=0 TWK02=False template=-1 prismInventory=0 tuningInventory=0`；MOD自身Warning/Error=0。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,207,744 bytes SHA256 `B6A9E2C693282E9BFA362EB3D1C8B26BFE85AC446B889ABAB1A2D985F4DCD33C`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；Core测试483/0，0警告0错误；归档`LogOutput-20261219_160810-final-pid40004.log`；第八个开关`TalentBackendSelfTest`恢复false，其余7个维持false，游戏已停。
- **边界更新**：Interop写后端已通过运行中正负向调用+真实玩家背包扣件/未扣件；但调用者是测试harness而非玩家界面，10点仅内存临时且已恢复。仍无升级页UI、无游戏真实升级事件发点、无战斗三系页面。


## 第23轮：等级事件发点后端与幂等实测（PID40468）

- 规格核对：v1.1 §5.5及`天赋点来源_v1.1.csv`规定基础1–50每级+1、每5级再+2，累计70；v0.4 §6.1只说明经验来自击杀/探索/里程碑且“前快后慢”，**未给具体XP曲线数值**。因此不臆造XP公式，也不把原版`Mecha.coreLevel/thrusterLevel`当成本MOD成长等级；先实现可被未来经验聚合器/升级事件调用的等级发点后端。
- 插件新增Interop `<guid>:talent.level <目标等级>`，`EngineHost.AdvanceMechaLevel`仅委托Core `LevelPointLedger.AdvanceToLevel`，成功后 `TalentPersistence.Store`写回；非法输入/降级拒绝，超出50 clamp，重复同级零奖励；无任何旧科技折算字段/分支。
- 新增默认false的 `Debug.TalentLevelEventSelfTest`，只内存临时设基线并在finally恢复。实机日志（`docs/runtime-talent-level-selftest-v0.6.log`）：
  - `invalid=[error=invalid_level]`、`zero=[error=invalid_level]`
  - `to5=[ok=level;from=1;to=5;requested=5;awardedPoints=6;pointsBefore=0;pointsAfter=6;legacyConversion=0]`：跨过2/3/4级各1、跨level5给1+额外2，共6。
  - `repeat5=[ok=level;from=5;to=5;requested=5;awardedPoints=0;pointsBefore=6;pointsAfter=6]`，`repeatNoDoubleGrant=True`。
  - `decrease=[error=level_cannot_decrease;current=5;requested=4]`，状态保持6点/5级。
  - `to50=[ok=level;from=5;to=50;requested=50;awardedPoints=63;pointsBefore=6;pointsAfter=69]`（到50累计基础50+额外20=70，其中level1初始1由新档初始化单独给，故1→50后端跨级合计69）。
  - `above=[ok=level;from=50;to=50;requested=99;awardedPoints=0;pointsBefore=69;pointsAfter=69]`，`capAt50=True`。
  - `newSaveInit=1 initAgain=0 initOk=True`（全新Core TalentState初始1级1点且幂等）；`adapterRoundTrip=True legacyConversion=0`。
  - `RESTORED level=1 points=0 ranks=0 unlocked=0`，MOD自身Warning/Error=0。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,211,840 bytes SHA256 `2E9311A74412F943E346EF1C9E67F199AE57ACDBF7A7DF5CC41AC024B1BB94BB`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；Core测试483/0，0警告0错误；归档`LogOutput-20261219_161804-final-pid40468.log`；`TalentLevelEventSelfTest`恢复false。
- **边界**：本轮验证的是等级事件发点后端（命令被测试harness实际调用）；尚未自动监听真实游戏等级/经验来源、无XP曲线/累积器、无新档自动初始化落盘、无玩家UI显示等级/点数、无里程碑发点。等级后端未接后续游戏事件前，不能称为完整经济系统。


## 第24轮：里程碑发点后端与已知可达79点实测（PID22008）

- 新增Interop `<guid>:talent.milestone <累计唯一里程碑点数>`，`EngineHost.UpdateMilestonePoints`委托Core `TalentState.AddMilestonePoints`/`MilestonePointsGranted`：只按累计已达成总量补差，重复/降低不倒扣不重发，最高配额10；写回持久化State。
- 定稿和来源表仍缺1点具体里程碑事件明细（已知可达79、设计上限80），因此本轮只实现可信事件聚合器可调用的累计发点后端，不臆造具体事件映射或额外赠送1点。
- 新增默认false的 `Debug.TalentMilestoneEventSelfTest`，只内存基线、finally恢复。实机PID22008输出（`docs/runtime-talent-milestone-selftest-v0.6.log`）：
  - `invalid=[error=invalid_milestone_total]`、`negative=[error=invalid_milestone_total]`。
  - `to5 -> grantedAfter=5 awardedPoints=5 pointsAfter=5`。
  - 重复`repeat5 -> grantedAfter=5 awardedPoints=0 pointsAfter=5`；降低`lower3 -> grantedAfter=5 awardedPoints=0 pointsAfter=5`，不回收不倒扣。
  - `to10 -> grantedAfter=10 awardedPoints=5 pointsAfter=10`；`over12 -> grantedAfter=10 awardedPoints=0 pointsBefore=10 pointsAfter=10 cap=10`。
  - 随后的`level50=[ok=level;from=1;to=50;requested=50;awardedPoints=69;pointsBefore=10;pointsAfter=79;legacyConversion=0]`；`reachableKnown79=True adapterRoundTrip=True`。
  - `RESTORED level=1 points=0 milestones=0`；MOD自身Warning/Error=0。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,214,912 bytes SHA256 `FD313A7B4D3574870475A7716F13D23C6C9ADE9E8E01BA814864AFC2A5F1D9D3`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；Core测试483/0，编译0警告0错误；归档`LogOutput-20261219_163312-final-pid22008.log`；`TalentMilestoneEventSelfTest`恢复false，游戏优雅退出。
- **启动异常记录**：本轮前两次启动异常（PID41024启动前日志被既有IcarusII sidecar EPERM/BuildBarTool缺依赖等告警归档；PID4044加载中无响应后强制结束；PID20308加载`_autosave_tmp`后退出），均未见本MOD自身错误。第三次单实例启动PID22008成功完成本自检并干净退出。异常日志归档`*failed-pid41024/4044/20308*`，不将启动器告警归为本MOD通过项，也不声称修复了其它插件。
- **边界**：里程碑后端仅由测试harness实际调用；未自动检测戴森球25/50/75/100%或巢穴首杀事件，未映射缺失的1点明细，无玩家UI显示或领取。等级/里程碑点数合计已知可达79，设计上限80仍差1点来源。


## 第25–26轮：首次初始化真实落盘、发现SaveAuto不持久化并改用显式编解码器（PID13124保存 / PID39072读回）

### 发现
- 增加`progression-initialized`并尝试在`Update`首次初始化。内存日志`ONE-TIME initialized=true points=1`，但退出后DSPCore `.dspcore`旧AutoSave块内仍为`progression-initialized=false,talent-points=0`；显式`StartGame(LastExit)`重新加载后仍0，说明不是读档探针时机，而是实际持久化未保存运行时更改。
- 逐字节解码旧AutoSave块（int type4、bool type1）确认为0；安装版`DspCore.Saves.Auto`虽返回原对象，但本项目运行链上SaveAuto导出未反映State更新，未继续依赖。
- 改用 `mod.Save(export, import, intoOtherSave)`受控委托 + `PluginStateCodec`（`AIC2` magic=0x32434941，格式version2），导出闭包直接读实时`liveState`，完整写schemaVersion/progressionInitialized/mechaLevel/talentPoints/milestonePointsGranted/calibrationTemplate/bossWheel/acceptedEvents/normalRanks/unlockedKeys/gearBonuses/specializations/recentLootEventIds；旧AutoSave/无魔数块读时回退默认（不支持旧开发档迁移）。
- 加回调诊断后发现启动加载期间`INTO-OTHER-SAVE reset-defaults`发生两次；早先初始化在Update早期被后续重置清空。最终把首次初始化从早期Update/DataPostLoad移至**稳定可玩条件**：`GameMain.isRunning && gameTick>20 && localPlanet.factoryLoaded`，且`_progressionInitChecked`每进程只执行一次。

### 最终实机持久化证据
- 保存运行PID13124：日志顺序含`INTO-OTHER-SAVE`×2（加载阶段）→`ONE-TIME initialized=true grantedPoints=1 points=1`→退出`EXPORT initialized=True points=1 level=1`。
- 新`_lastexit_.dspcore`大小31,006字节，尾部魔数`41 49 43 32`=`AIC2`；解析头：schemaVersion1, progressionInitialized=**01**, mechaLevel=1, talentPoints=**1**, milestones0, calibrationTemplate=-1, masks等。旧文件无`AIC2`。
- 新进程PID39072启用`PersistVerify=true`显式`DSPGame.StartGame(LastExit)`加载磁盘存档：`IMPORT-BEGIN`→`IMPORT-DONE initialized=True points=1 level=1`；探针`RELOAD-PROGRESSION initialized=True level=1 points=1 milestones=0 normalRanks=0 unlockedKeys=0`。该读回确认初始化标记与1点完整恢复，不再重发；自身错误0。
- 证据`docs/runtime-progression-codec-ordering.log`、`docs/runtime-progression-codec-reload.log`、`docs/runtime-progression-explicit-run1.log`。最终DLL/部署一致：`Atelier-Icarus.dll`2,219,008 bytes SHA256 `1DB2562DA20741E8588860413A6B78D7D067E8B93EAD2A32CBC225A93BD8F96C`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；测试483/0，0警告0错误。归档`LogOutput-20261219_185606-final-pid39072.log`；`PersistVerify`恢复false，游戏退出。
- 备注：测试存档由旧开发档初始化，保留了一次性1点/标记true；旧版AutoSave状态块不能读入新AIC2格式，按不支持旧档处理回退默认。先前Interop内存自检不涵盖此持久化缺陷，本轮已用真实保存/重新Import修正。


## 第38轮：普通点重置后端与实机自检（v0.7.0，PID24824）

- Core `TalentState.ResetNormalTalents()`只返还普通rank并清空NormalRanks/三系Specialization；不清UnlockedKeys、不返还关键道具、不把GearBonuses折成点数；重复重置返还0。新增Core断言后测试 **486通过/0失败**。
- Interop `<guid>:talent.reset`调用同一Core规则并持久化；不产生Legacy折算。
- 实机 `TalentBackendSelfTest` PASS：先分配TW04=2、TW05=1（点10→7）并解锁TWK02/选γ；重置 `refunded=3;pointsBefore=7;pointsAfter=10;normalRanksBefore=2;normalRanksAfter=0;specializationsCleared=true;unlockedKeysPreserved=1;keyItemsNotReturned=true;legacyConversion=0`；再次重置`refunded=0`、仍10点/1关键。持久化回读关键仍解锁、定向有效。
- finally恢复原测试态`points=0 TW04=0 TW05=0 TWK02=False template=-1 prismInventory=0 tuningInventory=0`；自身Warning/Error=0。
- 证据`docs/runtime-talent-reset-selftest-v0.7.log`。最终v0.7.0本地/部署哈希：`Atelier-Icarus.dll`2,244,608 bytes `1DD990BFDB934223A83F3FF85DC4A824D05EFEB40CBFBC7AD92CE39CCAE1E047`；Core 62,976 bytes `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；归档`LogOutput-20261219_202248-final-pid24824.log`；开关恢复false，游戏退出。
- 边界：仅后端/自检，无正式升级页重置按钮、无确认/冷却/费用等UI策略（v1.1未在此定义额外重置费用，勿沿用v0.4旧重构协议猜测）；未实机覆盖三系专精/战斗ranks重置与真实背包关键道具保留，Core独立断言覆盖部分。


## 第39轮：三系战斗普通分配/关键凭证解锁后端（v0.7.0 PID34988）
- 新增Interop `talent.combat.allocate "<nodeId> [levels]"`（Core AllocateCombatNormal/Core上限3与共享点数）与 `talent.combat.unlock "<keyNodeId>"`（Core TryUnlockCombatKey校验每系已投普通点/专精，真实背包扣除1枚阵营凭证）。全部经`TalentPersistence.Store`写回AIC2 State。
- 新增默认false的`Debug.CombatTalentBackendSelfTest`仅内存临时操控并在finally恢复；实机PID34988日志（`docs/runtime-combat-talent-selftest-v0.7.log`）：
  - 用炼金节点TW04调战斗分配：`error=unknown_combat_normal_node:TW04`。
  - 无凭证尝试解锁row5：`error=missing_key_item;node=CK-fire-5-0;item=key.combat.fire.dawn#10192;have=0`。
  - 分配：`combat.fire.r06.c0 x3 → rank3 pointsLeft7`；`combat.fire.r06.c1 x1 → rank1 pointsLeft6`，`allocOk=True`。
  - 临时向真实玩家背包加1枚启明灵露#10192：`unlock=[ok=unlocked;node=CK-fire-5-0;tree=Fire;row=5;branch=共通;consumed=key.combat.fire.dawn#10192x1;inventoryAfter=0;points=6;unlockedKeys=1]`，`unlockOk=True`；关键不扣点。
  - 重置：`refunded=4;pointsBefore=6;pointsAfter=10;normalRanksBefore=2;normalRanksAfter=0;unlockedKeysPreserved=1;keyItemsNotReturned=true`。`resetOk=True`。
  - `RESTORED points=0 ranks=0 unlocked=0 dawnInventory=0`；MOD自身Warning/Error=0。
- 最终v0.7.0 Release/部署一致：`Atelier-Icarus.dll`2,249,728 bytes SHA256 `BF194471F8F981D05276E89045355E54B3FE53D56665475784525A39A327F43F`；Core 62,976 bytes `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；Core测试486/0，0警告0错误；归档`LogOutput-20261219_202830-final-pid34988.log`；开关false，游戏已停。
- **仅后端实测范围**：覆盖火力单系row5普通/关键、共享点数、缺凭证拒、实扣1、重置保留关键；未逐系/逐行/逐分支实机，不涵盖row10星契、row15专精锁定、row20、row25冠冕；这些由Core现有规则/离线测试覆盖部分，战斗实际效果仍未接Mecha。无正式UI。


## 第40轮：火力深链row10/15/20/25扩展自检未完成（环境准备失败，不计通过）
- 扩展自检计划内存80点给8个火力普通节点各3级共24点，再以真实凭证依次解锁row10/15/20/25；准备多枚凭证时真实玩家背包`AddItem`未完整成功，抛`cannot seed combat voucher for test`，未到规则断言。开关恢复false，PID39164已停止。
- finally日志RESTORED points=0 ranks=0 unlocked=0 dawnInventory=0；只确认dawn清理，其他凭证若部分加入未逐项清理，r33测试档仍不可信，后续必须新档重跑并逐项记录/回滚。
- 本轮无新增已验证玩法；第39轮火力row5 PASS仍有效，原始摘录另存`docs/runtime-combat-talent-row5-v0.7.log`。row10/15/20/25专精链仅Core离线覆盖，不能称实机通过。
- 最终v0.7.0本地/部署一致含默认关闭的扩展测试：DLL SHA256 `C1374D5AE7010101439212565F37234DCF7FF6586A310DAC617ABE1CF25AACF4`；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0、0警告0错误；归档`LogOutput-20261219_203235-final-pid39164.log`，游戏停止。


## 第42轮：临时扩容仍未能准备凭证（仍未通过）
- 给r33测试档尝试Selftest `pkg.SetSize(original+16)`并在finally回滚各战斗凭证到原始计数/恢复size；但首次`AddItem(dawnId,1)`仍返回非1，自检在第40轮同一准备点抛异常中止。证实不能把r33失败简单归因容量，可能涉及玩家package有效槽限制/返回语义/物品运行时映射，需记录AddItem返回与rem/原count/ID再定位。
- 未执行row10/15/20/25任何规则断言，不改变第39轮row5有效证据与待修状态。开关恢复false，已停止PID17684，r33档仍不可信；最终源码包括默认关闭的测试扩容尝试，不构成玩法进展。


## 第43轮：三系火力专精深链实机PASS，更正第40–42轮准备失败（PID40664）
- 自检加入详情/完整回滚：战斗凭证ID→原库存基线、dawnId/added/remainInc/countBefore、玩家package.size；临时将package size+16以给多凭证准备空间，finally按每个战斗凭证原计数逐项扣回并恢复size。此前失败定位为测试档有效可入包性/准备瞬态，并非Core规则错误；本轮不改产品规则。
- 实机日志（`docs/runtime-combat-talent-deep-v0.7.log`）：
  - `CombatTalentTest PASS ... deepAlloc24=True`：8个火力普通节点各3级，Fire spent24，80→56点。
  - `chain=[row10=True:CK-fire-10-0:key.combat.lance.star; row15=True:CK-fire-15-0:key.combat.lance.star; row20=True:CK-fire-20-0:key.combat.lance.star; row25=True:CK-fire-25-0:key.combat.lance.crown;] chainOk=True`。
  - 三次同分支星契分别用真实背包同种`key.combat.lance.star`各1（共3件）；row15设置火力专精branch0；row25冠冕`key.combat.lance.crown`1；所有关键解锁不扣普通点（仍56）。
  - `deepReset=[ok=reset;refunded=24;pointsBefore=56;pointsAfter=80;normalRanksBefore=8;normalRanksAfter=0;specializationsCleared=true;unlockedKeysPreserved=5;keyItemsNotReturned=true] deepResetOk=True`：重置只返24普通点，row5/10/15/20/25共5关键保留，专精清空、凭证不返还。
  - `RESTORED points=0 ranks=0 unlocked=0 dawnInventory=0`，finally逐项回滚所有其它战斗凭证到原计数并恢复package.size；MOD自身Warning/Error=0。
- 最终v0.7.0本地/部署一致：DLL 2,252,288 bytes SHA256 `6B208FEC20CBCA779240B816A4947C8942EDE0EF6BBBA2DA8523FEFA0EEFED87`；Core同前`E239F8DC...B399`；Core测试486/0，编译0警告0错误；归档`LogOutput-20261219_203914-final-pid40664.log`；开关false，游戏已停。
- 实测覆盖：火力单树row5→10→15→20→25正向与同分支星契3件/专精/冠冕/重置保留。未实机：row15错误分支拒绝/后续锁定、其它两系全链、星契跨分支混用拒绝、玩家UI；这些仍待干净新档和正式UI。r33测试档被临时扩容后已恢复size/物品，仍不宣称其库存归属干净可信。


## 第44轮：三系战斗状态查询 + AIC2状态往返（v0.7.0 PID3408）
- 新增Interop `<guid>:talent.combat.status`：从持久化State/TalentState返回共享点数、Fire/Survival/Mobility各自已投普通点、各系Specialization、已解锁combatKeys计数/炼金key计数、gearBonuses计数；供未来统一升级UI绑定。
- 扩展CombatTalentBackendSelfTest：Fire深链成功后（普通8节点24点、row5/10/15/20/25五关键、专精0、56点）检查状态字符串`talentPoints=56;fireSpent=24;survivalSpent=0;mobilitySpent=0;fireSpecialization=0;...combatKeys=5;...gearBonuses=0`；再通过`PluginStateCodec` AIC2内存Export/Import到新State核对Fire已投24、spec0、5关键、combat.fire.r09.c1 rank3；随后执行重置（返24→80、各系Spent0、专精-1、关键5保留）。整体实机PASS，finally恢复points/ranks/unlocked/凭证库存与package.size，自身错误0。
- 证据：实机日志输出已核对，但本轮直接启动进程最终归档`LogOutput-20261219_204146-final.log`仅43KB启动前缀，未包含完整自检行（归档不完整风险）；截图/转录位置`docs/runtime-combat-talent-status-codec-v0.7.log`未能从最终归档提取到CODEC/PASS行，需后续以标准dev-loop启动重出完整归档。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,254,848 bytes SHA256 `E279A5749609FE5BCF14F6F51B2BE816D33386E7D2AB7F1E9E2478BBF4ADE718`；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；Core486/0，编译0警告0错误；`CombatTalentBackendSelfTest=false`，游戏已停。
- 边界：仅新增只读状态接口/内存往返验证，不改变规则/无UI；AIC2战斗状态真磁盘重验仍可后续做，状态字符串供后续UI/诊断不应直接暴露为正式界面。


### 第45轮：标准重启补全归档，第44轮状态/codec证据升级为完整
- 同一二进制（哈希未变）用标准`dev-loop up`重启PID39404，启用默认关闭的`CombatTalentBackendSelfTest`，完整日志出现`CODEC-ROUNDTRIP-PASS fireSpent=24 specialization=0 unlockedKeys=5`、`[CombatTalentTest] PASS ... deepAlloc24=True chainOk=True statusOk=True deepResetOk=True afterStatusOk=True`及`RESTORED points=0 ranks=0 unlocked=0 dawnInventory=0`；自身错误0。
- 标准`dev-loop down`完整归档`LogOutput-20261219_204603-final-pid39404.log`（2,506,376 bytes），从中提取3行到`docs/runtime-combat-talent-status-codec-v0.7.log`。第44轮归档不完整的限制在本轮补证后消除（第44轮当时短归档仍保留为历史，不删除）；证据链现包含状态查询、AIC2往返、专精深链/重置、清理。
- 开关恢复false，游戏已停；部署哈希仍`Atelier-Icarus.dll`2,254,848B `E279A5749609FE5BCF14F6F51B2BE816D33386E7D2AB7F1E9E2478BBF4ADE718`、Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`。本轮只补齐验证归档，无产品代码变更，仍无UI/实际效果。


## 第46轮：专精排他与重复解锁负向实机通过（PID27796，完整归档1,096,514B）
- 在`CombatTalentBackendSelfTest`火力正链完成后追加负向（利用测试package临时扩容及finally全21类战斗凭证按原计数回滚）：
  - 错误分支row15：背包放入1枚对应凭证后调用`Host.UnlockCombatKey("CK-fire-15-1")`，实机`error=prerequisite_or_specialization;node=CK-fire-15-1;inventoryBefore=1;consumed=0`，`voucherRemains=True`、不加入unlockedKeys、点数56、专精仍0；`wrongRow15=True`。
  - 错误分支row20：此时背包仍有前一枚未耗凭证，再放入1枚row20分支1凭证调用`Host.UnlockCombatKey("CK-fire-20-1")`，返回`error=prerequisite_or_specialization;node=CK-fire-20-1;inventoryBefore=2;consumed=0`，`voucherRemains=True`；`wrongRow20=True`。两枚未耗凭证在finally按各自基线扣回。
  - 重复row10已解锁：`Host.UnlockCombatKey("CK-fire-10-0")`返回`error=already_unlocked;node=CK-fire-10-0`，点数56、关键仍5；`duplicateRow10=True`。
  - `negOk=True`整体`[CombatTalentTest] PASS`；`CODEC-ROUNDTRIP-PASS fireSpent=24 specialization=0 unlockedKeys=5`；重置返24→80、专精-1、5关键保留；`RESTORED points=0 ranks=0 unlocked=0 dawnInventory=0`，自身错误0。
- 本轮只有测试增强，无产品规则/接口改动；Core无改动、486/0。最终v0.7.0 Release/部署一致：`Atelier-Icarus.dll`2,255,872 bytes SHA256 `064B81A563269284714C14F38379C6F24F736B6D54EF09D3A8CD9E5B7B04B8C8`；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；完整归档`LogOutput-20261219_205017-final-pid27796.log`，提取3行`docs/runtime-combat-talent-negative-v0.7.log`；开关false，游戏停。
- 覆盖更新：Fire单树正链+专精排他负向有真实背包证据；仍未实机跨系/全部九分支/其它两系完整深链，跨分支错误凭证已拒，但“共用星契错误类型/跨系凭证误用”和实际UI/战斗效果未覆盖。


## 第47轮：首个游戏内可交互升级页原型（PID38284）
- 新增`PrototypeUpgradePanel`（默认true、初始隐藏，F9切换）Unity OnGUI原型：只读`UpgradePanelText`汇总共享点、三系spent/spec/keys、炼金ranks/keys、gearBonuses；按钮调用现有Host分配节点与重置（Reset两步确认）；不增加规则。
- 实机真实F9/前景点击：点1/rank0 → `TW04 rank1 pointsLeft0` → Reset确认 → `refunded=1 pointsBefore0 pointsAfter1 normalRanks1→0`；截图见`docs/UPGRADE_UI_PROTOTYPE_v0.7.md`；日志`docs/runtime-upgrade-panel-prototype-v0.7.log`；自身错误0。完整归档`LogOutput-20261219_205920-final-pid38284.log`14,973,593B。
- 最终DLL 2,261,504 bytes SHA256 `1BFF8A3D25D795F95175D25338D2E94CC8DC24950EDEC874ACED6100302240C1`，Core不变；Debug selftest全false；`PrototypeUpgradePanel=true`为UI原型配置不是测试作弊。
- 明确偏差：入口未接原版科技页升级标签；窗口背景透底导致教程/基地文字重叠；英文基础按钮/布局粗糙；只5个普通节点+1重置，无全量节点/图标/tooltip/关键解锁/专精三选一/存读UI测试；仅原型，不关闭设计偏差。


## 第48轮：原型可读性+状态反馈，真实UI驱动战斗普通点（PID41560）
- 不透明背景/状态行/动作包装已修；真实CUA点击Fire r06.c0→面板`points0 FIRE spent1`，`Last action ok=allocated...tree=fire`；两步Reset→`refunded=1 points0→1 FIRE spent0 normalRanks1→0`；自身错误0。完整日志/截图见`UPGRADE_UI_PROTOTYPE_v0.7.md`；最终DLL `8AC1CC593D9AB113B38DCD96F0C694A08947D706DB897485A4A20F13BEB91926`(2,262,528B)，Core不变。
- 只是可读性与反馈改进/UI触发普通战斗分配后端，无实际属性效果、非最终UI。


## 第49轮：原型关键尝试按钮与缺凭证反馈（PID40700）
- UI新增7炼金关键+Fire CK-5按钮调用现有Host解锁，真实CUA点击TWK01与Fire CK-5均显示`error=missing_key_item;...have=0`，点/rank/key不变，自身错误0。证据`UPGRADE_UI_PROTOTYPE_v0.7.md`/`runtime-upgrade-panel-keyattempts-v0.7.log`；最终DLL `6A6A58E216F24773E3FF7DB3A12E3B0B700554EB9186B95A89BA597CA474C3D7`(2,263,552B)，Core不变；486/0。只增加原型负向反馈，不证明关键正向UI/全部关键/专精选支完成。


## 第50轮：重置预览与停止冻结
- `talent.reset`同规则；UI确认前新增Host只读`ResetPreviewText`，实测Fire普通1级时预览返1点/0专精/0关键、凭证不返。仅预览已证，确认Reset当前档未执行；最终磁盘points0。停止开发审查见`FINAL_REVIEW_SNAPSHOT.md`，最终哈希DLL `B7CC0D7B8F79216DE8ABA172C467A6DB1DAEB0C17D13E3C0FB2BBC9F90E1C28F`，Core不变；486/0。
