using System;
using System.Collections.Generic;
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
        /// Live entry point for the ten active combat key skills. Resolves the current native snapshot, advances the
        /// shared tick state, lets Core resolve cooldown/unlock rules, and immediately re-applies native Mecha stats so
        /// timed buffs (Overload Core, Barrage Storm, Swarm Tide, Eternal Bulwark, Phase Dash) are visible at once.
        /// Never mutates the player position directly; movement effects are expressed through the stat overlay only.
        /// </summary>
        public static (bool Activated, string Reason) TryActivateSkill(string keyNodeId)
        {
            if (!GameMain.isRunning || GameMain.mainPlayer == null || GameMain.mainPlayer.mecha == null
                || !AtelierSaveCompatibility.IsCompatible)
                return (false, "error=not_ready");

            State.CurrentTick = GameMain.gameTick;
            CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
            var result = CombatKeyEffects.TryActivateSkill(keyNodeId, stats, State);
            if (result.Activated)
            {
                MechaStatBridge.ApplyCurrent(GameMain.mainPlayer.mecha);
                if (keyNodeId == "CK-mobility-5-0")
                {
                    // Dash/Phase Dash is layered through the shared stat overlay. Do not move the player here:
                    // direct position/velocity writes can leave the physics state invalid.
                    AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CombatSkill] mobility dash applied via stat overlay; no direct player position mutation");
                }
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CombatSkill] activated " + result.Reason);
            }
            return result;
        }

        /// <summary>
        /// Hotkey entry point: activates a skill, then pops a short Chinese tip. Self-tests and command callers keep
        /// using <see cref="TryActivateSkill"/> so they stay silent.
        /// </summary>
        public static (bool Activated, string Reason) TryActivateSkillWithTip(string keyNodeId)
        {
            var result = TryActivateSkill(keyNodeId);
            try
            {
                if (UIRoot.instance != null)
                {
                    string name = ActiveSkillTipName(keyNodeId);
                    string tip;
                    if (result.Activated)
                        tip = "主动技能已激活：" + name;
                    else if (result.Reason != null && result.Reason.StartsWith("error=cooldown", StringComparison.Ordinal))
                        tip = "技能冷却中：" + name;
                    else if (result.Reason != null && result.Reason.StartsWith("error=not_unlocked", StringComparison.Ordinal))
                        tip = "技能未解锁：" + name;
                    else
                        tip = "技能尚未就绪";
                    UIRealtimeTip.Popup(tip, true, 0);
                }
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CombatSkill] tip failed: " + ex.Message);
            }
            return result;
        }

        private static string ActiveSkillTipName(string keyNodeId)
        {
            switch (keyNodeId)
            {
                case "CK-fire-5-0": return "过载核心";
                case "CK-fire-20-1": return "弹幕风暴";
                case "CK-fire-20-2": return "蜂群狂潮";
                case "CK-survival-25-0": return "永恒壁垒";
                case "CK-mobility-5-0": return "冲刺";
                case "CK-fire-25-0": return "日冕裁决";
                default: return "主动技能";
            }
        }

        /// <summary>
        /// Compact one-line Chinese summary of the ten active combat skills: unlocked count plus every buff window
        /// currently open at the supplied native tick (overload, barrage storm, swarm tide, eternal bulwark,
        /// phase dash, emergency immunity).
        /// </summary>
        public static string DescribeActiveStatus(CombatStatSheet sheet, long tick)
        {
            if (sheet == null) return "已解锁主动技能 0/10；当前生效：无";

            int unlocked = 0;
            if (sheet.HasOverloadCore) unlocked++;
            if (sheet.HasBarrageStorm) unlocked++;
            if (sheet.HasSwarmTide) unlocked++;
            if (sheet.HasCoronaVerdict) unlocked++;
            if (sheet.HasEternalBulwark) unlocked++;
            if (sheet.HasDash) unlocked++;
            if (sheet.HasWarpFold) unlocked++;
            if (sheet.HasGateOfStars) unlocked++;
            if (sheet.HasBlink) unlocked++;
            if (sheet.HasWarpJump) unlocked++;

            var active = new List<string>(6);
            if (sheet.HasOverloadCore && tick < State.OverloadUntilTick) active.Add("过载");
            if (sheet.HasBarrageStorm && tick < State.BarrageStormUntilTick) active.Add("弹幕风暴");
            if (sheet.HasSwarmTide && tick < State.SwarmTideUntilTick) active.Add("蜂群狂潮");
            if (sheet.HasEternalBulwark && tick < State.EternalBulwarkUntilTick) active.Add("永恒壁垒");
            if (sheet.HasDash && tick < State.PhaseDashBuffUntilTick) active.Add("相位疾行");
            if (tick < State.ImmuneUntilTick) active.Add("应急免疫");

            return "已解锁主动技能 " + unlocked + "/10；当前生效：" + (active.Count == 0 ? "无" : string.Join("、", active));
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
