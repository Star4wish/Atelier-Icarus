using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>
    /// Mutable runtime bookkeeping for the 39 combat key nodes. All timestamps are native game ticks (60 ticks = 1s).
    /// The class is pure data so it can be unit-tested and snapshotted without Unity.
    /// </summary>
    public sealed class CombatKeyRuntimeState
    {
        public long CurrentTick;
        public long LastHitTick;

        public long EmergencyShieldReadyTick;
        public long IronBodyReadyTick;
        public long IndomitableSoulReadyTick;
        public long ImmuneUntilTick;

        /// <summary>Current HP fraction, 0..1 (default 1.0 when no mecha data is available).</summary>
        public double CurrentHpRatio = 1.0;
        /// <summary>Current core-energy fraction, 0..1 (default 1.0 when no mecha data is available).</summary>
        public double CurrentCoreEnergyRatio = 1.0;

        public long OverloadUntilTick;
        public long OverloadReadyTick;
        public long BarrageStormUntilTick;
        public long BarrageStormReadyTick;
        public long SwarmTideUntilTick;
        public long SwarmTideReadyTick;
        public long EternalBulwarkUntilTick;
        public long EternalBulwarkReadyTick;
        public long PhaseDashBuffUntilTick;
        public long DashReadyTick;
        public long WarpFoldReadyTick;
        public long BlinkReadyTick;
        public long CoronaVerdictReadyTick;
        public long GateOfStarsReadyTick;
        public long WarpJumpReadyTick;

        /// <summary>Restores every tick timer and ratio to a clean, non-buffed state.</summary>
        public void Reset()
        {
            CurrentTick = 0L;
            LastHitTick = 0L;
            EmergencyShieldReadyTick = 0L;
            IronBodyReadyTick = 0L;
            IndomitableSoulReadyTick = 0L;
            ImmuneUntilTick = 0L;
            CurrentHpRatio = 1.0;
            CurrentCoreEnergyRatio = 1.0;
            OverloadUntilTick = 0L;
            OverloadReadyTick = 0L;
            BarrageStormUntilTick = 0L;
            BarrageStormReadyTick = 0L;
            SwarmTideUntilTick = 0L;
            SwarmTideReadyTick = 0L;
            EternalBulwarkUntilTick = 0L;
            EternalBulwarkReadyTick = 0L;
            PhaseDashBuffUntilTick = 0L;
            DashReadyTick = 0L;
            WarpFoldReadyTick = 0L;
            BlinkReadyTick = 0L;
            CoronaVerdictReadyTick = 0L;
            GateOfStarsReadyTick = 0L;
            WarpJumpReadyTick = 0L;
        }
    }

    /// <summary>
    /// Key-node-only layer that sits on top of <see cref="CombatStatSheet"/>. The sheet still owns gear and ordinary
    /// talent numbers; these properties only contain the key-node deltas and active-window state.
    /// </summary>
    public sealed class EffectiveCombatKeyBonuses
    {
        // ---- Offense ----
        public double MainDamageMultiplier { get; internal set; } = 1.0;
        public double MainRangeMultiplier { get; internal set; } = 1.0;
        public double MainIntervalMultiplier { get; internal set; } = 1.0;
        public double MainEnergyCostMultiplier { get; internal set; } = 1.0;
        public double SecondaryDamageMultiplier { get; internal set; } = 1.0;
        public double SecondaryFireRateMultiplier { get; internal set; } = 1.0;
        public double SecondaryEnergyCostMultiplier { get; internal set; } = 1.0;
        public int MainPierceTargets { get; internal set; } = 1;
        public int MainPierceExtraPenaltyPct { get; internal set; }
        public bool AmmoExpertEnabled { get; internal set; }
        public bool SolarProminenceEnabled { get; internal set; }
        public bool CoronaVerdictReady { get; internal set; }
        public double CombatDroneMultiplier { get; internal set; } = 1.0;
        public int ExtraFormations { get; internal set; }
        public int DroneInterceptChancePct { get; internal set; }
        public int SwarmTideTemporaryDrones { get; internal set; }
        public int SwarmCalamityCopyChancePct { get; internal set; }

        // ---- Defense ----
        public int BonusShieldAbsorptionPct { get; internal set; }
        public double ShieldCapacityMultiplier { get; internal set; } = 1.0;
        public double ShieldRechargeMultiplier { get; internal set; } = 1.0;
        public double ShieldEnergyRateMultiplier { get; internal set; } = 1.0;
        public int ShieldReflectBonusPct { get; internal set; }
        public int ShieldAbsorbToCoreEnergyPct { get; internal set; }
        public double MaxHpMultiplier { get; internal set; } = 1.0;
        public int BonusStaticDrPct { get; internal set; }
        public int ConditionalDrPct { get; internal set; }
        public double OutOfCombatHpRegenPctPerSec { get; internal set; }
        public int BonusConstructionDrones { get; internal set; }
        public float MinAutoPickupRadiusMeters { get; internal set; }
        public bool KnockbackImmune { get; internal set; }

        // ---- Mobility / energy ----
        public double WalkSpeedMultiplier { get; internal set; } = 1.0;
        public double FlightSpeedMultiplier { get; internal set; } = 1.0;
        public double WarpSpeedMultiplier { get; internal set; } = 1.0;
        public double MoveEnergyCostMultiplier { get; internal set; } = 1.0;
        public double WarpEnergyCostMultiplier { get; internal set; } = 1.0;
        public double CoreEnergyCapMultiplier { get; internal set; } = 1.0;
        public double CoreEnergyRegenMultiplier { get; internal set; } = 1.0;
        public bool IsDamageImmune { get; internal set; }
        public bool SonicBoomEnabled { get; internal set; }
        public bool WarpFoldEnabled { get; internal set; }
        public bool GateOfStarsEnabled { get; internal set; }
        public bool WarpJumpEnabled { get; internal set; }
        public bool BlinkEnabled { get; internal set; }

        /// <summary>Sheet absorption plus the key absorption bonus, clamped to the 0..95 contract cap.</summary>
        public int EffectiveShieldAbsorptionPct(CombatStatSheet sheet)
        {
            int sheetPct = sheet == null ? 0 : sheet.ShieldAbsorptionPct;
            return ClampPct(sheetPct + BonusShieldAbsorptionPct, 0, CombatStatAggregator.ShieldAbsorptionCapPct);
        }

        /// <summary>
        /// Static DR (sheet static + key static) is capped at 60; an active low-HP/ultimate conditional is then added
        /// and the total is capped at 75. The key conditional threshold is evaluated by <see cref="CombatKeyEffects.Evaluate"/>.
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
    /// Pure key-node engine. It never changes <see cref="CombatStatAggregator"/> output for key flags; the only
    /// legacy numeric key exception (Barrage Flood) remains owned by the aggregator.
    /// </summary>
    public static class CombatKeyEffects
    {
        private static readonly string[] MappedKeyNodeIds =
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

        /// <summary>All 39 canonical combat key ids handled by this engine.</summary>
        public static IReadOnlyList<string> AllMappedKeyNodeIds { get { return MappedKeyNodeIds; } }

        /// <summary>Evaluates the key-only overlay for the supplied sheet and runtime state. Null inputs are neutral.</summary>
        public static EffectiveCombatKeyBonuses Evaluate(CombatStatSheet sheet, CombatKeyRuntimeState state)
        {
            var bonuses = new EffectiveCombatKeyBonuses();
            if (sheet == null) return bonuses;
            if (state == null) state = new CombatKeyRuntimeState();

            long now = state.CurrentTick;
            bool overloadActive = sheet.HasOverloadCore && now < state.OverloadUntilTick;
            bool barrageStormActive = sheet.HasBarrageStorm && now < state.BarrageStormUntilTick;
            bool swarmTideActive = sheet.HasSwarmTide && now < state.SwarmTideUntilTick;
            bool eternalBulwarkActive = sheet.HasEternalBulwark && now < state.EternalBulwarkUntilTick;
            bool phaseDashActive = sheet.HasPhaseDash && now < state.PhaseDashBuffUntilTick;
            bool lowHp30 = state.CurrentHpRatio < 0.30;
            bool lowHp50 = state.CurrentHpRatio < 0.50;

            // ---- Fire ----
            double mainDamage = 1.0;
            if (sheet.HasStellarGunnery) mainDamage *= 1.25;
            if (overloadActive) mainDamage *= 1.50;
            if (phaseDashActive) mainDamage *= 1.20;
            bonuses.MainDamageMultiplier = mainDamage;

            bonuses.MainRangeMultiplier = sheet.HasStellarGunnery ? 1.30 : 1.0;

            double mainInterval = sheet.HasStellarGunnery ? 1.1765 : 1.0;
            if (overloadActive) mainInterval /= 1.30;
            bonuses.MainIntervalMultiplier = mainInterval;

            bonuses.MainEnergyCostMultiplier = overloadActive ? 2.0 : 1.0;

            double secondaryDamage = 1.0;
            if (sheet.HasDoubleLoading) secondaryDamage *= 1.20;
            if (overloadActive) secondaryDamage *= 1.50;
            if (phaseDashActive) secondaryDamage *= 1.20;
            bonuses.SecondaryDamageMultiplier = secondaryDamage;

            double secondaryFireRate = 1.0;
            if (overloadActive) secondaryFireRate *= 1.30;
            if (barrageStormActive) secondaryFireRate *= 2.0;
            bonuses.SecondaryFireRateMultiplier = secondaryFireRate;

            bonuses.SecondaryEnergyCostMultiplier = overloadActive ? 2.0 : 1.0;

            bonuses.MainPierceTargets = sheet.HasLancePierce ? 3 : 1;
            bonuses.MainPierceExtraPenaltyPct = sheet.HasLancePierce ? 20 : 0;
            bonuses.AmmoExpertEnabled = sheet.HasAmmoExpert;
            bonuses.SolarProminenceEnabled = sheet.HasSolarProminence;
            bonuses.CoronaVerdictReady = sheet.HasCoronaVerdict;

            double drones = 1.0;
            if (sheet.HasSwarmQueen) drones *= 1.5;
            if (sheet.HasSwarmCalamity) drones *= 2.0;
            bonuses.CombatDroneMultiplier = drones;
            bonuses.ExtraFormations = sheet.HasFormationCommand ? 1 : 0;
            bonuses.DroneInterceptChancePct = sheet.HasSwarmQueen ? 30 : 0;
            bonuses.SwarmTideTemporaryDrones = swarmTideActive ? 12 : 0;
            bonuses.SwarmCalamityCopyChancePct = sheet.HasSwarmCalamity ? 20 : 0;

            // ---- Survival ----
            int absorptionBonus = 0;
            if (sheet.HasPhaseShield) absorptionBonus += 15;
            if (sheet.HasAbsoluteBulwark) absorptionBonus += 25;
            bonuses.BonusShieldAbsorptionPct = absorptionBonus;

            double shieldCapacity = 1.0;
            if (sheet.HasAbsoluteBulwark) shieldCapacity *= 1.50;
            if (eternalBulwarkActive) shieldCapacity *= 2.0;
            bonuses.ShieldCapacityMultiplier = shieldCapacity;

            bonuses.ShieldRechargeMultiplier = sheet.HasAbsoluteBulwark ? 0.80 : 1.0;

            if (sheet.HasPerpetualMotion || sheet.HasEternalCore)
                bonuses.ShieldEnergyRateMultiplier = 0.0;
            else if (sheet.HasEnergyHeart)
                bonuses.ShieldEnergyRateMultiplier = 0.5;

            bonuses.ShieldReflectBonusPct = sheet.HasAbsoluteBulwark ? 10 : 0;
            bonuses.ShieldAbsorbToCoreEnergyPct = sheet.HasShieldPrism ? 30 : 0;
            bonuses.MaxHpMultiplier = sheet.HasImmovable ? 1.40 : 1.0;
            bonuses.BonusStaticDrPct = sheet.HasImmovable ? 15 : 0;

            int conditionalDr = 0;
            if ((sheet.HasNanoArmor || sheet.HasImmovable) && lowHp30) conditionalDr += 30;
            if (sheet.HasIndomitableSoul && lowHp50) conditionalDr += 30;
            bonuses.ConditionalDrPct = conditionalDr;

            bonuses.OutOfCombatHpRegenPctPerSec = sheet.HasNanoArmor ? 2.0 : 0.0;

            int constructionDrones = 0;
            if (sheet.HasMyriadMachines) constructionDrones += 10;
            if (sheet.HasDeusExMachina) constructionDrones += 20;
            bonuses.BonusConstructionDrones = constructionDrones;

            float pickup = 0f;
            if (sheet.HasAutoFactory) pickup = 15f;
            if (sheet.HasMyriadMachines && pickup < 50f) pickup = 50f;
            if (sheet.HasSwarmLogistics && pickup < 100f) pickup = 100f;
            if (sheet.HasDeusExMachina) pickup = 150f;
            bonuses.MinAutoPickupRadiusMeters = pickup;

            bonuses.KnockbackImmune = sheet.HasPhaseShield || sheet.HasAeolus;

            // ---- Mobility / energy ----
            bonuses.WalkSpeedMultiplier = (sheet.HasImmovable ? 0.90 : 1.0) * (sheet.HasAeolus ? 1.40 : 1.0);
            bonuses.FlightSpeedMultiplier = sheet.HasAeolus ? 1.40 : 1.0;
            bonuses.WarpSpeedMultiplier = sheet.HasStargate ? 2.0 : 1.0;
            bonuses.MoveEnergyCostMultiplier = sheet.HasEternalCore ? 0.50 : 1.0;
            bonuses.WarpEnergyCostMultiplier = (sheet.HasStargate ? 0.50 : 1.0) * (sheet.HasEternalCore ? 0.50 : 1.0);
            bonuses.CoreEnergyCapMultiplier = (sheet.HasEnergyHeart ? 1.50 : 1.0) * (sheet.HasPerpetualMotion ? 2.0 : 1.0);

            double energyRegen = 1.0;
            if (sheet.HasPerpetualMotion) energyRegen *= 1.50;
            if (sheet.HasEternalCore) energyRegen *= 2.0;
            if (sheet.HasZeroPointReactor && state.CurrentCoreEnergyRatio < 0.50) energyRegen *= 3.0;
            bonuses.CoreEnergyRegenMultiplier = energyRegen;

            bonuses.IsDamageImmune = now < state.ImmuneUntilTick || now < state.EternalBulwarkUntilTick;
            bonuses.SonicBoomEnabled = sheet.HasSonicBoom;
            bonuses.WarpFoldEnabled = sheet.HasWarpFold;
            bonuses.GateOfStarsEnabled = sheet.HasGateOfStars;
            bonuses.WarpJumpEnabled = sheet.HasWarpJump;
            bonuses.BlinkEnabled = sheet.HasBlink;

            return bonuses;
        }

        /// <summary>
        /// Emergency Shield (CK-survival-5-0): when a shield breaks, restore 20% capacity, grant 1s immunity and
        /// start the 30s cooldown. Returns false when the key is absent or still cooling down.
        /// </summary>
        public static (bool Triggered, long RestoredShieldEnergy) OnShieldBroken(
            CombatStatSheet sheet, CombatKeyRuntimeState state, long shieldCapacity)
        {
            if (sheet == null || state == null || !sheet.HasEmergencyShield) return (false, 0L);
            if (state.CurrentTick < state.EmergencyShieldReadyTick) return (false, 0L);

            state.EmergencyShieldReadyTick = state.CurrentTick + 1800L;
            long immuneUntil = state.CurrentTick + 60L;
            if (state.ImmuneUntilTick < immuneUntil) state.ImmuneUntilTick = immuneUntil;

            if (shieldCapacity <= 0L) return (true, 0L);
            return (true, (long)(shieldCapacity * 0.20));
        }

        /// <summary>Shield Prism (CK-survival-20-0): 30% of absorbed damage is converted back to core energy.</summary>
        public static long ComputeShieldPrismEnergy(CombatStatSheet sheet, long absorbedDamage, long energyPerHp)
        {
            if (sheet == null || !sheet.HasShieldPrism) return 0L;
            if (absorbedDamage <= 0L || energyPerHp <= 0L) return 0L;
            double value = absorbedDamage * (double)energyPerHp * 0.30;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return 0L;
            if (value >= long.MaxValue) return long.MaxValue;
            return (long)value;
        }

        /// <summary>
        /// Lethal prevention: Iron Body first (heal 50%, 180s CD), then Indomitable Soul (heal 30%, 120s CD).
        /// Both are only considered when the incoming hit would reduce current HP to 0 or below.
        /// </summary>
        public static (bool Prevented, int NewDamage, int HealToHp, string TriggerKey) ResolveLethalPrevention(
            CombatStatSheet sheet, CombatKeyRuntimeState state, int currentHp, int hpMax, int incomingDamage)
        {
            if (sheet == null || state == null) return (false, incomingDamage, currentHp, string.Empty);
            if ((long)currentHp - incomingDamage > 0L) return (false, incomingDamage, currentHp, string.Empty);
            if (hpMax <= 0) return (false, incomingDamage, currentHp, string.Empty);

            if (sheet.HasIronBody && state.CurrentTick >= state.IronBodyReadyTick)
            {
                state.IronBodyReadyTick = state.CurrentTick + 10800L;
                return (true, 0, ComputeHealToHp(currentHp, hpMax, 0.50), "CK-survival-20-1");
            }

            if (sheet.HasIndomitableSoul && state.CurrentTick >= state.IndomitableSoulReadyTick)
            {
                state.IndomitableSoulReadyTick = state.CurrentTick + 7200L;
                return (true, 0, ComputeHealToHp(currentHp, hpMax, 0.30), "CK-survival-25-1");
            }

            return (false, incomingDamage, currentHp, string.Empty);
        }

        /// <summary>
        /// Activates one of the ten active combat key skills. Timed buffs store their until/ready ticks;
        /// instant ultimates only consume their cooldown. Returns a compact reason for logging and tests.
        /// </summary>
        public static (bool Activated, string Reason) TryActivateSkill(
            string keyNodeId, CombatStatSheet sheet, CombatKeyRuntimeState state)
        {
            if (sheet == null || state == null) return (false, "error=missing_context");
            long now = state.CurrentTick;

            switch (keyNodeId)
            {
                case "CK-fire-5-0":
                {
                    if (!sheet.HasOverloadCore) return (false, "error=not_unlocked");
                    if (now < state.OverloadReadyTick) return (false, "error=cooldown;ready=" + state.OverloadReadyTick);
                    long bonusTicks = sheet.OverloadDurationBonusSeconds > 0
                        ? sheet.OverloadDurationBonusSeconds * 60L : 0L;
                    state.OverloadUntilTick = now + 480L + bonusTicks;
                    state.OverloadReadyTick = now + 2700L;
                    return (true, "ok=activated;node=CK-fire-5-0;until=" + state.OverloadUntilTick + ";ready=" + state.OverloadReadyTick);
                }
                case "CK-fire-20-1":
                {
                    if (!sheet.HasBarrageStorm) return (false, "error=not_unlocked");
                    if (now < state.BarrageStormReadyTick) return (false, "error=cooldown;ready=" + state.BarrageStormReadyTick);
                    state.BarrageStormUntilTick = now + 360L;
                    state.BarrageStormReadyTick = now + 1800L;
                    return (true, "ok=activated;node=CK-fire-20-1;until=" + state.BarrageStormUntilTick + ";ready=" + state.BarrageStormReadyTick);
                }
                case "CK-fire-20-2":
                {
                    if (!sheet.HasSwarmTide) return (false, "error=not_unlocked");
                    if (now < state.SwarmTideReadyTick) return (false, "error=cooldown;ready=" + state.SwarmTideReadyTick);
                    state.SwarmTideUntilTick = now + 900L;
                    state.SwarmTideReadyTick = now + 3600L;
                    return (true, "ok=activated;node=CK-fire-20-2;until=" + state.SwarmTideUntilTick + ";ready=" + state.SwarmTideReadyTick);
                }
                case "CK-fire-25-0":
                {
                    if (!sheet.HasCoronaVerdict) return (false, "error=not_unlocked");
                    if (now < state.CoronaVerdictReadyTick) return (false, "error=cooldown;ready=" + state.CoronaVerdictReadyTick);
                    state.CoronaVerdictReadyTick = now + 7200L;
                    return (true, "ok=activated;node=CK-fire-25-0;ready=" + state.CoronaVerdictReadyTick);
                }
                case "CK-survival-25-0":
                {
                    if (!sheet.HasEternalBulwark) return (false, "error=not_unlocked");
                    if (now < state.EternalBulwarkReadyTick) return (false, "error=cooldown;ready=" + state.EternalBulwarkReadyTick);
                    state.EternalBulwarkUntilTick = now + 480L;
                    state.EternalBulwarkReadyTick = now + 10800L;
                    return (true, "ok=activated;node=CK-survival-25-0;until=" + state.EternalBulwarkUntilTick + ";ready=" + state.EternalBulwarkReadyTick);
                }
                case "CK-mobility-5-0":
                {
                    if (!sheet.HasDash) return (false, "error=not_unlocked");
                    if (now < state.DashReadyTick) return (false, "error=cooldown;ready=" + state.DashReadyTick);
                    int reduction = sheet.DashCooldownReductionPct;
                    if (reduction < 0) reduction = 0;
                    if (reduction > 100) reduction = 100;
                    int cooldown = (int)Math.Round(180.0 * (1.0 - reduction / 100.0), MidpointRounding.AwayFromZero);
                    int minimum = (int)Math.Round(180.0 * 0.30, MidpointRounding.AwayFromZero);
                    if (cooldown < minimum) cooldown = minimum;
                    state.DashReadyTick = now + cooldown;
                    if (sheet.HasPhaseDash) state.PhaseDashBuffUntilTick = now + 120L;
                    return (true, "ok=activated;node=CK-mobility-5-0;ready=" + state.DashReadyTick
                        + ";phaseDashUntil=" + state.PhaseDashBuffUntilTick);
                }
                case "CK-mobility-10-1":
                {
                    if (!sheet.HasWarpFold) return (false, "error=not_unlocked");
                    if (now < state.WarpFoldReadyTick) return (false, "error=cooldown;ready=" + state.WarpFoldReadyTick);
                    state.WarpFoldReadyTick = now + 1200L;
                    return (true, "ok=activated;node=CK-mobility-10-1;ready=" + state.WarpFoldReadyTick);
                }
                case "CK-mobility-20-1":
                {
                    if (!sheet.HasGateOfStars) return (false, "error=not_unlocked");
                    if (now < state.GateOfStarsReadyTick) return (false, "error=cooldown;ready=" + state.GateOfStarsReadyTick);
                    state.GateOfStarsReadyTick = now + 7200L;
                    return (true, "ok=activated;node=CK-mobility-20-1;ready=" + state.GateOfStarsReadyTick);
                }
                case "CK-mobility-25-0":
                {
                    if (!sheet.HasBlink) return (false, "error=not_unlocked");
                    if (now < state.BlinkReadyTick) return (false, "error=cooldown;ready=" + state.BlinkReadyTick);
                    state.BlinkReadyTick = now + 900L;
                    return (true, "ok=activated;node=CK-mobility-25-0;ready=" + state.BlinkReadyTick);
                }
                case "CK-mobility-25-1":
                {
                    if (!sheet.HasWarpJump) return (false, "error=not_unlocked");
                    if (now < state.WarpJumpReadyTick) return (false, "error=cooldown;ready=" + state.WarpJumpReadyTick);
                    state.WarpJumpReadyTick = now + 18000L;
                    return (true, "ok=activated;node=CK-mobility-25-1;ready=" + state.WarpJumpReadyTick);
                }
                default:
                    return (false, "error=unknown_skill");
            }
        }

        /// <summary>Concise Chinese description for every canonical combat key node; empty for unknown ids.</summary>
        public static string DescribeKeyEffect(string nodeId)
        {
            switch (nodeId)
            {
                case "CK-fire-5-0": return "过载：8秒内伤害×1.5、射速×1.3、能耗×2，冷却45秒";
                case "CK-fire-10-0": return "光矛贯通：主炮穿透3个目标，后续目标伤害-20%";
                case "CK-fire-10-1": return "双联装填：副炮伤害×1.2";
                case "CK-fire-10-2": return "编队指挥：地面与太空战机编队各+1";
                case "CK-fire-15-0": return "恒星级炮术：主炮伤害×1.25、射程×1.3、间隔×1.1765";
                case "CK-fire-15-1": return "弹药专家：副炮无需弹药并自动适配弹种";
                case "CK-fire-15-2": return "蜂群女皇：战斗无人机×1.5，受击30%概率由无人机拦截";
                case "CK-fire-20-0": return "日珥：蓄力命中生成日珥区域";
                case "CK-fire-20-1": return "弹幕风暴：6秒内副炮射速×2，冷却30秒";
                case "CK-fire-20-2": return "蜂群狂潮：召唤12架临时无人机15秒，冷却60秒";
                case "CK-fire-25-0": return "日冕裁决：蓄力贯穿光束，冷却120秒";
                case "CK-fire-25-1": return "弹幕洪流：除主炮外四槽均可装副炮，每门副炮射速+15%";
                case "CK-fire-25-2": return "蜂群天灾：战斗无人机×2，击杀20%概率复制临时无人机";
                case "CK-survival-5-0": return "应急护盾：护盾破碎时恢复20%护盾并免疫1秒，冷却30秒";
                case "CK-survival-10-0": return "相位护盾：护盾吸收率+15%，免疫击退与硬直";
                case "CK-survival-10-1": return "纳米装甲：脱战每秒回复2%生命，生命低于30%时减伤+30%";
                case "CK-survival-10-2": return "自动工厂：解锁15米自动拾取";
                case "CK-survival-15-0": return "绝对壁垒：护盾容量×1.5、吸收率+25%、充能速度×0.8、反射+10%";
                case "CK-survival-15-1": return "不动如山：生命×1.4、减伤+15%、移速×0.9，生命低于30%时减伤再+30%";
                case "CK-survival-15-2": return "万机之父：建设无人机+10，自动拾取50米";
                case "CK-survival-20-0": return "护盾棱镜：护盾吸收伤害的30%转化为核心能量";
                case "CK-survival-20-1": return "钢铁之躯：免疫一次致死并回复50%生命，冷却180秒";
                case "CK-survival-20-2": return "蜂群物流：自动拾取100米";
                case "CK-survival-25-0": return "永恒壁垒：8秒免疫伤害、护盾容量×2，冷却180秒";
                case "CK-survival-25-1": return "不屈之魂：致死时回复30%生命，冷却120秒；生命低于50%时减伤+30%";
                case "CK-survival-25-2": return "机械降神：建设无人机+20，自动拾取150米";
                case "CK-mobility-5-0": return "冲刺：短距冲刺，基础冷却3秒，可被天赋缩短至30%";
                case "CK-mobility-10-0": return "相位冲刺：冲刺后2秒伤害×1.2";
                case "CK-mobility-10-1": return "曲率折跃：短距跃迁，冷却20秒";
                case "CK-mobility-10-2": return "能量之心：核心能量上限×1.5，护盾充能耗×0.5";
                case "CK-mobility-15-0": return "风神：移速×1.4、飞行速度×1.4，免疫击退";
                case "CK-mobility-15-1": return "星门：曲速速度×2、曲速能耗×0.5";
                case "CK-mobility-15-2": return "永动机：核心上限×2、能量回复×1.5、护盾充能免费";
                case "CK-mobility-20-0": return "音爆：冲刺产生范围伤害与击退";
                case "CK-mobility-20-1": return "群星之门：同星系任意星球跃迁，冷却120秒";
                case "CK-mobility-20-2": return "零点反应堆：核心能量低于50%时回复×3";
                case "CK-mobility-25-0": return "瞬闪：瞬移100米并留下残影，冷却15秒";
                case "CK-mobility-25-1": return "曲率跃迁：跃迁至星图目标，冷却300秒";
                case "CK-mobility-25-2": return "永动核心：能量回复×2、移动与曲速能耗×0.5、护盾充能0耗";
                default: return string.Empty;
            }
        }

        private static int ComputeHealToHp(int currentHp, int hpMax, double fraction)
        {
            double heal = Math.Ceiling(hpMax * fraction);
            double value = (double)currentHp + heal;
            if (value < 1.0) value = 1.0;
            if (value > hpMax) value = hpMax;
            return (int)value;
        }
    }
}
