# 炼金工坊窗口自动状态/停止自动 + Interop 真实建筑库存汇总（v1.13，2026-12-21 第147轮）

> 第10轮切片：补齐三项确定的收口——① 工坊窗口显示自动方案状态并新增「停止自动」按钮；② Interop 只读查询 `com.ateliericarus.mod:workshop.inventory.status` 优先汇总真实建筑的每建筑组件库存/TW04/方案/自动状态，无真实建筑时回退旧 AIC2 库存并明确标注；③ 同步过时的建筑物品说明与本地化文案。未臆造产物领取或配方数据。

## 1. 实现内容

### 1.1 组件只读状态（`AlchemyWorkshopBuilding.cs`）
- 新属性 `AutoCycleRequiredTicks`（当前方案 `BaseCycleTicks`，无方案 0）、`AutoCyclePower`（当前方案 `BaseCyclePower`）。
- 新静态 `ActiveSnapshotForFactory(PlanetFactory)`：返回同厂活动 `AlchemyWorkshopComponent[]` 快照（供状态查询/后续 UI）。
- `Import` 完成后设置运行态 `AutoLastStatus = autoScheme==null ? "idle" : "restored"`（不落盘）。
- 建筑物品 `DescriptionKey`（zh-CN/en-US）更新为当前真实状态：每建筑自管库存/方案/TW04 随组件存档、真实供电、按 tick 自动复放（保存方案需原生 TWK01）、点击打开 DSPCore 窗口查看库存/自动状态、存取雾核、停止自动；仍无玩家手动调合/保存自动方案界面与炼金配方/触媒/M 类目录；TW01/TW02 暂缓。

### 1.2 窗口自动状态与「停止自动」（`AtelierWorkshopUi.cs`）
- 摘要追加 ` · 自动:<state>`，由 `AtelierWorkshopActions.DescribeAutoState(component)` 生成：
  - 无方案 → `无方案`；`armed/persist-seeded/restored/in_progress/ready/空` → `进行中 <ticks>/<required>`；`idle/ok` 且进度>0 → `运行 <ticks>/<required>`，否则 `就绪 <ticks>/<required>`；其它（如 `insufficient_inventory:m0`、`no_power`、`TWK01_locked`）→ `保持(<status>) <ticks>/<required>`。
- 动作栏由 3 列扩为 4 列，新增 `GridDsl.ButtonNode("ateliericarus.ui.workshop.disarm", ...)` **停止自动**；`OnDisarm()` 调 `AtelierWorkshopActions.DisarmAuto(component)`：有方案则 `DisarmAutoScheme()` 并返回 true，状态行显示「已停止自动方案并清除保存的方案」；无方案返回 false 显示「当前没有自动方案」。本地化键 `ateliericarus.ui.workshop.disarm`（zh 停止自动 / en Stop Auto）加入 `AtelierAlchemyWorkshopRegistration.RegisterText`。

### 1.3 Interop 状态查询统一（`AtelierWorkshop.cs` + 命令描述）
- `AtelierWorkshopHost.InventoryStatus(state)`：
  - **存在真实建筑组件时**：返回 `ok=workshopBuildings;activeBuildings=N;stacks=<总种数>;totalItems=<总件数>;autoBuildings=<有方案数>;legacyAic2Stacks=<旧插件级数量>;buildings=[#<entity>{stacks=..;totalItems=..;items=..;batchProgress=..;hasScheme=true/false;cycleProgress=..;requiredTicks=..;basePower=..;auto=<DescribeAutoState>},...]`（仅汇总当前本地星球的同厂活动组件）。
  - **无真实建筑时**：回退 `ok=workshopLegacyInventory;activeBuildings=0;stacks=..;totalItems=..;items=..;actualWorkshopBuilding=false`（读取旧 AIC2 `workshopStacks`）。
- 命令描述更新为“真实建筑组件优先，旧库存回退”；旧 AIC2 字段未删除、未物理迁移（无建筑目标时无法迁移）。
- 组件库存仍是窗口与本查询的权威数据源；旧 `workshopStacks` 仅保留为兼容/自检/回退。

## 2. 实机与测试证据

### 2.1 构建
- Core 测试 **574 通过 / 0 失败**（本轮无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,482,176 B SHA256 `9B00BE1B14EEF663ECFCC91F37FD8832E4F28E170BC755B30BE16B1E365BA8CD`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 Launch A：`WorkshopCoreSelfTest=true` + `WorkshopAutoSelfTest=true`（PID 48980）
- 旧库存回退（无真实建筑时）：`[WorkshopCoreTest] LEGACY-STATUS ok=workshopLegacyInventory;activeBuildings=0;stacks=4;totalItems=10;items=carrier.elite.echox3@q80[+mist_echo];carrier.elite.crystalx2@q70[+mist_crystal];mat.boss.essencex4@q60;workshop.selftest.productx1@q92[+mist_crystal,mist_echo];actualWorkshopBuilding=false`；`[WorkshopCoreTest] PASS quality=90/expected90;...;codecRoundtrip=True;batchUntouched=True;...`（新增 legacy 状态断言通过）。
- 自动自检：`[AlchemyWorkshopAutoTest] ARMED ...` → 两次 completed（`tw04Granted=0/1;tw04Progress=5/0`）→ `held insufficient_inventory:m0;cycleProgress=5/5`。
- **真实建筑 Interop**：`[AlchemyWorkshopAutoTest] INTEROP ok=workshopBuildings;activeBuildings=1;stacks=3;totalItems=5;autoBuildings=1;legacyAic2Stacks=0;buildings=[#4{stacks=3;totalItems=5;items=carrier.elite.echox1@q80[+mist_echo];carrier.elite.crystalx1@q70[+mist_crystal];workshop.autoselftest.productx3@q90[+mist_crystal,mist_echo];batchProgress=0;hasScheme=true;cycleProgress=5;requiredTicks=5;basePower=0;auto=进行中 5/5}]`
- `[AlchemyWorkshopAutoTest] PASS ... hasSchemeAfterDisarm=False;baseTicks=5;basePower=0;interopOk=True;disarmActionOk=True;twk01On=1;tw04On=5;nativeRestored=true;activeBefore=0;activeEnd=0;cleanupOk=True`（`DisarmAuto` 第一次 true 清除方案、第二次 false 幂等；注销后 `hasScheme=False`）。
- 归档 `LogOutput-20261221_060102-final-pid48980.log` → `docs/runtime-workshop-status-selftest-v1.13.log`（11行）。

### 2.3 Launch B：`AlchemyWorkshopUiSelfTest=true`（PID 43876）
- `[AlchemyWorkshopUiTest] PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 自动:无方案];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;transferOk=True;deposit=[moved=2...];withdraw=[moved=2...];packageRestored=True;activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`。
- 归档 `LogOutput-20261221_060412-final-pid43876.log` → `docs/runtime-workshop-status-ui-v1.13.log`（8行）。

### 2.4 Launch C：预览截图（PID 19596，`AlchemyWorkshopUiPreview=true`）
- `window-opened componentEntity=4;inventoryKinds=4;active=True` → `opened entity=4;holdTicks=1800;stacks=4` → 截图 `docs/ui-workshop-status-v1.13.png`（2560×1600，PrintWindow，non-black 100%）→ `closed-clean entity=0;activeEnd=0`。
- 截图确认：摘要行 `自管库存 4 种 / 14 件 · TW04进度 0 · 品质上限 100 · 自动:无方案`；动作栏四按钮「存入雾核素材 / 取出雾核素材 / 刷新 / 停止自动」；库存4行、分页、中文「关闭」均正常。
- 归档 `LogOutput-20261221_060742-final-pid19596.log` → `docs/runtime-workshop-status-preview-v1.13.log`（7行）。

### 2.5 正常配置回归（PID 44628，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`；`[AlchemyWorkshopUi] inspect-hook-attached`；`COMPATIBLE 221/221`；无自检/预览/自动日志；模块仅加载期瞬态警告1、Error/Exception 0。
- 归档 `LogOutput-20261221_061014-final-pid44628.log` → `docs/runtime-workshop-status-normal-v1.13.log`（4行）。结束：DSPGAME 0、配置无 `= true`、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **仍非玩家调合/自动方案入口**：窗口只显示自动状态与「停止自动」；没有手动调合盘面、材料投入合成按钮、保存方案/开启自动按钮（需配方/触媒数据与设计定稿）；启动方案仍只能经后端/自检。
2. **旧 AIC2 `workshopStacks` 未物理合并**：`InventoryStatus` 仅在查询层面优先真实建筑；无真实建筑时仍回退旧库存。旧数据不会自动迁移到某建筑（无目标建筑）。
3. **多建筑聚合未实机测**：只有单工坊实体自检；同厂多工坊聚合、不同星球/多工厂跨厂汇总、旧库存与建筑并存时的取舍仅按代码逻辑（同厂过滤、建筑优先）。
4. **按钮未做物理鼠标点击**：「停止自动」通过 `AtelierWorkshopActions.DisarmAuto` 在自动自检中验证；窗口按钮点击/交互人口未被鼠标实际点击；预览截图无自动方案（只显示“自动:无方案”），无“进行中/保持”状态的窗口截图。
5. **自动状态措辞**：`Import` 后运行态为 `restored`，`DescribeAutoState` 显示「进行中 5/5」，即使实际已满进度等待；`auto=进行中 5/5` 仅展示用，不影响逻辑。多 tick 追上后的状态显示未在窗口截图验证。
6. `legacyAic2Stacks` 只报旧列表堆叠种数（不报件数）；`activeBuildings` 仅本地星球同厂组件；命令只读，不触发任何调合或写入。
7. 建筑说明文本已同步窗口/自动/雾核现状，但其中“仍无玩家保存/开关自动方案”准确；自动产物仍不可领取，TW01/TW02 暂缓，真实配方/触媒/M 类物品仍未定稿。
