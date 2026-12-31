using System;
using AtelierIcarus.Core;

namespace AtelierIcarus
{
    /// <summary>
    /// Live runtime for the 39 combat key nodes. The engine lives in pure Core; this bridge keeps the tick state,
    /// applies the small passive regen loops that native Mecha has no field for, and reports buff-window transitions
    /// so <see cref="MechaStatBridge"/> can recompute the native stat snapshot.
    /// </summary>
    public static class CombatKeyRuntime
    {
        /// <summary>Shared runtime state consumed by the stat bridge and combat patches.</summary>
        public static readonly CombatKeyRuntimeState State = new CombatKeyRuntimeState();

        // Implied baseline for the extra key regen: 1% of core capacity per 30 ticks. The key layer only grants
        // the (multiplier - 1) share on top of the native energy economy.
        private const double PassiveCoreEnergyRegenFractionPer30Ticks = 0.01;
        private const long CoreEnergyRegenIntervalTicks = 30L;
        private const long NanoArmorRegenIntervalTicks = 60L;
        private const long NanoArmorOutOfCombatDelayTicks = 300L;

        private static long _lastCoreEnergyRegenTick = -1L;
        private static long _lastNanoArmorRegenTick = -1L;
        private static int _lastBuffMask;

        /// <summary>Evaluates the key-only overlay on top of the current sheet.</summary>
        public static EffectiveCombatKeyBonuses Current(CombatStatSheet sheet)
        {
            return CombatKeyEffects.Evaluate(sheet, State);
        }

        /// <summary>Clears every key timer/ratio and the internal regen bookkeeping.</summary>
        public static void Reset()
        {
            State.Reset();
            _lastCoreEnergyRegenTick = -1L;
            _lastNanoArmorRegenTick = -1L;
            _lastBuffMask = 0;
        }

        /// <summary>True while an emergency-shield or Eternal Bulwark immunity window is active.</summary>
        public static bool IsDamageImmune(long tick)
        {
            return tick < State.ImmuneUntilTick || tick < State.EternalBulwarkUntilTick;
        }

        /// <summary>
        /// Per-frame tick update. Returns true when an active buff window (including immunity) started or ended,
        /// so the caller should recompute native stats.
        /// </summary>
        public static bool Tick(Mecha mecha, CombatStatSheet sheet, long time)
        {
            if (mecha == null || sheet == null) return false;

            State.CurrentTick = time;
            State.CurrentHpRatio = Clamp01(mecha.hpMax > 0 ? (double)mecha.hp / mecha.hpMax : 1.0);
            State.CurrentCoreEnergyRatio = Clamp01(mecha.coreEnergyCap > 0.0 ? mecha.coreEnergy / mecha.coreEnergyCap : 1.0);

            // Nano Armor (CK-survival-10-1): out-of-combat HP regeneration, +2% max HP per second.
            if (sheet.HasNanoArmor && time - State.LastHitTick >= NanoArmorOutOfCombatDelayTicks)
            {
                if (_lastNanoArmorRegenTick < 0L || time - _lastNanoArmorRegenTick >= NanoArmorRegenIntervalTicks)
                {
                    _lastNanoArmorRegenTick = time;
                    if (mecha.hpMax > 0 && mecha.hp > 0 && mecha.hp < mecha.hpMax)
                    {
                        EffectiveCombatKeyBonuses bonuses = CombatKeyEffects.Evaluate(sheet, State);
                        double pct = bonuses.OutOfCombatHpRegenPctPerSec;
                        int heal = (int)Math.Round(mecha.hpMax * pct / 100.0, MidpointRounding.AwayFromZero);
                        if (heal < 1) heal = 1;
                        long next = (long)mecha.hp + heal;
                        mecha.hp = next >= mecha.hpMax ? mecha.hpMax : (int)next;
                    }
                }
            }

            // Key energy recovery nodes: Perpetual Motion, Eternal Core and Zero-Point Reactor.
            if (_lastCoreEnergyRegenTick < 0L || time - _lastCoreEnergyRegenTick >= CoreEnergyRegenIntervalTicks)
            {
                _lastCoreEnergyRegenTick = time;
                if ((sheet.HasPerpetualMotion || sheet.HasEternalCore || sheet.HasZeroPointReactor)
                    && mecha.coreEnergyCap > 0.0)
                {
                    EffectiveCombatKeyBonuses bonuses = CombatKeyEffects.Evaluate(sheet, State);
                    double multiplier = bonuses.CoreEnergyRegenMultiplier;
                    if (multiplier > 1.0)
                    {
                        double add = mecha.coreEnergyCap * PassiveCoreEnergyRegenFractionPer30Ticks * (multiplier - 1.0);
                        if (!double.IsNaN(add) && !double.IsInfinity(add) && add > 0.0)
                        {
                            double next = mecha.coreEnergy + add;
                            if (double.IsNaN(next) || double.IsInfinity(next)) next = mecha.coreEnergyCap;
                            if (next > mecha.coreEnergyCap) next = mecha.coreEnergyCap;
                            if (next < 0.0) next = 0.0;
                            mecha.coreEnergy = next;
                        }
                    }
                }
            }

            int mask = ActiveBuffMask(State);
            bool changed = mask != _lastBuffMask;
            _lastBuffMask = mask;
            return changed;
        }

        private static int ActiveBuffMask(CombatKeyRuntimeState state)
        {
            long now = state.CurrentTick;
            int mask = 0;
            if (now < state.OverloadUntilTick) mask |= 1;
            if (now < state.BarrageStormUntilTick) mask |= 2;
            if (now < state.SwarmTideUntilTick) mask |= 4;
            if (now < state.EternalBulwarkUntilTick) mask |= 8;
            if (now < state.PhaseDashBuffUntilTick) mask |= 16;
            if (now < state.ImmuneUntilTick) mask |= 32;
            return mask;
        }

        private static double Clamp01(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 1.0;
            if (value < 0.0) return 0.0;
            return value > 1.0 ? 1.0 : value;
        }
    }
}
