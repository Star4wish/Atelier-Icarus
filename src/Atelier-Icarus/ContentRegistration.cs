using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AtelierIcarus.Core;
using DSPCore;

namespace AtelierIcarus
{
    public enum AtelierContentPage { Materials = 0, FireGear = 1, DefenseGear = 2, ThrusterGear = 3, Keys = 4 }

    /// <summary>One game-visible ordinary item backed by a stable string key.</summary>
    public sealed class AtelierItemSpec
    {
        public string Id { get; internal set; }
        public string NameZh { get; internal set; }
        public string NameEn { get; internal set; }
        public string DescriptionZh { get; internal set; }
        public string DescriptionEn { get; internal set; }
        public string IconResource { get; internal set; }
        public string FinalIconResource { get; internal set; }
        public string FallbackIconResource { get; internal set; }
        public AtelierContentPage Page { get; internal set; }
        public int StackSize { get; internal set; } = 100;
        public string NameKey { get { return AtelierContentCatalog.NameKey(Id); } }
        public string DescriptionKey { get { return AtelierContentCatalog.DescriptionKey(Id); } }
    }

    public sealed class AtelierPageDef
    {
        public AtelierContentPage Page { get; internal set; }
        public string Id { get; internal set; }
        public string TitleKey { get; internal set; }
        public string TitleZh { get; internal set; }
        public string TitleEn { get; internal set; }
        public string IconId { get; internal set; }
        public string IconResource { get; internal set; }
        public string FallbackIconResource { get; internal set; }
        public int Order { get; internal set; }
    }

    /// <summary>
    /// Content slice (v0.3.0-alpha): 241 fixed ordinary items:
    /// 8 dark-fog carriers + essence, 6 calibration data, 5 uncalibrated modules, 10 intermediate assembly frames/cores,
    /// 180 gear variants, 28 key items and 3 A-stage alchemy.base.* intermediates. Equipment assembly recipes live in
    /// RecipeRegistration; calibration station, tech tree UI and player-side Harmony patches are later implementation slices.
    /// </summary>
    public static class AtelierContentCatalog
    {
        public const int ExpectedItemCount = 241;
        public static int EmbeddedIconCount { get { return typeof(AtelierContentCatalog).Assembly.GetManifestResourceNames().Count(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal)); } }
        public static int RegisteredFinalIconCount { get; private set; }
        // One shared tab. DSPCore's item picker grows columns dynamically; 30 columns x 8 rows = 240 slots.
        // Row-major order is Materials 30 (row 1), all 180 gear variants (rows 2-7), Keys 28 (row 8).
        public const int ColumnsPerPage = 30;
        public const string TabId = "atelier-materials";
        public const string TabTitleKey = "ateliericarus.tab.materials";
        public const string TabIconId = "ateliericarus.icon.tab";
        private const string ResourcePrefix = "AtelierIcarus.Icon.";
        private static string Icon(string fileName) { return ResourcePrefix + fileName; }

        private static readonly string[] GreekZh = { "α", "β", "γ", "δ" };
        private static readonly string[] GreekEn = { "alpha", "beta", "gamma", "delta" };
        private static readonly string[] MkNames = { "", "MK-I", "MK-II", "MK-III" };

        public static readonly IReadOnlyList<AtelierPageDef> PageDefs = new[]
        {
            new AtelierPageDef { Page = AtelierContentPage.Materials, Id = TabId, TitleKey = TabTitleKey, TitleZh = "炼金工房", TitleEn = "Atelier Icarus", IconId = TabIconId, IconResource = Icon("tab.png"), FallbackIconResource = Icon("tab.png"), Order = 20 },
        };

        public static readonly IReadOnlyList<AtelierItemSpec> Items = BuildItems();
        public static int RegisteredItemCount { get; private set; }
        public static int RegisteredPageCount { get; private set; }
        public static string RegisteredTab { get; private set; } = "not-registered";
        public static string RegisteredTabs { get; private set; } = "not-registered";

        public static string NameKey(string id) { return "ateliericarus.item." + id + ".name"; }
        public static string DescriptionKey(string id) { return "ateliericarus.item." + id + ".desc"; }

        private static AtelierItemSpec Add(List<AtelierItemSpec> list, AtelierContentPage page, string id, string zh, string en, string descZh, string descEn, string icon, int stack = 100, string fallbackIcon = null)
        {
            var spec = new AtelierItemSpec
            {
                Page = page, Id = id, NameZh = zh, NameEn = en, DescriptionZh = descZh, DescriptionEn = descEn,
                IconResource = Icon(icon), FinalIconResource = Icon(icon), FallbackIconResource = Icon(fallbackIcon ?? icon), StackSize = stack
            };
            list.Add(spec);
            return spec;
        }

        private static List<AtelierItemSpec> BuildItems()
        {
            var list = new List<AtelierItemSpec>();
            AddMaterials(list);
            AddGear(list);
            AddKeys(list);
            AddBaseAlchemyItems(list);
            return list;
        }

        // Appended after AddKeys so the first 238 item indices and their grid rows stay untouched.
        // These three A-stage alchemy intermediates are registered as holdable MOD items on the unified tab.
        private static void AddBaseAlchemyItems(List<AtelierItemSpec> list)
        {
            var p = AtelierContentPage.Materials;
            Add(list, p, "alchemy.base.neutralizer", "中和剂", "Neutralizer",
                "A阶段炼金基础中间物，在炼金工坊的调合工作台使用。可由炼金配方产出，也可作为后续炼金配方的原料。",
                "A basic A-stage alchemy intermediate used at the Atelier workshop bench. Produced by alchemy recipes and consumed as an ingredient by later alchemy recipes.",
                "base_neutralizer.png");
            Add(list, p, "alchemy.base.essence", "五色精华", "Five-Element Essence",
                "A阶段元素炼金精华中间物，在炼金工坊的调合工作台使用。可由炼金配方产出，也可作为后续炼金配方的原料。",
                "An A-stage elemental alchemy essence intermediate used at the Atelier workshop bench. Produced by alchemy recipes and consumed as an ingredient by later alchemy recipes.",
                "base_five_element_essence.png");
            Add(list, p, "alchemy.base.tuning-catalyst", "调律催化剂", "Tuning Catalyst",
                "A阶段炼金触媒，在炼金工坊调合工作台开启触媒加成时消耗1件。",
                "An A-stage alchemy catalyst. Consumes one unit each time the catalyst bonus is activated at the Atelier workshop bench.",
                "base_tuning_catalyst.png");
        }

        private static void AddMaterials(List<AtelierItemSpec> list)
        {
            var p = AtelierContentPage.Materials;
            var eliteIcons = new[] { "elite_t1.png", "elite_t2.png", "elite_t3.png", "elite_t4.png", "elite_t5.png" };
            var eliteEn = new[] { "Elite Mist Core - Moisture", "Elite Mist Core - Crystal", "Elite Mist Core - Echo", "Elite Mist Core - Starlight", "Elite Mist Core - Quintessence" };
            for (int i = 0; i < DarkFogCatalog.EliteCarriers.Length; i++)
            {
                var c = DarkFogCatalog.EliteCarriers[i];
                var trait = TraitCatalog.Get(c.TraitId);
                string el = ElementInfo.Chinese(c.Element);
                Add(list, p, c.ItemId, c.ItemNameZh, eliteEn[i],
                    "精英黑雾掉落的固定高品质炼金素材。基础品质" + c.BaseQuality + "，" + el + "属性，成分码" + c.ComponentCode + "，固定特性「" + trait.WorkingNameZh + "」。仅用于炼金特性构筑或指定配方；不能用于装备合成/校准，也不能解锁天赋。",
                    "A fixed high-quality alchemy material dropped by elite Dark Fog. Base quality " + c.BaseQuality + ", " + c.Element + " element, component code " + c.ComponentCode + ", fixed trait " + trait.Id + ". Alchemy use only: never equipment, calibration or talent unlock.",
                    eliteIcons[i]);
            }
            var bossNamesEn = new[] { "Boss Trait Core - Origin Echo", "Boss Trait Core - Undying Heart", "Boss Trait Core - Finale Fugue" };
            var bossIcons = new[] { "boss_echo.png", "boss_heart.png", "boss_requiem.png" };
            for (int i = 0; i < DarkFogCatalog.BossCarriers.Length; i++)
            {
                var c = DarkFogCatalog.BossCarriers[i];
                var trait = TraitCatalog.Get(c.TraitId);
                Add(list, p, c.ItemId, c.ItemNameZh, bossNamesEn[i],
                    "黑雾Boss掉落的独立关键特质核心（仅炼金用）。基础品质100，光属性★格，成分码" + c.ComponentCode + "，固定特性「" + trait.WorkingNameZh + "」。只能作为炼金原料进入特性继承/构筑；不能用于装备合成/校准，不能解锁天赋，不能被冠冕结晶配方消耗。",
                    "An independent key trait core from Dark Fog bosses. Alchemy trait inheritance only: it is not equipment material, cannot calibrate, unlock talents, or be consumed by crown recipes.",
                    bossIcons[i]);
            }
            Add(list, p, DarkFogCatalog.BossEquipmentEssenceId, "首领源质", "Boss Origin Essence",
                "黑雾Boss必掉的装备专用材料。唯一用途是合成装备：基线中每个传说校准配方固定消耗1件。无炼金用途，不可作特质素材/天赋凭证。",
                "An equipment-only material guaranteed from Dark Fog bosses. In the baseline each legendary calibration recipe consumes one. It has no alchemy or talent use.",
                "boss_essence.png");
            for (int tier = 1; tier <= 6; tier++)
            {
                var ct = (CalibrationTier)tier;
                string id = CalibrationRules.CalibrationDataItemId(ct);
                string nameZh = tier == 6 ? "传说校准数据" : "校准数据·T" + tier;
                string nameEn = tier == 6 ? "Legendary Calibration Data" : "Calibration Data T" + tier;
                string marks = string.Join("或", CalibrationRules.AllowedMarks(ct).Select(m => "MK-" + new string('I', m)));
                string rarities = ct == CalibrationTier.Legend ? "传说" : "精良或稀有";
                string descZh = "用于校准台的固定数据（" + nameZh + "）。只用于装备校准；产出范围：" + marks + "，" + rarities + "，模板α–δ随机（定向校准天赋解锁后可固定模板）。不可升级、无保底、无重铸。";
                string descEn = tier == 6 ? "Fixed calibration data for the calibration station. Only usable for equipment calibration; yields MK-III Legendary variants with a random template alpha-delta (template locking requires the directional calibration talent). Not upgradeable, no pity, no reroll." : "Fixed calibration data for the calibration station. Only usable for equipment calibration; yields " + marks + ", Fine or Rare, with a random template alpha-delta. Not upgradeable, no pity, no reroll.";
                Add(list, p, id, nameZh, nameEn, descZh, descEn, tier == 6 ? "calib_legend.png" : "calib_t" + tier + ".png");
            }
            foreach (var b in GearCatalog.Bases)
                Add(list, p, "gear.uncalibrated." + b.Id, "未校准模块·" + b.NameZh, "Uncalibrated Module - " + b.NameEn,
                    "用于装备校准的未校准模块（" + b.NameZh + "）。与对应校准数据一起在校准台使用；本身不是可装备变体，不能直接装入五槽。",
                    "An uncalibrated module for " + b.NameEn + ". Used with calibration data at the calibration station; it is not an equippable variant and cannot be placed into the five slots directly.",
                    "module_" + b.Id + ".png", 100, "module.png");
            foreach (var r in GearAssemblyCatalog.All.Where(r => r.StableKey.EndsWith(GearAssemblyCatalog.FrameSuffix, StringComparison.Ordinal) || r.StableKey.EndsWith(GearAssemblyCatalog.CoreSuffix, StringComparison.Ordinal)))
            {
                bool frame = r.StableKey.EndsWith(GearAssemblyCatalog.FrameSuffix, StringComparison.Ordinal);
                var b = GearCatalog.Bases.First(x => x.Id == r.BaseId);
                Add(list, p, r.OutputItemId, r.NameZh, r.NameEn,
                    "制造" + b.NameZh + "的固定中间部件（" + r.NameZh + "），在制造台完成。" + (frame ? "作为装配基体。" : "作为控制核心。") + "只能用于下一段装备组装配方；不是可装备变体，也不能用于炼金/校准/解锁天赋。",
                    "Fixed intermediate " + (frame ? "frame" : "control core") + " for the " + b.NameEn + " assembly chain, made in an assembling machine. Consumed only by the next equipment assembly recipe; not an equippable variant and never usable for alchemy, calibration or talent unlocks.",
                    "component_" + r.BaseId + (frame ? "_frame.png" : "_core.png"), 100, frame ? "component_frame.png" : "component_core.png");
            }
        }

        private static string RarityZh(GearRarity r) { return r == GearRarity.Fine ? "精良" : (r == GearRarity.Rare ? "稀有" : "传说"); }
        private static string RarityEn(GearRarity r) { return r == GearRarity.Fine ? "Fine" : (r == GearRarity.Rare ? "Rare" : "Legendary"); }
        private static AtelierContentPage PageFor(GearSlot slot)
        {
            if (slot == GearSlot.MainCannon || slot == GearSlot.Secondary) return AtelierContentPage.FireGear;
            if (slot == GearSlot.Shield || slot == GearSlot.Armor) return AtelierContentPage.DefenseGear;
            return AtelierContentPage.ThrusterGear;
        }

        private static void AddGear(List<AtelierItemSpec> list)
        {
            foreach (var v in GearCatalog.Variants)
            {
                string mk = MkNames[v.Mark], rz = RarityZh(v.Rarity), re = RarityEn(v.Rarity);
                string gz = GreekZh[v.TemplateIndex], ge = GreekEn[v.TemplateIndex];
                string nodeZh = string.Join("、", v.Bonuses.Select(b => b.NodeId + " +" + b.Ranks));
                string factor = v.PrimaryFactor.ToString("0.0#", CultureInfo.InvariantCulture);
                string descZh = v.Base.RoleZh + "。" + mk + rz + "固定装备变体，模板" + gz + "，基础性能倍率×" + factor + "。生效后节点加成：" + nodeZh + "。只加成战斗三系已投入至少1点的普通数值节点，单节点五件合计至多额外+3；不能解锁关键节点，不影响炼金节点。由校准台按对应校准数据产出。";
                string descEn = v.Base.RoleEn + ". Fixed " + mk + " " + re + " gear variant, template " + ge + ", primary performance x" + factor + ". Node bonuses when active: " + nodeZh + ". Only allocated combat normal numeric nodes can be boosted, up to +3 total per node; key nodes cannot be unlocked and alchemy nodes are unaffected. Produced at the calibration station from matching calibration data.";
                Add(list, PageFor(v.Slot),
                    v.StableKey,
                    mk + rz + "·" + v.Base.NameZh + "（模板" + gz + "）",
                    mk + " " + re + " " + v.Base.NameEn + " (Template " + ge + ")",
                    descZh, descEn, "gear_" + v.Base.Id + "_mk" + v.Mark + "_" + re.ToLowerInvariant() + ".png", 10, "gear_" + v.Base.Id + ".png");
            }
        }

        private static void AddKeys(List<AtelierItemSpec> list)
        {
            var p = AtelierContentPage.Keys;
            var alchemyNames = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["key.alch.tuning_crystal"] = "调律结晶", ["key.alch.starlink_dew"] = "星结凝露", ["key.alch.extra_slot_core"] = "余槽晶核",
                ["key.alch.tetragon_sand"] = "四相心砂", ["key.alch.fusion_codex"] = "融相秘典", ["key.alch.auto_gear"] = "自驱机括",
                ["key.alch.calibration_prism"] = "校准棱镜",
            };
            var alchemyEn = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["key.alch.tuning_crystal"] = "Attunement Crystal", ["key.alch.starlink_dew"] = "Starlink Dew", ["key.alch.extra_slot_core"] = "Extra-Slot Core",
                ["key.alch.tetragon_sand"] = "Tetragon Sand", ["key.alch.fusion_codex"] = "Deep Fusion Codex", ["key.alch.auto_gear"] = "Self-Driving Mechanism",
                ["key.alch.calibration_prism"] = "Calibration Prism",
            };
            var prereq = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["TK01"] = "TS01≥2且TS03≥1", ["TK02"] = "TS02≥2且TS04≥1", ["TK03"] = "TS04≥2且TS05≥1",
                ["TAK01"] = "TA02≥2且TA05≥1", ["TAK02"] = "已解锁TAK01且TA05≥2", ["TWK01"] = "TW01≥1且TW02≥1", ["TWK02"] = "TW04≥2且TW05≥1",
            };
            foreach (var n in AlchemyTalentCatalog.All.Where(n => n.IsKey))
            {
                string keyId = n.KeyItemId;
                Add(list, p, keyId, alchemyNames[keyId], alchemyEn[keyId],
                    "炼金分支关键天赋「" + n.NameZh + "」（" + n.Id + "）的专用解锁凭证，消耗1件。解锁不扣天赋点；前置：" + prereq[n.Id] + "。获得该技能后仍须手动/自动方案合法调用，且不能替代装备加成或普通点。",
                    "Dedicated unlock token for alchemy key talent " + n.Id + ". Consumes one, costs zero talent points. Prerequisite: " + (n.Id == "TK01" ? "TS01>=2 and TS03>=1" : n.Id == "TK02" ? "TS02>=2 and TS04>=1" : n.Id == "TK03" ? "TS04>=2 and TS05>=1" : n.Id == "TAK01" ? "TA02>=2 and TA05>=1" : n.Id == "TAK02" ? "TAK01 unlocked and TA05>=2" : n.Id == "TWK01" ? "TW01>=1 and TW02>=1" : "TW04>=2 and TW05>=1") + ".",
                    keyId.Replace('.', '_') + ".png", 100, "key_alchemy.png");
            }
            foreach (var group in CombatTalentCatalog.Keys.GroupBy(k => k.ItemId))
            {
                var defs = group.OrderBy(k => k.Row).ToList();
                var first = defs[0];
                if (first.ItemId.EndsWith(".dawn", StringComparison.Ordinal))
                {
                    string treeZh = first.Tree == CombatTree.Fire ? "火力" : (first.Tree == CombatTree.Survival ? "生存" : "枢机树");
                    Add(list, p, first.ItemId, first.ItemName, TreeEn(first.Tree) + " Dawn Dew",
                        treeZh + "系第" + first.Row + "行★关键节点「" + first.NodeName + "」的解锁凭证。消耗1件解锁，不扣天赋点；装备不能替代。",
                        "Unlock token for the row-" + first.Row + " key node of the " + first.Tree + " tree. Consumes one, costs zero talent points, and cannot be replaced by gear.",
                        "key_dawn_" + first.Tree.ToString().ToLowerInvariant() + ".png", 100, "key_dawn.png");
                }
                else if (first.ItemId.EndsWith(".star", StringComparison.Ordinal))
                {
                    string uses = string.Join("；", defs.Select(d => "第" + d.Row + "行" + d.Symbol + "「" + d.NodeName + "」"));
                    Add(list, p, first.ItemId, first.ItemName, first.Branch + " Star Contract",
                        first.Branch + "分支专用星契，可重复制作。同一分支星契依次消耗于：" + uses + "；共需要2件走完该分支。第12行首次消耗时永久选定该分支，其他两支后段锁定。关键节点0天赋点、装备不能替代；不消耗Boss掉落。",
                        "Reusable branch-specific star token for " + first.Branch + ". Consumed once each at rows 8 and 12 of the same branch (two copies total). Row 12 permanently selects the branch; zero talent points, no gear bypass, no boss drops.",
                        "key_star_" + first.ItemId.Split('.')[2] + ".png", 100, "key_star.png");
                }
                else
                {
                    Add(list, p, first.ItemId, first.ItemName, first.Branch + " Crown Crystal",
                        first.Branch + "分支第15行◆终极关键节点「" + first.NodeName + "」的解锁凭证。消耗1件解锁，不扣天赋点。纯炼金凭证，完全不消耗首领源质或任何Boss掉落；装备不能替代。",
                        "Unlock token for the row-15 ultimate key node of the " + first.Branch + " branch. Consumes one, costs zero talent points. Pure alchemy token: it never consumes boss essence or any boss drop, and gear cannot replace it.",
                        "key_crown_" + first.ItemId.Split('.')[2] + ".png", 100, "key_crown.png");
                }
            }
        }

        private static string TreeEn(CombatTree tree) { return tree == CombatTree.Fire ? "Firepower" : (tree == CombatTree.Survival ? "Survival" : "Mobility"); }

        public static bool TryGet(string id, out AtelierItemSpec spec)
        {
            spec = Items.FirstOrDefault(i => string.Equals(i.Id, id, StringComparison.Ordinal));
            return spec != null;
        }

        private static void RegisterText(ModContext mod)
        {
            mod.Localization.SetDefaultLanguage("zh-CN");
            foreach (var page in PageDefs)
            {
                mod.Localization.SetText(page.TitleKey, "zh-CN", page.TitleZh);
                mod.Localization.SetText(page.TitleKey, "en-US", page.TitleEn);
            }
            foreach (var item in Items)
            {
                mod.Localization.SetText(item.NameKey, "zh-CN", item.NameZh);
                mod.Localization.SetText(item.NameKey, "en-US", item.NameEn);
                mod.Localization.SetText(item.DescriptionKey, "zh-CN", item.DescriptionZh);
                mod.Localization.SetText(item.DescriptionKey, "en-US", item.DescriptionEn);
            }
        }

        public static void Register(ModContext mod)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));
            if (Items.Count != ExpectedItemCount) throw new InvalidOperationException("Unexpected catalog item count: " + Items.Count);
            if (Items.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count() != Items.Count) throw new InvalidOperationException("Duplicate stable item key in content catalog.");
            var assembly = typeof(AtelierIcarusPlugin).Assembly;
            foreach (var page in PageDefs)
            {
                if (assembly.GetManifestResourceInfo(page.IconResource) == null)
                {
                    if (assembly.GetManifestResourceInfo(page.FallbackIconResource) == null) throw new InvalidOperationException("Missing embedded icon resource: " + page.IconResource);
                    page.IconResource = page.FallbackIconResource;
                }
            }
            foreach (var item in Items)
            {
                if (assembly.GetManifestResourceInfo(item.IconResource) != null) continue;
                if (assembly.GetManifestResourceInfo(item.FallbackIconResource) == null) throw new InvalidOperationException("Missing embedded icon resource: " + item.IconResource + " and fallback " + item.FallbackIconResource);
                item.IconResource = item.FallbackIconResource;
            }
            RegisteredFinalIconCount = Items.Count(i => string.Equals(i.IconResource, i.FinalIconResource, StringComparison.Ordinal));
            foreach (var page in PageDefs)
                if (assembly.GetManifestResourceInfo(page.IconResource) == null) throw new InvalidOperationException("Missing embedded icon resource: " + page.IconResource);
            foreach (var icon in Items.Select(i => i.IconResource).Distinct(StringComparer.Ordinal))
                if (assembly.GetManifestResourceInfo(icon) == null) throw new InvalidOperationException("Missing embedded icon resource: " + icon);
            RegisterText(mod);
            AtelierRecipeCatalog.RegisterText(mod);
            AtelierCalibrationStationRegistration.RegisterText(mod);
            AtelierAlchemyWorkshopRegistration.RegisterText(mod);
            AtelierIconPaths.MountItemIcons(mod);
            if (PageDefs.Count != 1) throw new InvalidOperationException("Atelier-Icarus intentionally exposes exactly one custom tab.");
            AtelierPageDef unified = PageDefs[0];
            TabSlot unifiedTab = mod.RegisterTab(unified.Id, unified.TitleKey, AtelierIconPaths.ItemPath(unified.IconResource));
            AtelierRecipeCatalog.BindSharedTab(unifiedTab);
            RegisteredPageCount = 1;
            RegisteredTab = unifiedTab.Value.ToString();
            RegisteredTabs = unified.Id + "=" + unifiedTab.Value;
            if ((Items.Count + ColumnsPerPage - 1) / ColumnsPerPage > 9) throw new InvalidOperationException("Unified item layout exceeds the nine PickerLayout rows.");
            mod.Data(data =>
            {
                for (int i = 0; i < Items.Count; i++)
                {
                    var item = Items[i];
                    // The three alchemy.base.* items (indices 238..240) go to row 9, so CalibrationStation (row 8 col 29)
                    // and AlchemyWorkshop (row 8 col 30) keep their reserved cells with zero collision.
                    int row = i < 238 ? (i / ColumnsPerPage + 1) : 9;
                    int col = i < 238 ? (i % ColumnsPerPage + 1) : (i - 238 + 1);
                    data.CreateItem(item.Id, EItemType.Material, item.StackSize, AtelierIconPaths.ItemPath(item.IconResource), AtelierIconPaths.ItemIconTag, 0)
                        .Name(item.NameKey)
                        .Description(item.DescriptionKey)
                        .Grid(unifiedTab, row: row, index: col)
                        .UnlockAlways();
                }
                AtelierCalibrationStationRegistration.RegisterData(data, unifiedTab);
                AtelierAlchemyWorkshopRegistration.RegisterData(data, unifiedTab);
                AtelierRecipeCatalog.RegisterData(data, unifiedTab);
            }, options: o => o.Purpose = "Atelier-Icarus unified tab: 241 ordinary items (30x8 dynamic picker grid + row 9 alchemy base items) + 15 equipment assembly recipes on one shared TabSlot");
            RegisteredItemCount = Items.Count;
        }
    }
}
