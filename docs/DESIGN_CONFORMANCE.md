# 原始设计对照矩阵（历史逐轮对照；2026-12-29 Waves 1–4 最新增量见文末；此前实机基线见 HANDOFF_20261227 与主文档）

> **本文件主体为逐轮历史对照（含已被后续决定推翻的中间口径），不是最新权威清单。** 2026-12-29 Waves 1–4 最新代码里程碑（仅 Core 测试 + Release 编译，未启动游戏）见文末最后追加节；此前最后实机基线 = 2026-12-21 第166轮/v1.32（2026-12-27 暂停交接），不是完整MOD。先读 [现行开发文档](../../开发文档/伊卡洛斯的炼金工房-开发文档.md) 与 [HANDOFF_20261227.md](../../开发文档/HANDOFF_20261227.md)；[HANDOFF_20261220.md](../../开发文档/HANDOFF_20261220.md) 是倒序历史。

## 1. 原始依据与优先级

1. 现行唯一开发文档：`开发文档/伊卡洛斯的炼金工房-开发文档.md`（合并取代旧v1.0/v1.1稿；§2已按源码/最终决定核对，§3是未实现目标）。
2. 初稿素材：`开发文档/炼金工房资料/整合设计_v1.1/*.csv`（设计初稿，普通节点等级/点数经济等已被v1.2原生科技模型与最终决定覆盖）。
3. 迁自/沿用的原始素材：`开发文档/伊卡洛斯装备与天赋树-开发方案与难度评估-v0.4.md`；仅作未实现效果/数值素材，不得覆盖现行文档的边界与技术模型。
4. 用户后续直接指示与最终决定（如原生219科技/真实天赋点物品、Dot拆分、开局2件、品质999科技、校准棱镜改研究消耗、凭证先B后A），以现行开发文档与HANDOFF为准。

**不要凭记忆重述设计。** 每轮对照时直接读上述文件相应条款。v1.1第15行明确作废过两类旧方向：把“机甲五槽”改写成“工坊五器”、把三系战斗树替换成纯炼金树；最终必须是玩家侧保留五槽与三系，炼金仅作为第四分支。

## 2. 不可漂移的硬约束

| 约束 | 原始依据 | 当前核对 |
|---|---|---|
| BepInEx5 + DSPCore 0.2.0；不用 CommonAPI/LDBTool 业务接口；不写`inc`/DSPQualitySystem | 用户任务 + v1.1 §0.3/§7 | 本MOD引用DSPCore/BepInEx/Harmony；物品Material且`inc=0`；未写DSPQualitySystem。**不把其他已安装MOD使用CommonAPI误判为本MOD依赖。** |
| 不兼容既有旧档、旧科技折算0；不实现`LegacyTechConverted`/旧收益迁移；仍须停用新档旧机甲206项 | v1.1 §5.6/§11 | Core无Legacy字段，折算常量0；**旧科技停用/隐藏/UnlockFunction拦截未实现**。调试时加载旧开发档只按未初始化默认State处理，绝不是“支持旧档迁移”。 |
| 玩家侧保留五槽装备、三系战斗天赋与玩家侧效果；外部只做敌方与击杀事实 | v1.1 §2.2/§11 | Core/Save有180变体、五槽键、156战斗普通+39关键与39星契等数据；**实际五槽效果/玩家侧Harmony未实现**。没有把玩家侧写回让给外部。 |
| 装备只加成战斗三系普通数值节点、已投≥1方可受益、单节点总共≤3；不能解锁关键或加成炼金 | v1.1 §4.4/§11 | Core `TalentState.EffectiveRank`实现；实机后端验证已投1+装备1→2、未投装备加成仍0。未接实际属性，不能称完整符合。 |
| 四分支统一在原版科技页「升级」标签：三系战斗树+炼金作为第四分支，不是Atelier独立页 | v1.1 §7.3/§11 | **未实现任何实际玩家升级UI**。只有持久化/Interop后端与219图标绑定。 |
| 星契同一分支行10/15/20累计3件；冠冕纯炼金，不消耗Boss掉落；关键不回点数 | v1.1 §5.2–§5.4 | Core `CombatTalentCatalog`/`TryUnlockCombatKey`规则与图标数据；**未接玩家背包的正式战斗密钥解锁UI/实机流程**。 |
| Boss三类掉落互斥专用：源质仅装备合成（基线传说每件1）、传说校准数据仅校准、轮转关键核心仅炼金特质；冠冕不耗Boss | v1.1 §6/§11 | Core掉落规则；后端实机入包三类；**未实现装备/炼金真实消费链，故互斥用途仅在数据/发放层，不是完整玩法强制。** |
| 普通/精英/Boss保底；黑雾AI/刷怪/计时不并入本MOD，外部只报击杀事实 | v1.1 §6.1 | Core规则+`loot.grant`后端；**没有真实事件源、订阅桥或原版Hook**。 |
| 新档稳定初始化；等级1→50每跨级+1、跨5倍数再+2共70；已知里程碑合计至少79，设计上限80仍缺1点来源 | v1.1 §5.5、来源CSV、v0.4 §6.1 | Core规则完成；自动初始化1点经真实落盘读回（第26轮）。XP具体曲线原始材料未给数值，**不编造**；真实升级/里程碑事件源未接。 |
| 校准输出固定变体可堆叠（上限10）；T1–T5/Legend工时、RNG状态持久化、缺料/无电/满输出不扣料可恢复 | v1.1 §4.2–§4.3 | 校准台子系统的实机证据最完整，见§3；装备/炼金其它入口仍不完整。 |

## 3. 逐领域符合度（第36轮末）

图例：✅有实现且实机证据；🟡后端/局部，不能称完整玩法；❌未实现；⚠️与定稿有偏差或待决策。

| 领域 | 定稿要求摘要 | 状态 | 已经真实验证 | 尚缺/偏差 |
|---|---|---|---|---|
| Seedream全量图标 | 用户要求优先Seedream5.5；全物品/科技主题图标 | ✅ | 73/73物品原画+41/41科技原画；最终嵌入104物品图、41主题图；238/238物品最终图、219/219绑定；v0.5.0实机截图 | 原始原画保留尺寸/透明限制已文档化；不是全量科技每节点独立原画（主题复用按设计选择，不应宣称659张原创）。 |
| 标签页压缩用户要求 | 从5物品页+1配方页压至1–2个自定义标签 | ✅ | 1个共享“炼金工房”Tab；238物品唯一格、15装配配方无格冲突；实机合成器截图 | 旧DSPCore自动首槽3与MechDawn raw页3配方共显，页面非独占；有意保留，后续如需彻底隔离要兼容方案。 |
| 基础内容/配方 | 五槽装备体系含大量物品；原始v1.1装备链35条（5组装+30校准） | 🟡⚠️ | 注册238目录物品+1校准台=239；15条装配+1条建造校准台；图标/中文名/描述、科技1001 | 仅15/35装备配方；校准不走30条RecipeProto而走自定义动态组件，属于**未经设计负责人批准的架构替代**，行为部分覆盖不能写成“35条完成”。全量炼金/特性素材目录也远未完整。 |
| 校准台 | 自定义建筑电路/校准RNG/定向/材料/输出与存档 | 🟡✅局部 | 真实克隆建筑、自定义组件、真实30格仓、电网耗电户、T1–T5/Legend实际工时、连续任务、缺/补源质、断电恢复、多方快照、整局磁盘存读、堆叠10、满仓保持/释放、TWK02选γ | **未走正常新档玩家建造UI/手搓入口**，试验实体由默认关闭harness生成；耗电数值为原型（工作500J/tick=30kW、待机80=4.8kW），未从最终数值表确认；无进度/状态UI；无自动物流验收；TWK02解锁的正式UI缺。 |
| 天赋状态/点数后端 | 四分支、两币、等级/里程碑发点、关键扣道具 | 🟡 | Core 460→483测试；`talent.allocate/unlock/level/milestone/reset`与`talent.combat.allocate/unlock`后端经true package扣件正负向自检；真磁盘AIC2初始化/点恢复 | **无实际UI**；真实等级XP/里程碑事件源/缺失1点值未实现；战斗三系分配/专精/重置未接后端/背包；TWK02实机解锁仅进程内临时解锁+恢复，不是玩家正常获取。 |
| 五槽装备 | 实际装备后改变战斗属性、玩家侧受控补丁、基线可逆 | 🟡⚠️ | 五槽键AIC2持久化、替换/卸下、真实磁盘跨进程恢复；Core gear仅给已投战斗普通、≤3；实机effective验证 | 无玩家装备UI/物品拥有校验/扣除；无属性聚合/写回Mecha、无伤害/护盾/装甲/推进补丁、无基线还原。**当前不产生任何实际战斗变化。** |
| 黑雾掉落后端 | 事件→我方决定三类保底/幂等/轮转→入包 | 🟡 | Core规则；`loot.grant`真实入真实玩家package；重复不重发；AIC2磁盘跨进程恢复loot轮转/接受/去重并拒绝重复；满包失败不提交有日志 | **无真实黑雾击杀来源/外部订阅桥/原版Hook**；由默认关闭harness或外部可信调用；无正常掉落入包后的消费链。r33测试档被声明不可信并清理，尚需全新干净档终验。 |
| 炼金工坊/自动调合/特性 | 自管库存、长期制造、全部特性/品质/融合、M类动态、助手删除后的替代 | ❌/🟡 | 仅Core早期Alchemy/TraitsAndQuality/Equipment/Loot规则小表（16特质）及483 tests | **无可玩炼金工坊建筑/交互/库存/自动方案/实际配方链/完整特性与数值表**；不能把Core规则数当作全量内容完成。 |
| 旧机甲科技替换 | 206旧机甲科技新档隐藏/不可研究/清UnlockFunctions，不碰非机甲；不折算 | ❌ | 无 | 高风险发布阻断项完全未做；需先核对目标版实际206清单，不能凭ID范围猜。 |
| 手册/验收 | 完整新档端到端、多人后置、发布说明边界 | ❌ | 单标签截图、校准台多项harness证据、若干AIC2跨进程后端证据 | 无正常新档完整通关验收、无多人；许多验证依赖调试harness修改内存后恢复，必须继续显式标注。 |

## 4. 当前验收口径（防止把“做过测试”写成“玩法可用”）

- **可展示：** 单标签实机截图；校准台原型闭环（但放置由调试接口，不是普通玩家入口）；图标注册；核心规则离线测试。
- **仅后端/尚不可称玩家可用：** 四分支天赋控制器及存储（无UI/事件源）、五槽装备（无实际属性写回/UI）、黑雾掉落（无真实击杀源与消费链）。
- **未开始/未完成：** 炼金工坊主系统与全量特性、旧机甲科技替换、属性聚合与Harmony补丁、完整新档验收、多人。
- **不要使用的表述：** “核心测试483通过所以核心完成”；“校准台通过所以装备系统可玩”；“后端真实入包所以掉落联调完成”；“天赋图标绑定所以升级页完成”；“旧测试档能被加载所以支持旧档”。

## 5. 已知测试环境风险

- 当前开发测试存档经过多轮发奖、回滚、装备Seed和初始化时序测试，`_saves-polluted-r33/`明确不可作为干净归属验收；部分旧备份玩家背包近满，导致真实入包失败。后续核心玩法验收应新建真正新档或恢复经验证无污染备份。
- 同一进程内AIC2内存往返不等于整局磁盘重载；必须分别写证据。第四/五槽等真实磁盘证据以对应轮次原始日志为准；后续代码若改格式需重跑受影响项。
- 正常启动偶发受其它插件既有告警/挂起影响；引用本MOD证据时看自己日志行与最终 `-final-pid...log`，不要用启动器`failed`归档否定或代替实际运行结果，也不要修/甩锅其它插件。
- 已声明失败/待修结论被后续验证推翻时，必须同时：保留原始失败记录、在结论文档写“更正”、更新本矩阵；不能只删除失败历史。


## 第37轮收尾记录（版本/诊断对齐，无玩法变更）
- 插件/csproj版本从0.6.0升为0.7.0；Runtime stage从过时`CALIBRATION-ALPHA`/“no power gate yet”改为`PROTOTYPE-ALPHA`，准确声明校准台已原型验证power/outage/T1–T5+Legend/AIC2/TWK02，并明确天赋/装备/掉落后端无正式UI、工坊/旧科技/实际属性未实现。
- README不再只是占位标题，加入状态边界、阅读顺序、工程结构、构建入口。
- 实机PID28472：`Loading [伊卡洛斯的炼金工房 0.7.0]`、Content238+1、recipes15+1、icons238/238、talent41/41+219绑定；`docs/runtime-v0.7-startup.log`。Build/Test483通过/0失败，0警告0错误；最终DLL SHA256 `B7415BD9A645542DDEA0CA482040CF059635EDE1E844ABEC1A3CAF0792F76BCC`（2,243,072 bytes）；归档`LogOutput-20261219_201725-final-pid28472.log`，游戏已停。
- 本轮未新增任何玩法、未关闭任何设计缺口；版本号只标记自0.6.0初版以来的原型实测进展，不表示可发布。


## 第38轮增量
- 天赋后端新增普通点重置（只返普通rank、专精清、关键不返还、重复0）并实机自检PASS；Core测试486/0。仍无UI确认/交互，不能称完整升级页。
- 本轮最终DLL哈希改为`1DD990BFDB934223A83F3FF85DC4A824D05EFEB40CBFBC7AD92CE39CCAE1E047`；Core哈希改为`E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`。


## 第39轮增量
- 三系战斗普通分配/关键凭证解锁后端新增并经火力第5行实机自检（共享点、缺凭证拒、真实背包扣1、重置保留关键）；Core486/0。仅后端，非完整三系UI/实际效果或全行专精验证。
- 本轮最终DLL SHA256 `BF194471F8F981D05276E89045355E54B3FE53D56665475784525A39A327F43F`；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`。


## 第40轮记录（扩展深链未通过，不计成果）
- 火力row10/15/20/25深链自检因测试背包凭证种子准备失败中止；仅Core离线规则/第39轮row5实机证据有效。当前DLL哈希`C1374D5AE7010101439212565F37234DCF7FF6586A310DAC617ABE1CF25AACF4`含默认关闭的扩展harness，待新档修种子清理并重跑。


## 第43轮增量（对第40–42轮未通过状态的更正）
- 火力树专精深链经真实凭证准备后实机PASS：普通24点、row5/10/15/20/25、星契同分支3件、专精设置、冠冕、关键不扣点、重置返24点且5关键保留；Core486/0。
- 第40–42轮失败属于自检准备/污染测试档而非产品规则失败，现已有PASS证据；但仅火力单分支，不代表三系全链/错误分支负向/UI/实际战斗效果通过。
- 本轮最终DLL SHA256 `6B208FEC20CBCA779240B816A4947C8942EDE0EF6BBBA2DA8523FEFA0EEFED87`；Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`。


## 第44轮增量
- 新增只读`talent.combat.status`并实机PASS：Fire已投24、五关键、专精0、点数56；AIC2内存往返/重置后80/两币边界正确。Core486/0。仍无正式UI/实际Mecha效果。最终DLL `E279A5749609FE5BCF14F6F51B2BE816D33386E7D2AB7F1E9E2478BBF4ADE718`。本轮最终归档仅前缀，完整实机自检证据需重出完整归档（如实记录，不把不完整归档称完整证据链）。


## 第45轮更正（补齐第44轮归档）
- 标准dev-loop重启PID39404并完整归档2.5MB`LogOutput-20261219_204603-final-pid39404.log`：`CODEC-ROUNDTRIP-PASS fireSpent=24 specialization=0 unlockedKeys=5`、整体PASS含`statusOk=True/afterStatusOk=True/deepResetOk=True`及RESTORED，自身错误0；哈希不变。上一轮短归档问题已用同版本重取证补全，不改产品代码、不关闭UI/实际效果等缺口。


## 第46轮增量
- 火力专精：row15/row20错误分支被拒且真实凭证未耗、重复row10被拒；正链+负向+重置+codec完整实机PASS（PID27796完整归档）。仅测试harness增强，无产品变更；最终DLL `064B81A563269284714C14F38379C6F24F736B6D54EF09D3A8CD9E5B7B04B8C8`，Core不变。


## 第47轮增量：第一个玩家可见可点击原型（仍非定稿统一升级页）
- 新增默认启用但初始隐藏的F9 Unity IMGUI浮层`PrototypeUpgradePanel`：只读共享点/三系spent·spec·keys/炼金rank·keys/gearBonus计数，提供Fire/Survival/Mobility r06.c0、TW04/TW05五个+1按钮与两步确认Reset。实机PID38284：真实F9显示、前景点击TW04→点1/rank0变点0/rank1；两步确认Reset→返还1点/rank0、道具不返；自身错误0，完整归档14.9MB。
- **升级页UI行状态仍为❌定稿/🟡原型**：入口不是v1.1要求的原版科技页「升级」标签，只是F9 IMGUI原型；窗口背景透出底层文字、仅英文基础样式，无完整节点图/图标/tooltip/关键解锁/三系专精选择；无实际属性效果。证据`docs/UPGRADE_UI_PROTOTYPE_v0.7.md`三张真实截图与日志。
- 最终DLL `1BFF8A3D25D795F95175D25338D2E94CC8DC24950EDEC874ACED6100302240C1`(2,261,504B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0、0警告0错误；Debug selftest全false；仅UI原型配置true。


## 第48轮增量（原型打磨，不是定稿升级页）
- IMGUI原型已修不透明深色背景/自带标题与动作结果反馈行；真实CUA点击Fire r06.c0使点数1→0、FIRE spent0→1并显示`ok=allocated`；Reset两步确认后返1点恢复1/0，自身错误0，完整归档。最终DLL `8AC1CC593D9AB113B38DCD96F0C694A08947D706DB897485A4A20F13BEB91926`。
- 仍非原版科技页升级标签，英文调试样式且无完整节点/图标/关键解锁/选择分支/实际Mecha效果；定稿UI偏差保持标红，不能因可点击就说升级页完成。


## 第49轮增量（原型关键按钮与负向反馈，非定稿UI）
- F9 IMGUI面板新增8个关键尝试按钮（7炼金+Fire CK-5）；真实点击TWK01与CK-fire-5-0均仅显示`error=missing_key_item`、库存/点/关键不变，自身错误0，完整归档。最终DLL `6A6A58E216F24773E3FF7DB3A12E3B0B700554EB9186B95A89BA597CA474C3D7`。
- 关键正向通过UI/全部关键按钮/清晰原因灰显/tooltip/图标/原生升级页仍未通过；原设计UI偏差保持标红。


## 第50轮 / 停止开发审查冻结
- F9原型新增只读`ResetPreviewText`：Fire留1普通rank时确认页显示应返+1点、0专精清、0关键保留、凭证不返。仅实机看到预览，**未点击确认**；最终保存档points0/火力普通已投1（未回滚），不是可发布干净档。
- 最终部署哈希`B7CC0D7B8F79216DE8ABA172C467A6DB1DAEB0C17D13E3C0FB2BBC9F90E1C28F`(2,264,064B)，Core `E239F8DC9427E408285A8D5E151C9751B84CBC4B13FFA1680367E7BA8DDDB399`；486/0、0警告0错误；游戏停、自动目标paused。
- **最终总体符合度不变**：完整炼金工坊、旧科技替换、实际属性/Harmony、正式统一升级页UI、正常流程/干净新档验收均未完成；审查总表见`FINAL_REVIEW_SNAPSHOT.md`。


## 2026-12-19 最新设计修正：v1.2 天赋原生科技化（覆盖前文冲突项）
- 用户最新指示：原v0.7“插件内部天赋点数/外部F9窗口加rank”属于最大设计偏移，暂停按旧方案继续。**现行权威规范为 [TALENT_TECH_REDESIGN_v1.2.md](TALENT_TECH_REDESIGN_v1.2.md)。**
- 现行方向：升级发放可消耗天赋点物品；每个天赋为原版科技页升级标签的原生科技节点；普通节点用低封顶、多级、非实验室手动研究科技（MechaLab，每级消耗1件）；关键节点为一次性原生科技并消耗对应凭证；装备/临时升级加成只影响有效等级并可突破科技基础上限（例MaxLevel5+装备2=7），绝不写回原生curLevel；新号段承载全部219节点并处理旧206科技隐藏替换。
- 前文F9原型、内部TalentPoints/NormalRanks主路径、装备有效等级夹到6等结论均已过时，仅保留作历史证据/已发现风险；其中“校准台/掉落/单标签/图标”等不受影响的真实证据仍有效。


### v1.2 第62轮开发状态
- 规范冻结见`TALENT_TECH_REDESIGN_v1.2.md`；旧F9/内部点数主路径已暂停并默认禁用。
- 原生注册Spike实机成功：`talent.point#9139`、`talent-tw04#9000`（Upgrade/non-lab/Level0/Max5/hash120/items9139/points30）；真实UI切换升级标签成功但TW04首屏未定位，手动研究消费闭环**未通过/未验证**。
- `TalentTechPolicy`越级规则Core493/0；最终哈希DLL `79AFEE4B342603961ECD50D42A994FBBAF14246D1E56495DD4B90AA20D7DCFF3`；Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`。
- 全量219映射、发点物品化、手动研究实机、旧科技隐藏、装备越级UI/效果均未完成；完整目标继续active。


### 第64–65轮补充（原生Spike仍未通过）
- 原生注册及升级标签导航有实机截图；TW04迁至`(9,33)`，但该坐标下可见性/手动机师研究消费→curLevel1尚未验证；旧档加载后段会重置过早注入物品，稳定发件测试已区分，旧档仍不适合验收。最终DLL `FA587EB3A6023A96C56E3D8B939CAFF2B977919E9A3991FE33A3A48A03E0C840`(2,272,256B)，Core不变，493/0。


### 第66轮 / Goal Round54更新
- 原生TW04已实机可见（升级标签卡片/图标），原生TechState完整max5/hash120与真实背包天赋点1共存；仅测试harness补建旧档缺项/临时注入，不代表正常新档发件。点击尚未证明手动研究入队/升级；正销品变0可能被加载规范化清掉。最终DLL `A34263468E230A3C4CE0E99F0A909F3182A19C456FF4DED70B936DC3F4A0344B`，Core不变，493/0。完整手动研究/发点物品化/全量映射/旧科技替换仍缺。


### 第67轮 / Goal Round55（v1.2首个实机核心闭环通过）
- 正常初始发1件真实`talent.point`；原版「升级」标签TW04可见→原生详情研究消耗1/120哈希→真实点击启动→`currentTech9000/queue[9000]/labPoints9139 570→0/hash101→120/curLevel0→1/inventory0`。证据ready/after截图+完整归档。
- 最终DLL `70477E92A620499E7A02DD7848E4072DE84F304AAA562B55D47A3C4F2FF4F077`(2,274,816B)，Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0。仅通过1级单节点，非5级/完整219节点/发点经济/旧科技替换/实际效果验收。


### 第68轮 / Goal Round56更新
- 显式LastExit重载验证AIC2新标记/原生curLevel1持久化、无重复初始发件通过。真实原版UI逐级手动完成TW04 1→2→3→4→5，各扣1真实点，共消耗初始1+Debug4=5件；但有限MaxLevel5到顶`unlocked=False`尚未进入原版完成分支，需要修复技术语义/参数，不能宣称五级完成验收。
- 最终DLL `CCFA1AA3394CC996B28B4739E2975F182C2B9A19D4BA4786F6FF1D54D5666C9B`，Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0；所有测试开关false，游戏停。测试档TW04=5级/unlockedFalse。


### 第69轮 / Goal Round57更新
- TW04多级科技1→5级、初始发件跨LastExit幂等、满级判定`curLevel>=maxLevel`与Harmony入队守卫实机通过：5级且背包4件Debug点时点击启动不入队/不扣；unlockedfalse为多级自增语义不伪改。最终DLL `A4BCBE677409D4BB16AD8B0BECACCDFA8EF3498E244000925B5A36A718F6532A`，Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`，493/0。仅TW04单节点封顶通过，非全量219/发点经济/关键/旧科技/装备越级。


### 第59轮更新（等级发点物品化后端，实机通过其边界）
- 初始1件已实证；新增受信任等级事件后端按1→5实发6、重复0、降级拒、5→50累计69（+初始1=70）真实背包/账本，495/0。真实游戏XP/等级事件源未接、满包pending未注入；不能称完整点数经济上线。最终DLL `1A1D32C03B6FF88936492A56AC79505A3AC645FDD2C94AADA9985DA604492304`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`。


### 第60轮更新：旧机甲科技替换从❌→🟡后端停用通过，UI/新档最终验收未过
- DataFinalFixes隐藏206旧升级科技并清空UnlockFunctions/UnlockValues，PostLoad实机确认stillPublished=0/stillWithUnlockFunctions=0、普通Tech1001仍published、Owned TW04仍published/hiddenfalse。最终DLL `9599D226371298DC971D031F722059DBFDCC5413CF7AE7C6E21D8ABD2CC18DEC`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`，495/0。
- **未通过**：原版升级标签界面截图未取到（仍停科技页/缩放）；旧试验档旧收益/解锁未清且不支持旧档；无新建角色无旧效果实机与页签截图。不能宣称旧科技替换UI/最终完成。


### 第63轮更新：旧科技替换从🟡→原版渲染通过（IsObsolete），仍非整包UI完成
- 发现仅IsHidden/Pubfalse产生206问号占位；加IsObsolete=true后原版按钮UnityEvent切page1，升级页只显示TW04且206旧节点消失，截图证据。DLL `C8C8BBCA19CE24EE28C029FF229797D2281D9BA10F09BB86942C055B01EC39B8`，495/0；诊断开关false游戏停。
- 真实物理鼠标未点通、仅1个占位节点非完整四分支树、新档无旧收益旧解锁/其它MOD隔离仍待验收；不得写旧科技替换全部完成。


### 第64轮：旧科技替换白名单化并原生渲染回归
- 仅显式206个原版旧机甲ID停用，34段白名单校验；最终DLL `4230FF63DC07C87A14A36BFE6C116C6C847E913EEEA23864EE3FE0F49626F1DF`、Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`、495/0；原版按钮事件渲染截图仅TW04，206旧/幽灵消失。诊断false游戏停。仅后端+原生页面渲染通过；物理鼠标、全量219/四分支、新档无旧收益仍欠。


### 第65轮：满包pending恢复未通过（不计成果）
- 满包真实发6→pending6库存0通过前半，但腾格后重试仍blocked6库存0，整体FAIL；finally账本恢复。不能宣称满包待领补发保证；最终DLL `2E0FB2FDA7EC15374968A6B96A1AE48AD10C7CB7A1F6B6AC7B7F69654BFD6811`，495/0，自检false，游戏停；旧测试档可能残留填充钢，继续污染。


### 第66轮更正：满包pending挂起/腾格补发通过
- 上轮失败因旧档本满、填充steel=0导致自检未腾格；修正记录真实容量填充10300/取回10300后，满包上报1→5交付0/pending6，腾格Retry交付6/inventory6/pass；finally恢复测试钢/点库存0、size120、itemLevel1/pending0。最终DLL `40739973DF1D530B0E030E5D88E0D34614C4C263FB9E02E8D2272E58BE98F21A`，Core不变，495/0，开关false游戏停。仅手动重试实机通过，自动60tick重试/跨盘pending/真实事件源未验。


### 第67轮：满包pending自动补发内存实机通过
- PID15648真实填充Steel1200后满包grant pending6库存0，腾格后未手动Retry；Update自动补发6耗时3ticks PASS；finally itemLevel1/pending0/库存0/steel0/size120恢复。最终DLL `AE99E0E631D4CE6BAB5A95504B036A919EADFA9513024CAD708FE781A6CBBF6C`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`，495/0，开关false，游戏停。仅内存自动补发，跨盘pending/真实升级源未验。


### 第68轮：跨盘pending FAIL
- Seed真实pending6/itemLevel5实机后正常down；新进程显式LastExit读回却pending0/itemLevel1/inventory1，VERIFY-FAIL，未补偿。跨盘pending/自动补发未通过，运行期自动补发仅内存通过。最终DLL `DE4F1E443331D3FB5FE47A9D679F3839EF36DE8D50027EA2B8BB930E7819EA82`，Core不变，495/0，开关false，游戏停。


### 第69轮：跨盘pending仍FAIL（测试造满包不稳定）
- 晚140s Seed后filledSteel4400但Grant delivered6/pending0 inventory1→7，pass=False；未Verify、强停不保存，基线LastExit保持。最终DLL `5CDF7B43B09FC20BB370E5BBFF6CD0EC22A4220E8431E50849851DAEA3FCD59A`，Core不变，495/0，开关false，游戏停。跨盘pending未通过，下一步可控失败注入/全新档。


### 第70轮：跨盘pending+Update自动补发PASS
- PID46268可控注入pending6/itemLevel5并down导出；新进程PID42740 LastExit读回pending6，临时+8格不手动Retry，Update15ticks自动交付6；VERIFY-PASS并清理itemLevel1/pending0/inventory1/size144。最终DLL `1531DBD29A67A79E51186BEBC83A4356EBA3CE1E545B64339333B3E41DA1573C`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，所有开关false游戏停。真实等级事件源/全量树/实际效果仍未完成。


### 第71轮：219天赋原生结构/渲染通过，效果/规则仍未完成
- 219原生升级科技全部注册并审计`owned219 normal173 key46 keyNeverCostsPointTrue costResolved219 prereqCount219 invalid0 id9000..9218`；TW04保原值；旧206继续隐藏。默认UI修正坐标到protoX≈0..35/Y≈-26..40，四分区原生树实际可见截图`docs/v1.2-talent-upgrade-native-all219-tree.png`（原版按钮UnityEvent，非物理鼠标）。最终DLL `3E998BAD42C263DC81479BE15B8ADC296A52CF945D2C4DDA016BDA6F4DF757D2`、Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`、495/0，全部诊断/自检false，游戏停。
- **仍非可玩完成**：未实现全部219实际效果/炼金写回/战斗写回/装备+3夹取实战；关键仅PreTech解锁级1而未强制rank门槛/分支专精；未逐个实机点通219手动研究/凭证消费/零天赋点；UI文本/布局需最终打磨，真实XP源未接。


### 第72轮：研究门槛Core规则/Harmony只读判定，真实拦截与UI仍未验
- `NativeTalentGate`+`NativeTalentGatePatch`按行已投入普通等级、15专精分支锁、炼金关键精确阈值；505/0 Core断言通过。PID22964实机只读allowed20/blocked199，mutatedState=false；原生CanEnqueue基线因自身条件false，不能证明补丁真实拒绝/放行路径，UI原因/实际凭证与效果仍未验。最终DLL `76EA036285E457FE8E705F627F6733EED09000713EEF55EF9EFB90411950B5FE`，Core `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；开关false游戏停。


### 第73轮：门槛Harmony显式挂载+差分实机PASS；旧迭代档补缺Owned TechState
- 修复`PatchAll`静默未挂：显式Patch并断言两目标各2/2前缀。新增仅缺状态修复（旧迭代档首次added219初值，无赠礼/解锁）。实测差分：row1 gate放行原生true；TWK02/row16清PreTech后绕过gate=true→gate生效false，计数calls3/rejected2/bypass2；恢复数组，不改科技/队列/物品。Core505/0。
- 最终DLL `3C5DFA7B8D237B3A5AB335638AB43C8BB90F46D5C5CC0926DF07BAA397CC1641`、Core `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；全Debug false游戏停；归档`LogOutput-20261220_101314-final-pid40440.log`。仍未实点实际研究消费/效果/UI灰显原因；最终新档验收待做。


### 第74轮：普通天赋真实手动研究每级1件PASS；旧迭代档TechState持久缺口
- PID5360稳定后真实EnqueueTech9001，MechaLab消耗labPoints210→0，curLevel0→1，背包loaded10→done9净耗1件；恢复cur0/queue空/current0/库存1/size144 PASS。Core505/0；最终DLL `19A3A39E9587B1E86222CA417FC259B8E380B81C239850383C7AAAE8AA6DC3BB`，Core `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；全Debug false游戏停。
- 旧迭代档每次NativeTalentStateRepair added219：补的新原生状态未持久/被重建；关键凭证实点击、UI、效果、真新档仍缺。


### 第75轮：发现PreTech链过严可达性缺陷（未修复，不计通过）
- 真实curLevel1/unlockedFalse与原生TechUnlocked仅unlocked true冲突：原生PreTech当前要求父普通满级5，可能使后期节点超出70点不可达。需Owned普通TechUnlocked前缀(cur>=1最低解锁)或去PreTech仅gate，并做真实逐级可达性验证。本轮未改构建，状态同第74轮，全Debug false游戏停；不能宣称完整树可玩。


### 第76轮：首级前置修复实际生效（row2原生放行）
- 显式TechUnlocked前缀1/1，仅Owned普通cur>=1最低解锁/max仍需满级。真实原生研究row1至cur1、摘队列后：TechUnlocked(row1,false)=True、row2 gate spent1/need1 nativeIgnore=True；恢复后False。每级真扣1沿用前干净样本；本跑跨入二级缓冲3570强制停不保存，全Debug false。最终DLL `2DA4D5839D083E2175E08CCF3BE97EB55723197546BE8A2C6D8822868B50E81E`，Core `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；505/0。完整可达树/关键凭证/UI/效果未验。


### 第77轮：关键凭证研究扣1/天赋点0实机PASS；有效解锁修复
- TWK02#9218真实Enqueue/原版研究：voucher校准棱镜1→0、talent2→2、cur1/max1、lab0；诊断临时TW04cur2/TW051及凭证注入，后全恢复。发现raw unlockedFalse，扩展TechUnlockedPrefix关键cur>=max有效True并复验。最终DLL `8C6B4F0AEE17066D0F52B636FB5D2E912F7BEA23058D66F4926ADB14E2307A99`、Core`F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；505/0 全Debug false游戏停。单关键样本通过，余关键/正常凭证来源/分支锁跨盘/效果/UI未完成。


### 第78轮：原生等级→AlchemyTalentRanks→QualityEngine只读桥接PASS
- 新Core FromNativeProgress+插件ReadNativeAlchemyRanks读取真实TechState；TW05临时0/1/2→输出56/58/60（每级+2），restoredCur0，writesToWorkshop=false。Core506/0；最终DLL `40845CCC940F298015C499346E2467F4D847F220726A4578816C2336D40F62F4`，Core `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；全Debug false游戏停。通过的是公式桥接只读自检；实际工坊合成物品品质/产出及其余218节点/战斗实战仍未写回。


### 第79轮：NativeTalentSnapshot正式缓存服务PASS，生产仍无消费者
- 新服务签名变化才replace Alchemy/revision++；PID46600 REV1→2→3→4、品质56→58→60、restored0 PASS。最终DLL `B904FC66DD8E328C3300EE3D8D04403905E81B103EFB90D97E28C645FEED614A`，Core `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；506/0全Debug false游戏停。只读服务已有自检/Interop消费者，实际工坊合成/物品生成/战斗写回未接；Refresh每帧构签性能待优化。


### 第80轮：TWK02定向校准已由原生快照真实生产消费PASS
- `CalibrationStation.cs`与`SelectCalibrationTemplate`移除生产对旧unlockedKeys依赖，读AtelierNativeTalentSnapshot.Alchemy.TWK02；实机临时原生TWK02完成后gamma选中，真实供电T1–T5全PASS：1140 workCalls、5 outputs全template2、wrong0、MK/rarity随机；恢复后TWK02=0/随机。最终DLL `9DC255F75F56D7234E1CDFD4753E52AC62E1B87C5B5B79A40F03102CF615CEC9`，Core `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；506/0全Debug false归档2,010,670B。测试夹具Debug临时，旧TalentBackendSelfTest方向段待迁移；实际工坊、其他关键/战斗写回、XP等仍缺。


### 第81轮：快照刷新性能/时效优化回归PASS
- 修改Update每30tick刷新，并Host选择/CalibrationStation产出前同步Refresh；PID39836真实T1–T5定向全PASS（5 outputs全tpl2、wrong0、1140 workcalls），恢复后原生TWK02False/template-1。最终DLL `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`，Core `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；506/0全Debug false归档2,277,623B。仅维护回归；其余大型未完成项不变。


### 第82轮：TW03/TW04纯规则补齐，未接真实工坊
- Core WorkshopTalentPolicy实现TW03堆叠+8/rank、TW04自动进度/阈值多产扣10/手动不改；6条新断言，Core512/0。TW01/TW02因MinTimePct/MinPowerPct具体值未定稿可查未固化。仅构建部署与测试，未启动实机；DLL `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`未变，Core `7E9434DD23AACA759318DC691737A474BBEDBE4A3F46C9B126812484E28DA3A3`待下次实机加载；全Debug false游戏停。真实工坊库存/auto loop/per-building持久与产出上限未接，不宣称实际效果/完整目标完成。


### 第83轮：TW01/TW02参数化纯策略与Core正常加载PASS（未生产集成）
- 新AutoCycleTicks/AutoPower按显式传入下限百分比减少4%/5%后floor；定稿缺具体下限值不猜。4新断言→Core516/0，0警告0错误。PID1896全Debug false实机新Core加载：自身Error0、前缀2/2+2/2+1/1、快照REV1。最终DLL `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`，Core67,072B `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；正常down归档1,015,893B。仅纯策略与加载回归；真实炼金工坊/自动循环/每建筑持久/产出及战斗实战等仍未完成。


### 第84轮：原生TW01–TW05→正式快照→Core规则链实机PASS（纯计算）
- PID24840临时原生ranks3/2/1/2/1→快照REV2→TW01 ticks88(minPct50例)、TW02 power90(minPct40例)、TW03 stack72、TW04 rem1/extra1、TW05 quality58；REV3恢复0/库存未动，actualWorkshop=false。最终DLL `5847A80994A2DCBFF856739182EEAAD969F0D96AA68E4F274A18C9620FCD3143`，Core `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；516/0全Debug false归档4,415,391B。仅真实等级到规则计算，未实际工坊循环/库存/发物/品质写回。


### 第85轮更正：原生TechState在LastExit中持久，不是缺陷
- PID30984 `PersistVerify`显式LastExit导入PID24840正常保存档：IMPORT-DONE/RELOAD后无第二次NativeTalentStateRepair added，证明219初值已随原生档持久。默认dev-loop读旧autosave才补；旧v0.4档不支持不变。无源码改动，最终DLL `5847A80994A2DCBFF856739182EEAAD969F0D96AA68E4F274A18C9620FCD3143`/Core `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`，516/0；全Debug false，ownError0，正常down归档1,505,050B。仍需真新档全链最终验收；不再将持久性列为缺陷。


### 第86轮：全24炼金输入字段原生映射验证PASS（无生产新增）
- PID44600临时全部17普通不同等级+7关键→快照→AlchemyTalentRanks24/24字段正确、mismatch0，恢复all0/库存未动；actualWorkshopfalse。最终DLL `6F906D540DA3E9985AAA463AF63E9793D88391AC6AE996A79DDDCDF73A5F4A03`，Core `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；516/0全Debug false归档4,703,046B。仅输入映射，不影响其余未完成：实际工坊/TS/TA/关键技能/战斗/掉落等。


### 第87轮：TW04事务式纯规则与Core加载PASS，未接实际工坊
- ApplyBatchCompletionTransactional先成功发1件再扣10，仓满保留待发进度、部分发放不重复；4新断言Core520/0、0警告0错误。PID48548全Debug false正常加载新Core自身Error0/SnapshotREV1，down归档1,058,012B。Core `C37D20E146224E48A974BCAB407CC646453B5B6C95DCBFA553F471181295E1BC`，DLL `6F906D540DA3E9985AAA463AF63E9793D88391AC6AE996A79DDDCDF73A5F4A03`未变；无真实工坊/产物仓集成。


### 第88轮：TW04每建筑状态容器纯Core就绪，无集成
- WorkshopBatchProgressState持有独立Progress/事务完成/手动不变/ExportedProgress；2新断言→Core522/0、0警告0错误。仅Core部署，未启动实机，DLL未变；Core68,096B `126CFB24EEBADB86A68EDF4DBEFBE44B27FB65F79E3ABA6ABCE15F0E86D9A58E`。未挂建筑/AIC2/Storage实际调用，不宣称TW04实际生效。


### 第89轮：旧TalentBackendSelfTest迁移方向段实机PASS（兼容清理）
- 旧自检在旧钱包断言后临时原生TWK02 completed/Refresh选择gamma成功，再恢复；PID34044全PASS，RESTORED库存/钱包0/template-1；快照REV1临时1→REV2恢复0→REV3基线0。旧backend仍非v1.2主路线。最终DLL `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`、Core `126CFB24EEBADB86A68EDF4DBEFBE44B27FB65F79E3ABA6ABCE15F0E86D9A58E`；522/0全Debug false归档4,686,867B。无新玩法完成项，其余工坊/战斗/XP等仍缺。


### 第91轮：原生等级＋装备有效等级纯Core聚合完成，未实机写回
- NativeTalentEffectiveRanks按v1.2：仅已研究战斗普通有效，base clamp Max + gear clamp0..3，允许超Max（5+3=8）；未研究/炼金/关键不吃装备。4组断言→Core526/0、0警告0错误。Core `D3AB7F4E452F2031387C4A74D5ED489E0E4F261F42887D46746AFA7B3BF625A8`已部署未实机；DLL `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`未变，全Debug false游戏停。实际战斗属性/Mecha写回仍未完成。


### 第92轮：五槽装备＋原生基础→有效等级表纯Core聚合
- 新ForCombatNode/BuildCombatNormalTable；真实GearCatalog五槽loadout汇总测试，只允许战斗普通，未研究0/gear≤3/空装恢复base，TW04抛异常。3新测试→529/0、0警告0错误。仅Core部署未实机未写Mecha；Core69,120B `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`，DLL `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`；全Debug false游戏停。实际属性公式/写回仍缺。


### 第93轮：156战斗普通有效等级表接入正式快照（空装实机加载）
- Snapshot纳入五槽loadout签名+GearCatalog→BuildCombatNormalTable；PID12088普通实机REV1 combatNormalEffectiveBuilt156/gearNodes0/loadout空/ownError0。Interop扩展查询战斗普通有效等级/关键二进制。未实机装备变更缓存，未写Mecha/实际战斗属性。最终DLL `22C44C0406CA9ED4B278236E40E1A651DA9704EF90D85E1530EFB63B449FCA4C`，Core `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；529/0全Debug false归档4,903,467B。


### 第94轮：真实装备→快照有效等级实机PASS（只读）
- PID16720真实GearCatalog变体透镜MK1优良tpl0临时装内存loadout：原生base1→REV2 gearNodes2/effective r06.c0=2(rawGear1)；卸装有效1；恢复cur0/空装REV4。首探r01无加成失败并已修为r06.c0/测试要求rawGear>0。最终DLL `9FCE8C7F8451F506E7151BFF5E6D0FD7465F67930A94868F6883B2550A63EFB8`，Core `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；529/0全Debug false归档10,042,864B。只读有效等级缓存，不写基础/Mecha/实战，无物品变更。


### 第95轮：装备/查询即时刷新快照，普通加载验证
- SyncGearBonuses成功写入后立即Refresh；Describe/Combat查询前Refresh，消除装备最多30tick旧有效等级。未通过Host EquipGear真实操作装备，装备数值证据仍第94轮。PID33152普通Debug全false加载Error0/REV1 combat156 gear0/loadout空归档384,086B。最终DLL `19CA8294BA4698310EF884B71E6E662328A72A16A5A8ECDBA9B19424CB8AE24E`，Core `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；529/0。只读缓存/接口时效，无Mecha写入/实战。


### 第96轮：真实Host换装/卸装即时刷新快照实机PASS
- PID27836 Host.EquipGear真实变体→REV3 gearNodes2/effective r06.c0=2；Host.UnequipGear→REV4 gear0/effective1；无手动Refresh，恢复旧gearBonuses0/空装/cur0。只读有效等级，无战斗写回/实战。最终DLL `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`，Core `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；529/0全Debug false归档3,954,558B。


### 第97轮：TW04每建筑进度Ledger纯Core就绪，无建筑/AIC2集成
- WorkshopBatchLedger独立Key/自动事务/手动/导出重建/Remove与拒绝空白key；2测试→Core531/0、0警告0错误（补泛型using）。仅Core部署未实机；DLL `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`未变，Core70,144B `E0971280ACC9C71CB4E9419633833A84E75901DF657C6204FCDF10C6251C99C4`；全Debug false游戏停。非实际TW04生产/磁盘持久。


### 第98轮：新Core普通实机加载确认，无新功能
- PID43184全Debug false：ownError0、显式前缀2/2+2/2+1/1、SnapshotREV1 alchemy+combat156/gear0空装；正常down归档327,188B。仅补加载确认；Ledger未接建筑/AIC2、Mecha未写；哈希仍DLL `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`/Core `E0971280ACC9C71CB4E9419633833A84E75901DF657C6204FCDF10C6251C99C4`，531/0。


### 第100轮：12战斗共通普通纯Core百分比修正，未接Mecha
- NativeCombatModifiers取有效等级表输出伤害/能耗/射速/射程/HP/盾容/充能/减伤/步行/飞行/曲速/移动能耗12项；3新测试总计534/0、0警告0错误。未实机、未写Mecha/实际战斗；Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`已部署，DLL `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`未变，全Debug false游戏停。仍缺多数普通/关键公式与实际写回。


### 第101轮：12项战斗修正缓存入快照（空基线实机）
- Snapshot Refresh构建CombatNormalEffective后计算CombatModifiers并日志12项。PID7180普通Debug全false：ownError0/REV1 combat156 gear0/loadout空，12项全0；非零值仅Core534/0测试。未写Mecha/实际战斗。DLL `39914DD85534799F4C55A7DB42A3322A232BB7404FD78629335B30E283FB8EA8`，Core `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；全Debug false归档327,522B。


### 第102轮：非零原生等级→快照CombatModifiers实机PASS，未写Mecha
- PID26796临时原生fire.r01=2/survival.r02=3/mobility.r04=4→REV2伤害8%/盾容18%/移动能耗-20%、其余0；PASS mechaMutationfalse/inventoryMutationfalse；REV3恢复全0。最终DLL `A7AE20F29B1E282FF410AD5D7D8C027DC563DC757FADA4814EEB3870716BB686`，Core `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；534/0全Debug false归档8,796,498B。仅缓存验证，无实际战斗属性/Mecha写回。


### 第106轮：TW04进度AIC2尾字典与内存codec回环PASS，未跨盘/建筑集成
- PluginSaveState.workshopBatchProgress尾追加；Export/Import向后兼容旧EOF空默认。PID48572内存codec bytes123回读1=2/2=9，重建Ledger后1002 rank1发1余0/1001=2，inMemoryCodecOnly仅内存。最终DLL `23E0D8BC62AE8F5995AC33FF85549FC3C2F5F53B2DE6165F508A893A3DFB5A70`，Core `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；534/0全Debug false归档6,173,462B。真实建筑仍无持有/调用，跨盘非空字典未测。


### 第107轮：非空每建筑进度AIC2跨盘往返PASS，无真实建筑
- PID37204 Seed字典1001=2/1002=9正常down；PID17268显式LastExit回读正确，FromSnapshot自动1002+rank1发1余0/1001不变，PASS realBuildingfalse，清空后down存干净基线。仅进度字典持久/计算验证，无真实工坊调用/Storage发物。最终DLL `89F869F01ACCD5AEDA8359594672C82C14C0FFFC1029FB21825394A0B4FF7C84`，Core `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；534/0全Debug false归档5,964,105B。


### 第138轮：第220个「炼金品质上限·999」独立原生科技（注册/快照/守卫自检实机；真实工坊与冠冕门控未接）
- 对照用户最终决定A：新增独立第220个原生科技 `talent-quality-cap-999`，首选/运行时ID 9219；原生升级页 page1、`IsLabTech=false`、MaxLevel=1、无PreTech、`Published=true`、`IsHiddenTech=false`；过渡期成本 `CostItem("talent.point",30)`/`HashNeeded=120`（最终前置与材料表未定稿，属透明偏移）；不新增物品/图标，图标复用 `tech_alch_quality.png`；`Specs` 219 与 9000..9218 不变。
- 同步项：`AllRuntimeResolved`=219+9219；`IsOwnedTechId` 纳入 XP 排除与研究满级守卫（`NativeTalentGatePatch` 仍只拦219天赋）；`AtelierSaveCompatibility` 220状态、完整219缺9219→`EnsureQualityCapZeroState` 仅补建零进度（cur0/max1/unlockedfalse/hash0，无物品/点数/XP）、缺任一219状态→不补建并 INCOMPATIBLE；旧206白名单审计新增9219字段（不在白名单）；`AtelierNativeTalentSnapshot.QualityCap` 100/999 与 `QualityCap999Unlocked` 随原生TechState刷新并进入签名/REV；Interop `talent.native.snapshot QUALITY_CAP_999` 只读；桥接/自检 `QualityRequest.QualityCap` 改读快照上限。
- 证据（分层）：Core 547/0（新增策略/钳制/门控放行+空盘面材料180探针100/180）、Release 0警告0错误；实机 PID45184（自检）`Applied Data proto 9219 ... TechProto index 535`、`qualityCap999Tech=#9219;qualityCapOk=True;invalid=0`、`[QualityCap999Test] PASS ... cap=100→999;probeQOut=100→180;xpExcluded=True;...`、RESTORED cur0/1 cap100；PID40560 PASS 追加 `backfillOnlyComplete219=True;incomplete219RefusedNoBackfill=True` 并出现 `QUALITY-CAP-220-BACKFILL` 与 `INCOMPATIBLE missingOwnedNativeStates=1/219`；PID30116 正常配置 `COMPATIBLE ownedNativeStates=220/220`、`qualityCap999=0;qualityCap=100`、无自检/补建日志（仅加载期瞬态 INCOMPATIBLE 警告1条）。全Debug/UI false游戏停；最终DLL `D03314DD04FCDAF766532C43B548F0DBAACA9A20DF1A6C570EEEACEB3C55BA3C`（Release=部署），Core `61F550A2EF4542BE9F7AE0D070F3E02035506A87AD3D0AA009A4CEF94EC0A4E2`。专项 `QUALITY_CAP_999_TECH_v1.4.md`，摘录 `runtime-quality-cap-999-selftest-v1.4.log`/`runtime-quality-cap-999-normal-v1.4.log`。
- 未完成边界：原生UI手键研究9219/节点显示截图未验（IcarusII sidecar 本轮 `runtime.json` EPERM 未起）；真实 TESTMD 加载由原生加载补齐9219（无我们的BACKFILL日志），守卫仅自检内存实删状态验证；新档 SetForNewGame 220状态初始化未单独实测；真实炼金工坊产物品质上限与冠冕配方门控仍未接入（工坊主体/B凭证配方未实现），不得宣称999上限已在真实产物生效。


### 第139轮：校准棱镜研究解锁与真实稀有变体消耗（B过渡1/28；原生UI/工坊未接）
- 对照用户最终澄清“不建曾产出稀有变体持久标记，改为研究科技在研发成本中实际消耗真实稀有变体，完成后才解锁配方”：注册独立原生科技 `tech-alch-prism-research`（ID 9220，page1/max1/无前置/`LabTech=false`）；过渡成本 `gear.photon_lance.mk1.rare.tpl0`（MK-I稀有·光子长矛模板α，真实Rare变体）`ItemPoints=30/HashNeeded=120` → `120*30/3600=1` 件真实物品；`VoucherTransitionCatalog` 棱镜条目绑定 `UnlockTechStableKey`/`ResearchCostItemStableKey`；未建任何持久稀有旗标，仅有原生 TechState。
- 过渡配方（B阶段第1/28条）：`voucher-b.alch.twk02`「校准棱镜（过渡）」处理器1303×2+金刚石1112×2+钛合金1107×4→`key.alch.calibration_prism`×1，480ticks，手搓/制造台，GridIndex r8c1=3801；布局表16→17格；`RecipeRegistration` 注册时 `.UnlockByTech("tech-alch-prism-research")`，科技 `.UnlockRecipe(...)`，`TechProto.UnlockRecipes=[#9091]`（非1001解锁表）；Core 新增策略类与3条测试。
- 原生缺陷受控处理：反编译证实 `Level=0/MaxLevel=1` 科技首次 0→1 在 `AddTechHash` 中不置 unlocked、不调用 `UnlockRecipes`、不出队；`SyncPrismResearchCompletion` 在 9220 `curLevel>=maxLevel` 时调用 native `UnlockRecipe(9091)` 并移除当前队列项（防第二件稀有变体被继续消耗）。仅在 Update 存档兼容时执行，无新 Harmony 补丁、无持久标记。
- 守卫/快照/XP：`AtelierSaveCompatibility` 221原生状态（219+9219+9220），完整219档缺独立科技时分别补建零进度（缺任一219状态保持 INCOMPATIBLE 不补建）；`IsOwnedTechId` 含9220（研究XP排除+满级入队Cap守卫）；快照 `PrismResearchCompleted`/`PRISM:` 签名及 `prismResearch=0|1` 日志；Interop `talent.native.snapshot PRISM_RESEARCH`。
- 证据：Core 550/0、Release 0警告0错误；PID21352 实机自检 `PASS observedCurLevel=1;observedMaxLevel=1;observedUnlocked=False;variantLoaded=1→0;variantConsumed=1;expectedConsumed=1;labVariantAtDone=0;recipeLockedBefore=true;recipeUnlockedAtCompletion=True;recipeLockedAfterRestore=True;persistentRareMarker=none;restoredTechCur=0;restoredVariantInv=0;restoredSize=144/144;restoredCurrent=0;nativeManualRoute=true`，`[PrismResearch] EFFECTIVE-COMPLETION techId=#9220 cur=1/1; unlockedRecipe=#9091; dequeueCompletedEntry=True`，`[TalentTechSpike] prismResearchTech=#9220;prismRecipe=#9091;prismResearchOk=True;independentTechs=2;invalid=0`，`[RecipeTabs] oursChecked=17/17;pageRecipeCount=17;pageDuplicates=0;allRecipeDuplicates=0`；PID26356 正常配置 `COMPATIBLE ownedNativeStates=221/221`、`qualityCap999=0;qualityCap=100;prismResearch=0`、无自检日志、仅加载期瞬态警告1条；全Debug/UI false、游戏停；最终DLL `2BE81BE11AA186EC0C5C04E31F7B99297BAD8DEAEE8C2A923A4C7CD92D8BE955`（2,403,328B，Release=部署），Core `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868`（81,408B）。证据 `PRISM_RESEARCH_GATE_v1.5.md`、`runtime-prism-research-selftest-v1.5.log`、`runtime-prism-research-normal-v1.5.log`。
- 未完成/偏差：仅1/28条B配方注册（其余27含9冠冕999上限科技门控、融相秘典固定精英雾核、星契等未注册，不宣称B完成）；未做原生UI手键研究9220/原生制造台试做棱镜/截图（自检用真实原生 EnqueueTech+MechaLab 路线）；具体变体/稀有度范围/数量与配方耗量8秒为过渡草表值待定稿；9220零进度补建分支未单独memory自检（9219分支上轮已测，代码对称）；真实工坊产物消费未接。


### 第140轮：B阶段28条凭证过渡配方全部注册（原生UI制造/正常获取闭环未验）
- 对照用户“先B后A”路线与 VOUCHER_B_FIRST_DEVIATION_PLAN_v1.3：`RecipeRegistration.RegisterVoucherRecipes` 将 `VoucherTransitionCatalog.All` 28条全部注册为原生 `ERecipeType.Assemble`（Handcraft+Productive），输入/输出/秒数按§7草表，名称/说明由真实物品名与catalog自动生成并带「（过渡）」与“数值非定稿”，无新物品/图标/持久标记；布局44格（15装备+校准台+28凭证；棱镜保持r8c1=3801，27条其余凭证占r1c1..r3c4）；`VoucherCellIndex` 唯一映射、`ValidateLayout` 44格1..8×1..14唯一。
- 门控/解锁归属：18条→科技1001（3启明+9星契+调律/星结/余槽/四相/自驱+融相秘典）；9冠冕→科技9219（`UnlockByTech("talent-quality-cap-999")`，由 `SyncIndependentTechCompletions` 在9219 cur>=max时调原生 `UnlockRecipe` 解锁9条并出队，未完成时 `RecipeUnlocked=false`）；1棱镜→科技9220；融相秘典保留真实本地输入 `carrier.elite.echo×1+carrier.elite.crystal×1`（处理器2+钛合金6，10秒）。注册期断言稳定键/门控只落在合法条目、秘典真实精英核输入保留。
- 审计/自检：新增 `DescribeVoucherRuntime`（用首选ID 1001/9219/9220 查找，避免与更晚的 ResolveRuntime 顺序耦合）检查28条 GridIndex/输入输出/时间/解锁归属与 9219=9、9220=1；`AuditFinalRecipeTabs` 扩到44格；新增默认false `Debug.VoucherBRegistrationSelfTest`（检查 schema/44格唯一/18-9-1路由/秘典真实精英核/冠冕锁定→完成解锁→恢复回锁/棱镜保持锁定）。
- 证据：PID24336 自检 `Voucher recipes at PostLoad: voucherRecipes=28/28;unlockTech1001=18;unlockTech9219=9;unlockTech9220=1;invalid=0`；`RecipeTabs tabSlot=3;oursChecked=44/44;pageRecipeCount=44;pageDuplicates=0;allRecipeDuplicates=0`；`[VoucherBRegistrationTest] PASS schemaOk=28/28;gridUniqueInTab=28;unlock1001=18(expect18);unlock9219=9(expect9);unlock9220=1(expect1);crownGateCount=9;prismGateCount=1;codexEliteRealInputs=1;crownLockedBefore=True;crownLockedWhenIncomplete=True;crownUnlockedAfterTechComplete=True;prismStaysLocked=True;crownsRestoredToOriginal=True;prismRestored=True;restoredCapCur=0/1;nativeSyncUsed=true;problems=0;inventoryMutation=false;persistentRareMarker=none`。PID22904 正常配置同28/28、44/44，`COMPATIBLE 221/221`，快照REV1 `qualityCap999=0;qualityCap=100;prismResearch=0`，无自检日志、仅加载期瞬态警告1条、模块Error/Exception0。全Debug/UI false游戏停；最终DLL `634277C3C9EC2BCFF36C146147E58522DDB06B17A9702816BE3288809249E927`（2,415,616B，Release=部署），Core `F78C10137FAAE6AE5CA3D41BA24CFE0BB772529623E29E47F037DF0FD2FAF868`（81,408B）。Core 550/0、0警告0错误。证据 `VOUCHER_B_REGISTRATION_v1.6.md`、`runtime-voucher-b-selftest-v1.6.log`、`runtime-voucher-b-normal-v1.6.log`。
- 未完成/偏差边界：B阶段28条仅配方/解锁/网格层实机自检通过；未在原生合成器/制造台/手搓UI用物理点击真实制作任何凭证（未验原版制造台接受这些配方的完整供料→产物入包流程），无截图；玩家自然获取精英/Boss/装备变体的掉落到包事件源仍未接，不得称正常可玩获取闭环；B耗量/秒数与棱镜稀有变体均为草表过渡值待定稿；A阶段炼金工房凭证配方未做；44格当前全本MOD，后续若同页有他MOD raw 3xxx需重审；9219真实原生研究扣料本轮未重测。


### 第141轮：炼金工坊核心切片（Core自管库存/确定性手动调合引擎 + AIC2后端；无建筑/UI/配方目录/自动）
- 对照定稿§3.1目标约束：实现了核心规则层与插件后端，不把其当作可玩工坊。Core 新增 `AlchemyWorkshop.cs`：`AlchemyStack`（物品+品质+规范特性集；未知特性拒绝）、`AlchemyInventory`（同身份仅单堆叠合并、超cap余量返回不拆重复堆、精确消费、CanAdd、快照/替换）、`AlchemyWorkshopEngine.Execute`（盘面放置/旋转/镜像/仅清重叠；显式PlanOps TK01/TK02需原生天赋解锁否则 `TK01_locked/TK02_locked`；仅至少放置1片的材料贡献品质/特性并消耗，未放置不贡献不扣；特性并集+SelectedTraits/TraitPriority确定性选择，互异上限3（TAK01>0→4）、融合深度1（TAK02>0→2），截断标记；`QualityEngine` 参数：MaterialPortion(quality,placedCount)、Board分析、Talents、FinalTraits、FusionCount、CatalystActive/TableBonus透传、暗雾素材（carrier.elite./carrier.boss.）判定、QualityCap；产物数量=1+ExtraOutputTotal、品质=QOut、堆叠上限=ManagedBufferStackCap(BaseStackCap,TW03)；trial副本事务，失败（含 insufficient_inventory/output_storage_full）库存不变）。
- 插件：`PluginSaveState.workshopStacks`（`[CoreSaveField("workshop-stacks")]`）在 `PluginStateCodec.Export` 的 `talentExperience` 后追加尾部（ItemId/Count/Quality/特性数/特性），Import 遇旧档 EOF 时为空、Reset 清空；`AtelierWorkshopHost`：`ExecuteManual` 先 `AtelierNativeTalentSnapshot.Refresh(GameMain.history)`，Talents 为空取快照 `Alchemy`，QualityCap 强制取快照 `QualityCap`，仅成功时写回 state；`InventoryStatus` + Interop `workshop.inventory.status` 只读；新增默认false `Debug.WorkshopCoreSelfTest`。
- 证据：Core 565/0（+15工坊库存/引擎/上限/锁定断言）、Release 0警告0错误；实机 PID38320（自检）`[WorkshopCoreTest] PASS quality=90/expected90;outputCount=1;extra=0;traits=[mist_crystal,mist_echo];tw05Base=0;tw05Quality=92;tw03Cap18=18;craft2Merge=True;failAtomic=True;codecRoundtrip=True;batchUntouched=True;manualOnly=true;actualWorkshopBuilding=false;nativeSnapshotTalents=true;restoredStacks=0;restoredTw05Cur=0;restoredTw03Cur=0`，快照 REV1→2(TW05=1)→3(TW03=1)→4(恢复)；PID4724 正常配置全开关false：`COMPATIBLE 221/221`、`voucherRecipes=28/28`、`RecipeTabs 44/44`、无自检日志、模块Error/Exception0、仅加载期瞬态警告1条。最终DLL `660AF5F4A6977FA1184FB27DFB17FA8572163B50441B5A4E79D312B73CCCB422`（2,425,856B，Release=部署），Core `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`（95,744B）。证据 `WORKSHOP_CORE_SLICE_v1.7.md`、`runtime-workshop-core-selftest-v1.7.log`、`runtime-workshop-core-normal-v1.7.log`。
- 偏差/未完成边界：本轮**无**炼金工坊建筑/组件/UI/玩家入口；无炼金配方/材料/触媒目录与M类动态物品定义（请求由调用方构造，CatalystTableBonus透传）；无自动模式/TWK01/TW01/TW02/TW04生产接线；产物只在 AIC2 `workshopStacks`，不进入原版背包/物流/真实交付；`workshopStacks` 仅内存codec往返未跨进程磁盘实测；未做原生UI盘面点选/撤销重做/预览与玩家正常获取闭环。


### 第142轮：炼金工坊真实克隆建筑+每建筑自管库存组件（无玩家UI/配方目录/自动）
- `AlchemyWorkshopBuilding.cs`：`AtelierAlchemyWorkshopRegistration` 克隆原版2101为 `atelier-alchemy-workshop`（DSPCore解析ID 9905；图标tab.png；物品页r8c30；建造栏4/5/10；`UnlockAlways`），原型配方 `recipe.build.alchemy_workshop`（ID 9962；r3c5=3305；1101×12+1301×4+1110×4→建筑×1；720t；手搓/制造台；`UnlockByTech(1001)`；过渡原型耗量/秒数）。`AtelierRecipeCatalog` 布局44→45格（`WorkshopRecipeCellIndex=44`），`AuditFinalRecipeTabs`纳入；`ContentRegistration`调用文本/数据注册；`Plugin` PostLoad记录 `Alchemy workshop at PostLoad` 并把 `plusMachines=2 recipes=15+28voucher+1station+1workshop`。
- `AlchemyWorkshopComponent : CoreFactoryComponent`：每建筑 `List<AlchemyStack>` 自管库存 + `int batchProgress`（TW04预留）；`Export/Import` 序列化库存（ItemId/Count/Quality/特性）与batchProgress，`IntoOtherSave`清空；`ExecuteManual(request)` 刷新正式 `AtelierNativeTalentSnapshot`（Talents缺省快照Alchemy、QualityCap强制快照QualityCap），Core引擎在本组件库存副本事务执行、成功才提交；`InventorySnapshot/SetInventorySnapshot/TryGetForEntity`；`mod.ComponentForItem<AlchemyWorkshopComponent>`注册；`OnAdded/OnRemoved`维护活动列表并记录`[AlchemyWorkshop] component-added`。
- 自检 `Debug.AlchemyWorkshopBuildingSelfTest`（默认false）：真实存档生成临时工坊实体→验证组件附加/活动计数0→1→组件内自管材料+2次调合对照独立QualityEngine/产物合并/第3次缺料失败原子→组件Export/Import内存往返→移除实体验证活动计数回0。
- 证据：Core 565/0、Release 0警告0错误；PID7952 实机自检 `PASS recipeExists=True;activeDuring=True;quality=90/expected90;outputCount=1;traits=[mist_crystal,mist_echo];craft2Merge=True;failAtomic=True;componentCodecRoundtrip=True;batchProgress=0;nativeSnapshotTalents=true;entity=4;activeBefore=0;activeEnd=0;cleanupOk=True;ui=false;auto=false;tw01tw02Deferred=true`；PostLoad `workshopBuildingId=9905;...recipe=9962@3305;ui=false;auto=false`；`RecipeTabs tabSlot=3;oursChecked=45/45;pageRecipeCount=45;pageDuplicates=0;allRecipeDuplicates=0`。PID48220 正常配置同PostLoad/45/45、`COMPATIBLE 221/221`、`Voucher recipes at PostLoad 28/28`、无自检日志、模块Error/Exception0、仅加载期瞬态警告1条。全Debug/UI false游戏停；最终DLL `ED2DA8A9F436E6816D284E7C9E58079AA1D483217891CFE056E636D3143F6FFB`（2,438,656B，Release=部署），Core `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002`（95,744B）。证据 `WORKSHOP_BUILDING_v1.8.md`、`runtime-workshop-building-selftest-v1.8.log`、`runtime-workshop-building-normal-v1.8.log`。
- 未完成/偏差边界：无玩家UI/交互入口（组件库存/调合仅后端和自检调用；`workshop.inventory.status` 仍读插件级AIC2 `workshopStacks`，与组件库存未合并）；无配方/触媒目录/M类物品定义；无自动循环/TWK01、TW01/TW02继续按用户决定暂缓；工坊建筑原版仓储未接自管库存；无手键建造/截图/跨进程组件存档读回（仅内存Export/Import）；原型配方数值/图标/建造栏为过渡值；45格当前全本MOD，后续同页他MOD raw 3xxx 需重审。


### 第143轮：炼金工坊 DSPCore 标准 UiWindow + 建筑点击入口（只读原型）
- 对照用户“制作 UI 请根据 DSPCore 标准 UI”：新 `AtelierWorkshopUi.cs` — `AtelierWorkshopWindow : UiWindow`（public override `_OnCreate/_OnUpdate`；`GridDsl.Grid` 3行 Header/ContentCard/StatusFooter；Node 内 `Ui.PagedList<AlchemyStack>` pageSize8/Source=组件 `InventorySnapshot`/RefreshInterval0.5；槽位中文物品名×数量/品质/特性/稳定键；摘要自管库存种/件+TW04进度+品质上限；readonly）。入口 `AtelierWorkshopUi.EnsureInspectHook` 订阅 `actionInspect.onInspecteeChange`（Update 且 saveCompatible）；处理器命中 `AlchemyWorkshopComponent.TryGetForEntity` → `UIGame.ShutAllFunctionWindow()` 关原版仓储 → `UiWindowManager.CreateWindow<AtelierWorkshopWindow>("atelier-workshop-window","")` 懒创建/Open；取消或其他实体→CloseWindow。`ateliericarus.ui.close` 本地化键。
- 修复记录：①`ManualBehaviour._OnCreate/_OnUpdate` 为 public virtual，override 访问级别需 public（编译 CS0507）；②`CreateWindow` 标题与 `GridDsl.Header` 重叠重影→空串标题（`Translate("")` 返回空）；③按钮“关闭”被游戏本地化译成 OFF→本地化键（zh 关闭/en Close）。
- 证据：Core 565/0、Release 0警告0错误；PID18304 `[AlchemyWorkshopUiTest] PASS ...`（详见状态表M节）；PID19676 预览截图 `docs/ui-workshop-inventory-v1.9-final.png`（2560×1600，修后）与 `docs/ui-workshop-inventory-v1.9-prefix.png`（修前），`[AlchemyWorkshopUiPreview] opened entity=4;holdTicks=1800;stacks=4`→`closed-clean entity=0;activeEnd=0`；PID20348 正常配置 `inspect-hook-attached`、无自检日志、`COMPATIBLE 221/221`、`RecipeTabs 45/45`、模块Error/Exception0、仅加载期瞬态警告1条。DLL `F955F6E8CBD7E85C36562D5031DF3CEFF8127F652259D664D36771CD345DF419` 2,450,944B，Core `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002` 95,744B；全Debug/UI false游戏停。证据 `WORKSHOP_UI_v1.9.md`、`runtime-workshop-ui-selftest-v1.9.log`、`runtime-workshop-ui-preview-v1.9.log`、`runtime-workshop-ui-normal-v1.9.log`。
- 未完成/偏差边界：只读原型（无手动/自动调合按钮、材料投入/产物领取、tooltip/排序、配方/触媒目录、M类物品）；未做真实鼠标点击建筑/按钮验收（自检调用处理器；订阅顺序晚于 UIGame 仅推断）；窗口数据源=每建筑组件库存，插件级 AIC2 `workshopStacks` 未合并；`PostLoad ui=false` 旧字段未更新；英文界面卡片/摘要仍中文硬编码；TW01/TW02 按用户决定暂缓。


### 第144轮：工坊窗口雾核存入/取出交互（玩家背包↔每建筑自管库存；无调合/产物入口）
- `AtelierWorkshopUi.cs`：窗口 4 行布局加动作栏三按钮（存入/取出/刷新，本地化键 `ateliericarus.ui.workshop.deposit/withdraw/refresh`）与 `FooterCard`+`TextNode(onBuilt)` 动态状态行；`AtelierWorkshopActions.DepositCarriers/WithdrawCarriers` 仅针对 `DarkFogCatalog.Carriers` 8 种固定精英/Boss雾核（`AlchemyStack(itemId,count,BaseQuality,[TraitId])` 身份；TW03 cap `ManagedBufferStackCap(100,TW03)`；`TakeItem` 返回值/`AddItem` 返回值与 `have-added` 计算真实件数与余留；动态 M 类与其它物品不参与转原版物品）；`WorkshopTransferResult` 提供 code/中文显示；`AtelierAlchemyWorkshopRegistration.RegisterText` 增三键。
- 坑与修正：`StorageComponent.TakeItem` / `AddItem` 的 out 参数是增产点数不是件数，首轮 PID26448 自检 moved=0 FAIL；改用返回值/`have-added` 后 PASS。
- 证据：Core 565/0、Release 0警告0错误；PID11696 自检 `[AlchemyWorkshopUiTest] PASS ... transferOk=True;deposit=[moved=2;kinds=1;inventoryStacks=1;inventoryTotal=2];withdraw=[moved=2;kinds=1;inventoryStacks=0;inventoryTotal=0];packageCarriersBefore=2;glowReady=2;depOk=True;wdrOk=True;othersRestored=True;packageRestored=True`（窗口/摘要/列表/关闭/清理仍 True）；PID13868 预览截图 `docs/ui-workshop-transfer-v1.10.png`（三按钮/状态行/列表/摘要；`closed-clean entity=0`）；PID40184 正常配置 `inspect-hook-attached`、无窗口/自检日志、`COMPATIBLE 221/221`、`RecipeTabs 45/45`、模块Error/Exception0、仅加载期瞬态警告1条。DLL `0D26B3215B9B2B7299F72CEEA6CBD810D71502BC9B84C388133AA82C20BD153B` 2,457,600B，Core `FA741AB6DB539E8A8EFB8B651FC190DDADD6E37C7E23FDFA8D115E64D20E6002` 95,744B；全Debug/UI false游戏停。证据 `WORKSHOP_TRANSFER_v1.10.md`、`runtime-workshop-transfer-selftest-v1.10.log`、`runtime-workshop-transfer-preview-v1.10.log`、`runtime-workshop-transfer-normal-v1.10.log`。
- 未完成/偏差边界：仅 8 种固定雾核可存取（不处理任意原版材料/动态M类成品）；无手动/自动调合按钮、产物领取、配方/触媒目录；按钮未做物理鼠标点击（自检直接调用服务）；TW03>0/满包未实机测（逻辑+Core覆盖）；窗口/组件库存与插件级 `workshopStacks` 未合并；`PostLoad ui=false` 旧字段未改；英文界面仍硬编码中文；TW01/TW02 暂缓。


### 第145轮：工坊自动模式骨架（显式方案捕获/重放、TW04、供电、每建筑持久化；无玩家自动UI）
- 对照开发者文档自动模式规则：Core `AlchemyAutomation.cs` 实现 `AlchemyScheme`（TWK01 解锁才能 Capture；完整校验/深拷贝/ToRequest 带最新天赋品质/WriteTo-ReadFrom）与 `AlchemyAutoCycleEngine.Advance`（TWK01门控、供电/无电保持、按 BaseCycleTicks 逐tick、达满同tick事务重放显式方案、缺料/失败保持满进度不扣料、正常产物+TW04 `WorkshopTalentPolicy.ApplyBatchCompletionTransactional` 每额外1件发放成功才扣10、TW03产物堆叠上限；TW01/TW02 生产折减按用户决定暂缓不接）。组件接真实电力 consumer（idle80/work500，按方案 BaseCyclePower）与 Arm/Disarm/TickAutoCycle/TickFactory，存档追加方案/周期进度（EOF兼容旧数据），描述字段改 `ui=readonlyWindow;auto=explicitSchemeOnly`；Plugin 双 tick 驱动。
- 测试与实机：Core 574/0（新增9项 v1.8 测试：TWK01锁定、方案二进制往返、ToRequest、无电保持、固定tick不折减、完成事务、TW04额外/扣10、缺料保持）；Release 0警告0错误。PID34432 `WorkshopAutoSelfTest PASS`：`power consumer attached entity=4 pcId=2 work=500 idle=80`；`ARMED ... captureLockedThrew=True`；两次 completed（`tw04Progress=5`→`tw04Progress=0;tw04Granted=1`）；`held insufficient_inventory:m0;cycleProgress=5/5`；PASS `autoCompletions=2;autoTw04Granted=1;tw04Progress=0;cycleProgressTicks=5;productCount=3;echoLeft=1;crystalLeft=1;countsOk=True;autoOk=True;codecOk=True;captureLockedThrew=True;nativeRestored=true;cleanupOk=True`。PID44492 正常配置 PostLoad 新字段/`inspect-hook-attached`/`COMPATIBLE 221/221`/无auto日志/仅加载期警告1。哈希 DLL `D7FF23429B9C12607832B6CF0C71596F336C34D64C84384F14C96C7A2394A852` 2,469,888B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全Debug/UI false游戏停。证据 `WORKSHOP_AUTO_v1.11.md`、`runtime-workshop-auto-selftest-v1.11.log`、`runtime-workshop-auto-normal-v1.11.log`。
- 未完成/偏差：无玩家自动方案/开关UI、无真实配方/触媒/M类物品；自检 BaseTicks=5/BasePower=0 与临时原生 TWK01=1/TW04=5 已恢复；无电/低供电仅Core测；TW04产物仓满保留阈值未实机测；组件只内存 Export/Import 往返，跨盘存档与旧档EOF分支未实测；自动 tick 快照刷新节流约30tick；运行态计数不落盘；自动产物仅入自管库存不可领取；AutoLastStatus 经 Disarm+Import 后显示 idle；TW01/TW02暂缓。


### 第146轮：工坊组件真实整局存档跨进程持久化（Seed→Verify 恢复并续跑）
- 实现：组件 `SeedAutoStateForPersistenceTest`（开发验证用）；插件 `Debug.WorkshopPersistSeed/WorkshopPersistVerify` + `WorkshopPersistHarnessUpdate`/`RestoreWorkshopPersistNativeState`。Seed 写真实工坊实体#4（库存 echo5@80/crystal3@70/essence4@60 + 方案 baseTicks5/basePower0 + cycleProgress3 + batchProgress5，原生TWK01=0）后 `Application.Quit()` 写整局存档；Verify 新进程 `DSPGame.StartGame(GameSave.LastExit)` 从盘读回，验证字段后临时内存原生TWK01=1/TW04=5 续跑自动到缺料终态，恢复原生、移除实体并清理。
- 证据：Seed `_lastexit_.dspcore` 47,581B（原47,100B，备份 `_saves-backup-workshop-persist`）；Verify PID22396 `VERIFY-RESTORED ... restoredEcho=5;restoredCrystal=3;restoredEssence=4;restoredStacks=3;restoredBatchProgress=5;restoredCycleProgress=3;hasScheme=True;restoredOk=True;nativeTwk01BeforeTemp=0`；两次 completed（`tw04Granted=1;tw04Progress=0`→`tw04Granted=0;tw04Progress=5`）；`held insufficient_inventory:m0;cycleProgress=5/5`；`RESUME-PASS ... autoCompleted=2;tw04Granted=1;batchProgressAfter=5;cycleProgressAfter=5;echoAfter=1;crystalAfter=1;essenceAfter=4;productCount=3;expectedProduct=3;expectedBatchProgressAfter=5;expectedCycleProgressAfter=5;ticksToTerminal=17;autoLastStatus=insufficient_inventory:m0;completionOk=True;timeout=False;twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`；清理后 `_lastexit_.dspcore` 47,100B。首次Verify PID33432断言过严（只接受1次完成）FAIL→修终态断言后通过。正常配置 PID46432 PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无persist-auto日志/仅加载期警告1。Core 574/0、0警告0错误；DLL `D1DD8CF057A058CA07AC51D6AF30E693E5826CA44DF52EE35FC7C72B5E58CE81` 2,478,080B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关false游戏停。证据 `WORKSHOP_PERSIST_v1.12.md`、`runtime-workshop-persist-seed-v1.12.log`、`runtime-workshop-persist-verify-v1.12.log`、`runtime-workshop-persist-normal-v1.12.log`。
- 偏差/边界：种子状态为测试构造（非玩家路径）；临时原生科技仅内存恢复，未逐字节核对已保存科技；帧追tick未验证逐tick时序；无电/满仓/TW03>0/旧EOF未跨进程测；测试档被写入（原档已备份）；无玩家自动方案UI/真实配方触媒；自动产物不可领取；组件库存与插件workshopStacks未合并；建筑说明旧文案；TW01/TW02暂缓。


### 第147轮：工坊窗口自动状态/停止自动 + Interop 真实建筑汇总 + 说明文案同步
- 实现：组件 `AutoCycleRequiredTicks/AutoCyclePower`、`ActiveSnapshotForFactory`，Import 设 `AutoLastStatus=restored/idle`；建筑 DescriptionKey zh/en 更新；窗口摘要加 `· 自动:<DescribeAutoState>`、动作栏 4 列新增「停止自动」（键 `ateliericarus.ui.workshop.disarm`）+ `OnDisarm`；`AtelierWorkshopActions.DisarmAuto/DescribeAutoState`；`AtelierWorkshopHost.InventoryStatus` 有真实建筑输出 `ok=workshopBuildings;...buildings=[#eid{...}]`，无建筑回退 `ok=workshopLegacyInventory;activeBuildings=0;...;actualWorkshopBuilding=false`；命令描述更新。
- 证据：Core 574/0、0警告0错误；Launch A PID48980 `WorkshopCoreTest` LEGACY-STATUS/PASS + `AlchemyWorkshopAutoTest PASS ... interopOk=True;disarmActionOk=True;hasSchemeAfterDisarm=False;cleanupOk=True`；INTEROP `ok=workshopBuildings;activeBuildings=1;stacks=3;totalItems=5;autoBuildings=1;legacyAic2Stacks=0;buildings=[#4{stacks=3;totalItems=5;items=...;batchProgress=0;hasScheme=true;cycleProgress=5;requiredTicks=5;basePower=0;auto=进行中 5/5}]`；Launch B PID43876 `AlchemyWorkshopUiTest PASS ... summary=[... · 自动:无方案]`；Launch C PID19596 预览截图 `docs/ui-workshop-status-v1.13.png`（四按钮+自动:无方案）；正常配置 PID44628 无自检/预览/自动日志、`COMPATIBLE 221/221`、仅加载期警告1。DLL `9B00BE1B14EEF663ECFCC91F37FD8832E4F28E170BC755B30BE16B1E365BA8CD` 2,482,176B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关 false 游戏停。证据 `WORKSHOP_STATUS_v1.13.md`、`runtime-workshop-status-*.log`。
- 边界/偏差：仍无玩家手动调合/保存启用自动方案 UI；旧 AIC2 库存未物理合并（仅回退）；多建筑聚合与按钮物理点击未测；Import 后 restored 显示「进行中 5/5」；自动产物不可领取；TW01/TW02暂缓。


### 第148轮：旧插件级库存显式迁移并入真实建筑组件
- 实现：`WorkshopLegacyMigrationResult`、`AtelierWorkshopHost.MigrateLegacyInventory(state,component)`（身份保留并入、TW03 上限、余量留旧库存、有移动才写组件）、`MigrateLegacyInventoryCommand`、Interop 命令 `workshop.legacy.migrate`；窗口动作栏 5 列「导入旧库存」（键 `ateliericarus.ui.workshop.importlegacy`）+`OnImportLegacy`；说明文案追加；UI 自检加迁移断言/旧状态恢复。
- 证据：Core 574/0、0警告0错误；PID15748 UI 自检 `PASS ... legacyOk=True;legacy=[migrate=[legacyMigrate;ok=True;movedStacks=2;movedItems=5;remainderItems=0;legacyStacksLeft=0;targetStacks=2;targetTotalItems=5];statusOk=True;migOk=True];transferOk=True;...cleanupOk=True`；PID46976 预览截图 `docs/ui-workshop-legacy-v1.14.png`（五按钮+自动:无方案，2560×1600，`closed-clean`）；PID38312 正常配置无自检日志、`COMPATIBLE 221/221`、仅加载期警告1。DLL `60D98671461F762AF031F4E916E1DCE6D606C2D0C1B3E23F9AC21431982AAE8E` 2,486,272B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关 false 游戏停。证据 `WORKSHOP_LEGACY_v1.14.md`、`runtime-workshop-legacy-*.log`。
- 偏差/边界：仅已有建筑可显式迁移（不自动）；按钮未物理鼠标点击、Interop 命令未实调、超限余量/多建筑未实机测；旧字段保留兼容；仍无玩家手动调合/保存启用自动方案 UI/真实配方触媒/M类/产物领取；TW01/TW02暂缓。


### 第149轮：自动模式耐久补强（TW04/满仓保持、旧组件 EOF 兼容、restored 措辞）
- Core tests +2：TW04 满仓保留阈值（`Tw04Granted=0;Tw04Progress=10;HasUngrantedThreshold=True`，正常产物入1）；下一轮产物满保持（`output_storage_full;HeldWaiting=True;ProgressTicks=1;Tw04Progress=10`，库存不变）。总数 576/0。
- 组件自检 `WorkshopAutoSelfTest` 末尾旧 EOF Import（`workshop.old.item×2@77[mist_crystal]`+`batchProgress=7`，无方案尾部）→ `!HasAutoScheme;BatchProgress=7;CycleProgressTicks=0;AutoLastStatus=idle`，`oldEofOk=True`。`DescribeAutoState` `restored`→「已恢复」。实机 PID12904 PASS（INTEROP `auto=已恢复 5/5`）；正常 PID33428 无自检日志/`COMPATIBLE 221/221`/仅加载期警告1。DLL `F037ACA72F15B1E9349E65B6AD86D606BDBEF37D95676F449FF6FB6AD14BC1DA` 2,486,784B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关false游戏停。证据 `WORKSHOP_AUTO_DURABILITY_v1.15.md`、`runtime-workshop-dur-selftest-v1.15.log`、`runtime-workshop-dur-normal-v1.15.log`。
- 边界：满仓/TW04仅Core单测；旧EOF仅内存Import；无电仅Core；未新截图；无玩家手动调合/保存启用自动方案UI/真实配方触媒/M类/产物领取；自然掉落因EnemyProto无分类事实未做；TW01/TW02暂缓。


### 第150轮：自动模式实机压力验证（真实断电/复电/产物满仓）
- 实现：组件 `DetachPowerConsumerForTest()`；插件 `Debug.WorkshopAutoStressSelfTest`/`WorkshopAutoStressSelfTestUpdate`（阶段：生成实体距玩家3m→临时原生TWK01/TW04+种子→断电武装→OUTAGE断言→重接电网→POWER续跑断言→紧约束 BaseStackCap1/BaseTicks1/初始tw04=5→满仓保留与output_storage_full保持断言→清理/恢复）。
- 证据：PID18340 `OUTAGE-PASS outageOk=True;outageCompletions=0;outageStatus=no_power;outagePowered=False;outageEcho=5;outageCrystal=3;outageUpdateCalls=9;reattached=True`；`POWER-PASS powerResumeOk=True;powered=True;gridServe=1;resumeCompletions=1;product=1;echo=3;crystal=2;batchProgress=5;ticksAfterReattach=2`；`held output_storage_full;cycleProgress=1/1;tw04Progress=10`；`PASS ... tightOk=True;completedDelta=1;grantedDelta=0;tw04Progress=10;cycleProgress=1;product=1;echo=8;crystal=4;nativeRestored=true;twk01AfterRestore=0;activeEnd=0;cleanupOk=True`。正常 PID46156 全开关false：PostLoad/`inspect-hook-attached`/`COMPATIBLE 221/221`/无压力-自动-自检日志/仅加载期警告1。Core 576/0、0警告0错误；DLL `2061F2616BB01046DC3A3F615BB10C3F49E121D69E3D4CEF95BC09C3D716AEFC` 2,495,488B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关 false 游戏停。证据 `WORKSHOP_AUTO_STRESS_v1.16.md`、`runtime-workshop-stress-selftest-v1.16.log`、`runtime-workshop-stress-normal-v1.16.log`。
- 边界/偏差：临时原生科技仅内存恢复；断电构造/复电依赖基地电网；满仓用测试助手构造非配方/TW03>0；未测断电中途/多建筑；无新UI/截图；无玩家手动调合/保存启用自动方案UI/真实配方触媒/M类/产物领取；自然掉落未做；TW01/TW02暂缓。


### 第151轮：多建筑独立自动 + 中途断电规则补强
- Core tests +1（总数577/0）：中途断电冻结非零进度（ProgressTicks=2）并复电续完（3 tick完成，正常产物1、echo8/crystal4）。压力自检扩展：Phase4后生成第二座真实工坊（距玩家6m，entity=34），种子echo3/crystal2、`baseTicks=3/basePower=0`独立武装；B缺料终态（Completed1/BatchProgress5/CycleProgress3/product1/echo1/crystal1）与A不变（echo8/crystal4/product1/BP10/Cycle1/output_storage_full）均验证，Interop汇总 `activeBuildings=2;stacks=6;totalItems=16;autoBuildings=2` 含`#4`和`#34`；清理双实体/恢复原生科技。
- 证据：PID41352 `PASS ... secondOk=True;twoBuildingIndependentOk=True;interopAggOk=True;...nativeRestored=true;twk01AfterRestore=0;activeBefore=0;activeEnd=0;cleanupOk=True`；正常PID37520 `COMPATIBLE 221/221`、无自检日志、仅加载期警告1。Core 577/0、0警告0错误；DLL `592DAA0B0E8B1F9E187D438CA8C4F856DD64BAF718523EC50E6A23CE88BA0307` 2,499,072B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关false游戏停。证据 `WORKSHOP_MULTI_AUTO_v1.17.md`、`runtime-workshop-stress2-selftest-v1.17.log`、`runtime-workshop-stress2-normal-v1.17.log`。
- 边界：仅同厂2座、共享临时TWK01/TW04；B BasePower=0；中途断电仅Core；满仓测试构造；无新UI/截图；无玩家手动调合/保存启用自动UI/真实配方触媒/M类/产物领取；TW01/TW02暂缓。


### 第152轮：双建筑独立方案跨进程真实存档持久化
- 实现：`WorkshopPersistHarnessUpdate` 双建筑（`_workshopPersistSecondEntityId`）：Seed A(#4 echo5/crystal3/essence4, productA, baseTicks5/power0, cycle3/bp5) + B(#34 echo3/crystal2, productB=`workshop.persist.productB`, baseTicks3/power0, cycle1/bp0)，TWK01=0，正常退出写盘（dspcore 48,031B）；Verify 新进程 StartGame(_lastexit_) 按库存签名识别双建筑、校验恢复字段，临时内存 TWK01=1/TW04=5 续跑双终态，断言 Interop `activeBuildings=2;stacks=7;totalItems=12;autoBuildings=2` 含 #4/#34，清理两实体恢复原生，日志 RESUME-PASS。
- 证据：`VERIFY-RESTORED ... restoredA[...ok=True];restoredB[...ok=True];restoredOk=True;pcIdA=2;pcIdB=27`；`RESUME-PASS ... aDone=True;bDone=True;interopAggOk=True;twk01AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`；清理后 dspcore 回47,100B；正常 PID44084 无persist-auto日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 577/0、0警告0错误；DLL `B6E59CB78C9DF86104139AB8A7866BD3DCAB8E1502CDFC8ECC569F9098F74C2E` 2,502,144B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关false游戏停。证据 `WORKSHOP_PERSIST_MULTI_v1.18.md`、`runtime-workshop-persist2-*.log`。
- 边界：Seed状态测试构造；A/B共享临时TWK01/TW04；B产物测试ID；两座均BasePower=0；按库存签名识别；未测>2座/跨星球/多工厂/旧EOF双建筑；无玩家调合/保存启用自动UI/真实配方触媒/M类/产物领取；TK03未实现；TW01/TW02暂缓。


### 第153轮：旧库存迁移超限余量与命令路径实机补测
- 扩展 UI 自检（生产逻辑未改）：旧库存 echo105/essence2、cap100 → 部分迁移 102（余 echo5 留旧库存），状态 `activeBuildings=1;stacks=2;totalItems=102;legacyAic2Stacks=1`；命令指定 entityId 移2件成功；无效实体 `workshop_not_found` 且旧库存不变；`legacyOk=True`。同步修正开发文档表 TW03/TW04/TW05 已接入现状。
- 证据：PID40076 PASS（`legacy=[migrate=[...movedItems=102;remainderItems=5;legacyStacksLeft=1...];statusOk=True;migOk=True;cmd=[...movedItems=2...];cmdOk=True;invalid=[...workshop_not_found];invalidOk=True]`）；正常 PID26820 无自检日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 577/0、0警告0错误；DLL `25A27F74C37F3510643C55EAB2F7F1D8785007F6384ADE58036A24F2041316D9` 2,503,168B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关false游戏停。证据 `WORKSHOP_LEGACY_EDGE_v1.19.md`、`runtime-workshop-legacy2-*.log`。
- 边界：纯测试扩展；直调 Host（非桥接/非物理点击）；超限仅TW03=0；多建筑错误/省略参数未测；无新UI/截图；无玩家调合/保存启用自动UI/真实配方触媒/M类/产物领取；自然击杀掉落未做；TK03未实现；TW01/TW02暂缓。


### 第154轮：K类凭证交付背包「取出凭证」
- 依据 §2.2/关键道具CSV：K类关键道具=固定普通成品，自管缓冲产出后交付背包。实现 `WithdrawFixedKeys`（仅 `key.*`；`AddItem` 返回值实际入包才 `TryConsume`；余量留库存；品质/特性不随行；非key动态不动）；窗口6列加「取出凭证」（本地化键 `ateliericarus.ui.workshop.withdrawkeys`）+`OnWithdrawKeys`；说明追加；UI自检加两K堆叠+非key动态用例。
- 证据：PID47924 `AlchemyWorkshopUiTest PASS ... keysOk=True;keys=[withdrawKeys=[withdrawkeys;ok=True;moved=3;kinds=2;skippedFull=0;packageFullRemain=0;inventoryStacks=1;inventoryTotal=1];wrOk=True;addedA=2;addedB=1;nonKeyLeft=1]`；PID23712 截图 `docs/ui-workshop-vouchers-v1.20.png`（2560×1600，六按钮含「取出凭证」，自动:无方案）；PID25816 正常配置无自检/预览/自动日志、`COMPATIBLE 221/221`、仅加载期警告1。Core 577/0、0警告0错误；DLL `070EE5A5C5CE77142E43BA7194FB5F11DDAE4E6DCA97D6FB4878485B80CE3819` 2,505,728B、Core `D582A36FF14862EFAC665ACBD33368475E36C5461FC7C8E81AA068446CBE6499` 105,472B；全开关false游戏停。证据 `WORKSHOP_VOUCHER_DELIVERY_v1.20.md`、`runtime-workshop-vouchers-*.log`。
- 边界：正常玩法无K凭证自管产出（B过渡配方/无手动UI）；取出剥离动态品质/特性；按钮未物理点击/无命令；满包余量未实机；仅2个key ID实测；未接消耗解锁联调；无M类领取；TW01/TW02暂缓。


### 第155轮：TK03追加投入/额外配料槽规则与方案重放（Core）
- 依据原始CSV `AddExtraIngredient(binding) max1; contributes only if placedCells>0; auto binding stored`，用可选 `BaseMaterialSlots` 承接未来配方基准槽数（0=旧请求不限制）。实现 AddExtraIngredient枚举/请求字段/引擎门控（TK03锁/单op/Element None/超基准需op/超base+1拒绝/绑定材料须使用）、方案BaseMaterialSlots字段与编解码追加（Validate允许op）。
- 测试：Core +10→587/0（含方案往返与自动重放TK03锁/解锁）；首次1项测试构造错误已修。实机 PID12612 auto自检 `codecOk=True;...oldEofOk=True`；正常 PID41700 无自检日志、`COMPATIBLE 221/221`、仅加载期警告1。Plugin DLL未改 `070EE5A5...` 2,505,728B；Core `81B65286D376969A40A32D77DE94692AB764653CC711485C9C36197A00DB36F8` 107,008B；全开关false游戏停。证据 `WORKSHOP_TK03_v1.21.md`、`runtime-workshop-tk03-*.log`。
- 边界：无真实配方使用BaseMaterialSlots；标签过滤未实现；绑定按放置索引（base+1未限定唯一额外材料/base内op无效果）；placedCells>0近似；方案二进制尾字段不兼容旧方案记录；含op方案跨盘未测；无新UI/截图；TK03解锁仍B过渡凭证；无玩家调合/方案UI/M类领取；TW01/TW02暂缓。


### 第156轮：含 TK03 额外配料槽方案的双建筑跨进程持久化
- `WorkshopPersistHarnessUpdate`：B 改3材料 echo3/crystal2/essence2 + 请求 m0/m1/m2、放置 m0×2+m1+m2、BaseMaterialSlots=2、AddExtraIngredient(3)、baseTicks3/power0/cycle1/bp0；Verify 识别B签名(essence2/echo3/crystal2)，临时原生科技加 TK03=1（仅内存并恢复），B终态按物品总数断言 productB=1（实际q86）；Interop总量 `stacks=8;totalItems=13`。
- 证据：首次Verify旧构建因断言品质90失败（其余正确）；修正后最终构建 RESUME-PASS `restoredOk=True;aDone=True;bDone=True;interopAggOk=True;twk01AfterRestore=0;tk03AfterRestore=0;nativeRestored=True;cleanupOk=True;activeEnd=0`；正常 PID44188 无persist-auto日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 587/0、0警告0错误；DLL `6FE1BADB052E4149ED8B2A7BB9877AECC10FAA064B1C62A1B799B9507D8085AA` 2,506,240B、Core `81B65286D376969A40A32D77DE94692AB764653CC711485C9C36197A00DB36F8` 107,008B；全开关false游戏停。证据 `WORKSHOP_TK03_PERSIST_v1.22.md`、`runtime-workshop-tk03persist-*.log`。
- 边界：Seed状态测试构造；两座BasePower=0；临时原生TK03/TWK01/TW04仅内存并恢复；未实机观测TK03=0锁定；B产物q86；按库存签名识别；不验逐tick；未测>2座/跨星球/多工厂；无新UI/截图；无玩家调合/方案UI/K凭证自管产出；TW01/TW02暂缓。


### 第157轮：规则护栏（方案槽位提前校验 + 原生TWK01武装门控 + 初始提示）
- 实现：AlchemyScheme.Validate 槽位提前校验（超base无op/超base+1拒绝）；ArmAutoScheme 检查原生TWK01（Refresh后<=0抛TWK01_locked）；InitialStatusZh 更新；AutoSelfTest phase1 重排测试 nativeArmLocked。
- 证据：Core +3→590/0、0警告0错误；PID35656 `AlchemyWorkshopAutoTest PASS ...nativeArmLocked=True;...codecOk=True;oldEofOk=True;cleanupOk=True`；正常 PID40120 无自检/自动日志、`COMPATIBLE 221/221`、仅加载期警告1。DLL `22C517D934F4E71DA44841BE2118838BD38F4C7918315D27D6F0F2D7906C88EA` 2,506,752B、Core `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067` 107,008B；全开关false游戏停。证据 `WORKSHOP_GUARDRAILS_v1.23.md`、`runtime-workshop-guard-*.log`。
- 边界：坏方案ReadFrom未单独测；Arm门控仅自检验证（Seed/Import旁路保留）；压力自检未重跑；提示未重拍截图；无玩家手动调合/保存启用自动UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第158轮：K类凭证取出→真实背包→关键节点解锁消耗联调
- 自检扩展：`WithdrawFixedKeys` 交付后临时设 normalRanks TW01=1/TW02=1、移除TWK01标记，调 Host.UnlockAlchemyKey("TWK01") 断言消耗真实背包 auto_gear 1件并解锁（before2→after1），finally恢复天赋字段并清理背包/组件。
- 证据：PID13072 PASS `keysOk=True;unlock=[ok=unlocked;node=TWK01;consumed=key.alch.auto_gear#9867x1;inventoryAfter=1;unlockedKeys=TWK01];unlockOk=True;before=2;after=1;...cleanupOk=True`；正常 PID7584 无自检/自动日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 590/0、0警告0错误；DLL `79AC47A41049E5FAA9A9036EB1158FA271525A07685EC8F2447E03FE6FA805DD` 2,507,776B、Core `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067` 107,008B；全开关false游戏停。证据 `WORKSHOP_KEY_UNLOCK_v1.24.md`、`runtime-workshop-unlock-*.log`。
- 边界：仅Host旧关键节点解锁后端（非原生升级页原生研究）；天赋字段临时改写恢复（未快照全state）；无新UI/截图/点击；仅2个key/TWK01；正常玩法K自管产出/手动调合/自动方案UI仍缺；TW01/TW02暂缓。


### 第159轮：旧库存迁移命令参数分支补测 + 压力自检门控后回归
- 自检：UI单建筑省略参数移2件/清旧库存（`omittedOk=True`）；压力双建筑省略参数返回`multiple_active_workshops_specify_entityId`且旧库存保留（`multiLegacyCmdOk=True`）。压力自检重跑 PASS 回归 Arm 门控：`outageOk=True;powerResumeOk=True;tightOk=True;secondOk=True;twoBuildingIndependentOk=True;interopAggOk=True;multiLegacyCmdOk=True;cleanupOk=True`。
- 证据：UI PID43312、Stress PID16628、Normal PID32712（无自检/自动/压力日志、`COMPATIBLE 221/221`、仅加载期警告1）。Core 590/0、0警告0错误；DLL `395CE3C532841D75670FB45165D81FFEB5DC898B77AC1D37F777B7AB4E351C54` 2,508,288B、Core `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067` 107,008B；全开关false游戏停。证据 `WORKSHOP_LEGACY_CMD_v1.25.md`、`runtime-workshop-legacycmd-*.log`。
- 边界：仍直调Host非桥接/点击；多建筑指定成功/零建筑/空白参数未测；无新UI/截图；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第160轮：旧库存迁移命令零活动/空白参数与双建筑显式实体分支补测
- 自检：Core自检无活动工坊时 `MigrateLegacyInventoryCommand(state,"")`/`(state,"   ")` 均 `no_active_workshop` 且旧库存不变（`zeroLegacyCmdOk=True`），并与UI自检同次组合PASS；压力自检 phase6 双建筑显式 `_wstEntityId` 迁移旧echo1成功 `targetStacks=3;targetTotalItems=14`、A echo8→9/total13→14、旧库存清空，随后恢复A快照/旧库存；`multiLegacyCmdOk=True`（省略错误+显式成功）。
- 证据：PID24416 组合自检PASS；PID20776 压力自检PASS；正常 PID28320 无自检/自动/压力日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 590/0、0警告0错误；DLL `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0` 2,509,312B、Core `A6A2A1E9FA51C0D6BDEAF9EE857DF1F5DB9A82F750C530E2E17955BE77982067` 107,008B；全开关false游戏停。证据 `WORKSHOP_LEGACY_CMD2_v1.26.md`、`runtime-workshop-legacycmd2-*.log`。
- 边界：仍直调Host（非桥接/点击）；多建筑下不存在实体/目标满堆叠/超TW03容量/含空白包裹ID(" 4 ")未测；显式迁移仅测A有余量并立即恢复；无新UI/截图；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第161轮：Core 覆盖后存活片材料统计修正（真实 placedCells>0）
- 依据 §3.1“素材经调合必须至少放1片才贡献；未放置不贡献”，修正旧实现按接受放置即计数导致被整片覆盖的旧片仍计入/扣料的问题：所有放置与planOps后按 `board.SnapshotOwners()` 存活owner重算 usedCounts；整片覆盖不计不扣、分格覆盖部分保留计1片；TK03重复放置覆盖只计存活片。
- 测试：Core +3→593/0、0警告0错误；实机 PID38628 auto自检 PASS（`countsOk=True;autoOk=True;...oldEofOk=True;cleanupOk=True`）；正常 PID8492 无自检/自动/压力日志/`COMPATIBLE 221/221`/仅加载期警告1。DLL未改 `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0` 2,509,312B；Core `7DACEE995214CB239F9377FE9F2DF59811294E5E688797CCF2D9558CB2AD8782` 107,520B；全开关false游戏停。证据 `WORKSHOP_OVERWRITE_SURVIVAL_v1.27.md`、`runtime-workshop-overwrite-*.log`。
- 边界：按存活片非占格数；AlchemyScheme.Validate静态槽位校验未改（全部Placements保守统计）；TK03绑定按材料used；覆盖语义仅Core单测/实机仅无重叠回归；未重跑压力/UI/持久化；无新UI/截图；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第162轮：方案校验按盘面覆盖模拟（Core）
- `AlchemyScheme.Validate` 全方案用 SynthesisBoard 顺序模拟放置并提前拒绝越界/非法旋转；BaseMaterialSlots 统计仅计仍存活 placement 的互异材料（与引擎覆盖语义一致）。Validate不模拟planOps可执行性。
- 测试：Core +2→595/0、0警告0错误（覆盖后不占槽 Capture成功；Row=9越界抛 placement_rejected:0）。实机 PID30672 auto自检 PASS；正常 PID28772 无自检/自动/压力日志/`COMPATIBLE 221/221`/仅加载期警告1。DLL未改 `ED814AEF63B0D6A5F8C17CDE0144A5AC0096FDED8B2F3E9EED65BC9E775923D0` 2,509,312B；Core `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126` 108,032B；全开关false游戏停。证据 `WORKSHOP_VALIDATE_SIM_v1.28.md`、`runtime-workshop-validate-*.log`。
- 边界：Capture/ReadFrom提前拒绝越界/阻挡/非法旋转属行为变更；不检planOps可执行性；非法旋转分支未单独测；按存活片非占格；仅Core改动，未重跑压力/UI/持久化；无新UI/截图；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第163轮：工坊窗口真实物理鼠标点击「停止自动」验证
- 无代码改动。预览 PID38896 打开窗口后用 `dev-loop -Mode click -X 1414 -Y 1245 -Foreground` 真实点击动作栏「停止自动」；2s后截图 `ui-workshop-click-disarm-v1.29.png` 显示按钮高亮、页脚变为「当前没有自动方案」、库存4栈14件不变；预览 `closed-clean entity=0`。正常 PID33492 无自检/自动/压力/预览日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 595/0、0警告0错误；DLL `ED814AEF...` 2,509,312B、Core `9C64A445...` 108,032B；全开关false游戏停。证据 `WORKSHOP_UI_CLICK_v1.29.md`、`ui-workshop-click-disarm-v1.29.png`、`runtime-workshop-click-*.log`。
- 边界：仅无方案状态该按钮；其余5按钮/有方案清除分支未物理点击；坐标依赖2560×1600全屏布局；无额外输入日志（截图证据）；无生产/测试改动；未重跑UI/压力/持久化自检；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第164轮：物理点击「取出凭证」真实事务验证（Debug预览扩展）
- 预览种子加 `key.alch.auto_gear×2@90[mist_echo]` 并记录背包原数量；预览清理把背包新增凭证扣回并记 `keyRestoredOk`。PID17724 `dev-loop -Mode click -X 1952 -Y 1245 -Foreground` 物理点击「取出凭证」→ 截图 `ui-workshop-click-withdrawkeys-v1.30.png` 显示K栈消失（4种14件）、页脚成功提示「已取出K类凭证 2 件（1 种；固定普通物品，品质/特性不随行）」；`closed-clean entity=0;activeEnd=0;keyRestoredOk=True`。
- 回归：正常 PID39460 无自检/自动/压力/预览日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 595/0、0警告0错误；DLL `6E62A3830ED05F16CCD269A9374C17D933E79B78D05742BD9FA14869118B7934` 2,509,824B、Core `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126` 108,032B；全开关false游戏停。证据 `WORKSHOP_UI_CLICK_KEYS_v1.30.md`、`ui-workshop-click-withdrawkeys-v1.30.png`、`runtime-workshop-withdrawkeys-*.log`。
- 边界：仅Debug预览扩展；已物理点击停止自动(无方案)/取出凭证(有栈)；其余按钮与空/满包分支未点击；背包+2由清理扣回间接证明；伪动态身份种子；坐标依赖2560×1600全屏；无玩家手动调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第165轮：一次预览中物理点击其余5个动作按钮（Debug预览/清理扩展）
- 预览记录 echo/crystal/glow/key 四物品背包原数量，注入 glow×2 与旧库存 echo×1；物理依次点击 存入雾核素材(607,1245)/取出雾核素材(876,1245)/导入旧库存(1683,1245)/取出凭证(1952,1245)/刷新(1145,1245)，页脚依次显示「已存入雾核 2 件（1 种）」「已取出雾核 10 件（3 种）」「已导入旧库存 1 件（1 种）」「已取出K类凭证 2 件...」「已刷新自管库存」；列表相应变化；关闭 `keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`。对照图 `ui-workshop-click-sequence-v1.31.png`。动作栏6按钮均有真实点击证据。
- 证据：PID19880 预览日志；正常 PID47532 无自检/自动/压力/预览日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 595/0、0警告0错误；DLL `D314CBFD43404144A4EDAA9A2755ED86BCA4109FCD76ADB9EDFF2A95E7A29E69` 2,510,848B、Core `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126` 108,032B；全开关false游戏停。证据 `WORKSHOP_UI_CLICK_ALL_v1.31.md`、`ui-workshop-click-sequence-v1.31.png`、`runtime-workshop-clickall-*.log`。
- 边界：仅Debug预览/清理扩展；成功分支覆盖；未点击状态分支（停止自动有方案、存入无料/满堆叠、取出无雾核/满包、取出凭证空/满包、导入无旧库存/目标满）；背包恢复实际仅扣回；对照图裁切、整屏在_tmp；坐标依赖2560×1600全屏；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


### 第166轮：状态分支物理点击（停止自动有方案/导入成功→空/取出凭证空）
- 预览组件去K栈（4栈），经 `SeedAutoStateForPersistenceTest(Capture(previewReq,true,5,0),0,0)` 写入测试方案（TWK01=0→摘要`自动:保持(TWK01_locked) 0/5`）。PID45560 真实点击：停止自动→`自动:无方案`+`已停止自动方案并清除保存的方案`；导入旧库存→4种15件/echo5→6/`已导入旧库存 1 件（1 种）`；再导入→`没有可导入的旧库存`；取出凭证空→`自管库存中没有可取出的K类凭证（key.* 固定成品）`；关闭 `keyRestoredOk=True;pkgRestoredOk=True;legacyRestoredOk=True`。对照图 `ui-workshop-click-states-v1.32.png`。
- 证据/回归：正常 PID48096 无自检/自动/压力/预览日志/`COMPATIBLE 221/221`/仅加载期警告1。Core 595/0、0警告0错误；DLL `9CBEB6D02BC45F54B0316B810FBC3E28FD56071F16F39D4BA972D41330DA6D2E` 2,511,360B、Core `9C64A44574ADAA2944E657D41559E467C78A4D55D3D282C4400F777847A34126` 108,032B；全开关false游戏停。证据 `WORKSHOP_UI_STATE_CLICKS_v1.32.md`、`ui-workshop-click-states-v1.32.png`、`runtime-workshop-stateclicks-*.log`。
- 边界：仅Debug预览扩展；方案测试旁路+TWK01=0未驱动自动；已物理覆盖停止自动无/有方案、6按钮成功、导入成功→空、取出凭证成功/空；未点击：存入无料/满、取出无/满包、取出凭证满包、导入目标满余量、自动运行中停止；本轮不种K栈；背包恢复实际仅扣回/原样；对照图裁切；坐标依赖2560×1600全屏；无玩家调合/方案UI/K凭证自管产出/真实配方触媒；TW01/TW02暂缓。


## 2026-12-29 Waves 1–4 增量对照（仅代码 + Core 989/0 + Release 0警告0错误；未启动 DSPGAME.exe）

> **证据等级先行：** 本节“已实现”仅指源码存在、Release 编译通过且相应 Core 测试通过。**Waves 1–4 从未启动 `DSPGAME.exe`、未部署游戏、未做真实 UI 点击/Unity 画面/跨进程存档/战斗或掉落实战验证。** 不得把本节当作实机验收；前文 2026-12-27 及更早的实机日志/截图/哈希仅属历史证据，不自动覆盖新代码。

- **DSPCore 0.2.x→0.3.0 迁移（Wave 1）**：更新 `refs/DSPCore.dll`；`Mod.AddTab`→`RegisterTab`；`CreateRecipe` 时长统一按秒传入（由 0.3.0 内部转 tick，所有调用点同步）；图标从旧 `DSPCore.Icons.FromEmbedded` 改为 `mod.Resources.MountResourceAssembly(prefix, virtualPrefix)` 返回虚拟路径，新增 `AtelierIconPaths`（物品/科技资源前缀、虚拟路径、可见物品 `AI` icon tag）；物品/隐藏物品/科技构建器链、`.Page(TechPage.Upgrade)`、`DataFinalFixes(..., options: ...)` 签名适配。保留 BepInEx 5.4.17，继续只调用 DSPCore 公共 API（`Mod.CreateWindow<T>`、`GridDsl`、`Ui.PagedList`、`Ui.SetText` 等）。**未验证**：游戏启动/内容注册、页签、图标挂载、旧科技隐藏、各窗口实际加载；无 ABI 或部署复查。
- **战斗聚合（Wave 2）**：新增 Core `CombatStatAggregator` / `CombatStatSheet` / `CombatKeyFlags`：真实五槽 `GearVariant`、156 个战斗普通有效等级（装备加成已计入该有效等级）、39 个战斗关键 flag → 不可变 Sheet；包含 60/75 伤害减免、95 护盾吸收、75 能耗减免、60 暴击等上限，主副武器/护盾/装甲/推进器 MK 表，以及 BarrageFlood 的四槽副炮扩展和副炮射速加成。**对照目标**：统计层成立，但 39 个关键机制并未全部接入实际游戏循环，BarrageFlood 以外多为 pass-through flag；不能把“聚合表有字段”说成全部战斗效果完成。
- **可逆 Mecha 写回（Wave 2）**：`MechaStatBridge` 捕获原生 `Mecha` 干净基线，按当前快照 REV 或装备事务从基线重算写入；`CombatPatches` 用 Harmony 7 个目标 / 8 个处理（`Mecha.Export` prefix+postfix、`Import` postfix、两个 `EnergyShieldResist` overload、`TakeDamage`、`GameTick`、`LoadAmmo`）在保存前还原干净基线、保存后重算、读档后重建；含原生科研漂移折叠、两处护盾吸收、护甲减伤、虚拟副炮弹药/自动拾取桥接。不写入原生 `TechState.curLevel`。**与“可逆基线”有关键差距未验**：真实战斗击杀/受伤是否如预期、存档内字段是否完全干净、读档/关闭/退出恢复、无装备基线与其它 MOD Harmony 共存，均未实机证明。
- **五槽装备 UI（Wave 2）**：新增 `AtelierEquipmentUi`：在原生 `UIMechaWindow._OnCreate` 后置加按钮 + F8 热键，打开 DSPCore 窗口；五槽目标按钮、真实玩家背包变体分页、装备/卸装经 `StorageComponent.TakeItem/AddItem` 事务；背包满无法退回旧装备时回滚；成功后刷新原生快照并 `MechaStatBridge.Recompute`。**对照目标**：玩家入口已具代码形态；但窗口布局、真实点击、满包回滚、物品扣除、重启后 loadout、正常获得变体的全链路均未在本轮验证。
- **黑雾击杀桥（Wave 3）**：`TalentExperienceRuntime` 在既有 ground/space 击杀资格检查后排队结构化事实（level、base-root、事件 id、FNV 0..99 roll）；`DarkFogLootBridge` 主线程消费并调用 `GrantLootEvent(arg, deferUndelivered:true)`，未入包物品进入 `pendingLootItems`（每 60 tick 重试，事件先提交以避免重复发件）；两者由 `Plugin.Update` 在 saveCompatible 且运行时调用。**默认分类保守**：只认显式精英/Boss flag 与显式登记原型表（内置空表）；基地根/巢母根在采集阶段主动作为 Boss flag；未登记原型一律 Normal，不按 protoId 范围/显示名推断精英；等级 1..30→T1..T5，普通击杀 15% 校准数据为常量。**对照目标“正常黑雾击杀掉落闭环”**：采集→分类→发件→pending 代码具备，但未用真实击杀验证；默认自然精英/Boss 区分仍保守，不能宣称已正确按原版精英/Boss 分类。
- **9 个天赋里程碑（Wave 3）**：`TalentMilestoneKeys` 固定 5 个 `EPlanetType` 的首次基地根击杀 + 4 个戴森 25/50/75/100% 完成（以 `totalConstructedStructurePoint+totalConstructedCellPoint` / `totalStructurePoint+totalCellPoint`）；`TalentMilestoneLedger` 9 键幂等；`TalentMilestoneTracker` 每 120 tick 扫描、对每个新接受 key 调 `GrantMilestoneTalentItems(1)`，持久记录 `completedMilestoneKeys`。**未验证**：任何真实地表首杀、戴森进度、里程碑去重/发件/真实 `talent.point` 入包、UI 呈现或新档恢复；不能把 Core 键值测试当作游戏内得分。
- **校准台 UI（Wave 3）**：`CalibrationStationUi` 用自己的 inspect 订阅（不替换工坊订阅）在选中校准台时打开 DSPCore 窗口；显示供电/电网供给/进度/累计完成、储物仓分类摘要、分页储物仓、随机+α/β/γ/δ 五个模板按钮；原生 TWK02 未解锁时除随机外置灰并在模板状态显示中文原因，调用 `EngineHost.SelectCalibrationTemplate`。`CalibrationStationComponent` 增只读 `GetStorageComponent`/`TryGetForEntity`。**对照目标**：UI 入口/只读摘要已有；未验证点击、开窗、按钮锁定表现、模板切换、与游戏原生窗口的关闭顺序。
- **TW01/TW02 25% 接入自动周期（Wave 4）**：`WorkshopTalentPolicy` 定稿下限 `MinTimePct=MinPowerPct=25%`，TW01 每级 4%、TW02 每级 5%，先取保底百分比再向下取整，正基础值至少 1 tick / 1 kW。`AlchemyAutoCycleEngine.Advance`、`AlchemyWorkshopComponent.TickAutoCycle`、`AttachPowerConsumer` 使用有效值；保留 `AutoCycleRequiredTicks`/`AutoCyclePower` 基础字段并新增 `EffectiveCycleRequiredTicks`/`EffectiveCyclePower`；界面摘要与进度用有效值。Core 测试覆盖 5→4 tick、500→375 kW、1000 在 99 级下限 250、1 tick/1 kW 保底；手动 `AlchemyWorkshopEngine.Execute` 在 TW01/TW02 下品质/特性/产出/消耗不变。**未验证**：真实工坊自动 tick、供电、自动方案捕获/重放与 TW 相互作用、保存进度 4 的单位显示。
- **A 阶段 `AlchemyRecipeCatalog`（Wave 4）**：新 Core 目录共 31 条工程草稿：28 条凭证（3 启明灵露 + 9 星契 + 9 冠冕 + 7 炼金 K）+ 2 条中间物（中和剂、五色精华草稿）+ 1 条触媒（调律催化剂草稿）；每条含 `RecipeKey/OutputItemId/NameZh/Category/PanelTemplate/BaseMaterialSlots/BaseCycleTicks/BaseCyclePower/CatalystBonus/RequiredFixedInputs/RequiresQualityCap999/RequiresPrismResearch/NoteZh` 等字段，全部 3×3 有效盘面（部分带 hint）；9 冠冕全部 `RequiresQualityCap999` 且禁 Boss 源质/特性核；TWK02 需校准棱镜研究；TAK02 固定 `carrier.elite.echo×1 + carrier.elite.crystal×1`；查找与 `TryValidateUse` 含固定投入“存活盘面片”核对。Core 测试覆盖计数/键唯一/3+9+9+7/政策/固定投入/门槛/冠冕 Boss 禁用。**边界**：A 阶段仅目录+页面，不注册原生制造台配方；B 阶段 28 条 B 过渡配方未改；3 条基础草稿产物 `alchemy.base.*` 尚未登记为可持有物品，只能留在自管库存；固定投入与冠冕 Boss 禁用是目录/工坊 UI 的预校验，引擎没有全局配方约束；未在游戏内实际调合。
- **双视图工坊 UI（Wave 4）**：`AtelierWorkshopUi.cs`（新 partial `AtelierWorkshopWorkbenchUi.cs`）：保留原公开 `Configure`/`SummaryText`/`ListSourceCount`/`EnsureInspectHook`/`OnInspecteeChange`/`Show`/`CloseWindow`/`IsOpen`/`WindowForTest` 和 6 个库存按钮；顶部切换“库存与存取/调合工作台”。工作台：配方/可用材料分页（锁定原因中文）、3×3 棋盘（点击放置、旋转 90°、镜像、仅清重叠格、撤销、清空、选择模式）、TK01 循环调律、TK02 星结、TK03 额外槽、特性（最多 3，TAK01 解锁 4，仅存活材料可选）、触媒开关、只读实时预览（真实库存克隆调用 `AlchemyWorkshopEngine.Execute`，显示 QOut/QualityCap、最终特性、融合次数/深度上限、额外/总产出、错误与校验错误）、执行手动（`ExecuteManual`）、保存并启用自动方案（TWK01 门控、`Capture`+`ArmAutoScheme`）、停止自动（`AtelierWorkshopActions.DisarmAuto`）。**边界**：仅编译；无渲染/点击/窗口尺寸/分页布局实测；材料片形（润泽单格、凝晶竖二、回响竖三、星华 L 三、极萃/首领十字、普通单格）是工程草稿；触媒为开关+草稿加成，不消耗实际触媒物品；基础槽/TK01/TK02/TK03 由引擎校验，但 UI 始终按 3×3 工作；无自动方案捕获后的真实重放验证。
- **红线与总边界**：BepInEx 5 + DSPCore 0.3.0 only；未引入 CommonAPI/LDBTool 业务 API；未写 `inc`/`DSPQualitySystem`；未新增或改动敌怪 mutator，保留 `dot.dsp.mutators` 硬依赖；旧 206 科技替换、新档兼容逻辑保留；AIC2 尾部追加 `pendingLootItems`/`completedMilestoneKeys` 仅代码编译，未做跨进程游戏存读；全部 `Debug.*` 默认 false。**本轮验证上限 = Core 989/0 + Release 0 警告 0 错误（`BUILD_AND_TEST_OK`）**；Waves 1–4 没有 `DSPGAME.exe` 运行结论，不能写成可玩/已实机验收。

## 2026-12-29 Waves 1–4 实机验收增量（DSP 0.10.35.29642 + DSPCore 0.3.0）

- **结论层级**：已完成真实游戏启动、新黑雾档 `test_ai_v1` 创建与重载、5 项实机缺陷修复、5 张 UI/图标截图核对、Batch A 内置自检、跨进程装备存读往返与正常模式回归（详见 `docs/CURRENT_IMPLEMENTATION_STATUS.md` `AL` 节与 `PROGRESS.md` 顶部）。Core **989/0**、Release **0 警告 / 0 错误**、部署 SHA256 `5C633667D57EF9A526190477EF587D624BCD22E784A5540A7439C136C4924CE9` / `B07D3CCA1CA980A7075F56E23EFF4969E81B437B056B95BC0D49E4DF8B9C6449`。
- **关键实机修复（防偏移与兼容）**：① DSPCore 0.3.0 `RegisterCommand`（22 处）与 `RegisterComponentForItem`（2 处）改传本地键；② `OldTechReplacement` 保留 206 旧机甲科技 `UnlockValues`（仍清空 `UnlockFunctions`）兼容原版 `GameHistoryData.Import` 2701..2706；③ 补齐 3 个 DSPCore 窗口共 9 处缺失 `.At(row, col)`；④ 装备窗口热键 `F8 → F7` 避让硬依赖 `DSPMutators`。
- **实机已对照通过**：新档 `COMPATIBLE 221/221`、旧 206 科技隐藏且 41 个天赋图标清晰、合成器 `炼金工房` 页签正常、`F7` 五槽装备窗与机甲窗「装备」按钮入口正常、主菜单演示击杀走通 `TalentExperience`、跨进程装备持久化与 `MechaStatBridge` 基线恢复（`equipped=5, gearBonuses=10, effective=2, capOk=True`）、`EquipmentBackendTest`/`EquipmentEffectiveTest`/`TalentMilestoneTest`/`LootBackendTest`/`QualityCap999Test`/`VoucherBRegistrationTest`/`AlchemyWorkshopAutoTest` 全 `PASS`、`AlchemyWorkshopUiPreview` 正常开关并 `closed-clean`、正常模式回归 PID 26504 零 `Atelier-Icarus`/`DSPCore` 报错。
- **仍存差距/未验项**：工坊「调合工作台」页签画面与 3×3 棋盘点击未留图（错失 30s 预览窗口）；`AlchemyWorkshopUiTest` 需脱离并发自检单跑确认 `legacyOk=True`；校准台需在有电网存档中复跑 `LiveSelfTest`/`TierMatrix` 并实机打开 `CalibrationStationUi`；自然黑雾战斗掉落与精英/Boss 归类、戴森球 25–100% 里程碑发件、实战受击护盾/减伤与机甲窗「装备」按钮轻微重叠关闭 `X` 仍待后续轮次闭环。

## 2027-01-01 Waves A–C 实机验收与差距收口增量（Core 1034/0 + Release 0 警告 0 错误 + TESTMD 零污染）

- **构建与部署指纹**：`Atelier-Icarus.dll` `5,655,040` B SHA256 `0394C03629D4C04E60FB85ECDDF51587E926E21439F7129875E963B7F37731CE`；`Atelier-Icarus.Core.dll` `194,560` B SHA256 `65E8D1A8176602F0C156BBD347C28B94E7C2333F95EE9CB5542B3C819591BB5D`；Thunderstore 包 `dist/Atelier-Icarus-0.7.0.zip` `4,437,709` B SHA256 `9D503DC5564C67E54C430FD0F1366972801FDC4301385D853AA34A295109D18C`。
- **对照已收口**：
  - **双建筑 3D 模型与着色器适配**：`calibration_cauldron.dspm`（10,459 顶点）与 `alchemy_workshop.dspm`（10,139 顶点）均已实机应用，完成法线 `a=r`、`_MS_Tex` `g=b=0`、`_Color=white`、`ENABLE_VERTA` 禁用及 `lodDistances` 补齐，工坊白昼截图显著提亮（`verify_20270101_workshop_3d_day_a/b.png`）。仍保留：`PBR Standard Storage` 缺 `_EmissionColor` 且金属拱顶偏暗，计划切至非 Storage `PBR Standard` 并补拍校准台新材质图。
  - **Seedream 5.5 专属图标**：5 张（2 建筑 + 3 基础物）全部通过 DSH 生成并目检（`doubao-seedream-5-5-261028`），双建筑图标已接入原型并在合成器可见。
  - **UI P0 修复与交互验收**：`UIMechaWindow`「装备」按钮移至 `(-108,-14)` 消除与关闭 `X` 重叠；调合工作台布局修复并实测真实点击旋转/镜像/放置/手动调合成功（`Q=90/100`）；单开 `AlchemyWorkshopUiSelfTest` PASS（`legacyOk=True`）。
  - **39 个战斗关键天赋**：`CombatKeyEffects.cs` / `CombatKeyRuntime.cs` 完整映射全部 39 个规范战斗关键节点 ID 并接入 `MechaStatBridge` / `CombatPatches`，实机 `CombatKeyTest PASS`（仍保留高强度自然黑雾受击/特效验收）。
  - **7 项实测黑雾原型映射与里程碑**：`DarkFogKillPolicy.RegisterDefaultVerifiedDsp01035Prototypes()` 固化 7 项实测 `LDB.enemies` 原型（`Boss`: `8101`,`8120`；`Elite`: `8111`,`8112`,`8116`,`8119`,`8130`）；`LootBackendTest` / `TalentMilestoneTest` 均实机 PASS（自然长期黑雾战斗与里程碑发件仍待实测）。
  - **`alchemy.base.*` 物品化与真实触媒**：`items=241/241`（`9766` 中和剂 @ `3901`、`11415` 五色精华 @ `3902`、`11386` 调律催化剂 @ `3903`，均 `iconRenderable=true`）；调合开启触媒时真实消耗 1 件 `alchemy.base.tuning-catalyst`；不伪造 A 阶段中间物手搓配方（31 条 A 阶段配方数值/片形定稿与 28 条凭证迁移待下阶段完成）。
  - **`en-US` 双语与发布打包**：4 个 DSPCore UI 文件双语键核查无缺失；Thunderstore 脚手架与打包脚本完成。
  - **跨 MOD 科技树避让（待下阶段实施）**：已定位 `TESTMD` 6 组碰撞源自第三方 `Mechanical Dawn` 科技 `3993`/`3994`（原版零碰撞）；后续按用户决议**以 Mechanical Dawn 为主，在本 MOD 侧调整坐标避让**。
- **纯净回归与零污染**：PID `3448` 正常模式回归 `items=241`、`verifiedProtos registered=7`、`COMPATIBLE ownedNativeStates=221/221`、0 自测/预览日志、0 `Atelier-Icarus`/`DSPCore` 错误；`TESTMD` 三文件零改写，`DSPGAME=0`，全 `Debug.*=false`。

## 2027-01-01 Phases 2–4 对照收口增量（Core 1043/0 + Release 0 警告 0 错误 + TESTMD 零污染）

- **3D 建筑升级**：`alchemy_workshop`（`11,455` 顶点）与 `calibration_cauldron`（`11,811` 顶点）切换至非 Storage `PBR Standard Black Vertex Rotate`，并补充几何细节与明亮户外 PBR；4 张白昼实拍目检通过。
- **A 阶段 31 配方与片形定稿**：`AlchemyRecipeCatalog` 全部正式化并配置主题 3×3 提示板，`AlchemyPieceCatalog` 覆盖 3 项 `alchemy.base.*` 星标多格片形与 8 项暗雾载体，工作台零“草稿”文案。
- **跨 MOD 科技树避让**：以 `Mechanical Dawn` 为主下移天赋区 `-28f`（`Y=-62..-126.32`），实机验证 `page1VisibleTechs=325; page1CollisionPairs=0; page1MinDistance=2.6`。
- **黑雾战斗与主动技能闭环**：`CombatKeyRuntime.TryActivateSkill`、`Alt+1..5` 热键、`combat-activate-skill` 命令、`DarkFogCombatLiveSelfTest`（4 技能激活/冷却/永恒壁垒免疫 + `8128`/`8111`/`8101` 击杀掉落与去重 + Ocean 里程碑发件）及 `CombatKeyTest` 全部实机 PASS；`TESTMD` 零污染回归（PID `28396`）通过。
- **最终产物**：`Atelier-Icarus.dll` `5,744,640` B `EB47523C22A25CED56E9076D8A90A1C2D562852A3EC70F977CF206C9B1E9DE61`；`Atelier-Icarus.Core.dll` `196,608` B `F5E5FA7CB088F3019820AB55175481F79A9F788A1340DEA78419B3194B4B3871`；`dist/Atelier-Icarus-0.7.0.zip` `4,399,818` B `C752F22B907C96477A42466515AE6AF58C7D86E8B25E66E5DB6D15AB2B6DA8EB`。

## 2027-01-01 Phase 5 实机验收增量（Core 1058/0 + Release 0 警告 0 错误 + TESTMD 零污染）

- **已关闭缺口**：
  - **多星工厂全量 tick 与真实分拣器压测**：`Plugin.Update()` 全量遍历 `GameMain.data.factories` 驱动工坊/校准釜，修复 `MpfSurface` 单位向量加偏移与无风行星选星问题；`TESTMD` 双星（`#103` Ocean + `#106` Desert）+ 真实分拣器链路 `409 ticks / 6.95s` PASS（归档 `docs/runtime-phase5-multiplanet-20270101.log`）。
  - **黑雾实战**：真实地面基地战 `realKills=31`（30 普通 + 1 基地核心）、`xpDelta=155`（`level 1→2`）、`hive.first.Ocean`、`lootDelivered=11`、`skillsActivated=4`（配 `UIRealtimeTip.Popup`）；如实标注 `realShieldHits=0` 系 `sandbox=true` + 永恒壁垒免疫所致，护盾/减伤/致死保护由 Phase 4 `CombatKeyTest PASS` 覆盖（归档 `docs/runtime-phase5-realcombat-20270101.log`，截图 `docs/verify_20270101_p5_darkfog_combat.png`）。
  - **B→A 凭证全面迁移**：28 条 B 阶段制造台凭证下线（`bStageRecipes=0`、合成器 `17/17`、0 重复），保留 `#9219`/`#9220` 与 221 项原生科技兼容，`VoucherTransitionCatalog` 标 `[Obsolete]`，新增 5 种原版基础矿材（元素码对齐 `4/1/3/2/5`）与「存入基础矿材」按钮；`VoucherBRegistrationTest` 与 `CalibrationPrismResearchTest` 均实机 PASS（归档 `docs/runtime-phase5-vouchermigration-20270101.log`，截图 `docs/verify_20270101_p5_replicator_migrated.png`）。偏移矩阵全部关闭（见 `docs/VOUCHER_B_FIRST_DEVIATION_PLAN_v1.3.md` §13）。
  - **3D 建筑动画与 VFX**：新增 `AtelierBuildingVfxManager.cs`（`[Visuals] EnableBuildingVfx=true`，`180 m` 剔除，零碰撞体，安全回退 `Sprites/Default`），双建筑实机多帧目检通过且 `vfxRigsEnd=0`（归档 `docs/runtime-phase5-vfx-20270101.log`，截图 `docs/verify_20270101_p5_{workshop,cauldron}_vfx_*.png`）。
- **待用户审阅 / 按要求暂缓**：
  - **天赋树节点与数值审阅**：已产出完整 [TALENT_TREE_REVIEW.md](TALENT_TREE_REVIEW.md)（全部 219 节点 + 2 项独立科技 + 5 项差异 + 8 项决策清单），待用户拍板。
  - **科技树图标重绘**：按用户要求**暂缓**（未调用 Seedream）。
- **最终产物指纹（Release == Deployed，DSP `0.10.35.29659`）**：`Atelier-Icarus.dll` `5,789,696` B `EBAB3619DF447AB22D42B47F88DD216232F09345B8681984799F9DC54D870065`；`Atelier-Icarus.Core.dll` `199,168` B `3D2B5B839537C3EAA149BA592610EDCAD3E91CB42C8F6B847886AFC0BF2A4266`；`dist/Atelier-Icarus-0.7.0.zip` `4,421,313` B `D00925CB57F3E62F46B58316FE1ED086AD1A7095BF6CA8AA819DF806DF8B4A43`。

## 2027-01-02 天赋树 v2 重构增量对照（仅代码 + Core 999/0 + Release 0 警告 0 错误；未启动 DSPGAME.exe）

> **证据等级先行：** 本节“已完成”仅指源码合并至本地 `main`（`edc046b`）、Release 编译 `0 警告 / 0 错误` 且 Core 测试 `999/0` 通过，外加图标清单与坐标数学核验。**按用户要求未部署游戏、未启动 `DSPGAME.exe`、未重打包发布包。** Phase 5（2027-01-01）仍为最新实机对照基线。

- **已按 v2 方案收口（代码与离线验证）**：
  - 节点规模与布局：`219+2` 精简为 **`143+2=145`**（`fire 39`/`survival 39`/`mobility 40` [枢机树]/`alchemy 25`；`98` 普通 + `37` 关键 + `8` 无限）；无主之地从上到下 `page=1` 坐标核验 `maxY=-62.0`、`minDist=2.6`、0 碰撞；20 个位移天赋全部移除；28 条 A 阶段凭证 `ItemId` 100% 保留。
  - 经济与无限等级：消除 50 级上限（`MaximumLevel=100000`、`long` 防溢出 XP 曲线）、分级击杀 XP（`+5`/`+30`/`+250`）与科技 XP（含原版无限 `+100`）；`TalentPointStack=1000`；8 个无限/巅峰节点显式 `LevelCoef1=0, LevelCoef2=0`（恒定 `1` 点/级）；普通上限统一 `3`（装备最多 `+3`→`6`，关键/无限零装备加成）。
  - `INF-M3` 定制调整：`MaxLevel=40`，枢机树投入 `≥12` 点即可（无专精/R15 锁）；`constructionModule.droneCount` 硬封顶 **`128`**、`+5 m/s/级`、`+1` 连建每 `4` 级。
  - 数值追平原版：三层公式 + `Mecha` & `GameHistoryData` 双基线可逆写回（含全局 `kinetic/energy/blast/magneticDamageScale`、`globalHpEnhancement`、`constructionDroneSpeed/Movement`、`autoReconstructSpeed`、`combatDrone*Ratio`/`combatShip*Ratio` 与 `FleetMultiplier`、`ground/spaceFleetPortCount`、动态 12 舰队扩容与导出缩回）。
  - 关键节点与炼金联动：30 个战斗关键节点全量重构（`Alt+1..4` 主动技、`BarrageFlood=CK-fire-15-1`、`CK-survival-15-2 机械降神` 最多 128 架空闲建设无人机合批 `8~12` 道激光）；`#9219` 需 `TW05 ≥ 1`、`INF-A1` 需 `#9219`（`+4` 品质/级 + `+10%` TW04 批次/级，接入 `AlchemyAutomation.cs`）。
  - 图标与艺术绑定：新增 20 张 Seedream 5.5 图标，`tech-icons-map.json` `61/61 complete`，`TalentArtBindings.Generated.cs` 按 143 个 v2 节点重生成。
  - 红线合规：`OldTechReplacement.cs` 未动、`warpStorage` 0 代码引用、`TechState.curLevel` 0 装备写入、全部 `Debug.*` 布尔默认 `false`。
- **尚未验证（暂缓实机）**：未实机检查 `145` 节点 UI 渲染与连线、20 张新图标实机清晰度、128 无人机合批激光帧率、12 舰队动态扩容与导出/导入基线往返、Lv.`50+` 无限升级、`INF-M3`/`INF-A1` 与 30 个关键节点真实战斗表现。
- **未部署 Release 产物指纹**：`Atelier-Icarus.dll` `6,101,504` B `2DADEA7BD40538F467E3EBF12DF5A9898A4B4DDEA13950555317F0AF6CD14348`；`Atelier-Icarus.Core.dll` `202,752` B `6D668E3C528F9F4CB8252DBF8317A0AB1418252A377D43BDDB8958F9F1628B57`。
