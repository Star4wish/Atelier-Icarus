# 天赋系统修正案 v1.2：原生多级科技、天赋点物品与装备临时越级

> 日期：2026-12-19。依据用户最新直接指示；覆盖v1.1中与本文冲突的“TalentPoints内部钱包/自绘F9面板/装备最多把有效等级夹到6”等实现方向。原始v1.1的数值效果、装备只加战斗普通、炼金不吃装备、关键节点不耗普通点、旧档不支持零折算、三类Boss掉落互斥等未冲突规则继续有效。

## 1. 用户拍板的新核心模型

1. **天赋点是可消耗的普通物品，不是插件自管的抽象货币。** 升级/里程碑在固定事件定量发给玩家背包；研究天赋科技时由原生手动研究消耗。
2. **每个天赋都是原版科技页「升级」标签中的原生科技节点。** 玩家直接在科技树/列表中手动研究/逐级升级，不打开Atelier独立窗口，不在F9浮层里点加点。
3. **普通多级节点使用原生可重复研究的多级科技。** 研究等级低封顶（默认5级；个别节点可按正式表更低），每完成一级消耗1件天赋点物品，逐级提高基础等级。游戏原生`TechState.curLevel/maxLevel`持有基础研究等级。
4. **关键节点使用一次性原生科技**（MaxLevel=1），手动机师研究消耗对应关键凭证物品1件，不消耗普通天赋点；前置/专精/凭证排除仍按原规则。
5. **装备加成与“天赋加点加成”等不写入科技存档等级。** 它们是对节点的临时等级增量；`baseRank=TechState.curLevel`，`effectiveRank=baseRank+temporaryBonus`。**装备可使已研究的战斗普通节点临时超过科技MaxLevel**：例如MaxLevel=5、装备+2→有效7；卸下回5。加成来源消失回基础等级，不消耗/赠送科技等级，不烤入存档。
6. **隐藏/替换原版加成科技，新号段承载全部天赋。** 新档中旧206项机甲加成科技不再提供旧效果；兼容安全时隐藏原版科技树，用不冲突的新科技ID段承载全部219节点；必须验证原版科研队列/解锁函数/前置界面与新科技不冲突。

## 2. 物品与发放规则

- 暂定稳定键 `talent.point`，显示名“天赋点”，普通固定可堆叠物品（建议堆叠100，数量无动态品质/特性/inc）。这是实现命名，不是原始定稿既有ID；注册时须避免与现有238物品冲突并更新内容总数/图标映射/验证。
- 新档初始等级1一次性发给1件（延续v1.1初始1点/已验证的新档初始化时机），此后：
  - 机甲等级每提升1级发1件；
  - 跨过5、10、15、20、25、30、35、40、45、50级时额外发2件；
  - 设计可验证等级线共1+49+20=70件；里程碑按已明确规则发对应件数（当前已知9件，差1件来源仍待原始明细，不臆造）；总设计上限80件。
- 发件必须按事件/等级幂等：重复加载、同一等级事件重复上报不再发；新档初始、跨级可补差旧账本（沿用Core等级/里程碑事件逻辑），但实际发入背包/防满包待领队列属新实现，不能再只写`PluginSaveState.talentPoints`。
- 关键凭证（28种中的战斗/炼金凭证）保持普通物品，不因新科技模型改成抽象计数；关键科技原生`Items`使用对应凭证ID。

## 3. 原版手动研究参数（目标游戏0.10.35已查证）

目标游戏反编译参考确认：

- `MechaLab.Update`从玩家背包取`TechProto.Items`，按`ItemPoints`推进当前科技hash并消耗物品；`IsLabTech=false`的科技不走实验室矩阵研究，由机师手动研究队列完成。
- 原版初始科技例：`Tech 1001` `Items=[1202] ItemPoints=[30] HashNeeded=1200`，每tick约消耗1件；`1200×30/3600=10`件，对应早期“消耗10个线圈”模型。
- 因此**不注册自定义研究矩阵，不用实验室/矩阵物品**。
- 普通天赋节点原型参数：`IsLabTech=false`，`HashNeeded=120`，`Items=[talent.point runtimeId]`，`ItemPoints=[30]`，`Level=0`，`MaxLevel=该节点封顶（默认5）`，`LevelCoef1/2`按需要设置使每级同价；每次约一个机师研究消耗1件→升1级，直到MaxLevel完成后原生`unlocked=true/curLevel=MaxLevel`。是否一tick完成、能量消耗/科技速度影响需实机日志确认后调参；数值可低但不写0导致绕过消耗。
- 关键天赋原型参数：`IsLabTech=false`，`HashNeeded=120`，`Items=[对应凭证runtimeId]`，`ItemPoints=[30]`，`Level=0`，`MaxLevel=1`。
- 原生研究队列/入队验证只依赖`PreTechs/PreTechsImplicit`的解锁条件及背包取料；行列门槛、分支专精锁定、同分支星契累计、关键不扣点等必须用科技前置/有效条件及受控补丁保持，不能因为换成科技就放宽原规则。

## 4. 科技节点映射、号段、名称/图标

- 节点身份以`TalentArtBindings.Generated.cs`的**219个canonical NodeId**为准：战斗156普通+39关键，炼金17普通+7关键。禁止再用“任意`combat.fire.*`字符串即合法节点”的Core正则宽松校验；v0.7自检用r06.c0等只是合法子集，未覆盖全表。
- 暂定新科技号段 **9000–9218**（219个连续ID，当前运行环境快照原版+其他MOD最大techId=6106，9000段未占用；注册前再按真实DSPCore稳定ID分配/冲突检查确认）。以canonical顺序建立`NodeId↔TechId↔StableKey`生成清单，不手抄漂移。
- 每个科技名称优先原版节点中文名（如“火控校准”“聚焦透镜”），描述写真实效果/每级数值与当前等级；图标绑定现有219节点Seedream科技主题图（可按原v1.1 fan-out复用图标，不伪称219张独立原画）。
- 坐标布局：科技树/列表自上而下呈现天赋路径。DSP `TechProto.Position`是2D，需按每个分支/层级生成列与行（例如row1顶部向下递增，列区分专精/分支）；具体坐标、连线、控件可读性实机Screenshot验证。目标入口为原版科技页「升级」`TechPage.Upgrade`。
- 关键行/专精分支的显示与锁定遵循1.1 §5；新号段与原版旧科技隐藏策略先做Spike并截图，不先大规模覆盖全部数据。

## 5. 等级计算（修正v0.7的min6错误）

- `baseRank(node) = native TechState(node.TechId).curLevel`（0..MaxLevel）。
- 对**已研究≥1级**的战斗普通节点：`effectiveRank = min(MaxLevel, baseRank) + min(3, gearBonusTotal)`（装备合计仍按v1.1原定稿上限+3；如用户另有新数再改）。例：MaxLevel=5、base5、装备+2→7；base1、装备+2→3；卸下→5/1。
- 未研究节点`base=0`：有效等级0，装备不能免费激活节点。
- 炼金普通节点：`effective=baseRank`，不吃装备；关键节点为是否解锁的0/1，不吃装备不加点。
- “天赋加点加成/临时等级增量”单独建来源账本`temporaryBonus`，不写回TechState；来源可为装备或其他规则允许的临时增益。必须可见地解释越界来源与移除回退。
- 原生科技`MaxLevel`只限制基础研究等级；不要通过修改原生curLevel来展示装备加成，也不要让装备在卸下时减基础等级或导致科技锁定丢失。

## 6. 与旧原型的关系

- `PrototypeUpgradePanel`（F9 IMGUI）、`talent.allocate`、`talent.combat.allocate`、`talent.reset`、`talent.level`、`talent.milestone`、`PluginSaveState.talentPoints`及直接改`NormalRanks`的后端模型属于v0.7过渡/开发测试，**在新主路径中降级/停用/淘汰**；不得再作为玩家主玩法证据。
- 应保留的资产：Core数值/规则表、219图标/名称绑定、输入校验思想、持久化幂等经验、校准/掉落/装备后端。需新增迁移/版本：旧原型AIC2测试档不支持作为新天赋科技档；新模型应以原版`GameHistoryData.techStates`为等级真相+独立插件账本只记发点幂等/未领取/临时增量来源，避免两套等级冲突。
- UI验收从“F9原型可点”转为：**真实新档→原版科技树→升级标签→看到原生天赋节点→消耗背包天赋点手动研究→原生curLevel提升→效果读取effectiveRank（含装备越级）→存读恢复**。

## 7. 分期最小实机闭环（下一轮即执行）

1. **文档/规格**：本修正案+对照矩阵更新（已完成首稿）。
2. **注册Spike**：新增`talent.point`物品（暂不入238原内容表，独立GUID/ID）；注册原生1–2个升级科技（例如`TW04` MaxLevel=5/`TK?`或一个一星关键），新号段，不隐藏旧科技；实机Dump验证`FindTech`、`IsLabTech=false`、MaxLevel/Items正确、原版科技页升级标签可见。
3. **手动研究实机**：通过原版UI真实消耗1件背包天赋点研究一次→`curLevel+1`、物品-1；重复至MaxLevel；多级科技逐级消耗。失败不可绕过说明真实UI入口/位置，不用Interop直接改curLevel伪造UI研究成功。
4. **装备越级**：Core规则先改为base+gear不再夹6，含Max=5+gear+2=7；后端来源账本/装备测试；再接效果读取。
5. **发点物品化**：真实等级事件发物品、幂等/未领取；初始1件新档。
6. **全量映射/旧科技隐藏/四分支布局/UI截图/回归**：在Spike通过后铺开。

## 8. 仍需确认/不能臆造

- 旧206项科技具体列表及隐藏后原版科技树是否允许全量新号段正常展示、节点连线/前置、手动研究按钮是否正常；先Spike。
- 装备总加成上限+3沿用旧定稿；用户仅强调可越科技封顶。若需其它上限请直接改本行。
- 普通节点基础封顶默认5（用户示例），原v1.1数值表逐节点最大3；新案以5为默认，个别节点若设计表另有更小值以表为准。
- 天赋点物品最终中文名/图标/堆叠/描述为暂定；不改变“固定普通可堆叠物品”语义。
- 原始数值效果、XP曲线、里程碑缺1点、完整炼金数值仍不以新案名义补造。


## 9. 第62轮开发记录：文档先行 + 原生注册Spike
- 实现：`AtelierTalentTechRegistration`注册`talent.point`及`talent-tw04`；`Plugin.Awake`挂接注册/PostLoad诊断；F9默认与当前cfg均false。
- 实机日志`docs/runtime-talent-tech-spike-v1.2.log`：`itemKey=talent.point#9139;techKey=talent-tw04#9000;page=1;labTech=False;level=0;maxLevel=5;hashNeeded=120;items=[9139];itemPoints=[30];published=True;hidden=False;name=分装增效`；自身Warning/Error=0。
- 真实界面：T打开原版科技页；前景切换「升级」标签成功；`docs/v1.2-native-tech-vanilla-technology-tab.png`、`docs/v1.2-native-tech-upgrade-tab-spike.png`。完整归档`LogOutput-20261219_224015-final-pid8960.log`。**未在首屏找到TW04，也未实机完成手动研究**；不可宣称玩家可用天赋。
- Core `TalentTechPolicy`规则测试：封顶5+装备2→7、卸装5、装备贡献≤3、未研究0、炼金不吃装备；全部493/0通过。
- 最终Release/部署：DLL2,269,184B `79AFEE4B342603961ECD50D42A994FBBAF14246D1E56495DD4B90AA20D7DCFF3`；Core63,488B `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`。
- 当前测试存档保持上一轮测试污染（points0/Fire1旧字段）；本轮未发新物品/未研究，旧字段在新主路径中应忽略，不能将存档视为干净v1.2验收档。


## 10. 第63轮/Goal Round51：真实背包发件探测结果（未达研究成功，审计保留）
- 新增Debug-only `TalentTechSpikeSeed`（默认false，向真实package AddItem 1件talent.point，不修改TechState）及只读`ObserveTalentTechSpike`日志。首次配置重复键导致false忽略true，修正重复后重启PID42392。
- 实机日志`docs/runtime-talent-tech-manual-seed-v1.2.log`：原生proto正确；`SEED added=1 itemId=9139 inventoryCount=1`；之后`curLevel=0 maxLevel=0 hashNeeded=6000000 inventoryCount=1`（旧测试档techStates缺新科技，占位）→`curLevel=0 maxLevel=5 unlocked=False hashUploaded=0 hashNeeded=120 inventoryCount=0`。**背包物品消失但curLevel/hashUploaded均未提升**；未启动实际手动研究成功。可能是MechaLab内部itemPoints缓存、旧档保存状态或其它游戏逻辑，不判规则失败/通过。
- 原生T界面打开后仍先显示科技页，上一轮已证切换升级标签；本轮没有定位TW04、没有点击研究按钮、没有验证无物品拒绝/五级封顶，不能宣称玩家可用。旧测试档不支持新档科技列表的完整初始化，下一轮必须用真正新档（或新档启动后创建的干净验收档）测试。
- 发件后未清理背包（已自然消失但MechaLab缓冲可能保留），该旧测试档继续视为污染且不可作干净v1.2验收档。开关恢复false，所有Debug selftest true计数0，游戏已清洁停止。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,271,232 bytes SHA256 `109927A9A7B9E9E65536EE9E8E9FC8723453868DA2024810382465407BE300FE`；Core63,488B `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误；归档`LogOutput-20261219_230328-final-pid42392.log`。


## 11. 第64–65轮/Goal Round52–53：布局迁移与稳定发件诊断（手动研究仍未完成）
- 只读定位：`MechaLab.AutoManage/ManageSupply`当前/队列非lab科技时从背包取Items缓存到`itemPoints`(×3600)。旧档过早SEED出现物品消失实际是**存档加载后段重置背包**，非研究消费：后段`currentTech=0 queue=[] labPoints9139=0 inventory0`且TechState从占位变max5/hash120。
- 将Seed守卫提高到`gameTick>3600`、运行稳定后发件成功且连续观察保持`inventoryCount=1 curLevel0 max5 hash0 currentTech0 queue[] labPoints0`，证明没有自动消耗/扣一级。
- **真实标签导航确认**：TW04`Position(9,10)`与原版升级页节点区重叠/处于视野；经持久化诊断坐标改`(9,33)`（原版升级页空行，位于可见y29机甲核心与y37宇宙探索之间）最终部署。`dev-loop click -Foreground` 360,45 实机切到升级标签成功并见原版深色节点网格截图`docs/v1.2-native-tech-upgrade-tab-confirmed.png`；该截图为迁至(9,33)前，**新坐标节点实机截图仍缺**。
- 重启后未发件，旧测试档稳定仅缺省`max0/hash6000000/inventory0`，上轮发件未随旧测试档保留，故没有再次完成真实手动研究点击。原生手动研究成功仍未验证。需真正新建存档后做，旧档不适合作为新v1.2天赋验收档。
- 最终Release/部署一致：DLL2,272,256B `FA587EB3A6023A96C56E3D8B939CAFF2B977919E9A3991FE33A3A48A03E0C840`；Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误；Seed/F9/所有Debug tests false，游戏已停；归档`LogOutput-20261219_235939-final-pid40868.log`。


## 12. 第66轮 / Goal Round54：TW04原生节点可见性通过；战斗手动研究仍未通过
- 默认关闭`TalentTechSpikeSeed`在稳定旧测试档缺`techStates[9000]`时补建**零进度**原生`TechState(false, Level0, MaxLevel5, hashUploaded0, hashNeeded120, uPoint0)`并真实`package.AddItem(9139,1)`；此操作只是旧不支持档的测试初始化模拟，不写等级/不让研究成功。背包满时测试临时size+4，观察器原计划研究成功且缓冲清空后恢复；本轮未进入该恢复条件。
- **已实机确认**：PID16472关闭Seed？实际seed true本轮；原生`Upgrade`标签可显示TW04`分装增效`卡片（图标/中文名）位于原版节点行间；截图`docs/v1.2-native-tw04-visible-crop.png`、全屏`docs/v1.2-native-tw04-visible-upgrade-v1.2.png`。实机观察`curLevel0/maxLevel5/hashUploaded0/hashNeeded120/inventoryCount1/currentTech0/labPoints0/researchPower360000`，证明完整原生状态与真实背包天赋点可共存。
- CUA第一次点击产生视图平移/节点放大；第二次CUA窗口消息及dev-loop前景物理点击节点中心后，只观察`inventoryCount1→0/researchPower360000→300000`，仍`currentTech0 queue[] labPoints0 curLevel0 hash0`。未证明节点点击打开研究面板、入队或消耗hash；疑似测试注入物品/加载状态再次规范化移除，不能称手动研究成功。
- 当前最终构建（默认关闭Seed/debug、F9 false）：DLL2,273,792B SHA256 `A34263468E230A3C4CE0E99F0A909F3182A19C456FF4DED70B936DC3F4A0344B`；Core63,488B `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；Core493/0，0警告0错误；归档`LogOutput-20261220_001334-final-pid16472.log`；游戏已停。
- **下一轮必需**：放弃临时AddItem旧档式测试，直接用正常新档流程让发点物品进入正常背包来源，再在原版升级UI点击TW04研究；核对当前插件是否未提供正常发点源（目前仍没有事件发物品），需先实现新档初始1件/升级发件的真实物品路径并在新档验收。


## 13. 第67轮 / Goal Round55：正常初始发点物品与原生一级手动研究 **实机通过**
- 实现真实发件路径：`PluginSaveState.talentPointItemInitialized`进入AIC2尾部（兼容旧记录缺少字段默认false；Reset false）；Update稳定后若progressionInitialized且未发过则向真实背包`AddItem(talent.point,1)`，成功设标记，失败不标记每300tick重试。**不修改curLevel/hash**。
- 实机PID47368启动：`[TalentPointItem] INITIAL-GRANT added=1 itemId=9139 inventoryCount=1 idempotenceMarker=true source=normal-plugin-grant`；原生观测`curLevel=0 maxLevel=5 hashUploaded=0 hashNeeded=120 inventoryCount=1 currentTech=0`。该物品由正常插件初始发件路径进入背包，不是TalentTechSpikeSeed注入。
- 真实原版UI步骤：T打开科技页→前景切`升级`标签（高亮）→点击TW04「分装增效」（节点严格可见且无重叠）→原生详情面板显示“解锁/研究消耗[图标]1/数据量120哈希块/启动”→前景物理点击启动按钮原生坐标`(1205,929)`。
- 实机观察序列（完整归档`LogOutput-20261220_003031-final-pid47368.log`，27,035,681B；提取`docs/runtime-talent-tech-manual-research-v1.2.log`）：启动后`currentTech=9000 queue=[9000]`，`labPoints9139`从570/390/...逐次递减到0，`hashUploaded`101→...→118→120后，最终`curLevel=1 maxLevel=5 unlocked=False hashUploaded=0 hashNeeded=120 inventoryCount=0 currentTech=9000 labPoints9139=0`。约每tick `hashUploaded +2`，`labPoints -60`，对应120哈希消耗3600单位=1件。
- 截图：`docs/v1.2-native-tw04-research-ready-panel.png`（点启动前原生详情/消耗1/120哈希块）；`docs/v1.2-native-tw04-after-research-level1.png`（完成后物品0，面板显示缺少研究材料/进度0/120，左侧手动研究0/1）；原生节点可见`docs/v1.2-native-tw04-visible-upgrade-v1.2.png`。
- 退出保存日志`PluginStateCodec EXPORT initialized=True points=1 level=1`；当前测试存档原生TW04应为curLevel1（保留作后续升至5/读档验收，不能当零进度干净档）。AIC2新增标记已写，但尚未跨进程核对新字段读回不重复发件。
- 最终部署一致：DLL2,274,816 bytes SHA256 `70477E92A620499E7A02DD7848E4072DE84F304AAA562B55D47A3C4F2FF4F077`；Core63,488B `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；Core493/0，0警告0错误；Seed/F9/Debug测试全false；游戏优雅停止归档。
- **已验收范围/限制**：仅TW04单节点1→? 到1级实证；Max5逐级成本/第5级完成`unlocked=true`/重复到上限拒绝/无物品不研究（界面显示缺少材料）尚未完成至5级；只有初始1件，升级再发/每5级额外+2/里程碑仍待物品化。Core TalentTechPolicy越级规则尚未接入原生等级读取/实际效果。全量219映射/旧科技隐藏未做。`currentTech`完成后仍9000但hash0，下一件发入时是否自动继续由原版处理需后续验证。


## 14. 第68轮 / Goal Round56：显式LastExit幂等通过；原生手动连续升至5级但`unlocked=False`待解
- **AIC2/原生读档通过（关键更正）**：第55轮后第一次直接启动回到1级前的自动档并重复发件，是启动加载了旧`_autosave_0`，不是codec失败。强制停止该测试进程保留`_lastexit_`后，用已有`CalibrationStationPersistVerify=true`触发`StartGame(LastExit)`：`IMPORT-DONE initialized=True points=1`，无新`INITIAL-GRANT`，原生观测`curLevel=1 maxLevel=5 hash0/120 inventory0 currentTech=9000 queue[9000]`；证明新`talentPointItemInitialized=true`跨进程保留、初始发件幂等。
- 加Debug-only `TalentTechSpikeGrantCount`（默认1），并修正Seed只在`!_persistVerify || _persistReloadLogged`后执行，避免自动旧档加载期误发；首次未加守卫时4件发在了被LastExit重载覆盖的自动档，未计入。
- 通过真实原版「升级」UI反复点击TW04→启动→原生成就弹窗点确定，实际完成：`curLevel1→2→3→4→5`；每级消耗真实背包点各1件（4件剩余3→2→1→0），每级`hashUploaded`0→120后重置、队列自动清空，玩家需再次手动启动下一级。证据完整归档`LogOutput-20261220_010130-final-pid42872.log`32,700,678B、`docs/runtime-talent-tech-max5-final-v1.2.log`；自身错误0。
- **发现未通过的原生表意问题**：到5级后最终观测`curLevel=5 maxLevel=5 unlocked=False hashUploaded=0 hashNeeded=120 talentPoint inventoryCount=0 currentTech=0 queue=[] labPoints=0`；5秒后仍False。对照目标版`AddTechHash`：仅当开始时`curLevel>=maxLevel`才置`unlocked=true`，从4→5是else自增分支只触发效果不置完成；因此将MaxLevel5直接当“最多研究5次后完成”原版并不自动完成标志。需要下一步核对原版finite tech真实语义/选定方案：例如是否Level/MaxLevel约定应使第5次即进入完成分支，或额外收尾是否合理（不能默默多扣1件）。**不能宣称封顶完成通过**；但已验证五级逐级消耗/curLevel=5均有真实UI证据，且仅消耗4件Debug追加+初始1件=5件。
- 最终构建Release/部署一致：DLL2,274,816B SHA256 `CCFA1AA3394CC996B28B4739E2975F182C2B9A19D4BA4786F6FF1D54D5666C9B`；Core63,488B `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；Core493/0，0警告0错误。Seed/PersistVerify/F9/Debug测试全false（GrantCount仅作默认测试参数4不影响关闭Seed）。游戏已停。
- 当前测试存档TW04=curLevel5/unlockedFalse/库存点0，仍是开发旧档；没有继续验证第6次是否置位/多扣，也无防溢出的上限拒绝实验。下轮先修有限科技封顶语义；发点物品化、全量节点等仍未做。


## 15. 第69轮 / Goal Round57：以原生`curLevel>=MaxLevel`为满级判据；封顶守卫实机通过
- **语义更正**：第56轮把`unlocked=False`当失败的判断不准确。查目标版`UITechNode.UpdateInfoComplete/Update`：显示读`TechState.curLevel`，着色用`TechUnlocked`（unlocked）；`AddTechHash`对MaxLevel>0的逐级研究到最大时走自增 else 分支，`unlocked`仍false，直到下一次研究完成分支才置true。因此对“无限科技式低封顶普通天赋”的满级判据定为`curLevel >= maxLevel`，不要求/不伪造`unlocked=true`；满级显示值是可靠的（实机原版详情右上`等级5`，树卡片`分装增效（5）`）。残余视觉偏差：该原型节点卡不以原版绿色完成色显示，若后续要绿色需受控UI/规则处理，不得绕罚。
- **实机持久化**：显式LastExit恢复`curLevel=5 maxLevel=5 unlocked=False hash0/120 inventory0 currentTech0 queue[] labPoints0`；原版UI显示等级5，点击仍出现蓝色“启动”（原版CanEnqueue对curLevel==max尚允许同数再加导致第6次多扣一份的漏洞）。
- **实现封顶守卫**：新增默认常驻`TalentTechCapPatch`（Harmony Prefix `GameHistoryData.CanEnqueueTech`/`CanEnqueueTechIgnoreFull`），**仅对本MOD登记的OwnedRuntimeTechIds**，当`state.maxLevel>0 && state.curLevel>=state.maxLevel`时返回false；不改原生curLevel/hash/unlocked、不影响其它科技。Awake安装日志`[TalentTechCapPatch] installed owned talent-tech enqueue cap guard`。
- **实机封顶验证（PID13388）**：显式LastExit载入5级/库存0，Debug seed追加4件点（`SEED added=4 inventoryCount=4`）；真实打开升级UI点TW04详情（显示等级5/启动）。实际点击启动后观察器保持`curLevel=5 max=5 inventoryCount=4 currentTech=0 queue=[] labPoints9139=0`无任何新状态；自身Warning/Error=0。证明守卫阻止满级再次入队/不再扣真实天赋点。证据`docs/runtime-talent-tech-cap-guard-v1.2.log`、原始未截断日志`docs/raw-LogOutput-capguard-debug4-unflushed.log.txt`、截图`docs/v1.2-native-tw04-level5-capped-guard.png`。
- **测试档卫生**：验证后为避免将4件Debug点写入磁盘，强制结束PID13388不保存；保留前一次优雅退出的`_lastexit_`（mtime01:16:15，TW04=5级/库存0，AIC2标记true）。全部开关恢复false（Seed、Verify、F9、Debug）。
- 最终部署一致：DLL2,276,352B `A4BCBE677409D4BB16AD8B0BECACCDFA8EF3498E244000925B5A36A718F6532A`；Core `D8E981FAD32B0135E3E23522FC41A72A8F5F931889252152D72E3DBCA90D05F7`；493/0，0警告0错误。
- 已验收范围扩大为：真实正常初始发件幂等持久化；原版UI一级至五级逐级消耗各1件、到手等级5、到顶后守卫阻止第6次不扣料；`unlocked`多级语义不当作失败。仍仅TW04单节点；无全量219/分支/发点经济/关键凭证/旧科技隐藏/装备越级UI。


## 16. 第59轮 / 2026-12-20：等级事件发真实天赋点物品后端实机PASS（PID48872）
- Core `TalentTechPolicy.ItemsForLevelTransition(from,to)`：每跨新等级+1、跨5倍数再+2；1→5=6、1→50=69（加初始1=70）；同/降级0；新增2条测试（其中首版期望算错9，修正为7后全通过），Core测试 **495通过/0失败**。
- AIC2新增尾部字段`talentItemLevel`默认1、`talentPointItemsPending`默认0（兼容旧记录）；不把旧内部`talentPoints`作为新发件钱包。Interop `<guid>:talent.items.level <目标1..50>`受信任事件后端：只升不降/非法拒；把应发件数加入pending，立即向真实背包`AddItem(talent.point runtime#9139)`，成功交付即减pending，满包/部分失败保留pending；Update稳定后每60tick自动重试pending。
- Debug默认false`TalentItemLevelSelfTest`实机日志（完整归档`LogOutput-20261220_022717-final-pid48872.log`3,207,252B；提取`docs/runtime-talent-item-level-grant-v1.2.log`）：
  - 非法目标0拒绝，未改变账本；
  - 1→5：`awardedItems=6;deliveredItems=6;pendingItems=0;inventoryBefore=0;inventoryAfter=6;legacyWalletPoints=0`；
  - 重复5→5：`awardedItems=0;deliveredItems=0;pendingItems=0;inventoryAfter=6`，不重发；
  - 降4拒绝；
  - 5→50：`awardedItems=63;deliveredItems=63;pendingItems=0;inventoryBefore=6;inventoryAfter=69`；总计初始1+69=70件；
  - 整体`TalentItemLevelTest PASS`；finally从真实背包移除69件、恢复`itemLevel=1;pending=0;inventory=0`；随后正常初始发件`INITIAL-GRANT added=1 inventoryCount=1 marker=true`。
- **验收边界**：本次实证事件后端→真实背包发放/幂等/降级拒绝/账本回滚与初始幂等；尚未接真实游戏等级经验/升级事件源（XP曲线与外部事件仍需后续），Interop调用者被信任；满包pending挂起/自动重试分支代码已实现但**未注入满包实机触发**；仅测试单次跳级，不是正常玩家逐步升级实测；未验证新字段跨进程读回。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,286,080B SHA256 `1A1D32C03B6FF88936492A56AC79505A3AC645FDD2C94AADA9985DA604492304`；Core63,488B `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0、0警告0错误。`TalentItemLevelSelfTest=false`、`TalentTechSpikeSeed=false`、``TalentTechSpikeGrantCount`仅数值4但Seed=false不执行；Seed/F9/PersistVerify/全部Debug自检false；游戏停。


## 17. 第60轮 / 2026-12-20：旧机甲206项科技停用后端（DataFinalFixes）实机PASS；升级页视觉替换未取到
- 新增`OldTechReplacement.Apply(ProtoPhaseContext)`由`mod.DataFinalFixes`注册，在所有后期之前对page1、ID范围[2100,9000)且非Owned的科技设置`Published=false; IsHiddenTech=true; UnlockFunctions=[]; UnlockValues=[]`；不触碰page0普通科技、不触碰Owned TW04、不写历史已解锁/已应用Mecha字段。当前目标版清单206条全部命中（idMin2101,idMax6106），打印完整ID白名单供审计。
- 实机PID42604（DLL已部署）：`[OldTechReplacement] phase=DataFinalFixes;hiddenOldMechaTechs=206;idMin=2101;idMax=6106;ownedSkipped=;published=false;isHiddenTech=true;unlockFunctions=0;unlockValues=0`；PostLoad复核`oldMechaPage1CheckedHidden=206;stillPublished=0;stillWithUnlockFunctions=0;ordinaryTech1001Page=0;ordinaryPublished=True;ownedTW04Found=True;ownedPublished=True;ownedHidden=False`；自身Warning/Error=0。
- **未通过/未取到**：原版UI界面点击“升级”多次只命中原版科技页/缩放拖动，未取得旧206消失且TW04留在升级页的截图，因此后端字段验收通过≠实际UI视觉替换验收通过。需另轮用稳定输入/控制打开此页确认，并测试新建存档（不是只旧试验档）旧科技无效果。
- 重要边界：此改动只停用proto的研究发布/效果函数，不清除旧档已解锁techStates或已写入Mecha的旧收益；设计明确旧档不支持、不迁移、不折算。旧测试存档可能仍保留既有旧收益，不能当新档干净验收。还要检测对其它MOD升级科技/旧已存队列影响，当前命中清单仅目标版206个无Owned跳过。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,288,640B SHA256 `9599D226371298DC971D031F722059DBFDCC5413CF7AE7C6E21D8ABD2CC18DEC`；Core63,488B `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0、0警告0错误；Debug/Seed/原型全false（仅默认配置参数GrantCount等无执行），游戏已停；完整归档`LogOutput-20261220_023423-final-pid42604.log`8,208,569B；证据`docs/runtime-old-tech-replacement-v1.2.log`。


## 18. 第61轮复验：旧科技隐藏后的升级页视觉验收仍缺（不放宽结论）
- 重启PID46176使用同一已部署DLL（不重建）；按T仍显示科技页，CUA一次/前景点击多次“升级”只改变科技树缩放/平移，未切到升级页；无自身Error/Warning。
- 核对目标版`UITechTree`反编译：`OnTab1ButtonClick`仅设`page=1`，`_page`控制两个tab交互与高亮；原版无直接“因科技隐藏而禁用tab”代码。尚不能区分是输入未命中/捕获旧窗口还是与206 old tech全部隐藏后的UI联动，需要下轮使用稳定输入/原生UI状态诊断进一步查。
- 因此旧科技停用仍仅**DataFinalFixes/PostLoad字段后端通过**；未证明真实UI上旧206消失、TW04可见可点，也未证明新档无旧收益/效果。当前最终构建仍DLL `9599D226371298DC971D031F722059DBFDCC5413CF7AE7C6E21D8ABD2CC18DEC`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`，测试495/0，开关false，游戏停；归档`LogOutput-20261220_023*`/`LogOutput-20261220_02*final-pid46176.log`以实际文件为准。


## 19. 第62轮：原生UITechTree被动诊断定位（按钮未禁用；实际点击/渲染仍待证）
- 新增Debug-only `OldTechUiDiagnostic/OldTechUiInvokeTab1/OldTechUiForcePage`（默认false；仅直接读取/操作原生UITechTree供诊断，正常路径不执行）。首次因BepInEx INI分节把true写到非`[Debug]`尾部导致未启用的诊断配置坑已定位，最终在正确Debug节点观测。
- 实机PID22984，真实按T后日志`[OldTechUiDiag] OBSERVE active=False page=0 tab1Interactable=True tabButtonText1=升级 graphGroup1Active=False`→`active=True page=0 tab1Interactable=True ...`。证明隐藏206后原版升级按钮仍启用，page起初0符合默认科技页；之前自动点击没调用到按钮/未改变page，不应判成隐藏导致UI失效。
- **尚未验证**：尚未执行`tabButton1.onClick.Invoke()`或强制page=1后的原生渲染截图，未证明TW04实际可见；也未证明物理玩家鼠标点击路径（目前反复自动化输入仅缩放视图未命中）。下轮启动作：用`OldTechUiInvokeTab1=true`走原版按钮UnityEvent，观察page1/group1与截图；若仍不显示再查TW04可见性；真实手工点击需单独回归。
- 最终诊断构建已部署：DLL2,292,224B `A4FBC91E4E8F437FB0A5F192F3B2E04A1613722D7CE154DB81EB4B2F2EB5845E`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；配置有效Debug区OldTechUi*均false（文件尾部另有非Debug重复true不生效，需下轮清理INI重复）；游戏已停；证据`docs/runtime-old-tech-ui-diagnostic-passive-v1.2.log`、归档`LogOutput-20261220_025357-final-pid22984.log`。


## 20. 第63轮：`IsObsolete=true`修复幽灵占位；原版按钮UnityEvent触发升级页，旧206彻底消失且仅TW04可见 ✅
- 先启用原版`tabButton1.onClick.Invoke()`（非ForcePage）实机：按钮事件把`page 0→1`、interactable True→False、graphGroup0Active=False/graphGroup1Active=True；但仅旧`IsHiddenTech=true`时截图出现206个问号“即将推出”占位，证明字段Published=false/IsHiddenTech不够，后端隐藏UI失败。
- 读取目标版`UITechNode.DetermineTechVisible`：`IsObsolete=true`直接`_Close();return false`，而IsHidden分支会显示占位。修复`OldTechReplacement.Apply`对206旧机甲升级科技同时设`IsObsolete=true`，保留Published=false/IsHiddenTech=true/UnlockFunctions=[]/UnlockValues=[]/普通页与Owned不动。
- 新实机PID27764日志：DataFinalFixes `hiddenOldMechaTechs=206;idMin=2101;idMax=6106;...isHiddenTech=true;isObsolete=true`；PostLoad `oldMechaPage1CheckedHidden=206;stillPublished=0;stillNotObsolete=0;stillWithUnlockFunctions=0;ordinaryTech1001Page=0;ordinaryPublished=True;ownedTW04Found=True;ownedPublished=True;ownedHidden=False;ownedObsolete=False`。
- 原版原生UI：真实按T打开窗口（默认科技页），Debug诊断调用原版按钮`tabButton1.onClick.Invoke()`一次→`INVOKED original ... pageBefore=0 pageAfter=1 interactable=False`，→`AFTER active=True page=1 graphGroup0Active=False graphGroup1Active=True`。截图`docs/v1.2-old-tech-replaced-only-tw04-upgrade-page.png`显示顶部升级高亮，页面**只剩一个“分装增效”节点（TW04图标）**，旧206问号占位全部消失；普通科技页未动（T默认科技页仍见原版普通科技）。
- **通过范围**：原生UI渲染替换旧206→仅TW04已通过，由原版按钮UnityEvent触发而非物理鼠标手点；旧字段/渲染缺陷已发现修复。**未过/限制**：真实物理鼠标点击升级标签仍受自动化坐标/拖动问题未证明；当前只有TW04一个节点不代表四条分支完整UI；新档无旧收益/旧解锁最终验收缺失（本试验旧档可能保留历史上已写Mecha旧收益）；其它MOD未来占用range兼容；旧档不支持不迁移。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,292,224B SHA256 `C8C8BBCA19CE24EE28C029FF229797D2281D9BA10F09BB86942C055B01EC39B8`；Core63,488B `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；Core测试495/0、0警告0错误；有效[Debug]的OldTechUiDiagnostic/InvokeTab1/ForcePage全部false，其余测试开关false；游戏已停；完整归档`LogOutput-20261220_030034-final-pid27764.log`2,426,675B、提取`docs/runtime-old-tech-ui-invoke-pass-v1.2.log`。


## 21. 第64轮：旧科技替换改显式206 ID白名单并通过最终渲染回归
- 将旧`page1 && [2100,9000)`范围改成冻结`VanillaOldMechaTechIds`，34个连续ID段共206（min2101/max6106），构造时断言计数与边界；Apply/PostLoad仅枚举白名单，其它MOD即使在2100–8999/page1注册也不会被本MOD隐藏。具体ID段与目标快照完全一致并打印完整列表。
- 实机PID29680：`whitelistCount=206;hiddenOldMechaTechs=206;idMin2101/idMax6106; isHiddenTech=true;isObsolete=true; Published=false; UnlockFunctions/Values=[]`；PostLoad `oldMechaPage1CheckedHidden=206;stillPublished=0;stillNotObsolete=0;stillWithUnlockFunctions=0;ordinaryTech1001Page0 published;ownedTW04 visible/not obsolete`。
- 原版按钮UnityEvent诊断再次触发page0→1/group1Active；截图`docs/v1.2-old-tech-whitelist-final-only-tw04.png`显示升级页仅TW04分装增效，无旧/幽灵节点。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,293,760B SHA256 `4230FF63DC07C87A14A36BFE6C116C6C847E913EEEA23864EE3FE0F49626F1DF`；Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；OldTechUiDiagnostic/InvokeTab1/ForcePage均false，其它测试开关false；游戏已停；归档`LogOutput-20261220_030832-final-pid29680.log`2,307,331B、证据`docs/runtime-old-tech-whitelist-final-v1.2.log`。
- 边界不变：仅原版按钮UnityEvent而非物理鼠标回归；仅1个TW04节点，不是全量四分支；旧档历史收益不清，仍需干净新档无旧效果最终验收。


## 22. 第65轮：满包pending自检失败（已由§23更正为测试前置已满仓；pending恢复通过）
- 新增默认false `TalentItemPendingSelfTest`：真实package用Steel填满空位→Host.GrantTalentItemsForLevel("5")→期望交付0/pending6→全部移除填充→RetryPendingTalentItems交付6→最后回滚。
- PID48280实机结果`FAIL`：满包时前半通过`awardedItems=6;deliveredItems=0;pendingItems=6;inventoryBefore=0;inventoryAfter=0`；但腾格后`released=[pending-still-blocked:6] releasedOk=False invReleased=0 pendingReleased=6`。finally恢复itemLevel1/pending0/talentInventory0。说明正常有空间发6已验证，但满包后的恢复交付尚未跑通；可能是TakeItem清理、package缓存刷新或pending路径缺陷，需诊断真实inventory free/remainInc/清理返回值。
- 自检已关false；最终部署DLL2,295,808B `2E0FB2FDA7EC15374968A6B96A1AE48AD10C7CB7A1F6B6AC7B7F69654BFD6811`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0，0警告0错误；归档`LogOutput-20261220_031236-final-pid48280.log`2,381,448B，证据`docs/runtime-talent-pending-delivery-v1.2.log`；游戏停。
- 风险：若填充钢未清完或部分清除，旧测试档仍污染；不能当干净基线。下一轮先查TakeItem容量效果/日志，修pending或修正自检清理，再重验；不能将“代码写了pending”当成交付保证。


## 23. 第66轮：更正上轮pending失败为自检前置已满仓；修正后满包挂起→腾格补发实机PASS
- 根因：旧试验档本就近满，上轮`AddItem(steel)`首轮返回0，`filled=0`掩盖了“未新增填充也未腾格”；不是pending交付失败。修正自检先快照`originalSize/originalSteel/originalInventory`，测试期`pkg.SetSize(originalSize+12)`（仅harness临时，finally恢复），循环填满并保留实际新增量/取回返回值与remainder/回收后库存/size诊断。
- PID45820新实机`PASS`：`originalSize=120;expandedSize=132;originalSteel=0;filledSteel=10300;steelAtFull=10300;`→满包上报1→5 `LEVEL-GRANT ... awardedItems=6;deliveredItems=0;pendingItems=6;inventoryBefore=0;inventoryAfter=0;legacyWalletPoints=0`→`TakeItem`返回`takeReturned=10300;takeRemainder=0;steelAfterFree=0;unreclaimedSteel=0`→`RetryPendingTalentItems`：`PENDING-DELIVERED added=6;pendingRemaining=0;inventoryCount=6`；`releasedOk=True invReleased=6 pendingReleased=0`。
- finally：`RESTORED itemLevel=1 pending=0 talentInventory=0 steelInventory=0 expectedSteel=0 packageSize=120 expectedSize=120`；证明临时扩容/填充/待领点全部回滚，未污染此测试态。自身Warning/Error=0。
- 最终部署一致：`Atelier-Icarus.dll`2,296,320B SHA256 `40739973DF1D530B0E030E5D88E0D34614C4C263FB9E02E8D2272E58BE98F21A`；Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；Core测试495/0，编译0警告0错误；全部Debug/自检/Seed/原型UI开关false；归档`LogOutput-20261220_031643-final-pid45820.log`2,683,055B，证据`docs/runtime-talent-pending-delivery-v1.2.log`。
- 边界：本轮手动调用重试且实际验证满包阻止/腾格补发/回滚；自动每60tick重试路径与跨盘pending读回未单独实测；临时扩容为Debug测试，不是玩家背包扩容功能。物品发点真实事件源仍受信任Interop。


## 24. 第67轮：满包pending的自动Update重试实机PASS（无需手动Retry）
- 新增默认false `TalentPendingAutoSelfTest`：阶段0快照/临时扩格+12、真实填充Steel至满、上报1→5得到pending6、移除全部填充钢但不调用手动Retry；阶段1仅等待生产Update的pending自动重试；验收pending0/库存原+6后PASS并恢复全部测试变更；超时300tick为FAIL。
- PID15648实机：`STAGE0 WAIT-AUTO-RETRY filledSteel=1200 removedSteel=1200 fillRemainder=0 pending=6 talentInventory=0 ... packageSize=132`→`[PENDING-DELIVERED] added=6;pendingRemaining=0;inventoryCount=6`→`[TalentPendingAutoTest] PASS auto-delivered=6 elapsedTicks=3 inventory=6 pending=0 noManualRetryCall=true`→`RESTORED itemLevel=1 pending=0 talentInventory=0 steelInventory=0 packageSize=120/120`；自身错误0。
- 自动重试实际验证：pending持久化字段在工作内存驱动Update，满格阻止时未交付不丢、腾格后自动补发6、临时扩容/填充钢/点数全部回滚。**仍非跨进程磁盘 pending**：尚未保存pending6/new level5到LastExit并重启等待发件；事件仍受信任Interop非真实XP。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,299,392B SHA256 `AE99E0E631D4CE6BAB5A95504B036A919EADFA9513024CAD708FE781A6CBBF6C`；Core63,488B `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；Core测试495/0，0警告0错误；所有有效Debug/自检/Seed/原型UI开关false，游戏已优雅停；归档`LogOutput-20261220_032045-final-pid15648.log`2,794,128B、证据`docs/runtime-talent-pending-auto-retry-v1.2.log`。


## 25. 第68轮：跨进程磁盘 pending 验证 FAIL（字段未按Seed状态读回）
- 新增Debug `TalentPendingPersistSeed/Verify`。Seed PID46732真实满包(临时容量)填Steel4300→Grant1→5 delivered0/pending6/itemLevel5/talent0→移除Steel4300 remainder0→恢复size120；`SEED-READY pass=True`，down退出日志有`EXPORT initialized=True points=1`，归档`LogOutput-20261220_032438-final-pid46732.log`。
- 新进程PID46348配置Verify=true+PersistVerify=true→真实`IMPORT-DONE initialized=True points=1 level=1; RELOAD-PROGRESSION initialized=True...`后探针却读`VERIFY-DISK-RESTORED pending=0 itemLevel=1 talentInventory=1 packageSize=144 autoRetryOnly=true`，期望pending6/itemLevel5/inventory0→`VERIFY-FAIL retained fields mismatch`。未执行临时扩容或补偿，未清理游戏State（mismatch分支return）。
- 结论：跨盘pending验收未通过，自动补发仅在运行期通过。可能原因：down实际写出的LastExit非Seed进程内存状态/写入顺序；AIC2新整数字段reader/writer或旧Reset覆盖；新进程先加载场景使包size144与Seed120不同；需加EXPORT pending/level、Import字段、文件路径/时间/二进制diff定位再重跑，不应猜。当前验证进程down已把其基线状态写回当前_lastexit_（mtime03:29:02,31119B）。
- 最终部署一致：DLL2,303,488B `DE4F1E443331D3FB5FE47A9D679F3839EF36DE8D50027EA2B8BB930E7819EA82`，Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0、0警告0错误；有效Debug开关全false，游戏停；归档证据`docs/runtime-talent-pending-disk-reload-v1.2.log`及`LogOutput-20261220_032908-final-pid46348.log`7,291,488B。无新增通过功能。


## 26. 第69轮：延时Seed仍无法稳定造满包（pass=False），跨盘pending继续未通过
- Seed加`Time.realtimeSinceStartup>140s`晚门槛后（确保自动档加载完）PID37936记录：`originalSize=144 restoredSize=144 filledSteel=4400 removedSteel=4400 remainder=0`，但Grant返回`awardedItems=6;deliveredItems=6;pendingItems=0;inventoryBefore=1;inventoryAfter=7;legacyWalletPoints=1`，`SEED-READY pass=False`。说明临时容量+12下填充Steel4400并未使真实player package无法接纳6件talent.point（可能原容量144网格中有锁定/可用格计算差异，AddItem Steel按existing stack合并/部分结果或removed容量未真正满）。同时证明该进程真实原inventory1/pending0，晚于早先pending6不同，差异是加载/测试基线，不是跨盘读取。
- 因pass=False未进入等待保存；为防将新增6件/level5写入，已强制结束PID37936不保存；_lastexit_.dspcore保持前次基线mtime03:29:02 31119B。全部Debug开关false，无残留进程。
- 未运行Verify，本轮无通过成果；跨盘pending验证仍失败/阻塞在测试造满包可靠性。需要停止依赖填Steel模拟满包（可能合并/部分入包、背包144其他状态复杂），改用可控AddItem包装失败注入或专用测试背包/全新存档；并能记录每次AddItem返回、Slot满状态；不能把这个失败判成AIC2跨盘失败或通过。
- 最终部署一致：DLL2,304,000B `5CDF7B43B09FC20BB370E5BBFF6CD0EC22A4220E8431E50849851DAEA3FCD59A`；Core `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；495/0、0警告0错误；自检/Seed全false游戏已停；未flush原生日志摘录`docs/raw-LogOutput-pending-persist-seed-passfalse-unflushed.log.txt`。


## 27. 第70轮：跨进程磁盘pending+生产Update自动补发实机PASS
- 不再用Steel填满真实背包作为跨盘测试前置（144格背包堆叠/部分入包使满包不可靠）；内存满包→pending6→腾格自动补发已由第66/67轮单独实证。本轮Seed仅Debug可控向持久化账本注入`itemLevel=5,pending=6`，不改真实物品/容量：PID46268 `SEED-READY pass=True controlledPendingInjection=6 itemLevel=5 pending=6 talentInventory=1 size=144 steelInventory=0`，正常down导出AIC2。
- 新进程PID42740：`TalentPendingPersistVerify=true + CalibrationStationPersistVerify=true`→`RELOAD-PROGRESSION initialized=True...`→`VERIFY-DISK-RESTORED pending=6 itemLevel=5 talentInventory=1 packageSize=144 autoRetryOnly=true`；验证期间屏蔽自动重试直到探针快照完成后仅临时`pkg.SetSize(+8)`，不手动调用Retry。生产Update自动：`PENDING-DELIVERED added=6;pendingRemaining=0;inventoryCount=7`，`VERIFY-PASS autoDelivered=6 elapsedTicks=15 pending=0 inventory=7 originalInventory=1 manualRetryCalled=false`。
- `VERIFY-CLEANUP itemLevel=1 pending=0 talentInventory=1 packageSize=144/144`：移除6件测试点到原库存1、恢复账本初始、size回原144；之后正常down保存干净基线。自身错误0。证据`docs/runtime-talent-pending-disk-reload-v1.2.log`、完整归档`LogOutput-20261220_034106-final-pid42740.log`2,605,172B。
- 最终Release/部署一致：`Atelier-Icarus.dll`2,303,488B SHA256 `1531DBD29A67A79E51186BEBC83A4356EBA3CE1E545B64339333B3E41DA1573C`；Core63,488B `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；Core测试495/0，0警告0错误；有效Debug所有自检/Seed/PersistVerify/原型UI false；游戏停。
- 通过范围：AIC2新账本字段`talentItemLevel/pending`真实跨盘往返；读回pending6后自动Update交付，不靠手动；清理恢复。限制：Seed为可控Debug状态注入（满包产生pending与腾格实测分别在前两轮），真实等级事件源/XP曲线仍未接；只该单一账本字段，非完整天赋系统。


## 28. 第71轮：全量219天赋注册为原生升级科技并实机渲染四分区树 ✅结构/界面原型，非效果完成
- 重写`TalentTechRegistration.cs`：从冻结`TalentArtBindings.All`生成219个spec。保留TW04键`talent-tw04`/Id9000/既有文本；其余键`talent-<slug>`及连续Id9001..9218（保持TW04原值）。普通173（三战斗各52+炼金17）：page1/非实验/初始0/Max5/CostItem(`talent.point`#9139,30)实际物品化；关键46（各战斗13+炼金7）：Max1、CostItem为`AlchemyTalentCatalog.KeyItemId`或`CombatTalentCatalog`专用`ItemId`，**不包含也不消耗talent.point**。每节点本地化名/效果说明/嵌入图标全部校验存在；说明明确效果写回未实现。
- 原版前置：战斗三树按行4共通→行5关键→行6-25三支路链，三支路各成链，关键行10/15/20/25以前一普通行作PreTech；共3×52?（217? 战斗普通156+关键39=195节点中 parent数195-12共通row1=183? 加炼金7关键=总计前置引用数由运行计数验证219基线）。炼金17普通独立、7关键按Core表列PreTech引用：TK01→TS01,TS03；TK02→TS02,TS04；TK03→TS04,TS05；TAK01→TA02,TA05；TAK02→TAK01,TA05；TWK01→TW01,TW02；TWK02→TW04,TW05。**这些只是原生解锁级1前置，真实rank门槛（如TS01≥2）、升级扣点后资格、分支专精锁定未实现**，不可把能解锁当规则核定通过。
- 实机PID31280/23460/35880/48628/31160/48296进程运行摘要（最终PID48296）：`owned=219/219;normal=173/173;key=46/46;keyNeverCostsPoint=True;costResolved=219/219;nativePrereqCountMatched=219/219;invalid=0;idRange=9000..9218;tables:normal=page1/labfalse/max5/cost=talent.point#9139;key=page1/labfalse/max1/cost=single voucher`；旧206白名单仍`hidden206/id2101..6106/isHiddenTech=true/isObsolete=true/unlock0`，无自身Warning/Error。
- UI布局三次校正：首版proto x±220/y160全飞出（GEOMETRY `localX=-28500..54720,localY=-6720..7200`→空白，非注册失败）；发现原生`localX=protoX*114, localY=protoY*48`，默认视野约protoX0..35/protoY+40..-26。终版：战斗三树中心x3.5/10/16.5，三支路中心±2.6，y=38-(row-1)*2.68→38..-26.32；炼金x=21.5+(ai%4)*2.3（19?→col21.5..28.4），y=36-floor(ai/4)*11→36..-19，4列6行；调整后炼金与战斗最右支路有屏幕间距。最终GEOMETRY `page1Active=220;localX=0..5130;localY=-4752..1824;TW04#9000 proto(28.4,3)local(3237.6,144)active=true visible=true`。
- 原生UI验证由原版按钮UnityEvent `tabButton1.onClick.Invoke()`切page1（仍非真实物理鼠标输入）；最终截图`docs/v1.2-talent-upgrade-native-all219-tree.png`：升级高亮，左/中左/中右战斗三树可见多行带连线灰/彩节点、分支关键图标与名称，右侧青色炼金分区可见精算描线/连锁直觉/余晖精算/普适提纯/雾纹研读/工序熟稔/余热回收/库存调度等，TW04等存在。图标/文本/树分区原生渲染结构通过；未逐一点击全部219确认tooltip/可研究性，未宣称UI完美无重叠/所有文本无裁切（顶部教程面板/右侧数据面板遮挡部分视口，可通过原生滚动）。
- 最终Release/部署一致：DLL2,312,192B SHA256 `3E998BAD42C263DC81479BE15B8ADC296A52CF945D2C4DDA016BDA6F4DF757D2`；Core63,488B `9C28B962DBC61ADF71647A8C7BA7EDE89B1DEC261D2E887BFAFE12574F3DDB60`；Core测试495/0，0警告0错误；所有有效Debug诊断/Invoke/自检/Seed/原型UI恢复false，游戏已优雅停；完整归档`LogOutput-20261220_093606-final-pid48296.log`3,079,694B，证据`docs/runtime-all219-talent-native-tree-v1.2.log`。
- **本轮通过范围**：219规格全量原生Proto注册/成本解析/关键不耗点结构/前置引用数量/图标资源/默认视口四分区渲染。**仍未完成**：全部219逐项实际效果、炼金效果写入WorkshopSnapshot、战斗StatAggregator、关键凭证消耗/0点数及rank门槛实机、装备叠加上限实际战斗、普通全量每级手动消耗1点回归、元素/专精/永久分支锁定、全量tooltip图标裁切最终打磨、真实XP来源。


## 29. 第72轮：原生研究门槛纯Core规则+Harmony拒绝钩子；只读运行判定PASS，真实入队/UI原因未验
- 读定稿v1.1§5.1/5.2：行N需本系已投入普通点≥N−1（按已投入普通天赋点）；第15行三选一永久分支，另两支后段锁；关键0点、凭证1件永久解锁。当前实现普通Max5（v1.2封顶策略），战斗门槛按本系所有普通科技`TechState.curLevel`之和计，已投入按已解锁/完成等级，不把排队中未完成等级计入。
- 新增Core `NativeTalentGate.cs`：
  - 战斗普通/关键：row N需spent≥max(0,N−1)；row15关键未选支可任选一支，已选不同支拒绝；row>15须已选且等于该节点支；第25行按row24门槛spent≥24且需匹配支；
  - 炼金普通放行；关键精确：TK01 TS01≥2&TS03≥1；TK02 TS02≥2&TS04≥1；TK03 TS04≥2&TS05≥1；TAK01 TA02≥2&TA05≥1；TAK02 TAK01已解锁&TA05≥2；TWK01 TW01≥1&TW02≥1；TWK02 TW04≥2&TW05≥1。
  - 返回可审计判定字符串，不写TechState/不扣物品/不发点。
- 插件Harmony `NativeTalentGatePatch`前缀接`GameHistoryData.CanEnqueueTech`与`CanEnqueueTechIgnoreFull`：非Owned直接放行；Owned且verdict非`ok=`则`__result=false`拒绝；与已有CapPatch并存。`CheckNativeGate`仅读真实`history.techStates`，选支由已解锁row15关键原生Tech推导不另建状态。
- Core新增10条规则断言（首版2条失败发现0-based分支索引在门槛中再次−1并修正）；最终**505通过/0失败**，0警告/0错误。行1门槛校正为need0。
- 实机PID22964只读探针`NativeTalentGateSelfTest=true`（不改进度/队列/物品）：`READONLY allowed=20/219;blocked=199;reasons={locked=alchemy-rank=7,locked=tree-points=192};...mutatedState=false`。当前基线全部战斗普通已完成等级0，故三系仅行1各1放行+17炼金普通=20；199拒绝中7炼金关键等级不足+192战斗节点行点不足。样例TW04/TS01 ok；TK01需TS01≥2 got0；TWK02需TW04≥2 got0；TAK02需TA05≥2 got0；fire row5需4 got0、row6需5、row15需14、row16需15。
- **验证限制**：原生`CanEnqueueTech(TW04)=0 / firstFire9001=0 / row5keyIgnoreFull=False`在该基线因原生自身条件返回false，未建立“原通过而仅因本门槛变假”的对照；且UI灰显原因文字、真实手工点击被拒/满足门槛后成功入队、排队中间态计入与跨盘选支恢复尚未实机验。本轮证明Core规则测试+只读真实等级判定/Harmony加载无错，**不能宣称完整研究门槛已实机通过**。
- 最终Release/部署一致：DLL2,316,288B SHA256 `76EA036285E457FE8E705F627F6733EED09000713EEF55EF9EFB90411950B5FE`；Core66,048B `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；全部有效Debug/诊断/自检false，游戏停；归档`LogOutput-20261220_094951-final-pid22964.log`1,300,999B、证据`docs/runtime-native-talent-gate-v1.2.log`。
- 待继续：实际研究对照测试、UI原因、关键凭证真实扣1且不扣点、同支星契3次/选定后永久锁跨盘、实际效果/XP/炼金写回、完整MOD验收。


## 30. 第73轮：修复旧试验档219缺TechState+真实Harmony补丁未挂；显式安装后原生差分PASS
- 第72轮只读TW04/9001误判因两缺陷叠加：
  1. 旧试验档原生`techStates`缺所有本MOD新ID（TW04因`TechState(id)`缺键返回伪默认0也看不见）。官方新档`GameHistoryData.SetForNewGame`才对所有注册科技建状态。新增`NativeTalentStateRepair.EnsureMissing`在稳定帧对Owned219仅补缺失键，按原生公式`TechState(false, proto.Level(0), proto.MaxLevel, 0, proto.GetHashNeeded(0), 0)`；已有不覆盖、不发点/物品/不解锁/不改旧ID。PID41076首次日志`MISSING-OWNED-ONLY added=219;existingNotTouched=true;unlocked=false;curLevel0;itemOrPointGrant=0`，随后正常down把新状态存入试验档。用户政策：最终仍以新档验收；该修复仅让迭代档可继续研究。
  2. 旧`new Harmony(id).PatchAll(assembly)`打印installed却实际`GetPatchInfo` null、Gate前缀calls0：自动扫描静默未挂（连旧Cap guard也从未真正安装）。改`Plugin`内显式四次`Patch(fn, prefix)`：CanEnqueueTech与CanEnqueueTechIgnoreFull各挂CapTalent与GateTalent；立即遍历GetPatchInfo要求每目标本owner前缀=2，否则throw。最终日志`EXPLICIT-INSTALLED ... CanEnqueueTech=2/2;CanEnqueueTechIgnoreFull=2/2;`。
- 真差分探针`NativeTalentGateDifferentialSelfTest`（只Debug、临时内存清PreTech数组+诊断绕过开关，finally恢复，不改TechState/队列/物品）：PID40440最终`PASS allowedRow1GatePactive=True`；TWK02 `verdict=locked=alchemy-rank;need=TW04>=2;got=0`；同TWK02清前置后`gated=False`（门槛拦截）而`nativeWithoutGate=True`；row16Fire`verdict=locked=tree-points;need=15;spent=0`，清前置后`gated=False`而`nativeWithoutGate=True`；计数`calls=3 rejected=2 bypassHits=2`；Harmony注册表`[com.ateliericarus.mod,com.ateliericarus.mod;owners=1]`；`preTechsTemporarilyClearedAndRestored=true;techStateQueueItemsUntouched=true;debugBypassRestored=True`。这证明仅在原生其它条件满足时，我们的门槛真实将true改false，允许节点放行原生true；Cap与Gate均已真的挂上。
- Core纯规则仍505/0；本轮没有实际点击研究/扣凭证或扣天赋点；门槛只控制入队候选，真实手动消费、效果、UI灰显原因仍未验。旧试验档现已含219新原生TechState初值随正常down保存。
- 最终Release/部署一致：DLL2,321,408B SHA256 `3C5DFA7B8D237B3A5AB335638AB43C8BB90F46D5C5CC0926DF07BAA397CC1641`；Core66,048B `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；Core测试505/0，0警告0错误；全部有效Debug/诊断/自检false，游戏已停；归档`LogOutput-20261220_101314-final-pid40440.log`4,689,229B、证据`docs/runtime-native-gate-differential-v1.2.log`。


## 31. 第74轮：真实原生EnqueueTech手动研究r1普通天赋#9001 PASS，实证每级真实扣1件talent.point
- 新增Debug-only `NativeTalentResearchSelfTest`，必须等真实加载稳定`realtime>140s && localPlanet.factoryLoaded`（前次PID25180抢跑在读档完成前，入队/库存随后被原生存档覆盖，无PASS不可作数）。最终PID5360稳定后真实`history.CanEnqueueTech(9001)=True/IgnoreFull=True`，门判定`ok=combat-row-gate;spent=0;need=0`；真实`EnqueueTech(9001)`→`currentTech=9001, queue=[9001]`。
- 原生按MechaLab真实手动研究，Debug只临时补足背包talent.point到10件（原1件）；逐步观察`labPoints9139=210→180→150→120→90→60→30→0`，每次30的7次消耗？实际由原生内部完成；完成`observedCurLevel=1;observedUnlocked=False;observedHash=0/120;inventoryLoaded=10→inventoryAtDone=9`→**净扣真实背包1件天赋点**，加原有1后恢复1件。`labPointsAtDone=0`未遗留。日志字段`netPackageItemsConsumed=-8`是相对注入前original1的原始差（10中有9件是测试注入），正确净消耗取loaded10-done9=1；字段名/口径后续应改善，不应误读成负消耗。
- 自检finally用公开RemoveTechInQueue/PauseTechQueue，恢复原queue/current0、恢复TechState初值cur0（字典索引写回）、库存回1、package size144/144；`PASS ... restoredStateCur=0;restoredInventory=1;restoredCurrentTech=0;restoredPackageSize=144/144;nativeManualRoute=true`。第一次试运行暴露`currentTech`私有setter不可写并已改掉；失败进程强制不保存，未污染基线。第74轮最终正常down保存。
- **重要持久化缺口**：即便PID40440正常down后，PID5360启动首次仍`NativeTalentStateRepair added=219`；说明旧迭代档/原生存档路径未持久化我们运行期补的TechState（或读档重建清除），当前每次旧迭代档启动都会只补一次初值（新档SetForNewGame应有，但仍需真新档确认）。本轮只证明运行期真实研究路径；不能宣称旧档原生新状态跨盘持久。
- 未验证：关键节点真实手动研究扣1张凭证且0点（本轮只验证普通行1每级扣1件）；Cap封顶实点击；被门槛拒绝的真实UI点击（差分已绕行证明原生拦截）；219实际效果、真实XP。
- 最终Release/部署一致：DLL2,325,504B SHA256 `19A3A39E9587B1E86222CA417FC259B8E380B81C239850383C7AAAE8AA6DC3BB`；Core66,048B `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；Core测试505/0，0警告0错误；全Debug开关false，游戏已停；归档`LogOutput-20261220_105307-final-pid5360.log`7,074,834B、证据`docs/runtime-native-talent-research-v1.2.log`。


## 32. 第75轮：发现原生PreTech与多级未满等级语义冲突（待修，未上线新补丁）
- 目标版`GameHistoryData.TechUnlocked(int techId,bool max)`仅在`techStates[id].unlocked==true`才返回true；第74轮真实r1普通#9001完成后得到`curLevel=1, unlocked=False,maxLevel5`。即多级普通科技只是在最终满级时原生`unlocked=true`，不是每升1级即解锁。
- 我们第71轮为普通战斗行2..25与炼金关键全部写了`PreTech(previous)`，原生CanEnqueue对`PreTechsMax=false`会检查`TechUnlocked(pre)`否则要求排队；因此当前注册等价于“要研究下一行，前一普通节点必须先满级5”，比定稿仅需本系普通已投入≥N−1且父路径至少已点更严。结合70点等级线，沿满级链走会快速耗尽预算，后段关键/终极即便凭证充足也可能不可达；这是可达性缺陷，不能因219已注册/页面可见/差分通过而忽略。
- 修复候选（未实施/未验证，勿当已修复）：
  1. 为Owned普通天赋增加只读`TechUnlocked`前缀：当`curLevel>=1`视为最低解锁，`max==true`时仍只认满级；让原生PreTech链按至少1级通行，保留UI前置线；或
  2. 去掉普通科技原生PreTech，仅靠已实装`NativeTalentGate`累计点/选支门槛，但失去原生前置线/灰显。
  优先1，需实测：row1升1后row2原生CanEnqueue true；未点row1时false；满级Cap仍正常；关键凭证/链式路径真实可达；并避免对其他MOD/普通原生科技TechUnlocked行为影响（仅Owned）。还需处理旧迭代档原生状态未跨盘持久及关键凭证0点真实研究。
- 本轮只做源码审计和问题登记，没有修改部署构建/开关；最终仍为第74轮`19A3A39E9587B1E86222CA417FC259B8E380B81C239850383C7AAAE8AA6DC3BB`，Core`F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`，505/0，全Debug false，游戏停。修复前不得宣称完整天赋树可玩。


## 33. 第76轮：普通多级首级解锁前缀实际挂载并验证row1→row2链用PASS
- 新增`NativeTalentGatePatch.TechUnlockedPrefix`：仅Owned普通节点curLevel>=1时返回true（max=true仍须满级）；Owned关键/其他MOD/原生科技放行。显式安装第三个方法`TechUnlocked`（必须按参数类型`[int,bool]`找重载，否则AmbiguousMatch导致整个安装中止并自身Error）；最终`EXPLICIT-INSTALLED ... CanEnqueueTech2/2;CanEnqueueTechIgnoreFull2/2;TechUnlocked1/1`。
- PID41940真实原生研究9001升curLevel1后，先RemoveTechInQueue/Pause（排除了仅因父仍在队列导致原生放行），实测`TechUnlocked(9001,false)=True;max=true=False;row2 gate ok spent1 need1;row2 CanEnqueueTechIgnoreFull=True`；恢复state0后`restoredRow2NativeIgnore=False`。初始PRESTART行2gate locked spent0/nativeFalse。证明修复真正生效，row1至少1级即可让行2通过原生父前置，不需父满5。
- 注意本轮完成检测恰逢原版自动续研第2级：`Hash=1/120;labPoints=3570;inventoryLoaded10→AtDone8净扣2`；这是跨入下一级的部分进度，不是“每级扣2”证据。每级真实扣1的干净证据仍采用第74轮PID5360（hash0/120 lab0,10→9）；本轮自检库存恢复1但lab尚留第2级缓冲3570，故强制结束PID41940不保存，保留上次干净基线，未宣称当前lab已清/正常退出。
- 最终Release/部署：DLL2,327,040B `2DA4D5839D083E2175E08CCF3BE97EB55723197546BE8A2C6D8822868B50E81E`；Core66,048B `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；Core505/0；有效Debug全false；游戏进程已强制停，未归档normal final（未保存运行日志摘录`docs/raw-LogOutput-native-unlock-chain-pid41940-unflushed.log.txt`）。
- 仍待：完整真实逐级可达性至行25/预算、关键凭证0点实际研究、UI灰显、旧迭代档TechState持久、219效果/真实XP。


## 34. 第77轮：真实关键TWK02凭证研究PASS——扣1凭证、扣0天赋点；完成关键有效解锁修复
- 新增Debug `NativeKeyResearchSelfTest`，稳定加载后测TWK02#9218：真实凭证校准棱镜#9030、真实EnqueueTech/原生MechaLab。仅为达到定稿前置，在内存临时设已完成普通等级TW04cur2/TW05cur1（unlocked仍False，复用第76首级解锁）；测试注入1凭证与补足2天赋点，仅用于观测后全部恢复。
- 首跑已PASS消耗，但发现原生完成后`TechState.unlocked=False`即使关键cur1=max1；原`TechUnlockedPrefix`跳过关键，导致“实际完成的关键”无法被原生前置/分支判定视作解锁。修为Owned关键curLevel>=maxLevel(>0)也在`TechUnlocked`查询返回true（只读有效语义，不写原生字段）。
- 最终PID23332复验`PASS`：PRE `gate=ok=alchemy-key-ranks;nativeCanEnqueue=True;tempRanks TW04=2/TW05=1(unlockedFalse);voucherId=9030;voucherLoaded1/talentLoaded2`→`STARTED current9218`→完成`observedCurLevel=1;observedMax=1;observedRawUnlocked=False;observedEffectiveUnlocked=True;observedEffectiveMaxUnlocked=True;talentLoaded2→2 talentConsumed0;voucherLoaded1→0 voucherConsumed1;labTalentAtDone0;labVoucherAtDone0;restoredTW04cur0/TW05cur0/keycur0/talentInv1/voucherInv0/current0/size144`。
- 证明：原始原生研究链中关键专用凭证真实扣1件、真实talent.point扣0件；0天赋点不是只靠表字段；关键完成后有效解锁查询正确。**仍是Debug临时等级准备与注入凭证，不是正常玩家攒点/产出凭证路径**；只验证TWK02一个炼金关键，39战斗关键/其余6炼金关键未逐项实点；分支锁/永久选支跨盘/实际技能效果/UI灰显仍缺。
- 最终Release/部署一致：DLL2,332,672B SHA256 `8C6B4F0AEE17066D0F52B636FB5D2E912F7BEA23058D66F4926ADB14E2307A99`；Core66,048B `F8BE868BF8C8B9F37B07B10F385AC128D59FCF10083DB4021BCC7A6E0A70174E`；Core505/0、0警告0错误；全部有效Debug开关false，正常down归档`LogOutput-20261220_115406-final-pid23332.log`4,655,996B、证据`docs/runtime-native-key-research-v1.2.log`。


## 35. 第78轮：原生TechState→Core AlchemyTalentRanks→QualityEngine桥接实机PASS（只读效果计算，未写产物品）
- 盘点确认Core已有旧`QualityEngine.Evaluate`（按`AlchemyTalentRanks`）但生产尚无原生等级提供器。新增Core `AlchemyTalentRanks.FromNativeProgress(Func<string,int> completedNativeLevel, Func<string,bool> keyEffectivelyUnlocked)`：遍历AlchemyTalentCatalog，普通取原生已完成等级，关键取有效解锁bool；兼容旧`FromRanks`不删，不触碰旧`TalentState`钱包。
- 新增插件`ReadNativeAlchemyRanks(GameMain.history)`：普通按spec.PreferredId读取真实`techStates.curLevel`，关键用`history.TechUnlocked`（含第77轮有效关键解锁前缀）。新增只读`NativeTalentEffectBridgeSelfTest`：同一`QualityRequest`（材料品质50，板FullLines/Filled固定，cap100），仅临时改真实原生TW05条目curLevel0/1/2，再经适配器喂Core `QualityEngine`。
- PID35632实机`PASS`：`formula=QualityEngine.QOut(min(cap,Q3+2*TW05));nativeTW05=0->1->2;mappedRanks=0→1→2;qualityOut=56→58→60;delta=2,2;source=realTechStatesOnly;restoredCur=0;writesToWorkshop=false`。独立核心测试补`FromNativeProgress`映射（TW05=2/TS01=5/TWK02=true/WT04默认0）；Core **506通过/0失败**，0警告0错误。
- **通过范围**：原生实际等级数据已可驱动现有Core品质公式，TW05每级+2 clamp前实测；不是旧钱包UI数值。**仍未完成生产效果**：本轮未执行真实工坊合成或修改物品品质/产出，`writesToWorkshop=false`；TW05之外其余218节点未逐条连接/验证；自动循环/耗电/堆叠/分装/其余10个普通炼金和所有战斗属性尚无生产写回；装备加成按原生等级及实战未验；战果/工坊/掉落等目标仍未完成。
- 最终Release/部署一致（四文件哈希相等）：DLL2,336,256B `40845CCC940F298015C499346E2467F4D847F220726A4578816C2336D40F62F4`；Core66,048B `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；有效Debug全false，正常down归档`LogOutput-20261220_121345-final-pid35632.log`12,489,564B、证据`docs/runtime-native-talent-effect-bridge-v1.2.log`。


## 36. 第79轮：正式NativeTalentSnapshot缓存服务接入Update并实机PASS（仍只读，无生产写回）
- 新增`NativeTalentSnapshot.cs`：`AtelierNativeTalentSnapshot.Refresh(history)`读取219 Owned原生curLevel/有效关键解锁，构造签名；仅变更时替换`Alchemy:AlchemyTalentRanks`并递增`Revision`、log `[NativeTalentSnapshot] REV n`。`Alchemy`供Core`QualityEngine`/后续工坊消费者统一读取；保留旧钱包隔离。Update在原生状态修复后调用Refresh维护缓存；注册只读Interop `talent.native.snapshot <炼金nodeId>`返回snapshot revision/value。
- 自检`NativeTalentEffectBridgeSelfTest`改为只从共享`AtelierNativeTalentSnapshot.Alchemy`读值。PID46600实机：`REV1`基线全0→TW05临时1 `REV2`→TW05=2 `REV3`→恢复0 `REV4`；`[NativeTalentEffectBridge] PASS sharedSnapshotCache=true;revision=1→2→3→4;...qualityOut=56→58→60;delta=2,2;restoredCur=0;writesToWorkshop=false`。所有变化仅内存临时、finally恢复；自身Error0。正常down归档`LogOutput-20261220_122907-final-pid46600.log`9,520,731B、证据`docs/runtime-native-talent-snapshot-service-v1.2.log`。
- 最终Release/部署一致：DLL2,340,352B SHA256 `B904FC66DD8E328C3300EE3D8D04403905E81B103EFB90D97E28C645FEED614A`；Core66,048B `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；Core测试506/0，0警告0错误；全部Debug false游戏停。
- **实际边界**：正式快照服务已被Update刷新、Core QualityEngine自检及Interop查询使用；尚**没有实际炼金工坊生产/背包物品生成消费者**，未产出带该品质的物品，也未写Mecha/工坊字段。`consumer=CoreQualityEngine`日志指设计下游，不代表完整生产链存在。性能观察：Refresh当前每帧构造219项签名字符串，后续可改每N tick或事件驱动；本轮未验证长期性能。真正生产接入、其余节点/战斗效果、XP、凭证来源、完整UI/存档验收仍缺。


## 37. 第80轮：TWK02定向校准生产路径切换到原生快照，实机T1–T5定向全部gamma PASS
- 找到真实生产消费者：`CalibrationStation.cs`原读`talentSave.unlockedKeys.Contains(TWK02)`；`Host.SelectCalibrationTemplate`也读旧`unlockedKeys`。改为只认`AtelierNativeTalentSnapshot.Alchemy.TWK02!=0`（正式原生快照有效key，由原生完成/有效解锁前缀生成）；模板α–δ偏好仍保存在自管`calibrationTemplate`（原生科技仅保存解锁事实）。
- `CalibrationStationDirectionalSelfTest`同步迁移，不再把旧unlockedKeys当解锁。诊断在内存把真实TWK02原生条目临时设`curLevel=maxLevel=1,unlocked=true`（仅fixture；真实关键完成由第77轮有效解锁前缀独立实证），刷新共享快照；finally恢复原条目与刷新。前两次夹具失败分别因原max取0/仅cur未raw解锁映射未成，均未改生产逻辑、未计通过。
- 最终PID46332实机：初始`lockedAttempt=error=TWK02-locked;calibrationTemplate=off;mode=random-four-templates`；临时原生完成后快照`REV2 TWK02=1/effectiveAtSetup=True`，`SelectCalibrationTemplate("gamma")`返回`calibrationTemplate=2;mode=direction-locked;MK=random;rarity=random`。真实克隆校准台带供电跑T1–T5全PASS：`MATRIX-PASS jobs=5 expectedWorkTicks=180+180+240+240+300=1140 actualWorkCalls=1140 totalOutputs=5 occupiedOutputSlots=4 directionMode=TWK02-selected-gamma(2) wrongTemplateOutputs=0`；样件`gear.photon_lance.mk1.fine.tpl2x1,mk2.fine.tpl2x1,mk2.rare.tpl2x1,mk2.rare.tpl2x2?,mk3.rare.tpl2x1`（实际列表见日志），MK/稀有度仍有变化；每job无错。清理恢复正常原生cur0/unlockedFalse后`REV3 TWK02=0/effectiveFalse/selectedTemplate=-1`。
- **通过范围**：这是一个真实生产消费闭环——原生TWK02完成快照驱动`SelectCalibrationTemplate`与真实校准台输出的定向模板gamma；旧钱包unlockedKeys不再决定生产；关闭/未解锁仍随机四模板与拒绝选择。测试夹具临时原生解锁且模板选择是Debug设置，真实通过关键研究+玩家UI选模板仍需后续联调。
- **兼容/待迁移**：旧`TalentBackendSelfTest`仍写入/断言旧`unlockedKeys`与`SelectCalibrationTemplate`，本次未迁移，若开启该旧自检其方向段将失败；其余旧Backend分配/重置功能仍是历史抽象，不应视为v1.2主路径。其余关键效果、战斗属性聚合/实际写回、完整工坊产出、XP源等未完成。
- 最终Release/部署一致：DLL2,340,864B SHA256 `9DC255F75F56D7234E1CDFD4753E52AC62E1B87C5B5B79A40F03102CF615CEC9`；Core66,048B `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；Core测试506/0、0警告0错误；全部Debug false，正常down归档`LogOutput-20261220_124021-final-pid46332.log`2,010,670B、证据`docs/runtime-direction-native-snapshot-v1.2.log`。


## 38. 第81轮：快照刷新降频＋生产读取前按需同步，TWK02定向T1–T5回归PASS
- `AtelierNativeTalentSnapshot.Refresh`原每个Update构219项签名字符串；改为Update每30 tick兜底刷新。为避免玩家刚获得TWK02后立刻选择/校准台产出读到旧缓存，`Host.SelectCalibrationTemplate`与`CalibrationStation`定向判定前都同步`Refresh(GameMain.history)`（仅操作/产出时），签名不变则无revision/分配重算。仍保留原生等级变化后缓存一致性。
- PID39836真实供电定向自检回归：原TWK02cur0/rawFalse时锁定拒绝→夹具临时原生completed后effectiveTrue/选择gamma成功→T1–T5全部PASS，1140 workCalls、5 outputs、wrongTemplateOutputs=0，样件均tpl2且MK/稀有度随机→恢复原生cur0后nativeTWK02Effective=False/template=-1。日志`MATRIX-PASS`，自身Error0。
- 本轮为性能/时效维护及生产回归，不是新玩法模块。方向路径仍仅固定模板、不固定MK/稀有度；旧`TalentBackendSelfTest`方向段待迁移；其余工坊/战斗/XP等缺口不变。
- 最终Release/部署一致：DLL2,340,864B（同字节数、刷新逻辑变更故哈希新）SHA256 `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`；Core66,048B `280CD44B8B2AEED039EC1DF7A56978A660A8575E239619B4D43A7191054B074E`；Core506/0、0警告0错误；全部Debug false；正常down归档`LogOutput-20261220_124417-final-pid39836.log`2,277,623B、证据`docs/runtime-direction-native-snapshot-v1.2.log`已更新。


## 39. 第82轮：TW03/TW04纯效果规则补齐与边界测试；TW01/TW02因定稿缺配置值暂不固化
- 定稿v1.1§5.4/普通天赋CSV确认：TW03每级每座工坊自管M类单物品堆叠+8；TW04每次自动循环累计+有效等级，每满10点多产1件并扣10，手动不累计（保留既有进度），同事件可多次结清；额外产出仍受库存/产物空间限制且每建筑独立持久。
- 新增Core `WorkshopTalentPolicy.cs`：`ManagedBufferStackCap(baseCap,tw03Rank)=baseCap+8*max(0,rank)`、`ApplyBatchCompletion(ref progress,tw04Rank,automatic,out requestedExtraOutputs)`（automatic=false不改progress且extra0；automatic true先加rank，再while>=10扣10并累加requestedExtra；负rank按0；仅计算请求，不发放物品/不读库存/不持久化）。
- 新增6条Core断言：TW03 base64 rank0=64/rank5=104；TW04 rank1九次余9无额外、第十次余0+1；progress9+rank2→余1+1；手动保留9且extra0；progress9+rank15→余4+2。全套**512通过/0失败**，0警告0错误。
- **未在实机运行新Core**：本轮未启动游戏（此前PID39836已正常停止），只构建/测试/部署；插件DLL哈希未变，Core更新需下次实机调用确认加载无错。TW03/TW04尚未接到真实炼金工坊库存/自动循环/每建筑持久，不能宣称实际产出加成生效。
- TW01/TW02：定稿仅说明`floor(base×(100−4或5×rank)/100)`并“不低于配置MinTimePct/MinPowerPct”，未找到具体配置数值，且floor与下限先后有歧义，本轮不猜/不固化公式；待数值负责人给配置后再实现+实机。其他TW/TS/TA/战斗效果仍未接通。
- 最终Release/部署一致（仅Core变化）：DLL2,340,864B SHA256 `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`（未改）；Core66,560B SHA256 `7E9434DD23AACA759318DC691737A474BBEDBE4A3F46C9B126812484E28DA3A3`；有效Debug保持全false；无运行中游戏进程。


## 40. 第83轮：TW01/TW02参数化纯策略补齐并正常实机加载新Core PASS
- 定稿缺`MinTimePct/MinPowerPct`具体配置值，不猜默认。`WorkshopTalentPolicy`新增调用方显式传保底百分比的纯函数：`AutoCycleTicks(baseTicks,tw01EffectiveRank,configuredMinimumTimePercent)`每级减4%、`AutoPower(basePower,tw02EffectiveRank,configuredMinimumPowerPercent)`每级减5%；有效百分率`max(配置下限,100-rate*max(0,rank))`，结果`(long)base*percent/100`向下取整；非法负base或下限不在0..100抛异常。**语义假设**：下限解释为百分率钳制后向下取整（定稿措辞未进一步定义）；最终生产调用前仍需负责人给具体下限值/确认舍入顺序。
- 新增4条Core测试使用示例下限（仅验证函数行为，非定稿配置）：TW01 base100 min40 ranks0/1/5→100/96/80；base7 rank3→6；base1000 rank99 min60→600。TW02 base100 min40 ranks0/1/5→100/95/75；base39 rank2→35；base1000 rank99 min50→500。全套**516通过/0失败**，0警告0错误。
- 正常实机PID1896（全部Debug开关false）启动新Core：自身Error0；`EXPLICIT-INSTALLED ...2/2;2/2;1/1`；`NativeTalentStateRepair added219`（旧迭代档仍缺原生状态）；`NativeTalentSnapshot REV1 ...TW01..TW05=0 TWK02=0`。正常down归档`LogOutput-20261220_124949-final-pid1896.log`1,015,893B、证据`docs/runtime-normal-core-load-v1.2.log`。验证的是部署新Core可加载/快照正常，不是TW01/TW02实际工坊效果。
- 最终Release/部署一致：DLL2,340,864B SHA256 `437D5827EF3F13987BB6208CAB763B3FE265262152B33899549753AE3E647A70`（未变）；Core67,072B `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；有效Debug全false，游戏已停。
- 仍仅纯策略/测试：TW01/TW02/TW03/TW04均未接真实炼金工坊自动循环、供电、库存、每建筑持久或产出；无真实额外物品发放；TW05只读QualityEngine桥接，TWK02是当前唯一接实际玩家校准台产出的原生普通/关键效果。其余节点/工坊/战斗/XP等仍未完成。


## 41. 第84轮：真实原生TW01–TW05→正式快照→WorkshopTalentPolicy/QualityEngine链实机PASS（仍纯计算）
- 新增Debug `NativeWorkshopPolicyBridgeSelfTest`，稳定加载后仅内存临时设置真实原生TW01=3/TW02=2/TW03=1/TW04=2/TW05=1（保留maxlevel等字段），调用正式`AtelierNativeTalentSnapshot.Refresh(history)`。不修改物品/背包/建筑。
- PID24840日志：REV1全0→REV2 `TW01=3;TW02=2;TW03=1;TW04=2;TW05=1`→`[NativeWorkshopPolicyBridge] PASS ranks=[3,2,1,2,1]`：
  - TW01 `AutoCycleTicks(base100,rank3,minPct50)=88`（示例下限40?实际传50，百分率88%→88 ticks）；
  - TW02 `AutoPower(base100,rank2,minPct40)=90`；
  - TW03 `ManagedBufferStackCap(base64,rank1)=72`；
  - TW04 `ApplyBatchCompletion(progress9,+rank2,auto)=余1,requestedExtra1`；
  - TW05同一Core QualityEngine例场景输出品质58。
  - `exampleMinPctAreTestInputsOnly=true;inventoryMutation=false;actualWorkshop=false;nativeStateRestoredPending=true`。
- finally恢复原生TechState并Refresh→REV3全0 `RESTORED nativeRanks=[0,0,0,0,0] inventoryUntouched=true`；自身Error0。正常down归档`LogOutput-20261220_125437-final-pid24840.log`4,415,391B、证据`docs/runtime-native-workshop-policy-v1.2.log`。
- **通过范围**：真实原生等级已能通过正式快照进入新Core五条普通炼金效果计算（TW01/TW02示例配置，TW03/TW04/TW05）。**未完成**：无真实炼金工坊建筑/自动循环/库存/产出物；TW01/02未使用定稿最终MinTimePct/MinPowerPct（值仍缺）；TW04额外请求未实际发放/未受空间限制/未每建筑持久；TW03未写库存；TW05未写实际产物品质；库存与放射状态在本自检未动。不能把该PASS称作五天赋实际玩法效果。
- 最终Release/部署一致：DLL2,344,448B SHA256 `5847A80994A2DCBFF856739182EEAAD969F0D96AA68E4F274A18C9620FCD3143`；Core67,072B `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；Core测试516/0，0警告0错误；全部Debug false，游戏已优雅停。


## 42. 第85轮：更正“原生TechState未跨盘持久”误判——显式LastExit读回已有219条，无需再次补
- 此前普通`dev-loop -Mode up`观测每次`NativeTalentStateRepair added219`，据此§31等称“补的原生状态未保存/每次旧档缺”。本轮不改代码，仅正常配置开启现有`CalibrationStationPersistVerify=true`（实际为显式`DSPGame.StartGame(LastExit='_lastexit_')` harness），加载PID24840正常down保存的档。
- PID30984日志：启动默认自动档先`NativeTalentStateRepair added=219`并`NativeTalentSnapshot REV1`；随后`VERIFY-REQUEST-LOAD via LastExit`→`IMPORT-DONE initialized=True points=1 level=1`→`RELOAD-PROGRESSION initialized=True...`；此后持续帧运行**无第二次NativeTalentStateRepair日志/无缺失补写**。因EnsureMissing每个稳定帧调用且仅在added>0打印，说明LastExit字典已含全部219新ID原生初值，原生存档成功跨盘保存/读回。
- 更正：默认启动加载的是旧`_autosave_0`而非最后退出档，它未包含较晚补入的新ID，所以需要Repair；不是LastExit/原生保存丢失。旧v0.4档不支持不迁移政策不变；新档由SetForNewGame初始化；开发LastExit档现証原生219状态持久。仍需最终真新档全链验证，但不再把此列为持久化缺陷。
- 本轮只验证/更正文档，无源码变更/无新构建；最终仍第84轮DLL2,344,448B `5847A80994A2DCBFF856739182EEAAD969F0D96AA68E4F274A18C9620FCD3143`、Core67,072B `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；全部有效Debug（含PersistVerify）恢复false；PID30984自身Error0、正常down归档`LogOutput-20261220_125749-final-pid30984.log`1,505,050B、证据`docs/runtime-lastexit-native-states-v1.2.log`。


## 43. 第86轮：全部17炼金普通+7关键原生等级→快照→AlchemyTalentRanks 24字段映射实机PASS（无生产变更）
- 新增Debug `NativeAlchemySnapshotAllNodesSelfTest`：稳定后在内存给全部17炼金普通设不同curLevel（循环1..5，确保无全相同掩盖错位）、7关键设原生completed（max1/cur1/unlocked=true测试夹具）；刷新正式快照，按`AlchemyTalentRanks`各同名公开字段用反射逐项对比预期。
- PID44600：`REV1`全0→`REV2`（如TW01=3/TW02=4/TW03=5/TW04=1/TW05=2/TWK02=1）→`[NativeAlchemySnapshotAll] PASS checked=24/24;normalMapped=17;keyMapped=7;mismatches=0;source=nativeTechStatesOnly;inventoryUntouched=true;actualWorkshop=false`。覆盖TS01–06、TA01–06、TW01–05、TK01–03、TAK01–02、TWK01–02全部24字段；无错位/漏字段。
- finally恢复原TechState并Refresh：`REV3`全0；`RESTORED nonZeroRanks=0;testedProbeFields=[TS01,TS06,TA06,TW05,TK01,TWK02];inventoryUntouched=true`。正常down归档`LogOutput-20261220_130310-final-pid44600.log`4,703,046B、证据`docs/runtime-native-alchemy-all-mapping-v1.2.log`。
- 通过范围仅全量原生等级到Core效果输入字段映射正确，为后续工坊消费提供可信输入。**未新增/未实现生产效果**：这些TS/TA/TW关键实际运行效果仍未接入真实炼金工坊、库存、合成、物品、战斗/掉落；TWK02仍唯一真实生产消费定向样本；TW05只读QualityEngine，TW01–04纯策略未接循环；本测试只临时状态，无物品变动。
- 最终Release/部署一致：DLL2,347,520B SHA256 `6F906D540DA3E9985AAA463AF63E9793D88391AC6AE996A79DDDCDF73A5F4A03`；Core67,072B `3EB4C37BFC196ECA0C9419846E5A5054B84ACF2CCEF0A4D852633F2E35888E0C`；Core测试516/0、0警告0错误；全部Debug开关false，游戏已停。


## 44. 第87轮：TW04事务式额外产出规则补齐（仓满不丢进度/部分发扣对应点/重试不重复）并正常加载新Core
- 旧`ApplyBatchCompletion`先扣10再返回requestedExtra，若真实产物仓满调用方难以回退；保留旧函数供既有纯测试/桥接，新增`ApplyBatchCompletionTransactional(progress,tw04Rank,automatic,Func<bool> tryGrantOneExtra)`返回`BatchCompletionResult{Progress,GrantedExtraOutputs,HasUngrantedThreshold}`：自动先累计，循环当≥10先调用发放回调；成功才扣10并计granted；回调false立即停止，保留≥10待发并标HasUngrantedThreshold；手动不累计不调用回调。
- 4条新Core断言：progress9+rank5→14，满仓回调false→granted0、progress14、attempt1；progress19+rank15→34，仅前2次成功则granted2、扣20、余14、attempt3；再次retry(progress14,rank0,true,true)→granted1、余4；手动progress9不调用回调仍9。全套**520通过/0失败**，0警告0错误。
- 正常实机PID48548（Debug全false）部署后新Core加载：自身Error0；`NativeTalentSnapshot REV1`全0正常；正常down归档`LogOutput-20261220_130650-final-pid48548.log`1,058,012B、证据`docs/runtime-normal-core-load-v1.2.log`。仅验证新Core加载，无实际工坊/物品发放调用。
- 通过范围：Core已为TW04提供生产可用的“先发后扣、失败保留、重试不重复”原子语义（单线程回调模型）。**未接真实工坊**：无建筑、产物仓容量传递、实际AddItem/输出物品、每建筑持久化、自动循环事件源；事务回调模型未在DSPCore存储/parallel factory中运行测试；回滚若回调分配物品后后续异常不在纯函数范围。不能称实际分装额外产出已生效。
- 最终Release/部署一致：DLL2,347,520B `6F906D540DA3E9985AAA463AF63E9793D88391AC6AE996A79DDDCDF73A5F4A03`（未变）；Core67,584B `C37D20E146224E48A974BCAB407CC646453B5B6C95DCBFA553F471181295E1BC`；全部Debug false，游戏已停。


## 45. 第88轮：TW04每建筑状态容器与导出/恢复边界（纯Core，无建筑/无实机）
- 新增`WorkshopBatchProgressState`：每实例独立`Progress`、`OnAutomaticCompletion(rank, tryGrantOneExtra)`调用事务式规则并写回结果、`OnManualCompletion()`不变/不回调、`ExportedProgress`只读DTO供未来原生组件/AIC2每建筑持久化；构造负进度抛异常。
- 新增2条Core断言：A(progress9)+rank2发1→A余1；B手动仍0；从A.ExportedProgress=1恢复新对象连续五次rank2：1→3→5→7→9→11发1余1，且原对象A仍1，证明实例独立与DTO恢复可复制。首次构建因`BatchCompletionResult`嵌套类型在新外部类未限定而CS0246；改`WorkshopTalentPolicy.BatchCompletionResult`后**522通过/0失败**、0警告0错误。
- **未实机/未接入**：本轮未启动游戏；Core新二进制已部署，插件DLL未变。尚无炼金工坊建筑组件持有此对象、无DSPCore原生序列化或AIC2字段绑定、无回调接真实StorageComponent/自动循环；纯Core持久化DTO测试不等同真实存档往返。因此TW04实际额外产出、仓满保留跨盘、每建筑进度仍非可玩功能。
- 最终Release/部署一致：DLL2,347,520B `6F906D540DA3E9985AAA463AF63E9793D88391AC6AE996A79DDDCDF73A5F4A03`未变；Core68,096B `126CFB24EEBADB86A68EDF4DBEFBE44B27FB65F79E3ABA6ABCE15F0E86D9A58E`；有效Debug保持全false，游戏保持停止。


## 46. 第89轮：迁移旧TalentBackendSelfTest方向段至原生TWK02夹具，旧兼容回归PASS（非v1.2主路径）
- 第80轮把生产方向判定切到原生快照后，旧`TalentBackendSelfTest`仍用旧`unlockedKeys`后调`SelectCalibrationTemplate`，已知会FAIL。本轮仅迁移该旧自检：在原有旧钱包分配/凭证解锁断言后，临时内存将真实原生TWK02 set max=1/cur=1/unlocked=true并Refresh；选gamma；随后立即恢复原原生条目/存在性并Refresh；finally再兜底恢复。不改生产旧钱包后端/不将旧分配作主玩法。
- PID34044实机`[TalentBackendTest] PASS`：旧负向 insufficient/invalidLevel/overRank/keyAsNormal/missingItem/failedPrereq/noConsumeOnFail、正分配TW04=2/TW05=1、旧凭证解锁扣件、adapterRoundTrip、reset refunded3/points10/key preserved、resetAgain refunded0 全过；方向段原生临时完成后`direction=[calibrationTemplate=2;mode=direction-locked;MK=random;rarity=random]`。
- 快照日志REV1 TWK02=1是测试夹具临时态（自检早于常规刷新），REV2恢复TWK02=0，最后REV3全0；`RESTORED points=0 TW04=0 TW05=0 TWK02=False template=-1 prismInventory=0 tuningInventory=0`。无自身Error，正常down归档`LogOutput-20261220_132721-final-pid34044.log`4,686,867B、证据`docs/runtime-legacy-backend-selftest-migrated-v1.2.log`。
- 更正§37/§80/§81说明：旧TalentBackendSelfTest方向段已不再预计失败且实机通过；旧allocate/unlock/reset仍为兼容调试后端，生产v1.2原生路线独立，不应据此称旧钱包功能重新成为主路径。
- 最终Release/部署一致：DLL2,348,032B SHA256 `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`；Core68,096B `126CFB24EEBADB86A68EDF4DBEFBE44B27FB65F79E3ABA6ABCE15F0E86D9A58E`（未变）；Core测试522/0、0警告0错误；全部Debug false，游戏已优雅停。


## 47. 第90轮：用户明确暂缓TW01/TW02生产接入（保留参数化纯策略）
- 第90轮就TW01/TW02缺少`MinTimePct/MinPowerPct`具体值及保底/floor顺序发起确认；用户选择“暂缓TW01/TW02，先保留参数化纯策略”，并要求其不在电脑前时将需要决策的项目放到最后统一列出。
- 因此后续不再阻塞等待这两项配置、不猜默认值、不把示例下限用于生产；保留`AutoCycleTicks/AutoPower`纯函数与测试，待最终数值拍板后再接自动循环。后续只推进无需决策的工程/验证工作。
- 本轮无源码/构建变更；最终仍第89轮DLL2,348,032B `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`、Core68,096B `126CFB24EEBADB86A68EDF4DBEFBE44B27FB65F79E3ABA6ABCE15F0E86D9A58E`，测试522/0全Debug false游戏停。


## 48. 第91轮：原生基础等级＋五槽装备临时加成→有效等级纯Core聚合（未写Mecha）
- 定稿v1.2明确：仅已研究≥1级战斗普通节点可吃装备；`effectiveRank=min(MaxLevel,baseRank)+min(3,gearBonusTotal)`，可临时超过MaxLevel（如base5+gear2→7），不写回TechState；卸下回基础；炼金普通与关键不吃装备。采用较新正式规则装备合计上限+3（早期示例有+2，已按文档行46/70）。
- 新增Core `NativeCombatEffectiveRanks.cs`：`NativeTalentEffectiveRanks.CombatNormal(nativeBaseRank,maxLevel,equipmentBonusTotal)`；`OrdinaryWithoutGear(base,maxLevel)`；`Key(effectivelyUnlocked)`。非法maxLevel≤0抛异常。旧`TalentState.EffectiveRank`保留仅为历史兼容（base3/夹6旧口径），v1.2生产效果不得再调用它作为最终有效等级。
- 新增4组Core断言：CombatNormal(5,5,2)=7、(1,5,2)=3；gear5钳+3→8、负gear忽略→5、base9先钳5再+3→8；未研究base0+gear3→0、无装备普通克制/夹Max5；Key(true/false)=1/0。总计**526通过/0失败**，0警告0错误。
- 本轮未实机/未接战斗写回：只部署新Core，插件未改；不修改玩家Mecha任何字段、不改变任何伤害/护盾/HP。实际战斗属性公式表、装备五槽总加成接入此聚合、Mecha字段基线/恢复/存档、外部黑雾战斗语境仍远未完成。
- 最终Release/部署一致：DLL2,348,032B `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`未变；Core68,608B `D3AB7F4E452F2031387C4A74D5ED489E0E4F261F42887D46746AFA7B3BF625A8`；全Debug false，游戏保持停止。


## 49. 第92轮：原生基础表＋真实五槽GearCatalog节点加成→战斗普通有效等级表（纯Core，未写Mecha）
- `NativeTalentEffectiveRanks`新增`ForCombatNode(nodeId,nativeBaseRank,gearNodeBonuses,maxLevel=5)`与`BuildCombatNormalTable(native ids,nativeBaseRank,gearBonuses,maxLevel)`：仅接受`CombatTalentCatalog.IsCombatNormalNodeId`，非战斗普通（如TW04/关键）抛ArgumentException；装备表可为空；仍由`CombatNormal`限制未研究0/base钳Max/gear总上限3。与旧`EquipLoadout.ComputeNodeBonuses()`五槽合计已按节点≤3的输出兼容。
- 3组新测试用真实`GearCatalog.Variants`：动态选包含`combat.fire.r01.common`的加成件逐槽装备成真实`EquipLoadout`，取`ComputeNodeBonuses`动态预期；表中fire.r01 base1→`1+min(3,rawGear)`，未研究fire.r02→0，survival基5无该装备加成→5；空loadout对base5恢复/保持5；对TW04调用抛ArgumentException拒绝装备加成。总计**529通过/0失败**，0警告0错误。
- **未实机/未写回**：仅Core构建/测试/部署，本轮未启动游戏；尚未由插件把真实原生156战斗普通curLevel表与当前AIC2五槽loadout代入此构建器，亦无保存后的实战Mecha/伤害/护盾改动。真正属性公式聚合（三系普通数值/关键机制）仍缺。旧`TalentState.EffectiveRank`历史兼容保留不可作v1.2最终口径。
- 最终Release/部署一致：DLL2,348,032B `57163DCD8A6CAEF35BBD3B224F78EE408C4180134F135B48D1222E033E1B464C`未变；Core69,120B `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；全部Debug false，游戏保持停止。


## 50. 第93轮：正式快照接入156战斗普通有效等级表（原生base＋当前五槽loadout签名），普通实机加载PASS
- `AtelierNativeTalentSnapshot`扩展：Refresh签名纳入当前`RuntimeTalentState.loadout[5]`字符串；构建经GearCatalog校验的`EquipLoadout`并ComputeNodeBonuses（每节点钳≤3）；用真实156战斗普通节点原生curLevel＋该gear表调用`NativeTalentEffectiveRanks.BuildCombatNormalTable`，缓存`CombatNormalEffective`只读字典。Alchemy Key/普通仍原路径。
- Refresh日志新增`combatNormalEffectiveBuilt=156;gearNodes=n;loadout=...`；RepRevision gear变化也触发重建。Interop `talent.native.snapshot`扩展：输入炼金ID仍返回rank；输入战斗普通ID调用`DescribeCombat`返回effectiveRank/gearBonus/maxLevel/loadout/revision；关键返回effectiveBinary且gearApplied=false。不写旧钱包、不写Mecha、不改TechState。
- PID12088全Debug false普通实机：`REV1 ... combatNormalEffectiveBuilt=156;gearNodes=0;loadout=-|-|-|-|-;consumer=CoreQualityEngine+CoreCombatEffectiveTable;source=nativeTechStatesAndEquippedLoadout`；自身Error0。当前试验档loadout空，因此实机仅验证构建156表/空装/base0恢复路径；真实五槽GearCatalog加成表已由Core测试，但**未在实机装备loadout变化下重验缓存revision/数值**。
- 本轮纯集成/加载；仅缓存计算，未将有效等级用于实际战斗效果/Mecha写入。战斗具体属性公式、技能、装备实战仍未完成。正常down归档`LogOutput-20261220_142654-final-pid12088.log`4,903,467B、证据`docs/runtime-snapshot-combat-table-v1.2.log`。
- 最终Release/部署一致（Core未变）：DLL2,350,592B SHA256 `22C44C0406CA9ED4B278236E40E1A651DA9704EF90D85E1530EFB63B449FCA4C`；Core69,120B `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；Core测试529/0、0警告0错误；全部Debug false，游戏已停。


## 51. 第94轮：真实GearCatalog装备入内存loadout→快照有效等级+1实测、卸装回基础、保存恢复PASS
- 第93轮空装实机不足以证明装备生效。首次`NativeCombatSnapshotGearSelfTest`探针选`combat.fire.r01.common`无任何Gear变体加成，FAIL no-real-gear-variant；同时reveal第92Core测试动态探针rawGear=0只是空加成伪覆盖。修为真实有加成的`combat.fire.r06.c0`（光子长矛主炮系Eligible），并要求Core测试`probes.Count>0 && rawGear>0`。
- PID16720实机：基线`REV1 combatNormalEffectiveBuilt156/gearNodes0/loadout空`；临时真实`GearCatalog`变体`gear.photon_lance.mk1.fine.tpl0`入自管内存loadout，原生probe curLevel=1，Refresh→`REV2 gearNodes=2`（该变体两项非零bonus）；`[NativeCombatSnapshotGear] PASS probe=combat.fire.r06.c0;nativeBase=1;realGearVariants=1;rawGearTotal=1;effectiveEquipped=2;expected=2;revisionEquipped=2`。卸装保留原生base1→REV3 gearNodes0、effectiveAfterGearRemoved=1（不写基础）；finally恢复原生cur0及原空loadout→REV4全基线、RESTORED loadout空/nativeCur0/revision4。
- 通过范围：真实装备加成经GearCatalog/EquipLoadout.ComputeNodeBonuses/正式快照有效表生效于只读查询；装备只临时加有效等级、不写回原生基础；卸下恢复；空装/基线恢复；自身Error0。未写Mecha/战斗伤害，未实际装备存档/战斗实战；该测试只是内存loadout，无物品改动，finally恢复。
- 最终Release/部署一致：DLL2,354,688B SHA256 `9FCE8C7F8451F506E7151BFF5E6D0FD7465F67930A94868F6883B2550A63EFB8`；Core69,120B `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；Core测试529/0、0警告0错误；全部Debug false；正常down归档`LogOutput-20261220_145159-final-pid16720.log`10,042,864B、证据`docs/runtime-native-combat-gear-snapshot-v1.2.log`。


## 52. 第95轮：真实换装/卸装与Interop查询即时刷新快照（消除30tick缓存窗）
- 第94轮证明loadout→快照正确，但`Host.EquipGear/UnequipGear`只经`SyncGearBonuses`同步历史旧钱包TalentState.gearBonuses，正式快照仍靠Update每30tick兜底；`Describe/DescribeCombat`直接读缓存。修改`SyncGearBonuses`在写入旧兼容字段后，若`GameMain.history!=null && OwnedRuntimeTechIds.Count==219`立即`AtelierNativeTalentSnapshot.Refresh`。`AtelierNativeTalentSnapshot.Describe`与`DescribeCombat`每次查询前也Refresh；签名未变则O(1)字符串比较不增REV。
- 因此玩家/Interop真实装备或卸下后，同一调用栈返回前正式CombatNormalEffective已更新；随后读取/查询不会得到旧装备有效等级。旧`EquipmentEffectiveRank`仍历史兼容，不应当v1.2有效等级最终来源。
- PID33152全部Debug false普通实机启动：自身Error0，`REV1 ... combatNormalEffectiveBuilt=156;gearNodes=0;loadout空`；正常down归档`LogOutput-20261220_150324-final-pid33152.log`384,086B、证据`docs/runtime-snapshot-gear-refresh-v1.2.log`。**本轮未通过Host真实EquipGear实机操作装备**，仅普通加载与代码路径；即时刷新效果未单独实机采样，装备→快照的正向/卸装恢复证据仍采用第94轮直接内存loadout测试。无战斗写回/实际装备存档测试。
- 最终Release/部署一致：DLL2,354,688B SHA256 `19CA8294BA4698310EF884B71E6E662328A72A16A5A8ECDBA9B19424CB8AE24E`；Core69,120B `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；测试529/0、0警告0错误；全Debug false游戏已停。


## 53. 第96轮：真实Host.EquipGear/UnequipGear→SyncGearBonuses立即刷新正式快照实机PASS（无手动Refresh）
- 第95轮即时刷新仅普通加载未实机穿脱。本轮把`NativeCombatSnapshotGearSelfTest`改为真实调用`Host.EquipGear(gear.photon_lance.mk1.fine.tpl0)`与`Host.UnequipGear("maincannon")`，两调用之间/之后不调用Refresh；只设置原生probe r06.c0 cur1；finally恢复原loadout、旧兼容gearBonuses字典和原生cur/存在性。
- PID27836：REV1基线空装gear0→原生probe cur1刷新REV2（gear0/base有效1）→Host Equip成功返回后立即`REV3 gearNodes=2 loadout=gear.photon_lance.mk1.fine.tpl0...`且`effectiveEquipped=2`（rawGear1）→Host Unequip成功返回后立即`REV4 gearNodes0/loadout空/effectiveAfterUnequip=1`，原生仍base1→finally恢复旧gearBonuses0/空loadout/cur0后REV5全0。PASS日志`hostEquipPath=true;manualRefreshBetween=false;revisions=2→3→4;effectiveEquipped2 expected2;effectiveAfterUnequip1;stateAfterUnequip1`；Equip/Unequip返回文本均ok含slot/variant。自身Error0。
- 这补上第95轮即时性缺口：真实生产Host装备/卸装方法返回前，正式原生天赋有效等级快照已重建并可被后续消费者读取；仅内存/测试最终恢复，不保存测试装备。仍只读有效等级表，没有实际战斗属性公式/Mecha写回/战斗实战/物品校准改动。
- 最终Release/部署一致：DLL2,354,688B SHA256 `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`；Core69,120B `653E399880B5ED8F7FD4D5BDFA8B5E414BF0C53BB698AB57CE79FCF38DC27C43`；Core测试529/0、0警告0错误；全部Debug false，正常down归档`LogOutput-20261220_151705-final-pid27836.log`3,954,558B、证据`docs/runtime-native-combat-gear-immediate-v1.2.log`。


## 54. 第97轮：TW04每建筑进度账本WorkshopBatchLedger纯Core与导出/重建测试
- 新增`WorkshopBatchLedger`（Core）：按非空稳定buildingKey字典持有独立`WorkshopBatchProgressState`；`GetOrCreate/OnAutomaticCompletion(buildingKey,rank,tryGrant)/OnManualCompletion/Remove/ExportSnapshot/FromSnapshot`。空/空白key抛ArgumentException；Export复制字典，FromSnapshot重建独立状态；重复/未知Remove安全false。供未来真实工坊组件把各建筑进度绑到AIC2/原生存档。
- 2条新Core断言：新账本A auto rank12→发1余2；B手动0独立；Export含A2/B0；从快照重建后B rank9→余9发0；导出A仍2；空白key抛异常、Remove B后导出无B。总计**531通过/0失败**，0警告0错误。首次构建漏`using System.Collections.Generic`已修为纯编译问题。
- **未完成/未实机**：仅纯内存Core账本，本轮未启动游戏；尚未由任何真实炼金工坊建筑持有或调用；未接AIC2/原生组件序列化、buildingKey（如实体ID）生命周期、拆建/迁移；未接真实Storage AddItem/自动循环/手动模式。FromSnapshot为内存往返，不是磁盘存档。不能称实际TW04额外产出/持久已落地。
- 最终Release/部署一致：DLL2,354,688B `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`未变；Core70,144B `E0971280ACC9C71CB4E9419633833A84E75901DF657C6204FCDF10C6251C99C4`；有效Debug保持全false，游戏保持停止（新Core尚未下次实机加载确认）。


## 55. 第98轮：第97轮新Core普通实机加载确认（无新功能）
- PID43184全部Debug false普通启动新Core/E097...：自身Error0；`EXPLICIT-INSTALLED CanEnqueueTech=2/2;CanEnqueueTechIgnoreFull=2/2;TechUnlocked=1/1`；`NativeTalentSnapshot REV1`含Alchemy及`combatNormalEffectiveBuilt=156;gearNodes=0;loadout空`。正常down归档`LogOutput-20261220_152607-final-pid43184.log`327,188B、证据`docs/runtime-normal-core-load-v1.2.log`。
- 本轮仅补“新Core已实机加载无错”的确认，不新增玩法/不改源码/不改哈希；WorkshopBatchLedger仍纯Core未接建筑/AIC2；有效战斗表仍未写Mecha。最终DLL2,354,688B `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`；Core70,144B `E0971280ACC9C71CB4E9419633833A84E75901DF657C6204FCDF10C6251C99C4`；测试531/0全Debug false游戏停。


## 56. 第99轮：收束状态审计（无代码/无新玩法）
- 新增`docs/CURRENT_IMPLEMENTATION_STATUS.md`并从README置顶链接：把已实机进入真实行为（标签/研究/旧科技/发件/校准TWK02）、只读效果计算（等级→质量/战斗有效表）、纯Core规则（TW01–05/事务Ledger）、原型调试与未完成模块明确分层，附最终哈希与决策清单。避免将局部Core/DEBUG PASS误报完整可运行。
- 无源码/构建/游戏运行改动；最终仍第98轮确认的DLL `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`、Core `E0971280ACC9C71CB4E9419633833A84E75901DF657C6204FCDF10C6251C99C4`，测试531/0，全Debug false游戏停。


## 57. 第100轮：战斗三系前4行12个共通普通天赋→纯Core百分比修正表（未写Mecha）
- 从冻结绑定文本逐项确认12个R1–4共通节点的线性公式：fire.r01 WeaponDamagePct +4/rank；fire.r02 WeaponEnergyCostPct −5；fire.r03 WeaponFireRatePct +3；fire.r04 WeaponRangePct +5；survival.r01 MaxHpPct +5；survival.r02 ShieldCapacityPct +6；survival.r03 ShieldRechargePct +6；survival.r04 DamageTakenPct −2；mobility.r01 WalkSpeedPct +4；mobility.r02 FlightSpeedPct +4；mobility.r03 WarpSpeedPct +3；mobility.r04 MoveEnergyCostPct −5。
- 新增Core `NativeCombatModifiers.Evaluate(IDictionary<string,int> effectiveRanks)`→`CombatModifierTotals`12项；PerRankEffects固定12条；非这12 ID（其它战斗普通/关键/炼金）忽略；缺项/负/0不贡献；输入应是`AtelierNativeTalentSnapshot.CombatNormalEffective`有效等级（已含装备可超基础Max）。纯百分比聚合，不决定游戏实际属性基数/叠加顺序/舍入/写回。
- 3组测试：输入12个有效等级（含装备超上限例fire.r01=8→+32%、survival.r02=5→+30%、mobility.r04=8→−40%，另有非共通r06=99与TW05忽略）逐项验证全部12值；PerRankEffects.Count=12；null输出全0。总计**534通过/0失败**，0警告0错误。
- **尚未接入实际战斗**：不修改Mecha/武器/护盾/移动/能耗，不决定这些百分比应用到原版哪个字段或外部黑雾战斗接口；无实际伤害/生存/实战验证；其余战斗普通144项与39关键机制尚未公式化/写回。仅Core部署，本轮未实机加载确认。
- 最终Release/部署一致：DLL2,354,688B `01A6A3DAAF5502921AD0B4066B2249723A90D63B51437A952B5A3EB543E94898`未变；Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；有效Debug全false，游戏保持停止。


## 58. 第101轮：12项战斗共通修正缓存接入正式快照，普通实机空基线加载PASS
- `AtelierNativeTalentSnapshot`新增`CombatModifiers:CombatModifierTotals`；Refresh构建CombatNormalEffective后立即`NativeCombatModifiers.Evaluate(combatTable)`，日志新增`combatCommonModifiers=damagePct..,energyCostPct..,fireRatePct..,rangePct..,maxHpPct..,shieldCapPct..,shieldRechargePct..,damageTakenPct..,walkPct..,flightPct..,warpPct..,moveEnergyPct..`；消费者标记扩为CoreQualityEngine+CoreCombatEffectiveTable+CoreCombatModifierTotals。装备/等级签名变化重建表并重算修正；不写Mecha。
- PID7180全部Debug false普通启动：ownError0；`REV1 combatNormalEffectiveBuilt156; combatCommonModifiers`全12项0、gearNodes0、loadout空；`consumer=...+CoreCombatModifierTotals`。只证明空基线缓存接入，未在实机设置非零原生等级/装备后验证修正缓存；非零12项精确和由Core534测试覆盖（例fire.r01有效8→+32%、mobility.r04有效8→−40%）。
- **仍未接实际战斗**：未将CombatModifiers应用到武器伤害/耗能/射速/射程、HP、护盾、移动或Mecha；未验证装备加成对战斗实战影响；其余144普通/39关键未公式化。正常down归档`LogOutput-20261220_155036-final-pid7180.log`327,522B、证据`docs/runtime-snapshot-combat-modifiers-v1.2.log`。
- 最终Release/部署一致：DLL2,354,688B `39914DD85534799F4C55A7DB42A3322A232BB7404FD78629335B30E283FB8EA8`；Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；Core测试534/0、0警告0错误；全部Debug false，游戏已停。


## 59. 第102轮：非零原生等级→正式快照CombatModifiers实机PASS（仍不写Mecha）
- 新增Debug `NativeCombatModifiersSnapshotSelfTest`：稳定后仅内存临时设真实原生fire.r01.common=2、survival.r02.common=3、mobility.r04.common=4，Refresh快照；断言12项缓存精确值；finally恢复原TechState并Refresh。
- PID26796：REV1全0→REV2 `combatCommonModifiers=damagePct8,energyCostPct0,fireRatePct0,rangePct0,maxHpPct0,shieldCapPct18,shieldRechargePct0,damageTakenPct0,walkPct0,flightPct0,warpPct0,moveEnergyPct-20`；`[NativeCombatModifiersSnapshot] PASS nativeRanks=[fire.r01.common2,survival.r02.common3,mobility.r04.common4];...;revision=2;mechaMutation=false;inventoryMutation=false`。finally REV3同表全0、RESTORED damagePct0/shieldCapPct0/moveEnergyPct0。自身Error0。正常down归档`LogOutput-20261220_160346-final-pid26796.log`8,796,498B、证据`docs/runtime-native-combat-modifiers-snapshot-v1.2.log`。
- 通过范围：真实原生等级经正式快照→156有效表→12项共通战斗修正缓存非零值实机正确，恢复/无物品无Mecha。**仍未应用**：未写武器伤害/耗能/射速/射程、HP、护盾、移动或Mecha；未实战；装备对12项无直接加成（装备只作用支路后段，仍影响各自未公式节点）；其余144普通/39关键未完成。
- 最终Release/部署一致：DLL2,358,272B SHA256 `A7AE20F29B1E282FF410AD5D7D8C027DC563DC757FADA4814EEB3870716BB686`；Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；Core测试534/0、0警告0错误；全部Debug false，游戏已停。


## 60. 第103轮：权威状态总表同步至第102轮（无代码/无玩法变更）
- 更新`docs/CURRENT_IMPLEMENTATION_STATUS.md`：战斗条目追加真实Host换装即刷、156有效等级表（含装备+3越级）、12个共通节点百分比缓存实机非零/恢复证据；B段明确只有12/156普通映射，不含其余144普通/39关键实际公式；部署基线改为第102轮DLL/Core哈希与534测试；保留未完成大模块与决策清单。
- 本轮仅文档校准，无源码/构建/运行。最终仍DLL2,358,272B `A7AE20F29B1E282FF410AD5D7D8C027DC563DC757FADA4814EEB3870716BB686`、Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；测试534/0；全Debug false游戏停。


## 61. 第104轮：过期运行时摘要/注释校正（无逻辑变更）
- `CalibrationStation`头注原称无供电门/TWK02未接，已改为真实的供电+输出仓门控、原生TWK02有效解锁时只收窄模板维度、MK/稀有度随机。Awake `Runtime stage`原称旧科技替换/Harmony未实现，更新为：单共享标签、校准台真实供电/输出、原生快照TWK02、219天赋注册、206旧机甲替换、Harmony门槛/有效解锁；明确列出实际炼金工坊/完整写回/战斗效果/正常XP凭证/最终新档UI仍未完成，指向权威状态文档。
- 仅改注释/日志文本，无行为/数据变更。PID4464普通Debug全false实机：新摘要正确输出、自身Error0；正常down归档`LogOutput-20261220_162122-final-pid4464.log`391,484B。
- 最终Release/部署一致：DLL2,358,784B SHA256 `4C6DD6C5FDF6EB208B51D58D3E07C9229B84151B68A44CE564C3F311A7AB40AC`；Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；测试534/0、0警告0错误；全Debug false游戏停。无新玩法。


## 62. 第106轮：TW04每建筑进度新增AIC2尾部字典workshopBatchProgress，并在内存codec回环PASS
- `PluginSaveState`新增`[CoreSaveField("workshop-batch-progress")] Dictionary<string,int> workshopBatchProgress`。`PluginStateCodec.Export`在pending后WriteDict；Import先默认空字典，若旧记录已到EOF则保留空，否则ReadDict；Reset清空。旧已验字段顺序完全未动，新字段仅尾部追加。
- 新增Debug `WorkshopLedgerPersistenceSelfTest`：仅内存把liveState.workshopBatchProgress设`entity:1001→2, entity:1002→9`，通过真实`PluginStateCodec.Export/Import`字节回环；回读字典2键值正确；`WorkshopBatchLedger.FromSnapshot`重建后对1002自动rank1→10触发gr1余0、1001仍2；finally恢复原字典。
- PID48572：`[WorkshopLedgerPersist] PASS codec=AIC2;serializedBytes=123;roundTrip=entity1001→2,entity1002→9;fromSnapshotThenAuto(1002,+rank1)=granted1,remainder0;otherEntityUnchanged2;inMemoryCodecOnly=true;realBuildingIntegration=false`；ownError0。旧记录启动导入成功（旧尾部pending后无字典仍可玩）；正常down新Export包含空字典尾（运行无异常）。
- **范围**：验证AIC2字段内存序列化格式/尾追加兼容/空默认/与Core Ledger对接；**未验证**带非空字典的跨进程磁盘保存读回、损坏/截断防护、真实建筑buildingKey生命周期。没有任何真实工坊读写该字段；仍无人发放真实额外物品。
- 最终Release/部署一致：DLL2,361,344B `23E0D8BC62AE8F5995AC33FF85549FC3C2F5F53B2DE6165F508A893A3DFB5A70`；Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；Core534/0、0警告0错误；全部Debug false正常down归档`LogOutput-20261220_163750-final-pid48572.log`6,173,462B、证据`docs/runtime-workshop-ledger-codec-v1.2.log`。


## 63. 第107轮：非空TW04每建筑进度AIC2跨进程磁盘往返PASS（真实建筑仍未接）
- 新增Debug `WorkshopLedgerDiskSeed/Verify`。Seed PID37204稳定>140s后设live `workshopBatchProgress=entity:1001→2,entity:1002→9`，日志SEED-READY；正常down存AIC2尾部。
- 新进程PID17268配置`WorkshopLedgerDiskVerify=true + CalibrationStationPersistVerify=true`显式StartGame(LastExit)：`IMPORT-DONE initialized=True...`/`RELOAD-PROGRESSION...`后读取字典正确；`WorkshopLedger.FromSnapshot`重建并对entity1002 rank1自动→发1余0，entity1001仍2；`[WorkshopLedgerDisk] PASS restoredFromLastExit=true;entries=entity:1001=2,entity:1002=9;fromSnapshotAuto1002rank1=granted1,remainder0;other1001=2;cleanupBaseline=true;realBuilding=false`。随后清空live字典`CLEANUP baselineProgressCount=0`并正常down保存干净基线。自身Error0。
- **通过范围**：非空每建筑TW04进度字典真实AIC2磁盘保存/新进程读回/重建Ledger计算正确/清理；AIC2旧字段pending等同时读回正常。**仍未完成**：无任何真实炼金工坊建筑持有该字典/调用Ledger；无真实buildingKey实体生命周期/拆建清理；无真实Storage发物/自动循环/手动模式；仍非实际TW04效果落地。
- 最终Release/部署一致：DLL2,363,904B SHA256 `89F869F01ACCD5AEDA8359594672C82C14C0FFFC1029FB21825394A0B4FF7C84`；Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`；测试534/0、0警告0错误；全部Debug false；正常down归档`LogOutput-20261220_165446-final-pid17268.log`5,964,105B、Seed归档`LogOutput-20261220_164908-final-pid37204.log`、证据`docs/runtime-workshop-ledger-disk-v1.2.log`。


## 64. 2026-12-20 用户回复五项：TW01/02释义、Dot-Mutators拆分方案、兼容边界、凭证方案、初始赠点
- 用户告知独立MOD `C:\WorkWork\DSP MOD\Dot-DSPMutators` 0.4.0（DSPCore0.2）实现战斗，要求迁入“经验升级”部分、将“加强黑雾”留在Dot并更新开发文档。已只读核对：40因子=22黑雾强化+18伊卡洛斯词条；`Progression.cs`混合玩家XP（科研+100/非direct；地面/太空击杀+5；三级三选一）与黑雾FogPeak扫描，共用状态/UI，不能整文件搬。
- 已写`docs/DOT_MUTATORS_SPLIT_AND_USER_REPLIES_20261220.md`：保留Dot敌方22词条/FogPeak/UI/补丁；Atelier接管原生科研/击杀XP、幂等AIC2经验账本及真实talent.point等级发件。18条玩家伊卡洛斯词条/三选一/补给舱去留方案A仅Atelier四系（推荐）、B整体迁Atelier双轨、C共享等级Dot保留词条，等待用户选择；本轮未改Dot/Atelier代码。
- 文档逐项说明TW01/TW02参数意义、NativeTalentStateRepair兼容说明（用户明确未装过本MOD旧档不兼容，当前自动补态与新政策不符，待改严格校验）、28凭证产出A完整炼金工坊/B原版制造台过渡/C混合/D非定稿，及开局赠点计数：现初始1已计等级线70；若此1用于补缺里程碑需额外初始+1即开局2，总数79→80，待确认。
- 本轮只读分析+文档；最终构建仍DLL2,363,904B `89F869F01ACCD5AEDA8359594672C82C14C0FFFC1029FB21825394A0B4FF7C84`、Core72,704B `4D8F7F0AEA82AC4FFAAA114875D3E58D0BC22E07CA00BEFDB6F83303C199E1F0`，534/0全Debug false游戏停。自动目标用户回来后未明确继续前仍暂停。


## 65. 2026-12-21前续（用户决定后执行，2026-12-20）
- 最终参数：TW01/TW02下限25%，先钳后floor，正基础至少1；Core常量默认+测试→539/0、0警告0错误。初始支持新档首次发2件=等级1基础1+开局赠礼1；部分交付差额进pending；旧已初始化不回溯。
- 新档政策：AtelierSaveCompatibility检查219 Owned native state完整；旧缺态日志INCOMPATIBLE并禁用进展/发点/快照重算；DevelopLegacyStateRepair默认false仅Debug。实机PID26240初始旧自动档INCOMPATIBLE missing219，随后LastExit COMPATIBLE219/219。
- Dot拆分A：Dot Catalog仅活动空玩家池（旧18定义退役不启用），Progression禁用玩家科研/击杀XP、入世界清Experience/Acquired/Offer，fog扫描/22敌方因子留原处；Atelier硬依赖Dot并迁入科研+100/击杀+5事件（排除Owned天赋防自循环），Core TalentExperienceLedger曲线，AIC2尾talentExperience，升级调现有真实发点+pending。实机Harmony显式安装结果含KillEnemyFinally=1/1;KillEnemyFinal=1/1，自身Error0；**XP非零事件/发点未实机验证**，仅Core曲线/编解码代码/事件附着实证。
- 凭证B→A：写VOUCHER_B_FIRST_DEVIATION_PLAN_v1.3.md，B代码未开始、临时耗量数值未定，不宣称28凭证可造。
- 构建：Atelier DLL2,370,560B `7C16047C1595F5BC90845BC258E1172B2DBDBB211DFB12FF7EEB92A15D3976F0`; Core `3337B532080A10F652638D3AB79AE97D7F1E671FD660B13FB504FC763621C44C`; Dot DLL120,320B `B59A202B2646E1017D31466AECF3CF122AD1BC7267443348A8DBBD0A7DF2E50A`（2警告未用旧XP字段）。归档LogOutput-20261220_174526-final-pid26240.log 637297B。


## 66. 第127轮：新档迁移XP曲线→真实等级发件非零实机PASS（注入证明，未杀敌自然源）
- 新增Debug `TalentExperienceSelfTest`：兼容且初始化完成后临时设xp0/itemLevel1/pending0，调用可信`Host.AddTalentExperienceAmount(100)`再`(135)`；验证XP0→100→235、等级1→2→3，真实`talent.point`库存1→2→3、pending0、各次awardedItems1/delivered1；finally取回新增2件并恢复账本。
- PID9176先旧自动档INCOMPATIBLE后显式LastExit COMPATIBLE219/219，EVENTS-ATTACHED；`[TalentExperienceTest] PASS ... proofOnlyNoKill;levelPositiveGrants=2;inventoryDelta=2;pending=0;r100=[ok=experience;...levelAfter=2;...awardedItems=1;deliveredItems=1;pendingItems=0;inventoryBefore=1;inventoryAfter=2];r135=[...xpAfter=235;levelAfter=3;...inventoryBefore=2;inventoryAfter=3]`；RESTORED xp0/itemLevel1/pending0/inventory1；ownError0。
- **边界**：XP值由可信方法注入，不是科研/击杀自然触发；科研事件回调与击杀Hook已安装但实际自然触发产生非零XP/杀敌发点未验证。该环境原档仅1件且已初始化，新档开局共2件/部分交付pending未实机验证。真实物品发放/恢复及曲线/跨级发件已实机。
- 最终DLL2,372,608B `835E5145E0D1BFAD654964D303091C3F2B90FCAE61B06DCA15D4A86C47FDE798`；Core`3337B532080A10F652638D3AB79AE97D7F1E671FD660B13FB504FC763621C44C`；Dot未变`B59A202B2646E1017D31466AECF3CF122AD1BC7267443348A8DBBD0A7DF2E50A`；Core539/0、0警告0错误；全Debug false，归档`LogOutput-20261220_175024-final-pid9176.log`3,857,806B、证据`docs/runtime-talent-xp-levelup-v1.3.log`。


## 67. 第130轮：凭证B候选表入纯Core数据与门控标记，测试542/0
- `VoucherTransitionCatalog`静态28候选配方；从Combat Keys按ItemId去重star/crown避免重复。所有输入临时原版ID/秒数；9冠冕、棱镜先稀有、秘典固定精英雾核心以只读标记，非执行门控。3测试→542/0、0警告0错误；未接RecipeRegistration、游戏内无B配方可造。新Core78,336B `7FDB3E0D3B562CC89DB5B0D3CA8DB55AA1E38F2305BF1E82A7CF9E03BAC63BE9`部署未实机；DLL未变`835E5145E0D1BFAD654964D303091C3F2B90FCAE61B06DCA15D4A86C47FDE798`；全Debug false游戏停。


## 68. 第135轮用户澄清：品质上限999、精英雾核既有资源、棱镜研究消耗
- 999是炼金品质上限（100→科技999），非堆叠；候选旗标改RequiresQualityCap999Tech。当前仅Core QualityCap=100公式，未实现品质上限科技/玩家品质系统，不能注册9冠冕绕过。
- 精英雾核既有：carrier.elite.echo T3回响/elite_t3.png、carrier.elite.crystal T2凝晶/elite_t2.png；候选秘典已引用这两个真实本地key，不新增物品/不调用Seedream。旧Loot后端不等于正常掉落闭环。
- 棱镜弃持久稀有标记，改ResearchUnlockConsumesRareVariant：计划由解锁研究科技消耗真实稀有变体；未实现研发成本/具体范围。VoucherTransitionInput支持本地key，测试543/0、0警告0错误；Core78,848B `ACD8BDC8635B1C92846AE0B9ABDDAAF52003718D3A3CD3C89F8550845A740639`部署未实机，DLL未变`835E5145E0D1BFAD654964D303091C3F2B90FCAE61B06DCA15D4A86C47FDE798`；全Debug false游戏停。


## 69. 第136轮：炼金品质上限100/999纯Core策略与测试
- 新增`AlchemyQualityCapPolicy`：BaseCap100/UnlockedCap999；`Resolve(bool qualityCap999TechCompleted)`；`Clamp(calculated,unlocked)`负归0、超限钳制；`RequireQualityCap999`未完成抛InvalidOperationException阻止冠冕动作。与旧`QualityRequest.QualityCap=100`纯公式兼容，不复用原版inc或Star4wish0–10。
- 2断言：未解锁100/解锁999；999/1234/负值钳制；冠冕动作在未解锁时拒绝；9条标记配方全为战斗`.crown`凭证，非堆叠/增产点。总计545/0、0警告0错误。
- **仍未实现**：未注册“品质上限999”原生科技、未把该策略接入实际工坊品质计算/冠冕配方的生效门控、无玩家可观察解锁；仅纯Core规则。B候选仍未注册游戏；棱镜研究消耗/精英核实际掉料闭环仍未实现。新Core79,360B `61F550A2EF4542BE9F7AE0D070F3E02035506A87AD3D0AA009A4CEF94EC0A4E2`部署未实机；DLL未变`835E5145E0D1BFAD654964D303091C3F2B90FCAE61B06DCA15D4A86C47FDE798`；全Debug false游戏停。


## 70. 第137轮：品质上限策略新Core普通实机加载确认（无新功能）
- PID48424普通配置全Debug false，新Core61F5…实际加载：Dot硬前置正常，Harmony显式安装CanEnqueueTech2/2、IgnoreFull2/2、TechUnlocked1/1、KillEnemyFinally1/1、KillEnemyFinal1/1；自身Error0；初始旧自动档INCOMPATIBLE missing219后最终COMPATIBLE219/219。正常down归档LogOutput-20261220_184648-final-pid48424.log388,051B。
- 仅加载确认；无源码/哈希变化。AlchemyQualityCapPolicy仍纯Core，未注册品质科技/未接实际工坊/未使冠冕可造。最终DLL2,372,608B `835E5145E0D1BFAD654964D303091C3F2B90FCAE61B06DCA15D4A86C47FDE798`；Core79,360B `61F550A2EF4542BE9F7AE0D070F3E02035506A87AD3D0AA009A4CEF94EC0A4E2`；Dot120,320B `B59A202B2646E1017D31466AECF3CF122AD1BC7267443348A8DBBD0A7DF2E50A`；测试545/0；全Debug false游戏停。


## 71. 停止开发交接（2026-12-20）
- 用户要求停止开发、整理文档并交给新对话。第一入口为现行 [HANDOFF_20261220.md](../../开发文档/HANDOFF_20261220.md) 与 [现行开发文档](../../开发文档/伊卡洛斯的炼金工房-开发文档.md)，汇总最终决定、实际代码变更、证据等级、Dot拆分、构建/运行/坑与后续顺序。
- 用户最后确认：品质上限999选A新增第220个独立原生科技，允许旧的219完整存档补建此科技零进度；本轮仅读TalentTechRegistration评估，未实现/未改219或部署。最终DLL2,372,608B `835E…`、Core79,360B `61F5…`、Dot120,320B `B59A…`，测试545/0全Debug false游戏停。
