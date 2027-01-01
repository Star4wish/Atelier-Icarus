using System;
using System.Reflection;
using System.Text;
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
        private static bool _enemyPrototypesLogged;

        /// <summary>Real live kills consumed by Update/Process (not self-test fixtures). Reset by self-tests.</summary>
        public static long RealKillsProcessed;
        public static long RealNormalKills;
        public static long RealEliteKills;
        public static long RealBossKills;
        public static long RealItemsDelivered;

        public static void ResetTelemetry()
        {
            RealKillsProcessed = 0;
            RealNormalKills = 0;
            RealEliteKills = 0;
            RealBossKills = 0;
            RealItemsDelivered = 0;
        }

        /// <summary>
        /// One-shot diagnostic for Wave C loot mapping: dumps every loaded enemy prototype as
        /// id:name:isSpace:combatModuleId so real DSP 0.10.35 + DSPMutators enemy IDs can be read from LogOutput.log.
        /// CombatModuleID is not a vanilla EnemyProto field; it is read via reflection so both vanilla and modded protos work.
        /// </summary>
        public static void LogEnemyPrototypes()
        {
            if (_enemyPrototypesLogged) return;
            _enemyPrototypesLogged = true;
            try
            {
                EnemyProto[] protos = LDB.enemies == null ? null : LDB.enemies.dataArray;
                if (protos == null)
                {
                    AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [DarkFogLoot] enemyProtos count=0 list=");
                    return;
                }
                var sb = new StringBuilder();
                int count = 0;
                for (int i = 0; i < protos.Length; i++)
                {
                    EnemyProto proto = protos[i];
                    if (proto == null) continue;
                    if (count > 0) sb.Append(',');
                    sb.Append(proto.ID).Append(':').Append(SanitizeEnemyName(proto.Name)).Append(':')
                        .Append(proto.IsSpace ? "1" : "0").Append(':').Append(CombatModuleIdOf(proto));
                    count++;
                }
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [DarkFogLoot] enemyProtos count=" + count + " list=" + sb);
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [DarkFogLoot] enemyProtoLog failed: " + ex);
            }
        }

        private static string SanitizeEnemyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "-";
            return name.Replace(',', '_').Replace(':', '_').Replace('\n', ' ').Replace('\r', ' ');
        }

        private static string CombatModuleIdOf(EnemyProto proto)
        {
            object value = TryReadCombatModuleMember(proto);
            if (value == null)
            {
                // EnemyProto.PrefabDesc is not a compile-time accessible member, so read it reflectively;
                // DSPMutators may hang the combat module on the prefab desc instead of the proto.
                object prefab = TryReadMember(proto, "PrefabDesc");
                if (prefab != null) value = TryReadCombatModuleMember(prefab);
            }
            return value == null ? "-1" : value.ToString();
        }

        private static object TryReadCombatModuleMember(object target)
        {
            object value = TryReadMember(target, "CombatModuleID");
            return value ?? TryReadMember(target, "CombatModuleId");
        }

        private static object TryReadMember(object target, string name)
        {
            if (target == null) return null;
            try
            {
                Type type = target.GetType();
                const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                FieldInfo field = type.GetField(name, flags);
                if (field != null) return field.GetValue(target);
                PropertyInfo property = type.GetProperty(name, flags);
                if (property != null && property.CanRead) return property.GetValue(target, null);
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Registers the seven live-verified DSP 0.10.35.29642 LDB.enemies prototype classes (boss 8101/8120,
        /// elite 8111/8112/8116/8119/8130) and logs the result once from DataPostLoad.
        /// </summary>
        public static void InitializeVerifiedPrototypes()
        {
            int count = DarkFogKillPolicy.RegisterDefaultVerifiedDsp01035Prototypes();
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [DarkFogLoot] verifiedProtos registered=" + count + " boss=8101,8120 elite=8111,8112,8116,8119,8130");
        }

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
                {
                    AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [DarkFogLoot] grant error event=" + evt.EventId + ";" + result);
                }
                else if (!string.IsNullOrEmpty(result) && result.IndexOf("duplicate=True", StringComparison.Ordinal) < 0)
                {
                    System.Threading.Interlocked.Increment(ref RealKillsProcessed);
                    if (evt.EnemyClass == EnemyClass.Boss) System.Threading.Interlocked.Increment(ref RealBossKills);
                    else if (evt.EnemyClass == EnemyClass.Elite) System.Threading.Interlocked.Increment(ref RealEliteKills);
                    else System.Threading.Interlocked.Increment(ref RealNormalKills);
                    AddDeliveredFromResult(result);
                }
            }
            catch (Exception ex)
            {
                AtelierIcarusPlugin.RuntimeLog?.LogError("[Atelier-Icarus] [DarkFogLoot] grant exception event=" + evt.EventId + ": " + ex);
            }
        }

        private static void AddDeliveredFromResult(string result)
        {
            if (string.IsNullOrEmpty(result)) return;
            const string marker = "delivered=";
            int start = result.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0) return;
            start += marker.Length;
            int end = result.IndexOf(';', start);
            if (end < 0) end = result.Length;
            string segment = result.Substring(start, end - start);
            if (segment.Length == 0 || segment == "0") return;
            long total = 0;
            string[] parts = segment.Split('+');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                int x = part.LastIndexOf('x');
                if (x < 0) x = part.LastIndexOf('X');
                if (x < 0) continue;
                int count;
                if (int.TryParse(part.Substring(x + 1), out count) && count > 0) total += count;
            }
            if (total > 0) System.Threading.Interlocked.Add(ref RealItemsDelivered, total);
        }
    }
}
