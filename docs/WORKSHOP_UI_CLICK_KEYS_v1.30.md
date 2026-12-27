# 炼金工坊 UI：真实物理鼠标点击「取出凭证」并验证交付/还原（v1.30，2026-12-21 第164轮）

> 第27轮切片：把真实鼠标点击验证从“仅改状态行”推进到**真实事务按钮**。预览模式（Debug 专用）在组件自管库存中额外放入 `key.alch.auto_gear×2@90[mist_echo]`，记录背包该凭证原数量；真实鼠标点击第 6 按钮「取出凭证」后，组件库存该栈消失、列表/摘要更新为 4 种 14 件、页脚显示「已取出K类凭证 2 件（1 种；固定普通物品，品质/特性不随行）」；预览清理时把背包新增凭证扣回并记录 `keyRestoredOk=True`。

## 1. 代码变更（仅 Debug 预览/清理，非玩家逻辑）

`Plugin.cs`：
- 字段新增 `_awpKeyItemId`、`_awpKeyOrigCount=-1`、`_awpKeyRestored`。
- `AlchemyWorkshopUiPreviewUpdate` phase1：
  - 通过 `AtelierRuntimeItemMap.TryGet("key.alch.auto_gear")` 解析物品 ID，记录 `GameMain.mainPlayer.package.GetItemCount(keyId)` 到 `_awpKeyOrigCount`；
  - 组件种子库存由 4 栈改为 5 栈：原 echo5/crystal3/essence4/product×2 之外新增 `key.alch.auto_gear×2@90[mist_echo]`；
  - 日志改为 `opened entity=4;holdTicks=1800;stacks=5;keyOrig=<原数量>`。
- `CleanupAlchemyWorkshopUiPreviewEntity`（正常关闭与异常清理共用）：调用 `RestoreAlchemyWorkshopUiPreviewPackage()`——若背包该凭证数量大于原数量，`TakeItem` 扣回差值并断言回到原值，结果置 `_awpKeyRestored`；随后重置 `_awpKeyItemId/_awpKeyOrigCount`。关闭日志追加 `;keyRestoredOk=<bool>`。

## 2. 实机操作与证据（PID 17724，`AlchemyWorkshopUiPreview=true`）

1. 启动日志：`[AlchemyWorkshopUiPreview] opened entity=4;holdTicks=1800;stacks=5;keyOrig=0`（测试档背包原本没有该凭证）。
2. 预览打开后先截图至 `_tmp/ui-before-withdrawkeys-v1.30.png`（显示 5 栈、摘要 `自管库存 5 种 / 16 件 ...`）；随后 `dev-loop.ps1 -Mode click -X 1952 -Y 1245 -Foreground`（第 6 按钮「取出凭证」水平范围 1824..2080、中心 1952，动作栏 y≈1224..1262）→ `OK clicked left at 1952,1245 (physical pixels)`。
3. 2 秒后截图 `docs/ui-workshop-click-withdrawkeys-v1.30.png`（2560×1600，PrintWindow non-black 100%）：
   - 「取出凭证」按钮高亮；库存列表只剩 4 栈（echo5/crystal3/essence4/`workshop.selftest.product×2`），K 凭证栈已消失（已被实际取出）；
   - 摘要 `自管库存 4 种 / 14 件 · TW04进度 0 · 品质上限 100 · 自动:无方案`；
   - 页脚状态行为 **`已取出K类凭证 2 件（1 种；固定普通物品，品质/特性不随行）`**（`WithdrawFixedKeys` 成功分支）。
4. 预览自动关闭：`closed-clean entity=0;activeEnd=0;keyRestoredOk=True`——清理时背包该凭证数量恢复为 `keyOrig=0`，spawned 建筑已移除。
- 预览日志归档 `LogOutput-20261221_085158-final-pid17724.log` → `docs/runtime-workshop-withdrawkeys-preview-v1.30.log`（9行）。

## 3. 回归与构建

- 正常配置（PID 39460，全开关 false）：PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力/预览日志；仅加载期瞬态警告1、模块 Error/Exception 0。归档 `docs/runtime-workshop-withdrawkeys-normal-v1.30.log`（4行）。结束：DSPGAME 0、trueFlags 0。
- 构建：Core 测试 **595 通过 / 0 失败**（无 Core 改动）；Release **0 警告 / 0 错误**。
- Release=部署：`Atelier-Icarus.dll` 2,509,824 B SHA256 `6E62A3830ED05F16CCD269A9374C17D933E79B78D05742BD9FA14869118B7934`；`Atelier-Icarus.Core.dll` 108,032 B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。

## 4. 边界与未完成（禁止夸大）

1. **仅为 Debug 预览扩展**：新增种子/背包恢复只服务预览点击验证，不是玩家路径；正常玩法组件库存仍无 `key.*` 自管产出（B 阶段原版制造台过渡配方仍在），玩家无法通过正常流程得到该种子。
2. **点击覆盖**：本轮真正物理点击的是「取出凭证」按钮（有 K 栈；成功分支）；上一轮为「停止自动」（无方案分支）。尚未物理点击的按钮：存入雾核素材、取出雾核素材、刷新、导入旧库存，以及「停止自动」有方案清除分支、「取出凭证」空库存分支；坐标仍依赖 2560×1600 全屏布局。
3. **背包生效证据**：截图只证明库存栈变化与页脚成功文案；背包确实 +2 件由清理阶段成功扣回 2 件并恢复 `keyOrig=0`（`keyRestoredOk=True`）间接证明，没有背包 UI 截图/逐件日志。背包未扩容（新增 2 件；测试档背包有空位）；满包时部分交付/余量留库存分支未在本实机点击中验证（Core/自检逻辑已有）。
4. 组件中的源 K 栈带伪动态身份（`@90[mist_echo]`）以验证固定物取出剥离；截图列表另有 `workshop.selftest.product` 伪测试物品，也是自检种子而非真实产物。
5. 本轮无 Core 改动（595/0）；未重跑 UI/压力/持久化自检；正常回归通过；无新布局。
6. 仍无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品、K 凭证自管产出；自然击杀掉落适配器未做；TW01/TW02 暂缓；TK03 标签过滤未实现（无标签表）。
