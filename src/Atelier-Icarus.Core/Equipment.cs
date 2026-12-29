using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierIcarus.Core
{
    public enum GearSlot { MainCannon = 0, Secondary = 1, Shield = 2, Armor = 3, Thruster = 4 }
    public enum GearRarity { Fine = 0, Rare = 1, Legendary = 2 }
    public enum CalibrationTier { T1 = 1, T2 = 2, T3 = 3, T4 = 4, T5 = 5, Legend = 6 }

    public sealed class GearBaseDef
    {
        public string Id, NameZh, NameEn, RoleZh, RoleEn;
        public GearSlot Slot;
        public double[] MkPrimaryFactors;
        public string[] EligibleCombatNodes;
    }

    public sealed class NodeRankBonus
    {
        public string NodeId { get; internal set; }
        public int Ranks { get; internal set; }
    }

    public sealed class GearVariant
    {
        public string StableKey { get; internal set; }
        public GearBaseDef Base { get; internal set; }
        public GearSlot Slot { get { return Base.Slot; } }
        public int Mark { get; internal set; }
        public GearRarity Rarity { get; internal set; }
        public int TemplateIndex { get; internal set; }
        public IReadOnlyList<NodeRankBonus> Bonuses { get; internal set; }
        public double PrimaryFactor { get { return Base.MkPrimaryFactors[Mark - 1]; } }
    }

    public static class GearCatalog
    {
        public static readonly string BossEquipmentEssenceId = "mat.boss.essence";
        public static readonly GearBaseDef[] Bases =
        {
            new GearBaseDef { Id = "photon_lance", NameZh = "光子长矛", NameEn = "Photon Lance", RoleZh = "主炮：单体高伤/蓄力/穿透", RoleEn = "Main cannon: heavy single-target damage, charge and penetration", Slot = GearSlot.MainCannon, MkPrimaryFactors = new[] { 1.0, 1.35, 1.8 },
                EligibleCombatNodes = new[] { "combat.fire.r06.c0", "combat.fire.r07.c0", "combat.fire.r11.c0", "combat.fire.r12.c0" } },
            new GearBaseDef { Id = "barrage_array", NameZh = "弹幕阵列", NameEn = "Barrage Array", RoleZh = "副炮：全自动清群", RoleEn = "Secondary weapon: fully automatic barrage for clearing groups", Slot = GearSlot.Secondary, MkPrimaryFactors = new[] { 1.0, 1.3, 1.7 },
                EligibleCombatNodes = new[] { "combat.fire.r06.c1", "combat.fire.r07.c1", "combat.fire.r08.c1", "combat.fire.r09.c1" } },
            new GearBaseDef { Id = "deflection_shield", NameZh = "偏导护盾", NameEn = "Deflection Shield", RoleZh = "护盾：吸收/充能/反射", RoleEn = "Shield: absorption, recharge and reflection", Slot = GearSlot.Shield, MkPrimaryFactors = new[] { 1.0, 1.4, 1.9 },
                EligibleCombatNodes = new[] { "combat.survival.r06.c0", "combat.survival.r07.c0", "combat.survival.r08.c0", "combat.survival.r09.c0" } },
            new GearBaseDef { Id = "composite_armor", NameZh = "复合装甲", NameEn = "Composite Armor", RoleZh = "装甲：HP/减伤/无人机/拾取", RoleEn = "Armor: HP, damage reduction, drones and pickup range", Slot = GearSlot.Armor, MkPrimaryFactors = new[] { 1.0, 1.3, 1.7 },
                EligibleCombatNodes = new[] { "combat.survival.r06.c1", "combat.survival.r07.c1", "combat.survival.r08.c1", "combat.survival.r09.c1" } },
            new GearBaseDef { Id = "curvature_thruster", NameZh = "曲率推进器", NameEn = "Curvature Thruster", RoleZh = "推进：速度/曲速/省能", RoleEn = "Thruster: movement speed, warp and energy saving", Slot = GearSlot.Thruster, MkPrimaryFactors = new[] { 1.0, 1.15, 1.35 },
                EligibleCombatNodes = new[] { "combat.mobility.r06.c0", "combat.mobility.r07.c0", "combat.mobility.r08.c0", "combat.mobility.r09.c0" } },
        };

        public static readonly IReadOnlyList<GearVariant> Variants;
        public static readonly IReadOnlyList<string> UncalibratedModules = Bases.Select(b => "gear.uncalibrated." + b.Id).ToArray();
        private static readonly Dictionary<string, GearVariant> byKey;
        private static readonly Dictionary<string, GearVariant> byTuple = new Dictionary<string, GearVariant>(StringComparer.Ordinal);

        static GearCatalog()
        {
            var list = new List<GearVariant>();
            foreach (var b in Bases)
                for (int mk = 1; mk <= 3; mk++)
                    for (int r = 0; r < 3; r++)
                        for (int tpl = 0; tpl < 4; tpl++)
                        {
                            var rarity = (GearRarity)r;
                            int[] pattern = Pattern(rarity);
                            var bonuses = new List<NodeRankBonus>();
                            for (int i = 0; i < pattern.Length; i++)
                            {
                                string node = b.EligibleCombatNodes[(i + tpl) % b.EligibleCombatNodes.Length];
                                bonuses.Add(new NodeRankBonus { NodeId = node, Ranks = pattern[i] });
                            }
                            var v = new GearVariant { StableKey = "gear." + b.Id + ".mk" + mk + "." + rarity.ToString().ToLowerInvariant() + ".tpl" + tpl, Base = b, Mark = mk, Rarity = rarity, TemplateIndex = tpl, Bonuses = bonuses };
                            list.Add(v);
                            byTuple[TupleKey(b.Id, mk, rarity, tpl)] = v;
                        }
            Variants = list;
            byKey = list.ToDictionary(v => v.StableKey, StringComparer.Ordinal);
        }

        private static int[] Pattern(GearRarity rarity)
        {
            switch (rarity) { case GearRarity.Fine: return new[] { 1, 1 }; case GearRarity.Rare: return new[] { 2, 1, 1 }; default: return new[] { 3, 2, 2, 1 }; }
        }
        private static string TupleKey(string baseId, int mk, GearRarity rarity, int template) { return baseId + "|" + mk + "|" + (int)rarity + "|" + template; }
        public static bool TryGet(string stableKey, out GearVariant variant) { return byKey.TryGetValue(stableKey ?? string.Empty, out variant); }
        public static GearVariant Get(string stableKey) { GearVariant v; if (!TryGet(stableKey, out v)) throw new KeyNotFoundException(stableKey); return v; }
        public static bool TryResolve(string baseId, int mk, GearRarity rarity, int template, out GearVariant variant)
        {
            return byTuple.TryGetValue(TupleKey(baseId, mk, rarity, template), out variant);
        }
    }

    public sealed class CalibrationOutcome
    {
        public CalibrationTier Tier { get; internal set; }
        public int Mark { get; internal set; }
        public GearRarity Rarity { get; internal set; }
        public int TemplateIndex { get; internal set; }
        public GearVariant Variant { get; internal set; }
    }

    public static class CalibrationRules
    {
        private static int Mod(int value, int m) { int r = value % m; return r < 0 ? r + m : r; }
        public static int[] AllowedMarks(CalibrationTier tier)
        {
            switch (tier)
            {
                case CalibrationTier.T1: return new[] { 1 };
                case CalibrationTier.T2: return new[] { 1, 2 };
                case CalibrationTier.T3: return new[] { 2 };
                case CalibrationTier.T4: return new[] { 2, 3 };
                case CalibrationTier.T5: return new[] { 3 };
                default: return new[] { 3 };
            }
        }
        public static GearRarity[] AllowedRarities(CalibrationTier tier) { return tier == CalibrationTier.Legend ? new[] { GearRarity.Legendary } : new[] { GearRarity.Fine, GearRarity.Rare }; }
        public static string CalibrationDataItemId(CalibrationTier tier) { return tier == CalibrationTier.Legend ? "calib.legend" : "calib.t" + (int)tier; }
        public static int DurationTicks(CalibrationTier tier)
        {
            switch (tier)
            {
                case CalibrationTier.T1:
                case CalibrationTier.T2: return 3 * 60;
                case CalibrationTier.T3:
                case CalibrationTier.T4: return 4 * 60;
                case CalibrationTier.T5: return 5 * 60;
                case CalibrationTier.Legend: return 6 * 60;
                default: throw new ArgumentOutOfRangeException(nameof(tier));
            }
        }
        public static bool RequiresBossEquipmentEssence(CalibrationTier tier) { return tier == CalibrationTier.Legend; }

        /// <summary>Deterministic sampling point: caller supplies persisted integer rolls. Template locking is only allowed with TWK02 unlocked.</summary>
        public static CalibrationOutcome Resolve(GearBaseDef gearBase, CalibrationTier tier, bool templateLocked, int lockedTemplate, int templateRoll, int rarityRoll, int markRoll)
        {
            if (gearBase == null) throw new ArgumentNullException(nameof(gearBase));
            if (templateLocked && (lockedTemplate < 0 || lockedTemplate > 3)) throw new ArgumentOutOfRangeException(nameof(lockedTemplate));
            int template = templateLocked ? lockedTemplate : Mod(templateRoll, 4);
            var rarities = AllowedRarities(tier); var marks = AllowedMarks(tier);
            var rarity = rarities[Mod(rarityRoll, rarities.Length)];
            int mk = marks[Mod(markRoll, marks.Length)];
            GearVariant variant;
            if (!GearCatalog.TryResolve(gearBase.Id, mk, rarity, template, out variant)) throw new InvalidOperationException("No registered gear variant for calibration outcome.");
            return new CalibrationOutcome { Tier = tier, Mark = mk, Rarity = rarity, TemplateIndex = template, Variant = variant };
        }
    }

    /// <summary>
    /// TWK02 directional calibration policy: an unlocked key plus an explicitly selected template 0..3 fixes only the template roll.
    /// MK and rarity roll exactly as normal; locked-off, unselected or invalid selection leaves all four templates random.
    /// </summary>
    public static class DirectionalCalibrationPolicy
    {
        public const string RequiredKeyId = "TWK02";
        public const int RandomTemplate = -1;
        public static bool IsKeyUnlocked(TalentState talents) { return talents != null && talents.IsAlchemyKeyUnlocked(RequiredKeyId); }
        public static bool IsValidTemplateSelection(int selectedTemplate) { return selectedTemplate >= 0 && selectedTemplate <= 3; }
        public static CalibrationOutcome Resolve(bool keyUnlocked, int selectedTemplate, GearBaseDef gearBase, CalibrationTier tier, int templateRoll, int rarityRoll, int markRoll)
        {
            bool locked = keyUnlocked && IsValidTemplateSelection(selectedTemplate);
            return CalibrationRules.Resolve(gearBase, tier, locked, locked ? selectedTemplate : -1, templateRoll, rarityRoll, markRoll);
        }
    }

    /// <summary>Five equipped variant stable keys. Loadout never accepts uncalibrated modules or wrong slot types.</summary>
    public sealed class EquipLoadout
    {
        private readonly string[] slots = new string[5];
        public string this[GearSlot slot] { get { return slots[(int)slot]; } }
        public string this[int slotIndex] { get { return slots[slotIndex]; } }

        public string Equip(GearVariant variant)
        {
            if (variant == null) throw new ArgumentNullException(nameof(variant));
            int i = (int)variant.Slot; string previous = slots[i]; slots[i] = variant.StableKey; return previous;
        }
        public string EquipByKey(string stableKey) { return Equip(GearCatalog.Get(stableKey)); }
        /// <summary>Positional placement for rules that allow an item outside its native slot (BarrageFlood secondary weapons in slots 1-4).
        /// Callers validate slot legality; this only stores the stable key and returns the previous occupant.</summary>
        public string EquipAt(int slotIndex, GearVariant variant)
        {
            if (variant == null) throw new ArgumentNullException(nameof(variant));
            if (slotIndex < 0 || slotIndex >= slots.Length) throw new ArgumentOutOfRangeException(nameof(slotIndex));
            string previous = slots[slotIndex]; slots[slotIndex] = variant.StableKey; return previous;
        }
        public string Unequip(GearSlot slot) { int i = (int)slot; string p = slots[i]; slots[i] = null; return p; }
        public IEnumerable<GearVariant> EquippedVariants()
        {
            foreach (var key in slots) if (!string.IsNullOrEmpty(key)) yield return GearCatalog.Get(key);
        }
        public Dictionary<string, int> ComputeNodeBonuses()
        {
            var sums = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var v in EquippedVariants())
                foreach (var b in v.Bonuses) { int s; sums.TryGetValue(b.NodeId, out s); sums[b.NodeId] = s + b.Ranks; }
            foreach (var key in sums.Keys.ToList()) if (sums[key] > 3) sums[key] = 3;
            return sums;
        }
        public string[] Snapshot() { return (string[])slots.Clone(); }
    }

    public sealed class GearAssemblyInput
    {
        public int ItemId { get; private set; }
        public int Count { get; private set; }
        public GearAssemblyInput(int itemId, int count) { ItemId = itemId; Count = count; }
    }

    /// <summary>A vanilla-assembler recipe in the equipment production chain. Seconds are converted to DSP ticks by the plugin.</summary>
    public sealed class GearAssemblyRecipeDef
    {
        public string StableKey { get; private set; }
        public string NameZh { get; private set; }
        public string NameEn { get; private set; }
        public string BaseId { get; private set; }
        public string OutputItemId { get; private set; }
        public int Seconds { get; private set; }
        public string Source { get; internal set; }
        public IReadOnlyList<GearAssemblyInput> Inputs { get; private set; }
        public GearAssemblyRecipeDef(string stableKey, string nameZh, string nameEn, string baseId, string outputItemId, int seconds, params GearAssemblyInput[] inputs)
        {
            StableKey = stableKey; NameZh = nameZh; NameEn = nameEn; BaseId = baseId; OutputItemId = outputItemId; Seconds = seconds; Inputs = inputs;
        }
    }

    /// <summary>
    /// Stage-one assembly data. Main cannon values are transcribed from the v0.4 example (4s/6s/8s).
    /// v0.4 states the other four chains are analogous but gives no final quantities; their inputs are explicit project-completion design,
    /// marked Source=project-completion and kept here so they can be retuned without touching the registration layer.
    /// Vanilla item ids: 1101 iron ingot, 1103 steel, 1104 copper ingot, 1105 high-purity silicon, 1106 titanium ingot,
    /// 1107 titanium alloy, 1111 prism, 1112 diamond, 1114 graphite? (not used), 1203 motor, 1204 electromagnetic turbine,
    /// 1301 circuit board, 1303 processor.
    /// </summary>
    public static class GearAssemblyCatalog
    {
        public const string FrameSuffix = ".frame";
        public const string CoreSuffix = ".core";
        public const int IronIngot = 1101, Steel = 1103, CopperIngot = 1104, HighPuritySilicon = 1105, TitaniumIngot = 1106, TitaniumAlloy = 1107;
        public const int Glass = 1110, Prism = 1111, Diamond = 1112, Graphite = 1109;
        public const int Motor = 1203, ElectromagneticTurbine = 1204, CircuitBoard = 1301, Processor = 1303, ParticleBroadband = 1402;
        public static readonly IReadOnlyList<GearAssemblyRecipeDef> All = Build();
        private static GearAssemblyRecipeDef R(string key, string zh, string en, string baseId, string output, int seconds, params GearAssemblyInput[] inputs)
        { return new GearAssemblyRecipeDef(key, zh, en, baseId, output, seconds, inputs) { Source = "project-completion" }; }
        private static GearAssemblyInput I(int id, int count) { return new GearAssemblyInput(id, count); }

        private static IReadOnlyList<GearAssemblyRecipeDef> Build()
        {
            var list = new List<GearAssemblyRecipeDef>();
            // --- Main cannon: exact v0.4 section 5.3 example ---
            list.Add(R("assembly.photon_lance.frame", "主炮基体", "Main Cannon Frame", "photon_lance", "component.photon_lance.frame", 4, I(IronIngot,20), I(CopperIngot,10), I(HighPuritySilicon,5)));
            list.Add(R("assembly.photon_lance.core", "武器控制核心", "Weapon Control Core", "photon_lance", "component.photon_lance.core", 6, I(CircuitBoard,10), I(Processor,2), I(TitaniumIngot,5)));
            list[0].Source = "v0.4-exact"; list[1].Source = "v0.4-exact";
            var mainFinal = Final("photon_lance", 8);
            mainFinal.Source = "v0.4-exact";
            list.Add(mainFinal);
            // --- Remaining four slots: explicit project-completion design (role-symmetric three-stage chain) ---
            // Secondary barrage array: rapid-fire frame plus a feed/control core.
            list.Add(R("assembly.barrage_array.frame", "副炮基体", "Secondary Cannon Frame", "barrage_array", "component.barrage_array.frame", 4, I(IronIngot,20), I(CopperIngot,15), I(HighPuritySilicon,8)));
            list.Add(R("assembly.barrage_array.core", "连射控制核心", "Rapid-Fire Control Core", "barrage_array", "component.barrage_array.core", 6, I(CircuitBoard,12), I(Processor,3), I(Motor,4)));
            list.Add(Final("barrage_array", 8));
            // Deflection shield: silicon/titanium lattice plus field core.
            list.Add(R("assembly.deflection_shield.frame", "护盾发生器基体", "Shield Generator Frame", "deflection_shield", "component.deflection_shield.frame", 5, I(HighPuritySilicon,20), I(TitaniumIngot,10), I(Prism,4)));
            list.Add(R("assembly.deflection_shield.core", "偏导场控制核心", "Deflection Field Control Core", "deflection_shield", "component.deflection_shield.core", 7, I(CircuitBoard,10), I(Processor,3), I(Prism,2)));
            list.Add(Final("deflection_shield", 8));
            // Composite armor: steel/titanium alloy hull plus structural control core.
            list.Add(R("assembly.composite_armor.frame", "装甲基体", "Armor Hull Frame", "composite_armor", "component.composite_armor.frame", 6, I(Steel,20), I(TitaniumAlloy,10), I(TitaniumIngot,10)));
            list.Add(R("assembly.composite_armor.core", "结构控制核心", "Structural Control Core", "composite_armor", "component.composite_armor.core", 7, I(CircuitBoard,10), I(Processor,2), I(ElectromagneticTurbine,2)));
            list.Add(Final("composite_armor", 8));
            // Curvature thruster: alloy/steel drive frame plus warp control core.
            list.Add(R("assembly.curvature_thruster.frame", "推进器基体", "Thruster Drive Frame", "curvature_thruster", "component.curvature_thruster.frame", 6, I(Steel,20), I(TitaniumAlloy,8), I(TitaniumIngot,8)));
            list.Add(R("assembly.curvature_thruster.core", "曲率控制核心", "Curvature Control Core", "curvature_thruster", "component.curvature_thruster.core", 7, I(CircuitBoard,10), I(Processor,3), I(Motor,4)));
            list.Add(Final("curvature_thruster", 8));
            return list;
        }

        // Final assembly consumes the two named intermediate items (stable string ids) plus two diamonds.
        // Stored as negative sentinel ids to keep GearAssemblyInput numeric for vanilla ingredients:
        // Frame = -1 => "component.<base>.frame", Core = -2 => "component.<base>.core"; plugin maps them to stable item keys.
        public const int SymbolicFrame = -1, SymbolicCore = -2;
        private static GearAssemblyRecipeDef Final(string baseId, int assembleSeconds)
        {
            var b = GearCatalog.Bases.First(x => x.Id == baseId);
            // Stage-three final assembly consumes the two named intermediate items plus two diamonds; final time is the last value.
            var result = R("assembly." + baseId + ".module", "未校准" + b.NameZh, "Uncalibrated " + b.NameEn, baseId, "gear.uncalibrated." + baseId, assembleSeconds,
                I(SymbolicFrame, 1), I(SymbolicCore, 1), I(Diamond, 2));
            result.Source = "project-completion-derived"; // timing structure 8s follows the documented main-cannon example
            return result;
        }
    }
}
