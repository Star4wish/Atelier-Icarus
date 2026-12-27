# 炼金工坊 UI：状态分支物理点击——有方案清除 / 导入成功→空 / 取出凭证空库存（v1.32，2026-12-21 第166轮）

> 第29轮切片：在上两轮成功分支物理点击基础上，补齐按钮的**状态分支**：预览先通过持久化测试种子给组件灌入一个 5 tick 自动方案（原生 TWK01=0 → 界面摘要显示 `自动:保持(TWK01_locked) 0/5`），随后真实系统鼠标依次点击「停止自动」「导入旧库存」两次、「取出凭证」一次，核对：有方案清除文案、导入成功→空库存文案、无 K 凭证空库存文案。预览清理恢复背包与旧库存全部成功。

## 1. 代码变更（仅 Debug 预览/清理，非玩家逻辑）

`Plugin.cs` `AlchemyWorkshopUiPreviewUpdate` phase1：
- 组件种子库存去掉 K 凭证栈 → 恢复 4 栈（echo5/crystal3/essence4/product×2，14 件），使「取出凭证」可测空库存分支；
- 构造 `previewReq`（产物 `workshop.selftest.product`、m0 echo 80/mist_echo、m1 crystal 70/mist_crystal、3 个放置 m0×2+m1、`BaseStackCap=100`、`QualityCap=100`），`AlchemyScheme.Capture(previewReq, true, 5, 0)` 后调用 `comp.SeedAutoStateForPersistenceTest(scheme, 0, 0)` 写入自动方案（绕过原生 TWK01 武装门控的测试种子；原生 TWK01=0 时自动循环保持 `TK01_locked`）；
- 背包 glow×2、旧库存 echo×1 的注入与清理恢复沿用上一轮；
- opened 日志：`stacks=4;keyOrig=0;glowSeed=2;legacySeed=1;scheme=1`。

## 2. 实机操作与结果（PID 45560，`AlchemyWorkshopUiPreview=true`）

1. 打开窗口先截图（`_tmp/states-0-before.png`）：
   - 摘要 **`自管库存 4 种 / 14 件 · TW04进度 0 · 品质上限 100 · 自动:保持(TWK01_locked) 0/5`**；
   - 页脚为初始长提示；列表 echo5/crystal3/essence4/product×2。
2. 真实点击 **「停止自动」** `(1414,1245)`（`dev-loop -Mode click -Foreground`）→ 页脚 **`已停止自动方案并清除保存的方案`**，摘要变 **`自动:无方案`**，库存 4 种/14 件不变（`OnDisarm` 中 `cleared=true` 分支）。
3. 真实点击 **「导入旧库存」** `(1683,1245)` → 页脚 **`已导入旧库存 1 件（1 种）`**，摘要 **`4 种 / 15 件`**，列表 echo 由 5 变 6（旧 echo1 合并）。
4. 再次点击 **「导入旧库存」** → 页脚 **`没有可导入的旧库存`**，库存仍 4 种/15 件。
5. 真实点击 **「取出凭证」** `(1952,1245)`（组件无 K 栈）→ 页脚 **`自管库存中没有可取出的K类凭证（key.* 固定成品）`**，库存仍 4 种/15 件。
6. 预览自动关闭：`closed-clean entity=0;activeEnd=0;keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`（spawned 建筑与方案一并移除；背包四项原计数与旧库存恢复）。
- 5 张截图的摘要/列表区域+页脚裁切拼成对照图 `docs/ui-workshop-click-states-v1.32.png`（1680×2820；整屏在 `_tmp/states-*.png`）。
- 预览日志归档 `LogOutput-20261221_090950-final-pid45560.log` → `docs/runtime-workshop-stateclicks-preview-v1.32.log`（9行）。

## 3. 回归与构建

- 正常配置（PID 48096，全开关 false）：PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力/预览日志；仅加载期瞬态警告1、模块 Error/Exception 0。归档 `docs/runtime-workshop-stateclicks-normal-v1.32.log`（4行）。结束：DSPGAME 0、trueFlags 0。
- 构建：Core 测试 **595 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,511,360 B SHA256 `9CBEB6D02BC45F54B0316B810FBC3E28FD56071F16F39D4BA972D41330DA6D2E`；`Atelier-Icarus.Core.dll` 108,032 B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。

## 4. 边界与未完成（禁止夸大）

1. **仅 Debug 预览/清理扩展**：自动方案经 `SeedAutoStateForPersistenceTest`（持久化测试旁路）种入，不是玩家正常保存/启用路径；原生 TWK01=0 使方案仅显示 `保持(TWK01_locked) 0/5`，未驱动自动周期、未消耗库存；随后被点击清除，实体清理时销毁。
2. **物理点击状态分支覆盖进展**：已物理点击——停止自动无方案（v1.29）、取出凭证有栈成功（v1.30/v1.31）、全部6按钮成功分支（v1.31）、停止自动有方案清除/导入旧库存成功→空/取出凭证空库存（本轮）。
3. **仍未物理点击的状态分支**：存入雾核无素材/堆叠已满（SkippedFull）、取出雾核无雾核/背包已满余量、取出凭证背包满部分交付、导入旧库存目标满余量、自动方案运行中停止（有进度/已产出后清除）。上述逻辑均由 Core/自检直接调用覆盖（部分）。
4. 本轮注入的 glow2 与旧库存 echo1 是自检数据；本轮组件无 K 栈（不种 key），K 栈成功交付仍由 v1.30/v1.31 证据支撑。清理恢复四项背包原计数与旧库存（本次实际仅需扣回/原样恢复），无背包 UI 截图。
5. 截图证据为裁切拼图（对照图），完整整屏在 `_tmp/states-*.png`；点击依赖 2560×1600 全屏布局。
6. 本轮无 Core 改动（595/0）；未重跑 UI/压力/持久化自检；正常配置回归通过；无新布局。
7. 仍无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品、K 凭证自管产出；自然击杀掉落适配器未做；TW01/TW02 暂缓；TK03 标签过滤未实现（无标签表）。
