# 炼金工坊：旧库存迁移超限余量与命令路径实机补测（v1.19，2026-12-21 第153轮）

> 第16轮切片：不改生产逻辑，补齐第148轮旧库存迁移的剩余验证边界——**超过堆叠上限时的部分迁移/余量保留**与**命令参数解析成功/无效实体错误**，并同步修正开发文档中 TW03/TW04/TW05 已接入现状的旧描述。本轮主要生产变更为测试扩展（`AlchemyWorkshopUiSelfTest`）。

## 1. 实现内容（`Plugin.AlchemyWorkshopUiSelfTestUpdate` phase1）

原迁移自检（echo3+essence2 全量搬移）替换为：
1. 临时旧库存：`carrier.elite.echo×105@80[mist_echo]` + `mat.boss.essence×2@60[]`；组件库存清空（TW03=0 → 目标单堆叠上限 `ManagedBufferStackCap(100,0)=100`）。
2. 调用 `AtelierWorkshopHost.MigrateLegacyInventory(legacyState, comp)`，断言：
   - `Ok; MovedStacks=2; MovedItems=102; RemainderItems=5; LegacyStacksLeft=1; TargetStacks=2; TargetTotalItems=102`
   - 旧库存剩 1 栈 `carrier.elite.echo×5@80[mist_echo]`
   - 目标库存 `echo×100@80[mist_echo]` + `essence×2@60[]`
   - `InventoryStatus` 含 `ok=workshopBuildings;activeBuildings=1;stacks=2;totalItems=102;autoBuildings=0;legacyAic2Stacks=1;`
3. 命令成功路径：清空组件、临时旧库存 `echo×2`，调用 `MigrateLegacyInventoryCommand(legacyState, _awuEntityId.ToString())`，断言返回 `legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2` 且旧库存清空。
4. 命令无效实体：临时旧库存 `echo×1`，调用 `MigrateLegacyInventoryCommand(legacyState, "999999")`，断言返回 `legacyMigrate;ok=False;error=workshop_not_found` 且旧库存原样保留（1栈/1件）。
5. 恢复原旧库存与清空组件，再执行既有窗口种子/存取/关闭/清理断言；全部纳入 `legacyOk`/PASS。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **577 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,503,168 B SHA256 `25A27F74C37F3510643C55EAB2F7F1D8785007F6384ADE58036A24F2041316D9`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 UI 自检（PID 40076，`Debug.AlchemyWorkshopUiSelfTest=true`）
- `[AlchemyWorkshopUiTest] PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 自动:无方案];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;transferOk=True;...;legacyOk=True;legacy=[migrate=[legacyMigrate;ok=True;movedStacks=2;movedItems=102;remainderItems=5;legacyStacksLeft=1;targetStacks=2;targetTotalItems=102];statusOk=True;migOk=True;cmd=[legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2];cmdOk=True;invalid=[legacyMigrate;ok=False;error=workshop_not_found];invalidOk=True];activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`
- 归档 `LogOutput-20261221_070520-final-pid40076.log` → `docs/runtime-workshop-legacy2-ui-v1.19.log`（8行）。

### 2.3 正常配置回归（PID 26820，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_070749-final-pid26820.log` → `docs/runtime-workshop-legacy2-normal-v1.19.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. 本轮**未修改生产迁移/命令逻辑**；只是扩展自检并实机验证既有实现。
2. 仍为自检直接调用 Host 方法（`MigrateLegacyInventory`/`MigrateLegacyInventoryCommand`）：未通过桥接实际发 `com.ateliericarus.mod:workshop.legacy.migrate` 命令，也未物理点击窗口「导入旧库存」按钮。
3. 超限场景在 `TW03=0`（上限100）下验证；TW03>0 上限放大后的余量、多个旧堆叠/已存在目标同身份合并等组合未逐一测。
4. 命令多活动建筑时的 `multiple_active_workshops_specify_entityId` 分支未测；命令成功路径只测了指定实体 ID，未测“省略参数且唯一建筑”分支。
5. 无新增玩家 UI/截图；旧库存迁移余量仅在自检中校验，窗口未展示旧库存余量（有建筑时窗口只看自管库存）。
6. 开发文档已同步修正 TW03/TW04/TW05 行描述，但真实炼金配方/触媒/M 类物品仍未定稿，玩家手动调合/保存启用自动方案 UI 与产物领取仍未实现；自然击杀掉落适配器因基础游戏敌人无精英/Boss 分类字段仍未做；TW01/TW02 暂缓。
