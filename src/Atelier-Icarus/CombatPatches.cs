using System;
using System.IO;
using System.Reflection;
using AtelierIcarus.Core;
using HarmonyLib;

namespace AtelierIcarus
{
    /// <summary>
    /// Event-driven Harmony hooks for the five-slot combat layer. The hooks never recompute the full stat sheet per
    /// frame: MechaStatBridge applies stats only when the native snapshot revision changes or on an explicit gear
    /// transaction. GameTick only maintains the virtual secondary magazine and the throttled auto-pickup marks.
    /// </summary>
    public static class CombatPatches
    {
        private static readonly object Gate = new object();
        private static Harmony _harmony;
        private static bool _installed;
        private static MethodBase[] _targets;

        public static bool Installed { get { return _installed; } }

        // Live-combat telemetry for the RealDarkFogCombatSelfTest. These only count real Mecha hook invocations
        // (never self-test injections): reset before a live window and read afterwards.
        public static long RealShieldResistHits;
        public static long RealShieldAbsorbedTotal;
        public static long RealTakeDamageHits;
        public static long RealDamageReducedTotal;
        public static long RealLethalPreventions;
        public static long RealVirtualAmmoSuppressed;

        public static void ResetTelemetry()
        {
            System.Threading.Interlocked.Exchange(ref RealShieldResistHits, 0L);
            System.Threading.Interlocked.Exchange(ref RealShieldAbsorbedTotal, 0L);
            System.Threading.Interlocked.Exchange(ref RealTakeDamageHits, 0L);
            System.Threading.Interlocked.Exchange(ref RealDamageReducedTotal, 0L);
            System.Threading.Interlocked.Exchange(ref RealLethalPreventions, 0L);
            System.Threading.Interlocked.Exchange(ref RealVirtualAmmoSuppressed, 0L);
        }

        /// <summary>Installs with a dedicated Harmony instance owned by the combat patch layer.</summary>
        public static void Install()
        {
            Install(null);
        }

        /// <summary>Explicit installation entry. When a Harmony instance is supplied it is used for these patches.</summary>
        public static void Install(Harmony harmony)
        {
            lock (Gate)
            {
                if (_installed) return;
                Harmony h = harmony ?? new Harmony(AtelierIcarusPlugin.PluginGuid + ".combat");

                MethodInfo export = Require(typeof(Mecha), "Export", new[] { typeof(BinaryWriter) });
                MethodInfo import = Require(typeof(Mecha), "Import", new[] { typeof(BinaryReader) });
                MethodInfo shieldRef = Require(typeof(Mecha), "EnergyShieldResist", new[] { typeof(int).MakeByRefType() });
                MethodInfo shieldOut = Require(typeof(Mecha), "EnergyShieldResist", new[] { typeof(int).MakeByRefType(), typeof(int).MakeByRefType() });
                MethodInfo takeDamage = Require(typeof(Mecha), "TakeDamage", new[] { typeof(int) });
                MethodInfo gameTick = Require(typeof(Mecha), "GameTick", new[] { typeof(long), typeof(float) });
                MethodInfo loadAmmo = Require(typeof(Mecha), "LoadAmmo", new[] { typeof(bool) });

                MethodBase[] targets = new MethodBase[] { export, import, shieldRef, shieldOut, takeDamage, gameTick, loadAmmo };
                try
                {
                    h.Patch(export, prefix: Hm(nameof(ExportPrefix)), postfix: Hm(nameof(ExportPostfix)));
                    h.Patch(import, postfix: Hm(nameof(ImportPostfix)));
                    h.Patch(shieldRef, prefix: Hm(nameof(EnergyShieldResistPrefix)));
                    h.Patch(shieldOut, prefix: Hm(nameof(EnergyShieldResistOutPrefix)));
                    h.Patch(takeDamage, prefix: Hm(nameof(TakeDamagePrefix)));
                    h.Patch(gameTick, postfix: Hm(nameof(GameTickPostfix)));
                    h.Patch(loadAmmo, prefix: Hm(nameof(LoadAmmoPrefix)));
                }
                catch
                {
                    for (int i = 0; i < targets.Length; i++)
                    {
                        if (targets[i] != null) h.Unpatch(targets[i], HarmonyPatchType.All, h.Id);
                    }
                    throw;
                }

                _harmony = h;
                _targets = targets;
                _installed = true;
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CombatPatches] INSTALLED methods=" + targets.Length
                    + ";handlers=8;Export=prefix+postfix;Import=postfix;EnergyShieldResist=2overloads(prefix);TakeDamage=prefix;GameTick=postfix;LoadAmmo=prefix"
                    + ";shieldVia=Mecha.EnergyShieldResist(SkillSystem delegates);warpStorage=false");
            }
        }

        /// <summary>Removes only the patches installed by this class from the Harmony instance used at install time.</summary>
        public static void Uninstall()
        {
            lock (Gate)
            {
                if (!_installed || _harmony == null) return;
                try
                {
                    if (_targets != null)
                    {
                        for (int i = 0; i < _targets.Length; i++)
                        {
                            if (_targets[i] != null) _harmony.Unpatch(_targets[i], HarmonyPatchType.All, _harmony.Id);
                        }
                    }
                }
                finally
                {
                    _targets = null;
                    _harmony = null;
                    _installed = false;
                }
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CombatPatches] UNINSTALLED");
            }
        }

        private static MethodInfo Require(Type type, string name, Type[] parameters)
        {
            MethodInfo method = AccessTools.Method(type, name, parameters);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            return method;
        }

        private static HarmonyMethod Hm(string name)
        {
            MethodInfo method = AccessTools.Method(typeof(CombatPatches), name);
            if (method == null) throw new MissingMethodException(typeof(CombatPatches).FullName, name);
            return new HarmonyMethod(method);
        }

        // ------------------------------------------------------------------------------------------------
        // Mecha.Export / Mecha.Import: native serialization must only see the clean baseline.
        // ------------------------------------------------------------------------------------------------

        public static void ExportPrefix(Mecha __instance)
        {
            if (__instance != null) MechaStatBridge.RestoreBaseline(__instance);
        }

        public static void ExportPostfix(Mecha __instance)
        {
            if (__instance != null) MechaStatBridge.ApplyCurrent(__instance);
        }

        public static void ImportPostfix(Mecha __instance)
        {
            if (__instance != null) MechaStatBridge.OnMechaImported(__instance);
        }

        // ------------------------------------------------------------------------------------------------
        // Mecha.EnergyShieldResist: the SkillSystem wrappers delegate here after adding hatred, so this is the
        // minimal takeover that also covers the direct environment-damage overload.
        // ------------------------------------------------------------------------------------------------

        public static bool EnergyShieldResistPrefix(Mecha __instance, ref int damage, ref bool __result)
        {
            if (__instance == null || __instance.player == null) return true;
            // Enemy attacks can run before Mecha.GameTick in the same frame; sync the tick first so the
            // immunity/buff windows and shield-break checks never see last frame's tick.
            CombatKeyRuntime.State.CurrentTick = GameMain.gameTick;
            if (CombatKeyRuntime.IsDamageImmune(GameMain.gameTick))
            {
                damage = 0;
                __result = true;
                return false;
            }
            if (__instance.player.invincible) return true; // let native preserve its exact invincible behavior
            CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
            EffectiveCombatKeyBonuses keyBonuses = CombatKeyEffects.Evaluate(stats, CombatKeyRuntime.State);
            double absorption = GetShieldAbsorption(stats, keyBonuses);
            if (absorption <= 0.0) return true;
            if (__instance.energyShieldEnergy <= 0L) return true;
            if (damage <= 0) return true;

            lock (__instance)
            {
                ApplyShieldAbsorption(__instance, ref damage, absorption, true, stats);
                __result = __instance.energyShieldEnergy > 0L;
            }
            return false;
        }

        public static bool EnergyShieldResistOutPrefix(Mecha __instance, ref int damage, ref int resist, ref bool __result)
        {
            if (__instance == null || __instance.player == null) return true;
            // See EnergyShieldResistPrefix: enemy damage may tick before Mecha.GameTick in the same frame.
            CombatKeyRuntime.State.CurrentTick = GameMain.gameTick;
            if (CombatKeyRuntime.IsDamageImmune(GameMain.gameTick))
            {
                damage = 0;
                __result = true;
                return false;
            }
            if (__instance.player.invincible) return true;
            CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
            EffectiveCombatKeyBonuses keyBonuses = CombatKeyEffects.Evaluate(stats, CombatKeyRuntime.State);
            double absorption = GetShieldAbsorption(stats, keyBonuses);
            if (absorption <= 0.0) return true;
            if (__instance.energyShieldEnergy <= 0L) return true;
            if (damage <= 0) return true;

            lock (__instance)
            {
                long absorbed = ApplyShieldAbsorption(__instance, ref damage, absorption, false, stats);
                resist = absorbed > int.MaxValue ? int.MaxValue : (int)absorbed;
                __result = __instance.energyShieldEnergy > 0L;
            }
            return false;
        }

        private static long ApplyShieldAbsorption(Mecha mecha, ref int damage, double absorption, bool playAudio, CombatStatSheet stats)
        {
            System.Threading.Interlocked.Increment(ref RealShieldResistHits);
            long rate = mecha.energyShieldEnergyRate;
            if (rate < 0L) rate = 0L;
            double wanted = Math.Floor(damage * absorption);
            long want = wanted <= 0.0 ? 0L : wanted >= long.MaxValue ? long.MaxValue : (long)wanted;
            if (want > damage) want = damage;
            // rate == 0 is the free-recharge key state: shield points cost no core energy and do not deplete.
            long available = rate <= 0L ? long.MaxValue : mecha.energyShieldEnergy / rate;
            long absorbed = want < available ? want : available;
            if (absorbed < 0L) absorbed = 0L;

            if (absorbed > 0L && rate > 0L) mecha.energyShieldEnergy -= absorbed * rate;
            if (absorbed > 0L) System.Threading.Interlocked.Add(ref RealShieldAbsorbedTotal, absorbed);
            mecha.MarkShieldResist(damage);
            damage -= (int)absorbed;

            if (absorbed > 0L && stats != null)
            {
                long prismEnergy = CombatKeyEffects.ComputeShieldPrismEnergy(stats, absorbed, rate);
                if (prismEnergy > 0L && mecha.coreEnergyCap > 0.0)
                {
                    double nextEnergy = mecha.coreEnergy + prismEnergy;
                    if (nextEnergy > mecha.coreEnergyCap) nextEnergy = mecha.coreEnergyCap;
                    if (nextEnergy > mecha.coreEnergy) mecha.coreEnergy = nextEnergy;
                }
            }

            if (rate > 0L && mecha.energyShieldEnergy < rate)
            {
                mecha.energyShieldEnergy = 0L;
                bool restored = false;
                if (stats != null)
                {
                    var shieldBreak = CombatKeyEffects.OnShieldBroken(stats, CombatKeyRuntime.State, mecha.energyShieldCapacity);
                    if (shieldBreak.Triggered && shieldBreak.RestoredShieldEnergy > 0L)
                    {
                        long restoredEnergy = shieldBreak.RestoredShieldEnergy;
                        if (mecha.energyShieldCapacity > 0L && restoredEnergy > mecha.energyShieldCapacity)
                            restoredEnergy = mecha.energyShieldCapacity;
                        mecha.energyShieldEnergy = restoredEnergy;
                        restored = true;
                    }
                }
                if (!restored && mecha.energyShieldRecoverCD < 150) mecha.energyShieldRecoverCD = 150;
            }
            if (playAudio && absorbed >= 0L)
            {
                try
                {
                    mecha.gameData.spaceSector.skillSystem.audio.AddPlayerAudio(405, 0.7f, mecha.skillTargetLCenter, 1);
                }
                catch (Exception)
                {
                }
            }
            return absorbed;
        }

        private static double GetShieldAbsorption(CombatStatSheet stats, EffectiveCombatKeyBonuses keyBonuses)
        {
            if (stats == null) return 0.0;
            bool shieldTalent = stats.ShieldAbsorptionPct > 0
                || stats.ShieldCapacityPct > 0
                || stats.ShieldRechargePct != 0
                || stats.ShieldTreeAbsorptionPct > 0
                || stats.ShieldTreeCapacityPct > 0
                || stats.ShieldTreeRechargePct != 0
                || stats.ShieldRadiusPct > 0
                || stats.ShieldRechargeDelayReductionPct > 0
                || stats.ShieldBurstDamagePct > 0
                || stats.ShieldReflectPct > 0
                || stats.ShieldBreakExplosionPct > 0
                || stats.ShieldBreakRechargeSeconds > 0
                || stats.HasEmergencyShield
                || stats.HasPhaseShield
                || stats.HasAbsoluteBulwark
                || stats.HasEternalBulwark
                || stats.HasShieldPrism
                || stats.HasMyriadMachines;
            if (!stats.HasShieldGear && !shieldTalent) return 0.0;

            int effectivePct = keyBonuses != null
                ? keyBonuses.EffectiveShieldAbsorptionPct(stats)
                : stats.ShieldAbsorptionPct;
            double absorption = effectivePct / 100.0;
            if (absorption < 0.60) absorption = 0.60;
            if (absorption > 0.95) absorption = 0.95;
            return absorption;
        }

        // ------------------------------------------------------------------------------------------------
        // Mecha.TakeDamage: static armor damage reduction. Uses a damage floor of 1.
        // ------------------------------------------------------------------------------------------------

        public static void TakeDamagePrefix(Mecha __instance, ref int damage)
        {
            if (__instance == null || damage <= 0) return;

            System.Threading.Interlocked.Increment(ref RealTakeDamageHits);
            CombatKeyRuntime.State.CurrentTick = GameMain.gameTick;
            CombatKeyRuntime.State.LastHitTick = GameMain.gameTick;
            if (CombatKeyRuntime.IsDamageImmune(GameMain.gameTick))
            {
                System.Threading.Interlocked.Add(ref RealDamageReducedTotal, damage);
                damage = 0;
                return;
            }

            CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
            if (stats == null) return;

            CombatKeyRuntime.State.CurrentHpRatio = __instance.hpMax > 0
                ? (double)__instance.hp / __instance.hpMax
                : 1.0;
            EffectiveCombatKeyBonuses keyBonuses = CombatKeyEffects.Evaluate(stats, CombatKeyRuntime.State);
            int drPct = keyBonuses.EffectiveDamageReductionPct(stats);
            if (drPct > 0)
            {
                int before = damage;
                int reduced = (int)(damage * (1.0 - drPct / 100.0));
                if (reduced < 1) reduced = 1;
                if (reduced < before) System.Threading.Interlocked.Add(ref RealDamageReducedTotal, before - reduced);
                damage = reduced;
            }

            if (__instance.hp - damage <= 0)
            {
                var prevention = CombatKeyEffects.ResolveLethalPrevention(
                    stats, CombatKeyRuntime.State, __instance.hp, __instance.hpMax, damage);
                if (prevention.Prevented)
                {
                    System.Threading.Interlocked.Increment(ref RealLethalPreventions);
                    System.Threading.Interlocked.Add(ref RealDamageReducedTotal, damage);
                    __instance.hp = Math.Max(1, prevention.HealToHp);
                    damage = 0;
                    AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [CombatKeys] lethal prevented trigger="
                        + prevention.TriggerKey);
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Mecha.GameTick: event-driven recompute check + virtual magazine + throttled auto-pickup.
        // ------------------------------------------------------------------------------------------------

        public static void GameTickPostfix(Mecha __instance, long time, float dt)
        {
            if (__instance != null) MechaStatBridge.OnGameTick(__instance, time);
        }

        // ------------------------------------------------------------------------------------------------
        // Mecha.LoadAmmo: when secondary weapons are active, never let native reload consume real ammo.
        // ------------------------------------------------------------------------------------------------

        public static bool LoadAmmoPrefix(Mecha __instance)
        {
            if (__instance == null) return true;
            if (!MechaStatBridge.ShouldSuppressNativeAmmoReload) return true;
            System.Threading.Interlocked.Increment(ref RealVirtualAmmoSuppressed);
            MechaStatBridge.EnsureVirtualAmmoForActive(__instance);
            return false;
        }
    }
}
