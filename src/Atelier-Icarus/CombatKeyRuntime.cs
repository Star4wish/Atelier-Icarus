using System;
using AtelierIcarus.Core;

namespace AtelierIcarus
{
    /// <summary>
    /// Live runtime for the 30 v2 combat key nodes. The pure engine lives in Core; this bridge keeps the shared tick
    /// state, samples live combat telemetry (<see cref="CombatKeyRuntimeState"/>) each frame, drives the small passive
    /// regen loops that native Mecha has no field for, and exposes the reactive hook surface that
    /// <see cref="CombatPatches"/> and <see cref="MechaStatBridge"/> call. Displacement skills (dash / blink /
    /// warp-fold / gate-of-stars / warp-jump) are gone in v2; no player position is ever mutated here.
    /// </summary>
    public static class CombatKeyRuntime
    {
        /// <summary>Shared runtime state consumed by the stat bridge and combat patches.</summary>
        public static readonly CombatKeyRuntimeState State = new CombatKeyRuntimeState();

        private const long NanoArmorRegenIntervalTicks = 60L;      // 1s
        private const long NanoArmorOutOfCombatDelayTicks = 300L;  // 5s
        private const long SlipstreamRegenIntervalTicks = 60L;     // 1s

        private static long _lastNanoArmorRegenTick = -1L;
        private static long _lastSlipstreamRegenTick = -1L;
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
            _lastNanoArmorRegenTick = -1L;
            _lastSlipstreamRegenTick = -1L;
            _lastBuffMask = 0;
        }

        /// <summary>True while an emergency-shield immunity window (应急相位盾 1.5s) is active.</summary>
        public static bool IsDamageImmune(long tick)
        {
            return tick < State.ImmuneUntilTick;
        }

        /// <summary>
        /// Live entry point for the four active v2 combat key skills. Resolves the current native snapshot, advances
        /// the shared tick state, lets Core resolve cooldown/unlock rules, and immediately re-applies native Mecha stats
        /// so timed buffs (overload / overclock) are visible at once. Never mutates the player position.
        /// </summary>
        public static (bool Activated, string Reason) TryActivateSkill(string keyNodeId)
        {
            try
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
                    AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CombatSkill] activated " + result.Reason);
                }
                return result;
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CombatSkill] activate failed: " + ex.Message);
                return (false, "error=exception");
            }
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
                case "CK-fire-4-0": return "极限射频";
                case "CK-mobility-4-0": return "矢量推进超频";
                case "CK-fire-15-0": return "日冕裁决";
                case "CK-survival-15-0": return "不灭星穹";
                default: return "主动技能";
            }
        }

        /// <summary>
        /// Compact one-line Chinese summary of the four active v2 skills: unlocked count plus every buff window
        /// currently open at the supplied native tick.
        /// </summary>
        public static string DescribeActiveStatus(CombatStatSheet sheet, long tick)
        {
            if (sheet == null || sheet.KeyFlags == null) return "已解锁主动技能 0/4；当前生效：无";

            int unlocked = 0;
            if (sheet.KeyFlags.HasExtremeRf) unlocked++;
            if (sheet.KeyFlags.HasVectorOverclock) unlocked++;
            if (sheet.KeyFlags.HasCoronaVerdict) unlocked++;
            if (sheet.KeyFlags.HasEternalVault) unlocked++;

            int active = 0;
            if (sheet.KeyFlags.HasExtremeRf && tick < State.OverloadUntilTick) active++;
            if (sheet.KeyFlags.HasVectorOverclock && tick < State.OverclockUntilTick) active++;
            if (tick < State.ImmuneUntilTick) active++;
            if (tick < State.UndyingFuryUntilTick) active++;
            if (tick < State.OrbitalDropUntilTick) active++;

            return "已解锁主动技能 " + unlocked + "/4；当前生效：" + (active == 0 ? "无" : active + "项");
        }

        /// <summary>
        /// Per-frame tick update. Samples live state, drives the passive regen loops, and returns true when an active
        /// buff window (including immunity) started or ended, so the caller recomputes native stats.
        /// </summary>
        public static bool Tick(Mecha mecha, CombatStatSheet sheet, long time)
        {
            if (mecha == null || sheet == null) return false;

            State.CurrentTick = time;
            SampleLiveState(mecha, time);

            EffectiveCombatKeyBonuses bonuses = CombatKeyEffects.Evaluate(sheet, State);

            // 活性纳米躯体 (CK-survival-8-1): out-of-combat HP regeneration.
            TickNanoArmorRegen(mecha, bonuses, time);

            // 曲率滑流 (CK-mobility-8-1): core + shield regen while flying.
            TickSlipstreamRegen(mecha, bonuses, time);

            int mask = ActiveBuffMask(State);
            bool changed = mask != _lastBuffMask;
            _lastBuffMask = mask;
            return changed;
        }

        // ------------------------------------------------------------------------------------------------
        // Live state sampling
        // ------------------------------------------------------------------------------------------------

        private static void SampleLiveState(Mecha mecha, long time)
        {
            try
            {
                State.CurrentHpRatio = Clamp01(mecha.hpMax > 0 ? (double)mecha.hp / mecha.hpMax : 1.0);
                State.CurrentCoreEnergyRatio = Clamp01(mecha.coreEnergyCap > 0.0 ? mecha.coreEnergy / mecha.coreEnergyCap : 1.0);
                State.CurrentCoreEnergy = mecha.coreEnergy;
                State.IdleConstructionDrones = mecha.constructionModule == null ? 0 : mecha.constructionModule.droneIdleCount;
                State.ActiveFleetCount = (mecha.groundCombatModule == null ? 0 : mecha.groundCombatModule.fleetCount)
                    + (mecha.spaceCombatModule == null ? 0 : mecha.spaceCombatModule.fleetCount);
                State.LiveSpeedMetersPerSec = SampleLiveSpeed();
                State.DysonPowerWatts = SampleDysonPowerWatts();
                State.StarResonanceTier = SampleStarResonanceTier();
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CombatKeys] live sampling failed: " + ex.Message);
            }
        }

        private static double SampleLiveSpeed()
        {
            try
            {
                Player player = GameMain.mainPlayer;
                if (player == null) return 0.0;
                VectorLF3 v = player.uVelocity;
                double mag = Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
                return double.IsNaN(mag) || double.IsInfinity(mag) ? 0.0 : mag;
            }
            catch (Exception)
            {
                return 0.0;
            }
        }

        private static double SampleDysonPowerWatts()
        {
            try
            {
                StarData star = GameMain.localStar;
                if (star == null || GameMain.data == null || GameMain.data.dysonSpheres == null) return 0.0;
                if (star.index < 0 || star.index >= GameMain.data.dysonSpheres.Length) return 0.0;
                DysonSphere sphere = GameMain.data.dysonSpheres[star.index];
                if (sphere == null) return 0.0;
                return sphere.energyGenCurrentTick * 60.0;
            }
            catch (Exception)
            {
                return 0.0;
            }
        }

        private static int SampleStarResonanceTier()
        {
            try
            {
                StarData star = GameMain.localStar;
                if (star == null) return 1;
                if (star.type == EStarType.BlackHole) return 3;
                if (GameMain.data != null && GameMain.data.dysonSpheres != null
                    && star.index >= 0 && star.index < GameMain.data.dysonSpheres.Length)
                {
                    DysonSphere sphere = GameMain.data.dysonSpheres[star.index];
                    if (sphere != null && sphere.energyGenCurrentTick > 0L) return 2;
                }
                return 1;
            }
            catch (Exception)
            {
                return 1;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Passive regen loops
        // ------------------------------------------------------------------------------------------------

        private static void TickNanoArmorRegen(Mecha mecha, EffectiveCombatKeyBonuses bonuses, long time)
        {
            double pctPerSec = bonuses.OutOfCombatHpRegenPctPerSec;
            if (pctPerSec <= 0.0) return;
            if (time - State.LastHitTick < NanoArmorOutOfCombatDelayTicks) return;

            if (_lastNanoArmorRegenTick < 0L || time - _lastNanoArmorRegenTick >= NanoArmorRegenIntervalTicks)
            {
                _lastNanoArmorRegenTick = time;
                try
                {
                    if (mecha.hpMax > 0 && mecha.hp > 0 && mecha.hp < mecha.hpMax)
                    {
                        int heal = (int)Math.Round(mecha.hpMax * pctPerSec / 100.0, MidpointRounding.AwayFromZero);
                        if (heal < 1) heal = 1;
                        long next = (long)mecha.hp + heal;
                        mecha.hp = next >= mecha.hpMax ? mecha.hpMax : (int)next;
                    }
                }
                catch (Exception ex)
                {
                    AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CombatKeys] nano regen failed: " + ex.Message);
                }
            }
        }

        private static void TickSlipstreamRegen(Mecha mecha, EffectiveCombatKeyBonuses bonuses, long time)
        {
            double pctPerSec = bonuses.SlipstreamRegenPctPerSec;
            if (pctPerSec <= 0.0) return;

            if (_lastSlipstreamRegenTick < 0L || time - _lastSlipstreamRegenTick >= SlipstreamRegenIntervalTicks)
            {
                _lastSlipstreamRegenTick = time;
                try
                {
                    double add = mecha.coreEnergyCap * pctPerSec / 100.0;
                    if (add > 0.0)
                    {
                        double next = mecha.coreEnergy + add;
                        if (double.IsNaN(next) || double.IsInfinity(next)) next = mecha.coreEnergyCap;
                        if (next > mecha.coreEnergyCap) next = mecha.coreEnergyCap;
                        if (next > mecha.coreEnergy) mecha.coreEnergy = next;
                    }
                }
                catch (Exception ex)
                {
                    AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CombatKeys] slipstream regen failed: " + ex.Message);
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Reactive hooks (called from CombatPatches). All mutating state lives in CombatKeyRuntimeState.
        // ------------------------------------------------------------------------------------------------

        /// <summary>Main-cannon hit: meltdown stacks (CK-fire-12-0) and corona verdict counter (CK-fire-15-0).</summary>
        public static void OnMainCannonHit(CombatStatSheet sheet, long targetId)
        {
            if (sheet == null || sheet.KeyFlags == null) return;
            long now = State.CurrentTick;

            if (sheet.KeyFlags.HasMeltdownPierce)
            {
                if (State.MeltdownTargetId != targetId)
                {
                    State.MeltdownTargetId = targetId;
                    State.MeltdownStacks = 0;
                }
                EffectiveCombatKeyBonuses b = CombatKeyEffects.Evaluate(sheet, State);
                int cap = b.MeltdownMaxStacks + sheet.MeltdownExtraMaxStacks;
                if (cap < 1) cap = 1;
                if (State.MeltdownStacks < cap) State.MeltdownStacks++;
            }

            if (sheet.KeyFlags.HasCoronaVerdict)
            {
                if (State.CoronaHitCounter < int.MaxValue) State.CoronaHitCounter++;
            }
        }

        /// <summary>Secondary fire: symphony chain ramp (CK-fire-12-1) and corona verdict counter (CK-fire-15-0).</summary>
        public static void OnSecondaryFire(CombatStatSheet sheet)
        {
            if (sheet == null || sheet.KeyFlags == null) return;

            if (sheet.KeyFlags.HasSymphonyChain)
            {
                EffectiveCombatKeyBonuses b = CombatKeyEffects.Evaluate(sheet, State);
                int cap = b.SymphonyMaxStacks + sheet.SymphonyExtraMaxStacks;
                if (cap < 1) cap = 1;
                if (State.SymphonyFireStacks < cap) State.SymphonyFireStacks++;
            }

            if (sheet.KeyFlags.HasCoronaVerdict)
            {
                if (State.CoronaHitCounter < int.MaxValue) State.CoronaHitCounter++;
            }
        }

        /// <summary>Damage taken: war-intent stacks (CK-survival-12-1) and emergency shield bookkeeping.</summary>
        public static void OnDamageTaken(CombatStatSheet sheet)
        {
            if (sheet == null || sheet.KeyFlags == null || !sheet.KeyFlags.HasTitanReactiveArmor) return;
            long now = State.CurrentTick;
            if (State.WarIntentStacks > 0 && now >= State.WarIntentExpireTick)
            {
                State.WarIntentStacks = 0;
            }
            EffectiveCombatKeyBonuses b = CombatKeyEffects.Evaluate(sheet, State);
            int cap = b.WarIntentMaxStacks + sheet.WarIntentExtraStacks;
            if (cap < 1) cap = 1;
            if (State.WarIntentStacks < cap) State.WarIntentStacks++;
            long durationTicks = (b.WarIntentMaxStacks > 0 ? 600L : 600L) + sheet.WarIntentExtraDurationSec * 60L;
            State.WarIntentExpireTick = now + durationTicks;
        }

        /// <summary>Shield absorb: nova accumulator (CK-survival-12-0) and prism energy (handled in CombatPatches).</summary>
        public static void OnShieldAbsorbed(CombatStatSheet sheet, long absorbed)
        {
            if (sheet == null || sheet.KeyFlags == null || absorbed <= 0L) return;
            if (!sheet.KeyFlags.HasNovaOverloadShield) return;
            State.ShieldAbsorbedAccumulator += absorbed;
            State.RecentShieldAbsorbDamage += absorbed;
        }

        /// <summary>Elite/boss hit: nano leech (CK-survival-8-1).</summary>
        public static void OnEliteHit(CombatStatSheet sheet, Mecha mecha)
        {
            if (sheet == null || mecha == null) return;
            EffectiveCombatKeyBonuses b = CombatKeyEffects.Evaluate(sheet, State);
            double pct = b.EliteHitHpLeechPct;
            if (pct <= 0.0) return;
            try
            {
                if (mecha.hpMax > 0 && mecha.hp > 0 && mecha.hp < mecha.hpMax)
                {
                    int heal = (int)Math.Round(mecha.hpMax * pct / 100.0, MidpointRounding.AwayFromZero);
                    if (heal < 1) heal = 1;
                    long next = (long)mecha.hp + heal;
                    mecha.hp = next >= mecha.hpMax ? mecha.hpMax : (int)next;
                }
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CombatKeys] elite leech failed: " + ex.Message);
            }
        }

        /// <summary>Kill hook: overload extension (CK-fire-4-0), nano leech (CK-survival-8-1).</summary>
        public static void OnKill(CombatStatSheet sheet, Mecha mecha, bool eliteOrBoss)
        {
            if (sheet == null || sheet.KeyFlags == null) return;
            if (sheet.KeyFlags.HasExtremeRf) CombatKeyEffects.OnOverloadKill(sheet, State);

            if (mecha != null)
            {
                EffectiveCombatKeyBonuses b = CombatKeyEffects.Evaluate(sheet, State);
                double pct = b.KillHpLeechPct;
                if (pct > 0.0)
                {
                    try
                    {
                        if (mecha.hpMax > 0 && mecha.hp > 0 && mecha.hp < mecha.hpMax)
                        {
                            int heal = (int)Math.Round(mecha.hpMax * pct / 100.0, MidpointRounding.AwayFromZero);
                            if (heal < 1) heal = 1;
                            long next = (long)mecha.hp + heal;
                            mecha.hp = next >= mecha.hpMax ? mecha.hpMax : (int)next;
                        }
                    }
                    catch (Exception ex)
                    {
                        AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [CombatKeys] kill leech failed: " + ex.Message);
                    }
                }
            }
        }

        private static int ActiveBuffMask(CombatKeyRuntimeState state)
        {
            long now = state.CurrentTick;
            int mask = 0;
            if (now < state.OverloadUntilTick) mask |= 1;
            if (now < state.OverclockUntilTick) mask |= 2;
            if (now < state.ImmortalDomeActiveUntilTick) mask |= 4;
            if (now < state.UndyingFuryUntilTick) mask |= 8;
            if (now < state.OrbitalDropUntilTick) mask |= 16;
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
