# 停止开发审查快照 · Atelier-Icarus（2026-12-19 第50轮末）

> **结论先行：当前是 v0.7.0 PROTOTYPE-ALPHA，未完成定稿 MOD，不应作为完整可玩游戏发布。** 用户已要求停止开发审查；自动目标为 `paused`（50轮）。本快照是审查入口，逐项真实边界见 [DESIGN_CONFORMANCE.md](DESIGN_CONFORMANCE.md)。

## 1. 审查先看：测试存档当前状态（重要）

- 游戏现已停止；最后进程 PID41176 自动退出并归档 `LogOutput-20261219_213105-final.log`（20,512,552 bytes）。
- 该归档真实包含：
  - `[UpgradePanel] visible=True`
  - `[UpgradePanel] ok=allocated;node=combat.fire.r06.c0;levels=1;rank=1;pointsLeft=0;tree=fire`
  - `[PluginStateCodec] EXPORT initialized=True points=0 level=1`
- 最后截图 `docs/ui-prototype-upgrade-reset-preview-v0.7-crop.png` 显示的是**Reset二次确认与预览**：`Refund preview: +1 ordinary point(s); 0 specialization(s) will clear; 0 unlocked key(s) stay unlocked; consumed key vouchers are NOT returned; legacy conversion 0.` **没有点击确认Reset**；归档也没有reset成功。
- 实际存档文件 `_lastexit_.dspcore` 31,038 bytes，mtime **2026-12-19 21:30:08**；同时间`_lastexit_.dsv`10,776,295 bytes、`_lastexit_.moddsv`2,085 bytes。当前测试档保存的是**0点、火力普通`combat.fire.r06.c0`已投1级**（由实际日志/界面推断其唯一rank，未另读二进制verify逐字段；点0已直接由EXPORT确认）。
- 因此：**不要将当前测试存档当干净验收基线**。若审查后继续，只能启动专用清理流程或换全新档；不要误以为第48轮重置已把存档恢复。
- 历史受污染档`_saves-polluted-r33/`仍仅用于开发调试。`_saves-backup-r14/`原始备份测试背包近满，不宜做入包/凭证准备验收。

## 2. 最终构建与开关

- 版本：**v0.7.0 PROTOTYPE-ALPHA**，GUID `com.ateliericarus.mod`，显示名“伊卡洛斯的炼金工房”。
- 最终Release与部署DLL哈希完全一致：
  - `Atelier-Icarus.dll` **2,264,064 bytes** SHA256 **`B7CC0D7B8F79216DE8ABA172C467A6DB1DAEB0C17D13E3C0FB2BBC9F90E1C28F`**
  - `Atelier-Icarus.Core.dll` **62,976 bytes** SHA256 **`E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`**
- Core离线测试：**486 passed / 0 failed**；Release：**0警告 / 0错误**（`docs/build-and-test-latest.log`）。
- 配置：`PrototypeUpgradePanel = true`（F9切换的原型UI，默认隐藏；不是Debug刷取开关）。所有`Debug.*SelfTest`、`LootPersistSeed/Verify`、`CalibrationStationPersist*`等均`false`。
- 运行时：BepInEx5 + DSPCore0.2.0；本工程不使用CommonAPI/LDBTool；未注册`inc`；未接DSPQualitySystem。游戏日志里其他MOD既有告警与本MOD区分看`[Atelier-Icarus]`。
- 最终审查时游戏已停止，不需要继续运行。

## 3. 可以审查的实际交付（按成熟度）

### A. 有原定稿需求证据的已交付项

| 内容 | 真实状态 | 审查材料 |
|---|---|---|
| Seedream全量原画/图标 | v0.4.0实机接入：物品73/73原画→104最终嵌入图，238/238物品最终图；科技主题41/41、219/219天赋节点绑定 | `docs/ART_PIPELINE.md`、`assets/`、各轮日志 |
| 唯一自定义标签压缩 | 从6自定义标签压到唯一“炼金工房”Tab；238物品唯一格、30×8分布；15装配配方无重复；实机截图 | `docs/UI_UNIFIED_TAB_v0.5.md`、`docs/ui-v0.5-*.png` |
| 校准台原型 | 自定义克隆建筑、真实Storage/电网、T1–T5/Legend工时、缺料/补电/断电/满仓/连续任务/真实磁盘恢复/TWK02定向/堆叠10；目前最充分的实机子系统 | `docs/CALIBRATION_STATION_v0.6.md`及对应`runtime-calibration-*.log` |

### B. 仅后端、规则、自检可审查（不是可玩完整功能）

| 内容 | 已验证到哪一层 | 不能据此宣称 |
|---|---|---|
| 天赋规则/持久化 | Core486/0；真实AIC2保留点/rank/key/gear；自动初始1点磁盘恢复证据；`talent.allocate/unlock/level/milestone/reset`、`talent.combat.allocate/unlock/status` | 没有真实XP/等级/里程碑事件源；缺1点来源不臆造；无正式四分支UI和完整玩家流程 |
| 战斗天赋正负向 | 火力单树正链row5/10/15/20/25真实凭证、3星契、专精0、冠冕、关键不扣点、两步重置返24；错误分支row15/20拒绝且不耗券；重复row10拒绝；AIC2内存roundtrip | 只火力树；生存/机动全链未实机；错误分支全组合/跨系误用未逐项；不改变Mecha效果 |
| 五槽装备 | 180变体注册稳定键；Core仅已投战斗普通加、总有效≤3；真实磁盘非空五槽/gearBonuses跨进程恢复；卸装/替换 | 无拥有校验/扣物品/装备UI；无实际属性写回；不是可玩装备 |
| 黑雾掉落 | Core保底/三类互斥/轮转；238/238运行时ID；`loot.grant`真实入包；重复不重发；AIC2磁盘跨进程恢复loot并拒绝重复；满包准备失败路径不提交 | 无真实黑雾击杀源/外部订阅/原版Hook；装备/炼金真实消耗链未接；r33测试档污染 |
| 升级UI原型 | F9可切换Unity IMGUI深色不透明浮层；真实鼠标点击Fire普通+1使面板点数1→0、显示动作结果；Reset两步确认及返点预览 | **F9浮层不是原版科技页升级标签/定稿UI**；英文调试风、缺完整节点/图标/关键正向/三选一；见下节 |

### C. 尚未实现的大范围目标

- **炼金工坊主体**：自管库存、玩家正常入口、自动调合/助手替代、完整配方链、全量特性/品质/融合、长期运行等未落地；Core只有16条精简特性规则，不是定稿全量。
- **旧206项机甲科技替换**：未隐藏、未清`UnlockFunctions`、未拦截真实旧函数新档；属于发布阻断项。
- **实际玩家侧效果**：无Mecha属性聚合/受控Harmony写回/可逆基线；装备、天赋当前不改变任何实际战斗数值。
- **完整原版流程验收**：没有干净新档自然制作/建造校准台、真实掉落来源、正常玩家升级到5/10/…/50自动发点、四分支统一升级页真实正常操作、反复存读/拆装属性回归、多人。
- **内容/配方规模**：当前238物品+1机器、15装配+1校准台建造配方，远非定稿全量装备/炼金内容；定稿35装备配方框架未完整按RecipeProto落地，校准走动态组件，是需确认的架构替代。

## 4. 升级 UI 原型：审查时重点看

最终代码新增`PrototypeUpgradePanel`和`Host.ResetPreviewText()`：只在F9面板显示后端摘要与少量测试按钮，不改变规则、不发资源。

- 默认配置`true`但初始隐藏；不按键无浮层；F9显示/隐藏。
- 第47轮初版透明背景串字已由第48轮不透明深色纹理修复；截图证据：
  - 初始：`docs/ui-prototype-upgrade-opaque-v0.7-crop.png`
  - 真实点击Fire后（`points0 / FIRE spent1`）：`docs/ui-prototype-upgrade-opaque-fire-v0.7-crop.png`
  - 不透明确认页：`docs/ui-prototype-upgrade-opaque-confirm-v0.7-crop.png`
  - 第48轮确认后复位（独立上一进程）：`docs/ui-prototype-upgrade-opaque-reset-v0.7-crop.png`
  - 第49轮关键按钮初始：`docs/ui-prototype-upgrade-keybuttons-v0.7-crop.png`
  - 缺凭证反馈：`docs/ui-prototype-upgrade-key-twk01-missing-v0.7-crop.png`、`...key-fire-key-missing-v0.7-crop.png`
  - **第50轮暂停点**：`docs/ui-prototype-upgrade-reset-preview-v0.7-crop.png`（仅预览，当前档未回滚）
- 面板只含：三系各一个普通测试按钮（Fire/Survival/Mobility r06.c0）、TW04/TW05两个炼金普通按钮；8个关键尝试按钮（7炼金关键+Fire CK-5）只测到缺凭证负向；Reset两步确认+动态预览；Close。
- 关键正向解锁通过UI、生存/机动按钮、全量节点、专精三选一、tooltip/灰显锁定原因、原版科技页升级标签挂载、中文最终美术全部未做。
- 使用说明/限制全文：`docs/UPGRADE_UI_PROTOTYPE_v0.7.md`。

## 5. 已知缺陷、设计偏差与风险清单

1. **最终完成度偏差最大**：完整可玩核心内容（炼金工坊、旧科技替换、实际属性）未开始/未完成；不可用486测试或238注册数掩盖。
2. **UI入口偏差**：F9 IMGUI仅原型，违反/未达到v1.1“原版科技页>升级标签内统一四分支”的最终入口；必须决定后续迁移到`UITechTree`/允许的自绘升级页组件，并做S5。
3. **英文深色调试样式**非最终中文美术；空白多、字号小、无图标/动画/节点树。未验证其他分辨率/输入法。
4. **预置动作为测试性**：分配按钮固定测试节点，非玩家浏览全量节点自然解锁；Reset可真实改测试档，务必先备份/换新档。
5. **测试证据混合**：harness内存自检、真实实机tick/磁盘、真实UI点击、Core离线结论要分开引用；每份文档已分层，但审查应以原始日志与当前哈希为准。
6. **旧短归档/污染档**：第44轮短归档已由第45轮补全；r33污染档、r14满包备份和最终points0测试档不能混作干净发布验收。
7. **未实现属性/技能**：有效等级只是后端数值；无任何实际战斗效果可审查。
8. **旧设计方向不得复活**：五槽玩家侧/三系战斗保留，炼金只是第四分支，星契同分支3件，Boss三类互斥专用，旧档不支持/不折算。

## 6. 原始设计依据与文档导航

- 当前依据：[现行开发文档](../../开发文档/伊卡洛斯的炼金工房-开发文档.md)（2026-12-20合并取代旧v1.0/v1.1稿）；v0.4装备/天赋素材与`整合设计_v1.1`初稿CSV仅作参考。本快照是历史审查记录，之后的状态见现行文档与HANDOFF。
- 审查矩阵：[DESIGN_CONFORMANCE.md](DESIGN_CONFORMANCE.md)（逐领域✅/🟡/❌/⚠️）。
- 当前进度：[PROGRESS.md](../PROGRESS.md)（顶部权威快照+历史轮次证据）。
- 每轮流程：[ROUND_CLOSE_CHECKLIST.md](ROUND_CLOSE_CHECKLIST.md)。
- 工程入口：[README.md](../README.md)。
- 专项报告：校准台、图标、单标签、天赋、装备、掉落、升级原型文档均在本`docs/`。

## 7. 停止时目标与后续建议

- 自动目标`goal-863eb11d-e4c6-492a-a919-0288a2add87c`已`paused`，本轮不标记完成。
- 若用户审查后恢复开发，建议顺序：
  1. 先用全新干净档，明确清理当前0点/Fire1测试档；
  2. 定稿UI入口实现方案（原版升级标签 vs同页自绘组件），替换F9调试风原型；
  3. 实际Mecha写回/基线还原/受控Harmony小切片并实机证明；否则装备天赋仍是后端；
  4. 旧206科技停用替换先做规格与Spike；炼金工坊主体与全量数据另行规划；
  5. 每次重建/变更后更新本快照哈希与证据，不用旧归档冒新构建。
