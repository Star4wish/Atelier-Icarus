# v0.5.0 单标签整合验收（2026-12-19）

> **2026-12-20 配方格规范整改（优先阅读）**：本文旧稀疏配方页3格/宽列历史方案已被 [RECIPE_TAB_GRID_AUDIT_v1.2.md](RECIPE_TAB_GRID_AUDIT_v1.2.md) 取代。现行实现统一 `mod.AddTab` 返回的 `TabSlot` 与 `.Grid(TabSlot,row1..8,index1..14)` 生成16条配方；实机本次TabSlot=3、页内0重复；旧MechDawn raw共页属兼容边界。单标签、238物品/图标证据仍有效；旧配方行列仅历史，不得当现行来源。

> 用户要求：试着把炼金工房标签页从当前过多状态压缩到1–2个。**结果：成功压缩为唯一1个自定义标签“炼金工房”，物品与配方共用该TabSlot。**

## 1. 实机前后对比（真实游戏画面）

- 改前 v0.4.0：合成器分类栏出现 `建筑 / 炼金工房·材料 / …火 / …生 / …机 / …关键 / …装备组装 / 熔炼 / 化工`，共 **6个MOD自定义标签**。证据：[改前全图](ui-v0.4-replicator-before.png)、[改前标签栏裁剪](ui-v0.4-replicator-before-tabs-crop.png)。
- 改后 v0.5.0：合成器分类栏为 `物品 / 建筑 / 炼金工房 / 熔炼 / 化工`，MOD自定义标签只剩 **1个“炼金工房”**。证据：[改后全图](ui-v0.5-unified-tab-replicator.png)、[改后标签栏裁剪](ui-v0.5-unified-tab-row-crop.png)、[点击选中后的原生面板](ui-v0.5-atelier-tab-selected.png)。
- 截图由 `dev-loop.ps1 -Mode shot` 真实窗口抓取（2560×1600）；先用桌面CUA观察，后按物理像素点击定位。

## 2. 容量验证（不是硬塞导致碰撞）

- DSPCore物品选器 `PickerRuntime` 会按条目GridIndex自动增大 **Columns/Rows**；GridIndex解码：
  - `page = grid / 1000`
  - `row0 = (grid - page*1000) / 100 - 1`
  - `col0 = grid % 100 - 1`
- 所以此前“每页最多9列/81格”是旧布局人为限制，不是DSPCore实际上限。规范范围内每行可用列到99，但UI宽度应适度。
- 统一方案：物品全部在**TabSlot3**，以 `30列×8行` 排布：
  - 第1行：30材料/校准/未校准/中间件（原Materials页全部）；
  - 第2–7行：180装备变体（基底顺序：光子长矛/弹幕阵列/偏导护盾/复合装甲/曲率推进器；每基底36，连续排列）；
  - 第8行：28关键道具。
  - 238个唯一格位，最大row0=7（8行）、最大col0=29（30列），没有行/列越界。
- `AtelierContentCatalog.ColumnsPerPage=30`仅负责人性化排列；实际窗口自动扩展至30列（比旧基线多16列），单页可读/可点。

## 3. 配方与物品共用Tab的定位

- 物品与配方是两张独立原型表；都使用同一 `TabSlot=3`。
- 物品GridIndex为 `3101…3830` 范围内的8×30格；配方另设**稀疏无重复格**：
  - `3410,3411,3412,3413,3415,3416,3417`
  - `3508,3509,3510,3511,3512,3515,3516,3517`
- 这些位置对照实机 `DSP-RecipeEditor/editor-snapshot.json` 326条配方核对，避开其它MOD与原版已有的页3配方；错误第一版（3101..3115）产生11条 `Recipe gridIndex.duplicate` 已被此方案替换并实机归零。
- PostLoad仍确认15/15条配方输入输出/耗时/手搓/图标全部解析、全部挂科技1001；`AtelierRecipeCatalog.BindSharedTab`取代独立 `AddTab`，因此不再产生第二个自定义标签。

## 4. 最终实机检查（PID27944）

- 加载日志：`Loading [伊卡洛斯的炼金工房 0.5.0]`。
- `Content: registered items=238 pages=1 tabs=atelier-materials=3 recipes=15 recipeTab=3 finalArtItems=238/238 embeddedFiles=104 talentArt=41/41 boundNodes=219; stage=UNIFIED-UI.`
- 238条物品Applied、15条配方Applied；本MOD Warning/Error=0；`gridIndex.duplicate=0`；图标/图集告警=0。
- DspBridge `find_items(nameContains="ateliericarus.item")` 238/238、唯一格位238；全部 `GridIndex/1000==3`，分组行：1–7行每行30个，第8行28个。`get_catalog`：items497/recipes326。
- 证据：`docs/runtime-unified-tab-v0.5-lines.log`、`docs/catalog-v0.5.json`、`docs/content-catalog-ours.json`、`docs/dspbridge-health.json`。
- 离线测试458通过/0失败；插件Release 0警告0错误；最终Release与部署DLL哈希一致：
  - `Atelier-Icarus.dll` 2,143,232 bytes，SHA256 `8C61291A3BFC52FA6194297808C6E82BEFF22503AFEAE5AA7558C27D751EDEEA`
  - `Atelier-Icarus.Core.dll` SHA256 `E885085ED5562B7A473838547D20C6866CD02B9F2691158438605CAB09E9ACF2`
- 验证后已 `dev-loop -Mode down -GraceSec 30` 优雅退出；归档 `DSP-MPD-runtime-debug/logs/LogOutput-20261219_131944-final-pid27944.log`。

## 5. 兼容性注意与未覆盖范围

- 点击自定义Tab后，原生“合成器”面板按数值页3显示配方；MechDawn等旧式MOD直接占用raw 3xxx的配方也可能被原生面板一并展示。DSPCore `TabRegistry`自动分配的公共自定义槽从3开始，没有公开API让单个Tab直接指定高位页；本模组自己的15条配方位置无碰撞且已在选中面板中观察到我们的中间件/模块图标。彻底隔离第三方raw page3需要兼容层筛选或DSPCore显式自定义slot支持，未在v0.5.0冒险改写其它MOD可访问性。
- 实机视觉截图确认了合成器标签栏从6→1；238物品的30列自动选器布局由DSPCore源码规则+DspBridge格位解码验证，尚未人工打开一个显示本MOD物品的UIItemPicker弹窗逐格点击。普通主库存窗口本来不显示这些自定义投射标签。
- 本次只改变分类/布局/配方Tab归属，不改图标、数值、配方、科技解锁或存档字段；校准台等玩法仍未实现。
