# Atelier-Icarus · 伊卡洛斯的炼金工房

《戴森球计划》玩家侧炼金/装备/天赋整合 MOD 开发工程。目标运行时为 **BepInEx 5.4.17 + DSPCore 0.3.0**，不使用 CommonAPI/LDBTool 业务接口。

> **当前状态：v0.7.0 PROTOTYPE-ALPHA（2027-01-01 Phase 5 实机验收收官）。** 最新基线为 **Core 1058 通过 / 0 失败**、**Release 0 警告 / 0 错误**（部署 SHA256 与 Release 完全一致）：`Atelier-Icarus.dll` `EBAB3619DF447AB22D42B47F88DD216232F09345B8681984799F9DC54D870065`（`5,789,696` B）、`Atelier-Icarus.Core.dll` `3D2B5B839537C3EAA149BA592610EDCAD3E91CB42C8F6B847886AFC0BF2A4266`（`199,168` B）。Thunderstore 发布包 `dist/Atelier-Icarus-0.7.0.zip`：`4,421,313` B，SHA256 `D00925CB57F3E62F46B58316FE1ED086AD1A7095BF6CA8AA819DF806DF8B4A43`。已在真实 `DSPGAME.exe`（DSP `0.10.35.29659` + `DSPCore 0.3.0`）完成：多星工厂全量 tick 与双星分拣器压测（`409 ticks / 6.95s` PASS）、真实黑雾地面基地战（`31` 击杀、`xpDelta=155`、里程碑 `hive.first.Ocean`、掉落 `11` 件，[截图](docs/verify_20270101_p5_darkfog_combat.png)）、28 条凭证从 B 阶段全面迁移至 A 阶段炼金工坊独占（`bStageRecipes=0`，合成器 `17/17` 纯净格，[截图](docs/verify_20270101_p5_replicator_migrated.png)）、双 3D 建筑动画与程序化 VFX（`Sprites/Default`，[工坊 VFX](docs/verify_20270101_p5_workshop_vfx_a.png) / [校准釜 VFX](docs/verify_20270101_p5_cauldron_vfx_hi_a.png)）、5 种原版基础矿材及天赋树审阅文档 [TALENT_TREE_REVIEW.md](docs/TALENT_TREE_REVIEW.md)。图标重绘按要求暂缓。

## 先读这些

- **完整开发文档（权威总入口，2027-01-01 Phase 5）**：[docs/伊卡洛斯的炼金工房-完整开发文档.md](docs/伊卡洛斯的炼金工房-完整开发文档.md)（架构、源码清单、六大子系统实现、实机验收矩阵、§6 对照设计稿差距总表）
- **天赋树及节点审阅稿（供决策变更与调数值）**：[docs/TALENT_TREE_REVIEW.md](docs/TALENT_TREE_REVIEW.md)（全部 219 个节点 + 2 项独立科技 + 5 项差异 + 8 项决策清单）
- **最新设计修正**：[docs/TALENT_TECH_REDESIGN_v1.2.md](docs/TALENT_TECH_REDESIGN_v1.2.md)（天赋改为原生科技手动研究/消耗天赋点物品；F9原型与内部TalentPoints主路径已被取代）
- **当前进度与权威状态**：[PROGRESS.md](PROGRESS.md)
- **当前实现与验收分层总表**：[docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md)（最新为文末 `AR` 节）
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
| `tests/Atelier-Icarus.Core.Tests/` | 纯逻辑离线回归（当前1058通过/0失败；2027-01-01 Phase 5） |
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
