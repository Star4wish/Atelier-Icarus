# 炼金工坊 UI：一次预览中真实物理点击其余 5 个动作按钮（v1.31，2026-12-21 第165轮）

> 第28轮切片：把「存入雾核素材 / 取出雾核素材 / 导入旧库存 / 取出凭证 / 刷新」5 个按钮也全部用真实系统鼠标物理点击一次，并把前面的「停止自动」一并计入后，动作栏 6 个按钮都已有真实点击证据。预览（Debug 专用）扩种：背包加 `carrier.elite.glow×2` 供存入、旧库存加 `carrier.elite.echo×1` 供导入，并记录 echo/crystal/glow/key 四物品背包原数量；清理时把背包四项恢复原值并还原旧库存（含异常路径）。

## 1. 代码变更（仅 Debug 预览/清理，非玩家逻辑）

`Plugin.cs`：
- 字段新增 `_awpOrigPkg`（物品ID→背包原数量）、`_awpPackageRestored`、`_awpLegacyRestored`、`_awpLegacyState`、`_awpOrigLegacyStacks`。
- `AlchemyWorkshopUiPreviewUpdate` phase1：
  - 清除并重记 `carrier.elite.echo`、`carrier.elite.crystal`、`carrier.elite.glow`、`key.alch.auto_gear` 四者背包原数量到 `_awpOrigPkg`；
  - `package.AddItem(glowId, 2, 0, ..., false)` 注入 glow×2（供存入测试）；
  - 保存 `RuntimeTalentState ?? State` 的原 `workshopStacks` 克隆，并临时置为 `carrier.elite.echo×1@80[mist_echo]`（供导入测试）；
  - 组件种子保持 5 栈（echo5/crystal3/essence4/product×2/key2）；
  - opened 日志追加 `;keyOrig=0;glowSeed=2;legacySeed=1`。
- `CleanupAlchemyWorkshopUiPreviewEntity` 共用 `RestoreAlchemyWorkshopUiPreviewPackage`：
  - 对 `_awpOrigPkg` 每项：`cur>orig` 用 `TakeItem` 扣回、`cur<orig` 用 `AddItem` 补足，并逐项校验回原值 → `_awpPackageRestored`（兼容保留 `_awpKeyRestored`）；
  - 还原 `_awpLegacyState.workshopStacks` 为原克隆列表并置 `_awpLegacyRestored=true`；清空引用；
  - closed 日志追加 `;pkgRestoredOk=...;legacyRestoredOk=...`（并保留 `keyRestoredOk`）。

## 2. 实机操作与结果（PID 19880，`AlchemyWorkshopUiPreview=true`）

- 打开日志：`opened entity=4;holdTicks=1800;stacks=5;keyOrig=0;glowSeed=2;legacySeed=1`。
- 在同一预览窗口内按顺序发送 5 次真实系统鼠标点击（`dev-loop -Mode click -X.. -Y.. -Foreground`，物理像素；坐标来自按钮 x 范围中点与动作栏 y≈1245），每次点击后 500ms 截图保存到 `_tmp/clickseq-N-*.png`：
  1. **存入雾核素材** `(607,1245)`：页脚 **`已存入雾核 2 件（1 种）`**（背包 glow2 → 组件）。
  2. **取出雾核素材** `(876,1245)`：页脚 **`已取出雾核 10 件（3 种）`**——组件中 echo5+crystal3+glow2 共 10 件/3 种取出；列表剩 `essence×4 / product×2 / key.auto_gear×2`。
  3. **导入旧库存** `(1683,1245)`：页脚 **`已导入旧库存 1 件（1 种）`**——旧库存 echo1 并入组件（同名同身份，质量/特性保持）。
  4. **取出凭证** `(1952,1245)`：页脚 **`已取出K类凭证 2 件（1 种；固定普通物品，品质/特性不随行）`**——key 栈消失；列表剩 `essence×4 / product×2 / echo×1`。
  5. **刷新** `(1145,1245)`：页脚 **`已刷新自管库存`**；列表保持 `essence×4 / product×2 / echo×1`。
- 预览自动关闭：`closed-clean entity=0;activeEnd=0;keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`——spawned 建筑移除，四物品背包计数与旧库存恢复原值。
- 5 张整屏截图拼成的证据对照图（摘要/列表前三行/页脚裁切）：`docs/ui-workshop-click-sequence-v1.31.png`（1550×1940；每步三段：列表区域、页脚状态）。
- 预览日志归档 `LogOutput-20261221_090058-final-pid19880.log` → `docs/runtime-workshop-clickall-preview-v1.31.log`（9行）。

## 3. 回归与构建

- 正常配置（PID 47532，全开关 false）：PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力/预览日志；仅加载期瞬态警告1、模块 Error/Exception 0。归档 `docs/runtime-workshop-clickall-normal-v1.31.log`（4行）。结束：DSPGAME 0、trueFlags 0。
- 构建：Core 测试 **595 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,510,848 B SHA256 `D314CBFD43404144A4EDAA9A2755ED86BCA4109FCD76ADB9EDFF2A95E7A29E69`；`Atelier-Icarus.Core.dll` 108,032 B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。

## 4. 边界与未完成（禁止夸大）

1. **仅 Debug 预览/清理扩展**：注入 glow2、临时旧库存 echo1 与组件种子均为自检数据，不是玩家正常流程；正常玩法仍无 K 凭证自管产出、无手动调合/配方目录 UI。
2. **6 个动作按钮物理点击已覆盖**：存入雾核素材、取出雾核素材、刷新、停止自动（无方案状态，上一轮）、导入旧库存、取出凭证（有 K 栈成功分支）。**尚未物理点击的状态分支**：停止自动（有方案→清除方案）、存入雾核（无素材/堆叠已满）、取出雾核（无雾核/背包已满→余量留库存）、取出凭证（空库存/背包满）、导入旧库存（无旧库存/目标满→余量留旧库存）。这些都已有自检直调覆盖的部分分支。
3. **背包恢复**：本轮清理按四项原计数恢复（扣回或补足；本次实际只需扣回），日志 `pkgRestoredOk=True`；未截图背包 UI。测试档原背包对应计数（echo/crystal/glow/key 可能已有历史值）均恢复；若原值>当前需补足路径本轮未实际触发。
4. 截图证据：`ui-workshop-click-sequence-v1.31.png` 为 5 张整屏截图的裁切拼图（列表前三行+页脚）；完整 5 张在 `_tmp/clickseq-*.png`（临时目录）。点击由合成鼠标事件完成，坐标依赖 2560×1600 全屏布局；各步证据为页脚文案+列表可见变化+关闭恢复日志。
5. 本轮无 Core 改动（595/0）；未重跑 UI/压力/持久化自检；正常配置回归通过；无新布局。
6. 仍无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品；自然击杀掉落适配器未做；TW01/TW02 暂缓；TK03 标签过滤未实现（无标签表）。
