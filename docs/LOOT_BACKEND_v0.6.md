# 黑雾事件掉落入包后端（v0.6.0 / 第30轮）

> 真实Interop事件输入→Core保底解析→真实玩家背包入包→幂等/轮转提交的后端。**不是黑雾战斗系统，也不是原版击杀掉落钩子**；尚未接入任何真实黑雾击杀来源。

## 已实现

- `AtelierRuntimeItemMap.Resolve(ctx)` 在PostLoad逐条解析238个物品稳定键到运行时整数ID；实机238/238。
- `EngineHost.GrantLootEvent(arg)` / Interop `<guid>:loot.grant`：输入格式同`loot.simulate`的 `Boss|eventId`、`Elite:Tier|eventId`、`Normal:Tier[:drop]|eventId`。
- 执行顺序：
  1. 从持久化State重建loot缓存/轮转运行态（修复读档后Host仍持初始化默认对象的隐患）。
  2. 在克隆`LootResolver/LootState`上先解析，重复eventId立即返回duplicate、不入包/不轮转。
  3. 对每项LootGrant按稳定键解析运行时ID，先入真实`GameMain.mainPlayer.package.AddItem`；只有每项完整交付才提交到原resolver/loot并回写State（bossWheel/accepted/recent）。
  4. 任一grant解析或背包入包失败时回滚已入包的测试件并返回error，不提交事件/不推进轮转。

## 实机自检（PID6240，opt-in `Debug.LootBackendSelfTest`）

- `Atelier runtime item ids resolved=238/238`
- Boss #1 `selftest-boss-1`：
  - `accepted=True;wheelUsed=0;bossWheel=1`
  - `delivered=9416x1+11551x1+10214x1`
  - `grants=mat.boss.essence x1[EquipmentSynthesis]+calib.legend x1[Calibration]+carrier.boss.echo x1[Alchemy]`
  - 玩家背包真实计数：首领源质9416、传说校准11551、轮转Boss核心10214各+1。
- 重复同eventId：`duplicate=True;delivered=0`，accepted保持1，源质不再增加。
- Boss #2：`wheelUsed=1; bossWheel=2`，轮转核心按下一件交付。
- `Elite:3|selftest-elite-1`：真实交付T3精英核心+校准数据T3各1，accepted到3。
- `Normal:2|selftest-normal-nodrop`：accepted到4，delivered为空，T2数据不增加。
- `Normal:2:drop|selftest-normal-drop`：真实交付T2校准数据+1，accepted到5。
- 最终 `PASS boss1Ok=True duplicateNoReGrant=True boss2Wheel1=True eliteOk=True normalNoDropNoGrant=True normalDropOk=True accepted=5 wheel=2 recent=5`。
- finally把测试加入背包的物品逐件取回到原始计数，恢复原wheel/accepted/recent并`SyncLootRuntime`；`RESTORED wheel=0 accepted=0 recent=0 originalInventoryCountsRestored=true`；MOD自身Warning/Error=0。
- 证据：`docs/runtime-loot-backend-selftest-v0.6.log`。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,238,464 bytes SHA256 `F7CD2D29AC3CC04B96FDA2499E7975F7E3C326F3DE8B66A22AC6D050AF5777FF`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；483 tests/0，编译0警告0错误；归档`LogOutput-20261219_192619-final-pid6240.log`；开关恢复false，游戏已退出。

## 尚未完成/风险

### 第32轮真实磁盘持久化验证：**FAIL（待修）**
- Seed进程真实`loot.grant("Boss|persist-loot-1")`交付3件并退出；新进程PID40516通过`StartGame(LastExit)`从AIC2磁盘存档恢复：`RELOAD-PROGRESSION initialized=True points=1`，loot字段/背包显示 `wheel=1 accepted=1 recent=1 inventoryEssence=1 legendData=1 carrier=1`。
- 但随后调用重建的`Host.GrantLootEvent("Boss|persist-loot-1")`却返回`accepted=True duplicate=False`并再次交付3件，`LootPersist VERIFY-FAIL`。说明至少一条路径上**运行中Host仍在使用未加载的loot State引用/缓存**；虽然第31轮同进程内存Codec+new EngineHost通过，但真实读档后原地State时缺陷复现。不可宣称loot持久化幂等通过。
- 测试清理已尝试扣回本次第二次错误发放的3件并重置State0；因可能消耗到原seed第一份中的同种物品，测试存档背包不再可信，恢复开发前备份如继续。所有调试开关恢复false，游戏已停止；需加Host/state引用诊断，确保EngineHost构造绑定`RuntimeTalentState`同一实例或Host方法每次使用RuntimeTalentState。

- 仅测试harness调用`GrantLootEvent`；没有真实黑雾死亡/外部击杀事件订阅桥，也没有原版掉落追加适配器，因此正常战斗不会自动发奖。
- 背包满/某grant添加不完全的失败回滚分支未实机注入验证；只验证成功交付+重复/分支。
- 幂等缓存、accepted、wheel均已写进State并可经AIC2序列化，但本轮只验证内存/实际入包，未重启读档核对loot轮转跨存档。Interop是通用字符串命令，任何有权限调用者须当作可信击杀事实，后端不认证战斗真伪。
- 未做装备专用源质只能装备合成的强制消耗接线（装备传说校准尚未作为真实可执行配方落地），三类掉落互不通用仅为Core规则与发放标签；未打通后续使用链。
- 没有邮件/掉落物/多人网络同步、日志持久化、全量保底统计或黑雾计时。


## 第31轮：loot字段AIC2往返与重建Host幂等（PID35208）

- 扩展`LootBackendSelfTest`：五类事件后（accepted5/wheel2/recent5）真实调用`PluginStateCodec.Export/Import`到全新`PluginSaveState`，核对bossCoreWheelIndex=2、acceptedLootEvents=5、recent含全部5个事件ID；随后用导入State new `EngineHost(imported)`尝试重复`Boss|selftest-boss-1`。
- 实机日志（`docs/runtime-loot-backend-persist-selftest-v0.6.log`）：`PASS ... accepted=5 wheel=2 recent=5 codecLootFieldsOk=True restoredHostDuplicateRejected=True [accepted=False;duplicate=True;delivered=0;reason=duplicate_event_or_rejected]`；重复事件后首领源质库存未增、accepted仍5、wheel仍2。
- finally从真实背包移除测试发放并`RESTORED wheel=0 accepted=0 recent=0 originalInventoryCountsRestored=true`；MOD自身Warning/Error=0。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,238,976 bytes SHA256 `106CC73BD74F921A7D3E00502754AD9BB56E09BE07208C13500363A8D2D42FE6`；Core `C959E97E68451F8C5ADD5D28AE338535A33F58F213106B8E0ECA6AAC6CF19977`；Core测试483/0，0警告0错误；归档`LogOutput-20261219_193051-final-pid35208.log`，开关恢复false，退出。
- 边界：这是同一运行中以AIC2编解码导入的新State重建Host的去重，不是实际磁盘存档重启读回loot；仍无真实黑雾事件源/原版Hook，背包满回滚分支未注入实机，装备/炼金实际消耗链与UI未实现。


### 第33轮：Host绑定修复已编译，实机重播被损坏测试存档阻塞（未通过）
- 代码将loot/Sync/Simulate/Grant读写统一转向`RuntimeTalentState`并新增`[LootRuntime]`哈希诊断；重新编译部署通过0警告0错误。
- 重播Seed多次因其它插件启动告警/自动退出保存不稳定；直接启动时Seed交付日志出现但`_lastexit_.dspcore`时间未更新。改Seed仅等待外部优雅退出后，真实背包已因前轮失败清理/残留及旧测试档状态而无法再入包：`player_package_delivery_failed;item=mat.boss.essence;wanted=1;added=0;rolledBack=True;eventCommitted=False`。退出仍无新导出文件，无法Verify。
- 因此Host绑定修复**尚无通过证据**；回滚拒绝提交路径获得实机日志但还需干净环境验证。所有开关false，游戏已停；下一步必须用全新测试存档或恢复已知干净备份后重播。


### 第34轮：Host绑定修复与显式保存重播仍未通过
- 干净恢复测试快照仍因原存档背包接近满仓导致Seed `player_package_delivery_failed;added=0;rolledBack=True;eventCommitted=False`；rollback分支实测未提交，但无法验证修复。
- 回到可入包测试快照，Seed交付成功并改为显式`GameSave.SaveCurrentGame(GameSave.LastExit)`，日志`SEED-SAVE result=True`，文件mtime更新但新进程读回`IMPORT-DONE initialized=False points=0`，保存的仍是默认State，loot验证仍不通过。
- 结论：当前AIC2/State绑定在真实保存路径仍有未解问题，Host/loot修复不能宣称通过。所有开关恢复false，游戏已停止；下一步须在SaveCurrentGame回调诊断写入的State对象/字段并改用与内存codec验证一致的持久化入口，测试存档需新档。


### 第35–36轮更正：真实磁盘loot持久化/幂等最终PASS（PID36924读取）
- 第34轮仅凭`IMPORT-DONE initialized=False points=0`误判整个State为默认；第36轮在Export加入State哈希与loot字段后证明导出对象同一且loot值真实写盘：`[StateDiag] EXPORT hash=-273873764 ... wheel=1 accepted=1 recent=1`。初始化点false0是因Seed测试在首次稳定初始化前执行，并非loot字段丢失。
- 代码将PluginStateCodec的Export/Import/Reset统一读取`AtelierIcarusPlugin.RuntimeTalentState ?? liveState`，并保留完整哈希/字段诊断；`EngineHost`loot同步/提交同样统一RuntimeTalentState。
- 第36轮新进程PID36924显式从磁盘`StartGame(LastExit)`加载后日志：`IMPORT-DONE initialized=False points=0 level=1`（对应上述时序测试档），`RELOAD-PROGRESSION ...`；随后`[LootRuntime] grant event=persist-loot-1 hostStateHash=299106816 liveStateHash=299106816 liveRecent=1 resolverRecent=1 contains=True liveWheel=1 liveAccepted=1`；`[LootPersist] VERIFY-PASS wheel=1 accepted=1 recent=1 inventoryEssence=1 legendData=1 carrier=1 duplicateAfterReload=[accepted=False;duplicate=True;delivered=0;reason=duplicate_event_or_rejected]`。
- 确认真实磁盘读回的wheel/accepted/recent缓存使重复Boss事件被拒绝且不再入包；随后`VERIFY-CLEANUP removed delivered test items x3 restored wheel=0 accepted=0 recent=0`，游戏退出。证据：`docs/runtime-loot-persist-verify-fixed.log`。
- 最终编译部署哈希：`Atelier-Icarus.dll`2,243,072 bytes SHA256 `5092DED76A2D4C821E1E6D8183AD08EAB93A866DF99319DAC20EDC516424F3DC`；Core同前。测试483/0，0警告0错误；全部调试开关false。
- **更正**：第32/34轮“loot持久化失败/保存默认State”结论中关于loot字段的部分作废；第32轮确有的Host缓存问题通过统一RuntimeState修复，第36轮端到端通过。初始化点字段的时序问题属于测试在稳定初始化前提前Save，不否定此loot结果。测试仍是在已声明不可信的r33档上清理扣回，不能作为物品归属干净档验收；其余大范围功能仍未完成。
