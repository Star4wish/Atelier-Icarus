using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>Linear percentage modifiers contributed by the first four common combat ordinary talents.
    /// Inputs are effective ranks (native completed base + temporary gear). Pure aggregation; no Mecha writeback.</summary>
    public sealed class CombatModifierTotals
    {
        public int WeaponDamagePct, WeaponEnergyCostPct, WeaponFireRatePct, WeaponRangePct;
        public int MaxHpPct, ShieldCapacityPct, ShieldRechargePct, DamageTakenPct;
        public int WalkSpeedPct, FlightSpeedPct, WarpSpeedPct, MoveEnergyCostPct;
    }

    public static class NativeCombatModifiers
    {
        private static readonly Dictionary<string, KeyValuePair<string, int>> PerRank = new Dictionary<string, KeyValuePair<string, int>>(StringComparer.Ordinal)
        {
            ["combat.fire.r01.common"] = new KeyValuePair<string, int>("WeaponDamagePct", 4),
            ["combat.fire.r02.common"] = new KeyValuePair<string, int>("WeaponEnergyCostPct", -5),
            ["combat.fire.r03.common"] = new KeyValuePair<string, int>("WeaponFireRatePct", 3),
            ["combat.fire.r04.common"] = new KeyValuePair<string, int>("WeaponRangePct", 5),
            ["combat.survival.r01.common"] = new KeyValuePair<string, int>("MaxHpPct", 5),
            ["combat.survival.r02.common"] = new KeyValuePair<string, int>("ShieldCapacityPct", 6),
            ["combat.survival.r03.common"] = new KeyValuePair<string, int>("ShieldRechargePct", 6),
            ["combat.survival.r04.common"] = new KeyValuePair<string, int>("DamageTakenPct", -2),
            ["combat.mobility.r01.common"] = new KeyValuePair<string, int>("WalkSpeedPct", 4),
            ["combat.mobility.r02.common"] = new KeyValuePair<string, int>("FlightSpeedPct", 4),
            ["combat.mobility.r03.common"] = new KeyValuePair<string, int>("WarpSpeedPct", 3),
            ["combat.mobility.r04.common"] = new KeyValuePair<string, int>("MoveEnergyCostPct", -5),
        };
        public static IReadOnlyDictionary<string, KeyValuePair<string, int>> PerRankEffects { get { return PerRank; } }

        public static CombatModifierTotals Evaluate(IDictionary<string, int> effectiveRanks)
        {
            var totals = new CombatModifierTotals(); if (effectiveRanks == null) return totals;
            foreach (var kv in PerRank)
            {
                int rank; if (!effectiveRanks.TryGetValue(kv.Key, out rank) || rank <= 0) continue;
                int value = checked(kv.Value.Value * rank);
                switch (kv.Value.Key)
                {
                    case "WeaponDamagePct": totals.WeaponDamagePct = value; break;
                    case "WeaponEnergyCostPct": totals.WeaponEnergyCostPct = value; break;
                    case "WeaponFireRatePct": totals.WeaponFireRatePct = value; break;
                    case "WeaponRangePct": totals.WeaponRangePct = value; break;
                    case "MaxHpPct": totals.MaxHpPct = value; break;
                    case "ShieldCapacityPct": totals.ShieldCapacityPct = value; break;
                    case "ShieldRechargePct": totals.ShieldRechargePct = value; break;
                    case "DamageTakenPct": totals.DamageTakenPct = value; break;
                    case "WalkSpeedPct": totals.WalkSpeedPct = value; break;
                    case "FlightSpeedPct": totals.FlightSpeedPct = value; break;
                    case "WarpSpeedPct": totals.WarpSpeedPct = value; break;
                    case "MoveEnergyCostPct": totals.MoveEnergyCostPct = value; break;
                }
            }
            return totals;
        }
    }
}
