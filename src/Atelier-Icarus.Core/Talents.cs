using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierIcarus.Core
{
    public enum CombatTree { Fire = 0, Survival = 1, Mobility = 2 }

    public sealed class TalentNodeDef
    {
        public string Id, NameZh, Tree, KeyItemId;
        public bool IsKey;
        public int MaxRank = 3;
    }

    public static class AlchemyTalentCatalog
    {
        private static readonly List<TalentNodeDef> nodes = new List<TalentNodeDef>();
        private static readonly Dictionary<string, TalentNodeDef> byId;
        static AlchemyTalentCatalog()
        {
            Action<string, string> n = (id, name) => nodes.Add(new TalentNodeDef { Id = id, NameZh = name, Tree = "alchemy", MaxRank = 3 });
            n("TS01", "精算描线"); n("TS02", "连锁直觉"); n("TS03", "同调铭刻"); n("TS04", "触媒亲和"); n("TS05", "余晖精算"); n("TS06", "精算余量");
            n("TA01", "精料直感"); n("TA02", "特性增效"); n("TA03", "普适提纯"); n("TA04", "雾纹研读"); n("TA05", "融合精修"); n("TA06", "三相解析");
            n("TW01", "工序熟稔"); n("TW02", "余热回收"); n("TW03", "库存调度"); n("TW04", "分装增效"); n("TW05", "终检打磨");
            Action<string, string, string> k = (id, name, item) => nodes.Add(new TalentNodeDef { Id = id, NameZh = name, Tree = "alchemy", IsKey = true, MaxRank = 1, KeyItemId = item });
            k("TK01", "元素调律", "key.alch.tuning_crystal");
            k("TK02", "星结赋形", "key.alch.starlink_dew");
            k("TK03", "追加投入", "key.alch.extra_slot_core");
            k("TAK01", "四相心裁", "key.alch.tetragon_sand");
            k("TAK02", "深融定律", "key.alch.fusion_codex");
            k("TWK01", "自动调合", "key.alch.auto_gear");
            k("TWK02", "定向校准", "key.alch.calibration_prism");
            byId = nodes.ToDictionary(d => d.Id, StringComparer.Ordinal);
        }
        public static IReadOnlyList<TalentNodeDef> All { get { return nodes; } }
        public static bool TryGet(string id, out TalentNodeDef def) { return byId.TryGetValue(id ?? string.Empty, out def); }
        public static int NormalCount { get { return nodes.Count(d => !d.IsKey); } }
        public static int KeyCount { get { return nodes.Count(d => d.IsKey); } }
        public static int NormalRankCapacity { get { return nodes.Where(d => !d.IsKey).Sum(d => d.MaxRank); } }
    }

    public sealed class CombatKeyDef
    {
        public string NodeId, ItemId, ItemName, NodeName, Branch, Symbol;
        public CombatTree Tree;
        public int Row, BranchIndex;
    }

    public static class CombatTalentCatalog
    {
        public const int NormalNodesPerTree = 52;
        public const int NormalMaxRank = 3;
        public const int KeyNodesPerTree = 13;
        public const int KeysPerTree = 13;
        private static readonly List<CombatKeyDef> keys = new List<CombatKeyDef>();
        private static readonly string[][] branches =
        {
            new[] { "光矛", "弹幕", "蜂群" }, new[] { "壁垒", "铁壁", "工蜂" }, new[] { "疾行", "星跃", "反应堆" }
        };
        private static readonly string[][] branchCodes =
        {
            new[] { "lance", "barrage", "swarm" }, new[] { "bulwark", "ironwall", "drone" }, new[] { "sprint", "warp", "reactor" }
        };
        private static readonly string[][] namesByRow =
        {
            new[] { "光矛贯通", "双联装填", "编队指挥", "恒星级炮术", "弹药专家", "蜂群女皇", "日珥", "弹幕风暴", "蜂群狂潮", "日冕裁决", "弹幕洪流", "蜂群天灾" },
            new[] { "相位护盾", "纳米装甲", "自动工厂", "绝对壁垒", "不动如山", "万机之父", "护盾棱镜", "钢铁之躯", "蜂群物流", "永恒壁垒", "不屈之魂", "机械降神" },
            new[] { "相位冲刺", "曲率折跃", "能量之心", "风神", "星门", "永动机", "音爆", "群星之门", "零点反应堆", "瞬闪", "曲率跃迁", "永动核心" },
        };
        private static readonly string[] commonRow5 = { "过载核心", "应急护盾", "冲刺" };
        private static readonly Dictionary<string, CombatKeyDef> byId;
        static CombatTalentCatalog()
        {
            string[] tc = { "fire", "survival", "mobility" };
            string[] tcn = { "火力", "生存", "机动" };
            for (int t = 0; t < 3; t++)
            {
                keys.Add(new CombatKeyDef { NodeId = "CK-" + tc[t] + "-5-0", Tree = (CombatTree)t, Row = 5, BranchIndex = -1, Branch = "共通", Symbol = "★", NodeName = commonRow5[t], ItemId = "key.combat." + tc[t] + ".dawn", ItemName = "启明灵露·" + tcn[t] });
                int[] rows = { 10, 15, 20, 25 };
                for (int ri = 0; ri < rows.Length; ri++)
                {
                    for (int b = 0; b < 3; b++)
                    {
                        int n = ri * 3 + b;
                        keys.Add(new CombatKeyDef
                        {
                            NodeId = "CK-" + tc[t] + "-" + rows[ri] + "-" + b, Tree = (CombatTree)t, Row = rows[ri], BranchIndex = b,
                            Branch = branches[t][b], Symbol = rows[ri] == 25 ? "◆" : (rows[ri] == 10 ? "★" : "★★"), NodeName = namesByRow[t][n],
                            ItemId = rows[ri] == 25 ? "key.combat." + branchCodes[t][b] + ".crown" : "key.combat." + branchCodes[t][b] + ".star",
                            ItemName = (rows[ri] == 25 ? "冠冕结晶·" : "星契·") + branches[t][b],
                        });
                    }
                }
            }
            byId = keys.ToDictionary(k => k.NodeId, StringComparer.Ordinal);
        }
        public static IReadOnlyList<CombatKeyDef> Keys { get { return keys; } }
        public static bool TryGetKey(string id, out CombatKeyDef def) { return byId.TryGetValue(id ?? string.Empty, out def); }
        public static bool IsCombatNormalNodeId(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("combat.", StringComparison.Ordinal)) return false;
            if (!id.StartsWith("combat.fire.", StringComparison.Ordinal) && !id.StartsWith("combat.survival.", StringComparison.Ordinal) && !id.StartsWith("combat.mobility.", StringComparison.Ordinal)) return false;
            return !id.Contains(".key.");
        }
        public static int NormalNodeCount { get { return NormalNodesPerTree * 3; } }
        public static int NormalRankCapacity { get { return NormalNodeCount * NormalMaxRank; } }
    }

    /// <summary>Durable in-game progression DTO logic; serialisation itself belongs to the plugin save layer.</summary>
    public sealed class TalentState
    {
        public int TalentPoints { get; set; }
        public int MechaLevel { get; set; } = 1;
        public int MilestonePointsGranted { get; set; }
        public int MaxMilestonePoints { get; set; } = 10;
        public Dictionary<string, int> NormalRanks { get; private set; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> GearBonuses { get; private set; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public HashSet<string> UnlockedKeys { get; private set; } = new HashSet<string>(StringComparer.Ordinal);
        public int[] Specialization { get; private set; } = { -1, -1, -1 };

        public int AllocatedRank(string nodeId) { int r; return NormalRanks.TryGetValue(nodeId ?? string.Empty, out r) ? r : 0; }

        public int CombatPointsSpent(CombatTree tree)
        {
            string prefix = "combat." + tree.ToString().ToLowerInvariant() + ".";
            return NormalRanks.Where(kv => kv.Key.StartsWith(prefix, StringComparison.Ordinal) && CombatTalentCatalog.IsCombatNormalNodeId(kv.Key)).Sum(kv => kv.Value);
        }

        public bool AllocateAlchemyNormal(string nodeId, int levels = 1)
        {
            TalentNodeDef def;
            if (!AlchemyTalentCatalog.TryGet(nodeId, out def) || def.IsKey || levels <= 0) return false;
            int current = AllocatedRank(nodeId);
            if (current + levels > def.MaxRank || TalentPoints < levels) return false;
            NormalRanks[nodeId] = current + levels; TalentPoints -= levels; return true;
        }

        public bool AllocateCombatNormal(string nodeId, int levels = 1)
        {
            if (!CombatTalentCatalog.IsCombatNormalNodeId(nodeId) || levels <= 0) return false;
            int current = AllocatedRank(nodeId);
            if (current + levels > CombatTalentCatalog.NormalMaxRank || TalentPoints < levels) return false;
            NormalRanks[nodeId] = current + levels; TalentPoints -= levels; return true;
        }

        private bool CheckAlchemyKeyPrerequisite(string id)
        {
            switch (id)
            {
                case "TK01": return AllocatedRank("TS01") >= 2 && AllocatedRank("TS03") >= 1;
                case "TK02": return AllocatedRank("TS02") >= 2 && AllocatedRank("TS04") >= 1;
                case "TK03": return AllocatedRank("TS04") >= 2 && AllocatedRank("TS05") >= 1;
                case "TAK01": return AllocatedRank("TA02") >= 2 && AllocatedRank("TA05") >= 1;
                case "TAK02": return UnlockedKeys.Contains("TAK01") && AllocatedRank("TA05") >= 2;
                case "TWK01": return AllocatedRank("TW01") >= 1 && AllocatedRank("TW02") >= 1;
                case "TWK02": return AllocatedRank("TW04") >= 2 && AllocatedRank("TW05") >= 1;
                default: return false;
            }
        }

        /// <summary>Key nodes cost zero talent points. Consume exactly one matching alchemy key item, atomically after validation.</summary>
        public bool TryUnlockAlchemyKey(string nodeId, Func<string, int> itemCount, Action<string> consumeOne)
        {
            TalentNodeDef def;
            if (!AlchemyTalentCatalog.TryGet(nodeId, out def) || !def.IsKey) return false;
            if (UnlockedKeys.Contains(nodeId)) return false;
            if (!CheckAlchemyKeyPrerequisite(nodeId)) return false;
            if (itemCount == null || consumeOne == null || itemCount(def.KeyItemId) < 1) return false;
            consumeOne(def.KeyItemId);
            UnlockedKeys.Add(nodeId);
            return true;
        }

        public bool IsAlchemyKeyUnlocked(string nodeId) { return UnlockedKeys.Contains(nodeId); }

        public bool TryUnlockCombatKey(string keyNodeId, Func<string, int> itemCount, Action<string> consumeOne)
        {
            CombatKeyDef def;
            if (!CombatTalentCatalog.TryGetKey(keyNodeId, out def) || UnlockedKeys.Contains(keyNodeId)) return false;
            int spent = CombatPointsSpent(def.Tree);
            if (spent < def.Row - 1) return false;
            int spec = Specialization[(int)def.Tree];
            if (def.Row >= 20 && spec != def.BranchIndex) return false;
            if (def.Row == 15 && spec >= 0 && spec != def.BranchIndex) return false;
            if (itemCount == null || consumeOne == null || itemCount(def.ItemId) < 1) return false;
            consumeOne(def.ItemId);
            if (def.Row == 15) Specialization[(int)def.Tree] = def.BranchIndex;
            UnlockedKeys.Add(keyNodeId);
            return true;
        }

        public void SetGearBonuses(IDictionary<string, int> perNodeBonuses)
        {
            GearBonuses.Clear();
            if (perNodeBonuses == null) return;
            foreach (var kv in perNodeBonuses)
            {
                if (!CombatTalentCatalog.IsCombatNormalNodeId(kv.Key)) continue; // gear may never boost alchemy or key nodes
                int capped = kv.Value < 0 ? 0 : (kv.Value > 3 ? 3 : kv.Value);
                if (capped > 0) GearBonuses[kv.Key] = capped;
            }
        }

        public int EffectiveRank(string nodeId)
        {
            TalentNodeDef ad;
            if (AlchemyTalentCatalog.TryGet(nodeId, out ad))
            {
                if (ad.IsKey) return UnlockedKeys.Contains(nodeId) ? 1 : 0;
                return AllocatedRank(nodeId); // alchemy normal nodes are never boosted by equipment
            }
            CombatKeyDef cd;
            if (CombatTalentCatalog.TryGetKey(nodeId, out cd)) return UnlockedKeys.Contains(nodeId) ? 1 : 0;
            if (CombatTalentCatalog.IsCombatNormalNodeId(nodeId))
            {
                int allocated = AllocatedRank(nodeId);
                if (allocated <= 0) return 0;
                int gear; GearBonuses.TryGetValue(nodeId, out gear);
                if (gear > 3) gear = 3;
                return Math.Min(6, allocated + gear);
            }
            return AllocatedRank(nodeId);
        }

        public AlchemyTalentRanks GetAlchemyTalentRanks()
        {
            var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var n in AlchemyTalentCatalog.All)
            {
                if (n.IsKey) ranks[n.Id] = UnlockedKeys.Contains(n.Id) ? 1 : 0;
                else ranks[n.Id] = Math.Min(n.MaxRank, AllocatedRank(n.Id));
            }
            return AlchemyTalentRanks.FromRanks(ranks);
        }

        public void AddMilestonePoints(int desiredGrantedTotal)
        {
            int target = Math.Max(0, Math.Min(MaxMilestonePoints, desiredGrantedTotal));
            if (target > MilestonePointsGranted) { TalentPoints += target - MilestonePointsGranted; MilestonePointsGranted = target; }
        }
        /// <summary>Reset ordinary allocations only: refund all spent normal ranks, clear normal ranks and branch specializations.
        /// Unlocked key talents and their consumed vouchers stay spent; gear bonuses are not converted into points.</summary>
        public int ResetNormalTalents()
        {
            int refund = NormalRanks.Values.Sum(v => v > 0 ? v : 0);
            NormalRanks.Clear();
            for (int i = 0; i < Specialization.Length; i++) Specialization[i] = -1;
            TalentPoints += refund;
            return refund;
        }
    }

    /// <summary>New-save only point ledger. Legacy technology conversion is deliberately absent: it always returns 0 points.</summary>
    public static class LevelPointLedger
    {
        public const int MaxLevel = 50;
        public const int ExtraEvery = 5;
        public const int ExtraPoints = 2;
        public const int LegacyTechConversionPoints = 0;

        public static int PointsForReachingLevel(int level)
        {
            if (level < 1 || level > MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
            return 1 + (level % ExtraEvery == 0 ? ExtraPoints : 0);
        }

        /// <summary>Idempotence is enforced by the caller persisting MechaLevel and passing the old value.</summary>
        public static int AdvanceToLevel(TalentState state, int newLevel)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (newLevel < state.MechaLevel) throw new InvalidOperationException("Level cannot decrease.");
            if (newLevel > MaxLevel) newLevel = MaxLevel;
            int awarded = 0;
            for (int l = state.MechaLevel + 1; l <= newLevel; l++) awarded += PointsForReachingLevel(l);
            state.MechaLevel = newLevel; state.TalentPoints += awarded; return awarded;
        }

        public static int InitializeNewSaveAtLevelOne(TalentState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (state.MechaLevel != 1 || state.TalentPoints != 0) return 0;
            int p = PointsForReachingLevel(1); state.TalentPoints += p; return p;
        }
    }
}
