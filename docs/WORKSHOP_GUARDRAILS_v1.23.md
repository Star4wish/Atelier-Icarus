# 炼金工坊规则护栏：方案槽位提前校验 + 组件原生 TWK01 武装门控（v1.23，2026-12-21 第157轮）

> 第20轮切片：把两条原本只在“运行到重放/调用方自觉”才生效的规则提前到入口——① `AlchemyScheme.Capture/ReadFrom` 在保存/读取方案时校验 `BaseMaterialSlots` 与放置材料数（超基准必须有 `AddExtraIngredient`、最多 base+1）；② `AlchemyWorkshopComponent.ArmAutoScheme` 要求原生 TWK01 已解锁，否则抛 `TWK01_locked`。同步更新窗口初始提示文本。未臆造配方数据。

## 1. 实现内容

### 1.1 Core 方案槽位提前校验（`AlchemyAutomation.cs`）
- `AlchemyScheme.Validate`（`Capture` 与 `ReadFrom` 共用）新增：
  - 当 `BaseMaterialSlots > 0`：统计 `Placements` 实际引用的互异材料数 `placedMaterials`；
  - `> BaseMaterialSlots + 1` → `ArgumentException("too_many_materials_for_slots")`；
  - `> BaseMaterialSlots` 且没有任何 `AddExtraIngredient` op → `ArgumentException("extra_ingredient_slot_required")`；
  - 在基准内无 op 合法；含 op（TK03 合法性由引擎重放/执行时按天赋检查）也合法。
- 这样错误方案在保存/读盘恢复阶段就失败，不会等到自动重放周期到期才返回引擎错误。

### 1.2 组件武装门控（`AlchemyWorkshopBuilding.cs`）
- `AlchemyWorkshopComponent.ArmAutoScheme(scheme)` 先 `AtelierNativeTalentSnapshot.Refresh(GameMain.history)`，若 `AtelierNativeTalentSnapshot.Alchemy.TWK01 <= 0` 抛 `InvalidOperationException("TWK01_locked: arming an automatic scheme requires native TWK01.")`；解锁后才写入方案并重置周期。
- `SeedAutoStateForPersistenceTest` 仍保留为持久化验证专用旁路（不检查原生，已在文档标注），`Import` 恢复已保存方案也不经过门控（但自动重放仍每次检查 TWK01/TK03 等）。
- 所有现有实机自检在调用 `ArmAutoScheme` 前都已临时把原生 TWK01 置1（压力自检/自动自检），逻辑兼容。

### 1.3 窗口初始提示（`AtelierWorkshopUi.cs`）
- `InitialStatusZh` 更新为：`可存取精英/Boss雾核、取出K类凭证、导入旧库存；手动调合/自动方案UI与真实配方目录尚未接入；TW01/TW02暂缓`。

### 1.4 自检改造（`Plugin.WorkshopAutoSelfTestUpdate`）
- phase1 顺序调整：保存原生 TWK01/TW04 原状态后先不写临时值，`Refresh` 后捕获请求并构造方案（`Capture(..., true, ...)`），在原生 TWK01=0 时调用 `comp.ArmAutoScheme(scheme)` 断言抛 `TWK01_locked`（`nativeBeforeArm==0 && armLocked` → `_awaNativeArmLocked`）；随后再临时写入 TWK01=1/TW04=5、刷新快照、计算期望产物并再次 `ArmAutoScheme` 成功。
- `ARMED` 与 PASS 详情新增 `nativeArmLocked=True`，纳入 PASS 条件；结束仍恢复原生状态。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **590 通过 / 0 失败**（新增 3 项方案捕获校验用例）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,506,752 B SHA256 `22C517D934F4E71DA44841BE2118838BD38F4C7918315D27D6F0F2D7906C88EA`；`Atelier-Icarus.Core.dll` 107,008 B `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067`。

### 2.2 自动自检（PID 35656，`Debug.WorkshopAutoSelfTest=true`）
- `[AlchemyWorkshopAutoTest] ARMED entity=4;twk01=1;tw04=5;baseTicks=5;basePower=0;captureLockedThrew=True;nativeArmLocked=True;expectedQuality=90;expectedNormalOutput=1;expectedTraits=mist_crystal|mist_echo`
- `INTEROP ... auto=已恢复 5/5`
- `PASS autoCompletions=2;autoTw04Granted=1;tw04Progress=7;cycleProgressTicks=0;autoLastStatus=idle;updateCalls=36;...;countsOk=True;autoOk=True;codecOk=True;captureLockedThrew=True;nativeArmLocked=True;hasSchemeAfterDisarm=False;...;interopOk=True;disarmActionOk=True;oldEofOk=True;twk01On=1;tw04On=5;nativeRestored=true;activeBefore=0;activeEnd=0;cleanupOk=True`
- 归档 `LogOutput-20261221_074855-final-pid35656.log` → `docs/runtime-workshop-guard-auto-v1.23.log`（9行）。

### 2.3 正常配置回归（PID 40120，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_075126-final-pid40120.log` → `docs/runtime-workshop-guard-normal-v1.23.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **Core 捕获校验新增 3 项单测**（超基准无 op 拒绝、超 base+1 拒绝、基准内无 op 接受）；损坏方案 `ReadFrom` 的槽位拒绝复用同一 `Validate`，未单独构造坏字节测试。
2. **`ArmAutoScheme` 门控仅在自动自检实机验证**：通过时原生 TWK01 已被临时置1；拒绝路径在原生存档未临时修改前调用并捕获 `TWK01_locked`。`SeedAutoStateForPersistenceTest`/`Import` 旁路属有意保留（测试/持久化恢复），不代表正常玩家路径可绕过 TWK01 重放（重放仍检查）。
3. **压力自检本轮未重跑**：其 `ArmAutoScheme` 调用在临时原生 TWK01=1 之后，逻辑兼容；实机只跑了 `WorkshopAutoSelfTest` 与正常配置回归。
4. 初始提示文本更新未重拍截图（窗口布局/按钮未变）；预览自检未跑。
5. 仍无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品、K 凭证自管产出；自然击杀掉落适配器因缺少精英/Boss 分类字段未做；TW01/TW02 暂缓；TK03 标签过滤等近似同前。
