using System;
using System.Collections.Generic;
using System.Linq;
using DSPCore;
using UnityEngine;

namespace AtelierIcarus
{
    /// <summary>
    /// v1.2 release-blocker slice (Issue 3 re-layout): hide only the 16 mecha/combat upgrade families (99 vanilla technologies,
    /// excluding 2901..2906 Drive Engine), keep the 17 retained upgrade lines (101) published and repaginate the whole native
    /// Upgrade page: upper half = retained vanilla lines, lower half = Atelier talent technologies. Hidden technologies lose
    /// UnlockFunctions so no legacy numeric effect can apply alongside talents.
    /// </summary>
    public static class AtelierOldTechReplacement
    {
        // Frozen from target DSP 0.10.35: exactly 99 vanilla mecha/combat upgrade technology IDs (2901..2906 Drive Engine retained).
        private static readonly int[,] HiddenMechaRanges =
        {
            {2101,2106},{2201,2208},{2401,2407},{2501,2506},{2601,2606},{2801,2807},
            {5001,5006},{5101,5106},{5201,5206},{6101,6106},{5301,5305},{5401,5405},{5601,5605},
            {5801,5807},{5901,5907},{6001,6006}
        };
        // Frozen from target DSP 0.10.35: exactly 101 retained vanilla upgrade technologies (including 2901..2906 Drive Engine).
        // 3301..3306 (vanilla deprecated out-of-tree entries) are deliberately in neither list.
        private static readonly int[,] RetainedVanillaRanges =
        {
            {4101,4104},{3601,3606},{3901,3904},
            {2901,2906},{2301,2307},{2701,2706},{2951,2956},{3701,3706},
            {3311,3316},{4001,4005},{3401,3407},{3501,3510},{3801,3803},
            {3101,3106},{4201,4206},{3201,3208},{5701,5705}
        };
        private sealed class RetainedLine
        {
            public int Start, End;
            public float Y, XStart = 5f, XStep = 4f;
        }
        // Page-1 upper half: 4 functional groups, top to bottom; X starts at 5 and advances +4 per level.
        private static readonly RetainedLine[] RetainedLines =
        {
            new RetainedLine { Start = 4101, End = 4104, Y = 46f },
            new RetainedLine { Start = 3601, End = 3606, Y = 42f },
            new RetainedLine { Start = 3901, End = 3904, Y = 38f },
            new RetainedLine { Start = 2901, End = 2906, Y = 32f },
            new RetainedLine { Start = 2301, End = 2307, Y = 28f },
            new RetainedLine { Start = 2701, End = 2706, Y = 24f },
            new RetainedLine { Start = 2951, End = 2956, Y = 20f },
            new RetainedLine { Start = 3701, End = 3706, Y = 16f },
            new RetainedLine { Start = 3311, End = 3316, Y = 10f },
            new RetainedLine { Start = 4001, End = 4005, Y = 6f },
            new RetainedLine { Start = 3401, End = 3407, Y = 2f },
            new RetainedLine { Start = 3501, End = 3510, Y = -2f },
            // 3801..3803 sit directly below 3508..3510 (X = 33/37/41).
            new RetainedLine { Start = 3801, End = 3803, Y = -6f, XStart = 33f },
            new RetainedLine { Start = 3101, End = 3106, Y = -12f },
            new RetainedLine { Start = 4201, End = 4206, Y = -16f },
            new RetainedLine { Start = 3201, End = 3208, Y = -20f },
            new RetainedLine { Start = 5701, End = 5705, Y = -24f },
        };
        private const int MaxAuditTechId = 12000;
        private const float MinSafeNodeDistance = 2.5f;
        // Vanilla page-1 tech 2099 "综合飞控系统" is neither a mecha tech nor one of the 17 frozen retained lines, yet it is
        // visible in the game. It gets a reserved empty slot in the logistics group so the whole page stays overlap-free.
        private static readonly int[] ExtraVisibleVanillaIds = { 2099 };
        private static readonly Vector2[] ExtraVisibleVanillaPositions = { new Vector2(29f, 10f) };

        public static readonly IReadOnlyCollection<int> VanillaOldMechaTechIds = BuildWhitelist();
        public static readonly IReadOnlyCollection<int> RetainedVanillaTechIds = BuildRetained();
        private static HashSet<int> BuildWhitelist()
        {
            var ids = new HashSet<int>();
            for (int r = 0; r < HiddenMechaRanges.GetLength(0); r++)
                for (int id = HiddenMechaRanges[r, 0]; id <= HiddenMechaRanges[r, 1]; id++) ids.Add(id);
            if (ids.Count != 99 || ids.Min() != 2101 || ids.Max() != 6106) throw new InvalidOperationException("Frozen vanilla old-mecha whitelist integrity failure: " + ids.Count);
            return ids;
        }
        private static HashSet<int> BuildRetained()
        {
            var ids = new HashSet<int>();
            for (int r = 0; r < RetainedVanillaRanges.GetLength(0); r++)
                for (int id = RetainedVanillaRanges[r, 0]; id <= RetainedVanillaRanges[r, 1]; id++) ids.Add(id);
            if (ids.Count != 101 || ids.Min() != 2301 || ids.Max() != 5705) throw new InvalidOperationException("Frozen retained vanilla upgrade integrity failure: " + ids.Count);
            if (ids.Overlaps(VanillaOldMechaTechIds)) throw new InvalidOperationException("Retained/hidden vanilla tech sets must be disjoint.");
            return ids;
        }
        private static Vector2 RetainedPosition(int id)
        {
            for (int i = 0; i < RetainedLines.Length; i++)
            {
                RetainedLine line = RetainedLines[i];
                if (id < line.Start || id > line.End) continue;
                return new Vector2(line.XStart + (id - line.Start) * line.XStep, line.Y);
            }
            return new Vector2(5f, 46f);
        }

        public static int HiddenCount { get; private set; }
        public static int RetainedCount { get; private set; }
        public static int CleanedExplicitPrereqs { get; private set; }
        public static int CleanedImplicitPrereqs { get; private set; }
        public static int Page1VisibleCount { get; private set; }
        public static int Page1CollisionPairs { get; private set; }
        public static float Page1MinDistance { get; private set; } = float.NaN;
        public static string LastSummary { get; private set; } = "not-run";
        // Up to 8 overlapping visible page-1 tech pairs, e.g. "2901(x)@5,32 <-> 3001(y)@5,32 dist=0".
        public static string LastCollisionDetail { get; private set; } = string.Empty;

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

            // Re-layout the 101 retained vanilla lines into the upper half of the Upgrade page.
            RetainedCount = 0;
            foreach (int id in RetainedVanillaTechIds.OrderBy(x => x))
            {
                TechProto tech; if (!ctx.TryGetTech(id, out tech) || tech == null || tech.page != 1) continue;
                if (tech.IsHiddenTech || !tech.Published) continue;
                tech.Position = RetainedPosition(id);
                RetainedCount++;
            }
            for (int i = 0; i < ExtraVisibleVanillaIds.Length; i++)
            {
                TechProto extra; if (!ctx.TryGetTech(ExtraVisibleVanillaIds[i], out extra) || extra == null || extra.page != 1) continue;
                if (extra.IsHiddenTech || !extra.Published || extra.IsObsolete) continue;
                extra.Position = ExtraVisibleVanillaPositions[i];
            }

            // Remove every hidden-mecha prerequisite reference from all non-hidden technologies (explicit and implicit),
            // so the retained page-1 tree and every other vanilla/mod tech cannot be soft-locked behind the hidden set.
            CleanedExplicitPrereqs = 0; CleanedImplicitPrereqs = 0;
            for (int scan = 1; scan <= MaxAuditTechId; scan++)
            {
                TechProto tech; if (!ctx.TryGetTech(scan, out tech) || tech == null) continue;
                if (tech.IsHiddenTech) continue;
                CleanedExplicitPrereqs += RemoveHiddenPrereqs(ref tech.PreTechs);
                CleanedImplicitPrereqs += RemoveHiddenPrereqs(ref tech.PreTechsImplicit);
            }

            AuditPage1Layout(ctx);
            LastSummary = "phase=DataFinalFixes;hiddenWhitelistCount=" + VanillaOldMechaTechIds.Count + ";retainedWhitelistCount=" + RetainedVanillaTechIds.Count
                + ";hiddenOldMechaTechs=" + ids.Count + ";idMin=" + (ids.Count == 0 ? 0 : ids.Min()) + ";idMax=" + (ids.Count == 0 ? 0 : ids.Max())
                + ";ownedSkipped=" + string.Join(",", skippedOwned) + ";retainedPositioned=" + RetainedCount
                + ";extraVisibleVanillaRepositioned=2099@29,10"
                + ";cleanedExplicitPrereqs=" + CleanedExplicitPrereqs + ";cleanedImplicitPrereqs=" + CleanedImplicitPrereqs
                + ";page1VisibleTechs=" + Page1VisibleCount + ";page1Collisions=" + Page1CollisionPairs + ";page1MinDistance=" + Page1MinDistance.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                + ";published=false;isHiddenTech=true;isObsolete=true;unlockFunctions=0;unlockValues=preservedForImportCompat;explicitVanillaIds:" + string.Join(",", ids);
            if (!string.IsNullOrEmpty(LastCollisionDetail)) LastSummary += ";collisionDetail=[" + LastCollisionDetail + "]";
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [OldTechReplacement] " + LastSummary);
        }

        private static int RemoveHiddenPrereqs(ref int[] prereqs)
        {
            if (prereqs == null || prereqs.Length == 0) return 0;
            int removed = 0;
            var kept = new List<int>(prereqs.Length);
            for (int i = 0; i < prereqs.Length; i++)
            {
                if (VanillaOldMechaTechIds.Contains(prereqs[i])) removed++; else kept.Add(prereqs[i]);
            }
            if (removed > 0) prereqs = kept.ToArray();
            return removed;
        }

        private static void AuditPage1Layout(ProtoPhaseContext ctx)
        {
            var visible = new List<TechProto>();
            for (int scan = 1; scan <= MaxAuditTechId; scan++)
            {
                TechProto tech; if (!ctx.TryGetTech(scan, out tech) || tech == null) continue;
                if (tech.page != 1 || !tech.Published || tech.IsHiddenTech || tech.IsObsolete) continue;
                visible.Add(tech);
            }
            Page1VisibleCount = visible.Count;
            int collisions = 0; float min = float.MaxValue;
            var details = new List<string>(8);
            for (int i = 0; i < visible.Count; i++)
            {
                for (int j = i + 1; j < visible.Count; j++)
                {
                    float dx = visible[i].Position.x - visible[j].Position.x;
                    float dy = visible[i].Position.y - visible[j].Position.y;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist < min) min = dist;
                    if (dist < MinSafeNodeDistance)
                    {
                        collisions++;
                        if (details.Count < 8)
                        {
                            details.Add(visible[i].ID + "(" + visible[i].Name + ")@" + visible[i].Position.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ","
                                + visible[i].Position.y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                                + " <-> " + visible[j].ID + "(" + visible[j].Name + ")@" + visible[j].Position.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ","
                                + visible[j].Position.y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                                + " dist=" + dist.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                        }
                    }
                }
            }
            Page1CollisionPairs = collisions;
            Page1MinDistance = visible.Count < 2 ? float.NaN : min;
            LastCollisionDetail = details.Count == 0 ? string.Empty : string.Join("; ", details);
        }

        public static string DescribeRuntime(ProtoPhaseContext ctx)
        {
            if (ctx == null) return "postload-context-null";
            TechProto ordinary; ctx.TryGetTech(1001, out ordinary);
            TechProto owned; ctx.TryGetTech(AtelierTalentTechRegistration.Tw04PreferredId, out owned);
            TechProto qualityCap; ctx.TryGetTech(AtelierTalentTechRegistration.QualityCapTechPreferredId, out qualityCap);
            TechProto prism; ctx.TryGetTech(AtelierTalentTechRegistration.PrismResearchTechPreferredId, out prism);
            int hidden = 0, withFunctions = 0, published = 0, notObsolete = 0;
            foreach (int id in VanillaOldMechaTechIds)
            {
                TechProto t; if (!ctx.TryGetTech(id, out t) || t == null || t.page != 1 || AtelierTalentTechRegistration.OwnedRuntimeTechIds.Contains(id)) continue;
                if (t.IsHiddenTech) hidden++;
                if (!t.IsObsolete) notObsolete++;
                if (t.UnlockFunctions != null && t.UnlockFunctions.Length > 0) withFunctions++;
                if (t.Published) published++;
            }
            int retained = 0, retainedHidden = 0, retainedUnpublished = 0, residualHiddenPrereqs = 0;
            foreach (int id in RetainedVanillaTechIds.OrderBy(x => x))
            {
                TechProto t; if (!ctx.TryGetTech(id, out t) || t == null || t.page != 1) continue;
                if (t.IsHiddenTech) retainedHidden++;
                if (!t.Published) retainedUnpublished++;
                retained++;
                if (t.PreTechs != null) for (int i = 0; i < t.PreTechs.Length; i++) if (VanillaOldMechaTechIds.Contains(t.PreTechs[i])) residualHiddenPrereqs++;
                if (t.PreTechsImplicit != null) for (int i = 0; i < t.PreTechsImplicit.Length; i++) if (VanillaOldMechaTechIds.Contains(t.PreTechsImplicit[i])) residualHiddenPrereqs++;
            }
            // Re-audit the live layout so the PostLoad log always reflects the final coordinates.
            AuditPage1Layout(ctx);
            // Count residual references across all visible page-1 techs (covers the retained 101 plus our own nodes).
            int allResidualHiddenPrereqs = 0;
            for (int scan = 1; scan <= MaxAuditTechId; scan++)
            {
                TechProto t; if (!ctx.TryGetTech(scan, out t) || t == null || t.IsHiddenTech) continue;
                if (t.PreTechs != null) for (int i = 0; i < t.PreTechs.Length; i++) if (VanillaOldMechaTechIds.Contains(t.PreTechs[i])) allResidualHiddenPrereqs++;
                if (t.PreTechsImplicit != null) for (int i = 0; i < t.PreTechsImplicit.Length; i++) if (VanillaOldMechaTechIds.Contains(t.PreTechsImplicit[i])) allResidualHiddenPrereqs++;
            }
            return "hiddenWhitelistCount=" + VanillaOldMechaTechIds.Count + ";oldMechaPage1CheckedHidden=" + hidden + ";stillPublished=" + published + ";stillNotObsolete=" + notObsolete + ";stillWithUnlockFunctions=" + withFunctions
                + ";retainedWhitelistCount=" + RetainedVanillaTechIds.Count + ";retainedFound=" + retained + ";retainedHidden=" + retainedHidden + ";retainedUnpublished=" + retainedUnpublished
                + ";cleanedExplicitPrereqs=" + CleanedExplicitPrereqs + ";cleanedImplicitPrereqs=" + CleanedImplicitPrereqs + ";residualHiddenPrereqs=" + allResidualHiddenPrereqs
                + ";extraVisibleVanillaRepositioned=2099@29,10"
                + ";page1VisibleTechs=" + Page1VisibleCount + ";page1CollisionPairs=" + Page1CollisionPairs + ";page1MinDistance=" + Page1MinDistance.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                + ";ordinaryTech1001Page=" + (ordinary == null ? -1 : ordinary.page) + ";ordinaryPublished=" + (ordinary != null && ordinary.Published)
                + ";ownedTW04Found=" + (owned != null) + ";ownedPublished=" + (owned != null && owned.Published) + ";ownedHidden=" + (owned != null && owned.IsHiddenTech) + ";ownedObsolete=" + (owned != null && owned.IsObsolete)
                + ";qualityCap999TechFound=" + (qualityCap != null) + ";qualityCapPublished=" + (qualityCap != null && qualityCap.Published) + ";qualityCapHidden=" + (qualityCap != null && qualityCap.IsHiddenTech) + ";qualityCapObsolete=" + (qualityCap != null && qualityCap.IsObsolete) + ";qualityCapInOldWhitelist=" + VanillaOldMechaTechIds.Contains(AtelierTalentTechRegistration.QualityCapTechPreferredId)
                + ";prismResearchTechFound=" + (prism != null) + ";prismResearchPublished=" + (prism != null && prism.Published) + ";prismResearchHidden=" + (prism != null && prism.IsHiddenTech) + ";prismResearchPosition=" + (prism == null ? "missing" : prism.Position.x + "," + prism.Position.y)
                + (string.IsNullOrEmpty(LastCollisionDetail) ? string.Empty : ";collisionDetail=[" + LastCollisionDetail + "]");
        }
    }
}
