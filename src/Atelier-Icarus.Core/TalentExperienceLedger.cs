using System;

namespace AtelierIcarus.Core
{
    /// <summary>Player XP/level curve migrated from Dot-DSPMutators Icarus progression and uncapped for Atelier's native talent levels 1..100000.</summary>
    public static class TalentExperienceLedger
    {
        public const int MinimumLevel = 1;
        public const int MaximumLevel = 100000;
        public const int ResearchExperience = 100;
        public const int KillExperience = 5;
        public const int EliteKillExperience = 30;
        public const int BossKillExperience = 250;

        /// <summary>Total cumulative XP required to reach a level: 100*(L-1)+35*(L-1)*(L-2)/2. Long overflow-safe.</summary>
        public static long TotalExperienceForLevel(int level)
        {
            if (level < MinimumLevel || level > MaximumLevel) throw new ArgumentOutOfRangeException(nameof(level), "Level must be 1..100000.");
            long n = level - 1;
            return 100L * n + 35L * n * (n - 1) / 2;
        }
        public static int LevelForExperience(int totalExperience)
        {
            long xp = Math.Max(0L, (long)totalExperience); int level = MinimumLevel;
            while (level < MaximumLevel && xp >= TotalExperienceForLevel(level + 1)) level++;
            return level;
        }
        public static int AddExperienceClamped(int currentExperience, int award)
        {
            if (award < 0) throw new ArgumentOutOfRangeException(nameof(award));
            long sum = Math.Max(0L, (long)currentExperience) + award;
            return sum > int.MaxValue ? int.MaxValue : (int)sum;
        }
    }
}
