# 炼金工坊 UI：真实物理鼠标点击「停止自动」按钮验证（v1.29，2026-12-21 第163轮）

> 第26轮切片：补齐“窗口按钮从未被物理点击”的验证边界。本轮无代码改动；使用 `dev-loop.ps1 -Mode click` 的**真实系统鼠标左键（物理像素坐标）**在预览窗口打开期间点击动作栏第 4 个按钮「停止自动」，以点击后截图确认窗口页脚状态从初始提示变为「当前没有自动方案」，同时窗口保持打开、按钮保持焦点高亮。

## 1. 坐标与点击路径

- 读取上一版 6 按钮预览截图 `ui-workshop-vouchers-v1.20.png`（2560×1600，物理像素）：
  - 动作栏第 4 按钮「停止自动」水平范围 `x=1286..1542`、垂直范围约 `y=1224..1262`（灰底按钮 run 扫描；其余按钮 x 范围 479..735 / 748..1004 / 1017..1273 / 1555..1811 / 1824..2080）；
  - 取中心 `(1414, 1245)` 作为点击物理像素。
- 启动：`AlchemyWorkshopUiPreview=true` 经 `dev-loop -Mode up -RequireSave` 进入存档，预览窗口打开（日志 `opened entity=4;holdTicks=1800;stacks=4`）。
- 发送：`dev-loop.ps1 -Mode click -X 1414 -Y 1245 -Foreground`，工具输出 `OK clicked left at 1414,1245 (physical pixels; the cursor stays there)`。
- 等待约 2s 后 `dev-loop.ps1 -Mode shot -Foreground -Out docs/ui-workshop-click-disarm-v1.29.png`（2560×1600，PrintWindow non-black 100%，pid 38896）。
- 窗口随后自动关闭：`closed-clean entity=0;activeEnd=0`；预览日志导出 `docs/runtime-workshop-click-preview-v1.29.log`（9行）。

## 2. 截图结果（`docs/ui-workshop-click-disarm-v1.29.png`）

- 「停止自动」按钮呈按下/悬停高亮（浅蓝），鼠标停在按钮上。
- 窗口页脚状态行从初始提示（`可存取精英/Boss雾核、取出K类凭证、导入旧库存；手动调合/自动方案UI与真实配方目录尚未接入；TW01/TW02暂缓`）变为 **`当前没有自动方案`**。
- 该文案正是 `OnDisarm()` 中 `AtelierWorkshopActions.DisarmAuto(_component)` 返回 false 分支：`SetStatus(cleared ? "已停止自动方案并清除保存的方案" : "当前没有自动方案");`；`_list.Invalidate()` 后库存列表不变（4栈：echo5/crystal3/essence4/`workshop.selftest.product×2`），摘要仍 `自管库存 4 种 / 14 件 · TW04进度 0 · 品质上限 100 · 自动:无方案`。
- 说明真实系统鼠标事件经游戏 uGUI/DSPCore 按钮命中 `OnDisarm` 并刷新了动态状态行；非直接调用、非程序化触发。

## 3. 回归与构建状态（本轮无代码改动）

- 正常配置（PID 33492，全开关 false）：PostLoad `workshopBuildingId=9905;...;ui=readonlyWindow;auto=explicitSchemeOnly`、`[AlchemyWorkshopUi] inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力/预览日志；仅加载期瞬态警告1、模块 Error/Exception 0。归档 `docs/runtime-workshop-click-normal-v1.29.log`（4行）。结束：DSPGAME 0、trueFlags 0。
- 构建与部署维持上一轮：Core **595 通过 / 0 失败**，Release 0 警告 0 错误；`Atelier-Icarus.dll` 2,509,312 B `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0`；`Atelier-Icarus.Core.dll` 108,032 B `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126`。

## 4. 边界与未完成（禁止夸大）

1. 本轮只物理点击了「停止自动」在**无方案状态**下的分支（显示「当前没有自动方案」）；其余 5 个按钮（存入雾核素材/取出雾核素材/刷新/导入旧库存/取出凭证）及「停止自动」有方案分支（清除方案并显示「已停止自动方案并清除保存的方案」）仍未物理点击，只经自检直调动作方法验证。
2. `click` 模式会抢占鼠标并要求桌面可见且游戏窗口在前台；本次在同机 2560×1600 全屏布局下成功。坐标依赖该布局；其他分辨率/窗口化/UI 缩放未验证。点击是否被操作系统投递成功没有额外输入日志，证据为点击后截图（页脚文案+按钮高亮），且预览结束时 `closed-clean`。
3. 本轮未改任何生产代码/Core/测试，无 Core 测试新增（仍 595/0）；未重跑 UI 自检/压力/持久化自检（正常配置回归已跑）；无新布局。
4. 仍无玩家手动调合、保存/启用自动方案 UI、真实炼金配方/触媒/M 类物品、K 凭证自管产出；自然击杀掉落适配器未做；TW01/TW02 暂缓；TK03 标签过滤未实现（无标签表）。
