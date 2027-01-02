using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AtelierIcarus.Core
{
    /// <summary>
    /// v2 combat key flag set. Exactly the 30 canonical combat key NodeIds (no displacement keys);
    /// R04 dawn, R08 star-I, R12 star-II (spec lock) and R15 crown ultimates, 10 per tree.
    /// Only canonical key ids are admitted; ordinary, infinite and unknown ids are ignored.
    /// </summary>
    public sealed class CombatKeyFlags
    {
        private static readonly string[] CanonicalKeyNodeIds =
        {
            // fire
            "CK-fire-4-0", "CK-fire-8-0", "CK-fire-8-1", "CK-fire-8-2", "CK-fire-12-0", "CK-fire-12-1",
            "CK-fire-12-2", "CK-fire-15-0", "CK-fire-15-1", "CK-fire-15-2",
            // survival
            "CK-survival-4-0", "CK-survival-8-0", "CK-survival-8-1", "CK-survival-8-2", "CK-survival-12-0",
            "CK-survival-12-1", "CK-survival-12-2", "CK-survival-15-0", "CK-survival-15-1", "CK-survival-15-2",
            // mobility
            "CK-mobility-4-0", "CK-mobility-8-0", "CK-mobility-8-1", "CK-mobility-8-2", "CK-mobility-12-0",
            "CK-mobility-12-1", "CK-mobility-12-2", "CK-mobility-15-0", "CK-mobility-15-1", "CK-mobility-15-2",
        };

        private readonly HashSet<string> unlocked = new HashSet<string>(StringComparer.Ordinal);

        internal CombatKeyFlags(IEnumerable<string> unlockedNodeIds)
        {
            if (unlockedNodeIds == null) return;
            foreach (string id in unlockedNodeIds)
            {
                if (string.IsNullOrEmpty(id)) continue;
                for (int i = 0; i < CanonicalKeyNodeIds.Length; i++)
                    if (string.Equals(CanonicalKeyNodeIds[i], id, StringComparison.Ordinal)) { unlocked.Add(id); break; }
            }
        }

        /// <summary>Canonical ordered list of the 30 v2 combat key NodeIds.</summary>
        public static IReadOnlyList<string> CanonicalNodeIds { get { return CanonicalKeyNodeIds; } }

        /// <summary>An empty flag set (all 30 flags false).</summary>
        public static CombatKeyFlags Empty { get { return new CombatKeyFlags(null); } }

        /// <summary>True only when the supplied id is an unlocked canonical combat key NodeId.</summary>
        public bool IsUnlocked(string nodeId) { return !string.IsNullOrEmpty(nodeId) && unlocked.Contains(nodeId); }

        // ---- Fire ----
        public bool HasExtremeRf { get { return unlocked.Contains("CK-fire-4-0"); } }
        public bool HasPrismRefraction { get { return unlocked.Contains("CK-fire-8-0"); } }
        public bool HasTwinLinkedSalvo { get { return unlocked.Contains("CK-fire-8-1"); } }
        public bool HasCarrierFormation { get { return unlocked.Contains("CK-fire-8-2"); } }
        public bool HasMeltdownPierce { get { return unlocked.Contains("CK-fire-12-0"); } }
        public bool HasSymphonyChain { get { return unlocked.Contains("CK-fire-12-1"); } }
        public bool HasSwarmQueen { get { return unlocked.Contains("CK-fire-12-2"); } }
        public bool HasCoronaVerdict { get { return unlocked.Contains("CK-fire-15-0"); } }
        /// <summary>Barrage Flood (CK-fire-15-1): opens equipment slots 1..4 to secondaries; per equipped
        /// secondary the aggregator adds +20% secondary fire rate, +1 muzzle count and -12% secondary energy cost.</summary>
        public bool HasBarrageFlood { get { return unlocked.Contains("CK-fire-15-1"); } }
        public bool HasSwarmCalamity { get { return unlocked.Contains("CK-fire-15-2"); } }

        // ---- Survival ----
        public bool HasEmergencyPhaseShield { get { return unlocked.Contains("CK-survival-4-0"); } }
        public bool HasShieldPrism { get { return unlocked.Contains("CK-survival-8-0"); } }
        public bool HasActiveNanoBody { get { return unlocked.Contains("CK-survival-8-1"); } }
        public bool HasGravityRecycleField { get { return unlocked.Contains("CK-survival-8-2"); } }
        public bool HasNovaOverloadShield { get { return unlocked.Contains("CK-survival-12-0"); } }
        public bool HasTitanReactiveArmor { get { return unlocked.Contains("CK-survival-12-1"); } }
        public bool HasMyriadMachines { get { return unlocked.Contains("CK-survival-12-2"); } }
        public bool HasEternalVault { get { return unlocked.Contains("CK-survival-15-0"); } }
        public bool HasUnyieldingWarGod { get { return unlocked.Contains("CK-survival-15-1"); } }
        public bool HasDeusExMachina { get { return unlocked.Contains("CK-survival-15-2"); } }

        // ---- Mobility ----
        public bool HasVectorOverclock { get { return unlocked.Contains("CK-mobility-4-0"); } }
        public bool HasMomentumGyro { get { return unlocked.Contains("CK-mobility-8-0"); } }
        public bool HasCurvatureSlipstream { get { return unlocked.Contains("CK-mobility-8-1"); } }
        public bool HasSupercriticalChamber { get { return unlocked.Contains("CK-mobility-8-2"); } }
        public bool HasSkyRanger { get { return unlocked.Contains("CK-mobility-12-0"); } }
        public bool HasOrbitalDrop { get { return unlocked.Contains("CK-mobility-12-1"); } }
        public bool HasMassEnergyCircuit { get { return unlocked.Contains("CK-mobility-12-2"); } }
        public bool HasSupersonicStorm { get { return unlocked.Contains("CK-mobility-15-0"); } }
        public bool HasStarNavigator { get { return unlocked.Contains("CK-mobility-15-1"); } }
        public bool HasDysonQuantumCore { get { return unlocked.Contains("CK-mobility-15-2"); } }
    }

    /// <summary>
    /// Immutable-by-contract view of the aggregated v2 combat sheet. Multipliers are 1.0 when neutral, flat additions
    /// are 0, percentages are 0 when neutral, flags are false and counts are 0. Required "final" values are clamped.
    /// </summary>
    public sealed class CombatStatSheet
    {
        internal CombatStatSheet(CombatKeyFlags keyFlags) { KeyFlags = keyFlags ?? CombatKeyFlags.Empty; }

        // ---------------- Contract: flags, counts, gear presence ----------------
        public CombatKeyFlags KeyFlags { get; private set; }
        public int EquippedCount { get; internal set; }
        public int SecondaryCount { get; internal set; }
        public bool HasMainCannonGear { get; internal set; }
        public bool HasSecondaryGear { get; internal set; }
        public bool HasShieldGear { get; internal set; }
        public bool HasArmorGear { get; internal set; }
        public bool HasThrusterGear { get; internal set; }

        // ---------------- Shield / energy ----------------
        public long FlatCoreEnergyCap { get; internal set; }
        public double CoreEnergyCapacityMultiplier { get; internal set; } = 1.0;
        public long FlatReactorPowerGen { get; internal set; }
        public double ReactorPowerGenMultiplier { get; internal set; } = 1.0;
        public long FlatShieldCapacity { get; internal set; }
        public double ShieldCapacityMultiplier { get; internal set; } = 1.0;
        public float FlatShieldRadius { get; internal set; }
        public double ShieldRadiusMultiplier { get; internal set; } = 1.0;
        public bool ShieldUnlocked { get; internal set; }
        public bool ShieldBurstUnlocked { get; internal set; }
        public int ShieldAbsorptionPct { get; internal set; }
        public double ShieldRechargeMultiplier { get; internal set; } = 1.0;
        public int ShieldBreakDelayReductionPct { get; internal set; }
        public int ShieldReflectPct { get; internal set; }
        public int ShieldPrismBonusRatioPct { get; internal set; }

        // ---------------- Survival / HP ----------------
        public long FlatMaxHp { get; internal set; }
        public double MaxHpMultiplier { get; internal set; } = 1.0;
        public int GlobalHpEnhancementPct { get; internal set; }
        public int DamageReductionPct { get; internal set; }
        public int LowHealthDamageReductionPct { get; internal set; }
        public int OutOfCombatRegenPctPerSec { get; internal set; }
        public int OutOfCombatDelayReductionPct { get; internal set; }
        public double KillHpLeechPct { get; internal set; }
        public int ThornsAoePct { get; internal set; }

        // ---------------- Main cannon ----------------
        public float FlatLocalLaserRange { get; internal set; }
        public float FlatSpaceLaserRange { get; internal set; }
        public double MainCannonDamageMultiplier { get; internal set; } = 1.0;
        public double MainCannonRangeMultiplier { get; internal set; } = 1.0;
        public double MainCannonIntervalMultiplier { get; internal set; } = 1.0;
        public double MainCannonEnergyCostMultiplier { get; internal set; } = 1.0;
        public double MainCannonEnergyCapacityMultiplier { get; internal set; } = 1.0;
        public int MainCannonCritChancePct { get; internal set; }
        public int MainCannonShieldDamagePct { get; internal set; }
        public int MeltdownBonusPctPerStack { get; internal set; }
        public int MeltdownExtraMaxStacks { get; internal set; }
        public int BossDamagePct { get; internal set; }

        // ---------------- Secondary ----------------
        public double SecondaryDamageMultiplier { get; internal set; } = 1.0;
        public double SecondaryFireRateMultiplier { get; internal set; } = 1.0;
        public double SecondaryRangeMultiplier { get; internal set; } = 1.0;
        public double SecondaryEnergyCostMultiplier { get; internal set; } = 1.0;
        public int SecondaryMuzzleCountBonus { get; internal set; }
        public int SecondaryArmorPenetrationPct { get; internal set; }
        public int SecondaryExplosionAreaPct { get; internal set; }
        public int SecondaryCritChancePct { get; internal set; }
        public int SecondaryCritDamageBonusPct { get; internal set; }
        public int SymphonyExtraMaxStacks { get; internal set; }
        public int SymphonyExecuteHpBonusPct { get; internal set; }

        // ---------------- Global weapon ----------------
        public int GlobalWeaponDamageBonusPct { get; internal set; }

        // ---------------- Fleet / combat drones ----------------
        public int CombatFleetCountBonus { get; internal set; }
        public int CombatDroneDamagePct { get; internal set; }
        public int CombatDroneRofPct { get; internal set; }
        public int CombatDroneDurabilityPct { get; internal set; }
        public int CombatDroneSpeedPct { get; internal set; }
        public int CombatDroneReplenishPct { get; internal set; }
        public int CombatDroneEnergyReductionPct { get; internal set; }
        public int SwarmQueenBonusDmgPerFleetPct { get; internal set; }
        public int SwarmQueenInterceptBonusPct { get; internal set; }
        public int SwarmExplosionRadiusPct { get; internal set; }
        public int SwarmExplosionDamagePct { get; internal set; }

        // ---------------- Mobility ----------------
        public float FlatWalkSpeed { get; internal set; }
        public double WalkSpeedMultiplier { get; internal set; } = 1.0;
        public int AccelTurnPct { get; internal set; }
        public double FlightSpeedMultiplier { get; internal set; } = 1.0;
        public double SailSpeedMultiplier { get; internal set; } = 1.0;
        public double WarpSpeedMultiplier { get; internal set; } = 1.0;
        public float FlatSailSpeed { get; internal set; }
        public float FlatWarpSpeed { get; internal set; }
        public double MoveEnergyCostMultiplier { get; internal set; } = 1.0;
        public double WarpKeepingEnergyCostMultiplier { get; internal set; } = 1.0;
        public double WarpStartEnergyCostMultiplier { get; internal set; } = 1.0;
        public int HighSpeedDamageReductionPct { get; internal set; }
        public int MoveFireRatePct { get; internal set; }
        public int MoveRangePct { get; internal set; }
        public int MoveCritDamageBonusPct { get; internal set; }
        public int HoverEnergyReductionPct { get; internal set; }
        public int CoreNaturalRegenPct { get; internal set; }
        public double KillEnergyRestorePct { get; internal set; }
        public int LowEnergyRecoveryPct { get; internal set; }
        public int FuelHeatValuePct { get; internal set; }
        public int SlipstreamBonusRegenPctPerSec { get; internal set; }
        public float OrbitalDropBonusRadius { get; internal set; }
        public int OrbitalDropBonusDamagePct { get; internal set; }
        public int OrbitalDropBonusDurationSec { get; internal set; }
        public int OrbitalDropBonusDamageMultPct { get; internal set; }
        public float StormBonusRadius { get; internal set; }
        public int StormSpeedDamageBonusPct { get; internal set; }
        public int OverclockBonusDurationSec { get; internal set; }
        public int OverclockCdReductionPct { get; internal set; }
        public int ResonanceAmpPct { get; internal set; }
        public int DysonReceiveBonusPct { get; internal set; }
        public int DysonReversePowerBonusRadius { get; internal set; }
        public int MassEnergyBonusPctPer10Mj { get; internal set; }
        public int WeaponShieldEnergyReductionPct { get; internal set; }

        // ---------------- Construction drones ----------------
        public int ConstructionDroneBonus { get; internal set; }
        public int ConstructionDroneSpeedBonus { get; internal set; }
        public int ConstructionDroneMovementBonus { get; internal set; }
        public int AutoReconstructSpeedPct { get; internal set; }
        public int RepairSpeedPct { get; internal set; }
        public int RepairEnergyReductionPct { get; internal set; }
        public float AutoPickupRadiusMeters { get; internal set; }
        public int AuraTurretDamagePct { get; internal set; }
        public int AuraBuildingRegenPct { get; internal set; }
        public int AuraFactorySpeedPct { get; internal set; }
        public int AuraTurretAmmoSavePct { get; internal set; }
        public int AuraLootDoublePct { get; internal set; }
        public int DroneLaserDamagePct { get; internal set; }
        public int DroneLaserRangeBonus { get; internal set; }
        public int ShieldFullWeaponDamagePct { get; internal set; }

        // ---------------- Key-related numeric passthrough ----------------
        public int NovaBonusRadius { get; internal set; }
        public int NovaBonusDamagePct { get; internal set; }
        public int WarIntentExtraStacks { get; internal set; }
        public int WarIntentExtraDurationSec { get; internal set; }

        // ---------------- Key flag passthrough ----------------
        public bool HasBarrageFlood { get { return KeyFlags.HasBarrageFlood; } }

        /// <summary>Concise Chinese summary of the key final values and counts. Safe on a neutral sheet.</summary>
        public string ToSummaryZh()
        {
            var sb = new StringBuilder(320);
            sb.Append("主炮[").Append(HasMainCannonGear ? "已装备" : "无").Append("] 伤害×").Append(F2(MainCannonDamageMultiplier))
              .Append(" 射程×").Append(F2(MainCannonRangeMultiplier)).Append(" 间隔×").Append(F2(MainCannonIntervalMultiplier))
              .Append(" 能耗×").Append(F2(MainCannonEnergyCostMultiplier)).Append(" 暴击").Append(MainCannonCritChancePct).Append('%');
            sb.Append(" | 副炮").Append(SecondaryCount).Append("门 伤害×").Append(F2(SecondaryDamageMultiplier))
              .Append(" 射速×").Append(F2(SecondaryFireRateMultiplier)).Append(" 射程×").Append(F2(SecondaryRangeMultiplier))
              .Append(" 能耗×").Append(F2(SecondaryEnergyCostMultiplier)).Append(" 暴击").Append(SecondaryCritChancePct).Append('%');
            sb.Append(" | 护盾[").Append(HasShieldGear ? "已装备" : "无").Append("] 容量×").Append(F2(ShieldCapacityMultiplier))
              .Append(" 吸收").Append(ShieldAbsorptionPct).Append("% 充能×").Append(F2(ShieldRechargeMultiplier));
            sb.Append(" | 装甲[").Append(HasArmorGear ? "已装备" : "无").Append("] HP×").Append(F2(MaxHpMultiplier))
              .Append(" 减伤").Append(DamageReductionPct).Append('%');
            sb.Append(" | 推进[").Append(HasThrusterGear ? "已装备" : "无").Append("] 步行×").Append(F2(WalkSpeedMultiplier))
              .Append(" 飞行×").Append(F2(FlightSpeedMultiplier)).Append(" 曲速×").Append(F2(WarpSpeedMultiplier));
            sb.Append(" | 装备").Append(EquippedCount).Append("/5 建设无人机+").Append(ConstructionDroneBonus)
              .Append(" 全武伤+").Append(GlobalWeaponDamageBonusPct).Append('%')
              .Append(" 拾取+").Append(AutoPickupRadiusMeters.ToString("0.#", CultureInfo.InvariantCulture)).Append('m');
            return sb.ToString();
        }

        private static string F2(double value) { return value.ToString("0.00", CultureInfo.InvariantCulture); }
    }

    /// <summary>
    /// Pure aggregation of the five-slot equipment loadout, already-computed combat ordinary/infinite effective ranks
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
        public const int ConstructionDroneMaxCap = 128;

        // ---- v2 gear MK tables (index = Mark - 1) ----
        public static readonly IReadOnlyList<double> MainCannonDamageMkTable = new[] { 1.40, 2.20, 3.50 };
        public static readonly IReadOnlyList<double> SecondaryDpsMkTable = new[] { 1.50, 2.50, 4.00 };
        public static readonly IReadOnlyList<double> SecondaryRangeMkTable = new[] { 1.10, 1.25, 1.45 };
        public static readonly IReadOnlyList<long> ShieldFlatCapMkTable = new[] { 400_000_000L, 2_000_000_000L, 6_000_000_000L };
        public static readonly IReadOnlyList<float> ShieldFlatRadiusMkTable = new[] { 8f, 14f, 20f };
        public static readonly IReadOnlyList<double> ShieldAbsorptionMkPctTable = new[] { 60.0, 70.0, 80.0 };
        public static readonly IReadOnlyList<double> ArmorHpMkTable = new[] { 1.00, 1.30, 1.70 };
        public static readonly IReadOnlyList<double> ArmorDamageReductionMkPctTable = new[] { 5.0, 10.0, 15.0 };
        public static readonly IReadOnlyList<double> ThrusterFlatCoreMkTable = new[] { 300_000_000.0, 1_200_000_000.0, 3_000_000_000.0 };
        public static readonly IReadOnlyList<double> ThrusterFlatReactorMkTable = new[] { 600_000.0, 1_600_000.0, 3_200_000.0 };
        public static readonly IReadOnlyList<float> ThrusterFlatWalkMkTable = new[] { 3f, 6f, 10f };
        public static readonly IReadOnlyList<double> ThrusterWarpMkTable = new[] { 1.15, 1.35, 1.65 };

        /// <summary>All 81 canonical combat normal NodeIds (27 per tree: r01..r03.common + r05,06,07,09,10,11,13,14 c0..c2).</summary>
        public static IReadOnlyList<string> CanonicalCombatNormalNodeIds { get { return CanonicalNormalIds; } }
        /// <summary>The 7 canonical combat infinite NodeIds.</summary>
        public static IReadOnlyList<string> CanonicalCombatInfiniteNodeIds { get { return CanonicalInfiniteIds; } }
        /// <summary>The 30 canonical combat key NodeIds.</summary>
        public static IReadOnlyList<string> CanonicalCombatKeyNodeIds { get { return CombatKeyFlags.CanonicalNodeIds; } }

        private static readonly string[] CanonicalNormalIds = BuildCanonicalNormalNodeIds();
        private static readonly string[] CanonicalInfiniteIds =
        {
            "combat.fire.inf.c0", "combat.fire.inf.c2",
            "combat.survival.inf.c0", "combat.survival.inf.c2",
            "combat.mobility.inf.c0", "combat.mobility.inf.c1", "combat.mobility.inf.c2",
        };

        private static string[] BuildCanonicalNormalNodeIds()
        {
            var list = new List<string>(81);
            string[] trees = { "fire", "survival", "mobility" };
            int[] branchRows = { 5, 6, 7, 9, 10, 11, 13, 14 };
            foreach (string tree in trees)
            {
                for (int row = 1; row <= 3; row++)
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
        /// Aggregate the 5-slot loadout (index 0..4 is the real equipment slot), supplied combat effective ranks
        /// (both normal and infinite nodes, keyed by canonical NodeId) and unlocked combat key NodeIds.
        /// Null/missing inputs produce a neutral sheet. Wrong-slot placement is ignored (not thrown).
        /// Gear node bonuses are NOT applied here because the supplied effective ranks already include them.
        /// </summary>
        public static CombatStatSheet Aggregate(
            IReadOnlyList<GearVariant> slotVariants,
            IReadOnlyDictionary<string, int> combatNormalEffectiveRanks,
            IReadOnlyCollection<string> unlockedCombatKeyNodeIds)
        {
            var flags = new CombatKeyFlags(unlockedCombatKeyNodeIds);
            var sheet = new CombatStatSheet(flags);
            var raw = new Raw();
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
                    ApplyNormalNode(raw, id, rank);
                }
                for (int i = 0; i < CanonicalInfiniteIds.Length; i++)
                {
                    string id = CanonicalInfiniteIds[i];
                    int rank;
                    if (!combatNormalEffectiveRanks.TryGetValue(id, out rank) || rank <= 0) continue;
                    ApplyInfiniteNode(raw, id, rank);
                }
            }

            FinalizeSheet(sheet, raw, main, shield, armor, thruster, secondaries, barrageFlood);
            return sheet;
        }

        /// <summary>Raw accumulation state; never exposed. Defaults to all-zero/neutral.</summary>
        private sealed class Raw
        {
            // fire
            public int GlobalWeaponDamagePct;
            public int WeaponEnergyReductionPct;
            public int WeaponFireRatePct;
            public int WeaponRangePct;
            public int MainCannonDamagePct;
            public float FlatLocalLaserRange;
            public float FlatSpaceLaserRange;
            public int MainCannonEnergyCapacityPct;
            public int MainCannonCritChancePct;
            public int MainCannonIntervalReductionPct;
            public int MainCannonShieldDamagePct;
            public int MeltdownBonusPctPerStack;
            public int MeltdownExtraMaxStacks;
            public int BossDamagePct;
            public int SecondaryFireRatePct;
            public int SecondaryRangePct;
            public int SecondaryDamagePct;
            public int SecondaryArmorPenetrationPct;
            public int SecondaryEnergyReductionPct;
            public int SecondaryExplosionAreaPct;
            public int SymphonyExtraMaxStacks;
            public int SymphonyExecuteHpBonusPct;
            public int SecondaryCritChancePct;
            public int SecondaryCritDamageBonusPct;
            public int CombatDroneDamagePct;
            public int CombatDroneRofPct;
            public int CombatDroneDurabilityPct;
            public int CombatDroneSpeedPct;
            public int CombatDroneReplenishPct;
            public int CombatDroneEnergyReductionPct;
            public int CombatFleetCountBonus;
            public int SwarmQueenBonusDmgPerFleetPct;
            public int SwarmQueenInterceptBonusPct;
            public int SwarmExplosionRadiusPct;
            public int SwarmExplosionDamagePct;

            // survival
            public long FlatMaxHp;
            public int GlobalHpEnhancementPct;
            public long FlatShieldCapacity;
            public int ShieldCapacityPct;
            public int ShieldRechargePct;
            public bool ShieldUnlocked;
            public int DamageReductionPct;
            public float AutoPickupRadiusMeters;
            public float FlatShieldRadius;
            public int ShieldAbsorptionPct;
            public int ShieldBreakDelayReductionPct;
            public int ShieldPrismBonusRatioPct;
            public int ShieldReflectPct;
            public int NovaBonusRadius;
            public int NovaBonusDamagePct;
            public int ShieldFullWeaponDamagePct;
            public int MaxHpPct;
            public int OutOfCombatRegenPctPerSec;
            public int OutOfCombatDelayReductionPct;
            public int LowHealthDamageReductionPct;
            public double KillHpLeechPct;
            public int ThornsAoePct;
            public int WarIntentExtraStacks;
            public int WarIntentExtraDurationSec;
            public int RepairSpeedPct;
            public int RepairEnergyReductionPct;
            public int AuraTurretDamagePct;
            public int AuraBuildingRegenPct;
            public int AutoReconstructSpeedPct;
            public int AuraFactorySpeedPct;
            public int DroneLaserDamagePct;
            public int DroneLaserRangeBonus;
            public int AuraTurretAmmoSavePct;
            public int AuraLootDoublePct;

            // mobility
            public float FlatWalkSpeed;
            public int FlightSpeedPct;
            public int SailSpeedPct;
            public int ConstructionDroneBonus;
            public int ConstructionDroneSpeedBonus;
            public int ConstructionDroneMovementBonus;
            public long FlatCoreEnergyCap;
            public long FlatReactorPowerGen;
            public int MoveEnergyReductionPct;
            public int WalkSpeedPct;
            public int AccelTurnPct;
            public int WarpSpeedPct;
            public int CoreEnergyCapacityPct;
            public int HoverEnergyReductionPct;
            public int WarpKeepingEnergyReductionPct;
            public int ReactorPowerGenPct;
            public int MoveFireRatePct;
            public int WarpStartEnergyReductionPct;
            public int FuelHeatValuePct;
            public int HighSpeedDamageReductionPct;
            public double KillEnergyRestorePct;
            public int MoveRangePct;
            public int MoveCritDamageBonusPct;
            public int SlipstreamBonusRegenPctPerSec;
            public int LowEnergyRecoveryPct;
            public int CoreNaturalRegenPct;
            public float OrbitalDropBonusRadius;
            public int OrbitalDropBonusDamagePct;
            public int WeaponShieldEnergyReductionPct;
            public int StormBonusRadius;
            public int StormSpeedDamageBonusPct;
            public int OrbitalDropBonusDurationSec;
            public int OrbitalDropBonusDamageMultPct;
            public int MassEnergyBonusPctPer10Mj;
            public int OverclockBonusDurationSec;
            public int OverclockCdReductionPct;
            public int ResonanceAmpPct;
            public int DysonReceiveBonusPct;
            public int DysonReversePowerBonusRadius;
            public float FlatSailSpeed;
            public float FlatWarpSpeed;
        }

        private static void ApplyNormalNode(Raw s, string nodeId, int rank)
        {
            switch (nodeId)
            {
                // ----- Fire common -----
                case "combat.fire.r01.common": s.GlobalWeaponDamagePct += 10 * rank; break;
                case "combat.fire.r02.common": s.WeaponEnergyReductionPct += 10 * rank; break;
                case "combat.fire.r03.common": s.WeaponFireRatePct += 8 * rank; s.WeaponRangePct += 10 * rank; break;

                // ----- Fire lance (main cannon) -----
                case "combat.fire.r05.c0": s.MainCannonDamagePct += 18 * rank; break;
                case "combat.fire.r06.c0": s.FlatLocalLaserRange += 2.5f * rank; s.FlatSpaceLaserRange += 120f * rank; break;
                case "combat.fire.r07.c0": s.MainCannonEnergyCapacityPct += 30 * rank; break;
                case "combat.fire.r09.c0": s.MainCannonCritChancePct += 8 * rank; break;
                case "combat.fire.r10.c0": s.MainCannonIntervalReductionPct += 10 * rank; break;
                case "combat.fire.r11.c0": s.MainCannonShieldDamagePct += 20 * rank; break;
                case "combat.fire.r13.c0": s.MeltdownBonusPctPerStack += 4 * rank; s.MeltdownExtraMaxStacks += 3 * rank; break;
                case "combat.fire.r14.c0": s.BossDamagePct += 25 * rank; break;

                // ----- Fire barrage (secondary) -----
                case "combat.fire.r05.c1": s.SecondaryFireRatePct += 15 * rank; break;
                case "combat.fire.r06.c1": s.SecondaryRangePct += 15 * rank; break;
                case "combat.fire.r07.c1": s.SecondaryDamagePct += 15 * rank; break;
                case "combat.fire.r09.c1": s.SecondaryArmorPenetrationPct += 15 * rank; break;
                case "combat.fire.r10.c1": s.SecondaryEnergyReductionPct += 12 * rank; break;
                case "combat.fire.r11.c1": s.SecondaryExplosionAreaPct += 18 * rank; break;
                case "combat.fire.r13.c1": s.SymphonyExtraMaxStacks += 3 * rank; s.SymphonyExecuteHpBonusPct += 5 * rank; break;
                case "combat.fire.r14.c1": s.SecondaryCritChancePct += 8 * rank; s.SecondaryCritDamageBonusPct += 25 * rank; break;

                // ----- Fire swarm (combat drones / fleet) -----
                case "combat.fire.r05.c2": s.CombatDroneDamagePct += 18 * rank; break;
                case "combat.fire.r06.c2": s.CombatDroneRofPct += 18 * rank; break;
                case "combat.fire.r07.c2": s.CombatDroneDurabilityPct += 22 * rank; break;
                case "combat.fire.r09.c2": s.CombatDroneSpeedPct += 20 * rank; break;
                case "combat.fire.r10.c2": s.CombatDroneReplenishPct += 25 * rank; s.CombatDroneEnergyReductionPct += 12 * rank; break;
                case "combat.fire.r11.c2": s.CombatFleetCountBonus += 1 * rank; break;
                case "combat.fire.r13.c2": s.SwarmQueenBonusDmgPerFleetPct += 3 * rank; s.SwarmQueenInterceptBonusPct += 8 * rank; break;
                case "combat.fire.r14.c2": s.SwarmExplosionRadiusPct += 25 * rank; s.SwarmExplosionDamagePct += 80 * rank; break;

                // ----- Survival common -----
                case "combat.survival.r01.common": s.FlatMaxHp += 35_000L * rank; s.GlobalHpEnhancementPct += 6 * rank; break;
                case "combat.survival.r02.common":
                    s.FlatShieldCapacity += 250_000_000L * rank; s.ShieldCapacityPct += 15 * rank;
                    s.ShieldRechargePct += 15 * rank; s.ShieldUnlocked = true;
                    break;
                case "combat.survival.r03.common": s.DamageReductionPct += 4 * rank; s.AutoPickupRadiusMeters += 8f * rank; break;

                // ----- Survival bulwark (shield) -----
                case "combat.survival.r05.c0": s.ShieldCapacityPct += 30 * rank; break;
                case "combat.survival.r06.c0": s.FlatShieldRadius += 3f * rank; break;
                case "combat.survival.r07.c0": s.ShieldAbsorptionPct += 5 * rank; break;
                case "combat.survival.r09.c0": s.ShieldRechargePct += 25 * rank; s.ShieldBreakDelayReductionPct += 25 * rank; break;
                case "combat.survival.r10.c0": s.ShieldPrismBonusRatioPct += 8 * rank; break;
                case "combat.survival.r11.c0": s.ShieldReflectPct += 20 * rank; break;
                case "combat.survival.r13.c0": s.NovaBonusRadius += 5 * rank; s.NovaBonusDamagePct += 6 * rank; break;
                case "combat.survival.r14.c0": s.ShieldFullWeaponDamagePct += 12 * rank; break;

                // ----- Survival ironwall (armor) -----
                case "combat.survival.r05.c1": s.MaxHpPct += 25 * rank; break;
                case "combat.survival.r06.c1": s.DamageReductionPct += 6 * rank; break;
                case "combat.survival.r07.c1": s.OutOfCombatRegenPctPerSec += 2 * rank; s.OutOfCombatDelayReductionPct += 20 * rank; break;
                case "combat.survival.r09.c1": s.LowHealthDamageReductionPct += 8 * rank; break;
                case "combat.survival.r10.c1": s.KillHpLeechPct += 1.5 * rank; break;
                case "combat.survival.r11.c1": s.ThornsAoePct += 40 * rank; break;
                case "combat.survival.r13.c1": s.WarIntentExtraStacks += 3 * rank; s.WarIntentExtraDurationSec += 2 * rank; break;
                case "combat.survival.r14.c1": s.GlobalHpEnhancementPct += 10 * rank; s.MaxHpPct += 20 * rank; break;

                // ----- Survival drone (construction) -----
                case "combat.survival.r05.c2": s.RepairSpeedPct += 40 * rank; s.RepairEnergyReductionPct += 15 * rank; break;
                case "combat.survival.r06.c2": s.AutoPickupRadiusMeters += 15f * rank; break;
                case "combat.survival.r07.c2": s.AuraTurretDamagePct += 15 * rank; break;
                case "combat.survival.r09.c2": s.AuraBuildingRegenPct += 35 * rank; break;
                case "combat.survival.r10.c2": s.AutoReconstructSpeedPct += 50 * rank; break;
                case "combat.survival.r11.c2": s.AuraFactorySpeedPct += 10 * rank; break;
                case "combat.survival.r13.c2": s.DroneLaserDamagePct += 30 * rank; s.DroneLaserRangeBonus += 8 * rank; break;
                case "combat.survival.r14.c2": s.AuraTurretAmmoSavePct += 10 * rank; s.AuraLootDoublePct += 8 * rank; break;

                // ----- Mobility common -----
                case "combat.mobility.r01.common": s.FlatWalkSpeed += 2f * rank; s.FlightSpeedPct += 18 * rank; s.SailSpeedPct += 18 * rank; break;
                case "combat.mobility.r02.common":
                    s.ConstructionDroneBonus += 4 * rank; s.ConstructionDroneSpeedBonus += 6 * rank;
                    s.ConstructionDroneMovementBonus += 1 * rank;
                    break;
                case "combat.mobility.r03.common":
                    s.FlatCoreEnergyCap += 400_000_000L * rank; s.FlatReactorPowerGen += 400_000L * rank;
                    s.MoveEnergyReductionPct += 12 * rank;
                    break;

                // ----- Mobility sprint -----
                case "combat.mobility.r05.c0": s.WalkSpeedPct += 18 * rank; s.AccelTurnPct += 30 * rank; break;
                case "combat.mobility.r06.c0": s.SailSpeedPct += 22 * rank; s.HoverEnergyReductionPct += 15 * rank; break;
                case "combat.mobility.r07.c0": s.MoveFireRatePct += 8 * rank; break;
                case "combat.mobility.r09.c0": s.HighSpeedDamageReductionPct += 6 * rank; break;
                case "combat.mobility.r10.c0": s.MoveRangePct += 12 * rank; s.MoveCritDamageBonusPct += 25 * rank; break;
                case "combat.mobility.r11.c0": s.HoverEnergyReductionPct += 18 * rank; s.CoreNaturalRegenPct += 25 * rank; break;
                case "combat.mobility.r13.c0": s.StormBonusRadius += 6 * rank; s.StormSpeedDamageBonusPct += 30 * rank; break;
                case "combat.mobility.r14.c0": s.OverclockBonusDurationSec += 3 * rank; s.OverclockCdReductionPct += 12 * rank; break;

                // ----- Mobility warp -----
                case "combat.mobility.r05.c1": s.WarpSpeedPct += 25 * rank; break;
                case "combat.mobility.r06.c1": s.WarpKeepingEnergyReductionPct += 18 * rank; break;
                case "combat.mobility.r07.c1": s.WarpStartEnergyReductionPct += 20 * rank; s.AccelTurnPct += 30 * rank; break;
                case "combat.mobility.r09.c1": s.SailSpeedPct += 25 * rank; break;
                case "combat.mobility.r10.c1": s.SlipstreamBonusRegenPctPerSec += 5 * rank; break;
                case "combat.mobility.r11.c1": s.OrbitalDropBonusRadius += 12f * rank; s.OrbitalDropBonusDamagePct += 40 * rank; break;
                case "combat.mobility.r13.c1": s.OrbitalDropBonusDurationSec += 15 * rank; s.OrbitalDropBonusDamageMultPct += 20 * rank; break;
                case "combat.mobility.r14.c1": s.ResonanceAmpPct += 25 * rank; break;

                // ----- Mobility reactor -----
                case "combat.mobility.r05.c2": s.CoreEnergyCapacityPct += 35 * rank; break;
                case "combat.mobility.r06.c2": s.ReactorPowerGenPct += 35 * rank; break;
                case "combat.mobility.r07.c2": s.FuelHeatValuePct += 20 * rank; break;
                case "combat.mobility.r09.c2": s.KillEnergyRestorePct += 2.5 * rank; break;
                case "combat.mobility.r10.c2": s.LowEnergyRecoveryPct += 45 * rank; break;
                case "combat.mobility.r11.c2": s.WeaponShieldEnergyReductionPct += 12 * rank; break;
                case "combat.mobility.r13.c2": s.MassEnergyBonusPctPer10Mj += 10 * rank; break;
                case "combat.mobility.r14.c2": s.DysonReceiveBonusPct += 50 * rank; s.DysonReversePowerBonusRadius += 25 * rank; break;
            }
        }

        private static void ApplyInfiniteNode(Raw s, string nodeId, int rank)
        {
            switch (nodeId)
            {
                case "combat.fire.inf.c0": s.GlobalWeaponDamagePct += 20 * rank; break;
                case "combat.fire.inf.c2": s.CombatDroneDamagePct += 25 * rank; s.CombatDroneDurabilityPct += 15 * rank; break;
                case "combat.survival.inf.c0": s.FlatShieldCapacity += 800_000_000L * rank; s.ShieldRechargePct += 15 * rank; break;
                case "combat.survival.inf.c2": s.FlatMaxHp += 30_000L * rank; s.GlobalHpEnhancementPct += 5 * rank; break;
                case "combat.mobility.inf.c0": s.FlatCoreEnergyCap += 2_500_000_000L * rank; s.FlatReactorPowerGen += 1_000_000L * rank; break;
                case "combat.mobility.inf.c1": s.FlatSailSpeed += 250f * rank; s.FlatWarpSpeed += 10_000f * rank; break;
                case "combat.mobility.inf.c2":
                    s.ConstructionDroneBonus += 3 * rank;
                    s.ConstructionDroneSpeedBonus += 5 * rank;
                    s.ConstructionDroneMovementBonus += rank / 4;
                    break;
            }
        }

        private static void FinalizeSheet(
            CombatStatSheet s, Raw raw,
            GearVariant main, GearVariant shield, GearVariant armor, GearVariant thruster,
            List<GearVariant> secondaries, bool barrageFlood)
        {
            int secondaryCount = secondaries.Count;

            // ---- Gear MK primary performance (1.0 when the slot is empty; wrong types were filtered upstream) ----
            double mainDamageFactor = MkFactor(MainCannonDamageMkTable, main);
            long shieldFlatCap = shield != null ? ShieldFlatCapMkTable[MkIndex(shield)] : 0L;
            float shieldFlatRadius = shield != null ? ShieldFlatRadiusMkTable[MkIndex(shield)] : 0f;
            double armorHpFactor = MkFactor(ArmorHpMkTable, armor);
            double thrusterWarpFactor = MkFactor(ThrusterWarpMkTable, thruster);
            double thrusterFlatCore = thruster != null ? ThrusterFlatCoreMkTable[MkIndex(thruster)] : 0.0;
            double thrusterFlatReactor = thruster != null ? ThrusterFlatReactorMkTable[MkIndex(thruster)] : 0.0;
            float thrusterFlatWalk = thruster != null ? ThrusterFlatWalkMkTable[MkIndex(thruster)] : 0f;
            int gearShieldAbsorption = shield != null ? (int)Math.Round(MkFactor(ShieldAbsorptionMkPctTable, shield)) : 0;
            int gearArmorDr = armor != null ? (int)Math.Round(MkFactor(ArmorDamageReductionMkPctTable, armor)) : 0;

            double secondaryDpsSum = 0.0;
            double secondaryRangeMax = 1.0;
            for (int i = 0; i < secondaries.Count; i++)
            {
                GearVariant v = secondaries[i];
                secondaryDpsSum += MkFactor(SecondaryDpsMkTable, v);
                double rangeFactor = MkFactor(SecondaryRangeMkTable, v);
                if (rangeFactor > secondaryRangeMax) secondaryRangeMax = rangeFactor;
            }

            // ---- Barrage Flood (CK-fire-15-1): per equipped secondary +20% rof, +1 muzzle, -12% energy ----
            int barrageRofPct = barrageFlood ? 20 * secondaryCount : 0;
            int barrageMuzzle = barrageFlood ? secondaryCount : 0;
            int barrageEnergyPct = barrageFlood ? 12 * secondaryCount : 0;

            // ---- Main cannon ----
            s.MainCannonDamageMultiplier = mainDamageFactor * (1.0 + (raw.GlobalWeaponDamagePct + raw.MainCannonDamagePct) / 100.0);
            s.MainCannonRangeMultiplier = 1.0 + raw.WeaponRangePct / 100.0;
            int intervalReduction = ClampPct(raw.MainCannonIntervalReductionPct, 0, 100);
            double fireRateDenominator = Math.Max(0.01, 1.0 + raw.WeaponFireRatePct / 100.0);
            s.MainCannonIntervalMultiplier = Math.Max(0.05, (1.0 - intervalReduction / 100.0) / fireRateDenominator);
            int mainEnergyReduction = ClampPct(raw.WeaponEnergyReductionPct + raw.WeaponShieldEnergyReductionPct, 0, EnergyCostReductionCapPct);
            int secondaryEnergyReduction = ClampPct(raw.WeaponEnergyReductionPct + raw.SecondaryEnergyReductionPct + raw.WeaponShieldEnergyReductionPct + barrageEnergyPct, 0, EnergyCostReductionCapPct);
            s.MainCannonEnergyCostMultiplier = Math.Max(0.0, 1.0 - mainEnergyReduction / 100.0);
            s.MainCannonEnergyCapacityMultiplier = 1.0 + raw.MainCannonEnergyCapacityPct / 100.0;
            s.MainCannonCritChancePct = ClampPct(raw.MainCannonCritChancePct, 0, CritChanceCapPct);
            s.SecondaryCritChancePct = ClampPct(raw.SecondaryCritChancePct, 0, CritChanceCapPct);

            // ---- Secondary (aggregated N-secondaries profile; neutral when none) ----
            if (secondaryCount > 0)
            {
                s.SecondaryDamageMultiplier = secondaryDpsSum * (1.0 + (raw.GlobalWeaponDamagePct + raw.SecondaryDamagePct) / 100.0);
                s.SecondaryFireRateMultiplier = 1.0 + (raw.WeaponFireRatePct + raw.SecondaryFireRatePct + barrageRofPct) / 100.0;
                s.SecondaryRangeMultiplier = secondaryRangeMax * (1.0 + (raw.WeaponRangePct + raw.SecondaryRangePct) / 100.0);
                s.SecondaryEnergyCostMultiplier = secondaryCount * Math.Max(0.0, 1.0 - secondaryEnergyReduction / 100.0);
            }
            s.SecondaryMuzzleCountBonus = barrageMuzzle;

            // ---- Main-cannon / secondary talent passthrough (flat + pct) ----
            s.FlatLocalLaserRange = raw.FlatLocalLaserRange;
            s.FlatSpaceLaserRange = raw.FlatSpaceLaserRange;
            s.MainCannonShieldDamagePct = raw.MainCannonShieldDamagePct;
            s.MeltdownBonusPctPerStack = raw.MeltdownBonusPctPerStack;
            s.MeltdownExtraMaxStacks = raw.MeltdownExtraMaxStacks;
            s.BossDamagePct = raw.BossDamagePct;
            s.SecondaryArmorPenetrationPct = raw.SecondaryArmorPenetrationPct;
            s.SecondaryExplosionAreaPct = raw.SecondaryExplosionAreaPct;
            s.SecondaryCritDamageBonusPct = raw.SecondaryCritDamageBonusPct;
            s.SymphonyExtraMaxStacks = raw.SymphonyExtraMaxStacks;
            s.SymphonyExecuteHpBonusPct = raw.SymphonyExecuteHpBonusPct;

            // ---- HP / shield / armor ----
            s.FlatMaxHp = raw.FlatMaxHp;
            s.GlobalHpEnhancementPct = raw.GlobalHpEnhancementPct;
            s.MaxHpMultiplier = armorHpFactor * (1.0 + raw.MaxHpPct / 100.0);
            s.FlatShieldCapacity = raw.FlatShieldCapacity + shieldFlatCap;
            s.ShieldCapacityMultiplier = 1.0 + raw.ShieldCapacityPct / 100.0;
            s.FlatShieldRadius = raw.FlatShieldRadius + shieldFlatRadius;
            s.ShieldRadiusMultiplier = 1.0;
            s.ShieldUnlocked = raw.ShieldUnlocked || shield != null;
            s.ShieldAbsorptionPct = ClampPct(gearShieldAbsorption + raw.ShieldAbsorptionPct, 0, ShieldAbsorptionCapPct);
            s.ShieldRechargeMultiplier = Math.Max(0.01, 1.0 + raw.ShieldRechargePct / 100.0);
            s.ShieldBreakDelayReductionPct = raw.ShieldBreakDelayReductionPct;
            s.ShieldReflectPct = raw.ShieldReflectPct;
            s.ShieldPrismBonusRatioPct = raw.ShieldPrismBonusRatioPct;
            s.DamageReductionPct = ClampPct(gearArmorDr + raw.DamageReductionPct, 0, DamageReductionCapPct);
            s.LowHealthDamageReductionPct = raw.LowHealthDamageReductionPct;
            s.OutOfCombatRegenPctPerSec = raw.OutOfCombatRegenPctPerSec;
            s.OutOfCombatDelayReductionPct = raw.OutOfCombatDelayReductionPct;
            s.KillHpLeechPct = raw.KillHpLeechPct;
            s.ThornsAoePct = raw.ThornsAoePct;
            s.NovaBonusRadius = raw.NovaBonusRadius;
            s.NovaBonusDamagePct = raw.NovaBonusDamagePct;
            s.WarIntentExtraStacks = raw.WarIntentExtraStacks;
            s.WarIntentExtraDurationSec = raw.WarIntentExtraDurationSec;
            s.ShieldFullWeaponDamagePct = raw.ShieldFullWeaponDamagePct;

            // ---- Movement ----
            s.FlatWalkSpeed = raw.FlatWalkSpeed + thrusterFlatWalk;
            s.WalkSpeedMultiplier = 1.0 + raw.WalkSpeedPct / 100.0;
            s.AccelTurnPct = raw.AccelTurnPct;
            s.FlightSpeedMultiplier = 1.0 + raw.FlightSpeedPct / 100.0;
            s.SailSpeedMultiplier = 1.0 + raw.SailSpeedPct / 100.0;
            s.WarpSpeedMultiplier = thrusterWarpFactor * (1.0 + raw.WarpSpeedPct / 100.0);
            s.FlatSailSpeed = raw.FlatSailSpeed;
            s.FlatWarpSpeed = raw.FlatWarpSpeed;
            int moveReduction = ClampPct(raw.MoveEnergyReductionPct + raw.HoverEnergyReductionPct, 0, EnergyCostReductionCapPct);
            int warpKeepingReduction = ClampPct(raw.MoveEnergyReductionPct + raw.WarpKeepingEnergyReductionPct, 0, EnergyCostReductionCapPct);
            int warpStartReduction = ClampPct(raw.MoveEnergyReductionPct + raw.WarpStartEnergyReductionPct, 0, EnergyCostReductionCapPct);
            s.MoveEnergyCostMultiplier = Math.Max(0.0, 1.0 - moveReduction / 100.0);
            s.WarpKeepingEnergyCostMultiplier = Math.Max(0.0, 1.0 - warpKeepingReduction / 100.0);
            s.WarpStartEnergyCostMultiplier = Math.Max(0.0, 1.0 - warpStartReduction / 100.0);
            s.HighSpeedDamageReductionPct = raw.HighSpeedDamageReductionPct;
            s.MoveFireRatePct = raw.MoveFireRatePct;
            s.MoveRangePct = raw.MoveRangePct;
            s.MoveCritDamageBonusPct = raw.MoveCritDamageBonusPct;
            s.HoverEnergyReductionPct = raw.HoverEnergyReductionPct;
            s.CoreNaturalRegenPct = raw.CoreNaturalRegenPct;
            s.KillEnergyRestorePct = raw.KillEnergyRestorePct;
            s.LowEnergyRecoveryPct = raw.LowEnergyRecoveryPct;
            s.FuelHeatValuePct = raw.FuelHeatValuePct;
            s.SlipstreamBonusRegenPctPerSec = raw.SlipstreamBonusRegenPctPerSec;
            s.OrbitalDropBonusRadius = raw.OrbitalDropBonusRadius;
            s.OrbitalDropBonusDamagePct = raw.OrbitalDropBonusDamagePct;
            s.OrbitalDropBonusDurationSec = raw.OrbitalDropBonusDurationSec;
            s.OrbitalDropBonusDamageMultPct = raw.OrbitalDropBonusDamageMultPct;
            s.StormBonusRadius = raw.StormBonusRadius;
            s.StormSpeedDamageBonusPct = raw.StormSpeedDamageBonusPct;
            s.OverclockBonusDurationSec = raw.OverclockBonusDurationSec;
            s.OverclockCdReductionPct = raw.OverclockCdReductionPct;
            s.ResonanceAmpPct = raw.ResonanceAmpPct;
            s.DysonReceiveBonusPct = raw.DysonReceiveBonusPct;
            s.DysonReversePowerBonusRadius = raw.DysonReversePowerBonusRadius;
            s.MassEnergyBonusPctPer10Mj = raw.MassEnergyBonusPctPer10Mj;
            s.WeaponShieldEnergyReductionPct = raw.WeaponShieldEnergyReductionPct;

            // ---- Core energy (reactor branch) ----
            s.FlatCoreEnergyCap = raw.FlatCoreEnergyCap + (long)thrusterFlatCore;
            s.CoreEnergyCapacityMultiplier = 1.0 + raw.CoreEnergyCapacityPct / 100.0;
            s.FlatReactorPowerGen = raw.FlatReactorPowerGen + (long)thrusterFlatReactor;
            s.ReactorPowerGenMultiplier = 1.0 + raw.ReactorPowerGenPct / 100.0;

            // ---- Fleet / combat drones ----
            s.GlobalWeaponDamageBonusPct = raw.GlobalWeaponDamagePct;
            s.CombatFleetCountBonus = raw.CombatFleetCountBonus;
            s.CombatDroneDamagePct = raw.CombatDroneDamagePct;
            s.CombatDroneRofPct = raw.CombatDroneRofPct;
            s.CombatDroneDurabilityPct = raw.CombatDroneDurabilityPct;
            s.CombatDroneSpeedPct = raw.CombatDroneSpeedPct;
            s.CombatDroneReplenishPct = raw.CombatDroneReplenishPct;
            s.CombatDroneEnergyReductionPct = raw.CombatDroneEnergyReductionPct;
            s.SwarmQueenBonusDmgPerFleetPct = raw.SwarmQueenBonusDmgPerFleetPct;
            s.SwarmQueenInterceptBonusPct = raw.SwarmQueenInterceptBonusPct;
            s.SwarmExplosionRadiusPct = raw.SwarmExplosionRadiusPct;
            s.SwarmExplosionDamagePct = raw.SwarmExplosionDamagePct;

            // ---- Construction drones ----
            s.ConstructionDroneBonus = raw.ConstructionDroneBonus;
            s.ConstructionDroneSpeedBonus = raw.ConstructionDroneSpeedBonus;
            s.ConstructionDroneMovementBonus = raw.ConstructionDroneMovementBonus;
            s.AutoReconstructSpeedPct = raw.AutoReconstructSpeedPct;
            s.RepairSpeedPct = raw.RepairSpeedPct;
            s.RepairEnergyReductionPct = raw.RepairEnergyReductionPct;
            s.AutoPickupRadiusMeters = raw.AutoPickupRadiusMeters;
            s.AuraTurretDamagePct = raw.AuraTurretDamagePct;
            s.AuraBuildingRegenPct = raw.AuraBuildingRegenPct;
            s.AuraFactorySpeedPct = raw.AuraFactorySpeedPct;
            s.AuraTurretAmmoSavePct = raw.AuraTurretAmmoSavePct;
            s.AuraLootDoublePct = raw.AuraLootDoublePct;
            s.DroneLaserDamagePct = raw.DroneLaserDamagePct;
            s.DroneLaserRangeBonus = raw.DroneLaserRangeBonus;
        }

        private static double MkFactor(IReadOnlyList<double> table, GearVariant variant)
        {
            if (variant == null) return 1.0;
            int index = variant.Mark - 1;
            if (index < 0) index = 0;
            if (index >= table.Count) index = table.Count - 1;
            return table[index];
        }

        private static int MkIndex(GearVariant variant)
        {
            if (variant == null) return 0;
            int index = variant.Mark - 1;
            if (index < 0) index = 0;
            return index;
        }

        private static int ClampPct(int value, int min, int max)
        {
            if (value < min) return min;
            return value > max ? max : value;
        }
    }
}
