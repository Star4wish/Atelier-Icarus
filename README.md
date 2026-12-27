# Atelier-Icarus · 伊卡洛斯的炼金工房

《戴森球计划》玩家侧炼金/装备/天赋整合 MOD 开发工程。目标运行时为 **BepInEx 5.4.17 + DSPCore 0.2.0**，不使用 CommonAPI/LDBTool 业务接口。

> **当前状态：v0.7.0 PROTOTYPE-ALPHA，未完整可玩。** 已实机验证的重点是单标签内容整合、Seedream图标接入、校准台原型闭环，以及天赋/装备/黑雾掉落的持久化后端；实际升级页UI、炼金工坊、旧机甲科技替换、Mecha属性写回与战斗补丁仍未实现。

## 先读这些

- **⚠️ 最新设计修正（优先于下面原型）**：[docs/TALENT_TECH_REDESIGN_v1.2.md](docs/TALENT_TECH_REDESIGN_v1.2.md)：天赋改为原生科技手动研究/消耗天赋点物品；F9原型与内部TalentPoints主路径已被取代。

- **停止开发审查入口（2026-12-19 第50轮）**：[docs/FINAL_REVIEW_SNAPSHOT.md](docs/FINAL_REVIEW_SNAPSHOT.md)（先看：最终构建、已完成/原型/未实现、当前测试存档points0/Fire1污染状态）
- **当前进度与权威状态**：[PROGRESS.md](PROGRESS.md)
- **新对话先看·停止开发交接（2026-12-20）**：[../开发文档/HANDOFF_20261220.md](../开发文档/HANDOFF_20261220.md)
- **当前实现与验收分层总表（先看）**：[docs/CURRENT_IMPLEMENTATION_STATUS.md](docs/CURRENT_IMPLEMENTATION_STATUS.md)
- **Dot-DSPMutators 拆分方案与用户五项答复口径**：[docs/DOT_MUTATORS_SPLIT_AND_USER_REPLIES_20261220.md](docs/DOT_MUTATORS_SPLIT_AND_USER_REPLIES_20261220.md)
- **配方页签/TabSlot/GridIndex 规范审计**：[docs/RECIPE_TAB_GRID_AUDIT_v1.2.md](docs/RECIPE_TAB_GRID_AUDIT_v1.2.md)
- **对照原始定稿v1.1的设计符合矩阵**：[docs/DESIGN_CONFORMANCE.md](docs/DESIGN_CONFORMANCE.md)
- **每轮开发收尾流程**：[docs/ROUND_CLOSE_CHECKLIST.md](docs/ROUND_CLOSE_CHECKLIST.md)
- **Seedream图标管线**：[docs/ART_PIPELINE.md](docs/ART_PIPELINE.md)
- **升级页原型（非定稿UI）**：[UPGRADE_UI_PROTOTYPE_v0.7.md](docs/UPGRADE_UI_PROTOTYPE_v0.7.md)（F9浮层，仅交互原型）
- **子系统报告**：[校准台](docs/CALIBRATION_STATION_v0.6.md)、[天赋后端](docs/TALENT_BACKEND_v0.6.md)、[装备后端](docs/EQUIPMENT_BACKEND_v0.6.md)、[掉落后端](docs/LOOT_BACKEND_v0.6.md)、[UI单标签](docs/UI_UNIFIED_TAB_v0.5.md)

## 工程结构

| 路径 | 内容 |
|---|---|
| `src/Atelier-Icarus.Core/` | 无Unity依赖的纯规则：`Alchemy`、`TraitsAndQuality`、`Equipment`（含校准/定向/装配）、`Talents`、`Loot` |
| `src/Atelier-Icarus/` | BepInEx插件、DSPCore内容注册、校准台组件、AIC2持久化、Interop后端、嵌入图标 |
| `tests/Atelier-Icarus.Core.Tests/` | 纯逻辑离线回归（当前483通过/0失败） |
| `assets/` | Seedream原画、最终PNG、联系表、映射与批次证据 |
| `docs/` | 按子系统/轮次的真实证据、失败更正、设计与验收边界 |
| `tools/` | `build-and-test.ps1`、`deploy.ps1`、图标生成/校验脚本 |

## 构建

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/build-and-test.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/deploy.ps1
```

需要环境中的游戏路径与DSPCore引用；构建警告/测试计数/部署哈希以 `PROGRESS.md` 当前快照为准。

## 重要边界

- **不兼容既有旧存档，旧科技折算固定0**；旧测试档仅作开发harness试验且部分已被标记不可信。
- 校准台/天赋/装备/掉落的多数验证由默认关闭调试harness完成，不等同正常玩家入口或实际战斗效果。
- 详细“已完成/局部后端/未实现/偏离原设计”一律以 [docs/DESIGN_CONFORMANCE.md](docs/DESIGN_CONFORMANCE.md) 为准。
