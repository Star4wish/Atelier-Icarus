# Atelier-Icarus Seedream 5.5 图标管线（v0.4.0）

## 0. 最终结果（2026-12-19）

- **全部成功，未遇到5小时限额**：物品原画 **73/73**（首张手动+1张单资产验证+71张后台批量）、科技主题 **41/41**；`failed_this_run=0`、`stopped_reason=manifest_exhausted_or_filtered`。API模型均为 `doubao-seedream-5-5-261028`，未回退到其它模型。
- 最终成品：`Assets/Icons/` **104张** 80×80 PNG（15原画扩展为45装备稀有度成品 + 30材料/中间件 + 28凭证 + 1材料页派生图标，1,447,585 bytes）；`Assets/TechIcons/` **41张** 80×80 PNG（585,782 bytes）。
- 实机v0.4.0日志：`finalArtItems=238/238 embeddedFiles=104 talentArt=41/41 boundNodes=219`；238物品/15配方全数Applied；本MOD Warning/Error=0、图标/图集告警=0、grid重复=0。DspBridge `items497/recipes326`；最终PID35584健康并已优雅退出。
- 最终联系表：[item-icons-contact-sheet.png](../assets/item-icons-contact-sheet.png)、[tech-icons-contact-sheet.png](../assets/tech-icons-contact-sheet.png)。旧28张几何占位仅保留在 `assets/placeholder-icons/` 备份，不参与最终构建。
- 最终Release DLL `Atelier-Icarus.dll` 2,145,280 bytes，SHA256 `B1F825DE55BC0C8100AA7410FA0DDE2E3C4D4B4576149893558BD9CB58CA0B3C`；Core `E885085ED5562B7A473838547D20C6866CD02B9F2691158438605CAB09E9ACF2`；本地与部署哈希一致。

## 1. 为什么使用、如何使用

- 用户要求下一轮优先用 `seedream5-5` 完成所有所需物品、科技图标；遇到5小时限额则记录后继续其他开发。
- 使用 `byted-ark-seedream-skill` 官方入口；缓存路由里没有叫 `seedream5-5` 的别名，但确认为 **Seedream 5.5，模型ID `doubao-seedream-5-5-261028`**，`status=active, executable=true`。没有静默改用 Flash/Pro。
- 实际请求体：`model=doubao-seedream-5-5-261028,size=1K,response_format=url,output_format=png,watermark=false,optimize=false`。输出为1024×1024 RGB PNG（虽然部分预览工具显示为JPEG转码预览，磁盘原件 magic 为PNG）。
- Windows 工具进程未继承用户级 `ARK_API_KEY`；批处理脚本只从 User/Machine 环境读入本进程，再传给 Node 子进程，不写工程/日志。API Key 从不进入生成清单或结果记录。
- **透明背景限制**：Seedream 5.5 缓存声明 native_rgba 文生图，但当前技能执行器对 `--background transparent` 在提交前报“透明背景编辑需要1张带透明通道的参考图”，该次未消耗生成。最终采用不透明深靛工房底方形图标；80×80输出用RGBA圆角蒙版裁边。此限制已如实记录，后续如需透明抠图另做本地边缘处理。
- 原始图保存在 `assets/seedream-raw/named/`，每张有 `assets/seedream-results/<key>.json`（模型、prompt、源文件、时间、耗时）。批处理日志/状态在 `assets/seedream-raw/`；签名下载URL不写入归档。原始时间戳目录与下载缓存保留供溯源，不参与构建。

## 2. 原画清单

### 2.1 物品73张（`tools/seedream_manifest.py` → `assets/seedream-manifest.json`）

- **装备15张**：`gear_{base}_mk{1..3}` × 5基底（光子长矛、弹幕阵列、偏导护盾、复合装甲、曲率推进器）。遵循v0.4 §5.2：不是180张独立图，而是15张基础图+本地稀有度处理。
- **材料/中间件30张**：
  - 5精英雾核、3 Boss独立关键特质核心、首领源质（明确矿石，不是心形/特质）；
  - 6校准数据T1–T5+传说；
  - 5未校准模块（各基底专用裸机/待校准壳）；
  - 10装配中间件（5基体+5控制核心；裸机壳 vs 成品纹章/仪表区分）。
- **关键道具28张**：7炼金特定道具、3启明灵露、9分支星契、9分支冠冕结晶；分支按火力/生存/机动×三角分配独特的主题色与图案。

### 2.2 科技/天赋主题库41张（`tools/seedream_tech_manifest.py` → `assets/seedream-tech-manifest.json`）

- 4分支徽记（火力/生存/机动/炼金）、9战斗分支纹章、14战斗数值主题、7炼金普通主题、7炼金关键技能专属图。
- `tools/build_talent_icon_map.py` 解析v0.4 §6.3–6.5全部表格并生成 **219条节点绑定**：195战斗（每系52普通+13关键）+24炼金（17普通+7关键）；40种主题实际被绑定（库中41张保留完整主题集）。
- 输出 `assets/talent-icon-assignment.json` 与 `src/Atelier-Icarus/TalentArtBindings.Generated.cs`。这是艺术绑定与未来UI数据，不代表升级页UI已完成。

## 3. 生成后处理与接入

1. `tools/run_seedream_batch.ps1`：清单驱动、顺序低并发、断点续跑（已有named即跳过）、逐张记录；遇到额度/限流疑似错误立即停止并在状态文件保留原文/失败键，其他错误记录后继续但不会自动重复生成。
2. `tools/build_art_assets.py`：
   - 用 Pillow 将原画缩为**80×80 RGBA圆角PNG**（v0.4要求IconSet.Create的80×80，避免传送带/物品花屏）。
   - 15装备原画 × 精良/稀有/传说本地调色+边框+角标 → **45张装备最终图**，覆盖180变体（同基底/MK/稀有度的4模板共用图标）。精良为银蓝图框+单菱；稀有青蓝双框+双方晶；传说鎏金双框+皇冠徽记。
   - 文件SHA256写入 `assets/final-icons-map.json`，拼成 `assets/item-icons-contact-sheet.png` 供质检。
3. `tools/build_tech_icons.py`：科技原画缩为80×80圆角PNG到 `src/Atelier-Icarus/Assets/TechIcons/`，记录 `assets/tech-icons-map.json`，拼成 `assets/tech-icons-contact-sheet.png`。
4. csproj 把 `Assets/Icons/*.png` 嵌入为 `AtelierIcarus.Icon.*`，把 `Assets/TechIcons/*.png` 嵌入为 `AtelierIcarus.TechIcon.*`。
5. `ContentRegistration.cs`：每个物品有最终图名 `FinalIconResource` 与旧几何占位图 `FallbackIconResource`；启动时若最终图存在就用最终图，否则回退占位，**部分生成/限额中断不破坏构建**。最终图齐备后旧占位备份在 `assets/placeholder-icons/`，不参与嵌入。
6. `TalentArtRegistry.cs` 与 `TalentArtBindings.Generated.cs`：41个主题资源存在时向 DSPCore `Icons.FromEmbedded` 注册；绑定219节点。皮肤/UI接线另做。

## 4. 实机验收口径

- 发布日志需显示v0.4.0、`embeddedFiles`为最终图标数、可解析的 `finalArtItems`覆盖全部238物品、`talentArt=41/41 boundNodes=219`。
- 检查BepInEx/DSPCore日志无本MOD相关错误、无atlas/icon尺寸或缺失告警；DSPBridge仍查回238物品/15配方。
- 视觉抽查：三档rarity同基底差异、材料主题、随机抽样关键道具与科技主题；最终联系表见 `assets/`。
- 若5小时限额在任何时点出现：立即保留已完成原画/最终图/结果状态，记录失败键与错误原文，不空等；继续校准台/程序开发。
