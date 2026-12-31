using System;
using AtelierIcarus.Core;
using UnityEngine;

namespace AtelierIcarus
{
    /// <summary>
    /// Baseline-safe writeback for the few native Mecha stat fields that the combat/talent layer can alter.
    /// Clean <c>Mecha</c> values are captured before the first modification, always recomputed from that
    /// baseline, restored while the game serializes <c>Mecha</c>, and re-applied afterwards. Native research
    /// upgrades are folded back into the baseline by an event-driven drift step so research is never overwritten.
    /// </summary>
    public static class MechaStatBridge
    {
        private sealed class MechaStats
        {
            public int LaserLocalDamage;
            public int LaserSpaceDamage;
            public float LaserLocalAttackRange;
            public float LaserSpaceAttackRange;
            public int LaserLocalEnergyCost;
            public int LaserSpaceEnergyCost;
            public int LaserLocalInterval;
            public int LaserSpaceInterval;
            public long LaserEnergyCapacity;

            public float BulletLocalAttackRange;
            public float BulletSpaceAttackRange;
            public int BulletEnergyCost;
            public float BulletDamageScale;
            public int BulletROF;
            public float CannonLocalAttackRange;
            public float CannonSpaceAttackRange;
            public int CannonEnergyCost;
            public float CannonDamageScale;
            public int CannonROF;
            public float PlasmaLocalAttackRange;
            public float PlasmaSpaceAttackRange;
            public int PlasmaEnergyCost;
            public float PlasmaDamageScale;
            public int PlasmaROF;
            public float MissileLocalAttackRange;
            public float MissileSpaceAttackRange;
            public int MissileEnergyCost;
            public float MissileDamageScale;
            public int MissileROF;

            public long EnergyShieldCapacity;
            public float EnergyShieldRadius;
            public float EnergyShieldRechargeSpeed;
            public long EnergyShieldEnergyRate;
            /// <summary>Native Mecha.coreEnergyCap is a double; keep the exact value for byte-clean export/import.</summary>
            public double CoreEnergyCap;
            public int HpMax;
            public int HpMaxUpgrade;
            public float WalkSpeed;
            public float MaxSailSpeed;
            public float MaxWarpSpeed;
            public double WalkPower;
            public double JumpEnergy;
            public double ThrustPowerPerAcc;
            public double WarpKeepingPowerPerSpeed;
            public double WarpStartPowerPerSpeed;
            public int ConstructionDroneCount;
        }

        private sealed class VirtualAmmoState
        {
            public int SelectSlot;
            public int SelectSlotState;
            public int ItemId;
            public int Inc;
            public int BulletCount;
            public bool AutoReplenishAmmo;
        }

        private static readonly object Gate = new object();
        private static Mecha _baselineMecha;
        private static MechaStats _baseline;
        private static MechaStats _lastApplied;
        private static VirtualAmmoState _virtualBaseline;
        private static bool _virtualAmmoApplied;
        private static bool _fieldsRestoredForExport;
        private static int _appliedRevision = -1;
        private static long _lastAutoPickupTick = long.MinValue;
        private static int _fallbackAmmoItemId;
        private static bool _fallbackAmmoResolved;
        private static bool _virtualAmmoUnavailableLogged;

        // ------------------------------------------------------------------------------------------------
        // Public contract
        // ------------------------------------------------------------------------------------------------

        /// <summary>Clears the clean baseline and restores the current player Mecha before clearing when possible.</summary>
        public static void ResetBaseline()
        {
            lock (Gate)
            {
                try
                {
                    Mecha current = GameMain.mainPlayer == null ? null : GameMain.mainPlayer.mecha;
                    if (current != null && _baseline != null && ReferenceEquals(current, _baselineMecha))
                    {
                        WriteBaseline(current, _baseline);
                        if (_virtualAmmoApplied) WriteVirtualAmmo(current, _virtualBaseline);
                    }
                }
                catch (Exception ex)
                {
                    Log("reset-restore failed: " + ex.Message);
                }

                ClearBaselineStorage();
                CombatKeyRuntime.Reset();
                _lastAutoPickupTick = long.MinValue;
                Log("baseline reset");
            }
        }

        /// <summary>Captures a clean baseline exactly once for the given Mecha instance.</summary>
        public static void CaptureBaselineIfNeeded(Mecha mecha)
        {
            lock (Gate)
            {
                CaptureBaselineLocked(mecha);
            }
        }

        /// <summary>
        /// Restores all native fields modified by this bridge. Called from the <c>Mecha.Export</c> prefix so a
        /// native save never contains plugin/gear modifications. Native research drift is folded into the
        /// baseline first; the save still contains only clean native values.
        /// </summary>
        public static void RestoreBaseline(Mecha mecha)
        {
            lock (Gate)
            {
                if (mecha == null || _baseline == null || !ReferenceEquals(mecha, _baselineMecha)) return;
                if (!_fieldsRestoredForExport) FoldNativeDrift(mecha);
                WriteBaseline(mecha, _baseline);
                if (_virtualAmmoApplied)
                {
                    WriteVirtualAmmo(mecha, _virtualBaseline);
                    _virtualAmmoApplied = false;
                }
                _fieldsRestoredForExport = true;
            }
        }

        /// <summary>Re-applies current CombatStats immediately. Used explicitly after a successful gear change or import.</summary>
        public static void Recompute(Mecha mecha)
        {
            lock (Gate)
            {
                if (mecha == null || DSPGame.IsMenuDemo) return;
                CaptureBaselineLocked(mecha);
                if (_baseline == null || !ReferenceEquals(_baselineMecha, mecha)) return;

                if (!_fieldsRestoredForExport) FoldNativeDrift(mecha);
                CombatStatSheet stats = CurrentStats();
                WriteStats(mecha, _baseline);
                _lastApplied = CaptureStats(mecha);
                _fieldsRestoredForExport = false;
                _appliedRevision = AtelierNativeTalentSnapshot.Revision;
                UpdateVirtualAmmo(mecha, stats);
            }
        }

        /// <summary>Re-applies the already-known baseline without a drift detection pass. Used by export postfix.</summary>
        public static void ApplyCurrent(Mecha mecha)
        {
            lock (Gate)
            {
                if (mecha == null || DSPGame.IsMenuDemo) return;
                CaptureBaselineLocked(mecha);
                if (_baseline == null || !ReferenceEquals(_baselineMecha, mecha)) return;

                CombatStatSheet stats = CurrentStats();
                WriteStats(mecha, _baseline);
                _lastApplied = CaptureStats(mecha);
                _fieldsRestoredForExport = false;
                _appliedRevision = AtelierNativeTalentSnapshot.Revision;
                UpdateVirtualAmmo(mecha, stats);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Harmony-side lifecycle helpers (Mecha.Export / Mecha.Import / Mecha.GameTick)
        // ------------------------------------------------------------------------------------------------

        internal static void OnMechaImported(Mecha mecha)
        {
            if (mecha == null) return;
            lock (Gate)
            {
                ClearBaselineStorage();
                CombatKeyRuntime.Reset();
                CaptureBaselineLocked(mecha);
            }

            TryRefreshSnapshot();
            Recompute(mecha);
            Log("import baseline recaptured");
        }

        internal static void OnGameTick(Mecha mecha, long time)
        {
            if (mecha == null || DSPGame.IsMenuDemo) return;
            lock (Gate)
            {
                if (_baseline == null || !ReferenceEquals(_baselineMecha, mecha))
                {
                    if (_baseline != null) ClearBaselineStorage();
                    CaptureBaselineLocked(mecha);
                }
                if (_baseline == null || !ReferenceEquals(_baselineMecha, mecha)) return;

                if (_appliedRevision != AtelierNativeTalentSnapshot.Revision) Recompute(mecha);
                CombatStatSheet stats = CurrentStats();
                if (CombatKeyRuntime.Tick(mecha, stats, time)) Recompute(mecha);
                UpdateVirtualAmmo(mecha, stats);
                MaybeAutoPickup(mecha, stats, time);
            }
        }

        /// <summary>True when the secondary virtual-ammo path should suppress the native real-ammo reload.</summary>
        internal static bool ShouldSuppressNativeAmmoReload
        {
            get
            {
                if (DSPGame.IsMenuDemo) return false;
                CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
                return stats != null && stats.SecondaryCount > 0;
            }
        }

        /// <summary>Called by the Mecha.LoadAmmo prefix when real ammo reload must not consume inventory.</summary>
        internal static void EnsureVirtualAmmoForActive(Mecha mecha)
        {
            if (mecha == null || DSPGame.IsMenuDemo) return;
            lock (Gate)
            {
                CaptureBaselineLocked(mecha);
                if (_baseline != null && ReferenceEquals(_baselineMecha, mecha))
                {
                    CombatStatSheet stats = CurrentStats();
                    if (stats != null && stats.SecondaryCount > 0) ApplyVirtualAmmo(mecha);
                }
            }
        }

        private static void TryRefreshSnapshot()
        {
            try
            {
                if (GameMain.history != null) AtelierNativeTalentSnapshot.Refresh(GameMain.history);
            }
            catch (Exception ex)
            {
                Log("snapshot refresh on import failed: " + ex.Message);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Baseline management
        // ------------------------------------------------------------------------------------------------

        private static void CaptureBaselineLocked(Mecha mecha)
        {
            if (mecha == null || DSPGame.IsMenuDemo) return;
            if (_baseline != null && ReferenceEquals(_baselineMecha, mecha)) return;
            if (_baseline != null) ClearBaselineStorage();

            _baseline = CaptureStats(mecha);
            _virtualBaseline = CaptureVirtualAmmo(mecha);
            _baselineMecha = mecha;
            _lastApplied = null;
            _virtualAmmoApplied = false;
            _fieldsRestoredForExport = false;
            _appliedRevision = -1;
            _lastAutoPickupTick = long.MinValue;
            Log("baseline captured");
        }

        private static void ClearBaselineStorage()
        {
            _baselineMecha = null;
            _baseline = null;
            _lastApplied = null;
            _virtualBaseline = null;
            _virtualAmmoApplied = false;
            _fieldsRestoredForExport = false;
            _appliedRevision = -1;
        }

        private static CombatStatSheet CurrentStats()
        {
            CombatStatSheet stats = AtelierNativeTalentSnapshot.CombatStats;
            return stats ?? CombatStatAggregator.Neutral;
        }

        private static MechaStats CaptureStats(Mecha mecha)
        {
            return new MechaStats
            {
                LaserLocalDamage = mecha.laserLocalDamage,
                LaserSpaceDamage = mecha.laserSpaceDamage,
                LaserLocalAttackRange = mecha.laserLocalAttackRange,
                LaserSpaceAttackRange = mecha.laserSpaceAttackRange,
                LaserLocalEnergyCost = mecha.laserLocalEnergyCost,
                LaserSpaceEnergyCost = mecha.laserSpaceEnergyCost,
                LaserLocalInterval = mecha.laserLocalInterval,
                LaserSpaceInterval = mecha.laserSpaceInterval,
                LaserEnergyCapacity = mecha.laserEnergyCapacity,

                BulletLocalAttackRange = mecha.bulletLocalAttackRange,
                BulletSpaceAttackRange = mecha.bulletSpaceAttackRange,
                BulletEnergyCost = mecha.bulletEnergyCost,
                BulletDamageScale = mecha.bulletDamageScale,
                BulletROF = mecha.bulletROF,
                CannonLocalAttackRange = mecha.cannonLocalAttackRange,
                CannonSpaceAttackRange = mecha.cannonSpaceAttackRange,
                CannonEnergyCost = mecha.cannonEnergyCost,
                CannonDamageScale = mecha.cannonDamageScale,
                CannonROF = mecha.cannonROF,
                PlasmaLocalAttackRange = mecha.plasmaLocalAttackRange,
                PlasmaSpaceAttackRange = mecha.plasmaSpaceAttackRange,
                PlasmaEnergyCost = mecha.plasmaEnergyCost,
                PlasmaDamageScale = mecha.plasmaDamageScale,
                PlasmaROF = mecha.plasmaROF,
                MissileLocalAttackRange = mecha.missileLocalAttackRange,
                MissileSpaceAttackRange = mecha.missileSpaceAttackRange,
                MissileEnergyCost = mecha.missileEnergyCost,
                MissileDamageScale = mecha.missileDamageScale,
                MissileROF = mecha.missileROF,

                EnergyShieldCapacity = mecha.energyShieldCapacity,
                EnergyShieldRadius = mecha.energyShieldRadius,
                EnergyShieldRechargeSpeed = mecha.energyShieldRechargeSpeed,
                EnergyShieldEnergyRate = mecha.energyShieldEnergyRate,
                CoreEnergyCap = mecha.coreEnergyCap,
                HpMax = mecha.hpMax,
                HpMaxUpgrade = mecha.hpMaxUpgrade,
                WalkSpeed = mecha.walkSpeed,
                MaxSailSpeed = mecha.maxSailSpeed,
                MaxWarpSpeed = mecha.maxWarpSpeed,
                WalkPower = mecha.walkPower,
                JumpEnergy = mecha.jumpEnergy,
                ThrustPowerPerAcc = mecha.thrustPowerPerAcc,
                WarpKeepingPowerPerSpeed = mecha.warpKeepingPowerPerSpeed,
                WarpStartPowerPerSpeed = mecha.warpStartPowerPerSpeed,
                ConstructionDroneCount = mecha.constructionModule == null ? 0 : mecha.constructionModule.droneCount
            };
        }

        private static VirtualAmmoState CaptureVirtualAmmo(Mecha mecha)
        {
            return new VirtualAmmoState
            {
                SelectSlot = mecha.ammoSelectSlot,
                SelectSlotState = mecha.ammoSelectSlotState,
                ItemId = mecha.ammoItemId,
                Inc = mecha.ammoInc,
                BulletCount = mecha.ammoBulletCount,
                AutoReplenishAmmo = mecha.autoReplenishAmmo
            };
        }

        private static void WriteStats(Mecha mecha, MechaStats b)
        {
            CombatStatSheet stats = CurrentStats();
            EffectiveCombatKeyBonuses keys = CombatKeyEffects.Evaluate(stats, CombatKeyRuntime.State);
            double mainDamage = stats.MainCannonDamageMultiplier * keys.MainDamageMultiplier;
            double mainRange = stats.MainCannonRangeMultiplier * keys.MainRangeMultiplier;
            double mainInterval = stats.MainCannonIntervalMultiplier * keys.MainIntervalMultiplier;
            double mainCost = stats.MainCannonEnergyCostMultiplier * keys.MainEnergyCostMultiplier;
            double mainCapacity = stats.MainCannonEnergyCapacityMultiplier;
            double secondaryDamage = stats.SecondaryDamageMultiplier * keys.SecondaryDamageMultiplier;
            double secondaryRate = stats.SecondaryFireRateMultiplier * keys.SecondaryFireRateMultiplier;
            double secondaryRange = stats.SecondaryRangeMultiplier;
            double secondaryCost = stats.SecondaryEnergyCostMultiplier * keys.SecondaryEnergyCostMultiplier;

            mecha.laserLocalDamage = ScaleInt(b.LaserLocalDamage, mainDamage);
            mecha.laserSpaceDamage = ScaleInt(b.LaserSpaceDamage, mainDamage);
            mecha.laserLocalAttackRange = ScaleFloat(b.LaserLocalAttackRange, mainRange);
            mecha.laserSpaceAttackRange = ScaleFloat(b.LaserSpaceAttackRange, mainRange);
            mecha.laserLocalEnergyCost = ScaleInt(b.LaserLocalEnergyCost, mainCost);
            mecha.laserSpaceEnergyCost = ScaleInt(b.LaserSpaceEnergyCost, mainCost);
            mecha.laserLocalInterval = ScaleInt(b.LaserLocalInterval, mainInterval, 1);
            mecha.laserSpaceInterval = ScaleInt(b.LaserSpaceInterval, mainInterval, 1);
            mecha.laserEnergyCapacity = ScaleLong(b.LaserEnergyCapacity, mainCapacity);

            mecha.bulletLocalAttackRange = ScaleFloat(b.BulletLocalAttackRange, secondaryRange);
            mecha.bulletSpaceAttackRange = ScaleFloat(b.BulletSpaceAttackRange, secondaryRange);
            mecha.bulletEnergyCost = ScaleInt(b.BulletEnergyCost, secondaryCost);
            mecha.bulletDamageScale = ScaleFloat(b.BulletDamageScale, secondaryDamage);
            mecha.bulletROF = ScaleInt(b.BulletROF, secondaryRate, 1);
            mecha.cannonLocalAttackRange = ScaleFloat(b.CannonLocalAttackRange, secondaryRange);
            mecha.cannonSpaceAttackRange = ScaleFloat(b.CannonSpaceAttackRange, secondaryRange);
            mecha.cannonEnergyCost = ScaleInt(b.CannonEnergyCost, secondaryCost);
            mecha.cannonDamageScale = ScaleFloat(b.CannonDamageScale, secondaryDamage);
            mecha.cannonROF = ScaleInt(b.CannonROF, secondaryRate, 1);
            mecha.plasmaLocalAttackRange = ScaleFloat(b.PlasmaLocalAttackRange, secondaryRange);
            mecha.plasmaSpaceAttackRange = ScaleFloat(b.PlasmaSpaceAttackRange, secondaryRange);
            mecha.plasmaEnergyCost = ScaleInt(b.PlasmaEnergyCost, secondaryCost);
            mecha.plasmaDamageScale = ScaleFloat(b.PlasmaDamageScale, secondaryDamage);
            mecha.plasmaROF = ScaleInt(b.PlasmaROF, secondaryRate, 1);
            mecha.missileLocalAttackRange = ScaleFloat(b.MissileLocalAttackRange, secondaryRange);
            mecha.missileSpaceAttackRange = ScaleFloat(b.MissileSpaceAttackRange, secondaryRange);
            mecha.missileEnergyCost = ScaleInt(b.MissileEnergyCost, secondaryCost);
            mecha.missileDamageScale = ScaleFloat(b.MissileDamageScale, secondaryDamage);
            mecha.missileROF = ScaleInt(b.MissileROF, secondaryRate, 1);

            mecha.energyShieldCapacity = ScaleLong(b.EnergyShieldCapacity, stats.ShieldCapacityMultiplier * keys.ShieldCapacityMultiplier);
            mecha.energyShieldRadius = ScaleFloat(b.EnergyShieldRadius, stats.ShieldRadiusMultiplier);
            mecha.energyShieldRechargeSpeed = ScaleFloat(b.EnergyShieldRechargeSpeed, stats.ShieldRechargeMultiplier * keys.ShieldRechargeMultiplier);
            mecha.energyShieldEnergyRate = ScaleLong(b.EnergyShieldEnergyRate, keys.ShieldEnergyRateMultiplier);
            mecha.hpMax = ScaleInt(b.HpMax, stats.MaxHpMultiplier * keys.MaxHpMultiplier);
            mecha.hpMaxUpgrade = ScaleInt(b.HpMaxUpgrade, stats.MaxHpMultiplier * keys.MaxHpMultiplier);
            mecha.walkSpeed = ScaleFloat(b.WalkSpeed, stats.WalkSpeedMultiplier * keys.WalkSpeedMultiplier);
            mecha.maxSailSpeed = ScaleFloat(b.MaxSailSpeed, stats.FlightSpeedMultiplier * keys.FlightSpeedMultiplier);
            mecha.maxWarpSpeed = ScaleFloat(b.MaxWarpSpeed, stats.WarpSpeedMultiplier * keys.WarpSpeedMultiplier);
            mecha.walkPower = ScaleDouble(b.WalkPower, stats.MoveEnergyCostMultiplier * keys.MoveEnergyCostMultiplier);
            mecha.jumpEnergy = ScaleDouble(b.JumpEnergy, stats.MoveEnergyCostMultiplier * keys.MoveEnergyCostMultiplier);
            mecha.thrustPowerPerAcc = ScaleDouble(b.ThrustPowerPerAcc, stats.MoveEnergyCostMultiplier * keys.MoveEnergyCostMultiplier);
            mecha.warpKeepingPowerPerSpeed = ScaleDouble(b.WarpKeepingPowerPerSpeed, stats.WarpKeepingEnergyCostMultiplier * keys.WarpEnergyCostMultiplier);
            mecha.warpStartPowerPerSpeed = ScaleDouble(b.WarpStartPowerPerSpeed, stats.WarpStartEnergyCostMultiplier * keys.WarpEnergyCostMultiplier);
            mecha.coreEnergyCap = ScaleDouble(b.CoreEnergyCap, stats.CoreEnergyCapacityMultiplier * keys.CoreEnergyCapMultiplier);

            if (mecha.constructionModule != null)
            {
                int drones = b.ConstructionDroneCount + stats.ConstructionDroneBonus + keys.BonusConstructionDrones;
                if (drones < 0) drones = 0;
                if (drones > 256) drones = 256;
                mecha.constructionModule.droneCount = drones;
            }
        }

        /// <summary>Writes pure captured values with no multipliers. Used for Mecha.Export and baseline reset/restore.</summary>
        private static void WriteBaseline(Mecha mecha, MechaStats b)
        {
            if (mecha == null || b == null) return;
            mecha.laserLocalDamage = b.LaserLocalDamage;
            mecha.laserSpaceDamage = b.LaserSpaceDamage;
            mecha.laserLocalAttackRange = b.LaserLocalAttackRange;
            mecha.laserSpaceAttackRange = b.LaserSpaceAttackRange;
            mecha.laserLocalEnergyCost = b.LaserLocalEnergyCost;
            mecha.laserSpaceEnergyCost = b.LaserSpaceEnergyCost;
            mecha.laserLocalInterval = b.LaserLocalInterval;
            mecha.laserSpaceInterval = b.LaserSpaceInterval;
            mecha.laserEnergyCapacity = b.LaserEnergyCapacity;

            mecha.bulletLocalAttackRange = b.BulletLocalAttackRange;
            mecha.bulletSpaceAttackRange = b.BulletSpaceAttackRange;
            mecha.bulletEnergyCost = b.BulletEnergyCost;
            mecha.bulletDamageScale = b.BulletDamageScale;
            mecha.bulletROF = b.BulletROF;
            mecha.cannonLocalAttackRange = b.CannonLocalAttackRange;
            mecha.cannonSpaceAttackRange = b.CannonSpaceAttackRange;
            mecha.cannonEnergyCost = b.CannonEnergyCost;
            mecha.cannonDamageScale = b.CannonDamageScale;
            mecha.cannonROF = b.CannonROF;
            mecha.plasmaLocalAttackRange = b.PlasmaLocalAttackRange;
            mecha.plasmaSpaceAttackRange = b.PlasmaSpaceAttackRange;
            mecha.plasmaEnergyCost = b.PlasmaEnergyCost;
            mecha.plasmaDamageScale = b.PlasmaDamageScale;
            mecha.plasmaROF = b.PlasmaROF;
            mecha.missileLocalAttackRange = b.MissileLocalAttackRange;
            mecha.missileSpaceAttackRange = b.MissileSpaceAttackRange;
            mecha.missileEnergyCost = b.MissileEnergyCost;
            mecha.missileDamageScale = b.MissileDamageScale;
            mecha.missileROF = b.MissileROF;

            mecha.energyShieldCapacity = b.EnergyShieldCapacity;
            mecha.energyShieldRadius = b.EnergyShieldRadius;
            mecha.energyShieldRechargeSpeed = b.EnergyShieldRechargeSpeed;
            mecha.energyShieldEnergyRate = b.EnergyShieldEnergyRate;
            mecha.coreEnergyCap = b.CoreEnergyCap;
            mecha.hpMax = b.HpMax;
            mecha.hpMaxUpgrade = b.HpMaxUpgrade;
            mecha.walkSpeed = b.WalkSpeed;
            mecha.maxSailSpeed = b.MaxSailSpeed;
            mecha.maxWarpSpeed = b.MaxWarpSpeed;
            mecha.walkPower = b.WalkPower;
            mecha.jumpEnergy = b.JumpEnergy;
            mecha.thrustPowerPerAcc = b.ThrustPowerPerAcc;
            mecha.warpKeepingPowerPerSpeed = b.WarpKeepingPowerPerSpeed;
            mecha.warpStartPowerPerSpeed = b.WarpStartPowerPerSpeed;

            if (mecha.constructionModule != null)
            {
                int drones = b.ConstructionDroneCount;
                if (drones < 0) drones = 0;
                if (drones > 256) drones = 256;
                mecha.constructionModule.droneCount = drones;
            }
        }

        private static void WriteVirtualAmmo(Mecha mecha, VirtualAmmoState state)
        {
            if (mecha == null || state == null) return;
            mecha.ammoSelectSlot = state.SelectSlot;
            mecha.ammoSelectSlotState = state.SelectSlotState;
            mecha.ammoItemId = state.ItemId;
            mecha.ammoInc = state.Inc;
            mecha.ammoBulletCount = state.BulletCount;
            mecha.autoReplenishAmmo = state.AutoReplenishAmmo;
        }

        // ------------------------------------------------------------------------------------------------
        // Native research drift: keep the clean baseline while preserving in-game upgrades.
        // ------------------------------------------------------------------------------------------------

        private static void FoldNativeDrift(Mecha mecha)
        {
            if (_lastApplied == null || _baseline == null) return;
            MechaStats current = CaptureStats(mecha);
            MechaStats b = _baseline;
            MechaStats l = _lastApplied;

            // Native research multiplies these.
            DriftMul(ref b.LaserLocalDamage, l.LaserLocalDamage, current.LaserLocalDamage);
            DriftMul(ref b.LaserSpaceDamage, l.LaserSpaceDamage, current.LaserSpaceDamage);
            DriftMul(ref b.LaserLocalAttackRange, l.LaserLocalAttackRange, current.LaserLocalAttackRange);
            DriftMul(ref b.LaserSpaceAttackRange, l.LaserSpaceAttackRange, current.LaserSpaceAttackRange);
            DriftMul(ref b.LaserLocalEnergyCost, l.LaserLocalEnergyCost, current.LaserLocalEnergyCost);
            DriftMul(ref b.LaserSpaceEnergyCost, l.LaserSpaceEnergyCost, current.LaserSpaceEnergyCost);
            DriftMul(ref b.LaserLocalInterval, l.LaserLocalInterval, current.LaserLocalInterval);
            DriftMul(ref b.LaserSpaceInterval, l.LaserSpaceInterval, current.LaserSpaceInterval);
            DriftMul(ref b.LaserEnergyCapacity, l.LaserEnergyCapacity, current.LaserEnergyCapacity);

            // Ammo-weapon fields are not rewritten by the current research table; treat them as multiplicative for safety.
            DriftMul(ref b.BulletLocalAttackRange, l.BulletLocalAttackRange, current.BulletLocalAttackRange);
            DriftMul(ref b.BulletSpaceAttackRange, l.BulletSpaceAttackRange, current.BulletSpaceAttackRange);
            DriftMul(ref b.BulletEnergyCost, l.BulletEnergyCost, current.BulletEnergyCost);
            DriftMul(ref b.BulletDamageScale, l.BulletDamageScale, current.BulletDamageScale);
            DriftMul(ref b.BulletROF, l.BulletROF, current.BulletROF);
            DriftMul(ref b.CannonLocalAttackRange, l.CannonLocalAttackRange, current.CannonLocalAttackRange);
            DriftMul(ref b.CannonSpaceAttackRange, l.CannonSpaceAttackRange, current.CannonSpaceAttackRange);
            DriftMul(ref b.CannonEnergyCost, l.CannonEnergyCost, current.CannonEnergyCost);
            DriftMul(ref b.CannonDamageScale, l.CannonDamageScale, current.CannonDamageScale);
            DriftMul(ref b.CannonROF, l.CannonROF, current.CannonROF);
            DriftMul(ref b.PlasmaLocalAttackRange, l.PlasmaLocalAttackRange, current.PlasmaLocalAttackRange);
            DriftMul(ref b.PlasmaSpaceAttackRange, l.PlasmaSpaceAttackRange, current.PlasmaSpaceAttackRange);
            DriftMul(ref b.PlasmaEnergyCost, l.PlasmaEnergyCost, current.PlasmaEnergyCost);
            DriftMul(ref b.PlasmaDamageScale, l.PlasmaDamageScale, current.PlasmaDamageScale);
            DriftMul(ref b.PlasmaROF, l.PlasmaROF, current.PlasmaROF);
            DriftMul(ref b.MissileLocalAttackRange, l.MissileLocalAttackRange, current.MissileLocalAttackRange);
            DriftMul(ref b.MissileSpaceAttackRange, l.MissileSpaceAttackRange, current.MissileSpaceAttackRange);
            DriftMul(ref b.MissileEnergyCost, l.MissileEnergyCost, current.MissileEnergyCost);
            DriftMul(ref b.MissileDamageScale, l.MissileDamageScale, current.MissileDamageScale);
            DriftMul(ref b.MissileROF, l.MissileROF, current.MissileROF);

            // Native research adds these.
            DriftAdd(ref b.EnergyShieldCapacity, l.EnergyShieldCapacity, current.EnergyShieldCapacity);
            DriftAdd(ref b.EnergyShieldRadius, l.EnergyShieldRadius, current.EnergyShieldRadius);
            DriftAdd(ref b.EnergyShieldEnergyRate, l.EnergyShieldEnergyRate, current.EnergyShieldEnergyRate);
            DriftAdd(ref b.CoreEnergyCap, l.CoreEnergyCap, current.CoreEnergyCap);
            DriftAdd(ref b.HpMaxUpgrade, l.HpMaxUpgrade, current.HpMaxUpgrade);
            DriftAdd(ref b.WalkSpeed, l.WalkSpeed, current.WalkSpeed);
            DriftAdd(ref b.MaxSailSpeed, l.MaxSailSpeed, current.MaxSailSpeed);
            DriftAdd(ref b.MaxWarpSpeed, l.MaxWarpSpeed, current.MaxWarpSpeed);
            DriftAdd(ref b.ConstructionDroneCount, l.ConstructionDroneCount, current.ConstructionDroneCount);

            // Editor/window code assigns these absolute base values.
            DriftAbs(ref b.HpMax, l.HpMax, current.HpMax);
            DriftAbs(ref b.EnergyShieldRechargeSpeed, l.EnergyShieldRechargeSpeed, current.EnergyShieldRechargeSpeed);

            // Movement power fields are not known native upgrade targets; keep multiplicative drift for future proofing.
            DriftMul(ref b.WalkPower, l.WalkPower, current.WalkPower);
            DriftMul(ref b.JumpEnergy, l.JumpEnergy, current.JumpEnergy);
            DriftMul(ref b.ThrustPowerPerAcc, l.ThrustPowerPerAcc, current.ThrustPowerPerAcc);
            DriftMul(ref b.WarpKeepingPowerPerSpeed, l.WarpKeepingPowerPerSpeed, current.WarpKeepingPowerPerSpeed);
            DriftMul(ref b.WarpStartPowerPerSpeed, l.WarpStartPowerPerSpeed, current.WarpStartPowerPerSpeed);

            _lastApplied = current;
        }

        // ------------------------------------------------------------------------------------------------
        // Virtual secondary magazine: infinite energy-only ammunition. Never touches warpStorage.
        // ------------------------------------------------------------------------------------------------

        private static void UpdateVirtualAmmo(Mecha mecha, CombatStatSheet stats)
        {
            if (mecha == null) return;
            if (stats != null && stats.SecondaryCount > 0)
            {
                ApplyVirtualAmmo(mecha);
            }
            else if (_virtualAmmoApplied)
            {
                WriteVirtualAmmo(mecha, _virtualBaseline);
                _virtualAmmoApplied = false;
            }
        }

        private static void ApplyVirtualAmmo(Mecha mecha)
        {
            int slotIndex;
            int itemId;
            if (!TryChooseVirtualAmmo(mecha, out slotIndex, out itemId))
            {
                if (!_virtualAmmoUnavailableLogged)
                {
                    _virtualAmmoUnavailableLogged = true;
                    Log("virtual ammo unavailable: no usable native ammo item was found; native reload path left untouched");
                }
                return;
            }

            mecha.ammoSelectSlot = slotIndex + 1;
            mecha.ammoSelectSlotState = 1;
            mecha.ammoItemId = itemId;
            mecha.ammoInc = 0;
            int magazine = mecha.ammoROF + 1;
            if (magazine < 1000) magazine = 1000;
            mecha.ammoBulletCount = magazine;
            mecha.autoReplenishAmmo = false;
            _virtualAmmoApplied = true;
        }

        private static bool TryChooseVirtualAmmo(Mecha mecha, out int slotIndex, out int itemId)
        {
            slotIndex = 0;
            itemId = 0;
            StorageComponent storage = mecha.ammoStorage;
            if (storage == null || storage.grids == null || storage.grids.Length == 0) return false;
            int size = storage.size;
            if (size > storage.grids.Length) size = storage.grids.Length;
            if (size <= 0) return false;

            int current = mecha.ammoSelectSlot - 1;
            if (current >= 0 && current < size)
            {
                int currentId = storage.grids[current].itemId;
                if (storage.grids[current].count <= 0)
                {
                    if (TryGetDefaultAmmoId(out itemId))
                    {
                        slotIndex = current;
                        return true;
                    }
                }
                else if (IsUsableAmmo(currentId))
                {
                    slotIndex = current;
                    itemId = currentId;
                    return true;
                }
            }

            for (int i = 0; i < size; i++)
            {
                if (storage.grids[i].count > 0 && IsUsableAmmo(storage.grids[i].itemId))
                {
                    slotIndex = i;
                    itemId = storage.grids[i].itemId;
                    return true;
                }
            }

            for (int i = 0; i < size; i++)
            {
                if (storage.grids[i].count <= 0 && TryGetDefaultAmmoId(out itemId))
                {
                    slotIndex = i;
                    return true;
                }
            }

            // All slots hold something unsuitable. The LoadAmmo guard still prevents real-ammo consumption,
            // and the high virtual round count keeps native fire logic from reloading in the common case.
            if (TryGetDefaultAmmoId(out itemId))
            {
                slotIndex = current >= 0 && current < size ? current : 0;
                return true;
            }
            return false;
        }

        private static bool TryGetDefaultAmmoId(out int itemId)
        {
            itemId = 0;
            if (_fallbackAmmoResolved)
            {
                if (_fallbackAmmoItemId > 0 && IsUsableAmmo(_fallbackAmmoItemId))
                {
                    itemId = _fallbackAmmoItemId;
                    return true;
                }
                _fallbackAmmoResolved = false;
            }

            try
            {
                ItemProto[] items = LDB.items == null ? null : LDB.items.dataArray;
                if (items == null) return false;
                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i] != null && items[i].AmmoType == EAmmoType.Bullet && items[i].HpMax > 0)
                    {
                        _fallbackAmmoItemId = items[i].ID;
                        _fallbackAmmoResolved = true;
                        itemId = _fallbackAmmoItemId;
                        return true;
                    }
                }
                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i] != null && items[i].AmmoType != EAmmoType.None && items[i].AmmoType != EAmmoType.Laser && items[i].HpMax > 0)
                    {
                        _fallbackAmmoItemId = items[i].ID;
                        _fallbackAmmoResolved = true;
                        itemId = _fallbackAmmoItemId;
                        return true;
                    }
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        private static bool IsUsableAmmo(int id)
        {
            if (id <= 0) return false;
            try
            {
                ItemProto proto = LDB.items == null ? null : LDB.items.Select(id);
                return proto != null && proto.AmmoType != EAmmoType.None && proto.AmmoType != EAmmoType.Laser;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Auto pickup: mark at most 20 nearby ground drops per 30 ticks for the native TrashSystem pickup.
        // ------------------------------------------------------------------------------------------------

        private static void MaybeAutoPickup(Mecha mecha, CombatStatSheet stats, long time)
        {
            if (stats == null) return;
            EffectiveCombatKeyBonuses keyBonuses = CombatKeyEffects.Evaluate(stats, CombatKeyRuntime.State);
            float radius = Math.Max(stats.AutoPickupRadiusMeters, keyBonuses.MinAutoPickupRadiusMeters);
            if (radius <= 0f) return;
            Player player = GameMain.mainPlayer;
            if (player == null || !player.isAlive) return;
            PlanetData planet = GameMain.localPlanet;
            if (planet == null) return;

            if (_lastAutoPickupTick != long.MinValue && time >= _lastAutoPickupTick && time - _lastAutoPickupTick < 30) return;

            TrashSystem trashSystem = GameMain.data == null ? null : GameMain.data.trashSystem;
            TrashContainer container = trashSystem == null ? null : trashSystem.container;
            if (container == null || container.trashObjPool == null || container.trashDataPool == null) return;
            int cursor = container.trashCursor;
            int length = container.trashObjPool.Length;
            if (container.trashDataPool.Length < length) length = container.trashDataPool.Length;
            if (cursor > length) cursor = length;
            if (cursor <= 0) return;

            float radiusSquared = radius * radius;
            Vector3 playerPos = player.position;
            int marked = 0;
            for (int i = 0; i < cursor && marked < 20; i++)
            {
                TrashObject obj = container.trashObjPool[i];
                if (obj.item <= 0 || obj.count <= 0 || obj.expire >= 0) continue;
                TrashData data = container.trashDataPool[i];
                if (data.landPlanetId != planet.astroId) continue;
                float dx = obj.rPos.x - playerPos.x;
                float dy = obj.rPos.y - playerPos.y;
                float dz = obj.rPos.z - playerPos.z;
                if (dx * dx + dy * dy + dz * dz > radiusSquared) continue;
                obj.expire = 1;
                container.trashObjPool[i] = obj;
                marked++;
            }
            _lastAutoPickupTick = time;
        }

        // ------------------------------------------------------------------------------------------------
        // Numeric helpers
        // ------------------------------------------------------------------------------------------------

        private static int ScaleInt(int baseline, double multiplier, int minimum = 0)
        {
            if (baseline < 0) baseline = 0;
            if (baseline == 0) return 0;
            double value = baseline * multiplier;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return minimum;
            if (value >= int.MaxValue) return int.MaxValue;
            int rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            return rounded < minimum ? minimum : rounded;
        }

        private static long ScaleLong(long baseline, double multiplier)
        {
            if (baseline <= 0L) return 0L;
            double value = baseline * multiplier;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return 0L;
            if (value >= long.MaxValue) return long.MaxValue;
            return (long)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static float ScaleFloat(float baseline, double multiplier, float minimum = 0f)
        {
            if (baseline < 0f) baseline = 0f;
            if (baseline == 0f) return 0f;
            double value = baseline * multiplier;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return minimum;
            if (value >= float.MaxValue) return float.MaxValue;
            float rounded = (float)value;
            return rounded < minimum ? minimum : rounded;
        }

        private static double ScaleDouble(double baseline, double multiplier)
        {
            if (double.IsNaN(baseline) || double.IsInfinity(baseline) || baseline <= 0.0) return 0.0;
            double value = baseline * multiplier;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return 0.0;
            return value;
        }

        private static void DriftMul(ref int baseline, int last, int current)
        {
            if (last == current) return;
            if (last == 0)
            {
                baseline = current < 0 ? 0 : current;
                return;
            }
            double value = baseline * ((double)current / last);
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0) baseline = 0;
            else if (value >= int.MaxValue) baseline = int.MaxValue;
            else baseline = (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static void DriftMul(ref long baseline, long last, long current)
        {
            if (last == current) return;
            if (last == 0L)
            {
                baseline = current < 0L ? 0L : current;
                return;
            }
            double value = baseline * ((double)current / last);
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0) baseline = 0L;
            else if (value >= long.MaxValue) baseline = long.MaxValue;
            else baseline = (long)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static void DriftMul(ref float baseline, float last, float current)
        {
            if (last == current) return;
            if (last == 0f)
            {
                baseline = current < 0f ? 0f : current;
                return;
            }
            double value = baseline * ((double)current / last);
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0) baseline = 0f;
            else if (value >= float.MaxValue) baseline = float.MaxValue;
            else baseline = (float)value;
        }

        private static void DriftMul(ref double baseline, double last, double current)
        {
            if (last == current) return;
            if (last == 0.0)
            {
                baseline = current < 0.0 ? 0.0 : current;
                return;
            }
            double value = baseline * (current / last);
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0) baseline = 0.0;
            else baseline = value;
        }

        private static void DriftAdd(ref int baseline, int last, int current)
        {
            if (last == current) return;
            long value = (long)baseline + (current - last);
            if (value < 0L) baseline = 0;
            else if (value > int.MaxValue) baseline = int.MaxValue;
            else baseline = (int)value;
        }

        private static void DriftAdd(ref long baseline, long last, long current)
        {
            if (last == current) return;
            long value = baseline + (current - last);
            baseline = value < 0L ? 0L : value;
        }

        private static void DriftAdd(ref double baseline, double last, double current)
        {
            if (last == current) return;
            double value = baseline + (current - last);
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0) baseline = 0.0;
            else baseline = value;
        }

        private static void DriftAdd(ref float baseline, float last, float current)
        {
            if (last == current) return;
            float value = baseline + (current - last);
            baseline = value < 0f ? 0f : value;
        }

        private static void DriftAbs(ref int baseline, int last, int current)
        {
            if (last != current) baseline = current < 0 ? 0 : current;
        }

        private static void DriftAbs(ref float baseline, float last, float current)
        {
            if (last != current) baseline = current < 0f ? 0f : current;
        }

        private static void Log(string message)
        {
            try
            {
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [MechaStatBridge] " + message);
            }
            catch (Exception)
            {
            }
        }
    }
}
