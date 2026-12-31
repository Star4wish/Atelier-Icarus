using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AtelierIcarus.Core;

namespace AtelierIcarus
{
    /// <summary>
    /// Owns the milestone side of the remaining nine talent points. Verified game flow (DSP 0.10.35.29088):
    /// PlanetFactory.KillEnemyFinally calls EnemyDFGroundSystem.NotifyBaseKilled only for the enemy carrying
    /// dfGBaseId, and DFGBaseComponent.enemyId identifies that base-root enemy. EnemyDFGroundSystem.onBaseRemoved
    /// has no caller in the vanilla assembly, so it is not a trustworthy signal. The existing GroundKill prefix
    /// detects base-root kills (player/trusted-caster eligible) and enqueues the planet type; this tracker drains
    /// that queue every 120 game ticks and records the five EPlanetType first-kill keys.
    /// Dyson milestones are calculated from the game's own structure/cell point totals of each DysonSphere, with
    /// four keys at 25/50/75/100 percent; no Dyson sphere ever polls per frame.
    /// Every newly accepted key grants one real talent.point item through EngineHost.GrantMilestoneTalentItems,
    /// which uses the existing talentPointItemsPending pipeline. completedMilestoneKeys is the durable idempotence
    /// record. Debug/legacy numeric milestone backends are not invoked here.
    /// </summary>
    public static class TalentMilestoneTracker
    {
        private static readonly ConcurrentQueue<EPlanetType> PendingGroundBaseKills = new ConcurrentQueue<EPlanetType>();
        private static long _lastCheckTick = -1;

        /// <summary>Called by TalentExperienceRuntime when the killed ground enemy is the DFGBaseComponent's own enemyId (base core).</summary>
        internal static void NotifyGroundBaseKilled(EPlanetType planetType)
        {
            if (planetType != EPlanetType.None) PendingGroundBaseKills.Enqueue(planetType);
        }

        public static void ResetState()
        {
            EPlanetType ignored;
            while (PendingGroundBaseKills.TryDequeue(out ignored)) { }
            _lastCheckTick = -1;
        }

        /// <summary>Test-only visibility into the 120-tick throttle so a live self-test can restore it.</summary>
        internal static long LastCheckTickForSelfTest
        {
            get { return _lastCheckTick; }
            set { _lastCheckTick = value; }
        }

        /// <summary>
        /// Test-only entry: clears the 120-tick throttle and immediately runs the normal Update path so a live
        /// self-test can observe the current tick's queued ground-base kill without waiting for the next window.
        /// </summary>
        internal static void FlushForSelfTest()
        {
            _lastCheckTick = -1;
            Update();
        }

        /// <summary>Called by the plugin's main Update; heavy checks are rate-limited to 120 game ticks.</summary>
        public static void Update()
        {
            if (!AtelierSaveCompatibility.IsCompatible || DSPGame.IsMenuDemo || !GameMain.isRunning) return;
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            if (state == null || AtelierIcarusPlugin.Instance == null || AtelierIcarusPlugin.Instance.Host == null) return;
            long tick = GameMain.gameTick;
            if (_lastCheckTick >= 0 && tick - _lastCheckTick < 120) return;
            _lastCheckTick = tick;
            try { DrainGroundBaseKills(); }
            catch (Exception ex) { AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [TalentMilestone] base-kill drain failed: " + ex.Message); }
            try { CheckDysonMilestones(state); }
            catch (Exception ex) { AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [TalentMilestone] Dyson scan failed: " + ex.Message); }
        }

        private static void DrainGroundBaseKills()
        {
            EPlanetType planetType;
            while (PendingGroundBaseKills.TryDequeue(out planetType))
            {
                if (planetType == EPlanetType.None) continue;
                string key = TalentMilestoneKeys.HiveFirstKey(planetType.ToString());
                TryComplete(key, "ground-base-core-kill:" + planetType);
            }
        }

        private static void CheckDysonMilestones(PluginSaveState state)
        {
            GameData data = GameMain.data;
            if (data == null || data.dysonSpheres == null) return;
            for (int i = 0; i < data.dysonSpheres.Length; i++)
            {
                DysonSphere sphere = data.dysonSpheres[i];
                if (sphere == null) continue;
                long total = (long)sphere.totalStructurePoint + sphere.totalCellPoint;
                if (total <= 0) continue;
                long constructed = (long)sphere.totalConstructedStructurePoint + sphere.totalConstructedCellPoint;
                IReadOnlyList<int> thresholds = DysonSphereMilestonePolicy.ThresholdsReached(constructed, total);
                for (int j = 0; j < thresholds.Count; j++)
                {
                    int percent = thresholds[j];
                    string key = TalentMilestoneKeys.DysonCompletionKey(percent);
                    TryComplete(key, "dyson:" + percent + "%;sphere=" + i + ";points=" + constructed + "/" + total);
                }
            }
        }

        private static bool TryComplete(string milestoneKey, string source)
        {
            if (string.IsNullOrEmpty(milestoneKey)) return false;
            if (!AtelierSaveCompatibility.IsCompatible || DSPGame.IsMenuDemo) return false;
            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            EngineHost host = AtelierIcarusPlugin.Instance == null ? null : AtelierIcarusPlugin.Instance.Host;
            if (state == null || host == null) return false;
            if (state.completedMilestoneKeys == null) state.completedMilestoneKeys = new List<string>();
            TalentMilestoneLedger ledger = TalentMilestoneLedger.FromSnapshot(state.completedMilestoneKeys);
            if (!ledger.TryRecord(milestoneKey)) return false;
            state.completedMilestoneKeys.Add(milestoneKey);
            string grant = host.GrantMilestoneTalentItems(1);
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [TalentMilestone] COMPLETED key=" + milestoneKey + ";totalCompleted=" + ledger.TotalGranted + ";source=" + source + ";grant=" + grant);
            return true;
        }
    }
}
