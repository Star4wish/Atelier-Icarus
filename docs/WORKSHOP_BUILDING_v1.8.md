# 炼金工坊建筑 + 每建筑自管库存组件（核心/后端切片，v1.8，2026-12-21 第142轮）

> 第5轮切片：把上一轮的纯插件状态后端推进为一个**真实可建造的克隆建筑**及其**每建筑自管库存组件**（DSPCore `CoreFactoryComponent`，组件 Export/Import 持久化），仍无玩家 UI/交互窗口、无炼金配方/触媒目录、无自动循环；TW01/TW02 生产参数按用户决定继续暂缓接入。不得当作完整可玩工坊。

## 1. 实现内容

### 1.1 建筑/配方注册（`src/Atelier-Icarus/AlchemyWorkshopBuilding.cs`）
- `AtelierAlchemyWorkshopRegistration`：
  - 建筑稳定键 `atelier-alchemy-workshop`，`data.CloneBuilding(BuildingStableKey, 2101, NameKey)` 克隆原版建筑2101，名称「炼金工坊 / Atelier」，描述明确标注“核心切片，未接 UI/配方目录/自动循环，TW01/02 暂缓”；图标复用 `AtelierIcarus.Icon.tab.png`；物品页签格 `row:8,index:30`（物品页8×30最后空格）；建造栏 `category:4,row:5,index:10`；`UnlockAlways()`。
  - 建筑制作配方 `recipe.build.alchemy_workshop`「制作炼金工坊（原型）」：`ERecipeType.Assemble`、720 ticks（12秒）、手搓/制造台、`UnlockByTech(1001)`；过渡原型耗量：铁块1101×12＋电路板1301×4＋玻璃1110×4 → 建筑×1（标注非定稿）。配方占共享页签新格 **r3c5=3305**（index 44，布局 44→45 格）。
  - `DescribeRuntime(ctx)` PostLoad 解析并校验配方最终 GridIndex，日志 `Alchemy workshop at PostLoad: workshopBuildingId=9905;component=com.ateliericarus.mod:alchemy-workshop;recipe=9962@3305(expected 3305);ui=false;auto=false`（运行时以 DSPCore 解析为准）。
- 配方布局/审计：`AtelierRecipeCatalog` 扩为 **45 格**（15装备装配 + 1校准台 + 28凭证 + 1工坊建筑；`WorkshopRecipeCellIndex=44`，r3c5）；`AuditFinalRecipeTabs` 纳入工坊建筑配方，实机 `oursChecked=45/45;pageRecipeCount=45;pageDuplicates=0;allRecipeDuplicates=0`。`Content` 日志 `plusMachines=2 recipes=15+28voucher+1station+1workshop`。

### 1.2 每建筑组件（`AlchemyWorkshopComponent : CoreFactoryComponent`）
- 字段：`List<AlchemyStack> inventory`（本建筑自管炼金库存，身份合并规则归 `AlchemyInventory`/Core）、`int batchProgress`（每建筑 TW04 自动进度预留；手动调合不改）；`ActiveWorkshops` 列表与 `RegisteredWorkshopCount`；`OnAdded/OnRemoved` 维护活动列表并记录 `[AlchemyWorkshop] component-added entity=... active=...`。
- 持久化：重写 DSPCore 组件 `Export(BinaryWriter)`（库存栈数量→每栈 ItemId/Count/Quality/特性数+特性→batchProgress）与 `Import(BinaryReader)`；`IntoOtherSave()` 清空库存与进度并移出活动列表。库存/进度因此随建筑组件写进游戏存档（DSPCore 组件通道），与插件级 AIC2 `workshopStacks`（第141轮）是**两个独立持有者**，尚未统一。
- `ExecuteManual(AlchemySynthesisRequest)`：刷新正式 `AtelierNativeTalentSnapshot`，请求 Talents 为空取快照 `Alchemy`、QualityCap 强制取快照 `QualityCap`；在本组件库存副本上跑 `AlchemyWorkshopEngine.Execute`，**成功才提交**库存；失败库存不变。
- `InventorySnapshot()/SetInventorySnapshot(IEnumerable<AlchemyStack>)`、`TryGetForEntity(factory, entityId, out component)`（按 Factory+EntityId 定位活动组件，供后续 UI/测试）。
- 注册：`mod.ComponentForItem<AlchemyWorkshopComponent>(ComponentId, BuildingStableKey)`（Awake 中与校准台组件并列）。

### 1.3 自检 `Debug.AlchemyWorkshopBuildingSelfTest`（默认 `false`）
在真实存档中：生成临时工坊建筑实体（`factory.AddEntityDataWithComponents`，位置同既有校准台 Live 自检方式）→ 验证组件自动附加与 `RegisteredWorkshopCount` 0→1 → 在组件内注入自管材料（echo5@80、crystal3@70、essence4@60）→ `comp.ExecuteManual` 两次（品质/特性对照独立 `QualityEngine`、库存扣减、产物合并）→ 第三次缺料失败且库存不变 → 组件 `Export` 到内存再清空 `Import` 验证库存/产物恢复与 `batchProgress=0` → 移除测试实体并验证 `RegisteredWorkshopCount` 回到 0。

## 2. 构建与实机证据（分层）

### 2.1 构建/Core（离线）
- `tools/build-and-test.ps1`：Core **565 通过 / 0 失败**（本轮未改 Core；沿用上一轮 15 条工坊断言）；Release 插件 **0 警告 / 0 错误**。
- Release=部署：
  - `Atelier-Icarus.dll` 2,438,656 B SHA256 `ED2DA8A9F436E6816D284E7C9E58079AA1D483217891CFE056E636D3143F6FFB`
  - `Atelier-Icarus.Core.dll` 95,744 B SHA256 `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`（Core 源码本轮未改）

### 2.2 实机运行 1：自检（PID 7952，`Debug.AlchemyWorkshopBuildingSelfTest=true`；04:39–04:41）
- `Content: registered items=238 plusMachines=2 pages=1 tabs=atelier-materials=3 recipes=15+28voucher+1station+1workshop ...`。
- `Alchemy workshop at PostLoad: workshopBuildingId=9905;component=com.ateliericarus.mod:alchemy-workshop;recipe=9962@3305(expected 3305);ui=false;auto=false`。
- `[RecipeTabs] tabSlot=3;tabId=atelier-materials;oursChecked=45/45;...r3c5=3305];pageRecipeCount=45;pageDuplicates=0;allRecipeDuplicates=0`。
- `[AlchemyWorkshop] component-added entity=4 active=1`；`[AlchemyWorkshopBuildingTest] SPAWN entity=4 workshopItemId=9905 modelIndex=1425 activeBefore=0`。
- `[AlchemyWorkshopBuildingTest] PASS recipeExists=True;activeDuring=True;quality=90/expected90;outputCount=1;traits=[mist_crystal,mist_echo];craft2Merge=True;failAtomic=True;componentCodecRoundtrip=True;batchProgress=0;nativeSnapshotTalents=true;entity=4;activeBefore=0;activeEnd=0;cleanupOk=True;ui=false;auto=false;tw01tw02Deferred=true`。
- 归档 `LogOutput-20261221_044148-final-pid7952.log`；摘录 `docs/runtime-workshop-building-selftest-v1.8.log`（8行）。

### 2.3 实机运行 2：正常配置（PID 48220，全部 Debug/UI 开关 false；04:42–04:44）
- 相同 `Content ... plusMachines=2 ... recipes=15+28voucher+1station+1workshop`、`Alchemy workshop at PostLoad ... recipe=9962@3305`、`RecipeTabs oursChecked=45/45;pageRecipeCount=45;pageDuplicates=0`。
- `COMPATIBLE ownedNativeStates=221/221`；无 `[AlchemyWorkshopBuildingTest]`、无 `[AlchemyWorkshop] component-added`（正常存档未放工坊）；模块 Error/Exception 0；仅原有加载期瞬态 INCOMPATIBLE 警告 1 条；`Voucher recipes at PostLoad 28/28` 保持。
- 归档 `LogOutput-20261221_044430-final-pid48220.log`；摘录 `docs/runtime-workshop-building-normal-v1.8.log`（6行）。
- 结束：DSPGAME 0；Atelier 配置无 `= true`；Release 与部署哈希一致。

## 3. 边界与未完成（禁止夸大）

1. **没有玩家 UI / 交互入口**：组件库存/手动调合目前仅 `AtelierAlchemyWorkshopComponent` 方法与自检调用；玩家放置工坊后无法打开窗口/放入/取出库存；没有 `mod.ComponentForItem` 之外的窗口钩子、没有为组件接入 Interop 命令（`workshop.inventory.status` 仍读插件级 AIC2 `workshopStacks`，与本组件库存未合并）。
2. **没有炼金配方/触媒/材料目录与 M 类物品定义**：工坊组件接受调用方构造的 `AlchemySynthesisRequest`；玩家无法在正常玩法里执行调合；工坊建筑自带的原版仓储未接入自管库存。
3. **没有自动循环 / TWK01 / TW04 发物 / TW01/02**：`batchProgress` 仅持久化字段；TW01/TW02 生产参数按用户决定继续暂缓。
4. **建筑未做真实手键建造/UI 验证**：自检以 `AddEntityDataWithComponents` 生成临时工坊并清理，无合成器/建造栏点击或截图；建筑原版仓储/蓝图/拆除/读档跨进程未单独验收；组件 Export/Import 仅内存往返，未做真实磁盘重载。
5. **过渡原型数值**：工坊制作配方（铁块12+电路板4+玻璃4，12秒）与图标/建造栏位置为工程过渡值，非定稿。
6. **网格**：45/112 格全属本 MOD 且实机 pageDuplicates=0；同页若新增他 MOD raw 3xxx 需重审。
