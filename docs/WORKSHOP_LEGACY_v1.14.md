# 炼金工坊：旧插件级库存显式迁移并入真实建筑组件（v1.14，2026-12-21 第148轮）

> 第11轮切片：上一轮 Interop 已优先读真实建筑组件，但旧 AIC2 `workshopStacks` 只作为无建筑回退，未真正合并。本轮提供**显式迁移入口**：把旧插件级库存按身份移入指定工坊建筑的自管库存（超出 TW03 堆叠上限的部分留在旧库存不丢），窗口新增「导入旧库存」按钮 + Interop 命令 `workshop.legacy.migrate`。

## 1. 实现内容

### 1.1 Host 迁移（`AtelierWorkshop.cs`）
- 新 `WorkshopLegacyMigrationResult`：`Ok/Error/MovedStacks/MovedItems/RemainderItems/LegacyStacksLeft/TargetStacks/TargetTotalItems`；`ToCode()` 输出 `legacyMigrate;ok=True;movedStacks=..;movedItems=..;remainderItems=..;legacyStacksLeft=..;targetStacks=..;targetTotalItems=..` 或失败码；`ToDisplayZh()` 显示中文结果（无旧库存/部分保留/失败原因）。
- `AtelierWorkshopHost.MigrateLegacyInventory(PluginSaveState state, AlchemyWorkshopComponent component)`：
  - 校验 component/state；读取 `Stacks(state)`（旧 `workshopStacks`）。
  - `AtelierNativeTalentSnapshot.Refresh(GameMain.history)` 后取 `TW03` 堆叠上限 `WorkshopTalentPolicy.ManagedBufferStackCap(100, TW03)`。
  - 逐条旧堆叠 `inv.Add(s.Clone(), cap, out rem)`：保留物品+品质+特性身份；已并入的计入 `MovedItems`（种数 `MovedStacks++`）；剩余 `rem>0` 以同身份 `AlchemyStack(item,rem,quality,traits)` 写回新旧库存列表并计入 `RemainderItems`。
  - 仅当 `MovedItems>0` 才 `component.SetInventorySnapshot(inv.ExportSnapshot())`；随后 `state.workshopStacks = remainder`（旧列表清空或仅留余量）；回填目标库存种/件数。
- `MigrateLegacyInventoryCommand(state, arg)`：arg 可为实体 ID（省略时要求本地星球恰有一个活动工坊；0 个/多个/找不到均返回明确错误码）；调用上面方法返回 `ToCode()`。
- 插件新增 Interop 命令 `com.ateliericarus.mod:workshop.legacy.migrate`（只此写命令，返回迁移码）。

### 1.2 窗口按钮与文案（`AtelierWorkshopUi.cs` / `AlchemyWorkshopBuilding.cs`）
- 动作栏扩为 5 列：新增 `GridDsl.ButtonNode("ateliericarus.ui.workshop.importlegacy", () => OnImportLegacy(), row: 0, col: 4)` **导入旧库存**（本地化键 zh「导入旧库存」/ en「Import Legacy」）。
- `OnImportLegacy()`：`AtelierWorkshopHost.MigrateLegacyInventory(AtelierIcarusPlugin.RuntimeTalentState, _component)` → 状态行显示 `ToDisplayZh()` → 列表 `Invalidate()`。
- 建筑物品说明 zh/en 追加“导入旧插件库存”入口描述；其余能力/限制保持同步。

### 1.3 自检（`AlchemyWorkshopUiSelfTest` 扩展）
- 在 phase1 的雾核存取测试后、窗口种子库存前插入迁移测试：
  - 保存原 `RuntimeTalentState.workshopStacks`（克隆），临时写入旧库存 `carrier.elite.echo×3@80[mist_echo]` + `mat.boss.essence×2@60[]`，组件库存清空。
  - 调 `AtelierWorkshopHost.MigrateLegacyInventory(legacyState, comp)`，断言结果 `Ok && MovedItems=5 && RemainderItems=0 && LegacyStacksLeft=0 && state.workshopStacks.Count=0`，组件库存身份计数 echo3@80/mist_echo 与 essence2@60 正确。
  - 断言 `InventoryStatus` 此时为 `ok=workshopBuildings;activeBuildings=1;legacyAic2Stacks=0;totalItems=5`（真实建筑状态反映迁移结果）。
  - 恢复原旧库存并清空组件库存，再执行既有窗口种子/打开/存取/关闭/清理断言；迁移结果写入 `_awuLegacyOk/_awuLegacyDetail` 并纳入 PASS。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **574 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,486,272 B SHA256 `60D98671461F762AF031F4E916E1DCE6D606C2D0C1B3E23F9AC21431982AAE8E`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 UI 自检（PID 15748，`Debug.AlchemyWorkshopUiSelfTest=true`）
- `[AlchemyWorkshopUiTest] PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 自动:无方案];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;transferOk=True;deposit=[...moved=2...];withdraw=[...moved=2...];packageRestored=True;legacyOk=True;legacy=[migrate=[legacyMigrate;ok=True;movedStacks=2;movedItems=5;remainderItems=0;legacyStacksLeft=0;targetStacks=2;targetTotalItems=5];statusOk=True;migOk=True];activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`
- 归档 `LogOutput-20261221_061629-final-pid15748.log` → `docs/runtime-workshop-legacy-ui-v1.14.log`（8行）。

### 2.3 预览截图（PID 46976，`Debug.AlchemyWorkshopUiPreview=true`）
- `window-opened componentEntity=4;inventoryKinds=4` → `opened entity=4;holdTicks=1800;stacks=4` → 截图 `docs/ui-workshop-legacy-v1.14.png`（2560×1600，PrintWindow，non-black 100%）确认动作栏五按钮「存入雾核素材 / 取出雾核素材 / 刷新 / 停止自动 / 导入旧库存」与摘要 `自动:无方案` 排版正常 → `closed-clean entity=0;activeEnd=0`。
- 归档 `LogOutput-20261221_061957-final-pid46976.log` → `docs/runtime-workshop-legacy-preview-v1.14.log`（7行）。

### 2.4 正常配置回归（PID 38312，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无 UI/自动/预览/自检日志；模块仅加载期瞬态警告 1 条、Error/Exception 0。
- 归档 `LogOutput-20261221_062229-final-pid38312.log` → `docs/runtime-workshop-legacy-normal-v1.14.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **仅在已有真实建筑时可迁移**：需要玩家打开工坊窗口点「导入旧库存」或调用 `workshop.legacy.migrate`（无建筑/多建筑时无自动目标，命令会报错）；加载存档时不自动迁移。
2. **按钮未物理点击**：自检直接调用 `AtelierWorkshopHost.MigrateLegacyInventory`（与窗口按钮/命令共用核心方法），未用真实鼠标点窗口按钮，也未通过 Interop 桥实际发命令；`MigrateLegacyInventoryCommand` 的实体参数解析/多建筑错误路径只按代码逻辑。
3. **部分余量未实机测**：实机 5 件远低于上限 100（TW03=0）；超出上限时余量留在旧库存的分支仅由 `AlchemyInventory.Add` 的 Core 测试与代码逻辑覆盖，未实机构造满堆叠。
4. **旧库存与真实建筑并存时的日常状态**：窗口/Interop 始终以真实建筑为准；旧库存只有点迁移/命令才清空合并；未迁移的旧库存在有建筑时仍通过 `legacyAic2Stacks` 计数体现，但不会自动混入窗口列表。
5. **新命令未列入在线文档**：Interop 命令注册在插件内，无桥接客户端实调；旧 `workshopStacks` 字段仍保留（迁移后为空列表），用于旧档兼容/回退。
6. 仍无玩家手动调合/保存启用自动方案 UI、真实炼金配方/触媒/M 类物品定义、自动/固定产物领取；TW01/TW02 暂缓；插件级库存与多建筑聚合边界同前。
