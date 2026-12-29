using System;
using AtelierIcarus.Core;

namespace AtelierIcarus
{
    /// <summary>Read-only structured kill fact captured by the existing kill prefixes; no enemy AI/spawn mutation is performed.</summary>
    internal sealed class DarkFogKillFact
    {
        public string EventId;
        public int EnemyProtoId;
        public bool IsSpace;
        public bool IsElite;
        public bool IsBoss;
        public int HiveOrBaseLevel;
        public int Roll0To99;
    }

    /// <summary>
    /// Main-thread consumer of captured Dark Fog kill facts. Loot resolution is delegated to the existing EngineHost;
    /// when the real package is full the event is still committed and undelivered item stacks are persisted in
    /// PluginSaveState.pendingLootItems, retried every 60 game ticks. Because the event is committed first, a full
    /// package can never cause the same kill to be granted twice.
    /// </summary>
    public static class DarkFogLootBridge
    {
        private static long _lastPendingRetryTick = -1;

        public static void Update()
        {
            if (!AtelierSaveCompatibility.IsCompatible || DSPGame.IsMenuDemo) return;
            if (!GameMain.isRunning || GameMain.mainPlayer == null || GameMain.mainPlayer.package == null) return;
            EngineHost host = AtelierIcarusPlugin.Instance == null ? null : AtelierIcarusPlugin.Instance.Host;
            if (host == null) return;

            DarkFogKillFact fact;
            while (TalentExperienceRuntime.PendingKills.TryDequeue(out fact))
            {
                if (fact == null) continue;
                Process(host, fact);
            }

            PluginSaveState state = AtelierIcarusPlugin.RuntimeTalentState;
            if (state == null || state.pendingLootItems == null || state.pendingLootItems.Count == 0) return;
            long tick = GameMain.gameTick;
            if (_lastPendingRetryTick >= 0 && tick - _lastPendingRetryTick < 60) return;
            _lastPendingRetryTick = tick;
            host.RetryPendingLootItems();
        }

        public static void ResetState()
        {
            _lastPendingRetryTick = -1;
            TalentExperienceRuntime.ClearKillFacts();
        }

        private static void Process(EngineHost host, DarkFogKillFact fact)
        {
            var classified = DarkFogKillPolicy.Evaluate(fact.EnemyProtoId, fact.IsSpace, fact.IsElite, fact.IsBoss, fact.HiveOrBaseLevel, fact.Roll0To99);
            LootEvent evt = classified.Event;
            evt.EventId = fact.EventId;
            string argument;
            if (evt.EnemyClass == EnemyClass.Boss) argument = "Boss|" + evt.EventId;
            else if (evt.EnemyClass == EnemyClass.Elite) argument = "Elite:" + evt.Tier + "|" + evt.EventId;
            else argument = "Normal:" + evt.Tier + (classified.NormalCalibrationDrop ? ":drop" : string.Empty) + "|" + evt.EventId;
            try
            {
                string result = host.GrantLootEvent(argument, true);
                if (!string.IsNullOrEmpty(result) && result.StartsWith("error=", StringComparison.Ordinal))
                    AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [DarkFogLoot] grant error event=" + evt.EventId + ";" + result);
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogError("[Atelier-Icarus] [DarkFogLoot] grant exception event=" + evt.EventId + ": " + ex);
            }
        }
    }
}
