using HarmonyLib;

namespace AtelierIcarus
{
    /// <summary>
    /// v1.2 low-cap research talent technologies use native multi-level TechState curLevel/MaxLevel.
    /// Native CanEnqueueTech checks curLevel + queued <= maxLevel, so an equal level passed and a sixth
    /// completion could set unlocked while charging one extra item. For owned talent techs only, refuse enqueue once cap is reached.
    /// No native level/hash/unlocked field is written by this guard.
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

    /// <summary>v1.2 native eligibility gate for owned talent technologies only. Rejections do not consume items or mutate TechState.</summary>
    internal static class NativeTalentGatePatch
    {
        // Only toggled inside the opt-in Debug differential selftest; production always gates owned talents.
        internal static bool DebugBypassGate;
        internal static int GatePrefixCalls, GateRejected, GateBypassHits;

        [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.CanEnqueueTech))]
        [HarmonyPrefix]
        private static bool CanEnqueueTechPrefix(int techId, ref bool __result)
        {
            if (DebugBypassGate) { GateBypassHits++; return true; }
            GatePrefixCalls++;
            if (!AtelierTalentTechRegistration.OwnedRuntimeTechIds.Contains(techId)) return true;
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
            if (!AtelierTalentTechRegistration.OwnedRuntimeTechIds.Contains(techId)) return true;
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
