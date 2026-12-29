using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>Canonical keys for the remaining nine milestone talent points: five hive first kills and four Dyson-sphere thresholds.</summary>
    public static class TalentMilestoneKeys
    {
        public const string HivePrefix = "hive.first.";
        public const string DysonPrefix = "dyson.completion.";

        /// <summary>Native EPlanetType spellings (0.10.35 spells the volcanic type "Vocano").</summary>
        public static readonly IReadOnlyList<string> HivePlanetTypes = new[] { "Vocano", "Ocean", "Desert", "Ice", "Gas" };
        public static readonly IReadOnlyList<int> DysonThresholds = new[] { 25, 50, 75, 100 };

        public static string HiveFirstKey(string planetTypeName)
        {
            return HivePrefix + (planetTypeName ?? string.Empty).Trim();
        }

        public static string DysonCompletionKey(int thresholdPercent)
        {
            return DysonPrefix + thresholdPercent;
        }

        public static IReadOnlyList<string> AllKeys
        {
            get
            {
                var keys = new List<string>(9);
                for (int i = 0; i < HivePlanetTypes.Count; i++) keys.Add(HiveFirstKey(HivePlanetTypes[i]));
                for (int i = 0; i < DysonThresholds.Count; i++) keys.Add(DysonCompletionKey(DysonThresholds[i]));
                return keys;
            }
        }
    }

    /// <summary>
    /// Idempotent separate ledger for the remaining nine milestone points. A key can be recorded once; after nine
    /// distinct keys are accepted every further key is rejected. The snapshot contains exactly the recorded keys.
    /// The ledger accepts any non-empty key so callers/tests can supply canonical keys; the plugin tracker uses
    /// TalentMilestoneKeys (five planet types plus four Dyson thresholds).
    /// </summary>
    public sealed class TalentMilestoneLedger
    {
        public const int MaxPoints = 9;
        private readonly List<string> recorded = new List<string>();
        private readonly HashSet<string> recordedSet = new HashSet<string>(StringComparer.Ordinal);

        public TalentMilestoneLedger() { }

        public TalentMilestoneLedger(IEnumerable<string> snapshot)
        {
            Import(snapshot);
        }

        public int TotalGranted { get { return recorded.Count; } }
        public int Capacity { get { return MaxPoints; } }
        public bool IsFull { get { return recorded.Count >= MaxPoints; } }

        /// <summary>Recorded milestone keys that have not yet been converted to real item rewards by the plugin pipeline.</summary>
        public IReadOnlyList<string> PendingKeys { get { return recorded.ToArray(); } }

        public IReadOnlyList<string> CompletedKeys { get { return recorded.ToArray(); } }

        public bool TryRecord(string milestoneKey)
        {
            string key = Normalize(milestoneKey);
            if (key.Length == 0) return false;
            if (recordedSet.Contains(key)) return false;
            if (recorded.Count >= MaxPoints) return false;
            recorded.Add(key);
            recordedSet.Add(key);
            return true;
        }

        public bool IsRecorded(string milestoneKey)
        {
            string key = Normalize(milestoneKey);
            return key.Length != 0 && recordedSet.Contains(key);
        }

        public string[] ExportSnapshot()
        {
            return recorded.ToArray();
        }

        public void Import(IEnumerable<string> snapshot)
        {
            recorded.Clear();
            recordedSet.Clear();
            if (snapshot == null) return;
            foreach (string raw in snapshot)
            {
                string key = Normalize(raw);
                if (key.Length == 0 || recordedSet.Contains(key)) continue;
                if (recorded.Count >= MaxPoints) break;
                recorded.Add(key);
                recordedSet.Add(key);
            }
        }

        public static TalentMilestoneLedger FromSnapshot(IEnumerable<string> snapshot)
        {
            var ledger = new TalentMilestoneLedger();
            ledger.Import(snapshot);
            return ledger;
        }

        private static string Normalize(string milestoneKey)
        {
            return (milestoneKey ?? string.Empty).Trim();
        }
    }

    /// <summary>
    /// Pure threshold helper for the four Dyson milestones. Runtime data feeds "constructed points" as
    /// (totalConstructedStructurePoint + totalConstructedCellPoint) and "total points" as
    /// (totalStructurePoint + totalCellPoint) of a single sphere; this class performs no game-state access.
    /// </summary>
    public static class DysonSphereMilestonePolicy
    {
        private static readonly int[] Empty = new int[0];

        public static IReadOnlyList<int> ThresholdsReached(long constructedPoints, long totalPoints)
        {
            if (constructedPoints <= 0 || totalPoints <= 0) return Empty;
            if (constructedPoints >= totalPoints)
                return new[] { 25, 50, 75, 100 };
            var reached = new List<int>(4);
            // Integer comparisons avoid floating-point boundary ambiguity. Point totals are far below overflow range.
            if (constructedPoints * 4L >= totalPoints) reached.Add(25);
            if (constructedPoints * 2L >= totalPoints) reached.Add(50);
            if (constructedPoints * 4L >= totalPoints * 3L) reached.Add(75);
            return reached.ToArray();
        }
    }
}
