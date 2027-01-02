# 开发进度 · Atelier-Icarus v0.7.0 原型（最新代码里程碑 2027-01-02 天赋树 v2 全量重构 — 离线 Core 999/0 + Release 0 警告 0 错误，暂缓实机验收）

## 当前权威快照（2027-01-02 天赋树 v2 全量重构代码里程碑 — 仅离线 Core 999/0 + Release 0 警告 0 错误，暂缓实机验收）

> **验证口径（必读）：** 按用户要求**本轮暂不部署、不启动 `DSPGAME.exe`、不进行实机验收、不重新打包 Thunderstore 发布包**。离线校验 `tools/build-and-test.ps1`：Core 单元测试 **999 通过 / 0 失败**（`RESULT passed=999 failed=0`）、Release 构建（`net472`）**0 警告 / 0 错误**（`BUILD_AND_TEST_OK`）。未部署 Release 产物指纹：`Atelier-Icarus.dll` `6,101,504` B SHA256 `2DADEA7BD40538F467E3EBF12DF5A9898A4B4DDEA13950555317F0AF6CD14348`；`Atelier-Icarus.Core.dll` `202,752` B SHA256 `6D668E3C528F9F4CB8252DBF8317A0AB1418252A377D43BDDB8958F9F1628B57`。**最新实机验收基线仍为下方 2027-01-01 Phase 5 快照（提交 `837aa91`）**。本轮合并提交：`edc046b`（`main` 本地，未 push）：Worker A `1eab0d4`→`9533042`、Worker B `e695549`→`4fe0d04`、Worker D `20d3f24`→`b5f8e1e`、Worker C `3d41a17`→`c60d5ac`、Worker E `a6615b3`→`88f5a12`、Wave 3 集成修复 `edc046b`。

- **精简与无主之地从上到下布局（`143` 天赋 + `2` 独立科技 = `145`）**：
  - 移除全部 20 个位移天赋；保留全部 28 条 A 阶段炼金凭证 `ItemId` 字符串（100% 兼容）；机动树更名「枢机树」（内部 slug 保持 `mobility`）。
  - 节点构成：`fire 39`、`survival 39`、`mobility 40`、`alchemy 25`（`98` 普通 + `37` 关键 + `8` 无限）；`TW04` 保留 `9000`，其余 142 节点顺排 `9001..9142`，独立科技维持 `#9219` / `#9220`。
  - `page = 1` 坐标：`fire` X=`5.5`（`2.9/5.5/8.1`）、`survival` X=`15.5`（`12.9/15.5/18.1`）、`mobility` X=`25.5`（`22.9/25.5/28.1`）、`alchemy` X=`32.9/35.5/38.1`，Row 1..16 `Y=-62.0 - (row-1)*2.8`，`INF-A1@(35.5,-90.0)`。数学审计：`145` 节点、`maxY=-62.0`、`minDist=2.6`（`≥ 2.5`）、碰撞对数 `0`。
- **无限等级、点经济与恒定 1 点无限/巅峰节点**：
  - 移除 50 级上限（`TalentExperienceLedger.MaximumLevel=100000`，`TotalExperienceForLevel` 改防溢出 `long`）；双轨经验：普通击杀 `+5`、精英 `+30`、首领 `+250`、非自有科技（含原版无限科技）`+100`。
  - 升级发点：Lv.`2..50` 为 `%5==0?3:1`，Lv.`51+` 为 `%10==0?3:1`；`talent.point` 堆叠上限 `1000`；普通天赋统一 `MaxLevel=3`（装备最多 `+3` 至有效 `6` 级，关键与无限节点不吃装备加成）。
  - 全部 8 个无限/巅峰节点显式设置 `LevelCoef1=0, LevelCoef2=0`（恒定 `1 talent.point`/级）。
  - **`INF-M3`（`combat.mobility.inf.c2`，冯·诺依曼工蜂群）**：`MaxLevel=40`，前置仅需枢机树已投 `≥12` 点（无专精/R15 锁）；`constructionModule.droneCount` 硬封顶 **`128`**、`+5 m/s/级` 飞行速度（满级 `+200 m/s`）、每 `4` 级 `+1` 单次连建数（满级 `+10`）。
- **三层数值公式与双基线写回（`MechaStatBridge.cs`）**：
  - 同时捕获、漂移追踪并还原 **`Mecha` 与 `GameHistoryData`** 基线（`ExportPrefix` 还原、`ExportPostfix` 重应用），写回 `kinetic/energy/blast/magneticDamageScale`、`globalHpEnhancement`、`constructionDroneSpeed/Movement`、`autoReconstructSpeed`、`combatDrone*Ratio` 与 `combatShip*Ratio`（含 `CK-fire-15-2 蜂群天灾` 的 `FleetMultiplier`）、`ground/spaceFleetPortCount`；动态舰队数组支持扩容至 `12` 并在导出时缩回基线。
- **30 个重构战斗关键节点与 `INF-A1`**：
  - 主动技能热键更新为 `Alt+1` `CK-fire-4-0`（极限射频）、`Alt+2` `CK-mobility-4-0`（矢量推进超频）、`Alt+3` `CK-fire-15-0`（日冕裁决）、`Alt+4` `CK-survival-15-0`（不灭星穹）；`BarrageFlood` 迁至 `CK-fire-15-1`。
  - `CK-survival-15-2 机械降神` 按最多 `128` 架空闲建设无人机合批发射 `8~12` 道激光。
  - `#9219` 需 `TW05 ≥ 1`；`INF-A1`（贤者之石提纯）需 `#9219`（`+4` 最终品质/级 + `+10%` TW04 自动批次积累/级，已接入 `AlchemyAutomation.cs`）。
- **图标与艺术绑定**：新增 20 张 Seedream 5.5 图标，`assets/tech-icons-map.json` 报告 `available=61, expected=61, complete=true`，`src/Atelier-Icarus/Assets/TechIcons/` 计 `61` 张 PNG，`TalentArtBindings.Generated.cs` 已按 143 个 v2 节点重生成。
- **红线审计（离线通过）**：`OldTechReplacement.cs` 未改动；`warpStorage` 代码读写引用 `0` 处；`TechState.curLevel` 装备加成写入 `0` 处；`Plugin.cs` 中 `Config.Bind("Debug", ...)` 所有布尔默认均为 `false`。
- **待后续实机验收项（本轮按要求暂缓）**：① 部署新 Release DLL 后验证无主之地 `145` 节点 UI 渲染与零碰撞；② 实机测试 `128` 建设无人机合批激光性能、12 舰队动态扩容与 `Export/Import` 双基线无漂移；③ 实机测试无限等级升级发点（Lv.`50+`）、`INF-M3`/`INF-A1`、4 个新热键 `Alt+1..4`、30 个重构战斗关键节点及旧档兼容守卫；④ 验收通过后重打包 Thunderstore 发布包。

## 历史快照（2027-01-01 Phase 5 实机验收收官：多星压测、黑雾实战、B→A 凭证迁移、3D 建筑动画/VFX、天赋树审阅稿全量验收；最新实机基线，代码已被上方 2027-01-02 v2 里程碑迭代）

> **验证口径（必读）：** Core 单元测试 **1058 通过 / 0 失败**、Release 构建 **0 警告 / 0 错误**（`BUILD_AND_TEST_OK`、`DEPLOY_OK`），Release = 部署 SHA256 完全一致：`Atelier-Icarus.dll` `5,789,696` B SHA256 `EBAB3619DF447AB22D42B47F88DD216232F09345B8681984799F9DC54D870065`；`Atelier-Icarus.Core.dll` `199,168` B SHA256 `3D2B5B839537C3EAA149BA592610EDCAD3E91CB42C8F6B847886AFC0BF2A4266`。Thunderstore 发布包 `dist/Atelier-Icarus-0.7.0.zip`：`4,421,313` B，SHA256 `D00925CB57F3E62F46B58316FE1ED086AD1A7095BF6CA8AA819DF806DF8B4A43`。运行时实测环境：DSP `0.10.35.29659`（GameLibs `0.10.35.29088-r.0`）、BepInEx `5.4.17`、`DSPCore 0.3.0`、`dot.dsp.mutators 0.4.0`。全部 C# 修改与构建部署均通过 DSH Hub（`hub-1-a8o-mycekw58` / `hub-2-a8o-mycfqnil` / `hub-12-a8o-mycgvgb3` / `hub-16-a8o-mychmmdx` / `hub-1-i38-mycrtt5q`）执行。

- **多星压力测试 + 真实分拣器管道（PASS）**：
  - `Plugin.cs` 修复 `Update()` 仅 tick 本地星球的问题，改为遍历 `GameMain.data.factories` 全量驱动 `CalibrationStationComponent.TickFactory` 与 `AlchemyWorkshopComponent.TickFactory`；`AlchemyWorkshopBuilding.cs` / `CalibrationStation.cs` 增加 `AllActiveSnapshot()` 与供电刷新；修复 `MpfSurface` 单位向量加米制偏移与无风行星选星问题；Core 新增 `MultiWorkshopStressTests()`（8 工坊×500 tick）。
  - **`TESTMD` 实机双星 PASS**（PID `10260`，`409 ticks / 6.95s`，0 报错，归档 [runtime-phase5-multiplanet-20270101.log](docs/runtime-phase5-multiplanet-20270101.log)）：`globalWorkshops=4;globalFactories=2;localWsDone=5;remoteWsDone=5;localCalibDone=3;remoteCalibDone=1;inserterInOk=True;inserterCalibOk=True;inserterOutOk=True;remoteServeOk=True;remotePlanet=天鹅座π1 - 6号星#106;rWind=10;cleanupOk=True;activeWsEnd=0;activeStEnd=0`。
- **黑雾实战（真实基地击杀/XP/里程碑/掉落/技能释放）**：
  - `CombatPatches.cs` / `DarkFogLootBridge.cs` 新增实战遥测计数并同步 `CurrentTick`；`CombatKeyRuntime.cs` 新增 `TryActivateSkillWithTip`（`UIRealtimeTip.Popup`）；`Plugin.cs` 新增 `[Debug] RealDarkFogCombatSelfTest`。
  - **`TESTMD` 实机地面基地战**（PID `4308`，0 报错，截图 [verify_20270101_p5_darkfog_combat.png](docs/verify_20270101_p5_darkfog_combat.png)，归档 [runtime-phase5-realcombat-20270101.log](docs/runtime-phase5-realcombat-20270101.log)）：`realKills=31`（30 普通 + 1 基地核心）、`xpDelta=155`（真实触发 `itemLevel=1→2`）、`hive.first.Ocean` 里程碑发件、`lootDelivered=11`、`skillsActivated=4`。**如实说明**：因 `TESTMD` 为 `sandbox=true` 且测试开启了 `CK-survival-25-0`（永恒壁垒 8s 免疫）配 MK-III 套装快速清场，`realShieldHits=0`；受击护盾/减伤/致死保护由 Phase 4 的 `CombatKeyTest PASS` 与本次实战击杀/XP/掉落/里程碑共同覆盖。
- **B→A 凭证全面迁移（PASS，偏移矩阵关闭）**：
  - 下线 `RecipeRegistration.cs` 中全部 28 条 B 阶段制造台凭证配方（`bStageRecipes=0`），合成器 `炼金工房` 页签精简为 **17 格纯净配方**（15 件装备 + 校准釜 + 炼金工坊，0 重复）；`VoucherTransitionCatalog.cs` 标 `[Obsolete]`；保留独立科技 `#9219`/`#9220` 与 221 项原生科技兼容；`AlchemyRecipeCatalog.cs` 新增 5 种原版基础矿材（`reagent.vanilla.*`：铁块/玻璃/铜块/高纯硅块/棱镜）并修正铁块/玻璃/高纯硅块片形码元素位为 `4/1/3/2/5`（补齐单测断言）；工坊 UI 新增「存入基础矿材」按钮。
  - **`TESTMD` 实机 PASS**（归档 [runtime-phase5-vouchermigration-20270101.log](docs/runtime-phase5-vouchermigration-20270101.log)，截图 [verify_20270101_p5_replicator_migrated.png](docs/verify_20270101_p5_replicator_migrated.png) 目检 17 个纯净图标、0 凭证）：`VoucherBRegistrationTest PASS`（`migratedToAStage=True;bStageRecipes=0;tabRecipes=17;voucherItems=28/28;craftWithdrawOk=True;gatesOk=True;pageDuplicates=0;problems=0`）、`CalibrationPrismResearchTest PASS`（`techId=9220;variantLoaded=1→0;lockedBefore=True;unlockedAfter=True`）、`COMPATIBLE ownedNativeStates=221/221`。
- **3D 建筑动画与 VFX（PASS，实机多帧目检）**：
  - 新增 `src/Atelier-Icarus/AtelierBuildingVfxManager.cs`（`[Visuals] EnableBuildingVfx = true`，仅本地星球、`180 m` 距离剔除、零碰撞体、安全着色器回退链实机命中 `Sprites/Default`）；校准釜 `#9658` 新增旋转星盘环、8 枚上升奥术光球与地面符文脉冲环（输出阻塞转琥珀红）；炼金工坊 `#9905` 新增星光光环+3 枚浮游合成晶簇、8 枚上升元素火花与 4 角水晶辉光；预览模式新增 `ForcedVisibleEntities` 与临时风力机 `2203` + 校准任务种子确保动效可见。
  - **`TESTMD` 实机验证**（归档 [runtime-phase5-vfx-20270101.log](docs/runtime-phase5-vfx-20270101.log)）：`[BuildingVfx] init shader=Sprites/Default;vfxRigs=2;calPowered=True;wsAuto=True;wsPowered=True`，清理后 `activeEnd=0;vfxRigsEnd=0`，0 报错。目检 6 张对比截图：[工坊 a](docs/verify_20270101_p5_workshop_vfx_a.png) / [b](docs/verify_20270101_p5_workshop_vfx_b.png)、[校准釜 a](docs/verify_20270101_p5_cauldron_vfx_a.png) / [b](docs/verify_20270101_p5_cauldron_vfx_b.png)、[高角度 a](docs/verify_20270101_p5_cauldron_vfx_hi_a.png) / [b](docs/verify_20270101_p5_cauldron_vfx_hi_b.png) —— 星环旋转且金↔青渐变、晶簇浮游、火花上升、地面符文青↔琥珀脉冲，无品红破损着色器（诚实备注：近距截图校准釜正中可见原版储物箱悬浮 `9058` 模组图标牌，系预览临时存入模组触发原版建筑图标显示所致）。
- **天赋树审阅文档（待用户审阅拍板）**：已输出 [docs/TALENT_TREE_REVIEW.md](docs/TALENT_TREE_REVIEW.md)（`56,497` B，含 80 点经济/XP 公式、`-28f` 布局、5 项现存差异、全部 219 个节点 + 2 项独立科技清单及 8 项决策清单）。
- **图标重绘**：按用户指示**暂缓**（未调用 Seedream）。
- **最终纯净正常模式回归与零污染审计**：PID `24752`（归档 [runtime-phase5-normal-20270101.log](docs/runtime-phase5-normal-20270101.log)，`209,790` B）：`items=241`、`bStageRecipes=0`、`oursChecked=17/17;pageDuplicates=0`、`page1VisibleTechs=325;page1CollisionPairs=0`、`verifiedProtos registered=7`、双 3D 模型加载、`COMPATIBLE ownedNativeStates=221/221`、`[BuildingVfx] init shader=Sprites/Default`、0 自测/预览日志、0 报错；`DSPGAME=0`、`com.ateliericarus.mod.cfg` 仅 `EnableSkillHotkeys=true` / `EnableBuildingVfx=true`（0 `[Debug]` 启用）、`org.yourname.dspbridge.cfg` 已恢复（`AllowWrites=false`、`BackgroundOnStartup=false`、`AutoLoadSave=`）；`TESTMD` 三文件 SHA256 与基线 100% 一致（`.dsv` `084D549B...` `8,703,382 B`；`.dspcore` `A76830A3...` `16,185 B`；`.moddsv` `32B53C29...` `319 B`）。

## 历史快照（2027-01-01 Phases 2–4 收官：3D 双建筑升级、31 配方定稿、MechDawn 零碰撞避让、主动技能与黑雾闭环实机全绿；已被上方 Phase 5 快照取代）

> **验证口径（必读）：** Core 单元测试 **1043 通过 / 0 失败**、Release 构建 **0 警告 / 0 错误**（`BUILD_AND_TEST_OK`、`DEPLOY_OK`），Release = 部署 SHA256 完全一致：`Atelier-Icarus.dll` `5,744,640` B SHA256 `EB47523C22A25CED56E9076D8A90A1C2D562852A3EC70F977CF206C9B1E9DE61`；`Atelier-Icarus.Core.dll` `196,608` B SHA256 `F5E5FA7CB088F3019820AB55175481F79A9F788A1340DEA78419B3194B4B3871`。Thunderstore 发布包 `dist/Atelier-Icarus-0.7.0.zip`：`4,399,818` B，SHA256 `C752F22B907C96477A42466515AE6AF58C7D86E8B25E66E5DB6D15AB2B6DA8EB`。全部 C# 修改与构建部署均通过 DSH Hub（`hub-1-jm0-mybzlwhx` / `hub-2-jm0-mybzv8yj` / `hub-3-jm0-myc087pk`）执行。

- **Phase 1（已推送 GitHub `a94cfd1`）**：同步 `docs/CURRENT_IMPLEMENTATION_STATUS.md`（`AP`）、`docs/DESIGN_CONFORMANCE.md`、`docs/伊卡洛斯的炼金工房-完整开发文档.md`（§6）并推送至 `origin/main`。
- **Phase 2（双 3D 建筑模型与非 Storage PBR 着色器升级，DSH `hub-1-jm0-mybzlwhx`）**：
  - `tools/build_alchemy_workshop_model.py`：`alchemy_workshop` 升级至 **11,455 顶点 / 16,050 三角形**（`2.100×2.680×2.100 m`，绕序 `1.0000`），新增 4 枚青色水晶角柱尖顶、4 枚琥珀拱顶导管节点与顶部倾斜轨道光环，并按户外暗天顶提亮 PBR（降低金属度、增强自发光）。
  - `tools/build_calibration_cauldron.py`：`calibration_cauldron` 升级至 **11,811 顶点 / 18,480 三角形**（`2.090×2.640×2.053 m`，绕序 `1.0000`），新增 4 座斜向黄铜+水晶校准塔与液面悬浮光环，同步提亮 PBR 与符文环发光。
  - `AtelierDspmModelLoader.cs`：新增 `FindStaticPbrTemplate` 优先选用非 Storage `PBR Standard` 模板（实机选中 `VF Shaders/Forward/PBR Standard Black Vertex Rotate`），提升 `_EmissionMultiplier`/`_EmissionColor` 至 `2.2f`；`Plugin.cs` 预览支持伴生炼金缶临时实体（`cauldronEntity`）并完整清理。
  - **实机白昼 4 角度截图（目检大幅提升）**：[工坊 a](docs/verify_20270101_p2_workshop_3d_a.png)、[工坊 b](docs/verify_20270101_p2_workshop_3d_b.png)、[炼金缶 a](docs/verify_20270101_p2_cauldron_3d_a.png)、[炼金缶 b](docs/verify_20270101_p2_cauldron_3d_b.png)（皇室蓝紫釜体+亮金雕纹+青绿药液气泡+星盘环；暖樱红木工坊+蒸馏瓶+3×3 矩阵+四角水晶）；归档 [runtime-phase2-3d-20270101.log](docs/runtime-phase2-3d-20270101.log)（`closed-clean entity=0;cauldronEntity=0`）。
- **Phase 3（A 阶段 31 配方定稿 + `AlchemyPieceCatalog` + 避让 Mechanical Dawn 零碰撞，DSH `hub-2-jm0-mybzv8yj`）**：
  - `AlchemyRecipeCatalog.cs`：31 条 A 阶段配方全部定稿（清除“草稿/未定稿”文案，保留 `DraftNumberNoteZh` 兼容别名），统一平衡周期/功耗/槽位/触媒加成并补齐主题 3×3 提示棋盘（基础 3 条 180/300/360 tick；战斗 dawn/star/crown 240/360/600 tick；炼金 7 条 300–720 tick）。新增顶层 `AlchemyPieceCatalog` 覆盖 3 项 `alchemy.base.*` 星标多格片形与全部 8 项暗雾载体。
  - `AtelierWorkshopWorkbenchUi.cs`：接入 `AlchemyPieceCatalog`，清除全部 10 处“草稿”界面文案（副标题 + 9 处状态/分类文本）。
  - `TalentTechRegistration.cs`：按用户决议**以 Mechanical Dawn 为主避让**，天赋树整体下移 `-28f`（`QualityCapTechPosY`/`PrismResearchTechPosY` `-66f → -94f`，炼金区与战斗树起点 `-34f → -62f`），为 `3993@(9,-55)` / `3994@(13,-55)` 留出净空带。
  - Core 测试增至 **1043/0**（新增 `AlchemyPieceCatalogTests`）。
  - **`TESTMD` 实机核验（归档 [runtime-phase3-20270101.log](docs/runtime-phase3-20270101.log)）**：`[OldTechReplacement] POSTLOAD ... page1VisibleTechs=325;page1CollisionPairs=0;page1MinDistance=2.6;...;prismResearchPosition=32,-94` —— 同装 `Mechanical Dawn` **零碰撞**！
- **Phase 4（主动战斗技能运行时 + 黑雾战斗实机闭环，DSH `hub-3-jm0-myc087pk`）**：
  - `CombatKeyRuntime.cs`：新增 `TryActivateSkill(keyNodeId)`（即时刷新 `MechaStatBridge.ApplyCurrent`）与 `DescribeActiveStatus(sheet, tick)`。
  - `Plugin.cs`：注册无 GUID 前缀 Interop 命令 `combat-activate-skill`；新增 `[Combat] EnableSkillHotkeys`（默认 `true`，`Alt+1..5` 触发 `CK-fire-5-0`/`CK-fire-20-1`/`CK-fire-20-2`/`CK-survival-25-0`/`CK-mobility-5-0`）；新增默认 `false` 的 `[Debug] DarkFogCombatLiveSelfTest`。
  - `TalentMilestoneTracker.cs`：新增自测用 `FlushForSelfTest()`。
  - **`TESTMD` 实机自测（归档 [runtime-phase4-combat-20270101.log](docs/runtime-phase4-combat-20270101.log)）**：
    - `[CombatKeyTest] PASS ... absorption=0.6;prismDelta=18000;breakRestored=20000;immuneZero=0;drPct=75;probeDamage=3749/3749;lethalHeal=45001/150000`。
    - `[DarkFogCombatTest] PASS skills4Ok=True;cooldownOk=True;bulwarkImmuneOk=True;killsAccepted=3;eliteBossTableOk=True;delivered=6;duplicateBlocked=True;milestoneOk=True;wheelOk=True`；`RESTORED hp=360000 shield=1000000000 accepted=0 wheel=0 restoredOk=True`。
  - **最终纯净正常模式回归（PID `28396`，归档 [runtime-phase4-normal-20270101.log](docs/runtime-phase4-normal-20270101.log)，`215,942` B）**：`items=241`、`verifiedProtos registered=7`、`page1VisibleTechs=325;page1CollisionPairs=0;page1MinDistance=2.6`、双 3D 模型应用、`COMPATIBLE ownedNativeStates=221/221`、0 自测/预览日志、0 `Atelier-Icarus`/`DSPCore` 错误。
- **终检零污染审计**：`DSPGAME=0`、`com.ateliericarus.mod.cfg` 0 个 `= true`、`org.yourname.dspbridge.cfg` 恢复（`AllowWrites=false`、`BackgroundOnStartup=false`、`AutoLoadSave=`），`TESTMD` 三文件 SHA256/大小/UTC 时间戳与基线 100% 一致（`.dsv` `084D549B...` `8,703,382 B`；`.dspcore` `A76830A3...` `16,185 B`；`.moddsv` `32B53C29...` `319 B`）。
- **剩余长期 P3 项**：自然游玩下多星球/多建筑长周期分拣器压测；28 条 B 阶段过渡制造台凭证迁移评估；科技树 219 张独立原画与透明通道升级；3D 建筑动画与粒子特效迭代。

## 历史快照（2027-01-01 Wave C：黑雾实测原型映射、3D 着色器修复、Thunderstore 发布打包与终检收官；已被上方 Phases 2–4 快照取代）

> **验证口径（必读）：** Core 单元测试 **1034 通过 / 0 失败**、Release 构建 **0 警告 / 0 错误**（`BUILD_AND_TEST_OK`、`DEPLOY_OK`），Release = 部署 SHA256 完全一致：`Atelier-Icarus.dll` `5,655,040` B SHA256 `0394C03629D4C04E60FB85ECDDF51587E926E21439F7129875E963B7F37731CE`；`Atelier-Icarus.Core.dll` `194,560` B SHA256 `65E8D1A8176602F0C156BBD347C28B94E7C2333F95EE9CB5542B3C819591BB5D`。Thunderstore 发布包 `dist/Atelier-Icarus-0.7.0.zip`：`4,437,709` B，SHA256 `9D503DC5564C67E54C430FD0F1366972801FDC4301385D853AA34A295109D18C`（6 项条目齐全）。全部 C# 代码修改与构建部署均通过 DSH Hub（`hub-6-j30-mybuqwks` / `hub-7-j30-mybv66da`）执行。

- **Wave C1 — 7 项实测黑雾精英/Boss 映射、启动横幅与日照侧预览（DSH `hub-6-j30-mybuqwks`）**：
  - `src/Atelier-Icarus.Core/DarkFogKillPolicy.cs`：新增 `RegisterDefaultVerifiedDsp01035Prototypes()`（默认表保持空以兼容旧测试），基于 Wave B 实测的 31 项 `LDB.enemies` 原型注册 7 项：`Boss` = `8101`（中枢核心）、`8120`（行星基地）；`Elite` = `8111`（日蚀要塞）、`8112`（巨鲸）、`8116`（中继站）、`8119`（火种）、`8130`（守卫者）。Core 测试 +5 至 **1034/0**。
  - `src/Atelier-Icarus/DarkFogLootBridge.cs` & `Plugin.cs`：`DataPostLoad` 调用 `InitializeVerifiedPrototypes()` 输出 `[DarkFogLoot] verifiedProtos registered=7 boss=8101,8120 elite=8111,8112,8116,8119,8130`；刷新启动横幅为 `PROTOTYPE-ALPHA v0.7.0`；`AlchemyWorkshopUiPreviewUpdate` 新增日照半球干地搜索（已对真实 `Assembly-CSharp.dll` 核实 `PlanetData.runtimeLocalSunDirection` 与 `PlanetRawData.QueryHeight`）。
  - 新增 Thunderstore 脚手架：`thunderstore/{manifest.json,README.md,CHANGELOG.md,icon.png}`（`icon.png` 256×256 RGBA `121,565` B，源自 Seedream 5.5 炼金工坊原画）、纯 ASCII `tools/pack-thunderstore.ps1`；`.gitignore` 加入 `dist/`。
  - `OldTechReplacement.cs` 未改动：原版升级页零碰撞；`TESTMD` 6 组碰撞系第三方 `Mechanical Dawn` 科技 `3993`/`3994` 所致，已在文档中如实记录。
- **Wave CF1/CF2 — 3D 建筑着色器光照/法线/MS 修复与重打包（DSH `hub-7-j30-mybv66da`）**：
  - 根因定位：克隆自 2101 Storage MK.I 的 `VF Shaders/Forward/PBR Standard Storage`（`hasColor=True;hasEmColor=False;hasEmSwitch=True;hasEmTex=True;hasNormal=True;hasMs=True`）要求法线 AG/RG/RGB 兼容与 `_MS_Tex`（G/B 置零）通道打包，并需显式 `_Color=white` 与禁用 `ENABLE_VERTA`。
  - `AtelierDspmModelLoader.cs`：新增 `FixNormalForDsp`（`a=r` 保留 `r,g,b`）、`FixMsForDsp`（`g=b=0`）、`_Color=white`、`_EmissionColor`（存在属性时）、`DisableKeyword("ENABLE_VERTA")`、`EnableKeyword("_ENABLE_VFINST")`/`_EMISSION`、材质诊断日志及 `prefab.mesh/meshes/materials/lodDistances/lodSubmeshIgnores` 补齐。
  - 重新打包 `dist/Atelier-Icarus-0.7.0.zip`（含最新 DLL）。
- **Wave C3 — TESTMD 实机视觉与原型核验**：
  - **日照侧 3D 对比截图**：[verify_20270101_workshop_3d_day_a.png](docs/verify_20270101_workshop_3d_day_a.png)、[verify_20270101_workshop_3d_day_b.png](docs/verify_20270101_workshop_3d_day_b.png)（修复后可见青绿药水瓶、黄铜蒸馏管、红木工作台、3×3 合成矩阵与青色底环；如实记录：受 `PBR Standard Storage` `hasEmColor=False` 及金属拱顶反射夜空天顶影响，顶部金属拱与悬浮水晶偏暗；另当前 `TESTMD` 未放置炼金校准台实体，未重拍炼金缶实体）。
  - **合成器与 `alchemy.base.*` 原型实机核验**：[verify_20270101_replicator_row9_base.png](docs/verify_20270101_replicator_row9_base.png)（合成器 `炼金工房` 页签显示工坊/校准台等 45 个配方格，不伪造 A 阶段中间物手搓配方）；通过 `game_export_prototypes` 实测全部 3 项 `alchemy.base.*` 物品在 `LDB.items` 合法注册：`9766` 中和剂（`gridIndex=3901`，`iconRenderable=true`）、`11415` 五色精华（`gridIndex=3902`，`iconRenderable=true`）、`11386` 调律催化剂（`gridIndex=3903`，`iconRenderable=true`）。
  - **预览 Run 归档**：[runtime-wave-c-preview-20270101.log](docs/runtime-wave-c-preview-20270101.log)（`239,523` B，`closed-clean entity=0;activeEnd=0;keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`，0 `Atelier-Icarus`/`DSPCore` 错误）。
  - **最终正常模式纯净回归（PID `3448`，归档 [runtime-wave-c-normal-20270101.log](docs/runtime-wave-c-normal-20270101.log)，`217,481` B）**：`items=241`、`verifiedProtos registered=7`、新版启动横幅、双 3D 模型均 applied（含 `mat=` 日志）、`COMPATIBLE ownedNativeStates=221/221`、0 自测/预览日志、0 `Atelier-Icarus`/`DSPCore` 错误。
- **终检零污染审计**：`DSPGAME=0`、`com.ateliericarus.mod.cfg` 0 个 `= true`、`org.yourname.dspbridge.cfg` 已恢复（`AllowWrites=false`、`BackgroundOnStartup=false`、`AutoLoadSave=`），`TESTMD` 三文件 SHA256/大小/UTC 时间戳与基线 100% 一致（`.dsv` `084D549B...` `8,703,382 B`；`.dspcore` `A76830A3...` `16,185 B`；`.moddsv` `32B53C29...` `319 B`）。**本轮未执行 git commit/push。**
- **诚实遗留边界（见 `docs/伊卡洛斯的炼金工房-完整开发文档.md` §6）**：`PBR Standard Storage` 顶部高金属拱反射偏暗/无 `_EmissionColor` 可在后续切至非 Storage `PBR Standard` 优化；A 阶段 31 条配方数值/片形定稿与 28 条凭证迁移；高强度自然黑雾实战掉落/受击与多星球分拣器长周期压测；`Mechanical Dawn` 跨 MOD 科技树 `3993`/`3994` 碰撞记录。

## 历史快照（2027-01-01 Wave B：39 个战斗关键天赋、`alchemy.base.*` 物品化与真实触媒消耗、黑雾/科技树诊断及 TESTMD 实机自测闭环；已被上方 Wave C 快照取代）

> **验证口径（必读）：** Core 单元测试 **1029 通过 / 0 失败**、Release 构建 **0 警告 / 0 错误**（`BUILD_AND_TEST_OK`），部署 = Release（`DEPLOY_OK`）：`Atelier-Icarus.dll` `5,640,704` B SHA256 `C6A5D958EE93C9E25B8A6C9B3EF90CC59719F26CBD689DEDCA9D4C5BD69E9C22`；`Atelier-Icarus.Core.dll` `194,560` B SHA256 `D7D2EB50E805BDC731E09EE0CE210FFD9091E078BBB997FCC1F6EA20CFC110D7`。全部 C# 代码修改与构建部署均通过 DSH Hub（`hub-4-j30-mybtb5i8` / `hub-5-j30-mybu7vtl`）执行。

- **Step B1 — 39 个战斗关键天赋机制与运行时桥接（DSH `hub-4-j30-mybtb5i8`）**：
  - 新增 `src/Atelier-Icarus.Core/CombatKeyEffects.cs`（512 行）与 `src/Atelier-Icarus/CombatKeyRuntime.cs`（128 行），覆盖全部 39 个规范战斗关键节点 ID（`AllMappedKeyNodeIds`、`DescribeKeyEffect`、`Evaluate`、`OnShieldBroken`、`ComputeShieldPrismEnergy`、`ResolveLethalPrevention`、`TryActivateSkill` 10 个主动技能），并严格保持 `CombatStatAggregator.Aggregate(null, null, keyIds)` 基础倍率为 `1.0` 的既有不变量。
  - 接入 `MechaStatBridge.cs`（新增 `CoreEnergyCap` `double` 与 `EnergyShieldEnergyRate` `long` 基线/漂移折算与 tick 驱动）与 `CombatPatches.cs`（免疫、60–95% 护盾吸收、护盾棱镜回能、应急护盾破盾恢复、静态 60%/低血 75% 减伤、致死保护）。
  - `Plugin.cs` 新增默认 `false` 的 `[Debug] CombatKeySelfTest`；Core 测试新增 `CombatKeyEffectsTests`（+37 项）。
- **Step B2 — `alchemy.base.*` 注册、真实触媒消耗、黑雾与科技树诊断（DSH `hub-5-j30-mybu7vtl`）**：
  - `ContentRegistration.cs`：`ExpectedItemCount` 238→**241**，末尾追加 `alchemy.base.neutralizer`、`alchemy.base.essence`、`alchemy.base.tuning-catalyst`（索引 238..240，Materials 页，网格 **row 9 cols 1..3**，不挪动校准站 r8c29 与炼金工坊 r8c30）。
  - `AlchemyWorkshop.cs` / `AtelierWorkshopWorkbenchUi.cs`：新增向后兼容的 `CatalystItemId`，启用触媒时真实消耗最高品质 `alchemy.base.tuning-catalyst`×1（缺失返回 `insufficient_catalyst:*` 且不修改库存）；Core 测试 +3 项至 **1029/0**。
  - `DarkFogLootBridge.cs` / `Plugin.cs`：新增一次性 `LogEnemyPrototypes()` 输出 `LDB.enemies.dataArray` 真实 ID 清单；`OldTechReplacement.cs` 新增 `LastCollisionDetail` 输出碰撞节点明细；复核 4 个 DSPCore UI 文件 `en-US` 双语无缺失。
- **Step B3 — TESTMD 实机验收**：
  - **自测 Run 1（归档 [runtime-wave-b-selftests-20270101.log](docs/runtime-wave-b-selftests-20270101.log)，`221,228` B）**：
    - `Content: registered items=241 plusMachines=2 pages=1 tabs=atelier-materials=3 recipes=15+28voucher+1station+1workshop recipeTab=3 finalArtItems=241/241 embeddedFiles=109 talentArt=41/41 boundNodes=219`。
    - `[TalentMilestoneTest] PASS`（`RESTORED level=1 points=0 milestones=0`）。
    - `[LootBackendTest] PASS`（`RESTORED wheel=0 accepted=0 recent=0 originalInventoryCountsRestored=true`）。
    - `[CombatKeyTest] PASS`（`phaseShield+shieldPrism+emergencyShield+immovable+indomitableSoul;absorption=0.6;prismDelta=18000;breakRestored=20000;immuneZero=0;drPct=75;probeDamage=3749/3749;lethalHeal=45001/150000`，`RESTORED hp=360000 shield=1000000000 keys=6`）。
    - **真实 `LDB.enemies` 原型 ID（共 31 项）**：太空 19 项（`8101:中枢核心`、`8102:日蚀要塞装配港`、`8103:巨鲸装配港`、`8104:枪骑装配港`、`8105:光能接收站`、`8106:等离子发生塔`、`8107:相位激光塔`、`8108:种子节点`、`8109:水平连接桥`、`8110:纵向通道`、`8111:日蚀要塞`、`8112:巨鲸`、`8113:枪骑`、`8114:高速拦截机`、`8115:小型炸弹机`、`8116:中继站`、`8117:工蚁`、`8118:重型运输船`、`8119:火种`）；地面 12 项（`8120:行星基地`、`8121:强袭者营地`、`8122:游骑兵营地`、`8123:守卫者营地`、`8124:高能激光塔`、`8125:等离子哨戒塔`、`8126:等离子护盾`、`8127:导轨`、`8128:强袭者`、`8129:游骑兵`、`8130:守卫者`、`8131:运输车`）。
    - **`TESTMD` 科技树 6 组碰撞根因确认（均为 `Mechanical Dawn` 科技与天赋区碰撞）**：`3993(molecularHubSpeedTechName)@9,-55` ↔ `9014/9017/9080`；`3994(MechDawn_Tech_1982_Name)@13,-55` ↔ `9078/9080/9081`（原版零碰撞）。
    - 双 3D 模型均 `applied`（`calibration_cauldron` 10,459 顶点；`alchemy_workshop` 10,139 顶点），0 `Atelier-Icarus`/`DSPCore` 错误。
  - **正常模式回归 Run 2（PID `25312`，归档 [runtime-wave-b-normal-20270101.log](docs/runtime-wave-b-normal-20270101.log)，`216,077` B）**：`items=241/241`、`COMPATIBLE ownedNativeStates=221/221`、双 3D 模型均 applied、0 自测日志、0 `Atelier-Icarus`/`DSPCore` 错误。
- **收尾零污染**：游戏已退出（`DSPGAME=0`），`com.ateliericarus.mod.cfg` 0 个 `= true`，`org.yourname.dspbridge.cfg` 恢复（`AllowWrites=false`、`BackgroundOnStartup=false`、`AutoLoadSave=`），`TESTMD` 三文件 SHA256/大小/时间戳与启动前 100% 一致（`.dsv` `084D549B...` `8,703,382 B`；`.dspcore` `A76830A3...` `16,185 B`；`.moddsv` `32B53C29...` `319 B`）。
- **本轮未执行 git commit/push**；待 Wave C 跟进：基于已核实 31 个 `LDB.enemies` ID 固化 `DarkFogKillPolicy` 精英/Boss 映射、处理或记录 `Mechanical Dawn` `3993`/`3994` 碰撞、白昼光照下补拍 `alchemy_workshop` / `calibration_cauldron` 清晰 3D 截图、实机截取合成器 `炼金工房` 页签 row 9 cols 1..3 确认 3 个 `alchemy.base.*` 图标、打包清单复核与终检。

## 历史快照（2027-01-01 Wave A：P0 收尾、炼金工坊 `#9905` 3D 模型、5 张 Seedream 5.5 专属图标与工作台交互验收；已被上方 Wave B 快照取代）

> **验证口径（必读）：** Core 单元测试 **989 通过 / 0 失败**、Release 构建 **0 警告 / 0 错误**（`BUILD_AND_TEST_OK`），部署 = Release：`Atelier-Icarus.dll` `5,627,904` B SHA256 `6F5C623650ADE898769FF95C93F7A66A3E3F51162764068E7DCD4A2662C0C55A`；`Atelier-Icarus.Core.dll` `175,616` B SHA256 `06166FF48ABDA70A4883CD7DBCC7850C4549D202D5FD55B664B110BA83FA3294`；`Assets\Models\alchemy_workshop\alchemy_workshop.dspm` `655,708` B SHA256 `52A9BBFAF5F84AEC328F2BA0D8C667B7A926089A0DA32494CEBB44C4DC173935`。全部 C# 代码修改与 Seedream 5.5 图标生成均通过 DSH Hub（`hub-1-j30-mybsbixq` / `hub-2-j30-mybsfyko` / `hub-3-j30-mybswhi6`）执行。

- **3D 建模（炼金工坊 `#9905`）**：`tools/build_alchemy_workshop_model.py`（纯 Python 标准库）生成 `alchemy_workshop.dspm` 与 4 张 512×512 RGBA 贴图（4×2 图集：slate/brass/bronze/crystal/mahogany/potion/synth_grid/amber）。规格：**10,139 顶点 / 14,082 三角形 / 包围盒 2.100×2.680×2.100 m / Unity LH 绕序校核 1.0000**；`Atelier-Icarus.csproj` 嵌入 4 张 PNG；`AlchemyWorkshopBuilding.cs` 的 `ConfigurePrefab` 补耗电标记（500 work / 80 idle）并调用 `AtelierDspmModelLoader.TryApplyBuildingModel(prefab, "alchemy_workshop")`。
- **Seedream 5.5 专属图标（5/5 成功，零降级、零限额）**：`assets/seedream-wave-a-manifest.json`（模型 `doubao-seedream-5-5-261028`，`size=1K`，`output_format=png`），通过 DSH 调用 `tools/run_seedream_batch.ps1` 生成并转为 80×80 RGBA 圆角 PNG：`building_calibration_station.png`、`building_alchemy_workshop.png`（均已接入建筑原型）、`base_neutralizer.png`、`base_five_element_essence.png`、`base_tuning_catalyst.png`（供 Wave B `alchemy.base.*` 物品化复用）。
- **P0 修复与配方平衡**：
  1. `AtelierEquipmentUi.cs`：`UIMechaWindow` 右上角「装备」按钮移至 `anchoredPosition=(-108, -14)`、`sizeDelta=(88, 26)`，彻底消除与原生刷新/关闭 `X` 按钮的重叠（[verify_20270101_mecha_btn_fix.png](docs/verify_20270101_mecha_btn_fix.png)）。
  2. `AlchemyWorkshopBuilding.cs`：炼金工坊正式建造配方调整为 `钢材×6 + 电路板×6 + 玻璃×6 + 棱镜×4`、耗时 `6.0s`（`TimeSpend=360`），更新中英文描述并移除“过渡原型成本，非定稿”草稿文案。
  3. `AtelierWorkshopWorkbenchUi.cs`：修复「调合工作台」16 个特性按钮溢出盖住底部动作栏及配方/材料分页 3 行文本挤压问题（窗口 `1060×760`、`_recipeList`/`_materialList` 改为 `PageSize=2`、特性网格改为 `Fr(1f)` 均分、动作栏紧凑化至 `30px×3`）。
  4. `Plugin.cs`（仅 Debug 预览）：`AlchemyWorkshopUiPreviewUpdate` 新增空地搜索，避免预览建筑生成在已有建筑内部。
- **TESTMD 实机验收**：
  - **独立 `AlchemyWorkshopUiSelfTest`（归档 [runtime-workshop-ui-selftest-20270101.log](docs/runtime-workshop-ui-selftest-20270101.log)）**：`PASS ... legacyOk=True; keysOk=True; transferOk=True; closedOnDeselect=True; activeEnd=0; cleanupOk=True; dspCoreUiWindow=true; inventoryAndWorkbench=true`，0 `Atelier-Icarus`/`DSPCore` 错误。
  - **双 3D 模型实机应用**：`[DspmModelLoader] applied:calibration_cauldron;vertices=10459;submeshes=1;bounds=2.09x2.64x2.053` 与 `applied:alchemy_workshop;vertices=10139;submeshes=1;bounds=2.1x2.68x2.1`（注：`TESTMD` 玩家所在侧当时处于黑夜背光，实体 73 离屏 3D 截图偏暗，待 Wave B 在白昼侧补拍清晰光影图）。
  - **UI 与工作台真实交互截图**：[Mecha 装备按钮修复](docs/verify_20270101_mecha_btn_fix.png)、[合成器炼金工房新图标](docs/verify_20270101_replicator_icons.png)、[调合工作台布局修复](docs/verify_20270101_workshop_workbench.png)、[工作台点击旋转/镜像/放置/手动调合](docs/verify_20270101_workshop_board_click.png)（实测：`手动调合成功：启明灵露·火力，品质 90/100 · 产出 1 件 · 额外产出 0 件`，库存 4→5 种；预览 `closed-clean entity=0;activeEnd=0;keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`）。
  - **正常模式回归（PID `20492`，归档 [runtime-wave-a-20270101.log](docs/runtime-wave-a-20270101.log)）**：`COMPATIBLE ownedNativeStates=221/221`、双 3D 模型均 applied、0 自检/预览日志、0 `Atelier-Icarus`/`DSPCore` 错误或异常。
- **收尾零污染**：游戏已退出（`DSPGAME=0`），`com.ateliericarus.mod.cfg` 0 个 `= true`，`org.yourname.dspbridge.cfg` 恢复（`AllowWrites=false`、`BackgroundOnStartup=false`、`AutoLoadSave=`），`TESTMD` 三文件 SHA256/大小/时间戳与启动前 100% 一致（`.dsv` `084D549B...` `8,703,382 B`；`.dspcore` `A76830A3...` `16,185 B`；`.moddsv` `32B53C29...` `319 B`）。
- **本轮未执行 git commit/push**；已知待 Wave B 跟进：`TESTMD` 上 `OldTechReplacement` 显示 `page1VisibleTechs=325; page1CollisionPairs=6`（疑似同环境其它 MOD 新增 2 项科技触发）、炼金工坊白昼 3D 亮光补拍、`alchemy.base.*` 物品注册与真实触媒消耗、38 个战斗关键天赋机制与黑雾实战闭环、`en-US` 文案补齐。

## 历史快照（2026-12-30，升级页放出驱动引擎 `2901..2906` 与 TESTMD 实机复验；已被上方 Wave A 快照取代）

> **验证口径（必读）：** Core 单元测试 **989 通过 / 0 失败**、Release 构建 **0 警告 / 0 错误**（`BUILD_AND_TEST_OK`），部署 = Release：`Atelier-Icarus.dll` `4,179,968` B SHA256 `23E0B7B12FCE05E46A788FE686C435C545F09B3F99682BC1B93F40C9EF581A2F`；`Atelier-Icarus.Core.dll` `175,616` B SHA256 `A5E996D08F0BC95E6E7CDD754F322FD8F666B4A275A7085C0A91D4114F6D5FA6`。

- **变更范围**：仅修改 `src/Atelier-Icarus/OldTechReplacement.cs`：将驱动引擎 `2901..2906` 从 `HiddenMechaRanges` 移入 `RetainedVanillaRanges`，`HiddenMechaRanges` 变为 **16 家族 / 99 项**，`RetainedVanillaRanges` 变为 **17 条线 / 101 项**；第 1 组（`4101..4104` / `3601..3606` / `3901..3904`）整体上移 `+4f` 至 `Y=46/42/38`，`2901..2906` 置于第 2 组顶部 `Y=32f`（机舱容量 `2301..2307` `Y=28f` 正上方）；第 3/4 组、`2099@(29,10)` 及下方天赋区（`Y=-34..-98.32`）不变；`MechaStatBridge` 已通过 `DriftAdd` 折叠 `MaxSailSpeed`/`MaxWarpSpeed` 原生科研漂移，未改动。
- **TESTMD 实机复验（PID `11392`，归档 `LogOutput-20261230_084814-final-pid11392.log`）**：
  - `hiddenWhitelistCount=99; oldMechaPage1CheckedHidden=99; stillPublished=0; stillNotObsolete=0; stillWithUnlockFunctions=0`
  - `retainedWhitelistCount=101; retainedPositioned=101; retainedFound=101; retainedHidden=0; retainedUnpublished=0`
  - `cleanedExplicitPrereqs=1; cleanedImplicitPrereqs=17; residualHiddenPrereqs=0`（`2901..2906` 已从 `explicitVanillaIds` 移除）
  - `page1VisibleTechs=323; page1CollisionPairs=0; page1MinDistance=2.6`
  - `COMPATIBLE ownedNativeStates=221/221`、`[DspmModelLoader] applied:calibration_cauldron;vertices=10459;submeshes=1;bounds=2.09x2.64x2.053`、0 `Atelier-Icarus`/`DSPCore` 错误或异常。
- **UI 实机截图验收**：[docs/verify_20261230_upgrade_page_drive_engine.png](docs/verify_20261230_upgrade_page_drive_engine.png)（`ui_inspect` 确认 `驱动引擎 ( 1 )`–`( 6 )` 全部在列；视觉确认第 1 组 `宇宙探索`/`矿物利用`/`研究速度` 未裁剪、`驱动引擎` 与第 2 组连线清晰且零重叠）。
- **收尾零污染**：游戏已退出（`DSPGAME=0`），`com.ateliericarus.mod.cfg` 0 个 `= true`，`org.yourname.dspbridge.cfg` 恢复（`AllowWrites=false`、`BackgroundOnStartup=false`、`AutoLoadSave=`），TESTMD 三文件时间戳/大小/SHA256 与启动前完全一致。

## 历史快照（2026-12-30 凌晨，炼金缶 3D 模型生成与 TESTMD 实机验收；已被上节取代）

> **验证口径（必读）：** 本轮由工程子代理执行构建/部署/实机验收，本段为文档整合；最新 DLL/部署哈希与 TESTMD 验收结论由主代理回填：`Atelier-Icarus.dll` `4,179,968` B SHA256 `15804180BA17CBA50815AD672D8015D82069794B43B690D78D66829BCAD818EB`；`Atelier-Icarus.Core.dll` `175,616` B SHA256 `09E787C4AD69534C820B799D4CB41D5E721663470EA4B148A96C3CC36B02CCC5`；TESTMD 验收结论 `PASS（TESTMD 实体 29 成功应用 calibration_cauldron.dspm，10,459 顶点 / 16,304 三角形 / 包围盒 2.09×2.64×2.053，无反面剔除、无穿模、0 Error/Exception；TESTMD 三文件时间戳/大小/SHA256 零改写；配置已全部恢复）`。上轮（2026-12-30，下方快照）基线仍为 DLL `2,628,608 B` `C59F2EF3F760F1B726AECB69239F5C38CE8D00538075E4AC9FCB2F0A8592020E` / Core `175,616 B` `09E787C4AD69534C820B799D4CB41D5E721663470EA4B148A96C3CC36B02CCC5`。

- **炼金缶 3D 模型生成（2026-12-30）**：`tools/build_calibration_cauldron.py`（纯 Python 标准库：math/struct/zlib/os）生成仿《苏菲的炼金工房2》炼金缶 + 戴森球星盘校准环的 `calibration_cauldron.dspm` 与 `albedo.png` / `ms.png` / `normal.png` / `emission.png`（512×512 RGBA，4×2 图集）。规格：**10,459 顶点 / 16,304 三角形 / 包围盒 2.09×2.64×2.05 m / Unity LH 绕序校核 1.0000**；产物在 `src/Atelier-Icarus/Assets/Models/calibration_cauldron/`。
- **嵌入与加载器改动**：`Atelier-Icarus.csproj` 新增 4 张 PNG 的 `EmbeddedResource`（`LogicalName="AtelierIcarus.Model.calibration_cauldron.%(Filename)%(Extension)"`；`.dspm` 走既有 `AtelierIcarus.Model.%(Filename)%(Extension)`）；`AtelierDspmModelLoader.cs` 的 `BuildMaterial` 在 `emission != null` 时设 `_EmissionSwitch=1f`、`_EmissionMultiplier=1.8f`、`_EmissionMask=Color.white`（若存在该属性），并写入 `_EmissionTex`；`CalibrationStation.cs` 在 `ConfigurePrefab` 后调用 `TryApplyBuildingModel(prefab, "calibration_cauldron")`。
- **构建/部署**：Core 单元测试 989 通过 / 0 失败，Release 构建 0 警告 / 0 错误（`BUILD_AND_TEST_OK`）；部署 = Release，最新大小与 SHA256 见上方 `15804180BA17CBA50815AD672D8015D82069794B43B690D78D66829BCAD818EB` / `09E787C4AD69534C820B799D4CB41D5E721663470EA4B148A96C3CC36B02CCC5` / `4,179,968` / `175,616` 回填位。
- **TESTMD 实机验收**：日志行 `[Atelier-Icarus] [DspmModelLoader] applied:calibration_cauldron;...`；截图 [docs/verify_20261230_cauldron_3d_a.png](docs/verify_20261230_cauldron_3d_a.png)、[docs/verify_20261230_cauldron_3d_b.png](docs/verify_20261230_cauldron_3d_b.png)（实体 29 电网内炼金校准台）；结论 `PASS（TESTMD 实体 29 成功应用 calibration_cauldron.dspm，10,459 顶点 / 16,304 三角形 / 包围盒 2.09×2.64×2.053，无反面剔除、无穿模、0 Error/Exception；TESTMD 三文件时间戳/大小/SHA256 零改写；配置已全部恢复）`。
- **配置恢复与零污染**：`com.ateliericarus.mod.cfg` 全部 `Debug.*=false`、`org.yourname.dspbridge.cfg` 恢复（`AllowWrites=false`、`AutoLoadSave=`、`BackgroundOnStartup=false`），游戏已退出；TESTMD 存档（`.dsv`/`.dspcore`/`.moddsv`）零污染，结论并入 `PASS（TESTMD 实体 29 成功应用 calibration_cauldron.dspm，10,459 顶点 / 16,304 三角形 / 包围盒 2.09×2.64×2.053，无反面剔除、无穿模、0 Error/Exception；TESTMD 三文件时间戳/大小/SHA256 零改写；配置已全部恢复）`。
- **差距清单摘要**（详见 `docs/伊卡洛斯的炼金工房-完整开发文档.md` §6）：6 大类 = ①3D 建模与美术（炼金工坊 `#9905` 仍用原版 2101 待建模替换、炼金缶为参数化高精 `.dspm` 可继续手绘贴图/动画粒子迭代、科技树 41 张图标为按主题 fan-out 非 219 张独立原画且为深靛圆角底非透明通道、`UIMechaWindow`「装备」按钮与关闭 `X` 轻微重叠）；②除 `CK-fire-25-1` 外其余 38 个战斗关键天赋未逐项实现独立机制与特效（仅 pass-through flag）、`EnergyShieldResist`/`TakeDamage`/虚拟副炮弹药未完成高强度黑雾实战受击验收；③`DarkFogKillPolicy` 精英/Boss 原型映射表默认为空、自然黑雾战斗掉落/精英雾核/Boss 三类互斥/9 项里程碑未长期实战闭环；④A 阶段 31 条配方数值与拼块形状为工程草稿、`alchemy.base.*` 未注册为可持有物品、触媒未消耗实体、28 条凭证仍走 B 阶段、3×3 棋盘点击未留完整截图、`AlchemyWorkshopUiSelfTest` 待单开复跑确认 `legacyOk=True`；⑤`en-US` 文案缺、多星球/多建筑长周期分拣器物流压测未做、Thunderstore/r2modman 发布包与安装文档待整理；⑥里程碑"缺 1 点"已由开局赠礼 +1 补齐（已解决但属实现拍板）、`CalibrationStation`/`AlchemyWorkshop` 正式平衡成本待调优。
- **本轮未执行 git commit/push**；工程侧改动文件以工程子代理记录为准（本轮相关：`tools/build_calibration_cauldron.py`、`src/Atelier-Icarus/Assets/Models/calibration_cauldron/*`、`Atelier-Icarus.csproj`、`AtelierDspmModelLoader.cs`）。

## 当前权威快照（2026-12-30，校准台供电/UI 修复、升级科技页重排、LiveSelfTest 实机闭环；取代下方 2026-12-29 Waves 1–4 快照）

> **验证口径（必读）：** 已在真实 `DSPGAME.exe`（DSP 0.10.35.29642 + DSPCore 0.3.0）完成实机验收；Core 单元测试 **989 通过 / 0 失败**；Release 构建 **0 警告 / 0 错误**（`BUILD_AND_TEST_OK`，2026-12-30 重跑）。DLL 哈希（Release = 部署）：`Atelier-Icarus.dll` 2,628,608 B SHA256 `C59F2EF3F760F1B726AECB69239F5C38CE8D00538075E4AC9FCB2F0A8592020E`；`Atelier-Icarus.Core.dll` 175,616 B SHA256 `09E787C4AD69534C820B799D4CB41D5E721663470EA4B148A96C3CC36B02CCC5`。

- **校准台供电与 UI 修复（均已重编译重部署并实机复核）**：`CalibrationStation` 新增 `RefreshPowerStatus`（组件每 tick 与打开/刷新窗口时从实时电网刷新供电状态）、`ConfigurePrefab` 补耗电标记、新增 `RefreshPowerConsumers`；UI 补充说明文案（30 kW 工作 / 4.8 kW 待机、断电不推进）、底部 4 个一键存取按钮，并修复底部 `wrap`/`columnGap` 布局。
- **`CalibrationStationLiveSelfTest` 实机闭环（TESTMD 存档，日志归档 [docs/runtime-calibration-20261230.log](docs/runtime-calibration-20261230.log)，18 行）**：
  - `OUTAGE-PASS elapsedSimTicks=61 updateCalls=94 progress=0 completed=0 powered=False gridServe=0 leftModule=2 leftData=2`
  - `SNAPSHOT-PASS midProgress=90 restoredProgress=90 rngEqual=True rng=9E3779B97F4A7C15 completed=0 bytes=16 reexportIdentical=True`
  - `POST-SNAPSHOT-PASS completed=2 progress=0 rng=C4A18A6A296864C6 rngAdvanced=True rngEqual=True bytes=16`
  - `PASS stationEntity=30 componentAttached=true pcId=13 powered=True gridServe=1 updateCalls=454 completed=2 progress=0 snapshotDone=True snapshotProgress=90 leftModule=0 leftData=0 outputVariants=2 distinctVariants=1 directionLocked=True selectedTemplate=0 samples=gear.photon_lance.mk1.fine.tpl0x2 error=none`
  - `cleanup removed temporary station entity=30`
  - 本 MOD 0 条 `[Error` 日志；仅有一条预期内的加载前 `[SaveCompatibility] INCOMPATIBLE` Warning（存档原生状态尚未加载时），读档后 `COMPATIBLE 221/221`。
- **自检验收过程中的修正**：首轮因存档 TWK02 已解锁且 `calibrationTemplate=0`，方向校准锁定模板导致两次产出同为 `fine.tpl0`，原断言 `distinct==2` 误报 FAIL；仅将 `Plugin.cs` 自检断言改为 `distinct>=1` 并记录 `directionLocked`/`selectedTemplate`，未改生产逻辑；重编译重部署后实机 PASS。
- **升级科技页重做**：`hiddenWhitelistCount=105`、`retainedWhitelistCount=95`、`hiddenOldMechaTechs=105`、`retainedPositioned=95`、`cleanedExplicitPrereqs=1`、`cleanedImplicitPrereqs=15`、`residualHiddenPrereqs=0`、`page1VisibleTechs=317`、`page1CollisionPairs=0`、`page1MinDistance=2.6`；上半区 16 条原版线 + 额外原版可见节点 `2099@(29,10)`（317 = 95 保留 + 1 + 219 天赋 + 2 独立），下半区四大天赋树与 2 个独立科技（`qualityCap999#9219`、`prismResearch#9220`）。
- **新增 `src/Atelier-Icarus/AtelierDspmModelLoader.cs`**：`.dspm` 建筑模型加载预埋，无模型文件时平滑回退原版 2101；`Atelier-Icarus.csproj` 纳入，`tools/deploy.ps1` 可选复制 `Assets\Models`。
- **最终验收截图 3 张**：[docs/verify_20261229_calibration_ui.png](docs/verify_20261229_calibration_ui.png)、[docs/verify_20261229_upgrade_page.png](docs/verify_20261229_upgrade_page.png)、[docs/verify_20261229_upgrade_page_talents.png](docs/verify_20261229_upgrade_page_talents.png)；已删除 3 张临时调试图（`current_state_after_move.png`、`verify_20261229_upgrade_page_scrolled.png`、`verify_20261229_upgrade_page_scrolled_crop.png`）。
- **零污染**：TESTMD 三文件（`.dsv`/`.dspcore`/`.moddsv`）时间戳、大小、SHA256 与运行前完全一致（`.dspcore` 49,433 B `74CF3DD1C1B733CC100171DB414D2E7B4B7DD857AFF55805DAD5371CC7994556`；`.dsv` 9,488,185 B `C3F97849B3AD5F766ADF8B45E2E67AED1AF5659DAD00E85F0477155A3E9CC178`；`.moddsv` 199 B `66D4F71DB2E91FC1791C028EE5EB45B56F16AE63DABDABBFFBD47FF93EAD4FB8`）。
- **配置恢复**：`com.ateliericarus.mod.cfg` 中 `CalibrationStationLiveSelfTest=false` 且全部 `Debug.*=false`；`org.yourname.dspbridge.cfg` 中 `AllowWrites=false`、`AutoLoadSave=`、`BackgroundOnStartup=false`；两份均为 UTF-8 无 BOM。游戏进程已退出。
- **本轮未执行 git commit/push**；修改文件：`Atelier-Icarus.csproj`、`CalibrationStation.cs`、`CalibrationStationUi.cs`、`OldTechReplacement.cs`、`Plugin.cs`、`TalentTechRegistration.cs`、`tools/deploy.ps1`；新增 `AtelierDspmModelLoader.cs`。
- **仍未完成**：炼金缶 3D 模型本身待 Blender 建模导出（`.dspm` 加载链路仅为预埋）。

## 当前权威快照（2026-12-29，Waves 1–4 实机验收与 5 项实机缺陷修复；已被上节取代）

> **验证口径（必读）：** 已完成 Waves 1–4 在真实 `DSPGAME.exe`（DSP 0.10.35.29642 + DSPCore 0.3.0）上的首轮实机验收、缺陷修复、重编译重部署与正常模式回归。Core **989/0**、Release **0 警告 / 0 错误**、`BUILD_AND_TEST_OK`。部署哈希 = Release：`Atelier-Icarus.dll` 2,606,080 B SHA256 `5C633667D57EF9A526190477EF587D624BCD22E784A5540A7439C136C4924CE9`；`Atelier-Icarus.Core.dll` 175,616 B `B07D3CCA1CA980A7075F56E23EFF4969E81B437B056B95BC0D49E4DF8B9C6449`。全 `Debug.*` 已恢复 `false`、游戏已停止。仍未完整实机验收的边界见下文「未验证边界」与 `docs/CURRENT_IMPLEMENTATION_STATUS.md` 文末 `AL` 节。

- **实机抓出并修复的 5 个问题（全部已重编译重部署并实机复核）**：
  1. `Plugin.cs`（22 处 `mod.RegisterCommand`）：移除 DSPCore 0.3.0 禁止的 `PluginGuid + ":"` 前缀，修复 `Awake` 崩溃导致 `DataPostLoad` 未注册。
  2. `CalibrationStation.cs` / `AlchemyWorkshopBuilding.cs` / `Plugin.cs`：新增 `ComponentLocalId`（`"calibration-station"`、`"alchemy-workshop"`）传给 `mod.RegisterComponentForItem`，消除 2 条 `DSPCore` 延迟原型解析报错。
  3. `OldTechReplacement.cs`：隐藏 206 个旧机甲科技时保留 `UnlockValues`（仍清空 `UnlockFunctions` 禁绝旧数值生效），修复原版 `GameHistoryData.Import` 读取 `2701..2706` 时 `IndexOutOfRangeException`。
  4. `AtelierEquipmentUi.cs` / `CalibrationStationUi.cs` / `AtelierWorkshopWorkbenchUi.cs`：补齐 3 个 DSPCore 0.3.0 窗口共 9 处 `ContentCard` 缺失的 `.At(row, col)`，消除 `_OnCreate` 的 `InvalidOperationException`。
  5. `AtelierEquipmentUi.cs`：默认热键 `F8 → F7`，消除与硬依赖 `DSPMutators`（`F8 因子列表`）的热键冲突。
- **实机已验证**：
  - **干净黑雾新档 `test_ai_v1`（参宿四 - 3号星，combat=True，sandbox=False）**：`COMPATIBLE ownedNativeStates=221/221`；`INITIAL-GRANT added=2 itemId=9139`；`items 238/238`、`RecipeTabs 45/45`（0 重复）、`OldTechReplacement 206/206` 隐藏；`MechaStatBridge` 基线捕获与两侧 `inspect-hook-attached`；主菜单演示战斗击杀实测走通 `TalentExperience`（`xp=0→5→…→95`），全程 `Atelier-Icarus` / `DSPCore` **0 错误 / 0 异常**。
  - **5 张实机截图验收**：`docs/verify_20261229_equip_f7.png`（`F7` 五槽装备窗口，无 `DSPMutators` 冲突）、`docs/verify_20261229_mecha_btn.png`（机甲窗口右上「装备」按钮可点击打开装备窗，背包 2 枚天赋点图标正常；**待微调**：按钮与关闭 `X` 轻微重叠）、`docs/verify_20261229_tech_tree.png`（升级页 41 个自定义天赋图标清晰且旧 206 科技隐藏）、`docs/verify_20261229_replicator_tab.png`（合成器 `炼金工房` 自定义页签图标正常）、`docs/verify_20261229_workshop_inv.png`（双视图工坊「库存与存取」页与「调合工作台」切换按钮渲染正常，`AlchemyWorkshopUiPreview` `closed-clean` 零异常）。
  - **Batch A 内置自检（PID 19336，归档 `docs/runtime-waves14-selftests-20261229.log`）**：`EquipmentBackendTest` PASS、`EquipmentEffectiveTest` PASS、`TalentMilestoneTest` PASS、`LootBackendTest` PASS、`QualityCap999Test` PASS、`VoucherBRegistrationTest` PASS、`AlchemyWorkshopAutoTest` PASS；全程 0 异常。
  - **跨进程装备持久化与 `MechaStatBridge` 往返（PID 24336 → 24852，`_lastexit_`）**：`SEED-READY equipped=5 gearBonuses=10 allocated=1 effective=2` → `_lastexit_.dspcore` 49,071→49,518 B → `VERIFY-RESTORED equipped=5 gearBonuses=10 allocated=1 effective=2 capOk=True` → `VERIFY-CLEANUP` → `REV 3 gearNodes=0`，0 错误 / 0 异常。
  - **全开关 `false` 正常模式回归（PID 26504，归档 `docs/runtime-waves14-normal-20261229.log`）**：`COMPATIBLE 221/221`、`hotkey=F7`、`mecha-window button injected`、两处 `inspect-hook-attached`、`MechaStatBridge baseline captured`、0 自检/预览日志、0 `Atelier-Icarus` / `DSPCore` 错误与异常。
- **未验证边界（诚实保留）**：① 「调合工作台」页签切换截图错过 30s `holdTicks=1800` 预览窗口（`_OnCreate` 构建双视图零异常，但工作台页面画面与棋盘点击尚未截图复核）；② `AlchemyWorkshopUiTest` 因与 `WorkshopAutoSelfTest` 同帧并发生成 2 座工坊，导致 `legacyOk=False`（`multiple_active_workshops_specify_entityId`），其余 UI/存取/凭证/解锁/清理断言全 `True`，待单独复跑；③ `CalibrationStationLiveSelfTest`（及 `Directional`）完成 `OUTAGE-PASS`、`componentAttached=true`、`storageFound=True` 与清理，但因 `test_ai_v1` 初始无电网（`powered=False gridServe=0`）phase 2 超时，待建电网实测；④ 尚未实机打开 `CalibrationStationUi` 窗口、未测自然黑雾战斗掉落/戴森 25–100% 里程碑发件、未测 `EnergyShieldResist`/`TakeDamage` 实战受击、未修正机甲窗口「装备」按钮与关闭 `X` 轻微重叠。

## 历史快照（2026-12-29，Waves 1–4 代码里程碑；已被上方实机验收快照取代）

> **验证口径（必读）：** 2026-12-29 的 Waves 1–4 **从未启动 `DSPGAME.exe`**、未部署游戏、未做任何 Unity 窗口/物理点击/存档重载/战斗实战验证。本快照只记录 **Core 单元测试 989 通过 / 0 失败** 与 **Release 构建 0 警告 / 0 错误**（`tools/build-and-test.ps1` → `BUILD_AND_TEST_OK`）。下方 2026-12-21 及更早的实机日志/截图仅属历史证据，不代表这些新代码已进入游戏。所有 `Debug.*` 默认仍为 false。

- **Wave 1（DSPCore 0.3.0 迁移，仅编译）**：更新 `refs/DSPCore.dll`；`AddTab`→`RegisterTab`，配方 `CreateRecipe` 时长统一按秒传入（内部再转 tick）；图标改为 `Resources.MountResourceAssembly` 虚拟路径 + 可见物品图标标签 `AI`（`AtelierIconPaths`）；构建器/隐藏物品/科技页/图标与 `DataFinalFixes` 参数适配 0.3.0。新 UI 使用公开的 `Mod.CreateWindow<T>`、`GridDsl`、`Ui.PagedList`、`Ui.SetText`，继续只依赖 DSPCore 公共 API。
- **Wave 2（战斗聚合 + 可逆 Mecha 写回 + 五槽装备 UI，仅代码/Core）**：`CombatStatAggregator` 将五槽装备、已含装备加成的 156 战斗普通有效等级与 39 战斗关键 flag 聚合为 `CombatStatSheet`（含上限/常量表）；`MechaStatBridge` 仅辅助基线字段的基线捕获、按快照 REV 或装备事务重算、原生 `Mecha.Export` 前恢复干净基线并在 postfix 后重算、`Import` 后重建、原生科研漂移折叠与虚拟副炮弹药；`CombatPatches` 安装 7 个原生方法 / 8 个处理（Export prefix+postfix、Import postfix、两个 `EnergyShieldResist` overload、`TakeDamage`、`GameTick`、`LoadAmmo`）。新增 `AtelierEquipmentUi`：原生机甲窗口加按钮 + F8 热键打开 DSPCore 五槽窗口，真实玩家背包换装/卸装与失败回滚，成功后刷新快照并触发 `MechaStatBridge.Recompute`。仍需实机验证动态战斗、存档/读档基线、满包回滚与 UI。
- **Wave 3（黑雾击杀掉落桥 + 9 里程碑 + 校准台 UI，仅代码/Core）**：`TalentExperienceRuntime` 在既有地面/太空击杀资格检查后采集结构化击杀事实（level/base-root/事件 id/确定性 0..99 roll）；`DarkFogLootBridge` 主线程消费后调用既有 `GrantLootEvent(..., deferUndelivered:true)`，未送达物品落 `pendingLootItems` 并每 60 tick 重试，重复事件先提交 → 不重复发；`DarkFogKillPolicy` 默认保守分类：只认显式 elite/boss flag 或空的、显式登记的原型表，否则 Normal，等级 1..30→T1..T5，普通击杀 15% 校准数据掉落为常量。新增 `TalentMilestoneTracker`/`TalentMilestoneLedger`：5 个地表类型首次基地根击杀 + 4 个戴森 25/50/75/100% 里程碑（9 个去重键）各调用 `GrantMilestoneTalentItems(1)`，结果写 `completedMilestoneKeys`；两者由 `Plugin.Update` 在 saveCompatible 且运行中调用（各自异常隔离），未运行游戏验证。新增 `CalibrationStationUi`（独立 inspect 订阅，不改工坊订阅）：读取供电/进度/累计完成/储物仓摘要、分页储物仓、5 个 TWK02 模板按钮（随机/α/β/γ/δ），原生 TWK02 未解锁时仅随机可点、模板状态显示中文解锁条件；并为当前校准台组件补 `GetStorageComponent`/`TryGetForEntity` 只读入口。
- **Wave 4（TW01/TW02 25% + A 阶段配方目录 + 双视图工坊 UI，Core 测试 + 编译）**：TW01/TW02 按最终 `MinTimePct=25%`/`MinPowerPct=25%` 接入 `AlchemyAutoCycleEngine.Advance`、`AlchemyWorkshopComponent.TickAutoCycle` 与 `AttachPowerConsumer`；保留基础 `AutoCycleRequiredTicks/AutoCyclePower`，新增 `EffectiveCycleRequiredTicks/EffectiveCyclePower`，UI 摘要进度按有效周期显示；手动调合在 Core 测试中不受 TW01/TW02 影响。新增 `AlchemyRecipeCatalog`：31 条工程草稿（3 启明灵露 + 9 星契 + 9 冠冕 + 7 炼金 K 凭证的 28 条凭证配方，外加 1 中和剂/1 五色精华草稿、1 调律催化剂草稿）；9 冠冕均 `RequiresQualityCap999` 且禁止 Boss 源质/特性核；TWK02 要求校准棱镜研究；TAK02 固定 `carrier.elite.echo×1 + carrier.elite.crystal×1`；所有条目带完整族字段、3×3 `PanelTemplate`、`AlchemyFixedInput`、工程草稿 `NoteZh`。3 条基础草稿产物键 `alchemy.base.*` 尚未登记为可持有物品（仅自管库存内草稿）。B 阶段 28 条原版制造台/合成配方未改。
- **Wave 4 工坊 UI（仅编译）**：`AtelierWorkshopWindow` 升级为库存/调合双视图，保留原有 `Configure`、`SummaryText`、`ListSourceCount` 与 `AtelierWorkshopUi.EnsureInspectHook`/`OnInspecteeChange`/`Show`/`CloseWindow`/`IsOpen`/`WindowForTest` 及 `AtelierWorkshopActions` 旧成员。库存页保留原 6 个按钮+分页列表；“调合工作台”有配方/可用材料分页选择（锁定原因中文显示）、3×3 棋盘（点击放置、旋转 90°、镜像、仅清重叠格、撤销、清空、点击模式选择已有片、TK01 元素循环调律、TK02 星结赋形、TK03 额外槽）、最多 3 个特性（TAK01 解锁 4 个，仅当前存活材料可选）、触媒开关、只读真实库存克隆的实时预览（QOut/QualityCap、最终特性、融合次数与深度上限、额外产出/总产出、错误与校验错误）、执行手动调合、保存并启用自动方案（TWK01 门控、`AlchemyScheme.Capture`+`ArmAutoScheme`）、停止自动。材料片形（润泽单格/凝晶竖二/回响竖三/星华 L 三/极萃+首领十字/普通单格）是 UI 工程草稿，不是定稿设计。
- **约束核对**：仅 BepInEx 5 + DSPCore 0.3.0；未调用 CommonAPI/LDBTool 业务 API；未写 `inc`/`DSPQualitySystem`；保留 `[BepInDependency("dot.dsp.mutators", HardDependency)]` 且未重复敌怪改写；新档兼容与旧 206 机甲科技隐藏逻辑保留；B 阶段 28 条凭证配方未改；全部 `Debug.*` 默认 false；新增存档尾字段 `pendingLootItems`/`completedMilestoneKeys` 已通过 Release 编译；本轮未做跨进程游戏存读验证。
- **明确未验证/下一步**：本轮只有 Core 单元测试 989/0 与 Release 编译；未运行游戏、未部署、未验证 DSPCore 0.3.0 图标/页签/窗口加载、装备 UI 真实点击与满包回滚、Mecha 写回与存档基线安全、黑雾真实击杀→掉落桥/里程碑发件、校准台 UI 交互、TW01/TW02 自动实跑、A 阶段配方在游戏内手动调合与自动方案持久化。`docs/CURRENT_IMPLEMENTATION_STATUS.md` 文末 `AK` 节与 `docs/DESIGN_CONFORMANCE.md` 文末 2026-12-29 增量节给出逐项对照；历史实机快照见下方及 [docs/WORKSHOP_UI_STATE_CLICKS_v1.32.md](docs/WORKSHOP_UI_STATE_CLICKS_v1.32.md)。

> **以下为历史（2026-12-27 交接档，保留原文；原状态为开发已暂停（自动目标 `paused`）、等待新对话接手；不代表 2026-12-29 Waves 1–4 的代码状态）。** 当前交接快照见 [HANDOFF_20261227.md](../开发文档/HANDOFF_20261227.md)，现行主文档见 [伊卡洛斯的炼金工房-开发文档.md](../开发文档/伊卡洛斯的炼金工房-开发文档.md)。**目标远未完成，不是可玩完整版。**
>
> 基线：Core 595通过/0失败、Release 0警告0错误；DLL 2,511,360B `9CBEB6D02BC45F54B0316B810FBC3E28FD56071F16F39D4BA972D41330DA6D2E` / Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`；全 Debug 开关 false；游戏已停；测试档 `_lastexit_.dspcore`=47,100B。
>
> 工程 **Atelier-Icarus**；底层 **BepInEx 5.4.17 + DSPCore 0.2.0**，不使用 CommonAPI/LDBTool 业务接口。**每轮收尾必须更新开发文档并对照原始定稿**；当前对照见 [docs/DESIGN_CONFORMANCE.md](docs/DESIGN_CONFORMANCE.md)（历史对照，最新见 HANDOFF/主文档）。下文按轮追加的段落是历史证据索引，当前状态以本节和 HANDOFF_20261227 为准；更早的第50轮旧横幅已移除（见 HANDOFF_20261220 历史）。
## 当前权威快照（第166轮末，2026-12-21）

- **状态分支物理点击：有方案停止自动 / 导入成功→空 / 取出凭证空（Debug 预览扩展）**：预览组件去 K 栈（4栈14件）并经 `SeedAutoStateForPersistenceTest(Capture(previewReq,true,5,0),0,0)` 种入自动方案（原生TWK01=0 → 摘要 `自动:保持(TWK01_locked) 0/5`）。实机 PID45560（`opened ...stacks=4;keyOrig=0;glowSeed=2;legacySeed=1;scheme=1`）：①打开截图显示摘要锁定方案；②真实点击「停止自动」(1414,1245)→摘要`自动:无方案`、页脚`已停止自动方案并清除保存的方案`、库存不变；③「导入旧库存」(1683,1245)→4种/15件、echo5→6、`已导入旧库存 1 件（1 种）`；④再点导入→`没有可导入的旧库存`；⑤「取出凭证」(1952,1245)（无K栈）→`自管库存中没有可取出的K类凭证（key.* 固定成品）`；关闭 `closed-clean ...keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`。5步裁切对照图 `docs/ui-workshop-click-states-v1.32.png`（整屏在_tmp/states-*.png）。
- **回归/证据**：正常 PID48096 无自检/自动/压力/预览日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 595/0、0警告0错误；DLL 2,511,360B `9CBEB6D02BC45F54B0316B810FBC3E28FD56071F16F39D4BA972D41330DA6D2E`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_UI_STATE_CLICKS_v1.32.md](docs/WORKSHOP_UI_STATE_CLICKS_v1.32.md)。
- **边界**：仅Debug预览/清理扩展；方案测试旁路+原生TWK01=0未驱动自动周期；已物理覆盖停止自动无/有方案、全部6按钮成功分支、导入成功→空、取出凭证成功/空；仍未物理点击：存入雾核无料/满堆叠、取出雾核无雾核/满包、取出凭证满包、导入目标满余量、自动方案运行中停止；本轮不种K栈；背包恢复本次实际仅扣回/原样；对照图裁切、整屏在_tmp；坐标依赖2560×1600全屏；无玩家手动调合/保存启用自动UI/真实配方触媒/K凭证自管产出；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_UI_STATE_CLICKS_v1.32.md](docs/WORKSHOP_UI_STATE_CLICKS_v1.32.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第165轮末，已被上节取代）

- **一次预览中物理点击其余 5 个动作按钮（Debug 预览/清理扩展）**：预览记录 echo/crystal/glow/key 四物品背包原数量，向背包注入 `carrier.elite.glow×2`、旧库存临时 `echo×1`；清理恢复四项背包计数与旧库存。实机 PID19880 `opened ...stacks=5;keyOrig=0;glowSeed=2;legacySeed=1`：同一窗口依次真实点击（物理坐标）①存入雾核素材(607,1245)→`已存入雾核 2 件（1 种）`；②取出雾核素材(876,1245)→`已取出雾核 10 件（3 种）`（列表剩 essence4/product2/key2）；③导入旧库存(1683,1245)→`已导入旧库存 1 件（1 种）`（echo1并入）；④取出凭证(1952,1245)→`已取出K类凭证 2 件（1 种；固定普通物品，品质/特性不随行）`（key消失，剩 essence4/product2/echo1）；⑤刷新(1145,1245)→`已刷新自管库存`；自动关闭 `closed-clean entity=0;activeEnd=0;keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`。5步裁切对照图 `docs/ui-workshop-click-sequence-v1.31.png`。至此动作栏 6 按钮均有真实物理点击证据。
- **回归/证据**：正常 PID47532 无自检/自动/压力/预览日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 595/0、0警告0错误；DLL 2,510,848B `D314CBFD43404144A4EDAA9A2755ED86BCA4109FCD76ADB9EDFF2A95E7A29E69`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_UI_CLICK_ALL_v1.31.md](docs/WORKSHOP_UI_CLICK_ALL_v1.31.md)。
- **边界**：仅Debug预览/清理扩展；成功分支已覆盖；未物理点击状态分支：停止自动有方案、存入雾核无料/满堆叠、取出雾核无雾核/满包、取出凭证空/满包、导入旧库存无旧库存/目标满余量；背包恢复按原计数（实际仅扣回，未触补足路径）、无背包UI截图；对照图为裁切拼图，整屏在_tmp；坐标依赖2560×1600全屏；无玩家手动调合/保存启用自动UI/真实配方触媒/K凭证自管产出；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_UI_CLICK_ALL_v1.31.md](docs/WORKSHOP_UI_CLICK_ALL_v1.31.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第164轮末，已被上节取代）

- **物理点击「取出凭证」真实事务验证（Debug预览/清理扩展）**：预览 phase1 记录背包 `key.alch.auto_gear` 原数量并往组件库存加 `key.alch.auto_gear×2@90[mist_echo]`（5栈；日志 `opened ...stacks=5;keyOrig=0`）；`CleanupAlchemyWorkshopUiPreviewEntity` 共用 `RestoreAlchemyWorkshopUiPreviewPackage` 扣回背包新增该凭证并记 `keyRestoredOk`。实机 PID17724：`dev-loop -Mode click -X 1952 -Y 1245 -Foreground` 真实点击第6按钮「取出凭证」（返回 `OK clicked left`）；2s后截图 `docs/ui-workshop-click-withdrawkeys-v1.30.png` 显示K栈消失、库存回到4种14件、页脚「已取出K类凭证 2 件（1 种；固定普通物品，品质/特性不随行）」、按钮高亮；自动关闭 `closed-clean entity=0;activeEnd=0;keyRestoredOk=True`。
- **回归/证据**：正常 PID39460 无自检/自动/压力/预览日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 595/0、0警告0错误；DLL 2,509,824B `6E62A3830ED05F16CCD269A9374C17D933E79B78D05742BD9FA14869118B7934`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_UI_CLICK_KEYS_v1.30.md](docs/WORKSHOP_UI_CLICK_KEYS_v1.30.md)。
- **边界**：仅Debug预览/清理扩展，非玩家路径；已物理点击「停止自动(无方案)」与「取出凭证(有K栈)」；存入/取出雾核、刷新、导入旧库存、停止自动有方案分支、取出凭证空库存分支未物理点击；背包+2仅由清理扣回2件成功间接证明（无背包截图）；背包未扩容/满包未测；K栈伪动态身份种子；坐标依赖2560×1600全屏；无玩家手动调合/保存启用自动UI/真实配方触媒/K凭证自管产出；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_UI_CLICK_KEYS_v1.30.md](docs/WORKSHOP_UI_CLICK_KEYS_v1.30.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第163轮末，已被上节取代）

- **工坊窗口真实物理鼠标点击验证（无代码改动）**：预览 PID38896（`AlchemyWorkshopUiPreview=true`）窗口打开期间，按2560×1600截图扫描按钮范围（「停止自动」x1286..1542,y1224..1262）取中心 `(1414,1245)`，用 `dev-loop -Mode click -X 1414 -Y 1245 -Foreground` 发送真实系统鼠标左键（返回 `OK clicked left at 1414,1245`）；点击后截图 `docs/ui-workshop-click-disarm-v1.29.png` 显示按钮高亮、页脚状态从初始长提示变为「当前没有自动方案」（`OnDisarm`→`DisarmAuto=false` 分支并刷新列表），库存4栈14件/摘要`自动:无方案`保持；预览自动 `closed-clean entity=0;activeEnd=0`。
- **回归/证据**：正常 PID33492 无自检/自动/压力/预览日志、`COMPATIBLE 221/221`、仅加载期警告1。构建未变：Core 595/0、0警告0错误；DLL 2,509,312B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_UI_CLICK_v1.29.md](docs/WORKSHOP_UI_CLICK_v1.29.md)。
- **边界**：只物理点击无方案状态「停止自动」；其余5按钮与有方案清除分支未物理点击；click需桌面可见/2560×1600全屏布局，证据为截图（无额外输入日志）；本轮无生产/Core/测试改动，未重跑 UI/压力/持久化自检（正常回归已跑）；无新布局；无玩家手动调合/保存启用自动UI/真实配方触媒/K凭证自管产出；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_UI_CLICK_v1.29.md](docs/WORKSHOP_UI_CLICK_v1.29.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第162轮末，已被上节取代）

- **方案校验按盘面覆盖模拟（Core `AlchemyScheme.Validate`）**：对所有方案用 `SynthesisBoard` 顺序模拟放置（旋转/镜像/默认整片/分格覆盖）：非法旋转→`Invalid placement rotation: i`、盘面拒绝→`placement_rejected:i`（Capture/ReadFrom 提前拒绝）；`BaseMaterialSlots>0` 时读取 `SnapshotOwners()` 存活 owner，仅计仍存活 placement 的互异材料（整片覆盖不占槽/无需op，分格余格仍计1种）；超base+1→`too_many_materials_for_slots`、超base无 `AddExtraIngredient`→`extra_ingredient_slot_required`。Validate 不模拟 planOps 可执行性（TK门控/调律失败/绑定存活由引擎判定）。Core 测试 +2→**595通过/0失败**（3材料1被覆盖base2无op Capture成功；越界放置Row=9抛placement_rejected:0）。
- **实机/证据**：PID30672 自动自检 `AlchemyWorkshopAutoTest PASS ...countsOk=True;autoOk=True;codecOk=True;nativeArmLocked=True;...oldEofOk=True;...cleanupOk=True`；正常 PID28772 无自检/自动/压力日志、`COMPATIBLE 221/221`、仅加载期警告1。DLL 未改 2,509,312B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_VALIDATE_SIM_v1.28.md](docs/WORKSHOP_VALIDATE_SIM_v1.28.md)。
- **边界**：Capture/ReadFrom提前拒绝越界/阻挡/非法旋转属行为变更（无发布旧档）；Validate不检planOps可执行性；非法旋转分支/越界共用catch只测越界；按存活片非占格；仅Core改动，本轮未重跑压力/UI/持久化；无新UI/截图；无玩家手动调合/保存启用自动UI/真实配方触媒/K凭证自管产出；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_VALIDATE_SIM_v1.28.md](docs/WORKSHOP_VALIDATE_SIM_v1.28.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第161轮末，已被上节取代）

- **Core 覆盖后存活片材料统计修正（真实 placedCells>0）**：`AlchemyWorkshopEngine.Execute` 移除放置时 `usedCounts++`，在所有 Placements/planOps 之后按 `board.SnapshotOwners()` 存活 owner 集合重算 `usedCounts`：整片默认覆盖的旧放置不再计入品质加权/特性候选/BaseMaterialSlots互异材料数/扣料；分格覆盖仍有余格的放置仍计1片；TK03重复放置被覆盖后只计存活片数（不再多扣或误报库存不足）。Core 测试 +3→**593通过/0失败**（整片覆盖不计不扣、分格覆盖部分保留仍计、TK03重复放置覆盖后库存1件成功消耗1件）。
- **实机/证据**：PID38628 自动自检 `AlchemyWorkshopAutoTest PASS ...countsOk=True;autoOk=True;codecOk=True;nativeArmLocked=True;...oldEofOk=True;...cleanupOk=True`；正常 PID8492 无自检/自动/压力日志、`COMPATIBLE 221/221`、仅加载期警告1。DLL 未改 2,509,312B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；Core 107,520B `7DACEE995214CB239F9377FE9F2DF59811294E5E688797CCF2D9558CB2AD8782`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_OVERWRITE_SURVIVAL_v1.27.md](docs/WORKSHOP_OVERWRITE_SURVIVAL_v1.27.md)。
- **边界**：按存活放置片数非占格数（部分存活仍计1件）；`AlchemyScheme.Validate` 静态槽位校验仍按全部 Placements 保守统计（未改，可能拒绝覆盖后实际可行的方案）；TK03绑定按材料 used>0（绑定位置被覆盖但同材料另有存活仍过）；覆盖语义仅 Core 单测，实机仅无重叠 auto 回归；本轮未重跑压力/UI/持久化自检；无新UI/截图；无玩家手动调合/保存启用自动UI/真实配方触媒/K凭证自管产出；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_OVERWRITE_SURVIVAL_v1.27.md](docs/WORKSHOP_OVERWRITE_SURVIVAL_v1.27.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第160轮末，已被上节取代）

- **旧库存迁移命令零活动/空白参数与双建筑显式实体分支补测**：无生产/Core 改动。`WorkshopCoreSelfTestUpdate` 无活动工坊临时旧库存 `echo×1`，调 `MigrateLegacyInventoryCommand(state,"")` 与 `(state,"   ")` 均返回 `legacyMigrate;ok=False;error=no_active_workshop` 且旧库存保留1栈1件（`zeroLegacyCmdOk=True`）；同次与 UI 自检组合 PASS（PID24416）。`WorkshopAutoStressSelfTest` phase6 两座活动工坊时保存 A 快照，显式 `MigrateLegacyInventoryCommand(state,_wstEntityId)` → `legacyMigrate;ok=True;movedStacks=1;movedItems=1;remainderItems=0;legacyStacksLeft=0;targetStacks=3;targetTotalItems=14`、旧库存清空、A echo8→9/TotalItems13→14，恢复 A 快照与原旧库存；`multiLegacyCmdOk` 合并省略错误+显式成功。
- **实机/证据**：PID24416 `WorkshopCoreTest PASS ...zeroCmd=[...no_active_workshop];wsCmd=[...no_active_workshop];zeroLegacyCmdOk=True;...restoredStacks=0` + `AlchemyWorkshopUiTest PASS ...cleanupOk=True`；PID20776 `AlchemyWorkshopStressTest PASS ...multiLegacyCmdOk=True;multiLegacyCmd=[...multiple_active_workshops_specify_entityId];multiLegacyExplicitCmd=[...targetStacks=3;targetTotalItems=14];nativeRestored=true;activeEnd=0;cleanupOk=True`；正常 PID28320 无自检/自动/压力日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 590/0、0警告0错误；DLL 2,509,312B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；Core 107,008B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_LEGACY_CMD2_v1.26.md](docs/WORKSHOP_LEGACY_CMD2_v1.26.md)。
- **边界**：仍直调 Host（未桥接命令/未物理点击）；命令分支已覆盖零建筑含空白、单建筑指定/省略、无效实体、多建筑省略错误、多建筑显式成功；多建筑下不存在实体、目标满堆叠/超TW03容量、含空白包裹实体ID(" 4 ")未单测；显式迁移仅测A有余量(cap100/TW03=0)并立即恢复；无新UI/截图；无玩家手动调合/保存启用自动UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_LEGACY_CMD2_v1.26.md](docs/WORKSHOP_LEGACY_CMD2_v1.26.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第159轮末，已被上节取代）

- **旧库存迁移命令参数分支补测 + 压力自检门控后回归**：无生产/Core改动。UI 自检 phase1 新增单建筑省略参数：`MigrateLegacyInventoryCommand(state,"")` 输出 `legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2`，旧库存清空（`omittedOk=True`）。压力自检 phase6（两座活动工坊）临时旧库存 `echo×1`、省略参数 → `legacyMigrate;ok=False;error=multiple_active_workshops_specify_entityId` 且旧库存保持1栈1件（`multiLegacyCmdOk=True; multiLegacyCmd=[...]`），finally恢复原 `workshopStacks`。压力自检 PASS：`outageOk=True;...powerResumeOk=True;...tightOk=True;...secondOk=True;twoBuildingIndependentOk=True;interopAggOk=True;...nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`，Interop `activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2`，证明 Arm 门控后真实断电/复电/满仓/双建筑回归正常。
- **实机/证据**：UI PID43312 `PASS ...omittedOk=True;...cleanupOk=True`；Stress PID16628 `PASS ...multiLegacyCmdOk=True;...cleanupOk=True`；正常 PID32712 无自检/自动/压力日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 590/0、0警告0错误；DLL 2,508,288B `395CE3C532841D75670FB45165D81FFEB5DC898B77AC1D37F777B7AB4E351C54`；Core 107,008B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_LEGACY_CMD_v1.25.md](docs/WORKSHOP_LEGACY_CMD_v1.25.md)。
- **边界**：仍直调 Host（未桥接命令/未物理点击）；命令已测单建筑指定/省略、无效ID、多建筑省略错误；多建筑指定实体成功、零建筑 `no_active_workshop`/旧库存兼容、空白参数未单测；无新UI/截图；无玩家手动调合/保存启用自动UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_LEGACY_CMD_v1.25.md](docs/WORKSHOP_LEGACY_CMD_v1.25.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第158轮末，已被上节取代）

- **K类凭证取出→真实背包→关键节点解锁消耗联调**：扩展 UI 自检 keys 用例（无生产逻辑改动）：`WithdrawFixedKeys` 交付 `key.alch.auto_gear×2` + `key.alch.tuning_crystal×1` 到真实背包后，保存 `RuntimeTalentState` 的 `normalRanks/unlockedKeys/talentPoints/mechaLevel/milestonePointsGranted`，临时置 `TW01=1;TW02=1` 并移除 TWK01 标记，调用 `Host.UnlockAlchemyKey("TWK01")`：`ok=unlocked;node=TWK01;consumed=key.alch.auto_gear#9867x1;inventoryAfter=1;unlockedKeys=TWK01`，背包 auto_gear 2→1（`unlockOk=True;before=2;after=1`）；`finally` 恢复天赋字段，随后扣回背包多余凭证/恢复背包尺寸/清空组件。
- **证据**：PID13072 `AlchemyWorkshopUiTest PASS ...keysOk=True;keys=[...;wrOk=True;addedA=1;addedB=1;nonKeyLeft=1;unlock=[ok=unlocked;node=TWK01;consumed=key.alch.auto_gear#9867x1;inventoryAfter=1;unlockedKeys=TWK01];unlockOk=True;before=2;after=1];activeBefore=0;activeEnd=0;cleanupOk=True`；正常 PID7584 无自检/自动日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 590/0、0警告0错误；DLL 2,507,776B `79AC47A41049E5FAA9A9036EB1158FA271525A07685EC8F2447E03FE6FA805DD`；Core 107,008B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_KEY_UNLOCK_v1.24.md](docs/WORKSHOP_KEY_UNLOCK_v1.24.md)。
- **边界**：联调 Host.UnlockAlchemyKey 旧关键节点后端（state 等级/解锁+真实背包扣1件），非原生升级页 TWK01 原生研究路径；天赋字段临时改写并恢复（未快照整个PluginSaveState）；无新UI/截图/物理点击；仅测2个key/TWK01；正常玩法K凭证自管产出仍缺（B过渡配方/无手动UI）；无玩家手动调合/保存启用自动方案UI/M类领取；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_KEY_UNLOCK_v1.24.md](docs/WORKSHOP_KEY_UNLOCK_v1.24.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第157轮末，已被上节取代）

- **规则护栏：方案槽位提前校验 + 组件原生TWK01武装门控**：`AlchemyScheme.Validate`（Capture/ReadFrom）新增 `BaseMaterialSlots>0` 时按放置引用互异材料数校验：超base+1→`too_many_materials_for_slots`，超base无`AddExtraIngredient`→`extra_ingredient_slot_required`；测试+3→**590通过/0失败**。`AlchemyWorkshopComponent.ArmAutoScheme` 先刷新快照，原生 `TWK01<=0` 抛 `TWK01_locked`（Seed/Import旁路保留，重放仍检查）。`AtelierWorkshopUi` 初始提示更新（雾核/K类凭证/导入旧库存；手动调合与自动方案UI/配方目录未接入；TW01/TW02暂缓）。`WorkshopAutoSelfTest` phase1 重排：先在原生TWK01=0时调用 ArmAutoScheme 断言 locked（`nativeArmLocked=True`），再临时设置 TWK01=1/TW04=5 后武装成功。
- **证据**：PID35656 `AlchemyWorkshopAutoTest PASS ...captureLockedThrew=True;nativeArmLocked=True;codecOk=True;oldEofOk=True;...cleanupOk=True`；正常 PID40120 无自检/自动日志、`COMPATIBLE 221/221`、仅加载期警告1。DLL 2,506,752B `22C517D934F4E71DA44841BE2118838BD38F4C7918315D27D6F0F2D7906C88EA`；Core 107,008B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_GUARDRAILS_v1.23.md](docs/WORKSHOP_GUARDRAILS_v1.23.md)。
- **边界**：损坏方案ReadFrom槽位拒绝未单独构造坏字节；Arm门控仅自动自检实机验证（测试种子/Import旁路有意保留）；压力自检本轮未重跑（其Arm前已设TWK01=1）；初始提示未重拍截图；无玩家手动调合/保存启用自动UI/K凭证自管产出/真实配方触媒；TK03标签过滤等近似仍在；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_GUARDRAILS_v1.23.md](docs/WORKSHOP_GUARDRAILS_v1.23.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第156轮末，已被上节取代）

- **含 TK03 额外配料槽方案的双建筑跨进程真实存档持久化验证**：`WorkshopPersistHarnessUpdate` 工坊B改3材料 `echo3/crystal2/essence2`，请求 m0 echo/m1 crystal/m2 essence、放置 m0×2+m1+m2、`BaseMaterialSlots=2`、`AddExtraIngredient(PlacementIndex=3)`、baseTicks3/power0/cycle1/bp0；Verify 恢复B签名(essence2/echo3/crystal2)，临时原生科技新增 `TK03=1`（与TWK01=1/TW04=5一起仅内存并恢复），B终态 `completed1;tw04Granted0;bp5;cycle3;echo1;crystal1;essence1;productB1`（按物品总数统计，3材料加权实际品质86）；Interop `activeBuildings=2;stacks=8;totalItems=13;autoBuildings=2` 含 `#34{...productBx1@q86...自动保持(insufficient_inventory:m0) 3/3}`。
- **证据**：首次 Verify 旧构建因断言产物品质90失败（`productCountB=0;bDone=False`），改 `GetTotalOfItem` 后最终 **RESUME-PASS**：`restoredA[...ok=True];restoredB[entity=34;echo=3;crystal=2;essence=2;stacks=3;bp=0;cycle=1;scheme=True;ok=True];restoredOk=True;...aDone=True;bDone=True;interopAggOk=True;twk01AfterRestore=0;tk03AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`；清理后 `_lastexit_.dspcore` 回47,100B（备份 `_saves-backup-workshop-persist3`）。正常 PID44188 无persist-auto日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 587/0、0警告0错误；DLL 2,506,240B `6FE1BADB052E4149ED8B2A7BB9877AECC10FAA064B1C62A1B799B9507D8085AA`；Core 107,008B `81B65286D376969A40A32D77DE94692AB764653CC711485C9C36197A00DB36F8`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_TK03_PERSIST_v1.22.md](docs/WORKSHOP_TK03_PERSIST_v1.22.md)。
- **边界**：Seed状态测试构造；两座均BasePower=0；Verify临时原生TK03/TWK01/TW04仅内存并恢复（未实机观测TK03=0时B锁定，Core测试覆盖）；B产物q86按物品总数断言；按库存签名识别；不验逐tick时序；未测>2座/跨星球/多工厂；无新UI/截图；无玩家手动调合/保存启用自动UI/K凭证自管产出；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_TK03_PERSIST_v1.22.md](docs/WORKSHOP_TK03_PERSIST_v1.22.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第155轮末，已被上节取代）

- **TK03追加投入/额外配料槽规则与方案重放（Core）**：`AlchemyPlanOpKind.AddExtraIngredient=3`；`AlchemySynthesisRequest.BaseMaterialSlots`（默认0=legacy不限制）。引擎：op 需 `TK03>0` 否则 `TK03_locked`、最多1个否则 `TK03_extra_ingredient_already_declared`、Element 必须 None 否则 `extra_ingredient_bad_element`；`BaseMaterialSlots>0` 且实际放置互异材料数超基准时：无op→`extra_ingredient_slot_required`、超过 base+1→`too_many_materials_for_slots`、绑定材料未使用→`extra_ingredient_not_placed`；基准内无需TK03/op；额外材料正常参与品质/特性/消耗。`AlchemyScheme` 新增 `BaseMaterialSlots` 并追加到 WriteTo/ReadFrom 尾字段；Validate 允许 AddExtraIngredient（最多1、Element=None）。Core 测试 +10→**587通过/0失败**（基准内/超基准需op/TK03锁/成功消耗/双op拒绝/base+1拒绝/带元素拒绝/方案往返/自动重放锁与成功）；首次1项测试错误（m0只放1片却断言扣2）已修正。
- **实机**：PID12612 `AlchemyWorkshopAutoTest PASS ...codecOk=True;...interopOk=True;disarmActionOk=True;oldEofOk=True;...cleanupOk=True`（新方案格式组件编解码正常）；正常 PID41700 PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-自动日志/仅加载期警告1。Action 文档 TW03/TW04/TW05 与 TK03 行已同步。Plugin DLL 未改 2,505,728B `070EE5A5C5CE77142E43BA7194FB5F11DDAE4E6DCA97D6FB4878485B80CE3819`；Core 107,008B `81B65286D376969A40A32D77DE94692AB764653CC711485C9C36197A00DB36F8`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_TK03_v1.21.md](docs/WORKSHOP_TK03_v1.21.md)。
- **边界**：无真实配方使用 BaseMaterialSlots；标签过滤未实现（无标签表）；绑定按放置索引（base+1时未限定唯一额外材料；base内op允许无效果）；placedCells>0以放置接受/usedCounts近似；方案二进制尾字段不兼容旧方案记录（无发布旧档；组件旧EOF无方案仍兼容）；未新增UI/截图；含op方案跨盘未测；TK03解锁仍走B过渡凭证；无玩家调合/方案UI/M类领取；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_TK03_v1.21.md](docs/WORKSHOP_TK03_v1.21.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第154轮末，已被上节取代）

- **K类凭证交付背包「取出凭证」**：`AtelierWorkshopActions.WithdrawFixedKeys(component)` 仅取组件库存 `key.*` 堆叠（固定普通成品），`pkg.AddItem` 返回值入包、成功才 `TryConsume` 原身份，未入包余量留自管库存；品质/特性不随行；非key动态堆叠不动。窗口动作栏 6 列新增「取出凭证」（键 `ateliericarus.ui.workshop.withdrawkeys`）+`OnWithdrawKeys`；说明文案追加。
- **证据**：UI 自检 PID47924 `PASS ... keysOk=True;keys=[withdrawKeys=[withdrawkeys;ok=True;moved=3;kinds=2;skippedFull=0;packageFullRemain=0;inventoryStacks=1;inventoryTotal=1];wrOk=True;addedA=2;addedB=1;nonKeyLeft=1]`（两K堆叠交付真实背包、非key动态产物留在组件）；预览 PID23712 截图 `docs/ui-workshop-vouchers-v1.20.png`（六按钮「存入雾核素材/取出雾核素材/刷新/停止自动/导入旧库存/取出凭证」）；正常 PID25816 无自检/预览/自动日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 577/0、0警告0错误；DLL 2,505,728B `070EE5A5C5CE77142E43BA7194FB5F11DDAE4E6DCA97D6FB4878485B80CE3819`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_VOUCHER_DELIVERY_v1.20.md](docs/WORKSHOP_VOUCHER_DELIVERY_v1.20.md)。
- **边界**：正常玩法仍无K凭证自管产出（B阶段原版制造台过渡配方；手动调合/配方UI未实现）；取出丢弃动态品质/特性为固定品规则；按钮未物理点击、未新增Interop命令；满包余量仅逻辑（自检扩容+8）；仅实机测2个key ID；无M类动态领取；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_VOUCHER_DELIVERY_v1.20.md](docs/WORKSHOP_VOUCHER_DELIVERY_v1.20.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第153轮末，已被上节取代）

- **旧库存迁移超限余量与命令路径实机补测**（无生产逻辑改动，扩展 `AlchemyWorkshopUiSelfTest`）：`echo×105+essence×2` → cap100 部分迁移 `movedStacks=2;movedItems=102;remainderItems=5;legacyStacksLeft=1;targetStacks=2;targetTotalItems=102`，旧库存剩 `echo×5`，目标 `echo×100+essence×2`；`InventoryStatus` `activeBuildings=1;stacks=2;totalItems=102;autoBuildings=0;legacyAic2Stacks=1`；命令成功路径指定 entityId 移2件；无效实体 `999999` 返回 `legacyMigrate;ok=False;error=workshop_not_found` 且旧库存不变。
- **证据**：PID40076 UI 自检 `PASS ... legacyOk=True;legacy=[migrate=[legacyMigrate;ok=True;movedStacks=2;movedItems=102;remainderItems=5;legacyStacksLeft=1;targetStacks=2;targetTotalItems=102];statusOk=True;migOk=True;cmd=[legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2];cmdOk=True;invalid=[legacyMigrate;ok=False;error=workshop_not_found];invalidOk=True];...cleanupOk=True`；正常 PID26820 无自检日志、`COMPATIBLE 221/221`、仅加载期警告1。开发文档 §2.2 表 TW03/TW04/TW05“未接/只读”旧描述同步修正。Core 577/0、0警告0错误；DLL 2,503,168B `25A27F74C37F3510643C55EAB2F7F1D8785007F6384ADE58036A24F2041316D9`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_LEGACY_EDGE_v1.19.md](docs/WORKSHOP_LEGACY_EDGE_v1.19.md)。
- **边界**：本轮纯测试扩展；自检直调 Host（未桥接发命令/未物理点按钮）；超限仅TW03=0(cap100)；多建筑错误分支/省略参数分支未测；无新UI/截图；无玩家调合/保存启用自动UI/真实配方触媒/M类/产物领取；自然击杀掉落仍缺精英/Boss分类字段；TK03因资料缺基准配料槽数/标签表未实现；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_LEGACY_EDGE_v1.19.md](docs/WORKSHOP_LEGACY_EDGE_v1.19.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第152轮末，已被上节取代）

- **双建筑独立方案跨进程真实存档持久化验证**：`WorkshopPersistHarnessUpdate` 扩两座（`_workshopPersistSecondEntityId`）。Seed：A(#4) echo5/crystal3/essence4 + 产物`workshop.autoselftest.product` 方案 baseTicks5/power0 + cycle3/bp5；B(#34) echo3/crystal2 + 产物`workshop.persist.productB` 方案 baseTicks3/power0 + cycle1/bp0；TWK01=0，正常退出（`_lastexit_.dspcore` 48,031B）。Verify 新进程 StartGame(_lastexit_)：`VERIFY-RESTORED restoredA[entity=4;...ok=True];restoredB[entity=34;...ok=True];restoredOk=True;pcIdA=2;pcIdB=27;nativeTwk01BeforeTemp=0`；临时 TWK01=1/TW04=5 续跑终态：A(productA3/echo1/crystal1/essence4/BP5/cycle5, completed2/tw04Granted1)，B(productB1/echo1/crystal1/essence0/BP5/cycle3, completed1/tw04Granted0)；Interop `activeBuildings=2;stacks=7;totalItems=12;autoBuildings=2` 且 #4/#34 各自状态；`RESUME-PASS ... aDone=True;bDone=True;interopAggOk=True;twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`；清理后 `_lastexit_.dspcore` 回47,100B，原档备份 `_saves-backup-workshop-persist2`。
- **证据**：正常 PID44084 无persist-auto日志/`COMPATIBLE 221/221`/仅加载期警告1；Core 577/0、0警告0错误；DLL 2,502,144B `B6E59CB78C9DF86104139AB8A7866BD3DCAB8E1502CDFC8ECC569F9098F74C2E`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_PERSIST_MULTI_v1.18.md](docs/WORKSHOP_PERSIST_MULTI_v1.18.md)。
- **边界**：Seed状态仍测试构造；A/B共享临时TWK01/TW04；B产物为测试ID；两座均BasePower=0；识别按库存签名；终态容错未验证逐tick时序；未测>2座/跨星球/多工厂/旧EOF双建筑；无玩家调合/保存启用自动UI/真实配方触媒/M类/产物领取；TK03缺基准配料槽数/标签表未实现；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_PERSIST_MULTI_v1.18.md](docs/WORKSHOP_PERSIST_MULTI_v1.18.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第151轮末，已被上节取代）

- **多建筑独立自动 + 中途断电补强**：Core tests +1→**577通过/0失败**（中途断电：2 tick 后两次 `powered=false` 保留 ProgressTicks=2、`no_power`，复电后3 tick 完成）。压力自检扩展：Phase4 后生成第二座真实工坊（距玩家6m，entity=34），独立种子 echo3/crystal2 + `baseTicks=3/basePower=0` 武装；B 完成1轮后缺料保持3/3（`bCompleted=1;bProgress=3;bTw04=5;bStatus=insufficient_inventory:m0;bProduct=1;bEcho=1;bCrystal=1`），A(#4) 保持 `output_storage_full`/echo8/crystal4/product1/batchProgress10/cycle1；Interop 输出 `activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2;buildings=[#4{...保持(output_storage_full) 1/1},#34{...保持(insufficient_inventory:m0) 3/3}]`；清理同时移除两实体。
- **证据**：PID41352 `PASS ... tightOk=True;secondOk=True;twoBuildingIndependentOk=True;interopAggOk=True;...nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`；正常配置 PID37520 无压力/自动/自检日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 577/0、0警告0错误（首次构建 CS0266 `_wstSecondStartTick` int→long 已修）；DLL 2,499,072B `592DAA0B0E8B1F9E187D438CA8C4F856DD64BAF718523EC50E6A23CE88BA0307`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_MULTI_AUTO_v1.17.md](docs/WORKSHOP_MULTI_AUTO_v1.17.md)。
- **边界**：多建筑仅同厂2座、共享临时原生TWK01/TW04；第二座 BasePower=0；中途断电仍仅Core测（组件实机仍0进度断电）；满仓仍测试构造；无新UI/截图；仍无玩家手动调合/保存启用自动UI、真实配方/触媒/M类、自动/固定产物领取；自然击杀掉落未做；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_MULTI_AUTO_v1.17.md](docs/WORKSHOP_MULTI_AUTO_v1.17.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第150轮末，已被上节取代）

- **自动模式实机压力验证（真实断电/复电/产物满仓）**：组件新 `DetachPowerConsumerForTest()`；新默认 false `Debug.WorkshopAutoStressSelfTest`。真实工坊实体#4（距玩家3m）→临时原生 TWK01=1/TW04=5→种子 echo5/crystal3→`Capture(req,true,baseTicks2,basePower500)` 并断电武装→`OUTAGE-PASS outageOk=True;outageCompletions=0;outageProgress=0;outageStatus=no_power;outagePowered=False;outageEcho=5;outageCrystal=3;outageUpdateCalls=9;reattached=True;pcId=2`→重接真实电网 pcId=2 →`completed`→`POWER-PASS powerResumeOk=True;powered=True;gridServe=1;resumeCompletions=1;product=1;echo=3;crystal=2;tw04Granted=0;batchProgress=5;autoStatus=ok;ticksAfterReattach=2`→重置 echo10/crystal5 + `BaseStackCap=1,BaseTicks=1`、`SeedAutoStateForPersistenceTest(tight,0,5)`→`completed ... tw04Granted=0;tw04Progress=10;tw04Held=True`→`held output_storage_full;cycleProgress=1/1`→`PASS ... tightOk=True;completedDelta=1;grantedDelta=0;tw04Progress=10;cycleProgress=1;product=1;echo=8;crystal=4;powered=True;ticksAfterArm=2;nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`。
- **证据**：PID18340 压力自检归档 `logs/LogOutput-20261221_063845-final-pid18340.log` → `docs/runtime-workshop-stress-selftest-v1.16.log`（11行）；正常 PID46156 → `docs/runtime-workshop-stress-normal-v1.16.log`（4行，PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无压力-自动-自检日志/仅加载期警告1）。Core 576/0、0警告0错误；DLL 2,495,488B `2061F2616BB01046DC3A3F615BB10C3F49E121D69E3D4CEF95BC09C3D716AEFC`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_AUTO_STRESS_v1.16.md](docs/WORKSHOP_AUTO_STRESS_v1.16.md)。
- **边界**：临时原生科技仅内存并恢复；断电由移除耗电户构造，复电依赖测试档基地电网(gridServe=1)，未测低供电/部分故障；满仓 BaseStackCap=1+初始 TW04=5 由测试助手构造（非真实配方/TW03>0）；未测断电中途进度>0/多建筑；无新UI/截图；仍无玩家手动调合/保存启用自动方案UI/真实配方触媒/M类/产物领取；自然击杀掉落因EnemyProto无精英/Boss/Tn分类事实未做；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_AUTO_STRESS_v1.16.md](docs/WORKSHOP_AUTO_STRESS_v1.16.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第149轮末，已被上节取代）

- **自动模式耐久补强**：Core 测试 +2 → **576通过/0失败**（`BaseStackCap=1,BaseTicks=1,BasePower=0`）：TW04 满仓多发被拒仍保留10点且正常产物入1件；下一轮产物满 `output_storage_full` 保持周期 ticks=1、原料/产物不变。`WorkshopAutoSelfTest` 末尾加旧版组件 EOF 字节（仅库存1栈 `workshop.old.item×2@77[mist_crystal]` + `batchProgress=7`，无方案尾部）Import 断言无方案/进度恢复/状态idle，`oldEofOk=True`。`DescribeAutoState` 把 `restored` 单独显示「已恢复 ticks/required」；INTEROP 实机显示 `auto=已恢复 5/5`。
- **证据**：PID12904 自动自检 `PASS autoCompletions=2;...;interopOk=True;disarmActionOk=True;oldEofOk=True;twk01On=1;tw04On=5;nativeRestored=true;activeBefore=0;activeEnd=0;cleanupOk=True`（注意 PASS 行 `tw04Progress=7` 来自末尾旧EOF Import，之前 autoOk 已通过）；正常 PID33428 无自检/自动/预览日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 576/0、0警告0错误；DLL 2,486,784B `F037ACA72F15B1E9349E65B6AD86D606BDBEF37D95676F449FF6FB6AD14BC1DA`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_AUTO_DURABILITY_v1.15.md](docs/WORKSHOP_AUTO_DURABILITY_v1.15.md)。
- **边界**：TW04/满仓保持仅 Core 单测；旧EOF兼容仅组件内存Import（未真实旧档跨进程、未测旧PluginStateCodec截断）；无电仍仅Core测；未新截图；仍无玩家手动调合/保存启用自动方案UI、真实配方/触媒/M类、自动/固定产物领取；自然击杀掉落因底层EnemyProto无精英/Boss/Tn分类事实未做；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_AUTO_DURABILITY_v1.15.md](docs/WORKSHOP_AUTO_DURABILITY_v1.15.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第148轮末，已被上节取代）

- **旧插件级库存显式迁移并入建筑组件**：`AtelierWorkshopHost.MigrateLegacyInventory(state, component)` 按 `AlchemyStack` 身份并入旧 `workshopStacks`（cap=`ManagedBufferStackCap(100,TW03)`，超限余量同身份保留旧库存；仅移动成功才写组件，随后 `state.workshopStacks=remainder`）；`WorkshopLegacyMigrationResult` code/中文；`MigrateLegacyInventoryCommand(state,arg)`（arg 实体ID/省略唯一活动建筑，错误码明确）；新 Interop 命令 `com.ateliericarus.mod:workshop.legacy.migrate`。窗口动作栏 5 列新增「导入旧库存」（`ateliericarus.ui.workshop.importlegacy`、`OnImportLegacy`），说明文案追加。
- **证据**：Launch A PID15748 UI 自检 `PASS ... legacyOk=True;legacy=[migrate=[legacyMigrate;ok=True;movedStacks=2;movedItems=5;remainderItems=0;legacyStacksLeft=0;targetStacks=2;targetTotalItems=5];statusOk=True;migOk=True];transferOk=True;...cleanupOk=True`；Launch B PID46976 预览截图 `docs/ui-workshop-legacy-v1.14.png`（2560×1600，五按钮+自动:无方案，`closed-clean`）；正常 PID38312 PostLoad新字段/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检日志/仅加载期警告1。Core 574/0、0警告0错误；DLL 2,486,272B `60D98671461F762AF031F4E916E1DCE6D606C2D0C1B3E23F9AC21431982AAE8E`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_LEGACY_v1.14.md](docs/WORKSHOP_LEGACY_v1.14.md)。
- **边界**：仅在已有真实工坊建筑时可显式迁移（窗口按钮/命令/Host；无建筑回退、多建筑需指定实体ID）；加载不自动迁移；按钮未物理鼠标点击、Interop 命令未实调、超限余量/多建筑未实机测；旧字段保留兼容，迁移后为空列表；仍无玩家手动调合/保存启用自动方案UI、真实配方触媒/M类/产物领取；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_LEGACY_v1.14.md](docs/WORKSHOP_LEGACY_v1.14.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第147轮末，已被上节取代）

- **工坊窗口自动状态/停止自动 + Interop 真实建筑汇总 + 说明文案同步**：窗口摘要加 `· 自动:<DescribeAutoState>`，动作栏 4 按钮新增「停止自动」（`ateliericarus.ui.workshop.disarm`；`AtelierWorkshopActions.DisarmAuto` 幂等清方案+状态行提示）；组件加 `AutoCycleRequiredTicks/AutoCyclePower`、`ActiveSnapshotForFactory`，Import 设 `AutoLastStatus=restored/idle`；建筑物品 zh/en 说明更新。`AtelierWorkshopHost.InventoryStatus` 有真实建筑时输出 `ok=workshopBuildings;activeBuildings=..;stacks=..;totalItems=..;autoBuildings=..;legacyAic2Stacks=..;buildings=[#eid{...batchProgress;hasScheme;cycleProgress;requiredTicks;basePower;auto=..}]`；无建筑回退 `ok=workshopLegacyInventory;activeBuildings=0;...`；旧 AIC2 `workshopStacks` 保留未物理迁移。
- **证据**：Core 574/0、0警告0错误；Launch A PID48980 (`WorkshopCoreTest` LEGACY-STATUS/PASS + `AlchemyWorkshopAutoTest PASS ... interopOk=True;disarmActionOk=True;hasSchemeAfterDisarm=False`；INTEROP `#4{...auto=进行中 5/5}`）；Launch B PID43876 `AlchemyWorkshopUiTest PASS ... summary=[... · 自动:无方案]`；Launch C PID19596 预览截图 `docs/ui-workshop-status-v1.13.png`（四按钮+自动:无方案、`closed-clean`）；正常 PID44628 无自检/预览/自动日志、`COMPATIBLE 221/221`、仅加载期警告1。DLL 2,482,176B `9B00BE1B14EEF663ECFCC91F37FD8832E4F28E170BC755B30BE16B1E365BA8CD`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全开关false游戏停。详见 [docs/WORKSHOP_STATUS_v1.13.md](docs/WORKSHOP_STATUS_v1.13.md)。
- **边界**：仍无玩家手动调合/保存启用自动方案 UI（仅停止自动）；旧插件级库存查询回退但未物理合并；多建筑聚合未实机测；按钮未物理鼠标点击（DisarmAuto已自检验证）；Import 后运行态 restored 时窗口显示「进行中 5/5」；自动产物不可领取；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_STATUS_v1.13.md](docs/WORKSHOP_STATUS_v1.13.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第146轮末，已被上节取代）

- **工坊组件跨进程真实存档持久化验证（Seed→退出→新进程读盘→恢复续跑→清理）**：新增默认false `Debug.WorkshopPersistSeed/Verify`、`WorkshopPersistHarnessUpdate`、组件 `SeedAutoStateForPersistenceTest`。Seed进程真实工坊#4库存 echo5/crystal3/essence4 + 方案 + `cycleProgress=3` + `batchProgress=5`（原生TWK01=0），`SEED-READY` 后 `Application.Quit()` 写入真实整局存档（`_lastexit_.dspcore` 47,100→47,581B）；新进程 `DSPGame.StartGame(GameSave.LastExit)` 从盘恢复：`power consumer attached entity=4 pcId=2 work=500 idle=80`、`VERIFY-RESTORED ... restoredEcho=5;restoredCrystal=3;restoredEssence=4;restoredStacks=3;restoredBatchProgress=5;restoredCycleProgress=3;hasScheme=True;restoredOk=True;nativeTwk01BeforeTemp=0`；临时内存原生TWK01=1/TW04=5 后续跑到终态：two completed（`tw04Granted=1;tw04Progress=0`、`tw04Granted=0;tw04Progress=5`）、`held insufficient_inventory:m0;cycleProgress=5/5`、`RESUME-PASS ... autoCompleted=2;tw04Granted=1;batchProgressAfter=5;cycleProgressAfter=5;echoAfter=1;crystalAfter=1;essenceAfter=4;productCount=3;expectedProduct=3;expectedBatchProgressAfter=5;expectedCycleProgressAfter=5;ticksToTerminal=17;autoLastStatus=insufficient_inventory:m0;completionOk=True;timeout=False;twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`。清理后 `_lastexit_.dspcore` 回47,100B（原测试档备份 `_saves-backup-workshop-persist`）。
- **证据**：首次Verify(PID33432)因断言只接受1次完成而FAIL（实际恢复成功并跑到2次终态），改终态断言后通过。Seed日志 `runtime-workshop-persist-seed-v1.12.log`（5行）、Verify `runtime-workshop-persist-verify-v1.12.log`（10行）、正常配置 PID46432 `runtime-workshop-persist-normal-v1.12.log`（4行，PostLoad新字段/`inspect-hook-attached`/`COMPATIBLE 221/221`/无persist-auto日志/仅加载期警告1）。详见 [docs/WORKSHOP_PERSIST_v1.12.md](docs/WORKSHOP_PERSIST_v1.12.md)。
- **构建**：Core 574/0、0警告0错误；DLL 2,478,080B `D1DD8CF057A058CA07AC51D6AF30E693E5826CA44DF52EE35FC7C72B5E58CE81`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全Debug/UI/Persist开关false游戏停。
- **边界**：种子状态是测试构造（非玩家科研/UI路径）；Verify临时原生科技仅内存并恢复；帧追tick未验证逐tick时序；无电/满仓/TW03>0/旧EOF跨进程未测；无玩家自动方案UI/真实配方触媒；建筑说明旧文案；自动产物不可领取；`workshopStacks`未合并；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_PERSIST_v1.12.md](docs/WORKSHOP_PERSIST_v1.12.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第145轮末，已被上节取代）

- **工坊自动模式骨架（无玩家自动UI）**：Core `AlchemyAutomation.cs`——`AlchemyScheme`（Capture需TWK01/完整校验/深拷贝/ToRequest/二进制WriteTo-ReadFrom）、`AlchemyAutoCycleEngine.Advance`（TWK01门控、供电/无电保持、BaseCycleTicks、达满同tick事务重放、缺料保持满进度不扣料、正常产物+TW04事务额外产出成功才扣10、TW03上限；TW01/TW02有意不折减）。组件 `AlchemyWorkshopComponent`：真实 powerSystem consumer（idle80/work500；OnRemoved移除）、`Arm/DisarmAutoScheme`、`TickAutoCycle/TickFactory`（time去重）、Export尾部追加方案+周期进度（EOF兼容）、PostLoad `ui=readonlyWindow;auto=explicitSchemeOnly`。插件双驱动：`AfterFactorySystemGameTick` + Update `_lastDrivenWorkshopTick`。
- **证据**：Core 新增9测试（方案锁定/往返/ToRequest/无电/正确完成/TW04/缺料保持）= **574通过/0失败**、0警告0错误；实机 PID34432 `WorkshopAutoSelfTest PASS`：`autoCompletions=2;autoTw04Granted=1;tw04Progress=0;cycleProgressTicks=5;productCount=3;echoLeft=1;crystalLeft=1;countsOk=True;autoOk=True;codecOk=True;captureLockedThrew=True;nativeRestored=true;activeBefore=0;activeEnd=0;cleanupOk=True`（前置日志 `power consumer attached entity=4 pcId=2 work=500 idle=80`、两次completed、held `insufficient_inventory:m0;cycleProgress=5/5`）；正常配置 PID44492 PostLoad新字段/`inspect-hook-attached`/`COMPATIBLE 221/221`/无auto日志/仅加载期警告1条。详见 [docs/WORKSHOP_AUTO_v1.11.md](docs/WORKSHOP_AUTO_v1.11.md)。
- **构建**：DLL 2,469,888B `D7FF23429B9C12607832B6CF0C71596F336C34D64C84384F14C96C7A2394A852`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`（Release=部署）；全Debug/UI开关false游戏停。
- **边界**：无玩家自动方案保存/开关UI、无真实配方/触媒/M类数据；自检用 BaseTicks=5/BasePower=0 临时原生TWK01=1/TW04=5（已恢复）；无电保持仅Core测；TW04满仓保留分支未实机测；组件保存跨盘未测；快照刷新节流30tick；`AutoCompletedCount/AutoTw04GrantedTotal/AutoLastStatus`运行态不落盘；自动产物仅入自管库存不可领取；TW01/TW02暂缓。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_AUTO_v1.11.md](docs/WORKSHOP_AUTO_v1.11.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第144轮末，已被上节取代）

- **工坊窗口雾核存入/取出交互（玩家背包↔每建筑自管库存）**：窗口动作栏三按钮「存入雾核素材 / 取出雾核素材 / 刷新」+ `GridDsl.FooterCard`+`TextNode(onBuilt)` 动态状态行；`AtelierWorkshopActions.DepositCarriers/WithdrawCarriers` 只处理 `DarkFogCatalog.Carriers` 8 种精英/Boss雾核（固定 `BaseQuality/TraitId` 入 `AlchemyStack` 身份；TW03 堆叠上限 `ManagedBufferStackCap(100,TW03)`；超上限/满包余留不丢；动态M类/其它物品不转原版物品）。实机 PID11696 自检 `PASS ... transferOk=True;deposit=[moved=2;kinds=1;skippedFull=0;inventoryStacks=1;inventoryTotal=2];withdraw=[moved=2;kinds=1;inventoryStacks=0;inventoryTotal=0];packageCarriersBefore=2;glowReady=2;depOk=True;wdrOk=True;othersRestored=True;packageRestored=True`；预览 PID13868 截图 `docs/ui-workshop-transfer-v1.10.png`（2560×1600，三按钮/状态行/4库存行/摘要）；正常配置 PID40184 `inspect-hook-attached`、无窗口/自检日志、`COMPATIBLE 221/221`。详见 [docs/WORKSHOP_TRANSFER_v1.10.md](docs/WORKSHOP_TRANSFER_v1.10.md)。
- **边界**：仅 8 种固定雾核可存取（非任意材料/动态成品）；无手动/自动调合按钮、产物领取、配方/触媒/M类目录；三按钮未做物理鼠标点击；TW03>0/满包场景仅逻辑+Core测试（实机 TW03=0/2件）；插件级 AIC2 `workshopStacks` 仍未合并；`PostLoad ui=false` 旧字段未改；英文界面卡片/摘要/状态仍中文硬编码；TW01/TW02 暂缓。
- **构建**：Core 565/0、0警告0错误；Release=部署 `Atelier-Icarus.dll` 2,457,600B `0D26B3215B9B2B7299F72CEEA6CBD810D71502BC9B84C388133AA82C20BD153B`；Core 95,744B `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`；Atelier 全 Debug/UI 开关 false，游戏已停。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_TRANSFER_v1.10.md](docs/WORKSHOP_TRANSFER_v1.10.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第143轮末，已被上节取代）

- **炼金工坊 DSPCore 标准 UiWindow + 建筑点击入口（只读原型）**：`AtelierWorkshopWindow : UiWindow`（GridDsl.Header+ContentCard+Node 内 `Ui.PagedList<AlchemyStack>`+StatusFooter；摘要=自管库存种/件、TW04进度、品质上限；数据源为所选每建筑 `AlchemyWorkshopComponent` 库存）；`AtelierWorkshopUi` 订阅 `actionInspect.onInspecteeChange`（晚于 UIGame），命中工坊实体→`ShutAllFunctionWindow` 关原版仓储窗→`UiWindowManager.CreateWindow` 懒创建/Open；取消或选择其他实体→关窗。修复：CreateWindow 空标题避免与 Header 重影、页脚按钮改本地化键 `ateliericarus.ui.close`（游戏把“关闭”译成 OFF）。实机 PID18304 `AlchemyWorkshopUiTest PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 只读原型];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`；PID19676 预览截图 `docs/ui-workshop-inventory-v1.9-final.png`（2560×1600；修前 `-prefix.png`）+ `closed-clean entity=0`；正常配置 PID20348 `inspect-hook-attached`、无窗口/自检日志、`COMPATIBLE 221/221`、`RecipeTabs 45/45`。详见 [docs/WORKSHOP_UI_v1.9.md](docs/WORKSHOP_UI_v1.9.md)。
- **边界**：只读原型（无手动/自动调合按钮、材料投入/产物领取、tooltip/排序、配方/触媒目录）；未做真实鼠标点击建筑/按钮验收（自检直接调用事件处理器）；窗口数据源=组件库存，插件级 AIC2 `workshopStacks` 未合并；`PostLoad ui=false` 旧字段未改；英文界面卡片/摘要仍硬编码中文；TW01/TW02 暂缓。
- **构建**：Core 565/0、0警告0错误；Release=部署 `Atelier-Icarus.dll` 2,450,944B `F955F6E8CBD7E85C36562D5031DF3CEFF8127F652259D664D36771CD345DF419`；Core 95,744B `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`；Atelier 全 Debug/UI 开关 false，游戏已停。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_UI_v1.9.md](docs/WORKSHOP_UI_v1.9.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第142轮末，已被上节取代）

- **炼金工坊建筑+每建筑组件（核心基础，仍无玩家交互/配方目录/自动）**：克隆建筑 `atelier-alchemy-workshop`（ID 9905，源2101，物品页r8c30，建造栏4/5/10，配方 `recipe.build.alchemy_workshop`#9962@r3c5=3305：铁块12+电路板4+玻璃4→1，12秒，手搓/制造台，解锁1001；过渡原型值）；`AlchemyWorkshopComponent : CoreFactoryComponent` 持有每建筑 `AlchemyStack` 自管库存与 `batchProgress`（TW04 预留），组件 `Export/Import` 持久化，`ExecuteManual` 刷新正式原生快照 Talent/QualityCap 事务调合，`TryGetForEntity`；`ComponentForItem` 注册；布局44→45格、`RecipeTabs oursChecked=45/45;pageRecipeCount=45;pageDuplicates=0`。实机 PID7952 `AlchemyWorkshopBuildingSelfTest PASS recipeExists=True;activeDuring=True;quality=90/expected90;outputCount=1;traits=[mist_crystal,mist_echo];craft2Merge=True;failAtomic=True;componentCodecRoundtrip=True;batchProgress=0;nativeSnapshotTalents=true;entity=4;activeBefore=0;activeEnd=0;cleanupOk=True;ui=false;auto=false;tw01tw02Deferred=true`；`[AlchemyWorkshop] component-added entity=4 active=1`；PostLoad `Alchemy workshop ... workshopBuildingId=9905;recipe=9962@3305;ui=false;auto=false`。正常配置 PID48220 同 PostLoad/45/45/`COMPATIBLE 221/221`、无自检日志、仅加载期瞬态警告1条。详见 [docs/WORKSHOP_BUILDING_v1.8.md](docs/WORKSHOP_BUILDING_v1.8.md)。
- **边界**：无玩家UI/交互入口（组件库存/调合仅后端与自检；Interop `workshop.inventory.status` 仍读插件级 `workshopStacks`，与组件库存未合并）；无炼金配方/触媒目录/M类物品定义；无自动/TWK01，TW01/TW02继续暂缓；建筑未做手键建造/截图/跨进程组件磁盘读回；工坊原型配方数值/图标位置为过渡值；45格当前全本MOD。
- **构建**：Core 565/0、0警告0错误；Release=部署 `Atelier-Icarus.dll` 2,438,656B `ED2DA8A9F436E6816D284E7C9E58079AA1D483217891CFE056E636D3143F6FFB`；Core 95,744B `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`；Atelier 全 Debug/UI 开关 false，游戏已停。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_BUILDING_v1.8.md](docs/WORKSHOP_BUILDING_v1.8.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第141轮末，已被上节取代）

- **炼金工坊核心切片（仅规则/后端）**：Core 新增 `AlchemyWorkshop.cs`：`AlchemyStack`（物品+品质+规范特性集）、`AlchemyInventory`（同身份合并单堆叠/按cap余量/精确消费/快照）、`AlchemyWorkshopEngine.Execute`（确定性手动调合：盘面放置/旋转/镜像/仅清重叠、显式TK01/TK02 planOps需解锁、≥1片材料才贡献/消耗、特性继承+TAK01/TAK02上限与融合轮、`QualityEngine`品质含快照天赋/催化透传/暗雾判定/上限、额外产出`1+ExtraOutputTotal`、TW03产物堆叠上限、事务性扣料与产物入自管库存）。插件 `PluginSaveState.workshopStacks` 追加AIC2尾部（旧档EOF兼容）、`AtelierWorkshopHost`（`ExecuteManual` 使用正式原生快照天赋与QualityCap）、Interop `workshop.inventory.status`、默认false `Debug.WorkshopCoreSelfTest`。实机 PID38320 `[WorkshopCoreTest] PASS quality=90/expected90;outputCount=1;extra=0;traits=[mist_crystal,mist_echo];tw05Base=0;tw05Quality=92;tw03Cap18=18;craft2Merge=True;failAtomic=True;codecRoundtrip=True;batchUntouched=True;manualOnly=true;actualWorkshopBuilding=false;nativeSnapshotTalents=true;restoredStacks=0;restoredTw05Cur=0;restoredTw03Cur=0`；正常配置 PID4724 无自检日志、`COMPATIBLE 221/221`、`voucherRecipes=28/28`、`RecipeTabs 44/44`。详见 [docs/WORKSHOP_CORE_SLICE_v1.7.md](docs/WORKSHOP_CORE_SLICE_v1.7.md)。
- **边界**：仍无炼金工坊建筑/组件/UI、配方与触媒目录/M类物品定义、自动模式/TWK01/TW01/02/04生产接线、产物入原版背包/物流或玩家正常入口；`workshopStacks` 仅内存codec往返未跨盘实测。
- **构建**：565通过/0失败、0警告/0错误；Release=部署 `Atelier-Icarus.dll` 2,425,856B `660AF5F4A6977FA1184FB27DFB17FA8572163B50441B5A4E79D312B73CCCB422`；Core 95,744B `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`；Atelier 全 Debug/UI 开关 false，游戏已停。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/WORKSHOP_CORE_SLICE_v1.7.md](docs/WORKSHOP_CORE_SLICE_v1.7.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第140轮末，已被上节取代）

- **B 阶段28条凭证过渡配方已全部注册**：`VoucherTransitionCatalog` 28条 → 原生 `ERecipeType.Assemble` 配方（44/44格：15装备+1校准台+28凭证；棱镜保持r8c1=3801，27条其余凭证占17..43格）；名称/说明带「过渡」且标注数值非定稿。解锁归属：18条→1001；9冠冕→9219（`SyncIndependentTechCompletions` 在9219有效完成时经原生 `UnlockRecipe` 解锁9条并出队）；棱镜→9220；融相秘典固定真实精英雾核输入 `carrier.elite.echo×1+carrier.elite.crystal×1`。实机自检 PID24336 `VoucherBRegistrationTest PASS schemaOk=28/28;gridUniqueInTab=28;unlock1001=18;unlock9219=9;unlock9220=1;crownLockedBefore=True;crownLockedWhenIncomplete=True;crownUnlockedAfterTechComplete=True;prismStaysLocked=True;codexEliteRealInputs=1;problems=0`；PostLoad `voucherRecipes=28/28;invalid=0`；`RecipeTabs oursChecked=44/44;pageRecipeCount=44;pageDuplicates=0;allRecipeDuplicates=0`；正常配置 PID22904 同一审计且 `COMPATIBLE 221/221`、无自检日志。详见 [docs/VOUCHER_B_REGISTRATION_v1.6.md](docs/VOUCHER_B_REGISTRATION_v1.6.md)。
- **边界**：未做原生UI点击制造/产物入包/手键研究验证；B数值为§7草表待定稿；精英/Boss自然掉落到包、玩家自然获取材料闭环仍未接（不得称玩家已可正常造出全部凭证）；A阶段工坊凭证配方未做；44格当前全属本MOD，后续若同页有他MOD raw 3xxx 需重审。
- **构建**：550通过/0失败、0警告/0错误；Release=部署 `Atelier-Icarus.dll` 2,415,616B `634277C3C9EC2BCFF36C146147E58522DDB06B17A9702816BE3288809249E927`；Core 81,408B `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868`；Atelier 全 Debug/UI 开关 false，游戏已停。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/VOUCHER_B_REGISTRATION_v1.6.md](docs/VOUCHER_B_REGISTRATION_v1.6.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第139轮末，已被上节取代）

- **校准棱镜研究解锁与真实稀有变体消耗已落地（B过渡第1/28条配方）**：新增独立原生科技 `tech-alch-prism-research`（ID 9220，page1/max1/无前置/成本 `gear.photon_lance.mk1.rare.tpl0` ItemPoints30 HashNeeded120→1件真实稀有变体）与过渡配方 `voucher-b.alch.twk02`「校准棱镜（过渡）」（处理器2+金刚石2+钛合金4→校准棱镜1，8秒，r8c1=3801），配方仅由 9220 完成后经原生 `UnlockRecipe` 解锁。实机 PID21352 自检 PASS：原生研究 `variantLoaded=1→0; variantConsumed=1; curLevel 0→1/max1; recipeLockedBefore=true; recipeUnlockedAtCompletion=True; recipeLockedAfterRestore=True; persistentRareMarker=none; restoredTechCur=0; recipeId=#9091`；正常配置 PID26356 `COMPATIBLE ownedNativeStates=221/221`、`qualityCap999=0;qualityCap=100;prismResearch=0`、`RecipeTabs oursChecked=17/17;pageRecipeCount=17;pageDuplicates=0`。详见 [docs/PRISM_RESEARCH_GATE_v1.5.md](docs/PRISM_RESEARCH_GATE_v1.5.md)。
- **边界**：仅注册棱镜1条B配方，其余27条未注册（9冠冕/秘典等门控未动）；未做原生UI手键研究9220/试做棱镜/工坊；具体变体/稀有度范围/数量与耗量为待定稿过渡设计；9220零进度补建分支未单独实测；`SyncPrismResearchCompletion` 公开的完成同步仅处理原生 maxLevel=1 不发解锁/不出队缺陷。
- **构建**：550通过/0失败、0警告/0错误；Release=部署 `Atelier-Icarus.dll` 2,403,328B `2BE81BE11AA186EC0C5C04E31F7B99297BAD8DEAEE8C2A923A4C7CD92D8BE955`；Core 81,408B `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868`；Atelier 全 Debug/UI 开关 false，游戏已停。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/PRISM_RESEARCH_GATE_v1.5.md](docs/PRISM_RESEARCH_GATE_v1.5.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第138轮末，已被上节取代）

- **第220个「炼金品质上限·999」独立原生科技已注册**：稳定键 `talent-quality-cap-999`，ID 9219（原生升级页 page1/max1/无前置/过渡成本1件 `talent.point`/图标 `tech_alch_quality.png`）。实机 PID45184/PID40560 自检 PASS：快照品质上限 100↔999、空盘面材料180探针 QOut 100↔180、XP排除、旧206白名单排除；存档守卫在内存中验证“完整219档缺9219→仅补建零进度”“缺任一219状态→拒绝补建”；正常配置 PID30116 加载 `COMPATIBLE ownedNativeStates=220/220`、`qualityCap999=0; qualityCap=100`。详见 [docs/QUALITY_CAP_999_TECH_v1.4.md](docs/QUALITY_CAP_999_TECH_v1.4.md)。
- **边界**：未做原生 UI 手键研究/节点截图（IcarusII sidecar 本轮 `runtime.json` EPERM 未起）；真实工坊产物品质上限与冠冕配方门控**未接**（工坊主体/B配方未实现）；9219 过渡成本/前置待定稿；新档220状态初始化未单独实测。
- **构建**：547通过/0失败、0警告/0错误；Release=部署 `Atelier-Icarus.dll` 2,383,872B `D03314DD04FCDAF766532C43B548F0DBAACA9A20DF1A6C570EEEACEB3C55BA3C`；Core 79,360B `61F550A2EF4542BE9F7AE0D070F3E02035506A87AD3D0AA009A4CEF94EC0A4E2`；Atelier 全 Debug/UI 开关 false，游戏已停。
- 以下是较早轮次的历史快照，保留为证据；最新状态以上节、[docs/QUALITY_CAP_999_TECH_v1.4.md](docs/QUALITY_CAP_999_TECH_v1.4.md) 与 [docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md) 为准。

## 当前权威快照（第36轮末，已被上节取代）

- **用户额外UI要求已完成**：合成器6个自定义标签→唯一“炼金工房”1个；238物品30列×8行动态选器布局、15装备装配配方稀疏格；实机截图见 `docs/ui-v0.5-*.png`。DSPCore自动首自定义槽3与MechDawn等旧raw页3配方共显是保留的兼容边界。
- **Seedream资产已完成并接入**：物品73/73原画→104最终嵌入图，覆盖238/238物品；科技主题41/41、219/219节点绑定；v0.4.0已实机。细节 `docs/ART_PIPELINE.md`。
- **校准台原型（最成熟的实机子系统）**：真实克隆仓储建筑+自定义组件+真实电网耗电户；T1/T2=180、T3/T4=240、T5=300、Legend=360 ticks逐档实机；Legend缺源质停等、补料续跑；RNG推进bug已修；断电/恢复；整局`_lastexit_`磁盘存读续跑；堆叠上限10、满仓保护与释放；TWK02定向γ只锁模板；中间件有效等级后端。证据集中在 `docs/CALIBRATION_STATION_v0.6.md`。**仍由默认关闭调试harness生成/操作实体，不是正常新档建造入口验收；电力数值为原型值；无进度UI；无自动分拣物流。**
- **持久化层第26轮真实修复**：旧`SaveAuto`未写运行时更新，改显式 `mod.Save` + `PluginStateCodec` AIC2 v2；加载期多次`IntoOtherSave`重置后，首次初始化延后到稳定可玩条件。新进程真实读回`initialized=True, points=1`（`docs/runtime-progression-codec-reload.log`）。后续非空五槽/gearBonuses也真实磁盘跨进程PASS（`EQUIPMENT_BACKEND_v0.6.md`）。
- **天赋后端**：Core规则与离线483测试；AIC2持久化talent points/ranks/keys/gear/template/specialization；Interop分配/解锁（真实玩家背包扣件、失败不扣）、等级事件、里程碑事件后端均已运行中自检；**没有实际升级页UI、真实XP曲线/等级/里程碑事件源、战斗三系页面/专精/重置。** 详见 `TALENT_BACKEND_v0.6.md`。
- **五槽装备后端**：180稳定变体/Core槽位、真实磁盘非空loadout+gearBonuses恢复、有效等级只在已投战斗普通节点叠加且≤3；**没有任何实际Mecha属性写回/伤害护盾装甲推进效果/受控Harmony/玩家装备UI/物品归属校验。** 详见 `EQUIPMENT_BACKEND_v0.6.md`。
- **黑雾掉落后端（第36轮最终通过）**：Core保底/互斥/轮转 + 238/238运行时ID + 真玩家背包入包；r33测试档真实磁盘恢复`wheel=1 accepted=1 recent=1`后重复Boss事件`duplicate=True;delivered=0`，`LootPersist VERIFY-PASS`（`docs/runtime-loot-persist-verify-fixed.log`）。**没有真实黑雾击杀事件源/订阅桥/原版Hook；没有装备/炼金消费链；测试档已污染不可作干净归属验收，需新档终验。** 详见 `LOOT_BACKEND_v0.6.md`。
- **原定稿巨大缺口仍未动**：没有可玩炼金工坊库存/自动调合/完整全量特性（目前仅16条核心小表，不是全量332）；没有旧机甲206项科技新档隐藏/拦截；没有完整35条装备配方（实际15装配+1校准台制作，校准由动态组件非30条原型配方，属需说明的架构替代）；没有真实新档完整玩法验收/多人。
- **构建状态（第38轮）**：v0.7.0 PROTOTYPE-ALPHA。新增 `talent.reset` 普通点重置后端并实机自检PASS（返3点、清普通rank/专精、关键TWK02及点数不回收、repeat0），Core测试 **486通过/0失败**，0警告0错误；所有调试开关false，游戏已退出。最终Release/部署一致 `Atelier-Icarus.dll` 2,244,608 bytes SHA256 `1DD990BFDB934223A83F3FF85DC4A824D05EFEB40CBFBC7AD92CE39CCAE1E047`；Core 62,976 bytes `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；证据`docs/runtime-talent-reset-selftest-v0.7.log`，归档`LogOutput-20261219_202248-final-pid24824.log`。仍仅为后端，未改变无正式升级UI/事件源/实际属性写回等大缺口。

> **旧失败推断更正记录**
> - 第9轮“自动Update=0”根因是并行工厂绕过DSPCore串行hook；第10–12轮已用主线程`GameMain.gameTick`逐tick驱动修复并验证。
> - 第13轮发现RNG按值不推进并修为`ref`；此前“不同输出证明随机变化”的推断作废。
> - 第34轮“loot持久化写默认State”结论已由第36轮Export哈希/字段诊断更正：loot字段实际落盘；初始化点0只是Seed早于首次稳定初始化。最终`LootPersist VERIFY-PASS`。
> - 第32轮真实读档后旧Host缓存导致重复Boss交付，第33轮统一读取`RuntimeTalentState`，第36轮经真实磁盘重载证实修复。

---

## 历史轮次证据（按写入时间，当前状态以上节为准）

## 本轮新增（第6轮）：炼金校准台原型 v0.6.0

> **第32轮（未通过，待修）**：真实磁盘loot持久化Seed→Verify发现幂等缺陷。Verify PID40516恢复`wheel=1 accepted=1 recent=1`且背包三件到货，但重建Host重复Boss事件仍被接受并二次发放，`VERIFY-FAIL`。测试进程已退出/开关false/测试物品已尝试扣回，不可把第31轮内存往返当作磁盘通过；下一轮先诊断修复Host-state绑定后重放。本轮无新可发布功能。

> **第30轮进展（黑雾掉落入包后端）**：PostLoad解析238/238物品运行时ID；新增`loot.grant`真实入包并提交幂等/轮转。实机PID6240 `LootBackendTest PASS`：Boss#1实际交付源质9416/传说数据11551/轮转核心10214各1，重复不重发，Boss#2 wheelUsed1，Elite:3核心+数据各1，Normal无/有掉落分支正确，accepted5；测试物品从背包逐项取回、loot状态恢复，own errors0。Final DLL `F7CD2D29AC3CC04B96FDA2499E7975F7E3C326F3DE8B66A22AC6D050AF5777FF`(2,238,464B)，Core不变；483 tests/0警告0错误；开关false，游戏停。证据`docs/runtime-loot-backend-selftest-v0.6.log`，说明`docs/LOOT_BACKEND_v0.6.md`。**仅事件后端+真实背包入包；无真实黑雾击杀来源/订阅/原版适配器，无存档往返、满包回滚实机注入**；其他大范围目标仍未完成。

> **第27轮进展（五槽装备后端）**：`PluginStateCodec`新增持久化`loadout[5]`；Interop `equipment.status/equip/unequip`经Core `EquipLoadout`校验并汇总节点加成。实机opt-in PID36020 PASS：五槽装备、单节点加成≤3、替换返回previous、卸Armor加成10→8、AIC2内存往返loadout与加成一致、finally恢复空槽，自身错误0。Final DLL `B1B958B4550D0A216FAE268D2337415D8C16E90A5F7D0CE15C257DDB684353CB`(2,226,176 bytes)，Core不变，483 tests/0警告0错误，开关false，游戏停止。证据`docs/runtime-equipment-backend-selftest-v0.6.log`，说明`docs/EQUIPMENT_BACKEND_v0.6.md`。**仅后端**：未接玩家UI/库存归属/实际Mecha属性写回/战斗补丁；完整目标仍active。

> **第21轮进展（升级页后端起点）**：新增`TalentPersistence.cs`适配Core `TalentState`↔`PluginSaveState`，持久化`gear-bonuses`/`specializations`；解析7件炼金关键凭证真实运行时ID并注册Interop `talent.status` / `talent.allocate` / `talent.unlock`（解锁通过真实玩家`package.TakeItem`恰扣1）。实机PID7420日志 `resolved=7;keys=key.alch.calibration_prism#9030,...` 与 `Talent initial state ... talentPoints=0;mechaLevel=1;...runtimeKeyIdsResolved=True`，自身错误0。Final DLL `6B2A039FF80DAB6A141566B14A51DD5A83D9FE74574905C38FA3740F630C0EB8`(2,203,648 bytes)，Core不变；483 tests，0警告0错误，游戏已停。**仅后端读取与ID解析实机通过；allocate/unlock未在运行中实际调用，无玩家UI/等级发点事件**。详见`docs/TALENT_BACKEND_v0.6.md`。


> **第9轮进展**：新增默认关闭 `Debug.CalibrationStationLiveSelfTest`，真实测试档生成校准台实体#4并挂载组件，真实Storage#12投入9058×1+10009×1。自动等待15秒发现 `updateCalls=0`（direct-spawn未进入自动调度）；opt-in harness显式驱动已挂载实例180ticks得到 `MK-I Rare tpl1` 一个合法变体，`PASS ... leftModule=0 leftData=0 outputVariants=1 manualTicks=180 completedAfter=1` 后拆除实体。自动实时计时仍未通过，不可宣称。开关恢复false。Final DLL `659D2804CD452912204CC603FCF4E5B4B8E4268AC978C4FA41FECAC68DDD4593`(2,159,104 bytes)，Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`；证据 `docs/runtime-calibration-live-selftest.log`，详见 `docs/CALIBRATION_STATION_v0.6.md`。
>

> **第10轮进展（关键突破）**：定位DSPCore自动Update=0根因是存档启用多线程工厂并行路径绕过其串行FactorySystem.GameTick hook。新增并行安全主线程驱动：插件Update按真实`GameMain.gameTick`变化推进已挂载组件，组件按time去重。opt-in自检移除人工驱动后，真实实体#4真实仓储+自然模拟tick PASS：`completed=1 leftModule=0 leftData=0 outputVariants=1 sample=gear.photon_lance.mk1.rare.tpl1 error=none`，已拆除临时实体。Final DLL `359045A6811BD85CCAAAF2D244E93835306230F525CA04FDFC9BD16510FAD1FF` (2,163,712 bytes)，Core `A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`；证据 `docs/runtime-calibration-live-selftest.log`。剩存读往返/新档手搓放置/电力门槛/TWK02/进度UI。
>

> **第11轮进展**：校准台挂真实原版耗电户（工作30kW/待机4.8kW），只有真实电网`networkServes≥0.999`才推进、否则进度归0不扣料。实机PID9016 `power consumer attached: entity=4 pcId=2 work=500 idle=80` 后自然tick供电门槛下仍PASS输出`MK-1 Rare tpl1`，临时实体与消费者清理成功，自身错误0。Final DLL `1DA1A404293336C7A0B245421F738AB5DB60E215503BD8904EF85F2D0AF4595E`(2,166,272 bytes)，Core不变；开关恢复false。负向断电场景未单独实机测；仍待存读往返、正常新档建造、TWK02、进度UI。证据`docs/runtime-calibration-power-v0.6.log`。
>

> **第12轮进展**：真实断电61模拟tick→`progress=0 completed=0 powered=False gridServe=0`输入仍各1；重挂真实耗电户后自然完工`updateCalls=241`，241−61=180正好T1工时，PASS产出`MK-1 Rare tpl1`并清理。顺带修复多模拟tick/渲染帧的漏计（逐tick补驱）。Final DLL `ECA3C90F8FD6AC858E32FBD70148E4D9FFA8B1D9912C2483D9918382C69A2668`(2,168,320 bytes)，Core不变；开关恢复false，游戏已停。证据`docs/runtime-calibration-outage-v0.6.log`。仍缺存读往返/正常新档建造/TWK02/进度UI等。
>

> **第13轮进展（含关键修复）**：新增运行中组件Export/Import往返自检，首跑抓出 `Next(ulong)`按值导致RNG种子永不推进的缺陷（每次都会同结果；旧轮据固定种子差异推断随机已变化作废）。修为`Next(ref ulong)`后，midProgress90快照往返一致；完工`POST-SNAPSHOT-PASS completed=1 rng=44DA53DEC8EB16D8 rngAdvanced=True`，输出新序列`gear.photon_lance.mk1.fine.tpl1`；断电62tick后总242，242−62=180。Final DLL `7BCB782CC572AC66961763C703B5D76826A793B67924F496939AE429E5402FE4`(2,170,368 bytes)，Core不变，自身错误0，开关恢复false。证据`docs/runtime-calibration-snapshot-v0.6.log`。组件字节往返已过，整局存到盘重启读档仍待验。
>

> **第14轮进展**：完成真实整局磁盘存读档验收。Seed进程PID4396生成并加工station#4到progress90，正常Application.Quit写`_lastexit_.dsv/.dspcore`；全新Verify进程PID39440用`DSPGame.StartGame(GameSave.LastExit)`加载磁盘存档，恢复`entity=4 pcId=2 progress=91 completed=0 rng=9E3779B9… leftModule=1 leftData=1 existingVariants=0`；自然续跑89tick(=180−91)完工输出`gear.photon_lance.mk1.fine.tpl1`，`finalRng=44DA53DEC8EB16D8`、输入0、输出1、MOD自身错误0，清理临时实体。Final DLL `674853F1122AAFED27C7FF863C516F38582F0004ACA6FF33439D0307AEC6E51E`(2,176,000 bytes)，Core不变；三调试开关均false，游戏已退出。证据`docs/runtime-persist-seed-v0.6.log`、`runtime-persist-verify-v0.6.log`。仍缺玩家正常制作/建造入口、分拣器物流、TWK02/进度UI及其余大系统。
>

> **第15轮进展**：真实同实体连续2个T1任务。仓库存2套料、真实断电61tick后仍各2；重挂自然完成 `completed=1 -> fine.tpl1` 后自动 `completed=2 -> fine.tpl3`，终态`rng=C4A18A6A296864C6`，`updateCalls=421`、421−61=360=2×180精确；输入0、输出2、不同变体2，POST-SNAPSHOT completed2 PASS，自身错误0。Final DLL `A7AF9805958A1CD9199B678CC002A73A1B063F7F51E12CCC8597BC32CFE20411`(2,176,000 bytes)，Core不变；开关false，游戏已退出。证据`docs/runtime-calibration-twojobs-v0.6.log`。仍缺正常新档制作/放置、分拣物流、传奇实机、TWK02/进度UI及大范围系统。
>

> **第16轮进展**：Legend传说校准实机门槛通过。真实仓仅有未校准主炮#9058×1+传说数据#11551×1、无首领源质时运行61次仍`progress=0 completed=0 leftModule=1 leftLegend=1 essence=0`；投入真实首领源质#9416×1后自动精确工作360ticks完工，三输入全0、产出1个`gear.photon_lance.mk3.legendary.tpl1`，RNG`44DA53DEC8EB16D8`，自身错误0。Final DLL `A488B67B8C5BB70B34523E2144E1DC46DCC6B68FA98D8D86A7CB959A724E7DF0`(2,180,608 bytes)，Core不变，四调试开关全false，游戏已停。证据`docs/runtime-calibration-legend-v0.6.log`。仍缺T2-T5逐档实测、正常新档制作放置/物流、TWK02、进度UI等。
>

> **第17轮进展**：T1–T5全档真实自然校准矩阵 PASS。同实体连续5档，实际工作调用逐档180/180/240/240/300合计1140；RNG逐档推进至`4EA5B2871F093955`；五件产出全不同（mk1 fine tpl1、mk2 fine tpl2、mk2 fine tpl3、mk2 rare tpl0、mk3 rare tpl3），每档材料耗尽、错误0、自身Warning/Error0。Final DLL `0E99D218D7131D92CB25511AC213A4E167F74E84766D78E3E2F323930889AFAB`(2,185,216 bytes)，Core不变；5个调试开关全false，游戏已退出。证据`docs/runtime-calibration-tiermatrix-v0.6.log`。剩余主要缺口仍是玩家正常制作/放置+分拣器物流、TWK02/进度UI以及其余炼金/升级/旧科技/五槽/掉落等大系统。
>

> **第18轮进展**：TWK02定向校准落地并实机验证。Core新增`DirectionalCalibrationPolicy`（483 tests pass）；插件持久化`calibration-template`，Interop `<guid>:calibration.template`未解锁拒绝、解锁后选γ；真实校准台读取RuntimeTalentState按策略roll。同一真实台自然完成T1–T5五次，全部`tpl2`、wrongTemplateOutputs=0，同时MK覆盖1–3/稀有度Fine+Rare，工时仍1140、RNG终态`4EA5B2871F093955`，错误0；测试后恢复TWK02未解锁/template-1。Final DLL `F5018D116A9BB14F1053B4BC97AA69113A621A8C73E0B6C84ACFDB55E68C0CA1`(2,189,824 bytes)，Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；0警告0错误，六开关false。证据`docs/runtime-calibration-directional-v0.6.log`。仍无玩家升级UI解锁/选择，仅策略+Interop就绪，不宣称完整天赋系统。
>

> **第19轮进展**：修正装备变体栈上限误设1→规格10（v1.1§4.3），实机γ矩阵证明同变体`mk2 fine tpl2×2`合并：outputs=5/occupiedOutputSlots=4（T4时4件占3格），定向γ/工时1140/RNG终态不变、错误0。Final DLL `45DA1D7497DFE110E105C24F6E520A0396F48B75F9506F6F0A2D5777E0CF3D66`(2,190,336 bytes)，Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；483 tests pass，0警告0错误，开关false，游戏已停。证据`docs/runtime-calibration-stack10-v0.6.log`。仍缺仓满阻塞/恢复、10栈顶行为、分拣物流、正常新档入口及升级UI等。
>

> **第20轮进展**：满输出保护实机通过。真实校准台仓30格全满（主炮模块1+T1数据1+28种填充各1），自然240调用后`HOLD-PASS progress=180 completed=0 powered=True 输入仍各1 outputs=0`；真实移走1填充物#10013后仅下1tick `RELEASE-PASS workCalls=1 completed=1 progress=0 inputs0 outputs1 sample=mk1.fine.tpl1 rng=44DA53DEC8EB16D8 error=none`。Final DLL `3D92EDB48C4EF7A58E5B427BC17CDDCE163CEB8B4A3EE2B17FDB023F4EDD9490`(2,195,968 bytes)，Core不变；483 tests/0警告0错误，7开关false，游戏停止。证据`docs/runtime-calibration-fulloutput-v0.6.log`。剩余主缺口：正常新档制作建造/物流、升级页UI、炼金工坊/玩家侧补丁/旧科技替换/掉落联调等。
>

> **第22轮进展**：天赋控制后端运行中正负向实测PASS。`TalentBackendSelfTest`通过真实EngineHost验证点数不足/非法级数/超上限/关键节点不可作普通点/缺凭证/前置不足均拒绝且不扣真实背包调律结晶；内存临时10点分配TW04=2,TW05=1剩7；真实背包加1枚校准棱镜#9030后解锁TWK02只扣1，Interop选gamma成功，适配器回读一致；finally恢复点数0/节点0/TWK02否/template-1/两物品库存0。MOD自身错误0。Final DLL `B6A9E2C693282E9BFA362EB3D1C8B26BFE85AC446B889ABAB1A2D985F4DCD33C`(2,207,744 bytes)，Core不变；483 tests/0警告0错误；所有调试开关false，游戏已停。证据`docs/runtime-talent-backend-selftest-v0.6.log`。仍只是后端，无玩家UI/真实升级发点/战斗三系页面及大范围玩法。
>

> **第23轮进展**：等级事件发点后端`Interop talent.level`落地。v0.4未给具体XP曲线数值，故不编公式，只接Core账本。实机自检PASS：1→5 awarded6、重复5 awarded0、降4拒绝、5→50 awarded63累计69、99夹50不再发；新存档Core初始level1给1且重复0；适配器往返一致Legacy0。finally恢复level1/points0，错误0。Final DLL `2E9311A74412F943E346EF1C9E67F199AE57ACDBF7A7DF5CC41AC024B1BB94BB`(2,211,840 bytes)，Core不变；483 tests/0警告0错误，开关false，游戏已停。证据`docs/runtime-talent-level-selftest-v0.6.log`。仍无XP曲线、真实事件源、自动新档初始化、里程碑发点及UI；功能大范围仍未完成。
>

> **第24轮进展**：新增`Interop talent.milestone`里程碑累计发点后端。实机PID22008 PASS：累计5发5；重复5/回落3发0不回收；累计10再发5；12封顶10不再发；随后1→50级发69+里程碑10=已知可达79，适配器往返一致，finally恢复level1/points0/milestones0、自身错误0。Final DLL `FD313A7B4D3574870475A7716F13D23C6C9ADE9E8E01BA814864AFC2A5F1D9D3`(2,214,912 bytes)，Core不变；483 tests，0警告0错误，开关false，游戏已退出。前两次启动异常及归档已记文档，第三次成功。仍无真实里程碑事件源/缺失1点明细/UI/XP曲线及大范围系统。证据`docs/runtime-talent-milestone-selftest-v0.6.log`。
>

> **第25–26轮进展（真实持久化缺陷修复）**：一次性初始化初版内存成功但磁盘AutoSave值仍0；改显式`mod.Save`+`PluginStateCodec` AIC2 v2，诊断发现加载期间两次`IntoOtherSave`重置，最终延迟到`factoryLoaded && gameTick>20`初始化。PID13124退出`EXPORT initialized=True points=1 level=1`，新dspcore 31006B含AIC2且解析true/1；PID39072从磁盘StartGame(LastExit)`IMPORT-DONE initialized=True points=1`、`RELOAD-PROGRESSION initialized=True level=1 points=1`，自身错误0。Final DLL `1DB2562DA20741E8588860413A6B78D7D067E8B93EAD2A32CBC225A93BD8F96C`(2,219,008B)，Core不变，483 tests/0警告0错误，PersistVerify恢复false，游戏停。证据`docs/runtime-progression-codec-reload.log`。仅验证单点初始化/状态字段;XP事件/UI/大系统仍未做。
>

> **第28轮进展**：装备后自动同步`gearBonuses`并接Core有效等级。实机PID14328 `EquipmentEffectiveTest PASS`：已投`combat.fire.r06.c0 allocated=1 gear=1 effective=2`，未投`combat.survival.r07.c0 effective=0`，持久化gearBonuses8、Host探针一致；原五槽装备/卸装/AIC2往返仍PASS，最终恢复空栏/0ranks/0gearBonuses，自身错误0。Final DLL `81BA2E7982A9288557AAA38F6EB92254EB28ECF44D0259EA880B79D201B57D5A`(2,228,736B)，Core不变；483 tests/0警告0错误；开关false，游戏停。证据`docs/runtime-equipment-effective-selftest-v0.6.log`。仍无Mecha属性写回/战斗补丁/玩家UI/真实掉落入包等，目标active。
>

> **第29轮进展**：非空五槽装备状态真实磁盘存读档PASS。Seed PID23428装备5槽+已投节点1级→`gearBonuses=10, effective=2`并正常退出写dspcore31462B；新进程PID36172 `StartGame(LastExit)`恢复`equipped=5 gearBonuses=10 allocated=1 effective=2 capOk=True`，随后清理测试状态。Final DLL `DA39D8F16CB66DC4B1EB5831F7B58B1E057CD15106CC4A9E25035DB98AEF80CE`(2,231,296 bytes)，Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；483 tests/0警告0错误；三开关false，游戏停。证据`docs/runtime-equipment-persist-verify-v0.6.log`。仍是后端持久化/有效等级，不是实际战斗属性或UI。
>

> **第31轮进展**：loot幂等状态编解码/新Host去重补验PASS。PID35208五类事件后AIC2导出/导入`accepted=5 wheel=2 recent=5`保真；`new EngineHost(imported)`重复Boss1返回duplicate/delivered0且背包未增、状态未变；回滚测试物品/状态，错误0。Final DLL `106CC73BD74F921A7D3E00502754AD9BB56E09BE07208C13500363A8D2D42FE6`(2,238,976B)，Core不变；483 tests/0警告0错误，开关false，游戏停。证据`docs/runtime-loot-backend-persist-selftest-v0.6.log`。仅编解码/内存状态重建，不是实际磁盘重启loot；真实事件源/UI/大系统仍缺。
>
> **第7轮进展说明**：尝试恢复IcarusII写工具以实机放置/投料，sidecar仍因写`runtime.json`报EPERM退出，改可写DataDir无效；已还原调试cfg并退出游戏。第7轮未增加校准台功能代码/未完成闭环验收，当前最新可验证版本仍为v0.6.0。后续需用不依赖该sidecar的调试方式（自建安全调试入口或新档手动操作）验证组件。
>
> **第8轮进展**：新增只读、与玩家库存无关的运行时StorageComponent合同自检（真实AddItem/GetItemCount/TakeItem + Core随机结果）。实机PID35264：`Calibration storage contract: passed:detached-storage seed=3 addOutput=1 tookModule=1 tookData=1 leftVariant=1 leftModule=0 leftT1=1 sample=gear.photon_lance.mk1.fine.tpl1`；自身错误0。最终哈希DLL`77D97A690CC65B2149907101E31FA2DA8C9B933FD493481D7AD3C2A3F50052D0` / Core`A04CAF24E4A928DF31F7B9478626441BB41F8FF5F7319D82B510CBEB59C835B4`，已退出。此检查证明库存API合同，但真实机器实体Update/存档仍未验收，不算完整闭环。

- 新增 `src/Atelier-Icarus/CalibrationStation.cs`：克隆原版小型储物仓2101为可制作的“炼金校准台”，挂DSPCore `CoreFactoryComponent`；仓内未校准模块+校准数据(+传说首领源质)按3–6秒进度消耗并随机产出合法变体回仓；RNG/进度/完成数可持久化。
- 制作配方：钢材8+电路板6+处理器2+玻璃4 → 校准台×1（Assembler 3s，可手搓，挂科技1001，稀疏格3405）；建筑在唯一Atelier页的row8/col29，BuildBar category4,row5,index9。
- 实机v0.6.0 PID26320：`stationId=9658; modules=5; data=6; variants=180; bossEssenceId=9416; stationRecipe=9163@3405 time=180 hand=True; ready=true`；本MOD自身Warning/Error=0。DspBridge目录items498/recipes327/models696/techs361。Core测试 **460 passed**，编译0警告0错误；哈希 `8A256818C7D879EBC7FD7FC4A3B69F4328631509DE705C6F5F4370F64124ECAE`。
- **验收边界**：目前只完成组件/建筑/配方注册与运行时符号解析；尚未真实手搓、放置实体、装入材料等待并读回变体；未接电力耗电门槛/TWK02定向模板/进度UI；存档往返未测。详见 [docs/CALIBRATION_STATION_v0.6.md](docs/CALIBRATION_STATION_v0.6.md)。
- 上轮标签压缩成果（6→1）、Seedream全量图标（238/238，41/41，219节点绑定）、238物品+15装配配方基线仍保留如下。

## 0. 本轮成果：标签栏 6 → 1（用户要求“试着压缩到1–2个”）

- 实机对照截图（2560×1600真实窗口）：
  - **改前 v0.4.0**：合成器分类栏有6个MOD标签（材料/火力/生存/机动/凭证/装配），见 [改前全图](docs/ui-v0.4-replicator-before.png)、[改前裁剪](docs/ui-v0.4-replicator-before-tabs-crop.png)。
  - **改后 v0.5.0**：只剩唯一自定义标签 **“炼金工房”**，原生栏为 `物品 / 建筑 / 炼金工房 / 熔炼 / 化工`，见 [改后裁剪](docs/ui-v0.5-unified-tab-row-crop.png)、[选中后的面板](docs/ui-v0.5-atelier-tab-selected.png)。
- **实现方式**：
  - 实证DSPCore `PickerRuntime` 动态扩列，不是原先假设的81格硬上限：238物品全部放同一 `TabSlot3`，按 **30列×8行** 排布。第1行材料/校准/中间件30，第2–7行装备180，第8行关键道具28；解码 max row0=7、col0=29，无负格/越界/重复。
  - 物品与配方分属独立原型表但共享同一个Atelier Tab；不再调用多次 `mod.AddTab`。`AtelierRecipeCatalog.BindSharedTab`复用同一slot，配方不再独占第6/8号标签。
  - 15条配方放入经实机配方快照核实的无冲突稀疏格：`3410–3413,3415–3417,3508–3512,3515–3517`。首次尝试3101..3115产生11条与MechDawn的Recipe duplicate告警，已定位并修复为 **0 duplicate/0 own warning/0 error**。
  - 标题改为“炼金工房 / Atelier Icarus”；图标使用Seedream衍生最终图。代码在 `ContentRegistration.cs` / `RecipeRegistration.cs` / `Plugin.cs`。
- **验证**：
  - 实机 `Loading [伊卡洛斯的炼金工房 0.5.0]`；`Content: registered items=238 pages=1 tabs=atelier-materials=3 recipes=15 recipeTab=3 finalArtItems=238/238 embeddedFiles=104 talentArt=41/41 boundNodes=219; stage=UNIFIED-UI.`
  - DspBridge：238/238物品、238唯一格、全部page3；行分布 `30,30,30,30,30,30,30,28`；目录items497、recipes326。
  - 238条item+15条recipe `Applied Data proto`；PostLoad配方输入/输出/时间/手搓/图标解析和`tech1001_attached=15/15`保持；图标/图集告警0，gridIndex重复0，本MOD自身Warning/Error 0。
  - 离线测试 **458 passed / 0 failed**；插件Release **0 warnings / 0 errors**；本地/部署哈希一致：
    - `Atelier-Icarus.dll` 2,143,232 bytes，SHA256 `8C61291A3BFC52FA6194297808C6E82BEFF22503AFEAE5AA7558C27D751EDEEA`
    - `Atelier-Icarus.Core.dll` SHA256 `E885085ED5562B7A473838547D20C6866CD02B9F2691158438605CAB09E9ACF2`
  - 验证后已优雅退出，归档 `DSP-MPD-runtime-debug/logs/LogOutput-20261219_131944-final-pid27944.log`。
  - 详细报告：[docs/UI_UNIFIED_TAB_v0.5.md](docs/UI_UNIFIED_TAB_v0.5.md)；证据 `docs/runtime-unified-tab-v0.5-lines.log`、`docs/catalog-v0.5.json`、`docs/content-catalog-ours.json`、`docs/dspbridge-health.json`。
- **兼容注意**：DSPCore自动从slot3分配自定义Tab；MechDawn等旧式MOD使用raw 3xxx页的配方会也在原生页面按页号显示。本模组自己的配方无注册格冲突且点击我们标签可在面板看到我们的Seedream物品图标，但该页不是独占的。DspCore未提供公开指定高位slot的API，未冒险修改其它MOD可访问性；彻底隔离需后续兼容层/DSPCore支持。普通主库存不显示这些自定义投射标签；30列自动选器布局通过源码规则+DspBridge验证，未人工逐格点选UIItemPicker弹窗。

## 1. 已完成的既有基线

### 1.1 Seedream 5.5 全量图标（v0.4.0，已实机验证）

- 实际模型 `doubao-seedream-5-5-261028`；无5小时限额，无静默降级。
- **物品原画73/73 + 科技主题原画41/41**；每张结果记录success，全部为真实Seedream生成。
- `Assets/Icons/` **104张80×80最终PNG**：45装备稀有度成品覆盖180变体（15原画×本地稀有度装饰）＋30材料/中间件＋28关键道具＋1派生页图标。`Assets/TechIcons/` **41张80×80主题图**。
- **238/238物品使用最终图**；**219/219天赋节点有明确图标绑定**（战斗195+炼金24）；40种主题服务节点，第41张`tech_crest_alchemy`为炼金分支页头徽记，全部41张注册。
- [图标管线](docs/ART_PIPELINE.md)、[物品联系表](assets/item-icons-contact-sheet.png)、[科技联系表](assets/tech-icons-contact-sheet.png)；旧占位图仅在`assets/placeholder-icons/`备份，不参与最终嵌入。

### 1.2 纯逻辑Core与离线测试

- `Alchemy.cs`：成分码解析/旋转镜像/盘面/覆盖/连结/命中/满行列等。
- `TraitsAndQuality.cs`：16条精髓特性/融合去重/深度1,2/品质全公式/上限与额外产出。
- `Talents.cs`：炼金17普通+7关键；战斗三系156普通+468级、39关键；两币/专精/星契同分支3次/装备只加战斗普通节点≤3/每5级额外+2/旧科技折算0。
- `Equipment.cs`：180变体/校准规则/五槽Loadout/15条装配链定义与来源标注。
- `Loot.cs`：精英/Boss保底、互斥用途、幂等与轮转。
- 离线测试 **458通过**；所有验证为设计逻辑，不是实际玩家侧战斗效果验收。

### 1.3 DSPCore内容注册

- **物品238项**已实机注册：原定228 +10装配中间件；普通固定Material，装备堆叠1、其余100，Title/Description中英文。
- **装配配方15条**：5基底各基体→控制核心→未校准模块；原版制造台Assemble/可手搓/挂科技1001；PostLoad解析全部输入输出。主炮基体/核心/末段输入与时间来自v0.4原文；其余四槽原文未给最终数值，已明确标 `project-completion`，见 [配方设计补记](docs/recipe-design-v0.3.md)。
- 运行入口 `Plugin.cs` v0.5.0，GUID `com.ateliericarus.mod`；SaveAuto、Interop、`DataPostLoad`诊断；BepInEx原生加载。

## 2. 尚未实现（目标仍 active）

- **校准台建筑/自定义RecipeType/随机校准组件/存档**及首领源质实际消耗；装备变体与校准数据虽已存在，当前不能通过玩法产出变体。
- **炼金工坊建筑/界面/自管库存/自动调合/炼金配方与V/M/S素材**；核心仅16条精髓特性，未导入全量最终数值。
- **升级标签四分支UI**：41主题图标与219绑定及完整节点中文名/效果已备，但无绘制/点击/专精/重置/两币状态接线。
- **旧机甲科技替换/属性还原/五槽玩家侧补丁**：尚无Harmony受控补丁；当前装备仅Material物品，无实际装备槽与战斗效果。
- **真实掉落Interop发奖/入包/外部战斗联调**；SaveAuto真实存读往返未验收。
- **配方实机手搓验收**：已挂科技1001且原型/注册完整，实际新档在UI手搓与材料扣/产出回包尚未截图验收；旧测试档不自动回填新配方ID。
- 多人、全量数值平衡、透明底图标与发布打包未做。

## 3. 下一步

1. 继续校准台与随机校准闭环，用真实新档验收解锁/配方可访问性。
2. 炼金工坊界面/库存/配方与两币天赋事件接线；升级页UI使用已绑定图标。
3. 旧科技新档替换、属性可逆写回、五槽玩家侧效果；真实掉落/存档联调。
4. 如继续UI优化，可调查DSPCore是否可安全提供高位专属TabSlot以避免raw page3第三方配方共显；保持已达成的1标签成果不回退。


> **第35–36轮更正（通过）**：真实磁盘loot持久化/跨进程幂等最终PASS。Export诊断证明同一State写入`wheel=1 accepted=1 recent=1`；PID36924从磁盘读回`liveRecent=1 contains=True`，重复persist-loot-1返回`accepted=False duplicate=True delivered=0`，背包三件未再增加，`LootPersist VERIFY-PASS`后清理。此前仅凭initializedFalse误判为默认State已更正（Seed早于首次初始化导致点未授予，与loot无关）。Export/Import/Reset统一RuntimeTalentState。Final DLL `5092DED76A2D4C821E1E6D8183AD08EAB93A866DF99319DAC20EDC516424F3DC`(2,243,072B)，Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；483 tests/0警告0错误，全调试开关false，游戏已停。证据`docs/runtime-loot-persist-verify-fixed.log`。注意r33测试档已声明受污染并清理，仍需干净档最终验收；完整MOD未完成。


> **第39轮进展（三系战斗后端）**：新增`talent.combat.allocate/unlock`；实机`CombatTalentTest PASS`——火力普通节点分配3+1级共享点10→6；缺启明灵露#10192拒绝；真实背包补1枚后解锁`CK-fire-5-0`（Fire row5 共通）只扣1且不扣点；重置返4点清rank但保留已解锁关键；finally恢复点0/ranks0/unlocked0/库存0，自身错误0。最终DLL `BF194471F8F981D05276E89045355E54B3FE53D56665475784525A39A327F43F`(2,249,728B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；Core486/0，0警告0错误；开关false，游戏停。证据`docs/runtime-combat-talent-selftest-v0.7.log`。仅为火力row5后端实测，不等于三系全行/专精/实际战斗效果或UI完成。


> **第40轮（未通过，非功能成果）**：扩展战斗专精链row10/15/20/25自检在准备凭证时`cannot seed combat voucher for test`中止，未到规则断言；finally恢复State，点位0但其他凭证可能残留，r33档仍不可信。开关false/游戏已停；当前DLL `C1374D5AE7010101439212565F37234DCF7FF6586A310DAC617ABE1CF25AACF4`含默认关闭测试。第39轮row5 PASS仍有效并转存`runtime-combat-talent-row5-v0.7.log`；下轮用干净新档重做深链及逐项回滚，不能将Core覆盖当实机专精通过。


> **第42轮（仍未通过）**：尝试仅在战斗自检内临时给玩家package扩容+16并finally回滚各战斗凭证/恢复size，但首次AddItem仍非1，异常中止于凭证准备，未到row10/15/20/25断言。确认不能简归因容量；r33档仍污染/不可信，开关false，PID17684停止。无新已验证玩法。


> **第43轮进展（修正第40–42轮失败记录）**：扩展三系战斗专精深链实机 **PASS**。为测试临时扩容+16并在finally逐项回滚全部战斗凭证基线/恢复size；火力8普通节点各3级共24点（80→56）；真实背包凭证解锁row10 CK-fire-10-0、row15 CK-fire-15-0（星契各1并设专精0）、row20 CK-fire-20-0（第3枚同分支星契）、row25 CK-fire-25-0（冠冕）全成功；关键不扣点。重置返24点回80、普通rank8→0、专精清、5关键保留。RESTORED points/ranks/unlocked/dawn=0，自身错误0。Final DLL `6B208FEC20CBCA779240B816A4947C8942EDE0EF6BBBA2DA8523FEFA0EEFED87`(2,252,288B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486 tests/0警告0错误；开关false，游戏停。证据`docs/runtime-combat-talent-deep-v0.7.log`。仅火力正链，不代表全三系/负向专精/UI/实际战斗效果或干净新档验收。


> **第44轮进展（只读状态+往返）**：新增`talent.combat.status`；实机CombatTalentTest PASS（Fire spent24、五关键、专精0、56点；AIC2内存Export/Import一致；重置返24→80、Spent0、专精-1、关键保留），finally恢复，错误0。最终DLL `E279A5749609FE5BCF14F6F51B2BE816D33386E7D2AB7F1E9E2478BBF4ADE718`(2,254,848B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486 tests/0警告0错误；开关false，游戏停。**归档限制**：直接启动后的最终归档`LogOutput-20261219_204146-final.log`仅前缀、未含自检行；完整输出需标准重启重取证归档，不能把当前归档当完整证据链。仍无UI/实际战斗效果/大范围系统。


> **第45轮（补全归档，无产品变更）**：标准dev-loop PID39404完整归档`LogOutput-20261219_204603-final-pid39404.log`2,506,376B；提取`CODEC-ROUNDTRIP-PASS fireSpent=24 specialization=0 unlockedKeys=5`、整体PASS含statusOk/afterStatusOk/deepResetOk/RESTORED；hash仍`E279A5749609FE5BCF14F6F51B2BE816D33386E7D2AB7F1E9E2478BBF4ADE718` / Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`，486/0，0警告0错误，开关false，游戏停。第44轮短归档保留历史，证据链以`docs/runtime-combat-talent-status-codec-v0.7.log`+完整final为准。仍无新玩法，完整MOD未完成。


> **第46轮进展（负向专精实机）**：扩展战斗自检PASS（PID27796，完整归档`LogOutput-20261219_205017-final-pid27796.log`1,096,514B）：专精0后错误分支row15/row20均被拒`consumed=0;voucherRemains=True`（两枚真实凭证均未耗），重复row10被拒`already_unlocked`，点数56/专精0不变；随后重置返24→80/专精清/关键5保留，codec往返PASS，RESTORED并逐项扣回全部测试凭证。最终DLL `064B81A563269284714C14F38379C6F24F736B6D54EF09D3A8CD9E5B7B04B8C8`(2,255,872B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0，0警告0错误；开关false，游戏停。证据`docs/runtime-combat-talent-negative-v0.7.log`。仅Fire规则验证增强，无产品新功能/UI/实际战斗效果，完整MOD未完成。


> **第47轮进展（首个可交互UI原型，非定稿UI）**：新增F9 Unity IMGUI浮层`PrototypeUpgradePanel`（默认启用隐藏），真实按键/前景点击PID38284：显示1点/0rank；点Alchemy TW04+1→`ok=allocated rank1 pointsLeft0`截图刷新；Reset两步确认→`ok=reset refunded1 points0→1 ranks1→0`，自身错误0；完整归档`LogOutput-20261219_205920-final-pid38284.log`14,973,593B。Final DLL `1BFF8A3D25D795F95175D25338D2E94CC8DC24950EDEC874ACED6100302240C1`(2,261,504B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0，0警告0错误；Debug selftest全false。报告`docs/UPGRADE_UI_PROTOTYPE_v0.7.md`三张截图。**不是定稿原版科技页四分支升级页**：F9临时入口、背景串字、英文基础控件、无完整节点/图标/关键解锁/实际效果，下一步必须重做正式UI。


> **第48轮进展（原型打磨+UI真实驱动战斗分配）**：IMGUI原型改不透明深色背景/自绘标题/`Last action`反馈，修第47轮文字透底。PID41560真实F9+CUA点击：Fire r06.c0 +1→面板points1→0、FIRE spent0→1、`Last action ok=allocated;node=combat.fire.r06.c0;levels=1;rank=1;pointsLeft=0;tree=fire`；Reset确认→面板恢复points1/FIRE spent0、日志`ok=reset;refunded=1;...normalRanksAfter=0`；自身错误0。完整归档`LogOutput-20261219_211224-final-pid41560.log`18,093,461B；截图与日志见`UPGRADE_UI_PROTOTYPE_v0.7.md`。Final DLL `8AC1CC593D9AB113B38DCD96F0C694A08947D706DB897485A4A20F13BEB91926`(2,262,528B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0，0警告0错误；Debug selftests false、原型UI true；游戏停。**仍是英文调试风F9浮层，非定稿原版科技页升级页；缺完整节点/图标/关键解锁/专精选择/实际效果。**


> **第49轮进展（原型关键按钮负向反馈）**：F9原型新增8关键尝试按钮（TK01/TK02/TK03/TAK01/TAK02/TWK01/TWK02/Fire CK-5）。PID40700真实点击（原目标TWK02位置实际命中TWK01）→面板/日志`error=missing_key_item;node=TWK01;item=key.alch.auto_gear#9867;have=0`；点击Fire CK-5→`error=missing_key_item;node=CK-fire-5-0;key.combat.fire.dawn#10192;have=0`；点仍1、spent0、key0，自身错误0。完整归档`LogOutput-20261219_211831-final-pid40700.log`6,831,423B；DLL `6A6A58E216F24773E3FF7DB3A12E3B0B700554EB9186B95A89BA597CA474C3D7`(2,263,552B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0，0警告0错误；Debug selftest false、原型UI true。仍仅负向缺件反馈，关键正向UI/专精选支/全节点/图标/原版升级页未完成；大范围玩法缺。


> **第50轮 / 停止开发冻结**：F9原型新增`ResetPreviewText`，真实UI Fire分配后重置确认页预览`+1 ordinary point(s); 0 specialization(s) will clear; 0 unlocked key(s) stay unlocked; consumed key vouchers are NOT returned; legacy conversion0`。未点击确认即停止；最终归档`LogOutput-20261219_213105-final.log`20,512,552B、`_lastexit_.dspcore`31,038B mtime21:30:08、日志`EXPORT initialized=True points=0`；当前测试档为points0/Fire普通rank1。Final DLL `B7CC0D7B8F79216DE8ABA172C467A6DB1DAEB0C17D13E3C0FB2BBC9F90E1C28F`(2,264,064B)；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0，0警告0错误；游戏已停/自动目标paused，不再开发。完整审查见`docs/FINAL_REVIEW_SNAPSHOT.md`。


---

## 2026-12-19 第62轮：v1.2 天赋原生科技化重新启动（用户最新设计修正）

> **旧“停止开发审查快照”中关于天赋/F9/内部TalentPoints的结论已被本节取代；校准台/图标/单标签/装备/掉落等真实证据不受影响。** 最新权威规范：`docs/TALENT_TECH_REDESIGN_v1.2.md`。用户明确：升级定量发放可消耗天赋点物品；天赋是原版科技页升级标签的原生科技节点，通过机师手动研究消耗物品逐级解锁，不开外部窗口；普通节点是可多次研究的低封顶多级科技（默认封顶5）；装备/临时加点可让有效等级超过基础上限（5+2=7），不写回原生等级；新号段承载全部节点并处理旧科技隐藏替换。

### 已完成（本轮）
- 文档先行：新增v1.2修正案，旧F9/TALENT_BACKEND/UPGRADE_UI_PROTOTYPE与DESIGN_CONFORMANCE顶部均标“已被取代”。F9原型配置默认false、cfg也false，不再作为玩家路径/不再实机使用。
- **原生科技Spike真实注册成功**：独立物品`talent.point`（普通Material，暂用现有图标占位）实机运行时`#9139`；原生科技`talent-tw04`（分装增效）`#9000`：`page=1 Upgrade; IsLabTech=false; Level=0; MaxLevel=5; HashNeeded=120; Items=[9139]; ItemPoints=[30]; Published=true; IsHidden=false`。来源`AtelierTalentTechRegistration`。
- `MechaLab`目标版机制已查证并写入设计：非实验室科技由机师手动研究从背包消耗`Items`、按`ItemPoints`/hash推进；当前参数每级应消耗1件，不注册研究矩阵。
- Core新增`TalentTechPolicy`并添加7断言：每级1件成本；`EffectiveCombatNormalRank(5,5,2)==7`、卸装回5；装备贡献独立限幅0..+3；未研究装备不激活；超过MaxLevel的基础先夹回；炼金只用基础等级。
- 回归：**493通过/0失败，0警告0错误**；最终部署一致 `Atelier-Icarus.dll`2,269,184B SHA256 `79AFEE4B342603961ECD50D42A994FBBAF14246D1E56495DD4B90AA20D7DCFF3`；Core63,488B SHA256 `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`。当前cfg所有Debug selftests false、`PrototypeUpgradePanel=false`。
- 真实UI部分证据：科技页按T可见，前景点击切到原版「升级」标签成功；截图`docs/v1.2-native-tech-vanilla-technology-tab.png`、`docs/v1.2-native-tech-upgrade-tab-spike.png`。**首屏尚未定位到TW04节点**，未验证新节点可见性/手动机师研究消耗/升级。

### 尚未完成（下一步紧跟）
1. 定位/调整TW04布局坐标，截图证明原生科技在升级树可见可点；排查是否被原版升级节点覆盖或视野外。
2. 通过正常升级发件/临时测试把真正`talent.point`发进背包；在原版科技UI实际启动研究完成1级→核对物品-1、`TechState.curLevel=1/max5/unlocked=false`；再研究直至5级完成、失败资源不足不入队/不扣。
3. 全量219 canonical `TalentArtBindings`映射到9000号段（先验证冲突）；战斗普通/关键节点；行列/专精/前置原生约束；旧206科技隐藏替换Spike；全量节点同屏布局。
4. 把发点改为真实物品发放、事件幂等/背包满处理；装备加成来源/越级UI与实际效果接入；淘汰旧TalentPoints/NormalRanks主路径。
5. 原生研究/持久存档回归，校准/炼金/战斗效果仍为未完成大领域。


### 第63轮/Goal Round51：原生科技手动研究探测（未通过，不计完成）
- 加入默认false的`TalentTechSpikeSeed`与`OBSERVE`真实背包/原生TechState观测；修配置重复键后PID42392发件成功`SEED added=1 inventoryCount=1`。随后`TechState`由旧档缺项占位max0/hash6000000变max5/hash120，背包数量1→0，但`curLevel0/hash0`未推进；不能证实手动研究成功，旧档保存非干净新档是最大环境阻塞。
- 最终DLL `109927A9A7B9E9E65536EE9E8E9FC8723453868DA2024810382465407BE300FE`(2,271,232B)，Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误；所有Debug selftest/Seed false，F9原型false，游戏停。证据`docs/runtime-talent-tech-manual-seed-v1.2.log`、详§10`docs/TALENT_TECH_REDESIGN_v1.2.md`。下一轮必须干净新档实机手动研究，不在旧污染档反复发件。


### 第64–65轮 / Goal Round52–53（原生研究探测仍未通过）
- 查清旧档过早SEED消失是存档后段重置背包，不是研究消耗。把测试发件延后到稳定`gameTick>3600`后，真实背包`talent.point#9139`保持1件、`TechState(9000)=0/5 hash0/120 currentTech0 labPoints0`；不是自动研究。
- TW04从重叠/视野外位置迁至原版升级页空行`(9,33)`。真实前景点击成功切入升级标签并见原版节点网格（`docs/v1.2-native-tech-upgrade-tab-confirmed.png`）；迁后TW04可见截图/真实点击手动研究仍缺。重启旧档奖励物品不保留，稳定观察缺省占位。
- 最终DLL `FA587EB3A6023A96C56E3D8B939CAFF2B977919E9A3991FE33A3A48A03E0C840`(2,272,256B)，Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误；Seed/F9/Debug全false，游戏已停，归档`LogOutput-20261219_235939-final-pid40868.log`。下一轮真正新建干净档验证原生TechState与手动研究闭环。


### 第66轮 / Goal Round54（TW04可见通过；手动研究仍未通过）
- 稳定初始化原生零进度状态并真实入包1件后，PID16472真实`升级`标签首屏可见TW04“分装增效”卡片/图标，截图`docs/v1.2-native-tw04-visible-upgrade-v1.2.png`；观测`curLevel0/max5/hash0/120/inventory1/currentTech0/labPoints0/researchPower360000`。
- 点击后物品再次1→0、researchPower360000→300000但`currentTech0/labPoints0/curLevel0/hash0`，未证研究入队/完成；临时注入旧档不可作为正证。最终部署DLL2,273,792B `A34263468E230A3C4CE0E99F0A909F3182A19C456FF4DED70B936DC3F4A0344B`，Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误；Seed/F9/Debug全false，游戏已停，归档`LogOutput-20261220_001334-final-pid16472.log`。下轮实现正常物品发点路径并新档闭环。


### 第67轮 / Goal Round55（原生手动研究一级实机通过 ✅）
- 新增正常初始发件：AIC2字段`talentPointItemInitialized`；稳定后真实背包`AddItem(talent.point,1)`成功`INITIAL-GRANT added=1 inventory1 idempotenceMarker=true source=normal-plugin-grant`，不写curLevel/hash。
- 原版升级页真实点击TW04「分装增效」可见节点（Position9,33）→详情“研究消耗天赋点1/数据量120哈希块”→前景点击启动→观察器`currentTech=9000 queue[9000] labPoints9139 570→...→0 hashUploaded101→...→118→120→curLevel 0→1 hashUploaded归0 hashNeeded120 inventory0`。截图ready/after；完整归档27,035,681B。
- 最终DLL2,274,816B `70477E92A620499E7A02DD7848E4072DE84F304AAA562B55D47A3C4F2FF4F077`；Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误；Seed/F9/Debug false，游戏停，归档`LogOutput-20261220_003031-final-pid47368.log`。
- 已证明：正常发1件真实天赋点→原版UI手动研究→原生机师实验逐tick消耗→一级curLevel1。仍待：额外发点至5级/unlocked/上限拒、升级物品发件幂等、读档不重复发、全量原生节点/旧科技替换、装备越级接入实际效果/UI树布局。当前测试档TW04已1级。


### 第68轮 / Goal Round56（逐级1→5实机✅；封顶unlocked=False待修⚠️）
- 更正：直接启动加载旧`_autosave_0`导致重复发件假象；强制停止后显式`StartGame(LastExit)`得到原生`curLevel1`、背包0、AIC2标记true且**无新INITIAL-GRANT**，初始发件幂等及原生等级持久化通过。
- Debug count4仅在LastExit重载完成后发；真实原版UI反复点TW04启动/确定，原生curLevel1→2→3→4→5，每级库存天赋点4→3→2→1→0，hash0→120并清队列；无错误。但最终`curLevel=5,max=5,unlocked=False,currentTech0,queue[]`，与目标版AddTechHash仅在curLevel>=max开始时置unlocked的分支一致；有限MaxLevel封顶完成语义需下轮修正，不能宣称unlocked通过。
- 最终部署DLL2,274,816B `CCFA1AA3394CC996B28B4739E2975F182C2B9A19D4BA4786F6FF1D54D5666C9B`，Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误；所有测试开关false，游戏停，归档`LogOutput-20261220_010130-final-pid42872.log`32.7MB。当前测试档TW04 curLevel5/unlockedFalse/点0，非干净新档。


### 第69轮 / Goal Round57（满级语义/封顶守卫实机通过 ✅）
- 更正第56轮：原版多级科技达到MaxLevel时自增分支不置unlocked；满级以`curLevel>=maxLevel`判据，原版UI实机显示`分装增效（5）/等级5`，显式LastExit恢复等级5/库存0。
- 新增Harmony `TalentTechCapPatch`只对Owned talent tech在CanEnqueueTech/CanEnqueueTechIgnoreFull满级返回false。PID13388加载5级后Debug追加4点，真实点满级“启动”无入队/无扣料，保持inv4/currentTech0/labPoints0，own errors0；随后强制结束不保存Debug点，保留已存5级/库存0档。证据`raw-LogOutput-capguard-debug4-unflushed.log.txt`、`runtime-talent-tech-cap-guard-v1.2.log`、截图`v1.2-native-tw04-level5-capped-guard.png`。
- 最终DLL2,276,352B `A4BCBE677409D4BB16AD8B0BECACCDFA8EF3498E244000925B5A36A718F6532A`；Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误；所有开关false，游戏停。仅TW04单节点，下步发点经济/全量映射/关键/旧科技/装备越级/实际效果。


### 第58轮 / 2026-12-20：按DSPCore配方页签/GridIndex规范整改 ✅
- 完整阅读规范438行；盘点源码TabSlot注册/静态格表/生成文件/DataPostLoad后期读取；修正3处裸int/非法列：`RecipeRegistration`改`.Grid(tab,...)`、校准台改`.Grid(sharedTab,...)`、删除`RecipeGridIndex=3405`与`RawRecipeBuilder`旧名/宽17列表；统一16条格表全在1..8×1..14稀疏唯一。物品Item Grid另表，不套Recipe 14列约束。
- 最终部署DLL/本地一致 `B3440DFE58A01B7930D5566C8555352D5D292C2A2DC3D7CEDE36FAC1B3B2C780`(2,281,472B)，Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0、0警告0错误；PID47808完整归档`LogOutput-20261220_020326-final-pid47808.log`71,931,584B；全Debug/Seed/原型开关false，游戏停。
- 实机`[RecipeTabs] tabSlot=3;tabId=atelier-materials;oursChecked=16/16;expectedCells=[3104,3107,3112,3202,3212,3313,3405,3410,3412,3506,3509,3511,3608,3610,3703,3714];pageRecipeCount=96;pageDuplicates=0;allRecipeDuplicates=15`。PostLoad逐条最终GridIndex与表完全一致并断言无后期覆盖；最终snapshot327条证实16条全在目标动态页、范围合法、自己无重复。DSPCore `duplicate=0`；`tabMissing=80`全为MechDawn raw、提及本MOD=0。全表既有重复组不含本MOD。
- 真实原版合成器切“炼金工房”页签，点击实测r1c4(原生约1511,564)显示“（公式）主炮基体/制造台/4s”，输入#1101×20+#1104×10+#1105×5；证据`docs/v1.2-recipe-tabs-own-main-cannon-r1c4-selected.png`及crop、`docs/v1.2-recipe-tabs-atelier-page-after-refactor.png`。r7c14 station tooltip未稳定捕获不算点击命中，其最终值由PostLoad/snapshot证明。旧raw MD共显同一numeric page属规范§4.3/8兼容边界，不宣称独占。详见`docs/RECIPE_TAB_GRID_AUDIT_v1.2.md`。


### 第59轮 / 2026-12-20：真实等级发点物品后端实机PASS
- `TalentTechPolicy.ItemsForLevelTransition`+AIC2 `talentItemLevel/pending`；Interop `talent.items.level`向真实背包发`talent.point`；满包pending每60tick重试（未实机满包注入）。
- PID48872 `TalentItemLevelTest PASS`：非法0拒；1→5发6件inventory0→6；重复5→5发0库存不变；降4拒；5→50发63件inventory6→69累计69（加初始1=70）；`legacyWalletPoints0`；finally移除69件恢复itemLevel1/pending0/inventory0，随后正常INITIAL-GRANT added1 inventory1。归档`LogOutput-20261220_022717-final-pid48872.log`3,207,252B。
- 最终DLL2,286,080B `1A1D32C03B6FF88936492A56AC79505A3AC645FDD2C94AADA9985DA604492304`；Core63,488B `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；自检false，游戏停。证据`docs/runtime-talent-item-level-grant-v1.2.log`、v1.2§16。仍无真实XP/升级事件源、无全量219科技、无装备越级实际读取/旧科技替换。


### 第60轮 / 2026-12-20：旧机甲206科技停用后端实机PASS；升级页UI替换未取到
- `DataFinalFixes`调用`OldTechReplacement.Apply`：page1 [2100,9000)非Owned共206条(idMin2101/idMax6106)设Published=false/IsHiddenTech=true/UnlockFunctions+UnlockValues空。实机PID42604日志PostLoad复核hidden206/stillPublished0/stillWithUnlockFunctions0；普通page0 Tech1001仍published；Owned TW04仍published/hiddenfalse；自身错误0。
- 未取到原版升级页截图：点击后仍“科技”高亮/视图缩放；不把字段验收冒充视觉替换。旧档已解锁/已写Mecha收益不清除，不支持旧档；仍需新档无旧效果与UI截图验收。
- 最终DLL2,288,640B `9599D226371298DC971D031F722059DBFDCC5413CF7AE7C6E21D8ABD2CC18DEC`；Core63,488B `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；全部测试开关false，游戏停；归档`LogOutput-20261220_023423-final-pid42604.log`8,208,569B。证据`docs/runtime-old-tech-replacement-v1.2.log`。


### 第61轮复验（旧科技替换UI仍未通过）
- PID46176同构建重启：T后截图仍“科技”高亮；点击只变科技树视图，未切到升级页；无自身错误。原版UITechTree tab setter无直接按隐藏tech禁用证据，需稳定输入/状态诊断。保留法规结论：字段停用通过，但视觉替换/新档无旧效果/其它MOD隔离验收未过；最终DLL `9599D226371298DC971D031F722059DBFDCC5413CF7AE7C6E21D8ABD2CC18DEC`未变，495/0，开关false，游戏停。


### 第62轮：原生UITechTree被动诊断（按钮启用确认；Invoke/Force未执行）
- 加默认false `OldTechUiDiagnostic/InvokeTab1/ForcePage`；PID22984真实T后观测`active=True page=0 tab1Interactable=True tabButtonText1=升级 graphGroup1Active=False`。隐藏206旧科技未把升级标签禁用，之前点击仅缩放是自动化输入未命中。
- 尚未运行Invoke/Force，所以TW04在旧隐藏后的实际渲染截图仍缺；真实手工点击待回归。最终诊断DLL2,292,224B `A4FBC91E4E8F437FB0A5F192F3B2E04A1613722D7CE154DB81EB4B2F2EB5845E`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，有效Debug开关false，游戏停，归档`LogOutput-20261220_025357-final-pid22984.log`。证据`docs/runtime-old-tech-ui-diagnostic-passive-v1.2.log`。


### 第63轮：旧科技替换原版UI通过（IsObsolete修复）✅
- 原版按钮`tabButton1.onClick.Invoke()`真实事件驱动page0→1/group1Active；旧仅IsHidden出现206问号占位失败→加IsObsolete=true后重测：升级页只剩TW04“分装增效”图标，旧206彻底消失；普通科技页仍完整。截图`docs/v1.2-old-tech-replaced-only-tw04-upgrade-page.png`；归档`LogOutput-20261220_030034-final-pid27764.log`2,426,675B。
- 最终DLL2,292,224B `C8C8BBCA19CE24EE28C029FF229797D2281D9BA10F09BB86942C055B01EC39B8`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0、0警告0错误；OldTechUi*诊断/Invoke全false，游戏停。通过的是原版按钮UnityEvent+渲染；物理鼠标输入未验、新档无旧收益/其它MOD隔离/全量四分支UI未完成。


### 第64轮：旧科技停用改显式206 ID白名单并最终渲染复验通过
- 删除宽范围[2100,9000)，冻结目标快照34段206 ID（2101–6106）并在构造/Apply/PostLoad校验；不会误伤其它MOD升级页科技。PID29680 `whitelistCount206 hidden206 idMin2101 idMax6106 isHiddenTech/isObsolete true Publishedfalse UnlockFunctions0`，普通科技/ OwnedTW04保持。原版按钮事件page1截图`docs/v1.2-old-tech-whitelist-final-only-tw04.png`仅TW04。
- 最终DLL2,293,760B `4230FF63DC07C87A14A36BFE6C116C6C847E913EEEA23864EE3FE0F49626F1DF`；Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；全部诊断/测试false，游戏停；归档`LogOutput-20261220_030832-final-pid29680.log`。仍非物理鼠标/全量树/干净新档最终验收。


### 第65轮：满包pending恢复自检FAIL（待修）
- 新增TalentItemPendingSelfTest；PID48280真实背包满包上报1→5：`deliveredItems=0;pendingItems=6;inventoryAfter=0`前半通过；移除测试Steel后立即重试仍`pending-still-blocked:6;invReleased=0`，整体FAIL；finally账本恢复itemLevel1/pending0。最终DLL2,295,808B `2E0FB2FDA7EC15374968A6B96A1AE48AD10C7CB7A1F6B6AC7B7F69654BFD6811`，Core不 `9C28B...`；495/0，0警告0错误；自检false游戏停，归档`LogOutput-20261220_031236-final-pid48280.log`。此轮无新通过功能，pending恢复与测试清理需下轮定位，旧档继续污染。


### 第66轮：满包pending挂起→腾格补发实机PASS（更正第65轮失败根因）
- 第65轮失败非pending实现：旧档已满，AddItem填充steel得0未被检出。修正自检临时扩真实package120→132格并记录实际填充10300→满包上报1→5：`awarded6 delivered0 pending6 inventory0`→TakeItem取回10300 remainder0 steelAfter0→Retry返回`PENDING-DELIVERED added6 pending0 inventory6` PASS→finally移除测试点/钢并恢复package size120、itemLevel1/pending0/库存0。
- 最终DLL2,296,320B `40739973DF1D530B0E030E5D88E0D34614C4C263FB9E02E8D2272E58BE98F21A`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；全部Debug开关false，游戏停；归档`LogOutput-20261220_031643-final-pid45820.log`2,683,055B、证据`docs/runtime-talent-pending-delivery-v1.2.log`。验证手动补发与清理，自动60tick重试/磁盘pending读回/真实等级来源仍待。


### 第67轮：满包pending自动Update重试实机PASS
- 新增TalentPendingAutoSelfTest两阶段；PID15648临时扩132格真实填Steel1200→上报1→5 pending6库存0→移除Steel1200后不手动Retry；自动Update 3ticks后`PENDING-DELIVERED added=6;pendingRemaining=0;inventoryCount=6`，`PASS elapsedTicks=3 noManualRetryCall=true`；finally恢复itemLevel1/pending0/库存0/steel0/size120，无错误。
- 最终DLL2,299,392B `AE99E0E631D4CE6BAB5A95504B036A919EADFA9513024CAD708FE781A6CBBF6C`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；全部开关false，游戏停；归档`LogOutput-20261220_032045-final-pid15648.log`2,794,128B、证据`docs/runtime-talent-pending-auto-retry-v1.2.log`。仍只内存自动补发通过；跨盘pending与真实XP源/全量树等未验。


### 第68轮：跨进程磁盘pending验证FAIL（不计成果）
- Seed PID46732日志SEED-READY pass pending6/itemLevel5/talent0/size120，down EXPORT points1；Verify新进程PID46348真实IMPORT/RELOAD后却pending0/itemLevel1/talent1/packageSize144→VERIFY-FAIL retained fields mismatch，未扩容/未补偿/未清理State。跨盘pending仍不通过，需诊断EXPORT/Import字段及实际LastExit。
- 最终DLL2,303,488B `DE4F1E443331D3FB5FE47A9D679F3839EF36DE8D50027EA2B8BB930E7819EA82`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0；全部Debug false，游戏停，归档`LogOutput-20261220_032908-final-pid46348.log`7,291,488B。


### 第69轮：延时Seed仍pass=False，跨盘pending继续未通过
- PID37936晚140s运行：originalSize144 filledSteel4400 removed4400，但Grant delivered6/pending0 inventory1→7，SEED-READY pass=False；填充钢未造出有效满包，未运行Verify。强制结束不保存，LastExit保持03:29:02基线；全调试开关false。最终DLL2,304,000B `5CDF7B43B09FC20BB370E5BBFF6CD0EC22A4220E8431E50849851DAEA3FCD59A`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，游戏停。无新通过功能，需放弃Steel造满包改用可控失败注入/新档。


### 第70轮：跨进程磁盘pending与自动补发实机PASS
- 可控Debug Seed PID46268写`pending6/itemLevel5/inventory1/size144`并down保存；新进程PID42740显式LastExit读回同值，仅临时+8格、手动Retry未调用，生产Update15ticks自动交付6→inventory7、pending0；`VERIFY-PASS`后清理itemLevel1/pending0/inventory1/packageSize144。归档`LogOutput-20261220_034106-final-pid42740.log`2,605,172B，证据`docs/runtime-talent-pending-disk-reload-v1.2.log`。
- 最终DLL2,303,488B `1531DBD29A67A79E51186BEBC83A4356EBA3CE1E545B64339333B3E41DA1573C`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；全部Debug false，游戏停。Seed为账本注入非真实玩家升级源；全量树/实际效果仍缺。


### 第71轮：全量219原生天赋科技注册/布局渲染PASS（结构原型）
- `TalentTechRegistration`重写：TW04保持9000/talent-tw04；其余9001..9218/talent-slug；normal173 page1/max5/耗真实talent.point；key46 max1/只耗专用凭证不耗点；核验219图标/文本/成本解析/前置计数。旧206仍隐藏，自身Warning/Error0。
- UI坐标映射修正：native localX=protoX*114,localY=protoY*48；默认视野protoX~0..35,Y~40..-26。最终战斗x3.5/10/16.5三支±2.6,y38→-26.32；炼金x21.5..28.4四列六行y36..-19。原版按钮UnityEvent切升级页并截图`docs/v1.2-talent-upgrade-native-all219-tree.png`，四分区多行/图标/连线真实可见；诊断全false游戏停。
- 最终DLL2,312,192B `3E998BAD42C263DC81479BE15B8ADC296A52CF945D2C4DDA016BDA6F4DF757D2`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0、0警告0错误；归档`LogOutput-20261220_093606-final-pid48296.log`3,079,694B、证据`docs/runtime-all219-talent-native-tree-v1.2.log`。仅结构/界面原型；实际效果/等级门控/凭证实机/真实XP等未完成。


### 第72轮：原生天赋研究门槛规则+Harmony钩子（只读判定PASS，实拒入队/UI未验）
- 新增Core NativeTalentGate（战斗行点≤已完成普通等级和、15选支/后段异支锁；炼金7关键精确等级/前置）；NativeTalentGatePatch挂CanEnqueueTech/IgnoreFull非Owned放行Owned拒绝。测试发现分支索引二次−1修正；505/0、0警告0错误。
- PID22964只读自检：allowed20/219（17炼金普通+三系row1）；blocked199（7炼金rank+192战斗行点），TW04/TK01/TWK02/战斗行样例符合；mutatedState=false。原生CanEnqueue在基线本身false，未有“通过→被拦截”真实对照；UI原因、真实入队、选支跨盘未验。
- 最终DLL2,316,288B `76EA036285E457FE8E705F627F6733EED09000713EEF55EF9EFB90411950B5FE`，Core66,048B `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；有效Debug全false游戏停；归档`LogOutput-20261220_094951-final-pid22964.log`1,300,999B、证据`docs/runtime-native-talent-gate-v1.2.log`。


### 第73轮：修旧档219缺TechState与Harmony静默未挂；原生差异门槛PASS
- 发现旧`PatchAll` GetPatchInfo null/计数0（Cap也从未生效），改显式Patch四前缀+立即GetPatchInfo校验；最终CanEnqueueTech=2/2、CanEnqueueTechIgnoreFull=2/2。
- 新增NativeTalentStateRepair仅补Owned缺失TechState；PID41076 added219初值；正常down持久化。PID40440差分：row1 gate主动放行true；TWK02与row16清原生Pre后绕过gate=true、gate生效false；calls3 rejected2 bypassHits2，数组/队列/物品未改，restored true。Core505/0。
- 最终DLL2,321,408B `3C5DFA7B8D237B3A5AB335638AB43C8BB90F46D5C5CC0926DF07BAA397CC1641`，Core66,048B `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；0警告0错误，全部Debug false游戏停；归档`LogOutput-20261220_101314-final-pid40440.log`4,689,229B、证据`docs/runtime-native-gate-differential-v1.2.log`。真实点击研究/消耗/效果/UI原因仍待。


### 第74轮：真实原生手动研究普通天赋每级扣1件PASS
- 稳定后PID5360真实CanEnqueue9001=True→EnqueueTech9001 current9001 queue[9001]；MechaLab真实labPoints210→...→0完成curLevel1 unlockedFalse hash0/120；背包注入到10→完成9，净耗1件talent.point（相对原1注入9，日志netPackageItemsConsumed=-8为口径差非负消耗）；恢复state0/queue空/current0/库存1/size144 PASS。
- 启动抢跑、currentTech私有setter异常均为测试问题已处理；旧迭代档每次启动NativeTalentStateRepair仍added219，说明补的原生状态未跨盘持久（新档待真验证）。关键凭证研究/全量效果/XP未完成。最终DLL2,325,504B `19A3A39E9587B1E86222CA417FC259B8E380B81C239850383C7AAAE8AA6DC3BB`，Core `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；505/0，全Debug false游戏停；归档`LogOutput-20261220_105307-final-pid5360.log`7,074,834B。


### 第75轮：发现PreTech/多级未满unlocked冲突（待修）
- 实测第74轮已证curLevel1时unlockedFalse；原生TechUnlocked仅在unlocked true返回true。当前普通PreTech链会要求父节点满级5才解锁下一行，过严并可能使中后段节点在70点预算下不可达；仅靠219注册/布局/差分不足。未改构建；下轮候选为Owned普通TechUnlocked前缀curLevel>=1视为最低解锁，或去普通PreTech仅靠NativeTalentGate，并需实际可达性回归。最终DLL仍`19A3A39E9587B1E86222CA417FC259B8E380B81C239850383C7AAAE8AA6DC3BB`/Core`F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`，全Debug false游戏停。


### 第76轮：普通多级首级解锁修复实测链用PASS
- 显式挂TechUnlocked前缀1/1；重载解析修为[int,bool]避免AmbiguousMatch。PID41940真实研究9001 cur1后摘队列再测：TechUnlocked(9001,false)=True/max=False；row2 gate spent1/need1 nativeIgnore=True；恢复state0后False。证明row1首级可通row2，不要求满5。
- 此跑跨入第2级部分进度hash1/120 labPoints3570装10→8；实际每级扣1仍用前PID5360干净样本。因lab残3570强制停PID41940不保存，配置有效Debug全false。最终DLL2,327,040B `2DA4D5839D083E2175E08CCF3BE97EB55723197546BE8A2C6D8822868B50E81E`，Core`F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；505/0。关键凭证/UI/效果/新档持久未完成。


### 第77轮：关键TWK02真实原生研究PASS（凭证1/天赋点0）
- Debug稳定后临时TW04cur2/TW05cur1满足定稿rank，真实发校准棱镜#9030 1件，EnqueueTech TWK02#9218原版MechaLab完成：cur1/max1，voucher1→0净耗1，talent2→2净耗0，lab0/0；全部恢复cur0、库存1/0、current0、size144 PASS。
- 发现原生关键满级raw unlocked仍False；扩展TechUnlockedPrefix使Owned关键cur>=max有效解锁，复验effective unlocked/max=True。只TWK02实测，临时等级/注入凭证是诊断，不是正常经济产出路径；其余关键/效果/UI未完成。
- 最终DLL2,332,672B `8C6B4F0AEE17066D0F52B636FB5D2E912F7BEA23058D66F4926ADB14E2307A99`，Core`F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；505/0，全Debug false游戏停；归档`LogOutput-20261220_115406-final-pid23332.log`4,655,996B、证据`docs/runtime-native-key-research-v1.2.log`。


### 第78轮：原生等级驱动Core品质公式桥接PASS（只读计算）
- Core新增AlchemyTalentRanks.FromNativeProgress；插件ReadNativeAlchemyRanks读真实techStates.curLevel与有效key。PID35632只读自检TW05原生0→1→2映射ranks0→1→2，QualityEngine输出品质56→58→60每级+2，finally恢复cur0，writesToWorkshop=false。
- 新增Core适配器测试，506/0、0警告0错误。最终DLL2,336,256B `40845CCC940F298015C499346E2467F4D847F220726A4578816C2336D40F62F4`，Core66,048B `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；全Debug false，down归档`LogOutput-20261220_121345-final-pid35632.log`12,489,564B。只读公式桥接，不是工坊/物品品质已生效；其余节点/战斗/产出等仍缺。


### 第79轮：正式NativeTalentSnapshot缓存服务PASS（仍未接实际工坊产出）
- 新增AtelierNativeTalentSnapshot：219原生等级/有效关键签名变化才重算Alchemy并递增Revision；Update维护、Interop talent.native.snapshot只读。自检只读共享缓存，PID46600 REV1基线→TW051 REV2→2 REV3→恢复0 REV4，QualityEngine缓存rank→品质56→58→60，PASS restoredCur0 writesToWorkshop=false。
- 最终DLL2,340,352B `B904FC66DD8E328C3300EE3D8D04403905E81B103EFB90D97E28C645FEED614A`，Core66,048B `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；506/0全Debug false游戏停；归档`LogOutput-20261220_122907-final-pid46600.log`9,520,731B。服务只有自检/查询消费，无实际工坊/物品生产；Refresh每帧构签性能待优化。


### 第80轮：TWK02真实生产消费者定向校准切到原生快照，实机T1–T5定向PASS
- CalibrationStation与SelectCalibrationTemplate改读AtelierNativeTalentSnapshot.Alchemy.TWK02；旧unlockedKeys不再驱动生产。调试夹具临时完成真实原生TWK02(cur1=max1/unlockedTrue)并刷新，初始locked拒绝，gamma选择成功；PID46332真实供电校准台5T全PASS，1140 work ticks、5 outputs、全部template2、wrongTemplateOutputs0，MK/稀有度随机仍变化；恢复TWK02cur0后effectiveFalse/随机模式。
- 最终DLL2,340,864B `9DC255F75F56D7234E1CDFD4753E52AC62E1B87C5B5B79A40F03102CF615CEC9`，Core66,048B `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；506/0、0警告0错误；全Debug false正常down归档`LogOutput-20261220_124021-final-pid46332.log`2,010,670B、证据`docs/runtime-direction-native-snapshot-v1.2.log`。旧TalentBackendSelfTest方向段未迁移；其余效果/实战写回/XP等未完成。


### 第81轮：原生快照刷新降频+读取前同步，定向校准回归PASS
- Update每30tick兜底Refresh，SelectCalibrationTemplate与CalibrationStation定向读前Refresh；PID39836 t1-t5全部template2、workCalls1140、outputs5、wrong0，初始拒绝/最终恢复nativeTWK02False。为性能/时效维护，不是新玩法。最终DLL2,340,864B `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`，Core `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；506/0全Debug false归档`LogOutput-20261220_124417-final-pid39836.log`2,277,623B。


### 第82轮：TW03/TW04纯Core规则与6测试补齐（未接实机工坊）
- 新WorkshopTalentPolicy：TW03 stack+8/rank；TW04自动+rank每10多产1扣10、手动不累计、同事件多结清；纯计算不发放/不持久。新增6断言，总计512/0、0警告0错误。TW01/TW02配置MinTimePct/MinPowerPct值未在定稿找到，暂不猜。
- 本轮未启动实机；只部署Core新哈希66,560B `7E9434DD23AACA759318DC691737A474BBEDBE4A3F46C9B126812484E28DA3A3`；DLL未变 `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`；全Debug false，游戏保持停止。实际工坊库存/自动循环/每建筑progress持久、产出空间上限未实现，不代表实际效果生效。


### 第83轮：TW01/TW02参数化纯策略+正常实机加载新Core
- WorkshopTalentPolicy新增AutoCycleTicks(4%/rank)与AutoPower(5%/rank)，下限百分比由调用方显式传，不猜定稿缺的MinTimePct/MinPowerPct；rank百分比钳制后向下取整（示例下限仅测试）。4条新断言，总计516/0、0警告0错误。
- PID1896全Debug false正常实机：自身Error0、显式前缀2/2+2/2+1/1、Snapshot REV1正常。仅确认新Core加载，不代表TW01/02生产集成；所有TW策略仍未接真实工坊循环/库存/持久。正常down归档`LogOutput-20261220_124949-final-pid1896.log`1,015,893B、证据`docs/runtime-normal-core-load-v1.2.log`。最终DLL `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`未变；Core67,072B `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；游戏停。


### 第84轮：真实原生TW01–TW05→快照→策略链只读实机PASS
- PID24840临时原生ranks[3,2,1,2,1]→REV2→AutoCycleTicks(100,3,minPct50)=88、AutoPower(100,2,minPct40)=90、stack64+8=72、TW04 progress9+2→extra1/rem1、TW05品质58 PASS；inventoryMutation=false/actualWorkshop=false；REV3恢复全0、库存未动。
- 最终DLL2,344,448B `5847A80994A2DCBFF856739182EEAAD969F0D96AA68E4F274A18C9620FCD3143`，Core `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；516/0全Debug false归档`LogOutput-20261220_125437-final-pid24840.log`4,415,391B、证据`docs/runtime-native-workshop-policy-v1.2.log`。只读策略链，非实际工坊/产出；MinTime/MinPower最终配置、持久与效果仍缺。


### 第85轮：更正原生TechState持久误判——LastExit读回219条
- PID30984显式StartGame(LastExit)加载PID24840保存档：先默认档补219→LastExit导入/RELOAD后持续运行无再次Repair added；证明LastExit保存并读回219初值。默认dev-loop加载旧autosave才缺新ID，不是原生保存失败。无源码变更；PersistVerify已恢复false，自身Error0归档1,505,050B。最终仍第84轮DLL `5847A80994A2DCBFF856739182EEAAD969F0D96AA68E4F274A18C9620FCD3143`/Core `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`，测试516/0。真新档/全链仍待，但不再将原生状态持久列为缺陷。


### 第86轮：全部24炼金效果输入字段原生映射实机PASS
- NativeAlchemySnapshotAllNodesSelfTest临时全部17普通不同等级+7关键完成→正式快照REV2→24/24字段correct、mismatches0、inventoryUntouched、actualWorkshopfalse；恢复REV3全0。全覆盖TS/TA/TW、TK/TAK/TWK无错位。
- 仅输入映射验证，无新生产效果；真实工坊/技能等仍缺。最终DLL2,347,520B `6F906D540DA3E9985AAA463AF63E9793D88391AC6AE996A79DDDCDF73A5F4A03`，Core `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；516/0全Debug false正常down归档`LogOutput-20261220_130310-final-pid44600.log`4,703,046B、证据`docs/runtime-native-alchemy-all-mapping-v1.2.log`。


### 第87轮：TW04事务式额外产出纯规则补齐与Core加载
- 新增ApplyBatchCompletionTransactional先发后扣：仓满granted0/progress14保留；有空间2件则granted2/扣20/余14；重试granted1/余4；手动不改/不回调。4新测试总计520/0、0警告0错误。
- PID48548全Debug false正常实机加载新Core：自身Error0、Snapshot REV1正常，down归档1,058,012B。Core67,584B `C37D20E146224E48A974BCAB407CC646453B5B6C95DCBFA553F471181295E1BC`，DLL未变 `6F906D540DA3E9985AAA463AF63E9793D88391AC6AE996A79DDDCDF73A5F4A03`。纯策略未接真实工坊/产物仓/每建筑持久，不宣称实际多发物品。


### 第88轮：TW04每建筑状态容器/导出恢复DTO纯Core测试（未接实机）
- 新WorkshopBatchProgressState独立Progress、自动事务调用、手动不回调、ExportedProgress供未来持久化。2断言：A余1/B手动0；恢复A=1后5次rank2发1余1，原A不变。Core522/0、0警告0错误。未启动实机，插件未变；Core68,096B `126CFB24EEBADB86A68EDF4DBEFBE44B27FB65F79E3ABA6ABCE15F0E86D9A58E`，DLL `6F906D540DA3E9985AAA463AF63E9793D88391AC6AE996A79DDDCDF73A5F4A03`。非建筑/存档/发物落地。


### 第89轮：迁移旧TalentBackendSelfTest方向夹具并实机PASS（兼容清理）
- 自检在旧钱包断言后临时原生TWK02 completed并Refresh，gamma成功；立即恢复+finally兜底。PID34044 `TalentBackendTest PASS`含所有旧负/正向+reset+方向template2；REV1 TWK02=1为夹具、REV2恢复0、REV3基线0；RESTORED points0/TW040/TW050/TWK02False/template-1/库存0。
- 更正旧自检预计FAIL说明；旧backend仍调试兼容非主路线。无新玩法。最终DLL2,348,032B `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`，Core `126CFB24EEBADB86A68EDF4DBEFBE44B27FB65F79E3ABA6ABCE15F0E86D9A58E`；522/0全Debug false归档`LogOutput-20261220_132721-final-pid34044.log`4,686,867B、证据`docs/runtime-legacy-backend-selftest-migrated-v1.2.log`。


### 第90轮：用户决定暂缓TW01/TW02生产接入
- 用户选择保留参数化纯策略，暂不接生产，要求决策项最后集中列出。本轮无源码变更；标准构建仍DLL `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`/Core `126CFB24EEBADB86A68EDF4DBEFBE44B27FB65F79E3ABA6ABCE15F0E86D9A58E`，测试522/0，全Debug false游戏停。TW01/TW02不以示例下限生产；待配置值/舍入口径。


### 第91轮：原生等级＋装备临时加成有效等级纯Core聚合（未实机/未写Mecha）
- 新NativeTalentEffectiveRanks：CombatNormal已研究base>=1→min(Max,base)+min(3,gearTotal)，允许超Max（5+2=7）；gear总上限+3、负忽略；未研究装备无效；炼金/无装备夹Max；Key二进制。4组测试，总计526/0、0警告0错误。旧EffectiveRank base3/夹6仅历史兼容。
- 新Core68,608B `D3AB7F4E452F2031387C4A74D5ED489E0E4F261F42887D46746AFA7B3BF625A8`已部署未实机；DLL未变`57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`；全Debug false游戏停。仅纯聚合，不改变Mecha/伤害/护盾，战斗写回未完成。


### 第92轮：原生基础表＋真实GearCatalog五槽加成→战斗有效等级表纯Core测试
- 新ForCombatNode/BuildCombatNormalTable仅接受战斗普通；真实GearCatalog变体装成EquipLoadout→ComputeNodeBonuses→表：已研究按base+gear≤3，未研究0，无该加成保持base，空装恢复base；TW04非战斗拒绝。3新断言总计529/0、0警告0错误。
- 未启动实机/未写Mecha/未接实际原生156等级或生效公式。Core69,120B `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`已部署；DLL未变 `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`；全Debug false游戏停。


### 第93轮：正式快照接入156战斗普通有效等级表并普通实机加载
- Snapshot refresh纳入五槽loadout签名与GearCatalog有效装备汇总，BuildCombatNormalTable 156节点（原生base+gear≤3）；Interop可查战斗普通/关键。PID12088空装基线：combatNormalEffectiveBuilt156,gearNodes0,loadout空，自身Error0；未在实机装备变化下验缓存，未写Mecha。
- 最终DLL2,350,592B `22C44C0406CA9ED4B278236E40E1A651DA9704EF90D85E1530EFB63B449FCA4C`，Core69,120B `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；529/0全Debug false正常down归档`LogOutput-20261220_142654-final-pid12088.log`4,903,467B、证据`docs/runtime-snapshot-combat-table-v1.2.log`。仍只输入缓存，无战斗属性效果。


### 第94轮：真实GearCatalog装备→快照有效等级+1/卸装回base实机PASS
- 首探r01无真实装备加成FAIL，修为r06.c0并强化Core测试rawGear>0。PID16720临时真实photon_lance mk1 fine tpl0装内存loadout，原生base1→REV2 gearNodes2/effective2（rawGear1）；卸装REV3 gearNodes0/effective1；finally恢复cur0/loadout空REV4。PASS无Item/Mecha改动。
- 最终DLL2,354,688B `9FCE8C7F8451F506E7151BFF5E6D0FD7465F67930A94868F6883B2550A63EFB8`，Core`653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；529/0全Debug false归档`LogOutput-20261220_145159-final-pid16720.log`10,042,864B、证据`docs/runtime-native-combat-gear-snapshot-v1.2.log`。只读有效表，未写战斗字段/未实战。


### 第95轮：换装/查询前即时刷新快照（普通加载验证）
- SyncGearBonuses后立即Refresh；Describe/DescribeCombat查询前Refresh。消除30tick装备缓存窗，不写Mecha。PID33152普通Debug全false加载Error0/Snapshot REV1 combat156 gear0/loadout空，正常down归档384,086B。未通过Host EquipGear实机操作装备，即时刷新未单独实机采样；装备证据仍第94轮。最终DLL2,354,688B `19CA8294BA4698310EF884B71E6E662328A72A16A5A8ECDBA9B19424CB8AE24E`，Core `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；529/0全Debug false。


### 第96轮：真实Host EquipGear/UnequipGear即时刷新正式快照PASS
- 自检改真实Host EquipGear真实photon_lance变体、Host Unequip maincannon，无手动Refresh：原生base1 REV2→装备REV3 gearNodes2/eff2→卸装REV4 gear0/eff1→finally恢复旧gearBonuses0/空loadout/cur0 REV5。PASS hostEquipPath/manualRefreshBetweenfalse。
- 最终DLL2,354,688B `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`，Core`653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；529/0全Debug false归档`LogOutput-20261220_151705-final-pid27836.log`3,954,558B、证据`docs/runtime-native-combat-gear-immediate-v1.2.log`。仍只读有效等级，无Mecha/战斗写回。


### 第97轮：TW04每建筑进度账本Ledger纯Core/内存导出重建测试
- 新WorkshopBatchLedger按buildingKey独立状态、自动事务/手动不动/Remove/ExportSnapshot/FromSnapshot；空key拒绝。2新断言A rank12发1余2、B手动0；重建B rank9发0余9，A仍2；总计531/0、0警告0错误。未启动实机；未接真实建筑/AIC2/Storage。Core70,144B `E0971280ACC9C71CB4E9419633833A84E75901DF657C6204FCDF10C6251C99C4`已部署未加载；DLL `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`未变，全Debug false游戏停。


### 第98轮：第97轮新Core普通实机加载确认
- PID43184普通Debug全false：ownError0，显式前缀2/2、2/2、1/1，Snapshot REV1 alchemy+combat156 gear0空装；正常down归档327,188B。仅加载确认，无新功能/哈希不变；Ledger仍未接建筑/AIC2，战斗未写Mecha。


### 第99轮：收束实现/验收分层状态文档（无代码变更）
- 新增docs/CURRENT_IMPLEMENTATION_STATUS.md并README链接；明确实际生产仅标签/原生研究/旧科技/发件/校准TWK02等，TW规则与战斗有效表多数纯Core或只读；工坊/实际战斗写回/正常XP凭证/新档验收仍缺。目标未完成。最终DLL `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`、Core `E0971280ACC9C71CB4E9419633833A84E75901DF657C6204FCDF10C6251C99C4`；531/0全Debug false游戏停。


### 第100轮：战斗12共通普通节点纯Core百分比修正表
- 新NativeCombatModifiers：12项线性%/有效等级，输入有效等级表（含装备），忽略非共通/关键/炼金。3测试验证32%伤害/+30%盾容量/−40%移动能耗等全部；总计534/0、0警告0错误。仅Core未实机未写Mecha；Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`，DLL未变 `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`；全Debug false游戏停。其余战斗/关键公式未完成。


### 第101轮：12项战斗共通修正接入快照并普通实机加载
- Snapshot新增CombatModifiers缓存/日志；PID7180空基线与空装下12项全0/combat156/ownError0；非零值仅Core测试，未写Mecha/实战。最终DLL2,354,688B `39914DD85534799F4C55A7DB42A3322A232BB7404FD78629335B30E283FB8EA8`，Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；534/0全Debug false归档327,522B、证据`docs/runtime-snapshot-combat-modifiers-v1.2.log`。仍缺实际战斗写回。


### 第102轮：非零战斗共通修正缓存实机PASS（不写Mecha）
- PID26796临时原生fire.r01=2/survival.r02=3/mobility.r04=4→REV2 CombatModifiers damage8/shieldCap18/moveEnergy-20其余0；PASS mechaMutation=false/inventoryMutation=false；REV3恢复全0。
- 最终DLL2,358,272B `A7AE20F29B1E282FF410AD5D7D8C027DC563DC757FADA4814EEB3870716BB686`，Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；534/0全Debug false归档8,796,498B、证据`docs/runtime-native-combat-modifiers-snapshot-v1.2.log`。仅缓存非零实机，未作用实际战斗/Mecha。


### 第103轮：同步权威实现/验收状态总表到第102轮（仅文档）
- 更新CURRENT_IMPLEMENTATION_STATUS：补真实Host换装即刷、含装备有效等级156表、12项共通修正非零实机缓存及“仅12/156普通，不含其余/关键实际公式”；部署基线更新为DLL `A7AE20F29B1E282FF410AD5D7D8C027DC563DC757FADA4814EEB3870716BB686`/Core `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`、534/0、全Debug false。无代码/运行变更，目标仍未完成。


### 第104轮：过期摘要/注释校正并普通实机确认（无逻辑变更）
- CalibrationStation注释/Runtime stage日志更新为真实状态，不再声称TWK02未接/Harmony未实现。PID4464全Debug false新摘要输出/自身Error0，正常down归档391,484B。DLL2,358,784B `4C6DD6C5FDF6EB208B51D58D3E07C9229B84151B68A44CE564C3F311A7AB40AC`，Core未变`4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；534/0全Debug false。仅文案一致性，无新玩法。


### 第106轮：TW04每建筑进度AIC2尾部持久字段+内存codec回环PASS
- PluginSaveState新增workshopBatchProgress；Export尾部WriteDict，Import旧EOF默认空/新读字典，Reset清空。Debug自检live字典entity1001=2/1002=9经真实Export/Import字节123回环，FromSnapshot后1002+rank1发1余0/1001仍2，finally恢复。
- inMemoryCodecOnly=true/realBuildingIntegration=false；未测非空字典跨进程磁盘、真实建筑Key。最终DLL2,361,344B `23E0D8BC62AE8F5995AC33FF85549FC3C2F5F53B2DE6165F508A893A3DFB5A70`，Core`4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；534/0全Debug false正常down归档6,173,462B。


### 第107轮：非空TW04每建筑进度AIC2跨进程磁盘往返PASS
- Seed PID37204写entity1001=2/1002=9并down；Verify新进程PID17268显式LastExit读回两键，重建Ledger后1002+rank1发1余0/1001仍2 PASS；清空字典并down保存空基线。仅真实AIC2持久/计算，无建筑/Storage/发物。最终DLL2,363,904B `89F869F01ACCD5AEDA8359594672C82C14C0FFFC1029FB21825394A0B4FF7C84`，Core `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；534/0全Debug false归档5,964,105B。


### 第126轮（用户决定后）：最终参数/初始2件/严格新档/Dot XP迁移/凭证B计划
- Core TW01/02下限25%+floor+至少1，539/0 0警告；新档初始2件；新档兼容门卫实测拒绝旧自动档；Dot雾化实机加载+Atelier硬前置KillHook2/1安装实证。XP非零发点、B凭证代码未实机/未做。凭证偏移文档VOUCHER_B_FIRST_DEVIATION_PLAN_v1.3.md。新哈希见重设计§65。


### 第127轮：XP曲线→真实等级发件非零实机PASS（可信注入，非自然事件源）
- PID9176兼容LastExit，TalentExperienceSelfTest xp0→100(升2发1，inv1→2)→235(升3再发1，inv2→3)，pending0/inventoryDelta2，RESTORED xp0/level1/pending0/inv1，ownError0。XP为可信注入证明，科研/击杀自然非零未验；新档开局2件未验。最终DLL2,372,608B `835E5145E0D1BFAD654964D303091C3F2B90FCAE61B06DCA15D4A86C47FDE798`，Core`3337B532080A10F652638D3AB79AE97D7F1E671FD660B13FB504FC763621C44C`；Dot未变；539/0全Debug false归档3,857,806B。


### 第130轮：凭证B28条候选临时配方纯Core模型/门控标记
- 28唯一key/output（3启明9星契9冠冕7炼金），临时原版材料、秒数；门控仅标记。3测试→542/0、0警告0错误。未注册游戏配方/未实机；新Core78,336B `7FDB3E0D3B562CC89DB5B0D3CA8DB55AA1E38F2305BF1E82A7CF9E03BAC63BE9`部署；DLL未变`835E5145E0D1BFAD654964D303091C3F2B90FCAE61B06DCA15D4A86C47FDE798`；全Debug false游戏停。


### 第135轮（用户澄清）：品质上限999/既有精英雾核/棱镜改研究消耗
- 候选旗标改名品质上限；秘典真实输入carrier.elite.echo×1+crystal×1沿用elite_t3/t2.png；棱镜改ResearchUnlockConsumesRareVariant研究材料设计，不建变量。新增断言后543/0、0警告0错误；Core78,848B `ACD8BDC8635B1C92846AE0B9ABDDAAF52003718D3A3CD3C89F8550845A740639`部署未实机，DLL未变。仅Core候选，未注册B、品质科技/研发扣料未实现。


### 第136轮：炼金品质上限100/999纯Core策略
- AlchemyQualityCapPolicy Resolve/Clamp/RequireQualityCap999；2断言验证100/999、负值归0、超限钳制、未解锁冠冕动作拒绝。545/0、0警告0错误。仅Core，未注册科技/未接实际工坊/未实机；新Core79,360B `61F550A2EF4542BE9F7AE0D070F3E02035506A87AD3D0AA009A4CEF94EC0A4E2`部署，DLL未变。


### 第137轮：品质上限策略新Core普通实机加载确认
- PID48424全Debug false：Dot前置/Harmony五项2/2,2/2,1/1,1/1,1/1；ownError0；旧自动档INCOMPATIBLE后最终COMPATIBLE219/219。正常down归档388,051B。仅加载，无新功能/哈希不变；品质策略未接科技/工坊。


### 停止开发交接（2026-12-20）
- 按用户要求停止开发。生成工作区根`HANDOFF_20261220.md`并更新README/状态表/TALENT/PROGRESS/Dot说明。最终游戏停止，Atelier全Debug布尔false（修正残留WorkshopLedgerDiskVerify=true）。最新哈希与测试545/0见交接；品质科技220、棱镜研究消耗、B注册等未实现，留待新对话。


### 第138轮：第220个「炼金品质上限·999」独立原生科技（原生注册/快照/守卫自检实机；工坊/冠冕门控未接）
- 代码：`TalentTechRegistration` 新增独立科技 `talent-quality-cap-999`（首选/运行时9219，page1/AsUpgrade/labfalse/max1/无前置/成本 `talent.point`×30 ItemPoints/HashNeeded120/位置30.7,36/图标 `tech_alch_quality.png`），`Specs` 219 与 9000..9218 不变；`ResolveRuntime` 校验并输出 `qualityCap999Tech=#9219;qualityCapOk=True;independentTechs=1;invalid=0`。`AllRuntimeResolved`=219+9219；`IsOwnedTechId` 覆盖9219并用于 XP 排除与满级入队守卫；`NativeTalentGatePatch` 仍只拦219天赋。
- 快照/守卫：`AtelierNativeTalentSnapshot` 新增 `QualityCap999Unlocked`/`QualityCap`（100/999，签名含 `CAP999`）；`Describe` 支持 `QUALITY_CAP_999/CAP999`。`AtelierSaveCompatibility` 要求219+9219=220状态；`NativeTalentStateRepair.EnsureQualityCapZeroState` 仅在219完整时补建9219零进度（cur0/max1/unlockedfalse/hash0，无物品/点数/XP），缺任一219状态不补建并保持 INCOMPATIBLE。旧206白名单日志新增 `qualityCap999TechFound/.../qualityCapInOldWhitelist=False`。
- 桥接：`Plugin` 中只读/自检的 `QualityRequest.QualityCap` 改为 `AtelierNativeTalentSnapshot.QualityCap`（不再硬编码100）；新增默认false的 `Debug.QualityCap999TechSelfTest`。Core 新2测试（策略/钳制/门控放行+空盘面材料180探针100/180）→ **547通过/0失败**，Release 0警告0错误。
- 实机：PID45184（03:22–03:25，自检）PASS：`Applied Data proto 9219 ... TechProto index 535`，cap 100→999、probeQOut 100→180、xpExcluded/saveCompatible/旧白名单排除，RESTORED cur0/1 cap100。PID40560（03:27–03:29，含守卫分支）PASS：`backfillOnlyComplete219=True;incomplete219RefusedNoBackfill=True`；日志出现 `QUALITY-CAP-220-BACKFILL` 与 `INCOMPATIBLE missingOwnedNativeStates=1/219`。PID30116（03:29–03:32，正常配置）`COMPATIBLE ownedNativeStates=220/220`、`qualityCap999=0;qualityCap=100`、无自检/补建日志，仅加载期瞬态 INCOMPATIBLE 警告1条。证据摘录 `docs/runtime-quality-cap-999-selftest-v1.4.log`、`docs/runtime-quality-cap-999-normal-v1.4.log`；全量归档 `LogOutput-20261221_032535-final-pid45184.log`、`..._032948-final-pid40560.log`、`..._033226-final-pid30116.log`。
- 最终：DLL 2,383,872B `D03314DD04FCDAF766532C43B548F0DBAACA9A20DF1A6C570EEEACEB3C55BA3C`（Release与部署一致）；Core 79,360B `61F550A2EF4542BE9F7AE0D070F3E02035506A87AD3D0AA009A4CEF94EC0A4E2`；全 Debug/UI 开关 false、游戏已停、`_lastexit_` 03:32:21 落盘。
- 边界：未做原生UI手键研究9219/节点截图（IcarusII sidecar EPERM 未起）；真实工坊产物品质/冠冕配方门控未接（工坊主体与B配方未实现）；真实 TESTMD 加载由原生加载补齐9219（无我们的BACKFILL日志），守卫由自检内存实删状态验证；新档初始化未单独实测；9219 过渡成本/前置待定稿。


### 第139轮：校准棱镜研究解锁与真实稀有变体消耗（原生科技9220+过渡棱镜配方B 1/28；UI/工坊未接）
- 代码：Core 新增 `CalibrationPrismResearchPolicy`（TechStableKey `tech-alch-prism-research`、PreferredTechId 9220、CostItemStableKey `gear.photon_lance.mk1.rare.tpl0`、CostRarity Rare、ItemPoints30、HashNeeded120、ResearchCostItemCount1、PrismRecipeStableKey `voucher-b.alch.twk02`、PrismOutputItemKey `key.alch.calibration_prism`、`ResearchCostCount`/`IsExpectedCostItem`/`RecipeLockedUntilResearch`）；`VoucherTransitionCatalog` 棱镜条目加 `UnlockTechStableKey`/`ResearchCostItemStableKey`；`TalentTechRegistration` 新增9220原生科技（page1/max1/无前置/成本`gear.photon_lance.mk1.rare.tpl0` ItemPoints30 HashNeeded120/图标`tech_key_directional_calibration.png`/位置30.7,25）+`.UnlockRecipe(棱镜配方)`+`IsPrismResearchCompleted`+`SyncPrismResearchCompletion`；`RecipeRegistration` 布局16→17（r8c1=3801），新增 `RegisterPrismRecipe`（处理器1303×2+金刚石1112×2+钛合金1107×4→`key.alch.calibration_prism`×1，480t，手搓/制造台，`.UnlockByTech("tech-alch-prism-research")`，描述“过渡配方，数值非定稿”），`DescribeRuntime`/`AuditFinalRecipeTabs` 纳入棱镜配方；`AtelierSaveCompatibility` 221状态（219+9219+9220）与 `EnsurePrismResearchZeroState`；`NativeTalentSnapshot` 新增 `PrismResearchCompleted`/`PRISM:` 签名/日志`prismResearch=` 与 `Describe("PRISM_RESEARCH")`；`Plugin.Update` 存档兼容时调用 `SyncPrismResearchCompletion`；新增默认false的 `Debug.CalibrationPrismResearchSelfTest` 与完整自检方法/Restore。
- 原因与修正（过程留证）：①首次自检 `queueIdle=False` 因把32长度全零 techQueue 当非空，改为 `All(x=>x==0)`；②首次通过研究后 `recipeUnlockedAtCompletion=False`——反编译 `GameHistoryData.AddTechHash` 证实 `curLevel0→1/max1` 不置 unlocked/不调 UnlockRecipes/不出队，于是新增 `SyncPrismResearchCompletion`（native `UnlockRecipe`+出队）后 PASS；③自检诊断发现 `nativeCanEnqueueBeforeOverride=True`，并非入队被拒。全程未消耗真实存档基础资源（自检注入的1件变体用后恢复为0，TechState恢复0/1，queue/currentTech恢复，recipeUnlocked还原）。
- 测试/构建：Core **550通过/0失败**（+3：配方绑定9220与成本键唯一；真实Rare变体解析与120×30/3600=1成本/ID9220 max1；RecipeLockedUntilResearch false/true 及仅一条被标记配方）；Release **0警告/0错误**；DLL 2,403,328B `2BE81BE11AA186EC0C5C04E31F7B99297BAD8DEAEE8C2A923A4C7CD92D8BE955`；Core 81,408B `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868`（Release=部署）。
- 实机 PID21352（自检）：`Applied Data proto 9220 ... TechProto index 536`；`[TalentTechSpike] ...prismResearchTech=#9220;prismRecipe=#9091;prismResearchOk=True;independentTechs=2;invalid=0;...;prismResearch=preferred#9220/runtime#9220/page1/max1/noPrereq/cost=gear.photon_lance.mk1.rare.tpl0#10374;unlocksRecipe=voucher-b.alch.twk02#9091`；`COMPATIBLE ownedNativeStates=221/221 (219 talents + qualityCap999#9219 + prismResearch#9220)`；`[CalibrationPrismResearchTest] PRESTART ...recipeLockedBefore=True;nativeCanEnqueue=True;stateCur=0/1;variantLoaded=1(orig=0);recipeUnlockRecipes=[9091]` → `STARTED currentTech=9220` → `[PrismResearch] EFFECTIVE-COMPLETION techId=#9220 cur=1/1; unlockedRecipe=#9091; dequeueCompletedEntry=True; source=nativeTechStateCurEqualsMax; noExtraItemConsumed=true` → `PASS observedCurLevel=1;observedMaxLevel=1;observedUnlocked=False;variantLoaded=1→0;variantConsumed=1;expectedConsumed=1;labVariantAtDone=0;recipeLockedBefore=true;recipeUnlockedAtCompletion=True;recipeLockedAfterRestore=True;persistentRareMarker=none;...restoredTechCur=0;restoredVariantInv=0;restoredSize=144/144;restoredCurrent=0;nativeManualRoute=true`；`[RecipeTabs] oursChecked=17/17;pageRecipeCount=17;pageDuplicates=0;allRecipeDuplicates=0`。归档 `LogOutput-20261221_040051-final-pid21352.log`，摘录 `docs/runtime-prism-research-selftest-v1.5.log`。
- 实机 PID26356（正常配置，全Debug/UI false）：`COMPATIBLE ownedNativeStates=221/221`；`NativeTalentSnapshot REV1 ... qualityCap999=0;qualityCap=100;prismResearch=0`；`RecipeTabs oursChecked=17/17;pageRecipeCount=17;pageDuplicates=0`；无 `[CalibrationPrismResearchTest]`/`[PrismResearch]`；仅加载期瞬态 INCOMPATIBLE 警告1条；Harmony 5项计数不变。归档 `LogOutput-20261221_040344-final-pid26356.log`，摘录 `docs/runtime-prism-research-normal-v1.5.log`。结束：DSPGAME 0、配置无 true、Release=部署。
- 边界：仅棱镜1/28 B配方注册（其余27含9冠冕999科技门控/融相秘典固定精英雾核/星契未注册）；未做原生UI手键研究9220/原生UI试做棱镜/真实工坊；具体变体/稀有度范围/数量/耗量为过渡设计待定稿；9220零进度补建未单独自检；`SyncPrismResearchCompletion` 不处理科技被回退的非正常路径（自检显式移除 recipeUnlocked 还原）。


### 第140轮：B阶段28条凭证过渡配方全部注册（44/44格、18/9/1解锁路由、冠冕999门控自检PASS；原生UI制造/正常获取闭环未验）
- 代码：`RecipeRegistration` 扩布局为44格（`VoucherRecipeCount=28`，`VoucherRecipeStartIndex=17`，`PrismRecipeCellIndex=16=r8c1`，27新格 r1c1..r1c14/r2c1..r2c14/r3c1..r3c4）；新增 `VoucherCellIndex`、`VoucherRecipeName/Description`（自动物品名+「（过渡）」+草表输入/秒+门控说明）、`RegisterVoucherRecipes`（28条原生Assemble配方，按flag路由 `.UnlockByTech`: 9冠→9219，棱镜→9220，其余→1001；秘典保留真实本地精英核输入；注册期断言）；PostLoad `DescribeVoucherRuntime`（填 `VoucherRuntimeIds`，首选ID查找以避开 ResolveRuntime 执行顺序）+ `AuditFinalRecipeTabs`44格+`Plugin` PostLoad日志。`TalentTechRegistration.SyncPrismResearchCompletion` 泛化为 `SyncIndependentTechCompletions`（对9219与9220在cur>=max时遍历原生UnlockRecipes逐个 `history.UnlockRecipe` 并出队已完成队列项；9冠冕在9219完成时解锁）；`Plugin.Update`/自检改用新名。新默认false `Debug.VoucherBRegistrationSelfTest`（28 schema/网格/路由18-9-1/秘典真实精英核/冠冕锁定→TechState完成→解锁→恢复回锁/棱镜保持锁定）。
- 过程坑（留证）：①初版 PostLoad `DescribeVoucherRuntime` 在 `ResolveRuntime` 之前执行，用 RuntimeId 为0的字段查 TechProto 导致误报 `unlockTech0` 与 `18/28`；改用首选ID（9219/9220）后 28/28。②编译 CS0165：复合`&&`短路下`out e2`未赋值，改两次TryGet。③初版 `VoucherBRegistrationSelfTest` 自检通过但 PostLoad 审计行错误，说明两项必须都看。
- 实机 PID24336（自检）：`Voucher recipes at PostLoad: voucherRecipes=28/28;unlockTech1001=18;unlockTech9219=9;unlockTech9220=1;invalid=0`；`RecipeTabs tabSlot=3;oursChecked=44/44;...pageRecipeCount=44;pageDuplicates=0;allRecipeDuplicates=0`；`[VoucherBRegistrationTest] PASS schemaOk=28/28;gridUniqueInTab=28;unlock1001=18(expect18);unlock9219=9(expect9);unlock9220=1(expect1);crownGateCount=9;prismGateCount=1;codexEliteRealInputs=1;crownLockedBefore=True;crownLockedWhenIncomplete=True;crownUnlockedAfterTechComplete=True;prismStaysLocked=True;crownsRestoredToOriginal=True;prismRestored=True;restoredCapCur=0/1;nativeSyncUsed=true;problems=0;inventoryMutation=false;persistentRareMarker=none`。归档 `LogOutput-20261221_041625-final-pid24336.log`，摘录 `docs/runtime-voucher-b-selftest-v1.6.log`。
- 实机 PID22904（正常配置，全Debug/UI false）：`voucherRecipes=28/28;invalid=0`、`RecipeTabs oursChecked=44/44;pageRecipeCount=44;pageDuplicates=0;allRecipeDuplicates=0`、`COMPATIBLE ownedNativeStates=221/221`、快照REV1 `qualityCap999=0;qualityCap=100;prismResearch=0`、Harmony五项计数不变、无`[VoucherBRegistrationTest]`、模块Error/Exception=0、仅加载期瞬态警告1条。归档 `LogOutput-20261221_041910-final-pid22904.log`，摘录 `docs/runtime-voucher-b-normal-v1.6.log`。收尾：DSPGAME 0、配置无true、Release=部署。
- 构建：Core 550/0、0警告0错误；DLL 2,415,616B `634277C3C9EC2BCFF36C146147E58522DDB06B17A9702816BE3288809249E927`；Core 81,408B `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868`。
- 边界：未做原生UI点击制造任何凭证/未验原版制造台完整供料→产物入包/无截图；玩家自然获取精英雾核/装备变体的掉落到包闭环未接；B数值为§7草表待定稿；A阶段工坊配方未做；44格当前全本MOD，后续同页他MOD raw 3xxx 需重审；9219真实原生研究扣料本轮未重测。


### 第141轮：炼金工坊核心切片（Core自管库存+手动调合引擎+AIC2后端+实机自检PASS；无建筑/UI/配方目录/自动）
- 代码：Core 新 `AlchemyWorkshop.cs`（`AlchemyStack`、`AlchemyInventory`、`AlchemyMaterialUse`/`AlchemyPlacement`/`AlchemyPlanOp`/`AlchemySynthesisRequest`/`AlchemySynthesisResult`、`AlchemyWorkshopEngine.Execute` 全规则）；测试 `Program.cs` 新增 `WorkshopTests`（+15断言→565/0）。插件 `PluginSaveState.workshopStacks` + `PluginStateCodec` 尾部读写（旧档EOF→空，Reset清空）；新 `AtelierWorkshop.cs`（`AtelierWorkshopHost`：Load/Save/ExecuteManual（刷新正式原生快照、Talents取自`Alchemy`、QualityCap取自`QualityCap`、成功才写回）/InventoryStatus）；Plugin 增 `Debug.WorkshopCoreSelfTest`（默认false）与 Interop `workshop.inventory.status`。
- 实机 PID38320（自检）：`[WorkshopCoreTest] PASS quality=90/expected90;outputCount=1;extra=0;traits=[mist_crystal,mist_echo];tw05Base=0;tw05Quality=92;tw03Cap18=18;craft2Merge=True;failAtomic=True;codecRoundtrip=True;batchUntouched=True;manualOnly=true;actualWorkshopBuilding=false;nativeSnapshotTalents=true;restoredStacks=0;restoredTw05Cur=0;restoredTw03Cur=0`。快照日志 REV1(TW05=0,TW03=0)→REV2(TW05=1)→REV3(TW03=1)→REV4(恢复)；证实正式原生快照驱动产物品质/堆叠上限。归档 `LogOutput-20261221_043005-final-pid38320.log`，摘录 `docs/runtime-workshop-core-selftest-v1.7.log`。
- 实机 PID4724（正常配置，全Debug/UI false）：`COMPATIBLE ownedNativeStates=221/221`、快照REV1、`Voucher recipes at PostLoad 28/28`、`RecipeTabs 44/44`、无`[WorkshopCoreTest]`、模块Error/Exception0、仅加载期瞬态警告1条（旧 AIC2 档无 workshopStacks 尾字段可正常导入）。归档 `LogOutput-20261221_043246-final-pid4724.log`，摘录 `docs/runtime-workshop-core-normal-v1.7.log`。结束：DSPGAME0、配置无true、Release=部署。
- 构建：Core 565/0、0警告0错误；DLL 2,425,856B `660AF5F4A6977FA1184FB27DFB17FA8572163B50441B5A4E79D312B73CCCB422`；Core 95,744B `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`。
- 边界：无工坊建筑/组件/UI/玩家入口；无配方/触媒目录与M类物品定义（请求/ProductItemId由调用方构造、CatalystTableBonus透传）；无自动模式/TWK01/TW01/02/04接线；产物只在AIC2自管状态、未入原版背包/物流；workshopStacks仅内存codec往返未跨盘；未做盘面交互/撤销重做/预览/真实配方。


### 第142轮：炼金工坊真实克隆建筑+每建筑自管库存组件（实机自检PASS；无玩家UI/配方目录/自动）
- 代码：新 `AlchemyWorkshopBuilding.cs`（`AlchemyWorkshopComponent : CoreFactoryComponent` + `AtelierAlchemyWorkshopRegistration`）；`RecipeRegistration`布局44→45格（`WorkshopRecipeCellIndex=44`，r3c5=3305）与`AuditFinalRecipeTabs`纳入工坊配方；`ContentRegistration`注册文本/建筑/配方；`Plugin`注册组件`ComponentForItem`、PostLoad工坊日志、`Debug.AlchemyWorkshopBuildingSelfTest`及自检方法、`plusMachines=2 recipes=15+28voucher+1station+1workshop`日志。
- 实机 PID7952（自检）：`Alchemy workshop at PostLoad: workshopBuildingId=9905;component=com.ateliericarus.mod:alchemy-workshop;recipe=9962@3305(expected 3305);ui=false;auto=false`；`[AlchemyWorkshop] component-added entity=4 active=1`；`[AlchemyWorkshopBuildingTest] PASS recipeExists=True;activeDuring=True;quality=90/expected90;outputCount=1;traits=[mist_crystal,mist_echo];craft2Merge=True;failAtomic=True;componentCodecRoundtrip=True;batchProgress=0;nativeSnapshotTalents=true;entity=4;activeBefore=0;activeEnd=0;cleanupOk=True;ui=false;auto=false;tw01tw02Deferred=true`；`RecipeTabs tabSlot=3;oursChecked=45/45;pageRecipeCount=45;pageDuplicates=0;allRecipeDuplicates=0`；`Content: ...plusMachines=2...recipes=15+28voucher+1station+1workshop`。归档 `LogOutput-20261221_044148-final-pid7952.log`，摘录 `docs/runtime-workshop-building-selftest-v1.8.log`（8行）。
- 实机 PID48220（正常配置，全Debug/UI false）：同PostLoad与45/45；`COMPATIBLE ownedNativeStates=221/221`；`Voucher recipes at PostLoad 28/28`；无`[AlchemyWorkshopBuildingTest]`/`[AlchemyWorkshop] component-added`；模块Error/Exception0；仅加载期瞬态警告1条。归档 `LogOutput-20261221_044430-final-pid48220.log`，摘录 `docs/runtime-workshop-building-normal-v1.8.log`（6行）。结束：DSPGAME0、配置无true、Release=部署。
- 构建：Core 565/0、0警告0错误；DLL 2,438,656B `ED2DA8A9F436E6816D284E7C9E58079AA1D483217891CFE056E636D3143F6FFB`；Core 95,744B `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`。
- 边界：无玩家UI/交互入口；`workshop.inventory.status`仍读插件级`workshopStacks`未与组件库存合并；无配方/触媒/M类物品目录；无自动/TWK01，TW01/02暂缓；建筑原版仓储未接自管库存；无手键建造/截图/跨进程组件存档读回；原型配方(铁块12+电路板4+玻璃4,12秒)/图标/建造栏为过渡值。


### 第143轮：炼金工坊 DSPCore 标准 UiWindow + 建筑点击入口（只读原型；实机自检PASS+预览截图）
- 代码：新 `AtelierWorkshopUi.cs`（`AtelierWorkshopWindow : UiWindow` + `AtelierWorkshopUi` 服务）；`Plugin.Update` saveCompatible 时 `AtelierWorkshopUi.EnsureInspectHook()`；新默认false `Debug.AlchemyWorkshopUiSelfTest` 与 `Debug.AlchemyWorkshopUiPreview`（1800ticks 预览后自动关窗清理）；`AlchemyWorkshopBuilding.RegisterText` 加 `ateliericarus.ui.close` 本地化键。
- 自检 PID18304：`inspect-hook-attached`→`component-added entity=4 active=1`→`window-created`→`window-opened componentEntity=4;inventoryKinds=3;active=True`→`[AlchemyWorkshopUiTest] PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 只读原型];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`。归档 `LogOutput-20261221_045533-final-pid18304.log`，摘录 `docs/runtime-workshop-ui-selftest-v1.9.log`（5行）。
- 预览 PID33076（修前）/PID19676（修后）：`opened entity=4;holdTicks=1800;stacks=4`→`closed-clean entity=0;activeEnd=0`；截图 `docs/ui-workshop-inventory-v1.9-prefix.png`（发现标题重影+OFF按钮）与 `docs/ui-workshop-inventory-v1.9-final.png`（2560×1600，PrintWindow non-black100%，修复后标题/摘要“自管库存 4 种 / 14 件 · TW04进度 0 · 品质上限 100 · 只读原型”/4条库存/1-1分页/中文关闭按钮正常）。归档 `...045953-final-pid33076.log`、`...050338-final-pid19676.log`，摘录 `docs/runtime-workshop-ui-preview-v1.9.log`（6行）。
- 正常配置 PID20348（全Debug/UI false）：`inspect-hook-attached`、无 window/自检日志、`COMPATIBLE 221/221`、`RecipeTabs 45/45`、`Voucher recipes at PostLoad 28/28`、模块Error/Exception0、仅加载期瞬态警告1条。归档 `LogOutput-20261221_050623-final-pid20348.log`，摘录 `docs/runtime-workshop-ui-normal-v1.9.log`（7行）。结束：DSPGAME0、配置无true、Release=部署。
- 修复：CS0507 override 需 public；CreateWindow 空标题避免与 Header 重叠；关闭按钮本地化键 ateliericarus.ui.close 避免译成 OFF。
- 构建：Core 565/0、0警告0错误；DLL 2,450,944B `F955F6E8CBD7E85C36562D5031DF3CEFF8127F652259D664D36771CD345DF419`；Core 95,744B `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`。
- 边界：只读原型；无手动/自动调合按钮、材料投入/产物领取、tooltip/排序、配方/触媒目录；未做物理鼠标点击建筑/按钮验收；窗口数据源=每建筑组件库存，插件级AIC2 workshopStacks未合并；`PostLoad ui=false`旧字段未更新；英文界面卡片/摘要仍中文硬编码；TW01/TW02暂缓。


### 第144轮：工坊窗口雾核存入/取出交互（玩家背包↔每建筑组件自管库存；实机自检PASS+新截图；无调合/产物入口）
- 代码：`AtelierWorkshopUi.cs` 窗口 4 行+动作栏三按钮+`FooterCard`动态状态（`TextNode onBuilt` 保存 `_statusText`）；新 `WorkshopTransferResult`、`AtelierWorkshopActions.DepositCarriers/WithdrawCarriers`（仅 `DarkFogCatalog.Carriers` 8 种雾核，TW03 cap=`ManagedBufferStackCap(100,TW03)`，`TakeItem`/`AddItem` 返回值取实际件数，余留处理）；`AlchemyWorkshopBuilding.RegisterText` 增 `ateliericarus.ui.workshop.deposit/withdraw/refresh` 本地化键；`AlchemyWorkshopUiSelfTest` 增加真实背包雾核存入/取出往返断言。
- 首轮自检 PID26448 FAIL（`transferOk=False;deposit moved=0;packageCarriersBefore=2;glowReady=2`）→根因 `StorageComponent.TakeItem`/`AddItem` 的 out 为增产点非件数；改返回值/`have-added` 后重测。
- 实机 PID11696（自检）：`[AlchemyWorkshopUiTest] PASS windowOpened=True;stillOpen=True;listOk=True;summaryOk=True;summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 雾核存取原型];closedOnDeselect=True;hookAttached=True;inspectCalls=2;openedCount=1;transferOk=True;deposit=[deposit;ok=True;moved=2;kinds=1;skippedFull=0;packageFullRemain=0;inventoryStacks=1;inventoryTotal=2];withdraw=[withdraw;ok=True;moved=2;kinds=1;skippedFull=0;packageFullRemain=0;inventoryStacks=0;inventoryTotal=0];packageCarriersBefore=2;glowReady=2;depOk=True;wdrOk=True;othersRestored=True;packageRestored=True;activeBefore=0;activeEnd=0;cleanupOk=True;dspCoreUiWindow=true;readonlyPrototype=true`。归档 `LogOutput-20261221_051833-final-pid11696.log`，摘录 `docs/runtime-workshop-transfer-selftest-v1.10.log`（5行）。
- 预览 PID13868：`opened entity=4;holdTicks=1800;stacks=4`→`closed-clean entity=0`；截图 `docs/ui-workshop-transfer-v1.10.png`（2560×1600，PrintWindow non-black100%，三按钮「存入雾核素材/取出雾核素材/刷新」+状态行+4库存行+摘要+关闭正常）。归档 `LogOutput-20261221_052213-final-pid13868.log`，摘录 `docs/runtime-workshop-transfer-preview-v1.10.log`（6行）。
- 正常配置 PID40184（全Debug/UI false）：仅 `inspect-hook-attached`、无窗口/自检日志、`COMPATIBLE 221/221`、`RecipeTabs 45/45`、模块Error/Exception0、仅加载期瞬态警告1条。归档 `LogOutput-20261221_052454-final-pid40184.log`，摘录 `docs/runtime-workshop-transfer-normal-v1.10.log`（5行）。结束：DSPGAME0、配置无true、Release=部署。
- 构建：Core 565/0、0警告0错误；DLL 2,457,600B `0D26B3215B9B2B7299F72CEEA6CBD810D71502BC9B84C388133AA82C20BD153B`；Core 95,744B `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`。
- 边界：仅8种固定雾核可存取（动态M类/其它物品不转原版）；无手动/自动调合按钮、产物领取、配方/触媒目录；按钮未物理点击；TW03>0/满包未实机测；组件库存与插件级`workshopStacks`未合并；`PostLoad ui=false`旧字段未改；英文界面仍硬编码中文；TW01/TW02暂缓。


### 第145轮：工坊自动模式骨架（方案/重放/TW04/供电/每建筑持久化；Core 574/0、实机自检PASS；无玩家自动UI）
- 代码：新 Core `AlchemyAutomation.cs`（`AlchemyScheme` + `AlchemyAutoCycleEngine`）；`AlchemyWorkshopBuilding.cs` 加电力 consumer/自动状态/Arm-Disarm/TickAutoCycle/TickFactory/Export-Import追加/DescribeRuntime；`Plugin.cs` 双 tick 驱动 + `Debug.WorkshopAutoSelfTest` + 原生TWK01/TW04临时设置与恢复；Core tests 增9项自动测试。
- 发现/修正：Core 测试首跑 573/1（周期进度满5 tick 时延迟到第6 tick 才合成）→ 改为达满同 tick 立即尝试，重跑 574/0。
- 实机 PID34432（自检）：`power consumer attached entity=4 pcId=2 work=500 idle=80`→`ARMED twk01=1;tw04=5;baseTicks=5;basePower=0;captureLockedThrew=True;expectedQuality=90;expectedNormalOutput=1;expectedTraits=mist_crystal|mist_echo`→`completed ... quality=90;output=1;tw04Granted=0;tw04Progress=5`→`completed ... tw04Granted=1;tw04Progress=0`→`held insufficient_inventory:m0;cycleProgress=5/5;tw04Progress=0;powered=True`→`PASS autoCompletions=2;autoTw04Granted=1;tw04Progress=0;cycleProgressTicks=5;autoLastStatus=idle;updateCalls=36;lastPowered=True;expectedQuality=90;expectedNormalOutput=1;expectedProductTotal=3;productCount=3;echoLeft=1;crystalLeft=1;countsOk=True;autoOk=True;codecOk=True;captureLockedThrew=True;hasScheme=True;baseTicks=5;basePower=0;twk01On=1;tw04On=5;nativeRestored=true;activeBefore=0;activeEnd=0;cleanupOk=True`。归档 `LogOutput-20261221_053625-final-pid34432.log`；摘录 `docs/runtime-workshop-auto-selftest-v1.11.log`（9行）。
- 正常配置 PID44492：PostLoad `ui=readonlyWindow;auto=explicitSchemeOnly`、`inspect-hook-attached`、`COMPATIBLE 221/221`、无auto/自检日志、模块仅加载期警告1、Error/Exception0。归档 `LogOutput-20261221_053906-final-pid44492.log`；摘录 `docs/runtime-workshop-auto-normal-v1.11.log`（5行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 574/0、0警告0错误；DLL 2,469,888B `D7FF23429B9C12607832B6CF0C71596F336C34D64C84384F14C96C7A2394A852`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：无玩家自动方案/开关UI、无真实配方/触媒/M类物品；BaseTicks=5/BasePower=0 与临时原生TWK01=1/TW04=5 仅自检（已恢复）；无电保持仅Core测；TW04满仓保留阈值未实机测；组件跨盘存档/旧档EOF未实测；快照刷新≤30tick滞后；AutoCompletedCount/AutoTw04GrantedTotal/AutoLastStatus运行态不落盘；自动产物只入自管库存不可领取；插件级workshopStacks未合并；TW01/TW02暂缓。


### 第146轮：工坊组件跨进程真实存档持久化验证（Seed→新进程读盘恢复→自动续跑→清理；RESUME-PASS）
- 代码：`AlchemyWorkshopBuilding.cs` 加 `SeedAutoStateForPersistenceTest`；`Plugin.cs` 加 `_workshopPersist*` 字段、`WorkshopPersistHarnessUpdate`、`RestoreWorkshopPersistNativeState`、默认false配置 `WorkshopPersistSeed/WorkshopPersistVerify`；Update 调用（PersistHarness后、tick驱动前）。无 Core 改动。
- 首轮 Verify（PID33432，旧断言）：`VERIFY-RESTORED ... restoredOk=True;nativeTwk01BeforeTemp=0`；自动驱动一帧追多 tick 直接到终态（`autoCompleted=2;tw04Granted=1;batchProgressAfter=5;cycleProgressAfter=5;echoAfter=1;crystalAfter=1;productCount=3;ticksToComplete=17;autoLastStatus=insufficient_inventory:m0`），旧断言只接受完成1次→`RESUME-FAIL`；改断言为等待缺料终态并校验确定性数值后重跑。
- 最终：Seed `SEED-READY entity=4;stacks=3;echo=5;crystal=3;essence=4;batchProgress=5;cycleProgress=3;hasScheme=True;nativeTwk01=0` 后正常退出（`_lastexit_.dspcore` 47,581B）；新进程 Verify PID22396：`power consumer attached entity=4 pcId=2 work=500 idle=80`、`VERIFY-RESTORED ... restoredEcho=5;restoredCrystal=3;restoredEssence=4;restoredStacks=3;restoredBatchProgress=5;restoredCycleProgress=3;hasScheme=True;restoredOk=True`、两次completed（`tw04Granted=1;tw04Progress=0`→`tw04Granted=0;tw04Progress=5`）、`held insufficient_inventory:m0;cycleProgress=5/5`、`RESUME-PASS ... autoCompleted=2;tw04Granted=1;batchProgressAfter=5;cycleProgressAfter=5;echoAfter=1;crystalAfter=1;essenceAfter=4;productCount=3;expectedProduct=3;expectedBatchProgressAfter=5;expectedCycleProgressAfter=5;ticksToTerminal=17;autoLastStatus=insufficient_inventory:m0;completionOk=True;timeout=False;twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`；清理后 `_lastexit_.dspcore` 47,100B；原测试存档备份 `_saves-backup-workshop-persist`。
- 归档：Seed `logs/LogOutput-20261221_054818-previous.log`→`docs/runtime-workshop-persist-seed-v1.12.log`（5行）；Verify `logs/LogOutput-20261221_054950-final-pid22396.log`→`docs/runtime-workshop-persist-verify-v1.12.log`（10行）；正常回归 `logs/LogOutput-20261221_055238-final-pid46432.log`→`docs/runtime-workshop-persist-normal-v1.12.log`（4行，PostLoad新字段/`inspect-hook-attached`/`COMPATIBLE 221/221`/无persist-auto日志/仅加载期警告1）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 574/0、0警告0错误；DLL 2,478,080B `D1DD8CF057A058CA07AC51D6AF30E693E5826CA44DF52EE35FC7C72B5E58CE81`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：Seed进度/方案为测试构造（Capture传true，原生TWK01=0）；Verify 临时原生TWK01/TW04仅内存并恢复（未核对存档内科技）；帧追tick未验证逐tick时序；无电/满仓/TW03>0/旧EOF未跨进程测；测试档被正常写入（原档已备份）；无玩家自动方案UI/真实配方触媒；自动产物不可领取；组件库存与插件workshopStacks未合并；建筑说明旧文案；TW01/TW02暂缓。


### 第147轮：工坊窗口自动状态/停止自动 + Interop 真实建筑汇总 + 说明文案同步
- 代码：`AlchemyWorkshopBuilding.cs` 加 `AutoCycleRequiredTicks/AutoCyclePower`、`ActiveSnapshotForFactory`、Import 运行态 `AutoLastStatus`、更新 zh/en 说明与 `ateliericarus.ui.workshop.disarm`；`AtelierWorkshopUi.cs` 摘要 `· 自动:`、动作栏 4 列+停止自动按钮+`OnDisarm`、`DisarmAuto/DescribeAutoState`；`AtelierWorkshop.cs` `InventoryStatus` 优先真实建筑、回退旧库存；`Plugin.cs` 自检加 legacy/Interop/Disarm 断言与命令描述。
- 实机 Launch A PID48980（core+auto 自检）：LEGACY-STATUS `ok=workshopLegacyInventory;activeBuildings=0;stacks=4;...`+`WorkshopCoreTest PASS`；`AlchemyWorkshopAutoTest INTEROP ok=workshopBuildings;activeBuildings=1;stacks=3;totalItems=5;autoBuildings=1;legacyAic2Stacks=0;buildings=[#4{...hasScheme=true;cycleProgress=5;requiredTicks=5;basePower=0;auto=进行中 5/5}]`；`AlchemyWorkshopAutoTest PASS ... interopOk=True;disarmActionOk=True;hasSchemeAfterDisarm=False;...cleanupOk=True`。归档 `LogOutput-20261221_060102-final-pid48980.log` → `docs/runtime-workshop-status-selftest-v1.13.log`（11行）。
- Launch B PID43876（UI 自检）：`AlchemyWorkshopUiTest PASS ... summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 自动:无方案];...transferOk=True;cleanupOk=True`。归档 `LogOutput-20261221_060412-final-pid43876.log` → `docs/runtime-workshop-status-ui-v1.13.log`（8行）。
- Launch C PID19596（预览）：`opened entity=4;holdTicks=1800;stacks=4`→截图 `docs/ui-workshop-status-v1.13.png`（2560×1600，四按钮「存入雾核素材/取出雾核素材/刷新/停止自动」+摘要自动:无方案）→`closed-clean entity=0;activeEnd=0`。归档 `LogOutput-20261221_060742-final-pid19596.log` → `docs/runtime-workshop-status-preview-v1.13.log`（7行）。
- 正常配置 PID44628：PostLoad `ui=readonlyWindow;auto=explicitSchemeOnly`、`inspect-hook-attached`、`COMPATIBLE 221/221`、无自检/预览/自动日志、仅加载期警告1、Error/Exception0。归档 `LogOutput-20261221_061014-final-pid44628.log` → `docs/runtime-workshop-status-normal-v1.13.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 574/0、0警告0错误；DLL 2,482,176B `9B00BE1B14EEF663ECFCC91F37FD8832E4F28E170BC755B30BE16B1E365BA8CD`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：仍无玩家手动调合/保存启用自动方案UI（仅停止自动）；旧AIC2 workshopStacks未物理合并；多建筑聚合未实机测；按钮未物理鼠标点击；Import后restored显示进行中5/5；自动产物不可领取；TW01/TW02暂缓。


### 第148轮：旧插件级库存显式迁移并入真实工坊组件（窗口「导入旧库存」+Interop命令；UI自检PASS）
- 代码：`AtelierWorkshop.cs` 加 `WorkshopLegacyMigrationResult`、`AtelierWorkshopHost.MigrateLegacyInventory`、`MigrateLegacyInventoryCommand`；`Plugin.cs` 注册 `workshop.legacy.migrate`、UI 自检加 `_awuLegacyOk/_awuLegacyDetail` 迁移测试；`AtelierWorkshopUi.cs` 动作栏 5 列加「导入旧库存」按钮+`OnImportLegacy`；`AlchemyWorkshopBuilding.cs` 加本地化键 `ateliericarus.ui.workshop.importlegacy` 与说明文案。无 Core 改动。
- 实机 PID15748（`AlchemyWorkshopUiSelfTest=true`）：`PASS ... summary=[自管库存 3 种 / 12 件 · TW04进度 0 · 品质上限 100 · 自动:无方案];...transferOk=True;...legacyOk=True;legacy=[migrate=[legacyMigrate;ok=True;movedStacks=2;movedItems=5;remainderItems=0;legacyStacksLeft=0;targetStacks=2;targetTotalItems=5];statusOk=True;migOk=True];activeBefore=0;activeEnd=0;cleanupOk=True`。归档 `LogOutput-20261221_061629-final-pid15748.log` → `docs/runtime-workshop-legacy-ui-v1.14.log`（8行）。
- 预览 PID46976（`AlchemyWorkshopUiPreview=true`）：`opened entity=4;holdTicks=1800;stacks=4` → 截图 `docs/ui-workshop-legacy-v1.14.png`（2560×1600，五按钮+自动:无方案）→`closed-clean entity=0;activeEnd=0`。归档 `LogOutput-20261221_061957-final-pid46976.log` → `docs/runtime-workshop-legacy-preview-v1.14.log`（7行）。
- 正常配置 PID38312（全开关 false）：PostLoad 新字段、`inspect-hook-attached`、`COMPATIBLE 221/221`、无自检/预览/自动日志、仅加载期警告1、Error/Exception0。归档 `LogOutput-20261221_062229-final-pid38312.log` → `docs/runtime-workshop-legacy-normal-v1.14.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 574/0、0警告0错误；DLL 2,486,272B `60D98671461F762AF031F4E916E1DCE6D606C2D0C1B3E23F9AC21431982AAE8E`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：仅已有建筑时可显式迁移（窗口按钮/命令/Host，无建筑不能迁不自动迁，多建筑需实体ID）；按钮未物理鼠标点击、Interop 命令未桥接实调、超限余量/多建筑未实机测；旧字段保留兼容，迁移后为空列表；仍无玩家手动调合/保存启用自动方案UI/真实配方触媒/M类/产物领取；TW01/TW02暂缓。


### 第149轮：自动模式耐久补强（TW04/满仓保持、旧组件 EOF 兼容、restored 措辞）
- 代码：`Program.cs` 增2测试；`Plugin.cs` `WorkshopAutoSelfTest` 末尾旧 EOF Import 断言；`AtelierWorkshopUi.cs` `DescribeAutoState` restored→「已恢复」；无 Core 生产代码改动。
- 测试：576/0、0警告0错误（新增：TW04满仓保留阈值、产物满仓周期保持）。
- 实机 PID12904（`WorkshopAutoSelfTest=true`）：`INTEROP ... auto=已恢复 5/5`；`PASS autoCompletions=2;...;interopOk=True;disarmActionOk=True;oldEofOk=True;...activeBefore=0;activeEnd=0;cleanupOk=True`。归档 `LogOutput-20261221_063009-final-pid12904.log` → `docs/runtime-workshop-dur-selftest-v1.15.log`（9行）；PASS 行 `tw04Progress=7` 来自末尾旧 EOF Import，非自动过程失败。
- 正常 PID33428（全开关 false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检/自动/预览日志/仅加载期警告1。归档 `LogOutput-20261221_063239-final-pid33428.log` → `docs/runtime-workshop-dur-normal-v1.15.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：DLL 2,486,784B `F037ACA72F15B1E9349E65B6AD86D606BDBEF37D95676F449FF6FB6AD14BC1DA`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：满仓/TW04仅Core单测；旧EOF仅组件内存Import；无电仅Core；未新截图；自然击杀掉落因EnemyProto无精英/Boss/Tn分类事实未做；仍无玩家手动调合/保存启用自动方案UI/真实配方触媒/M类/产物领取；TW01/TW02暂缓。


### 第150轮：自动模式实机压力验证（真实断电/复电/产物满仓；一次自检PASS）
- 代码：`AlchemyWorkshopBuilding.cs` 加 `DetachPowerConsumerForTest()`；`Plugin.cs` 加 `_workshopAutoStressSelfTest`/`_wst*` 字段、Update钩子、`WorkshopAutoStressSelfTestUpdate`、`CleanupWorkshopStressSelfTestEntity`、`RestoreWorkshopStressNativeState`、默认false配置 `WorkshopAutoStressSelfTest`。无 Core 改动。
- 实机 PID18340（`WorkshopAutoStressSelfTest=true`）：`power consumer attached entity=4 pcId=2 work=500 idle=80` → `ARMED-OUTAGE ...detached=True;pcIdAfterDetach=0;baseTicks=2;basePower=500` → `OUTAGE-PASS outageOk=True;outageCompletions=0;outageProgress=0;outageStatus=no_power;outagePowered=False;outageEcho=5;outageCrystal=3;outageUpdateCalls=9;reattached=True;pcId=2` → `completed ... baseTicks=2;basePower=500;tw04Granted=0;tw04Progress=5` → `POWER-PASS powerResumeOk=True;powered=True;gridServe=1;resumeCompletions=1;product=1;echo=3;crystal=2;tw04Granted=0;batchProgress=5;autoStatus=ok;ticksAfterReattach=2` → `completed ... tw04Granted=0;tw04Progress=10;tw04Held=True;baseTicks=1` → `held ... output_storage_full;cycleProgress=1/1;tw04Progress=10` → `PASS ... tightOk=True;completedDelta=1;grantedDelta=0;tw04Progress=10;cycleProgress=1;product=1;echo=8;crystal=4;powered=True;ticksAfterArm=2;nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`。归档 `LogOutput-20261221_063845-final-pid18340.log` → `docs/runtime-workshop-stress-selftest-v1.16.log`（11行）。
- 正常配置 PID46156（全开关 false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无压力-自动-自检日志/仅加载期警告1。归档 `LogOutput-20261221_064116-final-pid46156.log` → `docs/runtime-workshop-stress-normal-v1.16.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 576/0、0警告0错误；DLL 2,495,488B `2061F2616BB01046DC3A3F615BB10C3F49E121D69E3D4CEF95BC09C3D716AEFC`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：临时原生科技仅内存恢复；断电为移除耗电户构造、复电依赖测试档基地电网(gridServe=1)，无低供电/部分故障；满仓 BaseStackCap=1+初始TW04=5 为测试助手构造（非真实配方/TW03>0）；未测断电中途/多建筑；无新UI/截图；仍无玩家调合/保存启用自动方案UI/真实配方触媒/M类/产物领取；自然击杀掉落未做；TW01/TW02暂缓。


### 第151轮：多建筑独立自动 + 中途断电补强（Core 577/0；双工坊 Interop 聚合 PASS）
- 代码：Core tests 加1中途断电用例；`Plugin.cs` 压力自检加 `_wstSecond*` 字段、`FinishWorkshopStressCleanupAndLog`、Phase4后生成第二工坊（距玩家6m）、Phase5 独立武装、Phase6 双建筑独立+Interop聚合断言，清理移除两实体；`_wstSecondStartTick` 改 long 修复 CS0266。
- 实机 PID41352（`WorkshopAutoStressSelfTest=true`）：`TIGHT-PASS ...`→`SPAWN-SECOND entity=34`→`ARMED-SECOND entity=34;baseTicks=3;basePower=0;echo=3;crystal=2`→`completed entity=34 ...tw04Progress=5`→`held entity=34 ...insufficient_inventory:m0;cycleProgress=3/3`→`INTEROP2 ok=workshopBuildings;activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2;...buildings=[#4{...auto=保持(output_storage_full) 1/1},#34{...auto=保持(insufficient_inventory:m0) 3/3}]`→`PASS ... secondOk=True;twoBuildingIndependentOk=True;interopAggOk=True;bCompleted=1;bProgress=3;bTw04=5;bStatus=insufficient_inventory:m0;bProduct=1;bEcho=1;bCrystal=1;aProduct=1;aBatch=10;aCycle=1;nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`。归档 `LogOutput-20261221_064738-final-pid41352.log` → `docs/runtime-workshop-stress2-selftest-v1.17.log`（18行）。
- 正常 PID37520（全开关 false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无压力-自动-自检日志/仅加载期警告1。归档 `LogOutput-20261221_065007-final-pid37520.log` → `docs/runtime-workshop-stress2-normal-v1.17.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 577/0、0警告0错误；DLL 2,499,072B `592DAA0B0E8B1F9E187D438CA8C4F856DD64BAF718523EC50E6A23CE88BA0307`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：多建筑仅同厂2座共享临时TWK01/TW04；B BasePower=0；中途断电仅Core测（实机断电仍0进度）；满仓测试构造；无新UI/截图；无玩家手动调合/保存启用自动UI/真实配方触媒/M类/产物领取；自然掉落未做；TW01/TW02暂缓。


### 第152轮：双建筑独立方案跨进程真实存档持久化验证（RESUME-PASS）
- 代码：`Plugin.cs` `WorkshopPersistHarnessUpdate` 重写为双建筑（新字段 `_workshopPersistSecondEntityId`）；Seed A(#4) + B(#34，不同产物ID/库存/baseTicks3/cycle1/bp0)；Verify 按库存签名识别、恢复断言、双终态断言、Interop 聚合、清理两实体。
- 实机：Seed 日志 `SEED-READY entityA=4;...;entityB=34;...;nativeTwk01=0`，`_lastexit_.dspcore` 48,031B（备份 `_saves-backup-workshop-persist2`）。Verify PID24816：`VERIFY-RESTORED restoredA[entity=4;echo=5;crystal=3;essence=4;stacks=3;bp=5;cycle=3;scheme=True;ok=True];restoredB[entity=34;echo=3;crystal=2;essence=0;stacks=2;bp=0;cycle=1;scheme=True;ok=True];restoredOk=True;pcIdA=2;pcIdB=27`；`INTEROP2 ok=workshopBuildings;activeBuildings=2;stacks=7;totalItems=12;autoBuildings=2;...]`；`RESUME-PASS ... aDone=True;bDone=True;interopAggOk=True;twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`。清理后 dspcore 47,100B。
- 正常 PID44084：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无persist-auto日志/仅加载期警告1。摘录 `docs/runtime-workshop-persist2-seed-v1.18.log`（7行）、`runtime-workshop-persist2-verify-v1.18.log`（14行）、`runtime-workshop-persist2-normal-v1.18.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 577/0、0警告0错误；DLL 2,502,144B `B6E59CB78C9DF86104139AB8A7866BD3DCAB8E1502CDFC8ECC569F9098F74C2E`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：Seed测试构造；A/B共享临时TWK01/TW04；B产物测试ID；均BasePower=0；按库存签名识别；未测>2座/跨星球/多工厂/旧EOF双建筑；无玩家调合/保存启用自动UI/真实配方触媒/M类/产物领取；TK03未实现（缺基准配料槽数/标签表）；TW01/TW02暂缓。


### 第153轮：旧库存迁移超限余量与命令路径实机补测（core 577/0；无生产逻辑改动）
- 测试：`Plugin.cs` UI 自检 phase1 迁移用例改为 echo105+essence2 → 部分迁移/余量留旧列表；`MigrateLegacyInventoryCommand` 成功与无效实体断言。
- 实机 PID40076：`AlchemyWorkshopUiTest PASS ... legacyOk=True;legacy=[migrate=[legacyMigrate;ok=True;movedStacks=2;movedItems=102;remainderItems=5;legacyStacksLeft=1;targetStacks=2;targetTotalItems=102];statusOk=True;migOk=True;cmd=[legacyMigrate;ok=True;movedStacks=1;movedItems=2;remainderItems=0;legacyStacksLeft=0;targetStacks=1;targetTotalItems=2];cmdOk=True;invalid=[legacyMigrate;ok=False;error=workshop_not_found];invalidOk=True];...cleanupOk=True`。归档 `LogOutput-20261221_070520-final-pid40076.log` → `docs/runtime-workshop-legacy2-ui-v1.19.log`（8行）。
- 正常 PID26820（全开关 false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-自动-压力日志/仅加载期警告1。归档 `LogOutput-20261221_070749-final-pid26820.log` → `docs/runtime-workshop-legacy2-normal-v1.19.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 577/0、0警告0错误；DLL 2,503,168B `25A27F74C37F3510643C55EAB2F7F1D8785007F6384ADE58036A24F2041316D9`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：纯测试扩展；自检直调 Host（未桥接/未物理点击）；超限仅TW03=0(cap100)；多建筑错误分支、省略参数分支未测；无新UI/截图；无玩家调合/保存启用自动UI/真实配方触媒/M类/产物领取；自然击杀掉落仍缺分类字段；TK03未实现；TW01/TW02暂缓。


### 第154轮：K类凭证交付背包「取出凭证」（实机自检PASS+六按钮截图；无生产配方）
- 代码：`AtelierWorkshopUi.cs` 加 `WithdrawFixedKeys`（key.* 交付、固定品剥离动态身份、满包余量留库存）、6列动作栏+「取出凭证」按钮+`OnWithdrawKeys`、`WorkshopTransferResult.ToDisplayZh` withdrawkeys提示；`AlchemyWorkshopBuilding.cs` 加本地化键 `ateliericarus.ui.workshop.withdrawkeys` 与说明；`Plugin.cs` UI自检加 `_awuKeysOk/_awuKeysDetail` 与两K+一非key用例；无Core改动。
- 实机 PID47924（`AlchemyWorkshopUiSelfTest=true`）：`PASS ... transferOk=True;...legacyOk=True;...keysOk=True;keys=[withdrawKeys=[withdrawkeys;ok=True;moved=3;kinds=2;skippedFull=0;packageFullRemain=0;inventoryStacks=1;inventoryTotal=1];wrOk=True;addedA=2;addedB=1;nonKeyLeft=1];activeBefore=0;activeEnd=0;cleanupOk=True`。归档 `LogOutput-20261221_071402-final-pid47924.log` → `docs/runtime-workshop-vouchers-ui-v1.20.log`（8行）。
- 预览 PID23712：`opened entity=4;holdTicks=1800;stacks=4` → 截图 `docs/ui-workshop-vouchers-v1.20.png`（2560×1600，六按钮「存入雾核素材/取出雾核素材/刷新/停止自动/导入旧库存/取出凭证」+自动:无方案）→`closed-clean entity=0`。归档 `LogOutput-20261221_071729-final-pid23712.log` → `docs/runtime-workshop-vouchers-preview-v1.20.log`（7行）。
- 正常 PID25816（全开关false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-预览-自动日志/仅加载期警告1。归档 `LogOutput-20261221_072001-final-pid25816.log` → `docs/runtime-workshop-vouchers-normal-v1.20.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 577/0、0警告0错误；DLL 2,505,728B `070EE5A5C5CE77142E43BA7194FB5F11DDAE4E6DCA97D6FB4878485B80CE3819`；Core 105,472B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。
- 边界：正常玩法无K凭证自管产出（B阶段原版制造台过渡配方/无手动调合UI）；K交付丢弃动态品质/特性为固定品规则；按钮未物理点击/无Interop命令；满包余量仅逻辑（自检扩容+8）；仅实机测2个key ID；未联调凭证解锁消耗；无M类动态领取；TW01/TW02暂缓。


### 第155轮：TK03追加投入/额外配料槽规则与方案重放（Core 587/0；auto自检PASS）
- 代码：`AlchemyWorkshop.cs` 加 `AddExtraIngredient=3`、`BaseMaterialSlots`、引擎门控与槽位检查；`AlchemyAutomation.cs` 方案新增 BaseMaterialSlots（Capture/ToRequest/Validate/WriteTo尾字段/ReadFrom）；`tests/Program.cs` 加10项TK03测试；开发文档 §2.2 表 TK03/TW03/TW04/TW05 描述同步。
- 测试：首次 586/1（m0只放1片断言扣2），修正盘面m0放2片+绑定索引3 → **587/0**、0警告0错误。
- 实机 PID12612（`WorkshopAutoSelfTest=true`）：`AlchemyWorkshopAutoTest PASS ...codecOk=True;...interopOk=True;disarmActionOk=True;oldEofOk=True;...cleanupOk=True`（新方案格式编解码正常）。归档 `LogOutput-20261221_072648-final-pid12612.log` → `docs/runtime-workshop-tk03-selftest-v1.21.log`（9行）。
- 正常 PID41700：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-自动日志/仅加载期警告1。归档 `LogOutput-20261221_072919-final-pid41700.log` → `docs/runtime-workshop-tk03-normal-v1.21.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Plugin DLL 未改 2,505,728B `070EE5A5C5CE77142E43BA7194FB5F11DDAE4E6DCA97D6FB4878485B80CE3819`；Core 107,008B `81B65286D376969A40A32D77DE94692AB764653CC711485C9C36197A00DB36F8`。
- 边界：无真实配方用BaseMaterialSlots；标签过滤未实现；绑定按放置索引（base+1未限唯一额外/base内op无效果）；placedCells>0近似；方案二进制尾字段不兼容旧方案记录（组件旧EOF无方案仍兼容）；含op方案跨盘未测；无新UI/截图；TK03解锁仍B过渡凭证；无玩家调合/方案UI/M类领取；TW01/TW02暂缓。


### 第156轮：含 TK03 额外配料槽方案的双建筑跨进程持久化验证（RESUME-PASS）
- 代码：`Plugin.cs` `WorkshopPersistHarnessUpdate` 扩 B（库存+essence2、请求m2/BaseMaterialSlots=2/AddExtraIngredient(3)）、Verify 加临时 TK03=1 与恢复、B终态/Interop总量断言、productB 改用 GetTotalOfItem；误替换后清理确保仅B请求有m2/op（其余压力/自动/建筑/Core自检请求恢复原样）。无 Core 改动。
- 实机：Seed `SEED-READY entityA=4;...;entityB=34;stacksB=3;echoB=3;crystalB=2;essenceB=2;...`。首次Verify（AA3B8982）因断言B产物品质90失败（实际q86、其余正确）；修正后最终构建 Verify PID2068：`VERIFY-RESTORED restoredA[...ok=True];restoredB[entity=34;echo=3;crystal=2;essence=2;stacks=3;batchProgress=0;cycleProgress=1;hasScheme=True;ok=True];restoredOk=True;pcIdA=2;pcIdB=27`；`INTEROP2 ...activeBuildings=2;stacks=8;totalItems=13;autoBuildings=2;...buildings=[#4{...},#34{...productBx1@q86[...];auto=保持(insufficient_inventory:m0) 3/3}]`；`RESUME-PASS ... aDone=True;bDone=True;interopAggOk=True;twk01AfterRestore=0;tk03AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`。清理后 dspcore 47,100B（备份 `_saves-backup-workshop-persist3`）。
- 正常 PID44188（全开关false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无persist-auto日志/仅加载期警告1。摘录 `docs/runtime-workshop-tk03persist-seed-v1.22.log`（7行）、`runtime-workshop-tk03persist-verify-v1.22.log`（14行）、`runtime-workshop-tk03persist-normal-v1.22.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 587/0、0警告0错误；DLL 2,506,240B `6FE1BADB052E4149ED8B2A7BB9877AECC10FAA064B1C62A1B799B9507D8085AA`；Core 107,008B `81B65286D376969A40A32D77DE94692AB764653CC711485C9C36197A00DB36F8`。
- 边界：Seed测试构造；两座BasePower=0；临时原生TK03/TWK01/TW04仅内存并恢复（未实机观测TK03=0锁定）；B产物q86按物品总数；按库存签名识别；不验逐tick；未测>2座/跨星球/多工厂；无新UI/截图；无玩家调合/方案UI/K凭证自管产出；TW01/TW02暂缓。


### 第157轮：规则护栏（方案槽位提前校验 + 原生TWK01武装门控 + 初始提示）
- 代码：`AlchemyAutomation.cs` Validate 槽位校验；`AlchemyWorkshopBuilding.cs` ArmAutoScheme 原生门控；`AtelierWorkshopUi.cs` InitialStatusZh 更新；`Plugin.cs` AutoSelfTest phase1 重排加 nativeArmLocked；Core tests +3。
- 测试/实机：Core 590/0、0警告0错误；PID35656 `AlchemyWorkshopAutoTest ARMED ...nativeArmLocked=True`、`PASS ...nativeArmLocked=True;codecOk=True;oldEofOk=True;...cleanupOk=True`；正常 PID40120 无自检/自动日志/`COMPATIBLE 221/221`/仅加载期警告1。摘录 `docs/runtime-workshop-guard-auto-v1.23.log`（9行）、`runtime-workshop-guard-normal-v1.23.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：DLL 2,506,752B `22C517D934F4E71DA44841BE2118838BD38F4C7918315D27D6F0F2D7906C88EA`；Core 107,008B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`。
- 边界：坏方案ReadFrom未单独测；Arm门控仅自动自检实机（Seed/Import旁路；重放仍检天赋）；压力自检未重跑；初始提示未重拍截图；无玩家手动调合/保存启用自动UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第158轮：K类凭证取出→真实背包→解锁关键节点消耗联调（UI自检PASS）
- 测试：`Plugin.cs` UI 自检 keys 用例在 `WithdrawFixedKeys` 后新增 `Host.UnlockAlchemyKey("TWK01")` 联调（临时 TW01=1/TW02=1、移除TWK01标记、消耗真实背包1件auto_gear、finally恢复原天赋字段+清背包/组件）。无生产逻辑/Core改动。
- 实机 PID13072（`AlchemyWorkshopUiSelfTest=true`）：`PASS ... keysOk=True;keys=[...;wrOk=True;addedA=1;addedB=1;nonKeyLeft=1;unlock=[ok=unlocked;node=TWK01;consumed=key.alch.auto_gear#9867x1;inventoryAfter=1;unlockedKeys=TWK01];unlockOk=True;before=2;after=1];activeBefore=0;activeEnd=0;cleanupOk=True`。归档 `LogOutput-20261221_075659-final-pid13072.log` → `docs/runtime-workshop-unlock-ui-v1.24.log`（8行）。
- 正常 PID7584（全开关false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-自动日志/仅加载期警告1。归档 `LogOutput-20261221_075930-final-pid7584.log` → `docs/runtime-workshop-unlock-normal-v1.24.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 590/0、0警告0错误；DLL 2,507,776B `79AC47A41049E5FAA9A9036EB1158FA271525A07685EC8F2447E03FE6FA805DD`；Core 107,008B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`。
- 边界：仅Host旧关键节点解锁后端（非原生升级页原生研究）；天赋字段临时改写并恢复（未快照全PluginSaveState）；无新UI/截图/点击；仅测2个key/TWK01；正常玩法K自管产出/手动调合/自动方案UI/M类领取仍缺；TW01/TW02暂缓。


### 第159轮：旧库存迁移命令参数分支补测 + 压力自检门控后回归
- 测试：`Plugin.cs` UI 自检加单建筑省略参数；压力自检 phase6 加双建筑省略参数错误并保持旧库存；无生产/Core 改动。
- 实机：UI PID43312 `PASS ...omittedOk=True;...cleanupOk=True`；Stress PID16628 `PASS ...multiLegacyCmdOk=True;multiLegacyCmd=[legacyMigrate;ok=False;error=multiple_active_workshops_specify_entityId];...cleanupOk=True`（Arm门控后真实断电/复电/满仓/双建筑回归正常，Interop `activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2`）；Normal PID32712 无自检/自动/压力日志/`COMPATIBLE 221/221`/仅加载期警告1。摘录 `docs/runtime-workshop-legacycmd-ui-v1.25.log`（8行）、`runtime-workshop-legacycmd-stress-v1.25.log`（15行）、`runtime-workshop-legacycmd-normal-v1.25.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 590/0、0警告0错误；DLL 2,508,288B `395CE3C532841D75670FB45165D81FFEB5DC898B77AC1D37F777B7AB4E351C54`；Core 107,008B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`。
- 边界：仍直调Host（未桥接/未点击）；多建筑指定实体成功、零建筑no_active_workshop/旧库存兼容、空白参数未单测；无新UI/截图；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第160轮：旧库存迁移命令零活动/空白参数与双建筑显式实体分支补测（组合+压力自检PASS）
- 测试：`Plugin.cs` `WorkshopCoreSelfTestUpdate` 增零活动 `MigrateLegacyInventoryCommand`（""与"   "→no_active_workshop、旧库存保留）；`WorkshopAutoStressSelfTest` phase6 增显式 `_wstEntityId` 迁移成功（A echo8→9/total13→14、targetStacks3/total14）并恢复A快照；`multiLegacyCmdOk`合并。无生产/Core改动。
- 实机：PID24416 组合（`WorkshopCoreSelfTest=true`+`AlchemyWorkshopUiSelfTest=true`）`WorkshopCoreTest PASS ...zeroCmd=[...no_active_workshop];wsCmd=[...no_active_workshop];zeroLegacyCmdOk=True;...restoredStacks=0` + `AlchemyWorkshopUiTest PASS ...cleanupOk=True`；PID20776 压力自检 `AlchemyWorkshopStressTest PASS ...multiLegacyCmdOk=True;multiLegacyCmd=[...multiple_active_workshops_specify_entityId];multiLegacyExplicitCmd=[...targetStacks=3;targetTotalItems=14];...cleanupOk=True`；正常 PID28320 无自检/自动/压力日志/`COMPATIBLE 221/221`/仅加载期警告1。摘录 `docs/runtime-workshop-legacycmd2-coreui-v1.26.log`（10行）、`runtime-workshop-legacycmd2-stress-v1.26.log`（10行）、`runtime-workshop-legacycmd2-normal-v1.26.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 590/0、0警告0错误；DLL 2,509,312B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；Core 107,008B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`。
- 边界：仍直调Host（未桥接/点击）；多建筑下不存在实体、目标满堆叠/超TW03容量、含空白包裹ID(" 4 ")未单测；显式迁移仅测A有余量并立即恢复；无新UI/截图；无玩家手动调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第161轮：Core 覆盖后存活片材料统计修正（593/0；auto回归PASS）
- 代码：`AlchemyWorkshop.cs` 删除放置时 usedCounts 递增；planOps 后按 `board.SnapshotOwners()` 存活owner重算；`tests/Program.cs` 新增3项覆盖测试。
- 测试：Core 593/0、0警告0错误（整片覆盖不计不扣、分格部分保留仍计、TK03重复覆盖只计存活片并消耗1件）。
- 实机：PID38628（`WorkshopAutoSelfTest=true`）`PASS ...countsOk=True;autoOk=True;codecOk=True;nativeArmLocked=True;...oldEofOk=True;...cleanupOk=True`；正常 PID8492 无自检/自动/压力日志/`COMPATIBLE 221/221`/仅加载期警告1。摘录 `docs/runtime-workshop-overwrite-auto-v1.27.log`（9行）、`runtime-workshop-overwrite-normal-v1.27.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：DLL 未改 2,509,312B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；Core 107,520B `7DACEE995214CB239F9377FE9F2DF59811294E5E688797CCF2D9558CB2AD8782`。
- 边界：按存活放置片数非占格数；AlchemyScheme.Validate静态槽位校验仍按全部Placements（可能拒覆盖后可行方案）；TK03绑定按材料used；覆盖仅Core单测，实机仅无重叠auto回归；未重跑压力/UI/持久化自检；无新UI/截图；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第162轮：方案校验按盘面覆盖模拟（Core 595/0；auto回归PASS）
- 代码：`AlchemyAutomation.cs` `AlchemyScheme.Validate` 加 SynthesisBoard 顺序放置模拟（非法旋转/placement_rejected），存活owner统计 BaseMaterialSlots；`tests/Program.cs` 加2项测试。无 Plugin 改动。
- 测试：Core 595/0、0警告0错误（被覆盖材料不占槽 Capture成功；越界放置 Row=9→placement_rejected:0）。
- 实机：PID30672（`WorkshopAutoSelfTest=true`）`AlchemyWorkshopAutoTest PASS ...countsOk=True;autoOk=True;codecOk=True;nativeArmLocked=True;...oldEofOk=True;cleanupOk=True`；正常 PID28772 无自检/自动/压力日志/`COMPATIBLE 221/221`/仅加载期警告1。摘录 `docs/runtime-workshop-validate-auto-v1.28.log`（9行）、`runtime-workshop-validate-normal-v1.28.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：DLL 未改 2,509,312B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。
- 边界：Capture/ReadFrom提前拒绝越界/阻挡/非法旋转属行为变更（无发布旧档）；Validate不检planOps可执行性；非法旋转分支未单独测（与越界共用catch）；按存活片非占格；仅Core改动，未重跑压力/UI/持久化；无新UI/截图；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第163轮：工坊窗口真实物理鼠标点击「停止自动」验证（无代码改动）
- 实机：预览 PID38896（`AlchemyWorkshopUiPreview=true`，`opened entity=4;holdTicks=1800;stacks=4`）→ 以屏幕像素扫描确定「停止自动」中心 (1414,1245) → `dev-loop.ps1 -Mode click -X 1414 -Y 1245 -Foreground` `OK clicked left` → 2s后截图 `docs/ui-workshop-click-disarm-v1.29.png`（2560×1600，按钮高亮、页脚「当前没有自动方案」、库存不变）→ `closed-clean entity=0;activeEnd=0`。摘录 `docs/runtime-workshop-click-preview-v1.29.log`（9行）。
- 正常 PID33492（全开关false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-自动-压力-预览日志/仅加载期警告1。摘录 `docs/runtime-workshop-click-normal-v1.29.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建未变：Core 595/0、0警告0错误；DLL 2,509,312B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。
- 边界：仅物理点击无方案状态「停止自动」；其余5按钮与有方案清除分支未物理点击；click依赖可见桌面/2560×1600全屏布局，证据为截图无输入日志；本轮无生产/Core/测试改动，未重跑UI/压力/持久化自检；无新布局；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第164轮：物理点击「取出凭证」真实事务验证（Debug预览扩展，UI截图PASS）
- 代码：`Plugin.cs` 预览/清理扩展（记录背包K凭证原数量、组件种子加 `key.alch.auto_gear×2@90[mist_echo]`、清理扣回并记 `keyRestoredOk`）；无Core/生产逻辑改动。
- 实机：PID17724（`AlchemyWorkshopUiPreview=true`）`opened ...stacks=5;keyOrig=0` → `dev-loop -Mode click -X 1952 -Y 1245 -Foreground` 点击「取出凭证」→ 截图 `ui-workshop-click-withdrawkeys-v1.30.png`（K栈消失/4种14件/页脚成功提示/按钮高亮）→ `closed-clean entity=0;activeEnd=0;keyRestoredOk=True`。摘录 `docs/runtime-workshop-withdrawkeys-preview-v1.30.log`（9行）。
- 正常 PID39460（全开关false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-自动-压力-预览日志/仅加载期警告1。摘录 `docs/runtime-workshop-withdrawkeys-normal-v1.30.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 595/0、0警告0错误；DLL 2,509,824B `6E62A3830ED05F16CCD269A9374C17D933E79B78D05742BD9FA14869118B7934`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。
- 边界：仅Debug预览/清理扩展非玩家路径；已物理点击停止自动(无方案)/取出凭证(有栈)；其余4按钮、停止自动有方案、取出凭证空库存、满包未点击；背包+2由清理扣回成功间接证明（无背包截图）；K栈伪动态身份种子；坐标依赖2560×1600全屏；无玩家手动调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第165轮：一次预览中物理点击其余5个动作按钮（Debug预览扩展，5步对照图）
- 代码：`Plugin.cs` 预览扩种 glow×2/旧库存 echo×1、记录 echo/crystal/glow/key 四物品背包原数量，清理恢复背包与旧库存（keyRestoredOk/pkgRestoredOk/legacyRestoredOk）；无Core/生产逻辑改动。
- 实机：PID19880 `opened ...stacks=5;keyOrig=0;glowSeed=2;legacySeed=1`；物理点击五步均成功（存入2件1种/取出10件3种/导入1件1种/取出K凭证2件1种/已刷新）；5张截图裁切拼成 `docs/ui-workshop-click-sequence-v1.31.png`；`closed-clean ...;keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`。摘录 `docs/runtime-workshop-clickall-preview-v1.31.log`（9行）。
- 正常 PID47532（全开关false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-自动-压力-预览日志/仅加载期警告1。摘录 `docs/runtime-workshop-clickall-normal-v1.31.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 595/0、0警告0错误；DLL 2,510,848B `D314CBFD43404144A4EDAA9A2755ED86BCA4109FCD76ADB9EDFF2A95E7A29E69`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。
- 边界：仅Debug预览/清理扩展；成功分支已覆盖；未点击状态分支（停止自动有方案、存入无料/满堆叠、取出无雾核/满包、取出凭证空/满包、导入无旧库存/目标满）；背包恢复实际仅扣回；对照图裁切整屏在_tmp；坐标依赖2560×1600全屏；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第166轮：状态分支物理点击——有方案停止自动/导入成功→空/取出凭证空（Debug预览扩展）
- 代码：`Plugin.cs` 预览去K栈（4栈），经 `SeedAutoStateForPersistenceTest` 灌入 5-tick 方案（原生TWK01=0 → 摘要`自动:保持(TWK01_locked) 0/5`）；glow/legacy/package清理沿用。
- 实机：PID45560 四步真实点击均生效：停止自动→`自动:无方案`+`已停止自动方案并清除保存的方案`；导入→4种15件/`已导入旧库存 1 件（1 种）`；再导入→`没有可导入的旧库存`；取出凭证空→`自管库存中没有可取出的K类凭证（key.* 固定成品）`；`closed-clean ...keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`。摘录 `docs/runtime-workshop-stateclicks-preview-v1.32.log`（9行），裁切对照图 `docs/ui-workshop-click-states-v1.32.png`（整屏 `_tmp/states-*.png`）。
- 正常 PID48096（全开关false）：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无自检-自动-压力-预览日志/仅加载期警告1。摘录 `docs/runtime-workshop-stateclicks-normal-v1.32.log`（4行）。结束：DSPGAME0、trueFlags0、Release=部署。
- 构建：Core 595/0、0警告0错误；DLL 2,511,360B `9CBEB6D02BC45F54B0316B810FBC3E28FD56071F16F39D4BA972D41330DA6D2E`；Core 108,032B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。
- 边界：仅Debug预览/清理扩展；方案测试旁路+TWK01=0未驱动自动；已物理覆盖停止自动无/有方案、6按钮成功、导入成功→空、取出凭证成功/空；未点击：存入无料/满、取出无/满包、取出凭证满包、导入目标满余量、自动运行中停止；本轮不种K栈；背包恢复实际仅扣回/原样；对照图裁切；坐标依赖2560×1600全屏；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。
