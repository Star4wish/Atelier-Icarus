# 炼金工坊自动模式耐久性补强：满仓保持 / TW04 保留 / 旧组件格式兼容 / 状态措辞（v1.15，2026-12-21 第149轮）

> 第12轮切片：针对上轮列出的自动模式边界做确定可验证的补强——Core 增加 **TW04 额外产出因产物仓满保留阈值** 与 **产物满仓时周期保持** 两项单测；组件自检增加 **旧版组件存档格式（无方案尾部 EOF）Import 兼容** 实机断言；修正 `restored` 运行态在窗口/Interop 的显示为「已恢复」。未臆造配方或产物领取规则。

## 1. 实现内容

### 1.1 Core 测试（`tests/Atelier-Icarus.Core.Tests/Program.cs`，无 Core 生产代码改动）
- 新用例 1（TW04 满仓保留）：
  - `tightReq = autoReq(); tightReq.BaseStackCap = 1; tightScheme = Capture(tightReq, true, baseCycleTicks:1, baseCyclePower:0)`；
  - 库存 `echo10/crystal5`，调用 `AlchemyAutoCycleEngine.Advance(..., tw04Rank:5, cycleTicks:0, tw04Progress:5)`：
    - 正常产物 `workshop.auto.product` 以品质/特性入库存 1 件（`BaseStackCap=1` 使该身份达上限），原料按正常一轮扣除（echo8/crystal4）；
    - TW04 可用点数 5+5=10，尝试多发 1 件因 `AlchemyInventory.Add` 返回 0 而拒绝 → `Success=true, CycleCompleted=true, Tw04Granted=0, Tw04Progress=10, Tw04HasUngrantedThreshold=true`，**不会先扣点再丢物**。
- 新用例 2（产物满仓保持周期）：
  - 紧接上一步，用 `tw04Progress=10` 再调用一次：引擎在产物添加检查处失败 `Error="output_storage_full"`；`Success=false, HeldWaiting=true, ProgressTicks=1(=RequiredTicks), Tw04Progress=10`；库存保持 echo8/crystal4/产物1 不变（未扣料、未重复加产物、未丢阈值）。
- 既有用例继续覆盖：无电保持、TWK01 锁定、固定 tick 不折减 TW01/02、正常完成事务、TW04 正常扣 10、缺料保持。
- 测试总数 574 → **576**。

### 1.2 组件自检旧 EOF 兼容（`Plugin.AlchemyWorkshopAutoSelfTest`）
- 在既有编解码往返 / Interop 状态 / DisarmAuto 断言之后，额外构造旧版组件二进制（仅 `inventory count + 1 stack(workshop.old.item×2@77[mist_crystal]) + batchProgress=7`，**无方案尾部字节**），`comp.Import(reader)` 后断言：
  - `!comp.HasAutoScheme`、`BatchProgress==7`、`CycleProgressTicks==0`、`AutoLastStatus=="idle"`；
  - 库存恢复为 1 种、`workshop.old.item` 品质77/特性[mist_crystal]共2件；
  - 结果记入 `oldEofOk=True` 并纳入 PASS。

### 1.3 自动状态显示措辞（`AtelierWorkshopUi.DescribeAutoState`）
- 原：`AutoLastStatus=="restored"` 被归入 `进行中 <ticks>/<required>`（即使进度已满/实际等待）。
- 现：`restored` 单独显示 **「已恢复 <ticks>/<required>」**；其余状态（无方案/进行中/运行/就绪/保持）不变。

## 2. 实机与构建证据

### 2.1 构建
- Core 测试 **576 通过 / 0 失败**（新增 2 项）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,486,784 B SHA256 `F037ACA72F15B1E9349E65B6AD86D606BDBEF37D95676F449FF6FB6AD14BC1DA`；`Atelier-Icarus.Core.dll` 105,472 B `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499`。

### 2.2 自动自检（PID 12904，`Debug.WorkshopAutoSelfTest=true`）
- `[AlchemyWorkshopAutoTest] ARMED entity=4;twk01=1;tw04=5;baseTicks=5;basePower=0;captureLockedThrew=True;expectedQuality=90;expectedNormalOutput=1;expectedTraits=mist_crystal|mist_echo`
- `[AlchemyWorkshopAutoTest] INTEROP ok=workshopBuildings;activeBuildings=1;stacks=3;totalItems=5;autoBuildings=1;legacyAic2Stacks=0;buildings=[#4{stacks=3;totalItems=5;items=carrier.elite.echox1@q80[+mist_echo];carrier.elite.crystalx1@q70[+mist_crystal];workshop.autoselftest.productx3@q90[+mist_crystal,mist_echo];batchProgress=0;hasScheme=true;cycleProgress=5;requiredTicks=5;basePower=0;auto=已恢复 5/5}]`（新措辞生效）
- `[AlchemyWorkshopAutoTest] PASS autoCompletions=2;autoTw04Granted=1;tw04Progress=7;cycleProgressTicks=0;autoLastStatus=idle;updateCalls=36;lastPowered=True;expectedQuality=90;expectedNormalOutput=1;expectedProductTotal=3;productCount=3;echoLeft=1;crystalLeft=1;countsOk=True;autoOk=True;codecOk=True;captureLockedThrew=True;hasSchemeAfterDisarm=False;baseTicks=5;basePower=0;interopOk=True;disarmActionOk=True;oldEofOk=True;twk01On=1;tw04On=5;nativeRestored=true;activeBefore=0;activeEnd=0;cleanupOk=True`
  - 注：PASS 行的 `tw04Progress=7` 是最后执行旧 EOF `Import` 把 `batchProgress` 设为 7 后读取的值；此前 `autoOk` 已断言完自动过程，不影响结果。
- 归档 `LogOutput-20261221_063009-final-pid12904.log` → `docs/runtime-workshop-dur-selftest-v1.15.log`（9行）。

### 2.3 正常配置回归（PID 33428，全开关 false）
- PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/预览日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_063239-final-pid33428.log` → `docs/runtime-workshop-dur-normal-v1.15.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **满仓/阈值保留仅在 Core 单测验证**：实机自动自检仍是 BaseStackCap=100、缺料保持；未在真实组件里构造产物仓满/TW03 上限满的实机场景。
2. **旧 EOF 兼容只在组件自检内存 Import 验证**：确认旧格式字节能恢复库存与 TW04 进度且无方案；未用真正旧版落盘存档做跨进程读回；未测试旧 PluginStateCodec 截断字节（无 `workshopStacks` 尾部）。
3. **无电/低供电仍只有 Core `no_power` 单测**：未做真实断电实机测试；本轮未改电源逻辑。
4. **`restored` 措辞修正未新截图**：窗口布局未变，仅 `DescribeAutoState` 文案改为「已恢复」；Interop 日志已证。
5. **进度日志说明**：PASS 行 `tw04Progress=7` 为旧 EOF import 之后的值，不是自动过程结果（自动过程断言在之前，`autoOk=True`）。
6. 仍无玩家手动调合/保存启用自动方案 UI、真实炼金配方/触媒/M 类物品定义、自动或固定产物领取入口；TW01/TW02 按用户决定暂缓；无自然击杀掉落适配器（底层 EnemyProto 无精英/Boss/Tn 分类事实）。
7. 无新增用户功能 UI；当前窗口仍为库存/自动状态/停止自动/导入旧库存/雾核存取原型。
