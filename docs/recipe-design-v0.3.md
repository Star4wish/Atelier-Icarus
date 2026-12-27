# 装备装配链设计补记 · Atelier-Icarus v0.3

> 目的：记录已在游戏内注册的15条装备装配配方及其来源，区分 v0.4 原文精确值与工程补全设计。最终数值仍应经过玩法模拟与实机回归调参。
>
> 口径：物品池 v1.1 的191装备/校准物品没有“主炮基体/控制核心”等额外物品位。为落实 v0.4 §5.3 明示的三段供应链，本工程新增 **10个固定中间部件**（每基底“基体”“控制核心”各1），因此 v0.3 目录共238物品：原定228 + 10中间部件。总装备制作配方从规划的35条变为当前已落地 **15条装配**＋尚待校准台的30条校准操作；不把随机校准伪装成普通固定产出配方。

## 1. 规则

- 全部使用原版制造台 `ERecipeType.Assemble`；批次1；`Handcraft=true`、`Productive=true`。
- `TimeSpend = 描述秒数 × 60`（游戏 tick）。
- 所有配方挂到原版科技 **1001 电磁学** 的 `UnlockRecipes`；新档研究该科技时游戏 `GameHistoryData.UnlockTech` 会逐条调用 `UnlockRecipe`。
- v1.1 只支持本MOD新档；旧测试档若在注册前已解锁1001，其旧 `recipeUnlocked` 集合不会自动补入新配方ID，需要开新档验证正常解锁。后续如要显式支持旧档需另设计并记录，不改写既有GearHistory。
- 固定物品无动态品质/特性；基体和控制核心只作下一段装配输入，不是可装备变体、不参与炼金或天赋解锁。

## 2. 原版材料ID（实机目录核对）

| ID | 物品 | ID | 物品 |
| ---: | --- | ---: | --- |
| 1101 | 铁块 | 1103 | 钢材 |
| 1104 | 铜块 | 1105 | 高纯硅块 |
| 1106 | 钛块 | 1107 | 钛合金 |
| 1111 | 棱镜 | 1112 | 金刚石 |
| 1203 | 电动机 | 1204 | 电磁涡轮 |
| 1301 | 电路板 | 1303 | 处理器 |

注：v0.4叙述中的“铁板/铜板/硅板/钛板”对应本机0.10.35中文版的“铁块/铜块/高纯硅块/钛块”；材料ID来自运行时目录，不硬编码到协议。

## 3. 主炮：v0.4 §5.3 原文精确值（Source = v0.4-exact）

| 稳定配方键 | 输入 | 输出×1 | 时间 |
| --- | --- | --- | ---: |
| `assembly.photon_lance.frame` | 铁块20 + 铜块10 + 高纯硅块5 | `component.photon_lance.frame` 主炮基体 | 4s |
| `assembly.photon_lance.core` | 电路板10 + 处理器2 + 钛块5 | `component.photon_lance.core` 武器控制核心 | 6s |
| `assembly.photon_lance.module` | 主炮基体1 + 武器控制核心1 + 金刚石2 | `gear.uncalibrated.photon_lance` 未校准光子长矛 | 8s |

## 4. 其余四槽：工程补全（v0.4未给最终材料名与数量）

v0.4 §5.3只明确给出主炮表并说其余四槽“同构，只换材料与中间物”，未提供具体数值。以下为按槽位角色和现有原版材料做出的补全，`Source=project-completion`（基体/核心）或 `project-completion-derived`（末段沿用主炮8s/两基材/金刚石2结构），可在不改变稳定键的情况下调整。

### 4.1 副炮 弹幕阵列

| 稳定配方键 | 输入 | 输出×1 | 时间 |
| --- | --- | --- | ---: |
| `assembly.barrage_array.frame` | 铁块20 + 铜块15 + 高纯硅块8 | `component.barrage_array.frame` 副炮基体 | 4s |
| `assembly.barrage_array.core` | 电路板12 + 处理器3 + 电动机4 | `component.barrage_array.core` 连射控制核心 | 6s |
| `assembly.barrage_array.module` | 副炮基体1 + 连射控制核心1 + 金刚石2 | `gear.uncalibrated.barrage_array` 未校准弹幕阵列 | 8s |

### 4.2 护盾 偏导护盾

| 稳定配方键 | 输入 | 输出×1 | 时间 |
| --- | --- | --- | ---: |
| `assembly.deflection_shield.frame` | 高纯硅块20 + 钛块10 + 棱镜4 | `component.deflection_shield.frame` 护盾发生器基体 | 5s |
| `assembly.deflection_shield.core` | 电路板10 + 处理器3 + 棱镜2 | `component.deflection_shield.core` 偏导场控制核心 | 7s |
| `assembly.deflection_shield.module` | 护盾发生器基体1 + 偏导场控制核心1 + 金刚石2 | `gear.uncalibrated.deflection_shield` 未校准偏导护盾 | 8s |

### 4.3 装甲 复合装甲

| 稳定配方键 | 输入 | 输出×1 | 时间 |
| --- | --- | --- | ---: |
| `assembly.composite_armor.frame` | 钢材20 + 钛合金10 + 钛块10 | `component.composite_armor.frame` 装甲基体 | 6s |
| `assembly.composite_armor.core` | 电路板10 + 处理器2 + 电磁涡轮2 | `component.composite_armor.core` 结构控制核心 | 7s |
| `assembly.composite_armor.module` | 装甲基体1 + 结构控制核心1 + 金刚石2 | `gear.uncalibrated.composite_armor` 未校准复合装甲 | 8s |

### 4.4 推进 曲率推进器

| 稳定配方键 | 输入 | 输出×1 | 时间 |
| --- | --- | --- | ---: |
| `assembly.curvature_thruster.frame` | 钢材20 + 钛合金8 + 钛块8 | `component.curvature_thruster.frame` 推进器基体 | 6s |
| `assembly.curvature_thruster.core` | 电路板10 + 处理器3 + 电动机4 | `component.curvature_thruster.core` 曲率控制核心 | 7s |
| `assembly.curvature_thruster.module` | 推进器基体1 + 曲率控制核心1 + 金刚石2 | `gear.uncalibrated.curvature_thruster` 未校准曲率推进器 | 8s |

## 5. 未注册的校准部分

- 设计目标仍是：未校准模块 + 对应T1–T5/传说校准数据 + 电力，由自定义校准台在指定时间随机产出合法变体；每件传说固定额外消耗装备专用首领源质1。
- 当前游戏内没有校准台建筑/随机校准组件，不能把随机变体注册成固定装配配方冒充已实现。因此30条校准操作留待校准台切片；装备变体与校准数据作为物品已存在，但当前不能通过配方直接获得。
