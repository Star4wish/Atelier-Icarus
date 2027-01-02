using System;
using System.Collections.Concurrent;
using System.Threading;
using AtelierIcarus.Core;

namespace AtelierIcarus
{
    /// <summary>XP event capture migrated from Dot's former player progression. Enemy factors/fog scan remain Dot; this class only produces trusted XP awards and read-only structured kill facts.</summary>
    internal static class TalentExperienceRuntime
    {
        internal static readonly ConcurrentQueue<int> Pending = new ConcurrentQueue<int>();
        internal static readonly ConcurrentQueue<DarkFogKillFact> PendingKills = new ConcurrentQueue<DarkFogKillFact>();
        internal static GameData World;
        private static long killSequence;
        private static int structuredCaptureFailureLogged;

        internal static void GroundKill(PlanetFactory __instance, int enemyId, ref CombatStat combatStat)
        {
            if (!IsEligible(__instance == null ? null : __instance.gameData, __instance == null ? null : __instance.enemyPool, enemyId, combatStat)) return;
            EnemyClass cls = CaptureGround(__instance, enemyId);
            Pending.Enqueue(ExperienceForClass(cls));
        }
        internal static void SpaceKill(SpaceSector __instance, int enemyId, ref CombatStat combatStat)
        {
            if (!IsEligible(__instance == null ? null : __instance.gameData, __instance == null ? null : __instance.enemyPool, enemyId, combatStat)) return;
            EnemyClass cls = CaptureSpace(__instance, enemyId);
            Pending.Enqueue(ExperienceForClass(cls));
        }
        private static int ExperienceForClass(EnemyClass cls)
        {
            switch (cls)
            {
                case EnemyClass.Elite: return TalentExperienceLedger.EliteKillExperience;
                case EnemyClass.Boss: return TalentExperienceLedger.BossKillExperience;
                default: return TalentExperienceLedger.KillExperience;
            }
        }
        private static bool IsEligible(GameData game, EnemyData[] enemies, int enemyId, CombatStat stat)
        {
            if (World == null || game != World || enemies == null || enemyId <= 0 || enemyId >= enemies.Length) return false;
            if (enemies[enemyId].id != enemyId || stat.hpMax <= 0 || stat.hp > 0) return false;
            SkillTarget lastCaster = stat.lastCaster;
            return lastCaster.type == ETargetType.Player || (lastCaster.id > 0 && (lastCaster.type == ETargetType.None || lastCaster.type == ETargetType.Craft));
        }
        private static EnemyClass CaptureGround(PlanetFactory factory, int enemyId)
        {
            try
            {
                if (factory == null || factory.enemyPool == null || enemyId <= 0 || enemyId >= factory.enemyPool.Length) return EnemyClass.Normal;
                EnemyData enemy = factory.enemyPool[enemyId];
                if (enemy.id != enemyId) return EnemyClass.Normal;
                int level = 1;
                bool isBossRoot = false;
                EnemyDFGroundSystem system = factory.enemySystem;
                if (system != null && system.bases != null && system.bases.buffer != null)
                {
                    int baseId = enemy.dfGBaseId > 0 ? enemy.dfGBaseId : (int)enemy.owner;
                    if (baseId > 0 && baseId < system.bases.buffer.Length)
                    {
                        DFGBaseComponent baseComp = system.bases.buffer[baseId];
                        if (baseComp != null && baseComp.id == baseId)
                        {
                            level = baseComp.evolve.level;
                            isBossRoot = baseComp.enemyId > 0 && baseComp.enemyId == enemyId;
                        }
                    }
                }
                EnemyClass cls = EnqueueFact(enemy, false, level, isBossRoot);
                if (isBossRoot && system != null && system.planet != null)
                {
                    EPlanetType planetType = system.planet.type;
                    if (planetType != EPlanetType.None) TalentMilestoneTracker.NotifyGroundBaseKilled(planetType);
                }
                return cls;
            }
            catch (Exception ex) { LogCaptureFailure("ground", ex); }
            return EnemyClass.Normal;
        }
        private static EnemyClass CaptureSpace(SpaceSector sector, int enemyId)
        {
            try
            {
                if (sector == null || sector.enemyPool == null || enemyId <= 0 || enemyId >= sector.enemyPool.Length) return EnemyClass.Normal;
                EnemyData enemy = sector.enemyPool[enemyId];
                if (enemy.id != enemyId) return EnemyClass.Normal;
                int level = 1;
                bool isBossRoot = false;
                EnemyDFHiveSystem hive = null;
                if (enemy.astroId > 0) hive = sector.GetHiveByAstroId(enemy.astroId);
                if (hive == null && enemy.originAstroId > 0) hive = sector.GetHiveByAstroId(enemy.originAstroId);
                if (hive != null)
                {
                    level = hive.evolve.level;
                    isBossRoot = hive.rootEnemyId > 0 && hive.rootEnemyId == enemyId;
                }
                return EnqueueFact(enemy, true, level, isBossRoot);
            }
            catch (Exception ex) { LogCaptureFailure("space", ex); }
            return EnemyClass.Normal;
        }
        private static EnemyClass EnqueueFact(EnemyData enemy, bool isSpace, int level, bool isBossRoot)
        {
            EnemyClass resolved = DarkFogKillPolicy.ResolveClass(enemy.protoId, isSpace, false, isBossRoot);
            string eventId = BuildKillEventId(isSpace, enemy.id, enemy.protoId);
            PendingKills.Enqueue(new DarkFogKillFact
            {
                EventId = eventId,
                EnemyProtoId = enemy.protoId,
                IsSpace = isSpace,
                IsElite = resolved == EnemyClass.Elite,
                IsBoss = resolved == EnemyClass.Boss,
                HiveOrBaseLevel = level,
                Roll0To99 = DeterministicRoll(eventId)
            });
            return resolved;
        }
        private static string BuildKillEventId(bool isSpace, int enemyId, int protoId)
        {
            long sequence = Interlocked.Increment(ref killSequence);
            return "df-" + (isSpace ? "s" : "g") + "-" + GameMain.gameTick + "-" + enemyId + "-" + protoId + "-" + sequence;
        }
        private static int DeterministicRoll(string eventId)
        {
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < eventId.Length; i++) { hash ^= eventId[i]; hash *= 16777619u; }
                return (int)(hash % 100u);
            }
        }
        internal static void ClearKillFacts()
        {
            DarkFogKillFact ignored;
            while (PendingKills.TryDequeue(out ignored)) { }
        }
        private static void LogCaptureFailure(string domain, Exception ex)
        {
            if (Interlocked.Exchange(ref structuredCaptureFailureLogged, 1) != 0) return;
            AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [DarkFogLoot] structured capture failed domain=" + domain + ";error=" + ex.GetType().Name + ":" + ex.Message);
        }
        internal static int DrainAmount()
        {
            long total = 0; int value; while (Pending.TryDequeue(out value)) total += value;
            return (int)System.Math.Min(int.MaxValue, total);
        }
    }
}
