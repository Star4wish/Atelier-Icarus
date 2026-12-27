# 炼金工坊自动模式骨架：显式方案保存/重放 + TW04 + 供电与每建筑进度（v1.11，2026-12-21 第145轮）

> 第8轮切片。配方/触媒/M 类物品定义仍未定稿，本轮不臆造任何真实配方或物品；实现的是与配方数据解耦的**自动循环引擎与每建筑持久化骨架**：玩家/后续 UI 提供一个显式手动合成请求后，可在 **TWK01** 解锁下保存为自动方案，由工坊建筑按 tick 周期复放同一方案（只重放，不搜索），并按简化规则触发 **TW04** 额外产出。**仍无玩家保存/开关方案 UI**，当前经组件 API 与开发自检接入。

## 1. Core 新增（`src/Atelier-Icarus.Core/AlchemyAutomation.cs`）

### 1.1 `AlchemyScheme`（显式方案）
- 字段：`RecipeKey`、`ProductItemId`、`Panel`（`PanelTemplate` 深拷贝：blocked/hints 逐格复制）、`Materials`（`AlchemyMaterialUse` 深拷贝，特性规范排序）、`Placements`、`PlanOps`、`TraitPriority`、`SelectedTraits`、`CatalystActive/CatalystTableBonus`、`BaseStackCap`、`BaseCycleTicks`、`BaseCyclePower`。
- `Capture(manualRequest, twk01Unlocked, baseCycleTicks, baseCyclePower)`：
  - `twk01Unlocked=false` 抛 `InvalidOperationException("TWK01_locked: ...")`；
  - 校验请求/盘面/材料非空、材料 Id 唯一非空、特性全部在 `TraitCatalog`、`ComponentPiece.Parse`、placement 引用材料、planOps 索引/类型/元素范围、`BaseStackCap>=1`、`baseCycleTicks>=1`、`baseCyclePower>=0`。
- `ToRequest(talents, qualityCap)`：深拷贝重建 `AlchemySynthesisRequest`，带入调用时最新天赋快照与品质上限。
- `WriteTo(BinaryWriter)` / `ReadFrom(BinaryReader)`：完整二进制往返（含盘面 blocked/hints、材料/特性、放置、planOps、trait lists、催化/上限/周期/功率），读取带维度/数量边界与全量 `Validate`，损坏抛 `InvalidDataException`。
- **TW01/TW02 不在此折减**：`BaseCycleTicks/BaseCyclePower` 为调用方传入的过渡值，`Advance` 严格按该值计时/要求供电（用户决定暂缓 TW01/TW02 生产接入）。

### 1.2 `AlchemyAutoCycleEngine.Advance`
- 输入：`inventory`、`scheme`、`talents`、`qualityCap`、`twk01Unlocked`、`powered`、`tw04EffectiveRank`、`cycleProgressTicks`、`tw04Progress`；返回 `AlchemyAutoCycleOutcome`（`Success/CycleCompleted/InProgress/HeldWaiting/Error/ProgressTicks/RequiredTicks/Tw04Progress/Tw04Granted/Tw04HasUngrantedThreshold/Synthesis`）。
- 规则：
  1. `scheme==null` → `no_scheme`；`!twk01Unlocked` → `TWK01_locked`；均不改状态。
  2. `!powered` → `Error="no_power"`，不推进 ticks、不扣料；若此前已满 ticks 则 `HeldWaiting=true`。
  3. 未满：`ProgressTicks++`；未达到 `BaseCycleTicks` 返回 `in_progress`；**在达到所需 tick 的同一 tick** 立即尝试合成。
  4. 尝试：`scheme.ToRequest(talents, qualityCap)` → 在库存副本 `AlchemyWorkshopEngine.Execute`；失败（缺料/满仓/锁定 planOp 等）→ `Error=syn.Error`、`HeldWaiting=true`、`ProgressTicks=RequiredTicks`、**库存不变**。
  5. 成功：正常产物已由引擎事务写入；TW04 用 `WorkshopTalentPolicy.ApplyBatchCompletionTransactional(tw04Progress, tw04EffectiveRank, true, tryGrantOneExtra)`，每次额外产出尝试向副本添加`1`件产物（品质/特性同正常产物，堆叠上限 `ManagedBufferStackCap(scheme.BaseStackCap, TW03)`），**只有发放成功才扣 10 点**；仓满/不可加时停止并保留剩余进度（`HasUngrantedThreshold`）。仅自动完成累计 TW04（人工不调此引擎）。
  6. 提交副本到库存；`ProgressTicks=0`、`CycleCompleted/Success=true`。

## 2. 工坊建筑组件接入（`AlchemyWorkshopBuilding.cs`）

- **供电**：`OnAdded` 调 `AttachPowerConsumer()`：在真实 `PlanetFactory.powerSystem` 上 `NewConsumerComponent(EntityId, work, IdleEnergyPerTick)`（idle=80；默认 work=500，方案 `BaseCyclePower>0` 时在 tick 中把 `consumer.requiredEnergy` 设为其值）；`OnRemoved` 移除 consumer。
- **自动状态字段**：`autoScheme`、`cycleProgressTicks`、`AutoCompletedCount`、`AutoTw04GrantedTotal`、`AutoLastStatus`、`UpdateCalls`、`LastPowered`、`LastGridServe`。
- **接口**：`ArmAutoScheme(scheme)`、`DisarmAutoScheme()`、`HasAutoScheme`、`CycleProgressTicks`、`TickAutoCycle(time,isActive)`（按 `time` 去重；无方案/未激活时把 consumer 置 idle 并返回；有方案时先计算供电：`BaseCyclePower<=0` 视为 powered；否则要求 consumer 绑定且 `networkServes[networkId] >= 0.999`；读取 `AtelierNativeTalentSnapshot.Alchemy/QualityCap`；在副本上跑引擎并写回；成功/首次保持写日志）、`TickFactory(factory,time,isActive)` 静态分发给同厂活动工坊。
- **存档**：组件 `Export` 在原有 inventory + `batchProgress` 后追加 `byte hasScheme`，有则 `autoScheme.WriteTo(writer)` + `cycleProgressTicks`；`Import` 读取 EOF 前追加段（旧组件数据 EOF 时保持无方案兼容）；`IntoOtherSave` 清空方案/进度/状态。
- **快照刷新**：在接近完成（`cycleProgressTicks+1 >= BaseCycleTicks`）且距上次自动刷新 ≥30 tick 时刷新正式原生快照；其它时间依赖插件周期刷新。
- **运行时描述**：`DescribeRuntime` 字段更新为 `ui=readonlyWindow;auto=explicitSchemeOnly`（旧 `ui=false;auto=false` 已替换）。
- **驱动**：
  - Harmony 后置 `AfterFactorySystemGameTick` 中同时调用 `AlchemyWorkshopComponent.TickFactory(...)`；
  - `Plugin.Update` 增加 `_lastDrivenWorkshopTick` 分支，逐 gameTick 补驱（与校准台独立，`delta<=600` 上限、长时间卡顿不追帧、`_persistVerify` 捕获期间暂停）。

## 3. 自检（`Debug.WorkshopAutoSelfTest`，默认 false；`Plugin.WorkshopAutoSelfTestUpdate`）

- 临时设置原生 `TWK01`（cur1/max≥1/unlocked）与 `TW04`（cur5/max≥5/unlocked），刷新快照（记录原 `TechState`，结束/异常恢复并刷新）。
- 生成真实工坊实体→组件附加+供电挂载→注入 `carrier.elite.echo×5@80(mist_echo)`、`carrier.elite.crystal×3@70(mist_crystal)`，清空组件库存。
- 构造显式请求（3×3 盘面、2 echo + 1 crystal、`BaseStackCap=100`）：先验证 `Capture(..., false, ...)` 抛 `TWK01_locked`；再 `Capture(..., true, baseTicks=5, basePower=0)` 武装 `ArmAutoScheme`。
- 独立参考执行一次手动引擎记录期望品质/输出数/特性；等待 ≥35 ticks 后断言：
  - `AutoCompletedCount==2`、`AutoTw04GrantedTotal==1`、`BatchProgress==0`、`CycleProgressTicks==5`、`LastPowered=true`、`AutoLastStatus` 以 `insufficient_inventory` 开头、`UpdateCalls>=25`、`HasAutoScheme`；
  - 库存：echo 剩 1、crystal 剩 1、产物数 = `2*正常输出 + 1(额外)` 且品质/特性与参考一致；
  - 组件 `Export→MemoryStream→Disarm/清库存→Import` 往返恢复方案、周期进度 5、TW04 进度 0 与全部库存；
  - 清理实体、恢复原生科技并刷新快照。

## 4. 证据

### 4.1 构建/Core
- `tools/build-and-test.ps1`：**574 通过 / 0 失败**（新增 v1.8 自动方案/周期 9 项），Release **0 警告 / 0 错误**。
- 哈希（Release=部署）：`Atelier-Icarus.dll` 2,469,888 B `D7FF23429B9C12607832B6CF0C71596F336C34D64C84384F14C96C7A2394A852`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 新增 Core 测试覆盖（`Program.cs`）：TWK01 捕获锁定；方案二进制往返（盘面/材料/特性/放置/ticks/power）；`ToRequest` 使用新天赋/品质上限；无电保持；TWK01 锁定拒绝；固定 5 tick 累计（TW01/02 不折减）；成功完成事务消耗/正常产物/品质90；TW04 rank5 两次完成→1 额外产物/扣10/进度0；缺料保持满进度且不扣余料。

### 4.2 实机自检（PID 34432，`Debug.WorkshopAutoSelfTest=true`）
- `[AlchemyWorkshop] power consumer attached: entity=4 pcId=2 work=500 idle=80`
- `[AlchemyWorkshopAutoTest] ARMED entity=4;twk01=1;tw04=5;baseTicks=5;basePower=0;captureLockedThrew=True;expectedQuality=90;expectedNormalOutput=1;expectedTraits=mist_crystal|mist_echo`
- 两次 `[AlchemyWorkshopAuto] completed entity=4;quality=90;output=1;extraOutputs=0;tw04Granted=0;tw04Progress=5;...` 与 `...tw04Granted=1;tw04Progress=0;...`
- `[AlchemyWorkshopAuto] held entity=4;reason=insufficient_inventory:m0;cycleProgress=5/5;tw04Progress=0;powered=True`
- `[AlchemyWorkshopAutoTest] PASS autoCompletions=2;autoTw04Granted=1;tw04Progress=0;cycleProgressTicks=5;autoLastStatus=idle;updateCalls=36;lastPowered=True;expectedQuality=90;expectedNormalOutput=1;expectedProductTotal=3;productCount=3;echoLeft=1;crystalLeft=1;countsOk=True;autoOk=True;codecOk=True;captureLockedThrew=True;hasScheme=True;baseTicks=5;basePower=0;twk01On=1;tw04On=5;nativeRestored=true;activeBefore=0;activeEnd=0;cleanupOk=True`
  - 注：最终 `autoLastStatus=idle` 是编解码往返中 `DisarmAutoScheme()` 把运行态状态置 idle、随后 `Import` 只恢复持久字段所致；保持状态 `insufficient_inventory:m0` 已在上一条 held 日志与 `autoOk` 断言（在编解码前）验证。
- 归档 `LogOutput-20261221_053625-final-pid34432.log`；摘录 `docs/runtime-workshop-auto-selftest-v1.11.log`（9行）。

### 4.3 正常配置回归（PID 44492，全 Debug/UI false）
- PostLoad：`Alchemy workshop at PostLoad: workshopBuildingId=9905;component=...;recipe=9962@3305(expected 3305);ui=readonlyWindow;auto=explicitSchemeOnly`；`[AlchemyWorkshopUi] inspect-hook-attached`；`COMPATIBLE ownedNativeStates=221/221`；无 `[AlchemyWorkshopAuto*]`/自检日志；模块仅加载期瞬态警告 1 条、Error/Exception 0。
- 归档 `LogOutput-20261221_053906-final-pid44492.log`；摘录 `docs/runtime-workshop-auto-normal-v1.11.log`（5行）。结束：DSPGAME 0、配置无 `= true`、Release=部署。

## 5. 边界与未完成（禁止夸大）

1. **无玩家自动方案 UI**：没有“保存当前手动方案/开启自动/停止自动”按钮或面板，也无可玩配方/触媒/M 类物品；当前武装方案仅经组件 API/开发自检。
2. **基础时间/功率是过渡调用值**：`BaseCycleTicks=5、BaseCyclePower=0` 仅用于自检（Core 另测 500 功率要求路径但无真实电网断电实机场景）；未给出真实配方周期/耗电数据；TW01/TW02 生产折减**有意不接入**（按用户决定）。
3. **供电实机仅验证挂载与 BaseCyclePower=0 路径**：真实无电/低供电场景只在 Core `no_power` 单测覆盖，未在实机做断电/断网验证；consumer work/idle=500/80 为沿用校准台原型量级。
4. **TW04 实机仅测 2 次完成/1 额外/扣10**：临时把原生 TW04 改到 5、TWK01 改 1（自检后恢复）；TW04 额外产物因产物堆叠满而保留阈值（`tw04Held`）的实机场景未测（逻辑由策略函数和 Core 单测覆盖机制，未单独断言该分支）；人工完成不累计 TW04 由引擎不调用保证（无 UI 人工触发）。
5. **快照刷新有节流**：自动完成前读取的原生快照最多滞后约 30 tick（`AtelierNativeTalentSnapshot.Refresh` 节流），科技刚升级后可能短暂用旧等级；正常玩法不快；需后续可改为事件驱动刷新。
6. **持久化/存档**：组件 `Export/Import` 往返仅在内存 `MemoryStream` 实测；跨存档落盘读回未实测。旧组件数据 EOF 兼容分支仅逻辑实现，未用旧档实测。`AutoCompletedCount/AutoTw04GrantedTotal/AutoLastStatus` 是运行态不落盘。
7. **`Advance` 同 tick 达成**：达到 `BaseCycleTicks` 的当 tick 即尝试合成（不是下一 tick），Core/组件/自检一致；无电时不推 tick。
8. **自动循环不接产物领取/物流**：产物仅进入本建筑组件自管库存；窗口只读列表可看到，但不能取出动态产物（仅 8 种固定雾核可存取）。插件级 AIC2 `workshopStacks` 仍未与组件库存合并。
9. 中文硬编码提示/日志与本地化边界同前；TWS/talents其它数值未动；TWK05/TS 等未接自动。
