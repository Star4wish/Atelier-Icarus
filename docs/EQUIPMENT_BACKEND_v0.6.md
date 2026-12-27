# 五槽装备持久化后端（v0.6.0 / 第27轮）

> 仅装备槽位稳定键、后端编解码与Core加成汇总已接通；**不是实际生效的五槽装备补丁/UI**。

## 已实现

- `PluginSaveState` 新增 `string[] loadout`（5槽稳定键或null），纳入显式`PluginStateCodec` AIC2记录尾部字段；旧v2块缺少该尾部时回退5个空槽，兼容第26轮正文格式。
- `EngineHost` 新增三条Interop后端：
  - `<guid>:equipment.status`：返回五槽、各槽稳定键、Core `EquipLoadout.ComputeNodeBonuses()`的单节点封顶加成。
  - `<guid>:equipment.equip "<variant stableKey>"`：校验`GearCatalog.TryGet`，只放入该变体固定槽位；同槽替换返回`previous`；写回`loadout`持久化State。
  - `<guid>:equipment.unequip "<maincannon|secondary|shield|armor|thruster|0..4>"`：清对应槽并返回previous和重新汇总的加成。
- 加载时逐槽校验稳定键存在且槽位匹配，无效/错误槽条目清空；全部使用Core `EquipLoadout`/`GearCatalog`。

## 实机自检（PID36020）

- 默认关闭的 `Debug.EquipmentBackendSelfTest`，内存清空并装备5槽代表变体，finally恢复原空loadout。
- `PASS equipped5=true nodeBonusCapOk=True`；装备5件时10个节点的各+1加成，均≤3。
- 同槽重装返回前一变体：`replacementPreviousOk=True`。
- 卸下Armor槽后加成数 `10→8`：`unequipArmorOk=True`。
- 真实调用`PluginStateCodec` MemoryStream导出/导入：`codecRoundTrip=True bonusesRoundTrip=True`。
- 恢复：`RESTORED loadout=empty,empty,empty,empty,empty`；MOD自身Warning/Error=0。
- 原始证据：`docs/runtime-equipment-backend-selftest-v0.6.log`。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,226,176 bytes SHA256 `B1B958B4550D0A216FAE268D2337415D8C16E90A5F7D0CE15C257DDB684353CB`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；Core测试483/0，编译0警告0错误；归档`LogOutput-20261219_190643-final-pid36020.log`；开关恢复false，游戏已退出。

## 未完成/不能宣称

- **无真实玩家装备UI/库存绑定/装备物品扣除或拥有校验**；Interop允许填任意已注册稳定键，仅测试harness实际调用，不是正常玩家获取/换装流程。
- 未将这五槽加成接入有效天赋等级、核心属性聚合或Mecha写回；实际伤害/护盾/装甲/速度无变化。无受控Harmony补丁、无属性导出前还原基线。
- 未与TWK02/其他天赋效果联动验证实时战斗数值；未验证装备加成只对已投入战斗节点生效（Core `EquipLoadout.ComputeNodeBonuses`只汇总变体自带Bonuses，后续StatAggregator须过滤已投节点）。
- 未做蓝图/拆除/装备后物品归属、跨玩家或多人，也未做正常UI切换五槽的实机截图。
- 第26轮真实持久化修复仍有效：AIC2状态读回含初始化和points；本轮装备loadout仅内存codec往返验证，未单独实际存盘重载非空装备栏。


## 第28轮：有效天赋等级接线（gearBonuses）与已投/未投节点实测（PID14328）

- `EngineHost.EquipGear`/`UnequipGear`每次更新loadout后调用`SyncGearBonuses`：经Core `TalentPersistence.Load`→`TalentState.SetGearBonuses(EquipLoadout.ComputeNodeBonuses())`→`Store`写回`gearBonuses`；新增Interop `equipment.effective <nodeId>`返回allocated/gear/effective。
- 实机自检扩展（仍为默认false的`EquipmentBackendSelfTest`，内存finally恢复）：五槽装备、替换同槽、卸Armor后，给`combat.fire.r06.c0`普通已投1级；`EquipmentEffectiveTest PASS allocatedNode=combat.fire.r06.c0 allocated=1 gear=1 effective=2 expected=2 unallocatedNode=combat.survival.r07.c0 unallocatedEffective=0 persistedGearBonuses=8 hostProbe=[node=combat.fire.r06.c0;allocated=1;gear=1;effective=2;cappedByCore=true]`。
- 同时原有 `EquipmentBackendTest PASS`仍通过：五槽满装备、变体节点加成总数10→卸Armor后8、替换previous、AIC2编解码往返loadout与加成一致。`RESTORED loadout=empty,empty,empty,empty,empty ranks=0 gearBonuses=0`，MOD自身Warning/Error=0。
- 证据`docs/runtime-equipment-effective-selftest-v0.6.log`。最终Release/部署一致：`Atelier-Icarus.dll`2,228,736 bytes SHA256 `81BA2E7982A9288557AAA38F6EB92254EB28ECF44D0259EA880B79D201B57D5A`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；Core测试483/0，编译0警告0错误；归档`LogOutput-20261219_191136-final-pid14328.log`；开关恢复false，游戏退出。
- **仍不是实际战斗效果**：已证明有效等级后端会在已投入战斗普通节点上叠加装备，未投入节点保持0（因此装备不能解锁节点）；关键节点加成为正只由测试Core校验；尚未将effective ranks映射百分比写入Mecha、无实际五槽UI/物品拥有扣除/战斗Harmony。装备栏非空真实磁盘往返仍未单独测；测试内存rank/gearBonuses已恢复。


## 第29轮：非空五槽与gearBonuses真实磁盘跨进程往返（PID23428保存→PID36172恢复）

- 新增默认false的`EquipmentPersistSeed/Verify`，仅在测试存档opt-in：Seed在稳定运行期清空原状态，通过Host装备五槽代表变体（每槽第一变体）并给`combat.fire.r06.c0`已投1级后重同步，日志`[EquipPersist] SEED-READY equipped=5 gearBonuses=10 allocatedNode=combat.fire.r06.c0 allocated=1 effective=2 requesting graceful Application.Quit`；`_lastexit_.dspcore`由31,006增到31,462字节，确认新AIC2尾含装备栏。
- Verify与`PersistVerify`组合启动新进程，显式`StartGame(LastExit)`加载磁盘档；真实日志（`docs/runtime-equipment-persist-verify-v0.6.log`）：
  - `IMPORT-DONE initialized=True points=1 level=1`
  - `RELOAD-PROGRESSION ... normalRanks=1`
  - `[EquipPersist] VERIFY-RESTORED equipped=5 loadout=gear.photon_lance.mk1.fine.tpl0,gear.barrage_array.mk1.fine.tpl0,gear.deflection_shield.mk1.fine.tpl0,gear.composite_armor.mk1.fine.tpl0,gear.curvature_thruster.mk1.fine.tpl0 gearBonuses=10 allocatedNode=combat.fire.r06.c0 allocated=1 effective=2 capOk=True`
  - `VERIFY-CLEANUP cleared test loadout/gearBonuses and node=combat.fire.r06.c0 remainingRanks=0`，自身Warning/Error=0。
- 结论：DSPCore插件AIC2存档真实保留非空五槽loadout、普通节点rank、gearBonuses；跨进程重新计算的有效等级2保持。测试后清理了装备/rank/gearBonuses，退出将干净状态写回。
- 证据`docs/runtime-equipment-persist-seed-v0.6.log`、`docs/runtime-equipment-persist-verify-v0.6.log`。最终Release/部署一致：`Atelier-Icarus.dll`2,231,296 bytes SHA256 `DA39D8F16CB66DC4B1EB5831F7B58B1E057CD15106CC4A9E25035DB98AEF80CE`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`。Core测试483/0，0警告0错误；归档`LogOutput-20261219_191830-final-pid36172.log`；三个调试开关恢复false，游戏已退出。
- 仍不改变边界：仅装备状态/有效等级后端，未将数值写入Mecha/任何战斗Harmony，无玩家装备UI/物品拥有扣除；seed为固定测试五件，非正常玩法获得。
