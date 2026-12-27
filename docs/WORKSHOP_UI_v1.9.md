# 炼金工坊 DSPCore 标准 UI 窗口 + 建筑点击入口（只读原型，v1.9，2026-12-21 第143轮）

> 第6轮切片：按用户“制作 UI 请根据 DSPCore 标准 UI”要求，为炼金工坊实现第一个 **DSPCore `UiWindow`**（`AtelierWorkshopWindow`）与**真实建筑点击入口**，显示所选工坊建筑组件持有的自管库存与 TW04 进度。
> **仍为只读原型**：无手动/自动调合按钮、无材料/产物入口、无炼金配方/触媒目录；不得当作可玩工坊。

## 1. 实现内容（`src/Atelier-Icarus/AtelierWorkshopUi.cs` + `Plugin.cs` 接入）

- **窗口 `AtelierWorkshopWindow : UiWindow`（public 无参）**
  - `_OnCreate()`（`public override`，见§4坑）：根 `GetComponent<RectTransform>()`，先设 `sizeDelta=(UiPageLayout.DesignWidth=1082, DesignHeight=767)`；`GridDsl.Grid` 三行 `[Px(76), Fr(1), Px(52)]` 一列 + `rowGap 12`：
    - row0 `GridDsl.Header("炼金工坊", ..., onBuilt)` → 保存 `HeaderRefs`，`_OnUpdate` 动态改摘要；
    - row1 `GridDsl.ContentCard`：标题「自管库存（每建筑独立，随建筑组件存档）」+ `GridDsl.Node` 自定义叶子内建 `Ui.PagedList<AlchemyStack>`（`pageSize=8`、`Source=CurrentStacks`、`RefreshInterval=0.5`、空态「暂无自管库存（材料/产物入口尚未接入）」）；槽位绑定 `slot.Title=物品名 ×数量`（`AtelierContentCatalog.TryGet` 取中文名否则稳定键）、`slot.Subtitle=品质 N · 特性 a、b`、`slot.Status=稳定键`、`slot.ClearIcon(); slot.HideProgress()`；
    - row2 `GridDsl.StatusFooter(... , 本地化键 "ateliericarus.ui.close", Close, row:2)`。
  - `_OnUpdate()`：摘要 `自管库存 <种> 种 / <件> 件 · TW04进度 <batchProgress> · 品质上限 <AtelierNativeTalentSnapshot.QualityCap> · 只读原型`；组件为 null 时「工坊建筑不存在」。
  - `Configure(component)` / `SummaryText` / `ListSourceCount`（自检/后续测试读取）。
  - 空标题：`CreateWindow` 传 `""`（`Translate("")=""`），避免与 `GridDsl.Header` 标题重叠；关闭按钮文案改用落地本地化键 `ateliericarus.ui.close`（zh-CN 关闭 / en-US Close；避免游戏把“关闭”译为 OFF）。
- **入口服务 `AtelierWorkshopUi`**
  - `EnsureInspectHook()`（`Plugin.Update` 在 `saveCompatible` 时调用）：取 `GameMain.mainPlayer.controller.actionInspect`，变化时订阅 `onInspecteeChange += OnInspecteeChange`（`Action<EObjectType,int>`），日志 `[AlchemyWorkshopUi] inspect-hook-attached`。因 UIGame 在世界开始时已先订阅，我们的处理在原生之后执行。
  - `OnInspecteeChange(objType, objId)`：仅当 `objType==EObjectType.None` 且 `objId` 命中 `AlchemyWorkshopComponent.TryGetForEntity(localPlanet.factory, objId)` 时：调用 `UIRoot.instance.uiGame.ShutAllFunctionWindow()` 关闭原生仓储/背包等功能窗 → `Show(component)`；其他实体/取消选择 → `CloseWindow()`（不干扰原版窗口）。
  - `Show(component)`：`UiWindowManager.CreateWindow<AtelierWorkshopWindow>("atelier-workshop-window", "")`（懒创建，判 `destroyed`），`Configure` 后 `Open()`；日志 `window-created` / `window-opened componentEntity=..;inventoryKinds=..;active=True`。`CloseWindow()` 仅关自身。
  - 本地化：`AtelierAlchemyWorkshopRegistration.RegisterText` 增 `ateliericarus.ui.close`。

## 2. 自检与实机证据

### 2.1 构建/Core（离线）
- `tools/build-and-test.ps1`：Core **565 通过 / 0 失败**（本轮无 Core 改动）；Release 插件 **0 警告 / 0 错误**（修复一次 `CS0507` 重写访问修饰符）。
- Release=部署：
  - `Atelier-Icarus.dll` 2,450,944 B SHA256 `F955F6E8CBD7E85C36562D5031DF3CEFF8127F652259D664D36771CD345DF419`
  - `Atelier-Icarus.Core.dll` 95,744 B SHA256 `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`（未变）

### 2.2 实机运行 1：窗口自检（PID 18304，`Debug.AlchemyWorkshopUiSelfTest=true`）
- 生成临时工坊实体→组件附加 `[AlchemyWorkshop] component-added entity=4 active=1`→注入3种自管库存（echo5@80 / crystal3@70 / essence4@60，12件）→ `OnInspecteeChange(EObjectType.None, 4)`：
  - `[AlchemyWorkshopUi] inspect-hook-attached`、`window-created`、`window-opened componentEntity=4;inventoryKinds=3;active=True`。
- `[AlchemyWorkshopUiTest] PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 只读原型];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`。
- 归档 `LogOutput-20261221_045533-final-pid18304.log`；摘录 `docs/runtime-workshop-ui-selftest-v1.9.log`（5行）。

### 2.3 实机运行 2：预览截图（PID 33076 / 19676，`Debug.AlchemyWorkshopUiPreview=true`）
- 生成实体→注入4种自管库存（+`workshop.selftest.product`×2@90）→打开窗口→保持 `1800 ticks` 供截图→自动 `closed-clean entity=0;activeEnd=0`。
- 首张截图 `docs/ui-workshop-inventory-v1.9-prefix.png` 暴露两处问题并修复：①`CreateWindow` 标题与 `GridDsl.Header` 重叠重影；②页脚按钮“关闭”被游戏本地化译为 “OFF”。修复后截图 `docs/ui-workshop-inventory-v1.9-final.png`（2560×1600，`dev-loop.ps1 -Mode shot -Foreground`，PrintWindow，non-black 100%）确认：单一「炼金工坊」标题、摘要行 `自管库存 4 种 / 14 件 · TW04进度 0 · 品质上限 100 · 只读原型`、卡片标题、4 条库存行（中文物品名/品质/特性/稳定键）、分页 `1/1`、页脚与中文「关闭」按钮均正常显示。
- 归档 `LogOutput-20261221_045953-final-pid33076.log`（修复前）、`LogOutput-20261221_050338-final-pid19676.log`（修复后）；摘录 `docs/runtime-workshop-ui-preview-v1.9.log`（6行）。

### 2.4 实机运行 3：正常配置回归（PID 20348，全部 Debug/UI 开关 false）
- `Alchemy workshop at PostLoad: workshopBuildingId=9905;...;recipe=9962@3305;ui=false;auto=false`（该日志字段 ui=false 为旧字段未更新，实际 UI 钩子已挂载见下）、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE ownedNativeStates=221/221`、`Voucher recipes at PostLoad 28/28`、`RecipeTabs 45/45`、无 `window-created`/自检日志、模块 Error/Exception 0、仅加载期瞬态警告 1 条。
- 归档 `LogOutput-20261221_050623-final-pid20348.log`；摘录 `docs/runtime-workshop-ui-normal-v1.9.log`（7行）。结束：DSPGAME 0、配置无 `= true`、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **只读原型窗口**：只显示选中工坊组件的 `AlchemyStack` 自管库存、TW04 进度与当前品质上限；无搜索/排序/翻页以外的交互、无 tooltip、无手动调合/自动方案按钮、无材料投入/产物领取入口。
2. **未做物理鼠标点击验收**：自检通过直接调用 `OnInspecteeChange(None, eid)` 验证“事件→关闭原版窗→打开工坊窗→取消选择关闭”的处理器；未用真实鼠标点击建筑/按钮，未验证与 UIGame 原生点击事件的实际先后顺序（依赖订阅顺序推断）。截图来自脚本生成实体+预览开关，不是玩家放置建筑路径。
3. **无配方/触媒/材料目录**：库存内容仅来自组件接口/测试；正常玩法库存为空，窗口只显示空态。
4. **窗口数据与插件级 AIC2 `workshopStacks` 仍未合并**：组件库存才是本窗口数据源；`workshop.inventory.status` 仍读旧插件级库存。
5. **Logs 中 `Alchemy workshop at PostLoad ... ui=false;auto=false` 字段为第142轮遗留描述**，未改；实际 UI 窗口已实现（只读原型），自动仍未做。后续应更新该字段。
6. 未做多分辨率/输入法/本地化切换验收；英文界面下卡片标题/摘要仍为硬编码中文（按钮已双语键）；未改 `UiWindowManager`/原版窗口内部。
