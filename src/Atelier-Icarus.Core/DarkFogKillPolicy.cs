using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>
    /// Pure, deterministic classifier for black-fog kill facts. It never creates, spawns, buffs or otherwise changes
    /// enemies; it only maps an already-observed death into the Core loot vocabulary.
    ///
    /// Facts verified against Dyson Sphere Program 0.10.35.29088:
    ///   * EnemyProto has no explicit elite/boss flag and EnemyData has no level field.
    ///   * The authoritative level is EvolveData.level on the owning DFGBaseComponent (ground) or
    ///     EnemyDFHiveSystem (space); the runtime captures it before the entity is removed.
    ///   * Titan DS mutators (DSPMutators) expose no public elite/boss classification, so callers must pass
    ///     only facts they can prove. When a prototype has no verified flag, this policy stays conservative:
    ///     no automatic elite/boss upgrade.
    /// An explicit, empty-by-default prototype table is provided for verified mappings; it never
    /// guesses from proto ID ranges or display names. Callers opt in through
    /// RegisterDefaultVerifiedDsp01035Prototypes() for the seven prototypes captured from the live
    /// LDB.enemies dump (31 total prototypes loaded) on DSP 0.10.35.29642.
    /// </summary>
    public static class DarkFogKillPolicy
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 30;
        public const int MaxTier = 5;
        /// <summary>Current conservative normal-kill calibration-data drop chance. Callers may override per evaluation.</summary>
        public const int NormalCalibrationDropChancePercent = 15;

        private static readonly object PrototypeClassLock = new object();
        private static readonly Dictionary<int, EnemyClass> PrototypeClasses = new Dictionary<int, EnemyClass>();

        /// <summary>Registers a verified elite/boss override for a native enemy prototype. The built-in table is empty.</summary>
        public static void RegisterPrototypeClass(int enemyProtoId, EnemyClass enemyClass)
        {
            if (enemyProtoId <= 0) throw new ArgumentOutOfRangeException(nameof(enemyProtoId), "Enemy proto id must be positive.");
            if (enemyClass != EnemyClass.Normal && enemyClass != EnemyClass.Elite && enemyClass != EnemyClass.Boss)
                throw new ArgumentOutOfRangeException(nameof(enemyClass));
            lock (PrototypeClassLock) { PrototypeClasses[enemyProtoId] = enemyClass; }
        }

        public static bool TryGetPrototypeClass(int enemyProtoId, out EnemyClass enemyClass)
        {
            lock (PrototypeClassLock) { return PrototypeClasses.TryGetValue(enemyProtoId, out enemyClass); }
        }

        /// <summary>Clears explicit overrides (used by save/session resets and tests).</summary>
        public static void ClearPrototypeClasses()
        {
            lock (PrototypeClassLock) { PrototypeClasses.Clear(); }
        }

        /// <summary>
        /// Registers the seven live-verified Dark Fog prototype overrides and returns the number registered.
        /// Source: the real game's LDB.enemies capture in LogOutput.log on DSP 0.10.35.29642, where 31 total
        /// enemy prototypes were loaded. Boss: 8101 (中枢核心 / Central Core), 8120 (行星基地 / Planetary Base).
        /// Elite: 8111 (日蚀要塞 / Eclipse Fortress), 8112 (巨鲸 / Leviathan), 8116 (中继站 / Relay Station),
        /// 8119 (火种 / Seed), 8130 (守卫者 / Guardian). The table stays empty until a caller invokes this method,
        /// so pure Core tests of the conservative default remain unchanged.
        /// </summary>
        public static int RegisterDefaultVerifiedDsp01035Prototypes()
        {
            RegisterPrototypeClass(8101, EnemyClass.Boss);
            RegisterPrototypeClass(8120, EnemyClass.Boss);
            RegisterPrototypeClass(8111, EnemyClass.Elite);
            RegisterPrototypeClass(8112, EnemyClass.Elite);
            RegisterPrototypeClass(8116, EnemyClass.Elite);
            RegisterPrototypeClass(8119, EnemyClass.Elite);
            RegisterPrototypeClass(8130, EnemyClass.Elite);
            return 7;
        }

        /// <summary>
        /// Resolves the authoritative class from explicitly observed facts first, then an explicitly registered
        /// prototype override. If neither is present the result is Normal (safe/conservative default).
        /// isSpace is carried for future space-specific overrides but does not itself imply elite/boss.
        /// </summary>
        public static EnemyClass ResolveClass(int enemyProtoId, bool isSpace, bool isElite, bool isBoss)
        {
            if (isBoss) return EnemyClass.Boss;
            if (isElite) return EnemyClass.Elite;
            EnemyClass mapped;
            if (TryGetPrototypeClass(enemyProtoId, out mapped)) return mapped;
            return EnemyClass.Normal;
        }

        public static int NormalizeLevel(int level)
        {
            if (level < MinLevel) return MinLevel;
            if (level > MaxLevel) return MaxLevel;
            return level;
        }

        /// <summary>1-6 => T1, 7-12 => T2, 13-18 => T3, 19-24 => T4, 25-30 => T5; out-of-range values clamp safely.</summary>
        public static int TierForLevel(int level)
        {
            int normalized = NormalizeLevel(level);
            return Math.Min(MaxTier, (normalized - 1) / 6 + 1);
        }

        private static int NormalizeRoll(int roll0To99)
        {
            if (roll0To99 < 0) return 0;
            if (roll0To99 > 99) return 99;
            return roll0To99;
        }

        /// <summary>
        /// Deterministically classifies one kill. The returned LootEvent has no EventId; the caller owns the
        /// globally unique event id and assigns it before handing the event to the loot resolver.
        /// </summary>
        public static (LootEvent Event, bool NormalCalibrationDrop) Evaluate(
            int enemyProtoId, bool isSpace, bool isElite, bool isBoss, int hiveOrBaseLevel, int roll0To99,
            int normalCalibrationDropChancePercent = NormalCalibrationDropChancePercent)
        {
            EnemyClass enemyClass = ResolveClass(enemyProtoId, isSpace, isElite, isBoss);
            int tier = TierForLevel(hiveOrBaseLevel);
            int chance = normalCalibrationDropChancePercent;
            if (chance < 0) chance = 0;
            if (chance > 100) chance = 100;
            bool normalDrop = enemyClass == EnemyClass.Normal && NormalizeRoll(roll0To99) < chance;
            return (new LootEvent { EnemyClass = enemyClass, Tier = tier }, normalDrop);
        }

        /// <summary>Alias for callers that prefer classification terminology; identical deterministic semantics to Evaluate.</summary>
        public static (LootEvent Event, bool NormalCalibrationDrop) Classify(
            int enemyProtoId, bool isSpace, bool isElite, bool isBoss, int hiveOrBaseLevel, int roll0To99,
            int normalCalibrationDropChancePercent = NormalCalibrationDropChancePercent)
        {
            return Evaluate(enemyProtoId, isSpace, isElite, isBoss, hiveOrBaseLevel, roll0To99, normalCalibrationDropChancePercent);
        }
    }
}
