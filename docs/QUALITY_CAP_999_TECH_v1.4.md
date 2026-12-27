# 第220个「炼金品质上限·999」独立原生科技 — 实现与验收报告（v1.4，2026-12-21 第138轮）

> 用户决定（§3.3 选 A）：新增独立第 220 个原生科技，完成后炼金品质上限 100→999；不是物品堆叠上限，不是原版增产点数。
> 本轮状态：**科技已注册为原生升级科技、解锁状态已进入正式快照与自检、存档守卫已允许完整219档仅补建零进度状态；真实炼金工坊产物与冠冕配方门控仍因工坊主体/B凭证配方未实现而未接入。** 不冒称完整玩家闭环。

## 1. 实现内容与代码入口

- `src/Atelier-Icarus/TalentTechRegistration.cs`
  - 新稳定键 `talent-quality-cap-999`，名称/说明 key `ateliericarus.tech.qualitycap999.name/.desc`，首选/运行时 ID **9219**（紧接 219 天赋 9000..9218 之后；Freeze 219 `Specs` 不动）。
  - 原生注册：`AsUpgrade()`、`LabTech(false)`、`MaxLevel=1`、`Level=0`、`LevelCoef1=0/LevelCoef2=0`、`Published=true`、`IsHiddenTech=false`、无 `PreTech`；图标 `AtelierIcarus.TechIcon.tech_alch_quality.png`；位置 `(30.7, 36.0)`。
  - **过渡期研究成本（非定稿）**：`CostItem("talent.point", 30)`、`HashNeeded=120`，与普通天赋同一原生机制；无新物品/无新图标资源。最终前置科技与材料表待定稿，属透明偏移设计。
  - 解析/审计：`ResolveRuntime` 校验 page1、非实验科技、Published、非隐藏/非废弃、MaxLevel=1、单成本 `talent.point#9139`、ItemPoints=30、PreTechs 为空；同时断言 9219 不在旧206机甲科技白名单内。
  - 辅助：`QualityCapTechRuntimeId`、`AllRuntimeResolved`（219 + 9219 均解析）、`IsOwnedTechId`（含 220 科技）、`IsQualityCap999Completed(history)`（`curLevel>=maxLevel`，不依赖 raw `unlocked`）。
- `src/Atelier-Icarus/TalentTechCapPatch.cs`
  - `IsOwnedTechAtCap` 经 `IsOwnedTechId` 覆盖 9219，满级后拒绝再次入队；`NativeTalentGatePatch` 仍只对 219 天赋应用 rank/分支门槛（不对 9219 误拦）。
- `src/Atelier-Icarus/AtelierSaveCompatibility.cs` + `NativeTalentStateRepair.cs`
  - 兼容判定 = 219 个原生天赋状态 + 9219 状态；日志 `COMPATIBLE ownedNativeStates=220/220 (219 talents + qualityCap999#9219)`。
  - 守卫例外：仅当 219 个状态全部存在且 9219 缺失时，调用 `EnsureQualityCapZeroState` 补建**零进度** TechState（`curLevel=0/maxLevel=1/hash=0/unlocked=false`），不发物品/点数/XP；任一 219 状态缺失则保持 `INCOMPATIBLE` 且**不**补建 9219。
  - 实测观察：从旧 TESTMD 档加载时，原生加载完成后已自带 9219 状态（未触发我们的 BACKFILL 日志）；守卫路径由自检在内存中移除状态后实测（见 §2）。
- `src/Atelier-Icarus/NativeTalentSnapshot.cs`
  - 新增强制字段 `QualityCap999Unlocked`、`QualityCap`（`AlchemyQualityCapPolicy.Resolve` → 100/999）；签名含 `CAP999:<0|1>`，状态变化使 `Revision` 自增并刷新日志字段。
  - Interop 只读：`talent.native.snapshot QUALITY_CAP_999`（亦接受 `CAP999`/`QUALITYCAP999`/`QUALITYCAP`）返回 `completed` 与 `qualityCap`。
- `src/Atelier-Icarus/Plugin.cs`
  - 所有原 `OwnedRuntimeTechIds.Count == 219` 运行条件改为 `AllRuntimeResolved`；研究 XP 排除改为 `IsOwnedTechId`（9219 研究完成不返 +100 研究 XP）。
  - 品质桥接/自检的 `QualityRequest.QualityCap` 从硬编码 100 改为 `AtelierNativeTalentSnapshot.QualityCap`。
  - 新 Debug 自检 `Debug.QualityCap999TechSelfTest`（默认 false）：验证注册标志/成本/无前置/旧白名单排除、快照 100→999、品质探针 100→180、XP 排除、存档守卫补建与拒绝、并恢复 TechState。
- `src/Atelier-Icarus/OldTechReplacement.cs`
  - `DescribeRuntime` 增加 `qualityCap999TechFound/qualityCapPublished/qualityCapHidden/qualityCapObsolete/qualityCapInOldWhitelist` 字段，确认旧206替换不受影响。
- `tests/Atelier-Icarus.Core.Tests/Program.cs`
  - 新增 2 条 Core 断言：品质上限策略 100/999、Clamp 180/1000、`RequireQualityCap999(true)` 放行；`QualityEngine` 探针（材料180、空盘面）在100上限输出100、999上限输出180。

## 2. 构建与实机证据（分层）

### 2.1 构建/Core 测试（离线）
- `tools/build-and-test.ps1`：**547 通过 / 0 失败**（原545 + 本轮2）；Release 插件 **0 警告 / 0 错误**。
- 最终二进制（Release 与部署一致）：
  - `Atelier-Icarus.dll` 2,383,872 B SHA256 `D03314DD04FCDAF766532C43B548F0DBAACA9A20DF1A6C570EEEACEB3C55BA3C`
  - `Atelier-Icarus.Core.dll` 79,360 B SHA256 `61F550A2EF4542BE9F7AE0D070F3E02035506A87AD3D0AA009A4CEF94EC0A4E2`（Core 源码本轮未改）
- 施工台账 `docs/build-and-test-latest.log`。

### 2.2 实机运行 1（PID 45184，`QualityCap999TechSelfTest=true`；03:22:03–03:25:35）
- DSPCore 日志：`Applied Data proto 9219 ateliericarus.tech.qualitycap999.name to TechProto at index 535`。
- `[OldTechReplacement] POSTLOAD`：旧206全隐藏/未发布/已废弃/无解锁函数；`qualityCap999TechFound=True;qualityCapPublished=True;qualityCapHidden=False;qualityCapObsolete=False;qualityCapInOldWhitelist=False`。
- `[TalentTechSpike]`：`itemKey=talent.point#9139;owned=219/219;normal=173/173;key=46/46;...;qualityCap999Tech=#9219;qualityCapOk=True;independentTechs=1;invalid=0;idRange=9000..9218;...;qualityCap999=preferred#9219/runtime#9219/page1/max1/noPrereq/cost=talent.point`。
- `[SaveCompatibility]`：加载初期瞬态 `INCOMPATIBLE missingOwnedNativeStates=219/219;missingQualityCapState=True` → 随后 `COMPATIBLE ownedNativeStates=220/220 (219 talents + qualityCap999#9219)`。
- `[QualityCap999Test] PASS`：`techId=9219;page1=True;labfalse=True;published=True;hidden=False;obsolete=False;max=1;costTalentPoint=True;noPrereq=True;oldWhitelistExcluded=True;cap=100→999;unlocked=False→True;probeQOut=100→180;xpExcluded=True;saveCompatible=True;...nativeStateWillBeRestored=true`。
- `RESTORED techId=9219;cur=0/1;qualityCap=100;revision=3;inventoryUntouched=true`。
- 归档：`DSP-MPD-runtime-debug/logs/LogOutput-20261221_032535-final-pid45184.log`。

### 2.3 实机运行 2（PID 40560，含守卫分支自检；03:27–03:29）
- 自检同样 PASS，新增字段 `backfillOnlyComplete219=True;incomplete219RefusedNoBackfill=True`。
- 日志顺序展示守卫行为：内存移除 9219 → `[NativeTalentStateRepair] QUALITY-CAP-220-BACKFILL added=1;techId=9219;curLevel=0;maxLevel=1;unlocked=false;hash=0;...scope=onlyWhen219NativeTalentStatesComplete` → `COMPATIBLE ...;qualityCapZeroStateBackfilled=true;backfillOnlyForComplete219=true`；再内存移除1个天赋状态+9219 → `INCOMPATIBLE missingOwnedNativeStates=1/219;missingQualityCapState=True`（未补建）→ 恢复后重新 COMPATIBLE。
- 归档：`LogOutput-20261221_032948-final-pid40560.log`；摘录 `docs/runtime-quality-cap-999-selftest-v1.4.log`（16行）。

### 2.4 实机运行 3（PID 30116，正常配置，全部 Debug/UI 开关 false；03:29–03:32）
- `COMPATIBLE ownedNativeStates=220/220 (219 talents + qualityCap999#9219)`；`[NativeTalentSnapshot] REV 1 ... qualityCap999=0;qualityCap=100;...`；无 `[QualityCap999Test]`、无 `QUALITY-CAP-220-BACKFILL`；Harmony 显式安装仍为 `CanEnqueueTech=2/2;CanEnqueueTechIgnoreFull=2/2;TechUnlocked=1/1;KillEnemyFinally=1/1;KillEnemyFinal=1/1`。
- 仅1条 Atelier Warning：加载初期瞬态 `SaveCompatibility INCOMPATIBLE`（旧现象，加载完成后修正为 COMPATIBLE）。
- 归档：`LogOutput-20261221_033226-final-pid30116.log`；摘录 `docs/runtime-quality-cap-999-normal-v1.4.log`（6行）。
- 结束后：DSPGAME 进程0；Atelier 配置 `[Debug]/[UI]` 无任何 `= true`；Release 与部署哈希一致。

## 3. 边界与未完成（禁止夸大）

1. **真实玩家路径未验**：本轮未在原生科技页 UI 用鼠标/物理输入手动研究 9219，未截图确认该节点可见；IcarusII sidecar 本轮启动因 `runtime.json` 写入 EPERM 未运行。注册数据/字段/原生 Proto 应用与自检已通过，但仍需补一次真实原生研究扣料（1 件 talent.point）与显示验证。
2. **新档原生初始化未单独实测**：科技已进入原生 TechProto（index 535），新档 `SetForNewGame` 应自动建态；本会话只测了旧 TESTMD 档加载后出现 220/220。
3. **旧档补建例外**：真实加载旧 TESTMD 时，原生加载本身已补齐 9219 状态（无 BACKFILL 日志）；我们的 `EnsureQualityCapZeroState` 守卫仅在自检的内存移除场景实测通过。
4. **工坊/门控仍未接**：不存在真实炼金工坊建筑/库存/产物，B 凭证配方未注册；`AlchemyQualityCapPolicy` 目前只经正式快照供 Core 计算/自检消费，尚未对真实产物品质上限或冠冕配方门控强制生效。完成这部分前不能声称“999 上限已可玩生效”。
5. **过渡设计**：9219 的“无前置、1 件 talent.point、升级页 max1”是当前透明过渡方案，最终成本/前置/位置待定稿；未新造物品、未动堆叠上限/增产点数、未引 DSPQualitySystem。
