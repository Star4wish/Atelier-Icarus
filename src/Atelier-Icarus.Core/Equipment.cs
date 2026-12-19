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
        public string Id, NameZh, RoleZh;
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
            new GearBaseDef { Id = "photon_lance", NameZh = "光子长矛", RoleZh = "主炮：单体高伤/蓄力/穿透", Slot = GearSlot.MainCannon, MkPrimaryFactors = new[] { 1.0, 1.35, 1.8 },
                EligibleCombatNodes = new[] { "combat.fire.r06.c0", "combat.fire.r07.c0", "combat.fire.r11.c0", "combat.fire.r12.c0" } },
            new GearBaseDef { Id = "barrage_array", NameZh = "弹幕阵列", RoleZh = "副炮：全自动清群", Slot = GearSlot.Secondary, MkPrimaryFactors = new[] { 1.0, 1.3, 1.7 },
                EligibleCombatNodes = new[] { "combat.fire.r06.c1", "combat.fire.r07.c1", "combat.fire.r08.c1", "combat.fire.r09.c1" } },
            new GearBaseDef { Id = "deflection_shield", NameZh = "偏导护盾", RoleZh = "护盾：吸收/充能/反射", Slot = GearSlot.Shield, MkPrimaryFactors = new[] { 1.0, 1.4, 1.9 },
                EligibleCombatNodes = new[] { "combat.survival.r06.c0", "combat.survival.r07.c0", "combat.survival.r08.c0", "combat.survival.r09.c0" } },
            new GearBaseDef { Id = "composite_armor", NameZh = "复合装甲", RoleZh = "装甲：HP/减伤/无人机/拾取", Slot = GearSlot.Armor, MkPrimaryFactors = new[] { 1.0, 1.3, 1.7 },
                EligibleCombatNodes = new[] { "combat.survival.r06.c1", "combat.survival.r07.c1", "combat.survival.r08.c1", "combat.survival.r09.c1" } },
            new GearBaseDef { Id = "curvature_thruster", NameZh = "曲率推进器", RoleZh = "推进：速度/曲速/省能", Slot = GearSlot.Thruster, MkPrimaryFactors = new[] { 1.0, 1.15, 1.35 },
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
}
