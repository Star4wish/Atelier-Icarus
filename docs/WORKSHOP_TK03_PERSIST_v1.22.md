# 炼金工坊：含 TK03 额外配料槽方案的双建筑跨进程持久化验证（v1.22，2026-12-21 第156轮）

> 第19轮切片：把上一轮 Core 新增的 `BaseMaterialSlots + AddExtraIngredient`（TK03）方案放进真实整局存档往返——持久化验证的工坊 B 改用 3 种材料（echo/crystal/essence）与 `BaseMaterialSlots=2`、`AddExtraIngredient` 绑定 essence 的方案；新进程读盘恢复后仅临时原生启用 TWK01/TW04/TK03，B 成功自动重放（若槽位/op 未随盘恢复会在引擎 `extra_ingredient_slot_required` 或 `TK03_locked` 失败），确认方案各字段与 TK03 规则在真实组件链路生效。

## 1. 实现内容（`Plugin.WorkshopPersistHarnessUpdate`）

- **Seed 进程（工坊 B 改造）**：
  - B 库存由 `echo3/crystal2` 改为 `echo3@80[mist_echo]` + `crystal2@70[mist_crystal]` + `mat.boss.essence2@60[]`（stacksB=3）。
  - B 请求：产物 `workshop.persist.productB`，材料 m0 echo / m1 crystal / m2 essence；放置 m0×2（row0 col0/1）、m1（row1 col0）、m2（row2 col0，索引3）；`BaseMaterialSlots=2`；`PlanOps=[AddExtraIngredient(PlacementIndex=3)]`；`Capture(req,true,baseTicks3,basePower0)`；`SeedAutoStateForPersistenceTest(scheme, cycleTicks:1, batchProgress:0)`。
  - A 保持原样（echo5/crystal3/essence4，产物 `workshop.autoselftest.product`，baseTicks5，cycle3/bp5）。
  - 原生 TWK01（及 TK03）在 Seed 时均为 0；SEED-READY 日志带 `entityB=34;stacksB=3;echoB=3;crystalB=2;essenceB=2;...`。
- **Verify 进程**：
  - 恢复识别 B 的库存签名改为 `essence=2, echo=3, crystal=2`，恢复断言 B：`echo=3;crystal=2;essence=2;stacks=3;batchProgress=0;cycleProgress=1;hasScheme=True;ok=True`。
  - 临时原生科技在 TWK01=1/TW04=5 之外新增 **TK03=1**（保存原 `TechState`，结束/异常恢复并刷新，日志 `tk03AfterRestore=0`）。
  - B 续跑终态断言：`autoCompletedB=1;tw04GrantedB=0;batchProgressAfterB=5;cycleProgressAfterB=3;echoAfterB=1;crystalAfterB=1;essenceAfterB=1;productCountB=1`；产物数量改用 `invB2.GetTotalOfItem("workshop.persist.productB")` 统计（3 材料加权后产物实际品质 **86**，不再硬编码 90）；Interop 总量期望更新为 `activeBuildings=2;stacks=8;totalItems=13;autoBuildings=2`。
  - 清理两建筑并恢复原生 TWK01/TW04/TK03；成功条件含 `tk01After == 0 && tk03After == 0`。
- **首次 Verify 失败与修正**：首次 Verify（build `AA3B8982...`）恢复与 B 消耗都正确，Interop `#34{...workshop.persist.productBx1@q86[...]}`；但旧断言按固定品质90取产物数量得到 `productCountB=0;bDone=False` → `RESUME-FAIL`。改为按物品总数后重跑通过。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **587 通过 / 0 失败**（本轮无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,506,240 B SHA256 `6FE1BADB052E4149ED8B2A7BB9877AECC10FAA064B1C62A1B799B9507D8085AA`；`Atelier-Icarus.Core.dll` 107,008 B `81B65286D376969A40A32D77DE94692AB764653CC711485C9C36197A00DB36F8`。

### 2.2 Seed（最终构建）
- 备份测试档到 `C:\WorkWork\DSP MOD\_saves-backup-workshop-persist3`。
- `[WorkshopPersist] SEED-READY entityA=4;stacksA=3;echoA=5;crystalA=3;essenceA=4;batchProgressA=5;cycleProgressA=3;hasSchemeA=True;entityB=34;stacksB=3;echoB=3;crystalB=2;essenceB=2;batchProgressB=0;cycleProgressB=1;hasSchemeB=True;nativeTwk01=0;requesting graceful Application.Quit to persist full game`
- 正常退出写出 `_lastexit_`（含两座组件，`.dspcore` 约 48.1KB）。摘录 `logs/LogOutput-20261221_073814-previous.log` → `docs/runtime-workshop-tk03persist-seed-v1.22.log`（7行）。

### 2.3 Verify（新进程 PID 2068，`Debug.WorkshopPersistVerify=true`）
- `VERIFY-RESTORED restoredA[entity=4;echo=5;crystal=3;essence=4;stacks=3;batchProgress=5;cycleProgress=3;hasScheme=True;ok=True];restoredB[entity=34;echo=3;crystal=2;essence=2;stacks=3;batchProgress=0;cycleProgress=1;hasScheme=True;ok=True];restoredOk=True;pcIdA=2;pcIdB=27;nativeTwk01BeforeTemp=0;updateCallsA=0;updateCallsB=0`
- `INTEROP2 ok=workshopBuildings;activeBuildings=2;stacks=8;totalItems=13;autoBuildings=2;legacyAic2Stacks=0;buildings=[#4{...auto=保持(insufficient_inventory:m0) 5/5},#34{stacks=4;totalItems=4;items=carrier.elite.echox1@q80[+mist_echo];carrier.elite.crystalx1@q70[+mist_crystal];mat.boss.essencex1@q60;workshop.persist.productBx1@q86[+mist_crystal,mist_echo];batchProgress=5;hasScheme=true;cycleProgress=3;requiredTicks=3;basePower=0;auto=保持(insufficient_inventory:m0) 3/3}]`
- `RESUME-PASS ... restoredOk=True;autoCompletedA=2;tw04GrantedA=1;batchProgressAfterA=5;cycleProgressAfterA=5;echoAfterA=1;crystalAfterA=1;essenceAfterA=4;productCountA=3;autoCompletedB=1;tw04GrantedB=0;batchProgressAfterB=5;cycleProgressAfterB=3;echoAfterB=1;crystalAfterB=1;essenceAfterB=1;productCountB=1;ticksToTerminal=17;autoLastStatusA=insufficient_inventory:m0;autoLastStatusB=insufficient_inventory:m0;aDone=True;bDone=True;interopAggOk=True;twk01AfterRestore=0;tk03AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`
- 归档 `LogOutput-20261221_073943-final-pid2068.log` → `docs/runtime-workshop-tk03persist-verify-v1.22.log`（14行）。

### 2.4 正常配置回归（PID 44188，全开关 false）
- 退出后 `_lastexit_.dspcore` 回到 47,100B；PostLoad、`inspect-hook-attached`、`COMPATIBLE 221/221`；无 persist/自动/自检日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_074211-final-pid44188.log` → `docs/runtime-workshop-tk03persist-normal-v1.22.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **验证用临时原生科技**：Verify 仅在内存启用 TWK01=1/TW04=5/TK03=1，结束恢复并刷新（`twk01AfterRestore=0;tk03AfterRestore=0`）；未在实机验证“B 方案在原生 TK03 未解锁时保持 `TK03_locked`”（该门控由 Core 测试覆盖；本次 Verify 未观察 TK03=0 的锁定日志）。
2. **种子状态为测试构造**：B 的单轮/终态由种子库存与方案构造；B 产物品质由3材料决定为86，验证按物品总数断言而非硬编码品质；真实配方/物品目录仍未定稿。
3. **两座均 BasePower=0**：本轮验证不涉及跨重启供电/断电；B 未测电力消耗/断电。
4. **B 方案格式依赖新 Core**：`BaseMaterialSlots` 是 v1.21 新增方案尾字段；旧版方案记录不兼容（无发布旧档，测试存档已清理）。
5. 同前：识别靠库存签名；容错跑到终态（ticksToTerminal=17）不验证逐 tick 时序；未测 >2 座/跨星球/多工厂；无新 UI/截图；无玩家手动调合/保存启用自动方案 UI；TW01/TW02 暂缓；TK03 标签过滤等近似仍在。
6. 本轮首次 Verify 因断言产物固定品质90失败，已修正为按物品总数（3材料实际86）；最终构建 `6FE1BADB...` 的 Seed/Verify 均通过。
