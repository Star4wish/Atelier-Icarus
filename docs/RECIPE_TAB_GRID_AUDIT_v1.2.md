# 配方页签、TabSlot 与 GridIndex 规范审计（v1.2 / 2026-12-20）

> 依据：完整阅读 `开发文档/DSPCore-配方页签与GridIndex写法规范.md`（438行，DSPCore 0.2.0）。执行第6节步骤、对照第7节验收。本文为当前权威页签/格子记录，旧历史段落中的“3410–3413…”等仅保留为整改前证据。

## 1. 改动文件

- `src/Atelier-Icarus/RecipeRegistration.cs`
- `src/Atelier-Icarus/CalibrationStation.cs`
- `src/Atelier-Icarus/Plugin.cs`（仅PostLoad调用实表审计日志）
- 未改Core规则；测试仍493通过/0失败，编译0警告0错误。

## 2. 静态盘点（§7.1）

| 检查项 | 结果 |
|---|---|
| 自定义页签注册 | `ContentRegistration.Register`: 唯一 `TabSlot unifiedTab = mod.AddTab(unified.Id, unified.TitleKey, unified.IconId, order: unified.Order)`；启动/注册阶段一次；没有写死3/4/5页号给Grid |
| 保存返回值 | `AtelierRecipeCatalog.BoundRecipeTabSlot` 保存 `TabSlot?`；`BindSharedTab(TabSlot)`；`RegisteredRecipeTab`仅为运行日志数值展示，不用于选格。回调继续传同一`TabSlot` |
| 物品Grid | `ContentRegistration.cs:315 .Grid(unifiedTab,row:i/30+1,index:i%30+1)` 原本已为TabSlot重载；物品使用独立table/30列选择器，规范配方8×14上限不错误套到Item，数值可与Recipe同格 |
| 装配配方15条 | `RecipeRegistration.RegisterData(ProtoPhaseContext data,TabSlot tab)`：`.Grid(tab,row:SharedRecipeRows[i],index:SharedRecipeColumns[i])`；不再`tab.Value`/裸int |
| 校准台制作配方1条 | `CalibrationStation.StationRecipeBuilder(data,sharedTab)`（原RawRecipeBuilder）：`.Grid(sharedTab,row:AtelierRecipeCatalog.StationRecipeRow,index:...Column)`；删除`RecipeGridIndex=3405`常量与裸int |
| 静态数据表 | 仅一套16格 `SharedRecipeRows/Columns`，只存相对行/列，不存页号/GridIndex；`ValidateLayout`在注册前强制1≤row≤8、1≤index≤14、16格均唯一；`StationRecipeRow/Column`为表第16格 |
| GridIndex赋值/复制模板 | 全源检索无 `.GridIndex=`、`SetGridIndex`、`GridIndexes.From`、`recipe.GridIndex = template...`；仅DSPCore builder `.Grid(TabSlot,...)`产生 |
| ERecipeType | 装配/校准台仍 `ERecipeType.Assemble`；没有把类型/标题当页号 |
| 生成源码 | `TalentArtBindings.Generated.cs`只含艺术绑定，无GridIndex写点；`docs/content-catalog-ours.json`是旧物品审计产物（238 Material条目、非Recipe来源），不是构建输入 |
| DataUpdates/DataFinalFixes | 本MOD没有直接写GridIndex的后期数据回调/旧载体/template clone；`DataPostLoad`仅解析、诊断，并**断言读取**最终值，不写Grid |
| 清旧写法 | `RecipeRegistration`旧列15/16/17非法值/硬编码3xxx已删除；`CalibrationStation.RecipeGridIndex`已删除；测试源码/遗留表仅历史耗时文档可提旧数，不参与运行 |

### 最终16格稀疏布局（按当前实机占用，均row1..8/index1..14）

| 顺序 | 配方稳定键/产物（运行ID） | 行 | 列 | 页3最终GridIndex |
|---:|---|---:|---:|---:|
|1|`assembly.photon_lance.frame` 主炮基体 (#9640)|1|4|3104|
|2|`assembly.photon_lance.core` 武器控制核心 (#9025)|1|7|3107|
|3|`assembly.photon_lance.module` 未校准光子长矛 (#9656)|1|12|3112|
|4|`assembly.barrage_array.frame` 副炮基体 (#9753)|2|2|3202|
|5|`assembly.barrage_array.core` 连射控制核心 (#9982)|2|12|3212|
|6|`assembly.barrage_array.module` 未校准弹幕阵列 (#9211)|3|13|3313|
|7|`assembly.deflection_shield.frame` 护盾发生器基体 (#9010)|4|5|3405|
|8|`assembly.deflection_shield.core` 偏导场控制核心 (#9607)|4|10|3410|
|9|`assembly.deflection_shield.module` 未校准偏导护盾 (#9034)|4|12|3412|
|10|`assembly.composite_armor.frame` 装甲基体 (#9190)|5|6|3506|
|11|`assembly.composite_armor.core` 结构控制核心 (#9719)|5|9|3509|
|12|`assembly.composite_armor.module` 未校准复合装甲 (#9570)|5|11|3511|
|13|`assembly.curvature_thruster.frame` 推进器基体 (#9575)|6|8|3608|
|14|`assembly.curvature_thruster.core` 曲率控制核心 (#9900)|6|10|3610|
|15|`assembly.curvature_thruster.module` 未校准曲率推进器 (#9385)|7|3|3703|
|16|`recipe.build.calibration_station` 制作炼金校准台 (#9163)|7|14|3714|

- 行分布1..7，所有index≤14，16个格唯一；留大量空洞降低旧raw占用风险。未占满8×14（上限112，本MOD16远未需拆页）。
- 物品238+校准台仍使用原物品布局：物品GridError旧历史为30列动态选择器，不属于规范Recipe 14列；不据此修改物品表。

## 3. 运行期验收（§7.2，真实部署）

- 构建部署最终DLL `B4...` 见§5；实机PID47808加载此DLL（`run=01:35:23`更新最终快照）。
- 日志`[Atelier-Icarus] Content: ...tabs=atelier-materials=3 recipes=15+1 recipeTab=3`。
- 日志`[Atelier-Icarus] [RecipeTabs] tabSlot=3;tabId=atelier-materials;oursChecked=16/16;expectedCells=[r1c4=3104,r1c7=3107,r1c12=3112,r2c2=3202,r2c12=3212,r3c13=3313,r4c5=3405,r4c10=3410,r4c12=3412,r5c6=3506,r5c9=3509,r5c11=3511,r6c8=3608,r6c10=3610,r7c3=3703,r7c14=3714];pageRecipeCount=96;pageDuplicates=0;allRecipeDuplicates=15`。
- `Assembly recipes at PostLoad`逐条给出tech1001_attached=15/15、输入产物/手搓/图标及实际GridIndex，和表完全一致。
- `Calibration station at PostLoad: ... stationRecipe=9163@3714 tabSlot=3 row=7 index=14 time=180 hand=True; ready=true`。
- PostLoad用`ctx.FindRecipe`/最终`LDB.recipes.dataArray`在DSPCore后期完成后读取；若任何后期覆盖导致实际GridIndex!=目标TabSlot+row+index会抛错；运行无抛错。
- 独立读取本次最终快照`editor-snapshot.json`（mtime01:35:23，recipes327）：16条本MOD配方全在page3、行1..7/列1..14、无重复；页3共96=80 MechDawn旧raw +16本MOD。
- DSPCore日志`proto.gridIndex.duplicate`总数**0**；`proto.gridIndex.tabMissing`总数80均MechDawn raw（行如Item6100 GridIndex9101等），**containing AtelierIcarus/伊卡洛斯的炼金工房=0**。这些既有其它MOD告警不是本MOD新增。
- 快照全表按纯整数有14组/运行时审计15组重复，全部是原版与MechDawn既存raw（如1107/8051、1203/8098等），本MOD页3内重复0、检查ours16/16唯一，因此明确不归本MOD；未修旧MOD。

## 4. 真实合成器界面证据

1. 按键打开原版合成器，切到本MOD动态页签后截图：`docs/v1.2-recipe-tabs-atelier-page-after-refactor.png`及`...-crop.png`。页签“炼金工房”高亮。
2. 原版合成器画面实际包含旧式raw MechDawn配方同页共存（规范§4.3/§8）；本MOD条目分布在它们未占的稀疏格（如r1c4/r2c2/r3c13/r7c14等），没有同整数相撞。
3. 前景物理点击实测网格`r1c4`中心(原生2560×1600近似(1511,564))，原生tooltip显示：
   - `（公式）主炮基体`
   - `制造台`
   - `4秒；为光子长矛生产主炮基体，每批1件。只能在制造台/手搓中制作。`
   - 原版原料 #1101×20 + #1104×10 + #1105×5（与PostLoad该配方输入一致）
   截图`docs/v1.2-recipe-tabs-own-main-cannon-r1c4-selected.png`及`...-crop.png`。证明自己真实配方出现在本次TabSlot根生成的第1行第4列。
4. 另一次尝试点r7c14未在截图等待窗口弹出tooltip，不能算交互命中；该条最终值由PostLoad实表校验和snapshot证明。
5. 文字/坐标选择过程：原生UI随截图显示比例有缩放，先以原生2560截图裁剪及像素边界测量；未命中(如点到MechDawn旧raw)的截图已删除，不作为本MOD证据。
6. 当前没有验证以CommonAPI占位方式改变实际槽位（本机返回3）；实现没有把3写死，换槽会随返回TabSlot生成；页面同页旧raw共显不会因改TabSlot自动消除。

## 5. 构建、部署与归档

- Core测试493通过/0失败；Release0警告0错误。
- 最终本地/部署一致：
  - `Atelier-Icarus.dll` 2,281,472 bytes SHA256 `B3440DFE58A01B7930D5566C8555352D5D292C2A2DC3D7CEDE36FAC1B3B2C780`
  - `Atelier-Icarus.Core.dll` 63,488 bytes SHA256 `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`
- 完整归档`LogOutput-20261220_020326-final-pid47808.log`，71,931,584 bytes；关键行`docs/runtime-recipe-tabs-grid-refactor-v1.2.log`。
- 所有Debug自检/Seed/原型UI开关保持false；游戏已优雅退出。

## 6. 验收结论

- [x] 页签返回TabSlot保存为TabSlot并用于生成配方GridIndex（不传裸页号）。
- [x] 16条全在1..8×1..14；无自定义页硬编码/模板复制/裸int。
- [x] 生成源码/静态表/后期回调只读断言，无覆盖写点。
- [x] 实机当前槽位3、最终16条实读一致、页内重复0、无本MOD相关GridIndex诊断。
- [x] 真实合成器真实页签与1条自己配方tooltip交互证据；其余15条由最终实表与snapshot证实。
- [x] 超过容量拆页：当前16/112无需拆页；若未来新增>112配方或调整布局，应按规范动态拆新AddTab页并用对应TabSlot，不延长列到15+。
- [ ] 旧MechDawn raw3xxx共页共显为规范已知兼容边界，未迁移旧MOD；不是本MOD硬编码错误，但用户界面会同时看到旧raw，验收报告中已明示，不宣称独占页。
