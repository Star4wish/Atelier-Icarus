using System;

namespace AtelierIcarus.Core
{
    /// <summary>
    /// v2 rules for native talent technologies. Native TechState.curLevel is the persistent base level.
    /// Temporary sources such as equipped gear never write into base level and may raise effective rank beyond MaxLevel.
    /// </summary>
    public static class TalentTechPolicy
    {
        public const int DefaultOrdinaryLevelCap = 3;
        public const int KeyLevelCap = 1;
        public const int InfiniteLevelCap = 10000;
        public const int InfM3LevelCap = 40;
        public const int TalentPointStack = 1000;
        public const int MaxTemporaryGearBonus = 3;
        public const int TalentPointItemPerLevel = 1;
        public const int ManualResearchHashNeeded = 120;
        public const int ManualResearchItemPoints = 30;
        public const int TalentTechIdStart = 9000;
        public const int CanonicalNodeCount = 143;

        /// <summary>Cost in normal research items for one manual level (vanilla formula HashNeeded * ItemPoints / 3600).</summary>
        public static int ManualItemCostPerLevel(int hashNeeded = ManualResearchHashNeeded, int itemPoints = ManualResearchItemPoints)
        {
            if (hashNeeded <= 0) throw new ArgumentOutOfRangeException(nameof(hashNeeded));
            if (itemPoints <= 0) throw new ArgumentOutOfRangeException(nameof(itemPoints));
            return checked(hashNeeded * itemPoints / 3600);
        }
        /// <summary>v2 level-event economy (no 50-level cap): crossing each new level 2..50 grants one item (three on a multiple of five);
        /// above level 50 each crossed level grants one item (three on a multiple of ten).
        /// Level 1 is the one-time initial grant handled separately. Decrease/unknown levels never revoke or grant items.</summary>
        public static int ItemsForLevelTransition(int fromLevel, int toLevel)
        {
            if (toLevel <= fromLevel) return 0;
            int start = Math.Max(1, fromLevel), end = toLevel, count = 0;
            for (int level = start + 1; level <= end; level++)
                count += level <= 50 ? (level % 5 == 0 ? 3 : 1) : (level % 10 == 0 ? 3 : 1);
            return count;
        }

        /// <summary>Combat ordinary node effective rank; base is clamped by the node's native technology MaxLevel only.
        /// Gear bonus can then exceed MaxLevel while equipped (e.g. base 3 + gear 3 = 6). Unresearched nodes stay 0.</summary>
        public static int EffectiveCombatNormalRank(int baseLevel, int maxLevel, int temporaryGearBonus)
        {
            if (maxLevel <= 0 || baseLevel <= 0) return 0;
            int clampedBase = Math.Min(baseLevel, maxLevel);
            int gear = Math.Max(0, Math.Min(MaxTemporaryGearBonus, temporaryGearBonus));
            return clampedBase + gear;
        }

        /// <summary>Alchemy ordinary nodes never benefit from gear or temporary combat bonuses.</summary>
        public static int EffectiveAlchemyNormalRank(int baseLevel, int maxLevel)
        {
            if (maxLevel <= 0 || baseLevel <= 0) return 0;
            return Math.Min(baseLevel, maxLevel);
        }
    }
}
