using System;
using System.Linq;

namespace AtelierIcarus
{
    /// <summary>Production save policy: only new games created with this mod installed (native SetForNewGame created all owned TechStates).
    /// Saves that never had this mod are not migrated or silently bootstrapped.
    /// User-approved exception: a save already holding all 219 native talent states (created with Atelier-Icarus installed by an earlier
    /// development build) may receive ONLY the missing later-added independent tech states (quality-cap-999, prism-research) at zero progress.</summary>
    public static class AtelierSaveCompatibility
    {
        public const int ExpectedTalentOwnedCount = 219;
        public const int ExpectedOwnedNativeStateCount = 221;
        public static bool LastChecked { get; private set; }
        public static bool IsCompatible { get; private set; }
        public static int MissingCount { get; private set; }
        public static bool QualityCapStateMissing { get; private set; }
        public static bool PrismResearchStateMissing { get; private set; }
        public static bool QualityCapZeroStateBackfilled { get; private set; }
        public static bool PrismResearchZeroStateBackfilled { get; private set; }
        private static int _lastLogged = -1;
        public static bool Audit(GameHistoryData history)
        {
            if (history == null || history.techStates == null || AtelierTalentTechRegistration.Specs.Count != ExpectedTalentOwnedCount) return false;
            LastChecked = true;
            MissingCount = AtelierTalentTechRegistration.Specs.Count(s => !history.techStates.ContainsKey(s.PreferredId));
            int capTechId = AtelierTalentTechRegistration.QualityCapTechRuntimeId > 0 ? AtelierTalentTechRegistration.QualityCapTechRuntimeId : AtelierTalentTechRegistration.QualityCapTechPreferredId;
            int prismTechId = AtelierTalentTechRegistration.PrismResearchTechRuntimeId > 0 ? AtelierTalentTechRegistration.PrismResearchTechRuntimeId : AtelierTalentTechRegistration.PrismResearchTechPreferredId;
            bool capPresent = history.techStates.ContainsKey(capTechId);
            bool prismPresent = history.techStates.ContainsKey(prismTechId);
            bool backfilled = false, prismBackfilled = false;
            if (MissingCount == 0)
            {
                // Only complete-219 saves created with this mod (earlier development builds) get missing later independent states at zero progress; no completion/XP/items.
                if (!capPresent) { backfilled = NativeTalentStateRepair.EnsureQualityCapZeroState(history); capPresent = backfilled || history.techStates.ContainsKey(capTechId); }
                if (!prismPresent) { prismBackfilled = NativeTalentStateRepair.EnsurePrismResearchZeroState(history); prismPresent = prismBackfilled || history.techStates.ContainsKey(prismTechId); }
            }
            QualityCapStateMissing = !capPresent;
            PrismResearchStateMissing = !prismPresent;
            QualityCapZeroStateBackfilled = backfilled;
            PrismResearchZeroStateBackfilled = prismBackfilled;
            IsCompatible = MissingCount == 0 && capPresent && prismPresent;
            int state = IsCompatible ? 0 : (MissingCount > 0 ? MissingCount : 1000 + (capPresent ? 0 : 1) + (prismPresent ? 0 : 2));
            if (state != _lastLogged || backfilled || prismBackfilled)
            {
                _lastLogged = state;
                if (IsCompatible) AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [SaveCompatibility] COMPATIBLE ownedNativeStates=" + ExpectedOwnedNativeStateCount + "/" + ExpectedOwnedNativeStateCount + " (219 talents + qualityCap999#" + capTechId + " + prismResearch#" + prismTechId + ") policy=new-save-only" + (backfilled ? ";qualityCapZeroStateBackfilled=true;backfillOnlyForComplete219=true" : "") + (prismBackfilled ? ";prismResearchZeroStateBackfilled=true;backfillOnlyForComplete219=true" : ""));
                else AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [SaveCompatibility] INCOMPATIBLE missingOwnedNativeStates=" + MissingCount + "/219;missingQualityCapState=" + QualityCapStateMissing + ";missingPrismResearchState=" + PrismResearchStateMissing + "; mod progression disabled; no repair/no grants; requires a new game created with Atelier-Icarus installed");
            }
            return IsCompatible;
        }
    }
}
