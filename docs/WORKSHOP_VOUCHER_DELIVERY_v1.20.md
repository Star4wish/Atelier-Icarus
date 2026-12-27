# 炼金工坊：K 类凭证交付背包「取出凭证」（v1.20，2026-12-21 第154轮）

> 第17轮切片：落地已定稿的交付规则——**K 类关键道具（28 种凭证）是固定普通成品，自管缓冲产出后交付背包**。新增 `WithdrawFixedKeys` 动作与窗口第 6 个按钮「取出凭证」：只把组件库存中 `key.*` 堆叠合并发放到真实玩家背包（按固定普通物品处理，动态品质/特性不随行），非 `key.*` 的动态产物留在自管库存；背包满时余量保留在自管库存不丢。

## 1. 实现内容

### 1.1 动作 `AtelierWorkshopActions.WithdrawFixedKeys`（`AtelierWorkshopUi.cs`）
- 校验组件/玩家背包；从组件 `InventorySnapshot()` 建 `AlchemyInventory` 副本。
- 遍历副本中 `ItemId.StartsWith("key.", Ordinal)` 的堆叠：
  - 用 `AtelierRuntimeItemMap.TryGet` 解析真实物品 ID；
  - `pkg.AddItem(itemId, have, 0, out sprayRemain, false)` 返回值 = 实际入包件数（out 为增产点数，忽略）；
  - 入包成功才 `inv.TryConsume(原身份, added)` 并累计 `Moved/Kinds`；未入包部分计入 `PackageFullRemain` 留在组件库存。
- 只在 `Moved>0` 时写回组件库存；返回既有 `WorkshopTransferResult`（`Action="withdrawkeys"`，`ToCode()` 标准格式）。
- `ToDisplayZh()` 新分支：成功显示「已取出K类凭证 X 件（Y 种；固定普通物品，品质/特性不随行）」，满包附带余量提示；空/满包均有中文提示。
- 非 `key.*` 堆叠（未来的 M 类动态中间物/成品）不参与，留在自管库存。

### 1.2 窗口与文案
- 动作栏由 5 列扩为 6 列，新增第 6 个 `GridDsl.ButtonNode("ateliericarus.ui.workshop.withdrawkeys", () => OnWithdrawKeys(), row:0, col:5)` **取出凭证**（本地化键 zh「取出凭证」/ en「Withdraw Vouchers」）；`OnWithdrawKeys()` 调用动作、状态行显示 `ToDisplayZh()`、刷新列表。
- 建筑物品说明 zh/en 追加“取出K类凭证”入口描述。

### 1.3 自检（`AlchemyWorkshopUiSelfTest` phase1，位于旧库存迁移测试后、窗口种子前）
- 保存背包尺寸与 `key.alch.auto_gear`、`key.alch.tuning_crystal` 原数量；临时背包扩容 +8。
- 组件库存写入 3 栈：`key.alch.auto_gear×2@95[mist_echo]`、`key.alch.tuning_crystal×1@60[quality]`、`workshop.nonkey.product×1@90[mist_crystal]`。
- 调 `WithdrawFixedKeys` 断言：
  - `Ok; moved=3; kinds=2; packageFullRemain=0; inventoryStacks=1; inventoryTotal=1`；
  - 背包对应两个 K 凭证计数各 +2/+1；
  - 组件库存只剩非 key 的 `workshop.nonkey.product×1@90[mist_crystal]`（K 堆叠无论品质/特性均交付为固定物品）。
- 随后把新增 K 物品从背包 `TakeItem` 扣回、恢复背包原尺寸、清空组件库存，继续既有窗口种子与读取/关闭/清理断言；结果 `_awuKeysOk` 纳入 PASS。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **577 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,505,728 B SHA256 `070EE5A5C5CE77142E43BA7194FB5F11DDAE4E6DCA97D6FB4878485B80CE3819`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 UI 自检（PID 47924，`Debug.AlchemyWorkshopUiSelfTest=true`）
- `[AlchemyWorkshopUiTest] PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 自动:无方案];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;transferOk=True;...;legacyOk=True;legacy=[...];keysOk=True;keys=[withdrawKeys=[withdrawkeys;ok=True;moved=3;kinds=2;skippedFull=0;packageFullRemain=0;inventoryStacks=1;inventoryTotal=1];wrOk=True;addedA=2;addedB=1;nonKeyLeft=1];activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`
- 归档 `LogOutput-20261221_071402-final-pid47924.log` → `docs/runtime-workshop-vouchers-ui-v1.20.log`（8行）。

### 2.3 预览截图（PID 23712，`Debug.AlchemyWorkshopUiPreview=true`）
- `window-opened componentEntity=4;inventoryKinds=4` → `opened entity=4;holdTicks=1800;stacks=4` → 截图 `docs/ui-workshop-vouchers-v1.20.png`（2560×1600，PrintWindow，non-black 100%）确认 6 按钮「存入雾核素材 / 取出雾核素材 / 刷新 / 停止自动 / 导入旧库存 / 取出凭证」与摘要排版正常 → `closed-clean entity=0;activeEnd=0`。
- 归档 `LogOutput-20261221_071729-final-pid23712.log` → `docs/runtime-workshop-vouchers-preview-v1.20.log`（7行）。

### 2.4 正常配置回归（PID 25816，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/预览/自动/压力日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_072001-final-pid25816.log` → `docs/runtime-workshop-vouchers-normal-v1.20.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **正常玩法仍无 K 凭证的自管产出**：28 条凭证目前仍是 B 阶段原版制造台过渡配方；炼金工房手动调合/配方目录 UI 未实现，组件库存中的 `key.*` 只在自检中构造。取出功能为后续配方落地准备。
2. **固定化语义**：K 物品按设计为固定普通物品，取出时直接 `AddItem(itemId)`，源堆叠的品质/特性被丢弃；没有做“把动态品质写进原版物品”（原版固定物品无此字段，符合设计但未在普通玩家流程中实际消耗这些凭证解锁天赋）。
3. **按钮/函数未做物理点击**：自检直接调用 `WithdrawFixedKeys`；未通过真实鼠标点「取出凭证」，也没有用 Interop 命令（未新增命令）。截图只验证排版。
4. **满包余量未实机测**：自检先扩容背包 +8 保证全部入包；`PackageFullRemain`/满包提示由 `have - added` 逻辑保证，未在真实满包下验证；也未测单堆叠超过背包可容纳上限。
5. **只测试 2 个凭证 ID**（`key.alch.auto_gear`、`key.alch.tuning_crystal`）；其余 26 个 `key.*` 走同一 ID 前缀+RuntimeItemMap解析路径，未逐一实机验证。`key.*` 前缀约定覆盖当前 28 种 K 凭证；无 M 类动态物品领取、无 K 类配方产出。
6. 背包/组件库存自检后恢复；未新增 Core 测试（577/0）；未改插件级 `workshopStacks`；TW01/TW02 仍暂缓，粘滞的“无玩家手动调合/保存启用自动方案 UI”等边界不变。
7. 六按钮动作栏在 2560×1600 截图排版正常；未测更低分辨率/窄窗口换行。
