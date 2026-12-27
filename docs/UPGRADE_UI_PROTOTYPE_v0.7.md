# 升级页原型浮层（v0.7.0 / 第47轮）

> **【已被新设计取代｜2026-12-19 v1.2修正案】用户明确：天赋点改为升级定量发放的可消耗物品；天赋必须在原版科技页「升级」标签以原生科技节点手动研究/消耗解锁，不使用F9外部窗口，不再以插件内部TalentPoints/NormalRanks为玩家主路径；普通节点用低封顶多级科技，装备/临时加点可让有效等级超过基础上限（如5+2=7）。本文保留为历史证据，不得作为现行设计或后续实现基线。现行规范：[TALENT_TECH_REDESIGN_v1.2.md](TALENT_TECH_REDESIGN_v1.2.md)。**



> **这是 Unity IMGUI 后端原型，不是定稿 v1.1 §7.3 要求的“原版科技页 > 升级标签页中的四分支统一升级UI”。** 它验证了“玩家在真实游戏里按键、看到持久化状态、点击按钮改变状态并确认重置”的最小交互闭环；不能据此宣称升级页UI或完整天赋玩法完成。

## 当前可用原型

- 配置 `[UI] PrototypeUpgradePanel = true`（默认开启但浮层初始隐藏；不是刷取资源/生产的调试测试开关）。
- 游戏内按 **F9** 切换浮层；初始只读显示：
  - 共享普通点数、机甲等级；
  - Fire/Survival/Mobility各自已投普通点、专精索引、已解锁战斗关键计数；
  - 炼金普通rank总数、已解锁炼金关键、当前专精；
  - 战斗关键总数与带装备加成的节点数。
- 可点击测试操作（均直接调用已有Host/Core后端，写AIC2 State）：
  - `Fire r06.c0 +1`、`Survival r06.c0 +1`、`Mobility r06.c0 +1`：仅分配对应测试普通节点1级（真实受共享点数/3级上限规则约束）；
  - `Alchemy TW04 +1`、`Alchemy TW05 +1`；
  - `Reset ordinary talents...` → 展开确认说明 → `CONFIRM RESET ordinary points` 才执行重置；`Cancel`取消。只返普通点、清专精，已解锁关键/已耗凭证不返还。
- 界面上还有 `Close` 按钮；`Key unlock buttons are not in this prototype`，关键解锁仍只有后端Interop/自检。没有点数获取、等级/里程碑事件源、原生科技页挂载、图标展示、tooltip、技能/属性效果。
- 文本为英文基础IMGUI，因为首版仅验证交互与状态绑定；不满足最终中文本地化/美术/版式。

## 真实交互证据（PID38284）

- 实机启动后CUA真实键盘F9，日志`[UpgradePanel] visible=True`，截图显示初始：
  - `Shared talent points: 1`
  - 三系spent0/keys0、ALCHEMY normal ranks0、关键0、点数1。
- `dev-loop -Mode click -Foreground`真实前景物理点击`Alchemy TW04 +1`：
  - 日志`[UpgradePanel] ok=allocated;node=TW04;levels=1;rank=1;pointsLeft=0;pointsSpent=1`
  - 再截图显示点数变0、ALCHEMY normal ranks变1。
- 点击`Reset ordinary talents...`：截图显示警告与确认按钮，尚未执行重置。
- 点击`CONFIRM RESET ordinary points`：
  - 日志`[UpgradePanel] ok=reset;refunded=1;pointsBefore=0;pointsAfter=1;normalRanksBefore=1;normalRanksAfter=0;specializationsCleared=true;unlockedKeysPreserved=0;keyItemsNotReturned=true;legacyConversion=0`
  - 测试档恢复正常1点/0普通rank，未消耗测试道具。
- 自身Warning/Error=0；所有Debug selftest保持false；选择退出并归档完整日志。

## 原始证据与截图

- `docs/ui-prototype-upgrade-overlay-v0.7.png`（完整截图）与 `...-crop.png`（实际760×620窗口裁剪）
- `docs/ui-prototype-upgrade-allocated-v0.7.png` 与 `...-crop.png`
- `docs/ui-prototype-upgrade-reset-confirm-v0.7.png` 与 `...-crop.png`
- `docs/runtime-upgrade-panel-prototype-v0.7.log`
- 归档`LogOutput-20261219_205920-final-pid38284.log`（14,973,593 bytes）
- 最终构建：`Atelier-Icarus.dll`2,261,504 bytes SHA256 `1BFF8A3D25D795F95175D25338D2E94CC8DC24950EDEC874ACED6100302240C1`；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；Core测试486/0，0警告0错误；游戏已退出。

## 已知缺陷/设计偏差（下轮须改）

- **入口偏差**：原版科技页升级标签/四分支统一区域尚未接入；F9浮层只是临时替代，必须保留为原型/调试，不可冒充最终布局。
- **背景透明串字**：IMGUI窗口背景不足以遮住底层教程/建筑文字，出现严重重叠（截图可见）；需要不透明背景或正确UI素材。未用原生Unity UI，不具备最终美术质量。
- **只读+有限按钮**：无全量节点列表、星级/分支路径、tooltip、锁定原因、图标接入、关键凭证解锁按钮、三选一确认、重置预览；仅有5个普通节点+1个重置动作。
- 未验证鼠标悬停/滚动/不同分辨率；当前物理坐标基于2560×1600。CUA窗口消息点击未触发，经dev-loop前景真实鼠标成功；后续需真实玩家常规输入回归。
- F9默认启用只切换浮层，不自动给点/改属性；原型的按钮会真实修改当前存档，尤其Reset，应先备份/只在测试档用。测试后已重置回原1点0rank。
- 无Mecha/属性/Harmony实际效果；装备加成仅显示计数；本轮仅后端UI原型，不是定稿升级页完成。


## 第48轮：不透明背景、动作反馈与真实UI驱动Fire分配（PID41560，完整归档18,093,461B）
- UI修复：`DrawUpgradePanel`以不透明深色1×1纹理铺满自绘窗口背景，不再透出底层教程/基地文字；增自带标题、`Last action: ...`反馈行；按钮统一经`UpgradePanelAction`捕获结果/异常同时写日志和面板，避免只有日志看到反馈。Core规则/后端未改。
- 实机：新进程PID41560标准启动；CUA F9真实显示不透明面板，初始`Shared talent points:1 / FIRE spent0 / ALCHEMY normal ranks0`。第一次dev-loop合成点击未命中/未产生动作；换CUA窗口坐标物理点击`Fire r06.c0 +1`成功。
- UI实际动作结果：面板即时变`Shared talent points:0`、`FIRE spent1 spec none keys0/13`，`Last action: ok=allocated;node=combat.fire.r06.c0;levels=1;rank=1;pointsLeft=0;tree=fire`；日志同名`[UpgradePanel] ok=allocated...`。证明首个战斗普通分配由真实玩家点击驱动并反馈状态。
- Reset两步：CUA真实点`Reset ordinary talents...`后截图显示警告和`CONFIRM RESET ordinary points`/`Cancel`；点确认后面板恢复`Shared talent points:1 / FIRE spent0`，`Last action: ok=reset;refunded=1;pointsBefore=0;pointsAfter=1;normalRanksBefore=1;normalRanksAfter=0;specializationsCleared=true;unlockedKeysPreserved=0;keyItemsNotReturned=true;legacyConversion=0`；日志一致。测试点/rank已恢复1/0，MOD自身Warning/Error=0；退出完整归档`LogOutput-20261219_211224-final-pid41560.log`。
- 证据：`docs/ui-prototype-upgrade-opaque-v0.7.png`（初始全屏）、`...-crop.png`（760×620原生窗口裁剪）；`docs/ui-prototype-upgrade-opaque-fire-v0.7.png`/`...-crop.png`（Fire分配与状态反馈，截图时游戏包裹打开但不影响面板状态）；`docs/ui-prototype-upgrade-opaque-confirm-v0.7.png`/`...-crop.png`（确认警告）；`docs/ui-prototype-upgrade-opaque-reset-v0.7.png`/`...-crop.png`（重置后恢复）；日志`docs/runtime-upgrade-panel-opaque-v0.7.log`。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,262,528 bytes SHA256 `8AC1CC593D9AB113B38DCD96F0C694A08947D706DB897485A4A20F13BEB91926`；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；Core测试486/0，0警告0错误；`PrototypeUpgradePanel=true`（默认隐藏F9），所有Debug selftest false；游戏已退出。
- **改进不等于定稿**：不透明版可读性明显改善，但仍是英文IMGUI调试风格、深色大空白区；不是原版科技页升级标签，也没有节点树/图标/tooltip/全部普通与关键解锁/三选一/实际效果。Reset会真改测试存档普通点，已恢复。未测试其他按钮/分辨率/点击器兼容，不宣称完整玩家UI验收。


## 第49轮：原型加入关键解锁按钮与真实缺失凭证反馈（PID40700）
- 不透明面板新增一行8个关键尝试按钮：`TK01/TK02/TK03/TAK01/TAK02/TWK01/TWK02`与`Fire CK-5`，映射到现有`Host.UnlockAlchemyKey`/`Host.UnlockCombatKey`，无免费发放、无规则放宽；仍无生存/机动关键按钮、图标或锁定灰显/悬停解释，点击后用`Last action`文字给出结果。
- 实机PID40700标准启动/F9；真实CUA点击一次原目标TWK02位置实际命中TWK01（根据日志确认，不冒充TWK02测试），面板及日志：`error=missing_key_item;node=TWK01;item=key.alch.auto_gear#9867;have=0`。真实点击`Fire CK-5`：`error=missing_key_item;node=CK-fire-5-0;item=key.combat.fire.dawn#10192;have=0`。两次操作后点数仍1、三系spent0、全部key0；未解锁、未扣道具，自身Warning/Error=0。
- 新截图：`docs/ui-prototype-upgrade-keybuttons-v0.7.png`/`...-crop.png`（8按钮初始）；`docs/ui-prototype-upgrade-key-twk01-missing-v0.7.png`/`...-crop.png`；`docs/ui-prototype-upgrade-key-fire-key-missing-v0.7.png`/`...-crop.png`。日志`docs/runtime-upgrade-panel-keyattempts-v0.7.log`；完整归档`LogOutput-20261219_211831-final-pid40700.log`6,831,423B；游戏已停。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,263,552 bytes SHA256 `6A6A58E216F24773E3FF7DB3A12E3B0B700554EB9186B95A89BA597CA474C3D7`；Core不变`E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；Core测试486/0，编译0警告0错误；Debug selftests全false、`PrototypeUpgradePanel=true`。
- **未验证/偏差**：关键正向解锁通过UI仍未实测（仅后端自检），TWK02、其余炼金关键、战斗其它39关键与专精三选一均不在可操作面板；`TK01`反馈missing_key_item而非先提示前置不足，说明当前顺序缺少清晰锁定原因/灰显；无图标/原生升级页。不能把按钮增多称为完整关键玩法或定稿UI。


## 第50轮：重置返点预览与停止开发冻结（PID41176）
- Host新增只读`ResetPreviewText`：从持久化State统计普通应返点、已选专精、已解锁关键，并声明凭证不返还/legacy0。确认页面显示实机预览：Fire r06.c0已投1、points0时`Refund preview: +1 ordinary point(s); 0 specialization(s) will clear; 0 unlocked key(s) stay unlocked; consumed key vouchers are NOT returned; legacy conversion 0.`。
- 真实CUA F9后点Fire分配成功，截图`docs/ui-prototype-upgrade-reset-preview-v0.7-crop.png`；确认界面尚未点击确认，用户要求停止开发。进程正常退出归档`LogOutput-20261219_213105-final.log`20,512,552B；最终日志`EXPORT initialized=True points=0`，_lastexit_.dspcore31,038B mtime21:30:08。**当前测试档为0点/Fire1，未重置**；上一轮复位证据不属于当前档。
- 最终DLL 2,264,064B SHA256 `B7CC0D7B8F79216DE8ABA172C467A6DB1DAEB0C17D13E3C0FB2BBC9F90E1C28F`；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0，0警告0错误；Debug selftests false，PrototypeUpgradePanel=true；游戏停/目标paused。审查入口`docs/FINAL_REVIEW_SNAPSHOT.md`。仍是原型，不是完整升级UI。
