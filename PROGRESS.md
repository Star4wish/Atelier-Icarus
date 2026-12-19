# 开发进度基线 · CORE-ALPHA（2026-12-19）

> 自动化开发触发后首轮真实成果。此前 `create_goal` 因定时消息不是直接人类回合被工具拒绝，未建立目标记录；本文件作为持久进度。以下只报告已有代码/构建/测试/实机日志证明的内容。

## 1. 本轮已完成并有证据

### 1.1 独立工程与依赖边界

- 独立工程（2026-12-19下午已将工程标识与工程文件夹统一改为 **Atelier-Icarus**），不修改其它 MOD 源码；重部署使用覆盖前 `.prev` 备份（见 `tools/deploy.ps1`）。旧名部署目录已归档，不留在 BepInEx 插件扫描路径中。
- 插件仅引用 BepInEx `BepInEx.dll`、BepInEx 自带 `0Harmony.dll`、官方 DSPCore 0.2.0 DLL、本地游戏程序集（GameLibs引用仅编译期）；无 CommonAPI/LDBTool/DSPModSave/BuildBarTool 引用。`Atelier-Icarus.Core.dll` 无 Unity/DSPCore 引用。

### 1.2 纯逻辑核心（netstandard2.0，可离线测试）

| 模块 | 已实现内容 |
| --- | --- |
| `Alchemy.cs` | 10位成分码严格解析→元素/3×3 OccupiedMask/LinkMask；90°旋转×4、水平镜像；普通/反转模板（5×5官方示例两孔）；放置越界/孔位校验；默认整块覆盖 vs `cellOnlyOverwrite` 分割；撤销/移除owner；TK01整片元素调律、TK02整片连结赋形；四邻边连结、同属性指定格命中、满行满列、填充统计 |
| `TraitsAndQuality.cs` | 16个特性目录（品质链、精英5、Boss3）；特性融合规则匹配、候选去重/cap3或4、结果不重复、深度1/2；材料加权平均half-up；完整v1.1品质公式：TS/TA/TW各修正、P_raw/P_effective、三特质条件、四相/深融计数输入、Boss源质回响/不灭炉心/终焉赋格效果、品质夹取、完成度额外产出 |
| `Talents.cs` | 炼金分支17普通+7关键目录；战斗三系156普通+39关键目录与计数、3启明/9星契/9冠冕映射；普通点扣点、关键节点0点；炼金关键前置+消耗特定道具；战斗关键行门槛/专精锁定/同一星契3次消耗/冠冕独立；装备加成仅战斗已投普通节点每次封顶3→有效≤6，绝不影响炼金/关键；每级+1且5的倍数级额外+2账本；旧科技折算常量0、无遗留状态 |
| `Equipment.cs` | 5基底（光子长矛/弹幕阵列/偏导护盾/复合装甲/曲率推进器）×3MK×3稀有×4模板=180固定变体，稳定键、节点加成模式（精良2×+1/稀有3条合计4/传说4条合计8）且仅战斗普通节点；校准T1–T5/Legend允许MK与稀有度范围、四模板roll、TWK02定向锁定模板；五槽EquipLoadout替换/卸下/节点合计封顶 |
| `Loot.cs` | 5精英核心+3Boss独立特质核心、baseQuality/元素/码；普通/精英/Boss确定性掉落：精英=Tn核心+校准Tn，Boss每次=装备专用首领源质+传说校准数据+轮转独立特质核心；有界eventId去重、轮转仅在成功接受新Boss事件后推进；精英不推进；普通校准可配置；用途互斥矩阵（源质仅装备合成、Boss特质核心仅炼金继承、精英核心仅炼金/指定配方、校准仅校准、凭证仅天赋解锁） |

### 1.3 离线验证

- `docs/test-run-latest.log`：**RESULT passed=446 failed=0**，含组件解析/旋转/覆盖、链接/指定格/满行列、品质各阶段与上下限、特性融合/去重/深度、180变体与校准、两币天赋/星契3次/旧科技0点/每5级+2、Boss掉落互斥/幂等/轮转、端到端烟测。
- 测试执行：`dotnet run --project tests/Atelier-Icarus.Core.Tests/Atelier-Icarus.Core.Tests.csproj -c Release`。

### 1.4 实机排错历史（工程重命名前）

- 第一次实机加载（旧名，PID17432）：BepInEx识别并加载插件，但 `SaveAuto<PluginSaveState>` 报 `Auto save state ... does not declare any [CoreSaveField] members`；历史摘录 `docs/runtime-attempt1-awake-failure.log` 仍保留当时的旧类型名。这是真实踩坑，已停止游戏。
- 修复：给保存状态全部支持字段加 `[CoreSaveField]`，移除非必要 `string[]` 字段；重建、重部署后旧名版本在 PID35380 加载通过（历史完整日志：`DSP-MPD-runtime-debug/logs/LogOutput-20261219_040421-final-pid35380.log`）。
- 首轮踩坑（SaveAuto 必须显式 `[CoreSaveField]`、不支持成员需调整）已记入 `procedures/_inbox.md`。

### 1.5 Atelier-Icarus 重命名与复验（2026-12-19）

- 工程根文件夹 `IcarusAtelier/` → **`Atelier-Icarus/`**；子目录/项目文件：`src/Atelier-Icarus.Core/Atelier-Icarus.Core.csproj`、`src/Atelier-Icarus/Atelier-Icarus.csproj`、`tests/Atelier-Icarus.Core.Tests/Atelier-Icarus.Core.Tests.csproj`。旧 `bin/obj` 已清除并重新生成，不含旧程序集。
- 程序集：`Atelier-Icarus.dll`、`Atelier-Icarus.Core.dll`、`Atelier-Icarus.Core.Tests.dll`。C# 命名空间不能含连字符，使用 `AtelierIcarus` / `AtelierIcarus.Core`；插件 GUID 改为 `com.ateliericarus.mod`，日志前缀 `[Atelier-Icarus]`，中文显示名“伊卡洛斯的炼金工房”保持不变。
- `tools/build-and-test.ps1` 实跑退出码0并输出 `BUILD_AND_TEST_OK`；测试 **RESULT passed=446 failed=0**，插件 **0警告0错误**，记录 `docs/build-and-test-latest.log`。
- `tools/deploy.ps1` 部署到 `BepInEx/plugins/Atelier-Icarus/`；旧 `plugins/IcarusAtelier/` 整体归档到 `_tmp/old-IcarusAtelier-deploy-20261219-090333`，不在插件扫描路径，无旧配置需迁移，部署记录 `docs/deploy-rename-latest.log`。
- 重命名后实机启动（手册 `dev-loop.ps1 -Mode up -RequireSave`，正常经Steam启动并进档）：游戏 PID **19920**；BepInEx 日志出现 `[Atelier-Icarus] BepInEx5 + DSPCore bound guid=com.ateliericarus.mod version=0.1.0; mod=Atelier-Icarus; ...`，无旧命名空间/GUID加载或异常；DspBridge `/health` `status=ok, gameLoaded=true, snapshotTick=234889`。当前证据 `docs/runtime-loaded.log`、`docs/dspbridge-health.json`、`docs/launch-up-latest.log`。
- 验证后 `dev-loop -Mode down -GraceSec 30` 优雅退出，`DSPGAME_stopped=true`；最终完整日志归档 `DSP-MPD-runtime-debug/logs/LogOutput-20261219_090542-final-pid19920.log`。
- 本地 Release 与部署 DLL 哈希一致：`Atelier-Icarus.dll` SHA256 `DFD5FBDDA7FB31ABDD7FE283CD7C49DEEA5D4D2247AAA76E524B8B6955032E38`；`Atelier-Icarus.Core.dll` SHA256 `51DA0AA48FDC2EC9F86933C4EEA5A13E4C19467441B26C7CB180B6CAED2E7EAD`。

## 2. 尚未实现（不得宣称完成）

- **游戏内容注册**：尚未向 DSPCore 注册任何 ItemProto/RecipeProto/TechProto/建筑/配方/本地化/图标，因此游戏内没有可见的新物品/科技/炼金工坊/校准台。当前 DspBridge目录仍只有其它MOD/原版物品。
- **玩家侧五槽装备与战斗补丁**：尚未编写 Harmony/受控补丁；未替换 `UIMechaWindow`、未重绑存储、未改 `Mecha`/`SkillSystem`/虚拟弹药/护盾吸收/属性重算导出还原，也没有实机五槽证据。
- **四分支升级页UI**：尚未把面板/配方/升级标签页接入游戏；Core仅有分支/映射数据逻辑，没有真实UI。
- **旧机甲科技新档替换**：Core无折算字段，但游戏内隐藏/拦截旧206科技、`UnlockTechFunction`/UI/基线重置尚未实现，更未实机验证。
- **完整炼金核心**：已实现盘面/品质/基础融合/17节点数值；未实现七触媒全部求值、属性/连结辅助技能之外的完整placement planOps、Resolia/Transfia等特殊触媒、自动批次循环、自管库存实现、典型品质/特性数据全量导入/本地化；TraitCatalog当前为16条内置核心，不是最终332条全量或已平衡发行内容。
- **装备战斗数值**：已实现目录/校准/节点机制，但v0.4具体每MK战斗数值、技能写回、7个Boss掉落道具实体与35条配方均未注册/实机。Core中装备可加成的战斗普通node ID是稳定占位命名，尚未与完整195节点内容定义/文案逐项对齐。
- **掉落实体/外部桥**：掉落解析逻辑与用途策略已实现；物品原型、入包、Interop Provider外部联调、原生适配器尚未；`loot.simulate`已注册但本轮未从外部调用（Interop通常为进程内调用，DspBridge HTTP未暴露任意命令转发）。
- **存档往返**：SaveAuto已无异常注册，但未验证实际写入/读档还原；保存字段仅为初级骨架。
- **其它**：多人、蓝图集成、UI图标/资源DLL、完整内容平衡、人工操作验收、完整自动化测试均未实现。

## 3. 下一步建议顺序

1. 以 `IContent/` 注册一小批真实 `ItemProto/RecipeProto/TechProto`（先5精英核心+Boss三类掉落+首领源质，随后180变体/校准数据/关键凭证），用DspBridge `find_items`/日志验证真实出现与本地化。
2. 将Core的 `PluginSaveState` 与真实游戏事件连接，验证存读档；对 `status`/`loot.simulate` 写最小调用测试或调试日志。
3. 按 v1.1 §8 先做 Spike S2/S6：新档基线/属性重算与旧机甲科技隐藏拦截（必须实机反编译/日志验证）；然后五槽UI S1/S3/S4与升级标签页S5。
4. 逐步实现Atelier UI/自动循环和残留核心规则，保留每一步日志与测试。
