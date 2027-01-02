using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>v2 native-driven workshop ordinary talent rules that have unambiguous finalized numbers.
    /// Pure computations only: inventory/output-space caps and per-building persistence belong to the host workshop.</summary>
    public static class WorkshopTalentPolicy
    {
        public const int StackCapFlatPerTw03Rank = 20;
        public const int BatchThreshold = 10;

        public struct BatchCompletionResult
        {
            public int Progress;
            public int GrantedExtraOutputs;
            public bool HasUngrantedThreshold;
        }
        public const int TimeReductionPctPerTw01Rank = 10;
        public const int PowerReductionPctPerTw02Rank = 12;
        public const int ConfiguredMinTimePercent = 25;
        public const int ConfiguredMinPowerPercent = 25;

        private static int ReducedByPercent(int baseValue, int pctPerRank, int effectiveRank, int minimumPercent)
        {
            if (baseValue < 0) throw new ArgumentOutOfRangeException(nameof(baseValue));
            if (minimumPercent < 0 || minimumPercent > 100) throw new ArgumentOutOfRangeException(nameof(minimumPercent), "Percentage floor must be 0..100.");
            int percent = Math.Max(minimumPercent, 100 - checked(pctPerRank * Math.Max(0, effectiveRank)));
            int result = (int)((long)baseValue * percent / 100);
            return baseValue > 0 ? Math.Max(1, result) : 0;
        }

        /// <summary>TW01: automatic cycle time after 10% reduction per effective rank, clamped to caller-supplied configured minimum percentage, then floored.</summary>
        public static int AutoCycleTicks(int baseTicks, int tw01EffectiveRank, int configuredMinimumTimePercent = ConfiguredMinTimePercent)
        {
            return ReducedByPercent(baseTicks, TimeReductionPctPerTw01Rank, tw01EffectiveRank, configuredMinimumTimePercent);
        }

        /// <summary>TW02: automatic cycle power after 12% reduction per effective rank, clamped to caller-supplied configured minimum percentage, then floored.</summary>
        public static int AutoPower(int basePower, int tw02EffectiveRank, int configuredMinimumPowerPercent = ConfiguredMinPowerPercent)
        {
            return ReducedByPercent(basePower, PowerReductionPctPerTw02Rank, tw02EffectiveRank, configuredMinimumPowerPercent);
        }

        /// <summary>TW03: managed M-class stack cap for one item in one alchemy building buffer.</summary>
        public static int ManagedBufferStackCap(int baseCap, int tw03EffectiveRank)
        {
            if (baseCap < 0) throw new ArgumentOutOfRangeException(nameof(baseCap));
            return checked(baseCap + StackCapFlatPerTw03Rank * Math.Max(0, tw03EffectiveRank));
        }

        /// <summary>TW04 accumulation per automatic completion: floor(tw04 * (1 + 0.10 * infA1Rank)), at least tw04 when tw04 > 0.</summary>
        private static int EffectiveAdd(int tw04EffectiveRank, int infA1Rank)
        {
            int tw04 = Math.Max(0, tw04EffectiveRank);
            int add = (int)Math.Floor(tw04 * (1.0 + 0.10 * Math.Max(0, infA1Rank)));
            if (tw04 > 0 && add < tw04) add = tw04;
            return add;
        }

        /// <summary>TW04: only an automatic completion accumulates rank points. Every full ten points requests one extra output and deducts ten.
        /// Manual completions neither accumulate nor reset existing automatic progress. Caller remains responsible for stock/output-space limits.</summary>
        public static int ApplyBatchCompletion(ref int progress, int tw04EffectiveRank, bool automatic, out int requestedExtraOutputs, int infA1Rank = 0)
        {
            if (progress < 0) progress = 0;
            requestedExtraOutputs = 0;
            if (!automatic) return progress;
            progress = checked(progress + EffectiveAdd(tw04EffectiveRank, infA1Rank));
            while (progress >= BatchThreshold) { progress -= BatchThreshold; requestedExtraOutputs++; }
            return progress;
        }

        /// <summary>TW04 production-safe form: each extra output is granted first; ten points are deducted only for a successfully granted item.
        /// If the callback refuses (output storage full / stock cap / no valid output), remaining >=10 points are retained for a later call without duplicating already granted items.
        /// Manual completions never touch progress or call the callback.</summary>
        public static BatchCompletionResult ApplyBatchCompletionTransactional(int progress, int tw04EffectiveRank, bool automatic, Func<bool> tryGrantOneExtra, int infA1Rank = 0)
        {
            if (progress < 0) progress = 0;
            if (!automatic) return new BatchCompletionResult { Progress = progress, GrantedExtraOutputs = 0, HasUngrantedThreshold = false };
            if (tryGrantOneExtra == null) throw new ArgumentNullException(nameof(tryGrantOneExtra));
            int available = checked(progress + EffectiveAdd(tw04EffectiveRank, infA1Rank)); int granted = 0;
            while (available >= BatchThreshold)
            {
                if (!tryGrantOneExtra()) break;
                available -= BatchThreshold; granted++;
            }
            return new BatchCompletionResult { Progress = available, GrantedExtraOutputs = granted, HasUngrantedThreshold = available >= BatchThreshold };
        }
    }

    /// <summary>Per-building TW04 state holder. Each workshop instance owns one object; caller persists ExportedProgress per building.</summary>
    public sealed class WorkshopBatchProgressState
    {
        public int Progress { get; private set; }
        public WorkshopBatchProgressState(int initialProgress = 0)
        {
            if (initialProgress < 0) throw new ArgumentOutOfRangeException(nameof(initialProgress));
            Progress = initialProgress;
        }
        public WorkshopTalentPolicy.BatchCompletionResult OnAutomaticCompletion(int tw04EffectiveRank, Func<bool> tryGrantOneExtra, int infA1Rank = 0)
        {
            WorkshopTalentPolicy.BatchCompletionResult result = WorkshopTalentPolicy.ApplyBatchCompletionTransactional(Progress, tw04EffectiveRank, true, tryGrantOneExtra, infA1Rank);
            Progress = result.Progress; return result;
        }
        public WorkshopTalentPolicy.BatchCompletionResult OnManualCompletion()
        {
            return WorkshopTalentPolicy.ApplyBatchCompletionTransactional(Progress, 0, false, null);
        }
        public int ExportedProgress { get { return Progress; } }
    }

    /// <summary>Per-workshop TW04 progress ledger keyed by a stable building identifier. Pure in-memory model; host persists Export() per building.</summary>
    public sealed class WorkshopBatchLedger
    {
        private readonly Dictionary<string, WorkshopBatchProgressState> states = new Dictionary<string, WorkshopBatchProgressState>(StringComparer.Ordinal);
        private static string Key(string buildingKey) { if (string.IsNullOrWhiteSpace(buildingKey)) throw new ArgumentException("A non-empty stable building key is required.", nameof(buildingKey)); return buildingKey; }

        public WorkshopBatchProgressState GetOrCreate(string buildingKey)
        {
            string k = Key(buildingKey); WorkshopBatchProgressState s;
            if (!states.TryGetValue(k, out s)) { s = new WorkshopBatchProgressState(); states[k] = s; }
            return s;
        }
        public WorkshopTalentPolicy.BatchCompletionResult OnAutomaticCompletion(string buildingKey, int tw04EffectiveRank, Func<bool> tryGrantOneExtra, int infA1Rank = 0)
        {
            return GetOrCreate(buildingKey).OnAutomaticCompletion(tw04EffectiveRank, tryGrantOneExtra, infA1Rank);
        }
        public WorkshopTalentPolicy.BatchCompletionResult OnManualCompletion(string buildingKey)
        {
            return GetOrCreate(buildingKey).OnManualCompletion();
        }
        public bool Remove(string buildingKey) { return states.Remove(Key(buildingKey)); }
        public Dictionary<string, int> ExportSnapshot()
        {
            var copy = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var kv in states) copy[kv.Key] = kv.Value.ExportedProgress;
            return copy;
        }
        public static WorkshopBatchLedger FromSnapshot(IDictionary<string, int> snapshot)
        {
            var ledger = new WorkshopBatchLedger(); if (snapshot == null) return ledger;
            foreach (var kv in snapshot) ledger.states[Key(kv.Key)] = new WorkshopBatchProgressState(kv.Value);
            return ledger;
        }
    }
}
