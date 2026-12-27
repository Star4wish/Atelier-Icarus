using System;

namespace AtelierIcarus.Core
{
    /// <summary>Player XP/level curve migrated from Dot-DSPMutators Icarus progression and capped for Atelier's native talent levels 1..50.</summary>
    public static class TalentExperienceLedger
    {
        public const int MinimumLevel = 1;
        public const int MaximumLevel = 50;
        public const int ResearchExperience = 100;
        public const int KillExperience = 5;

        /// <summary>Total cumulative XP required to reach a level: 100*(L-1)+35*(L-1)*(L-2)/2.</summary>
        public static int TotalExperienceForLevel(int level)
        {
            if (level < MinimumLevel || level > MaximumLevel) throw new ArgumentOutOfRangeException(nameof(level), "Level must be 1..50.");
            long n = level - 1;
            return checked((int)(100L * n + 35L * n * (n - 1) / 2));
        }
        public static int LevelForExperience(int totalExperience)
        {
            int xp = Math.Max(0, totalExperience); int level = MinimumLevel;
            while (level < MaximumLevel && xp >= TotalExperienceForLevel(level + 1)) level++;
            return level;
        }
        public static int AddExperienceClamped(int currentExperience, int award)
        {
            if (award < 0) throw new ArgumentOutOfRangeException(nameof(award));
            int current = Math.Max(0, currentExperience), cap = TotalExperienceForLevel(MaximumLevel);
            return (int)Math.Min((long)cap, (long)current + award);
        }
    }
}
