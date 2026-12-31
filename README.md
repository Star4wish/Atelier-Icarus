# Atelier-Icarus · 伊卡洛斯的炼金工房

《戴森球计划》玩家侧炼金/装备/天赋整合 MOD 开发工程。目标运行时为 **BepInEx 5.4.17 + DSPCore 0.3.0**，不使用 CommonAPI/LDBTool 业务接口。

> **当前状态：v0.7.0 PROTOTYPE-ALPHA（2027-01-01 Phases 1–4 实机验收收官）。** 最新基线为 **Core 1043 通过 / 0 失败**、**Release 0 警告 / 0 错误**（部署 SHA256 与 Release 完全一致）：`Atelier-Icarus.dll` `EB47523C22A25CED56E9076D8A90A1C2D562852A3EC70F977CF206C9B1E9DE61`（`5,744,640` B）、`Atelier-Icarus.Core.dll` `F5E5FA7CB088F3019820AB55175481F79A9F788A1340DEA78419B3194B4B3871`（`196,608` B）。Thunderstore 发布包 `dist/Atelier-Icarus-0.7.0.zip`：`4,399,818` B，SHA256 `C752F22B907C96477A42466515AE6AF58C7D86E8B25E66E5DB6D15AB2B6DA8EB`。已在真实 `DSPGAME.exe`（DSP `0.10.35.29642` + `DSPCore 0.3.0`）完成：双 3D 建筑升级与非 Storage `PBR Standard` 渲染（[炼金工坊 a](docs/verify_20270101_p2_workshop_3d_a.png)、[炼金缶 b](docs/verify_20270101_p2_cauldron_3d_b.png)）、5 张 Seedream 5.5 图标、A 阶段 31 条配方与 `AlchemyPieceCatalog` 定稿（零“草稿”残留）、升级页避让 `Mechanical Dawn` `3993`/`3994`（`page1VisibleTechs=325; page1CollisionPairs=0`）、39 个战斗关键天赋与主动技能 `Alt+1..5` 热键（`CombatKeyTest` & `DarkFogCombatTest` 全 PASS）、7 项实测 `LDB.enemies` 精英/Boss 映射及 `TESTMD` 零污染回归。剩余长期 P3 项见完整开发文档 §6。

## 先读这些

- **完整开发文档（权威总入口，2026-12-30）**：[docs/伊卡洛斯的炼金工房-完整开发文档.md](docs/伊卡洛斯的炼金工房-完整开发文档.md)（架构、源码清单、六大子系统实现、实机验收矩阵、炼金缶 3D 模型与升级科技页重排、§6 六大类逐项差距清单与路线图）
- **最新设计修正**：[docs/TALENT_TECH_REDESIGN_v1.2.md](docs/TALENT_TECH_REDESIGN_v1.2.md)（天赋改为原生科技手动研究/消耗天赋点物品；F9原型与内部TalentPoints主路径已被取代）
- **当前进度与权威状态**：[PROGRESS.md](PROGRESS.md)
- **当前实现与验收分层总表**：[docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md)（最新为文末 `AO` 节）
- **对照设计矩阵**：[docs/DESIGN_CONFORMANCE.md](docs/DESIGN_CONFORMANCE.md)
- **Dot-DSPMutators 拆分方案与用户五项答复口径**：[docs/DOT_MUTATORS_SPLIT_AND_USER_REPLIES_20261220.md](docs/DOT_MUTATORS_SPLIT_AND_USER_REPLIES_20261220.md)
- **配方页签/TabSlot/GridIndex 规范审计**：[docs/RECIPE_TAB_GRID_AUDIT_v1.2.md](docs/RECIPE_TAB_GRID_AUDIT_v1.2.md)
- **每轮开发收尾流程**：[docs/ROUND_CLOSE_CHECKLIST.md](docs/ROUND_CLOSE_CHECKLIST.md)
- **停止开发审查历史入口（2026-12-19 第50轮）**：[docs/FINAL_REVIEW_SNAPSHOT.md](docs/FINAL_REVIEW_SNAPSHOT.md)
- **Seedream图标管线**：[docs/ART_PIPELINE.md](docs/ART_PIPELINE.md)
- **升级页原型（历史非定稿UI）**：[UPGRADE_UI_PROTOTYPE_v0.7.md](docs/UPGRADE_UI_PROTOTYPE_v0.7.md)（F9浮层，仅交互原型）
- **子系统历史报告**：[校准台](docs/CALIBRATION_STATION_v0.6.md)、[天赋后端](docs/TALENT_BACKEND_v0.6.md)、[装备后端](docs/EQUIPMENT_BACKEND_v0.6.md)、[掉落后端](docs/LOOT_BACKEND_v0.6.md)、[UI单标签](docs/UI_UNIFIED_TAB_v0.5.md)

## 工程结构

| 路径 | 内容 |
|---|---|
| `src/Atelier-Icarus.Core/` | 无Unity依赖的纯规则：`Alchemy`、`TraitsAndQuality`、`Equipment`（含校准/定向/装配）、`Talents`、`Loot` |
| `src/Atelier-Icarus/` | BepInEx插件、DSPCore内容注册、校准台/炼金工坊组件、AIC2持久化、战斗关键天赋桥接、嵌入图标与 `Assets/Models`（炼金缶 & 炼金工坊 `.dspm` + 贴图） |
| `tests/Atelier-Icarus.Core.Tests/` | 纯逻辑离线回归（当前1034通过/0失败；2027-01-01 Wave C） |
| `assets/` | Seedream 5.5 原画、最终PNG、联系表、映射与批次证据 |
| `thunderstore/` | Thunderstore/r2modman 发布元数据（`manifest.json`、`README.md`、`CHANGELOG.md`、`icon.png`） |
| `docs/` | 按子系统/轮次的真实证据、失败更正、设计与验收边界 |
| `tools/` | `build-and-test.ps1`、`deploy.ps1`、`pack-thunderstore.ps1`、`build_calibration_cauldron.py`、`build_alchemy_workshop_model.py`、图标生成/校验脚本 |

## 构建

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/build-and-test.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/deploy.ps1
```

需要环境中的游戏路径与DSPCore引用；构建警告/测试计数/部署哈希以 `PROGRESS.md` 当前快照为准。

## 重要边界

- **不兼容既有旧存档，旧科技折算固定0**；旧测试档仅作开发harness试验且部分已被标记不可信。
- 校准台/天赋/装备/掉落的历史实机验证多由默认关闭调试harness完成，不等同正常玩家入口或实际战斗效果；2026-12-29 Waves 1–4 代码里程碑当时只有 Core 离线测试与 Release 编译，随后同日完成实机验收，2026-12-30 完成校准台 `LiveSelfTest` 与炼金缶 3D 模型实机验收（见 [PROGRESS.md](PROGRESS.md) 顶部）。
- 详细“已完成/局部后端/未实现/偏离原设计”一律以 [docs/DESIGN_CONFORMANCE.md](docs/DESIGN_CONFORMANCE.md) 为准。
