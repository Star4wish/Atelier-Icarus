# 炼金工坊：K类凭证取出→真实背包→解锁关键节点消耗联调（v1.24，2026-12-21 第158轮）

> 第21轮切片：把上一轮“取出凭证到真实背包”与已有炼金关键节点解锁后端接通验证——在 UI 自检中，工坊自管库存里的 `key.alch.auto_gear` 取出到真实玩家背包后，通过 `Host.UnlockAlchemyKey("TWK01")` 消耗其中1件并成功解锁 TWK01（前置普通等级临时置 TW01=1/TW02=1），随后完整恢复天赋状态、背包与组件库存。无生产逻辑改动，仅扩展自检。

## 1. 实现内容（`Plugin.AlchemyWorkshopUiSelfTestUpdate` keys 用例）
- 原有：组件库存写 `key.alch.auto_gear×2@95[mist_echo]` + `key.alch.tuning_crystal×1@60[quality]` + 非 key 动态产物；调用 `WithdrawFixedKeys` 后断言两 K 凭证进入真实背包（+2/+1）、非 key 留组件。
- 新增解锁联调（在背包清理前）：
  1. 保存 `AtelierIcarusPlugin.RuntimeTalentState` 原 `normalRanks`（深拷贝字典）、`unlockedKeys`（拷贝列表）、`talentPoints`、`mechaLevel`、`milestonePointsGranted`。
  2. 临时设置 `normalRanks["TW01"]=1`、`normalRanks["TW02"]=1`（TWK01 原生前置），并将 `"TWK01"` 从 `unlockedKeys` 临时移除以保证锁定。
  3. 记录 `pkgKeys.GetItemCount(keyIdA)`（auto_gear 当前数量 = 原始 +2），调用 `Host.UnlockAlchemyKey("TWK01")`。
  4. 断言返回 `ok=unlocked;node=TWK01;...`、背包 `key.alch.auto_gear` 数量恰减1（`before-1`）、`state.unlockedKeys` 包含 `TWK01` → `unlockOk`。
  5. `finally` 恢复 `normalRanks/unlockedKeys/talentPoints/mechaLevel/milestonePointsGranted` 原值。
- 随后照旧清理：按 `origA/origB` 从背包扣回多余凭证（解锁消耗1后恰剩新增1件 auto_gear + 1件 tuning_crystal）、恢复背包尺寸、清空组件库存。
- `keysOk = wrOk && unlockOk`，结果与 `unlock=[...]` 写入 `_awuKeysDetail` 并纳入 PASS。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **590 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,507,776 B SHA256 `79AC47A41049E5FAA9A9036EB1158FA271525A07685EC8F2447E03FE6FA805DD`；`Atelier-Icarus.Core.dll` 107,008 B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`。

### 2.2 UI 自检（PID 13072，`Debug.AlchemyWorkshopUiSelfTest=true`）
- `[AlchemyWorkshopUiTest] PASS ... legacyOk=True;...;keysOk=True;keys=[withdrawKeys=[withdrawkeys;ok=True;moved=3;kinds=2;skippedFull=0;packageFullRemain=0;inventoryStacks=1;inventoryTotal=1];wrOk=True;addedA=1;addedB=1;nonKeyLeft=1;unlock=[ok=unlocked;node=TWK01;consumed=key.alch.auto_gear#9867x1;inventoryAfter=1;unlockedKeys=TWK01];unlockOk=True;before=2;after=1];activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`
  - `addedA=1` 是解锁后读取（原2件中1件被消耗、剩1件供后续扣回）；`unlockOk=True;before=2;after=1` 证明扣1件与解锁成功。
- 归档 `LogOutput-20261221_075659-final-pid13072.log` → `docs/runtime-workshop-unlock-ui-v1.24.log`（8行）。

### 2.3 正常配置回归（PID 7584，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_075930-final-pid7584.log` → `docs/runtime-workshop-unlock-normal-v1.24.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **联调的是 `Host.UnlockAlchemyKey` 旧关键节点解锁后端**（`PluginSaveState` 的 `normalRanks/unlockedKeys` + 真实背包扣1件凭证），不是原生升级科技页对 TWK01 的实际研究扣料/完成流程；原生关键科技解锁另有原生 `TechState`/`ForceUnlock` 路径，本次未在本自检中同时验证。
2. **天赋状态为临时改写并恢复**：自检临时把 `TW01/TW02` 普通等级置1、移除 `TWK01` 解锁标记，`finally` 恢复原 `normalRanks/unlockedKeys/talentPoints/mechaLevel/milestonePointsGranted`。未对整个 `PluginSaveState` 其他字段做快照；若进程异常退出在该窗口内仍可能保存临时天赋（窗口极短，结束时日志显示恢复，随后正常退出并 COMPATIBLE 221/221）。
3. **未新增玩家 UI/截图**：实际玩家通过原生 UI 点按钮仍无路径（无手动调合/配方目录/K凭证自管产出）；本自检直接调用 `WithdrawFixedKeys` 与 `Host.UnlockAlchemyKey`，未物理点击，也未做 `workshop.legacy`/Interop 桥接调用。
4. 背包仅验证新增的2个 key 身份（auto_gear/tuning_crystal）与1次解锁（TWK01）；其它26个凭证与其他6个炼金关键节点解锁走同一后端但未逐一实测；天赋点/等级/里程碑未变（仅恢复）。
5. 正常玩法仍无K凭证的自管产出（B阶段原版制造台过渡配方仍在）、无真实炼金配方/触媒/M类物品、无玩家手动调合/保存启用自动方案UI；TW01/TW02暂缓；自然击杀掉落适配器未做。
6. Core 未改动（590/0），本轮仅自检扩展；此前“取出的K类凭证在真实背包可被解锁后端消耗”已闭环验证，但未替换原版科技研究路径。
