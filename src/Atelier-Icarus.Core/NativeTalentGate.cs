using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>
    /// v1.2 native talent research eligibility from completed normal-talent levels.
    /// This is a pure decision layer: it never writes TechState, spends items or grants points.
    /// The host patch invokes it when the native game asks whether one of our talent techs can enter the research queue.
    /// </summary>
    public static class NativeTalentGate
    {
        private static readonly Dictionary<string, KeyValuePair<string, int>[]> AlchemyKeyRanks =
            new Dictionary<string, KeyValuePair<string, int>[]>(StringComparer.Ordinal)
            {
                ["TK01"] = new[] { R("TS01", 2), R("TS03", 1) },
                ["TK02"] = new[] { R("TS02", 2), R("TS04", 1) },
                ["TK03"] = new[] { R("TS04", 2), R("TS05", 1) },
                ["TAK01"] = new[] { R("TA02", 2), R("TA05", 1) },
                ["TAK02"] = new[] { R("TA05", 2) },
                ["TWK01"] = new[] { R("TW01", 1), R("TW02", 1) },
                ["TWK02"] = new[] { R("TW04", 2), R("TW05", 1) },
            };
        private static KeyValuePair<string, int> R(string id, int rank) { return new KeyValuePair<string, int>(id, rank); }

        /// <summary>Check eligibility for one owned talent node. Levels are completed ordinary levels; key unlocked flags are permanent.</summary>
        public static string Check(string nodeId, string tree, int row, int branchIndex, bool isKey,
            int combatSpentInTree, int selectedBranch, Func<string, int> ordinaryLevel, Func<string, bool> keyUnlocked)
        {
            if (ordinaryLevel == null || keyUnlocked == null) return "locked=missing-progress-reader";
            if (tree == "alchemy")
            {
                if (!isKey) return "ok=alchemy-ordinary";
                KeyValuePair<string, int>[] req;
                if (!AlchemyKeyRanks.TryGetValue(nodeId ?? string.Empty, out req)) return "locked=unknown-alchemy-key";
                foreach (var r in req) { int got = ordinaryLevel(r.Key); if (got < r.Value) return "locked=alchemy-rank;need=" + r.Key + ">=" + r.Value + ";got=" + got; }
                if (nodeId == "TAK02" && !keyUnlocked("TAK01")) return "locked=key-prerequisite;need=TAK01";
                return "ok=alchemy-key-ranks";
            }
            if (tree != "fire" && tree != "survival" && tree != "mobility") return "locked=unknown-tree";
            int needSpent = Math.Max(0, row - 1);
            if (combatSpentInTree < needSpent) return "locked=tree-points;need=" + needSpent + ";spent=" + combatSpentInTree + ";row=" + row;
            int b = branchIndex; // descriptor uses 0/1/2 branch; common row1..5 is never branch-locked
            if (row == 15 && isKey && b >= 0)
            {
                if (selectedBranch >= 0 && selectedBranch != b) return "locked=other-branch-selected;selected=" + selectedBranch + ";nodeBranch=" + b;
                return "ok=combat-key-specialization";
            }
            if (row > 15)
            {
                if (selectedBranch < 0) return "locked=branch-not-specialized;row=" + row;
                if (b < 0 || b != selectedBranch) return "locked=other-branch-selected;selected=" + selectedBranch + ";nodeBranch=" + b;
            }
            return "ok=combat-row-gate;spent=" + combatSpentInTree + ";need=" + needSpent + (isKey ? ";key=1" : ";normal");
        }
    }
}
