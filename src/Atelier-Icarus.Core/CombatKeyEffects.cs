using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>
    /// Mutable runtime bookkeeping for the 30 v2 combat key nodes. All timestamps are native game ticks (60 ticks = 1s).
    /// The class is pure data so it can be unit-tested and snapshotted without Unity.
    /// </summary>
    public sealed class CombatKeyRuntimeState
    {
        public long CurrentTick;
        public long LastHitTick;

        public long OverloadUntilTick;
        public long OverloadReadyTick;
        public long OverclockUntilTick;
        public long OverclockReadyTick;
        public long CoronaVerdictReadyTick;
        public int CoronaHitCounter;
        public long ImmortalDomeReadyTick;
        public long ImmortalDomeActiveUntilTick;
        public long EmergencyShieldReadyTick;
        /// <summary>Extra field (beyond the v2 contract list): transient immunity window for 应急相位盾 (1.5s).</summary>
        public long ImmuneUntilTick;
        public long UndyingFuryUntilTick;
        public long UndyingFuryReadyTick;
        public long OrbitalDropUntilTick;

        public long MeltdownTargetId;
        public int MeltdownStacks;
        public int SymphonyFireStacks;
        public int WarIntentStacks;
        public long WarIntentExpireTick;
        public long ShieldAbsorbedAccumulator;
        public long NextNovaReadyTick;
        public int StarResonanceTier;

        public double LiveSpeedMetersPerSec;
        /// <summary>Current HP fraction, 0..1 (default 1.0 when no mecha data is available).</summary>
        public double CurrentHpRatio = 1.0;
        /// <summary>Current core-energy fraction, 0..1 (default 1.0 when no mecha data is available).</summary>
        public double CurrentCoreEnergyRatio = 1.0;
        public double CurrentCoreEnergy;
        public double DysonPowerWatts;
        public int IdleConstructionDrones;
        public int ActiveFleetCount;
        public double OverArmorHp;
        public long RecentShieldAbsorbDamage;

        /// <summary>Restores every tick timer, counter and ratio to a clean, non-buffed state.</summary>
        public void Reset()
        {
            CurrentTick = 0L;
            LastHitTick = 0L;
            OverloadUntilTick = 0L;
            OverloadReadyTick = 0L;
            OverclockUntilTick = 0L;
            OverclockReadyTick = 0L;
            CoronaVerdictReadyTick = 0L;
            CoronaHitCounter = 0;
            ImmortalDomeReadyTick = 0L;
            ImmortalDomeActiveUntilTick = 0L;
            EmergencyShieldReadyTick = 0L;
            ImmuneUntilTick = 0L;
            UndyingFuryUntilTick = 0L;
            UndyingFuryReadyTick = 0L;
            OrbitalDropUntilTick = 0L;
            MeltdownTargetId = 0L;
            MeltdownStacks = 0;
            SymphonyFireStacks = 0;
            WarIntentStacks = 0;
            WarIntentExpireTick = 0L;
            ShieldAbsorbedAccumulator = 0L;
            NextNovaReadyTick = 0L;
            StarResonanceTier = 0;
            LiveSpeedMetersPerSec = 0.0;
            CurrentHpRatio = 1.0;
            CurrentCoreEnergyRatio = 1.0;
            CurrentCoreEnergy = 0.0;
            DysonPowerWatts = 0.0;
            IdleConstructionDrones = 0;
            ActiveFleetCount = 0;
            OverArmorHp = 0.0;
            RecentShieldAbsorbDamage = 0L;
        }
    }

    /// <summary>
    /// Key-node-only layer that sits on top of <see cref="CombatStatSheet"/>. The sheet owns gear, ordinary and
    /// infinite talent numbers; these properties only contain the 30 v2 key-node deltas and active-window state.
    /// </summary>
    public sealed class EffectiveCombatKeyBonuses
    {
        // ---- Fire ----
        public double FireRateMultiplier { get; internal set; } = 1.0;
        public int MainRefractTargets { get; internal set; } = 1;
        public int MainRefractDamagePct { get; internal set; }
        public int SecondaryMuzzleCountBonus { get; internal set; }
        public int SecondaryFreeMissileEvery { get; internal set; }
        public int FleetCountBonus { get; internal set; }
        public int FleetPortCountBonus { get; internal set; }
        public int FighterSearchRadiusPct { get; internal set; }
        public int MeltdownDamagePctPerStack { get; internal set; }
        public int MeltdownMaxStacks { get; internal set; }
        public int SymphonyFireRatePctPerStack { get; internal set; }
        public int SymphonyMaxStacks { get; internal set; }
        public int SymphonyExecuteHpPct { get; internal set; }
        public double SymphonyExecuteCritMultiplier { get; internal set; } = 1.0;
        public int SwarmQueenDmgPerFleetPct { get; internal set; }
        public int SwarmQueenDrPerFleetPct { get; internal set; }
        public int DroneInterceptChancePct { get; internal set; }
        public int CoronaVerdictHitsNeeded { get; internal set; }
        public double CoronaVerdictDamageMultiplier { get; internal set; } = 1.0;
        public int CoronaVerdictRadius { get; internal set; }
        public int CoronaVerdictBaseMultiplier { get; internal set; } = 1;
        public int CoronaVerdictBurnDurationSec { get; internal set; }
        public bool CoronaVerdictReady { get; internal set; }
        public double FleetMultiplier { get; internal set; } = 1.0;
        public int SwarmCalamityCopyChancePct { get; internal set; }
        public int SwarmCalamityMaxPhantoms { get; internal set; }
        public int SwarmCalamityKamikazeDamagePct { get; internal set; }

        // ---- Survival ----
        public int BonusShieldAbsorptionPct { get; internal set; }
        public int ShieldAbsorbToCoreEnergyPct { get; internal set; }
        public int ShieldPrismMaxDamageBonusPct { get; internal set; }
        public double OutOfCombatHpRegenPctPerSec { get; internal set; }
        public double KillHpLeechPct { get; internal set; }
        public double EliteHitHpLeechPct { get; internal set; }
        public int OverArmorMaxPct { get; internal set; }
        public float MinAutoPickupRadiusMeters { get; internal set; }
        public double RepairSpeedMultiplier { get; internal set; } = 1.0;
        public bool AutoRebuildEnabled { get; internal set; }
        public double ShieldCapacityMultiplier { get; internal set; } = 1.0;
        public int NovaAbsorbThresholdPct { get; internal set; }
        public int NovaRadius { get; internal set; }
        public int NovaDamageShieldPct { get; internal set; }
        public int NovaEverySec { get; internal set; }
        public double MaxHpMultiplier { get; internal set; } = 1.0;
        public bool KnockbackImmune { get; internal set; }
        public int BonusStaticDrPct { get; internal set; }
        public int ConditionalDrPct { get; internal set; }
        public int WarIntentDrPerStackPct { get; internal set; }
        public int WarIntentDmgPerStackPct { get; internal set; }
        public int WarIntentMaxStacks { get; internal set; }
        public int ThornsRadius { get; internal set; }
        public int ThornsMaxHpPct { get; internal set; }
        public int ThornsReducedDamagePct { get; internal set; }
        public int BonusConstructionDrones { get; internal set; }
        public int AuraTurretRofPct { get; internal set; }
        public double AuraBuildingRegenMultiplier { get; internal set; } = 1.0;
        public int AuraFactorySpeedPct { get; internal set; }
        public bool ShieldAbsorptionLocked95 { get; internal set; }
        public bool ZeroShieldRecoverCd { get; internal set; }
        public bool ManaShieldOverflowToCore { get; internal set; }
        public int ShieldDetonatePct { get; internal set; }
        public int HpToDamagePctPer100k { get; internal set; }
        public int IdleDroneLaserBeamsMin { get; internal set; }
        public int IdleDroneLaserBeamsMax { get; internal set; }
        public int IdleDroneLaserMaxIdle { get; internal set; }
        public int LootDoublePct { get; internal set; }
        public int AuraTurretAmmoSavePct { get; internal set; }

        // ---- Mobility / energy ----
        public double FlatWalkSpeedBonus { get; internal set; }
        public double SpaceThrustMultiplier { get; internal set; } = 1.0;
        public double OverclockSpeedMultiplier { get; internal set; } = 1.0;
        public int MomentumPerSpeedStep { get; internal set; }
        public int MomentumRofRangePctPerStep { get; internal set; }
        public int MomentumMaxPct { get; internal set; }
        public double WarpEnergyCostMultiplier { get; internal set; } = 1.0;
        public double SlipstreamRegenPctPerSec { get; internal set; }
        public long FlatCoreEnergyCapBonus { get; internal set; }
        public double CoreEnergyCapMultiplier { get; internal set; } = 1.0;
        public double ReactorPowerGenMultiplier { get; internal set; } = 1.0;
        public int FuelHeatValuePct { get; internal set; }
        public double WirelessChargeMultiplier { get; internal set; } = 1.0;
        public double WalkSpeedMultiplier { get; internal set; } = 1.0;
        public double FlightSpeedMultiplier { get; internal set; } = 1.0;
        public int KineticDrPct { get; internal set; }
        public int SpeedCritMaxPct { get; internal set; }
        public double SailSpeedMultiplier { get; internal set; } = 1.0;
        public double WarpSpeedMultiplier { get; internal set; } = 1.0;
        public int OrbitalDropDurationSec { get; internal set; }
        public double OrbitalDropDamageMultiplier { get; internal set; } = 1.0;
        public double OrbitalDropShieldMultiplier { get; internal set; } = 1.0;
        public double OrbitalDropDroneSpeedMultiplier { get; internal set; } = 1.0;
        public double ShieldChargeEnergyCostMultiplier { get; internal set; } = 1.0;
        public double MassEnergyExtractCorePct { get; internal set; }
        public int MassEnergyDamagePer10MjPct { get; internal set; }
        public int StormRadius { get; internal set; }
        public bool StormKillExtendsOverclock { get; internal set; }
        public double WarpKeepingEnergyCostMultiplier { get; internal set; } = 1.0;
        public int ResonanceNormalAllPct { get; internal set; }
        public int ResonanceDysonEnergyPct { get; internal set; }
        public int ResonanceBossAllPct { get; internal set; }
        public int ResonanceBossDrPct { get; internal set; }
        public bool DysonLinkEnabled { get; internal set; }
        public double DysonSkillCdSpeedMultiplier { get; internal set; } = 1.0;

        // ---- Derived helpers ----
        /// <summary>Sheet absorption plus the key absorption bonus, clamped to the 0..95 contract cap; locked to 95 by 不灭星穹.</summary>
        public int EffectiveShieldAbsorptionPct(CombatStatSheet sheet)
        {
            if (ShieldAbsorptionLocked95) return CombatStatAggregator.ShieldAbsorptionCapPct;
            int sheetPct = sheet == null ? 0 : sheet.ShieldAbsorptionPct;
            return ClampPct(sheetPct + BonusShieldAbsorptionPct, 0, CombatStatAggregator.ShieldAbsorptionCapPct);
        }

        /// <summary>
        /// Static DR (sheet static + key static) is capped at 60; an active conditional (war-intent / kinetic / boss
        /// resonance) is then added and the total is capped at 75.
        /// </summary>
        public int EffectiveDamageReductionPct(CombatStatSheet sheet)
        {
            int sheetPct = sheet == null ? 0 : sheet.DamageReductionPct;
            int staticPct = CombatStatAggregator.ClampDamageReductionPct(sheetPct + BonusStaticDrPct, false);
            if (ConditionalDrPct <= 0) return staticPct;
            return CombatStatAggregator.ClampDamageReductionPct(staticPct + ConditionalDrPct, true);
        }

        private static int ClampPct(int value, int min, int max)
        {
            if (value < min) return min;
            return value > max ? max : value;
        }
    }

    /// <summary>
    /// Pure v2 key-node engine. It never changes <see cref="CombatStatAggregator"/> output for key flags; the only
    /// numeric key exception (Barrage Flood) remains owned by the aggregator.
    /// </summary>
    public static class CombatKeyEffects
    {
        /// <summary>All 30 canonical v2 combat key ids handled by this engine.</summary>
        public static IReadOnlyList<string> AllMappedKeyNodeIds { get { return CombatKeyFlags.CanonicalNodeIds; } }

        private static bool Active(CombatKeyRuntimeState state, long untilTick) { return state != null && state.CurrentTick < untilTick; }

        /// <summary>Evaluates the key-only overlay for the supplied sheet and runtime state. Null inputs are neutral.</summary>
        public static EffectiveCombatKeyBonuses Evaluate(CombatStatSheet sheet, CombatKeyRuntimeState state)
        {
            var b = new EffectiveCombatKeyBonuses();
            if (sheet == null) return b;
            if (state == null) state = new CombatKeyRuntimeState();
            CombatKeyFlags k = sheet.KeyFlags ?? CombatKeyFlags.Empty;
            long now = state.CurrentTick;

            // ---- Fire ----
            if (k.HasExtremeRf && Active(state, state.OverloadUntilTick)) b.FireRateMultiplier = 2.0;
            if (k.HasSymphonyChain && state.SymphonyFireStacks > 0)
                b.FireRateMultiplier *= 1.0 + (k.HasSymphonyChain ? 10.0 * state.SymphonyFireStacks / 100.0 : 0.0);

            if (k.HasPrismRefraction) { b.MainRefractTargets = 3; b.MainRefractDamagePct = 65; }
            if (k.HasTwinLinkedSalvo) { b.SecondaryMuzzleCountBonus = 1; b.SecondaryFreeMissileEvery = 8; }
            if (k.HasCarrierFormation) { b.FleetCountBonus += 3; b.FleetPortCountBonus += 4; b.FighterSearchRadiusPct += 50; }
            if (k.HasMeltdownPierce) { b.MeltdownDamagePctPerStack = 12; b.MeltdownMaxStacks = 15; }
            if (k.HasSymphonyChain)
            {
                b.SymphonyFireRatePctPerStack = 10; b.SymphonyMaxStacks = 10;
                b.SymphonyExecuteHpPct = 35; b.SymphonyExecuteCritMultiplier = 1.75;
            }
            if (k.HasSwarmQueen)
            {
                b.FleetCountBonus += 4; b.SwarmQueenDmgPerFleetPct = 8; b.SwarmQueenDrPerFleetPct = 4;
                b.DroneInterceptChancePct = 50;
            }
            if (k.HasCoronaVerdict)
            {
                b.CoronaVerdictHitsNeeded = 12; b.CoronaVerdictDamageMultiplier = 15.0;
                b.CoronaVerdictRadius = 25; b.CoronaVerdictBaseMultiplier = 2; b.CoronaVerdictBurnDurationSec = 6;
                b.CoronaVerdictReady = now >= state.CoronaVerdictReadyTick || state.CoronaHitCounter >= 12;
            }
            if (k.HasSwarmCalamity)
            {
                b.FleetMultiplier = 1.6; b.SwarmCalamityCopyChancePct = 25;
                b.SwarmCalamityMaxPhantoms = 36; b.SwarmCalamityKamikazeDamagePct = 500;
            }

            // ---- Survival ----
            if (k.HasShieldPrism)
            {
                b.BonusShieldAbsorptionPct += 12; b.ShieldAbsorbToCoreEnergyPct = 35; b.ShieldPrismMaxDamageBonusPct = 40;
            }
            if (k.HasActiveNanoBody)
            {
                b.OutOfCombatHpRegenPctPerSec = 4.0; b.KillHpLeechPct = 2.0; b.EliteHitHpLeechPct = 0.5; b.OverArmorMaxPct = 30;
            }
            if (k.HasGravityRecycleField) { b.MinAutoPickupRadiusMeters = 60f; b.RepairSpeedMultiplier = 3.0; b.AutoRebuildEnabled = true; }
            if (k.HasNovaOverloadShield)
            {
                b.ShieldCapacityMultiplier = 1.6; b.NovaAbsorbThresholdPct = 25; b.NovaRadius = 25;
                b.NovaDamageShieldPct = 15; b.NovaEverySec = 8;
            }
            if (k.HasTitanReactiveArmor)
            {
                b.MaxHpMultiplier = 1.6; b.KnockbackImmune = true;
                b.WarIntentDrPerStackPct = 2; b.WarIntentDmgPerStackPct = 6; b.WarIntentMaxStacks = 10;
                b.ThornsRadius = 20; b.ThornsMaxHpPct = 8; b.ThornsReducedDamagePct = 300;
            }
            if (k.HasMyriadMachines)
            {
                b.BonusConstructionDrones = 25; b.AuraTurretRofPct = 50;
                b.AuraBuildingRegenMultiplier = 3.0; b.AuraFactorySpeedPct = 25;
            }
            if (k.HasEternalVault)
            {
                b.ShieldAbsorptionLocked95 = true; b.ZeroShieldRecoverCd = true; b.ManaShieldOverflowToCore = true;
                b.ShieldDetonatePct = 50;
            }
            if (k.HasUnyieldingWarGod) b.HpToDamagePctPer100k = 8;
            if (k.HasDeusExMachina)
            {
                b.MinAutoPickupRadiusMeters = 200f; b.LootDoublePct = 20;
                b.IdleDroneLaserBeamsMin = 8; b.IdleDroneLaserBeamsMax = 12;
                b.IdleDroneLaserMaxIdle = CombatStatAggregator.ConstructionDroneMaxCap;
                b.AuraTurretAmmoSavePct = 35;
            }

            // ---- Mobility / energy ----
            if (k.HasVectorOverclock)
            {
                b.FlatWalkSpeedBonus = 4.0; b.SpaceThrustMultiplier = 2.0;
                if (Active(state, state.OverclockUntilTick)) b.OverclockSpeedMultiplier = 1.6;
            }
            if (k.HasMomentumGyro) { b.MomentumPerSpeedStep = 5; b.MomentumRofRangePctPerStep = 6; b.MomentumMaxPct = 60; }
            if (k.HasCurvatureSlipstream) { b.WarpEnergyCostMultiplier = 0.5; b.SlipstreamRegenPctPerSec = 15.0; }
            if (k.HasSupercriticalChamber)
            {
                b.FlatCoreEnergyCapBonus = 1_500_000_000L; b.CoreEnergyCapMultiplier = 1.5;
                b.ReactorPowerGenMultiplier = 2.5; b.FuelHeatValuePct = 50; b.WirelessChargeMultiplier = 5.0;
            }
            if (k.HasSkyRanger)
            {
                b.WalkSpeedMultiplier = 1.45; b.FlightSpeedMultiplier = 1.45; b.KineticDrPct = 35; b.SpeedCritMaxPct = 45;
            }
            if (k.HasOrbitalDrop)
            {
                b.SailSpeedMultiplier = 1.8; b.WarpSpeedMultiplier = 2.2; b.OrbitalDropDurationSec = 45;
                b.OrbitalDropDamageMultiplier = 1.8; b.OrbitalDropShieldMultiplier = 1.8; b.OrbitalDropDroneSpeedMultiplier = 3.0;
            }
            if (k.HasMassEnergyCircuit)
            {
                b.ShieldChargeEnergyCostMultiplier = 0.4; b.MassEnergyExtractCorePct = 0.15; b.MassEnergyDamagePer10MjPct = 25;
            }
            if (k.HasSupersonicStorm)
            {
                b.FlightSpeedMultiplier = 3.0; b.StormRadius = 30; b.StormKillExtendsOverclock = true;
            }
            if (k.HasStarNavigator)
            {
                b.WarpSpeedMultiplier = 1.8; b.WarpKeepingEnergyCostMultiplier = 0.0;
                b.ResonanceNormalAllPct = 35; b.ResonanceDysonEnergyPct = 80; b.ResonanceBossAllPct = 100; b.ResonanceBossDrPct = 25;
            }
            if (k.HasDysonQuantumCore)
            {
                b.DysonLinkEnabled = true;
                if (state.CurrentCoreEnergyRatio > 0.75) b.DysonSkillCdSpeedMultiplier = 2.0;
            }

            // ---- Conditional damage reduction (runtime conditions already folded in via state) ----
            int conditionalDr = 0;
            if (k.HasTitanReactiveArmor && state.WarIntentStacks > 0)
                conditionalDr += state.WarIntentStacks * b.WarIntentDrPerStackPct;
            if (k.HasSkyRanger && state.LiveSpeedMetersPerSec > 0.0)
                conditionalDr += b.KineticDrPct;
            if (k.HasStarNavigator && state.StarResonanceTier == 3)
                conditionalDr += b.ResonanceBossDrPct;
            b.ConditionalDrPct = conditionalDr;

            return b;
        }

        /// <summary>
        /// Emergency Phase Shield (CK-survival-4-0): when a shield breaks, restore 30% capacity, grant 1.5s immunity
        /// and start the 25s cooldown. Returns false when the key is absent or still cooling down.
        /// </summary>
        public static (bool Triggered, long RestoredShieldEnergy) OnShieldBroken(
            CombatStatSheet sheet, CombatKeyRuntimeState state, long shieldCapacity)
        {
            if (sheet == null || state == null || sheet.KeyFlags == null || !sheet.KeyFlags.HasEmergencyPhaseShield)
                return (false, 0L);
            if (state.CurrentTick < state.EmergencyShieldReadyTick) return (false, 0L);

            state.EmergencyShieldReadyTick = state.CurrentTick + 1500L;
            long immuneUntil = state.CurrentTick + 90L;
            if (state.ImmuneUntilTick < immuneUntil) state.ImmuneUntilTick = immuneUntil;

            if (shieldCapacity <= 0L) return (true, 0L);
            return (true, (long)(shieldCapacity * 0.30));
        }

        /// <summary>Shield Prism (CK-survival-8-0): 35% + bonus% of absorbed damage is converted back to core energy.</summary>
        public static long ComputeShieldPrismEnergy(CombatStatSheet sheet, long absorbedDamage, long energyPerHp)
        {
            if (sheet == null || sheet.KeyFlags == null || !sheet.KeyFlags.HasShieldPrism) return 0L;
            if (absorbedDamage <= 0L || energyPerHp <= 0L) return 0L;
            int bonus = sheet.ShieldPrismBonusRatioPct;
            double pct = 35.0 + bonus;
            double value = absorbedDamage * (double)energyPerHp * pct / 100.0;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return 0L;
            if (value >= long.MaxValue) return long.MaxValue;
            return (long)value;
        }

        /// <summary>
        /// Lethal prevention via 不屈战神 (CK-survival-15-1): lock at 1 HP for 5s of undying fury, 90s cooldown.
        /// Only considered when the incoming hit would reduce current HP to 0 or below.
        /// </summary>
        public static (bool Prevented, int NewDamage, int HealToHp, string TriggerKey) ResolveLethalPrevention(
            CombatStatSheet sheet, CombatKeyRuntimeState state, int currentHp, int hpMax, int incomingDamage)
        {
            if (sheet == null || state == null || sheet.KeyFlags == null || !sheet.KeyFlags.HasUnyieldingWarGod)
                return (false, incomingDamage, currentHp, string.Empty);
            if ((long)currentHp - incomingDamage > 0L) return (false, incomingDamage, currentHp, string.Empty);
            if (state.CurrentTick < state.UndyingFuryReadyTick) return (false, incomingDamage, currentHp, string.Empty);

            state.UndyingFuryReadyTick = state.CurrentTick + 5400L;
            state.UndyingFuryUntilTick = state.CurrentTick + 300L;
            return (true, 0, 1, "CK-survival-15-1");
        }

        /// <summary>
        /// 极限射频 (CK-fire-4-0) kill extension: extend the active overload window by 0.5s, capped at 25s total.
        /// </summary>
        public static bool OnOverloadKill(CombatStatSheet sheet, CombatKeyRuntimeState state)
        {
            if (sheet == null || state == null || sheet.KeyFlags == null || !sheet.KeyFlags.HasExtremeRf) return false;
            if (state.CurrentTick >= state.OverloadUntilTick) return false;
            long maxUntil = state.OverloadReadyTick - 900L; // 2400 (40s CD) - 900 = 1500 ticks = 25s total cap
            long extended = state.OverloadUntilTick + 30L;   // +0.5s
            if (extended > maxUntil) extended = maxUntil;
            if (extended <= state.OverloadUntilTick) return false;
            state.OverloadUntilTick = extended;
            return true;
        }

        /// <summary>
        /// Activates one of the four active v2 combat key skills. Timed buffs store their until/ready ticks.
        /// Returns a compact reason for logging and tests.
        /// </summary>
        public static (bool Activated, string Reason) TryActivateSkill(
            string keyNodeId, CombatStatSheet sheet, CombatKeyRuntimeState state)
        {
            if (sheet == null || state == null) return (false, "error=missing_context");
            CombatKeyFlags k = sheet.KeyFlags;
            if (k == null) return (false, "error=missing_flags");
            long now = state.CurrentTick;

            switch (keyNodeId)
            {
                case "CK-fire-4-0":
                {
                    if (!k.HasExtremeRf) return (false, "error=not_unlocked");
                    if (now < state.OverloadReadyTick) return (false, "error=cooldown;ready=" + state.OverloadReadyTick);
                    state.OverloadUntilTick = now + 600L;   // 10s
                    state.OverloadReadyTick = now + 2400L;  // 40s CD
                    return (true, "ok=activated;node=CK-fire-4-0;until=" + state.OverloadUntilTick + ";ready=" + state.OverloadReadyTick);
                }
                case "CK-mobility-4-0":
                {
                    if (!k.HasVectorOverclock) return (false, "error=not_unlocked");
                    if (now < state.OverclockReadyTick) return (false, "error=cooldown;ready=" + state.OverclockReadyTick);
                    long bonusTicks = sheet.OverclockBonusDurationSec > 0 ? sheet.OverclockBonusDurationSec * 60L : 0L;
                    state.OverclockUntilTick = now + 720L + bonusTicks; // 12s + bonus
                    int reduction = sheet.OverclockCdReductionPct;
                    if (reduction < 0) reduction = 0;
                    if (reduction > 100) reduction = 100;
                    int cooldown = (int)Math.Round(2100.0 * (1.0 - reduction / 100.0), MidpointRounding.AwayFromZero);
                    if (cooldown < 1) cooldown = 1;
                    state.OverclockReadyTick = now + cooldown;
                    return (true, "ok=activated;node=CK-mobility-4-0;until=" + state.OverclockUntilTick + ";ready=" + state.OverclockReadyTick);
                }
                case "CK-fire-15-0":
                {
                    if (!k.HasCoronaVerdict) return (false, "error=not_unlocked");
                    if (now < state.CoronaVerdictReadyTick) return (false, "error=cooldown;ready=" + state.CoronaVerdictReadyTick);
                    state.CoronaVerdictReadyTick = now + 1200L; // 20s CD
                    state.CoronaHitCounter = 0;
                    return (true, "ok=activated;node=CK-fire-15-0;ready=" + state.CoronaVerdictReadyTick);
                }
                case "CK-survival-15-0":
                {
                    if (!k.HasEternalVault) return (false, "error=not_unlocked");
                    if (now < state.ImmortalDomeReadyTick) return (false, "error=cooldown;ready=" + state.ImmortalDomeReadyTick);
                    state.ImmortalDomeReadyTick = now + 1800L; // 30s CD
                    state.ImmortalDomeActiveUntilTick = now;
                    return (true, "ok=activated;node=CK-survival-15-0;ready=" + state.ImmortalDomeReadyTick);
                }
                default:
                    return (false, "error=unknown_skill");
            }
        }

        /// <summary>Concise Chinese description for every canonical v2 combat key node; empty for unknown ids.</summary>
        public static string DescribeKeyEffect(string nodeId)
        {
            switch (nodeId)
            {
                // Fire
                case "CK-fire-4-0": return "极限射频：10秒内主/副炮射速×2，击杀续杯+0.5秒（最高25秒），冷却40秒";
                case "CK-fire-8-0": return "棱镜折射：主炮命中向18m内最多3名敌人折射65%次级光束";
                case "CK-fire-8-1": return "双联齐射：副炮齐射弹丸数+1，每8轮免费附赠1枚高爆追踪导弹";
                case "CK-fire-8-2": return "航母编队：地面/太空编队各+3，基站端口各+4，战机索敌半径+50%";
                case "CK-fire-12-0": return "焦热熔穿：主炮每发叠1层熔毁(+12%/层，最高15层=+180%)，基地/巢穴核心视作满层";
                case "CK-fire-12-1": return "交响弹链：副炮每秒叠1层预热(+10%射速/层，最高10层=+100%)，低于35%生命必暴(1.75×)";
                case "CK-fire-12-2": return "蜂群女皇：编队再+4，每支编队+8%全伤与+4%减伤，战机拦截分摊50%伤害";
                case "CK-fire-15-0": return "日冕裁决：每12击(或主动)消耗12%核心能量，25m内15×主炮伤害(对基地×2)，留下6秒日珥灼烧";
                case "CK-fire-15-1": return "弹幕洪流：除主炮外4槽均可装副炮，每门副炮+20%射速、+1齐射弹丸、-12%能耗";
                case "CK-fire-15-2": return "蜂群天灾：舰队×1.6，击杀25%概率(精英/首领100%)裂变幻影战机(上限36架)并500%神风自爆";
                // Survival
                case "CK-survival-4-0": return "应急相位盾：破盾震退并回充30%护盾、无敌1.5秒，冷却25秒";
                case "CK-survival-8-0": return "护盾棱镜：吸收率+12%，吸收伤害35%转为核心能量，最高+40%武器增伤";
                case "CK-survival-8-1": return "活性纳米躯体：脱战回血4%/秒，击杀回2%、命中精英/首领回0.5%，满血溢出转最高30%过量装甲";
                case "CK-survival-8-2": return "引力回收场：60m瞬吸，维修速度与能效×3，被毁建筑免标记瞬间重建";
                case "CK-survival-12-0": return "新星过载盾：护盾×1.6，累计吸收25%盾或满盾8秒自动释放25m新星(15%盾容伤害)";
                case "CK-survival-12-1": return "泰坦反震装甲：生命×1.6免击退，受击叠1层战意(+2%减伤+6%武器伤，最高10层)，20m荆棘磁暴";
                case "CK-survival-12-2": return "万机统御力场：建设无人机+25，80m光环内炮塔射速+50%、建筑耐久×3、产线/工坊+25%";
                case "CK-survival-15-0": return "不灭星穹：吸收率锁定95%无破盾冷却，溢出伤害由核心能量1:1代扣，主动引爆50%护盾坍缩";
                case "CK-survival-15-1": return "不屈战神：每10万生命+8%全伤，致死进入5秒不灭狂怒(锁血不死)，冷却90秒";
                case "CK-survival-15-2": return "机械降神：200m拾取(掉落20%双倍)，空闲建设无人机(最多128架)8-12道合批激光集火，光环35%免耗弹";
                // Mobility
                case "CK-mobility-4-0": return "矢量推进超频：步行+4m/s、太空转向×2，主动12秒零耗+移速×1.6，冷却35秒";
                case "CK-mobility-8-0": return "动量火控陀螺：移动中每5m/s全武器射速与射程+6%(最高+60%)";
                case "CK-mobility-8-1": return "曲率滑流：曲速能耗-50%，航行期间核心与护盾每秒回充15%";
                case "CK-mobility-8-2": return "超临界燃烧室：核心+1.5GJ且×1.5、功率×2.5、燃料热值+50%、无线充电×5";
                case "CK-mobility-12-0": return "苍穹游骑兵：步行/飞速×1.45，35%动能减伤，移速最高转+45%暴击";
                case "CK-mobility-12-1": return "轨道空降打击：航速×1.8、曲速×2.2，着陆45秒降临超载(全伤×1.8、盾×1.8、无人机出舱×3)";
                case "CK-mobility-12-2": return "质能倾泻回路：护盾充能耗-60%，开火抽取0.15%核心能量，每10MJ该发伤害+25%";
                case "CK-mobility-15-0": return "超音速风暴：飞行速度×3，高速掠过30m尾流雷暴，击杀自动续杯超频";
                case "CK-mobility-15-1": return "星海领航员：曲速×1.8近乎零维持，星系天体共鸣(普通+35%全属性/戴森+80%能量伤/黑洞+100%全伤+25%减伤)";
                case "CK-mobility-15-2": return "戴森量子炉心：直连戴森球无线灌满核心与护盾，反向供电，核心>75%主动技能冷却×2";
                default: return string.Empty;
            }
        }
    }
}
