# Atelier-Icarus · 伊卡洛斯的炼金工房

《戴森球计划》玩家侧炼金/装备/天赋整合 MOD 开发工程。目标运行时为 **BepInEx 5.4.17 + DSPCore 0.3.0**，不使用 CommonAPI/LDBTool 业务接口。

> **当前状态：v0.7.0 PROTOTYPE-ALPHA（最新代码里程碑：2027-01-02 天赋树 v2 全量重构 — 离线 Core 999 通过 / 0 失败、Release 0 警告 / 0 错误，`edc046b`；按要求暂缓部署与实机验收）。** 未部署 Release 产物：`Atelier-Icarus.dll` `2DADEA7BD40538F467E3EBF12DF5A9898A4B4DDEA13950555317F0AF6CD14348`（`6,101,504` B）、`Atelier-Icarus.Core.dll` `6D668E3C528F9F4CB8252DBF8317A0AB1418252A377D43BDDB8958F9F1628B57`（`202,752` B）。v2 核心变更：精简为 **143 天赋 + 2 独立科技 = 145**（无主之地从上到下 `page=1` 布局 0 碰撞）、删除全部 20 个位移天赋、无限等级与 8 个恒定 1 点无限节点（`TalentPointStack=1000`、`INF-M3` `128` 无人机封顶 + `+5 m/s/级` + 每 4 级 `+1` 连建）、双基线三层数值写回（含 `GameHistoryData` 全局伤害与战舰倍率、12 舰队动态扩容）、30 个战斗关键节点重设计、20 张 Seedream 5.5 新图标（`61/61 complete`）。**最新实机 `DSPGAME.exe` 验收基线仍为 2027-01-01 Phase 5**（提交 `837aa91`，Core `1058/0`、`Atelier-Icarus.dll` `EBAB3619...`、`dist/Atelier-Icarus-0.7.0.zip` `D00925CB...`：多星压测、真实黑雾基地战 [截图](docs/verify_20270101_p5_darkfog_combat.png)、B→A 28 凭证迁移 [截图](docs/verify_20270101_p5_replicator_migrated.png)、双 3D 建筑 VFX [工坊](docs/verify_20270101_p5_workshop_vfx_a.png) / [校准釜](docs/verify_20270101_p5_cauldron_vfx_hi_a.png)）。

## 先读这些

- **完整开发文档（权威总入口，2027-01-01 Phase 5）**：[docs/伊卡洛斯的炼金工房-完整开发文档.md](docs/伊卡洛斯的炼金工房-完整开发文档.md)（架构、源码清单、六大子系统实现、实机验收矩阵、§6 对照设计稿差距总表）
- **天赋树审阅历史基线（v1 219+2 节点，顶部含 v2 落地摘要）**：[docs/TALENT_TREE_REVIEW.md](docs/TALENT_TREE_REVIEW.md)
- **最新设计修正**：[docs/TALENT_TECH_REDESIGN_v1.2.md](docs/TALENT_TECH_REDESIGN_v1.2.md)（天赋改为原生科技手动研究/消耗天赋点物品；F9原型与内部TalentPoints主路径已被取代）
- **当前进度与权威状态**：[PROGRESS.md](PROGRESS.md)
- **当前实现与验收分层总表**：[docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md)（最新为文末 `AS` 节）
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
| `tests/Atelier-Icarus.Core.Tests/` | 纯逻辑离线回归（当前 999 通过 / 0 失败；2027-01-02 天赋树 v2 代码里程碑，实机验收暂缓） |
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
