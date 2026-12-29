using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AtelierIcarus.Core
{
    /// <summary>
    /// Binary unlock flags for the 39 canonical combat key nodes (CK-*). Key nodes never carry numeric ranks,
    /// never receive gear bonuses, and are exposed as flags only. The single numeric key exception
    /// (CK-fire-25-1 BarrageFlood) is handled by <see cref="CombatStatAggregator"/> when building a sheet.
    /// </summary>
    public sealed class CombatKeyFlags
    {
        private static readonly string[] CanonicalKeyNodeIds =
        {
            "CK-fire-5-0", "CK-fire-10-0", "CK-fire-10-1", "CK-fire-10-2", "CK-fire-15-0", "CK-fire-15-1",
            "CK-fire-15-2", "CK-fire-20-0", "CK-fire-20-1", "CK-fire-20-2", "CK-fire-25-0", "CK-fire-25-1",
            "CK-fire-25-2", "CK-survival-5-0", "CK-survival-10-0", "CK-survival-10-1", "CK-survival-10-2",
            "CK-survival-15-0", "CK-survival-15-1", "CK-survival-15-2", "CK-survival-20-0", "CK-survival-20-1",
            "CK-survival-20-2", "CK-survival-25-0", "CK-survival-25-1", "CK-survival-25-2", "CK-mobility-5-0",
            "CK-mobility-10-0", "CK-mobility-10-1", "CK-mobility-10-2", "CK-mobility-15-0", "CK-mobility-15-1",
            "CK-mobility-15-2", "CK-mobility-20-0", "CK-mobility-20-1", "CK-mobility-20-2", "CK-mobility-25-0",
            "CK-mobility-25-1", "CK-mobility-25-2",
        };

        private readonly HashSet<string> unlocked = new HashSet<string>(StringComparer.Ordinal);

        internal CombatKeyFlags(IEnumerable<string> unlockedNodeIds)
        {
            if (unlockedNodeIds == null) return;
            foreach (string id in unlockedNodeIds)
            {
                if (string.IsNullOrEmpty(id)) continue;
                // Only canonical combat key NodeIds are accepted; ordinary nodes, alchemy keys and unknown ids are ignored.
                for (int i = 0; i < CanonicalKeyNodeIds.Length; i++)
                    if (string.Equals(CanonicalKeyNodeIds[i], id, StringComparison.Ordinal)) { unlocked.Add(id); break; }
            }
        }

        /// <summary>Canonical ordered list of the 39 combat key NodeIds.</summary>
        public static IReadOnlyList<string> CanonicalNodeIds { get { return CanonicalKeyNodeIds; } }

        /// <summary>An empty flag set (all 39 flags false).</summary>
        public static CombatKeyFlags Empty { get { return new CombatKeyFlags(null); } }

        /// <summary>True only when the supplied id is an unlocked canonical combat key NodeId.</summary>
        public bool IsUnlocked(string nodeId) { return !string.IsNullOrEmpty(nodeId) && unlocked.Contains(nodeId); }

        // ---- Fire ----
        public bool HasOverloadCore { get { return unlocked.Contains("CK-fire-5-0"); } }
        public bool HasLancePierce { get { return unlocked.Contains("CK-fire-10-0"); } }
        public bool HasDoubleLoading { get { return unlocked.Contains("CK-fire-10-1"); } }
        public bool HasFormationCommand { get { return unlocked.Contains("CK-fire-10-2"); } }
        public bool HasStellarGunnery { get { return unlocked.Contains("CK-fire-15-0"); } }
        public bool HasAmmoExpert { get { return unlocked.Contains("CK-fire-15-1"); } }
        public bool HasSwarmQueen { get { return unlocked.Contains("CK-fire-15-2"); } }
        public bool HasSolarProminence { get { return unlocked.Contains("CK-fire-20-0"); } }
        public bool HasBarrageStorm { get { return unlocked.Contains("CK-fire-20-1"); } }
        public bool HasSwarmTide { get { return unlocked.Contains("CK-fire-20-2"); } }
        public bool HasCoronaVerdict { get { return unlocked.Contains("CK-fire-25-0"); } }
        /// <summary>Barrage Flood (CK-fire-25-1): opens equipment slots 1..4 to secondaries and adds +15% secondary
        /// fire rate per equipped secondary (max 4 stacks). This is the only key node with a numeric sheet effect.</summary>
        public bool HasBarrageFlood { get { return unlocked.Contains("CK-fire-25-1"); } }
        public bool HasSwarmCalamity { get { return unlocked.Contains("CK-fire-25-2"); } }

        // ---- Survival ----
        public bool HasEmergencyShield { get { return unlocked.Contains("CK-survival-5-0"); } }
        public bool HasPhaseShield { get { return unlocked.Contains("CK-survival-10-0"); } }
        public bool HasNanoArmor { get { return unlocked.Contains("CK-survival-10-1"); } }
        public bool HasAutoFactory { get { return unlocked.Contains("CK-survival-10-2"); } }
        public bool HasAbsoluteBulwark { get { return unlocked.Contains("CK-survival-15-0"); } }
        public bool HasImmovable { get { return unlocked.Contains("CK-survival-15-1"); } }
        public bool HasMyriadMachines { get { return unlocked.Contains("CK-survival-15-2"); } }
        public bool HasShieldPrism { get { return unlocked.Contains("CK-survival-20-0"); } }
        public bool HasIronBody { get { return unlocked.Contains("CK-survival-20-1"); } }
        public bool HasSwarmLogistics { get { return unlocked.Contains("CK-survival-20-2"); } }
        public bool HasEternalBulwark { get { return unlocked.Contains("CK-survival-25-0"); } }
        public bool HasIndomitableSoul { get { return unlocked.Contains("CK-survival-25-1"); } }
        public bool HasDeusExMachina { get { return unlocked.Contains("CK-survival-25-2"); } }

        // ---- Mobility ----
        public bool HasDash { get { return unlocked.Contains("CK-mobility-5-0"); } }
        public bool HasPhaseDash { get { return unlocked.Contains("CK-mobility-10-0"); } }
        public bool HasWarpFold { get { return unlocked.Contains("CK-mobility-10-1"); } }
        public bool HasEnergyHeart { get { return unlocked.Contains("CK-mobility-10-2"); } }
        public bool HasAeolus { get { return unlocked.Contains("CK-mobility-15-0"); } }
        public bool HasStargate { get { return unlocked.Contains("CK-mobility-15-1"); } }
        public bool HasPerpetualMotion { get { return unlocked.Contains("CK-mobility-15-2"); } }
        public bool HasSonicBoom { get { return unlocked.Contains("CK-mobility-20-0"); } }
        public bool HasGateOfStars { get { return unlocked.Contains("CK-mobility-20-1"); } }
        public bool HasZeroPointReactor { get { return unlocked.Contains("CK-mobility-20-2"); } }
        public bool HasBlink { get { return unlocked.Contains("CK-mobility-25-0"); } }
        public bool HasWarpJump { get { return unlocked.Contains("CK-mobility-25-1"); } }
        public bool HasEternalCore { get { return unlocked.Contains("CK-mobility-25-2"); } }
    }

    /// <summary>
    /// Immutable-by-contract view of the aggregated combat sheet. Multipliers are 1.0 when neutral, percentages are
    /// 0 when neutral, flags are false and counts are 0. Required "final" values are clamped; the raw talent
    /// contribution fields are additive sums of v0.4 per-rank effects multiplied by the supplied effective rank.
    /// </summary>
    public sealed class CombatStatSheet
    {
        internal CombatStatSheet(CombatKeyFlags keyFlags) { KeyFlags = keyFlags ?? CombatKeyFlags.Empty; }

        // ---------------- Contract: flags, counts, required final stats ----------------
        public CombatKeyFlags KeyFlags { get; private set; }
        public int EquippedCount { get; internal set; }
        public int SecondaryCount { get; internal set; }
        public bool HasMainCannonGear { get; internal set; }
        public bool HasSecondaryGear { get; internal set; }
        public bool HasShieldGear { get; internal set; }
        public bool HasArmorGear { get; internal set; }
        public bool HasThrusterGear { get; internal set; }

        /// <summary>Final static shield absorption percentage, 0..95 (gear absorption + shield-tree talent + common).</summary>
        public int ShieldAbsorptionPct { get; internal set; }
        /// <summary>Final static shield absorption as a fraction, 0..0.95.</summary>
        public double ShieldAbsorption { get { return ShieldAbsorptionPct / 100.0; } }

        /// <summary>Final static damage reduction percentage, 0..60. Low-health/ultimate conditional DR is separate.</summary>
        public int DamageReductionPct { get; internal set; }
        public double DamageReduction { get { return DamageReductionPct / 100.0; } }

        /// <summary>Maximum of the final main and secondary weapon energy-cost reductions, 0..75.</summary>
        public int WeaponEnergyReductionPct { get; internal set; }
        /// <summary>Maximum of the final ground/flight, warp-keeping and warp-start movement energy reductions, 0..75.</summary>
        public int MoveEnergyReductionPct { get; internal set; }

        public int MainCannonCritChancePct { get; internal set; }
        public int SecondaryCritChancePct { get; internal set; }

        public double MainCannonDamageMultiplier { get; internal set; } = 1.0;
        public double MainCannonRangeMultiplier { get; internal set; } = 1.0;
        public double MainCannonIntervalMultiplier { get; internal set; } = 1.0;
        public double MainCannonEnergyCostMultiplier { get; internal set; } = 1.0;
        public double MainCannonEnergyCapacityMultiplier { get; internal set; } = 1.0;

        public double SecondaryDamageMultiplier { get; internal set; } = 1.0;
        public double SecondaryFireRateMultiplier { get; internal set; } = 1.0;
        public double SecondaryRangeMultiplier { get; internal set; } = 1.0;
        public double SecondaryEnergyCostMultiplier { get; internal set; } = 1.0;

        public double MaxHpMultiplier { get; internal set; } = 1.0;
        public double ShieldCapacityMultiplier { get; internal set; } = 1.0;
        public double ShieldRadiusMultiplier { get; internal set; } = 1.0;
        public double ShieldRechargeMultiplier { get; internal set; } = 1.0;

        public double WalkSpeedMultiplier { get; internal set; } = 1.0;
        public double FlightSpeedMultiplier { get; internal set; } = 1.0;
        public double WarpSpeedMultiplier { get; internal set; } = 1.0;

        public double MoveEnergyCostMultiplier { get; internal set; } = 1.0;
        public double WarpKeepingEnergyCostMultiplier { get; internal set; } = 1.0;
        public double WarpStartEnergyCostMultiplier { get; internal set; } = 1.0;

        /// <summary>Sum of normal 工蜂 construction-drone nodes (r06.c2 +1, r11.c2 +1, r16.c2 +2, r21.c2 +2 per rank).
        /// Key-only drone bonuses are not included.</summary>
        public int ConstructionDroneBonus { get; internal set; }
        /// <summary>Sum of normal 工蜂 pickup-range nodes (r08.c2 +3m, r12.c2 +5m, r17.c2 +8m, r22.c2 +8m per rank).
        /// Key-only pickup bonuses are not included.</summary>
        public float AutoPickupRadiusMeters { get; internal set; }

        // ---------------- Direct pass-through of all 39 key flags ----------------
        public bool HasOverloadCore { get { return KeyFlags.HasOverloadCore; } }
        public bool HasLancePierce { get { return KeyFlags.HasLancePierce; } }
        public bool HasDoubleLoading { get { return KeyFlags.HasDoubleLoading; } }
        public bool HasFormationCommand { get { return KeyFlags.HasFormationCommand; } }
        public bool HasStellarGunnery { get { return KeyFlags.HasStellarGunnery; } }
        public bool HasAmmoExpert { get { return KeyFlags.HasAmmoExpert; } }
        public bool HasSwarmQueen { get { return KeyFlags.HasSwarmQueen; } }
        public bool HasSolarProminence { get { return KeyFlags.HasSolarProminence; } }
        public bool HasBarrageStorm { get { return KeyFlags.HasBarrageStorm; } }
        public bool HasSwarmTide { get { return KeyFlags.HasSwarmTide; } }
        public bool HasCoronaVerdict { get { return KeyFlags.HasCoronaVerdict; } }
        public bool HasBarrageFlood { get { return KeyFlags.HasBarrageFlood; } }
        public bool HasSwarmCalamity { get { return KeyFlags.HasSwarmCalamity; } }
        public bool HasEmergencyShield { get { return KeyFlags.HasEmergencyShield; } }
        public bool HasPhaseShield { get { return KeyFlags.HasPhaseShield; } }
        public bool HasNanoArmor { get { return KeyFlags.HasNanoArmor; } }
        public bool HasAutoFactory { get { return KeyFlags.HasAutoFactory; } }
        public bool HasAbsoluteBulwark { get { return KeyFlags.HasAbsoluteBulwark; } }
        public bool HasImmovable { get { return KeyFlags.HasImmovable; } }
        public bool HasMyriadMachines { get { return KeyFlags.HasMyriadMachines; } }
        public bool HasShieldPrism { get { return KeyFlags.HasShieldPrism; } }
        public bool HasIronBody { get { return KeyFlags.HasIronBody; } }
        public bool HasSwarmLogistics { get { return KeyFlags.HasSwarmLogistics; } }
        public bool HasEternalBulwark { get { return KeyFlags.HasEternalBulwark; } }
        public bool HasIndomitableSoul { get { return KeyFlags.HasIndomitableSoul; } }
        public bool HasDeusExMachina { get { return KeyFlags.HasDeusExMachina; } }
        public bool HasDash { get { return KeyFlags.HasDash; } }
        public bool HasPhaseDash { get { return KeyFlags.HasPhaseDash; } }
        public bool HasWarpFold { get { return KeyFlags.HasWarpFold; } }
        public bool HasEnergyHeart { get { return KeyFlags.HasEnergyHeart; } }
        public bool HasAeolus { get { return KeyFlags.HasAeolus; } }
        public bool HasStargate { get { return KeyFlags.HasStargate; } }
        public bool HasPerpetualMotion { get { return KeyFlags.HasPerpetualMotion; } }
        public bool HasSonicBoom { get { return KeyFlags.HasSonicBoom; } }
        public bool HasGateOfStars { get { return KeyFlags.HasGateOfStars; } }
        public bool HasZeroPointReactor { get { return KeyFlags.HasZeroPointReactor; } }
        public bool HasBlink { get { return KeyFlags.HasBlink; } }
        public bool HasWarpJump { get { return KeyFlags.HasWarpJump; } }
        public bool HasEternalCore { get { return KeyFlags.HasEternalCore; } }

        // ---------------- Raw talent contribution fields (fire) ----------------
        /// <summary>Common fire r01.common: all weapon damage +4%/rank.</summary>
        public int CommonWeaponDamagePct { get; internal set; }
        /// <summary>Common fire r02.common: all weapon energy cost -5%/rank (stored as positive reduction).</summary>
        public int CommonWeaponEnergyReductionPct { get; internal set; }
        /// <summary>Common fire r03.common: all weapon fire rate +3%/rank.</summary>
        public int CommonWeaponFireRatePct { get; internal set; }
        /// <summary>Common fire r04.common: all weapon range +5%/rank.</summary>
        public int CommonWeaponRangePct { get; internal set; }
        /// <summary>Fire lance r06.c0 + r22.c0: main cannon damage +6%/+8% per rank.</summary>
        public int MainCannonDamagePct { get; internal set; }
        /// <summary>Fire lance r07.c0: main cannon range +8%/rank.</summary>
        public int MainCannonRangePct { get; internal set; }
        /// <summary>Fire lance r09.c0: main cannon energy capacity +10%/rank.</summary>
        public int MainCannonEnergyCapacityPct { get; internal set; }
        /// <summary>Fire lance r13.c0: main cannon interval -4%/rank (stored as positive reduction).</summary>
        public int MainCannonIntervalReductionPct { get; internal set; }
        /// <summary>Fire lance r08.c0 + r17.c0: main cannon bonus damage vs shields 8%/+10% per rank (conditional target).</summary>
        public int MainCannonShieldDamagePct { get; internal set; }
        /// <summary>Fire lance r14.c0: main cannon added burn 5%/rank (conditional damage-over-time).</summary>
        public int MainCannonBurnDamagePct { get; internal set; }
        /// <summary>Fire lance r16.c0: charge damage cap +15%/rank (conditional charged shot).</summary>
        public int MainCannonChargeDamageCapPct { get; internal set; }
        /// <summary>Fire lance r21.c0: charge damage +10%/rank (conditional charged shot).</summary>
        public int MainCannonChargeDamagePct { get; internal set; }
        /// <summary>Fire lance r19.c0: full-charge shockwave +10%/rank (conditional).</summary>
        public int MainCannonFullChargeShockwavePct { get; internal set; }
        /// <summary>Fire lance r18.c0: charge movement-speed penalty -20%/rank (stored as positive reduction).</summary>
        public int MainCannonChargeMovePenaltyReductionPct { get; internal set; }
        /// <summary>Fire lance r23.c0: solar prominence damage +15%/rank (conditional on the prominence key/area).</summary>
        public int CoronaDamagePct { get; internal set; }
        /// <summary>Fire lance r24.c0: damage vs bosses/black-fog cores +10%/rank (conditional target).</summary>
        public int BossDamagePct { get; internal set; }
        /// <summary>Fire lance r12.c0: Overload duration +1s/rank (only meaningful when overload is unlocked by key).</summary>
        public int OverloadDurationBonusSeconds { get; internal set; }
        /// <summary>Fire lance r11.c0: main cannon crit chance +3%/rank (raw before the 60% cap).</summary>
        public int MainCannonCritChanceBonusPct { get; internal set; }

        /// <summary>Fire barrage r08.c1: secondary damage +6%/rank.</summary>
        public int SecondaryDamagePct { get; internal set; }
        /// <summary>Fire barrage r06.c1 + r11.c1 + r18.c1: secondary fire rate +6%/+5%/+8% per rank.</summary>
        public int SecondaryFireRatePct { get; internal set; }
        /// <summary>Fire barrage r07.c1: secondary range +8%/rank.</summary>
        public int SecondaryRangePct { get; internal set; }
        /// <summary>Fire barrage r09.c1 + r21.c1: secondary energy cost -6%/-8% per rank (stored as positive reduction).</summary>
        public int SecondaryEnergyReductionPct { get; internal set; }
        /// <summary>Fire barrage r12.c1 + r23.c1: secondary armour ignore +5%/+8% per rank.</summary>
        public int SecondaryArmorPenetrationPct { get; internal set; }
        /// <summary>Fire barrage r13.c1: at effective rank 3+, simultaneously attacks 2 targets; otherwise 1 (neutral default).</summary>
        public int SecondarySimultaneousTargets { get; internal set; } = 1;
        /// <summary>True when r13.c1 reached rank 3 (multi-target lock-on active).</summary>
        public bool SecondaryMultiTargetEnabled { get { return SecondarySimultaneousTargets > 1; } }
        /// <summary>Fire barrage r14.c1: secondary area +8%/rank.</summary>
        public int SecondaryAreaPct { get; internal set; }
        /// <summary>Fire barrage r16.c1: secondary damage +10%/rank for 3s after auto-adapting ammo (conditional, needs Ammo Expert).</summary>
        public int SecondaryAdaptationDamagePct { get; internal set; }
        /// <summary>Fire barrage r17.c1: at effective rank 3+, salvo count +1 (threshold bonus, no scaling past rank 3).</summary>
        public int SecondarySalvoBonus { get; internal set; }
        /// <summary>Fire barrage r19.c1: every-5-missile salvo damage +15%/rank (conditional salvo).</summary>
        public int SecondarySaturationDamagePct { get; internal set; }
        /// <summary>Fire barrage r22.c1: secondary explosion area +10%/rank.</summary>
        public int SecondaryExplosionAreaPct { get; internal set; }
        /// <summary>Fire barrage r24.c1: secondary crit chance +4%/rank (raw before the 60% cap).</summary>
        public int SecondaryCritChanceBonusPct { get; internal set; }

        /// <summary>Fire swarm r06.c2 + r16.c2 + r21.c2: combat drone count +1/rank each (key-only drone bonuses excluded).</summary>
        public int CombatDroneCountBonus { get; internal set; }
        /// <summary>Fire swarm r16.c2: at effective rank 3+, formation count +1 (threshold field).</summary>
        public int CombatDroneFormationBonus { get; internal set; }
        /// <summary>Fire swarm r07.c2 + r22.c2: combat drone damage +8%/rank.</summary>
        public int CombatDroneDamagePct { get; internal set; }
        /// <summary>Fire swarm r08.c2 + r23.c2: combat drone durability +10%/rank.</summary>
        public int CombatDroneDurabilityPct { get; internal set; }
        /// <summary>Fire swarm r09.c2: combat drone replenish +10%/rank.</summary>
        public int CombatDroneReplenishPct { get; internal set; }
        /// <summary>Fire swarm r11.c2 + r24.c2: combat drone attack speed +6%/+8% per rank.</summary>
        public int CombatDroneAttackSpeedPct { get; internal set; }
        /// <summary>Fire swarm r12.c2: combat drone damage reduction 4%/rank.</summary>
        public int CombatDroneDamageReductionPct { get; internal set; }
        /// <summary>Fire swarm r13.c2: energy restored on combat drone kill 1%/rank.</summary>
        public int CombatDroneKillEnergyRestorePct { get; internal set; }
        /// <summary>Fire swarm r14.c2: combat drone death explosion 50%/rank.</summary>
        public int CombatDroneDeathExplosionPct { get; internal set; }
        /// <summary>Fire swarm r17.c2: player damage +1%/rank per live combat drone (runtime must multiply by drone count).</summary>
        public int CombatDroneLinkDamagePctPerDrone { get; internal set; }
        /// <summary>Fire swarm r18.c2: combat drones absorb 5%/rank of incoming damage.</summary>
        public int CombatDroneShieldAbsorbPct { get; internal set; }
        /// <summary>Fire swarm r19.c2: combat drone explosions +20%/rank.</summary>
        public int CombatDroneExplosionDamagePct { get; internal set; }

        // ---------------- Raw talent contribution fields (survival) ----------------
        /// <summary>Common survival r01.common: max HP +5%/rank.</summary>
        public int CommonMaxHpPct { get; internal set; }
        /// <summary>Common survival r02.common: shield capacity +6%/rank.</summary>
        public int CommonShieldCapacityPct { get; internal set; }
        /// <summary>Common survival r03.common: shield recharge rate +6%/rank.</summary>
        public int CommonShieldRechargePct { get; internal set; }
        /// <summary>Common survival r04.common: damage taken -2%/rank (stored as positive static DR contribution).</summary>
        public int CommonDamageReductionPct { get; internal set; }
        /// <summary>Reserved common shield absorption contribution; no v0.4 ordinary node uses it, kept for the contract formula.</summary>
        public int CommonShieldAbsorptionPct { get; internal set; }
        /// <summary>Survival ironwall r06.c1 + r16.c1 + r21.c1: HP +8%/+10%/+10% per rank.</summary>
        public int ArmorTreeHpPct { get; internal set; }
        /// <summary>Survival ironwall r07.c1 + r11.c1 + r17.c1 + r22.c1: damage reduction +2%/rank each.</summary>
        public int ArmorTreeDamageReductionPct { get; internal set; }
        /// <summary>Total HP talent percentage (common + armor tree).</summary>
        public int MaxHpPct { get; internal set; }
        /// <summary>Survival bulwark r06.c0 + r13.c0 + r16.c0 + r21.c0: shield capacity +8%/+10%/+10%/+10% per rank.</summary>
        public int ShieldTreeCapacityPct { get; internal set; }
        /// <summary>Survival bulwark r08.c0 + r17.c0 + r22.c0: shield absorption +2%/rank each.</summary>
        public int ShieldTreeAbsorptionPct { get; internal set; }
        /// <summary>Survival bulwark r13.c0 (-10%/rank), r19.c0 (+8%/rank), r24.c0 (+8%/rank): shield recharge-rate talent sum.</summary>
        public int ShieldTreeRechargePct { get; internal set; }
        /// <summary>Total shield capacity talent percentage (common + bulwark tree).</summary>
        public int ShieldCapacityPct { get; internal set; }
        /// <summary>Total shield recharge-rate talent percentage (common + bulwark + reactor). Negative is possible.</summary>
        public int ShieldRechargePct { get; internal set; }
        /// <summary>Survival bulwark r07.c0: shield radius +6%/rank.</summary>
        public int ShieldRadiusPct { get; internal set; }
        /// <summary>Survival bulwark r09.c0: shield recharge delay -8%/rank (stored as positive reduction).</summary>
        public int ShieldRechargeDelayReductionPct { get; internal set; }
        /// <summary>Survival bulwark r11.c0: shield burst damage +10%/rank.</summary>
        public int ShieldBurstDamagePct { get; internal set; }
        /// <summary>Survival bulwark r12.c0 + r23.c0: shield reflect 5%/rank of absorbed damage.</summary>
        public int ShieldReflectPct { get; internal set; }
        /// <summary>Survival bulwark r18.c0: shield-break explosion +10%/rank.</summary>
        public int ShieldBreakExplosionPct { get; internal set; }
        /// <summary>Survival bulwark r14.c0: when rank &gt; 0, a broken shield recharges after 2s (0 when not learned).</summary>
        public int ShieldBreakRechargeSeconds { get; internal set; }
        /// <summary>Gear-only shield absorption percentage (60/70/80 for an equipped MK1/2/3 shield; 0 if none).</summary>
        public int ShieldAbsorptionGearPct { get; internal set; }
        /// <summary>Gear-only armor damage reduction percentage (5/10/15 for an equipped MK1/2/3 armor; 0 if none).</summary>
        public int ArmorGearDamageReductionPct { get; internal set; }
        /// <summary>Survival ironwall r08.c1: out-of-combat regeneration +1%/s/rank.</summary>
        public int OutOfCombatRegenPctPerSecond { get; internal set; }
        /// <summary>Survival ironwall r09.c1: low-health damage reduction +3%/rank (conditional; NOT part of static DR).</summary>
        public int LowHealthDamageReductionPct { get; internal set; }
        /// <summary>Survival ironwall r12.c1 + r18.c1 + r23.c1: HP regeneration +10%/+15%/+15% per rank.</summary>
        public int HpRegenerationPct { get; internal set; }
        /// <summary>Survival ironwall r14.c1 + r19.c1 + r24.c1: melee thorns +10%/+15%/+15% per rank.</summary>
        public int MeleeReflectPct { get; internal set; }
        /// <summary>Survival ironwall r13.c1 "Unyielding": effective rank while learned (0 = not learned). v0.4 only specifies
        /// the base 120s death-immunity cooldown and that rank lowers it; no per-rank curve is given, so the runtime
        /// maps the tier to its own timer. Kept separate from the static DR cap.</summary>
        public int DeathImmunityTier { get; internal set; }
        /// <summary>True when r13.c1 is learned at any positive effective rank.</summary>
        public bool HasDeathImmunity { get { return DeathImmunityTier > 0; } }
        /// <summary>Survival drone r07.c2 + r13.c2 + r18.c2 + r23.c2: construction speed +8%/+10%/+12%/+12% per rank.</summary>
        public int ConstructionSpeedPct { get; internal set; }
        /// <summary>Survival drone r09.c2 + r14.c2 + r19.c2 + r24.c2: repair speed +10%/+10%/+12%/+12% per rank.</summary>
        public int RepairSpeedPct { get; internal set; }

        // ---------------- Raw talent contribution fields (mobility) ----------------
        /// <summary>Common mobility r01.common: walk speed +4%/rank.</summary>
        public int CommonWalkSpeedPct { get; internal set; }
        /// <summary>Common mobility r02.common: flight speed +4%/rank.</summary>
        public int CommonFlightSpeedPct { get; internal set; }
        /// <summary>Common mobility r03.common: warp speed +3%/rank.</summary>
        public int CommonWarpSpeedPct { get; internal set; }
        /// <summary>Common mobility r04.common: movement energy cost -5%/rank (stored as positive reduction).</summary>
        public int CommonMoveEnergyReductionPct { get; internal set; }

        /// <summary>Mobility sprint r06.c0 + r11.c0 + r16.c0 + r21.c0: walk speed +5%/+5%/+6%/+6% per rank.</summary>
        public int SprintWalkSpeedPct { get; internal set; }
        /// <summary>Mobility sprint r07.c0: acceleration/turn +8%/rank.</summary>
        public int AccelerationTurnPct { get; internal set; }
        /// <summary>Mobility sprint r08.c0: flight speed +6%/rank.</summary>
        public int FlightSpeedPct { get; internal set; }
        /// <summary>Mobility warp r08.c1 + r13.c1 + r18.c1: sail/navigation speed +6%/+8%/+8% per rank.</summary>
        public int SailSpeedPct { get; internal set; }
        /// <summary>Mobility warp r06.c1 + r11.c1 + r16.c1 + r21.c1: warp speed +5%/+6%/+6%/+6% per rank.</summary>
        public int WarpSpeedPct { get; internal set; }
        /// <summary>Mobility sprint r09.c0: flight energy cost -6%/rank (stored as positive reduction).</summary>
        public int FlightEnergyReductionPct { get; internal set; }
        /// <summary>Mobility sprint r12.c0 + r17.c0 + r22.c0: dash cooldown -10%/rank.</summary>
        public int DashCooldownReductionPct { get; internal set; }
        /// <summary>Mobility sprint r13.c0: dash distance +10%/rank.</summary>
        public int DashDistancePct { get; internal set; }
        /// <summary>Mobility sprint r14.c0: high-speed damage reduction +3%/rank (conditional).</summary>
        public int HighSpeedDamageReductionPct { get; internal set; }
        /// <summary>Mobility sprint r18.c0 + r23.c0: dash impact damage +20%/rank.</summary>
        public int DashImpactDamagePct { get; internal set; }
        /// <summary>Mobility sprint r19.c0 + r24.c0: dash invincibility frames +0.1s/rank.</summary>
        public double DashInvincibilitySeconds { get; internal set; }
        /// <summary>Mobility warp r07.c1 + r23.c1: warp-keeping energy cost -6%/-8% per rank (specific contribution).</summary>
        public int WarpKeepingEnergyReductionPct { get; internal set; }
        /// <summary>Mobility warp r09.c1: warp-start energy cost -8%/rank.</summary>
        public int WarpStartEnergyReductionPct { get; internal set; }
        /// <summary>Mobility warp r12.c1 + r17.c1 + r22.c1: warp/jump cooldown -8%/rank.</summary>
        public int WarpCooldownReductionPct { get; internal set; }
        /// <summary>Mobility warp r14.c1: damage reduction while warping 5%/rank (conditional).</summary>
        public int WarpDamageReductionPct { get; internal set; }
        /// <summary>Mobility warp r19.c1 + r24.c1: warp/jump range +10%/rank.</summary>
        public int WarpJumpRangePct { get; internal set; }
        /// <summary>Mobility reactor r06.c2 + r11.c2 + r16.c2 + r21.c2: core energy capacity +8%/+10%/+10%/+10% per rank.</summary>
        public int EnergyCapacityPct { get; internal set; }
        /// <summary>Core energy capacity multiplier (1 + EnergyCapacityPct/100). Secondary to the weapon energy capacity field.</summary>
        public double CoreEnergyCapacityMultiplier { get; internal set; } = 1.0;
        /// <summary>Mobility reactor r17.c2 + r22.c2: core energy recovery +10%/rank.</summary>
        public int EnergyRechargePct { get; internal set; }
        /// <summary>Core energy recovery multiplier (1 + EnergyRechargePct/100).</summary>
        public double EnergyRechargeMultiplier { get; internal set; } = 1.0;
        /// <summary>Mobility reactor r07.c2 + r12.c2 + r18.c2 + r23.c2: fuel heat value +5%/+6%/+6%/+6% per rank.</summary>
        public int FuelHeatValuePct { get; internal set; }
        /// <summary>Mobility reactor r08.c2: energy restored on kill +1%/rank.</summary>
        public int KillEnergyRestorePct { get; internal set; }
        /// <summary>Mobility reactor r09.c2: low-energy recovery +10%/rank.</summary>
        public int LowEnergyRecoveryPct { get; internal set; }
        /// <summary>Mobility reactor r13.c2 + r19.c2 + r24.c2: shield recharge +8%/rank (reactor branch contribution).</summary>
        public int ReactorShieldRechargePct { get; internal set; }
        /// <summary>Mobility reactor r14.c2: weapon energy cost -6%/rank (applies to all weapons).</summary>
        public int ReactorWeaponEnergyReductionPct { get; internal set; }

        // ---------------- Final derived reductions used by the required multipliers ----------------
        /// <summary>Final main-cannon energy-cost reduction percentage (0..75) after the common + reactor weapon reductions.</summary>
        public int MainCannonEnergyCostReductionPct { get; internal set; }
        /// <summary>Final secondary energy-cost reduction percentage (0..75) after common + reactor + secondary-specific reductions.</summary>
        public int SecondaryEnergyCostReductionPct { get; internal set; }
        /// <summary>Final ground/flight movement energy-cost reduction percentage (0..75).</summary>
        public int MoveEnergyCostReductionPct { get; internal set; }
        /// <summary>Final warp-keeping energy-cost reduction percentage (0..75).</summary>
        public int WarpKeepingEnergyCostReductionPct { get; internal set; }
        /// <summary>Final warp-start energy-cost reduction percentage (0..75).</summary>
        public int WarpStartEnergyCostReductionPct { get; internal set; }

        /// <summary>Static DR plus the conditional low-health DR, clamped to 75 only when a low-health bonus is present;
        /// otherwise the static 60 cap applies. Runtime decides when the low-health condition is active.</summary>
        public int LowHealthTotalDamageReductionPct
        {
            get { return CombatStatAggregator.ClampDamageReductionPct(DamageReductionPct + LowHealthDamageReductionPct, LowHealthDamageReductionPct > 0); }
        }
        public double LowHealthTotalDamageReduction { get { return LowHealthTotalDamageReductionPct / 100.0; } }

        /// <summary>Concise Chinese summary of the key final values and counts. Safe on a neutral sheet.</summary>
        public string ToSummaryZh()
        {
            var sb = new StringBuilder(320);
            sb.Append("主炮[").Append(HasMainCannonGear ? "已装备" : "无装备").Append("] 伤害×").Append(F2(MainCannonDamageMultiplier))
              .Append(" 射程×").Append(F2(MainCannonRangeMultiplier)).Append(" 间隔×").Append(F2(MainCannonIntervalMultiplier))
              .Append(" 能耗×").Append(F2(MainCannonEnergyCostMultiplier)).Append(" 暴击").Append(MainCannonCritChancePct).Append('%');
            sb.Append(" | 副炮").Append(SecondaryCount).Append("门 伤害×").Append(F2(SecondaryDamageMultiplier))
              .Append(" 射速×").Append(F2(SecondaryFireRateMultiplier)).Append(" 射程×").Append(F2(SecondaryRangeMultiplier))
              .Append(" 能耗×").Append(F2(SecondaryEnergyCostMultiplier)).Append(" 暴击").Append(SecondaryCritChancePct).Append('%');
            sb.Append(" | 护盾[").Append(HasShieldGear ? "已装备" : "无装备").Append("] 容量×").Append(F2(ShieldCapacityMultiplier))
              .Append(" 吸收").Append(ShieldAbsorptionPct).Append("% 充能×").Append(F2(ShieldRechargeMultiplier));
            sb.Append(" | 装甲[").Append(HasArmorGear ? "已装备" : "无装备").Append("] HP×").Append(F2(MaxHpMultiplier))
              .Append(" 减伤").Append(DamageReductionPct).Append('%');
            sb.Append(" | 推进[").Append(HasThrusterGear ? "已装备" : "无装备").Append("] 步行×").Append(F2(WalkSpeedMultiplier))
              .Append(" 飞行×").Append(F2(FlightSpeedMultiplier)).Append(" 曲速×").Append(F2(WarpSpeedMultiplier))
              .Append(" 移动能耗×").Append(F2(MoveEnergyCostMultiplier));
            sb.Append(" | 装备").Append(EquippedCount).Append("/5 建设无人机+").Append(ConstructionDroneBonus)
              .Append(" 战斗无人机+").Append(CombatDroneCountBonus)
              .Append(" 拾取半径+").Append(AutoPickupRadiusMeters.ToString("0.#", CultureInfo.InvariantCulture)).Append('m');
            return sb.ToString();
        }

        private static string F2(double value) { return value.ToString("0.00", CultureInfo.InvariantCulture); }
    }

    /// <summary>
    /// Pure aggregation of the five-slot equipment loadout, already-computed combat ordinary effective ranks
    /// (native base + temporary gear, never re-applied here) and unlocked combat key NodeIds into a
    /// <see cref="CombatStatSheet"/>. No game assembly, no TechState writes, no NaN.
    /// </summary>
    public static class CombatStatAggregator
    {
        public const int DamageReductionCapPct = 60;
        public const int UltimateOrLowHealthDamageReductionCapPct = 75;
        public const int ShieldAbsorptionCapPct = 95;
        public const int EnergyCostReductionCapPct = 75;
        public const int CritChanceCapPct = 60;

        // v0.4 gear MK tables (index = Mark - 1).
        public static readonly IReadOnlyList<double> MainCannonDamageMkTable = new[] { 1.00, 1.35, 1.80 };
        public static readonly IReadOnlyList<double> MainCannonRangeMkTable = new[] { 1.00, 1.15, 1.30 };
        public static readonly IReadOnlyList<double> SecondaryDpsMkTable = new[] { 1.00, 1.30, 1.70 };
        public static readonly IReadOnlyList<double> SecondaryRangeMkTable = new[] { 0.90, 0.95, 1.00 };
        public static readonly IReadOnlyList<double> ShieldCapacityMkTable = new[] { 1.00, 1.40, 1.90 };
        public static readonly IReadOnlyList<double> ShieldAbsorptionMkPctTable = new[] { 60.0, 70.0, 80.0 };
        public static readonly IReadOnlyList<double> ArmorHpMkTable = new[] { 1.00, 1.30, 1.70 };
        public static readonly IReadOnlyList<double> ArmorDamageReductionMkPctTable = new[] { 5.0, 10.0, 15.0 };
        public static readonly IReadOnlyList<double> ThrusterWalkMkTable = new[] { 1.00, 1.15, 1.35 };
        public static readonly IReadOnlyList<double> ThrusterWarpMkTable = new[] { 1.00, 1.10, 1.25 };

        /// <summary>All 156 canonical combat ordinary NodeIds (52 per tree: r01..r04.common + r06..r24 branch c0..c2).</summary>
        public static IReadOnlyList<string> CanonicalCombatNormalNodeIds { get { return CanonicalNormalIds; } }
        /// <summary>The 39 canonical combat key NodeIds.</summary>
        public static IReadOnlyList<string> CanonicalCombatKeyNodeIds { get { return CombatKeyFlags.CanonicalNodeIds; } }

        private static readonly string[] CanonicalNormalIds = BuildCanonicalNormalNodeIds();

        private static string[] BuildCanonicalNormalNodeIds()
        {
            var list = new List<string>(156);
            string[] trees = { "fire", "survival", "mobility" };
            int[] branchRows = { 6, 7, 8, 9, 11, 12, 13, 14, 16, 17, 18, 19, 21, 22, 23, 24 };
            foreach (string tree in trees)
            {
                for (int row = 1; row <= 4; row++)
                    list.Add("combat." + tree + ".r" + row.ToString("00", CultureInfo.InvariantCulture) + ".common");
                foreach (int row in branchRows)
                    for (int c = 0; c < 3; c++)
                        list.Add("combat." + tree + ".r" + row.ToString("00", CultureInfo.InvariantCulture) + ".c" + c);
            }
            return list.ToArray();
        }

        /// <summary>Clamp a percentage to 0..cap (or 0..75 when an ultimate/low-health condition is active).</summary>
        public static int ClampDamageReductionPct(int pct, bool ultimateOrLowHealth = false)
        {
            int cap = ultimateOrLowHealth ? UltimateOrLowHealthDamageReductionCapPct : DamageReductionCapPct;
            if (pct < 0) return 0;
            return pct > cap ? cap : pct;
        }

        /// <summary>Fresh neutral sheet (no gear, no ranks, no unlocked keys).</summary>
        public static CombatStatSheet Neutral { get { return Aggregate(null, null, null); } }

        /// <summary>
        /// Aggregate the 5-slot loadout (index 0..4 is the real equipment slot), supplied combat ordinary
        /// effective ranks and unlocked combat key NodeIds. Null/missing inputs produce a neutral sheet.
        /// Wrong-slot placement is ignored (not thrown). Gear node bonuses are NOT applied here because the
        /// supplied effective ranks already include them.
        /// </summary>
        public static CombatStatSheet Aggregate(
            IReadOnlyList<GearVariant> slotVariants,
            IReadOnlyDictionary<string, int> combatNormalEffectiveRanks,
            IReadOnlyCollection<string> unlockedCombatKeyNodeIds)
        {
            var flags = new CombatKeyFlags(unlockedCombatKeyNodeIds);
            var sheet = new CombatStatSheet(flags);
            bool barrageFlood = flags.HasBarrageFlood;

            GearVariant main = null, shield = null, armor = null, thruster = null;
            var secondaries = new List<GearVariant>(4);
            int slotCount = slotVariants == null ? 0 : slotVariants.Count;
            for (int slot = 0; slot < 5 && slot < slotCount; slot++)
            {
                GearVariant v = slotVariants[slot];
                if (v == null || v.Base == null) continue;
                switch (slot)
                {
                    case 0:
                        if (v.Slot == GearSlot.MainCannon && main == null) main = v;
                        break;
                    case 1:
                        if (v.Slot == GearSlot.Secondary) secondaries.Add(v);
                        break;
                    case 2:
                        if (v.Slot == GearSlot.Shield) { if (shield == null) shield = v; }
                        else if (barrageFlood && v.Slot == GearSlot.Secondary) secondaries.Add(v);
                        break;
                    case 3:
                        if (v.Slot == GearSlot.Armor && armor == null) armor = v;
                        else if (barrageFlood && v.Slot == GearSlot.Secondary) secondaries.Add(v);
                        break;
                    case 4:
                        if (v.Slot == GearSlot.Thruster && thruster == null) thruster = v;
                        else if (barrageFlood && v.Slot == GearSlot.Secondary) secondaries.Add(v);
                        break;
                }
            }

            sheet.HasMainCannonGear = main != null;
            sheet.HasSecondaryGear = secondaries.Count > 0;
            sheet.HasShieldGear = shield != null;
            sheet.HasArmorGear = armor != null;
            sheet.HasThrusterGear = thruster != null;
            sheet.SecondaryCount = secondaries.Count;
            sheet.EquippedCount = (main != null ? 1 : 0) + secondaries.Count + (shield != null ? 1 : 0) + (armor != null ? 1 : 0) + (thruster != null ? 1 : 0);

            if (combatNormalEffectiveRanks != null)
            {
                for (int i = 0; i < CanonicalNormalIds.Length; i++)
                {
                    string id = CanonicalNormalIds[i];
                    int rank;
                    if (!combatNormalEffectiveRanks.TryGetValue(id, out rank) || rank <= 0) continue;
                    ApplyNormalNode(sheet, id, rank);
                }
            }

            FinalizeSheet(sheet, main, shield, armor, thruster, secondaries, barrageFlood);
            return sheet;
        }

        /// <summary>Apply one v0.4 ordinary node contribution = per-rank value * supplied effective rank.</summary>
        private static void ApplyNormalNode(CombatStatSheet s, string nodeId, int rank)
        {
            switch (nodeId)
            {
                // ----- Fire common -----
                case "combat.fire.r01.common": s.CommonWeaponDamagePct += 4 * rank; break;
                case "combat.fire.r02.common": s.CommonWeaponEnergyReductionPct += 5 * rank; break;
                case "combat.fire.r03.common": s.CommonWeaponFireRatePct += 3 * rank; break;
                case "combat.fire.r04.common": s.CommonWeaponRangePct += 5 * rank; break;

                // ----- Fire lance (main cannon) -----
                case "combat.fire.r06.c0": s.MainCannonDamagePct += 6 * rank; break;
                case "combat.fire.r07.c0": s.MainCannonRangePct += 8 * rank; break;
                case "combat.fire.r08.c0": s.MainCannonShieldDamagePct += 8 * rank; break;
                case "combat.fire.r09.c0": s.MainCannonEnergyCapacityPct += 10 * rank; break;
                case "combat.fire.r11.c0": s.MainCannonCritChanceBonusPct += 3 * rank; break;
                case "combat.fire.r12.c0": s.OverloadDurationBonusSeconds += rank; break;
                case "combat.fire.r13.c0": s.MainCannonIntervalReductionPct += 4 * rank; break;
                case "combat.fire.r14.c0": s.MainCannonBurnDamagePct += 5 * rank; break;
                case "combat.fire.r16.c0": s.MainCannonChargeDamageCapPct += 15 * rank; break;
                case "combat.fire.r17.c0": s.MainCannonShieldDamagePct += 10 * rank; break;
                case "combat.fire.r18.c0": s.MainCannonChargeMovePenaltyReductionPct += 20 * rank; break;
                case "combat.fire.r19.c0": s.MainCannonFullChargeShockwavePct += 10 * rank; break;
                case "combat.fire.r21.c0": s.MainCannonChargeDamagePct += 10 * rank; break;
                case "combat.fire.r22.c0": s.MainCannonDamagePct += 8 * rank; break;
                case "combat.fire.r23.c0": s.CoronaDamagePct += 15 * rank; break;
                case "combat.fire.r24.c0": s.BossDamagePct += 10 * rank; break;

                // ----- Fire barrage (secondary) -----
                case "combat.fire.r06.c1": s.SecondaryFireRatePct += 6 * rank; break;
                case "combat.fire.r07.c1": s.SecondaryRangePct += 8 * rank; break;
                case "combat.fire.r08.c1": s.SecondaryDamagePct += 6 * rank; break;
                case "combat.fire.r09.c1": s.SecondaryEnergyReductionPct += 6 * rank; break;
                case "combat.fire.r11.c1": s.SecondaryFireRatePct += 5 * rank; break;
                case "combat.fire.r12.c1": s.SecondaryArmorPenetrationPct += 5 * rank; break;
                case "combat.fire.r13.c1":
                    if (rank >= 3) s.SecondarySimultaneousTargets = 2;
                    break;
                case "combat.fire.r14.c1": s.SecondaryAreaPct += 8 * rank; break;
                case "combat.fire.r16.c1": s.SecondaryAdaptationDamagePct += 10 * rank; break;
                case "combat.fire.r17.c1":
                    if (rank >= 3) s.SecondarySalvoBonus += 1;
                    break;
                case "combat.fire.r18.c1": s.SecondaryFireRatePct += 8 * rank; break;
                case "combat.fire.r19.c1": s.SecondarySaturationDamagePct += 15 * rank; break;
                case "combat.fire.r21.c1": s.SecondaryEnergyReductionPct += 8 * rank; break;
                case "combat.fire.r22.c1": s.SecondaryExplosionAreaPct += 10 * rank; break;
                case "combat.fire.r23.c1": s.SecondaryArmorPenetrationPct += 8 * rank; break;
                case "combat.fire.r24.c1": s.SecondaryCritChanceBonusPct += 4 * rank; break;

                // ----- Fire swarm (combat drones) -----
                case "combat.fire.r06.c2": s.CombatDroneCountBonus += 1 * rank; break;
                case "combat.fire.r07.c2": s.CombatDroneDamagePct += 8 * rank; break;
                case "combat.fire.r08.c2": s.CombatDroneDurabilityPct += 10 * rank; break;
                case "combat.fire.r09.c2": s.CombatDroneReplenishPct += 10 * rank; break;
                case "combat.fire.r11.c2": s.CombatDroneAttackSpeedPct += 6 * rank; break;
                case "combat.fire.r12.c2": s.CombatDroneDamageReductionPct += 4 * rank; break;
                case "combat.fire.r13.c2": s.CombatDroneKillEnergyRestorePct += 1 * rank; break;
                case "combat.fire.r14.c2": s.CombatDroneDeathExplosionPct += 50 * rank; break;
                case "combat.fire.r16.c2":
                    s.CombatDroneCountBonus += 1 * rank;
                    if (rank >= 3) s.CombatDroneFormationBonus += 1;
                    break;
                case "combat.fire.r17.c2": s.CombatDroneLinkDamagePctPerDrone += 1 * rank; break;
                case "combat.fire.r18.c2": s.CombatDroneShieldAbsorbPct += 5 * rank; break;
                case "combat.fire.r19.c2": s.CombatDroneExplosionDamagePct += 20 * rank; break;
                case "combat.fire.r21.c2": s.CombatDroneCountBonus += 1 * rank; break;
                case "combat.fire.r22.c2": s.CombatDroneDamagePct += 8 * rank; break;
                case "combat.fire.r23.c2": s.CombatDroneDurabilityPct += 10 * rank; break;
                case "combat.fire.r24.c2": s.CombatDroneAttackSpeedPct += 8 * rank; break;

                // ----- Survival common -----
                case "combat.survival.r01.common": s.CommonMaxHpPct += 5 * rank; break;
                case "combat.survival.r02.common": s.CommonShieldCapacityPct += 6 * rank; break;
                case "combat.survival.r03.common": s.CommonShieldRechargePct += 6 * rank; break;
                case "combat.survival.r04.common": s.CommonDamageReductionPct += 2 * rank; break;

                // ----- Survival bulwark (shield) -----
                case "combat.survival.r06.c0": s.ShieldTreeCapacityPct += 8 * rank; break;
                case "combat.survival.r07.c0": s.ShieldRadiusPct += 6 * rank; break;
                case "combat.survival.r08.c0": s.ShieldTreeAbsorptionPct += 2 * rank; break;
                case "combat.survival.r09.c0": s.ShieldRechargeDelayReductionPct += 8 * rank; break;
                case "combat.survival.r11.c0": s.ShieldBurstDamagePct += 10 * rank; break;
                case "combat.survival.r12.c0": s.ShieldReflectPct += 5 * rank; break;
                case "combat.survival.r13.c0":
                    s.ShieldTreeCapacityPct += 10 * rank;
                    s.ShieldTreeRechargePct -= 10 * rank;
                    break;
                case "combat.survival.r14.c0":
                    if (rank > 0) s.ShieldBreakRechargeSeconds = 2;
                    break;
                case "combat.survival.r16.c0": s.ShieldTreeCapacityPct += 10 * rank; break;
                case "combat.survival.r17.c0": s.ShieldTreeAbsorptionPct += 2 * rank; break;
                case "combat.survival.r18.c0": s.ShieldBreakExplosionPct += 10 * rank; break;
                case "combat.survival.r19.c0": s.ShieldTreeRechargePct += 8 * rank; break;
                case "combat.survival.r21.c0": s.ShieldTreeCapacityPct += 10 * rank; break;
                case "combat.survival.r22.c0": s.ShieldTreeAbsorptionPct += 2 * rank; break;
                case "combat.survival.r23.c0": s.ShieldReflectPct += 5 * rank; break;
                case "combat.survival.r24.c0": s.ShieldTreeRechargePct += 8 * rank; break;

                // ----- Survival ironwall (armor) -----
                case "combat.survival.r06.c1": s.ArmorTreeHpPct += 8 * rank; break;
                case "combat.survival.r07.c1": s.ArmorTreeDamageReductionPct += 2 * rank; break;
                case "combat.survival.r08.c1": s.OutOfCombatRegenPctPerSecond += 1 * rank; break;
                case "combat.survival.r09.c1": s.LowHealthDamageReductionPct += 3 * rank; break;
                case "combat.survival.r11.c1": s.ArmorTreeDamageReductionPct += 2 * rank; break;
                case "combat.survival.r12.c1": s.HpRegenerationPct += 10 * rank; break;
                case "combat.survival.r13.c1":
                    if (rank > s.DeathImmunityTier) s.DeathImmunityTier = rank;
                    break;
                case "combat.survival.r14.c1": s.MeleeReflectPct += 10 * rank; break;
                case "combat.survival.r16.c1": s.ArmorTreeHpPct += 10 * rank; break;
                case "combat.survival.r17.c1": s.ArmorTreeDamageReductionPct += 2 * rank; break;
                case "combat.survival.r18.c1": s.HpRegenerationPct += 15 * rank; break;
                case "combat.survival.r19.c1": s.MeleeReflectPct += 15 * rank; break;
                case "combat.survival.r21.c1": s.ArmorTreeHpPct += 10 * rank; break;
                case "combat.survival.r22.c1": s.ArmorTreeDamageReductionPct += 2 * rank; break;
                case "combat.survival.r23.c1": s.HpRegenerationPct += 15 * rank; break;
                case "combat.survival.r24.c1": s.MeleeReflectPct += 15 * rank; break;

                // ----- Survival drone (construction) -----
                case "combat.survival.r06.c2": s.ConstructionDroneBonus += 1 * rank; break;
                case "combat.survival.r07.c2": s.ConstructionSpeedPct += 8 * rank; break;
                case "combat.survival.r08.c2": s.AutoPickupRadiusMeters += 3f * rank; break;
                case "combat.survival.r09.c2": s.RepairSpeedPct += 10 * rank; break;
                case "combat.survival.r11.c2": s.ConstructionDroneBonus += 1 * rank; break;
                case "combat.survival.r12.c2": s.AutoPickupRadiusMeters += 5f * rank; break;
                case "combat.survival.r13.c2": s.ConstructionSpeedPct += 10 * rank; break;
                case "combat.survival.r14.c2": s.RepairSpeedPct += 10 * rank; break;
                case "combat.survival.r16.c2": s.ConstructionDroneBonus += 2 * rank; break;
                case "combat.survival.r17.c2": s.AutoPickupRadiusMeters += 8f * rank; break;
                case "combat.survival.r18.c2": s.ConstructionSpeedPct += 12 * rank; break;
                case "combat.survival.r19.c2": s.RepairSpeedPct += 12 * rank; break;
                case "combat.survival.r21.c2": s.ConstructionDroneBonus += 2 * rank; break;
                case "combat.survival.r22.c2": s.AutoPickupRadiusMeters += 8f * rank; break;
                case "combat.survival.r23.c2": s.ConstructionSpeedPct += 12 * rank; break;
                case "combat.survival.r24.c2": s.RepairSpeedPct += 12 * rank; break;

                // ----- Mobility common -----
                case "combat.mobility.r01.common": s.CommonWalkSpeedPct += 4 * rank; break;
                case "combat.mobility.r02.common": s.CommonFlightSpeedPct += 4 * rank; break;
                case "combat.mobility.r03.common": s.CommonWarpSpeedPct += 3 * rank; break;
                case "combat.mobility.r04.common": s.CommonMoveEnergyReductionPct += 5 * rank; break;

                // ----- Mobility sprint (ground) -----
                case "combat.mobility.r06.c0": s.SprintWalkSpeedPct += 5 * rank; break;
                case "combat.mobility.r07.c0": s.AccelerationTurnPct += 8 * rank; break;
                case "combat.mobility.r08.c0": s.FlightSpeedPct += 6 * rank; break;
                case "combat.mobility.r09.c0": s.FlightEnergyReductionPct += 6 * rank; break;
                case "combat.mobility.r11.c0": s.SprintWalkSpeedPct += 5 * rank; break;
                case "combat.mobility.r12.c0": s.DashCooldownReductionPct += 10 * rank; break;
                case "combat.mobility.r13.c0": s.DashDistancePct += 10 * rank; break;
                case "combat.mobility.r14.c0": s.HighSpeedDamageReductionPct += 3 * rank; break;
                case "combat.mobility.r16.c0": s.SprintWalkSpeedPct += 6 * rank; break;
                case "combat.mobility.r17.c0": s.DashCooldownReductionPct += 10 * rank; break;
                case "combat.mobility.r18.c0": s.DashImpactDamagePct += 20 * rank; break;
                case "combat.mobility.r19.c0": s.DashInvincibilitySeconds += 0.1 * rank; break;
                case "combat.mobility.r21.c0": s.SprintWalkSpeedPct += 6 * rank; break;
                case "combat.mobility.r22.c0": s.DashCooldownReductionPct += 10 * rank; break;
                case "combat.mobility.r23.c0": s.DashImpactDamagePct += 20 * rank; break;
                case "combat.mobility.r24.c0": s.DashInvincibilitySeconds += 0.1 * rank; break;

                // ----- Mobility warp -----
                case "combat.mobility.r06.c1": s.WarpSpeedPct += 5 * rank; break;
                case "combat.mobility.r07.c1": s.WarpKeepingEnergyReductionPct += 6 * rank; break;
                case "combat.mobility.r08.c1": s.SailSpeedPct += 6 * rank; break;
                case "combat.mobility.r09.c1": s.WarpStartEnergyReductionPct += 8 * rank; break;
                case "combat.mobility.r11.c1": s.WarpSpeedPct += 6 * rank; break;
                case "combat.mobility.r12.c1": s.WarpCooldownReductionPct += 8 * rank; break;
                case "combat.mobility.r13.c1": s.SailSpeedPct += 8 * rank; break;
                case "combat.mobility.r14.c1": s.WarpDamageReductionPct += 5 * rank; break;
                case "combat.mobility.r16.c1": s.WarpSpeedPct += 6 * rank; break;
                case "combat.mobility.r17.c1": s.WarpCooldownReductionPct += 8 * rank; break;
                case "combat.mobility.r18.c1": s.SailSpeedPct += 8 * rank; break;
                case "combat.mobility.r19.c1": s.WarpJumpRangePct += 10 * rank; break;
                case "combat.mobility.r21.c1": s.WarpSpeedPct += 6 * rank; break;
                case "combat.mobility.r22.c1": s.WarpCooldownReductionPct += 8 * rank; break;
                case "combat.mobility.r23.c1": s.WarpKeepingEnergyReductionPct += 8 * rank; break;
                case "combat.mobility.r24.c1": s.WarpJumpRangePct += 10 * rank; break;

                // ----- Mobility reactor (energy) -----
                case "combat.mobility.r06.c2": s.EnergyCapacityPct += 8 * rank; break;
                case "combat.mobility.r07.c2": s.FuelHeatValuePct += 5 * rank; break;
                case "combat.mobility.r08.c2": s.KillEnergyRestorePct += 1 * rank; break;
                case "combat.mobility.r09.c2": s.LowEnergyRecoveryPct += 10 * rank; break;
                case "combat.mobility.r11.c2": s.EnergyCapacityPct += 10 * rank; break;
                case "combat.mobility.r12.c2": s.FuelHeatValuePct += 6 * rank; break;
                case "combat.mobility.r13.c2": s.ReactorShieldRechargePct += 8 * rank; break;
                case "combat.mobility.r14.c2": s.ReactorWeaponEnergyReductionPct += 6 * rank; break;
                case "combat.mobility.r16.c2": s.EnergyCapacityPct += 10 * rank; break;
                case "combat.mobility.r17.c2": s.EnergyRechargePct += 10 * rank; break;
                case "combat.mobility.r18.c2": s.FuelHeatValuePct += 6 * rank; break;
                case "combat.mobility.r19.c2": s.ReactorShieldRechargePct += 8 * rank; break;
                case "combat.mobility.r21.c2": s.EnergyCapacityPct += 10 * rank; break;
                case "combat.mobility.r22.c2": s.EnergyRechargePct += 10 * rank; break;
                case "combat.mobility.r23.c2": s.FuelHeatValuePct += 6 * rank; break;
                case "combat.mobility.r24.c2": s.ReactorShieldRechargePct += 8 * rank; break;
            }
        }

        private static void FinalizeSheet(CombatStatSheet s, GearVariant main, GearVariant shield, GearVariant armor, GearVariant thruster, List<GearVariant> secondaries, bool barrageFlood)
        {
            int secondaryCount = secondaries.Count;

            // ---- Gear MK primary performance (1.0 when the slot is empty; wrong types were filtered upstream) ----
            double mainDamageFactor = MkFactor(MainCannonDamageMkTable, main);
            double mainRangeFactor = MkFactor(MainCannonRangeMkTable, main);
            double shieldCapacityFactor = MkFactor(ShieldCapacityMkTable, shield);
            double armorHpFactor = MkFactor(ArmorHpMkTable, armor);
            double thrusterWalkFactor = MkFactor(ThrusterWalkMkTable, thruster);
            double thrusterWarpFactor = MkFactor(ThrusterWarpMkTable, thruster);
            int gearShieldAbsorption = shield != null ? (int)Math.Round(MkFactor(ShieldAbsorptionMkPctTable, shield)) : 0;
            int gearArmorDr = armor != null ? (int)Math.Round(MkFactor(ArmorDamageReductionMkPctTable, armor)) : 0;
            s.ShieldAbsorptionGearPct = gearShieldAbsorption;
            s.ArmorGearDamageReductionPct = gearArmorDr;

            double secondaryDpsSum = 0.0;
            double secondaryRangeMax = 0.0;
            for (int i = 0; i < secondaries.Count; i++)
            {
                GearVariant v = secondaries[i];
                secondaryDpsSum += MkFactor(SecondaryDpsMkTable, v);
                double rangeFactor = MkFactor(SecondaryRangeMkTable, v);
                if (rangeFactor > secondaryRangeMax) secondaryRangeMax = rangeFactor;
            }

            // ---- Main cannon ----
            s.MainCannonDamageMultiplier = mainDamageFactor * (1.0 + (s.CommonWeaponDamagePct + s.MainCannonDamagePct) / 100.0);
            s.MainCannonRangeMultiplier = mainRangeFactor * (1.0 + (s.CommonWeaponRangePct + s.MainCannonRangePct) / 100.0);
            int intervalReduction = ClampPct(s.MainCannonIntervalReductionPct, 0, 100);
            double fireRateDenominator = Math.Max(0.01, 1.0 + s.CommonWeaponFireRatePct / 100.0);
            s.MainCannonIntervalMultiplier = Math.Max(0.05, (1.0 - intervalReduction / 100.0) / fireRateDenominator);
            int mainEnergyReduction = ClampPct(s.CommonWeaponEnergyReductionPct + s.ReactorWeaponEnergyReductionPct, 0, EnergyCostReductionCapPct);
            int secondaryEnergyReduction = ClampPct(s.CommonWeaponEnergyReductionPct + s.ReactorWeaponEnergyReductionPct + s.SecondaryEnergyReductionPct, 0, EnergyCostReductionCapPct);
            s.MainCannonEnergyCostReductionPct = mainEnergyReduction;
            s.SecondaryEnergyCostReductionPct = secondaryEnergyReduction;
            s.WeaponEnergyReductionPct = Math.Max(mainEnergyReduction, secondaryEnergyReduction);
            s.MainCannonEnergyCostMultiplier = Math.Max(0.0, 1.0 - mainEnergyReduction / 100.0);
            s.MainCannonEnergyCapacityMultiplier = 1.0 + s.MainCannonEnergyCapacityPct / 100.0;
            s.MainCannonCritChancePct = ClampPct(s.MainCannonCritChanceBonusPct, 0, CritChanceCapPct);
            s.SecondaryCritChancePct = ClampPct(s.SecondaryCritChanceBonusPct, 0, CritChanceCapPct);

            // ---- Secondary (aggregated N-secondaries profile; neutral when none) ----
            if (secondaryCount > 0)
            {
                s.SecondaryDamageMultiplier = secondaryDpsSum * (1.0 + (s.CommonWeaponDamagePct + s.SecondaryDamagePct) / 100.0);
                double barrageBonusPct = barrageFlood ? 15.0 * Math.Min(4, secondaryCount) : 0.0;
                s.SecondaryFireRateMultiplier = 1.0 + (s.CommonWeaponFireRatePct + s.SecondaryFireRatePct + barrageBonusPct) / 100.0;
                s.SecondaryRangeMultiplier = secondaryRangeMax * (1.0 + (s.CommonWeaponRangePct + s.SecondaryRangePct) / 100.0);
                s.SecondaryEnergyCostMultiplier = secondaryCount * Math.Max(0.0, 1.0 - secondaryEnergyReduction / 100.0);
            }

            // ---- HP / shield / armor ----
            s.MaxHpPct = s.CommonMaxHpPct + s.ArmorTreeHpPct;
            s.MaxHpMultiplier = armorHpFactor * (1.0 + s.MaxHpPct / 100.0);
            s.ShieldCapacityPct = s.CommonShieldCapacityPct + s.ShieldTreeCapacityPct;
            s.ShieldCapacityMultiplier = shieldCapacityFactor * (1.0 + s.ShieldCapacityPct / 100.0);
            s.ShieldAbsorptionPct = ClampPct(gearShieldAbsorption + s.ShieldTreeAbsorptionPct + s.CommonShieldAbsorptionPct, 0, ShieldAbsorptionCapPct);
            s.ShieldRadiusMultiplier = 1.0 + s.ShieldRadiusPct / 100.0;
            s.ShieldRechargePct = s.CommonShieldRechargePct + s.ShieldTreeRechargePct + s.ReactorShieldRechargePct;
            s.ShieldRechargeMultiplier = Math.Max(0.01, 1.0 + s.ShieldRechargePct / 100.0);
            s.DamageReductionPct = ClampPct(gearArmorDr + s.ArmorTreeDamageReductionPct + s.CommonDamageReductionPct, 0, DamageReductionCapPct);

            // ---- Movement ----
            s.WalkSpeedMultiplier = thrusterWalkFactor * (1.0 + (s.CommonWalkSpeedPct + s.SprintWalkSpeedPct) / 100.0);
            s.FlightSpeedMultiplier = thrusterWalkFactor * (1.0 + (s.CommonFlightSpeedPct + s.FlightSpeedPct + s.SailSpeedPct) / 100.0);
            s.WarpSpeedMultiplier = thrusterWarpFactor * (1.0 + (s.CommonWarpSpeedPct + s.WarpSpeedPct) / 100.0);
            int moveReduction = ClampPct(s.CommonMoveEnergyReductionPct + s.FlightEnergyReductionPct, 0, EnergyCostReductionCapPct);
            int warpKeepingReduction = ClampPct(s.CommonMoveEnergyReductionPct + s.WarpKeepingEnergyReductionPct, 0, EnergyCostReductionCapPct);
            int warpStartReduction = ClampPct(s.CommonMoveEnergyReductionPct + s.WarpStartEnergyReductionPct, 0, EnergyCostReductionCapPct);
            s.MoveEnergyCostReductionPct = moveReduction;
            s.WarpKeepingEnergyCostReductionPct = warpKeepingReduction;
            s.WarpStartEnergyCostReductionPct = warpStartReduction;
            s.MoveEnergyCostMultiplier = Math.Max(0.0, 1.0 - moveReduction / 100.0);
            s.WarpKeepingEnergyCostMultiplier = Math.Max(0.0, 1.0 - warpKeepingReduction / 100.0);
            s.WarpStartEnergyCostMultiplier = Math.Max(0.0, 1.0 - warpStartReduction / 100.0);
            s.MoveEnergyReductionPct = Math.Max(moveReduction, Math.Max(warpKeepingReduction, warpStartReduction));

            // ---- Core energy (reactor branch) ----
            s.CoreEnergyCapacityMultiplier = 1.0 + s.EnergyCapacityPct / 100.0;
            s.EnergyRechargeMultiplier = 1.0 + s.EnergyRechargePct / 100.0;
        }

        private static double MkFactor(IReadOnlyList<double> table, GearVariant variant)
        {
            if (variant == null) return 1.0;
            int index = variant.Mark - 1;
            if (index < 0) index = 0;
            if (index >= table.Count) index = table.Count - 1;
            return table[index];
        }

        private static int ClampPct(int value, int min, int max)
        {
            if (value < min) return min;
            return value > max ? max : value;
        }
    }
}
