using System.Collections.Concurrent;
using AtelierIcarus.Core;

namespace AtelierIcarus
{
    /// <summary>XP event capture migrated from Dot's former player progression. Enemy factors/fog scan remain Dot; this class only produces trusted XP awards.</summary>
    internal static class TalentExperienceRuntime
    {
        internal static readonly ConcurrentQueue<int> Pending = new ConcurrentQueue<int>();
        internal static GameData World;

        internal static void GroundKill(PlanetFactory __instance, int enemyId, ref CombatStat combatStat)
        {
            Queue(__instance == null ? null : __instance.gameData, __instance == null ? null : __instance.enemyPool, enemyId, combatStat);
        }
        internal static void SpaceKill(SpaceSector __instance, int enemyId, ref CombatStat combatStat)
        {
            Queue(__instance == null ? null : __instance.gameData, __instance == null ? null : __instance.enemyPool, enemyId, combatStat);
        }
        private static void Queue(GameData game, EnemyData[] enemies, int enemyId, CombatStat stat)
        {
            if (World == null || game != World || enemies == null || enemyId <= 0 || enemyId >= enemies.Length) return;
            if (enemies[enemyId].id != enemyId || stat.hpMax <= 0 || stat.hp > 0) return;
            SkillTarget lastCaster = stat.lastCaster;
            if (lastCaster.type == ETargetType.Player || (lastCaster.id > 0 && (lastCaster.type == ETargetType.None || lastCaster.type == ETargetType.Craft)))
                Pending.Enqueue(TalentExperienceLedger.KillExperience);
        }
        internal static int DrainAmount()
        {
            long total = 0; int value; while (Pending.TryDequeue(out value)) total += value;
            return (int)System.Math.Min(int.MaxValue, total);
        }
    }
}
