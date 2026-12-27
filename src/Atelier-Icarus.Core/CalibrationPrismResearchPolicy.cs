using System;

namespace AtelierIcarus.Core
{
    /// <summary>Transitional B-stage research gate for the Calibration Prism voucher recipe.
    /// The recipe is unlocked only by a native tech whose research cost actually consumes ONE real Rare gear variant item.
    /// No persistent "rare variant was crafted" marker is introduced; the native TechState is the sole completion record.</summary>
    public static class CalibrationPrismResearchPolicy
    {
        public const string TechStableKey = "tech-alch-prism-research";
        public const string TechNameKey = "ateliericarus.tech.alchprism.name";
        public const string TechDescKey = "ateliericarus.tech.alchprism.desc";
        public const int PreferredTechId = 9220;
        public const int MaxLevel = 1;
        public const string CostItemStableKey = "gear.photon_lance.mk1.rare.tpl0";
        public const string CostBaseId = "photon_lance";
        public const int CostMark = 1;
        public const int CostTemplate = 0;
        public const GearRarity CostRarity = GearRarity.Rare;
        public const int CostItemPoints = 30;
        public const int HashNeeded = 120;
        public const int ResearchCostItemCount = 1;
        public const string PrismRecipeStableKey = "voucher-b.alch.twk02";
        public const string PrismOutputItemKey = "key.alch.calibration_prism";
        public const string CostItemNameZh = "MK-I稀有·光子长矛（模板α）";
        public const string CostItemNameEn = "MK-I Rare Photon Lance (Template Alpha)";

        /// <summary>Same base-quantity rule DSPCore documents for TechProto cost entries: HashNeeded * ItemPoints / 3600.</summary>
        public static int ResearchCostCount(int hashNeeded, int itemPoints) { return checked((int)((long)hashNeeded * itemPoints / 3600)); }

        public static bool IsExpectedCostItem(string stableKey)
        {
            GearVariant v;
            return GearCatalog.TryGet(stableKey ?? string.Empty, out v)
                && v.Rarity == CostRarity && v.Base != null && v.Base.Id == CostBaseId && v.Mark == CostMark && v.TemplateIndex == CostTemplate
                && string.Equals(stableKey, CostItemStableKey, StringComparison.Ordinal);
        }

        /// <summary>The prism recipe stays locked until the native research tech (consuming the rare variant) is completed.</summary>
        public static bool RecipeLockedUntilResearch(bool researchTechCompleted) { return !researchTechCompleted; }

        public static string DescribeCost()
        {
            return "costItem=" + CostItemStableKey + "(" + CostItemNameZh + ");rarity=" + CostRarity + ";mark=" + CostMark + ";template=" + CostTemplate
                + ";count=" + ResearchCostItemCount + ";hashNeeded=" + HashNeeded + ";itemPoints=" + CostItemPoints + ";itemPointsFormulaCount=" + ResearchCostCount(HashNeeded, CostItemPoints);
        }
    }
}
