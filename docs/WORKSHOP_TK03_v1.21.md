# 炼金工坊 Core：TK03「追加投入」额外配料槽规则与方案重放（v1.21，2026-12-21 第155轮）

> 第18轮切片：补齐已定稿关键天赋 **TK03 追加投入** 的可实现部分。原始资料写的是 `planOp AddExtraIngredient(binding) max1; contributes only if placedCells>0; auto binding stored` 与“每次调合增加1个额外材料槽；材料必须实际放置≥1片并消耗，自动方案绑定具体物品并检库存”。因基础配料槽数与“符合标签”标签表属于未来配方数据，本轮以可选 `AlchemySynthesisRequest.BaseMaterialSlots`（0=不限制，保持旧请求兼容）承接配方数据，由 TK03 显式 planOp 允许 `+1` 槽并随方案持久化/重放。

## 1. Core 实现

### 1.1 请求与枚举（`AlchemyWorkshop.cs`）
- `AlchemyPlanOpKind` 新增 `AddExtraIngredient = 3`（复用 `PlacementIndex` 绑定额外材料的那一片放置；`Element` 必须为 `None`）。
- `AlchemySynthesisRequest` 新增 `BaseMaterialSlots`（默认 0 = legacy 不限制；`<0` 返回 `invalid_base_material_slots`）。

### 1.2 `AlchemyWorkshopEngine.Execute`
- planOps 处理新增分支：
  - `talents.TK03<=0` → `TK03_locked`；
  - 第二个 `AddExtraIngredient` → `TK03_extra_ingredient_already_declared`；
  - 带非 `None` 的 `Element` → `extra_ingredient_bad_element`；
  - 记录 `extraIngredientPlacement`。
- 在计算实际使用材料（每个至少 1 片放置）后，若 `BaseMaterialSlots > 0`：
  - 实际互异使用材料数 `distinctUsed <= BaseMaterialSlots`：正常执行（无需 TK03/op）；
  - 超出：没有 `AddExtraIngredient` → `extra_ingredient_slot_required`；`distinctUsed > BaseMaterialSlots+1` → `too_many_materials_for_slots`；绑定放置对应材料实际使用数 `<=0` → `extra_ingredient_not_placed`；
  - 通过后该额外材料按普通已放置材料参与品质加权（`usedMaterials`/`Q_mat`）与特性候选池，并在事务提交时按放置片数消耗。
- `BaseMaterialSlots=0`（旧请求默认）时保持原行为不限制材料数；但显式 `AddExtraIngredient` op 仍要求 TK03 且最多 1 个。
- **未实现**：“符合标签的物品”标签限制（资料无标签表）；`placedCells>0` 以“该放置被盘面接受且计入 usedCounts”近似（与既有材料使用统计一致，不逐格复核被后续覆盖后剩余占格）。

### 1.3 `AlchemyScheme`（`AlchemyAutomation.cs`）
- 新增 `BaseMaterialSlots` 属性；`Capture` 校验并复制；`ToRequest` 带入；`Validate` 校验非负、允许 `AddExtraIngredient`（元素必须 None、最多1个、放置索引在范围）；`WriteTo/ReadFrom` 在 `BaseCyclePower` 之后追加写入/读取 `BaseMaterialSlots`。
- 方案重放仍由 `AlchemyWorkshopEngine` 在完成时执行，因此自动方案保留 `AddExtraIngredient` 绑定（planOps 原本已序列化 Kind/PlacementIndex/Element）并每次检查原生 TK03 解锁。
- **格式说明**：方案二进制新增尾字段，旧版已保存的方案记录不向后兼容（新 `ReadFrom` 会多读 4 字节）；旧版组件数据“无方案尾部”的 EOF 兼容分支不变（仍由组件 `hasScheme` 字节判断）。当前测试存档无遗留工坊组件。

## 2. 测试与实机证据

### 2.1 Core 测试（+10 → 总数 587）
`WorkshopTests` 新增 v1.9 TK03 用例（3×3 盘面、echo 放两片、crystal 一片、essence 一片，`BaseMaterialSlots=2`）：
1. `BaseMaterialSlots=3`（在基准内，无 TK03/op）→ 成功；
2. `BaseMaterialSlots=2` 无 op → `extra_ingredient_slot_required` 且不扣料；
3. 有 op 但 `TK03=0` → `TK03_locked`；
4. `TK03=1` + 绑定 essence 的 op → 成功，echo/crystal/essence 全扣、产物入库存；
5. 两个 op → `TK03_extra_ingredient_already_declared`；
6. `BaseMaterialSlots=1` + TK03 + 1 op、3 种材料 → `too_many_materials_for_slots`；
7. op 带 `Element.Fire` → `extra_ingredient_bad_element`；
8. 含 op/`BaseMaterialSlots=2` 的方案 `WriteTo→ReadFrom` 后字段与绑定保留；
9. 该方案自动重放时 `TK03=0` → 失败 `TK03_locked`（进度停在1）
10. `TK03=1` 自动重放 → 成功并扣掉绑定的额外材料 essence。
- 首次运行 586/1：测试盘面只放了1片 echo 却断言扣2；修正为2片并同步绑定索引后 587/0。

### 2.2 构建/部署
- Core **587 通过 / 0 失败**；Release **0 警告 / 0 错误**。
- Plugin DLL 无源码改动（哈希不变）：2,505,728 B `070EE5A5C5CE77142E43BA7194FB5F11DDAE4E6DCA97D6FB4878485B80CE3819`。
- Core（变更）：107,008 B `81B65286D376969A40A32D77DE94692AB764653CC711485C9C36197A00DB36F8`（Release=部署）。

### 2.3 实机自检（PID 12612，`Debug.WorkshopAutoSelfTest=true`）
- 验证新方案格式在组件 Export/Import 往返与自动循环下正常：
  `[AlchemyWorkshopAutoTest] PASS autoCompletions=2;...;codecOk=True;captureLockedThrew=True;hasSchemeAfterDisarm=False;...;interopOk=True;disarmActionOk=True;oldEofOk=True;...;nativeRestored=true;activeBefore=0;activeEnd=0;cleanupOk=True`
- 归档 `LogOutput-20261221_072648-final-pid12612.log` → `docs/runtime-workshop-tk03-selftest-v1.21.log`（9行）。

### 2.4 正常配置回归（PID 41700，全开关 false）
- PostLoad、`inspect-hook-attached`、`COMPATIBLE 221/221`；无自检/自动/压力日志；仅加载期瞬态警告1、模块 Error/Exception 0。
- 归档 `LogOutput-20261221_072919-final-pid41700.log` → `docs/runtime-workshop-tk03-normal-v1.21.log`（4行）。结束：DSPGAME 0、trueFlags 0、Release=部署。

## 3. 边界与未完成（禁止夸大）

1. **无真实配方使用 `BaseMaterialSlots`**：配方/M 类目录仍未定稿，正常玩家路径没有手动调合/方案 UI 或真实请求；TK03 只在 Core 测试与方案重放 API 中可达。
2. **标签限制未实现**：原始行“符合标签的物品”没有标签表，本轮不设标签过滤；任意已放置材料都可作为绑定的额外材料。
3. **绑定按放置索引而非独立货币式材料槽**：`AddExtraIngredient.PlacementIndex` 指向某一放置，验证该放置材料被使用；`distinctUsed<=base+1` 时未验证绑定的是唯一“额外”材料（在 base+1 情形任意已用材料绑定均可）；`distinctUsed<=base` 时也允许带 op（无实际效果）。需最终配方/UI 再收紧。
4. **placedCells>0 近似**：以放置被盘面接受并进入 `usedCounts` 为准，与既有引擎材料计数一致；不逐格检查后被覆盖剩余占格。
5. **方案二进制格式变更**：新增尾部 `BaseMaterialSlots`，旧版方案记录不兼容（未发布旧档）；组件旧 EOF（无方案）兼容已由实机 `oldEofOk=True` 验证。
6. 未新增窗口条目/截图；TK03 解锁仍需凭证（B 阶段过渡配方）与原生研究；自动方案 UI、产物领取中的 M 类动态物品、TW01/TW02 等既有边界不变；Core 测试之外未做实机 TK03 自动方案（Prepared 只在 Core 单测和 auto 自检的现有方案上验证）。
7. 未在组件/持久化自检中放入含 `AddExtraIngredient` 的持久化方案；故该方案的跨进程磁盘恢复未测（仅内存编解码与 Core 重放）。
