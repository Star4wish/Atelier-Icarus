using System;
using System.Collections.Generic;
using System.Linq;
using DSPCore;

namespace AtelierIcarus
{
    /// <summary>
    /// v1.2 release-blocker slice: hide vanilla mecha-upgrade technologies (page 1, 206 entries in target game)
    /// and clear their UnlockFunctions so new saves cannot research/apply legacy numeric effects alongside talents.
    /// This intentionally does not migrate old saves and does not reset already persisted Mecha fields on them.
    /// </summary>
    public static class AtelierOldTechReplacement
    {
        // Frozen from target DSP 0.10.35 live snapshot: exactly 206 vanilla tech IDs on the original Upgrade page.
        // Explicit IDs keep unrelated mod technologies outside this legacy replacement even if they use page 1 below 9000.
        private static readonly int[,] VanillaOldMechaRanges =
        {
            {2101,2106},{2201,2208},{2301,2307},{2401,2407},{2501,2506},{2601,2606},{2701,2706},{2801,2807},{2901,2906},{2951,2956},
            {3101,3106},{3201,3208},{3301,3306},{3311,3316},{3401,3407},{3501,3510},{3601,3606},{3701,3706},{3801,3803},{3901,3904},
            {4001,4005},{4101,4104},{4201,4206},{5001,5006},{5101,5106},{5201,5206},{5301,5305},{5401,5405},{5601,5605},{5701,5705},
            {5801,5807},{5901,5907},{6001,6006},{6101,6106}
        };
        public static readonly IReadOnlyCollection<int> VanillaOldMechaTechIds = BuildWhitelist();
        private static HashSet<int> BuildWhitelist()
        {
            var ids = new HashSet<int>();
            for (int r = 0; r < VanillaOldMechaRanges.GetLength(0); r++)
                for (int id = VanillaOldMechaRanges[r, 0]; id <= VanillaOldMechaRanges[r, 1]; id++) ids.Add(id);
            if (ids.Count != 206 || ids.Min() != 2101 || ids.Max() != 6106) throw new InvalidOperationException("Frozen vanilla old-mecha whitelist integrity failure: " + ids.Count);
            return ids;
        }
        public static int HiddenCount { get; private set; }
        public static string LastSummary { get; private set; } = "not-run";
        public static void Apply(ProtoPhaseContext ctx)
        {
            if (ctx == null) { LastSummary = "context-null"; return; }
            var ids = new List<int>(); var skippedOwned = new List<int>();
            foreach (int id in VanillaOldMechaTechIds.OrderBy(x => x))
            {
                TechProto tech; if (!ctx.TryGetTech(id, out tech) || tech == null || tech.page != 1) continue;
                if (AtelierTalentTechRegistration.OwnedRuntimeTechIds.Contains(id)) { skippedOwned.Add(id); continue; }
                // Preserve UnlockValues because vanilla GameHistoryData.Import indexes UnlockValues[0]/[1] for techs 2701..2706 without length checks;
                // GameHistoryData.UnlockTech iterates UnlockFunctions.Length, so clearing UnlockFunctions prevents all legacy effects.
                tech.Published = false; tech.IsHiddenTech = true; tech.IsObsolete = true; tech.UnlockFunctions = Array.Empty<int>();
                ids.Add(id);
            }
            HiddenCount = ids.Count;
            LastSummary = "phase=DataFinalFixes;whitelistCount=" + VanillaOldMechaTechIds.Count + ";hiddenOldMechaTechs=" + ids.Count + ";idMin=" + (ids.Count == 0 ? 0 : ids.Min()) + ";idMax=" + (ids.Count == 0 ? 0 : ids.Max()) + ";ownedSkipped=" + string.Join(",", skippedOwned) + ";published=false;isHiddenTech=true;isObsolete=true;unlockFunctions=0;unlockValues=preservedForImportCompat;explicitVanillaIds:" + string.Join(",", ids);
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [OldTechReplacement] " + LastSummary);
        }
        public static string DescribeRuntime(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "postload-context-null";
            TechProto ordinary; ctx.TryGetTech(1001, out ordinary);
            TechProto owned; ctx.TryGetTech(AtelierTalentTechRegistration.Tw04PreferredId, out owned);
            TechProto qualityCap; ctx.TryGetTech(AtelierTalentTechRegistration.QualityCapTechPreferredId, out qualityCap);
            int hidden = 0, withFunctions = 0, published = 0, notObsolete = 0;
            foreach (int id in VanillaOldMechaTechIds)
            {
                TechProto t; if (!ctx.TryGetTech(id, out t) || t == null || t.page != 1 || AtelierTalentTechRegistration.OwnedRuntimeTechIds.Contains(id)) continue;
                if (t.IsHiddenTech) hidden++;
                if (!t.IsObsolete) notObsolete++;
                if (t.UnlockFunctions != null && t.UnlockFunctions.Length > 0) withFunctions++;
                if (t.Published) published++;
            }
            return "whitelistCount=" + VanillaOldMechaTechIds.Count + ";oldMechaPage1CheckedHidden=" + hidden + ";stillPublished=" + published + ";stillNotObsolete=" + notObsolete + ";stillWithUnlockFunctions=" + withFunctions
                + ";ordinaryTech1001Page=" + (ordinary == null ? -1 : ordinary.page) + ";;ordinaryPublished=" + (ordinary != null && ordinary.Published)
                + ";ownedTW04Found=" + (owned != null) + ";ownedPublished=" + (owned != null && owned.Published) + ";ownedHidden=" + (owned != null && owned.IsHiddenTech) + ";ownedObsolete=" + (owned != null && owned.IsObsolete)
                + ";qualityCap999TechFound=" + (qualityCap != null) + ";qualityCapPublished=" + (qualityCap != null && qualityCap.Published) + ";qualityCapHidden=" + (qualityCap != null && qualityCap.IsHiddenTech) + ";qualityCapObsolete=" + (qualityCap != null && qualityCap.IsObsolete) + ";qualityCapInOldWhitelist=" + VanillaOldMechaTechIds.Contains(AtelierTalentTechRegistration.QualityCapTechPreferredId);
        }
    }
}
