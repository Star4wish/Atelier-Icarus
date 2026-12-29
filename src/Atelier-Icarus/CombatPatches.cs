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
            if (__instance.player.invincible) return true; // let native preserve its exact invincible behavior
            double absorption = GetShieldAbsorption(AtelierNativeTalentSnapshot.CombatStats);
            if (absorption <= 0.0) return true;
            if (__instance.energyShieldEnergy <= 0L || __instance.energyShieldEnergyRate <= 0L) return true;
            if (damage <= 0) return true;

            lock (__instance)
            {
                ApplyShieldAbsorption(__instance, ref damage, absorption, true);
                __result = __instance.energyShieldEnergy > 0L;
            }
            return false;
        }

        public static bool EnergyShieldResistOutPrefix(Mecha __instance, ref int damage, ref int resist, ref bool __result)
        {
            if (__instance == null || __instance.player == null) return true;
            if (__instance.player.invincible) return true;
            double absorption = GetShieldAbsorption(AtelierNativeTalentSnapshot.CombatStats);
            if (absorption <= 0.0) return true;
            if (__instance.energyShieldEnergy <= 0L || __instance.energyShieldEnergyRate <= 0L) return true;
            if (damage <= 0) return true;

            lock (__instance)
            {
                long absorbed = ApplyShieldAbsorption(__instance, ref damage, absorption, false);
                resist = absorbed > int.MaxValue ? int.MaxValue : (int)absorbed;
                __result = __instance.energyShieldEnergy > 0L;
            }
            return false;
        }

        private static long ApplyShieldAbsorption(Mecha mecha, ref int damage, double absorption, bool playAudio)
        {
            long rate = mecha.energyShieldEnergyRate;
            double wanted = Math.Floor(damage * absorption);
            long want = wanted <= 0.0 ? 0L : wanted >= long.MaxValue ? long.MaxValue : (long)wanted;
            if (want > damage) want = damage;
            long available = rate <= 0L ? 0L : mecha.energyShieldEnergy / rate;
            long absorbed = want < available ? want : available;
            if (absorbed < 0L) absorbed = 0L;

            if (absorbed > 0L) mecha.energyShieldEnergy -= absorbed * rate;
            mecha.MarkShieldResist(damage);
            damage -= (int)absorbed;
            if (mecha.energyShieldEnergy < rate)
            {
                mecha.energyShieldEnergy = 0L;
                if (mecha.energyShieldRecoverCD < 150) mecha.energyShieldRecoverCD = 150;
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

        private static double GetShieldAbsorption(CombatStatSheet stats)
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

            double absorption = stats.ShieldAbsorption;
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
            CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
            if (stats == null) return;
            double reduction = stats.DamageReduction;
            if (reduction <= 0.0) return;
            int reduced = (int)(damage * (1.0 - reduction));
            if (reduced < 1) reduced = 1;
            damage = reduced;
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
            MechaStatBridge.EnsureVirtualAmmoForActive(__instance);
            return false;
        }
    }
}
