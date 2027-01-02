using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>v2 effective rank from native talent base levels plus temporary equipment bonuses. Never writes TechState.</summary>
    public static class NativeTalentEffectiveRanks
    {
        public const int CombatNormalMaxLevel = 3;
        public const int GearBonusCapPerNode = 3;

        /// <summary>Combat ordinary: an unstudied node stays zero despite equipment. Once studied at least once,
        /// effective = min(maxLevel, baseNativeRank) + min(3, nonnegative total equipment bonus), allowed above maxLevel temporarily.</summary>
        public static int CombatNormal(int nativeBaseRank, int maxLevel, int equipmentBonusTotal)
        {
            if (maxLevel <= 0) throw new ArgumentOutOfRangeException(nameof(maxLevel));
            if (nativeBaseRank <= 0) return 0;
            int b = Math.Min(maxLevel, nativeBaseRank);
            int gear = Math.Min(GearBonusCapPerNode, Math.Max(0, equipmentBonusTotal));
            return checked(b + gear);
        }

        /// <summary>Alchemy ordinary and any other base-only talent: equipment never boosts it.</summary>
        public static int OrdinaryWithoutGear(int nativeBaseRank, int maxLevel)
        {
            if (maxLevel <= 0) throw new ArgumentOutOfRangeException(nameof(maxLevel));
            return Math.Max(0, Math.Min(maxLevel, nativeBaseRank));
        }

        /// <summary>Key talents are binary effective unlock, never numeric rank or gear-boosted.</summary>
        public static int Key(bool effectivelyUnlocked) { return effectivelyUnlocked ? 1 : 0; }

        /// <summary>Combat infinite / high-cap apex node: clamped to its own max level with ZERO gear bonus.</summary>
        public static int CombatInfinite(int nativeBaseRank, int maxLevel)
        {
            if (maxLevel <= 0) throw new ArgumentOutOfRangeException(nameof(maxLevel));
            return Math.Max(0, Math.Min(maxLevel, nativeBaseRank));
        }

        /// <summary>Effective rank for one combat ordinary node using native base level plus the already-aggregated five-slot bonus map.</summary>
        public static int ForCombatNode(string nodeId, int nativeBaseRank, IDictionary<string, int> gearNodeBonuses, int maxLevel = CombatNormalMaxLevel)
        {
            if (!CombatTalentCatalog.IsCombatNormalNodeId(nodeId)) throw new ArgumentException("Not a combat ordinary talent node: " + (nodeId ?? "null"), nameof(nodeId));
            int gear = 0; if (gearNodeBonuses != null) gearNodeBonuses.TryGetValue(nodeId, out gear);
            return CombatNormal(nativeBaseRank, maxLevel, gear);
        }

        /// <summary>Build the effective-rank table for native combat ordinary nodes only. Missing native state is treated as unstudied (0).</summary>
        public static Dictionary<string, int> BuildCombatNormalTable(IEnumerable<string> combatNormalNodeIds, Func<string, int> nativeBaseRank, IDictionary<string, int> gearNodeBonuses, int maxLevel = CombatNormalMaxLevel)
        {
            if (combatNormalNodeIds == null) throw new ArgumentNullException(nameof(combatNormalNodeIds));
            if (nativeBaseRank == null) throw new ArgumentNullException(nameof(nativeBaseRank));
            var table = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string id in combatNormalNodeIds)
            {
                if (!CombatTalentCatalog.IsCombatNormalNodeId(id)) throw new ArgumentException("Non-combat-normal node in combat table: " + (id ?? "null"));
                table[id] = ForCombatNode(id, nativeBaseRank(id), gearNodeBonuses, maxLevel);
            }
            return table;
        }
    }
}
