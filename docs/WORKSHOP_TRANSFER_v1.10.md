# 炼金工坊窗口：雾核素材存入/取出交互（v1.10，2026-12-21 第144轮）

> 第7轮切片：在 DSPCore 标准工坊窗口上加入**玩家可用的材料投入/取回**按钮与状态行——从真实玩家背包把已定义的精英/Boss雾核（固定品质/特性）存入当前建筑组件的自管库存，并可原样取回背包。配方/触媒/M 类物品尚未定稿，未臆造；仍无调合/产物领取入口。

## 1. 实现内容

### 1.1 窗口交互（`AtelierWorkshopUi.cs`）
- 布局由 3 行扩为 4 行（`Header(76) / ContentCard(Fr) / 动作栏(40) / Footer(52)`，rowGap 12）：
  - 动作栏 `GridDsl.Grid` 三列等宽 `GridDsl.ButtonNode`：**存入雾核素材**（`ateliericarus.ui.workshop.deposit`）、**取出雾核素材**（`ateliericarus.ui.workshop.withdraw`）、**刷新**（`ateliericarus.ui.workshop.refresh`）；点击分别调用 `AtelierWorkshopActions.DepositCarriers/WithdrawCarriers/Invalidate`。
  - 页脚改为 `GridDsl.FooterCard`：左侧 `TextNode`（`onBuilt` 保存 `_statusText`，显示操作结果/提示）、右侧关闭按钮（`ateliericarus.ui.close`）——替换原静态 `StatusFooter`，状态可动态更新。
  - 摘要尾部改为「雾核存取原型」；空态改「暂无自管库存（可存入精英/Boss雾核）」。
- 新本地化键：`ateliericarus.ui.workshop.deposit`（存入雾核素材 / Deposit Fog Cores）、`withdraw`（取出雾核素材 / Withdraw Fog Cores）、`refresh`（刷新 / Refresh）。

### 1.2 动作服务 `AtelierWorkshopActions`（只处理 `DarkFogCatalog.Carriers` 8 种固定雾核）
- `DepositCarriers(component)`：
  - 校验组件/玩家背包；`AtelierNativeTalentSnapshot.Refresh` 后取堆叠上限 `WorkshopTalentPolicy.ManagedBufferStackCap(100, Alchemy.TW03)`（TW03 每级 +8）。
  - 遍历 8 种 `DarkFogCatalog.Carriers`（`carrier.elite.glow/crystal/echo/star/essence`、`carrier.boss.echo/heart/requiem`）：以 `AlchemyStack(c.ItemId, count, c.BaseQuality, [c.TraitId])` 身份入自管库存；先算该身份余量 `room=cap-existing`，超余量留背包并计入 `skippedFull`；`pkg.TakeItem` **用返回值**取实际扣出件数，`inv.Add` 成功后才保留；若 Add 少于扣出则把差额 `AddItem` 退回背包；有移动才写回组件 `SetInventorySnapshot`。
  - 结果 `WorkshopTransferResult`（`Ok/Action/Moved/Kinds/SkippedFull/PackageFullRemain/InventoryStacks/InventoryTotal/Error`）及 `ToCode()/ToDisplayZh()`（中文操作反馈）。
- `WithdrawCarriers(component)`：
  - 仅取出组件自管库存中**身份匹配这 8 种固定雾核**的堆叠（物品+固定品质+固定特性）；`pkg.AddItem(itemId, have, 0, out sprayRemain, false)` 的返回值 = 实际入包件数，未入包部分 = `have - added` 留在自管库存并计入 `PackageFullRemain`；动态/其它物品堆叠不受影响且不可取出。
  - 有移动才写回组件库存。
- 非雾核条目（如未来 M 类动态成品）不参与存入/取出，避免把动态品质/特性错误转成原版固定物品。

## 2. 构建与实机证据（分层）

### 2.1 构建/Core（离线）
- `tools/build-and-test.ps1`：Core **565 通过 / 0 失败**（本轮无 Core 改动）；Release 插件 **0 警告 / 0 错误**。
- Release=部署：
  - `Atelier-Icarus.dll` 2,457,600 B SHA256 `0D26B3215B9B2B7299F72CEEA6CBD810D71502BC9B84C388133AA82C20BD153B`
  - `Atelier-Icarus.Core.dll` 95,744 B SHA256 `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`（未变）

### 2.2 第一次实机自检（失败→修正）
- PID 26448（`Debug.AlchemyWorkshopUiSelfTest=true`）输出：`FAIL ... transferOk=False;deposit=[deposit;ok=True;moved=0;kinds=0;skippedFull=0;...];withdraw=[withdraw;ok=True;moved=0;...];packageCarriersBefore=2;glowReady=2;depOk=False;wdrOk=False;...`；窗口/摘要/列表/关闭仍 True。
- 根因：`StorageComponent.TakeItem(itemId,count,out inc)` 的 `out inc` 是增产点数（0），**返回值才是实际取出件数**；`AddItem(..., out remainInc)` 的 `out` 同样是剩余增产点而非剩余件数。修正：Deposit 用 `int took = pkg.TakeItem(...)`；Withdraw 用 `have - added` 计算未入包件数。归档 `LogOutput-20261221_051515-final-pid26448.log`。

### 2.3 第二次实机自检（修正后 PASS）
- PID 11696：`[AlchemyWorkshopUiTest] PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 雾核存取原型];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;transferOk=True;deposit=[deposit;ok=True;moved=2;kinds=1;skippedFull=0;packageFullRemain=0;inventoryStacks=1;inventoryTotal=2];withdraw=[withdraw;ok=True;moved=2;kinds=1;skippedFull=0;packageFullRemain=0;inventoryStacks=0;inventoryTotal=0];packageCarriersBefore=2;glowReady=2;depOk=True;wdrOk=True;othersRestored=True;packageRestored=True;activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`。
  - 说明：向真实玩家背包临时加入 2 件 `carrier.elite.glow` → 组件库存清空 → `DepositCarriers` 移走2件（形成 1 个身份堆叠 `carrier.elite.glow/60/mist_glow` 共2件，背包该物品0）→ `WithdrawCarriers` 移回2件（组件库存0、背包恢复）→ 其它雾核计数不变、背包大小/数量恢复；随后种子3种库存开窗验证 UI。全程无永久背包/状态改动。
- 归档 `LogOutput-20261221_051833-final-pid11696.log`；摘录 `docs/runtime-workshop-transfer-selftest-v1.10.log`（5行）。

### 2.4 预览截图与正常配置回归
- PID 13868（`Debug.AlchemyWorkshopUiPreview=true`）：`opened entity=4;holdTicks=1800;stacks=4`→`closed-clean entity=0;activeEnd=0`；截图 `docs/ui-workshop-transfer-v1.10.png`（2560×1600，PrintWindow，non-black 100%）确认新增三按钮「存入雾核素材 / 取出雾核素材 / 刷新」、页脚状态行（可存入/取出已定义的精英与Boss雾核…）及库存列表/摘要/关闭按钮显示。归档 `LogOutput-20261221_052213-final-pid13868.log`；摘录 `docs/runtime-workshop-transfer-preview-v1.10.log`（6行）。
- PID 40184（正常配置，全Debug/UI false）：仅 `[AlchemyWorkshopUi] inspect-hook-attached`（点击钩子挂载），无窗口/自检日志，`COMPATIBLE ownedNativeStates=221/221`、`RecipeTabs 45/45`、模块 Error/Exception 0、仅加载期瞬态警告1条。归档 `LogOutput-20261221_052454-final-pid40184.log`；摘录 `docs/runtime-workshop-transfer-normal-v1.10.log`（5行）。结束：DSPGAME 0、配置无 `= true`、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **仅 8 种固定雾核可存取**：材质以 `DarkFogCatalog.Carriers` 的固定 `BaseQuality/TraitId` 入自管库存；其它原版材料、校准数据、源质、装备变体、凭证、M 类动态物品/成品均不可通过本窗口存入/取出（成品取出仍待规则定稿）。
2. **仍无调合/产物入口**：按钮只有雾核存取与刷新；没有手动/自动调合按钮、配方/触媒目录、材料放置盘面或产物领取。
3. **按钮点击未做物理鼠标验证**：自检直接调用 `AtelierWorkshopActions.DepositCarriers/WithdrawCarriers` 与窗口逻辑；没有真实鼠标点击三个按钮的截图/日志；预览截图也只验证显示。
4. **TW03 上限与满包余留**：公式/余量逻辑已实现（Core 测试覆盖 `ManagedBufferStackCap(10,1)=18` 与库存余量），实机自检是在 TW03=0（cap100）且 2 件条件下通过；TW03>0 / 背包接近满留存的实机场景未测。
5. **界面/数据未合并**：`AtelierWorkshopActions` 只操作所选组件库存（窗口数据源），插件级 AIC2 `workshopStacks` 仍未合并；`Alchemy workshop at PostLoad ... ui=false` 旧字段仍写着 `ui=false`；英文界面卡片/摘要/状态仍是硬编码中文（仅按钮用本地化键）；TW01/TW02 暂缓。
6. 存入/取出后 `AtelierNativeTalentSnapshot` 刷新会触发一次快照签名/日志（TW03 读取），不影响天赋状态。
