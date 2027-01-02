using System.Collections.Generic;

namespace AtelierIcarus
{
    /// <summary>
    /// New v2 talent tech IDs are initialized by native SetForNewGame. Saves created by earlier development
    /// snapshots can legitimately miss those entries; add ONLY missing owned TechState entries with the same clean
    /// initial values native uses. Never overwrite an existing entry, never reward points/items or unlock a key.
    /// Removed v1 node IDs from older saves are simply not present in Specs and are ignored (never touched).
    /// </summary>
    internal static class NativeTalentStateRepair
    {
        internal static int LastAdded;
        internal static bool LastQualityCapBackfilled;
        public static void EnsureMissing(GameHistoryData history)
        {
            LastAdded = 0; if (history == null || history.techStates == null || LDB.techs == null || !AtelierTalentTechRegistration.AllRuntimeResolved) return;
            foreach (var spec in AtelierTalentTechRegistration.Specs)
            {
                if (history.techStates.ContainsKey(spec.PreferredId)) continue;
                TechProto proto = LDB.techs.Select(spec.PreferredId); if (proto == null) continue;
                var initial = new TechState(false, proto.Level, proto.MaxLevel, 0L, proto.GetHashNeeded(proto.Level), 0);
                history.techStates.Add(spec.PreferredId, initial); LastAdded++;
            }
            if (LastAdded > 0)
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [NativeTalentStateRepair] MISSING-OWNED-ONLY added=" + LastAdded + ";totalOwned=" + AtelierTalentTechRegistration.OwnedRuntimeTechIds.Count + ";existingNotTouched=true;unlocked=false;curLevel0;itemOrPointGrant=0;reason=owned tech IDs absent from earlier-dev save native dictionary; fresh-new-game path already initialized by SetForNewGame");
        }

        /// <summary>User-approved narrow exception: only when all 143 native talent states are already present,
        /// add the independent quality-cap-999 tech state at zero progress. Caller (save compatibility audit) enforces the 143-complete precondition.</summary>
        public static bool EnsureQualityCapZeroState(GameHistoryData history)
        {
            LastQualityCapBackfilled = false;
            bool added = EnsureIndependentZeroState(history, AtelierTalentTechRegistration.QualityCapTechRuntimeId, AtelierTalentTechRegistration.QualityCapTechPreferredId, "QUALITY-CAP");
            LastQualityCapBackfilled = added;
            return added;
        }

        /// <summary>Same narrow exception for the independent prism-research native tech (9220): zero progress only, never completion/XP/items.</summary>
        public static bool EnsurePrismResearchZeroState(GameHistoryData history)
        {
            return EnsureIndependentZeroState(history, AtelierTalentTechRegistration.PrismResearchTechRuntimeId, AtelierTalentTechRegistration.PrismResearchTechPreferredId, "PRISM-RESEARCH-9220");
        }

        private static bool EnsureIndependentZeroState(GameHistoryData history, int runtimeId, int preferredId, string tag)
        {
            if (history == null || history.techStates == null || LDB.techs == null) return false;
            int techId = runtimeId > 0 ? runtimeId : preferredId;
            if (history.techStates.ContainsKey(techId)) return false;
            TechProto proto = LDB.techs.Select(techId); if (proto == null) return false;
            var initial = new TechState(false, proto.Level, proto.MaxLevel, 0L, proto.GetHashNeeded(proto.Level), 0);
            history.techStates.Add(techId, initial);
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [NativeTalentStateRepair] " + tag + "-BACKFILL added=1;techId=" + techId + ";curLevel=0;maxLevel=" + proto.MaxLevel + ";unlocked=false;hash=0;itemOrPointGrant=0;scope=onlyWhen143NativeTalentStatesComplete;existingNotTouched=true");
            return true;
        }
    }
}
