using HarmonyLib;

namespace AtelierIcarus
{
    /// <summary>
    /// v2 research talent technologies use native multi-level TechState curLevel/MaxLevel (normal max 3,
    /// keys max 1, infinite nodes 40/10000). Native CanEnqueueTech checks curLevel + queued <= maxLevel,
    /// so a redundant completion could set unlocked while charging one extra item. For owned talent techs only,
    /// refuse enqueue once cap is reached. No native level/hash/unlocked field is written by this guard,
    /// and no gear bonus is ever written into curLevel.
    /// </summary>
    internal static class TalentTechCapPatch
    {
        [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.CanEnqueueTech))]
        [HarmonyPrefix]
        private static bool CanEnqueueTechPrefix(int techId, ref bool __result)
        {
            if (!AtelierTalentTechRegistration.IsOwnedTechAtCap(techId)) return true;
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.CanEnqueueTechIgnoreFull))]
        [HarmonyPrefix]
        private static bool CanEnqueueTechIgnoreFullPrefix(int techId, ref bool __result)
        {
            if (!AtelierTalentTechRegistration.IsOwnedTechAtCap(techId)) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>v2 native eligibility gate for owned talent technologies plus #9219 (quality-cap-999). Rejections do not consume items or mutate TechState.</summary>
    internal static class NativeTalentGatePatch
    {
        // Only toggled inside the opt-in Debug differential selftest; production always gates owned talents.
        internal static bool DebugBypassGate;
        internal static int GatePrefixCalls, GateRejected, GateBypassHits;

        /// <summary>Whether the tech is a talent spec or the independent #9219 quality-cap tech. #9220 (prism research) has no gate.</summary>
        private static bool IsGatedTech(int techId)
        {
            return AtelierTalentTechRegistration.OwnedRuntimeTechIds.Contains(techId)
                || (AtelierTalentTechRegistration.QualityCapTechRuntimeId > 0 && techId == AtelierTalentTechRegistration.QualityCapTechRuntimeId);
        }

        [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.CanEnqueueTech))]
        [HarmonyPrefix]
        private static bool CanEnqueueTechPrefix(int techId, ref bool __result)
        {
            if (DebugBypassGate) { GateBypassHits++; return true; }
            GatePrefixCalls++;
            if (!IsGatedTech(techId)) return true;
            string verdict = AtelierTalentTechRegistration.CheckNativeGate(techId);
            if (verdict.StartsWith("ok=", System.StringComparison.Ordinal)) return true;
            GateRejected++;
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.CanEnqueueTechIgnoreFull))]
        [HarmonyPrefix]
        private static bool CanEnqueueTechIgnoreFullPrefix(int techId, ref bool __result)
        {
            if (DebugBypassGate) { GateBypassHits++; return true; }
            GatePrefixCalls++;
            if (!IsGatedTech(techId)) return true;
            string verdict = AtelierTalentTechRegistration.CheckNativeGate(techId);
            if (verdict.StartsWith("ok=", System.StringComparison.Ordinal)) return true;
            GateRejected++;
            __result = false;
            return false;
        }

        /// <summary>Multi-level ordinary talents unlock prerequisites at the first completed level, not only at max level.
        /// Keys use native unlocked-at-max semantics; max=true still requires native max; unrelated techs never modified.</summary>
        internal static bool TechUnlockedPrefix(GameHistoryData __instance, int techId, bool max, ref bool __result)
        {
            AtelierTalentTechRegistration.NativeTalentSpec spec = AtelierTalentTechRegistration.FindRuntimeSpec(techId);
            if (spec == null || __instance == null || __instance.techStates == null) return true;
            TechState state;
            if (!__instance.techStates.TryGetValue(techId, out state) || state.curLevel < 1) return true;
            if (spec.IsKey)
            {
                // Native key completion can leave unlocked=false even at max=1; expose completed max-1 key as effectively unlocked.
                if (state.maxLevel > 0 && state.curLevel >= state.maxLevel) { __result = true; return false; }
                return true;
            }
            if (max && state.curLevel < state.maxLevel) return true;
            __result = true; return false;
        }
    }
}
