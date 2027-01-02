using System;
using System.Collections.Generic;

namespace AtelierIcarus.Core
{
    /// <summary>
    /// v2 native talent research eligibility from completed normal-talent levels.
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

        /// <summary>#9219 quality-cap-999 native technology requires TW05 (final inspection polishing) researched at least once.</summary>
        public static bool CheckQualityCap999(Func<string, int> ordinaryLevel)
        {
            if (ordinaryLevel == null) return false;
            return ordinaryLevel("TW05") >= 1;
        }

        /// <summary>Combat row spent-point thresholds: R01..03 = 0/2/4, R04 = 6, R05..07 = 6, R08 = 12, R09..11 = 12, R12 = 21, R13..14 = 21, R15 = 27.</summary>
        private static int CombatRowSpentRequirement(int row)
        {
            switch (row)
            {
                case 1: return 0;
                case 2: return 2;
                case 3: return 4;
                case 4: return 6;
                case 5: case 6: case 7: return 6;
                case 8: case 9: case 10: case 11: return 12;
                case 12: case 13: case 14: return 21;
                case 15: return 27;
                default: return int.MaxValue;
            }
        }

        /// <summary>Check eligibility for one owned talent node. Levels are completed ordinary levels; key unlocked flags are permanent.</summary>
        public static string Check(string nodeId, string tree, int row, int branchIndex, bool isKey,
            int combatSpentInTree, int selectedBranch, Func<string, int> ordinaryLevel, Func<string, bool> keyUnlocked)
        {
            if (ordinaryLevel == null || keyUnlocked == null) return "locked=missing-progress-reader";
            if (tree == "alchemy")
            {
                if (nodeId == "INF-A1")
                    return keyUnlocked("QUALITY_CAP_999") ? "ok=alchemy-infinite-qualitycap999" : "locked=quality-cap-999";
                if (!isKey) return "ok=alchemy-ordinary";
                KeyValuePair<string, int>[] req;
                if (!AlchemyKeyRanks.TryGetValue(nodeId ?? string.Empty, out req)) return "locked=unknown-alchemy-key";
                foreach (var r in req) { int got = ordinaryLevel(r.Key); if (got < r.Value) return "locked=alchemy-rank;need=" + r.Key + ">=" + r.Value + ";got=" + got; }
                if (nodeId == "TAK02" && !keyUnlocked("TAK01")) return "locked=key-prerequisite;need=TAK01";
                return "ok=alchemy-key-ranks";
            }
            if (tree != "fire" && tree != "survival" && tree != "mobility") return "locked=unknown-tree";

            // Infinite / high-cap apex nodes.
            if (nodeId != null && nodeId.Contains(".inf."))
            {
                if (nodeId == "combat.mobility.inf.c2") // INF-M3: mobility spent >= 12, no spec lock, no R15 req.
                {
                    if (combatSpentInTree < 12) return "locked=infinite-tree-points;need=12;spent=" + combatSpentInTree;
                    return "ok=combat-infinite-m3;spent=" + combatSpentInTree;
                }
                if (keyUnlocked("CK-" + tree + "-15-0") || keyUnlocked("CK-" + tree + "-15-1") || keyUnlocked("CK-" + tree + "-15-2"))
                    return "ok=combat-infinite-r15;tree=" + tree;
                return "locked=combat-infinite-r15;tree=" + tree;
            }

            int needSpent = CombatRowSpentRequirement(row);
            if (needSpent == int.MaxValue) return "locked=unknown-row;" + row;
            if (combatSpentInTree < needSpent) return "locked=tree-points;need=" + needSpent + ";spent=" + combatSpentInTree + ";row=" + row;
            int b = branchIndex;
            if (isKey)
            {
                // R12 star-II is the 3-choose-1 specialization lock (locks R13-R15).
                if (row == 12 && b >= 0)
                {
                    if (selectedBranch >= 0 && selectedBranch != b) return "locked=other-branch-selected;selected=" + selectedBranch + ";nodeBranch=" + b;
                    return "ok=combat-key-specialization";
                }
                // R15 crown ultimate is spec-locked.
                if (row == 15 && b >= 0)
                {
                    if (selectedBranch < 0) return "locked=branch-not-specialized;row=" + row;
                    if (b != selectedBranch) return "locked=other-branch-selected;selected=" + selectedBranch + ";nodeBranch=" + b;
                    return "ok=combat-key-specialization";
                }
                // R04 dawn (b=-1) and R08 star-I (no lock) fall through.
            }
            else if (row >= 13 && row <= 15)
            {
                // Normal nodes after R12 star-II are spec-locked.
                if (selectedBranch < 0) return "locked=branch-not-specialized;row=" + row;
                if (b < 0 || b != selectedBranch) return "locked=other-branch-selected;selected=" + selectedBranch + ";nodeBranch=" + b;
            }
            return "ok=combat-row-gate;spent=" + combatSpentInTree + ";need=" + needSpent + (isKey ? ";key=1" : ";normal");
        }
    }
}
