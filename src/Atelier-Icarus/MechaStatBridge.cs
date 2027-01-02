using System;
using AtelierIcarus.Core;
using UnityEngine;

namespace AtelierIcarus
{
    /// <summary>
    /// Baseline-safe, three-layer stat writeback for the v2 combat layer.
    ///
    /// <para>Captures clean <c>Mecha</c> AND <c>GameHistoryData</c> baselines before the first
    /// modification, always recomputes from those baselines, restores both while the game serializes
    /// (so a save never contains plugin/gear/key values), and re-applies afterwards so live gameplay
    /// never flickers. Native research drift is folded back into both baselines so research is never
    /// overwritten.</para>
    ///
    /// <para>The applied formula is Core's three-layer rule: <c>(baseline + flat) * gearMult * talentMult * keyMult</c>.
    /// gear+talent are already merged into <see cref="CombatStatSheet"/> multipliers by Core, so the writeback is
    /// <c>(baseline + flat) * sheetMult * keyMult</c>.</para>
    ///
    /// <para><b>Hard red line:</b> <c>mecha.warpStorage</c> is NEVER read, written, resized or modified.</para>
    /// </summary>
    public static class MechaStatBridge
    {
        private const int FleetCap = 12;
        private const int ConstructionDroneCap = CombatStatAggregator.ConstructionDroneMaxCap; // 128

        // ------------------------------------------------------------------------------------------------
        // Baseline snapshots
        // ------------------------------------------------------------------------------------------------

        private sealed class MechaBaseline
        {
            public double ReactorPowerGen;
            public double CoreEnergyCap;
            public bool EnergyShieldUnlocked;
            public bool EnergyShieldBurstUnlocked;
            public long EnergyShieldCapacity;
            public float EnergyShieldRechargeSpeed;
            public float EnergyShieldRadius;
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

            public int ConstructionDroneCount;
            public int GroundFleetCount;
            public int GroundFleetArrayLen;
            public int SpaceFleetCount;
            public int SpaceFleetArrayLen;
        }

        private sealed class HistoryBaseline
        {
            public float KineticDamageScale;
            public float EnergyDamageScale;
            public float BlastDamageScale;
            public float MagneticDamageScale;
            public float GlobalHpEnhancement;
            public float ConstructionDroneSpeed;
            public int ConstructionDroneMovement;
            public int AutoReconstructSpeed;
            public float CombatDroneDamageRatio;
            public float CombatDroneROFRatio;
            public float CombatDroneDurabilityRatio;
            public float CombatDroneSpeedRatio;
            public float CombatShipDamageRatio;
            public float CombatShipROFRatio;
            public float CombatShipDurabilityRatio;
            public float CombatShipSpeedRatio;
            public int GroundFleetPortCount;
            public int SpaceFleetPortCount;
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
        private static GameHistoryData _baselineHistory;
        private static MechaBaseline _mechaBaseline;
        private static HistoryBaseline _historyBaseline;
        private static MechaBaseline _lastAppliedMecha;
        private static HistoryBaseline _lastAppliedHistory;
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

        /// <summary>Clears both clean baselines and restores the current player Mecha/History before clearing when possible.</summary>
        public static void ResetBaseline()
        {
            lock (Gate)
            {
                try
                {
                    Mecha current = CurrentMecha();
                    GameHistoryData history = CurrentHistory(current);
                    if (current != null && _mechaBaseline != null && ReferenceEquals(current, _baselineMecha))
                    {
                        WriteMechaBaseline(current, _mechaBaseline);
                        if (_virtualAmmoApplied) WriteVirtualAmmo(current, _virtualBaseline);
                    }
                    if (history != null && _historyBaseline != null && ReferenceEquals(history, _baselineHistory))
                    {
                        WriteHistoryBaseline(history, _historyBaseline);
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

        /// <summary>Captures clean baselines exactly once for the given Mecha (and its GameHistoryData).</summary>
        public static void CaptureBaselineIfNeeded(Mecha mecha)
        {
            lock (Gate)
            {
                CaptureBaselineLocked(mecha);
            }
        }

        /// <summary>
        /// Restores all native fields modified by this bridge on BOTH <c>Mecha</c> and <c>GameHistoryData</c>.
        /// Called from the <c>Mecha.Export</c> prefix so a native save only contains clean values. Resized
        /// <c>moduleFleets</c>/<c>moduleFleetPoses</c> arrays are shrunk back to their baseline lengths.
        /// </summary>
        public static void RestoreBaseline(Mecha mecha)
        {
            lock (Gate)
            {
                if (mecha == null || _mechaBaseline == null || !ReferenceEquals(mecha, _baselineMecha)) return;
                if (!_fieldsRestoredForExport) FoldNativeDrift(mecha);

                WriteMechaBaseline(mecha, _mechaBaseline);
                if (_virtualAmmoApplied)
                {
                    WriteVirtualAmmo(mecha, _virtualBaseline);
                    _virtualAmmoApplied = false;
                }

                GameHistoryData history = CurrentHistory(mecha);
                if (history != null && _historyBaseline != null && ReferenceEquals(history, _baselineHistory))
                {
                    WriteHistoryBaseline(history, _historyBaseline);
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
                if (_mechaBaseline == null || !ReferenceEquals(_baselineMecha, mecha)) return;

                if (!_fieldsRestoredForExport) FoldNativeDrift(mecha);
                CombatStatSheet stats = CurrentStats();
                WriteStats(mecha, _mechaBaseline, _historyBaseline, stats);
                _lastAppliedMecha = CaptureMecha(mecha);
                GameHistoryData history = CurrentHistory(mecha);
                _lastAppliedHistory = history == null ? null : CaptureHistory(history);
                _fieldsRestoredForExport = false;
                _appliedRevision = AtelierNativeTalentSnapshot.Revision;
                UpdateVirtualAmmo(mecha, stats);
            }
        }

        /// <summary>Re-applies the already-known baselines without a drift detection pass. Used by the export postfix.</summary>
        public static void ApplyCurrent(Mecha mecha)
        {
            lock (Gate)
            {
                if (mecha == null || DSPGame.IsMenuDemo) return;
                CaptureBaselineLocked(mecha);
                if (_mechaBaseline == null || !ReferenceEquals(_baselineMecha, mecha)) return;

                CombatStatSheet stats = CurrentStats();
                WriteStats(mecha, _mechaBaseline, _historyBaseline, stats);
                _lastAppliedMecha = CaptureMecha(mecha);
                GameHistoryData history = CurrentHistory(mecha);
                _lastAppliedHistory = history == null ? null : CaptureHistory(history);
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
                if (_mechaBaseline == null || !ReferenceEquals(_baselineMecha, mecha))
                {
                    if (_mechaBaseline != null) ClearBaselineStorage();
                    CaptureBaselineLocked(mecha);
                }
                if (_mechaBaseline == null || !ReferenceEquals(_baselineMecha, mecha)) return;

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
                if (_mechaBaseline != null && ReferenceEquals(_baselineMecha, mecha))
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
            if (_mechaBaseline != null && ReferenceEquals(_baselineMecha, mecha)) return;
            if (_mechaBaseline != null) ClearBaselineStorage();

            GameHistoryData history = CurrentHistory(mecha);
            _mechaBaseline = CaptureMecha(mecha);
            _historyBaseline = history == null ? null : CaptureHistory(history);
            _baselineMecha = mecha;
            _baselineHistory = history;
            _virtualBaseline = CaptureVirtualAmmo(mecha);
            _lastAppliedMecha = null;
            _lastAppliedHistory = null;
            _virtualAmmoApplied = false;
            _fieldsRestoredForExport = false;
            _appliedRevision = -1;
            _lastAutoPickupTick = long.MinValue;
            Log("baseline captured (mecha + history)");
        }

        private static void ClearBaselineStorage()
        {
            _baselineMecha = null;
            _baselineHistory = null;
            _mechaBaseline = null;
            _historyBaseline = null;
            _lastAppliedMecha = null;
            _lastAppliedHistory = null;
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

        private static Mecha CurrentMecha()
        {
            try
            {
                if (GameMain.mainPlayer == null) return null;
                return GameMain.mainPlayer.mecha;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static GameHistoryData CurrentHistory(Mecha mecha)
        {
            try
            {
                if (mecha != null && mecha.gameData != null && mecha.gameData.history != null) return mecha.gameData.history;
                return GameMain.history;
            }
            catch (Exception)
            {
                return GameMain.history;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Capture / restore of Mecha
        // ------------------------------------------------------------------------------------------------

        private static MechaBaseline CaptureMecha(Mecha mecha)
        {
            var b = new MechaBaseline
            {
                ReactorPowerGen = mecha.reactorPowerGen,
                CoreEnergyCap = mecha.coreEnergyCap,
                EnergyShieldUnlocked = mecha.energyShieldUnlocked,
                EnergyShieldBurstUnlocked = mecha.energyShieldBurstUnlocked,
                EnergyShieldCapacity = mecha.energyShieldCapacity,
                EnergyShieldRechargeSpeed = mecha.energyShieldRechargeSpeed,
                EnergyShieldRadius = mecha.energyShieldRadius,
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

                ConstructionDroneCount = mecha.constructionModule == null ? 0 : mecha.constructionModule.droneCount,
                GroundFleetCount = mecha.groundCombatModule == null ? 0 : mecha.groundCombatModule.fleetCount,
                GroundFleetArrayLen = mecha.groundCombatModule == null || mecha.groundCombatModule.moduleFleets == null ? 0 : mecha.groundCombatModule.moduleFleets.Length,
                SpaceFleetCount = mecha.spaceCombatModule == null ? 0 : mecha.spaceCombatModule.fleetCount,
                SpaceFleetArrayLen = mecha.spaceCombatModule == null || mecha.spaceCombatModule.moduleFleets == null ? 0 : mecha.spaceCombatModule.moduleFleets.Length
            };
            return b;
        }

        private static void WriteMechaBaseline(Mecha mecha, MechaBaseline b)
        {
            if (mecha == null || b == null) return;
            mecha.reactorPowerGen = b.ReactorPowerGen;
            mecha.coreEnergyCap = b.CoreEnergyCap;
            mecha.energyShieldUnlocked = b.EnergyShieldUnlocked;
            mecha.energyShieldBurstUnlocked = b.EnergyShieldBurstUnlocked;
            mecha.energyShieldCapacity = b.EnergyShieldCapacity;
            mecha.energyShieldRechargeSpeed = b.EnergyShieldRechargeSpeed;
            mecha.energyShieldRadius = b.EnergyShieldRadius;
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

            if (mecha.constructionModule != null)
            {
                mecha.constructionModule.droneCount = ClampInt(b.ConstructionDroneCount, 0, ConstructionDroneCap);
            }

            // Restore fleet counts + shrink any expanded moduleFleets/moduleFleetPoses arrays.
            RestoreFleet(mecha.groundCombatModule, b.GroundFleetCount, b.GroundFleetArrayLen);
            RestoreFleet(mecha.spaceCombatModule, b.SpaceFleetCount, b.SpaceFleetArrayLen);
        }

        private static void RestoreFleet(CombatModuleComponent module, int fleetCount, int arrayLen)
        {
            if (module == null) return;
            try
            {
                module.fleetCount = fleetCount < 0 ? 0 : fleetCount;
                if (module.moduleFleets != null && arrayLen > 0 && module.moduleFleets.Length > arrayLen)
                    Array.Resize(ref module.moduleFleets, arrayLen);
                if (module.moduleFleetPoses != null && arrayLen > 0 && module.moduleFleetPoses.Length > arrayLen)
                    Array.Resize(ref module.moduleFleetPoses, arrayLen);
            }
            catch (Exception ex)
            {
                Log("fleet restore failed: " + ex.Message);
            }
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
        // Capture / restore of GameHistoryData
        // ------------------------------------------------------------------------------------------------

        private static HistoryBaseline CaptureHistory(GameHistoryData h)
        {
            return new HistoryBaseline
            {
                KineticDamageScale = h.kineticDamageScale,
                EnergyDamageScale = h.energyDamageScale,
                BlastDamageScale = h.blastDamageScale,
                MagneticDamageScale = h.magneticDamageScale,
                GlobalHpEnhancement = h.globalHpEnhancement,
                ConstructionDroneSpeed = h.constructionDroneSpeed,
                ConstructionDroneMovement = h.constructionDroneMovement,
                AutoReconstructSpeed = h.autoReconstructSpeed,
                CombatDroneDamageRatio = h.combatDroneDamageRatio,
                CombatDroneROFRatio = h.combatDroneROFRatio,
                CombatDroneDurabilityRatio = h.combatDroneDurabilityRatio,
                CombatDroneSpeedRatio = h.combatDroneSpeedRatio,
                CombatShipDamageRatio = h.combatShipDamageRatio,
                CombatShipROFRatio = h.combatShipROFRatio,
                CombatShipDurabilityRatio = h.combatShipDurabilityRatio,
                CombatShipSpeedRatio = h.combatShipSpeedRatio,
                GroundFleetPortCount = h.groundFleetPortCount,
                SpaceFleetPortCount = h.spaceFleetPortCount
            };
        }

        private static void WriteHistoryBaseline(GameHistoryData h, HistoryBaseline b)
        {
            if (h == null || b == null) return;
            h.kineticDamageScale = b.KineticDamageScale;
            h.energyDamageScale = b.EnergyDamageScale;
            h.blastDamageScale = b.BlastDamageScale;
            h.magneticDamageScale = b.MagneticDamageScale;
            h.globalHpEnhancement = b.GlobalHpEnhancement;
            h.constructionDroneSpeed = b.ConstructionDroneSpeed;
            h.constructionDroneMovement = b.ConstructionDroneMovement;
            h.autoReconstructSpeed = b.AutoReconstructSpeed;
            h.combatDroneDamageRatio = b.CombatDroneDamageRatio;
            h.combatDroneROFRatio = b.CombatDroneROFRatio;
            h.combatDroneDurabilityRatio = b.CombatDroneDurabilityRatio;
            h.combatDroneSpeedRatio = b.CombatDroneSpeedRatio;
            h.combatShipDamageRatio = b.CombatShipDamageRatio;
            h.combatShipROFRatio = b.CombatShipROFRatio;
            h.combatShipDurabilityRatio = b.CombatShipDurabilityRatio;
            h.combatShipSpeedRatio = b.CombatShipSpeedRatio;
            h.groundFleetPortCount = b.GroundFleetPortCount;
            h.spaceFleetPortCount = b.SpaceFleetPortCount;
        }

        // ------------------------------------------------------------------------------------------------
        // Three-layer stat application
        // ------------------------------------------------------------------------------------------------

        private static void WriteStats(Mecha mecha, MechaBaseline b, HistoryBaseline hb, CombatStatSheet stats)
        {
            if (mecha == null || b == null) return;
            if (stats == null) stats = CombatStatAggregator.Neutral;
            EffectiveCombatKeyBonuses keys = CombatKeyEffects.Evaluate(stats, CombatKeyRuntime.State);

            // ---- Main cannon (laser) ----
            double mainDamage = stats.MainCannonDamageMultiplier;
            double mainRange = stats.MainCannonRangeMultiplier;
            double mainInterval = stats.MainCannonIntervalMultiplier / Math.Max(0.01, keys.FireRateMultiplier);
            double mainCost = stats.MainCannonEnergyCostMultiplier;
            double mainCapacity = stats.MainCannonEnergyCapacityMultiplier;

            mecha.laserLocalDamage = LayeredInt(b.LaserLocalDamage, 0.0, mainDamage);
            mecha.laserSpaceDamage = LayeredInt(b.LaserSpaceDamage, 0.0, mainDamage);
            mecha.laserLocalAttackRange = LayeredFloat(b.LaserLocalAttackRange, stats.FlatLocalLaserRange, mainRange);
            mecha.laserSpaceAttackRange = LayeredFloat(b.LaserSpaceAttackRange, stats.FlatSpaceLaserRange, mainRange);
            mecha.laserLocalEnergyCost = LayeredInt(b.LaserLocalEnergyCost, 0.0, mainCost);
            mecha.laserSpaceEnergyCost = LayeredInt(b.LaserSpaceEnergyCost, 0.0, mainCost);
            mecha.laserLocalInterval = LayeredInt(b.LaserLocalInterval, 0.0, mainInterval, 1);
            mecha.laserSpaceInterval = LayeredInt(b.LaserSpaceInterval, 0.0, mainInterval, 1);
            mecha.laserEnergyCapacity = LayeredLong(b.LaserEnergyCapacity, 0.0, mainCapacity);

            // ---- Secondary (ammo weapons) ----
            double secDamage = stats.SecondaryDamageMultiplier;
            double secRate = stats.SecondaryFireRateMultiplier * keys.FireRateMultiplier;
            double secRange = stats.SecondaryRangeMultiplier;
            double secCost = stats.SecondaryEnergyCostMultiplier;

            mecha.bulletLocalAttackRange = LayeredFloat(b.BulletLocalAttackRange, 0.0, secRange);
            mecha.bulletSpaceAttackRange = LayeredFloat(b.BulletSpaceAttackRange, 0.0, secRange);
            mecha.bulletEnergyCost = LayeredInt(b.BulletEnergyCost, 0.0, secCost);
            mecha.bulletDamageScale = LayeredFloat(b.BulletDamageScale, 0.0, secDamage);
            mecha.bulletROF = LayeredInt(b.BulletROF, 0.0, secRate, 1);

            mecha.cannonLocalAttackRange = LayeredFloat(b.CannonLocalAttackRange, 0.0, secRange);
            mecha.cannonSpaceAttackRange = LayeredFloat(b.CannonSpaceAttackRange, 0.0, secRange);
            mecha.cannonEnergyCost = LayeredInt(b.CannonEnergyCost, 0.0, secCost);
            mecha.cannonDamageScale = LayeredFloat(b.CannonDamageScale, 0.0, secDamage);
            mecha.cannonROF = LayeredInt(b.CannonROF, 0.0, secRate, 1);

            mecha.plasmaLocalAttackRange = LayeredFloat(b.PlasmaLocalAttackRange, 0.0, secRange);
            mecha.plasmaSpaceAttackRange = LayeredFloat(b.PlasmaSpaceAttackRange, 0.0, secRange);
            mecha.plasmaEnergyCost = LayeredInt(b.PlasmaEnergyCost, 0.0, secCost);
            mecha.plasmaDamageScale = LayeredFloat(b.PlasmaDamageScale, 0.0, secDamage);
            mecha.plasmaROF = LayeredInt(b.PlasmaROF, 0.0, secRate, 1);

            mecha.missileLocalAttackRange = LayeredFloat(b.MissileLocalAttackRange, 0.0, secRange);
            mecha.missileSpaceAttackRange = LayeredFloat(b.MissileSpaceAttackRange, 0.0, secRange);
            mecha.missileEnergyCost = LayeredInt(b.MissileEnergyCost, 0.0, secCost);
            mecha.missileDamageScale = LayeredFloat(b.MissileDamageScale, 0.0, secDamage);
            mecha.missileROF = LayeredInt(b.MissileROF, 0.0, secRate, 1);

            // ---- Shield ----
            mecha.energyShieldUnlocked = b.EnergyShieldUnlocked || stats.ShieldUnlocked;
            mecha.energyShieldBurstUnlocked = b.EnergyShieldBurstUnlocked || stats.ShieldBurstUnlocked;
            mecha.energyShieldCapacity = LayeredLong(b.EnergyShieldCapacity, stats.FlatShieldCapacity,
                stats.ShieldCapacityMultiplier * keys.ShieldCapacityMultiplier);
            mecha.energyShieldRadius = LayeredFloat(b.EnergyShieldRadius, stats.FlatShieldRadius, stats.ShieldRadiusMultiplier);
            mecha.energyShieldRechargeSpeed = LayeredFloat(b.EnergyShieldRechargeSpeed, 0.0, stats.ShieldRechargeMultiplier);

            // ---- HP / armor ----
            double hpMult = stats.MaxHpMultiplier * keys.MaxHpMultiplier;
            mecha.hpMax = LayeredInt(b.HpMax, stats.FlatMaxHp, hpMult);
            mecha.hpMaxUpgrade = LayeredInt(b.HpMaxUpgrade, stats.FlatMaxHp, hpMult);

            // ---- Core / reactor ----
            mecha.coreEnergyCap = LayeredDouble(b.CoreEnergyCap, stats.FlatCoreEnergyCap + keys.FlatCoreEnergyCapBonus,
                stats.CoreEnergyCapacityMultiplier * keys.CoreEnergyCapMultiplier);
            mecha.reactorPowerGen = LayeredDouble(b.ReactorPowerGen, stats.FlatReactorPowerGen,
                stats.ReactorPowerGenMultiplier * keys.ReactorPowerGenMultiplier);

            // ---- Movement ----
            double walkMult = stats.WalkSpeedMultiplier * keys.WalkSpeedMultiplier * keys.OverclockSpeedMultiplier;
            mecha.walkSpeed = LayeredFloat(b.WalkSpeed, stats.FlatWalkSpeed + keys.FlatWalkSpeedBonus, walkMult);
            double sailMult = stats.SailSpeedMultiplier * stats.FlightSpeedMultiplier
                * keys.SailSpeedMultiplier * keys.FlightSpeedMultiplier;
            mecha.maxSailSpeed = LayeredFloat(b.MaxSailSpeed, stats.FlatSailSpeed, sailMult);
            mecha.maxWarpSpeed = LayeredFloat(b.MaxWarpSpeed, stats.FlatWarpSpeed, stats.WarpSpeedMultiplier * keys.WarpSpeedMultiplier);

            double moveCost = stats.MoveEnergyCostMultiplier;
            mecha.walkPower = LayeredDouble(b.WalkPower, 0.0, moveCost);
            mecha.jumpEnergy = LayeredDouble(b.JumpEnergy, 0.0, moveCost);
            mecha.thrustPowerPerAcc = LayeredDouble(b.ThrustPowerPerAcc, 0.0, moveCost);

            double warpKeepMult = stats.WarpKeepingEnergyCostMultiplier
                * Math.Max(0.02, keys.WarpEnergyCostMultiplier * keys.WarpKeepingEnergyCostMultiplier);
            mecha.warpKeepingPowerPerSpeed = LayeredDouble(b.WarpKeepingPowerPerSpeed, 0.0, warpKeepMult);
            mecha.warpStartPowerPerSpeed = LayeredDouble(b.WarpStartPowerPerSpeed, 0.0,
                stats.WarpStartEnergyCostMultiplier * keys.WarpEnergyCostMultiplier);

            // ---- Construction drones (clamped to the mod cap 128) ----
            if (mecha.constructionModule != null)
            {
                int drones = (int)Math.Round(b.ConstructionDroneCount
                    + (double)stats.ConstructionDroneBonus + keys.BonusConstructionDrones, MidpointRounding.AwayFromZero);
                mecha.constructionModule.droneCount = ClampInt(drones, 0, ConstructionDroneCap);
            }

            // ---- Fleet expansion (ground + space, cap 12) ----
            ApplyFleet(mecha.groundCombatModule, b.GroundFleetCount, stats.CombatFleetCountBonus, keys.FleetCountBonus, 1, false);
            ApplyFleet(mecha.spaceCombatModule, b.SpaceFleetCount, stats.CombatFleetCountBonus, keys.FleetCountBonus, 3, true);

            // ---- GameHistoryData ----
            if (hb != null)
            {
                GameHistoryData h = CurrentHistory(mecha);
                if (h != null)
                {
                    WriteHistoryStats(h, hb, stats, keys);
                }
            }
        }

        private static void WriteHistoryStats(GameHistoryData h, HistoryBaseline b, CombatStatSheet stats, EffectiveCombatKeyBonuses keys)
        {
            if (h == null || b == null) return;

            // Apply v2 global weapon damage scales (shared by planetary turrets), captured/drift-tracked/restored via HistoryBaseline.
            float globalDmgBonus = stats.GlobalWeaponDamageBonusPct / 100.0f;
            h.kineticDamageScale = b.KineticDamageScale + globalDmgBonus;
            h.energyDamageScale = b.EnergyDamageScale + globalDmgBonus;
            h.blastDamageScale = b.BlastDamageScale + globalDmgBonus;
            h.magneticDamageScale = b.MagneticDamageScale + globalDmgBonus;

            h.globalHpEnhancement = b.GlobalHpEnhancement + stats.GlobalHpEnhancementPct / 100.0f;
            h.constructionDroneSpeed = b.ConstructionDroneSpeed * (1.0f + stats.ConstructionDroneSpeedBonus / 100.0f);
            h.constructionDroneMovement = b.ConstructionDroneMovement + stats.ConstructionDroneMovementBonus;
            h.autoReconstructSpeed = b.AutoReconstructSpeed + stats.AutoReconstructSpeedPct;

            // v2 fire-swarm talents boost both combat drones and space fleet ships; FleetMultiplier comes from CK-fire-15-2 (蜂群天灾).
            float fleetMult = (float)Math.Max(1.0, keys.FleetMultiplier);
            h.combatDroneDamageRatio = (b.CombatDroneDamageRatio + stats.CombatDroneDamagePct / 100.0f) * fleetMult;
            h.combatDroneROFRatio = (b.CombatDroneROFRatio + stats.CombatDroneRofPct / 100.0f) * fleetMult;
            h.combatDroneDurabilityRatio = (b.CombatDroneDurabilityRatio + stats.CombatDroneDurabilityPct / 100.0f) * fleetMult;
            h.combatDroneSpeedRatio = (b.CombatDroneSpeedRatio + stats.CombatDroneSpeedPct / 100.0f) * fleetMult;

            h.combatShipDamageRatio = (b.CombatShipDamageRatio + stats.CombatDroneDamagePct / 100.0f) * fleetMult;
            h.combatShipROFRatio = (b.CombatShipROFRatio + stats.CombatDroneRofPct / 100.0f) * fleetMult;
            h.combatShipDurabilityRatio = (b.CombatShipDurabilityRatio + stats.CombatDroneDurabilityPct / 100.0f) * fleetMult;
            h.combatShipSpeedRatio = (b.CombatShipSpeedRatio + stats.CombatDroneSpeedPct / 100.0f) * fleetMult;

            h.groundFleetPortCount = Math.Max(0, b.GroundFleetPortCount + keys.FleetPortCountBonus);
            h.spaceFleetPortCount = Math.Max(0, b.SpaceFleetPortCount + keys.FleetPortCountBonus);
        }

        private static void ApplyFleet(CombatModuleComponent module, int baselineCount, int sheetFleetBonus, int keyFleetBonus, int protoId, bool isSpace)
        {
            if (module == null) return;
            try
            {
                int target = baselineCount + sheetFleetBonus + keyFleetBonus;
                if (target < 0) target = 0;
                if (target > FleetCap) target = FleetCap;

                int oldLen = module.moduleFleets == null ? 0 : module.moduleFleets.Length;
                if (target > oldLen)
                {
                    int newLen = Math.Min(FleetCap, target);
                    if (module.moduleFleets == null)
                    {
                        module.moduleFleets = new ModuleFleet[newLen];
                    }
                    else if (module.moduleFleets.Length < newLen)
                    {
                        Array.Resize(ref module.moduleFleets, newLen);
                    }
                    if (module.moduleFleetPoses == null)
                    {
                        module.moduleFleetPoses = new Pose[newLen];
                    }
                    else if (module.moduleFleetPoses.Length < newLen)
                    {
                        Array.Resize(ref module.moduleFleetPoses, newLen);
                    }

                    for (int i = oldLen; i < newLen; i++)
                    {
                        module.moduleFleets[i] = ModuleFleet.Create(protoId);
                        if (!isSpace)
                        {
                            module.moduleFleets[i].SetItemId(-1, ItemProto.kFighterGroundIds[0]);
                        }
                        else
                        {
                            module.moduleFleets[i].SetItemId(-1, ItemProto.kFighterSpaceSmallIds[0], ECraftSize.Small);
                            module.moduleFleets[i].SetItemId(-1, ItemProto.kFighterSpaceLargeIds[0], ECraftSize.Large);
                        }
                    }

                    Transform[] fleetTrans = isSpace
                        ? Configs.combat.mechaSpaceFleetGroupDesc.fleetTrans
                        : Configs.combat.mechaGroundFleetGroupDesc.fleetTrans;
                    for (int i = oldLen; i < newLen; i++)
                    {
                        if (fleetTrans != null && fleetTrans.Length > 0)
                        {
                            int ti = i < fleetTrans.Length ? i : fleetTrans.Length - 1;
                            module.moduleFleetPoses[i].position = fleetTrans[ti].localPosition;
                            module.moduleFleetPoses[i].rotation = fleetTrans[ti].localRotation;
                        }
                    }
                }

                module.fleetCount = target;
            }
            catch (Exception ex)
            {
                Log("fleet expansion failed: " + ex.Message);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Native research drift (Mecha + GameHistoryData)
        // ------------------------------------------------------------------------------------------------

        private static void FoldNativeDrift(Mecha mecha)
        {
            if (mecha == null) return;

            if (_mechaBaseline != null && _lastAppliedMecha != null)
            {
                MechaBaseline current = CaptureMecha(mecha);
                MechaBaseline b = _mechaBaseline;
                MechaBaseline l = _lastAppliedMecha;

                // Native research adds flat values.
                DriftAdd(ref b.ReactorPowerGen, l.ReactorPowerGen, current.ReactorPowerGen);
                DriftAdd(ref b.CoreEnergyCap, l.CoreEnergyCap, current.CoreEnergyCap);
                DriftAdd(ref b.EnergyShieldCapacity, l.EnergyShieldCapacity, current.EnergyShieldCapacity);
                DriftAdd(ref b.EnergyShieldRadius, l.EnergyShieldRadius, current.EnergyShieldRadius);
                DriftAdd(ref b.HpMaxUpgrade, l.HpMaxUpgrade, current.HpMaxUpgrade);
                DriftAdd(ref b.WalkSpeed, l.WalkSpeed, current.WalkSpeed);
                DriftAdd(ref b.MaxSailSpeed, l.MaxSailSpeed, current.MaxSailSpeed);
                DriftAdd(ref b.MaxWarpSpeed, l.MaxWarpSpeed, current.MaxWarpSpeed);
                DriftAdd(ref b.ConstructionDroneCount, l.ConstructionDroneCount, current.ConstructionDroneCount);
                DriftAdd(ref b.GroundFleetCount, l.GroundFleetCount, current.GroundFleetCount);
                DriftAdd(ref b.SpaceFleetCount, l.SpaceFleetCount, current.SpaceFleetCount);

                // Native research assigns absolute values.
                DriftAbs(ref b.EnergyShieldUnlocked, l.EnergyShieldUnlocked, current.EnergyShieldUnlocked);
                DriftAbs(ref b.EnergyShieldBurstUnlocked, l.EnergyShieldBurstUnlocked, current.EnergyShieldBurstUnlocked);
                DriftAbs(ref b.HpMax, l.HpMax, current.HpMax);
                DriftAbs(ref b.EnergyShieldRechargeSpeed, l.EnergyShieldRechargeSpeed, current.EnergyShieldRechargeSpeed);

                // Weapon fields are not directly rewritten by native research; multiplicative drift for safety.
                DriftMul(ref b.LaserLocalDamage, l.LaserLocalDamage, current.LaserLocalDamage);
                DriftMul(ref b.LaserSpaceDamage, l.LaserSpaceDamage, current.LaserSpaceDamage);
                DriftMul(ref b.LaserLocalAttackRange, l.LaserLocalAttackRange, current.LaserLocalAttackRange);
                DriftMul(ref b.LaserSpaceAttackRange, l.LaserSpaceAttackRange, current.LaserSpaceAttackRange);
                DriftMul(ref b.LaserLocalEnergyCost, l.LaserLocalEnergyCost, current.LaserLocalEnergyCost);
                DriftMul(ref b.LaserSpaceEnergyCost, l.LaserSpaceEnergyCost, current.LaserSpaceEnergyCost);
                DriftMul(ref b.LaserLocalInterval, l.LaserLocalInterval, current.LaserLocalInterval);
                DriftMul(ref b.LaserSpaceInterval, l.LaserSpaceInterval, current.LaserSpaceInterval);
                DriftMul(ref b.LaserEnergyCapacity, l.LaserEnergyCapacity, current.LaserEnergyCapacity);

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

                DriftMul(ref b.WalkPower, l.WalkPower, current.WalkPower);
                DriftMul(ref b.JumpEnergy, l.JumpEnergy, current.JumpEnergy);
                DriftMul(ref b.ThrustPowerPerAcc, l.ThrustPowerPerAcc, current.ThrustPowerPerAcc);
                DriftMul(ref b.WarpKeepingPowerPerSpeed, l.WarpKeepingPowerPerSpeed, current.WarpKeepingPowerPerSpeed);
                DriftMul(ref b.WarpStartPowerPerSpeed, l.WarpStartPowerPerSpeed, current.WarpStartPowerPerSpeed);

                _lastAppliedMecha = current;
            }

            GameHistoryData history = CurrentHistory(mecha);
            if (_historyBaseline != null && _lastAppliedHistory != null && history != null && ReferenceEquals(history, _baselineHistory))
            {
                HistoryBaseline current = CaptureHistory(history);
                HistoryBaseline b = _historyBaseline;
                HistoryBaseline l = _lastAppliedHistory;

                // Native research adds flat values.
                DriftAdd(ref b.KineticDamageScale, l.KineticDamageScale, current.KineticDamageScale);
                DriftAdd(ref b.EnergyDamageScale, l.EnergyDamageScale, current.EnergyDamageScale);
                DriftAdd(ref b.BlastDamageScale, l.BlastDamageScale, current.BlastDamageScale);
                DriftAdd(ref b.MagneticDamageScale, l.MagneticDamageScale, current.MagneticDamageScale);
                DriftAdd(ref b.GlobalHpEnhancement, l.GlobalHpEnhancement, current.GlobalHpEnhancement);
                DriftAdd(ref b.ConstructionDroneSpeed, l.ConstructionDroneSpeed, current.ConstructionDroneSpeed);
                DriftAdd(ref b.ConstructionDroneMovement, l.ConstructionDroneMovement, current.ConstructionDroneMovement);
                DriftAdd(ref b.CombatDroneDamageRatio, l.CombatDroneDamageRatio, current.CombatDroneDamageRatio);
                DriftAdd(ref b.CombatDroneROFRatio, l.CombatDroneROFRatio, current.CombatDroneROFRatio);
                DriftAdd(ref b.CombatDroneDurabilityRatio, l.CombatDroneDurabilityRatio, current.CombatDroneDurabilityRatio);
                DriftAdd(ref b.CombatDroneSpeedRatio, l.CombatDroneSpeedRatio, current.CombatDroneSpeedRatio);
                DriftAdd(ref b.CombatShipDamageRatio, l.CombatShipDamageRatio, current.CombatShipDamageRatio);
                DriftAdd(ref b.CombatShipROFRatio, l.CombatShipROFRatio, current.CombatShipROFRatio);
                DriftAdd(ref b.CombatShipDurabilityRatio, l.CombatShipDurabilityRatio, current.CombatShipDurabilityRatio);
                DriftAdd(ref b.CombatShipSpeedRatio, l.CombatShipSpeedRatio, current.CombatShipSpeedRatio);
                DriftAdd(ref b.GroundFleetPortCount, l.GroundFleetPortCount, current.GroundFleetPortCount);
                DriftAdd(ref b.SpaceFleetPortCount, l.SpaceFleetPortCount, current.SpaceFleetPortCount);

                // Native research assigns absolute values.
                DriftAbs(ref b.AutoReconstructSpeed, l.AutoReconstructSpeed, current.AutoReconstructSpeed);

                _lastAppliedHistory = current;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Virtual secondary magazine (energy-only ammunition). Never touches warpStorage.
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
                    if (TryGetDefaultAmmoId(out itemId)) { slotIndex = current; return true; }
                }
                else if (IsUsableAmmo(currentId)) { slotIndex = current; itemId = currentId; return true; }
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
                if (data.nearPlanetId != planet.astroId) continue;
                float dx = data.lPos.x - playerPos.x;
                float dy = data.lPos.y - playerPos.y;
                float dz = data.lPos.z - playerPos.z;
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

        private static int LayeredInt(int baseline, double flat, double multiplier, int minimum = 0)
        {
            if (baseline < 0) baseline = 0;
            double value = (baseline + flat) * multiplier;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return minimum;
            if (value >= int.MaxValue) return int.MaxValue;
            int rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            return rounded < minimum ? minimum : rounded;
        }

        private static long LayeredLong(long baseline, double flat, double multiplier)
        {
            if (baseline < 0L) baseline = 0L;
            double value = (baseline + flat) * multiplier;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return 0L;
            if (value >= long.MaxValue) return long.MaxValue;
            return (long)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static float LayeredFloat(float baseline, double flat, double multiplier, float minimum = 0f)
        {
            if (baseline < 0f) baseline = 0f;
            double value = (baseline + flat) * multiplier;
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0) return minimum;
            if (value >= float.MaxValue) return float.MaxValue;
            float rounded = (float)value;
            return rounded < minimum ? minimum : rounded;
        }

        private static double LayeredDouble(double baseline, double flat, double multiplier)
        {
            if (double.IsNaN(baseline) || double.IsInfinity(baseline) || baseline < 0.0) baseline = 0.0;
            double value = (baseline + flat) * multiplier;
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0) return 0.0;
            return value;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            return value > max ? max : value;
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
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f) baseline = 0f;
            else baseline = value;
        }

        private static void DriftAbs(ref int baseline, int last, int current)
        {
            if (last != current) baseline = current < 0 ? 0 : current;
        }

        private static void DriftAbs(ref float baseline, float last, float current)
        {
            if (last != current) baseline = current < 0f ? 0f : current;
        }

        private static void DriftAbs(ref bool baseline, bool last, bool current)
        {
            if (last != current) baseline = current;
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
